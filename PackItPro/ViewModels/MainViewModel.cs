// PackItPro/ViewModels/MainViewModel.cs
using PackItPro.Localization;
using PackItPro.Services;
using PackItPro.ViewModels.CommandHandlers;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Reflection;

namespace PackItPro.ViewModels
{
    /// <summary>
    /// Main ViewModel  -  orchestrates all CommandHandlers and sub-ViewModels.
    /// </summary>
    public class MainViewModel : INotifyPropertyChanged, IDisposable
    {
        public string AppVersion
        {
            get
            {
                var version = Assembly.GetExecutingAssembly().GetName().Version;
                return $"v{version!.Major}.{version.Minor}.{version.Build}";
            }
        }

        #region Fields

        private readonly string _appDataDir = AppPaths.DataDir;
        private readonly string _cacheFilePath;
        private readonly string _trustStorePath;
        // Single source of truth — AppConstants.ExecutableExtensions.
        // FileListViewModel, VirusTotalCommandHandler, and VirusTotalClient all
        // reference the same set so adding a new extension is a one-line change.
        private static readonly HashSet<string> _executableExtensions =
            new(AppConstants.ExecutableExtensions, StringComparer.OrdinalIgnoreCase);

        private VirusTotalClient? _virusTotalClient;
        private TrustStore? _trustStore;
        private readonly ILogService _logService;
        private readonly HttpClient _httpClient;
        private readonly UpdateService _updateService;
        private bool _isInitialized;
        internal bool IsInitialized => _isInitialized;
        private bool _disposed;

        #endregion

        #region Sub-ViewModels

        public ErrorViewModel Error { get; }
        public FileListViewModel FileList { get; }
        public SettingsViewModel Settings { get; }
        public SummaryViewModel Summary { get; }
        public StatusViewModel Status { get; }
        public ShortcutListViewModel Shortcuts { get; }

        #endregion

        #region Command Handlers

        private PackagingCommandHandler? _packagingHandler;
        private FileOperationsHandler? _fileOperationsHandler;
        private SettingsHandler? _settingsHandler;
        private VirusTotalCommandHandler? _virusTotalHandler;
        private HelpHandler? _helpHandler;
        private ApplicationHandler? _applicationHandler;
        private MarkTrustCommandHandler? _markTrustHandler;
        private WingetHandler? _wingetHandler;
        internal ProjectHandler Project { get; }

        #endregion

        #region Commands

        private static readonly ICommand NullCommand = new RelayCommand(_ => { });

        // Packaging
        public ICommand PackCommand => _packagingHandler?.PackCommand ?? NullCommand;
        public ICommand TestPackageCommand => _packagingHandler?.TestPackageCommand ?? NullCommand;
        public ICommand CancelPackCommand => _packagingHandler?.CancelPackCommand ?? NullCommand;

        // File operations
        public ICommand BrowseFilesCommand => _fileOperationsHandler?.BrowseFilesCommand ?? NullCommand;
        public ICommand ClearAllFilesCommand => _fileOperationsHandler?.ClearAllFilesCommand ?? NullCommand;
        public ICommand ExportListCommand => _fileOperationsHandler?.ExportListCommand ?? NullCommand;

        // Projects
        public ICommand OpenProjectCommand => Project.OpenCommand;
        public ICommand SaveProjectCommand => Project.SaveCommand;
        public ICommand SaveProjectAsCommand => Project.SaveAsCommand;

        /// <summary>The name of the open project, then the name of the app.</summary>
        public string WindowTitle => Project.CurrentPath is { } path
            ? $"{Path.GetFileNameWithoutExtension(path)} - PackItPro"
            : L.T("PackItPro - Secure Package Builder");

        // winget
        public ICommand AddFromWingetCommand => _wingetHandler?.AddFromWingetCommand ?? NullCommand;
        public ICommand CheckInstallersCommand => _wingetHandler?.CheckInstallersCommand ?? NullCommand;

