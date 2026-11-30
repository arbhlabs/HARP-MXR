using System.Globalization;
using System.Runtime.InteropServices;
using MixDock.Audio;
using NAudio.Wave;

namespace MixDock.Linux;

/// <summary>Song files on Linux: `ffmpeg -i file -f f32le -ac 2 -ar 44100 -` as a seekable <see cref="ITrackReader"/> (replaces Media Foundation).
/// Any format ffmpeg reads works. The decoder is started lazily at the current position; a seek kills it and the next read starts a new one at
/// `-ss`. The pipe's back-pressure paces decoding, so memory stays flat. Duration and tags come from ffprobe.</summary>
public sealed class FfmpegTrackReader : ITrackReader
{
    public const int Rate = 44100;
    public static string Ffmpeg = "ffmpeg", Ffprobe = "ffprobe";
    readonly string _path;
    readonly object _gate = new();
    OwnedChild? _child; Stream? _stream;
    long _startFrames, _framesRead;           // position = start + read, in stereo frames
    bool _ended;
    volatile bool _disposed;

    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Rate, 2);
    public TimeSpan TotalTime { get; }

    readonly bool _mono;
    FfmpegTrackReader(string path, TimeSpan total, bool mono) { _path = path; TotalTime = total; _mono = mono; }

    /// <summary>Opens a file: ffprobe must find audio and a duration, otherwise a <see cref="TrackOpenException"/> with a plain message.</summary>
    public static FfmpegTrackReader Open(string path)
    {
        string name = System.IO.Path.GetFileName(path);
        var r = Tool.Run(Ffprobe, ProbeArgs(path), 30000);
        if (r.Exit == -2) throw new TrackOpenException(TrackProblem.Unsupported, $"Can't play {name}: ffmpeg is not installed on this computer", new InvalidOperationException(r.Err));
        if (!r.Ok) throw new TrackOpenException(TrackProblem.Damaged, $"Can't play {name}: the file is damaged or not audio", new InvalidDataException(r.Err));
        var dur = ParseDuration(r.Out);
        if (dur == null || dur.Value <= TimeSpan.Zero) throw new TrackOpenException(TrackProblem.Damaged, $"Can't play {name}: no audio found in this file");
        return new FfmpegTrackReader(path, dur.Value, r.Out.Split('\n').Any(l => l.Trim() == "channels=1"));
    }

    /// <summary>"file:" + absolute path: ffmpeg never mistakes a name with a colon or a leading dash for a protocol or an option.</summary>
    public static string Url(string path) => "file:" + System.IO.Path.GetFullPath(path);

    public static List<string> ProbeArgs(string path) => new()
    {
        "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=channels,duration:format=duration", "-of", "default=noprint_wrappers=1", "-i", Url(path)
    };

    /// <summary>First positive number in ffprobe's output (stream duration first, then container duration); null when none.</summary>
    public static TimeSpan? ParseDuration(string text)
    {
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            if (line.Trim().StartsWith("duration=") && double.TryParse(line.Trim().Substring(9), NumberStyles.Float, CultureInfo.InvariantCulture, out double s) && s > 0 && s < 7 * 24 * 3600)
                return TimeSpan.FromSeconds(s);
        return null;
    }

    public static List<string> DecodeArgs(string path, double startSec, bool mono = false)
    {
        var a = new List<string> { "-v", "error", "-nostdin", "-nostats" };
        if (startSec > 0.001) { a.Add("-ss"); a.Add(startSec.ToString("0.######", CultureInfo.InvariantCulture)); }
        a.AddRange(new[] { "-i", Url(path), "-vn", "-sn", "-dn", "-map", "0:a:0", "-f", "f32le", "-acodec", "pcm_f32le" });
        // a mono file plays at full level on both sides, as on Windows (ffmpeg's own upmix would drop it 3 dB)
        if (mono) { a.Add("-af"); a.Add("pan=stereo|c0=c0|c1=c0"); }
        a.AddRange(new[] { "-ac", "2", "-ar", Rate.ToString(), "-" });
        return a;
    }

    void Start()
    {
        double sec = _startFrames / (double)Rate;
        _child = OwnedChild.Start(Ffmpeg, DecodeArgs(_path, sec, _mono), "ffmpeg", stdout: true);
        _stream = _child.Proc.StandardOutput.BaseStream;
        _framesRead = 0;
    }

    void StopDecoder()
    {
        var c = _child; _child = null; _stream = null;
        c?.Dispose();
    }

    public int Read(Span<float> buffer)
    {
        lock (_gate)
        {
            if (_disposed || _ended || buffer.Length < 2) return 0;
            try { if (_stream == null) Start(); }
            catch (Exception ex) { Log.Write("ffmpeg start: " + ex.Message); _ended = true; return 0; }
            var bytes = MemoryMarshal.AsBytes(buffer);
            bytes = bytes[..(bytes.Length & ~7)];
            int got = 0;
            try
            {
                while (got < bytes.Length)
                {
                    int n = _stream!.Read(bytes[got..]);
                    if (n <= 0) { _ended = true; break; }
                    got += n;
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { _ended = true; }
            got &= ~7;                                              // whole stereo frames only
            _framesRead += got / 8;
            if (_ended) StopDecoder();
            return got / 4;
        }
    }

    public TimeSpan CurrentTime
    {
        get => TimeSpan.FromSeconds((Volatile.Read(ref _startFrames) + Volatile.Read(ref _framesRead)) / (double)Rate);
        set
        {
            var t = value < TimeSpan.Zero ? TimeSpan.Zero : value > TotalTime ? TotalTime : value;
            lock (_gate)
            {
                StopDecoder();
                _startFrames = (long)(t.TotalSeconds * Rate); _framesRead = 0; _ended = false;
            }
        }
    }

    public void Dispose()
    {
        _disposed = true;
        lock (_gate) StopDecoder();
    }
}

/// <summary>ffprobe tag lookups for the library picker (replaces Windows.Storage music properties).</summary>
public static class Ffprobe
{
    public static List<string> ArtistArgs(string path) => new() { "-v", "error", "-show_entries", "format_tags=artist", "-of", "default=noprint_wrappers=1:nokey=1", "-i", FfmpegTrackReader.Url(path) };

    public static async Task<string> ArtistAsync(string path)
    {
        try
        {
            var r = await Tool.RunAsync(FfmpegTrackReader.Ffprobe, ArtistArgs(path), 6000);
            return r.Ok ? r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "" : "";
        }
        catch (Exception) { return ""; }   // tags are optional
    }
}
