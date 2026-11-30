using System.Text.Json;

namespace MixDock.Linux;

/// <summary>One MPRIS player on the session bus.</summary>
public sealed record MprisPlayer(string BusName, int Pid, bool Playing, string Title, string Artist, string Album, double LengthSec)
{
    /// <summary>"chromium.instance123", "mpv", "spotify"</summary>
    public string AppId => BusName.StartsWith(Mpris.Prefix, StringComparison.Ordinal) ? BusName[Mpris.Prefix.Length..] : BusName;
}

/// <summary>What we know about the stream a deck holds, for matching it to a player.</summary>
public sealed record StreamTarget(int ProcessId, string Binary, string AppName, string MediaName, string Name);

/// <summary>MPRIS over D-Bus by shelling out to `busctl --user` (present on every systemd box, no NuGet dependency, no native binding to keep alive on the
/// Windows build or tests; calls are rare: pause/resume and a slow poll). Parsing and matching are pure and unit-tested.</summary>
public static class Mpris
{
    public const string Prefix = "org.mpris.MediaPlayer2.";
    public const string Path = "/org/mpris/MediaPlayer2";
    public static string Busctl = "busctl";

    /// <summary>Bus names (and owner pid, 0 when unknown) of `busctl --user list --no-legend` lines that are MPRIS players.</summary>
    public static List<(string Bus, int Pid)> ParseList(string text)
    {
        var l = new List<(string, int)>();
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (f.Length == 0 || !f[0].StartsWith(Prefix, StringComparison.Ordinal)) continue;
            int pid = 0; if (f.Length > 1) int.TryParse(f[1], out pid);
            l.Add((f[0], pid));
        }
        return l;
    }

    static IEnumerable<string> Strings(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.String) yield return e.GetString() ?? "";
        else if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) foreach (var s in Strings(x)) yield return s;
    }
    static JsonElement? Data(JsonElement variant) => variant.ValueKind == JsonValueKind.Object && variant.TryGetProperty("data", out var d) ? d : null;
    static JsonElement? Dict(JsonElement variant)
    {
        var d = Data(variant);
        if (d is { ValueKind: JsonValueKind.Array } a && a.GetArrayLength() > 0 && a[0].ValueKind == JsonValueKind.Object) return a[0];
        return d is { ValueKind: JsonValueKind.Object } o ? o : null;
    }

    /// <summary>Parse `busctl --json=short call ... Properties GetAll s org.mpris.MediaPlayer2.Player`.</summary>
    public static MprisPlayer? ParseGetAll(string bus, int pid, string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (Dict(doc.RootElement) is not { } props) return null;
            string status = props.TryGetProperty("PlaybackStatus", out var ps) && Data(ps) is { } pd ? Strings(pd).FirstOrDefault() ?? "" : "";
            string title = "", artist = "", album = ""; double len = 0;
            if (props.TryGetProperty("Metadata", out var md) && Dict(md) is { } m)
            {
                if (m.TryGetProperty("xesam:title", out var t) && Data(t) is { } td) title = Strings(td).FirstOrDefault() ?? "";
                if (m.TryGetProperty("xesam:artist", out var a) && Data(a) is { } ad) artist = string.Join(", ", Strings(ad));
                if (m.TryGetProperty("xesam:album", out var al) && Data(al) is { } ald) album = Strings(ald).FirstOrDefault() ?? "";
                if (m.TryGetProperty("mpris:length", out var l) && Data(l) is { ValueKind: JsonValueKind.Number } ld && ld.TryGetInt64(out long us)) len = us / 1e6;
            }
            return new MprisPlayer(bus, pid, status == "Playing", title, artist, album, len);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return null; }
    }

    /// <summary>Parse `busctl --json=short get-property ... Position` (microseconds) to seconds.</summary>
    public static double? ParsePosition(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return Data(doc.RootElement) is { ValueKind: JsonValueKind.Number } d && d.TryGetInt64(out long us) ? us / 1e6 : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Best player for a stream, or -1. Same process family (the player's pid is the stream process or one of its ancestors, or the reverse)
    /// beats a name match; among equals, a player whose state the command changes wins, then one whose title equals the stream's media name.</summary>
    public static int Pick(IReadOnlyList<MprisPlayer> players, StreamTarget target, IReadOnlyCollection<int> streamAncestors, Func<int, IReadOnlyCollection<int>> ancestorsOf, bool wantPause)
    {
        int best = -1, bestKey = 0;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i]; int score = 0;
            if (p.Pid > 0 && (streamAncestors.Contains(p.Pid) || ancestorsOf(p.Pid).Contains(target.ProcessId))) score += 100;
            int ns = Math.Max(MixDock.Platform.MediaSessionMatch.Score(p.AppId, System.IO.Path.GetFileName(target.Binary)),
                     Math.Max(MixDock.Platform.MediaSessionMatch.Score(p.AppId, target.AppName), MixDock.Platform.MediaSessionMatch.Score(p.AppId, target.Name)));
            score += ns * 10;
            if (score == 0) continue;
            if (target.MediaName.Length > 1 && p.Title.Length > 0 && (target.MediaName.Contains(p.Title, StringComparison.OrdinalIgnoreCase) || p.Title.Contains(target.MediaName, StringComparison.OrdinalIgnoreCase))) score += 5;
            int key = score * 2 + (p.Playing == wantPause ? 1 : 0);
            if (key > bestKey) { bestKey = key; best = i; }
        }
        return best;
    }

    // ---- live calls
    public static List<MprisPlayer> List()
    {
        var r = Tool.Run(Busctl, new[] { "--user", "--no-legend", "--no-pager", "list" }, 3000);
        if (!r.Ok) return new();
        var l = new List<MprisPlayer>();
        foreach (var (bus, pid) in ParseList(r.Out))
        {
            var g = Tool.Run(Busctl, new[] { "--user", "--json=short", "call", bus, Path, "org.freedesktop.DBus.Properties", "GetAll", "s", "org.mpris.MediaPlayer2.Player" }, 2500);
            if (g.Ok && ParseGetAll(bus, pid, g.Out) is { } p) l.Add(p);
        }
        return l;
    }
    public static bool Call(string bus, string method)
        => Tool.Run(Busctl, new[] { "--user", "call", bus, Path, "org.mpris.MediaPlayer2.Player", method }, 2500).Ok;
    public static double? Position(string bus)
    {
        var r = Tool.Run(Busctl, new[] { "--user", "--json=short", "get-property", bus, Path, "org.mpris.MediaPlayer2.Player", "Position" }, 2000);
        return r.Ok ? ParsePosition(r.Out) : null;
    }
}
