// The general's orders (AiGeneral.cs, AiOps.cs). ai-sim TABLES_DIR SPAAG_JSON jobs-test | free [-v]: exit code 1 when one fails. picture-test.sh runs both before every test DLL.
//  - Jobs: the general decides (AiGeneral.Free). An order is a job that stands until something happens; he is asked about that group then, and only then (Osama 24 Dec 2026: "Is there a solution to our llm backtracking on itself so often
//    making it not decesive?"). One test for each decision point, on the real code: the same Tick and Plan as in the game
//  - Locks: the way with the switch off ("groups", ", locks" in the flag file of an offline test), where the code refuses and stays with it
//  - Money: his half of the income
// Until 25 Dec 2026 this file sent "groups" with the switch on. The code reads "jobs" there since 24 Dec, so it had tested nothing for a day (found by Virgil)
using System.Text.Json;
using FreedomArrow;
internal static class FreeSim
{
    static int failed, passed; static bool verbose;
    static void Check(string test, bool ok, string what) { if (ok) { passed++; if (verbose) Console.WriteLine($"ok   {test}: {what}"); } else { failed++; Console.WriteLine($"FAIL {test}: {what}"); } }

    // one bot (8) with a group A of five units, one spawn on each side, one zone at home and three in the middle
    sealed class World
    {
        internal float T; internal string Answer = "{}", State = ""; internal Func<string, string> Reply = null; internal readonly List<string> Log = new(), States = new(); internal readonly BotForces Army = new(); internal readonly AiGeneral Gen; internal readonly List<OpsEnemy> Es = new();
        internal readonly List<OpsZone> Zones = new() { new() { Id = 1, X = 900, Z = 0, Points = 2, Share = 0.2f }, new() { Id = 2, X = 2000, Z = -1500, Points = 4 }, new() { Id = 3, X = 2000, Z = 0, Points = 4 }, new() { Id = 4, X = 2000, Z = 1500, Points = 4 } };
        internal static readonly string[] Names = { "", "Hotel", "Bravo", "Charlie", "Delta" }; internal readonly List<(OpsUnit u, AiRole k)> Units = new(); internal BattleGroup A => Army.G[0]; internal BattleGroup B => Army.G[1]; internal readonly HashSet<int> Out = new();   // units the planner does not get: they hold a building, stand on watch or are in repair (CommanderGround.cs); they count in the group's points all the same
        internal AiBuy Buy; internal World(bool free, float t, float x, float z, int n = 5, float value = 150f)
        {
            T = t; Army.Init(8, true); AiRole[] kinds = { AiRole.Armor, AiRole.Inf, AiRole.Inf, AiRole.AT, AiRole.Ifv }; for (int i = 0; i < n; i++) Units.Add((new OpsUnit { Id = i + 1, X = x + i * 20, Z = z, Value = value, Foot = i % 5 is 1 or 2 or 3 }, kinds[i % 5]));
            Gen = new AiGeneral((_, s) => { State = s; States.Add(s); Heard.Add((T, s)); return Task.FromResult(Reply?.Invoke(s) ?? Answer); }, Log.Add, true) { Free = free, Spawn = (0, 0), EnemySpawn = (4000, 0) };
        }
        internal void Run(float seconds, string answer = null)
        {
            if (answer != null) Answer = answer;
            for (float end = T + seconds; T < end; T++)
            {
                Gen.Tick(T, new() { new GeneralBot { Bot = 8, Army = Army, Buy = Buy, Units = Units.Select(q => new GeneralUnit { Group = Army.Of(q.u.Id), Kind = q.k, X = q.u.X, Z = q.u.Z, Value = q.u.Value, Fights = true }).Concat(Rear).ToList() } }, Zones, i => Names[i], Es, clock: T);
                if ((int)T % 6 == 0) foreach (var g in Army.Groups().ToList()) AiOps.Plan(g, Units.Where(q => Army.Of(q.u.Id) == g.Part && !Out.Contains(q.u.Id)).Select(q => q.u).ToList(), Es, Zones, Army.Groups().Where(m => m != g).ToList(), 0, 0, T, T, (x, z) => (x, z));
            }
        }
        internal readonly List<GeneralUnit> Rear = new();   // AA and other units outside the groups
        internal readonly List<(float t, string state)> Heard = new();
        // the decision points he was asked about since a time, for one group
        internal List<(float t, string what)> Asked(string group, float since = -999f) => Heard.Where(h => h.t >= since).SelectMany(h => JsonDocument.Parse(h.state).RootElement.TryGetProperty("decide", out var d) ? d.EnumerateArray().Where(x => x.GetProperty("group").GetString() == group).Select(x => (h.t, x.GetProperty("what").GetString()!)) : Enumerable.Empty<(float, string)>()).ToList();
        // the units are given to the groups as in the game (CommanderForces.cs), each unit a piece of its own
        internal void Assign() => Army.Assign(Units.Select(q => { var p = new ForcePiece { Id = q.u.Id, X = q.u.X, Z = q.u.Z }; p.Count[q.k] = 1; return p; }).ToList(), n => (Army.G[n].MusterX, Army.G[n].MusterZ));
        internal bool Event(string what, float since = -999f) => Heard.Where(h => h.t >= since).Any(h => JsonDocument.Parse(h.state).RootElement.GetProperty("events").EnumerateArray().Any(e => e.GetString()!.Contains(what)));
        internal string Zone(BattleGroup g) => g.Zone < 0 ? "none" : Names[g.Zone];
    }
    static string Order(string zone, string stance = "push", string group = "8A", string units = "") => $"{{\"plan\":\"test\",\"groups\":[{{\"group\":\"{group}\",\"zone\":\"{zone}\",\"stance\":\"{stance}\"{units}}}]}}";

    static void Locks()
    {
        {   // G1, committed to its zone
            var w = new World(false, 10, 800, -600); w.Run(20, Order("Bravo")); Check("G1 committed", w.Zone(w.A) == "Bravo" && w.A.Held, $"goes for Bravo and is committed ({w.Zone(w.A)}, held {w.A.Held})");
            w.Run(18, Order("Delta")); Check("G1 committed", w.Zone(w.A) == "Bravo" && w.A.Refusals == 1 && w.A.Refused?.Contains("committed") == true, $"the order for Delta is refused with the reason ({w.Zone(w.A)}, refused {w.A.Refusals}: {w.A.Refused})"); w.Run(24); Check("G1 committed", w.Zone(w.A) == "Bravo" && w.A.Insisted == 0, $"and stays refused ({w.Zone(w.A)})");
        }
        {   // the last group on a middle zone of ours with the enemy near
            var w = new World(false, 10, 2000, -1500); w.A.Zone = 2; w.Zones[1].Owner = 1; w.Es.Add(new OpsEnemy { X = 3300, Z = -1500, Value = 500, Kind = "tank" }); w.Run(16, Order("Charlie")); Check("G1 last group", w.Zone(w.A) == "Bravo" && w.A.Refused?.Contains("last group") == true, $"the order away is refused with the reason ({w.Zone(w.A)}: {w.A.Refused})"); w.Run(32); Check("G1 last group", w.Zone(w.A) == "Bravo", $"and stays refused ({w.Zone(w.A)})");
        }
        foreach (string stance in new[] { "hold", "gather" })
        {   // G2, hold and gather in front of a zone that is not ours
            var w = new World(false, 10, 800, 0); w.Es.Add(new OpsEnemy { X = 2000, Z = 0, Value = 200, Kind = "infantry" }); w.Run(16, Order("Charlie", stance)); Check($"G2 {stance}", w.A.Command?.Stance == "push" && w.A.Refused?.Contains("became push") == true, $"becomes push with the reason ({w.A.Command?.Stance}: {w.A.Refused})"); w.Run(32); Check($"G2 {stance}", w.A.Command?.Stance == "push", $"and stays push ({w.A.Command?.Stance})");
        }
        {   // G3, an empty zone on our own side in the opening
            var w = new World(false, -20, 100, 0); w.Run(12, Order("Hotel")); Check("G3 opening", w.A.Command != null && !w.Zones.First(z => z.Id == w.A.Command.Zone).Home, $"is sent to a middle zone ({World.Names[w.A.Command?.Zone ?? 0]})"); w.Run(40); Check("G3 opening", w.Zone(w.A) != "Hotel", $"never goes there ({w.Zone(w.A)})");
        }
        var both = "{\"plan\":\"test\",\"groups\":[{\"group\":\"8A\",\"zone\":\"Charlie\",\"stance\":\"push\"},{\"group\":\"8B\",\"zone\":\"Bravo\",\"stance\":\"push\",\"units\":{\"Armor\":1,\"Inf\":2}}]}"; { var w = Uneven(false); w.Run(90, both); Check("G4 uneven", w.Event("uneven:") && w.Log.Any(l => l.Contains("EVENED OUT")), "the event, and the staff evens out"); }
    }
    // 8A with 11 units behind Charlie, 8B with three at Bravo
    static World Uneven(bool free)
    {
        var w = new World(free, 310, 2000, 0, 14); foreach (var (u, _) in w.Units.Take(3)) { u.X = 2000; u.Z = -1500; w.Army.Set(u.Id, 1); } foreach (var (u, _) in w.Units.Skip(3)) { u.X = 700; u.Z = 0; } w.Zones[3].Owner = 1; w.A.Zone = 3; w.B.Zone = 2; return w;
    }

