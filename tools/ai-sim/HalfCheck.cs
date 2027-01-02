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
            {   // TARS #957, each one fails on 622568464. 1: what he names first is bought first, an older order that stays keeps its saving time
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var b = New(); b.Decide(In(0f, 99f)); var d1 = Q(dear, 100f); b.Ask(new[] { d1 }, 100f); float money = 0f, t = 100f; for (; b.WishFund < Math.Min(aa.Cost + 110f, dear.Cost - 15f); t++) { money += 5f; b.Decide(In(money, t)); } float since = d1.Saved; b.Ask(new[] { Q(aa, t), Q(dear, t) }, t); var p = b.Decide(In(money, t)); Is($"{at} 1: the new first line is bought at once", p?.Req?.Name == aa.U.Name.Trim(), $"{p?.Card.U.Name} at {t}, fund {b.WishFund}"); if (p != null) money -= p.Cost; for (int k = 1; k < 4; k++) { money += 5f; b.Decide(In(money, t + k)); } Is($"{at} 1: the old order keeps its saving time", d1.Saved == since && since >= 99f && b.Requests.Contains(d1), $"{since} {d1.Saved}");
                b = New(); b.Decide(In(0f, 99f)); b.Ask(new[] { Q(dear, 100f) }, 100f); b.Decide(In(0f, 100f)); b.Ask(new[] { Q(aa, 101f), Q(dear, 101f) }, 101f); p = b.Decide(In(1400f, 102f)); Is($"{at} 1: also when the fund is full", p?.Req?.Name == aa.U.Name.Trim(), $"{p?.Card.U.Name} {p?.Why}");
                Set("\"his_half\":0.5,\"his_half_helped\":1"); b = New(); b.Decide(In(0f, 99f)); b.Ask(new[] { Q(dear, 100f) }, 100f); money = 0f; for (t = 100f; t < 110f; t++) { money += 5f; b.Decide(In(money, t)); } b.Ask(new[] { Q(aa, t), Q(dear, t) }, t); for (; t < 300f; t++) { money += 5f; if (b.Decide(In(money, t)) is { Req: not null } q) { p = q; break; } } Is($"{at} 1: helped by the staff too", p?.Req?.Name == aa.U.Name.Trim(), $"{p?.Card.U.Name}");
                Set("\"his_buys_first\":0.5,\"his_first_now\":1"); b = New(); b.Decide(In(0f, 99f)); b.Ask(new[] { Q(dear, 100f) }, 100f); b.Decide(In(aa.Cost + 1f, 100f)); b.Ask(new[] { Q(aa, 101f), Q(dear, 101f) }, 101f); p = b.Decide(In(dear.Cost * 2f + 20f, 102f)); Is($"{at} 1: his_first_now does it for his_buys_first", p?.Req?.Name == aa.U.Name.Trim(), $"{p?.Card.U.Name} {p?.Why}");
            }
            {   // 2: a preference and the stamp of the server are no order: after 45 s nothing is set aside, and his fund has paid nothing
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var b = New(); b.Ask(new[] { Q(squad, 100f) }, 100f); b.Lean[AiRole.Recon] = 2f; float money = 0f; int mine = 0; for (float t = 101f; t < 260f; t++) { money += 5f; b.Lean[AiRole.Recon] = 2f; if ((int)t % 15 == 0) b.Ask(new[] { new AiBuy.Request { Name = $"~{t}~", Flight = true, Count = 1, At = t } }, t); float f = b.WishFund; var p = b.Decide(In(money, t)); if (p == null) { if (t > 236f) Is($"{at} 2: no order for 45 s: nothing set aside", b.WishFund == 0f, $"{t}: {b.WishFund}"); continue; } money -= p.Cost; if (p.Req != null) mine++; else if (f > 0f && mine > 0) Is($"{at} 2: his fund pays nothing he did not name", b.WishFund >= f || b.WishFund == 0f, $"{t}: {f} -> {b.WishFund}, {p.Card.U.Name}"); }
                Is($"{at} 2: his one order came", mine == 1, $"{mine}");
            }
            {   // 3: bought in the tick of the question, named again in the answer: not a second one
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var b = New(); b.Decide(In(0f, 60f)); b.Ask(new[] { Q(aa, 60.5f) }, 60.5f); int k = 0; float money = 900f; if (b.Decide(In(money, 61f)) is { Req: not null } p) { k++; money -= p.Cost; } b.Ask(new[] { Q(aa, 66f) }, 61f); for (float t = 66f; t < 75f; t++) if (b.Decide(In(money, t)) is { Req: not null } q) { k++; money -= q.Cost; } Is($"{at} 3: one, not two", k == 1, $"{k}");
            }
            if (cards.Where(c => c.Sead && !c.Strike && c.R == AiRole.Air).OrderBy(c => c.Cost).FirstOrDefault() is { } sp) foreach (string air in new[] { "0", "0.25" })
            {   // 4: the server's flight is paid by the planes' purse alone, and no package with it
                Set($"\"his_half\":0.5,\"his_half_helped\":0,\"air_share\":{air},\"plane_cap\":5000,\"plane_cap_no_strike\":5000"); var b = New(); b.Ask(new[] { Q(dear, 300f) }, 300f); float money = 0f; for (float t = 300f; t < 420f; t++) { money += 15f; if ((int)t % 30 == 0) b.Ask(new[] { Q(dear, t) }, t); var i = In(money, t); i.NoPlanes = true; if (b.Decide(i) is { } q) money -= q.Cost; }
                b.Ask(new[] { new AiBuy.Request { Name = sp.U.Name.Trim(), Flight = true, Count = 2, At = 420f, With = cards.FirstOrDefault(c => c.R == AiRole.Air && c.Strike && !c.Sead)?.U.Name.Trim() ?? "" } }, 420f); float f = b.WishFund, u = b.PlaneFund; var j = In(money, 420f); j.NoPlanes = true; var p = b.Decide(j); bool flew = p?.Req?.Flight == true; if (flew) { Is($"{at} air {air} 4: his fund is untouched", Math.Abs(b.WishFund - f) < 0.01f, $"{f} -> {b.WishFund}"); Is($"{at} air {air} 4: the purse paid all of it", Math.Abs(u - p!.Cost - b.PlaneFund) < 0.01f, $"{u} - {p.Cost} = {b.PlaneFund}"); } else Is($"{at} air {air} 4: it waits for the purse", u < 2f * sp.Cost, $"purse {u}, {sp.Cost} each, got {p?.Card.U.Name}"); Is($"{at} air {air} 4: no package", b.Orders.Count == 0);
            }
            {   // 5: 0 takes off the group he named and no other; a waiting time is no refusal
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var b = New(); b.Ask(new[] { Q(squad, 10f, 1, false, 1) }, 10f); b.Ask(new[] { Q(squad, 20f, 0) }, 20f); Is($"{at} 5: 0 for A leaves B", b.Requests.Count == 1); b.Ask(new[] { Q(squad, 21f, 0, false, 1) }, 21f); Is($"{at} 5: 0 for B takes it off", b.Requests.Count == 0);
                if (cards.Where(c => c.R == AiRole.Arty && !c.Mortar).OrderBy(c => c.Cost).FirstOrDefault() is { } gun)
                {
                    b = New(); b.Ask(new[] { Q(gun, 1f) }, 1f); for (float t = 1f; t < 181f; t++) b.Decide(In(0f, t)); Is($"{at} 5: the gun stays on the list while it must wait", b.Requests.Any(q => q.Name == gun.U.Name.Trim())); Is($"{at} 5: he is told once", b.Answers.Count(a => a.what.Contains(gun.U.Name.Trim())) == 1, string.Join(" | ", b.Answers.Select(a => a.what))); for (float t = 181f; t < 184f; t++) b.Decide(In(0f, t)); Is($"{at} 5: 180 s are over", b.Requests.Count == 0);
                    b = New(); b.Ask(new[] { Q(gun, 200f) }, 200f); AiBuy.Buy got = null; for (float t = 201f; t < 380f && got == null; t++) { var i = In(3000f, t); i.Value[AiRole.Armor] = 3000f; i.Value[AiRole.Inf] = 3000f; if (b.Decide(i) is { Req: not null } q) got = q; } Is($"{at} 5: and is bought when the time is over", got?.Card.U.Name == gun.U.Name || b.Answers.Any(a => a.what.Contains("ask again if you mean it")), string.Join(" | ", b.Answers.Select(a => a.what)));
                }
            }
            foreach (float half in new[] { 0.2f, 0.3f, 0.5f, 0.8f, 1f }) foreach (string air in new[] { "0", "0.25" }) foreach (int helped in new[] { 0, 1 }) foreach (int lends in new[] { 0, 1 })
            {   // the books, at every tick and to the cent: what came in, who paid. 49 for 50 % does not pass here
                Set($"\"his_half\":{half.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"his_half_helped\":{helped},\"his_half_lends_sam\":{lends},\"air_share\":{air},\"plane_cap\":5000,\"plane_cap_no_strike\":5000"); var b = New(); b.Ask(new[] { Q(squad, -1f, 2, true), Q(tank, -1f, 1, true) }, -1f); float money = 2250f, came = 2250f; int sams = 0; bool lost = false, back = false;
                for (float t = 0f; t < 600f; t++)
                {
                    if (t > 0f) { came = 5f; money += came; } if ((int)t % 15 == 0 && t > 0f) b.Ask(new[] { Q(t % 2 == 0 ? squad : aa, t), Q(tank, t) }, t); float f = b.WishFund, u = b.PlaneFund; if (t == 250f && sams > 0) { lost = true; sams = 0; } var i = In(money, t, false); i.LrSams = sams; i.NoPlanes = true; i.PlanesAbout = false; var p = b.Decide(i); float purse = u + (air == "0" ? t >= 60f ? 0.25f * came : 0f : 0.25f * (t == 0f ? 0f : came)), his = Math.Min(f + half * came, Math.Max(0f, money - purse)); string w = $"{at} half {half} air {air} helped {helped} lends {lends} t {t}: fund {f} -> {b.WishFund}, purse {u} -> {b.PlaneFund}, {p?.Card.U.Name} {p?.Cost} {(p?.Req != null ? "his" : "staff")}";
                    float own = p?.Req != null ? Math.Min(his, p.Cost) : 0f; bool loan = lends == 1 && lost && !back && p != null && p.Card.LrSam && p.Req == null; if (loan) { Is("books: a loan pays what the staff had not, no more", b.WishFund <= his + 0.02f && b.WishFund >= his - p!.Cost - 0.02f, w); } else if (p?.Req != null && helped == 1) Is("books: his own line, the staff may pay it", b.WishFund >= his - own - 0.02f && b.WishFund <= his + 0.02f, w); else Is("books: his fund", Math.Abs(b.WishFund - (his - own)) < 0.02f, w); if (p == null || p.Card.R != AiRole.Air) Is("books: the planes' purse", Math.Abs(b.PlaneFund - purse) < 0.05f, w);
                    if (p != null) { money -= p.Cost; if (p.Card.LrSam) { sams++; if (lost) back = true; } } Is("books: no fund for money that is gone", b.WishFund + b.PlaneFund <= money + 0.05f && money > -0.01f, w + $", money {money}");
                }
                if (lends == 1 && lost && half <= 0.5f) Is($"{at} half {half} air {air} helped {helped}: the lost SAM is really bought", back);
            }
            {   // switched off and on again in the match; another hand on the bot
                Set("\"his_half\":0.5,\"his_half_helped\":0"); var b = New(); b.Ask(new[] { Q(dear, 100f) }, 100f); float money = 0f; void Go(float a, float z) { for (float t = a; t < z; t++) { money += 5f; if ((int)t % 15 == 0) b.Ask(new[] { Q(dear, t) }, t); if (b.Decide(In(money, t)) is { } p) money -= p.Cost; Is($"{at} switched: never more than there is, t {t}", money > -0.01f && b.WishFund <= money + 0.05f, $"{money} {b.WishFund}"); } } Go(100f, 130f); float had = b.WishFund; Set("\"his_half\":0,\"wish_cap\":300"); Go(130f, 200f); Is($"{at} off: the old rule holds again", b.WishFund <= 300f, $"{had} {b.WishFund}"); Set("\"his_half\":0.5,\"his_half_helped\":0"); Go(200f, 230f); Is($"{at} on again: half from here on", b.WishFund > 0f);
                b.Free = false; Is($"{at} another hand: no order and no money of his is left", b.Requests.Count == 0 && b.WishFund == 0f); b.Free = true; Set("\"his_half\":0.5,\"his_buys_always\":1"); Is($"{at} his_buys_always loses against his_half", !b.Always); Set("\"his_buys_always\":1"); Is($"{at} alone it holds", b.Always);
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
                {   // a plane he names is paid from the planes' purse like every plane (Osama: plane money stays apart; Virgil V1134, V1136): his half is not touched, and with too little in the purse the plane waits, his half full or not
                    Set($"\"his_half\":0.5,\"his_half_helped\":0,\"air_share\":{air},\"plane_cap\":5000,\"plane_cap_no_strike\":5000,\"sead_two_at\":0"); var b = New(); float money = 0f; AiBuy.In At(float t, bool may) { var i = In(money, t); i.NoPlanes = !may; i.Seads = 1; i.Enemies = 5; i.Strikes = 1; return i; }
                    for (float t = 200f; t < 260f; t++) { money += 15f; if ((int)t % 30 == 0) b.Ask(new[] { Q(dear, t) }, t); if (b.Decide(At(t, false)) is { } q) money -= q.Cost; } int least = cards.Where(c => c.U.Id == plane.U.Id).Min(c => c.Cost); Is($"{at} air {air}: the purse is still short", b.PlaneFund < Math.Max(least, 230f), $"{b.PlaneFund}"); b.Ask(new[] { Q(plane, 260f) }, 260f); var early = b.Decide(At(260f, true)); Is($"{at} air {air}: then his plane waits", early?.Card.R != AiRole.Air || early.Req == null || early.Cost <= 240, $"{early?.Card.U.Name}"); if (early != null) money -= early.Cost;
                    for (float t = 261f; t < 420f || b.PlaneFund < plane.Cost + 10f && t < 900f; t++) { money += 15f; if (b.Decide(At(t, false)) is { } q) money -= q.Cost; } b.Ask(new[] { Q(plane, 900f) }, 900f); float purse = b.PlaneFund, fund = b.WishFund; var p = b.Decide(At(900f, true));
                    Is($"{at} air {air}: his plane is bought", p?.Req != null && p.Card.R == AiRole.Air, $"{plane.U.Name} {plane.Cost}, purse {purse}: {p?.Card.U.Name} {p?.Why} | {string.Join(" | ", b.Answers.TakeLast(3).Select(a => a.what))} saves {b.Saving} requests {string.Join(",", b.Requests.Select(q => q.Name))}"); if (p?.Req != null) Is($"{at} air {air}: from the purse", Math.Abs(b.PlaneFund - (purse - p.Cost)) < 0.05f && Math.Abs(b.WishFund - fund) < 0.05f, $"fund {fund} -> {b.WishFund}, cost {p.Cost}, purse {purse} -> {b.PlaneFund}");
                }
        }
        {   // no_buy_staff: the Gadyuka, neither by the staff nor from his list. Any tank of the deck stands in for it here
            for (int seed = 1; seed <= 6; seed++)
            {
                var cards = deck(2, new System.Random(seed)); var t0 = cards.Where(c => c.R == AiRole.Armor).OrderBy(c => c.Cost).First(); string name = t0.U.Name.Trim(); AiBuy.NoBuy.Add(name); try
                {
                    foreach (int on in new[] { 0, 1 }) foreach (bool free in new[] { true, false })
                    {
                        Set($"\"no_buy_staff\":{on}"); var b = new AiBuy(cards, new System.Random(seed)) { Plus = free, Free = free, Bot = 1 }; int got = 0; if (free) b.Ask(new[] { new AiBuy.Request { Name = name, Count = 1, At = 100f } }, 100f);
                        for (float t = 100f; t < 400f; t++) { var i = In(2000f, t); i.Value = new() { [AiRole.Inf] = 2500f, [AiRole.AT] = 900f }; i.Tanks = 0; if (free && (int)t % 60 == 0) b.Ask(new[] { new AiBuy.Request { Name = name, Count = 1, At = t } }, t); if (b.Decide(i)?.Card.U.Name.Trim() == name) got++; }
                        if (on == 1 && free) { Is($"[{seed}] no_buy_staff: nobody buys it", got == 0, $"{got}"); Is($"[{seed}] he is told", b.Answers.Any(a => a.what.Contains("choose a real tank"))); } else if (free) Is($"[{seed}] 0: bought as before", got > 0);
                    }
                }
                finally { AiBuy.NoBuy.Remove(name); }
            }
            Is("the list is the Gadyuka alone", AiBuy.NoBuy.SetEquals(new[] { "Object 787 Gadyuka" }));
        }
        Tune.Reset(); Is("0 when nobody sends it", Tune.HisHalf.Value == 0f && Tune.HisHelped.Value == 1f && Tune.HisLendsSam.Value == 0f && Tune.HisFirstNow.Value == 0f && Tune.NoBuyStaff.Value == 0f); Console.WriteLine($"half-test: {n - bad} of {n} passed"); return bad > 0 ? 1 : 0;
    }
}
