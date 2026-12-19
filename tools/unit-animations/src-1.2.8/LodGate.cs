using System.Collections.Generic;
using UnityEngine;

namespace FAUnitAnimations;

// 1.3.0 (Lateralus 19 Dec 2026: "the only animations I'm approving without native Unity implementations are turrets rotating, firing FX
// and fx offsets, and helicopter rotors... AND even these must use skips for far levels"; "skip it fully on level 2"): one check of the
// game's detail level per unit (BaLodGroup._currentLodLevel). Levels 0-1: moved every frame. Level 2: every 4th frame (Lateralus 19 Dec:
// "keep it every 4th frame on level 2"), staggered across units. Level 3 and beyond: not moved.
internal static class LodGate
{
    private static readonly Dictionary<int, Il2CppBrokenArrow.Lods.BaLodGroup> Groups = new();
    private static readonly HashSet<int> NoGroup = new();
    internal static int Checked, Skipped, Frame;

    internal static bool Far(Transform root)
    {
        if (!root) return false;
        int id = root.GetInstanceID();
        Checked++;
        if (NoGroup.Contains(id)) return false;
        if (!Groups.TryGetValue(id, out var g) || g == null)
        {
            if (Groups.Count + NoGroup.Count > 4000) { Groups.Clear(); NoGroup.Clear(); }
            g = root.GetComponentInParent<Il2CppBrokenArrow.Lods.BaLodGroup>(true) ?? root.GetComponentInChildren<Il2CppBrokenArrow.Lods.BaLodGroup>(true);
            if (g == null) { NoGroup.Add(id); return false; }   // the armory and units without detail levels keep every update
            Groups[id] = g;
        }
        int level = (int)g._currentLodLevel;
        bool far = level >= 3 || level == 2 && ((Frame + id) & 3) != 0;
        if (far) Skipped++;
        return far;
    }
}
