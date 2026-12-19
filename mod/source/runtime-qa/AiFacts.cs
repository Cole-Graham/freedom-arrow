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
        "WeaponsJson", "WeaponAmmunitionsJson", "AmmunitionsJson", "UnitAbilitiesJson", "AbilitiesJson", "MobilityJson", "UnitPropulsionsJson" };
    internal static readonly Dictionary<string, string> Source = new();
    const int GroundMask = 1 | 2 | 4 | 32, SeadSeeker = 200; const float StrongGunPen = 40f;
    static bool parsed, off;
    static readonly Dictionary<int, int> squad = new(); static readonly Dictionary<int, float> lift = new(); static readonly Dictionary<int, int> optionCost = new();
    static readonly HashSet<int> sead = new(), ground = new(), strongGun = new(), supply = new();

    public static bool Ready { get { Parse(); return !off && parsed; } }
    public static int SquadSize(int unit) { Parse(); return squad.TryGetValue(unit, out var n) ? n : 0; }
    public static bool Sead(int unit) { Parse(); return sead.Contains(unit); }
    public static bool GroundOrdnance(int unit) { Parse(); return ground.Contains(unit); }
    public static bool StrongGun(int unit) { Parse(); return strongGun.Contains(unit); }
    public static bool Supply(int unit) { Parse(); return supply.Contains(unit); }
    // supply cargo a cargo vehicle carries (kg): HeavyLiftWeight of its mobility rows (unit propulsions and default options)
    public static float Lift(int unit) { Parse(); return lift.TryGetValue(unit, out var w) ? w : 0f; }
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
            foreach (var r in Rows("SquadMembersJson")) { int u = I(r, "UnitId"); squad[u] = squad.GetValueOrDefault(u) + 1; }
            var turretDefault = new Dictionary<int, bool>(); var turretParent = new Dictionary<int, int>();
            foreach (var r in Rows("TurretsJson")) { turretDefault[I(r, "Id")] = B(r, "IsDefault"); turretParent[I(r, "Id")] = I(r, "ParentTurretId"); }
            var unitTurrets = new Dictionary<int, HashSet<int>>(); HashSet<int> T(int u) => unitTurrets.TryGetValue(u, out var h) ? h : unitTurrets[u] = new();
            foreach (var r in Rows("TurretUnitsJson")) if (turretDefault.GetValueOrDefault(I(r, "TurretId"))) T(I(r, "UnitId")).Add(I(r, "TurretId"));
            var modUnit = new Dictionary<int, int>(); foreach (var r in Rows("ModificationsJson")) modUnit[I(r, "Id")] = I(r, "UnitId");
            var unitAbilities = new Dictionary<int, HashSet<int>>(); HashSet<int> A(int u) => unitAbilities.TryGetValue(u, out var h) ? h : unitAbilities[u] = new();
            foreach (var r in Rows("OptionsJson"))
            {
                if (!B(r, "IsDefault") || !modUnit.TryGetValue(I(r, "ModificationId"), out int u)) continue;
                optionCost[u] = optionCost.GetValueOrDefault(u) + I(r, "Cost");
                for (int k = 0; k <= 20; k++) { int t = I(r, $"Turret{k}Id"); if (t > 0) T(u).Add(t); }
                for (int k = 1; k <= 3; k++) { int ab = I(r, $"Ability{k}Id"); if (ab > 0) A(u).Add(ab); }
            }
            foreach (var r in Rows("UnitAbilitiesJson")) A(I(r, "UnitId")).Add(I(r, "AbilityId"));
            var heavy = new Dictionary<int, float>(); foreach (var r in Rows("MobilityJson")) heavy[I(r, "Id")] = F(r, "HeavyLiftWeight");
            void Lift(int u, int m) { if (heavy.TryGetValue(m, out var w) && w > lift.GetValueOrDefault(u)) lift[u] = w; }
            foreach (var r in Rows("UnitPropulsionsJson")) Lift(I(r, "UnitId"), I(r, "MobilityId"));
            foreach (var r in Rows("OptionsJson")) if (B(r, "IsDefault") && modUnit.TryGetValue(I(r, "ModificationId"), out int mu)) Lift(mu, I(r, "MobilityId"));
            var resupply = new HashSet<int>(); foreach (var r in Rows("AbilitiesJson")) if (B(r, "IsResupplyAbility")) resupply.Add(I(r, "Id"));
            foreach (var kv in unitAbilities) if (kv.Value.Overlaps(resupply)) supply.Add(kv.Key);
            // child turrets of a default turret
            foreach (var set in unitTurrets.Values) foreach (var kv in turretParent) if (kv.Value > 0 && set.Contains(kv.Value)) set.Add(kv.Key);
            var turretWeapons = new Dictionary<int, List<int>>(); foreach (var r in Rows("TurretWeaponsJson")) { int t = I(r, "TurretId"); if (!turretWeapons.TryGetValue(t, out var l)) turretWeapons[t] = l = new(); l.Add(I(r, "WeaponId")); }
            var gun = new HashSet<int>(); foreach (var r in Rows("WeaponsJson")) if (S(r, "Name").StartsWith("PlaneGun", StringComparison.Ordinal)) gun.Add(I(r, "Id"));
            var ammo = new Dictionary<int, (int seeker, int target, float pen)>();
            foreach (var r in Rows("AmmunitionsJson")) ammo[I(r, "Id")] = (I(r, "Seeker"), I(r, "TargetType"), F(r, "PenetrationAtGroundRange"));
            foreach (var r in Rows("WeaponAmmunitionsJson"))
            {
                int u = I(r, "UnitId"), w = I(r, "WeaponId");
                if (!unitTurrets.TryGetValue(u, out var ts) || !ammo.TryGetValue(I(r, "AmmunitionId"), out var a)) continue;
                if (!ts.Any(t => turretWeapons.TryGetValue(t, out var ws) && ws.Contains(w))) continue;   // not in the default loadout
                if (a.seeker == SeadSeeker) sead.Add(u);
                if (gun.Contains(w)) { if (a.pen >= StrongGunPen) strongGun.Add(u); }
                else if ((a.target & GroundMask) != 0) ground.Add(u);
            }
            parsed = true;
            MelonLogger.Msg($"FA_AI_FACTS: {squad.Count} squads, {sead.Count} SEAD, {ground.Count} with ground weapons, {strongGun.Count} with an anti-tank gun, {supply.Count} with a resupply ability, {lift.Count(l => l.Value > 0)} with supply cargo (default loadouts)");
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_AI_FACTS off: " + e.Message); }
        finally { Source.Clear(); }
    }
}
