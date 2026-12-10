// The tow rope between two hulls as a model: a steel cable with cast eyes (0.3.4), or a chain of links (0.3.1) —
// Aurka 15.11: «a proper model is needed… for the chain, and with more or less real physics, not a makeshift»; then, with a
// photo of real tank tow cables: «this is what tow cables look like, they use cables, not chains».
//
// Looks only, worked out by every client for itself — nothing here touches the battle.
//   * the model: made in Blender — models/chain.blend (art/make_chain_blender.py builds it: blender -b -P …), written
//     out as models/chain.obj, which is inside the dll: «Strand» (a piece of wire rope) and «Eye» (its cast end) for
//     the cable, «Link» and «Shackle» for the chain. A file UserData/Tow/chain.obj replaces it without a rebuild.
//   * the materials: copies of one of the game's own HDRP/Lit materials (as LoiterFx's Look.cs does: a material made
//     from the bare shader at run time lacks the game's setup) — no textures; bare steel, and paint on the eyes.
//   * the motion: the rope is a row of points a fixed distance apart, its two ends pinned to the hulls' tow hooks. Each
//     frame every point keeps its own speed, falls, and the distances are put right again (the usual «Verlet rope»);
//     points do not go below the ground, and lose their sideways speed there. A cable also does not bend sharper
//     than a wire rope can, and when it is slack it lies to one side in an arc instead of folding up. So a slack rope
//     hangs and lies on the ground, a taut one is straight, and it swings when the tower jerks. Time is the game's
//     (its pause stops the rope).
//   * the pieces: laid along that row every Pitch metres (a cable's along a smooth curve through the points), turned
//     along it; chain links are rolled one way and the other in turn. Pooled objects, moved once a frame.
// Without the model or a material View.cs draws its line as before.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader.Utils;
using UnityEngine;
using Entity = Il2CppDefaultEcs.Entity;
using N3 = System.Numerics.Vector3;

namespace Tow
{
    static class Chain
    {
        // what the rope is made of (Tow.cfg, Rope): a steel cable with cast eyes — what tanks carry (0.3.4, Aurka 15.11:
        // «this is what tow cables look like, they use cables, not chains») — or the chain of 0.3.1
        sealed class Look
        {
            public string Name;
            public Mesh Piece, End;
            public Material PieceMat, EndMat;
            public Color PieceColor, EndColor; public float PieceMetal, PieceGloss, EndMetal, EndGloss;
            public float Pitch;                                                // piece to piece (make_chain_blender.py has the same numbers)
            public float EndRoom;                                              // the end part before the first piece
            public float Lie;                                                  // a lying piece's middle above the ground
            public float NodeStep;
            public bool Roll;                                                  // every second piece rolled the other way (chain links)
            public float Bend;                                                 // 0: bends freely; else two points next but one stay this × their rope length apart
            public float Lean;                                                 // a slack rope on the ground goes sideways into an arc: this share of its weight pulls it there
            // the end part is one stiff piece with the rope's first bit (a cable is pressed into its eye's socket; 0.3.5,
            // Aurka: «the eye and the cable wobble a bit against each other, though they should not»): the row's first and
            // last stretch are the end parts themselves, EndRoom long, and the rope leaves them straight
            public bool RigidEnd;
            public int Max;
        }
        static readonly Look ChainLook = new Look
        {
            Name = "chain", Pitch = 0.38f, EndRoom = 0.27f, Lie = 0.14f, NodeStep = 0.4f, Roll = true, Bend = 0f, Lean = 0f, Max = 140,
            PieceColor = new Color(0.30f, 0.29f, 0.28f, 1f), PieceMetal = 0.55f, PieceGloss = 0.35f,
            EndColor = new Color(0.30f, 0.29f, 0.28f, 1f), EndMetal = 0.55f, EndGloss = 0.35f,
        };
        static readonly Look CableLook = new Look
        {
            // a wire rope does not fold: it bends in arcs (at most about 40° from point to point)
            Name = "cable", Pitch = 0.20f, EndRoom = 0.60f, Lie = 0.05f, NodeStep = 0.3f, Roll = false, Bend = 0.94f, Lean = 0.04f, Max = 260, RigidEnd = true,
            PieceColor = new Color(0.36f, 0.36f, 0.37f, 1f), PieceMetal = 0.7f, PieceGloss = 0.45f,
            EndColor = new Color(0.21f, 0.25f, 0.15f, 1f), EndMetal = 0f, EndGloss = 0.25f,   // painted, as the hull
        };
        static Look _look;

