using PackItPro.Services;
using PackItPro.Services.Logging;
using Serilog;

namespace PackItPro.Tests;

public class LogTests
{
    private static readonly string Key = string.Concat(Enumerable.Repeat("0123456789abcdef", 4)); // shaped like a VirusTotal key
    private const string Hash = "ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff";

    [Fact]
    public void Logs_and_crash_reports_hide_the_key_and_the_user_folder_but_keep_hashes()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        LogRedactor.HideApiKey(Key);
        LogConfig.Initialize();
        try
        {
            LogService.Instance.Info($"{{0}} {{Name}} hash={Hash} {profile}\\a.exe");
            LogService.Instance.Error("Request failed", new FormatException($"The format of value '{Key.ToUpperInvariant()}' is invalid."));
            Assert.Contains(InAppLogSink.Problems(reset: false), p => p.Level == "Error" && p.Message.Contains("[REDACTED_API_KEY]"));
        }
        finally
        {
            Log.CloseAndFlush();
        }

        var main = File.ReadAllText(LogConfig.CurrentFile()!);
        var errors = File.ReadAllText(Assert.Single(Directory.GetFiles(LogConfig.LogDir, "Errors-*.log")));
        Assert.Contains($@"{{0}} {{Name}} hash={Hash} %UserProfile%\a.exe", main);
        Assert.DoesNotContain("a.exe", errors);
        foreach (var text in new[] { main, errors, CrashHandler.BuildReport(new Exception(Key + profile)) })
        {
            Assert.Contains("[REDACTED_API_KEY]", text);
            Assert.DoesNotContain(Key, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(profile, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("https://x.y/z?a=1&apikey=abc123&b=2", "https://x.y/z?a=1&apikey=[REDACTED]&b=2")]
    [InlineData("nothing = to hide", "nothing = to hide")]
    public void Credentials_in_addresses_are_hidden(string text, string expected) =>
        Assert.Equal(expected, LogRedactor.Redact(text));
}
