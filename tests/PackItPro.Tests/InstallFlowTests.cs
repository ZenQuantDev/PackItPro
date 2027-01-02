using Avalonia.Controls;
using Avalonia.Threading;
using StubInstaller;
using StubInstaller.Core;
using StubInstaller.Localization;
using StubInstaller.ViewModels;
using StubInstaller.Views;

namespace PackItPro.Tests;

/// <summary>Clicks through the real installer window with harmless scripts as the packed apps.</summary>
public class InstallFlowTests
{
    private static (MainInstallViewModel Vm, MainInstallWindow Window) Open(string dir, params string[] scripts) => Open(dir, null, null, scripts: scripts);

    private static (MainInstallViewModel Vm, MainInstallWindow Window) Open(string dir, Action<List<ManifestFile>>? change,
        Func<DetectInfo?, (InstallState State, string? Version)>? check, Func<string, CancellationToken, bool>? isMalware = null, Action<string>? startUpdate = null, params string[] scripts) =>
        OpenOn(null, dir, change, check, isMalware, startUpdate, scripts);

    private static (MainInstallViewModel Vm, MainInstallWindow Window) OpenOn(ThisPc? pc, string dir, Action<List<ManifestFile>>? change,
        Func<DetectInfo?, (InstallState State, string? Version)>? check, Func<string, CancellationToken, bool>? isMalware, Action<string>? startUpdate, params string[] scripts)
    {
        for (int i = 0; i < scripts.Length; i++) TestHome.File(dir, $"app{i}.bat", scripts[i]);
        var manifest = new PackageManifest
        {
            PackageName = "Test",
            Title = "Alex's apps",
            WelcomeText = "Made for you",
            RequiresAdmin = true,
            AutoUpdateScript = startUpdate == null ? null : "update_all.bat",
            Shortcuts = [new ManifestShortcut { Name = "x", TargetPath = @"C:\no such folder\x.exe" }], // only looked at, never created
            Files = [.. scripts.Select((_, i) => new ManifestFile { Name = $"app{i}.bat", InstallType = "file", InstallOrder = i, TimeoutMinutes = 1, ScanResult = i == 0 ? "clean" : null })],
        };
        change?.Invoke(manifest.Files);
        var vm = new MainInstallViewModel(manifest, dir, Dispatcher.UIThread, check, isMalware, startUpdate, pc);
        Assert.Equal("Alex's apps", vm.PackageName);
        var window = new MainInstallWindow(vm);
        window.Show();
        return (vm, window);
    }

    private static void Start(MainInstallViewModel vm)
    {
        Assert.False(vm.AcceptDisclaimerCommand.CanExecute(null)); // not before the terms are accepted
        vm.DisclaimerAccepted = true;
        vm.AcceptDisclaimerCommand.Execute(null);
        vm.InstallCommand.Execute(null);
    }

    private static void Look(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Empty(ViewTests.Unnamed(window));
        Assert.Empty(ViewTests.English(window, t => L.T(t)));
    }

    [Theory]
    [InlineData(null, null, true, 19045, null)]
    [InlineData("x64", null, false, 19045, null)]
    [InlineData("x64", null, true, 26100, "Only for x64 PCs")]
    [InlineData("arm64", null, true, 26100, null)]
    [InlineData("arm64", true, false, 19045, "Only for ARM64 PCs")]
    [InlineData(null, true, false, 21999, "Needs Windows 11")]
    [InlineData(null, true, false, 22000, null)]
    public void An_app_can_be_limited_to_some_PCs(string? onlyFor, bool? needsWindows11, bool arm64, int build, string? expected) =>
        Assert.Equal(expected, new ThisPc(arm64, build).WhyNot(new ManifestFile { OnlyFor = onlyFor, NeedsWindows11 = needsWindows11 }));

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public Task An_app_for_other_PCs_is_shown_but_never_runs(string language) => Ui.Run(Ui.Stub, async () =>
    {
        L.Use(language);
        var dir = TestHome.NewDir();
        var log = Path.Combine(dir, "ran.txt");
        string Script(string name) => $"@echo {name}>>\"{log}\"";
        static void Limit(List<ManifestFile> files) => (files[0].OnlyFor, files[0].MustWork, files[1].NeedsWindows11) = ("arm64", true, true);
        var (vm, window) = OpenOn(new(false, 19045), dir, Limit, null, null, null, Script("a"), Script("b"), Script("c"));
        vm.DisclaimerAccepted = true;
        vm.AcceptDisclaimerCommand.Execute(null);
        Look(window);
        Assert.Equal([false, false, true], vm.Items.Select(i => i.IsSelected));
        vm.DeselectAllCommand.Execute(null);
        vm.SelectAllCommand.Execute(null);
        Assert.Equal([false, false, true], vm.Items.Select(i => i.IsSelected));
        vm.InstallCommand.Execute(null);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the installation did not end");
        Assert.True(vm.InstallSucceeded);
        Assert.Equal(["c"], File.ReadAllLines(log));
        window.Close();
        L.Use("en");
    });

