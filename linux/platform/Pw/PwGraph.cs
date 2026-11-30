using System.Text.Json;

namespace MixDock.Linux;

public sealed record PwNode(int Id, string Name, string Description, string Nick, string MediaClass, string AppName, string MediaName,
    int ProcessId, string Binary, string State, long Serial, IReadOnlyDictionary<string, string> Props)
{
    public bool IsSink => MediaClass == "Audio/Sink";
    public bool IsOutputStream => MediaClass == "Stream/Output/Audio";
    public string Friendly => !string.IsNullOrWhiteSpace(Description) ? Description : !string.IsNullOrWhiteSpace(Nick) ? Nick : Name;
    public bool Running => State == "running";
}
public sealed record PwLink(int Id, int OutNode, int InNode, string State);

/// <summary>One pw-dump snapshot: nodes, links, the "default" metadata (per-stream target.object, default sink).</summary>
public sealed class PwGraph
{
    public IReadOnlyList<PwNode> Nodes { get; init; } = Array.Empty<PwNode>();
    public IReadOnlyList<PwLink> Links { get; init; } = Array.Empty<PwLink>();
    /// <summary>subject node id -> target.object (node.name or serial text) from the default metadata.</summary>
    public IReadOnlyDictionary<int, string> Targets { get; init; } = new Dictionary<int, string>();
    public string? DefaultSink { get; init; }
    public static readonly PwGraph Empty = new();

    public PwNode? ById(int id) => Nodes.FirstOrDefault(n => n.Id == id);
    public PwNode? BySerial(long serial) => serial > 0 ? Nodes.FirstOrDefault(n => n.Serial == serial) : null;
    public PwNode? SinkByName(string name) => Nodes.FirstOrDefault(n => n.IsSink && n.Name == name);
    public IEnumerable<PwNode> Sinks => Nodes.Where(n => n.IsSink);
    public IEnumerable<PwNode> Streams => Nodes.Where(n => n.IsOutputStream);
    /// <summary>Sink node a stream is linked to (first link into a sink), or null.</summary>
    public PwNode? LinkedSink(int streamId)
    {
        foreach (var l in Links.Where(l => l.OutNode == streamId))
            if (ById(l.InNode) is { IsSink: true } s) return s;
        return null;
    }
    public string? TargetOf(int id) => Targets.TryGetValue(id, out var t) ? t : null;

    static string Str(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => e.GetString() ?? "",
        JsonValueKind.Number => e.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Object when e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String => n.GetString() ?? "",
        _ => ""
    };

    public static PwGraph Parse(string json)
    {
        var nodes = new List<PwNode>(); var links = new List<PwLink>(); var targets = new Dictionary<int, string>(); string? def = null;
        if (string.IsNullOrWhiteSpace(json)) return Empty;
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return Empty;
        foreach (var o in doc.RootElement.EnumerateArray())
        {
            if (o.ValueKind != JsonValueKind.Object || !o.TryGetProperty("type", out var tp) || !o.TryGetProperty("id", out var idp) || idp.ValueKind != JsonValueKind.Number) continue;
            int id = idp.GetInt32(); string type = tp.GetString() ?? "";
            try
            {
                if (type == "PipeWire:Interface:Node" && o.TryGetProperty("info", out var info) && info.TryGetProperty("props", out var props))
                {
                    var d = new Dictionary<string, string>();
                    foreach (var p in props.EnumerateObject()) d[p.Name] = Str(p.Value);
                    string G(string k) => d.TryGetValue(k, out var v) ? v : "";
                    int.TryParse(G("application.process.id"), out int pid);
                    long.TryParse(G("object.serial"), out long serial);
                    string state = info.TryGetProperty("state", out var st) && st.ValueKind == JsonValueKind.String ? st.GetString() ?? "" : "";
                    nodes.Add(new PwNode(id, G("node.name"), G("node.description"), G("node.nick"), G("media.class"), G("application.name"), G("media.name"),
                        pid, G("application.process.binary"), state, serial, d));
                }
                else if (type == "PipeWire:Interface:Link" && o.TryGetProperty("info", out var li))
                {
                    int Get(string k) => li.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : -1;
                    string st = li.TryGetProperty("state", out var s2) && s2.ValueKind == JsonValueKind.String ? s2.GetString() ?? "" : "";
                    links.Add(new PwLink(id, Get("output-node-id"), Get("input-node-id"), st));
                }
                else if (type == "PipeWire:Interface:Metadata" && o.TryGetProperty("metadata", out var md) && md.ValueKind == JsonValueKind.Array)
                {
                    string mname = o.TryGetProperty("props", out var mp) && mp.TryGetProperty("metadata.name", out var mn) ? mn.GetString() ?? "" : "";
                    if (mname != "default") continue;
                    foreach (var e in md.EnumerateArray())
                    {
                        string key = e.TryGetProperty("key", out var k) ? k.GetString() ?? "" : "";
                        if (!e.TryGetProperty("value", out var v)) continue;
                        int subject = e.TryGetProperty("subject", out var sj) && sj.ValueKind == JsonValueKind.Number ? sj.GetInt32() : -1;
                        if (key == "target.object" && subject >= 0) { var t = Str(v); if (t.Length > 0) targets[subject] = t; }
                        else if (key == "default.audio.sink" && subject == 0) { var t = Str(v); if (t.Length > 0) def = t; }
                        else if (key == "default.configured.audio.sink" && subject == 0 && def == null) { var t = Str(v); if (t.Length > 0) def = t; }
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or FormatException) { /* odd object: skip it */ }
        }
        return new PwGraph { Nodes = nodes, Links = links, Targets = targets, DefaultSink = def };
    }

    // ---- live access with a short cache (one pw-dump serves every caller in the same tick)
    static readonly object CacheGate = new();
    static PwGraph? _cache; static long _cacheAt;
    /// <summary>Tests: returns pw-dump JSON instead of running the tool.</summary>
    public static Func<string?>? DumpOverride;

    public static PwGraph Snapshot(int maxAgeMs = 400)
    {
        lock (CacheGate)
        {
            long now = Environment.TickCount64;
            if (_cache != null && now - _cacheAt <= maxAgeMs) return _cache;
            string? json = DumpOverride != null ? DumpOverride() : Tool.Run("pw-dump", Array.Empty<string>(), 5000) is { Ok: true } r ? r.Out : null;
            if (json == null) { if (_cache == null) throw new InvalidOperationException("PipeWire is not reachable (pw-dump failed)"); return _cache; }
            _cache = Parse(json); _cacheAt = Environment.TickCount64;
            return _cache;
        }
    }
    public static void Invalidate() { lock (CacheGate) _cache = null; }
}
