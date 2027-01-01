// One scout looks at a zone nobody has looked at (Virgil V920, 1 Jan 2027). Measured in 50 matches of 1.0.0: in two of three questions from 420 s on there is a zone of 4 points or more, not ours, that nobody has seen for 10 minutes and no group goes to;
// recon bought for it does not get there, since scouts drive only ahead of the groups, and a small group that could go there exists almost never. In 88 % of these cases the team has two scouts or more: one can be spared.
// Here is who goes, where, and when it is over; CommanderScout.cs drives. No game types, so that ai-sim "look" can check it
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal sealed class AiLook
{
    internal const float From = 420f, NotFor = 600f, Most = 420f, Quiet = 600f; internal const int Points = 4;   // seconds: of the match; without a look; for a trip; after one that did not get there
    internal struct Place { public int Id, Points, Owner, Looked; public float X, Z; public bool Going; }   // Owner 1: ours. Looked: seconds ago, -1 never. Going: a group of ours has it for its zone
    internal struct Scout { public int Unit, Bot; public float X, Z, Cost; public bool Drives, Free; }       // Drives: no helicopter. Free: not in repair, not under an order of the server
    internal int Unit = -1, Bot, Zone = -1; internal float Left, Way, Nearest, Cost; readonly Dictionary<int, float> quiet = new();   // the trip that is on, Unit -1: none
    internal bool On => Unit >= 0;
    static float D(float x, float z, float x2, float z2) => MathF.Sqrt((x - x2) * (x - x2) + (z - z2) * (z - z2));
    /// <summary>a trip begins: the nearest pair of a scout on wheels or tracks and such a zone, when another free scout stays with the groups</summary>
    internal bool Start(float age, List<Place> places, List<Scout> scouts)
    {
        if (On || age < From || scouts.Count(s => s.Free) < 2) return false;
        var l = (from p in places where p.Points >= Points && p.Owner != 1 && !p.Going && (p.Looked < 0 || p.Looked >= NotFor) && !(quiet.TryGetValue(p.Id, out float q) && age < q)
                 from s in scouts where s.Drives && s.Free select (p, s, d: D(p.X, p.Z, s.X, s.Z))).OrderBy(x => x.d).ThenByDescending(x => x.p.Points).ThenBy(x => x.p.Id).ThenBy(x => x.s.Unit).ToList();
        if (l.Count == 0) return false; var (to, who, way) = l[0]; Unit = who.Unit; Bot = who.Bot; Zone = to.Id; Left = age; Way = Nearest = way; Cost = who.Cost; return true;
    }
    /// <summary>how the trip ended, "": it goes on. here: where the scout is, null: not known</summary>
    internal string End(float age, List<Place> places, bool lives, (float x, float z)? here)
    {
        if (!On) return ""; var p = places.FirstOrDefault(p => p.Id == Zone); if (here is { } h) Nearest = Math.Min(Nearest, D(p.X, p.Z, h.x, h.z));
        string how = p.Looked >= 0 && p.Looked < age - Left ? "looked at" : !lives ? "lost" : age - Left >= Most ? "time over" : "";
        if (how == "") return ""; if (how != "looked at") quiet[Zone] = age + Quiet; Unit = -1; return how;
    }
    internal void Stop() => Unit = -1;   // the number was set to 0
}
