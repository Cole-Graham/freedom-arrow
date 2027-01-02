// FA Commander: what a bot buys next. No game type, so tools/ai-sim plays it over every deck on the deck machine and checks each rule below before
// a build (Lateralus 22 Dec 2026: "I TOLD YOU TO FIX THIS SO MANY TIMES"). Commander.cs fills In every 3 s and spawns the answer.
// Rules, all Lateralus:
//  1. No artillery in the first 5 min of the battle, except at most one mortar per bot (21 + 22 Dec). The role counts that the game really makes: a
//     2S4 mortar's unit swap to the 2S5 gun is artillery.
//  2. No bombers (any plane with bombs, rockets or ground missiles, or an anti-tank gun plane) in the first 3 min (22 Dec), for no reason, enemy
//     artillery included; later only when the bot knows of an enemy to attack and can pay for its SEAD cover too, and the SEAD plane is up
//     already or the next buy (19 Dec). Fighters and SEAD fighters may come at once (23 Dec: "they can buy fighters and fighters with SEAD missiles"). A deck without SEAD planes buys no bombers.
//  3. Every bot starts with a long-range SAM: its first buy (22 Dec). It keeps one, two from 10 min, three from 20 min (21 Dec: "they don't
//     seem to buy enough LR SAM"), each with an intercept-capable SPAAG (21 Dec), the first one once the bot has 5 fighting units.
//  4. At most 3,000 kg of supply in the first 5 min (21 Dec). Most trucks carry 4,000 to 15,000 kg, so the truck is loaded with what the cap leaves.
//  5. At most one SEAD plane in the first 3 min; loadouts with 4 or more anti-radar missiles first, then those with long-range air-to-air (19, 20 Dec).
//  6. Squads always ride a vehicle that seats them all, and spare seats are filled with more squads (19 Dec).
//  7. A bot never stops buying: a role with nothing it may buy is skipped, and after 45 s of saving for one unit it takes something it can pay
//     (22 Dec, his dev.34 match: two bots sat on 1,611 and 816 points because their deck had only bombers and no SEAD).
// IFVs: the US and Russian decks have them only as squad transports, and the bot always took the cheapest transport, so it never had one. While
// IFVs are the largest gap in the mix, the next squad rides in one.
namespace FreedomArrow;

internal sealed class AiBuy
{
    internal const float SupplyCapTime = 300f, SupplyCapKg = 3000f, SeadCapTime = 180f, SaveFor = 45f, Opener = 60f; float NoArtillery => Tune.FirstGuns.For(Bot); float NoBombers => Tune.FirstBombers.For(Bot);
    static readonly Dictionary<AiRole, float> Mix = new() { [AiRole.Armor] = .18f, [AiRole.Ifv] = .11f, [AiRole.Inf] = .11f, [AiRole.AT] = .20f, [AiRole.AA] = .09f, [AiRole.Arty] = .08f, [AiRole.Recon] = .08f, [AiRole.Heli] = .05f, [AiRole.Air] = .06f, [AiRole.AirAssault] = .04f };
    // what the bot has and knows now. Age: seconds of battle (deployment not counted). Value: points alive per role. Enemies: enemy ground groups it knows.
    internal struct In
    {
        public bool FighterNow, MateSead, SeadWanted, NoStrike; public int NeedAt; public float PlanePaid, Money, Age, RearNeed, OnHand; public Dictionary<AiRole, float> Value; public int LrSams, Spaags, Scouts, TeamScoutHelis, FrontAas, AaHelis, BigTarget, DropTarget, MissileTarget, GuidedTarget, EnemyPlanes, TeamStrikes, TeamGuns, TeamGunships, BigGuns, Mortars, Gunships, Strikes, Seads, Covers, Helis, CoverHelis, Tanks, Squads, Fighting, Rear, Enemies, ArmourGroups; public int LynxAas, LynxMortars, LynxGuns;   /* the Lynx among FrontAas, Mortars, BigGuns */ public int LightTanks; public float LightValue; public int[] LightIn;   // the light tanks among Tanks and Value, and how many each group has
        public bool EnemyArtillery, NoPlanes, PlanesAbout; public int SamsKnown, PlanesUp, MateSeads, MateFresh;   // PlanesAbout: an enemy plane was seen in the last 3 min. SamsKnown: long-range SAMs of the enemy known alive. MateSeads: SEAD planes of the team's other bots that are up or just bought: one group at a time, not one for each bot. MateFresh: those of them a strike plane can still fly behind, over 80 % of their fuel left or just bought
           // NoPlanes: the bot lost planes a short while ago
    }
    internal sealed class Buy { public AiCard Card; public bool Must, Guard, Sent; public AiUnit Ride; public int RidePrice; public (int mod, int opt) RideItem; public List<(int mod, int opt)> RideItems; public bool RideArmed; public List<AiCard> Extra = new(); public int Cost; public float SupplyKg; public string Why = ""; public bool Scout, FrontAa; public int For, Got = 1; public Request Req; }   // Got: how many of the request it brings
    // what the general asked for (Osama 23 Dec 2026: "he can request units to buy given the situation"). For: the group of the bot it joins. After the long-range SAM, the AA helicopter and the scouts; the
    // rules in Allowed hold for it too. Done and refused requests go back to him in the next state
    // Opening: the shopping list of the deployment phase (Osama 23 Dec 2026: "it should probably do the opening purchase and opener too that's the most important"); later answers add to it, they do
    // not replace it. Ride: the vehicle he wants the squad in; a vehicle that only comes with a squad (the US and Russian IFVs) can be asked for by its own name
    // Flight: the planes of the request start together (Osama 27 Dec 2026, 22:40: "it should try to save for more volume of SEAD as the game goes on, such as calling in 2-3 at a time"). Only the server asks for one. The bot saves for the whole flight, since
    // Since, and buys nothing else until then. With: a strike plane behind the flight ("plane train"), in the same price
    internal sealed class Request { public bool Flight; internal float Saved = -1f; internal bool Told; public string With = "", Loadout = ""; public int WithCount; internal Buy Chosen; internal int ChosenFor; public float Since = -1f; public string Name = "", Ride = ""; public int Count, For; public float At; public bool Opening, Sure; public string Text => $"{Count} {Name}{(Ride != "" ? " in " + Ride : "")} for {"ABCD"[For]}"; }
    // An order of the server to buy (Osama 27 Dec 2026: "I want you to be able to override and control everything"): from all the money the bot holds, past Allowed, the funds and the waiting times. Refused only when it is not in the deck or the money
    // is not there. Outcomes: id, state and why, for the next state (AiGeneral)
    internal sealed class Order { public string Id = "", Name = "", Ride = "", Loadout = ""; public int Count = 1, For, Got; }
    internal readonly List<Order> Orders = new(); internal readonly List<(string id, string state, string why)> Outcomes = new();
    internal readonly List<Request> Requests = new(); internal readonly List<(float at, string what)> Answers = new();
    string flight, waits;   // the flight, or the line of his list, the bot saves for, as the state says it
    internal string Saving => flight != null ? flight : waitsAir != null && waits == null ? waitsAir : waits != null ? waits : next == null ? null : $"{next.Card.U.Name} ({next.Cost})";
    // the general's list replaces the last one; a request that is still on it keeps its place
    internal void Ask(IEnumerable<Request> list, float asOf = float.MaxValue)
    {
        var l = list.ToList(); if (Always) { Keep(l, asOf); return; } if (Half > 0f) { Stand(l, asOf); return; } foreach (var q in l) q.Count = Math.Clamp(q.Count, 1, 4);
        var old = Requests.Where(q => !q.Opening).ToList(); Requests.RemoveAll(q => !q.Opening); foreach (var q in l) { if (Requests.Any(o => o.Opening && o.Name == q.Name && o.For == q.For)) continue; var o = old.FirstOrDefault(o => o.Name == q.Name && o.For == q.For && o.Ride == q.Ride); if (o == null) Requests.Add(q); else { old.Remove(o); o.Count = q.Count; o.At = q.At; o.Flight = q.Flight; o.With = q.With; o.WithCount = q.WithCount; Requests.Add(o); } }
    }
    // his_buys_always (Osama 29 Dec 2026, 00:01: "deepseek should always decide what to buy ALWAYS, his rules override any commander order"; Virgil, V287). A line stays until it is bought or he takes it off: lines for a bot replace its list, an answer
    // without one leaves it as it is, and "count": 0 takes a line off. What is left of the opening list stays until it is bought or taken off with 0. He repeats his list in every answer (match of 28 Dec: the same lines for 400 s), so a line that was
    // bought goes behind those that were not, else the first one would be bought for ever; and what was bought since the state he answers (asOf) is taken off its count
    internal bool Always => Free && AiRules.HisBuysAlways.On(Plus) && Tune.HisBuysAlways.For(Bot) >= 0.5f && Half <= 0f;   // his_half wins: two rules for one list do not go together
    readonly List<(float at, string key, int n)> paid = new(); readonly Dictionary<string, int> turns = new(); internal int HisBuys;
    static string Key(Request q) => q.Name.Trim().ToLowerInvariant() + "|" + q.For;
    void Keep(List<Request> l, float asOf)
    {
        foreach (var q in l.Where(q => q.Count <= 0)) if (Requests.RemoveAll(o => Key(o) == Key(q)) == 0) Requests.RemoveAll(o => string.Equals(o.Name.Trim(), q.Name.Trim(), StringComparison.OrdinalIgnoreCase));
        l.RemoveAll(q => q.Count <= 0); if (l.Count == 0) return; var old = Requests.Where(q => !q.Opening).ToList(); Requests.RemoveAll(q => !q.Opening); var names = l.Concat(Requests).Select(Key).ToHashSet(); foreach (var k in turns.Keys.Where(k => !names.Contains(k)).ToList()) turns.Remove(k);
        var had = paid.Where(p => p.at > asOf).GroupBy(p => p.key).ToDictionary(p => p.Key, p => p.Sum(x => x.n)); var now = new List<Request>();
        foreach (var q in l)
        {
            string k = Key(q); int off = Math.Min(q.Count, had.GetValueOrDefault(k)); if (off > 0) { had[k] -= off; q.Count -= off; if (q.Count == 0) continue; }
            if (Requests.Any(o => o.Opening && Key(o) == k)) continue; var was = old.FirstOrDefault(o => Key(o) == k && o.Ride == q.Ride && o.Loadout == q.Loadout); if (was == null) { now.Add(q); continue; }
            old.Remove(was); was.Count = q.Count; was.At = q.At; was.Flight = q.Flight; was.With = q.With; was.WithCount = q.WithCount; now.Add(was);
        }
        var all = now.Concat(Requests).OrderBy(q => turns.GetValueOrDefault(Key(q))).ToList(); Requests.Clear(); Requests.AddRange(all);
    }
    // his_half: a line stands until it is bought, he takes it off with "count": 0, or Stands seconds after he last named it. What he names now comes first, in his order, also before what is left of the opening list; then what he named before. What was bought since the state he answers (asOf) is taken off its count.
    // An answer that names nothing, or only the stamp of the server (limits.py), leaves the list as it is
    const float Stands = 180f; float Life(Request q) => Half > 0f ? Stands : q.Opening ? 150f : 90f;
    void Stand(List<Request> l, float asOf)
    {
        foreach (var q in l.Where(q => q.Count <= 0)) Requests.RemoveAll(o => !o.Flight && Key(o) == Key(q));   // the group he named, no other
        // the question is asked before anything is bought in the same tick (Commander: General, then Buy), so a purchase at the very second of the question came after it
        l.RemoveAll(q => q.Count <= 0); var had = paid.Where(p => p.at >= asOf).GroupBy(p => p.key).ToDictionary(p => p.Key, p => p.Sum(x => x.n)); var now = new List<Request>();
        foreach (var q in l)
        {
            string k = Key(q); q.Count = Math.Clamp(q.Count, 1, 4); int off = Math.Min(q.Count, had.GetValueOrDefault(k)); if (off > 0) { had[k] -= off; q.Count -= off; if (q.Count == 0) continue; }
            var was = Requests.FirstOrDefault(o => Key(o) == k && o.Flight == q.Flight); if (was == null) { now.Add(q); continue; }
            Requests.Remove(was); if (was.Ride != q.Ride || was.Loadout != q.Loadout) { now.Add(q); continue; } was.Count = q.Count; was.At = Math.Max(was.At, q.At); was.Opening = was.Opening && q.Opening; was.With = q.With; was.WithCount = q.WithCount; now.Add(was);
        }
        var rest = Requests.OrderBy(q => q.Opening).ToList(); Requests.Clear(); Requests.AddRange(now.Concat(rest)); paid.RemoveAll(p => p.at < asOf - 120f);
    }
    // the first line of his list: bought, or saved for. true: the list decides, the staff buys nothing in this turn. Only a name that is not in the deck is refused
    bool Listed(In i, out Buy b)
    {
        b = null; string ground = null;   // locked purse: a plane he cannot pay yet does not hold up his ground lines, nor a ground line his planes
        foreach (var q in Requests.Where(q => !q.Flight).ToList())
        {
            if (q.Count <= 0) { Requests.Remove(q); continue; } if (Locked && HisSead(i, q)) continue;   // SeadAsked: several start together
            var l = Match(q.Name);
            if (l.Count == 0) { l = StandOff(cards.Where(c => c.R == AiRole.Inf && c.Rides != null && c.Rides.Any(r => Named(r.Name, q.Name))).ToList()); if (l.Count > 0) q.Ride = q.Name; }   // a vehicle that only comes with a squad
            if (l.Count == 0) { Requests.Remove(q); Answers.Add((i.Age, $"{q.Name}: not in the deck")); continue; }
            if (q.Loadout != "" && l.Where(c => c.Loadout.Contains(q.Loadout, StringComparison.OrdinalIgnoreCase)).ToList() is { Count: > 0 } named) l = named; bool plane = l.All(c => c.R == AiRole.Air);
            if (plane || q.Chosen == null || q.ChosenFor != q.Count) { q.ChosenFor = q.Count; q.Chosen = Make(plane ? Plane(l, i.Money) : Pick(l.Where(c => c.Cost <= l.Min(x => x.Cost) + 25)), $"asked for by the general, group {"ABCD"[q.For]}", q: q, only: true); }
            b = q.Chosen; bool air = Locked && b.Card.R == AiRole.Air; if (!air && ground != null) { b = null; continue; } if (b.Cost > Cash(i, b.Card)) { string name = b.Card.U.Name.Trim(), money = $" ({b.Cost}), {Cash(i, b.Card):0} in hand"; string line = "your list: " + (name.Length > 69 - money.Length ? name[..(69 - money.Length)] : name) + money; b = null; if (air) { waitsAir ??= line; continue; } waits = ground = line; if (Locked) continue; return true; }
            q.Chosen = null; b.For = q.For; b.Req = q; b.FrontAa = b.Card.FrontAa && !b.Card.GunAa; b.Scout = b.Card.Scout && i.Scouts < 3; if (b.Card.R == AiRole.Supply) b.SupplyKg = AiFacts.Lift(b.Card.U.Id);
            if (air) { string name = b.Card.U.Name.Trim(); b = Behind(i, b, Cash(i, b.Card)); if (b == null) { waitsAir ??= $"{name} and the SEAD planes in front of it, purse {PlaneFund:0}"; continue; } }
            return true;
        }
        b = null; return ground != null;
    }
    // the loadout of a plane he named: with anti-radar missiles when it has one, else for ground targets, for a fighter against planes; the best the money covers, else he waits for the cheapest. No cheap bombs where the plane has better ones (strikeFloor)
    AiCard Plane(List<AiCard> l, float money)
    {
        if (l.Any(Escorts)) return BestSead(l.Where(Escorts).ToList()); var st = l.Where(c => c.Strike && !c.Sead).ToList(); var air = l.Where(c => !c.Strike).ToList(); bool fighter = st.Count == 0 || air.Count > 0 && AiClass.Of(l[0].U) == "fighter"; if (fighter && air.Count > 0) l = air;
        else if (st.Count > 0) { l = st; if (st.Where(c => AiDeck.Heavy(c) || AiDeck.Missiles(c) || c.Cost >= StrikeFloor()).ToList() is { Count: > 0 } good) l = good; }
        var can = l.Where(c => c.Cost <= money).ToList(); if (can.Count == 0) return l.OrderBy(c => c.Cost).First(); int dear = can.Max(c => c.Cost); return Pick(can.Where(c => c.Cost >= dear - 60));
    }
    int StrikeFloor() => strikeFloor ??= Math.Min(300, cards.Where(x => x.R == AiRole.Air && x.Strike && !x.Sead && x.Cost <= 600 && !x.U.Name.Contains("A-10")).Select(x => x.Cost).DefaultIfEmpty(0).Max());
    internal Func<string, string, bool> Aside; bool Off(string rule, string would = null) => Aside != null && Aside(rule, would);   // a rule of the staff that is switched off (AiWord.cs)
    internal bool Plus;   // the LLM's team (BattleGroup.Plus)
    internal int Bot;   // whose purchases these are: a number of the server may be for one bot
    // The general's own money (Virgil's audit, part 9; Osama 24 Dec 2026: "The llm should have more freedom to make choices and decision"). In matches g68 to g74 his list got 0 to 2 % of the money after the first minute, everything the bot
    // "must have" came before it. Now half of what comes in from 60 s on is his: first his list, and when that is empty the mix he leans to. Before him come only the long-range SAM and its escort (Lateralus). What he does not use
    // for 45 s goes back to the staff. A unit the staff would not buy now, since too few of ours are direct combat units, is refused once with the reason and bought when he asks again
    bool free; internal bool Free { get => free; set { if (value == free) return; free = value; if (halved) { halved = false; Requests.Clear(); paid.Clear(); wish = null; WishFund = 0f; if (next?.Req != null) next = null; } } }   // his_half: who gives the orders changed: the plan and the money set aside for it go with him
    float WishShare => Tune.WishShare.For(Bot); float WishCap => Tune.WishCap.For(Bot); internal float WishFund; float listAt, wishSince; Buy wish; readonly Dictionary<string, (float at, bool told)> warned = new();
    internal string StaffWants => next?.Must != true ? null : $"{next.Card.U.Name.Trim()} ({next.Cost}): {next.Why}"; internal float PaidAll, PaidGeneral, PaidFund;   // money after 60 s: all, for what he asked for, from his fund
    // he read why a unit was refused (the state shows it) and asks for it again
    internal void Told(float age) { foreach (var k in warned.Keys.ToList()) if (age - warned[k].at < 45f) warned[k] = (warned[k].at, true); }
    // Virgil, NOTE192 (Osama 28 Dec 2026: "the Deepseek should always have authoritiy"): with general_first his purchase is taken the first time, the share of direct combat units is told as a fact (Fact). His: what his_buys_first keeps for his list
    // his_half: his fund is there from second 0 on. Helped: the staff buys from his list too
    float Half => Free && AiRules.HisHalf.On(Plus) ? Tune.HisHalf.For(Bot) : 0f; bool Helped => Half <= 0f || Tune.HisHelped.For(Bot) >= 0.5f; bool halved; bool Mine(In i) => Half > 0f && i.Age >= 0f || Fund(i);
    bool Trusted => Free && AiRules.GeneralFirst.On(Plus) && Tune.GeneralFirst.For(Bot) > 0f; float His => Always ? 1f : Free && AiRules.HisBuysFirst.On(Plus) ? Tune.HisBuysFirst.For(Bot) : 0f; internal bool Grounded; float factAt = -999f;   // Grounded: his "no_planes", the staff buys none
    void Fact(In i) { if (!Trusted || i.Age < 60f || i.Age - factAt < 45f || Direct(i) >= DirectShare) return; factAt = i.Age; Answers.Add((i.Age, $"for your information: tanks, IFVs, squads and anti-tank teams are {Direct(i):P0} of this army, your staff aims at {DirectShare:P0}")); }
    bool Meant(Request q) { if (!Free || q == null) return false; if (Trusted) return true; if (!q.Sure && warned.TryGetValue(q.Name, out var w)) q.Sure = w.told && q.At > w.at && q.At - w.at < 75f; return q.Sure; }   // Sure: stays so until it is bought

