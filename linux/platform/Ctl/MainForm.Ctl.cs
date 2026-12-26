using System.Diagnostics;
using System.Globalization;
using MixDock.Audio;
using MixDock.Linux;
using MixDock.Platform;
using MixDock.Ui;

namespace MixDock;

/// <summary>Linux half of MainForm: the control socket (`harp-mxr --ctl ...`), the stand-in for Windows' global hotkeys, and the JSON status.
/// Every command that touches the UI or the engine state runs on the UI thread, like a click would.</summary>
public sealed partial class MainForm
{
    CtlServer? _ctlServer;
    static volatile MainForm? _instance;

    /// <summary>Close the window the normal way from any thread (SIGTERM, ctl quit); forced after 10 s so a stuck shutdown cannot strand a stream on a deck sink.</summary>
    internal static void RequestQuit(string why)
    {
        Log.Write("quit requested: " + why);
        var f = _instance;
        _ = Task.Delay(10000).ContinueWith(_ => HardExit());
        if (f == null || f.IsDisposed) { HardExit(); return; }
        try { f.BeginInvoke(new Action(f.Close)); } catch { HardExit(); }
    }

    static readonly Stopwatch Uptime = Stopwatch.StartNew();

    /// <summary>Called once from Shown (not in UI preview): clean up what a crashed run left, then open the control socket.</summary>
    private void LinuxStartup()
    {
        _instance = this;
        try { int n = OwnedChild.SweepOrphans(LinuxEnv.NodePrefix); if (n > 0) Log.Write($"startup: {n} orphaned pw-cat processes killed"); } catch { }
        try
        {
            _ctlServer = new CtlServer(XdgPaths.SocketPath(), CtlHandleAsync);
            if (_ctlServer.Start()) Log.Write("control socket " + _ctlServer.Path);
            else { Log.Write("control socket is owned by another instance; this one has none"); _ctlServer.Dispose(); _ctlServer = null; }
        }
        catch (Exception ex) { Log.Write("control socket: " + ex.Message); _ctlServer = null; }
    }

    /// <summary>Called from OnFormClosing: the socket goes first so nobody sends commands into a closing app.</summary>
    private void LinuxShutdown()
    {
        try { _ctlServer?.Dispose(); } catch { }
        _ctlServer = null;
    }

