using System.Text.RegularExpressions;

namespace MixDock.Linux;

/// <summary>Environment switches that make a test instance run beside a live one (orchestrator contract):
/// HARP_MXR_NODE_PREFIX prefixes every PipeWire node we create and the ctl socket; HARP_MXR_OUTPUT forces the main output sink.</summary>
public static class LinuxEnv
{
    public const string DefaultPrefix = "harp_mxr";
    public static Func<string, string?> Env { get; set; } = n => Environment.GetEnvironmentVariable(n);

    public static string NodePrefix => Sanitize(Env("HARP_MXR_NODE_PREFIX"));
    /// <summary>Sink node.name forced by HARP_MXR_OUTPUT, or null. When set, a missing sink is an error, never a fallback.</summary>
    public static string? ForcedOutput { get { var v = Env("HARP_MXR_OUTPUT")?.Trim(); return string.IsNullOrEmpty(v) ? null : v; } }
    public static string OutNode => NodePrefix + "_out";
    public static string CueNode => NodePrefix + "_cue";
    public static string DeckSink(int deck) => $"{NodePrefix}_deck_{(char)('a' + deck)}";
    public static string DeckSinkDescription(int deck) => $"HARP MXR deck {(char)('A' + deck)}";

    public static string Sanitize(string? prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix)) return DefaultPrefix;
        var s = Regex.Replace(prefix.Trim(), "[^A-Za-z0-9_.-]", "_");
        return s.Length == 0 ? DefaultPrefix : s;
    }

    static readonly Regex OwnNode = new(@"(^|[._-])mxr([._-]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// <summary>True for a node that belongs to any instance of this app (any prefix containing "mxr").</summary>
    public static bool IsOwnNodeName(string? nodeName) => !string.IsNullOrEmpty(nodeName) && (OwnNode.IsMatch(nodeName) || nodeName.StartsWith(NodePrefix + "_", StringComparison.Ordinal));
    public static bool IsOwnDeckSink(string? nodeName) => IsOwnNodeName(nodeName) && nodeName!.Contains("_deck_", StringComparison.OrdinalIgnoreCase);
}

/// <summary>XDG base directories (pure: the environment is injected so tests can pin it).</summary>
public static class XdgPaths
{
    public const string AppDir = "HARP-MXR";
    static string Home(Func<string, string?> env) => env("HOME") is { Length: > 0 } h ? h : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string Abs(string? v) => !string.IsNullOrWhiteSpace(v) && Path.IsPathRooted(v) ? v : "";

    public static string ConfigHome(Func<string, string?> env) => Abs(env("XDG_CONFIG_HOME")) is { Length: > 0 } c ? c : Path.Combine(Home(env), ".config");
    public static string DataHome(Func<string, string?> env) => Abs(env("XDG_DATA_HOME")) is { Length: > 0 } c ? c : Path.Combine(Home(env), ".local", "share");
    public static string ConfigDir(Func<string, string?> env) => Path.Combine(ConfigHome(env), AppDir);
    public static string DataDir(Func<string, string?> env) => Path.Combine(DataHome(env), AppDir);
    public static string RuntimeDir(Func<string, string?> env)
    {
        var r = Abs(env("XDG_RUNTIME_DIR"));
        return r.Length > 0 ? r : Path.Combine(Path.GetTempPath(), "harp-mxr-" + Environment.UserName);
    }
    /// <summary>harp-mxr.sock for the default prefix, otherwise &lt;prefix&gt;.sock.</summary>
    public static string SocketPath(Func<string, string?> env, string prefix)
        => Path.Combine(RuntimeDir(env), (prefix == LinuxEnv.DefaultPrefix ? "harp-mxr" : prefix) + ".sock");
    public static string SocketPath() => SocketPath(LinuxEnv.Env, LinuxEnv.NodePrefix);
    /// <summary>harp-mxr-pad.sock: the remote pad socket (the HARP TV remote forwards the GameSir pad state here, see RemotePad).</summary>
    public static string PadSocketPath(Func<string, string?> env, string prefix)
        => Path.Combine(RuntimeDir(env), (prefix == LinuxEnv.DefaultPrefix ? "harp-mxr" : prefix) + "-pad.sock");
    public static string PadSocketPath() => PadSocketPath(LinuxEnv.Env, LinuxEnv.NodePrefix);
}
