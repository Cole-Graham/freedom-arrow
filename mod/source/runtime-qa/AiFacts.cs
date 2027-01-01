// Unit facts for the FA Commander (Lateralus 19 Dec 2026, dev.16 test): the commander needs squad sizes (seat rule), SEAD planes, strike planes,
// supply vehicles and plane-gun strength, and the game has no unit role for most of these. The runtime DB objects did not give them either
// (dev.16: Units.SquadMembers read empty, so a 12-man Chernye Berety rode a 4-seat BRDM-2M; Units abilities read empty, so static radars were
// missed). Runtime.Apply keeps the merged JSON of the tables below (the data the game runs on, FA changes included); the first call here parses
// them into small per-unit facts and drops the JSON.
// Default loadout of a unit: its default turrets (TurretUnits rows whose turret IsDefault), the turrets of its default options (Turret0-20Id of
// IsDefault options of its modifications), their child turrets, those turrets' weapons and the unit's ammunition rows for those weapons.
// - SEAD: a default round with Seeker 200 (anti-radar: HARM, Kh-31P, Kh-58, AGM-122).
// - Ground ordnance: a default non-gun weapon whose round can hit ground targets (TargetType Ground|Infantry|Vehicle|Ship).
// - Strong gun: a plane gun whose round has PenetrationAtGroundRange >= 40 (A-10 GAU-8 75, Harrier GAU-12 60, Su-25 GSh-30-2 40, AC-130 Bofors
//   40; every other plane gun is 20-25).
// - Resupply ability: a unit ability or default option ability with IsResupplyAbility (IFV / APC style; the commander does not use it).
// - Supply cargo: HeavyLiftWeight of the unit's mobility (cargo trucks: Ural-4320 4,000 kg ... DT-30PM 30,000 kg).
// Logs: one line with the counts when parsed, or one line when off.
using System.Text.Json;
using MelonLoader;
namespace FreedomArrow;

