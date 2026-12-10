// The towed unit moves like a trailer on a rope (0.3.0, Aurka 13.11: «by real physics the towed one should move when
// pulled… if the towing vehicle stops, the towed one must stop»).
//
// The towed unit gets no orders and no speed: for the game it stands. Every client, every frame, for every pair it knows
// (the tow mark, View.cs) works out the same small step from what it sees itself:
//   * the rope runs from the tower's end that is nearer to the towed unit (its nose when it backs away, its tail when it
//     drives off forward) to the towed unit's end that is nearer to that point;
//   * while those two points are further apart than the rope is long, the towed unit's end is pulled straight toward the
//     tower's end by the excess (not faster than twice what the tower itself moved in that frame; a rope that was too
//     short at the hitch is taken in at a walking pace), and its hull swings behind the pulled end the way a trailer
//     does behind its hitch. A slack rope moves nothing: the tower stops — the towed unit stops.
//   * the result is written into the unit's transform the way the game's own setters do (Raw.SetPose). X/Z and heading
//     only: the height and the tilt on the terrain stay the game's (VerticalOrientationSystem 0x3EAC30, every client).
// Each step starts from where the unit is now, nothing is remembered — so whatever the game does in between (terrain
// height, a correction) is taken as it is, not fought. Which ends the rope is on is the owner's choice and travels in
// the tow mark (Mod.Mark), so the hull points the same way for everybody.
//   * the step is not taken while it would bring the two hulls' middles closer than the hulls are long (the tower
//     turning round on the spot would otherwise drag the towed unit under its own nose);
//   * time is the game's (its speed setting and its pause, GameController.TimeScale 0x70CA00), not Unity's.
//
// What the game does about a unit moved like this (1.2.2, read; notes tow_recon_remote.md, tow_recon_follow.md,
// tow_recon_speed_layout.md):
//   * nothing checks a position against a speed or an order, on any client;
//   * a standing unit's owner sends its place once and then nothing, so the other clients' copies are not corrected —
//     except by a «static» correction still running from before (UnitCompensation.HasRemoteStaticPosition / …Rotation)
//     and the 1 s windows after a correction: those four fields are cleared on a copy each frame while it is towed;
//   * every client pulls with its own copy of the tower, so the resting places differ a little. When the pair has come
//     to rest, and after unhitching, the owner calls the game's own «put the unit here» for the towed unit once
//     (ForcePositionRotationCompensation.Send 0x6637D0, what the game does after an airdrop or a heavy-lift unload):
//     every copy takes the owner's place and heading.
//   * fog of war, target search, hits, capture zones, labels and the minimap read the transform and follow (fog of war
//     through the «position changed» mark the game publishes from the pending one on its next frame);
//   * the terrain under a unit (its concealment) is looked up only while it has a move order: Raw.LookAtTerrain, once a
//     second while it is pulled;
//   * a standing vehicle turns its front to a threat by itself: switched off for the towed unit (Raw.HullStill);
//   * tracks and wheels roll by the unit's speed (0 here) inside one game function: the same two calls the game makes
//     (BoneContainer.Update 0x83EC80 → Wheels.Move, Tracks.Move) are made here with the pulled speed. No dust, no engine
//     sound — those cannot be had without giving the unit a speed.
// World units are metres for hulls and speeds (Units.Length is the hull's box 1:1; speed = km/h × 0.2777778); only the
// cards' ranges are doubled.
using System;
using System.Collections.Generic;
using UnityEngine;
using Entity = Il2CppDefaultEcs.Entity;
using GameController = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController;

