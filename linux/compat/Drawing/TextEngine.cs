using SkiaSharp;
using System.Text;

namespace System.Drawing.Skia
{
    /// <summary>Text shaping (runs with glyph fallback), wrapping, trimming and painting shared by Graphics.DrawString and TextRenderer.</summary>
    internal static class TextEngine
    {
        internal sealed class Run { public SKFont Font = null!; public string Text = ""; public float Width; public bool Gap; }
        internal sealed class Line
        {
            public List<Run> Runs = new(); public float Width;
            public string Text => string.Concat(Runs.Select(r => r.Text));
        }
        internal struct Opts
        {
            public bool Wrap, SingleLine, StripPrefix; public StringTrimming Trim;
        }

        public static List<Run> Shape(string s, Font f)
        {
            var runs = new List<Run>();
            if (s.Length == 0) return runs;
            var primary = f.Sk; var tf = primary.Typeface!;
            SKFont? cur = null; var sb = new StringBuilder();
            void Flush()
            {
                if (cur == null || sb.Length == 0) return;
                var t = sb.ToString(); sb.Clear();
                runs.Add(new Run { Font = cur, Text = t, Width = cur.MeasureText(t) });
            }
            foreach (var rune in s.EnumerateRunes())
            {
                int cp = rune.Value; SKFont use = primary;
                if (cp > 0x7F && SpaceEm(cp) is { } em && tf.GetGlyph(cp) == 0)
                {
                    // thin / hair / narrow no-break spaces: Geist has no glyph, so give them an advance of a fraction of an em and draw nothing
                    Flush(); cur = null;
                    runs.Add(new Run { Font = primary, Text = rune.ToString(), Width = em * f.SizeInPixels, Gap = true });
                    continue;
                }
                if (cp > 0x7F && !char.IsWhiteSpace((char)Math.Min(cp, 0xFFFF)))
                {
                    bool symbol = cp is >= 0x2190 and <= 0x21FF or >= 0x25A0 and <= 0x25FF;
                    if (tf.GetGlyph(cp) == 0)
                    {
                        var fb = FontStore.Fallback(cp, f.Bold, f.Italic);
                        if (fb != null) use = SkiaUtil.ForTypeface(fb, f.SizeInPixels);
                    }
                    else if (symbol && f.Bold)
                    {
                        // arrows and triangles are thin on Windows even inside bold labels: take them from the regular weight of the same family
                        var reg = FontStore.Resolve(f.Name, false, f.Italic);
                        if (reg.GetGlyph(cp) != 0) use = SkiaUtil.ForTypeface(reg, f.SizeInPixels);
                    }
                }
                if (!ReferenceEquals(use, cur)) { Flush(); cur = use; }
                sb.Append(rune.ToString());
            }
            Flush();
            return runs;
        }

        /// <summary>Advance in em for a Unicode space the bundled fonts lack (null = not such a character). Zero for zero-width characters.</summary>
        internal static float? SpaceEm(int cp) => cp switch
        {
            0x2000 or 0x2002 => .5f, 0x2001 or 0x2003 => 1f, 0x2004 => 1f / 3, 0x2005 => .25f, 0x2006 => 1f / 6, 0x2007 => .55f, 0x2008 => .25f,
            0x2009 => .2f, 0x200A => .1f, 0x202F => .2f, 0x205F => 4f / 18, 0x3000 => 1f,
            0x200B or 0x200C or 0x200D or 0x2060 or 0xFEFF => 0f,
            _ => null,
        };

        public static float Measure(string s, Font f) { float w = 0; foreach (var r in Shape(s, f)) w += r.Width; return w; }

        private static Line MakeLine(string s, Font f)
        {
            var l = new Line(); l.Runs = Shape(s, f); foreach (var r in l.Runs) l.Width += r.Width; return l;
        }

