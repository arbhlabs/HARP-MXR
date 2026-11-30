using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MixDock.Linux;

/// <summary>A child process (pw-cat, ffmpeg...) owned by the app: registered so exit, SIGTERM and crash handlers never leave one behind.</summary>
public sealed class OwnedChild : IDisposable
{
    static readonly object Gate = new();
    static readonly List<OwnedChild> All = new();
    public Process Proc { get; }
    public string Label { get; }
    OwnedChild(Process p, string label) { Proc = p; Label = label; }

    public static OwnedChild Start(string file, IEnumerable<string> args, string label, bool stdin = false, bool stdout = false)
    {
        var psi = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = stdin, RedirectStandardOutput = stdout, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        p.Start();
        p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Log.Write($"{label}: {e.Data}"); };
        p.BeginErrorReadLine();
        var c = new OwnedChild(p, label);
        lock (Gate) All.Add(c);
        return c;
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
