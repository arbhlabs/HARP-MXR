using System.Runtime.InteropServices;
using MixDock.Platform;

namespace MixDock.Linux;

/// <summary>SDL_GameController constants and the pure SDL -> XInput-shaped mapping (unit-tested).</summary>
public static class SdlMapping
{
    public const int BtnA = 0, BtnB = 1, BtnX = 2, BtnY = 3, BtnBack = 4, BtnGuide = 5, BtnStart = 6, BtnLeftStick = 7, BtnRightStick = 8,
        BtnLeftShoulder = 9, BtnRightShoulder = 10, BtnDpadUp = 11, BtnDpadDown = 12, BtnDpadLeft = 13, BtnDpadRight = 14, BtnMisc1 = 15,
        BtnPaddle1 = 16, BtnPaddle2 = 17, BtnPaddle3 = 18, BtnPaddle4 = 19, BtnTouchpad = 20, ButtonCount = 21;
    public const int AxisLeftX = 0, AxisLeftY = 1, AxisRightX = 2, AxisRightY = 3, AxisTriggerLeft = 4, AxisTriggerRight = 5;

    /// <summary>The 16-bit XInput button word from SDL buttons.</summary>
    public static PadButton Buttons(Func<int, bool> down)
    {
        PadButton b = 0;
        void M(int sdl, PadButton to) { if (down(sdl)) b |= to; }
        M(BtnA, PadButton.A); M(BtnB, PadButton.B); M(BtnX, PadButton.X); M(BtnY, PadButton.Y);
        M(BtnBack, PadButton.Back); M(BtnStart, PadButton.Start);
        M(BtnLeftStick, PadButton.LeftThumb); M(BtnRightStick, PadButton.RightThumb);
        M(BtnLeftShoulder, PadButton.LeftShoulder); M(BtnRightShoulder, PadButton.RightShoulder);
        M(BtnDpadUp, PadButton.Up); M(BtnDpadDown, PadButton.Down); M(BtnDpadLeft, PadButton.Left); M(BtnDpadRight, PadButton.Right);
        return b;
    }

    /// <summary>SDL Y axes point down; XInput's point up. -32768 is clamped to -32767 so negation stays in range.</summary>
    public static short StickY(short sdl) => (short)(-Math.Max(sdl, (short)-32767));
    public static short Stick(short sdl) => Math.Max(sdl, (short)-32767);
    /// <summary>SDL triggers are 0..32767; XInput's 0..255.</summary>
    public static byte Trigger(short sdl) => (byte)(Math.Clamp((int)sdl, 0, 32767) >> 7);

    public static XInputState State(Func<int, bool> down, Func<int, short> axis, uint packet)
    {
        var pad = new XInputGamepad
        {
            LeftThumbX = Stick(axis(AxisLeftX)), LeftThumbY = StickY(axis(AxisLeftY)),
            RightThumbX = Stick(axis(AxisRightX)), RightThumbY = StickY(axis(AxisRightY)),
            LeftTrigger = Trigger(axis(AxisTriggerLeft)), RightTrigger = Trigger(axis(AxisTriggerRight))
        };
        pad.Buttons = Buttons(down);
        return new XInputState { PacketNumber = packet, Gamepad = pad };
    }

    /// <summary>Inputs XInput cannot express, as a raw-button array in the layout ExtraButtonLogic expects (indexes below its StandardCount stay false):
    /// paddles 1-4, then Misc1, then any raw joystick button the controller mapping does not use.</summary>
    public static bool[] ExtraRaw(Func<int, bool> down, IReadOnlyList<bool> unmappedRaw)
    {
        int std = ExtraButtonLogic.StandardCount, n = Math.Min(ExtraButtonLogic.MaxExtra, 5 + unmappedRaw.Count);
        var r = new bool[std + ExtraButtonLogic.MaxExtra];
        int k = 0;
        foreach (int b in new[] { BtnPaddle1, BtnPaddle2, BtnPaddle3, BtnPaddle4, BtnMisc1 }) { if (k < ExtraButtonLogic.MaxExtra) r[std + k] = down(b); k++; }
        for (int i = 0; i < unmappedRaw.Count && k < ExtraButtonLogic.MaxExtra; i++, k++) r[std + k] = unmappedRaw[i];
        return r;
    }
}

