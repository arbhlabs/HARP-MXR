using MixDock.Linux;

namespace MixDock.Audio;

/// <summary>Linux stand-in for the Windows per-app endpoint redirect. Streams are moved by LiveAttachment (pw-metadata target.object) and journaled;
/// this class keeps the static entry points the app and --unmute-all call.</summary>
public sealed class AppRedirect
{
    public string? SinkId => null;
    public string? RealDeviceId => null;
    public bool Active => false;

    /// <summary>Nothing is ever set on this process itself on Linux.</summary>
    public static void ClearSelf() { }

    /// <summary>Crash recovery: move every journaled stream back to where it was.</summary>
    public static void RecoverFromJournal()
    {
        try { int n = PwCtl.Recover(StreamJournal.Default()); Log.Write($"AppRedirect recovery done, {n} streams restored"); }
        catch (Exception ex) { Log.Write("AppRedirect recover failed: " + ex.Message); }
    }

    public static bool IsSupported(out string detail)
    {
        var r = Tool.Run("pw-metadata", new[] { "-n", "default" }, 3000);
        detail = r.Ok ? "pw-metadata ok" : "pw-metadata failed: " + r.Err.Trim();
        return r.Ok;
    }
}

/// <summary>Linux: no sessions are muted (streams are moved, not muted). Keeps ProcessTree and the startup recovery entry point.</summary>
public sealed class SessionTakeover
{
    public string? DeviceId => null;
    public void Take(int rootPid) { }
    public void Restore() { }
    public static void RecoverFromJournal() => AppRedirect.RecoverFromJournal();

    /// <summary>The process and all its descendants, from /proc.</summary>
    internal static HashSet<int> ProcessTree(int root) => ProcTree.Descendants(root, ProcTree.ReadParents());
}

/// <summary>/proc helpers (pure parts are unit-tested).</summary>
public static class ProcTree
{
    public static Dictionary<int, int> ReadParents()
    {
        var map = new Dictionary<int, int>();
        try
        {
            foreach (var dir in Directory.EnumerateDirectories("/proc"))
            {
                if (!int.TryParse(Path.GetFileName(dir), out int pid)) continue;
                try { if (ParseParent(File.ReadAllText(Path.Combine(dir, "stat")), out int ppid)) map[pid] = ppid; } catch { }
            }
        }
        catch { }
        return map;
    }
    /// <summary>"pid (comm with ) and spaces) S ppid ..." -> ppid.</summary>
    public static bool ParseParent(string stat, out int ppid)
    {
        ppid = 0; int close = stat.LastIndexOf(')');
        if (close < 0) return false;
        var rest = stat[(close + 1)..].Trim().Split(' ');
        return rest.Length > 1 && int.TryParse(rest[1], out ppid);
    }
    public static HashSet<int> Descendants(int root, Dictionary<int, int> parents)
    {
        var kids = parents.GroupBy(kv => kv.Value).ToDictionary(g => g.Key, g => g.Select(kv => kv.Key).ToList());
        var result = new HashSet<int> { root }; var q = new Queue<int>(); q.Enqueue(root);
        while (q.Count > 0) { int p = q.Dequeue(); if (kids.TryGetValue(p, out var l)) foreach (int k in l) if (result.Add(k)) q.Enqueue(k); }
        return result;
    }
    /// <summary>Ancestors of pid (pid first), nearest first.</summary>
    public static List<int> Ancestors(int pid, Dictionary<int, int> parents)
    {
        var l = new List<int>(); int cur = pid;
        while (cur > 1 && l.Count < 32 && !l.Contains(cur)) { l.Add(cur); if (!parents.TryGetValue(cur, out cur)) break; }
        return l;
    }
}
