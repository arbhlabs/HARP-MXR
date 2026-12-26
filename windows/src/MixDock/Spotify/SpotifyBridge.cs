using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MixDock.Spotify;

/// <summary>2026-12-26 HARP//MXR ↔ HARP Connect (harp-connect.py on the Server, 127.0.0.1:8823, header X-Harp: 1): reads what Spotify
/// plays and whether it is liked (GET /spotify/now, a long poll on v) and likes / unlikes the current track (POST /spotify/cmd
/// {"do":"like","on":...}). Optional: with no HARP Connect (a Windows PC without HARP Server) the card just stays hidden.
/// One background task, nothing blocks the UI thread; art is downloaded once per URL into the temp dir.</summary>
public sealed class SpotifyBridge : IDisposable
{
    public const string DefaultBase = "http://127.0.0.1:8823";
    private readonly HttpClient _http;
    private readonly string _base;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _gate = new();
    private volatile SpotifyNow? _now;
    private volatile SpotifyNext? _next;
    private volatile string _artFile = "";
    private string _artUrl = "";
    private long _version = -1;
    private volatile bool _reachable;
    private Task? _loop;
    private bool _disposed;

    public SpotifyBridge(string? baseUrl = null)
    {
        var b = (baseUrl ?? Environment.GetEnvironmentVariable("HARP_CONNECT_API") ?? DefaultBase).Trim().TrimEnd('/');
        _base = b.Length > 0 ? b : DefaultBase;
        _http = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(2), UseProxy = false, PooledConnectionLifetime = TimeSpan.FromMinutes(10) })
        { Timeout = TimeSpan.FromSeconds(32) };
        _http.DefaultRequestHeaders.Add("X-Harp", "1");
    }

    /// <summary>Latest known track (null = nothing playing / not signed in / never answered).</summary>
    public SpotifyNow? Now => _now;
    /// <summary>The track after the current one from the Spotify queue (GET /spotify/queue every 2.5 s while something plays); null = nothing queued.</summary>
    public SpotifyNext? Next => _next;
    public bool Reachable => _reachable;
    /// <summary>Local file of the current album art, or "" when there is none yet. May arrive after Now (a download in flight).</summary>
    public string ArtFile => _artFile;
    /// <summary>Raised on a background thread when Now or the art file changed. Marshal to the UI thread.</summary>
    public event Action? Changed;

    public void Start()
    {
        if (_loop != null || _disposed) return;
        _loop = Task.Run(() => LoopAsync(_cts.Token));
        _ = Task.Run(() => QueueLoopAsync(_cts.Token));
    }

    /// <summary>2026-12-26 UP NEXT: a small separate loop (the /spotify/now long poll can wait 25 s) refreshes the next track while
    /// something plays or is paused. Silent when HARP Connect is absent; clears the line when nothing plays.</summary>
    private async Task QueueLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(2500, ct).ConfigureAwait(false); } catch (OperationCanceledException) { return; }
            var now = _now;
            if (!_reachable || now == null || now.Title.Length == 0 || now.State is not ("playing" or "paused"))
            {
                if (_next != null) { _next = null; Changed?.Invoke(); }
                continue;
            }
            try
            {
                using var t = CancellationTokenSource.CreateLinkedTokenSource(ct);
                t.CancelAfter(4000);
                using var resp = await _http.GetAsync($"{_base}/spotify/queue", t.Token).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) continue;
                var body = await resp.Content.ReadAsStringAsync(t.Token).ConfigureAwait(false);
                if (!SpotifyNowParser.TryParseQueue(body, now.Uri, out var next)) continue;
                if (!Equals(_next, next)) { _next = next; Changed?.Invoke(); }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or OperationCanceledException) { /* offline: keep the last line */ }
        }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        int down = 0;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                // v=-1 first: answers at once (an old v would sit in the 25 s long poll)
                long v = _version;
                using var resp = await _http.GetAsync($"{_base}/spotify/now?v={(v < 0 ? -1 : v)}", ct).ConfigureAwait(false);
                var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode || !SpotifyNowParser.TryParse(body, out var nv, out var now))
                {
                    if (++down == 1) Log.Write($"spotify: unusable answer from HARP Connect (http {(int)resp.StatusCode})");
                    await Task.Delay(2000, ct).ConfigureAwait(false);
                    continue;
                }
                _version = nv; down = 0;
                if (!_reachable) { _reachable = true; Log.Write("spotify: HARP Connect answered"); }
                bool changed;
                lock (_gate)
                {
                    changed = !Equals(_now, now);
                    _now = now;
                    if (EnsureArt(now)) changed = true;
                }
                if (changed) Changed?.Invoke();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or OperationCanceledException)
            {
                if (!_reachable || down == 0) Log.Write("spotify: HARP Connect not reachable (" + (ex is TaskCanceledException ? "timeout" : ex.Message) + ")");
                if (_reachable) { _reachable = false; _now = null; _next = null; Changed?.Invoke(); }
                down++;
                try { await Task.Delay(down < 4 ? 3000 : 20000, ct).ConfigureAwait(false); } catch (OperationCanceledException) { return; }
            }
        }
    }

    /// <summary>True when the card state changed (art file known now / changed). Starts one download when the URL is new. Call under _gate.</summary>
    private bool EnsureArt(SpotifyNow? now)
    {
        var url = now?.ArtUrl ?? "";
        if (url == _artUrl) return false;
        _artUrl = url; _artFile = "";
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return true;
        string dir = Path.Combine(Path.GetTempPath(), "HARP-MXR", "art");
        string file = Path.Combine(dir, Hash(url) + ".img");
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length > 4096) { _artFile = file; return true; }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        _ = Task.Run(async () =>
        {
            try
            {
                using var r = await _http.GetAsync(url, _cts.Token).ConfigureAwait(false);
                if (!r.IsSuccessStatusCode) return;
                var bytes = await r.Content.ReadAsByteArrayAsync(_cts.Token).ConfigureAwait(false);
                if (bytes.Length < 128) return;
                Directory.CreateDirectory(dir);
                var tmp = file + ".tmp";
                File.WriteAllBytes(tmp, bytes);
                File.Move(tmp, file, true);
                if (_artUrl == url && !_cts.IsCancellationRequested) { _artFile = file; Changed?.Invoke(); }
            }
            catch (Exception) { /* offline / cancelled: the placeholder tile stays */ }
        });
        return false;
    }

    private static string Hash(string s)
    {
        var h = SHA1.HashData(Encoding.UTF8.GetBytes(s));
        return Convert.ToHexString(h, 0, 8).ToLowerInvariant();
    }

    /// <summary>Like (on=true) or unlike (on=false) the current track. Returns (ok, liked). Logs the outcome once.</summary>
    public async Task<(bool Ok, bool Liked)> SetLikedAsync(bool on)
    {
        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(new Dictionary<string, object> { ["do"] = "like", ["on"] = on }), Encoding.UTF8, "application/json");
            using var resp = await _http.PostAsync(_base + "/spotify/cmd", content).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            bool ok = false;
            try { using var d = JsonDocument.Parse(body); ok = d.RootElement.TryGetProperty("ok", out var p) && p.ValueKind == JsonValueKind.True; } catch (JsonException) { }
            if (!ok)
            {
                var err = body.Length > 120 ? body[..120] : body;
                Log.Write($"spotify: like {(on ? "on" : "off")} failed: http {(int)resp.StatusCode} {err}");
                return (false, _now?.Liked ?? false);
            }
            Log.Write($"spotify: like {(on ? "on" : "off")} ok");
            lock (_gate) { if (_now != null) _now = _now with { Liked = on }; }
            Changed?.Invoke();
            return (true, on);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            Log.Write("spotify: like failed: " + ex.Message);
            return (false, _now?.Liked ?? false);
        }
    }

    /// <summary>Toggle the current track's like: like when not liked, remove from Liked Songs when liked.</summary>
    public async Task<(bool Ok, bool Liked)> ToggleLikeAsync()
    {
        var now = _now;
        var target = SpotifyNowParser.ToggleTarget(now);
        if (target == null) { Log.Write("spotify: like skipped (nothing to like)"); return (false, now?.Liked ?? false); }
        return await SetLikedAsync(target.Value).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _cts.Cancel(); } catch { }
        try { _http.Dispose(); } catch { }
    }
}
