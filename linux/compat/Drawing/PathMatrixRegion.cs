using SkiaSharp;
using System.Drawing.Skia;

namespace System.Drawing.Drawing2D
{
    public sealed class Matrix : IDisposable, ICloneable
    {
        internal SKMatrix M = SKMatrix.Identity;
        public Matrix() { }
        public Matrix(float m11, float m12, float m21, float m22, float dx, float dy) { M = new SKMatrix { ScaleX = m11, SkewY = m12, SkewX = m21, ScaleY = m22, TransX = dx, TransY = dy, Persp2 = 1 }; }
        internal Matrix(SKMatrix m) { M = m; }
        public float[] Elements => new[] { M.ScaleX, M.SkewY, M.SkewX, M.ScaleY, M.TransX, M.TransY };
        public float OffsetX => M.TransX; public float OffsetY => M.TransY;
        public bool IsIdentity => M == SKMatrix.Identity;
        public bool IsInvertible => M.TryInvert(out _);
        public void Reset() { M = SKMatrix.Identity; }
        private void Apply(SKMatrix op, MatrixOrder o) { M = o == MatrixOrder.Prepend ? M.PreConcat(op) : M.PostConcat(op); }
        public void Translate(float x, float y) => Translate(x, y, MatrixOrder.Prepend);
        public void Translate(float x, float y, MatrixOrder o) => Apply(SKMatrix.CreateTranslation(x, y), o);
        public void Scale(float x, float y) => Scale(x, y, MatrixOrder.Prepend);
        public void Scale(float x, float y, MatrixOrder o) => Apply(SKMatrix.CreateScale(x, y), o);
        public void Rotate(float a) => Rotate(a, MatrixOrder.Prepend);
        public void Rotate(float a, MatrixOrder o) => Apply(SKMatrix.CreateRotationDegrees(a), o);
        public void RotateAt(float a, PointF p) => RotateAt(a, p, MatrixOrder.Prepend);
        public void RotateAt(float a, PointF p, MatrixOrder o) => Apply(SKMatrix.CreateRotationDegrees(a, p.X, p.Y), o);
        public void Multiply(Matrix m) => Multiply(m, MatrixOrder.Prepend);
        public void Multiply(Matrix m, MatrixOrder o) => Apply(m.M, o);
        public void Invert() { if (M.TryInvert(out var inv)) M = inv; else throw new ArgumentException("Parameter is not valid."); }
        public void TransformPoints(PointF[] pts) { for (int i = 0; i < pts.Length; i++) { var p = M.MapPoint(pts[i].X, pts[i].Y); pts[i] = new PointF(p.X, p.Y); } }
        public void TransformPoints(Point[] pts) { for (int i = 0; i < pts.Length; i++) { var p = M.MapPoint(pts[i].X, pts[i].Y); pts[i] = new Point((int)Math.Round(p.X), (int)Math.Round(p.Y)); } }
        public object Clone() => new Matrix(M);
        public void Dispose() { }
    }