/// <summary>Up to four SDL game controllers in connection order = XInput-style slots. Hotplug by rescanning once a second. Safe when the window
/// host already initialised SDL. UI-thread use (the pad poll timer), like the Windows XInput path.</summary>
public static class SdlPads
{
    const string Lib = "libSDL2-2.0.so.0";
    [DllImport(Lib)] static extern int SDL_InitSubSystem(uint flags);
    [DllImport(Lib)] static extern int SDL_SetHint(string name, string value);
    [DllImport(Lib)] static extern int SDL_NumJoysticks();
    [DllImport(Lib)] static extern int SDL_IsGameController(int index);
    [DllImport(Lib)] static extern IntPtr SDL_GameControllerOpen(int index);
    [DllImport(Lib)] static extern void SDL_GameControllerClose(IntPtr gc);
    [DllImport(Lib)] static extern int SDL_GameControllerGetAttached(IntPtr gc);
    [DllImport(Lib)] static extern byte SDL_GameControllerGetButton(IntPtr gc, int button);
    [DllImport(Lib)] static extern short SDL_GameControllerGetAxis(IntPtr gc, int axis);
    [DllImport(Lib)] static extern ushort SDL_GameControllerGetVendor(IntPtr gc);
    [DllImport(Lib)] static extern ushort SDL_GameControllerGetProduct(IntPtr gc);
    [DllImport(Lib)] static extern IntPtr SDL_GameControllerName(IntPtr gc);
    [DllImport(Lib)] static extern int SDL_GameControllerRumble(IntPtr gc, ushort low, ushort high, uint ms);
    [DllImport(Lib)] static extern void SDL_GameControllerUpdate();
    [DllImport(Lib)] static extern void SDL_JoystickUpdate();
    [DllImport(Lib)] static extern void SDL_PumpEvents();
    [DllImport(Lib)] static extern int SDL_GameControllerEventState(int state);
    [DllImport(Lib)] static extern int SDL_JoystickEventState(int state);
    [DllImport(Lib)] static extern IntPtr SDL_GameControllerGetJoystick(IntPtr gc);
    [DllImport(Lib)] static extern int SDL_JoystickNumButtons(IntPtr joy);
    [DllImport(Lib)] static extern byte SDL_JoystickGetButton(IntPtr joy, int button);
    [DllImport(Lib)] static extern int SDL_JoystickInstanceID(IntPtr joy);
    [DllImport(Lib)] static extern int SDL_JoystickGetDeviceInstanceID(int index);
    [DllImport(Lib)] static extern GcBind SDL_GameControllerGetBindForButton(IntPtr gc, int button);
    [StructLayout(LayoutKind.Sequential)] struct GcBind { public int Type, V1, V2; }
    const uint InitJoystick = 0x200, InitGameController = 0x2000;

    sealed class Slot
    {
        public IntPtr Gc, Joy; public int Instance; public string Id = "", Name = ""; public uint Packet; public int[] Unmapped = Array.Empty<int>();
        public XInputState Last; public bool[] LastExtra = new bool[ExtraButtonLogic.StandardCount + ExtraButtonLogic.MaxExtra];
    }
    static readonly Slot?[] Slots = new Slot?[4];
    static bool _init, _failed;
    static long _nextScan, _lastUpdate;
    public static string? LastError { get; private set; }
    /// <summary>Tests: replaces the SDL layer entirely.</summary>
    public static Func<int, (bool Ok, XInputState State)>? ReadOverride;

