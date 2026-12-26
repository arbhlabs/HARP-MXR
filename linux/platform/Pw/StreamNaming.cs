using System.Text.RegularExpressions;

namespace MixDock.Linux;

/// <summary>One selectable live source: a single PipeWire output stream.</summary>
public sealed record StreamEntry(PwNode Node, string Name, string Stem)
{
    public int NodeId => Node.Id;
}

/// <summary>Stable identity used to find the "same" stream again after a tab stops and restarts sounding.</summary>
public sealed record StreamIdentity(int ProcessId, string AppName, string MediaName, string Binary)
{
    public static StreamIdentity Of(PwNode n) => new(n.ProcessId, n.AppName, n.MediaName, n.Binary);
}

public static class StreamNaming
{
    static readonly string[] Browsers = { "chrome", "chromium", "brave", "vivaldi", "msedge", "microsoft-edge", "opera", "firefox", "librewolf", "thorium" };
    static readonly HashSet<string> Generic = new(StringComparer.OrdinalIgnoreCase)
    { "", "playback", "audio stream", "audiostream", "playstream", "alsa playback", "output", "stream", "pcm", "audio", "pipewire", "sink input", "playback stream", "audio output" };

    public static bool IsBrowser(PwNode n)
    {
        string b = Path.GetFileName(n.Binary ?? "").ToLowerInvariant(), a = (n.AppName ?? "").ToLowerInvariant();
        return Browsers.Any(k => b.Contains(k) || a.Contains(k));
    }
    public static bool UsefulMediaName(string? media) => media != null && !Generic.Contains(media.Trim()) && media.Trim().Length > 1;

    /// <summary>Own streams (any *_mxr* prefix instance, our pid, application "HARP MXR"), anything on the never-capture list, and ProtectedApps.</summary>
    public static bool Excluded(PwNode n, int ownPid, IReadOnlyCollection<string> neverCapture, Func<string?, bool>? isProtected = null)
    {
        if (LinuxEnv.IsOwnNodeName(n.Name)) return true;
        // 2026-12-26: the TV equalizer's own output stream (harp_eq.out -> harp_hdmi) is the TV's sound, not a source: capturing it loops the mix into itself
        if (string.Equals(n.Name, "harp_eq.out", StringComparison.OrdinalIgnoreCase)) return true;
        if (ownPid > 0 && n.ProcessId == ownPid) return true;
        if (string.Equals(n.AppName, "HARP MXR", StringComparison.OrdinalIgnoreCase) || string.Equals(n.AppName, "HARP//MXR", StringComparison.OrdinalIgnoreCase)) return true;
        foreach (var bad in neverCapture)
            if (bad.Length > 0 && (Has(n.AppName, bad) || Has(n.Binary, bad) || Has(n.Name, bad))) return true;
        if (isProtected != null && (isProtected(n.AppName) || isProtected(Path.GetFileName(n.Binary ?? "")))) return true;
        return false;
    }
    static bool Has(string? hay, string needle) => !string.IsNullOrEmpty(hay) && hay.Contains(needle, StringComparison.OrdinalIgnoreCase);

    static string CleanApp(PwNode n)
    {
        string a = (n.AppName ?? "").Trim();
        a = Regex.Replace(a, @"\s+(input|output|playback)$", "", RegexOptions.IgnoreCase);
        if (a.Length == 0) a = Path.GetFileName(n.Binary ?? "");
        if (a.Length == 0) a = n.Name;
        return a;
    }

    /// <summary>One entry per stream. Browsers: "app tab N" (N by node id among that app's streams); other apps: the app name, with
    /// the media title when the app publishes a useful one (mpv). Running streams first.</summary>
    public static List<StreamEntry> Build(IEnumerable<PwNode> streams)
    {
        var list = streams.OrderBy(s => s.Id).ToList();
        var result = new List<StreamEntry>();
        var groups = list.GroupBy(s => IsBrowser(s) ? "B:" + CleanApp(s).ToLowerInvariant() : "A:" + CleanApp(s).ToLowerInvariant() + "|" + Path.GetFileName(s.Binary ?? ""));
        foreach (var g in groups)
        {
            var members = g.ToList(); int n = 1;
            foreach (var s in members)
            {
                string app = CleanApp(s), stem;
                if (IsBrowser(s)) stem = $"{app} tab {n}";
                else stem = members.Count > 1 ? $"{app} {n}" : app;
                string name = UsefulMediaName(s.MediaName) ? $"{stem} · {Shorten(s.MediaName)}" : stem;
                result.Add(new StreamEntry(s, name, stem));
                n++;
            }
        }
        return result.OrderByDescending(e => e.Node.Running).ThenBy(e => e.Stem, StringComparer.OrdinalIgnoreCase).ToList();
    }
    static string Shorten(string s) { s = s.Trim(); return s.Length > 60 ? s[..60] + "…" : s; }

    /// <summary>The name without the mutable " · title" part.</summary>
    public static string StemOf(string name) { int i = name.IndexOf(" · ", StringComparison.Ordinal); return i < 0 ? name : name[..i]; }

    /// <summary>Find the stream again after its node id changed. Same pid + app + media name wins; then pid + app when unambiguous
    /// (or only one running candidate); streams already taken by the other deck are skipped.</summary>
    public static PwNode? Resolve(IEnumerable<PwNode> candidates, StreamIdentity id, ISet<long>? takenSerials = null)
    {
        var c = candidates.Where(n => n.IsOutputStream && (takenSerials == null || !takenSerials.Contains(n.Serial))).ToList();
        var same = c.Where(n => n.ProcessId == id.ProcessId && n.AppName == id.AppName).ToList();
        if (same.Count == 0 && id.ProcessId <= 0) same = c.Where(n => n.AppName == id.AppName && n.Binary == id.Binary).ToList();
        if (same.Count == 0) return null;
        var exact = same.Where(n => n.MediaName == id.MediaName).ToList();
        if (exact.Count >= 1) return exact.OrderBy(n => n.Id).First();
        if (same.Count == 1) return same[0];
        var running = same.Where(n => n.Running).ToList();   // a tab that changed its title: the one running stream is it
        return running.Count == 1 ? running[0] : null;
    }
}
