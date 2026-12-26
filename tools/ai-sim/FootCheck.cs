// foot-test: the engineers' class and the staff that takes no engineer for a rifle squad (Osama 25 Dec 2026: "engineers are specialist squads, not line infantry"), and the switch "more line infantry" (AiBuy.MoreFoot).
// Over the decks of every spec that has an engineer squad beside rifle squads. usage: ai-sim TABLES SPAAG foot-test [-v]
using System; using System.Collections.Generic; using System.Linq;
namespace FreedomArrow;

internal static class FootCheck
{
    static int passed, failed; static bool verbose;
    static void Check(string test, bool ok, string what) { if (ok) { passed++; if (verbose) Console.WriteLine($"ok   {test}: {what}"); } else { failed++; Console.WriteLine($"FAIL {test}: {what}"); } }
    static bool Line(AiCard c) => c.R == AiRole.Inf && c.U.Infantry && !c.Engineer && AiClass.Of(c.U) == "line infantry";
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
    static IEnumerable<AiCard> All(AiBuy.Buy q) => q.Extra.Append(q.Card);
    internal static int Run(IEnumerable<AiUnit> all, List<(int id, int country, string name)> specs, Func<int, int, List<AiCard>> build, bool v)
    {
        verbose = v; passed = failed = 0; AiBuy.MoreFoot = false;
        // E1: the list and the class
        var squads = all.Where(u => u.Type == 2).ToList(); var listed = squads.Where(u => AiClass.Engineers.Contains(u.Id)).ToList();
        Check("E1 the list is in the tables", listed.Count == AiClass.Engineers.Count, $"{listed.Count} of {AiClass.Engineers.Count} units of the list are squads of these tables");
        Check("E1 their class", listed.All(u => AiClass.Of(u) == "engineer squad") && squads.Where(u => !AiClass.Engineers.Contains(u.Id)).All(u => AiClass.Of(u) != "engineer squad"), "each squad of the list is an engineer squad and no other squad is");
        var words = new[] { "ngineer", "ionier", "uastator", "ngenery", "gnemet", "apper", "reacher" }; var missed = squads.Where(u => !AiClass.Engineers.Contains(u.Id) && words.Any(w => u.Name.Contains(w))).Select(u => $"{u.Id} {u.Name.Trim()}").ToList();
        Check("E1 nobody with an engineer's name is left out", missed.Count == 0, missed.Count == 0 ? "none" : string.Join(", ", missed));
        int decks = 0;
        foreach (var s in specs)
        {
            var deck = build(s.id, s.country); var eng = deck.Where(c => c.R == AiRole.Inf && c.Engineer).ToList(); var line = deck.Where(Line).ToList();
            if (eng.Count == 0 || line.Count == 0) continue; decks++; string d = $"spec {s.id} {s.name}";
            // E2: the staff of the general's team, squads short (5 of 13): none of its squads is an engineer; the normal AI may take one
            int mine = 0, foot = 0, theirs = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                foreach (var q in Play(deck, true, 0.10f, seed, squads: 5)) foreach (var c in All(q)) if (c.U.Infantry) { foot++; if (c.Engineer) mine++; }
                foreach (var q in Play(deck, false, 0.10f, seed, squads: 5)) foreach (var c in All(q)) if (c.Engineer) theirs++;
            }
            Check("E2 the staff takes no engineer", mine == 0 && foot > 0, $"{d}: {mine} engineers among the {foot} squads the staff of the general's team bought in 20 plays; the normal AI {theirs}");
            // E3: the general still gets one when he asks for it by name
            var asked = Play(deck, true, 0.30f, 1, eng[0]).FirstOrDefault(q => q.Req != null);
            Check("E3 his own wish", asked != null && asked.Card.Engineer, $"{d}: asked for {eng[0].U.Name.Trim()}, got {asked?.Card.U.Name.Trim() ?? "nothing"}");
            // F: the switch. Squads at 10 % of the ground army, the bot has its 13 squads and its tanks
            bool Foot(AiBuy.Buy q) => q.Why.StartsWith("line infantry:");
            var off = Play(deck, true, 0.10f, 2); Check("F1 off: nothing changes", !off.Any(Foot), $"{d}: {off.Count(Foot)} such buys with the switch off");
            AiBuy.MoreFoot = true;
            var on = Play(deck, true, 0.10f, 2); var first = on.FirstOrDefault(q => q.Must) ?? on.FirstOrDefault();
            bool whole = deck.Any(c => Line(c) && AiFacts.SquadSize(c.U.Id) > 5);
            Check("F2 on: a rifle squad first", first != null && Foot(first) && Line(first.Card) && on.Where(Foot).All(q => Line(q.Card) && (!whole || AiFacts.SquadSize(q.Card.U.Id) > 5) && All(q).All(c => !c.Engineer)), $"{d}: first buy {first?.Card.U.Name.Trim()} ({first?.Why}); {on.Count(Foot)} of {on.Count} buys are rifle squads for this reason");
            var full = Play(deck, true, 0.30f, 2); Check("F3 on: not above the share", !full.Any(Foot), $"{d}: {full.Count(Foot)} such buys with the squads at 30 %");
            // in turn with the tanks (25 % wanted): the one that is further under its share first
            var tank = Play(deck, true, 0.20f, 2, tanks: 2, squads: 13, armor: 0.10f); var t1 = tank.FirstOrDefault();
            Check("F4 on: the tank first when tanks are further under their share", !deck.Any(c => c.R == AiRole.Armor) || t1 != null && t1.Card.R == AiRole.Armor, $"{d}: tanks 10 % of 25, squads 20 % of 30, first buy {t1?.Card.U.Name.Trim()} ({t1?.Why})");
            var both = Play(deck, true, 0.10f, 2, tanks: 2, squads: 13, armor: 0.15f); var s1 = both.FirstOrDefault();
            Check("F4 on: the squad first when squads are further under theirs", s1 != null && Foot(s1), $"{d}: tanks 15 % of 25, squads 10 % of 30, first buy {s1?.Card.U.Name.Trim()} ({s1?.Why})");   // the shares of this bot stand still, so it shows who is first, not the turns
            var normal = Play(deck, false, 0.10f, 2); Check("F5 on: the normal AI as before", !normal.Any(Foot), $"{d}: {normal.Count(Foot)} such buys by a bot of the normal AI");
            AiBuy.MoreFoot = false;
        }
        Check("decks", decks > 0, $"{decks} specs have an engineer squad beside rifle squads");
        Console.WriteLine($"foot-test: {passed} checks passed, {failed} failed"); return failed == 0 ? 0 : 1;
    }
}
