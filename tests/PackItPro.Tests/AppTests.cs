using Avalonia.Controls;
using Avalonia.VisualTree;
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

        System.Collections.Concurrent.ConcurrentQueue<string?> changed = []; // the names of the apps arrive from other threads here
        list.PropertyChanged += (_, e) => changed.Enqueue(e.PropertyName);
        list.Items[0].Status = FileStatusEnum.Clean;
        Assert.Equal(1, list.CleanCount);
        Assert.Contains(nameof(list.CleanCount), changed);

        // PackItPro may still be reading the name of the app from it
        Assert.True(SpinWait.SpinUntil(() => { try { File.Delete(list.Items[1].FilePath); return true; } catch (IOException) { return false; } }, 10_000));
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
    public async Task Removing_the_trust_works_for_a_changed_or_deleted_file()
    {
        var dir = TestHome.NewDir();
        var store = new TrustStore(Path.Combine(dir, "trust.json"));
        using var handler = new PackItPro.ViewModels.CommandHandlers.MarkTrustCommandHandler(store, LogService.Instance);
        foreach (bool deleted in new[] { false, true })
        {
            var item = new FileItemViewModel { FileName = "a.bat", FilePath = TestHome.File(dir, "a.bat", $"flagged {deleted}") };
            // A command ignores a start while it still runs, and its notification can be slow.
            await Ui.WaitFor(() => handler.MarkAsTrustedCommand.CanExecute(item), "still marking");
            handler.MarkAsTrustedCommand.Execute(item);
            await Ui.WaitFor(() => item.IsTrustedFalsePositive, "not marked");
            if (deleted) File.Delete(item.FilePath); else File.WriteAllText(item.FilePath, "other");
            await Ui.WaitFor(() => handler.RemoveTrustCommand.CanExecute(item), "still removing");
            handler.RemoveTrustCommand.Execute(item);
            await Ui.WaitFor(() => !item.IsTrustedFalsePositive, "still trusted");
            Assert.Empty(store.GetAll());
        }
    }

    [Fact]
    public Task Saving_the_settings_keeps_the_name_of_the_package() => Ui.Run(Ui.App, async () =>
    {
        var window = new MainWindow();
        Dialogs.MainWindow = window;
        window.Show();
        var vm = (MainViewModel)window.DataContext!;
        await Ui.WaitFor(() => vm.IsInitialized, "PackItPro did not finish starting");
        async Task Save(string defaultName, string? folder = null)
        {
            vm.PackItProSettingsCommand.Execute(null);
            await Ui.WaitFor(() => window.OwnedWindows.Count == 1, "no settings window");
            var settings = window.OwnedWindows[0];
            settings.FindControl<Avalonia.Controls.TextBox>("OutputFileNameBox")!.Text = defaultName;
            if (folder != null)
            {
                Services.DevControl.DevPicker.Enqueue([folder]);
                settings.GetVisualDescendants().OfType<Avalonia.Controls.Button>().Single(b => Equals(b.Content, "Change…"))
                    .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                await Ui.WaitFor(() => settings.FindControl<Avalonia.Controls.SelectableTextBlock>("OutputLocationText")!.Text == folder, "folder not shown");
            }
            settings.GetVisualDescendants().OfType<Avalonia.Controls.Button>().First(b => b.IsDefault)
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            await Ui.WaitFor(() => window.OwnedWindows.Count == 0 && vm.PackItProSettingsCommand.CanExecute(null), "not saved");
        }

        string usual = vm.Settings.SettingsModel.DefaultFileName;
        vm.Settings.OutputFileName = "For Anna";
        await Save("Other");
        Assert.Equal(("For Anna", "Other"), (vm.Settings.OutputFileName, vm.Settings.SettingsModel.DefaultFileName));
        vm.Settings.OutputFileName = "Other"; // nobody chose a name: it follows
        string before = vm.Settings.OutputLocation, folder = TestHome.NewDir();
        await Save(usual, folder);
        Assert.Equal(usual, vm.Settings.OutputFileName);
        await Ui.WaitFor(() => vm.Settings.OutputLocation == folder, "folder not used");
        vm.Settings.OutputLocation = before;

        vm.Status.SetStatusPacking(); // an update would close PackItPro in the middle
        Assert.False(vm.CheckUpdatesCommand.CanExecute(null));
        vm.Status.SetStatusReady();
        Assert.True(vm.CheckUpdatesCommand.CanExecute(null));
        window.Close();
        Dialogs.MainWindow = null;
    });

    /// <summary>In the settings window, while the file is in the list or waits for Undo.</summary>
    [Fact]
    public Task Trust_removed_in_the_settings_also_ends_in_the_list() => ProjectTests.InWindow(async (window, vm) =>
    {
        var dir = TestHome.NewDir();
        string content = Guid.NewGuid().ToString();
        vm.FileList.AddFilesWithValidation([TestHome.File(dir, "a.bat", content), TestHome.File(dir, "b.bat", content)]);
        var items = vm.FileList.Items.ToList();
        foreach (var item in items)
        {
            vm.MarkAsTrustedCommand.Execute(item);
            await Ui.WaitFor(() => item.Status == FileStatusEnum.Trusted, "not marked");
            await Task.Delay(50); // the command is free again
        }
        items[1].RemoveCommand!.Execute(null);

        vm.PackItProSettingsCommand.Execute(null);
        await Ui.WaitFor(() => window.OwnedWindows.Count == 1, "no settings window");
        var settings = window.OwnedWindows[0];
        settings.UpdateLayout();
        string hash = items[0].ScannedHash!;
        settings.GetVisualDescendants().OfType<Avalonia.Controls.Button>().First(b => hash.Equals(b.Tag))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        await Ui.WaitFor(() => settings.OwnedWindows.Count == 1, "no question");
        ((PackItPro.Views.ConfirmDialog)settings.OwnedWindows[0]).Close(true);
        await Task.Delay(300);
        settings.Close(false);
        vm.FileList.UndoRemoveCommand.Execute(null);
        Assert.Equal([(FileStatusEnum.Pending, false), (FileStatusEnum.Pending, false)], vm.FileList.Items.Select(i => (i.Status, i.IsTrustedFalsePositive)));
    });

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(5, 5)]
    [InlineData(1000, 72)]
    public async Task A_strange_detection_limit_does_not_flag_every_file(int saved, int expected)
    {
        var settings = new SettingsViewModel(TestHome.File(TestHome.NewDir(), "s.json", $"{{\"MinimumDetectionsToFlag\":{saved}}}"));
        await settings.LoadSettingsAsync();
        Assert.Equal(expected, settings.MinimumDetectionsToFlag);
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
        System.Collections.Concurrent.ConcurrentQueue<string?> changed = [];
        loaded.PropertyChanged += (_, e) => changed.Enqueue(e.PropertyName);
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
