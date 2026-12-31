using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace BAModManager.Core;

/// <summary>
/// Lateralus 31 Dec 2026: PLAY starts the game's exe itself, so Steam's "update before launch" is skipped, and a player whose Steam does
/// not update in the background stays on an old game, where the mod turns itself off. PLAY asks here first.
/// </summary>
public static class GameVersion
{
    /// <summary>
    /// True only when both are sure: the game code is not the one the installed mod needs, and Steam's build number is lower than the
    /// needed one. A newer game, a game without a Steam record or an unreadable file gives false; then the message in the game's menu tells.
    /// </summary>
    public static bool TooOld(string gameDir)
    {
        try
        {
            var pin = JsonNode.Parse(File.ReadAllText(Path.Combine(gameDir, "UserData", "FreedomArrow", "compatibility.json")))!;
            var code = (string)pin["game_assembly_sha256"]!;
            // Freedom Arrow up to 1.0.0d has no "steam_build"; these are its game files (1.5.0.2).
            var needed = (long?)pin["steam_build"] ?? (code.StartsWith("b0c539d983b6") ? 27569374 : null);
            if (needed == null || GameLocator.FindSteamBuild(gameDir) is not long installed || installed >= needed) return false;
            using var file = File.OpenRead(Path.Combine(gameDir, "GameAssembly.dll"));
            if (Convert.ToHexString(SHA256.HashData(file)).Equals(code, StringComparison.OrdinalIgnoreCase)) return false;
            NetDiagnostics.Append($"{AppInfo.FullName}: PLAY stopped: Broken Arrow is too old (Steam build {installed}, the mod needs {needed})");
            return true;
        }
        catch (Exception ex)
        {
            NetDiagnostics.Append($"{AppInfo.FullName}: game version not checked: {ex.Message}");
            return false;
        }
    }
}
