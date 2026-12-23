// FA Commander: how the bots fight on the ground (Lateralus 22 Dec 2026: "think critically about the foundations of our custom AI's design. Don't be
// afraid to tear up some or all of the foundations"). No game types here: tools/ai-sim plays it against the old behaviour in seconds.
// Why it was replaced: until 22 Dec every unit was sent straight into a zone as it was bought. In the first tracked match 66 % of the ground units that
// died were locally outnumbered, and the usual unit had 250-500 points of friends within 400 while its side had 3,000-6,000 on the map.
// Now each bot has one battle group (tanks, IFVs, infantry, anti-tank together). It has an objective and a muster point short of it. Units gather there,
// attack together as a wave when the wave is strong enough for what its team knows is there, fall back when the wave is beaten, and hold what they
// took. Units bought later gather first too, and follow as the next wave. Groups of one team share out the objectives and add up on a hard one.
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal enum OpsKind { None, Muster, Assault, Hold, FallBack, StandOff }
internal sealed class OpsUnit { public int Id; public float X, Z, Value; }
internal sealed class OpsEnemy { public float X, Z, Value, Age; }
internal sealed class OpsZone
{
    public int Id, Points, Owner; public float X, Z; public bool EnemyIn, Rear;   // Owner 1 ours, -1 enemy, 0 nobody. Rear: one unit caps it on the way
    // Lateralus 22 Dec 2026: "the bots should spread out across the zones that sit an equal distance between both teams spawns". Share = way from our nearest
    // spawn / (that + way from the enemy's nearest spawn): 0 at home, 0.5 in the middle, 1 at the enemy's. On all 22 maps the zones fall into three groups.
    public float Share = 0.5f; public bool Home => Share < AiOps.HomeEnd; public bool Far => Share > AiOps.FarStart; public bool Middle => !Home && !Far;
}
internal struct OpsOrder { public int Unit, Zone; public OpsKind Kind; public float X, Z; }
internal sealed class BattleGroup
{
    public int Bot, Zone = -1; public float ZoneSince, MusterX, MusterZ, LaunchedAt = -999f, WaitSince = -1f, QuietSince = -1f, Peak, Ready, Value; public string State = "", Why = "";
    public readonly HashSet<int> Wave = new(); public readonly Dictionary<int, float> Avoid = new(); public float WaveX, WaveZ, WaveValue; public int Launches, FallBacks; public bool Committed, Promised; public float Support;
    internal readonly Dictionary<int, (OpsKind kind, int zone, float at)> Last = new();
    internal OpsCommand Command;   // from the LLM general or officer (AiGeneral.cs); null in every normal match
}
// attack: goes in at 70 % of what is there and does not stop at firing range. hold: takes or keeps the zone by the normal rules. gather: collects at the muster point.
// retreat: the wave comes back to the muster point, then gathers.
internal sealed class OpsCommand { public int Zone; public string Stance = "hold"; public float Until; public bool Done; }
internal static class AiOps
{
    internal const float HomeEnd = 0.435f, FarStart = 0.565f;
    internal static float Guard = 1f; internal const float Near = 350f, Fight = 1000f, StandOff = 950f, StandOffQuiet = 350f;
    static float D(float ax, float az, float bx, float bz) { float x = ax - bx, z = az - bz; return MathF.Sqrt(x * x + z * z); }
    // known enemy value around a point: full for 30 s after it was last seen, then half
    internal static float EnemyAt(List<OpsEnemy> es, float x, float z, float r) => es.Where(e => D(e.X, e.Z, x, z) < r).Sum(e => e.Age <= 30f ? e.Value : e.Value * 0.5f);

