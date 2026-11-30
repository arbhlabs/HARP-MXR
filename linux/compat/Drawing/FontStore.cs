using SkiaSharp;
using System.Collections.Concurrent;

namespace System.Drawing.Skia
{
    /// <summary>Typeface registry: the bundled Geist/Geist Mono files first, then system fonts through fontconfig (SkiaSharp).</summary>
    internal static class FontStore
    {
        private static readonly object Gate = new();
        private static readonly Dictionary<string, Dictionary<int, SKTypeface>> Bundled = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<(string, int), SKTypeface> Resolved = new();
        private static readonly ConcurrentDictionary<(int, int), SKTypeface?> Fallbacks = new();
        private static string[]? _families;
        private static bool _scanned;

        private static int Key(bool bold, bool italic) => (bold ? 1 : 0) | (italic ? 2 : 0);

        public static string? Register(string path)
        {
            var tf = SKTypeface.FromFile(path);
            if (tf == null) return null;
            string fam = tf.FamilyName;
            bool bold = tf.FontWeight >= 600, italic = tf.FontSlant != SKFontStyleSlant.Upright;
            lock (Gate)
            {
                if (!Bundled.TryGetValue(fam, out var d)) Bundled[fam] = d = new();
                d[Key(bold, italic)] = tf; _families = null;
            }
            return fam;
        }

        private static void Scan()
        {
            if (_scanned) return; _scanned = true;
            foreach (var dir in new[] { Path.Combine(AppContext.BaseDirectory, "Fonts"), Path.Combine(AppContext.BaseDirectory, "fonts") })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.EnumerateFiles(dir))
                    if (f.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
                        try { Register(f); } catch { }
            }
        }

        public static string[] FamilyNames()
        {
            lock (Gate)
            {
                Scan();
                if (_families != null) return _families;
                var set = new SortedSet<string>(Bundled.Keys, StringComparer.OrdinalIgnoreCase);
                try { foreach (var n in SKFontManager.Default.FontFamilies) set.Add(n); } catch { }
                return _families = set.ToArray();
            }
        }

        public static SKTypeface Resolve(string family, bool bold, bool italic)
        {
            return Resolved.GetOrAdd((family ?? "", Key(bold, italic)), k =>
            {
                lock (Gate)
                {
                    Scan();
                    if (Bundled.TryGetValue(k.Item1, out var d))
                    {
                        if (d.TryGetValue(k.Item2, out var exact)) return exact;
                        return d.TryGetValue(Key(bold, false), out var b) ? b : d.Values.First();
                    }
                }
                var tf = SKTypeface.FromFamilyName(Alias(k.Item1),
                    bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal,
                    italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
                return tf ?? SKTypeface.Default;
            });
        }

        /// <summary>Generic names GDI+ knows; on Linux fontconfig understands the CSS generic families.</summary>
        private static string Alias(string n)
        {
            bool win = OperatingSystem.IsWindows();
            switch (n.ToLowerInvariant())
            {
                case "sans serif": return win ? "Segoe UI" : "sans-serif";
                case "monospace": return win ? "Consolas" : "monospace";
                case "serif": return win ? "Times New Roman" : "serif";
                case "microsoft sans serif": case "ms sans serif": case "ms shell dlg": case "segoe ui": case "tahoma": return win ? n : "sans-serif";
                case "consolas": case "courier new": case "lucida console": return win ? n : "monospace";
                default: return n;
            }
        }

        /// <summary>Horizontal glyph scale. The Windows UI asks for "Geist Mono" and, where that is not installed, gets Consolas (advance 0.550 em); Geist
        /// Mono advances 0.600 em, which pushed the time readouts into the card border. Condensing it to Consolas' advance keeps the layout the Windows one.
        /// Line height is unchanged (only x is scaled).</summary>
        public const float MonoScaleX = 0.5498f / 0.6f;
        public static float HorizontalScale(SKTypeface tf) =>
            string.Equals(tf.FamilyName, "Geist Mono", StringComparison.OrdinalIgnoreCase) ? MonoScaleX : 1f;

        /// <summary>Glyph fallback for symbols the primary face lacks (gear, arrows, bullets). Always the regular weight: a bold system face
        /// (DejaVu Bold) makes ◂ ▸ ▾ ✓ look heavy next to the thin Windows symbols, and bold text never asked for bold symbols.</summary>
        public static SKTypeface? Fallback(int codepoint, bool bold, bool italic)
        {
            return Fallbacks.GetOrAdd((codepoint, Key(false, italic)), k =>
            {
                try
                {
                    return SKFontManager.Default.MatchCharacter(null, SKFontStyleWeight.Normal,
                        SKFontStyleWidth.Normal, italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright, null, codepoint);
                }
                catch { return null; }
            });
        }
    }
}
