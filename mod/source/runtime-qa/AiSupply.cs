// FA Commander, the ordinary bots: which vehicle with infantry supply stands behind which building (no game types: tools/ai-sim "supply" plays it).
// Lateralus 28 Dec 2026, match 10346180: "The bots seem to place transports with IFV-supplies next to random buildings instead of buildings which actually have infantry
// in them, and they don't prioritize units which are out of ammo. They should prioritize ATGM infantry that are out of ammo, followed by damaged infantry, then any other infantry."
// Until then a ride was sent once, behind the building its team was meant to take, and stayed there whatever the team did: in that match a squad was within the 50 (100 m on the card)
// that the supply reaches in 44 % of the samples. Now it is worked out anew every few seconds, from the squads that sit in a building.
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal static class AiSupply
{
    internal const float Radius = 50f;   // ResupplyRadius of every such vehicle
    // Need: 3 an anti-tank missile team without missiles, 2 a damaged squad, 1 any other. Low: short of ammunition, first among equals. Missile: an anti-tank missile team
    internal sealed class Squad { public int Id, Need = 1; public float X, Z; public bool Low, Missile; }
    // Ifv: it fights with its group, so it only comes for need 2 and 3, or for the missile team it brought. Home: the squads it brought
    internal sealed class Ride { public int Id; public float X, Z; public bool Ifv; public readonly HashSet<int> Home = new(); }
    static float D(float ax, float az, float bx, float bz) { float x = ax - bx, z = az - bz; return MathF.Sqrt(x * x + z * z); }

    // need of a squad. served: a ride is with it now; then it stays until the squad is full again, not only until it is over the line
    internal static int Need(bool missile, float ammo, float health, bool served) => missile && ammo >= 0f && ammo <= (served ? 90f : 20f) ? 3 : health < (served ? 0.97f : 0.85f) ? 2 : 1;

    // ride -> squad. now: what each ride does so far
    internal static Dictionary<int, int> Assign(List<Ride> rides, List<Squad> squads, Dictionary<int, int> now)
    {
        var result = new Dictionary<int, int>(); var free = rides.ToList(); var there = new List<Squad>();
        foreach (var s in squads.OrderByDescending(s => s.Need).ThenByDescending(s => now.ContainsValue(s.Id)).ThenByDescending(s => s.Low).ThenByDescending(s => s.Missile).ThenBy(s => s.Id))
        {
            if (there.Any(o => D(o.X, o.Z, s.X, s.Z) < 15f)) continue;   // the same building: one ride serves both
            float reach = s.Need >= 2 ? 1000f : 700f; bool His(Ride r) => now.TryGetValue(r.Id, out int o) && o == s.Id;
            var ride = free.Where(r => (!r.Ifv || s.Need >= 2 || (s.Missile && r.Home.Contains(s.Id))) && D(r.X, r.Z, s.X, s.Z) < reach).OrderBy(r => His(r) ? 0 : 1).ThenBy(r => D(r.X, r.Z, s.X, s.Z) + (r.Ifv ? 300f : 0f)).ThenBy(r => r.Id).FirstOrDefault();
            if (ride == null) continue; result[ride.Id] = s.Id; free.Remove(ride); there.Add(s);
        }
        return result;
    }
}