    internal static int Choose(BattleGroup g, List<OpsEnemy> es, List<OpsZone> zones, List<BattleGroup> mates, float cx, float cz, float sx, float sz, float now, out string why)
    {
        int best = -1; float top = float.MinValue; why = "";
        // how many groups may be over on the enemy's side at once: half of the team (rounded up), all but one when we hold the whole middle and are stronger
        int team = mates.Count + 1, pushing = mates.Count(m => zones.Any(y => y.Id == m.Zone && y.Far && y.Owner != 1));
        bool ahead = zones.All(y => !y.Middle || y.Owner == 1) && es.Sum(x => x.Age <= 30f ? x.Value : x.Value * 0.5f) < 0.6f * (g.Value + mates.Sum(m => m.Value));
        int pushMax = team <= 1 ? 1 : ahead ? team - 1 : (team + 1) / 2;
        foreach (var z in zones)
        {
            float e = EnemyAt(es, z.X, z.Z, 900f); bool ours = z.Owner == 1, threatened = z.EnemyIn || e >= 60f;
            if (z.Rear) continue;
            // defended well enough: known enemy near it under 60 % of what this group alone has, and nobody in it. Then the group goes over to the attack
            // (tracked match 3: 1,815 points stood on Echo for three minutes against 600)
            if (ours && (!threatened || (!z.EnemyIn && e < 0.6f * g.Value)))
            {   // a quiet zone of ours on the front (a zone we do not hold within 1,500, 2,500 from a middle zone) is worth one group: it was left empty the
                // moment it was taken. A quiet zone at home is not (Lateralus 22 Dec: "sitting on Foxtrot with a lot of units, even though it wasn't threatened")
                if (z.Home || mates.Any(m => m.Zone == z.Id) || !zones.Any(y => y.Owner != 1 && !y.Rear && D(y.X, y.Z, z.X, z.Z) < (z.Middle ? 2500f : 1500f))) continue;
                float q = Guard - 1.2f * D(cx, cz, z.X, z.Z) / 1000f + 0.75f * MathF.Log2(Math.Max(0, z.Points) + 1) + (z.Id == g.Zone ? 1f : 0f); if (q > top) { top = q; best = z.Id; why = "guard the front"; }
                continue;
            }
            float s = 10f - 2f * D(cx, cz, z.X, z.Z) / 1000f - 0.5f * D(sx, sz, z.X, z.Z) / 1000f + 0.75f * MathF.Log2(Math.Max(0, z.Points) + 1) + (ours ? 2f : 0f) + (z.EnemyIn && ours ? 1f : 0f);
            if (ours && z.Home) s += 2f;                                  // a breakthrough: the nearest groups come back
            if (!ours && z.Middle) s += 2.5f;                             // the middle first
            if (!ours && z.Far)
            {   // no push past the middle while the zones beside it are lost or in danger, and never with everybody
                s -= 1.5f * zones.Count(y => y.Middle && y.Id != z.Id && (y.Owner == -1 || y.EnemyIn) && D(y.X, y.Z, z.X, z.Z) < 2500f);
                if (pushing >= pushMax && z.Id != g.Zone) s -= 4f;
            }
            if (!ours && !(g.Promised && z.Id == g.Zone))   // the near zone before the one behind it (Lateralus: "they will drive right past a +4 zone to get to the +8 zone")
                foreach (var y in zones)
                {
                    if (y == z || y.Owner == 1 || y.Rear) continue; float dy = D(sx, sz, y.X, y.Z), dz = D(sx, sz, z.X, z.Z); if (dy + 200f >= dz || dy < 1f) continue;
                    float cos = ((y.X - sx) * (z.X - sx) + (y.Z - sz) * (z.Z - sz)) / (dy * dz); if (cos > 0.82f) { s -= 3f; break; }
                }
            float help = mates.Where(m => m.Zone == z.Id).Sum(m => Math.Max(600f, m.Value)), mine = Math.Max(300f, g.Value);
            s -= 1.5f * Math.Clamp(e / (mine + help) - 0.5f, 0f, 3f);                                                    // hard for what we have there
            s -= 0.5f * mates.Count(m => m.Zone == z.Id);                                                        // friends there: help them, but not everybody (below)
            // at most two groups on one zone, unless they cannot hold it against what is coming. Without this three or four of the bots were on the same zone two
            // thirds of the time (simulated), which wins but is no front
            if (mates.Count(m => m.Zone == z.Id) >= 2 && !(ours && e > help)) s -= 6f;
            if (z.Id == g.Zone) s += g.Promised ? (z.Far ? 7f : 4f) : 2.5f;   // a push needs more: every rule above speaks for the middle (first real match: both pushes were dropped after 12 s)
            if (g.Avoid.TryGetValue(z.Id, out float until) && now < until) s -= 5f;
            if (s > top) { top = s; best = z.Id; why = $"{(ours ? "defend" : z.Owner == 0 ? "take" : "attack")}, known enemy {e:0}, friends there {help:0}"; }
        }
        if (best < 0)   // nothing to take or defend: stand on our zone nearest the enemy (furthest from our spawn), the one with the fewest groups
            foreach (var z in zones.Where(z => z.Owner == 1))
            { float s = D(sx, sz, z.X, z.Z) / 1000f - 2f * mates.Count(m => m.Zone == z.Id) + (z.Id == g.Zone ? 0.5f : 0f); if (s > top) { top = s; best = z.Id; why = "guard"; } }
        return best;
    }

