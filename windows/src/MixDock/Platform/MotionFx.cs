namespace MixDock.Platform;

/// <summary>Raw motion of one pad: gyroscope angular rate and accelerometer, in the sensor's own raw counts.
/// GameSir G7 Pro vendor report (0x10 / 0x12): gyro 16 counts per degree/second, accelerometer 8192 counts per g (the same scales a
/// DualShock 4 uses). Axes are the sensor's: X = right, Y = forward, Z = up when the pad lies flat; the unit's real axis orientation
/// must be checked once on the hardware (tilt and flicks swap axes or flip sign with it, never crash).</summary>
public readonly record struct RemoteMotion(int GX, int GY, int GZ, int AX, int AY, int AZ)
{
    public const double GyroCountsPerDegPerSec = 16.0, AccelCountsPerG = 8192.0;
    public static readonly RemoteMotion Zero = default;
    public bool HasData => GX != 0 || GY != 0 || GZ != 0 || AX != 0 || AY != 0 || AZ != 0;
}

public enum FlickDirection { None, Left, Right, Up, Down, Forward, Back }

/// <summary>One parsed "HM" remote-pad datagram. Version 1 = pad only (16 bytes); version 2 = pad + motion (28 bytes):
/// "HM", version, seq, buttons (XInput word), LT, RT, LX, LY, RX, RY, then six int16 little-endian: gyro x, y, z, accel x, y, z.</summary>
public readonly record struct RemoteFrame(int Version, byte Seq, ushort Buttons, byte LT, byte RT, short LX, short LY, short RX, short RY, bool HasMotion, RemoteMotion Motion);

public static class RemotePacket
{
    public const int SizeV1 = 16, SizeV2 = 28, MotionOffset = 16;

    /// <summary>Parses "HM" (v1/v2) or the quit packet "HQ". False for anything else (wrong magic, unknown version, short packet).
    /// Motion is read only from a full v2 packet; a v1 frame or a short v2 frame has HasMotion = false.</summary>
    public static bool TryParse(byte[] b, int n, out RemoteFrame frame, out bool quit)
    {
        frame = default; quit = false;
        if (b == null || n < 3 || b[0] != (byte)'H') return false;
        if (b[1] == (byte)'Q') { quit = true; return true; }
        if (b[1] != (byte)'M') return false;
        int version = b[2];
        if (version == 1 && n >= SizeV1)
        {
            frame = new RemoteFrame(1, b[3], U16(b, 4), b[6], b[7], Stick(b, 8), Stick(b, 10), Stick(b, 12), Stick(b, 14), false, RemoteMotion.Zero);
            return true;
        }
        if (version == 2 && n >= SizeV1)
        {
            var motion = n >= SizeV2
                ? new RemoteMotion(I16(b, 16), I16(b, 18), I16(b, 20), I16(b, 22), I16(b, 24), I16(b, 26))
                : RemoteMotion.Zero;
            frame = new RemoteFrame(2, b[3], U16(b, 4), b[6], b[7], Stick(b, 8), Stick(b, 10), Stick(b, 12), Stick(b, 14), n >= SizeV2, motion);
            return true;
        }
        return false;
    }

    static ushort U16(byte[] b, int o) => (ushort)(b[o] | b[o + 1] << 8);
    static short I16(byte[] b, int o) => (short)U16(b, o);
    static short Stick(byte[] b, int o) => Math.Max(I16(b, o), (short)-32767);
}

/// <summary>Result of one motion frame: Roll / Pitch are -1..1 after deadzone and curve (0 = rest), Flick is a one-shot gesture.
/// Roll = lean the pad's right side down (positive) or left side down (negative); Pitch = top edge forward (positive) or back (negative).</summary>
public readonly record struct MotionOutput(double Roll, double Pitch, FlickDirection Flick)
{
    public static readonly MotionOutput None = default;
}

/// <summary>2026-12-27 GameSir motion -> FX, pure logic (unit-tested in MixDock.GamepadTests).
/// Real, measured by the IMU: lean/tilt (roll, pitch) from the accelerometer against a rest pose learned when the pad connects, and
/// "flicks": short fast acceleration spikes above 0.55 g on one axis, one per movement, with a cooldown and a quiet gap before the
/// next one.
/// NOT real: where the pad is in the room. A controller IMU has no position reference; integrating acceleration twice drifts within a
/// second, so left/right, up/down and forward/back are recognised as flicks pushed that way (one effect trigger each), never as a
/// held position. While the pad is still, every output is zero: no motion = no FX.</summary>
public sealed class GyroFx
{
    public const double TiltDeadzone = 0.07;               // g of sideways gravity: about 4 degrees of lean does nothing
    public const double TiltFull = 0.42;                   // g: about 25 degrees of lean = full effect
    public const double FlickOn = 0.55, FlickOff = 0.20;   // g of acceleration beyond gravity
    public const int FlickCooldownMs = 260, FlickArmMs = 90;
    const int NeutralFrames = 6;
    const double StillGyro = 400;                          // |gx|+|gy|+|gz| raw counts: below this the pad is still (~25 deg/s)
    const double GravityTauS = 0.22;                       // low-pass that separates gravity from a flick

