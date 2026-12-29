// cap_home, the general's team: a unit leaves at once for every empty zone on our side. Osama 28 Dec 2026, live match: "he's forgetting to capture the G point right now", "that's +6", "before the round 2, he should be capturing as much as he can to tick" (Virgil,
// NOTE196). What happened: in the first 2 minutes a ride with its squad was not asked, all vehicles had squads aboard, so Golf (6 points) went to an anti-tank team on foot 2,704 away. It walked for 4 minutes, the time limit gave the zone to a transport,
// and that had it 96 s later. Called by Cappers (Commander.cs), which gives the order and the books
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Data;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static bool CapsHome(Bot b) => AiRules.CapHome.On(b.Group.Plus) && Tune.CapHome.For(b.Uid) >= 0.5f;
    static readonly Dictionary<int, (int u, float d, float at)> capNear = new(); static readonly Dictionary<int, float> capTired = new();   // the way left at the last look, by zone; a unit that got no nearer is not asked again for 2 min
    static void CapsReset() { capNear.Clear(); capTired.Clear(); }
    // no 150 nearer in 40 s and still over 400 away: another one goes
    static bool CapStuck(Bot b, int zone, int u, ObjectiveZoneScript z, float now)
    {
        var p = PosOf(u); if (p == Vector3.zero) return false; float d = Flat(p, z.transform.position); if (!capNear.TryGetValue(zone, out var l) || l.u != u || d < l.d - 150f || d < 400f) { capNear[zone] = (u, d, now); return false; }
        if (now - l.at < 40f) return false; capNear.Remove(zone); capTired[u] = now; S(b, "cap_home_stuck"); return true;
    }
    // the unit of this bot that has the zone soonest, in seconds: a vehicle 17 a second, a fast one on wheels 25, a squad on foot 4. A ride with its squad counts 30 s more and a tank 30 s more: the column to the middle wants them. Each zone the bot already
    // takes counts 40 s, so that the bots share them
    static (int u, float d) CapPick(Bot b, ObjectiveZoneScript z, float now)
    {
        int pick = 0; float best = float.MaxValue; var at = z.transform.position;
        foreach (var tf in b.Forces) if (!tf.Support && tf.Kind is not (Role.Heli or Role.Air or Role.AirAssault)) foreach (var u in tf.Units)
        {
            if (Aboard(u) || !b.Units.TryGetValue(u, out var r) || r is Role.Supply or Role.Other or Role.Arty or Role.AA || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || b.DropAt.ContainsKey(u) || b.Cappers.Values.Any(c => c.u == u) || b.Watch.ContainsKey(u) || b.Garrison.ContainsKey(u) || Posted(b, u)
                || b.Raid?.Car == u || Locked(u) || Kept(b, u, now) || Aside("cappers", b, u, $"looked at it for {z.Data.HUDText}, which is empty") || now - capTired.GetValueOrDefault(u, -999f) < 120f) continue;
            bool foot = b.Infantry.Contains(u); if (foot && b.HomeT.TryGetValue(u, out int own) && b.Units.ContainsKey(own) && Flat(PosOf(own), PosOf(u)) < 60f) continue;   // it is about to be in its ride
            var p = PosOf(u); if (p == Vector3.zero) p = b.LastPos.GetValueOrDefault(u); if (p == Vector3.zero) continue;
            float t = 1.25f * Flat(p, at) / (foot ? 4f : AiFacts.Fast(unitIdOf.GetValueOrDefault(u)) ? 25f : 17f) + (aboard.ContainsValue(u) ? 30f : 0f) + (r == Role.Armor ? 30f : 0f) + 40f * b.Cappers.Count; if (t < best) { best = t; pick = u; }
        }
        return (pick, best);
    }
}
