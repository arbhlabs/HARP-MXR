using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace MixDock.Compat.Host
{
    internal sealed partial class UiWindow
    {
        /// <summary>HARP_MXR_BENCH=N: after 3 s of running, render the full window N times (and a quarter-window region), print ms/frame to stderr and exit.</summary>
        internal static void StartBenchIfRequested()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("HARP_MXR_BENCH"), out int n) || n <= 0) return;
            var t = new System.Windows.Forms.Timer { Interval = 3000 };
            t.Tick += (_, _) =>
            {
                t.Stop();
                var w = Primary; if (w == null) { Application.Exit(); return; }
                var full = new Rectangle(0, 0, w.Width, w.Height); var part = new Rectangle(0, 0, w.Width / 2, w.Height / 2);
                w.RenderLayers(w._canvas, full);   // warm up
                var sw = Stopwatch.StartNew(); for (int i = 0; i < n; i++) w.RenderLayers(w._canvas, full); double fullMs = sw.Elapsed.TotalMilliseconds / n;
                sw.Restart(); for (int i = 0; i < n; i++) w.RenderLayers(w._canvas, part); double partMs = sw.Elapsed.TotalMilliseconds / n;
                Console.Error.WriteLine($"HARP_MXR_BENCH {w.Width}x{w.Height}: full repaint {fullMs:F2} ms/frame, quarter region {partMs:F2} ms/frame ({n} frames)");
                Application.Exit();
            };
            t.Start();
        }
    }
}
