// FA Commander, the LLM's team only (BattleGroup.Plus): a bot's army in up to four groups, and shells where the general wants them (Osama 23 Dec 2026, proposal v2; AiForces.cs has the rules).
//  - Regroup: every order pass the game's units become pieces (a vehicle with its squads, a squad on foot) and AiForces brings the groups to what the general wants. Empty rides follow their squads.
//  - Each group is planned by the code that planned the whole army: Bot.Group is the group being planned, group A outside these calls.
//  - Fires: every gun in range shells the strongest known enemy at the named zone; "wait" holds the groups that go there until the shells have landed, 60 s at most.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static int forceLogs;
    static IEnumerable<BattleGroup> TeamGroups(Bot b) => bots.Where(o => o.TeamUid == b.TeamUid).SelectMany(o => o.Army.Groups());
    // the group the bot's helicopters and other single helpers go with: the strongest one
    static BattleGroup Lead(Bot b) => b.Army.Groups().OrderByDescending(g => g.Value).First();
    static void Leave(Bot b, int u) { foreach (var g in b.Army.G) g.Wave.Remove(u); }

    static void Regroup(Bot b, List<TaskForce> line, float now)
    {
        var l = line.SelectMany(f => f.Units).Distinct().Where(b.Units.ContainsKey).ToList(); var riders = l.Where(u => aboard.TryGetValue(u, out int c) && c != 0 && b.Units.ContainsKey(c)).GroupBy(u => aboard[u]).ToDictionary(k => k.Key, k => k.ToList()); var es = Known(b, now); var pieces = new List<ForcePiece>();
        foreach (var u in l)
        {
            if (Aboard(u)) continue; var r = b.Units[u]; bool foot = b.Infantry.Contains(u); if (r == Role.Transport && !riders.ContainsKey(u)) continue; var p = PosOf(u); if (p == Vector3.zero) p = b.LastPos.GetValueOrDefault(u, b.Spawn);
            var piece = new ForcePiece { Id = u, X = p.x, Z = p.z }; if (r != Role.Transport) piece.Add(r); if (riders.TryGetValue(u, out var rs)) foreach (var x in rs) { piece.With.Add(x); piece.Add(b.Units[x]); }
            // a squad on foot without its ride does not walk to another group across the map
            if (foot && !(b.HomeT.TryGetValue(u, out int car) && b.Units.ContainsKey(car) && Flat(PosOf(car), p) < 800f)) piece.Reach = 1200f;
            piece.Free = !saving.ContainsKey(u) && !aimedAt.ContainsKey(u) && !b.Retreating.ContainsKey(u) && !b.Pickup.ContainsKey(u) && !b.Watch.ContainsKey(u) && !b.Watch.Values.Any(w => w.Car == u) && !b.Cappers.Values.Any(c => c.u == u) && !b.Army.G.Any(g => g.Post.ContainsKey(u))
                && !(b.Raid != null && (b.Raid.Car == u || b.Raid.Escort == u || b.Raid.Men.Contains(u) || piece.With.Any(b.Raid.Men.Contains))) && AiOps.EnemyAt(es, p.x, p.z, 700f) < 60f;
            pieces.Add(piece);
        }
        (float, float) Where(int n) { int id = b.Army.G[n].Command?.Zone ?? b.Army.G[n].Zone; var z = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == id); var p = z != null ? z.transform.position : b.Spawn; return (p.x, p.z); }
        var moved = b.Army.Assign(pieces, Where, n => b.Plan.Requests.Any(q => q.For == n) || (b.Sink != null && b.Bought?.For == n)); foreach (var u in moved.Keys) b.Garrison.Remove(u);
        foreach (var u in l.Where(u => !Aboard(u) && b.Units[u] == Role.Transport && !riders.ContainsKey(u))) { var own = b.HomeT.Where(k => k.Value == u && b.Units.ContainsKey(k.Key)).Select(k => k.Key).ToList(); b.Army.Set(u, own.Count > 0 ? b.Army.Of(own[0]) : 0); }
        if (moved.Count > 0) { S(b, "group_moves", moved.Count); if (forceLogs++ < 150) Log($"bot {b.Uid} t={now - b.BattleAt:0}: groups {string.Join(", ", b.Army.Groups().Select(g => $"{g.Id} {pieces.Where(p => b.Army.Of(p.Id) == g.Part).Sum(p => p.Size)}"))} ({moved.Count} piece(s) changed: {string.Join(", ", moved.GroupBy(m => m.Value).Select(m => $"{m.Count()} to {"ABCD"[m.Key]}"))})"); }
    }

    // ---- the general's fire orders ----
    static float fireAt; static int fireLogs;
    static void Fires(EcsEventBus bus, float now, float age)
    {
        if (llm == null || now - fireAt < 3f) return; fireAt = now; var team = bots.Where(b => b.Side == llmSide && b.Group.Plus).ToList(); if (team.Count == 0) return; var a = team[0]; foreach (var g in TeamGroups(a)) g.WaitFire = false;
        bool guns = team.Any(b => b.Units.Any(k => k.Value == Role.Arty && GunRange(b, k.Key).max >= 900f));
        foreach (var f in llm.Fires.ToList())
        {
            var zone = age >= f.Until ? null : zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == f.Zone); if (zone == null) continue; var goal = zone.transform.position; var near = Known2(a).Where(e => now - e.T < 75f && e.Type is not (8 or 16) && Flat(e.At, goal) < 600f).ToList();
            float Round(Vector3 at) => near.Where(e => Flat(e.At, at) < 200f).Sum(e => e.Cost); f.Note = !guns ? "no guns" : near.Count == 0 ? "no known enemy there" : f.FiredAt >= 0f ? "fired" : "no gun in range or loaded yet";
            foreach (var t in near.OrderByDescending(e => Round(e.At)).Take(3)) if (Barrage(bus, a, t.At, Math.Max(80f, Round(t.At)), now)) { if (f.FiredAt < 0f) { f.FiredAt = age; if (fireLogs++ < 60) Log($"t={age:0}: shells on {zone.Data.HUDText} as ordered, an enemy position worth {Round(t.At):0}"); } break; }
            if (AiGeneral.Waits(f, age, near.Count > 0, guns, ShellWait)) foreach (var g in TeamGroups(a)) if (g.Zone == f.Zone) g.WaitFire = true;
        }
    }
    // where the guns of a bot are placed: at the zone to be shelled when one of its groups goes there, else at the first one of the list, else at its strongest group's zone
    static int GunZone(Bot b)
    {
        if (!b.Group.Plus) return b.Group.Zone; var l = llm?.Fires; float age = Time.unscaledTime - b.BattleAt; var f = l?.FirstOrDefault(f => age < f.Until && b.Army.Groups().Any(g => g.Zone == f.Zone)) ?? l?.FirstOrDefault(f => age < f.Until); return f?.Zone ?? Lead(b).Zone;
    }
}
