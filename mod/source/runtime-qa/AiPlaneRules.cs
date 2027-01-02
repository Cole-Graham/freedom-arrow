namespace FreedomArrow;
// Rules for the planes the commander flies, as plain numbers in and out, so that ai-sim can test them (jobs-test, K1 and K2). Osama 25 Dec 2026: "Is there any way we can prevent the AI from suiciding it's planes?"
internal static class PlaneRules
{
    // A strike plane with missiles or rockets that has not fired. Match g118, F-16C 294: it got the best target anew every 8 s, ranked by worth less distance / 50, so the nearer it came the nearer the target it was turned to; the last order was
    // 1,172 away, 3 s after "climbs to fire", and 5 s later it lay in the hill with 75 % fuel and no hit. In 16 matches 25 of 79 strike planes got an order at under 1,500, most of them were shot down or badly hit seconds later.
    // Keeps: from here on it keeps its aim. Fresh: another one must be this far from the plane, so it has room for a new run. Close: half its weapon's range and still not fired: home. Not a fixed 1,500: an AGM-65H reaches 1,250, and the
    // first one left at about 1,390 from the aim in the median of 56 planes (counted from the order, 250 a second)
    internal enum Strike { Keep, Order, Home } internal const float Keeps = 4000f, Fresh = 3000f, Every = 8f;
    // Virgil V486-3, 30 Dec 2026: after its last round a plane turns away from the AA it knows, not over it. (px, pz) where it is, (vx, vz) its course; the two turns, 110 degrees left and right and 900 on; the one that keeps further from all known AA on the
    // way there and on the first 2,000 home; equal within 100: the shorter way home. side: -1 left, 1 right, 0 no course known
    internal static (float x, float z, int side) TurnAway(float px, float pz, float vx, float vz, float hx, float hz, System.Collections.Generic.IReadOnlyList<(float x, float z)> aa)
    {
        float v = System.MathF.Sqrt(vx * vx + vz * vz); if (v < 1f) return (px, pz, 0); vx /= v; vz /= v; (float x, float z, int side) best = (px, pz, 0); float bestNear = -1f, bestWay = 0f;
        foreach (int side in new[] { -1, 1 })
        {
            float a = side * 110f * System.MathF.PI / 180f, c = System.MathF.Cos(a), s = System.MathF.Sin(a), x = px + (vx * c + vz * s) * 900f, z = pz + (vz * c - vx * s) * 900f; float way = System.MathF.Sqrt((hx - x) * (hx - x) + (hz - z) * (hz - z)), near = 9999f, k = way < 1f ? 0f : System.Math.Min(1f, 2000f / way);
            foreach (var (qx, qz) in aa) near = System.Math.Min(near, System.Math.Min(Near(qx, qz, px, pz, x, z), Near(qx, qz, x, z, x + (hx - x) * k, z + (hz - z) * k)));
            if (best.side == 0 || near > bestNear + 100f || near > bestNear - 100f && way < bestWay) { best = (x, z, side); bestNear = near; bestWay = way; }
        }
        return best;
    }
    static float Near(float qx, float qz, float ax, float az, float bx, float bz) { float dx = bx - ax, dz = bz - az, l = dx * dx + dz * dz, t = l < 1e-3f ? 0f : System.Math.Clamp(((qx - ax) * dx + (qz - az) * dz) / l, 0f, 1f), x = ax + dx * t - qx, z = az + dz * t - qz; return System.MathF.Sqrt(x * x + z * z); }
    internal static float Close(float reach) => 0.5f * System.Math.Max(reach, 800f);
    // left: to its aim, below 0 when it has none; offered: to the best target now, below 0 when there is none
    internal static Strike Next(float left, float offered, float sinceOrder, float reach, bool fired)
    {
        if (fired) return Strike.Keep; if (left >= 0f && left < Close(reach)) return Strike.Home;
        if (offered < 0f || sinceOrder <= Every) return Strike.Keep; return left >= 0f && left < Keeps && offered < Fresh ? Strike.Keep : Strike.Order;
    }
    // The ordinary bots (Lateralus 28 Dec 2026, 15:29: "Do it for regular bots"): has a strike plane anything to attack? By what is aboard, as Commander.Bombing, GuidedRun and the patrol order use it: guided bombs up to 8,000 from the defended spot,
    // other bombs 2,500, missiles, rockets and an anti-tank gun 6,000 from where it patrols or is now. Distances to the nearest known enemy group, below 0: none known. A group is known for 30 s after it was last seen
    internal const float NoTarget = 10f, OrderStarts = 10f, GunHunt = 90f, NoRebuy = 100f;   // home after so long without one; an attack order has begun after so long, from then on the plane itself is asked (Commander.Attacking); the way to enemy artillery, until the next patrol order; so long the bot buys no other strike plane, else it would buy the next one at once
    // Busy: an attack that has begun is never broken off because its target is out of sight (Lateralus 28 Dec 2026: "it should still let it bomb the last known position")
    internal static bool Busy(bool attacking, float sinceOrder, float sinceArtillery) => attacking || sinceOrder < OrderStarts || sinceArtillery < GunHunt;
    internal static bool HasTarget(bool guided, bool dumb, bool direct, float spot, float patrol) => guided && spot >= 0f && spot < 8000f || dumb && spot >= 0f && spot < 2500f || direct && patrol >= 0f && patrol < 6000f;
    // The ground guard, once a second. above: height over the ground; before: at the last look (below 0: not known); dt: the seconds between. Low flight is 100 over the ground. Under Lowest it acts. Soon: at this rate it is under Floor in
    // Ahead seconds. That is only written down: a plane that is ordered from 400 to 100 comes down fast too (by the way a climb takes, about 75 a second), and no log has the heights yet. A dive of 20 degrees at 280 a second falls 95 a
    // second, so Lowest alone can be too late for one; the lines will show it
    internal const float Lowest = 60f, Floor = 40f, Ahead = 2.5f; internal enum Ground { Fine, Soon, Low }
    internal static Ground Look(float above, float before, float dt) => above < Lowest ? Ground.Low : before >= 0f && dt > 0.2f && dt < 3f && above < before && above - (before - above) / dt * Ahead < Floor ? Ground.Soon : Ground.Fine;
    // The radius of a patrol order: what the game attacks by itself, each second, within it. Helicopters only for planes whose missile can hit one. Until 25 Dec 2026 every plane with air weapons had 4,000 for them: the MiG-29S's R-77 cannot hit
    // one, only its gun can, and BotPlaneGuns refuses a gun run, so it hung on an attack it did not fly. Matches g109 to g119: 39 of 295 orders home of the normal AI were not obeyed, 23 of these planes circled on the spot for about 80 s
    // (8 of the 9 that ran dry in g113 to g118), the others, mostly Su-24MP with rockets left, flew on at the enemy
    internal static (int ground, int helis, int air) Patrol(bool strikers, bool air, bool hitsHelis) => (strikers ? 6000 : 0, air && hitsHelis ? 4000 : 0, air ? 4000 : 0);
    // On its way home: order it again? then: how far from its plane spawn at the last look, now: this time. The first look after 12 s, not 10: a plane that flies the other way first turns. Of the 272 that did not circle 52 were not nearer after
    // 10 s, 23 after 12, and nearly all of these 23 never went home. Not within AtHome: there the game takes it off the map, and a new order starts that again
    internal const float LookAgain = 12f, Closes = 300f, AtHome = 1500f;
    internal static bool Again(float then, float now) => now > AtHome && then - now < Closes;
    // Guided bombs, one for each target ("THE AI SHOULD BE SPLITTING JDAMS NOT STACKING IT ALL ONTO 1 TARGET", Osama 26 Dec 2026). Until then a plane with more bombs than targets gave the best ones a second, third and fourth: in the test
    // matches up to g123 108 of 259 strikes had all their bombs on one target. split: a bomb without a target of its own stays on the plane (the game ends a precision strike when its last point is used)
    // most: how many bombs each target may get, 1 when it is not given. Every target gets its first before one gets its second
    internal static int[] Shares(int targets, int bombs, bool split, params int[] most)
    {
        if (targets <= 0) return new int[0]; var l = new System.Collections.Generic.List<int>();
        for (int round = 0; l.Count < bombs; round++) { int had = l.Count; for (int k = 0; k < targets && l.Count < bombs; k++) if (!split || round < (k < most.Length ? most[k] : 1)) l.Add(k); if (l.Count == had) break; }
        return l.ToArray();
    }
    // "it should be 2 bombs max per tank, for 1000lb and higher, it should be 1" (Osama 26 Dec 2026, 23:5x). By the damage of the guided bomb: 26 = 500 lb, 36 = 1,000 lb, 56 = 2,000 lb. The guided cluster bombs (8.5) are 1,000 lb ones
    internal static bool Small(float damage) => damage >= 10f && damage < 36f; internal static int Most(bool tank, bool small) => tank && small ? 2 : 1;
    // The correction on the way in: every target keeps its bomb, at its new place, or at its last one while it is only out of sight (stays); a free bomb goes to a new target apart from the others. Osama's match of 26 Dec: two bombs for two
    // targets, 12 s later both on one tank, 0.8 s apart, because the other one was out of sight
    internal static System.Collections.Generic.List<(int uid, T at)> Corrected<T>(System.Collections.Generic.List<(int uid, T at)> old, System.Collections.Generic.List<(int uid, T at)> now, int bombs, System.Func<(int uid, T at), bool> stays, System.Func<T, T, float> apart)
    {
        var l = new System.Collections.Generic.List<(int uid, T at)>();
        foreach (var o in old) { if (l.Exists(x => x.uid == o.uid)) continue; int i = now.FindIndex(x => x.uid == o.uid); if (i >= 0) l.Add(now[i]); else if (stays(o)) l.Add(o); }
        foreach (var n in now) if (l.Count < bombs && !l.Exists(x => x.uid == n.uid || apart(x.at, n.at) < Blast)) l.Add(n);
        return l;
    }
    internal const float Blast = 75f;
    // Short-range AA after a helicopter (Osama 27 Dec 2026, 22:5x: "I noticed the AI brings its shorad like MML to the frontlines"; Virgil, NOTE145: 3 of 3 such vehicles of his two matches drove to 600 from the helicopter, which hovers over its own
    // line, and stood 170 to 400 from his ground units before all of ours). The hunt itself is his order of 23 Dec; it gets bounds. Reach: no figure in the tables = 900
    // Low until it has to be high (Osama 27 Dec 2026, 22:57: "when planes are attacking or dropping their bombs they should have afterburner on and fly low only until they need to fly high to drop bombs"; Virgil, NOTE146). Measured over 67 bots:
    // planes with guided bombs were high all the way in, 100 % of the time, SEAD planes 40, fighters 16, on the way home 0. Read in the game (build 27569374): a precision strike flies to a point at 400 whatever height is ordered
    // (PrecisionStrikeCommand.UpdateSteeringPoint), and a bombing run orders the plane to its height when it starts (AirstrikeCommand.OnActivate); both were given 8,000 before the target. So the order itself has to wait
    internal static bool Approach(float left, float orderAt, bool ordered, bool fired) => orderAt > 0f && !ordered && !fired && left > orderAt;
    internal static bool BombHigh(float left, float climb, float orderAt, bool ordered) => orderAt > 0f ? ordered || left < Math.Min(climb, orderAt) : left < climb;
    // atPost: at its place behind the front; sam: distance to the nearest known one, below 0 none
    internal static bool SeadHigh(bool atPost, bool postLow, float sam, float reach, float margin) => atPost && !postLow || sam >= 0f && sam < Math.Max(reach, 3000f) + margin;
    // how near a SEAD plane goes: today, or far (sead_fire_far), but so near that its own missile reaches
    internal static float SeadStand(bool escorts, float far, float reach) => far <= 0f ? escorts ? 1800f : 2500f : Math.Max(1000f, Math.Min(far, Math.Max(reach, 1200f) - 200f));
    // A fighter and an enemy plane (Virgil, NOTE193 to NOTE195). 90 matches, 239 fighters: 30 were hit by an enemy plane, shot at from about 4,000; the first missile took 17 of 20 health in 4 to 6 s. 11 had no order against it before the hit and 8 never fired.
    // 16 were ordered home for their health; of the 26 of the opening 15 died by a second hit of a plane, nearly all on that way home. missiles: it has one for planes; far: to the enemy; reach: of its own missile; closest: how near to the enemy it may fly (the
    // line it must not cross, the known SAMs); aimed: the enemy plane aims at it. Close in: at 1,150 a missile needs 5 s for 5,500, and both fly at each other, so what is missing to its own reach is gone sooner than the second one arrives
    internal enum Duel { None, Attack, Close, Away }
    internal static Duel Fight(bool missiles, bool aimed, float far, float reach, float closest) => !missiles || reach <= 0f ? Duel.None : far <= reach ? Duel.Attack : closest <= 0.95f * reach ? Duel.Close : aimed ? Duel.Away : Duel.None;
    // fighter_dive (Osama 28 Dec 2026: "can you just have them dive our fighters", "instead of hovering"; Virgil, V285): 1 = in the opening, 2 = the whole match
    internal static bool Dives(float number, bool open) => number >= 1.5f || number >= 0.5f && open;
    // the dive: at the enemy plane from any distance. toGo: to the nearest point to it that it may fly to; turned: it was sent back less than TurnsFor seconds ago. Away only when the line or a SAM keeps it out of its own reach
    internal static Duel Dive(bool missiles, bool aimed, float far, float reach, float closest, float toGo, bool turned) => !missiles || reach <= 0f ? Duel.None : far <= reach ? Duel.Attack : closest <= 0.95f * reach ? Duel.Close : aimed || turned || toGo < 600f ? Duel.Away : Duel.Close;
    internal const float TurnsFor = 8f;
    // the line a fighter may not cross, from our spawn. keep: this far from the enemy's spawn at least (open_heli_spawn_keep). fightKeep (fighter_fight_keep, Virgil V1082, V1094): in a fight that has begun this distance takes its place, 0 = the same one. 268 opening fighters in 90
    // matches: of 150 that fought 129 came to this line within 30 s, 6 s after their first move in the middle, and turned their back; 37 of the 42 lost ones are among them. 4,500 leaves of the 3,000 past the front: Parnu 321, Central Village 585, Daugavpils 1,062, Chernyakhovsk
    // 350 short of it, there the post and 400 decide. With 2,500: 2,321, 2,585, 3,000, 1,160. Never below the line without a fight
    internal static float Line(float hold, float front, float len, float chase, float keep) => Math.Max(hold + 400f, chase > -700f ? Math.Min(front + chase, len - keep) : front + chase);
    internal static float FightLine(float line, bool fights, float front, float len, float chase, float fightKeep) => fights && fightKeep > 0f ? Math.Max(line, Math.Min(front + chase, len - fightKeep)) : line;
    internal const float MissileFlies = 8f, OpenFor = 240f, HeliBreak = 450f;   // HeliBreak: the game flies an attack on a helicopter as a dive that ends 100 from it (PLANE_VS_HELI_DIVE_END_DISTANCE), so it is ended here
    // the hunt for a helicopter: go on, or why not. heli and plane: distances to the enemy's spawn
    internal enum Hunt { Go, Spawn, Near } internal static Hunt Hunts(float heli, float plane, float far, float keep) => heli < keep || plane < keep + 300f ? Hunt.Spawn : far < HeliBreak ? Hunt.Near : Hunt.Go;
    static float Dist(float ax, float az, float bx, float bz) => (float)Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    // back towards the spawn, 100 at a time, until no foe is within keep; 300 from the spawn it ends
    internal static (float x, float z) BackFrom(float x, float z, float sx, float sz, System.Collections.Generic.List<(float x, float z)> foes, float keep)
    {
        for (float d = Dist(x, z, sx, sz); d > 300f && foes.Exists(f => Dist(f.x, f.z, x, z) < keep); d = Dist(x, z, sx, sz)) { float k = Math.Min(100f, d - 299f) / d; x += (sx - x) * k; z += (sz - z) * k; } return (x, z);
    }
    // the drive of a long-range SAM (sam_turn; NOTE156: 83 of 141 lost ones were on the road, 63 of them had come nearer to the enemy). Bad: a foe within keep of the place, or of the way there when the way leads towards it. A foe that is near now does
    // not count when the way leads off
    internal static bool WayBad(float hx, float hz, float x, float z, System.Collections.Generic.List<(float x, float z)> foes, float keep)
    {
        float vx = x - hx, vz = z - hz, len = vx * vx + vz * vz;
        foreach (var f in foes) { if (Dist(f.x, f.z, x, z) < keep) return true; float k = len < 1f ? 0f : Math.Clamp(((f.x - hx) * vx + (f.z - hz) * vz) / len, 0f, 1f), way = Dist(f.x, f.z, hx + k * vx, hz + k * vz); if (way < keep && way < Dist(f.x, f.z, hx, hz) - 100f) return true; }
        return false;
    }
    // its place, further back towards the spawn until that is no longer so. false: there is none, then the place that is furthest from the nearest foe
    internal static bool SamPlace(float hx, float hz, ref float x, ref float z, float sx, float sz, System.Collections.Generic.List<(float x, float z)> foes, float keep)
    {
        float bx = x, bz = z, best = -1f;
        for (int n = 0; n < 200; n++)
        {
            if (!WayBad(hx, hz, x, z, foes, keep)) return true; float near = 99999f; foreach (var f in foes) near = Math.Min(near, Dist(f.x, f.z, x, z)); if (near > best) { best = near; bx = x; bz = z; }
            float d = Dist(x, z, sx, sz); if (d < 1f) break; float k = Math.Min(100f, d) / d; x += (sx - x) * k; z += (sz - z) * k;
        }
        x = bx; z = bz; return false;
    }
    // the afterburner: the rest of the tank must cover the way home without it. fires: from "climbs to fire" until its last shot it stays on as long as that is so, else it goes off under a quarter of the tank
    internal static bool Burns(float fuel, float home, bool fires) => fires ? fuel > home : fuel > Math.Max(0.25f, home + 0.08f);
    // fighter_cruise (Virgil, V838, 31 Dec 2026): a fighter flies to its post and waits there without the burner. Of 75 opening fighters with the small tank (270 s, 60 s with it on) 57 were on their way home for fuel before t=90, 35 of them without a
    // fight; of 81 with a bigger tank none. The burner empties the tank 4.5 times as fast, and the game's red line rises with it: way / speed now x use now, and 20 s (FuelSystem.InternalUpdate, AircraftHelper.TryGetCostToSpawn). Home: the same line for a
    // flight without the burner, at the speed of the slowest fighters. tank: seconds of fuel without it
    internal const float CruiseSpeed = 225f, FuelSpare = 20f; internal static float Home(float way, float tank) => (way / CruiseSpeed + FuelSpare) / Math.Max(1f, tank);
    internal static bool Cruise(float fuel, float home, bool engaged) => engaged && fuel > home;
    // how an anti-radar missile ended (SeadLog). type: what the game says it hit (1 ground, 2 water, 3 unit, 4 building, 5 near its target, 6 infantry, 100 another missile), 0 ran out, below 0 no word (offline); own: that was its target
    internal static string MissileEnd(bool down, int type, bool own, bool dead, bool radar) => down || type == 100 ? "shot down" : own ? "hit" : type is 3 or 5 or 6 ? "hit another unit" : dead ? "target gone" : !radar ? "radar off" : type is 1 or 2 or 4 ? "hit the ground" : "ran out";
    // an AA squad on the hunt goes back when no helicopter was seen for quiet seconds (0 = off); Fresh: a helicopter seen this long ago still counts for a hunt (12 s, or less when quiet is less: else it would go back and start again)
    internal static bool HuntOver(float quiet, bool hunts, float unseen) => quiet > 0f && hunts && unseen >= quiet;
    internal static float HuntFresh(float quiet) => quiet > 0f ? Math.Min(12f, quiet) : 12f;
    internal const float HuntAt = 600f, HuntReach = 900f, BehindWave = 150f, PullBack = 550f;
    // the place to fire from: 600 from the helicopter, then back toward our spawn in steps of 100 until no known ground enemy is within keep and a vehicle stands 150 or more behind its group's wave; false when the helicopter is out of reach there
    internal static bool HuntPlace(float hx, float hz, float px, float pz, float sx, float sz, float wx, float wz, bool vehicle, float reach, System.Collections.Generic.List<(float x, float z)> foes, float keep, out float x, out float z)
    {
        static (float x, float z) Unit(float a, float b) { float l = System.MathF.Sqrt(a * a + b * b); return l < 0.01f ? (0f, 0f) : (a / l, b / l); }
        static float D(float ax, float az, float bx, float bz) => System.MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        var own = Unit(px - hx, pz - hz); var back = Unit(sx - hx, sz - hz); var mix = Unit(2f * own.x + back.x, 2f * own.z + back.z); x = hx + mix.x * HuntAt; z = hz + mix.z * HuntAt; if (reach <= 0f) reach = HuntReach; var home = Unit(sx - wx, sz - wz);
        for (int k = 0; k < 60; k++)
        {
            if (D(x, z, hx, hz) > reach) return false; float ax = x, az = z;
            if (!foes.Exists(f => D(f.x, f.z, ax, az) < keep) && (!vehicle || (x - wx) * home.x + (z - wz) * home.z >= BehindWave)) return true;
            var step = Unit(sx - x, sz - z); if (step == (0f, 0f)) return false; x += step.x * 100f; z += step.z * 100f;
        }
        return false;
    }
    // A strike plane is bought only for a target its own weapon takes when it gets there. Osama's match of 26 Dec 2026 on rc.2 (game-01f2afbd): 9 strike planes bought in 32 minutes, 5 went home 12 to 26 s later with "no target
    // (worth a run)", each with its SEAD escort, and each such purchase kept the next strike away for 100 s. Four of the five were bought for a target of another kind: an XQ-58A and an F-15EX with guided bombs and an F-15E with Mavericks
    // "against 210 / 195 points close together", an F-111F with bombs for one vehicle worth 300. The run asks its own question: guided bombs drop by precision strike (150 points within one blast: guided), a plane with missiles and no
    // bombs needs a vehicle (missile), every other one the points close together (drop). The same XQ-58A bought "for guided bombs against targets worth 150" flew and dropped both times
    // Once a plane with bombs is out it finishes its run (Osama 26 Dec 2026, 23:57: "they should just target the last known positions of good targets", "once the plane is out, it shouldn't call it off unless its a driect attack
    // plane like a maverick that needs units to be spotted"). Until then it went home after 6 s without a target in sight: 5 of 9 in his match on rc.2. Now, when nothing is in sight: where a good target was last known, by the same
    // worth as in sight ("good targets"; "nothing under 150 gets a bomb", 24 Dec). LastKnown is what the team remembers at all: Commander forgets an enemy not seen for 75 s. Stale: older than a sighting, so its last known place and no
    // guess of where it drove. No good target known at all: it goes home, as before. A plane with missiles and no bombs is as before
    internal const float LastKnown = 75f;
    internal static float Memory(bool missile, bool fresh, bool still, bool last) => missile ? 25f : fresh ? 12f : last ? LastKnown : still ? 45f : 20f;
    internal static bool Stale(bool still, float age) => age >= (still ? 45f : 20f);
    internal const int DropWorth = 180, AimWorth = 150;
    internal static bool Fits(int guidedBombs, bool bombs, int missiles, int drop, int missile, int guided) => bombs && guidedBombs > 0 ? guided >= AimWorth : !bombs && missiles > 0 ? missile >= AimWorth : drop >= DropWorth;
}
