// PackItPro/ViewModels/SummaryViewModel.cs
using PackItPro.Localization;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;

namespace PackItPro.ViewModels
{
    public class SummaryViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly FileListViewModel _fileListViewModel;
        private readonly SettingsViewModel _settingsViewModel;
        private bool _disposed;

        // Cached stub size so we're not hitting disk on every property change.
        // Lazily loaded on first access; null means not yet measured.
        private long? _cachedStubBytes;

        public SummaryViewModel(FileListViewModel fileListViewModel, SettingsViewModel settingsViewModel)
        {
            _fileListViewModel = fileListViewModel ?? throw new ArgumentNullException(nameof(fileListViewModel));
            _settingsViewModel = settingsViewModel ?? throw new ArgumentNullException(nameof(settingsViewModel));

            _fileListViewModel.PropertyChanged += OnFileListPropertyChanged;
            _settingsViewModel.PropertyChanged += OnSettingsPropertyChanged;
        }

        private void OnFileListPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(FileListViewModel.Count)
                               or nameof(FileListViewModel.TotalSize)
                               or nameof(FileListViewModel.CleanCount)
                               or nameof(FileListViewModel.InfectedCount)
                               or nameof(FileListViewModel.FailedCount)
                               or nameof(FileListViewModel.SkippedCount)
                               or nameof(FileListViewModel.TrustedCount))
            {
                NotifySummaryChanged();
            }
        }

        private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is "" or nameof(SettingsViewModel.RequiresAdmin)
                               or nameof(SettingsViewModel.CompressionLevel)
                               or nameof(SettingsViewModel.MaxFilesInList))
            {
                NotifySummaryChanged();
            }
        }

        /// <summary>After a change of the language.</summary>
        public void RefreshTexts() => OnPropertyChanged("");

        private void NotifySummaryChanged()
        {
            OnPropertyChanged(nameof(Files));
            OnPropertyChanged(nameof(CleanFiles));
            OnPropertyChanged(nameof(InfectedFiles));
            OnPropertyChanged(nameof(FailedScans));
            OnPropertyChanged(nameof(SkippedFiles));
            OnPropertyChanged(nameof(TrustedFiles));
            OnPropertyChanged(nameof(TotalSize));
            OnPropertyChanged(nameof(Status));
            OnPropertyChanged(nameof(StatusKey));
            OnPropertyChanged(nameof(EstimatedPackageSize));
            OnPropertyChanged(nameof(EstimatedTime));
            OnPropertyChanged(nameof(RequiresAdminText));
            OnPropertyChanged(nameof(FilesLabel));
            OnPropertyChanged(nameof(MaxFiles));
            OnPropertyChanged(nameof(MaxFilesText));
            OnPropertyChanged(nameof(ScannedFiles));
            OnPropertyChanged(nameof(AllScanned));
        }

        // ── File list summary ─────────────────────────────────────────────────

        public int Files => _fileListViewModel.Count;
        public long TotalSize => _fileListViewModel.TotalSize;
        public int CleanFiles => _fileListViewModel.CleanCount;
        public int InfectedFiles => _fileListViewModel.InfectedCount;
        public int FailedScans => _fileListViewModel.FailedCount;
        public int SkippedFiles => _fileListViewModel.SkippedCount;
        public int TrustedFiles => _fileListViewModel.TrustedCount;
        public string RequiresAdminText => _settingsViewModel.RequiresAdmin ? L.T("Yes") : L.T("No");

        /// <summary>Maximum files allowed, sourced from settings.</summary>
        public int MaxFiles => _settingsViewModel.SettingsModel.MaxFilesInList;

        public string MaxFilesText => L.T("Maximum {0} files per package", MaxFiles);

        /// <summary>"X / Y" label shown in the Total Files card.</summary>
        public string FilesLabel => $"{Files} / {MaxFiles}";

        /// <summary>
        /// Files that have a definitive scan result: clean, infected, failed, or trusted.
        /// Trusted files count as "resolved" — the user has explicitly acknowledged them.
        /// </summary>
        public int ScannedFiles => CleanFiles + InfectedFiles + FailedScans + TrustedFiles;

        /// <summary>
        /// True when every file in the list has been either scanned or marked trusted.
        /// Previously this was false whenever any file was trusted, which was wrong.
        /// </summary>
        public bool AllScanned => Files > 0 && ScannedFiles == Files;

        public string Status => L.T(StatusKey);

        /// <summary>The English text, whatever the language: it picks the color.</summary>
        public string StatusKey
        {
            get
            {
                if (_fileListViewModel.HasInfectedFiles) return "Infected Files";
                if (_fileListViewModel.FailedCount > 0) return "Scan Errors";
                if (_fileListViewModel.Count == 0) return "No Files";
                return "Ready";
            }
        }

        // ── Size estimation ───────────────────────────────────────────────────

        /// <summary>
        /// Shows an honest output size estimate: real payload bytes + real stub bytes.
        /// Does NOT apply fake compression ratio multipliers — compression gain on
        /// .exe/.msi files (the primary use case) is near zero, so false estimates
        /// actively mislead users.
        /// </summary>
        public string EstimatedPackageSize
        {
            get
            {
                if (TotalSize == 0) return L.T("Add files to see estimate");

                long stubBytes = GetStubSize();
                long payloadBytes = TotalSize;
                long totalBytes = payloadBytes + stubBytes;

                string compressionNote = _settingsViewModel.CompressionLevel switch
                {
                    0 => L.T(" (no compression)"),
                    1 => L.T(" (may compress text/source files)"),
                    2 => L.T(" (may compress text/source files further)"),
                    3 => L.T(" (maximum — may compress text/source files further)"),
                    _ => ""
                };

                if (stubBytes > 0)
                {
                    return L.T("~{0} total" +
                           "\n{1} payload  +  {2} stub", L.FormatBytes(totalBytes), L.FormatBytes(payloadBytes), L.FormatBytes(stubBytes)) +
                           compressionNote;
                }

                // Stub not found — show payload-only estimate
                return L.T("~{0} payload{1}", L.FormatBytes(payloadBytes), compressionNote);
            }
        }

        // ── Time estimation ───────────────────────────────────────────────────

        public string EstimatedTime
        {
            get
            {
                if (TotalSize == 0) return "—";

                // Rough estimate: compression at ~120 MB/s for Fast, ~50 MB/s for Max
                // plus ~3s for manifest/hash/inject overhead
                double mbPerSecond = _settingsViewModel.CompressionLevel switch
                {
                    0 => 500.0,  // Store-only: just IO
                    1 => 120.0,  // Deflate 6
                    2 => 70.0,   // Deflate 7
                    3 => 50.0,   // Deflate 9
                    _ => 120.0
                };

                double mb = TotalSize / (1024.0 * 1024.0);
                long estimatedSeconds = Math.Max(2, (long)(mb / mbPerSecond) + 3);

                if (estimatedSeconds < 60)
                    return L.T("~{0} sec", estimatedSeconds);

                long minutes = estimatedSeconds / 60;
                long seconds = estimatedSeconds % 60;
                return seconds > 0 ? L.T("~{0}m {1}s", minutes, seconds) : L.T("~{0} min", minutes);
            }
        }

        // ── Stub size helper ──────────────────────────────────────────────────

        private long GetStubSize()
        {
            if (_cachedStubBytes.HasValue) return _cachedStubBytes.Value;

            try
            {
                // Ask the same locator the Packager uses — consistent path resolution.
                // If it throws (stub not built yet), we return 0 and don't cache,
                // so it retries on the next property access.
                var stubPath = Services.StubLocator.FindStubInstaller(null);
                _cachedStubBytes = new FileInfo(stubPath).Length;
                return _cachedStubBytes.Value;
            }
            catch
            {
                return 0; // Stub not found yet — show payload-only estimate
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        // ── Disposal ──────────────────────────────────────────────────────────

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            if (disposing)
            {
                _fileListViewModel.PropertyChanged -= OnFileListPropertyChanged;
                _settingsViewModel.PropertyChanged -= OnSettingsPropertyChanged;
            }
            _disposed = true;
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}