        const int MinNodes = 6, MaxNodes = 64, Passes = 10;
        const float Gravity = 9.81f, Calm = 1.5f, Grip = 0.35f;              // Calm: how fast a swing dies, per second

        sealed class Sim
        {
            public N3[] P, Prev; public int N; public float Rope; public bool Fresh = true; public int Frame;
            public int Count;                                                  // pieces laid (kept: a count that follows every breath of the rope flickers)
            public readonly List<Transform> Links = new List<Transform>();
            public Transform A, B;
        }
        static readonly Dictionary<Entity, Sim> _sims = new Dictionary<Entity, Sim>();
        static readonly List<Entity> _gone = new List<Entity>();
        static readonly Stack<Transform> _spareLinks = new Stack<Transform>(), _spareShackles = new Stack<Transform>();
        static Material _donor;
        static Transform _root;
        static bool _modelTried, _off;
        static float _nextMat; static int _matTries;
        static int _frame;
        static Quaternion _rollA, _rollB; static bool _rolls;

        internal static void Reset()
        {
            // a new scene: its objects are gone with the old one; the meshes and the materials are kept
            // (a scene loaded on top of the old one would leave them hanging in the world: put away by hand)
            try { if (_root != null && !_root.WasCollected) UnityEngine.Object.Destroy(_root.gameObject); } catch { }
            _sims.Clear(); _spareLinks.Clear(); _spareShackles.Clear(); _root = null; _nextMat = 0f; _matTries = 0;
        }

        // false: no rope can be drawn now (no model, or none of the game's materials loaded yet) — the caller draws its line
        internal static bool Ready(float now)
        {
            if (_off) return false;
            if (!_modelTried)
            {
                _modelTried = true;
                try { Load(); }
                catch (Exception e) { Mod.Error("the rope's model", e); }
                if (_look == null) { _off = true; Mod.Log.Warning("Rope: no model — the rope stays a line."); return false; }
            }
            if (_look == null || _look.Piece == null || _look.Piece.WasCollected) { _off = true; return false; }
            if (_look.PieceMat == null || _look.PieceMat.WasCollected || _look.EndMat == null || _look.EndMat.WasCollected)
            {
                if (now < _nextMat) return false;
                _nextMat = now + 3f;
                try
                {
                    bool plain = ++_matTries > 3;
                    _look.PieceMat = Paint("Tow rope " + _look.Name, _look.PieceColor, _look.PieceMetal, _look.PieceGloss, plain);
                    _look.EndMat = _look.PieceMat == null ? null : Paint("Tow rope end " + _look.Name, _look.EndColor, _look.EndMetal, _look.EndGloss, plain);
                }
                catch (Exception e) { Mod.Error("the rope's material", e); _look.PieceMat = _look.EndMat = null; }
                if (_look.PieceMat == null || _look.EndMat == null) return false;
            }
            if (_root == null || _root.WasCollected) _root = new GameObject("Tow ropes").transform;
            if (!_rolls) { _rolls = true; _rollA = Quaternion.AngleAxis(45f, Vector3.forward); _rollB = Quaternion.AngleAxis(-45f, Vector3.forward); }
            return true;
        }

        internal static void Begin() { _frame++; }

