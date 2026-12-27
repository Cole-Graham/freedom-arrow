using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MelonLoader;
using MelonLoader.Utils;
namespace FreedomArrow;

// Stronger crash logging (Osama 29 Nov 2026 11:5x PST, thread 1567745029781454889: "we have a serious amount of bugs and crashes, we need to introduce
// stronger logging"). The regular upload (LogUpload.cs) misses the last minute before a crash, and the game's own log (GameLogs/Gamelog__*.log, where the
// game writes its errors; Broken Arrow writes no Player.log) was not sent at all, apart from spawn failures.
// 1. Every upload now carries the game log's errors and exceptions, grouped by message with a count and the first stack (GameErrors).
// 2. A marker file (UserData/FreedomArrow/diagnostics/last-session.json) records each session and is marked "quit" at a clean exit. When the next launch
//    finds a session that never quit (crash, freeze, Alt-F4, killed), it uploads a "crash report" under that session's name: the complete MelonLoader log
//    of that session (MelonLoader/Logs keeps a copy per session), the game log's errors and last 600 lines, and the game's crash-handler files
//    (LocalLow/SteelBalalaikaStudio/BrokenArrow/.sentry-native, minidump included) written after that session started. It replaces the cut-off copy on
//    the site, so ba-crash-scan shows the full end of the crashed session. Nothing runs during battle; the report is sent once, from the menu.
static class CrashReport
{
    sealed class Session
    {
        public string session { get; set; } = ""; public string day { get; set; } = ""; public string started { get; set; } = "";
        public string version { get; set; } = ""; public string player { get; set; } = ""; public string steamId { get; set; } = "";
        public string melonLog { get; set; } = ""; public string gameLog { get; set; } = ""; public string lastMap { get; set; } = "";
        public long match { get; set; } public bool quit { get; set; } public string startedUtc { get; set; } = "";
    }
    static string Marker=>Path.Combine(MelonEnvironment.UserDataDirectory,"FreedomArrow","diagnostics","last-session.json");
    static Session now, crashed; static string sentryDir=""; static bool sent;

    // Start of the game (LogUpload.Start): keep the previous session if it never quit, then record this one.
    public static void Start(string session,string day,string started,string version)
    {
        try { if (File.Exists(Marker) && JsonSerializer.Deserialize<Session>(File.ReadAllText(Marker)) is { quit: false } p && p.session.Length > 0) crashed = p; }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_CRASH_REPORT marker unreadable: " + e.Message); }
        try { foreach (var f in Directory.GetFiles(Path.GetDirectoryName(Marker)!, "melonlog-*.log")) if (crashed == null || f != Kept(crashed.session)) File.Delete(f); } catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_CRASH_REPORT old log copies: " + e.Message); }
        now = new Session { session = session, day = day, started = started, version = version, startedUtc = DateTime.UtcNow.ToString("o"), melonLog = NewestMelonLog() };
        Save();
        if (crashed != null) MelonLogger.Msg($"FREEDOM_ARROW_CRASH_REPORT previous session {crashed.session} ({crashed.version}, map '{crashed.lastMap}') did not quit cleanly; its report is sent from the menu");
    }

