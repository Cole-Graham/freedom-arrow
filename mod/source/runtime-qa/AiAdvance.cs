// The clock of an attack by the shells (advance_fire; Osama 31 Dec 2026, 20:50: "The AI should still prep advances with artillery and smoke"; Virgil V779 1, V782 2). Seven matches of 1.0.0d: in 64 % of the attacks that had guns at all the first vehicle
// was in contact before the first shell hit, and 91 % of the lost tanks took their first damage in the attack. So: the shells are ordered while the group drives, and a wave that is not out yet waits for the impact, never for units.
// Only numbers in here, no game object, so that tools/ai-sim can test it ("ai-sim advance"). Distances in units (1 = 2 m), times in seconds.
namespace FreedomArrow;

internal static class AiAdvance
{
    internal const float Speed = 7.6f;        // 55 km/h across country
    internal const float Lead = 10f;          // the first shells come down so long before the first vehicle is in sight
    internal const float SmokeLead = 15f, SmokeStands = 60f;
    // From the order to the first shell on the ground = aiming + flight. The aiming is the table's (AiFacts): 160 missions of the host logs took just that, 4 to 6 s for the mortars and 13 s for the PLL-09, at every distance (trade-1231/flight2.py; until V805 it was taken for a matter
    // of distance). The flight: 8 to 10 s for mortars, 28 s for the PLL-09, 32 s for the few howitzers and rockets seen. Quick: "a mortar. I mean one that has a low aim time" (Osama 31 Dec 2026, 22:00)
    internal const float QuickAim = 6f; internal static bool Quick(float aim) => aim <= QuickAim;
    internal static float Land(float aim) => aim + (Quick(aim) ? 10f : 30f);
    // seconds until the first unit is in sight of the nearest known enemy
    internal static float Eta(float front, float sight) => Math.Max(0f, (front - sight) / Speed);
    internal struct Look
    {
        public float Eta;        // as above
        public float Ready;      // seconds until a gun that reaches the place can fire, 0 now, below 0: there is none
        public float Land;       // of that gun
        public float Falls;      // seconds until the shells that were ordered come down, 0 or less: they are down; NaN: none ordered
        public float Held, Most; // so long it has waited, and may wait
        public bool Out;         // its wave is out: nothing is held any more
        public bool NoWait;      // the general said "wait": false or go now
    }
    // order: fire now. hold: the wave does not set out yet
    internal static (bool order, bool hold) Decide(Look q)
    {
        bool none = float.IsNaN(q.Falls), order = none && q.Ready == 0f && q.Eta <= q.Land + Lead;
        if (q.Out || q.NoWait || q.Held >= q.Most) return (order, false);
        if (!none) return (false, q.Falls > q.Eta);
        if (q.Ready < 0f) return (false, false);                                     // no gun: nobody waits
        float comes = q.Ready + q.Land; return (order, comes <= q.Most - q.Held && comes > q.Eta);
    }
    // smoke last: it stands SmokeLead before the first vehicle is in sight, and never where we fight already. clear: no vehicle or squad of ours is within sight of the place
    internal static (bool order, bool hold) Smoke(Look q, bool shellsDown, bool clear)
    {
        bool none = float.IsNaN(q.Falls), order = none && clear && shellsDown && q.Ready == 0f && q.Eta <= q.Land + SmokeLead && (!q.Out || q.Eta >= q.Land);
        if (q.Out || q.NoWait || q.Held >= q.Most) return (order, false);
        if (!none) return (false, q.Falls > q.Eta);
        float comes = q.Ready + q.Land; return (order, clear && q.Ready >= 0f && comes <= q.Most - q.Held && comes > q.Eta);
    }

    // ---- the wall of a push (Osama 31 Dec 21:33: "Line smoke fire can be used when the AI wants to push"; 17:22: "before a push he smokes known enemy defensives positions"; Virgil V794). The only place where its two ends are chosen.
    // It lies ON the known positions, from the outermost one to the outermost one, when one cloud does not cover them. One short salvo closes (shells - 1) x Step at most; a wider front gets it on its dearest part, never a second salvo
    // CloudRadius is Ammunitions.SmokeRadius of every mortar smoke shell, in units (1 unit = 2 m, the unit card shows twice the table): 50 units = 100 m, a cloud blocks the view over 200 m. Step: 80 units = 160 m from cloud to cloud, a fifth of overlap.
    // So three shells make a line of 160 units = 320 m with smoke over 260 units = 520 m
    internal const float CloudRadius = 50f, Step = 80f;
    internal static float SmokeMax(float gun, float smoke) => smoke > 0f ? Math.Min(gun, smoke) : gun;   // gun: as the game says; smoke: of the smoke shell, 0 = not known
    internal static ((float x, float z) from, (float x, float z) to, float worth, int covered)? Wall(IReadOnlyList<(float x, float z, float cost)> foes, int shells)
    {
        if (foes.Count < 2 || shells < 2) return null; float most = (shells - 1) * Step; static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        float One((float x, float z, float cost) c) => foes.Where(e => D(e.x, e.z, c.x, c.z) <= CloudRadius).Sum(e => e.cost); float cloud = foes.Max(One); ((float x, float z) from, (float x, float z) to, float worth, int covered)? best = null; float len = 0f;
        for (int i = 0; i < foes.Count; i++) for (int j = 0; j < foes.Count; j++)
        {
            if (i == j) continue; var a = foes[i]; var b = foes[j]; float d = D(a.x, a.z, b.x, b.z); if (d <= CloudRadius) continue; float k = Math.Min(1f, most / d); float bx = a.x + (b.x - a.x) * k, bz = a.z + (b.z - a.z) * k, l = d * k;
            float Far((float x, float z, float cost) e) { float t = Math.Clamp(((e.x - a.x) * (bx - a.x) + (e.z - a.z) * (bz - a.z)) / (l * l), 0f, 1f); return D(e.x, e.z, a.x + (bx - a.x) * t, a.z + (bz - a.z) * t); }
            var on = foes.Where(e => Far(e) <= CloudRadius - 10f || D(e.x, e.z, a.x, a.z) < 1f).ToList(); float w = on.Sum(e => e.cost); if (best == null || w > best.Value.worth + 0.5f || Math.Abs(w - best.Value.worth) <= 0.5f && l < len - 1f) { best = ((a.x, a.z), (bx, bz), w, on.Count); len = l; }
        }
        return best != null && best.Value.worth > cloud + 0.5f ? best : null;   // one cloud covers as much: one cloud
    }
}