namespace Tow
{
    static class Trailer
    {
        sealed class State
        {
            public bool TowerFront, TowedFront;                                // which ends the rope is on
            public float EndsAt;                                               // the owner: when the ends were last told to everybody
            public Vector3 Hook, Eye;                                          // the rope's ends in the world (for the drawing)
            public bool HasEnds;
            public float Gap;                                                  // end to end, flat
            public float MovedAt, Moved;                                       // since the last «put the unit here»
            public int Frame;
            public int Armor = -1;                                             // the hull-turn flags as they were (Raw.HullStill)
            public float TerrainAt; public bool TerrainDue;
            public Vector3 TowerAt; public bool HasTowerAt;                    // the tower's place a frame ago
        }
        static readonly Dictionary<Entity, State> _states = new Dictionary<Entity, State>();
        static readonly List<(Entity towed, Entity tower, int towerId)> _links = new List<(Entity, Entity, int)>();
        static readonly List<(Entity unit, float at)> _snaps = new List<(Entity, float)>();
        static readonly List<Entity> _old = new List<Entity>();
        // the units this client pulled a moment ago, by their entity's 8 bytes (Repair.cs: not repaired meanwhile)
        static readonly Dictionary<long, float> _dragged = new Dictionary<long, float>();
        static readonly List<long> _oldDragged = new List<long>();
        const float DraggedSeconds = 1.5f;
        static float _now;

        // was this unit pulled along within the last moments (asked from the game's own repair code, main thread)
        internal static bool Dragged(long entityBits) => _dragged.Count > 0 && _dragged.TryGetValue(entityBits, out float at) && _now - at < DraggedSeconds;

        static long Bits(Entity e) { unsafe { return *(long*)&e; } }
        static int _frame;

        const float EndSwitch = 1f;                                            // an end must be this much nearer to take the rope over
        const float Slack = 0.03f;
        const float RestSeconds = 2f, RestMoved = 0.5f, AfterUnhitch = 0.7f;
        const float DefaultHalf = 3.5f, MinHalf = 1.5f, MaxHalf = 6f;          // half a hull's length, metres
        const float TakeIn = 1.5f;                                             // m/s: a rope too short at the hitch is taken in at this pace
        const float Clear = 1f;                                                // the hulls' middles stay their half-lengths + this apart
        static bool _noTracks, _noClock;

        internal static void Reset() { _states.Clear(); _links.Clear(); _snaps.Clear(); _dragged.Clear(); _noTracks = false; _noClock = false; }

        // half the hull's length (Units.Length, metres = world units: the game's own hull box, UnitBuilder 0x349B30)
        internal static float Half(Entity e)
        {
            var u = Raw.Data(e);
            float len = u == null ? 0f : u._Length_k__BackingField;
            return len > 0f && !float.IsNaN(len) ? Mathf.Clamp(len / 2f, MinHalf, MaxHalf) : DefaultHalf;
        }

        // how fast the game's own time runs: 1, more with the speed buttons of a game without a network, 0 on a pause
        internal static float Clock()
        {
            if (_noClock) return 1f;
            try
            {
                if (!GameController.IsInstanceAlive) return 1f;
                var session = GameController.Instance?.GameSession;
                if (session == null) return 1f;
                float k = session.TimeScale;
                return float.IsNaN(k) || k < 0f ? 1f : Mathf.Min(k, 20f);
            }
            catch (Exception e) { _noClock = true; Mod.Error("the game's time speed (taken as 1 from now on)", e); return 1f; }
        }

        // the pair is over for this client: the towed unit is as it was
        static void Forget(Entity towed, State s)
        {
            try { if (towed.IsAlive) { Raw.HullStill(towed, false, ref s.Armor); Raw.LookAtTerrain(towed); } }
            catch (Exception e) { Mod.Error("giving the towed unit back", e); }
        }

        static Vector3 FlatForward(Quaternion rot)
        {
            Vector3 f = rot * Vector3.forward; f.y = 0f;
            float m = f.magnitude;
            if (m < 0.001f) { f = rot * Vector3.up; f.y = 0f; m = f.magnitude; }   // standing on its nose: any flat direction
            return m < 0.001f ? Vector3.forward : f / m;
        }

