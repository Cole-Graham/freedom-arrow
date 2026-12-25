// What a unit is called for the LLM general: a class, not a name (Osama 25 Dec 2026: "I'd generalize it like heavy tank, super heavy tank, light tank"; "AT infantry (for atgm), elite infantry, line infantry, etc"). One rule for each kind over
// the game's own tables, so a new unit falls into a class by itself. tools/ai-general/classes.py has the same rule and prints who falls where.
//  - tanks by the front armour of the default loadout against kinetic rounds: under 400 light, under 550 medium, then heavy; super heavy from 750 on when it costs 200 or more (the T-80BV has 750 for 85 points)
//  - squads: with an anti-tank missile that reaches 450 or more AT infantry; the special forces' own role, or a price of 75 and more, elite; the rest line infantry
//  - carriers with an autocannon: IFV, heavy from 50 points on. Short-range AA by its cheapest loadout: missiles or guns only
using System.Linq;
namespace FreedomArrow;

internal static class AiClass
{
    const int ReconTab = 0, SpecialForces = 36, Drone = 100, TransportPlane = 163, Strategic = 162;
    internal static string Of(AiUnit u)
    {
        if (u == null) return "unknown"; int cost = AiDeck.Price(u), r = u.Role;
        if (u.Type == 2)
            return r == AiUnit.AAInf ? "AA infantry" : r is AiUnit.ReconInf or AiUnit.Snipers ? "recon infantry" : AiFacts.AtRange(u.Id) >= 450f ? "AT infantry" : r == SpecialForces || cost >= 75 ? "elite infantry" : "line infantry";
        if (u.Type == 8) return r == AiUnit.ReconHeli || u.Category == ReconTab ? "recon helicopter" : r == AiUnit.AttackHeli ? "attack helicopter" : "transport helicopter";
        if (u.Type == 16) return r == Drone ? "drone" : r == TransportPlane ? "transport plane" : r is AiUnit.AssaultPlane or AiUnit.Bomber or Strategic || AiFacts.GroundOrdnance(u.Id) ? "strike plane" : "fighter";
        if (u.Type != 4) return "ship";
        if (r == AiUnit.LRSAM) return "long-range SAM"; if (r == AiUnit.SRSAM) return Missiles(u.Id) ? "short-range SAM" : "AA gun";
        if (r is AiUnit.MLRS or AiUnit.LAM) return "rocket artillery"; if (r is AiUnit.Mortar or AiUnit.Artillery) return "tube artillery"; if (r == AiUnit.CargoTruck) return "supply truck";
        if (r == AiUnit.Tank) { int front = AiFacts.Front(u.Id); return front < 400 ? "light tank" : front < 550 ? "medium tank" : front >= 750 && cost >= 200 ? "super heavy tank" : "heavy tank"; }
        if (u.Category == ReconTab) return "recon vehicle"; if (r == AiUnit.IFV || u.Seats > 0 && AiFacts.Cannon(u.Id).has) return cost >= 50 ? "heavy IFV" : "light IFV";
        return AiDeck.RoleOf(u) == AiRole.AT ? "AT vehicle" : "transport";
    }
    // the loadout it comes with: many vehicles have their weapons on an option without a default mark (Tunguska), then the cheapest one
    static bool Missiles(int unit) => AiFacts.AirMissile(unit) || AiFacts.Slots(unit).Any(s => s.Options.Where(o => o.Replace == 0).OrderBy(o => o.Default ? 0 : 1).ThenBy(o => o.Cost).FirstOrDefault()?.AirGuided > 0);
}
