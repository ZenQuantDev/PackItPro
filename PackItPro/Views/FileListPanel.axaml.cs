// PackItPro/Views/FileListPanel.axaml.cs
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using PackItPro.Localization;
using PackItPro.Services;
using PackItPro.ViewModels;
using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    public partial class FileListPanel : UserControl
    {
        private static readonly DataFormat<FileItemViewModel> RowFormat =
            DataFormat.CreateInProcessFormat<FileItemViewModel>("packitpro-row");

        private const double DragThreshold = 4;

        // Set while the left button is down on a row, until it moves far enough to drag.
        private PointerPressedEventArgs? _pendingDrag;

        public FileListPanel()
        {
            InitializeComponent();

            // Tunnel: the list box handles these events itself.
            FileListBox.AddHandler(PointerPressedEvent, Row_PointerPressed, RoutingStrategies.Tunnel);
            FileListBox.AddHandler(PointerMovedEvent, Row_PointerMoved, RoutingStrategies.Tunnel);
            FileListBox.AddHandler(PointerReleasedEvent, (_, _) => _pendingDrag = null, RoutingStrategies.Tunnel);

            SizeChanged += (_, e) => SizeBarRow.IsVisible = e.NewSize.Height >= 330;
            MainBorder.AddHandler(DragDrop.DragOverEvent, OnDragOver);
            MainBorder.AddHandler(DragDrop.DragLeaveEvent, (_, _) => ClearDropMarks());
            MainBorder.AddHandler(DragDrop.DropEvent, OnDrop);
        }

        private MainViewModel? Main => DataContext as MainViewModel;

        // ── Keyboard and context menu ─────────────────────────────────────────

        private void FileListBox_KeyDown(object? sender, KeyEventArgs e)
        {
            // Not while a Custom Args box has focus: Delete edits the text there.
            if (e.Key == Key.Delete && e.Source is not TextBox &&
                FileListBox.SelectedItem is FileItemViewModel selected)
            {
                selected.RemoveCommand?.Execute(null);
                e.Handled = true;
            }
        }

        private void ContextMenu_Opening(object? sender, CancelEventArgs e)
        {
            MarkTrustedItem.CommandParameter = RemoveTrustItem.CommandParameter = FileListBox.SelectedItem;
            MarkTrustedItem.Command = Main?.MarkAsTrustedCommand;
            RemoveTrustItem.Command = Main?.RemoveTrustCommand;
        }

        /// <summary>From the button of a row, or from the menu for the selected one.</summary>
        private async void AppOptions_Click(object? sender, RoutedEventArgs e)
        {
            var row = (sender as Button)?.DataContext as FileItemViewModel ?? FileListBox.SelectedItem as FileItemViewModel;
            if (row != null && await AppOptionsWindow.ShowAsync(row.FileName, row.Options) is { } options) row.Options = options;
        }

        private async void CopyPath_Click(object? sender, RoutedEventArgs e)
        {
            if (Main is not { Status: { Package: { } package } status } || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) return;
            try
            {
                await clipboard.SetTextAsync(package.Path);
                status.Message = L.T("Path copied");
            }
            catch (Exception ex) { Serilog.Log.Warning(ex, "The path could not be copied."); } // another program holds the clipboard
        }

        // ── Drag to reorder ───────────────────────────────────────────────────

        private void Row_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            // Buttons and the Custom Args editor keep their own mouse handling.
            bool onEditor = (e.Source as Visual)?.GetSelfAndVisualAncestors()
                .Any(v => v is Button or TextBox) == true;
            _pendingDrag = !onEditor && RowOf(e.Source) != null &&
                e.GetCurrentPoint(FileListBox).Properties.IsLeftButtonPressed ? e : null;
        }

        private async void Row_PointerMoved(object? sender, PointerEventArgs e)
        {
            if (_pendingDrag is not { } start || RowOf(start.Source) is not { } row) return;

            var delta = e.GetPosition(FileListBox) - start.GetPosition(FileListBox);
            if (Math.Abs(delta.X) < DragThreshold && Math.Abs(delta.Y) < DragThreshold) return;

            _pendingDrag = null;
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(RowFormat, row));
            await DragDrop.DoDragDropAsync(start, data, DragDropEffects.Move);
            ClearDropMarks();
        }

        private static FileItemViewModel? RowOf(object? source) =>
            (source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as FileItemViewModel;

        /// <summary>Row gap nearest to the pointer: insert index and its y position in the list.</summary>
        private (int Index, double Y) FindGap(Point pointer)
        {
            double bottom = 0;
            for (int i = 0; i < FileListBox.ItemCount; i++)
            {
                if (FileListBox.ContainerFromIndex(i) is not { } row ||
                    row.TranslatePoint(default, FileListBox) is not { } top) continue;
                if (pointer.Y < top.Y + row.Bounds.Height / 2) return (i, top.Y);
                bottom = top.Y + row.Bounds.Height;
            }
            return (FileListBox.ItemCount, bottom);
        }

        // ── Drop target: a dragged row, or files from Explorer ────────────────

        private void OnDragOver(object? sender, DragEventArgs e)
        {
            e.Handled = true;
            if (e.DataTransfer.TryGetValue(RowFormat) != null)
            {
                e.DragEffects = DragDropEffects.Move;
                double y = Math.Clamp(FindGap(e.GetPosition(FileListBox)).Y, 0, Math.Max(0, FileListBox.Bounds.Height - 2));
                InsertionLine.Margin = new Thickness(0, y, 0, 0);
                InsertionLine.IsVisible = true;
            }
            else if (e.DataTransfer.TryGetFiles() is { } files)
            {
                e.DragEffects = DragDropEffects.Copy;
                if (DropOverlay.IsVisible) return;
                DropText.Text = L.T("Files: {0}. They go to the end of the list.", files.Length);
                DropOverlay.IsVisible = true;
            }
            else
            {
                e.DragEffects = DragDropEffects.None;
            }
        }

        private async void OnDrop(object? sender, DragEventArgs e)
        {
            e.Handled = true;
            ClearDropMarks();
            if (Main is not { } main) return;

            if (e.DataTransfer.TryGetValue(RowFormat) is { } row)
            {
                MoveRow(main.FileList, row, FindGap(e.GetPosition(FileListBox)).Index);
                return;
            }

            var paths = e.DataTransfer.TryGetFiles()?
                .Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
            if (paths is { Length: > 0 })
                await AddFilesAsync(main, paths);
        }

        internal static void MoveRow(FileListViewModel list, FileItemViewModel row, int insertIndex)
        {
            int from = list.Items.IndexOf(row);
            if (from < 0) return;
            // Taking the row out shifts everything below it up by one.
            int to = insertIndex > from ? insertIndex - 1 : insertIndex;
            if (from == to) return;

            list.Items.Move(from, to);
        }

        private async Task AddFilesAsync(MainViewModel main, string[] paths)
        {
            main.FileList.AddFilesWithValidation(paths, out var result);

            if (result.SuccessCount > 0 || result.SkippedCount > 0)
                await FileAddResultWindow.ShowAsync(Dialogs.MainWindow,
                    result.SuccessCount, result.SkippedCount, result.SkipReasons);

            if (result.SuccessCount > 0 && main.Settings.ScanOnAdd && main.ScanFilesCommand.CanExecute(null))
                main.ScanFilesCommand.Execute(null);
        }

        private void ClearDropMarks()
        {
            InsertionLine.IsVisible = false;
            DropOverlay.IsVisible = false;
        }
    }
}
