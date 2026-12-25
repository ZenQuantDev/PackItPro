// PackItPro/Services/WingetClient.cs
using PackItPro.Localization;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PackItPro.Services
{
    public record WingetApp(string Id, string Name, string Version);

    /// <param name="File">The downloaded installer; winget compared it with the published checksum.</param>
    /// <param name="Dependencies">Ids of other apps this one needs. They are not downloaded.</param>
    public record WingetDownload(string File, string Id, string Version, string? SilentArgs, string? ProductCode, string? License, IReadOnlyList<string> Dependencies);

    /// <summary>Finds and downloads installers with Microsoft's winget. Every message of an exception is for the user.</summary>
    public class WingetClient(Func<IReadOnlyList<string>, CancellationToken, Task<(int Code, string Output)>>? run = null)
    {
        private const int NothingFound = unchecked((int)0x8A150014);
        private const int SourceDataMissing = unchecked((int)0x8A15000F);
        private const int NoFittingInstaller = unchecked((int)0x8A150010);

        private readonly Func<IReadOnlyList<string>, CancellationToken, Task<(int Code, string Output)>> _run = run ?? RunAsync;

        /// <summary>The very first use of winget on a PC can fail because its app list is not there yet.</summary>
        private async Task<(int Code, string Output)> AskAsync(IReadOnlyList<string> args, CancellationToken ct)
        {
            var answer = await _run(args, ct);
            if (answer.Code != SourceDataMissing) return answer;
            await _run(["source", "update", "--name", "winget", "--disable-interactivity"], ct);
            return await _run(args, ct);
        }

        // ── Search ────────────────────────────────────────────────────────────

        public async Task<IReadOnlyList<WingetApp>> SearchAsync(string query, bool exactId, CancellationToken ct)
        {
            query = query.Trim().TrimStart('-', '/').Trim(); // never read as an option
            if (query.Length == 0) return [];
            string[] what = exactId ? ["--id", query, "--exact"] : ["--query", query, "--count", "50"];
            var (code, output) = await AskAsync(["search", .. what, "--source", "winget", "--accept-source-agreements", "--disable-interactivity"], ct);
            if (code == NothingFound) return [];
            if (code != 0) throw Failed(code, output);
            return ParseSearch(output);
        }

        /// <summary>The table winget prints. Its header is translated, so the columns are found by their place: name, id, version.</summary>
        internal static IReadOnlyList<WingetApp> ParseSearch(string output)
        {
            // Chinese and similar characters take two columns: a filler after each keeps the places right.
            var lines = Lines(output).Select(l => Regex.Replace(l, @"[\u1100-\u115F\u2E80-\uA4CF\uAC00-\uD7A3\uF900-\uFAFF\uFE30-\uFE6F\uFF00-\uFF60\uFFE0-\uFFE6]", "$0\0")).ToArray();
            int rule = Array.FindIndex(lines, l => l.Length > 10 && l.All(c => c == '-'));
            if (rule < 1) return [];
            var starts = Regex.Matches(lines[rule - 1], @"\S+").Select(m => m.Index).Take(4).ToArray();
            if (starts.Length < 3) return [];

            List<WingetApp> apps = [];
            foreach (string line in lines.Skip(rule + 1))
            {
                if (line.Length <= starts[2]) continue;
                string name = line[..starts[1]].Replace("\0", "").Trim(), id = line[starts[1]..starts[2]].Trim();
                string version = (starts.Length > 3 && line.Length > starts[3] ? line[starts[2]..starts[3]] : line[starts[2]..]).Trim();
                // A row whose columns still do not fit is left out, never misread.
                if (line[starts[1] - 1] != ' ' || line[starts[2] - 1] != ' ' || !IsId(id) || version.Length == 0 || name.Length == 0) continue;
                apps.Add(new(id, name, version));
            }
            return apps;
        }

        internal static bool IsId(string? id) => id != null && Regex.IsMatch(id, @"^[^\s\\/:*?""<>|\-.][^\s\\/:*?""<>|]*\.[^\s\\/:*?""<>|]+$");

        // ── Download ──────────────────────────────────────────────────────────

        /// <summary>Puts the installer into <paramref name="folder"/>. Nothing is left there when it fails.</summary>
        public async Task<WingetDownload> DownloadAsync(string id, string folder, CancellationToken ct)
        {
            if (!IsId(id)) throw new InvalidOperationException(L.T("'{0}' is not a winget id.", id));
            string temp = Path.Combine(folder, $".download-{Guid.NewGuid():N}");
            Directory.CreateDirectory(temp);
            try
            {
                string[] Command(params string[] more) =>
                    ["download", "--id", id, "--exact", "--source", "winget", "--skip-dependencies", "--download-directory", temp,
                     "--accept-source-agreements", "--accept-package-agreements", "--disable-interactivity", .. more];
                var (code, output) = await AskAsync(Command("--architecture", "x64"), ct);
                if (code == NoFittingInstaller) (code, output) = await AskAsync(Command(), ct); // some apps exist only for 32-bit
                if (code == NothingFound) throw new InvalidOperationException(L.T("winget does not know '{0}' any more.", id));
                if (code != 0) throw Failed(code, output);

                string? yaml = Directory.GetFiles(temp, "*.yaml").SingleOrDefault();
                string? installer = Directory.GetFiles(temp).SingleOrDefault(f => f != yaml);
                if (yaml == null || installer == null) throw Failed(code, output);
                if (!AppConstants.ExecutableExtensions.Contains(Path.GetExtension(installer)))
                    throw new InvalidOperationException(L.T("'{0}' has no installer, only a {1} archive. PackItPro cannot pack that.", id, Path.GetExtension(installer)));

                var info = ParseManifest(File.ReadAllText(yaml));
                string target = Path.Combine(folder, Path.GetFileName(installer));
                File.Move(installer, target, overwrite: true);
                return info with { File = target, Id = id };
            }
            finally
            {
                try { Directory.Delete(temp, true); }
                catch (IOException ex) { Serilog.Log.Warning(ex, "A winget download folder could not be deleted."); }
                catch (UnauthorizedAccessException ex) { Serilog.Log.Warning(ex, "A winget download folder could not be deleted."); }
            }
        }

        /// <summary>The few lines PackItPro needs from the description winget saves next to an installer.</summary>
        internal static WingetDownload ParseManifest(string yaml)
        {
            string? Value(string key)
            {
                var match = Regex.Match(yaml, $@"^[ -]*{key}: *(.+?)\r?$", RegexOptions.Multiline);
                string value = match.Groups[1].Value.Trim();
                if (value.Length == 0 || value[0] is '|' or '>') return null; // text over several lines: treated as missing
                if (value.Length > 1 && value[0] == '\'' && value[^1] == '\'') return value[1..^1].Replace("''", "'");
                if (value.Length > 1 && value[0] == '"' && value[^1] == '"') return Regex.Replace(value[1..^1], @"\\(.)", "$1");
                return value;
            }
            string? silent = Value("Silent"), custom = Value("Custom");
            // Only the block under "Dependencies:"; it ends at the next key that is not one of its own.
            var needs = Regex.Match(yaml, @"^ *PackageDependencies:\r?\n(?:[ -]+(?:PackageIdentifier|MinimumVersion):.*\r?\n?)+", RegexOptions.Multiline);
            return new("", Value("PackageIdentifier") ?? "", Value("PackageVersion") ?? "",
                silent == null ? null : custom == null ? silent : $"{silent} {custom}",
                Value("ProductCode"), Value("License"),
                Regex.Matches(needs.Value, @"PackageIdentifier: *'?([^\s']+)").Select(m => m.Groups[1].Value).ToList());
        }

        // ── Process ───────────────────────────────────────────────────────────

        private static async Task<(int Code, string Output)> RunAsync(IReadOnlyList<string> args, CancellationToken ct)
        {
            // The full path: a "winget.exe" lying next to PackItPro must not be started.
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");
            if (!File.Exists(exe))
                throw new InvalidOperationException(L.T("winget is not on this PC. Install \"App Installer\" from the Microsoft Store."));

            Serilog.Log.Information("winget {Arguments}", string.Join(' ', args));
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                },
            };
            process.Start();
            using var stop = ct.Register(() => { try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } });
            var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
            string output = await process.StandardOutput.ReadToEndAsync(CancellationToken.None) + await errors;
            await process.WaitForExitAsync(CancellationToken.None);
            ct.ThrowIfCancellationRequested();
            Serilog.Log.Information("winget ended with 0x{Code:X8}", process.ExitCode);
            return (process.ExitCode, output);
        }

        // The progress bar is drawn over itself with \r; only what stays at the end of a line counts.
        private static string[] Lines(string output) =>
            output.Split('\n').Select(l => l.TrimEnd('\r').Split('\r')[^1].TrimEnd()).ToArray();

        private static InvalidOperationException Failed(int code, string output)
        {
            string last = Lines(output).LastOrDefault(l => l.Length > 0 && !l.Any(c => c is '█' or '▒')) ?? "";
            Serilog.Log.Warning("winget failed with 0x{Code:X8}: {Output}", code, last);
            return new(L.T("winget reported an error (0x{0}).\n{1}", code.ToString("X8"), last));
        }
    }
}
