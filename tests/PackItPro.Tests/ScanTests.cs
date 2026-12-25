using Avalonia.Controls;
using Avalonia.VisualTree;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.ViewModels;
using PackItPro.ViewModels.CommandHandlers;
using PackItPro.Views;
using System.Net;

namespace PackItPro.Tests;

/// <summary>A whole scan of the list, with recorded VirusTotal answers instead of the network.</summary>
public class ScanTests
{
    private sealed class Fake(Func<int, (HttpStatusCode, int Malicious)> answer) : HttpMessageHandler
    {
        private int _next;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var (code, malicious) = await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => answer(_next++));
            string body = $$$"""{"data":{"attributes":{"last_analysis_stats":{"malicious":{{{malicious}}},"undetected":60} } } }""";
            return new HttpResponseMessage(code) { Content = new StringContent(body, null, "application/json") };
        }
    }

    private static Task Scan(int files, Func<int, (HttpStatusCode, int)> answers, Func<FileListViewModel, SettingsViewModel, TrustStore, Task> prepare,
        Func<FileListViewModel, Func<Task<ScanResultsWindow>>, Task> check, Action<VirusTotalCommandHandler, StatusViewModel>? started = null) => Ui.Run(Ui.App, async () =>
    {
        var dir = TestHome.NewDir();
        var owner = new Window();
        owner.Show();
        Dialogs.MainWindow = owner;
        try
        {
            var settings = new SettingsViewModel(Path.Combine(dir, "s.json")) { ScanWithVirusTotal = true, MinimumDetectionsToFlag = 1, AutoRemoveInfectedFiles = false };
            settings.VirusTotalApiKey = new string('a', 64);
            var list = new FileListViewModel(settings.SettingsModel, AppConstants.ExecutableExtensions.ToHashSet(StringComparer.OrdinalIgnoreCase));
            list.AddFilesWithValidation(Enumerable.Range(0, files).Select(i => TestHome.File(dir, $"{i}.bat", $"content {i}")).ToArray());
            var trust = new TrustStore(Path.Combine(dir, "trust.json"));
            var status = new StatusViewModel();
            using var client = new VirusTotalClient(Path.Combine(dir, "cache.json"), "", new Fake(answers)) { RequestDelay = default, RateLimitBackoff = default };
            using var handler = new VirusTotalCommandHandler(list, settings, status, new ErrorViewModel(), client, trust, LogService.Instance, []);
            await prepare(list, settings, trust);
            handler.ScanFilesCommand.Execute(null);
            started?.Invoke(handler, status);
            await check(list, async () =>
            {
                await Ui.WaitFor(() => owner.OwnedWindows.Count == 1, "no result window");
                return (ScanResultsWindow)owner.OwnedWindows[0];
            });
            foreach (var window in owner.OwnedWindows.ToList()) window.Close();
            await Ui.WaitFor(() => !status.IsBusy, "still scanning");
        }
        finally
        {
            CredentialStore.SaveVirusTotalKey("");
            Dialogs.MainWindow = null;
            owner.Close();
        }
    });

    private static string Number(Window window, string name) => window.FindControl<TextBlock>(name)!.Text!;

    [Fact]
    public Task Only_clean_files_are_counted_as_clean() => Scan(4,
        i => i switch { 0 => (HttpStatusCode.OK, 9), 1 => (HttpStatusCode.InternalServerError, 0), _ => (HttpStatusCode.OK, 0) },
        (list, _, trust) => trust.TrustAsync(FileHasher.ComputeFileHashString(list.Items[3].FilePath), "3.bat"),
        async (list, result) =>
        {
            var window = await result();
            Assert.Equal([FileStatusEnum.Infected, FileStatusEnum.ScanFailed, FileStatusEnum.Clean, FileStatusEnum.Trusted], list.Items.Select(i => i.Status));
            Assert.Equal(("4", "1", "1"), (Number(window, "TotalText"), Number(window, "CleanText"), Number(window, "IssueText")));
        });

    [Fact]
    public Task A_trusted_file_is_not_called_non_executable() => Scan(2, _ => (HttpStatusCode.OK, 0),
        (list, _, trust) => trust.TrustAsync(FileHasher.ComputeFileHashString(list.Items[0].FilePath), "0.bat"),
        async (_, result) =>
        {
            var window = await result();
            Assert.Equal(("1", "1 trusted (skipped)"), (Number(window, "CleanText"), window.FindControl<DialogHeader>("Header")!.Subtitle));
        });

    [Fact]
    public async Task Cancel_stops_a_scan_and_leaves_the_files_as_they_were()
    {
        int requests = 0;
        StatusViewModel? shown = null;
        await Scan(2, _ => { requests++; return (HttpStatusCode.OK, 0); }, (_, _, _) => Task.CompletedTask,
            async (list, _) =>
            {
                await Ui.WaitFor(() => !shown!.IsBusy, "still scanning");
                Assert.All(list.Items, i => Assert.Equal(FileStatusEnum.Pending, i.Status));
            },
            (handler, status) =>
            {
                shown = status;
                Assert.True(status.IsScanning && handler.CancelScanCommand.CanExecute(null));
                handler.CancelScanCommand.Execute(null);
            });
        Assert.Equal((0, "Scan cancelled."), (requests, shown!.Message));
    }

    /// <summary>VirusTotal answers 429 for a used-up day too. Each further file would only wait a minute and fail.</summary>
    [Fact]
    public async Task A_used_up_quota_stops_the_scan()
    {
        int requests = 0;
        FileListViewModel? files = null;
        await Scan(3, _ => { requests++; return (HttpStatusCode.TooManyRequests, 0); },
            (list, _, _) => { files = list; return Task.CompletedTask; },
            (list, _) => Ui.WaitFor(() => list.Items[0].Status == FileStatusEnum.ScanFailed, "no answer"));
        Assert.Equal(2, requests); // the try and its one repeat
        Assert.Equal([FileStatusEnum.ScanFailed, FileStatusEnum.Pending, FileStatusEnum.Pending], files!.Items.Select(i => i.Status));
    }

    /// <summary>A file taken out of the list must not be uploaded any more.</summary>
    [Fact]
    public async Task A_file_removed_during_the_scan_is_not_sent()
    {
        int requests = 0;
        FileListViewModel? files = null;
        await Scan(2, _ =>
            {
                if (requests++ == 0) files!.RemoveFileCommand.Execute(files.Items[1]);
                return (HttpStatusCode.OK, 0);
            },
            (list, _, _) => { files = list; list.Items[1].Status = FileStatusEnum.Clean; return Task.CompletedTask; }, // from an earlier scan
            async (_, result) => { var window = await result(); Assert.Equal(("1", "1"), (Number(window, "TotalText"), Number(window, "CleanText"))); });
        Assert.Equal(1, requests);
    }

    [Fact]
    public void A_file_without_a_result_keeps_no_old_numbers()
    {
        var row = new FileItemViewModel { Positives = 3, TotalScans = 70, Status = FileStatusEnum.Infected };
        Assert.Equal((3, 70), (row.Positives, row.TotalScans));
        row.Status = FileStatusEnum.Pending;
        Assert.Equal((0, 0), (row.Positives, row.TotalScans));
    }

    /// <summary>"Scan on add" also holds for files that arrive while a scan runs.</summary>
    [Theory]
    [InlineData(true, FileStatusEnum.Clean)]
    [InlineData(false, FileStatusEnum.Pending)]
    public async Task Files_added_during_a_scan_are_scanned_after_it(bool scanOnAdd, FileStatusEnum expected)
    {
        FileListViewModel? files = null;
        await Scan(1, i =>
            {
                if (i == 0) files!.AddFilesWithValidation([TestHome.File(TestHome.NewDir(), "late.bat", "late")]);
                return (HttpStatusCode.OK, 0);
            },
            (list, settings, _) => { files = list; settings.ScanOnAdd = scanOnAdd; return Task.CompletedTask; },
            async (list, result) =>
            {
                var first = await result();
                Assert.Equal(2, list.Count);
                first.Close();
                if (scanOnAdd) await result(); else await Task.Delay(300);
                Assert.Equal(expected, list.Items[1].Status);
            });
    }
}
