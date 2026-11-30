using System.Text.Json;

namespace MixDock.Linux;

/// <summary>A stream we moved onto a deck sink, with what it must get back.</summary>
public sealed record MovedStream(int NodeId, long Serial, string NodeName, string AppName, int Pid, string MediaName, int Deck,
    string DeckSink, string? PrevTarget, long At);

/// <summary>A pw-metadata change: Value null = delete target.object.</summary>
public sealed record PwMetaCmd(int Subject, string? Value);

/// <summary>Journal of every moved stream, so --unmute-all and a restart after a crash can put every stream back.</summary>
public sealed class StreamJournal
{
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };
    readonly object _gate = new();
    public string Path { get; }
    public StreamJournal(string path) { Path = path; }
    public static StreamJournal Default() => new(System.IO.Path.Combine(Log.Dir, $"moved-streams-{LinuxEnv.NodePrefix}.json"));

    public List<MovedStream> Load()
    {
        lock (_gate)
        {
            try { return File.Exists(Path) ? JsonSerializer.Deserialize<List<MovedStream>>(File.ReadAllText(Path)) ?? new() : new(); }
            catch { return new(); }
        }
    }
    void Save(List<MovedStream> l)
    {
        try
        {
            if (l.Count == 0) { if (File.Exists(Path)) File.Delete(Path); return; }
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            var tmp = Path + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(l, Opt)); File.Move(tmp, Path, true);
        }
        catch { /* best effort: in-memory restore still runs on a normal exit */ }
    }
    public void Add(MovedStream m) { lock (_gate) { var l = Load(); l.RemoveAll(x => x.Serial == m.Serial); l.Add(m); Save(l); } }
    public void Remove(long serial) { lock (_gate) { var l = Load(); if (l.RemoveAll(x => x.Serial == serial) > 0) Save(l); } }
    public void Clear() { lock (_gate) Save(new()); }
}

/// <summary>Pure decisions for moving streams and putting them back (unit-tested).</summary>
public static class RestorePlanner
{
    /// <summary>The target.object a stream had before we moved it: an explicit one from metadata, else harp_hdmi when it was linked there
    /// (so it stays explicit), else null (the default routing; the metadata key is simply deleted on restore).</summary>
    public static string? PreviousTarget(PwNode stream, PwGraph g, string deckSink)
    {
        string? t = g.TargetOf(stream.Id);
        if (!string.IsNullOrEmpty(t) && t != deckSink) return t;
        var linked = g.LinkedSink(stream.Id);
        // an explicit, non-default home (harp_hdmi, a stream-level target, a hand-picked sink) stays explicit; the default sink is simply "no target"
        if (linked != null && !LinuxEnv.IsOwnNodeName(linked.Name) && (linked.Name == "harp_hdmi" || (g.DefaultSink != null && linked.Name != g.DefaultSink))) return linked.Name;
        return null;
    }

    /// <summary>What to do for a journal entry now: null when the stream is gone or someone else already re-routed it.</summary>
    public static PwMetaCmd? Plan(MovedStream e, PwGraph g)
    {
        var node = g.BySerial(e.Serial);
        if (node == null || !node.IsOutputStream) return null;
        string? current = g.TargetOf(node.Id);
        if (current != null && current != e.DeckSink) return null;           // the user (or an app) changed it since: leave it alone
        // No target any more: leave it alone only when it already plays somewhere else. A stream that is linked nowhere is
        // what a kill -9 leaves behind (the deck sink died with the app); it has to be sent back or it stays silent.
        var on = g.LinkedSink(node.Id);
        if (current == null && on != null && on.Name != e.DeckSink) return null;
        return new PwMetaCmd(node.Id, e.PrevTarget);
    }

    public static string[] Args(PwMetaCmd c) => c.Value == null
        ? new[] { "-n", "default", "-d", c.Subject.ToString(), "target.object" }
        : new[] { "-n", "default", c.Subject.ToString(), "target.object", c.Value };
}

/// <summary>Executes pw-metadata and restores journals.</summary>
public static class PwCtl
{
    public static bool Apply(PwMetaCmd c)
    {
        var r = Tool.Run("pw-metadata", RestorePlanner.Args(c), 3000);
        if (!r.Ok) Log.Write($"pw-metadata {string.Join(' ', RestorePlanner.Args(c))} failed: {r.Err.Trim()}");
        PwGraph.Invalidate();
        return r.Ok;
    }
    public static bool MoveTo(int streamId, string sinkName) => Apply(new PwMetaCmd(streamId, sinkName));

    /// <summary>Put every journaled stream back. Entries whose stream is gone are dropped. Returns how many streams were restored.</summary>
    public static int Recover(StreamJournal journal)
    {
        var entries = journal.Load();
        if (entries.Count == 0) return 0;
        PwGraph g;
        try { PwGraph.Invalidate(); g = PwGraph.Snapshot(0); }
        catch (Exception ex) { Log.Write("recover: " + ex.Message); return 0; }
        int n = 0;
        foreach (var e in entries)
        {
            var cmd = RestorePlanner.Plan(e, g);
            if (cmd != null && Apply(cmd)) n++;
            journal.Remove(e.Serial);
        }
        Log.Write($"stream recovery: {n} restored, {entries.Count - n} dropped");
        return n;
    }
}