    // Menu reached and the Steam identity read (main thread): remember the game log and the crash-handler folder, then send a pending report.
    public static void Identity(string player,string steamId,string gameLog,string persistent)
    {
        if (now == null) return;
        now.player = player; now.steamId = steamId; now.gameLog = gameLog; Save();
        sentryDir = persistent.Length > 0 ? Path.Combine(persistent, ".sentry-native") : "";
        if (crashed == null || sent) return;
        sent = true; var c = crashed;
        Task.Run(() => { try { LogUpload.SendCrash(c.session, c.day, c.started, c.version, c.player.Length > 0 ? c.player : player, c.steamId.Length > 0 && c.steamId != "unknown" ? c.steamId : steamId, c.lastMap, c.match, Body(c)); MelonLogger.Msg("FREEDOM_ARROW_CRASH_REPORT sent for session " + c.session); }
                         catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_CRASH_REPORT not sent: " + e.Message); } });
    }

    public static void Map(string map,long match) { if (now == null) return; now.lastMap = map; now.match = match; Save(); }
    public static void Quit() { if (now == null) return; now.quit = true; Save(); }

    static void Save()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(Marker)!); var tmp = Marker + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(now)); File.Move(tmp, Marker, true); }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_CRASH_REPORT marker not written: " + e.Message); }
    }

    // MelonLoader keeps ten files in Logs, and on Osama's PC it deleted the newest one at the next start: the report of his freeze of 27 Dec 2026 replaced the uploaded log and had no mod log in it.
    // So a copy of Latest.log is kept with every upload and once the game has stood still for 15 s (CrashHandler.Watchdog); the report uses it when the file in Logs is gone.
    static string Kept(string session) => Path.Combine(MelonEnvironment.UserDataDirectory, "FreedomArrow", "diagnostics", $"melonlog-{session}.log");
    static bool keepFailed;
    public static void KeepLog()
    {
        if (now == null) return;
        try
        {
            using var from = new FileStream(Path.Combine(MelonEnvironment.GameRootDirectory, "MelonLoader", "Latest.log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var to = new FileStream(Kept(now.session), FileMode.Create, FileAccess.Write, FileShare.Read); from.CopyTo(to);
        }
        catch (Exception e) { if (!keepFailed) { keepFailed = true; MelonLogger.Warning("FREEDOM_ARROW_CRASH_REPORT log copy: " + e.Message); } }
    }

    // MelonLoader writes Logs/<start time>.log next to Latest.log; the newest one at start is this session's.
    static string NewestMelonLog()
    {
        var d = new DirectoryInfo(MelonEnvironment.MelonLoaderLogsDirectory);
        return d.Exists ? d.GetFiles("*.log").Where(f => !f.Name.StartsWith("FreedomArrow")).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.Name ?? "" : "";
    }

    public static string NewestGameLog()
    {
        var d = new DirectoryInfo(Path.Combine(MelonEnvironment.GameRootDirectory, "GameLogs"));
        return d.Exists ? d.GetFiles("Gamelog__*.log").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName ?? "" : "";
    }

    static string Read(string path)
    {
        using var s = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        return s.ReadToEnd();
    }

    static byte[] Body(Session c)
    {
        var sb = new StringBuilder();
        sb.Append("---- crash report: previous session ").Append(c.session).Append(" (").Append(c.version).Append(", map '").Append(c.lastMap)
          .Append("') did not quit cleanly; sent by session ").Append(now?.session).Append(" ----\n");
        string ml = c.melonLog.Length > 0 ? Path.Combine(MelonEnvironment.MelonLoaderLogsDirectory, c.melonLog) : "";
        sb.Append("---- MelonLoader/Latest.log ----\n");
        sb.Append(ml.Length > 0 && File.Exists(ml) ? Read(ml) : File.Exists(Kept(c.session)) ? Read(Kept(c.session)) + "\n(the copy kept by CrashReport; MelonLoader/Logs/" + c.melonLog + " is gone)\n" : "(MelonLoader/Logs/" + c.melonLog + " not found)\n");
        string gl = c.gameLog.Length > 0 ? Path.Combine(MelonEnvironment.GameRootDirectory, "GameLogs", Path.GetFileName(c.gameLog)) : "";
        if (gl.Length > 0 && File.Exists(gl))
        {
            var text = Read(gl);
            sb.Append("\n---- game log errors (GameLogs) ----\n").Append(GameErrors(text));
            var lines = text.Split('\n'); sb.Append("\n---- game log tail (GameLogs, last 600 lines) ----\n").Append(string.Join("\n", lines.Skip(Math.Max(0, lines.Length - 600))));
        }
        else sb.Append("\n---- game log: ").Append(c.gameLog.Length > 0 ? c.gameLog + " not found" : "not recorded").Append(" ----\n");
        sb.Append("\n---- game crash handler files (.sentry-native) ----\n").Append(Sentry(c));
        // Our own crash/hang evidence (CrashHandler.cs) and, on Windows, the system's record of the crash (faulting module + offset).
        sb.Append("\n---- Freedom Arrow crash handler (diagnostics/crash-*, hang-*) ----\n").Append(CrashHandler.Report(c.session));
        sb.Append("\n---- Windows Application event log (1000 crash / 1002 hang) ----\n").Append(CrashHandler.EventLog());
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    // Files the game's crash handler wrote since the crashed session started: minidumps and envelopes in reports/, breadcrumbs in *.run/. Base64, 10 MB cap.
    static string Sentry(Session c)
    {
        var sb = new StringBuilder();
        try
        {
            if (sentryDir.Length == 0 || !Directory.Exists(sentryDir)) return "(no .sentry-native folder)\n";
            var since = DateTime.TryParse(c.startedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToUniversalTime().AddMinutes(-1) : DateTime.UtcNow.AddDays(-1);
            long budget = 10 << 20;
            foreach (var f in new DirectoryInfo(sentryDir).GetFiles("*", SearchOption.AllDirectories).OrderByDescending(f => f.LastWriteTimeUtc))
            {
                string rel = Path.GetRelativePath(sentryDir, f.FullName).Replace('\\', '/');
                sb.Append($"== {rel} {f.Length} bytes {f.LastWriteTimeUtc:u}\n");
                if (f.LastWriteTimeUtc < since || f.Length == 0 || f.Length > budget || rel == "settings.dat" || rel.EndsWith(".lock")) continue;
                byte[] data; using (var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { using var m = new MemoryStream(); s.CopyTo(m); data = m.ToArray(); }
                budget -= data.Length; sb.Append(Convert.ToBase64String(data, Base64FormattingOptions.InsertLineBreaks)).Append('\n');
            }
        }
        catch (Exception e) { sb.Append("(read failed: ").Append(e.Message).Append(")\n"); }
        return sb.Length > 0 ? sb.ToString() : "(empty)\n";
    }

    // The game log's Error / Exception / Assert entries ("[time]\nException: message\nstack...", entries split by blank lines), grouped by their
    // first line with numbers removed: count, first and last time, and the first entry's stack (25 lines). At most 150 groups.
    public static string GameErrors(string text)
    {
        var groups = new Dictionary<string, (int n, string first, string last, string entry)>(); var order = new List<string>();
        foreach (var block in text.Replace("\r", "").Split("\n\n"))
        {
            var lines = block.Trim('\n').Split('\n'); if (lines.Length < 2) continue;
            string time = lines[0].Trim('[', ']'), head = lines[1];
            if (!(head.StartsWith("Exception:") || head.StartsWith("Error:") || head.StartsWith("Assert:"))) continue;
            string key = Regex.Replace(head, @"\d+", "N"); key = key.Length > 200 ? key[..200] : key;
            if (groups.TryGetValue(key, out var g)) groups[key] = (g.n + 1, g.first, time, g.entry);
            else if (groups.Count < 150) { groups[key] = (1, time, time, string.Join("\n", lines.Skip(1).Take(25))); order.Add(key); }
        }
        if (groups.Count == 0) return "(none)\n";
        var sb = new StringBuilder();
        foreach (var k in order.OrderByDescending(k => groups[k].n)) { var g = groups[k]; sb.Append($"== {g.n}x, first {g.first}, last {g.last}\n{g.entry}\n\n"); }
        return sb.ToString();
    }
}
