// StubInstaller/ViewModels/MainInstallViewModel.cs
// Orchestrates the entire install flow and exposes bindable state to MainInstallWindow.
//
// Design:
//   - Constructed with the already-extracted tempDir and loaded manifest.
//   - BeginInstallAsync() is called by the window when the user clicks "Install".
//   - Progress is reported by mutating InstallerItemViewModel properties, which
//     the bindings pick up automatically via INotifyPropertyChanged.
//   - All InstallerRunner calls happen on Task.Run; all ViewModel mutations
//     are marshalled back to the UI thread via _dispatcher.
using StubInstaller.Localization;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using StubInstaller.Core;
using StubInstaller.Infrastrucure;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace StubInstaller.ViewModels
{
    public enum InstallPhase
    {
        Disclaimer,  // user must accept terms before the app list
        Selection,   // user is reviewing the app list
        Installing,  // install is running
        Complete,    // all done (success or partial)
        Failed,      // fatal error before any installer ran
    }

    public class MainInstallViewModel : ViewModelBase
    {
        private readonly string _tempDir;
        private readonly PackageManifest _manifest;
        private readonly Dispatcher _dispatcher;
        private CancellationTokenSource? _cts;

        // ── Observable collections ────────────────────────────────────────────

        public ObservableCollection<InstallerItemViewModel> Items { get; } = new();

        /// <summary>The same apps under their headings: first those without one, then in the order the groups appear.</summary>
        public IReadOnlyList<AppGroup> Groups { get; }

        // ── Phase ─────────────────────────────────────────────────────────────

        private InstallPhase _phase = InstallPhase.Disclaimer;
        public InstallPhase Phase
        {
            get => _phase;
            private set
            {
                if (SetField(ref _phase, value))
                {
                    OnPropertyChanged(nameof(IsDisclaimerPhase));
                    OnPropertyChanged(nameof(IsSelectionPhase));
                    OnPropertyChanged(nameof(IsInstallingPhase));
                    OnPropertyChanged(nameof(IsCompletePhase));
                    OnPropertyChanged(nameof(ShowsResults));
                    OnPropertyChanged(nameof(FinishedWell));
                    OnPropertyChanged(nameof(FinishedWithProblems));
                    OnPropertyChanged(nameof(CanRetry));
                    OnPropertyChanged(nameof(RestartHint));
                    OnPropertyChanged(nameof(OffersUpdates));
                    OnPropertyChanged(nameof(InstallButtonLabel));
                    RelayCommand.RequeryAll();
                }
            }
        }

        public bool IsDisclaimerPhase => Phase == InstallPhase.Disclaimer;
        public bool IsSelectionPhase => Phase == InstallPhase.Selection;
        public bool IsInstallingPhase => Phase == InstallPhase.Installing;
        public bool IsCompletePhase => Phase == InstallPhase.Complete
                                      || Phase == InstallPhase.Failed;
        /// <summary>The list with the state of each app: while installing and at the end.</summary>
        public bool ShowsResults => IsInstallingPhase || IsCompletePhase;
        public bool FinishedWell => IsCompletePhase && InstallSucceeded;
        public bool FinishedWithProblems => IsCompletePhase && !InstallSucceeded;
        public bool CanRetry => IsCompletePhase && Items.Any(i => i.IsFailed);
        public bool RestartHint => IsCompletePhase && RebootRequired;
        public bool OffersUpdates => FinishedWell && !string.IsNullOrEmpty(_manifest.AutoUpdateScript);

        // ── Disclaimer ───────────────────────────────────────────────────────────

        private bool _disclaimerAccepted;
        public bool DisclaimerAccepted
        {
            get => _disclaimerAccepted;
            set
            {
                if (SetField(ref _disclaimerAccepted, value))
                    RelayCommand.RequeryAll();
            }
        }

        // ── Reboot ───────────────────────────────────────────────────────────────

        private bool _rebootRequired;
        public bool RebootRequired
        {
            get => _rebootRequired;
            private set => SetField(ref _rebootRequired, value);
        }

        // ── Progress ──────────────────────────────────────────────────────────

        private int _overallPercent;
        public int OverallPercent
        {
            get => _overallPercent;
            private set => SetField(ref _overallPercent, value);
        }

        private string _statusMessage = L.T("Please review and accept the terms below.");
        public string StatusMessage
        {
            get => _statusMessage;
            private set => SetField(ref _statusMessage, value);
        }

        private bool _installSucceeded;
        public bool InstallSucceeded
        {
            get => _installSucceeded;
            private set => SetField(ref _installSucceeded, value);
        }

        // ── Package info ──────────────────────────────────────────────────────

        public string PackageName => string.IsNullOrWhiteSpace(_manifest.Title) ? _manifest.PackageName : _manifest.Title;
        public string? WelcomeText => _manifest.WelcomeText;
        public Bitmap? Picture { get; }
        /// <summary>A line between them and the terms.</summary>
        public bool HasWelcome => Picture != null || !string.IsNullOrEmpty(WelcomeText);

        private static Bitmap? ReadPicture(byte[]? png)
        {
            if (png == null) return null;
            try { return new Bitmap(new System.IO.MemoryStream(png)); }
            catch (Exception ex) // whatever the decoder says: the apps matter more
            {
                StubLogger.LogError("The picture of the package cannot be shown", ex);
                return null;
            }
        }
        public bool RequiresAdmin => _manifest.RequiresAdmin;
        public int TotalAppCount => Items.Count;

        /// <summary>Total size of ALL items regardless of selection. Shown in header.</summary>
        public string TotalSizeDisplay
        {
            get
            {
                long bytes = Items.Where(i => i.FileSizeBytes > 0).Sum(i => i.FileSizeBytes);
                string apps = L.T(TotalAppCount == 1 ? "1 app" : "{0} apps", TotalAppCount);
                return bytes > 0 ? $"{apps} · {L.FormatBytes(bytes)}" : apps;
            }
        }

        private int _selectedCount;
        public int SelectedCount
        {
            get => _selectedCount;
            private set
            {
                if (SetField(ref _selectedCount, value))
                {
                    OnPropertyChanged(nameof(SelectionSummary));
                    OnPropertyChanged(nameof(SelectedSizeDisplay));
                    OnPropertyChanged(nameof(InstallButtonLabel));
                    RelayCommand.RequeryAll(); // Install needs at least one selected app
                }
            }
        }

        public string SelectionSummary => L.T("{0} of {1} selected", SelectedCount, TotalAppCount);

        public string SelectedSizeDisplay
        {
            get
            {
                long bytes = Items
                    .Where(i => i.IsSelected && i.FileSizeBytes > 0)
                    .Sum(i => i.FileSizeBytes);
                return bytes > 0 ? $" · {L.FormatBytes(bytes)}" : string.Empty;
            }
        }

        /// <summary>Install button label — shows selected size when known.</summary>
        public string InstallButtonLabel
        {
            get
            {
                long bytes = Items
                    .Where(i => i.IsSelected && i.FileSizeBytes > 0)
                    .Sum(i => i.FileSizeBytes);
                return bytes > 0 ? L.T("Install  ({0})", L.FormatBytes(bytes)) : L.T("Install");
            }
        }

        // ── Commands ──────────────────────────────────────────────────────────

        public ICommand AcceptDisclaimerCommand { get; }
        public ICommand InstallCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand SelectAllCommand { get; }
        public ICommand DeselectAllCommand { get; }
        public ICommand RetryFailedCommand { get; }
        public ICommand OpenLogCommand { get; }
        public ICommand UpdateAppsCommand { get; }

        // ── Constructor ───────────────────────────────────────────────────────

        /// <param name="check">Looks whether an app is installed; tests pass their own.</param>
        internal MainInstallViewModel(PackageManifest manifest, string tempDir, Dispatcher dispatcher,
            Func<DetectInfo?, (InstallState State, string? Version)>? check = null,
            Func<string, CancellationToken, bool>? isMalware = null, Action<string>? startUpdate = null, ThisPc? pc = null)
        {
            _isMalware = isMalware;
            check ??= InstalledApps.Checker();
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _tempDir = tempDir ?? throw new ArgumentNullException(nameof(tempDir));
            _dispatcher = dispatcher;

            // Build item list from manifest
            foreach (var file in manifest.Files.OrderBy(f => f.InstallOrder))
                Items.Add(new InstallerItemViewModel(file, tempDir, check(file.Detect), pc ?? ThisPc.Current));

            Groups = [.. Items.GroupBy(i => i.Group, StringComparer.CurrentCultureIgnoreCase).OrderBy(g => g.Key != null).Select(g => new AppGroup(g.Key, [.. g]))];
            Picture = ReadPicture(manifest.Picture);

            // Watch each item's IsSelected so totals stay in sync
            foreach (var item in Items)
                item.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(InstallerItemViewModel.IsSelected))
                        RecalculateTotals();
                };

            RecalculateTotals();

            AcceptDisclaimerCommand = new RelayCommand(
                _ => { Phase = InstallPhase.Selection; StatusMessage = !Items.Any(i => i.CanSelect)
                         ? L.T("None of these apps is for this PC.")
                         : Items.Where(i => i.CanSelect).All(i => i.InstallState == InstallState.SameOrNewer)
                         ? L.T("All apps are installed already. Tick one to install it again.")
                         : L.T("Choose the apps to install."); },
                _ => DisclaimerAccepted);
            InstallCommand = new RelayCommand(_ => _ = BeginInstallAsync(),
                                                  _ => Phase == InstallPhase.Selection && SelectedCount > 0);
            CancelCommand = new RelayCommand(_ =>
                                                  {
                                                      _cts?.Cancel();
                                                      StatusMessage = L.T("Cancelling after the current app...");
                                                  },
                                                  _ => Phase == InstallPhase.Installing);
            SelectAllCommand = new RelayCommand(_ => SetAllSelected(true),
                                                  _ => Phase == InstallPhase.Selection);
            DeselectAllCommand = new RelayCommand(_ => SetAllSelected(false),
                                                  _ => Phase == InstallPhase.Selection);
            RetryFailedCommand = new RelayCommand(_ => _ = RetryFailedAsync(),
                                                  _ => CanRetry);
            bool updating = false;
            UpdateAppsCommand = new RelayCommand(_ =>
            {
                try
                {
                    (startUpdate ?? WingetUpdate.Start)(_tempDir);
                    updating = true;
                    StubLogger.Log("winget update window opened.");
                    StatusMessage = L.T("winget goes on in its own window. You can close this one.");
                    RelayCommand.RequeryAll();
                }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
                {
                    StubLogger.LogError("The winget update could not be started", ex);
                    StatusMessage = L.T("The update could not be started: {0}", ex.Message);
                }
            }, _ => OffersUpdates && !updating);
            OpenLogCommand = new RelayCommand(_ =>
            {
                var path = Infrastrucure.StubLogger.LogPath;
                if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = path,
                        UseShellExecute = true
                    });
            }, _ => !string.IsNullOrEmpty(Infrastrucure.StubLogger.LogPath));
        }

        // ── Install flow ──────────────────────────────────────────────────────

        private async Task BeginInstallAsync()
        {
            if (Phase != InstallPhase.Selection) return;

            Phase = InstallPhase.Installing;
            StatusMessage = L.T("Installing...");
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            var toRun = Items.Where(i => i.IsSelected).ToList();
            var files = toRun.Select(i => _manifest.Files.First(f => f.Name == i.FileName)).ToList();
            int done = 0;

            StatusMessage = L.T("Your antivirus is checking the files...");
            var result = await InstallRun.RunAsync(_manifest, _tempDir, files,
                started: file => Dispatch(() =>
                {
                    var item = toRun[done];
                    item.Status = InstallItemStatus.Installing;
                    StatusMessage = L.T("Installing {0}... ({1}/{2})", item.DisplayName, done + 1, toRun.Count);
                    OverallPercent = done * 100 / toRun.Count;
                }),
                finished: app => Dispatch(() =>
                {
                    var item = toRun[done++];
                    item.Status = app.Success ? InstallItemStatus.Done : InstallItemStatus.Failed;
                    item.StatusDetail = ExitCodeClassifier.Describe(app.ExitCode, app.File.InstallType);
                }),
                ct, _isMalware);

            _cts.Dispose();
            _cts = null;

            Dispatch(() =>
            {
                if (result.Malware != null)
                {
                    var flagged = toRun.First(i => i.FileName == result.Malware.Name);
                    (flagged.Status, flagged.StatusDetail) = (InstallItemStatus.Failed, L.T("Flagged by your antivirus"));
                }
                // The chosen apps that did not run
                var left = toRun.Where(i => i.Status == InstallItemStatus.Waiting).ToList();
                foreach (var item in left) item.Status = InstallItemStatus.Skipped;
                _heldBack = result.StoppedBy != null || result.Malware != null ? left : [];

                if (result.RebootRequired) RebootRequired = true;
                bool anyFailed = Items.Any(i => i.Status == InstallItemStatus.Failed);
                int skipped = Items.Count(i => i.Status == InstallItemStatus.Skipped); // a retry leaves those of an earlier Cancel
                InstallSucceeded = !anyFailed && !result.Cancelled && skipped == 0;
                OverallPercent = 100;
                Phase = InstallPhase.Complete;
                StatusMessage = result.Cancelled
                    ? L.T("Installation cancelled. {0} of {1} apps were processed.", result.Done, toRun.Count)
                    : result.Malware != null
                    ? L.T("Your antivirus flagged {0}, so the installation was stopped.", result.Malware.ResolvedDisplayName)
                    : result.StoppedBy != null
                    ? L.T("{0} did not install, so the apps after it were not started.", result.StoppedBy.ResolvedDisplayName)
                    : anyFailed
                    ? L.T("Completed with errors — see the log for details.")
                    : skipped > 0
                    ? L.T("The other apps are installed, {0} skipped.", skipped)
                    : RebootRequired
                        ? L.T("All apps installed. A restart is required to complete setup.")
                        : L.T("All apps installed successfully.");
            });
        }

        private readonly Func<string, CancellationToken, bool>? _isMalware;

        /// <summary>Apps that did not start because of another one: a "must work" app failed, or one was flagged. A retry runs them too.</summary>
        private List<InstallerItemViewModel> _heldBack = [];

        private async Task RetryFailedAsync()
        {
            // Reset failed items back to Waiting and re-select them
            foreach (var item in Items.Where(i => i.Status == InstallItemStatus.Failed).Concat(_heldBack).ToList())
            {
                item.Status = InstallItemStatus.Waiting;
                item.StatusDetail = string.Empty;
                item.IsSelected = true;
            }
            // Deselect everything else so only the previously-failed items run
            foreach (var item in Items.Where(i => i.Status != InstallItemStatus.Waiting))
                item.IsSelected = false;

            Phase = InstallPhase.Selection;
            await BeginInstallAsync();
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void RecalculateTotals()
        {
            SelectedCount = Items.Count(i => i.IsSelected);
        }

        private void SetAllSelected(bool value)
        {
            foreach (var item in Items)
                item.IsSelected = value;
        }

        private void Dispatch(Action action)
        {
            if (_dispatcher.CheckAccess())
                action();
            else
                _dispatcher.Invoke(action);
        }
    }

    // Minimal RelayCommand — same pattern as PackItPro, avoids a dependency on it
    internal class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;
        private readonly Func<object?, bool>? _canExecute;

        public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        private static event EventHandler? Requery;

        public event EventHandler? CanExecuteChanged
        {
            add => Requery += value;
            remove => Requery -= value;
        }

        /// <summary>Makes every bound button ask CanExecute again. Call on the UI thread.</summary>
        internal static void RequeryAll() => Requery?.Invoke(null, EventArgs.Empty);

        public bool CanExecute(object? p) => _canExecute?.Invoke(p) ?? true;
        public void Execute(object? p) => _execute(p);
    }
}