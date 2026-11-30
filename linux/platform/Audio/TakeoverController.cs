using MixDock.Linux;
using MixDock.Platform;

namespace MixDock.Audio;

/// <summary>
/// One-click takeover for a deck (Linux): capture the chosen PipeWire stream through the deck's virtual sink (the stream is moved there, so it is
/// no longer heard directly) and play the processed copy on the output sink. Release moves the stream back. Same surface as the Windows class.
/// </summary>
public sealed class TakeoverController
{
    private readonly AudioEngine _engine;
    private readonly DeckSource _deck;
    private int? _node;
    private static readonly List<TakeoverController> All = new();

    public TakeoverController(AudioEngine engine, DeckSource deck)
    {
        _engine = engine; _deck = deck;
        lock (All) All.Add(this);
    }

    public bool RawSilenced => _deck.Live?.Silenced == true;
    public string? DeviceName { get; private set; }
    /// <summary>node.name of this deck's virtual sink while engaged (excluded from output lists).</summary>
    public string? SinkId => _node != null ? LinuxEnv.DeckSink(_deck.DeckIndex < 0 ? 0 : _deck.DeckIndex) : null;

    /// <summary>Move every stream back to where it was (process exit, crash handlers).</summary>
    public static void ReleaseAll()
    {
        lock (All) foreach (var c in All) { try { c._deck.Live?.Release(); } catch { } }
        try { PwCtl.Recover(StreamJournal.Default()); } catch { }
    }

    /// <returns>Plain-English status for the UI.</returns>
    public async Task<string> EngageAsync(int node, string appName)
    {
        if (ProtectedApps.IsProtected(appName))
            throw new InvalidOperationException($"{appName} is in ProtectedApps: HARP//MXR leaves it untouched.");
        Release();
        Log.Write($"Engage {appName} stream node={node}");
        var outs = AudioDiscovery.Outputs();
        string? realId = _engine.OutputId;
        if (realId == null)
        {
            var pick = OutputPolicy.Pick(outs, OutputPolicy.PreferredId, AudioDiscovery.DefaultOutputId(), SinkId)
                ?? throw new InvalidOperationException(LinuxEnv.ForcedOutput != null ? $"The forced output sink '{LinuxEnv.ForcedOutput}' does not exist" : "No real audio output found");
            realId = pick.Id;
            await _engine.SetOutputAsync(realId);
        }
        string realName = outs.FirstOrDefault(o => o.Id == realId)?.Name ?? _engine.OutputName ?? realId;
        await _deck.StartAsync(node);                         // capture first so nothing is lost
        _node = node; DeviceName = realName;
        Log.Write($"output device = {realName} ({realId}); raw silenced={RawSilenced}");
        return RawSilenced ? $"LIVE on {realName}" : $"LIVE on {realName}: the app may still be audible directly (waiting for PipeWire to re-link it)";
    }

    /// <summary>Called ~every 500 ms from a worker: the stream watcher runs on its own thread, so nothing is needed here.</summary>
    public void Tick() { }

    public void Release()
    {
        try { _deck.Live?.Release(); } catch (Exception ex) { Log.Write("release: " + ex.Message); }
        _node = null; DeviceName = null;
    }
}
