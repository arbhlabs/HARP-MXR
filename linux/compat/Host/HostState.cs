using System.Drawing;
using System.Windows.Forms;

namespace MixDock.Compat.Host
{
    /// <summary>Process-wide input and environment state shared by the Control tree and the SDL host.</summary>
    internal static class HostState
    {
        public static Keys Modifiers;
        public static MouseButtons Buttons;
        public static Point MousePosition;
        private static string _clip = "";
        private static int _wakePending;
        internal static SdlHost? Host;                     // null = headless

        private static Rectangle? _monitor; private static bool _monitorTried;
        /// <summary>The "screen" of the single window world: the window's client rectangle; before a window exists, the monitor (SDL) or 1920x1080 when headless.</summary>
        public static Rectangle DisplayBounds
        {
            get
            {
                var w = UiWindow.Primary; if (w != null) return new Rectangle(0, 0, w.Width, w.Height);
                if (!_monitorTried && UiThread.IsUiThread) { _monitorTried = true; if (!ForcedHeadless) { var m = SdlHost.QueryDisplay(); if (m is { } r) _monitor = new Rectangle(0, 0, r.Width, r.Height); } }
                return _monitor ?? new Rectangle(0, 0, 1920, 1080);
            }
        }

        /// <summary>HARP_MXR_HEADLESS=1: never touch SDL; the Control tree renders into an offscreen Skia bitmap.</summary>
        public static bool ForcedHeadless => Environment.GetEnvironmentVariable("HARP_MXR_HEADLESS") is "1" or "true" or "yes";
        /// <summary>A --shot / --ui-check / --ui-preview run may fall back to headless when there is no display.</summary>
        public static bool ShotLikeRun
        {
            get
            {
                foreach (var a in Environment.GetCommandLineArgs()) if (a is "--shot" or "--ui-check" or "--ui-preview" or "--selftest") return true;
                return false;
            }
        }

        /// <summary>Thread-safe: wakes the UI loop out of SDL_WaitEventTimeout. Coalesced: at most one wake event is queued.</summary>
        public static void WakeHost()
        {
            var h = Host; if (h == null) return;
            if (Interlocked.Exchange(ref _wakePending, 1) == 0) h.PostWake();
        }
        internal static void WakeConsumed() => Interlocked.Exchange(ref _wakePending, 0);

        public static void ClipboardSet(string s) { _clip = s ?? ""; Host?.SetClipboard(_clip); }
        public static string ClipboardGet() { var h = Host; if (h != null) { var s = h.GetClipboard(); if (s != null) _clip = s; } return _clip; }
    }
}
