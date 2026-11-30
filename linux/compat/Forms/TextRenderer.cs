using SkiaSharp;
using System.Drawing;
using System.Drawing.Skia;

namespace System.Windows.Forms
{
    [Flags]
    public enum TextFormatFlags
    {
        Bottom = 8, Default = 0, EndEllipsis = 0x8000, ExpandTabs = 0x40, ExternalLeading = 0x200, HidePrefix = 0x100000,
        HorizontalCenter = 1, Internal = 0x1000, Left = 0, ModifyString = 0x10000, NoClipping = 0x100, NoFullWidthCharacterBreak = 0x80000,
        NoPadding = 0x10000000, NoPrefix = 0x800, PathEllipsis = 0x4000, PrefixOnly = 0x200000, PreserveGraphicsClipping = 0x1000000,
        PreserveGraphicsTranslateTransform = 0x2000000, Right = 2, RightToLeft = 0x20000, SingleLine = 0x20, TextBoxControl = 0x2000,
        Top = 0, VerticalCenter = 4, WordBreak = 0x10, WordEllipsis = 0x40000, GlyphOverhangPadding = 0, LeftAndRightPadding = 0x20000000,
    }

    /// <summary>GDI TextRenderer semantics on Skia: integer sizes, optional overhang padding, ellipsis and clip to the bounds.</summary>
    public static class TextRenderer
    {
        private static (int l, int r) Padding(Font f, TextFormatFlags fl)
        {
            if ((fl & TextFormatFlags.NoPadding) != 0) return (0, 0);
            float pad = f.SizeInPixels / 6f;
            return ((int)Math.Ceiling(pad), (int)Math.Ceiling(pad * 1.5f));
        }
        private static System.Drawing.Skia.TextEngine.Opts OptsOf(TextFormatFlags fl)
        {
            var trim = (fl & TextFormatFlags.EndEllipsis) != 0 ? StringTrimming.EllipsisCharacter
                : (fl & TextFormatFlags.WordEllipsis) != 0 ? StringTrimming.EllipsisWord
                : (fl & TextFormatFlags.PathEllipsis) != 0 ? StringTrimming.EllipsisCharacter : StringTrimming.None;
            return new TextEngine.Opts { Wrap = (fl & TextFormatFlags.WordBreak) != 0 && (fl & TextFormatFlags.SingleLine) == 0, SingleLine = (fl & TextFormatFlags.SingleLine) != 0, Trim = trim, StripPrefix = (fl & (TextFormatFlags.NoPrefix)) == 0 };
        }

        public static Size MeasureText(string? text, Font font) => MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.Default);
        public static Size MeasureText(string? text, Font font, Size proposed) => MeasureText(text, font, proposed, TextFormatFlags.Default);
        public static Size MeasureText(string? text, Font font, Size proposed, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text)) return Size.Empty;
            var (pl, pr) = Padding(font, flags);
            float avail = proposed.Width == int.MaxValue || proposed.Width <= 0 ? float.PositiveInfinity : Math.Max(1, proposed.Width - pl - pr);
            var o = OptsOf(flags); if (float.IsInfinity(avail)) o.Wrap = false;
            var lines = TextEngine.Layout(text, font, avail, o);
            float w = lines.Count == 0 ? 0 : lines.Max(l => l.Width);
            int h = (int)Math.Ceiling(lines.Count * TextEngine.LineHeight(font));
            return new Size((int)Math.Ceiling(w) + pl + pr, h);
        }
        public static Size MeasureText(IDeviceContext dc, string? text, Font font) => MeasureText(text, font);
        public static Size MeasureText(IDeviceContext dc, string? text, Font font, Size proposed) => MeasureText(text, font, proposed);
        public static Size MeasureText(IDeviceContext dc, string? text, Font font, Size proposed, TextFormatFlags flags) => MeasureText(text, font, proposed, flags);

        public static void DrawText(IDeviceContext dc, string? text, Font font, Point pt, Color fore) => DrawText(dc, text, font, pt, fore, TextFormatFlags.Default);
        public static void DrawText(IDeviceContext dc, string? text, Font font, Point pt, Color fore, TextFormatFlags flags)
            => DrawText(dc, text, font, new Rectangle(pt, new Size(int.MaxValue / 4, int.MaxValue / 4)), fore, Color.Empty, flags);
        public static void DrawText(IDeviceContext dc, string? text, Font font, Point pt, Color fore, Color back) => DrawText(dc, text, font, pt, fore, back, TextFormatFlags.Default);
        public static void DrawText(IDeviceContext dc, string? text, Font font, Point pt, Color fore, Color back, TextFormatFlags flags)
            => DrawText(dc, text, font, new Rectangle(pt, new Size(int.MaxValue / 4, int.MaxValue / 4)), fore, back, flags);
        public static void DrawText(IDeviceContext dc, string? text, Font font, Rectangle bounds, Color fore) => DrawText(dc, text, font, bounds, fore, Color.Empty, TextFormatFlags.Default);
        public static void DrawText(IDeviceContext dc, string? text, Font font, Rectangle bounds, Color fore, Color back) => DrawText(dc, text, font, bounds, fore, back, TextFormatFlags.Default);
        public static void DrawText(IDeviceContext dc, string? text, Font font, Rectangle bounds, Color fore, TextFormatFlags flags) => DrawText(dc, text, font, bounds, fore, Color.Empty, flags);
        public static void DrawText(IDeviceContext dc, string? text, Font font, Rectangle bounds, Color fore, Color back, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text) || dc is not Graphics g) return;
            if (back != Color.Empty && back.A > 0) { using var b = new SolidBrush(back); g.FillRectangle(b, bounds); }
            if (fore.A == 0) return;
            var (pl, pr) = Padding(font, flags);
            bool unbounded = bounds.Width >= int.MaxValue / 8;
            float avail = unbounded ? float.PositiveInfinity : Math.Max(1, bounds.Width - pl - pr);
            var o = OptsOf(flags);
            var lines = TextEngine.Layout(text, font, avail, o);
            float lh = TextEngine.LineHeight(font), h = lines.Count * lh;
            float h0 = (flags & TextFormatFlags.HorizontalCenter) != 0 ? .5f : (flags & TextFormatFlags.Right) != 0 ? 1f : 0f;
            float y = bounds.Y;
            if ((flags & TextFormatFlags.VerticalCenter) != 0) y = bounds.Y + (bounds.Height - h) / 2f;
            else if ((flags & TextFormatFlags.Bottom) != 0) y = bounds.Bottom - h;
            // GDI centres the text box on whole pixels
            y = (float)Math.Floor(y + .5f);
            var st = g.Save();
            if ((flags & TextFormatFlags.NoClipping) == 0 && !unbounded) g.IntersectClip(bounds);
            using var paint = new SKPaint { Color = SkiaUtil.C(fore), IsAntialias = true };
            TextEngine.Paint(g.Canvas, lines, font, paint, bounds.X + pl, y, unbounded ? float.PositiveInfinity : bounds.Width - pl - pr, h0, font.Underline, font.Strikeout);
            g.Restore(st);
        }
    }
}
