using System.Text;

namespace MixDock.Platform;

/// <summary>Turns the Windows hotkey table (AppConfig.Hotkeys, "Ctrl+Alt+Shift+Left" -> "Crossfader-") into labwc rc.xml keybinds that call
/// `harp-mxr --ctl action &lt;Name&gt;`. Pure: no file, config or environment access, so it can be tested without a window.</summary>
public static class LabwcKeybinds
{
    /// <summary>"Ctrl+Alt+Shift+Left" -> "C-A-S-Left". False for a combination labwc cannot express (no modifier, unknown key, two keys).</summary>
    public static bool TryConvert(string combo, out string key)
    {
        key = "";
        var mods = new List<string>(); string? name = null;
        foreach (var raw in combo.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (raw.ToUpperInvariant())
            {
                case "CTRL": case "CONTROL": if (!mods.Contains("C")) mods.Add("C"); break;
                case "ALT": if (!mods.Contains("A")) mods.Add("A"); break;
                case "SHIFT": if (!mods.Contains("S")) mods.Add("S"); break;
                case "WIN": case "SUPER": case "META": if (!mods.Contains("W")) mods.Add("W"); break;
                default:
                    if (name != null || KeySym(raw) is not { } ks) return false;
                    name = ks; break;
            }
        }
        if (name == null || mods.Count == 0) return false;   // Windows registers nothing without a modifier either
        mods.Sort((a, b) => Array.IndexOf(ModOrder, a).CompareTo(Array.IndexOf(ModOrder, b)));
        key = string.Join('-', mods.Append(name));
        return true;
    }
    static readonly string[] ModOrder = { "C", "A", "S", "W" };

    /// <summary>Windows key name (System.Windows.Forms.Keys spelling) to an xkb keysym name, or null.</summary>
    static string? KeySym(string n)
    {
        if (n.Length == 1 && char.IsAsciiLetter(n[0])) return n.ToLowerInvariant();
        if (n.Length == 1 && char.IsAsciiDigit(n[0])) return n;
        if (n.Length == 2 && n[0] is 'D' or 'd' && char.IsAsciiDigit(n[1])) return n[1].ToString();   // Keys.D1
        if (n.Length is 2 or 3 && n[0] is 'F' or 'f' && int.TryParse(n.AsSpan(1), out int f) && f is >= 1 and <= 24) return "F" + f;
        if (n.StartsWith("NumPad", StringComparison.OrdinalIgnoreCase) && n.Length == 7 && char.IsAsciiDigit(n[6])) return "KP_" + n[6];
        return n.ToLowerInvariant() switch
        {
            "left" => "Left", "right" => "Right", "up" => "Up", "down" => "Down",
            "space" => "space", "tab" => "Tab", "enter" or "return" => "Return", "escape" or "esc" => "Escape",
            "back" or "backspace" => "BackSpace", "delete" or "del" => "Delete", "insert" or "ins" => "Insert",
            "home" => "Home", "end" => "End", "pageup" or "prior" => "Page_Up", "pagedown" or "next" => "Page_Down",
            "oemcomma" or "comma" => "comma", "oemperiod" or "period" => "period", "oemminus" or "minus" => "minus",
            "oemplus" or "plus" => "equal", "add" => "KP_Add", "subtract" => "KP_Subtract", "multiply" => "KP_Multiply", "divide" => "KP_Divide",
            "oemopenbrackets" => "bracketleft", "oem6" or "oemclosebrackets" => "bracketright",
            "oem1" or "oemsemicolon" => "semicolon", "oem2" or "oemquestion" => "slash", "oem5" or "oempipe" => "backslash",
            "oemtilde" or "oem3" => "grave", "oem7" or "oemquotes" => "apostrophe",
            _ => null,
        };
    }

    /// <summary>The `harp-mxr --ctl ...` arguments for an action name: PauseAll has its own command, everything else goes through `action`.</summary>
    public static string CtlArgs(string action) => action == "PauseAll" ? "--ctl pause-all" : "--ctl action " + action;

    static bool SafeArg(string s) => s.Length > 0 && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or ':' or '+' or '-' or '_');

    /// <summary>One `&lt;keybind&gt;` line per convertible hotkey, in table order. Unusable entries come back in <paramref name="skipped"/> with the reason.</summary>
    public static List<string> Build(IEnumerable<KeyValuePair<string, string>> hotkeys, string exePath, out List<string> skipped)
    {
        skipped = new();
        var lines = new List<string>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string exe = exePath.Any(c => char.IsWhiteSpace(c) || c is '\'' or '"') ? "'" + exePath.Replace("'", "'\''") + "'" : exePath;
        foreach (var (combo, action) in hotkeys)
        {
            if (!SafeArg(action)) { skipped.Add($"{combo}: action name '{action}' is not usable in a command"); continue; }
            if (!TryConvert(combo, out var key)) { skipped.Add($"{combo}: no labwc spelling for this key combination"); continue; }
            if (!seen.Add(key)) { skipped.Add($"{combo}: same key as an earlier hotkey ({key})"); continue; }
            lines.Add($"<keybind key=\"{Esc(key)}\"><action name=\"Execute\" command=\"{Esc(exe + " " + CtlArgs(action))}\"/></keybind>");
        }
        return lines;
    }

    static string Esc(string s) => s.Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>The text `harp-mxr --print-labwc-keybinds` prints on stdout.</summary>
    public static string Print(IEnumerable<KeyValuePair<string, string>> hotkeys, string exePath, TextWriter? log = null)
    {
        var lines = Build(hotkeys, exePath, out var skipped);
        foreach (var s in skipped) log?.WriteLine("skipped hotkey " + s);
        var sb = new StringBuilder();
        foreach (var l in lines) sb.Append(l).Append('\n');
        return sb.ToString();
    }
}
