using PackItPro.Models;
using PackItPro.Services;
using StubInstaller.Core;
using System.Text.Json;

namespace PackItPro.Tests;

/// <summary>Builds real packages with PackItPro's code and opens them with StubInstaller's. Nothing in them is run.</summary>
public class PackageTests
{
    private static Task<string> Pack(string dir, IEnumerable<ManifestGenerator.FileEntry> files, bool winget = false, List<ShortcutEntry>? shortcuts = null) =>
        Packager.CreatePackageAsync(files.ToList(), dir, "test_", requiresAdmin: false, compressionLevel: 1,
            includeWingetUpdateScript: winget, shortcuts: shortcuts);

    private static StubInstaller.PackageManifest ReadManifest(string dir) =>
        JsonSerializer.Deserialize<StubInstaller.PackageManifest>(File.ReadAllText(Path.Combine(dir, "packitmeta.json")))!;

    [Fact]
    public async Task A_package_keeps_names_order_arguments_shortcuts_and_content()
    {
        var dir = TestHome.NewDir();
        var z = TestHome.File(dir, "z first.bat", "z");
        var a = TestHome.File(dir, "a-ünï-второй.bat", "a");

        var exe = await Pack(dir,
            [new(z, CustomArgs: "/S /D=\"C:\\My App\"", ScanResult: "clean"), new(a)],
            winget: true,
            [new ShortcutEntry { Name = "App", TargetPath = @"%WINDIR%\notepad.exe", Location = ShortcutLocation.StartMenu }]);

        Assert.Equal("test_.exe", Path.GetFileName(exe)); // the name the user chose, unchanged

        var extracted = PayloadExtractor.ExtractAndDecompressPayload(exe);
        try
        {
            var manifest = ReadManifest(extracted);
            Assert.Equal(["z first.bat", "a-ünï-второй.bat"], manifest.Files.OrderBy(f => f.InstallOrder).Select(f => f.Name));
            Assert.Equal(["/S", "/D=\"C:\\My App\""], manifest.Files[0].SilentArgs!);
            Assert.Equal("clean", manifest.Files[0].ScanResult);
            Assert.Null(manifest.Files[1].ScanResult);
            Assert.Equal("StartMenu", Assert.Single(manifest.Shortcuts!).Location);
            Assert.Equal("a", File.ReadAllText(Path.Combine(extracted, "a-ünï-второй.bat")));
            Assert.NotNull(manifest.AutoUpdateScript);

            // What the copy started as administrator checks.
            var hash = IntegrityChecker.HashManifest(extracted);
            Assert.Null(IntegrityChecker.FindTampering(extracted, hash, manifest.SHA256Checksum));
            Assert.NotNull(IntegrityChecker.FindTampering(extracted, null, manifest.SHA256Checksum));
            File.WriteAllText(Path.Combine(extracted, "z first.bat"), "evil");
            Assert.NotNull(IntegrityChecker.FindTampering(extracted, hash, manifest.SHA256Checksum));
            File.AppendAllText(Path.Combine(extracted, "packitmeta.json"), " ");
            Assert.Contains("manifest", IntegrityChecker.FindTampering(extracted, hash, manifest.SHA256Checksum));
        }
        finally { Directory.Delete(extracted, true); }
    }

    private sealed class Reports : List<(int File, int Percent)>, IProgress<(int File, int Percent)>
    {
        public void Report((int File, int Percent) value) => Add(value);
    }

    [Fact]
    public async Task Every_file_reports_its_own_progress_up_to_100()
    {
        var dir = TestHome.NewDir();
        var reports = new Reports();
        await Packager.CreatePackageAsync([new(TestHome.File(dir, "a.bat", new string('x', 1_000_000))), new(TestHome.File(dir, "b.bat"))],
            dir, "t", requiresAdmin: false, compressionLevel: 0, includeWingetUpdateScript: false, fileProgress: reports);
        Assert.Equal((1, 100), reports[^1]);
        var first = reports.Where(r => r.File == 0).Select(r => r.Percent).ToList();
        Assert.True(first.Count > 5);
        Assert.Equal(first.Order().Distinct(), first);
        Assert.Equal(100, first[^1]);
    }

