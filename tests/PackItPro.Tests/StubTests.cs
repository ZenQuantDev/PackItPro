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

    [Theory]
    [InlineData(@"Extracting to C:\Users\Anna Karenina\AppData\Local\Temp\x", @"Extracting to %UserProfile%\AppData\Local\Temp\x")]
    [InlineData(@"""c:\users\ANNAKA~1\a.exe"" /log ""D:\Users\Иван\b.log""", @"""%UserProfile%\a.exe"" /log ""%UserProfile%\b.log""")]
    [InlineData(@"C:\Users\Public\Desktop\x and C:\Windows\Temp\x", @"C:\Users\Public\Desktop\x and C:\Windows\Temp\x")]
    public void The_log_does_not_name_the_person(string text, string expected) =>
        Assert.Equal(expected, StubInstaller.Infrastrucure.StubLogger.WithoutUserName(text));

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

    private static async Task<(int Code, string Log)> RunScript(string content)
    {
        var dir = TestHome.NewDir();
        var log = new System.Text.StringBuilder();
        int code = await InstallerRunner.RunSingleInstallerAsync(new ManifestFile { Name = "a.bat", InstallType = "file", TimeoutMinutes = 1 },
            TestHome.File(dir, "a.bat", content), [], dir, line => { lock (log) log.AppendLine(line); }, _ => { });
        lock (log) return (code, log.ToString());
    }

    [Fact]
    public async Task A_script_that_waits_for_a_key_does_not_wait_for_ever()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(7, (await RunScript("@pause\r\n@exit /b 7")).Code);
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 20);
    }

    [Fact]
    public async Task An_app_waits_for_another_installation_to_end()
    {
        var dir = TestHome.NewDir();
        // The first two starts find Windows Installer busy.
        TestHome.File(dir, "a.bat", "@if exist two exit /b 0\r\n@if exist one (echo.>two) else (echo.>one)\r\n@exit /b 1618");
        TestHome.File(dir, "busy.bat", "@echo x>>count\r\n@exit /b 1618");
        ManifestFile a = new() { Name = "a.bat", InstallType = "file", TimeoutMinutes = 1 }, busy = new() { Name = "busy.bat", InstallType = "file", TimeoutMinutes = 1 };
        var wait = InstallRun.BusyWait;
        try
        {
            InstallRun.BusyWait = TimeSpan.FromMilliseconds(1);
            var result = await InstallRun.RunAsync(new PackageManifest(), dir, [a, busy], null, null, default, (_, _) => false);
            Assert.Equal((2, 1), (result.Done, result.Failed));
            Assert.Equal(13, File.ReadAllLines(Path.Combine(dir, "count")).Length); // it gives up in the end

            InstallRun.BusyWait = TimeSpan.FromMinutes(5);
            using var cancel = new CancellationTokenSource(500);
            result = await InstallRun.RunAsync(new PackageManifest(), dir, [busy, a], null, null, cancel.Token, (_, _) => false).WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal((1, 1, true), (result.Done, result.Failed, result.Cancelled));
        }
        finally { InstallRun.BusyWait = wait; }
    }

    /// <summary>The reason of a failure usually stands in the last line.</summary>
    [Fact]
    public async Task The_last_lines_of_a_failed_app_are_in_the_log()
    {
        var wait = InstallerRunner.OutputWait;
        InstallerRunner.OutputWait = TimeSpan.FromMinutes(1); // 30 at once on a slow PC
        try
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, 150), new ParallelOptions { MaxDegreeOfParallelism = 30 }, async (_, _) =>
            {
                var (_, log) = await RunScript("@for /l %%i in (1,1,400) do @echo line %%i\r\n@echo the reason\r\n@exit /b 5");
                Assert.Contains("the reason", log);
            });
        }
        finally { InstallerRunner.OutputWait = wait; }
    }

    /// <summary>A program it leaves running holds the output open; the next app must not wait for that one.</summary>
    [Fact]
    public async Task A_failed_app_that_leaves_a_program_running_does_not_hold_up_the_rest()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(5, (await RunScript("@start /b ping -n 25 127.0.0.1\r\n@exit /b 5")).Code);
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 15);
    }

    [Fact]
    public void Too_little_disk_space_stops_the_package_before_it_unpacks()
    {
        PrerequisiteChecker.CheckDiskSpace(@"C:\", 1L << 30, _ => { }, freeBytes: 3L << 30); // needs 2 GB + 512 MB
        var ex = Assert.Throws<IOException>(() => PrerequisiteChecker.CheckDiskSpace(@"C:\", 1L << 30, _ => { }, freeBytes: 2L << 30));
        Assert.Contains("512 MB", ex.Message);
    }

    [Theory]
    [InlineData("", false, null)]
    [InlineData("/quiet", true, null)]
    [InlineData("-Quiet|/LOG|a b.log", true, "a b.log")]
    [InlineData("--temp-dir|C:\\x|--log-path|l|--manifest-hash|h|/quiet", true, null)]
    public void Switches(string args, bool quiet, string? log) =>
        Assert.Equal(new StubOptions(quiet, log), StubOptions.Parse(args.Split('|', StringSplitOptions.RemoveEmptyEntries)));

    [Theory]
    [InlineData("/quite")]
    [InlineData("/quiet|/log")]
    [InlineData("/log|/quiet")]
    [InlineData("quiet")]
    [InlineData("--temp-dir")]
    [InlineData("--other|x")]
    [InlineData("C:\\dropped.txt")]
    public void Unknown_switches_are_refused(string args) => Assert.Null(StubOptions.Parse(args.Split('|')));

    [Theory]
    [InlineData("26.06", "26.06.00.0", 0)]
    [InlineData("25.01", "26.06", -1)]
    [InlineData("9.10", "9.9", 1)]
    [InlineData("1.2.3.4.5", "1.2.3.4", 1)]
    [InlineData("v1.5.7-R2", "1.5", null)]
    [InlineData("1.-2", "1.0", null)]
    [InlineData("", "1.0", null)]
    [InlineData(null, "1.0", null)]
    public void Versions_are_compared_by_number(string? a, string? b, int? expected)
    {
        Assert.Equal(expected, StubInstaller.Shared.VersionText.Compare(a, b));
        Assert.Equal(expected, PackItPro.Shared.VersionText.Compare(a, b));
    }

    [Theory]
    [InlineData("26.06", nameof(InstallState.SameOrNewer), "26.06.00.0")]
    [InlineData("27.0", nameof(InstallState.Older), "26.06.00.0")]
    [InlineData("beta", nameof(InstallState.VersionUnknown), "26.06.00.0")]
    [InlineData(null, nameof(InstallState.VersionUnknown), "26.06.00.0")]
    public void An_installed_app_is_found_by_its_codes(string? packed, string state, string version)
    {
        InstalledApp[] installed = [new("Other", "99"), new("{old-product}", "26.06.00.0")];
        IEnumerable<string> Related(string code) => code == "{upgrade}" ? ["{OLD-PRODUCT}"] : [];
        Assert.Equal((Enum.Parse<InstallState>(state), version), InstalledApps.Check(new() { ProductCode = "{new-product}", UpgradeCode = "{upgrade}", Version = packed }, installed, Related));
        Assert.Equal((Enum.Parse<InstallState>(state), version), InstalledApps.Check(new() { ProductCode = "{Old-Product}", Version = packed }, installed, Related));
        Assert.Equal((InstallState.NotFound, null), InstalledApps.Check(new() { ProductCode = "{new-product}", UpgradeCode = "{another}", Version = packed }, installed, Related));
        Assert.Equal((InstallState.NotFound, null), InstalledApps.Check(new() { Version = "1" }, [new("", "1")], Related));
    }

    [Fact]
    public void A_harmless_or_missing_file_passes_the_antivirus()
    {
        using var scanner = AmsiScanner.Open();
        if (scanner == null) return; // a PC without it
        Assert.False(scanner.IsMalware(TestHome.File(TestHome.NewDir(), "a.bat"), default));
        Assert.False(scanner.IsMalware(TestHome.File(TestHome.NewDir(), "empty.bat", ""), default));
        Assert.False(scanner.IsMalware(@"C:\no such folder\x.exe", default));
        Assert.Throws<OperationCanceledException>(() => scanner.IsMalware(TestHome.File(TestHome.NewDir(), "b.bat"), new CancellationToken(true)));
    }

    [Fact]
    public void The_registry_of_this_PC_can_be_read()
    {
        var check = InstalledApps.Checker();
        Assert.Equal((InstallState.NotFound, null), check(null));
        Assert.Equal((InstallState.NotFound, null), check(new() { ProductCode = "no such app", UpgradeCode = "{00000000-0000-0000-0000-000000000001}", Version = "1" }));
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
