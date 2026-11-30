# HARP//MXR Linux feature parity

Branch `feat/linux-native`, commit `0a20ebe`. Baseline: Windows 1.5.0 `README.md`. Design: `LINUX-PORT-NOTES.md`.
One row per README feature. Evidence is in `C:\Users\Aaron\Tools\cursor-jobs\harp-mxr-linux-v1\out\ev\` (all produced on HARP Server, 2026-11-30).
Evidence keys: `e2e` = `e2e/e2e.txt` + `e2e/status-*.json` + `e2e/harp-mxr.log` + `e2e/app.log`; `shot-NN` = `e2e/NN-*.png`; `self` = `selftest-offline.txt`;
`dsp` / `sync` / `pad` / `gp` = `test-DspTests*.txt` / `test-SyncTests.txt` / `test-PadTests.txt` / `test-GamepadTests.txt`; `ui` = `linux-uicheck/ui-check.json`.

## State on 2026-11-30 13:45

- Installed on HARP Server as `/opt/harp-mxr/1.5.0-linux1` (`current` link), TV tile `mixer` -> `/opt/harp-mxr/launch`, 10 labwc keybinds. Rollback: `bash ~/harp-hdmi/backup-mxr-20261130/rollback.sh`.
- Proven on the Server, private compositor and private PipeWire nodes only: e2e 21/21 on the installed copy, crash recovery 3/3, UI check 317 checks 0 failures, DSP 508, Sync 72, Gamepad 224, Pad 450, self-test 11 OK, the Server's own `real-apps-e2e.sh mixer` (first and second tile press both give a window).
- NOT proven: anything on the real TV. The HDMI output was not connected when the install finished, so there is no picture of it on the TV, no measurement with the real GPU, no real Chrome tab as a source, no real controller in hand. At the right half of a 1080p TV the console is drawn at 0.70 scale (smallest text about 7.5 px, below the app's own 9.5 px floor at 1280x720); `echo full > ~/.config/HARP-MXR/tv-layout` makes the tile open it maximised instead.

## What the evidence does and does not show

- **e2e.** Final build, run against the installed copy in `/opt/harp-mxr/current` (same SHA-256 as the tested build): `RESULT ALL PASS`, 21 PASS lines, quit in 0.63 s (`e2e/e2e.txt`). An earlier run failed only the quit line because it waited 3 s on a server with load average 13; the check now waits for the designed bound (12 s, the app forces its own exit after 10 s) and records the time.
- **DspTests.** `ALL 508 TESTS PASSED`, exit 0, on the Server at nice 19 on 2 cores (`test-DspTests.txt`). Earlier runs stopped after 403 PASS at the 60 s FX soak CPU budget (p99 1716 and 1052 µs against 1000 µs per 10 ms block) while the load average was 10-13; the runner now runs every section and reports all failures at the end, thresholds unchanged. The budget is a wall-clock measurement, so it can fail again on a busy box.
- **Other suites not run on Linux:** AudioTimingTests, RoutingTests, WaveformTests, RemoteTests, ShotTests. Only Dsp (partly), Sync, Gamepad and Pad ran.
- **Linux platform layer has no test project in the repo.** Comments in `linux/platform` say "unit-tested", but no project under `windows/tests` or `linux` references that code. A throwaway `.artifacts-platform/scratch/TestMain.cs` exists (git-ignored); no result from it is in the evidence, so it is not counted.
- **UI check, 317 vs 341.** Both report 0 failures. The 24 checks that exist only on Windows are `WinForms handles WM_DPICHANGED to {96,120,144,192} DPI` for 6 window sizes (4 x 6). They are compiled out at `windows/src/MixDock/MainForm.UiCheck.cs:155-160` because `WM_DPICHANGED` is a Win32 message. The six "Smallest console font" checks x4 appear in both files, but under different names (`10,0 px` on Windows, `10.0 px` on Linux: decimal separator). `shift.png`, `states-1920x1080.png` and `sticks.png` exist in both output folders; I did not find a screenshot that is Windows-only. `actualWindowDpi` is 192 on Windows and 96 on Linux. The UI check runs headless and calls `_waves.Frame()` by hand (`MainForm.UiCheck.cs:161`), so it cannot show whether the waveform timer runs in a real window (see gap 1).
- **Native Wayland.** `e2e/app.log` line 1: `SDL video driver wayland`. The script's extra check "no libX11 mapped" has no PASS line in `e2e.txt`, so it did not hold or was not recorded; I do not claim the process has no X11 libraries mapped.
- **Resources (e2e.txt, installed build).** Idle RSS 232 MB, 15 % of one core. Two live decks mixing 339 MB, 75 % of one core in the headless test; `e2e/threads-mixing.txt` shows about 30 points of that in four `llvmpipe` threads (software OpenGL, used because the private test compositor has no GPU). Two file decks + Auto Mix 348 MB. The live session has a GPU; CPU there has not been measured. Frame rate is capped at 30 fps (`HARP_MXR_FPS`), unchanged frames are not presented.

## Feature table

| Feature | Windows implementation | Linux implementation | Status | Evidence |
|---|---|---|---|---|
| Two decks, master mix to one chosen output | WASAPI shared (`AudioEngine.cs:46`) | `pw-cat --playback` per output, `AudioEngine.Linux.cs`, `Pw/PwCatPlayer.cs` | Verified on Server | e2e: `output player ... mxre2e_null`, `frames_written 3905440`, `streams re-routed ... mix goes to the chosen output only` |
| Output device choice and hot switch | Output combo, `SetOutputAsync` | Same combo; sink = PipeWire `node.name`; `--ctl output` | Partial | Initial output verified (e2e). Switching output while playing, device hot-plug and the manual refresh list: never run (`AudioEngine.Linux.cs:13`, `MainForm.Ctl.cs` `CtlOutputAsync`). No automatic device-change notification, same as Windows (`MainForm.cs:221`) |
| Load a file on a deck (FLAC, MP3) | Media Foundation / NAudio | `ffmpeg` to float32 44.1 kHz (`FfmpegTrackReader.cs`, `TrackReader.cs:60`) | Verified on Server | e2e `file decks play (FLAC + MP3 through ffmpeg)` |
| File formats: WAV | NAudio | ffmpeg | Verified on Server | self `[file] 4.0 s mono 22.05 kHz file -> 4.00 s of 44.1 kHz stereo` |
| File formats: AAC/M4A, Ogg Vorbis, Opus, WMA, AIFF, WebM | Windows codecs, NVorbis, Concentus | ffmpeg (any format the installed ffmpeg 7 reads); `OggTests` do not apply (readers unused on Linux) | Shared code, not exercised | No such file was loaded on the Server. Open-dialog filter is the shared list (`TrackReader.cs:25`) |
| File deck seek | `TrackReader.Seek` | `FfmpegTrackReader` restarts ffmpeg at the offset | Verified on Server | self `seek to 2 s -> position 2.00 s; paused: ring stays empty = True` |
| File deck cue (hot cue pads) | `HotCueStore` | Same source | Shared code, tested | ui `File hot cue set`, `Hot cue atomic persistence round trip` (headless) |
| Full-track waveform and overview | `WaveformStrip` on a 16 ms timer started in `OnHandleCreated` | Same source, compat layer | Verified on Server | Analysis is tested (ui `Three-band file waveform analysis`, headless), but in the real window the strips show "Load a song or choose an app to see its waveform" with a file or live deck playing (shot-03, 05, 06). `WaveformStrip.cs:57` starts the timer in `OnHandleCreated`, which the compat layer calls only for the root form (`linux/compat/Forms/Form.cs:162`). See gap 1 FIXED: the compat layer now raises HandleCreated for the whole control tree; shots `e2e/05`, `e2e/06` show waveform, beat grid, playhead and overview on both file decks; repaint stats list `WaveformStrip` every frame. Seek by click not exercised. |
| Live app decks: pick a playing stream under SOURCE | Process list, WASAPI process loopback (`DeckSource.cs:44`) | One entry per PipeWire stream (`Pw/StreamNaming.cs`, `Platform/AudioDiscovery.cs`) | Verified on Server | e2e `both streams listed under SOURCE`, `live capture levels A=0.1707 B=0.2066` |
| Live deck takeover: app is heard only through the mixer, release gives it back | `AppRedirect` endpoint redirect + `SessionTakeover` mute | Stream moved to a per-deck virtual sink with `pw-metadata target.object`; journal for crash recovery (`Pw/LiveAttachment.cs`, `Pw/StreamJournal.cs`, `Audio/TakeoverController.cs`) | Verified on Server | e2e `streams re-routed through the decks`, `raw silenced=True`, `release gives both streams back to their old output` |
| Live decks: two browser tabs as independent sources | Chrome/Edge/Brave/Vivaldi one stream group per process | One stream per sounding tab, named `app tab N` (`StreamNaming.cs:60`) | Partial | Only two synthetic `pw-cat` streams were used. Real Chrome tabs not tested; stream identity after a tab restarts (`StreamNaming.Resolve`) not run |
| BROWSER button per deck | Launches a Chromium browser with a per-deck profile, connects when audio starts (`MainForm.DeckBrowser.cs`) | Default: opens the source list with a hint (`MainForm.DeckBrowser.cs:29`); launch only with config `LinuxAllowBrowserLaunch=true` | Partial | Default behaviour was not run. With launch enabled, auto-connect cannot work: gap 2 |
| Look-ahead, default 10 s | `DeckReader` delay line | Same source | Verified on Server | e2e log `buffered A=10126 ms B=10032 ms`; shot-03 `LIVE . 10 s ahead` |
| Look-ahead 0-30 s setting | Settings numeric boxes (`MainForm.Dj.cs:432`) | Same | Shared code, tested | dsp `look-ahead: first sound after 2113 ms (2 s delay + 120 ms latency)`, `look-ahead 0 skips ahead to low latency (108 ms)`. The settings dialog box itself was not driven |
| EQ (3 band) and kills | `DeckDsp` | Same | Shared code, tested | dsp `low shelf +12 dB`, `Controller bass cut ... full kill -63.21 dB`; ui `Deck 0: EQ kill reaches DSP` (both decks) |
| Filter (low/high pass) | `DeckDsp` | Same | Shared code, tested | dsp `low-pass filter suppresses 9kHz`, `filter jump glides`; ui `wheel filter reaches DSP`, `drag filter reaches DSP` |
| Trim and deck mute | `DeckDsp` | Same | Shared code, tested | ui `trim key reaches DSP`, `mute reaches DSP` |
| Auto-gain | `DeckDsp.AutoGain` (`DeckDsp.cs:29`) | Same | Shared code, not exercised | No test names it. Nothing outside `DeckDsp.cs` sets `AutoGain` (grep), so it is off in both builds: not a Linux difference |
| 29 effects in 6 sets | `FxSets`, `FxRack` | Same | Shared code, tested | dsp `catalog: 29 effects`, `6 sets of 4 + 2`, per-effect peak and click checks |
| FX rack real-time CPU budget | 60 s soak in `FxRackChecks` | Same | Shared code, tested | dsp: budget check failed twice (above). Finite output and limiter pass. Not measured on an idle server Final run: all 508 DSP checks passed, including this budget. |
| Right stick plays FX with distance as amount | `MainForm.StickFx.cs` | Same | Verified on Server | e2e `right stick drives FX (amount 0.941, SHIMMER)` |
| Crossfader | `Crossfader`, `MasterMixer` | Same | Verified on Server | e2e `left stick moved the crossfader (0.5 -> 1)`; ui `Rendered crossfader center is -3 dB / equal power` |
| Limiter | `PeakLimiter` on master | Same | Shared code, tested | dsp `60 s soak: no clipping after the limiter (peak 0.568)` |
| Master volume, KILL AUDIO (panic) | `MainForm` | Same | Shared code, tested | ui `Master reaches mixer`, `Panic kills`, `Panic restores` |
| Cue / headphones (CUE A/B, CUE VOL, second output) | `SetCueOutputAsync`, WASAPI | Second `pw-cat` player (`AudioEngine.Linux.cs:37`), automatic choice by name (`CueRank`) | Partial | Cue mixer and UI tested (self `[cue] blend 0 (cue only) peak 0.20`; ui `Headphone cue survives crossfader cut`, `Cue volume reaches cue mixer`). No second sink existed in e2e (status `"cue":null`, output forced), so a cue `pw-cat` player never started |
| Pads: 4 banks x 4, modes Sample / One-shot / Chord / Drum, quantize | `PadEngine`, `PadBanks` | Same | Shared code, tested | pad 450 PASS; ui `Pad mode reachable: SAMPLE ... BEAT JUMP` |
| Sample capture into pads from a live deck | `SampleHistory`, `PerformanceSampler`; files in settings folder | Same, stored under `$XDG_CONFIG_HOME/HARP-MXR` | Shared code, not exercised | No test captured a sample from a live deck on Linux |
| Auto Mix on, transition card | `AutoMix`, `TransitionPlanner` | Same | Verified on Server | e2e `Auto Mix on`; shot-06 `NEXT ECHO OUT in 8 bars`, `A -> B 93.8 BPM` |
| MIX NOW | `AutoMix.Now` | `--ctl mix-now`, same handler | Partial | Command accepted without error; shot-06 (6 s later) still shows `NEXT ... in 8 bars`, no transition in progress was observed |
| SKIP | `AutoMix.Skip` | `--ctl skip` | Shared code, not exercised | Not issued in e2e |
| Auto Mix: the nine styles (bass swap, filter blend, echo out, drop swap, double drop, loop roll, tempo ramp, power-down, breakdown entry) | `TransitionPlanner`, `TransitionAutomation` | Same | Shared code, tested | sync 72/72 (planner and director: only `BassSwap` is named in the output; phrase start at bar 32; hand-over without dropouts). `AutoMixRenderChecks` (audio render) did not run on Linux. Only ECHO OUT was seen planned live (shot-06) |
| Auto Mix: moving a control during a transition takes it over | `TransitionAutomation` | Same | Shared code, tested | sync `the director keeps the transition running after a single-lane takeover` |
| Auto Mix: pick next track from library | `LibraryView`, `MainForm.LibraryPick.cs`; artist from `Windows.Storage` | Artist from `ffprobe` (`MainForm.LibraryPick.cs:31`, `FfmpegTrackReader.cs:131`) | Shared code, not exercised | Never run on Linux; `ffprobe` call not run |
| Library: add tracks, search, LOAD A / LOAD B | `LibraryView`, `OpenFileDialog` | Same; dialog is the in-window `FileBrowserForm` (`Dialogs.cs:150`) | Shared code, not exercised | ui renders the BROWSE layout (`browse-1920x1080.png`) but no dialog was opened |
| Controller default profile Stick FX: focus (LB/RB), crossfader, FX | `Gamepad` over XInput | `Gamepad` over SDL2 GameController (`Sdl/SdlPads.cs`, `Gamepad.cs:123,146`) | Verified on Server | e2e `virtual Xbox pad detected`, `RB focuses deck B`, `left stick moved the crossfader`, `right stick drives FX` (virtual uinput pad `X360 Controller 045E:028E`) |
| Controller: Shift (View / LB+RB), A/B/X/Y pads, L3/R3 sets, LT/RT, D-pad, Menu sync | `PadMapper`, `ActionCatalog` | Same logic above the SDL reader | Shared code, tested | gp 224 PASS, pad 450 PASS (mapping logic, not the SDL path) |
| PROFILE switching, MAP PAD remap, Find input, PAD overlay (Shift+F1) | `BindingsForm`, `PadOverlay` | Same | Shared code, tested | ui `Profile cycling`, `Find input selects the moved axis`, `Menu saves edited binding`, `Controller duplicates and names a profile`, `Controller reset restores Default bindings` (headless) |
| FX Pad second controller profile | Role assignment by VID:PID (`Gamepad.cs:119`) | SDL slot identity (`Gamepad.cs:123`) | Shared code, not exercised | e2e had one pad (`fx_pad: null`). Role logic is in gp, the SDL identity is not |
| GameSir G7 Pro / extra buttons | `ExtraButtons` via `Windows.Gaming.Input` | Paddles 1-4, Misc1, unmapped raw buttons via SDL (`linux/platform/Platform/ExtraButtons.cs`) | Partial | Different source of extra inputs; not tested with real hardware. Duplicate filter is shared |
| Controller rumble | `XInputSetState` | `SDL_GameControllerRumble` (`SdlPads.cs:182`) | Shared code, not exercised | Virtual pad has no rumble |
| Pause: file deck | Decoder paused | Same | Verified on Server | e2e `pause-all`: deck 0 `paused=True`; self `Transport pauses real decoder` |
| Pause: live deck (hold playhead, then pause the source) | `MediaControl` over SMTC | MPRIS over `busctl --user` (`Platform/Mpris.cs`, `MediaControl.cs`) | Partial | Playhead hold is shared (dsp `pause freezes the delay line`). No real MPRIS player was paused; D-Bus calls never run (`Mpris.cs:116`) |
| Shift+Menu pauses focus deck | Controller profile | Same | Shared code, tested | gp / pad cover the binding |
| Global pause both decks, Ctrl+Alt+Shift+Space | `RegisterHotKey` / `WM_HOTKEY` | `harp-mxr --ctl pause-all` over the control socket; labwc keybind in `linux/server/50-harp-mxr.sh` | Partial | `--ctl pause-all` verified (e2e `pause-all (global hotkey path)`). The labwc keybind is not installed yet (script not applied) Installed: keybind `C-A-S-space` is in the live `rc.xml` (block between the `HARP MXR keys` markers); `--ctl pause-all` verified by e2e; the key itself has not been pressed on the live session. |
| Other nine global hotkeys (crossfader, master, filters, master mute) | `AppConfig.Hotkeys` (`AppConfig.cs:61`) | `GlobalHotkeys` is an empty class (`linux/platform/Platform/GlobalHotkeys.cs`); only `--ctl action <Name>` reaches them | Partial | No keybind is installed for them; `--ctl action` not run. Gap 3 Installed: 10 keybinds written by `50-harp-mxr.sh` from `harp-mxr --print-labwc-keybinds`; not pressed on the live session. |
| MIDI out: notes, 24 ppqn clock | teVirtualMIDI / winmm | ALSA sequencer client "HARP MXR", port `HARP MXR out` (`Platform/AlsaMidi.cs:109`) | Partial | Client opened on the Server: shot-03 shows `MIDI: HARP MXR (ALSA sequencer)` and a lit MIDI chip. No peer was connected, no event exchanged. Message encoding is covered by pad |
| MIDI in (DAW pad lights, learn), MIDI settings window | `WinmmIn` | Input port `HARP MXR in`, `ConnectInput` (`MainForm.PadBank.cs:120`) | Shared code, not exercised | No real device or sequencer peer |
| Track memory: remember tracks (default on) | `LiveTrackMemory`, `TrackCache`; now-playing probe via SMTC | Same; probe via MPRIS | Partial | Cache logic tested headless (ui `Waveform memory switch reaches configuration`, `Preview cache stores a derived-data entry`). Recognising a live track, the MPRIS probe and persistence across restarts: not run |
| Track memory: forget this track / clear cache | `ForgetFocusedTrack`, `ClearTrackCache` | Same | Shared code, tested | ui `Forget this track leaves other cached tracks alone`, `Clear cache removes every cached track` |
| Settings window (buffer profile, headphones, look-ahead, refresh, memory, mappings) | `CreateDiagnostics` | Same, drawn as an in-window layer | Shared code, tested | ui `Settings profile selection updates engine and persisted configuration model`, `Settings shows waveform memory switch, forget and clear`. Two labels still say "WASAPI" (gap 4) |
| Settings and config persistence | `%APPDATA%\HARP-MXR` | `$XDG_CONFIG_HOME/HARP-MXR` (`linux/platform/Settings/DataFolder.cs`) | Partial | Log written under the XDG data dir in e2e (`harp-mxr.log`). Saving config at exit and loading it on the next start: not run |
| Logs and waveform memory location | `%LOCALAPPDATA%\HARP-MXR` | `$XDG_DATA_HOME/HARP-MXR` | Verified on Server | e2e copied `data/HARP-MXR/harp-mxr.log` |
| Copy old MixDock data on first launch | `DataFolder` migration | None | Not on Linux | `DataFolder.cs` (Linux): "no old MixDock folder to migrate" |
| Protected apps (never capture) | `ProtectedApps` list | Same, plus Linux-only config `LinuxNeverCapture` (`AppConfig.cs:33`) | Shared code, not exercised | No test run on Linux |
| Window, layout, scaling, window icon, app id | WinForms, DWM dark title bar | Own compat layer + SDL2 Wayland window; labwc draws the title bar | Verified on Server | e2e `window opens on Wayland (app_id com.arbhlabs.harpmxr)`, `screenshot full`, `screenshot TV right half`; ui 317 checks, 0 failures |
| Mouse, keyboard, text input through the real SDL window | Win32 messages | SDL events (`compat/Host/SdlHost.cs`, `UiWindow.Input.cs`) | Partial | The UI check drives the control tree headless. No click, key or wheel event came from a real SDL window in any test |
| Drag and drop of files onto the window | `AllowDrop` (`MainForm.cs:167`) | SDL drop events to `OnDropFiles` (`SdlHost.cs:221-230`) | Shared code, not exercised | Not tested |
| Open-file dialogs | Common dialog | In-window file browser | Shared code, not exercised | Not opened in any test |
| Clean exit, streams restored, no children left | `OnFormClosing` | Same + `LinuxShutdown`, 10 s forced-exit backstop, signal handlers (`Program.Linux.cs:67`) | Partial | e2e `no child processes left`, release restored streams; quit time not measured (see top) Crash path: `crash/crash.txt` ALL PASS (kill -9 with a stream on a deck sink: both pw-cat children died with the app, the stream fell back to the default output, the next start restored it to its old target). |
| Windows 10/11 requirements, ZIP download, installer | `windows/installer`, Releases ZIP | `linux/server/stage.sh` (tar.gz), `50-harp-mxr.sh`; needs PipeWire with `pw-cat`, `pw-dump`, `pw-metadata`, `ffmpeg`, `libSDL2` | Not on Linux | Different platform. Install script not applied yet |
| No account, no telemetry | n/a | n/a | Shared code, not exercised | Nothing in the Linux layer sends data; not audited by a test |

## Platform differences (every `#if LINUX` / `#if !LINUX` in `windows/src/MixDock`, 47 directives)