    readonly List<AiCard> cards; readonly System.Random rng;
    Buy next; float nextSince, lastScout = -999f, lastFront = -999f, lastAaHeli = -999f, lastSupply = -999f, lastStrike = -999f, lastSead = -999f, lastFighter = -999f, lastGun = -999f, lastGunship = -999f; AiCard coverFor;
    public int EarlyMortars, EarlySeads, LrBought, ScoutHelis; public float EarlySupplyKg;
    public Buy Next => next;
    // the LLM general's wishes (AiGeneral.cs): a factor on a role's share of the mix. Lateralus's buying rules (Allowed, the long-range SAM, supply and early
    // caps) come before the mix and do not read this.
    internal readonly Dictionary<AiRole, float> Lean = new();
    // Forest: share of forest round the zones the bot's groups go to (Osama 23 Dec 2026: "in heavy forest, the AI needs to buy infantry, tanks and vehicles die very fast"). From 20 % on the
    // infantry's share grows, up to 2 1/2 times at 50 % (Daugavpils: 32 % at Alpha, 24 % at Echo, 0-18 % elsewhere), and the vehicles' shrinks. 0 for the regular AI
    internal float Forest;
    float Wood(AiRole r) { float f = Math.Clamp((Forest - 0.2f) / 0.3f, 0f, 1f); return r switch { AiRole.Inf => 1f + 1.5f * f, AiRole.AT => 1f + 0.5f * f, AiRole.Armor => 1f - 0.4f * f, AiRole.Ifv => 1f - 0.5f * f, _ => 1f }; }
    float Want(AiRole r) => Mix[r] * Lean.GetValueOrDefault(r, 1f) * Wood(r) * Tilt(r);
    // Lateralus 28 Dec 2026, the ordinary bots: "bots should favor buying more tanks and fire support IFVs/vehicles when attacking, and more infantry when defending. It is a subtle thing though, they still need infantry when attacking,
    // and tanks are still useful when defending." Stance: 1 attacks, -1 defends, 0 for the general's bots and at the start; it takes 75 s from 0 to either end, so a zone that changes hands does not turn the buying round
    internal float Stance, StanceAt = -1f;
    internal void Leans(int to, float age) { if (StanceAt >= 0f) Stance += Math.Clamp(to - Stance, -(age - StanceAt) / 75f, (age - StanceAt) / 75f); StanceAt = Math.Max(age, 0f); }
    float Tilt(AiRole r) => Stance >= 0f ? r switch { AiRole.Armor or AiRole.Ifv => 1f + 0.25f * Stance, AiRole.Inf => 1f - 0.15f * Stance, _ => 1f } : r switch { AiRole.Inf => 1f - 0.3f * Stance, AiRole.AT => 1f - 0.1f * Stance, AiRole.Armor or AiRole.Ifv => 1f + 0.15f * Stance, _ => 1f };
    internal AiBuy(List<AiCard> cards, System.Random rng) { this.cards = cards; this.rng = rng; }