    [Fact]
    public async Task Options_title_and_codes_reach_the_installer()
    {
        var dir = TestHome.NewDir();
        var exe = await Packager.CreatePackageAsync(
            [
                new(TestHome.File(dir, "a.bat"), Options: new() { Optional = true, MustWork = true, Note = " for photos ", OnlyFor = Models.Processor.Arm64, NeedsWindows11 = true, Group = " Photos " }, Source: new("A.B", "1.2", "a_is1")),
                new(TestHome.File(dir, "b.bat")),
            ],
            dir, "t", requiresAdmin: false, compressionLevel: 0, includeWingetUpdateScript: false, title: " Hello ", welcomeText: "Line 1\nLine 2", picture: [1, 2, 3]);
        var extracted = PayloadExtractor.ExtractAndDecompressPayload(exe);
        try
        {
            var manifest = ReadManifest(extracted);
            Assert.Equal(("Hello", "Line 1\nLine 2"), (manifest.Title, manifest.WelcomeText));
            var a = manifest.Files[0];
            Assert.Equal((true, true, "for photos"), (a.Optional, a.MustWork, a.Notes));
            Assert.Equal(("arm64", true, "Photos"), (a.OnlyFor, a.NeedsWindows11, a.Group));
            Assert.Equal([1, 2, 3], manifest.Picture);
            Assert.Equal(("a_is1", null, "1.2"), (a.Detect!.ProductCode, a.Detect.UpgradeCode, a.Detect.Version));
            var b = manifest.Files[1];
            Assert.Equal((null, null, null, null), (b.Optional, b.MustWork, b.Notes, b.Detect)); // no choice, nothing written
            Assert.Equal((null, null, null), (b.OnlyFor, b.NeedsWindows11, b.Group));
        }
        finally { Directory.Delete(extracted, true); }
    }

    /// <summary>The finished .exe itself, started as a script would start it. Needs an up-to-date Resources/StubInstaller.exe.</summary>
    [Theory]
    [InlineData("0", 0)]
    [InlineData("3010", 3010)]
    [InlineData("5", 1)]
    public async Task A_silent_run_of_a_real_package_returns_its_exit_code(string script, int expected)
    {
        var dir = TestHome.NewDir();
        var ran = Path.Combine(dir, "ran.txt");
        var otherPc = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? PackItPro.Models.Processor.X64 : PackItPro.Models.Processor.Arm64;
        var exe = await Packager.CreatePackageAsync(
            [
                new(TestHome.File(dir, "other.bat", $"@echo other>>\"{ran}\""), Options: new() { OnlyFor = otherPc, MustWork = true }),
                new(TestHome.File(dir, "a.bat", $"@echo a>>\"{ran}\"\r\n@exit /b {script}")),
                new(TestHome.File(dir, "extra.bat", $"@echo extra>>\"{ran}\""), Options: new() { Optional = true, Group = "More" }),
            ],
            dir, "quiet", requiresAdmin: false, compressionLevel: 0, includeWingetUpdateScript: false, picture: [1, 2, 3]);
        var log = Path.Combine(dir, "logs", "my log.txt");
        Assert.Equal(expected, await Start(exe, "/quiet", "/log", log));
        Assert.Equal(["a"], File.ReadAllLines(ran)); // the optional app and the one for another processor stay out
        var text = File.ReadAllText(log);
        Assert.Contains("Silent run finished", text);
        Assert.Contains("Left out: extra.bat", text);
        Assert.Contains("Left out: other.bat", text);
        Assert.DoesNotContain(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_silent_run_never_waits_for_somebody_to_close_a_message()
    {
        var dir = TestHome.NewDir();
        var exe = await Pack(dir, [new(TestHome.File(dir, "a.bat"))]);
        Assert.Equal(87, await Start(exe, "/quiet", "/lgo", "x.txt"));
        Assert.Equal(87, await Start(exe, "/quiet", "/log", dir)); // a folder

        using (var fs = new FileStream(exe, FileMode.Open, FileAccess.ReadWrite))
        {
            fs.Seek(-60, SeekOrigin.End);
            fs.WriteByte(0);
        }
        var log = TestHome.File(dir, "log.txt", "from the run before");
        Assert.Equal(1, await Start(exe, "/quiet", "/log", log));
        Assert.Contains("INTEGRITY CHECK FAILED", File.ReadAllText(log));
        Assert.DoesNotContain("the run before", File.ReadAllText(log));
    }

    /// <summary>As after a double click: "pause" must not wait for a key nobody can press, "timeout" must still wait.</summary>
    [Fact]
    public async Task Scripts_that_wait_do_not_stop_a_real_package()
    {
        var dir = TestHome.NewDir();
        var exe = await Pack(dir,
        [
            new(TestHome.File(dir, "pause.bat", "@pause\r\n@exit /b 0")),
            new(TestHome.File(dir, "timeout.bat", "@%SystemRoot%\\System32\\timeout.exe /t 2 /nobreak\r\n@exit /b %errorlevel%")),
        ]);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(0, await Start(exe, shell: true, "/quiet"));
        Assert.InRange(watch.Elapsed.TotalSeconds, 1, 40);
    }

    private static Task<int> Start(string exe, params string[] args) => Start(exe, shell: false, args);

    private static async Task<int> Start(string exe, bool shell, params string[] args)
    {
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = shell })!;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try { await process.WaitForExitAsync(limit.Token); }
        catch (OperationCanceledException) { process.Kill(); throw new TimeoutException($"{Path.GetFileName(exe)} {string.Join(' ', args)} did not end"); }
        return process.ExitCode;
    }

