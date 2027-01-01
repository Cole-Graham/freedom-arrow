using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using static BAModManager.Core.Loc;

namespace BAModManager.Core;

/// <summary>
/// The same decks for every Steam account on this PC (Lateralus, 31 December 2026: "as soon as I switch steam accounts on the same PC, all
/// decks from my other account are removed ... a way for the launcher to put them back"). Steam Cloud owns Decks\*.dek with all subfolders: at
/// a sign-in it takes the old account's files away and brings the new account's. The launcher keeps its own copy of both deck folders in
/// %AppData%\(launcher)\deck-sync. The first time another account is signed in, the player picks whose decks to use (Lateralus, 31 December 2026,
/// after his test: "Maybe the prompt should ask the player which account's decks should be used?"); after that the accounts that share follow
/// each other without a question, while the game is closed. With one account nothing in the deck folders is ever touched.
/// </summary>
public static class DeckSync
{
    /// <summary>OtherAccount = the decks used here before replace this account's; ThisAccount = the other way round; Both = put together; Apart = this account is left alone.</summary>
    public enum Choice { OtherAccount, ThisAccount, Both, Apart }
    /// <summary>Deck names (without .dek), Freedom Arrow decks first; and how many accounts use the first set already, how many are kept apart.</summary>
    public sealed record Offer(IReadOnlyList<string> OtherAccount, IReadOnlyList<string> ThisAccount, int Sharing, int Apart);

    /// <summary>Set by the launcher window; null = not decided, asked again at the next check.</summary>
    public static Func<Offer, Choice?> Choose { get; set; } = _ => null;