    // one pass (every 6 s) for one bot. units = its ground fighters that are free to be ordered; spawn = its team's spawn; cover = best cover near a point
    internal static List<OpsOrder> Plan(BattleGroup g, List<OpsUnit> units, List<OpsEnemy> es, List<OpsZone> zones, List<BattleGroup> mates, float sx, float sz, float now, float age, Func<float, float, (float, float)> cover)
    {
        var o = new List<OpsOrder>(); var live = units.ToDictionary(u => u.Id);
        g.Wave.RemoveWhere(u => !live.ContainsKey(u)); foreach (var k in g.Last.Keys.Where(k => !live.ContainsKey(k)).ToList()) g.Last.Remove(k);
        g.Value = units.Sum(u => u.Value); if (units.Count == 0) { g.State = "no units"; g.Ready = g.WaveValue = 0f; if (g.Zone < 0) g.Zone = Choose(g, es, zones, mates, sx, sz, sx, sz, now, out g.Why); return o; }
        var wave = units.Where(u => g.Wave.Contains(u.Id)).ToList(); g.WaveValue = wave.Sum(u => u.Value);
        var body = wave.Count > 0 ? wave : units; float w = Math.Max(1f, body.Sum(u => u.Value)); float cx = body.Sum(u => u.X * u.Value) / w, cz = body.Sum(u => u.Z * u.Value) / w; g.WaveX = cx; g.WaveZ = cz;

        // objective: kept while there is work there, and 20 s after it is ours and quiet
        var cur = zones.FirstOrDefault(z => z.Id == g.Zone); bool pick = cur == null || cur.Rear;
        if (cur != null && cur.Owner == 1)
        {
            float round = EnemyAt(es, cur.X, cur.Z, 900f); if (cur.EnemyIn || round >= Math.Max(60f, 0.6f * g.Value)) g.QuietSince = -1f; else if (g.QuietSince < 0f) g.QuietSince = now;
            if (g.QuietSince >= 0f && now - g.QuietSince >= 20f) pick = true;
        }
        else if (cur != null) { g.QuietSince = -1f; if (wave.Count == 0 && now - g.ZoneSince > 30f) pick = true; }   // still gathering: a better objective may have come up
        if (pick && cur != null && wave.Count > 0 && EnemyAt(es, cx, cz, 700f) >= 0.3f * g.WaveValue) pick = false;   // in a fight: no new objective until it is won or lost
        // the zone of the opening plan (AiMarks.cs), which the bot marked for its players, counts extra until it is taken, a wave was beaten there, or 5 1/2
        // minutes. A preference, not an order: with a fixed zone the bots lost 60 % of the simulated matches against 0.9.15 (tools/ai-sim, all maps)
        if (g.Promised && (cur == null || cur.Owner == 1 || g.FallBacks > 0 || age > 330f || g.Avoid.ContainsKey(cur.Id))) g.Promised = false;
        var cmd = g.Command != null && now < g.Command.Until && zones.Any(z => z.Id == g.Command.Zone) ? g.Command : null;   // an order from above beats the group's own choice
        if (cmd != null) { pick = cmd.Zone != g.Zone; g.Promised = false; g.Avoid.Remove(cmd.Zone); }
        if (pick)
        {
            string why = "ordered"; int z = cmd != null ? cmd.Zone : Choose(g, es, zones, mates, cx, cz, sx, sz, now, out why);
            if (z >= 0 && z != g.Zone) { g.Zone = z; g.Why = why; g.ZoneSince = now; g.QuietSince = -1f; g.WaitSince = -1f; g.MusterX = g.MusterZ = 0f; g.Committed = false; cur = zones.First(q => q.Id == z); g.Peak = g.WaveValue;
                // a wave that is still together and strong enough goes straight on to the next objective; otherwise it gathers again first
                float en = EnemyAt(es, cur.X, cur.Z, Fight); if (en == 0f && cur.Owner == -1) en = 250f; float close = wave.Where(u => D(u.X, u.Z, cx, cz) < 500f).Sum(u => u.Value);
                float pals = mates.Where(m => m.Zone == z && D(m.WaveX, m.WaveZ, cur.X, cur.Z) < 1200f).Sum(m => m.WaveValue);
                if (wave.Count > 0 && (close < 0.6f * g.WaveValue || g.WaveValue + pals < (cur.Owner == 1 ? 0.8f : 1.2f) * en)) { g.Wave.Clear(); wave.Clear(); g.WaveValue = 0f; g.Peak = 0f; }
            }
        }
        cur = zones.FirstOrDefault(z => z.Id == g.Zone); if (cur == null) { g.State = "no zone"; return o; }

        // muster point: on the way from the objective to our spawn, out of tank and missile range (700-800) when an enemy is known or holds it
        float e = EnemyAt(es, cur.X, cur.Z, Fight); bool ours = cur.Owner == 1; float expect = e > 0f ? e : cur.Owner == -1 ? 250f : 0f;
        float dm = D(sx, sz, cur.X, cur.Z);
        if ((g.MusterX == 0f && g.MusterZ == 0f) || (wave.Count == 0 && EnemyAt(es, g.MusterX, g.MusterZ, 500f) >= 100f && D(g.MusterX, g.MusterZ, sx, sz) > 500f))
        {
            float back = (g.MusterX == 0f && g.MusterZ == 0f) ? (ours && e < g.Value ? 250f : expect > 0f ? StandOff : StandOffQuiet) : D(g.MusterX, g.MusterZ, cur.X, cur.Z) + 350f; back = Math.Min(back, 0.7f * dm);
            float k = dm > 1f ? back / dm : 0f; (g.MusterX, g.MusterZ) = cover(cur.X + (sx - cur.X) * k, cur.Z + (sz - cur.Z) * k);
        }
        float dMuster = D(g.MusterX, g.MusterZ, cur.X, cur.Z);
        var waiting = units.Where(u => !g.Wave.Contains(u.Id)).ToList();
        var ready = waiting.Where(u => D(u.X, u.Z, g.MusterX, g.MusterZ) < Near || D(u.X, u.Z, cur.X, cur.Z) < dMuster).ToList(); g.Ready = ready.Sum(u => u.Value);
        float friends = g.Support + mates.Where(m => m.Zone == cur.Id).Sum(m => m.Ready + (D(m.WaveX, m.WaveZ, cur.X, cur.Z) < 1200f ? m.WaveValue : 0f));

        // beaten: the wave is down to 60 % of what went in and faces 1.5 times its strength
        if (wave.Count > 0)
        {
            float local = EnemyAt(es, cx, cz, 800f), own = g.WaveValue + mates.Where(m => D(m.WaveX, m.WaveZ, cx, cz) < 700f).Sum(m => m.WaveValue);
            bool back = cmd?.Stance == "retreat" && !cmd.Done; if (back) cmd.Done = true;
            if (back || (g.WaveValue < 0.6f * g.Peak && local > 1.5f * own))
            {
                foreach (var u in wave) { o.Add(new OpsOrder { Unit = u.Id, Kind = OpsKind.FallBack, Zone = cur.Id, X = g.MusterX, Z = g.MusterZ }); g.Last[u.Id] = (OpsKind.FallBack, cur.Id, now); }
                g.Wave.Clear(); g.Peak = 0f; g.WaitSince = now; g.FallBacks++; g.ZoneSince = now; g.Committed = false; g.State = $"falls back: wave {own:0} against {local:0}"; return o;
            }
        }
        // attack: enough of the group is gathered and it is strong enough for what is there
        float left = Math.Max(1f, waiting.Sum(u => u.Value)), power = g.WaveValue + g.Ready + friends;
        if (g.Ready > 0f && g.WaitSince < 0f) g.WaitSince = now; if (waiting.Count == 0) g.WaitSince = -1f; float waited = g.WaitSince < 0f ? 0f : now - g.WaitSince;
        bool together = g.Ready >= Math.Min(500f, 0.6f * left), some = g.Ready >= Math.Min(300f, 0.5f * left);
        bool go = ready.Count > 0 && (
            (ours && some && power >= 0.8f * expect) || (expect == 0f && (some || (waited > 30f && g.Ready >= 150f) || waited > 60f)) || (together && power >= 1.0f * expect) || (g.WaveValue > 0f && some && power >= 0.9f * expect) || (waited > 60f && power >= expect) || (waited > 120f && power >= 0.75f * expect));
        if (cmd != null) go = cmd.Stance is "gather" or "retreat" ? false : go || (cmd.Stance == "attack" && ready.Count > 0 && some && power >= 0.7f * expect);
        if (go)
        {
            foreach (var u in ready) g.Wave.Add(u.Id); g.WaveValue += g.Ready; g.Peak = wave.Count > 0 ? g.Peak + g.Ready : g.WaveValue; g.LaunchedAt = now; g.WaitSince = -1f; g.Launches++;
            g.State = $"wave of {g.Wave.Count} worth {g.WaveValue:0} goes in against {expect:0}{(friends > 0 ? $", friends {friends:0}" : "")}"; g.Ready = 0f;
        }
        else if (waited > 150f) { g.Avoid[cur.Id] = now + 150f; g.WaitSince = -1f; g.ZoneSince = -999f; }   // too strong for us: look for another objective
        if (!go) g.State = g.Wave.Count > 0 ? (ours ? "holds" : "fights") : $"gathers {g.Ready:0} of {g.Value:0} against {expect:0}";

        bool hold = ours && !cur.EnemyIn;
        // stand-off: with a real enemy there the wave first stops at firing range and shoots; it goes in once it is clearly stronger (tracked match 5: most
        // vehicles died driving into the zone). Once it has gone in it stays in.
        float since0 = now - g.LaunchedAt, all = g.WaveValue + friends;
        if (!g.Committed && (e <= 0.35f * all || (since0 > 30f && all >= 1.6f * e) || (since0 > 90f && all >= 1.2f * e) || (cmd?.Stance == "attack" && all >= 0.7f * e))) g.Committed = g.Wave.Count > 0;
        bool standoff = !ours && !g.Committed;
        foreach (var u in units)
        {
            var kind = !g.Wave.Contains(u.Id) ? OpsKind.Muster : hold ? OpsKind.Hold : standoff ? OpsKind.StandOff : OpsKind.Assault; g.Last.TryGetValue(u.Id, out var last); float since = now - last.at;
            if (last.kind == OpsKind.FallBack && since < 12f) continue;   // reversing out first
            bool same = last.kind == kind && last.zone == cur.Id;
            if (same && (kind is OpsKind.Hold or OpsKind.StandOff || since < (kind == OpsKind.Muster ? 45f : 60f) || (kind == OpsKind.Muster && D(u.X, u.Z, g.MusterX, g.MusterZ) < Near))) continue;
            g.Last[u.Id] = (kind, cur.Id, now);
            o.Add(new OpsOrder { Unit = u.Id, Kind = kind, Zone = cur.Id, X = kind == OpsKind.Muster ? g.MusterX : cur.X, Z = kind == OpsKind.Muster ? g.MusterZ : cur.Z });
        }
        return o;
    }
}
