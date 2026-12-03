namespace FAMusic;
// Osama 2 Dec 2026 23:3x PST (thread 1567745029781454889): "In mod settings we should have an option to use vanilla or mod voicelines.
// Chinese faction obviously is always on." Voice lines are their own setting, "Mod" or "Game", no longer tied to the music pack
// (before 1.5.7, picking Game soundtrack also switched the C&C lines off). China units always speak FA lines: those come from the
// runtime's ChinaVoice, which never reads this setting.
internal static class VoicePolicy
{
    public const string Mod = "Mod", Game = "Game";
    public static bool UseCustom(string voiceMode) => voiceMode != Game;
    public static string Next(string voiceMode) => UseCustom(voiceMode) ? Game : Mod;
}
