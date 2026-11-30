using SkiaSharp;
using System.Drawing.Drawing2D;
using System.Drawing.Skia;

namespace System.Drawing
{
    public abstract class Brush : IDisposable, ICloneable
    {
        /// <summary>Configure a fill paint; may attach a shader.</summary>
        internal abstract void Apply(SKPaint p);
        public virtual object Clone() => this;
        public void Dispose() { Dispose(true); GC.SuppressFinalize(this); }
        protected virtual void Dispose(bool disposing) { }
    }

    public sealed class SolidBrush : Brush
    {
        public Color Color { get; set; }
        public SolidBrush(Color c) { Color = c; }
        internal override void Apply(SKPaint p) { p.Shader = null; p.Color = SkiaUtil.C(Color); }
        public override object Clone() => new SolidBrush(Color);
    }

    public sealed class TextureBrush : Brush
    {
        private readonly Image _img; public WrapMode WrapMode { get; set; } = WrapMode.Tile;
        public TextureBrush(Image img) { _img = img; }
        public TextureBrush(Image img, WrapMode wm) { _img = img; WrapMode = wm; }
        internal override void Apply(SKPaint p)
        {
            var m = WrapMode == WrapMode.Clamp ? SKShaderTileMode.Clamp : SKShaderTileMode.Repeat;
            p.Color = SKColors.White; p.Shader = SKShader.CreateBitmap(_img.Sk, m, m);
        }
    }

    public sealed class HatchBrush : Brush
    {
        public Color ForegroundColor { get; } public Color BackgroundColor { get; }
        public HatchStyle HatchStyle { get; }
        public HatchBrush(HatchStyle s, Color fore, Color back) { HatchStyle = s; ForegroundColor = fore; BackgroundColor = back; }
        internal override void Apply(SKPaint p) { p.Shader = null; p.Color = SkiaUtil.C(ForegroundColor); }
    }

    public sealed class LinearGradientBrush : Brush
    {
        private readonly PointF _p1, _p2;
        public Color[] LinearColors { get; set; }
        public ColorBlend? InterpolationColors { get; set; }
        public WrapMode WrapMode { get; set; } = WrapMode.Tile;
        public bool GammaCorrection { get; set; }
        public RectangleF Rectangle { get; }
        public Blend? Blend { get; set; }
        private Matrix? _transform;
        public Matrix Transform { get => _transform ??= new Matrix(); set => _transform = value; }

