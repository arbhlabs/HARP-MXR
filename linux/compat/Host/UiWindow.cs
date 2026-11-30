using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using SkiaSharp;

namespace MixDock.Compat.Host
{
    /// <summary>
    /// The one window of the process. It owns a single Skia backing bitmap, a stack of top-level layers (the root form, overlay dialogs, popups) and routes
    /// input to the Control tree. With Host == null it is headless: the same tree, no SDL, no presentation.
    /// </summary>
    internal sealed partial class UiWindow
    {
        public static UiWindow? Primary { get; private set; }
        public SdlHost? Host { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public Form? Root { get; private set; }
        /// <summary>Layers bottom to top. Layers[0] is the root form.</summary>
        public readonly List<Control> Layers = new();
        public Control? FocusedControl { get; private set; }
        public Control? CaptureControl { get; private set; }
        public bool IsHeadless => Host == null;

        private SKBitmap _back; private SKCanvas _canvas; private SKColorType _ct = SKColorType.Bgra8888;
        private readonly object _dl = new();
        private readonly List<Rectangle> _rects = new(); private bool _hasDirty;
        private long _lastPaint;
        private static readonly double TicksPerMs = Stopwatch.Frequency / 1000.0;

        private UiWindow(int w, int h)
        {
            Width = Math.Max(1, w); Height = Math.Max(1, h);
            _back = new SKBitmap(new SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul)); _canvas = new SKCanvas(_back);
        }

        // ------------------------------------------------------------------ creation
        /// <summary>Make `root` the root of the window (creating the window and its SDL host, or the headless surface).</summary>
        internal static UiWindow Create(Form root)
        {
            var w = new UiWindow(root.Width, root.Height);
            Primary = w; w.Root = root;
            if (!HostState.ForcedHeadless)
            {
                string? err = null;
                try
                {
                    bool hidden = root.OffscreenRequested;
                    w.Host = SdlHost.TryCreate(w, root.Text, hidden, out err);
                    HostState.Host = w.Host;
                    if (w.Host != null && w.Host.BackingColorType != w._ct) w.Realloc(w.Host.BackingColorType);
                }
                catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { err = ex.Message; }
                if (w.Host == null)
                {
                    if (!HostState.ShotLikeRun) { Primary = null; throw new InvalidOperationException("HARP//MXR could not open a window (SDL2: " + err + "). Set HARP_MXR_HEADLESS=1 for off-screen rendering."); }
                    Console.Error.WriteLine("HARP//MXR: no display (" + err + "), rendering off-screen.");
                }
            }
            w.Invalidate(new Rectangle(0, 0, w.Width, w.Height));
            return w;
        }

        // ------------------------------------------------------------------ layers
        internal void AddLayer(Control c)
        {
            if (Layers.Contains(c)) return;
            Layers.Add(c); c._window = this;
            Invalidate(LayerBounds(c));
        }
        internal void RemoveLayer(Control c)
        {
            int i = Layers.IndexOf(c); if (i < 0) return;
            Layers.RemoveAt(i);
            Invalidate(LayerBounds(c));
            if (FocusedControl != null && c.Contains(FocusedControl)) FocusedControl = null;
            if (CaptureControl != null && c.Contains(CaptureControl)) CaptureControl = null;
            if (_hover != null && c.Contains(_hover)) _hover = null;
            if (c == Root) { Root = null; }
        }
        internal Rectangle LayerBounds(Control c) => c == Root ? new Rectangle(0, 0, Width, Height) : c.Bounds;
        internal void Raise(Control c)
        {
            int i = Layers.IndexOf(c); if (i <= 0 || c is Form { IsWindowRoot: true }) return;
            // popups stay above forms; a form is raised to just below the first popup
            Layers.RemoveAt(i);
            int at = Layers.Count; while (at > 0 && Layers[at - 1].IsPopup && !c.IsPopup) at--;
            Layers.Insert(at, c); Invalidate(LayerBounds(c));
        }
        internal int ModalIndex { get { for (int i = Layers.Count - 1; i >= 0; i--) if (Layers[i] is Form { IsModal: true }) return i; return -1; } }
        internal Control? TopForm { get { for (int i = Layers.Count - 1; i >= 0; i--) if (!Layers[i].IsPopup) return Layers[i]; return null; } }

