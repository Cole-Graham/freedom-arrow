// The look at the whole enemy for god_view (AiTruth.cs), and the score for score_told. Only the general's state reads them: the truth is a private field that nothing else in the Commander uses. Off at 0, then nothing is read
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Transports.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Entity = Il2CppDefaultEcs.Entity;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly EnemyTruth truth = new(); static float truthAt = -99f; static bool truthOff, truthSaid;
    static bool GodView => llm != null && !truthOff && Tune.GodView >= 0.5f;
    static object Truth(List<OpsZone> oz, Func<int, string> name, List<GeneralBot> team, float now)
    {
        if (!GodView) { if (truthAt > 0f) { truth.Clear(); truthAt = -99f; } return null; }
        try
        {
            if (now - truthAt >= 3f)
            {
                truthAt = now; var list = unitSet._entities; int n = Math.Min(unitSet.Count, list?.Length ?? 0); var at = new Dictionary<long, Vector3>(); long Key(Entity e) => System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref e);
                for (int i = 0; i < n; i++) { var e = list[i]; if (e.IsAlive && e.Has<TransformComponent>()) at[Key(e)] = NativeEcs.Property<TransformComponent, Vector3>(e, "Position"); }
                for (int i = 0; i < n; i++)
                {
                    var e = list[i]; if (!e.IsAlive) continue; long k = Key(e); var u = Info(e, k); if (u.cost <= 0 || u.type is not (2 or 4 or 8 or 16) || u.side == "" || u.side == llmSide || !at.TryGetValue(k, out var p)) continue;
                    if (e.Has<LoadedComponent>() && at.TryGetValue(NativeEcs.Field<LoadedComponent, long>(e, "ContainerEntity"), out var car)) p = car;   // a squad aboard is where its ride is
                    truth.See(k, p.x, p.z, u.cost, u.type == 16 ? "plane" : KindName(new Seen { Role = u.role, Type = u.type }), u.type is 8 or 16, now);
                }
                truth.Gone(now); if (!truthSaid) { truthSaid = true; Log("god_view on: the general is told the real enemy at each zone; units, guns and planes go by what was seen, as before"); }
            }
            return truth.Tell(oz, name, z => team.Sum(b => b.Units.Where(u => (u.X - z.X) * (u.X - z.X) + (u.Z - z.Z) * (u.Z - z.Z) < EnemyTruth.AtZone * EnemyTruth.AtZone).Sum(u => u.Value)), z => z.Owner == 1 || team.Any(b => b.Army.Groups().Any(g => g.Zone == z.Id)));
        }
        catch (Exception x) { truthOff = true; Err("god_view, off from here on", x); return null; }
    }
    // a fire order on a zone nobody of ours looked at in the last 30 s is refused while he sees the whole enemy (Virgil, NOTE197): shells on what no player of ours could know would be seen by everybody
    static bool Unwatched(Bot b, int zone, float now) => GodView && !(looked.TryGetValue((b.Side, zone), out float t) && now - t <= 30f);

    // our score, theirs, the round, the seconds to the next payout and what the zones pay: until 28 Dec 2026 he knew none of it (Virgil, NOTE196: "Osama plays to the payout; the general cannot")
    static object ScoreFor(List<OpsZone> oz)
    {
        if (Tune.ScoreTold < 0.5f || Conquest.Prototype.ScoreNow() is not { } s) return null; bool alpha = llmSide == "Alpha"; int Sum(int owner) => oz.Where(z => z.Owner == owner).Sum(z => z.Points);
        return new { ours = alpha ? s.alpha : s.bravo, theirs = alpha ? s.bravo : s.alpha, wins_at = s.limit > 0 ? (int?)s.limit : null, round = s.round, next_payout_in = s.next, payout_every = s.every, our_zone_points = Sum(1), their_zone_points = Sum(-1), only_the_lead_pays = s.lead ? (bool?)true : null, seconds_left = s.left };
    }
    static string TakerOf(List<Bot> team, OpsZone z)
    {
        if (Tune.CapHome < 0.5f || z.Owner != 0 || !z.Home) return null;
        foreach (var b in team) if (b.Cappers.TryGetValue(z.Id, out var c) && b.Units.TryGetValue(c.u, out var r)) { var p = PosOf(c.u); float d = p == Vector3.zero ? 0f : Flat(p, new Vector3(z.X, 0f, z.Z)); return $"{r} of bot {b.Uid}, {2f * d / 1000f:0.0} km away"; }
        return "";
    }
}
