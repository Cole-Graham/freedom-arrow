// Random courses of a match for the guns of the general's team (Virgil V979 after TARS #920, 1 Jan 2027): one to three bots, two to eight launchers and howitzers with the real pairs of shortest and longest range, zones, spawns and enemies anywhere, orders that fire nothing (one in nine), guns that
// do not set out, dumps that are taken or too small. The code under test is the real one (extract.py). THE RULE IS WRITTEN HERE FROM WHAT HAPPENED, not from what the code believes:
//  a  nobody is sent where its zone lies outside its range, shortest and longest
//  b  a loaded gun with a target in range is not sent to where it has none (not counted while an enemy stands within 1,400 m of it: then it has to go)
//  c  nobody is sent within 200 m of where another gun stands or goes
//  d  no gun with 15 % of its shells or less waits more than 90 s (and the 10 s between two looks) while a dump has 300 kg
//  e  a gun in its place, with no enemy and no other gun near it, goes only when an order from there really fired, a launcher after one, a howitzer after four, one when a gun near it was hit
// usage: fuzz COURSES [SEED] [show]
using System.Text.Json;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;
static partial class Commander
{
    // every shell and rocket of every launcher, howitzer and missile launcher in the tables of 1.0.1-dev.11
    static readonly (float, float)[] Pairs = { (125, 1450), (200, 1750), (200, 1900), (200, 2000), (200, 2025), (200, 2125), (200, 2175), (200, 2225), (200, 2275), (200, 2375), (200, 2450), (200, 2600), (350, 1200), (400, 1550), (500, 1275), (500, 1750), (500, 4000), (500, 4500), (500, 5000), (750, 2225), (750, 2600), (800, 2175), (800, 2750), (850, 2900), (900, 3100), (1000, 5000) };
    sealed class Gun { internal Bot B = null!; internal bool Launcher, Loaded; internal Vector3? Goal; internal float Held, Order = -99f, DryFrom = -1f, Full = -1f, Last = -99f; internal bool Silent, Shot; internal int Fired; }
    static readonly Dictionary<string, int> bad = new(), did = new(); static readonly Dictionary<string, string> first = new(); static void N(Dictionary<string, int> d, string k) => d[k] = d.GetValueOrDefault(k) + 1;
    static void Course(int seed)
    {
        var r = new Random(seed); float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo); Vector3 Any() => new(R(500, 8500), 0, R(500, 8500)); var bus = new EcsEventBus(); var tell = new List<string>(); void Bad(string k, string what) { N(bad, k); first.TryAdd(k, $"course {seed}: {what}\n      " + string.Join("\n      ", tell.TakeLast(6))); }
        GunsReset(); bots = new(); gunFired.Clear(); gunMoved.Clear(); barrages.Clear(); gunChecks.Clear(); hitAt.Clear(); pos.Clear(); reach.Clear(); all.Clear(); shells.Clear(); unitIdOf.Clear(); dumps.Clear(); seen.Clear(); masses = new(); threats = new(); sent.Clear(); trips.Clear();
        var home = Any(); zones = Enumerable.Range(1, r.Next(1, 4)).Select(i => new Zone { UID = i, position = r.Next(3) == 0 ? home + new Vector3(R(-1600, 1600), 0, R(-1600, 1600)) : Any() }).ToArray(); int sea = r.Next(4); ground = (x, z) => x is > 0 and < 9000 && z is > 0 and < 9000 && (sea != 0 || (MathF.Floor(x / 300f) + MathF.Floor(z / 300f)) % 3 == 0);
        var guns = new Dictionary<int, Gun>(); var hits = new List<(Vector3 at, float t)>(); int id = 1000000 + r.Next(1000) * 4; for (int i = r.Next(1, 4); i > 0; i--) { var b = new Bot { Uid = i, Spawn = home + new Vector3(R(-500, 500), 0, R(-500, 500)), EnemySpawn = home + new Vector3(0, 0, 6000), Zone = zones[r.Next(zones.Length)] }; b.Depot = b.Spawn; b.Forces.Add(new()); bots.Add(b); }
        for (int i = r.Next(2, 9); i > 0; i--)
        {
            var b = bots[r.Next(bots.Count)]; int u = id += r.Next(3) == 0 ? 4 : r.Next(1, 9); var g = guns[u] = new Gun { B = b, Launcher = r.Next(2) == 0 }; b.Units[u] = Role.Arty; b.Forces[0].Units.Add(u); reach[u] = Pairs[r.Next(Pairs.Length)]; unitIdOf[u] = g.Launcher ? AiUnit.MLRS : AiUnit.Artillery;
            pos[u] = r.Next(3) == 0 ? b.Zone.position + new Vector3(R(-2500, 2500), 0, R(-2500, 2500)) : b.Spawn + new Vector3(R(-150, 150), 0, R(-150, 150)); shells[u] = r.Next(4) == 0 ? R(0, 60) : 100; all[u] = Math.Max(shells[u], r.Next(3) == 0 ? 100 : 20);
        }
        for (int i = r.Next(0, 4); i > 0; i--) dumps.Add((home + new Vector3(R(-900, 900), 0, R(-900, 900)), r.Next(3) == 0 ? 200 : 1200, default)); if (r.Next(2) == 0) seen.Add(new() { At = Any(), Role = AiUnit.MLRS, T = 100 });
        for (float t = 100; t < 1000; t += 5)
        {
            Time.unscaledTime = t;
            if (r.Next(12) == 0) masses = Enumerable.Range(0, r.Next(0, 4)).Select(_ => (zones[r.Next(zones.Length)].position + new Vector3(R(-900, 900), 0, R(-900, 900)), 200)).ToList(); if (guns.Count == 0) return; if (r.Next(12) == 0) threats = masses.Select(m => m.at).Concat(Enumerable.Range(0, r.Next(0, 3)).Select(_ => r.Next(3) == 0 ? pos[guns.Keys.ElementAt(r.Next(guns.Count))] + new Vector3(R(-800, 800), 0, R(-800, 800)) : Any())).ToList(); if (r.Next(40) == 0) bots[r.Next(bots.Count)].Zone = zones[r.Next(zones.Length)];
            foreach (var (u, g) in guns)
            {
                if (g.B.Retreating.ContainsKey(u)) { var d = g.B.RepairAt[u]; if (Flat(d, pos[u]) > 30f) pos[u] = Step(pos[u], d); else if (g.Full < 0f) g.Full = t + 60f; else if (t >= g.Full) { g.Full = -1f; shells[u] = all[u] = 100; g.B.Retreating.Remove(u); g.B.RepairAt.Remove(u); g.B.Forces[0].Units.Add(u); g.Fired = 0; } }
                else if (g.Goal is { } q && t >= g.Held) { g.Fired = 0; pos[u] = Step(pos[u], q); if (Flat(pos[u], q) < 1f) g.Goal = null; }
                if (g.Order > 0f && !g.Shot && t - g.Order >= 17f) { g.Shot = true; if (!g.Silent && (g.Goal == null || t < g.Held) && !g.B.Retreating.ContainsKey(u) && shells[u] >= 1f) { shells[u] = Math.Max(0f, shells[u] - (g.Launcher ? 34f : 9f)); all[u] = Math.Max(shells[u], all[u] == 100 ? 100 : 20); g.Fired++; if (shells[u] < 1f) N(did, "gun empty"); } }
                if (r.Next(900) == 0) { hitAt[u] = t; hits.Add((pos[u], t)); }
            }
            GunsLook(bus, bots, t); foreach (var b in bots) { Artillery(bus, b, t, default); foreach (var u in b.Units.Where(k => k.Value == Role.Other).Select(k => k.Key).ToList()) { b.Units.Remove(u); guns.Remove(u); N(did, "sold"); } Trips(t); Guns(bus, b, b.Forces[0], t); Placed(t); } foreach (var m in masses) Barrage(bus, bots[0], m.at, m.worth, t);
            foreach (var (u, g) in guns) if (gunFired.GetValueOrDefault(u, -99f) == t) { g.Order = t; g.Shot = false; g.Silent = r.Next(9) == 0; N(did, g.Silent ? "silent order" : "fire order"); }
            foreach (var (u, g) in guns)
            {
                bool wants = !g.B.Retreating.ContainsKey(u) && shells[u] <= 15f && dumps.Any(d => d.kg >= 300f); if (!wants) g.DryFrom = -1f; else if (g.DryFrom < 0f) g.DryFrom = t; else if (t - g.DryFrom > 105f) { Bad("d waits without shells", $"t={t} gun {u} with {shells[u]:0} % of its shells ({all[u]:0} % of all) for {t - g.DryFrom:0} s"); g.DryFrom = t; }
            }
        }
        Vector3 Step(Vector3 a, Vector3 b) { float d = Flat(a, b); return d <= 85f ? b : a + (b - a) * (85f / d); }
        void Trips(float t) { foreach (var u in trips) { guns[u].Goal = null; guns[u].Full = -1f; guns[u].Fired = 0; N(did, "trip to a dump"); } trips.Clear(); }
        void Placed(float t)
        {
            foreach (var (u, q, because) in sent)
            {
                var g = guns[u]; var (min, max) = reach[u]; var p = pos[u]; var zone = g.B.Zone.position; N(did, "sent to a place"); bool near = threats.Any(e => Flat(e, p) < 700f); bool Hits(Vector3 at) => masses.Any(m => Flat(m.at, at) >= min && Flat(m.at, at) < 0.95f * max);
                string what = $"t={t} gun {u} {(g.Launcher ? "launcher" : "howitzer")} {min}-{max} from {p.x:0},{p.z:0} to {q.x:0},{q.z:0}, zone {zone.x:0},{zone.z:0} ({Flat(p, zone):0} -> {Flat(q, zone):0}), spawn {Flat(g.B.Spawn, zone):0} from it, {g.Fired} fired, shells {shells[u]:0}: {because}"; tell.Add(what);
                float d = Flat(q, zone); if (d < min || d > max) Bad("a zone out of its range", what); if (shells[u] >= 1f && !near && Hits(p) && !Hits(q)) Bad("b target lost", what);
                var rest = guns.Where(o => o.Key != u).ToList(); Vector3 To(KeyValuePair<int, Gun> o) => o.Value.B.Retreating.ContainsKey(o.Key) ? o.Value.B.RepairAt[o.Key] : o.Value.Goal ?? pos[o.Key]; if (rest.Any(o => Flat(pos[o.Key], q) < 99.5f || Flat(To(o), q) < 99.5f)) Bad("c two guns at one place", what + $"; the nearest stands {rest.Min(o => Flat(pos[o.Key], q)):0} and goes {rest.Min(o => Flat(To(o), q)):0} from it: " + string.Join("; ", rest.Where(o => Flat(pos[o.Key], q) < 99.5f || Flat(To(o), q) < 99.5f).Select(o => $"{o.Key} at {pos[o.Key].x:0},{pos[o.Key].z:0} to {To(o).x:0},{To(o).z:0}{(o.Value.B.Retreating.ContainsKey(o.Key) ? " on a trip" : "")}")));
                bool inPlace = Flat(p, zone) >= Math.Max(min, 600.1f) && Flat(p, zone) < 0.95f * max || Hits(p), crowd = rest.Any(o => Flat(To(o), p) < 300f), hot = hits.Any(h => t - h.t < 50f && Flat(h.at, p) < 600f); if (inPlace && !near && !crowd && g.Fired < (g.Launcher ? hot ? 1 : Salvos : hot ? 1 : Missions)) Bad("e moved by an order that fired nothing", what);
                g.Goal = q; g.Held = r.Next(10) == 0 ? t + R(30, 200) : t;
            }
            sent.Clear();
        }
    }
    static int Salvos => (int)Tune.GunSalvos.Value; static int Missions => (int)Tune.GunMissions.Value;
    static int Main(string[] a)
    {
        int n = a.Length > 0 ? int.Parse(a[0]) : 2000, s = a.Length > 1 ? int.Parse(a[1]) : 1; Tune.Led = _ => true; Tune.Reset(); string[] k4 = (Environment.GetEnvironmentVariable("GUNS") ?? "300 1 4 1").Split(' '); Tune.Read(JsonDocument.Parse($"{{\"tune\":{{\"gun_apart\":{k4[0]},\"gun_salvos\":{k4[1]},\"gun_missions\":{k4[2]},\"gun_dump\":{k4[3]},\"gun_every\":30}}}}").RootElement, _ => { });
        for (int i = 0; i < n; i++) Course(s + i); string L(Dictionary<string, int> d) => d.Count == 0 ? "none" : string.Join(", ", d.OrderBy(x => x.Key).Select(x => $"{x.Value} {x.Key}")); Console.WriteLine($"{n} courses of 15 minutes: {L(did)}\nagainst the rule: {L(bad)}"); if (a.Length > 2) foreach (var (k, v) in first) Console.WriteLine($"  {k}\n      {v}"); return bad.Count == 0 ? 0 : 1;
    }
}
