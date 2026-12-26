using System.Net.Sockets;
using MixDock.Platform;

namespace MixDock.Linux;

/// <summary>2026-12-26 HARP TV remote pad: the GameSir G7 Pro on the Legion Go drives HARP TV through the PC bridge. When the mixer
/// window has focus, harp_remote.py on the Server forwards the pad's raw state here, so the same pad becomes controller 2 (FX pad)
/// with nothing to press. Datagrams use the 16-byte "HM" packet of the old UDP link: "HM", version 1, seq, buttons (XInput word),
/// LT, RT, LX, LY, RX, RY (little-endian); "HQ", version 1, seq = the remote let go. SDL slot 4.</summary>
public static class RemotePad
{
    public const int Slot = 4;
    public const string Identity = "3537:1001";           // GameSir G7 Pro, XInput mode
    public const string Name = "GameSir G7 Pro (HARP TV remote)";
    const int TimeoutMs = 400;                            // silence this long = the remote pad is gone
    static Socket? _sock; static bool _started;
    static readonly object Gate = new();
    static XInputState _state; static long _at = long.MinValue; static uint _packet, _seq; static bool _hasSeq, _wasOn;
    public static string? LastError { get; private set; }
    public static int PacketCount { get; private set; }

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
            if (n < 3 || buf[0] != (byte)'H' || buf[2] != 1) continue;
            long now = Environment.TickCount64;
            lock (Gate)
            {
                if (buf[1] == (byte)'Q') { _at = long.MinValue; continue; }
                if (buf[1] != (byte)'M' || n < 16) continue;
                if (!_hasSeq || buf[3] != (byte)_seq) { _packet++; _hasSeq = true; }
                _seq = buf[3];
                _state = new XInputState
                {
                    PacketNumber = _packet,
                    Gamepad = new XInputGamepad
                    {
                        RawButtons = (ushort)U16(buf, 4), LeftTrigger = buf[6], RightTrigger = buf[7],
                        LeftThumbX = Stick(buf, 8), LeftThumbY = Stick(buf, 10), RightThumbX = Stick(buf, 12), RightThumbY = Stick(buf, 14),
                    },
                };
                _at = now; PacketCount++;
            }
        }
    }

    static ushort U16(byte[] b, int o) => (ushort)(b[o] | b[o + 1] << 8);
    static short Stick(byte[] b, int o) => Math.Max((short)U16(b, o), (short)-32767);

    /// <summary>Current frame, or false when no frame arrived in the last 400 ms. Starts the socket thread on first use.</summary>
    public static bool Read(out XInputState state)
    {
        if (!_started) Start();
        lock (Gate)
        {
            bool on = _sock != null && _at != long.MinValue && Environment.TickCount64 - _at < TimeoutMs;
            if (on != _wasOn) { _wasOn = on; Log.Write(on ? "remote pad connected: " + Name : "remote pad gone"); }
            state = on ? _state : default;
            return on;
        }
    }
}