    static bool Armoured(In i) => i.Enemies > 0 && i.ArmourGroups * 2 >= i.Enemies;
    // one fighter per player at the start. Off from 23 Dec 19:38 (g32: all three found nobody and went home; g33: two SEAD fighters shot down for one F-15C) to 24 Dec 01:37 (Osama: "I want you to implement the 1 asf per player rule
    // again ... it's more for clearing the mid field or trading with enemy fighters", "the planes should stay well behind the frontline, they can see far enough"): it holds behind the front (CommanderPlanes.cs)
    internal const bool OpeningFighter = true; bool fighterBought; int fastFirst; float lastMortar = -999f; readonly float[] lastTeam = { -99f, -99f, -99f, -99f }; readonly Dictionary<int, int> squadsBought = new(); readonly Dictionary<AiRole, int> footBought = new();   // the one of the opening; squads on fast wheels bought before the rest
    internal int Weak;   // the group at the poorest contested zone: ground units nobody asked for join it (AiGeneral.Even); 0 = A
    // short-range AA for the front: with missiles, guns only when there is nothing else (AiCard.GunAa)
    static bool TeamCard(AiCard c) => c.R == AiRole.AT && c.U.Infantry && c.AtRange >= 450f && (c.U.Role == AiUnit.ATGMInf || AiFacts.SquadSize(c.U.Id) is > 0 and <= 5);   // the same units as Commander.MissileTeam
    // against a big cluster the big ones ("the AI only uses small planes like harrier, and it never uses big artillery pieces", "whenever the AI sees a big cluster of units it should be calling in artillery and bombers", Osama
    // 24 Dec 2026; until then the cheapest and what cost at most 40 or 100 more: AV-8B, Hawkeye). Those up to this price whose load covers at least 60 % of what the best of them covers (Punch: rounds x blast area)
    static List<AiCard> Heavy(List<AiCard> l, int price) { l = l.Where(c => c.Cost <= price && c.Punch > 0f).ToList(); float top = l.Count == 0 ? 0f : l.Max(c => c.Punch); return l.Where(c => c.Punch >= 0.6f * top).ToList(); }
    // fighters that can stay: at least three quarters of the longest fuel in the deck
    static List<AiCard> Enduring(List<AiCard> l) { float top = l.Count == 0 ? 0f : l.Max(c => c.Burn); return l.Where(c => c.Burn >= 0.75f * top).ToList(); }
    // the fighter of the opening: the best class the deck has (AiCard.OpenRank), without a look at the drop tanks: they have none, 60 s with the afterburner on. Empty: none of the kind, or open_fighter is 0
    bool Best => AiRules.BestOpeningFighter.On(Plus) && Tune.OpenFighter.For(Bot) >= 0.5f;
    List<AiCard> BestFighters(Func<AiCard, bool> can) => Best ? BestOf(cards.Where(can), Tune.OpenFighterMax.For(Bot)) : new();
    internal static List<AiCard> BestOf(IEnumerable<AiCard> cards, float price)
    {
        var l = cards.Where(c => c.OpenRank > 0 && c.Cost <= price).ToList(); int top = l.Count == 0 ? 0 : l.Max(c => c.OpenRank); l = l.Where(c => c.OpenRank == top).ToList();
        return l.GroupBy(c => c.U.Id).Select(g => g.OrderByDescending(c => c.AirReach).ThenByDescending(c => c.AirFar).ThenByDescending(c => c.AirMissiles).ThenBy(c => c.Cost).First()).ToList();   // one loadout a plane: the longest reach, then the most of these missiles
    }
    // staff_lynx_stopgap: what the bot has of them is taken off once, before anything is decided; a mortar only with 2 and while the deck has another one to buy, so that no bot is left without (as on the server)
    bool NoLynx => AiRules.LynxStopgap.On(Plus) && Tune.StaffLynx.For(Bot) >= 0.5f; bool NoLynxMortar => NoLynx && Tune.StaffLynx.For(Bot) >= 1.5f; internal int LynxOff;
    In Stopgap(In i)
    {
        if (!NoLynx) return i; int a = i.LynxAas, g = i.LynxGuns, m = NoLynxMortar && i.LynxMortars > 0 && cards.Any(c => c.Mortar && !c.Lynx && Allowed(c, i)) ? i.LynxMortars : 0;
        i.FrontAas -= a; i.BigGuns -= g; i.TeamGuns -= g; i.Mortars -= m; i.LynxAas = i.LynxGuns = i.LynxMortars = 0; LynxOff = a + g + m; return i;
    }
    List<AiCard> Real(List<AiCard> l, bool mortar = false) => !(mortar ? NoLynxMortar : NoLynx) || mortar && l.All(c => c.Lynx) ? l : l.Where(c => !c.Lynx).ToList();
    static List<AiCard> Missiles(List<AiCard> l) => l.Any(c => !c.GunAa) ? l.Where(c => !c.GunAa).ToList() : l;
    bool SeadOk(In i) => i.Age >= SeadCapTime || EarlySeads == 0;
    // unit limits (CommanderLimits.cs): how many of this card's unit the bot may still bring
    internal Func<int, (int used, int most)> Limit; int Left(AiCard c) => Limit == null ? int.MaxValue : Limit(c.U.Id) is var l && l.most <= 0 ? int.MaxValue : l.most - l.used;
    static int Within(Buy b, AiCard c) => (b.Card.U.Id == c.U.Id ? 1 : 0) + b.Extra.Count(x => x.U.Id == c.U.Id);
    // what the general is told: of each limited unit he has bought, how many are left; the limits themselves stand in the deck text (AiGeneral.DeckText)
    internal Dictionary<string, string> LimitsTold()
    {
        if (Limit == null) return null; var d = new Dictionary<string, string>();
        foreach (var g in cards.GroupBy(c => c.U.Id)) if (Limit(g.Key) is { most: > 0, used: > 0 } l) d.TryAdd(g.First().U.Name.Trim() + (cards.Any(c => c.U.Id != g.Key && c.U.Name.Trim() == g.First().U.Name.Trim()) ? $" ({g.Key})" : ""), l.used >= l.most ? $"{l.used} of {l.most} used, NONE LEFT" : $"{l.used} of {l.most} used, {l.most - l.used} left");
        return d.Count == 0 ? null : d;
    }
    // the roles in which the deck has nothing left, each told once until something comes back: for the log (Virgil V393: "I want to see that in the first match, not guess it")
    readonly HashSet<AiRole> out_ = new();
    internal List<string> RolesOut() { var l = new List<string>(); if (Limit == null) return l; foreach (var g in cards.GroupBy(c => c.R)) if (g.Any(c => Left(c) > 0)) out_.Remove(g.Key); else if (out_.Add(g.Key)) l.Add($"{g.Key}: {string.Join(", ", g.GroupBy(c => c.U.Id).Select(q => $"{q.First().U.Name.Trim()} {Limit(q.Key).most}").Take(12))}"); return l; }
    // before every decision: what he asks for and cannot have any more goes off his list, once, with the reason
    void UsedUp(In i)
    {
        if (Limit == null) return;
        foreach (var q in Requests.ToList())
        {
            var l = Match(q.Name, true); if (l.Count == 0) continue; int left = l.Max(Left); if (left == int.MaxValue) continue; int most = l.Max(c => Limit(c.U.Id).most);
            if (left <= 0) { Requests.Remove(q); Answers.Add((i.Age, $"{q.Name}: none left, {most} is the limit of this bot. NOT bought, choose another unit")); }
            else if (q.Count > left) { Answers.Add((i.Age, $"{q.Name}: only {left} left of {most}, not {q.Count}")); q.Count = left; }
        }
        foreach (var o in Orders.ToList()) { var l = Match(o.Name, true); if (l.Count > 0 && l.Max(Left) <= 0) { Outcomes.Add((o.Id, o.Got > 0 ? "done" : "refused", $"{o.Got} bought, {o.Name}: none left, the limit of this bot is reached")); Orders.Remove(o); } }
        if (next != null && Left(next.Card) <= 0) next = null; if (wish != null && Left(wish.Card) <= 0) wish = null;
    }
    // what no bot of the general buys, neither the staff nor by his list (Osama 2 Jan 2027, 02:2x, about match 708580a2: "gadyuka is not a tank", "he needs to stop buying that unit"; Virgil V1133). It has the game's tank role and a 30 mm gun. bridge.py has the same list (NO_BUY) for the deck text he reads
    internal static readonly HashSet<string> NoBuy = new(StringComparer.OrdinalIgnoreCase) { "Object 787 Gadyuka" };
    bool Barred(AiCard c) => Free && NoBuy.Contains(c.U.Name.Trim()) && AiRules.NoBuyList.On(Plus) && Tune.NoBuyStaff.For(Bot) >= 0.5f;
    internal bool Allowed(AiCard c, In i, bool meant = false)
    {
        if (Left(c) <= 0 || Barred(c)) return false;
        if (c.PlusOnly && !AiRules.SpecialLoadouts.On(Plus)) return false;
        // "for the love of god please do not have the AI use the A-10 for anything", "please use higher end planes, the AI has access to them", "stop using cheap planes" (Osama 24 Dec 2026, match g72: it bought what was at most 40 to 60 above
        // the cheapest: A-10C, F-16C with Mk 82). Attack planes from 300 points with their load on, any with 2,000 lb guided bombs (F-117, X-47B), or the deck's best when it has none; bought is the best the budget covers
        if (AiRules.PlaneBudget.On(Plus) && c.R == AiRole.Air && c.U.Name.Contains("A-10")) return false;
        if (AiRules.PlaneBudget.On(Plus) && c.R == AiRole.Air && c.Strike && !c.Sead && !AiDeck.Heavy(c) && !AiDeck.Missiles(c) && c.Cost < StrikeFloor()) return false;
        if (i.NoPlanes && c.R == AiRole.Air && !(c.Sead && coverFor != null)) return false;   // tracked match 6: 5,440 points of planes lost one after another to the same SAMs for 2,600 killed
        if (c.Far && !Best) return false;
        if (AiRules.PlaneBudget.On(Plus) && c.Fighter && !c.Sead && !c.Strike && i.Age >= 60f && !i.FighterNow) return false;
        if (!meant && Fund(i) && Support(c, i) && Direct(i) < DirectShare && !Off("direct_share")) return false;
        if (c.R == AiRole.Air && Fund(i) && !planeTurn && !(meant && His > 0f && Half <= 0f)) return false;   // planes only from their own budget
        if (c.R == AiRole.Arty && i.Age < NoArtillery && !(c.Mortar && EarlyMortars == 0)) return false;
        if (c.Strike && (i.Age < NoBombers || i.Enemies == 0)) return false;
        if (c.Strike && !c.Sead && i.NoStrike) return false;   // the last one just came home without a target (AiRules.StrikeNoTargetHome)
        if (c.Sead && !SeadOk(i)) return false;
        if (c.Strike && !c.Sead && Sead(i) == null && !MateLeads(i)) return false;
        return true;
    }
    // A bot without a SEAD plane, none in its deck or none left, never bought a strike plane (Allowed: a strike plane needs one of its own to send first): bot 10 of match d44ec0c3, 30 Dec 2026, held 750 to 1,400 points for planes and
    // bought two fighters. With strike_behind_mate it may, while a SEAD plane of another bot of its team is up with most of its fuel, or just bought (Virgil V493, V496). It asks nobody
    // for another SEAD plane then (SeadAsk). Off (0) until the server says so
    bool MateLeads(In i) => AiRules.StrikeBehindMate.On(Plus) && Tune.StrikeBehindMate.For(Bot) >= 0.5f && i.MateFresh > 0 && !cards.Any(c => Escorts(c) && Left(c) > 0); internal int BehindMate;
    // The force stays a fighting force (Osama 24 Dec 2026, 03:21: "once his infantry dies, he doesn't rebalance his force, this means near the end of the game most of his forces are artillery and AA rather than direct combat units",
    // "the AI needs to maintain its force composition"). Matches g68 and g70: tanks, IFVs, squads and anti-tank teams were 48 to 56 % of our units, 60 to 65 % of the normal AI's, and between 6 and 9 min 45 % of the money went to guns.
    // So while they are under 65 % of the ground army's value nothing else is bought, but for the first of each: long-range SAM and its escort, short-range AA, mortar. Supply, scouts and planes (their own budget) do not count
    float DirectShare => Tune.DirectShare.For(Bot); float TankShare => Tune.TankShare.For(Bot);   // only the general's team asks for them
    // Osama 27 Dec 2026, 23:1x: "the AI seems to favor bookers too much", "booker is more of a fire support vehicle not a proper tank" (Virgil, NOTE148: 79 bought by one Stryker bot in two matches, 14 by the staff as "tanks are N % of the
    // ground army"). The tank share counts and buys medium, heavy and super heavy tanks; a deck without one has no tank share. Light tanks come only from the mix, light_tank_cap for a group at most, and from the general's list
    bool Fake(AiCard c) => AiRules.LightTanksSupport.On(Plus) && c.LightTank && Tune.LightIsTank.For(Bot) < 0.5f;
    bool Full(AiCard c, In i) => Fake(c) && (i.LightIn == null || Weak >= i.LightIn.Length ? i.LightTanks : i.LightIn[Weak]) >= (int)Tune.LightTankCap.For(Bot);
    // Osama 27 Dec 2026, 23:14: "he needs heavier tanks" (Virgil, NOTE149). The share took any tank up to 100 points above the cheapest: from an Armored Brigade the M1A2 Abrams (190) to the SEP v2 TUA (240), never an SEP v2 (325), SEP v3 (370) or
    // Abrams X (400). Now super heavy before heavy before medium, within a class one with an active protection system first. The bot saves up to 100 s for it (Now), then it takes the heaviest it can pay
    static List<AiCard> Heaviest(List<AiCard> l) { static int Rank(AiCard c) => AiClass.Of(c.U) switch { "super heavy tank" => 6, "heavy tank" => 4, "medium tank" => 2, _ => 0 } + (c.Aps ? 1 : 0); int top = l.Max(Rank); return l.Where(c => Rank(c) == top).ToList(); }
    static float Direct(In i) { float d = 0f, s = 0f; foreach (var (r, v) in i.Value) if (r is AiRole.Armor or AiRole.Ifv or AiRole.Inf or AiRole.AT or AiRole.AirAssault) d += v; else if (r is AiRole.AA or AiRole.Arty or AiRole.Heli) s += v; return d + s < 1f ? 1f : d / (d + s); }
    static bool Support(AiCard c, In i) => c.R switch { AiRole.AA => c.LrSam ? i.LrSams > 0 : i.FrontAas > 0 && i.Spaags > 0, AiRole.Arty => !c.Mortar || i.Mortars > 0, AiRole.Heli => !c.Scout, _ => false };
    // the SEAD plane to buy: 4 or more anti-radar missiles (or the deck's most), with long-range air-to-air missiles when there is one, cheapest
    AiCard Sead(In i)
    {
        if (!SeadOk(i)) return null;
        // unit limits: one that is left; none left but one in the air: still told, for what hangs on it (bombers may go behind that one), but Cover buys none; none left and none in the air: as a deck without a SEAD plane
        var l = cards.Where(c => c.Sead && (!c.Strike || !AiRules.PlaneBudget.On(Plus) && i.Age >= NoBombers)).ToList(); var left = l.Where(c => Left(c) > 0).ToList();
        return BestSead(left.Count > 0 || i.Seads == 0 && !i.MateSead ? left : l);   // the LLM's team: a SEAD plane with bombs flies strikes itself, it is no escort
    }
    AiCard Cover(In i) => Sead(i) is { } s && Left(s) > 0 ? s : null;   // the one to buy
    internal static bool Escorts(AiCard c) => c.R == AiRole.Air && c.Sead && !c.Strike;
    static AiCard BestSead(List<AiCard> l)
    {
        if (l.Count == 0) return null;
        if (l.Any(c => c.SeadRange >= 3000f && c.SeadCount >= 2)) l = l.Where(c => c.SeadRange >= 3000f).ToList();
        int most = Math.Min(4, l.Max(c => c.SeadCount)); l = l.Where(c => c.SeadCount >= most).ToList();
        if (l.Any(c => c.SeadRange >= 3000f)) l = l.Where(c => c.SeadRange >= 3000f).ToList();   // not the short Sidearm (2,750) when there is a longer one (Lateralus 22 Dec)
        if (l.Any(c => c.AirMix)) l = l.Where(c => c.AirMix).ToList();
        return l.OrderBy(c => c.Cost).First();
    }
    // Which squads (Lateralus 22 Dec: "bots will have the most trouble being cost efficient with infantry that have weak and/or short range anti-tank weapons, and
    // CQC infantry loadouts with no anti-tank capability... They should have more success with stand-off loadouts, and anti-tank weapons with 500-700m range",
    // 250-350 in table units; "spam cheap ATGMs"; "buy a lot of the cheap recon teams"). One in eight purchases is free, so a deck keeps some variety.
    List<AiCard> StandOff(List<AiCard> o)
    {
        if (rng.Next(8) == 0) return o; var l = o.Where(c => c.AtRange >= 250f).ToList(); if (l.Count == 0) l = o.Where(c => c.SoftRange >= 400f).ToList(); if (l.Count == 0) l = o.Where(c => c.AtRange >= 200f).ToList(); return l.Count > 0 ? l : o;
    }
    // anti-tank: four of five times a team on foot with 500+ range, one of the cheapest four of the deck
    List<AiCard> Teams(List<AiCard> o)
    {
        if (rng.Next(5) == 0) return o; var l = o.Where(c => c.U.Infantry && c.AtRange >= 500f).GroupBy(c => c.U.Id).Select(g => g.OrderBy(c => c.Cost).First()).OrderBy(c => c.Cost).Take(4).ToList(); return l.Count > 0 ? l : o;
    }
    List<AiCard> Cheap(List<AiCard> o)
    {
        var l = o.Where(c => c.U.Infantry).ToList(); if (l.Count == 0) return o; int min = l.Min(c => c.Cost); return l.Where(c => c.Cost <= min + 15).ToList();
    }
    T Any<T>(IReadOnlyList<T> l) => l[rng.Next(l.Count)];
    // The staff of the general's team takes no engineer squad where it wants riflemen (Osama 25 Dec 2026: "engineers are specialist squads, not line infantry"): they cost what Troopers cost, so every "Inf is short" could be one
    // (8 of 25 squads of the infantry role in g130). Only he asks for them, by name. A deck whose infantry role has nothing else keeps them. The normal AI is as it was
    // The same for the machine gun and grenade launcher teams of 4 men and fewer (AiCard.WeaponTeam): 8 of the staff's 21 "Inf is short" picks in g134 to g137
    bool? rifles; bool Special(AiCard c) => AiRules.SquadShare.On(Plus) && (c.Engineer || c.WeaponTeam) && (rifles ??= cards.Any(x => x.R == AiRole.Inf && x.U.Infantry && !x.Engineer && !x.WeaponTeam));
    // a unit first, then one of its loadouts, so a unit with many loadouts is not picked more often
    AiCard Pick(IEnumerable<AiCard> l) { var g = l.GroupBy(c => c.U.Id).ToList(); return g.Count == 0 ? null : Any(Any(g).ToList()); }

    static bool Named(string name, string asked) => asked != "" && name.Contains(asked, StringComparison.OrdinalIgnoreCase);
    Buy Make(AiCard c, string why, bool ifv = false, Request q = null, bool only = false)   // only: nothing he did not name: his ride although it has no cannon, no other squads on the spare seats
    {
        var b = new Buy { Card = c, Cost = c.Cost, Why = why };
        if (c.R != AiRole.AirAssault && c.U.Infantry)
        {
            var ifvs = c.Rides.Where(r => r.Role == AiUnit.IFV).ToList(); b.Ride = ifv && ifvs.Count > 0 ? Any(ifvs) : c.Rides[0];
            // anti-tank and recon teams ride a vehicle that can resupply infantry when one costs at most 25 more: it parks behind their building
            if (!ifv && c.R is AiRole.AT or AiRole.Recon) b.Ride = c.Rides.FirstOrDefault(r => AiFacts.Supply(r.Id) && AiDeck.Price(r) <= AiDeck.Price(c.Rides[0]) + 25) ?? b.Ride;
            if (q != null) b.Ride = c.Rides.FirstOrDefault(r => string.Equals(r.Name.Trim(), q.Ride, StringComparison.OrdinalIgnoreCase)) ?? c.Rides.FirstOrDefault(r => Named(r.Name, q.Ride)) ?? c.Rides.Where(r => AiDeck.Price(r) <= AiDeck.Price(c.Rides[0]) + 50).OrderByDescending(r => AiFacts.Fast(r.Id)).ThenByDescending(r => AiFacts.Cannon(r.Id).has).First();   // his ride does not take this squad: a fast one before a tracked one (match g39: ZBL-08 asked for, ZBD-04A came, 45 s later at the zones)
            b.RidePrice = AiDeck.Price(b.Ride) + c.RideExtra; b.RideItems = c.RideItems;   // a chosen deck: its transport as it is in the deck
            // The LLM's team: line squads and anti-tank teams ride something with an autocannon (Osama 23 Dec 2026: "the AI needs to buy less transports that only have HMGs and buy proper armed IFV's like ones with
            // autocannons at the very least"), also when the general asked for one with a machine gun, as long as it costs at most 50 more than the cheapest ride. The gun may be a loadout option (AiFacts.Cannon)
            if (c.RideItems == null && AiRules.CannonRides.On(Plus) && c.R is AiRole.Inf or AiRole.AT && !(only && q.Ride != "" && Named(b.Ride.Name, q.Ride)))
            {
                (AiUnit ride, int price, (bool has, int mod, int opt, int extra) gun) With(AiUnit r) { var g = AiFacts.Cannon(r.Id); return (r, AiDeck.Price(r) + g.extra, g); }
                var mine = With(b.Ride); if (!mine.gun.has) { var armed = c.Rides.Select(With).Where(x => x.gun.has && x.price <= AiDeck.Price(c.Rides[0]) + 50).OrderBy(x => x.price).ToList(); if (armed.Count > 0) mine = Any(armed.Where(x => x.price <= armed[0].price + 15).ToList()); }
                if (mine.gun.has) { b.Ride = mine.ride; b.RidePrice = mine.price; b.RideArmed = true; if (mine.gun.mod > 0) b.RideItem = (mine.gun.mod, mine.gun.opt); }
            }
            b.Cost += b.RidePrice;
        }
        else b.Ride = c.T;
        if (b.Ride != null && b.Ride.Seats > 0)
        {   // fill the spare seats, largest squad that fits first
            int seats = b.Ride.Seats - AiDeck.Men(c); var pool = cards.Where(x => x.U.Infantry && x.R is AiRole.Inf or AiRole.AT or AiRole.Recon or AiRole.AA && x.Rides != null && !Special(x)).GroupBy(x => x.U.Id).Select(g => g.First()).ToList();
            while (seats > 0)
            {
                if (q != null && b.Got < q.Count && AiDeck.Men(c) <= seats && Left(c) > Within(b, c)) { b.Got++; b.Extra.Add(c); b.Cost += c.Cost; seats -= AiDeck.Men(c); continue; }   // the next squads he asked for
                if (only) break;
                var fit = pool.Where(x => AiDeck.Men(x) <= seats && Left(x) > Within(b, x)).ToList(); if (fit.Count == 0) break; var good = fit.Where(x => x.AtRange >= 250f || x.R == AiRole.Recon).ToList(); if (good.Count > 0) fit = good;
                int most = fit.Max(x => AiDeck.Men(x)); var e = Any(fit.Where(x => AiDeck.Men(x) == most).ToList()); b.Extra.Add(e); b.Cost += e.Cost; seats -= AiDeck.Men(e);
            }
        }
        return b;
    }

