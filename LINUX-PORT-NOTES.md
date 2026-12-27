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

## 1.5.3 audio on the TV (2026-12-26): no hiccups, no colour on a plain stream
Aaron, after the Spotify "Harp Mixer" button took over the stream: hiccups and worse sound than the direct stream. Log from the live session:
`underruns A=1 -> 7 -> 9 -> 11` in 50 s with `buffered A` 22-56 ms (a busy box: load 8-10 on 4 cores, jellyfin + detector + track analysis).
- **Live-deck cushion.** With `LookAheadSec [0,0]` a live app deck started after only 40 ms buffered (`DeckReader` start gate) and never
  built more; a late capture ran the ring dry. Forward-only (live) decks now start behind the full latency target (120 ms), also after an
  underrun. File decks and the other tests keep the 40 ms start. Check: DspTests `live deck with look-ahead 0 starts behind the 120 ms cushion`.
- **Capture buffer.** The deck sink's pw-cat record runs with `--latency 50ms` (was 20 ms): its graph buffer absorbs a late record client.
- **Real-time audio path.** homeadmin has rtprio 95 (limits.d 30-harp-rtprio.conf): the pw-cat children run under `chrt -f 20` and the capture /
  output threads call `sched_setscheduler(SCHED_FIFO)` themselves (`Realtime` in linux/platform/Core/ChildProcesses.cs). Best effort:
  `Realtime.Probe()` runs `chrt -f 20 true` once; without permission everything stays SCHED_OTHER as before.
- **Master soft clip.** `MasterMixer` used `0.944*tanh(x/0.944)` on every sample: with trim 0.85 and a centred crossfader a plain stream came out
  ~-4 dB quieter and peaks were saturated (audible). Now `SoftClip` is sample-exact below the 0.80 knee and only eases peaks into the 0.944
  ceiling (slope 1 at the knee). Check: DspTests `master, crossfader on deck A, trim 1: deck audio comes out sample-exact below the knee`,
  selftest `[master] soft clip`.
- **Spotify button.** `mixer_open` (harp-connect.py) puts the crossfader on deck A (`ctl crossfader 0`) when it starts Spotify on deck A and
  deck B is empty, so the stream plays at the deck's full level instead of -3 dB at centre.
## 1.5.4 the TV remote pad (2026-12-26)

The GameSir G7 Pro on the Legion Go drives HARP TV through the PC bridge and `harp_remote.py`. While HARP//MXR is the focused window the
same pad now becomes MXR's controller 2 (the FX pad) with nothing to press; the Bluetooth Xbox pad stays the FX pad whenever the remote
lets go, and while the remote is present the Xbox pad takes the mixer role.

- **`harp_remote.py`** (`/opt/harp-remote/harp_remote.py`, mirror `server/remote/harp_remote.py`): `pad_front()` returns `"mixer"` when
  `app_id:com.arbhlabs.harpmxr` has the focus, so no TV keys are sent. `/v1/pad {"state": [buttons, lt, rt, lx, ly, rx, ry]}` is forwarded
  as the 16-byte `HM` datagram (same layout as the old GameSir UDP link) to `/run/user/1000/harp-mxr-pad.sock`; frames are dropped as soon as
  another front is in front. `_front` reports `"mixer"` too.
- **PC bridge** (`Tools/harp-gamepad/harp_gamepad.py`): probes `/v1/pad {"button": "_front"}` every 0.75 s. While the front is `"mixer"` it
  streams the pad at 30 Hz (7 Hz heartbeat when still) and `Mapper.auto_mix` stops TV keys and cursor. View + L3 (old UDP mixer link) is
  unchanged. The socket is shared with the pad loop under one lock.
- **MXR** (`linux/platform/Sdl/RemotePad.cs`, SDL slot 4): a background thread reads the Unix datagram socket; no frame for 400 ms = pad
  gone. `Gamepad.SlotCount` is 5; the remote slot is probed every tick. While it is connected it is `PadRole.FxPad` and another connected
  pad becomes the mixer; when it lets go the remaining pads get their identity roles back (FxPadSolo: the Xbox pad is the FX pad again).
  `ctl status` lists it under `controller.pads` with `"remote": true` (`"remote": false` for SDL pads). The socket path follows the node
  prefix (`harp-mxr-pad.sock` for the default prefix, `<prefix>-pad.sock` for a test instance). Check: GamepadTests `remote pad arrives`,
  `remote pad lets go`, `remote pad alone`.
## 1.5.5 console look, Spotify Like, GameSir motion (2026-12-27)

- **Look.** The console is restyled from flat pills to a hardware feel, inside the HARP palette (dark slate, orange, amber; no purple, no neon):
  moulded key caps with accent skirts and lit LEDs (`Theme.StudioButton`), raised gradient cards, domed knobs with bezel dish + tick ring +
  LED value arc (`Knob.Face`), tick-ladder crossfader with gradient travel, segmented LED meters with peak-hold block (`LevelMeter`),
  richer waveform strips with playhead halo and A/B badges, backlit pads and gradient overlays, gradient info cards. Paint code caches
  gradients/brushes so the low-power box stays fast. Not yet restyled: LibraryView, DjLayout JogView/XyPad, top-bar labels, deck focus ring.
