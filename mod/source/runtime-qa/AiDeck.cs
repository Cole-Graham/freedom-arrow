// FA Commander: decks and loadouts of the bots, without any game type, so tools/ai-sim runs the same code on the deck (Lateralus 22 Dec 2026:
// "I want you to go through everything I ever told you to do for our custom AI and make sure it actually works"). Moved out of Commander.cs;
// Commander.cs gives it the units of the game's database, tools/ai-sim the units of the built package.
namespace FreedomArrow;

internal enum AiRole { Armor, Ifv, Inf, AT, AA, Arty, Recon, Transport, Heli, Air, AirAssault, Supply, Other }
// game numbers: UnitType Infantry 2, Vehicle 4, Helicopter 8, Aircraft 16; UnitRole below
internal sealed class AiUnit
{
    public int Id, Cost, OriginalCost, Type, Role, Category, Seats, Country; public float Stealth = 1f; public string Name = ""; public bool Shown, IsMod, StaticRadar;
    public bool Infantry => Type == 2; public bool Vehicle => Type == 4;
    public const int IFV = 10, Tank = 11, APC = 12, LSV = 13, CargoTruck = 14, LRSAM = 15, SRSAM = 16, ReconInf = 32, Snipers = 33, AAInf = 34, ATGMInf = 35,
        ReconHeli = 70, MultiRoleHeli = 71, AttackHeli = 73, MLRS = 130, Mortar = 131, LAM = 132, Artillery = 133, AssaultPlane = 160, Bomber = 161, MultiRolePlane = 164;
}
internal interface IAiDb { IEnumerable<AiUnit> Spec(int spec); IEnumerable<AiUnit> Country(int country); AiUnit Get(int id); }
// T: the vehicle or helicopter that carries the squad (air assaults: set in the deck; ground squads: chosen at the purchase from Rides).
// Strike = the plane carries something to attack ground units with (bombs, rockets, missiles; not anti-radar missiles alone).
internal sealed class AiCard
{
    public AiUnit U, T; public AiRole R; public int Cost, Swap, Spec, SeadCount, FinalRole, Standoff;   // Standoff: guided ground missiles and bombs of a plane's loadout
    public bool StaticRadar, Sead, Strike, Cover, Ground, AirMix;
    // AirMissiles: guided rounds against aircraft on a helicopter. The "air cover" loadout counts rounds, so a gun pod always beat the missiles (Osama 22 Dec 2026:
    // "how come the AI never really opens with AA helos?"; 2 of 25 helicopters had any). "air missiles" is a card of its own, for the LLM's team only (PlusOnly)
    public int AirMissiles; public bool Tanks; public float Burn; public int Lgb, Agm; public float Bomb; public bool PlusOnly => Profile is "air missiles" or "guided bombs" || Tanks || Far;   // Tanks: a fighter with drop tanks; Burn: seconds of fuel with the afterburner on
    public bool AaHeli => R == AiRole.Heli && AirMissiles >= 2;
    public bool Engineer => AiClass.Engineers.Contains(U.Id);   // a specialist squad, not a rifle squad (AiClass.Engineers)
    public bool WeaponTeam => U.Infantry && R is AiRole.Inf or AiRole.AirAssault && AiClass.Of(U) == "weapon team";   // a machine gun or grenade launcher team of 4 men and fewer
    public bool Aps;   // an active protection system: the unit's own or an option of this loadout
    public bool LightTank => R == AiRole.Armor && AiClass.Light(U);
    public float AtRange, SoftRange, SeadRange, Punch;   // squads: anti-tank and anti-infantry range; planes: anti-radar missile range (table units)
    public string Profile = "", Loadout = ""; public List<(int mod, int opt)> Items; public List<AiUnit> Rides;
    public List<(int mod, int opt)> RideItems; public int RideExtra;   // a deck the player chose for the bot: its transport's own loadout and what that adds to the transport's price
    public int UnitId => Swap > 0 ? Swap : U.Id;
    // what the game really makes: a unit swap can change the role (2S4 Tulpan mortar -> 2S5 Giatsint artillery)
    // the recon tab's vehicles and helicopters: cheap eyes in front of the group. Short-range AA that can follow it: MANPADS squads and mobile SHORAD
    public bool Scout => (U.Vehicle || U.Type == 8) && U.Category == 0 && R is not (AiRole.AA or AiRole.Arty or AiRole.Supply); public bool FrontAa => R == AiRole.AA && !LrSam && !StaticRadar;
    // The opening fighter (Osama 28 Dec 2026, 15:05: "in the opener deep seek needs to buy higher quality planes, stealth with long range JATMs or super long range"). In 231 openers of 77 matches it was the cheapest fighter of
    // the deck: 178 F-16s, 7 dear ones, never a missile over 8 km, because the loadout with the most rounds won (4 AMRAAM before 2 JATM). Far: a loadout of its own with the longest reach on every pylon. AirReach: its longest
    // missile (table units: AIM-260, AIM-174, R-37, PL-17, PL-21 5,500; PL-15, PL-16 4,500; AMRAAM, R-77-1 4,000), AirFar: how many of 4,500 and more
    internal const float FarAam = 4500f, TopAam = 5000f; public bool Far; public int AirFar; public float AirReach; public bool Stealthy => U.Stealth is > 0f and <= 0.7f;
    public bool Fighter => Asf || Far;
    // 4 stealth with missiles of 10 km and more on the card, 3 stealth with 9 km, 2 any fighter with 10 km and more, 1 stealth with less, 0 the others. No drones: a stealth plane under 200 points without its load is one
    internal int OpenRank => R != AiRole.Air || !Cover || Strike || Sead || U.Cost < 200 && Stealthy || AirMissiles < 4 ? 0 : AirFar >= 2 && AirReach >= TopAam ? Stealthy ? 4 : 2 : Stealthy ? AirFar >= 2 ? 3 : 1 : 0;
    public bool Asf => R == AiRole.Air && !Far && Cover && !Strike && !Sead && AirMissiles >= 6;   // a real fighter: the X-47B and XQ-58A drones carry 4 and were always the cheapest
    public bool LrSam => R == AiRole.AA && FinalRole == AiUnit.LRSAM;
    public bool Mortar => R == AiRole.Arty && FinalRole == AiUnit.Mortar;
    // the Lynx family of China (Osama 2 Jan 2027, 00:06: "Lynx SPAAG doesn't count as anti helo requirements, same for lynx mlrs doesn't count for artillery, lynx family is generally a stop gap not a full solution, he can buy them but it just
    // doesn't fulfill his requirements"). By the start of the name: the German KF41 Lynx and the British Lynx helicopter are not meant. On the server: lynx_stopgap (arty.py) and spaag_no_aa (bridge.py)
    public bool Lynx => IsLynx(U.Name); public static bool IsLynx(string name) => name?.Trim().StartsWith("PLA Lynx ", System.StringComparison.Ordinal) == true;
    // Lateralus 23 Dec 2026: "SHORAD units that only have guns are extremely suboptimal for use on the front line. It should try to buy SHORAD units that have missiles or a mix of guns and missiles"; "SHORAD units that only
    // have a gun (C-RAM, PIVADS, etc.) are more optimal for defending LR-SAM from SEAD missiles, because they are less expensive"
    public bool GunAa => FrontAa && !U.Infantry && AirMissiles == 0 && !AiFacts.AirMissile(UnitId);
    public bool Spaag => R == AiRole.AA && !LrSam && AiFacts.Spaag(UnitId);
}

