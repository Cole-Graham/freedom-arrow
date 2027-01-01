// The LLM's team: what one squad on foot does now. One decision a squad a second, in one place, by ranked rules; the first that applies wins. No game types, so tools/ai-sim ("squad") tests every rule.
// Until 24 Dec 2026 thirteen parts of the commander sent squads, with eight meanings of "enemy in range"; one let a squad leave its building and the next called it back.
// The ranks, with Osama's words:
//  R1 takes fire outside a building: into the nearest one, nothing else until it is inside. "whenever infantry takes fire, it goes into the nearest building", "no exceptions". Trees when no building is within 600.
//  R2 in a building with an enemy in its own range, or shot at from inside it: stays and fights. "staying in the building and fighting"
//  R3 in a building, shot at from beyond its own range: out by the far side, into cover the shooter does not see. "they can leave the OPPOSITE side to take cover"
//  R4 outside with an enemy in its range: the nearest cover, a building before trees. "they NEVER fight while in the open"
//  R5 missile teams hold a high building with a wide view and never advance. "they are the anchors"
//  R6 no contact: on to its group's goal, from building to building. "they must slowly move BUILDING TO BUILDING to push until contact, SLOWLY"
//  R7 stands in the open with nothing to do: the nearest cover. "infantry should never be hanging out in the open"
using System;
using System.Collections.Generic;
namespace FreedomArrow;

internal enum SquadKind { Rifle, Missile, Recon, Manpads }
internal enum SquadPlace { Open, Trees, Building }
// what the planners want of a squad (SetIntent); never a move order. Board: it gets into a vehicle, that order is the vehicle's
internal enum SquadPurpose { None, Advance, Hold, Muster, FallBack, Anchor, Heal, Board }
internal enum SquadState { Idle, Aboard, RunsToCover, Fights, LeavesFarSide, Moves, Waits, Posted }
internal enum SquadDo { None, Stay, Enter, Trees, Leg }

// a place to go to. House, Wood: it is cover. Id: the building (0: none). Open: open ground on the way to it
internal struct SquadSpot { public bool Ok, House, Wood; public float X, Z, Dist, Open; public long Id; }
internal struct SquadSeen { public float X, Z, Age; public bool Foot, Air; }
internal sealed class SquadIntent { public float X, Z, At = -999f; public SquadPurpose Purpose; public string By = ""; public bool House, Hurry; public float WasX, WasZ, WasAt = -999f; public SquadPurpose Was; }   // Hurry: without the waits in between