        // Settings
        public ICommand SetOutputLocationCommand => _settingsHandler?.SetOutputLocationCommand ?? NullCommand;
        public ICommand SetVirusApiKeyCommand => _settingsHandler?.SetVirusApiKeyCommand ?? NullCommand;
        public ICommand ClearCacheCommand => _settingsHandler?.ClearCacheCommand ?? NullCommand;
        public ICommand ExportLogsCommand => _settingsHandler?.ExportLogsCommand ?? NullCommand;
        public ICommand PackItProSettingsCommand => _settingsHandler?.PackItProSettingsCommand ?? NullCommand;
        public ICommand ExportSettingsCommand => _settingsHandler?.ExportSettingsCommand ?? NullCommand;
        public ICommand ImportSettingsCommand => _settingsHandler?.ImportSettingsCommand ?? NullCommand;
        public ICommand ChoosePictureCommand => _settingsHandler?.ChoosePictureCommand ?? NullCommand;
        public ICommand RemovePictureCommand => _settingsHandler?.RemovePictureCommand ?? NullCommand;
        public ICommand ViewCacheCommand => _settingsHandler?.ViewCacheCommand ?? NullCommand;

        // VirusTotal
        public ICommand ScanFilesCommand => _virusTotalHandler?.ScanFilesCommand ?? NullCommand;
        /// <summary>Scans, or asks for the key first when there is none.</summary>
        public ICommand ScanHintCommand => field ??= new RelayCommand(_ =>
            (string.IsNullOrWhiteSpace(Settings.VirusTotalApiKey) ? SetVirusApiKeyCommand : ScanFilesCommand).Execute(null));
        public ICommand CancelScanCommand => _virusTotalHandler?.CancelScanCommand ?? NullCommand;
        public ICommand DeleteVirusApiKeyCommand => _settingsHandler?.DeleteVirusApiKeyCommand ?? NullCommand;

        // Trust
        public ICommand MarkAsTrustedCommand => _markTrustHandler?.MarkAsTrustedCommand ?? NullCommand;
        public ICommand RemoveTrustCommand => _markTrustHandler?.RemoveTrustCommand ?? NullCommand;

        // Help
        public ICommand DocumentationCommand => _helpHandler?.DocumentationCommand ?? NullCommand;
        public ICommand GitHubCommand => _helpHandler?.GitHubCommand ?? NullCommand;
        public ICommand ReportIssueCommand => _helpHandler?.ReportIssueCommand ?? NullCommand;
        public ICommand CheckUpdatesCommand => _helpHandler?.CheckUpdatesCommand ?? NullCommand;
        public ICommand AboutCommand => _helpHandler?.AboutCommand ?? NullCommand;

        // Theme
        public ICommand ToggleThemeCommand { get; }
        public ICommand SetThemeDarkCommand { get; }
        public ICommand SetThemeLightCommand { get; }
        public ICommand OpenThemesFolderCommand { get; }
        /// <summary>Parameter: the language code, empty for the language of Windows.</summary>
        public ICommand SetLanguageCommand { get; }

        // Shortcuts
        public ICommand AddShortcutCommand { get; }
        public ICommand ManageShortcutsCommand { get; }

        // Application
        public ICommand ExitCommand => _applicationHandler?.ExitCommand ?? NullCommand;

        #endregion

        public MainViewModel()
        {
            _cacheFilePath = Path.Combine(_appDataDir, "virusscancache.json");
            _trustStorePath = Path.Combine(_appDataDir, "trusted_hashes.json");
            EnsureAppDataDirectoryExists();

            _logService = LogService.Instance;

            _httpClient = new HttpClient();
            _updateService = new UpdateService(_httpClient);

            Settings = new SettingsViewModel(Path.Combine(_appDataDir, "settings.json"));
            FileList = new FileListViewModel(Settings.SettingsModel, _executableExtensions);
            Summary = new SummaryViewModel(FileList, Settings);
            Status = new StatusViewModel();
            Error = new ErrorViewModel();
            Shortcuts = new ShortcutListViewModel();
            Project = new ProjectHandler(FileList, Settings, Shortcuts, Status, Error, _logService);
            Project.CurrentPathChanged += (_, _) => OnPropertyChanged(nameof(WindowTitle));

            // Initialize theme commands
            ToggleThemeCommand = new RelayCommand(_ => Settings.ThemeName = ThemeService.IsDark ? "Light" : "Dark");
            SetThemeDarkCommand = new RelayCommand(_ => Settings.ThemeName = "Dark");
            SetThemeLightCommand = new RelayCommand(_ => Settings.ThemeName = "Light");
            SetLanguageCommand = new RelayCommand(code => Settings.Language = code as string ?? "");
            L.Live.PropertyChanged += OnLanguageChanged;
            OpenThemesFolderCommand = new RelayCommand(_ => ThemeService.OpenThemesFolder());

            // Initialize shortcut commands
            AddShortcutCommand = new RelayCommand(_ => Shortcuts.AddBlank());
            ManageShortcutsCommand = new AsyncRelayCommand(_ => ShowShortcutsWindowAsync());

            _logService.Info("MainViewModel constructed");
        }

