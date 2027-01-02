// The general's picture of the enemy (AiPicture.cs, AiClass.cs) over data of real matches: no battle is played here.
// ai-sim TABLES_DIR SPAAG_JSON picture-test: the rules of the memory; exit code 1 when one fails
// ai-sim TABLES_DIR SPAAG_JSON classes: "id class" of every unit, for tools/ai-general/classes.py --check
// ai-sim TABLES_DIR SPAAG_JSON picture AI-TRACK.jsonl [SECOND]: what the new fields say at every 15 s of a recorded match, and how long they are. Who is spotted is not in the track: here an enemy within 700 of a unit of ours counts as seen
using System.Text.Json;
using FreedomArrow;
internal static class PictureCheck
{
    internal static int Classes(IEnumerable<AiUnit> units) { foreach (var u in units.OrderBy(u => u.Id)) Console.WriteLine($"{u.Id} {AiClass.Of(u)}"); return 0; }
    // the rules of the memory, one by one (Virgil's NOTE53, 25 Dec 2026: the two faults of the first version sat where no test could reach)
    // losses FILE: one JSON a line, {"t","group","unit","by","kind","from","seen"} for a loss or {"tell": t}: what the state would say at that second
    internal static int Losses(string file)
    {
        var b = new LossBook(); var o = new System.Text.Json.JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        foreach (var l in File.ReadLines(file)) { var q = System.Text.Json.JsonDocument.Parse(l).RootElement; if (q.TryGetProperty("tell", out var t)) Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { t = t.GetSingle(), lost_to = b.Told(t.GetSingle()) }, o)); else b.Add(q.GetProperty("t").GetSingle(), q.GetProperty("group").GetString(), q.GetProperty("unit").GetString(), q.GetProperty("by").GetString(), q.GetProperty("kind").GetString(), q.GetProperty("from").GetInt32(), q.GetProperty("seen").GetBoolean(), q.GetProperty("cost").GetSingle()); }
        return 0;
    }
    internal static int Test()
    {
        int bad = 0, n = 0; void Is(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } } const int Foot = 2, Car = 4, Heli = 8, Plane = 16;
        // the zones of Bay of Winds, 700 to 900 apart
        var zones = new[] { (5706f, 4307f), (5737f, 2970f), (6067f, 2291f), (6125f, 1378f), (6619f, 3517f), (4994f, 3403f), (7493f, 3348f), (4424f, 2606f), (6877f, 1646f), (5274f, 1725f), (7347f, 2293f), (4577f, 1615f) }.Select((z, i) => new OpsZone { Id = i, X = z.Item1, Z = z.Item2, Radius = 200f }).ToList(); string N(int i) => "ABCDEFGHIJKL"[i].ToString();
        var nobody = new List<(float, float)>(); EnemyMemory M(params (long k, int type, string kind, int cost, float x, float z)[] l) { var m = new EnemyMemory(); foreach (var u in l) m.See(u.k, u.type, u.kind, u.cost, u.x, u.z, 1000f); return m; }
        EnemyPicture At(EnemyMemory m, float after, bool there = true, bool records = true, List<(float, float)> ours = null) { for (float t = 2f; t <= after; t += 2f) m.Pass(1000f + t, _ => there, records, ours ?? nobody); return m.Picture(zones, 1000f + after, 3, 0f); }

        // (a) planes: never a point on the field, gone from the army after 60 s, and still a flight for 5 min
        var m = M((1, Plane, "fighter", 250, 6000, 2300)); var p = At(m, 0f); Is("a plane in sight is in the army", p.Army()?["fighter"][0] == 1); Is("a plane is no point on the field", p.Believed == 0f && p.Known().Count == 0 && p.Total(0f, 1f, 9000f) == 0);
        Is("a plane is in the army for 58 s", At(M((1, Plane, "fighter", 250, 6000, 2300)), 58f).Army() != null); p = At(M((1, Plane, "fighter", 250, 6000, 2300)), 62f); Is("a plane is out of the army after 60 s", p.Army() == null); Is("and still a flight of the last 5 min", p.PlanesSeen()?["fighter"] == 1); Is("a flight is forgotten after 5 min", At(M((1, Plane, "fighter", 250, 6000, 2300)), 304f).PlanesSeen() == null);
        m = new(); for (int i = 0; i < 6; i++) { m.See(i, Plane, "fighter", 250, 6000, 2300, 1000f + 40f * i); m.Pass(1000f + 40f * i, _ => false, true, nobody); } p = m.Picture(zones, 1200f, 3, 0f); Is("six flights in 200 s: two in the army at most, six flights", p.Army()["fighter"][0] <= 2 && p.PlanesSeen()["fighter"] == 6 && p.Believed == 0f);
        Is("a helicopter stays and counts", At(M((1, Heli, "attack helicopter", 100, 6000, 2300)), 200f).Believed == 100f);

        // (b) one unit, one zone: all over the map, the sum of the zones and of those far from all is what is placed
        var rng = new System.Random(7); m = new(); for (int i = 0; i < 3000; i++) m.See(i, i % 2 == 0 ? Foot : Car, i % 2 == 0 ? "line infantry" : "heavy tank", 1 + i % 90, 3000f + 6400f * (float)rng.NextDouble(), 400f + 4600f * (float)rng.NextDouble(), 1000f); p = At(m, 0f); var known = p.Known(); int one = 0, none = 0;
        foreach (var e in known) { int c = zones.Count(z => EnemyPicture.Stands(e.X, e.Z, z, zones)); if (c == 1) one++; else if (c == 0 && zones.All(z => EnemyPicture.D(e.X, e.Z, z.X, z.Z) >= 1000f)) none++; } Is($"every unit at one zone, or at none within 1,000 ({one}+{none} of {known.Count})", one + none == known.Count && known.Count == 3000 && none > 0);
        Is("the zone lines have each of them once", zones.Sum(z => p.SeenNow(z, zones)?.Values.Sum() ?? 0) == one); Is("between two zones, within 450 of both", zones.Count(z => EnemyPicture.Stands((6877f + 6125f) / 2, (1646f + 1378f) / 2 + 1f, z, zones)) == 1);

        {   // seen_stays (Virgil V839, d5)
            var q = M((1, Foot, "line infantry", 100, 5000f, 1000f), (2, Car, "heavy tank", 300, 5000f, 1000f), (3, Foot, "anti-tank team", 80, 5900f, 1000f)); At(q, 60f); int a = q.Hidden(5000f, 1000f, 600f, 300f, 1060f).Count; At(q, 100f); var h = q.Hidden(5000f, 1000f, 600f, 300f, 1100f); Is("hidden: the squad of that place after 75 s, not before, and not the tank", a == 0 && h.Count == 1 && h[0].cost == 100);
            Is("hidden: not longer than the server says", q.Hidden(5000f, 1000f, 600f, 90f, 1100f).Count == 0); q.Died(1, "line infantry", true, 1101f); Is("hidden: dead by our hand: gone", q.Hidden(5000f, 1000f, 600f, 300f, 1101f).Count == 0);
            q = M((1, Foot, "line infantry", 100, 5000f, 1000f)); At(q, 100f, ours: new() { (5050f, 1000f) }); Is("hidden: one of ours stands there and sees nobody: gone", q.Hidden(5000f, 1000f, 600f, 300f, 1100f).Count == 0);
        }
        // (c) coming
        EnemyPicture March(int cost, float speed = 15f, float from = 2291f) { var q = new EnemyMemory(); for (int i = 0; i < 6; i++) q.See(1, Car, "heavy tank", cost, 6067f + 58f * i * speed * 2f / 915f, from - i * speed * 2f, 1000f + 2f * i); return q.Picture(zones, 1010f, 3, 0f); }
        Is("99 points on the way are not told", March(99).Coming(zones[3], zones, N) == null && zones.All(z => March(99).Coming(z, zones, N) == null)); Is("from Charlie toward Delta", March(140, 40f).Coming(zones[3], zones, N) == "140 from C"); Is("who stands is not coming", zones.All(z => March(140, 0f).Coming(z, zones, N) == null)); Is("in the zone is not coming", March(140, 15f, 1530f).Coming(zones[3], zones, N) == null);

        // who is at a zone is not coming to it: no unit is in a zone's known_enemy and in its "coming" (Virgil: g113 told Delta 985 known and 145 coming, the same tanks)
        p = March(140, 15f, 1900f); Is("372 from Delta and driving at it: at Delta, not coming to it", p.Coming(zones[3], zones, N) == null && p.SeenNow(zones[3], zones)?["heavy tank"] == 1 && zones.All(z => p.Coming(z, zones, N) == null));
        int both = 0, told = 0; for (int i = 0; i < 4000; i++)
        {
            float x = 3000f + 6400f * (float)rng.NextDouble(), z0 = 400f + 4600f * (float)rng.NextDouble(), a = 6.2832f * (float)rng.NextDouble(), v = 5f + 30f * (float)rng.NextDouble(); var q = new EnemyMemory();
            for (int s = 0; s < 6; s++) q.See(1, Car, "heavy tank", 140, x + MathF.Cos(a) * v * 2f * s, z0 + MathF.Sin(a) * v * 2f * s, 1000f + 2f * s); p = q.Picture(zones, 1010f, 3, 0f); var u = p.Units.Single();
            foreach (var z in zones) if (p.Coming(z, zones, N) != null) { told++; if (EnemyPicture.Stands(u.X, u.Z, z, zones)) both++; }
        }
        Is($"4,000 tanks driving anywhere: none is at a zone and coming to it ({told} are coming somewhere)", both == 0 && told > 200);

        // ages: squads 5 min at their place and 10 in the list, tanks 2 and 5
        foreach (var (type, kind, place, list) in new[] { (Foot, "line infantry", 300, 600), (Car, "heavy tank", 120, 300), (Car, "long-range SAM", 300, 600), (Car, "recon vehicle", 300, 600), (Heli, "attack helicopter", 30, 300) })
        {
            EnemyPicture After(float t) => At(M((1, type, kind, 80, 6000, 2300)), t); Is($"{kind} has its place for {place} s", After(place - 2).Units.Single().Placed && !After(place + 2).Units.Single().Placed); Is($"{kind} is in the list for {list} s", After(list - 2).Units.Count == 1 && After(list + 2).Units.Count == 0);
        }
        // the empty place: one of ours stands there for more than 6 s and does not see it
        var here = new List<(float, float)> { (6050f, 2300f) }; Is("an empty place does not count", !At(M((1, Foot, "line infantry", 80, 6000, 2300)), 18f, ours: here).Units.Single().Placed); Is("but not at once", At(M((1, Foot, "line infantry", 80, 6000, 2300)), 12f, ours: here).Units.Single().Placed); Is("one of ours 150 away sees too little", At(M((1, Foot, "line infantry", 80, 6000, 2300)), 60f, ours: new() { (6150f, 2300f) }).Units.Single().Placed);
        // who is dead
        (long, int, string, int, float, float) tank = (1, Car, "heavy tank", 160, 6000f, 2300f); m = M(tank); m.Died(1, "heavy tank", true, 1002f); m.Died(1, "heavy tank", true, 1003f); p = At(m, 4f); Is("destroyed by us: gone and counted once", p.Units.Count == 0 && p.Destroyed["heavy tank"] == 1 && p.Army()["heavy tank"].SequenceEqual(new[] { 0, 1, -1 })); m.See(1, Car, "heavy tank", 160, 6000, 2300, 1005f); Is("a wreck is not seen again", m.Count == 0);
        m = M(tank); m.Died(1, "heavy tank", false, 1010f); Is("dead before our eyes, not by us: gone, not counted", m.Count == 0 && At(m, 12f).Destroyed.Count == 0); m = M(tank); m.Died(1, "heavy tank", false, 1060f); Is("dead behind his lines: we cannot know", m.Count == 1); m = new(); m.Died(2, "heavy tank", true, 1000f); Is("destroyed but never spotted: not told", At(m, 2f).Destroyed.Count == 0);
        Is("no death records: gone while we look is destroyed", At(M(tank), 4f, there: false, records: false).Destroyed.GetValueOrDefault("heavy tank") == 1); Is("with records a unit that is gone stays until it is too old", At(M(tank), 4f, there: false).Units.Count == 1);
        // who killed ours without being seen
        {   // what killed what of ours (losses_told, Virgil V1106)
            var b = new LossBook(); Is("no loss: nothing is told", b.Told(100f) == null); b.Add(70f, "8A", "M1A2 Abrams ", "PLA Z-10K", "attack helicopter", 1948, true, 190f); b.Add(74f, "8A", "M1A2 Abrams", "PLA Z-10K", "attack helicopter", 1745, true, 190f); b.Add(75f, "8A", "M2A2 Bradley", "PLA Z-10K", "attack helicopter", 1851, true, 50f); b.Add(80f, "", "Patriot PAC-3", "PLA Catalogue Z-21", "attack helicopter", 1638, true, 210f); b.Add(85f, "8B", "TOW-2A", "PLA HJ-12 Team", "AT infantry", 1500, false, 85f);
            var l = b.Told(90f); Is("one line for each group and killer, newest first", l.Count == 3 && l[0].group == "8B" && l[1].to == "PLA Catalogue Z-21" && l[2].group == "8A"); Is("merged, the farthest shot in hundreds", l[2].lost["M1A2 Abrams"] == 2 && l[2].lost["M2A2 Bradley"] == 1 && l[2].from_m == 1900 && l[2].seconds_ago == 15 && l[2].unseen == null); Is("of a killer nobody saw no distance", l[0].from_m == null && l[0].unseen == true && l[0].kind == "AT infantry"); Is("a unit of no group", l[1].group == null);
            Is("90 s, then it is gone", b.Told(161f).Count == 3 && b.Told(166f).Count == 2 && b.Told(176f) == null); for (int i = 0; i < 20; i++) b.Add(200f + i, "8A", "M113", "Killer " + i, "", 0, true, 10f); Is("eight lines at most, the newest", b.Told(220f).Count == 8 && b.Told(220f)[0].to == "Killer 19"); for (int i = 0; i < 7; i++) b.Add(219f, "9A", "Thing " + i, "Gun", "", 0, true, i == 6 ? 400f : 20f); Is("six names a line, the dearest first", b.Told(220f).First(x => x.to == "Gun").lost is { Count: 6 } six && six.First().Key == "Thing 6"); b.Clear(); Is("a new battle begins empty", b.Told(221f) == null);
        }
        m = M(tank); m.KilledUs(1, "heavy tank", 1005f); m.KilledUs(2, "tube artillery", 1005f); p = At(m, 10f); Is("only the killer nobody saw", p.Unseen().Count == 1 && p.Unseen()["tube artillery"] == 1); Is("for 3 min", At(m, 190f).Unseen() == null);
        Is("the most he can have: 3 players, 5 min at 1.5 x, less 2,000", new EnemyPicture { Players = 3 }.Total(300f, 1.5f, 2000f) == 7000);
        // the long-range SAMs in the way of a strike (tune: strike_needs_sam_down): from the spawn at 9400,1400 to a target at 5300,1700
        m = M((1, Car, "long-range SAM", 200, 4600, 1600), (2, Car, "short-range SAM", 90, 5400, 1700), (3, Car, "long-range SAM", 200, 5300, 4300)); var sams = At(m, 0f).Sams(); Is("only the long-range ones", sams.Count == 2); var way = EnemyPicture.InTheWay(sams, 9400, 1400, 5300, 1700, 1500f, out float near);
        Is("the one behind the target reaches it", way?.X == 4600 && near is > 690f and < 720f); Is("out of its reach", EnemyPicture.InTheWay(sams, 9400, 1400, 5300, 1700, 600f, out _) == null); Is("one beside the way", EnemyPicture.InTheWay(At(M((1, Car, "long-range SAM", 200, 7400, 2600)), 0f).Sams(), 9400, 1400, 5300, 1700, 1500f, out near) != null && near is > 1000f and < 1100f);
        Is("one seen 4 min ago still holds, after 6 min not", At(M((1, Car, "long-range SAM", 200, 4600, 1600)), 240f).Sams().Count == 1 && At(M((1, Car, "long-range SAM", 200, 4600, 1600)), 360f).Sams().Count == 0); m = M((1, Car, "long-range SAM", 200, 4600, 1600)); m.Died(1, "long-range SAM", true, 1001f); Is("a dead one is out of the way", At(m, 0f).Sams().Count == 0);
        Console.WriteLine($"picture-test: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
    }
    internal static int Picture(IAiDb db, string track, int show)
    {
        var memory = new EnemyMemory(); var units = new Dictionary<string, List<(int bot, JsonElement u)>>(); int at = -1; var zones = new List<OpsZone>(); var names = new List<string>(); var sizes = new List<int>(); int looks = 0, coming = 0;
        foreach (var line in File.ReadLines(track))
        {
            JsonElement r; try { r = JsonDocument.Parse(line).RootElement; } catch (JsonException) { continue; }
            if (r.TryGetProperty("units", out var us)) { int t = r.GetProperty("t").GetInt32(); if (t != at) { units.Clear(); at = t; } string side = r.GetProperty("side").GetString()!; if (!units.TryGetValue(side, out var l)) units[side] = l = new(); l.AddRange(us.EnumerateArray().Select(u => (r.GetProperty("bot").GetInt32(), u))); continue; }
            if (!r.TryGetProperty("zones", out var zs)) continue;
            zones = zs.EnumerateArray().Select((z, i) => new OpsZone { Id = i, X = z[1].GetSingle(), Z = z[2].GetSingle(), Radius = 200f }).ToList(); names = zs.EnumerateArray().Select(z => z[0].GetString()!).ToList();
            static float D(float a, float b, float c, float d) => MathF.Sqrt((a - c) * (a - c) + (b - d) * (b - d)); var ours = units.GetValueOrDefault("Alpha", new()).Where(q => q.u[4].GetInt32() != 0).Select(q => (x: q.u[4].GetSingle(), z: q.u[5].GetSingle())).ToList(); var alive = new HashSet<long>();
            foreach (var (bot, u) in units.GetValueOrDefault("Bravo", new()))
            {
                long k = bot * 1000000L + u[0].GetInt32(); alive.Add(k); float x = u[4].GetSingle(), z = u[5].GetSingle(); if (x == 0f || u[6].GetString() == "aboard" || !ours.Any(o => D(o.x, o.z, x, z) < 700f) || db.Get(u[2].GetInt32()) is not { } c) continue; memory.See(k, c.Type, AiClass.Of(c), AiDeck.Price(c), x, z, at);
            }
            memory.Pass(at, alive.Contains, false, ours); if (at % 15 > 4 || at < 60) continue; var p = memory.Picture(zones, at, 3, 0f); var es = p.Known(); string N(int i) => names[i];
            string J(object o) => JsonSerializer.Serialize(o, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
            var lines = zones.Select(z => (z, now: new { known_enemy = (int)es.Where(e => EnemyPicture.Stands(e.X, e.Z, z, zones)).Sum(e => e.Value), enemy_units = p.SeenNow(z, zones), remembered = p.Remembered(z, zones), coming = p.Coming(z, zones, N) }, old: new { known_enemy = 100, enemy_units = p.SeenNow(z, zones) })).ToList();
            sizes.Add(lines.Sum(l => J(l.now).Length - J(l.old).Length) + J(new { enemy_army = p.Army(), planes_seen_5min = p.PlanesSeen() }).Length); looks++; if (lines.Any(l => l.now.coming != null)) coming++;
            if (show >= 0 && Math.Abs(at - show) <= 8) { Console.WriteLine($"t={at} enemy_army {J(p.Army()!)}"); foreach (var l in lines) if (l.now.known_enemy > 0 || l.now.coming != null) Console.WriteLine($"   {N(l.z.Id)}: {J(l.now)}"); }
        }
        sizes.Sort(); Console.WriteLine($"{track}: {looks} looks, {coming} with somebody coming; the new fields are {sizes[sizes.Count / 2]} characters in the median, {sizes[^1]} at most"); return 0;
    }
}
