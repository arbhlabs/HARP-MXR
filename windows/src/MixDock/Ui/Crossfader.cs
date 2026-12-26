using System.ComponentModel;
using System.Drawing.Drawing2D;
namespace MixDock.Ui;

public class Fader : Control
{
    private int _value=50;private bool _hover;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public bool Vertical {get;set;}
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public bool Blend {get;set;}
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public Color Accent {get;set;}=Theme.Text;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public int ResetValue {get;set;}=85;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value {get=>_value;set{int v=Math.Clamp(value,0,100);if(v==_value)return;_value=v;Invalidate();ValueChanged?.Invoke(this,EventArgs.Empty);}}
    // Reflect an engine-driven fade without sending the rounded display value back to the mixer.
    internal void DisplayValue(int value)
    {
        int next = Math.Clamp(value,0,100);
        if (next == _value) return;
        _value = next;
        Invalidate();
    }
    public event EventHandler? ValueChanged;
    public Fader(){DoubleBuffered=true;ResizeRedraw=true;TabStop=true;Cursor=Cursors.Hand;BackColor=Theme.Surface;AccessibleRole=AccessibleRole.Slider;}
    protected override void OnPaint(PaintEventArgs e) => Theme.Guard(() => PaintCore(e), "Crossfader.1", this);
    private void PaintCore(PaintEventArgs e)
    {
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float s=UiMetrics.Scale(this),start=24*s,end=(Vertical?Height:Width)-24*s;
        if(end<=start)return;float axis=Vertical?Width/2f:Height/2f;
        PointF P(float v,float off=0)=>Vertical?new(axis+off,v):new(v,axis+off);
        // tick ladder: minor ticks each 10 %, longer ticks at the ends and the centre detent
        for(int i=0;i<=10;i++){
            float pos=start+(end-start)*i/10; bool major=i%5==0; float len=(major?10f:6f)*s;
            using var p=new Pen(i==5?Theme.Muted:Theme.Edge,s);
            if(Vertical)g.DrawLine(p,axis-len,pos,axis+len,pos);
            else g.DrawLine(p,pos,axis-len,pos,axis+len);
        }
        // recessed channel: dark groove with a soft outer lip
        float gw=10*s;
        using(var outer=new Pen(Color.FromArgb(70,Theme.Bevel),gw+2*s){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(outer,P(start),P(end));
        using(var groove=new Pen(Theme.Groove,gw){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(groove,P(start),P(end));
        using(var lip=new Pen(Color.FromArgb(22,255,255,255),Math.Max(1,s))){if(Vertical)g.DrawLine(lip,axis-gw*.5f,start,axis-gw*.5f,end);else g.DrawLine(lip,start,axis+gw*.5f+1, end,axis+gw*.5f+1);}
        float at=start+(end-start)*(Vertical?100-Value:Value)/100;
        // lit travel: blend colours run A (cyan) -> B (amber); a plain fader lights the accent from its rest end to the cap
        float bw=4.5f*s;
        if(Blend){
            using var a=new Pen(Theme.Alpha(Theme.Cyan,150),bw){StartCap=LineCap.Round,EndCap=LineCap.Flat};
            using var b=new Pen(Theme.Alpha(Theme.Amber,150),bw){StartCap=LineCap.Flat,EndCap=LineCap.Round};
            float mid=start+(end-start)*.5f;
            g.DrawLine(a,P(start),P(mid)); g.DrawLine(b,P(mid),P(end));
            using var la=new Pen(Theme.Cyan,bw+1*s){StartCap=LineCap.Round,EndCap=LineCap.Flat};
            using var lb=new Pen(Theme.Amber,bw+1*s){StartCap=LineCap.Flat,EndCap=LineCap.Round};
            if(at>start+1) g.DrawLine(la,P(start),P(Math.Max(start,at)));
            if(at<end-1) g.DrawLine(lb,P(Math.Min(end,at)),P(end));
        } else {
            using var bg=new Pen(Theme.Alpha(Accent,40),bw){StartCap=LineCap.Round,EndCap=LineCap.Round};g.DrawLine(bg,P(Vertical?end:start),P(at));
            using var halo=new Pen(Theme.Alpha(Accent,60),bw*2.1f){StartCap=LineCap.Round,EndCap=LineCap.Flat};
            using var p=new Pen(Accent,bw+1*s){StartCap=LineCap.Round,EndCap=LineCap.Flat};
            if(Math.Abs(at-(Vertical?end:start))>2){g.DrawLine(halo,P(Vertical?end:start),P(at));g.DrawLine(p,P(Vertical?end:start),P(at));}
        }
        // cap: shadow, graphite gradient face, bevel edge, grip lines and a lit centre stripe
        float thumbHalf=Math.Min(16*s,Height/2f-2);
        var thumb=Vertical?new RectangleF(axis-21*s,at-10*s,42*s,20*s):new RectangleF(at-8.5f*s,axis-thumbHalf,17*s,2*thumbHalf);
        if(!Theme.Ok(thumb))return;
        bool hot=_hover||Focused;
        using(var sh=new SolidBrush(Color.FromArgb(120,0,0,0))){using var sp=Theme.Round(new RectangleF(thumb.X,thumb.Y+1.6f*s,thumb.Width,thumb.Height),4*s);g.FillPath(sh,sp);}
        using var path=Theme.Round(thumb,4*s);
        using(var fill=Theme.VGrad(thumb,hot?Theme.Mix(Theme.KeyTop,Accent,.22f):Theme.KeyTop,Theme.KeyBottom))if(fill!=null)g.FillPath(fill,path);
        using var edge=new Pen(hot?Theme.Alpha(Accent,230):Theme.Bevel,1.2f*s);g.DrawPath(edge,path);
        using(var hi=new Pen(Color.FromArgb(70,255,255,255),Math.Max(1,s))){
            if(Vertical)g.DrawLine(hi,thumb.X+4*s,thumb.Y+1.6f*s,thumb.Right-4*s,thumb.Y+1.6f*s);
            else g.DrawLine(hi,thumb.X+3*s,thumb.Y+1.6f*s,thumb.Right-3*s,thumb.Y+1.6f*s);
        }
        // grip ribs (three dark lines) + the read line across the cap
        using(var grip=new Pen(Color.FromArgb(140,0,0,0),Math.Max(1,s*.9f))){
            for(int k=-1;k<=1;k++){if(Vertical)g.DrawLine(grip,thumb.X+8*s,at+k*4.2f*s,thumb.Right-8*s,at+k*4.2f*s);else g.DrawLine(grip,at+k*4.2f*s,thumb.Y+5*s,at+k*4.2f*s,thumb.Bottom-5*s);}
        }
        using var line=new Pen(hot?Theme.Alpha(Accent,235):Theme.Alpha(Theme.Text,220),2*s){StartCap=LineCap.Round,EndCap=LineCap.Round};
        if(Vertical)g.DrawLine(line,axis-11*s,at,axis+11*s,at);else g.DrawLine(line,at,axis-thumbHalf+4*s,at,axis+thumbHalf-4*s);
    }
    private void SetAt(Point p){float pad=24*UiMetrics.Scale(this);int v=(int)Math.Round(100*((Vertical?p.Y:p.X)-pad)/Math.Max(1,(Vertical?Height:Width)-pad*2));Value=Vertical?100-v:v;}
    protected override void OnMouseEnter(EventArgs e){_hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){_hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
    protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Capture=true;SetAt(e.Location);}base.OnMouseDown(e);}
    protected override void OnMouseMove(MouseEventArgs e){if(Capture)SetAt(e.Location);base.OnMouseMove(e);}
    protected override void OnMouseUp(MouseEventArgs e){Capture=false;base.OnMouseUp(e);}
    protected override void OnMouseWheel(MouseEventArgs e){Value+=Math.Sign(e.Delta);base.OnMouseWheel(e);}
    protected override void OnDoubleClick(EventArgs e){Value=ResetValue;base.OnDoubleClick(e);}
    protected override bool IsInputKey(Keys k)=>(k&Keys.KeyCode)is Keys.Left or Keys.Right or Keys.Up or Keys.Down||base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.KeyCode is Keys.Right or Keys.Up){Value++;e.Handled=true;}
        if(e.KeyCode is Keys.Left or Keys.Down){Value--;e.Handled=true;}
        if(e.KeyCode==Keys.Home){Value=ResetValue;e.Handled=true;}base.OnKeyDown(e);}
}
public sealed class Crossfader:Fader
{
    public Crossfader(){Height=72;Blend=true;ResetValue=50;AccessibleName="Crossfader, A to B";}
}
