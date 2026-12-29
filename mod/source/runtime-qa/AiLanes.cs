// The drives of single tanks and IFVs across the front, by cause (Virgil, V203 and V204). Osama 28 Dec 2026: "the tanks get side shot when rotating". Counted by hand in 103 matches: 13.0 drives of 1 km and more across a match, 4.6 of them by an order of the
// general for the group; the rest is the code's own: gathering with the group 3.2, to the repair 2.3, back from it 1.5, put into another group 1.0, the opening 0.4. Now every match counts them itself. No game type, tools/ai-sim checks it
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal sealed class LaneDrives
{
    sealed class Leg { public float X0, Z0, T0, X, Z, T; public int Group, Zone; public bool Runs, Repairs, Back, Regroup, NewZone, His; public float RepairT = -999f; }
    readonly Dictionary<int, Leg> all = new();
    internal const float Across = 500f, Slow = 2f, Break = 12f, Opening = 150f, After = 20f;   // a drive counts from 1 km across, when it goes more across than along; it ends when the unit is slower than 4 m/s or is not seen for 12 s
    internal void Clear() => all.Clear(); internal void Drop(int u) => all.Remove(u);
    // one look, every 5 s: where the unit is, its group and the zone of that group, whether it is on its way to the repair, and whether the group has that zone by an order of the general. The answer: the cause of a drive across that has just ended, "" none
    internal string See(int u, float t, float x, float z, int group, int zone, bool repairs, bool his, (float x, float z) dir)
    {
        if (!all.TryGetValue(u, out var l)) { all[u] = new Leg { X0 = x, Z0 = z, T0 = t, X = x, Z = z, T = t, Group = group, Zone = zone, RepairT = repairs ? t : -999f }; return ""; }
        float dt = Math.Max(0.1f, t - l.T), way = MathF.Sqrt((x - l.X) * (x - l.X) + (z - l.Z) * (z - l.Z)); bool drives = dt <= Break && way / dt >= Slow; string end = "";
        if (drives)
        {
            if (!l.Runs) { l.Runs = true; l.X0 = l.X; l.Z0 = l.Z; l.T0 = l.T; l.Back = !repairs && t - l.RepairT < After; l.Repairs = l.Regroup = l.NewZone = l.His = false; }
            l.Repairs |= repairs; l.Regroup |= group != l.Group; l.NewZone |= group == l.Group && zone != l.Zone; l.His |= his && (zone != l.Zone || l.NewZone);
        }
        else if (l.Runs) { end = Cause(l, dir); l.Runs = false; }
        if (repairs) l.RepairT = t; l.X = x; l.Z = z; l.T = t; l.Group = group; l.Zone = zone; return end;
    }
    static string Cause(Leg l, (float x, float z) dir)
    {
        float dx = l.X - l.X0, dz = l.Z - l.Z0, along = Math.Abs(dx * dir.x + dz * dir.z), across = Math.Abs(-dx * dir.z + dz * dir.x); if (across < Across || across <= along) return "";
        return l.Repairs ? "to_repair" : l.Back ? "from_repair" : l.Regroup ? "other_group" : l.NewZone ? l.His ? "his_order" : "code_zone" : l.T0 < Opening ? "opening" : "joins_group";
    }
}
