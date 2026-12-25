// "The general decides" (AiGeneral.Free; Virgil's audit part 9, Osama 24 Dec 2026: "The llm should have more freedom to make choices and decision"): the code says no to an order once, with the reason; the same order again is carried out.
// ai-sim TABLES_DIR SPAAG_JSON free [-v]: exit code 1 when one fails. Each test of an order is also played with the switch off, where the lock has to hold: a test that passes both ways would test nothing
using System.Text.Json;
using FreedomArrow;
internal static class FreeSim
{
    static int failed, passed; static bool verbose;
    static void Check(string test, bool ok, string what) { if (ok) { passed++; if (verbose) Console.WriteLine($"ok   {test}: {what}"); } else { failed++; Console.WriteLine($"FAIL {test}: {what}"); } }

    // one bot (8) with a group A of five units, one spawn on each side, one zone at home and three in the middle
    sealed class World
    {
        internal float T; internal string Answer = "{}", State = ""; internal readonly List<string> Log = new(), States = new(); internal readonly BotForces Army = new(); internal readonly AiGeneral Gen; internal readonly List<OpsEnemy> Es = new();
        internal readonly List<OpsZone> Zones = new() { new() { Id = 1, X = 900, Z = 0, Points = 2, Share = 0.2f }, new() { Id = 2, X = 2000, Z = -1500, Points = 4 }, new() { Id = 3, X = 2000, Z = 0, Points = 4 }, new() { Id = 4, X = 2000, Z = 1500, Points = 4 } };
        internal static readonly string[] Names = { "", "Hotel", "Bravo", "Charlie", "Delta" }; internal readonly List<(OpsUnit u, AiRole k)> Units = new(); internal BattleGroup A => Army.G[0]; internal BattleGroup B => Army.G[1]; internal readonly HashSet<int> Out = new();   // units the planner does not get: they hold a building, stand on watch or are in repair (CommanderGround.cs); they count in the group's points all the same
        internal World(bool free, float t, float x, float z, int n = 5)
        {
            T = t; Army.Init(8, true); AiRole[] kinds = { AiRole.Armor, AiRole.Inf, AiRole.Inf, AiRole.AT, AiRole.Ifv }; for (int i = 0; i < n; i++) Units.Add((new OpsUnit { Id = i + 1, X = x + i * 20, Z = z, Value = 150, Foot = i % 5 is 1 or 2 or 3 }, kinds[i % 5]));
            Gen = new AiGeneral((_, s) => { State = s; States.Add(s); return Task.FromResult(Answer); }, Log.Add, true) { Free = free, Spawn = (0, 0), EnemySpawn = (4000, 0) };
        }
        internal void Run(float seconds, string answer = null)
        {
            if (answer != null) Answer = answer;
            for (float end = T + seconds; T < end; T++)
            {
                Gen.Tick(T, new() { new GeneralBot { Bot = 8, Army = Army, Units = Units.Select(q => new GeneralUnit { Group = Army.Of(q.u.Id), Kind = q.k, X = q.u.X, Z = q.u.Z, Value = q.u.Value, Fights = true }).ToList() } }, Zones, i => Names[i], Es, clock: T);
                if ((int)T % 6 == 0) foreach (var g in Army.Groups().ToList()) AiOps.Plan(g, Units.Where(q => Army.Of(q.u.Id) == g.Part && !Out.Contains(q.u.Id)).Select(q => q.u).ToList(), Es, Zones, Army.Groups().Where(m => m != g).ToList(), 0, 0, T, T, (x, z) => (x, z));
            }
        }
        internal string Zone(BattleGroup g) => g.Zone < 0 ? "none" : Names[g.Zone];
    }
    static string Order(string zone, string stance = "push", string group = "8A", string units = "") => $"{{\"plan\":\"test\",\"groups\":[{{\"group\":\"{group}\",\"zone\":\"{zone}\",\"stance\":\"{stance}\"{units}}}]}}";

