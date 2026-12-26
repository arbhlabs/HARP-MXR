using System.Drawing.Drawing2D;
using System.ComponentModel;
namespace MixDock.Ui;

public sealed class Knob : Control
{
    private int _value=50,_initial; private Point _start; private bool _drag,_hover;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public string Caption {get;set;}="EQ";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public bool Bipolar {get;set;}=true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color Accent {get;set;}=Theme.Cyan;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value {get=>_value;set {int v=Math.Clamp(value,0,100);if(v==_value&&_precise==v)return;_value=v;_precise=v;Invalidate();ValueChanged?.Invoke(this,EventArgs.Empty);}}
    public event EventHandler? ValueChanged;
    /// <summary>Raised only for user edits (mouse, wheel, keys, double-click), not for programmatic/pad writes.</summary>
    public event EventHandler? UserEdited;
    private double _precise=50;
    /// <summary>Full-precision value (the pad's fine filter drives fractions; Value is the rounded view).</summary>
    public double Precise=>_precise;
    public void SetPrecise(double v){v=Math.Clamp(v,0,100);if(v==_precise)return;_precise=v;int iv=(int)Math.Round(v);if(iv!=_value){_value=iv;}Invalidate();ValueChanged?.Invoke(this,EventArgs.Empty);}
    private void UserSet(int v){int before=_value;double bp=_precise;Value=v;if(_value!=before||_precise!=bp)UserEdited?.Invoke(this,EventArgs.Empty);}
    public Knob() {Size=new(112,116);DoubleBuffered=true;ResizeRedraw=true;TabStop=true;Cursor=Cursors.Hand;BackColor=Theme.Surface;AccessibleRole=AccessibleRole.Slider;}
    protected override void OnPaint(PaintEventArgs e) => Theme.Guard(() => PaintCore(e), "Knob.1", this);

