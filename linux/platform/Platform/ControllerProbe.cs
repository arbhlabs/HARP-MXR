using System.Text;
using MixDock.Linux;

namespace MixDock.Platform;

/// <summary>Read-only controller inventory on Linux: the SDL game controllers behind the four slots. Same record shapes as Windows.</summary>
public static class ControllerProbe
{
    public sealed record XInputSlot(int Slot, bool Connected, ushort Vendor, ushort Product, ushort Version, byte SubType, ushort Buttons);
    public sealed record RawController(string Name, ushort Vendor, ushort Product, int Buttons, int Axes, int Switches, bool IsWireless, string Id);
    public sealed record HidDevice(string Path, ushort Vendor, ushort Product, ushort UsagePage, ushort Usage, int Buttons, int Values, string Product_);

    public static (ushort Vendor, ushort Product)? SlotIdentity(int slot)
    {
        var id = SdlPads.Identity(slot);
        if (id.Length != 9) return null;
        return (Convert.ToUInt16(id[..4], 16), Convert.ToUInt16(id[5..], 16));
    }

    public static List<XInputSlot> XInputSlots()
    {
        var list = new List<XInputSlot>();
        for (int i = 0; i < 4; i++)
        {
            var (ok, st) = SdlPads.Read(i);
            var id = SlotIdentity(i);
            list.Add(new XInputSlot(i, ok, id?.Vendor ?? 0, id?.Product ?? 0, 0, 0, ok ? (ushort)st.Gamepad.Buttons : (ushort)0));
        }
        return list;
    }

    public static List<RawController> RawControllers(int waitMs = 600)
        => XInputSlots().Where(s => s.Connected).Select(s => new RawController(SdlPads.NameOf(s.Slot), s.Vendor, s.Product, 15, 6, 0, false, $"{s.Vendor:X4}:{s.Product:X4}")).ToList();

    public static List<HidDevice> HidGameDevices() => new();

    public static string Snapshot(int rawWaitMs = 600)
    {
        var sb = new StringBuilder();
        sb.AppendLine("SDL game controller slots:");
        foreach (var s in XInputSlots())
            sb.AppendLine(s.Connected ? $"  slot {s.Slot}: {SdlPads.NameOf(s.Slot)}  VID {s.Vendor:X4} PID {s.Product:X4}" : $"  slot {s.Slot}: empty");
        sb.AppendLine(ExtraButtons.Describe());
        return sb.ToString();
    }
}
