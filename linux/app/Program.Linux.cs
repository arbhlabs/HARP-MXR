using System.Runtime.InteropServices;
using MixDock.Linux;

namespace MixDock;

/// <summary>Entry point on Linux (replaces windows/src/MixDock/Program.cs, which is removed from this build in platform.props).
/// `--ctl` / `--version` / `--unmute-all` / `--selftest` never open a window. A second normal start finds the live control socket and only asks
/// the running app to come forward.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Contains("--version")) { Console.WriteLine($"HARP//MXR {System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.5.0"} (linux-x64)"); return 0; }
        if (args.Contains("--help") || args.Contains("-h")) { Console.WriteLine(Usage); return 0; }
        if (args.Contains("--print-labwc-keybinds"))
        {
            int ex = Array.IndexOf(args, "--exe");
            string exe = ex >= 0 && ex + 1 < args.Length ? args[ex + 1] : Environment.ProcessPath ?? "harp-mxr";
            Console.Out.Write(Platform.LabwcKeybinds.Print(Settings.AppConfig.Load().Hotkeys, exe, Console.Error));
            return 0;
        }
        int ctl = Array.IndexOf(args, "--ctl");
        if (ctl >= 0) return CtlClient.Run(args[(ctl + 1)..], Console.Out);

        if (args.Contains("--selftest") || args.Contains("--offline") || args.Contains("--probe"))
            return SelfTest.Run(args.Contains("--probe") ? args.SkipWhile(a => a != "--probe").ToArray() : args).GetAwaiter().GetResult();
        if (args.Contains("--unmute-all")) { Audio.AppRedirect.ClearSelf(); Audio.SessionTakeover.RecoverFromJournal(); Audio.AppRedirect.RecoverFromJournal(); return 0; }

        int ui = Array.IndexOf(args, "--ui-check");
        if (ui >= 0 && ui + 1 < args.Length)
        {
            MainForm.UiCheckDirectory = Path.GetFullPath(args[ui + 1]);
            Application.Run(new MainForm(true));
            return MainForm.UiCheckExitCode;
        }
        int shot = Array.IndexOf(args, "--shot");
        if (shot >= 0 && shot + 1 < args.Length && args.Contains("--ui-preview"))
        {
            MainForm.ShotPath = Path.GetFullPath(args[shot + 1]);
            MainForm.UiCheckDirectory = Path.ChangeExtension(MainForm.ShotPath, ".checks");
            Application.Run(new MainForm(true));
            return MainForm.UiCheckExitCode;
        }

        // single instance: a live control socket means HARP//MXR is already running
        string sock = XdgPaths.SocketPath();
        if (CtlServer.Probe(sock))
        {
            CtlServer.Send(sock, new[] { "raise" }, 3000);
            Console.Error.WriteLine("HARP//MXR is already running.");
            // A launcher that waits for a new window (the HARP Server TV tile does, for 45 s) gets one: a short notice with the
            // same app id. The running mixer and whatever it is playing are never restarted for a second press.
            if (args.Contains("--notice") && Environment.GetEnvironmentVariable("HARP_MXR_HEADLESS") != "1")
            {
                try
                {
                    var f = new Form { Text = "HARP//MXR", ClientSize = new Size(520, 150), BackColor = MixDock.Ui.Theme.Background, ForeColor = MixDock.Ui.Theme.Text, StartPosition = FormStartPosition.CenterScreen };
                    f.Controls.Add(new Label { Text = "HARP//MXR is already open", Font = MixDock.Ui.Theme.Font(20, true), ForeColor = MixDock.Ui.Theme.Amber, AutoSize = false, Bounds = new Rectangle(28, 34, 470, 36) });
                    f.Controls.Add(new Label { Text = "Your mix keeps playing. Bringing it to the front.", Font = MixDock.Ui.Theme.Font(12), ForeColor = MixDock.Ui.Theme.Text, AutoSize = false, Bounds = new Rectangle(28, 82, 470, 26) });
                    var t = new System.Windows.Forms.Timer { Interval = 2200 }; t.Tick += (_, _) => { t.Stop(); f.Close(); }; t.Start();
                    Application.Run(f);
                }
                catch (Exception ex) { Console.Error.WriteLine("notice window: " + ex.Message); }
            }
            return 0;
        }

        Log.Write("HARP//MXR start (linux)");
        try { System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; } catch { }   // no blocking gen-2 pause under the audio thread
        if (shot >= 0 && shot + 1 < args.Length) MainForm.ShotPath = args[shot + 1];
        MainForm.ShotAutoMix = args.Contains("--automix");
        int sk = Array.IndexOf(args, "--soak"); if (sk >= 0 && sk + 1 < args.Length && int.TryParse(args[sk + 1], out int soak)) MainForm.ShotSoak = soak;
        int so = Array.IndexOf(args, "--song"); if (so >= 0 && so + 1 < args.Length) MainForm.ShotSong = args[so + 1];
        int ai = Array.IndexOf(args, "--app"); if (ai >= 0 && ai + 1 < args.Length) MainForm.ShotApp = args[ai + 1];
        Audio.AppRedirect.ClearSelf();

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Write("ThreadException " + e.Exception);   // never a dialog: the log has it, the next tick carries on
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Write("UnhandledException " + e.ExceptionObject);
            try { Audio.TakeoverController.ReleaseAll(); } catch { }                              // the process is going down: every stream gets its output back
            try { OwnedChild.KillAll(); } catch { }
        };
        TaskScheduler.UnobservedTaskException += (_, e) => { Log.Write("UnobservedTaskException " + e.Exception); e.SetObserved(); };

        // systemd stop, Ctrl+C, terminal hangup: close the window the normal way (streams restored, children stopped); a stuck close is forced after 10 s
        var regs = new[] { PosixSignal.SIGTERM, PosixSignal.SIGINT, PosixSignal.SIGHUP }
            .Select(s => PosixSignalRegistration.Create(s, ctx => { ctx.Cancel = true; MainForm.RequestQuit($"signal {s}"); })).ToArray();
        try { Application.Run(new MainForm(args.Contains("--ui-preview"))); }
        finally { foreach (var r in regs) r.Dispose(); }
        return 0;
    }

    private const string Usage = @"HARP//MXR for Linux
  harp-mxr                          open the mixer (one instance; a second start only raises the first;
                                    with --notice it also shows a 2 s ""already open"" window for launchers that wait for one)
  harp-mxr --ctl <command>          talk to the running mixer, print the JSON reply, exit 0/1 (no window)
      status | sources | source <a|b> <id|name> | release <a|b> | load <a|b> <file> | play|pause <a|b>
      pause-all [toggle|pause|resume] | crossfader <0..1> | master <0..1> | focus <a|b> | automix on|off | mix-now | skip
      output [sink] | action <ActionName> | raise | quit
  harp-mxr --print-labwc-keybinds [--exe <path>]   print one labwc <keybind> per configured hotkey (AppConfig.Hotkeys; defaults without a config)
  harp-mxr --unmute-all             put every stream HARP//MXR moved back where it was, then exit
  harp-mxr --selftest | --offline   headless DSP / file-deck checks
  harp-mxr --version
Environment: HARP_MXR_NODE_PREFIX (node + socket prefix, for tests), HARP_MXR_OUTPUT (force the output sink), XDG_CONFIG_HOME, XDG_DATA_HOME, XDG_RUNTIME_DIR.";
}