        // every rope that was not drawn this frame is put away
        internal static void End()
        {
            if (_sims.Count == 0) return;
            _gone.Clear();
            foreach (var kv in _sims) if (kv.Value.Frame != _frame) _gone.Add(kv.Key);
            foreach (var e in _gone) { Free(_sims[e]); _sims.Remove(e); }
        }

        static void Free(Sim s)
        {
            foreach (var t in s.Links) Spare(t, _spareLinks);
            s.Links.Clear();
            Spare(s.A, _spareShackles); Spare(s.B, _spareShackles);
            s.A = s.B = null;
        }

        static void Spare(Transform t, Stack<Transform> into)
        {
            if (t == null || t.WasCollected) return;
            if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
            into.Push(t);
        }

        static Transform Take(Stack<Transform> from, Mesh mesh, Material mat, string name)
        {
            while (from.Count > 0)
            {
                var t = from.Pop();
                if (t == null || t.WasCollected) continue;
                t.gameObject.SetActive(true);
                return t;
            }
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return go.transform;
        }

        // One pair's rope for this frame. a, b: the two tow hooks in the world (the towed unit's, the tower's); groundA,
        // groundB: the ground's height under each; rope: the rope's own length; dt: the game's time since the last frame
        // (0 on a pause). False: not drawn (the caller draws its line).
        internal static bool Draw(Entity key, Vector3 a, Vector3 b, float groundA, float groundB, float rope, float dt)
        {
            if (float.IsNaN(a.x + a.y + a.z + b.x + b.y + b.z + groundA + groundB) || rope <= 0f) return false;
            if (!_sims.TryGetValue(key, out var s) || s.Rope != rope)
            {
                if (s != null) Free(s);
                int n = _look.RigidEnd
                    ? Mathf.Clamp(Mathf.Max(1, Mathf.CeilToInt((rope - 2f * _look.EndRoom) / _look.NodeStep)) + 3, MinNodes, MaxNodes)
                    : Mathf.Clamp(Mathf.CeilToInt(rope / _look.NodeStep) + 1, MinNodes, MaxNodes);
                _sims[key] = s = new Sim { N = n, Rope = rope, P = new N3[n], Prev = new N3[n] };
            }
            s.Frame = _frame;
            Step(s, new N3(a.x, a.y, a.z), new N3(b.x, b.y, b.z), groundA, groundB, Mathf.Min(dt, 0.05f));
            Place(s);
            return true;
        }

        // the level direction square to the rope's two ends (one side of it, always the same one)
        static N3 Across(N3 a, N3 b)
        {
            var c = N3.Cross(N3.UnitY, b - a);
            return c.LengthSquared() > 0.0001f ? N3.Normalize(c) : N3.UnitX;
        }