// The only meaning of "enemy near" for squads. Aircraft never count
internal struct SquadThreat
{
    public bool InReach, ShotAt, Outranged; public float ShotLast, ShooterDist, ShooterX, ShooterZ, Near;
    // soft, at: the squad's own range against squads and against vehicles. shot: aimed at, stressed, or it lost men or health in the last second. from: who shoots, when that is known
    internal static SquadThreat Look(float x, float z, float soft, float at, IEnumerable<SquadSeen> seen, bool shot, (float x, float z, bool foot)? from, float shotLast, float now)
    {
        var t = new SquadThreat { ShotAt = shot, ShotLast = shot ? now : shotLast, Near = 9999f, ShooterDist = -1f }; at = Math.Max(at, soft);
        foreach (var e in seen)
        {
            if (e.Air || e.Age >= 60f) continue; float d = AiSquad.D(e.X, e.Z, x, z); if (d < t.Near) t.Near = d; if (e.Age < 20f && d < (e.Foot ? soft : at)) t.InReach = true;
        }
        if (shot && from is { } f) { t.ShooterX = f.x; t.ShooterZ = f.z; t.ShooterDist = AiSquad.D(f.x, f.z, x, z); t.Outranged = t.ShooterDist > (f.foot ? soft : at); }
        return t;
    }
}
internal sealed class SquadFacts { public float X, Z, FiredAt = -999f; public SquadPlace Place; public long House; public bool Aboard, Fit = true; public SquadKind Kind; public SquadThreat Threat; public SquadIntent Intent; public IReadOnlyList<SquadSeen> Seen = Array.Empty<SquadSeen>(); public float Health = 1f; public SquadNumbers N; }   // Fit: healthy and with ammunition enough to go forward
// Numbers of the server, all 0 = as before (Osama 31 Dec 2026, his match at Bravo: "all the infantry is just running back and forth outside b in a cluster"; Virgil V835, V836, V839).
// WatchWay 1: a way to a post (R5) on which R4 called a squad back is not taken again for 10 min, nor one on which it was shot at (R1); the post itself counts too: Next gives the goal without asking skip. The planner then finds another post (Posts). In 13 matches 52 teams set off for the same house three times or more; 1,087 of 4,369 such legs were called back.
// Forward: in an attack R1 takes the building nearest to the goal among those at most so much further than the nearest one, and the one it just left only when there is no other.
// OtherWay: for so many seconds after it may go again, a squad whose leg was called back takes cover more than 30 degrees aside of that way, nearer to its goal; is there none, it stays and fires. Counted from the end of the stop (Free), which alone is 60 s.
// KeepHouse: in an attack a squad stays in its building under fire from beyond its range (R3) until it has lost so much of its health in there. It narrows "they can leave the OPPOSITE side": only on Osama's word
internal struct SquadNumbers { public float WatchWay, Forward, OtherWay, KeepHouse; }
// the ground as the rules ask for it; the game and the simulator each have one. skip: buildings to leave out
internal interface ISquadGround
{
    SquadSpot House(float x, float z, float within, Func<long, bool> skip);
    SquadSpot Trees(float x, float z, float within);
    // cover within 250 that the shooter does not see and that is not nearer to him
    SquadSpot FarSide(float x, float z, float shooterX, float shooterZ, Func<long, bool> skip);
    // the next cover on the way to the goal, or the goal itself
    SquadSpot Next(float x, float z, float goalX, float goalZ, bool house, Func<long, bool> skip);
}
// all a squad remembers
internal sealed class SquadMind
{
    public SquadState State; public float Since = -999f, EnteredAt = -999f, ContactAt = -999f, LeftAt = -999f, FledAt = -999f, SentAt = -999f; public SquadSpot To; public long Left, Was; public float LastShot = -999f, DrivenAt = -999f, DrivenX, DrivenZ; public int Drives; public float HealthIn = 1f, BackAt = -999f, BackX, BackZ, FromX, FromZ, StartX, StartZ; internal readonly Dictionary<long, float> Avoid = new(); public bool ToPost, Again, WasIn, Driven, Going; public float TryAt = -999f; public string TryWhy = "";
    public float OutOfX = float.NaN, OutOfZ, StillX, StillZ, StillSince = -999f; public string Why = ""; public int Rule, Sent; internal readonly Dictionary<long, float> Shut = new();
}
// Send: the order is new and has to be given to the game; else the squad is still doing it
internal struct SquadAct { public SquadDo Do; public float X, Z; public bool House, Send; public int Rule; public string Why; }

internal static class AiSquad
{
    internal const float Calm = 12f, Dwell = 20f, NoReturn = 90f, AfterDriven = 60f, DrivenLong = 180f, DrivenTwice = 300f, SameWay = 600f, HouseReach = 600f, TreeReach = 300f, AtGoal = 60f, Pace = 3f;
    internal static float D(float ax, float az, float bx, float bz) { float x = ax - bx, z = az - bz; return MathF.Sqrt(x * x + z * z); }
    // the open ground a leg may cross. The only table of it
    internal static float OpenLimit(in SquadThreat t, bool house) => t.InReach ? 45f : t.Near < 700f ? house ? 160f : 60f : 9999f;

    // may an idle squad go on to its group's zone by itself? Not while the group gathers or falls back, by order or by its own plan: only when the wave is in, or on the line of a zone of ours
    internal static bool MayPush(bool ours, bool waveIn, string stance, float still, float calm) => still >= Calm && calm >= Calm && stance is not ("gather" or "retreat") && (ours || waveIn);

