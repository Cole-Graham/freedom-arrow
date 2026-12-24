// FA Commander, the LLM's team only: a squad in a building that is shot at from further away than it can shoot back leaves by the far side (Osama 24 Dec 2026, 02:41: "if they are leaving a building to flee an unfavorable
// engagement (getting shot at out of range) they can leave the OPPOSITE side to take cover, but that's NOT what I saw, I saw them running out front [...] and dying"). With an enemy in its own range it stays and fights
// (Contact, CommanderGate.cs). Match g66: 13 squads left their building with an enemy within 600, 4 of them ran towards him, one from 317 to 159.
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
    static readonly Dictionary<int, (Vector3 from, float dist, float range, string by)> aimFrom = new();   // squad -> the nearest ground weapon that aims at it now (ReadState)
    static readonly Dictionary<int, float> outRanged = new(), fled = new(); static int fleeLogs;
    static void Flee(EcsEventBus bus, Bot b, float now)
    {
        if (!b.Group.Plus || coverBroken) return;
        foreach (var u in b.Infantry.ToList())
        {
            if (!garrisoned.Contains(u) || !b.Units.ContainsKey(u) || b.Retreating.ContainsKey(u) || !aimFrom.TryGetValue(u, out var a)) { outRanged.Remove(u); continue; }
            var p = PosOf(u); if (p == Vector3.zero) continue; var (soft, at) = Reaches(u);
            if (Known2(b).Any(e => now - e.T < 20f && e.Type is not (8 or 16) && Flat(e.At, p) < (e.Type == 2 ? soft : at)) || a.dist <= at) { outRanged.Remove(u); S(b, "shot_at_fights_back"); continue; }
            if (!outRanged.TryGetValue(u, out float since)) { outRanged[u] = now; continue; } if (now - since < 3f || now - fled.GetValueOrDefault(u, -99f) < 20f) continue;
            if (!FarSide(b, u, p, a.from, now, out var spot, out bool house)) { S(b, "out_ranged_no_cover_behind"); continue; }   // the building is better than the open
            fled[u] = now; outRanged.Remove(u); hops.Remove(u); contactOf.Remove(u); bound.Remove(u); b.Watch.Remove(u); b.NoWatch[u] = now + 60f; ShutAt(p, now); b.Cover[u] = (-750, spot);
            MoveS(bus, new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "",
                AtDestination = house ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
            try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); } catch { }
            Note(b, u, "Flee"); S(b, "leaves_by_the_far_side"); if (fleeLogs++ < 60) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} is shot at by {a.by}, reaches {at:0}: leaves by the far side to {(house ? "a building" : "a spot out of sight")} {Flat(p, spot):0} away, {Flat(spot, a.from) - a.dist:0} further from him");
        }
    }
    // a building the shooter cannot see, else any spot he cannot see: within 60 degrees of straight away from him, the nearest first
    static bool FarSide(Bot b, int u, Vector3 p, Vector3 from, float now, out Vector3 spot, out bool house)
    {
        spot = p; house = false; var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return false; MenOf(u); var away = p - from; away.y = 0f; if (away.sqrMagnitude < 1f) return false; away = away.normalized; float was = Flat(p, from);
        var taken = new HashSet<long>(); Shut(taken, now); taken.Add(Cell(p)); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (k, c) in o.Cover) if (k != u) taken.Add(Cell(c.at));
        foreach (float d in new[] { 60f, 110f, 160f, 210f }) foreach (int deg in new[] { 0, 30, -30, 60, -60 })
        {
            var q = p + Quaternion.Euler(0f, deg, 0f) * away * d; if (!FindCover(q, 40f, taken, out var s, out string kind) || !kind.Contains("building") || Flat(s, p) < 30f || Flat(s, from) < was + 15f || Vector3.Dot(s - p, away) <= 0f || Sees(map, from, s)) continue; spot = s; house = true; return true;
        }
        for (float d = 20f; d <= 200f; d += 20f) foreach (int deg in new[] { 0, 30, -30, 60, -60 })
        {
            var q = p + Quaternion.Euler(0f, deg, 0f) * away * d; if ((int)Pixel(map, q).TerrainData is 3 or 5 || CrossesWater(p, q) || Sees(map, from, q)) continue; spot = q; return true;
        }
        return false;
    }
}