    static void Orders()
    {
        foreach (bool free in new[] { true, false })
        {
            string on = free ? "" : " (switch off)";
            {   // G1, committed to its zone
                var w = new World(free, 10, 800, -600); w.Run(20, Order("Bravo")); Check("G1 committed" + on, w.Zone(w.A) == "Bravo" && w.A.Held, $"goes for Bravo and is committed ({w.Zone(w.A)}, held {w.A.Held})");
                w.Run(18, Order("Delta")); Check("G1 committed" + on, w.Zone(w.A) == "Bravo" && w.A.Refusals == 1 && w.A.Insisted == 0 && w.A.Refused?.Contains("committed") == true, $"the first order for Delta is refused with the reason ({w.Zone(w.A)}, refused {w.A.Refusals}: {w.A.Refused})");
                w.Run(24); if (free) Check("G1 committed", w.Zone(w.A) == "Delta" && w.A.Insisted == 1 && w.States.Any(s => s.Contains("\"refused\":\"Delta")), $"the same order again is carried out ({w.Zone(w.A)}, insisted {w.A.Insisted})"); else Check("G1 committed" + on, w.Zone(w.A) == "Bravo" && w.A.Insisted == 0, $"stays refused ({w.Zone(w.A)})");
            }
            if (free)
            {   // another order in between: the count starts anew
                var w = new World(true, 10, 800, -600); w.Run(20, Order("Bravo")); w.Run(18, Order("Delta")); w.Run(15, Order("Bravo")); int before = w.A.Refusals; w.Run(15, Order("Delta")); Check("G1 anew", w.Zone(w.A) == "Bravo" && w.A.Insisted == 0 && w.A.Refusals == before + 1, $"Delta, Bravo, Delta: refused a second time, not carried out ({w.Zone(w.A)}, refused {before} then {w.A.Refusals}, insisted {w.A.Insisted})");
                w.Run(18); Check("G1 anew", w.Zone(w.A) == "Delta" && w.A.Insisted == 1, $"and then carried out ({w.Zone(w.A)}, insisted {w.A.Insisted})");
            }
            if (free)
            {   // an order he repeats before he could read the reason is not insisted on
                var g = new BattleGroup { Free = true }; g.Refuse(4, "x", 10f); bool blind = g.Insists(4, "push"); g.RefusedSeen = true; bool read = g.Insists(4, "attack"), other = g.Insists(3, "push"); g.Refuse(3, "y", 12f); Check("G1 read first", !blind && read && !other && !g.Insists(3, "push"), $"unread {blind}, read {read}, another zone {other}, a new refusal {g.Insists(3, "push")}");
            }
            {   // G1, the last group on a middle zone of ours with the enemy near
                var w = new World(free, 10, 2000, -1500); w.A.Zone = 2; w.Zones[1].Owner = 1; w.Es.Add(new OpsEnemy { X = 3300, Z = -1500, Value = 500, Kind = "tank" }); w.Run(16, Order("Charlie")); Check("G1 last group" + on, w.Zone(w.A) == "Bravo" && w.A.Refused?.Contains("last group") == true, $"the order away is refused with the reason ({w.Zone(w.A)}: {w.A.Refused})");
                w.Run(32); if (free) Check("G1 last group", w.Zone(w.A) == "Charlie" && w.A.Insisted == 1, $"the same order again is carried out ({w.Zone(w.A)}, insisted {w.A.Insisted})"); else Check("G1 last group" + on, w.Zone(w.A) == "Bravo", $"stays refused ({w.Zone(w.A)})");
            }
            foreach (string stance in new[] { "hold", "gather" })
            {   // G2, hold and gather in front of a zone that is not ours
                var w = new World(free, 10, 800, 0); w.Es.Add(new OpsEnemy { X = 2000, Z = 0, Value = 200, Kind = "infantry" }); w.Run(16, Order("Charlie", stance)); Check($"G2 {stance}" + on, w.A.Command?.Stance == "push" && w.A.Refused?.Contains("became push") == true, $"becomes push with the reason ({w.A.Command?.Stance}: {w.A.Refused})");
                w.Run(32); if (free) Check($"G2 {stance}", w.A.Command?.Stance == stance && w.A.Insisted == 1, $"the same order again is carried out ({w.A.Command?.Stance}, insisted {w.A.Insisted})"); else Check($"G2 {stance}" + on, w.A.Command?.Stance == "push", $"stays push ({w.A.Command?.Stance})");
                if (free) { w.Run(60); Check($"G2 {stance}", w.A.Command?.Stance == stance && w.A.Insisted == 1 && w.A.Refusals == 1, $"and stays so while he repeats it ({w.A.Command?.Stance}, refused {w.A.Refusals}, insisted {w.A.Insisted})"); }
            }
            if (free)
            {   // both at once: one no for one order
                var w = new World(true, 10, 800, -600); w.Es.Add(new OpsEnemy { X = 2000, Z = 1500, Value = 200, Kind = "infantry" }); w.Run(20, Order("Bravo")); w.Run(45, Order("Delta", "hold")); Check("G1 and G2", w.Zone(w.A) == "Delta" && w.A.Command.Stance == "hold" && w.A.Refusals == 1 && w.A.Insisted == 1, $"hold Delta from Bravo: refused once, then done as ordered ({w.Zone(w.A)}, {w.A.Command.Stance}, refused {w.A.Refusals}, insisted {w.A.Insisted})");
            }
            {   // G3, an empty zone on our own side in the opening
                var w = new World(free, -20, 100, 0); w.Run(12, Order("Hotel")); if (free) Check("G3 opening", w.A.Command == null && w.A.Refused?.Contains("one vehicle") == true, $"an empty zone on our side is refused with the reason ({w.A.Refused})"); else Check("G3 opening" + on, w.A.Command != null && !w.Zones.First(z => z.Id == w.A.Command.Zone).Home, $"is sent to a middle zone ({World.Names[w.A.Command?.Zone ?? 0]})");
                w.Run(40); if (free) Check("G3 opening", w.Zone(w.A) == "Hotel" && w.A.Insisted == 1, $"the same order again is carried out ({w.Zone(w.A)}, insisted {w.A.Insisted})"); else Check("G3 opening" + on, w.Zone(w.A) != "Hotel", $"never goes there ({w.Zone(w.A)})");
            }
            if (free)
            {   // a group without units yet: he reads the reason as an event
                var w = new World(true, -20, 100, 0); w.Run(40, Order("Hotel", "push", "8B", ",\"units\":{\"Armor\":1,\"Inf\":2}")); Check("G3 new group", w.States.Any(s => s.Contains("refused: 8B to Hotel")) && w.Army.Want.ContainsKey(1) && w.B.Insisted == 1 && w.B.Command?.Zone == 1, $"8B is told as an event, keeps its units, and is sent when he insists (wanted {w.Army.Want.ContainsKey(1)}, insisted {w.B.Insisted}, order {World.Names[w.B.Command?.Zone ?? 0]})");
            }
            {   // G4, uneven points: the event and no order from the staff
                var w = new World(free, 310, 2000, 0, 14); foreach (var (u, _) in w.Units.Take(3)) { u.X = 2000; u.Z = -1500; w.Army.Set(u.Id, 1); } foreach (var (u, _) in w.Units.Skip(3)) { u.X = 700; u.Z = 0; }
                w.Zones[3].Owner = 1; w.A.Zone = 3; w.B.Zone = 2; string both = "{\"plan\":\"test\",\"groups\":[{\"group\":\"8A\",\"zone\":\"Charlie\",\"stance\":\"push\"},{\"group\":\"8B\",\"zone\":\"Bravo\",\"stance\":\"push\",\"units\":{\"Armor\":1,\"Inf\":2}}]}"; w.Run(90, both);
                bool staff = w.States.Any(s => s.Contains("your staff sent")) || w.Log.Any(l => l.Contains("EVENED OUT")), told = w.States.Any(s => s.Contains("uneven:")); Check("G4 uneven" + on, told && staff == !free, $"event {told}, order from the staff {staff}");
            }
        }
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
        Console.WriteLine($"jobs-test: {passed} of {passed + failed} passed"); return failed == 0 ? 0 : 1;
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
        {
            var b = New(); Ask(b, tank, 60f); float money = 0f; for (float t = 60f; t < 120f; t += 3f) { money += 10f; var q = b.Decide(In(money, t)); if (q != null) money -= q.Cost; } float had = b.WishFund; b.Ask(Array.Empty<AiBuy.Request>()); float before = 0f; for (float t = 120f; t < 171f; t += 3f) { if (t < 160f) before = b.WishFund; money += 10f; var q = b.Decide(In(money, t)); if (q != null) money -= q.Cost; }
            Check("G5 empty list", had > 0f && before > 0f && b.WishFund == 0f, $"{had:0} saved, still {before:0} after 40 s with an empty list, {b.WishFund:0} after 45");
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
    internal static int Run(Func<int, System.Random, List<AiCard>> deck, bool v) { verbose = v; Orders(); Money(deck); Console.WriteLine($"free: {passed} checks passed, {failed} failed"); return failed == 0 ? 0 : 1; }
}
