using MixDock.Linux;

namespace MixDock;

/// <summary>Where HARP//MXR keeps its settings and logs on Linux (XDG): settings (config.json, controller profiles) in $XDG_CONFIG_HOME/HARP-MXR,
/// logs, waveform memory and the track cache in $XDG_DATA_HOME/HARP-MXR. There is no old "MixDock" folder to migrate.</summary>
public static class DataFolder
{
    public const string Name = "HARP-MXR", OldName = "MixDock";

    public static string Resolve(Environment.SpecialFolder root) =>
        root == Environment.SpecialFolder.ApplicationData ? XdgPaths.ConfigDir(LinuxEnv.Env) : XdgPaths.DataDir(LinuxEnv.Env);
}
