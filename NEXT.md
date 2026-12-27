# HARP//MXR: what is left (2026-12-27)

Current state: `main` is the source of truth for Windows, Linux and macOS (1.5.8). GitHub release `v1.5.8` carries the Windows ZIP, the Linux tar.gz and the macOS DMG (built by `.github/workflows/release.yml`). HARP Server runs `1.5.8-linux1` under `/opt/harp-mxr/current` (deployed 2026-12-27, guards 10 PASS, e2e 20 PASS; backup `~/harp-hdmi/backup-158`); the Server-side parts (TV equalizer, cue finder, GameSir cue pad, idle visualizer) live in `~/harp-hdmi` and are not in this repo. Rollback on the Server: `~/harp-hdmi/ROLLBACK-156.sh`.

## Fixed on 1.5.8 (this round)

- **Console look, last flat parts.** The track library is restyled to the 1.5.5 hardware finish (`Ui/LibraryView.cs`): gradient header strip with hairline bevel, framed rows with a bottom separator, an accent bar beside every track (bright on the selected row) and an accent-tinted selected row (cyan deck A / amber deck B); metadata reads muted until the track is selected. The deck focus ring (`MainForm.Feedback.cs` `PaintFocusRing`) is now a soft backlight halo behind the crisp line plus an inner white hairline. The top-bar wordmark is a painted `BrandMark` (`Ui/DjLayout.cs`) with the `//` in amber. Builds on Windows and Linux (linux publish check); PadTests 450, ShotTests pass; not seen on the TV or on a HiDPI screen.

## Fixed on 1.5.7

- **Intuitivity: stick filter edge + loudness hold.** Full stick push on the filter now reaches ±0.72 of the knob range (low-pass ~650 Hz, high-pass ~1.2 kHz; the knob/mouse end stop stays the near-kill at 180 Hz) and a soft make-up gain follows the stick's spring (+4 dB low-pass, +2 dB high-pass) so the sweep changes tone, not volume. Code: `Gamepad.StickFilterMax`, `Gamepad.FilterMakeupDb`, `DeckParameters.FilterMakeupDb` in `DeckDsp`, `DeckPanel.FilterMakeupDb`, `MainForm.Pad.cs` (`ApplyFilter`, `ProcessAxes`). Tests: Gamepad 266, Dsp 530 (new: bounded edge, make-up dB, edge vs end stop). Not yet heard on the TV. Design law in the skill `.agents/skills/intuitivity` (copy `.claude/skills/intuitivity`).

## Fixed on 1.5.6

- **Same level in and out of HARP//MXR.** Opening the mixer on Spotify made the music slightly quieter because every deck started at 85 % trim (−1.4 dB). Defaults are now unity (100 %: `DeckDsp`, `DeckPanel`, `AppConfig`), and a config migration (ConfigVersion 9) moves a saved 85 % to 100 %. Master stays 100 %, the crossfader goes to deck A when deck B is empty, the soft clip is transparent below 0.80 (−1.9 dBFS), and the mixer output goes into the TV equalizer (`harp_eq`) like Spotify does. Not measured with a meter on the Server.
- **Boot order.** After a reboot `filter-chain.service` (user unit) exited before PipeWire was ready and stayed down, which removed `harp_eq`; the Spotify speaker then started on `harp_hdmi` and bypassed the equalizer. Fix on the Server: user drop-in `filter-chain.service.d/10-harp-restart.conf` (`Restart=always`, `RestartSec=3`, starts after wireplumber/pulse) and `speaker-run.sh` waits up to 10 s for `harp_eq` before choosing a sink. Not yet proven by a real reboot.
- **macOS look.** The Swift app has the HARP//MXR skin (native SwiftUI materials, Canvas knobs/meters/faders, warm palette), the HARP//MXR name, and builds `HARP MXR.app` / `HARP-MXR.dmg`. It compiles and `swift test` passes (24 tests) on a macOS runner; it has not been seen on a Mac.
- **TV Spotify (Server).** Cues record the live app stream again (no mic fallback; 6 cues appear about 10–15 s after a track starts); Stop button in the controls (`sp_cmd` `stop` = pause + seek 0); cue points show their GameSir button (X, Y, LB, RB, L3, R3); idle visualizer after 45 s with no input while Spotify plays (`harp-visualizer.service`, `harp_vis`, `HarpVisualizer.qml`); equalizer presets with lower preamp peaks and a v2 Tune (22 tones, room target, ±5 dB limits).

## Release and repo

