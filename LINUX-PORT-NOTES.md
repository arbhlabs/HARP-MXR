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