- `Audio/AudioEngine.cs:2,21,39,46`: NAudio.CoreAudioApi using, `_player/_outputDevice` fields and the WASAPI output methods compiled out; deck index set for Linux; outputs come from `AudioEngine.Linux.cs`.
- `Audio/DeckSource.cs:4,16,44,211`: `WasapiRecorder` field and `StartAsync(pid)` compiled out; `StopAsync` calls `StopLiveAsync` instead of disposing the recorder.
- `Audio/TrackReader.cs:60`: ffmpeg reader replaces Sniff/Vorbis/Opus/NAudio readers.
- `MainForm.cs:11`: `DwmSetWindowAttribute` dark title bar compiled out (labwc draws the title bar).
- `MainForm.cs:60`: `LinuxSettingsApply.Apply` copies Linux config keys.
- `MainForm.cs:66`: `Icon.ExtractAssociatedIcon` compiled out (window icon is set by the SDL host).
- `MainForm.cs:189`: cue-device choice by name and `LinuxStartup()` (orphan sweep, control socket).
- `MainForm.cs:506`: `WndProc` / `WM_HOTKEY` compiled out; hotkeys arrive through `--ctl`.
- `MainForm.cs:528`: `LinuxShutdown()` closes the control socket.
- `MainForm.DeckBrowser.cs:29`: BROWSER shows the stream list unless `LinuxAllowBrowserLaunch`.
- `MainForm.LibraryPick.cs:2,31`: `Windows.Storage` using and artist tag read replaced by `ffprobe`.
- `MainForm.PadBank.cs:32,120`: MIDI input handle type and open sequence (ALSA instead of teVirtualMIDI/winmm).
- `MainForm.UiCheck.cs:155`: `WM_DPICHANGED` exercise compiled out (24 checks).
- `Platform/DeckBrowser.cs:2,22,53,80,142`: registry `App Paths` lookup replaced by PATH search; Linux browser names and executables; install-path scan replaced; profile path separators normalised in `ParseRoot`.
- `Platform/Gamepad.cs:104,123,146,225`: XInput imports, `SlotIdentity`, state reader and rumble go through `SdlPads`.
- `Platform/Midi.cs:76,85,146,157,188`: `timeBeginPeriod` calls compiled out (no 1 ms timer raise on Linux); `MidiPorts` uses ALSA; teVirtualMIDI / winmm classes compiled out.
- `Platform/OutputPolicy.cs:19`: own deck sinks are never an output; with `HARP_MXR_OUTPUT` only the forced sink is allowed.
- `SelfTest.cs:3,17,84,265,281,358`: WASAPI session probes, WMI parent lookup and `AppRedirect` use compiled out; live-app probe prints "Windows only".
- `Settings/AppConfig.cs:33`: adds `LinuxAllowBrowserLaunch` and `LinuxNeverCapture`.
- `Ui/AppPicker.cs:14,36`: stream names shown as they are; process icon lookup compiled out (letter badge).
- `Ui/FxHud.cs:163`, `Ui/PadFeedback.cs:21`: "system animations off" setting (`SystemParametersInfo`) replaced by a constant true.
- Whole files replaced (`linux/platform/platform.props`): `AppRedirect.cs`, `SessionTakeover.cs`, `TakeoverController.cs`, `AudioDiscovery.cs`, `ControllerProbe.cs`, `ExtraButtons.cs`, `GlobalHotkeys.cs`, `MediaControl.cs`, `DataFolder.cs`, `Program.cs`.
- Not guarded but never called on Linux: `user32` imports at `Ui/FxHud.cs:157`, `Ui/PadFeedback.cs:9`, `MainForm.UiCheck.cs:12`.

