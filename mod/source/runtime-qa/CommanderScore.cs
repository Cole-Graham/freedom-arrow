// What the general reads of the match itself: the score (score_told) and who takes an empty zone at home (cap_home)
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace FreedomArrow;

internal static partial class Commander
{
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
