// Native soldiers (Osama 28 Dec 2026: "add the sof bodies as eu bodies there should be 5 variants"). SquadMembers.ModelFileName is an Addressables
// address like a unit's, so a new body is a prefab of our own: a copy of a vanilla soldier (skeleton, Animator, the game's SoldierAnimationManager script, LODGroup)
// whose three skinned meshes are replaced here, at build time. The game loads it, animates it and puts the weapon in its hand as for its own soldiers.
// Nothing is made or moved at runtime and FAModels has no part in it. A config unit is a soldier when its fams are .fas files (set INF):
//   body = the vanilla soldier prefab, fams = the .fas detail levels, slug ending in _v<N> = colour sheets <sheet>_v<N>.fat (_n and _mask are shared).
// Meshes, normal maps and masks are the same for every colour, and a colour is used by several stand-ins (rifleman, gun crew, sniper): meshes, sheets and
// materials get bundles of their own (Shared), so they are stored and loaded once.
using System; using System.Collections.Generic; using System.IO; using System.Linq;
using UnityEditor; using UnityEngine;

namespace FANative {
static class BuildSoldiers {
    internal static bool Is(BuildRocNative.UnitCfg u) => u.fams.Length > 0 && u.fams[0].EndsWith(".fas");
    static string Variant(BuildRocNative.UnitCfg u) { var m = System.Text.RegularExpressions.Regex.Match(u.slug, @"_v\d+$"); return m.Success ? m.Value : throw new Exception("soldier slug without _v<N>: " + u.slug); }

    class Body { public string[] bones; public List<(string tex, Vector3[] pos, Vector3[] nrm, Vector2[] uv, BoneWeight[] w, int[] idx)> subs = new(); }
    static readonly Dictionary<string, Body> read = new();
    static Body Read(string file) {   // format: FAS1, as InfantryBodies.ParseBody
        if (read.TryGetValue(file, out var b)) return b;
        using var f = new BinaryReader(File.OpenRead(file)); if (new string(f.ReadChars(4)) != "FAS1") throw new Exception("not a .fas " + file);
        b = new Body { bones = Enumerable.Range(0, f.ReadInt32()).Select(_ => BuildRocNative.Str(f)).ToArray() }; int ns = f.ReadInt32();
        for (int s = 0; s < ns; s++) {
            var tex = BuildRocNative.Str(f); int nv = f.ReadInt32(); var p = new Vector3[nv]; var n = new Vector3[nv]; var uv = new Vector2[nv]; var w = new BoneWeight[nv];
            for (int i = 0; i < nv; i++) {
                p[i] = new(f.ReadSingle(), f.ReadSingle(), f.ReadSingle()); n[i] = new(f.ReadSingle(), f.ReadSingle(), f.ReadSingle()); uv[i] = new(f.ReadSingle(), f.ReadSingle());
                int a = f.ReadInt32(), c = f.ReadInt32(), d = f.ReadInt32(), e = f.ReadInt32();
                w[i] = new BoneWeight { boneIndex0 = a, boneIndex1 = c, boneIndex2 = d, boneIndex3 = e, weight0 = f.ReadSingle(), weight1 = f.ReadSingle(), weight2 = f.ReadSingle(), weight3 = f.ReadSingle() };
            }
            var idx = new int[f.ReadInt32()]; for (int i = 0; i < idx.Length; i++) idx[i] = f.ReadInt32();
            b.subs.Add((tex, p, n, uv, w, idx));
        }
        return read[file] = b;
    }
    static string Stem(string tex) => Path.GetFileNameWithoutExtension(tex);
    // Files a soldier is made from, for the "inputs unchanged" record.
    internal static IEnumerable<string> Inputs(BuildRocNative.UnitCfg u) {
        foreach (var fam in u.fams) yield return Path.Combine(BuildRocNative.IN, fam);
        foreach (var t in Read(Path.Combine(BuildRocNative.IN, u.fams[0])).subs.Select(s => Stem(s.tex)).OrderBy(t => t, StringComparer.Ordinal))
            foreach (var x in new[] { t + Variant(u), t + "_n", t + "_mask" }) yield return Path.Combine(BuildRocNative.IN, x + ".fat");
    }
    // own = "" for the meshes every stand-in with the reference skeleton shares, else the slug without its paint (a stand-in with another rest pose, below).
    static string MeshPath(string fam, string own = "") => $"{BuildRocNative.OUT}/FAM_{Path.GetFileNameWithoutExtension(fam)}{own}.asset";
    static string Own(BuildRocNative.UnitCfg u) => "_" + u.slug.Substring(0, u.slug.Length - Variant(u).Length);
    internal static IEnumerable<(string path, string addr)> Shared(IEnumerable<BuildRocNative.UnitCfg> units) {
        var paths = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var u in units.Where(Is)) {
            foreach (var fam in u.fams) paths.Add(ownMesh.Contains(Own(u)) || File.Exists(MeshPath(fam, Own(u))) ? MeshPath(fam, Own(u)) : MeshPath(fam));
            foreach (var s in Read(Path.Combine(BuildRocNative.IN, u.fams[0])).subs) {
                foreach (var x in new[] { "_n", "_mask", Variant(u) }) paths.Add($"{BuildRocNative.OUT}/FAM_{Stem(s.tex)}{x}.png.asset");
                paths.Add($"{BuildRocNative.OUT}/FAM_{Stem(s.tex)}{Variant(u)}.mat");
            }
        }
        foreach (var p in paths) yield return (p, "FA/" + BuildRocNative.SET + "/shared/" + Path.GetFileName(p).Replace(".png.asset", "").Replace(".asset", "").Replace(".mat", "_mat").Replace("FAM_", ""));
    }