        static void Step(Sim s, N3 a, N3 b, float ga, float gb, float dt)
        {
            int n = s.N;
            float span = (b - a).Length();
            float full = Mathf.Max(s.Rope, span);                              // a rope pulled longer than it is: drawn straight
            // the stretches' lengths: the two end parts, and the rope between them in equal bits (a chain: all equal)
            float end = _look.RigidEnd ? Mathf.Min(_look.EndRoom, full * 0.25f) : full / (n - 1);
            float seg = _look.RigidEnd ? (full - 2f * end) / (n - 3) : end;
            var across = Across(a, b);
            if (s.Fresh || N3.DistanceSquared(a, s.P[0]) > 25f || N3.DistanceSquared(b, s.P[n - 1]) > 25f)
            {
                // laid out anew: a hanging curve between the ends (a parabola with the sag a rope of this length has);
                // what does not fit between the hooks and the ground lies to the side in an arc (a rope that bends in
                // arcs only cannot fold up in a heap)
                s.Fresh = false;
                float spare = Mathf.Max(0f, s.Rope - span);
                float sag = Mathf.Sqrt(0.375f * span * spare), side = 0f;
                float deep = Mathf.Max(0.05f, Mathf.Min(a.Y - ga, b.Y - gb) - _look.Lie);
                if (_look.Bend > 0f && sag > deep)
                {
                    float fits = span > 0.01f ? deep * deep / (0.375f * span) : 0f;   // the rope a sag down to the ground takes
                    side = Mathf.Sqrt(0.375f * Mathf.Max(span, 0.5f) * Mathf.Max(0f, spare - fits));
                    sag = deep;
                }
                for (int i = 0; i < n; i++)
                {
                    float t = Share(i, n, seg, end), bow = 4f * t * (1f - t);
                    var p = N3.Lerp(a, b, t) + across * (side * bow);
                    p.Y -= sag * bow;
                    float floor = ga + (gb - ga) * t + _look.Lie;
                    if (i > 0 && i < n - 1 && p.Y < floor) p.Y = floor;
                    s.P[i] = p;
                }
                // settled before it is shown: the lengths and the ground put right many times over, and no speed — a
                // curve cut off by the ground has its points too close together and would spring up like a fountain
                s.P[0] = a; s.P[n - 1] = b;
                for (int pass = 0; pass < 60; pass++) Lengths(s, seg, end, ga, gb, false);
                for (int i = 0; i < n; i++) s.Prev[i] = s.P[i];
            }
            s.P[0] = a; s.P[n - 1] = b;
            if (dt <= 0f) return;
            int steps = dt > 0.02f ? 2 : 1;
            float h = dt / steps, fall = Gravity * h * h, keep = MathF.Exp(-Calm * h);   // the same at any frame rate
            var lean = across * (fall * _look.Lean);
            for (int step = 0; step < steps; step++)
            {
                for (int i = 1; i < n - 1; i++)
                {
                    var p = s.P[i];
                    var v = (p - s.Prev[i]) * keep;
                    s.Prev[i] = p;
                    p += v + lean; p.Y -= fall;
                    s.P[i] = p;
                }
                for (int pass = 0; pass < Passes; pass++) Lengths(s, seg, end, ga, gb, true);
            }
            for (int i = 1; i < n - 1; i++)
                if (float.IsNaN(s.P[i].X + s.P[i].Y + s.P[i].Z)) { s.Fresh = true; break; }   // laid out anew next frame
        }

        // how far along the rope point i is, 0…1
        static float Share(int i, int n, float seg, float end) =>
            i <= 0 ? 0f : i >= n - 1 ? 1f : (end + (i - 1) * seg) / (2f * end + (n - 3) * seg);

        // one pass: every pair of neighbours the right distance apart (the ends do not move), no bend sharper than the
        // rope allows, nothing below the ground
        static void Lengths(Sim s, float seg, float end, float ga, float gb, bool drag)
        {
            int n = s.N;
            for (int i = 0; i < n - 1; i++)
            {
                var d = s.P[i + 1] - s.P[i];
                float len = d.Length();
                if (len < 0.0001f) continue;
                var fix = d * ((len - (i == 0 || i == n - 2 ? end : seg)) / len);
                if (i == 0) s.P[1] -= fix;
                else if (i == n - 2) s.P[i] += fix;
                else { s.P[i] += fix * 0.5f; s.P[i + 1] -= fix * 0.5f; }
            }
            if (_look.Bend > 0f)
            {
                for (int i = 0; i < n - 2; i++)
                {
                    // where the rope leaves a stiff end part it hardly bends at all, and that is held in full
                    bool socket = _look.RigidEnd && (i == 0 || i == n - 3);
                    float least = ((i == 0 ? end : seg) + (i == n - 3 ? end : seg)) * (socket ? 0.985f : _look.Bend);
                    var d = s.P[i + 2] - s.P[i];
                    float len = d.Length();
                    if (len >= least || len < 0.0001f) continue;
                    var fix = d * ((len - least) / len * (socket ? 1f : 0.5f));   // half of it a pass: it gives way to the lengths
                    if (i == 0) s.P[2] -= fix;
                    else if (i == n - 3) s.P[i] += fix;
                    else { s.P[i] += fix * 0.5f; s.P[i + 2] -= fix * 0.5f; }
                }
            }
            for (int i = 1; i < n - 1; i++)
            {
                float floor = ga + (gb - ga) * Share(i, n, seg, end) + _look.Lie;
                if (s.P[i].Y >= floor) continue;
                var p = s.P[i]; p.Y = floor; s.P[i] = p;
                if (!drag) continue;
                // on the ground it drags: part of its sideways speed is taken
                var q = s.Prev[i];
                q.X += (p.X - q.X) * Grip; q.Z += (p.Z - q.Z) * Grip; q.Y = floor;
                s.Prev[i] = q;
            }
        }

