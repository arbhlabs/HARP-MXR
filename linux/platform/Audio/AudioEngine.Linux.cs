using MixDock.Linux;
using MixDock.Platform;
using NAudio.Wave;

namespace MixDock.Audio;

/// <summary>Linux half of AudioEngine: outputs are pw-cat players on PipeWire sinks (id = sink node.name).</summary>
public sealed partial class AudioEngine
{
    PwCatPlayer? _player, _cuePlayer;
    public string? OutputName { get; private set; }
    public PwCatPlayer? OutputPlayer => _player;

    public async Task SetOutputAsync(string endpointId)
    {
        if (LinuxEnv.ForcedOutput is { } forced) endpointId = forced;      // test isolation: never anything else
        if (endpointId == _outputId && _player != null) return;
        if (!OutputSeparation.CueAllowed(endpointId, _cueId)) { Log.Write("output is the cue device: cue stopped"); await StopCueAsync(); }
        await StopOutputAsync();
        var g = await Task.Run(() => { PwGraph.Invalidate(); return PwGraph.Snapshot(0); });
        var sink = g.SinkByName(endpointId) ?? throw new InvalidOperationException($"The output sink '{endpointId}' does not exist");
        if (LinuxEnv.ForcedOutput == null && (LinuxEnv.IsOwnNodeName(sink.Name) || OutputPolicy.IsVirtual(sink.Friendly)))
            throw new InvalidOperationException($"Refusing virtual output '{sink.Friendly}'");
        Log.Write($"output player: {sink.Friendly} ({sink.Name}), requested {Profile.RequestedMs} ms ({Profile.Name})");
        var player = new PwCatPlayer(Mixer, LinuxEnv.OutNode, sink.Name, Profile.RequestedMs, "main output");
        await Task.Run(player.Start);
        _player = player; _outputId = sink.Name; OutputName = sink.Friendly;
    }

    public async Task StopOutputAsync()
    {
        var old = _player; _player = null; _outputId = null; OutputName = null;
        if (old != null) await old.DisposeAsync();
    }

    /// <summary>Second output for headphone cue. Never the main device.</summary>
    public async Task SetCueOutputAsync(string? endpointId)
    {
        if (endpointId == _cueId && (_cuePlayer != null || endpointId == null)) return;
        await StopCueAsync();
        if (endpointId == null) return;
        if (!OutputSeparation.CueAllowed(_outputId, endpointId)) throw new InvalidOperationException("The headphone cue cannot use the main output device");
        var g = await Task.Run(() => { PwGraph.Invalidate(); return PwGraph.Snapshot(0); });
        var sink = g.SinkByName(endpointId) ?? throw new InvalidOperationException($"The cue sink '{endpointId}' does not exist");
        Log.Write($"cue player: {sink.Friendly} ({sink.Name}), requested {Profile.RequestedMs} ms");
        var player = new PwCatPlayer(Cue, LinuxEnv.CueNode, sink.Name, Profile.RequestedMs, "cue output");
        await Task.Run(player.Start);
        _cuePlayer = player; _cueId = sink.Name; CueName = sink.Friendly;
        Mixer.TapMaster = true;
    }

    public async Task StopCueAsync()
    {
        var old = _cuePlayer; _cuePlayer = null; _cueId = null; CueName = null;
        Mixer.TapMaster = false; Mixer.CueA = Mixer.CueB = false;
        if (old != null) await old.DisposeAsync();
    }

    /// <summary>Best other sink for headphones: not the main device, not a deck sink, not virtual / null; headphones and Bluetooth first.</summary>
    public static string? ChooseCueDevice(string? mainId, string? sinkId)
    {
        try { return CueRank.Choose(PwGraph.Snapshot().Sinks, mainId, sinkId); }
        catch { return null; }
    }
}

public static class CueRank
{
    static int Rank(PwNode n)
    {
        string t = (n.Description + " " + n.Name + " " + n.Nick).ToLowerInvariant();
        if (LinuxEnv.IsOwnNodeName(n.Name) || t.Contains("null") || t.Contains("dummy") || t.Contains("virtual") || t.Contains("hdmi")) return 99;
        if (t.Contains("headphone") || t.Contains("headset") || t.Contains("earbud") || t.Contains("airpods") || t.Contains("buds") || t.Contains("bluez") || t.Contains("bluetooth")) return 0;
        if (t.Contains("usb")) return 1;
        if (t.Contains("speaker") || t.Contains("analog")) return 2;
        return 5;
    }
    public static string? Choose(IEnumerable<PwNode> sinks, string? mainId, string? sinkId) =>
        sinks.Where(s => s.Name != mainId && s.Name != sinkId).Select(s => (s, r: Rank(s))).Where(x => x.r < 99).OrderBy(x => x.r).FirstOrDefault().s?.Name;
}
