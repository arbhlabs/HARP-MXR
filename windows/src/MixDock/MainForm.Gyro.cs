using MixDock.Platform;

namespace MixDock;

/// <summary>2026-12-27 GameSir motion (gyro + accelerometer arriving over the HARP TV remote pad) as an FX controller.
/// Lean left/right (roll) = the two side effects of the FX pad's current set; lean forward (pitch) = riser, lean back = echo throw;
/// flick left/right = previous/next FX set, flick up = next FX target, flick down = FX clear, flick forward = echo throw pulse
/// (throw it away), flick back = reverse pulse. While the pad is still nothing happens.
/// Only the remote pad (slot 4, Gamepad.SlotCount - 1) has motion; a plain pad, a v1 frame or GyroFx off gives none.
/// A controller IMU cannot measure position in the room: left/right, up/down and forward/back are flicks, not held positions.</summary>
public sealed partial class MainForm
{
    private readonly GyroFx _gyro = new();
    private long _gyroThrowUntil, _gyroReverseUntil;
    private bool _gyroWasOn;

    /// <summary>Called at the end of PollFxPad (controller 2 connected) so motion merges into the same trigger amounts as its sticks.</summary>
    private void PollGyroFx(long nowMs)
    {
        if (!_config.GyroFx || Gamepad.SlotOf(PadRole.FxPad) != Gamepad.SlotCount - 1 || !Gamepad.ReadMotion(out var motion))
        {
            if (_gyroWasOn) { _gyro.Reset(); _gyroWasOn = false; _gyroThrowUntil = _gyroReverseUntil = 0; }
            return;
        }
        if (!_gyroWasOn) { _gyro.Reset(); _gyroWasOn = true; }
        var o = _gyro.Update(motion, nowMs);
        int mask = FxRig.Mask(_rig.Target, _focus);
        if (Math.Abs(o.Roll) > 0) _rig.Side("c2:roll", mask, _rig.PadSet, o.Roll, nowMs);
        if (o.Pitch > 0) _fxRiser = Math.Max(_fxRiser, o.Pitch);
        else if (o.Pitch < 0) ForDecks(mask, d => _fxThrow[d] = Math.Max(_fxThrow[d], -o.Pitch));
        if (_gyroThrowUntil > nowMs) ForDecks(mask, d => _fxThrow[d] = Math.Max(_fxThrow[d], Math.Clamp((_gyroThrowUntil - nowMs) / 320.0, 0, 1)));
        if (_gyroReverseUntil > nowMs) ForDecks(mask, d => _fxReverse[d] = true);
        switch (o.Flick)
        {
            case FlickDirection.Left: StepFxSet(-1, true); break;
            case FlickDirection.Right: StepFxSet(1, true); break;
            case FlickDirection.Up: GyroTarget(1); break;
            case FlickDirection.Down: GyroClear(); break;
            case FlickDirection.Forward: _gyroThrowUntil = nowMs + 320; FxRumble(.25, 50); break;
            case FlickDirection.Back: _gyroReverseUntil = nowMs + 300; FxRumble(.25, 50); break;
        }
    }

    private void GyroTarget(int step)
    {
        ReleaseFxPad();
        var t = _rig.StepTarget(step);
        Toast(PadRole.FxPad, "◎", "FX PAD TARGET", FxRig.TargetName(t), FxRig.Mask(t, _focus));
        SetMessage($"FX pad plays on: {FxRig.TargetName(t).ToLowerInvariant()} (lean left/right = side FX, forward = riser, back = echo).");
        FxRumble(.25, 50);
    }

    private void GyroClear()
    {
        _rig.Clear(); ReleaseFxPad();
        Toast(PadRole.FxPad, "FX", "FX CLEAR", "DRY", 3, "every stick effect glides back to dry");
        FxRumble(.25, 50);
    }
}