    // Jobs (Virgil, 25 Dec 2026; "ai-sim TABLES SPAAG jobs-test"). Match g112: group 3A had two squads, both in buildings as a garrison, so the planner got no unit of it. It answered "no units" before it read the job: ordered to India it
    // went on "going for Kilo" for 392 s, no decision point came (AiGeneral.Points waits for the zone), and the general spent 9 overrides on it. And he was told 85 points for a group that could move nothing
    static string Job(string group, string zone, string task) => $"{{\"plan\":\"test\",\"jobs\":[{{\"group\":\"{group}\",\"zone\":\"{zone}\",\"task\":\"{task}\"}}]}}";
    static string Over(string group, string zone, string task) => $"{{\"plan\":\"test\",\"jobs\":[],\"override\":{{\"group\":\"{group}\",\"zone\":\"{zone}\",\"task\":\"{task}\",\"because\":\"test\"}}}}";
    internal static int Jobs(bool v)
    {
        verbose = v; failed = passed = 0;
        {   // a first job is taken, and all its points can move
            var w = new World(true, 10, 800, -600); w.Run(20, Job("8A", "Bravo", "take")); Check("J0 first job", w.Zone(w.A) == "Bravo" && w.A.Command?.Zone == 2, $"8A goes for Bravo ({w.Zone(w.A)})");
            w.Run(16); Check("J2 can_move", w.State.Contains("\"points\":750,\"can_move\":750"), "a group whose units can all be ordered: can_move = points = 750");
            // all its units hold buildings now; an override sends it to Delta
            foreach (var (u, _) in w.Units) w.Out.Add(u.Id); w.Run(40, Over("8A", "Delta", "take"));
            Check("J1 job without units", w.A.Command?.Zone == 4 && w.Zone(w.A) == "Delta", $"a group that can move nothing takes the zone of its job all the same (order {(w.A.Command == null ? "none" : World.Names[w.A.Command.Zone])}, goes for {w.Zone(w.A)}, state {w.A.State})");
            Check("J2 can_move", w.State.Contains("\"points\":750,\"can_move\":0"), "he is told that none of its 750 points can move");
            // a unit comes back to it: it gathers for Delta, not for the old zone
            w.Out.Clear(); w.Run(14); Check("J1 job without units", w.Zone(w.A) == "Delta" && w.A.Value == 750f, $"with its units back it goes on for Delta ({w.Zone(w.A)}, can move {w.A.Value:0})");
        }
        Points(); HoldStays(); First(); Unknown(); Own(); Planes(); Shells(); Numbers(); Paid(); Orders(); Hunt(); Height(); Fighters(); Sams(); Ends(); Escorts(); AllIn(); Alone(); Guard(); Refused(); Home(); Console.WriteLine($"jobs-test: {passed} of {passed + failed} passed"); return failed == 0 ? 0 : 1;
    }
    const string Nothing = "{\"plan\":\"test\",\"jobs\":[]}"; static string Two(string a, string b) => "{\"plan\":\"test\",\"jobs\":[" + a + "," + b + "]}"; static string One(string group, string zone, string task, string units = "") => $"{{\"group\":\"{group}\",\"zone\":\"{zone}\",\"task\":\"{task}\"{units}}}"; const string Three = ",\"units\":{\"Armor\":1,\"Inf\":2}";
    // 8A has its first job and no question is open; units: where they stand
    static World With(string zone, float x, float z, float t = 60f, int n = 5, float value = 150f, bool split = false) { var w = new World(true, t, x, z, n, value); w.Gen.Split = split; w.Run(4, Job("8A", zone, "take")); w.Answer = Nothing; w.Run(16); return w; }
    // 8A with n units, some of which can move nothing, has something to decide; Split: the answer that makes 8B of these units for Charlie
    static World Rich(int n, float value, int stuck) { var w = With("Bravo", 800, -600, 60f, n, value, true); foreach (var (u, _) in w.Units.Take(stuck)) w.Out.Add(u.Id); w.Run(7); w.A.FallBacks++; w.Run(1); return w; }
    static string Split(string units) => Two(One("8A", "Bravo", "take"), One("8B", "Charlie", "take", units));
    static bool Only(List<(float t, string what)> l, string word) => l.Count > 0 && l.All(q => q.what.Contains(word));
    static string Say(List<(float t, string what)> l) => l.Count == 0 ? "not asked" : $"asked {l.Count} times, first at {l[0].t:0}: {l[0].what}";
    // "unknown" for a zone nobody has looked at (AiGeneral.Unknown): each of its conditions with the side where it does not hold yet. The zone is Delta, 2000,1500; 8A stands at 800,-600
    static void Unknown()
    {
        // what the state says about Delta after 12 s; looked: seconds, -1 never
        string Told(bool on, int looked, Action<World> then = null, float t = 200f, bool free = true)
        {
            var w = new World(free, t, 800, -600); w.Gen.Unlooked = on; w.Zones[3].Looked = looked; then?.Invoke(w); w.Run(12, Nothing); var z = JsonDocument.Parse(w.State).RootElement.GetProperty("zones").EnumerateArray().First(q => q.GetProperty("zone").GetString() == "Delta");
            return z.GetProperty("known_enemy").ToString() + (z.TryGetProperty("enemy_units", out _) ? " units" : "") + (w.State.Contains("\"unknown\":true") ? " on" : "");
        }
        void U(string what, string got, string want) => Check("U1 unknown", got == want, $"{what}: \"{got}\"" + (got == want ? "" : $", expected \"{want}\"")); void At(World w, float d) { var u = w.Units[0].u; u.X = 2000; u.Z = 1500 - d; }
        U("nobody has looked for 90 s, nobody near, nothing spotted", Told(true, 90), "unknown on"); U("looked at 89 s ago", Told(true, 89), "0 on"); U("never looked at, 200 s into the battle", Told(true, -1), "unknown on"); U("never looked at, before 90 s", Told(true, -1, null, 60f), "0 on"); U("never looked at, in the deployment", Told(true, -1, null, -30f), "0 on");
        U("ours", Told(true, 200, w => w.Zones[3].Owner = 1), "0 on"); U("the enemy's", Told(true, 200, w => w.Zones[3].Owner = 0), "unknown on"); U("a unit of ours 890 away", Told(true, 200, w => At(w, 890)), "0 on"); U("a unit of ours 910 away", Told(true, 200, w => At(w, 910)), "unknown on");
        U("a helicopter of ours over it", Told(true, 200, w => w.Units.Add((new OpsUnit { Id = 50, X = 2000, Z = 1500, Value = 100 }, AiRole.Heli))), "unknown on"); U("one squad spotted there all the same", Told(true, 200, w => w.Es.Add(new OpsEnemy { X = 2000, Z = 1500, Value = 40, Kind = "infantry" })), "40 units on");
        Check("U1 unknown", !new World(true, 200f, 800, -600).Gen.Unlooked, "off unless a match asks for it"); U("switched off", Told(false, 200), "0"); U("switched off, never looked at", Told(false, -1), "0"); U("with the locks", Told(true, 200, null, 200f, false), "0");
    }
    // an attack waits for shells that are on their way, once (AiGeneral.Waits; Osama 27 Dec 2026, fight 10337446)
    static void Shells()
    {
        const string with = "{\"plan\":\"test\",\"jobs\":[],\"fires\":[{\"zone\":\"Bravo\",\"wait\":true}]}"; void W(string what, bool got, bool want) => Check("F1 shells", got == want, what);
        var w = With("Bravo", 800, -600); void Give(string answer) { w.A.FallBacks++; w.Run(40, answer); w.Answer = Nothing; } Give(with); var f = w.Gen.Fires.FirstOrDefault(); if (f == null) { Check("F1 shells", false, "the order is taken"); return; } f.At = f.WaitAt = 200f;
        W("no gun has fired: it does not wait", AiGeneral.Waits(f, 201f, true), false); f.FiredAt = 210f; W("the shells are on their way", AiGeneral.Waits(f, 212f, true), true); W("nobody known there", AiGeneral.Waits(f, 212f, false), false); W("16 s later", AiGeneral.Waits(f, 226f, true), false);
        f.FiredAt = 255f; W("fired 55 s after the order", AiGeneral.Waits(f, 258f, true), true); W("60 s after the order it is over", AiGeneral.Waits(f, 261f, true), false); f.FiredAt = 300f; W("a gun that comes after that holds nobody", AiGeneral.Waits(f, 301f, true), false);
        // dropped in one answer and given again: the same order with the same clock; 3 min after the wait a new one
        float t = w.T; f.At = f.WaitAt = t; f.FiredAt = t; Give("{\"plan\":\"test\",\"jobs\":[],\"fires\":[]}"); W("dropped", w.Gen.Fires.Count == 0, true); Give(with); W("given again: the old order", w.Gen.Fires.FirstOrDefault() == f, true); W("and no second wait", AiGeneral.Waits(f, w.T, true), false);
        f.At = f.WaitAt = f.FiredAt = w.T - 200f; Give(with); W("3 min after the wait it is a new order", w.Gen.Fires.Count == 1 && w.Gen.Fires[0] != f, true);
    }
    // fighters that fight back, and the hunt for helicopters in the opening (PlaneRules; Virgil, NOTE193 to NOTE195)
    static void Fighters()
    {
        void N(string what, PlaneRules.Duel want, bool missiles, bool aimed, float far, float reach, float closest) { var got = PlaneRules.Fight(missiles, aimed, far, reach, closest); Check("P2 fighter", got == want, $"{what}: {got}"); }
        N("a MiG-29S aims at it from 4,000, AMRAAMs aboard", PlaneRules.Duel.Attack, true, true, 4000f, 4000f, 0f); N("a MiG-31 aims from 5,400, it may go there", PlaneRules.Duel.Close, true, true, 5400f, 4000f, 1000f);
        void V(string what, PlaneRules.Duel want, bool missiles, bool aimed, float far, float closest, float toGo, bool turned) { var got = PlaneRules.Dive(missiles, aimed, far, 4000f, closest, toGo, turned); Check("P2 dive", got == want, $"{what}: {got}"); }
        V("seen 9,000 away, nothing between", PlaneRules.Duel.Close, true, false, 9000f, 0f, 9000f, false); V("in its reach", PlaneRules.Duel.Attack, true, false, 3900f, 0f, 3900f, true); V("behind the line, on the way there", PlaneRules.Duel.Close, true, false, 9000f, 6000f, 3000f, false);
        V("behind the line, it is there", PlaneRules.Duel.Away, true, false, 6400f, 6000f, 500f, false); V("just turned", PlaneRules.Duel.Away, true, false, 7000f, 6000f, 1200f, true); V("aimed at from behind the line", PlaneRules.Duel.Away, true, true, 6400f, 6000f, 3000f, false); V("no missile left", PlaneRules.Duel.None, false, false, 3000f, 0f, 3000f, false);
        Check("P2 dive", !PlaneRules.Dives(0f, true) && PlaneRules.Dives(1f, true) && !PlaneRules.Dives(1f, false) && PlaneRules.Dives(2f, false), "0 never, 1 in the opening, 2 always");
        N("it may not, the line is 4,500 from him", PlaneRules.Duel.Away, true, true, 5400f, 4000f, 4500f); N("no missile left", PlaneRules.Duel.None, false, true, 3000f, 4000f, 0f); N("seen, not aimed at, out of reach of the line", PlaneRules.Duel.None, true, false, 5400f, 4000f, 4500f);
        void H(string what, PlaneRules.Hunt want, float heli, float plane, float far) { var got = PlaneRules.Hunts(heli, plane, far, 4500f); Check("P3 helicopter hunt", got == want, $"{what}: {got}"); }
        H("a helicopter over the middle", PlaneRules.Hunt.Go, 5600f, 6200f, 1500f); H("it flies home", PlaneRules.Hunt.Spawn, 4400f, 6000f, 1700f); H("the fighter comes too near to his spawn", PlaneRules.Hunt.Spawn, 5000f, 4700f, 900f); H("so near that it would dive", PlaneRules.Hunt.Near, 5600f, 5900f, 400f);
    }
    // planes: low until they have to be high, afterburner while they fire (PlaneRules; Virgil, NOTE146)
    static void Height()
    {
        void N(string what, bool ok) => Check("P1 height", ok, what);
        N("today's numbers: the bombing order at once, high from 3,000 on", !PlaneRules.Approach(8000f, 0f, false, false) && !PlaneRules.BombHigh(3100f, 3000f, 0f, true) && PlaneRules.BombHigh(2900f, 3000f, 0f, false));
        N("order at 2,500: low before it, with a climb at 3,000 too", PlaneRules.Approach(2600f, 2500f, false, false) && !PlaneRules.BombHigh(2600f, 3000f, 2500f, false) && !PlaneRules.Approach(2400f, 2500f, false, false) && PlaneRules.BombHigh(2400f, 3000f, 2500f, false)); N("once it is ordered it stays high, and no second approach", PlaneRules.BombHigh(2700f, 3000f, 2500f, true) && !PlaneRules.Approach(2700f, 2500f, true, false) && !PlaneRules.Approach(2700f, 2500f, false, true));
        N("a SEAD plane at its post: high today, also without a SAM", PlaneRules.SeadHigh(true, false, -1f, 4400f, 800f)); N("low with sead_post_low while no SAM is in reach", !PlaneRules.SeadHigh(true, true, -1f, 4400f, 800f) && !PlaneRules.SeadHigh(true, true, 5300f, 4400f, 800f) && PlaneRules.SeadHigh(true, true, 5100f, 4400f, 800f)); N("the margin can be below 0", !PlaneRules.SeadHigh(false, false, 4000f, 4400f, -500f) && PlaneRules.SeadHigh(false, false, 3800f, 4400f, -500f));
        N("afterburner: off under a quarter of the tank on the way", PlaneRules.Burns(0.26f, 0.1f, false) && !PlaneRules.Burns(0.24f, 0.1f, false) && !PlaneRules.Burns(0.37f, 0.3f, false)); N("on while it fires, as long as the rest covers the way home", PlaneRules.Burns(0.2f, 0.15f, true) && !PlaneRules.Burns(0.14f, 0.15f, true));
    }
    // the drive of a long-range SAM, and how near planes go to one (PlaneRules; Virgil, NOTE157 and NOTE162). Our spawn at 0,0, the enemy to the right
    static void Sams()
    {
        void N(string what, bool ok) => Check("P3 sams", ok, what); List<(float x, float z)> F(params float[] v) => Enumerable.Range(0, v.Length / 2).Select(i => (v[2 * i], v[2 * i + 1])).ToList();
        N("an enemy 800 from the place it drives to", PlaneRules.WayBad(500f, 0f, 2000f, 0f, F(2800f, 0f), 900f)); N("the same at 1,000: it drives on", !PlaneRules.WayBad(500f, 0f, 2000f, 0f, F(3000f, 0f), 900f));
        N("an enemy beside the way", PlaneRules.WayBad(0f, 0f, 3000f, 0f, F(1500f, 600f), 900f)); N("an enemy 700 behind it, its way leads off", !PlaneRules.WayBad(1500f, 0f, 500f, 0f, F(2200f, 0f), 900f)); N("nobody known", !PlaneRules.WayBad(0f, 0f, 3000f, 0f, F(), 900f));
        float x = 2000f, z = 0f; bool ok = PlaneRules.SamPlace(500f, 0f, ref x, ref z, 0f, 0f, F(2500f, 0f), 900f); N($"its new place is {x:0}, 900 from the enemy", ok && x <= 1600f && x >= 1500f);
        x = 2000f; z = 0f; ok = PlaneRules.SamPlace(500f, 0f, ref x, ref z, 0f, 0f, F(3000f, 0f), 900f); N("a good place stays as it is", ok && x == 2000f);
        x = 2000f; z = 0f; ok = PlaneRules.SamPlace(0f, 0f, ref x, ref z, 0f, 0f, F(500f, 0f, 1500f, 0f, -300f, 0f), 900f); N("enemies at the spawn too: no place, it says so", !ok);
        var (bx, bz) = PlaneRules.BackFrom(4000f, 0f, 0f, 0f, F(5000f, 0f), 2900f); N($"a fighter's place moves back to {bx:0}", bx <= 2100f && bx > 1950f); (bx, bz) = PlaneRules.BackFrom(4000f, 0f, 0f, 0f, F(1000f, 0f), 4300f); N($"no place far enough: {bx:0} from the spawn, not further", bx is >= 298f and <= 400f);
        N("a SEAD plane: 2,500 and 1,800 today", PlaneRules.SeadStand(false, 0f, 4400f) == 2500f && PlaneRules.SeadStand(true, 0f, 4400f) == 1800f); N("4,000 with a HARM, 3,650 with a Kh-31, 2,550 with a missile that reaches 2,750", PlaneRules.SeadStand(false, 4000f, 4400f) == 4000f && PlaneRules.SeadStand(true, 4000f, 3850f) == 3650f && PlaneRules.SeadStand(false, 4000f, 2750f) == 2550f);
    }
    // the AA of each group in the state (Virgil, NOTE149): two short-range units with group A, one long-range SAM with nobody
    static void Escorts()
    {
        var w = new World(true, 200f, 300, 0, 5, 150f); foreach (int e in new[] { 0, 0, -1 }) w.Rear.Add(new GeneralUnit { Kind = AiRole.AA, X = 100, Value = 50, Escorts = e }); w.Run(8, Nothing);
        var s = JsonDocument.Parse(w.State).RootElement; int aa = s.GetProperty("groups")[0].GetProperty("aa").GetInt32(), all = s.GetProperty("bots")[0].GetProperty("support").GetProperty("AA").GetInt32(); Check("Q2 escorts", aa == 2 && all == 3, $"\"aa\" of group A {aa}, support.AA {all}");
    }
    // an attack takes everything of the group in the area (AiOps.Plan, all_in; Virgil, NOTE154). Zone 2 at 2000,0 is the enemy's, 600 known there; our spawn at 0,0, so the gathering point is about 950 short of it
    static void AllIn()
    {
        void N(string what, bool ok) => Check("Q3 all in", ok, what); void Set(string numbers) { Tune.Reset(); if (numbers == "") return; using var j = JsonDocument.Parse($"{{\"tune\":{{{numbers}}}}}"); Tune.Read(j.RootElement, _ => { }); }
        const string On = "\"all_in\":1500"; var zones = new List<OpsZone> { new() { Id = 1, X = 900, Owner = 1, Share = 0.2f, Points = 2 }, new() { Id = 2, X = 2000, Owner = -1, Share = 0.5f, Points = 4 } }; var foe = new List<OpsEnemy> { new() { X = 2000, Value = 600 } }; var none = new List<BattleGroup>();
        BattleGroup G(int part = 0) => new() { Bot = 8, Part = part, Plus = true, Zone = 2, Command = new OpsCommand { Zone = 2, Stance = "push", Until = 9999f } }; List<OpsUnit> U(int first, int n, float x, float z, bool foot = false) => Enumerable.Range(first, n).Select(i => new OpsUnit { Id = i, X = x, Z = z, Value = 200f, Foot = foot }).ToList();
        void Plan(BattleGroup g, List<OpsUnit> us, float t, List<BattleGroup> mates = null) => AiOps.Plan(g, us, foe, zones, mates ?? none, 0, 0, t, t, (x, z) => (x, z));
        // 5 at the gathering point, 3 vehicles 1,400 from the zone on another road, 1 squad 1,100 and 1 squad 1,300 away, 1 vehicle at the spawn
        (BattleGroup g, List<OpsUnit> us) Spread() { var g = G(); var far = U(1, 1, 100, 0); Plan(g, far, 400f); var us = U(1, 4, g.MusterX, g.MusterZ); us.AddRange(U(5, 1, g.MusterX, g.MusterZ, true)); us.AddRange(U(10, 3, 1000, 980)); us.AddRange(U(20, 1, 1200, 755, true)); us.AddRange(U(21, 1, 1200, 1025, true)); us.AddRange(U(30, 1, 100, 0)); Plan(g, us, 406f); return (g, us); }
        Set(""); var a = Spread(); N($"0: the five at the gathering point go, {a.g.Wave.Count} in the wave", a.g.Wave.SetEquals(new[] { 1, 2, 3, 4, 5 })); Set(On); a = Spread(); N($"1,500: the vehicles and the squad in the area go too, not the squad 1,300 away and not the unit at the spawn, {a.g.Wave.Count} in the wave", a.g.Wave.SetEquals(new[] { 1, 2, 3, 4, 5, 10, 11, 12, 20 }));
        // a unit that comes into the area while the wave is out joins at once
        a.us.First(u => u.Id == 30).X = 700; Plan(a.g, a.us, 412f); N("one that comes into the area joins the wave", a.g.Wave.Contains(30));
        // a second group for the same zone, one of its four units there: today it waits for the others, with all_in it goes with the first (which waits for it 60 s at most, today too)
        (float first, float second) Two(string numbers) { Set(numbers); var g = G(); var h = G(1); Plan(g, U(1, 1, 100, 0), 400f); Plan(h, U(41, 1, 100, 0), 400f); var ug = U(1, 5, g.MusterX, g.MusterZ); var uh = U(41, 1, h.MusterX, h.MusterZ); uh.AddRange(U(42, 3, 100, 0)); float a1 = -1f, a2 = -1f; for (float s = 406f; s < 560f; s += 6f) { Plan(g, ug, s, new() { h }); Plan(h, uh, s, new() { g }); if (a1 < 0f && g.Wave.Count > 0) a1 = s; if (a2 < 0f && h.Wave.Count > 0) a2 = s; } return (a1, a2); }
        var t = Two(""); N($"0: the first goes at {t.first:0}, the second gathers on", t.first > 0f && t.second < 0f); t = Two(On); N($"1,500: the first goes at {t.first:0}, the second at {t.second:0}", t.first > 0f && t.second == t.first); h0(); void h0() { Set(On); var g = G(); var h = G(1); h.Command.Stance = "gather"; h.Command.Insisted = true; g.WaveValue = 1000f; Plan(h, U(41, 1, 100, 0), 400f); Plan(h, U(41, 4, h.MusterX, h.MusterZ), 406f, new() { g }); N("not when he told it to gather", h.Wave.Count == 0); }
        // the clock: 8 are out and stand 600 short of the zone, a new one every 12 s. When does the wave go in
        float In(string numbers) { Set(numbers); foe[0].Value = 1000f; var g = G(); Plan(g, U(1, 1, 100, 0), 400f); var us = U(1, 8, g.MusterX, g.MusterZ); float t0 = -1f; for (float s = 408f; s < 700f; s += 6f) { if (t0 >= 0f && (int)s % 12 == 0) us.AddRange(U(100 + (int)s, 1, g.MusterX, g.MusterZ)); foreach (var u in us) if (g.Wave.Contains(u.Id)) { u.X = 1400; u.Z = 0; } Plan(g, us, s); if (t0 < 0f && g.Wave.Count > 0) t0 = s; if (g.Committed) { foe[0].Value = 600f; return s - t0; } } foe[0].Value = 600f; return 999f; }
        float was = In(""), now = In(On); N($"units that join do not hold the wave back: it goes in after {now:0} s, today {was:0} s", now <= 30f && was > now);
        // the least share of a first wave is for a zone with an enemy
        foe.Clear(); zones[1].Owner = 0; Set("\"wave_least\":0.8"); { var g = G(); Plan(g, U(1, 1, 100, 0), 400f); var us = U(1, 3, g.MusterX, g.MusterZ); us.AddRange(U(10, 2, 100, 0)); Plan(g, us, 406f); N("wave_least does not hold a group before an empty zone", g.Wave.Count == 3); } Tune.Reset();
    }
    // one unit alone, friends that only gather, the clock of a wave (AiOps.Plan; Virgil, NOTE155). The same ground as AllIn
    static void Alone()
    {
        void N(string what, bool ok) => Check("Q4 alone", ok, what); void Set(string numbers) { Tune.Reset(); if (numbers == "") return; using var j = JsonDocument.Parse($"{{\"tune\":{{{numbers}}}}}"); Tune.Read(j.RootElement, _ => { }); }
        var zones = new List<OpsZone> { new() { Id = 1, X = 900, Owner = 1, Share = 0.2f, Points = 2 }, new() { Id = 2, X = 2000, Owner = -1, Share = 0.5f, Points = 4 } }; var foe = new List<OpsEnemy> { new() { X = 2000, Value = 200 } }; var none = new List<BattleGroup>();
        BattleGroup G(int part = 0) => new() { Bot = 8, Part = part, Plus = true, Zone = 2, Command = new OpsCommand { Zone = 2, Stance = "push", Until = 9999f } }; List<OpsUnit> U(int first, int n, float x, float value, bool foot = false) => Enumerable.Range(first, n).Select(i => new OpsUnit { Id = i, X = x, Value = value, Foot = foot }).ToList();
        void Plan(BattleGroup g, List<OpsUnit> us, float t, List<BattleGroup> mates = null) => AiOps.Plan(g, us, foe, zones, mates ?? none, 0, 0, t, t, (x, z) => (x, z));
        // one tank at the gathering point: when does it set out, and does it stay out
        (float at, bool stays) One1(string numbers, float value, float company = 0f) { Set(numbers); var g = G(); g.Company = company; var us = U(1, 1, 900, value); float at = -1f; for (float s = 400f; s < 700f; s += 6f) { Plan(g, us, s); if (at < 0f && g.Wave.Count > 0) at = s - 400f; if (at >= 0f && s - 400f > at + 40f) return (at, g.Wave.Count > 0); } return (at, false); }
        var r = One1("", 325f); N("today a tank of 325 never sets out alone", r.at < 0f); r = One1("\"alone_worth\":300", 325f); N($"alone_worth 300: after {r.at:0} s, and it stays out", r.at is >= 60f and <= 78f && r.stays); r = One1("\"alone_worth\":300", 150f); N("a unit of 150 does not", r.at < 0f);
        r = One1("", 325f, 300f); N($"with 300 points of squads in houses near the zone: at once, and it stays out", r.at is >= 0f and <= 6f && r.stays);
        // the last one of a beaten wave goes back also with alone_worth
        { Set("\"alone_worth\":300"); var g = G(); var us = U(1, 4, 900, 325f); for (float s = 400f; s < 418f; s += 6f) Plan(g, us, s); int out4 = g.Wave.Count; us.RemoveRange(1, 3); for (float s = 418f; s < 442f; s += 6f) Plan(g, us, s); N($"{out4} went out, the last one comes back", out4 == 4 && g.FallBacks == 1); }
        // 600 of ours against 900 known, and a second group that gathers with 400 there
        int Launch(string numbers, bool waveOut) { Set(numbers); foe[0].Value = 900f; var g = G(); var h = G(1); if (waveOut) { h.WaveValue = 400f; h.WaveX = 1400f; } else h.Ready = 400f; h.Value = 400f; h.Command.Stance = "hold"; var us = U(1, 3, 900, 200f); for (float s = 400f; s < 442f; s += 6f) Plan(g, us, s, new() { h }); foe[0].Value = 200f; return g.Launches; }
        N("today a group that only gathers counts as strength", Launch("", false) == 1); N("friends_out 1: it does not", Launch("\"friends_out\":1", false) == 0); N("a wave that is out does", Launch("\"friends_out\":1", true) == 1);
        // the clock without all_in
        float In(string numbers) { Set(numbers); foe[0].Value = 1000f; var g = G(); var us = U(1, 8, 900, 200f); float t0 = -1f; for (float s = 408f; s < 700f; s += 6f) { if (t0 >= 0f && (int)s % 12 == 0) us.AddRange(U(100 + (int)s, 1, 900, 200f)); foreach (var u in us) if (g.Wave.Contains(u.Id)) u.X = 1400; Plan(g, us, s); if (t0 < 0f && g.Wave.Count > 0) t0 = s; if (g.Committed) { foe[0].Value = 200f; return s - t0; } } foe[0].Value = 200f; return 999f; }
        float was = In(""), now = In("\"wave_clock\":1"); N($"wave_clock 1: a wave that gets a unit every 12 s goes in after {now:0} s, today {was:0} s", now <= 30f && was > 60f); Tune.Reset();
    }
    // the infantry a group leaves on a middle zone when it goes on (AiOps.LeavePost, leave_infantry; Osama 28 Dec 2026: "he should leave infantry especially AT infantry to spike it"). Our spawn at 0,0; zone 2 in the middle is ours, 3 is not
    static void Guard()
    {
        void N(string what, bool ok) => Check("Q5 guard", ok, what); void Set(string numbers) { Tune.Reset(); if (numbers == "") return; using var j = JsonDocument.Parse($"{{\"tune\":{{{numbers}}}}}"); Tune.Read(j.RootElement, _ => { }); }
        List<OpsZone> Z(float x = 2000f) => new() { new() { Id = 1, X = 900, Owner = 1, Share = 0.2f, Points = 2 }, new() { Id = 2, X = x, Owner = 1, Share = x == 2000f ? 0.5f : 0.2f, Points = 4 }, new() { Id = 3, X = x, Z = 1500, Owner = -1, Share = 0.5f, Points = 4 } }; var foe = new List<OpsEnemy>();
        // 1, 2 tanks; 11.. squads; 21.. anti-tank teams; 31 a ride with two squads aboard
        OpsUnit Tank(int id) => new() { Id = id, X = 2000, Value = 300 }; OpsUnit Squad(int id, float z = 50f) => new() { Id = id, X = 2000, Z = z, Value = 60, Foot = true, Squads = 1 }; OpsUnit Team(int id, float z = 50f) => new() { Id = id, X = 2000, Z = z, Value = 90, Foot = true, Squads = 1, Team = true };
        BattleGroup Go(List<OpsUnit> us, List<OpsUnit> sit = null, List<OpsZone> zs = null, List<BattleGroup> mates = null, bool plus = true) { var g = new BattleGroup { Bot = 8, Plus = plus, Zone = 2, Command = new OpsCommand { Zone = 3, Stance = "push", Until = 9999f, Insisted = true } }; if (sit != null) g.Sitting.AddRange(sit); AiOps.Plan(g, us, foe, zs ?? Z(), mates ?? new(), 0, 0, 500f, 500f, (x, z) => (x, z)); return g; }
        string P(BattleGroup g) => string.Join(",", g.Post.Keys.OrderBy(k => k)); List<OpsUnit> Mixed() => new() { Tank(1), Tank(2), Squad(11), Squad(12), Squad(13), Squad(14), Team(21), Team(22), Team(23), Team(24) };
        Set(""); var a = Go(Mixed()); N($"today one unit, the cheapest squad ({P(a)})", P(a) == "11" && a.Zone == 3);
        Set("\"leave_infantry\":4"); a = Go(Mixed()); N($"4 of 8: the four anti-tank teams ({P(a)}), and the group goes on", P(a) == "21,22,23,24" && a.Zone == 3 && a.Post.Values.All(z => z == 2));
        a = Go(new() { Tank(1), Squad(11), Squad(12), Squad(13), Team(21) }); N($"4 of 4: half, the team first ({P(a)})", a.Post.Count == 2 && a.Post.ContainsKey(21) && !a.Post.ContainsKey(1));
        a = Go(new() { Tank(1), Tank(2), Squad(11) }); N($"one squad: it stays ({P(a)})", P(a) == "11"); a = Go(new() { Tank(1), Tank(2) }); N($"no infantry: one vehicle, as today ({P(a)})", a.Post.Count == 1);
        { var busy = Squad(11); busy.Busy = true; a = Go(new() { Tank(1), Tank(2), busy }); N($"the only squad saves itself: it is the guard, no vehicle ({P(a)})", P(a) == "11"); }
        { Set(""); var far = Squad(12, -900f); a = Go(new() { Tank(1), Squad(11), far }); Set("\"leave_infantry\":4"); a = Go(new() { Tank(1), Squad(11), far, Squad(13, -900f), Squad(14, -900f) }); N($"squads 900 off are not called back for it ({P(a)})", P(a) == "11"); }
        List<OpsUnit> In(params OpsUnit[] l) { foreach (var u in l) u.Sits = true; return l.ToList(); }
        a = Go(new() { Tank(1), Tank(2), Squad(11), Squad(12) }, In(Squad(13), Squad(14), Team(21), Team(22))); N($"3 of 6, half: teams in houses first, then a squad in a house ({P(a)})", a.Post.Count == 3 && a.Post.ContainsKey(21) && a.Post.ContainsKey(22) && (a.Post.ContainsKey(13) || a.Post.ContainsKey(14)));
        { var zs = Z(); var l = new List<OpsUnit> { Tank(1), Tank(2), Squad(11), Squad(12) }; a = Go(l, In(Team(21), Team(22)), zs); var before = P(a); for (float t = 506f; t < 700f; t += 6f) AiOps.Plan(a, l, foe, zs, new(), 0, 0, t, t, (x, z) => (x, z)); N($"those in houses stay the guard ({before}, 200 s later {P(a)})", before == "21,22" && P(a) == before);
          foe.Add(new() { X = 2000, Value = 500 }); AiOps.Plan(a, l, foe, zs, new(), 0, 0, 706f, 706f, (x, z) => (x, z)); N("500 points against 180: they stay, under three times", P(a) == before); foe[0].Value = 900f; AiOps.Plan(a, l, foe, zs, new(), 0, 0, 712f, 712f, (x, z) => (x, z)); N("900 against 180: the guard is over", a.Post.Count == 0); foe.Clear(); }
        { var zs = Z(); var l = Mixed(); a = Go(l, null, zs); zs[1].Owner = -1; AiOps.Plan(a, l, foe, zs, new(), 0, 0, 506f, 506f, (x, z) => (x, z)); N("the zone is lost: the guard is over", a.Post.Count == 0); }
        var ride = new OpsUnit { Id = 31, X = 2000, Value = 200, Foot = true, Squads = 2, Rides = true }; a = Go(new() { Tank(1), ride, Squad(11), Squad(12), Team(21) }); N($"who is on foot stays, not the loaded ride ({P(a)})", a.Post.Count == 2 && !a.Post.ContainsKey(31) && a.Post.ContainsKey(21)); a = Go(new() { Tank(1), Tank(2), ride }); N($"nobody on foot: the squads in the ride ({P(a)})", P(a) == "31");
        a = Go(new(), In(Squad(11), Squad(12), Squad(13), Team(21))); N($"the whole group sits in houses and gets another zone: half of it stays ({P(a)})", a.Post.Count == 2 && a.Post.ContainsKey(21) && a.Zone == 3);
        a = Go(Mixed(), null, Z(1000f)); N($"no guard on a zone of our own side ({P(a)})", a.Post.Count == 0); a = Go(Mixed(), null, null, new() { new BattleGroup { Bot = 9, Part = 0, Plus = true, Zone = 2 } }); N("no guard where another group of ours is", a.Post.Count == 0); a = Go(Mixed(), null, null, null, false); N("the ordinary bots leave nobody, as today", a.Post.Count == 0);
        {   // guard_stays: the end of a post. The guard of 21, 22 on zone 2, the group goes to 3 (1,500 off), the enemy's other zone is 4
            (string at, int posts) End(string numbers, Action<List<OpsZone>> later, float x, float z, int goes = 3) { Set("\"leave_infantry\":4" + numbers); var zs = Z(); zs.Add(new() { Id = 4, X = 6000, Z = 0, Owner = -1, Share = 0.6f, Points = 4 }); var l = new List<OpsUnit> { Tank(1), Tank(2), Squad(11), Squad(12) }; var g = Go(l, In(Team(21), Team(22)), zs); string first = P(g); later(zs); foreach (var u in l) { u.X = x; u.Z = z; } g.Command.Zone = goes; for (float t = 506f; t < 560f; t += 6f) AiOps.Plan(g, l, foe, zs, new(), 0, 0, t, t, (px, pz) => (px, pz)); return (first, g.Post.Values.Count(q => q == 2)); }
            const string On = ",\"guard_stays\":1"; void Taken(List<OpsZone> zs) { zs[2].Owner = 1; } void Lost(List<OpsZone> zs) { zs[1].Owner = -1; }
            var e = End("", Taken, 6000, 0, 4); N($"0: zone 3 is taken, zone 2 is no longer at the front, the group is 4,000 off: the guard is over ({e.posts})", e.at == "21,22" && e.posts == 0); e = End(On, Taken, 6000, 0, 4); N($"1: it stays ({e.posts})", e.posts == 2);
            e = End(On, Taken, 2000, 1500); N($"1: the group stands on the nearest zone: over, it may creep up ({e.posts})", e.posts == 0); e = End(On, Taken, 5000, 3000); N($"1: the group goes for the nearest zone but is not there: it stays ({e.posts})", e.posts == 2);
            e = End("", _ => { }, 5000, 3000, 2); N($"0: the group is told to come back, 4,200 off: over at once ({e.posts})", e.posts == 0); e = End(On, _ => { }, 5000, 3000, 2); N($"1: it stays until the group is there ({e.posts})", e.posts == 2); e = End(On, _ => { }, 2300, 0, 2); N($"1: the group is back: over ({e.posts})", e.posts == 0);
            e = End(On, Lost, 6000, 0, 4); N($"1: its zone is lost: over as before ({e.posts})", e.posts == 0);
        }
        {   // guard_returns: 21 of the guard 21, 22 goes to heal, 1,900 from its zone, and comes back
            string Heals(string numbers, bool lost = false) { Set("\"leave_infantry\":4" + numbers); var zs = Z(); var l = new List<OpsUnit> { Tank(1), Tank(2), Squad(11), Squad(12) }; var g = Go(l, In(Team(21), Team(22)), zs); g.Sitting.RemoveAll(u => u.Id == 21); if (numbers != "") g.Away.Add(21); if (lost) zs[1].Owner = -1; for (float t = 506f; t < 620f; t += 6f) AiOps.Plan(g, l, foe, zs, new(), 0, 0, t, t, (x, z) => (x, z));
                g.Away.Clear(); var healed = Team(21); healed.X = 100; l.Add(healed); var o = AiOps.Plan(g, l, foe, zs, new(), 0, 0, 626f, 626f, (x, z) => (x, z)); return P(g) + ":" + string.Join("", o.Where(q => q.Unit == 21).Select(q => q.Kind)); }
            string h = Heals(""); N($"0: a hurt team loses its post and goes with the group ({h})", h.StartsWith("22:") && !h.EndsWith("Post")); h = Heals(",\"guard_returns\":1"); N($"1: it keeps its post while it heals and is sent back to it ({h})", h == "21,22:Post"); h = Heals(",\"guard_returns\":1", true); N($"1: the zone was lost meanwhile: with its group ({h})", !h.Contains("21") && !h.EndsWith("Post"));
        }
        Set("\"leave_infantry\":0"); a = Go(Mixed()); N("0: nobody stays", a.Post.Count == 0); Tune.Reset();
    }
    // hold_stays (Virgil, NOTE188; Osama 28 Dec 2026: "all his infantry ran out of I", "him running is causing him to lose his units"). Group 8A on zone 2, ours: two tanks and five squads, "hold"; then losses and an enemy
    static void HoldStays()
    {
        void N(string what, bool ok) => Check("Q8 holders stay", ok, what); void Set(string numbers) { Tune.Reset(); if (numbers == "") return; using var j = JsonDocument.Parse($"{{\"tune\":{{{numbers}}}}}"); Tune.Read(j.RootElement, _ => { }); } const string On = "\"hold_stays\":1";
        OpsUnit Tank(int id, float x = 2000f) => new() { Id = id, X = x, Value = 200 }; OpsUnit Squad(int id, float x = 2000f) => new() { Id = id, X = x, Z = 60, Value = 80, Foot = true, Squads = 1 }; OpsUnit Ride(int id, float x) => new() { Id = id, X = x, Value = 150, Foot = true, Squads = 1, Rides = true };
        (BattleGroup g, List<OpsOrder> o, List<OpsOrder> all) Play(string numbers, string stance = "hold", int owner = 1, bool enemyIn = false, float foe = 900f, bool plus = true, Action<List<OpsUnit>> units = null, int lose = 3, bool camp = false, int passes = 1)
        {
            Set(numbers); var zs = new List<OpsZone> { new() { Id = 1, X = 900, Owner = 1, Share = 0.2f, Points = 2 }, new() { Id = 2, X = 2000, Owner = owner, Share = 0.5f, Points = 4 }, new() { Id = 3, X = 3600, Owner = -1, Share = 0.6f, Points = 4 } }; if (camp) zs.Add(new() { Id = 4, X = 1700, Z = 900, Owner = 1, Share = 0.45f, Points = 4 });
            var us = new List<OpsUnit> { Tank(1), Tank(2), Squad(11), Squad(12), Squad(13), Squad(14), Squad(15) }; units?.Invoke(us); var es = new List<OpsEnemy>(); var g = new BattleGroup { Bot = 8, Plus = plus, Zone = 2, Command = new OpsCommand { Zone = 2, Stance = "hold", Until = 9999f, Insisted = true } }; var all = new List<OpsOrder>(); List<OpsOrder> P(float t) { var o = AiOps.Plan(g, us, es, zs, new(), 0, 0, t, t, (x, z) => (x, z)); all.AddRange(o); return o; }
            float t = 500f; for (; t < 530f; t += 6f) P(t); all.Clear(); g.Command.Stance = stance; if (stance == "retreat") g.Command.Done = false; us.RemoveAll(u => u.Id == 2 || u.Id > 15 - lose + 1 && u.Id <= 15); es.Add(new() { X = 2300, Value = foe }); zs[1].EnemyIn = enemyIn; List<OpsOrder> last = new(); for (int k = 0; k < passes; k++, t += 6f) last = P(t); return (g, last, all);
        }
        string S(List<OpsOrder> o, OpsKind k) => string.Join(",", o.Where(q => q.Kind == k).Select(q => q.Unit).OrderBy(q => q));
        var a = Play(""); N($"0, as today: everybody falls back ({S(a.all, OpsKind.FallBack)}; {a.g.State})", S(a.all, OpsKind.FallBack) == "1,11,12,13" && a.g.Wave.Count == 0);
        a = Play(On); N($"1: the tank falls back, the three squads stay ({S(a.all, OpsKind.FallBack)}; {a.g.State})", S(a.all, OpsKind.FallBack) == "1" && a.g.Wave.SetEquals(new[] { 11, 12, 13 }) && a.g.FallBacks == 1);
        a = Play(On, passes: 20, enemyIn: true); N($"1: 2 minutes later, the enemy in the zone: no squad was sent away or into the open ({a.g.State})", a.g.Wave.IsSupersetOf(new[] { 11, 12, 13 }) && !a.all.Any(o => o.Unit > 10 && o.Kind is not OpsKind.Hold));
        a = Play("", passes: 20, enemyIn: true); N($"0: they gather outside ({a.g.State})", a.g.Wave.Count == 0 && a.all.Any(o => o.Unit > 10 && o.Kind == OpsKind.Muster));
        a = Play(On, stance: "retreat"); N($"1: the general says fall back: everybody goes ({S(a.all, OpsKind.FallBack)})", S(a.all, OpsKind.FallBack) == "1,11,12,13");
        a = Play(On, owner: -1, foe: 900f, stance: "push"); N($"1: a zone of the enemy: no squad is held there ({a.g.State})", a.g.Stayed == 0);
        a = Play(On + ",\"fallback_at\":0.8,\"fallback_against\":1", foe: 700f, lose: 1); N($"1 with the server's 0.8 and 1.0: the squads stay ({S(a.all, OpsKind.FallBack)}; {a.g.State})", !a.all.Any(o => o.Unit > 10 && o.Kind == OpsKind.FallBack));
        a = Play("\"fallback_at\":0.8,\"fallback_against\":1", foe: 700f, lose: 1); N($"0 with 0.8 and 1.0 against 700: all fall back ({S(a.all, OpsKind.FallBack)})", a.all.Any(o => o.Unit > 10 && o.Kind == OpsKind.FallBack)); a = Play("", foe: 700f, lose: 1); N($"0 with today's 0.6 and 1.5 against 700: nobody does ({S(a.all, OpsKind.FallBack)}): the server's numbers pull holders out earlier", !a.all.Any(o => o.Kind == OpsKind.FallBack));
        a = Play(On, plus: false); var b = Play("", plus: false); N("the ordinary bots: as today", S(a.all, OpsKind.FallBack) == S(b.all, OpsKind.FallBack) && a.g.Stayed == 0);
        a = Play(On, units: u => { u.RemoveAll(q => q.Id <= 2); }, lose: 3); N($"1: squads alone: nobody falls back, he is not told of a beaten wave ({a.g.State}, {a.g.FallBacks})", a.g.FallBacks == 0 && a.g.Wave.Count == 3 && a.g.Stayed == 3);
        a = Play(On, units: u => u.Add(Squad(10, 1200f)), passes: 3); N("1: a squad 800 off goes into the zone, not to the gathering point", a.g.Wave.Contains(10)); a = Play(On, units: u => u.Add(Squad(10, 400f)), passes: 3); N("1: one 1,600 off does not walk there", !a.g.Wave.Contains(10));
        a = Play(On, units: u => u.Add(Ride(9, 900f)), passes: 3); N("1: a loaded ride is no squad on foot: with the vehicles", !a.g.Wave.Contains(9));
        a = Play(On, camp: true); N($"1: the vehicles gather behind their zone, not on another one ({a.g.MusterX:0}, {a.g.MusterZ:0})", a.g.Camp < 0 && MathF.Abs(a.g.MusterZ) < 50f);
        {   // infantry that was left behind: today's end at three times its strength
            int Post(string numbers, float foe, int owner = 1) { Set("\"leave_infantry\":4" + numbers); var zs = new List<OpsZone> { new() { Id = 1, X = 900, Owner = 1, Share = 0.2f }, new() { Id = 2, X = 2000, Owner = 1, Share = 0.5f, Points = 4 }, new() { Id = 3, X = 3600, Owner = -1, Share = 0.6f, Points = 4 } }; var us = new List<OpsUnit> { Tank(1), Tank(2), Squad(11), Squad(12), Squad(13), Squad(14) }; var es = new List<OpsEnemy>(); var g = new BattleGroup { Bot = 8, Plus = true, Zone = 2, Command = new OpsCommand { Zone = 3, Stance = "push", Until = 9999f, Insisted = true } }; void P(float t) => AiOps.Plan(g, us, es, zs, new(), 0, 0, t, t, (x, z) => (x, z)); P(500f); int first = g.Post.Count; es.Add(new() { X = 2000, Value = foe }); zs[1].Owner = owner; P(506f); return first == 2 ? g.Post.Count : -1; }
            N("0: the guard ends at three times its strength", Post("", 900f) == 0); N("1: it stays", Post("," + On, 900f) == 2); N("1: its zone is lost: over", Post("," + On, 900f, -1) == 0);
        }
        Tune.Reset();
    }
    // general_first (Virgil, NOTE192; Osama 28 Dec 2026: "the commander listens to the general"): 8A of ten units of 150 attacks Charlie, half of it is lost, 1,500 stand there. what: his answer once he is asked; null: he says nothing
    static void First()
    {
        void N(string what, bool ok) => Check("Q9 general first", ok, what); string Tuned(string a, float wait) => $"{{\"tune\":{{\"general_first\":{wait}}},{a[1..]}";
        (World w, float t) Beaten(float wait, string what, int left = 5, float foe = 1500f)
        {
            var w = new World(true, 54, 1700, 0, 10); string answer = Job("8A", "Charlie", "take"); w.Reply = s => { bool asked = JsonDocument.Parse(s).RootElement.GetProperty("decide").EnumerateArray().Any(d => d.GetProperty("what").GetString()!.Contains("until you answer")); return Tuned(asked && what != null ? what : asked ? Nothing : answer, wait); };
            w.Run(30); if (w.A.Wave.Count == 0) N("(set up: the group attacks)", false); answer = Nothing; foreach (var (u, _) in w.Units) { u.X = 1950; } w.Run(12); w.Units.RemoveAll(q => q.u.Id > left); w.Es.Add(new OpsEnemy { X = 2100, Z = 0, Value = foe, Kind = "tank" }); float t = w.T; return (w, t);
        }
        var (w, t) = Beaten(0f, null); w.Run(7); N($"0, as today: it falls back at once ({w.A.State})", w.A.FallBacks == 1 && w.Asked("8A", t).All(q => !q.what.Contains("until you answer")));
        (w, t) = Beaten(8f, null); w.Run(7); var q1 = w.Asked("8A", t); N($"8: he is asked and it goes on ({Say(q1)})", w.A.FallBacks == 0 && w.A.Wave.Count == 5 && q1.Count > 0 && q1[0].what.Contains("being beaten") && q1[0].t - t <= 6.1f); w.Run(14); N($"no answer: after the seconds it falls back as today ({w.A.State}, {w.A.FirstOut})", w.A.FallBacks == 1 && w.A.FirstOut == 1);
        (w, t) = Beaten(8f, Job("8A", "Charlie", "take")); w.Run(40); N($"he says take again: it stays, he is asked once ({w.A.AskedFirst} times, {w.A.FallBacks} falls)", w.A.FallBacks == 0 && w.A.AskedFirst == 1 && w.A.FirstOut == 0); w.Units.RemoveAll(q => q.u.Id > 2); w.Run(10); N($"more of it is lost: he is asked again ({w.A.AskedFirst})", w.A.AskedFirst == 2 && w.A.FallBacks == 0);
        (w, t) = Beaten(8f, Job("8A", "Charlie", "fall_back")); w.Run(14); N($"he says fall back: it does ({w.A.State})", w.A.FallBacks == 1 && w.A.FirstOut == 0 && w.A.Command?.Stance == "retreat");
        (w, t) = Beaten(8f, Job("8A", "Bravo", "take")); w.Run(20); N($"another zone: it goes there ({w.Zone(w.A)})", w.Zone(w.A) == "Bravo" && w.A.FallBacks == 0);
        (w, t) = Beaten(0f, null, 1, 300f); w.Run(20); N($"the last unit alone, 0: it goes back ({w.A.FallBacks})", w.A.FallBacks >= 1);
        (w, t) = Beaten(8f, Job("8A", "Charlie", "take"), 1, 200f); w.Run(40); N($"8 and take again: it goes on, asked {w.A.AskedFirst} time(s)", w.A.FallBacks == 0 && w.A.AskedFirst is 1 or 2);
        {   // the enemy is gone before he has answered: nothing is waiting any more
            (w, t) = Beaten(8f, null); w.Run(7); w.Es.Clear(); w.Run(20); N($"the enemy is gone: no fall back, the question is over ({w.A.AskSince})", w.A.FallBacks == 0 && w.A.AskSince < 0f && w.A.FirstOut == 0);
        }
        {   // too weak to go in: today it gathers and says nothing; with the number he is asked once, and his word sends it
            (World w, float t) Weak(float wait, string what) { var v = new World(true, 55, 800, 0); v.Es.Add(new OpsEnemy { X = 2000, Z = 0, Value = 1200, Kind = "tank" }); v.Reply = s => Tuned(JsonDocument.Parse(s).RootElement.GetProperty("decide").EnumerateArray().Any(d => d.GetProperty("what").GetString()!.Contains("it gathers for your order")) ? what ?? Nothing : v.T < 60f ? Job("8A", "Charlie", "take") : Nothing, wait); v.Run(12); foreach (var (u, _) in v.Units) { u.X = v.A.MusterX; u.Z = v.A.MusterZ; } return (v, v.T); }
            var (g, at) = Weak(0f, null); g.Run(60); N($"gathers, 0: nobody asks him in the first minute ({g.A.State})", g.A.State.StartsWith("gathers") && g.Asked("8A", at).Count == 0 && g.A.Launches == 0);
            (g, at) = Weak(8f, null); g.Run(60); N($"gathers, 8, no answer: asked once, it waits ({g.A.State}; {g.A.AskedFirst})", g.A.State.StartsWith("gathers") && g.A.AskedFirst == 1 && g.A.Launches == 0 && g.Asked("8A", at - 12f).Any(q => q.what.Contains("too weak")));
            (g, at) = Weak(8f, Job("8A", "Charlie", "take")); g.Run(20); N($"gathers, 8, take again: it goes in ({g.A.State}, {g.A.Launches})", g.A.Launches == 1); (g, at) = Weak(8f, Job("8A", "Bravo", "take")); g.Run(20); N($"gathers, 8, another zone: there, and not blindly ({g.Zone(g.A)}, {g.A.GoNow})", g.Zone(g.A) == "Bravo" && !g.A.GoNow); (g, at) = Weak(8f, Job("8A", "Charlie", "fall_back")); g.Run(20); N($"gathers, 8, fall back: nothing is open any more ({g.A.AskSince})", g.A.Launches == 0 && g.A.AskSince < 0f);
        }
        {   // what he is told (NOTE192, B2 and B3)
            string Lines(World v, float since) => string.Join(" | ", v.Heard.Where(h => h.t >= since).SelectMany(h => JsonDocument.Parse(h.state).RootElement.GetProperty("events").EnumerateArray().Select(e => e.GetString())).Distinct());
            string Odd(float wait) { var v = With("Bravo", 800, -600); v.Reply = _ => Tuned("{\"plan\":\"test\",\"jobs\":[" + One("8A", "Nowhere", "take") + "," + One("8A", "Delta", "take") + "," + One("8B", "Charlie", "take", ",\"units\":{\"Inf\":2}") + "],\"fires\":[{\"zone\":\"Bravo\"},{\"zone\":\"Charlie\"},{\"zone\":\"Delta\"},{\"zone\":\"Hotel\"}]}", wait); float at = v.T; v.Run(50); return Lines(v, at); }
            string o = Odd(0f); N($"0: silent as today ({o})", !o.Contains("dropped") && !o.Contains("not made")); o = Odd(8f); N($"8: unknown zone, not asked, shells beyond three ({o})", o.Contains("not understood") && o.Contains("not in \"decide\"") && o.Contains("shells dropped: Hotel"));
            string Made(bool told) { var a = new BotForces(); a.Init(8, true); var ps = new List<ForcePiece>(); void P(int id, AiRole k, bool free, string why, float reach = 99999f) { var p = new ForcePiece { Id = id, Free = free, Why = why, Reach = reach, X = 500 }; p.Add(k); ps.Add(p); } for (int i = 1; i <= 4; i++) P(i, AiRole.Armor, true, ""); P(11, AiRole.AT, true, ""); P(12, AiRole.AT, false, "on watch"); P(13, AiRole.AT, false, "in repair"); P(14, AiRole.Inf, true, ""); P(15, AiRole.Inf, true, ""); P(16, AiRole.Inf, true, "", 100f); a.G[1].Zone = 3; a.Want[1] = new() { [AiRole.AT] = 4, [AiRole.Inf] = 3 }; a.Tell.Add(1); a.Assign(ps, _ => (0f, 0f), null, told ? _ => false : null); a.Assign(ps, _ => (0f, 0f), null, told ? _ => false : null); return string.Join(" | ", a.Said); }
            o = Made(false); N("0: a group with fewer units than named: silent", o == ""); o = Made(true); N($"8: told once, with the reasons ({o})", o.Contains("got 3 of the 7") && o.Contains("AT 1 of 4") && o.Contains("1 on watch") && o.Contains("1 in repair") && o.Contains("too far") && o.Contains("8A keeps 7") && !o.Contains(" | "));
            (int left, string said) Small(bool on, bool holds) { var a = new BotForces(); a.Init(8, true); var ps = Enumerable.Range(1, 6).Select(i => { var p = new ForcePiece { Id = i }; p.Add(i > 5 ? AiRole.AT : AiRole.Armor); return p; }).ToList(); a.Want[1] = new() { [AiRole.AT] = 3 }; a.Set(6, 1); a.Assign(ps, _ => (0f, 0f), null, on ? _ => holds : null); return (ps.Count(p => a.Of(p.Id) == 1), string.Join(" | ", a.Said)); }
            var c = Small(false, true); N($"one team left, 0: back to A ({c.left})", c.left == 0 && c.said == ""); c = Small(true, true); N($"8, it holds a zone of ours: it stays a group ({c.left})", c.left == 1); c = Small(true, false); N($"8, elsewhere: back to A, told ({c.said})", c.left == 0 && c.said.Contains("8B joined 8A: 1 unit(s) left"));
            int Weakling(float wait, int owner) { var v = Rich(10, 200f, 0); v.Reply = _ => Tuned(v.T < 68f || !v.Army.Want.ContainsKey(1) ? Two(One("8A", "Bravo", "take"), One("8B", "Charlie", "hold", ",\"units\":{\"Armor\":1,\"Inf\":2}")) : Nothing, wait); v.A.FallBacks++; v.Army.Want[1] = new() { [AiRole.Inf] = 3 }; foreach (var (u, k) in v.Units.Where(q => q.k == AiRole.Inf).Take(3)) { v.Army.Set(u.Id, 1); u.Value = 60f; } v.Zones[2].Owner = owner; v.B.Zone = 3; v.B.Command = new OpsCommand { Zone = 3, Stance = "hold", Until = float.MaxValue, Insisted = true }; float at = v.T; int kept = 0; for (int i = 0; i < 9; i++) { v.Reply = _ => Tuned(Nothing, wait); v.Run(10); if (v.Army.Want.ContainsKey(1)) kept = (int)(v.T - at); } return kept; }
            int s0 = Weakling(0f, 1), s1 = Weakling(8f, 1), s2 = Weakling(8f, 0); N($"180 points for 90 s on a zone of ours: 0 gives it up ({s0} s), 8 does not ({s1} s); on a zone that is not ours it does ({s2} s)", s0 < 80 && s1 >= 90 && s2 < 80);
        }
        {   // a neutral zone: held squads stay until it is the enemy's
            BattleGroup Held(int then) { Tune.Reset(); using var j = JsonDocument.Parse("{\"tune\":{\"hold_stays\":1}}"); Tune.Read(j.RootElement, _ => { }); var zs = new List<OpsZone> { new() { Id = 1, X = 900, Owner = 1, Share = 0.2f }, new() { Id = 2, X = 2000, Owner = 1, Share = 0.5f } }; var us = Enumerable.Range(1, 4).Select(i => new OpsUnit { Id = i, X = 2000, Z = 20 * i, Value = 80, Foot = true, Squads = 1 }).ToList(); var es = new List<OpsEnemy>(); var g = new BattleGroup { Bot = 8, Plus = true, Free = true, Zone = 2, Command = new OpsCommand { Zone = 2, Stance = "hold", Until = 9999f, Insisted = true } }; void P(float x) => AiOps.Plan(g, us, es, zs, new(), 0, 0, x, x, (a, b) => (a, b)); for (float x = 500f; x < 520f; x += 6f) P(x); zs[1].Owner = then; us.RemoveRange(1, 2); es.Add(new() { X = 2100, Value = 900 }); P(530f); return g; }
            var n = Held(0); N($"hold_stays, the zone is nobody's now: they stay ({n.State})", n.FallBacks == 0 && n.Wave.Count == 2); n = Held(-1); N($"it is the enemy's: the old rule ({n.State})", n.FallBacks == 1); Tune.Reset();
        }
        Tune.Reset();
    }
    // zones at home, the small group he names (Virgil, NOTE196; live match of 28 Dec 2026)
    static void Home()
    {
        void N(string what, bool ok) => Check("Q10 zones at home", ok, what); void Set(string numbers) { Tune.Reset(); if (numbers == "") return; using var j = JsonDocument.Parse($"{{\"tune\":{{{numbers}}}}}"); Tune.Read(j.RootElement, _ => { }); }
        World At(string numbers, string taker, int owner = 0) { Set(numbers); var w = With("Bravo", 1500, -900, 60f, 10, 200f, true); w.Zones[0].Owner = owner; w.Zones[0].Taker = taker; w.Answer = Nothing; if (numbers != "") w.Reply = _ => $"{{\"tune\":{{{numbers}}},{w.Answer[1..]}"; w.Army.Seen = w.Units.Select(q => { var p = new ForcePiece { Id = q.u.Id, X = q.u.X, Z = q.u.Z, Value = q.u.Value, Free = !w.Out.Contains(q.u.Id) }; p.Count[q.k] = 1; return p; }).ToList(); w.Run(20); return w; }
        JsonElement Hotel(World w) => JsonDocument.Parse(w.State).RootElement.GetProperty("zones").EnumerateArray().First(z => z.GetProperty("zone").GetString() == "Hotel"); bool Has(JsonElement z, string k) => z.TryGetProperty(k, out _);
        var w = At("", null); N("cap_home 0: nothing new in the state", !Has(Hotel(w), "no_group") && !Has(Hotel(w), "taker") && !w.Event("nobody of ours is on the way")); w = At("", ""); N("nobody goes to an empty zone at home: he is told at once", Has(Hotel(w), "no_group") && w.Event("Hotel is on our side, 2 points, nobody's"));
        w = At("", "Ifv of bot 8, 1.2 km away"); N("one is on its way: he reads which", Hotel(w).GetProperty("taker").GetString() == "Ifv of bot 8, 1.2 km away" && !Has(Hotel(w), "no_group") && !w.Event("nobody of ours is on the way"));
        w = At("", null); w.Run(17, "{\"plan\":\"test\",\"jobs\":[],\"override\":" + One("8A", "Hotel", "take") + "}"); N($"general_first 0: his order for the empty zone at home is refused once ({w.A.Ask})", w.A.Command?.Zone != 1 && w.A.Ask?.StartsWith("refused") == true); w = At("\"general_first\":8", null); w.Run(17, "{\"plan\":\"test\",\"jobs\":[],\"override\":" + One("8A", "Hotel", "take") + "}"); N($"8: it stands ({World.Names[w.A.Command?.Zone ?? 0]})", w.A.Command?.Zone == 1);
        // three units of 200 where a group needs 700
        const string Three = ",\"units\":{\"Inf\":3}"; string Both = "{\"plan\":\"test\",\"jobs\":[],\"override\":" + One("8B", "Charlie", "take", Three) + "}";
        w = At("\"group_worth\":700", null); w.Run(17, Both); N("a group of 600 that he names, 700 is the least: refused today", !w.Army.Want.ContainsKey(1)); w = At("\"group_worth\":700,\"general_first\":8", null); w.Run(17, Both); w.Answer = Nothing; w.Run(16); N("general_first 8: it is made, and he is told what it is worth", w.Army.Want.ContainsKey(1) && w.Event("8B is made as you ordered, with 600 points"));
        // V199: 8B holds a zone of ours with vehicles; he answers "hold it with two squads". Until now thrown away without a word, then "no answer for 8B"
        World Guard(string numbers) { var v = At(numbers, null, 1); v.Zones[1].Owner = 1; v.Run(17, "{\"plan\":\"test\",\"jobs\":[],\"override\":" + One("8B", "Bravo", "hold", ",\"units\":{\"Armor\":1,\"Ifv\":1,\"Inf\":2}") + "}"); v.Assign(); v.B.Zone = 2; v.B.Ask = "ours and quiet"; v.B.AskAt = v.T; v.Run(17, "{\"plan\":\"test\",\"jobs\":[" + One("8B", "Bravo", "hold", ",\"units\":{\"Inf\":2}") + "]}"); v.Assign(); return v; }
        int Of(World v, AiRole k) => v.Units.Count(q => q.k == k && v.Army.Of(q.u.Id) == 1); w = Guard("\"group_worth\":300"); N($"general_first 0: a guard of two squads is not taken ({Of(w, AiRole.Inf)} squads, {Of(w, AiRole.Armor)} tank)", Of(w, AiRole.Armor) == 1);
        w = Guard("\"group_worth\":300,\"general_first\":8"); N($"8: 8B is two squads, its vehicles are back in 8A ({Of(w, AiRole.Inf)} squads, {Of(w, AiRole.Armor)} tank, {Of(w, AiRole.Ifv)} IFV)", Of(w, AiRole.Inf) == 2 && Of(w, AiRole.Armor) == 0 && Of(w, AiRole.Ifv) == 0 && w.B.Command?.Stance == "hold" && w.B.Command.Zone == 2); w.Answer = Nothing; w.Run(80); w.Assign(); N($"and stays that after 80 s ({Of(w, AiRole.Inf)} squads, {w.B.Command?.Stance}, {string.Join(" / ", w.Log.TakeLast(4))}, {w.B.Ask})", Of(w, AiRole.Inf) == 2);
        {   // lanes: Parnu, our spawn on the right, the enemy's on the left (match 70d8a2ca)
            var ps = new (string n, float x, float z, float share)[] { ("Lima", 4577, 1615, 0.8f), ("Kilo", 7347, 2293, 0.2f), ("Juliett", 5274, 1725, 0.7f), ("India", 6877, 1646, 0.3f), ("Hotel", 4424, 2606, 0.8f), ("Golf", 7493, 3348, 0.2f), ("Foxtrot", 4994, 3403, 0.7f), ("Echo", 6619, 3517, 0.3f), ("Delta", 6125, 1378, 0.5f), ("Charlie", 6067, 2291, 0.5f), ("Bravo", 5737, 2970, 0.5f), ("Alpha", 5706, 4307, 0.5f) };
            var zs = ps.Select((p, i) => new OpsZone { Id = i, X = p.x, Z = p.z, Share = p.share }).ToList(); var la = AiOps.Lanes(zs, (9400, 2700), (3000, 2700)); string L(string n) { int i = Array.FindIndex(ps, p => p.n == n); return $"{ps[la[i].lane].n} {la[i].order}"; }
            Check("Q12 lanes", L("Golf") == "Bravo 1" && L("Echo") == "Bravo 2" && L("Bravo") == "Bravo 3" && L("Foxtrot") == "Bravo 4" && L("India") == "Delta 1" && L("Lima") == "Delta 4" && L("Alpha") == "Alpha 1" && L("Kilo") == "Charlie 1", string.Join(", ", ps.Select(p => $"{p.n}: {L(p.n)}")));
            var names = AiOps.LaneNames(zs, (9400, 2700), (3000, 2700)); int Near(int zone, float x, float z) => AiOps.GroupLane(la, names, zs, zone, x, z, (9400, 2700), (3000, 2700)); int echo = Array.FindIndex(ps, p => p.n == "Echo"), hotel = Array.FindIndex(ps, p => p.n == "Hotel");
            Check("Q12 lanes", ps[Near(hotel, 4424, 2700)].n == "Charlie" && ps[Near(echo, 4424, 2700)].n == "Bravo", "a group on Hotel, near the border, stands in Hotel's lane; one that only passes there by its place");
            var v = At("", null); Check("Q12 lanes", !v.State.Contains("lane"), "0: nothing new in the state"); v = At("\"lanes_told\":1", null); v.Run(34); Check("Q12 lanes", v.State.Contains("\"lane\":\"Bravo\",\"lane_order\":"), "1: every zone and group has one");
        }
        {   // lane_join: the group whose zone is in the lane; the count of the drives across (V204)
            var gs = new List<(int, int, float, bool)> { (0, 10, 3000f, true), (1, 20, 1500f, true), (2, 20, 900f, false), (3, 30, 500f, true) };
            Check("Q13 own lane", AiOps.LaneGroup(0, 20, gs) == 1 && AiOps.LaneGroup(0, 10, gs) == 0 && AiOps.LaneGroup(0, 40, gs) == -1, "8B goes for its lane: it joins 8B, not the small guard 8C; 8A is in its lane: it stays; no group there: as today");
            string Drive(Action<LaneDrives> before, bool repairs = false, int group = 0, int zone = 1, bool his = false, float t0 = 300f, bool along = false) { var d = new LaneDrives(); before?.Invoke(d); string got = ""; for (int i = 0; i <= 14; i++) { float w = Math.Min(i, 10) * 80f; bool late = i >= 2; got += d.See(7, t0 + 5f * i, along ? w : 0f, along ? 0f : w, late ? group : 0, late ? zone : 1, repairs, his, (1f, 0f)); } return got; }
            Check("Q13 own lane", Drive(null) == "joins_group" && Drive(null, repairs: true) == "to_repair" && Drive(null, group: 1) == "other_group" && Drive(null, zone: 2) == "code_zone" && Drive(null, zone: 2, his: true) == "his_order" && Drive(null, t0: 20f) == "opening" && Drive(null, along: true) == "" && Drive(d => d.See(7, 290f, 0f, 0f, 0, 1, true, false, (1f, 0f))) == "from_repair", "a drive of 1.6 km across is counted once, by its cause; one forward is not");
        }
        Check("Q11 tank backs off", AiOps.BacksOff(0.65f, 0.7f, 99f) && AiOps.BacksOff(0.9f, 0.7f, 4f) && !AiOps.BacksOff(0.9f, 0.7f, 12f), "under 70 %, or hit in the last 10 s; a healthy one fights on");
        Tune.Reset(); w = At("", null); w.Gen.Score = () => new { ours = 12, theirs = 6, round = 2, next_payout_in = 20 }; w.Run(16); N("the score is in the state", JsonDocument.Parse(w.State).RootElement.TryGetProperty("score", out _));
        if (Environment.GetEnvironmentVariable("STATE") is { Length: > 0 } file) { w.Zones[0].Taker = "Ifv of bot 8, 1.2 km away"; w.Run(16); System.IO.File.WriteAllText(file, w.State); } Tune.Reset();
    }
    // a guard that is refused (guard_refused) and what a new group is counted by (split_moves). 8A of ten units of 200 stands on Bravo, which is ours and quiet: two tanks, four squads, two anti-tank teams, two IFVs
    static void Refused()
    {
        void N(string what, bool ok) => Check("Q6 refused guard", ok, what); void Set(string numbers) { Tune.Reset(); if (numbers == "") return; using var j = JsonDocument.Parse($"{{\"tune\":{{{numbers}}}}}"); Tune.Read(j.RootElement, _ => { }); }
        World Bravo(string numbers, bool watch = false) { Set(numbers); var w = With("Bravo", 2000, -1500, 60f, 10, 200f, true); w.Zones[1].Owner = 1; w.Answer = Nothing; if (numbers != "") w.Reply = _ => $"{{\"tune\":{{{numbers}}},{w.Answer[1..]}"; if (watch) foreach (var (u, k) in w.Units) if (k == AiRole.AT) w.Out.Add(u.Id); Pieces(w); w.Run(7); w.A.FallBacks++; w.Run(1); return w; }
        void Pieces(World w) => w.Army.Seen = w.Units.Select(q => { var p = new ForcePiece { Id = q.u.Id, X = q.u.X, Z = q.u.Z, Value = q.u.Value, Free = !w.Out.Contains(q.u.Id) }; p.Count[q.k] = 1; return p; }).ToList();
        string Leaves(string units, string to = "Charlie") => Two(One("8A", to, "take"), One("8B", "Bravo", "hold", units)); const string Small = ",\"units\":{\"Inf\":1}", Two2 = ",\"units\":{\"AT\":1,\"Inf\":1}", Big = ",\"units\":{\"AT\":2,\"Inf\":2}"; string Zone(World w) => World.Names[w.A.Command?.Zone ?? 0];
        var w = Bravo(""); w.Run(6, Leaves(Two2)); N($"0: 8A drives on, the guard is not made ({Zone(w)})", Zone(w) == "Charlie" && !w.Army.Want.ContainsKey(1));
        w = Bravo("\"guard_refused\":2"); w.Run(6, Leaves(Two2)); N($"2: it stays ({Zone(w)}) and is asked again", Zone(w) == "Bravo" && w.A.Ask != null && w.A.Ask.Contains("the guard for it was refused")); w.Answer = Nothing; w.Run(16); N("he reads why", w.Asked("8A").Any(q => q.what.Contains("the guard for it was refused: a group needs 3 units")));
        w = Bravo("\"guard_refused\":2"); int held = 0; for (int i = 0; i < 6 && Zone(w) == "Bravo"; i++) { w.Run(16, Leaves(Small)); if (Zone(w) == "Bravo") held++; } N($"the same answer again and again: it stays {held} times, then it goes ({Zone(w)})", held >= 1 && Zone(w) == "Charlie" && w.A.GuardRefused == 0);
        w = Bravo("\"guard_refused\":2"); w.Run(6, Leaves(Big)); N($"a guard that is big enough: both are done ({Zone(w)})", Zone(w) == "Charlie" && w.Army.Want.ContainsKey(1) && w.B.Command?.Zone == 2); w = Bravo("\"guard_refused\":2"); w.Run(6, Two(One("8A", "Charlie", "take"), One("8B", "Delta", "hold", Two2))); N($"a refused group for another zone does not hold it back ({Zone(w)})", Zone(w) == "Charlie");
        w = Bravo("\"guard_refused\":2"); w.Run(6, Two(One("8A", "Hotel", "fall_back"), One("8B", "Bravo", "hold", Two2))); N("falling back is always allowed", w.A.Command?.Stance == "retreat"); w = Bravo("\"guard_refused\":2"); w.Zones[1].Owner = -1; w.Run(6, Leaves(Two2)); N($"the zone is not ours: no guard, it goes ({Zone(w)})", Zone(w) == "Charlie");
        // guard_job: 8A of four squads and teams holds Bravo; Charlie is the nearest zone that is not at home (1,500), Delta is 3,000 off
        string Job1(string numbers, string answer, bool tank = false, bool second = false)
        {
            var w = Bravo(numbers); w.Units.RemoveAll(q => q.k is AiRole.Armor or AiRole.Ifv && !(tank && q.k == AiRole.Armor)); w.A.Command = new OpsCommand { Zone = 2, Stance = "hold", Until = float.MaxValue, At = w.T, Insisted = true };
            if (second) { var l = w.Units.Where(q => q.k == AiRole.Inf).Take(3).ToList(); w.Army.Want[1] = new() { [AiRole.Inf] = 3 }; foreach (var q in l) w.Army.Set(q.u.Id, 1); w.B.Zone = 2; w.B.Command = new OpsCommand { Zone = 2, Stance = "hold", Until = float.MaxValue, At = w.T, Insisted = true }; }
            w.A.Ask = "ours and quiet"; w.A.AskAt = w.T; w.Run(6, answer); return $"{Zone(w)} {w.A.Command?.Stance}{(w.A.Ask?.StartsWith("refused") == true ? " asked again" : "")}";
        }
        const string G1 = "\"guard_job\":1"; string far = Job("8A", "Delta", "take"), next = Job("8A", "Charlie", "hold"); string j = Job1("", far); N($"guard_job 0: a guard is sent off ({j})", j == "Delta push"); j = Job1(G1, far); N($"1: it stays and he is asked again ({j})", j == "Bravo hold asked again"); j = Job1(G1, next); N($"the next zone, but nobody else on Bravo: it stays ({j})", j == "Bravo hold asked again");
        j = Job1(G1, next, second: true); N($"the next zone, 8B holds Bravo: it creeps up ({j})", j == "Charlie hold"); j = Job1(G1, Job("8A", "Charlie", "take"), second: true); N($"not to attack it ({j})", j == "Bravo hold asked again"); j = Job1(G1, Job("8A", "Delta", "hold"), second: true); N($"not two zones on ({j})", j == "Bravo hold asked again");
        j = Job1(G1, Job("8A", "Bravo", "hold")); N($"hold again: done ({j})", j == "Bravo hold"); j = Job1(G1, Job("8A", "Hotel", "fall_back")); N($"falling back is allowed ({j})", j == "Hotel retreat"); j = Job1(G1, far, tank: true); N($"a group with a tank is no guard ({j})", j == "Delta push");
        // two of the four units he names stand on watch
        w = Bravo("", true); w.Run(6, Leaves(Big)); N("split_moves 0: both teams are on watch, the guard is allowed all the same", w.Army.Want.ContainsKey(1)); w = Bravo("\"split_moves\":1", true); w.Run(6, Leaves(Big)); N("1: refused, two squads are no group", !w.Army.Want.ContainsKey(1)); w.Answer = Nothing; w.Run(16); N("he is told what can move", w.Event("of these units 2 worth 400 can change group now"));
        w = Bravo("\"split_moves\":1"); w.Run(6, Leaves(Big)); N("1: nobody on watch: allowed", w.Army.Want.ContainsKey(1));
        w = Bravo("\"split_moves\":1,\"split_watch\":1", true); foreach (var p in w.Army.Seen) if (!p.Free) p.Watches = 2; w.Run(6, Leaves(Big)); N("split_watch 1: the teams on watch at Bravo count for a guard of Bravo", w.Army.Want.ContainsKey(1)); w.Army.Assign(w.Army.Seen, n => (2000f, -1500f)); N("and they are in it", w.Units.Where(q => w.Army.Of(q.u.Id) == 1).Select(q => q.k).OrderBy(k => k).SequenceEqual(new[] { AiRole.Inf, AiRole.Inf, AiRole.AT, AiRole.AT }.OrderBy(k => k)));
        w = Bravo("\"split_moves\":1,\"split_watch\":1", true); foreach (var p in w.Army.Seen) if (!p.Free) p.Watches = 3; w.Run(6, Leaves(Big)); N("teams that watch another zone do not", !w.Army.Want.ContainsKey(1));
        // what A keeps: 1,000 of 2,000 sit in houses. Three squads and a team leave, 200 can move and 1,000 are in houses
        bool Houses(string numbers) { var w = Bravo(numbers); foreach (var (u, _) in w.Units.Skip(5)) w.Out.Add(u.Id); w.Run(7); Pieces(w); foreach (var p in w.Army.Seen) if (w.Out.Contains(p.Id)) { p.House = true; p.Free = true; } w.A.FallBacks++; w.Run(1); w.Run(6, Leaves(",\"units\":{\"AT\":1,\"Inf\":2}")); return w.Army.Want.ContainsKey(1); }
        N("A of 2,000 with half of it in houses gives a guard of 600: today no, with split_moves 1 yes", !Houses("") && Houses("\"split_moves\":1")); Tune.Reset();
    }
    // the hunt that ends when the helicopter is gone, and what the log says of an anti-radar missile (PlaneRules; Virgil, NOTE147)
    static void Ends()
    {
        void N(string what, bool ok) => Check("Q1 quiet", ok, what);
        N("0: no hunt ends by time, a sighting counts 12 s, as today", !PlaneRules.HuntOver(0f, true, 500f) && PlaneRules.HuntFresh(0f) == 12f); N("30: back after 30 s without a helicopter, not before", PlaneRules.HuntOver(30f, true, 30f) && !PlaneRules.HuntOver(30f, true, 29f) && PlaneRules.HuntFresh(30f) == 12f);
        N("a squad that hunts nothing has nothing to end", !PlaneRules.HuntOver(30f, false, 500f)); N("5: a sighting older than that starts no new hunt either", PlaneRules.HuntOver(5f, true, 6f) && PlaneRules.HuntFresh(5f) == 5f);
        void M(string want, bool down, int type, bool own, bool dead, bool radar) { var got = PlaneRules.MissileEnd(down, type, own, dead, radar); Check("Q1 missile end", got == want, $"down {down}, type {type}, own {own}, target dead {dead}, radar {radar}: {got}"); }
        M("shot down", true, -1, false, false, true); M("shot down", false, 100, false, true, false); M("hit", false, 3, true, true, false); M("hit", false, -1, true, false, true); M("hit another unit", false, 3, false, false, true);
        M("target gone", false, 1, false, true, false); M("radar off", false, 1, false, false, false); M("hit the ground", false, 1, false, false, true); M("ran out", false, 0, false, false, true); M("ran out", false, -1, false, false, true);
    }
    // short-range AA after a helicopter (PlaneRules.HuntPlace; Virgil, NOTE145). Our spawn at 0,0, the wave at 3000,0, the enemy to the right
    static void Hunt()
    {
        void N(string what, bool ok) => Check("H1 hunt", ok, what); static float D(float a, float b, float c, float d) => MathF.Sqrt((a - c) * (a - c) + (b - d) * (b - d)); float x, z; var none = new List<(float x, float z)>();
        bool At(float hx, bool vehicle, float reach, List<(float x, float z)> foes) => PlaneRules.HuntPlace(hx, 0f, 2500f, 0f, 0f, 0f, 3000f, 0f, vehicle, reach, foes, vehicle ? 700f : 450f, out x, out z);
        N("a helicopter over our own wave, nobody near: 600 from it", At(3100f, true, 1000f, none) && MathF.Abs(x - 2500f) < 1f); N("a vehicle stays 150 behind the wave", At(3500f, true, 1000f, none) && x <= 2850f && x > 2740f); N("a squad may go up to 600 from it", At(3500f, false, 1000f, none) && MathF.Abs(x - 2900f) < 1f);
        var foes = new List<(float x, float z)> { (3300f, 100f), (3500f, -200f) }; N("back from known ground enemies: a vehicle 700, still in reach", At(3400f, true, 1000f, foes) && foes.All(f => D(f.x, f.z, x, z) >= 700f) && D(x, z, 3400f, 0f) <= 1000f); float vx = x; N("a squad 450", At(3400f, false, 1000f, foes) && foes.All(f => D(f.x, f.z, x, z) >= 450f) && x >= vx);
        N("no such place within its reach: no hunt", !At(3900f, true, 1000f, foes) && !At(4500f, false, 1000f, none.Append((4000f, 0f)).Append((3700f, 0f)).ToList())); N("no figure for its reach: 900", At(3500f, true, 0f, none) && D(x, z, 3500f, 0f) <= 900f);
        // Osama's Daugavpils match: the MML drove to 252 from a ground unit with none of ours nearer to the enemy
        var line = new List<(float x, float z)> { (3250f, 0f), (3400f, 300f), (3350f, -250f) }; bool go = At(3300f, true, 1000f, line); N($"a helicopter over the enemy's line 300 from ours: {(go ? $"{x:0}, {line.Min(f => D(f.x, f.z, x, z)):0} from the nearest" : "no hunt")}", !go || line.All(f => D(f.x, f.z, x, z) >= 700f) && x <= 2850f);
    }
    // the direct orders of the server (AiDirect.cs; Osama 27 Dec 2026: "override and control everything down to individual unit micro"): what is read, what is refused, a wave now, a unit into another group
    static void Orders()
    {
        void N(string what, bool ok) => Check("D1 direct", ok, what); var box = new DirectBox(); var said = new List<(string id, string state, string why)>(); void Read(string json) { using var j = System.Text.Json.JsonDocument.Parse(json); box.Read(j.RootElement, (a, b, c) => said.Add((a, b, c))); }
        Read(Nothing); N("an answer without orders: nothing", box.Orders.Count == 0 && !box.Units && box.Beat == 0f && said.Count == 0);
        Read("{\"units\":true,\"direct_beat\":9,\"direct\":[{\"id\":\"a\",\"units\":[101,102,102],\"do\":\"attack_move\",\"x\":5300,\"z\":1700,\"for\":9999},{\"id\":\"a\",\"units\":[101],\"do\":\"stop\"},{\"id\":\"b\",\"group\":\"9a\",\"do\":\"SMOKE\"},{\"units\":[7],\"do\":\"release\"}]}");
        N($"three orders, the second \"a\" is the same one", box.Orders.Count == 3 && box.Orders[0].Units.Count == 2 && box.Orders[0].X == 5300 && box.Orders[0].For == 600f && box.Orders[1].Do == "smoke" && box.Orders[1].Group == "9A" && box.Orders[2].Id != "" && said.Count == 0); N("the list of units on, a beat of 5 s at most, the last id", box.Units && box.Beat == 5f && box.LastId == "b");
        box.Orders.Clear(); Read("{\"direct\":[{\"id\":\"c\",\"units\":[1],\"do\":\"dance\"},{\"id\":\"d\",\"do\":\"stop\"},{\"id\":\"e\",\"units\":[1],\"do\":\"move\"},{\"id\":\"f\",\"units\":[1],\"do\":\"attack\"},{\"id\":\"g\",\"units\":[1],\"do\":\"altitude\",\"to\":\"up\"},{\"id\":\"h\",\"units\":[1],\"do\":\"capture\",\"x\":1,\"z\":1},{\"id\":\"i\",\"units\":[1],\"do\":\"move\",\"x\":\"5300\",\"z\":1}],\"wave\":{\"id\":\"j\"},\"assign\":[{\"id\":\"k\",\"group\":\"8B\"}]}");
        N($"each wrong one refused with its reason: {string.Join(" / ", said.Select(s => s.id + " " + s.why))}", box.Orders.Count == 0 && said.Count == 9 && said.All(s => s.state == "refused") && said.Select(s => s.why).Distinct().Count() >= 7); N("no beat in the last answer: off; the list stays on", box.Beat == 0f && box.Units); Read("{\"units\":false}"); N("and off", !box.Units);
        N("9A is group 0 of bot 9", DirectBox.Group("9A", out int bot, out int part) && bot == 9 && part == 0 && DirectBox.Group("10D", out bot, out part) && bot == 10 && part == 3 && !DirectBox.Group("9E", out _, out _) && !DirectBox.Group("A", out _, out _));
        var job = new DirectJob { Total = 3 }; string s0 = job.State; job.Done = 1; job.Not.Add("uid 5: aboard 9"); string s1 = job.State; job.Late = 1; N($"a job of three: {s0}, {s1}, {job.State}: {job.Why}", s0 == "running" && s1 == "running" && job.State == "done" && job.Why.Contains("1 of 3 done") && job.Why.Contains("aboard 9")); job = new DirectJob { Total = 1 }; job.Cut("uid 5: lost"); N("lost under way is no refusal", job.State == "expired"); job = new DirectJob { Total = 1 }; job.Not.Add("uid 5: no smoke charge"); N("a refusal", job.State == "refused");
        // a wave now: five units on the road, the enemy far too strong. share 0.4 = the two nearest
        World Now(float share) { var w = new World(true, 200f, 300, -200, 5, 150f); w.Zones[1].Owner = -1; w.Es.Add(new OpsEnemy { X = 2000, Z = -1500, Value = 3000 }); w.Run(13, Job("8A", "Bravo", "take")); if (share >= 0f) { w.A.WaveNow = share; w.A.WaveId = "w"; } w.Run(7); return w; }
        var a = Now(-1f); N($"without the order nobody goes: {a.A.State}", a.A.Wave.Count == 0 && a.A.WaveSaid == null); a = Now(0.4f); N($"40 % go at once: {a.A.WaveSaid?.what}", a.A.Wave.Count == 2 && a.A.WaveSaid is { ok: true, id: "w" } && a.A.WaveNow < 0f); a = Now(1f); N($"all of them: {a.A.WaveSaid?.what}", a.A.Wave.Count == 5);
        // units into another group: they stay there when the groups are sorted again
        var f = new BotForces(); f.Init(8, true); var ps = Enumerable.Range(1, 9).Select(i => { var p = new ForcePiece { Id = i, X = i * 10 }; p.Count[AiRole.Armor] = 1; return p; }).ToList(); foreach (int i in new[] { 1, 2, 3 }) f.Put(i, AiRole.Armor, 1); for (int i = 0; i < 3; i++) f.Assign(ps, _ => (0f, 0f)); N("three units put into B stay there", new[] { 1, 2, 3 }.All(i => f.Of(i) == 1) && Enumerable.Range(4, 6).All(i => f.Of(i) == 0)); f.Put(4, AiRole.Armor, 1); f.Assign(ps, _ => (0f, 0f)); N("a fourth joins", f.Of(4) == 1); f.Put(1, AiRole.Armor, 0); f.Assign(ps, _ => (0f, 0f)); N("and one goes back to A", f.Of(1) == 0 && f.Of(2) == 1);
    }
    // the income of the general's side (Osama 28 Dec 2026, 20:30: "Can we tune how much income the llm gets without doing a patch"): the state tells the factor in use, and the estimate counts what was paid until the change at the old one
    static void Paid()
    {
        void N(string what, bool ok) => Check("T3 income", ok, what); string With(string tune) => $"{{\"plan\":\"test\",\"jobs\":[]{(tune == "" ? "" : $",\"tune\":{{{tune}}}")}}}";
        // 1,500 points on the field, 1,000 lost, none destroyed; the answers carry the number from the given second on. Without a source of the factor (IncomeNow) the state is as before
        (List<(float t, float? told, int estimate)> l, World w) Run(bool map, params (float from, string tune)[] says)
        {
            Tune.Reset(); var w = new World(true, 60f, 800, -600, 10, 150f); w.Gen.Income = map ? 1.5f : 1f; w.Gen.Start = map ? 1.5f : 1f; if (map) w.Gen.IncomeNow = () => Tune.IncomeFactor.Value; var l = new List<(float, float?, int)>();
            for (; w.T < 1200f; w.T++)
            {
                w.Answer = With(says.LastOrDefault(s => s.from <= w.T).tune ?? ""); int had = w.Heard.Count;
                w.Gen.Tick(w.T, new() { new GeneralBot { Bot = 8, Army = w.Army, Units = w.Units.Select(q => new GeneralUnit { Group = w.Army.Of(q.u.Id), Kind = q.k, X = q.u.X, Z = q.u.Z, Value = q.u.Value, Fights = true }).ToList() } }, w.Zones, i => World.Names[i], w.Es, 1000f, 0f, clock: w.T);
                if (w.Heard.Count > had) { var r = JsonDocument.Parse(w.State).RootElement; l.Add((w.T, r.TryGetProperty("our_income_factor", out var f) && f.ValueKind == JsonValueKind.Number ? f.GetSingle() : null, r.GetProperty("enemy_total_estimate").GetInt32())); }
            }
            return (l, w);
        }
        int Plain(float t, float factor, float start) => Math.Max(0, (int)(2500f * (1500f + 200f * 1f * t / 60f) / (1500f * start + 200f * factor * t / 60f)));
        var (a, _) = Run(true); N($"no number: 1.5 and the estimate as before, {a.Count} questions", a.Count > 5 && a.All(x => x.told == 1.5f && x.estimate == Plain(x.t, 1.5f, 1.5f)));
        var (o, _) = Run(false, (0f, "\"income_factor\":2")); N("any other match: the number does nothing", o.Count > 5 && o.All(x => x.told == null && x.estimate == Plain(x.t, 1f, 1f)));
        var (b, _) = Run(true, (600f, "\"income_factor\":1.2"), (900f, "")); float since = b.First(x => x.told == 1.2f).t, back = b.First(x => x.t > since && x.told == 1.5f).t;
        N($"1.2 from {since:0} s, 1.5 again from {back:0} s, when the number is gone", since is >= 600f and < 700f && back is >= 900f and < 1000f && b.All(x => x.told == (x.t >= since && x.t < back ? 1.2f : 1.5f)));
        N("the estimate: what was paid before a change stays paid", b.All(x => { float m = x.t < since ? 1.5f * x.t : x.t < back ? 1.5f * since + 1.2f * (x.t - since) : 1.5f * since + 1.2f * (back - since) + 1.5f * (x.t - back); return Math.Abs(x.estimate - 2500f * (1500f + 200f * x.t / 60f) / (2250f + 200f * m / 60f)) <= 1.5f; }));
        var (c, _) = Run(true, (0f, "\"income_factor\":9")); N("beyond the limit: 3", c.Skip(1).All(x => x.told == 3f) && c.Count > 5); var (d, _) = Run(true, (0f, "\"income_factor\":1")); N("1: no factor told", d.Skip(1).All(x => x.told == null) && d.Count > 5); Tune.Reset();
        // known before the first answer (StartNumbers.cs)
        string s = "{\"tune\":{\"start_factor\":1.2,\"income_factor\":9}}"; N("the lobby's answer: 1.2 and the limit 3", Tune.One(s, Tune.StartFactor) == 1.2f && Tune.One(s, Tune.IncomeFactor) == 3f);
        N("nothing in it, or no answer: null", new[] { "", "{}", "{\"tune\":{}}", "{\"tune\":7}", "[1]", "<html>404</html>", "{\"tune\":{\"start_factor\":\"2\"}}", "{\"tune\":{\"start_factor\":true}}" }.All(x => Tune.One(x, Tune.StartFactor) == null));
        void Answer(string tune) { using var j = JsonDocument.Parse(With(tune)); Tune.Read(j.RootElement, _ => { }); }
        Tune.Begin(Tune.IncomeFactor, 2f); N("it counts at once", Tune.IncomeFactor.Value == 2f); Answer("\"income_factor\":2"); N("and stays with the first answer", Tune.IncomeFactor.Value == 2f); Answer(""); N("an answer without it: 1.5", Tune.IncomeFactor.Value == 1.5f); Tune.Reset();
    }
    // the numbers the server may set (AiTune.cs; Osama 27 Dec 2026: "keep the general's AI as much on the server side as possible"): today's value without one, limits, the general's groups only
    static void Numbers()
    {
        void N(string what, bool ok) => Check("T1 numbers", ok, what); string Tuned(string numbers, string jobs = "") => $"{{\"plan\":\"test\",\"jobs\":[{jobs}],\"tune\":{{{numbers}}}}}"; var log = new List<string>();
        void Read(string json) { using var j = System.Text.Json.JsonDocument.Parse(json); Tune.Read(j.RootElement, log.Add); } bool Today() => Tune.All.All(n => n.Value == n.Today);
        Tune.Reset(); N($"{Tune.All.Count} names, each once, today's value within its limits", Tune.All.Count >= 30 && Tune.All.Select(n => n.Name).Distinct().Count() == Tune.All.Count && Tune.All.All(n => n.Lo <= n.Today && n.Today <= n.Hi));
        Read(Nothing); N("no \"tune\": today's values and no line in the log", Today() && log.Count == 0); Read(Tuned("\"known_factor\":2.3,\"retreat_health\":5,\"nobody\":1,\"wave_push\":\"x\""));
        N("one that came is taken, the others stay", Tune.KnownFactor == 2.3f && Tune.WavePush == 0.7f && Tune.All.Count(n => n.Value != n.Today) == 2); N("beyond its limit: the limit", Tune.RetreatHealth == 0.94f); N($"the log says it once: {string.Join(" / ", log)}", log.Count == 2 && log[0].Contains("known_factor=2.3 (today 1)") && log[1].Contains("nobody") && log[1].Contains("wave_push"));
        Read(Tuned("\"known_factor\":2.3,\"retreat_health\":5,\"nobody\":1,\"wave_push\":\"x\"")); N("the same again: no new line", log.Count == 2); Read(Tuned("\"wave_least\":0.5")); N("a name that is gone has today's value again", Tune.KnownFactor == 1f && Tune.WaveLeast == 0.5f); Read(Nothing); N("no \"tune\" any more: all as today", Today());
        Tune.Reset(); log.Clear(); Read(Tuned("\"tank_share@9\":0.5,\"tank_share\":0.3,\"wave_push@8\":7,\"wave_push@x\":1")); N($"a number for one bot: {string.Join(" / ", log)}", Tune.TankShare.For(9) == 0.5f && Tune.TankShare.For(8) == 0.3f && Tune.WavePush.For(8) == 7f && Tune.WavePush.For(9) == 0.7f && log.Any(l => l.Contains("wave_push@x"))); Read(Nothing); N("and gone again", Tune.TankShare.For(9) == 0.25f && Tune.WavePush.For(8) == 0.7f);
        // the enemy counts 2.3 times: 750 points go at 500 known, and do not go at 1,150
        World At(string numbers) { Tune.Reset(); var w = new World(true, 200f, 1200, -900, 5, 150f); w.Zones[1].Owner = -1; w.Es.Add(new OpsEnemy { X = 2000, Z = -1500, Value = 500 }); w.Run(8, Tuned(numbers, One("8A", "Bravo", "take"))); w.Answer = Tuned(numbers); foreach (var (u, _) in w.Units) { u.X = w.A.MusterX; u.Z = w.A.MusterZ; } w.Run(16); return w; }
        var a = At(""); N($"known 500, counted once: {a.A.State}", a.A.Launches == 1); a = At("\"known_factor\":2.3"); N($"counted 2.3 times: {a.A.State}", a.A.Launches == 0 && a.A.State.Contains("against 1150")); a = At("\"known_factor\":2.3,\"wave_push\":0.5"); N($"and with half of it enough: {a.A.State}", a.A.Launches == 1);
        // the least share of a first wave: 2 of 5 units are there
        World Two5(string numbers) { Tune.Reset(); var w = new World(true, 200f, 300, -200, 5, 150f); w.Zones[1].Owner = -1; w.Es.Add(new OpsEnemy { X = 2000, Z = -1500, Value = 250 }); w.Run(8, Tuned(numbers, One("8A", "Bravo", "take"))); w.Answer = Tuned(numbers); int i = 0; foreach (var (u, _) in w.Units) if (i++ < 3) { u.X = w.A.MusterX; u.Z = w.A.MusterZ; } w.Run(7); return w; }
        a = Two5(""); N($"3 of 5 gathered go today: {a.A.State}", a.A.Launches == 1); a = Two5("\"wave_least\":0.8"); N($"not when 80 % must go together: {a.A.State}", a.A.Launches == 0);
        // a bot the general does not lead has today's value, whatever came (Virgil, NOTE193: the anti-air and supply code is shared by both teams since 28 Dec 2026)
        try { Tune.Reset(); Read(Tuned(string.Join(",", Tune.All.Select(n => FormattableString.Invariant($"\"{n.Name}\":{(n.Today == n.Hi ? n.Lo : n.Hi)}")).Append("\"heli_keep@3\":4000")))); Tune.Led = u => u == 8; N($"bot 3 is not his: {Tune.All.Count(n => n.For(3) == n.Today)} of {Tune.All.Count} numbers as today, bot 8 has the server's", Tune.All.All(n => n.For(3) == n.Today && n.For(8) == n.Value && n.Value != n.Today)); } finally { Tune.Led = null; Tune.Reset(); log.Clear(); }
        // the ordinary bots never read them
        Tune.Reset(); Read(Tuned("\"known_factor\":9,\"wave_least\":1,\"unknown_enemy\":5000")); var g = new BattleGroup { Bot = 1 }; var us = Enumerable.Range(1, 5).Select(i => new OpsUnit { Id = i, Value = 150, X = 1500 }).ToList(); var zs = new List<OpsZone> { new() { Id = 1, X = 2000, Owner = -1, Share = 0.5f, Points = 4 } }; for (int t = 0; t < 10; t++) AiOps.Plan(g, us, new List<OpsEnemy>(), zs, new List<BattleGroup>(), 0, 0, 200f + 6 * t, 200f + 6 * t, (x, z) => (x, z));
        N($"a group without the general counts an unknown zone 250: {g.State}", g.Launches == 1); Tune.Reset();
    }
    // the rules for planes (AiPlaneRules.cs), each with its "not yet" side
    static void Planes()
    {
        void K(string what, float left, float offered, float since, float reach, bool fired, PlaneRules.Strike want) { var got = PlaneRules.Next(left, offered, since, reach, fired); Check("K1 strike", got == want, $"{what}: {got}"); }
        const PlaneRules.Strike keep = PlaneRules.Strike.Keep, order = PlaneRules.Strike.Order, home = PlaneRules.Strike.Home;
        K("no aim yet, a target 900 away", -1f, 900f, 99f, 1250f, false, order); K("4,100 to go, a nearer target", 4100f, 1200f, 9f, 1250f, false, order); K("3,900 to go, a nearer target", 3900f, 1200f, 9f, 1250f, false, keep);
        K("3,900 to go, another 2,900 away", 3900f, 2900f, 9f, 1250f, false, keep); K("3,900 to go, another 3,100 away", 3900f, 3100f, 9f, 1250f, false, order); K("the last order 8 s ago", 5000f, 4000f, 8f, 1250f, false, keep);
        K("no target any more", 2000f, -1f, 9f, 1250f, false, keep); K("630 to go, a missile that reaches 1,250", 630f, 630f, 9f, 1250f, false, keep); K("620 to go", 620f, 620f, 9f, 1250f, false, home); K("620 to go, another far away", 620f, 5000f, 9f, 1250f, false, home);
        K("620 to go, no target any more", 620f, -1f, 9f, 1250f, false, home); K("620 to go, it has fired", 620f, 620f, 9f, 1250f, true, keep); K("1,900 to go, a missile that reaches 3,850", 1900f, 1900f, 9f, 3850f, false, home); K("410 to go, a gun", 410f, 410f, 9f, 0f, false, keep); K("390 to go, a gun", 390f, 390f, 9f, 0f, false, home);
        void G(string what, float above, float before, float dt, PlaneRules.Ground want) { var got = PlaneRules.Look(above, before, dt); Check("K2 ground guard", got == want, $"{what}: {got}"); } const PlaneRules.Ground fine = PlaneRules.Ground.Fine, soon = PlaneRules.Ground.Soon, low = PlaneRules.Ground.Low;
        G("low flight at 100", 100f, 100f, 1f, fine); G("61 over the ground, level", 61f, 61f, 1f, fine); G("59", 59f, 59f, 1f, low); G("59, the first look", 59f, -1f, 1f, low); G("climbing out at 59", 59f, 50f, 1f, low); G("from 400 down to 305", 305f, 400f, 1f, fine); G("the next second, 210", 210f, 305f, 1f, soon);
        G("30 a second at 130", 130f, 160f, 1f, fine); G("30 a second at 110", 110f, 140f, 1f, soon); G("climbing at 70", 70f, 60f, 1f, fine); G("a look 4 s ago does not count", 110f, 230f, 4f, fine); G("two looks in one moment", 110f, 116f, 0.1f, fine);
        void N(string what, (int, int, int) got, (int, int, int) want) => Check("K3 patrol radius", got == want, $"{what}: {got}"); N("a fighter whose missile hits helicopters", PlaneRules.Patrol(false, true, true), (0, 4000, 4000)); N("a fighter whose missile does not", PlaneRules.Patrol(false, true, false), (0, 0, 4000));
        N("a strike plane without air missiles", PlaneRules.Patrol(true, false, true), (6000, 0, 0)); N("a strike plane with an R-77", PlaneRules.Patrol(true, true, false), (6000, 0, 4000)); N("no weapon", PlaneRules.Patrol(false, false, false), (0, 0, 0));
        void H(string what, float then, float now, bool want) => Check("K4 home again", PlaneRules.Again(then, now) == want, what); H("circles 5,500 from home", 5500f, 5480f, true); H("closed 290", 5500f, 5210f, true); H("closed 310", 5500f, 5190f, false); H("flies on at the enemy", 5600f, 7500f, true);
        H("1,400 from home, still", 1450f, 1400f, false); H("1,600 from home, still", 1650f, 1600f, true); H("past its spawn and on, match g118 uid 502", 600f, 1900f, true); Check("K4 home again", PlaneRules.LookAgain == 12f, "the first look after two order passes of 6 s");
        // guided bombs, one for each target (Osama 26 Dec 2026)
        void LastK(string what, float got, float want) => Check("K7 out, it finishes its run", got == want, $"{what}: {got}");
        LastK("a bomb run in sight, a target that stands", PlaneRules.Memory(false, false, true, false), 45f); LastK("in sight, one that drives", PlaneRules.Memory(false, false, false, false), 20f); LastK("for buying", PlaneRules.Memory(false, true, true, false), 12f);
        LastK("nothing in sight: last known", PlaneRules.Memory(false, false, false, true), PlaneRules.LastKnown); LastK("buying never by last known", PlaneRules.Memory(false, true, true, true), 12f); LastK("a missile needs a unit in sight, last known or not (Maverick)", PlaneRules.Memory(true, false, true, true), 25f);
        Check("K7 out, it finishes its run", !PlaneRules.Stale(true, 44f) && PlaneRules.Stale(true, 45f) && !PlaneRules.Stale(false, 19f) && PlaneRules.Stale(false, 20f), "older than a sighting: its last known place, not a guess");
        void F(string what, int lgb, bool bombs, int agm, int drop, int missile, int guided, bool want) => Check("K6 a plane for a target it takes", PlaneRules.Fits(lgb, bombs, agm, drop, missile, guided) == want, what);
        F("guided bombs, 210 points close together, no spot worth a bomb (XQ-58A, 26 Dec)", 8, true, 0, 210, 0, 0, false); F("guided bombs, a spot worth 150", 8, true, 0, 0, 0, 150, true); F("guided bombs, a spot worth 149", 8, true, 0, 300, 300, 149, false);
        F("Mavericks, 195 points of squads close together (F-15E, 26 Dec)", 0, false, 6, 195, 0, 0, false); F("Mavericks, a vehicle worth 150", 0, false, 6, 0, 150, 0, true); F("guided bombs and missiles: the bombs decide", 2, true, 4, 0, 300, 0, false);
        F("plain bombs for one vehicle worth 300 (F-111F, 26 Dec)", 0, true, 0, 0, 300, 0, false); F("plain bombs, 180 points close together", 0, true, 0, 180, 0, 0, true); F("plain bombs, 179", 0, true, 0, 179, 0, 0, false);
        F("rockets and a gun, 180 points close together", 0, false, 0, 180, 0, 0, true); F("rockets and a gun, a vehicle worth 300 alone", 0, false, 0, 0, 300, 0, false);
        void B(string what, int targets, int bombs, bool split, string want) { var got = string.Join(",", PlaneRules.Shares(targets, bombs, split)); Check("K5 bombs split", got == want, $"{what}: {got}"); }
        B("4 bombs, 4 targets", 4, 4, true, "0,1,2,3"); B("4 bombs, 1 target", 1, 4, true, "0"); B("7 bombs, 2 targets", 2, 7, true, "0,1"); B("2 bombs, 5 targets", 5, 2, true, "0,1"); B("no target", 0, 4, true, ""); B("switch off, 4 bombs, 1 target", 1, 4, false, "0,0,0,0"); B("switch off, 4 bombs, 3 targets", 3, 4, false, "0,1,2,0");
        void M(string what, int bombs, string want, params int[] most) { var got = string.Join(",", PlaneRules.Shares(most.Length, bombs, true, most)); Check("K7 bombs for a tank", got == want, $"{what}: {got}"); } int small = PlaneRules.Most(true, PlaneRules.Small(26f)), thousand = PlaneRules.Most(true, PlaneRules.Small(36f)), soft = PlaneRules.Most(false, PlaneRules.Small(26f));
        M("4 of 500 lb, one tank", 4, "0,0", small); M("4 of 1,000 lb, one tank", 4, "0", thousand); M("4 of 500 lb, two tanks", 4, "0,1,0,1", small, small); M("3 of 500 lb, two tanks", 3, "0,1,0", small, small); M("4 of 500 lb, an IFV and a tank", 4, "0,1,1", soft, small); M("2 of 500 lb, two tanks", 2, "0,1", small, small);
        Check("K7 bombs for a tank", PlaneRules.Small(17f) && PlaneRules.Small(28f) && !PlaneRules.Small(56f) && !PlaneRules.Small(8.5f), "250 and 500 lb are small, 2,000 lb and the 1,000 lb cluster are not");
        List<(int uid, float at)> L(params (int uid, float at)[] l) => l.ToList(); void C(string what, List<(int uid, float at)> old, List<(int uid, float at)> now, int bombs, Func<int, bool> stays, string want) { var got = string.Join(" ", PlaneRules.Corrected(old, now, bombs, x => stays(x.uid), (x, y) => Math.Abs(x - y)).Select(x => $"{x.uid}@{x.at:0}")); Check("K5 bombs corrected", got == want, $"{what}: {got}"); }
        C("one of two out of sight keeps its bomb", L((1, 0), (2, 300)), L((1, 40)), 2, _ => true, "1@40 2@300"); C("one of two is gone, no other target", L((1, 0), (2, 300)), L((1, 40)), 2, _ => false, "1@40"); C("one of two is gone, a new target takes its bomb", L((1, 0), (2, 300)), L((1, 40), (3, 500)), 2, _ => false, "1@40 3@500");
        C("a new target beside the first gets none", L((1, 0)), L((1, 0), (3, 50)), 2, _ => true, "1@0"); C("no more targets than bombs", L((1, 0), (2, 300)), L((3, 600), (1, 0)), 2, _ => true, "1@0 2@300");
    }
    // what stands in a zone of ours, and that no group has a job there (AiGeneral.OwnZones). The zone is Bravo, 2000,-1500, ours; 8A is 5 units of 150
    static void Own()
    {
        // what the state says about a zone after 20 s: "here no_group on"
        string Told(bool on, float x, float z, string answer, Action<World> then = null, bool free = true, string zone = "Bravo")
        {
            var w = new World(free, 200f, x, z); w.Gen.OwnZones = on; w.Zones[1].Owner = 1; then?.Invoke(w); w.Run(20, answer); var q = JsonDocument.Parse(w.State).RootElement.GetProperty("zones").EnumerateArray().First(e => e.GetProperty("zone").GetString() == zone);
            return ((q.TryGetProperty("our_points_here", out var h) ? h.ToString() : "-") + (q.TryGetProperty("no_group", out var n) ? " no_group=" + n.ToString().ToLower() : "") + (w.State.Contains("\"own_zones\":true") ? " on" : "")).Trim();
        }
        void O(string what, string got, string want) => Check("O1 own zones", got == want, $"{what}: \"{got}\"" + (got == want ? "" : $", expected \"{want}\""));
        O("the group stands in it and has no job", Told(true, 2000, -1500, Nothing), "750 no_group=true on"); O("the group stands in it and holds it", Told(true, 2000, -1500, Job("8A", "Bravo", "hold")), "750 on");
        O("the group is elsewhere and has no job", Told(true, 800, -600, Nothing), "0 no_group=true on"); O("the group is elsewhere and goes for another zone", Told(true, 800, -600, Job("8A", "Charlie", "take")), "0 no_group=true on");
        O("the group is on the way to it", Told(true, 800, -600, Job("8A", "Bravo", "hold")), "0 on"); O("one unit of the group stayed in it", Told(true, 800, -600, Job("8A", "Charlie", "take"), w => { var u = w.Units[0].u; u.X = 2000; u.Z = -1500; }), "150 no_group=true on");
        O("a unit 990 away, no other zone nearer", Told(true, 800, -600, Nothing, w => { var u = w.Units[0].u; u.X = 2000; u.Z = -2490; }), "150 no_group=true on"); O("a unit 1010 away", Told(true, 800, -600, Nothing, w => { var u = w.Units[0].u; u.X = 2000; u.Z = -2510; }), "0 no_group=true on");
        O("a unit 700 away but nearer to Charlie", Told(true, 800, -600, Nothing, w => { var u = w.Units[0].u; u.X = 2000; u.Z = -700; }), "0 no_group=true on");
        O("a zone that is not ours", Told(true, 2000, -1500, Nothing, w => w.Zones[1].Owner = 0), "- on"); O("the enemy's zone", Told(true, 2000, -1500, Nothing, w => w.Zones[1].Owner = 2), "- on"); O("another zone, not ours, in the same state", Told(true, 2000, -1500, Nothing, null, true, "Delta"), "- on");
        Check("O1 own zones", !new World(true, 200f, 800, -600).Gen.OwnZones, "off unless a match asks for it"); O("switched off", Told(false, 2000, -1500, Nothing), "-"); O("with the locks", Told(true, 2000, -1500, Nothing, null, false), "-");
    }
    static void Points()
    {
        {   // P1: no job; with one he is left alone
            var w = new World(true, 60, 800, -600); w.Answer = Nothing; w.Run(3); Check("P1 no job", Only(w.Asked("8A"), "it has no job"), Say(w.Asked("8A"))); w.Run(20, Job("8A", "Bravo", "take")); float t = w.T; w.Answer = Nothing; w.Run(60); Check("P1 no job", w.A.Command?.Zone == 2 && w.Asked("8A", t).Count == 0, $"after its job on the road for a minute: {Say(w.Asked("8A", t))}"); Check("P1 no job", w.Heard.Count(h => h.t >= t) >= 3, "and he still gets the state every 15 s");
        }
        {   // P2: ours and quiet for 30 s
            var w = With("Bravo", 2000, -1500); w.Zones[1].Owner = 1; float t = w.T; w.Run(28); Check("P2 quiet", w.Asked("8A", t).Count == 0, $"not before 30 s: {Say(w.Asked("8A", t))}"); w.Run(20); Check("P2 quiet", Only(w.Asked("8A", t), "is ours and quiet"), Say(w.Asked("8A", t)));
            w = With("Bravo", 2000, -1500); w.Zones[1].Owner = 1; w.Es.Add(new OpsEnemy { X = 2300, Z = -1500, Value = 500 }); t = w.T; w.Run(60); Check("P2 quiet", !w.Asked("8A", t).Any(q => q.what.Contains("quiet")), $"never with 500 points of enemy there: {Say(w.Asked("8A", t))}");
        }
        {   // P3: beaten, once for each time
            var w = With("Bravo", 1200, -900); float t = w.T; w.A.FallBacks++; w.Run(4); Check("P3 beaten", Only(w.Asked("8A", t), "beaten at Bravo"), Say(w.Asked("8A", t))); w.Run(16, Job("8A", "Bravo", "take")); t = w.T; w.Answer = Nothing; w.Run(40); Check("P3 beaten", w.Asked("8A", t).Count == 0, $"the same defeat is not asked about again: {Say(w.Asked("8A", t))}"); Check("P3 beaten", w.Event("was beaten at Bravo"), "and it is an event");
        }
        {   // P4: the zone is lost under it
            var w = With("Bravo", 2000, -1500); w.Zones[1].Owner = 1; w.Zones[1].EnemyIn = true; w.Run(10); float t = w.T; w.Zones[1].Owner = -1; w.Run(5); Check("P4 lost under it", w.Asked("8A", t).Any(q => q.what.Contains("was lost under it")), Say(w.Asked("8A", t)));
        }
        {   // P5: more than twice what goes there
            var w = With("Bravo", 800, -600); w.Es.Add(new OpsEnemy { X = 2000, Z = -1500, Value = 1450 }); float t = w.T; w.Run(70); Check("P5 twice as strong", !w.Asked("8A", t).Any(q => q.what.Contains("known enemy at")), $"1,450 against 750: {Say(w.Asked("8A", t))}"); w.Es[0].Value = 1600; t = w.T; w.Run(5); Check("P5 twice as strong", Only(w.Asked("8A", t), "1600 known enemy at Bravo against 750"), $"1,600: {Say(w.Asked("8A", t))}");
        }
        {   // P6: it gathers for two minutes and does not go in
            var w = With("Bravo", 1200, -900); w.Zones[1].Owner = -1; w.Es.Add(new OpsEnemy { X = 2000, Z = -1500, Value = 1450 }); float t = w.T; w.Run(100); Check("P6 stuck", w.Asked("8A", t).Count == 0 && w.A.Launches == 0, $"not in the first 100 s: {Say(w.Asked("8A", t))}"); w.Run(60); Check("P6 stuck", Only(w.Asked("8A", t), "it gathers for Bravo"), Say(w.Asked("8A", t)));
        }
        {   // P7: a zone of ours calls and nobody goes there: the nearest group within 1,800, once for each call
            var w = With("Charlie", 2000, 0); w.Zones[2].Owner = 1; w.Es.Add(new OpsEnemy { X = 2300, Z = 0, Value = 500 }); w.Zones[3].Owner = 1; w.Run(6); float t = w.T; w.Zones[3].EnemyIn = true; w.Run(4); Check("P7 a zone calls", Only(w.Asked("8A", t), "Delta has the enemy in it"), Say(w.Asked("8A", t))); w.Run(16, Job("8A", "Charlie", "take")); t = w.T; w.Answer = Nothing; w.Run(60); Check("P7 a zone calls", !w.Asked("8A", t).Any(q => q.what.Contains("Delta")), $"the same call once: {Say(w.Asked("8A", t))}");
            w = With("Bravo", 2000, -1500); w.Es.Add(new OpsEnemy { X = 2300, Z = -1500, Value = 500 }); w.Zones[3].Owner = 1; w.Zones[3].EnemyIn = true; t = w.T; w.Run(30); Check("P7 a zone calls", !w.Asked("8A", t).Any(q => q.what.Contains("Delta")), $"nobody within 1,800: {Say(w.Asked("8A", t))}");
        }
        {   // P8: no answer for 45 s
            var w = With("Bravo", 1200, -900); w.A.FallBacks++; w.Run(42); Check("P8 no answer", w.A.Command?.Zone == 2 && !w.Event("no answer for 8A"), "its job stands for 42 s"); w.Run(8); bool freed = w.A.Command == null || w.T >= w.A.Command.Until; w.Run(16); Check("P8 no answer", freed && w.Event("no answer for 8A"), $"then it decides for itself, and he is told (job over {freed})");
        }
        {   // P9: fall_back, and he is asked again after 30 s
            var w = With("Bravo", 1500, -1100); w.Run(16, Over("8A", "Bravo", "fall_back")); w.Answer = Nothing; float t = w.A.Command.At; Check("P9 fall back", w.A.Command?.Stance == "retreat", $"{w.A.Command?.Stance}"); w.Run(6); Check("P9 fall back", w.Asked("8A", t).Count(q => q.t > t && q.t < t + 28f) == 0, $"not at once: {Say(w.Asked("8A", t + 1f))}"); w.Run(30); Check("P9 fall back", Only(w.Asked("8A", t + 1f), "it has fallen back"), Say(w.Asked("8A", t + 1f)));
        }
        {   // N1: a job for a group that has nothing to decide is not taken; an override is, one an answer, past every lock
            var w = With("Bravo", 800, -600); w.Run(20, Job("8A", "Delta", "take")); Check("N1 not asked", w.Zone(w.A) == "Bravo" && w.A.Command?.Zone == 2 && w.Log.Any(l => l.Contains("not asked, it keeps its job")), $"8A keeps Bravo ({w.Zone(w.A)})"); w.Run(20, Over("8A", "Delta", "take")); Check("N1 override", w.Zone(w.A) == "Delta" && w.A.Command?.Zone == 4, $"the override is carried out ({w.Zone(w.A)})");
            w = With("Bravo", 2000, -1500); w.Zones[1].Owner = 1; w.Es.Add(new OpsEnemy { X = 3300, Z = -1500, Value = 500, Kind = "tank" }); w.Run(24, Over("8A", "Charlie", "take")); Check("N1 override", w.Zone(w.A) == "Charlie", $"also away from the last middle zone with the enemy near ({w.Zone(w.A)})");
            w = With("Charlie", 800, 0); w.Es.Add(new OpsEnemy { X = 2000, Z = 0, Value = 200 }); w.Run(40, Over("8A", "Charlie", "hold")); Check("N1 override", w.A.Command?.Stance == "hold", $"hold in front of a weak enemy stays hold ({w.A.Command?.Stance})");
        }
        {   // R1: an empty zone at home in the opening: one no with the reason, the same again is carried out
            var w = new World(true, -20, 100, 0); w.Run(3, Job("8A", "Hotel", "take")); Check("R1 refused once", w.A.Command == null && w.A.Refused?.Contains("one vehicle") == true && w.A.Refusals == 1, $"refused with the reason ({w.A.Refused})"); w.Run(40); Check("R1 refused once", Only(w.Asked("8A").Skip(1).ToList(), "refused, give another job or the same again") && w.A.Command?.Zone == 1 && w.A.Insisted == 1, $"the same again is carried out (order {World.Names[w.A.Command?.Zone ?? 0]}, insisted {w.A.Insisted})");
            w = new World(true, -20, 100, 0); w.Run(40, Two(One("8A", "Bravo", "take"), One("8B", "Hotel", "take", Three))); Check("R1 new group", w.Event("refused: 8B to Hotel") && w.Army.Want.ContainsKey(1) && w.B.Insisted == 1 && w.B.Command?.Zone == 1, $"8B without units yet reads it as an event, and goes when he insists (insisted {w.B.Insisted}, order {World.Names[w.B.Command?.Zone ?? 0]})");
            w = new World(true, 310, 100, 0); w.Run(5, Job("8A", "Hotel", "take")); Check("R1 refused once", w.A.Command?.Zone == 1 && w.A.Refusals == 0, "after the opening it is taken at once"); w = new World(true, -20, 100, 0); w.Es.Add(new OpsEnemy { X = 900, Z = 0, Value = 200 }); w.Run(3, Job("8A", "Hotel", "take")); Check("R1 refused once", w.A.Command?.Zone == 1, "and in the opening with an enemy there");
            var g = new BattleGroup { Free = true }; g.Refuse(4, "x", 10f); bool blind = g.Insists(4, "take"); g.RefusedSeen = true; bool read = g.Insists(4, "hold"), other = g.Insists(3, "take"); g.Refuse(3, "y", 12f); Check("R1 read first", !blind && read && !other && !g.Insists(3, "take"), $"unread {blind}, read {read}, another zone {other}, a new refusal {g.Insists(3, "take")}");
        }
        {   // B1: a new group only for a bot at a decision point, with three units or more; join
            var w = With("Bravo", 800, -600, 60f, 10); w.Run(20, "{\"plan\":\"test\",\"jobs\":[" + One("8B", "Charlie", "take", Three) + "]}"); Check("B1 new group", !w.Army.Want.ContainsKey(1) && w.B.Command == null, "not while the bot has nothing to decide"); w.Answer = Nothing; w.A.FallBacks++; w.Run(1); w.Run(4, Two(One("8A", "Bravo", "take"), One("8B", "Charlie", "take", ",\"units\":{\"Inf\":2}"))); Check("B1 new group", !w.Army.Want.ContainsKey(1), "two units are no group");
            w.A.FallBacks++; w.Run(4, Two(One("8A", "Bravo", "take"), One("8B", "Charlie", "take", Three))); w.Answer = Nothing; Check("B1 new group", w.Army.Want.ContainsKey(1) && w.B.Command?.Zone == 3, $"then it is made (order {World.Names[w.B.Command?.Zone ?? 0]})");
            w.Assign(); Check("B1 new group", w.Units.Count(q => w.Army.Of(q.u.Id) == 1) == 3, $"and gets its three units ({w.Units.Count(q => w.Army.Of(q.u.Id) == 1)})"); w.Run(12); w.B.FallBacks++; w.Run(16, "{\"plan\":\"test\",\"jobs\":[{\"group\":\"8B\",\"task\":\"join\"}]}"); w.Answer = Nothing; w.Assign(); float t = w.T; w.Run(20); Check("B2 join", !w.Army.Want.ContainsKey(1) && w.B.Command == null && w.Units.All(q => w.Army.Of(q.u.Id) == 0) && w.Asked("8B", t).Count == 0, $"8B joins A: its units are in A, nobody is asked about it ({Say(w.Asked("8B", t))})");
        }
        {   // B3: a group whose last unit is gone is not made again by itself
            var w = With("Bravo", 800, -600, 60f, 10); w.A.FallBacks++; w.Run(4, Two(One("8A", "Bravo", "take"), One("8B", "Charlie", "take", Three))); w.Answer = Nothing; foreach (var (u, _) in w.Units.Take(3)) w.Army.Set(u.Id, 1); w.Run(8); var gone = w.Units.Where(q => w.Army.Of(q.u.Id) == 1).ToList(); foreach (var q in gone) { w.Units.Remove(q); w.Army.Set(q.u.Id, 0); } w.Run(20); Check("B3 group gone", gone.Count == 3 && !w.Army.Want.ContainsKey(1) && w.Event("group 8B is gone"), $"{gone.Count} units lost, wanted again {w.Army.Want.ContainsKey(1)}");
        }
        {   // S0: the switch is off: two groups in the deployment as before, a weak one stays, the rule is never asked and the state does not name it
            var w = new World(true, -20, 100, 0, 5); w.Run(60, Two(One("8A", "Bravo", "take"), One("8B", "Charlie", "take", Three))); w.Answer = Nothing; w.Units[0].u.Value = 10f; w.Run(150); Check("S0 off", w.Army.Want.ContainsKey(1) && w.B.Command?.Zone == 3 && w.Gen.SplitLooks == 0 && !w.States.Any(x => x.Contains("one_group")), $"8B of 450 points in the deployment, still there after 3 min; the rule was asked {w.Gen.SplitLooks} times"); w = Rich(10, 200f, 0); w.Gen.Split = false; int looks = w.Gen.SplitLooks; w.Buy = new AiBuy(new List<AiCard>(), new System.Random(1)) { Plus = true, Free = true }; w.Run(4, Job("8A", "Bravo", "take")[..^1] + ",\"buy\":[{\"bot\":8,\"unit\":\"M1A2 Abrams\",\"count\":1,\"group\":\"B\"}]}"); Check("S0 off", w.Buy.Requests.Count == 1 && w.Buy.Requests[0].For == 1, "a buy line for B stays B's, also without a B"); w.A.FallBacks++; w.Run(8, Split(Three)); w.Answer = Nothing; w.Assign(); w.Run(12); w.B.FallBacks++; w.Run(1); w.Run(6, "{\"plan\":\"test\",\"jobs\":[{\"group\":\"8B\",\"task\":\"join\"}]}"); w.Answer = Nothing; bool joined = !w.Army.Want.ContainsKey(1); float at = w.T; w.B.FallBacks++; w.Run(20); Check("S0 off", joined && w.Asked("8B", at).Count > 0, $"8B joins 8A, its units are still in a fight: he is asked about it as before ({Say(w.Asked("8B", at))})"); w.Assign(); w.Run(20); Check("S0 off", w.Event("8B is gone") && w.Gen.SplitLooks == looks, "and reads that it is gone"); w = Rich(10, 200f, 0); w.Run(20); Check("S0 on", w.Gen.SplitLooks > 0 && w.State.Contains("\"one_group\":true"), "with the switch on it is, and the state says so");
        }
        {   // S1: one group a bot before the battle, whatever he asks; A keeps its job, he reads why, and the same again is no insisting
            var w = new World(true, -20, 100, 0, 10, 200f); w.Gen.Split = true; w.A.Value = 2000f; w.Run(5, Two(One("8A", "Bravo", "take"), One("8B", "Charlie", "take", Three))); Check("S1 deployment", !w.Army.Want.ContainsKey(1) && w.B.Command == null && w.A.Command?.Zone == 2 && w.Log.Any(l => l.Contains("not taken: 8B take Charlie: no second group")), $"no 8B, 8A goes for {World.Names[w.A.Command?.Zone ?? 0]}"); w.Run(12); Check("S1 deployment", w.T < 0f && !w.Army.Want.ContainsKey(1), "still none before the battle");
        }
        {   // S9: groups in the opening (open_group; Virgil, NOTE160). The number comes with the same first answer that names the groups
            string Open(string jobs, string more = "", string tune = "\"open_group\":400") => $"{{\"plan\":\"test\",\"jobs\":[{jobs}]{more},\"tune\":{{{tune}}}}}"; string Row(string group) => $"{{\"bot\":8,\"unit\":\"Troopers\",\"count\":2,\"group\":\"{group}\"}}";
            string two = One("8A", "Bravo", "take") + "," + One("8B", "Charlie", "take", Three) + "," + One("8C", "Delta", "take", Three);
            var w = new World(true, -20, 100, 0, 10, 200f); w.Gen.Split = true; w.A.Value = 2000f; w.Buy = new AiBuy(new List<AiCard>(), new System.Random(1)) { Plus = true, Free = true }; w.Run(5, Open(two, $",\"buy\":[{Row("A")},{Row("B")},{Row("C")}]"));
            Check("S9 the first answer", w.States[0].Contains("\"open_group\":0") && w.Army.Want.ContainsKey(1) && w.Army.Want.ContainsKey(2) && w.B.Command?.Zone == 3 && w.Army.G[2].Command?.Zone == 4 && w.A.Command?.Zone == 2, $"8B goes for {World.Names[w.B.Command?.Zone ?? 0]}, 8C for {World.Names[w.Army.G[2].Command?.Zone ?? 0]}; the first question says open_group 0");
            Check("S9 what he buys", string.Join(",", w.Buy.Requests.Select(q => q.For)) == "0,1,2", $"units for A, B and C stay theirs ({string.Join(",", w.Buy.Requests.Select(q => "ABCD"[q.For]))})"); w.Buy = null;
            w.Answer = Open(""); w.Assign(); w.Run(80); w.Assign(); w.Run(20); int B() => w.Units.Count(q => w.Army.Of(q.u.Id) == 1); Check("S9 in the battle", B() == 3 && w.Units.Count(q => w.Army.Of(q.u.Id) == 2) == 3 && w.States[^1].Contains("\"open_group\":400"), $"8B {B()} units, 8C {w.Units.Count(q => w.Army.Of(q.u.Id) == 2)}, and the state says 400");
            foreach (var (u, _) in w.Units.Where(q => w.Army.Of(q.u.Id) == 1)) u.Value = 83f; w.Run(100); Check("S9 weak in the opening", w.Army.Want.ContainsKey(1), "249 points alive: it stays, 60 % of 400 is the limit"); w.Run(300f - w.T + 80f); Check("S9 later", w.T > 300f && !w.Army.Want.ContainsKey(1) && w.Event("8B joined 8A: under 300 points left"), "after 5 minutes the rule of the battle holds and it goes back to A"); Check("S9 later", !w.States[^1].Contains("open_group"), "and the state no longer names it");
            Tune.Reset();
        }
        {   // S2: what can move counts, not the points
            var w = Rich(10, 200f, 6); w.Run(6, Split(Three)); Check("S2 can move", !w.Army.Want.ContainsKey(1), $"2,000 points, {w.A.Value:0} can move: no 8B"); w.Answer = Nothing; w.Run(16); Check("S2 can move", w.Event("no second group: 8A can move 800 points, a group needs 500 (these units are 600) and 8A must keep 500"), "he is told as an event"); Check("S2 can move", w.States.Any(x => x.Contains("\"refused\":\"Charlie: no second group")), "and in the state of 8A");
            int Told() => w.Heard.Count(h => h.state.Contains("refused: no second group")); for (int i = 0; i < 2; i++) { w.A.FallBacks++; w.Run(8, Split(Three)); } int soon = Told(); for (int i = 0; i < 4; i++) { w.A.FallBacks++; w.Run(16, Split(Three)); } Check("S2 told once", soon == 1 && Told() == 2 && !w.Army.Want.ContainsKey(1) && w.A.Insisted == 0, $"asked again and again: refused each time, an event once in 45 s ({soon}, then {Told()})");
            w = Rich(10, 200f, 6); w.Run(6, Split(Three)); w.Run(20, Job("8A", "Charlie", "take")); Check("S2 no insisting", w.A.Command?.Zone == 2 && w.A.Insisted == 0, $"an order for 8A to the refused zone is not taken for insisting ({World.Names[w.A.Command?.Zone ?? 0]})");
        }
        {   // S3: the units he names are worth 500, at A's price and as far as A has them, and A keeps 500
            bool Made(int n, float value, string units) { var w = Rich(n, value, 0); w.Run(6, Split($",\"units\":{{{units}}}")); return w.Army.Want.ContainsKey(1) && w.B.Command?.Zone == 3; }
            Check("S3 worth", !Made(10, 160f, "\"Armor\":1,\"Inf\":2") && Made(10, 170f, "\"Armor\":1,\"Inf\":2"), "three units of 160 are too few, of 170 enough"); Check("S3 worth", !Made(10, 200f, "\"Armor\":4") && Made(15, 200f, "\"Armor\":4"), "four tanks count as the two A has: no; with three tanks in A: yes"); Check("S3 A keeps", Made(10, 110f, "\"Inf\":4,\"AT\":1") && !Made(10, 110f, "\"Inf\":4,\"AT\":2"), "of 1,100 A may give 550, not 660"); Check("S3 worth", !Made(10, 200f, "\"Recon\":5"), "units A does not have are worth nothing");
        }
        {   // S4: back to A after a minute under 300 points alive
            World Two4() { var w = Rich(10, 200f, 0); w.Run(6, Split(Three)); w.Answer = Nothing; w.Assign(); w.Run(12); return w; } void Set(World w, int part, float value) { foreach (var (u, _) in w.Units) if (w.Army.Of(u.Id) == part) u.Value = value; } bool Has(World w) => w.Army.Want.ContainsKey(1);
            { var w = Two4(); Check("S4 stays", Has(w) && w.B.Value == 600f && w.A.Value == 1400f, $"8B {w.B.Value:0}, 8A {w.A.Value:0}"); w.Run(150); Check("S4 stays", Has(w), "both strong: it stays"); }
            { var w = Two4(); Set(w, 1, 90f); w.Run(50); Check("S4 8B weak", Has(w), "270 points for 50 s: it stays"); w.Run(24); Check("S4 8B weak", !Has(w) && w.B.Command != null, "after a minute it goes back, and keeps its job until its units go"); float t = w.T; w.B.FallBacks++; w.Run(20); Check("S4 8B weak", w.Event("8B joined 8A: under 300 points left") && w.Asked("8B", t).Count == 0, $"he is told, and not asked about it, beaten or not ({Say(w.Asked("8B", t))})"); w.Assign(); w.Run(20); Check("S4 8B weak", w.Units.All(q => w.Army.Of(q.u.Id) == 0) && !w.Event("8B is gone"), "its units are in 8A, and it is not reported lost"); }
            { var w = Two4(); foreach (var (u, _) in w.Units.Where(q => w.Army.Of(q.u.Id) == 1).Skip(1)) { u.Value = 250f; w.Out.Add(u.Id); } foreach (var (u, _) in w.Units.Where(q => w.Army.Of(q.u.Id) == 1).Take(1)) u.Value = 100f; w.Run(150); Check("S4 in houses", Has(w) && w.B.Value == 100f && !w.Event("8B joined"), $"600 points, 500 of them in houses, can move {w.B.Value:0}: it stays"); }
            { var w = Two4(); Set(w, 1, 250f / 3f); w.Run(50); bool still = Has(w); w.Run(24); Check("S4 250 alive", still && !Has(w), "250 points alive: it goes after a minute"); }
            { var w = Two4(); Set(w, 0, 100f / 7f); w.Run(150); Check("S4 8A weak", Has(w) && !w.Event("8B joined") && w.B.Command?.Zone == 3, "8A at 100, 8B at 600: nothing happens"); }
            { var w = Two4(); Set(w, 1, 90f); w.Run(45); Set(w, 1, 200f); w.Run(12); Set(w, 1, 90f); w.Run(45); Check("S4 a minute on end", Has(w), "45 s, strong again, 45 s: it stays"); }
            { var w = Rich(10, 200f, 0); w.Run(6, Split(Three)); w.Answer = Nothing; w.Run(40); Check("S4 no units", Has(w), "allowed, no unit free yet: it waits"); w.Run(40); Check("S4 no units", !Has(w), "after a minute without units it is given up"); }
        }
        {   // S5: what he buys for a group that was refused is A's
            var w = Rich(10, 200f, 6); w.Buy = new AiBuy(new List<AiCard>(), new System.Random(1)) { Plus = true, Free = true }; string buy(string g) => $",\"buy\":[{{\"bot\":8,\"unit\":\"M1A2 Abrams\",\"count\":1,\"group\":\"{g}\"}}]}}"; w.Run(4, Split(Three)[..^1] + buy("B")); Check("S5 buys", w.Buy.Requests.Count == 1 && w.Buy.Requests[0].For == 0, $"the line for B is for A ({string.Join(", ", w.Buy.Requests.Select(q => q.Text))})"); w.Units.Add((new OpsUnit { Id = 77, Value = 190 }, AiRole.Armor)); w.Army.Join(77, 1); Check("S5 buys", w.Army.Of(77) == 0, "and a unit bought for B joins A");
            w = Rich(10, 200f, 0); w.Buy = new AiBuy(new List<AiCard>(), new System.Random(1)) { Plus = true, Free = true }; w.Run(4, Split(Three)[..^1] + buy("B")); Check("S5 buys", w.Buy.Requests.Count == 1 && w.Buy.Requests[0].For == 1, "for a group that was made it stays B's");
        }
        {   // E2: even_told and buy_weak (one main effort in place of even shares; Virgil, 28 Dec 2026). 8A with the mass goes for Charlie, 8B with 3 units for Bravo
            (bool told, bool share, int weak) Try(string numbers, float strong = 1f) { Tune.Reset(); if (numbers != "") { using var j = JsonDocument.Parse($"{{\"tune\":{{{numbers}}}}}"); Tune.Read(j.RootElement, _ => { }); } string sent = numbers == "" ? "" : $",\"tune\":{{{numbers}}}}}"; string With(string a) => sent == "" ? a : a[..^1] + sent;
                var w = Uneven(true); foreach (var (u, _) in w.Units.Take(3)) u.Value *= strong; w.Buy = new AiBuy(new List<AiCard>(), new System.Random(1)) { Plus = true, Free = true }; w.Run(5, With(Two(One("8A", "Charlie", "take"), One("8B", "Bravo", "take", Three)))); w.Answer = With(Nothing); w.Run(85); Tune.Reset(); return (w.Event("uneven:"), w.State.Contains("\"even_share\""), w.Buy.Weak); }
            var was = Try(""); Check("E2 today", was.told && was.share && was.weak == 1, $"told {was.told}, share {was.share}, unasked units join group {"ABCD"[was.weak]} on the poorest zone"); var off = Try("\"even_told\":0,\"buy_weak\":0"); Check("E2 off", !off.told && !off.share && off.weak == 0, $"told {off.told}, share {off.share}, they join {"ABCD"[off.weak]}"); var main = Try("\"buy_weak\":2"); Check("E2 main effort", main.weak == 0, $"with 2 they join {"ABCD"[main.weak]}, where most of the team goes"); main = Try("\"buy_weak\":2", 20f); Check("E2 main effort", main.weak == 1, $"and B when B is the strong one: {"ABCD"[main.weak]}"); was = Try("", 20f); Check("E2 today", was.weak == 0, $"today they would join {"ABCD"[was.weak]} then");
        }
        {   // E1: uneven points are told, the staff sends nobody
            var w = Uneven(true); w.Run(5, Two(One("8A", "Charlie", "take"), One("8B", "Bravo", "take", Three))); w.Answer = Nothing; w.Run(85); Check("E1 uneven", w.Event("uneven:") && !w.Log.Any(l => l.Contains("EVENED OUT")), $"told {w.Event("uneven:")}, an order from the staff {w.Log.Any(l => l.Contains("EVENED OUT"))}");
        }
    }

    // G5, the general's half of the money
    static void Money(Func<int, System.Random, List<AiCard>> deck)
    {
        var rng = new System.Random(3); var cards = deck(2, rng); var tank = cards.Where(c => c.R == AiRole.Armor).OrderByDescending(c => c.Cost).First(); var squad = cards.Where(c => c.R == AiRole.Inf && c.U.Infantry && c.Rides != null).OrderBy(c => c.Cost).First();
        AiBuy New(bool free = true) => new(cards, new System.Random(5)) { Plus = true, Free = free };
        // the bot has all it must have: only squads are short of the target
        AiBuy.In In(float money, float t, float aa = 100f, float direct = 2000f) => new() { Money = money, Age = t, RearNeed = 3000f, OnHand = 3000f, LrSams = 1, Spaags = 1, Scouts = 2, AaHelis = 1, FrontAas = 1, Mortars = 1, Tanks = 4, Squads = 13, Fighting = 20, Value = new() { [AiRole.Armor] = direct * 0.4f, [AiRole.Inf] = direct * 0.3f, [AiRole.AT] = direct * 0.3f, [AiRole.AA] = aa } };
        void Ask(AiBuy b, AiCard c, float t) => b.Ask(new[] { new AiBuy.Request { Name = c.U.Name, Count = 1, At = t } });
        {
            var b = New(); Ask(b, tank, 60f); float money = 0f, spent = 0f; for (float t = 60f; t < 90f; t += 3f) { money += 10f; var q = b.Decide(In(money, t)); if (q != null) { money -= q.Cost; spent += q.Cost; } }
            Check("G5 half", Math.Abs(b.WishFund - 45f) < 6f, $"after 90 points of income the fund holds {b.WishFund:0} (half is 45; the first look sees no income)");
        }
        {
            var b = New(); Ask(b, squad, 60f); float money = 0f; AiBuy.Buy got = null; float at = 0f; bool must = false; for (float t = 60f; t < 400f && got?.Req == null; t += 3f) { if ((int)t % 15 == 0) Ask(b, squad, t); money += 10f; var i = In(money, t); i.FrontAas = 0; i.OnHand = 0f; i.Rear = 1; got = b.Decide(i); at = t; must |= b.StaffWants != null; if (got != null) money -= got.Cost; }
            Check("G5 before the must list", got?.Req != null && !got.Must && b.PaidFund > 0f && must, $"{got?.Card.U.Name} from his list at {at} s, while the staff still wanted something ({b.StaffWants}); from his fund {b.PaidFund:0}");
        }
        {   // his_buys_first (Virgil, NOTE190 and NOTE192). Match game-d8a65a60: 280 points, 275 of them the refund of a fighter in the plane fund, no income; a truck for 40 and his list waited for 15 minutes
            void Set(string numbers) { Tune.Reset(); if (numbers == "") return; using var j = JsonDocument.Parse($"{{\"tune\":{{{numbers}}}}}"); Tune.Read(j.RootElement, _ => { }); }
            (AiBuy b, List<AiBuy.Buy> got) Refund(string numbers, bool list) { Set(numbers); var b = New(); var got = new List<AiBuy.Buy>(); float money = 5f; for (float t = 60f; t < 400f; t += 3f) { if (list && (int)t % 15 == 0) Ask(b, squad, t); if (t == 63f) money += 275f; var i = In(money, t); i.PlanePaid = t >= 63f ? 275f : 0f; i.Rear = 1; i.OnHand = 0f; i.Enemies = 0; var q = b.Decide(i); if (q != null) { money -= q.Cost; got.Add(q); } } Set(""); return (b, got); }
            var (b0, g0) = Refund("", true); Check("B4 the refund", g0.Count == 0, $"0, as today: {g0.Count} purchases in 5 1/2 minutes with 280 points, {b0.PlaneFund:0} of them in the plane fund"); var (b1, g1) = Refund("\"his_buys_first\":1", true); Check("B4 the refund", g1.Count > 0 && g1[0].Req != null, $"1: {g1.Count} purchases, the first {g1.FirstOrDefault()?.Card.U.Name.Trim()} from his list");
            var (b2, g2) = Refund("\"his_buys_first\":1", false); Check("B4 the refund", g2.All(q => q.Req == null) && b2.WishFund == 0f, $"1 with an empty list: nothing is kept for him ({b2.WishFund:0}), the staff's rules hold ({g2.Count} purchases)");
            Check("B4 firsts", g1.Count > 0 && b1.Firsts.All(f => f.Value.at >= 60) && (!b1.Firsts.ContainsKey("truck") || g1.Any(q => q.Card.R == AiRole.Supply)), $"told with second and buyer: {string.Join(", ", b1.Firsts.Select(f => $"{f.Key} at {f.Value.at} s by {(f.Value.his ? "him" : "the staff")}"))}");
            // 65 % rule: taken the first time, told as a fact; no_planes
            AiBuy.Buy Aa(string numbers, out AiBuy b) { Set(numbers); b = New(); var aa = cards.First(c => c.FrontAa && c.U.Vehicle); float money = 400f; AiBuy.Buy got = null; for (float t = 90f; t < 150f && got?.Req == null; t += 3f) { if (t == 90f) Ask(b, aa, t); var i = In(money, t, 2500f, 1500f); got = b.Decide(i); if (got != null) money += 0f; } Set(""); return got?.Req != null ? got : null; }
            var a0 = Aa("", out var ba); Check("B5 taken the first time", a0 == null && ba.Answers.Any(x => x.what.Contains("ask again if you mean it")), "0, as today: refused once with the share"); a0 = Aa("\"general_first\":8", out ba); Check("B5 taken the first time", a0 != null && ba.Answers.Any(x => x.what.StartsWith("for your information")) && !ba.Answers.Any(x => x.what.Contains("ask again")), $"8: bought ({a0?.Card.U.Name.Trim()}), the share is told: {ba.Answers.FirstOrDefault(x => x.what.StartsWith("for your")).what}");
        }
        {
            var b = New(); Ask(b, tank, 60f); float money = 0f; for (float t = 60f; t < 120f; t += 3f) { money += 10f; var q = b.Decide(In(money, t)); if (q != null) money -= q.Cost; } float had = b.WishFund; b.Ask(Array.Empty<AiBuy.Request>()); float before = 0f; for (float t = 120f; t < 171f; t += 3f) { if (t < 160f) before = b.WishFund; money += 10f; var q = b.Decide(In(money, t)); if (q != null) money -= q.Cost; }
            Check("G5 empty list", had > 0f && before > 0f && b.WishFund == 0f, $"{had:0} saved, still {before:0} after 40 s with an empty list, {b.WishFund:0} after 45");
        }
        {   // scout_heli_max: scouts that die at once, 20 min
            var both = Enumerable.Range(1, 40).Select(n => deck(n % 3 + 1, new System.Random(n))).First(l => l.Any(c => c.Scout && c.U.Type == 8) && l.Any(c => c.Scout && c.U.Vehicle)); 
            (int helis, int cars) Scouts(string tune, int alive) { Tune.Reset(); if (tune != "") { using var j = JsonDocument.Parse($"{{\"tune\":{{{tune}}}}}"); Tune.Read(j.RootElement, _ => { }); } var b = new AiBuy(both, new System.Random(5)) { Plus = true, Free = true }; int cars = 0; for (float t = 100f; t < 1300f; t += 3f) { var i = In(500f, t); i.Scouts = alive; i.TeamScoutHelis = b.ScoutHelis; var q = b.Decide(i); if (q?.Scout == true && q.Card.U.Type != 8) cars++; } Tune.Reset(); return (b.ScoutHelis, cars); }
            var free = Scouts("", 1); var two = Scouts("\"scout_heli_max\":2", 1); var none = Scouts("\"scout_heli_max\":0", 0); Check("G6 scouts", free.helis > 2 && two.helis == 2 && two.cars == 0, $"one scout vehicle alive: {free.helis} helicopters without a limit (all its cards), {two.helis} with 2 and {two.cars} more vehicles"); Check("G6 scouts", none.helis == 0 && none.cars > 3, $"limit 0 and no scout alive: {none.helis} helicopters, {none.cars} vehicles");
        }
        {   // the long-range SAM comes before his list and may take his money
            var b = New(); Ask(b, squad, 60f); float money = 100f; bool sam = false; string first = null; for (float t = 60f; t < 400f && first == null; t += 3f) { if ((int)t % 15 == 0) Ask(b, squad, t); money += 10f; var i = In(money, t); i.LrSams = 0; var q = b.Decide(i); if (q != null) { first = q.Card.U.Name; sam = q.Card.LrSam; money -= q.Cost; } } Check("G5 the SAM first", sam && money >= 0f, $"a bot without its long-range SAM buys {first}");
        }
        {   // a unit the staff would not buy now: refused once with the reason, bought when he asks again
            var aa = cards.Where(c => c.R == AiRole.AA && !c.LrSam && c.U.Vehicle).OrderBy(c => c.Cost).First(); var b = New(); float money = 600f; AiBuy.Buy got = null; string why = null; for (float t = 60f; t < 200f && got?.Req == null; t += 3f) { if ((int)t % 15 == 0) { Ask(b, aa, t); b.Told(t); } money += 10f; got = b.Decide(In(money, t, 1500f, 1500f)); if (got != null) money -= got.Cost; why ??= b.Answers.Select(a => a.what).FirstOrDefault(a => a.Contains("ask again")); }
            Check("G5 refused once", why != null && got?.Req != null, $"\"{why}\", then {got?.Card.U.Name}");
            b = New(); int noes = 0; for (float t = 60f; t < 300f; t += 3f) { if ((int)t % 15 == 0) { Ask(b, aa, t); b.Told(t); } b.Decide(In(60f, t, 1500f, 1500f)); noes = b.Answers.Count(a => a.what.Contains("ask again")); } Check("G5 one no", noes is 1 or 2, $"asked for 4 minutes without the money for it: refused {noes} times (a repeat before he has read it may count)");
            b = New(); got = null; for (float t = 60f; t < 200f && got?.Req == null; t += 3f) { if ((int)t % 15 == 0) Ask(b, aa, t); money = 900f; got = b.Decide(In(money, t, 1500f, 1500f)); } Check("G5 read first", got?.Req == null, "is not bought while he has not been told");
        }
        {   // the time bans of Osama and Lateralus stay
            var gun = cards.Where(c => c.R == AiRole.Arty && !c.Mortar).OrderBy(c => c.Cost).First(); var b = New(); bool early = false; float money = 900f; for (float t = 60f; t < 299f; t += 3f) { if ((int)t % 15 == 0) { Ask(b, gun, t); b.Told(t); } money = 900f; var q = b.Decide(In(money, t)); early |= q?.Card.R == AiRole.Arty; } Check("G5 the time bans", !early, "no big gun in the first 5 minutes, however often he asks");
        }
    }
    internal static int Run(Func<int, System.Random, List<AiCard>> deck, bool v) { verbose = v; failed = passed = 0; Locks(); Money(deck); Console.WriteLine($"free: {passed} checks passed, {failed} failed"); return failed == 0 ? 0 : 1; }
}
