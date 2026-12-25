using PackItPro.Services;
using System.Net;

namespace PackItPro.Tests;

/// <summary>The client against recorded answer shapes of the VirusTotal API v3; no network.</summary>
public class VirusTotalClientTests
{
    private const string Report = """{"data":{"id":"x","attributes":{"last_analysis_stats":{"malicious":4,"suspicious":1,"undetected":60,"harmless":2,"timeout":1,"type-unsupported":5,"failure":0}}}}""";
    private const string Uploaded = """{"data":{"type":"analysis","id":"an-1"}}""";
    private const string Queued = """{"data":{"attributes":{"status":"queued","stats":{"malicious":0,"suspicious":0,"undetected":0,"harmless":0}}}}""";
    private const string Completed = """{"data":{"attributes":{"status":"completed","stats":{"malicious":0,"suspicious":0,"undetected":70,"harmless":0}}}}""";

    private sealed class Fake(params (HttpStatusCode Code, string Body)[] answers) : HttpMessageHandler
    {
        private int _next;
        public List<string> Requests { get; } = [];
        public string? Form { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add($"{request.Method} {request.RequestUri!.AbsolutePath}");
            if (request.Content is MultipartFormDataContent form) Form = form.Single().Headers.ContentDisposition!.ToString();
            var (code, body) = answers[_next++];
            return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, null, "application/json") });
        }
    }

    private static VirusTotalClient Client(Fake fake, TimeSpan delay = default) =>
        new(Path.Combine(TestHome.NewDir(), "cache.json"), "key", fake) { RequestDelay = delay, RateLimitBackoff = TimeSpan.Zero };

    private static string NewFile() => TestHome.File(TestHome.NewDir(), "a.exe", Guid.NewGuid().ToString());

    [Fact]
    public async Task A_known_file_is_read_from_its_report()
    {
        var fake = new Fake((HttpStatusCode.OK, Report));
        using var client = Client(fake);
        var file = NewFile();
        var result = await client.ScanFileAsync(file, "key", minDetectionsToFlag: 4);
        Assert.Equal((4, 67, true), (result.Positives, result.TotalScans, result.IsInfected));

        // The second scan comes from the cache, with the new threshold.
        Assert.False((await client.ScanFileAsync(file, "key", minDetectionsToFlag: 5)).IsInfected);
        Assert.Single(fake.Requests);
    }

    [Theory]
    [InlineData("Microsoft", "malicious", true)]
    [InlineData("kaspersky", "suspicious", true)]
    [InlineData("Zillya", "malicious", false)]
    [InlineData("Microsoft", "undetected", false)]
    public async Task One_detection_by_a_well_known_scanner_is_enough(string engine, string category, bool infected)
    {
        string report = $$"""{"data":{"attributes":{"last_analysis_stats":{"malicious":1,"undetected":60},"last_analysis_results":{"Other":null,"{{engine}}":{"category":"{{category}}","result":"x"} } } } }""";
        var cache = Path.Combine(TestHome.NewDir(), "cache.json");
        var file = NewFile();
        using (var client = new VirusTotalClient(cache, "key", new Fake((HttpStatusCode.OK, report))) { RequestDelay = default })
        {
            Assert.Equal(infected, (await client.ScanFileAsync(file, "key", minDetectionsToFlag: 3)).IsInfected);
            await client.SaveCacheAsync();
        }
        using var next = new VirusTotalClient(cache, "key", new Fake()); // after a restart, from the saved results
        await next.LoadCacheAsync();
        var again = await next.ScanFileAsync(file, "key", minDetectionsToFlag: 3);
        Assert.Equal((infected, infected), (again.IsInfected, again.TrustedEngine != null));
    }

    [Fact]
    public async Task An_unknown_file_is_uploaded_and_polled_until_the_analysis_is_complete()
    {
        var fake = new Fake((HttpStatusCode.NotFound, "{}"), (HttpStatusCode.OK, Uploaded), (HttpStatusCode.OK, Queued),
            (HttpStatusCode.BadGateway, ""), (HttpStatusCode.OK, Completed));
        using var client = Client(fake);
        var result = await client.ScanFileAsync(NewFile(), "key");
        Assert.Equal((0, 70, false), (result.Positives, result.TotalScans, result.IsInfected));
        Assert.Equal("POST /api/v3/files", fake.Requests[1]);
        Assert.Equal("form-data; name=\"file\"; filename=\"a.exe\"", fake.Form); // without the quotes the server for large files answers 400
        Assert.Equal("GET /api/v3/analyses/an-1", fake.Requests[4]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "API key", 1)]
    [InlineData(HttpStatusCode.Forbidden, "quota", 1)]
    [InlineData(HttpStatusCode.TooManyRequests, "rate limit", 2)] // tried twice
    public async Task A_refused_lookup_does_not_upload_the_file(HttpStatusCode code, string message, int requests)
    {
        var fake = new Fake((code, "{}"), (code, "{}"));
        using var client = Client(fake);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => client.ScanFileAsync(NewFile(), "key"));
        Assert.Contains(message, ex.Message);
        Assert.Equal(requests, fake.Requests.Count);
        Assert.DoesNotContain(fake.Requests, r => r.StartsWith("POST"));
    }

    [Fact]
    public async Task After_a_cancelled_wait_the_next_scan_still_runs()
    {
        var fake = new Fake((HttpStatusCode.OK, Report), (HttpStatusCode.OK, Report));
        using var client = Client(fake, delay: TimeSpan.FromSeconds(1));
        await client.ScanFileAsync(NewFile(), "key");

        using var cancel = new CancellationTokenSource(100);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ScanFileAsync(NewFile(), "key", ct: cancel.Token));
        await client.ScanFileAsync(NewFile(), "key").WaitAsync(TimeSpan.FromSeconds(10));
    }
}
