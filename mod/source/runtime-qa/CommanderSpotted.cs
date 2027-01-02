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
    static EnemyMemory memory = new(); static readonly Dictionary<long, string> classOf = new(); static readonly List<(float x, float z)> ourEyes = new(); static readonly Dictionary<string, (int n, float points)> aliveNow = new(), everNow = new();
    static bool newPicture, spotsBroken; static float comeback, comebackAt; static int spotErrors, classLogs; static readonly HashSet<int> classLogged = new();
    static readonly Dictionary<int, float> zoneRadius = new();
    static void SpotsReset() { WorthReset(); lossLines = 0; lossBroken = false; lossBook.Clear(); lossBookOff = false; lossBookLogs = 0; memory = new(); classOf.Clear(); classLogged.Clear(); aliveNow.Clear(); everNow.Clear(); ourEyes.Clear(); zoneRadius.Clear(); comeback = comebackAt = 0f; spotErrors = classLogs = 0; spotsBroken = false; }
    static bool Spotting => llm != null && !spotsBroken;
    static void SpotError(string where, Exception e)
    {
        if (spotErrors++ < 3) Err(where, e); if (spotErrors < 3 || spotsBroken) return;
        if (newPicture) llm?.Tell("from now on known_enemy and enemy_units count only what was seen in the last 75 seconds; remembered, coming, enemy_army and planes_seen_5min are gone"); spotsBroken = true; newPicture = false; Log("the general's memory of spotted enemies is off after three errors; he gets the old picture");
    }

    static string ClassOf(Il2CppDefaultEcs.Entity e, long k)
    {
        if (classOf.TryGetValue(k, out var c)) return c; int id = NativeEcs.Read<UnitComponent>(e)?.UnitData?.Id ?? 0; var u = id > 0 ? gameDb?.Get(id) : null; if (u == null) return "unknown";
        c = classOf[k] = AiClass.Of(u); if (classLogged.Add(id) && classLogs++ < 80) MelonLoader.MelonLogger.Msg($"FA_GENERAL class {id} {u.Name.Trim()} = {c} (price {AiDeck.Price(u)}, front {AiFacts.Front(id)})"); return c;
    }
    // Picture(), for each living unit that has a price: first Alive for everybody, then Spotted when the general's side sees it
    static void SpotsBegin() { if (!Spotting) return; aliveNow.Clear(); everNow.Clear(); ourEyes.Clear(); }
    static void SpotsAlive(Il2CppDefaultEcs.Entity e, long k, (string side, int cost, int role, int type) u)
    {
        if (!Spotting || memory.Dead(k)) return;
        try
        {
            if (u.side == llmSide) { if (u.type != 16) { var p = NativeEcs.Property<TransformComponent, Vector3>(e, "Position"); ourEyes.Add((p.x, p.z)); } return; }
            string c = ClassOf(e, k); var a = aliveNow.GetValueOrDefault(c); aliveNow[c] = (a.n + 1, a.points + u.cost); if (memory.Ever(k)) { a = everNow.GetValueOrDefault(c); everNow[c] = (a.n + 1, a.points + u.cost); }
        }
        catch (Exception x) { SpotError("spots alive", x); }
    }
    static void Spotted(Il2CppDefaultEcs.Entity e, long k, (string side, int cost, int role, int type) u, float now)
    {
        if (!Spotting || u.side == llmSide) return; try { var p = NativeEcs.Property<TransformComponent, Vector3>(e, "Position"); memory.See(k, u.type, ClassOf(e, k), u.cost, p.x, p.z, now); } catch (Exception x) { SpotError("spots", x); }
    }
    static void SpotsEnd(float now, HashSet<long> alive) { if (!Spotting) return; try { memory.Pass(now, alive.Contains, FaTally.Active, ourEyes); } catch (Exception x) { SpotError("spots pass", x); } }
    // FaTally.DeathSeen: the game's record of a dead unit, once for each
    internal static void UnitDied(Il2CppDefaultEcs.Entity e, string side, string killerSide, int killerId, long killerKey)
    {
        if (!Spotting) return;
        try
        {
            float now = Time.unscaledTime; long k = System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e);
            if (side != "" && side != llmSide) { memory.Died(k, ClassOf(e, k), killerSide == llmSide, now); if (killerSide == llmSide) launches.Gone(k); }
            else if (side == llmSide && killerSide != "" && killerSide != llmSide && killerId > 0 && gameDb?.Get(killerId) is { } u) { memory.KilledUs(killerKey, AiClass.Of(u), now); launches.Killed(killerKey); }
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
    // AiPicture.cs, Hidden, for the general's side
    static List<Seen> HiddenAt(Bot b, Vector3 at, float within, float now)
    {
        float most = AiRules.SeenStays.On(b.Group.Plus) ? Tune.SeenStays.For(b.Uid) : 0f; if (most <= 0f || !Spotting || b.Side != llmSide) return new();
        return memory.Hidden(at.x, at.z, within, most, now).Select(h => new Seen { At = new Vector3(h.x, at.y, h.z), T = now - EnemyMemory.Forgets, Type = 2, Cost = h.cost }).ToList();
    }
    // One line for every ground unit and helicopter a bot lost: what killed it and from how far, whoever fired (Virgil V839). Until now the log had it only from hits it sees, and hits of the other players are not in the host's log: of 45 units bot 9 lost on
    // 31 Dec 2026, 14 had a killer. From the game's death record, so without a player's name; the distance is that of the two units at that moment (a shell in the air has flown from where its gun is now)
    // losses_told: every unit of the general's bots that an enemy killed, planes too, for the state (AiPicture.cs, LossBook)
    static readonly LossBook lossBook = new(); static bool lossBookOff; static int lossBookLogs;
    internal static void TellLoss(Il2CppDefaultEcs.Entity e, string name, string side, string killerSide, int killerId, string killerName, Il2CppDefaultEcs.Entity? killer, float cost)
    {
        if (!Spotting || lossBookOff || side != llmSide || killerSide == "" || killerSide == llmSide || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(killerName)) return;
        try
        {
            int uid = uidByEnt.GetValueOrDefault(System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e)); var b = bots.FirstOrDefault(o => o.Units.ContainsKey(uid)); if (b == null || !AiRules.LossesTold.On(b.Group.Plus) || Tune.LossesTold.For(b.Uid) < 0.5f) return;
            float now = Time.unscaledTime; int from = 0; bool seen = false; if (killer is { } k) { seen = memory.InSight(System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref k), now); if (k.IsAlive && k.Has<TransformComponent>()) from = (int)(2f * Flat(NativeEcs.Property<TransformComponent, Vector3>(k, "Position"), NativeEcs.Property<TransformComponent, Vector3>(e, "Position"))); }
            string group = b.Units.GetValueOrDefault(uid) is AiRole.Air or AiRole.Heli or AiRole.AA or AiRole.Arty or AiRole.Supply ? "" : b.Army.G[Math.Clamp(b.Army.Of(uid), 0, 3)].Id; lossBook.Add(now, group, name, killerName, gameDb?.Get(killerId) is { } u ? AiClass.Of(u) : "", from, seen, cost);
            if (lossBookLogs++ < 5) Log($"told to the general: {name.Trim()} of {(group == "" ? "no group" : group)} lost to {killerName.Trim()}, {(seen ? $"{from} m" : "nobody saw it")}");
        }
        catch (Exception x) { lossBookOff = true; Log("the general is not told what kills his units in this match: " + (x.InnerException ?? x).Message); }
    }
    static int lossLines; static bool lossBroken;
    internal static void LossLine(Il2CppDefaultEcs.Entity e, string name, float cost, string by, Il2CppDefaultEcs.Entity? killer, string whose, bool noFuel, int byId = 0)
    {
        try { if (byId != 0) lossById[uidByEnt.GetValueOrDefault(System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e))] = byId; LostTo(uidByEnt.GetValueOrDefault(System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e)), by?.Trim() ?? "nothing named"); } catch { }
        if (lossBroken || lossLines++ > 3000) return;
        try
        {
            int uid = uidByEnt.GetValueOrDefault(System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e)); var b = bots.FirstOrDefault(o => o.Units.ContainsKey(uid)); var p = NativeEcs.Property<TransformComponent, Vector3>(e, "Position"); string far = "distance not known", near = "";
            if (killer is { } k) try { if (k.IsAlive && k.Has<TransformComponent>()) far = $"{2f * Flat(NativeEcs.Property<TransformComponent, Vector3>(k, "Position"), p):0} m"; } catch { }
            if (zones != null) { var z = zones.Where(q => q != null && q.Data != null).OrderBy(q => Flat(q.transform.position, p)).FirstOrDefault(); if (z != null) near = $", {2f * Flat(z.transform.position, p):0} m from {z.Data.HUDText}"; }
            Log($"LOSS bot {b?.Uid ?? -1} t={(b == null ? 0f : Time.unscaledTime - b.BattleAt):0}: {name.Trim()} ({cost:0}) unit {uid}{(noFuel ? " ran out of fuel" : $" killed by {by?.Trim() ?? "nothing named"}{(whose == "" ? "" : $" of an {whose}".Replace("an own side", "its own side"))}, {far}")}{near}, last order {notes.GetValueOrDefault(uid) ?? "none"}");
        }
        catch (Exception x) { lossBroken = true; Log("losses are not written down in this match: " + (x.InnerException ?? x).Message); }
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
        foreach (var (side, k) in FreedomArrow.Conquest.Prototype.KdState) if (side.ToString() != llmSide && age > 0f && comebackAt > 0f && now > comebackAt) comeback += k.bonus * (now - comebackAt) / 60f; comebackAt = now;
        // the enemy side has the money of the larger side (TeamSize.cs), spectators have none
        int players = Math.Max(FreedomArrow.Conquest.Prototype.LargerSide(), FaTally.Players.Count(p => p.Side is Il2CppNetworkCommon.Enums.TeamSide.Alpha or Il2CppNetworkCommon.Enums.TeamSide.Bravo && p.Side.ToString() != llmSide && (p.Played || !p.Bot))); var pic = memory.Picture(oz, now, players > 0 ? players : bots.Count(b => b.Side != llmSide), comeback); pic.Losses = Tune.LossesTold.Value >= 0.5f ? lossBook.Told(now) : null; return pic;
    }
    // told: what the general got with this question, by class
    static void PictureLog(float age, IEnumerable<(string kind, float points)> told, float estimate)
    {
        var t = told.GroupBy(x => x.kind).ToDictionary(g => g.Key, g => (n: g.Count(), points: g.Sum(x => x.points)));
        MelonLoader.MelonLogger.Msg(FormattableString.Invariant($"FA_GENERAL picture t={age:0} new={(newPicture ? 1 : 0)} shown={t.Values.Sum(x => x.points):0} ever={everNow.Values.Sum(x => x.points):0} alive={aliveNow.Values.Sum(x => x.points):0} estimate={estimate:0} | ")
            + string.Join("; ", aliveNow.Keys.Union(everNow.Keys).Union(t.Keys).OrderBy(k => k).Select(k => FormattableString.Invariant($"{k} {t.GetValueOrDefault(k).n}:{t.GetValueOrDefault(k).points:0}/{everNow.GetValueOrDefault(k).n}:{everNow.GetValueOrDefault(k).points:0}/{aliveNow.GetValueOrDefault(k).n}:{aliveNow.GetValueOrDefault(k).points:0}"))));
    }
}
