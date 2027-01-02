// PackItPro/ViewModels/CommandHandlers/SettingsHandler.cs
using PackItPro.Localization;
using Avalonia.Threading;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.Services.Logging;
using PackItPro.Views;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PackItPro.ViewModels.CommandHandlers
{
    /// <summary>
    /// Handles Settings-related commands and provides debounced auto-save.
    /// </summary>
    public class SettingsHandler : CommandHandlerBase
    {
        private readonly SettingsViewModel _settings;
        private readonly StatusViewModel _status;
        private readonly ErrorViewModel _error;
        private readonly VirusTotalClient? _virusTotalClient;
        private readonly TrustStore? _trustStore;
        private readonly string _cacheFilePath;
        private readonly string _appDataDir;
        private readonly ILogService _log;

        // P1 FIX: Debounce timer for settings auto-save
        private DispatcherTimer? _saveDebounceTimer;
        private const int DebounceDelayMs = 500;

        public ICommand SetOutputLocationCommand { get; }
        public ICommand SetVirusApiKeyCommand { get; }
        public ICommand DeleteVirusApiKeyCommand { get; }
        public ICommand ClearCacheCommand { get; }
        public ICommand ExportLogsCommand { get; }
        public ICommand PackItProSettingsCommand { get; }
        public ICommand ExportSettingsCommand { get; }
        public ICommand ImportSettingsCommand { get; }
        public ICommand ChoosePictureCommand { get; }
        public ICommand RemovePictureCommand { get; }
        public ICommand ViewCacheCommand { get; }

        public SettingsHandler(
            SettingsViewModel settings,
            StatusViewModel status,
            ErrorViewModel error,
            VirusTotalClient? virusTotalClient,
            TrustStore? trustStore,
            string cacheFilePath,
            string appDataDir,
            ILogService log)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _status = status ?? throw new ArgumentNullException(nameof(status));
            _error = error ?? throw new ArgumentNullException(nameof(error));
            _virusTotalClient = virusTotalClient;
            _trustStore = trustStore;
            _cacheFilePath = cacheFilePath ?? throw new ArgumentNullException(nameof(cacheFilePath));
            _appDataDir = appDataDir ?? throw new ArgumentNullException(nameof(appDataDir));
            _log = log ?? throw new ArgumentNullException(nameof(log));

            SetOutputLocationCommand = new RelayCommand(async _ => await ExecuteSetOutputLocationAsync());
            SetVirusApiKeyCommand = new AsyncRelayCommand(ExecuteSetVirusApiKeyAsync);
            DeleteVirusApiKeyCommand = new AsyncRelayCommand(ExecuteDeleteVirusApiKeyAsync);
            ClearCacheCommand = new AsyncRelayCommand(ExecuteClearCacheAsync);
            ExportLogsCommand = new AsyncRelayCommand(ExecuteExportLogsAsync);
            PackItProSettingsCommand = new AsyncRelayCommand(ExecutePackItProSettingsAsync);
            ViewCacheCommand = new AsyncRelayCommand(ExecuteViewCacheAsync);
            ExportSettingsCommand = new AsyncRelayCommand(_ => ExportSettingsAsync());
            ChoosePictureCommand = new AsyncRelayCommand(_ => ChoosePictureAsync());
            RemovePictureCommand = new RelayCommand(_ => _settings.UsePicture(null));
            ImportSettingsCommand = new AsyncRelayCommand(_ => ImportSettingsAsync(), _ => !_status.IsBusy);

            // P1 FIX: Subscribe to settings changes for debounced auto-save
            _settings.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(SettingsViewModel.OnlyScanExecutables) ||
                    e.PropertyName == nameof(SettingsViewModel.AutoRemoveInfectedFiles) ||
                    e.PropertyName == nameof(SettingsViewModel.MinimumDetectionsToFlag) ||
                    e.PropertyName == nameof(SettingsViewModel.IncludeWingetUpdateScript) ||
                    e.PropertyName == nameof(SettingsViewModel.RequiresAdmin) ||
                    e.PropertyName == nameof(SettingsViewModel.ScanWithVirusTotal) ||
                    e.PropertyName == nameof(SettingsViewModel.CompressionLevel) ||
                    e.PropertyName == nameof(SettingsViewModel.ScanOnAdd) ||
                    e.PropertyName == nameof(SettingsViewModel.MaxFilesInList) ||
                    e.PropertyName == nameof(SettingsViewModel.OutputLocation) ||
                    e.PropertyName == nameof(SettingsViewModel.OutputFileName))
                {
                    ScheduleDebouncedSave();
                }
            };
        }

        /// <summary>
        /// Schedules settings to be saved after a debounce delay.
        /// If another property changes within the delay, the timer resets.
        /// This prevents multiple disk writes when the user rapidly changes settings.
        /// </summary>
        private void ScheduleDebouncedSave()
        {
            _saveDebounceTimer?.Stop();
            _saveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(DebounceDelayMs) };
            _saveDebounceTimer.Tick += async (s, e) =>
            {
                _saveDebounceTimer?.Stop();
                _settings.SaveSettings();
                _log.Debug("Settings auto-saved (debounced)");
            };
            _saveDebounceTimer.Start();
        }

        public override void Dispose()
        {
            _saveDebounceTimer?.Stop();
            _saveDebounceTimer = null;
            base.Dispose();
        }

        // ── Output Location ───────────────────────────────────────────────────

        private async Task ExecuteSetOutputLocationAsync()
        {
            string? folder = await Dialogs.PickFolderAsync(
                L.T("Select output folder for packages"), _settings.OutputLocation);
            if (!string.IsNullOrWhiteSpace(folder)) await UseOutputLocationAsync(folder);
        }

        private async Task UseOutputLocationAsync(string folder)
        {
            try
            {
                // Write-permission test
                var testFile = Path.Combine(folder, $"packitpro_test_{Guid.NewGuid()}.tmp");
                await File.WriteAllTextAsync(testFile, "test");
                File.Delete(testFile);

                _settings.OutputLocation = folder;
                _settings.SaveSettings();
                _status.Message = L.T("Output location set to: {0}", folder);
                _log.Info($"Output location changed to: {folder}");

                await Task.Delay(3000);
                // Not while a pack or scan has started: this would mark it as finished.
                if (!_status.IsBusy) _status.SetStatusReady();
            }
            catch (UnauthorizedAccessException)
            {
                _error.ShowError(L.T("Cannot write to selected folder. Please choose a location with write permissions."));
            }
            catch (Exception ex)
            {
                _log.Error("Output location validation failed", ex);
                _error.ShowError(L.T("Invalid output location: {0}", ex.Message));
            }
        }

        // ── VirusTotal API Key ────────────────────────────────────────────────

        private async Task ExecuteSetVirusApiKeyAsync(object? parameter)
        {
            var dialog = new VirusApiKeyWindow(_settings.VirusTotalApiKey);
            if (!await dialog.ShowModalAsync<bool>(null)) return;

            var key = dialog.ApiKey?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(key))
            {
                _error.ShowError(L.T("API key cannot be empty."));
                return;
            }

            if (key.Length != 64)
            {
                _error.ShowError(
                    L.T("VirusTotal API keys must be exactly 64 characters long.\n\n" +
                    "Get your free key at: https://www.virustotal.com/gui/user-settings/apikey"));
                return;
            }

            if (!TryStoreKey(key)) return;
            _virusTotalClient?.SetApiKey(key);
            _settings.SaveSettings();

            await AlertDialog.ShowAsync(
                Dialogs.Owner,
                L.T("API Key Saved"),
                L.T("Your VirusTotal API key was saved successfully.\n\n" +
                "It is stored encrypted on this PC and sent only to VirusTotal."),
                kind: AlertDialog.Kind.Success);

            _log.Info("VirusTotal API key updated.");
        }

        private bool TryStoreKey(string key)
        {
            try
            {
                _settings.VirusTotalApiKey = key;
                return true;
            }
            catch (Exception ex)
            {
                _log.Error("The VirusTotal key file could not be changed", ex);
                _error.ShowError(L.T("The key file could not be changed: {0}", ex.Message));
                return false;
            }
        }

        // ── Delete VirusTotal API Key ─────────────────────────────────────────

        private async Task ExecuteDeleteVirusApiKeyAsync(object? parameter)
        {
            if (!CredentialStore.HasStoredKey())
            {
                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("No Key Found"),
                    L.T("No VirusTotal API key is currently stored."),
                    kind: AlertDialog.Kind.Info);
                return;
            }

            bool confirmed = await ConfirmDialog.ShowAsync(
                Dialogs.Owner,
                L.T("Delete API Key"),
                L.T("Are you sure you want to delete the stored VirusTotal API key?\n\n" +
                "Scanning will be disabled until a new key is entered."),
                confirmLabel: L.T("Delete"),
                cancelLabel: L.T("Keep"),
                kind: ConfirmDialog.Kind.Danger);

            if (!confirmed) return;

            if (!TryStoreKey("")) return;
            _virusTotalClient?.SetApiKey("");
            _settings.SaveSettings();

            _log.Info("VirusTotal API key deleted.");

            await AlertDialog.ShowAsync(
                Dialogs.Owner,
                L.T("Key Deleted"),
                L.T("VirusTotal API key deleted successfully."),
                kind: AlertDialog.Kind.Success);
        }

        // ── Clear Cache ───────────────────────────────────────────────────────

        private async Task ExecuteClearCacheAsync(object? parameter)
        {
            string detail = "";
            if (File.Exists(_cacheFilePath))
            {
                var size = new FileInfo(_cacheFilePath).Length;
                detail = L.T("Cache file: {0}", L.FormatBytes(size));
            }

            bool confirmed = await ConfirmDialog.ShowAsync(
                Dialogs.Owner,
                L.T("Clear Scan Cache"),
                L.T("All cached VirusTotal scan results will be deleted.\n\n" +
                "The next scan will re-submit every file to VirusTotal."),
                confirmLabel: L.T("Clear"),
                cancelLabel: L.T("Cancel"),
                kind: ConfirmDialog.Kind.Warning);

            if (!confirmed) return;

            try
            {
                _virusTotalClient?.ClearCache();
                if (File.Exists(_cacheFilePath))
                    File.Delete(_cacheFilePath);

                _log.Info("VirusTotal scan cache cleared.");

                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("Cache Cleared"),
                    L.T("Scan cache cleared successfully."),
                    kind: AlertDialog.Kind.Success);
            }
            catch (Exception ex)
            {
                _log.Error("Cache clear failed", ex);
                _error.ShowError(L.T("Failed to clear cache: {0}", ex.Message));
            }
        }

        // ── Export Logs ───────────────────────────────────────────────────────

        private async Task ExecuteExportLogsAsync(object? parameter)
        {
            string? logPath = LogConfig.CurrentFile();
            if (logPath == null)
            {
                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("No Logs Found"),
                    L.T("No log file has been created yet."),
                    detail: L.T("Looked in:\n{0}", LogConfig.LogDir),
                    kind: AlertDialog.Kind.Info);
                return;
            }

            string? target = await Dialogs.SaveFileAsync(
                L.T("Export Logs"),
                $"PackItPro_Log_{DateTime.Now:yyyyMMdd_HHmmss}.log",
                "log",
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Dialogs.FileType(L.T("Log Files"), "*.log"),
                Dialogs.FileType(L.T("Text Files"), "*.txt"),
                Dialogs.FileType(L.T("All Files"), "*.*"));
            if (target == null) return;

            try
            {
                File.Copy(logPath, target, overwrite: true);
                _log.Info($"Log exported to: {target}");

                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("Export Successful"),
                    L.T("Log file exported successfully."),
                    detail: target,
                    kind: AlertDialog.Kind.Success);
            }
            catch (Exception ex)
            {
                _log.Error("Log export failed", ex);
                _error.ShowError(L.T("Failed to export log: {0}", ex.Message));
            }
        }

        // ── PackItPro Settings ────────────────────────────────────────────────

        private async Task ExecutePackItProSettingsAsync(object? parameter)
        {
            var settingsPath = Path.Combine(_appDataDir, "settings.json");

            var window = new PackItProSettingsWindow(_settings.SettingsModel, settingsPath, _trustStore);
            if (!await window.ShowModalAsync<bool>(null)) return;

            // Apply editable fields back to ViewModel
            // A name that was typed, or came with a project, stays.
            bool usual = _settings.OutputFileName == _settings.SettingsModel.DefaultFileName;
            _settings.SettingsModel.DefaultFileName = window.DefaultFileName;
            if (usual) _settings.OutputFileName = window.DefaultFileName;
            _settings.MinimumDetectionsToFlag = window.MinDetections;
            _settings.MaxFilesInList = window.MaxFiles;
            _settings.ScanOnAdd = window.ScanOnAdd;

            _settings.SaveSettings();
            _log.Info("Advanced settings saved via PackItProSettingsWindow.");
            // Not awaited: it ends some seconds later, and the window must open again before that. It reports its own errors.
            if (window.OutputLocation != (_settings.OutputLocation ?? "")) _ = UseOutputLocationAsync(window.OutputLocation);
        }

        // ── Export and import of the settings ─────────────────────────────────

        private static Avalonia.Platform.Storage.FilePickerFileType SettingsType => Dialogs.FileType(L.T("PackItPro Settings"), "*.json");

        private async Task ExportSettingsAsync()
        {
            string? path = await Dialogs.SaveFileAsync(L.T("Export Settings"), "PackItPro-Settings", "json", _settings.OutputLocation, SettingsType);
            if (path == null) return;
            try
            {
                _settings.Export(path);
                _log.Info($"Settings exported: {path}");
                if (!_status.IsBusy) _status.SetStatusSuccess(L.T("Settings exported. The VirusTotal key is not in the file."));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.Error("The settings could not be exported", ex);
                _error.ShowError(L.T("Could not export the settings.\n\n{0}", ex.Message));
            }
        }

        private async Task ImportSettingsAsync()
        {
            var picked = await Dialogs.OpenFilesAsync(L.T("Import Settings"), multiple: false, startFolder: null, SettingsType);
            if (picked.Length == 0) return;
            try
            {
                _settings.Import(picked[0]);
                _log.Info($"Settings imported: {picked[0]}");
                _status.SetStatusSuccess(L.T("Settings imported."));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                _log.Warning($"Settings not imported: {ex.Message}");
                _error.ShowError(L.T("Could not import the settings.\n\n{0}", ex.Message));
            }
        }

        // ── Picture of the package window ─────────────────────────────────────

        private async Task ChoosePictureAsync()
        {
            var picked = await Dialogs.OpenFilesAsync(L.T("Choose a Picture"), multiple: false, startFolder: null, Dialogs.FileType(L.T("Pictures"), PackagePicture.Patterns));
            if (picked.Length == 0) return;
            try { _settings.UsePicture(picked[0]); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                _log.Warning($"Picture not used: {ex.Message}");
                _error.ShowError(L.T("Could not use the picture.\n\n{0}", ex.Message));
            }
        }

        // ── View Cache ────────────────────────────────────────────────────────

        private async Task ExecuteViewCacheAsync(object? parameter)
        {
            if (!File.Exists(_cacheFilePath))
            {
                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("Cache Empty"),
                    L.T("No scan cache exists yet.\n\n" +
                    "The cache is created automatically after your first VirusTotal scan."),
                    kind: AlertDialog.Kind.Info);
                return;
            }

            try
            {
                var fileInfo = new FileInfo(_cacheFilePath);
                string json = File.ReadAllText(_cacheFilePath);
                int entryCount;
                using (var cache = JsonDocument.Parse(json)) entryCount = cache.RootElement.GetArrayLength();

                var window = new CacheViewWindow(
                    entryCount,
                    fileInfo.Length,
                    fileInfo.LastWriteTime,
                    _cacheFilePath);
                await window.ShowModalAsync<object>(null);
            }
            catch (Exception ex)
            {
                _log.Error("View cache failed", ex);
                _error.ShowError(L.T("Failed to read cache: {0}", ex.Message));
            }
        }
    }
}