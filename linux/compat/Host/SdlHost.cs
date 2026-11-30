using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SkiaSharp;

namespace MixDock.Compat.Host
{
    /// <summary>Owns the SDL window and the event loop for the single UiWindow: SDL events in, WinForms-shaped input out; Skia pixels in, window surface out.</summary>
    internal sealed unsafe class SdlHost : IDisposable
    {
        private IntPtr _win, _ev; private readonly UiWindow _ui;
        private readonly Dictionary<int, IntPtr> _cursors = new();
        private int _cursorId = -1;
        private bool _hasMotion; private int _mx, _my;
        private List<string>? _drops;
        private static bool _inited;

        private SdlHost(UiWindow ui) { _ui = ui; }

        public static SdlHost? TryCreate(UiWindow ui, string title, bool hidden, out string? error)
        {
            error = null;
            if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS()) { error = "unsupported OS"; return null; }
            if (!EnsureInit(out error)) return null;
            var h = new SdlHost(ui);
            uint flags = Sdl.WINDOW_RESIZABLE | (hidden ? Sdl.WINDOW_HIDDEN : Sdl.WINDOW_SHOWN);
            h._win = Sdl.SDL_CreateWindow(string.IsNullOrEmpty(title) ? "HARP//MXR" : title, Sdl.WINDOWPOS_UNDEFINED, Sdl.WINDOWPOS_UNDEFINED, ui.Width, ui.Height, flags);
            if (h._win == IntPtr.Zero) { error = Sdl.Error(); return null; }
            h._ev = (IntPtr)NativeMemory.AllocZeroed(64);
            h.ProbeSurface();
            Sdl.SDL_StartTextInput();
            return h;
        }

        /// <summary>Pixel layout of the window surface: Skia must render in the same channel order, since the surface is a straight memory copy.</summary>
        public SKColorType BackingColorType { get; private set; } = SKColorType.Bgra8888;
        private bool _warned;
        private void Warn(string msg) { if (_warned) return; _warned = true; Console.Error.WriteLine("HARP//MXR window: " + msg); }
        private void ProbeSurface()
        {
            var surf = Sdl.SDL_GetWindowSurface(_win);
            if (surf == IntPtr.Zero) { Warn("SDL_GetWindowSurface failed: " + Sdl.Error()); return; }
            var fmt = Marshal.ReadIntPtr(surf, 8); if (fmt == IntPtr.Zero) return;
            int bpp = Marshal.ReadByte(fmt, 17); uint r = (uint)Marshal.ReadInt32(fmt, 20), b = (uint)Marshal.ReadInt32(fmt, 28);
            string drv = Marshal.PtrToStringUTF8(Sdl.SDL_GetCurrentVideoDriver()) ?? "?";
            Console.Error.WriteLine($"HARP//MXR window: SDL video driver {drv}, surface {bpp} bytes/pixel, R mask {r:X8}, B mask {b:X8}");
            if (bpp == 4 && r == 0xFF && b == 0xFF0000) BackingColorType = SKColorType.Rgba8888;
            else if (bpp != 4) Warn($"unsupported surface format ({bpp} bytes per pixel): the window will stay blank");
        }

