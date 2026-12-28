// foot-test: the engineers' class, the staff that takes no engineer for a rifle squad (Osama 25 Dec 2026: "engineers are specialist squads, not line infantry"), and what the general reads about a squad's reach against vehicles.
// Over the decks of every spec that has an engineer squad beside rifle squads. usage: ai-sim TABLES SPAAG foot-test [-v]
using System; using System.Collections.Generic; using System.Linq;
namespace FreedomArrow;

internal static class FootCheck
{
    static int passed, failed; static bool verbose;
    static void Check(string test, bool ok, string what) { if (ok) { passed++; if (verbose) Console.WriteLine($"ok   {test}: {what}"); } else { failed++; Console.WriteLine($"FAIL {test}: {what}"); } }
    static bool Line(AiCard c) => c.R == AiRole.Inf && c.U.Infantry && !c.Engineer && !c.WeaponTeam && AiClass.Of(c.U) == "line infantry";
    // a bot after the opening that has all it must have; inf = the share of the squads of the infantry role in its ground army of 2,000 points
    static AiBuy.In In(float money, float t, float inf, int tanks = 4, int squads = 13, float armor = 0.4f) => new() { Money = money, Age = t, RearNeed = 3000f, OnHand = 3000f, LrSams = 1, Spaags = 1, Scouts = 2, AaHelis = 1, FrontAas = 5, Mortars = 1, Tanks = tanks, Squads = squads, Fighting = 20,
        Value = new() { [AiRole.Armor] = 2000f * armor, [AiRole.Inf] = 2000f * inf, [AiRole.AT] = 2000f * (1f - armor - inf) * 0.6f, [AiRole.Ifv] = 2000f * (1f - armor - inf) * 0.4f } };
    // what the bot buys in 5 minutes at 10 points every 3 s; ask: a unit the general asks for every 15 s
    static List<AiBuy.Buy> Play(List<AiCard> cards, bool plus, float inf, int seed, AiCard ask = null, int tanks = 4, int squads = 13, float armor = 0.4f)
    {
        var b = new AiBuy(cards.ToList(), new Random(seed)) { Plus = plus, Free = plus }; var got = new List<AiBuy.Buy>(); float money = 0f;
        for (float t = 60f; t < 360f; t += 3f)
        {
            if (ask != null && (int)t % 15 == 0) b.Ask(new[] { new AiBuy.Request { Name = ask.U.Name, Count = 1, At = t } });
            money += 10f; var q = b.Decide(In(money, t, inf, tanks, squads, armor)); if (q != null) { money -= q.Cost; got.Add(q); }
        }
        return got;
    }
    // light tanks (Virgil, NOTE148): the staff of a bot with 13 squads buys for 20 minutes; what it bought stays alive and counts
    static (int light, int real, int share, int most) Tanks(List<AiCard> cards, int seed, string tune, float income = 10f, Dictionary<string, int> names = null, bool lost = false)
    {
        Tune.Reset(); if (tune != "") Tune.Read(System.Text.Json.JsonDocument.Parse($"{{\"tune\":{{{tune}}}}}").RootElement, _ => { });
        var b = new AiBuy(cards.ToList(), new Random(seed)) { Plus = true, Free = true }; float money = 0f, value = 0f, lv = 0f; int light = 0, real = 0, share = 0;
        for (float t = 60f; t < 1260f; t += 3f)
        {
            money += income; if (lost && (int)t % 120 == 0) { value = lv = 0f; } var i = In(money, t, 0.3f, light + real, 40, 0f); i.Value[AiRole.Armor] = value; i.LightTanks = light; i.LightValue = lv; i.LightIn = new[] { light, 0, 0, 0 }; var q = b.Decide(i); if (q == null) continue; money -= q.Cost;
            if (q.Card.R != AiRole.Armor) continue; if (names != null && q.Why.StartsWith("tanks are")) names[$"{q.Card.U.Name.Trim()} {q.Card.Cost}{(q.Card.Aps ? " APS" : "")}"] = names.GetValueOrDefault($"{q.Card.U.Name.Trim()} {q.Card.Cost}{(q.Card.Aps ? " APS" : "")}") + 1; value += q.Card.Cost; if (q.Card.LightTank) { light++; lv += q.Card.Cost; if (q.Why.StartsWith("tanks are")) share++; } else real++;
        }
        Tune.Reset(); return (light, real, share, light);
    }
    static IEnumerable<AiCard> All(AiBuy.Buy q) => q.Extra.Append(q.Card);
    internal static int Run(IEnumerable<AiUnit> all, List<(int id, int country, string name)> specs, Func<int, int, List<AiCard>> build, bool v)
    {
        verbose = v; passed = failed = 0;
        // E1: the list and the class
        var squads = all.Where(u => u.Type == 2).ToList(); var listed = squads.Where(u => AiClass.Engineers.Contains(u.Id)).ToList();
        Check("E1 the list is in the tables", listed.Count == AiClass.Engineers.Count, $"{listed.Count} of {AiClass.Engineers.Count} units of the list are squads of these tables");
        Check("E1 their class", listed.All(u => AiClass.Of(u) == "engineer squad") && squads.Where(u => !AiClass.Engineers.Contains(u.Id)).All(u => AiClass.Of(u) != "engineer squad"), "each squad of the list is an engineer squad and no other squad is");
        var words = new[] { "ngineer", "ionier", "uastator", "ngenery", "gnemet", "apper", "reacher" }; var missed = squads.Where(u => !AiClass.Engineers.Contains(u.Id) && words.Any(w => u.Name.Contains(w))).Select(u => $"{u.Id} {u.Name.Trim()}").ToList();
        Check("E1 nobody with an engineer's name is left out", missed.Count == 0, missed.Count == 0 ? "none" : string.Join(", ", missed));
        // W1: the weapon teams. The two Osama's bots bought (M2 HMG team 148, Mk19 AGL team 149) are in it, no squad of 5 men or more is, and no squad of 4 and fewer is line infantry
        var byId = squads.ToDictionary(u => u.Id);
        var m2 = byId.GetValueOrDefault(148); var mk = byId.GetValueOrDefault(149);
        Check("W1 the two teams", m2 != null && AiClass.Of(m2) == "weapon team" && mk != null && AiClass.Of(mk) == "weapon team", $"M2 HMG team = {(m2 == null ? "not in the tables" : AiClass.Of(m2))}, Mk19 AGL team = {(mk == null ? "not in the tables" : AiClass.Of(mk))}");
        Check("W1 by the number of men", squads.Where(u => AiClass.Of(u) == "weapon team").All(u => AiFacts.SquadSize(u.Id) is > 0 and <= 4) && squads.Where(u => AiClass.Of(u) == "line infantry").All(u => AiFacts.SquadSize(u.Id) is 0 or > 4), $"{squads.Count(u => AiClass.Of(u) == "weapon team")} weapon teams, all of 4 men and fewer; {squads.Count(u => AiClass.Of(u) == "line infantry")} line infantry squads, none of them so small");
        // the guard of a second long-range SAM while the fighting units are 40 % of the army (Virgil, NOTE153): held back, with guard_free bought; with a guard for each SAM nothing more, and no other support either way
        foreach (var s in specs)
        {
            var deck = build(s.id, s.country); if (!deck.Any(c => c.LrSam) || !deck.Any(c => c.Spaag)) continue;
            (int guards, int other) Guards(string tune, int spaags)
            {
                Tune.Reset(); if (tune != "") Tune.Read(System.Text.Json.JsonDocument.Parse($"{{\"tune\":{{{tune}}}}}").RootElement, _ => { }); var b = new AiBuy(deck.ToList(), new Random(3)) { Plus = true, Free = true }; int g = 0, other = 0; float money = 0f;
                for (float t = 700f; t < 1000f; t += 3f) { money += 24f; var i = In(money, t, 0.1f, 1, 40, 0f); i.LrSams = 2; i.Spaags = spaags + g; i.Scouts = 2; i.Value = new() { [AiRole.Inf] = 800f, [AiRole.AA] = 1200f }; var q = b.Decide(i); if (q == null) continue; money -= q.Cost; if (q.Why.StartsWith("escort")) g++; else if (q.Card.R == AiRole.AA || q.Card.R == AiRole.Arty && !q.Card.Mortar) other++; }
                Tune.Reset(); return (g, other);
            }
            var off = Guards("", 1); var on = Guards("\"guard_free\":1", 1); var full = Guards("\"guard_free\":1", 2);
            Check("L7 the guard of a standing SAM", off.guards == 0 && on.guards == 1 && full.guards == 0 && on.other == off.other, $"spec {s.id} {s.name}: today {off.guards}, with guard_free {on.guards}, with two guards already {full.guards}; other support {off.other} / {on.other}");
        }
        // fire support (Virgil, NOTE150): with the number on the light tanks of the general's team and nothing else, with it off nobody
        var veh = all.Where(u => u.Type == 4).ToList(); int sup = veh.Count(u => AiClass.Support(u, true, 1f)); Check("L6 fire support", sup > 0 && veh.All(u => AiClass.Support(u, true, 1f) == (AiClass.Of(u) == "light tank")) && !veh.Any(u => AiClass.Support(u, true, 0f) || AiClass.Support(u, false, 1f)) && !AiClass.Support(null, true, 1f), $"{sup} light tanks of {veh.Count} vehicles; off, or another team: none");
        foreach (var s in specs)
        {
            var deck = build(s.id, s.country); if (!deck.Any(c => c.LightTank)) continue; string d = $"spec {s.id} {s.name}"; bool heavy = deck.Any(c => c.R == AiRole.Armor && !c.LightTank); int most = 0, none = 0, old = 0, share = 0, real = 0;
            for (int seed = 0; seed < 5; seed++) { var x = Tanks(deck, seed, ""); most = Math.Max(most, x.light); share += x.share; real += x.real; none += Tanks(deck, seed, "\"light_tank_cap\":0").light; old += Tanks(deck, seed, "\"light_is_tank\":1").light; }
            Check("L1 light tanks of the staff", most <= 2 && share == 0 && none == 0 && (!heavy || real > 0), $"{d}: at most {most} in 20 minutes, {share} for the tank share, {none} with a cap of 0, {real} real tanks in 5 plays; {old} light ones with the old rule");
            var ask = deck.First(c => c.LightTank); var got = Play(deck, true, 0.30f, 1, ask).FirstOrDefault(q => q.Req != null); Check("L2 his own wish", got != null && got.Card.LightTank, $"{d}: asked for {ask.U.Name.Trim()}, got {got?.Card.U.Name.Trim() ?? "nothing"}");
            string text = AiGeneral.DeckText(deck, true); var bad = deck.Where(c => c.R == AiRole.Armor).GroupBy(c => c.U.Name.Trim()).Where(g => System.Text.RegularExpressions.Regex.IsMatch(text, System.Text.RegularExpressions.Regex.Escape(g.Key) + @" \d+ \(fire support for squads, not a tank\)") != g.First().LightTank).Select(g => g.Key).ToList();
            Check("L3 the deck text", bad.Count == 0, $"{d}: {(bad.Count == 0 ? "the remark stands with every light tank and with no other" : string.Join(", ", bad))}");
        }
        // the tank the share buys (Virgil, NOTE149): with the money for any of them the heaviest class of the deck, one with an active protection system first; with tank_pick 0 as before. And what a bot buys that has 480 a minute and loses its tanks
        foreach (var s in specs)
        {
            var deck = build(s.id, s.country); var tanks = deck.Where(c => c.R == AiRole.Armor && !c.LightTank).ToList(); if (tanks.Count == 0) continue; string d = $"spec {s.id} {s.name}"; string Kind(AiCard c) => AiClass.Of(c.U); var order = new[] { "super heavy tank", "heavy tank", "medium tank" };
            string top = order.First(k => tanks.Any(c => Kind(c) == k)); bool aps = tanks.Any(c => Kind(c) == top && c.Aps); int wrong = 0, n = 0; Tune.Reset();
            for (int seed = 0; seed < 20; seed++) { var b = new AiBuy(deck.ToList(), new Random(seed)) { Plus = true, Free = true }; b.Decide(In(0f, 100f, 0.3f, 0, 40, 0f)); var q = b.Decide(In(3000f, 103f, 0.3f, 0, 40, 0f)); for (int k = 0; k < 8 && q != null && !q.Why.StartsWith("tanks are"); k++) q = b.Decide(In(3000f, 106f + k, 0.3f, 0, 40, 0f)); if (q == null || !q.Why.StartsWith("tanks are")) continue; n++; if (Kind(q.Card) != top || q.Card.Aps != aps) wrong++; }
            var now = new Dictionary<string, int>(); var was = new Dictionary<string, int>(); for (int seed = 0; seed < 10; seed++) { Tanks(deck, seed, "", 24f, now, true); Tanks(deck, seed, "\"tank_pick\":0", 24f, was, true); } string L(Dictionary<string, int> x) => string.Join(", ", x.OrderByDescending(k => k.Value).Select(k => $"{k.Key} x{k.Value}"));
            Check("L4 the heaviest tank first", n > 0 && wrong == 0, $"{d}: {n} purchases, all {top}{(aps ? " with APS" : ", none has APS")}. In 10 plays of 20 minutes: {L(now)}; as before: {L(was)}");
        }
        if (specs.Any(s => s.id == 5) && specs.Any(s => s.id == 4))
        {
            var deck = build(5, 2).Concat(build(4, 2)).ToList(); int light = 0, share = 0, real = 0; for (int seed = 0; seed < 10; seed++) { var x = Tanks(deck, seed, "", 24f, null, true); light += x.light; share += x.share; real += x.real; }
            Check("L5 a deck with light and heavy tanks", share == 0 && real > 0, $"Airborne + Armored: {real} real and {light} light tanks in 10 plays, {share} light ones for the tank share");
        }
        int decks = 0, teamDecks = 0;
        foreach (var s in specs)
        {
            var deck = build(s.id, s.country); var eng = deck.Where(c => c.R == AiRole.Inf && c.Engineer).ToList(); var line = deck.Where(Line).ToList();
            if (eng.Count == 0 && !deck.Any(c => c.WeaponTeam) || line.Count == 0) continue; if (eng.Count > 0) decks++; string d = $"spec {s.id} {s.name}";
            // E2: the staff of the general's team, squads short (5 of 13): none of its squads is an engineer; the normal AI may take one
            int mine = 0, foot = 0, theirs = 0, teams = 0; bool has = deck.Any(c => c.WeaponTeam); if (has) teamDecks++;
            for (int seed = 0; seed < 20; seed++)
            {
                foreach (var q in Play(deck, true, 0.10f, seed, squads: 5)) foreach (var c in All(q)) if (c.U.Infantry) { foot++; if (c.Engineer) mine++; if (c.WeaponTeam) teams++; }
                foreach (var q in Play(deck, false, 0.10f, seed, squads: 5)) foreach (var c in All(q)) if (c.Engineer) theirs++;
            }
            if (has) { Check("W2 the staff takes no weapon team", teams == 0 && foot > 0, $"{d}: {teams} weapon teams among the {foot} squads the staff of the general's team bought in 20 plays"); var team = deck.First(c => c.WeaponTeam); var got = Play(deck, true, 0.30f, 1, team).FirstOrDefault(q => q.Req != null); Check("W3 his own wish", got != null && got.Card.WeaponTeam, $"{d}: asked for {team.U.Name.Trim()}, got {got?.Card.U.Name.Trim() ?? "nothing"}"); }
            if (eng.Count > 0) Check("E2 the staff takes no engineer", mine == 0 && foot > 0, $"{d}: {mine} engineers among the {foot} squads the staff of the general's team bought in 20 plays; the normal AI {theirs}");
            // E3: the general still gets one when he asks for it by name
            var asked = eng.Count == 0 ? null : Play(deck, true, 0.30f, 1, eng[0]).FirstOrDefault(q => q.Req != null);
            if (eng.Count > 0) Check("E3 his own wish", asked != null && asked.Card.Engineer, $"{d}: asked for {eng[0].U.Name.Trim()}, got {asked?.Card.U.Name.Trim() ?? "nothing"}");
            // E4: what he reads about each squad of the deck: its reach against vehicles in metres, or that it has none
            string text = AiGeneral.DeckText(deck, true); int told = 0, wrong = 0; string first = "";
            foreach (var g in deck.Where(c => c.U.Infantry && c.R != AiRole.AirAssault).GroupBy(c => c.U.Name.Trim()))
            {
                var m = System.Text.RegularExpressions.Regex.Match(text, System.Text.RegularExpressions.Regex.Escape(g.Key) + @" \d+ \(\d+ men, (no anti-tank weapon|anti-tank (\d+) m)"); if (!m.Success) continue; told++;
                float r = g.OrderBy(x => x.Cost).First().AtRange; bool ok = r > 0f ? m.Groups[2].Value == $"{2f * r:0}" : m.Groups[1].Value == "no anti-tank weapon"; if (!ok) { wrong++; if (first == "") first = $"{g.Key}: reach {2f * r:0}, text '{m.Groups[1].Value}'"; }
            }
            int bare = System.Text.RegularExpressions.Regex.Matches(text, @"\(\d+ men[,)]").Count - System.Text.RegularExpressions.Regex.Matches(text, @"\(\d+ men, (no anti-tank weapon|anti-tank \d+ m)").Count;
            Check("E4 the reach against vehicles", told >= 5 && wrong == 0 && bare == 0, $"{d}: {told} squads in the deck text, {wrong} with the wrong reach {first}, {bare} without any");
            if (verbose && s.id == 6) Console.WriteLine("     " + string.Join("\n     ", text.Split("; ").Where(x => x.StartsWith("Inf:") || x.StartsWith("AT:"))));
        }
        Check("decks", decks > 0 && teamDecks > 0, $"{decks} specs have an engineer squad beside rifle squads, {teamDecks} of them a weapon team too");
        Console.WriteLine($"foot-test: {passed} checks passed, {failed} failed"); return failed == 0 ? 0 : 1;
    }
}
