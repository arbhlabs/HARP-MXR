using System.Drawing;
using SkiaSharp;

namespace System.Windows.Forms
{
    public partial class Control
    {
        internal virtual void PaintNonClient(SKCanvas c) { }

        /// <summary>Paint this control (its non-client area, background, OnPaint) and then its children, back to front.
        /// The canvas origin is this control's top-left corner.</summary>
        internal void PaintTree(SKCanvas c, SKRectI? dirty, bool asRoot)
        {
            if (!asRoot && !_visible) return;
            int save = c.Save();
            try
            {
                c.ClipRect(new SKRect(0, 0, _bounds.Width, _bounds.Height));
                if (c.IsClipEmpty) return;
                PaintNonClient(c);
                var off = ClientOffset; var cs = ClientSize;
                c.Translate(off.X, off.Y);
                c.ClipRect(new SKRect(0, 0, cs.Width, cs.Height));
                if (c.IsClipEmpty) return;
                var lb = c.LocalClipBounds;
                var clip = Rectangle.Intersect(new Rectangle((int)Math.Floor(lb.Left), (int)Math.Floor(lb.Top), (int)Math.Ceiling(lb.Width) + 1, (int)Math.Ceiling(lb.Height) + 1), ClientRectangle);
                using (var g = Graphics.FromCanvas(c))
                {
                    var pe = new PaintEventArgs(g, clip);
                    try { OnPaintBackground(pe); OnPaint(pe); }
                    catch (Exception ex) { Application.OnThreadException(ex); }
                }
                var list = _controls.Raw;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var ch = list[i];
                    if (!ch._visible || ch._bounds.Width <= 0 || ch._bounds.Height <= 0) continue;
                    if (c.QuickReject(new SKRect(ch._bounds.Left, ch._bounds.Top, ch._bounds.Right, ch._bounds.Bottom))) continue;
                    int s2 = c.Save();
                    c.Translate(ch._bounds.X, ch._bounds.Y);
                    ch.PaintTree(c, dirty, false);
                    c.RestoreToCount(s2);
                }
                using (var g2 = Graphics.FromCanvas(c)) { try { PaintOverlay(g2); } catch (Exception ex) { Application.OnThreadException(ex); } }
            }
            finally { c.RestoreToCount(save); }
        }
        /// <summary>Hook for controls that paint chrome over their own client (scrollbars).</summary>
        internal virtual void PaintOverlay(Graphics g) { }
    }
}
