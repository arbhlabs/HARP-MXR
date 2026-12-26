using System.Collections.Concurrent;
using MixDock.Linux;

namespace MixDock.Platform;

public sealed record AudioApp(int Pid, string Name, float Peak = 0, bool Playing = false)
{
    public override string ToString() => Name;
}

/// <summary>Linux discovery on PipeWire (pw-dump). Outputs are Audio/Sink nodes (id = node.name); live sources are Stream/Output/Audio nodes, one entry
/// PER STREAM, keyed by the PipeWire node id (the "pid" the deck code carries).</summary>
public static class AudioDiscovery
{
    /// <summary>Last discovery result, so MPRIS / pause code can find the real process behind a picker name.</summary>
    static readonly ConcurrentDictionary<string, StreamEntry> ByStem = new(StringComparer.OrdinalIgnoreCase);
    static readonly ConcurrentDictionary<int, StreamEntry> ByNode = new();
    public static StreamEntry? EntryFor(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        return ByStem.TryGetValue(StreamNaming.StemOf(name), out var e) ? e : null;
    }
    public static StreamEntry? EntryForNode(int node) => ByNode.TryGetValue(node, out var e) ? e : null;

    /// <summary>Real output sinks (never our own deck sinks or any other *_mxr* node). With HARP_MXR_OUTPUT only that sink is offered.</summary>
    public static List<OutputEndpoint> Outputs()
    {
        var g = PwGraph.Snapshot();
        var sinks = g.Sinks.Where(s => !LinuxEnv.IsOwnNodeName(s.Name) || s.Name == LinuxEnv.ForcedOutput);   // a forced test sink may carry our prefix
        if (LinuxEnv.ForcedOutput is { } f) sinks = sinks.Where(s => s.Name == f);
        return sinks.Select(s => new OutputEndpoint(s.Name, s.Friendly)).OrderBy(d => d.Name).ToList();
    }

    /// <summary>harp_eq when present (HARP Server: the TV equalizer in front of the TV sound, so the mix stays equalized), else
    /// harp_hdmi, else PipeWire's default sink, else the first real sink. HARP_MXR_OUTPUT overrides all.</summary>
    public static string? DefaultOutputId() => DefaultOutputId(PwGraph.Snapshot());
    public static string? DefaultOutputId(PwGraph g)
    {
        if (LinuxEnv.ForcedOutput is { } f) return f;
        var real = g.Sinks.Where(s => !LinuxEnv.IsOwnNodeName(s.Name)).ToList();
        if (real.Any(s => s.Name == "harp_eq")) return "harp_eq";   // 2026-12-26: mixed sound goes back through the TV equalizer
        if (real.Any(s => s.Name == "harp_hdmi")) return "harp_hdmi";
        if (g.DefaultSink != null && real.Any(s => s.Name == g.DefaultSink)) return g.DefaultSink;
        return real.FirstOrDefault()?.Name;
    }

    /// <summary>Streams of the given node ids and the sink each is linked to (Windows signature kept).</summary>
    public static List<(string endpointId, string endpointName, int pid, float peak)> FindPlayback(ICollection<int> nodeIds)
    {
        var g = PwGraph.Snapshot(); var list = new List<(string, string, int, float)>();
        foreach (var s in g.Streams.Where(s => nodeIds.Contains(s.Id) || nodeIds.Contains(s.ProcessId)))
            if (g.LinkedSink(s.Id) is { } sink) list.Add((sink.Name, sink.Friendly, s.Id, 0f));
        return list;
    }

    /// <summary>The list the SOURCE picker shows: running streams first, one entry per stream.</summary>
    public static List<AudioApp> ActiveAudioProcesses()
    {
        var g = PwGraph.Snapshot();
        var entries = StreamNaming.Build(g.Streams.Where(s => !StreamNaming.Excluded(s, Environment.ProcessId, LinuxSettings.NeverCapture, ProtectedApps.IsProtected)));
        ByStem.Clear(); ByNode.Clear();
        foreach (var e in entries) { ByStem[e.Stem] = e; ByNode[e.NodeId] = e; }
        return entries.Select(e => new AudioApp(e.NodeId, e.Name, 0f, e.Node.Running)).ToList();
    }
}
