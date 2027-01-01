// PackItPro/ViewModels/SettingsViewModel.cs
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.Services.Logging;
using Serilog;
using System;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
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
                        SettingsModel.DefaultFileName = loadedSettings.DefaultFileName;
                        SettingsModel.OutputFileName = loadedSettings.DefaultFileName;
                        SettingsModel.OnlyScanExecutables = loadedSettings.OnlyScanExecutables;
                        SettingsModel.AutoRemoveInfectedFiles = loadedSettings.AutoRemoveInfectedFiles;
                        SettingsModel.MinimumDetectionsToFlag = Math.Clamp(loadedSettings.MinimumDetectionsToFlag, 1, AppConstants.MaxDetectionsToFlag);
                        SettingsModel.IncludeWingetUpdateScript = loadedSettings.IncludeWingetUpdateScript;
                        SettingsModel.RequiresAdmin = loadedSettings.RequiresAdmin;
                        SettingsModel.ShowWindowSection = loadedSettings.ShowWindowSection;
                        SettingsModel.ShowSecuritySection = loadedSettings.ShowSecuritySection;
                        SettingsModel.ShowOptionsSection = loadedSettings.ShowOptionsSection;
                        SettingsModel.ShowSummarySection = loadedSettings.ShowSummarySection;
                        SettingsModel.ScanWithVirusTotal = loadedSettings.ScanWithVirusTotal;
                        SettingsModel.CompressionLevel = loadedSettings.CompressionLevel;
                        SettingsModel.ScanOnAdd = loadedSettings.ScanOnAdd;   // NEW
                        SettingsModel.MaxFilesInList = Math.Clamp(loadedSettings.MaxFilesInList,
                            AppConstants.MinFilesInList, AppConstants.MaxFilesInList);
                        SettingsModel.ThemeName = loadedSettings.ThemeName;
                        SettingsModel.Language = loadedSettings.Language;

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