internal static class AiDeck
{
    internal static AiRole RoleOf(AiUnit u)
    {
        if (u.Type == 2) return u.Role switch { AiUnit.ATGMInf => AiRole.AT, AiUnit.AAInf => AiRole.AA, AiUnit.ReconInf or AiUnit.Snipers => AiRole.Recon, _ => AiRole.Inf };
        // armed air only: no heavy-transport helicopters, transport planes, strategic bombers or drones
        if (u.Type == 8) return u.Role is AiUnit.AttackHeli or AiUnit.MultiRoleHeli or AiUnit.ReconHeli ? AiRole.Heli : AiRole.Other;
        if (u.Type == 16) return u.Role is AiUnit.AssaultPlane or AiUnit.Bomber or AiUnit.MultiRolePlane ? AiRole.Air : AiRole.Other;
        if (u.Type != 4) return AiRole.Other;
        return u.Role switch
        {
            AiUnit.Tank => AiRole.Armor, AiUnit.IFV => AiRole.Ifv, AiUnit.APC => AiRole.Transport, AiUnit.LSV => u.Seats >= 4 ? AiRole.Transport : AiRole.AT,
            AiUnit.LRSAM or AiUnit.SRSAM => AiRole.AA, AiUnit.MLRS or AiUnit.Mortar or AiUnit.Artillery or AiUnit.LAM => AiRole.Arty,
            // supply = cargo vehicles only (Lateralus 19 Dec: "they should be using cargo vehicles and multi-purpose cargo vehicles")
            AiUnit.CargoTruck => AiFacts.Lift(u.Id) > 0f ? AiRole.Supply : AiRole.Other, _ => AiRole.Other
        };
    }
    // Units no bot buys, on Osama's word: neither the general nor the normal AI gets a card of them, so the staff cannot propose them and the general's list does not show them.
    //  - M1150 Assault Breacher 457 (25 Dec 2026: "assault breacher honestly sucks as a unit, so don't buy it"; "the ai is banned from buying the breacher tanks, that's not a good unit"). The game has it in the tank
    //    role, so it was a "heavy tank" for 185 beside the M1A2 Abrams for 190 and the staff proposed it when tanks were short: 11 bought in three matches (g124 to g126). It has no cannon: line charges, a grenade launcher, a machine gun
    internal static readonly HashSet<int> NeverBought = new() { 457 };
    static bool Usable(AiUnit u) => u != null && u.Shown && !u.IsMod && u.Cost > 0 && !NeverBought.Contains(u.Id);
    // Card price of what the bot spawns: the unit's own cost (OriginalCost when set, as on FA China rows) plus its default options.
    internal static int Price(AiUnit u) => (u.OriginalCost > 0 ? u.OriginalCost : u.Cost) + AiFacts.DefaultOptionCost(u.Id);
    internal static int Men(AiUnit u) => Math.Max(1, AiFacts.SquadSize(u.Id));
    internal static int Men(AiCard c) => Math.Max(1, AiFacts.SquadSize(c.UnitId));   // a unit swap can change the squad's size (Ognemetchiki RPO-A)