        static void Place(Sim s)
        {
            int n = s.N;
            var look = _look;
            float total = 0f;
            for (int i = 0; i < n - 1; i++) total += (s.P[i + 1] - s.P[i]).Length();
            if (total < 0.01f || float.IsNaN(total)) { foreach (var t in s.Links) if (t != null && !t.WasCollected && t.gameObject.activeSelf) t.gameObject.SetActive(false); return; }

            // where the pieces go: between the two end parts — with stiff ends those are the row's first and last
            // stretch; else the first EndRoom of the row at each end
            int first = look.RigidEnd ? 1 : 0, last = look.RigidEnd ? n - 2 : n - 1;
            float lead = 0f, run = total;
            if (look.RigidEnd) run = total - (s.P[1] - s.P[0]).Length() - (s.P[n - 1] - s.P[n - 2]).Length();
            else if (total > look.EndRoom * 4f) { lead = look.EndRoom; run = total - 2f * lead; }
            // how many pieces: by the rope's own length (or the ends' distance when it is pulled longer), and changed
            // only when that is off by most of a piece — the row of points breathes by a few centimetres all the time
            float ideal = (Mathf.Max(s.Rope, (s.P[n - 1] - s.P[0]).Length()) - look.EndRoom * 2f) / look.Pitch;
            if (s.Count == 0 || Mathf.Abs(ideal - s.Count) > 0.75f) s.Count = Mathf.Clamp(Mathf.RoundToInt(ideal), 1, look.Max);
            int want = s.Count;
            while (s.Links.Count > want) { Spare(s.Links[s.Links.Count - 1], _spareLinks); s.Links.RemoveAt(s.Links.Count - 1); }
            while (s.Links.Count < want) s.Links.Add(Take(_spareLinks, look.Piece, look.PieceMat, "Tow rope piece"));
            float gapLinks = run / want;

            // every piece's «up» comes from one sideways direction of the whole rope, so pieces do not flip over as it swings
            var across = Across(s.P[0], s.P[n - 1]);
            int at = first; float before = 0f, segLen = (s.P[at + 1] - s.P[at]).Length();
            for (int k = 0; k < want; k++)
            {
                float d = lead + (k + 0.5f) * gapLinks;
                while (at < last - 1 && before + segLen < d) { before += segLen; at++; segLen = (s.P[at + 1] - s.P[at]).Length(); }
                float t = segLen > 0.0001f ? Math.Clamp((d - before) / segLen, 0f, 1f) : 0f;
                N3 p, dir;
                if (look.Roll) { dir = s.P[at + 1] - s.P[at]; p = s.P[at] + dir * t; }
                else
                {
                    // a cable has no corners: its pieces lie on a smooth curve through the points (Catmull–Rom). At a
                    // stiff end the curve starts straight out of the end part: the point before it is made up so
                    var p1 = s.P[at]; var p2 = s.P[at + 1];
                    N3 p0, p3;
                    if (at > first) p0 = s.P[at - 1];
                    else if (look.RigidEnd) p0 = p2 - 2f * segLen * Unit(s.P[1] - s.P[0], p2 - p1);
                    else p0 = p1;
                    if (at + 2 <= last) p3 = s.P[at + 2];
                    else if (look.RigidEnd) p3 = p1 + 2f * segLen * Unit(s.P[n - 1] - s.P[n - 2], p2 - p1);
                    else p3 = p2;
                    var c1 = p2 - p0; var c2 = 2f * p0 - 5f * p1 + 4f * p2 - p3; var c3 = 3f * (p1 - p2) + p3 - p0;
                    p = 0.5f * (2f * p1 + c1 * t + c2 * (t * t) + c3 * (t * t * t));
                    dir = c1 + c2 * (2f * t) + c3 * (3f * t * t);
                    if (dir.LengthSquared() < 0.000001f) dir = p2 - p1;
                }
                var link = s.Links[k];
                if (link == null || link.WasCollected) { s.Links[k] = link = Take(_spareLinks, look.Piece, look.PieceMat, "Tow rope piece"); }
                else if (!link.gameObject.activeSelf) link.gameObject.SetActive(true);
                var rot = Along(dir, across);
                link.SetPositionAndRotation(new Vector3(p.X, p.Y, p.Z), look.Roll ? rot * ((k & 1) == 0 ? _rollA : _rollB) : rot);
            }

            if (look.End == null || look.End.WasCollected) return;
            if (s.A == null || s.A.WasCollected) s.A = Take(_spareShackles, look.End, look.EndMat, "Tow rope end");
            if (s.B == null || s.B.WasCollected) s.B = Take(_spareShackles, look.End, look.EndMat, "Tow rope end");
            s.A.SetPositionAndRotation(new Vector3(s.P[0].X, s.P[0].Y, s.P[0].Z), Along(s.P[1] - s.P[0], across));
            s.B.SetPositionAndRotation(new Vector3(s.P[n - 1].X, s.P[n - 1].Y, s.P[n - 1].Z), Along(s.P[n - 2] - s.P[n - 1], across));
        }