    internal static SquadAct Decide(SquadMind m, SquadFacts f, ISquadGround g, float now)
    {
        var t = f.Threat; bool inside = f.Place == SquadPlace.Building; if (D(f.X, f.Z, m.StillX, m.StillZ) > 3f) { m.StillX = f.X; m.StillZ = f.Z; m.StillSince = now; }
        if (t.InReach || t.ShotAt) m.ContactAt = now; float calm = now - m.ContactAt, still = now - m.StillSince;
        if (f.Aboard) { m.State = SquadState.Aboard; m.WasIn = m.Going = false; m.Left = 0; return new SquadAct { Why = "aboard" }; }
        if (inside && (!m.WasIn || m.Was != f.House)) { m.EnteredAt = now; m.HealthIn = f.Health; m.Was = f.House; m.Going = false; if (m.State is SquadState.RunsToCover or SquadState.LeavesFarSide or SquadState.Moves) m.State = SquadState.Waits; } m.WasIn = inside;
        var want = f.Intent?.Purpose ?? SquadPurpose.None; bool away = want is SquadPurpose.Heal or SquadPurpose.Board;
        bool Closed(long id) => m.Shut.TryGetValue(id, out float until) && now < until; bool Left(long id) => id != 0 && id == m.Left && now - m.LeftAt < NoReturn;

        // on its way: kept until it is there or its time is up; then that door is shut for a while
        if (m.State is SquadState.RunsToCover or SquadState.LeavesFarSide or SquadState.Moves)
        {
            bool there = m.To.House ? false : D(f.X, f.Z, m.To.X, m.To.Z) < 15f, late = now - m.Since > 8f + m.To.Dist / Pace;
            if (there || late) { if (there) m.Going = false; if (late && !there && m.To.House) m.Shut[m.To.Id] = now + NoReturn; m.State = SquadState.Idle; }
            else if (m.State == SquadState.Moves && t.ShotAt) { m.State = SquadState.Idle; if (m.To.House) m.Avoid[m.To.Id] = now + SameWay; CalledBack(); }   // R1 takes over; the next time it takes another way
            else if (m.State == SquadState.Moves && t.InReach && f.Place == SquadPlace.Open && !m.ToPost)
            {   // R4 on the way: at a run now, to the cover it goes to or to one that is nearer, never back to the one it came from
                var c = Cover(true); float rest = D(f.X, f.Z, m.To.X, m.To.Z); if ((m.To.House || m.To.Wood) && (!c.Ok || rest <= c.Dist + 10f)) { c = m.To; c.Dist = rest; } if (c.Ok) { if (!c.House || c.Id != m.To.Id) { if (f.N.WatchWay >= 0.5f && m.Rule == 5 && m.To.House) m.Avoid[m.To.Id] = now + SameWay; CalledBack(); } return Start(SquadState.RunsToCover, c, 4, "enemy in range on its way"); } return Go(false, m.Rule, m.Why);
            }
            else { bool again = still > 4f && now - m.Since > 4f && !m.Again; if (again) m.Again = true; return Go(again, m.Rule, m.Why); }
        }

        if (inside)
        {
            if (t.ShotAt && t.Outranged && now - m.FledAt > 40f && !(f.N.KeepHouse > 0f && want == SquadPurpose.Advance && f.Health > m.HealthIn - f.N.KeepHouse))
            {
                var s = g.FarSide(f.X, f.Z, t.ShooterX, t.ShooterZ, id => id == f.House || Closed(id)); if (s.Ok) { m.FledAt = now; m.OutOfX = f.X; m.OutOfZ = f.Z; Drive(); return Start(SquadState.LeavesFarSide, s, 3, "shot at from beyond its range"); }
            }
            if (!away && t.InReach && now - m.EnteredAt >= Dwell && Post(out var up)) return up;
            if (away ? now - t.ShotLast < 10f : t.InReach || t.ShotAt) return Stay(SquadState.Fights, 2, "fights from its building");
        }
        else
        {
            if (t.ShotAt)
            {
                Drive();
                var s = g.House(f.X, f.Z, HouseReach, id => Closed(id) || id == m.Left && now - m.FledAt < AfterDriven); if (s.Ok) { var to = Forward(s); return Start(SquadState.RunsToCover, to, 1, to.Id == s.Id ? "takes fire" : "takes fire, cover ahead"); }
                if (f.Place == SquadPlace.Trees) return Stay(SquadState.Fights, 1, "takes fire, no building near, fights from the trees");
                s = g.Trees(f.X, f.Z, TreeReach); if (s.Ok) return Start(SquadState.RunsToCover, s, 1, "takes fire, no building near");
            }
            if (t.InReach && !away)
            {
                if (f.Place == SquadPlace.Trees) return Post(out var leg) ? leg : Stay(SquadState.Fights, 4, "fights from the trees"); var s = Cover(false); if (s.Ok) return Start(SquadState.RunsToCover, s, 4, "enemy in range");
            }
        }
        if (want == SquadPurpose.Board) return new SquadAct { Why = "boards" };

        // the planners' wish
        var go = f.Intent; bool anchor = f.Kind == SquadKind.Missile; string wait = "";
        if (anchor && want == SquadPurpose.Advance) { go = null; wait = "an anchor does not advance"; }
        if (go != null && want != SquadPurpose.None)
        {
            float left = D(f.X, f.Z, go.X, go.Z); bool there = want == SquadPurpose.Heal ? left < 25f : go.House ? inside && left < 45f : left < (want == SquadPurpose.Advance ? AtGoal : 90f) && f.Place != SquadPlace.Open;
            bool post = want == SquadPurpose.Anchor; if (there) return Stay(post ? SquadState.Posted : SquadState.Waits, post ? 5 : 6, post ? "holds its post" : "is there");
            bool hurry = go.Hurry || want is SquadPurpose.FallBack or SquadPurpose.Heal;
            if (want == SquadPurpose.Advance && !f.Fit) wait = "hurt or short of ammunition";
            else if (want == SquadPurpose.Advance && m.Driven && !Free()) wait = "driven out a moment ago";
            else if (post && go.House && ShotOutOf(go.X, go.Z)) wait = "shot out of its post a moment ago";
            else if (!hurry && calm < Calm) wait = "contact a moment ago";
            else if (!hurry && inside && now - m.EnteredAt < Dwell) wait = "settles in";
            else if (now < m.TryAt) wait = m.TryWhy;   // looking for a way costs time: every 5 s
            else
            {
                if (m.Driven && m.BackAt > 0f) m.BackAt = now; m.Driven = false; var s = g.Next(f.X, f.Z, go.X, go.Z, go.House, id => Closed(id) || Left(id) || id != 0 && (id == f.House || m.Avoid.TryGetValue(id, out float no) && now < no)); if (f.N.WatchWay >= 0.5f && post && s.House && m.Avoid.TryGetValue(s.Id, out float bad) && now < bad) s = default; bool aside = want == SquadPurpose.Advance && m.BackAt > 0f && now - m.BackAt < f.N.OtherWay; if (aside && s.Ok && SameSide(s)) s = Aside(go); if (s.Ok && s.Dist > 10f && s.Open <= OpenLimit(t, s.House)) return Start(SquadState.Moves, s, post ? 5 : 6, "on to its goal");
                m.TryWhy = wait = aside && !s.Ok ? "no cover on another side" : s.Ok ? "too open ahead" : "no way on"; m.TryAt = now + 5f;
            }
        }
        if (f.Place == SquadPlace.Open && still >= 3f) { var s = Cover(false); if (s.Ok) return Start(SquadState.RunsToCover, s, 7, "stands in the open"); }
        return Stay(SquadState.Waits, 0, wait == "" ? "nothing to do" : wait);

        // Shot at outside, or out of its building: the next try when no enemy has been seen at the shooter's place for a minute, or after 3 min; after a second time within 5 min, after 5 min. And another way (Avoid). With "a minute without fire" a squad
        // stepped into the same fire once a minute, since nobody shoots at it inside
        void Drive()
        {
            if (!m.Driven || now - m.DrivenAt > 20f) { m.Drives = now - m.DrivenAt < DrivenTwice ? m.Drives + 1 : 1; m.DrivenAt = now; } m.Driven = true; if (t.ShooterDist >= 0f) { m.DrivenX = t.ShooterX; m.DrivenZ = t.ShooterZ; } else m.DrivenX = m.DrivenZ = float.NaN;
        }
        void CalledBack() { if (m.Rule == 6) { m.BackAt = now; m.BackX = m.To.X; m.BackZ = m.To.Z; m.FromX = m.StartX; m.FromZ = m.StartZ; } }   // the way that was no good: from where the leg began to where it led
        bool SameSide(in SquadSpot s)
        {
            float ax = m.BackX - m.FromX, az = m.BackZ - m.FromZ, bx = s.X - f.X, bz = s.Z - f.Z, l = MathF.Sqrt((ax * ax + az * az) * (bx * bx + bz * bz)); return l > 1f && (ax * bx + az * bz) / l > 0.866f;
        }
        // cover on another side: a building within 300, nearer to the goal by 20 or more, over no more open ground than any leg
        SquadSpot Aside(SquadIntent to)
        {
            var no = new HashSet<long>(); float left = D(f.X, f.Z, to.X, to.Z);
            for (int k = 0; k < 12; k++)
            {
                var h = g.House(f.X, f.Z, TreeReach, id => id == f.House || no.Contains(id) || Closed(id) || Left(id) || m.Avoid.TryGetValue(id, out float until) && now < until); if (!h.Ok) break;
                if (!SameSide(h) && h.Dist > 10f && h.Open <= OpenLimit(t, true) && D(h.X, h.Z, to.X, to.Z) < left - 20f) return h; no.Add(h.Id);
            }
            return default;
        }
        // R1 in an attack: near is the nearest building; of those at most N.Forward further the one nearest to the goal
        SquadSpot Forward(SquadSpot near)
        {
            if (f.N.Forward <= 0f || want != SquadPurpose.Advance || f.Intent is not { } to) return near; var no = new HashSet<long> { near.Id }; var best = near; float Left2(in SquadSpot s) => s.Id == m.Left ? float.MaxValue : D(s.X, s.Z, to.X, to.Z);
            for (int k = 0; k < 5; k++) { var h = g.House(f.X, f.Z, near.Dist + f.N.Forward, id => no.Contains(id) || Closed(id) || id == m.Left && now - m.FledAt < AfterDriven); if (!h.Ok) break; no.Add(h.Id); if (Left2(h) < Left2(best)) best = h; }
            return best;
        }
        bool Free()
        {
            float since = now - m.DrivenAt; if (since >= (m.Drives > 1 ? DrivenTwice : DrivenLong)) return true; if (m.Drives > 1 || since < AfterDriven || now - t.ShotLast < AfterDriven || float.IsNaN(m.DrivenX)) return false;
            foreach (var e in f.Seen) if (!e.Air && e.Age < 60f && D(e.X, e.Z, m.DrivenX, m.DrivenZ) < 150f) return false; return true;
        }
        // An anti-tank team in the trees or in another building goes on to its post in a building when nobody has shot at it and it has not fired itself for 30 s, also with an enemy in its range, 150 at most and over no more open ground than any leg (OpenLimit: 45). Of 16 legs in g88 and g89, 4 of the 9 over 60 to 105 of it drew fire on the way, none of the 7 over 0 to 30; a way it was shot at on is not taken again for
        // 10 min (Avoid), 80 and 85 had set off again after 45 s. Its range is 650 to 1,200, so
        // an enemy is nearly always in it, most of them behind something: it sees nobody from there. In matches g85 and g86 15 of 45 anchor goals were never reached; the two teams looked at (g86, 100 and 101) were held by "fights from its building" (R2) in a house 144 and 88 from their posts. In match
        // g84 squads 87 and 88 stood in the trees for nine minutes, 109 and 125 from the tall buildings they were sent to ("they are the anchors", Osama). R4 kept them there; on the way neither calls them back, R1 does
        bool Post(out SquadAct act)
        {
            act = default; if (f.Kind != SquadKind.Missile || f.Intent is not { Purpose: SquadPurpose.Anchor, House: true } p || t.ShotAt || now - t.ShotLast < 30f || now - f.FiredAt < 30f || now < m.TryAt || ShotOutOf(p.X, p.Z) || inside && D(f.X, f.Z, p.X, p.Z) is < 45f or > 300f) return false;   // out of a house only for a post near by: the way to one 755 away (g84) would lead from cover to cover with an enemy in range
            var s = g.Next(f.X, f.Z, p.X, p.Z, true, id => Closed(id) || Left(id) || id != 0 && (id == f.House || m.Avoid.TryGetValue(id, out float no) && now < no)); if (!s.Ok || s.Dist <= 10f || s.Dist > 150f || s.Open > OpenLimit(t, s.House) || !s.House && !s.Wood) { m.TryAt = now + 5f; m.TryWhy = "no way to its post"; return false; }
            act = Start(SquadState.Moves, s, 5, $"to its post out of {(inside ? "a house" : "the trees")}, nearest known enemy {t.Near:0}"); m.ToPost = true; return true;
        }
        // the house it was shot out of (R3): not back into it for 3 min, or until nobody has been seen at the shooter's place for a minute, as for an advance (Free). Match g88: 111 fled from its post at 425 s and was sent into it again at 519
        bool ShotOutOf(float x, float z) => !float.IsNaN(m.OutOfX) && D(x, z, m.OutOfX, m.OutOfZ) < 45f && !Free();
        // a building before trees: it may be 150 further away. moving: on a leg, so not the building it came from
        SquadSpot Cover(bool moving)
        {
            var h = g.House(f.X, f.Z, TreeReach, id => Closed(id) || Left(id) || moving && id == m.To.Id); if (h.Ok && h.Dist <= 40f) return h; var w = f.Place == SquadPlace.Trees ? default : g.Trees(f.X, f.Z, TreeReach); return !h.Ok ? w : !w.Ok || h.Dist <= w.Dist + 150f ? h : w;
        }
        SquadAct Start(SquadState state, SquadSpot s, int rule, string why)
        {
            s.Dist = Math.Max(s.Dist, D(f.X, f.Z, s.X, s.Z)); if (inside) { m.Left = f.House; m.LeftAt = now; } m.State = state; m.Since = now; m.To = s; m.StartX = f.X; m.StartZ = f.Z; m.ToPost = m.Again = false; m.Going = true; m.TryAt = -999f; m.Rule = rule; m.Why = why; m.StillSince = now; return Go(true, rule, why);
        }
        SquadAct Go(bool send, int rule, string why) { if (send) { m.Sent++; m.SentAt = now; } return new SquadAct { Do = m.State == SquadState.Moves ? SquadDo.Leg : m.To.House ? SquadDo.Enter : SquadDo.Trees, X = m.To.X, Z = m.To.Z, House = m.To.House, Send = send, Rule = rule, Why = why }; }
        // it keeps its place. Nothing is sent, unless it is still running somewhere: then it is stopped
        SquadAct Stay(SquadState state, int rule, string why) { if (m.State != state) { m.State = state; m.Since = now; } m.Rule = rule; m.Why = why; bool stop = m.Going && !inside; m.Going = false; if (stop) { m.Sent++; m.SentAt = now; } return new SquadAct { Do = SquadDo.Stay, X = f.X, Z = f.Z, Send = stop, Rule = rule, Why = why }; }
    }
}
