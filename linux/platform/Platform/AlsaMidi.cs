using System.Runtime.InteropServices;
using MixDock.Platform;

namespace MixDock.Linux;

/// <summary>Pure ALSA sequencer event layout (28 bytes) <-> MidiEvent. Unit-tested without libasound.</summary>
public static class AlsaEvent
{
    public const int Size = 28;
    public const byte NoteOn = 6, NoteOff = 7, KeyPress = 8, Controller = 10, ProgramChange = 11, ChanPressure = 12, PitchBend = 13, Start = 30, Continue = 31, Stop = 32, Clock = 36;
    public const byte Subscribers = 254, Unknown = 253, QueueDirect = 253;

    /// <summary>Fill a 28-byte buffer with the event for <paramref name="e"/> sent from <paramref name="client"/>:<paramref name="port"/> to all subscribers; false for messages with no ALSA mapping.</summary>
    public static bool TryEncode(MidiEvent e, byte client, byte port, Span<byte> b)
    {
        b.Clear();
        byte ch = (byte)(e.Status & 0x0F);
        switch (e.Status & 0xF0)
        {
            case 0x80: b[0] = NoteOff; b[16] = ch; b[17] = e.D1; b[18] = e.D2; break;
            case 0x90: b[0] = NoteOn; b[16] = ch; b[17] = e.D1; b[18] = e.D2; break;
            case 0xA0: b[0] = KeyPress; b[16] = ch; b[17] = e.D1; b[18] = e.D2; break;
            case 0xB0: b[0] = Controller; b[16] = ch; BitConverter.TryWriteBytes(b[20..], (uint)e.D1); BitConverter.TryWriteBytes(b[24..], (int)e.D2); break;
            case 0xC0: b[0] = ProgramChange; b[16] = ch; BitConverter.TryWriteBytes(b[24..], (int)e.D1); break;
            case 0xD0: b[0] = ChanPressure; b[16] = ch; BitConverter.TryWriteBytes(b[24..], (int)e.D1); break;
            case 0xE0: b[0] = PitchBend; b[16] = ch; BitConverter.TryWriteBytes(b[24..], ((e.D2 << 7) | e.D1) - 8192); break;
            default:
                switch (e.Status)
                {
                    case 0xF8: b[0] = Clock; break;
                    case 0xFA: b[0] = Start; break;
                    case 0xFB: b[0] = Continue; break;
                    case 0xFC: b[0] = Stop; break;
                    default: return false;
                }
                break;
        }
        b[3] = QueueDirect; b[12] = client; b[13] = port; b[14] = Subscribers; b[15] = Unknown;
        return true;
    }

    public static MidiEvent? Decode(ReadOnlySpan<byte> b)
    {
        byte ch = (byte)(b[16] & 0x0F);
        switch (b[0])
        {
            case NoteOn: return new MidiEvent((byte)(0x90 | ch), (byte)(b[17] & 0x7F), (byte)(b[18] & 0x7F));
            case NoteOff: return new MidiEvent((byte)(0x80 | ch), (byte)(b[17] & 0x7F), (byte)(b[18] & 0x7F));
            case KeyPress: return new MidiEvent((byte)(0xA0 | ch), (byte)(b[17] & 0x7F), (byte)(b[18] & 0x7F));
            case Controller: return new MidiEvent((byte)(0xB0 | ch), (byte)(BitConverter.ToUInt32(b[20..]) & 0x7F), (byte)(BitConverter.ToInt32(b[24..]) & 0x7F));
            case ProgramChange: return new MidiEvent((byte)(0xC0 | ch), (byte)(BitConverter.ToInt32(b[24..]) & 0x7F), 0);
            case ChanPressure: return new MidiEvent((byte)(0xD0 | ch), (byte)(BitConverter.ToInt32(b[24..]) & 0x7F), 0);
            case PitchBend: { int v = BitConverter.ToInt32(b[24..]) + 8192; return new MidiEvent((byte)(0xE0 | ch), (byte)(v & 0x7F), (byte)((v >> 7) & 0x7F)); }
            case Clock: return new MidiEvent(0xF8, 0, 0);
            case Start: return new MidiEvent(0xFA, 0, 0);
            case Continue: return new MidiEvent(0xFB, 0, 0);
            case Stop: return new MidiEvent(0xFC, 0, 0);
            default: return null;
        }
    }
}

