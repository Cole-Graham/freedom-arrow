// The small guard on a quiet zone: when a zone is quiet and who stays (CommanderGuard.cs has the why; Virgil V792 4). No game types, so that ai-sim "advance" can check it
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal static class AiGuard
{
    internal const float CalmFor = 60f, LookedAgo = 120f, Comes = 300f, Walk = 1200f, Worth0 = 150f;   // Worth0: what is counted with while guard_worth is 0
    internal static bool Calm(OpsZone z, List<OpsEnemy> es) => z is { Owner: 1, Middle: true, EnemyIn: false } && z.Looked >= 0 && z.Looked <= LookedAgo && AiOps.EnemyAt(es, z.X, z.Z, 750f) < 1f;
    // who stays: at least one, then as long as it fits
    internal static List<int> Stay(List<(int id, bool team, bool house, float value)> squads, float worth)
    {
        var l = new List<int>(); float sum = 0f; foreach (var s in squads.OrderBy(s => s.team ? 0 : 1).ThenBy(s => s.house ? 0 : 1).ThenBy(s => s.value)) if (l.Count == 0 || sum + s.value <= worth) { l.Add(s.id); sum += s.value; } return l;
    }
}
