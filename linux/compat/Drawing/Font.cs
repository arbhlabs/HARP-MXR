using SkiaSharp;
using System.Drawing.Skia;
using System.Drawing.Text;

namespace System.Drawing
{
    public sealed class FontFamily : IDisposable
    {
        public string Name { get; }
        public FontFamily(string name) { Name = name; }
        public FontFamily(GenericFontFamilies g) { Name = g switch { GenericFontFamilies.Serif => "Serif", GenericFontFamilies.Monospace => "Monospace", _ => "Sans Serif" }; }
        public static FontFamily[] Families => FontStore.FamilyNames().Select(n => new FontFamily(n)).ToArray();
        public static FontFamily GenericSansSerif => new("Sans Serif");
        public static FontFamily GenericSerif => new("Serif");
        public static FontFamily GenericMonospace => new("Monospace");
        public int GetEmHeight(FontStyle s) => 2048;
        public int GetCellAscent(FontStyle s) => (int)(SkiaUtil.RelMetrics(Name, s).ascent * 2048);
        public int GetCellDescent(FontStyle s) => (int)(SkiaUtil.RelMetrics(Name, s).descent * 2048);
        public int GetLineSpacing(FontStyle s) => (int)(SkiaUtil.RelMetrics(Name, s).line * 2048);
        public bool IsStyleAvailable(FontStyle s) => true;
        public string GetName(int language) => Name;
        public void Dispose() { }
        public override string ToString() => $"[FontFamily: Name={Name}]";
        public override bool Equals(object? obj) => obj is FontFamily f && string.Equals(f.Name, Name, StringComparison.OrdinalIgnoreCase);
        public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Name);
    }

    public sealed class Font : IDisposable, ICloneable
    {
        private SKFont? _sk;
        public string Name => FontFamily.Name;
        public FontFamily FontFamily { get; }
        public float Size { get; }
        public FontStyle Style { get; }
        public GraphicsUnit Unit { get; }
        public bool Bold => (Style & FontStyle.Bold) != 0;
        public bool Italic => (Style & FontStyle.Italic) != 0;
        public bool Underline => (Style & FontStyle.Underline) != 0;
        public bool Strikeout => (Style & FontStyle.Strikeout) != 0;
        public byte GdiCharSet => 1;
        public bool GdiVerticalFont => false;
        public bool IsSystemFont => false;
        public string OriginalFontName => Name;
        public string SystemFontName => "";

        public Font(string family, float size) : this(family, size, FontStyle.Regular, GraphicsUnit.Point) { }
        public Font(string family, float size, FontStyle style) : this(family, size, style, GraphicsUnit.Point) { }
        public Font(string family, float size, GraphicsUnit unit) : this(family, size, FontStyle.Regular, unit) { }
        public Font(string family, float size, FontStyle style, GraphicsUnit unit) : this(new FontFamily(family), size, style, unit) { }
        public Font(string family, float size, FontStyle style, GraphicsUnit unit, byte charSet) : this(new FontFamily(family), size, style, unit) { }
        public Font(FontFamily family, float size) : this(family, size, FontStyle.Regular, GraphicsUnit.Point) { }
        public Font(FontFamily family, float size, FontStyle style) : this(family, size, style, GraphicsUnit.Point) { }
        public Font(FontFamily family, float size, GraphicsUnit unit) : this(family, size, FontStyle.Regular, unit) { }
        public Font(Font prototype, FontStyle style) : this(prototype.FontFamily, prototype.Size, style, prototype.Unit) { }
        public Font(FontFamily family, float size, FontStyle style, GraphicsUnit unit)
        {
            if (size <= 0 || float.IsNaN(size) || float.IsInfinity(size)) throw new ArgumentException("Parameter is not valid.", nameof(size));
            FontFamily = family; Size = size; Style = style; Unit = unit;
        }

        /// <summary>em size in device pixels at 96 dpi.</summary>
        public float SizeInPixels => Unit switch
        {
            GraphicsUnit.Point => Size * 96f / 72f, GraphicsUnit.Inch => Size * 96f, GraphicsUnit.Millimeter => Size * 96f / 25.4f,
            GraphicsUnit.Document => Size * 96f / 300f, GraphicsUnit.Display => Size * 96f / 75f, _ => Size,
        };
        public float SizeInPoints => SizeInPixels * 72f / 96f;
        internal SKFont Sk => _sk ??= SkiaUtil.MakeFont(Name, SizeInPixels, Bold, Italic);
        internal (float ascent, float descent, float line) PxMetrics
        {
            get { var m = Sk.Metrics; float a = -m.Ascent, d = m.Descent, l = m.Leading; return (a, d, a + d + l); }
        }
        public int Height => (int)Math.Ceiling(PxMetrics.line);
        public float GetHeight() => PxMetrics.line;
        public float GetHeight(Graphics g) => PxMetrics.line;
        public float GetHeight(float dpi) => PxMetrics.line * dpi / 96f;
        public object Clone() => new Font(FontFamily, Size, Style, Unit);
        public void Dispose() { }
        public override string ToString() => $"[Font: Name={Name}, Size={Size}, Units={(int)Unit}, GdiCharSet=1, GdiVerticalFont=False]";
        public override bool Equals(object? obj) => obj is Font f && f.Name == Name && f.Size == Size && f.Style == Style && f.Unit == Unit;
        public override int GetHashCode() => HashCode.Combine(Name, Size, Style, Unit);
    }

    public sealed class StringFormat : IDisposable, ICloneable
    {
        public StringAlignment Alignment { get; set; }
        public StringAlignment LineAlignment { get; set; }
        public StringTrimming Trimming { get; set; }
        public StringFormatFlags FormatFlags { get; set; }
        public HotkeyPrefix HotkeyPrefix { get; set; }
        public StringDigitSubstitute DigitSubstitutionMethod => StringDigitSubstitute.User;
        internal bool Typographic;
        public StringFormat() { }
        public StringFormat(StringFormatFlags flags) { FormatFlags = flags; }
        public StringFormat(StringFormat other) { Alignment = other.Alignment; LineAlignment = other.LineAlignment; Trimming = other.Trimming; FormatFlags = other.FormatFlags; HotkeyPrefix = other.HotkeyPrefix; Typographic = other.Typographic; }
        public static StringFormat GenericDefault => new();
        public static StringFormat GenericTypographic => new() { Typographic = true, Trimming = StringTrimming.None, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.FitBlackBox | StringFormatFlags.NoClip };
        public void SetTabStops(float first, float[] tabs) { }
        public void SetMeasurableCharacterRanges(CharacterRange[] r) { }
        public object Clone() => new StringFormat(this);
        public void Dispose() { }
    }
    public struct CharacterRange { public int First, Length; public CharacterRange(int f, int l) { First = f; Length = l; } }
}
