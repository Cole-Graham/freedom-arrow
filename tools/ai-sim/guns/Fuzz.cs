// Random courses of a match for the guns of the general's team (Virgil V979 after TARS #920, 1 Jan 2027): one to three bots, two to eight launchers and howitzers with the real pairs of shortest and longest range, zones, spawns and enemies anywhere, orders that fire nothing (one in nine), guns that
// do not set out, dumps that are taken or too small. The code under test is the real one (extract.py). THE RULE IS WRITTEN HERE FROM WHAT HAPPENED, not from what the code believes:
//  a  nobody is sent where its zone lies outside its range, shortest and longest
//  b  a loaded gun with a target in range is not sent to where it has none (not counted while an enemy stands within 1,400 m of it: then it has to go)
//  c  nobody is sent within 200 m of where another gun stands or goes (a gun whose place cannot be read now stands for this where it was at its last look)
//  d  no gun with 15 % of its shells or less waits more than 90 s (and the 10 s between two looks) while a dump has 300 kg
//  e  a gun in its place, with no enemy and no other gun near it, goes only when it has really fired from there, from within 30 (60 m) of where it stands, a launcher after one, a howitzer after four, one when a gun near it was hit. The code notes the place of a hit at the next look, up to 20 s later when one look is missing, and a gun drives 340 in that time: 500 + 340
//  f  no loaded gun stands 150 s where it reaches neither its zone nor a target while a legal place exists: on good ground, up to 60 degrees to either side of the way to its spawn, up to 90 % of its range, 1,400 m from every known enemy, 260 m from the other guns (TARS #923)
//  g  no gun that fires with the code of before 1 Jan 2027 (every number 0) has no target in reach for the whole course with the new one and stands more than 150 s where it reaches nothing. Each course runs twice from the same seed, the second time with the numbers at 0.
//     Counted beside it, without a verdict: guns that had no fire order in one of the two runs only. They stand on another side of the same zone or drive another way, and an enemy position is in reach of the one and not of the other
//  h  the other side of e: a gun that has fired its number since it was sent, with artillery of his shown, no enemy near and a free place in reach 400 m and more away (the places AiGuns.Best looks at, 260 m from the other guns), is gone within 90 s (and the 10 s between two looks): it stands 100 units from there, being sent is not enough (Virgil V1063), or within 60 of the place it was sent to: with an enemy near that place can be under 160 away
// A gun that is stopped by a fire order rolls on for 0 to 30 units, a launcher 0 to 22 (measured in 112 matches, 335 and 33 cases, looks 5 s apart: 11 and 9 in the middle, 90 % under 30 and 22), and the place of a gun is missing in one look of twelve. Now and then a gun gets a direct order to go
// A spawn nearer to the zone than the shortest range of a gun (one in four), orders that fire 2 to 25 s later, looks 6 to 10 s apart
// The map is 9,000 wide; no zone and no gun starts outside it
// usage: fuzz COURSES [SEED] [show]
using System.Text.Json;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;
static partial class Commander
{
    // every shell and rocket of every launcher, howitzer and missile launcher in the tables of 1.0.1-dev.11
    static readonly (float, float)[] Pairs = { (125, 1450), (200, 1750), (200, 1900), (200, 2000), (200, 2025), (200, 2125), (200, 2175), (200, 2225), (200, 2275), (200, 2375), (200, 2450), (200, 2600), (350, 1200), (400, 1550), (500, 1275), (500, 1750), (500, 4000), (500, 4500), (500, 5000), (750, 2225), (750, 2600), (800, 2175), (800, 2750), (850, 2900), (900, 3100), (1000, 5000) };
    sealed class Gun { internal Bot B = null!; internal bool Launcher, Loaded; internal Vector3? Goal; internal float Held, Order = -99f, DryFrom = -1f, Full = -1f, Last = -99f; internal bool Silent, Shot; internal readonly List<Vector3> Shots = new(); internal int Fired, Able, Orders, Idles; internal float Delay, Idle = -1f, SentAt = -1f, Due = -1f; internal Vector3 DueAt, To; internal bool Off; internal int New; internal Vector3? Roll; }
    static readonly Dictionary<string, int> bad = new(), did = new(); static readonly Dictionary<string, string> first = new(); static void N(Dictionary<string, int> d, string k) => d[k] = d.GetValueOrDefault(k) + 1;
    static readonly string trace = Environment.GetEnvironmentVariable("TRACE") ?? "";   // "COURSE GUN": every look of one gun
    static readonly float GunEvery0 = Tune.GunEvery.Value;
    static Dictionary<int, (int orders, int able, int idle)> Course(int seed, bool rule = true)
    {
        var r = new Random(seed); var own = new Random(seed * 31 + 7); var total = new Dictionary<int, (int orders, int able, int idle)>(); float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo); Vector3 Any() => new(R(500, 8500), 0, R(500, 8500)); Vector3 On(Vector3 p, float edge) => new(Math.Clamp(p.x, edge, 9000 - edge), 0, Math.Clamp(p.z, edge, 9000 - edge)); var bus = new EcsEventBus(); var tell = new List<string>(); void Bad(string k, string what) { if (!rule) return; N(bad, k); first.TryAdd(k, $"course {seed}: {what}\n      " + string.Join("\n      ", tell.TakeLast(6))); }
        GunsReset(); bots = new(); gunFired.Clear(); gunTo.Clear(); gunMoved.Clear(); barrages.Clear(); gunChecks.Clear(); hitAt.Clear(); pos.Clear(); reach.Clear(); all.Clear(); shells.Clear(); unitIdOf.Clear(); dumps.Clear(); seen.Clear(); masses = new(); threats = new(); sent.Clear(); trips.Clear(); dark.Clear();
        var home = Any(); zones = Enumerable.Range(1, r.Next(1, 4)).Select(i => new Zone { UID = i, position = r.Next(3) == 0 ? home + new Vector3(R(-1600, 1600), 0, R(-1600, 1600)) : Any() }).ToArray(); int sea = r.Next(4); ground = (x, z) => x is > 0 and < 9000 && z is > 0 and < 9000 && (sea != 0 || (MathF.Floor(x / 300f) + MathF.Floor(z / 300f)) % 3 == 0);
        var guns = new Dictionary<int, Gun>(); var hits = new List<(Vector3 at, float t)>(); int id = 1000000 + r.Next(1000) * 4; for (int i = r.Next(1, 4); i > 0; i--) { var b = new Bot { Uid = i, Spawn = home + new Vector3(R(-500, 500), 0, R(-500, 500)), EnemySpawn = home + new Vector3(0, 0, 6000), Zone = zones[r.Next(zones.Length)] }; b.Depot = b.Spawn; b.Forces.Add(new()); bots.Add(b); }
        for (int i = r.Next(2, 9); i > 0; i--)
        {
            var b = bots[r.Next(bots.Count)]; int u = id += r.Next(3) == 0 ? 4 : r.Next(1, 9); var g = guns[u] = new Gun { B = b, Launcher = r.Next(2) == 0 }; b.Units[u] = Role.Arty; b.Forces[0].Units.Add(u); reach[u] = Pairs[r.Next(Pairs.Length)]; unitIdOf[u] = g.Launcher ? AiUnit.MLRS : AiUnit.Artillery;
            pos[u] = r.Next(3) == 0 ? b.Zone.position + new Vector3(R(-2500, 2500), 0, R(-2500, 2500)) : b.Spawn + new Vector3(R(-150, 150), 0, R(-150, 150)); shells[u] = r.Next(4) == 0 ? R(0, 60) : 100; all[u] = Math.Max(shells[u], r.Next(3) == 0 ? 100 : 20);
        }
        if (r.Next(4) == 0 && reach.Count > 0) zones[0].position = home + new Vector3(R(-1, 1), 0, R(-1, 1)) * (0.7f * reach.Values.Max(x => x.min)); foreach (var z in zones) z.position = On(z.position, 500); foreach (int u in guns.Keys) pos[u] = On(pos[u], 50); float look = 0f, dt = 5f;
        for (int i = r.Next(0, 4); i > 0; i--) dumps.Add((home + new Vector3(R(-900, 900), 0, R(-900, 900)), r.Next(3) == 0 ? 200 : 1200, default)); if (r.Next(2) == 0) seen.Add(new() { At = Any(), Role = AiUnit.MLRS, T = 100 });
        // the game's own clock in half of the courses: shells and the look every 3 s, BEFORE the places, those every 6 s and for each bot in its own phase (Commander.cs: Fires, then Orders). The other half as before: the places first, every 5 to 10 s (TARS #937: only the first order keeps a gun for ever)
        var hour = new Random(seed * 17 + 3); bool clock = hour.Next(2) == 0; int beat = 0; var phase = bots.ToDictionary(b => b.Uid, _ => hour.Next(2)); Tune.GunEvery.Value = clock && hour.Next(3) > 0 ? 30 : GunEvery0;
        for (float t = 100; t < 1000; t += dt)
        {
            Time.unscaledTime = t; dt = r.Next(4) == 0 ? R(6, 10) : 5f; if (clock) { dt = 3f; beat++; }
            if (r.Next(12) == 0) masses = Enumerable.Range(0, r.Next(0, 4)).Select(_ => (zones[r.Next(zones.Length)].position + new Vector3(R(-900, 900), 0, R(-900, 900)), 200)).ToList(); if (guns.Count == 0) return total; if (r.Next(12) == 0) threats = masses.Select(m => m.at).Concat(Enumerable.Range(0, r.Next(0, 3)).Select(_ => r.Next(3) == 0 ? pos[guns.Keys.ElementAt(r.Next(guns.Count))] + new Vector3(R(-800, 800), 0, R(-800, 800)) : Any())).ToList(); if (r.Next(40) == 0) bots[r.Next(bots.Count)].Zone = zones[r.Next(zones.Length)];
            dark.Clear(); foreach (int u in guns.Keys) if (own.Next(12) == 0 && gunBook.Guns.ContainsKey(u)) dark.Add(u);   // once it was seen: a gun nobody has looked at yet has no place anywhere
            foreach (var (u, g) in guns)
            {
                if (g.Roll is { } end) { pos[u] = end; g.Roll = null; }
                if (g.B.Retreating.ContainsKey(u)) { var d = g.B.RepairAt[u]; if (Flat(d, pos[u]) > 30f) pos[u] = Step(pos[u], d); else if (g.Full < 0f) g.Full = t + 60f; else if (t >= g.Full) { g.Full = -1f; shells[u] = all[u] = 100; g.B.Retreating.Remove(u); g.B.RepairAt.Remove(u); g.B.Forces[0].Units.Add(u); g.Shots.Clear(); } }
                else if (g.Goal is { } q && t >= g.Held) { pos[u] = Step(pos[u], q); if (Flat(pos[u], q) < 1f) g.Goal = null; }
                if (g.Order > 0f && !g.Shot && t - g.Order >= g.Delay) { g.Shot = true; if (!g.Silent && (g.Goal == null || t < g.Held) && !g.B.Retreating.ContainsKey(u) && shells[u] >= 1f) { shells[u] = Math.Max(0f, shells[u] - (g.Launcher ? 34f : 9f)); all[u] = Math.Max(shells[u], all[u] == 100 ? 100 : 20); g.Shots.Add(pos[u]); if (g.Order >= g.SentAt) g.New++; if (shells[u] < 1f) N(did, "gun empty"); } }
                if (r.Next(900) == 0) { hitAt[u] = t; hits.Add((pos[u], t)); if (trace.StartsWith($"{seed} ")) Console.WriteLine($"HIT {(rule ? "new" : "old")} t={t:0.0} gun {u} at {pos[u].x:0},{pos[u].z:0} goal {g.Goal}"); }
            }
            void Given() { foreach (var (u, g) in guns) if (gunFired.GetValueOrDefault(u, -99f) == t) { g.Order = t; g.Shot = false; g.Silent = own.Next(9) == 0; g.Delay = 2f + (float)own.NextDouble() * 23f; g.Orders++; if (g.Goal is { } to) { N(did, "stopped by a fire order"); float roll = (float)own.NextDouble() * (g.Launcher ? 22f : 30f), way = Flat(to, pos[u]); if (t >= g.Held) g.Roll = way <= roll ? to : pos[u] + (to - pos[u]) * (roll / way); g.Goal = null; }   /* in the game a fire order ends an order to go: 141 matches, 16 units in 35 s instead of 227 (Virgil V1035) */ N(did, g.Silent ? "silent order" : "fire order"); } }
            void Shells() { foreach (var m in masses) if (Barrage(bus, bots[0], m.at, m.worth, t) && clock) break; }
            if (t >= look) { GunsLook(bus, bots, t); look = t + (own.Next(3) == 0 ? 10f : 5f); } if (clock) { Shells(); Given(); } foreach (var b in bots) { if (clock && beat % 2 != phase[b.Uid]) continue; Artillery(bus, b, t, default); foreach (var u in b.Units.Where(k => k.Value == Role.Other).Select(k => k.Key).ToList()) { b.Units.Remove(u); guns.Remove(u); N(did, "sold"); } Trips(t); Guns(bus, b, b.Forces[0], t); Placed(t); } if (!clock) Shells();
            if (!clock) Given();
            foreach (var (u, g) in guns) if (own.Next(1500) == 0 && !g.B.Retreating.ContainsKey(u)) { var q = pos[u] + new Vector3((float)own.NextDouble() * 600f - 300f, 0, (float)own.NextDouble() * 600f - 300f); GunGoes(u, q, t); g.Goal = q; g.Held = t; g.Roll = null; g.SentAt = t + 0.1f; g.New = 0; g.Due = -1f; g.Off = false; N(did, "direct order to go"); }
            foreach (var (u, g) in guns)
            {
                var (lo, hi) = reach[u]; var here = pos[u]; var zone = g.B.Zone.position; bool idle = !g.B.Retreating.ContainsKey(u) && g.Goal == null && shells[u] > 15f && !(Flat(here, zone) >= lo && Flat(here, zone) < 0.95f * hi) && !masses.Any(m => Flat(m.at, here) >= lo && Flat(m.at, here) < 0.97f * hi);
                if (!g.B.Retreating.ContainsKey(u) && shells[u] >= 1f && masses.Any(m => Flat(m.at, here) >= lo && Flat(m.at, here) < 0.97f * hi)) g.Able++; if (idle) g.Idles++; total[u] = (g.Orders, g.Able, g.Idles); if (trace == $"{seed} {u}") Console.WriteLine($"{(rule ? "new" : "old")} t={t:0} at {here.x:0},{here.z:0} zone {zone.x:0},{zone.z:0} {Flat(here, zone):0} spawn {Flat(g.B.Spawn, zone):0} foe {(threats.Count == 0 ? 0 : threats.Min(e => Flat(e, here))):0} target {(masses.Count == 0 ? 0 : masses.Min(m => Flat(m.at, here))):0} goal {g.Goal} held {g.Held:0} shells {shells[u]:0} {(g.B.Retreating.ContainsKey(u) ? "trip" : "")} able {g.Able} orders {g.Orders} legal {Legal(u, g)}");
                if (!idle) g.Idle = -1f; else if (g.Idle < 0f) g.Idle = t; else if (t - g.Idle > 150f) { if (Legal(u, g) is > 2 and var k) Bad("f stands where it reaches nothing", $"t={t} gun {u} {lo}-{hi} at {here.x:0},{here.z:0} since {g.Idle:0}, zone {Flat(here, zone):0} away, spawn {Flat(g.B.Spawn, zone):0} from it, {k} legal places"); g.Idle = t; }
                // h: gone is who stands 100 units from where it became due, not who was sent: a fire order on the first metres keeps it there. A made-up gun that does not set out (Held) is not meant
                int need = g.Launcher ? Salvos : Missions; bool due = need > 0 && g.New >= need && artyShown.ContainsKey("A") && g.Goal == null && !threats.Any(e => Flat(e, here) < 700f) && Legal(u, g, true) > 0;
                if (g.Due >= 0f && g.Goal is { } away) { g.Off = true; g.To = away; } if (g.B.Retreating.ContainsKey(u) || t < g.Held || g.Due >= 0f && (Flat(here, g.DueAt) >= 100f || g.Off && Flat(here, g.To) <= AiGuns.Inside || !due && !g.Off)) { g.Due = -1f; g.Off = false; }
                if (g.Due < 0f) { if (due && !g.B.Retreating.ContainsKey(u)) { g.Due = t; g.DueAt = here; g.Off = false; } }
                else if (t - g.Due > 100f) { Bad(g.Off ? "h was sent and did not get away" : "h has fired and stays", $"t={t} gun {u} {(g.Launcher ? "launcher" : "howitzer")} {lo}-{hi} at {here.x:0},{here.z:0} since {g.Due:0}, {g.New} fired since it was sent at {g.SentAt:0}, the code says {gunBook.Since(u)}, zone {Flat(here, zone):0} away, last order {t - g.Order:0} s ago, {Legal(u, g, true)} places"); g.Due = t; g.Off = false; }
                bool wants = !g.B.Retreating.ContainsKey(u) && shells[u] <= 15f && dumps.Any(d => d.kg >= 300f); if (!wants) g.DryFrom = -1f; else if (g.DryFrom < 0f) g.DryFrom = t; else if (t - g.DryFrom > 105f) { Bad("d waits without shells", $"t={t} gun {u} with {shells[u]:0} % of its shells ({all[u]:0} % of all) for {t - g.DryFrom:0} s"); g.DryFrom = t; }
            }
        }
        return total;
        Vector3 Step(Vector3 a, Vector3 b) { float d = Flat(a, b), go = 17f * dt; return d <= go ? b : a + (b - a) * (go / d); }
        int Legal(int u, Gun g, bool leave = false)
        {
            var z = g.B.Zone.position; var (min, max) = reach[u]; float way = MathF.Atan2(g.B.Spawn.z - z.z, g.B.Spawn.x - z.x); int n = 0;
            float far = Flat(g.B.Spawn, z), end = leave ? Math.Min(0.9f * max, Math.Max(Math.Max(far, 700f), min + 120f)) : 0.9f * max, from = Math.Max(601f, min + 60f); var p = pos[u]; bool Hits(Vector3 at) => masses.Any(m => Flat(m.at, at) >= min && Flat(m.at, at) < 0.95f * max); bool keep = leave && Hits(p);
            for (float d = leave ? end * 2f / 3f : from; d <= end + 0.5f; d += leave ? end / 18f : 30f) for (int a = -60; a <= 60; a += 5)
            {
                var q = new Vector3(z.x + d * MathF.Cos(way + a * MathF.PI / 180f), 0, z.z + d * MathF.Sin(way + a * MathF.PI / 180f)); if (d >= from && (!leave || Flat(q, p) >= 200f && (!keep || Hits(q))) && ground(q.x, q.z) && !threats.Any(e => Flat(e, q) < 700f) && !guns.Any(o => o.Key != u && (Flat(pos[o.Key], q) < 130f || Flat(o.Value.B.Retreating.ContainsKey(o.Key) ? o.Value.B.RepairAt[o.Key] : o.Value.Goal ?? pos[o.Key], q) < 130f))) n++;
            }
            return n;
        }
        void Trips(float t) { foreach (var u in trips) { guns[u].Goal = null; guns[u].Roll = null; guns[u].New = 0; guns[u].SentAt = clock ? t + 0.1f : t; guns[u].Full = -1f; guns[u].Shots.Clear(); N(did, "trip to a dump"); } trips.Clear(); }
        void Placed(float t)
        {
            foreach (var (u, q, because) in sent)
            {
                var g = guns[u]; var (min, max) = reach[u]; var p = pos[u]; g.Fired = g.Shots.Count(q0 => Flat(q0, p) < 30f); var zone = g.B.Zone.position; N(did, "sent to a place"); bool near = threats.Any(e => Flat(e, p) < 700f); bool Hits(Vector3 at) => masses.Any(m => Flat(m.at, at) >= min && Flat(m.at, at) < 0.95f * max);
                string what = $"t={t} gun {u} {(g.Launcher ? "launcher" : "howitzer")} {min}-{max} from {p.x:0},{p.z:0} to {q.x:0},{q.z:0}, zone {zone.x:0},{zone.z:0} ({Flat(p, zone):0} -> {Flat(q, zone):0}), spawn {Flat(g.B.Spawn, zone):0} from it, {g.Fired} fired, shells {shells[u]:0}: {because}"; tell.Add(what);
                float d = Flat(q, zone); if (d < min || d > max) Bad("a zone out of its range", what); if (shells[u] >= 1f && !near && Hits(p) && !Hits(q)) Bad("b target lost", what);
                var rest = guns.Where(o => o.Key != u).ToList(); Vector3 To(KeyValuePair<int, Gun> o) => o.Value.B.Retreating.ContainsKey(o.Key) ? o.Value.B.RepairAt[o.Key] : o.Value.Goal ?? pos[o.Key]; Vector3 At(KeyValuePair<int, Gun> o) => dark.Contains(o.Key) && gunBook.Guns.TryGetValue(o.Key, out var l) ? new(l.X, 0, l.Z) : pos[o.Key]; Vector3 Ends(KeyValuePair<int, Gun> o) => dark.Contains(o.Key) && o.Value.Goal == null && !o.Value.B.Retreating.ContainsKey(o.Key) ? At(o) : To(o); if (rest.Any(o => Flat(At(o), q) < 99.5f || Flat(Ends(o), q) < 99.5f)) Bad("c two guns at one place", what + $"; the nearest stands {rest.Min(o => Flat(At(o), q)):0} and goes {rest.Min(o => Flat(Ends(o), q)):0} from it: " + string.Join("; ", rest.Where(o => Flat(At(o), q) < 99.5f || Flat(Ends(o), q) < 99.5f).Select(o => $"{o.Key} at {pos[o.Key].x:0},{pos[o.Key].z:0} to {To(o).x:0},{To(o).z:0}{(o.Value.B.Retreating.ContainsKey(o.Key) ? " on a trip" : "")}")));
                bool inPlace = Flat(p, zone) >= Math.Max(min, 600.1f) && Flat(p, zone) < 0.95f * max || Hits(p), crowd = rest.Any(o => Flat(To(o), p) < 300f || Flat(pos[o.Key], p) < 300f || dark.Contains(o.Key) && gunBook.Guns.TryGetValue(o.Key, out var last) && Flat(new(last.X, 0, last.Z), p) < 300f), hot = hits.Any(h => t - h.t < 60f && Flat(h.at, p) < 840f); if (inPlace && !near && !crowd && g.Fired < (g.Launcher ? hot ? 1 : Salvos : hot ? 1 : Missions)) Bad("e moved by an order that fired nothing", what);
                g.Roll = null; g.SentAt = clock ? t + 0.1f : t; g.New = 0; g.Goal = q; g.Held = own.Next(10) == 0 ? t + 30f + (float)own.NextDouble() * 170f : t;
            }
            sent.Clear();
        }
    }
    static int Salvos => (int)Tune.GunSalvos.Value; static int Missions => (int)Tune.GunMissions.Value;
    static int Main(string[] a)
    {
        if (a.Length > 0 && a[0] == "phase") return Phase();
        if (a.Length > 0 && a[0] == "ledger") return Ledger(a.Length > 1 ? int.Parse(a[1]) : 20000, a.Length > 2 ? int.Parse(a[2]) : 1);
        int n = a.Length > 0 ? int.Parse(a[0]) : 2000, s = a.Length > 1 ? int.Parse(a[1]) : 1; Tune.Led = _ => true; Tune.Reset(); void Set(string k) { string[] k4 = k.Split(' '); Tune.Read(JsonDocument.Parse($"{{\"tune\":{{\"gun_apart\":{k4[0]},\"gun_salvos\":{k4[1]},\"gun_missions\":{k4[2]},\"gun_dump\":{k4[3]},\"gun_every\":30}}}}").RootElement, _ => { }); }
        string six = Environment.GetEnvironmentVariable("GUNS") ?? "300 1 4 1"; Set(six); int silent = 0, better = 0, worse = 0; bool show = a.Length > 2;
        for (int i = 0; i < n; i++)
        {
            var now = Course(s + i); var mine = new Dictionary<string, int>(did); Set("0 0 0 0"); var old = Course(s + i, false); Set(six); did.Clear(); foreach (var (k, v) in mine) did[k] = v; silent += now.Values.Count(x => x.orders == 0);
            foreach (var (u, x) in now) if (old.TryGetValue(u, out var o))
            {
                if (x.orders > 0 && o.orders == 0) better++; if (x.orders > 0 || o.orders == 0) continue; worse++; bool stood = x.idle * 5f > 150f; if (show) Console.WriteLine($"g {s + i} {u} {reach[u]} old {o} now {x}{(stood ? " STOOD" : "")}");
                if (stood && x.able == 0) { N(bad, "g silent, with the old code it fired"); first.TryAdd("g silent, with the old code it fired", $"course {s + i}: gun {u} {reach[u]}, orders, looks with a target in reach, looks it stood where it reached nothing: {o} with the old code, now {x}"); }
            }
        }
        did["gun without a fire order in the whole course"] = silent; did["of them fired with the old code"] = worse; did["fires now and did not with the old code"] = better; string L(Dictionary<string, int> d) => d.Count == 0 ? "none" : string.Join(", ", d.OrderBy(x => x.Key).Select(x => $"{x.Value} {x.Key}")); Console.WriteLine($"{n} courses of 15 minutes: {L(did)}\nagainst the rule: {L(bad)}"); if (a.Length > 2) foreach (var (k, v) in first) Console.WriteLine($"  {k}\n      {v}"); return bad.Count == 0 ? 0 : 1;
    }
}
