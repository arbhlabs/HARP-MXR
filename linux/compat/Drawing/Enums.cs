// System.Drawing enums used by the HARP//MXR sources (GDI+ names and values).
namespace System.Drawing.Drawing2D
{
    public enum SmoothingMode { Invalid = -1, Default = 0, HighSpeed = 1, HighQuality = 2, None = 3, AntiAlias = 4 }
    public enum InterpolationMode { Invalid = -1, Default = 0, Low = 1, High = 2, Bilinear = 3, Bicubic = 4, NearestNeighbor = 5, HighQualityBilinear = 6, HighQualityBicubic = 7 }
    public enum PixelOffsetMode { Invalid = -1, Default = 0, HighSpeed = 1, HighQuality = 2, None = 3, Half = 4 }
    public enum CompositingMode { SourceOver = 0, SourceCopy = 1 }
    public enum CompositingQuality { Invalid = -1, Default = 0, HighSpeed = 1, HighQuality = 2, GammaCorrected = 3, AssumeLinear = 4 }
    public enum LineCap { Flat = 0, Square = 1, Round = 2, Triangle = 3, NoAnchor = 0x10, SquareAnchor = 0x11, RoundAnchor = 0x12, DiamondAnchor = 0x13, ArrowAnchor = 0x14, Custom = 0xff }
    public enum DashCap { Flat = 0, Round = 2, Triangle = 3 }
    public enum LineJoin { Miter = 0, Bevel = 1, Round = 2, MiterClipped = 3 }
    public enum DashStyle { Solid = 0, Dash = 1, Dot = 2, DashDot = 3, DashDotDot = 4, Custom = 5 }
    public enum PenAlignment { Center = 0, Inset = 1, Outset = 2, Left = 3, Right = 4 }
    public enum PenType { SolidColor = 0, HatchFill = 1, TextureFill = 2, PathGradient = 3, LinearGradient = 4 }
    public enum FillMode { Alternate = 0, Winding = 1 }
    public enum LinearGradientMode { Horizontal = 0, Vertical = 1, ForwardDiagonal = 2, BackwardDiagonal = 3 }
    public enum WrapMode { Tile = 0, TileFlipX = 1, TileFlipY = 2, TileFlipXY = 3, Clamp = 4 }
    public enum CombineMode { Replace = 0, Intersect = 1, Union = 2, Xor = 3, Exclude = 4, Complement = 5 }
    public enum MatrixOrder { Prepend = 0, Append = 1 }
    public enum CoordinateSpace { World = 0, Page = 1, Device = 2 }
    public enum FlushIntention { Flush = 0, Sync = 1 }
    public enum HatchStyle { Horizontal = 0, Vertical = 1, ForwardDiagonal = 2, BackwardDiagonal = 3, Cross = 4, DiagonalCross = 5, Percent50 = 10 }
    public enum WarpMode { Perspective = 0, Bilinear = 1 }
    public enum PathPointType : byte { Start = 0, Line = 1, Bezier = 3, PathTypeMask = 7, DashMode = 0x10, PathMarker = 0x20, CloseSubpath = 0x80 }
    public sealed class GraphicsState { internal int Depth; internal GraphicsState(int d) { Depth = d; } }
    public sealed class GraphicsContainer { internal int Depth; internal GraphicsContainer(int d) { Depth = d; } }
}
namespace System.Drawing.Text
{
    public enum TextRenderingHint { SystemDefault = 0, SingleBitPerPixelGridFit = 1, SingleBitPerPixel = 2, AntiAliasGridFit = 3, AntiAlias = 4, ClearTypeGridFit = 5 }
    public enum HotkeyPrefix { None = 0, Show = 1, Hide = 2 }
    public enum GenericFontFamilies { Serif = 0, SansSerif = 1, Monospace = 2 }
    public class InstalledFontCollection : FontCollection { public InstalledFontCollection() { } public override FontFamily[] Families => FontFamily.Families; }
    public abstract class FontCollection : IDisposable { public abstract FontFamily[] Families { get; } public void Dispose() { } }
    public sealed class PrivateFontCollection : FontCollection
    {
        private readonly List<FontFamily> _f = new();
        public override FontFamily[] Families => _f.ToArray();
        public void AddFontFile(string path) { try { var n = Skia.FontStore.Register(path); if (n != null) _f.Add(new FontFamily(n)); } catch { } }
    }
}
namespace System.Drawing.Imaging
{
    public enum PixelFormat
    {
        DontCare = 0, Undefined = 0, Indexed = 0x10000, Gdi = 0x20000, Alpha = 0x40000, PAlpha = 0x80000, Canonical = 0x200000,
        Format1bppIndexed = 0x30101, Format4bppIndexed = 0x30402, Format8bppIndexed = 0x30803, Format16bppGrayScale = 0x101004,
        Format16bppRgb555 = 0x21005, Format16bppRgb565 = 0x21006, Format16bppArgb1555 = 0x61007, Format24bppRgb = 0x21808,
        Format32bppRgb = 0x22009, Format32bppArgb = 0x26200A, Format32bppPArgb = 0xE200B, Format48bppRgb = 0x10300C,
        Format64bppArgb = 0x34400D, Format64bppPArgb = 0x1C400E,
    }
    public enum ImageLockMode { ReadOnly = 1, WriteOnly = 2, ReadWrite = 3, UserInputBuffer = 4 }
    public sealed class ImageFormat
    {
        private readonly string _n; internal ImageFormat(string n) { _n = n; }
        public static ImageFormat Png { get; } = new("Png");
        public static ImageFormat Jpeg { get; } = new("Jpeg");
        public static ImageFormat Bmp { get; } = new("Bmp");
        public static ImageFormat Gif { get; } = new("Gif");
        public static ImageFormat MemoryBmp { get; } = new("MemoryBmp");
        public static ImageFormat Tiff { get; } = new("Tiff");
        public static ImageFormat Icon { get; } = new("Icon");
        public static ImageFormat Webp { get; } = new("Webp");
        public override string ToString() => _n;
        public override bool Equals(object? o) => o is ImageFormat f && f._n == _n;
        public override int GetHashCode() => _n.GetHashCode();
    }
    public sealed class BitmapData
    {
        public int Width { get; set; } public int Height { get; set; } public int Stride { get; set; }
        public PixelFormat PixelFormat { get; set; } public IntPtr Scan0 { get; set; } public int Reserved { get; set; }
    }
    public class ImageAttributes : IDisposable { public void SetColorMatrix(ColorMatrix m) { } public void SetWrapMode(Drawing2D.WrapMode m) { } public void Dispose() { } }
    public sealed class ColorMatrix { public ColorMatrix() { } public ColorMatrix(float[][] m) { } public float this[int r, int c] { get => 0; set { } } }
}
namespace System.Drawing
{
    public enum ContentAlignment { TopLeft = 1, TopCenter = 2, TopRight = 4, MiddleLeft = 16, MiddleCenter = 32, MiddleRight = 64, BottomLeft = 256, BottomCenter = 512, BottomRight = 1024 }
    [Flags] public enum FontStyle { Regular = 0, Bold = 1, Italic = 2, Underline = 4, Strikeout = 8 }
    public enum GraphicsUnit { World = 0, Display = 1, Pixel = 2, Point = 3, Inch = 4, Document = 5, Millimeter = 6 }
    public enum StringAlignment { Near = 0, Center = 1, Far = 2 }
    public enum StringTrimming { None = 0, Character = 1, Word = 2, EllipsisCharacter = 3, EllipsisWord = 4, EllipsisPath = 5 }
    public enum StringDigitSubstitute { User = 0, None = 1, National = 2, Traditional = 3 }
    [Flags] public enum StringFormatFlags { DirectionRightToLeft = 1, DirectionVertical = 2, FitBlackBox = 4, DisplayFormatControl = 0x20, NoFontFallback = 0x400, MeasureTrailingSpaces = 0x800, NoWrap = 0x1000, LineLimit = 0x2000, NoClip = 0x4000 }
    public enum RotateFlipType { RotateNoneFlipNone = 0, Rotate90FlipNone = 1, Rotate180FlipNone = 2, Rotate270FlipNone = 3, RotateNoneFlipX = 4, RotateNoneFlipY = 6 }
    public enum CopyPixelOperation { SourceCopy = 0xCC0020 }
}