    [Fact]
    public Task Groups_change_what_is_shown_but_not_the_order_of_installation() => Ui.Run(Ui.Stub, async () =>
    {
        var dir = TestHome.NewDir();
        var log = Path.Combine(dir, "ran.txt");
        string Script(string name) => $"@echo {name}>>\"{log}\"";
        static void Group(List<ManifestFile> files) => (files[0].Group, files[2].Group, files[3].Group, files[3].NeedsWindows11, files[4].Group) = ("Games", "Photos", "games ", true, "Games");
        var (vm, window) = OpenOn(new(false, 19045), dir, Group, null, null, null, Script("a"), Script("b"), Script("c"), Script("d"), Script("e"));
        vm.DisclaimerAccepted = true;
        vm.AcceptDisclaimerCommand.Execute(null);
        Look(window);
        Assert.Equal([null, "Games", "Photos"], vm.Groups.Select(g => g.Name));
        Assert.Equal(["app1", "app0", "app3", "app4", "app2"], vm.Groups.SelectMany(g => g.Items).Select(i => i.DisplayName));

        var games = vm.Groups[1];
        Assert.True(games.IsSelected); // all that can run here
        games.Items[0].IsSelected = false;
        Assert.Null(games.IsSelected);
        games.IsSelected = false;
        Assert.Equal(2, vm.SelectedCount);
        games.IsSelected = true;
        Assert.Equal([true, false, true], games.Items.Select(i => i.IsSelected));

        vm.InstallCommand.Execute(null);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the installation did not end");
        Assert.Equal(["a", "b", "c", "e"], File.ReadAllLines(log));
        window.Close();
    });

    [Fact]
    public Task The_picture_of_the_packager_is_shown() => Ui.Run(Ui.Stub, () =>
    {
        PackageManifest With(byte[]? picture) => new() { Picture = picture, Files = [new() { Name = "a.bat" }] };
        var vm = new MainInstallViewModel(With(PictureTests.Draw(40, 20, SkiaSharp.SKEncodedImageFormat.Png)), TestHome.NewDir(), Dispatcher.UIThread);
        Assert.Equal((true, true), (vm.Picture != null, vm.HasWelcome));
        var window = new MainInstallWindow(vm);
        window.Show();
        Look(window);
        window.Close();
        vm = new MainInstallViewModel(With(null), TestHome.NewDir(), Dispatcher.UIThread);
        Assert.Equal((null, false), (vm.Picture, vm.HasWelcome));
        return Task.CompletedTask;
    });