- **Spotify now playing + LIKE.** `Spotify/SpotifyNow.cs` (parser), `Spotify/SpotifyBridge.cs` (long-polls HARP Connect `GET /spotify/now?v=N`
  on `HARP_CONNECT_API` or `127.0.0.1:8823` with `X-Harp: 1`; `POST /spotify/cmd {"do":"like","on":...}`; art cached in the temp dir; silent
  when HARP Connect is absent), `Ui/NowPlayingCard.cs` (art, title, artist, progress, LIKE heart button; hidden when nothing plays),
  `MainForm.Spotify.cs` (wiring, click → like, toast). `like [on|off]` ctl command; `ctl status` has `spotify {reachable, state, title, liked}`.
- **GameSir motion (6-axis).** The GameSir G7 Pro sends its IMU in the vendor HID collection (`0x10`/`0x12` report, DualShock-4 scales).
  `MotionFx.cs`: `RemotePacket.TryParse` accepts the 16-byte v1 `HM` frame and a 28-byte v2 frame (7 pad fields + 6 int16 roll/pitch/yaw +
  accel x/y/z), plus `HQ`; `GyroFx` tilts (roll/pitch from gravity, rest pose learned, deadzone) and flick gestures (accel spike, cooldown).
  `RemotePad.cs`/`Gamepad.cs` expose `ReadMotion`; `MainForm.Gyro.cs` maps roll = side FX, lean forward = riser, lean back = echo throw,
  flick left/right = prev/next set, flick up = next target, flick down = FX clear, flick forward = echo-throw pulse, flick back = reverse
  pulse. `AppConfig.GyroFx` (default on; only acts when v2 motion frames arrive). Real position (left/right/up/down/forward/back) is not
  measurable by a controller IMU; those are flick gestures. PC bridge (`harp_gamepad.py`): 60 Hz state stream (was 30), optional
  `GyroHid` reader (pure ctypes, read-only, vendor usage page ≥ 0xFF00; `HARP_GAMESIR_GYRO_HB=1` allows the keep-alive), `status.json`
  gets `gyro`. `harp_remote.py` accepts 7 or 13 state values and forwards v2 when 13 arrive.
- **FX latency:** stick/FX-pad effects run at the output stage (`MasterMixer` after the look-ahead), so controller FX are instant; the link
  is the only delay (60 Hz stream, tailscale round trip, 16 ms pad timer).
## 1.5.6 unity deck trim, macOS look, release 1.5.6 (2026-12-27)

- **Same level in and out of the mixer.** Each deck started at 85 % trim (−1.4 dB: `DeckParameters.Trim`, `DeckDsp._smoothGain`), so opening HARP//MXR on
  Spotify was audibly quieter than Spotify straight into the TV equalizer. Defaults are now 1.0 / 100 % (`DeckDsp.cs`, `DeckPanel.cs` Trim `ResetValue=100`,
  `AppConfig.DeckState.Trim = 100`); ConfigVersion 9 migration turns a saved 85 % into 100 %. `MainForm.UiCheck` trim key check compares against .995.
  Master default stays 100 %, the mixer output already goes to `harp_eq` (`mixer_open`), crossfader on A when deck B is empty (1.5.3).
- **macOS look** (`macos/Sources/MixDockApp/Skin.swift`, `Views.swift`): native SwiftUI materials, Canvas knobs/meters/faders, HARP//MXR branding,
  `HARP MXR.app` + `HARP-MXR.dmg`; releases now default to 1.5.6.
- Release 1.5.6: Windows ZIP, Linux tar.gz, macOS universal DMG. Tests: Dsp 528, Gamepad 262, Pad 450, Sync 72, Routing 66, AudioTiming 23, Remote 22,
  Waveform 91; macOS `swift test` 24.
## 1.5.7 intuitivity: stick filter bound + loudness hold (2026-12-27)

- **Stick filter edge.** Full stick push on the filter (`Focus.Filter`) now maps to ±0.72 of the knob range (`Gamepad.StickFilterMax`, passed to
  `Gamepad.FilterCurve(..., maxDepth)` from `MainForm.Pad.cs`): low-pass ~650 Hz, high-pass ~1.2 kHz. The knob/mouse path and Auto Mix sweeps keep
  the full range (180 Hz end stop). A soft make-up gain follows the stick's spring only (`Gamepad.FilterMakeupDb` +4 dB low-pass / +2 dB high-pass at
  the bound → `DeckPanel.FilterMakeupDb` → `DeckParameters.FilterMakeupDb` → `DeckDsp` glides it at the filter's 10 ms step), so a sweep changes
  tone, not volume. Tests: Gamepad 266, Dsp 530, Pad 450, Sync 72, Routing 66, AudioTiming 23, Remote 22, Waveform 91. Skill: `intuitivity`
  (`~/.agents/skills/intuitivity`, copy in `~/.claude/skills/intuitivity`).

## 1.5.8 console look: library, focus ring, wordmark (2026-12-27)

- **Track library** (`windows/src/MixDock/Ui/LibraryView.cs`, shared by Windows and Linux): gradient column header with a top highlight and bottom hairline,
  framed rows with a separator line, an accent bar on the left of every track (bright `Theme.Cyan`/`Theme.Amber` by deck when selected), accent-tinted
  selected row, muted metadata until selected, search box on the idle slate.
- **Deck focus ring** (`MainForm.Feedback.cs` `PaintFocusRing`): a translucent backlight halo outside the crisp accent line plus an inner white hairline.
- **Top-bar wordmark**: `BrandMark` (`Ui/DjLayout.cs`) paints HARP//MXR at the console scale with the `//` in amber; replaces the flat header label.
- Version 1.5.8 (Windows, Linux csproj, macOS bundle.sh). Windows build clean, Linux self-contained build clean, PadTests 450, ShotTests pass. Not yet seen on the TV.