    /// <summary>One knob face: recessed bezel, tick ring, LED value arc with glow, domed cap and pointer. Shared by the large and the compact layout.</summary>
    private void Face(Graphics g, float cx, float cy, float r, float s, Color accent, bool hot)
    {
        if (r < 4 * s) return;
        bool bipolar = Bipolar;
        float sweep = (float)_precise * 2.7f, delta = bipolar ? sweep - 135f : sweep;
        // recessed bezel dish behind the ring
        var dish = new RectangleF(cx - r - 3 * s, cy - r - 3 * s, 2 * r + 6 * s, 2 * r + 6 * s);
        using (var db = Theme.Dome(dish, Theme.Mix(Theme.KeyTop, Theme.Background, .35f), Theme.Groove, .42f, .22f)) if (db != null) Theme.Ellipse(g, db, dish);
        // ticks around the sweep (major ticks at both ends and at 12 o'clock, minor between)
        using (var tick = new Pen(Theme.Bevel, Math.Max(1, .9f * s)))
            for (int i = 0; i <= 10; i++)
            {
                if (i % 2 == 1 && r < 18 * s) continue;
                double a = (135 + i * 27) * Math.PI / 180;
                float r0 = r + 1.5f * s, r1 = r + (i % 5 == 0 ? 4.6f : 3.2f) * s;
                g.DrawLine(tick, cx + (float)Math.Cos(a) * r0, cy + (float)Math.Sin(a) * r0, cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1);
            }
        // groove ring
        var ring = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);
        float tw = Math.Max(2f, r * .20f);
        using (var track = new Pen(Theme.Groove, tw)) Theme.Arc(g, track, ring, 135, 270);
        using (var lip = new Pen(Theme.Alpha(Theme.Text, 16), Math.Max(1, .7f * s))) Theme.Arc(g, lip, new RectangleF(cx - r - tw * .5f, cy - r - tw * .5f, 2 * r + tw, 2 * r + tw), 135, 270);
        // value arc: soft halo first (still a thin round-capped stroke), then the crisp LED arc
        if (float.IsFinite(delta) && Math.Abs(delta) > .3f)
        {
            using (var halo = new Pen(Theme.Alpha(accent, hot ? 85 : 50), tw * 1.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                Theme.Arc(g, halo, ring, bipolar ? Math.Min(270, 270 + delta) : 135, Math.Abs(delta));
            using (var arc = new Pen(hot ? Theme.Mix(accent, Theme.Text, .3f) : accent, tw) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                Theme.Arc(g, arc, ring, bipolar ? Math.Min(270, 270 + delta) : 135, Math.Abs(delta));
        }
        // domed cap with drop shadow under it
        float rc = r - tw * .55f - 1.6f * s;
        if (rc < 3 * s) return;
        var cap = new RectangleF(cx - rc, cy - rc, 2 * rc, 2 * rc);
        using (var sh = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) Theme.Ellipse(g, sh, new RectangleF(cap.X + .5f * s, cap.Y + 1.6f * s, cap.Width, cap.Height));
        using (var db = Theme.Dome(cap, Theme.Mix(Theme.Raised, Theme.Text, .26f), Theme.Mix(Theme.Idle, Theme.Background, .5f), .34f, .26f)) if (db != null) Theme.Ellipse(g, db, cap);
        using (var rim = new Pen(hot ? Theme.Alpha(accent, 220) : Theme.Bevel, 1.1f * s)) Theme.Ellipse(g, rim, RectangleF.Inflate(cap, -.5f * s, -.5f * s));
        // glossy top crescent
        using (var gl = new Pen(Color.FromArgb(hot ? 90 : 52, 255, 255, 255), Math.Max(1, .9f * s)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            Theme.Arc(g, gl, RectangleF.Inflate(cap, -1.8f * s, -1.8f * s), 205, 130);
        // pointer: bright bar from the hub to the rim
        double ang = (135 + _precise * 2.7) * Math.PI / 180;
        float ux = (float)Math.Cos(ang), uy = (float)Math.Sin(ang);
        using (var ptr = new Pen(hot ? accent : Theme.Text, Math.Max(1.6f, 2.1f * s)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(ptr, cx + ux * rc * .28f, cy + uy * rc * .28f, cx + ux * rc * .84f, cy + uy * rc * .84f);
        if (hot) { using var dot = new SolidBrush(accent); Theme.Ellipse(g, dot, new RectangleF(cx - 1.6f * s, cy - 1.6f * s, 3.2f * s, 3.2f * s)); }
    }

    private void PaintCore(PaintEventArgs e)
    {
        if(Height<80*UiMetrics.Scale(this)){PaintCompact(e.Graphics);return;}
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float s=Math.Min(UiMetrics.Scale(this),Math.Min(Height/96f,Width/80f)),cx=Width/2f,cy=48*s,r=25*s;
        Theme.TextAt(g,Caption,new(0,0,Width,(int)(19*s)),8.5f,Theme.Muted,true,true);
        Face(g, cx, cy, r, s, Accent, _hover || Focused || _drag);
        // centre detent mark
        using(var p=new Pen(Theme.Muted,s))g.DrawLine(p,cx,cy-r-6.5f*s,cx,cy-r-4.2f*s);
        string value=Bipolar?$"{(Value-50)*.24:+0.0;-0.0;0.0} dB":$"{Value}%";
        if(Caption=="FILTER")value=Math.Abs(_precise-50)<0.05?"OFF":$"{(_precise<50?"LOW-PASS":"HIGH-PASS")} {Math.Abs(_precise-50)*2:0.0}%";
        Theme.TextAt(g,value,new(0,(int)(76*s),Width,(int)(19*s)),Caption=="FILTER"?8:9,Accent,true,true,numeric:true);
    }
    private void PaintCompact(Graphics g)
    {
        g.SmoothingMode=SmoothingMode.AntiAlias;float s=UiMetrics.Scale(this),cx=Width/2f,r=Math.Min(15*s,(Height-18*s)/2f),cy=r+3*s;
        if(r<4)return;
        Face(g, cx, cy, r, s, Accent, _hover || Focused || _drag);
        // centre detent: the 12 o'clock reference so cut/boost reads at a glance
        using (var det = new Pen(Bipolar ? Theme.Muted : Theme.Edge, Math.Max(1, s)))
            g.DrawLine(det, cx, cy - r - 5.6f * s, cx, cy - r - 3.2f * s);
        string caption=Caption=="FILTER"?(Math.Abs(_precise-50)<0.05?"FILTER":_precise<50?$"LP {Math.Abs(_precise-50)*2:0}%":$"HP {Math.Abs(_precise-50)*2:0}%"):Caption;
        Theme.TextAt(g,caption,new Rectangle(0,(int)(cy+r+1.5f*s),Width,(int)(15*s)),8,Caption=="FILTER"&&Math.Abs(_precise-50)>=0.05?Accent:Theme.Muted,true,true);
    }
    protected override void OnMouseEnter(EventArgs e){_hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){_hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
    protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();_drag=true;_start=e.Location;_initial=Value;Capture=true;Invalidate();}base.OnMouseDown(e);}
    protected override void OnMouseMove(MouseEventArgs e){if(_drag){int v=_initial+(int)((_start.Y-e.Y)/(2*UiMetrics.Scale(this)));UserSet(Math.Abs(v-50)<=2?50:v);}base.OnMouseMove(e);}
    protected override void OnMouseUp(MouseEventArgs e){_drag=false;Capture=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)_drag=false;base.OnMouseCaptureChanged(e);}
    protected override void OnMouseWheel(MouseEventArgs e){UserSet(Value+Math.Sign(e.Delta));base.OnMouseWheel(e);}
    protected override void OnDoubleClick(EventArgs e){UserSet(Bipolar?50:85);base.OnDoubleClick(e);}
    protected override bool IsInputKey(Keys k)=>(k&Keys.KeyCode)is Keys.Left or Keys.Right or Keys.Up or Keys.Down||base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if(e.KeyCode is Keys.Up or Keys.Right){UserSet(Value+1);e.Handled=true;}
        if(e.KeyCode is Keys.Down or Keys.Left){UserSet(Value-1);e.Handled=true;}
        if(e.KeyCode==Keys.Home){UserSet(50);e.Handled=true;}base.OnKeyDown(e);
    }
}
