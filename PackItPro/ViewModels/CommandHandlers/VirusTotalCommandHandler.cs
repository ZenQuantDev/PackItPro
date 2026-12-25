// PackItPro/ViewModels/CommandHandlers/VirusTotalCommandHandler.cs
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.Views;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PackItPro.ViewModels.CommandHandlers
{
    public class VirusTotalCommandHandler : CommandHandlerBase
    {
        private readonly FileListViewModel _fileList;
        private readonly SettingsViewModel _settings;
        private readonly StatusViewModel _status;
        private readonly ErrorViewModel _error;
        private readonly VirusTotalClient _virusTotalClient;
        private readonly TrustStore _trustStore;
        private readonly ILogService _logService;
        // Extension list sourced from AppConstants — same set as MainViewModel and VirusTotalClient.
        // The constructor parameter is kept for backward compatibility but ignored in favour of
        // AppConstants so callers don't need to pass it.
        // TODO: remove the parameter in the next major refactor once all callers are updated.

        // Cancellation support
        private CancellationTokenSource? _scanCts;
        private DateTime _lastProgressUpdate = DateTime.MinValue;
        private const int ProgressUpdateIntervalMs = 100;

        public ICommand ScanFilesCommand { get; }
        public ICommand CancelScanCommand { get; }

        public VirusTotalCommandHandler(
            FileListViewModel fileList,
            SettingsViewModel settings,
            StatusViewModel status,
            ErrorViewModel error,
            VirusTotalClient virusTotalClient,
            TrustStore trustStore,                               // NEW parameter
            ILogService logService,
            HashSet<string> executableExtensions)
        {
            _fileList = fileList ?? throw new ArgumentNullException(nameof(fileList));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _status = status ?? throw new ArgumentNullException(nameof(status));
            _error = error ?? throw new ArgumentNullException(nameof(error));
            _virusTotalClient = virusTotalClient ?? throw new ArgumentNullException(nameof(virusTotalClient));
            _trustStore = trustStore ?? throw new ArgumentNullException(nameof(trustStore));
            _logService = logService ?? throw new ArgumentNullException(nameof(logService));
            // executableExtensions parameter accepted but AppConstants used at call-sites below

            ScanFilesCommand = new AsyncRelayCommand(ExecuteScanFilesCommandAsync, CanExecuteScan);
            CancelScanCommand = new RelayCommand(_ => CancelScan(), CanCancelScan);

            _status.PropertyChanged += OnStatusPropertyChanged;
            _settings.PropertyChanged += OnSettingsPropertyChanged;
        }

        private void OnStatusPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(StatusViewModel.IsBusy))
                RaiseCanExecuteChanged();
        }

        private void OnSettingsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(SettingsViewModel.ScanWithVirusTotal)
                               or nameof(SettingsViewModel.VirusTotalApiKey))
                RaiseCanExecuteChanged();
        }

        private bool CanExecuteScan(object? parameter) =>
            _settings.ScanWithVirusTotal &&
            _fileList.HasFiles &&
            !_status.IsBusy &&
            !string.IsNullOrWhiteSpace(_settings.VirusTotalApiKey);

        private bool CanCancelScan(object? parameter) =>
            _status.IsBusy && _scanCts != null;

        private void CancelScan()
        {
            _scanCts?.Cancel();
            _logService.Info("[VirusTotalCommandHandler] Scan cancellation requested by user.");
        }

        private async Task ExecuteScanFilesCommandAsync(object? parameter)
        {
            if (!CanExecuteScan(parameter)) return;

            string? endMessage = null;
            var scanned = _fileList.Items.ToHashSet();
            _scanCts = new CancellationTokenSource(); // before the status change: CancelScanCommand looks at both
            var ct = _scanCts.Token;
            try
            {
                _status.SetStatusScanning();
                await ExecuteScanFilesWithVirusTotalAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                endMessage = L.T("Scan cancelled.");
                _logService.Info("[VirusTotalCommandHandler] Virus scan was cancelled.");
            }
            catch (Exception ex)
            {
                _logService.Error("[VirusTotalCommandHandler] Scan operation failed unexpectedly", ex);
                endMessage = L.T("Scan failed: {0}", ex.Message);
                _error.ShowError(
                    L.T("Virus scan failed: {0}", ex.Message),
                    retryAction: () => _ = ExecuteScanFilesCommandAsync(parameter));
            }
            finally
            {
                // Still busy: the scan did not reach SetStatusSuccess.
                if (_status.IsBusy) _status.SetStatusReady(endMessage);
                _scanCts?.Dispose();
                _scanCts = null;
                await _virusTotalClient.SaveCacheAsync(_logService);
            }

            // Added while the scan ran, when no second one could start.
            if (_status.IsSuccess && _settings.ScanOnAdd && _fileList.Items.Any(f => f.Status == FileStatusEnum.Pending && !scanned.Contains(f)))
                await ExecuteScanFilesCommandAsync(parameter);
        }

        private async Task ExecuteScanFilesWithVirusTotalAsync(CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(_settings.VirusTotalApiKey))
            {
                _error.ShowError(L.T("VirusTotal API key is required for scanning.\nSet it in Settings > VirusTotal API Key."));
                return;
            }

            var totalFiles = _fileList.Items.Count(f =>
                !_settings.OnlyScanExecutables ||
                AppConstants.ExecutableExtensions.Contains(Path.GetExtension(f.FilePath)));

            if (totalFiles == 0)
            {
                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("No Files to Scan"),
                    L.T("No scannable files found.\n\nTurn off 'Only scan executable files' to include the others."),
                    kind: AlertDialog.Kind.Info);
                return;
            }

            // A copy: the list can change while the scan runs.
            var items = _fileList.Items.ToList();

            ToastService.NotifyScanStarted(totalFiles);
            _status.Message = L.T("Scanning {0} file(s) with VirusTotal...", totalFiles);

            int processed = 0, failedCount = 0, skippedCount = 0, trustedCount = 0, cleanCount = 0;
            var infectedFiles = new List<FileItemViewModel>();
            string? refused = null;

            foreach (var item in items)
            {
                ct.ThrowIfCancellationRequested();

                bool wanted = !_settings.OnlyScanExecutables || AppConstants.ExecutableExtensions.Contains(Path.GetExtension(item.FilePath));
                if (!_fileList.Items.Contains(item)) // removed since the start: not sent to VirusTotal any more
                {
                    if (wanted) totalFiles--;
                    processed++;
                    continue;
                }

                // ── Extension filter ─────────────────────────────────────────
                if (!wanted)
                {
                    item.Status = FileStatusEnum.Skipped;
                    skippedCount++;
                    processed++;
                    _status.Message = L.T("Scanning {0} file(s)... ({1} skipped)", totalFiles, skippedCount);
                    UpdateProgress(processed, items.Count);
                    continue;
                }

                // ── Trust Store check ────────────────────────────────────────
                // Compute the file's SHA-256 and check the store before making
                // any API call. This is the same hash MarkTrustCommandHandler
                // stores, so the comparison is always apples-to-apples.
                try
                {
                    string hash = await Task.Run(() => FileHasher.ComputeFileHashString(item.FilePath), ct);
                    item.ScannedHash = hash;
                    item.IsTrustedFalsePositive = false; // the trust may be gone since the last scan
                    item.FlaggedBy = null;

                    if (_trustStore.IsTrusted(hash))
                    {
                        item.Status = FileStatusEnum.Trusted;
                        item.IsTrustedFalsePositive = true;
                        trustedCount++;
                        _logService.Info($"[TrustStore] Skipping trusted file '{item.FileName}' (hash: {hash[..16]}...)");
                        continue;
                    }

                    // ── VirusTotal API call ──────────────────────────────────
                    var result = await _virusTotalClient.ScanFileAsync(
                        item.FilePath,
                        _settings.VirusTotalApiKey,
                        _settings.OnlyScanExecutables,
                        _settings.MinimumDetectionsToFlag,
                        ct,
                        hash);
                    item.Positives = result.Positives;
                    item.TotalScans = result.TotalScans;
                    item.FlaggedBy = result.TrustedEngine;
                    item.Status = result.IsInfected ? FileStatusEnum.Infected : FileStatusEnum.Clean;

                    if (result.IsInfected)
                        infectedFiles.Add(item);
                    else
                        cleanCount++;

                    _logService.Info($"Scanned '{item.FileName}': {result.Positives}/{result.TotalScans} detections — {item.Status}{(result.TrustedEngine == null ? "" : $", flagged by {result.TrustedEngine}")}");
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logService.Error($"Scan failed for '{item.FileName}'", ex);
                    item.Status = FileStatusEnum.ScanFailed;
                    failedCount++;

                    // A refused key or a used-up quota (429 after a minute's wait) fails for every other file too.
                    if (ex.InnerException is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests })
                    {
                        refused = ex.Message;
                        break;
                    }
                }
                finally
                {
                    processed++;
                    UpdateProgress(processed, items.Count);
                }
            }

            // ── Results summary ───────────────────────────────────────────────
            if (totalFiles == 0) return; // all removed meanwhile

            if (infectedFiles.Count > 0)
            {
                if (_settings.AutoRemoveInfectedFiles)
                    foreach (var file in infectedFiles)
                        _fileList.Items.Remove(file);

                ToastService.NotifyScanThreatsFound(infectedFiles.Count, totalFiles);
                await ScanResultsWindow.ShowInfectedAsync(Dialogs.Owner, infectedFiles.Count, cleanCount, totalFiles, _settings.AutoRemoveInfectedFiles);
            }
            else if (failedCount > 0 && refused == null)
            {
                await ScanResultsWindow.ShowErrorsAsync(Dialogs.Owner, failedCount, cleanCount, totalFiles);
            }
            else if (refused == null)
            {
                ToastService.NotifyScanClean(cleanCount);
                await ScanResultsWindow.ShowCleanAsync(Dialogs.Owner, cleanCount, totalFiles, skippedCount, trustedCount);
            }

            if (refused != null)
            {
                _error.ShowError(L.T("Virus scan failed: {0}", refused));
                return;
            }

            // Build a meaningful completion message
            var parts = new List<string>();
            if (failedCount > 0) parts.Add(L.T("{0} error(s)", failedCount));
            if (trustedCount > 0) parts.Add(L.T("{0} trusted (skipped)", trustedCount));
            if (skippedCount > 0) parts.Add(L.T("{0} non-exe skipped", skippedCount));

            var scanSummary = parts.Count > 0
                ? L.T("Scan completed — {0}. Check log.", string.Join(", ", parts))
                : L.T("Scan completed successfully.");

            // SetStatusSuccess holds the progress bar at 100% with a green "Done" state.
            // Mirrors what PackagingCommandHandler does after a successful pack.
            _status.SetStatusSuccess(scanSummary);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void UpdateProgress(int processed, int total)
        {
            var now = DateTime.UtcNow;
            if ((now - _lastProgressUpdate).TotalMilliseconds > ProgressUpdateIntervalMs)
            {
                _status.ProgressPercentage = Math.Round((double)processed / total * 100, 1);
                _lastProgressUpdate = now;
            }
        }

        public override void Dispose()
        {
            _status.PropertyChanged -= OnStatusPropertyChanged;
            _settings.PropertyChanged -= OnSettingsPropertyChanged;
            _scanCts?.Cancel();
            _scanCts?.Dispose();
            base.Dispose();
        }
    }
}