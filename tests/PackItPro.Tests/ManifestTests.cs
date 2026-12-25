using System.Globalization;
using System.Text;
using PackItPro.Models;
using PackItPro.Services;
using StubInstaller.Core;
using System.Text.Json;

namespace PackItPro.Tests;

/// <summary>What the packager finds out about an installer, and whether StubInstaller understands it.</summary>
public class ManifestTests
{
    private static string Exe(string text = "", int at = 1000, bool utf16 = false, int size = 20_000)
    {
        var bytes = new byte[Math.Max(size, at + text.Length * 2)];
        (bytes[0], bytes[1]) = ((byte)'M', (byte)'Z');
        (utf16 ? Encoding.Unicode : Encoding.ASCII).GetBytes(text).CopyTo(bytes, at);
        var path = Path.Combine(TestHome.NewDir(), "setup.exe");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static PackageManifest Generate(params ManifestGenerator.FileEntry[] files) =>
        JsonSerializer.Deserialize<PackageManifest>(ManifestGenerator.Generate([.. files], "Test", requiresAdmin: false))!;

    [Theory]
    [InlineData("Nullsoft", 1000, false, "nsis", "/S")]
    [InlineData("Inno Setup Setup Data", 1000, true, "inno", "/VERYSILENT")]
    [InlineData("rDlPt", 2_000_000, false, "inno", "/VERYSILENT")] // behind the first scan window
    [InlineData(".wixburn", 1000, false, "burn", "/quiet")]
    [InlineData("SquirrelSetup", 1000, true, "squirrel", "--silent")]
    [InlineData("Visual C++ Redistributable", 1000, false, "vcredist", "/gm2")]
    public void Installers_are_recognized_by_their_content(string mark, int at, bool utf16, string type, string argument)
    {
        var file = Assert.Single(Generate(new ManifestGenerator.FileEntry(Exe(mark, at, utf16))).Files);
        Assert.Equal((type, "header"), (file.InstallType, file.DetectionSource));
        Assert.Contains(argument, file.SilentArgs!);
    }

    [Fact]
    public void Unknown_programs_are_not_guessed()
    {
        Assert.Equal(("exe", "extension"), ManifestGenerator.DetectInstallTypeWithSource(Exe()));
        Assert.Equal(("exe", "extension"), ManifestGenerator.DetectInstallTypeWithSource(TestHome.File(TestHome.NewDir(), "a.exe", "MZ")));
        Assert.Null(ManifestGenerator.GetDefaultSilentArgs("exe"));
    }

    [Theory]
    [InlineData("requireAdministrator", true)]
    [InlineData("highestAvailable", true)]
    [InlineData("asInvoker", false)]
    public void A_program_that_asks_for_administrator_rights_is_marked(string level, bool admin) =>
        Assert.Equal(admin, Generate(new ManifestGenerator.FileEntry(Exe($"level=\"{level}\""))).Files[0].RequiresAdmin);

    [Fact]
    public void An_msi_makes_the_package_ask_for_administrator_rights_at_the_start() =>
        Assert.True(Generate(new ManifestGenerator.FileEntry(TestHome.File(TestHome.NewDir(), "a.msi"))).Files[0].RequiresAdmin);

    [Theory]
    [InlineData("regedit.exe", true)] // highestAvailable
    [InlineData("hh.exe", false)]
    public void The_manifest_of_a_real_program_is_read(string name, bool admin)
    {
        var program = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), name);
        Assert.NotNull(PackItPro.Services.PeDetector.ReadManifest(program));
        Assert.Equal(admin, Generate(new ManifestGenerator.FileEntry(program)).Files[0].RequiresAdmin);
    }

    [Theory]
    [InlineData("/S", "/S")]
    [InlineData("  /S   /X  ", "/S|/X")]
    [InlineData("/D=\"C:\\My App\" /q", "/D=\"C:\\My App\"|/q")]
    [InlineData("\"open quote /x", "\"open quote /x")]
    public void Own_arguments_are_split_outside_quotes(string typed, string expected) =>
        Assert.Equal(expected.Split('|'), Generate(new ManifestGenerator.FileEntry(Exe("Nullsoft"), CustomArgs: typed)).Files[0].SilentArgs!);

    /// <summary>Nothing typed gets lost, parts end only at a space outside quotes, and splitting the result again changes nothing.</summary>
    [Fact]
    public void Splitting_own_arguments_loses_nothing()
    {
        var exe = Exe("Nullsoft");
        string[] Split(string typed) => Generate(new ManifestGenerator.FileEntry(exe, CustomArgs: typed)).Files[0].SilentArgs!;
        Law.ForRandom(200, random =>
        {
            string typed = "/" + random.Text("aS/=\\\"\"   й", 30);
            var parts = Split(typed);
            Assert.Equal(typed.Replace(" ", ""), string.Concat(parts).Replace(" ", ""));
            Assert.All(parts, part => Assert.DoesNotContain(part.Split('"').Where((_, i) => i % 2 == 0), outside => outside.Contains(' ')));
            Assert.All(parts.SkipLast(1), part => Assert.True(part.Count(c => c == '"') % 2 == 0, part)); // a quoted text stays in one piece
            Assert.Equal(parts, Split(string.Join(' ', parts)));
        });
    }

    /// <summary>The place of the mark in the file does not matter.</summary>
    [Fact]
    public void An_installer_is_recognized_wherever_its_mark_is() => Law.ForRandom(60, random =>
    {
        var (mark, type, utf16) = random.Pick(("Nullsoft", "nsis", false), (".wixburn", "burn", false), ("Inno Setup Setup Data", "inno", true), ("SquirrelSetup", "squirrel", true));
        int at = random.Next(64, 200_000);
        Assert.Equal((type, at), (ManifestGenerator.DetectInstallType(Exe(mark, at, utf16 && random.Next(2) == 0)), at));
    });

    /// <summary>The two programs keep their own list; both comments say that they must stay in sync.</summary>
    [Fact]
    public void Packager_and_installer_use_the_same_silent_arguments()
    {
        var types = System.Text.RegularExpressions.Regex.Matches(RepoFiles.Read("PackItPro/Services/ManifestGenerator.cs"), "\"([\\w-]+)\" => new\\[\\]")
            .Select(m => m.Groups[1].Value).ToList();
        Assert.True(types.Count > 15, $"Only {types.Count} types were found.");
        Assert.All(types, t => Assert.Equal(ManifestGenerator.GetDefaultSilentArgs(t), InstallerDetector.GetSilentArgs(t)));
    }

    [Fact]
    public void An_msi_tells_its_codes_version_name_and_icon()
    {
        var path = Path.Combine(TestHome.NewDir(), "real.msi");
        string longVersion = "1." + new string('2', 400);
        CreateMsi(path, longVersion);
        GC.Collect(); // lets go of the COM objects, which keep the file open
        GC.WaitForPendingFinalizers();

        Assert.Equal(new MsiInfo("{P}", null, longVersion, "My App", "Me"), MsiInfo.Read(path));
        Assert.Equal(File.ReadAllBytes(IconFile), MsiInfo.ReadIcon(path));
        var info = AppInfo.Read(path);
        Assert.Equal(("My App", longVersion, "Me"), (info.Name, info.Version, info.Publisher));
        AssertPng(info.IconPng);
        Assert.Contains("\"My App\"", ManifestGenerator.Generate([new(path)], "Test", false)); // the same name in the package
        Assert.Null(MsiInfo.Read(TestHome.File(TestHome.NewDir(), "fake.msi", "text")));
        Assert.Null(MsiInfo.Read(@"C:\no such folder\x.msi"));
    }

    private static string IconFile => Path.Combine(RepoFiles.Root, "PackItPro", "PackItPro.ico");

    private static void AssertPng(byte[]? png) => Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], Assert.IsType<byte[]>(png)[..4]);

    [Fact]
    public void An_exe_tells_its_name_and_icon_and_other_files_nothing()
    {
        var info = AppInfo.Read(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "regedit.exe"));
        Assert.False(string.IsNullOrEmpty(info.Name) || string.IsNullOrEmpty(info.Version) || string.IsNullOrEmpty(info.Publisher));
        Assert.DoesNotContain("Windows®", info.Name!); // the app, not the system it belongs to
        AssertPng(info.IconPng);

        var dir = TestHome.NewDir();
        foreach (var name in new[] { "broken.exe", "broken.msi", "a.bat" })
            Assert.Equal(AppInfo.None, AppInfo.Read(TestHome.File(dir, name, "text")));
        Assert.Equal(AppInfo.None, AppInfo.Read(Path.Combine(dir, "gone.exe")));
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void CreateMsi(string path, string longVersion)
    {
        dynamic installer = Activator.CreateInstance(Type.GetTypeFromProgID("WindowsInstaller.Installer")!)!;
        dynamic database = installer.OpenDatabase(path, 3); // creates it
        foreach (var sql in new[]
        {
            "CREATE TABLE `Property` (`Property` CHAR(72) NOT NULL, `Value` LONGCHAR NOT NULL PRIMARY KEY `Property`)",
            "INSERT INTO `Property` (`Property`, `Value`) VALUES ('ProductCode', '{P}')",
            $"INSERT INTO `Property` (`Property`, `Value`) VALUES ('ProductVersion', '{longVersion}')",
            "INSERT INTO `Property` (`Property`, `Value`) VALUES ('ProductName', 'My App')",
            "INSERT INTO `Property` (`Property`, `Value`) VALUES ('Manufacturer', 'Me')",
            "INSERT INTO `Property` (`Property`, `Value`) VALUES ('ARPPRODUCTICON', 'app.ico')",
            "CREATE TABLE `Icon` (`Name` CHAR(72) NOT NULL, `Data` OBJECT NOT NULL PRIMARY KEY `Name`)",
        })
        {
            dynamic view = database.OpenView(sql);
            view.Execute();
            view.Close();
        }
        dynamic record = installer.CreateRecord(1);
        record.SetStream(1, IconFile);
        dynamic insert = database.OpenView("INSERT INTO `Icon` (`Name`, `Data`) VALUES ('app.ico', ?)");
        insert.Execute(record);
        insert.Close();
        database.Commit();
    }

    [Fact]
    public void Unfinished_shortcut_rows_stay_out_of_the_package()
    {
        var json = ManifestGenerator.Generate([new(Exe())], "Test", false, false,
            [new ShortcutEntry { Name = "No target" }, new ShortcutEntry { TargetPath = @"C:\a.exe" }, new ShortcutEntry { Name = " App ", TargetPath = @"C:\a.exe" }]);
        Assert.Equal("App", Assert.Single(JsonSerializer.Deserialize<PackageManifest>(json)!.Shortcuts!).Name);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("tr-TR")] // "MSI".ToLower() is not "msi" here
    [InlineData("ar-SA")]
    [InlineData("ka-GE")]
    public void Windows_in_any_language_makes_the_same_package(string culture)
    {
        var old = CultureInfo.CurrentCulture;
        string Make() => ManifestGenerator.Generate([new ManifestGenerator.FileEntry(Exe("Nullsoft"), ScanResult: "INFECTED"), new(@"C:\none\SETUP.MSIX")], "Test", false);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var expected = Make();
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            Assert.Equal(expected, Make());
            Assert.Equal("msix", ManifestGenerator.DetectInstallType(@"C:\none\SETUP.MSIX"));
            Assert.Equal(InstallerDetector.GetSilentArgs("inno"), InstallerDetector.GetSilentArgs("INNO"));
        }
        finally { CultureInfo.CurrentCulture = old; }
    }
}
