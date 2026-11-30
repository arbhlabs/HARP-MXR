using SkiaSharp;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Skia;
using System.Drawing.Text;

namespace System.Drawing
{
    /// <summary>GDI+ Graphics on a SkiaSharp canvas. World transform, clip and quality state are kept here and re-applied to the canvas.</summary>
    public sealed class Graphics : IDeviceContext
    {
        internal SKCanvas Canvas;
        private readonly bool _ownsCanvas; private readonly SKBitmap? _ownedBitmap;
        private SKMatrix _base, _world = SKMatrix.Identity;
        private SKPath? _clip;               // device space; null = no user clip
        private int _save;
        private readonly Stack<(SKMatrix world, SKPath? clip, SmoothingMode sm, TextRenderingHint th, InterpolationMode im, CompositingMode cm, PixelOffsetMode po)> _states = new();
        private readonly SKPaint _fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
        private readonly SKPaint _stroke = new() { IsAntialias = true };
        private bool _disposed;

        public SmoothingMode SmoothingMode { get; set; } = SmoothingMode.None;
        public TextRenderingHint TextRenderingHint { get; set; } = TextRenderingHint.SystemDefault;
        public InterpolationMode InterpolationMode { get; set; } = InterpolationMode.Bilinear;
        public CompositingMode CompositingMode { get; set; } = CompositingMode.SourceOver;
        public CompositingQuality CompositingQuality { get; set; } = CompositingQuality.Default;
        public PixelOffsetMode PixelOffsetMode { get; set; } = PixelOffsetMode.Default;
        public int TextContrast { get; set; } = 4;
        public GraphicsUnit PageUnit { get; set; } = GraphicsUnit.Display;
        public float PageScale { get; set; } = 1f;
        public float DpiX => 96f;
        public float DpiY => 96f;

        internal Graphics(SKCanvas canvas, bool ownsCanvas = false, SKBitmap? bmp = null)
        {
            Canvas = canvas; _ownsCanvas = ownsCanvas; _ownedBitmap = bmp;
            _base = canvas.TotalMatrix; _save = canvas.Save();
        }

        public static Graphics FromImage(Image image)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            return new Graphics(new SKCanvas(image.Sk), true);
        }
        public static Graphics FromHwnd(IntPtr hwnd)
        {
            // a measuring context: no window, 1x1 scratch surface
            var bmp = SkiaUtil.NewBitmap(1, 1); return new Graphics(new SKCanvas(bmp), true, bmp);
        }
        public static Graphics FromHdc(IntPtr hdc) => FromHwnd(hdc);
        internal static Graphics FromCanvas(SKCanvas c) => new(c);
        public IntPtr GetHdc() => IntPtr.Zero;
        public void ReleaseHdc() { }
        public void ReleaseHdc(IntPtr h) { }

        private void Reapply()
        {
            Canvas.RestoreToCount(_save); _save = Canvas.Save();
            if (_clip != null) { Canvas.SetMatrix(SKMatrix.Identity); Canvas.ClipPath(_clip, SKClipOperation.Intersect, false); }
            Canvas.SetMatrix(_base.PreConcat(_world));
        }
        private bool Aa => SmoothingMode is SmoothingMode.AntiAlias or SmoothingMode.HighQuality;
        private SKPaint F(Brush b) { b.Apply(_fill); _fill.IsAntialias = Aa; _fill.BlendMode = CompositingMode == CompositingMode.SourceCopy ? SKBlendMode.Src : SKBlendMode.SrcOver; return _fill; }
        private SKPaint S(Pen p) { p.Apply(_stroke); _stroke.IsAntialias = Aa; _stroke.BlendMode = CompositingMode == CompositingMode.SourceCopy ? SKBlendMode.Src : SKBlendMode.SrcOver; return _stroke; }