        // The nearer ends of two units as they stand now: the tower's end nearer to the towed unit's middle, the towed
        // unit's end nearer to that. ends: bit 0 = the tower's front, bit 1 = the towed unit's front. False without transforms.
        internal static bool Nearest(Entity tower, Entity towed, out int ends, out float gap, out Vector3 eye)
        {
            ends = 0; gap = float.MaxValue; eye = default;
            if (!Raw.Pose(tower, out var pt, out var rt) || !Raw.Pose(towed, out var pd, out var rd)) return false;
            float y = pd.y;
            pt.y = 0f; pd.y = 0f;
            Vector3 ft = FlatForward(rt) * Half(tower), fd = FlatForward(rd) * Half(towed);
            bool tf = (pt + ft - pd).sqrMagnitude <= (pt - ft - pd).sqrMagnitude;
            Vector3 hook = tf ? pt + ft : pt - ft;
            bool df = (pd + fd - hook).sqrMagnitude <= (pd - fd - hook).sqrMagnitude;
            eye = df ? pd + fd : pd - fd;
            gap = (hook - eye).magnitude;
            eye.y = y;
            ends = (tf ? 1 : 0) | (df ? 2 : 0);
            return true;
        }

        // end to end between two units as they stand now, flat (before a pair exists: the nearer ends)
        internal static float Gap(Entity tower, Entity towed) => Nearest(tower, towed, out _, out float gap, out _) ? gap : float.MaxValue;

        // the pair's rope as it was at the last step; false before the first one
        internal static bool Ends(Entity towed, out Vector3 hook, out Vector3 eye, out float gap)
        {
            hook = eye = default; gap = 0f;
            if (!_states.TryGetValue(towed, out var s) || !s.HasEnds || s.Frame < _frame - 1) return false;
            hook = s.Hook; eye = s.Eye; gap = s.Gap;
            return true;
        }

        // which ends this client has the rope on (the owner's are the ones that count); −1 before the first step
        internal static int EndsOf(Entity towed) => _states.TryGetValue(towed, out var s) && s.HasEnds ? (s.TowerFront ? 1 : 0) | (s.TowedFront ? 2 : 0) : -1;

        // the owner let the unit go: a little later (when the other clients have seen the mark go) it is put in its place
        // for everyone
        internal static void Released(Entity towed, float now)
        {
            if (!_states.TryGetValue(towed, out var s)) return;
            if (s.Moved > 0.05f) _snaps.Add((towed, now + AfterUnhitch));
            Forget(towed, s);
            _states.Remove(towed);
        }

        internal static void Tick(float now, float unityDt)
        {
            _now = now;
            if (_dragged.Count > 0)
            {
                _oldDragged.Clear();
                foreach (var kv in _dragged) if (now - kv.Value > DraggedSeconds * 2f) _oldDragged.Add(kv.Key);
                foreach (long k in _oldDragged) _dragged.Remove(k);
            }
            if (_snaps.Count > 0)
                for (int i = _snaps.Count - 1; i >= 0; i--)
                {
                    if (now < _snaps[i].at) continue;
                    var e = _snaps[i].unit;
                    _snaps.RemoveAt(i);
                    // taken on a tow again meanwhile: that pair's own rest puts it in place
                    if (Mod.Marker(e) < Mod.MarkBase) Snap(e);
                }

            View.Links(_links);
            if (_links.Count == 0 && _states.Count == 0) return;
            float dt = unityDt * Clock();
            if (dt <= 0f || float.IsNaN(dt)) return;                           // the game is paused: nothing moves, the pairs stay
            _frame++;
            foreach (var (towed, tower, towerId) in _links)
            {
                try
                {
                    if (!Mod.Alive(towed) || !Mod.Alive(tower)) continue;
                    // the mark is read every frame: a pair that was let go stops here at once, not at View's next look
                    int mark = Mod.Marker(towed);
                    if (mark < Mod.MarkBase || Mod.MarkId(mark) != towerId) continue;
                    if (Mod.MarkHitching(mark)) continue;                    // the rope is still being hitched: nothing is pulled or slowed yet
                    Mod.TowSpeed(tower, towed);
                    bool mine = Mod.Local(towed);
                    if (!_states.TryGetValue(towed, out var s))
                    {
                        int ends = Mod.MarkEnds(mark);
                        _states[towed] = s = new State { MovedAt = now, EndsAt = now, TowerFront = (ends & 1) != 0, TowedFront = (ends & 2) != 0 };
                    }
                    s.Frame = _frame;
                    if (!mine) Quiet(towed);
                    Raw.HullStill(towed, true, ref s.Armor);
                    Pull(towed, tower, towerId, s, mark, mine, now, dt);
                    if (mine && s.Moved > RestMoved && now - s.MovedAt > RestSeconds) { s.Moved = 0f; Snap(towed); }
                    // it has come to rest: the terrain under it once more (every client: each works out by itself who sees whom)
                    if (s.TerrainDue && now - s.MovedAt > 0.3f) { s.TerrainDue = false; Raw.LookAtTerrain(towed); }
                }
                catch (Exception e) { Mod.Error("the trailer step of a pair", e); }
            }
            // a pair that is no more (let go, a death, the mark gone): the towed unit is given back as it was; an own one
            // that was moved is put in its place for everyone (the owner's own unhitch does that through Released)
            if (_states.Count > 0)
            {
                _old.Clear();
                foreach (var kv in _states) if (kv.Value.Frame != _frame) _old.Add(kv.Key);
                foreach (var e in _old)
                {
                    var s = _states[e];
                    _states.Remove(e);
                    try { if (s.Moved > 0.05f && Mod.Alive(e) && Mod.Local(e)) _snaps.Add((e, now + AfterUnhitch)); } catch { }
                    Forget(e, s);
                }
            }
        }

