// Smoke on a vehicle that an anti-tank missile has just hit (Virgil V927, 1 Jan 2027; Osama 31 Dec 2026, 21:18: "Or you can smoke ON the retreating vehicle"). In 37 matches of 1.0.0 missile squads took 19 % of what the general lost on the ground.
// He had not seen nine of ten of them, and the squad stays: 80 % of the vehicles it killed after its first missiles drove in later. His own vehicle's place he knows, and a cloud there hides it and those who come after it.
// Here is what decides; CommanderHitSmoke.cs sees the hits and gives the order. No game types, so that ai-sim "hit-smoke" can check it. Units: 1 = 2 m
using System;
namespace FreedomArrow;

internal static class AiHitSmoke
{
    internal const float Follow = 75f, Close = 150f, Wait = 10f, After = 90f;   // others of ours so near a wreck; a known enemy squad so near: no smoke; how long a hit waits for a mortar that loads; when it is looked at again
    internal struct Case { public bool Lives, Cloud, Most; public int Near; public float Squad, Ready; public string Why; }   // Near: other vehicles of ours within Follow; Squad: the nearest known enemy squad; Ready: seconds until a mortar can fire, below 0 none, and Why
    /// <summary>"": a cloud now; "wait": a mortar is loading; else what stands in the way. since: seconds since the hit; a hit that could not be looked at in time (his own word set the smoke aside) gets none</summary>
    internal static string Decide(Case c, float since) =>
        since > Wait ? "late" : !c.Lives && c.Near == 0 ? "alone" : c.Squad < Close ? "close" : c.Cloud ? "cloud" : c.Ready < 0f ? c.Why.Contains("no smoke shells") ? "shells" : c.Why.StartsWith("out of range") ? "range" : "mortar"
        : c.Most ? "most" : c.Ready <= 0f ? "" : since + c.Ready <= Wait ? "wait" : "reloading";
    // an anti-tank missile: guided (it has a seeker), against armour, for ground targets, and through 100 mm at least. Not the small guided rounds against men
    internal static bool AntiTank(bool heat, float pen, bool ground) => heat && pen >= 100f && ground;
    // did this missile hit? It is gone, and the health of its target fell between the last look at it in the air and now
    internal static bool Struck(float before, float now) => before > 0f && (now <= 0f || now < before - 0.01f);
}
