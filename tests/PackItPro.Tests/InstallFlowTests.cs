using Avalonia.Controls;
using Avalonia.Threading;
using StubInstaller;
using StubInstaller.Localization;
using StubInstaller.ViewModels;
using StubInstaller.Views;

namespace PackItPro.Tests;

/// <summary>Clicks through the real installer window with harmless scripts as the packed apps.</summary>
public class InstallFlowTests
{
    private static (MainInstallViewModel Vm, MainInstallWindow Window) Open(string dir, params string[] scripts)
    {
        for (int i = 0; i < scripts.Length; i++) TestHome.File(dir, $"app{i}.bat", scripts[i]);
        var vm = new MainInstallViewModel(new PackageManifest
        {
            PackageName = "Test",
            RequiresAdmin = true,
            Shortcuts = [new ManifestShortcut { Name = "x", TargetPath = @"C:\no such folder\x.exe" }], // only looked at, never created
            Files = [.. scripts.Select((_, i) => new ManifestFile { Name = $"app{i}.bat", InstallType = "file", InstallOrder = i, TimeoutMinutes = 1, ScanResult = i == 0 ? "clean" : null })],
        }, dir, Dispatcher.UIThread);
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
    public Task Cancel_waits_for_the_running_app_and_a_retry_does_not_hide_the_skipped_ones() => Ui.Run(Ui.Stub, async () =>
    {
        var dir = TestHome.NewDir();
        var go = Path.Combine(dir, "go");
        // The first script waits until the test has pressed Cancel, then fails.
        var (vm, window) = Open(dir, $":wait\r\n@if not exist \"{go}\" (ping -n 1 127.0.0.1 >nul & goto wait)\r\n@exit /b 5", "@exit /b 0");
        var log = StubInstaller.Infrastrucure.StubLogger.LogPath = Path.Combine(dir, "install.log");
        Start(vm);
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