        static void Pull(Entity towed, Entity tower, int towerId, State s, int mark, bool mine, float now, float dt)
        {
            if (!Raw.Pose(tower, out var pt, out var rt) || !Raw.Pose(towed, out var pd, out var rd)) { s.HasEnds = false; return; }
            float ht = Half(tower), hd = Half(towed);
            Vector3 ct = new Vector3(pt.x, 0f, pt.z), cd = new Vector3(pd.x, 0f, pd.z);
            Vector3 ft = FlatForward(rt), fd = FlatForward(rd);
            float towerMoved = s.HasTowerAt ? Mathf.Min((ct - s.TowerAt).magnitude, 50f) : 0f;
            s.TowerAt = ct; s.HasTowerAt = true;

            if (mine)
            {
                // the tower's end: the one nearer to the towed unit; it changes only when the other one is clearly nearer
                float front = (ct + ft * ht - cd).magnitude, back = (ct - ft * ht - cd).magnitude;
                if (s.TowerFront ? back + EndSwitch < front : front + EndSwitch < back) s.TowerFront = !s.TowerFront;
                Vector3 h = ct + ft * (s.TowerFront ? ht : -ht);
                // the towed unit's end: the one nearer to the tower's end
                front = (cd + fd * hd - h).magnitude; back = (cd - fd * hd - h).magnitude;
                if (s.TowedFront ? back + EndSwitch < front : front + EndSwitch < back) s.TowedFront = !s.TowedFront;
                // told to everybody in the tow mark — not more often than twice a second
                int ends = (s.TowerFront ? 1 : 0) | (s.TowedFront ? 2 : 0);
                if (ends != Mod.MarkEnds(mark) && now - s.EndsAt > 0.5f) { s.EndsAt = now; Mod.SetMarker(towed, Mod.Mark(towerId, ends)); }
            }
            else
            {
                int ends = Mod.MarkEnds(mark);                                 // the owner's choice
                s.TowerFront = (ends & 1) != 0; s.TowedFront = (ends & 2) != 0;
            }
            Vector3 hook = ct + ft * (s.TowerFront ? ht : -ht);
            Vector3 eye = cd + fd * (s.TowedFront ? hd : -hd);

            Vector3 rope = hook - eye;
            float gap = rope.magnitude;
            float length = Mod.Set.Rope;
            if (gap > length + Slack)
            {
                float step = Mathf.Min(gap - length, Mathf.Max(towerMoved * 2f, TakeIn * dt));
                Vector3 eye2 = eye + rope / gap * step;
                // the hull's middle stays half a hull from the pulled end, on the side it was on: the hull swings in
                // behind the pull
                Vector3 arm = cd - eye2;
                float al = arm.magnitude;
                Vector3 dir = al > 0.001f ? arm / al : (s.TowedFront ? -fd : fd);
                Vector3 mid = eye2 + dir * hd;
                // not into the tower: the step is left out while it would bring the middles closer than the hulls allow
                float was = (cd - ct).magnitude, will = (mid - ct).magnitude;
                if (will >= ht + hd + Clear || will >= was)
                {
                    Vector3 fwd = s.TowedFront ? -dir : dir;
                    float yaw = Vector3.SignedAngle(fd, fwd, Vector3.up);
                    bool turn = Mathf.Abs(yaw) > 0.01f;
                    // the heading only, about the world's up, on top of the rotation as it is (the tilt stays the game's)
                    if (Raw.SetPose(towed, new Vector3(mid.x, pd.y, mid.z), turn ? Quaternion.AngleAxis(yaw, Vector3.up) * rd : rd, turn))
                    {
                        s.Moved += step; s.MovedAt = now; s.TerrainDue = true;
                        if (step > 0.002f) _dragged[Bits(towed)] = now;        // really pulled (not a hair's breadth of settling)
                        eye = eye2; gap -= step;
                        if (now >= s.TerrainAt) { s.TerrainAt = now + 1f; Raw.LookAtTerrain(towed); }
                        Roll(towed, Vector3.Dot(mid - cd, fd) / dt, dt);
                    }
                }
            }
            s.Gap = gap;
            // the ends' heights: the hulls stand tilted on a slope, an end is higher or lower than the middle
            float tiltT = (rt * Vector3.forward).y, tiltD = (rd * Vector3.forward).y;
            s.Hook = new Vector3(hook.x, pt.y + tiltT * (s.TowerFront ? ht : -ht), hook.z);
            s.Eye = new Vector3(eye.x, pd.y + tiltD * (s.TowedFront ? hd : -hd), eye.z);
            s.HasEnds = true;
        }