        public LinearGradientBrush(PointF a, PointF b, Color c1, Color c2) { _p1 = a; _p2 = b; LinearColors = new[] { c1, c2 }; Rectangle = RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)); }
        public LinearGradientBrush(Point a, Point b, Color c1, Color c2) : this((PointF)a, (PointF)b, c1, c2) { }
        public LinearGradientBrush(RectangleF r, Color c1, Color c2, LinearGradientMode mode) : this(r, c1, c2, mode switch { LinearGradientMode.Horizontal => 0f, LinearGradientMode.Vertical => 90f, LinearGradientMode.ForwardDiagonal => 45f, _ => 135f }, true) { }
        public LinearGradientBrush(Rectangle r, Color c1, Color c2, LinearGradientMode mode) : this((RectangleF)r, c1, c2, mode) { }
        public LinearGradientBrush(RectangleF r, Color c1, Color c2, float angle) : this(r, c1, c2, angle, false) { }
        public LinearGradientBrush(Rectangle r, Color c1, Color c2, float angle) : this((RectangleF)r, c1, c2, angle, false) { }
        public LinearGradientBrush(RectangleF r, Color c1, Color c2, float angle, bool scaleable)
        {
            if (r.Width == 0 || r.Height == 0) throw new ArgumentException("Rectangle has no area.");
            Rectangle = r; LinearColors = new[] { c1, c2 };
            // GDI+: the gradient axis runs at `angle` through the centre; it spans the rect's extent projected on that axis.
            double a = angle * Math.PI / 180.0, dx = Math.Cos(a), dy = Math.Sin(a);
            if (scaleable)
            {
                // angle scaled with the aspect ratio: 45 deg means corner to corner
                double ang = Math.Atan2(Math.Sin(a) * r.Width, Math.Cos(a) * r.Height == 0 ? 1e-9 : Math.Cos(a) * r.Height);
                _ = ang;
            }
            float half = (float)((Math.Abs(r.Width * dx) + Math.Abs(r.Height * dy)) / 2);
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            _p1 = new PointF(cx - (float)dx * half, cy - (float)dy * half);
            _p2 = new PointF(cx + (float)dx * half, cy + (float)dy * half);
        }
        public void SetBlendTriangularShape(float focus) { SetBlendTriangularShape(focus, 1f); }
        public void SetBlendTriangularShape(float focus, float scale) { Blend = new Blend(3) { Factors = new[] { 0f, scale, 0f }, Positions = new[] { 0f, focus, 1f } }; }
        public void SetSigmaBellShape(float focus) { }
        public void SetSigmaBellShape(float focus, float scale) { }
        public void ResetTransform() { _transform = null; }
        public void TranslateTransform(float x, float y) { Transform.Translate(x, y); }
        public void ScaleTransform(float x, float y) { Transform.Scale(x, y); }
        public void RotateTransform(float a) { Transform.Rotate(a); }
        internal override void Apply(SKPaint p)
        {
            SKColor[] cols; float[]? pos = null;
            if (InterpolationColors != null && InterpolationColors.Colors.Length >= 2)
            { cols = InterpolationColors.Colors.Select(SkiaUtil.C).ToArray(); pos = InterpolationColors.Positions; }
            else
            {
                cols = new[] { SkiaUtil.C(LinearColors[0]), SkiaUtil.C(LinearColors[1]) };
                if (Blend is { Factors.Length: > 1 } b)
                {
                    // blend factors -> explicit stops
                    cols = b.Factors.Select(fac => Lerp(cols[0], cols[1], fac)).ToArray(); pos = b.Positions;
                }
            }
            var mode = WrapMode == WrapMode.Clamp ? SKShaderTileMode.Clamp : SKShaderTileMode.Clamp;
            p.Color = SKColors.White;
            p.Shader = SKShader.CreateLinearGradient(SkiaUtil.P(_p1), SkiaUtil.P(_p2), cols, pos, mode);
        }
        private static SKColor Lerp(SKColor a, SKColor b, float t)
        {
            t = Math.Clamp(t, 0, 1);
            return new SKColor((byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t), (byte)(a.Alpha + (b.Alpha - a.Alpha) * t));
        }
        public override object Clone() { var c = new LinearGradientBrush(_p1, _p2, LinearColors[0], LinearColors[1]) { InterpolationColors = InterpolationColors, Blend = Blend }; return c; }
    }

    public sealed class PathGradientBrush : Brush
    {
        private readonly SKPoint[] _pts;
        public Color CenterColor { get; set; } = Color.White;
        public Color[] SurroundColors { get; set; } = new[] { Color.Black };
        public PointF CenterPoint { get; set; }
        public ColorBlend? InterpolationColors { get; set; }
        public PathGradientBrush(PointF[] pts) { _pts = pts.Select(SkiaUtil.P).ToArray(); CenterPoint = new PointF(pts.Average(p => p.X), pts.Average(p => p.Y)); }
        public PathGradientBrush(GraphicsPath path) { var b = path.GetBounds(); CenterPoint = new PointF(b.X + b.Width / 2, b.Y + b.Height / 2); _pts = path.PathPoints.Select(SkiaUtil.P).ToArray(); }
        internal override void Apply(SKPaint p)
        {
            float rad = _pts.Length == 0 ? 1 : _pts.Max(q => (float)Math.Sqrt((q.X - CenterPoint.X) * (q.X - CenterPoint.X) + (q.Y - CenterPoint.Y) * (q.Y - CenterPoint.Y)));
            p.Color = SKColors.White;
            p.Shader = SKShader.CreateRadialGradient(new SKPoint(CenterPoint.X, CenterPoint.Y), Math.Max(1, rad), new[] { SkiaUtil.C(CenterColor), SkiaUtil.C(SurroundColors.Length > 0 ? SurroundColors[0] : Color.Transparent) }, null, SKShaderTileMode.Clamp);
        }
    }

    public sealed class ColorBlend { public Color[] Colors { get; set; } = Array.Empty<Color>(); public float[] Positions { get; set; } = Array.Empty<float>(); public ColorBlend() { } public ColorBlend(int n) { Colors = new Color[n]; Positions = new float[n]; } }
    public sealed class Blend { public float[] Factors { get; set; } = Array.Empty<float>(); public float[] Positions { get; set; } = Array.Empty<float>(); public Blend() { } public Blend(int n) { Factors = new float[n]; Positions = new float[n]; } }

    public sealed class Pen : IDisposable, ICloneable
    {
        private Color _color; private Brush? _brush;
        public float Width { get; set; }
        public Color Color { get => _brush is SolidBrush sb ? sb.Color : _color; set { _color = value; _brush = null; } }
        public Brush Brush { get => _brush ?? new SolidBrush(_color); set => _brush = value; }
        public PenType PenType => _brush is null or SolidBrush ? PenType.SolidColor : PenType.LinearGradient;
        public LineCap StartCap { get; set; } = LineCap.Flat;
        public LineCap EndCap { get; set; } = LineCap.Flat;
        public DashCap DashCap { get; set; } = DashCap.Flat;
        public LineJoin LineJoin { get; set; } = LineJoin.Miter;
        public float MiterLimit { get; set; } = 10f;
        public DashStyle DashStyle { get; set; } = DashStyle.Solid;
        public float DashOffset { get; set; }
        private float[]? _pattern;
        public float[] DashPattern { get => _pattern ?? Array.Empty<float>(); set { _pattern = value; DashStyle = DashStyle.Custom; } }
        public PenAlignment Alignment { get; set; } = PenAlignment.Center;
        public Matrix Transform { get; set; } = new Matrix();
        public Pen(Color c) : this(c, 1f) { }
        public Pen(Color c, float w) { _color = c; Width = w; }
        public Pen(Brush b) : this(b, 1f) { }
        public Pen(Brush b, float w) { _brush = b; Width = w; _color = (b as SolidBrush)?.Color ?? Color.Black; }
        public void SetLineCap(LineCap s, LineCap e, DashCap d) { StartCap = s; EndCap = e; DashCap = d; }
        public void ResetTransform() { Transform = new Matrix(); }
        public object Clone() => new Pen(_color, Width) { _brush = _brush, StartCap = StartCap, EndCap = EndCap, LineJoin = LineJoin, DashStyle = DashStyle, _pattern = _pattern, Alignment = Alignment, DashOffset = DashOffset, MiterLimit = MiterLimit, DashCap = DashCap };
        public void Dispose() { }

        internal void Apply(SKPaint p)
        {
            p.Style = SKPaintStyle.Stroke;
            if (_brush != null) _brush.Apply(p); else { p.Shader = null; p.Color = SkiaUtil.C(_color); }
            p.StrokeWidth = Width <= 0 ? 1 : Width;
            p.StrokeCap = (StartCap == LineCap.Round || EndCap == LineCap.Round || DashCap == DashCap.Round) ? SKStrokeCap.Round : (StartCap == LineCap.Square || EndCap == LineCap.Square) ? SKStrokeCap.Square : SKStrokeCap.Butt;
            p.StrokeJoin = LineJoin switch { LineJoin.Round => SKStrokeJoin.Round, LineJoin.Bevel => SKStrokeJoin.Bevel, _ => SKStrokeJoin.Miter };
            p.StrokeMiter = MiterLimit;
            float w = Math.Max(1, Width);
            float[]? d = DashStyle switch
            {
                DashStyle.Dash => new[] { 3 * w, 1 * w }, DashStyle.Dot => new[] { 1 * w, 1 * w },
                DashStyle.DashDot => new[] { 3 * w, w, w, w }, DashStyle.DashDotDot => new[] { 3 * w, w, w, w, w, w },
                DashStyle.Custom when _pattern is { Length: > 0 } => _pattern.Select(v => v * w).ToArray(), _ => null,
            };
            if (d != null && d.Length % 2 == 1) d = d.Concat(d).ToArray();
            p.PathEffect = d == null ? null : SKPathEffect.CreateDash(d, DashOffset * w);
        }
    }

    public static class Brushes
    {
        private static Brush B(Color c) => new SolidBrush(c);
        public static Brush Transparent => B(Color.Transparent);
        public static Brush Black => B(Color.Black);
        public static Brush White => B(Color.White);
        public static Brush Red => B(Color.Red);
        public static Brush Green => B(Color.Green);
        public static Brush Blue => B(Color.Blue);
        public static Brush Gray => B(Color.Gray);
        public static Brush LightGray => B(Color.LightGray);
        public static Brush DarkGray => B(Color.DarkGray);
        public static Brush Yellow => B(Color.Yellow);
        public static Brush Orange => B(Color.Orange);
        public static Brush Cyan => B(Color.Cyan);
        public static Brush Magenta => B(Color.Magenta);
        public static Brush Lime => B(Color.Lime);
        public static Brush Silver => B(Color.Silver);
        public static Brush DimGray => B(Color.DimGray);
        public static Brush WhiteSmoke => B(Color.WhiteSmoke);
        public static Brush Gainsboro => B(Color.Gainsboro);
    }

    public static class Pens
    {
        private static Pen P(Color c) => new(c);
        public static Pen Transparent => P(Color.Transparent);
        public static Pen Black => P(Color.Black);
        public static Pen White => P(Color.White);
        public static Pen Red => P(Color.Red);
        public static Pen Green => P(Color.Green);
        public static Pen Blue => P(Color.Blue);
        public static Pen Gray => P(Color.Gray);
        public static Pen LightGray => P(Color.LightGray);
        public static Pen DarkGray => P(Color.DarkGray);
        public static Pen Yellow => P(Color.Yellow);
        public static Pen Orange => P(Color.Orange);
        public static Pen Cyan => P(Color.Cyan);
        public static Pen Silver => P(Color.Silver);
        public static Pen DimGray => P(Color.DimGray);
    }

    public static class SystemBrushes
    {
        public static Brush Control => new SolidBrush(SystemColors.Control);
        public static Brush ControlText => new SolidBrush(SystemColors.ControlText);
        public static Brush Window => new SolidBrush(SystemColors.Window);
        public static Brush WindowText => new SolidBrush(SystemColors.WindowText);
        public static Brush Highlight => new SolidBrush(SystemColors.Highlight);
        public static Brush HighlightText => new SolidBrush(SystemColors.HighlightText);
        public static Brush ControlDark => new SolidBrush(SystemColors.ControlDark);
        public static Brush ControlLight => new SolidBrush(SystemColors.ControlLight);
        public static Brush GrayText => new SolidBrush(SystemColors.GrayText);
        public static Brush FromSystemColor(Color c) => new SolidBrush(c);
    }
    public static class SystemPens
    {
        public static Pen Control => new(SystemColors.Control);
        public static Pen ControlText => new(SystemColors.ControlText);
        public static Pen ControlDark => new(SystemColors.ControlDark);
        public static Pen ControlLight => new(SystemColors.ControlLight);
        public static Pen WindowText => new(SystemColors.WindowText);
        public static Pen Highlight => new(SystemColors.Highlight);
        public static Pen GrayText => new(SystemColors.GrayText);
        public static Pen FromSystemColor(Color c) => new(c);
    }

    public static class SystemFonts
    {
        public static Font DefaultFont => new(FontFamily.GenericSansSerif.Name, 9f);
        public static Font DialogFont => DefaultFont;
        public static Font MessageBoxFont => DefaultFont;
        public static Font MenuFont => DefaultFont;
        public static Font CaptionFont => DefaultFont;
        public static Font StatusFont => DefaultFont;
        public static Font IconTitleFont => DefaultFont;
        public static Font SmallCaptionFont => DefaultFont;
        public static Font GetFontByName(string n) => DefaultFont;
    }
}