        public static string StripAmp(string s)
        {
            if (s.IndexOf('&') < 0) return s;
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '&') { if (i + 1 < s.Length && s[i + 1] == '&') { sb.Append('&'); i++; } continue; }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        public static List<Line> Layout(string text, Font f, float maxW, Opts o)
        {
            var lines = new List<Line>();
            if (o.StripPrefix) text = StripAmp(text);
            text = text.Replace("\t", "    ").Replace("\r\n", "\n").Replace('\r', '\n');
            if (o.SingleLine) text = text.Replace('\n', ' ');
            bool finite = !float.IsInfinity(maxW) && maxW > 0;
            foreach (var para in text.Split('\n'))
            {
                if (!(o.Wrap && finite)) { lines.Add(Fit(MakeLine(para, f), f, maxW, o.Trim, finite)); continue; }
                // greedy word wrap, hard-breaking words wider than the box
                var cur = new StringBuilder(); string pending = "";
                int i = 0;
                if (para.Length == 0) { lines.Add(new Line()); continue; }
                while (i < para.Length)
                {
                    int j = i; while (j < para.Length && para[j] != ' ') j++;
                    while (j < para.Length && para[j] == ' ') j++;
                    string word = para.Substring(i, j - i); i = j;
                    string trial = pending + word;
                    if (Measure(trial.TrimEnd(), f) <= maxW || pending.Length == 0 && cur.Length == 0 && Measure(word.TrimEnd(), f) <= maxW)
                    { pending = trial; continue; }
                    if (pending.Length > 0) { lines.Add(MakeLine(pending.TrimEnd(), f)); pending = ""; }
                    if (Measure(word.TrimEnd(), f) <= maxW) { pending = word; continue; }
                    // hard break
                    string rest = word;
                    while (rest.Length > 0)
                    {
                        int n = 1; while (n < rest.Length && Measure(rest.Substring(0, n + 1), f) <= maxW) n++;
                        if (n >= rest.Length) { pending = rest; rest = ""; }
                        else { lines.Add(MakeLine(rest.Substring(0, n), f)); rest = rest.Substring(n); }
                    }
                }
                if (pending.Length > 0 || lines.Count == 0) lines.Add(MakeLine(pending.TrimEnd(), f));
            }
            return lines;
        }

        private static Line Fit(Line l, Font f, float maxW, StringTrimming trim, bool finite)
        {
            if (!finite || l.Width <= maxW + 0.01f) return l;
            string t = l.Text;
            if (trim is StringTrimming.EllipsisCharacter or StringTrimming.EllipsisWord or StringTrimming.EllipsisPath)
            {
                const string dots = "...";
                int n = t.Length;
                while (n > 0 && Measure(t.Substring(0, n).TrimEnd() + dots, f) > maxW) n--;
                if (trim == StringTrimming.EllipsisWord && n > 0)
                {
                    int sp = t.LastIndexOf(' ', Math.Max(0, n - 1)); if (sp > 0) n = sp;
                }
                return MakeLine((n <= 0 ? "" : t.Substring(0, n).TrimEnd()) + dots, f);
            }
            if (trim is StringTrimming.Character or StringTrimming.Word)
            {
                int n = t.Length; while (n > 0 && Measure(t.Substring(0, n), f) > maxW) n--;
                return MakeLine(t.Substring(0, n), f);
            }
            return l; // None: caller clips to the box
        }

        /// <summary>Paint laid-out lines. (x,y) is the top-left of the first line box; hAlign/anchorX per line within [x, x+w].</summary>
        public static void Paint(SKCanvas c, List<Line> lines, Font f, SKPaint paint, float x, float y, float w, float hAlign, bool underline = false, bool strike = false)
        {
            var (asc, desc, full) = f.PxMetrics;
            float lineH = asc + desc + (full - asc - desc);
            float top = y;
            using var p = paint.Clone();
            p.IsAntialias = true;
            foreach (var line in lines)
            {
                float lx = float.IsInfinity(w) ? x : x + (w - line.Width) * hAlign;
                float baseline = (float)Math.Round(top + asc);
                float cx = lx;
                foreach (var r in line.Runs)
                {
                    if (!r.Gap) c.DrawText(r.Text, cx, baseline, SKTextAlign.Left, r.Font, p);
                    cx += r.Width;
                }
                if (underline && line.Width > 0) { using var u = p.Clone(); u.StrokeWidth = Math.Max(1, f.SizeInPixels / 14f); u.Style = SKPaintStyle.Stroke; c.DrawLine(lx, baseline + 1.5f, lx + line.Width, baseline + 1.5f, u); }
                if (strike && line.Width > 0) { using var u = p.Clone(); u.StrokeWidth = Math.Max(1, f.SizeInPixels / 14f); u.Style = SKPaintStyle.Stroke; c.DrawLine(lx, baseline - asc * .3f, lx + line.Width, baseline - asc * .3f, u); }
                top += lineH;
            }
        }

        public static float LineHeight(Font f) { var m = f.PxMetrics; return m.line; }
    }
}
