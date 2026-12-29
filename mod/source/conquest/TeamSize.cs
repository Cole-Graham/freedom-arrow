using System.Text.Json;
using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppNetworkCommon.Enums;
using Il2CppBrokenArrow.MissionEditor.MissionResolver;

namespace FreedomArrow.Conquest;
// The true team sizes of an online match, and what a player who comes back needs (Lateralus 28 Dec 2026, thread Lateralus2 1572962048705429598; the check before it: 680 uploaded logs of 26 to 29 Dec).
// - On "vs AI" maps the room's client list has only the humans (a true 4v5 reads "1v0"): 48 of 339 hosted matches were uneven and none got the bonus. There the bots come from the lobby: the slots the host kept
//   (VsAiLobby.LaunchBots), on the other PCs the bot cards of the same lobby (VsAiLobby.BotNames). Every other map: the client list as it is.
// - The sizes are fixed once the battle runs. One pair of numbers for starting points, income, cards, the destruction score and the general's estimate.
// - The bonus is for Freedom Arrow maps only: Workshop missions (Silent Carrier 2: x4) keep the game's own rule.
// - resume-match.json, every 3 s in a battle: sizes, the lobby's bots and the points this PC works out (its own player; on the host's PC the bots too). A player who comes back got new starting points (3 of 3 in the logs);
//   now he gets what he had, and what his sold planes still had to pay. The same fight id only, never in a replay.
// No hook. Logs: the sizes, each change of the income factors (first 20), the points given back, the first error of the save (then no save in this match).
public sealed partial class Prototype
{
    sealed class MatchSave
    {
        public long Fight { get; set; }
        public bool Fixed { get; set; }   // sizes from the lobby or the client list, not from the bots seen in the battle
        public int Alpha { get; set; }
        public int Bravo { get; set; }
        public string[] Bots { get; set; } = Array.Empty<string>();
        public Dictionary<int, float> Points { get; set; } = new();
        public Dictionary<int, float> Total { get; set; } = new();
        public string Seal { get; set; } = "";
    }
    // the file holds points: one that was edited by hand is not used
    static string SealOf(MatchSave s)
    {
        string was = s.Seal; s.Seal = ""; string text = JsonSerializer.Serialize(s); s.Seal = was;
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("FA resume " + text)));
    }
    static readonly string MatchFile = Path.Combine(Root, "resume-match.json");
    static MatchSave saved = new(); static bool matchSaveOff, sizesSaid; static float nextMatchSave;

    static string roomMap = ""; static long roomMapFight;
    static string RoomMap(NetworkRoomService room)
    {
        long fight = room?.State?.FightId ?? 0; if (fight != 0 && fight == roomMapFight) return roomMap;
        string s = room?.State?.ScenarioMeta?.Name; if (string.IsNullOrEmpty(s)) s = ScenariosService.ActiveScenario?.Name ?? "";
        if (fight != 0 && s != "") { roomMapFight = fight; roomMap = s; } return s;
    }
    internal static bool BonusMap(NetworkRoomService room) => RoomMap(room).StartsWith("[FA]", StringComparison.Ordinal);
    // the running match's record; a new fight starts empty or with what this PC saved for it
    static bool OpenMatch(NetworkRoomService room)
    {
        long fight = room?.State?.FightId ?? 0; if (fight == 0 || room.IsReplay) return false;
        if (saved.Fight == fight) return true;
        saved = new MatchSave { Fight = fight }; matchSaveOff = sizesSaid = false; incomeSaid.Clear(); incomeLogs = 0; nextMatchSave = 0f;
        try
        {
            if (File.Exists(MatchFile) && JsonSerializer.Deserialize<MatchSave>(File.ReadAllText(MatchFile)) is { } s && s.Fight == fight && s.Alpha > 0 && s.Bravo > 0) { if (s.Seal == SealOf(s)) saved = s; else MelonLogger.Warning("FREEDOM_ARROW_REJOIN: saved points not used: the file was changed"); }
        }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_REJOIN: saved points not used: " + e.Message); }
        return true;
    }
    static ICollection<string> LobbyBots() => FreedomArrow.VsAiLobby.LaunchBots.Count > 0 ? FreedomArrow.VsAiLobby.LaunchBots : FreedomArrow.VsAiLobby.BotNames.Keys;
    // players and bots of each side; false while they are not known
    static bool TeamSizes(NetworkRoomService room, out int alpha, out int bravo)
    {
        alpha = bravo = 0; if (!OpenMatch(room)) return false;
        if (!saved.Fixed)
        {
            var clients = room.State.AllClientsWithBots; if (clients == null) return false;
            bool twin = FreedomArrow.VsAiLobby.IsTwin(RoomMap(room)); bool known = true; int a = 0, b = 0; string from = "client list";
            foreach (var kv in clients) { var c = kv.Value; if (c == null || twin && c.IsBot) continue; if (c.TeamSide == TeamSide.Alpha) a++; else if (c.TeamSide == TeamSide.Bravo) b++; }
            if (twin)
            {
                var bots = LobbyBots(); from = "humans + the lobby's bots";
                if (bots.Count > 0) { a += bots.Count(s => s.StartsWith("Alpha|")); b += bots.Count(s => s.StartsWith("Bravo|")); saved.Bots = bots.ToArray(); }
                // came back without a save (another PC): the bots that have had units, once all of them have bought
                else if (ledger is { Elapsed: > 90 }) { a += FreedomArrow.FaTally.Players.Count(p => p.Bot && p.Played && p.Side == TeamSide.Alpha); b += FreedomArrow.FaTally.Players.Count(p => p.Bot && p.Played && p.Side == TeamSide.Bravo); known = false; }
                else return false;
            }
            saved.Alpha = Math.Max(saved.Alpha, a); saved.Bravo = Math.Max(saved.Bravo, b);
            saved.Fixed = known && saved.Alpha > 0 && saved.Bravo > 0 && room.State.Status == RoomStatus.InProcess;
            if (saved.Fixed && !sizesSaid) { sizesSaid = true; MelonLogger.Msg($"FREEDOM_ARROW_TEAM_SIZE fight {saved.Fight}: Alpha {saved.Alpha}, Bravo {saved.Bravo} ({from}){(BonusMap(room) ? "" : "; not a Freedom Arrow map, no bonus")}"); }
        }
        alpha = saved.Alpha; bravo = saved.Bravo; return alpha > 0 && bravo > 0;
    }
    // the larger side of the running match, 0 while not known
    internal static int LargerSide() => TeamSizes(CurrentRoom(), out int a, out int b) ? Math.Max(a, b) : 0;
    // the team size factor of a side in the running match (the general is told his true income)
    internal static float TeamBonus(string side) => side is "Alpha" or "Bravo" && BonusMap(CurrentRoom()) && TeamSizes(CurrentRoom(), out int a, out int b) ? side == "Alpha" ? TeamSizeRule.Bonus(a, b) : TeamSizeRule.Bonus(b, a) : 1f;
    // One side: who joined, the other side, who of the own side is here now, who has not abandoned. Bots are always here
    internal static bool Roster(NetworkRoomService room, TeamSide side, out int own, out int enemy, out int online, out int stay)
    {
        own = enemy = online = stay = 0;
        if (side != TeamSide.Alpha && side != TeamSide.Bravo || !TeamSizes(room, out int a, out int b)) return false;
        own = side == TeamSide.Alpha ? a : b; enemy = side == TeamSide.Alpha ? b : a; int away = 0, gone = 0, me = FreedomArrow.RankedMenu.MyClientId();
        foreach (var kv in room.State.AllClientsWithBots) { var c = kv.Value; if (c == null || c.IsBot || c.TeamSide != side) continue; if (!c.Online && c.Id != me) away++; if (c.Deserter) gone++; }
        online = Math.Max(0, own - away); stay = Math.Max(0, own - gone); return true;
    }
    static readonly Dictionary<TeamSide, (float bonus, float leavers)> incomeSaid = new(); static int incomeLogs;
    // the factors of a side's flat income; 1 and 1 where our rule does not hold
    static (float bonus, float leavers) IncomeFactors(NetworkRoomService room, TeamSide side)
    {
        if (!Roster(room, side, out int own, out int enemy, out int online, out _)) return (1f, 1f);
        var f = (bonus: TeamSizeRule.Bonus(own, enemy), leavers: room.State.Status == RoomStatus.InProcess ? TeamSizeRule.Leavers(own, own - online) : 1f);   // while the battle loads everybody counts as away
        if ((!incomeSaid.TryGetValue(side, out var was) ? (1f, 1f) : was) != f) { incomeSaid[side] = f; if (incomeLogs++ < 20) MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_TEAM_SIZE income of {side}: {own} against {enemy}, {own - online} away: x{f.bonus:0.###} team size, x{f.leavers:0.###} for those who left")); }
        return f;
    }
    static bool Mine(PlayerInfo p, GameSessionContext session, NetworkRoomService room) => p.IsBot ? room.State.HostId == FreedomArrow.RankedMenu.MyClientId() : session.CurrentPlayer != null && p.Pointer == session.CurrentPlayer.Pointer;
    // each economy update of a running battle
    static void SaveMatch(GameSessionContext session, NetworkRoomService room)
    {
        float now = UnityEngine.Time.unscaledTime; if (matchSaveOff || now < nextMatchSave || saved.Alpha == 0 || saved.Bravo == 0 || session == null || room?.State == null || saved.Fight != room.State.FightId || room.State.Status != RoomStatus.InProcess) return;
        nextMatchSave = now + 3f;
        try
        {
            foreach (var kv in session._players) { var p = kv.Value; if (p == null || !Mine(p, session, room)) continue; saved.Points[p.UID] = p.Points.Value + FreedomArrow.PlaneSale.Coming(p.UID); saved.Total[p.UID] = p.TotalMatchPoints; }
            saved.Seal = SealOf(saved); File.WriteAllText(MatchFile + ".tmp", JsonSerializer.Serialize(saved)); File.Move(MatchFile + ".tmp", MatchFile, true);
        }
        catch (Exception e) { matchSaveOff = true; MelonLogger.Warning("FREEDOM_ARROW_REJOIN: points not saved in this match: " + e.Message); }
    }
    // battle load: this PC was in this match before
    static bool GiveBackPoints(GameSessionContext session)
    {
        var room = CurrentRoom(); if (!OpenMatch(room) || saved.Points.Count == 0) return false;
        if (saved.Bots.Length > 0 && room.State.HostId == FreedomArrow.RankedMenu.MyClientId()) { FreedomArrow.VsAiLobby.LaunchBots.Clear(); foreach (var s in saved.Bots) FreedomArrow.VsAiLobby.LaunchBots.Add(s); FreedomArrow.VsAiLobby.LaunchAt = UnityEngine.Time.unscaledTime; }
        foreach (var kv in session._players)
        {
            var p = kv.Value; if (p == null || !Mine(p, session, room) || !saved.Points.TryGetValue(p.UID, out float had)) continue;
            float start = p.Points.Value; p.Points = had; if (saved.Total.TryGetValue(p.UID, out float total)) p.TotalMatchPoints = total;
            MelonLogger.Msg($"FREEDOM_ARROW_REJOIN: fight {saved.Fight}: {(p.IsBot ? "bot" : "player")} {p.UID} has the {had:0} points of before again, not {start:0} starting points");
        }
        return true;
    }
}
