using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using PackItPro.Services;
using PackItPro.Services.Logging;
using PackItPro.ViewModels;
using PackItPro.Views;

namespace PackItPro.Tests;

/// <summary>The file with the VirusTotal key, in the situations that used to lose the key or stop the start.</summary>
public sealed class KeyStoreTests : IDisposable
{
    private static readonly string Store = Path.Combine(AppPaths.DataDir, "credentials.dat");
    private static readonly string Key = new('a', 64), Other = new('b', 64);

    public KeyStoreTests()
    {
        Assert.StartsWith(TestHome.Dir, Store);
        CredentialStore.SaveVirusTotalKey("");
    }

    public void Dispose()
    {
        if (File.Exists(Store)) File.SetAttributes(Store, FileAttributes.Normal);
        CredentialStore.SaveVirusTotalKey("");
    }

    private static string[] SetAside() => Directory.GetFiles(AppPaths.DataDir, "credentials.dat.bad-*");

    // What 0.8.0 wrote: only the key, encrypted.
    private static void WriteOldFile() => File.WriteAllBytes(Store,
        ProtectedData.Protect(Encoding.UTF8.GetBytes(Key), Encoding.UTF8.GetBytes("PackItPro.VT.v1"), DataProtectionScope.CurrentUser));

    [Fact]
    public void A_key_file_of_an_older_version_is_read_and_gets_the_new_layout_with_the_next_save()
    {
        WriteOldFile();
        Assert.Equal(Key, CredentialStore.LoadVirusTotalKey());

        CredentialStore.SaveVirusTotalKey(Other);
        Assert.Equal(Other, CredentialStore.LoadVirusTotalKey());
        Assert.Equal("PIPK"u8.ToArray(), File.ReadAllBytes(Store)[..4]);
        Assert.Empty(SetAside());
    }

    [Fact]
    public void An_unreadable_file_stays_until_a_new_key_is_saved_and_is_then_set_aside()
    {
        File.WriteAllText(Store, "from another PC");
        Assert.Null(CredentialStore.LoadVirusTotalKey());
        Assert.Equal("from another PC", File.ReadAllText(Store));

        CredentialStore.SaveVirusTotalKey(Key);
        Assert.Equal(Key, CredentialStore.LoadVirusTotalKey());
        Assert.Equal("from another PC", File.ReadAllText(Assert.Single(SetAside())));

        CredentialStore.SaveVirusTotalKey(""); // Delete API Key leaves nothing behind
        Assert.Empty(Directory.GetFiles(AppPaths.DataDir, "credentials.dat*"));
    }

    [Theory]
    [InlineData(5, 2)] // a newer layout
    [InlineData(1, 9)] // another kind of encryption
    public void A_file_of_a_newer_version_is_never_overwritten(byte version, byte protector)
    {
        byte[] newer = [.. "PIPK"u8, version, protector, 1, 2, 3];
        File.WriteAllBytes(Store, newer);
        Assert.Null(CredentialStore.LoadVirusTotalKey());
        Assert.Throws<IOException>(() => CredentialStore.SaveVirusTotalKey(Key));
        Assert.Equal(newer, File.ReadAllBytes(Store));
    }

    [Fact]
    public void A_locked_file_does_not_stop_the_start_and_is_not_overwritten()
    {
        CredentialStore.SaveVirusTotalKey(Key);
        using (new FileStream(Store, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal("", new SettingsViewModel(Path.Combine(TestHome.NewDir(), "settings.json")).VirusTotalApiKey);
            Assert.Throws<IOException>(() => CredentialStore.SaveVirusTotalKey(Other));
        }
        Assert.Equal(Key, CredentialStore.LoadVirusTotalKey());
        Assert.Empty(SetAside());
    }

    [Fact]
    public async Task A_short_lock_and_a_read_only_file_do_not_lose_the_new_key()
    {
        CredentialStore.SaveVirusTotalKey(Key);
        File.SetAttributes(Store, FileAttributes.ReadOnly);
        var scanner = new FileStream(Store, FileMode.Open, FileAccess.Read, FileShare.Read); // as an antivirus does
        var release = Task.Run(async () => { await Task.Delay(60); scanner.Dispose(); });
        CredentialStore.SaveVirusTotalKey(Other);
        await release;
        Assert.Equal(Other, CredentialStore.LoadVirusTotalKey());
    }

    /// <summary>A power cut while saving leaves a half-written file next to the old one, never in its place.</summary>
    [Fact]
    public void A_half_written_file_of_a_power_cut_is_ignored()
    {
        CredentialStore.SaveVirusTotalKey(Key);
        File.WriteAllBytes(Store + ".tmp", new byte[3]);
        Assert.Equal(Key, CredentialStore.LoadVirusTotalKey());
        CredentialStore.SaveVirusTotalKey(Other);
        Assert.Equal(Other, CredentialStore.LoadVirusTotalKey());
        Assert.False(File.Exists(Store + ".tmp"));
    }

    [Fact]
    public void A_key_that_could_not_be_saved_is_not_shown_as_saved()
    {
        var settings = new SettingsViewModel(Path.Combine(TestHome.NewDir(), "settings.json"));
        File.WriteAllBytes(Store, [.. "PIPK"u8, 5, 2, 1]);
        Assert.Throws<IOException>(() => settings.VirusTotalApiKey = Key);
        Assert.Equal("", settings.VirusTotalApiKey);
    }

    [Fact]
    public void A_replaced_key_stays_hidden_in_the_logs()
    {
        LogRedactor.HideApiKey(Key);
        LogRedactor.HideApiKey(Other);
        Assert.Equal("[REDACTED_API_KEY] [REDACTED_API_KEY]", LogRedactor.Redact($"{Key} {Other}"));
    }

    [Fact]
    public async Task The_key_window_hides_the_key_and_says_when_the_saved_one_cannot_be_read()
    {
        CredentialStore.SaveVirusTotalKey(Key);
        char hidden = default;
        bool before = true, after = false;
        await Ui.Run(Ui.App, () =>
        {
            var window = new VirusApiKeyWindow(Key);
            hidden = window.FindControl<TextBox>("ApiKeyBox")!.PasswordChar;
            before = window.FindControl<TextBlock>("UnreadableText")!.IsVisible;
            File.WriteAllText(Store, "from another PC");
            after = new VirusApiKeyWindow("").FindControl<TextBlock>("UnreadableText")!.IsVisible;
            return Task.CompletedTask;
        });
        Assert.NotEqual(default, hidden);
        Assert.False(before);
        Assert.True(after);
    }

    [Fact]
    public void No_key_is_in_the_source_code()
    {
        // A VirusTotal key looks like a SHA-256 hash, so only one that is called a key counts.
        var key = new Regex("""key["'\s:=(]{1,6}[0-9a-f]{64}\b""", RegexOptions.IgnoreCase);
        Assert.Matches(key, "x-apiKey: " + Key);
        string[] folders = ["PackItPro", "StubInstaller", "tests", "tools", "docs", "packaging", ".github"], kinds = [".cs", ".md", ".json", ".yml", ".ps1", ".mjs", ".axaml", ".csproj", ".txt"];
        var hits = folders.SelectMany(f => Directory.EnumerateFiles(Path.Combine(RepoFiles.Root, f), "*", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(RepoFiles.Root))
            .Where(f => kinds.Contains(Path.GetExtension(f)) && !Path.GetRelativePath(RepoFiles.Root, f).Split('\\').Any(part => part is "bin" or "obj" or "publish"))
            .Where(f => key.IsMatch(File.ReadAllText(f)));
        Assert.Empty(hits);
    }
}
