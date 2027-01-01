// The squad test map (Virgil V840, V846 1): do the numbers squad_watch_way (d1), squad_forward + squad_other_way (d3, d4) and squad_keep_house (d2) bring squads INTO a held village, and at what price (Osama 31 Dec 2026: "all the infantry is just running back and forth outside b in a cluster").
// Runs only in a scenario whose name starts with "FA TEST Squads" (maps/scenarios/test_squads.py), offline. Four of our bots, each with 20 squads and a tank before a village of its own, 2.5 km and more apart; the village is held by 4 squads, 2 TOW teams and a tank of a player without orders.
// The squads are driven by the code of a match (AiOps, Press, AiSquad) with one fixed order, "take", and the numbers the server sends the general today. No general is asked. The first 60 s everybody goes into the houses, then it starts; 12 minutes; then start the scenario again.
// A number can be for one bot, so four arms run at once. Each run moves them on by one village; 8 runs give 8 results an arm, twice in every village. The run number stands in UserData/FA-squad-test-run.txt.
//
// WHEN IS IT GOOD, written down on 1 Jan 2027, before the first run:
// 0  Arm A (all 0) must look like Bravo. If A has half its squads or more within 300 m of the middle at minute 5 in most of its 8 runs, the village is too easy and the run says nothing: first change the garrison or the distance.
// d1 (B against A): "the same house again" goes from several to about none, and squads within 300 and 500 m and the points lost are not worse.
// d3 + d4 (C against A): more squads within 500 m at minute 5 in 6 of 8 or more, and the points lost for each squad within 500 m are not higher.
// d2 (D against C): the zone falls earlier, or more squads stand within 500 m, in 6 of 8 or more, and the points lost are at most 20 % over C. Else it stays 0.
// Eight results an arm show a big difference only; a small one proves nothing either way.
// Log: FA_SQUAD_TEST. Distances in it are metres (1 unit = 2 m). What killed each unit: the LOSS lines (CommanderSpotted.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppNetworkCommon.Enums.Common;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    // bot "Alpha Player n" has lane n: its village and, from the middle of it, the side its squads come from (degrees, 0 = +x, 90 = +z), as in test_squads.py
    static readonly (string zone, float side)[] squadLanes = { ("Bravo", 337f), ("Juliett", 337f), ("India", 100f), ("Golf", 160f) };
    static readonly (string name, Dictionary<string, float> numbers)[] squadArms = { ("A all 0", new()), ("B d1", new() { ["squad_watch_way"] = 1f }), ("C d1+d3+d4", new() { ["squad_watch_way"] = 1f, ["squad_forward"] = 30f, ["squad_other_way"] = 60f }), ("D d1+d2+d3+d4", new() { ["squad_watch_way"] = 1f, ["squad_forward"] = 30f, ["squad_other_way"] = 60f, ["squad_keep_house"] = 0.15f }) };
    // the numbers of the live server on 1 Jan 2027 that a ground group uses; bring them up to date before a build that is to be tested
    static readonly Dictionary<string, float> squadLive = new() { ["wave_some_points"] = 100f, ["fallback_at"] = 0.8f, ["fallback_against"] = 1f, ["all_in"] = 1500f, ["general_first"] = 8f, ["hold_stays"] = 1f, ["tank_threat_back"] = 1f, ["tank_threat_health"] = 0.7f, ["leave_infantry"] = 4f, ["guard_stays"] = 1f, ["guard_refused"] = 2f, ["split_moves"] = 1f, ["guard_returns"] = 1f, ["split_watch"] = 1f, ["guard_job"] = 1f };
    const float SquadPrep = 60f, SquadLasts = 720f;
    sealed class SquadLane
    {
        public int No; public Bot B; public string Zone = "", Arm = ""; public ObjectiveZoneScript Z; public Vector3 At; public readonly List<int> Foes = new(), Ours = new(); public readonly Dictionary<int, float> Worth = new(); public float Ours0, Foes0, Neutral = -1f, Taken = -1f, OpenFire, HouseFire, In300, In500;
        public int Legs, Called, Again, Back60, InOut; public readonly Dictionary<int, (long house, float at)> Inside = new(), Left = new(); public readonly Dictionary<int, (long goal, float at)> Leg = new(); public readonly Dictionary<(int u, long goal), float> Was = new();
    }
    static bool squadTest, squadTestOff; static int squadRun, squadPhase; static float squadNext, squadSaid, squadAt; static readonly List<SquadLane> squadLane = new(); static bool squadHalf;
    static void SquadLog(string s) => MelonLoader.MelonLogger.Msg("FA_SQUAD_TEST " + s);
    static bool SquadMap(string file) => System.IO.Path.GetFileName((file ?? "").Replace('\\', '/')).StartsWith("FA TEST Squads");
    static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

    // at the end of Setup: only our four bots stay, as bots of the general without a general; each gets the numbers of its arm
    static void SquadTestSetup()
    {
        squadLane.Clear(); squadPhase = 0; squadNext = squadSaid = 0f; squadTestOff = squadHalf = false; bots.RemoveAll(b => b.Side != "Alpha"); string file = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FA-squad-test-run.txt");
        squadRun = 0; try { if (System.IO.File.Exists(file)) int.TryParse(System.IO.File.ReadAllText(file).Trim(), out squadRun); squadRun++; System.IO.File.WriteAllText(file, squadRun.ToString()); } catch (Exception e) { SquadLog("the run number cannot be kept: " + e.Message); }
        var tune = squadLive.ToDictionary(k => k.Key, k => k.Value);
        foreach (var b in bots.ToList())
        {
            int no = int.TryParse((b.P.PlayerName ?? "").Split(' ').Last(), out int n) ? n - 1 : -1; if (no < 0 || no >= squadLanes.Length) { bots.Remove(b); continue; }
            var (arm, numbers) = squadArms[(no + squadRun - 1) % squadArms.Length]; foreach (var (k, v) in numbers) tune[$"{k}@{b.Uid}"] = v; b.Army.Init(b.Uid, true); b.Plan.Plus = true; b.NextBuy = float.MaxValue; squadLane.Add(new SquadLane { No = no + 1, B = b, Zone = squadLanes[no].zone, Arm = arm });
        }
        using (var j = JsonDocument.Parse(JsonSerializer.Serialize(new { tune }))) Tune.Read(j.RootElement, s => SquadLog(s));
        SquadLog($"run {squadRun}: {string.Join("; ", squadLane.OrderBy(l => l.No).Select(l => $"lane {l.No} {l.Zone} bot {l.B.Uid} arm {l.Arm}"))}"); if (squadLane.Count != squadLanes.Length) { squadTestOff = true; SquadLog($"stopped: {squadLane.Count} of {squadLanes.Length} bots are there"); }
    }
    // false: the bots do nothing yet (everybody goes into the houses) or the test is over
    static bool SquadTestTick(EcsEventBus bus, float now)
    {
        void Wait() { foreach (var b in bots) b.NextOrder = b.NextReport = b.NextUnloadCheck = now + 1f; }
        if (squadTestOff) { Wait(); return false; }
        try
        {
            plusNow = true;
            if (squadPhase == 0) { Wait(); if (now - bots[0].BattleAt < 3f) return false; ReadState(true); SquadsIntoHouses(bus); squadPhase = 1; squadAt = now + SquadPrep; return false; }
            if (squadPhase == 1) { Wait(); if (now < squadAt) return false; ReadState(true); SquadsStart(now); squadPhase = 2; return false; }
            if (now >= squadNext) { squadNext = now + 1f; ReadState(); float t = now - squadAt; foreach (var l in squadLane) SquadLook(l, t, now); if (t >= squadSaid) { squadSaid += 5f; foreach (var l in squadLane) SquadLog(SquadLine(l, t, "")); } if (!squadHalf && t >= 300f) { squadHalf = true; foreach (var l in squadLane) SquadLog(SquadLine(l, t, "RESULT5 ")); } if (t >= SquadLasts) { foreach (var l in squadLane) SquadLog(SquadLine(l, t, "RESULT12 ")); SquadLog($"run {squadRun} DONE"); squadTestOff = true; } }
            return !squadTestOff;
        }
        catch (Exception e) { squadTestOff = true; SquadLog("stopped: " + (e.InnerException ?? e)); return false; }
    }
    static List<int> UnitsOf(EcsEventBus bus, int player)
    {
        var q = new CountUnitsData { WithPlayerUID = player, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true }; var l = new List<int>(); var r = bus.Gameplay.CountUnits.Invoke(ref q); if (r != null) foreach (var x in r) if (entByUid.ContainsKey(x) && PosOf(x) != Vector3.zero) l.Add(x); return l;
    }
    static Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent UnitOf(int u) => NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(entByUid[u]);
    static bool FootUnit(int u) => (int)(UnitOf(u)?.UnitData?.Type ?? 0) == 2;
    static void SquadsIntoHouses(EcsEventBus bus)
    {
        var foes = new List<int>(); foreach (var kv in sc._gameSession._players) if (kv.Value != null && kv.Value.TeamSide.ToString() == "Bravo") { foes.AddRange(UnitsOf(bus, kv.Value.UID)); foreach (var b in bots) b.EnemyTeamUid = kv.Value.TeamUid; } var full = new HashSet<long>(); SquadLog($"{houseList.Count} houses on the map, {foes.Count} enemy units");
        foreach (var l in squadLane)
        {
            l.Z = zones.FirstOrDefault(z => z != null && z.Data != null && (z.Data.HUDText ?? "").Trim().Equals(l.Zone, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidOperationException($"no zone {l.Zone}"); l.At = l.Z.transform.position; l.Ours.AddRange(UnitsOf(bus, l.B.Uid)); l.Foes.AddRange(foes.Where(u => Flat(PosOf(u), l.At) < 300f));
            foreach (int u in l.Ours.Concat(l.Foes)) l.Worth[u] = UnitOf(u)?.UnitData?.Cost ?? 0; l.Ours0 = l.Ours.Sum(u => l.Worth[u]); l.Foes0 = l.Foes.Sum(u => l.Worth[u]); int none = 0;
            // the nearest free house: a defender within 300 m of the middle, one of ours within 240 m of where it stands and 900 m from the middle at least
            void In(List<int> who, Func<House, bool> ok) { foreach (int u in who.Where(FootUnit).OrderBy(u => Flat(PosOf(u), l.At))) { var p = PosOf(u); MenOf(u); var h = houseList.Where(h => ok(h) && h.Room >= menNow && !full.Contains(Cell(h.At)) && Flat(h.At, p) < 120f).OrderBy(h => Flat(h.At, p)).FirstOrDefault(); if (h == null) { none++; continue; } full.Add(Cell(h.At)); MoveS(bus, new MoveSimpleData { TargetVector = new Vector3(h.At.x, p.y, h.At.z), PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "", AtDestination = NodeAtDestinationAction.UnloadAndEnterSingleBuilding }); } }
            In(l.Foes, h => Flat(h.At, l.At) < 150f); In(l.Ours, h => Flat(h.At, l.At) > 450f); SquadLog($"lane {l.No} {l.Zone}: ours {l.Ours.Count(FootUnit)} squads and {l.Ours.Count(u => !FootUnit(u))} vehicles worth {l.Ours0:0}, his {l.Foes.Count(FootUnit)} and {l.Foes.Count(u => !FootUnit(u))} worth {l.Foes0:0}, {none} without a house near");
        }
    }
    static void SquadsStart(float now)
    {
        foreach (var l in squadLane)
        {
            var b = l.B; l.Ours.RemoveAll(u => !entByUid.ContainsKey(u)); var tf = new TaskForce { Kind = Role.Inf, StageAt = now }; foreach (int u in l.Ours) { bool foot = FootUnit(u); b.Units[u] = foot ? Role.Inf : Role.Armor; if (foot) b.Infantry.Add(u); b.Value[u] = l.Worth[u]; tf.Units.Add(u); } b.Forces.Add(tf);
            // home lies behind its squads, his behind the village: the muster point and the way back are on the right side. The match is 10 minutes old: the rules of the opening are over
            float a = squadLanes[l.No - 1].side * Mathf.Deg2Rad; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); b.Spawn = l.At + d * 2500f; b.EnemySpawn = l.At - d * 2500f; b.BattleAt = now - 600f; b.Group.ZoneSince = now; b.Goal = l.At; b.NextOrder = now; b.NextUnloadCheck = now + 0.5f; b.NextReport = now + 60f;
            b.Army.G[0].Command = new OpsCommand { Zone = l.Z.Data.UID, Stance = "push", Until = float.MaxValue, At = 600f, Insisted = true };
            SquadLog($"lane {l.No} {l.Zone} starts: {l.Ours.Count(garrisoned.Contains)} of {l.Ours.Count(FootUnit)} squads in houses, {l.Ours.Count(u => Flat(PosOf(u), l.At) < 450f)} nearer than 900 m; his {l.Foes.Count(u => entByUid.ContainsKey(u) && garrisoned.Contains(u))} of {l.Foes.Count(u => entByUid.ContainsKey(u) && FootUnit(u))} in houses; the zone is {SquadOwner(l)}");
        }
    }
    static string SquadOwner(SquadLane l) => l.Z.CapturedBy == null ? "nobody's" : l.Z.CapturedBy.UID == l.B.TeamUid ? "ours" : "his";
    static void SquadLook(SquadLane l, float t, float now)
    {
        string owner = SquadOwner(l); if (owner != "his" && l.Neutral < 0f) l.Neutral = t; if (owner == "ours" && l.Taken < 0f) l.Taken = t; l.In300 = l.In500 = 0f;
        foreach (int u in l.B.Infantry)
        {
            if (!l.B.Units.ContainsKey(u) || !entByUid.ContainsKey(u)) continue; var p = PosOf(u); if (p == Vector3.zero) continue; float d = Flat(p, l.At); if (d < 250f) l.In500++; if (d < 150f) l.In300++; bool inside = garrisoned.Contains(u); if (aimedAt.ContainsKey(u) || StressOf(u) > 0) { if (inside) l.HouseFire++; else l.OpenFire++; }
            long house = !inside ? 0 : houseAt.TryGetValue(HouseCell(p.x, p.z), out var h) ? Cell(h.At) : Cell(p); bool was = l.Inside.TryGetValue(u, out var i); if (was && i.house == house) continue;
            if (was) { l.Inside.Remove(u); l.Left[u] = (i.house, now); if (now - i.at < 15f) l.InOut++; }
            if (inside) { l.Inside[u] = (house, now); if (l.Left.TryGetValue(u, out var left) && left.house == house && now - left.at <= 60f) l.Back60++; }
        }
    }
    // from Send: a leg towards the goal, and the order that calls it back
    static void SquadTestSent(Bot b, int u, SquadAct act, float now)
    {
        if (squadPhase != 2 || squadLane.FirstOrDefault(l => l.B == b) is not { } l) return;
        if (act.Rule is 5 or 6 && intents.TryGetValue(u, out var i) && i.Purpose == SquadPurpose.Advance) { long goal = Cell(new Vector3(i.X, 0f, i.Z)); if (!l.Leg.TryGetValue(u, out var on) || on.goal != goal) if (l.Was.TryGetValue((u, goal), out float since) && now - since <= 600f) l.Again++; l.Legs++; l.Leg[u] = (goal, now); }
        else if (act.Rule is 1 or 3 && l.Leg.Remove(u, out var leg)) { l.Was[(u, leg.goal)] = now; if (now - leg.at <= 45f) l.Called++; }
    }
    static string SquadLine(SquadLane l, float t, string head)
    {
        float ours = l.Ours.Where(entByUid.ContainsKey).Sum(u => l.Worth[u]), his = l.Foes.Where(entByUid.ContainsKey).Sum(u => l.Worth[u]); int alive = l.B.Infantry.Count(l.B.Units.ContainsKey);
        return string.Create(Inv, $"{head}run {squadRun} lane {l.No} {l.Zone} arm {l.Arm} t={t:0} | within 500 m {l.In500:0}, 300 m {l.In300:0} of {alive} squads, {l.B.Infantry.Count(garrisoned.Contains)} in houses | legs {l.Legs}, called back {l.Called}, the same house again {l.Again}, back in the house it left {l.Back60}, in and out under 15 s {l.InOut} | under fire s: open {l.OpenFire:0}, house {l.HouseFire:0} | lost ours {l.Ours0 - ours:0} his {l.Foes0 - his:0} | zone {SquadOwner(l)}, neutral at {l.Neutral:0}, ours at {l.Taken:0} | {l.B.Army.G[0].State}");
    }
}
