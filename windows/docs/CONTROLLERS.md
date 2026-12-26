# Controllers: two pads, extra buttons, GameSir G7 Pro

## Two controllers at once

HARP//MXR reads every connected Xbox-compatible pad (XInput slots 0-3).

- **Controller 1 (mixer)** uses the active profile (Default, Live DJ, Stick FX, …).
- **Controller 2 (FX pad)** uses its own profile, **FX Pad** by default. Its bindings never change controller 1's.

**Who is who.** Roles are chosen by device identity (vendor:product id), not by the order you plug pads in.

- The Bluetooth **Xbox Wireless Controller (045E:0B13)** is the FX pad whenever two pads are connected.
- With only one pad connected, that pad is the mixer.
- Unplugging one pad never moves the other to a different role.
- **Shift + Menu on the FX pad** (action `SwapControllers`) swaps the two roles and remembers the choice in `config.json` (`FxPadDevice`, `MixerDevice`).
- **`FxPadSolo`** (`config.json`, default off): the FX-pad identity is the FX pad even when it is the only pad connected. On for the HARP TV server, where the Bluetooth Xbox controller is the effects pad and the GameSir stays on the Legion Go for TV control.

**FX Pad profile**

| Input | Normal | Shift (hold View) |
|---|---|---|
| Left stick | Set pad: the 4 effects of the FX pad's set (direction picks, distance = amount, diagonals morph) | same |
| Right stick | Set pad: the 4 effects of the **next** set | same |
| LT / RT | Echo throw (pressure) / riser build | Brake depth / reverse |
| A / B / X / Y | Stutter 1/8 · Stutter 1/16 · Transformer 1/16 · Freeze (hold) | Stutter 1/4 · Stutter 1/32 · Transformer 1/32 · Spin-back |
| LB / RB | Cut (hold) · Sub drop | Reverse (hold) · Brake (hold) — after the 350 ms profile-chord wait |
| D-pad ↑ ↓ | Next / previous set | same |
| D-pad ← → | Target: focus deck · A · B · both decks | same |
| L3 / R3 | Previous / next set | FX clear |
| View tap / Menu tap | FX clear / cheat sheet | Menu: swap controllers |
| Hold Menu 0.9 s | Mapping editor for controller 2 (Find input listens to the FX pad) | |
| View + LB / RB tap | Previous / next FX pad profile | |
| View + Menu held | Panic | |

## Extra buttons (paddles)

XInput reports 14 buttons only. HARP//MXR also reads **Windows.Gaming.Input raw buttons**. Raw buttons 0-9 are the standard A B X Y LB RB View Menu L3 R3. **Raw buttons 10-17 become Extra1-Extra8.**

- A raw button that goes down together with an XInput button is ignored for good. That is a paddle the pad's firmware maps to an existing button, so nothing fires twice.
- The first press of a new raw button is held back one poll (16 ms) to decide this.
- In **Mappings**, the rows *Extra 1-8* can be bound like any button. **Find input** captures them too.

## GameSir G7 Pro

Extra buttons work when the selected hardware mode and firmware expose independent raw inputs to Windows. Check each button with **Find input** before relying on the factory profile.

The **GameSir G7 Pro** profile extends Stick FX with these assignments:

| Button | Action |
|---|---|
| L4 (`Extra1`) | Shift; View still works as Shift too |
| R4 (`Extra2`) | Next set |
| L5 (`Extra3`) | Pause / play the focus deck |
| R5 (`Extra4`) | Sync |

**What to do**

1. Put the G7 Pro on the unprogrammed hardware profile and connect it by USB or its dongle.
2. Open **Mappings** and press **Find input**, then press a back paddle.
   - If the editor jumps to an **Extra** row, the paddle is readable. Check that the order matches the profile above; if not, re-bind with Find input.
   - If nothing happens, the pad does not send that paddle to Windows in this mode. In the GameSir app (GameSir Nexus), assign the paddles to buttons you can spare, for example L3/R3 or View, and bind those instead. Mapping a paddle to an existing button duplicates it, so choose ones you do not otherwise use.
3. Check your chosen buttons with HARP//MXR in the foreground. Background input for raw extra buttons depends on Windows and the device.

## GameSir motion: gyro, tilt and flicks (2026-12-27, HARP TV remote pad)

While the GameSir plays controller 2 through the HARP TV remote pad (`RemotePad`, slot 4), the pad's 6-axis IMU can drive FX. The pad
state packet (`HM` version 2, 28 bytes) carries six extra int16 values: gyro x/y/z and accelerometer x/y/z in raw counts (GameSir G7 Pro:
16 counts per degree/second, 8192 counts per g, the DualShock 4 scales). Version 1 packets still work and give no motion.

**Mapping (config switch `GyroFx`, on by default; nothing happens without motion frames or while the pad rests):**

| Motion | FX |
|---|---|
| Lean the right side down / left side down (roll) | the two side effects of the FX pad's current set (same as left-stick X in Stick FX) |
| Lean forward (top edge away, pitch) | riser: build while leaning, release to drop |
| Lean back | echo throw amount (lean further = more echo, back to rest = dry) |
| Flick right / left | next / previous FX set |
| Flick up | next FX target (focus deck · A · B · both) |
| Flick down | FX clear |
| Flick forward (push away) | echo throw pulse (320 ms) |
| Flick back (pull toward you) | reverse pulse (300 ms) |

- **Real:** lean (roll, pitch) against a rest pose learned from six still frames when the pad connects, and flicks (a fast acceleration
  spike above 0.55 g on one axis, one trigger per movement, 260 ms cooldown, re-armed after a quiet gap so the stop of a flick never fires
  the opposite one).
- **Not real:** position in the room. A controller IMU has no position reference; left/right, up/down and forward/back are flicks pushed
  that way, not held positions.
- Tilt and flick axis names assume the sensor's own layout (X right, Y forward, Z up when flat). If the real pad's axes differ, the tilt
  acts on another axis or the flick names swap; the mapping itself still works.
- The PC bridge (`Tools/harp-gamepad/harp_gamepad.py`) reads the pad's vendor HID collection (usage page 0xFF00+, report 0x10/0x12,
  marker 0xE0 at byte 4, IMU at bytes 17-28) **read-only**; `HARP_GAMESIR_GYRO_HB=1` also sends the vendor heartbeat if a firmware needs
  it before streaming. `status.json` shows `gyro: streaming | vendor HID open ... | no GameSir HID collection found`. Wired (or whatever
  identity exposes the vendor collection) is needed.
