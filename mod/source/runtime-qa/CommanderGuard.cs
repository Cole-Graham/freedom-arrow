// FA Commander, the LLM's team only: a small guard on a quiet zone (Virgil V788, V792 4). In match 8fb7ad1e three of his six groups, 1,170 of 4,030 points, stood on middle zones of ours with no enemy near while he was ahead and no longer attacked.
// Seven matches: such a zone fell in 1 of 34 five-minute windows when really fewer than 300 points of the enemy stood within 1.5 km, whoever stood on it. Groups of 300 to 500 lost it in 5 of 7 when more came: too many for a quiet zone, too few for an attacked one.
//  - a group B, C or D that holds a middle zone of ours by his order: nobody of the enemy known within 750 and the zone looked at within 120 s, both for 60 s without a break. Not "under 300 known": 24 of 58 such windows had 300 or more there that he did
//    not know of, and 9 of those fell; with nothing known it was 10 of 41, and 2 fell (trade-1231/quiet.py)
//  - its squads in the zone up to guard_worth points stay and hold on: anti-tank teams first, then who sits in a house, then the cheapest. Squads without a ride stay too when the other group is over 1,200 away. All others change to the other group of this bot
//    (the one that attacks, else the nearest) and drive to it at once; nobody waits for them
//  - the guard is still his group with his order. When 300 or more are known there, it and the nearest other group are asked at once (AiGeneral.Points). Group A is left alone: what is bought goes to it
//  - guard_worth 0 (today): counted only. His word beats it: he sets "small_guard" aside, and the group stays whole
// Log: FA_COMMANDER "... small guard ...". Counters: small_guard, small_guard_could, small_guard_point_minutes (points that stand too many, times minutes), small_guard_no_squad. And for every zone a group held when it fell (Virgil V802 4d): zone_fell_watch_silent (a watch team of that group within 750 units = 1.5 km had not fired for 60 s), zone_fell_watch_fired, zone_fell_no_watch. No hook. One fault turns it off for the match
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly Dictionary<(int bot, int part), (int zone, float since, bool said)> calm = new(); static bool smallGuardOff; static float smallGuardBattle = -1f; static int smallGuardLogs;
    static readonly Dictionary<(int bot, int part), int> heldBy = new();
    static void ZoneFell(Bot b, BattleGroup g, OpsZone z, float now)
    {
        var key = (b.Uid, g.Part); if (z == null) { heldBy.Remove(key); return; } if (z.Owner == 1) { heldBy[key] = z.Id; return; } if (!heldBy.TryGetValue(key, out int was)) return; heldBy.Remove(key); if (was != z.Id) return;
        var l = b.Watch.Where(w => b.Units.ContainsKey(w.Key) && b.Army.Of(w.Key) == g.Part && Flat(w.Value.At, new Vector3(z.X, 0f, z.Z)) < 750f).Select(w => w.Key).ToList(); S(b, l.Count == 0 ? "zone_fell_no_watch" : l.Any(u => minds.TryGetValue(u, out var m) && now - m.LastShot < 60f) ? "zone_fell_watch_fired" : "zone_fell_watch_silent");
    }
    // every 6 s for each group, before its plan. true: the group has changed, its plan waits for the next pass
    static bool SmallGuard(Bot b, BattleGroup g, HashSet<int> all, OpsZone z, List<OpsEnemy> es, float now)
    {
        if (smallGuardOff || !AiRules.SmallGuard.On(g.Plus)) return false; if (smallGuardBattle != b.BattleAt) { smallGuardBattle = b.BattleAt; calm.Clear(); heldBy.Clear(); } var key = (b.Uid, g.Part);
        try
        {
            ZoneFell(b, g, z, now); if (z == null || g.Part == 0 || g.Command is not { Stance: "hold" } c || c.Zone != z.Id || now - b.BattleAt >= c.Until || g.WaveValue > 0f || !AiGuard.Calm(z, es)) { calm.Remove(key); return false; }
            if (!calm.TryGetValue(key, out var q) || q.zone != z.Id) { calm[key] = (z.Id, now, false); return false; } if (now - q.since < AiGuard.CalmFor) return false;
            var to = b.Army.Groups().Where(o => o != g && o.Value > 0f && o.Command != null && o.Zone >= 0 && o.Zone != z.Id).OrderBy(o => o.Command.Stance == "hold" ? 1 : 0).ThenBy(o => (o.WaveX - z.X) * (o.WaveX - z.X) + (o.WaveZ - z.Z) * (o.WaveZ - z.Z)).FirstOrDefault(); if (to == null) return false;
            float worth = Tune.GuardWorth.For(b.Uid); bool on = worth >= 1f; if (!on) worth = AiGuard.Worth0; var mid = new Vector3(z.X, 0f, z.Z); float V(int u) => b.Value.GetValueOrDefault(u);
            bool Squad(int u) => b.Infantry.Contains(u) && b.Units[u] is Role.Inf or Role.AT && !Aboard(u) && !b.Retreating.ContainsKey(u) && PosOf(u) != Vector3.zero && Flat(PosOf(u), mid) < z.Radius;
            var stay = AiGuard.Stay(all.Where(Squad).Select(u => (u, AtTeam(b, u), garrisoned.Contains(u), V(u))).ToList(), worth); if (stay.Count == 0) { if (!q.said) { S(b, "small_guard_no_squad"); calm[key] = (q.zone, q.since, true); } return false; }
            bool far = MathF.Sqrt((to.WaveX - z.X) * (to.WaveX - z.X) + (to.WaveZ - z.Z) * (to.WaveZ - z.Z)) > AiGuard.Walk; bool Ride(int u) => Aboard(u) || b.HomeT.TryGetValue(u, out int car) && b.Units.ContainsKey(car) && Flat(PosOf(car), PosOf(u)) < 800f;
            var go = all.Where(u => !stay.Contains(u) && b.Units.ContainsKey(u) && !(far && b.Infantry.Contains(u) && !Ride(u))).ToList(); float free = go.Sum(V); if (free < 60f) return false; S(b, "small_guard_point_minutes", (int)Math.Round(free / 10f));
            string name = zones?.FirstOrDefault(x => x != null && x.Data != null && x.Data.UID == z.Id)?.Data.HUDText ?? z.Id.ToString(), goal = zones?.FirstOrDefault(x => x != null && x.Data != null && x.Data.UID == to.Zone)?.Data.HUDText ?? "", text = $"small guard: {stay.Count} squad(s) of {g.Id} worth {stay.Sum(V):0} on {name}, quiet for {now - q.since:0} s; {go.Count} units worth {free:0} {(on ? "go" : "could go")} to {to.Id} at {goal}";
            if (!on) { if (!q.said) { S(b, "small_guard_could"); if (Few(smallGuardLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {text}"); calm[key] = (q.zone, q.since, true); } return false; }
            var rest = all.Where(u => b.Units.ContainsKey(u) && !go.Contains(u) && BotForces.Kinds.Contains(b.Units[u])).GroupBy(u => b.Units[u]).ToDictionary(k => k.Key, k => k.Count()); if (rest.Values.Sum() < b.Army.Min) return false;   // a group needs so many (1 with general_first)
            if (g.Off("small_guard", $"left {stay.Count} squad(s) on {name} and sent {free:0} points to {to.Id}")) return false;
            foreach (int u in go) { b.Army.Put(u, b.Units[u], to.Part); b.Garrison.Remove(u); b.Watch.Remove(u); } b.Army.Want[g.Part] = rest; b.Army.Small.Add(g.Part); b.Army.Trimmed.Add(g.Part); calm.Remove(key); S(b, "small_guard"); g.Report = $"{g.Id} keeps {stay.Count} squad(s), {stay.Sum(V):0} points, on {name}: nobody known near it for {AiGuard.CalmFor:0} s; {free:0} points joined {to.Id} at {goal}"; if (Few(smallGuardLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {text}"); return true;
        }
        catch (Exception e) { smallGuardOff = true; Log("no small guards in this match: " + (e.InnerException ?? e).Message); return false; }
    }
}