    public sealed class GraphicsPath : IDisposable, ICloneable
    {
        internal SKPath P = new();
        private bool _open;           // GDI+: AddArc/AddLine connect to the previous point while a figure is open
        public FillMode FillMode { get => P.FillType == SKPathFillType.Winding ? FillMode.Winding : FillMode.Alternate; set => P.FillType = value == FillMode.Winding ? SKPathFillType.Winding : SKPathFillType.EvenOdd; }
        public GraphicsPath() { P.FillType = SKPathFillType.EvenOdd; }
        public GraphicsPath(FillMode m) : this() { FillMode = m; }
        public int PointCount => P.PointCount;
        public PointF[] PathPoints => P.Points.Select(p => new PointF(p.X, p.Y)).ToArray();
        public void StartFigure() { _open = false; }
        public void CloseFigure() { if (_open || P.PointCount > 0) P.Close(); _open = false; }
        public void CloseAllFigures() { CloseFigure(); }
        public void Reset() { P.Reset(); _open = false; }
        public void ClearMarkers() { }
        public void SetMarkers() { }
        private void Begin(float x, float y) { if (!_open) { P.MoveTo(x, y); _open = true; } else P.LineTo(x, y); }
        public void AddLine(float x1, float y1, float x2, float y2) { Begin(x1, y1); P.LineTo(x2, y2); _open = true; }
        public void AddLine(PointF a, PointF b) => AddLine(a.X, a.Y, b.X, b.Y);
        public void AddLine(Point a, Point b) => AddLine(a.X, a.Y, b.X, b.Y);
        public void AddLines(PointF[] pts) { if (pts.Length == 0) return; Begin(pts[0].X, pts[0].Y); for (int i = 1; i < pts.Length; i++) P.LineTo(pts[i].X, pts[i].Y); _open = true; }
        public void AddLines(Point[] pts) => AddLines(pts.Select(p => (PointF)p).ToArray());
        public void AddRectangle(RectangleF r) { P.AddRect(SkiaUtil.R(r)); _open = false; }
        public void AddRectangle(Rectangle r) => AddRectangle((RectangleF)r);
        public void AddRectangles(RectangleF[] rs) { foreach (var r in rs) AddRectangle(r); }
        public void AddEllipse(RectangleF r) { P.AddOval(SkiaUtil.R(r)); _open = false; }
        public void AddEllipse(Rectangle r) => AddEllipse((RectangleF)r);
        public void AddEllipse(float x, float y, float w, float h) => AddEllipse(new RectangleF(x, y, w, h));
        public void AddArc(RectangleF r, float start, float sweep)
        {
            if (r.Width <= 0 || r.Height <= 0) throw new ArgumentException("Parameter is not valid.");
            sweep = Math.Clamp(sweep, -360f, 360f);
            P.ArcTo(SkiaUtil.R(r), start, sweep, !_open); _open = true;
        }
        public void AddArc(Rectangle r, float start, float sweep) => AddArc((RectangleF)r, start, sweep);
        public void AddArc(float x, float y, float w, float h, float start, float sweep) => AddArc(new RectangleF(x, y, w, h), start, sweep);
        public void AddPie(RectangleF r, float start, float sweep) { var c = new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); P.MoveTo(c.X, c.Y); P.ArcTo(SkiaUtil.R(r), start, sweep, false); P.Close(); _open = false; }
        public void AddPie(float x, float y, float w, float h, float s, float e) => AddPie(new RectangleF(x, y, w, h), s, e);
        public void AddPolygon(PointF[] pts) { if (pts.Length < 3) return; P.AddPoly(pts.Select(SkiaUtil.P).ToArray(), true); _open = false; }
        public void AddPolygon(Point[] pts) => AddPolygon(pts.Select(p => (PointF)p).ToArray());
        public void AddBezier(PointF a, PointF b, PointF c, PointF d) { Begin(a.X, a.Y); P.CubicTo(b.X, b.Y, c.X, c.Y, d.X, d.Y); _open = true; }
        public void AddBezier(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4) => AddBezier(new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3), new PointF(x4, y4));
        public void AddCurve(PointF[] pts) { AddCurve(pts, 0.5f); }
        public void AddCurve(PointF[] pts, float tension)
        {
            if (pts.Length < 2) return; Begin(pts[0].X, pts[0].Y);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                var p0 = pts[Math.Max(0, i - 1)]; var p1 = pts[i]; var p2 = pts[i + 1]; var p3 = pts[Math.Min(pts.Length - 1, i + 2)];
                float k = tension / 3f * 2f / 1f;
                P.CubicTo(p1.X + (p2.X - p0.X) * tension / 3 * 1, p1.Y + (p2.Y - p0.Y) * tension / 3 * 1, p2.X - (p3.X - p1.X) * tension / 3 * 1, p2.Y - (p3.Y - p1.Y) * tension / 3 * 1, p2.X, p2.Y); _ = k;
            }
            _open = true;
        }
        public void AddClosedCurve(PointF[] pts) { AddCurve(pts.Concat(new[] { pts[0] }).ToArray()); CloseFigure(); }
        public void AddPath(GraphicsPath path, bool connect) { P.AddPath(path.P); _open = false; }
        public void AddString(string s, FontFamily family, int style, float emSize, PointF origin, StringFormat? fmt)
        {
            var f = SkiaUtil.MakeFont(family.Name, emSize, (style & 1) != 0, (style & 2) != 0);
            using var sp = f.GetTextPath(s, new SKPoint(origin.X, origin.Y + -f.Metrics.Ascent));
            if (sp != null) P.AddPath(sp); _open = false;
        }
        public void AddString(string s, FontFamily family, int style, float emSize, Point origin, StringFormat? fmt) => AddString(s, family, style, emSize, (PointF)origin, fmt);
        public RectangleF GetBounds() { var b = P.TightBounds; return new RectangleF(b.Left, b.Top, b.Width, b.Height); }
        public RectangleF GetBounds(Matrix? m) { if (m == null) return GetBounds(); using var c = new SKPath(P); c.Transform(m.M); var b = c.TightBounds; return new RectangleF(b.Left, b.Top, b.Width, b.Height); }
        public RectangleF GetBounds(Matrix? m, Pen? pen) => GetBounds(m);
        public bool IsVisible(float x, float y) => P.Contains(x, y);
        public bool IsVisible(PointF p) => P.Contains(p.X, p.Y);
        public bool IsVisible(Point p) => P.Contains(p.X, p.Y);
        public bool IsOutlineVisible(float x, float y, Pen pen) { using var paint = new SKPaint(); pen.Apply(paint); using var o = paint.GetFillPath(P); return o != null && o.Contains(x, y); }
        public bool IsOutlineVisible(PointF p, Pen pen) => IsOutlineVisible(p.X, p.Y, pen);
        public void Transform(Matrix m) { P.Transform(m.M); }
        public void Flatten() { }
        public void Flatten(Matrix? m) { }
        public void Flatten(Matrix? m, float flatness) { }
        public void Widen(Pen pen) { using var paint = new SKPaint(); pen.Apply(paint); var o = paint.GetFillPath(P); if (o != null) { P.Dispose(); P = o; P.FillType = SKPathFillType.Winding; } }
        public void Widen(Pen pen, Matrix? m) => Widen(pen);
        public void Reverse() { }
        public object Clone() { var g = new GraphicsPath(); g.P.Dispose(); g.P = new SKPath(P); g._open = _open; return g; }
        public void Dispose() { P.Dispose(); }
    }

    public sealed class GraphicsPathIterator : IDisposable { public GraphicsPathIterator(GraphicsPath p) { } public void Dispose() { } }

    public sealed class Region : IDisposable, ICloneable
    {
        internal SKRegion R = new();
        public Region() { R.SetRect(new SKRectI(-100000, -100000, 100000, 100000)); }
        public Region(Rectangle r) { R.SetRect(new SKRectI(r.Left, r.Top, r.Right, r.Bottom)); }
        public Region(RectangleF r) : this(Rectangle.Round(r)) { }
        public Region(GraphicsPath p)
        {
            using var clip = new SKRegion(); clip.SetRect(new SKRectI(-100000, -100000, 100000, 100000));
            R.SetPath(p.P, clip);
        }
        public void MakeEmpty() { R.SetEmpty(); }
        public void MakeInfinite() { R.SetRect(new SKRectI(-100000, -100000, 100000, 100000)); }
        public bool IsEmpty(Graphics g) => R.IsEmpty;
        public bool IsInfinite(Graphics g) => false;
        public void Intersect(Rectangle r) => R.Op(new SKRectI(r.Left, r.Top, r.Right, r.Bottom), SKRegionOperation.Intersect);
        public void Intersect(RectangleF r) => Intersect(Rectangle.Round(r));
        public void Intersect(Region o) => R.Op(o.R, SKRegionOperation.Intersect);
        public void Intersect(GraphicsPath p) { using var o = new Region(p); Intersect(o); }
        public void Union(Rectangle r) => R.Op(new SKRectI(r.Left, r.Top, r.Right, r.Bottom), SKRegionOperation.Union);
        public void Union(RectangleF r) => Union(Rectangle.Round(r));
        public void Union(Region o) => R.Op(o.R, SKRegionOperation.Union);
        public void Union(GraphicsPath p) { using var o = new Region(p); Union(o); }
        public void Exclude(Rectangle r) => R.Op(new SKRectI(r.Left, r.Top, r.Right, r.Bottom), SKRegionOperation.Difference);
        public void Exclude(RectangleF r) => Exclude(Rectangle.Round(r));
        public void Exclude(Region o) => R.Op(o.R, SKRegionOperation.Difference);
        public void Exclude(GraphicsPath p) { using var o = new Region(p); Exclude(o); }
        public void Xor(Rectangle r) => R.Op(new SKRectI(r.Left, r.Top, r.Right, r.Bottom), SKRegionOperation.XOR);
        public void Translate(int dx, int dy) { R.Translate(dx, dy); }
        public bool IsVisible(Point p) => R.Contains(p.X, p.Y);
        public bool IsVisible(int x, int y) => R.Contains(x, y);
        public bool IsVisible(float x, float y) => R.Contains((int)Math.Floor(x), (int)Math.Floor(y));
        public bool IsVisible(Rectangle r) => R.Intersects(new SKRectI(r.Left, r.Top, r.Right, r.Bottom));
        public RectangleF GetBounds(Graphics g) { var b = R.Bounds; return new RectangleF(b.Left, b.Top, b.Width, b.Height); }
        public Region Clone() => new() { R = new SKRegion(R) };
        object ICloneable.Clone() => Clone();
        public void Dispose() { R.Dispose(); }
    }
}