internal static class AiFacts
{
    internal static readonly string[] Tables = { "SquadMembersJson", "OptionsJson", "ModificationsJson", "TurretUnitsJson", "TurretsJson", "TurretWeaponsJson",
        "WeaponsJson", "WeaponAmmunitionsJson", "AmmunitionsJson", "UnitAbilitiesJson", "AbilitiesJson", "MobilityJson", "UnitPropulsionsJson", "SpecializationAvailabilitiesJson", "TransportAvailabilitiesJson",
        "ArmorsJson", "UnitArmorsJson" };
    internal static readonly Dictionary<string, string> Source = new();
    // Loadout slots (Lateralus 19 Dec, bot loadouts phase 1): every modification of a unit with its options. A weapon option carries the
    // rounds of its turrets counted by kind (quantity of rounds from the unit's WeaponAmmunitions rows): SEAD (Seeker 200), anti-armour
    // (hits vehicles, ground penetration >= 15; scored rounds x penetration), area (blast radius >= 10 m against ground or infantry; scored
    // rounds x blast radius squared, so 4 Mk 84s beat 42 Hydras), air (hits aircraft or helicopters),
    // ground (anything that hits ground targets). Guns (PlaneGun) are not counted.
    internal sealed class Opt { public int Id, Mod, Cost, Replace; public bool Default, Aps, Cannon; public string Name = ""; public int Sead, Air, AirLong, AirFar, AirGuided, Ground, Attack, Standoff, Kinds; public float AntiArmour, Area, SeadRange, Bomb, AirTop;   // Kinds: ground weapons on it: 1 guided missiles, 2 rockets, 4 bombs, 8 guided bombs, 16 anti-radar missiles
        public readonly List<int> Abilities = new(); }
    internal sealed class Slot { public int Mod, Type; public string Name = ""; public readonly List<Opt> Options = new(); }
    static readonly Dictionary<int, List<Slot>> slots = new(); static readonly HashSet<int> fixedGround = new();
    // how many of a unit a deck of these specializations holds, as the deck editor counts: the first of them that has it; 0 = none has it
    static readonly Dictionary<(int spec, int unit), int> deckLimit = new(); internal static int DeckLimit(int[] specs, int unit) { Parse(); foreach (int s in specs) if (deckLimit.TryGetValue((s, unit), out int n)) return n; return 0; }
    // the transports the game offers a unit in a spec (SpecializationAvailabilities x TransportAvailabilities), as the Arsenal does
    static readonly Dictionary<(int spec, int unit), List<int>> transports = new();
    public static List<int> Transports(int spec, int unit) { Parse(); return transports.TryGetValue((spec, unit), out var l) ? l : new List<int>(); }
    public static List<Slot> Slots(int unit) { Parse(); return slots.TryGetValue(unit, out var l) ? l : new List<Slot>(); }
    // ground weapons on the unit's fixed (non-option) default turrets
    public static bool FixedGround(int unit) { Parse(); return fixedGround.Contains(unit); }
    // A squad's weapons (Lateralus 19 Dec: "Read the soldiers weapons"): every soldier's primary and special weapon (SquadMembers), with the
    // squad's rounds for that weapon (WeaponAmmunitions of the squad's unit id), scored like the loadout options: anti-armour = rounds x
    // ground penetration for rounds that hit vehicles (pen >= 15), anti-infantry = rounds x damage for rounds that hit infantry, air =
    // rounds that hit aircraft (rifles reach helicopters, so helicopter-only rounds are left out).
    internal readonly struct SquadArms { public readonly float AntiArmour, AntiInfantry, Air; public SquadArms(float a, float i, float r) { AntiArmour = a; AntiInfantry = i; Air = r; } }
    static readonly Dictionary<int, SquadArms> squadArms = new();
    // longest range of a squad's real anti-tank rounds (penetration 100 or more) and of its rounds against infantry; table units, the card shows twice as much
    static readonly Dictionary<int, float> atRange = new(), softRange = new(); static readonly Dictionary<int, float> seadRange = new();
    // seconds a gun aims before its first shell, middle of AimTimeMin and AimTimeMax: of the one that fires smoke, and of the quickest one that fires over 600. 5 for mortars and gun-mortars, 13.5 for the 122 mm guns (the PLL-09 too), 18 for 152 and 155 mm, 22 for rocket launchers
    public static float SmokeAim(int unit) { Parse(); return smokeAim.GetValueOrDefault(unit, 18f); } public static float GunAim(int unit) { Parse(); return gunAim.GetValueOrDefault(unit, 18f); } static readonly Dictionary<int, float> smokeRange = new(); public static float SmokeRange(int unit) { Parse(); return smokeRange.GetValueOrDefault(unit); }   // how far its smoke shells go, 0 = it has none: less than its other shells for some mortars (Vena 2,900 against 3,200 m)
    static readonly Dictionary<int, float> smokeAim = new(), gunAim = new();
    public static int SmokeSalvo(int unit) { Parse(); return smokeSalvo.GetValueOrDefault(unit); } static readonly Dictionary<int, int> smokeSalvo = new();   // shells of the shortest fire mission with smoke, 0 = no smoke shells in any load
    public static float AtRange(int unit) { Parse(); return atRange.GetValueOrDefault(unit); }
    public static float SoftRange(int unit) { Parse(); return softRange.GetValueOrDefault(unit); }
    public static float SeadRange(int unit) { Parse(); return seadRange.GetValueOrDefault(unit); }
    public static SquadArms Squad(int unit) { Parse(); return squadArms.TryGetValue(unit, out var s) ? s : default; }
    const int GroundMask = 1 | 2 | 4 | 32, SeadSeeker = 200; const float StrongGunPen = 40f;
    static bool parsed, off;
    static readonly Dictionary<int, int> squad = new(); static readonly Dictionary<int, float> lift = new(); static readonly Dictionary<int, int> optionCost = new();
    static readonly HashSet<int> sead = new(), ground = new(), strongGun = new(), supply = new(), airDefault = new(), airMissile = new();

