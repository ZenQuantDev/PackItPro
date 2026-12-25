using PackItPro.Models;
using PackItPro.Services;
using PackItPro.ViewModels;

namespace PackItPro.Tests;

public class AppTests
{
    private static FileListViewModel NewList(int max = 20) =>
        new(new AppSettings { MaxFilesInList = max }, new HashSet<string>(AppConstants.ExecutableExtensions, StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void Every_file_that_is_left_out_has_a_reason()
    {
        string one = TestHome.NewDir(), two = TestHome.NewDir();
        var a = TestHome.File(one, "a.bat");
        var list = NewList(max: 2);
        list.AddFilesWithValidation(
            [a, a, TestHome.File(two, "A.BAT"), TestHome.File(one, "b.msix"), TestHome.File(one, "c.bat"), TestHome.File(one, "d.zip"), Path.Combine(one, "gone.exe")],
            out var result);

        Assert.Equal(["a.bat", "b.msix"], list.Items.Select(i => i.FileName));
        Assert.Equal((2, 5, 5), (result.SuccessCount, result.SkippedCount, result.SkipReasons.Count));
        Assert.Contains(result.SkipReasons, r => r.Contains("limit") && r.Contains("c.bat"));
    }

    [Fact]
    public void Order_numbers_and_counts_follow_the_list()
    {
        var dir = TestHome.NewDir();
        var list = NewList();
        list.AddFilesWithValidation([TestHome.File(dir, "a.bat"), TestHome.File(dir, "b.bat"), TestHome.File(dir, "c.bat")]);
        list.Items[0].RemoveCommand!.Execute(null);
        Assert.Equal([0, 1], list.Items.Select(i => i.InstallOrder));

        List<string?> changed = [];
        list.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        list.Items[0].Status = FileStatusEnum.Clean;
        Assert.Equal(1, list.CleanCount);
        Assert.Contains(nameof(list.CleanCount), changed);

        File.Delete(list.Items[1].FilePath);
        list.SortBy("Size"); // a deleted file must not break it
    }

    [Fact]
    public void Removed_files_come_back_where_they_were()
    {
        var dir = TestHome.NewDir();
        var list = NewList(max: 3);
        list.AddFilesWithValidation([TestHome.File(dir, "a.bat"), TestHome.File(dir, "b.bat"), TestHome.File(dir, "c.bat")]);
        list.Items[1].CustomArgs = "/x";
        Assert.False(list.UndoRemoveCommand.CanExecute(null));
        list.Items[1].RemoveCommand!.Execute(null);
        list.ClearAll();
        list.UndoRemoveCommand.Execute(null);
        Assert.Equal(["a.bat", "c.bat"], list.Items.Select(i => i.FileName));
        list.UndoRemoveCommand.Execute(null);
        Assert.Equal([("a.bat", ""), ("b.bat", "/x"), ("c.bat", "")], list.Items.Select(i => (i.FileName, i.CustomArgs)));
        Assert.False(list.UndoRemoveCommand.CanExecute(null));

        // Added again meanwhile: not twice, and never more than the limit.
        list.ClearAll();
        list.AddFilesWithValidation([Path.Combine(dir, "b.bat"), TestHome.File(dir, "d.bat")]);
        list.UndoRemoveCommand.Execute(null);
        Assert.Equal(["a.bat", "b.bat", "d.bat"], list.Items.Select(i => i.FileName));
    }

    [Fact]
    public void The_bug_form_gets_the_versions_and_nothing_private()
    {
        var url = Uri.UnescapeDataString(PackItPro.ViewModels.CommandHandlers.HelpHandler.BugFormUrl());
        Assert.Matches(@"^https://github\.com/ZenQuantDev/PackItPro/issues/new\?template=bug_report\.yml&version=\d+\.\d+\.\d+&os=Windows 1[01], build \d+$", url);
    }

    [Fact]
    public async Task A_file_changed_after_its_scan_is_not_clean_any_more() => await ChangedFile(FileStatusEnum.Clean);

    [Fact]
    public async Task A_trusted_file_that_changes_is_not_trusted_any_more() => await ChangedFile(FileStatusEnum.Trusted);

    private static async Task ChangedFile(FileStatusEnum before)
    {
        var dir = TestHome.NewDir();
        var list = NewList();
        list.AddFilesWithValidation([TestHome.File(dir, "same.bat"), TestHome.File(dir, "changed.bat")]);
        foreach (var item in list.Items)
            (item.Status, item.ScannedHash) = (before, PackItPro.Services.FileHasher.ComputeFileHashString(item.FilePath));
        TestHome.File(dir, "changed.bat", "@echo other");

        await list.ForgetOutdatedScansAsync();
        Assert.Equal([before, FileStatusEnum.Pending], list.Items.Select(i => i.Status));
    }

    [Fact]
    public Task Closing_while_packing_asks_first() => Ui.Run(Ui.App, async () =>
    {
        var window = new MainWindow();
        window.Show();
        var vm = (MainViewModel)window.DataContext!;
        await Ui.WaitFor(() => vm.IsInitialized, "PackItPro did not finish starting");
        async Task<PackItPro.Views.ConfirmDialog> CloseAndGetQuestion()
        {
            window.Close();
            await Ui.WaitFor(() => window.OwnedWindows.Count == 1, "no question");
            Assert.True(window.IsVisible);
            return (PackItPro.Views.ConfirmDialog)window.OwnedWindows[0];
        }

        vm.Status.SetStatusPacking();
        (await CloseAndGetQuestion()).Close(false);
        await Task.Delay(100);
        Assert.True(window.IsVisible);

        (await CloseAndGetQuestion()).Close(true);
        await Task.Delay(100);
        Assert.True(window.IsVisible); // waits until the unfinished files are deleted
        vm.Status.SetStatusReady();
        await Ui.WaitFor(() => !window.IsVisible, "the window did not close");
    });

    [Fact]
    public void A_folder_is_refused_with_its_own_reason()
    {
        NewList().AddFilesWithValidation([TestHome.NewDir()], out var result);
        Assert.Contains("Folders cannot be added", Assert.Single(result.SkipReasons));
    }

    [Theory]
    [InlineData(true, "new")]
    [InlineData(false, "old")] // a failed update starts the old version again
    public async Task The_updater_replaces_and_restarts_in_any_folder(bool downloaded, string expected)
    {
        var dir = Directory.CreateDirectory(Path.Combine(TestHome.NewDir(), "it's [1]")).FullName;
        string Script(string text) => $"@echo {text}>\"%~dp0ran.txt\"\r\n";
        var app = TestHome.File(dir, "app.bat", Script("old"));
        var temp = Path.Combine(dir, "download.bat");
        if (downloaded) File.WriteAllText(temp, Script("new"));
        var script = Path.Combine(dir, "update.ps1");
        File.WriteAllText(script, PackItPro.Services.UpdaterLauncher.BuildScript(0x7FFFFFF0, temp, app, Path.Combine(dir, "log.txt"), script),
            new System.Text.UTF8Encoding(true));

        using var ps = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe",
            $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\"") { CreateNoWindow = true })!;
        await ps.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));

        var ran = Path.Combine(dir, "ran.txt");
        for (int i = 0; i < 100 && !(File.Exists(ran) && new FileInfo(ran).Length > 0); i++) await Task.Delay(100);
        Assert.Equal(expected, File.ReadAllText(ran).Trim());
        Assert.False(File.Exists(script));
    }

    [Fact]
    public async Task Settings_survive_a_restart()
    {
        var path = Path.Combine(TestHome.NewDir(), "settings.json");
        var settings = new SettingsViewModel(path) { MaxFilesInList = 35, RequiresAdmin = true, CompressionLevel = 3 };
        settings.SaveSettings();

        var loaded = new SettingsViewModel(path);
        List<string?> changed = [];
        loaded.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        await loaded.LoadSettingsAsync();
        Assert.Equal((35, true, 3), (loaded.MaxFilesInList, loaded.RequiresAdmin, loaded.CompressionLevel));
        Assert.Contains("", changed); // the open window has to show them
        Assert.Equal("MyPackage", loaded.OutputFileName);

        settings.SettingsModel.DefaultFileName = "Office";
        settings.OutputFileName = "only this time";
        settings.SaveSettings();
        await loaded.LoadSettingsAsync();
        Assert.Equal("Office", loaded.OutputFileName);
    }

    [Fact]
    public void Checksums_are_found_by_exact_name()
    {
        const string sums = "aa11  PackItPro.exe\r\nbb22 *StubInstaller.exe\n";
        Assert.Equal("aa11", UpdateService.FindChecksum(sums, "PackItPro.exe"));
        Assert.Equal("bb22", UpdateService.FindChecksum(sums, "StubInstaller.exe"));
        Assert.Null(UpdateService.FindChecksum(sums, "Installer.exe"));
    }

    [Fact]
    public async Task A_new_error_from_a_retry_stays_visible()
    {
        var error = new ErrorViewModel();
        error.ShowErrorAsync("first", () => { error.ShowError("second"); return Task.CompletedTask; });
        error.RetryCommand.Execute(null);
        await Task.Yield();
        Assert.Equal((true, "second"), (error.IsErrorVisible, error.ErrorMessage));
    }
}
