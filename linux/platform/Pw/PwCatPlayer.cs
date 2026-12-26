using System.Runtime.InteropServices;
using NAudio.Wave;

namespace MixDock.Linux;

/// <summary>Plays an <see cref="ISampleProvider"/> (float32 44.1 kHz stereo) through a pw-cat child on its stdin. A dedicated high-priority thread
/// pulls small blocks and writes them; the pipe's back-pressure (shrunk with F_SETPIPE_SZ) is the clock, so latency stays near the requested profile.
/// The child is restarted with backoff if it dies; the sink must exist (never falls back to another device).</summary>
public sealed class PwCatPlayer : IAsyncDisposable
{
    public const int Rate = 44100, Channels = 2;
    readonly ISampleProvider _src; readonly string _node, _target, _label; readonly int _latencyMs;
    readonly int _blockFrames;
    Thread? _thread; volatile bool _stop;
    OwnedChild? _child;
    public int Restarts { get; private set; }
    public string? LastError { get; private set; }
    public long FramesWritten;
    public string Target => _target;

    public PwCatPlayer(ISampleProvider source, string nodeName, string targetSink, int latencyMs, string label, int blockMs = 5)
    {
        _src = source; _node = nodeName; _target = targetSink; _latencyMs = Math.Clamp(latencyMs, 10, 1000); _label = label;
        _blockFrames = Math.Max(64, Rate * Math.Clamp(blockMs, 2, 20) / 1000);
    }

    /// <summary>The pw-cat argument vector (pure; unit-tested).</summary>
    public static List<string> BuildArgs(string nodeName, string target, int latencyMs, string appName = "HARP MXR") => new()
    {
        "--playback", "--raw", "--format", "f32", "--rate", Rate.ToString(), "--channels", Channels.ToString(),
        "--latency", latencyMs + "ms", "--target", target,
        "-P", $"{{ node.name={nodeName} application.name=\"{appName}\" media.role=Music node.dont-fallback=true }}", "-"
    };

    public static bool SinkExists(string target, out string why)
    {
        try
        {
            PwGraph.Invalidate();
            var g = PwGraph.Snapshot(0);
            if (g.SinkByName(target) != null) { why = ""; return true; }
            why = $"The output sink '{target}' does not exist";
            return false;
        }
        catch (Exception ex) { why = ex.Message; return false; }
    }

    /// <summary>Starts the pump thread. Throws if the sink is missing or pw-cat cannot start the first time.</summary>
    public void Start()
    {
        if (!SinkExists(_target, out var why)) throw new InvalidOperationException(why);
        _child = Spawn();
        _thread = new Thread(Run) { IsBackground = true, Name = "HARP-MXR out " + _node, Priority = ThreadPriority.Highest };
        _thread.Start();
    }

    OwnedChild Spawn()
    {
        var c = OwnedChild.Start("pw-cat", BuildArgs(_node, _target, _latencyMs), $"pw-cat[{_node}]", stdin: true, realtime: true);
        int pipe = (int)Math.Clamp(Math.Pow(2, Math.Ceiling(Math.Log2(Math.Max(1, _latencyMs * 353 / 2)))), 8192, 65536);
        OwnedChild.TrySetPipeSize(c.Proc.StandardInput.BaseStream, pipe);
        Log.Write($"{_label}: pw-cat started node={_node} target={_target} latency={_latencyMs} ms pid={c.Proc.Id}");
        return c;
    }

    void Run()
    {
        Realtime.Enter(Realtime.OutputPriority);       // 2026-12-26: output pump outranks ordinary work under load
        var buf = new float[_blockFrames * Channels];
        int backoff = 250;
        long lastWorkTick = Environment.TickCount64;
        while (!_stop)
        {
            var child = _child;
            if (child == null || child.Exited)
            {
                child?.Dispose(); _child = null;
                if (_stop) break;
                Thread.Sleep(backoff); backoff = Math.Min(backoff * 2, 3000);
                if (!SinkExists(_target, out var why)) { LastError = why; continue; }      // sink gone: wait, never fall back
                try { _child = Spawn(); Restarts++; LastError = null; } catch (Exception ex) { LastError = ex.Message; }
                continue;
            }
            int n;
            try { n = _src.Read(buf); } catch (Exception ex) { LastError = ex.Message; n = 0; }
            if (n < buf.Length) Array.Clear(buf, Math.Max(0, n), buf.Length - Math.Max(0, n));
            try
            {
                var s = child.Proc.StandardInput.BaseStream;
                s.Write(MemoryMarshal.AsBytes(buf.AsSpan()));
                s.Flush();
                Interlocked.Add(ref FramesWritten, _blockFrames);
                if (backoff > 250 && Environment.TickCount64 - lastWorkTick > 5000) backoff = 250;
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
            {
                LastError = ex.Message; child.Dispose(); _child = null;
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        _stop = true;
        var c = _child; _child = null;
        try { c?.Proc.StandardInput.Close(); } catch { }
        c?.Dispose();
        try { _thread?.Join(1000); } catch { }
        return ValueTask.CompletedTask;
    }
}