## Platform map

| Windows API | Linux replacement | File |
|---|---|---|
| WASAPI shared output, latency profiles | `pw-cat --playback --latency`, restart with backoff, never falls back to another sink | `linux/platform/Pw/PwCatPlayer.cs`, `Audio/AudioEngine.Linux.cs` |
| WASAPI process loopback, `AppRedirect`, `SessionTakeover` | Per-deck virtual sink (`pw-cat --record -P media.class=Audio/Sink`), stream moved with `pw-metadata target.object`, journal | `Pw/LiveAttachment.cs`, `Pw/StreamJournal.cs`, `Audio/DeckSource.Linux.cs`, `Audio/Redirect.Linux.cs`, `Audio/TakeoverController.cs` |
| MMDevice / audio sessions | `pw-dump` snapshot (`PwGraph`), stream naming | `Pw/PwGraph.cs`, `Pw/StreamNaming.cs`, `Platform/AudioDiscovery.cs` |
| Media Foundation, NAudio, NVorbis, Concentus readers | `ffmpeg` subprocess | `Audio/FfmpegTrackReader.cs` |
| `Windows.Storage` music properties | `ffprobe` | `Audio/FfmpegTrackReader.cs:131` |
| SMTC pause / timeline / now playing | MPRIS via `busctl --user` | `Platform/Mpris.cs`, `Platform/MediaControl.cs` |
| XInput, `XInputGetCapabilitiesEx` | SDL2 GameController, VID:PID from SDL | `Sdl/SdlPads.cs`, `Platform/ControllerProbe.cs` |
| `Windows.Gaming.Input`, HID, RawInput | SDL paddles, Misc1, unmapped raw buttons | `Platform/ExtraButtons.cs` |
| `RegisterHotKey`, `WM_HOTKEY` | Unix socket `$XDG_RUNTIME_DIR/harp-mxr.sock`, `harp-mxr --ctl`, labwc keybind | `Ctl/CtlServer.cs`, `Ctl/MainForm.Ctl.cs`, `Platform/GlobalHotkeys.cs`, `linux/server/50-harp-mxr.sh` |
| teVirtualMIDI, winmm MIDI in/out | ALSA sequencer (`libasound.so.2`) | `Platform/AlsaMidi.cs` |
| `%APPDATA%`, `%LOCALAPPDATA%` | XDG config / data dirs | `Settings/DataFolder.cs`, `Core/LinuxEnv.cs` |
| Registry `App Paths` | PATH search | `windows/src/MixDock/Platform/DeckBrowser.cs:22` |
| WMI process list | `/proc` | `Audio/Redirect.Linux.cs` (`ProcTree`) |
| Process exit hooks, single instance | POSIX signals, control-socket probe, child sweep (`PDEATHSIG` wrapper) | `app/Program.Linux.cs`, `Core/ChildProcesses.cs` |
| WinForms + GDI+ | Skia drawing, SDL2 Wayland window | `linux/compat/**` |
| `DwmSetWindowAttribute`, window icon, `SystemParametersInfo` | None / constants | `MainForm.cs:11,66`, `FxHud.cs:163`, `PadFeedback.cs:21` |

