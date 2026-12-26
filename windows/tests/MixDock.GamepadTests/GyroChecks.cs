using System.Text;
using MixDock.Platform;
using MixDock.Settings;

/// <summary>2026-12-27 GameSir motion checks: "HM" remote-pad packets v1/v2, tilt (roll/pitch) against a learned rest pose, flick
/// gestures with cooldown, and "no motion = no FX". Pure classes only, no hardware.</summary>
internal static class GyroChecks
{
    public static void Run(Action<bool, string> check)
    {
        Packets(check);
        Tilt(check);
        Flicks(check);
        Config(check);
    }

    private static byte[] Packet(int version, byte seq, PadButton buttons, byte lt, byte rt, short lx, short ly, short rx, short ry, RemoteMotion? motion = null)
    {
        var b = new byte[version == 2 ? RemotePacket.SizeV2 : RemotePacket.SizeV1];
        Encoding.ASCII.GetBytes("HM").CopyTo(b, 0);
        b[2] = (byte)version; b[3] = seq;
        BitConverter.GetBytes((ushort)buttons).CopyTo(b, 4);
        b[6] = lt; b[7] = rt;
        BitConverter.GetBytes(lx).CopyTo(b, 8); BitConverter.GetBytes(ly).CopyTo(b, 10);
        BitConverter.GetBytes(rx).CopyTo(b, 12); BitConverter.GetBytes(ry).CopyTo(b, 14);
        if (version == 2 && motion is { } m)
        {
            short[] s = { (short)m.GX, (short)m.GY, (short)m.GZ, (short)m.AX, (short)m.AY, (short)m.AZ };
            for (int i = 0; i < 6; i++) BitConverter.GetBytes(s[i]).CopyTo(b, RemotePacket.MotionOffset + i * 2);
        }
        return b;
    }

    private static void Packets(Action<bool, string> check)
    {
        var v1 = Packet(1, 7, PadButton.A | PadButton.RightShoulder, 12, 34, 1000, -2000, 3000, -32768);
        bool ok = RemotePacket.TryParse(v1, v1.Length, out var f1, out bool q1);
        check(ok && !q1 && f1.Version == 1 && f1.Seq == 7 && f1.Buttons == (ushort)(PadButton.A | PadButton.RightShoulder) && f1.LT == 12 && f1.RT == 34
            && f1.LX == 1000 && f1.LY == -2000 && f1.RX == 3000 && f1.RY == -32767 && !f1.HasMotion, "remote pad packet v1: buttons, triggers, sticks; LY -32768 clamps to -32767; no motion");
        var motion = new RemoteMotion(160, -320, 48, 0, 4096, 8192);
        var v2 = Packet(2, 9, PadButton.X, 0, 255, -500, 600, 0, 0, motion);
        ok = RemotePacket.TryParse(v2, v2.Length, out var f2, out _);
        check(ok && f2.Version == 2 && f2.HasMotion && f2.Motion == motion && f2.Buttons == (ushort)PadButton.X && f2.RT == 255,
            "remote pad packet v2: same pad fields + six int16 motion (gyro xyz, accel xyz)");
        var shortV2 = new byte[RemotePacket.SizeV1 + 4];
        Array.Copy(v2, shortV2, shortV2.Length);
        check(RemotePacket.TryParse(shortV2, shortV2.Length, out var f2s, out _) && f2s.Version == 2 && !f2s.HasMotion,
            "a short v2 packet still drives the pad, just without motion");
        check(!RemotePacket.TryParse(v1, 10, out _, out _) && !RemotePacket.TryParse(v1, 0, out _, out _), "truncated or empty packet is ignored");
        var bad = (byte[])v1.Clone(); bad[0] = (byte)'X';
        check(!RemotePacket.TryParse(bad, bad.Length, out _, out _), "wrong magic is ignored");
        var v9 = (byte[])v1.Clone(); v9[2] = 9;
        check(!RemotePacket.TryParse(v9, v9.Length, out _, out _), "unknown version is ignored");
        var quit = Encoding.ASCII.GetBytes("HQ\x01\x05");
        check(RemotePacket.TryParse(quit, quit.Length, out _, out bool qq) && qq, "HQ is the quit packet");
        check(Gamepad.SlotCount == 5 && Gamepad.SlotOf(PadRole.FxPad) == -1, "five pad slots (0-3 SDL pads, 4 remote pad)");
    }

