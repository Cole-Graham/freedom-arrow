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
//    what is left for the players is one piece too. Players' marks push the bots' piece away from them.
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
        var mine = line.Skip(at).Take(k).ToList(); if (mine.Any(z => !taken.Contains(z.Id))) mine.RemoveAll(z => taken.Contains(z.Id));
        else if (line.Any(z => !taken.Contains(z.Id))) mine = line.Where(z => !taken.Contains(z.Id)).ToList();   // the players marked every zone of it: whatever they left
        var open = bots.ToList();
        if (goal != null)
        {   // two bots push: those that already do, else those that gave up the least
            foreach (var b in open.OrderByDescending(b => before.TryGetValue(b, out int had) && had == target).ThenBy(b => before.TryGetValue(b, out int had) && mine.Any(z => z.Id == had)).ThenBy(b => b).Take(2).ToList()) { result[b] = target; open.Remove(b); }
            mine = mine.OrderBy(z => MathF.Abs(Across(z) - Across(goal))).ToList();
        }
        int per = (open.Count + mine.Count - 1) / Math.Max(1, mine.Count); int On(int z) => result.Values.Count(v => v == z);
        foreach (var b in open.ToList()) if (before.TryGetValue(b, out int had) && mine.Any(z => z.Id == had) && On(had) < per) { result[b] = had; open.Remove(b); }
        var prize = zones.Where(z => z.Home).OrderByDescending(z => z.Points).ThenByDescending(z => z.Share).FirstOrDefault();
        foreach (var b in open)
        {   // no zone gets a second bot while another has none; evenly along the piece when there are more zones than bots
            int least = mine.Min(z => On(z.Id)); var free = mine.Where(z => On(z.Id) == least).ToList(); int pick;
            if (least > 0 && prize != null) pick = free.OrderBy(z => (z.X - prize.X) * (z.X - prize.X) + (z.Z - prize.Z) * (z.Z - prize.Z)).First().Id;   // the extra bot stands between the middle and our best zone
            else if (goal != null) pick = free[0].Id;
            else
            {   // as a group chooses in battle: near and valuable first
                pick = AiOps.Choose(new BattleGroup { Bot = b }, new List<OpsEnemy>(), free, result.Select(q => new BattleGroup { Bot = q.Key, Zone = q.Value }).ToList(), sx, sz, sx, sz, 0f, out _); if (pick < 0) pick = free[0].Id;
            }
            result[b] = pick;
        }
        return result;
    }
}
