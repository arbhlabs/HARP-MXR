using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace MixDock.Compat.Host
{
    /// <summary>HARP_MXR_UISTATS=1: every 5 s one stderr line with frames painted, paint + present time, painted area and
    /// the controls that asked for the most repaints. This is how an idle window that keeps repainting is found.</summary>
    internal static class UiStats
    {
        public static readonly bool On = Environment.GetEnvironmentVariable("HARP_MXR_UISTATS") == "1";
        static readonly Dictionary<string, (int n, long area)> Who = new();
        static int _frames; static long _area, _paintTicks, _presentTicks, _last = Stopwatch.GetTimestamp();
        public static void Note(Control c, Rectangle r)
        {
            if (!On) return;
            string k = c.GetType().Name + (string.IsNullOrEmpty(c.Name) ? "" : ":" + c.Name);
            lock (Who) { Who.TryGetValue(k, out var v); Who[k] = (v.n + 1, v.area + (long)r.Width * r.Height); }
        }
        public static void Frame(List<Rectangle> dirty, long paintTicks, long presentTicks)
        {
            if (!On) return;
            _frames++; _paintTicks += paintTicks; _presentTicks += presentTicks; foreach (var d in dirty) _area += (long)d.Width * d.Height;
            long now = Stopwatch.GetTimestamp(); double s = (now - _last) / (double)Stopwatch.Frequency; if (s < 5) return;
            string top; lock (Who) { top = string.Join(", ", Who.OrderByDescending(p => p.Value.area).Take(8).Select(p => $"{p.Key} x{p.Value.n} {p.Value.area / 1000}k")); Who.Clear(); }
            double ms = 1000.0 / Stopwatch.Frequency;
            Console.Error.WriteLine($"UISTATS {_frames / s:F1} fps (presented {SdlHost.Presented}, unchanged {SdlHost.Skipped}), paint {_paintTicks * ms / Math.Max(1, _frames):F2} ms, present {_presentTicks * ms / Math.Max(1, _frames):F2} ms, {_area / Math.Max(1, _frames) / 1000}k px/frame | {top}");
            _frames = 0; _area = _paintTicks = _presentTicks = 0; _last = now;
        }
    }
}
