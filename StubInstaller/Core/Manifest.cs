// StubInstaller/Manifest.cs
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace StubInstaller
{
    public class PackageManifest
    {
        [JsonPropertyName("packageName")]
        public string PackageName { get; set; } = "MySoftwareBundle";

        /// <summary>Shown instead of the package name when the packager wrote one.</summary>
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("welcomeText")]
        public string? WelcomeText { get; set; }

        /// <summary>A PNG, shown above the welcome text.</summary>
        [JsonPropertyName("picture")]
        public byte[]? Picture { get; set; }

        [JsonPropertyName("version")]
        public string Version { get; set; } = "1.0";

        [JsonPropertyName("sha256Checksum")]
        public string? SHA256Checksum { get; set; }

        [JsonPropertyName("files")]
        public List<ManifestFile> Files { get; set; } = new();

        /// <summary>When set, the window offers to update the apps of the PC at the end. See WingetUpdate.</summary>
        [JsonPropertyName("autoUpdateScript")]
        public string? AutoUpdateScript { get; set; }

        [JsonPropertyName("requiresAdmin")]
        public bool RequiresAdmin { get; set; } = false;

        [JsonPropertyName("cleanup")]
        public bool Cleanup { get; set; } = true;

        /// <summary>Shortcuts to create once the apps are installed. Null when the packager defined none.</summary>
        [JsonPropertyName("shortcuts")]
        public List<ManifestShortcut>? Shortcuts { get; set; }
    }

    public class ManifestFile
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("installType")]
        public string InstallType { get; set; } = "exe";

        [JsonPropertyName("silentArgs")]
        public string[]? SilentArgs { get; set; }

        [JsonPropertyName("customArgs")]
        public string? CustomArgs { get; set; }

        [JsonPropertyName("requiresAdmin")]
        public bool RequiresAdmin { get; set; } = false;

        [JsonPropertyName("installOrder")]
        public int InstallOrder { get; set; } = 0;

        [JsonPropertyName("timeoutMinutes")]
        public int TimeoutMinutes { get; set; } = 10;

        /// <summary>
        /// How InstallType was determined by PackItPro at packaging time:
        ///   "extension" — inferred from file extension only (⚠ lower confidence)
        ///   "header"    — confirmed by PE binary signature scan (✅ reliable)
        ///   "manifest"  — explicitly set by the user in PackItPro UI (✅ authoritative)
        /// Defaults to "extension" so packages built before this field was added
        /// still deserialize correctly — the stub treats missing as extension-level.
        /// </summary>
        [JsonPropertyName("detectionSource")]
        public string DetectionSource { get; set; } = "extension";

        /// <summary>
        /// Optional user note set in PackItPro UI. Informational only —
        /// the stub does not act on it but it round-trips through the manifest.
        /// </summary>
        [JsonPropertyName("notes")]
        public string? Notes { get; set; }

        /// <summary>
        /// Human-readable display name for the stub UI, populated by PackItPro
        /// from FileVersionInfo.ProductName at packaging time.
        /// Null when packaging with an older PackItPro — stub falls back to
        /// Name (the raw filename) in that case.
        /// </summary>
        [JsonPropertyName("displayName")]
        public string? DisplayName { get; set; }

        /// <summary>
        /// VirusTotal scan result recorded by PackItPro at packaging time.
        /// "clean" = no detections, "infected" = detections found, null = not scanned.
        /// Displayed in the stub UI — does not block installation.
        /// </summary>
        [JsonPropertyName("scanResult")]
        public string? ScanResult { get; set; }

        /// <summary>Starts unticked.</summary>
        [JsonPropertyName("optional")]
        public bool? Optional { get; set; }

        /// <summary>When it fails, the apps after it are not installed.</summary>
        [JsonPropertyName("mustWork")]
        public bool? MustWork { get; set; }

        /// <summary>"x64" or "arm64": only for PCs with this processor. See ThisPc.</summary>
        [JsonPropertyName("onlyFor")]
        public string? OnlyFor { get; set; }

        [JsonPropertyName("needsWindows11")]
        public bool? NeedsWindows11 { get; set; }

        /// <summary>The heading above the app in the list.</summary>
        [JsonPropertyName("group")]
        public string? Group { get; set; }

        /// <summary>How to recognize the app when it is already installed. Null when PackItPro did not know.</summary>
        [JsonPropertyName("detect")]
        public DetectInfo? Detect { get; set; }

        /// <summary>
        /// Returns the best available display name: DisplayName if set,
        /// otherwise filename without extension. Never null or empty.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string ResolvedDisplayName =>
            !string.IsNullOrWhiteSpace(DisplayName)
                ? DisplayName
                : System.IO.Path.GetFileNameWithoutExtension(Name);
    }

    public class DetectInfo
    {
        /// <summary>Name of the key under "Uninstall" in the registry; for an .msi its product code.</summary>
        [JsonPropertyName("productCode")]
        public string? ProductCode { get; set; }

        /// <summary>The same for all versions of an .msi.</summary>
        [JsonPropertyName("upgradeCode")]
        public string? UpgradeCode { get; set; }

        /// <summary>The version in the package.</summary>
        [JsonPropertyName("version")]
        public string? Version { get; set; }
    }
}