using MixDock.Settings;

namespace MixDock.Linux;

public static class LinuxSettingsApply
{
    /// <summary>Copies the Linux-only config keys into the static settings the platform layer reads.</summary>
    public static void Apply(AppConfig c)
    {
        LinuxSettings.NeverCapture = (c.LinuxNeverCapture ?? new()).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        LinuxSettings.AllowBrowserLaunch = c.LinuxAllowBrowserLaunch;
    }
}
