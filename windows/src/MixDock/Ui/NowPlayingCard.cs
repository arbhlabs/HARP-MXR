using System.Drawing.Drawing2D;
using MixDock.Spotify;

namespace MixDock.Ui;

/// <summary>2026-12-26 Spotify now playing strip for the console: art, track, artist, an UP NEXT line, a progress line and the LIKE
/// button. Fed by SpotifyBridge (harp-connect.py /spotify/now + /spotify/queue on the Server); hidden when nothing is playing or
/// there is no HARP Connect. Design size 254 x 50 logical units; everything is laid out from its real pixel size so dj.Place can scale it.</summary>
public sealed class NowPlayingCard : Control
{
    private static readonly Color SpotifyGreen = Color.FromArgb(0x1E, 0xD7, 0x60);
    private SpotifyNow? _now;
    private SpotifyNext? _next;
    private Image? _art;
    private string _artFile = "";
    private bool _hoverLike, _downLike, _busy;
    private long _posAt, _posMs;
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 250 };

    /// <summary>The like zone was clicked (a press that ended inside it). MainForm asks the bridge to toggle.</summary>
    public event Action? LikeClicked;

    public NowPlayingCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Background; AccessibleName = "Spotify now playing and Like button"; Visible = false;
        _tick.Tick += (_, _) => { if (_now is { Playing: true, DurMs: > 0 }) Invalidate(); };
    }

    private bool Likeable => _now is { } n && n.Likeable && !_busy;

    /// <summary>Show the current track (or hide the card when there is none), its art file and the next track (null = nothing queued).
    /// Call on the UI thread.</summary>
    public void SetState(SpotifyNow? state, string artFile, SpotifyNext? next = null)
    {
        if (state == null || state.Title.Length == 0 || (state.State != "playing" && state.State != "paused"))
        {
            if (Visible) Visible = false;
            if (_tick.Enabled) _tick.Stop();
            _hoverLike = _downLike = false;
            _now = null;
            _next = null;
            ReleaseArt();
            _artFile = "";
            return;
        }
        var now = state;
        _next = next;
        var prev = _now;
        if (prev == null || prev.PosMs != now.PosMs || prev.Uri != now.Uri) { _posMs = now.PosMs; _posAt = Environment.TickCount64; }
        _now = now;
        var file = artFile ?? "";
        if (file != _artFile || (_art == null && file.Length > 0)) { _artFile = file; LoadArt(file); }
        if (!Visible) Visible = true;
        _tick.Enabled = now.Playing && now.DurMs > 0;
        Invalidate();
    }

    /// <summary>A like request is in flight: the button shows a busy mark and ignores clicks.</summary>
    public void SetBusy(bool busy) { if (_busy == busy) return; _busy = busy; Invalidate(); }

    /// <summary>Test hook: fires the like click as if the mouse went down and up on the heart.</summary>
    public void ClickLikeForTest() { if (Likeable) LikeClicked?.Invoke(); }

    private void ReleaseArt() { if (_art != null) { try { _art.Dispose(); } catch { } _art = null; } }

    private void LoadArt(string file)
    {
        ReleaseArt();
        if (file.Length == 0) return;
        try { if (File.Exists(file)) _art = new Bitmap(file); }
        catch (Exception ex) when (ex is ArgumentException or IOException or OutOfMemoryException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException) { _art = null; }
    }

    // ---- geometry from the real pixel size (design 254 x 50 scales with the console)
    private float Pad() => Height * 0.08f;
    private RectangleF ArtRect() { float p = Pad(), a = Height - 2 * p; return new RectangleF(p, p, a, a); }
    private RectangleF LikeRect()
    {
        float w = Width, h = Height, p = Pad();
        float lw = Math.Max(h * 0.88f, w * 0.175f);
        return new RectangleF(w - p - lw, p, lw, h - 2 * p);
    }
    private bool InLike(Point pt) => LikeRect().Contains(pt.X, pt.Y);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool hit = InLike(e.Location) && Likeable;
        if (hit != _hoverLike) { _hoverLike = hit; Cursor = hit ? Cursors.Hand : Cursors.Default; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverLike || _downLike) { _hoverLike = false; _downLike = false; Invalidate(); }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && InLike(e.Location) && Likeable) { _downLike = true; Invalidate(); }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_downLike) return;
        bool fire = e.Button == MouseButtons.Left && InLike(e.Location) && Likeable;
        _downLike = false; Invalidate();
        if (fire) LikeClicked?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _tick.Dispose(); ReleaseArt(); }
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e) => Theme.Guard(() => PaintCore(e), "NowPlayingCard.1", this);

    private static GraphicsPath Heart(RectangleF r)
    {
        PointF P(float u, float v) => new(r.X + u * r.Width, r.Y + v * r.Height);
        var p = new GraphicsPath();
        p.AddBezier(P(.50f, .95f), P(.15f, .68f), P(.00f, .52f), P(.00f, .33f));
        p.AddBezier(P(.00f, .33f), P(.00f, .10f), P(.22f, .00f), P(.36f, .00f));
        p.AddBezier(P(.36f, .00f), P(.46f, .00f), P(.50f, .08f), P(.50f, .17f));
        p.AddBezier(P(.50f, .17f), P(.50f, .08f), P(.54f, .00f), P(.64f, .00f));
        p.AddBezier(P(.64f, .00f), P(.78f, .00f), P(1.00f, .10f), P(1.00f, .33f));
        p.AddBezier(P(1.00f, .33f), P(1.00f, .52f), P(.85f, .68f), P(.50f, .95f));
        p.CloseFigure();
        return p;
    }

    private void PaintCore(PaintEventArgs e)
    {
        var g = e.Graphics; var now = _now;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        float w = Width, h = Height; if (w < 12 || h < 10) return;
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        // card body: slate top to chrome bottom, hairline edge (HARP palette: no neon, no glossy gradient)
        using (var body = Theme.Round(new RectangleF(.5f, .5f, w - 1, h - 1), h * 0.17f))
        {
            var r = new RectangleF(0, 0, w, h);
            using (var fill = Theme.Gradient(r, Theme.Surface, Theme.Idle, 90f))
                if (fill != null) g.FillPath(fill, body);
            using var edge = new Pen(Theme.Edge, 1f); g.DrawPath(edge, body);
        }

        // album art (or a slate tile with a note)
        var rArt = ArtRect();
        if (_art != null)
        {
            g.DrawImage(_art, new Rectangle((int)rArt.X, (int)rArt.Y, (int)rArt.Width, (int)rArt.Height));
        }
        else
        {
            using var tile = Theme.Round(rArt, h * 0.10f);
            using (var tb = Theme.Gradient(rArt, Theme.Raised, Theme.Idle, 60f)) if (tb != null) g.FillPath(tb, tile);
            float n = rArt.Width * 0.16f, cx = rArt.X + rArt.Width * 0.36f, cy = rArt.Y + rArt.Height * 0.66f;
            using (var nb = new SolidBrush(Theme.Amber)) g.FillEllipse(nb, cx - n, cy - n * 0.75f, n * 2, n * 1.5f);
            using (var stem = new Pen(Theme.Amber, Math.Max(1.5f, rArt.Width * 0.055f))) g.DrawLine(stem, cx + n * 0.9f, cy - n * 0.2f, cx + n * 0.9f, cy - rArt.Height * 0.36f);
        }
        using (var artEdge = new Pen(Color.FromArgb(60, Theme.Text.R, Theme.Text.G, Theme.Text.B), 1f)) g.DrawRectangle(artEdge, rArt.X, rArt.Y, rArt.Width, rArt.Height);

        var rLike = LikeRect();
        float tx = rArt.Right + h * 0.10f, tw = Math.Max(10f, rLike.X - tx - h * 0.06f);
        string title = now?.Title ?? "", artist = now?.Artist ?? "";
        if (artist.Length == 0) artist = now?.Album ?? "";

        // header: Spotify dot + label
        float dot = Math.Max(2.5f, h * 0.095f);
        using (var db = new SolidBrush(SpotifyGreen)) g.FillEllipse(db, tx, h * 0.095f, dot, dot);
        Theme.TextAt(g, "SPOTIFY · NOW PLAYING", new Rectangle((int)(tx + dot + h * 0.07f), (int)(h * 0.015f), (int)(tw - dot - h * 0.07f), (int)(h * 0.20f)), 6.5f, Theme.Muted, true);
        Theme.TextAt(g, title, new Rectangle((int)tx - 1, (int)(h * 0.195f), (int)tw + 2, (int)(h * 0.245f)), 10.5f, Theme.Text, true);
        Theme.TextAt(g, artist, new Rectangle((int)tx, (int)(h * 0.415f), (int)tw, (int)(h * 0.185f)), 7.8f, Theme.Muted);

        // UP NEXT: the track after this one in the Spotify queue (label in amber, track + artist in text; nothing queued = dim line)
        var next = _next;
        int uy = (int)(h * 0.575f), uh = (int)(h * 0.215f);
        int lwNext = (int)(tw * 0.25f);
        Theme.TextAt(g, "UP NEXT", new Rectangle((int)tx, uy, lwNext, uh), 5.9f, Theme.Amber, true);
        if (next != null && next.Title.Length > 0)
        {
            string nt = next.Artist.Length > 0 ? next.Title + "  ·  " + next.Artist : next.Title;
            Theme.TextAt(g, nt, new Rectangle((int)tx + lwNext, uy, (int)tw - lwNext, uh), 6.8f, Theme.Text);
        }
        else Theme.TextAt(g, "nothing queued", new Rectangle((int)tx + lwNext, uy, (int)tw - lwNext, uh), 6.8f, Theme.Edge);

        // thin progress line under the text
        if (now is { DurMs: > 0, Playing: true })
        {
            long pos = _posMs + (Environment.TickCount64 - _posAt);
            float frac = (float)Math.Clamp(pos / (double)now.DurMs, 0, 1);
            float py = h - Math.Max(2f, h * 0.05f), th = Math.Max(1.4f, h * 0.035f);
            using (var trk = new Pen(Theme.S4, th)) g.DrawLine(trk, tx, py, tx + tw, py);
            if (frac > 0.004f) { using var bar = new Pen(SpotifyGreen, th); g.DrawLine(bar, tx, py, tx + tw * frac, py); }
        }

        // LIKE button: heart + label; liked = solid amber, hovering raises it, nothing to like = dimmed
        bool liked = now is { Liked: true };
        bool can = Likeable;
        Color tint = Color.FromArgb(54, Theme.Amber.R, Theme.Amber.G, Theme.Amber.B);
        using (var lb = Theme.Round(rLike, h * 0.15f))
        {
            Color fill = liked ? tint : _hoverLike && can ? Theme.Raised : Theme.Idle;
            Color line = liked ? Theme.Amber : _hoverLike && can ? Theme.AccentHi : Theme.Edge;
            using (var fb = new SolidBrush(fill)) g.FillPath(fb, lb);
            using (var fp = new Pen(line, _hoverLike && can ? Math.Max(1.6f, h * 0.04f) : 1f)) g.DrawPath(fp, lb);
        }
        float hs = Math.Min(rLike.Width * 0.46f, rLike.Height * 0.46f);
        var rH = new RectangleF(rLike.X + (rLike.Width - hs) / 2f, rLike.Y + rLike.Height * 0.13f, hs, hs);
        using (var hp = Heart(rH))
        {
            if (liked)
            {
                using var hb = new SolidBrush(_downLike ? Theme.AccentHi : Theme.Amber); g.FillPath(hb, hp);
            }
            else
            {
                using var hpen = new Pen(can ? Theme.Text : Theme.Edge, Math.Max(1.4f, hs * 0.12f)) { LineJoin = LineJoin.Round };
                g.DrawPath(hpen, hp);
            }
        }
        string label = _busy ? "…" : liked ? "LIKED" : "LIKE";
        Color labelColor = liked ? Theme.AccentHi : _hoverLike && can ? Theme.Text : can ? Theme.Muted : Theme.Edge;
        Theme.TextAt(g, label, new Rectangle((int)rLike.X, (int)(rLike.Y + rLike.Height * 0.62f), (int)rLike.Width, (int)(rLike.Height * 0.30f)), 6.5f, labelColor, true, true);
    }
}
