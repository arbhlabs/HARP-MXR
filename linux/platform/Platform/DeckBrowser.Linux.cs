using System.Diagnostics;
using MixDock.Audio;
using MixDock.Linux;
using MixDock.Platform;

namespace MixDock.Linux
{
    /// <summary>Which PipeWire stream belongs to the browser HARP//MXR launched for a deck. A name cannot tell (Chrome is just "Google Chrome"), so the
    /// stream's process is matched instead: its application.process.id is the launched browser, one of its descendants (Chrome plays sound from a
    /// child "audio service" process) or any process started with this deck's --user-data-dir. Pure: /proc is injected.</summary>
    public static class DeckBrowserStreams
    {
        /// <summary>True when <paramref name="pid"/> is <paramref name="root"/>, below it in the process tree, or carries <paramref name="profileDir"/> on its command line.</summary>
        public static bool BelongsTo(int pid, int root, string profileDir, Func<int, int> parentOf, Func<int, string> cmdline)
        {
            if (pid <= 1) return false;
            string marker = "--user-data-dir=" + profileDir;
            for (int p = pid, hops = 0; p > 1 && hops < 32; hops++)
            {
                if (p == root) return true;
                if (cmdline(p).Contains(marker, StringComparison.Ordinal)) return true;
                p = parentOf(p);
            }
            return false;
        }

        /// <summary>The stream to connect: a RUNNING output stream of that browser, lowest node id first (a quiet or paused tab is not audio yet), or null.</summary>
        public static PwNode? Find(IEnumerable<PwNode> streams, int root, string profileDir, Func<int, int> parentOf, Func<int, string> cmdline) =>
            streams.Where(s => s.IsOutputStream && s.Running && BelongsTo(s.ProcessId, root, profileDir, parentOf, cmdline)).OrderBy(s => s.Id).FirstOrDefault();

        /// <summary>Parent pid from /proc/&lt;pid&gt;/stat (0 when the process is gone). The name field can hold spaces and brackets, so parse after the last ')'.</summary>
        public static int ProcParent(int pid)
        {
            try
            {
                string s = File.ReadAllText($"/proc/{pid}/stat");
                int i = s.LastIndexOf(')');
                var f = s[(i + 2)..].Split(' ');   // state ppid ...
                return int.Parse(f[1]);
            }
            catch { return 0; }
        }

        public static string ProcCmdline(int pid)
        {
            try { return File.ReadAllText($"/proc/{pid}/cmdline").Replace('\0', ' '); }
            catch { return ""; }
        }
    }
}

namespace MixDock
{
    public sealed partial class MainForm
    {
        /// <summary>Longest the deck waits for the browser to start playing before it gives up.</summary>
        const int BrowserWaitSeconds = 180;

        /// <summary>Linux BROWSER: a separate browser instance with its own profile (never the user's), then connect that instance's stream by process.</summary>
        private async Task LaunchDeckBrowserLinuxAsync(int d, BrowserInfo browser)
        {
            var panel = Panel(d); string deckName = DeckName(d);
            _browserWait[d]?.Cancel();
            var cts = _browserWait[d] = new CancellationTokenSource();
            var ct = cts.Token;
            EventHandler pickedOther = (_, _) => cts.Cancel();   // the user chose a source by hand: stop waiting and do not override it
            panel.Sources.SelectionChangeCommitted += pickedOther;
            try
            {
                panel.SetStatus("Opening browser…");
                var service = _deckBrowser!;
                var (launch, pid) = await Task.Run(() => service.Launch(browser, d, null), ct);
                SetMessage($"{browser.Name} opened for deck {deckName}. Play something in it and the deck connects on its own.");
                panel.SetStatus("Waiting for browser audio…");
                var until = DateTime.UtcNow.AddSeconds(BrowserWaitSeconds);
                while (!ct.IsCancellationRequested && !_closing && DateTime.UtcNow < until)
                {
                    await Task.Delay(1000, ct);
                    if (panel.Sources.DroppedDown) continue;
                    var apps = await Task.Run(AudioDiscovery.ActiveAudioProcesses, ct);
                    var graph = await Task.Run(() => PwGraph.Snapshot(), ct);
                    var node = DeckBrowserStreams.Find(graph.Streams, pid, launch.ProfileDir, DeckBrowserStreams.ProcParent, DeckBrowserStreams.ProcCmdline);
                    if (node is null) continue;
                    _a.SetApps(apps); _b.SetApps(apps);
                    var item = panel.Sources.Items.OfType<AudioApp>().FirstOrDefault(a => a.Pid == node.Id);
                    if (item is null) continue;   // stream is not in the picker yet (excluded or just gone): try again next second
                    panel.Sources.SelectedItem = item;
                    bool deckA = d == 0;
                    await ArmAsync(panel, deckA ? _engine.DeckA : _engine.DeckB, deckA ? _engine.DeckB : _engine.DeckA, deckA ? _takeoverA : _takeoverB);
                    return;
                }
                if (!ct.IsCancellationRequested && !_closing)
                {
                    panel.SetStatus("No browser audio yet");
                    SetMessage($"Deck {deckName} is still waiting. Play something in its browser window, then pick it in the list.", true);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Log.Write("DeckBrowser: " + ex.Message);
                panel.SetStatus("Could not open browser");
                SetMessage($"Could not open {browser.Name} for deck {deckName}.", true);
            }
            finally { panel.Sources.SelectionChangeCommitted -= pickedOther; }
        }
    }
}
