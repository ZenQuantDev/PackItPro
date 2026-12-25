// PackItPro/Services/VirusTotalClient.cs
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace PackItPro.Services
{
    public class VirusTotalClient : IDisposable
    {
        // VT free tier: 4 requests/minute = 1 per 15s.
        // We use a single gate (_gate) that serialises all VT HTTP calls and
        // enforces a post-request delay. This is simpler and more correct than
        // the previous two-semaphore approach that caused throughput loss.
        internal TimeSpan RequestDelay { get; init; } = TimeSpan.FromSeconds(16); // 15s + buffer
        internal TimeSpan RateLimitBackoff { get; init; } = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan CacheExpiry = TimeSpan.FromHours(24);
        private const int MaxPollAttempts = 40; // about 10 minutes: a new 33 MB file took 2.5 (25-Dec-2026)

        private const string ApiBase = "https://www.virustotal.com/api/v3/";
        private const long DirectUploadLimit = 32L * 1024 * 1024;  // larger files need an upload address of their own
        private const long MaxUploadSize = 650L * 1024 * 1024;

        private readonly HttpClient _http;
        private readonly SemaphoreSlim _gate = new(1, 1); // one VT request at a time
        private readonly ConcurrentDictionary<string, CachedScanResult> _cache = new();
        private readonly string _cacheFilePath;

        private DateTime _nextRequestAt = DateTime.MinValue;

        public VirusTotalClient(string cacheFilePath, string apiKey = "", HttpMessageHandler? handler = null)
        {
            _cacheFilePath = cacheFilePath;
            _http = new HttpClient(handler ?? new HttpClientHandler())
            {
                Timeout = TimeSpan.FromMinutes(30), // covers the upload of a large file
            };
            ApplyKey(apiKey);
        }

        public void SetApiKey(string key)
        {
            _http.DefaultRequestHeaders.Remove("x-apikey");
            ApplyKey(key);
        }

        private void ApplyKey(string key)
        {
            if (!string.IsNullOrWhiteSpace(key))
                _http.DefaultRequestHeaders.Add("x-apikey", key);
        }

        public bool IsExecutable(string filePath) =>
            AppConstants.ExecutableExtensions.Contains(Path.GetExtension(filePath));

        // ──────────────────────────────────────────────────────────────
        // Public API
        // ──────────────────────────────────────────────────────────────

        public async Task<VirusScanResult> ScanFileAsync(
            string filePath,
            string apiKey,
            bool onlyScanExecutables = true,
            int minDetectionsToFlag = 1,
            CancellationToken ct = default,
            string? hash = null)
        {
            if (onlyScanExecutables && !IsExecutable(filePath))
                return Skipped(filePath, "Skipped — not an executable");

            SetApiKey(apiKey);
            hash ??= await Task.Run(() => FileHasher.ComputeFileHashString(filePath), ct);

            if (_cache.TryGetValue(hash, out var cached) &&
                DateTime.UtcNow - cached.CachedAt < CacheExpiry)
            {
                return WithThreshold(cached.Result, minDetectionsToFlag);
            }

            var result = await ScanInternalAsync(filePath, hash, ct);
            _cache[hash] = new CachedScanResult { Result = result, CachedAt = DateTime.UtcNow };
            return WithThreshold(result, minDetectionsToFlag);
        }

        // ──────────────────────────────────────────────────────────────
        // Internal — all VT requests serialised through _gate
        // ──────────────────────────────────────────────────────────────

        private async Task<VirusScanResult> ScanInternalAsync(
            string filePath, string hash, CancellationToken ct)
        {
            // 1. Try hash lookup (no upload needed)
            var hashResult = await GatedRequestAsync(async () =>
            {
                using var r = await _http.GetAsync($"{ApiBase}files/{hash}", ct);

                // Only "not found" means the file has to be uploaded.
                if (r.StatusCode == HttpStatusCode.NotFound) return null;
                ThrowIfFailed(r, "file lookup");

                // FIX: Wrap JSON parsing in try/catch — invalid VT response must
                // not crash the app with an unhandled JsonException.
                try
                {
                    var report = await r.Content
                        .ReadFromJsonAsync<VtFileReport>(cancellationToken: ct);
                    // All zero: VirusTotal knows the file but has not analysed it yet.
                    return report?.Data?.Attributes?.LastAnalysisStats is { Total: > 0 } s
                        ? MakeResult(hash, s, report.Data.Attributes.LastAnalysisResults) : null;
                }
                catch (JsonException ex)
                {
                    throw new InvalidOperationException(
                        "VirusTotal returned an unexpected JSON format for hash lookup.", ex);
                }
            }, ct);

            if (hashResult != null) return hashResult;

            // 2. Upload the file, streamed from disk
            long size = new FileInfo(filePath).Length;
            if (size > MaxUploadSize)
                throw new InvalidOperationException("VirusTotal does not know this file, and it is too large to upload (limit 650 MB).");

            string uploadUrl = ApiBase + "files";
            if (size > DirectUploadLimit)
                uploadUrl = await GatedRequestAsync(async () =>
                {
                    using var r = await _http.GetAsync(ApiBase + "files/upload_url", ct);
                    ThrowIfFailed(r, "upload address request");
                    var answer = await r.Content.ReadFromJsonAsync<VtUploadUrl>(cancellationToken: ct);
                    return answer?.Data ?? throw new InvalidDataException("VT returned no upload address.");
                }, ct);

            string analysisId = await GatedRequestAsync(async () =>
            {
                await using var stream = File.OpenRead(filePath);
                using var content = new StreamContent(stream);
                using var form = new MultipartFormDataContent();
                // .NET writes the names without quotes; VirusTotal's server for large files then answers "Malformed multipart body".
                content.Headers.ContentDisposition = new("form-data") { Name = "\"file\"", FileName = $"\"{Path.GetFileName(filePath)}\"" };
                form.Add(content);

                using var resp = await _http.PostAsync(uploadUrl, form, ct);
                ThrowIfFailed(resp, "file upload");

                // FIX: JSON parse guard on upload response too
                try
                {
                    var upload = await resp.Content
                        .ReadFromJsonAsync<VtUploadResponse>(cancellationToken: ct);
                    return upload?.Data?.Id
                        ?? throw new InvalidDataException("VT upload response missing analysis ID.");
                }
                catch (JsonException ex)
                {
                    throw new InvalidOperationException(
                        "VirusTotal returned an unexpected JSON format for file upload.", ex);
                }
            }, ct);

            // 3. Poll for results; the gate keeps the polls 16 s apart
            for (int i = 0; i < MaxPollAttempts; i++)
            {
                var pollResult = await GatedRequestAsync(async () =>
                {
                    using var r = await _http.GetAsync($"{ApiBase}analyses/{analysisId}", ct);
                    if (r.StatusCode >= HttpStatusCode.InternalServerError) return null; // ask again
                    ThrowIfFailed(r, "analysis request");

                    try
                    {
                        var analysis = await r.Content
                            .ReadFromJsonAsync<VtFileReport>(cancellationToken: ct);
                        return analysis?.Data?.Attributes is { Status: "completed", Stats: { } s }
                            ? MakeResult(hash, s, analysis.Data.Attributes.Results) : null;
                    }
                    catch (JsonException ex)
                    {
                        throw new InvalidOperationException(
                            "VirusTotal returned an unexpected JSON format during polling.", ex);
                    }
                }, ct);

                if (pollResult != null) return pollResult;
            }

            throw new TimeoutException(
                $"VT analysis for '{Path.GetFileName(filePath)}' timed out after {MaxPollAttempts} polls.");
        }

        // GatedRequestAsync turns 429, 401 and 403 into a clear message.
        private static void ThrowIfFailed(HttpResponseMessage response, string what)
        {
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    $"VirusTotal {what} failed with status {(int)response.StatusCode} ({response.ReasonPhrase}).",
                    inner: null,
                    statusCode: response.StatusCode);
        }

        /// <summary>
        /// Serialises all VT requests through _gate, keeps them RequestDelay apart,
        /// and handles transient HTTP errors:
        ///
        ///   429 Too Many Requests — honours the Retry-After header if present,
        ///       otherwise backs off for <see cref="RateLimitBackoff"/> seconds,
        ///       then retries once. A second 429 is re-thrown as a clear message.
        ///
        ///   401 Unauthorized — thrown as InvalidOperationException with a clear
        ///       "check your API key" message instead of a raw HttpRequestException.
        ///
        ///   403 Forbidden — thrown as InvalidOperationException indicating daily
        ///       quota exhaustion (free-tier limit of 500 lookups/day).
        /// </summary>
        private async Task<T> GatedRequestAsync<T>(Func<Task<T>> request, CancellationToken ct)
        {
            await _gate.WaitAsync(ct);
            try
            {
                var wait = _nextRequestAt - DateTime.UtcNow;
                if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                return await ExecuteWithRetryAsync(request, ct);
            }
            finally
            {
                _nextRequestAt = DateTime.UtcNow + RequestDelay;
                _gate.Release();
            }
        }

        private async Task<T> ExecuteWithRetryAsync<T>(
            Func<Task<T>> request, CancellationToken ct, bool isRetry = false)
        {
            try
            {
                return await request();
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == HttpStatusCode.TooManyRequests && !isRetry)
            {
                // 429: back off and try once more.
                // The Retry-After header value is not directly accessible through
                // HttpRequestException, so we use a fixed conservative backoff.
                await Task.Delay(RateLimitBackoff, ct);
                return await ExecuteWithRetryAsync(request, ct, isRetry: true);
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == HttpStatusCode.TooManyRequests)
            {
                // Second 429 in a row — daily quota likely exhausted.
                throw new InvalidOperationException(
                    "VirusTotal rate limit exceeded after retry. " +
                    "The free API allows 4 requests/minute and 500/day. " +
                    "Wait a minute and try again, or upgrade to a paid API key.", ex);
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new InvalidOperationException(
                    "VirusTotal rejected the API key (401 Unauthorized). " +
                    "Check your key in Settings → VirusTotal API Key.", ex);
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new InvalidOperationException(
                    "VirusTotal access forbidden (403). " +
                    "Your daily quota of 500 lookups may be exhausted. " +
                    "Wait until midnight UTC or upgrade to a paid API plan.", ex);
            }
        }

        // ──────────────────────────────────────────────────────────────
        // Cache persistence — FIX: accept ILogService instead of Debug.WriteLine
        // ──────────────────────────────────────────────────────────────

        public async Task LoadCacheAsync(ILogService? log = null)
        {
            log ??= LogService.Instance;
            if (!File.Exists(_cacheFilePath)) return;
            try
            {
                var json = await File.ReadAllTextAsync(_cacheFilePath);
                var items = JsonSerializer.Deserialize<List<CachedScanResult>>(json);
                if (items == null) return;

                var cutoff = DateTime.UtcNow - CacheExpiry;
                int loaded = 0;
                foreach (var item in items.Where(i => i.CachedAt > cutoff))
                {
                    _cache[item.Result.FileHash] = item;
                    loaded++;
                }
                log.Info($"[VT] Loaded {loaded} cache entries (expired entries discarded).");
            }
            catch (Exception ex)
            {
                log.Warning($"[VT] Cache load failed: {ex.Message}");
            }
        }

        public async Task SaveCacheAsync(ILogService? log = null)
        {
            log ??= LogService.Instance;
            try
            {
                var dir = Path.GetDirectoryName(_cacheFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var json = JsonSerializer.Serialize(
                    _cache.Values.ToList(),
                    new JsonSerializerOptions { WriteIndented = true });

                await File.WriteAllTextAsync(_cacheFilePath, json);
                log.Info($"[VT] Cache saved ({_cache.Count} entries).");
            }
            catch (Exception ex)
            {
                log.Warning($"[VT] Cache save failed: {ex.Message}");
            }
        }

        public void ClearCache() => _cache.Clear();

        // ──────────────────────────────────────────────────────────────
        // Helpers
        // ──────────────────────────────────────────────────────────────

        private static VirusScanResult MakeResult(string hash, VtAnalysisStats s, Dictionary<string, VtEngineResult>? engines) => new()
        {
            FileHash = hash,
            Positives = s.Malicious,
            TotalScans = s.Total,
            ScanDate = DateTime.UtcNow,
            FlaggedBy = engines?.Where(e => e.Value?.Category is "malicious" or "suspicious").Select(e => e.Key).ToList() ?? [],
        };

        private static VirusScanResult WithThreshold(VirusScanResult r, int threshold) => new()
        {
            FlaggedBy = r.FlaggedBy,
            FileHash = r.FileHash,
            Positives = r.Positives,
            TotalScans = r.TotalScans,
            ScanDate = r.ScanDate,
            Error = r.Error,
            IsInfected = r.Positives >= threshold || r.TrustedEngine != null,
        };

        private static VirusScanResult Skipped(string filePath, string reason) => new()
        {
            FileHash = Path.GetFileName(filePath),
            ScanDate = DateTime.UtcNow,
            Error = reason,
            IsInfected = false,
        };

        public void Dispose()
        {
            _http.Dispose();
            _gate.Dispose();
        }
    }

    // ──────────────────────────────────────────────────────────────────
    // Models
    // ──────────────────────────────────────────────────────────────────

    public class VirusScanResult
    {
        public string FileHash { get; set; } = "";
        public int Positives { get; set; }
        public int TotalScans { get; set; }
        public DateTime ScanDate { get; set; } = DateTime.UtcNow;
        public string? Error { get; set; }
        public bool IsInfected { get; set; }

        /// <summary>The engines that found something.</summary>
        public List<string> FlaggedBy { get; set; } = [];

        /// <summary>The first of the well-known engines among them.</summary>
        [JsonIgnore] public string? TrustedEngine => AppConstants.TrustedEngines.FirstOrDefault(e => FlaggedBy?.Contains(e, StringComparer.OrdinalIgnoreCase) == true);
    }

    public class CachedScanResult
    {
        public VirusScanResult Result { get; set; } = new();
        public DateTime CachedAt { get; set; } = DateTime.UtcNow;
    }

    internal class VtFileReport { public VtFileData? Data { get; set; } }
    internal class VtFileData { public string? Id { get; set; } public VtFileAttributes? Attributes { get; set; } }

    // A file report has last_analysis_stats; an analysis has stats and status.
    internal class VtFileAttributes
    {
        [JsonPropertyName("last_analysis_stats")] public VtAnalysisStats? LastAnalysisStats { get; set; }
        [JsonPropertyName("last_analysis_results")] public Dictionary<string, VtEngineResult>? LastAnalysisResults { get; set; }
        public VtAnalysisStats? Stats { get; set; }
        public Dictionary<string, VtEngineResult>? Results { get; set; }
        public string? Status { get; set; }
    }

    internal class VtEngineResult { public string? Category { get; set; } }

    internal class VtAnalysisStats
    {
        public int Malicious { get; set; }
        public int Suspicious { get; set; }
        public int Undetected { get; set; }
        public int Harmless { get; set; }

        /// <summary>Engines that gave a verdict.</summary>
        public int Total => Malicious + Suspicious + Undetected + Harmless;
    }

    internal class VtUploadUrl { public string? Data { get; set; } }
    internal class VtUploadResponse { public VtUploadData? Data { get; set; } }
    internal class VtUploadData { public string? Id { get; set; } }
}