        /// <summary>The monitor size before any window exists (initialises SDL video on first use); null when SDL or a display is unavailable.</summary>
        public static Rectangle? QueryDisplay()
        {
            try { if (!EnsureInit(out _)) return null; if (Sdl.SDL_GetDisplayBounds(0, out var r) == 0 && r.W > 0) return new Rectangle(r.X, r.Y, r.W, r.H); } catch { }
            return null;
        }
        [System.Runtime.InteropServices.DllImport("libc", SetLastError = true)] private static extern int setenv(string name, string value, int overwrite);
        private static bool EnsureInit(out string? error)
        {
            error = null; if (_inited) return true;
            if (Environment.GetEnvironmentVariable("SDL_VIDEODRIVER") == null && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") != null) Sdl.SDL_SetHint("SDL_VIDEODRIVER", "wayland,x11");
            // the compositor's window rules, the TV tile and the tests find the window by this id (Wayland app_id / X11 WM_CLASS)
            string appId = Environment.GetEnvironmentVariable("HARP_MXR_APP_ID") ?? "com.arbhlabs.harpmxr";
            // SDL 2 reads the Wayland app id with getenv(), which a managed SetEnvironmentVariable never reaches: set the real environment
            if (OperatingSystem.IsLinux()) { try { setenv("SDL_VIDEO_WAYLAND_WMCLASS", appId, 1); setenv("SDL_VIDEO_X11_WMCLASS", appId, 1); } catch { } }
            Sdl.SDL_SetHint("SDL_APP_ID", appId); Sdl.SDL_SetHint("SDL_VIDEO_WAYLAND_WMCLASS", appId); Sdl.SDL_SetHint("SDL_VIDEO_X11_WMCLASS", appId);
            Sdl.SDL_SetHint("SDL_VIDEO_ALLOW_SCREENSAVER", "1"); Sdl.SDL_SetHint("SDL_MOUSE_FOCUS_CLICKTHROUGH", "1");
            if (Sdl.SDL_Init(Sdl.INIT_VIDEO | Sdl.INIT_EVENTS) != 0) { error = Sdl.Error(); return false; }
            _inited = true; return true;
        }

        // ------------------------------------------------------------------ window ops (UI thread)
        public void SetTitle(string t) { if (_win != IntPtr.Zero) Sdl.SDL_SetWindowTitle(_win, t); }
        public void SetSize(int w, int h) { if (_win != IntPtr.Zero) Sdl.SDL_SetWindowSize(_win, w, h); }
        private Size _lastMin = new(-1, -1), _lastMax = new(-1, -1);
        public void SetMinMax(Size min, Size max)
        {
            if (_win == IntPtr.Zero || (min == _lastMin && max == _lastMax)) return;
            _lastMin = min; _lastMax = max;
            Sdl.SDL_SetWindowMinimumSize(_win, min.Width, min.Height);
            Sdl.SDL_SetWindowMaximumSize(_win, max.Width > 0 ? max.Width : 16384, max.Height > 0 ? max.Height : 16384);
        }
        public void SetState(FormWindowState s, bool borderless)
        {
            if (_win == IntPtr.Zero) return;
            switch (s)
            {
                case FormWindowState.Maximized: if (borderless) Sdl.SDL_SetWindowFullscreen(_win, Sdl.WINDOW_FULLSCREEN_DESKTOP); else Sdl.SDL_MaximizeWindow(_win); break;
                case FormWindowState.Minimized: Sdl.SDL_MinimizeWindow(_win); break;
                default: Sdl.SDL_SetWindowFullscreen(_win, 0); Sdl.SDL_RestoreWindow(_win); break;
            }
        }
        public void ShowWindow(bool show) { if (_win == IntPtr.Zero) return; if (show) Sdl.SDL_ShowWindow(_win); else Sdl.SDL_HideWindow(_win); }
        public void RaiseWindow() { if (_win != IntPtr.Zero) Sdl.SDL_RaiseWindow(_win); }

        public void SetCursor(Cursor? c)
        {
            int id = c?.SdlId ?? 0; if (id == _cursorId) return;
            _cursorId = id;
            if (!_cursors.TryGetValue(id, out var cur)) { cur = Sdl.SDL_CreateSystemCursor(id); _cursors[id] = cur; }
            if (cur != IntPtr.Zero) Sdl.SDL_SetCursor(cur);
        }

        public void SetClipboard(string s) { try { Sdl.SDL_SetClipboardText(s); } catch { } }
        public string? GetClipboard()
        {
            try { var p = Sdl.SDL_GetClipboardText(); if (p == IntPtr.Zero) return null; var s = Marshal.PtrToStringUTF8(p); Sdl.SDL_free(p); return s; } catch { return null; }
        }

        /// <summary>Thread-safe: queue a user event so a blocked SDL_WaitEventTimeout returns.</summary>
        public void PostWake()
        {
            byte* ev = stackalloc byte[64]; new Span<byte>(ev, 64).Clear();
            *(uint*)ev = Sdl.EV_USER;
            Sdl.SDL_PushEvent((IntPtr)ev);
        }

        // ------------------------------------------------------------------ presentation
        /// <summary>Copy the dirty rectangles of the Skia backing bitmap into the SDL window surface and flip it.</summary>
        private long _forceUntil;
        /// <summary>True while every frame is presented in full (just after a resize or expose); the window keeps repainting meanwhile.</summary>
        public bool Settling => Environment.TickCount64 < _forceUntil;
        private bool _forcePresent = true; private IntPtr _lastPixels; private int _lastW, _lastH;
        /// <summary>Frames that reached the compositor / frames whose pixels were unchanged and were dropped.</summary>
        public static long Presented, Skipped;
        public void Present(SKBitmap back, List<Rectangle> dirty)
        {
            if (_win == IntPtr.Zero || dirty.Count == 0) return;
            var surf = Sdl.SDL_GetWindowSurface(_win); if (surf == IntPtr.Zero) { Warn("SDL_GetWindowSurface failed: " + Sdl.Error()); return; }
            int sw = Marshal.ReadInt32(surf, 16), sh = Marshal.ReadInt32(surf, 20), pitch = Marshal.ReadInt32(surf, 24);
            var px = Marshal.ReadIntPtr(surf, 32);
            // New surface, resize, expose: everything goes out, and keeps going out for a moment. The first frame SDL shows after
            // a resize can be drawn with the old output size (seen on labwc: the picture sat 170 px too high); because unchanged
            // frames are not presented, that wrong frame would otherwise stay on screen until something moved.
            long now = Environment.TickCount64;
            if (_forcePresent || px != _lastPixels || sw != _lastW || sh != _lastH) _forceUntil = now + 700;
            bool force = now < _forceUntil;
            _forcePresent = false; _lastPixels = px; _lastW = sw; _lastH = sh;
            var fmt = Marshal.ReadIntPtr(surf, 8);
            if (px == IntPtr.Zero || fmt == IntPtr.Zero || Marshal.ReadByte(fmt, 17) != 4) { Warn("window surface not usable (pixels " + (px == IntPtr.Zero ? "null" : "ok") + ")"); return; }
            // if the compositor resized the window before our resize event was handled, present what fits (the event repaints the rest)
            var fit = new Rectangle(0, 0, Math.Min(sw, back.Width), Math.Min(sh, back.Height));
            byte* src = (byte*)back.GetPixels(); int srcRow = back.RowBytes;
            byte* dst = (byte*)px;
            var rects = new SdlRect[dirty.Count]; int n = 0;
            foreach (var r0 in dirty)
            {
                var d = Rectangle.Intersect(r0, fit); if (d.Width <= 0 || d.Height <= 0) continue;
                int bytes = d.Width * 4;
                // The window surface still holds what was presented last. Rows that did not change are not copied and not
                // presented: a meter or jog wheel that redraws the same picture 30 times a second then costs no present at all.
                int top = -1, bottom = -1;
                for (int y = d.Top; y < d.Bottom; y++)
                {
                    byte* sp = src + (long)y * srcRow + d.Left * 4L, dp = dst + (long)y * pitch + d.Left * 4L;
                    if (!force && new ReadOnlySpan<byte>(sp, bytes).SequenceEqual(new ReadOnlySpan<byte>(dp, bytes))) continue;
                    Buffer.MemoryCopy(sp, dp, bytes, bytes);
                    if (top < 0) top = y; bottom = y + 1;
                }
                if (top < 0) continue;
                rects[n++] = new SdlRect { X = d.X, Y = top, W = d.Width, H = bottom - top };
            }
            if (n > 0)
            {
                // SDL shows the surface through a renderer whose viewport is worked out from the drawable size it saw at the
                // resize event; on Wayland that size is still the old one then, and the picture lands (new - old height) too
                // high. Asking for the full viewport again makes it read the size that is true now.
                if (force) { try { var rn = Sdl.SDL_GetRenderer(_win); if (rn != IntPtr.Zero) Sdl.SDL_RenderSetViewport(rn, IntPtr.Zero); } catch (EntryPointNotFoundException) { } }
                Presented++; Sdl.SDL_UpdateWindowSurfaceRects(_win, ref rects[0], n);
            }
            else Skipped++;
        }

        // ------------------------------------------------------------------ event pump
        /// <summary>Wait up to `waitMs` for an event (0 = just drain), then dispatch everything pending.</summary>
        public void Poll(int waitMs, UiWindow win)
        {
            if (Settling) { waitMs = Math.Min(waitMs, 40); win.Invalidate(new Rectangle(0, 0, win.Width, win.Height)); }
            int got = waitMs > 0 ? Sdl.SDL_WaitEventTimeout(_ev, waitMs) : Sdl.SDL_PollEvent(_ev);
            int n = 0;
            while (got != 0 && n++ < 2000)
            {
                try { Dispatch(new SdlEvent(_ev)); } catch (Exception ex) { Application.OnThreadException(ex); }
                got = Sdl.SDL_PollEvent(_ev);
            }
            FlushMotion();
        }

        private void FlushMotion() { if (_hasMotion) { _hasMotion = false; _ui.OnMouseMove(_mx, _my); } }

        private void UpdateMods()
        {
            ushort m = Sdl.SDL_GetModState(); var k = Keys.None;
            if ((m & 0x3) != 0) k |= Keys.Shift; if ((m & 0xC0) != 0) k |= Keys.Control; if ((m & 0x300) != 0) k |= Keys.Alt;
            HostState.Modifiers = k;
        }

        private static MouseButtons Btn(int b) => b switch { 1 => MouseButtons.Left, 2 => MouseButtons.Middle, 3 => MouseButtons.Right, 4 => MouseButtons.XButton1, 5 => MouseButtons.XButton2, _ => MouseButtons.None };

        private void Dispatch(SdlEvent e)
        {
            uint t = e.Type;
            if (t == Sdl.EV_MOUSEMOTION) { _hasMotion = true; _mx = e.MouseX; _my = e.MouseY; HostState.MousePosition = new Point(_mx, _my); return; }
            FlushMotion();
            switch (t)
            {
                case Sdl.EV_USER: HostState.WakeConsumed(); break;
                case Sdl.EV_QUIT: _ui.Root?.Close(); break;
                case Sdl.EV_WINDOW:
                    switch (e.WinEvent)
                    {
                        case Sdl.WE_SIZE_CHANGED: _forcePresent = true; _ui.Resize(e.WinData1, e.WinData2, true); break;
                        case Sdl.WE_EXPOSED: _forcePresent = true; _ui.Invalidate(new Rectangle(0, 0, _ui.Width, _ui.Height)); break;
                        case Sdl.WE_LEAVE: _ui.OnMouseLeaveWindow(); break;
                        case Sdl.WE_FOCUS_LOST: _ui.OnFocusLost(); break;
                        case Sdl.WE_FOCUS_GAINED: _ui.OnFocusGained(); _ui.Invalidate(new Rectangle(0, 0, _ui.Width, _ui.Height)); break;
                        case Sdl.WE_MAXIMIZED: _ui.Root?.SyncWindowState(FormWindowState.Maximized); break;
                        case Sdl.WE_MINIMIZED: _ui.Root?.SyncWindowState(FormWindowState.Minimized); break;
                        case Sdl.WE_RESTORED: _ui.Root?.SyncWindowState(FormWindowState.Normal); break;
                        case Sdl.WE_CLOSE: _ui.Root?.Close(); break;
                    }
                    break;
                case Sdl.EV_MOUSEDOWN: HostState.MousePosition = new Point(e.MouseX, e.MouseY); UpdateMods(); _ui.OnMouseDown(e.MouseX, e.MouseY, Btn(e.Button), Math.Max(1, e.Clicks)); break;
                case Sdl.EV_MOUSEUP: HostState.MousePosition = new Point(e.MouseX, e.MouseY); UpdateMods(); _ui.OnMouseUp(e.MouseX, e.MouseY, Btn(e.Button)); break;
                case Sdl.EV_MOUSEWHEEL: UpdateMods(); { int dy = e.WheelY; if (e.WheelFlipped) dy = -dy; _ui.OnWheel(e.WheelX, dy); } break;
                case Sdl.EV_KEYDOWN: { UpdateMods(); var k = KeyMap.Map(e.Scancode, e.Sym); if (k != Keys.None) _ui.OnKeyDown(k, e.KeyRepeat); } break;
                case Sdl.EV_KEYUP: { UpdateMods(); var k = KeyMap.Map(e.Scancode, e.Sym); if (k != Keys.None) _ui.OnKeyUp(k); } break;
                case Sdl.EV_TEXTINPUT: { var s = e.Text(); if (s.Length > 0) _ui.OnText(s); } break;
                case Sdl.EV_DROPBEGIN: _drops = new(); break;
                case Sdl.EV_DROPFILE:
                    {
                        var p = e.Ptr(8); string? f = p == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(p); if (p != IntPtr.Zero) Sdl.SDL_free(p);
                        if (f != null) { if (_drops != null) _drops.Add(f); else _ui.OnDropFiles(new[] { f }); }
                    }
                    break;
                case Sdl.EV_DROPCOMPLETE:
                    if (_drops != null && _drops.Count > 0) { Sdl.SDL_GetMouseState(out int mx, out int my); HostState.MousePosition = new Point(mx, my); _ui.OnDropFiles(_drops.ToArray()); }
                    _drops = null; break;
            }
        }

        public void Dispose()
        {
            foreach (var c in _cursors.Values) if (c != IntPtr.Zero) Sdl.SDL_FreeCursor(c);
            _cursors.Clear();
            if (_win != IntPtr.Zero) { Sdl.SDL_DestroyWindow(_win); _win = IntPtr.Zero; }
            if (_ev != IntPtr.Zero) { NativeMemory.Free((void*)_ev); _ev = IntPtr.Zero; }
        }
    }