    // ---- helpers
    private Task<T> OnUi<T>(Func<T> f)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (_closing || IsDisposed) { tcs.SetException(new InvalidOperationException("HARP//MXR is closing")); return tcs.Task; }
        BeginInvoke(new Action(() => { try { tcs.SetResult(f()); } catch (Exception ex) { tcs.SetException(ex); } }));
        return tcs.Task;
    }
    private Task<T> OnUiAsync<T>(Func<Task<T>> f)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (_closing || IsDisposed) { tcs.SetException(new InvalidOperationException("HARP//MXR is closing")); return tcs.Task; }
        BeginInvoke(new Action(async () => { try { tcs.SetResult(await f()); } catch (Exception ex) { tcs.SetException(ex); } }));
        return tcs.Task;
    }
    private static Dictionary<string, object?> D(params (string K, object? V)[] kv) { var d = new Dictionary<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }
    private static int ParseDeck(string? s) => s?.Trim().ToLowerInvariant() switch
    {
        "a" or "0" => 0, "b" or "1" => 1,
        _ => throw new ArgumentException($"deck must be a or b, not '{s}'")
    };
    private static string DeckLetter(int d) => d == 0 ? "a" : "b";
    private TakeoverController Takeover(int d) => d == 0 ? _takeoverA : _takeoverB;
    private static string Arg(string[] a, int i, string what) => a.Length > i && a[i].Length > 0 ? a[i] : throw new ArgumentException($"missing {what}");
    private static double ParseNumber(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && double.IsFinite(v) ? v : throw new ArgumentException($"'{s}' is not a number");

    // ---- dispatcher
    private async Task<string> CtlHandleAsync(string[] a)
    {
        string cmd = a[0].ToLowerInvariant();
        try
        {
            switch (cmd)
            {
                case "ping": return CtlServer.Ok(D(("pong", true)));
                case "version": return CtlServer.Ok(D(("version", VersionText())));
                case "like":
                {
                    // 2026-12-26 Spotify LIKE for the current track (HARP Connect); "like on" / "like off" force the state
                    var (lok, liked, lon) = await OnUiAsync(() => CtlSpotifyLikeAsync(a.Length > 1 ? a[1].ToLowerInvariant() : null));
                    return CtlServer.Ok(D(("ok", lok), ("liked", liked), ("on", lon)));
                }
                case "status": return CtlServer.Ok(await OnUi(StatusObject));
                case "sources": return CtlServer.Ok(D(("sources", await Task.Run(SourcesList))));
                case "source":
                case "pick":
                {
                    int d = ParseDeck(Arg(a, 1, "deck (a|b)"));
                    string key = string.Join(' ', a.Skip(2)).Trim();
                    if (key.Length == 0) throw new ArgumentException("missing source id or name");
                    return CtlServer.Ok(await OnUiAsync(() => CtlSourceAsync(d, key)));
                }
                case "release": return CtlServer.Ok(await OnUiAsync(() => CtlReleaseAsync(ParseDeck(Arg(a, 1, "deck (a|b)")))));
                case "load":
                {
                    int d = ParseDeck(Arg(a, 1, "deck (a|b)"));
                    string path = string.Join(' ', a.Skip(2)).Trim();
                    if (path.Length == 0) throw new ArgumentException("missing file path");
                    return CtlServer.Ok(await OnUiAsync(() => CtlLoadAsync(d, path)));
                }
                case "play": case "pause":
                {
                    if (cmd == "pause" && a.Length == 1) { await OnUi(() => { ApplyAction("PauseAll"); return 0; }); return CtlServer.Ok(); }
                    int d = ParseDeck(Arg(a, 1, "deck (a|b)"));
                    return CtlServer.Ok(await OnUi(() => CtlTransport(d, cmd == "play")));
                }
                case "pause-all":
                {
                    string mode = a.Length > 1 ? a[1].ToLowerInvariant() : "toggle";
                    return CtlServer.Ok(await OnUi(() => CtlPauseAll(mode)));
                }
                case "crossfader":
                {
                    double v = ParseNumber(Arg(a, 1, "value 0..1"));
                    return CtlServer.Ok(await OnUi(() => { _cross.Value = (int)Math.Round(Math.Clamp(v <= 1 ? v * 100 : v, 0, 100)); return D(("crossfader", _engine.Mixer.Crossfader)); }));
                }
                case "master":
                {
                    double v = ParseNumber(Arg(a, 1, "value 0..1"));
                    return CtlServer.Ok(await OnUi(() => { _master.Value = (int)Math.Round(Math.Clamp(v <= 1 ? v * 100 : v, 0, 100)); return D(("master", _engine.Mixer.Master)); }));
                }
                case "focus":
                {
                    int d = ParseDeck(Arg(a, 1, "deck (a|b)"));
                    return CtlServer.Ok(await OnUi(() => { ApplyAction(d == 0 ? "FocusA" : "FocusB"); return D(("focus", DeckLetter(_focus))); }));
                }
                case "automix":
                {
                    string m = a.Length > 1 ? a[1].ToLowerInvariant() : "toggle";
                    return CtlServer.Ok(await OnUi(() =>
                    {
                        bool want = m switch { "on" or "1" or "true" => true, "off" or "0" or "false" => false, "toggle" => !_autoBar.On, _ => throw new ArgumentException("automix on|off|toggle") };
                        if (_autoBar.On != want) ApplyAction("AutoMix");
                        return D(("on", _autoMix?.Enabled ?? false));
                    }));
                }
                case "mix-now": return CtlServer.Ok(await OnUi(() => { ApplyAction("AutoMix.Now"); return D(("on", _autoMix?.Enabled ?? false)); }));
                case "skip": return CtlServer.Ok(await OnUi(() => { ApplyAction("AutoMix.Skip"); return D(("on", _autoMix?.Enabled ?? false)); }));
                case "action":
                {
                    // any controller / hotkey action name (ActionCatalog); the same path a Windows hotkey takes: a tap, pads get their release at once
                    string act = Arg(a, 1, "action name");
                    return CtlServer.Ok(await OnUi(() => { Dispatch(act, true); if (act.Contains("Pad:")) Dispatch(act, false); return D(("action", act)); }));
                }
                case "output": return CtlServer.Ok(await OnUiAsync(() => CtlOutputAsync(a.Length > 1 ? string.Join(' ', a.Skip(1)) : null)));
                case "raise": return CtlServer.Ok(await OnUi(() => { BringToFront(); return D(("raised", true)); }));
                case "quit":
                {
                    RequestQuit("ctl quit");
                    return CtlServer.Ok(D(("quitting", true)));
                }
                default: return CtlServer.Fail($"unknown command '{a[0]}'");
            }
        }
        catch (ArgumentException ex) { return CtlServer.Fail(ex.Message); }
        catch (Exception ex) { Log.Write($"ctl {cmd}: {ex}"); return CtlServer.Fail(ex.Message); }
    }

    /// <summary>Last resort when a quit did not finish: give every stream back, stop every child, leave.</summary>
    internal static void HardExit()
    {
        try { TakeoverController.ReleaseAll(); } catch { }
        try { OwnedChild.KillAll(); } catch { }
        Environment.Exit(0);
    }

    private static string VersionText() => System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.5.0";

    // ---- commands
    private List<object> SourcesList()
    {
        var apps = AudioDiscovery.ActiveAudioProcesses();
        var l = new List<object>();
        foreach (var app in apps)
        {
            var e = AudioDiscovery.EntryForNode(app.Pid);
            int deck = _engine.DeckA.ActivePid == app.Pid ? 0 : _engine.DeckB.ActivePid == app.Pid ? 1 : -1;
            l.Add(D(("id", app.Pid), ("name", app.Name), ("app", e?.Node.AppName), ("node", e?.Node.Name), ("media", e?.Node.MediaName), ("binary", e?.Node.Binary),
                ("pid", e?.Node.ProcessId), ("running", app.Playing), ("deck", deck < 0 ? null : DeckLetter(deck))));
        }
        return l;
    }

    /// <summary>A stream by node id, or by case-insensitive name: exact name / node name beats a substring of the name, which beats a substring of
    /// the app, binary or media title; running streams win ties.</summary>
    internal static AudioApp? ResolveApp(IReadOnlyList<AudioApp> apps, string key)
    {
        if (int.TryParse(key, out int id) && apps.FirstOrDefault(a => a.Pid == id) is { } byId) return byId;
        int Score(AudioApp a)
        {
            var n = AudioDiscovery.EntryForNode(a.Pid)?.Node;
            bool Eq(string? s) => !string.IsNullOrEmpty(s) && s.Equals(key, StringComparison.OrdinalIgnoreCase);
            bool Has(string? s) => !string.IsNullOrEmpty(s) && s.Contains(key, StringComparison.OrdinalIgnoreCase);
            if (Eq(a.Name) || Eq(n?.Name) || Eq(n?.AppName)) return 30;
            if (Has(a.Name)) return 20;
            if (Has(n?.Name) || Has(n?.AppName) || Has(n?.Binary) || Has(n?.MediaName)) return 10;
            return 0;
        }
        return apps.Select(a => (a, s: Score(a))).Where(x => x.s > 0).OrderByDescending(x => x.s).ThenByDescending(x => x.a.Playing).FirstOrDefault().a;
    }

    private async Task<Dictionary<string, object?>> CtlSourceAsync(int d, string key)
    {
        if (_preview) throw new InvalidOperationException("audio is off in UI preview");
        var apps = await Task.Run(AudioDiscovery.ActiveAudioProcesses);
        var app = ResolveApp(apps, key) ?? throw new ArgumentException($"no live source matches '{key}'");
        var panel = Panel(d);
        panel.SetApps(apps);
        panel.Sources.SelectedItem = panel.Sources.Items.Cast<object>().OfType<AudioApp>().FirstOrDefault(x => x.Pid == app.Pid);
        if (panel.SelectedApp?.Pid != app.Pid) throw new InvalidOperationException("the source list changed, try again");
        await ArmAsync(panel, Source(d), Source(1 - d), Takeover(d));
        if (Source(d).ActivePid != app.Pid) throw new InvalidOperationException(_message.Text);
        var live = Source(d).Live;
        return D(("deck", DeckLetter(d)), ("source", app.Name), ("id", app.Pid), ("silenced", Takeover(d).RawSilenced), ("sink", live?.SinkName), ("output", _engine.OutputName));
    }

    private async Task<Dictionary<string, object?>> CtlReleaseAsync(int d)
    {
        await _audioChanges.WaitAsync();
        try { Takeover(d).Release(); await Source(d).StopAsync(); ClearLivePause(d); }
        finally { _audioChanges.Release(); }
        Panel(d).SetStatus("Choose an app to start");
        Panel(d).Sources.SelectedIndex = -1;
        return D(("deck", DeckLetter(d)), ("released", true));
    }

    private async Task<Dictionary<string, object?>> CtlLoadAsync(int d, string path)
    {
        path = System.IO.Path.GetFullPath(path);
        if (!File.Exists(path)) throw new FileNotFoundException($"file not found: {path}");
        await LoadSongAsync(Panel(d), Source(d), Takeover(d), d, path);
        var s = Source(d);
        if (!s.IsFile || !string.Equals(s.FilePath, path, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(_message.Text);
        return D(("deck", DeckLetter(d)), ("file", path), ("duration_s", Math.Round(s.Duration.TotalSeconds, 2)), ("paused", s.Paused), ("auto_mix_cued", s.AutoMixCued));
    }

    private Dictionary<string, object?> CtlTransport(int d, bool play)
    {
        var s = Source(d);
        if (s.IsFile) { if (play && s.Ended) s.SeekTo(TimeSpan.Zero); s.Paused = !play; }
        else if (s.ActivePid is > 0) _ = SetLivePausedAsync(d, !play);
        else throw new InvalidOperationException($"deck {DeckLetter(d)} has no source");
        return D(("deck", DeckLetter(d)), ("paused", !play));
    }

    private Dictionary<string, object?> CtlPauseAll(string mode)
    {
        bool anyPlaying = Enumerable.Range(0, 2).Any(x => (Source(x).IsFile || Source(x).ActivePid is > 0) && !DeckIsPaused(x));
        // toggle = the hotkey (pauses when anything plays, else resumes); pause / resume never undo themselves
        if (mode == "toggle" || (mode == "pause" && anyPlaying) || (mode == "resume" && !anyPlaying)) ApplyAction("PauseAll");
        else if (mode is not ("pause" or "resume")) throw new ArgumentException("pause-all [toggle|pause|resume]");
        return D(("paused", new[] { DeckIsPaused(0), DeckIsPaused(1) }));
    }

    private async Task<Dictionary<string, object?>> CtlOutputAsync(string? name)
    {
        var outs = AudioDiscovery.Outputs();
        if (name != null)
        {
            var o = outs.FirstOrDefault(x => x.Id == name) ?? outs.FirstOrDefault(x => x.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"no output matches '{name}'");
            if (!OutputPolicy.IsAllowed(o, _takeoverA.SinkId, _takeoverB.SinkId)) throw new InvalidOperationException($"'{o.Name}' is not allowed as an output");
            _outputs.SelectedItem = _outputs.Items.Cast<object>().OfType<OutputEndpoint>().FirstOrDefault(x => x.Id == o.Id) ?? (object)o;
            OutputPolicy.PreferredId = o.Id;
            await _audioChanges.WaitAsync();
            try { await _engine.SetOutputAsync(o.Id); } finally { _audioChanges.Release(); }
        }
        return D(("output", _engine.OutputName), ("id", _engine.OutputId), ("available", outs.Select(x => D(("id", x.Id), ("name", x.Name))).ToList()));
    }

    // ---- status
    private Dictionary<string, object?> StatusObject()
    {
        try { Gamepad.Poll(); } catch { }
        var decks = new List<object>();
        for (int d = 0; d < 2; d++)
        {
            var s = Source(d); var r = Reader(d); var live = s.Live;
            string kind = s.IsFile ? "file" : s.ActivePid is > 0 ? "live" : "none";
            bool paused = kind != "none" && DeckIsPaused(d);
            decks.Add(D(("deck", DeckLetter(d)), ("kind", kind), ("source", kind == "file" ? s.FileName : (Panel(d).SelectedApp?.Name ?? (string.IsNullOrEmpty(live?.Label) ? null : live!.Label))), ("file", s.FilePath),
                ("level", Math.Round(d == 0 ? _engine.A.Peak : _engine.B.Peak, 4)),
                ("paused", paused), ("playing", kind != "none" && !paused && !(s.IsFile && s.Ended)), ("muted", Panel(d).Muted),
                ("position_s", s.IsFile ? Math.Round(s.Position.TotalSeconds, 2) : null), ("duration_s", s.IsFile ? Math.Round(s.Duration.TotalSeconds, 2) : null),
                ("node", live?.NodeId), ("silenced", live?.Silenced), ("waiting_for_stream", live?.Waiting), ("reattaches", live?.Reattaches), ("sink", live != null ? live.SinkName : null),
                ("buffered_ms", r.BufferedMs), ("underruns", r.Underruns), ("overruns", r.Overruns), ("discontinuities", s.Discontinuities), ("captured_kb", s.TotalBytes / 1024)));
        }
        double fxAmount = Math.Max(Fx(0).State.Amount, Fx(1).State.Amount);
        // stick / pad FX run through the FX rig, not the classic single-effect slot: report whichever is louder
        string fxLead = "";
        foreach (var st in _rig.Sticks.Values) if (st.Active && st.Amount > fxAmount) { fxAmount = st.Amount; fxLead = FxCatalog.Name(st.LeadFx); }
        var pads = new List<object>();
        for (int sl = 0; sl < SdlPads.SlotCount; sl++) if (SdlPads.NameOf(sl).Length > 0) pads.Add(D(("slot", sl), ("name", SdlPads.NameOf(sl)), ("id", SdlPads.Identity(sl)), ("remote", sl == MixDock.Linux.RemotePad.Slot)));
        int mixerSlot = Gamepad.Slot, fxSlot = Gamepad.SlotOf(PadRole.FxPad);
        var player = _engine.OutputPlayer;
        long rss = 0; try { rss = long.Parse(File.ReadAllText("/proc/self/statm").Split(' ')[1]) * Environment.SystemPageSize; } catch { }
        return D(("version", VersionText()), ("pid", Environment.ProcessId), ("uptime_s", (long)Uptime.Elapsed.TotalSeconds),
            ("decks", decks), ("crossfader", Math.Round(_engine.Mixer.Crossfader, 4)), ("master", Math.Round(_engine.Mixer.Master, 3)), ("mute", _engine.Mixer.Mute),
            ("focus", DeckLetter(_focus).ToUpperInvariant()),
            ("fx", D(("effect", _fx.ToString()), ("active", fxAmount > 0.001 ? (fxLead != "" ? fxLead : _fx.ToString()) : ""), ("amount", Math.Round(fxAmount, 3)), ("freeze", _fxFreeze))),
            ("automix", D(("on", _autoMix?.Enabled ?? false))),
            ("controller", D(("connected", pads.Count), ("mixer", mixerSlot >= 0 ? SdlPads.NameOf(mixerSlot) : null), ("fx_pad", fxSlot >= 0 ? SdlPads.NameOf(fxSlot) : null),
                ("pads", pads), ("error", SdlPads.LastError))),
            ("output", D(("name", _engine.OutputName), ("id", _engine.OutputId), ("cue", _engine.CueName),
                ("restarts", player?.Restarts), ("frames_written", player?.FramesWritten), ("error", player?.LastError))),
            ("spotify", _spotify == null ? null : D(("reachable", _spotify.Reachable), ("state", _spotify.Now?.State), ("title", _spotify.Now?.Title), ("liked", _spotify.Now?.Liked))),
            ("children", OwnedChild.Count), ("rss_mb", rss / 1048576));
    }
}