        static N3 Unit(N3 v, N3 or)
        {
            float len = v.Length();
            if (len > 0.0001f) return v / len;
            len = or.Length();
            return len > 0.0001f ? or / len : N3.UnitZ;
        }

        // a rotation whose forward is that direction (the model's long axis) and whose up is square to `across`
        static Quaternion Along(N3 dir, N3 across)
        {
            float len = dir.Length();
            if (len < 0.0001f || float.IsNaN(len)) return Quaternion.identity;
            dir /= len;
            var up = N3.Cross(dir, across);
            if (up.LengthSquared() < 0.0001f) up = N3.Cross(dir, N3.UnitY);    // the piece points along `across` itself
            if (up.LengthSquared() < 0.0001f) up = N3.UnitX;
            return Quaternion.LookRotation(new Vector3(dir.X, dir.Y, dir.Z), new Vector3(up.X, up.Y, up.Z));
        }

        // ---- the model ----
        static void Load()
        {
            string file = Path.Combine(MelonEnvironment.UserDataDirectory, "Tow", "chain.obj");
            Dictionary<string, Mesh> parts;
            if (File.Exists(file))
            {
                using var own = File.OpenText(file);
                parts = ParseObj(own);
                Mod.Log.Msg($"Rope: the model is read from {file}.");
            }
            else
            {
                using var st = typeof(Chain).Assembly.GetManifestResourceStream("Tow.models.chain.obj");
                if (st == null) return;
                using var rd = new StreamReader(st);
                parts = ParseObj(rd);
            }
            parts.TryGetValue("Link", out ChainLook.Piece); parts.TryGetValue("Shackle", out ChainLook.End);
            parts.TryGetValue("Strand", out CableLook.Piece); parts.TryGetValue("Eye", out CableLook.End);
            // Tow.cfg, Rope: cable (the default) or chain; whichever the model file has, if it lacks the one asked for
            bool chain = string.Equals(Mod.RopeLook, "chain", StringComparison.OrdinalIgnoreCase);
            _look = chain ? (ChainLook.Piece != null ? ChainLook : CableLook.Piece != null ? CableLook : null)
                          : (CableLook.Piece != null ? CableLook : ChainLook.Piece != null ? ChainLook : null);
            if (_look != null)
                Mod.Log.Msg($"Rope: {_look.Name} — a piece of {_look.Piece.vertexCount} vertices{(_look.End != null ? $", an end of {_look.End.vertexCount}" : ", no end part")} (Tow.cfg, Rope = cable or chain).");
        }

