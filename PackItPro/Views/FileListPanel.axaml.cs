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
            FileListBox.AddHandler(KeyDownEvent, FileListBox_KeyDown, RoutingStrategies.Tunnel);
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

        /// <summary>What the buttons and the handle of a row do with the mouse. Tab goes past them: up to 50 rows would take 150 presses.</summary>
        private void FileListBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Source is TextBox) // Custom Args: the other keys edit the text there
            {
                if (e.Key is not (Key.Enter or Key.Escape)) return;
                FocusRow(FileListBox.SelectedIndex);
            }
            else if (e.Key == Key.Delete) RemoveSelected();
            else if (e.Key == Key.F2) EditArgs();
            else if (e.KeyModifiers == KeyModifiers.Alt && e.Key is Key.Up or Key.Down) MoveSelected(e.Key == Key.Up ? -1 : 1);
            else return;
            e.Handled = true;
        }

        private void EditArgs_Click(object? sender, RoutedEventArgs e) => EditArgs();
        private void MoveUp_Click(object? sender, RoutedEventArgs e) => MoveSelected(-1);
        private void MoveDown_Click(object? sender, RoutedEventArgs e) => MoveSelected(1);
        private void Remove_Click(object? sender, RoutedEventArgs e) => RemoveSelected();

        private void EditArgs() =>
            FileListBox.ContainerFromIndex(FileListBox.SelectedIndex)?.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()?.Focus(NavigationMethod.Tab);

        private void RemoveSelected()
        {
            if (FileListBox.SelectedItem is not FileItemViewModel selected) return;
            int index = FileListBox.SelectedIndex;
            selected.RemoveCommand?.Execute(null);
            FocusRow(Math.Min(index, FileListBox.ItemCount - 1));
        }

        private void MoveSelected(int by)
        {
            int to = FileListBox.SelectedIndex + by;
            if (Main is not { } main || FileListBox.SelectedItem == null || to < 0 || to >= FileListBox.ItemCount) return;
            main.FileList.Items.Move(FileListBox.SelectedIndex, to);
            FocusRow(to);
        }

        private void FocusRow(int index)
        {
            FileListBox.SelectedIndex = index;
            FileListBox.UpdateLayout(); // a moved row is a new one
            FileListBox.ContainerFromIndex(index)?.Focus(NavigationMethod.Directional);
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
            var groups = Main?.FileList.Items.Select(i => i.Options.Group).OfType<string>().Distinct(System.StringComparer.CurrentCultureIgnoreCase).ToList();
            if (row != null && await AppOptionsWindow.ShowAsync(row.FileName, row.Options, usedGroups: groups) is { } options) row.Options = options;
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
