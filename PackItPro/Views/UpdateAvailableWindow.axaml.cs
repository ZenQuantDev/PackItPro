// PackItPro/Views/UpdateAvailableWindow.axaml.cs
using PackItPro.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Services;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    /// <summary>
    /// Shows release information and drives the download-and-install flow for
    /// both <c>PackItPro.exe</c> and <c>StubInstaller.exe</c>.
    /// </summary>
    public partial class UpdateAvailableWindow : Window
    {
        private readonly UpdateService _updateService;
        private readonly UpdateCheckResult _result;
        private CancellationTokenSource? _downloadCts;
        private bool _downloadStarted;

        // ── Factory ───────────────────────────────────────────────────────────

        /// <summary>Shows the update dialog modally. Call on the UI thread.</summary>
        public static Task ShowAsync(Window? owner, UpdateService updateService, UpdateCheckResult result) =>
            new UpdateAvailableWindow(updateService, result).ShowModalAsync<object>(owner);

        // ── Constructor ───────────────────────────────────────────────────────

        private UpdateAvailableWindow(UpdateService updateService, UpdateCheckResult result)
        {
            InitializeComponent();
            _updateService = updateService;
            _result = result;

            PopulateFields();

            // The launcher waits for the running program, so it must not be swapped and restarted from here.
            if (AppPaths.IsPortable)
            {
                InstallButton.IsEnabled = false;
                ToolTip.SetTip(InstallButton,
                    L.T("The portable version cannot update itself.\n" +
                    "Use 'View on GitHub' and install the new .paf.exe over it. Your settings stay."));
            }
            // Disable Install when no main asset is attached to the release.
            else if (string.IsNullOrWhiteSpace(result.DownloadUrl))
            {
                InstallButton.IsEnabled = false;
                ToolTip.SetTip(InstallButton,
                    L.T("No PackItPro.exe asset is attached to this release.\n" +
                    "Use 'View on GitHub' to download manually."));
            }

            Closing += OnWindowClosing;
        }

        // ── UI population ─────────────────────────────────────────────────────

        private void PopulateFields()
        {
            CurrentVersionText.Text = _result.CurrentVersion ?? L.T("unknown");
            NewVersionText.Text = _result.LatestVersion ?? L.T("unknown");

            if (_result.PublishedAt.HasValue)
                SubtitleText.Text = L.T("Published {0}", _result.PublishedAt.Value.ToLocalTime().ToString("dd MMM yyyy", L.Culture));

            ReleaseNotesText.Text = string.IsNullOrWhiteSpace(_result.ReleaseNotes)
                ? L.T("No release notes provided.")
                : _result.ReleaseNotes.Trim();
        }

        // ── Button handlers ───────────────────────────────────────────────────

        private void Later_Click(object? sender, RoutedEventArgs e) => Close();

        private async void Install_Click(object? sender, RoutedEventArgs e)
        {
            if (_downloadStarted) return;
            _downloadStarted = true;

            // Lock UI for the duration of the download
            InstallButton.IsEnabled = false;
            LaterButton.IsEnabled = false;
            ProgressArea.IsVisible = true;
            DownloadBar.IsIndeterminate = true;

            _downloadCts = new CancellationTokenSource();

            var progress = new Progress<DownloadProgress>(p =>
            {
                if (p.Percent >= 0)
                {
                    DownloadBar.IsIndeterminate = false;
                    DownloadBar.Value = p.Percent;
                }
                ProgressBytes.Text = L.FormatBytes(p.BytesReceived)
                    + (p.TotalBytes.HasValue ? $" / {L.FormatBytes(p.TotalBytes.Value)}" : "");
            });

            DownloadResult downloadResult;
            try
            {
                downloadResult = await _updateService.DownloadUpdateAsync(
                    _result, progress, _downloadCts.Token);
            }
            catch (OperationCanceledException)
            {
                // Window was closed while downloading — temp files already cleaned up
                return;
            }

            if (!downloadResult.Success)
            {
                ResetToIdle();
                await AlertDialog.ShowAsync(this, L.T("Download Failed"),
                    downloadResult.ErrorMessage ?? L.T("Unknown error."),
                    kind: AlertDialog.Kind.Error);
                return;
            }

            // ── Launch updater script then exit ───────────────────────────────
            ProgressLabel.Text = L.T("Installing...");
            DownloadBar.Value = 100;

            string? currentExe = UpdaterLauncher.GetCurrentExePath();
            if (string.IsNullOrEmpty(currentExe))
            {
                ResetToIdle();
                await AlertDialog.ShowAsync(this, L.T("Install Failed"),
                    L.T("Could not determine the path of the running executable.\n\n" +
                    "The update was downloaded but could not be applied automatically.\n\n" +
                    "Downloaded file:\n{0}", downloadResult.MainTempPath),
                    kind: AlertDialog.Kind.Error);
                return;
            }

            try
            {
                UpdaterLauncher.LaunchUpdaterScript(
                    currentExePath: currentExe,
                    tempMainPath: downloadResult.MainTempPath!);
            }
            catch (Exception ex)
            {
                ResetToIdle();
                await AlertDialog.ShowAsync(this, L.T("Install Failed"),
                    L.T("The update was downloaded but the installer script could not be launched.\n\n" +
                    "You can apply the update manually by replacing PackItPro.exe with the file below."),
                    detail: L.T("Script error: {0}" +
                            "\nNew version:  {1}", ex.Message, downloadResult.MainTempPath),
                    kind: AlertDialog.Kind.Error);
                return;
            }

            // Script is running — shut down so it can rename the files
            Dialogs.Shutdown();
        }

        private void OpenBrowser_Click(object? sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_result.ReleaseUrl)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _result.ReleaseUrl,
                    UseShellExecute = true
                });
            }
            catch { /* browser open is best-effort */ }
        }

        // ── Window closing ────────────────────────────────────────────────────

        private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
        {
            _downloadCts?.Cancel();
            _downloadCts?.Dispose();
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void ResetToIdle()
        {
            _downloadStarted = false;
            InstallButton.IsEnabled = !string.IsNullOrWhiteSpace(_result.DownloadUrl);
            LaterButton.IsEnabled = true;
            ProgressArea.IsVisible = false;
            DownloadBar.Value = 0;
            DownloadBar.IsIndeterminate = false;
            ProgressLabel.Text = L.T("Downloading...");
            ProgressBytes.Text = "";
        }
    }
}