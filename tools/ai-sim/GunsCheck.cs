// "guns": where a launcher or howitzer of the general's team stands, when it changes its place, one gun at a dump, and the counters of the match report (AiGuns.cs; Virgil V956, 1 Jan 2027). Old() is the rule of Commander.Guns as it stood in 1ae042dc8, word for word:
// with every number 0 the choice must be the same in every case. "guns FILE" plays recorded matches through (the file comes from a script outside the repo). It checks the choice, not how many guns live longer: only a match shows that.
using FreedomArrow;
static class GunsCheck
{
    record struct V(float x, float z) { public static V operator +(V a, V b) => new(a.x + b.x, a.z + b.z); public static V operator -(V a, V b) => new(a.x - b.x, a.z - b.z); public static V operator *(V a, float k) => new(a.x * k, a.z * k); public float Len => MathF.Sqrt(x * x + z * z); }
    static float Flat(V a, V b) => (a - b).Len;
    static (string what, V to) Old(int u, float now, V p, V goal, V spawn, float max, bool busy, List<V> threats, float gunFired, float gunMoved)
    {
        var back = spawn - goal; float len = back.Len; back = len > 1e-5f ? new V(back.x / len, back.z / len) : default; var side = new V(-back.z, back.x);
        bool hunted = threats.Any(g => Flat(g, p) < 700f); float d = Flat(p, goal); if (!hunted && (d < 0.95f * max && d > 600f || busy)) return ("", default);
        if (now - gunFired < 25f && !hunted || now - gunMoved < 40f) return ("", default);
        var q = goal + back * Math.Min(len, Math.Max(0.65f * max, Math.Min(900f, 0.8f * max))) + side * ((u % 2 == 0 ? 1 : -1) * (120f + u % 4 * 80f)); if (hunted) q += back * 300f;
        for (int k = 0; k < 6 && Flat(q, goal) < 0.8f * max && threats.Any(g => Flat(g, q) < 700f); k++) q += back * 100f;
        if (!hunted && Flat(p, q) < 220f) return ("waits", default);
        return ("goes", q);
    }
    internal static int Run(string file)
    {
        int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
        // a. every number 0: the same order as before, in every case
        var r = new Random(956); float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo); int diff = 0, goes = 0, waits = 0; const int Cases = 2000000;
        for (int i = 0; i < Cases; i++)
        {
            int u = 1000000 + r.Next(500); V goal = new(R(0, 9000), R(0, 9000)), spawn = r.Next(50) == 0 ? goal : new(R(0, 9000), R(0, 9000)); float max = R(900, 4500), now = R(0, 3000), fired = r.Next(3) == 0 ? -99f : now - R(0, 60), moved = r.Next(3) == 0 ? -99f : now - R(0, 90); bool busy = r.Next(4) == 0, launcher = r.Next(2) == 0, mortar = r.Next(4) == 0;
            V p = r.Next(2) == 0 ? new(R(0, 9000), R(0, 9000)) : goal + new V(R(-max, max), R(-max, max)); var foes = Enumerable.Range(0, r.Next(6)).Select(_ => r.Next(3) == 0 ? p + new V(R(-900, 900), R(-900, 900)) : new V(R(0, 9000), R(0, 9000))).ToList(); var (what, to) = Old(u, now, p, goal, spawn, max, busy, foes, fired, moved);
            bool on = mortar && r.Next(2) == 0;   // a mortar keeps the old rule also with the numbers on
            var m = AiGuns.Move(new() { Unit = u, Now = now, X = p.x, Z = p.z, GoalX = goal.x, GoalZ = goal.z, HomeX = spawn.x, HomeZ = spawn.z, Max = max, Fired = fired, Moved = moved, Busy = busy, Launcher = launcher, Mortar = mortar, Shown = true, Hot = true, Fresh = r.Next(2) == 0, Missions = r.Next(5), Foes = foes.Select(f => (f.x, f.z)).ToList(), Others = new() { (p.x + 50f, p.z) }, Apart = on ? 300f : 0f, Salvos = on ? 1 : 0, Howitzer = on ? 3 : 0 });
            string got = m == null ? "" : m.Value.why == AiGuns.Stays ? "waits" : "goes"; if (got != what || what == "goes" && (MathF.Abs(m!.Value.x - to.x) > 0.01f || MathF.Abs(m.Value.z - to.z) > 0.01f)) diff++; goes += what == "goes" ? 1 : 0; waits += what == "waits" ? 1 : 0;
        }
        Check($"every number 0: the order is that of 1ae042dc8 ({diff} of {Cases} differ)", diff == 0); Check("   and the cases are mixed", goes > Cases / 10 && waits > 100); Console.WriteLine($"  {Cases} cases, {goes} orders, {waits} put off");
        foreach (var t in new[] { Tune.GunApart, Tune.GunSalvos, Tune.GunMissions, Tune.GunDump }) Check(t.Name + " is 0 when nobody sends it", t.Today == 0f && t.Value == 0f); Check("only the general's team has the rule", AiRules.GunsApart.On(true) && !AiRules.GunsApart.On(false));
        // b. the place. The zone at 0,0, our spawn at 0,6000, range 2000
        AiGuns.Look L(float x = 0, float z = 1400, float now = 1000, float fired = -99, float moved = -99, int missions = 0, bool fresh = true, bool shown = false, bool launcher = true, bool hot = false, float apart = 300, int salvos = 1, int howitzer = 3, (float, float)[]? others = null, (float, float)[]? foes = null, bool busy = false, float max = 2000, float min = 200, (float, float)[]? targets = null, (float, float)[]? leaving = null, float home = 6000) => new()
            { Unit = 1000001, Now = now, X = x, Z = z, HomeZ = home, Min = min, Max = max, Targets = (targets ?? new (float, float)[0]).ToList(), Leaving = (leaving ?? new (float, float)[0]).ToList(), Fired = fired, Moved = moved, Missions = missions, Fresh = fresh, Shown = shown, Launcher = launcher, Hot = hot, Apart = apart, Salvos = salvos, Howitzer = howitzer, Others = (others ?? new (float, float)[0]).ToList(), Foes = (foes ?? new (float, float)[0]).ToList(), Busy = busy };
        float D(float x, float z, (float x, float z) q) => MathF.Sqrt((x - q.x) * (x - q.x) + (z - q.z) * (z - q.z)); (float x, float z, string why) G(AiGuns.Look l) => AiGuns.Move(l) ?? (0, 0, "none");
        Check("alone in its place: it stays", AiGuns.Move(L()) == null); var g = G(L(others: new[] { (100f, 1400f) })); Check("another gun 200 m beside it: it goes, 600 m away from it", g.why == "another gun is near" && D(g.x, g.z, (100, 1400)) >= 300f);
        Check("   and no further than it must", D(g.x, g.z, (0, 1400)) < 420f); Check("600 m is enough", AiGuns.Move(L(others: new[] { (300f, 1400f) })) == null); g = G(L(z: 5000, others: new[] { (0f, 1800f), (-320f, 1700f), (320f, 1700f) })); Check("out of reach: it comes, apart from every one", g.why == "to its zone" && new[] { (0f, 1800f), (-320f, 1700f), (320f, 1700f) }.All(o => D(g.x, g.z, o) >= 300f) && D(g.x, g.z, (0, 0)) is > 600f and < 1900f);
        var many = new List<(float, float)>(); for (float x = -2400; x <= 2400; x += 380) for (float z = -400; z <= 2400; z += 380) many.Add((x, z)); g = G(L(z: 5000, others: many.ToArray())); Check("no place at 600 m: one at 400 m", g.why == "to its zone" && many.Min(o => D(g.x, g.z, o)) is >= 200f and < 300f);
        many.Clear(); for (float x = -2400; x <= 2400; x += 180) for (float z = -400; z <= 2400; z += 180) many.Add((x, z)); Check("none at 400 m: one at 200 m", G(L(z: 5000, others: many.ToArray())) is { why: "to its zone" } w && many.Min(o => D(w.x, w.z, o)) is >= 100f and < 200f);
        many.Clear(); for (float x = -2400; x <= 2400; x += 100) for (float z = -400; z <= 2400; z += 100) many.Add((x, z)); Check("none at all, in its place: it stays", AiGuns.Move(L(others: many.ToArray())) == null); Check("none at all, out of reach: it stays, never two at one point", AiGuns.Move(L(z: 5000, others: many.ToArray())) == null);
        // the shortest range (TARS #920): 850 to 2,900, our spawn 950 from the zone
        g = G(L(z: 900, home: 950, min: 850, max: 2900, fired: 970, missions: 1, shown: true)); Check("it has fired: no place nearer than its shortest range", g.why == "it has fired" && D(g.x, g.z, (0, 0)) >= 910f); g = G(L(z: 860, home: 880, min: 850, max: 2900, fired: 970, missions: 1, shown: true)); Check("our spawn nearer to the zone than its shortest range and 60: it goes out behind the spawn (TARS #923)", g.why == "it has fired" && D(g.x, g.z, (0, 0)) is >= 910f and < 1000f);
        g = G(L(z: 525, home: 525, min: 850, max: 2900, targets: new[] { (0f, 0f) })); Check("   the launcher of TARS #923, 1,050 m from its zone: it goes to where it can fire", g.why == "to its zone" && D(g.x, g.z, (0, 0)) is >= 910f and < 1000f);
        Check("it stands too near: it goes out", G(L(z: 700, min: 850, max: 2900)) is { why: "to its zone" } w2 && D(w2.x, w2.z, (0, 0)) >= 910f); Check("a target too near is none", G(L(z: 3000, min: 850, targets: new[] { (0f, 3300f) })).why == "to its zone"); Check("one in range is: it stays", AiGuns.Move(L(z: 3000, min: 850, targets: new[] { (0f, 4000f) })) == null);
        g = G(L(z: 1800, fired: 970, missions: 1, shown: true, targets: new[] { (0f, 3600f) })); Check("it goes only to where it still has a target", g.why == "none" || D(g.x, g.z, (0, 3600)) is >= 200f and < 1900f); g = G(L(z: 5000, leaving: new[] { (0f, 1800f) })); Check("a place a gun has not left yet is taken", g.why == "to its zone" && D(g.x, g.z, (0, 1800)) >= 300f);
        Check("no more room anywhere: no order", AiGuns.Move(L(others: new[] { (0f, 1700f), (0f, 1100f), (300f, 1400f), (-300f, 1400f), (600f, 1700f), (-600f, 1700f), (600f, 1100f), (-600f, 1100f), (900f, 1400f), (-900f, 1400f) })) is not { } e2 || D(e2.x, e2.z, (0, 1400)) >= 60f);
        g = G(L(foes: new[] { (0f, 1000f) })); Check("an enemy within 1,400 m: it goes to a place away from him", g.why == "an enemy is near" && D(g.x, g.z, (0, 1000)) >= 700f); Check("the sea is no place", G(new AiGuns.Look { Unit = 1, Now = 1000, Z = 5000, HomeZ = 6000, Max = 2000, Apart = 300, Fresh = true, Ground = (x, z) => x < -300 }) is { why: "to its zone", x: < -300 });
        // c. after firing
        Check("a launcher has fired, he has shown no artillery: it stays", AiGuns.Move(L(fired: 970, missions: 1)) == null); g = G(L(fired: 970, missions: 1, shown: true)); Check("he has: it goes, 400 m at least", g.why == "it has fired" && D(g.x, g.z, (0, 1400)) is >= 200f and < 420f);
        Check("its own old place is no other gun", G(L(fired: 970, missions: 1, shown: true, others: new[] { (0f, 1800f) })).why == "it has fired"); Check("gun_salvos 0: never", AiGuns.Move(L(fired: 970, missions: 5, shown: true, salvos: 0)) == null); Check("a howitzer after one and two: it stays", AiGuns.Move(L(fired: 970, missions: 2, shown: true, launcher: false)) == null);
        Check("after three it goes", G(L(fired: 970, missions: 3, shown: true, launcher: false)).why == "it has fired"); Check("gun_missions 0: never", AiGuns.Move(L(fired: 970, missions: 9, shown: true, launcher: false, howitzer: 0)) == null); Check("hot: a howitzer goes after one", G(L(fired: 970, missions: 1, launcher: false, hot: true)).why == "a gun near it was hit");
        Check("hot with gun_apart 0: it stays", AiGuns.Move(L(fired: 970, missions: 1, launcher: false, hot: true, apart: 0)) == null); Check("hot, but it has not fired here: it stays", AiGuns.Move(L(hot: true)) == null);
        // match g66: it must still fire
        Check("sent here and not fired yet: it stays, whoever is near", AiGuns.Move(L(moved: 900, fresh: false, others: new[] { (50f, 1400f) }, hot: true, shown: true)) == null); Check("a mission runs: nobody moves it", AiGuns.Move(L(fired: 976, missions: 3, shown: true, hot: true)) == null); Check("59 s after the last move: no second one", AiGuns.Move(L(fired: 970, moved: 941, fresh: false, missions: 1, shown: true)) == null);
        Check("60 s: it goes", G(L(fired: 970, moved: 940, fresh: false, missions: 1, shown: true)).why == "it has fired"); Check("out of reach, 59 s after the last move: it waits", AiGuns.Move(L(z: 5000, moved: 941, fresh: false)) == null); Check("an enemy is near: after 40 s", G(L(moved: 960, fresh: false, foes: new[] { (0f, 1000f) })).why == "an enemy is near" && AiGuns.Move(L(moved: 961, fresh: false, foes: new[] { (0f, 1000f) })) == null);
        // d. dumps
        var dumps = new List<(float x, float z)> { (0, 0), (250, 0), (2000, 0) }; Check("a gun at a dump: this one and the one 500 m beside it are taken", AiGuns.Free(dumps, d => d, new() { (40, 0) }).SequenceEqual(new[] { (2000f, 0f) })); Check("no gun: all", AiGuns.Free(dumps, d => d, new()).Count == 3); Check("a free dump: it leaves at 50 %", AiGuns.Leaves(50, false, 0)); Check("all taken: it fires on", !AiGuns.Leaves(16, true, 89)); Check("   90 s at most", AiGuns.Leaves(50, true, 90)); Check("15 %: it goes anyway", AiGuns.Leaves(15, true, 0)); Check("20 % of all and no shell: it goes", AiGuns.Leaves(AiGuns.Lower(20, 0), true, 0) && AiGuns.Lower(20, -1) == 20f);
        // gun_back and watch_stands (V970). With both 0 the trip is the one of 69b853560: reverse for an enemy under 1,200, arrived within 150 whatever it does
        Check("gun_back 0: 1,200 as every vehicle; 700; -1: never", AiGuns.BackWithin(0) == 1200f && AiGuns.BackWithin(700) == 700f && AiGuns.BackWithin(-1) == 0f); int odd = 0;
        for (int i = 0; i < 200000; i++) { float far = R(0, 400), m = r.Next(4) == 0 ? -1f : R(0, 30); if (AiGuns.Arrived(false, far, m) != (far < 150f)) odd++; } Check("watch_stands 0: arrived as before in 200,000 cases", odd == 0);
        Check("watch_stands 1: in reverse beside its dump it has not arrived", !AiGuns.Arrived(true, 20, 11)); Check("   a squad that walks the last 200 m neither", !AiGuns.Arrived(true, 100, 5)); Check("   it stands: arrived", AiGuns.Arrived(true, 97, 0)); Check("   it stands too far away: no", !AiGuns.Arrived(true, 151, 0)); Check("   the first look says nothing", !AiGuns.Arrived(true, 20, -1));
        foreach (var t in new[] { Tune.GunBack, Tune.WatchStands }) Check(t.Name + " is 0 when nobody sends it", t.Today == 0f && t.Value == 0f); Check("gun_back takes -1", Tune.GunBack.Lo == -1f); Check("watch_stands: only the general's team", AiRules.WatchStands.On(true) && !AiRules.WatchStands.On(false));
        // an enemy near and every place of the arc too near to one: the old place, and it says why, so that it gets no fire order on the way (GunLeaves)
        var all = new List<(float, float)>(); for (int k = -75; k <= 75; k += 25) foreach (float far in new[] { 700f, 1200f, 1700f }) all.Add((far * MathF.Sin(k * MathF.PI / 180f), far * MathF.Cos(k * MathF.PI / 180f)));
        var ran = AiGuns.Move(new AiGuns.Look { Unit = 1, Now = 500, X = 0, Z = 1000, GoalX = 0, GoalZ = 0, HomeX = 0, HomeZ = 3000, Min = 200, Max = 2000, Apart = 300, Howitzer = 4, Foes = all }); Check("runs from an enemy to the old place, with its reason", ran is { why: "an enemy is near" });
        // e. the book
        var b = new GunBook(); var e = b.Of(1, true); b.Seen(e, 100, 0, 0, false, false, 100); Check("bought: at the spawn", e.Where == "spawn"); float dt = b.Seen(e, 105, 90, 0, false, false, 190); Check("on the road", dt == 5f && e.Where == "road"); b.Seen(e, 110, 95, 0, false, false, 195); b.Ordered(1, 112, 100); b.Read(1, 90); b.Seen(e, 115, 95, 0, false, false, 2000); Check("at its place, one mission", e is { Where: "place", Missions: 1, First: 112 });
        b.Read(1, 80); b.Seen(e, 120, 95, 0, false, false, 2000); Check("the same shot is one mission", e.Missions == 1); b.Ordered(1, 150, 80); b.Read(1, 70); b.Seen(e, 160, 95, 0, false, false, 2000); Check("two", e is { Missions: 2, First: 112 }); b.Seen(e, 165, 95, 0, true, false, 2000); Check("on a trip", e is { Where: "road", Missions: 0 }); b.Seen(e, 170, 95, 0, true, true, 2000); Check("at a dump", e.Where == "dump");
        foreach (var (u, x) in new[] { (2, 300f), (3, 500f), (4, 5000f) }) b.Seen(b.Of(u, false), 170, x, 0, false, false, 2000); Check("the first one lost: alone so far", b.Lost(1, 200) == 0); Check("the second one near it: two together", b.Lost(2, 215) == 2); Check("the third: one more", b.Lost(3, 216) == 1); Check("far away: alone", b.Lost(4, 217) == 0); Check("lost once", b.Lost(4, 218) == 0);
        b.Seen(b.Of(5, false), 300, 500, 0, false, false, 2000); Check("21 s and more later: alone", b.Lost(5, 237) == 0);
        // f. by the order of what happened, not by times (TARS #927, Virgil V1035)
        GunBook.Entry New(out GunBook k) { k = new GunBook(); var x = k.Of(1, false); k.Seen(x, 100, 0, 0, false, false, 2000); return x; } void At(GunBook k, GunBook.Entry x, float t, float pct) { k.Read(1, pct); k.Seen(x, t, 0, 0, false, false, 2000); }
        e = New(out b); b.Ordered(1, 110, 100); b.Sent(1); At(b, e, 116, 90); Check("fire order, then sent, same second: of the old place", b.Since(1) == 0 && e.Missions == 1);
        e = New(out b); b.Sent(1); b.Ordered(1, 110, 100); At(b, e, 116, 90); Check("sent, then a fire order, same second: of the new place", b.Since(1) == 1);
        e = New(out b); b.Ordered(1, 101, 100); b.Ordered(1, 104, 91); At(b, e, 106, 82); Check("two shells between two looks: two missions", e.Missions == 2); b.Ordered(1, 110, 82); b.Ordered(1, 140, 82); At(b, e, 142, 82); Check("a silent order replaced by the next: none", e.Missions == 2);
        e = New(out b); b.Ordered(1, 101, 100); b.Read(1, 90); b.Sent(1); b.Seen(e, 106, 0, 0, false, false, 2000); Check("its shell fell before it was sent, seen after it: of the old place", b.Since(1) == 0);
        b = new GunBook(); b.Ordered(1, 98, 100); b.Read(1, 90); e = b.Of(1, false); b.Seen(e, 100, 0, 0, false, false, 2000); Check("an order before the first look counts", e.Missions == 1);
        e = New(out b); b.Ordered(1, 101, 50); At(b, e, 106, 60); At(b, e, 112, 52); Check("loaded while it aims: the shell is still seen", e.Missions == 1);
        // g. what it fired since it was sent does not hang on its movement (TARS #931, Virgil V1051)
        e = New(out b); b.Sent(1); b.Seen(e, 142, 180, 0, false, false, 2000); b.Ordered(1, 142, 66); b.Read(1, 33); b.Seen(e, 154, 210, 0, false, false, 2000); Check("its first shot from the new place while it still rolls and one look is missing: counted", b.Since(1) == 1 && e.Where == "road"); b.Ordered(1, 172, 33); At(b, e, 180, 0); Check("   and the second", b.Since(1) == 2);
        b.Seen(e, 190, 0, 0, true, false, 2000); Check("on a trip: none", b.Since(1) == 0); b.Ordered(1, 300, 100); b.Read(1, 90); b.Sent(1); Check("sent: none", b.Since(1) == 0); b.Ordered(1, 340, 90); b.Read(1, 80); b.Forget(_ => false); Check("ours no more: nothing is kept", b.Since(1) == 0 && b.Open(1) == null); b.Ordered(1, 350, 80); b.Read(1, 70); b.Lost(1, 360); Check("lost: none", b.Since(1) == 0);
        if (file != "") Play(file);
        Console.WriteLine($"guns: {n - bad} of {n} passed"); return bad == 0 ? 0 : 1;
    }
    // recorded matches: M id | G unit launcher range shortest | then for each 5 s: T t ; E x,z ... ; U unit away x z goalx goalz homex homez busy. The guns drive and fire here, by the rule of before and by the new one
    static void Play(string file)
    {
        foreach (var quiet in new[] { false, true }) foreach (var (name, apart, salvos, missions, shown) in new[] { ("as before", 0f, 0, 0, false), ("600 m apart", 300f, 0, 0, false), ("600 m, 1 and 3, shown from the start", 300f, 1, 3, true), ("600 m, 1 and 4, shown from the start", 300f, 1, 4, true), ("600 m, 1 and 6, shown from the start", 300f, 1, 6, true), ("600 m, 2 and 6, shown from the start", 300f, 2, 6, true), ("600 m, 1 and 0, shown from the start", 300f, 1, 0, true) })
        {
            var pos = new Dictionary<int, V>(); var to = new Dictionary<int, V>(); var still = new Dictionary<int, float>(); var fired = new Dictionary<int, float>(); var moved = new Dictionary<int, float>(); var count = new Dictionary<int, int>(); var info = new Dictionary<int, (bool l, float max, float min)>(); var silent = new Random(979); var foes = new List<(float, float)>(); float t = 0;
            long looks = 0, near = 0, none = 0; var can = new Dictionary<bool, long>(); var all = new Dictionary<bool, long>(); var shots = new Dictionary<bool, long>(); var ways = new List<float>(); var units = new List<(int u, bool away, V at, V goal, V home, bool busy)>();
            void Tick()
            {
                if (units.Count == 0) return;
                foreach (var x in units)
                {
                    if (!pos.ContainsKey(x.u)) { pos[x.u] = x.at; still[x.u] = t; }
                    if (x.away) { pos[x.u] = x.at; to.Remove(x.u); count[x.u] = 0; still[x.u] = t; moved.Remove(x.u); continue; }
                    if (to.TryGetValue(x.u, out var q) && Flat(q, pos[x.u]) > 1f) { float d = Flat(q, pos[x.u]), s = 85f; pos[x.u] = d <= s ? q : pos[x.u] + (q - pos[x.u]) * (s / d); still[x.u] = t; count[x.u] = 0; }
                }
                foreach (var x in units.Where(x => !x.away))
                {
                    var (l, max, min) = info[x.u]; var p = pos[x.u]; bool stands = !to.TryGetValue(x.u, out var q) || Flat(q, p) <= 1f; float d = Flat(p, x.goal); all[l] = all.GetValueOrDefault(l) + 1;
                    bool ready = stands && t - still[x.u] >= (l ? 21f : 14f) && d < 0.97f * max && d >= min; if (ready) can[l] = can.GetValueOrDefault(l) + 1; if (ready && t - fired.GetValueOrDefault(x.u, -99f) >= (l ? 42f : 26f)) { fired[x.u] = t; if (!quiet || silent.Next(9) != 0) { count[x.u] = count.GetValueOrDefault(x.u) + 1; shots[l] = shots.GetValueOrDefault(l) + 1; } }
                    var others = units.Where(o => o.u != x.u).Select(o => o.away ? o.at : to.TryGetValue(o.u, out var g) ? g : pos[o.u]).ToList(); if (stands && units.Count(o => !o.away) > 1) { looks++; if (units.Any(o => o.u != x.u && !o.away && Flat(pos[o.u], p) < 200f)) near++; }
                    var k = new AiGuns.Look { Unit = x.u, Now = t, X = p.x, Z = p.z, GoalX = x.goal.x, GoalZ = x.goal.z, HomeX = x.home.x, HomeZ = x.home.z, Min = min, Max = max, Fired = fired.GetValueOrDefault(x.u, -99f), Moved = moved.GetValueOrDefault(x.u, -99f), Busy = false, Launcher = l, Shown = shown, Fresh = !to.ContainsKey(x.u), Missions = count.GetValueOrDefault(x.u), Foes = foes, Others = others.Select(o => (o.x, o.z)).ToList(), Leaving = units.Where(o => o.u != x.u && (o.away || to.ContainsKey(o.u))).Select(o => (pos[o.u].x, pos[o.u].z)).ToList(), Apart = apart, Salvos = salvos, Howitzer = missions };
                    if (apart > 0f && others.Any(o => Flat(o, p) < apart) && stands) if (AiGuns.Best(k, 0f) == null) none++;
                    if (AiGuns.Move(k) is { } m) { moved[x.u] = t; if (m.why != AiGuns.Stays) { to[x.u] = new(m.x, m.z); ways.Add(2f * D2(m, p)); } }
                }
            }
            foreach (var line in File.ReadLines(file))
            {
                var a = line.Split(' '); float F(int i) => float.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture);
                if (a[0] == "M") { Tick(); units.Clear(); pos.Clear(); to.Clear(); still.Clear(); fired.Clear(); moved.Clear(); count.Clear(); info.Clear(); foes = new(); }
                else if (a[0] == "G") info[int.Parse(a[1])] = (a[2] == "1", F(3), a.Length > 4 ? F(4) : 0f); else if (a[0] == "T") { Tick(); units.Clear(); t = F(1); } else if (a[0] == "E") { foes = new(); for (int i = 1; i + 1 < a.Length; i += 2) foes.Add((F(i), F(i + 1))); }
                else if (a[0] == "U") units.Add((int.Parse(a[1]), a[2] == "1", new(F(3), F(4)), new(F(5), F(6)), new(F(7), F(8)), false));
            }
            Tick(); ways.Sort(); string P(long x, long y) => y == 0 ? "-" : $"{100.0 * x / y:0.0} %"; Console.WriteLine($"  {name}{(quiet ? ", one order in nine fires nothing" : "")}: another gun within 400 m {P(near, looks)} of {looks} looks | can fire: launcher {P(can.GetValueOrDefault(true), all.GetValueOrDefault(true))}, howitzer {P(can.GetValueOrDefault(false), all.GetValueOrDefault(false))} of the time it is not away | missions: {shots.GetValueOrDefault(true)}, {shots.GetValueOrDefault(false)} | orders {ways.Count}, way {(ways.Count == 0 ? 0 : ways[ways.Count / 2]):0} m | too near and no free place {P(none, looks)} of the looks");
        }
    }
    static float D2((float x, float z, string) m, V p) => MathF.Sqrt((m.x - p.x) * (m.x - p.x) + (m.z - p.z) * (m.z - p.z));
}
