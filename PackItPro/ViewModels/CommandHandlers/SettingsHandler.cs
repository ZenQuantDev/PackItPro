// PackItPro/ViewModels/CommandHandlers/SettingsHandler.cs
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
                "Select output folder for packages", _settings.OutputLocation);
            if (string.IsNullOrWhiteSpace(folder)) return;

            try
            {
                // Write-permission test
                var testFile = Path.Combine(folder, $"packitpro_test_{Guid.NewGuid()}.tmp");
                await File.WriteAllTextAsync(testFile, "test");
                File.Delete(testFile);

                _settings.OutputLocation = folder;
                _settings.SaveSettings();
                _status.Message = $"Output location set to: {folder}";
                _log.Info($"Output location changed to: {folder}");

                await Task.Delay(3000);
                // Not while a pack or scan has started: this would mark it as finished.
                if (!_status.IsBusy) _status.SetStatusReady();
            }
            catch (UnauthorizedAccessException)
            {
                _error.ShowError("Cannot write to selected folder. Please choose a location with write permissions.");
            }
            catch (Exception ex)
            {
                _log.Error("Output location validation failed", ex);
                _error.ShowError($"Invalid output location: {ex.Message}");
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
                _error.ShowError("API key cannot be empty.");
                return;
            }

            if (key.Length != 64)
            {
                _error.ShowError(
                    "VirusTotal API keys must be exactly 64 characters long.\n\n" +
                    "Get your free key at: https://www.virustotal.com/gui/user-settings/apikey");
                return;
            }

            _settings.VirusTotalApiKey = key;
            _virusTotalClient?.SetApiKey(key);
            _settings.SaveSettings();

            await AlertDialog.ShowAsync(
                Dialogs.Owner,
                "API Key Saved",
                "Your VirusTotal API key was saved successfully.\n\n" +
                "Keys are stored locally and never sent anywhere by PackItPro.",
                kind: AlertDialog.Kind.Success);

            _log.Info("VirusTotal API key updated.");
        }

        // ── Delete VirusTotal API Key ─────────────────────────────────────────

        private async Task ExecuteDeleteVirusApiKeyAsync(object? parameter)
        {
            if (!CredentialStore.HasStoredKey())
            {
                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    "No Key Found",
                    "No VirusTotal API key is currently stored.",
                    kind: AlertDialog.Kind.Info);
                return;
            }

            bool confirmed = await ConfirmDialog.ShowAsync(
                Dialogs.Owner,
                "Delete API Key",
                "Are you sure you want to delete the stored VirusTotal API key?\n\n" +
                "Scanning will be disabled until a new key is entered.",
                confirmLabel: "Delete",
                cancelLabel: "Keep",
                kind: ConfirmDialog.Kind.Danger);

            if (!confirmed) return;

            CredentialStore.SaveVirusTotalKey("");
            _settings.VirusTotalApiKey = "";
            _virusTotalClient?.SetApiKey("");
            _settings.SaveSettings();

            _log.Info("VirusTotal API key deleted.");

            await AlertDialog.ShowAsync(
                Dialogs.Owner,
                "Key Deleted",
                "VirusTotal API key deleted successfully.",
                kind: AlertDialog.Kind.Success);
        }

        // ── Clear Cache ───────────────────────────────────────────────────────

        private async Task ExecuteClearCacheAsync(object? parameter)
        {
            string detail = "";
            if (File.Exists(_cacheFilePath))
            {
                var size = new FileInfo(_cacheFilePath).Length;
                detail = $"Cache file: {FormatBytes(size)}";
            }

            bool confirmed = await ConfirmDialog.ShowAsync(
                Dialogs.Owner,
                "Clear Scan Cache",
                "All cached VirusTotal scan results will be deleted.\n\n" +
                "The next scan will re-submit every file to VirusTotal.",
                confirmLabel: "Clear",
                cancelLabel: "Cancel",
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
                    "Cache Cleared",
                    "Scan cache cleared successfully.",
                    kind: AlertDialog.Kind.Success);
            }
            catch (Exception ex)
            {
                _log.Error("Cache clear failed", ex);
                _error.ShowError($"Failed to clear cache: {ex.Message}");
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
                    "No Logs Found",
                    "No log file has been created yet.",
                    detail: $"Looked in:\n{LogConfig.LogDir}",
                    kind: AlertDialog.Kind.Info);
                return;
            }

            string? target = await Dialogs.SaveFileAsync(
                "Export Logs",
                $"PackItPro_Log_{DateTime.Now:yyyyMMdd_HHmmss}.log",
                "log",
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Dialogs.FileType("Log Files", "*.log"),
                Dialogs.FileType("Text Files", "*.txt"),
                Dialogs.FileType("All Files", "*.*"));
            if (target == null) return;

            try
            {
                File.Copy(logPath, target, overwrite: true);
                _log.Info($"Log exported to: {target}");

                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    "Export Successful",
                    "Log file exported successfully.",
                    detail: target,
                    kind: AlertDialog.Kind.Success);
            }
            catch (Exception ex)
            {
                _log.Error("Log export failed", ex);
                _error.ShowError($"Failed to export log: {ex.Message}");
            }
        }

        // ── PackItPro Settings ────────────────────────────────────────────────

        private async Task ExecutePackItProSettingsAsync(object? parameter)
        {
            var settingsPath = Path.Combine(_appDataDir, "settings.json");

            var window = new PackItProSettingsWindow(_settings.SettingsModel, settingsPath, _trustStore);
            if (!await window.ShowModalAsync<bool>(null)) return;

            // Apply editable fields back to ViewModel
            _settings.OutputFileName = window.OutputFileName;
            _settings.MinimumDetectionsToFlag = window.MinDetections;
            _settings.MaxFilesInList = window.MaxFiles;
            _settings.ScanOnAdd = window.ScanOnAdd;

            _settings.SaveSettings();
            _log.Info("Advanced settings saved via PackItProSettingsWindow.");
        }

        // ── View Cache ────────────────────────────────────────────────────────

        private async Task ExecuteViewCacheAsync(object? parameter)
        {
            if (!File.Exists(_cacheFilePath))
            {
                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    "Cache Empty",
                    "No scan cache exists yet.\n\n" +
                    "The cache is created automatically after your first VirusTotal scan.",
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
                _error.ShowError($"Failed to read cache: {ex.Message}");
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static string FormatBytes(long bytes)
        {
            if (bytes >= 1_048_576) return $"{bytes / 1_048_576.0:0.##} MB";
            if (bytes >= 1024) return $"{bytes / 1024.0:0.##} KB";
            return $"{bytes} B";
        }
    }
}