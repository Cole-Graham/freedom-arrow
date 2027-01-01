// "squad": the squad rules of AiSquad.cs, one named case for each rank, and a soak of 20 squads for 10 minutes on made-up villages. Exit code 1 when one fails.
using System; using System.Collections.Generic; using System.Linq;
namespace FreedomArrow;
internal static class SquadSim
{
    // cells of 10 x 10: 0 open, 2 forest, 3 building
    sealed class Ground : ISquadGround
    {
        internal readonly byte[,] T; internal readonly long[,] Id; internal readonly CoverPath Path; readonly int n; internal readonly HashSet<long> NoDoor = new();
        internal Ground(int size) { n = size; T = new byte[n, n]; Id = new long[n, n]; Path = new CoverPath((x, z) => At(x, z)); }
        internal void Box(int x, int z, int w, int h, byte k) { for (int i = x; i < x + w; i++) for (int j = z; j < z + h; j++) if (i >= 0 && j >= 0 && i < n && j < n) T[i, j] = k; }
        internal Ground Done()
        {
            long id = 0; for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) if (T[i, j] == 3 && Id[i, j] == 0) { id++; var q = new Queue<(int, int)>(); q.Enqueue((i, j)); while (q.Count > 0) { var (a, b) = q.Dequeue(); if (a < 0 || b < 0 || a >= n || b >= n || T[a, b] != 3 || Id[a, b] != 0) continue; Id[a, b] = id; q.Enqueue((a + 1, b)); q.Enqueue((a - 1, b)); q.Enqueue((a, b + 1)); q.Enqueue((a, b - 1)); } }
            return this;
        }
        internal int At(float x, float z) { int i = (int)(x / 10f), j = (int)(z / 10f); return x < 0 || z < 0 || i >= n || j >= n ? 0 : T[i, j]; }
        internal long IdAt(float x, float z) { int i = (int)(x / 10f), j = (int)(z / 10f); return x < 0 || z < 0 || i >= n || j >= n ? 0 : Id[i, j]; }
        SquadSpot Best(float x, float z, float within, int kind, Func<long, bool> skip, Func<float, float, float> cost)
        {
            var b = new SquadSpot(); float top = float.MaxValue; int r = (int)(within / 10f), ci = (int)(x / 10f), cj = (int)(z / 10f);
            for (int i = Math.Max(0, ci - r); i <= Math.Min(n - 1, ci + r); i++) for (int j = Math.Max(0, cj - r); j <= Math.Min(n - 1, cj + r); j++)
            {
                if (T[i, j] != kind || kind == 3 && skip(Id[i, j])) continue; float px = i * 10f + 5f, pz = j * 10f + 5f, d = AiSquad.D(px, pz, x, z); if (d > within) continue; float c = cost(px, pz); if (c < top) { top = c; b = new SquadSpot { Ok = true, House = kind == 3, Wood = kind == 2, X = px, Z = pz, Dist = d, Id = Id[i, j], Open = Path.Open(x, z, px, pz) }; }
            }
            return b;
        }
        public SquadSpot House(float x, float z, float within, Func<long, bool> skip) => Best(x, z, within, 3, skip, (a, b) => AiSquad.D(a, b, x, z));
        public SquadSpot Trees(float x, float z, float within) => Best(x, z, within, 2, _ => false, (a, b) => AiSquad.D(a, b, x, z));
        internal bool Sees(float ax, float az, float bx, float bz) { float d = AiSquad.D(ax, az, bx, bz); for (float s = 15f; s < d - 15f; s += 10f) if (At(ax + (bx - ax) * s / d, az + (bz - az) * s / d) is 2 or 3) return false; return true; }
        public SquadSpot FarSide(float x, float z, float sx, float sz, Func<long, bool> skip)
        {
            float d0 = AiSquad.D(x, z, sx, sz); float Cost(float a, float b) => AiSquad.D(a, b, sx, sz) < d0 || Sees(sx, sz, a, b) ? float.MaxValue : AiSquad.D(a, b, x, z); var h = Best(x, z, 250f, 3, skip, Cost); return h.Ok ? h : Best(x, z, 250f, 2, skip, Cost);
        }
        public SquadSpot Next(float x, float z, float gx, float gz, bool house, Func<long, bool> skip)
        {
            var s = Path.Route(x, z, gx, gz, house, (a, b) => skip(IdAt(a, b)))[0]; long id = IdAt(s.X, s.Z); return new SquadSpot { Ok = true, House = s.Kind == 3 && id != 0, Wood = At(s.X, s.Z) == 2, X = s.X, Z = s.Z, Id = id, Open = s.Open, Dist = AiSquad.D(x, z, s.X, s.Z) };
        }
    }
    sealed class Foe { public float X, Z, Range = 9999f, From, Until = 9999f; public bool Foot, Shoots; public bool On(float t) => t >= From && t < Until; }
    // one squad: walks 3 a second (5 to cover), 2 s through a door
    sealed class Walker
    {
        internal readonly SquadMind M = new(); internal readonly SquadFacts F = new() { Intent = new SquadIntent() }; internal float Soft = 250f, AtR = 300f; internal SquadAct Act; float door = -1f; bool going; float gx, gz; bool gh; readonly Ground g; float last = -999f;
        internal readonly List<(float t, SquadAct a)> Orders = new(); internal readonly List<(float t, long from, long to)> Moves = new(); internal long LastHouse; internal float LastOut = -999f; internal int Back; internal readonly List<(float t, string left, string back)> Backs = new();
        internal Walker(Ground g, float x, float z) { this.g = g; F.X = x; F.Z = z; F.Place = g.At(x, z) switch { 3 => SquadPlace.Building, 2 => SquadPlace.Trees, _ => SquadPlace.Open }; F.House = F.Place == SquadPlace.Building ? g.IdAt(x, z) : 0; if (F.House != 0) { M.WasIn = true; M.Was = F.House; } }
        internal void Want(SquadPurpose p, float x, float z, bool house = false) { F.Intent.Purpose = p; F.Intent.X = x; F.Intent.Z = z; F.Intent.House = house; }
        internal void Tick(List<Foe> foes, float now)
        {
            Foe by = null; foreach (var e in foes) if (e.Shoots && e.On(now) && AiSquad.D(e.X, e.Z, F.X, F.Z) < e.Range && g.Sees(e.X, e.Z, F.X, F.Z)) by = e;
            var seen = foes.Where(e => now >= e.From).Select(e => new SquadSeen { X = e.X, Z = e.Z, Foot = e.Foot, Age = Math.Max(0f, now - e.Until) }).ToList(); F.Seen = seen; F.Threat = SquadThreat.Look(F.X, F.Z, Soft, AtR, seen, by != null, by == null ? null : (by.X, by.Z, by.Foot), last, now); last = F.Threat.ShotLast;
            Act = AiSquad.Decide(M, F, g, now); if (Act.Send && Act.Do == SquadDo.Stay) { Orders.Add((now, Act)); going = false; } else if (Act.Send) { Orders.Add((now, Act)); going = true; gx = Act.X; gz = Act.Z; gh = Act.House; door = -1f; }
            if (!going) return; long target = gh ? g.IdAt(gx, gz) : 0; float d = AiSquad.D(gx, gz, F.X, F.Z);
            if (F.House != 0) { LastHouse = F.House; LastOut = now; F.House = 0; F.Place = SquadPlace.Open; }
            if (gh && d <= 6f) { if (g.NoDoor.Contains(target)) return; if (door < 0f) door = now; if (now - door < 2f) return; F.Place = SquadPlace.Building; F.House = target; F.X = gx; F.Z = gz; going = false; if (target == LastHouse && now - LastOut <= 30f) { Back++; Backs.Add((now, Orders.LastOrDefault(o => o.t < Orders[^1].t).a.Why ?? "", Act.Why)); } Moves.Add((now, LastHouse, target)); return; }
            float v = Act.Do == SquadDo.Leg ? 3f : 5f; if (d <= v) { F.X = gx; F.Z = gz; if (!gh) going = false; } else { F.X += (gx - F.X) / d * v; F.Z += (gz - F.Z) / d * v; } F.Place = g.At(F.X, F.Z) == 2 ? SquadPlace.Trees : SquadPlace.Open;
        }
    }
    static int fails; static void Case(string name, Func<string> run) { string bad; try { bad = run(); } catch (Exception e) { bad = e.ToString(); } if (bad != null) fails++; Console.WriteLine($"{(bad == null ? "ok  " : "FAIL")} {name}{(bad == null ? "" : ": " + bad)}"); }
    static Ground Village() { var g = new Ground(200); for (int i = 0; i < 12; i++) { g.Box(20 + i * 8, 50 + (i % 2) * 3, 2, 2, 3); g.Box(20 + i * 8, 42, 2, 2, 3); } return g.Done(); }

    internal static int Run(bool verbose)
    {
        Case("R1 takes fire outside: the building beside it, not the far one, inside within 15 s", () =>
        {
            var g = new Ground(200); g.Box(52, 50, 2, 2, 3); g.Box(66, 50, 2, 2, 3); g.Done(); var w = new Walker(g, 505, 505); w.Want(SquadPurpose.Advance, 900, 505); var foes = new List<Foe> { new() { X = 505, Z = 905, Shoots = true } }; w.M.State = SquadState.Moves; w.M.To = new SquadSpot { Ok = true, House = true, X = 665, Z = 505, Dist = 160, Id = g.IdAt(665, 505) }; w.M.Since = 0f;
            for (float t = 0; t < 20; t++) { w.Tick(foes, t); if (t == 0 && (w.Act.Do != SquadDo.Enter || w.Act.X > 545f)) return $"first act {w.Act.Do} at {w.Act.X}"; if (w.F.House != 0) return t <= 15 ? null : $"inside after {t}"; if (w.Orders.Any(o => o.a.X > 545f)) return "sent to the far one"; } return "never inside";
        });
        Case("R1c shot at just outside its door: back into that building, it is the nearest", () =>
        {
            var g = new Ground(200); g.Box(20, 50, 2, 2, 3); g.Box(36, 50, 2, 2, 3); g.Done(); long home = g.IdAt(205, 505); var w = new Walker(g, 205, 505); w.Want(SquadPurpose.Advance, 805, 505); var f = new List<Foe> { new() { X = 260, Z = 905, Shoots = true, From = 8 } }; for (float t = 0; t < 30; t++) { w.Tick(f, t); if (t > 8 && w.F.House != 0) return w.F.House == home ? null : "went on to another one"; } return "never inside";
        });
        Case("R1d a shooter covers its way out for 10 minutes: 3 tries at most, never the same way twice", () =>
        {
            var g = Village(); var w = new Walker(g, 205, 505); w.Want(SquadPurpose.Advance, 805, 505); var f = new List<Foe> { new() { X = 250, Z = 905, Shoots = true, From = 3 } }; for (float t = 0; t < 600; t++) w.Tick(f, t); var legs = w.Orders.Where(o => o.a.Do == SquadDo.Leg && o.a.House).Select(o => g.IdAt(o.a.X, o.a.Z)).ToList(); return legs.Count > 3 ? $"{legs.Count} tries" : legs.Distinct().Count() < legs.Count ? "the same way again" : legs.Count == 0 ? "never tried" : null;
        });
        Case("R1e the shooter is gone: it sets out again after a minute", () =>
        {
            var g = Village(); var w = new Walker(g, 205, 505); w.Want(SquadPurpose.Advance, 805, 505); var f = new List<Foe> { new() { X = 250, Z = 905, Shoots = true, From = 6, Until = 12 } }; float shot = -1f, again = -1f; for (float t = 0; t < 200; t++) { w.Tick(f, t); if (w.F.Threat.ShotAt) shot = t; if (shot >= 0f && t > shot && w.Act.Send && w.Act.Do == SquadDo.Leg) { again = t; break; } } return shot < 0f ? "nobody shot at it" : again < 0f ? "never" : again - shot is < 60f or > 90f ? $"after {again - shot} s" : null;
        });
        Case("a squad told to stay stops running", () =>
        {
            var g = new Ground(200); g.Box(60, 40, 6, 20, 2); g.Done(); var w = new Walker(g, 505, 505); w.Want(SquadPurpose.Advance, 900, 505); var f = new List<Foe> { new() { X = 640, Z = 900, Shoots = true, From = 40 } }; float at = -1f; for (float t = 0; t < 80; t++) { w.Tick(f, t); if (t > 45 && w.Act.Do == SquadDo.Stay) { if (at < 0f) at = w.F.X; else if (Math.Abs(w.F.X - at) > 6f) return "ran on"; } } return null;
        });
        Case("R1b a door that does not open: the next building, not the same again", () =>
        {
            var g = new Ground(200); g.Box(52, 50, 2, 2, 3); g.Box(56, 50, 2, 2, 3); g.Done(); g.NoDoor.Add(g.IdAt(525, 505)); var w = new Walker(g, 505, 505); var foes = new List<Foe> { new() { X = 505, Z = 905, Shoots = true } };
            for (float t = 0; t < 60; t++) { w.Tick(foes, t); if (w.F.House != 0) { var o = w.Orders.Select(x => g.IdAt(x.a.X, x.a.Z)).ToList(); int turn = o.IndexOf(o.Last()); return o.Skip(turn).Any(x => x != o.Last()) ? "went back to the shut one" : null; } } return "never inside";
        });
        Case("R2 enemy vehicle in its range for 120 s: stays in the building", () =>
        {
            var g = Village(); var w = new Walker(g, 205, 505); w.Want(SquadPurpose.Advance, 900, 505); var foes = new List<Foe> { new() { X = 205, Z = 755, Shoots = true } }; for (float t = 0; t < 120; t++) { w.Tick(foes, t); if (w.Orders.Count > 0) return $"order {w.Act.Why} at {t}"; } return null;
        });
        Case("R3 shot at from beyond its range: out by the far side, never nearer, unseen", () =>
        {
            var g = new Ground(200); g.Box(50, 50, 2, 2, 3); g.Box(57, 56, 2, 2, 3); g.Box(50, 42, 3, 2, 3); g.Done(); var w = new Walker(g, 505, 505); var foes = new List<Foe> { new() { X = 505, Z = 1005, Shoots = true } }; float d0 = 500f;
            for (float t = 0; t < 60; t++) { w.Tick(foes, t); float d = AiSquad.D(w.F.X, w.F.Z, 505, 1005); if (d < d0 - 7f) return $"nearer: {d}"; if (t > 3 && w.F.House != 0 && w.F.Z < 480f) return g.Sees(505, 1005, w.F.X, w.F.Z) ? "still seen" : null; } return $"did not leave: {w.Act.Why}";
        });
        Case("R4 enemy in range, silent: a building 80 away before trees 40 away", () => { var g = new Ground(200); g.Box(58, 50, 2, 2, 3); g.Box(46, 50, 1, 3, 2); g.Done(); var w = new Walker(g, 505, 505); w.Tick(new() { new() { X = 505, Z = 705, Foot = true } }, 0); return w.Act.Do == SquadDo.Enter ? null : $"{w.Act.Do} {w.Act.Why}"; });
        Case("R4b building 250 away, trees 40: the trees", () => { var g = new Ground(200); g.Box(75, 50, 2, 2, 3); g.Box(46, 50, 1, 3, 2); g.Done(); var w = new Walker(g, 505, 505); w.Tick(new() { new() { X = 505, Z = 705, Foot = true } }, 0); return w.Act.Do == SquadDo.Trees ? null : $"{w.Act.Do} {w.Act.Why}"; });
        Case("R5 a missile team told to advance: never a leg", () => { var g = Village(); var w = new Walker(g, 205, 505) { AtR = 800f }; w.F.Kind = SquadKind.Missile; w.Want(SquadPurpose.Advance, 900, 505); for (float t = 0; t < 180; t++) { w.Tick(new(), t); if (w.Orders.Count > 0) return $"{w.Act.Why} at {t}"; } return null; });
        Case("R5b a missile team sent to its post goes there and holds it", () => { var g = Village(); var w = new Walker(g, 205, 505) { AtR = 800f }; w.F.Kind = SquadKind.Missile; w.Want(SquadPurpose.Anchor, 525, 505, true); for (float t = 0; t < 400; t++) w.Tick(new(), t); return w.F.House == g.IdAt(525, 505) && w.M.State == SquadState.Posted ? null : $"at {w.F.X:0} {w.F.Z:0}, {w.Act.Why}"; });
        Case("R6 through a village: buildings only, each gap within the limit, 12 s in each", () =>
        {
            var g = Village(); var w = new Walker(g, 205, 505); w.Want(SquadPurpose.Advance, 805, 505); var foes = new List<Foe> { new() { X = 1400, Z = 505, Foot = true } }; float inAt = 0f; bool was = true;
            for (float t = 0; t < 900; t++) { foes[0].X = Math.Max(1400f, w.F.X + 600f); w.Tick(foes, t); bool i = w.F.House != 0; if (i && !was) inAt = t; if (!i && was && t - inAt < 12f && t > 1) return $"left after {t - inAt} s"; was = i; if (AiSquad.D(w.F.X, w.F.Z, 805, 505) < 70f) return w.Orders.Any(o => !o.a.House) ? "a stop outside a building" : w.Orders.Count < 4 ? $"only {w.Orders.Count} legs" : Say($"     {w.F.X - 205:0} ({2 * (w.F.X - 205):0} m on the card) through a village without contact: {t:0} s, {2 * (w.F.X - 205) / (t / 60):0} m a minute on the card, {w.Orders.Count} buildings"); }
            return $"stuck at {w.F.X:0}: {w.Act.Why}";
        });
        Case("R6b gather or retreat: no advance; push: the first leg within 12 s", () =>
        {
            var g = Village(); var a = new Walker(g, 205, 505); a.Want(SquadPurpose.Muster, 205, 505); for (float t = 0; t < 60; t++) a.Tick(new(), t); if (a.Orders.Count > 0) return "moved on muster"; var b = new Walker(g, 205, 505); b.Want(SquadPurpose.Advance, 900, 505); for (float t = 0; t <= 12; t++) b.Tick(new(), t); return b.Orders.Count == 1 ? null : $"{b.Orders.Count} orders, {b.Act.Why}";
        });
        Case("R6d the idle push waits for the group: not while it gathers, by order or by its own plan", () => AiSquad.MayPush(false, false, "push", 20, 20) || AiSquad.MayPush(false, true, "gather", 20, 20) || AiSquad.MayPush(true, true, "retreat", 20, 20) || AiSquad.MayPush(true, true, "hold", 5, 20) ? "pushes" : AiSquad.MayPush(false, true, "push", 20, 20) && AiSquad.MayPush(true, false, "hold", 20, 20) ? null : "does not push");
        Case("R2 against R6: a silent enemy beyond its range does not hold it", () => { var g = Village(); var w = new Walker(g, 205, 505); w.Want(SquadPurpose.Advance, 805, 505); var f = new List<Foe> { new() { X = 805, Z = 505 } }; for (float t = 0; t <= 12; t++) w.Tick(f, t); return w.Orders.Count > 0 ? null : w.Act.Why; });
        Case("R6c too open ahead: it waits and says so", () => { var g = new Ground(200); g.Box(20, 50, 2, 2, 3); g.Box(80, 50, 2, 2, 3); g.Done(); var w = new Walker(g, 205, 505); w.Want(SquadPurpose.Advance, 805, 505); var f = new List<Foe> { new() { X = 205, Z = 1005 } }; for (float t = 0; t <= 60; t++) w.Tick(f, t); return w.Orders.Count == 0 && w.Act.Why == "too open ahead" ? null : $"{w.Orders.Count} {w.Act.Why}"; });
        Case("R7 stands in the open with nothing to do: into the building near it", () => { var g = Village(); var w = new Walker(g, 255, 475); for (float t = 0; t < 40; t++) w.Tick(new(), t); return w.F.House != 0 ? null : w.Act.Why; });
        Case("an interrupted leg is picked up again after the fight", () =>
        {
            var g = Village(); var w = new Walker(g, 205, 505); w.Want(SquadPurpose.Advance, 805, 505); var f = new List<Foe> { new() { X = 330, Z = 700, Foot = true, Shoots = true, From = 8, Until = 40 } }; for (float t = 0; t < 500; t++) { w.Tick(f, t); if (AiSquad.D(w.F.X, w.F.Z, 805, 505) < 70f) return null; } return $"at {w.F.X:0}, {w.Act.Why}";
        });
        // the numbers of Virgil V839 (SquadNumbers): each with 0, as before, and on
        Case("watch loop: an enemy in range beside the way to its post: 0 sets off for the same house again and again, squad_watch_way 1 once", () =>
        {
            (int same, int all) Post(float on)
            {
                var g = new Ground(200); g.Box(20, 50, 2, 2, 3); g.Box(33, 50, 2, 2, 3); g.Box(20, 46, 2, 2, 3); g.Done(); long post = g.IdAt(335, 505); var w = new Walker(g, 205, 505) { AtR = 500f }; w.F.Kind = SquadKind.Missile; w.F.N.WatchWay = on; w.Want(SquadPurpose.Anchor, 335, 505, true); var f = new List<Foe>();
                float came = -99f; for (float t = 0; t < 600; t++) { if (w.M.State == SquadState.Moves && t - w.M.Since >= 4f && t - came > 15f) { came = t; f.Clear(); f.Add(new() { X = 335, Z = 900, From = t, Until = t + 8f }); } w.Tick(f, t); } /* a vehicle shows up each time it is on its way */ return (w.Orders.Count(o => o.a.Rule == 5 && g.IdAt(o.a.X, o.a.Z) == post), w.Orders.Count);
            }
            var a = Post(0f); var b = Post(1f); Say($"     for the same house: {a.same} times with 0, {b.same} with 1; orders {a.all} and {b.all}"); return a.same < 3 ? $"the old fault is not shown: {a.same}" : b.same > 1 ? $"{b.same} times with 1" : null;
        });
        Case("squad_forward 30: in an attack under fire the house ahead 25 further away, not one 35 further, and not back into the one it left", () =>
        {
            long To(float n, int ahead, SquadPurpose p, out long near, out long front)
            {
                var g = new Ground(200); g.Box(46, 50, 2, 2, 3); g.Box(ahead, 50, 2, 2, 3); g.Done(); near = g.IdAt(465, 505); front = g.IdAt(ahead * 10 + 5, 505); var w = new Walker(g, 505, 505); w.F.N.Forward = n; w.Want(p, 905, 505); w.Tick(new() { new() { X = 505, Z = 905, Shoots = true } }, 0); return g.IdAt(w.Act.X, w.Act.Z);
            }
            long x; return (x = To(0f, 56, SquadPurpose.Advance, out var n, out var f)) != n ? "0 is not as before" : (x = To(30f, 56, SquadPurpose.Advance, out n, out f)) != f ? "not the one ahead" : (x = To(30f, 58, SquadPurpose.Advance, out n, out f)) != n ? "one too far ahead" : (x = To(30f, 56, SquadPurpose.Hold, out n, out f)) != n ? "also when it holds" : null;
        });
        Case("squad_other_way 60: a leg that was called back: the next one more than 30 degrees aside, or none", () =>
        {
            List<double> Turn(float n, bool side)
            {
                var g = new Ground(200); g.Box(20, 50, 2, 2, 3); for (int i = 0; i < 12; i++) g.Box(32 + i * 5, 50 + i % 2, 2, 2, 3); if (side) for (int i = 0; i < 6; i++) g.Box(28 + i * 9, 64, 2, 2, 3); g.Done(); var w = new Walker(g, 205, 505); w.F.N.OtherWay = n; w.Want(SquadPurpose.Advance, 805, 505); var f = new List<Foe> { new() { X = 290, Z = 100, Shoots = true, From = 14, Until = 20 } }; var l = new List<double>(); float x = 0, z = 0;
                for (float t = 0; t < 140; t++) { x = w.F.X; z = w.F.Z; w.Tick(f, t); if (w.Act.Send && w.Act.Do == SquadDo.Leg) l.Add(Math.Abs(Math.Atan2(w.Act.Z - z, w.Act.X - x) * 180 / Math.PI)); } return l;
            }
            var a = Turn(0f, true); var b = Turn(60f, true); var c = Turn(60f, false); string S(List<double> l) => string.Join(" ", l.Take(4).Select(v => $"{v:0}")); Say($"     degrees of the legs to the goal: {S(a)} with 0 | {S(b)} with 60 | {S(c)} with 60 and no house at the side"); return a.Count < 2 || a[1] > 30 ? "the same way is not shown with 0" : b.Count < 2 || b[1] <= 30 ? "the same way again" : null;
        });
        Case("squad_keep_house 0.15: in an attack it stays in its house under fire from afar until it lost 15 %", () =>
        {
            float Out(float n, float loss, SquadPurpose p) { var g = new Ground(200); g.Box(50, 50, 2, 2, 3); g.Box(57, 56, 2, 2, 3); g.Box(50, 42, 3, 2, 3); g.Done(); var w = new Walker(g, 505, 505); w.F.N.KeepHouse = n; w.Want(p, 505, 905); var f = new List<Foe> { new() { X = 505, Z = 1005, Shoots = true } }; for (float t = 0; t < 60; t++) { w.F.Health = 1f - loss * t; w.Tick(f, t); if (w.Orders.Any(o => o.a.Rule == 3)) return t; } return 99f; }
            float a = Out(0f, 0f, SquadPurpose.Advance), b = Out(0.15f, 0f, SquadPurpose.Advance), c = Out(0.15f, 0.01f, SquadPurpose.Advance), d = Out(0.15f, 0f, SquadPurpose.Hold); Say($"     out after {a:0} s with 0, {c:0} s with 0.15 and 1 % lost a second, {d:0} s when it holds a zone"); return a > 2 ? "0 is not as before" : b < 99 ? "left without a loss" : c is < 14 or > 17 ? $"left after {c}" : d > 2 ? "also when it holds" : null;
        });
        Case("heals: goes although an enemy is in range, not while it is shot at", () =>
        {
            var g = Village(); var w = new Walker(g, 505, 505); w.F.House = g.IdAt(505, 505); w.F.Place = w.F.House != 0 ? SquadPlace.Building : SquadPlace.Open; w.Want(SquadPurpose.Heal, 205, 505); var f = new List<Foe> { new() { X = 505, Z = 700, Foot = true, Shoots = true, Until = 20 } }; for (float t = 0; t < 20; t++) { w.Tick(f, t); if (w.Act.Do == SquadDo.Leg) return $"left at {t} under fire"; } for (float t = 20; t < 45; t++) w.Tick(f, t); return w.Orders.Any(o => o.a.Do == SquadDo.Leg) ? null : w.Act.Why;
        });
        Case("soak: 20 squads, 10 minutes, 12 seeds, enemies come into view from 220 on", () => Soak(verbose, true)); Case("soak, enemies appear anywhere, also beside a squad", () => Soak(verbose, false));
        foreach (var (n, what) in new[] { (new SquadNumbers { WatchWay = 1f }, "squad_watch_way 1"), (new SquadNumbers { Forward = 30f }, "squad_forward 30"), (new SquadNumbers { OtherWay = 60f }, "squad_other_way 60"), (new SquadNumbers { Forward = 30f, OtherWay = 60f }, "both"), (new SquadNumbers { WatchWay = 1f, Forward = 30f, OtherWay = 60f, KeepHouse = 0.15f }, "all four") }) { numbers = n; Case("soak with " + what, () => Soak(verbose, true)); }
        Console.WriteLine($"{fails} failed"); return fails == 0 ? 0 : 1;
    }
    static SquadNumbers numbers;
    static string Say(string s) { Console.WriteLine(s); return null; }
    static string Soak(bool verbose, bool far)
    {
        int orders = 0, close = 0, back = 0, worstBack = 0, r1 = 0, r1late = 0, legs = 0; long sec = 0, open = 0, over = 0; double progress = 0; var why = new Dictionary<string, int>();
        for (int seed = 0; seed < 12; seed++)
        {
            var rng = new Random(seed); var g = new Ground(200); for (int v = 0; v < 9; v++) { int cx = rng.Next(200), cz = rng.Next(200); for (int h = 0; h < 14; h++) g.Box(cx + rng.Next(-22, 22), cz + rng.Next(-22, 22), rng.Next(1, 4), rng.Next(1, 4), 3); }
            for (int i = 0; i < 25; i++) { bool along = rng.Next(2) == 0; g.Box(rng.Next(200), rng.Next(200), along ? rng.Next(6, 20) : 3, along ? 3 : rng.Next(6, 20), 2); } for (int i = 0; i < 60; i++) g.Box(rng.Next(200), rng.Next(200), 2, 2, 3); g.Done();
            var foes = new List<Foe>(); for (float t = 0; t < 600; t += 6f) { bool foot = rng.Next(3) > 0, tank = !foot; foes.Add(new Foe { X = rng.Next(300, 1900), Z = rng.Next(200, 1800), Foot = foot, Shoots = rng.Next(3) > 0, Range = tank ? 600f : 280f, From = t, Until = t + rng.Next(10, 70) }); }
            var men = Enumerable.Range(0, 20).Select(_ => { var w = new Walker(g, rng.Next(100, 500), rng.Next(200, 1800)) { AtR = rng.Next(3) == 0 ? 600f : 300f }; w.F.N = numbers; w.Want(SquadPurpose.Advance, 1500, rng.Next(300, 1700)); return w; }).ToList(); var start = men.Select(w => AiSquad.D(w.F.X, w.F.Z, w.F.Intent.X, w.F.Intent.Z)).ToList(); var since = new float[20]; Array.Fill(since, -1f); var ok = new bool[20]; var clock = new float[20];
            var gone = new HashSet<Foe>(); for (float t = 0; t < 600; t++) for (int i = 0; i < 20; i++)
            {   // an enemy comes into view at some distance, not on top of a squad
                if (i == 0 && far) foreach (var e in foes) if (t >= e.From && t < e.From + 1f && men.Any(q => AiSquad.D(q.F.X, q.F.Z, e.X, e.Z) < 220f)) gone.Add(e);
                var w = men[i]; var live = foes.Where(e => t >= e.From && t - e.Until < 60f && !gone.Contains(e)).ToList(); w.Tick(live, t); sec++; bool bare = w.F.Place == SquadPlace.Open && w.F.Threat.InReach; if (!bare) clock[i] = 0f; else if (clock[i] == 0f)
                {   // what it needs to the nearest cover: at 5 a second and 3 s for the door. Shot at: the nearest building (R1)
                    var h = g.House(w.F.X, w.F.Z, 600f, _ => false); var tr = g.Trees(w.F.X, w.F.Z, 300f); float d = h.Ok && tr.Ok ? (w.F.Threat.ShotAt ? h.Dist : Math.Max(h.Dist <= tr.Dist + 150f ? h.Dist : tr.Dist, 0f)) : h.Ok ? h.Dist : tr.Ok ? tr.Dist : 600f; if (w.M.State == SquadState.LeavesFarSide) d = Math.Max(d, AiSquad.D(w.F.X, w.F.Z, w.M.To.X, w.M.To.Z)); clock[i] = t + d / 5f + 3f;
                }
                if (bare && t > clock[i]) { over++; string k2 = $"late: {w.M.State}, rule {w.Act.Rule}, {w.Act.Why}"; why[k2] = why.GetValueOrDefault(k2) + 1; }
                if (bare) { open++; string k = $"open: {w.M.State}, rule {w.Act.Rule}, {w.Act.Why}"; why[k] = why.GetValueOrDefault(k) + 1; }
                if (since[i] < 0f && w.Act.Rule == 1 && w.Act.Send && w.Act.House) { since[i] = t; ok[i] = AiSquad.D(w.F.X, w.F.Z, w.Act.X, w.Act.Z) < 60f; if (ok[i]) r1++; } else if (since[i] >= 0f && (w.F.House != 0 || t - since[i] > 15f)) { if (ok[i] && w.F.House == 0) r1late++; since[i] = -1f; }
            }
            for (int i = 0; i < 20; i++) { var w = men[i]; orders += w.Orders.Count; back += w.Back; for (int k = 1; k < w.Backs.Count; k++) if (w.Backs[k].t - w.Backs[k - 1].t < 50f) close++;   // the rule waits 60 s from the last shot, the walk back takes some of it
                foreach (var b in w.Backs) { string k = $"back: left by \"{b.left}\", returned by \"{b.back}\""; why[k] = why.GetValueOrDefault(k) + 1; } if (verbose && w.Backs.Count > 1 && Enumerable.Range(1, w.Backs.Count - 1).Any(k => w.Backs[k].t - w.Backs[k - 1].t < 60f)) Console.WriteLine($"       seed {seed} squad {i}: " + string.Join(" | ", w.Orders.Where(o => o.t > w.Backs[0].t - 60f).Take(14).Select(o => $"{o.t:0} {o.a.Do} {g.IdAt(o.a.X, o.a.Z)} {o.a.Why}"))); worstBack = Math.Max(worstBack, w.Back); legs += w.Orders.Count(o => o.a.Do == SquadDo.Leg); progress += 1 - AiSquad.D(w.F.X, w.F.Z, w.F.Intent.X, w.F.Intent.Z) / start[i]; foreach (var o in w.Orders) why[o.a.Why] = why.GetValueOrDefault(o.a.Why) + 1; }
        }
        double per = sec / (double)Math.Max(1, orders), share = 100.0 * open / sec, late = 100.0 * over / sec; Console.WriteLine($"     orders one every {per:0.0} s, back into the same building within 30 s {back} times for 240 squads (worst {worstBack}), in the open with an enemy in range {share:0.00} %, of it longer than the way to the nearest cover takes {late:0.00} %, R1 {r1} ({r1late} not inside within 15 s), legs {legs}, way to the goal done {100 * progress / 240:0} %");
        if (verbose) foreach (var k in why.OrderByDescending(k => k.Value)) Console.WriteLine($"       {k.Value} {k.Key}");
        // back into the building it left: only when it was shot at outside (R1, "no exceptions"), a minute apart, and rarely
        return why.Any(k => k.Key.StartsWith("back:") && !k.Key.Contains("returned by \"takes fire")) ? "back into a building without being shot at" : close > 0 ? $"{close} squads back into the same building twice within 50 s" : back > 240 ? $"back into the same building {back} times" : per < 8 ? $"an order every {per:0.0} s" : worstBack > 2 ? $"one squad {worstBack} times back into the same building" : late >= 0.5 ? $"{late:0.00} % longer in the open than the way to cover takes" : r1late > 0 ? $"{r1late} of {r1} not inside within 15 s" : null;
    }
}
