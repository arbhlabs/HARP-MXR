using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using MixDock.Platform;

namespace MixDock.Linux;

/// <summary>Settings the Linux layer reads from config (set by the app after AppConfig.Load).</summary>
public static class LinuxSettings
{
    public static volatile string[] NeverCapture = Array.Empty<string>();
    public static volatile bool AllowBrowserLaunch;
}

/// <summary>Which stream (object.serial) each deck currently holds, so a second deck never takes the same one.</summary>
public static class LiveRegistry
{
    static readonly ConcurrentDictionary<int, long> Held = new();
    public static void Set(int deck, long serial) => Held[deck] = serial;
    public static void Clear(int deck) => Held.TryRemove(deck, out _);
    public static HashSet<long> TakenByOthers(int deck) => Held.Where(k => k.Key != deck).Select(k => k.Value).ToHashSet();
    public static HashSet<long> All() => Held.Values.ToHashSet();
}

/// <summary>The virtual deck sink: `pw-cat --record -P '{ media.class=Audio/Sink ... }' -` creates an Audio/Sink node whose input is our capture;
/// stdout carries what is played into it (float32 44.1 kHz stereo).</summary>
public sealed class PwDeckCapture : IDisposable
{
    public const int Rate = 44100;
    readonly int _deck; readonly Action<ReadOnlySpan<float>, bool> _ingest;
    OwnedChild? _child; Thread? _thread; volatile bool _stop;
    public int Restarts { get; private set; }
    public string SinkName { get; }
    public long Bytes;

    public PwDeckCapture(int deck, Action<ReadOnlySpan<float>, bool> ingest) { _deck = deck; _ingest = ingest; SinkName = LinuxEnv.DeckSink(deck); }

    // 2026-12-26: 50 ms graph buffer instead of 20 ms: the record client can be scheduled late on a loaded box without the sink running dry
    public static List<string> BuildArgs(string sinkName, string description, int latencyMs = 50) => new()
    {
        "--record", "--raw", "--format", "f32", "--rate", Rate.ToString(), "--channels", "2", "--latency", latencyMs + "ms",
        "-P", $"{{ media.class=Audio/Sink node.name={sinkName} node.description=\"{description}\" }}", "-"
    };

    public void Start()
    {
        _child = Spawn();
        _thread = new Thread(Run) { IsBackground = true, Name = "HARP-MXR capture " + SinkName, Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }
    OwnedChild Spawn()
    {
        var c = OwnedChild.Start("pw-cat", BuildArgs(SinkName, LinuxEnv.DeckSinkDescription(_deck)), $"pw-cat[{SinkName}]", stdout: true, realtime: true);
        Log.Write($"deck sink {SinkName} started pid={c.Proc.Id}");
        return c;
    }

    public bool WaitForSink(int timeoutMs)
    {
        long end = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < end && !_stop)
        {
            try { if (PwGraph.Snapshot(0).SinkByName(SinkName) != null) return true; } catch { }
            Thread.Sleep(120);
        }
        return false;
    }