    // Specs still in development never go into a bot deck (Lateralus 17 Dec).
    static readonly HashSet<int> DevSpecs = new() { 22, 23, 24, 25, 26, 27, 28, 60, 80, 110, 111, 112, 113, 114 };
    internal static bool InDevelopment(int id, string name) => DevSpecs.Contains(id) || name.Contains("ROC") || name.Contains("Test") || name.Contains("Preview");
    // FA China bot profiles: pairs of live PLA specs (17 Air Force, 18 Heavy CAB, 19 Rocket/Reservist, 20 PLAN Naval/Special Forces, 21 Medium CAB, 70 Light CAB)
    internal static readonly List<(string name, int a, int b)> ChinaProfiles = new()
    {
        ("CN Heavy CAB", 18, 19), ("CN Medium CAB", 21, 18), ("CN Light CAB", 70, 20), ("CN Air Assault", 17, 21),
        ("CN Armored Air", 18, 17), ("CN Marines", 20, 21), ("CN Rocket Force", 19, 21), ("CN Light Air", 70, 17),
    };
    static bool HasLrSam(IAiDb db, int spec) => db.Spec(spec).Any(u => Usable(u) && u.Type == 4 && u.Role == AiUnit.LRSAM);
    // The two specs of a bot: a bot profile (vanilla's for Russia / USA: one spec, FA's for China: a pair) and, for a single-spec profile, one more
    // live spec. Lateralus 22 Dec 2026: "every bot should start with at least one long-range SAM aa": when neither spec has a long-range SAM
    // (Airborne + SOF, PLA Light + Air Force), the second spec is replaced by a random live one that has.
    // armour: how many times as often a profile or a second spec with the country's heavy tanks is drawn, for the general's team (Osama 27 Dec 2026, 22:33, after his match: "the AI should pick armored decks more often....I don't see a lot of heavy
    // tanks"; Virgil: 3 times). A constant: the decks are picked before the first question goes to the server. The specs with the most heavy tanks of each country: USA Armored Brigade (7), Russia Guard Tank Brigade (6), China Armored Force (4)
    internal const int ArmourWeight = 3; internal static readonly HashSet<int> ArmourSpecs = new() { 4, 8, 18 };
    internal static List<int> PickSpecs(IAiDb db, List<int> live, List<(string name, int a, int b)> profiles, System.Random rng, out string profile, int armour = 1)
    {
        IEnumerable<T> Often<T>(T x, params int[] specs) => Enumerable.Repeat(x, specs.Any(ArmourSpecs.Contains) ? armour : 1);
        profile = "two random live specs"; var pick = live.OrderBy(_ => rng.Next()).Take(2).ToList();
        var ok = profiles.Where(p => live.Contains(p.a) && (p.b == 0 || live.Contains(p.b))).SelectMany(p => Often(p, p.a, p.b)).ToList();
        if (ok.Count > 0)
        {
            var p = ok[rng.Next(ok.Count)]; profile = p.name; pick = new List<int> { p.a };
            if (p.b != 0) pick.Add(p.b); else { var rest = live.Where(s => s != p.a).SelectMany(s => Often(s, s)).ToList(); if (rest.Count > 0) pick.Add(rest[rng.Next(rest.Count)]); }
        }
        if (pick.Count > 0 && !pick.Any(s => HasLrSam(db, s)))
        {
            var lr = live.Where(s => s != pick[0] && HasLrSam(db, s)).SelectMany(s => Often(s, s)).ToList();
            if (lr.Count > 0) { int to = lr[rng.Next(lr.Count)]; if (pick.Count > 1) pick[1] = to; else pick.Add(to); profile += $", second spec {to} for its long-range SAM"; }
        }
        return pick;
    }

    // The LLM's team: "every deck should have 2000lb bombs if it can get them, and mavericks for its plane tab" (Osama 24 Dec 2026). When the two specs have no plane with them, the second one is replaced by one that has, and a long-range SAM too
    internal const float BigBomb = 50f; internal static bool Heavy(AiCard c) => c.R == AiRole.Air && c.Strike && !c.Sead && c.Lgb >= 2 && c.Bomb >= BigBomb && !c.U.Name.Contains("A-10"); internal static bool Missiles(AiCard c) => c.R == AiRole.Air && c.Strike && !c.Sead && c.Agm >= 2 && c.Cost >= 280 && !c.U.Name.Contains("A-10");
    internal static List<int> WithBombs(IAiDb db, List<int> live, List<int> pick, int country, System.Random rng, ref string profile)
    {
        if (pick.Count == 0) return pick;
        (int score, bool lr) Rate(List<int> l) { var cs = Build(db, l, country, true, out _); return ((cs.Any(Heavy) ? 2 : 0) + (cs.Any(Missiles) ? 1 : 0), l.Any(s => HasLrSam(db, s))); }
        int now = Rate(pick).score; if (now == 3) return pick; pick = pick.OrderBy(s => ArmourSpecs.Contains(s) ? 0 : 1).ToList();   // the spec with the heavy tanks is not the one that is replaced
        var other = live.Where(s => !pick.Contains(s)).OrderBy(_ => rng.Next()).Select(s => (s, r: Rate(new List<int> { pick[0], s }))).Where(x => x.r.lr && x.r.score > now).OrderByDescending(x => x.r.score).ToList();
        if (other.Count == 0) return pick; profile += $", second spec {other[0].s} for its bombs and missiles"; return new List<int> { pick[0], other[0].s };
    }

