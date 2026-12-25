// PackItPro/Views/PackItProSettingsWindow.axaml.cs
using PackItPro.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Models;
using PackItPro.Services;
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace PackItPro.Views
{
    public partial class PackItProSettingsWindow : Window
    {
        private readonly string _settingsFilePath;
        private readonly TrustStore? _trustStore;

        private readonly ObservableCollection<TrustEntryRow> _trustRows = new();

        public string DefaultFileName { get; private set; } = "";
        public string OutputLocation { get; private set; } = "";
        public int MinDetections { get; private set; }
        public int MaxFiles { get; private set; }
        public bool ScanOnAdd { get; private set; }

        public PackItProSettingsWindow(AppSettings current, string settingsFilePath,
                                       TrustStore? trustStore = null)
        {
            InitializeComponent();
            _settingsFilePath = settingsFilePath;
            _trustStore = trustStore;

            OutputLocation = current.OutputLocation ?? "";
            OutputLocationText.Text = OutputLocation;
            SettingsPathText.Text = settingsFilePath;
            OutputFileNameBox.Text = current.DefaultFileName;
            MinDetectionsBox.Text = current.MinimumDetectionsToFlag.ToString();
            MaxFilesBox.Text = current.MaxFilesInList.ToString();
            ScanOnAddBox.IsChecked = current.ScanOnAdd;

            LoadTrustEntries();
            TrustedHashList.ItemsSource = _trustRows;
        }

        private void LoadTrustEntries()
        {
            _trustRows.Clear();
            if (_trustStore == null) return;
            foreach (var entry in _trustStore.GetAll())
                _trustRows.Add(new TrustEntryRow(entry));
            RefreshTrustVisibility();
        }

        private void RefreshTrustVisibility()
        {
            NoTrustedText.IsVisible = _trustRows.Count == 0;
        }

        private async void RemoveTrust_Click(object? sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            if (btn.Tag is not string hash) return;
            if (_trustStore == null) return;

            TrustEntryRow? row = null;
            foreach (var r in _trustRows)
                if (r.Hash == hash) { row = r; break; }
            if (row == null) return;

            bool confirmed = await ConfirmDialog.ShowAsync(
                this,
                L.T("Remove Trusted Hash"),
                L.T("Remove \"{0}\" from the trusted list?\n\n" +
                "The next scan will evaluate this file normally again.", row.FileName),
                confirmLabel: L.T("Remove"),
                cancelLabel: L.T("Keep"),
                kind: ConfirmDialog.Kind.Warning);

            if (!confirmed) return;

            _trustRows.Remove(row);
            RefreshTrustVisibility();
            await _trustStore.UntrustAsync(hash);
        }

        private async void ChangeOutputLocation_Click(object? sender, RoutedEventArgs e)
        {
            var folder = await Dialogs.PickFolderAsync(L.T("Select output folder for packages"), OutputLocation);
            if (!string.IsNullOrWhiteSpace(folder)) OutputLocationText.Text = OutputLocation = folder;
        }

        private async void SaveButton_Click(object? sender, RoutedEventArgs e)
        {
            if (!int.TryParse(MinDetectionsBox.Text?.Trim(), out int minDet) || minDet < 1 || minDet > 72)
            {
                await AlertDialog.ShowAsync(this, L.T("Invalid Value"),
                    L.T("Min detections to flag must be a number between 1 and 72."),
                    kind: AlertDialog.Kind.Warning);
                MinDetectionsBox.Focus();
                return;
            }

            if (!int.TryParse(MaxFilesBox.Text?.Trim(), out int maxFiles) || maxFiles < 1 || maxFiles > 50)
            {
                await AlertDialog.ShowAsync(this, L.T("Invalid Value"),
                    L.T("Max files in list must be a number between 1 and 50."),
                    kind: AlertDialog.Kind.Warning);
                MaxFilesBox.Focus();
                return;
            }

            string outputName = OutputFileNameBox.Text?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(outputName)) outputName = "Package";

            DefaultFileName = outputName;
            MinDetections = minDet;
            MaxFiles = maxFiles;
            ScanOnAdd = ScanOnAddBox.IsChecked == true;

            Close(true);
        }

        private void CancelButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }

        private async void OpenInNotepad_Click(object? sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "notepad.exe",
                    Arguments = $"\"{_settingsFilePath}\"",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                await AlertDialog.ShowAsync(this, L.T("Cannot Open File"),
                    L.T("Could not open Notepad.\n\nFile is at:\n{0}", _settingsFilePath),
                    detail: ex.Message, kind: AlertDialog.Kind.Error);
            }
        }
    }

    internal sealed class TrustEntryRow
    {
        public string Hash { get; }
        public string FileName { get; }
        public string ShortHash { get; }
        public string TrustedAtFormatted { get; }

        public TrustEntryRow(TrustEntry entry)
        {
            Hash = entry.Hash;
            FileName = entry.FileName;
            ShortHash = entry.Hash.Length >= 8 ? entry.Hash[..8] + "…" : entry.Hash;
            TrustedAtFormatted = entry.TrustedAt.ToLocalTime().ToString("dd MM yyyy HH:mm");
        }
    }
}