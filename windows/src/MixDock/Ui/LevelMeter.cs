using System.ComponentModel;
namespace MixDock.Ui;

public sealed class LevelMeter:Control
{
    private readonly MeterEnvelope _meter = new();
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color Accent {get;set;}=Theme.Cyan;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public bool Available {get;set;}=true;
    public LevelMeter(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Theme.Surface;AccessibleName="Signal level";}
    public void SetPeak(float peak)
    {
        Available=true;
        _meter.Update(peak, Environment.TickCount64);
        Invalidate();
    }
    private static Color Zone(float f, Color accent) => f>.965f?Theme.Red:f>.86f?Theme.Warn:f>.62f?Theme.Amber:accent;
    protected override void OnPaint(PaintEventArgs e) => Theme.Guard(() => PaintCore(e), "LevelMeter.1", this);
    private void PaintCore(PaintEventArgs e)
    {
        var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
        float s=UiMetrics.Scale(this);
        if(Width<45*s)
        {
            // slim meter in the channel strip: recessed LED ladder, each block lit with a brighter core, peak-hold in white
            int compactcount=32;float compacttop=15*s,compactbottom=Height-8*s,compactstep=(compactbottom-compacttop)/compactcount;
            Theme.TextAt(g,"dB",new Rectangle(0,0,Width,(int)(14*s)),8,Theme.Muted,false,true);
            var trench=new RectangleF(Width/2f-5.6f*s,compacttop-2*s,11.2f*s,compactbottom-compacttop+4*s);
            if(Theme.Ok(trench)){using var tb=new SolidBrush(Theme.Groove);g.FillRectangle(tb,trench);using var tl=new Pen(Theme.Alpha(Theme.Text,22),Math.Max(1,s));g.DrawRectangle(tl,trench.X,trench.Y,trench.Width,trench.Height);}
            for(int i=0;i<compactcount;i++){
                float f=(i+1)/(float)compactcount; bool lit=Available&&f<=_meter.Level, held=Available&&!lit&&_meter.IsHeldSegment(i,compactcount);
                float y=compactbottom-(i+1)*compactstep, h=Math.Max(1,compactstep-s);
                using var b=new SolidBrush(lit?Zone(f,Accent):held?Theme.Text:Theme.Mix(Theme.KeyTop,Theme.Groove,.45f));
                g.FillRectangle(b,Width/2f-4*s,y,8*s,h);
                if(lit){using var core=new SolidBrush(Theme.Alpha(Theme.Hot,95));g.FillRectangle(core,Width/2f-4*s,y,8*s,Math.Max(1,h*.34f));}
                else if(held){using var halo=new SolidBrush(Theme.Alpha(Accent,90));g.FillRectangle(halo,Width/2f-4.8f*s,y,9.6f*s,h);using var pk=new SolidBrush(Theme.Text);g.FillRectangle(pk,Width/2f-4*s,y,8*s,h);}
            }
            return;
        }
        // full meter: glass ladder with a scale, peak hold caps and a level readout under it
        int top=(int)(24*s),bottom=Height-(int)(32*s),x=(int)(8*s),w=(int)(16*s);
        Theme.TextAt(g,"PEAK",new(0,0,Width,top),7.5f,Theme.Muted,true);
        var glass=new RectangleF(x-2.5f*s,top-2*s,w+5*s,bottom-top+4*s);
        if(Theme.Ok(glass)){using var gb=new SolidBrush(Theme.Groove);g.FillRectangle(gb,glass);using var ge=new Pen(Theme.Edge);g.DrawRectangle(ge,glass.X,glass.Y,glass.Width,glass.Height);}
        int count=36;float step=(bottom-top)/(float)count;
        for(int i=0;i<count;i++){
            float fraction=(i+1)/(float)count; bool lit=Available&&fraction<=_meter.Level, held=Available&&!lit&&_meter.IsHeldSegment(i,count);
            Color c=lit?Zone(fraction,Accent):held?Theme.Text:Theme.Mix(Theme.KeyTop,Theme.Groove,.5f);
            float y=bottom-(i+1)*step;
            using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,Math.Max(1,step-2*s));
            if(lit){using var core=new SolidBrush(Theme.Alpha(Theme.Hot,90));g.FillRectangle(core,x,y,w,Math.Max(1,(step-2*s)*.35f));}
        }
        using(var scale=new Pen(Theme.Edge,s))using(var label=new SolidBrush(Theme.Muted))
            foreach(int db in new[]{0,-6,-12,-18,-24,-36,-48,-60}){
                int y=top+(int)((bottom-top)*(-db/60f));
                g.DrawLine(scale,x+w+2*s,y,x+w+4.5f*s,y);
                if(db%12==0||db==-6)Theme.TextAt(g,db.ToString(),new(x+w+(int)(6*s),y-7*(int)s,Width-x-w-2,(int)(16*s)),7.5f,Theme.Muted,numeric:true);
            }
        Theme.TextAt(g,Available?(_meter.Level>.001?$"{(_meter.Level*60-60):0} dB":"−∞ dB"):"—",new(0,bottom+(int)(8*s),Width,(int)(20*s)),8,Available&&_meter.Level>.9?Theme.Warn:Theme.Muted,numeric:true);
    }
}
