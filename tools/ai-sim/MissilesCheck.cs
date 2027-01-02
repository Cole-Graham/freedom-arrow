// "missiles": what an enemy missile squad is worth to guns and mortars (AiMissiles.cs; Virgil V1088 D). The first part is the proof that 0 changes nothing: 200,000 random fields against the old lines, written down here as they were
using FreedomArrow;
static class MissilesCheck
{
    static float D(AiMissiles.Foe a, AiMissiles.Foe b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    internal static int Run()
    {
        int bad = 0, n = 0; void Is(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } } var rng = new Random(1088);
        int off = 0, more = 0; for (int k = 0; k < 200000; k++)
        {
            var l = new List<AiMissiles.Foe>(); int c = rng.Next(0, 14); for (int i = 0; i < c; i++) { bool sq = rng.Next(3) > 0; l.Add(new AiMissiles.Foe { X = rng.Next(0, 900), Z = rng.Next(0, 900), Cost = rng.Next(2, 30) * 5, Squad = sq, Missiles = sq && rng.Next(3) == 0, Reach = rng.Next(0, 3) * 450f }); }
            var cars = Enumerable.Range(0, rng.Next(0, 4)).Select(_ => ((float)rng.Next(0, 1800), (float)rng.Next(0, 1800))).ToList(); var foot = l.Where(e => e.Squad).ToList(); float f = rng.Next(2);   // 0 and 1 are both off
            var oldM = foot.Select(e => (e.X, e.Z, w: (int)foot.Where(o => D(o, e) < 80f).Sum(o => o.Cost))).OrderByDescending(x => x.w).ToList(); var newM = AiMissiles.Mortar(foot, cars, f).Select(s => (s.X, s.Z, w: (int)s.Worth)).ToList();
            var oldG = l.Select(e => (e.X, e.Z, w: (int)l.Where(o => D(o, e) < 200f).Sum(o => o.Cost))).Where(x => x.w >= 150).OrderByDescending(x => x.w).Take(6).ToList(); var newG = AiMissiles.Guns(l, f).Select(s => (s.X, s.Z, w: (int)s.Worth)).ToList();
            if (!oldM.SequenceEqual(newM) || !oldG.SequenceEqual(newG)) off++; if (AiMissiles.Guns(l, 3f).Count < oldG.Count) more++;
        }
        Is("0 and 1: the same places in the same order as before, 200,000 fields", off == 0); Is("3: never fewer places for the guns", more == 0);
        AiMissiles.Foe F(float x, float z, float cost, bool missiles = false, float reach = 0f) => new() { X = x, Z = z, Cost = cost, Squad = true, Missiles = missiles, Reach = reach }; var car = new List<(float, float)> { (800f, 0f) };
        // match 41506fde: one squad of 65 with a reach of 900 (1,800 m), a dearer line squad elsewhere
        var two = new List<AiMissiles.Foe> { F(2000f, 0f, 120f), F(0f, 0f, 65f, true, 900f) };
        Is("today the dearer squad comes first", AiMissiles.Mortar(two, car, 0f)[0].X == 2000f); var m = AiMissiles.Mortar(two, car, 3f); Is("with 3 the missile squad that reaches our vehicle comes first", m[0].X == 0f && m[0].First && m[0].Worth == 195f);
        Is("its missile does not reach a vehicle of ours: by its worth only", !AiMissiles.Mortar(two, new() { (901f, 0f) }, 1.5f)[0].First && AiMissiles.Mortar(two, new() { (901f, 0f) }, 1.5f)[0].X == 2000f);
        Is("a reach that is not read counts as 750", AiMissiles.Mortar(new() { F(0f, 0f, 65f, true) }, new() { (749f, 0f) }, 3f)[0].First && !AiMissiles.Mortar(new() { F(0f, 0f, 65f, true) }, new() { (750f, 0f) }, 3f)[0].First);
        Is("no vehicle of ours at all: none first", !AiMissiles.Mortar(two, new(), 3f).Exists(s => s.First));
        Is("the guns take no single squad today", AiMissiles.Guns(new() { F(0f, 0f, 65f, true, 900f) }, 0f).Count == 0); Is("with 3 they do", AiMissiles.Guns(new() { F(0f, 0f, 65f, true, 900f) }, 3f) is { Count: 1 } g && g[0].Worth == 195f); Is("not with 2 (130)", AiMissiles.Guns(new() { F(0f, 0f, 65f, true, 900f) }, 2f).Count == 0);
        Is("a squad with rockets only counts once", AiMissiles.Guns(new() { F(0f, 0f, 65f) }, 3f).Count == 0);
        Is("missile_worth is 0 when nobody sends it", Tune.MissileWorth.Today == 0f && Tune.MissileWorth.Value == 0f); Is("only the general's team", AiRules.MissileWorth.On(true) && !AiRules.MissileWorth.On(false));
        // the answer
        AiMissiles.Look L(bool cloud = false, bool car = false, bool near = false, bool same = false, float ss = 999f, float sh = 999f, string s = "", string h = "") => new() { Cloud = cloud, CarInReach = car, OursNear = near, SameTube = same, SinceSmoke = ss, SinceShells = sh, Every = 25f, SmokeWhy = s, ShellsWhy = h }; string A(AiMissiles.Look l) { var (s, h, _, _) = AiMissiles.Answer(l); return (s ? "smoke" : "") + (s && h ? "+" : "") + (h ? "shells" : ""); }
        Is("two tubes: both", A(L()) == "smoke+shells"); Is("one tube, a vehicle of ours in its reach: smoke", A(L(same: true, car: true)) == "smoke"); Is("one tube, none in its reach: shells", A(L(same: true)) == "shells");
        Is("a cloud stands: shells only", A(L(cloud: true)) == "shells"); Is("a cloud stands, one tube, a vehicle in reach: shells all the same", A(L(cloud: true, same: true, car: true)) == "shells"); Is("ours are near: smoke only", A(L(near: true)) == "smoke"); Is("ours are near, one tube: smoke", A(L(near: true, same: true)) == "smoke");
        Is("no smoke in reach: shells", A(L(s: "range")) == "shells"); Is("nothing loaded: nothing, with both reasons", AiMissiles.Answer(L(s: "reloading", h: "range")) == (false, false, "reloading", "range")); Is("done 24 s ago: not yet", A(L(ss: 24f, sh: 24f)) == ""); Is("after 25 s again", A(L(ss: 25f, sh: 25f)) == "smoke+shells");
        // the book: match 41506fde, one squad at one place, its first three missiles at 184, 198 and 209
        var book = new LaunchBook(); var none = new List<(float x, float z)>(); (float, float)? at = (100f, 100f); void Pass(float now, float seen = 10f, float guess = 120f, List<(float x, float z)> eyes = null) => book.Pass(now, seen, guess, _ => at, eyes ?? none);
        var e1 = book.Fired(7, 100f, 100f, 900f, 65f, 70, 1221, 184f); Is("seen at once", LaunchBook.Sight(e1, 10f, 184f) && !LaunchBook.Guess(e1, 10f, 120f, 184f)); at = (110f, 100f); Pass(190f); Is("6 s later at its new place", e1.X == 110f && e1.Seen == 190f); at = (300f, 300f); Pass(195f); Is("after 10 s its place is no longer followed", e1.X == 110f && e1.Seen == 190f);
        Is("then a guess, and its last place ages like a sighting", LaunchBook.Guess(e1, 10f, 120f, 195f) && LaunchBook.Sight(e1, 10f, 264f) && !LaunchBook.Sight(e1, 10f, 265f)); Is("the guess is rounded", LaunchBook.Round(e1) == (100f, 100f));
        book.Fired(7, 112f, 100f, 900f, 65f, 70, 1221, 198f); book.Killed(7); Is("a second missile from there: the same entry", book.Of(7) == e1 && e1.Missiles == 2 && e1.Kills == 1 && e1.First == 184f); var e2 = book.Fired(7, 300f, 300f, 900f, 65f, 70, 1221, 400f); Is("from another place: a new one", book.Of(7) == e2 && e2.Missiles == 1 && e2.Kills == 0);
        Pass(520f); Is("120 s after the last missile still a guess", book.Count == 1 && LaunchBook.Guess(e2, 10f, 120f, 520f)); Pass(521f); Is("after that gone", book.Count == 0);
        book.Fired(8, 0f, 0f, 900f, 65f, 80, 1221, 600f); at = null; Pass(605f); Is("dead while it is followed: gone", book.Count == 0); book.Fired(8, 0f, 0f, 900f, 65f, 80, 1221, 600f); at = (0f, 0f); var eyes = new List<(float x, float z)> { (100f, 0f) }; Pass(611f, eyes: eyes); Pass(616f, eyes: eyes); Is("one of ours there for 5 s: still there", book.Count == 1); Pass(618f, eyes: eyes); Is("for 7 s: nobody there, gone", book.Count == 0);
        book.Fired(9, 0f, 0f, 900f, 65f, 90, 1221, 700f); var e9 = book.Of(9); Is("numbers at 0: neither seen nor a guess", !LaunchBook.Sight(e9, 0f, 700f) && !LaunchBook.Guess(e9, 0f, 0f, 701f)); book.Gone(9); Is("killed by us: gone", book.Count == 0);
        // his picture: a squad seen by its missile only stays one that nobody sees
        var mem = new EnemyMemory(); mem.See(1, 2, "AT infantry", 65, 0f, 0f, 10f, true); mem.KilledUs(1, "AT infantry", 12f); Is("killed by a squad known by its missile: still unseen", mem.Picture(new(), 12f, 1, 0f).Unseen()?["AT infantry"] == 1); mem.See(2, 2, "AT infantry", 65, 0f, 0f, 20f); mem.KilledUs(2, "AT infantry", 22f); Is("killed by one that was seen: not", mem.Picture(new(), 22f, 1, 0f).Unseen()["AT infantry"] == 1);
        Is("launch_seen, guess_for and atgm_answer are 0 when nobody sends them", Tune.LaunchSeen.Value == 0f && Tune.GuessFor.Value == 0f && Tune.AtgmAnswer.Value == 0f); Is("only the general's team, both", AiRules.LaunchSeen.On(true) && !AiRules.LaunchSeen.On(false) && AiRules.AtgmAnswer.On(true) && !AiRules.AtgmAnswer.On(false));
        Console.WriteLine($"missiles: {n - bad} of {n} passed"); return bad == 0 ? 0 : 1;
    }
}