    internal static List<AiCard> Build(IAiDb db, List<int> specs, int country, bool planes, out string log)
    {
        var cards = new List<AiCard>(); var seen = new HashSet<int>();
        foreach (var s in specs)
            foreach (var u in db.Spec(s))
            {
                if (!Usable(u) || !seen.Add(u.Id)) continue;
                var r = RoleOf(u); if (r == AiRole.Other || (r == AiRole.Air && !planes)) continue;
                var vs = AiFacts.Ready ? Variants(u, r) : new List<AiCard>();
                if (vs.Count == 0)
                {   // default loadout
                    bool sead = r == AiRole.Air && AiFacts.Sead(u.Id), ground = r == AiRole.Air && AiFacts.GroundOrdnance(u.Id);
                    vs.Add(new AiCard { U = u, R = r, Cost = Price(u), Sead = sead, SeadCount = sead ? 1 : 0, Strike = r == AiRole.Air && !sead && (ground || AiFacts.StrongGun(u.Id)), AirMix = AiFacts.AirWeapons(u.Id) });
                }
                foreach (var v in vs) { v.StaticRadar = u.StaticRadar; v.Aps |= AiFacts.Aps(v.UnitId); v.Spec = s; v.FinalRole = v.Swap > 0 ? db.Get(v.Swap)?.Role ?? u.Role : u.Role; Ranges(v); }
                cards.AddRange(vs);
            }
        // Transports (Lateralus 19 Dec: "decks are made to always have transports with enough seats"): the vehicles the game offers the squad in its
        // spec (TransportAvailabilities) that seat all its men; else the deck's, else its country's cheapest vehicle that does. Squads never go on foot.
        var carriers = cards.Where(c => c.U.Vehicle && c.U.Seats > 0).Select(c => c.U).Distinct().OrderBy(Price).ToList(); List<AiUnit> all = null; int fromSpec = 0, fromDeck = 0, fromCountry = 0, none = 0;
        foreach (var c in cards.Where(c => c.U.Infantry))
        {
            int need = Men(c);
            c.Rides = AiFacts.Transports(c.Spec, c.U.Id).Select(db.Get).Where(t => t != null && t.Vehicle && t.Seats >= need).GroupBy(t => t.Id).Select(g => g.First()).OrderBy(Price).ToList();
            if (c.Rides.Count > 0) { fromSpec++; continue; }
            var t = carriers.FirstOrDefault(x => x.Seats >= need); if (t != null) fromDeck++;
            else { all ??= db.Country(country).Where(x => Usable(x) && x.Vehicle && x.Seats > 0).OrderBy(Price).ToList(); t = all.FirstOrDefault(x => x.Seats >= need); if (t != null) fromCountry++; else none++; }
            if (t != null) c.Rides.Add(t);
        }
        cards.RemoveAll(c => c.U.Infantry && c.Rides.Count == 0);
        // air assault (vanilla Skirmish loop): line infantry in the cheapest helicopter of the deck with enough seats
        var helis = specs.SelectMany(db.Spec).Where(u => Usable(u) && u.Type == 8 && u.Seats > 0).GroupBy(u => u.Id).Select(g => g.First()).OrderBy(Price).ToList();
        foreach (var c in cards.Where(c => c.R == AiRole.Inf).GroupBy(c => c.U.Id).Select(g => g.First()).ToList())
        {
            var h = helis.FirstOrDefault(x => x.Seats >= Men(c.U)); if (h == null) continue;
            cards.Add(new AiCard { U = c.U, R = AiRole.AirAssault, T = h, Cost = Price(c.U) + Price(h), FinalRole = c.U.Role });
        }
        log = $"plane loadouts {cards.Count(c => c.Sead)} SEAD ({cards.Count(c => c.SeadCount >= 4)} with 4+ missiles) / {cards.Count(c => c.Strike)} ground attack / {cards.Count(c => c.Cover && c.R == AiRole.Air)} air cover; helicopter loadouts {cards.Count(c => c.R == AiRole.Heli)}; {cards.Count(c => c.LrSam)} LR SAM, {cards.Count(c => c.Spaag)} intercept SPAAG, {cards.Count(c => c.Mortar)} mortar, {cards.Count(c => c.R == AiRole.Arty && !c.Mortar)} other artillery, {cards.Count(c => c.R == AiRole.Supply)} supply; squads: transports from the spec {fromSpec}, the deck {fromDeck}, the country {fromCountry}, none {none} (dropped); with an IFV ride {cards.Count(c => c.Rides != null && c.Rides.Any(r => r.Role == AiUnit.IFV))}{(AiFacts.Ready ? "" : "; unit facts off: default loadouts only")}";
        return cards;
    }