## Known limits of the UI layer

- One OS window. The first `Form` is the window (no chrome of its own; labwc draws the title bar). Every other form (Settings, Mappings, MIDI, message boxes, file dialogs) is a layer inside it with a drawn 30 px title bar (`compat/Forms/Form.cs:17`). `ShowInTaskbar`, `TopMost`, `Opacity`, `MdiParent`, `Icon` are stored but do nothing.
- No message pump: `WndProc` is an empty virtual (`Forms/Control.cs:439`). `MainForm.WndProc` is compiled out; `Ui/AppPicker.cs:53` still overrides it to paint a chevron after `WM_PAINT`, which never arrives (the compat combo box draws its own).
- Handle events: `IsHandleCreated` means "not disposed" (`Control.cs:44`). `OnHandleCreated` runs only for the form that becomes the window (`Form.cs:162`); `RaiseHandleCreated` (`Control.Events.cs:126`) has no caller.
- `TextBox` is single-line: `Multiline` is stored (`Forms/Widgets.cs:205`) but every paint uses `SingleLine`; `RichTextBox` is a `TextBox` (`Widgets.cs:346`). The app uses neither multiline nor `RichTextBox`.
- Menus: popup layers with one level of cascading submenus (`Forms/Menus.cs:117`). Tooltips are popup layers.
- Dialogs: `MessageBox`, open/save file dialogs and `FolderBrowserDialog` are in-window; the file browser is the app's own (`Forms/Dialogs.cs:150`), not GTK or a portal.
- Graphics: `Graphics.FromHwnd` returns a 1x1 measuring surface (`Drawing/Graphics.cs:45`); `Image.FromHbitmap` throws (`Drawing/Image.cs:30`). Text is drawn by Skia with the shipped Geist fonts, so widths can differ slightly from GDI+; the fit checks in the UI check pass at all 6 sizes x 4 scales.
- Input: SDL text input, wheel, file drop and clipboard are wired; `ImeMode` is stored only (`Control.cs:60`); cursors are SDL system cursors. No accessibility bridge (`AccessibleName` and role are stored only).
- DPI: scaling comes from the compat layer, not from monitor DPI messages (`MainForm.UiCheck.cs:155`).
- Presenting: unchanged frames are not presented. With no GPU, SDL falls back to software GL (llvmpipe) and costs about 30 % of a core while mixing on the headless test compositor.