        /// <summary>The texts that view models put together; those in the windows follow by themselves.</summary>
        private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
        {
            FileList.RefreshTexts();
            Summary.RefreshTexts();
            Settings.RefreshTexts();
            OnPropertyChanged(nameof(WindowTitle));
            foreach (var shortcut in Shortcuts.Items) shortcut.RefreshTexts();
            if (!Status.IsBusy && !Status.IsSuccess) Status.SetStatusReady();
        }

        private void EnsureAppDataDirectoryExists()
        {
            Directory.CreateDirectory(_appDataDir);
            Directory.CreateDirectory(Path.Combine(_appDataDir, "Logs"));
            Directory.CreateDirectory(Path.Combine(_appDataDir, "Cache"));
        }

        public async Task InitializeAsync()
        {
            if (_isInitialized) return;

            try
            {
                _logService.Info($"PackItPro {AppVersion} started");
                _logService.Info("========== INITIALIZATION START ==========");

                await Settings.LoadSettingsAsync();
                _logService.Info("Settings loaded");

                L.Use(Settings.Language);

                // Apply the saved theme preference
                ThemeService.ApplyFromSettings(Settings.ThemeName);
                _logService.Info($"Theme: {Settings.ThemeName}");

                _virusTotalClient = new VirusTotalClient(_cacheFilePath, Settings.VirusTotalApiKey);
                await _virusTotalClient.LoadCacheAsync(_logService);
                _logService.Info("VirusTotal initialized");

                _trustStore = new TrustStore(_trustStorePath);
                _trustStore.Untrusted += FileList.ForgetTrust;
                await _trustStore.LoadAsync(_logService);
                _logService.Info("TrustStore initialized");

                InitializeHandlers();
                NotifyAllCommandsAvailable();

                _isInitialized = true;
                Status.SetStatusReady();
                _logService.Info("========== INITIALIZATION SUCCESS ==========");

                // Silent background update check -- never blocks startup.
                // Shows UpdateAvailableWindow only if a newer version exists.
                if (!AppPaths.KeepsToDataDir && AppPaths.UpdateCommand == null) _ = _helpHandler!.CheckForUpdatesOnStartupAsync();
            }
            catch (Exception ex)
            {
                _logService.Error("Initialization failed", ex);
                Status.Message = L.T("Failed to initialize");
                Error.ShowErrorAsync(L.T("App failed to initialize. See logs."), retryActionAsync: InitializeAsync);
            }
        }

        private void InitializeHandlers()
        {
            _packagingHandler = new PackagingCommandHandler(FileList, Settings, Status, Error, _logService, Shortcuts) { HasProject = () => Project.CurrentPath != null };
            _wingetHandler = new WingetHandler(new WingetClient(), FileList, Status, Error, _logService);

            // FIX #2/#3: Pass _trustStore so the handler can skip trusted files
            //            before making any VirusTotal API call.
            _virusTotalHandler = new VirusTotalCommandHandler(
                FileList, Settings, Status, Error,
                _virusTotalClient!, _trustStore!,          // _trustStore added here
                _logService, _executableExtensions);

            _fileOperationsHandler = new FileOperationsHandler(FileList, Settings, ScanFilesCommand);
            _settingsHandler = new SettingsHandler(Settings, Status, Error, _virusTotalClient, _trustStore, _cacheFilePath, _appDataDir, _logService);
            _helpHandler = new HelpHandler(_updateService, Status, _logService);
            _applicationHandler = new ApplicationHandler(Settings);
            _markTrustHandler = new MarkTrustCommandHandler(_trustStore!, _logService);
            _logService.Info("All handlers initialized");
        }