        // the towed unit's tracks and wheels, by the speed it is pulled at along its hull (the game's own pass does
        // nothing for a unit whose speed is 0)
        static void Roll(Entity towed, float speed, float dt)
        {
            if (_noTracks || Mathf.Abs(speed) < 0.1f || float.IsNaN(speed)) return;
            speed = Mathf.Clamp(speed, -40f, 40f);
            try
            {
                var bones = Raw.Bones(towed);
                var set = bones?._settings;
                if (set == null) return;
                bones._wheels?.Move(dt, speed, 0f, set.WheelSpeed);
                bones._traks?.Move(dt, speed, 0f, set.TracksSpeed);
            }
            catch (Exception e) { _noTracks = true; Mod.Error("rolling the towed unit's tracks (not tried again in this battle)", e); }
        }

        // another player's towed unit: the corrections the game still has running for this copy would pull it back to
        // where its owner last said it stood (see the head of the file)
        static void Quiet(Entity towed)
        {
            try
            {
                var uc = Raw.NetUnit(towed)?.UnitCompensation;
                if (uc == null) return;
                if (uc.HasRemoteStaticPosition) uc.HasRemoteStaticPosition = false;
                if (uc.HasRemoteStaticRotation) uc.HasRemoteStaticRotation = false;
                if (uc.CompensationPositionTime > 0f) uc.CompensationPositionTime = 0f;
                if (uc.CompensationRotationGroundUnitTime > 0f) uc.CompensationRotationGroundUnitTime = 0f;
            }
            catch (Exception e) { Mod.Error("silencing the copy's corrections", e); }
        }

        // an own unit: every other client puts its copy where the unit is here (the game's own call, see the head)
        static void Snap(Entity e)
        {
            try
            {
                if (!Mod.Alive(e) || !Mod.Local(e)) return;
                var nu = Raw.NetUnit(e);
                if (nu == null || nu.NetEntity == null) return;                // offline
                var force = nu._netCompensationService?._ForcePositionRotationCompensation_k__BackingField;
                if (force == null) return;
                force.Send(nu);
                Mod.Trace($"{Mod.Name(e)}: its place was sent to the other players.");
            }
            catch (Exception ex) { Mod.Error("sending the towed unit's place", ex); }
        }
    }
}
