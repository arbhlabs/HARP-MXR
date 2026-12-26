# HARP//MXR: what is left (2026-12-27)

Current state: Windows 1.5.0 is the released build; the Linux native port is 1.5.5-linux1 on HARP Server (branch `feat/linux-native`, not merged to `main`); the macOS app is a Swift preview. Everything below is open; nothing here blocks rollback (`~/harp-hdmi/ROLLBACK-155.sh` on the Server).

## Release and repo

1. **Merge `feat/linux-native` to `main`.** The GitHub landing page still shows `main` (Windows-only README, old CI). `feat/linux-native` has the Linux build, the 1.5.3-1.5.5 features (audio fixes, GameSir remote pad, console look, Spotify card + LIKE, GameSir motion), the new README and the three-platform workflows. Check `release.yml`: once merged, the next release builds Windows + Linux + macOS. Tests on the branch: DspTests 522, GamepadTests 262; Linux e2e 20/20; Windows build OK.
2. **Versions are not aligned.** `windows/src/MixDock/MixDock.csproj` says 1.5.0, `linux/HarpMxr.Linux.csproj` says 1.5.5, macOS uses `VERSION` (default 1.0.0). `release.yml` takes the version from the Windows project and passes it to all three; bump the Windows version to 1.5.5 (or bump all three) when releasing so the assets match the code.
3. **GitHub repo polish (in the web UI, not in git):** set the About description ("Two-deck DJ mixer you drive with a game controller. Windows, Linux, macOS."), topics (dj, mixer, gamepad, spotify, linux, windows, macOS), and confirm Releases show the three assets. Refresh the screenshots in `docs/images/` after the next look round.
4. **macOS release build is unproven.** `release.yml` runs `macos/scripts/bundle.sh` on a macos-15 runner and attaches `HARP-MXR-<version>-macos-universal.dmg`; the script (universal `swift build`, icon, ad-hoc codesign, `hdiutil`) has not been run on a GitHub runner yet. Run the workflow by hand (`workflow_dispatch`) once to confirm. The DMG is ad-hoc signed, not notarized.
5. **Windows release does not contain 1.5.3-1.5.5 yet** (version 1.5.0). The shared code builds and the Windows tests pass on the branch; only the release bump is missing.

## macOS (Swift preview) to parity

The Swift package in `macos/` (SwiftUI, AVAudioEngine, CoreMIDI, GameController) has: two decks from files or live app capture (macOS 14.4+), 3-band EQ with kills, filter, gain, tempo, loop, four hot cues, SPACE/ECHO/REVERB effects, crossfader, master, Sync and Tap BPM, beat grids, live BPM detection, Xbox controller with Shift layer, MIDI learn, tests (`swift test`).

Missing for parity with Windows/Linux:

- Auto Mix (transition planner, nine styles, MIX NOW/SKIP, takeover).
- The 29-effect sets and Stick FX / FX Pad controller profiles, GameSir paddles.
- Spotify now playing + LIKE (needs a HARP Connect equivalent on macOS; none exists yet).
- GameSir remote pad + motion, Live TV/TV-tile integration.
- The 1.5.5 console look (key caps, LED knobs, meters, backlit pads); the Swift UI is still the older flat style.
- Renaming leftovers: the header text says "MIXDOCK" (`Views.swift`), `Info.plist` `CFBundleName` is MixDock, `bundle.sh` builds `MixDock.app`/`MixDock.dmg` (the release workflow renames only the DMG), bundle id `com.arbhlabs.mixdock`.

## Auto Mix quality

Today: nine transition styles, planner and director unit tests (`SyncTests`), MIX NOW, SKIP, per-control takeover during a transition, "pick next track from library" suggestion. A render check exists in `AutoMixRenderChecks` (not run on Linux, see below).

Open:

- **Beat-synced transitions on live decks.** Live streams have no known track end; Auto Mix relies on MIX NOW or on a detected tempo grid. Track-end prediction from a known source would make hands-free mixing possible: Spotify's `/spotify/now` gives `pos_ms`, `dur_ms` and `state`, so HARP Connect + MXR could schedule Auto Mix ahead of the end of a Spotify track.
- **Up next.** HARP Connect `GET /spotify/queue` returns the queue; show the next track in the Spotify card. **Not possible:** loading Spotify's next track as a separate source on Deck 2. Spotify plays one stream per account/device; the next track arrives inside the same stream. A second deck needs a second source: a local file, or YouTube / SoundCloud in a browser tab or the TV player (live deck).
- **Next-track detection for live streams** (when a live deck's track changes, update track memory, BPM and the planned transition).
- **YouTube / SoundCloud as live decks** need a real check on HARP Server (one browser tab per deck, stream naming, MPRIS/player pause).
- Auto Mix render checks and the remaining suites (AudioTiming, Routing, Waveform, Remote) have not run on Linux.

## Linux leftovers

- **Look:** LibraryView / track list, the jog/XY pad area, the top-bar labels and the deck focus ring still use the old flat style (1.5.5 restyled the other controls).
- **GameSir motion on the real pad:** unverified. Needs the GameSir out of GameSir app mode (XInput/USB mode exposes the vendor HID reports; check `Tools/harp-gamepad/status.json` → `gyro`). Axis signs may need flipping after the first test. `HARP_GAMESIR_GYRO_HB=1` allows the keep-alive report if frames do not stream.
- **Spotify LIKE button:** shown working in the e2e screenshot; an actual like click has not been tested against the real Spotify account.
- **TV right half:** at 960 px wide the console is drawn small; `echo full > ~/.config/HARP-MXR/tv-layout` opens it maximised, or build a narrow layout.
- **Comfort items:** `harp-mxr --ctl like|status` exists; no desktop installer or autostart; cue output needs a second audio sink.
- **Test coverage:** Linux platform layer has no own test project; the 1.5.4+ remote pad code is covered by GamepadTests (`GyroChecks`, `RemotePadRoles`), not by a Linux runtime test of the socket beyond the manual probe.