    // A deck a player chose for the bot (Osama 31 Dec 2026, 08:21: "I want the players to be able to choose their own decks for the AI if they want"): its cards with its loadouts and transports, nothing else. How many of a card the
    // bot may bring stays as for every bot (CommanderLimits.cs). Units no bot can play (transport planes, drones, unarmed vehicles) are left out and named in the log.
    internal sealed class DeckCard { public int Unit, Ride; public List<int> Opts = new(), RideOpts = new(); }
    internal static List<AiCard> FromDeck(IAiDb db, IEnumerable<DeckCard> deck, List<int> specs, out string log)
    {
        var cards = new List<AiCard>(); var seen = new HashSet<string>(); var left = new List<string>();
        foreach (var d in deck)
        {
            var u = db.Get(d.Unit); var r = u == null ? AiRole.Other : RoleOf(u); if (r == AiRole.Other) { left.Add(u?.Name.Trim() ?? "#" + d.Unit); continue; }
            // a pasted code can name any row of the database: only cards of the deck's two specs that a player can have, and none for nothing (1.0.1 review, Lateralus 1 Jan 2027: a dev-only unit has no model in a release, a unit for 0 points is bought without end)
            if (!u.Shown || u.Cost <= 0 || AiFacts.DeckLimit(specs.ToArray(), u.Id) <= 0) { left.Add(u.Name.Trim() + " (not in these specs)"); continue; }
            if (!seen.Add($"{d.Unit}:{string.Join(",", d.Opts)}:{d.Ride}:{string.Join(",", d.RideOpts)}")) continue;
            var c = Chosen(u, r, d.Opts); c.StaticRadar = u.StaticRadar; c.Aps |= AiFacts.Aps(c.UnitId); c.Spec = specs.FirstOrDefault(s => AiFacts.DeckLimit(new[] { s }, u.Id) > 0); c.FinalRole = c.Swap > 0 ? db.Get(c.Swap)?.Role ?? u.Role : u.Role; Ranges(c);
            if (u.Infantry)
            {
                int need = Men(c); var ride = d.Ride > 0 ? db.Get(d.Ride) : null; if (ride != null && (ride.Seats < need || !specs.Any(s => AiFacts.Transports(s, u.Id).Contains(ride.Id)))) ride = null;   // only a transport the game offers the squad
                if (ride?.Type == 8) { c.R = AiRole.AirAssault; c.T = ride; c.Cost += Price(ride); }
                else if (ride?.Vehicle == true) { var own = Chosen(ride, AiRole.Transport, d.RideOpts); c.Rides = new() { ride }; c.RideItems = own.Items; c.RideExtra = Math.Max(0, own.Cost - Price(ride)); }
                else   // no transport in the deck: the cheapest one the game offers the squad, a bot's squads never walk
                {
                    c.Rides = specs.SelectMany(s => AiFacts.Transports(s, u.Id)).Distinct().Select(db.Get).Where(t => t != null && t.Vehicle && t.Seats >= need).OrderBy(Price).ToList();
                    if (c.Rides.Count == 0) { left.Add(u.Name.Trim() + " (no transport)"); continue; }
                }
            }
            cards.Add(c);
        }
        log = $"{cards.Count} cards of the player's deck: {string.Join(", ", cards.GroupBy(c => c.R).Select(g => $"{g.Count()} {g.Key}"))}{(left.Count > 0 ? "; left out: " + string.Join(", ", left) : "")}";
        return cards;
    }
    // one unit with exactly these options, the slots without one at their default
    static AiCard Chosen(AiUnit u, AiRole role, List<int> picks)
    {
        bool plane = role == AiRole.Air, air = plane || role == AiRole.Heli; var c = new AiCard { U = u, R = role, Cost = Price(u), Items = new(), Burn = AiFacts.UnitBurn(u.Id), Ground = AiFacts.FixedGround(u.Id) }; var names = new List<string>(); int attack = 0, sead = 0, rounds = 0; float bestBomb = 0f, armour = 0f, area = 0f;
        foreach (var sl in AiFacts.Slots(u.Id))
        {
            var def = sl.Options.FirstOrDefault(o => o.Default) ?? sl.Options.FirstOrDefault(); if (def == null) continue; var o = sl.Options.FirstOrDefault(x => picks.Contains(x.Id)) ?? def;
            c.Items.Add((sl.Mod, o.Id)); c.Cost += o.Cost - (sl.Options.FirstOrDefault(x => x.Default)?.Cost ?? 0); if (o != def || sl.Type == 3) names.Add(o.Name); if (o.Replace > 0 && o.Replace != u.Id) c.Swap = o.Replace;
            c.Aps |= o.Aps; if (AiFacts.OptBurn(o.Id) > 0f) c.Burn = AiFacts.OptBurn(o.Id); c.Punch += Math.Max(o.Area, o.AntiArmour); armour += o.AntiArmour; area += o.Area; sead += o.Sead; c.SeadRange = Math.Max(c.SeadRange, o.SeadRange); c.Ground |= o.Ground > 0; c.AirMix |= o.AirLong > 0;
            c.AirReach = Math.Max(c.AirReach, o.AirTop); c.AirFar += o.AirFar; attack += o.Attack; rounds += o.Air; c.AirMissiles += o.AirGuided; c.Standoff += o.Standoff; if ((o.Kinds & 13) == 1) c.Agm += o.Standoff;
            if ((o.Kinds & 13) == 8 && o.Bomb > 0f) { if (o.Bomb > bestBomb) { bestBomb = o.Bomb; c.Lgb = 0; } if (o.Bomb == bestBomb) c.Lgb += o.Standoff; }
        }
        c.Bomb = bestBomb; c.Loadout = string.Join(" + ", names); if (c.Items.Count == 0) c.Items = null;
        c.Sead = plane && (sead > 0 || AiFacts.Sead(u.Id)); c.SeadCount = c.Sead ? Math.Max(1, sead) : 0; c.Strike = plane && (attack > 0 || !c.Sead && !c.AirMix && (c.Ground || AiFacts.StrongGun(u.Id)));
        c.Cover = air && !c.Sead && attack == 0 && (plane ? c.AirMix : rounds > 0); c.Profile = c.Sead ? "SEAD" : c.Cover ? "air cover" : area > 0f && armour <= 0f ? "area" : armour > 0f ? "anti-armour" : "protected";
        if (!air) c.Profile = "protected"; return c;
    }