        /// <summary>Called when a control leaves the tree or is disposed.</summary>
        internal void ControlRemoved(Control c)
        {
            if (FocusedControl != null && (FocusedControl == c || c.Contains(FocusedControl))) FocusedControl = null;
            if (CaptureControl != null && (CaptureControl == c || c.Contains(CaptureControl))) CaptureControl = null;
            if (_hover != null && (_hover == c || c.Contains(_hover))) _hover = null;
            if (_tipTarget != null && (_tipTarget == c || c.Contains(_tipTarget))) HideTip();
            if (Layers.Contains(c)) RemoveLayer(c);
        }

        private void Realloc(SKColorType ct)
        {
            _ct = ct; _canvas.Dispose(); _back.Dispose();
            _back = new SKBitmap(new SKImageInfo(Width, Height, _ct, SKAlphaType.Premul)); _canvas = new SKCanvas(_back);
        }

        // ------------------------------------------------------------------ size
        /// <summary>The window's size changed (SDL resize, or the root form asked for it).</summary>
        internal void Resize(int w, int h, bool fromHost)
        {
            w = Math.Max(1, w); h = Math.Max(1, h);
            if (w == Width && h == Height) return;
            Width = w; Height = h;
            _canvas.Dispose(); _back.Dispose();
            _back = new SKBitmap(new SKImageInfo(w, h, _ct, SKAlphaType.Premul)); _canvas = new SKCanvas(_back);
            if (!fromHost) Host?.SetSize(w, h);
            if (Root != null && (Root.Width != w || Root.Height != h)) Root.SetBoundsInternal(0, 0, w, h);
            foreach (var l in Layers.ToArray()) if (l != Root && !l.IsPopup) ClampLayer(l);
            Invalidate(new Rectangle(0, 0, w, h));
            if (UiStats.On) Console.Error.WriteLine($"UISTATS resize {w}x{h} fromHost={fromHost} root={Root?.Bounds} client={Root?.ClientSize} children=[{string.Join("; ", (Root?.Controls.Cast<Control>() ?? Array.Empty<Control>()).Take(4).Select(c => c.GetType().Name + " " + c.Bounds + " dock=" + c.Dock))}]");
        }
        internal void ClampLayer(Control l)
        {
            var b = l.Bounds; int x = Math.Max(0, Math.Min(b.X, Width - Math.Min(b.Width, Width))), y = Math.Max(0, Math.Min(b.Y, Height - Math.Min(b.Height, Height)));
            if (x != b.X || y != b.Y) l.SetBoundsInternal(x, y, b.Width, b.Height);
        }

        // ------------------------------------------------------------------ invalidation + painting
        public bool NeedsPaint { get { lock (_dl) return _hasDirty; } }
        /// <summary>Shortest time between two frames. 30 fps by default: the waveforms scroll every frame, and on a small box the
        /// difference to 60 fps is one more CPU core. HARP_MXR_FPS=60 restores the Windows rate.</summary>
        private static readonly int FrameMs = 1000 / Math.Clamp(int.TryParse(Environment.GetEnvironmentVariable("HARP_MXR_FPS"), out int f) ? f : 30, 5, 120);
        public int MsUntilFrame()
        {
            if (Host == null) return 0;
            long el = Stopwatch.GetTimestamp() - _lastPaint;
            int ms = (int)(FrameMs - el / TicksPerMs);
            return ms > 0 ? ms : 0;
        }
        public void Invalidate(Rectangle r)
        {
            r = Rectangle.Intersect(r, new Rectangle(0, 0, Width, Height));
            if (r.Width <= 0 || r.Height <= 0) return;
            bool wake;
            lock (_dl) { AddDirty(r); wake = !_hasDirty; _hasDirty = true; }
            if (wake && !UiThread.IsUiThread) UiThread.WakeUp();
        }
        /// <summary>Dirty rectangles: nearby or overlapping ones merge, distant ones stay apart (cost is per area painted); more than 40 collapse to their union (a meter, a jog wheel and a label in three corners must not repaint the whole window).</summary>
        private void AddDirty(Rectangle r)
        {
            for (int i = 0; i < _rects.Count; i++)
            {
                var o = _rects[i]; var u = Rectangle.Union(o, r);
                long ua = (long)u.Width * u.Height, sum = (long)o.Width * o.Height + (long)r.Width * r.Height;
                if (ua <= sum * 5 / 4) { r = u; _rects.RemoveAt(i); i = -1; }
            }
            _rects.Add(r);
            if (_rects.Count > 40) { var u = _rects[0]; for (int i = 1; i < _rects.Count; i++) u = Rectangle.Union(u, _rects[i]); _rects.Clear(); _rects.Add(u); }
        }
        private bool TakeDirty(List<Rectangle> into) { lock (_dl) { into.Clear(); into.AddRange(_rects); _rects.Clear(); bool h = _hasDirty; _hasDirty = false; return h; } }
        public void PaintNow() { if (Host == null) { TakeDirty(_frame); return; } PaintFrame(); }
        private readonly List<Rectangle> _frame = new();