/// <summary>ALSA sequencer client "HARP MXR": output port (notes, clock) and input port (DAW pad lights / learn). Never throws into callers.</summary>
public sealed class AlsaMidiPort : IMidiPort
{
    const string Lib = "libasound.so.2";
    [DllImport(Lib)] static extern int snd_seq_open(out IntPtr seq, string name, int streams, int mode);
    [DllImport(Lib)] static extern int snd_seq_close(IntPtr seq);
    [DllImport(Lib)] static extern int snd_seq_set_client_name(IntPtr seq, string name);
    [DllImport(Lib)] static extern int snd_seq_client_id(IntPtr seq);
    [DllImport(Lib)] static extern int snd_seq_create_simple_port(IntPtr seq, string name, uint caps, uint type);
    [DllImport(Lib)] static extern int snd_seq_event_output_direct(IntPtr seq, byte[] ev);
    [DllImport(Lib)] static extern int snd_seq_event_input(IntPtr seq, out IntPtr ev);
    [DllImport(Lib)] static extern int snd_seq_nonblock(IntPtr seq, int nonblock);
    [DllImport(Lib)] static extern int snd_seq_connect_to(IntPtr seq, int myPort, int destClient, int destPort);
    [DllImport(Lib)] static extern int snd_seq_connect_from(IntPtr seq, int myPort, int srcClient, int srcPort);
    [DllImport(Lib)] static extern int snd_seq_client_info_malloc(out IntPtr info);
    [DllImport(Lib)] static extern void snd_seq_client_info_free(IntPtr info);
    [DllImport(Lib)] static extern void snd_seq_client_info_set_client(IntPtr info, int client);
    [DllImport(Lib)] static extern int snd_seq_query_next_client(IntPtr seq, IntPtr info);
    [DllImport(Lib)] static extern int snd_seq_client_info_get_client(IntPtr info);
    [DllImport(Lib)] static extern IntPtr snd_seq_client_info_get_name(IntPtr info);
    [DllImport(Lib)] static extern int snd_seq_port_info_malloc(out IntPtr info);
    [DllImport(Lib)] static extern void snd_seq_port_info_free(IntPtr info);
    [DllImport(Lib)] static extern void snd_seq_port_info_set_client(IntPtr info, int client);
    [DllImport(Lib)] static extern void snd_seq_port_info_set_port(IntPtr info, int port);
    [DllImport(Lib)] static extern int snd_seq_query_next_port(IntPtr seq, IntPtr info);
    [DllImport(Lib)] static extern int snd_seq_port_info_get_port(IntPtr info);
    [DllImport(Lib)] static extern IntPtr snd_seq_port_info_get_name(IntPtr info);
    [DllImport(Lib)] static extern uint snd_seq_port_info_get_capability(IntPtr info);

    const uint CapRead = 1, CapWrite = 2, CapSubsRead = 32, CapSubsWrite = 64, TypeMidiGeneric = 2, TypeApplication = 1 << 20;
    const int OpenDuplex = 3, Nonblock = 1;

    IntPtr _seq; readonly int _client, _outPort, _inPort;
    readonly byte[] _buf = new byte[AlsaEvent.Size];
    public string Name => MidiPorts.PortName;

    AlsaMidiPort(IntPtr seq, int client, int outPort, int inPort) { _seq = seq; _client = client; _outPort = outPort; _inPort = inPort; }

    static int _loggedUnavailable;
    /// <summary>MIDI is optional: the reason is logged once, the feature shows as unavailable, nothing else changes.</summary>
    static void Unavailable(string why) { if (Interlocked.Exchange(ref _loggedUnavailable, 1) == 0) Log.Write("MIDI unavailable: " + why); }

