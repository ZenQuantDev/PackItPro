// PackItPro/ViewModels/WingetViewModel.cs
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.ViewModels.CommandHandlers;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PackItPro.ViewModels
{
    /// <summary>The "Add from winget" window: search, choose, download into the list.</summary>
    public class WingetViewModel : INotifyPropertyChanged
    {
        private readonly WingetClient _winget;
        private readonly FileListViewModel _files;
        private CancellationTokenSource? _running;

        public ICommand SearchCommand { get; }
        public ICommand AddCommand { get; }
        public ICommand StopCommand { get; }

        public WingetViewModel(WingetClient winget, FileListViewModel files)
        {
            (_winget, _files) = (winget, files);
            SearchCommand = new RelayCommand(_ => _ = SearchAsync(), _ => !IsBusy && Query.Trim().Length > 1);
            AddCommand = new RelayCommand(_ => _ = AddAsync(), _ => !IsBusy && Selected != null);
            StopCommand = new RelayCommand(_ => _running?.Cancel(), _ => IsBusy);
        }

        private string _query = "";
        public string Query
        {
            get => _query;
            set { _query = value ?? ""; OnPropertyChanged(); RelayCommand.RequeryAll(); }
        }

        private IReadOnlyList<WingetApp> _results = [];
        public IReadOnlyList<WingetApp> Results
        {
            get => _results;
            private set { _results = value; OnPropertyChanged(); }
        }

        private WingetApp? _selected;
        public WingetApp? Selected
        {
            get => _selected;
            set { _selected = value; OnPropertyChanged(); RelayCommand.RequeryAll(); }
        }

        private string _message = L.T("Search by name, for example 7-Zip.");
        public string Message
        {
            get => _message;
            private set { _message = value; OnPropertyChanged(); }
        }

        private bool _isBusy;
        public bool IsBusy
        {
            get => _isBusy;
            private set { _isBusy = value; OnPropertyChanged(); RelayCommand.RequeryAll(); }
        }

        internal Task SearchAsync() => RunAsync(L.T("Searching..."), async ct =>
        {
            (Selected, Results) = (null, []);
            // winget lists apps by id: names that begin with the text go first.
            Results = (await _winget.SearchAsync(Query, exactId: false, ct))
                .OrderByDescending(a => a.Name.StartsWith(Query.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            return Results.Count == 0 ? L.T("Nothing found.") : L.T("Found: {0}", Results.Count);
        });

        internal Task AddAsync() => Selected is not { } app ? Task.CompletedTask : RunAsync(L.T("Downloading {0}...", app.Name), async ct =>
        {
            var download = await _winget.DownloadAsync(app.Id, WingetHandler.DownloadFolder, ct);
            _files.AddFilesWithValidation([download.File], out var result);
            if (result.SuccessCount == 0) return string.Join("\n", result.SkipReasons);

            var row = _files.Items[^1];
            row.Source = new AppSource(download.Id, download.Version, download.ProductCode);
            // Only what differs from PackItPro's own choice, so the column stays readable.
            string? usual = ManifestGenerator.GetDefaultSilentArgs(ManifestGenerator.DetectInstallType(download.File)) is { } args ? string.Join(' ', args) : null;
            if (download.SilentArgs != usual) row.CustomArgs = download.SilentArgs ?? "";

            var lines = new List<string> { L.T("Added: {0}", Path.GetFileName(download.File)) };
            if (download.License != null) lines.Add(L.T("License: {0}. Check that you may pass this app on.", download.License));
            if (download.Dependencies.Count > 0) lines.Add(L.T("It also needs: {0}. Add them too, above it in the list.", string.Join(", ", download.Dependencies)));
            return string.Join("\n", lines);
        });

        private async Task RunAsync(string message, Func<CancellationToken, Task<string>> work)
        {
            if (IsBusy) return;
            using var running = _running = new CancellationTokenSource();
            (IsBusy, Message) = (true, message);
            try { Message = await work(running.Token); }
            catch (OperationCanceledException) { Message = L.T("Stopped."); }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or Win32Exception)
            {
                Serilog.Log.Warning(ex, "winget");
                Message = ex.Message;
            }
            finally
            {
                _running = null;
                IsBusy = false;
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
