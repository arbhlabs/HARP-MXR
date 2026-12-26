using System.Text.Json;

namespace MixDock.Spotify;

/// <summary>2026-12-26 Spotify now playing as HARP Connect reports it (harp-connect.py GET /spotify/now): one track snapshot for the
/// HARP//MXR "now playing" card and its LIKE button.</summary>
public sealed record SpotifyNow(string State, string Title, string Artist, string Album, string ArtUrl, string Uri,
    long PosMs, long DurMs, bool CanLike, bool Liked, bool Shuffle, bool Smart, string Repeat)
{
    public bool Playing => State == "playing";
    /// <summary>The current item is a track that can be liked (podcasts, ads and local items cannot).</summary>
    public bool Likeable => CanLike && Uri.Contains(":track:", StringComparison.Ordinal);
}

/// <summary>2026-12-26 the track Spotify will play next (harp-connect.py GET /spotify/queue: items[0]; that list already leaves out the
/// currently playing track). Shown on the HARP//MXR card as UP NEXT.</summary>
public sealed record SpotifyNext(string Uri, string Title, string Artist);

/// <summary>Pure: parses the /spotify/now reply and decides what a LIKE tap does. Unit-tested (DspTests "spotify now playing").</summary>
public static class SpotifyNowParser
{
    /// <summary>Parses {"v":N,"age":s,"now":{...}} (harp-connect.py GET /spotify/now). False = not a HARP Connect reply.
    /// now stays null when the reply has no track object (nothing active).</summary>
    public static bool TryParse(string? json, out long version, out SpotifyNow? now)
    {
        version = 0; now = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("v", out var v) || v.ValueKind != JsonValueKind.Number) return false;
            version = v.TryGetInt64(out var n) ? n : 0;
            if (!root.TryGetProperty("now", out var e) || e.ValueKind != JsonValueKind.Object) return true;
            string S(string k) => e.TryGetProperty(k, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
            long L(string k)
            {
                if (!e.TryGetProperty(k, out var p) || p.ValueKind != JsonValueKind.Number) return 0;
                if (p.TryGetInt64(out var l)) return l;
                return p.TryGetDouble(out var d) && double.IsFinite(d) ? (long)d : 0;
            }
            bool B(string k) => e.TryGetProperty(k, out var p) && p.ValueKind == JsonValueKind.True;
            now = new SpotifyNow(S("state"), S("title"), S("artist"), S("album"), S("art"), S("uri"),
                Math.Max(0, L("pos_ms")), Math.Max(0, L("dur_ms")), B("can_like"), B("liked"), B("shuffle"), B("smart"), S("repeat"));
            return true;
        }
        catch (JsonException) { return false; }
    }

    /// <summary>Parses {"items":[{"uri","name","sub"(artist),"context","art"},...]} (harp-connect.py GET /spotify/queue). items[0] is the
    /// next track; next is null when the queue is empty. An item that is the current track is skipped (the queue should not hold it).
    /// False = not a queue reply (error page, bad JSON, no items array).</summary>
    public static bool TryParseQueue(string? json, string? currentUri, out SpotifyNext? next)
    {
        next = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array) return false;
            foreach (var it in items.EnumerateArray())
            {
                if (it.ValueKind != JsonValueKind.Object) continue;
                string S(string k) => it.TryGetProperty(k, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
                string uri = S("uri"), name = S("name");
                if (name.Length == 0) continue;
                if (currentUri is { Length: > 0 } && string.Equals(uri, currentUri, StringComparison.Ordinal)) continue;
                next = new SpotifyNext(uri, name, S("sub"));
                return true;
            }
            return true;
        }
        catch (JsonException) { return false; }
    }

    /// <summary>What a LIKE tap sends to harp-connect POST /spotify/cmd {"do":"like","on":...}: true = like, false = unlike,
    /// null = nothing to like (idle, no track, podcast / ad, or Spotify says can_like is off).</summary>
    public static bool? ToggleTarget(SpotifyNow? now) => now != null && now.Likeable ? !now.Liked : null;
}
