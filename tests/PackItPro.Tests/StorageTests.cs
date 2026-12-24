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
