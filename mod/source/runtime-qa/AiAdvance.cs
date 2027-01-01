// The clock of an attack by the shells (advance_fire; Osama 31 Dec 2026, 20:50: "The AI should still prep advances with artillery and smoke"; Virgil V779 1, V782 2). Seven matches of 1.0.0d: in 64 % of the attacks that had guns at all the first vehicle
// was in contact before the first shell hit, and 91 % of the lost tanks took their first damage in the attack. So: the shells are ordered while the group drives, and a wave that is not out yet waits for the impact, never for units.
// Only numbers in here, no game object, so that tools/ai-sim can test it ("ai-sim advance"). Distances in units (1 = 2 m), times in seconds.
namespace FreedomArrow;

internal static class AiAdvance
{
    internal const float Speed = 7.6f;        // 55 km/h across country
    internal const float Lead = 10f;          // the first shells come down so long before the first vehicle is in sight
    internal const float SmokeLead = 15f, SmokeStands = 60f;
    // from the order to the first hit, measured on 171 missions of the host logs (trade-1231/flight.py): mortars 5 + 9 s, over 1,200 away 12 + 8; howitzers and rockets 5 + 10, over 1,200 away 13 + 32 (five cases)
    internal static float Land(bool mortar, float d) => d < 1200f ? 15f : mortar ? 20f : 45f;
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
}
