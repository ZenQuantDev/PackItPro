// PackItPro/ViewModels/CommandHandlers/WingetHandler.cs
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.Shared;
using PackItPro.Views;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PackItPro.ViewModels.CommandHandlers
{
    /// <summary>Adds installers from winget, and looks for newer versions of those that came from there.</summary>
    public class WingetHandler : CommandHandlerBase
    {
        private readonly WingetClient _winget;
        private readonly FileListViewModel _files;
        private readonly StatusViewModel _status;
        private readonly ErrorViewModel _error;
        private readonly ILogService _log;
        private readonly CancellationTokenSource _closing = new();

        public ICommand AddFromWingetCommand { get; }
        public ICommand CheckInstallersCommand { get; }

        public WingetHandler(WingetClient winget, FileListViewModel files, StatusViewModel status, ErrorViewModel error, ILogService log)
        {
            (_winget, _files, _status, _error, _log) = (winget, files, status, error, log);
            AddFromWingetCommand = new AsyncRelayCommand(_ => new WingetWindow(new WingetViewModel(_winget, _files)).ShowModalAsync<object>(null), _ => !_status.IsBusy);
            CheckInstallersCommand = new AsyncRelayCommand(_ => CheckInstallersAsync(), _ => _files.HasFiles && !_status.IsBusy);
        }

        /// <summary>In the Downloads folder, where people see it and can delete it; portable: with the other data.</summary>
        internal static string DownloadFolder => AppPaths.KeepsToDataDir
            ? Path.Combine(AppPaths.DataDir, "Downloads")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "PackItPro");

        internal async Task CheckInstallersAsync()
        {
            var known = _files.Items.Where(f => f.Source != null).ToList();
            int unknown = _files.Count - known.Count;
            string unknownText = unknown == 0 ? "" : "\n\n" + L.T("Not checked, because they did not come from winget: {0}", unknown);
            string before = _status.Message;
            try
            {
                List<(FileItemViewModel Item, WingetApp App)> newer = [];
                foreach (var item in known)
                {
                    _status.Message = L.T("Looking for a newer {0}...", item.FileName);
                    var app = (await _winget.SearchAsync(item.Source!.WingetId, exactId: true, _closing.Token)).FirstOrDefault();
                    // winget gives the newest one, so a different version that cannot be compared, such as "27.0-beta", counts as newer.
                    if (app != null && app.Version != item.Source.Version && VersionText.Compare(app.Version, item.Source.Version) is null or > 0) newer.Add((item, app));
                }
                if (newer.Count == 0)
                {
                    await AlertDialog.ShowAsync(Dialogs.Owner, L.T("Check Installers for Updates"),
                        (known.Count == 0 ? L.T("No installer in the list came from winget.") : L.T("The installers from winget are the newest ones.")) + (known.Count == 0 ? "" : unknownText),
                        kind: AlertDialog.Kind.Info);
                    return;
                }
                bool download = await ConfirmDialog.ShowAsync(Dialogs.Owner, L.T("Check Installers for Updates"),
                    string.Join("\n", newer.Select(n => $"{n.App.Name}: {n.Item.Source!.Version} → {n.App.Version}")) + unknownText,
                    confirmLabel: L.T("Download"), cancelLabel: L.T("Cancel"), kind: ConfirmDialog.Kind.Info);
                if (!download) return;

                List<string> failed = [];
                foreach (var (item, app) in newer)
                {
                    _status.Message = L.T("Downloading {0}...", app.Name);
                    try { await ReplaceAsync(item, app); }
                    catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
                    {
                        _log.Warning($"{app.Id} was not replaced: {ex.Message}");
                        failed.Add($"{app.Name}: {ex.Message}");
                    }
                }
                if (failed.Count > 0) _error.ShowError(L.T("Some installers stay as they were:\n\n{0}", string.Join("\n", failed)));
                else await AlertDialog.ShowAsync(Dialogs.Owner, L.T("Check Installers for Updates"), L.T("New installers in the list: {0}", newer.Count), kind: AlertDialog.Kind.Success);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or Win32Exception)
            {
                _log.Warning($"Checking the installers failed: {ex.Message}");
                _error.ShowError(ex.Message);
            }
            finally { if (!_status.IsBusy) _status.Message = before; }
        }

        private async Task ReplaceAsync(FileItemViewModel item, WingetApp app)
        {
            var download = await _winget.DownloadAsync(app.Id, DownloadFolder, _closing.Token);
            if (!_files.Items.Contains(item)) return; // removed meanwhile
            if (!_files.Replace(item, download.File, new AppSource(download.Id, download.Version, download.ProductCode)))
                throw new InvalidOperationException(L.T("Another file with this name is in the list: {0}", Path.GetFileName(download.File)));
        }

        public override void Dispose() => _closing.Cancel();
    }
}
