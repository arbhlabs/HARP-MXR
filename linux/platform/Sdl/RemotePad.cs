using System.Net.Sockets;
using MixDock.Platform;

namespace MixDock.Linux;

/// <summary>2026-12-26 HARP TV remote pad: the GameSir G7 Pro on the Legion Go drives HARP TV through the PC bridge. When the mixer
/// window has focus, harp_remote.py on the Server forwards the pad's raw state here, so the same pad becomes controller 2 (FX pad)
/// with nothing to press. Datagrams are the "HM" packets (see RemotePacket): version 1 = 16 bytes, version 2 = 16 + 6 int16 motion
/// (gyro xyz, accel xyz); "HQ" = the remote let go. SDL slot 4.</summary>
public static class RemotePad
{
    public const int Slot = 4;
    public const string Identity = "3537:1001";           // GameSir G7 Pro, XInput mode
    public const string Name = "GameSir G7 Pro (HARP TV remote)";
    const int TimeoutMs = 400;                            // silence this long = the remote pad is gone
    static Socket? _sock; static bool _started;
    static readonly object Gate = new();
    static XInputState _state; static long _at = long.MinValue; static uint _packet, _seq; static bool _hasSeq, _wasOn;
    static RemoteMotion _motion; static bool _hasMotion; static bool _motionLogged;
    public static string? LastError { get; private set; }
    public static int PacketCount { get; private set; }
    public static int MotionCount { get; private set; }

    static void Start()
    {
        if (_started) return;
        _started = true;
        try
        {
            var path = XdgPaths.PadSocketPath();
            if (File.Exists(path)) { try { File.Delete(path); } catch { } }
            var s = new Socket(AddressFamily.Unix, SocketType.Dgram, ProtocolType.Unspecified);
            s.Bind(new UnixDomainSocketEndPoint(path));
            s.ReceiveTimeout = 250;
            _sock = s;
            new Thread(Receive) { IsBackground = true, Name = "remote-pad" }.Start();
            Log.Write("remote pad socket " + path);
        }
        catch (Exception ex) { LastError = ex.Message; Log.Write("remote pad socket failed: " + ex.Message); }
    }

    static void Receive()
    {
        var buf = new byte[64];
        while (true)
        {
            int n;
            try { n = _sock!.Receive(buf); }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut) { continue; }
            catch (Exception ex) { if (_sock == null) return; Log.Write("remote pad receive: " + ex.Message); Thread.Sleep(50); continue; }
            if (!RemotePacket.TryParse(buf, n, out var f, out bool quit)) continue;
            long now = Environment.TickCount64;
            lock (Gate)
            {
                if (quit) { _at = long.MinValue; _hasMotion = false; continue; }
                if (!_hasSeq || f.Seq != (byte)_seq) { _packet++; _hasSeq = true; }
                _seq = f.Seq;
                _state = new XInputState
                {
                    PacketNumber = _packet,
                    Gamepad = new XInputGamepad
                    {
                        RawButtons = f.Buttons, LeftTrigger = f.LT, RightTrigger = f.RT,
                        LeftThumbX = f.LX, LeftThumbY = f.LY, RightThumbX = f.RX, RightThumbY = f.RY,
                    },
                };
                _hasMotion = f.HasMotion; _motion = f.Motion;
                if (f.HasMotion) MotionCount++;
                _at = now; PacketCount++;
            }
            if (f.HasMotion && !_motionLogged) { _motionLogged = true; Log.Write("remote pad motion: gyro + accelerometer frames (v2)"); }
        }
    }

    /// <summary>Current frame, or false when no frame arrived in the last 400 ms. Starts the socket thread on first use.</summary>
    public static bool Read(out XInputState state)
    {
        if (!_started) Start();
        lock (Gate)
        {
            bool on = _sock != null && _at != long.MinValue && Environment.TickCount64 - _at < TimeoutMs;
            if (on != _wasOn) { _wasOn = on; Log.Write(on ? "remote pad connected: " + Name : "remote pad gone"); if (!on) _hasMotion = false; }
            state = on ? _state : default;
            return on;
        }
    }

    /// <summary>Motion of the current frame: true only while the pad is connected and its frames carry motion (version 2).</summary>
    public static bool ReadMotion(out RemoteMotion motion)
    {
        if (!_started) Start();
        lock (Gate)
        {
            bool on = _sock != null && _at != long.MinValue && Environment.TickCount64 - _at < TimeoutMs && _hasMotion;
            motion = on ? _motion : RemoteMotion.Zero;
            return on;
        }
    }
}