1. **macOS DMG is ad-hoc signed, not notarized.** Gatekeeper needs right-click → Open (see `macos/packaging/FIRST-OPEN.txt`). Notarization needs an Apple Developer ID.
2. **macOS look is unseen on real hardware.** Check on a Mac: window materials, knob/meter Canvas scaling on Retina, font sizes, `HARP MXR.app` dock name/icon, DMG layout.
3. **GitHub repo polish (web UI):** About description and topics (dj, mixer, gamepad, spotify, linux, windows, macos); refresh `docs/images/` after the next look round.
4. **Branch `feat/linux-native`** is merged into `main` and can be deleted; `feat/macos-look` too.

## TV Spotify leftovers (Server)

- **Stale stream after a song change** ("old song kept playing"): not reproduced and not root-caused. One suspect was the boot-order problem above (speaker on `harp_hdmi` without `harp_eq`); watch for it again and capture `journalctl -u harp-connect -u harp-tv` + PipeWire links at the moment it happens.
- **Equalizer sound:** new curves and Tune are covered by offline tests only (`test_eq_tune.py`, `tv-eq`, `tv-apps-on-eq`); listen on the TV with music and pick a preset or run Tune, then judge the bass and loudness.
- **Visualizer:** verified with screenshots on HDMI-A-1, hides on key press, qml6 45–57 % of one core at 30 fps (poll now 25 fps, not re-measured). No `check.sh` guard yet. Idle timeout can be changed with `POST 127.0.0.1:8840/cfg {"idle_s":N}` (default 45).
- **GameSir cue buttons on the real pad:** untested with the GameSir in app mode; the mapping is in `/opt/harp-remote/harp_remote.py` (`PAD["spotify"]`). The Stop button was not clicked live.

## macOS (Swift) to parity

Has: two decks from files or live app capture (macOS 14.4+), 3-band EQ with kills, filter, gain, tempo, loop, four hot cues, SPACE/ECHO/REVERB effects, crossfader, master, Sync and Tap BPM, beat grids, live BPM detection, Xbox controller with Shift layer, MIDI learn, tests (`swift test`).

Missing for parity with Windows/Linux:

- Auto Mix (transition planner, nine styles, MIX NOW/SKIP, takeover).
- The 29-effect sets and Stick FX / FX Pad controller profiles, GameSir paddles.
- Spotify now playing + LIKE (needs a HARP Connect equivalent on macOS; none exists yet).
- GameSir remote pad + motion, Live TV/TV-tile integration.
- Bundle id is still `com.arbhlabs.mixdock`.

## Auto Mix quality

Today: nine transition styles, planner and director unit tests (`SyncTests`), MIX NOW, SKIP, per-control takeover during a transition, "pick next track from library" suggestion. A render check exists in `AutoMixRenderChecks` (not run on Linux).

Open:

- **Beat-synced transitions on live decks.** Live streams have no known track end; Auto Mix relies on MIX NOW or on a detected tempo grid. Track-end prediction from a known source would make hands-free mixing possible: Spotify's `/spotify/now` gives `pos_ms`, `dur_ms` and `state`, so HARP Connect + MXR could schedule Auto Mix ahead of the end of a Spotify track.
- **Up next.** HARP Connect `GET /spotify/queue` returns the queue; the Spotify card shows UP NEXT. **Not possible:** loading Spotify's next track as a separate source on Deck 2. Spotify plays one stream per account/device; the next track arrives inside the same stream. A second deck needs a second source: a local file, or YouTube / SoundCloud in a browser tab or the TV player (live deck).
- **Next-track detection for live streams** (when a live deck's track changes, update track memory, BPM and the planned transition).
- **YouTube / SoundCloud as live decks** need a real check on HARP Server (one browser tab per deck, stream naming, MPRIS/player pause).
- Auto Mix render checks and the remaining suites have not run on Linux.

## Windows / Linux leftovers

- **Look:** LibraryView / track list, the jog/XY pad area, the top-bar labels and the deck focus ring still use the old flat style (1.5.5 restyled the other controls).
- **GameSir motion on the real pad:** unverified. Needs the GameSir out of GameSir app mode (XInput/USB mode exposes the vendor HID reports; check `Tools/harp-gamepad/status.json` → `gyro`). Axis signs may need flipping after the first test. `HARP_GAMESIR_GYRO_HB=1` allows the keep-alive report if frames do not stream.
- **Spotify LIKE button:** shown in the e2e screenshot; an actual like click has not been tested against the real Spotify account.
- **TV right half:** at 960 px wide the console is drawn small; `echo full > ~/.config/HARP-MXR/tv-layout` opens it maximised, or build a narrow layout.
- **Comfort items:** no desktop installer or autostart; cue output needs a second audio sink.
- **Test coverage:** the Linux platform layer has no own test project; the remote pad code is covered by GamepadTests, not by a Linux runtime test of the socket beyond the manual probe.