    public static bool Ready { get { Parse(); return !off && parsed; } }
    public static int SquadSize(int unit) { Parse(); return squad.TryGetValue(unit, out var n) ? n : 0; }
    public static bool Sead(int unit) { Parse(); return sead.Contains(unit); }
    // a gun of the intercept-capable SPAAG list (spaag-weapons.json, SpaagWeapons.Listed) in the default loadout (Lateralus 21 Dec 2026: LR SAM
    // escorts against SEAD)
    public static bool Spaag(int unit) { Parse(); return spaag.Contains(unit); }
    static readonly HashSet<int> spaag = new();
    public static bool GroundOrdnance(int unit) { Parse(); return ground.Contains(unit); }
    // a default non-gun round that hits aircraft or helicopters (air-to-air missiles)
    // a default round with a seeker against aircraft or helicopters; AirWeapons counts the shells of guns as well (C-RAM, PIVADS)
    public static bool AirMissile(int unit) { Parse(); return airMissile.Contains(unit); }
    public static bool AirWeapons(int unit) { Parse(); return airDefault.Contains(unit); }
    // longest default-loadout range (table units = world units; the card shows twice): against high-altitude aircraft (HighAltRange, the
    // game uses GroundRange when it is 0) for rounds that hit aircraft, and against ground (GroundRange) for rounds that hit ground targets
    public static float HeliRange(int unit) { Parse(); return heliRange.GetValueOrDefault(unit); }   // the reach of its default weapons against helicopters
    public static float HighRange(int unit) { Parse(); return highRange.GetValueOrDefault(unit); }
    public static float GroundRange(int unit) { Parse(); return groundRange.GetValueOrDefault(unit); }
    static readonly Dictionary<int, float> highRange = new(), heliRange = new(), groundRange = new();
    // rounds fired by plane guns (WeaponAmmunitions rows of PlaneGun weapons)
    public static bool GunRound(int ammo) { Parse(); return gunRounds.Contains(ammo); }
    static readonly HashSet<int> gunRounds = new(), smallBombs = new();
    public static bool SmallBomb(int ammo) { Parse(); return smallBombs.Contains(ammo); }   // a guided bomb under 1,000 lb
    // front armour against kinetic rounds with the default loadout (AiClass)
    static readonly Dictionary<int, int> front = new(); public static int Front(int unit) { Parse(); return front.GetValueOrDefault(unit); }
    public static bool StrongGun(int unit) { Parse(); return strongGun.Contains(unit); }
    static readonly HashSet<int> apsUnits = new(); public static bool Aps(int unit) { Parse(); return apsUnits.Contains(unit); }   // an active protection system in its default loadout
    public static bool Supply(int unit) { Parse(); return supply.Contains(unit); }
    // An autocannon or a bigger gun on a vehicle that carries squads (weapon types 114 and 110, penetration 40 or more): in its default loadout (mod 0), else by its cheapest option, with what that costs more.
    // The ACV comes without a gun and the Stryker ICV with a .50; both have a 30 mm for 10 points
    public static (bool has, int mod, int opt, int extra) Cannon(int unit)
    {
        Parse(); if (cannonDefault.Contains(unit)) return (true, 0, 0, 0); if (!slots.TryGetValue(unit, out var l)) return default;
        return l.SelectMany(s => s.Options.Where(o => o.Cannon && o.Replace == 0).Select(o => (true, s.Mod, o.Id, extra: o.Cost - (s.Options.FirstOrDefault(d => d.Default)?.Cost ?? 0)))).OrderBy(x => x.extra).FirstOrDefault();
    }
    static readonly HashSet<int> cannonDefault = new();
    // supply cargo a cargo vehicle carries (kg): HeavyLiftWeight of its mobility rows (unit propulsions and default options)
    // 80 km/h or more on the road: wheels, in the game's data (ZBL-08 100, VN-3 90, ZTQ-15 70, ZBD-04A and Type 86 60)
    static readonly Dictionary<int, float> road = new(), reverse = new();
    // km/h backwards (MobilityJson.MaxSpeedReverse; T-72B3 15, M1A2 35); 0: not known
    public static float Reverse(int unit) { Parse(); return reverse.GetValueOrDefault(unit); }
    public static bool Fast(int unit) { Parse(); return road.GetValueOrDefault(unit) >= 80f; }
    // seconds of fuel with the afterburner on: 60 for most fighters, 120 to 180 with drop tanks (MobilityJson.AfterBurningLoiteringTime; an option with tanks has its own mobility row)
    static readonly HashSet<int> laser = new(), lasers = new(); public static bool Laser(int unit) { Parse(); return lasers.Contains(unit); }   // has a laser designator, or can take one
    static readonly Dictionary<int, float> burn = new(), optBurn = new(), unitBurn = new();
    public static float OptBurn(int option) { Parse(); return optBurn.GetValueOrDefault(option); }
    public static float UnitBurn(int unit) { Parse(); return unitBurn.GetValueOrDefault(unit); }
    public static float Lift(int unit) { Parse(); return lift.TryGetValue(unit, out var w) ? w : 0f; }
    // the supply cargo with these loadout options: an option with its own mobility row carries that row's load (Ural-4320 armoured 2,000 kg
    // against 4,000 kg), else the unit's load
    public static float Lift(int unit, IEnumerable<int> options)
    {
        Parse(); float w = 0f; if (options != null) foreach (int o in options) if (optLift.TryGetValue(o, out var ow)) w = Math.Max(w, ow);
        return w > 0f ? w : Lift(unit);
    }
    static readonly Dictionary<int, float> optLift = new();
    // summed Cost of the unit's default options (the loadout it spawns with); the card price is the unit's own cost plus this
    public static int DefaultOptionCost(int unit) { Parse(); return optionCost.TryGetValue(unit, out var c) ? c : 0; }