    [Fact]
    public async Task A_changed_package_is_refused()
    {
        var dir = TestHome.NewDir();
        var exe = await Pack(dir, [new(TestHome.File(dir, "a.bat"))]);
        using (var fs = new FileStream(exe, FileMode.Open, FileAccess.ReadWrite))
        {
            fs.Seek(-60, SeekOrigin.End); // inside the ZIP, before the 50-byte footer
            int b = fs.ReadByte();
            fs.Seek(-1, SeekOrigin.Current);
            fs.WriteByte((byte)(b ^ 0xFF));
        }
        var ex = Assert.Throws<InvalidOperationException>(() => PayloadExtractor.ExtractAndDecompressPayload(exe));
        Assert.Contains("INTEGRITY", ex.Message);
    }

    [Fact]
    public void A_package_that_Windows_cannot_start_is_refused()
    {
        Packager.CheckPackageSize(3900L << 20);
        Assert.Contains("4 GB", Assert.Throws<InvalidOperationException>(() => Packager.CheckPackageSize(4L << 30)).Message);
    }

    [Fact]
    public async Task Two_files_with_one_name_are_refused()
    {
        string one = TestHome.NewDir(), two = TestHome.NewDir();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Pack(one, [new(TestHome.File(one, "setup.bat")), new(TestHome.File(two, "SETUP.bat"))]));
        Assert.Contains("setup.bat", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_package_never_replaces_one_of_its_own_installers()
    {
        var dir = TestHome.NewDir();
        var setup = TestHome.File(dir, "TEST_.exe", "the only copy");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Pack(dir, [new(setup)]));
        Assert.Equal("the only copy", File.ReadAllText(setup));
    }

    private sealed class Now<T>(Action<T> report) : IProgress<T> { public void Report(T value) => report(value); }

    /// <summary>The package holds the hash of the files. One that changes between the hash and the ZIP would be refused on the other PC.</summary>
    [Fact]
    public async Task Installers_cannot_change_while_they_are_packed()
    {
        var dir = TestHome.NewDir();
        var file = TestHome.File(dir, "a.bat", "first");
        int refused = 0, written = 0;
        await Packager.CreatePackageAsync([new(file)], dir, "t", requiresAdmin: false, compressionLevel: 0, includeWingetUpdateScript: false,
            progress: new Now<(int Percent, string)>(p =>
            {
                if (p.Percent is < 20 or > 65) return;
                try { File.WriteAllText(file, "second"); written++; }
                catch (IOException) { refused++; }
            }));
        Assert.Equal(0, written);
        Assert.InRange(refused, 1, 100);
        File.WriteAllText(file, "second"); // free again
    }

    /// <summary>One stop in each step: while reading, hashing, compressing, writing the package, and just before it gets its name.</summary>
    [Theory]
    [InlineData(8)]
    [InlineData(25)]
    [InlineData(30)]
    [InlineData(68)]
    public async Task A_cancelled_pack_leaves_nothing_and_keeps_the_old_package(int stopAt)
    {
        var dir = TestHome.NewDir();
        var old = TestHome.File(dir, "t.exe", "old");
        var file = TestHome.File(dir, "a.bat", new string('x', 3_000_000));
        using var stop = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Packager.CreatePackageAsync([new(file)], dir, "t", requiresAdmin: false, compressionLevel: 0,
            includeWingetUpdateScript: false, ct: stop.Token, progress: new Now<(int Percent, string)>(p => { if (p.Percent >= stopAt) stop.Cancel(); })));
        Assert.Equal("old", File.ReadAllText(old));
        Assert.Equal([file, old], Directory.GetFiles(dir).Order());
        File.WriteAllText(file, "free again");
    }

    [Fact]
    public async Task A_failed_overwrite_keeps_the_old_package()
    {
        var dir = TestHome.NewDir();
        var old = TestHome.File(dir, "test_.exe", "old");
        using (File.Open(old, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Pack(dir, [new(TestHome.File(dir, "a.bat"))]));
            Assert.Contains("Cannot overwrite", ex.Message);
        }
        Assert.Equal("old", File.ReadAllText(old));
        Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
    }
}
