using System.Net.Http.Json;
using System.Text.Json;

namespace BeatLedger
{
    /// <summary>
    /// HTTP client for the Reflux core API
    /// </summary>
    public sealed class ApiClient : IDisposable
    {
        internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
        readonly HttpClient http;

        public ApiClient(string host, int port, string apiKey)
        {
            http = new HttpClient
            {
                BaseAddress = new Uri($"http://{host}:{port}/"),
                Timeout = TimeSpan.FromSeconds(10),
            };
            if (!string.IsNullOrEmpty(apiKey))
            {
                http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
            }
        }

        public string BaseAddress => http.BaseAddress.ToString();

        public Task<StatusDto> GetStatusAsync(CancellationToken ct = default) => Get<StatusDto>("api/status", ct);
        public Task<List<SongDto>> GetSongsAsync(CancellationToken ct = default) => Get<List<SongDto>>("api/songs", ct);
        public Task<List<ChartDto>> GetChartsAsync(CancellationToken ct = default) => Get<List<ChartDto>>("api/charts", ct);
        public Task<List<ScoreDto>> GetScoresAsync(CancellationToken ct = default) => Get<List<ScoreDto>>("api/scores", ct);
        public Task<List<RivalDto>> GetRivalsAsync(CancellationToken ct = default) => Get<List<RivalDto>>("api/rivals", ct);
        public Task<List<RivalScoreDto>> GetRivalScoresAsync(CancellationToken ct = default) => Get<List<RivalScoreDto>>("api/rivals/scores", ct);
        /// <param name="since">Only plays after this time (UTC), all when null</param>
        public Task<List<PlayDto>> GetPlaysAsync(DateTime? since, CancellationToken ct = default) =>
            Get<List<PlayDto>>("api/plays?limit=100000" + (since.HasValue ? "&since=" + Uri.EscapeDataString(since.Value.ToString("o")) : ""), ct);
        public Task<MastersResponse> GetMastersAsync(CancellationToken ct = default) => Get<MastersResponse>("api/masters", ct);
        public Task<List<ClearRateDto>> GetClearRatesAsync(CancellationToken ct = default) => Get<List<ClearRateDto>>("api/clearrates", ct);
        public Task<FavoritesDto> GetFavoritesAsync(CancellationToken ct = default) => Get<FavoritesDto>("api/favorites", ct);

        /// <summary>Any GET ("api/..."), for the plugins: the body as text / bytes, HttpRequestException for an error status</summary>
        public async Task<string> GetStringAsync(string path, CancellationToken ct = default)
        {
            using var res = await http.GetAsync(path, ct);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadAsStringAsync(ct);
        }

        public async Task<byte[]> GetBytesAsync(string path, CancellationToken ct = default)
        {
            using var res = await http.GetAsync(path, ct);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadAsByteArrayAsync(ct);
        }

        public Task<CoreSettingsResponse> GetSettingsAsync(CancellationToken ct = default) => Get<CoreSettingsResponse>("api/settings", ct);

        public async Task<CoreSettingsResponse> PutSettingsAsync(CoreSettingsValues values, CancellationToken ct = default)
        {
            using var res = await http.PutAsJsonAsync("api/settings", values, JsonOptions, ct);
            if (!res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadAsStringAsync(ct);
                throw new HttpRequestException($"{(int)res.StatusCode} {body}");
            }
            return await res.Content.ReadFromJsonAsync<CoreSettingsResponse>(JsonOptions, ct);
        }

        public async Task RequestRetryAsync(CancellationToken ct = default)
        {
            using var res = await http.PostAsync("api/attach/retry", new ByteArrayContent(Array.Empty<byte>()), ct);
            res.EnsureSuccessStatusCode();
        }

        public Task<List<ScreenshotDto>> GetScreenshotsAsync(CancellationToken ct = default) => Get<List<ScreenshotDto>>("api/screenshots", ct);

        /// <summary>The image of a play, (null, null) when the core has none</summary>
        public async Task<(byte[] bytes, string contentType)> GetScreenshotAsync(string key, CancellationToken ct = default)
        {
            using var res = await http.GetAsync("api/screenshot?key=" + Uri.EscapeDataString(key), ct);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) { return (null, null); }
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadAsByteArrayAsync(ct), res.Content.Headers.ContentType?.MediaType);
        }

        /// <summary>Delete the image of a play on the game PC. False when the core had none</summary>
        public async Task<bool> DeleteScreenshotAsync(string key, CancellationToken ct = default)
        {
            using var res = await http.DeleteAsync("api/screenshot?key=" + Uri.EscapeDataString(key), ct);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) { return false; }
            if (!res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadAsStringAsync(ct);
                throw new HttpRequestException($"{(int)res.StatusCode} {body}");
            }
            return true;
        }

        /// <summary>
        /// Keep the image of a play that waits in the game PC's pending folder (the kinds of result Reflux API Manager doesn't keep
        /// wait there for a while). False when it isn't there (expired, never taken, or a core without pending images)
        /// </summary>
        public async Task<bool> KeepScreenshotAsync(string key, CancellationToken ct = default)
        {
            using var res = await http.PostAsync("api/screenshot/keep?key=" + Uri.EscapeDataString(key), new ByteArrayContent(Array.Empty<byte>()), ct);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) { return false; }
            if (!res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadAsStringAsync(ct);
                throw new HttpRequestException($"{(int)res.StatusCode} {body}");
            }
            return true;
        }

        async Task<T> Get<T>(string path, CancellationToken ct)
        {
            using var res = await http.GetAsync(path, ct);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        }

        public void Dispose() => http.Dispose();
    }
}
