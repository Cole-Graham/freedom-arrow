using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace BAModManager.Core;

/// <summary>
/// Launcher 1.1.21 (Osama 29 Nov 2026 04:3x PST, thread 1567745029781454889: "when we have our launcher set to play vanilla, why don't we just
/// set the hanger to basic hanger"). Freedom Arrow 0.9.8 adds the hangar "BasicHangarIndoors" and saves it as the game's chosen hangar
/// (PlayerPrefs "hangar_environment_h…"). Vanilla has no such hangar and stays on its blue main menu. Before "Play vanilla" starts the game,
/// a saved Freedom Arrow hangar goes back to the game's own Basic Hangar ("HangarMain"). Windows: the game's registry key. Linux/Proton: the
/// launcher runs in its own Wine prefix, so the game prefix's user.reg is edited (only while the game is closed, which PLAY checks).
/// Any failure is logged and skipped: it never blocks Play vanilla.
/// </summary>
public static class VanillaPrefs
{
    const string Key = @"Software\SteelBalalaikaStudio\BrokenArrow";
    const string Prefix = "hangar_environment_h";
    const string Safe = "HangarMain";
    static readonly string[] Ours = { "BasicHangarIndoors" };

    public static void ResetHangar(string? gameDir, Action<string> log)
    {
        try
        {
            if (LinuxSteam.IsWine) ResetUserReg(gameDir, log);
            else ResetRegistry(log);
        }
        catch (Exception e) { log("Vanilla hangar reset skipped: " + e.Message); }
    }

    static void ResetRegistry(Action<string> log)
    {
        using var k = Registry.CurrentUser.OpenSubKey(Key, true);
        if (k == null) return;
        foreach (var n in k.GetValueNames())
        {
            if (!n.StartsWith(Prefix, StringComparison.Ordinal)) continue;
            if (k.GetValue(n) is byte[] b && Ours.Contains(Encoding.UTF8.GetString(b).TrimEnd('\0')))
            {
                k.SetValue(n, Encoding.UTF8.GetBytes(Safe + "\0"), RegistryValueKind.Binary);
                log($"Vanilla: saved hangar set back to {Safe} ({n}).");
            }
        }
    }

    /// <summary>steamapps/common/broken_arrow -> steamapps/compatdata/1604270/pfx/user.reg</summary>
    public static string? UserReg(string? gameDir, string appId = "1604270")
    {
        if (gameDir == null) return null;
        var dir = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameDir)));
        if (dir.Parent?.Name.Equals("common", StringComparison.OrdinalIgnoreCase) != true || dir.Parent.Parent == null) return null;
        var reg = Path.Combine(dir.Parent.Parent.FullName, "compatdata", appId, "pfx", "user.reg");
        return File.Exists(reg) ? reg : null;
    }

    static void ResetUserReg(string? gameDir, Action<string> log)
    {
        var reg = UserReg(gameDir);
        if (reg == null) return;
        var text = File.ReadAllText(reg, Encoding.UTF8);
        var fixedText = FixUserReg(text, out int n);
        if (n == 0) return;
        var tmp = reg + ".fa-tmp";
        File.WriteAllText(tmp, fixedText, new UTF8Encoding(false));
        File.Copy(reg, reg + ".fa-backup", true);
        File.Move(tmp, reg, true);
        log($"Vanilla: saved hangar set back to {Safe} in the game's Proton settings ({n} value).");
    }

    /// <summary>Rewrites every "hangar_environment_h…"=hex:… value (with its "\" continuation lines) that holds one of our hangar names.</summary>
    public static string FixUserReg(string text, out int changed)
    {
        int n = 0;
        var rx = new Regex(@"^(""" + Prefix + @"\d+""=hex:)((?:[0-9a-fA-F]{2},?\\?\r?\n?\s*)+)", RegexOptions.Multiline);
        var result = rx.Replace(text, m =>
        {
            var hex = Regex.Matches(m.Groups[2].Value, "[0-9a-fA-F]{2}").Select(x => Convert.ToByte(x.Value, 16)).ToArray();
            var s = Encoding.UTF8.GetString(hex).TrimEnd('\0');
            if (!Ours.Contains(s)) return m.Value;
            n++;
            var nl = m.Groups[2].Value.EndsWith("\r\n") ? "\r\n" : m.Groups[2].Value.EndsWith("\n") ? "\n" : "";
            return m.Groups[1].Value + string.Join(",", Encoding.UTF8.GetBytes(Safe + "\0").Select(b => b.ToString("x2"))) + nl;
        });
        changed = n;
        return result;
    }
}