        // ---- state
        public Matrix Transform
        {
            get => new(_world);
            set { _world = value.M; Reapply(); }
        }
        public void ResetTransform() { _world = SKMatrix.Identity; Reapply(); }
        public void TranslateTransform(float dx, float dy) => TranslateTransform(dx, dy, MatrixOrder.Prepend);
        public void TranslateTransform(float dx, float dy, MatrixOrder o) { _world = o == MatrixOrder.Prepend ? _world.PreConcat(SKMatrix.CreateTranslation(dx, dy)) : _world.PostConcat(SKMatrix.CreateTranslation(dx, dy)); Reapply(); }
        public void ScaleTransform(float sx, float sy) => ScaleTransform(sx, sy, MatrixOrder.Prepend);
        public void ScaleTransform(float sx, float sy, MatrixOrder o) { _world = o == MatrixOrder.Prepend ? _world.PreConcat(SKMatrix.CreateScale(sx, sy)) : _world.PostConcat(SKMatrix.CreateScale(sx, sy)); Reapply(); }
        public void RotateTransform(float a) => RotateTransform(a, MatrixOrder.Prepend);
        public void RotateTransform(float a, MatrixOrder o) { _world = o == MatrixOrder.Prepend ? _world.PreConcat(SKMatrix.CreateRotationDegrees(a)) : _world.PostConcat(SKMatrix.CreateRotationDegrees(a)); Reapply(); }
        public void MultiplyTransform(Matrix m) { _world = _world.PreConcat(m.M); Reapply(); }

        public GraphicsState Save()
        {
            _states.Push((_world, _clip == null ? null : new SKPath(_clip), SmoothingMode, TextRenderingHint, InterpolationMode, CompositingMode, PixelOffsetMode));
            return new GraphicsState(_states.Count);
        }
        public void Restore(GraphicsState s)
        {
            while (_states.Count >= s.Depth && _states.Count > 0)
            {
                var st = _states.Pop();
                if (_states.Count == s.Depth - 1)
                {
                    _world = st.world; _clip?.Dispose(); _clip = st.clip; SmoothingMode = st.sm; TextRenderingHint = st.th; InterpolationMode = st.im; CompositingMode = st.cm; PixelOffsetMode = st.po;
                    Reapply(); return;
                }
                st.clip?.Dispose();
            }
        }
        public GraphicsContainer BeginContainer() { var s = Save(); return new GraphicsContainer(s.Depth); }
        public void EndContainer(GraphicsContainer c) => Restore(new GraphicsState(c.Depth));

        // ---- clip (world coordinates, GDI+ semantics)
        private SKPath ToDevice(SKPath p) { var d = new SKPath(p); d.Transform(_base.PreConcat(_world)); return d; }
        private void ClipWith(SKPath worldPath, CombineMode mode)
        {
            using var dev = ToDevice(worldPath);
            if (mode == CombineMode.Replace || _clip == null && mode == CombineMode.Intersect) { _clip?.Dispose(); _clip = new SKPath(dev); }
            else
            {
                var op = mode switch { CombineMode.Intersect => SKPathOp.Intersect, CombineMode.Union => SKPathOp.Union, CombineMode.Xor => SKPathOp.Xor, CombineMode.Exclude => SKPathOp.Difference, _ => SKPathOp.ReverseDifference };
                var cur = _clip ?? new SKPath(); if (_clip == null) cur.AddRect(new SKRect(-1e6f, -1e6f, 1e6f, 1e6f));
                var res = cur.Op(dev, op); _clip?.Dispose(); if (_clip != cur) cur.Dispose(); _clip = res ?? new SKPath();
            }
            Reapply();
        }
        public void SetClip(Rectangle r) => SetClip(r, CombineMode.Replace);
        public void SetClip(RectangleF r) => SetClip(r, CombineMode.Replace);
        public void SetClip(Rectangle r, CombineMode m) => SetClip((RectangleF)r, m);
        public void SetClip(RectangleF r, CombineMode m) { using var p = new SKPath(); p.AddRect(SkiaUtil.R(r)); ClipWith(p, m); }
        public void SetClip(GraphicsPath gp) => ClipWith(gp.P, CombineMode.Replace);
        public void SetClip(GraphicsPath gp, CombineMode m) => ClipWith(gp.P, m);
        public void SetClip(Region r, CombineMode m) { using var p = r.R.GetBoundaryPath(); ClipWith(p, m); }
        public void SetClip(Graphics g) { }
        public Region Clip { get { var r = new Region(); if (_clip != null) { using var cb = new SKRegion(); cb.SetRect(new SKRectI(-100000, -100000, 100000, 100000)); r.R.SetPath(_clip, cb); } return r; } set { SetClip(value, CombineMode.Replace); } }
        public void IntersectClip(Rectangle r) => SetClip(r, CombineMode.Intersect);
        public void IntersectClip(RectangleF r) => SetClip(r, CombineMode.Intersect);
        public void IntersectClip(Region r) => SetClip(r, CombineMode.Intersect);
        public void ExcludeClip(Rectangle r) => SetClip(r, CombineMode.Exclude);
        public void ExcludeClip(Region r) => SetClip(r, CombineMode.Exclude);
        public void ResetClip() { _clip?.Dispose(); _clip = null; Reapply(); }
        public RectangleF ClipBounds
        {
            get
            {
                var b = Canvas.LocalClipBounds; if (_clip == null && b.Width > 1e5) return new RectangleF(-4194304, -4194304, 8388608, 8388608);
                return new RectangleF(b.Left, b.Top, b.Width, b.Height);
            }
        }
        public RectangleF VisibleClipBounds => ClipBounds;
        public bool IsVisible(Rectangle r) => !Canvas.QuickReject(SkiaUtil.R(r));
        public bool IsVisible(RectangleF r) => !Canvas.QuickReject(SkiaUtil.R(r));
        public bool IsVisible(Point p) => Canvas.LocalClipBounds.Contains(p.X, p.Y);
        public bool IsVisible(int x, int y) => Canvas.LocalClipBounds.Contains(x, y);
        public bool IsClipEmpty => Canvas.IsClipEmpty;

