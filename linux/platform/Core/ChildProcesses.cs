using MixDock.Audio;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MixDock.Linux;

/// <summary>A child process (pw-cat, ffmpeg...) owned by the app: registered so exit, SIGTERM and crash handlers never leave one behind.
/// Death of the app (even SIGKILL) kills every child: each is started through `setpriv --pdeathsig SIGKILL` from ONE long-lived spawner thread
/// (PR_SET_PDEATHSIG is tied to the thread that forked, so pool threads must never fork). Without setpriv a startup sweep (<see cref="SweepOrphans"/>)
/// and the ProcessExit hook are the fallbacks.</summary>
public sealed class OwnedChild : IDisposable
{
    static readonly object Gate = new();
    static readonly List<OwnedChild> All = new();
    public Process Proc { get; }
    public string Label { get; }
    OwnedChild(Process p, string label) { Proc = p; Label = label; }

    static readonly string? SetPriv = Which("setpriv");
    /// <summary>Tests / hosts without setpriv.</summary>
    public static bool UseParentDeathSignal = true;
    static readonly SpawnThread Spawner = new();

    public static string? Which(string exe)
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin").Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            try { var p = System.IO.Path.Combine(dir, exe); if (File.Exists(p)) return p; } catch { }
        }
        return null;
    }

    /// <summary>The argv actually run: tool + args, wrapped so the kernel kills it with the app (pure; unit-tested).</summary>
    public static (string File, List<string> Args) Wrap(string file, IEnumerable<string> args, string? setpriv)
    {
        var l = new List<string>();
        if (setpriv != null) { l.AddRange(new[] { "--pdeathsig", "SIGKILL", "--", file }); l.AddRange(args); return (setpriv, l); }
        l.AddRange(args); return (file, l);
    }

    public static OwnedChild Start(string file, IEnumerable<string> args, string label, bool stdin = false, bool stdout = false, bool realtime = false)
    {
        var (exe, argv) = Wrap(file, args, UseParentDeathSignal ? SetPriv : null);
        // 2026-12-26: audio children (pw-cat) run SCHED_FIFO when the system allows it (chrt -f 20 setpriv --pdeathsig SIGKILL -- pw-cat ...)
        if (realtime && Realtime.Allowed) { var chrt = Which("chrt"); if (chrt != null) { argv.InsertRange(0, new[] { "-f", Realtime.ChildPriority.ToString(), exe }); exe = chrt; } }
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = stdin, RedirectStandardOutput = stdout, RedirectStandardError = true };
        foreach (var a in argv) psi.ArgumentList.Add(a);
        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Log.Write($"{label}: {e.Data}"); };
        Spawner.Run(() => p.Start());
        p.BeginErrorReadLine();
        var c = new OwnedChild(p, label);
        lock (Gate) All.Add(c);
        EnsureExitHook();
        return c;
    }

    static int _hooked;
    static void EnsureExitHook()
    {
        if (Interlocked.Exchange(ref _hooked, 1) == 1) return;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => KillAll();
    }

    public bool Exited { get { try { return Proc.HasExited; } catch { return true; } } }
    public void Kill()
    {
        try { if (!Proc.HasExited) { Proc.Kill(true); Proc.WaitForExit(500); } } catch { }
    }
    public void Dispose()
    {
        Kill();
        lock (Gate) All.Remove(this);
        try { Proc.Dispose(); } catch { }
    }
    /// <summary>Kill every child (process exit / signal handlers).</summary>
    public static void KillAll()
    {
        OwnedChild[] copy; lock (Gate) copy = All.ToArray();
        foreach (var c in copy) c.Kill();
    }
    public static int Count { get { lock (Gate) return All.Count; } }

    /// <summary>Kills pw-cat processes of THIS node prefix whose parent is no longer a running harp-mxr (left by a crashed run on a box without
    /// setpriv). Matching is by the prefix in the node.name argument, so a test instance with another prefix is never touched. Returns how many died.</summary>
    public static int SweepOrphans(string prefix)
    {
        int killed = 0;
        try
        {
            string needle = $"node.name={prefix}_";
            foreach (var dir in Directory.EnumerateDirectories("/proc"))
            {
                if (!int.TryParse(System.IO.Path.GetFileName(dir), out int pid) || pid == Environment.ProcessId) continue;
                try
                {
                    string cmd = File.ReadAllText(System.IO.Path.Combine(dir, "cmdline")).Replace('\0', ' ');
                    if (!cmd.Contains("pw-cat") || !cmd.Contains(needle, StringComparison.Ordinal)) continue;
                    if (!ProcTree.ParseParent(File.ReadAllText(System.IO.Path.Combine(dir, "stat")), out int ppid)) continue;
                    string parent = ""; try { parent = File.ReadAllText($"/proc/{ppid}/comm").Trim(); } catch { }
                    if (parent is "harp-mxr" or "dotnet") continue;      // owned by a live instance
                    using var p = Process.GetProcessById(pid);
                    p.Kill(); killed++;
                    Log.Write($"orphan sweep: killed {cmd.Trim()} (pid {pid}, parent '{parent}')");
                }
                catch { }
            }
        }
        catch { }
        return killed;
    }

    /// <summary>Best-effort: shrink a pipe (F_SETPIPE_SZ) so back-pressure, not the kernel's 64 KB, sets latency.</summary>
    [DllImport("libc", EntryPoint = "fcntl")] static extern int Fcntl(int fd, int cmd, int arg);
    public static bool TrySetPipeSize(Stream s, int bytes)
    {
        try
        {
            if (s is System.IO.Pipes.AnonymousPipeClientStream a) return Fcntl((int)a.SafePipeHandle.DangerousGetHandle(), 1031, bytes) > 0;
            if (s is System.IO.Pipes.PipeStream p) return Fcntl((int)p.SafePipeHandle.DangerousGetHandle(), 1031, bytes) > 0;
        }
        catch { }
        return false;
    }

    /// <summary>One permanent background thread that forks every child, so PR_SET_PDEATHSIG (bound to the forking thread) fires only when the
    /// whole app is gone, never when a thread-pool thread retires.</summary>
    sealed class SpawnThread
    {
        readonly BlockingCollection<(Action Work, TaskCompletionSource Done)> _q = new();
        Thread? _t;
        public void Run(Action work)
        {
            if (_t == null)
                lock (_q)
                    if (_t == null)
                    {
                        _t = new Thread(() =>
                        {
                            foreach (var (w, d) in _q.GetConsumingEnumerable())
                            { try { w(); d.SetResult(); } catch (Exception ex) { d.SetException(ex); } }
                        }) { IsBackground = true, Name = "HARP-MXR spawner" };
                        _t.Start();
                    }
            var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _q.Add((work, tcs));
            tcs.Task.GetAwaiter().GetResult();
        }
    }
}

