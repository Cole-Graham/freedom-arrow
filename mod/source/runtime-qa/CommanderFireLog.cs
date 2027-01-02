// FA Commander, log only: at what the guns, mortars and strike planes of the general's team aim (Osama 29 Dec 2026, 22:53, match 466b8ee6: "does the AI have god visioin he keeps sniping supply depots"; Virgil V391). Each order's line says what the
// enemy cluster is made of, how long ago it was last seen and by which of our units (the first in the game's own VisibleTo, which may be a player's unit of that team). "NOT SEEN" marks a fault: nothing known there, last seen more than 75 s ago, or no observer.
// There may be a second gunner: the game's own artillery AI, on for every gun of a bot since dev.11 (Commander.Autofire). Whether it fires for our bots is not proven (match 10361354 leaves it open); if it does, nothing of the above says at what. The game's code (build 27569374): it takes enemy groups made of units
// that are spotted at that moment (EntityQueryBuilder.With<FogOfWarVisibleMarker>), or the place an enemy gun fired from (counter-battery), and that place needs no sight. OwnFire notes when the ammunition of a gun falls without an order.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.AI.Systems;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static int shotLogs, ownFireLogs; static float ownFireAt; static bool ownFireBroken; static readonly Dictionary<int, (float at, float pct)> gunHad = new();
    static string LogKind(int role, int type) => role == AiUnit.CargoTruck ? "supply truck" : KindName(new Seen { Role = role, Type = type });
    static string AimedAt(Bot b, Vector3 at, float within, float now)
    {
        try
        {
            var l = KnownAndSights(b, now).Where(e => e.Type is not (8 or 16) && Flat(e.At, at) < within).OrderBy(e => now - e.T).ToList(); if (l.Count == 0) return " | target: nothing known there, NOT SEEN";
            float age = now - l[0].T, old = now - l[^1].T; string what = string.Join(", ", l.GroupBy(e => LogKind(e.Role, e.Type)).OrderByDescending(g => g.Sum(e => e.Cost)).Select(g => $"{g.Count()} {g.Key}")), eye = l[0].By == "" ? "nobody of ours" : $"our {l[0].By}, {l[0].ByFar:0} from it";
            return $" | target: {what}; last seen {age:0}{(l.Count > 1 && old - age >= 1f ? $" to {old:0}" : "")} s ago by {eye}{(age > 75f || l[0].By == "" ? ", NOT SEEN" : "")}";
        }
        catch (Exception e) { return " | target: not readable, " + e.Message; }
    }
    // every 9 s: a gun or mortar with less ammunition than before and no order of ours in the last 45 s
    static void OwnFire(EcsEventBus bus, List<Bot> team, float now)
    {
        if (ownFireBroken || now - ownFireAt < 9f) return; ownFireAt = now;
        try
        {
            foreach (var b in team) foreach (var u in b.Units.Where(k => k.Value == Role.Arty).Select(k => k.Key).ToList())
            {
                float pct = GunAmmo(bus, u); bool had = gunHad.TryGetValue(u, out var was); gunHad[u] = (now, pct); if (!had || pct < 0f || pct > was.pct - 0.5f || now - was.at > 30f || now - gunFired.GetValueOrDefault(u, -99f) < 45f) continue;
                S(b, "gun_own_fire"); if (!Few(ownFireLogs++, 40)) continue; var p = PosOf(u); var (min, max) = GunRange(b, u); bool bravo = b.Side == "Bravo"; bool In(Vector3 q) => Flat(q, p) is var d && d >= min && d <= max;
                var groups = (bravo ? AiTargetDetectionSystem.GroupsAlpha : AiTargetDetectionSystem.GroupsBravo)?.TryCast<Il2CppSystem.Collections.Generic.List<DetectedUnitsGroup>>(); var spots = (bravo ? AiTargetDetectionSystem.CBTargetsAlpha : AiTargetDetectionSystem.CBTargetsBravo)?.TryCast<Il2CppSystem.Collections.Generic.List<DetectedFireSpot>>();
                var g = new List<string>(); if (groups != null) foreach (var x in groups) if (x != null && In(x.Center)) g.Add($"{x.GroupCost} points at {x.Center.x:0},{x.Center.z:0}"); var c = new List<string>(); if (spots != null) foreach (var x in spots) if (x != null && In(x.Position)) c.Add($"{x.Position.x:0},{x.Position.z:0} {x.TimeSinceLastShot:0} s ago");
                Log($"bot {b.Uid} t={now - b.BattleAt:0}: gun {u} fired without an order of ours ({was.pct:0} -> {pct:0} % ammo): the game's own artillery AI. In its range now: spotted enemy groups [{string.Join("; ", g.Take(4))}], places an enemy gun fired from [{string.Join("; ", c.Take(4))}]");
            }
        }
        catch (Exception e) { ownFireBroken = true; Log("own fire of the guns not read, off: " + (e.InnerException ?? e).Message); }
    }
}
