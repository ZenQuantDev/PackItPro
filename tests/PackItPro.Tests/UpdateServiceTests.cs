using System.Net;
using System.Security.Cryptography;
using System.Text;
using PackItPro.Services;

namespace PackItPro.Tests;

/// <summary>The updater against a made-up GitHub. Nothing goes to the network.</summary>
public class UpdateServiceTests
{
    private const string Host = "https://example.invalid/";
    private static readonly byte[] App = Encoding.ASCII.GetBytes("new app");

    private sealed class Fake(Func<string, (HttpStatusCode Code, byte[] Body)> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var (code, body) = answer(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(code) { Content = new ByteArrayContent(body) { Headers = { { "Content-Type", "application/json" } } } });
        }
    }

    private static UpdateService Service(Func<string, (HttpStatusCode, byte[])> answer) => new(new HttpClient(new Fake(answer)));
    private static UpdateService Releases(string json) => Service(_ => (HttpStatusCode.OK, Encoding.UTF8.GetBytes(json)));

    private static string Release(string tag, bool draft = false, bool prerelease = false) => $$"""
        {"tag_name":"{{tag}}","draft":{{(draft ? "true" : "false")}},"prerelease":{{(prerelease ? "true" : "false")}},"html_url":"{{Host}}{{tag}}","assets":[
          {"name":"StubInstaller.exe","browser_download_url":"{{Host}}StubInstaller.exe"},
          {"name":"PackItPro.exe","browser_download_url":"{{Host}}PackItPro.exe"},
          {"name":"SHA256SUMS.txt","browser_download_url":"{{Host}}SHA256SUMS.txt"}]}
        """;

    [Fact]
    public async Task The_newest_finished_release_is_offered()
    {
        var result = await Releases($"[{Release("v99.9.0")},{Release("v99.10.0")},{Release("v100.0.0", draft: true)},{Release("v101.0.0", prerelease: true)},{Release("nightly")}]").CheckAsync();
        Assert.Equal((true, true, "v99.10.0"), (result.Success, result.UpdateAvailable, result.LatestVersion)); // 10 is more than 9
        Assert.Equal((Host + "PackItPro.exe", Host + "SHA256SUMS.txt"), (result.DownloadUrl, result.ChecksumsUrl));
    }

    /// <summary>The wrong file would replace the running program with one that is not PackItPro or does not start.</summary>
    [Theory]
    [InlineData("StubInstaller.exe")]
    [InlineData("PackItPro-arm64.exe")]
    [InlineData("PackItProPortable_99.9.0.paf.exe")]
    public async Task Another_program_in_the_release_is_never_taken(string name)
    {
        var result = await Releases($"[{Release("v99.9.0").Replace("\"PackItPro.exe\"", $"\"{name}\"")}]").CheckAsync();
        Assert.Equal((true, null), (result.UpdateAvailable, result.DownloadUrl));
    }

    [Fact]
    public void Each_processor_has_its_own_file()
    {
        Assert.Equal("PackItPro.exe", UpdateService.ExeNameFor(System.Runtime.InteropServices.Architecture.X64));
        Assert.Equal("PackItPro-arm64.exe", UpdateService.ExeNameFor(System.Runtime.InteropServices.Architecture.Arm64));
    }

    [Fact]
    public async Task No_update_for_the_same_or_an_older_version()
    {
        Assert.False((await Releases($"[{Release(UpdateService.CurrentVersion)}]").CheckAsync()).UpdateAvailable);
        Assert.False((await Releases($"[{Release("v0.0.1")}]").CheckAsync()).UpdateAvailable);
        Assert.False((await Releases($"[{Release(UpdateService.CurrentVersion + ".0")}]").CheckAsync()).UpdateAvailable); // the same number
        Assert.True((await Releases("[]").CheckAsync()).NoReleasesPublished);
    }

    [Fact]
    public async Task A_failed_check_is_reported_and_never_throws()
    {
        Assert.True((await Service(_ => (HttpStatusCode.NotFound, [])).CheckAsync()).NoReleasesPublished);
        Assert.Contains("GitHub", (await Service(_ => (HttpStatusCode.Forbidden, [])).CheckAsync()).ErrorMessage);
        Assert.False((await Releases("<html>").CheckAsync()).Success);
    }

    /// <summary>HttpClient reports its time limit like a cancellation. Nobody cancelled: the window must get an answer, or it stays locked.</summary>
    [Fact]
    public async Task A_server_that_does_not_answer_is_an_error_not_a_cancellation()
    {
        var service = Service(_ => throw new TaskCanceledException("time limit"));
        Assert.False((await service.CheckAsync()).Success);
        var update = new UpdateCheckResult { DownloadUrl = Host + "PackItPro.exe", ChecksumsUrl = Host + "SHA256SUMS.txt" };
        Assert.False((await service.DownloadUpdateAsync(update)).Success);

        using var closed = new CancellationTokenSource();
        closed.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.DownloadUpdateAsync(update, ct: closed.Token));
    }

    private static string Sums(byte[] app) => $"{Convert.ToHexString(SHA256.HashData(app)).ToLowerInvariant()}  PackItPro.exe\n{new string('0', 64)} *StubInstaller.exe\n";

    private static Task<DownloadResult> Download(string sums, string? sumsUrl = Host + "SHA256SUMS.txt") =>
        Service(url => (HttpStatusCode.OK, url.EndsWith("PackItPro.exe") ? App : Encoding.UTF8.GetBytes(sums)))
            .DownloadUpdateAsync(new UpdateCheckResult { DownloadUrl = Host + "PackItPro.exe", ChecksumsUrl = sumsUrl });

    // The updater saves next to the running program; here that is the test runner.
    private static string[] Leftovers() => Directory.GetFiles(Path.GetDirectoryName(Environment.ProcessPath)!, "*_update_*.tmp");

    [Fact]
    public async Task A_download_with_the_published_checksum_is_kept()
    {
        var result = await Download(Sums(App));
        try
        {
            Assert.True(result.Success, result.ErrorMessage);
            Assert.Equal(App, File.ReadAllBytes(result.MainTempPath!));
        }
        finally { foreach (var file in Leftovers()) File.Delete(file); }
    }

    [Fact]
    public async Task A_changed_or_unverifiable_download_is_refused_and_deleted()
    {
        Assert.Contains("checksum", (await Download(Sums([1]))).ErrorMessage);
        Assert.False((await Download("")).Success); // the file is not listed
        Assert.False((await Download(Sums(App), sumsUrl: null)).Success);
        Assert.Empty(Leftovers());
    }
}