        private async Task ShowShortcutsWindowAsync()
        {
            try
            {
                await new PackItPro.Views.ShortcutsManagerWindow(Shortcuts).ShowModalAsync<object>(null);
            }
            catch (Exception ex)
            {
                _logService.Error("Failed to open shortcuts manager", ex);
                Error.ShowError(L.T("Could not open Shortcuts Manager. See logs for details."));
            }
        }

        private void NotifyAllCommandsAvailable()
        {
            OnPropertyChanged(nameof(PackCommand));
            OnPropertyChanged(nameof(TestPackageCommand));
            OnPropertyChanged(nameof(BrowseFilesCommand));
            OnPropertyChanged(nameof(ClearAllFilesCommand));
            OnPropertyChanged(nameof(ExportListCommand));
            OnPropertyChanged(nameof(AddFromWingetCommand));
            OnPropertyChanged(nameof(CheckInstallersCommand));
            OnPropertyChanged(nameof(SetOutputLocationCommand));
            OnPropertyChanged(nameof(SetVirusApiKeyCommand));
            OnPropertyChanged(nameof(DeleteVirusApiKeyCommand));
            OnPropertyChanged(nameof(ClearCacheCommand));
            OnPropertyChanged(nameof(ExportLogsCommand));
            OnPropertyChanged(nameof(PackItProSettingsCommand));
            OnPropertyChanged(nameof(ExportSettingsCommand));
            OnPropertyChanged(nameof(ImportSettingsCommand));
            OnPropertyChanged(nameof(ChoosePictureCommand));
            OnPropertyChanged(nameof(RemovePictureCommand));
            OnPropertyChanged(nameof(ViewCacheCommand));
            OnPropertyChanged(nameof(ScanFilesCommand));
            OnPropertyChanged(nameof(CancelScanCommand));
            OnPropertyChanged(nameof(CancelPackCommand));
            OnPropertyChanged(nameof(MarkAsTrustedCommand));
            OnPropertyChanged(nameof(RemoveTrustCommand));
            OnPropertyChanged(nameof(DocumentationCommand));
            OnPropertyChanged(nameof(GitHubCommand));
            OnPropertyChanged(nameof(ReportIssueCommand));
            OnPropertyChanged(nameof(CheckUpdatesCommand));
            OnPropertyChanged(nameof(AboutCommand));
            OnPropertyChanged(nameof(ToggleThemeCommand));
            OnPropertyChanged(nameof(SetThemeDarkCommand));
            OnPropertyChanged(nameof(SetThemeLightCommand));
            OnPropertyChanged(nameof(OpenThemesFolderCommand));
            OnPropertyChanged(nameof(AddShortcutCommand));
            OnPropertyChanged(nameof(ManageShortcutsCommand));
            OnPropertyChanged(nameof(ExitCommand));
            _logService.Info("All command bindings refreshed");
        }

        internal Task StopPackingAsync() => _packagingHandler?.StopAsync() ?? Task.CompletedTask;

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            if (disposing)
            {
                _logService.Info("Disposing MainViewModel...");
                L.Live.PropertyChanged -= OnLanguageChanged;
                _packagingHandler?.Dispose();
                _virusTotalHandler?.Dispose();
                _fileOperationsHandler?.Dispose();
                _settingsHandler?.Dispose();
                _helpHandler?.Dispose();
                _applicationHandler?.Dispose();
                _markTrustHandler?.Dispose();
                _wingetHandler?.Dispose();
                FileList?.Dispose();
                Summary?.Dispose();
                _virusTotalClient?.Dispose();
                _httpClient?.Dispose();
            }
            _disposed = true;
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(
            [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}