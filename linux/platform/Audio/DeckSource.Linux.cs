using MixDock.Linux;
using MixDock.Platform;

namespace MixDock.Audio;

/// <summary>Linux live deck: the "pid" is a PipeWire stream node id. The stream is moved onto a virtual deck sink whose capture feeds the same
/// Ingest path as the Windows loopback callback.</summary>
public sealed partial class DeckSource
{
    LiveAttachment? _live;
    int _deckIndex = -1;
    public int DeckIndex { get => _deckIndex; set => _deckIndex = value; }
    /// <summary>Live attachment state for status / UI (null when no live stream).</summary>
    public LiveAttachment? Live => _live;

    static readonly StreamJournal Journal = StreamJournal.Default();

    public async Task StartAsync(int nodeId)
    {
        if (nodeId <= 0) throw new ArgumentException("Invalid target stream");
        await StopAsync();
        Log.Write($"DeckSource.StartAsync stream node={nodeId}");
        _bytes = 0;
        int deck = Math.Max(0, _deckIndex);
        var live = new LiveAttachment(deck, Journal, (s, disc) => Ingest(s, disc, false));
        try
        {
            await live.AttachAsync(nodeId);
            _live = live; ActivePid = nodeId;
            Log.Write($"DeckSource started OK node={nodeId} linked={live.Silenced}");
        }
        catch (Exception ex) { Log.Write($"DeckSource start FAILED node={nodeId}: {ex.Message}"); live.Release(); throw; }
    }

    async Task StopLiveAsync()
    {
        var l = _live; _live = null;
        if (l != null) await Task.Run(l.Release);
    }
}
