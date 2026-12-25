// The memory of spotted enemies for the LLM general (AiPicture.cs has the rules and the words; Osama 25 Dec 2026: "He should have a more accurate picture of what he's seen from the Enemy"). Filled from Picture(), the game's own spotting
// (FogOfWarComponent.VisibleTo), every 2 s. The battle groups go on with their own list of the last 75 s (Known); only the general reads this one.
// The flag file of an offline test with "old picture" gives him the old one; the memory is kept all the same, so that both kinds of match log the same three numbers.
// Log, at every question: "FA_GENERAL picture ... shown / ever / alive": what he was told, what was spotted once and is not known to be destroyed, what is really there. The last number is for the log only and goes nowhere else.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class Spot { public Vector3 At, Vel; public float T, Empty = -1f; public int From = -1; public bool Placed = true; public int Cost, Type; public string Class = ""; }
    static readonly Dictionary<long, Spot> spots = new(); static readonly HashSet<long> everSpotted = new(), deadUnits = new(); static readonly Dictionary<long, string> classOf = new(); static readonly List<Vector3> ourEyes = new();
    static readonly Dictionary<string, int> weDestroyed = new(); static readonly List<(string kind, float t)> unseenKillers = new(); static readonly Dictionary<string, (int n, float points)> aliveNow = new(), everNow = new();
    static bool newPicture, spotsBroken; static float comeback, comebackAt; static int spotErrors, classLogs;
    static readonly Dictionary<int, float> zoneRadius = new();
    static void SpotsReset() { spots.Clear(); everSpotted.Clear(); deadUnits.Clear(); classOf.Clear(); weDestroyed.Clear(); unseenKillers.Clear(); aliveNow.Clear(); everNow.Clear(); ourEyes.Clear(); zoneRadius.Clear(); comeback = comebackAt = 0f; spotErrors = classLogs = 0; spotsBroken = false; }
    static bool Spotting => llm != null && !spotsBroken;
    static void SpotError(string where, Exception e) { if (spotErrors++ < 3) Err(where, e); if (spotErrors >= 3 && !spotsBroken) { spotsBroken = true; newPicture = false; Log("the general's memory of spotted enemies is off after three errors; he gets the old picture"); } }

    static string ClassOf(Il2CppDefaultEcs.Entity e, long k)
    {
        if (classOf.TryGetValue(k, out var c)) return c; int id = NativeEcs.Read<UnitComponent>(e)?.UnitData?.Id ?? 0; var u = id > 0 ? gameDb?.Get(id) : null; if (u == null) return "unknown";
        c = classOf[k] = AiClass.Of(u); if (classLogs++ < 60) MelonLoader.MelonLogger.Msg($"FA_GENERAL class {id} {u.Name.Trim()} = {c} (price {AiDeck.Price(u)}, front {AiFacts.Front(id)})"); return c;
    }
    // Picture(), for each living unit that has a price: first Alive for everybody, then Spotted when the general's side sees it
    static void SpotsBegin() { if (!Spotting) return; aliveNow.Clear(); everNow.Clear(); ourEyes.Clear(); }
    static void SpotsAlive(Il2CppDefaultEcs.Entity e, long k, (string side, int cost, int role, int type) u)
    {
        if (!Spotting || deadUnits.Contains(k)) return;
        try
        {
            if (u.side == llmSide) { if (u.type != 16) ourEyes.Add(NativeEcs.Property<TransformComponent, Vector3>(e, "Position")); return; }
            string c = ClassOf(e, k); var a = aliveNow.GetValueOrDefault(c); aliveNow[c] = (a.n + 1, a.points + u.cost); if (everSpotted.Contains(k)) { a = everNow.GetValueOrDefault(c); everNow[c] = (a.n + 1, a.points + u.cost); }
        }
        catch (Exception x) { SpotError("spots alive", x); }
    }
    static void Spotted(Il2CppDefaultEcs.Entity e, long k, (string side, int cost, int role, int type) u, float now)
    {
        if (!Spotting || u.side == llmSide || deadUnits.Contains(k)) return;
        try
        {
            var p = NativeEcs.Property<TransformComponent, Vector3>(e, "Position"); if (!spots.TryGetValue(k, out var s)) spots[k] = s = new Spot { Class = ClassOf(e, k), Type = u.type }; everSpotted.Add(k);
            s.Vel = s.T > 0f && now - s.T is > 0.5f and < 7f ? (p - s.At) / (now - s.T) * 0.6f + s.Vel * 0.4f : Vector3.zero; s.At = p; s.T = now; s.Cost = u.cost; s.Placed = true; s.Empty = -1f;
        }
        catch (Exception x) { SpotError("spots", x); }
    }
    static bool Stays(Spot s) => s.Type == 2 || s.Class is "long-range SAM" or "short-range SAM" or "AA gun" or "tube artillery" or "rocket artillery" or "recon vehicle";
    static void SpotsEnd(float now, HashSet<long> alive)
    {
        if (!Spotting) return;
        foreach (var (k, s) in spots.ToList())
        {
            float age = now - s.T; bool stays = Stays(s); if (age > (stays ? 600f : 300f)) { spots.Remove(k); continue; }
            // gone while we looked at it: destroyed. A unit that vanishes unseen (sold, or dead behind his lines) stays until it is too old: we cannot know
            if (!FaTally.Active && age < Fresh0 && !alive.Contains(k)) { spots.Remove(k); deadUnits.Add(k); weDestroyed[s.Class] = weDestroyed.GetValueOrDefault(s.Class) + 1; continue; }
            if (age > (s.Type >= 8 ? 30f : stays ? 300f : 120f)) s.Placed = false; if (!s.Placed || age < 8f) continue;
            // one of ours stands at that place for 6 s and does not see it: it has gone
            if (!ourEyes.Any(p => Flat(p, s.At) < 120f)) s.Empty = -1f; else if (s.Empty < 0f) s.Empty = now; else if (now - s.Empty > 6f) s.Placed = false;
        }
        unseenKillers.RemoveAll(q => now - q.t > 180f);
    }
    const float Fresh0 = 15f;
    // FaTally.DeathSeen: the game's record of a dead unit, once for each. ours: the killer is one of the general's side
    internal static void UnitDied(Il2CppDefaultEcs.Entity e, string side, string killerSide, int killerId, long killerKey)
    {
        if (!Spotting) return;
        try
        {
            long k = System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e); float now = Time.unscaledTime; deadUnits.Add(k);
            if (side != "" && side != llmSide)
            {
                bool seenNow = spots.TryGetValue(k, out var s) && now - s.T < Fresh0; if (killerSide == llmSide && everSpotted.Contains(k)) { string c = ClassOf(e, k); weDestroyed[c] = weDestroyed.GetValueOrDefault(c) + 1; }
                if (killerSide == llmSide || seenNow) spots.Remove(k);
            }
            else if (side == llmSide && killerSide != "" && killerSide != llmSide && killerId > 0 && !(spots.TryGetValue(killerKey, out var by) && now - by.T < Fresh0) && gameDb?.Get(killerId) is { } u) unseenKillers.Add((AiClass.Of(u), now));
        }
        catch (Exception x) { SpotError("spots dead", x); }
    }
    // Offline tests only, a log line and nothing else: how a plane died (Virgil, 25 Dec 2026). In 13 matches nine fighters the general's side had bought for the opening died 89 to 168 s into the battle over our own half with fuel left, without a
    // killer and without a hit in shots.jsonl; every plane of ours that was lost later has a hit
    internal static void PlaneDied(Il2CppDefaultEcs.Entity e, string name, string side, float lastDamage, bool noFuel, string killerUnit, string killerPlayer)
    {
        if (!offlineTest) return;
        try
        {
            int uid = uidByEnt.GetValueOrDefault(System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e)); var p = NativeEcs.Property<TransformComponent, Vector3>(e, "Position");
            MelonLoader.MelonLogger.Msg(FormattableString.Invariant($"FA_PLANE_DEATH {name} uid {uid} of {side}: last damage {lastDamage:0.0} by {killerUnit} ({killerPlayer}), at ({p.x:0},{p.z:0}) height {p.y:0}, fuel {(lastFuel.TryGetValue(uid, out float f) ? $"{100f * f:0} %" : "not read")}{(noFuel ? ", ran out" : "")}, last order {notes.GetValueOrDefault(uid) ?? "none"}"));
        }
        catch (Exception x) { SpotError("plane death", x); }
    }
    static float RadiusOf(ObjectiveZoneScript z)
    {
        int id = z.Data.UID; if (zoneRadius.TryGetValue(id, out float r)) return r; string how = "";
        try { var b = z.BBox; r = ((b.Max.X - b.Min.X) + (b.Max.Z - b.Min.Z)) / 4f; how = "its box"; } catch (Exception x) { how = x.GetBaseException().Message; }
        if (!(r is >= 40f and <= 800f)) { how = $"not readable ({r:0}, {how}), taken as"; r = 250f; }
        if (zoneRadius.Count < 30) MelonLoader.MelonLogger.Msg($"FA_GENERAL zone {z.Data.HUDText}: radius {r:0} ({how})"); return zoneRadius[id] = r;
    }
    static EnemyPicture PictureFor(List<OpsZone> oz, float now, float age)
    {
        foreach (var s in spots.Values)
        {
            if (s.Type >= 8 || now - s.T >= Fresh0) continue; float D(OpsZone z) => Mathf.Sqrt((z.X - s.At.x) * (z.X - s.At.x) + (z.Z - s.At.z) * (z.Z - s.At.z));
            var z = oz.OrderBy(D).FirstOrDefault(); if (z != null && D(z) < Math.Max(450f, z.Radius)) s.From = z.Id;
        }
        foreach (var (side, k) in FreedomArrow.Conquest.Prototype.KdState) if (side.ToString() != llmSide && age > 0f && comebackAt > 0f && now > comebackAt) comeback += k.bonus * (now - comebackAt) / 60f; comebackAt = now;
        int players = FaTally.Players.Count(p => p.Side.ToString() != llmSide && (p.Played || !p.Bot));
        return new EnemyPicture
        {
            Units = spots.Values.Select(s => new EnemyUnit { Class = s.Class, X = s.At.x, Z = s.At.z, Vx = s.Vel.x, Vz = s.Vel.z, Value = s.Cost, Age = now - s.T, From = s.From, Placed = s.Placed, Air = s.Type >= 8 }).ToList(), Destroyed = new(weDestroyed),
            Killers = unseenKillers.Select(q => q.kind).ToList(), Players = players > 0 ? players : bots.Count(b => b.Side != llmSide), Comeback = comeback
        };
    }
    // told: what the general got with this question, by class
    static void PictureLog(float age, IEnumerable<(string kind, float points)> told, float estimate)
    {
        var t = told.GroupBy(x => x.kind).ToDictionary(g => g.Key, g => (n: g.Count(), points: g.Sum(x => x.points)));
        MelonLoader.MelonLogger.Msg(FormattableString.Invariant($"FA_GENERAL picture t={age:0} new={(newPicture ? 1 : 0)} shown={t.Values.Sum(x => x.points):0} ever={everNow.Values.Sum(x => x.points):0} alive={aliveNow.Values.Sum(x => x.points):0} estimate={estimate:0} | ")
            + string.Join("; ", aliveNow.Keys.Union(everNow.Keys).Union(t.Keys).OrderBy(k => k).Select(k => FormattableString.Invariant($"{k} {t.GetValueOrDefault(k).n}:{t.GetValueOrDefault(k).points:0}/{everNow.GetValueOrDefault(k).n}:{everNow.GetValueOrDefault(k).points:0}/{aliveNow.GetValueOrDefault(k).n}:{aliveNow.GetValueOrDefault(k).points:0}"))));
    }
}
