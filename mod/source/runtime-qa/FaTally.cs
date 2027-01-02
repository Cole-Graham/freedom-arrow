// THE RULE (Osama 27 Dec 2026: "why are we counting his losses differently in this mode compared to a normal pvp mode? This is supposed to prep players for pvp"): a vs AI match counts what the game's server
// counts in a player-vs-player match, nothing else. In 1,020 of 1,020 matches with server totals (422 between humans, 598 with AI players: old PvE maps, Workshop missions) all lost points together were exactly all
// destroyed points; same-team kills and munitions are in neither. So:
//  - a loss is booked only together with an enemy's kill, the same value on both rows;
//  - a munition is never a unit;
//  - a death without an enemy killer (no killer, own side's fire, fuel ran out, crash) is a loss for nobody.
// One difference Osama ordered himself: on a "vs AI ChatGPT" map the general's planes are not counted (below). Hold every change to the count against this rule.
//
// FA kill/loss tally for vs AI matches, from the game's own death records (Lateralus 17 Dec 2026, thread Lateralus2: "can't we just
// borrow/reuse as many of the vanilla BA systems as possible?", then "Option A").
// Why not the vanilla counter itself: online, ShellHitSystem counts nothing on any PC (CollectStatistic, inlined into DealUnitDamage, returns
// when NetworkStatus.Status == Game) and the BA server's totals cover connected players only, so a vs AI match counts nothing. Switching that
// status off for the hit code is not safe: in the same function it also picks the online damage path (disassembly, builds 27085931/27471703).
// What this reuses instead: the record the game writes on every dead unit, DeathComponent.KillerData (the killer's player and unit), plus
// UnitComponent.Owner and UnitData.Cost, the same price vanilla's counter passes to StatisticService.OnUnitDeath. A sold unit gets no death
// record, so sales are not losses.
// Hook: postfix on UnitDeathSystem.InternalUpdate(in Entity) (1 direct caller, not inlined; Entity is a plain struct). It runs for every dying
// unit on this PC, every frame until the death finishes; each unit is counted once. Acts only on vs AI maps (twins); returns at once otherwise.
// Osama 27 Dec 2026 (after fight 10326369): "it doesn't count planes that are killed or die so basically any of the planes that belong to the llm we don't count it we don't count it in player kills we don't
// count it in llm deaths". On a "vs AI ChatGPT" map a bot's plane (type 16, drones too; helicopters still count) is no loss of its owner and no kill. Its number and value stay in Planes / PlaneValue: the general is told them.
// A munition shot down in flight dies as a unit of its own: no loss and no kill on any vs AI map, for players and bots (Osama 27 Dec 2026: "of course we don't want it because if players
// shooting on other player harms don't get credit then why why would that happen with the AI"). In fight 10326369 they were 3,600 of his 8,060 points lost, in test match g111 8,600 of 21,915.
// Every munition that can be shot down is a copy of one template unit (ProjectileSpawnerHelper, build 27569374): id 9999, 100 points, and type 256 when its seeker is anti-radiation, 512 for a cruise trajectory,
// 1024 for a ballistic one, 128 (the template's own) for all others: Mavericks, laser and TV guided missiles, bombs, rockets. All four types are left out; no unit of the game's or our tables has one of them.
// Units aboard a destroyed transport and squads in a destroyed building: online the game sends the destroyer with their damage, offline it writes them an empty death record (UnitUnloadingSystem.UpdateDeadContainerSquad,
// build 27569374; 58 of 802 deaths in the offline logs). The server would count them, so the destroyer is kept for the units inside (Inside) for a short time and used when one of them dies without a killer: a transport's
// from its own death record, a building's from the last shell that hit it (BuildingLedger's hook on ShellHitSystem.DamageBuilding). A killer without a name on this PC is a killer: guests' names can stay blank all match.
// Check at the end of each match (EndCheck): the tally's kills against the game's own kill history (KillHistoryRecorder, every PC, written in UnitDeathSystem.InvokeDeathEvent). It only logs; a difference above 5 is a warning.
// Offline on an "[FA]" map that is no twin (the game's own AI plays): the game counts there itself (ShellHitSystem.CollectStatistic -> StatisticService.OnUnitDeath), but books whatever dies, a shot-down munition at 100
// points and a same-team kill too. The tally runs there as well (ownCounter) and puts its four numbers into the game's PlayerInfo.Statistic after each death, so the game's own rows show them; K/D income and destruction
// score read the tally. Campaign missions and other maps stay the game's. Never with a network room.
// Logging: install line, first 8 deaths, the first 8 of a match without an enemy killer, the first 3 munitions of each type, a summary each minute, the check at the end, first error once and then off.
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using Il2CppNetworkCommon.Enums;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

