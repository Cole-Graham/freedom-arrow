// FA Commander: a tank of the general's team tows a vehicle with a red engine to the nearest supply dump (AiTow.cs has why and which). The towing itself is Aurka's Tow mod (FATow.dll, Tow.Bots, called by reflection); it is in dev builds only, without it
// this does nothing. Always on (tow_broken 0 stops it); the ordinary bots: Lateralus decides. No hook. While it lasts both are under a lock (CommanderDirect.cs), so no other rule orders them; a direct order for one of them ends it.
// Way: the tank drives there and hitches (Tow, 5 s), drives past the dump, lets go and goes back to its group; the vehicle waits there until its engine runs again, then it is the Commander's as well.
// Given up when a known enemy is near one of them, the tank is hit, Tow has let go, or the time is over; that vehicle is left alone for 2 min. Logs: FA_TOW, each step; its first error switches it off for the match.
// Counters: tow_started, tow_done (repaired), tow_there, tow_given_up and tow_given_up_<why>; tow_red: vehicles seen with a red engine
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Role = FreedomArrow.AiRole;
using Entity = Il2CppDefaultEcs.Entity;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class TowJob { public Bot B; public int Tower, Broken; public Vector3 Dump, Stop; public float At, StepAt, Hp, BrokenHp; public int Step; public bool Drives; }   // Step: 1 on its way, 2 hitching, 3 pulling, 4 the vehicle waits at the dump, the tank is gone
    static readonly List<TowJob> tows = new(); static readonly Dictionary<int, (Vector3 at, float since)> towStood = new(); static readonly Dictionary<int, float> towTired = new(); static readonly HashSet<int> towRed = new(); static bool towOff, towLooked; static int towLogs; static float towAt;
    static Func<bool> towReady; static Func<Entity, int> towMobility, towState; static Func<Entity, Entity, string> towWhyNot, towStart; static Action<Entity> towStop;
    static void TowReset() { tows.Clear(); towStood.Clear(); towTired.Clear(); towRed.Clear(); towOff = false; towLogs = 0; towAt = 0f; }
    static void TowSay(Bot b, float now, string s) { if (Few(towLogs++, 200)) Log($"FA_TOW bot {b.Uid} t={now - b.BattleAt:0}: {s}"); }
    static bool TowMod()
    {
        if (towLooked) return towReady != null; towLooked = true; var t = HarmonyLib.AccessTools.TypeByName("Tow.Bots"); if (t == null) { Log("FA_TOW off: this build has no FATow.dll with the way in for bots"); return false; }
        T F<T>(string name) where T : Delegate => (T)Delegate.CreateDelegate(typeof(T), t.GetMethod(name, BindingFlags.Public | BindingFlags.Static) ?? throw new MissingMethodException("Tow.Bots." + name));
        towMobility = F<Func<Entity, int>>("Mobility"); towState = F<Func<Entity, int>>("State"); towWhyNot = F<Func<Entity, Entity, string>>("WhyNot"); towStart = F<Func<Entity, Entity, string>>("Start"); towStop = F<Action<Entity>>("Stop"); towReady = F<Func<bool>>("Ready"); Log("FA_TOW: Tow.Bots found"); return true;
    }
    static float TowHp(EcsEventBus bus, int u) { try { return bus.Gameplay.GetAverageUnitsHP.Invoke(Ints(new List<int> { u })); } catch { return 0f; } }
    static bool Ent(int u, out Entity e) => entByUid.TryGetValue(u, out e) && e.IsAlive;
    // every 2 s, for the whole team of the general
    static void Tows(EcsEventBus bus, List<Bot> team, float now)
    {
        if (towOff || team.Count == 0 || now < towAt || tows.Count == 0 && team.All(b => Tune.TowBroken.For(b.Uid) < 0.5f)) return; towAt = now + 2f;
        try
        {
            if (!TowMod() || !towReady()) return; theBus = bus; var foes = Known2(team[0]).Where(e => now - e.T < 60f).Select(e => (e.At.x, e.At.z)).ToList();
            foreach (var j in tows.ToList()) TowStep(bus, j, foes, now);
            foreach (var b in team) if (AiRules.TowBroken.On(b.Group.Plus) && Tune.TowBroken.For(b.Uid) >= 0.5f && tows.Count(j => j.B == b && j.Step < 4) < (int)Tune.TowMost.For(b.Uid)) TowLook(bus, b, foes, now);
        }
        catch (Exception x) { towOff = true; Err("FA_TOW, off from here on", x); foreach (var j in tows.ToList()) try { TowEnd(j, "", now); } catch { } tows.Clear(); }
    }
    static void TowLook(EcsEventBus bus, Bot b, List<(float x, float z)> foes, float now)
    {
        var broken = new List<AiTow.Spot>(); var tanks = new List<AiTow.Spot>();
        foreach (var (u, r) in b.Units)
        {
            if (r is not (Role.Armor or Role.Ifv or Role.AT or Role.AA or Role.Arty or Role.Recon or Role.Transport or Role.Supply) || b.Infantry.Contains(u) || Locked(u) || Aboard(u) || !Ent(u, out var e)) continue; var p = PosOf(u); if (p == Vector3.zero) continue;
            var s = new AiTow.Spot { Id = u, X = p.x, Z = p.z, Value = b.Value.GetValueOrDefault(u) }; int crit = towMobility(e);
            if (crit == 2)
            {
                if (towRed.Add(u)) { S(b, "tow_red"); TowSay(b, now, $"{r} {u} worth {s.Value:0} has a red engine"); } if (!towStood.TryGetValue(u, out var was) || Flat(was.at, p) > 3f) { towStood[u] = (p, now); continue; }
                if (now - was.since >= 6f && now - towTired.GetValueOrDefault(u, -999f) >= 120f && !aimedAt.ContainsKey(u) && !dangers.ContainsKey(u)) broken.Add(s); continue;
            }
            towStood.Remove(u); towRed.Remove(u);
            if (r == Role.Armor && crit is 0 or 1 && b.Hp.GetValueOrDefault(u, 1f) >= 0.6f && !aboard.ContainsValue(u) && !b.Retreating.ContainsKey(u) && !saving.ContainsKey(u) && !aimedAt.ContainsKey(u) && !dangers.ContainsKey(u) && !Posted(b, u) && !b.Cappers.Values.Any(c => c.u == u) && !b.Army.G.Any(g => g.Wave.Contains(u) || g.Post.ContainsKey(u)) && AiTow.Clear(p.x, p.z, foes, Tune.TowClear.For(b.Uid))) tanks.Add(s);
        }
        if (broken.Count == 0 || tanks.Count == 0) return; var dumps = Dumps(b).Where(c => c.kg >= 300f).Select(c => (c.at.x, c.at.z)).ToList();
        var pick = AiTow.Pick(broken, tanks, dumps, foes, (t, v) => Ent(t, out var a) && Ent(v, out var c) && towWhyNot(a, c) == null, Tune.TowWorth.For(b.Uid), Tune.TowReach.For(b.Uid), Tune.TowFar.For(b.Uid), Tune.TowClear.For(b.Uid), AiSupply.Radius * 0.7f);
        if (pick is not { } q || Aside("tow", b, q.broken, "had it towed to the supply") || !Ent(q.tower, out var tower) || !Ent(q.broken, out var hulk)) return;
        var at = PosOf(q.broken); foreach (int u in new[] { q.tower, q.broken }) { Unbook(b, u); locks[u] = new Hold { Id = "tow", Do = "tow", B = b, At = now, Until = now + 3600f, Silent = true, Seen = PosOf(u) }; Note(b, u, "Tow"); } LeaveWay(bus, q.tower);
        string no = towStart(tower, hulk); if (no != null) { Free(q.tower); Free(q.broken); towTired[q.broken] = now; S(b, "tow_refused"); TowSay(b, now, $"tank {q.tower} does not tow {q.broken}: {no}"); return; }
        var (x, z) = AiTow.Stop(at.x, at.z, q.x, q.z, 18f); tows.Add(new TowJob { B = b, Tower = q.tower, Broken = q.broken, Dump = new Vector3(q.x, at.y, q.z), Stop = new Vector3(x, at.y, z), At = now, StepAt = now, Step = 1, Hp = TowHp(bus, q.tower), BrokenHp = TowHp(bus, q.broken) }); S(b, "tow_started");
        TowSay(b, now, $"tank {q.tower} goes to {b.Units[q.broken]} {q.broken}, {Flat(PosOf(q.tower), at):0} away, to tow it {Flat(at, new Vector3(q.x, at.y, q.z)):0} to the supply"); llm?.Tell($"a tank of bot {b.Uid} tows a vehicle with a broken engine back to the supply");
    }
    static bool TowHolds(int u) => locks.TryGetValue(u, out var h) && h.Do == "tow";
    static void TowStep(EcsEventBus bus, TowJob j, List<(float x, float z)> foes, float now)
    {
        var b = j.B; bool hulk = b.Units.ContainsKey(j.Broken) && Ent(j.Broken, out _), tank = b.Units.ContainsKey(j.Tower) && Ent(j.Tower, out _); if (!hulk) { TowEnd(j, "lost", now); return; } Ent(j.Broken, out var v); var p = PosOf(j.Broken); float clear = 0.7f * Tune.TowClear.For(b.Uid);
        if (j.Step == 4)
        {   // at the dump: until the engine runs, 4 min at most; an enemy near does not matter, it cannot move
            if (!TowHolds(j.Broken)) { tows.Remove(j); return; } bool runs = towMobility(v) is 0 or 1; if (!runs && now - j.StepAt < 240f) return; tows.Remove(j); towTired[j.Broken] = now; Free(j.Broken); S(b, runs ? "tow_done" : "tow_not_repaired"); TowSay(b, now, $"{j.Broken} {(runs ? $"drives again, {now - j.StepAt:0} s at the supply" : "is still broken after 4 min at the supply")}"); return;
        }
        if (!tank) { TowEnd(j, "tower_lost", now); return; } if (!TowHolds(j.Tower) || !TowHolds(j.Broken)) { TowEnd(j, "other_order", now); return; } Ent(j.Tower, out var t); var a = PosOf(j.Tower); float hp = TowHp(bus, j.Tower);
        if (hp > 0f && hp < j.Hp - 0.01f * Math.Max(1f, j.Hp)) { TowEnd(j, "tower_hit", now); return; } if (!AiTow.Clear(a.x, a.z, foes, clear) || !AiTow.Clear(p.x, p.z, foes, clear)) { TowEnd(j, "enemy", now); return; }
        int state = towState(t); if (state == 0) { if (towMobility(v) is 0 or 1) { TowEnd(j, "runs_again", now); return; } TowEnd(j, j.Step == 1 ? "not_reached" : "rope", now); return; }
        if (state != j.Step) { j.Step = state; j.StepAt = now; TowSay(b, now, state == 2 ? $"tank {j.Tower} hitches {j.Broken}" : $"tank {j.Tower} pulls {j.Broken}, {Flat(p, j.Dump):0} to go"); }
        if (now - j.At > Tune.TowFor.For(b.Uid) || j.Step == 1 && now - j.StepAt > 150f) { TowEnd(j, "time", now); return; } if (j.Step != 3) return;
        if (!j.Drives || now - j.StepAt > 45f) { j.Drives = true; j.StepAt = now; directNow = true; try { MoveS(bus, new MoveSimpleData { TargetVector = j.Stop, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { j.Tower }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "", AtDestination = NodeAtDestinationAction.Nothing }); } finally { directNow = false; } }
        if (Flat(p, j.Dump) > AiSupply.Radius * 0.6f) return;
        // the resupply order as for every damaged unit: it is within reach and need not drive
        towStop(t); var dump = Dumps(b).OrderBy(c => Flat(c.at, p)).FirstOrDefault(); if (dump.e.IsAlive) { directNow = true; try { Resupply(j.Broken, dump.e, Vector3.zero); } finally { directNow = false; } }
        j.Step = 4; j.StepAt = now; S(b, "tow_there"); TowSay(b, now, $"{j.Broken} is at the supply after {now - j.At:0} s, tank {j.Tower} goes back"); Free(j.Tower);
    }
    static void TowEnd(TowJob j, string why, float now)
    {
        tows.Remove(j); towTired[j.Broken] = now; if (Ent(j.Tower, out var t)) towStop(t); foreach (int u in new[] { j.Tower, j.Broken }) if (TowHolds(u)) Free(u);
        if (why == "") return; if (why == "runs_again") S(j.B, "tow_done"); else { S(j.B, "tow_given_up"); S(j.B, "tow_given_up_" + why); } TowSay(j.B, now, $"tank {j.Tower} and {j.Broken}: over, {why.Replace('_', ' ')}");
    }
}