    // The body was fitted to this soldier (work/new-assets-1228/sof/rig.py): his bind pose is the one its vertices are in, for every stand-in. On a stand-in with
    // another rest pose (US_Ranger_Sniper: shoulders 11 degrees, joints up to 12 cm) the same bones move the body into that pose. His head joint sits 5 cm
    // further above the neck joint, which would stretch the neck: there the head keeps the reference's distance to the neck.
    const string Reference = "Assets/Rip/Resources_moved/ModelPrefabs/Infantry/Ranger/US_Ranger_Rifle1.prefab";
    static readonly HashSet<string> ownMesh = new();
    static Dictionary<string, Matrix4x4> bind;
    static Dictionary<string, Matrix4x4> Bind(SkinnedMeshRenderer r) {
        var d = new Dictionary<string, Matrix4x4>(); for (int i = 0; i < r.bones.Length; i++) if (r.bones[i] != null) d[r.bones[i].name] = r.sharedMesh.bindposes[i]; return d;
    }
    static Mesh BodyMesh(string fam, Dictionary<string, Matrix4x4> have, string who, out bool other) {
        var b = Read(Path.Combine(BuildRocNative.IN, fam));
        if (bind == null) {
            var g = BuildRocNative.Instantiate(Reference); bind = Bind((SkinnedMeshRenderer)g.GetComponentInChildren<LODGroup>(true).GetLODs()[0].renderers.Single()); UnityEngine.Object.DestroyImmediate(g);
        }
        var miss = b.bones.Where(n => !have.ContainsKey(n) || !bind.ContainsKey(n)).ToList(); if (miss.Count > 0) throw new Exception($"{who}: no bind pose for {string.Join(", ", miss)}");
        float turn = b.bones.Max(n => Quaternion.Angle(have[n].inverse.rotation, bind[n].inverse.rotation)), move = b.bones.Max(n => Vector3.Distance(have[n].inverse.GetColumn(3), bind[n].inverse.GetColumn(3)));
        if (turn > 20f || move > 0.15f) throw new Exception($"{who}: another skeleton (bones turned {turn:F1} degrees, joints moved {move:F3})");
        other = turn > 0.5f || move > 0.002f; var use = new Dictionary<string, Matrix4x4>(bind);
        if (other) { use["Head"] = have["Head"] * have["Neck"].inverse * bind["Neck"]; Debug.Log($"FANATIVE soldier {who}: rest pose differs (bones turned {turn:F1} degrees, joints moved {move:F3}): mesh of its own, head at the reference's distance"); }
        var m = new Mesh { name = "FAM_" + Path.GetFileNameWithoutExtension(fam), indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = b.subs.SelectMany(s => s.pos).ToArray(); m.normals = b.subs.SelectMany(s => s.nrm).ToArray(); m.uv = b.subs.SelectMany(s => s.uv).ToArray(); m.boneWeights = b.subs.SelectMany(s => s.w).ToArray();
        m.bindposes = b.bones.Select(n => use[n]).ToArray(); m.subMeshCount = b.subs.Count; int start = 0;
        for (int s = 0; s < b.subs.Count; s++) { m.SetTriangles(b.subs[s].idx, s, false, start); start += b.subs[s].pos.Length; }
        m.RecalculateBounds(); m.RecalculateTangents(); return m;
    }
    static readonly Dictionary<string, Mesh> meshes = new(); static readonly Dictionary<string, Material> mats = new();
    static Material Cloth(string stem, string variant) {
        if (mats.TryGetValue(stem + variant, out var done)) return done;
        var m = new Material(Shader.Find("HDRP/Lit")) { name = "FAM_" + stem + variant };
        m.SetTexture("_BaseColorMap", BuildRocNative.Fat(BuildRocNative.IN, stem + variant) ?? throw new Exception("no colour sheet " + stem + variant));
        m.SetTexture("_NormalMap", BuildRocNative.Fat(BuildRocNative.IN, stem + "_n")); m.SetTexture("_MaskMap", BuildRocNative.Fat(BuildRocNative.IN, stem + "_mask"));
        m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f); m.SetFloat("_DoubleSidedEnable", 1f);
        UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m);
        return mats[stem + variant] = BuildRocNative.Put(m, $"{BuildRocNative.OUT}/{m.name}.mat");
    }
    internal static string Build(BuildRocNative.UnitCfg u) {
        var go = BuildRocNative.Instantiate(u.body); var lods = go.GetComponentInChildren<LODGroup>(true).GetLODs(); var all = go.GetComponentsInChildren<Transform>(true);
        if (lods.Length != u.fams.Length || go.GetComponentsInChildren<Renderer>(true).Length != lods.Length) throw new Exception($"{u.name}: {lods.Length} levels, {go.GetComponentsInChildren<Renderer>(true).Length} renderers in {u.body}");
        var rest = Bind((SkinnedMeshRenderer)lods[0].renderers.Single());   // the stand-in's bind pose, before its meshes go
        for (int L = 0; L < lods.Length; L++) {
            var r = (SkinnedMeshRenderer)lods[L].renderers.Single(); var b = Read(Path.Combine(BuildRocNative.IN, u.fams[L]));
            var made = BodyMesh(u.fams[L], rest, u.name, out var other); var own = other ? Own(u) : ""; if (other) ownMesh.Add(own);
            if (!meshes.TryGetValue(u.fams[L] + own, out var mesh)) { made.name += own; meshes[u.fams[L] + own] = mesh = BuildRocNative.Put(made, MeshPath(u.fams[L], own)); } else UnityEngine.Object.DestroyImmediate(made);
            var bones = b.bones.Select(n => all.Single(t => t.name == n)).ToArray(); var box = r.localBounds;
            r.sharedMesh = mesh; r.bones = bones; r.sharedMaterials = b.subs.Select(s => Cloth(Stem(s.tex), Variant(u))).ToArray(); r.localBounds = box; r.name = $"FAM_body_L{L}";
        }
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Debug.Log($"FANATIVE soldier {u.address}: script {(mb == null ? "MISSING" : mb.GetType().FullName)}");
        if (go.GetComponentsInChildren<MonoBehaviour>(true).Any(mb => mb == null)) throw new Exception(u.name + ": the soldier's game script is missing in this project");
        Debug.Log($"FANATIVE soldier {u.address}: {u.body}, {string.Join(" / ", lods.Select(l => ((SkinnedMeshRenderer)l.renderers[0]).sharedMesh.triangles.Length / 3))} triangles");
        return BuildRocNative.Save(go, u.address);
    }
}
}