        // «o name», «v», «vn», «f v/vt/vn …» (triangles; texture coordinates are not used). A corner is a place and a
        // normal, each with its own number, as Blender writes them; a face without normals gets its own flat one.
        // A part whose triangles mostly face against their normals is turned (LoiterFx's Models.cs has why).
        static Dictionary<string, Mesh> ParseObj(TextReader text)
        {
            var result = new Dictionary<string, Mesh>();
            var P = new List<Vector3>(); var N = new List<Vector3>();
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();
            var corners = new Dictionary<long, int>();
            string part = null;
            var inv = CultureInfo.InvariantCulture;
            float F(string v) => float.Parse(v, inv);

            void Flush()
            {
                if (part != null && verts.Count >= 3 && tris.Count >= 3)
                {
                    int against = 0, along = 0;
                    for (int i = 0; i + 2 < tris.Count; i += 3)
                    {
                        int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                        float d = Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), norms[a] + norms[b] + norms[c]);
                        if (d < 0f) against++; else if (d > 0f) along++;
                    }
                    if (against > along)
                        for (int i = 0; i + 2 < tris.Count; i += 3) { int t2 = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t2; }
                    var mesh = new Mesh { name = "Tow_" + part };
                    mesh.vertices = (Il2CppStructArray<Vector3>)verts.ToArray();
                    mesh.normals = (Il2CppStructArray<Vector3>)norms.ToArray();
                    mesh.triangles = (Il2CppStructArray<int>)tris.ToArray();
                    mesh.RecalculateBounds();
                    mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    result[part] = mesh;
                }
                verts.Clear(); norms.Clear(); tris.Clear(); corners.Clear();
            }