    private static void Tilt(Action<bool, string> check)
    {
        var g = new GyroFx(); g.Reset();
        long t = 0;
        const int g1 = (int)RemoteMotion.AccelCountsPerG;
        // still, flat: accel z = 1 g; small gyro bias is fine (well under the still limit)
        for (int i = 0; i < 8; i++) { g.Update(new RemoteMotion(20, -30, 10, 0, 0, g1), t); t += 16; }
        check(g.Calibrated, "rest pose learned from six still frames");
        var rest = g.Update(new RemoteMotion(20, -30, 10, 0, 0, g1), t);
        check(rest.Roll == 0 && rest.Pitch == 0 && rest.Flick == FlickDirection.None, "pad still at rest: no FX at all");
        var o = g.Update(new RemoteMotion(0, 0, 0, (int)(0.05 * g1), 0, g1), t += 16);
        check(o.Roll == 0, "lean inside the deadzone (about 3 degrees) does nothing");
        o = g.Update(new RemoteMotion(0, 0, 0, (int)(0.42 * g1), 0, g1), t += 16);
        check(o.Roll > 0.95 && o.Pitch == 0, "lean right side down by 25 degrees: roll = full effect");
        o = g.Update(new RemoteMotion(0, 0, 0, (int)(-0.42 * g1), 0, g1), t += 16);
        check(o.Roll < -0.95, "lean left side down: roll the other way");
        o = g.Update(new RemoteMotion(0, 0, 0, 0, (int)(0.21 * g1), g1), t += 16);
        check(o.Pitch > 0.2 && o.Pitch < 0.8 && o.Roll == 0, "lean forward half way: pitch is a smooth part of the range");
        o = g.Update(new RemoteMotion(0, 0, 0, 0, (int)(-0.42 * g1), g1), t += 16);
        check(o.Pitch < -0.95, "lean back: negative pitch");
        check(GyroFx.Tilt(0) == 0 && GyroFx.Tilt(1) == 1 && GyroFx.Tilt(-1) == -1 && Math.Abs(GyroFx.Tilt(0.245) - 0.5) < 0.01, "tilt curve: 0 at rest, 0.5 half way, 1 at full, symmetric");
    }

    private static void Flicks(Action<bool, string> check)
    {
        const int g1 = (int)RemoteMotion.AccelCountsPerG;
        var g = new GyroFx(); g.Reset();
        long t = 0;
        void Still(int n) { for (int i = 0; i < n; i++) { g.Update(new RemoteMotion(0, 0, 0, 0, 0, g1), t); t += 16; } }
        Still(8);
        check(g.Calibrated, "flick test: rest pose ready");
        var push = g.Update(new RemoteMotion(0, 0, 0, (int)(1.2 * g1), 0, g1), t += 16);
        check(push.Flick == FlickDirection.Right, "a fast push to the right is a Right flick");
        var next = g.Update(new RemoteMotion(0, 0, 0, (int)(1.2 * g1), 0, g1), t += 16);
        check(next.Flick == FlickDirection.None, "the same movement fires once (not every frame)");
        t += GyroFx.FlickCooldownMs;
        Still(8);
        var left = g.Update(new RemoteMotion(0, 0, 0, (int)(-1.2 * g1), 0, g1), t += 16);
        check(left.Flick == FlickDirection.Left, "a fast push to the left is a Left flick");
        Still(24);
        var fwd = g.Update(new RemoteMotion(0, 0, 0, 0, (int)(1.2 * g1), g1), t += 16);
        check(fwd.Flick == FlickDirection.Forward, "push away along Y: Forward flick");
        Still(24);
        var back = g.Update(new RemoteMotion(0, 0, 0, 0, (int)(-1.2 * g1), g1), t += 16);
        check(back.Flick == FlickDirection.Back, "pull back along Y: Back flick");
        Still(24);
        var up = g.Update(new RemoteMotion(0, 0, 0, 0, 0, (int)(1.2 * g1) + g1), t += 16);
        check(up.Flick == FlickDirection.Up, "lift up along Z: Up flick");
        Still(24);
        var down = g.Update(new RemoteMotion(0, 0, 0, 0, 0, g1 - (int)(1.2 * g1)), t += 16);
        check(down.Flick == FlickDirection.Down, "push down along Z: Down flick");
        Still(24);
        var small = g.Update(new RemoteMotion(0, 0, 0, (int)(0.4 * g1), 0, g1), t += 16);
        check(small.Flick == FlickDirection.None, "a gentle move below 0.55 g is not a flick");
        Still(24);
        // cooldown: a second flick right after a flick is held back until the cooldown and quiet gap have passed
        var first = g.Update(new RemoteMotion(0, 0, 0, (int)(1.2 * g1), 0, g1), t += 16);
        bool fired = first.Flick == FlickDirection.Right;
        g.Update(new RemoteMotion(0, 0, 0, 0, 0, g1), t += 16);
        var quick = g.Update(new RemoteMotion(0, 0, 0, (int)(-1.2 * g1), 0, g1), t += 16);
        check(fired && quick.Flick == FlickDirection.None, "no second flick inside the cooldown / without a quiet gap");
        // no motion data: a detector that never sees motion stays silent
        var silent = new GyroFx(); silent.Reset();
        bool any = false;
        for (int i = 0; i < 30; i++) { var o = silent.Update(RemoteMotion.Zero, i * 16L); any |= o != MotionOutput.None; }
        check(!any, "zero motion frames never produce an FX");
    }

    private static void Config(Action<bool, string> check)
    {
        var fresh = AppConfig.Fresh();
        check(fresh.GyroFx, "GyroFx is on by default config");
        var off = AppConfig.FromJson("{\"GyroFx\": false}");
        check(!off.GyroFx, "GyroFx can be switched off in config.json");
    }
}
