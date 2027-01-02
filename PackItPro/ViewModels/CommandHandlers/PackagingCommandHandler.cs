// PackItPro/ViewModels/CommandHandlers/PackagingCommandHandler.cs
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.Views;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PackItPro.ViewModels.CommandHandlers
{
    public class PackagingCommandHandler : CommandHandlerBase
    {
        private readonly FileListViewModel _fileList;
        private readonly SettingsViewModel _settings;
        private readonly StatusViewModel _status;
        private readonly ErrorViewModel _error;
        private readonly ILogService _log;
        private readonly ShortcutListViewModel _shortcuts;

        private CancellationTokenSource? _packCts;
        private string? _lastPackedFile; // used by TestPackageCommand

        /// <summary>True while a project is open.</summary>
        internal Func<bool> HasProject { get; init; } = () => false;

        public ICommand PackCommand { get; }
        public ICommand TestPackageCommand { get; }
        public ICommand CancelPackCommand { get; }

        public PackagingCommandHandler(
            FileListViewModel fileList,
            SettingsViewModel settings,
            StatusViewModel status,
            ErrorViewModel error,
            ILogService log,
            ShortcutListViewModel shortcuts)
        {
            _fileList = fileList ?? throw new ArgumentNullException(nameof(fileList));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _status = status ?? throw new ArgumentNullException(nameof(status));
            _error = error ?? throw new ArgumentNullException(nameof(error));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _shortcuts = shortcuts ?? throw new ArgumentNullException(nameof(shortcuts));

            CancelPackCommand = new RelayCommand(_ => CancelPack(), _ => _status.IsPacking && _packCts is { IsCancellationRequested: false });
            PackCommand = new AsyncRelayCommand(ExecutePackAsync, CanExecutePack);
            TestPackageCommand = new AsyncRelayCommand(ExecuteTestPackageAsync, CanTestPackage);

            _fileList.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(_fileList.HasFiles)) RaiseCanExecuteChanged();
            };
            _status.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(_status.IsBusy)) RaiseCanExecuteChanged();
            };
            _settings.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(_settings.OutputLocation)) RaiseCanExecuteChanged();
            };
        }

        // ── Can Execute ───────────────────────────────────────────────────────

        private bool CanExecutePack(object? _) => _fileList.HasFiles && !_status.IsBusy;
        private bool CanTestPackage(object? _) => !string.IsNullOrEmpty(_lastPackedFile) && File.Exists(_lastPackedFile);

        // ── Pack ──────────────────────────────────────────────────────────────

        private async Task ExecutePackAsync(object? _)
        {
            if (!CanExecutePack(null)) return;

            string? endMessage = null;
            var rows = Array.Empty<FileItemViewModel>();

            try
            {
                var invalidShortcuts = _shortcuts.Items
                    .Where(s => !string.IsNullOrWhiteSpace(s.ValidationError))
                    .ToList();

                if (invalidShortcuts.Count > 0)
                {
                    var details = string.Join("\n", invalidShortcuts.Select((s, i) =>
                        $"  {i + 1}. {s.Name}: {s.ValidationError}"));
                    _error.ShowError(
                        L.T("Cannot create package: {0} shortcut(s) have validation errors:\n\n{1}", invalidShortcuts.Count, details));
                    return;
                }

                bool accepted = await DisclaimerWindow.ShowAsync(
                    Dialogs.Owner,
                    requiresAdmin: _settings.SettingsModel.RequiresAdmin,
                    hasInfectedFiles: _fileList.HasInfectedFiles,
                    hasUnscannedFiles: _fileList.Items.Any(f => f.Status is FileStatusEnum.Pending or FileStatusEnum.ScanFailed));
                if (!accepted) return;

                string? target = await Dialogs.SaveFileAsync(
                    L.T("Save Package"),
                    $"{(string.IsNullOrWhiteSpace(_settings.OutputFileName) ? "Package" : _settings.OutputFileName)}_{DateTime.Now:yyyyMMdd_HHmmss}.exe",
                    "exe",
                    _settings.OutputLocation,
                    Dialogs.FileType(L.T("PackItPro Executable"), "*.exe"));
                if (target == null) return;

                _packCts = new CancellationTokenSource(); // before the status change: CancelPackCommand looks at both
                _status.SetStatusPacking();

                var progress = new Progress<(int percentage, string message)>(report =>
                {
                    if (!_status.IsPacking || _packCts is not { IsCancellationRequested: false }) return; // the last reports arrive after the end or a Cancel
                    _status.ProgressPercentage = report.percentage;
                    _status.Message = report.message;
                    _log.Debug($"Pack {report.percentage}%: {report.message}");
                });

                await _fileList.ForgetOutdatedScansAsync();

                rows = _fileList.Items.ToArray(); // the list may change while packing
                foreach (var row in rows) row.PackProgress = 0;
                var fileProgress = new Progress<(int File, int Percent)>(report =>
                {
                    if (_status.IsPacking) rows[report.File].PackProgress = report.Percent;
                });

                // Build FileEntry list — carries CustomArgs and VT scan result per file.
                var fileEntries = rows
                    .Select(f => new ManifestGenerator.FileEntry(
                        Path: f.FilePath,
                        CustomArgs: string.IsNullOrWhiteSpace(f.CustomArgs) ? null : f.CustomArgs.Trim(),
                        Options: f.Options,
                        Source: f.Source,
                        ScanResult: f.Status switch
                        {
                            FileStatusEnum.Clean => "clean",
                            FileStatusEnum.Infected => "infected",
                            _ => null,
                        }))
                    .ToList();

                // Collect shortcuts — blank rows are filtered inside ToModelList().
                var shortcuts = _shortcuts.ToModelList();

                string outputPath = await Packager.CreatePackageAsync(
                    filePaths: fileEntries,
                    outputDirectory: Path.GetDirectoryName(target) ?? _settings.OutputLocation,
                    packageName: Path.GetFileNameWithoutExtension(target),
                    requiresAdmin: _settings.RequiresAdmin,
                    compressionLevel: _settings.CompressionLevel,
                    includeWingetUpdateScript: _settings.IncludeWingetUpdateScript,
                    progress: progress,
                    log: _log,
                    ct: _packCts.Token,
                    shortcuts: shortcuts.Count > 0 ? shortcuts : null,
                    title: _settings.PackageTitle,
                    welcomeText: _settings.WelcomeText,
                    fileProgress: fileProgress,
                    picture: _settings.PicturePng);

                _lastPackedFile = outputPath;
                // An open project keeps its name, or the next save would write the default one into it.
                if (!HasProject()) _settings.OutputFileName = _settings.SettingsModel.DefaultFileName;
                _settings.SettingsModel.AddRecentPackage(outputPath);
                _settings.SaveSettings();
                _status.SetStatusSuccess(L.T("Package created — {0}", Path.GetFileName(outputPath)), new(outputPath,
                    $"{L.T(rows.Length == 1 ? "1 app" : "{0} apps", rows.Length)} · {L.FormatBytes(new FileInfo(outputPath).Length)} · {Path.GetDirectoryName(outputPath)}"));
                RaiseCanExecuteChanged();

                ToastService.NotifyPackageCreated(Path.GetFileName(outputPath), outputPath);
            }
            catch (OperationCanceledException)
            {
                _log.Info("Package creation cancelled.");
                endMessage = L.T("Packaging cancelled.");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("StubInstaller.exe not found"))
            {
                HandleStubMissingError(ex);
            }
            catch (IOException ex) when (IsFileLocked(ex))
            {
                _log.Error("Packaging failed — file locked", ex);
                _error.ShowErrorAsync(
                    L.T("Cannot create package: a file is locked by another program.\n\n" +
                    "Close any programs using your installer files and try again."),
                    retryActionAsync: () => ExecutePackAsync(null));
            }
            catch (IOException ex) when (IsDiskFull(ex))
            {
                _log.Error("Packaging failed — disk full", ex);
                _error.ShowError(L.T("Cannot create package: disk is full.\n\nFree up space and try again."));
            }
            catch (UnauthorizedAccessException ex)
            {
                _log.Error("Packaging failed — access denied", ex);
                _error.ShowErrorAsync(
                    L.T("Cannot create package: access denied.\n\n" +
                    "Check write permissions on the output folder, or run PackItPro as Administrator."),
                    retryActionAsync: () => ExecutePackAsync(null));
            }
            catch (Exception ex)
            {
                _log.Error("Packaging failed", ex);
                endMessage = L.T("Packaging failed.");
                _error.ShowErrorAsync(
                    L.T("Failed to create package.\n\nError: {0}\n\nCheck logs for details.", ex.Message),
                    retryActionAsync: () => ExecutePackAsync(null));
            }
            finally
            {
                foreach (var row in rows) row.PackProgress = null;
                _packCts?.Dispose();
                _packCts = null;
                if (_status.IsBusy) _status.SetStatusReady(endMessage);
            }
        }

        // ── Test Package ──────────────────────────────────────────────────────

        private async Task ExecuteTestPackageAsync(object? parameter)
        {
            if (!string.IsNullOrEmpty(_lastPackedFile) && File.Exists(_lastPackedFile))
            {
                await OpenFolderAndSelectAsync(_lastPackedFile);
                return;
            }

            var files = await Dialogs.OpenFilesAsync(
                L.T("Select a PackItPro package to locate"), multiple: false, _settings.OutputLocation,
                Dialogs.FileType(L.T("Executable Files"), "*.exe"));
            if (files.Length > 0 && File.Exists(files[0])) await OpenFolderAndSelectAsync(files[0]);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static async Task OpenFolderAndSelectAsync(string filePath)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{filePath}\"",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("Cannot Open Explorer"),
                    L.T("Could not open File Explorer."),
                    detail: filePath + "\n\n" + ex.Message,
                    kind: AlertDialog.Kind.Error);
            }
        }

        private void HandleStubMissingError(Exception ex)
        {
            _log.Error("StubInstaller.exe not found", ex);
            _error.ShowError(
                L.T("StubInstaller.exe was not found.\n\n" +
                "Fix:\n" +
                "1. Run:  .\\build.ps1 -SkipPackItPro\n" +
                "   This publishes StubInstaller and copies it to Resources\\\n\n" +
                "2. Rebuild PackItPro."));
        }

        private static bool IsFileLocked(IOException ex)
        {
            int hr = ex.HResult & 0xFFFF;
            return hr is 0x20 or 0x21
                || ex.Message.Contains("being used by another process", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsDiskFull(IOException ex)
        {
            int hr = ex.HResult & 0xFFFF;
            return hr is 0x70 or 0x27
                || ex.Message.Contains("disk full", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("not enough space", StringComparison.OrdinalIgnoreCase);
        }

        private void CancelPack()
        {
            _packCts?.Cancel();
            _status.Message = L.T("Cancelling...");
            RelayCommand.RequeryAll();
        }

        /// <summary>Stops a running pack and waits until its unfinished files are deleted.</summary>
        internal async Task StopAsync()
        {
            _packCts?.Cancel();
            while (_status.IsPacking) await Task.Delay(50);
        }

        public override void Dispose()
        {
            _packCts?.Cancel();
            _packCts?.Dispose();
            base.Dispose();
        }
    }
}