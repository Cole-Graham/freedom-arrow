// FA Commander: recon squads that go with their group (Osama 29 Dec 2026, on the general: recon infantry "a bit more", and near the front; Virgil V433, V458; the general's team only).
// Measured in fight 10362721: a recon squad goes to a high house near the enemy and stays there; when the group moves on, the attack has none.
// recon_with_group 1 or 2: so many recon squads of each group stay up to 150 behind its first line, in a house or in the trees, hold their fire until the enemy is on them, and move when the first line moves. A squad that is shot at
// falls back to the group, never forward. The others keep the watch posts (CommanderWatch.cs); one whose post is over 1,100 from the zone the group goes for takes a free place with the group. 0 (default): as before.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    internal sealed class ReconJob { public Vector3 At, Line; public bool Set, House, Quiet, Back; public float Since, SentAt = -999f; public int Part; }
    static int reconLogs;
    const float ReconBehind = 90f, ReconDeep = 150f, ReconStep = 100f;   // its place behind the first line; the furthest; the first line has moved when it stands so far from where it stood
    static void HoldFire(EcsEventBus bus, Bot b, int u, ReconJob j, bool on)
    {
        if (j.Quiet == on) return; j.Quiet = on; try { bus.Commands.HoldFireCommand.Invoke(Ints(new List<int> { u }), on); S(b, on ? "recon_holds_fire" : "recon_fires"); } catch (Exception x) { Err("recon hold fire", x); }
    }
    static void LeaveGroupPlace(EcsEventBus bus, Bot b, int u, string why)
    {
        if (!b.Recon.Remove(u, out var j)) return; if (b.Units.ContainsKey(u)) HoldFire(bus, b, u, j, false); if (Few(reconLogs++, 200)) Log($"bot {b.Uid} t={Time.unscaledTime - b.BattleAt:0}: recon squad {u} no longer with its group ({why})");
    }
    // free = what the group may order (they leave the list, as squads on watch do); goal = the zone it goes for
    static void ReconWith(EcsEventBus bus, Bot b, List<OpsUnit> free, Dictionary<int, Vector3> at, Vector3 goal, float now)
    {
        var g = b.Group; int want = AiRules.ReconWithGroup.On(g.Plus) ? (int)Tune.ReconWithGroup.For(b.Uid) : 0; if (want <= 0 && b.Recon.Count == 0) return;
        foreach (var (u, j) in b.Recon.Select(k => (k.Key, k.Value)).ToList())
            if (!b.Units.ContainsKey(u)) LeaveGroupPlace(bus, b, u, "lost"); else if (b.Retreating.ContainsKey(u)) LeaveGroupPlace(bus, b, u, "repair"); else if (want <= 0 || b.Army.Of(u) != j.Part) LeaveGroupPlace(bus, b, u, want <= 0 ? "switched off" : "another group");
        if (want <= 0) return;
        // the first line: the three fighters nearest to the zone the group goes for
        var line = free.Where(o => at.ContainsKey(o.Id) && b.Units.GetValueOrDefault(o.Id) is Role.Armor or Role.Ifv or Role.Inf or Role.AT).Select(o => at[o.Id]).OrderBy(p => Flat(p, goal)).Take(3).ToList();
        if (line.Count == 0) { foreach (var k in b.Recon.Where(k => k.Value.Part == g.Part).Select(k => k.Key).ToList()) LeaveGroupPlace(bus, b, k, "no fighters in the group"); return; }
        var front = line.Aggregate(Vector3.zero, (s, p) => s + p) / line.Count; var back = front - goal; back.y = 0f; if (back.magnitude < 60f) { back = b.Spawn - goal; back.y = 0f; } back = back.normalized; var side = new Vector3(-back.z, 0f, back.x);
        int have = b.Recon.Count(k => k.Value.Part == g.Part);
        // a post on watch the group has left behind
        if (have < want) foreach (var u in b.Watch.Where(w => w.Value.Recon && b.Army.Of(w.Key) == g.Part && b.Units.ContainsKey(w.Key) && !Aboard(w.Key) && Flat(w.Value.At, goal) > 1100f && now - w.Value.Since > 45f).OrderBy(w => Flat(w.Value.At, goal)).Select(w => w.Key).Take(want - have).ToList())
        {
            var p = PosOf(u); if (p == Vector3.zero) continue; b.Watch.Remove(u); b.NoWatch[u] = now + 60f; at[u] = p; b.Recon[u] = new ReconJob { Since = now, Part = g.Part }; have++; S(b, "recon_leaves_post");
        }
        foreach (var o in free.Where(o => have < want && b.Units.GetValueOrDefault(o.Id) == Role.Recon && b.Infantry.Contains(o.Id) && !b.Recon.ContainsKey(o.Id) && !b.Watch.ContainsKey(o.Id) && !OnGuard(b, o.Id) && at.ContainsKey(o.Id)).OrderBy(o => Flat(at[o.Id], front)).Take(Math.Max(0, want - have)).ToList())
        {
            b.Recon[o.Id] = new ReconJob { Since = now, Part = g.Part }; have++; b.Garrison.Remove(o.Id); S(b, "recon_joins_group");
        }
        int n = 0;
        foreach (var (u, j) in b.Recon.Where(k => k.Value.Part == g.Part).OrderBy(k => k.Key).Select(k => (k.Key, k.Value)).ToList())
        {
            int slot = n++; if (Aboard(u)) { Note(b, u, "ReconRides"); S(b, "recon_with_group"); continue; }
            var p = at.TryGetValue(u, out var q) ? q : PosOf(u); if (p == Vector3.zero) continue; S(b, "recon_with_group");
            if (Flat(p, front) > 600f) { HoldFire(bus, b, u, j, false); j.Set = false; Note(b, u, "ReconFollows"); continue; }   // too far to walk: it moves as every squad of the group does, by ride where there is one
            free.RemoveAll(o => o.Id == u); g.Wave.Remove(u); Note(b, u, "ReconWith");
            minds.TryGetValue(u, out var mind); bool shot = mind != null && now - mind.LastShot < 12f, close = mind != null && now - mind.ContactAt < 12f && Known2(b).Any(e => now - e.T < 20f && Flat(e.At, p) < 0.6f * Reach(u));
            HoldFire(bus, b, u, j, !shot && !close);
            float deep = shot ? ReconDeep + 60f : ReconBehind; if (shot && !j.Back) { j.Back = true; S(b, "recon_falls_back"); } else if (!shot && j.Back && now - j.SentAt > 30f) { j.Back = false; j.Set = false; }
            if (j.Set && now - j.SentAt < (shot ? 20f : 12f) || j.Set && !shot && Flat(j.Line, front) < ReconStep) continue;
            var to = front + back * deep + side * (slot == 0 ? 50f : -50f); if (shot && Flat(to, goal) < Flat(p, goal)) { j.SentAt = now; j.Set = true; continue; }   // it already stands further back: the squad's own rules take it into cover there
            var taken = new HashSet<long>(b.Recon.Where(k => k.Key != u && k.Value.Set).Select(k => Cell(k.Value.At))); bool found = FindCover(to, 80f, taken, out var spot, out string kind);
            if (found && Flat(spot, goal) < Flat(front, goal) + 10f) found = false; if (!found) { spot = to; kind = "open ground"; }   // never level with the first line or before it
            bool house = kind.Contains("building"); if (!SetIntent(b, u, spot, SquadPurpose.Advance, house, "ReconWith")) { S(b, "recon_goal_refused"); continue; }
            b.Cover[u] = (-1700 - g.Zone, spot); b.Garrison.Remove(u); j.At = spot; j.Line = front; j.House = house; j.SentAt = now; j.Set = true; S(b, kind == "open ground" ? "recon_place_open" : "recon_place_cover");
            if (Few(reconLogs++, 200)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: recon squad {u} with group {g.Id}, {(shot ? "shot at, falls back" : "place")} {Flat(spot, front):0} behind its first line, {kind}, {Flat(p, spot):0} to go");
        }
        S(b, "recon_at_post", b.Watch.Count(w => w.Value.Recon && b.Army.Of(w.Key) == g.Part));
    }
}
