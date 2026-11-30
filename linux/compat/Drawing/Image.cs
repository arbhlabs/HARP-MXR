using SkiaSharp;
using System.Drawing.Imaging;
using System.Drawing.Skia;
using System.Runtime.InteropServices;

namespace System.Drawing
{
    public interface IDeviceContext : IDisposable { IntPtr GetHdc(); void ReleaseHdc(); }

    public abstract class Image : IDisposable, ICloneable
    {
        internal SKBitmap Sk = null!;
        public int Width => Sk.Width;
        public int Height => Sk.Height;
        public Size Size => new(Sk.Width, Sk.Height);
        public SizeF PhysicalDimension => new(Sk.Width, Sk.Height);
        public float HorizontalResolution { get; private set; } = 96;
        public float VerticalResolution { get; private set; } = 96;
        public PixelFormat PixelFormat { get; internal set; } = PixelFormat.Format32bppPArgb;
        public ImageFormat RawFormat => ImageFormat.MemoryBmp;
        public int Flags => 0;
        public object? Tag { get; set; }
        public Guid[] FrameDimensionsList => Array.Empty<Guid>();

        public static Image FromFile(string path) => new Bitmap(path);
        public static Image FromFile(string path, bool useEmbeddedColorManagement) => new Bitmap(path);
        public static Image FromStream(Stream s) => new Bitmap(s);
        public static Image FromStream(Stream s, bool a) => new Bitmap(s);
        public static Image FromStream(Stream s, bool a, bool b) => new Bitmap(s);
        public static Bitmap FromHbitmap(IntPtr h) => throw new NotSupportedException();

        public void SetResolution(float x, float y) { HorizontalResolution = x; VerticalResolution = y; }
        public Image GetThumbnailImage(int w, int h, Func<bool>? cb, IntPtr data)
        {
            var b = new Bitmap(w, h); using var g = Graphics.FromImage(b); g.DrawImage(this, new Rectangle(0, 0, w, h)); return b;
        }
        public void RotateFlip(RotateFlipType t)
        {
            int w = Sk.Width, h = Sk.Height; bool swap = t is RotateFlipType.Rotate90FlipNone or RotateFlipType.Rotate270FlipNone;
            var dst = SkiaUtil.NewBitmap(swap ? h : w, swap ? w : h);
            using var c = new SKCanvas(dst);
            switch (t)
            {
                case RotateFlipType.Rotate90FlipNone: c.Translate(h, 0); c.RotateDegrees(90); break;
                case RotateFlipType.Rotate180FlipNone: c.Translate(w, h); c.RotateDegrees(180); break;
                case RotateFlipType.Rotate270FlipNone: c.Translate(0, w); c.RotateDegrees(270); break;
                case RotateFlipType.RotateNoneFlipX: c.Translate(w, 0); c.Scale(-1, 1); break;
                case RotateFlipType.RotateNoneFlipY: c.Translate(0, h); c.Scale(1, -1); break;
            }
            c.DrawBitmap(Sk, 0, 0); Sk.Dispose(); Sk = dst;
        }

        public void Save(string path) => Save(path, Path.GetExtension(path).ToLowerInvariant() switch { ".jpg" or ".jpeg" => ImageFormat.Jpeg, ".bmp" => ImageFormat.Bmp, _ => ImageFormat.Png });
        public void Save(string path, ImageFormat fmt) { using var fs = File.Create(path); Save(fs, fmt); }
        public void Save(Stream s, ImageFormat fmt)
        {
            var f = fmt.Equals(ImageFormat.Jpeg) ? SKEncodedImageFormat.Jpeg : fmt.Equals(ImageFormat.Webp) ? SKEncodedImageFormat.Webp : SKEncodedImageFormat.Png;
            // PNG of a premultiplied surface: SkiaSharp un-premultiplies while encoding.
            using var img = SKImage.FromBitmap(Sk);
            using var data = img.Encode(f, 100);
            if (data == null) throw new InvalidOperationException("encode failed");
            data.SaveTo(s);
        }
        public abstract object Clone();
        public void Dispose() { Dispose(true); GC.SuppressFinalize(this); }
        protected virtual void Dispose(bool disposing) { if (disposing) { Sk?.Dispose(); } }
    }

    public sealed class Bitmap : Image
    {
        private readonly object _lock = new();
        private int _lockCount; private SKBitmap? _lockTemp; private Rectangle _lockRect; private ImageLockMode _lockMode;

        public Bitmap(int w, int h) { Sk = SkiaUtil.NewBitmap(w, h); Sk.Erase(SKColors.Transparent); }
        public Bitmap(int w, int h, PixelFormat f) : this(w, h) { PixelFormat = f; if (f is PixelFormat.Format24bppRgb or PixelFormat.Format32bppRgb) Sk.Erase(SKColors.Black); }
        public Bitmap(int w, int h, Graphics g) : this(w, h) { }
        public Bitmap(Size s) : this(s.Width, s.Height) { }
        public Bitmap(Image src) : this(src.Width, src.Height) { using var c = new SKCanvas(Sk); c.DrawBitmap(src.Sk, 0, 0); }
        public Bitmap(Image src, int w, int h) : this(w, h) { using var g = Graphics.FromImage(this); g.DrawImage(src, new Rectangle(0, 0, w, h)); }
        public Bitmap(Image src, Size s) : this(src, s.Width, s.Height) { }
        public Bitmap(string path) { Load(File.ReadAllBytes(path)); }
        public Bitmap(Stream s) { using var ms = new MemoryStream(); s.CopyTo(ms); Load(ms.ToArray()); }
        private void Load(byte[] data)
        {
            using var dec = SKBitmap.Decode(data) ?? throw new ArgumentException("Parameter is not valid.");
            Sk = SkiaUtil.NewBitmap(dec.Width, dec.Height); using var c = new SKCanvas(Sk); c.Clear(SKColors.Transparent); c.DrawBitmap(dec, 0, 0);
        }

