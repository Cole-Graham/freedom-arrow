// FA Commander: long-range SAMs of the general's team do not stand in one heap (sam_space). Osama 30 Dec 2026 04:20: "Anti air launcher 600m is only heavy AA right?" (Virgil V471, V473). Fight 10362721: four S-300V4 stood within 90 of each
// other behind the same group and died within 30 s of each other. No hook.
// LONG-RANGE SAMs ONLY (Bot.LrSam, AiUnit.LRSAM), measured from one to the other of the team. Not touched: MANPADS and short-range missiles (Front, they stay with their group), SPAAGs (the escort keeps its 60 from the SAM it guards) and
// standing radars (their force moves by the rule of 1,200, and one that is not a long-range SAM is no target for the same salvo).
// Whose turn: a SAM keeps clear of those BEFORE it in the team's list, so two never step aside for each other. A SAM that stands and covers a group stays where it is: the rule speaks only when it gets a new place.
// DeepSeek's own placing order wins: a SAM under it does not come here (Aside "aa_place").
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    // the places of the team's long-range SAMs that come before this one
    static List<Vector3> SamsBefore(Bot b, TaskForce tf)
    {
        var l = new List<Vector3>();
        foreach (var o in bots.Where(o => o.TeamUid == b.TeamUid).OrderBy(o => o.Uid))
            foreach (var f in o.Forces) { if (f == tf) return l; if (f.OrderedAt > 0f && f.Units.Count > 0 && f.Units.Any(o.LrSam.Contains)) l.Add(f.Spot); }
        return l;
    }
    // want: the place behind its group. "" when it is far enough from the others. A SAM beyond the number of groups goes where nothing is covered: the guns, the dump, a zone of ours at home; else it moves along the front, the nearer side first
    static string SamApart(Bot b, ObjectiveZoneScript[] zones, List<Vector3> others, float space, float near, List<Vector3> enemies, Vector3 side, ref Vector3 want)
    {
        bool Free(Vector3 p) => !others.Any(q => Flat(q, p) < space) && !enemies.Any(e => Flat(e, p) < near);
        var team = bots.Where(o => o.TeamUid == b.TeamUid).ToList(); int groups = team.SelectMany(o => o.Army.Groups()).Count(g => g.Value >= 200f);
        if (others.Count >= Math.Max(1, groups))
        {
            foreach (var p in team.SelectMany(o => o.Forces.Where(f => f.Kind == Role.Arty && f.OrderedAt > 0f && f.Units.Count > 0).Select(f => f.Spot)).Where(p => p != Vector3.zero)) if (Free(p)) { want = p; return "covers the guns, every group has a SAM"; }
            foreach (var o in team.Where(o => o.DepotSet)) if (Free(o.Depot)) { want = o.Depot; return "covers the supply dump, every group has a SAM"; }
            foreach (var z in (zones ?? Array.Empty<ObjectiveZoneScript>()).Where(z => z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid).Select(z => z.transform.position).OrderBy(p => Flat(p, b.Spawn))) if (Free(z)) { want = z; return "covers a zone of ours, every group has a SAM"; }
        }
        if (Free(want)) return ""; var at = want; if (!others.Any(q => Flat(q, at) < space)) return "";   // only an enemy is near: not this rule
        for (int k = 1; k <= 8; k++) foreach (int s in new[] { 1, -1 }) { var p = want + side * (s * k * space * 0.5f); if (Free(p)) { want = p; return $"moves {k * space * 0.5f:0} along the front"; } }
        return "";   // no room: as before
    }
}
