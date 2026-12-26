using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace MixDock.Ui;

internal static class Theme
{
    // HARP product-family palette (source of truth: harp-tokens.css). Pure black base; surfaces step up in
    // small, even increments so hierarchy comes from contrast, not gradients. No purple; red = danger only.
    public static readonly Color Background = Color.FromArgb(0x00, 0x00, 0x00),  // bg
        Surface = Color.FromArgb(0x15, 0x15, 0x17),                             // s1
        Raised = Color.FromArgb(0x22, 0x22, 0x26),                              // s2
        Edge = Color.FromArgb(0x2D, 0x2D, 0x32),                                // s3
        Text = Color.FromArgb(0xF5, 0xF5, 0xF7),                                // label
        Muted = Color.FromArgb(0xA3, 0xA3, 0xAB),                               // label2
        Cyan = Color.FromArgb(0x5E, 0xEA, 0xD4),                                // sense (deck A)
        Amber = Color.FromArgb(0xF6, 0xAD, 0x55),                               // accent (deck B / primary)
        Red = Color.FromArgb(0xFF, 0x61, 0x59),                                 // danger
        Green = Color.FromArgb(0x4A, 0xDE, 0x80),                               // ok
        Idle = Color.FromArgb(0x0B, 0x0B, 0x0D);                                // chrome
    public static readonly Color Pink = Amber; // compatibility alias (kept)
    // Extra HARP tokens used across the shell.
    public static readonly Color Label3 = Color.FromArgb(0x8B, 0x8B, 0x94), LabelOff = Color.FromArgb(0x5E, 0x5E, 0x66),
        AccentHi = Color.FromArgb(0xFF, 0xCF, 0x8F), AccentInk = Color.FromArgb(0x1E, 0x14, 0x07),
        Warn = Color.FromArgb(0xF5, 0xD0, 0x4A), Air = Color.FromArgb(0x8C, 0xCB, 0xFF),
        S4 = Color.FromArgb(0x38, 0x38, 0x3E), Line = Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF); // hairline: white 8%
    // 2026-12-26 hardware finish: graphite key tops, inset grooves and panel faces (still the HARP slate family; no purple, no neon).
    public static readonly Color KeyTop = Color.FromArgb(0x2E, 0x2E, 0x36), KeyBottom = Color.FromArgb(0x17, 0x17, 0x1A),
        PanelTop = Color.FromArgb(0x20, 0x20, 0x25), PanelBottom = Color.FromArgb(0x10, 0x10, 0x13),
        Groove = Color.FromArgb(0x08, 0x08, 0x0A), Bevel = Color.FromArgb(0x45, 0x45, 0x4F), Hot = Color.FromArgb(0xFF, 0xFF, 0xFF);

    public static Color Alpha(Color c, int a) => Color.FromArgb(Math.Clamp(a, 0, 255), c.R, c.G, c.B);
    public static Color Mix(Color a, Color b, float t) { t = Math.Clamp(t, 0f, 1f); return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }

    /// <summary>GDI+ throws OutOfMemoryException for zero/negative/NaN rects, pens and sweeps; these helpers skip such draws.</summary>
    public static bool Ok(RectangleF r) => float.IsFinite(r.X) && float.IsFinite(r.Y) && float.IsFinite(r.Width) && float.IsFinite(r.Height) && r.Width >= 1 && r.Height >= 1;
    public static void Arc(Graphics g, Pen p, RectangleF r, float start, float sweep)
    {
        if (!Ok(r) || !float.IsFinite(start) || !float.IsFinite(sweep)) return;
        sweep = Math.Clamp(sweep, -360f, 360f); if (Math.Abs(sweep) < .01f) return;
        g.DrawArc(p, r, start, sweep);
    }
    public static void Ellipse(Graphics g, Pen p, RectangleF r) { if (Ok(r)) g.DrawEllipse(p, r); }
    public static void Ellipse(Graphics g, Brush b, RectangleF r) { if (Ok(r)) g.FillEllipse(b, r); }
    public static LinearGradientBrush? Gradient(RectangleF r, Color a, Color b, float angle) => Ok(r) ? new LinearGradientBrush(r, a, b, angle) : null;
    /// <summary>Top-to-bottom face gradient (graphite key caps, panels, caps). The rectangle is nudged to a valid size first.</summary>
    public static LinearGradientBrush? VGrad(RectangleF r, Color top, Color bottom)
    {
        if (!Ok(r)) return null;
        var g = new RectangleF(r.X, r.Y, r.Width, Math.Max(2f, r.Height));
        return new LinearGradientBrush(g, top, bottom, 90f) { WrapMode = WrapMode.TileFlipY };
    }
    /// <summary>Radial dome shading for round caps (highlight slightly above-left of centre).</summary>
    public static PathGradientBrush? Dome(RectangleF r, Color centre, Color edge, float fx = .36f, float fy = .30f)
    {
        if (!Ok(r)) return null;
        var path = new GraphicsPath(); path.AddEllipse(r);
        var b = new PathGradientBrush(path) { CenterColor = centre, SurroundColors = new[] { edge }, CenterPoint = new PointF(r.X + r.Width * fx, r.Y + r.Height * fy) };
        path.Dispose();
        return b;
    }
    /// <summary>A paint glitch must never show an error dialog: log once per call site and skip the frame.</summary>
    [ThreadStatic] private static float _paintScale;
    public static void Guard(Action paint, string where, Control? control = null)
    {
        float before=_paintScale;
        _paintScale=control==null?1:UiMetrics.Scale(control);
        try { paint(); }
        catch (Exception ex) when (ex is OutOfMemoryException or ArgumentException or InvalidOperationException or System.Runtime.InteropServices.ExternalException or OverflowException)
        { if (_lastGuard != where) { _lastGuard = where; Log.Write($"paint skipped in {where}: {ex.GetType().Name} {ex.Message}"); } }
        finally { _paintScale=before; }
    }
    private static string? _lastGuard;
    // Shared type scale in logical points. Console fonts use explicit pixels to avoid double DPI scaling.
    // Font families: prefer the HARP typeface (Geist / Geist Mono) when installed, else Segoe UI / Consolas,
    // else the system default. Resolved once against FontFamily.Families and cached.
    private static string ResolveFamily(string[] preferred, Func<string> fallback)
    {
        foreach (var want in preferred)
            if (FontFamily.Families.Any(f => string.Equals(f.Name, want, StringComparison.OrdinalIgnoreCase)))
                return want;
        return fallback();
    }
    public static readonly string TextFamily = ResolveFamily(new[] { "Geist", "Segoe UI" }, () => FontFamily.GenericSansSerif.Name);
    public static readonly string NumericFamily = ResolveFamily(new[] { "Geist Mono", "Consolas" }, () => FontFamily.GenericMonospace.Name);
    private static float TypeSize(float size) => size switch
    {
        <= 7 => 7, <= 8 => 8, <= 9 => 9, <= 11 => 11, <= 14 => 14, _ => size
    };
    public static Font Font(float size, bool bold = false) =>
        new(TextFamily, TypeSize(size), bold ? FontStyle.Bold : FontStyle.Regular);
    public static Font PixelFont(float points, float scale, bool bold = false, bool numeric = false) =>
        new(numeric ? NumericFamily : TextFamily, Math.Max(7, TypeSize(points) * 96 / 72 * scale),
            bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath(); float d = Math.Min(radius*2, Math.Min(r.Width,r.Height));
        p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90); p.CloseFigure(); return p;
    }
    public static void TextAt(Graphics g,string text,Rectangle r,float size,Color color,bool bold=false,bool center=false,bool numeric=false)
    {
        using var f = PixelFont(size,_paintScale>0?_paintScale:1,bold,numeric);
        TextRenderer.DrawText(g,text,f,r,color,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|
            (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
    }
    /// <summary>A horizontal light bar painted with a solid fill: top line = raised edge highlight, bottom shade = inset lip.</summary>
    public static void BevelLine(Graphics g, RectangleF r, Color top, float s)
    {
        if (!Ok(r)) return;
        using var b = new SolidBrush(top);
        g.FillRectangle(b, r.X, r.Y, r.Width, s);
        using var d = new SolidBrush(Color.FromArgb(90, 0, 0, 0));
        g.FillRectangle(d, r.X, r.Y + s, r.Width, s);
    }
}
public class SurfacePanel : Panel
{
    public SurfacePanel() { DoubleBuffered=true; BackColor=Theme.Surface; ResizeRedraw=true; }
    protected override void OnPaint(PaintEventArgs e) => Theme.Guard(() => PaintCore(e), "Theme.1", this);
    private void PaintCore(PaintEventArgs e)
    {
        if(Width<2 || Height<2) return;
        var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
        var box=new RectangleF(.5f,.5f,Width-1.5f,Height-1.5f);
        using var p=Theme.Round(box,4*UiMetrics.Scale(this));
        using (var b=Theme.VGrad(box,Theme.PanelTop,Theme.PanelBottom)) { if (b != null) g.FillPath(b,p); else { using var sb=new SolidBrush(Theme.Surface); g.FillPath(sb,p); } }
        using var shadow=new Pen(Color.FromArgb(120,0,0,0)); g.DrawPath(shadow,p);
        g.DrawPath(shadow,p);   // dark lip (double = 2px feel, reads as a recessed card)
        using var inner=Theme.Round(new RectangleF(box.X+1,box.Y+1,box.Width-2,box.Height-2),3*UiMetrics.Scale(this));
        using var pen=new Pen(Theme.Edge); g.DrawPath(pen,inner);
        // hairline light along the top edge: the card looks raised instead of drawn with a flat outline
        using var hi=new Pen(Color.FromArgb(30,255,255,255));
        if(Width>12) g.DrawLine(hi,box.X+4,box.Y+1.4f,box.Right-4,box.Y+1.4f);
        base.OnPaint(e);
    }
}
public sealed class StudioButton : Button
{
    private bool _hover;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color Accent {get;set;}=Theme.Muted;
    private bool _active;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Active
    {
        get => _active;
        set { if (_active == value) return; _active = value; Invalidate(); }
    }
    public StudioButton()
    {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0; BackColor=Theme.Surface; ForeColor=Theme.Text;
        Cursor=Cursors.Hand; Font=Theme.Font(9,true); AccessibleRole=AccessibleRole.PushButton;
    }
    protected override void OnMouseEnter(EventArgs e) {_hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e) {_hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e) { Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Invalidate(); base.OnMouseUp(e); }
    /// <summary>Optional status lamp along the bottom edge (e.g. pad has a sample or a hot cue).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? Lamp
    {
        get => _lamp;
        set { if (_lamp == value) return; _lamp = value; Invalidate(); }
    }
    private Color? _lamp;
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnPaint(PaintEventArgs e) => Theme.Guard(() => PaintCore(e), "Theme.2", this);
    private void PaintCore(PaintEventArgs e)
    {
        var g=e.Graphics;
        // the Button base never repaints the background under UserPaint: without this, old text and the
        // anti-aliased edge pixels of earlier frames ghost through the translucent fill (garbled labels, stray marks)
        g.Clear(Parent?.BackColor ?? Theme.Background);
        if(Width<4||Height<4)return;
        float s=UiMetrics.Scale(this);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        bool lit=Active;
        bool cli=Accent!=Theme.Muted,busy=lit||_hover||Focused;
        float rad=Math.Min(6*s,Height*.30f);
        var box=new RectangleF(1,1,Width-2.6f,Height-2.6f);
        // soft halo just outside the key cap: the face fill below covers the inner half, so a thin lit ring stays visible
        if(cli&&(lit||_hover||Focused))
        {
            var halo=RectangleF.Inflate(box,1.2f*s,1.2f*s);
            if(halo.X>=0&&halo.Y>=0&&halo.Right<=Width&&halo.Bottom<=Height)
            {
                using var gp=Theme.Round(halo,rad+1.2f*s);
                using var gb=new Pen(Theme.Alpha(Accent,lit?130:Focused?85:45),lit?2.2f*s:1.6f*s);
                g.DrawPath(gb,gp);
            }
            else
            {
                using var gp=Theme.Round(new RectangleF(.4f,.4f,Width-.8f,Height-.8f),rad+.4f*s);
                using var gb=new Pen(Theme.Alpha(Accent,lit?120:Focused?80:40),2.4f*s);
                g.DrawPath(gb,gp);
            }
        }
        using var path=Theme.Round(box,rad);
        Color top,bot,edge,text;
        if(lit)
        {
            top=Theme.Mix(Accent,Theme.Text,.36f); bot=Theme.Mix(Accent,Theme.Background,.12f); edge=Theme.Mix(Accent,Theme.Text,.5f); text=Theme.AccentInk;
        }
        else if(!Enabled)
        {
            top=Theme.Mix(Theme.KeyTop,Theme.Idle,.55f); bot=Theme.Mix(Theme.KeyBottom,Theme.Idle,.55f); edge=Color.FromArgb(0x24,0x24,0x28); text=Theme.LabelOff;
        }
        else if(_hover)
        {
            top=cli?Theme.Mix(Theme.KeyTop,Accent,.22f):Theme.Mix(Theme.KeyTop,Theme.Text,.10f); bot=Theme.Mix(Theme.KeyBottom,cli?Accent:Theme.Text,.10f); edge=cli?Theme.Alpha(Accent,190):Theme.Bevel; text=Theme.Text;
        }
        else
        {
            top=Theme.KeyTop; bot=Theme.KeyBottom; edge=Theme.Edge; text=ForeColor;
        }
        using(var fb=Theme.VGrad(box,top,bot)) { if(fb!=null)g.FillPath(fb,path); else { using var sb=new SolidBrush(Theme.Mix(top,bot,.5f)); g.FillPath(sb,path); } }
        // face finish: top bevel light, inner dark lip, crisp edge (a moulded key cap, not a flat pill)
        using(var lp=new Pen(Color.FromArgb(lit?120:70,0,0,0),1f)){if(Theme.Ok(new RectangleF(box.X,box.Y,box.Width,box.Height)))g.DrawPath(lp,Theme.Round(new RectangleF(box.X+.6f,box.Y+.6f,box.Width-1.2f,box.Height-1.2f),Math.Max(1,rad-.6f)));}
        using(var eb=new Pen(edge,Focused&&!lit?2f:1f))g.DrawPath(eb,path);
        if(box.Width>10*s&&box.Height>8*s)
        {
            using var hi=new Pen(Color.FromArgb(lit?110:56,255,255,255),Math.Max(1,s*.9f));
            g.DrawLine(hi,box.X+rad*.7f,box.Y+1.3f*s,box.Right-rad*.7f,box.Y+1.3f*s);
        }
        // coloured skirt along the bottom: deck accent identity on idle keys, bright bar when lit
        if(cli&&box.Width>8*s)
        {
            float th=Math.Max(1.5f,2*s), sw=box.Width-2*Math.Max(3*s,rad);
            var skirt=new RectangleF(box.X+Math.Max(3*s,rad),box.Bottom-th-1.2f*s,sw,th);
            using var sb=new SolidBrush(lit?Theme.Alpha(Theme.AccentInk,90):Theme.Alpha(Accent,busy?230:95));
            g.FillRectangle(sb,skirt);
        }
        if(_lamp is Color lamp&&!lit)
        {
            var lr=new RectangleF(box.X+4*s,box.Bottom-4*s,box.Width-8*s,Math.Max(2,2*s));
            using var lg=new SolidBrush(Theme.Alpha(lamp,70)); g.FillRectangle(lg,RectangleF.Inflate(lr,0,1.6f*s));
            using var lb=new SolidBrush(lamp); g.FillRectangle(lb,lr);
        }
        var tr=new Rectangle((int)box.X,(int)(box.Y-(lit?0:0)),(int)box.Width-1,(int)box.Height-1);
        TextRenderer.DrawText(g,Text,Font,tr,text,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
    }
}