    private sealed class State
    {
        public string? Last { get; set; }
        /// <summary>Short hashes of the accounts, never the Steam IDs: those that use the same decks, and those the player keeps apart.</summary>
        public List<string> Shared { get; set; } = new();
        public List<string> Apart { get; set; } = new();
        /// <summary>side/file name -> every content seen on this PC. A cloud copy that is in here but is not the current one is an older version.</summary>
        public Dictionary<string, List<string>> Known { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly string[] Sides = { DeckGuard.Vanilla, DeckGuard.Mod };
#if FA_DEVCHANNEL
    // The player launcher's folder: one copy and one choice for both launchers, or the one that did not see the last game would bring old decks back.
    private static string Root => Path.Combine(Path.GetDirectoryName(AppSettings.FolderPath)!, "FreedomArrowLauncherDev45", "deck-sync");
#else
    private static string Root => Path.Combine(AppSettings.FolderPath, "deck-sync");
#endif
    private static string StateFile => Path.Combine(Root, "accounts.json");
    private static string Copy(string side) => Path.Combine(Root, side);

    /// <summary>The signed-in Steam account as a short hash; null when Steam is closed or nobody is signed in.</summary>
    public static Func<string?> Account { get; set; } = ReadAccount;

    private static string? ReadAccount()
    {
        try
        {
            string? id = null;
            if (LinuxSteam.IsWine)
            {
                foreach (var root in LinuxSteam.SteamRoots())
                {
                    var file = Path.Combine(root, "config", "loginusers.vdf");
                    if (!File.Exists(file)) continue;
                    id = Regex.Matches(File.ReadAllText(file), "\"(\\d{17})\"\\s*\\{([^}]*)\\}")
                        .FirstOrDefault(m => Regex.IsMatch(m.Groups[2].Value, "\"MostRecent\"\\s+\"1\"", RegexOptions.IgnoreCase))?.Groups[1].Value;
                    break;
                }
            }
            else
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess");
                if (key?.GetValue("ActiveUser") is int user && user != 0) id = user.ToString();
            }
            return id == null ? null : Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(id)))[..12];
        }
        catch { return null; }
    }

    /// <summary>Settings shows "Choose decks again" only on a PC with more than one account.</summary>
    public static bool MoreAccounts { get { var s = Load(); return s.Shared.Count + s.Apart.Count > 1; } }

    /// <summary>Forgets the choices: the decks that are there now are this account's, and the next other account is asked about again.</summary>
    public static void ChooseAgain() => Save(new State());

    /// <summary>
    /// Call only while the game is closed. <paramref name="watched"/>: the launcher just saw the game close, so what the folder holds now is what
    /// the player made of it (new, changed and deleted decks). Returns a line for the status bar when decks were changed.
    /// </summary>
    public static string? Run(bool watched, Func<string, bool> ask, Action<string> log)
    {
        try
        {
            if (Account() is not string account) return null;
            var s = Load();
            string? message = null;
            if (s.Last == null) { s.Shared.Add(account); watched = true; }   // first time: these are this account's decks
            else if (s.Last != account && !s.Shared.Contains(account) && !s.Apart.Contains(account))
            {
                var offer = new Offer(Names(Copy), Names(DeckGuard.Folder), s.Shared.Count, s.Apart.Count);
                Choice? choice = offer.OtherAccount.Count == 0 ? Choice.ThisAccount : Choose(offer);
                if (choice == null) return null;
                log($"Another Steam account, decks: {choice}");
                if (choice == Choice.Apart) s.Apart.Add(account);
                else
                {
                    s.Shared.Add(account);
                    foreach (var side in Sides) DeckGuard.Backup(side, log);
                    // Known content is never kept as a second deck, and is taken out where the shared decks do not have it.
                    if (choice == Choice.OtherAccount) foreach (var side in Sides) Note(s, side, DeckGuard.Hashes(DeckGuard.Folder(side)));
                    if (choice == Choice.ThisAccount) watched = true;
                    else message = Merge(s, log);
                }
            }
            else if (s.Shared.Contains(account) && s.Shared.Count > 1)
                message = s.Last != account ? Merge(s, log) : watched ? null : PutBackLost(s, ask, log, ref watched);
            if (s.Shared.Contains(account)) foreach (var side in Sides) Remember(s, side, watched);
            s.Last = account;
            Save(s);
            return message;
        }
        catch (Exception ex) { log(T("Decks of your Steam accounts: ") + ex.Message); return null; }
    }

    private static List<string> Names(Func<string, string?> folder) =>
        Sides.Reverse().SelectMany(side => DeckGuard.Hashes(folder(side)).Keys.OrderBy(n => n, StringComparer.OrdinalIgnoreCase)).Select(n => Path.GetFileNameWithoutExtension(n)).ToList();

    private static void Note(State s, string side, Dictionary<string, string> decks)
    {
        foreach (var (name, hash) in decks) if (Seen(s, side, name) is var seen && !seen.Contains(hash)) seen.Add(hash);
    }

    private static string? Merge(State s, Action<string> log)
    {
        int back = 0, newer = 0, both = 0, removed = 0;
        foreach (var side in Sides)
        {
            if (DeckGuard.Folder(side) is not string dir) continue;
            DeckGuard.Backup(side, log);
            var copy = DeckGuard.Hashes(Copy(side));
            var now = DeckGuard.Hashes(dir);
            if (copy.Count > 0) Directory.CreateDirectory(dir);
            foreach (var (name, hash) in copy)
            {
                var from = Path.Combine(Copy(side), name);
                if (!now.TryGetValue(name, out var there)) { File.Copy(from, Path.Combine(dir, name)); back++; }
                else if (there == hash) continue;
                else if (Seen(s, side, name).Contains(there)) { File.Copy(from, Path.Combine(dir, name), true); newer++; }
                else { File.Copy(from, FreeName(dir, name, copy)); both++; }   // another deck with the same name, or changed on another PC: keep both
            }
            // In this account's cloud, but deleted here while another account was signed in, or not part of the chosen decks. The zip made above still has it.
            foreach (var (name, hash) in now)
                if (!copy.ContainsKey(name) && copy.Count > 0 && Seen(s, side, name).Contains(hash)) { File.Delete(Path.Combine(dir, name)); removed++; }
        }
        log($"Decks merged after a Steam account change: {back} put back, {newer} updated, {both} kept under a second name, {removed} taken out");
        return back + newer + both + removed == 0 ? null : T("Decks changed with your Steam account: {0} put back, {1} updated, {2} taken out.", back + both, newer, removed);
    }

    /// <summary>Same account as last time, but decks are gone or are an older version, and the launcher did not see a game: Steam may have
    /// switched there and back. The player may also have deleted them, so this one is a question.</summary>
    private static string? PutBackLost(State s, Func<string, bool> ask, Action<string> log, ref bool sure)
    {
        var lost = new List<(string From, string To)>();
        foreach (var side in Sides)
        {
            if (DeckGuard.Folder(side) is not string dir) continue;
            var now = DeckGuard.Hashes(dir);
            foreach (var (name, hash) in DeckGuard.Hashes(Copy(side)))
                if (!now.TryGetValue(name, out var there) || there != hash && Seen(s, side, name).Contains(there))
                    lost.Add((Path.Combine(Copy(side), name), Path.Combine(dir, name)));
        }
        if (lost.Count == 0) return null;
        var names = string.Join(", ", lost.Take(8).Select(x => Path.GetFileNameWithoutExtension(x.To)).Distinct()) + (lost.Count > 8 ? ", …" : "");
        if (!ask(T("{0} decks are missing or older than last time: {1}\n\nPut them back? Press No if you deleted them yourself.", lost.Count, names))) { sure = true; return null; }
        foreach (var side in Sides) DeckGuard.Backup(side, log);
        foreach (var (from, to) in lost) { Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(from, to, true); }
        log($"Decks put back: {lost.Count}");
        return T("{0} decks put back.", lost.Count);
    }

    /// <summary>The launcher's copy becomes what the folder holds. An empty folder is only believed right after a game or a "No".</summary>
    private static void Remember(State s, string side, bool sure)
    {
        if (DeckGuard.Folder(side) is not string dir) return;
        var now = DeckGuard.Hashes(dir);
        var copy = DeckGuard.Hashes(Copy(side));
        if (now.Count == 0 && !sure) return;
        Directory.CreateDirectory(Copy(side));
        foreach (var (name, hash) in now)
        {
            if (!copy.TryGetValue(name, out var old) || old != hash) File.Copy(Path.Combine(dir, name), Path.Combine(Copy(side), name), true);
        }
        Note(s, side, now);
        foreach (var name in copy.Keys.Where(n => !now.ContainsKey(n))) File.Delete(Path.Combine(Copy(side), name));
    }

    private static List<string> Seen(State s, string side, string name)
    {
        var key = side + "/" + name;
        if (!s.Known.TryGetValue(key, out var list)) s.Known[key] = list = new List<string>();
        return list;
    }

    /// <summary>"Name (2).dek", as the game itself names a second deck.</summary>
    private static string FreeName(string dir, string name, Dictionary<string, string> copy)
    {
        for (int n = 2; ; n++)
        {
            var other = $"{Path.GetFileNameWithoutExtension(name)} ({n}).dek";
            if (!copy.ContainsKey(other) && !File.Exists(Path.Combine(dir, other))) return Path.Combine(dir, other);
        }
    }

    private static State Load()
    {
        try
        {
            if (!File.Exists(StateFile)) return new State();
            var s = JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile)) ?? new State();
            s.Known = new(s.Known, StringComparer.OrdinalIgnoreCase);
            return s;
        }
        catch { return new State(); }   // unreadable: starts again from the decks that are there
    }

    private static void Save(State s)
    {
        Directory.CreateDirectory(Root);
        File.WriteAllText(StateFile + ".tmp", JsonSerializer.Serialize(s));
        File.Move(StateFile + ".tmp", StateFile, true);
    }
}
