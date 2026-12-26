# HARP//MXR

*Formerly MixDock.*

**A two-deck DJ mixer you drive with a game controller.** Mix local music files or live audio from apps like Spotify, YouTube and SoundCloud. Each deck has EQ with kills, a filter and performance effects. A crossfader, Auto Mix and a limiter shape the mix. It runs on Windows, on Linux (the low-power HARP Server box) and the macOS app is in development.

[![CI](https://github.com/arbhlabs/HARP-MXR/actions/workflows/ci.yml/badge.svg)](https://github.com/arbhlabs/HARP-MXR/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/arbhlabs/HARP-MXR)](https://github.com/arbhlabs/HARP-MXR/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

![HARP//MXR console](docs/images/console.png)

## Platform status

| Platform | Status | How you get it |
|---|---|---|
| **Windows 10/11 x64** | Released | ZIP from [Releases](https://github.com/arbhlabs/HARP-MXR/releases/latest) (`HARP-MXR.exe`, includes .NET) |
| **Linux x64** (native, PipeWire) | Preview, runs on HARP Server | `HARP-MXR-<version>-linux-x64.tar.gz` from Releases, or build from source |
| **macOS 14+** (Apple silicon + Intel) | In development, preview | `HARP-MXR-<version>-macos-universal.dmg` from Releases, or build with `macos/scripts/bundle.sh` |

The Windows and Linux builds share one C#/.NET core and have the full feature set below. The macOS app is a separate native Swift/SwiftUI preview: two decks, EQ, filter, hot cues, three effects, Xbox controller and MIDI learn work; Auto Mix, the 29-effect sets, the FX pad, the Spotify card and the new console look are not there yet (see [NEXT.md](NEXT.md)).

## What it does

- **Two decks, files or live apps.** Load tracks from disk or capture a playing app (Spotify, a browser tab, a player). Live capture moves the stream through the deck so you can EQ, filter and crossfade audio you do not own a file of.
- **Hardware-style console.** Moulded key caps, LED-ringed knobs, a tick-marked crossfader, segmented level meters with peak hold, waveforms with playhead glow and backlit pads. HARP slate, orange and amber. Built to stay smooth on a low-power box.
- **29 performance effects in six sets.** Roll, beat roll, stutter, transformer, freeze, echo throw, riser, shimmer, gate/verb, pong, dub, beat jump, slip loop and more. Distance sets the amount; diagonals blend neighbours.
- **Stick FX for a game controller.** One Xbox-compatible pad runs the mixer from the sticks and triggers (right stick plays FX in the chosen direction, left stick moves the crossfader, triggers throw echo and riser).
- **Second controller as a dedicated FX Pad.** The pad recognises the controller by its device ID (the Bluetooth Xbox pad on HARP TV) and gives it its own FX profile. The two pads never change each other's bindings.
- **GameSir G7 Pro as a remote effects pad (Linux).** While HARP//MXR has focus, the GameSir on the TV remote PC streams its pad over the network and becomes the FX pad with nothing to press. Its 6-axis motion adds tilt effects and flick gestures.
- **Auto Mix.** Plans a transition from tempo, key and phrasing: nine styles, MIX NOW for live streams, SKIP for another style, and any fader, EQ, filter or FX you touch is handed to you while the rest keeps automating.
- **Spotify now playing + LIKE (Linux, with HARP Connect).** The current Spotify track, album art, progress and a heart button to like or unlike live in the console.
- **MIDI out (24 ppqn clock and notes) and MIDI in with learn.** Pads can also be triggered over MIDI.
- **Pads, hot cues, loop, sync, tap tempo, library, cue output, track memory.** Settings stay local; no account, no telemetry.

![HARP//MXR on HARP Server, live with a real Spotify track](docs/images/linux-live.png)

*HARP Server build, two live decks and the Spotify card with the LIKE button.*

## Download and install

### Windows

Get the Windows x64 ZIP from [Releases](https://github.com/arbhlabs/HARP-MXR/releases/latest), extract it, then run `HARP-MXR.exe`. Windows 11 x64 supports file decks and live app capture. Windows 10 x64 version 2004 or later can use file decks; per-app loopback needs Windows 11 (build 20348 or newer) for live decks.

### Linux (native, PipeWire)

Preview build. It needs PipeWire (`pw-cat`, `pw-dump`, `pw-metadata`), `ffmpeg` and `libSDL2`. Download `HARP-MXR-<version>-linux-x64.tar.gz` from Releases, verify the `.sha256`, unpack it and run `./harp-mxr`. On HARP Server the TV tile `mixer` starts it with `linux/server/launch`, and `linux/server/stage.sh <version>` builds, packs and stages a new version from a PC. Details: [LINUX-PORT-NOTES.md](LINUX-PORT-NOTES.md), [LINUX-FEATURE-PARITY.md](LINUX-FEATURE-PARITY.md).

### macOS (preview, in development)

Download `HARP-MXR-<version>-macos-universal.dmg` from Releases, drag the app into Applications and follow the first-open steps in `macos/packaging/FIRST-OPEN.txt` (the app is ad-hoc signed, not notarized: macOS asks once for "Open Anyway"). This is the Swift/SwiftUI preview: two decks from files or live apps (macOS 14.4+ for app capture), 3-band EQ with kills, filter, gain, tempo, loop, four hot cues, SPACE/ECHO/REVERB effects, crossfader, Sync and Tap BPM, beat grids and live BPM detection, Xbox controller with Shift layer, MIDI learn for USB DJ controllers. Not yet: Auto Mix, the 29-effect sets, Stick FX profiles, the FX pad, the Spotify card, the GameSir remote pad and motion, the new console look.

Build it locally on a Mac (macOS 14+, Xcode 16): `cd macos && bash scripts/bundle.sh` → `macos/dist/MixDock.dmg`. GitHub Actions builds the same DMG for every release (`release.yml`, macOS runner).

## How to use

1. **Pick a source for each deck.** Press **LOAD A / LOAD B** (or drag a file onto a deck) for local files, or start music in an app and pick it under **SOURCE** for a live deck. To use two browser tabs as separate sources on Windows, open one **BROWSER** window per deck.
2. **Mix.** Crossfader in the middle, per-deck TRIM, HIGH/MID/LOW with KILL, a filter, and the master section. **KILL AUDIO** cuts everything at once.
3. **Play effects.** Move the right stick (or click the FX pad grid) to play the effect in that direction. L3/R3 change the set. Hold Shift (View, or LB+RB) for the second layer.
4. **Let Auto Mix drive.** With a source on both decks, switch on **Auto Mix**; the card shows the planned style and countdown. **MIX NOW** starts the next transition, **SKIP** asks for another style. For a live stream with no known end, press **MIX NOW**.
5. **Like what Spotify is playing (HARP Connect).** The Spotify card sits at the bottom of the console. Click the heart to like or unlike the current track. From a script: `harp-mxr --ctl like` (or `like on`, `like off`).

### Live decks

- **Look-ahead:** live decks play 10 seconds behind capture by default (0–30 s in **Settings**). Use 0 when following a browser video.
- **Pause:** Shift+Menu pauses the focus deck. Live playback is buffered in memory; the source is paused through the OS media session when it can be. Ctrl+Alt+Shift+Space pauses or resumes both decks.
- **YouTube and SoundCloud** play in a browser tab or the TV player; pick that stream under **SOURCE** and it becomes a live deck, same as Spotify.

### Auto Mix

Auto Mix uses detected or analyzed tempo, key and phrasing to choose a transition. The nine styles: bass swap, filter blend, echo out, drop swap, double drop, loop roll, tempo ramp, power-down and breakdown entry. Moving a fader, EQ, filter or FX during a transition gives you control of that setting while automation continues on the others. In the Auto Mix menu, **Pick next track from library** suggests a next track by tempo, key and energy arc.

### Controllers

Fresh installs start on **Stick FX**. Use **PROFILE** to switch layouts, **MAP PAD** to remap inputs, or **PAD** (Shift+F1) to see the active bindings. Hold **View** or LB+RB for Shift.

| Input | Stick FX |
|---|---|
| Left stick up/down | Move the crossfader. Hold Shift for a spring filter. |
| Left stick left/right | Play one of the set's two side effects. |
| Right stick | Play the effect in that direction. Distance sets the amount and diagonals blend neighbouring effects. |
| L3 / R3 | Previous / next FX set. Shift+R3 clears FX. |
| A / B / X / Y | Bass cut / slip loop / 1/4-beat roll / 1/8-beat roll. With Shift, play pads 1–4. |
| LT / RT | Echo throw / beat roll. With Shift, time bend / reverse. |
| LB / RB | Focus deck A / B. |
| D-pad left/right | Move the crossfader toward A / B. |
| Menu | Sync the focus deck. Shift+Menu pauses or resumes it. |

A second controller runs the **FX Pad** profile (left stick = set pad, right stick = next set, A/B/X/Y = stutter/transformer/freeze, triggers = echo/riser, D-pad = set and target). See [controller setup](windows/docs/CONTROLLERS.md) and the [effect sets and pad mappings](windows/docs/MAPPINGS.md). The **GameSir G7 Pro** profile uses its back paddles when Windows exposes them.

**GameSir G7 Pro over the HARP TV link (Linux):** when HARP//MXR has focus, the PC bridge (`Tools/harp-gamepad`) streams the pad to the Server and it becomes the FX pad. Tilt the pad for side FX, riser and echo throw; flick it left/right for the previous/next FX set, up for the next target, down for FX clear, forward/back for echo and reverse pulses. A controller gyro cannot sense position, so left/right/up/down/forward/back are flicks. Motion needs the GameSir in XInput/USB mode (the bridge reads the vendor HID reports; no motion over Bluetooth).

## Local data and privacy

Windows: settings live in `%APPDATA%\HARP-MXR`, logs and waveform memory in `%LOCALAPPDATA%\HARP-MXR`. Linux: `$XDG_CONFIG_HOME/HARP-MXR` and `$XDG_DATA_HOME/HARP-MXR`. **Remember tracks** (on by default) stores waveform peaks, fingerprints and analysis of live decks locally to recognise them again; turn it off in **Settings**, use **Forget this track** or **Clear cache**. Sample pads are saved in the settings folder. There is no account and no telemetry.

## Build from source

Use the .NET 9 SDK.

```powershell
# Windows app + shared tests
dotnet build windows/src/MixDock/MixDock.csproj -c Release
dotnet run --project windows/tests/MixDock.DspTests/MixDock.DspTests.csproj -c Release
dotnet run --project windows/tests/MixDock.GamepadTests/MixDock.GamepadTests.csproj -c Release
# suites: Dsp, Gamepad, Waveform, Pad, Sync, Routing, AudioTiming, Remote
```

```bash
# Linux app (linux-x64, self-contained)
dotnet build linux/HarpMxr.Linux.csproj -c Release
dotnet publish linux/HarpMxr.Linux.csproj -c Release -r linux-x64 --self-contained true -o out/linux
```

```bash
# macOS app (Swift 5.9, macOS 14+)
cd macos && swift test && bash scripts/bundle.sh
```

GitHub Actions: `ci.yml` runs the tests and builds on every push; `release.yml` builds all three platforms and attaches them to a GitHub Release when the version changes (or on a `v*` tag). Design notes: [linux port notes](LINUX-PORT-NOTES.md), [architecture](windows/docs/ARCHITECTURE.md), [audio routing](windows/docs/AUDIO_ROUTING.md), [open items](NEXT.md).

## License

HARP//MXR is available under the [MIT license](LICENSE). See the [third-party notices](windows/THIRD-PARTY-NOTICES.md) and the [contribution guide](CONTRIBUTING.md).

By using or redistributing the Windows binaries, you agree to the applicable [Microsoft .NET Library License](https://dotnet.microsoft.com/en-us/dotnet_library_license.htm) and [Windows SDK License](https://learn.microsoft.com/en-us/legal/windows-sdk/license) for the bundled Microsoft components.