        // ---- primitives
        public void Clear(Color c) { using var p = new SKPaint { Color = SkiaUtil.C(c), BlendMode = SKBlendMode.Src }; Canvas.DrawRect(Canvas.LocalClipBounds, p); }
        public void Flush() { }
        public void Flush(FlushIntention i) { }

        public void DrawLine(Pen p, float x1, float y1, float x2, float y2) => Canvas.DrawLine(x1, y1, x2, y2, S(p));
        public void DrawLine(Pen p, PointF a, PointF b) => DrawLine(p, a.X, a.Y, b.X, b.Y);
        public void DrawLine(Pen p, Point a, Point b) => DrawLine(p, a.X, a.Y, b.X, b.Y);
        public void DrawLine(Pen p, int x1, int y1, int x2, int y2) => DrawLine(p, (float)x1, y1, x2, y2);
        public void DrawLines(Pen p, PointF[] pts) { if (pts.Length < 2) return; using var path = new SKPath(); path.AddPoly(pts.Select(SkiaUtil.P).ToArray(), false); Canvas.DrawPath(path, S(p)); }
        public void DrawLines(Pen p, Point[] pts) => DrawLines(p, pts.Select(q => (PointF)q).ToArray());
        public void DrawRectangle(Pen p, Rectangle r) => DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
        public void DrawRectangle(Pen p, RectangleF r) => DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
        public void DrawRectangle(Pen p, int x, int y, int w, int h) => DrawRectangle(p, (float)x, y, w, h);
        public void DrawRectangle(Pen p, float x, float y, float w, float h) => Canvas.DrawRect(x, y, w, h, S(p));
        public void DrawRectangles(Pen p, Rectangle[] rs) { foreach (var r in rs) DrawRectangle(p, r); }
        public void DrawRectangles(Pen p, RectangleF[] rs) { foreach (var r in rs) DrawRectangle(p, r); }
        public void FillRectangle(Brush b, Rectangle r) => FillRectangle(b, r.X, r.Y, r.Width, r.Height);
        public void FillRectangle(Brush b, RectangleF r) => FillRectangle(b, r.X, r.Y, r.Width, r.Height);
        public void FillRectangle(Brush b, int x, int y, int w, int h) => FillRectangle(b, (float)x, y, w, h);
        public void FillRectangle(Brush b, float x, float y, float w, float h) => Canvas.DrawRect(x, y, w, h, F(b));
        public void FillRectangles(Brush b, Rectangle[] rs) { foreach (var r in rs) FillRectangle(b, r); }
        public void FillRectangles(Brush b, RectangleF[] rs) { foreach (var r in rs) FillRectangle(b, r); }
        public void DrawEllipse(Pen p, Rectangle r) => DrawEllipse(p, r.X, r.Y, r.Width, r.Height);
        public void DrawEllipse(Pen p, RectangleF r) => DrawEllipse(p, r.X, r.Y, r.Width, r.Height);
        public void DrawEllipse(Pen p, int x, int y, int w, int h) => DrawEllipse(p, (float)x, y, w, h);
        public void DrawEllipse(Pen p, float x, float y, float w, float h) => Canvas.DrawOval(new SKRect(x, y, x + w, y + h), S(p));
        public void FillEllipse(Brush b, Rectangle r) => FillEllipse(b, r.X, r.Y, r.Width, r.Height);
        public void FillEllipse(Brush b, RectangleF r) => FillEllipse(b, r.X, r.Y, r.Width, r.Height);
        public void FillEllipse(Brush b, int x, int y, int w, int h) => FillEllipse(b, (float)x, y, w, h);
        public void FillEllipse(Brush b, float x, float y, float w, float h) => Canvas.DrawOval(new SKRect(x, y, x + w, y + h), F(b));