internal static class FaTally
{
    internal sealed class P { public float Kills, Losses; public int UnitsKilled, UnitsLost; public TeamSide Side; public string Name = ""; public bool Bot, Played; public int Uid;
        public int Net, Planes, Missiles, NotBooked; public float PlaneValue, NotBookedValue; }   // Net: the client id of a human (PlayerInfo.NetID = ClientInfo.Id), 0 for a bot. Planes, Missiles, NotBooked (no enemy killer): left out of UnitsLost and Losses
    static readonly Dictionary<int, P> players = new();
    static readonly HashSet<long> seen = new(); static readonly Dictionary<long, (PlayerInfo by, long until)> inside = new();   // a unit in a destroyed transport or a building under fire -> who did it, and until when (ms) that explains its death
    static IntPtr session; static bool on, ownCounter, offline, failed; static float nextReport; static int deathLogs, noKillerLogs; static bool insideFailed, endDone; static float endSeen, planeKillValue; static int planeKills, insideKills;

    internal static long Fight;   // the match these numbers belong to, 0 offline: the end screen of another match must not show them (BotRows.EndTick)
    static bool gpt; static int planeLogs; static readonly Dictionary<int, int> missileLogs = new(); const int Plane = 16, Munitions = 128 | 256 | 512 | 1024;
    static void Log(string s) => MelonLogger.Msg("FA_TALLY " + s);

