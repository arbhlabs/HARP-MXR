namespace MixDock.Platform;

/// <summary>Linux: Wayland has no global-hotkey API for clients, so nothing is registered with the OS. The configured hotkey actions are reachable
/// as `harp-mxr --ctl <command>` (pause-all, ...), bound to a compositor keybind (labwc rc.xml) and routed to the same handler Windows uses.</summary>
public sealed class GlobalHotkeys : IDisposable
{
    public int BoundCount => 0;
    public GlobalHotkeys(IntPtr hwnd, Dictionary<string, string> mappings) { }
    public bool TryResolve(int id, out string action) { action = ""; return false; }
    public void Dispose() { }
}
