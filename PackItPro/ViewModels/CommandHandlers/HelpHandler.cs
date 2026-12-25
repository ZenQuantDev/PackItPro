// PackItPro/ViewModels/CommandHandlers/HelpHandler.cs
using PackItPro.Localization;
using PackItPro.Services;
using PackItPro.Services.Logging;
using PackItPro.Views;
using Avalonia.Threading;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PackItPro.ViewModels.CommandHandlers
{
    public class HelpHandler : CommandHandlerBase
    {
        private readonly UpdateService _updateService;
        private readonly StatusViewModel _status;
        private readonly ILogService _log;
        private bool _checkInProgress;

        public ICommand DocumentationCommand { get; }
        public ICommand GitHubCommand { get; }
        public ICommand ReportIssueCommand { get; }
        public ICommand CheckUpdatesCommand { get; }
        public ICommand AboutCommand { get; }

        private const string DocsUrl = GitHubUrl + "#readme";
        private const string GitHubUrl = $"https://github.com/{AppConstants.GitHubOwner}/{AppConstants.GitHubRepo}";

        public HelpHandler(
            UpdateService updateService,
            StatusViewModel status,
            ILogService log)
        {
            _updateService = updateService ?? throw new ArgumentNullException(nameof(updateService));
            _status = status ?? throw new ArgumentNullException(nameof(status));
            _log = log ?? throw new ArgumentNullException(nameof(log));

            DocumentationCommand = new RelayCommand(_ => OpenUrl(DocsUrl));
            GitHubCommand = new RelayCommand(_ => OpenUrl(GitHubUrl));
            ReportIssueCommand = new AsyncRelayCommand(_ => ReportIssueAsync());
            AboutCommand = new AsyncRelayCommand(_ => new AboutWindow().ShowModalAsync<object>(null));
            CheckUpdatesCommand = new RelayCommand(
                _ => _ = CheckUpdatesAsync(userInitiated: true),
                _ => !_checkInProgress && !_status.IsBusy); // an update closes PackItPro
        }

        // ---- Report Issue ----------------------------------------------------

        /// <summary>The address of the bug form with the two versions filled in, and nothing else about this PC.</summary>
        internal static string BugFormUrl() =>
            $"{GitHubUrl}/issues/new?template=bug_report.yml&version={UpdateService.CurrentVersion.TrimStart('v')}" +
            $"&os={Uri.EscapeDataString($"Windows {(Environment.OSVersion.Version.Build >= 22000 ? 11 : 10)}, build {Environment.OSVersion.Version.Build}")}";

        private async Task ReportIssueAsync()
        {
            bool go = await ConfirmDialog.ShowAsync(Dialogs.Owner, L.T("Report a problem"),
                L.T("PackItPro puts a copy of its log on your Desktop and opens the bug form on GitHub. Your VirusTotal key and user folder are not in the log, file names are.\n\nNothing is sent by itself: look through the log and attach it if you want."),
                confirmLabel: L.T("Continue"), cancelLabel: L.T("Cancel"), kind: ConfirmDialog.Kind.Info);
            if (!go) return;
            try
            {
                if (LogConfig.CurrentFile() is { } log)
                    File.Copy(log, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"PackItPro_Log_{DateTime.Now:yyyyMMdd_HHmmss}.log"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.Warning($"The log could not be copied to the Desktop: {ex.Message}");
            }
            OpenUrl(BugFormUrl());
        }

        // ---- Manual check ---------------------------------------------------

        private async Task CheckUpdatesAsync(bool userInitiated)
        {
            if (_checkInProgress) return;
            _checkInProgress = true;
            RaiseCanExecuteChanged();

            string prevStatus = _status.Message;
            _status.Message = L.T("Checking for updates...");
            _log.Info("Checking for updates...");

            UpdateCheckResult result;
            try
            {
                result = await _updateService.CheckAsync();
            }
            finally
            {
                _checkInProgress = false;
                _status.Message = prevStatus;
                RaiseCanExecuteChanged();
            }

            _log.Info($"Update check: success={result.Success} " +
                      $"available={result.UpdateAvailable} latest={result.LatestVersion}");

            if (!result.Success)
            {
                if (userInitiated)
                    await AlertDialog.ShowAsync(
                        Dialogs.Owner,
                        L.T("Update Check Failed"),
                        result.ErrorMessage ?? L.T("Unknown error."),
                        kind: AlertDialog.Kind.Warning);
                return;
            }

            if (result.NoReleasesPublished)
            {
                if (userInitiated)
                    await AlertDialog.ShowAsync(
                        Dialogs.Owner,
                        L.T("No Releases"),
                        L.T("No releases have been published for this project yet."),
                        kind: AlertDialog.Kind.Info);
                return;
            }

            if (!result.UpdateAvailable)
            {
                if (userInitiated)
                    await AlertDialog.ShowAsync(
                        Dialogs.Owner,
                        L.T("Up to Date"),
                        L.T("PackItPro {0} is the latest version.", result.CurrentVersion),
                        kind: AlertDialog.Kind.Success);
                return;
            }

            // An update exists -- toast first, then show the download dialog
            ToastService.NotifyUpdateAvailable(
                result.CurrentVersion,
                result.LatestVersion,
                result.ReleaseUrl);

            await UpdateAvailableWindow.ShowAsync(
                Dialogs.Owner,
                _updateService,
                result);
        }

        // ---- Silent startup check -------------------------------------------

        /// <summary>
        /// Call once from MainViewModel.InitializeAsync() -- fire and forget.
        /// Delays 8 s so the main window is fully visible before any dialog appears.
        /// Shows UpdateAvailableWindow only when an update is available.
        /// Completely silent on "up to date", network error, or no releases yet.
        /// </summary>
        public async Task CheckForUpdatesOnStartupAsync(CancellationToken ct = default)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(8), ct);

                _log.Info("Background update check (startup)...");
                var result = await _updateService.CheckAsync(ct);

                if (!result.Success || !result.UpdateAvailable || _status.IsBusy) return;

                _log.Info($"Startup update check: {result.LatestVersion} available.");

                // Fire toast first (non-blocking, no focus steal), then show dialog
                ToastService.NotifyUpdateAvailable(
                    result.CurrentVersion,
                    result.LatestVersion,
                    result.ReleaseUrl);

                await Dispatcher.UIThread.InvokeAsync(() =>
                    UpdateAvailableWindow.ShowAsync(
                        Dialogs.Owner,
                        _updateService,
                        result));
            }
            catch (OperationCanceledException) { /* app shutting down, ignore */ }
            catch (Exception ex)
            {
                _log.Error("Startup update check failed (non-fatal)", ex);
            }
        }

        // ---- Other commands -------------------------------------------------

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch { /* best effort */ }
        }
    }
}