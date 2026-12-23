// FA Commander: which part of the map each bot takes, decided during the deployment phase (Lateralus 22 Dec 2026: "during deployment phase we should
// probably make bots mark the areas of the map they are going to attack ... account for the number of human players on their team, and leave some parts of
// the map for the human players ... get the bots to move to other parts of the map, if human players mark the same areas the bot already did ... Bots should
// not react to human pings after deployment phase though"). No game types: tools/ai-sim "marks" plays it over every map. The pings: BotMarks.cs.
// The front zones are lined up across the front, seen from the team's spawn. The bots get a share of that line by head count, all in one piece at one
// end, so what is left for the players is one piece too. Players' marks push the bots' piece away from them.
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal static class AiMarks
{
    internal const float PingReach = 800f;   // a ping counts for the nearest front zone within this distance

    internal static int ZoneOfPing(List<OpsZone> zones, float x, float z)
    {
        int best = -1; float d = PingReach;
        foreach (var o in zones) { if (o.Rear) continue; float e = MathF.Sqrt((o.X - x) * (o.X - x) + (o.Z - z) * (o.Z - z)); if (e < d) { d = e; best = o.Id; } }
        return best;
    }
    // zones the bots may take: K of the front zones, K = their share by head count (at least one, and at least one stays for the players)
    internal static int Share(int front, int bots, int humans) => humans <= 0 || front <= 1 ? front : Math.Clamp((int)MathF.Round(front * bots / (float)(bots + humans)), 1, front - 1);

    // bots: uid -> its spawn. taken: zones a player marked. before: what each bot has marked so far (a bot keeps it when it can). flip: which end first.
    internal static Dictionary<int, int> Assign(List<int> bots, int humans, List<OpsZone> zones, HashSet<int> taken, Dictionary<int, int> before, float sx, float sz, float ex, float ez, bool flip)
    {
        var result = new Dictionary<int, int>(); var front = zones.Where(z => !z.Rear).ToList(); if (front.Count == 0) front = zones.ToList(); if (front.Count == 0 || bots.Count == 0) return result;
        float ax = ex - sx, az = ez - sz, l = MathF.Sqrt(ax * ax + az * az); if (l < 1f) { ax = 0f; az = 1f; } else { ax /= l; az /= l; }
        float Across(OpsZone z) => (z.X - sx) * -az + (z.Z - sz) * ax;
        front = front.OrderBy(Across).ThenBy(z => z.Id).ToList(); int n = front.Count, k = Share(n, bots.Count, humans);
        // the piece of the line: fewest zones marked by players, then most of what the bots marked already, then an end of the line
        int at = 0; float top = float.MinValue;
        for (int i = 0; i + k <= n; i++)
        {
            var piece = front.Skip(i).Take(k).ToList(); bool end = i == 0 || i + k == n;
            float s = -10f * piece.Count(z => taken.Contains(z.Id)) + 1f * before.Values.Distinct().Count(v => piece.Any(z => z.Id == v)) + (end ? 0.6f : 0f) + ((flip ? i + k == n : i == 0) ? 0.2f : 0f);
            if (s > top) { top = s; at = i; }
        }
        var mine = front.Skip(at).Take(k).ToList(); if (mine.Any(z => !taken.Contains(z.Id))) mine.RemoveAll(z => taken.Contains(z.Id));
        else if (front.Any(z => !taken.Contains(z.Id))) mine = front.Where(z => !taken.Contains(z.Id)).ToList();   // the players marked every zone of it: whatever they left
        var groups = new List<BattleGroup>(); var open = new List<int>();
        foreach (var b in bots) if (before.TryGetValue(b, out int had) && mine.Any(z => z.Id == had) && groups.Count(g => g.Zone == had) < (bots.Count + mine.Count - 1) / mine.Count) { result[b] = had; groups.Add(new BattleGroup { Bot = b, Zone = had }); } else open.Add(b);
        foreach (var b in open)
        {   // the same choice a group makes in battle, among the bots' zones only; no zone gets a second group while another has none
            int least = mine.Min(z => groups.Count(g => g.Zone == z.Id)); var free = mine.Where(z => groups.Count(g => g.Zone == z.Id) == least).ToList();
            int z = AiOps.Choose(new BattleGroup { Bot = b }, new List<OpsEnemy>(), free, groups, sx, sz, sx, sz, 0f, out _); if (z < 0) z = free[0].Id;
            result[b] = z; groups.Add(new BattleGroup { Bot = b, Zone = z });
        }
        return result;
    }
}
