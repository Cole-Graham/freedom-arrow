// FA Commander: how a team of bots splits up at the start (no game types: tools/ai-sim "marks" plays it over every map). The pings: BotMarks.cs.
// Lateralus 22 Dec 2026, the opening: "generally speaking the bots should spread out across the zones that sit an equal distance between both teams spawns"
// / "maybe we could randomize how bots spread themselves out, where sometimes they would double up to push high value zones like that, and other times they
// would spread themselves out evenly".
//  - spread: every bot a middle zone; a bot too many doubles up on the middle zone nearest our most valuable home zone, so it covers that one too.
//  - push:   two bots go for one valuable zone on the enemy's side, the others take the middle zones beside it. Only with three or more bots, one time in three.
// Same day, the deployment phase: "make bots mark the areas of the map they are going to attack ... account for the number of human players on their team, and
// leave some parts of the map for the human players ... get the bots to move to other parts of the map, if human players mark the same areas the bot already
// did ... Bots should not react to human pings after deployment phase though".
//  - the middle zones are lined up across the front, seen from the team's spawn. The bots get a share of them by head count, in one piece at one end, so
//    what is left for the players is one piece too.
// Lateralus 27 Dec 2026: "the bot moves its ping to another zone but sometimes that zone is already a zone that another bot is attacking. It should move to a free zone
// if there is one. If there is no free zone, the bot should double up on a zone with another bot and both those bots should try to push deeper to higher value
// zones around that area of the map."
//  - a bot whose zone a player marks looks at the whole line, not only at the bots' piece (that was the fault); the other bots keep their zones.
//  - no free zone: it joins the bot beside the best deeper zone (for the way from the spawn, as AiOps.Choose counts it), and both get that zone as their next one (Deeper; in battle AiOps.Choose).
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal static class AiMarks
{
    internal const float PingReach = 800f;   // a ping counts for the nearest zone within this distance

    internal static int ZoneOfPing(List<OpsZone> zones, float x, float z)
    {
        int best = -1; float d = PingReach;
        foreach (var o in zones) { float e = MathF.Sqrt((o.X - x) * (o.X - x) + (o.Z - z) * (o.Z - z)); if (e < d) { d = e; best = o.Id; } }
        return best;
    }
    // the zones the opening is about: the middle ones; on a map with fewer than two, the two nearest the middle
    internal static List<OpsZone> Contested(List<OpsZone> zones) { var m = zones.Where(z => z.Middle).ToList(); return m.Count >= 2 ? m : zones.OrderBy(z => MathF.Abs(z.Share - 0.5f)).ThenBy(z => z.Id).Take(2).ToList(); }
    // zones the bots may take: their share by head count (at least one, and at least one stays for the players)
    internal static int Share(int count, int bots, int humans) => humans <= 0 || count <= 1 ? count : Math.Clamp((int)MathF.Round(count * bots / (float)(bots + humans)), 1, count - 1);
    // the zone a push goes for: on the enemy's side, not the deepest, worth at least 1.5 times a usual middle zone; the best points for the way
    internal static int PushZone(List<OpsZone> zones, HashSet<int> taken)
    {
        var mid = Contested(zones).Select(z => z.Points).OrderBy(p => p).ToList(); float usual = mid.Count == 0 ? 2f : mid[mid.Count / 2];
        var z = zones.Where(z => z.Far && z.Share <= 0.67f && z.Points >= 1.5f * usual && !taken.Contains(z.Id)).OrderByDescending(z => 0.75f * MathF.Log2(z.Points + 1) - 12f * (z.Share - 0.5f)).ThenBy(z => z.Id).FirstOrDefault();
        return z?.Id ?? -1;
    }

    // taken: zones a player marked. before: what each bot has so far (it keeps it when it can). flip: which end of the line first. push: this battle's coin.
    internal static Dictionary<int, int> Assign(List<int> bots, int humans, List<OpsZone> zones, HashSet<int> taken, Dictionary<int, int> before, float sx, float sz, float ex, float ez, bool flip, bool push)
    {
        var result = new Dictionary<int, int>(); if (zones.Count == 0 || bots.Count == 0) return result;
        float ax = ex - sx, az = ez - sz, l = MathF.Sqrt(ax * ax + az * az); if (l < 1f) { ax = 0f; az = 1f; } else { ax /= l; az /= l; }
        float Across(OpsZone z) => (z.X - sx) * -az + (z.Z - sz) * ax;
        var line = Contested(zones).OrderBy(Across).ThenBy(z => z.Id).ToList(); int n = line.Count, k = Share(n, bots.Count, humans);
        int target = push && bots.Count >= 3 ? PushZone(zones, taken) : -1; var goal = zones.FirstOrDefault(z => z.Id == target);
        // the bots' piece of the line: fewest zones marked by players, then most of what the bots have already, then beside the push, then an end of the line
        int at = 0; float top = float.MinValue;
        for (int i = 0; i + k <= n; i++)
        {
            var piece = line.Skip(i).Take(k).ToList(); bool end = i == 0 || i + k == n;
            float s = -10f * piece.Count(z => taken.Contains(z.Id)) + 1f * before.Values.Distinct().Count(v => piece.Any(z => z.Id == v)) + (end ? 0.6f : 0f) + ((flip ? i + k == n : i == 0) ? 0.2f : 0f);
            if (goal != null) s -= 0.3f * piece.Average(z => MathF.Abs(Across(z) - Across(goal))) / 1000f;
            if (s > top) { top = s; at = i; }
        }
        // front: what no player marked, or everything when they marked all of it. mine: the bots' piece of that. spare: a bot without a zone may take the rest too, once the players have shown where they go
        var front = line.Where(z => !taken.Contains(z.Id)).ToList(); if (front.Count == 0) front = line;
        var mine = line.Skip(at).Take(k).Where(front.Contains).ToList(); bool shown = Shown(zones, taken); var spare = shown ? front.Except(mine).ToList() : new List<OpsZone>();
        var open = bots.ToList();
        if (goal != null)
        {   // two bots push: those that already do, else those that gave up the least
            foreach (var b in open.OrderByDescending(b => before.TryGetValue(b, out int had) && had == target).ThenBy(b => before.TryGetValue(b, out int had) && front.Any(z => z.Id == had)).ThenBy(b => b).Take(2).ToList()) { result[b] = target; open.Remove(b); }
            mine = mine.OrderBy(z => MathF.Abs(Across(z) - Across(goal))).ToList(); spare = spare.OrderBy(z => MathF.Abs(Across(z) - Across(goal))).ToList();
        }
        int On(int z) => result.Values.Count(v => v == z); int want = Math.Min(k, open.Count);
        List<OpsZone> Free() { var f = mine.Where(z => On(z.Id) == 0).ToList(); return f.Count > 0 ? f : spare.Where(z => On(z.Id) == 0).ToList(); }
        // as a group chooses in battle: near and valuable first; beside a push the nearest to it
        int Pick(int b, List<OpsZone> free) { if (goal != null) return free[0].Id; int z = AiOps.Choose(new BattleGroup { Bot = b }, new List<OpsEnemy>(), free, result.Select(q => new BattleGroup { Bot = q.Key, Zone = q.Value }).ToList(), sx, sz, sx, sz, 0f, out _); return z < 0 ? free[0].Id : z; }
        void Give(int b, int z) { result[b] = z; open.Remove(b); }
        bool Has(int b, out int had) => before.TryGetValue(b, out had) && had is var h && front.Any(z => z.Id == h);
        foreach (var b in open.ToList()) if (Has(b, out int had) && On(had) == 0) Give(b, had);                                  // a bot keeps its zone,
        foreach (var b in open.ToList()) if (!Has(b, out _) && Free() is { Count: > 0 } free) Give(b, Pick(b, free));             // one without a zone takes a free one,
        foreach (var b in open.ToList()) if (Has(b, out int had))                                                               // a second bot stays, unless the bots cover less than their share and a zone is free again
            { var free = Free(); bool go = free.Count > 0 && line.Count(z => On(z.Id) > 0) < want; Give(b, go ? Pick(b, free) : had); }
        var prize = zones.Where(z => z.Home).OrderByDescending(z => z.Points).ThenByDescending(z => z.Share).FirstOrDefault(); var all = mine.Concat(spare).ToList();
        foreach (var b in open.ToList())
        {   // no free zone: beside another bot, never a third while one is alone
            int least = all.Min(z => On(z.Id)); var with = all.Where(z => On(z.Id) == least).ToList();
            if (shown) with = with.OrderByDescending(z => Deep(zones, z, taken, result.Values) is { } d ? Worth(z, d) - 2.5f * MathF.Sqrt((z.X - sx) * (z.X - sx) + (z.Z - sz) * (z.Z - sz)) / 1000f : float.MinValue).ThenBy(z => z.Id).ToList();
            else if (prize != null) with = with.OrderBy(z => (z.X - prize.X) * (z.X - prize.X) + (z.Z - prize.Z) * (z.Z - prize.Z)).ToList();   // the extra bot stands between the middle and our best zone
            Give(b, shown || prize != null ? with[0].Id : Pick(b, with));
        }
        return result;
    }

    // a player marked a zone the opening is about; a mark at home says nothing about the front
    static bool Shown(List<OpsZone> zones, HashSet<int> taken) => zones.Any(z => taken.Contains(z.Id) && (!z.Home || Contested(zones).Contains(z)));
    static float Worth(OpsZone from, OpsZone z) => 0.75f * MathF.Log2(z.Points + 1) - MathF.Sqrt((z.X - from.X) * (z.X - from.X) + (z.Z - from.Z) * (z.Z - from.Z)) / 1000f;
    // the zone behind this one to push on to: on the enemy's side but not beside his spawn, worth at least as much, nobody's yet; the best points for the way
    static OpsZone Deep(List<OpsZone> zones, OpsZone from, HashSet<int> taken, IEnumerable<int> used) => zones.Where(z => z.Far && z.Share <= 0.7f && z.Share > from.Share && z.Points >= from.Points && !taken.Contains(z.Id) && !used.Contains(z.Id)).OrderByDescending(z => Worth(from, z)).ThenBy(z => z.Id).FirstOrDefault();
    // bot -> its next zone, for the bots that found no free one: two on one zone, or on a zone with a player. Two bots go together, a third and fourth to another zone when there is one
    internal static Dictionary<int, int> Deeper(Dictionary<int, int> plan, List<OpsZone> zones, HashSet<int> taken)
    {
        var next = new Dictionary<int, int>(); if (!Shown(zones, taken)) return next;
        foreach (var g in plan.GroupBy(p => p.Value).OrderBy(g => g.Key))
        {
            var from = zones.First(z => z.Id == g.Key); if (from.Far || (g.Count() < 2 && !taken.Contains(from.Id))) continue; OpsZone to = null; int i = 0;
            foreach (var b in g.Select(p => p.Key).OrderBy(b => b)) { if (i++ % 2 == 0) to = Deep(zones, from, taken, plan.Values.Concat(next.Values)) ?? to; if (to != null) next[b] = to.Id; }
        }
        return next;
    }
}