        private static void CheckArc(float w, float h) { if (w <= 0 || h <= 0) throw new ArgumentException("Parameter is not valid."); }
        public void DrawArc(Pen p, RectangleF r, float start, float sweep)
        {
            CheckArc(r.Width, r.Height); sweep = Math.Clamp(sweep, -360f, 360f);
            using var path = new SKPath(); path.ArcTo(SkiaUtil.R(r), start, sweep, true); Canvas.DrawPath(path, S(p));
        }
        public void DrawArc(Pen p, Rectangle r, float start, float sweep) => DrawArc(p, (RectangleF)r, start, sweep);
        public void DrawArc(Pen p, float x, float y, float w, float h, float start, float sweep) => DrawArc(p, new RectangleF(x, y, w, h), start, sweep);
        public void DrawArc(Pen p, int x, int y, int w, int h, int start, int sweep) => DrawArc(p, new RectangleF(x, y, w, h), start, sweep);
        private static SKPath Pie(RectangleF r, float start, float sweep)
        {
            var path = new SKPath(); path.MoveTo(r.X + r.Width / 2, r.Y + r.Height / 2); path.ArcTo(SkiaUtil.R(r), start, Math.Clamp(sweep, -360f, 360f), false); path.Close(); return path;
        }
        public void DrawPie(Pen p, RectangleF r, float start, float sweep) { CheckArc(r.Width, r.Height); using var path = Pie(r, start, sweep); Canvas.DrawPath(path, S(p)); }
        public void DrawPie(Pen p, Rectangle r, float start, float sweep) => DrawPie(p, (RectangleF)r, start, sweep);
        public void DrawPie(Pen p, float x, float y, float w, float h, float s, float e) => DrawPie(p, new RectangleF(x, y, w, h), s, e);
        public void FillPie(Brush b, RectangleF r, float start, float sweep) { CheckArc(r.Width, r.Height); using var path = Pie(r, start, sweep); Canvas.DrawPath(path, F(b)); }
        public void FillPie(Brush b, Rectangle r, float start, float sweep) => FillPie(b, (RectangleF)r, start, sweep);
        public void FillPie(Brush b, float x, float y, float w, float h, float s, float e) => FillPie(b, new RectangleF(x, y, w, h), s, e);
        public void FillPie(Brush b, int x, int y, int w, int h, int s, int e) => FillPie(b, new RectangleF(x, y, w, h), s, e);
        public void DrawPath(Pen p, GraphicsPath path) => Canvas.DrawPath(path.P, S(p));
        public void FillPath(Brush b, GraphicsPath path) => Canvas.DrawPath(path.P, F(b));
        public void DrawPolygon(Pen p, PointF[] pts) { if (pts.Length < 2) return; using var path = new SKPath(); path.AddPoly(pts.Select(SkiaUtil.P).ToArray(), true); Canvas.DrawPath(path, S(p)); }
        public void DrawPolygon(Pen p, Point[] pts) => DrawPolygon(p, pts.Select(q => (PointF)q).ToArray());
        public void FillPolygon(Brush b, PointF[] pts) => FillPolygon(b, pts, FillMode.Alternate);
        public void FillPolygon(Brush b, Point[] pts) => FillPolygon(b, pts.Select(q => (PointF)q).ToArray(), FillMode.Alternate);
        public void FillPolygon(Brush b, PointF[] pts, FillMode m) { if (pts.Length < 3) return; using var path = new SKPath { FillType = m == FillMode.Winding ? SKPathFillType.Winding : SKPathFillType.EvenOdd }; path.AddPoly(pts.Select(SkiaUtil.P).ToArray(), true); Canvas.DrawPath(path, F(b)); }
        public void FillPolygon(Brush b, Point[] pts, FillMode m) => FillPolygon(b, pts.Select(q => (PointF)q).ToArray(), m);
        public void DrawBezier(Pen p, PointF a, PointF b, PointF c, PointF d) { using var path = new SKPath(); path.MoveTo(a.X, a.Y); path.CubicTo(b.X, b.Y, c.X, c.Y, d.X, d.Y); Canvas.DrawPath(path, S(p)); }
        public void DrawCurve(Pen p, PointF[] pts) { using var gp = new GraphicsPath(); gp.AddCurve(pts); DrawPath(p, gp); }
        public void DrawCurve(Pen p, PointF[] pts, float tension) { using var gp = new GraphicsPath(); gp.AddCurve(pts, tension); DrawPath(p, gp); }
        public void FillRegion(Brush b, Region r) { using var path = r.R.GetBoundaryPath(); Canvas.DrawPath(path, F(b)); }
        public void FillClosedCurve(Brush b, PointF[] pts) { using var gp = new GraphicsPath(); gp.AddClosedCurve(pts); FillPath(b, gp); }

