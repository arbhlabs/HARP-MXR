# HARP//MXR Linux port notes

Branch `feat/linux-native`. Target: HARP Server (Debian 13 x86_64, labwc Wayland, PipeWire 1.4.2), built on a PC as a
self-contained linux-x64 publish. Never built on the Server.

## Decisions

| Topic | Decision | Reason |
|---|---|---|
| Code sharing | `linux/HarpMxr.Linux.csproj` LINKS every file under `windows/src/MixDock`. Nothing is copied. | One DSP, one Auto Mix, one UI logic. A fix on Windows is a fix on Linux. |
| UI toolkit | Own compat layer `linux/compat`: the subset of `System.Windows.Forms` and `System.Drawing` the app uses, drawn with SkiaSharp into an SDL2 window. Not Avalonia. | The Windows UI is ~420 KB of owner-drawn GDI+ controls on a fixed 1366x768 canvas with one scale (`DjLayout`, `UiMetrics`). A shim keeps every control, layout rule and paint routine shared, so the look is identical by construction; an Avalonia rewrite would fork all of it. Measured surface: about 15 control types plus `Graphics`. |
| Wayland | SDL2 native Wayland backend (`SDL_VIDEODRIVER=wayland`, falls back to x11). | The Server already has `libsdl2-2.0-0` 2.32.4. labwc 0.8.3 also runs lazy Xwayland (`/tmp/.X11-unix/X0` exists), so X11 is a working fallback, but native Wayland needs no Xwayland process (saves RAM on a 7 GB box). Avalonia 11 has no stable Wayland backend and would have forced Xwayland. |
| Audio out | `pw-cat --playback --target <sink>` fed raw float32 on stdin. | Present on the Server; no native binding to maintain; latency is set with `--latency`. |
| Live decks | Per deck a virtual sink: `pw-cat --record -P '{ media.class=Audio/Sink node.name=harp_mxr_deck_a }'`, then the picked stream is moved onto it with `pw-metadata -n default <stream id> target.object harp_mxr_deck_a`. Release = move it back. | Proven on the Server 2026-11-30 with a private tone: stream re-linked from sink A to sink B within 2.5 s, captured peak 0.30, nothing reached the TV. This is the Linux equivalent of WASAPI process loopback + AppRedirect: the source stops playing directly and is only heard through the mixer. Chrome gives one stream per sounding tab, so each tab is its own pickable source. |
| Decode | `ffmpeg` subprocess to float32 44.1 kHz stereo (ffmpeg 7 is installed on the Server). | Replaces Media Foundation. |
| Pause source | MPRIS over D-Bus (`org.mpris.MediaPlayer2.Player`). | Replaces SMTC. |
| Controller | SDL2 GameController (same library as the window). | Replaces XInput; standard Xbox mapping, hotplug. |
| MIDI | ALSA sequencer (`libasound.so.2`) virtual port. | Replaces winmm / teVirtualMIDI. |
| Paths | `$XDG_CONFIG_HOME/HARP-MXR` (settings), `$XDG_DATA_HOME/HARP-MXR` (logs, waveform memory). | Replaces %APPDATA% / %LOCALAPPDATA%. |
| Global pause | `harp-mxr --ctl pause-all` (Unix socket in `$XDG_RUNTIME_DIR/harp-mxr.sock`) bound to a labwc keybind. | Wayland has no global hotkey API for clients. |
| Fonts | Geist + Geist Mono (OFL) shipped next to the binary. | `Ui/Theme.cs` already prefers Geist; the Server only has DejaVu. |

## Layout of `linux/`
- `HarpMxr.Linux.csproj`: links the Windows sources, defines `LINUX`.
- `compat/`: WinForms + GDI+ subset, SDL2 host. `compat/compat.props` holds its packages.
- `platform/`: Linux replacements. `platform/platform.props` lists the Windows files it replaces (`Compile Remove`).
- `app/`: entry glue.

## Rules for shared files
- A Windows-only file is replaced whole (same type names) from `linux/platform`, and removed from the Linux compile in `platform.props`.
- A mixed file gets the smallest possible `#if LINUX` / `#if !LINUX` block. The Windows build and its test suites must stay green.

## What the first run on HARP Server taught (2026-11-30)
- **SDL 2 on Wayland shows a window surface through an OpenGL renderer.** There is no shared-memory path, so on a compositor without a GPU (the private test compositor) presenting runs on llvmpipe and costs more than painting. Three rules follow, all in `linux/compat/Host`: rows whose pixels did not change are not copied or presented (`SdlHost.Present`); for 700 ms after a resize every frame goes out in full and the renderer viewport is asked for again (the first frame after a maximise sat 170 px too high: the viewport was computed from the old drawable height); the frame rate is capped at 30 fps (`HARP_MXR_FPS`).
- **Dirty rectangles stay separate** (up to 40). One union rectangle around a meter, a jog wheel and a label repainted the whole window: 14 ms per frame instead of 2.4 ms.
- **Every control gets `HandleCreated`,** not only the form. The waveform strips start their timer there.
- **Never pump SDL events from a second thread.** The pad reader calls `SDL_JoystickUpdate` only; `SDL_PumpEvents` from the pad thread raced the Wayland event loop on the UI thread (no pad found, one segfault).
- **The Wayland app id comes from `getenv`,** which `Environment.SetEnvironmentVariable` does not reach: `setenv` through libc before `SDL_Init` (`SDL_VIDEO_WAYLAND_WMCLASS`).
- **ffmpeg upmixes mono 3 dB down;** a mono file gets `pan=stereo|c0=c0|c1=c0` so it plays at the level Windows gives it.
- **A crash leaves the stream linked nowhere or on the default output,** with our `target.object` still set. `RestorePlanner.Plan` sends it back unless it already plays on some other sink.
- **The TV tile waits 45 s for a new window on every press.** A second start with `--notice` shows a 2 s "already open" window with the same app id and leaves the running mixer alone.
- **Debug switches:** `HARP_MXR_UISTATS=1` (frames, paint and present time, who invalidates), `HARP_MXR_DUMP=file.png` (the painted bitmap, to tell a paint fault from a present fault), `HARP_MXR_BENCH=N`.
- **Server scripts** (`linux/server`): `stage.sh` (PC: publish, package, copy, unpack a test copy), `e2e.sh`, `crash-test.sh`, `50-harp-mxr.sh` (install job; do not run `run-pending.sh` by hand, the Server's `harp-pending.service` picks the job up), `launch`, `vpad.py`.