## Unexplained gaps

1. **Waveform strips (FIXED).** They did not animate in a real window because `OnHandleCreated` reached only the root form; `Control.RaiseHandleTree` (`linux/compat/Forms/Control.Events.cs`) now raises it for every control when the form is first shown and for controls added later. Verified in `e2e/05`, `e2e/06`.
2. **BROWSER launch (fixed in code, not yet run on the Server).** BROWSER now starts a separate browser (`google-chrome`/`chromium`/`vivaldi`/`brave`/`microsoft-edge` found on PATH) with its own `--user-data-dir=$XDG_DATA_HOME/HARP-MXR/browser/deck-a|b` and `--class=harp-mxr-deck-a|b`, then connects the PipeWire stream whose `application.process.id` is that process, one of its children, or any process carrying that profile on its command line (`linux/platform/Platform/DeckBrowser.Linux.cs`). No name matching. The wait is 3 minutes, and it stops when the user picks a source. With no browser on PATH it shows "No browser found on this computer. Play something in any app and pick it under SOURCE." and opens the list. `LinuxAllowBrowserLaunch` is no longer read. Not tested with a real browser.
3. **Global hotkeys (labwc binds generated, not yet applied on the Server).** `GlobalHotkeys` is still a stub, but `harp-mxr --print-labwc-keybinds [--exe <path>]` prints one labwc `<keybind>` per entry of `AppConfig.Hotkeys` (`--ctl action <Name>`, `--ctl pause-all` for PauseAll) and `50-harp-mxr.sh` writes them between `<!-- HARP MXR keys begin/end -->`, skipping keys already bound elsewhere in rc.xml. Hotkey changes made in the app need a re-run of the script to reach rc.xml.
4. **Windows wording (fixed).** Settings and Diagnostics say "PipeWire" instead of "shared WASAPI" (`MainForm.Dj.cs`), and the MIDI dialog describes the ALSA client instead of teVirtualMIDI/loopMIDI (`Ui/MidiSettingsForm.cs`).
5. **Test coverage holes that look like passes.** `DspTests` aborts at `Program.cs:286`, so `AutoMixRenderChecks`, `OggTests` and `ForwardClockChecks` never ran on Linux (see top). The Linux platform layer's "unit-tested" pure logic has no committed test project.
6. **`Remote/` (phone control server) is not reachable on either platform.** `RemoteServer` / `EngineRemoteHost` are compiled into the Linux build but nothing in `MainForm` creates them (grep finds no use outside `Remote/`); the Windows build behaves the same, and the README does not mention it.
7. **Cue device on the Server.** `ChooseCueDevice` ranks out HDMI and null sinks (`AudioEngine.Linux.cs:72`). On HARP Server the only real sink is HDMI, so the cue output will normally be unset until a USB or Bluetooth sink exists; the UI then offers only the list in Settings.
8. **Per-app mute semantics differ.** Windows mutes the raw app session; Linux moves the stream and mutes nothing (`Redirect.Linux.cs`, `SessionTakeover.Take` is empty). If HARP//MXR is killed with SIGKILL the streams stay targeted at a sink that no longer exists until the next start runs `RecoverFromJournal` (`MainForm.cs:187`); that path was not tested.

Not found, checked: autostart / "run at startup", update check, tray icon (`NotifyIcon`) and window title-bar theming beyond the DWM call. No such feature exists in the Windows source either, except the DWM dark title bar (compiled out, compositor decorations are used).

## Not yet tested on Linux at all

MPRIS pause of a real player; MIDI in/out with a real device or sequencer peer; the labwc global pause keybind (`50-harp-mxr.sh` not applied); real Chrome tabs as sources; mouse and keyboard through the real SDL window; file dialogs; drag and drop; second controller (FX Pad); sample capture into pads from a live deck; track memory persistence across restarts; config save and reload; output hot switch; cue/headphone output; SIGKILL recovery; a session longer than a few minutes (the e2e run lasted 120 s).
