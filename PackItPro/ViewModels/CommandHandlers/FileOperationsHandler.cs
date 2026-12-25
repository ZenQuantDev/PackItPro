// PackItPro/ViewModels/CommandHandlers/FileOperationsHandler.cs
using PackItPro.Localization;
using PackItPro.Services;
using PackItPro.Views;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PackItPro.ViewModels.CommandHandlers
{
    public class FileOperationsHandler : CommandHandlerBase
    {
        private readonly FileListViewModel _fileList;
        private readonly SettingsViewModel _settings;
        private readonly ICommand _scanFilesCommand;

        public ICommand BrowseFilesCommand { get; }
        public ICommand ClearAllFilesCommand { get; }
        public ICommand ExportListCommand { get; }

        public FileOperationsHandler(
            FileListViewModel fileList,
            SettingsViewModel settings,
            ICommand scanFilesCommand)
        {
            _fileList = fileList ?? throw new ArgumentNullException(nameof(fileList));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _scanFilesCommand = scanFilesCommand;

            BrowseFilesCommand = new AsyncRelayCommand(ExecuteBrowseFilesAsync);
            ClearAllFilesCommand = new AsyncRelayCommand(ExecuteClearAllFilesAsync, _ => _fileList.HasFiles);
            ExportListCommand = new AsyncRelayCommand(ExecuteExportListAsync, _ => _fileList.HasFiles);

            // FIX: Named method — can be unsubscribed in Dispose.
            // The old anonymous lambda was never removed, so FileListViewModel
            // held a reference to this handler for the entire process lifetime.
            _fileList.PropertyChanged += OnFileListPropertyChanged;
        }

        private void OnFileListPropertyChanged(
            object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(FileListViewModel.HasFiles))
                RaiseCanExecuteChanged();
        }

        // ── Browse Files ──────────────────────────────────────────────────────

        private async Task ExecuteBrowseFilesAsync(object? parameter)
        {
            var files = await Dialogs.OpenFilesAsync(L.T("Add Files to Package"), multiple: true, startFolder: null,
                Dialogs.FileType(L.T("All Files"), "*.*"),
                Dialogs.FileType(L.T("Installers"), "*.exe", "*.msi", "*.msp", "*.msix", "*.msixbundle", "*.appx", "*.appxbundle"),
                Dialogs.FileType(L.T("Scripts"), "*.bat", "*.cmd", "*.ps1"));
            if (files.Length == 0) return;

            _fileList.AddFilesWithValidation(files, out var result);

            if (result.SuccessCount > 0 || result.SkippedCount > 0)
                await FileAddResultWindow.ShowAsync(
                    Dialogs.Owner,
                    result.SuccessCount,
                    result.SkippedCount,
                    result.SkipReasons);

            TriggerScanOnAddIfEnabled(result.SuccessCount);
        }

        // ── Clear All Files ───────────────────────────────────────────────────

        private async Task ExecuteClearAllFilesAsync(object? parameter)
        {
            if (_fileList.Count == 0) return;

            bool confirmed = await ConfirmDialog.ShowAsync(
                Dialogs.Owner,
                L.T("Clear File List"),
                L.T("Remove all {0} file(s) from the list?", _fileList.Count),
                confirmLabel: L.T("Clear All"),
                cancelLabel: L.T("Cancel"),
                kind: ConfirmDialog.Kind.Danger);

            if (confirmed)
                _fileList.ClearAll();
        }

        // ── Export List ───────────────────────────────────────────────────────

        private async Task ExecuteExportListAsync(object? parameter)
        {
            if (!_fileList.HasFiles)
            {
                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("Nothing to Export"),
                    L.T("No files in the list to export."),
                    kind: AlertDialog.Kind.Info);
                return;
            }

            string? path = await Dialogs.SaveFileAsync(
                L.T("Export File List"),
                $"PackItPro_FileList_{DateTime.Now:yyyyMMdd_HHmmss}",
                "csv",
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Dialogs.FileType(L.T("CSV File"), "*.csv"),
                Dialogs.FileType(L.T("Text File"), "*.txt"));
            if (path == null) return;

            try
            {
                bool isCsv = Path.GetExtension(path)
                    .Equals(".csv", StringComparison.OrdinalIgnoreCase);

                string content = isCsv ? BuildCsvExport() : BuildTextExport();
                File.WriteAllText(path, content, Encoding.UTF8);

                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("Export Complete"),
                    L.T("File list exported — {0} file(s) listed.", _fileList.Count),
                    detail: path,
                    kind: AlertDialog.Kind.Success);
            }
            catch (Exception ex)
            {
                await AlertDialog.ShowAsync(
                    Dialogs.Owner,
                    L.T("Export Failed"),
                    L.T("Failed to export file list:\n{0}", ex.Message),
                    kind: AlertDialog.Kind.Error);
            }
        }

        // ── Scan-on-add ───────────────────────────────────────────────────────

        private void TriggerScanOnAddIfEnabled(int addedCount)
        {
            if (!_settings.ScanOnAdd) return;
            if (addedCount <= 0) return;
            if (!_scanFilesCommand.CanExecute(null)) return;

            _scanFilesCommand.Execute(null);
        }

        // ── Export builders ───────────────────────────────────────────────────

        private string BuildCsvExport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("File Name,File Path,Size,Status,Detections,Total Scans");
            foreach (var item in _fileList.Items)
            {
                sb.AppendLine(
                    $"\"{EscapeCsv(item.FileName)}\"," +
                    $"\"{EscapeCsv(item.FilePath)}\"," +
                    $"\"{EscapeCsv(item.Size)}\"," +
                    $"\"{item.Status}\"," +
                    $"{item.Positives}," +
                    $"{item.TotalScans}");
            }
            return sb.ToString();
        }

        private string BuildTextExport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("PackItPro — File List Export");
            sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Files: {_fileList.Count}");
            sb.AppendLine(new string('-', 60));
            sb.AppendLine();
            int i = 1;
            foreach (var item in _fileList.Items)
            {
                sb.AppendLine($"{i++,3}. {item.FileName}");
                sb.AppendLine($"      Path:   {item.FilePath}");
                sb.AppendLine($"      Size:   {item.Size}");
                sb.AppendLine($"      Status: {item.Status}" +
                    (item.TotalScans > 0 ? $"  ({item.Positives}/{item.TotalScans} detections)" : ""));
                sb.AppendLine();
            }
            return sb.ToString();
        }

        private static string EscapeCsv(string value) =>
            value?.Replace("\"", "\"\"") ?? "";

        // ── Dispose ───────────────────────────────────────────────────────────

        public override void Dispose()
        {
            // FIX: Unsubscribe so FileListViewModel no longer holds a reference to us.
            _fileList.PropertyChanged -= OnFileListPropertyChanged;
            base.Dispose();
        }
    }
}