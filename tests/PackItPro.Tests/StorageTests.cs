using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using PackItPro.Services;
using PackItPro.ViewModels;
using StubInstaller.Core;

namespace PackItPro.Tests;

/// <summary>Files that come from outside or may be damaged: settings, trusted files, the key and the package itself.</summary>
public class StorageTests
{
    [Theory]
    [InlineData("{ half a fi")]
    [InlineData("")]
    [InlineData("null")]
    public async Task Broken_settings_fall_back_to_the_defaults_and_can_be_saved_again(string content)
    {
        var path = TestHome.File(TestHome.NewDir(), "settings.json", content);
        var settings = new SettingsViewModel(path);
        int files = settings.MaxFilesInList;
        await settings.LoadSettingsAsync();
        Assert.Equal(files, settings.MaxFilesInList);

        settings.RequiresAdmin = true;
        settings.SaveSettings();
        var again = new SettingsViewModel(path);
        await again.LoadSettingsAsync();
        Assert.True(again.RequiresAdmin);
    }

    [Fact]
    public async Task An_edited_file_limit_stays_in_its_range()
    {
        var settings = new SettingsViewModel(TestHome.File(TestHome.NewDir(), "settings.json", """{"MaxFilesInList":999999}"""));
        await settings.LoadSettingsAsync();
        Assert.Equal(AppConstants.MaxFilesInList, settings.MaxFilesInList);
    }

    [Fact]
    public Task Exported_settings_arrive_on_another_PC_without_what_belongs_to_this_one() => Ui.Run(Ui.App, async () =>
    {
        string dir = TestHome.NewDir(), file = Path.Combine(dir, "export.json");
        var from = new SettingsViewModel(Path.Combine(dir, "a.json")) { OutputLocation = @"Z:\not\here", RequiresAdmin = true, CompressionLevel = 3, MaxFilesInList = 7, ScanWithVirusTotal = false };
        from.SettingsModel.DefaultFileName = "Team";
        from.SettingsModel.AddKnownProject("SECRET-HASH");
        from.SettingsModel.AddRecentPackage(@"C:\SECRET.exe");
        from.Export(file);
        Assert.DoesNotContain("SECRET", File.ReadAllText(file));

        var to = new SettingsViewModel(Path.Combine(dir, "b.json"));
        string folder = to.OutputLocation;
        to.Import(file);
        Assert.Equal((true, 3, 7, false, "Team", "Team"), (to.RequiresAdmin, to.CompressionLevel, to.MaxFilesInList, to.ScanWithVirusTotal, to.SettingsModel.DefaultFileName, to.OutputFileName));
        Assert.Equal(folder, to.OutputLocation); // that folder does not exist here

        var again = new SettingsViewModel(Path.Combine(dir, "b.json"));
        await again.LoadSettingsAsync();
        Assert.Equal(7, again.MaxFilesInList); // it was saved
    });

    [Fact]
    public Task An_imported_file_cannot_make_projects_known_or_reach_another_computer() => Ui.Run(Ui.App, () =>
    {
        var dir = TestHome.NewDir();
        var settings = new SettingsViewModel(Path.Combine(dir, "settings.json")) { OutputFileName = "Typed" };
        string folder = settings.OutputLocation, theme = settings.ThemeName;
        settings.Import(TestHome.File(dir, "in.json", """
            {"Format":1,"Settings":{"KnownProjects":["X"],"RecentPackages":["Y"],"OutputLocation":"\\\\server\\share","ThemeName":"Nobody has this","MaxFilesInList":999999,
             "MinimumDetectionsToFlag":-5,"CompressionMethod":77,"DefaultFileName":null,"Language":null}}
            """));
        Assert.Empty(settings.SettingsModel.KnownProjects);
        Assert.Empty(settings.SettingsModel.RecentPackages);
        Assert.Equal((folder, theme, "Typed"), (settings.OutputLocation, settings.ThemeName, settings.OutputFileName));
        Assert.Equal((AppConstants.MaxFilesInList, 1, 1), (settings.MaxFilesInList, settings.MinimumDetectionsToFlag, settings.CompressionLevel));
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1]")]
    [InlineData("{}")]
    [InlineData("""{"MaxFilesInList":3}""")]
    [InlineData("""{"Format":"1","Settings":{}}""")]
    [InlineData("""{"Format":2,"Settings":{"MaxFilesInList":3}}""")]
    [InlineData("""{"Format":1,"Settings":{"MaxFilesInList":"many"}}""")]
    public void A_wrong_file_is_refused_and_changes_nothing(string content)
    {
        var dir = TestHome.NewDir();
        var settings = new SettingsViewModel(Path.Combine(dir, "settings.json"));
        int files = settings.MaxFilesInList;
        Assert.Throws<InvalidDataException>(() => settings.Import(TestHome.File(dir, "in.json", content)));
        Assert.Equal(files, settings.MaxFilesInList);
        Assert.False(File.Exists(Path.Combine(dir, "settings.json")));
    }

    [Fact]
    public async Task Trusted_files_survive_a_restart_and_can_be_removed()
    {
        var path = Path.Combine(TestHome.NewDir(), "trust.json");
        await new TrustStore(path).TrustAsync("ABCD", "a.exe");

        var store = new TrustStore(path);
        await store.LoadAsync();
        Assert.True(store.IsTrusted("abcd"));
        await store.UntrustAsync("abcd");
        store = new TrustStore(path);
        await store.LoadAsync();
        Assert.Empty(store.GetAll());

        File.WriteAllText(path, "[{");
        await store.LoadAsync(); // must not throw
    }

    [Fact]
    public void The_key_is_stored_encrypted_and_a_damaged_file_counts_as_no_key()
    {
        var file = Path.Combine(AppPaths.DataDir, "credentials.dat");
        Assert.StartsWith(TestHome.Dir, file);
        try
        {
            CredentialStore.SaveVirusTotalKey(" my-key ");
            Assert.Equal("my-key", CredentialStore.LoadVirusTotalKey());
            Assert.DoesNotContain("my-key", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(file)));
            File.WriteAllText(file, "damaged");
            Assert.Null(CredentialStore.LoadVirusTotalKey());
        }
        finally { CredentialStore.SaveVirusTotalKey(""); }
        Assert.False(CredentialStore.HasStoredKey());
    }

    [Fact]
    public void A_package_entry_that_points_outside_the_folder_is_refused()
    {
        var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
            using (var entry = new StreamWriter(archive.CreateEntry("../../evil.txt").Open())) entry.Write("evil");
        var payload = zip.ToArray();
        var size = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(size, payload.Length);
        var package = Path.Combine(TestHome.NewDir(), "evil.exe");
        File.WriteAllBytes(package, [1, 2, 3, .. payload, .. size, .. SHA256.HashData(payload), .. "PACKIT_END"u8]); // the hash is right

        Assert.Contains("SECURITY", Assert.Throws<InvalidOperationException>(() => PayloadExtractor.ExtractAndDecompressPayload(package)).Message);
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "evil.txt")));
    }

    [Fact]
    public void A_file_without_a_package_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => PayloadExtractor.ExtractAndDecompressPayload(TestHome.File(TestHome.NewDir(), "a.exe", new string('x', 500))));
}
