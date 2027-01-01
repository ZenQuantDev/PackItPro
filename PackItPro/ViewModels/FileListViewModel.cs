// PackItPro/ViewModels/FileListViewModel.cs
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace PackItPro.ViewModels
{
    /// <summary>
    /// Manages the list of installer files to be packaged.
    /// Provides validation, sorting, duplicate detection, and file size calculation.
    /// </summary>
    public class FileListViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly ObservableCollection<FileItemViewModel> _items = new();
        private readonly AppSettings _settings;
        private readonly HashSet<string> _executableExtensions;
        private long _cachedTotalSize = -1;
        private bool _disposed;

        /// <summary>The observable collection of files in the list.</summary>
        public ObservableCollection<FileItemViewModel> Items => _items;

        /// <summary>
        /// Total number of files in the list.
        /// Used to enforce <see cref="AppSettings.MaxFilesInList"/> and show progress.
        /// </summary>
        public int Count => _items.Count;

        /// <summary>
        /// Combined size in bytes of all files in the list.
        /// Cached and invalidated when items are added/removed.
        /// </summary>
        public long TotalSize
        {
            get
            {
                if (_cachedTotalSize == -1)
                {
                    _cachedTotalSize = 0;
                    foreach (var item in _items)
                    {
                        try
                        {
                            if (File.Exists(item.FilePath))
                                _cachedTotalSize += new FileInfo(item.FilePath).Length;
                        }
                        catch { /* File deleted between add and render — skip */ }
                    }
                }
                return _cachedTotalSize;
            }
        }

        /// <summary>Count of files marked as clean (no threats detected).</summary>
        public int CleanCount => _items.Count(f => f.Status == FileStatusEnum.Clean);

        /// <summary>Count of files flagged as infected by VirusTotal.</summary>
        public int InfectedCount => _items.Count(f => f.Status == FileStatusEnum.Infected);

        /// <summary>Count of files that failed VirusTotal scanning.</summary>
        public int FailedCount => _items.Count(f => f.Status == FileStatusEnum.ScanFailed);

        /// <summary>Count of files that were skipped (non-executable when OnlyScanExecutables is true).</summary>
        public int SkippedCount => _items.Count(f => f.Status == FileStatusEnum.Skipped);

        /// <summary>Count of files marked as trusted by the user (false positives).</summary>
        public int TrustedCount => _items.Count(f => f.Status == FileStatusEnum.Trusted);

        /// <summary>
        /// True when at least one file has been added to the list.
        /// Used to enable/disable the "Pack Now" button and show/hide empty state.
        /// </summary>
        public bool HasFiles => _items.Any();

        /// <summary>
        /// True when at least one file is marked as infected.
        /// Used to show warning banner in the disclaimer and prevent accidental packing of threats.
        /// </summary>
        public bool HasInfectedFiles => _items.Any(f => f.Status == FileStatusEnum.Infected);
        public bool HasUnscanned => _items.Any(f => f.Status is FileStatusEnum.Pending or FileStatusEnum.ScanFailed);

        /// <summary>Opens a file browser to add installer files to the list.</summary>
        public ICommand AddFilesCommand { get; }

        /// <summary>Removes all files from the list after user confirmation.</summary>
        public ICommand ClearAllFilesCommand { get; }

        /// <summary>Removes the selected file from the list.</summary>
        public ICommand RemoveFileCommand { get; }

        public FileListViewModel(AppSettings settings, HashSet<string> executableExtensions)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _executableExtensions = executableExtensions ?? throw new ArgumentNullException(nameof(executableExtensions));

            AddFilesCommand = new RelayCommand(ExecuteAddFiles);
            ClearAllFilesCommand = new RelayCommand(_ => ClearAll());
            RemoveFileCommand = new RelayCommand(ExecuteRemoveFile);
            UndoRemoveCommand = new RelayCommand(_ => UndoRemove(), _ => CanUndo);

            _items.CollectionChanged += OnItemsCollectionChanged;
        }

        private void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            _cachedTotalSize = -1;
            for (int i = 0; i < _items.Count; i++)
                _items[i].InstallOrder = i;
            NotifyListChanged();
        }

        /// <summary>After a change of the language.</summary>
        public void RefreshTexts()
        {
            foreach (var item in _items)
            {
                item.Size = L.FormatBytes(FileLength(item.FilePath));
                item.RefreshTexts();
            }
        }

        public void ClearAll()
        {
            if (_items.Count == 0) return;
            _removed.Push(_items.Select((item, i) => (i, item)).ToList());
            _items.Clear();
            OnPropertyChanged(nameof(CanUndo));
            RelayCommand.RequeryAll();
        }

        // ── Undo of Remove and Clear All ──────────────────────────────────────

        // One entry per step: the rows it took out and where they were.
        private readonly Stack<List<(int Index, FileItemViewModel Item)>> _removed = new();

        /// <summary>Puts back what the last Remove or Clear All took out.</summary>
        public ICommand UndoRemoveCommand { get; }
        public bool CanUndo => _removed.Count > 0;

        private void UndoRemove()
        {
            foreach (var (index, item) in _removed.Pop())
            {
                // Added again meanwhile, or no room any more.
                if (_items.Count >= _settings.MaxFilesInList || HasName(item.FileName)) continue;
                _items.Insert(Math.Min(index, _items.Count), item);
            }
            OnPropertyChanged(nameof(CanUndo));
            RelayCommand.RequeryAll();
        }

        private bool HasName(string name) => _items.Any(i => i.FileName.Equals(name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Another project was opened: the rows of the one before cannot come back.</summary>
        internal void ForgetRemoved()
        {
            _removed.Clear();
            OnPropertyChanged(nameof(CanUndo));
            RelayCommand.RequeryAll();
        }

        /// <summary>A newer installer for a row; its place, arguments and options stay. False when another row has that file name.</summary>
        internal bool Replace(FileItemViewModel item, string path, AppSource source)
        {
            string name = Path.GetFileName(path);
            if (_items.Any(i => i != item && i.FileName.Equals(name, StringComparison.OrdinalIgnoreCase))) return false;
            (item.FilePath, item.FileName, item.Bytes, item.Source) = (path, name, FileLength(path), source);
            item.Size = L.FormatBytes(item.Bytes);
            _ = item.LoadInfoAsync();
            (item.ScannedHash, item.IsTrustedFalsePositive, item.FlaggedBy, item.Status) = (null, false, null, FileStatusEnum.Pending);
            _cachedTotalSize = -1;
            NotifyListChanged();
            return true;
        }

        private string _sortColumn = "";
        private bool _sortAscending = true;

        /// <summary>
        /// Sorts the file list by the specified column.
        /// Toggling the same column reverses the sort order.
        /// Valid columns: "FileName", "Size", "Status", "InstallOrder".
        /// </summary>
        /// <param name="column">The column name to sort by.</param>
        public void SortBy(string column)
        {
            if (_sortColumn == column)
                _sortAscending = !_sortAscending;
            else
            {
                _sortColumn = column;
                _sortAscending = true;
            }

            var sorted = _sortAscending
                ? column switch
                {
                    "FileName" => _items.OrderBy(f => f.FileName).ToList(),
                    "Size" => _items.OrderBy(f => FileLength(f.FilePath)).ToList(),
                    "Status" => _items.OrderBy(f => f.Status.ToString()).ToList(),
                    _ => _items.OrderBy(f => f.InstallOrder).ToList(),
                }
                : column switch
                {
                    "FileName" => _items.OrderByDescending(f => f.FileName).ToList(),
                    "Size" => _items.OrderByDescending(f => FileLength(f.FilePath)).ToList(),
                    "Status" => _items.OrderByDescending(f => f.Status.ToString()).ToList(),
                    _ => _items.OrderByDescending(f => f.InstallOrder).ToList(),
                };

            for (int i = 0; i < sorted.Count; i++)
            {
                int current = _items.IndexOf(sorted[i]);
                if (current != i) _items.Move(current, i);
            }
        }

        public class AddFilesResult
        {
            /// <summary>Number of files successfully added to the list.</summary>
            public int SuccessCount { get; set; }

            /// <summary>Number of files rejected (duplicate, invalid type, etc.).</summary>
            public int SkippedCount { get; set; }

            /// <summary>List of reasons why files were skipped.</summary>
            public List<string> SkipReasons { get; } = new();
        }

        /// <summary>A file that changed after its scan is not scanned any more, nor trusted: the package must not call it clean.</summary>
        internal async Task ForgetOutdatedScansAsync()
        {
            foreach (var item in _items.Where(i => i.Status is FileStatusEnum.Clean or FileStatusEnum.Trusted).ToList())
            {
                if (await Task.Run(() => FileHasher.ComputeFileHashString(item.FilePath)) == item.ScannedHash) continue;
                item.IsTrustedFalsePositive = false;
                item.Status = FileStatusEnum.Pending;
            }
        }

        /// <summary>The trust in this content is gone: rows with it, removed ones too, need a scan again.</summary>
        internal void ForgetTrust(string hash)
        {
            foreach (var item in _items.Concat(_removed.SelectMany(step => step.Select(r => r.Item))).Where(i => i.IsTrustedFalsePositive && i.ScannedHash == hash).ToList())
            {
                item.IsTrustedFalsePositive = false;
                item.Status = FileStatusEnum.Pending;
            }
        }

        /// <summary>
        /// Validates and adds files to the list, respecting the file limit and filtering invalid types.
        /// </summary>
        /// <param name="paths">Array of file paths to validate and add.</param>
        /// <param name="result">Output parameter containing success/skip counts and reasons.</param>
        public void AddFilesWithValidation(string[] paths, out AddFilesResult result)
        {
            result = new AddFilesResult();

            if (_items.Count >= _settings.MaxFilesInList)
            {
                result.SkippedCount = paths.Length;
                result.SkipReasons.Add(L.T("File limit reached ({0} files maximum)", _settings.MaxFilesInList));
                return;
            }

            var skipReasons = new List<string>();
            var names = _items.Select(i => i.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var validFiles = paths
                .Where(p =>
                {
                    // ── Duplicate check ──────────────────────────────────────
                    // Must be the FIRST guard: a file already in the list that
                    // has since been deleted from disk should report "already in
                    // list", not "file not found".
                    // OrdinalIgnoreCase because Windows paths are case-insensitive.
                    if (_items.Any(existing =>
                            string.Equals(existing.FilePath, p, StringComparison.OrdinalIgnoreCase)))
                    {
                        skipReasons.Add(L.T("Already in list: {0}", Path.GetFileName(p)));
                        return false;
                    }

                    if (Directory.Exists(p))
                    {
                        skipReasons.Add(L.T("Folders cannot be added, only files: {0}", Path.GetFileName(p)));
                        return false;
                    }

                    if (!File.Exists(p))
                    {
                        skipReasons.Add(L.T("File not found: {0}", Path.GetFileName(p)));
                        return false;
                    }
                    return true;
                })
                .Select(p =>
                {
                    try { return new FileInfo(p); }
                    catch (Exception ex)
                    {
                        skipReasons.Add(L.T("Cannot access: {0} ({1})", Path.GetFileName(p), ex.Message));
                        return null;
                    }
                })
                .Where(fi => fi != null)
                .Where(fi =>
                {
                    if (fi!.Length == 0)
                    {
                        skipReasons.Add(L.T("Zero-byte file: {0}", fi.Name));
                        return false;
                    }
                    return true;
                })
                // Validate file type — only accepted installer/script types allowed in a package.
                // NOTE: OnlyScanExecutables affects SCANNING, not adding. All valid installer
                // types can always be added to the list.
                .Where(fi =>
                {
                    string ext = Path.GetExtension(fi!.Name).ToLowerInvariant();
                    if (_executableExtensions.Contains(ext))
                        return true;

                    skipReasons.Add(L.T("Unsupported file type: {0} ({1})\n  PackItPro packages installer files (.exe, .msi, .msix, .bat, etc.)", fi.Name, ext));
                    return false;
                })
                // A package is one flat folder: two files with one name would overwrite each other.
                .Where(fi =>
                {
                    if (names.Add(fi!.Name)) return true;
                    skipReasons.Add(L.T("Another file with this name is in the list: {0}", fi.Name));
                    return false;
                })
                .Select(fi => fi!.FullName)
                .ToList();

            int room = _settings.MaxFilesInList - _items.Count;
            foreach (var extra in validFiles.Skip(room))
                skipReasons.Add(L.T("File limit reached ({0} files maximum): {1}", _settings.MaxFilesInList, Path.GetFileName(extra)));
            validFiles = validFiles.Take(room).ToList();

            foreach (var file in validFiles)
            {
                var fileInfo = new FileInfo(file);
                var fileItem = new FileItemViewModel
                {
                    FileName = Path.GetFileName(file),
                    FilePath = file,
                    Size = L.FormatBytes(fileInfo.Length),
                    Bytes = fileInfo.Length,
                    Status = FileStatusEnum.Pending,
                    Positives = 0,
                    TotalScans = 0,
                    InstallOrder = _items.Count
                };
                fileItem.RemoveCommand = new RelayCommand(_ => ExecuteRemoveFile(fileItem));
                fileItem.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName is nameof(FileItemViewModel.Status) or nameof(FileItemViewModel.DisplayName)) NotifyListChanged();
                };
                _items.Add(fileItem);
                _ = fileItem.LoadInfoAsync();
            }

            result.SuccessCount = validFiles.Count;
            result.SkippedCount = skipReasons.Count;
            result.SkipReasons.AddRange(skipReasons);
        }

        public void AddFilesWithValidation(string[] paths)
            => AddFilesWithValidation(paths, out _);

        private void ExecuteAddFiles(object? parameter)
        {
            if (parameter is string[] filePaths)
                AddFilesWithValidation(filePaths);
        }

        private void ExecuteRemoveFile(object? parameter)
        {
            try
            {
                if (parameter is FileItemViewModel item && _items.IndexOf(item) is >= 0 and int index)
                {
                    _removed.Push([(index, item)]);
                    _items.RemoveAt(index);
                    OnPropertyChanged(nameof(CanUndo));
                    RelayCommand.RequeryAll();
                }
            }
            catch (Exception ex)
            {
                Serilog.Log.Error(ex, "A file could not be removed from the list.");
            }
        }

        private void NotifyListChanged()
        {
            OnPropertyChanged(nameof(Count));
            OnPropertyChanged(nameof(TotalSize));
            OnPropertyChanged(nameof(HasFiles));
            OnPropertyChanged(nameof(HasInfectedFiles));
            OnPropertyChanged(nameof(HasUnscanned));
            OnPropertyChanged(nameof(CleanCount));
            OnPropertyChanged(nameof(InfectedCount));
            OnPropertyChanged(nameof(FailedCount));
            OnPropertyChanged(nameof(SkippedCount));
            OnPropertyChanged(nameof(TrustedCount));
        }

        private static long FileLength(string path) => new FileInfo(path) is { Exists: true } file ? file.Length : 0;

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            if (disposing)
            {
                _items.CollectionChanged -= OnItemsCollectionChanged;
                _items.Clear();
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