    public static IMidiPort? TryCreate(string? preferredOut = null)
    {
        try
        {
            if (snd_seq_open(out var seq, "default", OpenDuplex, Nonblock) < 0 || seq == IntPtr.Zero) { Unavailable("snd_seq_open failed (no /dev/snd/seq?)"); return null; }
            snd_seq_set_client_name(seq, MidiPorts.PortName);
            int outP = snd_seq_create_simple_port(seq, "HARP MXR out", CapRead | CapSubsRead, TypeMidiGeneric | TypeApplication);
            int inP = snd_seq_create_simple_port(seq, "HARP MXR in", CapWrite | CapSubsWrite, TypeMidiGeneric | TypeApplication);
            if (outP < 0 || inP < 0) { snd_seq_close(seq); return null; }
            var port = new AlsaMidiPort(seq, snd_seq_client_id(seq), outP, inP);
            if (!string.IsNullOrWhiteSpace(preferredOut)) port.Connect(preferredOut, toDestination: true);
            return port;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { Unavailable(ex.GetType().Name + ": " + ex.Message); return null; }
    }

    public bool Send(MidiEvent e)
    {
        if (_seq == IntPtr.Zero || !AlsaEvent.TryEncode(e, (byte)_client, (byte)_outPort, _buf)) return false;
        try { return snd_seq_event_output_direct(_seq, _buf) >= 0; } catch { return false; }
    }

    /// <summary>One pending message from the DAW, or null (non-blocking).</summary>
    public MidiEvent? Receive()
    {
        if (_seq == IntPtr.Zero) return null;
        try
        {
            for (int i = 0; i < 64; i++)
            {
                if (snd_seq_event_input(_seq, out var ev) < 0 || ev == IntPtr.Zero) return null;
                var raw = new byte[AlsaEvent.Size]; Marshal.Copy(ev, raw, 0, raw.Length);
                if (AlsaEvent.Decode(raw) is { } m) return m;
            }
        }
        catch { }
        return null;
    }

    /// <summary>Subscribe our input port to "Client:Port" (a DAW's output) so its notes/CCs arrive.</summary>
    public bool ConnectInput(string? name) => !string.IsNullOrWhiteSpace(name) && Connect(name, toDestination: false);

    bool Connect(string name, bool toDestination)
    {
        try
        {
            foreach (var (client, port, full, caps) in Query())
            {
                if (client == _client || !full.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                return toDestination
                    ? (caps & (CapWrite | CapSubsWrite)) == (CapWrite | CapSubsWrite) && snd_seq_connect_to(_seq, _outPort, client, port) >= 0
                    : (caps & (CapRead | CapSubsRead)) == (CapRead | CapSubsRead) && snd_seq_connect_from(_seq, _inPort, client, port) >= 0;
            }
        }
        catch { }
        return false;
    }

    List<(int Client, int Port, string Full, uint Caps)> Query()
    {
        var list = new List<(int, int, string, uint)>();
        if (snd_seq_client_info_malloc(out var ci) < 0) return list;
        if (snd_seq_port_info_malloc(out var pi) < 0) { snd_seq_client_info_free(ci); return list; }
        try
        {
            snd_seq_client_info_set_client(ci, -1);
            while (snd_seq_query_next_client(_seq, ci) >= 0)
            {
                int c = snd_seq_client_info_get_client(ci);
                string cname = Marshal.PtrToStringUTF8(snd_seq_client_info_get_name(ci)) ?? "";
                if (c == 0) continue;     // System
                snd_seq_port_info_set_client(pi, c); snd_seq_port_info_set_port(pi, -1);
                while (snd_seq_query_next_port(_seq, pi) >= 0)
                    list.Add((c, snd_seq_port_info_get_port(pi), $"{cname}:{Marshal.PtrToStringUTF8(snd_seq_port_info_get_name(pi)) ?? ""}", snd_seq_port_info_get_capability(pi)));
            }
        }
        finally { snd_seq_client_info_free(ci); snd_seq_port_info_free(pi); }
        return list;
    }

    /// <summary>"Client:Port" names of other clients' ports we could send to (writable) or receive from (readable).</summary>
    public static string[] PortNames(bool writable)
    {
        using var p = TryCreate() as AlsaMidiPort;
        if (p == null) return Array.Empty<string>();
        uint need = writable ? CapWrite | CapSubsWrite : CapRead | CapSubsRead;
        return p.Query().Where(x => x.Client != p._client && (x.Caps & need) == need).Select(x => x.Full).ToArray();
    }

    public void Dispose()
    {
        var s = _seq; _seq = IntPtr.Zero;
        if (s != IntPtr.Zero) try { snd_seq_close(s); } catch { }
    }
}