    // a squad with a 450+ anti-tank weapon is an anti-tank team whatever the card says: SPG-9 teams and guided-missile riflemen are "infantry" there
    // (Lateralus 22 Dec: "they should perform well with recoilless rifle teams like russian SPG-9 teams")
    static void Ranges(AiCard v)
    {
        if (v.U.Infantry) { v.AtRange = AiFacts.AtRange(v.UnitId); v.SoftRange = AiFacts.SoftRange(v.UnitId); if (v.R == AiRole.Inf && v.AtRange >= 450f) v.R = AiRole.AT; }
        else if (v.Sead && v.SeadRange <= 0f) v.SeadRange = AiFacts.SeadRange(v.U.Id);
    }

    // Loadouts (Lateralus 19 Dec: "go for phase 1 ... yes the bots can use the unit-swap variants", then phases 2 and 3). Each deck unit becomes one
    // card per profile it can field: planes SEAD / anti-armour / area / air cover, helicopters anti-armour / area / air cover, ground units
    // anti-armour / area, AA air cover, artillery area. Per weapon slot the option with the most of that kind (every mount counted, cheaper on a
    // tie). Slots with none of it: planes and helicopters take long-range, else short-range air-to-air missiles, ground units their default.
    // Ground units also take their heaviest armour and an APS option. Price = the Arsenal total. Identical loadouts merge.
    // 22 Dec 2026: SEAD and air cover loadouts take no bombs, rockets or other ground ordnance in their free slots when the slot offers a way
    // round it, so they are not bombers by accident (dev.34: a Su-25SM "SEAD" loadout with 4 rocket pods).
    static readonly Dictionary<AiRole, string[]> Profiles = new()
    {
        [AiRole.Air] = new[] { "SEAD", "anti-armour", "area", "air cover" }, [AiRole.Heli] = new[] { "anti-armour", "area", "air cover", "air missiles" },
        [AiRole.AA] = new[] { "air cover" }, [AiRole.Arty] = new[] { "area" }, [AiRole.Armor] = new[] { "anti-armour", "area" }, [AiRole.Ifv] = new[] { "anti-armour", "area" },
        [AiRole.AT] = new[] { "anti-armour", "area" }, [AiRole.Recon] = new[] { "anti-armour", "area" }, [AiRole.Inf] = new[] { "anti-armour", "area" },
    };
    static List<AiCard> Variants(AiUnit u, AiRole role)
    {
        var list = new List<AiCard>(); var seen = new HashSet<string>(); var slots = AiFacts.Slots(u.Id);
        if (slots.Count == 0 || !Profiles.TryGetValue(role, out var profiles)) return list;
        if (AiFacts.SquadSize(u.Id) > 0) return SquadVariants(u, role, profiles, slots);
        bool air = role is AiRole.Air or AiRole.Heli;
        var swaps = new List<(AiFacts.Slot slot, AiFacts.Opt opt)> { (null, null) };
        foreach (var sl in slots) foreach (var o in sl.Options) if (o.Replace > 0 && o.Replace != u.Id) swaps.Add((sl, o));
        foreach (var (swapSlot, swap) in swaps)
            foreach (var profile0 in profiles.Concat(!air ? new[] { "protected" } : role == AiRole.Air ? new[] { "air cover, tanks", "guided bombs", "air cover, far" } : Array.Empty<string>()))
            {
                // the LLM's team: air cover with drop tanks where the plane has them (Osama 24 Dec 2026: "the AI is evaccing ASF's even though they're not red on fuel yet"): 60 s of fuel with the afterburner on are gone when it is at the front
                bool tanks = profile0 == "air cover, tanks", longest = profile0 == "air cover, far"; string profile = tanks || longest ? "air cover" : profile0; if (tanks && !slots.Any(s => s != swapSlot && s.Options.Any(o => AiFacts.OptBurn(o.Id) >= 120f))) continue; float fuel = AiFacts.UnitBurn(u.Id);
                if (profile == "air cover" && role == AiRole.Air && u.Role != AiUnit.MultiRolePlane) continue;   // no A-10 or Su-25 on air cover
                // air cover on planes: long-range air-to-air missiles (5 km+ on the card) count first, and a loadout with none is not a fighter
                float Score(AiFacts.Opt o) => profile switch { "SEAD" => o.Sead, "anti-armour" => o.AntiArmour, "area" => o.Area, "guided bombs" => o.Bomb * 100000f + o.Area, "air cover" => longest ? o.AirTop * 1000f + o.AirFar * 10f + o.Air : role == AiRole.Air ? o.AirLong * 100f + o.Air : o.Air, "air missiles" => o.AirGuided, _ => 0f };
                // One kind of ground weapon on a plane (Osama 23 Dec 2026: "there are atgm planes with bombs but instead of strafing tanks its dropping bombs, there almost never a reason to mix ground attack loadouts"):
                // each pylon took its own best, so the AV-8B had Mk 82 with its Mavericks, the A-10 Hydras or Mk 82, the F-16C and F-15E cluster bombs. The kind with the most value over all pylons; the others carry
                // air-to-air missiles or nothing
                int kind = 0; bool Has(AiFacts.Opt o, int k) => (o.Kinds & k) != 0; bool Pure(AiFacts.Opt o, int k) => o.Kinds == k;
                if (role == AiRole.Air && profile is "anti-armour" or "area")
                {
                    float top = 0f; foreach (int k in new[] { 1, 8, 4, 2 })
                    { float v = slots.Where(sl => sl != swapSlot && sl.Type == 3).Sum(sl => sl.Options.Where(o => o.Replace == 0 && Has(o, k) && (o.Kinds & 16) == 0).Select(Score).DefaultIfEmpty(0f).Max()); if (v > top) { top = v; kind = k; } if (k == 1 && v > 0f && profile == "anti-armour") break; }   // against armour guided missiles whenever it has them
                }
                // the LLM's team: guided bombs on every pylon that takes them (Osama 24 Dec 2026: "LGB's are one of the best types of strike planes, so it's important that the AI uses it a lot, not to mention against tanks"). By blast a rack of
                // Mk 82 always beat two or four of them, against armour the guided missiles came first: no bot plane had any
                if (profile == "guided bombs") kind = 8;
                bool clean = role == AiRole.Air && profile is "SEAD" or "air cover";   // no ground ordnance in the free slots
                var items = new List<(int, int)>(); int cost = u.OriginalCost > 0 ? u.OriginalCost : u.Cost; var names = new List<string>();
                float airTop = 0f; int airFar = 0; bool aps = swap?.Aps == true, sead = false, ground = AiFacts.FixedGround(u.Id), any = false, changed = swap != null, airMix = false; int lgb = 0, agm = 0, seadCount = 0, attack = 0, standoff = 0, missiles = 0; float seadRange = 0f, punch = 0f, bomb = 0f;
                if (swap != null) { items.Add((swapSlot.Mod, swap.Id)); cost += swap.Cost; names.Add(swap.Name); }
                foreach (var sl in slots)
                {
                    if (sl == swapSlot) continue;
                    var opts = sl.Options.Where(o => o.Replace == 0).ToList(); if (opts.Count == 0) continue;
                    var def = opts.FirstOrDefault(o => o.Default) ?? opts[0]; var pick = def;
                    var tank = !tanks ? null : opts.Where(o => AiFacts.OptBurn(o.Id) >= 120f).OrderByDescending(o => AiFacts.OptBurn(o.Id)).FirstOrDefault();
                    if (tank != null) pick = tank;
                    else if (sl.Type == 3)
                    {
                        var may = kind == 0 ? opts : opts.Any(o => Pure(o, kind) && Score(o) > 0) ? opts.Where(o => Pure(o, kind)).ToList() : opts.Where(o => Has(o, kind) && (o.Kinds & 16) == 0).ToList();
                        if (longest && may.Any(o => Score(o) > 0 && o.Attack == 0 && o.Sead == 0)) may = may.Where(o => o.Attack == 0 && o.Sead == 0).ToList();   // no JATM beside a bomb
                        var best = profile == "protected" ? null : may.Where(o => Score(o) > 0).OrderByDescending(Score).ThenByDescending(o => o.AirLong > 0).ThenBy(o => o.Cost).FirstOrDefault();
                        var free = clean ? opts.Where(o => o.Attack == 0).ToList() : kind != 0 ? opts.Where(o => o.Kinds == 0).ToList() : opts; if (free.Count == 0) free = kind != 0 ? opts.OrderBy(o => (o.Kinds & 12) != 0 ? 1 : 0).ThenBy(o => o.Attack + o.Sead).Take(1).ToList() : opts;   // no pylon without a weapon (A-10): rockets rather than bombs
                        if (best != null) { pick = best; any = true; }
                        else if (air && profile is "air cover" or "air missiles") pick = free.OrderBy(o => o.Cost).First();
                        else if (air) pick = free.Where(o => o.AirLong > 0).OrderByDescending(o => o.AirLong).ThenBy(o => o.Cost).FirstOrDefault() ?? free.Where(o => o.Air > 0).OrderByDescending(o => o.Air).ThenBy(o => o.Cost).FirstOrDefault() ?? (free.Contains(def) ? def : free.OrderBy(o => o.Cost).First());
                    }
                    else if (!air && sl.Type == 5) pick = opts.OrderByDescending(o => o.Cost).First();                         // heaviest armour
                    else if (!air && sl.Type == 6) pick = opts.Where(o => o.Aps).OrderBy(o => o.Cost).FirstOrDefault() ?? def;  // APS when offered
                    if (pick != def) { changed = true; names.Add(pick.Name); } else if (sl.Type == 3) names.Add(pick.Name);
                    items.Add((sl.Mod, pick.Id)); aps |= pick.Aps; cost += pick.Cost; if (AiFacts.OptBurn(pick.Id) > 0f) fuel = AiFacts.OptBurn(pick.Id); punch += Math.Max(pick.Area, pick.AntiArmour); sead |= pick.Sead > 0; seadCount += pick.Sead; seadRange = Math.Max(seadRange, pick.SeadRange); ground |= pick.Ground > 0; airMix |= pick.AirLong > 0; airTop = Math.Max(airTop, pick.AirTop); airFar += pick.AirFar; attack += pick.Attack; missiles += pick.AirGuided; standoff += pick.Standoff; if ((pick.Kinds & 13) == 1) agm += pick.Standoff; if ((pick.Kinds & 13) == 8 && pick.Bomb > 0f) { if (pick.Bomb > bomb) { bomb = pick.Bomb; lgb = 0; } if (pick.Bomb == bomb) lgb += pick.Standoff; }   // only the biggest count
                }
                if (profile == "protected" ? !changed : !any) continue;
                if (profile == "air cover" && role == AiRole.Air && !airMix) continue;
                string key = string.Join(",", items.Select(i => i.Item2)); if (!seen.Add(key)) continue;
                list.Add(new AiCard { U = u, R = role, Cost = cost, Items = items, Profile = profile, Loadout = string.Join(" + ", names), Sead = role == AiRole.Air && profile == "SEAD" && sead, SeadCount = profile == "SEAD" ? seadCount : 0, SeadRange = seadRange, Standoff = standoff,
                    Strike = role == AiRole.Air && (profile is "anti-armour" or "area" || attack > 0), Cover = air && profile == "air cover", AirMissiles = missiles, Ground = ground, Swap = swap?.Replace ?? 0, AirMix = airMix, Punch = punch, Tanks = tanks, Far = longest, AirReach = airTop, AirFar = airFar, Aps = aps, Burn = fuel, Lgb = lgb, Agm = agm, Bomb = bomb });
            }
        // a SEAD or fighter loadout that cannot avoid ground ordnance stays a card, but counts as a ground-attack plane (Strike) for the buying rules
        return list;
    }
    // Squads (Lateralus 19 Dec: "Read the soldiers weapons"): a squad's variants are its unit swaps; per profile the one whose soldiers' weapons
    // score highest, cheaper on a tie. Price = the squad's card price + the swap option's cost over the slot's default.
    static List<AiCard> SquadVariants(AiUnit u, AiRole role, string[] profiles, List<AiFacts.Slot> slots)
    {
        var list = new List<AiCard>(); var seen = new HashSet<int>();
        var choices = new List<(AiFacts.Slot slot, AiFacts.Opt opt, int unit)> { (null, null, u.Id) };
        foreach (var sl in slots) foreach (var o in sl.Options) if (o.Replace > 0 && o.Replace != u.Id) choices.Add((sl, o, o.Replace));
        if (choices.Count == 1) return list;
        int basePrice = Price(u);
        foreach (var profile in profiles)
        {
            float Score(int unit) { var a = AiFacts.Squad(unit); return profile switch { "anti-armour" => a.AntiArmour * AiFacts.AtRange(unit), "area" => a.AntiInfantry * Math.Min(500f, AiFacts.SoftRange(unit)), _ => a.Air }; }
            int Cost((AiFacts.Slot slot, AiFacts.Opt opt, int unit) c) => c.opt == null ? basePrice : basePrice + c.opt.Cost - (c.slot.Options.FirstOrDefault(o => o.Default)?.Cost ?? 0);
            var best = choices.Where(c => Score(c.unit) > 0).OrderByDescending(c => Score(c.unit)).ThenBy(Cost).FirstOrDefault();
            if (best.unit == 0 || !seen.Add(best.unit)) continue;
            list.Add(new AiCard { U = u, R = role, Cost = Cost(best), Items = best.opt == null ? new List<(int, int)>() : new List<(int, int)> { (best.slot.Mod, best.opt.Id) },
                Profile = profile, Loadout = best.opt?.Name ?? "standard squad", Swap = best.opt == null ? 0 : best.unit });
        }
        return list;
    }
}