    [Fact]
    public async Task A_silent_run_leaves_out_apps_for_other_PCs_and_does_not_fail()
    {
        var dir = TestHome.NewDir();
        var manifest = new PackageManifest { Files = [new() { Name = "a.bat", InstallType = "file", OnlyFor = "arm64", MustWork = true }] };
        Assert.Equal(0, await InstallRun.QuietAsync(manifest, dir, _ => (InstallState.NotFound, null), new(false, 26100)));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public async Task A_failed_app_can_be_retried(string language)
    {
        var problems = await Ui.Run(Ui.Stub, async () =>
        {
            L.Use(language);
            var dir = TestHome.NewDir();
            var log = Path.Combine(dir, "ran.txt");
            string Script(string name, string exit) => $"@echo {name}>>\"{log}\"\r\n@exit /b {exit}";
            var (vm, window) = Open(dir, Script("a", "0"), Script("b", "5"), Script("c", "0"));
            Look(window);
            vm.DisclaimerAccepted = true;
            vm.AcceptDisclaimerCommand.Execute(null);
            Look(window);
            vm.DeselectAllCommand.Execute(null);
            Assert.False(vm.InstallCommand.CanExecute(null)); // nothing chosen
            vm.SelectAllCommand.Execute(null);
            vm.InstallCommand.Execute(null);
            Look(window);
            await Ui.WaitFor(() => vm.IsCompletePhase, "the installation did not end");
            Look(window);
            Assert.False(vm.InstallSucceeded);
            Assert.Equal([InstallItemStatus.Done, InstallItemStatus.Failed, InstallItemStatus.Done], vm.Items.Select(i => i.Status));

            TestHome.File(dir, "app1.bat", Script("b2", "0"));
            vm.RetryFailedCommand.Execute(null);
            await Ui.WaitFor(() => vm.IsCompletePhase, "the retry did not end");
            Assert.True(vm.InstallSucceeded);
            Assert.False(vm.RetryFailedCommand.CanExecute(null));
            Assert.Equal(["a", "b", "c", "b2"], File.ReadAllLines(log)); // only the failed one again
            window.Close();
            L.Use("en");
        });
        Assert.Empty(problems);
    }

    [Fact]
    public Task A_must_work_app_stops_the_rest_until_a_retry_works() => Ui.Run(Ui.Stub, async () =>
    {
        var dir = TestHome.NewDir();
        var (vm, window) = Open(dir, f => { f[1].MustWork = true; f[3].Optional = true; }, null, null, null, "@exit /b 0", "@exit /b 5", "@exit /b 0", "@exit /b 0");
        Assert.Equal([true, true, true, false], vm.Items.Select(i => i.IsSelected)); // the optional one
        Start(vm);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the installation did not end");
        Assert.Equal([InstallItemStatus.Done, InstallItemStatus.Failed, InstallItemStatus.Skipped, InstallItemStatus.Waiting], vm.Items.Select(i => i.Status));
        Assert.StartsWith("app1 did not install", vm.StatusMessage);

        vm.RetryFailedCommand.Execute(null); // fails again
        await Ui.WaitFor(() => vm.IsCompletePhase, "the retry did not end");
        Assert.Equal(InstallItemStatus.Skipped, vm.Items[2].Status);

        TestHome.File(dir, "app1.bat");
        vm.RetryFailedCommand.Execute(null);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the retry did not end");
        Assert.Equal([InstallItemStatus.Done, InstallItemStatus.Done, InstallItemStatus.Done, InstallItemStatus.Waiting], vm.Items.Select(i => i.Status));
        Assert.True(vm.InstallSucceeded);
        window.Close();
    });

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public async Task Apps_that_are_there_start_unticked(string language) => Assert.Empty(await Ui.Run(Ui.Stub, () =>
    {
        L.Use(language);
        var (vm, window) = Open(TestHome.NewDir(), f => { for (int i = 0; i < 4; i++) f[i].Detect = new() { ProductCode = $"{i}", Version = "26.06" }; },
            d => d?.ProductCode switch { "0" => (InstallState.SameOrNewer, "26.06"), "1" => (InstallState.Older, "25.01"), "2" => (InstallState.VersionUnknown, null), _ => (InstallState.NotFound, null) },
            null, null, "", "", "", "");
        Look(window);
        vm.DisclaimerAccepted = true;
        vm.AcceptDisclaimerCommand.Execute(null);
        Look(window);
        Assert.Equal([false, true, true, true], vm.Items.Select(i => i.IsSelected));
        if (language == "en") Assert.Equal(["Installed: 26.06", "Update: 25.01 → 26.06", "Installed", null], vm.Items.Select(i => i.InstalledText));
        window.Close();

        (vm, window) = Open(TestHome.NewDir(), null, _ => (InstallState.SameOrNewer, "1"), null, null, "");
        vm.DisclaimerAccepted = true;
        vm.AcceptDisclaimerCommand.Execute(null);
        Look(window);
        Assert.Equal(L.T("All apps are installed already. Tick one to install it again."), vm.StatusMessage);
        Assert.False(vm.InstallCommand.CanExecute(null));
        vm.Items[0].IsSelected = true;
        Assert.True(vm.InstallCommand.CanExecute(null));
        window.Close();
        L.Use("en");
        return Task.CompletedTask;
    }));

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public async Task The_update_is_offered_once_all_apps_are_installed(string language) => Assert.Empty(await Ui.Run(Ui.Stub, async () =>
    {
        L.Use(language);
        var dir = TestHome.NewDir();
        List<string> started = [];
        var (vm, window) = Open(dir, null, null, null, started.Add, "@exit /b 5");
        Start(vm);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the installation did not end");
        Assert.False(vm.OffersUpdates || vm.UpdateAppsCommand.CanExecute(null)); // the failed app first

        TestHome.File(dir, "app0.bat");
        vm.RetryFailedCommand.Execute(null);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the retry did not end");
        Assert.True(vm.OffersUpdates);
        Look(window);
        Assert.Empty(started); // nothing happens by itself
        vm.UpdateAppsCommand.Execute(null);
        Assert.Equal([dir], started);
        Assert.False(vm.UpdateAppsCommand.CanExecute(null));
        Look(window);
        window.Close();

        (vm, window) = Open(TestHome.NewDir(), "@exit /b 0"); // a package without the option
        Start(vm);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the installation did not end");
        Assert.False(vm.OffersUpdates);
        window.Close();
        L.Use("en");
    }));

    /// <summary>Runs the script on a PC without winget. With winget it would update real apps.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public Task The_update_script_says_when_winget_is_missing(string language) => Ui.Run(Ui.Stub, async () =>
    {
        L.Use(language);
        string script = TestHome.File(TestHome.NewDir(), "update_all.bat", WingetUpdate.Script()), missing = L.T("winget is not on this PC. Install \"App Installer\" from the Microsoft Store.");
        L.Use("en");
        using var cmd = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c \"{script}\"")
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true, StandardOutputEncoding = System.Text.Encoding.UTF8,
            Environment = { ["LOCALAPPDATA"] = TestHome.NewDir() },
        })!;
        cmd.StandardInput.Close();
        Assert.Contains(missing, await cmd.StandardOutput.ReadToEndAsync());
        await cmd.WaitForExitAsync();
        Assert.Equal(1, cmd.ExitCode);
    });

    [Fact]
    public Task Nothing_runs_when_the_antivirus_flags_one_file() => Ui.Run(Ui.Stub, async () =>
    {
        var dir = TestHome.NewDir();
        bool flag = true;
        string ran = Path.Combine(dir, "ran.txt"), mark = $"@echo x>>\"{ran}\"";
        var (vm, window) = Open(dir, null, null, (path, _) => flag && path.EndsWith("app1.bat"), null, mark, mark, mark);
        Start(vm);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the check did not end");
        Assert.Equal([InstallItemStatus.Skipped, InstallItemStatus.Failed, InstallItemStatus.Skipped], vm.Items.Select(i => i.Status));
        Assert.StartsWith("Your antivirus flagged app1", vm.StatusMessage);
        Assert.False(vm.InstallSucceeded);
        Assert.False(File.Exists(ran));

        flag = false;
        vm.RetryFailedCommand.Execute(null);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the retry did not end");
        Assert.True(vm.InstallSucceeded);
        Assert.Equal(3, File.ReadAllLines(ran).Length);
        window.Close();
    });

    [Fact]
    public Task Cancel_waits_for_the_running_app_and_a_retry_does_not_hide_the_skipped_ones() => Ui.Run(Ui.Stub, async () =>
    {
        var dir = TestHome.NewDir();
        var go = Path.Combine(dir, "go");
        // The first script waits until the test has pressed Cancel, then fails.
        var (vm, window) = Open(dir, $":wait\r\n@if not exist \"{go}\" (ping -n 1 127.0.0.1 >nul & goto wait)\r\n@exit /b 5", "@exit /b 0");
        var log = StubInstaller.Infrastrucure.StubLogger.LogPath = Path.Combine(dir, "install.log");
        Start(vm);
        await Ui.WaitFor(() => vm.Items[0].Status == InstallItemStatus.Installing, "the first app did not start"); // the antivirus check comes first
        window.Close(); // the X button: must not close while an app installs
        Assert.True(window.IsVisible);
        Assert.True(vm.IsInstallingPhase);
        File.WriteAllText(go, "");
        await Ui.WaitFor(() => vm.IsCompletePhase, "the cancelled installation did not end");
        Assert.Equal([InstallItemStatus.Failed, InstallItemStatus.Skipped], vm.Items.Select(i => i.Status));
        Assert.False(vm.InstallSucceeded);
        Assert.Contains("cancelled", vm.StatusMessage);
        Assert.Contains("Skipped 'x'", File.ReadAllText(log)); // the shortcuts of the installed apps are not forgotten
        StubInstaller.Infrastrucure.StubLogger.LogPath = null;

        TestHome.File(dir, "app0.bat");
        vm.RetryFailedCommand.Execute(null);
        await Ui.WaitFor(() => vm.IsCompletePhase, "the retry did not end");
        Assert.Equal([InstallItemStatus.Done, InstallItemStatus.Skipped], vm.Items.Select(i => i.Status));
        Assert.False(vm.InstallSucceeded);
        Assert.Contains("1 skipped", vm.StatusMessage);
        window.Close();
        Assert.False(window.IsVisible);
    });
}
