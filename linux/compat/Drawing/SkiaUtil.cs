using SkiaSharp;
using System.Collections.Concurrent;

namespace System.Drawing.Skia
{
    internal static class SkiaUtil
    {
        public static SKColor C(Color c) => new(c.R, c.G, c.B, c.A);
        public static SKRect R(RectangleF r) => new(r.Left, r.Top, r.Right, r.Bottom);
        public static SKRect R(Rectangle r) => new(r.Left, r.Top, r.Right, r.Bottom);
        public static SKPoint P(PointF p) => new(p.X, p.Y);
        public static SKPoint P(Point p) => new(p.X, p.Y);

        private static readonly ConcurrentDictionary<(IntPtr, int), SKFont> FontCache = new();

        public static SKFont MakeFont(string family, float px, bool bold, bool italic)
            => ForTypeface(FontStore.Resolve(family, bold, italic), px);

        public static SKFont ForTypeface(SKTypeface tf, float px)
        {
            // size is quantised to 1/64 px so equal fonts share one SKFont
            return FontCache.GetOrAdd((tf.Handle, (int)Math.Round(px * 64)), k => new SKFont(tf, px)
            {
                Subpixel = true, Edging = SKFontEdging.Antialias, Hinting = SKFontHinting.None, ForceAutoHinting = false,
                LinearMetrics = false, Embolden = false, ScaleX = FontStore.HorizontalScale(tf),
            });
        }

        public static (float ascent, float descent, float line) RelMetrics(string family, FontStyle s)
        {
            var f = MakeFont(family, 100, (s & FontStyle.Bold) != 0, (s & FontStyle.Italic) != 0);
            var m = f.Metrics;
            return (-m.Ascent / 100f, m.Descent / 100f, (-m.Ascent + m.Descent + m.Leading) / 100f);
        }

        public static SKBitmap NewBitmap(int w, int h)
        {
            var bmp = new SKBitmap(new SKImageInfo(Math.Max(1, w), Math.Max(1, h), SKColorType.Bgra8888, SKAlphaType.Premul));
            return bmp;
        }
    }
}