    static IEnumerable<JsonElement> Rows(string table)
    {
        using var doc = JsonDocument.Parse(Source[table]);
        foreach (var r in doc.RootElement.EnumerateArray()) yield return r.Clone();
    }
    static int I(JsonElement r, string f) => r.TryGetProperty(f, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
    static float F(JsonElement r, string f) => r.TryGetProperty(f, out var v) && v.ValueKind == JsonValueKind.Number ? (float)v.GetDouble() : 0f;
    static bool B(JsonElement r, string f) => r.TryGetProperty(f, out var v) && v.ValueKind == JsonValueKind.True;
    static string S(JsonElement r, string f) => r.TryGetProperty(f, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    static void Parse()
    {
        if (parsed || off) return;
        try
        {
            if (Tables.Any(t => !Source.ContainsKey(t))) { off = true; MelonLogger.Warning("FA_AI_FACTS off: game tables were not kept (constants not applied?); the commander uses the card fields"); return; }
            var members = new List<(int unit, int w1, int w2)>();
            foreach (var r in Rows("SquadMembersJson")) { int u = I(r, "UnitId"); squad[u] = squad.GetValueOrDefault(u) + 1; members.Add((u, I(r, "PrimaryWeaponId"), I(r, "SpecialWeaponId"))); }
            var turretDefault = new Dictionary<int, bool>(); var turretParent = new Dictionary<int, int>();
            foreach (var r in Rows("TurretsJson")) { turretDefault[I(r, "Id")] = B(r, "IsDefault"); turretParent[I(r, "Id")] = I(r, "ParentTurretId"); }
            var unitTurrets = new Dictionary<int, HashSet<int>>(); HashSet<int> T(int u) => unitTurrets.TryGetValue(u, out var h) ? h : unitTurrets[u] = new();
            foreach (var r in Rows("TurretUnitsJson")) if (turretDefault.GetValueOrDefault(I(r, "TurretId"))) T(I(r, "UnitId")).Add(I(r, "TurretId"));
            var fixedTurrets = unitTurrets.ToDictionary(kv => kv.Key, kv => new HashSet<int>(kv.Value));
            var modUnit = new Dictionary<int, int>(); var modSlot = new Dictionary<int, Slot>();
            foreach (var r in Rows("ModificationsJson"))
            {
                int id = I(r, "Id"), u = I(r, "UnitId"); modUnit[id] = u;
                var sl = new Slot { Mod = id, Type = I(r, "Type"), Name = S(r, "Name") }; modSlot[id] = sl;
                if (!slots.TryGetValue(u, out var list)) slots[u] = list = new(); list.Add(sl);
            }
            var optTurrets = new Dictionary<Opt, List<int>>();
            var unitAbilities = new Dictionary<int, HashSet<int>>(); HashSet<int> A(int u) => unitAbilities.TryGetValue(u, out var h) ? h : unitAbilities[u] = new();
            foreach (var r in Rows("OptionsJson"))
            {
                if (modSlot.TryGetValue(I(r, "ModificationId"), out var sl))
                {
                    var o = new Opt { Id = I(r, "Id"), Mod = sl.Mod, Cost = I(r, "Cost"), Default = B(r, "IsDefault"), Name = S(r, "Name"), Replace = I(r, "ReplaceUnitId") };
                    var ts = new List<int>(); for (int k = 0; k <= 20; k++) { int t = I(r, $"Turret{k}Id"); if (t > 0) ts.Add(t); }
                    for (int k = 1; k <= 3; k++) { int ab = I(r, $"Ability{k}Id"); if (ab > 0) o.Abilities.Add(ab); }
                    optTurrets[o] = ts; sl.Options.Add(o);
                }
                if (!B(r, "IsDefault") || !modUnit.TryGetValue(I(r, "ModificationId"), out int u)) continue;
                optionCost[u] = optionCost.GetValueOrDefault(u) + I(r, "Cost");
                for (int k = 0; k <= 20; k++) { int t = I(r, $"Turret{k}Id"); if (t > 0) T(u).Add(t); }
                for (int k = 1; k <= 3; k++) { int ab = I(r, $"Ability{k}Id"); if (ab > 0) A(u).Add(ab); }
            }
            var armour = new Dictionary<int, int>(); foreach (var r in Rows("ArmorsJson")) armour[I(r, "Id")] = I(r, "KinArmorFront");
            foreach (var r in Rows("UnitArmorsJson")) if (armour.TryGetValue(I(r, "ArmorId"), out int plate)) front[I(r, "UnitId")] = plate;
            foreach (var r in Rows("OptionsJson")) if (B(r, "IsDefault") && armour.TryGetValue(I(r, "ArmorId"), out int plate) && modUnit.TryGetValue(I(r, "ModificationId"), out int pu)) front[pu] = plate;
            foreach (var r in Rows("UnitAbilitiesJson")) A(I(r, "UnitId")).Add(I(r, "AbilityId"));
            var heavy = new Dictionary<int, float>(); var speed = new Dictionary<int, float>(); var rev = new Dictionary<int, float>(); foreach (var r in Rows("MobilityJson")) { heavy[I(r, "Id")] = F(r, "HeavyLiftWeight"); speed[I(r, "Id")] = F(r, "MaxSpeedRoad"); rev[I(r, "Id")] = F(r, "MaxSpeedReverse"); burn[I(r, "Id")] = F(r, "AfterBurningLoiteringTime"); }
            void Lift(int u, int m) { if (heavy.TryGetValue(m, out var w) && w > lift.GetValueOrDefault(u)) lift[u] = w; }
            foreach (var r in Rows("UnitPropulsionsJson")) { Lift(I(r, "UnitId"), I(r, "MobilityId")); road[I(r, "UnitId")] = Math.Max(road.GetValueOrDefault(I(r, "UnitId")), speed.GetValueOrDefault(I(r, "MobilityId"))); reverse[I(r, "UnitId")] = Math.Max(reverse.GetValueOrDefault(I(r, "UnitId")), rev.GetValueOrDefault(I(r, "MobilityId"))); }
            foreach (var r in Rows("OptionsJson")) if (B(r, "IsDefault") && modUnit.TryGetValue(I(r, "ModificationId"), out int mu)) Lift(mu, I(r, "MobilityId"));
            foreach (var r in Rows("OptionsJson")) if (heavy.TryGetValue(I(r, "MobilityId"), out var ow) && ow > 0f) optLift[I(r, "Id")] = ow;
            foreach (var r in Rows("OptionsJson")) if (burn.GetValueOrDefault(I(r, "MobilityId")) > 0f) optBurn[I(r, "Id")] = burn[I(r, "MobilityId")];
            foreach (var r in Rows("UnitPropulsionsJson")) if (burn.GetValueOrDefault(I(r, "MobilityId")) > 0f) unitBurn[I(r, "UnitId")] = burn[I(r, "MobilityId")];
            var specAvail = new Dictionary<int, (int spec, int unit)>(); foreach (var r in Rows("SpecializationAvailabilitiesJson")) { specAvail[I(r, "Id")] = (I(r, "SpecializationId"), I(r, "UnitId")); deckLimit[(I(r, "SpecializationId"), I(r, "UnitId"))] = I(r, "MaxAvailabilityXp0"); }
            foreach (var r in Rows("TransportAvailabilitiesJson")) if (specAvail.TryGetValue(I(r, "SpecializationAvailabilityId"), out var sa)) { if (!transports.TryGetValue(sa, out var tl)) transports[sa] = tl = new(); tl.Add(I(r, "UnitId")); }
            var resupply = new HashSet<int>(); var aps = new HashSet<int>();
            foreach (var r in Rows("AbilitiesJson")) { if (B(r, "IsResupplyAbility")) resupply.Add(I(r, "Id")); if (B(r, "IsAPS")) aps.Add(I(r, "Id")); if (B(r, "IsLaserDesignator")) laser.Add(I(r, "Id")); }
            foreach (var sl0 in slots.Values) foreach (var s0 in sl0) foreach (var o0 in s0.Options) o0.Aps = o0.Abilities.Any(aps.Contains);
            foreach (var kv in unitAbilities) { if (kv.Value.Overlaps(resupply)) supply.Add(kv.Key); if (kv.Value.Overlaps(laser)) lasers.Add(kv.Key); if (kv.Value.Overlaps(aps)) apsUnits.Add(kv.Key); }
            // child turrets of a default turret
            foreach (var set in unitTurrets.Values) foreach (var kv in turretParent) if (kv.Value > 0 && set.Contains(kv.Value)) set.Add(kv.Key);
            var turretWeapons = new Dictionary<int, List<int>>(); foreach (var r in Rows("TurretWeaponsJson")) { int t = I(r, "TurretId"); if (!turretWeapons.TryGetValue(t, out var l)) turretWeapons[t] = l = new(); l.Add(I(r, "WeaponId")); }
            // plane guns: weapon type 116 (PlaneGun) or a "PlaneGun..." name (AC-130 guns are types 114 / 115). Until 20 Dec 2026 only the name counted, so the
            // 20 Chinese aircraft cannons ("PLA J-10C 30 mm aircraft cannon", type 116) were taken for ground ordnance, not guns
            var gun = new HashSet<int>(); foreach (var r in Rows("WeaponsJson")) if (S(r, "Name").StartsWith("PlaneGun", StringComparison.Ordinal) || I(r, "Type") == 116) gun.Add(I(r, "Id"));
            var barrel = new HashSet<int>(); foreach (var r in Rows("WeaponsJson")) if (I(r, "Type") is 110 or 114 or 115 or 116) barrel.Add(I(r, "Id"));   // guns, the AC-130's too
            var cannon = new HashSet<int>(); foreach (var r in Rows("WeaponsJson")) if (I(r, "Type") is 110 or 114) cannon.Add(I(r, "Id"));
            var ammo = new Dictionary<int, (int seeker, int target, float pen, float blast)>(); var airRange = new Dictionary<int, float>(); var hiR = new Dictionary<int, float>(); var loR = new Dictionary<int, float>(); var gR = new Dictionary<int, float>();
            foreach (var r in Rows("AmmunitionsJson"))
            {
                ammo[I(r, "Id")] = (I(r, "Seeker"), I(r, "TargetType"), F(r, "PenetrationAtGroundRange"), F(r, "HealthAOERadius")); airRange[I(r, "Id")] = Math.Max(F(r, "LowAltRange"), F(r, "HighAltRange"));
                gR[I(r, "Id")] = F(r, "GroundRange"); loR[I(r, "Id")] = F(r, "LowAltRange") > 0f ? F(r, "LowAltRange") : F(r, "GroundRange"); hiR[I(r, "Id")] = F(r, "HighAltRange") > 0f ? F(r, "HighAltRange") : F(r, "GroundRange");
            }
            var unitWeaponAmmo = new Dictionary<(int, int), List<(int ammo, int qty)>>();
            var smokes = new HashSet<int>(); foreach (var r in Rows("AmmunitionsJson")) if (F(r, "SmokeRadius") > 0f) smokes.Add(I(r, "Id")); var salvo = new Dictionary<int, int>(); var aims = new Dictionary<int, float>(); foreach (var r in Rows("WeaponsJson")) { salvo[I(r, "Id")] = I(r, "ShortGroundAttackBurst"); aims[I(r, "Id")] = (F(r, "AimTimeMin") + F(r, "AimTimeMax")) / 2f; }
            foreach (var r in Rows("WeaponAmmunitionsJson"))
            {
                int u = I(r, "UnitId"), w = I(r, "WeaponId"); if (salvo.GetValueOrDefault(w) > 0 && gR.GetValueOrDefault(I(r, "AmmunitionId")) >= 600f) { float aim = aims.GetValueOrDefault(w); if (smokes.Contains(I(r, "AmmunitionId"))) smokeAim[u] = Math.Min(smokeAim.GetValueOrDefault(u, 99f), aim); gunAim[u] = Math.Min(gunAim.GetValueOrDefault(u, 99f), aim); } if (smokes.Contains(I(r, "AmmunitionId")) && salvo.GetValueOrDefault(w) > 0) smokeRange[u] = Math.Max(smokeRange.GetValueOrDefault(u), gR.GetValueOrDefault(I(r, "AmmunitionId"))); if (smokes.Contains(I(r, "AmmunitionId"))) smokeSalvo[u] = Math.Max(smokeSalvo.GetValueOrDefault(u), salvo.GetValueOrDefault(w)); if (gun.Contains(w)) gunRounds.Add(I(r, "AmmunitionId"));
                var key = (u, w); if (!unitWeaponAmmo.TryGetValue(key, out var wl)) unitWeaponAmmo[key] = wl = new(); wl.Add((I(r, "AmmunitionId"), Math.Max(1, I(r, "Quantity"))));
                if (fixedTurrets.TryGetValue(u, out var ft) && !gun.Contains(w) && ammo.TryGetValue(I(r, "AmmunitionId"), out var fa) && (fa.target & GroundMask) != 0
                    && ft.Any(t => turretWeapons.TryGetValue(t, out var fws) && fws.Contains(w))) fixedGround.Add(u);
                if (!unitTurrets.TryGetValue(u, out var ts) || !ammo.TryGetValue(I(r, "AmmunitionId"), out var a)) continue;
                if (!ts.Any(t => turretWeapons.TryGetValue(t, out var ws) && ws.Contains(w))) continue;   // not in the default loadout
                if (a.seeker == SeadSeeker) { sead.Add(u); seadRange[u] = Math.Max(seadRange.GetValueOrDefault(u), gR.GetValueOrDefault(I(r, "AmmunitionId"))); }
                if (SpaagWeapons.Listed(w)) spaag.Add(u);
                if (cannon.Contains(w) && a.pen >= 40f) cannonDefault.Add(u);
                if (gun.Contains(w)) { if (a.pen >= StrongGunPen) strongGun.Add(u); }
                else { if ((a.target & GroundMask) != 0) ground.Add(u); if ((a.target & (8 | 16)) != 0) { airDefault.Add(u); if (a.seeker > 0 && a.seeker != SeadSeeker) airMissile.Add(u); } }
                int am0 = I(r, "AmmunitionId");
                if ((a.target & 8) != 0) heliRange[u] = Math.Max(heliRange.GetValueOrDefault(u), loR.GetValueOrDefault(am0));
                if ((a.target & 16) != 0) highRange[u] = Math.Max(highRange.GetValueOrDefault(u), hiR.GetValueOrDefault(am0));
                if ((a.target & GroundMask) != 0) groundRange[u] = Math.Max(groundRange.GetValueOrDefault(u), gR.GetValueOrDefault(am0));
            }
            // how a round reaches a ground target from a plane: guided from a distance, a bomb, or an unguided rocket that needs a close pass
            var guided = new HashSet<int>(); var bomb = new HashSet<int>(); var rocket = new HashSet<int>(); var kindOf = new Dictionary<int, int>();
            foreach (var r in Rows("AmmunitionsJson")) { int id = I(r, "Id"); string n = S(r, "Name"); if (n.Contains("Bomb", StringComparison.OrdinalIgnoreCase)) bomb.Add(id); else if (I(r, "Seeker") > 0 || B(r, "LaserGuided")) guided.Add(id); else if (n.StartsWith("Rocket", StringComparison.Ordinal)) rocket.Add(id); }
            foreach (var r in Rows("AmmunitionsJson")) { bool lead = I(r, "Seeker") > 0 || B(r, "LaserGuided"); kindOf[I(r, "Id")] = I(r, "Seeker") == SeadSeeker ? 16 : I(r, "TrajectoryType") is 400 or 410 ? lead ? 8 : 4 : lead ? 1 : 2; }   // by how it flies: the GBU-54 has no "Bomb" in its name
            var dmg = new Dictionary<int, float>(); foreach (var r in Rows("AmmunitionsJson")) dmg[I(r, "Id")] = F(r, "Damage"); smallBombs.Clear(); foreach (var (id, d) in dmg) if (kindOf.GetValueOrDefault(id) == 8 && PlaneRules.Small(d)) smallBombs.Add(id);
            var sq = new Dictionary<int, (float a, float i, float r)>();
            foreach (var (u, w1, w2) in members)
                foreach (var w in new[] { w1, w2 })
                {
                    if (w <= 0 || !unitWeaponAmmo.TryGetValue((u, w), out var rounds)) continue;
                    var cur = sq.GetValueOrDefault(u);
                    foreach (var (am, q) in rounds)
                    {
                        if (!ammo.TryGetValue(am, out var a)) continue;
                        if ((a.target & 4) != 0 && a.pen >= 15f) cur.a += q * a.pen;
                        if ((a.target & 4) != 0 && a.pen >= 100f) atRange[u] = Math.Max(atRange.GetValueOrDefault(u), gR.GetValueOrDefault(am));
                        if ((a.target & 2) != 0) softRange[u] = Math.Max(softRange.GetValueOrDefault(u), gR.GetValueOrDefault(am));
                        if ((a.target & 2) != 0) cur.i += q * dmg.GetValueOrDefault(am);
                        if ((a.target & 16) != 0) cur.r += q;
                    }
                    sq[u] = cur;
                }
            foreach (var kv in sq) squadArms[kv.Key] = new SquadArms(kv.Value.a, kv.Value.i, kv.Value.r);
            // weapon option labels: the rounds of the option's turrets (and their children) for this unit
            foreach (var (u, list) in slots)
                foreach (var sl in list)
                    foreach (var o in sl.Options)
                    {
                        // one entry per mount: "4x HARM" lists the same pylon turret 4 times (Turret1-4Id = 554), so turrets are counted with their
                        // repeats, and each mount's child turrets with it (Lateralus 19 Dec: "loadouts with the most number of SEAD missiles")
                        var ts = new List<int>();
                        foreach (var t0 in optTurrets[o]) { ts.Add(t0); foreach (var kv in turretParent) if (kv.Value == t0) ts.Add(kv.Key); }
                        foreach (var t in ts)
                        {
                            if (!turretWeapons.TryGetValue(t, out var ws)) continue;
                            foreach (var w in ws)
                            {
                                if (gun.Contains(w) || !unitWeaponAmmo.TryGetValue((u, w), out var rounds)) continue;
                                foreach (var (am, q) in rounds)
                                {
                                    if (!ammo.TryGetValue(am, out var a)) continue;
                                    if (cannon.Contains(w) && a.pen >= 40f) o.Cannon = true;
                                    if ((a.target & GroundMask) != 0 && !barrel.Contains(w)) o.Kinds |= kindOf.GetValueOrDefault(am);
                                    if (kindOf.GetValueOrDefault(am) == 8) o.Bomb = Math.Max(o.Bomb, dmg.GetValueOrDefault(am));   // the biggest guided bomb: 56 = 2,000 lb, 36 = 1,000, 26 = 500, 17 = 250
                                    if (a.seeker == SeadSeeker) { o.Sead += q; o.SeadRange = Math.Max(o.SeadRange, gR.GetValueOrDefault(am)); }
                                    if ((a.target & 4) != 0 && a.pen >= 15f) o.AntiArmour += q * a.pen * (guided.Contains(am) ? 4f : rocket.Contains(am) ? 0.2f : 1f);   // rounds x penetration, guided ones first (Lateralus 22 Dec: longer range is easier to use)
                                    if ((a.target & (1 | 2)) != 0 && a.blast >= 10f) o.Area += q * a.blast * a.blast;   // rounds x blast area
                                    if ((a.target & (8 | 16)) != 0) { o.Air += q; if (a.seeker > 0 && (a.target & GroundMask) == 0) o.AirGuided += q; }
                                    // long-range air-to-air (Lateralus 19 Dec: SEAD mixes count only AAMs with at least 5,000 m range): guided, hits aircraft,
                                    // table range >= 2,500 (the game shows twice the table value: AMRAAM 3,500 = 7 km; AIM-7M 2,500 = 5 km; AIM-9 1,000 = 2 km)
                                    if (a.seeker > 0 && (a.target & 16) != 0 && airRange.GetValueOrDefault(am) >= 2500f) { float reach = airRange[am]; o.AirLong += q; o.AirTop = Math.Max(o.AirTop, reach); if (reach >= AiCard.FarAam) o.AirFar += q; }
                                    if ((a.target & GroundMask) != 0) o.Ground += q;
                                    if ((a.target & GroundMask) != 0 && a.seeker != SeadSeeker) { o.Attack += q; if (guided.Contains(am) || bomb.Contains(am)) o.Standoff += q; }   // ground ordnance other than anti-radar missiles
                                }
                            }
                        }
                    }
            // what every option of a slot carries is on the plane anyway (Su-24MP: a Kh-31 on each)
            foreach (var list in slots.Values) foreach (var sl in list) { int all = sl.Options.Aggregate(-1, (k, o) => k & o.Kinds); if (all > 0) foreach (var o in sl.Options) o.Kinds &= ~all; }
            parsed = true;
            MelonLogger.Msg($"FA_AI_FACTS: {slots.Values.Sum(l => l.Count)} loadout slots, {slots.Values.Sum(l => l.Sum(x => x.Options.Count(o => o.Replace > 0)))} unit-swap options; {squad.Count} squads ({squadArms.Count} armed), {sead.Count} SEAD, {ground.Count} with ground weapons, {strongGun.Count} with an anti-tank gun, {supply.Count} with a resupply ability, {lift.Count(l => l.Value > 0)} with supply cargo (default loadouts)");
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_AI_FACTS off: " + e.Message); }
        finally { Source.Clear(); }
    }
}