            string raw;
            while ((raw = text.ReadLine()) != null)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                switch (t[0])
                {
                    case "o": Flush(); part = t.Length > 1 ? t[1] : "?"; break;
                    case "v": if (t.Length >= 4) P.Add(new Vector3(F(t[1]), F(t[2]), F(t[3]))); break;
                    case "vn": if (t.Length >= 4) N.Add(new Vector3(F(t[1]), F(t[2]), F(t[3]))); break;
                    case "f":
                        if (t.Length != 4 || part == null) break;              // triangles only
                        int[] vi = new int[3], ni = new int[3];
                        bool ok = true;
                        for (int k = 0; k < 3; k++)
                        {
                            var c = t[k + 1].Split('/');
                            ok &= int.TryParse(c[0], NumberStyles.Integer, inv, out vi[k]);
                            ni[k] = c.Length >= 3 && int.TryParse(c[2], NumberStyles.Integer, inv, out int nn) ? nn : 0;
                            if (vi[k] < 0) vi[k] = P.Count + 1 + vi[k];        // counted from the end
                            if (ni[k] < 0) ni[k] = N.Count + 1 + ni[k];
                            ok &= vi[k] >= 1 && vi[k] <= P.Count && ni[k] <= N.Count;
                        }
                        if (!ok) break;
                        Vector3 flat = default; bool hasFlat = false;
                        for (int k = 0; k < 3; k++)
                        {
                            if (ni[k] == 0)
                            {
                                // no normal given: the face's own (a corner of its own, not shared)
                                if (!hasFlat) { flat = Vector3.Cross(P[vi[1] - 1] - P[vi[0] - 1], P[vi[2] - 1] - P[vi[0] - 1]).normalized; hasFlat = true; }
                                verts.Add(P[vi[k] - 1]); norms.Add(flat); tris.Add(verts.Count - 1);
                                continue;
                            }
                            long key = ((long)vi[k] << 32) | (uint)ni[k];
                            if (!corners.TryGetValue(key, out int at)) { at = verts.Count; corners[key] = at; verts.Add(P[vi[k] - 1]); norms.Add(N[ni[k] - 1]); }
                            tris.Add(at);
                        }
                        break;
                }
            }
            Flush();
            return result;
        }

        // ---- the materials ----
        // a plain opaque HDRP/Lit material of the game's (LoiterFx's Look.cs has why a copy and not a new one)
        static Material Donor()
        {
            if (_donor != null && !_donor.WasCollected) return _donor;
            Material best = null; int bestScore = -1;
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Material>()))
            {
                var m = o?.TryCast<Material>();
                if (m == null || m.shader == null || m.shader.name != "HDRP/Lit") continue;
                string name = m.name ?? "";
                if (name.StartsWith("Tow", StringComparison.Ordinal) || name.StartsWith("LoiterFx", StringComparison.Ordinal)) continue;
                if (m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_ALPHATEST_ON")) continue;
                if (!m.HasProperty("_BaseColor")) continue;
                int score = 1 + (m.IsKeywordEnabled("_DOUBLESIDED_ON") ? 0 : 1) + (m.IsKeywordEnabled("_EMISSIVE_COLOR_MAP") ? 0 : 1);
                if (score > bestScore) { best = m; bestScore = score; if (score == 3) break; }
            }
            if (best != null) Mod.Log.Msg($"Rope: its materials are copies of the game's «{best.name}».");
            return _donor = best;
        }

        // plain: when no lit material of the game's is to be had, an unlit one of that colour
        static Material Paint(string name, Color color, float metal, float gloss, bool plain)
        {
            var best = Donor();
            if (best == null)
            {
                if (!plain) return null;
                var flat = Hud.Unlit(color, name);
                if (flat != null) flat.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return flat;
            }
            var mat = new Material(best) { name = name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            foreach (var p in new[] { "_BaseColorMap", "_BaseMap", "_MainTex", "_NormalMap", "_BumpMap", "_DetailMap", "_EmissiveColorMap", "_CoatMaskMap", "_BentNormalMap", "_MaskMap", "_MetallicGlossMap",
                         "_HeightMap", "_ThicknessMap", "_AnisotropyMap", "_SpecularColorMap", "_SubsurfaceMaskMap", "_TangentMap", "_IridescenceMaskMap" })
                if (mat.HasProperty(p)) mat.SetTexture(p, null);
            foreach (var k in new[] { "_NORMALMAP", "_DETAIL_MAP", "_EMISSIVE_COLOR_MAP", "_BENTNORMALMAP", "_MASKMAP", "_METALLICSPECGLOSSMAP",
                         "_HEIGHTMAP", "_VERTEX_DISPLACEMENT", "_PIXEL_DISPLACEMENT", "_TESSELLATION_DISPLACEMENT", "_THICKNESSMAP", "_ANISOTROPYMAP",
                         "_SPECULARCOLORMAP", "_SUBSURFACE_MASK_MAP", "_TANGENTMAP", "_IRIDESCENCE_THICKNESSMAP",
                         "_MATERIAL_FEATURE_SUBSURFACE_SCATTERING", "_MATERIAL_FEATURE_TRANSMISSION", "_MATERIAL_FEATURE_ANISOTROPY",
                         "_MATERIAL_FEATURE_CLEAR_COAT", "_MATERIAL_FEATURE_IRIDESCENCE", "_MATERIAL_FEATURE_SPECULAR_COLOR" }) mat.DisableKeyword(k);
            if (mat.HasProperty("_CoatMask")) mat.SetFloat("_CoatMask", 0f);
            foreach (var p in new[] { "_BaseColor", "_Color" }) if (mat.HasProperty(p)) mat.SetColor(p, color);
            if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", Color.black);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", gloss);
            // all pieces are one mesh with one material: drawn together where the game's renderer can
            try { mat.enableInstancing = true; } catch { }
            return mat;
        }
    }
}