        public Color GetPixel(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) throw new ArgumentOutOfRangeException(x < 0 || x >= Width ? nameof(x) : nameof(y));
            var c = Sk.GetPixel(x, y); return Color.FromArgb(c.Alpha, c.Red, c.Green, c.Blue);
        }
        public void SetPixel(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) throw new ArgumentOutOfRangeException(x < 0 || x >= Width ? nameof(x) : nameof(y));
            Sk.SetPixel(x, y, new SKColor(c.R, c.G, c.B, c.A));
        }
        public void MakeTransparent() { }
        public void MakeTransparent(Color c) { for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) { var p = Sk.GetPixel(x, y); if (p.Red == c.R && p.Green == c.G && p.Blue == c.B) Sk.SetPixel(x, y, SKColors.Transparent); } }
        public Bitmap Clone(Rectangle r, PixelFormat f) { var b = new Bitmap(r.Width, r.Height, f); using var c = new SKCanvas(b.Sk); c.DrawBitmap(Sk, new SKRect(r.Left, r.Top, r.Right, r.Bottom), new SKRect(0, 0, r.Width, r.Height)); return b; }
        public override object Clone() => new Bitmap(this) { PixelFormat = PixelFormat };
        public IntPtr GetHbitmap() => IntPtr.Zero;
        public IntPtr GetHicon() => IntPtr.Zero;

        public BitmapData LockBits(Rectangle rect, ImageLockMode mode, PixelFormat format)
        {
            lock (_lock)
            {
                if (_lockCount > 0) throw new InvalidOperationException("Bitmap region is already locked.");
                if (rect.X < 0 || rect.Y < 0 || rect.Right > Width || rect.Bottom > Height) throw new ArgumentException("Rectangle outside bitmap.");
                _lockCount++; _lockRect = rect; _lockMode = mode;
                var data = new BitmapData { Width = rect.Width, Height = rect.Height, PixelFormat = format, Stride = Sk.RowBytes };
                if (rect.X == 0 && rect.Y == 0)
                {
                    data.Scan0 = Sk.GetPixels();     // top-left aligned: direct pixel access (BGRA premultiplied == Format32bppPArgb)
                }
                else
                {
                    _lockTemp = SkiaUtil.NewBitmap(rect.Width, rect.Height);
                    Sk.ExtractSubset(_lockTemp, new SKRectI(rect.Left, rect.Top, rect.Right, rect.Bottom));
                    data.Scan0 = _lockTemp.GetPixels(); data.Stride = _lockTemp.RowBytes;
                }
                return data;
            }
        }
        public void UnlockBits(BitmapData d)
        {
            lock (_lock)
            {
                if (_lockCount == 0) throw new InvalidOperationException("Bitmap is not locked.");
                _lockCount = 0;
                if (_lockTemp != null)
                {
                    if ((_lockMode & ImageLockMode.WriteOnly) != 0) { using var c = new SKCanvas(Sk); c.DrawBitmap(_lockTemp, _lockRect.X, _lockRect.Y); }
                    _lockTemp.Dispose(); _lockTemp = null;
                }
                Sk.NotifyPixelsChanged();
            }
        }
    }

    public sealed class Icon : IDisposable, ICloneable
    {
        private readonly Bitmap? _bmp;
        public Icon(string path) { try { _bmp = new Bitmap(path); } catch { } }
        public Icon(Stream s) { try { _bmp = new Bitmap(s); } catch { } }
        internal Icon(Bitmap b) { _bmp = b; }
        public int Width => _bmp?.Width ?? 32; public int Height => _bmp?.Height ?? 32; public Size Size => new(Width, Height);
        public IntPtr Handle => IntPtr.Zero;
        /// <summary>No shell associations on Linux: callers wrap this in try/catch and fall back to a generic glyph.</summary>
        public static Icon? ExtractAssociatedIcon(string path) => null;
        public static Icon FromHandle(IntPtr h) => new(new Bitmap(1, 1));
        public Bitmap ToBitmap() => _bmp != null ? new Bitmap(_bmp) : new Bitmap(16, 16);
        public object Clone() => this;
        public void Save(Stream s) { }
        public void Dispose() { _bmp?.Dispose(); }
    }
    public static class SystemIcons
    {
        public static Icon Application => new(new Bitmap(16, 16)); public static Icon Information => Application; public static Icon Warning => Application;
        public static Icon Error => Application; public static Icon Question => Application;
    }
    public static class ImageAnimator { public static bool CanAnimate(Image i) => false; }
}
