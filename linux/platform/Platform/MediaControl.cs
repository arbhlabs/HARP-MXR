using MixDock.Audio;
using MixDock.Linux;

namespace MixDock.Platform;

public enum MediaResult { Done, NoSession, Refused }

/// <summary>Play / pause a source app through MPRIS (the same control as the media keys), matched to the deck's PipeWire stream by process id / name.</summary>
public static class MediaControl
{
    static (MprisPlayer Player, List<MprisPlayer> All)? Find(string? name, bool wantPause)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var entry = AudioDiscovery.EntryFor(name);
        var all = Mpris.List();
        if (all.Count == 0) return null;
        var parents = ProcTree.ReadParents();
        StreamTarget t = entry != null
            ? new StreamTarget(entry.Node.ProcessId, entry.Node.Binary, entry.Node.AppName, entry.Node.MediaName, entry.Stem)
            : new StreamTarget(0, name, name, "", name);
        var anc = t.ProcessId > 0 ? ProcTree.Ancestors(t.ProcessId, parents) : new List<int>();
        int i = Mpris.Pick(all, t, anc, pid => ProcTree.Ancestors(pid, parents), wantPause);
        return i < 0 ? null : (all[i], all);
    }

    public static async Task<(MediaResult Result, string? AppId)> SetPlayingAsync(string? processName, bool play)
    {
        if (string.IsNullOrWhiteSpace(processName)) return (MediaResult.NoSession, null);
        try
        {
            return await Task.Run(() =>
            {
                if (Find(processName, wantPause: !play) is not { } f) return (MediaResult.NoSession, (string?)null);
                bool ok = Mpris.Call(f.Player.BusName, play ? "Play" : "Pause");
                return (ok ? MediaResult.Done : MediaResult.Refused, f.Player.AppId);
            });
        }
        catch (Exception e) { Log.Write("MediaControl: " + e.Message); return (MediaResult.NoSession, null); }
    }

    /// <summary>Seconds left in the track a source app plays (null when the app publishes no length).</summary>
    public static async Task<double?> GetRemainingAsync(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return null;
        try
        {
            return await Task.Run(() =>
            {
                if (Find(processName, wantPause: true) is not { } f || f.Player.LengthSec < 20) return (double?)null;
                double? pos = Mpris.Position(f.Player.BusName);
                if (pos == null) return null;
                double left = f.Player.LengthSec - pos.Value;
                return left is > 0 and < 6 * 3600 ? left : (double?)null;
            });
        }
        catch (Exception e) { Log.Write("MediaControl timeline: " + e.Message); return null; }
    }

    /// <summary>Title, artist, album, length and position of what a source app plays, from its MPRIS player.</summary>
    public static async Task<NowPlaying?> GetNowPlayingAsync(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return null;
        try
        {
            return await Task.Run(() =>
            {
                if (Find(processName, wantPause: true) is not { } f || string.IsNullOrWhiteSpace(f.Player.Title)) return (NowPlaying?)null;
                double? pos = Mpris.Position(f.Player.BusName);
                return new NowPlaying(new TrackMetadata(f.Player.Title, f.Player.Artist, f.Player.Album, f.Player.LengthSec), pos);
            });
        }
        catch (Exception e) { Log.Write("MediaControl now playing: " + e.Message); return null; }
    }
}