        // ---- images
        private SKPaint ImgPaint() => new() { IsAntialias = true, BlendMode = CompositingMode == CompositingMode.SourceCopy ? SKBlendMode.Src : SKBlendMode.SrcOver };
        private SKSamplingOptions Sampling => InterpolationMode switch
        {
            InterpolationMode.NearestNeighbor => new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None),
            InterpolationMode.HighQualityBicubic or InterpolationMode.Bicubic => new SKSamplingOptions(SKCubicResampler.Mitchell),
            _ => new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None),
        };
        private void Blit(Image img, SKRect dest, SKRect? src)
        {
            using var p = ImgPaint(); using var im = SKImage.FromBitmap(img.Sk);
            if (src is SKRect s) Canvas.DrawImage(im, s, dest, Sampling, p); else Canvas.DrawImage(im, dest, Sampling, p);
        }
        public void DrawImage(Image img, int x, int y) => Blit(img, new SKRect(x, y, x + img.Width, y + img.Height), null);
        public void DrawImage(Image img, float x, float y) => Blit(img, new SKRect(x, y, x + img.Width, y + img.Height), null);
        public void DrawImage(Image img, Point p) => DrawImage(img, p.X, p.Y);
        public void DrawImage(Image img, PointF p) => DrawImage(img, p.X, p.Y);
        public void DrawImage(Image img, Rectangle r) => Blit(img, SkiaUtil.R(r), null);
        public void DrawImage(Image img, RectangleF r) => Blit(img, SkiaUtil.R(r), null);
        public void DrawImage(Image img, int x, int y, int w, int h) => Blit(img, new SKRect(x, y, x + w, y + h), null);
        public void DrawImage(Image img, float x, float y, float w, float h) => Blit(img, new SKRect(x, y, x + w, y + h), null);
        public void DrawImage(Image img, Rectangle dest, Rectangle src, GraphicsUnit u) => Blit(img, SkiaUtil.R(dest), SkiaUtil.R(src));
        public void DrawImage(Image img, RectangleF dest, RectangleF src, GraphicsUnit u) => Blit(img, SkiaUtil.R(dest), SkiaUtil.R(src));
        public void DrawImage(Image img, Rectangle dest, int sx, int sy, int sw, int sh, GraphicsUnit u) => Blit(img, SkiaUtil.R(dest), new SKRect(sx, sy, sx + sw, sy + sh));
        public void DrawImage(Image img, RectangleF dest, float sx, float sy, float sw, float sh, GraphicsUnit u) => Blit(img, SkiaUtil.R(dest), new SKRect(sx, sy, sx + sw, sy + sh));
        public void DrawImage(Image img, Rectangle dest, int sx, int sy, int sw, int sh, GraphicsUnit u, ImageAttributes? a) => Blit(img, SkiaUtil.R(dest), new SKRect(sx, sy, sx + sw, sy + sh));
        public void DrawImage(Image img, Rectangle dest, float sx, float sy, float sw, float sh, GraphicsUnit u, ImageAttributes? a) => Blit(img, SkiaUtil.R(dest), new SKRect(sx, sy, sx + sw, sy + sh));
        public void DrawImageUnscaled(Image img, int x, int y) => DrawImage(img, x, y);
        public void DrawImageUnscaled(Image img, Point p) => DrawImage(img, p.X, p.Y);
        public void DrawImageUnscaled(Image img, Rectangle r) => DrawImage(img, r.X, r.Y);
        public void DrawImageUnscaledAndClipped(Image img, Rectangle r) { var st = Save(); IntersectClip(r); DrawImage(img, r.X, r.Y); Restore(st); }

        // ---- text
        private static TextEngine.Opts OptsOf(StringFormat? f, bool boxed)
        {
            f ??= StringFormat.GenericDefault;
            return new TextEngine.Opts { Wrap = boxed && (f.FormatFlags & StringFormatFlags.NoWrap) == 0, SingleLine = false, Trim = f.Trimming, StripPrefix = f.HotkeyPrefix == HotkeyPrefix.Show };
        }
        private static float Pad(Font font, StringFormat? f) => f is { Typographic: true } ? 0 : font.SizeInPixels / 6f * 0.5f;
        private static float Al(StringAlignment a) => a switch { StringAlignment.Center => .5f, StringAlignment.Far => 1f, _ => 0f };

        public void DrawString(string? s, Font font, Brush brush, float x, float y) => DrawString(s, font, brush, new PointF(x, y), null);
        public void DrawString(string? s, Font font, Brush brush, PointF p) => DrawString(s, font, brush, p, null);
        public void DrawString(string? s, Font font, Brush brush, float x, float y, StringFormat? fmt) => DrawString(s, font, brush, new PointF(x, y), fmt);
        public void DrawString(string? s, Font font, Brush brush, PointF p, StringFormat? fmt)
        {
            if (string.IsNullOrEmpty(s)) return;
            var lines = TextEngine.Layout(s, font, float.PositiveInfinity, OptsOf(fmt, false));
            float pad = Pad(font, fmt);
            float maxW = lines.Max(l => l.Width);
            float h = lines.Count * TextEngine.LineHeight(font);
            float x0 = p.X + pad, y0 = p.Y;
            // alignment about the point for a point-based layout
            if (fmt != null) { x0 = p.X - maxW * Al(fmt.Alignment) + (fmt.Alignment == StringAlignment.Near ? pad : 0); y0 = p.Y - h * Al(fmt.LineAlignment); }
            using var paint = new SKPaint(); brush.Apply(paint); paint.IsAntialias = true;
            TextEngine.Paint(Canvas, lines, font, paint, x0, y0, maxW, fmt == null ? 0 : Al(fmt.Alignment), font.Underline, font.Strikeout);
        }
        public void DrawString(string? s, Font font, Brush brush, RectangleF r) => DrawString(s, font, brush, r, null);
        public void DrawString(string? s, Font font, Brush brush, RectangleF r, StringFormat? fmt)
        {
            if (string.IsNullOrEmpty(s) || r.Width <= 0 && r.Height <= 0) return;
            float pad = Pad(font, fmt);
            var lines = TextEngine.Layout(s, font, Math.Max(1, r.Width - 2 * pad), OptsOf(fmt, true));
            float lh = TextEngine.LineHeight(font); float h = lines.Count * lh;
            // GDI+ drops lines that do not fit (LineLimit semantics unless NoClip)
            if ((fmt == null || (fmt.FormatFlags & StringFormatFlags.NoClip) == 0) && lines.Count > 1)
            { int fit = Math.Max(1, (int)Math.Floor((r.Height + 0.01f) / lh)); if (fit < lines.Count) { lines = lines.Take(fit).ToList(); h = lines.Count * lh; } }
            float y0 = r.Y + (r.Height - h) * Al(fmt?.LineAlignment ?? StringAlignment.Near);
            var st = Save();
            if (fmt == null || (fmt.FormatFlags & StringFormatFlags.NoClip) == 0) IntersectClip(r);
            using var paint = new SKPaint(); brush.Apply(paint); paint.IsAntialias = true;
            TextEngine.Paint(Canvas, lines, font, paint, r.X + pad, y0, r.Width - 2 * pad, Al(fmt?.Alignment ?? StringAlignment.Near), font.Underline, font.Strikeout);
            Restore(st);
        }
        public void DrawString(string? s, Font font, Brush brush, Rectangle r, StringFormat? fmt) => DrawString(s, font, brush, (RectangleF)r, fmt);

        public SizeF MeasureString(string? s, Font font) => MeasureString(s, font, new SizeF(float.PositiveInfinity, float.PositiveInfinity), null);
        public SizeF MeasureString(string? s, Font font, int width) => MeasureString(s, font, new SizeF(width, float.PositiveInfinity), null);
        public SizeF MeasureString(string? s, Font font, SizeF layout) => MeasureString(s, font, layout, null);
        public SizeF MeasureString(string? s, Font font, PointF origin, StringFormat? fmt) => MeasureString(s, font, new SizeF(float.PositiveInfinity, float.PositiveInfinity), fmt);
        public SizeF MeasureString(string? s, Font font, int width, StringFormat? fmt) => MeasureString(s, font, new SizeF(width, float.PositiveInfinity), fmt);
        public SizeF MeasureString(string? s, Font font, SizeF layout, StringFormat? fmt)
        {
            if (string.IsNullOrEmpty(s)) return SizeF.Empty;
            float pad = Pad(font, fmt);
            var lines = TextEngine.Layout(s, font, float.IsInfinity(layout.Width) ? float.PositiveInfinity : Math.Max(1, layout.Width - 2 * pad), OptsOf(fmt, !float.IsInfinity(layout.Width)));
            float w = lines.Max(l => l.Width) + 2 * pad, h = lines.Count * TextEngine.LineHeight(font);
            if (!float.IsInfinity(layout.Width)) w = Math.Min(w, layout.Width);
            if (!float.IsInfinity(layout.Height)) h = Math.Min(h, layout.Height);
            return new SizeF((float)Math.Ceiling(w), (float)Math.Ceiling(h));
        }
        public Region[] MeasureCharacterRanges(string s, Font f, RectangleF r, StringFormat fmt) => Array.Empty<Region>();

        public Color GetNearestColor(Color c) => c;
        public void CopyFromScreen(int sx, int sy, int dx, int dy, Size size) { }
        public void CopyFromScreen(Point s, Point d, Size size) { }
        public void TransformPoints(CoordinateSpace dest, CoordinateSpace src, PointF[] pts) { }
        public void AddMetafileComment(byte[] data) { }

        public void Dispose()
        {
            if (_disposed) return; _disposed = true;
            try { Canvas.RestoreToCount(_save); } catch { }
            _clip?.Dispose(); _fill.Dispose(); _stroke.Dispose();
            if (_ownsCanvas) Canvas.Dispose();
            _ownedBitmap?.Dispose();
        }
    }
}