    // Planes have their own money from 60 s on (Osama 24 Dec 2026: "the AI can have a separate plane budget", "75 points of that income [300 a minute] goes to a plane budget that is only used for planes, at least in that ratio,
    // plane point refunds go back to the plane budget"): a quarter of what comes in, and all that sold planes pay back, the fighters of the opening too. Nothing else may touch it. What is bought: the biggest the budget covers now,
    // a strike plane together with its SEAD plane
    float PlaneShare => Tune.PlaneShare.For(Bot); internal float PlaneFund; float hadMoney = -1f, hadPaid = -1f; bool planeTurn; bool? strikeDeck;
    // the budgets of the team work together: one bot buys the strike plane, another one with the money for it the SEAD plane (each alone had both only after 6 minutes). SeadAsk: this bot has just bought a strike plane without its own
    int? strikeFloor;
    // what counts as a guided-bomb plane: 2,000 lb while the deck has one LEFT, else its next best guided bombs, 0 without any: then the normal choice. Until 30 Dec 2026 it asked what the deck once had: in match d44ec0c3 both X-47B were used up
    // at 1,146 s, and as long as a guided target stood no strike plane came at all, though F/A-18C, AV-8B Night attack and F-35B were left (Virgil V496, V499)
    float bombFloor => FloorOfBombs();
    float FloorOfBombs() { var l = cards.Where(c => c.R == AiRole.Air && c.Strike && !c.Sead && c.Lgb >= 2 && c.Cost <= 600 && !c.U.Name.Contains("A-10") && Left(c) > 0).ToList(); float top = l.Count == 0 ? 0f : l.Max(c => c.Bomb); return top >= AiDeck.BigBomb ? AiDeck.BigBomb : top; }
    int strikes; internal bool SeadAsk; int seadPrice; internal bool CanSead => seadPrice > 0 && PlaneFund >= seadPrice;   // the price of the one it would really buy: match g72, an A-10 waited 40 s for a SEAD plane a mate could not pay
    bool Fund(In i) => AiRules.PlaneBudget.On(Plus) && i.Age >= 60f;
    void Budget(In i)
    {
        float paid = hadPaid < 0f ? 0f : Math.Max(0f, i.PlanePaid - hadPaid), came = hadMoney < 0f ? 0f : Math.Max(0f, i.Money - hadMoney - paid); hadPaid = i.PlanePaid; hadMoney = i.Money;
        if (AiRules.AirPurse.On(Plus) && Tune.AirShare.For(Bot) > 0f && !Locked) { PlaneFund = owed = 0f; Wishes(i, came); return; }   // no plane it could ever buy
        if (Locked)
        {   // more than 15 a second is not income (the starting points of a "vs AI ChatGPT" map come after the first look)
            float dt = purseAt < 0f ? 0f : Math.Max(0f, i.Age - purseAt); purseAt = i.Age; PlaneFund = Math.Clamp(PlaneFund + paid + (i.Age >= 0f ? Tune.AirShare.For(Bot) * Math.Min(came, 15f * dt) : 0f), 0f, Math.Max(0f, i.Money)); owed = 0f;
            i.Money -= PlaneFund; Wishes(i, Half > 0f ? came : came * (1f - Tune.AirShare.For(Bot))); return;   // his_half: the purse comes out of the staff's part
        }
        if (!AiRules.PlaneBudget.On(Plus)) return; strikeDeck ??= cards.Any(c => c.Sead && !c.Strike) && cards.Any(c => c.R == AiRole.Air && c.Strike && !c.Sead); float fundCap = (strikeDeck.Value ? Tune.PlaneCap : Tune.PlaneCapNoStrike).For(Bot);   // 400: a deck without a strike plane or its SEAD plane, for fighters
        float back = Math.Min(paid, owed); owed -= back; paid -= back;
        PlaneFund = Math.Clamp(PlaneFund + paid + (i.Age >= 60f ? PlaneShare * came : 0f), 0f, Math.Min(fundCap, Math.Max(0f, i.Money))); Wishes(i, came);
    }
    // the purse for planes (air_share). While it is locked, In.Money is the ground money in all of this file: what the bot has less the purse. A plane is paid from the purse; what is missing comes from the ground money only for a plane the general named and for
    // the SEAD plane behind it, never for one of the staff. Not locked: a bot that can never buy a plane again (no spawn point for planes: the Commander takes the cards out; no plane in its deck; every plane of its deck used up and none in the air that could come back)
    internal bool Locked => AiRules.AirPurse.On(Plus) && Tune.AirShare.For(Bot) > 0f && (airUp || cards.Any(c => c.R == AiRole.Air && Left(c) > 0)); bool airUp; float purseAt = -1f, lastSpend = -999f, hisPlaneAt = -999f; internal float PaidPlanes;
    float Cash(In i, AiCard c) => i.Money + (Locked && c.R == AiRole.Air ? PlaneFund : 0f);
    // what is bought from the purse now: the SEAD plane behind a strike plane, then what the general named (with his_buys_always: Listed buys all but the SEAD planes), then the staff's choice. waitsAir: what he named and the purse does not cover yet
    string waitsAir;
    Buy HisPlanes(In i)
    {
        waitsAir = null; if (coverFor != null && i.Age >= 60f) { var s = Cover(i); if (s == null || SeadGroup(i.Age) > 1 && i.MateSeads > 0) coverFor = null; else { float cash = Cash(i, s) - (Half > 0f ? WishFund : 0f); var f = SeadGroup(i.Age) > 1 ? Together(Flight(i, cash)) : null; if (f != null) f.Why = $"{f.Got} SEAD planes for {coverFor.U.Name}"; else if (SeadGroup(i.Age) == 1 && s.Cost <= cash) f = Make(s, $"SEAD cover for {coverFor.U.Name}"); if (f != null) return Pay(i, f); } }
        if (SeadAsked(i) is { } sead) { hisPlaneAt = -999f; return Pay(i, sead); } if (i.Age >= 60f && Named(i) is { } his) { hisPlaneAt = -999f; return Pay(i, his); } return null;
    }
    Buy StaffPlanes(In i)
    {
        // the staff spends only what he has not asked for in the last two minutes (Virgil V386)
        if (waitsAir != null || flight != null) hisPlaneAt = i.Age; if (i.Age < 60f || i.Age - hisPlaneAt < 120f) return null;
        // Osama 29 Dec 2026, 23:18: "he needs to spend 25% of his income on planes and large sead" (Virgil V395): while a long-range SAM of the players is known, SEAD comes before every other plane. The purse saves for the group of that minute (SeadGroup; until 30 Dec 2026 three at least); with one of them in the air the strike planes have their turn
        if (i.SamsKnown > 0 && i.Seads == 0 && Flight(i, float.MaxValue).Count > 0) { if (i.MateSeads > 0) return null; if (i.NoPlanes || i.Age < SeadCapTime || Together(Flight(i, PlaneFund)) is not { } all) return null; all.Why = $"{all.Got} SEAD planes together against a long-range SAM"; return Pay(i, all); }
        planeTurn = true; var p = Behind(i, Planes(i, PlaneFund), PlaneFund) ?? Spend(i); planeTurn = false; return p == null ? null : Pay(i, p);
    }
    // Osama 30 Dec 2026, 02:19 to 02:22: "Deepseek should bring out SEAD missiles in 2-3 groups instead of single", "maybe after 10 minutes he brings sead in groups of 2 and then after 25 minutes its groups of 3" (Virgil V432). For every SEAD purchase of
    // the general's bots, and never fewer for lack of money: the bot waits. A strike plane goes in behind its group (Behind). What the server asks for as a flight is the server's number: it lets the bots pay a group together (sead.py)
    internal int SeadGroup(float age) => !AiRules.SeadGroups.On(Plus) || !Locked || Tune.SeadTwoAt.For(Bot) <= 0f || age < Tune.SeadTwoAt.For(Bot) ? 1 : age < Tune.SeadThreeAt.For(Bot) ? 2 : 3;
    // the group and then this strike plane, or null while the purse does not cover both; the strike plane alone when a SEAD plane of its own is up or the group is one
    Buy Behind(In i, Buy strike, float money)
    {
        if (strike == null || !strike.Card.Strike || strike.Card.Sead || i.Seads > 0 || SeadGroup(i.Age) < 2 || MateLeads(i)) return strike; if (i.MateSeads > 0) return null; if (Together(Flight(i, money - strike.Cost)) is not { } all) return null;
        all.Why = $"{all.Got} SEAD planes in front of {strike.Card.U.Name.Trim()}"; Orders.Insert(0, new Order { Id = "behind " + strike.Card.U.Name.Trim(), Name = strike.Card.U.Name.Trim(), Loadout = strike.Card.Loadout, Count = 1, For = strike.For }); if (strike.Req != null && --strike.Req.Count <= 0) Requests.Remove(strike.Req); return all;
    }
    // SEAD planes that start together for so much money: the best kind first (BestSead), then the next when the deck has no more of it. Empty when the money does not cover the group, or all that is left
    List<AiCard> Flight(In i, float money)
    {
        var all = cards.Where(c => Escorts(c) && Left(c) > 0 && (!c.PlusOnly || AiRules.SpecialLoadouts.On(Plus))).ToList(); var l = new List<AiCard>(); float cost = 0f; int left = 0; int size = SeadGroup(i.Age); foreach (var g in all.GroupBy(c => c.U.Id)) left = (int)Math.Min(size, left + (long)Left(g.First()));
        while (l.Count < size) { var c = BestSead(all.Where(x => Left(x) > l.Count(y => y.U.Id == x.U.Id)).ToList()); if (c == null || cost + c.Cost > money) break; l.Add(c); cost += c.Cost; }
        return l.Count >= left ? l : new();
    }
    Buy Together(List<AiCard> l) { if (l.Count == 0) return null; var b = Make(l[0], ""); foreach (var c in l.Skip(1)) { b.Extra.Add(c); b.Cost += c.Cost; } b.Got = l.Count; return b; }
    // the strike planes and fighters he asks for by name; until 29 Dec 2026 they came back with "planes are bought from their own budget"
    Buy Named(In i)
    {
        if (!Free || Always) return null;   // Always: Listed buys them
        foreach (var q in Requests.Where(q => !q.Flight).ToList())
        {
            var l = Meant(q.Name, q.Loadout); if (l.Count == 0 || l.Any(c => c.R != AiRole.Air) || l.Any(Escorts)) continue; if (q.Count <= 0 || i.Age - q.At > Life(q)) { Requests.Remove(q); continue; }
            var can = l.Where(Ok).ToList();
            if (can.Count == 0) { Requests.Remove(q); Answers.Add((i.Age, $"{q.Name}: {(i.NoPlanes ? "not now, planes were shot down a moment ago" : l.All(c => c.Strike) && i.Age < NoBombers ? "no strike planes in the first 3 minutes" : l.All(c => c.Strike) && i.Enemies == 0 ? "no enemy known to strike" : i.NoStrike ? "the last strike plane found no target, wait a little" : "not allowed now")}")); continue; }
            float cover = coverFor == null && i.Seads == 0 && (!i.MateSead || SeadGroup(i.Age) > 1) && can.All(c => c.Strike && !c.Sead) ? SeadGroup(i.Age) > 1 && Flight(i, float.MaxValue) is { Count: > 0 } f ? f.Sum(x => (float)x.Cost) : Sead(i)?.Cost ?? 0f : 0f, all_ = Half > 0f ? PlaneFund : i.Money + PlaneFund, money = all_ - cover; var pick = Plane(can, money);
            if (pick.Cost > money) { string name = pick.U.Name.Trim(); waitsAir = $"{(name.Length > 30 ? name[..30] : name)}{(cover > 0f ? " and its SEAD" : "")} ({pick.Cost + cover:0}), purse {PlaneFund:0}"; continue; }
            var b = Make(pick, $"asked for by the general, group {"ABCD"[q.For]}", q: q, only: true); b.For = q.For; b.Req = q; if (Behind(i, b, all_) is { } go) return go; continue;
        }
        return null;
        // he named it, so cheap bombs and a second fighter are his choice; what stays: no A-10, no strike in the first 3 minutes, without a known enemy or from a deck without a SEAD plane, no plane right after losses
        bool Ok(AiCard c) => !i.NoPlanes && Allowed2(c) && (!c.Strike || i.Age >= NoBombers && i.Enemies > 0 && !i.NoStrike && Sead(i) != null);
    }
    bool Allowed2(AiCard c) => Left(c) > 0 && (!c.PlusOnly || AiRules.SpecialLoadouts.On(Plus)) && (!c.Far || Best) && !c.U.Name.Contains("A-10");
    // money that lies in the purse wins nothing. When the rules above found nothing to buy: a fighter of its own while enemy planes are about
    Buy Spend(In i)
    {
        if (i.Age < SeadCapTime || i.Age - lastSpend < Tune.StrikeEvery.For(Bot) || i.NoPlanes) return null;
        if (i.PlanesAbout && i.Covers == 0 && i.SamsKnown == 0 && PlaneFund >= 600f && i.Age - lastFighter > Tune.FighterEvery.For(Bot))
        {
            var l = Enduring(cards.Where(c => c.Asf && Allowed2(c) && c.Cost <= PlaneFund).ToList()); if (l.Count > 0) { int dear = l.Max(c => c.Cost); lastSpend = i.Age; return Make(Pick(l.Where(c => c.Cost >= dear - 60)), "a fighter from the purse for planes, enemy planes are about"); }
        }
        return null;
    }
    void Wishes(In i, float came)
    {
        if (halved && Half <= 0f) { halved = false; paid.Clear(); wish = null; }   // switched off in the match: as if it had never been on; what lies in his fund falls under the old rule
        if (!Free) return; if (Half > 0f ? Requests.Any(q => !q.Flight) : Requests.Count > 0 || Lean.Count > 0) listAt = i.Age;   // his_half: an order of his, no preference and no stamp of the server
        if (Half > 0f)
        {
            if (i.Age < 0f) return; if (!halved) { halved = true; WishFund = Half * i.Money; } else WishFund += Half * came; if (i.Age - listAt >= SaveFor) WishFund = 0f;   // no list for 45 s: nothing lies about, it is the staff's
            WishFund = Math.Clamp(WishFund, 0f, Math.Max(0f, i.Money - (Locked ? 0f : PlaneFund))); return;   // the planes' quarter stands whatever his share is: above 0.75 he gets what it leaves, and the staff nothing (Osama 2 Jan 2027: "the rest is proportioned off for the requirements like planes")
        }
        if (His > 0f && (i.Age >= 60f || Always))
        {   // nothing on his list: all of it is the staff's. Match game-d8a65a60, 28 Dec 2026: a bot with 280 points bought nothing for 15 minutes, 275 of them were the refund of its fighter and lay in the plane fund
            WishFund = Requests.Count == 0 ? 0f : Math.Clamp(Math.Max(WishFund + WishShare * came, His * i.Money), 0f, Math.Max(0f, i.Money)); if (!Locked) PlaneFund = Math.Min(PlaneFund, Math.Max(0f, i.Money - WishFund)); return;
        }
        WishFund = i.Age - listAt >= SaveFor ? 0f : Math.Clamp(WishFund + (i.Age >= 60f ? WishShare * came : 0f), 0f, Math.Min(WishCap, Math.Max(0f, i.Money - (Locked ? 0f : PlaneFund))));
    }
    // SEAD planes he asks for by name (Osama 27 Dec 2026: "the AI should buy as many SEAD planes as he can whatever he's floating"): from all the money the bot holds, the plane fund first, also past SeadOk, the fund's cap and the pause after lost
    // planes. Until then every plane he named came back with "planes are bought from their own budget" (fight 10337446: 9 times, with 293 to 669 points in the bank). owed: what came from outside the plane fund; sold planes pay that back first,
    // else each SEAD plane would move the army's money into the plane fund for good
    float owed; bool HisSead(In i, Request q) => Free && Fund(i) && (Locked ? Meant(q.Name, q.Loadout) : Match(q.Name)).Any(Escorts);
    List<AiCard> Meant(string name, string loadout) { var l = Match(name); return loadout != "" && l.Where(c => c.Loadout.Contains(loadout, StringComparison.OrdinalIgnoreCase)).ToList() is { Count: > 0 } o ? o : l; }   // the loadout he named, when the plane has it
    List<AiCard> Match(string name, bool all = false) { var l = Found(name); return all || Limit == null ? l : l.Where(c => Left(c) > 0).ToList(); }   // all: also what is used up
    List<AiCard> Found(string name) { var o = cards.Where(c => string.Equals(c.U.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList(); return o.Count > 0 ? o : cards.Where(c => c.U.Name.Contains(name, StringComparison.OrdinalIgnoreCase) || c.Loadout.Contains(name, StringComparison.OrdinalIgnoreCase)).ToList(); }
    Buy SeadAsked(In i)
    {
        foreach (var q in Requests.ToList())
        {
            if (q.Flight || !HisSead(i, q)) continue; if (q.Count <= 0 || !Always && i.Age - q.At > Life(q)) { Requests.Remove(q); continue; }
            var c = BestSead(Match(q.Name).Where(Escorts).ToList()); if (c == null) continue; float cash = Half > 0f ? PlaneFund : Cash(i, c); if (c.Cost > cash) { if (Locked || Half > 0f) waitsAir ??= $"{c.U.Name.Trim()} ({c.Cost}), purse {PlaneFund:0}"; continue; }
            // they start together, never fewer than the group of that minute, also when he asked for fewer: it waits for the money
            int group = (int)Math.Min(SeadGroup(i.Age), (long)Left(c)), want = Locked ? (int)Math.Min(Math.Max(q.Count, group), (long)Left(c)) : 1, n = Locked ? Math.Min(want, (int)(cash / c.Cost)) : 1; if (q.Since < 0f) q.Since = i.Age; if (Locked && (n < group || n < Math.Min(want, 3) && i.Age - q.Since < 60f)) { waitsAir ??= $"{want} x {c.U.Name.Trim()} ({c.Cost} each), purse {PlaneFund:0}"; continue; }
            var b = Make(c, "SEAD plane asked for by the general", q: q, only: Locked); for (int k = 1; k < n; k++) { b.Extra.Add(c); b.Cost += c.Cost; b.Got++; } b.For = q.For; b.Req = q; return b;
        }
        return null;
    }
    // the anti-radar planes of the deck: name, price, missiles (the state says them once)
    internal List<(string name, int price, int missiles)> SeadPlanes() => cards.Where(Escorts).GroupBy(c => c.U.Name.Trim()).Select(g => BestSead(g.ToList())).Select(c => (c.U.Name.Trim(), c.Cost, c.SeadCount)).ToList();
    // the flight the server asked for: all at once when the money is there. saves: not yet, and nothing else is bought meanwhile. The rules of SeadAsked hold: all the bot's money, past SeadOk, the fund's cap and the pause after lost planes
    Buy FlightAsked(In i, out bool saves)
    {
        saves = false; flight = null; if (!Free || !Fund(i)) return null;
        foreach (var q in Requests.Where(q => q.Flight).ToList())
        {
            var c = BestSead(Match(q.Name).Where(Escorts).ToList()); if (c == null) { Requests.Remove(q); Answers.Add((i.Age, $"flight of {q.Name}: no SEAD plane of that name in the deck")); continue; }
            if (q.Count <= 0 || !Always && i.Age - q.At > 90f) { Requests.Remove(q); continue; } if (q.Since < 0f) q.Since = i.Age;
            var st = q.With == "" ? null : Match(q.With).Where(x => x.R == AiRole.Air && x.Strike && !x.Sead).OrderBy(x => x.Cost).FirstOrDefault(); int behind = st == null ? 0 : Math.Min(Left(st), Math.Max(1, q.WithCount)), n = Math.Min(q.Count, Left(c)), price = n * c.Cost + behind * (st?.Cost ?? 0);
            if (Half > 0f && st != null) { st = null; behind = 0; price = n * c.Cost; if (!q.Told) { q.Told = true; Answers.Add((i.Age, $"flight of {c.U.Name.Trim()}: without {q.With.Trim()}, his_half pays no package")); } }
            float cash = Half > 0f ? PlaneFund : Cash(i, c); if (cash < price)   // his_half: the server's flight is paid from the planes' purse alone, his half is his
            {
                if (i.Age - q.Since < Tune.FlightSave.For(Bot)) { saves = !Locked; string name = c.U.Name.Trim(), what = st == null ? $"SEAD flight {n} x {name}" : $"strike package {n} x {name} + {behind} x {st.U.Name.Trim()}", money = $" ({price}), {cash:0} in hand"; flight = (what.Length + money.Length > 80 ? what[..(80 - money.Length)] : what) + money; return null; }
                behind = 0; n = Math.Min(n, (int)(cash / c.Cost)); if (n < 1) { Requests.Remove(q); Answers.Add((i.Age, $"flight of {c.U.Name.Trim()}: no money for one plane after {i.Age - q.Since:0} s")); continue; }
            }
            var b = new Buy { Card = c, Cost = n * c.Cost, Why = $"SEAD flight of {n}, asked for by the server", Req = q, For = q.For, Got = n }; for (int k = 1; k < n; k++) b.Extra.Add(c);
            if (behind > 0) Orders.Insert(0, new Order { Id = "behind " + q.Name, Name = st.U.Name.Trim(), Loadout = st.Loadout, Count = behind, For = q.For }); q.Count = Math.Min(q.Count, n); return b;
        }
        return null;
    }
    // no money lies idle above float_cap: his list first, then what the bot was saving for, then the staff's best. It may use the funds: they shrink with the money. Planes have their own rules
    Buy Idle(In i)
    {
        float cap = Tune.FloatCap.For(Bot); if (!Free || !Fund(i) || cap <= 0f || i.Money <= cap) return null;
        float his_ = Half > 0f ? WishFund : 0f; var b = Choose(i, i.Money, his: true); if (b == null && next != null && next.Cost <= i.Money - his_ && Allowed(next.Card, i, Meant(next.Req))) b = next; b ??= Choose(i, i.Money - his_); if (b == null || b.Cost > i.Money) return null; if (b == next) next = null;
        b.Why += $" (more than {cap:0} in the bank)"; return Pay(i, b);
    }
    // a purchase past the funds: a plane from the plane fund first, the rest from what the bot has; anything else from the bot's money, and the funds shrink to what is left (Budget, Wishes)
    Buy Pay(In i, Buy b) { float own = Half > 0f && b.Req != null && (b.Card.R != AiRole.Air || i.Age < 60f) ? Math.Min(WishFund, b.Cost) : 0f, staff = Half > 0f ? i.Money - WishFund - (Locked ? 0f : PlaneFund) : 0f; WishFund -= own; if (Half > 0f) WishFund -= Math.Clamp(b.Cost - own - (b.Card.R == AiRole.Air ? Math.Min(PlaneFund, b.Cost - own) : 0f) - Math.Max(0f, staff), 0f, WishFund);   /* never a fund for money that is gone */ if (b.Card.R == AiRole.Air) { float pot = Math.Min(PlaneFund, b.Cost - own); PlaneFund -= pot; owed += b.Cost - own - pot; hadMoney = i.Money - b.Cost + (Locked ? pot + PlaneFund : 0f); } else hadMoney = i.Money - b.Cost + (Locked ? PlaneFund : 0f); Got(i, b); Bought(i, b); b.Must = true; return b; }
    Buy Ordered(In i)
    {
        while (Orders.Count > 0)
        {
            var o = Orders[0]; void End(string state, string why) { Outcomes.Add((o.Id, state, why)); Orders.RemoveAt(0); }
            var l = Match(o.Name); if (l.Count == 0) { End("refused", $"{o.Name}: not in the deck"); continue; }
            if (o.Loadout != "") { l = l.Where(c => c.Loadout.Contains(o.Loadout, StringComparison.OrdinalIgnoreCase)).ToList(); if (l.Count == 0) { End("refused", $"{o.Name}: no loadout with {o.Loadout}"); continue; } }
            int cheap = l.Min(c => c.Cost); var card = l.Any(Escorts) ? BestSead(l.Where(Escorts).ToList()) : Pick(l.Where(c => c.Cost <= cheap + 25)); var b = Make(card, "ordered by the server", q: new Request { Name = o.Name, Ride = o.Ride, Count = 1 });
            if (b.Cost > Cash(i, b.Card)) { End(o.Got > 0 ? "done" : "refused", $"{o.Got} bought, then not enough money: {b.Cost} needed, {Cash(i, b.Card):0} there"); continue; }
            b.For = o.For; b.FrontAa = card.FrontAa && !card.GunAa; b.Scout = card.Scout && i.Scouts < 3; if (card.R == AiRole.Supply) b.SupplyKg = AiFacts.Lift(card.U.Id);
            o.Got++; if (o.Got >= o.Count) End("done", $"{o.Got} {card.U.Name.Trim()} bought"); return Pay(i, b);
        }
        return null;
    }
    // what the general buys from his fund now, or null. He saves 45 s for one thing, then something on his list the fund covers comes first
    // his_save_for (Virgil V839, d6; Osama 31 Dec 2026, his match at Bravo): the first thing on his list is saved for so long instead, and from 45 s on the staff's free money helps, less what a unit it must have costs; never the plane purse. A tank of 370 stood
    // behind squads of 150 to 220 and the squads won every time: of 556 tanks on a list for ten answers in a row 227 were not bought. He is told what is missing ("requests"), every 30 s. 0: as before
    float HisSaves => AiRules.HisFirstSaved.On(Plus) ? Tune.HisSaveFor.For(Bot) : 0f; float savingTold = -999f; internal float PaidHelp;
    float Help(In i) => HisSaves > 0f && wish?.Req != null && i.Age - wishSince >= SaveFor ? Math.Max(0f, i.Money - (next?.Must == true ? next.Cost : 0f)) : 0f;
    // what he names first is what he buys next (Osama 2 Jan 2027: "DIRECTLY, not insisting"; TARS #957, 1): a wish stood as long as its line was anywhere on the list, so an AA line put in front waited until an older tank was paid. An order that is still the first keeps its saving time. With his_half always; else his_first_now
    bool Newest => Half > 0f || Free && !Always && Tune.HisFirstNow.For(Bot) >= 0.5f;
    Request Head(In i) => Choose(i, float.MaxValue, his: true)?.Req;
    Buy Wish(In i)
    {
        if (wish != null && (!Allowed(wish.Card, i, Meant(wish.Req)) || (wish.Req != null ? !Requests.Contains(wish.Req) : Requests.Count > 0 || Lean.Count == 0))) wish = null;
        if (Newest && wish?.Req != null && Head(i) is { } head && head != wish.Req) wish = null;
        if (wish == null) { wish = Choose(i, float.MaxValue, his: true); wishSince = i.Age; if (Newest && wish?.Req is { } r) { if (r.Saved < 0f) r.Saved = i.Age; wishSince = r.Saved; } }
        if (wish != null && wish.Cost > WishFund && i.Age - wishSince > Math.Max(SaveFor, HisSaves) && Choose(i, WishFund, his: true) is { } other) wish = other;
        if (HisSaves > 0f && wish?.Req != null && wish.Cost > WishFund + Help(i) && i.Age - wishSince >= 15f && i.Age - savingTold >= 30f) { savingTold = i.Age; Answers.Add((i.Age, $"{wish.Card.U.Name.Trim()} ({wish.Cost}): first on your list, saved for since {i.Age - wishSince:0} s, {wish.Cost - WishFund:0} short")); }
        if (wish == null || wish.Cost > WishFund + Help(i)) return null; var b = wish; wish = null; return b;
    }
    Buy Planes(In i, float max)
    {
        if (Grounded && !Locked) return null;   // his "no_planes" does not close the purse
        bool Can(AiCard c) => Allowed(c, i) && c.Cost <= max;
        // the SEAD cover of the bomber just bought
        seadPrice = Sead(i)?.Cost ?? 0; int group = SeadGroup(i.Age); if (coverFor != null) { var s = Cover(i); if (s == null || group > 1 && i.MateSeads > 0) coverFor = null; else if (group > 1) { if (Together(Flight(i, max)) is { } some) { some.Why = $"{some.Got} SEAD planes for {coverFor.U.Name}"; return some; } } else if (s.Cost <= max) return Make(s, $"SEAD cover for {coverFor.U.Name}"); }
        if (i.SeadWanted && group > 1) { if (i.MateSeads == 0 && Together(Flight(i, max)) is { } some) { some.Why = $"{some.Got} SEAD planes for a strike plane of the team"; return some; } } else if (i.SeadWanted && Cover(i) is { } forMate && forMate.Cost <= max) return Make(forMate, "SEAD cover for a strike plane of the team");
        if ((i.DropTarget >= 180 || i.MissileTarget >= 150 || i.GuidedTarget >= 150) && i.Age >= NoBombers && i.Strikes == 0 && i.TeamStrikes < 2 && i.Age - lastStrike > Tune.StrikeEvery.For(Bot))
        {
            var s = Sead(i); int cover = i.Seads > 0 || i.MateSead && group == 1 || MateLeads(i) ? 0 : group > 1 && Flight(i, float.MaxValue) is { Count: > 0 } all ? all.Sum(x => x.Cost) : s?.Cost ?? 9999; var st = s == null && !MateLeads(i) ? new List<AiCard>() : cards.Where(c => c.R == AiRole.Air && c.Strike && !c.Sead && Allowed(c, i) && c.Cost + cover <= max).ToList();
            // Guided bombs first, one for each target (GuidedTarget: what four of them would hit), and the 2,000 lb ones: "when I say JDAM's I meant the 2000lb JDAMs, the AI is still trying to buy the cheapest shit", "the AI is buying the
            // 500lb jdams and it's nearly useless" (Osama 24 Dec 2026, match g73: F-35C with 250 lb bombs, F/A-18D with 500 lb). A deck that has them waits until the budget covers them; one without takes the biggest it has
            // every third strike with guided missiles (Maverick, Kh-29), the most the budget covers
            bool Fits(AiCard c) => PlaneRules.Fits(c.Lgb, c.Bomb > 0f, c.Agm, i.DropTarget, i.MissileTarget, i.GuidedTarget);   // only a plane whose own run takes this target
            if (i.MissileTarget >= 150 && strikes % 3 == 2 && st.Any(c => AiDeck.Missiles(c) && Fits(c))) { var agm = st.Where(c => AiDeck.Missiles(c) && Fits(c)).ToList(); int dear = agm.Max(c => c.Cost); return Make(Pick(agm.Where(c => c.Cost >= dear - 60)), $"guided missiles against a target worth {i.MissileTarget}"); }
            if (i.GuidedTarget >= 150 && bombFloor > 0f)
            {
                var lgb = st.Where(c => c.Lgb >= 2 && c.Bomb >= bombFloor).ToList(); if (lgb.Count == 0) return null;
                if (lgb.Any(c => AiFacts.Laser(c.UnitId))) lgb = lgb.Where(c => AiFacts.Laser(c.UnitId)).ToList(); int dear = lgb.Max(c => c.Cost);
                return Make(Pick(lgb.Where(c => c.Cost >= dear - 60)), $"guided bombs against targets worth {i.GuidedTarget}");
            }
            if (i.DropTarget < 180) st = st.Where(c => c.Standoff > 0).ToList();   // only something for a guided missile or bomb
            if (st.Count == 0 || i.DropTarget < 180 && i.MissileTarget < 150) return null;
            st = st.Where(Fits).ToList(); if (st.Count == 0) return null;   // PlaneRules.Fits: none bought that would turn back at once
            bool big = i.DropTarget >= 300; if (big)
            {   // the biggest the budget covers now; it waits while that is less than half of the best the deck has up to 400 points
                float best = Heavy(cards.Where(c => c.R == AiRole.Air && c.Strike && !c.Sead && c.Profile == "area" && Allowed(c, i)).ToList(), 400).Select(c => c.Punch).DefaultIfEmpty(0f).Max(); st = Heavy(st.Where(c => c.Profile == "area").ToList(), 9999); if (st.Count > 0 && st.Max(c => c.Punch) < 0.5f * best) return null;
            }
            else { var fit = st.Where(c => c.Profile == (Armoured(i) ? "anti-armour" : "area")).ToList(); if (fit.Count > 0) st = fit; }
            if (st.Count > 0) { int dear = st.Max(c => c.Cost); return Make(Pick(st.Where(c => c.Cost >= dear - 60)), i.DropTarget >= 180 ? $"bomber against {i.DropTarget} points close together" : $"plane with guided weapons against a target worth {i.MissileTarget}"); }
        }
        // after the opening one fighter for the whole team, at most every 4 min and only once an enemy plane was seen in the last minute (Osama 24 Dec 2026: "I like your 3 step plan for planes after the opener", "the AI
        // shouldn't bother with ASF's too much after the opener"): the 3 fighters of match g60 cost 950 points, 8 squads were bought instead of 16. The general cannot ask for more (Allowed)
        if (i.FighterNow)   // after the strike planes: it must leave 300 for one (g70: a YF-23 for 365 took the whole budget, no bomber)
        {
            var o = Enduring(cards.Where(c => c.Asf && Can(c) && c.Cost + 300 <= max).ToList()); if (o.Count > 0) { int cheap = o.Min(c => c.Cost); return Make(Pick(o.Where(c => c.Cost <= cheap + 40)), "the team's fighter against enemy planes"); }
        }
        return null;
    }

    // must: only what a bot must have. sam: only the long-range SAM and its escort. his: only the general's list, and when that is empty the mix with his factors
    Buy Choose(In i, float max, bool must = false, bool his = false, bool sam = false)
    {
        bool Can(AiCard c) => Allowed(c, i) && c.Cost <= max;
        Buy Escort()
        {
            bool free = Tune.GuardFree.For(Bot) >= 0.5f && AiRules.SamGuard.On(Plus); bool Can(AiCard c) => Allowed(c, i, free) && c.Cost <= max;   // Virgil, NOTE153: after minute 20 half of the bots with two or more SAMs had fewer guards than SAMs
            var es = cards.Where(c => c.Spaag && Can(c)).ToList(); if (es.Any(c => c.GunAa)) es = es.Where(c => c.GunAa).ToList();
            // a deck without AA that can shoot down missiles (most Russian ones): any short-range AA vehicle, with missiles when there is one, against helicopters and planes (Osama 23 Dec 2026, Dam: "Russian AI doesn't protect its AA with shorad")
            bool guard = AiRules.SamGuard.On(Plus) && es.Count == 0 && !cards.Any(c => c.Spaag); if (guard) es = Missiles(cards.Where(c => c.R == AiRole.AA && !c.LrSam && c.U.Vehicle && Can(c)).ToList());
            if (AiRules.SamGuard.On(Plus) && es.Count > 0) { int cheap = es.Min(c => c.Cost); es = es.Where(c => c.Cost <= cheap + 30).ToList(); }
            var sp = Pick(es); if (sp == null) return null; var b = Make(sp, guard ? "escort of a long-range SAM (no AA against missiles in the deck)" : "escort of a long-range SAM against SEAD"); b.Guard = guard; return b;
        }
        Buy Truck()
        {
            float gap = i.RearNeed - i.OnHand, room = i.Age < SupplyCapTime ? SupplyCapKg - EarlySupplyKg : float.MaxValue; var tr = cards.Where(c => c.R == AiRole.Supply && Can(c)).ToList(); if (room < 500f || tr.Count == 0) return null;
            var c = tr.Where(x => AiFacts.Lift(x.U.Id) >= Math.Min(gap, room)).OrderBy(x => x.Cost).FirstOrDefault() ?? tr.OrderByDescending(x => AiFacts.Lift(x.U.Id)).First();
            var b = Make(c, $"supply: {i.OnHand:0} of {i.RearNeed:0} kg"); b.SupplyKg = Math.Min(AiFacts.Lift(c.U.Id), room); return b;
        }
        Buy Front(int aa)
        {
            var o = Missiles(Real(cards.Where(c => c.FrontAa && Can(c)).ToList())); var v = o.Where(c => c.U.Vehicle).ToList(); if (v.Count > 0 && i.FrontAas % 4 == 0) o = v; else if (o.Any(c => c.U.Infantry)) o = o.Where(c => c.U.Infantry).ToList();
            if (o.Count == 0) return null; int cheap = o.Min(c => c.Cost); var s = Make(Pick(o.Where(c => c.Cost <= cheap + 50)), $"short-range AA {i.FrontAas + 1} of {aa} with the group"); s.FrontAa = true; return s;
        }
        // the first thing on the general's list the bot can pay
        Buy Asked(Func<AiCard, bool> only = null)
        {
            if (!his && !Helped) return null;   // his_half_helped 0: the staff buys only its own things
            if (Always) return null;   // his list is Listed's alone; the rules here would throw lines away
            foreach (var q in Requests.ToList())
            {
                var o = cards.Where(c => string.Equals(c.U.Name.Trim(), q.Name, StringComparison.OrdinalIgnoreCase)).ToList(); if (o.Count == 0) o = cards.Where(c => c.U.Name.Contains(q.Name, StringComparison.OrdinalIgnoreCase) || c.Loadout.Contains(q.Name, StringComparison.OrdinalIgnoreCase)).ToList();
                if (o.Count == 0) { o = StandOff(cards.Where(c => c.R == AiRole.Inf && c.Rides != null && c.Rides.Any(r => Named(r.Name, q.Name))).ToList()); if (o.Count > 0) q.Ride = q.Name; }
                if (Half > 0f && (q.Flight || i.Age >= 60f && o.Count > 0 && o.All(c => c.R == AiRole.Air)) || HisSead(i, q) || Locked && Half <= 0f && i.Age >= 60f && o.Count > 0 && o.All(c => c.R == AiRole.Air)) continue;   // SeadAsked and Named buy it, from all the money
                if (o.Count > 0 && o.All(Barred)) { Requests.Remove(q); Answers.Add((i.Age, $"{q.Name}: not for your bots. NOT bought, choose a real tank")); continue; }
                bool meant = Meant(q); bool Ok(AiCard c) => Allowed(c, i, meant);
                if (Free && o.Count > 0 && !o.Any(Ok))
                {
                    if (Half > 0f && !o.Any(c => Allowed(c, i, true)))
                    {   // his_half: a waiting time is no refusal. The line stays until it is over, he takes it off, or 180 s are gone; he is told once
                        if (!q.Told) { q.Told = true; Answers.Add((i.Age, $"{q.Name}: {(o.Any(c => c.R == AiRole.Arty) && i.Age < NoArtillery ? "no artillery but one mortar in the first 5 minutes" : "not allowed now")}. It stays on your list")); } continue;
                    }
                    string why = o.All(c => c.R == AiRole.Air) ? "planes are bought from their own budget" : o.Any(c => Allowed(c, i, true)) ? $"only {Direct(i):P0} of the army are tanks, IFVs, squads and anti-tank teams; ask again if you mean it" : o.Any(c => c.R == AiRole.Arty) && i.Age < NoArtillery ? "no artillery but one mortar in the first 5 minutes" : "not allowed now";
                    if (!warned.TryGetValue(q.Name, out var w) || i.Age - w.at >= 75f) warned[q.Name] = (i.Age, false); Requests.Remove(q); Answers.Add((i.Age, $"{q.Name}: {why}")); continue;
                }
                string no = o.Count == 0 ? "not in the deck" : !o.Any(Ok) ? "not allowed now (planes, artillery and bombers have a waiting time)" : o.All(c => c.R == AiRole.Supply) ? "supply is bought by itself" : q.Count <= 0 || i.Age - q.At > Life(q) ? "" : null;
                if (no != null) { Requests.Remove(q); if (no != "") Answers.Add((i.Age, $"{q.Name}: {no}")); continue; }
                o = o.Where(c => Ok(c) && c.Cost <= max && c.R != AiRole.Supply && (only == null || only(c))).ToList(); if (o.Count == 0) continue; int cheap = o.Min(c => c.Cost); var b = Make(Pick(o.Where(c => c.Cost <= cheap + 25)), $"asked for by the general, group {"ABCD"[q.For]}", q: q); b.For = q.For; b.Req = q; b.FrontAa = b.Card.FrontAa && !b.Card.GunAa; b.Scout = b.Card.Scout && i.Scouts < 3; if (b.Cost > max) continue; return b;   // max: the money there is; a list item that is too dear must not block the ones after it (match g28: a bot sat on 220 points for a minute)
            }
            return null;
        }
        int want = i.Age >= Tune.ThirdSam.For(Bot) ? 3 : i.Age >= Tune.SecondSam.For(Bot) ? 2 : 1;   // long-range SAMs
        if (his) return Requests.Count > 0 ? Asked() : Lean.Count > 0 && Half <= 0f ? Mixed() : null;   // his_half: his fund pays nothing he did not name
        // the SEAD cover of the bomber just bought
        if (!Fund(i) && coverFor != null) { var s = Cover(i); if (s == null) coverFor = null; else if (s.Cost <= max) return Make(s, $"SEAD cover for {coverFor.U.Name}"); }
        // Osama 24 Dec 2026, match g60: "how did the patriots make it to the zones before the wheeled infantry?" The SAM was bought first and drove off at 100 km/h, the squads on fast wheels came after the tanks and sat behind
        // them in the column at 60. So the first two of those he asked for are the first units of all, as long as the money for the SAM, the AA helicopter, the scouts and the fighter stays
        if (Plus && Helped && i.Age < 10f && fastFirst < 2)
        {
            float Cheapest(Func<AiCard, bool> f) { var l = cards.Where(c => f(c) && Allowed(c, i)).ToList(); return l.Count == 0 ? 0f : l.Min(c => c.Cost) + 40f; }
            float left = i.Money - Cheapest(c => c.LrSam) - Cheapest(c => c.AaHeli) - 2f * Cheapest(c => c.Scout) - (OpeningFighter ? BestFighters(c => Allowed(c, i)) is { Count: > 0 } bf ? bf.Min(c => c.Cost) : Cheapest(c => c.Asf) : 0f);
            foreach (var q in Requests.Where(q => q.Opening && q.Count > 0).ToList())
            {
                var c = Pick(cards.Where(c => c.U.Infantry && c.R is AiRole.Inf or AiRole.AT && c.Rides != null && string.Equals(c.U.Name.Trim(), q.Name, StringComparison.OrdinalIgnoreCase) && Can(c))); if (c == null) continue;
                var b = Make(c, $"asked for by the general, group {"ABCD"[q.For]}, fast wheels first", q: q); if (b.Ride == null || !AiFacts.Fast(b.Ride.Id) || b.Cost > left) continue; b.For = q.For; b.Req = q; return b;
            }
        }
        // long-range SAMs and their escorts
        if (i.LrSams < want) { var lr = Pick(cards.Where(c => c.LrSam && Can(c))); if (lr != null) return Make(lr, $"long-range SAM {i.LrSams + 1} of {want}"); }
        if (sam) return i.Spaags < i.LrSams ? Escort() : null;
        // Nothing left to rearm with: the truck comes right after the SAM and its escort, before a lost scout, helicopter or mortar is replaced. It was the last of the must list: in the simulator 36 of 120 bots had their first truck
        // after 3 min, the worst after 6 (Osama 23 Dec 2026: "the heavy AA was not being defended by shorad, and it wasn't being rearmed"; no truck in the opener, match g39)
        if (AiRules.SupportAfterOpener.On(Plus) && i.Age >= Opener && i.Rear > 0 && i.OnHand <= 0f && i.Age - lastSupply > 90f) { if (i.Spaags < i.LrSams && Escort() is { } guard) return guard; if (Truck() is { } first) return first; }
        // "how come the AI never really opens with AA helos": one with air-to-air missiles right after the long-range SAM, the next 2 1/2 minutes after the last purchase when it is lost
        if (AiRules.AaHelis.On(Plus) && i.AaHelis < 1 && i.Age - lastAaHeli > 150f)
        {
            var o = cards.Where(c => c.AaHeli && Can(c)).ToList(); if (o.Count > 0) { int cheap = o.Min(c => c.Cost); return Make(Pick(o.Where(c => c.Cost <= cheap + 40)), "helicopter with air-to-air missiles"); }
        }
        // Osama 22 Dec 2026, watching the bots: recon vehicle or helicopter first, to lead the columns; a new one two minutes after the last purchase when it is lost
        if (AiRules.ScoutsAhead.On(Plus) && i.Scouts < 2 && i.Age - lastScout > (i.Age < 60f ? 2f : 75f))
        {
            // scout_heli_max (Virgil, NOTE162): 15 scout helicopters a match were bought one after the other and 79 % of them shot down. When the team has had its number: vehicles only, and one of them is enough
            var o = cards.Where(c => c.Scout && Can(c)).ToList(); if (AiRules.ScoutsAhead.On(Plus) && i.TeamScoutHelis >= Tune.ScoutHeliMax.For(Bot)) o = i.Scouts > 0 ? new() : o.Where(c => c.U.Type != 8).ToList(); if (i.Scouts == 1 && o.Any(c => c.U.Type == 8)) o = o.Where(c => c.U.Type == 8).ToList(); else if (o.Any(c => c.U.Vehicle)) o = o.Where(c => c.U.Vehicle).ToList();   // a vehicle and, when the deck has one, a helicopter
            if (o.Count > 0) { int cheap = o.Min(c => c.Cost); var s = Make(Pick(o.Where(c => c.Cost <= cheap + 40)), "scout in front"); s.Scout = true; s.Extra.Clear(); s.Ride = null; s.Cost = s.Card.Cost; return s; }
        }
        // the mortar first: it drives 130 s and more to its place (match g68: bought at 145 to 157 s as the fifth thing after the opener, in range of the first enemies at 290 s)
        if (AiRules.Artillery.On(Plus) && i.Mortars < 1 && i.Age >= 50f && EarlyMortars < (i.Age < NoArtillery ? 1 : 99) && i.Age - lastMortar > 120f)
        {
            var o = Real(cards.Where(c => c.R == AiRole.Arty && c.Mortar && Can(c)).ToList(), mortar: true); if (o.Count > 0) { int cheap = o.Min(c => c.Cost); return Make(Pick(o.Where(c => c.Cost <= cheap + 40)), "a mortar for the group"); }
        }
        // The escort of the long-range SAM, a supply truck and one short-range AA with the group come before the general's list, but not in the opener (Osama 23 Dec 2026: "the heavy AA was not being defended by shorad, and
        // it wasn't being rearmed"; "it's not buying supplies"; then, match g39: "you should never buy supplies on the opener, there's no point, you can buy it after the opener", "it's buying so much AA and supplies now").
        // Match g38: he had something on his list all the time, so nothing below it got a turn: no truck, SAMs empty 57 % of the time. Match g39, all of it before his list: 700 points of short-range AA between 28 and 103 s,
        // while the middle zones were fought over. So: one of each, a truck when less than 40 % of what the rear needs is there, the rest of the AA after his list
        if (AiRules.SupportAfterOpener.On(Plus) && i.Age >= Opener)
        {
            if (i.Spaags < i.LrSams) { var sp = Escort(); if (sp != null) return sp; }
            if (i.Rear > 0 && i.OnHand < 0.4f * i.RearNeed && i.Age - lastSupply > 90f) { var tr = Truck(); if (tr != null) return tr; }
            if (i.FrontAas < 1 && i.Age - lastFront > 60f) { var fa = Front(1); if (fa != null) return fa; }
        }
        // one fighter for each bot at the start (Osama 23 Dec 2026: "at the start of the game, each AI should buy 1 ASF At least to clear the skies", "1 per player"); it flies one sweep to the front (CommanderPlanes.cs).
        if (OpeningFighter && AiRules.PlaneBudget.On(Plus) && !fighterBought && i.Age < 60f)
        {
            if (BestFighters(Can) is { Count: > 0 } best) return Make(Pick(best), "fighter to clear the skies, the best of the deck");
            var o = Enduring(cards.Where(c => c.Asf && Can(c)).ToList()); if (o.Count > 0) { int cheap = o.Min(c => c.Cost); return Make(Pick(o.Where(c => c.Cost <= cheap + 40)), "fighter to clear the skies"); }
        }
        // Against a mass of enemies (Osama 23 Dec 2026: "the AI never buys bombers, big artillery or helos to counter blobs of units or high priority targets"; in five matches 0 bombers and 4 big guns, with 600 or more
        // points of enemies at one zone most of the time: the general's list always came first). Lateralus's rules hold: no big gun for 5 min, no bomber for 3, never without SEAD cover
        // 24 Dec 2026 ("I never see the AI LLM use arty or bombing with planes"; match g66: one gun and no bomber in 7 1/2 min): both now before the infantry share, from 150 and 180 points on; a mortar for every bot after the opener is above
        if (AiRules.Artillery.On(Plus) && i.BigTarget >= 150 && i.Age >= NoArtillery && i.BigGuns < (i.BigTarget >= 800 && i.Age >= 600f ? 2 : 1) && i.TeamGuns < 4 && i.Age - lastGun > 90f)
        {
            var o = Real(cards.Where(c => c.R == AiRole.Arty && !c.Mortar && Can(c) && c.Punch > 0f && AiFacts.GroundRange(c.UnitId) is not (> 0f and < 900f)).ToList()); if (i.BigTarget >= 300) o = Heavy(o, 350);
            if (o.Count > 0) { int cheap = o.Min(c => c.Cost); return Make(Pick(i.BigTarget >= 300 ? o : o.Where(c => c.Cost <= cheap + 100)), $"artillery against an enemy mass worth {i.BigTarget}"); }
        }
        // "each zone should have at least 1 atgm team" (Osama 24 Dec 2026): NeedAt has a bit for each group of this bot whose zone has none of the team's (Commander.NeedsTeam); one the general asked for when there is one
        int part; for (part = 0; part < 4 && !((i.NeedAt >> part & 1) == 1 && i.Age - lastTeam[part] > 20f); part++) { }
        if (AiRules.AtTeamPerZone.On(Plus) && part < 4)
        {
            var b = Asked(TeamCard); if (b == null) { var o = cards.Where(c => TeamCard(c) && Can(c)).ToList(); if (o.Count > 0) b = Make(Pick(Teams(o)), $"no anti-tank team at the zone of group {"ABCD"[part]}"); }
            if (b != null) { b.For = part; b.Sent = true; return b; }
        }
        // Tanks and squads in turn (Osama 24 Dec 2026, 03:33, match g71: "there are not enough tanks in this force composition"). The tank share of 23 Dec worked in g29: 24 tanks, 26 % of the ground money. The rule "squads first" below came
        // in front of it, up to 13 squads a bot, which were never there: 11, 12 and 3 % in g66, g68 and g70. Now a tank comes before the next squad while tanks are under a quarter of the ground army (planes not counted) and
        // each tank, the new one too, has its two squads
        bool fake = AiRules.LightTanksSupport.On(Plus) && Tune.LightIsTank.For(Bot) < 0.5f; float ground = i.Value.Where(x => x.Key != AiRole.Air).Sum(x => x.Value), tanks = ground < 1f ? 0f : (i.Value.GetValueOrDefault(AiRole.Armor) - (fake ? i.LightValue : 0f)) / ground, tankWant = TankShare * Wood(AiRole.Armor);
        bool tankDue = AiRules.TankShare.On(Plus) && !Off("tank_share") && i.Age >= 60f && tanks < tankWant && i.Squads >= 2 * (i.Tanks - (fake ? i.LightTanks : 0) + 1) && cards.Any(c => c.R == AiRole.Armor && !Fake(c) && Can(c));
        // A tank does not go without infantry (Osama 24 Dec 2026, match g60: "the infantry is in the backline this game, it's just tanks pushing up", "there's no infantry screaning for the tanks"): two squads for a tank,
        // before more tanks and before the list; one he asked for when there is one. In g60 fighters and the tank share came first, his 19 squads last: 8 were bought, two of three main groups were tanks only.
        // Match g61 with three for two: 13 squads in the opener and 18 after 4 min, the normal AI had 23 and 27 ("there's like barely any infantry"). So also 7 squads a bot from the start, one more every minute, up to 13
        if (AiRules.SquadShare.On(Plus) && !Off("squad_share") && i.Squads < Math.Max(Tune.SquadsPerTank.For(Bot) * i.Tanks, Math.Min(Tune.SquadsMost.For(Bot), 7 + (int)(i.Age / 60f))) && !tankDue)
        {
            // "it needs to mix infantry more", "it's not varied enough": in g63 17 of our 38 squads were Airborne, this rule took the one with the longest reach every time. Now of ten squads five are riflemen, three anti-tank teams,
            // two scouts or snipers, always the kind this bot has bought least; one the general asked for goes first until the bot has had three of that kind
            if (Asked(c => c.U.Infantry && squadsBought.GetValueOrDefault(c.U.Id) < 3) is { } squad) return squad;
            float had = 1f + footBought.Values.Sum();
            foreach (var (role, _) in new[] { (AiRole.Inf, 0.5f), (AiRole.AT, 0.3f), (AiRole.Recon, 0.2f) }.OrderByDescending(x => x.Item2 - footBought.GetValueOrDefault(x.Item1) / had))
            {
                var o = cards.Where(c => c.R == role && c.U.Infantry && !c.Scout && Can(c) && !Special(c)).ToList(); if (o.Count == 0) continue; int cheap = o.Min(c => c.Cost); o = o.Where(c => c.Cost <= cheap + 70).ToList(); int least = o.Min(c => squadsBought.GetValueOrDefault(c.U.Id));
                return Make(Pick(o.Where(c => squadsBought.GetValueOrDefault(c.U.Id) == least)), $"{i.Squads} squads, {i.Tanks} tanks, {role} is short");
            }
        }
        if (AiRules.Gunships.On(Plus) && i.BigTarget >= 300 && Armoured(i) && i.Age >= 120f && i.Gunships == 0 && i.TeamGunships < 2 && i.Age - lastGunship > 150f)
        {
            var o = cards.Where(c => c.R == AiRole.Heli && !c.Scout && !c.PlusOnly && c.Profile == "anti-armour" && Can(c)).ToList(); if (o.Count > 0) { int cheap = o.Min(c => c.Cost); return Make(Pick(o.Where(c => c.Cost <= cheap + 60)), $"attack helicopter against armour worth {i.BigTarget}"); }
        }
        // Tanks (Osama 23 Dec 2026, match g28: "I think the AI needs more tanks"; DeepSeek had spent 8 % on them, 5 tanks in 9 minutes, ChatGPT 25-29 % and 18-20): under a quarter of the ground army (less in forest) the next
        // purchase is one, whatever the list says; not the light ones under 100 points when the deck has better
        if (AiRules.TankShare.On(Plus) && !Off("tank_share") && (tankDue || i.Value.Values.Sum() >= 700f && tanks < tankWant))
        {
            var o = cards.Where(c => c.R == AiRole.Armor && !Fake(c) && Can(c)).ToList(); if (o.Count > 0 && Tune.TankPick.For(Bot) >= 0.5f) return Make(Pick(Heaviest(o)), $"tanks are {tanks:P0} of the ground army, {tankWant:P0} wanted");
            if (o.Any(c => c.Cost >= 100)) o = o.Where(c => c.Cost >= 100).ToList(); if (o.Count > 0) { int cheap = o.Min(c => c.Cost); return Make(Pick(o.Where(c => c.Cost <= cheap + 100)), $"tanks are {tanks:P0} of the ground army, {tankWant:P0} wanted"); }
        }
        // Everything above is what a bot must have; the general's list is for the money left after it (Osama 23 Dec 2026: "priorities like this go in front of the llm buy list, the llm buy list is a luxury after the required units are bought")
        if (must) return null;
        // the general's list comes after the long-range SAM, the AA helicopter and the scouts (Osama 23 Dec 2026: "what happened to our recon and AA helos on opener?": his list came first and took all the money)
        if (Plus && Asked() is { } wish) return wish;
        // "there are no anti-helo AA, no manpads or SHORAD": a vehicle with the group from 20 s, MANPADS squads at 50 s, 2 1/2 and 5 min, a second vehicle at 9 (Osama 23 Dec: "not seeing enough manpads, there's like 1 for a whole player's worth of army")
        int aa = i.Age >= 540f ? 5 : i.Age >= 300f ? 4 : i.Age >= 150f ? 3 : i.Age >= 50f ? 2 : i.Age >= 20f ? 1 : 0;   // the 2nd, 3rd and 4th are MANPADS squads
        // the 3rd and later ones only while all AA is under a fifth of the army (matches g17, g18: 27-30 % of the money, infantry down to 9 %); the general's wish for AA moves that share between 15 and 30 %
        if (i.FrontAas >= 2 && i.Value.GetValueOrDefault(AiRole.AA) >= 0.20f * Math.Clamp(Lean.GetValueOrDefault(AiRole.AA, 1f), 0.75f, 1.5f) * i.Value.Values.Sum()) aa = 0;
        if (AiRules.FrontAa.On(Plus) && i.FrontAas < aa && i.Age - lastFront > 30f) { var fa = Front(aa); if (fa != null) return fa; }
        // guns only first: cheaper, and enough against anti-radar missiles
        if (i.Spaags < i.LrSams && i.Fighting >= 5 && (!AiRules.SupportAfterOpener.On(Plus) || i.Age >= Opener)) { var sp = Escort(); if (sp != null) return sp; }
        // supply for repairs and the rear: by stock, at most one truck every 45 s
        if (i.RearNeed - i.OnHand > 0f && (!AiRules.SupportAfterOpener.On(Plus) || i.Age >= Opener) && (i.Rear > 0 || i.Fighting >= 6) && i.Age - lastSupply > Tune.TruckEvery.For(Bot)) { var tr = Truck(); if (tr != null) return tr; }
        // enemy artillery seen and no plane up: a bomber with its SEAD cover (vanilla's counter-battery air group), under the bomber rules
        if (!AiRules.PlaneBudget.On(Plus) && i.EnemyArtillery && i.Strikes == 0)
        {
            var s = Sead(i); var cb = s == null ? null : cards.Where(c => c.Strike && !c.Sead && Allowed(c, i) && c.Cost + s.Cost <= max).OrderBy(c => c.Cost).FirstOrDefault();
            if (cb != null) return Make(cb, "counter-battery plane");
        }
        // a strike: a known enemy ground group worth 300 or more and no bomber up, at most one every 100 s. The mix alone never bought one: the first plane is
        // SEAD, the second a fighter, and that is the whole air share (0 bombers in the first two tracked matches, 22 Dec)
        if (!AiRules.PlaneBudget.On(Plus) && i.BigTarget >= 300 && i.Strikes == 0 && i.Age >= NoBombers && i.Age - lastStrike > Tune.StrikeEvery.For(Bot))
        {
            var s = Sead(i); int cover = i.Seads > 0 ? 0 : s?.Cost ?? 9999;
            var st = s == null ? new List<AiCard>() : cards.Where(c => c.R == AiRole.Air && c.Strike && !c.Sead && Allowed(c, i) && c.Cost + cover <= max).ToList();
            var far = st.Where(c => c.Standoff > 0).ToList(); if (far.Count > 0) st = far;   // guided missiles or bombs before rocket planes, which must fly over the target
            var fit = st.Where(c => c.Profile == (Armoured(i) ? "anti-armour" : "area")).ToList(); if (fit.Count > 0) st = fit;
            if (st.Count > 0) { int cheap = st.Min(c => c.Cost); return Make(Pick(st.Where(c => c.Cost <= cheap + 60)), $"strike on an enemy group worth {i.BigTarget}"); }
        }
        return Mixed();
        // the mix: the role furthest under its share among those with something the bot may buy
        Buy Mixed()
        {
        float total = 1f + i.Value.Values.Sum();
        bool Has(AiRole r) => r == AiRole.Ifv ? cards.Any(c => c.R == r && Can(c)) || cards.Any(c => c.R == AiRole.Inf && Can(c) && c.Rides.Any(t => t.Role == AiUnit.IFV)) : cards.Any(c => c.R == r && Can(c) && !Full(c, i));
        foreach (var role in Mix.Keys.Where(Has).OrderByDescending(r => Want(r) - i.Value.GetValueOrDefault(r) / total))
        {
            var o = cards.Where(c => c.R == role && Can(c) && !Special(c) && !Full(c, i)).ToList(); bool ride = false;
            if (role == AiRole.Ifv && o.Count == 0) { o = cards.Where(c => c.R == AiRole.Inf && Can(c) && !Special(c) && c.Rides.Any(t => t.Role == AiUnit.IFV)).ToList(); ride = true; }
            string kind = Armoured(i) ? "anti-armour" : "area";
            if (role == AiRole.AA) kind = "air cover"; else if (role == AiRole.Arty) kind = "area";
            else if (role == AiRole.Heli && i.CoverHelis * 3 < i.Helis + 1 && o.Any(c => c.Cover)) kind = "air cover";
            // the LLM's team: a plane only for something it can go for at once (Osama 23 Dec 2026: "it can not loiter"): bombers above, SEAD with them, a fighter against enemy planes over our side
            if (AiRules.PlaneBudget.On(Plus) && role == AiRole.Air) continue;   // fighters: the team's one, above
            else if (role == AiRole.Air)
            {   // a fighter while there is under one per two bombers, or no bomber may be bought; SEAD when there is none; else a bomber
                var s = Cover(i); if (i.Seads == 0 && s != null && s.Cost <= max && i.Age - lastSead > 150f) return Make(s, "SEAD plane");
                var fighters = o.Where(c => c.Cover && !c.Strike).ToList(); var bombers = o.Where(c => c.Strike && !c.Sead && s != null && c.Cost + s.Cost <= max).ToList();
                if (fighters.Count > 0 && (bombers.Count == 0 || i.Covers * 2 < i.Strikes + 1)) o = fighters;
                else if (bombers.Count > 0) o = bombers.Any(c => c.Profile == kind) ? bombers.Where(c => c.Profile == kind).ToList() : bombers;
                else { o = o.Where(c => !c.Strike && !c.Sead).ToList(); if (o.Count == 0) continue; }
            }
            else { var p = o.Where(c => c.Profile == kind || c.Profile == "protected" || c.Items == null).ToList(); if (p.Count > 0) o = p; }
            // the LLM's team: three of four times a squad that can ride something with an autocannon (Airborne and Special Operations have only trucks and light cars)
            if (AiRules.CannonRides.On(Plus) && role == AiRole.Inf && rng.Next(4) != 0) { var arm = o.Where(c => c.Rides != null && c.Rides.Any(r => AiFacts.Cannon(r.Id).has)).ToList(); if (arm.Count > 0) o = arm; }
            if (role is AiRole.Inf or AiRole.AirAssault) o = StandOff(o); else if (role == AiRole.AT) o = Teams(o); else if (role == AiRole.Recon) o = Cheap(o);
            // LR SAMs are bought by the rule above, not by the mix (a second one at the start would take the AA share)
            if (role == AiRole.AA) { var p = o.Where(c => !c.LrSam).ToList(); if (p.Count > 0) o = Missiles(p); else if (i.LrSams >= want) continue; }
            var pick = Pick(o); if (pick != null) return Make(pick, $"{role} {i.Value.GetValueOrDefault(role) / total:P0} of {Want(role):P0}", ride);
        }
        return null;
        }
    }
    // the next purchase the bot can pay now, or null (saving up)
    internal Buy Decide(In i)
    {
        UsedUp(i); i = Stopgap(i); if (Half > 0f) { Requests.RemoveAll(q => !q.Flight && (q.Count <= 0 || i.Age - q.At > Stands)); i.FrontAas += Requests.Count(q => !q.Flight && Match(q.Name) is { Count: > 0 } l && l.All(c => c.FrontAa && !c.GunAa)); }   // what stands on his list is not bought a second time by the staff
        airUp = i.PlanesUp > 0; Budget(i); if (Locked) i.Money = Math.Max(0f, i.Money - PlaneFund); Fact(i); waits = null;
        if (Orders.Count > 0 && Ordered(i) is { } ordered) return ordered;
        if (FlightAsked(i, out bool saves) is { } together) return Pay(i, together); if (saves) return null; if (Locked && HisPlanes(i) is { } plane) return plane;
        if (Always)
        {
            if (Listed(i, out var mine))
            {   // the staff buys nothing before his list is empty; what it would buy next is still told (staff_wants)
                if (mine == null) { if (Locked && StaffPlanes(i) is { } air) return air; if ((Choose(i, float.MaxValue, sam: true) ?? Choose(i, float.MaxValue, true)) is { Req: null } due) { due.Must = true; if (next == null || next.Why != due.Why) nextSince = i.Age; next = due; } else if (next?.Must == true) next = null; return null; }
                HisBuys++; if (mine.Card.R == AiRole.Air) hisPlaneAt = -999f; Pay(i, mine); if (coverFor != null && mine.Card == coverFor) Answers.Add((i.Age, $"{mine.Card.U.Name.Trim()} needs a SEAD plane in the air: without one it waits {Tune.SeadWait.For(Bot):0} s and flies home")); return mine;
            }
            if (coverFor != null && Cover(i) is { } cover && cover.Cost <= Cash(i, cover)) return Pay(i, Make(cover, $"SEAD cover for {coverFor.U.Name}"));   // his bomber: from all the money, not only the plane fund
        }
        if (Locked && StaffPlanes(i) is { } own) return own;
        if (Off("staff_buys")) { if (Requests.Count == 0) return null; return Requests.Any(q => HisSead(i, q)) && SeadAsked(i) is { } his ? Pay(i, his) : Choose(i, i.Money, his: true) is { } mine && mine.Cost <= i.Money ? Pay(i, mine) : null; }   // only what he asks for
        return Now(i) ?? Idle(i);
    }
    Buy Now(In i)
    {
        if (!Locked && SeadAsked(i) is { } sead) return Pay(i, sead);
        if (!Locked && Half > 0f && Fund(i) && Named(i) is { } plane) return Pay(i, plane);   // his_half: a plane he names is paid from the planes' purse like every plane; his half is for the ground
        if (Locked) { if (Mine(i)) i.Money -= WishFund; }
        else if (Fund(i))
        {
            planeTurn = true; var p = Planes(i, PlaneFund); planeTurn = false;
            if (p != null) { Bought(i, p); hadMoney = i.Money - p.Cost; PlaneFund -= p.Cost; p.Must = true; return p; }
            i.Money -= PlaneFund + WishFund;
        }
        else if (Half > 0f) i.Money -= WishFund;
        float Need(Buy b) => b.Cost + (b.Card.Strike && !b.Card.Sead && i.Seads == 0 ? Sead(i)?.Cost ?? 0 : 0);
        if (next != null && !Allowed(next.Card, i, Meant(next.Req) || AiRules.SamGuard.On(Plus) && Tune.GuardFree.For(Bot) >= 0.5f && next.Why.StartsWith("escort"))) next = null;
        // a request goes before what the bot was saving for, except the long-range SAM and a bomber's cover; one the general took back is dropped
        if (next?.Req != null ? !Requests.Contains(next.Req) || Newest && Helped && Head(i) is { } first_ && first_ != next.Req : next != null && !next.Must && Requests.Count > 0 && Helped && !next.Card.LrSam && coverFor == null) next = null;
        // the LLM's team: a unit the bot must have goes before what it was saving for
        if (AiRules.MustHavesFirst.On(Plus) && next?.Must != true && Choose(i, float.MaxValue, true) is { } first) { first.Must = true; next = first; nextSince = i.Age; }
        if (Free && Mine(i))
        {
            // his_half_lends_sam: bought before and not there any more, and its turn to come again: his list waits for it and it borrows
            bool lends = Half > 0f && Tune.HisLendsSam.For(Bot) >= 0.5f && LrBought > i.LrSams && (next?.Card.LrSam == true || Choose(i, float.MaxValue, sam: true)?.Card.LrSam == true);
            if (!lends && (His > 0f || Half > 0f) && Requests.Count > 0 && Wish(i) is { } mine) return Wished(mine);
            static bool Sam(Buy b) => b != null && (b.Card.LrSam || b.Why.StartsWith("escort")); if (!Sam(next) && Choose(i, float.MaxValue, sam: true) is { } due) { due.Must = true; next = due; nextSince = i.Age; }
            if (Sam(next)) { float lent = Math.Clamp(next.Cost - i.Money, 0f, Half > 0f ? lends && next.Card.LrSam ? WishFund : 0f : WishFund * (1f - His)); if (i.Money + lent >= next.Cost) { WishFund -= lent; i.Money += lent; } }
            else if (Wish(i) is { } h) return Wished(h);
            Buy Wished(Buy h) { float own = Math.Min(WishFund, h.Cost), help = h.Cost - own; WishFund -= own; i.Money -= help; PaidHelp += help; PaidFund += own; if (h.Req == null) PaidGeneral += h.Cost; Got(i, h); hadMoney = i.Money + PlaneFund + WishFund; Bought(i, h); return h; }
        }
        if (next == null) { next = Choose(i, float.MaxValue); nextSince = i.Age; }
        // rule 7: not longer than 45 s for one unit, then the best buy the money covers (a bomber's cover stays due: coverFor)
        // the LLM's team may save 100 s for a big gun, a tank and the long-range SAM; planes have their own budget
        if (next != null && Need(next) > i.Money && i.Age - nextSince > (AiRules.MustHavesFirst.On(Plus) && next.Must && (next.Card.LrSam || next.Card.R == AiRole.Armor || next.Card.R == AiRole.Arty && !next.Card.Mortar) ? 100f : SaveFor))
        { for (int k = 0; k < 8; k++) { var alt = Choose(i, i.Money); if (alt == null) break; if (Need(alt) <= i.Money) { next = alt; nextSince = i.Age; break; } } }
        if (next == null || Need(next) > i.Money) return null;
        var b = next; next = null; Got(i, b); hadMoney = i.Money + (Fund(i) || Locked ? PlaneFund : 0f) + (Mine(i) ? WishFund : 0f) - b.Cost; Bought(i, b); return b;
    }
    // a purchase from the general's list
    void Got(In i, Buy b)
    {
        var c = b.Card; if (b.Req != null) { if (i.Age < 10f && b.Ride != null && AiFacts.Fast(b.Ride.Id)) fastFirst++; b.Req.Count -= b.Got; if (Half > 0f && !Always) paid.Add((i.Age, Key(b.Req), b.Got)); if (Always) { paid.Add((i.Age, Key(b.Req), b.Got)); turns[Key(b.Req)] = turns.GetValueOrDefault(Key(b.Req)) + 1; } Answers.Add((i.Age, $"{b.Got} {c.U.Name}{(b.Ride != null ? " in " + b.Ride.Name : "")} bought for {"ABCD"[b.For]}")); if (b.Req.Count <= 0) Requests.Remove(b.Req); }
    }
    // the first truck, the first short-range AA for a group and the first escort of a long-range SAM: at which second of the battle, and from the general's list or by the staff (Virgil, V199: his_buys_first goes from 0.5 to 1 when they are on his list). An AA
    // vehicle he asks for counts as the escort while a long-range SAM has none, as the Commander uses it
    internal readonly Dictionary<string, (int at, bool his)> Firsts = new();
    void Bought(In i, Buy b)
    {
        var c = b.Card; string first = c.R == AiRole.Supply ? "truck" : c.R != AiRole.AA || c.LrSam ? "" : b.Why?.StartsWith("escort of") == true || b.Req != null && c.Spaag && i.Spaags < i.LrSams ? "sam_escort" : b.FrontAa || b.Req != null ? "group_aa" : ""; if (first != "") Firsts.TryAdd(first, ((int)i.Age, b.Req != null)); if (i.Age >= 60f) { if (c.R == AiRole.Air) PaidPlanes += b.Cost; PaidAll += b.Cost; if (b.Req != null) PaidGeneral += b.Cost; }
        if (i.Age < NoArtillery && c.R == AiRole.Arty) EarlyMortars++; if (c.Mortar) lastMortar = i.Age;
        if (i.Age < SeadCapTime && c.Sead) EarlySeads++; if (c.Fighter) { fighterBought = true; lastFighter = i.Age; }
        if (AiRules.AtTeamPerZone.On(Plus) && b.Sent) lastTeam[b.For] = i.Age; if (c.U.Infantry) foreach (var q in b.Extra.Append(c)) { squadsBought[q.U.Id] = squadsBought.GetValueOrDefault(q.U.Id) + 1; footBought[q.R] = footBought.GetValueOrDefault(q.R) + 1; }
        if (Plus && !b.Sent && b.Req == null && Weak > 0 && !b.Scout && c.R is (AiRole.Armor or AiRole.Ifv or AiRole.Inf or AiRole.AT)) b.For = Weak;
        if (c.LrSam) LrBought++; if (b.Scout) lastScout = i.Age; if (b.Scout && c.U.Type == 8 && b.Req == null) ScoutHelis++; if (b.FrontAa) lastFront = i.Age; if (c.AaHeli) lastAaHeli = i.Age; if (c.R == AiRole.Arty && !c.Mortar) lastGun = i.Age; if (c.R == AiRole.Heli && !c.AaHeli && !b.Scout) lastGunship = i.Age;
        if (c.R == AiRole.Supply) { lastSupply = i.Age; if (i.Age < SupplyCapTime) EarlySupplyKg += b.SupplyKg; }
        if (c.Sead) { coverFor = null; lastSead = i.Age; } else if (c.Strike && c.R == AiRole.Air) { lastStrike = i.Age; strikes++; if (MateLeads(i)) BehindMate++; coverFor = i.Seads > 0 || i.MateSead ? null : c; SeadAsk = i.Seads == 0 && i.MateSead && !MateLeads(i); }
    }
}