    static bool Init()
    {
        if (_init) return true;
        if (_failed) return false;
        try
        {
            SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
            if (SDL_InitSubSystem(InitJoystick | InitGameController) != 0) { _failed = true; LastError = "SDL_InitSubSystem(GAMECONTROLLER) failed"; return false; }
            SDL_GameControllerEventState(0); SDL_JoystickEventState(0);   // polled: no event queue to fill up behind the window host
            _init = true; return true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        { _failed = true; LastError = ex.Message; Log.Write("SDL controller layer unavailable: " + ex.Message); return false; }
    }

    static void Scan()
    {
        // never SDL_PumpEvents here: this runs on the pad thread and the window host pumps Wayland events on the UI thread
        try { SDL_JoystickUpdate(); } catch { }
        for (int s = 0; s < 4; s++)
        {
            var sl = Slots[s];
            if (sl != null && SDL_GameControllerGetAttached(sl.Gc) == 0) { Log.Write($"controller slot {s} ({sl.Name}) removed"); SDL_GameControllerClose(sl.Gc); Slots[s] = null; }
        }
        int n = SDL_NumJoysticks();
        for (int i = 0; i < n; i++)
        {
            if (SDL_IsGameController(i) == 0) continue;
            int inst = SDL_JoystickGetDeviceInstanceID(i);
            if (Slots.Any(x => x != null && x.Instance == inst)) continue;
            int free = Array.IndexOf(Slots, null); if (free < 0) break;
            var gc = SDL_GameControllerOpen(i); if (gc == IntPtr.Zero) continue;
            var joy = SDL_GameControllerGetJoystick(gc);
            var sl = new Slot { Gc = gc, Joy = joy, Instance = joy != IntPtr.Zero ? SDL_JoystickInstanceID(joy) : inst,
                Id = $"{SDL_GameControllerGetVendor(gc):X4}:{SDL_GameControllerGetProduct(gc):X4}", Name = Marshal.PtrToStringUTF8(SDL_GameControllerName(gc)) ?? "" };
            // raw joystick buttons the controller mapping does not bind: back paddles / extra top buttons
            if (joy != IntPtr.Zero)
            {
                var mapped = new HashSet<int>();
                for (int b = 0; b < SdlMapping.ButtonCount; b++) { var bind = SDL_GameControllerGetBindForButton(gc, b); if (bind.Type == 1) mapped.Add(bind.V1); }
                sl.Unmapped = Enumerable.Range(0, SDL_JoystickNumButtons(joy)).Where(x => !mapped.Contains(x)).ToArray();
            }
            Slots[free] = sl;
            Log.Write($"controller slot {free}: {sl.Name} {sl.Id}, {sl.Unmapped.Length} extra raw buttons");
        }
    }

    static void Tick(bool force = false)
    {
        long now = Environment.TickCount64;
        if (now >= _nextScan || force) { _nextScan = now + 1000; Scan(); }
        if (now != _lastUpdate) { _lastUpdate = now; SDL_GameControllerUpdate(); SDL_JoystickUpdate(); }
    }

    /// <summary>SDL slots 0-3; slot 4 is the TV remote pad (RemotePad, never an SDL device).</summary>
    public const int SlotCount = 5;
    public static (bool Ok, XInputState State) Read(int slot)
    {
        if (ReadOverride != null) return ReadOverride(slot);
        if (slot == RemotePad.Slot) return RemotePad.Read(out var rs) ? (true, rs) : (false, default);
        if (slot < 0 || slot > 3 || !Init()) return (false, default);
        try
        {
            lock (Slots) return ReadLocked(slot);   // the pad thread, the UI and the control socket all read
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or SEHException) { LastError = ex.Message; return (false, default); }
    }
    static (bool Ok, XInputState State) ReadLocked(int slot)
    {
        {
            Tick();
            var sl = Slots[slot]; if (sl == null) return (false, default);
            var st = SdlMapping.State(b => SDL_GameControllerGetButton(sl.Gc, b) != 0, a => SDL_GameControllerGetAxis(sl.Gc, a), sl.Packet);
            if (st.Gamepad.RawButtons != sl.Last.Gamepad.RawButtons || st.Gamepad.LeftThumbX != sl.Last.Gamepad.LeftThumbX) sl.Packet++;
            st.PacketNumber = sl.Packet; sl.Last = st;
            return (true, st);
        }
    }

    public static string Identity(int slot) => slot == RemotePad.Slot ? (RemotePad.Read(out _) ? RemotePad.Identity : "") : slot is >= 0 and < 4 ? Slots[slot]?.Id ?? "" : "";
    public static string NameOf(int slot) => slot == RemotePad.Slot ? (RemotePad.Read(out _) ? RemotePad.Name : "") : slot is >= 0 and < 4 ? Slots[slot]?.Name ?? "" : "";
    public static int Count => Slots.Count(s => s != null) + (RemotePad.Read(out _) ? 1 : 0);

    public static void Rumble(int slot, ushort low, ushort high)
    {
        if (slot is < 0 or > 3 || !_init) return;
        var sl = Slots[slot]; if (sl == null) return;
        try { SDL_GameControllerRumble(sl.Gc, low, high, low == 0 && high == 0 ? 0u : 250u); } catch { }
    }

    /// <summary>Raw-layout extra inputs (see <see cref="SdlMapping.ExtraRaw"/>) for the pad in a slot; empty when absent.</summary>
    public static bool[] ExtraRaw(int slot)
    {
        if (slot == RemotePad.Slot || slot is < 0 or > 3 || !_init) return Array.Empty<bool>();
        var sl = Slots[slot]; if (sl == null) return Array.Empty<bool>();
        try
        {
            var raw = sl.Unmapped.Select(i => sl.Joy != IntPtr.Zero && SDL_JoystickGetButton(sl.Joy, i) != 0).ToList();
            return SdlMapping.ExtraRaw(b => SDL_GameControllerGetButton(sl.Gc, b) != 0, raw);
        }
        catch { return Array.Empty<bool>(); }
    }
    public static string Describe()
    {
        if (!Init()) return "SDL controller layer unavailable: " + LastError;
        Tick(true);
        var lines = Enumerable.Range(0, 4).Where(i => Slots[i] != null).Select(i => $"slot {i}: {Slots[i]!.Name} {Slots[i]!.Id}, {Slots[i]!.Unmapped.Length} extra raw buttons").ToList();
        if (RemotePad.Read(out _)) lines.Add($"slot {RemotePad.Slot}: {RemotePad.Name} {RemotePad.Identity} (HARP TV remote)");
        return lines.Count == 0 ? "No SDL game controller connected." : string.Join("\n", lines);
    }
}
