// FA Commander, the LLM's team only: a squad that takes fire outside a building goes into the nearest one (Osama 24 Dec 2026, 03:04: "whenever infantry takes fire, it goes into the nearest building, this is so simple").
// The rule was there (NeverInTheOpen), but behind five others: a squad on its way to a building 150 away kept to it past one 15 away ("one cover at a time"), trees counted as good enough, a building another squad was sent to was
// left out although it had room, one order every 5 s, and a squad on its way to the depot was not asked. In matches g68 and g69 half of the squads it did send were inside after 15 s.
// Now it comes first, every second: takes fire = somebody aims at it, stress, or it has lost men or health in the last second. The nearest building with room for it, up to 600 away: "no exceptions" (03:07), so also a
// squad that goes to be healed, waits for a ride, has a watch post or stands in trees. Until it is inside no other order reaches it (gate). It stands beside the door for 8 s, or is on the way for 30 s and more: it cannot get in there, that building is left
// out for this rule for 90 s and it takes the next. Only what cannot be entered is left out: too few places, or an enemy in it; and the building it has just fled from by the far side (CommanderFlee.cs)
// Match g70, 03:19 ("I'm literally watching an infantry squad dance around a building while he's getting shot at"): 6 of 23 times it was not inside after 15 s. "Beside the door" was 45 from the middle of the building, so a squad with 30
// to run was given up after 8 s, just before the door, and sent to the next building, and so on. Now only a squad that stands still counts (StoodFor), and it is not told again while it runs or files in.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.ScriptEngine.Data;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class RunIn { public Vector3 At, From; public float Start, First, Told; public int Tries = 1; public bool Again; }
    static readonly Dictionary<int, RunIn> runIn = new(); static readonly Dictionary<int, float> hpWas = new(), lastFire = new(); static readonly Dictionary<long, float> shutDoor = new(); static int underLogs;
    // how long a squad on foot has stood within 3 of the same spot; kept up every second (UnderFire is called for every squad)
    static readonly Dictionary<int, (Vector3 at, float since)> stood3 = new();
    static float StoodFor(int u, Vector3 p, float now) { if (!stood3.TryGetValue(u, out var s) || Flat(s.at, p) > 3f) { stood3[u] = (p, now); return 0f; } return now - s.since; }
    // true = this rule has the squad, no other one may move it
    static bool UnderFire(EcsEventBus bus, Bot b, int u, float now)
    {
        if (coverBroken || !b.Units.ContainsKey(u) || Aboard(u)) { runIn.Remove(u); return false; }
        var p = PosOf(u); if (p != Vector3.zero) StoodFor(u, p, now); float hp = b.Hp.GetValueOrDefault(u, 1f); bool hurt = hpWas.TryGetValue(u, out float before) && hp < before - 0.01f; hpWas[u] = hp; bool fired = hurt || aimedAt.ContainsKey(u) || StressOf(u) > 0, runs = runIn.TryGetValue(u, out var r); if (fired) lastFire[u] = now;
        if (garrisoned.Contains(u))
        {
            if (runs) { runIn.Remove(u); S(b, "under_fire_inside"); S(b, now - r.First <= 15f ? "under_fire_inside_15s" : "under_fire_inside_late"); if (underLogs++ < 120) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} is in a building {now - r.First:0} s after it took fire{(r.Tries > 1 ? $", building {r.Tries}" : "")}"); }
            return false;
        }
        if (!fired && !runs) return false; S(b, "under_fire_outside_seconds"); if (p == Vector3.zero) return runs;
        if (runs)
        {
            float still = Math.Min(StoodFor(u, p, now), now - r.Start); bool shut = still > 8f && r.Again || now - r.Start > 30f + Flat(r.At, r.From) / 3f;
            if (!shut) { if (still > 4f && !r.Again) { r.Again = true; GoIn(bus, b, u, r, now); } return true; }
            ShutAt(r.At, now); shutDoor[Cell(r.At)] = now + 90f; S(b, "under_fire_door_shut"); if (!fired) { runIn.Remove(u); return false; }   // nobody shoots at it any more: the other rules find it a place
        }
        if (!NearestHouse(b, u, p, now, out var at)) { runIn.Remove(u); S(b, "under_fire_no_building"); return false; }
        if (runs) { r.At = at; r.Start = now; r.Again = false; r.Tries++; } else { runIn[u] = r = new RunIn { At = at, Start = now, First = now }; S(b, "under_fire"); if (underLogs++ < 120) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} takes fire ({(aimedAt.TryGetValue(u, out var by) ? by : hurt ? "hit" : "stress")}), nearest building {Flat(p, at):0} away"); }
        r.From = p; GoIn(bus, b, u, r, now); return true;
    }
    static void GoIn(EcsEventBus bus, Bot b, int u, RunIn r, float now)
    {
        r.Told = now; hops.Remove(u); bound.Remove(u); justOut.Remove(u); onWay.Remove(u); if (b.Watch.Remove(u)) b.NoWatch[u] = now + 60f; b.Cover[u] = (-760, r.At);
        MoveS(bus, new MoveSimpleData { TargetVector = r.At, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "",
            AtDestination = NodeAtDestinationAction.UnloadAndEnterSingleBuilding });
        try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); } catch { }
        Note(b, u, "UnderFire");
    }
    // the nearest building with room for this squad besides the ones of ours that are in it or run to it; not one an enemy stands at
    static bool NearestHouse(Bot b, int u, Vector3 p, float now, out Vector3 at)
    {
        at = p; MenOf(u); int men = menNow; if (!RealHouses) return false; float best = 600f; bool ran = now - fled.GetValueOrDefault(u, -99f) < 40f; var full = new Dictionary<House, int>(); var foes = Known2(b).Where(e => now - e.T < 40f && e.Type is not (8 or 16) && Flat(e.At, p) < 640f).Select(e => e.At).ToList();
        void In(Vector3 q, int k) { if (houseAt.TryGetValue(HouseCell(q.x, q.z), out var h)) full[h] = full.GetValueOrDefault(h) + Math.Max(1, AiFacts.SquadSize(unitIdOf.GetValueOrDefault(k))); }
        foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var k in o.Infantry) if (k != u) { if (garrisoned.Contains(k)) { var q = PosOf(k); if (q != Vector3.zero && Flat(q, p) < 640f) In(q, k); } else if (runIn.TryGetValue(k, out var r) && Flat(r.At, p) < 640f) In(r.At, k); }
        foreach (float reach in new[] { 100f, 300f, 600f })
        {
            for (float dx = -reach; dx <= reach; dx += 10f) for (float dz = -reach; dz <= reach; dz += 10f)
            {
                float d = Mathf.Sqrt(dx * dx + dz * dz); if (d >= best || d > reach) continue; var q = new Vector3(p.x + dx, p.y, p.z + dz); if (HouseAt(q) is not { } h || h.Room - full.GetValueOrDefault(h) < men) continue;
                long cell = Cell(h.At); if (shutDoor.TryGetValue(cell, out float shut) && shut > now || ran && noEntry.TryGetValue(cell, out float left) && left > now || foes.Any(f => Flat(f, h.At) < 25f)) continue; best = d; at = new Vector3(h.At.x, p.y, h.At.z);
            }
            if (best < reach) return true;
        }
        return false;
    }
}