        private static readonly string? _dumpPath = Environment.GetEnvironmentVariable("HARP_MXR_DUMP"); private long _lastDump;
        public void PaintFrame()
        {
            if (!TakeDirty(_frame) || _frame.Count == 0) return;
            _lastPaint = Stopwatch.GetTimestamp();
            if (Host == null) return;       // headless: nothing consumes the window surface; DrawToBitmap / Snapshot render on demand
            long t0 = Stopwatch.GetTimestamp();
            foreach (var d in _frame) RenderLayers(_canvas, d);
            long t1 = Stopwatch.GetTimestamp();
            Host.Present(_back, _frame);
            if (UiStats.On) UiStats.Frame(_frame, t1 - t0, Stopwatch.GetTimestamp() - t1);
            // HARP_MXR_DUMP=<file.png>: the backing bitmap as painted, every 3 s (tells a paint fault from a present fault)
            if (_dumpPath != null && Stopwatch.GetElapsedTime(_lastDump).TotalSeconds > 3)
            {
                _lastDump = Stopwatch.GetTimestamp();
                try { using var img = SKImage.FromBitmap(_back); using var data = img.Encode(SKEncodedImageFormat.Png, 90); File.WriteAllBytes(_dumpPath, data.ToArray()); } catch { }
            }
        }

        /// <summary>Paint every layer into the canvas, clipped to `d` (window coordinates).</summary>
        private void RenderLayers(SKCanvas canvas, Rectangle d)
        {
            canvas.Save();
            canvas.ClipRect(new SKRect(d.Left, d.Top, d.Right, d.Bottom));
            canvas.Clear(new SKColor(10, 12, 16));
            int modal = ModalIndex;
            for (int i = 0; i < Layers.Count; i++)
            {
                var l = Layers[i];
                if (!l.SelfVisible) continue;
                var lb = LayerBounds(l);
                if (!lb.IntersectsWith(d)) continue;
                if (i == modal && modal > 0)
                {
                    using var dim = new SKPaint { Color = new SKColor(0, 0, 0, 120) };
                    canvas.DrawRect(new SKRect(d.Left, d.Top, d.Right, d.Bottom), dim);
                }
                canvas.Save(); canvas.Translate(lb.X, lb.Y);
                try { l.PaintTree(canvas, null, true); } catch (Exception ex) { Application.OnThreadException(ex); }
                canvas.Restore();
            }
            canvas.Restore();
        }

        /// <summary>Render the whole window (all layers) to a new bitmap; works headless.</summary>
        public Bitmap Snapshot()
        {
            var bmp = new Bitmap(Width, Height);
            using var c = new SKCanvas(bmp.Sk);
            RenderLayers(c, new Rectangle(0, 0, Width, Height));
            return bmp;
        }

        // ------------------------------------------------------------------ focus + capture
        public void SetFocus(Control? c)
        {
            if (FocusedControl == c) return;
            var old = FocusedControl; FocusedControl = c;
            try { old?.RaiseLostFocus(); } catch (Exception ex) { Application.OnThreadException(ex); }
            try { c?.RaiseGotFocus(); } catch (Exception ex) { Application.OnThreadException(ex); }
            old?.Invalidate(); c?.Invalidate();
        }
        public void ClearFocus() => SetFocus(null);
        public void SetCapture(Control c)
        {
            if (CaptureControl == c) return;
            var old = CaptureControl; CaptureControl = c; old?.RaiseCaptureChanged();
        }
        public void ReleaseCapture() { var old = CaptureControl; CaptureControl = null; old?.RaiseCaptureChanged(); }

        /// <summary>The control that gets keyboard input: the focus, else the top form.</summary>
        private Control? KeyTarget()
        {
            var f = FocusedControl;
            if (f != null && !f.IsDisposed && f.Visible) { int m = ModalIndex; if (m < 0 || LayerOf(f) >= m) return f; }
            return TopForm;
        }
        internal int LayerOf(Control c) { var t = c.TopLevelControl; return t == null ? -1 : Layers.IndexOf(t); }

        internal void Shutdown() { var h = Host; Host = null; if (HostState.Host == h) HostState.Host = null; h?.Dispose(); if (Primary == this) Primary = null; }
    }
}
