// his_half (Osama 2 Jan 2027: "allocate half his money to direct buys and the other to the old system"; Virgil V1111, V1118): what of every point is the general's, in which order his list is bought, how long a line stands. ai-sim TABLES SPAAG half-test
using System.Text.Json;
using FreedomArrow;
internal static class HalfCheck
{
    static int bad, n; static void Is(string what, bool ok, string more = "") { n++; if (!ok) { bad++; Console.WriteLine($"FAIL {what} {more}"); } }
    static void Set(string numbers) { Tune.Reset(); using var j = JsonDocument.Parse($"{{\"tune\":{{\"general_first\":8,{numbers}}}}}"); Tune.Read(j.RootElement, _ => { }); }
    // what the bot has: all it must have, so the staff wants little
    static AiBuy.In In(float money, float t, bool sam = true) => new() { Money = money, Age = t, RearNeed = 3000f, OnHand = 3000f, LrSams = sam ? 3 : 0, Spaags = 3, Scouts = 2, AaHelis = 1, FrontAas = 3, Mortars = 1, Tanks = 4, Squads = 13, Fighting = 20, Value = new() { [AiRole.Armor] = 900f, [AiRole.Inf] = 600f, [AiRole.AT] = 600f }, LightIn = new int[4] };
    internal static int Run(Func<int, System.Random, List<AiCard>> deck)
    {
        foreach (int nation in new[] { 1, 2, 4 }) for (int seed = 1; seed <= 6; seed++)
        {
            string at = $"[{nation}/{seed}]"; var cards = deck(nation, new System.Random(seed)); AiBuy New() => new(cards, new System.Random(seed)) { Plus = true, Free = true, Bot = 1 }; AiBuy.Request Q(AiCard c, float t, int k = 1, bool open = false, int g = 0) => new() { Name = c.U.Name.Trim(), Count = k, At = t, Opening = open, For = g };
            var tank = cards.Where(c => c.R == AiRole.Armor && !c.LightTank).OrderBy(c => c.Cost).First(); var dear = cards.Where(c => c.R == AiRole.Armor).OrderByDescending(c => c.Cost).First(); var squad = cards.Where(c => c.R == AiRole.Inf && c.U.Infantry).OrderBy(c => c.Cost).First(); var aa = cards.Where(c => c.FrontAa && !c.GunAa).OrderBy(c => c.Cost).First();
            // the shares over ten minutes, his list never empty; the plane purse is a quarter of the income and nobody touches it
            foreach (var (half, helped) in new[] { (0.5f, 0), (0.25f, 0), (0.5f, 1) }) foreach (float air in new[] { 0f, 0.25f })
            {
                Set($"\"his_half\":{half.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"his_half_helped\":{helped},\"air_share\":{(air > 0f ? "0.25" : "0")},\"plane_cap\":5000,\"plane_cap_no_strike\":5000"); var b = New(); float money = 2250f, his = 0f, staff = 0f, came = 2250f, purse = 0f;
                for (float t = 0f; t < 600f; t += 1f) { money += 5f; came += 5f; if ((int)t % 15 == 0) b.Ask(new[] { Q(tank, t, 2), Q(squad, t, 2) }, t); var i = In(money, t); i.NoPlanes = true; var p = b.Decide(i); purse = Math.Max(purse, b.PlaneFund); if (p == null) continue; money -= p.Cost; if (p.Req != null) his += p.Cost; else staff += p.Cost; Is($"{at} never more than there is", money >= -0.5f, $"{money}"); }
                string w = $"{at} half {half} helped {helped} air {air}: his {his}, staff {staff}, came {came}, his fund {b.WishFund:0}, purse {b.PlaneFund:0}";
                if (helped == 0) Is("his part to the point, spent or in his fund", Math.Abs(his + b.WishFund - half * came) < 0.02f * came, w); else Is("with the staff's help he has his part at least", his + b.WishFund >= half * came * 0.98f, w);
                Is("the plane purse is a quarter of the income", Math.Abs(b.PlaneFund - 0.25f * (air > 0f ? 3000f : 2700f)) < 90f, w);
            }
            {   // the opening: his list in his order, from his half, at once
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var b = New(); var l = new[] { squad, tank, aa, squad }; b.Ask(l.Select((c, k) => Q(c, -1f, 1, true, k % 3)), -1f); float money = 2250f; var got = new List<AiBuy.Buy>(); for (float t = 0f; t < 3f; t += 0.25f) { var i = In(money, t, false); i.Squads = 0; i.Scouts = 0; i.FrontAas = 0; i.AaHelis = 0; i.Tanks = 0; i.Value = new(); if (b.Decide(i) is { } p) { money -= p.Cost; got.Add(p); } }
                var his = got.Where(p => p.Req != null).Select(p => p.Card.U.Name.Trim()).ToList(); float sum = 0f; var want = new List<string>(); foreach (var c in l) { sum += c.Cost; if (sum <= 1000f) want.Add(c.U.Name.Trim()); } Is($"{at} the opening in his order", his.Take(want.Count).SequenceEqual(want), string.Join(", ", his) + " | want " + string.Join(", ", want)); Is($"{at} the staff buys beside it", got.Any(p => p.Req == null));
            }
            {   // a lost long-range SAM borrows nothing from him
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var b = New(); b.Decide(In(0f, 100f)); b.Ask(new[] { Q(dear, 100f) }, 100f); float money = 0f, fund = 0f; bool sam = false; for (float t = 101f; t < 160f; t++) { money += 5f; var p = b.Decide(In(money, t, false)); if (p != null) { money -= p.Cost; sam |= p.Card.LrSam; if (p.Req != null) break; } Is($"{at} nobody borrows from his fund", b.WishFund >= fund - 0.01f, $"{fund} -> {b.WishFund}"); fund = b.WishFund; }
            }
            {   // his_half_lends_sam: the lost SAM borrows from his half and his list waits for it; the first SAM does not, nor does the SAM of a bot that lost none; 0 as above
                (float sam, float his, bool lent) Lost(int lends, bool lost)
                {
                    Set($"\"his_half\":0.5,\"his_half_helped\":0,\"his_half_lends_sam\":{lends}"); var b = New(); float money = 2250f, fund = 0f, sam = -1f, his = -1f; bool lent = false;
                    if (lost) for (float t = 0f; t < 5f; t++) if (b.Decide(In(money, t, false)) is { } p) { money -= p.Cost; if (p.Card.LrSam) break; }
                    Is($"{at} the first SAM stood", !lost || b.LrBought == 1); float had = lost ? 100f : 0f; for (float t = 90f; t < had; t++) { var i = In(0f, t); i.LrSams = 1; b.Decide(i); }
                    money = 0f; b.Decide(In(0f, 100f, false)); b.Ask(new[] { Q(dear, 100f) }, 100f); fund = b.WishFund;
                    for (float t = 101f; t < 500f && (sam < 0f || his < 0f); t++) { money += 5f; if ((int)t % 30 == 0) b.Ask(new[] { Q(dear, t) }, t); if (b.Decide(In(money, t, sam >= 0f)) is { } p) { money -= p.Cost; if (p.Card.LrSam && sam < 0f) { sam = t; lent |= b.WishFund < fund - 0.01f; } if (p.Req != null && his < 0f) his = t; } Is($"{at} never more than there is, lends {lends}", money >= -0.5f && b.WishFund >= -0.01f && b.WishFund <= money + 0.5f, $"{money} fund {b.WishFund}"); fund = b.WishFund; }
                    return (sam, his, lent);
                }
                var no = Lost(0, true); var yes = Lost(1, true); var first = Lost(1, false); var first0 = Lost(0, false); string w = $"0: {no}, 1: {yes}, first SAM at 1: {first}, at 0: {first0}";
                Is($"{at} 0: nobody borrows for the lost SAM", !no.lent, w); Is($"{at} 1: the lost SAM borrows", yes.lent, w); Is($"{at} 1: it is back sooner", yes.sam > 0f && (no.sam < 0f || yes.sam < no.sam), w); Is($"{at} 1: his own line is not forgotten", yes.his < 0f || yes.his > yes.sam, w); Is($"{at} a first SAM borrows nothing", !first.lent && first == first0, w);
            }
            {   // his_buys_first beside his_half changes nothing (the first build with his_half meets a server that sends 0.5); a lost SAM the deck has no more of blocks nobody
                string Row(string more, bool gone) { Set($"\"his_half\":0.5,\"his_half_lends_sam\":1,\"air_share\":0.25,\"plane_cap\":5000{more}"); var b = New(); float money = 2250f; var got = new List<string>(); int sams = 0; var used = new Dictionary<int, int>(); b.Limit = u => (used.GetValueOrDefault(u), gone ? 2 : 99);
                    for (float t = 0f; t < 500f; t++) { money += 5f; if ((int)t % 30 == 0) b.Ask(new[] { Q(dear, t), Q(squad, t) }, t); var i = In(money, t, false); i.LrSams = gone ? 0 : t < 90f ? sams : sams - 1; i.NoPlanes = true; if (b.Decide(i) is not { } p) continue; money -= p.Cost; if (p.Card.LrSam) { sams++; used[p.Card.U.Id] = used.GetValueOrDefault(p.Card.U.Id) + 1; } got.Add($"{t}:{p.Card.U.Name}:{p.Req != null}:{b.WishFund:0}:{b.PlaneFund:0}"); }
                    if (gone) { int most = sams; float last = got.Where(x => x.Contains(":True:")).Select(x => float.Parse(x.Split(':')[0])).DefaultIfEmpty(0f).Max(); Is($"{at} SAMs run out and his list goes on", last > 300f, $"{most} SAMs, his last purchase at {last}"); } return string.Join("|", got); }
                Is($"{at} his_buys_first changes nothing beside his_half", Row("", false) == Row(",\"his_buys_first\":0.5", false)); Row("", true);
            }
            {   // a line stands 3 minutes without being named again; the newest answer first; 0 takes it off; the stamp of the server wipes nothing
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var b = New(); b.Ask(new[] { Q(tank, -1f, 1, true), Q(squad, -1f, 1, true) }, -1f); b.Decide(In(0f, 1f)); b.Ask(new[] { Q(aa, 20f) }, 19f); Is($"{at} a new line stands before the rest of the opening", b.Requests[0].Name == aa.U.Name.Trim() && b.Requests.Count == 3); b.Ask(new List<AiBuy.Request>(), 30f); Is($"{at} an answer without purchases leaves the list", b.Requests.Count == 3);
                b.Ask(new[] { new AiBuy.Request { Name = "~17~", Flight = true, Count = 1, At = 40f } }, 39f); b.Decide(In(0f, 61f)); Is($"{at} the stamp wipes nothing", b.Requests.Count(q => !q.Flight) == 3, string.Join(", ", b.Requests.Select(q => q.Name))); Is($"{at} the stamp is answered", b.Answers.Any(a => a.what.Contains("~17~")), string.Join(" | ", b.Answers.Select(a => a.what)));
                b.Ask(new[] { Q(squad, 62f) }, 61f); Is($"{at} what he names again comes first", b.Requests.Where(q => !q.Flight).Select(q => q.Name).SequenceEqual(new[] { squad.U.Name.Trim(), aa.U.Name.Trim(), tank.U.Name.Trim() }), string.Join(", ", b.Requests.Select(q => q.Name)));
                for (float t = 63f; t < 199f; t++) b.Decide(In(0f, t)); Is($"{at} 3 minutes after he last named it", b.Requests.Any(q => q.Name == aa.U.Name.Trim()) && !b.Requests.Any(q => q.Name == tank.U.Name.Trim())); for (float t = 199f; t < 202f; t++) b.Decide(In(0f, t)); Is($"{at} then it is gone", !b.Requests.Any(q => q.Name == aa.U.Name.Trim()) && b.Requests.Any(q => q.Name == squad.U.Name.Trim()));
                b.Ask(new[] { Q(squad, 203f, 0) }, 203f); Is($"{at} 0 takes a line off", !b.Requests.Any(q => q.Name == squad.U.Name.Trim()));
            }
            {   // bought while he wrote: the same line from an older state is not bought twice
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var b = New(); b.Ask(new[] { Q(squad, 100f) }, 100f); b.Decide(In(0f, 100f)); int k = 0; float money = 900f; for (float t = 101f; t < 104f; t++) if (b.Decide(In(money, t)) is { Req: not null } p) { k++; money -= p.Cost; } b.Ask(new[] { Q(squad, 106f) }, 100.5f); for (float t = 106f; t < 110f; t++) if (b.Decide(In(money, t)) is { Req: not null }) k++; Is($"{at} not bought twice", k == 1, $"{k}"); b.Ask(new[] { Q(squad, 120f) }, 115f); for (float t = 120f; t < 124f; t++) if (b.Decide(In(money, t)) is { Req: not null }) k++; Is($"{at} asked for again after it: bought again", k == 2, $"{k}");
            }
            {   // short-range AA on his list: the staff does not buy its first one beside it
                int Aas(string numbers) { Set(numbers); var b = New(); b.Decide(In(0f, 70f)); b.Ask(new[] { Q(aa, 70f) }, 70f); float money = 0f; int k = 0, front = 0; for (float t = 71f; t < 130f; t++) { money += 12f; var i = In(money, t); i.FrontAas = front; if (b.Decide(i) is { } p) { money -= p.Cost; if (p.FrontAa) { k++; front++; } } } return k; }
                int with = Aas("\"his_half\":0.5,\"his_half_helped\":1"); Is($"{at} one AA, not two at once", with >= 1);
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var c = New(); c.Decide(In(0f, 70f)); c.Ask(new[] { Q(aa, 70f) }, 70f); var j = In(aa.Cost * 1.6f, 131f); j.FrontAas = 0; var first = c.Decide(j); Is($"{at} the staff leaves the first AA to his line", first == null || !(first.FrontAa && first.Req == null), first?.Why);
            }
            if (cards.Where(c => c.R == AiRole.Air && c.Strike && !c.Sead && AiDeck.Missiles(c)).OrderBy(c => c.Cost).FirstOrDefault() is { } plane && cards.Any(c => c.Sead && !c.Strike))
                foreach (string air in new[] { "0", "0.25" })
                {   // a plane he names is paid from his part, the purse stays
                    Set($"\"his_half\":0.5,\"his_half_helped\":0,\"air_share\":{air},\"plane_cap\":5000"); var b = New(); var i0 = In(4000f, 300f); i0.Seads = 1; i0.Enemies = 5; i0.NoPlanes = true; b.Ask(new[] { new AiBuy.Request { Name = plane.U.Name.Trim(), Count = 1, At = 300f } }, 300f); var p0 = b.Decide(i0); float purse = b.PlaneFund, fund = b.WishFund; b.Ask(new[] { Q(plane, 300f) }, 300f); var i = In(4000f - (p0?.Cost ?? 0), 301f); i.Seads = 1; i.Enemies = 5; var p = b.Decide(i); Is($"{at} air {air}: his plane is bought", p?.Req != null && p.Card.R == AiRole.Air, $"{plane.U.Name} {plane.Cost}: {p?.Card.U.Name} {p?.Why} | {string.Join(" | ", b.Answers.Select(a => a.what))}"); if (p?.Req != null) Is($"{at} air {air}: from his part", Math.Abs(b.WishFund - (fund - p.Cost)) < 1f && b.PlaneFund >= purse - 1f, $"fund {fund} -> {b.WishFund}, cost {p.Cost}, purse {purse} -> {b.PlaneFund}");
                }
        }
        Tune.Reset(); Is("0 when nobody sends it", Tune.HisHalf.Value == 0f && Tune.HisHelped.Value == 1f && Tune.HisLendsSam.Value == 0f); Console.WriteLine($"half-test: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
    }
}
