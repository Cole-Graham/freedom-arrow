// Offline test of the FA Commander's buying: plays every bot deck of the US, Russia and China for 20 minutes against the merged tables of a built
// package and checks each of Lateralus's buying rules on every purchase. Exit code 1 when a rule fails. usage: ai-sim TABLES_DIR SPAAG_JSON [matches] [-v]
using System.Text.Json;
using FreedomArrow;
namespace MelonLoader { internal static class MelonLogger { public static void Msg(string s) => Console.WriteLine(s); public static void Warning(string s) => Console.WriteLine("WARNING " + s); } }
namespace FreedomArrow
{
    internal static class SpaagWeapons { internal static HashSet<int> Ids = new(); internal static bool Listed(int id) => Ids.Contains(id); }
    internal static class Program
    {
        sealed class Db : IAiDb
        {
            readonly Dictionary<int, AiUnit> units = new(); readonly Dictionary<int, List<AiUnit>> specs = new();
            public readonly List<(int id, int country, string name)> Specs = new();
            static int I(JsonElement r, string f) => r.TryGetProperty(f, out var v) && v.ValueKind == JsonValueKind.Number ? (int)v.GetDouble() : 0;
            static bool B(JsonElement r, string f) => r.TryGetProperty(f, out var v) && v.ValueKind == JsonValueKind.True;
            public Db(string dir)
            {
                JsonElement T(string n) => JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, n + ".json"))).RootElement;
                foreach (var r in T("Units").EnumerateArray()) units[I(r, "Id")] = new AiUnit { Id = I(r, "Id"), Name = r.GetProperty("Name").GetString() ?? "", Stealth = r.TryGetProperty("Stealth", out var st) && st.ValueKind == JsonValueKind.Number ? (float)st.GetDouble() : 1f, Cost = I(r, "Cost"), OriginalCost = I(r, "OriginalCost"), Type = I(r, "Type"), Role = I(r, "Role"), Category = I(r, "CategoryType"), Seats = I(r, "InfantrySlots"), Country = I(r, "CountryId"), Shown = B(r, "DisplayInArmory"), IsMod = B(r, "IsUnitModification") };
                foreach (var r in T("SpecializationAvailabilitiesJson").EnumerateArray()) { int s = I(r, "SpecializationId"); if (!specs.TryGetValue(s, out var l)) specs[s] = l = new(); if (units.TryGetValue(I(r, "UnitId"), out var u)) l.Add(u); }
                foreach (var r in T("SpecializationsJson").EnumerateArray()) if (B(r, "ShowInHangar") && !AiDeck.InDevelopment(I(r, "Id"), r.GetProperty("Name").GetString() ?? "")) Specs.Add((I(r, "Id"), I(r, "CountryId"), r.GetProperty("Name").GetString()));
            }
            public IEnumerable<AiUnit> Spec(int s) => specs.TryGetValue(s, out var l) ? l : new List<AiUnit>();
            public IEnumerable<AiUnit> Country(int c) => units.Values.Where(u => u.Country == c);
            public IEnumerable<AiUnit> All => units.Values;
            public AiUnit Get(int id) => units.TryGetValue(id, out var u) ? u : null;
        }
        // vanilla's bot profiles (Latest.log of a vs AI match: AiConfig bot profiles)
        static readonly Dictionary<int, List<(string, int, int)>> Profiles = new() { [1] = new() { ("RU Tanks", 8, 0), ("RU VDV", 7, 0), ("RU Morskaya", 10, 0), ("RU Motostrelki", 9, 0), ("RU Mechanized", 15, 0), ("RU Defense", 12, 0) }, [2] = new() { ("US Armored", 4, 0), ("US Airborne", 5, 0), ("US Marines", 3, 0), ("US Stryker", 6, 0), ("US SOF", 13, 0), ("Baltic AI", 16, 0) }, [4] = AiDeck.ChinaProfiles };
        sealed class Unit { public AiRole R; public float Value, Dies; public AiCard C; public bool Lr, Spaag; }

        static int Main(string[] a)
        {
            if (!a.Contains("purse-test")) Tune.AirShare.Today = Tune.AirShare.Value = 0f;   // the older checks are about the plane fund before the locked purse
            if (a.Length > 1 && a[0] == "marks") return MarksSim.Run(a[1], a.Contains("-v"));
            if (a.Length > 0 && a[0] == "cover") return CoverSim.Run();
            if (a.Length > 0 && a[0] == "botdecks")
            {   // BotDeckPicks: the host's deck choice for the bots, dev builds only (Osama 1 Jan 2027, Virgil V994)
                int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
                BotDeckPicks.Put("Bravo|0", "FA1-abc", "US Air Stryker");
                foreach (var (v, on) in new[] { ("1.0.1-dev.12", true), ("1.0.1-rc.1", false), ("1.0.1", false), ("", false) }) { Check($"'{v}': {(on ? "on" : "off")}", BotDeckPicks.On(v) == on); Check($"'{v}': the bot with a stored pick gets {(on ? "it" : "null")}", BotDeckPicks.Of("Bravo|0", v) == (on ? "FA1-abc" : null)); Check($"'{v}': a bot without one gets null", BotDeckPicks.Of("Alpha|1", v) == null); }
                Check("removed", BotDeckPicks.Remove("Bravo|0") && BotDeckPicks.Of("Bravo|0", "1.0.1-dev.12") == null); Console.WriteLine($"botdecks: {n - bad} of {n} passed"); return bad == 0 ? 0 : 1;
            }
            if (a.Length > 0 && a[0] == "nations")
            {   // BotNations: the lobby's nation buttons (Lateralus 28 Dec 2026)
                int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
                foreach (int host in new[] { 1, 2, 4 }) for (int seed = 0; seed < 997; seed += 83) for (int slot = 0; slot < 5; slot++)
                {
                    foreach (var any in new[] { null, new int[0], new[] { 5 } }) { Check("ANY, or Eurocorp alone: the host's team plays his nation", BotNations.Of(any, slot, seed, true, host) == host); Check("ANY: the other team is one nation", BotNations.Of(any, slot, seed, false, host) == BotNations.Of(any, 0, seed, false, host)); }
                    foreach (int c in new[] { 1, 2, 4 }) foreach (bool own in new[] { true, false }) Check($"only {c}", BotNations.Of(new[] { c }, slot, seed, own, host) == c);
                    Check("Eurocorp is left out of a list", BotNations.Of(new[] { 5, 4 }, slot, seed, false, host) == 4);
                    Check("the order of the clicks does not matter", BotNations.Of(new[] { 4, 1 }, slot, seed, false, host) == BotNations.Of(new[] { 1, 4 }, slot, seed, false, host));
                    foreach (var l in new[] { new[] { 1, 4 }, new[] { 2, 4 }, new[] { 1, 2, 4 } }) Check("every nation of the list plays", Enumerable.Range(slot, l.Length).Select(i => BotNations.Of(l, i, seed, false, host)).OrderBy(x => x).SequenceEqual(l));
                }
                foreach (var map in new[] { "", "[FA] [3v3] Dam vs AI 0.2" }) { var g = Enumerable.Range(0, 2991).GroupBy(i => BotNations.Of(null, 0, BotNations.Seed(7000000L + i, map), false, 2)).ToDictionary(x => x.Key, x => x.Count()); Check("ANY: Russia, the US and China about a third each: " + string.Join(" ", g), g.Count == 3 && g.Values.All(v => v is > 900 and < 1100)); }
                Check("offline tests as before", BotNations.Offline(false, 2) == 1 && BotNations.Offline(false, 4) == 2 && BotNations.Offline(false, 1) == 2 && BotNations.Offline(true, 4) == 4);
                Check("text", BotNations.Text(new[] { 2, 4 }) == "US+CN" && BotNations.Text(new int[0]) == "ANY");
                Console.WriteLine($"nations: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
            }
            if (a.Length > 0 && a[0] == "regular") return RegularCheck.Run();
            if (a.Length > 0 && a[0] == "advance") return AdvanceCheck.Run();
            if (a.Length > 0 && a[0] == "look") return LookCheck.Run();
            if (a.Length > 0 && a[0] == "guns") return GunsCheck.Run(a.Length > 1 ? a[1] : "");
            if (a.Length > 0 && a[0] == "hit-smoke") return HitSmokeCheck.Run();
            if (a.Length > 0 && a[0] == "missiles") return MissilesCheck.Run();
            if (a.Length > 0 && a[0] == "squad") return SquadSim.Run(a.Contains("-v"));
            if (a.Length > 0 && a[0] == "ground") return GroundSim.Run(a.Length > 1 && int.TryParse(a[1], out var gm) ? gm : 40, a.Contains("-v"));
            bool opener = a.Contains("opener");
            var dir = a[0]; SpaagWeapons.Ids = JsonDocument.Parse(File.ReadAllText(a[1])).RootElement.GetProperty("weapons").EnumerateArray().Select(x => x.GetInt32()).ToHashSet();
            int matches = a.Length > 2 && int.TryParse(a[2], out var mm) ? mm : 600; bool verbose = a.Contains("-v");
            foreach (var t in AiFacts.Tables) AiFacts.Source[t] = File.ReadAllText(Path.Combine(dir, t + ".json"));
            var db = new Db(dir); if (!AiFacts.Ready) return 2;
            if (a.Contains("ban-test"))
            {   // AiDeck.NeverBought: each unit of it is on a card of a spec the bots play (or this says nothing), and no deck built from such a spec has it; the deck still has its other tanks
                int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
                foreach (var id in AiDeck.NeverBought)
                {
                    var on = db.Specs.Where(s => db.Spec(s.id).Any(u => u.Id == id && u.Shown && !u.IsMod && u.Cost > 0)).ToList(); Check($"unit {id} is on a card of a spec the bots play", on.Count > 0);
                    foreach (var s in on) { var deck = AiDeck.Build(db, new List<int> { s.id }, s.country, true, out _); Check($"unit {id} is in no deck of spec {s.id} {s.name}", deck.All(c => c.U.Id != id)); Check($"spec {s.id} {s.name} still has tanks", deck.Any(c => c.R == AiRole.Armor)); }
                }
                Console.WriteLine($"ban-test: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
            }
            if (a.Contains("armour-test"))
            {   // the general's team draws a deck with the country's heavy tanks more often (AiDeck.ArmourWeight), the ordinary bots as before; every deck keeps its long-range SAM
                int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) bad++; if (!ok || verbose) Console.WriteLine((ok ? "ok   " : "FAIL ") + what); }
                foreach (int c in new[] { 1, 2, 4 })
                {
                    var live = db.Specs.Where(s => s.country == c).Select(s => s.id).Where(s => c != 2 || s is 3 or 4 or 5 or 6 or 13).ToList(); int Heavy(int s) => AiDeck.Build(db, new List<int> { s }, c, true, out _).Where(x => x.R == AiRole.Armor && AiClass.Of(x.U) is "heavy tank" or "super heavy tank").Select(x => x.U.Id).Distinct().Count();
                    int best = live.OrderByDescending(Heavy).First(); Check($"country {c}: spec {best} has the most heavy tanks ({Heavy(best)}) and is the only one of the list", AiDeck.ArmourSpecs.Contains(best) && live.Count(AiDeck.ArmourSpecs.Contains) == 1);
                    double Share(int w) { var r = new System.Random(5); int k = 0; for (int i = 0; i < 400; i++) { var p = AiDeck.PickSpecs(db, live, Profiles[c], r, out var prof, w); if (w > 1) p = AiDeck.WithBombs(db, live, p, c, r, ref prof); if (p.Any(AiDeck.ArmourSpecs.Contains)) k++; if (p.Distinct().Count() != 2 || !p.Any(s => AiDeck.Build(db, new List<int> { s }, c, true, out _).Any(x => x.LrSam))) bad++; } return k / 400.0; }
                    // three bots of one nation: how many have a medium or heavier tank in the deck (Virgil, NOTE149; a number, no rule)
                    bool Tank(List<int> p) => AiDeck.Build(db, p, c, true, out _).Any(x => x.R == AiRole.Armor && !x.LightTank); var rt = new System.Random(9); var has = Enumerable.Range(0, 1500).Select(_ => { var p = AiDeck.PickSpecs(db, live, Profiles[c], rt, out var prof, AiDeck.ArmourWeight); return Tank(AiDeck.WithBombs(db, live, p, c, rt, ref prof)); }).ToList(); double one = has.Count(x => x) / 1500.0;
                    if (verbose) Console.WriteLine($"     country {c}: {one:P0} of the decks have a medium or heavier tank; of teams of three with 0, 1, 2, 3 such bots: {string.Join(", ", Enumerable.Range(0, 4).Select(k => $"{Enumerable.Range(0, 500).Count(t => has.Skip(3 * t).Take(3).Count(x => x) == k) / 500.0:P0}"))}");
                    double was = Share(1), now = Share(AiDeck.ArmourWeight); Check($"country {c}: decks with it {was:P0} -> {now:P0}", now > was + 0.15 && now < 0.95);
                }
                Console.WriteLine($"armour-test: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
            }
            if (a.Contains("fighter-test"))
            {   // open_fighter (Osama 28 Dec 2026: "in the opener deep seek needs to buy higher quality planes, stealth with long range JATMs or super long range"): the opening fighter of 300 decks a nation, before and with it
                int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
                foreach (int c in new[] { 1, 2, 4 })
                {
                    var live = db.Specs.Where(s => s.country == c).Select(s => s.id).Where(s => c != 2 || s is 3 or 4 or 5 or 6 or 13).ToList(); var r = new System.Random(7); var got = new Dictionary<bool, List<AiCard>> { [false] = new(), [true] = new() };
                    for (int d = 0; d < 300; d++)
                    {
                        var p = AiDeck.PickSpecs(db, live, Profiles[c], r, out string why, AiDeck.ArmourWeight); p = AiDeck.WithBombs(db, live, p, c, r, ref why); var cards = AiDeck.Build(db, p, c, true, out _);
                        foreach (bool on in new[] { false, true })
                        {
                            Tune.Reset(); Tune.Read(JsonDocument.Parse(on ? "{\"tune\":{\"open_fighter\":1}}" : "{}").RootElement, _ => { });
                            var b = new AiBuy(cards, new System.Random(d)) { Plus = true, Free = true }; float money = 2250f; AiCard f = null; var i = new AiBuy.In { Age = 3f, LrSams = 1, AaHelis = 1, Scouts = 2, Value = new() }; for (int k = 0; k < 8 && f == null; k++) { i.Money = money; if (b.Decide(i) is not { } y) break; money -= y.Cost; if (y.Card.R == AiRole.Air) f = y.Card; }
                            Check($"country {c} {string.Join("+", p)}: a fighter with open_fighter {(on ? 1 : 0)}", f != null || !cards.Any(x => x.Asf)); if (f == null) continue; got[on].Add(f);
                            if (!on) Check($"off: as before ({f.U.Name})", f.Asf && !f.Far); else { int top = cards.Where(x => x.Cost <= 600).Max(x => x.OpenRank); Check($"on: the best class of the deck ({f.U.Name})", f.OpenRank == top || top == 0); Check($"no bombs, no drone ({f.U.Name})", !f.Strike && !f.Sead && !(f.Stealthy && f.U.Cost < 200)); }
                        }
                    }
                    foreach (bool on in new[] { false, true }) { var l = got[on]; Console.WriteLine($"country {c}, open_fighter {(on ? 1 : 0)}: {l.Average(x => x.Cost):0} points, stealth {l.Count(x => x.Stealthy) / (double)l.Count:P0}, missiles of 10 km and more {l.Count(x => x.AirReach >= AiCard.TopAam) / (double)l.Count:P0}, both {l.Count(x => x.OpenRank == 4) / (double)l.Count:P0}"); foreach (var g in l.GroupBy(x => $"{x.U.Name.Trim()} {x.Cost} [{x.Loadout}] reach {x.AirReach * 2 / 1000:0.#} km").OrderByDescending(g => g.Count()).Take(12)) Console.WriteLine($"     {g.Count() / 300.0:P0} {g.Key}"); }
                }
                Console.WriteLine($"fighter-test: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
            }
            if (a.Contains("nation-decks"))
            {   // the general as Russia, the US and China (Osama 28 Dec 2026, by Virgil: "we can allow the general to pick Russia or China we should randomize it"): what 400 decks each hold, drawn as Commander.BuildDeck draws them for his team
                int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
                var kinds = new (string name, Func<AiCard, bool> has, double least)[] { ("long-range SAM", c => c.LrSam, 1), ("guard for it", c => c.R == AiRole.AA && !c.LrSam && c.U.Vehicle, 1), ("AA squad or vehicle for the front", c => c.FrontAa, 1), ("tank", c => c.R == AiRole.Armor && !c.LightTank, .5), ("IFV of its own, not a ride", c => c.R == AiRole.Ifv, 0), ("line squad", c => c.R == AiRole.Inf && c.U.Infantry, 1), ("anti-tank team", c => c.R == AiRole.AT && c.U.Infantry, 1),
                    ("gun or rocket artillery", c => c.R == AiRole.Arty && !c.Mortar, .9), ("mortar", c => c.Mortar, 0), ("recon vehicle", c => c.Scout && c.U.Vehicle, .5), ("recon helicopter", c => c.Scout && c.U.Type == 8, 0), ("AA helicopter", c => c.AaHeli, 0), ("fighter", c => c.Asf, .9), ("SEAD plane", c => c.Sead, .8), ("strike plane", c => c.Strike && !c.Sead, .9), ("supply truck", c => c.R == AiRole.Supply, 1) };
                foreach (int c in new[] { 1, 2, 4 })
                {
                    var live = db.Specs.Where(s => s.country == c).Select(s => s.id).Where(s => c != 2 || s is 3 or 4 or 5 or 6 or 13).ToList(); var r = new System.Random(7); var drawn = Enumerable.Range(0, 400).Select(nr => { var p = AiDeck.PickSpecs(db, live, Profiles[c], r, out string why, AiDeck.ArmourWeight); p = AiDeck.WithBombs(db, live, p, c, r, ref why); return (p, cards: AiDeck.Build(db, p, c, true, out _)); }).ToList();
                    Console.WriteLine($"country {c}: " + string.Join(", ", kinds.Select(k => $"{k.name} {drawn.Count(d => d.cards.Any(k.has)) / 400.0:P0}"))); foreach (var k in kinds) Check($"country {c}: {k.name} in {k.least:P0} of the decks", drawn.Count(d => d.cards.Any(k.has)) >= 400 * k.least);
                    foreach (var k in kinds.Where(k => k.least > 0)) { var no = drawn.Where(d => !d.cards.Any(k.has)).GroupBy(d => string.Join("+", d.p.OrderBy(x => x))).Select(g => $"{g.Key} ({g.Count()})").ToList(); if (no.Count > 0) Console.WriteLine($"    no {k.name}: {string.Join(", ", no)}"); }
                    var all = drawn.SelectMany(d => d.cards).GroupBy(x => x.U.Id).Select(g => g.First()).ToList(); var odd = all.Where(x => AiClass.Of(x.U) is "unknown" or "ship").Select(x => x.U.Name).ToList(); Check($"country {c}: every one of its {all.Count} units has a class: {string.Join(", ", odd)}", odd.Count == 0);
                    var text = drawn.Select(d => AiGeneral.DeckText(d.cards, true)).ToList(); Check($"country {c}: every squad stands with its anti-tank reach", text.All(t => System.Text.RegularExpressions.Regex.Matches(t, @"\(\d+ men").Count == System.Text.RegularExpressions.Regex.Matches(t, @"\(\d+ men, (anti-tank \d+ m|no anti-tank weapon)").Count));
                    var planes = drawn.SelectMany(d => d.cards).Where(x => x.R == AiRole.Air).GroupBy(x => x.U.Id).ToList(); var told = planes.Where(g => AiGeneral.AlsoStrikes(g)).Select(g => g.First().U.Name.Trim()).ToList(); Console.WriteLine($"    {planes.Count} planes, {planes.Count(g => g.Any(x => x.Strike && !x.Sead))} with a strike loadout, of these a \"fighter\" by class, so marked in his deck text, {told.Count}: {string.Join(", ", told)}");
                    const string also = " (also with bombs or missiles for ground targets)"; Check($"country {c}: each of them is marked in the deck text and nothing else is", told.Count > 0 && drawn.Zip(text).All(z => { var air = z.First.cards.Where(x => x.R == AiRole.Air && !x.U.Name.Contains("A-10")).GroupBy(x => x.U.Name.Trim()).OrderByDescending(g => g.Any(AiBuy.Escorts)).Take(12); return z.Second.Split(also).Length - 1 == air.Count(g => AiGeneral.AlsoStrikes(g)); }));
                    Check($"country {c}: the deck text fits the server's gate (6,000 letters)", text.All(t => t.Length < 6000));
                    Console.WriteLine($"    deck text {text.Min(t => t.Length)} to {text.Max(t => t.Length)} letters, {all.Count} units; classes: {string.Join(", ", all.GroupBy(x => AiClass.Of(x.U)).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))}"); if (verbose) Console.WriteLine($"    {string.Join("+", drawn[0].p)}: {text[0]}");
                }
                Console.WriteLine($"nation-decks: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
            }
            if (a.Contains("guided-planes"))
            {   // for sead.py, build 615: the guided bombs of every strike plane of the bots' specs, as AiBuy.FloorOfBombs weighs them (Virgil V499). Made from the tables of that build, never by hand: ai-sim TABLES SPAAG guided-planes > tools/ai-general/guided-planes.json
                var l = new SortedDictionary<string, float>(StringComparer.Ordinal); foreach (var s in db.Specs) foreach (var c in AiDeck.Build(db, new List<int> { s.id }, s.country, true, out _)) if (c.R == AiRole.Air && c.Strike && !c.Sead && c.Lgb >= 2 && c.Cost <= 600 && !c.U.Name.Contains("A-10")) l[c.U.Name.Trim()] = Math.Max(l.GetValueOrDefault(c.U.Name.Trim()), c.Bomb);
                Console.WriteLine("JSON " + JsonSerializer.Serialize(new { big = AiDeck.BigBomb, planes = l.ToDictionary(x => x.Key, x => Math.Round(x.Value, 2)) })); return 0;
            }
            if (a.Contains("tanks")) { foreach (var s in db.Specs.OrderBy(s => s.country)) { var k = AiDeck.Build(db, new List<int> { s.id }, s.country, true, out _).Where(c => c.R == AiRole.Armor).GroupBy(c => c.U.Id).Select(g => (c: AiClass.Of(g.First().U), n: g.First().U.Name.Trim(), p: g.Min(x => x.Cost))).ToList(); Console.WriteLine($"{s.country} {s.id} {s.name}: heavy {k.Count(x => x.c is "heavy tank" or "super heavy tank")} | {string.Join(", ", k.OrderByDescending(x => x.p).Select(x => $"{x.n} {x.p} {x.c}"))}"); } return 0; }
            if (a.Contains("smoke-range"))
            {   // the reach of a smoke shell, from the tables (Virgil V926): game = MaxArtyRange as the logs of 615 and 626 print it, units
                int bad = 0; foreach (var (name, game, want) in new[] { ("LAV-M", 1100f, 1100f), ("2S9 Nona-S", 1275f, 1275f), ("2S23 Nona-SVK", 1275f, 1275f), ("PLA PLL-05", 1275f, 1275f), ("2S31 Vena", 1600f, 1450f), ("DLC3 2S40 Floks", 1600f, 1450f), ("MT-LB Mortar", 1275f, 1100f), ("PLA Catalogue PLL-09", 1750f, 1750f), ("2S39 Magnolia", 1450f, 1450f) })
                {
                    var u = db.All.FirstOrDefault(u => u.Name.Trim() == name); float got = u == null ? -1f : AiAdvance.SmokeMax(game, AiFacts.SmokeRange(u.Id)); bool ok = got == want; if (!ok) bad++; Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}: the game says {2f * game:0} m, its smoke shells {(u == null ? 0f : 2f * AiFacts.SmokeRange(u.Id)):0} m, used {2f * got:0} m");
                }
                Console.WriteLine($"smoke-range: {9 - bad} of 9 passed"); return bad > 0 ? 1 : 0;
            }
            if (a.Contains("purse-test")) return PurseCheck.Run(db.Specs, (s, c) => AiDeck.Build(db, new List<int> { s }, c, true, out _), verbose);
            if (a.Contains("sead-test")) return SeadCheck.Run(db.Specs, (s, c) => AiDeck.Build(db, s < 1000 ? new List<int> { s } : new List<int> { s / 1000, s % 1000 }, c, true, out _), verbose);   // 4003: specs 4 and 3 together
            if (a.Contains("foot-test")) return FootCheck.Run(db.All, db.Specs, (s, c) => AiDeck.Build(db, new List<int> { s }, c, true, out _), verbose);
            if (a.Length > 4 && a[2] == "reads") return ReadsCheck.Run(db.Specs, (s, c) => AiDeck.Build(db, s, c, true, out _), a[3], a[4]);
            if (a.Length > 4 && a[2] == "opening") return OpeningCheck.Run(db.Specs, (s, c) => AiDeck.Build(db, s, c, true, out _), a[3], a[4]);
            if (a.Contains("picture-test")) return PictureCheck.Test();
            if (a.Length > 3 && a[2] == "losses") return PictureCheck.Losses(a[3]);
            if (a.Contains("classes")) return PictureCheck.Classes(db.All); if (a.Length > 3 && a[2] == "picture") return PictureCheck.Picture(db, a[3], a.Length > 4 ? int.Parse(a[4]) : -1);
            if (opener) return OpenerSim.Run(db, (c, r) => { var live = db.Specs.Where(s => s.country == c).Select(s => s.id).Where(s => c != 2 || s is 3 or 4 or 5 or 6 or 13).ToList(); return AiDeck.Build(db, AiDeck.PickSpecs(db, live, Profiles[c], r, out _), c, true, out _); }, a);
            if (a.Contains("jobs-test")) return FreeSim.Jobs(verbose);
            if (a.Contains("half-test")) return HalfCheck.Run((c, r) => { var live = db.Specs.Where(s => s.country == c).Select(s => s.id).Where(s => c != 2 || s is 3 or 4 or 5 or 6 or 13).ToList(); return AiDeck.Build(db, AiDeck.PickSpecs(db, live, Profiles[c], r, out _), c, true, out _); });
            if (a.Contains("free")) return FreeSim.Run((c, r) => { var live = db.Specs.Where(s => s.country == c).Select(s => s.id).Where(s => c != 2 || s is 3 or 4 or 5 or 6 or 13).ToList(); return AiDeck.Build(db, AiDeck.PickSpecs(db, live, Profiles[c], r, out _), c, true, out _); }, verbose);
            var fails = new SortedDictionary<string, (int n, string first)>(); void Fail(string rule, string what) { var f = fails.GetValueOrDefault(rule); fails[rule] = (f.n + 1, f.first ?? what); }
            if (Environment.GetEnvironmentVariable("TUNE") is { Length: > 0 } tuned) Tune.Read(JsonDocument.Parse("{\"tune\":{" + tuned + "}}").RootElement, Console.WriteLine);   // numbers of the server for this run
            var stats = new Dictionary<int, Dictionary<string, double>>(); var decks = new HashSet<string>(); int bots = 0; bool free = Environment.GetEnvironmentVariable("PLUS") == "4", full = free || Environment.GetEnvironmentVariable("PLUS") == "3", requests = full || Environment.GetEnvironmentVariable("PLUS") == "2";   // PLUS=2: the LLM's team with a request for a random unit every minute; PLUS=3: with a list that is never empty; PLUS=4: the same, and the general has his own half of the money (AiBuy.Free)
            // CHOSEN=file: decks of players ([[times, {country, specs, cards: [{unit, ride, mods, ridemods}]}]]) instead of drawn ones, one bot each (Osama 31 Dec 2026: "I want the players to be able to choose their own decks for the AI"). Counts what a player's deck does to the rules
            var chosen = Environment.GetEnvironmentVariable("CHOSEN") is { Length: > 0 } cf ? JsonDocument.Parse(File.ReadAllText(cf)).RootElement.EnumerateArray().Select(x => x[1]).Where(x => x.GetProperty("country").GetInt32() is 1 or 2 or 4).ToList() : null; int next = 0; var stuck = new List<string>(); if (chosen != null) matches = (chosen.Count + 2) / 3;
            for (int m = 0; m < matches; m++)
                foreach (int country0 in new[] { 1, 2, 4 })
                {
                    if (chosen != null && next >= chosen.Count) break; int country = chosen == null ? country0 : chosen[next].GetProperty("country").GetInt32();
                    var rng = new System.Random(m * 10 + country); var live = db.Specs.Where(s => s.country == country).Select(s => s.id).ToList();
                    var specs = AiDeck.PickSpecs(db, live, Profiles[country], rng, out var prof); var cards = AiDeck.Build(db, specs, country, true, out var log); bots++;
                    if (chosen != null)
                    {
                        var d = chosen[next++]; List<int> L(JsonElement x, string f) => x.TryGetProperty(f, out var v) ? v.EnumerateArray().Select(y => y.GetInt32()).ToList() : new(); specs = L(d, "specs"); prof = "chosen by a player";
                        var given = d.GetProperty("cards").EnumerateArray().Select(x => new AiDeck.DeckCard { Unit = x.GetProperty("unit").GetInt32(), Ride = x.TryGetProperty("ride", out var r) ? r.GetInt32() : 0, Opts = L(x, "mods"), RideOpts = L(x, "ridemods") }).ToList();
                        cards = AiDeck.FromDeck(db, given, specs, out log); if (cards.Count == 0) { stuck.Add($"deck {next}: {log}"); bots--; continue; }
                        foreach (var c in cards) { var g = given.Where(x => x.Unit == c.U.Id).ToList(); if (g.Count == 0) Fail("chosen: only units of the deck", c.U.Name); if (c.Items != null && !g.Any(x => x.Opts.Where(o => AiFacts.Slots(c.U.Id).Any(sl => sl.Options.Any(y => y.Id == o))).All(o => c.Items.Any(i => i.opt == o)))) Fail("chosen: the loadout of the deck", c.U.Name); if (c.PlusOnly) Fail("chosen: every bot may buy the card", c.U.Name); }
                    }
                    string deck = string.Join("+", specs.OrderBy(x => x)); if (decks.Add(country + ":" + deck) && verbose) Console.WriteLine($"deck {deck} ({prof}): {log}");
                    var buy = new AiBuy(cards, rng) { Plus = Environment.GetEnvironmentVariable("PLUS") is "1" or "2" or "3" or "4", Free = free }; var units = new List<Unit>(); float money = 1500f, stock = 0f, idle = 0f, worst = 0f; var pending = new List<(float t, float kg)>(); AiCard cover = null; float coverAt = 0f;
                    double S(string k, double v) { if (!stats.TryGetValue(country, out var d)) stats[country] = d = new(); return d[k] = d.GetValueOrDefault(k) + v; }
                    float supply = 0f; int arty = 0, seads = 0; bool lrDeck = cards.Any(c => c.LrSam), contact = false; float losses = new[] { 1f, 5f, 1000f }[m % 3];   // heavy, light and no losses: in dev.34 the bots with few losses were the ones that stopped buying
                    string who = $"country {country} deck {deck} seed {m}";
                    var first = new Dictionary<string, float>();
                    if (!lrDeck) Fail("3 a deck has a long-range SAM", who);
                    for (float t = 0f; t < 1200f; t += 3f)
                    {
                        money += 10f; units.RemoveAll(u => u.Dies < t); foreach (var p in pending.Where(p => p.t < t).ToList()) { stock += p.kg; pending.Remove(p); } stock = Math.Max(0f, stock - 15f); contact |= t > 100f;
                        var val = units.GroupBy(u => u.R).ToDictionary(g => g.Key, g => g.Sum(u => u.Value));
                        var i = new AiBuy.In { Money = money, Age = t, RearNeed = 3000f, OnHand = stock + pending.Sum(p => p.kg), Value = val, LrSams = units.Count(u => u.Lr), Scouts = units.Count(u => u.C?.Scout == true), AaHelis = units.Count(u => u.C?.AaHeli == true), FrontAas = units.Count(u => u.C?.FrontAa == true), Spaags = units.Count(u => u.Spaag), Strikes = units.Count(u => u.C.Strike && !u.C.Sead), Seads = units.Count(u => u.C.Sead), Covers = units.Count(u => u.C.Cover && u.R == AiRole.Air),
                            DropTarget = contact && buy.Plus ? new System.Random((int)t * 7 + m).Next(500) : 0, MissileTarget = contact && buy.Plus ? new System.Random((int)t * 11 + m).Next(400) : 0, GuidedTarget = contact && buy.Plus ? new System.Random((int)t * 13 + m).Next(400) : 0, Tanks = units.Count(u => u.R == AiRole.Armor), LightTanks = units.Count(u => u.C?.LightTank == true), LightValue = units.Where(u => u.C?.LightTank == true).Sum(u => u.Value), Squads = units.Count(u => u.C?.U.Infantry == true && u.R is AiRole.Inf or AiRole.AT), Helis = units.Count(u => u.R == AiRole.Heli), CoverHelis = units.Count(u => u.R == AiRole.Heli && u.C.Cover), Fighting = units.Count(u => u.R is not (AiRole.Supply or AiRole.Transport)), Rear = units.Count(u => u.R == AiRole.AA && !u.C.U.Infantry), BigGuns = units.Count(u => u.R == AiRole.Arty && !u.C.Mortar), Gunships = units.Count(u => u.R == AiRole.Heli && !u.C.AaHeli && !u.C.Scout), Enemies = contact ? 2 : 0, ArmourGroups = rng.Next(3), BigTarget = contact ? rng.Next(600) : 0, EnemyArtillery = t > 60f };
                        if (full && t % 15f == 0f) { buy.Told(t); var want = cards.Where(c => c.R is AiRole.Inf or AiRole.Armor or AiRole.AT or AiRole.Ifv).ToList(); buy.Ask(Enumerable.Range(0, 3).Select(_ => new AiBuy.Request { Name = want[rng.Next(want.Count)].U.Name, Count = 2, For = rng.Next(4), At = t }).ToArray()); }
                        else if (requests && !full && t % 60f == 0f) { var q = cards[rng.Next(cards.Count)]; buy.Ask(new[] { new AiBuy.Request { Name = q.U.Name, Count = 1 + rng.Next(2), For = rng.Next(4), At = t } }); S("asked", 1); }
                        if (float.TryParse(Environment.GetEnvironmentVariable("STANCE"), out float stance)) buy.Stance = stance;   // 1 attack, -1 defence (Lateralus 28 Dec 2026)
                        var b = buy.Decide(i); if (b?.Req != null) { S("asked, bought", 1); if (!b.Card.U.Name.Contains(b.Req.Name.Trim()) && !b.Card.Loadout.Contains(b.Req.Name)) Fail("8 a request buys what was asked for", $"{b.Req.Name}: {b.Card.U.Name}"); }
                        if (b == null) { idle = money - buy.PlaneFund - buy.WishFund > 700f ? idle + 3f : 0f; worst = Math.Max(worst, idle); if (cover != null && t - coverAt > 90f) { Fail("2 a bomber's SEAD cover follows", $"{who} t {t}: {cover.U.Name}"); cover = null; } continue; }
                        if (full)
                        {
                            string line0 = $"{who} t {t}: {b.Card.U.Name}"; if (free && b.Why.StartsWith("asked for") && !b.Must) S("money: his list", b.Cost); S("money: AA and supply", b.Card.R is AiRole.AA or AiRole.Supply ? b.Cost : 0f);
                            S(b.Must ? "money: must have" : b.Req != null ? "money: the general's list" : "money: mix", b.Cost); if (b.Card.R == AiRole.Supply) { first.TryAdd("truck", t); if (t < 60f) Fail("9 no supply in the opener", line0); } if (b.Card.Spaag && b.Why.StartsWith("escort")) first.TryAdd("escort", t); if (i.FrontAas > 0 || b.FrontAa) first.TryAdd("front AA", t);
                        }
                        idle = 0f; var c = b.Card; money -= b.Cost; string line = $"{who} t {t}: {c.U.Name} [{c.Loadout}] {b.Cost}";
                        if (verbose && m == 0) Console.WriteLine($"{t,5} {b.Cost,4} {c.R,-10} {c.U.Name} {c.Loadout}{(b.Ride != null ? $" in {b.Ride.Name}{(b.RideArmed ? " (cannon)" : "")}" : "")}{string.Concat(b.Extra.Select(e => " + " + e.U.Name))}{(b.SupplyKg > 0 ? $" {b.SupplyKg:0} kg" : "")} ({b.Why})");
                        if (money < 0f) Fail("a bot pays for what it buys", line);
                        if (t < 300f && c.R == AiRole.Arty) { arty++; if (!c.Mortar || arty > 1) Fail("1 no artillery for 5 min, one mortar at most", line); }
                        if (buy.Plus && t < 60f && c.R == AiRole.Supply) Fail("9 no supply in the opener", line);
                        if (t < 180f && c.Strike) Fail("2 no bombers for 3 min", line);
                        if (c.Strike && !c.Sead) { cover = units.Any(u => u.C.Sead) ? null : c; coverAt = t; S("bombers", 1); } if (c.Sead) { cover = null; seads++; S("sead", 1); if (t < 180f && seads > 1) Fail("5 one SEAD plane in the first 3 min", line); }
                        if (c.R == AiRole.Supply) { supply += b.SupplyKg; if (t < 300f && supply > 3000.5f) Fail("4 at most 3,000 kg of supply in 5 min", line + $" total {supply}"); if (b.SupplyKg <= 0f) Fail("4 trucks are loaded", line); pending.Add((t + 60f, b.SupplyKg)); if (t < 300f) S("supply5", b.SupplyKg); }
                        if (b.Ride != null && AiDeck.Men(c) + b.Extra.Sum(e => AiDeck.Men(e)) > b.Ride.Seats) Fail("6 seats", line); if (c.U.Infantry && b.Ride == null) Fail("6 no squad on foot", line);
                        if (t == 0f && lrDeck && !c.LrSam) Fail("3 the first buy is a long-range SAM", line);
                        void Add(AiRole r, float v, AiCard k, bool lr = false, bool sp = false) => units.Add(new Unit { R = r, Value = v, C = k, Lr = lr, Spaag = sp, Dies = t + losses * (r is AiRole.AA or AiRole.Arty ? 400f : r is AiRole.Air or AiRole.Heli ? 90f : 150f) * (float)(0.4 - Math.Log(1.0 - rng.NextDouble())) });
                        Add(c.R, c.R == AiRole.AirAssault ? b.Cost : c.Cost, c, c.LrSam, c.Spaag && !b.FrontAa || b.Guard); foreach (var e in b.Extra) Add(e.R, e.Cost, e);
                        if (b.Ride != null && c.R != AiRole.AirAssault) Add(b.Ride.Role == AiUnit.IFV ? AiRole.Ifv : AiRole.Transport, AiDeck.Price(b.Ride), c);
                        if (b.Ride?.Role == AiUnit.IFV || c.R == AiRole.Ifv) S("ifv", 1); S("buys", 1); S("spent:" + c.R, b.Cost); if (requests && b.Why.Contains("enemy mass")) S(b.Why.StartsWith("bomber") ? "mass: bombers" : "mass: big guns", 1); if (requests && b.Why.StartsWith("attack helicopter")) S("mass: gunships", 1); if (requests && b.Ride != null && c.R is AiRole.Inf or AiRole.AT) { S("rides", 1); if (b.RideArmed) S("rides with a cannon", 1); } if (c.LrSam) S("lr", 1); if (c.Spaag) S("spaag", 1); if (c.R == AiRole.Air && c.Cover) S("fighters", 1);
                    }
                    if (requests) { S("asked, refused", buy.Answers.Count(a => a.what.Contains(": not"))); if (verbose && m == 0) foreach (var a0 in buy.Answers) Console.WriteLine($"   answer t={a0.at}: {a0.what}"); } S("bots", 1); S("worstIdle", worst); if (worst > 60f) Fail("7 never over 60 s with 700+ points and no buy", $"{who}: {worst} s");
                    if (full) foreach (var (k, has) in new[] { ("truck", cards.Any(c => c.R == AiRole.Supply)), ("escort", lrDeck && cards.Any(c => c.Spaag)), ("front AA", cards.Any(c => c.FrontAa)) })
                        if (has) { float at = first.GetValueOrDefault(k, 9999f); S("first " + k, at); if (at > 180f) Fail($"9 {k} in the first 3 min with a list that is never empty", $"{who}: {at}"); }
                    if (lrDeck && buy.LrBought == 0) Fail("3 every bot gets a long-range SAM", who);
                }
            foreach (var (co, d) in stats) { double n = d["bots"]; Console.WriteLine($"country {co}: per bot in 20 min: {string.Join(", ", d.Where(k => k.Key != "bots").OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value / n:0.#}"))}"); }
            if (stuck.Count > 0) Console.WriteLine($"{stuck.Count} deck(s) without a card a bot can play: {string.Join(" / ", stuck.Take(5))}");
            Console.WriteLine($"{bots} bots, {decks.Count} different decks, {fails.Count} rule(s) failed"); foreach (var f in fails) Console.WriteLine($"FAIL rule {f.Key}: {f.Value.n} times, first: {f.Value.first}");
            return fails.Count == 0 ? 0 : 1;
        }
    }
}
