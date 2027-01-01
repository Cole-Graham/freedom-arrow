// purse-test: a fixed share of the income can only be spent on planes (AiBuy.Locked, air_share; Osama 29 Dec 2026, 22:05: "he spends 25% of his income on planes, it's hard locked to planes").
// Every deck with planes, 25 minutes of purchases with 300 points a minute: P1 nothing on the ground is paid from the purse; P2 the purse gets its share and all refunds; P3 planes really are bought from it; P4 what he names; P5 a plane he waits for does not stop
// his ground list; P6 no_planes and his fund do not open it; P7 a deck without planes has no purse; P8 a flight against a long-range SAM. This is arithmetic of the purchases, no match. usage: ai-sim TABLES SPAAG purse-test [-v]
using System; using System.Collections.Generic; using System.Linq;
namespace FreedomArrow;

internal static class PurseCheck
{
    static int passed, failed; static bool verbose;
    static void Check(string test, bool ok, string what) { if (ok) { passed++; if (verbose) Console.WriteLine($"ok   {test}: {what}"); } else { failed++; if (failed < 40) Console.WriteLine($"FAIL {test}: {what}"); } }
    static AiBuy.In In(float money, float t, float paid) => new() { Money = money, Age = t, PlanePaid = paid, RearNeed = 3000f, OnHand = 3000f, LrSams = 3, Spaags = 3, Scouts = 2, AaHelis = 1, FrontAas = 5, Mortars = 1, Tanks = 4, Squads = 13, Fighting = 20, Enemies = 3, DropTarget = 320, MissileTarget = 320, GuidedTarget = 320, BigTarget = 320,
        Value = new() { [AiRole.Armor] = 700f, [AiRole.Inf] = 600f, [AiRole.AT] = 400f, [AiRole.Ifv] = 300f } };
    static AiBuy New(List<AiCard> d, int seed = 1) => new(d.ToList(), new Random(seed)) { Plus = true, Free = true };
    static AiBuy.Request Ask(string name, float t, int n = 1) => new() { Name = name, Count = n, At = t };
    // P10, his_save_for (Virgil V839, d6): a tank first on his list and two squads behind it, said again every 15 s. When does the tank come, what else came before it, what of the staff's money went into it, and is the plane purse left alone
    static (float at, int others, float help, bool leak) First(List<AiCard> deck, AiCard tank, List<AiCard> squads, float perMinute, float number)
    {
        Tune.HisSaveFor.Value = number; var b = New(deck); b.Decide(In(0f, 400f, 0f)); float money = 0f; int others = 0; bool leak = false;
        for (float t = 403f; t < 1000f; t += 3f)
        {
            money += perMinute / 20f; if ((int)(t - 403f) % 15 == 0) b.Ask(squads.Prepend(tank).Select(c => Ask(c.U.Name.Trim(), t)), t); float purse = b.PlaneFund; var q = b.Decide(In(money, t, 0f)); if (q == null) continue; money -= q.Cost; if (q.Card.R != AiRole.Air && b.PlaneFund + 0.6f < purse) leak = true;
            if (q.Req == null) continue; if (q.Card.U.Id == tank.U.Id) return (t - 403f, others, b.PaidHelp, leak); others++;
        }
        return (999f, others, b.PaidHelp, leak);
    }
    internal static int Run(List<(int id, int country, string name)> specs, Func<int, int, List<AiCard>> build, bool v)
    {
        verbose = v; passed = failed = 0; var shares = new List<float>(); int decks = 0, most = 0; var flights = new List<float>();
        foreach (var s in specs) foreach (float first in new[] { 0f, 0.5f }) foreach (int always in new[] { 0, 1 })
        {
            var deck = build(s.id, s.country); Tune.Reset(); Tune.HisBuysFirst.Value = first; Tune.HisBuysAlways.Value = always; string d = $"spec {s.id} {s.name}, his_buys_first {first}, always {always}"; var planes = deck.Where(c => c.R == AiRole.Air).ToList();
            var ground = deck.Where(c => c.R != AiRole.Air).ToList(); { var b = New(ground); b.Decide(In(0f, 0f, 0f)); b.Decide(In(500f, 60f, 0f)); Check("P7 no planes, no purse", !b.Locked && b.PlaneFund == 0f, d); } if (planes.Count == 0) continue; decks++;
            var tank = ground.Where(c => c.R is AiRole.Armor or AiRole.Ifv or AiRole.Inf && c.Cost < 400).OrderByDescending(c => c.Cost).FirstOrDefault(); bool sead = deck.Any(AiBuy.Escorts), strikes = sead && planes.Any(c => c.Strike && !c.Sead && !c.U.Name.Contains("A-10"));
            {   // a whole match; he always has a ground unit on his list; each plane is home after 60 s and paid back over 60 s
                var b = New(deck); float money = 2250f, purse = 0f, due = 0f, paid = 0f, all = 0f, air = 0f, income = 0f; var back = new List<(float at, float sum)>(); bool leak = false, sum = true; string bad = "";
                for (float t = 0f; t < 1500f; t += 3f)
                {
                    float r = back.Where(q => t >= q.at && t < q.at + 60f).Sum(q => q.sum * 3f / 60f); if (t > 0f) { money += 15f + r; paid += r; income += 15f; due = 0.25f * 15f + r; } else due = 0f; purse = b.PlaneFund;
                    if (tank != null && (int)t % 30 == 0) b.Ask(new[] { Ask(tank.U.Name.Trim(), t, 2) }, t); if ((int)t % 300 == 150) b.Grounded = !b.Grounded;
                    var i = In(money, t, paid); i.Strikes = 0; var q = b.Decide(i); float now = b.PlaneFund;
                    if (q == null || q.Card.R != AiRole.Air) { if (now + 0.6f < purse + due) { leak = true; bad = $"t {t}: purse {purse:0} + {due:0} -> {now:0}, bought {q?.Card.U.Name}"; } } if (q != null && q.Card.R != AiRole.Air && q.Cost > money - now + 0.6f) { leak = true; bad = $"t {t}: {q.Card.U.Name} for {q.Cost}, ground money {money - now:0}"; }
                    if (q == null) continue; if (q.Cost > money + 0.6f) sum = false; money -= q.Cost; if (t >= 60f) { all += q.Cost; if (q.Card.R == AiRole.Air) air += q.Cost; } if (q.Card.R == AiRole.Air) back.Add((t + 60f, q.Cost)); if (b.PlaneFund > money + 1.5f) sum = false;
                }
                Check("P1 nothing on the ground is paid from the purse", !leak, $"{d}: {bad}"); Check("P2 the sums fit", sum, d); if (strikes) { shares.Add(air / Math.Max(1f, 0.25f * income)); Check("P3 planes are bought", air >= 0.25f * income * 0.8f, $"{d}: {air:0} for planes, a quarter of the income is {0.25f * income:0}, {b.PlaneFund:0} left in the purse"); }
            }
            var st = planes.FirstOrDefault(c => c.Strike && !c.Sead && !c.U.Name.Contains("A-10") && c.Loadout != "" && c.Cost is > 250 and < 600 && !planes.Any(x => !x.Strike && x.U.Id == c.U.Id && x.Loadout.Contains(c.Loadout))); if (st == null || !sead) continue; string name = st.U.Name.Trim(); AiBuy.Request Named() => new() { Name = name, Count = 1, At = 401f, Loadout = st.Loadout };
            {   // P4 a strike plane by name: from the purse, topped up, then its SEAD plane
                var b = New(deck); b.Decide(In(0f, 400f, 0f)); b.Ask(new[] { Named() }, 401f); AiBuy.Buy one = null, two = null; float money = 1500f; for (float t = 403f; t < 430f && two == null; t += 3f) { var i = In(money, t, 0f); i.Seads = 0; var q = b.Decide(i); if (q == null) continue; money -= q.Cost; if (one == null) one = q; else if (q.Card.R == AiRole.Air) two = q; }
                Check("P4 his strike plane is bought", one != null && one.Card.U.Name.Trim() == name && one.Req != null, $"{d}: {name}, got {one?.Card.U.Name} | {string.Join(" / ", b.Answers.Select(a => a.what))}"); Check("P4 and a SEAD plane behind it", two != null && AiBuy.Escorts(two.Card), $"{d}: {one?.Card.U.Name} {one?.Cost} sead {one?.Card.Sead} strike {one?.Card.Strike}, then {two?.Card.U.Name}, {money:0} left, seads {string.Join(",", b.SeadPlanes())}");
            }
            if (tank != null)
            {   // P5 the plane is too dear now: the ground unit after it on the list is bought all the same
                var b = New(deck); b.Decide(In(0f, 400f, 0f)); b.Ask(new[] { Named(), Ask(tank.U.Name.Trim(), 401f) }, 401f); float money = 300f; if (st.Cost > 330) { AiBuy.Buy q = null; for (float t = 403f; t < 480f && q == null; t += 3f) { q = b.Decide(In(money, t, 0f)); money += 3f; } Check("P5 the ground list goes on", q != null && q.Card.R != AiRole.Air, $"{d}: {q?.Card.U.Name}, saving for {b.Saving}"); }
            }
            {   // P9 the unit limits: the last one is bought, the next is refused with the reason, a role with nothing left is said once; planes all used up and none in the air: the purse opens
                var used = new Dictionary<int, int>(); var b = New(deck); b.Limit = u => (used.GetValueOrDefault(u), 1); float money = 9000f; int over = 0; var gone = new List<string>(); for (float t = 0f; t < 3000f; t += 3f) { money = Math.Max(money, 3000f); gone.AddRange(b.RolesOut()); if (tank != null && t % 30 == 0) b.Ask(new[] { Ask(tank.U.Name.Trim(), t, 2) }, t); var q = b.Decide(In(money, t, 0f)); if (q == null) continue; foreach (var c in q.Extra.Prepend(q.Card)) { used[c.U.Id] = used.GetValueOrDefault(c.U.Id) + 1; if (used[c.U.Id] > 1) over++; } }
                Check("P9 never over the limit", over == 0, $"{d}: {over} units over"); Check("P9 each role is said once", gone.Count == gone.Distinct().Count(), $"{d}: {gone.Count}"); if (tank != null) Check("P9 he is told", b.Answers.Any(a => a.what.Contains("none left")) || used.GetValueOrDefault(tank.U.Id) == 0, $"{d}: {tank.U.Name}");
                string text = AiGeneral.DeckText(deck, true, u => 13), plain = AiGeneral.DeckText(deck, true); Check("P9 the deck text has the limits and stays short enough for the bridge (6,000)", text.Contains(" max 13") && text.Length < 6000 && !plain.Contains(" max "), $"{d}: {plain.Length} -> {text.Length}"); most = Math.Max(most, text.Length);
                var none = New(deck); none.Limit = u => (1, planes.Any(c => c.U.Id == u) ? 1 : 9); none.Decide(In(0f, 60f, 0f)); none.Decide(In(500f, 90f, 0f)); Check("P9 no plane left: the purse is open", !none.Locked && none.PlaneFund == 0f, $"{d}: {none.PlaneFund:0}"); var up = In(500f, 120f, 0f); up.PlanesUp = 1; none.Decide(up); Check("P9 one in the air: it stays", none.Locked, d);
            }
            {   // P8
                int limit = 3; var b = New(deck); b.Limit = u => (0, limit); float money = 0f, saved = -1f; AiBuy.Buy q = null; bool strike = false; for (float t = 200f; t < 3600f; t += 3f) { money += 15f; var i = In(money, t, 0f); i.SamsKnown = 1; var x = b.Decide(i); if (x == null) continue; money -= x.Cost; if (x.Card.R != AiRole.Air) continue; strike |= !AiBuy.Escorts(x.Card); q = x; saved = t; break; }
                Check("P8 SEAD first, before any strike plane: one before 10:00", q != null && !strike && 1 + q.Extra.Count == (saved < 600f ? 1 : saved < 1500f ? 2 : 3) && q.Extra.Prepend(q.Card).All(AiBuy.Escorts) && q.Cost == q.Extra.Prepend(q.Card).Sum(c => c.Cost) && q.Got == 1 + q.Extra.Count && q.Extra.Prepend(q.Card).GroupBy(c => c.U.Id).All(g => g.Count() <= limit), $"{d}: {1 + (q?.Extra.Count ?? 0)} x {q?.Card.U.Name} for {q?.Cost} at {saved:0}"); if (q != null) flights.Add((saved - 200f) / 60f);
                int kinds = deck.Where(AiBuy.Escorts).Select(c => c.U.Id).Distinct().Count(); b = New(deck); b.Limit = u => (0, 1); money = 6000f; q = null; for (float t = 200f; t < 1600f && q == null; t += 3f) { money = Math.Max(money, 6000f) + 15f; var i = In(money, t, 0f); i.SamsKnown = 1; var x = b.Decide(i); if (x?.Card.R == AiRole.Air) q = x; } Check("P8 fewer left in the deck: all of them", q != null && 1 + q.Extra.Count == 1 && AiBuy.Escorts(q.Card), $"{d}: {1 + (q?.Extra.Count ?? 0)} of {kinds}");
                b = New(deck); b.Decide(In(0f, 400f, 0f)); b.Ask(new[] { Named() }, 401f); AiBuy.Buy one = null, two = null; money = 3000f; for (float t = 403f; t < 430f && two == null; t += 3f) { var i = In(money, t, 0f); i.SamsKnown = 1; var x = b.Decide(i); if (x == null) continue; money -= x.Cost; if (x.Card.R != AiRole.Air) continue; if (one == null) one = x; else two = x; } Check("P8 before 10:00 his strike plane with one SEAD plane", one?.Req != null && two != null && two.Got == 1 && AiBuy.Escorts(two.Card), $"{d}: {one?.Card.U.Name}, {two?.Got} x {two?.Card.U.Name}");
                foreach (var (at, size) in new[] { (700f, 2), (1600f, 3) })
                {   // V432: the group first and the strike plane behind it, never fewer for lack of money, and none while a mate's are up
                    b = New(deck); b.Decide(In(0f, at, 0f)); var his = Named(); his.At = at + 1f; b.Ask(new[] { his }, at + 1f); one = two = null; money = 4000f; for (float t = at + 3f; t < at + 30f && two == null; t += 3f) { var i = In(money, t, 0f); if (one != null) i.Seads = size; var x = b.Decide(i); if (x == null) continue; money -= x.Cost; if (x.Card.R != AiRole.Air) continue; if (one == null) one = x; else two = x; }
                    Check($"P9 {size} SEAD planes at {at / 60f:0} min, then his strike plane", one != null && AiBuy.Escorts(one.Card) && one.Got == size && one.Extra.Count == size - 1 && two != null && two.Card.Strike && !two.Card.Sead, $"{d}: {one?.Got} x {one?.Card.U.Name}, then {two?.Card.U.Name}; {string.Join(" / ", b.Answers.Select(a => a.what))}; {b.Saving}; orders {string.Join(",", b.Outcomes)}");
                    int dear = b.SeadPlanes().Max(x => x.price); b = New(deck); b.Decide(In(0f, at, 0f)); q = null; for (float t = at + 3f; t < at + 150f && q == null; t += 3f) { var i = In(size * b.SeadPlanes().Min(x => x.price) - 5f, t, 0f); i.SamsKnown = 1; var x = b.Decide(i); if (x?.Card.R == AiRole.Air) q = x; } Check($"P9 too little for {size}: none, also no single one", q == null, $"{d}: {q?.Got} x {q?.Card.U.Name} for {q?.Cost}");
                    b = New(deck); b.Decide(In(0f, at, 0f)); q = null; for (float t = at + 3f; t < at + 150f && q == null; t += 3f) { var i = In(4000f, t, 0f); i.SamsKnown = 1; i.MateSeads = 2; var x = b.Decide(i); if (x?.Card.R == AiRole.Air && x.Card.Sead) q = x; } Check("P9 a mate's group is up: none", q == null, $"{d}: {q?.Got} x {q?.Card.U.Name}");
                }
                string sp = b.SeadPlanes()[0].name; b = New(deck); b.Decide(In(0f, 400f, 0f)); b.Ask(new[] { Ask(sp, 401f, 3) }, 401f); q = b.Decide(In(2500f, 403f, 0f)); Check("P8 three SEAD planes he asks for start together", q?.Got == 3 && q.Extra.Count == 2 && b.Requests.Count == 0, $"{d}: {q?.Got} x {q?.Card.U.Name}");
            }
        }
        Tune.Reset(); foreach (float income in new[] { 400f, 200f })
        {
            var was = new List<(float at, int others, float help, bool leak)>(); var now = new List<(float at, int others, float help, bool leak)>();
            foreach (var s in specs)
            {
                var deck = build(s.id, s.country); var tank = deck.Where(c => c.R == AiRole.Armor && c.Cost is >= 180 and <= 450).OrderByDescending(c => c.Cost).FirstOrDefault(); var squads = deck.Where(c => c.R == AiRole.Inf && c.Cost is > 60 and < 250).OrderByDescending(c => c.Cost).Take(2).ToList(); if (tank == null || squads.Count < 2) continue;
                var a = First(deck, tank, squads, income, 0f); var c = First(deck, tank, squads, income, 120f); was.Add(a); now.Add(c); Check("P10 his first thing is never later than before", c.at <= a.at, $"spec {s.id} {s.name}, {income:0} a minute: {tank.U.Name.Trim()} {tank.Cost}: {a.at:0} s before, {c.at:0} now"); Check("P10 not a point from the plane purse", !c.leak, $"spec {s.id} {s.name}"); Check("P10 0: no help", a.help == 0f, $"spec {s.id}: {a.help}");
            }
            string L(List<(float at, int others, float help, bool leak)> l) { var o = l.Select(x => x.at).OrderBy(x => x).ToList(); return $"tank after {o[o.Count / 2]:0} s (median), not in 10 min {l.Count(x => x.at > 900f)} of {l.Count}, other things of his before it {l.Average(x => x.others):0.0}, the staff's part {l.Average(x => x.help):0}"; }
            if (was.Count > 0) Console.WriteLine($"his_save_for at {income:0} a minute: 0: {L(was)}\n      120: {L(now)}");
        }
        Tune.Reset(); Console.WriteLine($"purse-test: {passed} of {passed + failed} passed, {decks} decks; money for planes against a quarter of the income: least {shares.DefaultIfEmpty(0f).Min():0.00}, median {shares.OrderBy(x => x).ElementAtOrDefault(shares.Count / 2):0.00}, most {shares.DefaultIfEmpty(0f).Max():0.00} (refunds are spent again); longest deck text {most}; a flight of SEAD planes from the income alone after {flights.DefaultIfEmpty(0f).Min():0.0} to {flights.DefaultIfEmpty(0f).Max():0.0} min"); return failed > 0 ? 1 : 0;
    }
}
