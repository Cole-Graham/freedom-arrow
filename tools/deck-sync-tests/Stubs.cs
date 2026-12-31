namespace BAModManager.Core;
static class Loc { public static string T(string s, params object[] a) => a.Length == 0 ? s : string.Format(s, a); }
static class AppSettings { public static string FolderPath = ""; }
static class ManagerConfig { public const string SteamAppId = "1604270"; }
static class GameLocator { public static string? FindSteamAppId(string d) => null; }
static class LinuxSteam { public static bool IsWine => false; public static string? ProtonDecks(string? g, string a) => TestFolder.Decks; public static IEnumerable<string> SteamRoots() => Array.Empty<string>(); }
static class TestFolder { public static string? Decks; }
