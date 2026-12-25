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
            Assert.True(File.Exists(Path.Combine(extracted, "update_all.bat")));

            // What the copy started as administrator checks.
            var hash = IntegrityChecker.HashManifest(extracted);
            Assert.Null(IntegrityChecker.FindTampering(extracted, hash, manifest.SHA256Checksum));
            Assert.NotNull(IntegrityChecker.FindTampering(extracted, null, manifest.SHA256Checksum));
            File.WriteAllText(Path.Combine(extracted, "update_all.bat"), "evil");
            Assert.NotNull(IntegrityChecker.FindTampering(extracted, hash, manifest.SHA256Checksum));
            File.AppendAllText(Path.Combine(extracted, "packitmeta.json"), " ");
            Assert.Contains("manifest", IntegrityChecker.FindTampering(extracted, hash, manifest.SHA256Checksum));
        }
        finally { Directory.Delete(extracted, true); }
    }

    [Fact]
    public async Task Options_title_and_codes_reach_the_installer()
    {
        var dir = TestHome.NewDir();
        var exe = await Packager.CreatePackageAsync(
            [
                new(TestHome.File(dir, "a.bat"), Options: new() { Optional = true, MustWork = true, Note = " for photos " }, Source: new("A.B", "1.2", "a_is1")),
                new(TestHome.File(dir, "b.bat")),
            ],
            dir, "t", requiresAdmin: false, compressionLevel: 0, includeWingetUpdateScript: false, title: " Hello ", welcomeText: "Line 1\nLine 2");
        var extracted = PayloadExtractor.ExtractAndDecompressPayload(exe);
        try
        {
            var manifest = ReadManifest(extracted);
            Assert.Equal(("Hello", "Line 1\nLine 2"), (manifest.Title, manifest.WelcomeText));
            var a = manifest.Files[0];
            Assert.Equal((true, true, "for photos"), (a.Optional, a.MustWork, a.Notes));
            Assert.Equal(("a_is1", null, "1.2"), (a.Detect!.ProductCode, a.Detect.UpgradeCode, a.Detect.Version));
            var b = manifest.Files[1];
            Assert.Equal((null, null, null, null), (b.Optional, b.MustWork, b.Notes, b.Detect)); // no choice, nothing written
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
        var exe = await Packager.CreatePackageAsync(
            [
                new(TestHome.File(dir, "a.bat", $"@echo a>>\"{ran}\"\r\n@exit /b {script}")),
                new(TestHome.File(dir, "extra.bat", $"@echo extra>>\"{ran}\""), Options: new() { Optional = true }),
            ],
            dir, "quiet", requiresAdmin: false, compressionLevel: 0, includeWingetUpdateScript: false);
        var log = Path.Combine(dir, "logs", "my log.txt");
        Assert.Equal(expected, await Start(exe, "/quiet", "/log", log));
        Assert.Equal(["a"], File.ReadAllLines(ran)); // the optional app stays out
        Assert.Contains("Silent run finished", File.ReadAllText(log));
        Assert.Contains("Left out: extra.bat", File.ReadAllText(log));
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

    private static async Task<int> Start(string exe, params string[] args)
    {
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = false })!;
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

        // The name of the Winget script counts too.
        await Assert.ThrowsAsync<InvalidOperationException>(() => Pack(one, [new(TestHome.File(one, "update_all.bat"))], winget: true));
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