    /// <summary>SDL scancode / keycode to System.Windows.Forms.Keys.</summary>
    internal static class KeyMap
    {
        public static Keys Map(int scancode, int sym)
        {
            if (sym >= 'a' && sym <= 'z') return Keys.A + (sym - 'a');
            if (sym >= '0' && sym <= '9') return Keys.D0 + (sym - '0');
            if (scancode >= 4 && scancode <= 29) return Keys.A + (scancode - 4);
            if (scancode >= 30 && scancode <= 38) return Keys.D1 + (scancode - 30);
            if (scancode >= 58 && scancode <= 69) return Keys.F1 + (scancode - 58);
            if (scancode >= 104 && scancode <= 115) return Keys.F13 + (scancode - 104);
            if (scancode >= 89 && scancode <= 97) return Keys.NumPad1 + (scancode - 89);
            return scancode switch
            {
                39 => Keys.D0, 40 => Keys.Return, 41 => Keys.Escape, 42 => Keys.Back, 43 => Keys.Tab, 44 => Keys.Space,
                45 => Keys.OemMinus, 46 => Keys.Oemplus, 47 => Keys.OemOpenBrackets, 48 => Keys.OemCloseBrackets, 49 => Keys.OemPipe, 50 => Keys.OemPipe,
                51 => Keys.OemSemicolon, 52 => Keys.OemQuotes, 53 => Keys.Oemtilde, 54 => Keys.Oemcomma, 55 => Keys.OemPeriod, 56 => Keys.OemQuestion,
                57 => Keys.CapsLock, 70 => Keys.PrintScreen, 71 => Keys.Scroll, 72 => Keys.Pause, 73 => Keys.Insert, 74 => Keys.Home, 75 => Keys.PageUp,
                76 => Keys.Delete, 77 => Keys.End, 78 => Keys.PageDown, 79 => Keys.Right, 80 => Keys.Left, 81 => Keys.Down, 82 => Keys.Up,
                83 => Keys.NumLock, 84 => Keys.Divide, 85 => Keys.Multiply, 86 => Keys.Subtract, 87 => Keys.Add, 88 => Keys.Return, 98 => Keys.NumPad0, 99 => Keys.Decimal,
                100 => Keys.OemBackslash, 101 => Keys.Apps,
                224 => Keys.ControlKey, 225 => Keys.ShiftKey, 226 => Keys.Menu, 227 => Keys.LWin, 228 => Keys.ControlKey, 229 => Keys.ShiftKey, 230 => Keys.Menu, 231 => Keys.RWin,
                _ => Keys.None,
            };
        }
    }
}
