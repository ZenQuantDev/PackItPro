// StubInstaller/Core/InstallRun.cs
using StubInstaller.Infrastrucure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace StubInstaller.Core
{
    internal record AppResult(ManifestFile File, int ExitCode, ExitCodeResult Result)
    {
        public bool Success => ExitCodeClassifier.IsSuccess(Result);
    }

    /// <param name="StoppedBy">The "must work" app that failed; the apps after it did not run.</param>
    /// <param name="Malware">The app the antivirus flagged; nothing ran then.</param>
    internal record RunResult(int Done, int Failed, bool Cancelled, bool RebootRequired, ManifestFile? StoppedBy, ManifestFile? Malware = null);

    /// <summary>Installs apps one after the other. Shared by the window and the silent run.</summary>
    internal static class InstallRun
    {
        public static async Task<RunResult> RunAsync(
            PackageManifest manifest, string tempDir, IReadOnlyList<ManifestFile> files,
            Action<ManifestFile>? started, Action<AppResult>? finished, CancellationToken ct,
            Func<string, CancellationToken, bool>? isMalware = null)
        {
            // All files before the first one runs: a package with malware in it is not to be trusted at all.
            try
            {
                if (await Task.Run(() => FindMalware(tempDir, files, isMalware, ct)) is { } malware)
                    return new(0, 1, false, false, null, malware);
            }
            catch (OperationCanceledException) { return new(0, 0, true, false, null); }

            int done = 0, failed = 0;
            bool reboot = false, cancelled = false;
            ManifestFile? stoppedBy = null;

            foreach (var file in files)
            {
                if (ct.IsCancellationRequested) { cancelled = true; break; }
                started?.Invoke(file);

                int exitCode = -1;
                if (InstallerRunner.TryResolveSafePath(tempDir, file.Name, out string filePath, out string? pathError))
                    exitCode = await InstallerRunner.RunSingleInstallerAsync(
                        file, filePath, InstallerRunner.ResolveSilentArgs(file, StubLogger.Log), tempDir,
                        StubLogger.Log,
                        msg => StubLogger.LogError(msg, null));
                else
                    StubLogger.LogError($"SECURITY: {pathError}", null);

                var result = new AppResult(file, exitCode, ExitCodeClassifier.Classify(exitCode, file.InstallType));
                if (!result.Success) failed++;
                reboot |= result.Result is ExitCodeResult.SuccessRebootRequired or ExitCodeResult.SuccessRebootInitiated;
                done++;
                finished?.Invoke(result);

                if (!result.Success && file.MustWork == true && done < files.Count)
                {
                    StubLogger.LogError($"{file.Name} must work but failed: the {files.Count - done} app(s) after it are skipped.", null);
                    stoppedBy = file;
                    break;
                }
            }

            // After a Cancel too, for the apps that are installed; one without its program is skipped.
            if (done > 0 && manifest.Shortcuts != null)
                StubShortcutCreator.CreateAll(manifest.Shortcuts, StubLogger.Log);

            return new(done, failed, cancelled, reboot, stoppedBy);
        }

        private static ManifestFile? FindMalware(string tempDir, IReadOnlyList<ManifestFile> files, Func<string, CancellationToken, bool>? isMalware, CancellationToken ct)
        {
            using var scanner = isMalware == null ? AmsiScanner.Open() : null;
            isMalware ??= scanner == null ? (_, _) => false : scanner.IsMalware;
            return files.FirstOrDefault(f => InstallerRunner.TryResolveSafePath(tempDir, f.Name, out string path, out _) && File.Exists(path) && isMalware(path, ct));
        }

        /// <summary>What the window ticks at the start, and what a silent run installs.</summary>
        public static bool IsWanted(ManifestFile file, InstallState state) => file.Optional != true && state != InstallState.SameOrNewer;

        /// <summary>The whole package without a window. Returns the exit code: 0, 3010 (restart needed) or 1 (an app failed).</summary>
        public static async Task<int> QuietAsync(PackageManifest manifest, string tempDir, Func<DetectInfo?, (InstallState State, string? Version)> check)
        {
            var files = new List<ManifestFile>();
            foreach (var file in manifest.Files.OrderBy(f => f.InstallOrder))
            {
                var (state, version) = check(file.Detect);
                if (IsWanted(file, state)) files.Add(file);
                else StubLogger.Log($"Left out: {file.Name} ({(file.Optional == true ? "optional" : $"version {version} is installed")})");
            }
            var result = await RunAsync(manifest, tempDir, files, null, null, CancellationToken.None);
            StubLogger.Log($"Silent run finished: {result.Done} of {files.Count} app(s) run, {result.Failed} failed, restart needed: {result.RebootRequired}");
            return result.Failed > 0 ? StubOptions.ExitFailed : result.RebootRequired ? StubOptions.ExitRestart : 0;
        }
    }
}