    internal static void Install(HarmonyLib.Harmony h)
    {
        try
        {
            var m = AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.Cleanups.UnitDeathSystem), "InternalUpdate");
            if (m == null) { Log("UnitDeathSystem.InternalUpdate not found: no kills or losses in vs AI matches"); failed = true; return; }
            h.Patch(m, postfix: new HarmonyMethod(typeof(FaTally), nameof(DeathSeen)));
            Log("installed: postfix on UnitDeathSystem.InternalUpdate (game death records; runs for every dying unit, acts only on vs AI maps)");
        }
        catch (Exception e) { failed = true; Log("install failed: " + e.Message); }
    }

    // once a second: which match, vs AI or not, and the minute summary
    static float next, nextPlayed;
    internal static void Tick()
    {
        if (failed || Time.unscaledTime < next) return; next = Time.unscaledTime + 1f;
        try
        {
            GameServices.TryGetService<ScenarioController>(out var sc, false);
            var s = sc?._gameSession;
            if (s == null) return;   // the last match's numbers stay for the end screen (BotRows.EndTick) until the next match starts
            if (s.Pointer != session)
            {
                players.Clear(); seen.Clear(); inside.Clear(); noKillerLogs = planeKills = insideKills = 0; planeKillValue = endSeen = 0f; endDone = false; session = s.Pointer; nextReport = Time.unscaledTime + 60f;
                on = VsAiLobby.IsTwin(sc.ScenarioData?.FileName ?? ""); gpt = on && VsAiLobby.IsGpt(sc.ScenarioData?.FileName ?? "");
                GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService>(out var room, false); Fight = room?.State?.FightId ?? 0; offline = room?.State == null;
                ownCounter = !on && offline && (sc.ScenarioData?.FileName ?? "").StartsWith("[FA]");
                if (ownCounter) Log("offline match on a map without the FA commander: the game's own kill and loss numbers follow the tally");
                if (on) { LocalSide = s.CurrentPlayer?.TeamSide ?? TeamSide.Alpha; foreach (var kv in s._players) if (kv.Value != null) Get(kv.Value); }
                if (on) Log($"vs AI match: counting kills and losses from the game's death records, {s._players.Count} players{(gpt ? "; planes of the general's bots are not counted" : "")}");
            }
            if (on) foreach (var kv in s._players) if (kv.Value != null && players.ContainsKey(kv.Value.UID)) Get(kv.Value);   // a client id or a name can come in after the match has loaded
            // which bots play (dev.17 test, Lateralus 19 Dec: "when playing a 3v3 the end game screen still shows 10 bots"): a vs AI twin map has
            // 10 slots and its empty ones join as bots with no units; a bot counts once it has had units (checked every 10 s) or lost one
            if (on && Time.unscaledTime >= nextPlayed && sc._eventBus is { } bus)
            {
                nextPlayed = Time.unscaledTime + 10f;
                foreach (var p in players.Values)
                {
                    if (!p.Bot || p.Played) continue;
                    if (Commander.Plays(p.Uid)) { p.Played = true; continue; }
                    var q = new Il2CppBrokenArrow.Shared.Ecs.MissionEditor.CountUnitsData { WithPlayerUID = p.Uid, WithGroup = "", CategoryFilter = Il2CppNetworkCommon.Enums.Common.UnitCategoryType.None, UnitTypeFilter = Il2CppNetworkCommon.Enums.Common.UnitType.None, IncludeCargo = true, IncludeHidden = true };
                    var r = bus.Gameplay.CountUnits.Invoke(ref q); if (r != null && r.Count > 0) p.Played = true;
                }
            }
            if (on && Time.unscaledTime >= nextReport)
            {
                nextReport = Time.unscaledTime + 60f;
                Log("minute: " + string.Join("; ", players.Select(x => $"{x.Value.Name} (uid {x.Key}) {x.Value.Side} kills {x.Value.Kills:0} ({x.Value.UnitsKilled}) / losses {x.Value.Losses:0} ({x.Value.UnitsLost}){(x.Value.Planes > 0 ? $" + planes not counted {x.Value.PlaneValue:0} ({x.Value.Planes})" : "")}{(x.Value.Missiles > 0 ? $" + missiles not counted {x.Value.Missiles}" : "")}{(x.Value.NotBooked > 0 ? $" + deaths without an enemy killer not booked {x.Value.NotBookedValue:0} ({x.Value.NotBooked})" : "")}")));
            }
        }
        catch (Exception e) { Fail(e); }
    }

    static void DeathSeen(in Entity __0)
    {
        if (!(on || ownCounter) || failed) return; bool fresh = false;
        try
        {
            var e = __0;
            long key = Key(e);
            if (seen.Contains(key) || !e.Has<DeathComponent>() || !e.Has<UnitComponent>()) return;
            seen.Add(key); fresh = true;
            var u = NativeEcs.Read<UnitComponent>(e);
            var d = NativeEcs.Read<DeathComponent>(e);
            var owner = u?.Owner?.TryCast<PlayerInfo>(); var killer = d?.KillerData?.PlayerInfo?.TryCast<PlayerInfo>();
            float cost = u?.UnitData?.Cost ?? 0;
            int type = (int)(u?.UnitData?.Type ?? 0);
            if ((type & Munitions) != 0)
            {
                if (owner != null) Get(owner).Missiles++;
                int n = missileLogs[type] = missileLogs.GetValueOrDefault(type) + 1;
                if (n <= 3) Log($"munition shot down, type {type} ({type switch { 128 => "guided missile, bomb or rocket", 256 => "anti-radiation", 512 => "cruise", 1024 => "ballistic", _ => "mixed" }}), id {u.UnitData.Id}, {cost:0} points: not counted");
                return;
            }
            var scorer = killer; bool wasInside = false; if (scorer == null && inside.TryGetValue(key, out var t) && Environment.TickCount64 <= t.until) { scorer = t.by; wasInside = true; }
            if (d != null && d.FuelRunOut) { scorer = null; wasInside = false; }   // as the game: InvokeDeathEvent writes no kill for it
            if (scorer != null) Inside(e, scorer, 30000);   // a helicopter needs up to 12 s to come down (offline logs)
            bool leftOut = gpt && owner != null && type == Plane && Get(owner).Bot, enemy = owner != null && scorer != null && scorer.TeamSide != owner.TeamSide, booked = enemy && !leftOut;
            if (owner != null) Get(owner).Played = true;
            if (leftOut) { var o = Get(owner); o.Planes++; o.PlaneValue += cost; if (enemy) { planeKills++; planeKillValue += cost; } if (planeLogs++ < 3) Log($"plane of the general not counted: {u.UnitData.Name} ({cost:0})"); }
            else if (booked) { if (wasInside) insideKills++; var o = Get(owner); o.Losses += cost; o.UnitsLost++; var k = Get(scorer); k.Kills += cost; k.UnitsKilled++; }
            else if (owner != null) { var o = Get(owner); o.NotBooked++; o.NotBookedValue += cost; }
            if (on && owner != null) { var by = d?.KillerData; Commander.UnitDied(e, owner.TeamSide.ToString(), killer?.TeamSide.ToString() ?? "", by?.UnitData?.Id ?? 0, by == null ? 0L : KeyOf(by.Entity)); }
            if (on && owner != null && killer != null && Get(owner).Bot && !(d != null && d.FuelRunOut)) Commander.TellLoss(e, u.UnitData.Name, owner.TeamSide.ToString(), killer.TeamSide.ToString(), d?.KillerData?.UnitData?.Id ?? 0, d?.KillerData?.UnitData?.Name, d?.KillerData is { } kt ? kt.Entity : null, cost);
            if (on && type != Plane && owner != null && Get(owner).Bot) Commander.LossLine(e, u.UnitData.Name, cost, d?.KillerData?.UnitData?.Name, d?.KillerData is { } kd ? kd.Entity : null, killer == null ? "" : killer.TeamSide == owner.TeamSide ? "own side" : Get(killer).Bot ? "enemy bot" : "enemy player", d != null && d.FuelRunOut, d?.KillerData?.UnitData?.Id ?? 0);
            if (on && type == Plane) Commander.PlaneDied(e, u.UnitData.Name, owner?.TeamSide.ToString() ?? "?", d?.LastDamage ?? -1f, d != null && d.FuelRunOut, d?.KillerData?.UnitData?.Name ?? "nothing", killer?.PlayerName ?? "no player");
            if (deathLogs++ < 8 || (!booked && !leftOut && noKillerLogs++ < 8))
                Log($"death: {u?.UnitData?.Name} (type {type}, {cost:0}) of {Named(owner, "?")} killed by {Named(scorer, "no player")}{(wasInside ? " (inside what he destroyed)" : "")}{(d != null && d.FuelRunOut ? " (fuel ran out)" : "")}{(booked || leftOut ? "" : ": not booked")}");
        }
        catch (Exception ex) { Fail(ex); }
        finally { if (fresh && ownCounter && !failed) OwnCounter(); }
    }
    // offline, not a twin: the game has already booked this death its own way (a hit is dealt before UnitDeathSystem runs), so its numbers are set to the tally's each time
    static void OwnCounter()
    {
        try
        {
            // "offline" was read once, when the session started. Should it ever be wrong, an online match must keep the server's numbers (Virgil 27 Dec 2026, NOTE118)
            GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService>(out var room, false);
            if (room?.State != null) { ownCounter = offline = false; MelonLogger.Warning("FA_TALLY room state appeared after the start: the game's numbers stay"); return; }
            foreach (var kv in GameController.Instance.GameSession._players)
                if (kv.Value?.Statistic is { } s) { players.TryGetValue(kv.Value.UID, out var p); s.Destruction = p?.UnitsKilled ?? 0; s.DestructionScore = (int)(p?.Kills ?? 0); s.Losses = p?.UnitsLost ?? 0; s.LossesScore = (int)(p?.Losses ?? 0); }
        }
        catch (Exception x) { ownCounter = false; Log("the game's own numbers not set, they stay the game's: " + x.Message); }
    }
    static long Key(Entity e) => ((long)(ushort)e.WorldId << 48) | ((long)(ushort)e.Version << 32) | (uint)e.EntityId;
    static string Named(PlayerInfo p, string none) => p == null ? none : string.IsNullOrEmpty(p.PlayerName) ? $"client {p.NetID} (name not known)" : p.PlayerName;
    // The dying transport still holds its units here: InternalUpdate only puts the unload order on it, UnitUnloadingSystem carries it out later. An error turns off this part alone.
    static void Inside(Entity box, PlayerInfo by, long ms)
    {
        if (insideFailed) return;
        try
        {
            if (!box.Has<Il2CppBrokenArrow.Client.Ecs.Transports.Components.CargoContainerComponent>()) return;
            var units = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.Transports.Components.CargoContainerComponent>(box)?.UnitsInside; var list = units?._storage; if (list == null) return;
            long until = Environment.TickCount64 + ms;
            for (int i = 0; i < Math.Min(units._count, list.Length); i++) inside[Key(list[i])] = (by, until);
        }
        catch (Exception x) { insideFailed = true; Log("units inside a destroyed transport or building are not read, offline their deaths stay unbooked: " + x.Message); }
    }
    // Offline only: online the squads' own records have the killer. BuildingLedger, before the game applies a shell to a building: the game destroys the building and kills the squads in it in the same call
    internal static void BuildingHit(Entity segment, IntPtr shellOwner)
    {
        if (!Offline || insideFailed || shellOwner == IntPtr.Zero || !segment.IsAlive) return;
        try { if (new Il2CppSystem.Object(shellOwner).TryCast<PlayerInfo>() is { } by) Inside(segment, by, 3000); }
        catch (Exception x) { insideFailed = true; Log("the shooter at a building is not read, offline its squads' deaths stay unbooked: " + x.Message); }
    }
    // BotRows.EndTick, twice a second: once a match, 5 s after the end screen comes up (a helicopter shot down is in the game's list only when it is down), or when the player leaves it before
    internal static void EndCheck(bool up)
    {
        float now = Time.unscaledTime; if (up && endSeen == 0f) endSeen = now;
        if (endSeen == 0f || endDone || (up && now - endSeen < 5f)) return; endDone = true;
        try
        {
            int all = 0, same = 0, noId = 0;
            foreach (var r in Il2CppBrokenArrow.Client.Ecs.BattleSystem.KillHistory.KillHistoryRecorder.ExportRecords())
            {
                all++;
                if (players.TryGetValue(r.KillerPlayerUID, out var a) && players.TryGetValue(r.VictimPlayerUID, out var b) && a.Side == b.Side) same++; else if (r.VictimUnitUID == 0) noId++;
            }
            int units = players.Values.Sum(p => p.UnitsKilled), ours = units + planeKills - insideKills, game = all - same - noId, diff = ours - game;
            string line = $"FA_TALLY check at the end: {units} kills ({players.Values.Sum(p => p.Kills):0} points) + {planeKills} planes of the general ({planeKillValue:0} points) - {insideKills} inside a destroyed transport or building (not in the game's list) = {ours}; the game's kill history {all} - {same} of the same team - {noId} without a unit id = {game}; difference {diff}";
            if (Math.Abs(diff) > 5) MelonLogger.Warning(line); else MelonLogger.Msg(line);
        }
        catch (Exception x) { Log("check at the end not possible: " + x.Message); }
    }
    static long KeyOf(Entity e) => System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref e);
    static P Get(PlayerInfo pi)
    {
        if (!players.TryGetValue(pi.UID, out var p)) players[pi.UID] = p = new P();
        // every slot of a vs AI map is a bot slot; the game calls it a bot while its NetID is 0. A human stays one here when he disconnects
        if (pi.NetID != 0) p.Net = pi.NetID; if (!string.IsNullOrEmpty(pi.PlayerName) || p.Name == "") p.Name = pi.PlayerName ?? "";
        p.Side = pi.TeamSide; p.Bot = pi.IsBot && p.Net == 0; p.Uid = pi.UID; return p;
    }
    // the planes left out of the scoreboard, of one side or of the others: the general's own numbers have them (CommanderGeneral)
    internal static float PlaneLosses(bool ofSide, string side) => players.Values.Where(p => p.Side.ToString() == side == ofSide).Sum(p => p.PlaneValue);
    internal static (int planes, float value) PlaneLosses(int uid) => players.TryGetValue(uid, out var p) ? (p.Planes, p.PlaneValue) : (0, 0f);
    // a human by his client id: on a guest's PC the other players' names can stay blank all match (fight 10326369). By name only when that finds nothing, and only if exactly one human has the name
    internal static P ByClient(int id) => id == 0 ? null : players.Values.FirstOrDefault(p => p.Net == id);
    internal static P ByName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        P one = null; foreach (var p in players.Values) if (!p.Bot && p.Name == name) { if (one != null) return null; one = p; }
        return one;
    }
    static void Fail(Exception e) { if (failed) return; failed = true; MelonLogger.Error("FA_TALLY ERROR (tally off for this session): " + e); }

    // A player's kills and losses by value this match; false when nothing is counted for them.
    internal static bool Stats(int uid, out float kills, out float losses)
    {
        kills = losses = 0;
        if (!Counting || !players.TryGetValue(uid, out var p)) return false;
        kills = p.Kills; losses = p.Losses; return true;
    }
    internal static bool Active => on && !failed;   // a vs AI match
    internal static bool Counting => (on || ownCounter) && !failed;   // or an offline match whose numbers the tally sets
    internal static bool Offline => offline && Counting;
    internal static TeamSide LocalSide = TeamSide.Alpha;
    internal static IEnumerable<P> Players => players.Values;

    internal static bool Losses(int uid, out float losses, out int units)
    {
        losses = 0; units = 0;
        if (!on || failed || !players.TryGetValue(uid, out var p)) return false;
        losses = p.Losses; units = p.UnitsLost; return true;
    }

    // Losses per team this match (empty outside vs AI matches or when the tally is off). Called by KdIncome on the same Unity thread.
    internal static Dictionary<TeamSide, float> TeamLosses()
    {
        var d = new Dictionary<TeamSide, float>();
        if (!Counting) return d;
        foreach (var p in players.Values) d[p.Side] = (d.TryGetValue(p.Side, out var v) ? v : 0f) + p.Losses;
        return d;
    }
}