/// <summary>Real-time scheduling for the audio path (2026-12-26). The HARP Server gives homeadmin rtprio 95 (limits.d 30-harp-rtprio.conf), so
/// the pw-cat children run SCHED_FIFO and the capture / output threads enter SCHED_FIFO themselves. On the loaded box (load 8-10 on 4 cores)
/// the ordinary CFS queue let the capture run late and the old 40 ms deck cushion ran dry. Every call is best effort (off when not permitted).</summary>
public static class Realtime
{
    public const int OutputPriority = 30, CapturePriority = 25, ChildPriority = 20;
    [StructLayout(LayoutKind.Sequential)] struct SchedParam { public int Priority; }
    [DllImport("libc", SetLastError = true)] static extern int sched_setscheduler(int pid, int policy, ref SchedParam param);
    static readonly string? Chrt = OwnedChild.Which("chrt");
    static readonly bool _allowed = Probe();
    static bool Probe()
    {
        try { return Chrt != null && Tool.Run(Chrt, new[] { "-f", ChildPriority.ToString(), "true" }, 2000).Ok; } catch { return false; }
    }
    public static bool Allowed => _allowed;
    /// <summary>Put the CALLING thread under SCHED_FIFO (policy 1; Linux scheduling is per thread). True when it worked.</summary>
    public static bool Enter(int priority)
    {
        if (!Allowed) return false;
        try { var p = new SchedParam { Priority = priority }; return sched_setscheduler(0, 1, ref p) == 0; } catch { return false; }
    }
}

/// <summary>Short-lived tool runs (pw-dump, pw-metadata, busctl, ffprobe).</summary>
public static class Tool
{
    public sealed record Result(int Exit, string Out, string Err) { public bool Ok => Exit == 0; }
    public static Func<string, IReadOnlyList<string>, int, Result>? Override;   // tests

    public static Result Run(string file, IReadOnlyList<string> args, int timeoutMs = 4000)
    {
        if (Override != null) return Override(file, args, timeoutMs);
        try
        {
            var psi = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            var so = p.StandardOutput.ReadToEndAsync(); var se = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(true); } catch { } return new Result(-1, "", "timeout"); }
            p.WaitForExit();
            return new Result(p.ExitCode, so.Result, se.Result);
        }
        catch (Exception ex) { return new Result(-2, "", ex.Message); }
    }
    public static Task<Result> RunAsync(string file, IReadOnlyList<string> args, int timeoutMs = 4000) => Task.Run(() => Run(file, args, timeoutMs));
}
