using StubInstaller;
using StubInstaller.Core;

namespace PackItPro.Tests;

public class StubTests
{
    [Theory]
    [InlineData(0, "inno", true)]
    [InlineData(3010, "msi", true)]
    [InlineData(8, "vcredist", true)]
    [InlineData(8, "inno", false)] // Inno: needs a restart first, nothing was installed
    [InlineData(8, "msi", false)]
    [InlineData(8, "exe", false)]
    [InlineData(1638, "burn", true)] // the same or a newer version is there
    [InlineData(1638, "msi", false)]
    [InlineData(1602, "msi", false)]
    [InlineData(1, "exe", false)]
    public void Exit_codes(int code, string type, bool success) =>
        Assert.Equal(success, ExitCodeClassifier.IsSuccess(ExitCodeClassifier.Classify(code, type)));

    [Theory]
    [InlineData(".exe", @"C:\t\it's.x")]
    [InlineData(".bat", @"C:\t\it's.x")]
    [InlineData(".ps1", "powershell.exe")]
    [InlineData(".vbs", "cscript.exe")]
    [InlineData(".reg", "reg.exe")]
    [InlineData(".msix", "powershell.exe")]
    public void Scripts_and_store_packages_get_the_program_that_runs_them(string ext, string program)
    {
        var (actual, args) = InstallerRunner.ResolveCommand(@"C:\t\it's.x", ext, ["/a"]);
        Assert.Equal(program, actual);
        if (ext == ".msix") Assert.Contains("'C:\\t\\it''s.x'", string.Join(" ", args));
    }

    [Fact]
    public async Task Scripts_really_run_and_return_their_exit_code()
    {
        var dir = TestHome.NewDir();
        async Task<int> Run(string name, string content, params string[] args) =>
            await InstallerRunner.RunSingleInstallerAsync(new ManifestFile { Name = name, InstallType = "file", TimeoutMinutes = 1 },
                TestHome.File(dir, name, content), args, dir, _ => { }, _ => { });

        var codes = await Task.WhenAll(
            Run("a b.bat", "@exit /b %1", "7"),
            Run("a b.ps1", "exit [int]$args[0]", "9"),
            Run("a b.vbs", "WScript.Quit CInt(WScript.Arguments(0))", "11"));
        Assert.Equal([7, 9, 11], codes);

        var missing = new ManifestFile { Name = "gone.exe" };
        Assert.Equal(-1, await InstallerRunner.RunSingleInstallerAsync(missing, Path.Combine(dir, "gone.exe"), [], dir, _ => { }, _ => { }));
    }

    [Fact]
    public void Too_little_disk_space_stops_the_package_before_it_unpacks()
    {
        PrerequisiteChecker.CheckDiskSpace(@"C:\", 1L << 30, _ => { }, freeBytes: 3L << 30); // needs 2 GB + 512 MB
        var ex = Assert.Throws<IOException>(() => PrerequisiteChecker.CheckDiskSpace(@"C:\", 1L << 30, _ => { }, freeBytes: 2L << 30));
        Assert.Contains("512 MB", ex.Message);
    }

    [Fact]
    public void Paths_outside_the_package_folder_are_refused()
    {
        var dir = TestHome.NewDir();
        Assert.True(InstallerRunner.TryResolveSafePath(dir, "a.exe", out _, out _));
        Assert.False(InstallerRunner.TryResolveSafePath(dir, @"..\a.exe", out _, out _));
        Assert.False(InstallerRunner.TryResolveSafePath(dir, @"C:\Windows\notepad.exe", out _, out _));
    }

    [Fact]
    public void No_shortcut_for_a_program_that_is_not_there()
    {
        List<string> log = [];
        StubShortcutCreator.CreateAll([new ManifestShortcut { Name = "x", TargetPath = @"C:\no such folder\x.exe" }], log.Add);
        Assert.Contains("Skipped 'x'", Assert.Single(log));
    }
}