    void Run()
    {
        Realtime.Enter(Realtime.CapturePriority);      // 2026-12-26: capture reader outranks ordinary work under load
        var bytes = new byte[8 * 441 * 4];
        int backoff = 200;
        while (!_stop)
        {
            var c = _child;
            if (c == null || c.Exited)
            {
                c?.Dispose(); _child = null;
                if (_stop) break;
                Thread.Sleep(backoff); backoff = Math.Min(backoff * 2, 3000);
                try { _child = Spawn(); Restarts++; _ingest(ReadOnlySpan<float>.Empty, true); } catch (Exception ex) { Log.Write("deck sink restart: " + ex.Message); }
                continue;
            }
            int have = 0;
            try
            {
                var s = c.Proc.StandardOutput.BaseStream;
                while (!_stop)
                {
                    int n = s.Read(bytes, have, bytes.Length - have);
                    if (n <= 0) break;
                    have += n; backoff = 200;
                    int usable = have & ~7;
                    if (usable > 0)
                    {
                        Interlocked.Add(ref Bytes, usable);
                        _ingest(MemoryMarshal.Cast<byte, float>(bytes.AsSpan(0, usable)), false);
                        have -= usable; if (have > 0) Buffer.BlockCopy(bytes, usable, bytes, 0, have);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }
            if (!_stop) { c.Dispose(); _child = null; }
        }
    }

    public void Dispose()
    {
        _stop = true;
        var c = _child; _child = null; c?.Dispose();
        try { _thread?.Join(800); } catch { }
    }
}

/// <summary>Attaches one PipeWire output stream to a deck: moves it onto the deck sink, keeps it there, re-resolves it when the node id
/// changes (a tab that stops and restarts sounding), and puts it back on release. The journal makes the restore survive a crash.</summary>
public sealed class LiveAttachment : IDisposable
{
    readonly int _deck; readonly StreamJournal _journal; readonly Action<ReadOnlySpan<float>, bool> _ingest;
    PwDeckCapture? _cap;
    readonly object _gate = new();
    MovedStream? _moved;
    StreamIdentity? _identity;
    CancellationTokenSource? _cts; Thread? _watch;
    long _lastMove, _unlinkedSince;
    public int NodeId { get; private set; }
    public long Serial { get; private set; }
    public string SinkName => LinuxEnv.DeckSink(_deck);
    public string Label { get; private set; } = "";
    public bool Silenced { get; private set; }
    public int Reattaches { get; private set; }
    public bool Waiting { get; private set; }

    public LiveAttachment(int deck, StreamJournal journal, Action<ReadOnlySpan<float>, bool> ingest) { _deck = deck; _journal = journal; _ingest = ingest; }

    public async Task AttachAsync(int nodeId)
    {
        var g = await Task.Run(() => PwGraph.Snapshot(0));
        var node = g.ById(nodeId);
        if (node == null || !node.IsOutputStream) throw new InvalidOperationException("That audio stream is gone. Refresh the app list.");
        if (StreamNaming.Excluded(node, Environment.ProcessId, LinuxSettings.NeverCapture, ProtectedApps.IsProtected))
            throw new InvalidOperationException($"{node.AppName} is protected: HARP//MXR leaves it untouched.");
        if (LiveRegistry.TakenByOthers(_deck).Contains(node.Serial)) throw new InvalidOperationException("That stream is on the other deck.");
        _cap = new PwDeckCapture(_deck, _ingest);
        _cap.Start();
        if (!await Task.Run(() => _cap.WaitForSink(4000))) { _cap.Dispose(); _cap = null; throw new InvalidOperationException("Could not create the deck sink. Is PipeWire running?"); }
        _identity = StreamIdentity.Of(node);
        Label = StreamNaming.Build(new[] { node })[0].Name;
        await Task.Run(() => MoveNow(node, g));
        // wait (bounded) for WirePlumber to relink it; the watcher keeps checking afterwards
        for (int i = 0; i < 14 && !Silenced; i++)
        {
            await Task.Delay(250);
            var cur = PwGraph.Snapshot(0);
            Silenced = cur.BySerial(Serial) is { } n && cur.LinkedSink(n.Id)?.Name == SinkName;
        }
        if (!Silenced) Log.Write($"stream {nodeId} not linked to {SinkName} after 3.5 s; the watcher keeps trying");
        _cts = new CancellationTokenSource();
        _watch = new Thread(() => Watch(_cts.Token)) { IsBackground = true, Name = "HARP-MXR stream watch " + _deck };
        _watch.Start();
    }

    void MoveNow(PwNode node, PwGraph g)
    {
        lock (_gate)
        {
            string? prev = _moved != null && _moved.Serial == node.Serial ? _moved.PrevTarget : RestorePlanner.PreviousTarget(node, g, SinkName);
            if (_moved != null && _moved.Serial != node.Serial) _journal.Remove(_moved.Serial);
            _moved = new MovedStream(node.Id, node.Serial, node.Name, node.AppName, node.ProcessId, node.MediaName, _deck, SinkName, prev, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            _journal.Add(_moved);                   // journal first: a crash right after the move still restores
            NodeId = node.Id; Serial = node.Serial; LiveRegistry.Set(_deck, node.Serial);
            _lastMove = Environment.TickCount64;
            if (!PwCtl.MoveTo(node.Id, SinkName)) Log.Write($"could not move stream {node.Id} to {SinkName}");
            else Log.Write($"stream {node.Id} ({node.AppName}/{node.MediaName}) -> {SinkName}, previous target {prev ?? "(default)"}");
        }
    }

    void Watch(CancellationToken ct)
    {
        while (!ct.WaitHandle.WaitOne(1000))
        {
            try
            {
                var g = PwGraph.Snapshot(700);
                var node = g.BySerial(Serial);
                if (node == null)
                {
                    Silenced = false;
                    var cands = g.Streams.Where(n => !StreamNaming.Excluded(n, Environment.ProcessId, LinuxSettings.NeverCapture, ProtectedApps.IsProtected));
                    var found = StreamNaming.Resolve(cands, _identity!, LiveRegistry.TakenByOthers(_deck));
                    Waiting = found == null;
                    if (found != null)
                    {
                        _identity = StreamIdentity.Of(found); Reattaches++;
                        Log.Write($"deck {_deck}: stream re-attached as node {found.Id}");
                        MoveNow(found, g);
                    }
                    continue;
                }
                Waiting = false;
                bool onSink = g.LinkedSink(node.Id)?.Name == SinkName;
                string? target = g.TargetOf(node.Id);
                Silenced = onSink;
                long now = Environment.TickCount64;
                if (target != SinkName && now - _lastMove > 1500) { MoveNow(node, g); continue; }
                if (!onSink) { if (_unlinkedSince == 0) _unlinkedSince = now; else if (now - _unlinkedSince > 4000 && now - _lastMove > 4000) { MoveNow(node, g); _unlinkedSince = now; } }
                else _unlinkedSince = 0;
            }
            catch (Exception ex) { Log.Write("stream watch: " + ex.Message); }
        }
    }

    /// <summary>Put the stream back where it was and drop the deck sink.</summary>
    public void Release()
    {
        try { _cts?.Cancel(); _watch?.Join(1500); } catch { }
        _cts?.Dispose(); _cts = null; _watch = null;
        MovedStream? m; lock (_gate) { m = _moved; _moved = null; }
        if (m != null)
        {
            try
            {
                var cmd = RestorePlanner.Plan(m, PwGraph.Snapshot(0));
                if (cmd != null) PwCtl.Apply(cmd);
            }
            catch (Exception ex) { Log.Write("stream restore: " + ex.Message); }
            _journal.Remove(m.Serial);
        }
        LiveRegistry.Clear(_deck);
        _cap?.Dispose(); _cap = null;
        Silenced = false; NodeId = 0; Serial = 0;
    }
    public void Dispose() => Release();
    public int CaptureRestarts => _cap?.Restarts ?? 0;
}
