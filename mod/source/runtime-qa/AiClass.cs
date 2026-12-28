// What a unit is called for the LLM general: a class, not a name (Osama 25 Dec 2026: "I'd generalize it like heavy tank, super heavy tank, light tank"; "AT infantry (for atgm), elite infantry, line infantry, etc"). One rule for each kind over
// the game's own tables, so a new unit falls into a class by itself. tools/ai-general/classes.py has the same rule and prints who falls where.
//  - tanks by the front armour of the default loadout against kinetic rounds: under 400 light, under 550 medium, then heavy; super heavy from 750 on when it costs 200 or more (the T-80BV has 750 for 85 points)
//  - squads: the engineers' list first; with an anti-tank missile that reaches 450 or more AT infantry; the special forces' own role, or a price of 75 and more, elite; of the rest 4 men and fewer a weapon team, else line infantry
//  - carriers with an autocannon: IFV, heavy from 50 points on. Short-range AA by its cheapest loadout: missiles or guns only
using System.Linq;
namespace FreedomArrow;

internal static class AiClass
{
    const int ReconTab = 0, SpecialForces = 36, Drone = 100, TransportPlane = 163, Strategic = 162;
    // Engineer squads are a class of their own (Osama 25 Dec 2026: "engineers are specialist squads, not line infantry"; "the llm likes to buy combat engineers or engineer units, not line infantry"). They stood first under
    // "line infantry" at the riflemen's price, and 14 of the 67 squads of the general's side in g124 to g126 were engineers. A list and not a rule: the game has them in its assault role 31 together with Marines, Rangers and
    // grenade launcher teams, and no ability or weapon marks them (a shotgun on 14 squads of that role, not on Ingenery-Shturmoviki 405, Assault Engineers 1018, Panzerpioniere or Guastatori). The flamethrower squads
    // (Ognemetchiki) are with them. classes.py has the same list, and its --check fails when a squad with an engineer's name is not on it
    internal static readonly System.Collections.Generic.HashSet<int> Engineers = new() { 117, 122, 146, 358, 405, 449, 708, 1018, 1147, 1156, 1162, 1195, 1204, 7103, 7142 };
    // A machine gun or grenade launcher team of 2 to 4 men is no rifle squad (Virgil 26 Dec 2026, after Osama's "engineers are specialist squads, not line infantry" and "make sure it knows what it's buying"): M2 HMG team,
    // Mk19 AGL team, AGS-40, Kord, QJZ-171 stood under "line infantry", and in g134 to g137 the staff took 8 of them where it wanted riflemen. By the number of men, so a new one falls into it by itself
    internal static string Of(AiUnit u)
    {
        if (u == null) return "unknown"; int cost = AiDeck.Price(u), r = u.Role;
        if (u.Type == 2)
            return r == AiUnit.AAInf ? "AA infantry" : r is AiUnit.ReconInf or AiUnit.Snipers ? "recon infantry" : Engineers.Contains(u.Id) ? "engineer squad" : AiFacts.AtRange(u.Id) >= 450f ? "AT infantry" : r == SpecialForces || cost >= 75 ? "elite infantry" : AiFacts.SquadSize(u.Id) is > 0 and <= 4 ? "weapon team" : "line infantry";
        if (u.Type == 8) return r == AiUnit.ReconHeli || u.Category == ReconTab ? "recon helicopter" : r == AiUnit.AttackHeli ? "attack helicopter" : "transport helicopter";
        if (u.Type == 16) return r == Drone ? "drone" : r == TransportPlane ? "transport plane" : r is AiUnit.AssaultPlane or AiUnit.Bomber or Strategic || AiFacts.GroundOrdnance(u.Id) ? "strike plane" : "fighter";
        if (u.Type != 4) return "ship";
        if (r == AiUnit.LRSAM) return "long-range SAM"; if (r == AiUnit.SRSAM) return Missiles(u.Id) ? "short-range SAM" : "AA gun";
        if (r is AiUnit.MLRS or AiUnit.LAM) return "rocket artillery"; if (r is AiUnit.Mortar or AiUnit.Artillery) return "tube artillery"; if (r == AiUnit.CargoTruck) return "supply truck";
        if (r == AiUnit.Tank) { int front = AiFacts.Front(u.Id); return front < 400 ? "light tank" : front < 550 ? "medium tank" : front >= 750 && cost >= 200 ? "super heavy tank" : "heavy tank"; }
        if (u.Category == ReconTab) return "recon vehicle"; if (r == AiUnit.IFV || u.Seats > 0 && AiFacts.Cannon(u.Id).has) return cost >= 50 ? "heavy IFV" : "light IFV";
        return AiDeck.RoleOf(u) == AiRole.AT ? "AT vehicle" : "transport";
    }
    // a light tank is fire support for squads, not a tank (Osama 27 Dec 2026, 23:1x: "booker is more of a fire support vehicle not a proper tank"): AiBuy, the deck text
    internal static bool Light(AiUnit u) => u != null && u.Type == 4 && u.Role == AiUnit.Tank && Of(u) == "light tank";
    // on: a number of the server (light_support, light_backs_off); only the general's team
    internal static bool Support(AiUnit u, bool plus, float on) => plus && on >= 0.5f && Light(u);
    // the loadout it comes with: many vehicles have their weapons on an option without a default mark (Tunguska), then the cheapest one
    static bool Missiles(int unit) => AiFacts.AirMissile(unit) || AiFacts.Slots(unit).Any(s => s.Options.Where(o => o.Replace == 0).OrderBy(o => o.Default ? 0 : 1).ThenBy(o => o.Cost).FirstOrDefault()?.AirGuided > 0);
}
