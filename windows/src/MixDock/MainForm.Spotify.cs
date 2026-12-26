using MixDock.Spotify;
using MixDock.Ui;

namespace MixDock;

/// <summary>2026-12-26 Spotify now playing + LIKE in the console (harp-connect.py on the Server; the card stays hidden when there is
/// no HARP Connect, e.g. on a Windows PC without the Server). Preview, shot mode and the UI check never touch the network.</summary>
public sealed partial class MainForm
{
    private SpotifyBridge? _spotify;
    private NowPlayingCard? _nowCard;

    private void InitSpotify(DjLayout dj)
    {
        _nowCard = new NowPlayingCard { Visible = false };
        _nowCard.LikeClicked += () => _ = SafeAsync(ToggleSpotifyLikeAsync);
        dj.Place(_nowCard, 556, 714, 254, 50, 9);   // free strip under the headphone cue row, beside the message area
        if (_preview || ShotPath != null || UiCheckDirectory != null) return;
        _spotify = new SpotifyBridge();
        _spotify.Changed += OnSpotifyChanged;
        _spotify.Start();
    }

    private void OnSpotifyChanged()
    {
        if (_spotify == null || _closing || IsDisposed) return;
        try { if (IsHandleCreated) BeginInvoke(new Action(ApplySpotifyState)); }
        catch (ObjectDisposedException) { }
        catch (InvalidOperationException) { }
    }

    private void ApplySpotifyState()
    {
        var b = _spotify; var card = _nowCard;
        if (b == null || card == null || card.IsDisposed) return;
        card.SetState(b.Now, b.ArtFile, b.Next);
    }

    private async Task ToggleSpotifyLikeAsync()
    {
        var b = _spotify; var card = _nowCard;
        if (b == null || card == null) return;
        card.SetBusy(true);
        try
        {
            var (ok, liked) = await b.ToggleLikeAsync();
            if (_closing || IsDisposed) return;
            ApplySpotifyState();
            if (ok) SetMessage(liked ? "Liked on Spotify" : "Removed from Liked Songs");
            else SetMessage("Spotify did not answer", true);
        }
        finally { if (!card.IsDisposed) card.SetBusy(false); }
    }

    /// <summary>ctl like [on|off]: null mode toggles. Returns (ok, liked, on). Nothing to like = (false, liked, false).</summary>
    private async Task<(bool Ok, bool Liked, bool On)> CtlSpotifyLikeAsync(string? mode)
    {
        var b = _spotify;
        if (b == null) return (false, false, false);
        bool? want = mode switch { "on" or "1" or "true" => true, "off" or "0" or "false" => false, _ => null };
        if (want == null)
        {
            var (ok, liked) = await b.ToggleLikeAsync();
            return (ok, liked, liked);
        }
        if (b.Now is { } now && now.Liked == want.Value && now.Likeable) return (true, now.Liked, want.Value);
        var (ok2, liked2) = await b.SetLikedAsync(want.Value);
        return (ok2, liked2, want.Value);
    }
}
