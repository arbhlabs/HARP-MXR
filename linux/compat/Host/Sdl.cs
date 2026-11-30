using System.Runtime.InteropServices;

namespace MixDock.Compat.Host
{
    /// <summary>The slice of SDL2 the window host uses (P/Invoke against the system libSDL2; no package). Event structs are read at their x64 offsets from a raw 64 byte buffer.</summary>
    internal static class Sdl
    {
        const string Lib = "libSDL2-2.0.so.0";
        public const uint INIT_VIDEO = 0x20, INIT_EVENTS = 0x4000;
        public const uint WINDOW_SHOWN = 0x4, WINDOW_HIDDEN = 0x8, WINDOW_RESIZABLE = 0x20, WINDOW_FULLSCREEN_DESKTOP = 0x1001;
        public const int WINDOWPOS_UNDEFINED = 0x1FFF0000, WINDOWPOS_CENTERED = 0x2FFF0000;

        public const uint EV_QUIT = 0x100, EV_WINDOW = 0x200, EV_KEYDOWN = 0x300, EV_KEYUP = 0x301, EV_TEXTINPUT = 0x303,
            EV_MOUSEMOTION = 0x400, EV_MOUSEDOWN = 0x401, EV_MOUSEUP = 0x402, EV_MOUSEWHEEL = 0x403,
            EV_DROPFILE = 0x1000, EV_DROPTEXT = 0x1001, EV_DROPBEGIN = 0x1002, EV_DROPCOMPLETE = 0x1003, EV_USER = 0x8000;
        public const int WE_EXPOSED = 3, WE_SIZE_CHANGED = 6, WE_MINIMIZED = 7, WE_MAXIMIZED = 8, WE_RESTORED = 9, WE_ENTER = 10, WE_LEAVE = 11,
            WE_FOCUS_GAINED = 12, WE_FOCUS_LOST = 13, WE_CLOSE = 14;

        [DllImport(Lib)] public static extern int SDL_Init(uint flags);
        [DllImport(Lib)] public static extern int SDL_InitSubSystem(uint flags);
        [DllImport(Lib)] public static extern void SDL_QuitSubSystem(uint flags);
        [DllImport(Lib)] public static extern IntPtr SDL_GetError();
        [DllImport(Lib)] public static extern int SDL_SetHint(string name, string value);
        [DllImport(Lib)] public static extern IntPtr SDL_GetCurrentVideoDriver();
        [DllImport(Lib)] public static extern IntPtr SDL_CreateWindow(string title, int x, int y, int w, int h, uint flags);
        [DllImport(Lib)] public static extern void SDL_DestroyWindow(IntPtr win);
        [DllImport(Lib)] public static extern void SDL_SetWindowTitle(IntPtr win, string title);
        [DllImport(Lib)] public static extern void SDL_SetWindowSize(IntPtr win, int w, int h);
        [DllImport(Lib)] public static extern void SDL_GetWindowSize(IntPtr win, out int w, out int h);
        [DllImport(Lib)] public static extern void SDL_SetWindowMinimumSize(IntPtr win, int w, int h);
        [DllImport(Lib)] public static extern void SDL_SetWindowMaximumSize(IntPtr win, int w, int h);
        [DllImport(Lib)] public static extern void SDL_ShowWindow(IntPtr win);
        [DllImport(Lib)] public static extern IntPtr SDL_GetRenderer(IntPtr win);
        [DllImport(Lib)] public static extern int SDL_RenderSetViewport(IntPtr renderer, IntPtr rect);
        [DllImport(Lib)] public static extern int SDL_DestroyWindowSurface(IntPtr win);
        [DllImport(Lib)] public static extern void SDL_HideWindow(IntPtr win);
        [DllImport(Lib)] public static extern void SDL_RaiseWindow(IntPtr win);
        [DllImport(Lib)] public static extern void SDL_MaximizeWindow(IntPtr win);
        [DllImport(Lib)] public static extern void SDL_MinimizeWindow(IntPtr win);
        [DllImport(Lib)] public static extern void SDL_RestoreWindow(IntPtr win);
        [DllImport(Lib)] public static extern int SDL_SetWindowFullscreen(IntPtr win, uint flags);
        [DllImport(Lib)] public static extern IntPtr SDL_GetWindowSurface(IntPtr win);
        [DllImport(Lib)] public static extern int SDL_UpdateWindowSurface(IntPtr win);
        [DllImport(Lib)] public static extern int SDL_UpdateWindowSurfaceRects(IntPtr win, ref SdlRect rects, int n);
        [DllImport(Lib)] public static extern int SDL_PollEvent(IntPtr ev);
        [DllImport(Lib)] public static extern int SDL_WaitEventTimeout(IntPtr ev, int ms);
        [DllImport(Lib)] public static extern int SDL_PushEvent(IntPtr ev);
        [DllImport(Lib)] public static extern ushort SDL_GetModState();
        [DllImport(Lib)] public static extern uint SDL_GetMouseState(out int x, out int y);
        [DllImport(Lib)] public static extern int SDL_GetDisplayBounds(int index, out SdlRect r);
        [DllImport(Lib)] public static extern void SDL_StartTextInput();
        [DllImport(Lib)] public static extern void SDL_StopTextInput();
        [DllImport(Lib)] public static extern int SDL_SetClipboardText(string text);
        [DllImport(Lib)] public static extern IntPtr SDL_GetClipboardText();
        [DllImport(Lib)] public static extern void SDL_free(IntPtr p);
        [DllImport(Lib)] public static extern IntPtr SDL_CreateSystemCursor(int id);
        [DllImport(Lib)] public static extern void SDL_SetCursor(IntPtr c);
        [DllImport(Lib)] public static extern void SDL_FreeCursor(IntPtr c);

        public static string Error() => Marshal.PtrToStringUTF8(SDL_GetError()) ?? "";
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SdlRect { public int X, Y, W, H; }

    /// <summary>Raw SDL_Event access (56 byte union, x64 offsets from SDL_events.h).</summary>
    internal readonly struct SdlEvent
    {
        private readonly IntPtr _p;
        public SdlEvent(IntPtr p) { _p = p; }
        public uint Type => (uint)Marshal.ReadInt32(_p, 0);
        public uint U32(int off) => (uint)Marshal.ReadInt32(_p, off);
        public int I32(int off) => Marshal.ReadInt32(_p, off);
        public byte U8(int off) => Marshal.ReadByte(_p, off);
        public ushort U16(int off) => (ushort)Marshal.ReadInt16(_p, off);
        public IntPtr Ptr(int off) => Marshal.ReadIntPtr(_p, off);
        // window event
        public int WinEvent => U8(12); public int WinData1 => I32(16); public int WinData2 => I32(20);
        // key event (windowID @8, state @12, repeat @13, keysym @16: scancode, sym, mod)
        public bool KeyRepeat => U8(13) != 0; public int Scancode => I32(16); public int Sym => I32(20);
        public string Text() => Marshal.PtrToStringUTF8(_p + 12) ?? "";
        // mouse motion: x @20 y @24 ; button: button @16 clicks @18 x @20 y @24 ; wheel: x @16 y @20 (+ direction @24)
        public int MouseX => I32(20); public int MouseY => I32(24);
        public int Button => U8(16); public int Clicks => U8(18);
        public int WheelX => I32(16); public int WheelY => I32(20); public bool WheelFlipped => U32(24) != 0;
    }
}