    double _nx, _ny; int _neutralN;
    double _gx, _gy, _gz; bool _hasGravity;
    bool _armed = true; long _quietSince; long _lastFlick = long.MinValue / 2; long _lastMs = long.MinValue / 2;

    public bool Calibrated { get; private set; }
    public double RollG { get; private set; }
    public double PitchG { get; private set; }

    /// <summary>Forget the rest pose and the gesture state (pad connected/reconnected, motion gone).</summary>
    public void Reset()
    {
        _nx = _ny = 0; _neutralN = 0; Calibrated = false;
        _gx = _gy = _gz = 0; _hasGravity = false;
        _armed = true; _quietSince = 0; _lastFlick = long.MinValue / 2; _lastMs = long.MinValue / 2;
        RollG = PitchG = 0;
    }

    /// <summary>Feed one motion frame (about 60 per second) with its time in milliseconds; returns the FX amounts of this frame.</summary>
    public MotionOutput Update(RemoteMotion m, long nowMs)
    {
        double dt = _lastMs == long.MinValue / 2 ? 1 / 60.0 : Math.Clamp((nowMs - _lastMs) / 1000.0, 0.001, 0.05);
        _lastMs = nowMs;
        double ax = m.AX / RemoteMotion.AccelCountsPerG, ay = m.AY / RemoteMotion.AccelCountsPerG, az = m.AZ / RemoteMotion.AccelCountsPerG;
        double gMag = Math.Sqrt(ax * ax + ay * ay + az * az);
        if (!Calibrated)
        {
            // rest pose: still pad, gravity-sized reading. Six frames average the sensor noise.
            double gyro = Math.Abs(m.GX) + Math.Abs(m.GY) + Math.Abs(m.GZ);
            if (gyro > StillGyro || gMag < 0.6 || gMag > 1.4) return MotionOutput.None;
            _neutralN++; _nx += (ax - _nx) / _neutralN; _ny += (ay - _ny) / _neutralN;
            if (!_hasGravity) { _gx = ax; _gy = ay; _gz = az; _hasGravity = true; }
            if (_neutralN >= NeutralFrames) { Calibrated = true; _quietSince = nowMs; }
            return MotionOutput.None;
        }
        // gravity low-pass, then the dynamic part of the acceleration (the flick signal)
        if (!_hasGravity) { _gx = ax; _gy = ay; _gz = az; _hasGravity = true; }
        double a = 1 - Math.Exp(-dt / GravityTauS);
        _gx += (ax - _gx) * a; _gy += (ay - _gy) * a; _gz += (az - _gz) * a;
        double dx = ax - _gx, dy = ay - _gy, dz = az - _gz;
        double dyn = Math.Sqrt(dx * dx + dy * dy + dz * dz);

        // tilt: gravity moved sideways (X) or forward/back (Y) away from the learned rest pose
        RollG = ax - _nx; PitchG = ay - _ny;
        FlickDirection flick = FlickDirection.None;
        if (_armed)
        {
            if (dyn >= FlickOn && nowMs - _lastFlick >= FlickCooldownMs)
            {
                double axm = Math.Abs(dx), aym = Math.Abs(dy), azm = Math.Abs(dz);
                flick = axm >= aym && axm >= azm ? (dx > 0 ? FlickDirection.Right : FlickDirection.Left)
                    : aym >= azm ? (dy > 0 ? FlickDirection.Forward : FlickDirection.Back)
                    : dz > 0 ? FlickDirection.Up : FlickDirection.Down;
                _armed = false; _lastFlick = nowMs; _quietSince = nowMs;
            }
        }
        else if (dyn < FlickOff && nowMs - _lastFlick >= FlickCooldownMs && nowMs - _quietSince >= FlickArmMs)
        {
            _armed = true;   // re-arm only after the cooldown AND a quiet gap, so the stop of a flick never fires the opposite one
        }
        return new MotionOutput(Tilt(RollG), Tilt(PitchG), flick);
    }

    /// <summary>Lean in g -> -1..1 effect amount: nothing inside the deadzone, smooth S-curve, full effect at TiltFull.</summary>
    public static double Tilt(double g)
    {
        double a = Math.Abs(g);
        if (a <= TiltDeadzone) return 0;
        double t = Math.Clamp((a - TiltDeadzone) / (TiltFull - TiltDeadzone), 0, 1);
        t = t * t * (3 - 2 * t);
        return Math.Sign(g) * t;
    }
}
