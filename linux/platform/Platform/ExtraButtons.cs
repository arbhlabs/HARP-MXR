using MixDock.Linux;

namespace MixDock.Platform;

/// <summary>
/// Extra controller buttons that the standard Xbox layout does not carry (back paddles, extra top buttons), read through SDL: paddles 1-4, Misc1 and any
/// raw joystick button the controller mapping leaves unbound become Extra1..Extra8. The same duplicate filter as Windows (ExtraButtonLogic) ignores a raw
/// button that changes together with a standard one. UI thread only.
/// </summary>
public static class ExtraButtons
{
    public const int StandardCount = ExtraButtonLogic.StandardCount;
    private sealed class Device
    {
        public bool[] Previous = new bool[ExtraButtonLogic.StandardCount + ExtraButtonLogic.MaxExtra];
        public readonly HashSet<int> Aliases = new(), Confirmed = new();
        public PadButton LastXInput; public int PendingIndex = -1;
    }
    private static readonly Dictionary<int, Device> BySlot = new();
    private static bool _installed;
    public static string LastError { get; private set; } = "";

    public static void Install()
    {
        if (_installed) return;
        _installed = true;
        Gamepad.ExtraSource = Read;
    }

    /// <summary>Extra buttons held right now on the pad in <paramref name="slot"/>.</summary>
    public static PadButton Read(int slot, string id, PadButton xinput)
    {
        try
        {
            var raw = SdlPads.ExtraRaw(slot);
            if (raw.Length == 0) { BySlot.Remove(slot); return 0; }
            if (!BySlot.TryGetValue(slot, out var dev)) BySlot[slot] = dev = new Device();
            return ExtraButtonLogic.Classify(raw, dev.Previous, dev.Aliases, dev.Confirmed, ref dev.PendingIndex, ref dev.LastXInput, xinput);
        }
        catch (Exception ex) { if (LastError.Length == 0) { LastError = ex.Message; Log.Write("extra buttons read: " + ex.Message); } return 0; }
    }

    /// <summary>Live raw state for the diagnostics view.</summary>
    public static string Describe()
    {
        try
        {
            var lines = new List<string>();
            for (int s = 0; s < 4; s++)
            {
                var raw = SdlPads.ExtraRaw(s); if (raw.Length == 0) continue;
                var down = Enumerable.Range(StandardCount, raw.Length - StandardCount).Where(i => raw[i]).Select(i => $"Extra{i - StandardCount + 1}");
                BySlot.TryGetValue(s, out var dev);
                lines.Add($"slot {s} {SdlPads.NameOf(s)} {SdlPads.Identity(s)}: held now [{string.Join(",", down)}]; ignored duplicates [{string.Join(",", dev?.Aliases ?? new HashSet<int>())}]");
            }
            return lines.Count == 0 ? "No SDL controller with extra buttons is connected." : string.Join("\n", lines);
        }
        catch (Exception ex) { return "SDL error: " + ex.Message; }
    }
}
