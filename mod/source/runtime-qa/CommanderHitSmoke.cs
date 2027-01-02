// FA Commander, the LLM's team only: smoke on a tank or IFV that an anti-tank missile has just hit, at once (AiHitSmoke.cs has the why; Virgil V927). smoke_hit 0 (today): nothing is ordered, every hit is written down all the same, so that matches with and without it can be compared.
//  - The hit: four times a second the missiles in the air whose seeker has a tank or IFV of his as its target (the same list as AirStun.cs). One that is gone while its target lost health has hit. MissilePerf.cs does not do here: on the host it follows only the missiles that are
//    calculated there, not those of the other players (37 matches: 0 of 2,277 of their shots)
//  - It lives: smoke on it. It died and another vehicle of ours stands within 150 m: smoke there, for those who come after. No enemy has to be known, and the place the missile came from is not used
//  - Not with a known enemy squad within 300 m: the cloud would help the squad with close weapons. Not where a cloud stands. smoke_most counts it with the other smoke of the bot; it goes before them, and like a vehicle that goes back it may take the last smoke_keep shells
// Log: one line for a hit, 90 s later or when the vehicle is dead. Counters: smoke_hit, smoke_hit_laid (with the number at 0 smoke_hit_could), smoke_hit_s (seconds from the hit to the standing cloud, sum), smoke_hit_no_<why>; after 90 s smoke_hit_lives / _lost with _cloud or _bare. No hook
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;
using Il2CppDefaultEcs;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class Inbound { public Entity M, Target; public int Uid; public Bot B; public float Hp, Gone = -1f; public Vector3 At; public string Ammo; }
    sealed class HitCase { public Bot B; public int Uid; public float At, Hp, Cost, Stands = -1f; public Vector3 Place; public string Ammo, Name, Why = "wait"; public bool Lives, Could; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct SeekerTarget { public byte Has, P1, P2, P3; public int Lo, Hi; }
    static readonly List<Inbound> inbound = new(); static readonly HashSet<long> inboundSeen = new(); static readonly List<HitCase> hitCases = new(); static readonly Dictionary<int, (float at, string by)> lossBy = new(); static readonly List<(float at, int bot, Vector3 place)> hitCould = new();
    static EntitySet missileSet; static IntPtr missileWorld; static float inboundAt = -1f, hitBattle = -1f; static bool hitSmokeOff; static int hitLogs;
    static float HealthOf(Entity e) { try { return e.IsAlive && e.Has<HealthComponent>() ? NativeEcs.Field<HealthComponent, float>(e, "_health") : 0f; } catch { return 0f; } }

    // what killed a unit of a bot, for the line of its hit (LossLine, CommanderSpotted.cs)
    static void LostTo(int uid, string by) { if (uid > 0) lossBy[uid] = (Time.unscaledTime, by); }

    static void Inbounds(float now)
    {
        if (hitSmokeOff || now - inboundAt < 0.25f && now >= inboundAt) return; inboundAt = now;
        try
        {
            if (hitBattle != bots[0].BattleAt) { hitBattle = bots[0].BattleAt; inbound.Clear(); inboundSeen.Clear(); LaunchReset(); hitCases.Clear(); lossBy.Clear(); hitCould.Clear(); }
            var team = bots.Where(b => AiRules.HitSmoke.On(b.Group.Plus)).ToList(); if (team.Count == 0) return;
            var world = ShootingSystem._gameContext; if (world == null || world._isDisposed) return;
            if (missileWorld != world.Pointer) { try { missileSet?.Dispose(); } catch { } missileSet = world.GetEntities().With<SeekerComponent>().With<WarheadComponent>().AsSet(); missileWorld = world.Pointer; }
            foreach (var m in inbound.ToList())
            {
                float hp = HealthOf(m.Target); if (m.M.IsAlive && hp > 0f) { m.Hp = hp; var p = PosOf(m.Uid); if (p != Vector3.zero) m.At = p; continue; }
                if (m.M.IsAlive) { inbound.Remove(m); continue; }   // something else killed the target
                if (m.Gone < 0f) m.Gone = now; if (AiHitSmoke.Struck(m.Hp, hp)) { inbound.Remove(m); MissileHit(m, hp, now); } else if (now - m.Gone > 1f) inbound.Remove(m);   // the health of a hit by another player's unit comes over the net, a moment after the missile is gone
            }
            var list = missileSet._entities; int n = Math.Min(missileSet.Count, list?.Length ?? 0); if (n == 0) { inboundSeen.Clear(); launchSeen.Clear(); } LaunchPass(team, now);
            for (int i = 0; i < n && inbound.Count < 256; i++)
            {
                var m = list[i]; if (!m.IsAlive || inboundSeen.Contains(KeyOf(m))) continue; var t = NativeEcs.Field<SeekerComponent, SeekerTarget>(m, "Target"); if (t.Has == 0) continue;   // no target yet: looked at again
                ulong raw = (uint)t.Lo | ((ulong)(uint)t.Hi << 32); var target = Unsafe.As<ulong, Entity>(ref raw); if (!target.IsAlive || !uidByEnt.TryGetValue(Unsafe.As<Entity, long>(ref target), out int uid)) continue;
                Launched(m, uid, team, now); var b = team.FirstOrDefault(b => b.Units.TryGetValue(uid, out var r) && r is Role.Armor or Role.Ifv); if (b == null) continue; inboundSeen.Add(KeyOf(m));
                var a = NativeEcs.Read<WarheadComponent>(m).AmmunitionInfo; if (a == null || !AiHitSmoke.AntiTank(a.ArmorTargeted.ToString().StartsWith("H", StringComparison.OrdinalIgnoreCase), a.PenetrationAtMinRange, a.GroundRange > 0f)) continue;
                float hp = HealthOf(target); if (hp > 0f) inbound.Add(new Inbound { M = m, Target = target, Uid = uid, B = b, Hp = hp, At = PosOf(uid), Ammo = (a.HUDName ?? a.Name ?? "?").Trim() });
            }
        }
        catch (Exception e) { hitSmokeOff = true; Log("no smoke on hit vehicles in this match: " + (e.InnerException ?? e).Message); }
    }
    static void MissileHit(Inbound m, float hp, float now)
    {
        S(m.B, "smoke_hit"); if (m.At == Vector3.zero || hitCases.Any(c => c.Uid == m.Uid)) return;   // hit again within the 90 s: counted, the first hit has the line
        hitCases.Add(new HitCase { B = m.B, Uid = m.Uid, At = now, Hp = hp, Cost = m.B.Value.GetValueOrDefault(m.Uid), Place = m.At, Ammo = m.Ammo, Name = $"{m.B.Units.GetValueOrDefault(m.Uid)} {m.Uid}", Lives = hp > 0f });
    }
    static void HitSmoke(EcsEventBus bus, Bot b, float now)
    {
        if (hitSmokeOff || !AiRules.HitSmoke.On(b.Group.Plus)) return; bool on = Tune.SmokeHit.For(b.Uid) >= 0.5f; hitCould.RemoveAll(c => now - c.at >= 75f);   // 15 s until it stands, 60 s
       
        foreach (var c in hitCases.Where(c => c.B == b && c.Why == "wait").OrderByDescending(c => c.Cost).ToList())
        {
            c.Lives &= b.Units.ContainsKey(c.Uid); var p = c.Lives ? PosOf(c.Uid) : Vector3.zero; if (p != Vector3.zero) c.Place = p; var tube = GunFor(bus, b, c.Place, now, true);
            int near = bots.Where(o => o.TeamUid == b.TeamUid).Sum(o => o.Units.Count(k => k.Key != c.Uid && k.Value is (Role.Armor or Role.Ifv or Role.Transport) && PosOf(k.Key) is var q && q != Vector3.zero && Flat(q, c.Place) < AiHitSmoke.Follow));
            float squad = Known2(b).Where(e => now - e.T < 45f && e.Type == 2).Select(e => Flat(e.At, c.Place)).DefaultIfEmpty(9999f).Min(); bool most = SmokeMany(b, now) || !on && hitCould.Count(x => x.bot == b.Uid && now - x.at < 60f) >= Tune.SmokeMost.For(b.Uid);
            string why = AiHitSmoke.Decide(new AiHitSmoke.Case { Lives = c.Lives, Near = near, Squad = squad, Cloud = UnderCloud(b.Side, c.Place, now) || !on && hitCould.Any(x => Flat(x.place, c.Place) < AiAdvance.CloudRadius), Ready = tube.ready, Why = tube.why ?? "", Most = most }, now - c.At); if (why == "wait") continue;
            c.Why = why; if (why != "") { S(b, "smoke_hit_no_" + why); continue; } c.Stands = now + tube.land - c.At;
            if (!on) { c.Could = true; S(b, "smoke_hit_could"); hitCould.Add((now, b.Uid, c.Place)); continue; }
            if (!Cloud(bus, b, tube, c.Place, now, "hit", c.Cost, $"{c.Name} was hit by {c.Ammo}{(c.Lives ? "" : " and is gone")}: smoke on {(c.Lives ? "it" : $"the place, {near} of ours within {2f * AiHitSmoke.Follow:0} m")}, {now - c.At:0} s after the hit")) { c.Why = "not ordered"; c.Stands = -1f; S(b, "smoke_hit_no_order"); continue; }
            S(b, "smoke_hit_laid"); S(b, "smoke_hit_s", (int)c.Stands);
        }
        foreach (var c in hitCases.Where(c => c.B == b && c.Why != "wait" && (now - c.At >= AiHitSmoke.After || !b.Units.ContainsKey(c.Uid) && now - c.At >= 3f)).ToList())
        {
            hitCases.Remove(c); bool lives = b.Units.ContainsKey(c.Uid), cloud = c.Why == "" && !c.Could; var by = lossBy.TryGetValue(c.Uid, out var l) ? l : (at: -1f, by: "nothing named"); S(b, (lives ? "smoke_hit_lives" : "smoke_hit_lost") + (cloud ? "_cloud" : "_bare"));
            if (Few(hitLogs++, 300)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: HIT {c.Name} ({c.Cost:0}) by {c.Ammo} at t={c.At - b.BattleAt:0}, {(c.Hp > 0f ? $"{c.Hp:0.#} health left" : "dead at once")}; {(cloud ? $"cloud stands {c.Stands:0} s after the hit" : c.Could ? $"a cloud could stand {c.Stands:0} s after the hit (smoke_hit 0)" : "no cloud, " + c.Why)}; {(lives ? "alive after 90 s" : $"lost{(l.at > 0f ? $" {Math.Max(0f, l.at - c.At):0} s after the hit" : "")} to {by.by}")}");
        }
    }
}
