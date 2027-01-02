// PackItPro/ViewModels/SettingsViewModel.cs
using Avalonia.Media.Imaging;
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.Services.Logging;
using Serilog;
using System;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace PackItPro.ViewModels
{
    public class SettingsViewModel : INotifyPropertyChanged
    {
        public AppSettings SettingsModel { get; }

        private readonly string _settingsFilePath;
        private string? _virusTotalApiKey;

        // API key is stored via DPAPI (CredentialStore), never in settings.json as plaintext.
        public string VirusTotalApiKey
        {
            get => _virusTotalApiKey ?? "";
            set
            {
                LogRedactor.HideApiKey(value);
                CredentialStore.SaveVirusTotalKey(value); // throws when it fails; the old key then stays
                _virusTotalApiKey = value;
                OnPropertyChanged();
            }
        }

        public string OutputLocation
        {
            get => SettingsModel.OutputLocation;
            set
            {
                SettingsModel.OutputLocation = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(OutputPreview));
            }
        }

        public string OutputFileName
        {
            get => SettingsModel.OutputFileName;
            set
            {
                SettingsModel.OutputFileName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(OutputPreview));
            }
        }

        public string PackageTitle
        {
            get => SettingsModel.PackageTitle;
            set { SettingsModel.PackageTitle = value ?? ""; OnPropertyChanged(); }
        }

        public string WelcomeText
        {
            get => SettingsModel.WelcomeText;
            set { SettingsModel.WelcomeText = value ?? ""; OnPropertyChanged(); }
        }

        // ── Picture of the package being made; not kept for the next start ────

        public string? PicturePath { get; private set; }
        public string PictureName => Path.GetFileName(PicturePath) ?? "";

        /// <summary>What goes into the package: read when it was chosen, so it is what the preview shows.</summary>
        public byte[]? PicturePng { get; private set; }
        public Bitmap? Picture { get; private set; }

        /// <summary>Null takes the picture out. Throws what PackagePicture.Read throws; the picture before then stays.</summary>
        public void UsePicture(string? path)
        {
            byte[]? png = path == null ? null : PackagePicture.Read(path);
            (PicturePath, PicturePng, Picture) = (path, png, png == null ? null : new Bitmap(new MemoryStream(png)));
            OnPropertyChanged(nameof(Picture));
            OnPropertyChanged(nameof(PictureName));
        }

        /// <summary>
        /// Preview of the output file path shown under the Output Location field.
        /// Updates whenever OutputLocation or OutputFileName changes.
        /// </summary>
        public string OutputPreview
        {
            get
            {
                try
                {
                    var dir = string.IsNullOrWhiteSpace(OutputLocation)
                        ? Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
                        : OutputLocation;
                    var name = string.IsNullOrWhiteSpace(OutputFileName) ? "Package" : OutputFileName;
                    return Path.Combine(dir, name + ".exe");
                }
                catch { return ""; }
            }
        }

        public bool OnlyScanExecutables
        {
            get => SettingsModel.OnlyScanExecutables;
            set { SettingsModel.OnlyScanExecutables = value; OnPropertyChanged(); }
        }

        public bool AutoRemoveInfectedFiles
        {
            get => SettingsModel.AutoRemoveInfectedFiles;
            set { SettingsModel.AutoRemoveInfectedFiles = value; OnPropertyChanged(); }
        }

        public int MinimumDetectionsToFlag
        {
            get => SettingsModel.MinimumDetectionsToFlag;
            set { SettingsModel.MinimumDetectionsToFlag = value; OnPropertyChanged(); }
        }

        public bool IncludeWingetUpdateScript
        {
            get => SettingsModel.IncludeWingetUpdateScript;
            set { SettingsModel.IncludeWingetUpdateScript = value; OnPropertyChanged(); }
        }

        public bool RequiresAdmin
        {
            get => SettingsModel.RequiresAdmin;
            set { SettingsModel.RequiresAdmin = value; OnPropertyChanged(); }
        }

        public bool ScanWithVirusTotal
        {
            get => SettingsModel.ScanWithVirusTotal;
            set { SettingsModel.ScanWithVirusTotal = value; OnPropertyChanged(); }
        }

        public int CompressionLevel
        {
            get => SettingsModel.CompressionLevel;
            set { SettingsModel.CompressionLevel = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// When true, a VirusTotal scan is triggered automatically after files are added.
        /// Requires ScanWithVirusTotal = true and a valid API key — checked at call-time.
        /// </summary>
        public bool ScanOnAdd
        {
            get => SettingsModel.ScanOnAdd;
            set { SettingsModel.ScanOnAdd = value; OnPropertyChanged(); }
        }

        public int MaxFilesInList
        {
            get => SettingsModel.MaxFilesInList;
            set { SettingsModel.MaxFilesInList = value; OnPropertyChanged(); }
        }

        public bool ShowWindowSection
        {
            get => SettingsModel.ShowWindowSection;
            set { SettingsModel.ShowWindowSection = value; OnPropertyChanged(); }
        }

        public bool ShowSecuritySection
        {
            get => SettingsModel.ShowSecuritySection;
            set { SettingsModel.ShowSecuritySection = value; OnPropertyChanged(); }
        }

        public bool ShowOptionsSection
        {
            get => SettingsModel.ShowOptionsSection;
            set { SettingsModel.ShowOptionsSection = value; OnPropertyChanged(); }
        }

        public bool ShowSummarySection
        {
            get => SettingsModel.ShowSummarySection;
            set { SettingsModel.ShowSummarySection = value; OnPropertyChanged(); }
        }

        // ── What the closed sections say ──────────────────────────────────────

        /// <summary>The headline of the package window: without a title the name of the package.</summary>
        public string ShownTitle => !string.IsNullOrWhiteSpace(PackageTitle) ? PackageTitle.Trim()
            : string.IsNullOrWhiteSpace(OutputFileName) ? "Package" : OutputFileName;

        public string SecurityText => !ScanWithVirusTotal ? L.T("VirusTotal off")
            : AutoRemoveInfectedFiles ? L.T("VirusTotal on, removes infected files") : L.T("VirusTotal on");

        public string OptionsText => (CompressionLevel switch
        {
            0 => L.T("No compression"),
            2 => L.T("Normal compression"),
            3 => L.T("Maximum compression"),
            _ => L.T("Fast compression"),
        }) + (RequiresAdmin ? " · " + L.T("Administrator") : "");

        /// <summary>After a change of the language.</summary>
        public void RefreshTexts()
        {
            OnPropertyChanged(nameof(SecurityText));
            OnPropertyChanged(nameof(OptionsText));
        }

        public string Language
        {
            get => SettingsModel.Language;
            set
            {
                SettingsModel.Language = value;
                OnPropertyChanged();
                L.Use(value);
                SaveSettings();
            }
        }

        public string ThemeName
        {
            get => SettingsModel.ThemeName;
            set
            {
                SettingsModel.ThemeName = value;
                OnPropertyChanged();
                ThemeService.Apply(value);
                SaveSettings();
            }
        }

        public SettingsViewModel(string settingsFilePath)
        {
            SettingsModel = new AppSettings();
            _settingsFilePath = settingsFilePath ?? throw new ArgumentNullException(nameof(settingsFilePath));
            _virusTotalApiKey = CredentialStore.LoadVirusTotalKey();
            LogRedactor.HideApiKey(_virusTotalApiKey);
        }

        public async Task LoadSettingsAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                if (!string.IsNullOrEmpty(_settingsFilePath) && File.Exists(_settingsFilePath))
                {
                    var json = await File.ReadAllTextAsync(_settingsFilePath, cancellationToken);
                    var loadedSettings = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loadedSettings != null)
                    {
                        // Portable: the folder may only exist on the PC used before; the default is the Desktop of this one.
                        if (!AppPaths.IsPortable || Directory.Exists(loadedSettings.OutputLocation))
                            SettingsModel.OutputLocation = loadedSettings.OutputLocation;
                        SettingsModel.OutputFileName = loadedSettings.DefaultFileName;
                        SettingsModel.ThemeName = loadedSettings.ThemeName;
                        Use(loadedSettings);

                        if (loadedSettings.RecentPackages?.Count > 0)
                            SettingsModel.RecentPackages = loadedSettings.RecentPackages;

                        SettingsModel.KnownProjects = loadedSettings.KnownProjects ?? [];

                        await MigrateLegacyApiKeyIfNeededAsync(json, cancellationToken);
                        OnPropertyChanged(""); // all of them
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                Log.Warning(ex, "The settings could not be loaded; the defaults are used.");
            }
        }

        /// <summary>What the start and an import have in common.</summary>
        private void Use(AppSettings loaded)
        {
            SettingsModel.DefaultFileName = loaded.DefaultFileName;
            SettingsModel.OnlyScanExecutables = loaded.OnlyScanExecutables;
            SettingsModel.AutoRemoveInfectedFiles = loaded.AutoRemoveInfectedFiles;
            SettingsModel.MinimumDetectionsToFlag = Math.Clamp(loaded.MinimumDetectionsToFlag, 1, AppConstants.MaxDetectionsToFlag);
            SettingsModel.IncludeWingetUpdateScript = loaded.IncludeWingetUpdateScript;
            SettingsModel.RequiresAdmin = loaded.RequiresAdmin;
            SettingsModel.ShowWindowSection = loaded.ShowWindowSection;
            SettingsModel.ShowSecuritySection = loaded.ShowSecuritySection;
            SettingsModel.ShowOptionsSection = loaded.ShowOptionsSection;
            SettingsModel.ShowSummarySection = loaded.ShowSummarySection;
            SettingsModel.ScanWithVirusTotal = loaded.ScanWithVirusTotal;
            SettingsModel.CompressionLevel = loaded.CompressionLevel;
            SettingsModel.ScanOnAdd = loaded.ScanOnAdd;
            SettingsModel.MaxFilesInList = Math.Clamp(loaded.MaxFilesInList, AppConstants.MinFilesInList, AppConstants.MaxFilesInList);
            SettingsModel.Language = loaded.Language;
        }

        // ── Export and import ─────────────────────────────────────────────────

        private const int ExportFormat = 1;

        /// <summary>Writes the settings for another PC. The VirusTotal key and the trusted files are not in the model; the lists of this PC are left out.</summary>
        public void Export(string path)
        {
            var settings = JsonSerializer.SerializeToNode(SettingsModel)!.AsObject();
            settings.Remove(nameof(AppSettings.RecentPackages));
            settings.Remove(nameof(AppSettings.KnownProjects));
            var file = new JsonObject { ["Format"] = ExportFormat, ["Settings"] = settings };
            File.WriteAllText(path, file.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <exception cref="InvalidDataException">Not such a file, or one from a newer PackItPro. The message is for the user.</exception>
        public void Import(string path)
        {
            if (new FileInfo(path).Length > 1 << 20) throw new InvalidDataException(L.T("This is not a file with PackItPro settings."));
            AppSettings loaded;
            try
            {
                var file = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
                if ((int?)file?["Format"] > ExportFormat)
                    throw new InvalidDataException(L.T("These settings were exported by a newer PackItPro. Update PackItPro to import them."));
                if ((int?)file?["Format"] != ExportFormat || file?["Settings"] is not JsonObject settings)
                    throw new InvalidDataException(L.T("This is not a file with PackItPro settings."));
                loaded = settings.Deserialize<AppSettings>()!;
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                throw new InvalidDataException(L.T("This is not a file with PackItPro settings."), ex);
            }

            // KnownProjects and RecentPackages in the file are ignored: a known project opens without a question.
            loaded.DefaultFileName ??= "";
            loaded.Language ??= "";
            bool usual = OutputFileName == SettingsModel.DefaultFileName; // a typed name, or that of a project, stays
            Use(loaded);
            if (usual) SettingsModel.OutputFileName = loaded.DefaultFileName;
            // Looking for a folder on another computer would already contact it.
            if (loaded.OutputLocation is { } folder && !folder.StartsWith(@"\\") && !folder.StartsWith("//") && Directory.Exists(folder))
                SettingsModel.OutputLocation = folder;
            if (loaded.ThemeName is { } theme && ThemeService.Apply(theme)) SettingsModel.ThemeName = theme; // a color pack may not be here
            L.Use(loaded.Language);
            SaveSettings();
            OnPropertyChanged(""); // all of them
            OnPropertyChanged(nameof(ScanWithVirusTotal)); // the scan button listens to this one
        }

        private async Task MigrateLegacyApiKeyIfNeededAsync(string jsonContent, CancellationToken ct)
        {
            try
            {
                if (CredentialStore.HasStoredKey()) return;

                using var doc = JsonDocument.Parse(jsonContent);
                if (!doc.RootElement.TryGetProperty("virusTotalApiKey", out var keyElement)) return;

                string? legacyKey = keyElement.GetString();
                if (string.IsNullOrWhiteSpace(legacyKey)) return;

                LogRedactor.HideApiKey(legacyKey);
                CredentialStore.SaveVirusTotalKey(legacyKey);
                _virusTotalApiKey = legacyKey;

                var migratedJson = JsonSerializer.Serialize(
                    SettingsModel,
                    new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(_settingsFilePath, migratedJson, ct);

                Log.Information("The VirusTotal key moved from settings.json to encrypted storage.");
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "The VirusTotal key could not be moved to encrypted storage.");
            }
        }

        /// <summary>
        /// Writes settings.json. The file is about 2 KB, so it is written at once: saves cannot overtake
        /// each other, and closing the window does not lose the last one.
        /// </summary>
        public void SaveSettings()
        {
            try
            {
                var tmp = _settingsFilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(SettingsModel, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(tmp, _settingsFilePath, overwrite: true); // a crash never leaves half a file
            }
            catch (Exception ex)
            {
                Log.Error(ex, "The settings could not be saved.");
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(
            [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            string? text = propertyName switch
            {
                nameof(PackageTitle) or nameof(OutputFileName) => nameof(ShownTitle),
                nameof(ScanWithVirusTotal) or nameof(AutoRemoveInfectedFiles) => nameof(SecurityText),
                nameof(CompressionLevel) or nameof(RequiresAdmin) => nameof(OptionsText),
                _ => null,
            };
            if (text != null) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(text));
        }
    }
}