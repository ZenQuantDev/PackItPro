// PackItPro/Services/ManifestGenerator.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PackItPro.Services
{
    public static class ManifestGenerator
    {
        private static readonly JsonSerializerOptions WriteOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        // How many bytes to read from each EXE for signature scanning.
        private const int ScanSize = 512 * 1024;

        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>
        /// A file path paired with optional user-supplied custom args, note, and VirusTotal result.
        /// CustomArgs override the auto-detected silent arguments when non-empty.
        /// Options.Note is written into the manifest JSON and visible to the stub UI.
        /// </summary>
        public record FileEntry(
            string Path,
            string? CustomArgs = null,
            string? ScanResult = null,
            Models.AppOptions? Options = null,
            Models.AppSource? Source = null);

        /// <summary>
        /// Primary overload — preserves per-file Notes, scan results, and shortcuts.
        /// </summary>
        public static string Generate(
            List<FileEntry> files,
            string packageName,
            bool requiresAdmin,
            bool includeWingetUpdateScript = false,
            List<Models.ShortcutEntry>? shortcuts = null,
            string? title = null,
            string? welcomeText = null,
            byte[]? picture = null)
        {
            var manifestFiles = files
                .Select((entry, index) =>
                {
                    var (type, source) = DetectInstallTypeWithSource(entry.Path);

                    // Office Click-to-Run: auto-inject a warning note so the user knows
                    // Office installs in the background long after the stub exits.
                    string? resolvedNotes = type == "office-c2r" && string.IsNullOrWhiteSpace(entry.Options?.Note)
                        ? "WARNING: Office installs in the background after this exits. Allow 10-30 min after stub closes."
                        : (string.IsNullOrWhiteSpace(entry.Options?.Note) ? null : entry.Options.Note.Trim());

                    // If the user supplied custom args, use those verbatim (split on whitespace).
                    // Otherwise fall back to auto-detection as before.
                    string[]? silentArgs = !string.IsNullOrWhiteSpace(entry.CustomArgs)
                        ? SplitArgs(entry.CustomArgs)
                        : GetDefaultSilentArgs(type);

                    return new ManifestFile
                    {
                        Name = Path.GetFileName(entry.Path),
                        DisplayName = ResolveDisplayName(entry.Path),
                        Notes = resolvedNotes,
                        ScanResult = string.IsNullOrWhiteSpace(entry.ScanResult) ? null : entry.ScanResult.ToLowerInvariant(),
                        InstallType = type,
                        DetectionSource = source,
                        SilentArgs = silentArgs,
                        CustomArgs = string.IsNullOrWhiteSpace(entry.CustomArgs) ? null : entry.CustomArgs.Trim(),
                        RequiresAdmin = DetectRequiresAdmin(entry.Path),
                        InstallOrder = index,
                        TimeoutMinutes = GetDefaultTimeout(type, entry.Path),
                        Optional = entry.Options?.Optional == true ? true : null,
                        MustWork = entry.Options?.MustWork == true ? true : null,
                        OnlyFor = entry.Options?.OnlyFor switch { Models.Processor.X64 => "x64", Models.Processor.Arm64 => "arm64", _ => null },
                        NeedsWindows11 = entry.Options?.NeedsWindows11 == true ? true : null,
                        Group = string.IsNullOrWhiteSpace(entry.Options?.Group) ? null : entry.Options.Group.Trim(),
                        Detect = GetDetectInfo(entry),
                    };
                })
                .ToList();

            // Convert shortcut entries to manifest shortcut entries, filtering
            // out any rows left blank by the user in the UI.
            List<ManifestShortcut>? manifestShortcuts = null;
            if (shortcuts != null && shortcuts.Count > 0)
            {
                manifestShortcuts = shortcuts
                    .Where(s => !string.IsNullOrWhiteSpace(s.Name)
                             && !string.IsNullOrWhiteSpace(s.TargetPath))
                    .Select(s => new ManifestShortcut
                    {
                        Name = s.Name.Trim(),
                        TargetPath = s.TargetPath.Trim(),
                        Arguments = string.IsNullOrWhiteSpace(s.Arguments) ? null : s.Arguments.Trim(),
                        Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim(),
                        Location = s.Location.ToString(),
                    })
                    .ToList();

                if (manifestShortcuts.Count == 0) manifestShortcuts = null;
            }

            var manifest = new PackageManifest
            {
                PackageName = packageName,
                Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim(),
                WelcomeText = string.IsNullOrWhiteSpace(welcomeText) ? null : welcomeText.Trim(),
                Picture = picture,
                Files = manifestFiles,
                RequiresAdmin = requiresAdmin,
                Cleanup = true,
                AutoUpdateScript = includeWingetUpdateScript ? "update_all.bat" : null,
                Shortcuts = manifestShortcuts,
            };

            return JsonSerializer.Serialize(manifest, WriteOptions);
        }

        /// <summary>How the installer finds the app on the other PC. Null when nothing certain is known: names are never compared.</summary>
        private static DetectInfo? GetDetectInfo(FileEntry entry)
        {
            var msi = MsiInfo.Read(entry.Path);
            string? product = msi?.ProductCode ?? entry.Source?.ProductCode;
            return product == null && msi?.UpgradeCode == null ? null : new DetectInfo
            {
                ProductCode = product,
                UpgradeCode = msi?.UpgradeCode,
                Version = msi?.ProductVersion ?? entry.Source?.Version,
            };
        }

        /// <summary>Returns just the install type string (for callers that don't need the source).</summary>
        public static string DetectInstallType(string filePath) =>
            DetectInstallTypeWithSource(filePath).Type;

        /// <summary>
        /// Returns (InstallType, DetectionSource).
        /// DetectionSource is "header" when a binary signature confirmed the type,
        /// "extension" when only the file extension was available.
        /// </summary>
        public static (string Type, string Source) DetectInstallTypeWithSource(string filePath)
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            return ext switch
            {
                ".msi" => ("msi", "extension"),
                ".msp" => ("msp", "extension"),
                ".appx" => ("appx", "extension"),
                ".appxbundle" => ("appx", "extension"),
                ".msix" => ("msix", "extension"),
                ".msixbundle" => ("msix", "extension"),
                ".exe" => DetectExeType(filePath),
                _ => ("file", "extension"),
            };
        }

        // ── EXE detection ─────────────────────────────────────────────────────

        private const int TailScanSize = 512 * 1024;
        private const int InnoScanSize = 4 * 1024 * 1024;

        private static (string Type, string Source) DetectExeType(string filePath)
        {
            // Pass 0: names of the sections
            var peResult = PeDetector.TryDetect(filePath);
            if (peResult.HasValue) return peResult.Value;

            // Pass 1: FileVersionInfo (file metadata)
            try
            {
                var vi = FileVersionInfo.GetVersionInfo(filePath);
                string prod = (vi.ProductName ?? "").Trim();
                string desc = (vi.FileDescription ?? "").Trim();
                string comp = (vi.CompanyName ?? "").Trim();
                string orig = (vi.OriginalFilename ?? "").Trim();
                string all = (prod + " " + desc + " " + comp + " " + orig).ToUpperInvariant();

                var hdr512 = ReadHeader(filePath, 512);
                if (!hdr512.IsEmpty && ContainsAscii(hdr512.Span, ".wixburn"))
                    return ("burn", "header");

                if (prod.Equals("ShareX", StringComparison.OrdinalIgnoreCase) || all.Contains("SHAREX"))
                    return ("sharex", "header");

                if (prod.Equals("Git", StringComparison.OrdinalIgnoreCase) &&
                    comp.IndexOf("Git Development", StringComparison.OrdinalIgnoreCase) >= 0)
                    return ("git-inno", "header");

                if (all.Contains("UNIGETUI") || all.Contains("WINGETUI"))
                    return ("unigetui", "header");

                if (all.Contains("VISUAL STUDIO CODE") || all.Contains("VSCODE"))
                    return ("vscode-inno", "header");

                if (all.Contains(".NET FRAMEWORK REPAIR") || all.Contains("FIXDOTNET") ||
                    (all.Contains("NETFXREPAIRTOOL") || (all.Contains(".NET FRAMEWORK") && all.Contains("REPAIR"))))
                    return ("netfxtool", "header");

                if (all.Contains("NULLSOFT"))
                    return ("nsis", "header");

                if (all.Contains("JAVA(TM) SE DEVELOPMENT KIT") ||
                    all.Contains("JAVA SE DEVELOPMENT KIT") ||
                    all.Contains("JDKINSTALLER") ||
                    (all.Contains("JDK") && all.Contains("ORACLE")))
                    return ("jdk", "header");

                if (all.Contains("WEBVIEW2") || all.Contains("EDGEWEBVIEW") ||
                    all.Contains("MICROSOFT EDGE WEBVIEW") ||
                    all.Contains("MICROSOFT EDGE UPDATE")) // what the real WebView2 setup calls itself
                    return ("edgewebview2", "header");

                if (all.Contains("VISUAL C++") || all.Contains("VCREDIST") ||
                    (all.Contains("MICROSOFT") && all.Contains("VISUAL C")))
                {
                    bool isMs = comp.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0;
                    return isMs ? ("vcredist-ms", "header") : ("vcredist", "header");
                }

                if (all.Contains("OFFICECLICK") || all.Contains("C2RSETUP") ||
                    all.Contains("CLICK-TO-RUN") || all.Contains("CLICKTORUN"))
                    return ("office-c2r", "header");

                if (all.Contains("SQUIRREL"))
                    return ("squirrel", "header");

                if (all.Contains("DIRECTX") || all.Contains("D3DX"))
                {
                    if (desc.ToUpperInvariant().Contains("SETUP") && !desc.ToUpperInvariant().Contains("CABINET"))
                        return ("dxweb", "header");
                    return ("dxcab", "header");
                }

                if (all.Contains("WIX BURN") || all.Contains("WIXBURN"))
                    return ("burn", "header");
            }
            catch { /* version resource unavailable — fall through */ }

            ReadOnlyMemory<byte> header = ReadHeader(filePath, ScanSize);
            if (header.IsEmpty) return ("exe", "extension");

            var span = header.Span;

            if (ContainsAscii(span, ".wixburn")) return ("burn", "header");
            if (ContainsAsciiOrUtf16(span, "Nullsoft")) return ("nsis", "header");
            if (ContainsAsciiOrUtf16(span, "Inno Setup Setup Data") ||
                ContainsAsciiOrUtf16(span, "InnoSetupVersion") ||
                ContainsAsciiOrUtf16(span, "Inno Setup")) return ("inno", "header");

            var innoExtended = ReadHeader(filePath, InnoScanSize);
            if (!innoExtended.IsEmpty && ContainsAscii(innoExtended.Span, "rDlPt")) return ("inno", "header");

            var tail = ReadTail(filePath, TailScanSize);
            if (!tail.IsEmpty)
            {
                var tailSpan = tail.Span;
                if (ContainsAsciiOrUtf16(tailSpan, "Inno Setup Setup Data") ||
                    ContainsAsciiOrUtf16(tailSpan, "InnoSetupVersion") ||
                    ContainsAscii(tailSpan, "ISetupDel") ||
                    ContainsAscii(tailSpan, "JRSoft")) return ("inno", "content");
            }

            if (ContainsAsciiOrUtf16(span, "Squirrel.Windows") ||
                ContainsAsciiOrUtf16(span, "SquirrelSetup")) return ("squirrel", "header");
            if (ContainsAsciiOrUtf16(span, "OfficeClickToRun") ||
                ContainsAsciiOrUtf16(span, "C2RSetup")) return ("office-c2r", "header");
            if (ContainsAscii(span, "IFTW") ||
                ContainsAsciiOrUtf16(span, "JDKInstaller")) return ("jdk", "header");
            if (ContainsAsciiOrUtf16(span, "MicrosoftEdgeWebView2") ||
                ContainsAsciiOrUtf16(span, "EdgeWebView")) return ("edgewebview2", "header");
            if (ContainsAsciiOrUtf16(span, "Visual C++ Redistributable") ||
                ContainsAsciiOrUtf16(span, "VisualCppRedist")) return ("vcredist", "header");

            return ("exe", "extension");
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static ReadOnlyMemory<byte> ReadHeader(string filePath, int maxBytes)
        {
            try
            {
                using var fs = File.OpenRead(filePath);
                int length = (int)Math.Min(fs.Length, maxBytes);
                if (length < 8) return ReadOnlyMemory<byte>.Empty;

                var buf = new byte[length];
                int read = 0;
                while (read < length)
                {
                    int n = fs.Read(buf, read, length - read);
                    if (n == 0) break;
                    read += n;
                }
                return buf.AsMemory(0, read);
            }
            catch { return ReadOnlyMemory<byte>.Empty; }
        }

        private static ReadOnlyMemory<byte> ReadTail(string filePath, int maxBytes)
        {
            try
            {
                using var fs = File.OpenRead(filePath);
                if (fs.Length < 16) return ReadOnlyMemory<byte>.Empty;

                long startPos = Math.Max(0, fs.Length - maxBytes);
                int length = (int)(fs.Length - startPos);
                fs.Seek(startPos, SeekOrigin.Begin);

                var buf = new byte[length];
                int read = 0;
                while (read < length)
                {
                    int n = fs.Read(buf, read, length - read);
                    if (n == 0) break;
                    read += n;
                }
                return buf.AsMemory(0, read);
            }
            catch { return ReadOnlyMemory<byte>.Empty; }
        }

        private static bool ContainsAscii(ReadOnlySpan<byte> data, string needle)
        {
            if (needle.Length == 0 || data.Length < needle.Length) return false;
            Span<byte> nb = stackalloc byte[needle.Length];
            for (int i = 0; i < needle.Length; i++) nb[i] = (byte)needle[i];
            return data.IndexOf(nb) >= 0;
        }

        private static bool ContainsUtf16LE(ReadOnlySpan<byte> data, string needle)
        {
            if (needle.Length == 0) return false;
            int byteLen = needle.Length * 2;
            if (data.Length < byteLen) return false;
            Span<byte> nb = stackalloc byte[byteLen];
            for (int i = 0; i < needle.Length; i++)
            {
                char ch = needle[i];
                nb[i * 2] = (byte)(ch & 0xFF);
                nb[i * 2 + 1] = (byte)(ch >> 8);
            }
            return data.IndexOf(nb) >= 0;
        }

        private static bool ContainsAsciiOrUtf16(ReadOnlySpan<byte> data, string needle) =>
            ContainsAscii(data, needle) || ContainsUtf16LE(data, needle);

        // ── Silent args ───────────────────────────────────────────────────────

        internal static string[]? GetDefaultSilentArgs(string installType) => installType switch
        {
            "msi" => new[] { "/quiet", "/norestart" },
            "msp" => new[] { "/quiet", "/norestart" },
            "inno" => new[] { "/SP-", "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART" },
            "sharex" => new[] { "/VERYSILENT", "/NORUN" },
            "git-inno" => new[] { "/VERYSILENT", "/NORESTART", "/NOCANCEL", "/SP-",
                                     "/CLOSEAPPLICATIONS", "/RESTARTAPPLICATIONS" },
            "unigetui" => new[] { "/SP", "/VERYSILENT", "/SUPPRESSMSGBOXES",
                                     "/NORESTART", "/NoAutoStart", "/ALLUSERS", "/LANG=english" },
            "vscode-inno" => new[] { "/SP-", "/VERYSILENT", "/SUPPRESSMSGBOXES",
                                     "/NORESTART", "/MERGETASKS=!runcode" },
            "netfxtool" => new[] { "/q", "/n" },
            "nsis" => new[] { "/S" },
            "squirrel" => new[] { "--silent" },
            "burn" => new[] { "/quiet", "/norestart" },
            "office-c2r" => new[] { "/quiet" },
            "dxcab" => new[] { "/Q", "/T:{tempdir}" },
            "dxweb" => new[] { "/Q" },
            "jdk" => new[] { "/s" },
            "edgewebview2" => new[] { "/silent", "/install" },
            "vcredist" => new[] { "/ai", "/gm2" },
            "vcredist-ms" => new[] { "/install", "/quiet", "/norestart" },
            _ => null,
        };

        /// <summary>
        /// Detects whether a file needs administrator rights: Windows Installer files, and programs that ask in their
        /// UAC application manifest (requireAdministrator / highestAvailable).
        /// Never throws — returns false on any read error.
        /// </summary>
        private static bool DetectRequiresAdmin(string filePath)
        {
            try
            {
                // The installer runs every one of these as administrator, so the package asks once at the start.
                if (Path.GetExtension(filePath).ToLowerInvariant() is ".msi" or ".msp") return true;

                if (PeDetector.ReadManifest(filePath) is { } manifest)
                    return manifest.Contains("requireAdministrator") || manifest.Contains("highestAvailable");

                // A file that Windows cannot load, such as a damaged one.
                var span = ReadHeader(filePath, ScanSize).Span;
                return ContainsAscii(span, "requireAdministrator") || ContainsAscii(span, "highestAvailable");
            }
            catch { return false; }
        }

        private static int GetDefaultTimeout(string installType, string filePath)
        {
            if (installType == "office-c2r") return 5;
            if (installType == "dxcab") return 5;
            if (installType == "dxweb") return 5;
            if (installType == "jdk") return 30;
            if (installType == "vcredist") return 10;
            if (installType is "sharex" or "git-inno" or "unigetui" or "vscode-inno") return 10;
            if (installType == "netfxtool") return 15;
            if (installType == "edgewebview2") return 15;
            try
            {
                double mb = new FileInfo(filePath).Length / (1024.0 * 1024.0);
                if (mb > 500) return 60;
                if (mb > 100) return 30;
            }
            catch { }
            return 10;
        }

        private static readonly HashSet<string> _windowsSystemNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Microsoft® Windows® Operating System",
            "Microsoft Windows Operating System",
            "Windows® Internet Explorer",
            "Windows Internet Explorer",
            "Internet Explorer",
            "Microsoft® Visual C++",
            "Microsoft Visual C++",
            "Microsoft® .NET Framework",
            "Microsoft .NET Framework",
            "Microsoft® Windows® Operating System Setup",
        };

        // ── SplitArgs helper ──────────────────────────────────────────────────────

        /// <summary>
        /// Splits a user-entered args string into an array the stub can pass to
        /// Process.Start(). Respects double-quoted tokens.
        /// Example: "/S /D=\"C:\\My App\""  →  ["/S", "/D=\"C:\\My App\""]
        /// </summary>
        private static string[] SplitArgs(string raw)
        {
            var args = new List<string>();
            var current = new System.Text.StringBuilder();
            bool inQuote = false;
            foreach (char c in raw.Trim())
            {
                if (c == '"') { inQuote = !inQuote; current.Append(c); }
                else if (c == ' ' && !inQuote)
                {
                    if (current.Length > 0) { args.Add(current.ToString()); current.Clear(); }
                }
                else current.Append(c);
            }
            if (current.Length > 0) args.Add(current.ToString());
            return args.ToArray();
        }

        /// <summary>
        /// The name in the file itself, as the file list shows it, else the file name. Never throws.
        /// </summary>
        private static string ResolveDisplayName(string filePath) =>
            AppInfo.ReadName(filePath) ?? Path.GetFileNameWithoutExtension(filePath);

        /// <summary>ProductName (if not a Windows system component) → FileDescription → null.</summary>
        internal static string? ProductName(FileVersionInfo vi) =>
            !string.IsNullOrWhiteSpace(vi.ProductName) && !_windowsSystemNames.Contains(vi.ProductName.Trim()) ? vi.ProductName.Trim()
            : string.IsNullOrWhiteSpace(vi.FileDescription) ? null : vi.FileDescription.Trim();
    }

    // ── Manifest models ───────────────────────────────────────────────────────

    /// <summary>
    /// Root manifest object serialized to <c>packitmeta.json</c> and embedded
    /// in the package ZIP. The stub deserializes this at runtime.
    /// </summary>
    public class PackageManifest
    {
        [JsonPropertyName("packageName")]
        public string PackageName { get; set; } = "MySoftwareBundle";

        /// <summary>Shown in the package window instead of the package name.</summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        [JsonPropertyName("welcomeText")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? WelcomeText { get; set; }

        /// <summary>A PNG, shown above the welcome text.</summary>
        [JsonPropertyName("picture")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public byte[]? Picture { get; set; }

        [JsonPropertyName("version")]
        public string Version { get; set; } = "1.0";

        [JsonPropertyName("files")]
        public List<ManifestFile> Files { get; set; } = new();

        [JsonPropertyName("cleanup")]
        public bool Cleanup { get; set; } = true;

        [JsonPropertyName("autoUpdateScript")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AutoUpdateScript { get; set; }

        [JsonPropertyName("sha256Checksum")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SHA256Checksum { get; set; }

        [JsonPropertyName("requiresAdmin")]
        public bool RequiresAdmin { get; set; } = false;

        /// <summary>
        /// Shortcuts to create on the end-user's machine after all installers finish.
        /// Null when no shortcuts were configured — existing packages without this
        /// field deserialize safely (the stub skips shortcut creation).
        /// </summary>
        [JsonPropertyName("shortcuts")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<ManifestShortcut>? Shortcuts { get; set; }
    }

        /// <summary>Describes a single installer file in the package.</summary>
        public class ManifestFile
        {
            [JsonPropertyName("name")]
            public string Name { get; set; } = "";

            [JsonPropertyName("installType")]
            public string InstallType { get; set; } = "exe";

            [JsonPropertyName("silentArgs")]
            public string[]? SilentArgs { get; set; }

            [JsonPropertyName("customArgs")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? CustomArgs { get; set; }

            [JsonPropertyName("requiresAdmin")]
            public bool RequiresAdmin { get; set; } = false;

            [JsonPropertyName("installOrder")]
            public int InstallOrder { get; set; } = 0;

            [JsonPropertyName("timeoutMinutes")]
            public int TimeoutMinutes { get; set; } = 10;

            /// <summary>
            /// How the install type was determined:
            /// "extension" — inferred from file extension (lower confidence),
            /// "header"    — confirmed by PE binary signature (reliable),
            /// "manifest"  — explicitly set by the user (authoritative).
            /// </summary>
            [JsonPropertyName("detectionSource")]
            public string DetectionSource { get; set; } = "extension";

            /// <summary>Optional free-text note set in the PackItPro UI.</summary>
            [JsonPropertyName("notes")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? Notes { get; set; }

            /// <summary>
            /// Human-readable product name from FileVersionInfo.
            /// Null means the stub falls back to the raw filename.
            /// </summary>
            [JsonPropertyName("displayName")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? DisplayName { get; set; }

            /// <summary>
            /// VirusTotal result recorded at packaging time.
            /// "clean" | "infected" | null (not scanned).
            /// </summary>
            [JsonPropertyName("scanResult")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? ScanResult { get; set; }

            /// <summary>Starts unticked.</summary>
            [JsonPropertyName("optional")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public bool? Optional { get; set; }

            /// <summary>When it fails, the apps after it are not installed.</summary>
            [JsonPropertyName("mustWork")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public bool? MustWork { get; set; }

            /// <summary>"x64" or "arm64": only for PCs with this processor.</summary>
            [JsonPropertyName("onlyFor")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? OnlyFor { get; set; }

            [JsonPropertyName("needsWindows11")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public bool? NeedsWindows11 { get; set; }

            /// <summary>The heading above the app in the package window.</summary>
            [JsonPropertyName("group")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? Group { get; set; }

            [JsonPropertyName("detect")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public DetectInfo? Detect { get; set; }
        }

    /// <summary>How Windows lists the app once it is installed.</summary>
    public class DetectInfo
    {
        /// <summary>Name of the key under "Uninstall" in the registry; for an .msi its product code.</summary>
        [JsonPropertyName("productCode")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ProductCode { get; set; }

        /// <summary>The same for all versions of an .msi.</summary>
        [JsonPropertyName("upgradeCode")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? UpgradeCode { get; set; }

        [JsonPropertyName("version")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Version { get; set; }
    }

    /// <summary>
    /// Describes a Windows shortcut (.lnk) the stub creates after all
    /// installers have run successfully.
    /// </summary>
    public class ManifestShortcut
    {
        /// <summary>Shortcut display name (without the .lnk extension).</summary>
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        /// <summary>
        /// Path to the target executable. Supports %ENV% variables, e.g.
        /// <c>%ProgramFiles%\MyApp\app.exe</c>.
        /// </summary>
        [JsonPropertyName("targetPath")]
        public string TargetPath { get; set; } = "";

        /// <summary>Optional command-line arguments passed to the target.</summary>
        [JsonPropertyName("arguments")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Arguments { get; set; }

        /// <summary>Optional tooltip text shown in the shortcut's Properties dialog.</summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// Destination folder string: "Desktop" | "StartMenu" | "Startup".
        /// Matches the values of <c>ShortcutLocation</c> in the Models namespace.
        /// </summary>
        [JsonPropertyName("location")]
        public string Location { get; set; } = "Desktop";
    }
}