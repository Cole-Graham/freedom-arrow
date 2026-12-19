using MelonLoader;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace FAModels;

// 0.3.62 (Lateralus 18 Dec 2026, "go for 1 and 2"): census of a 162-unit Airbase match (work/fps-1214/phase3/census) found our
// FAModels-built tanks drawing 6-12 pieces each on the game's far level (ZTZ-96B 12, ZTZ-99A 6) where a vanilla vehicle draws 1.
// When the game puts the stand-in on detail level 3 or further (BaLodGroup._currentLodLevel), the unit's synced FA parts switch off and one
// merged copy switches on: all of its parts (of its lightest level, when it has levels) baked once, in the pose they had when first seen far away, one submesh per material.
// The merged mesh is kept per model (same part meshes), the renderer per unit. Logs the first 5 builds; first error turns it off.
public partial class Mod
{
    sealed class FarMesh { public Mesh mesh; public Material[] mats; }
    static readonly Dictionary<string, FarMesh> farMeshes = new();
    static readonly Dictionary<int, MeshRenderer> farRenderers = new();
    static readonly Dictionary<int, Il2CppBrokenArrow.Lods.BaLodGroup> farGroups = new();
    static bool farOff; static int farLogs, farBuildsThisFrame, farFrame;
    const string FarName = "FAM_far";

    static int GameLevel(GameObject root, int k)
    {
        if (!farGroups.TryGetValue(k, out var g) || g == null)
        {
            g = root.GetComponentInParent<Il2CppBrokenArrow.Lods.BaLodGroup>(true) ?? root.GetComponentInChildren<Il2CppBrokenArrow.Lods.BaLodGroup>(true);
            if (g == null) return -1;
            farGroups[k] = g;
        }
        return (int)g._currentLodLevel;
    }

    // Returns the unit's far renderer, building it when needed (at most 2 builds per frame); null = not available, keep the parts.
    static MeshRenderer Far(GameObject root, int k, string unit, MeshRenderer[] parts)
    {
        if (farRenderers.TryGetValue(k, out var fr) && fr != null) return fr;
        if (Time.frameCount != farFrame) { farFrame = Time.frameCount; farBuildsThisFrame = 0; }
        if (farBuildsThisFrame >= 2) return null;
        farBuildsThisFrame++;
        var holder = root.transform.Find("FAM_holder"); if (holder == null) return null;
        // A model with its own detail levels (SetLevels: a LODGroup on the holder) is merged from its lightest level only.
        HashSet<int> lightest = null;
        var lg = holder.GetComponent<LODGroup>();
        if (lg != null) { var ls = lg.GetLODs(); if (ls.Length > 1) { lightest = new HashSet<int>(); foreach (var r in ls[ls.Length - 1].renderers) if (r != null) lightest.Add(r.GetInstanceID()); } }
        var use = new List<(MeshRenderer r, Mesh m)>();
        foreach (var r in parts)
        {
            if (r == null || lightest != null && !lightest.Contains(r.GetInstanceID())) continue;
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            use.Add((r, mf.sharedMesh));
        }
        if (use.Count < 1) return null;
        string key = unit + "|" + string.Join(",", use.Select(u => u.m.GetInstanceID()));
        if (!farMeshes.TryGetValue(key, out var fm) || fm.mesh == null)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var toHolder = holder.worldToLocalMatrix;
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>();
            var byMat = new Dictionary<int, (Material mat, List<int> idx)>(); var order = new List<int>();
            foreach (var (r, m) in use)
            {
                var M = toHolder * r.transform.localToWorldMatrix; int off = pos.Count;
                var v = m.vertices; var n = m.normals; var t = m.uv; int nv = v.Length;
                for (int i = 0; i < nv; i++)
                {
                    pos.Add(M.MultiplyPoint3x4(v[i]));
                    nrm.Add(n != null && n.Length == nv ? M.MultiplyVector(n[i]).normalized : Vector3.up);
                    uv.Add(t != null && t.Length == nv ? t[i] : Vector2.zero);
                }
                var mats = r.sharedMaterials;
                for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
                {
                    var mat = mats[s]; if (mat == null) continue;
                    int id = mat.GetInstanceID();
                    if (!byMat.TryGetValue(id, out var e)) { e = (mat, new List<int>()); byMat[id] = e; order.Add(id); }
                    var ix = m.GetIndices(s); for (int i = 0; i < ix.Length; i++) e.idx.Add(ix[i] + off);
                }
            }
            if (order.Count == 0) return null;
            var mesh = new Mesh { name = "FAM_far_" + unit, hideFlags = HideFlags.DontUnloadUnusedAsset, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var P = new Il2CppStructArray<Vector3>(pos.Count); var N = new Il2CppStructArray<Vector3>(pos.Count); var U = new Il2CppStructArray<Vector2>(pos.Count);
            for (int i = 0; i < pos.Count; i++) { P[i] = pos[i]; N[i] = nrm[i]; U[i] = uv[i]; }
            mesh.vertices = P; mesh.normals = N; mesh.uv = U; mesh.subMeshCount = order.Count;
            for (int s = 0; s < order.Count; s++)
            {
                var src = byMat[order[s]].idx; var I = new Il2CppStructArray<int>(src.Count); for (int i = 0; i < src.Count; i++) I[i] = src[i];
                mesh.SetIndices(I, MeshTopology.Triangles, s);
            }
            mesh.RecalculateBounds();
            if (order.Any(id => byMat[id].mat.IsKeywordEnabled("_NORMALMAP"))) mesh.RecalculateTangents();
            fm = new FarMesh { mesh = mesh, mats = order.Select(id => byMat[id].mat).ToArray() };
            farMeshes[key] = fm;
            if (farLogs++ < 5) MelonLogger.Msg($"FAMODELS far level {unit}: {use.Count} pieces -> 1 ({pos.Count} vertices, {order.Count} material(s)) in {sw.ElapsedMilliseconds} ms");
        }
        var go = new GameObject(FarName); go.layer = use[0].r.gameObject.layer;
        go.transform.SetParent(holder, false);
        go.AddComponent<MeshFilter>().sharedMesh = fm.mesh;
        fr = go.AddComponent<MeshRenderer>();
        fr.sharedMaterials = new Il2CppReferenceArray<Material>(fm.mats);
        fr.shadowCastingMode = use[0].r.shadowCastingMode; fr.receiveShadows = use[0].r.receiveShadows; fr.renderingLayerMask = use[0].r.renderingLayerMask;
        fr.enabled = false;
        farRenderers[k] = fr;
        return fr;
    }

    // Called by SyncVisibility for units whose parts follow the stand-in. Returns true when the far copy is shown instead of the parts.
    static bool FarSwitch(GameObject root, int k, string unit, MeshRenderer[] parts, bool vis)
    {
        bool far = false;
        if (!farOff && vis && parts.Length >= 3)
        {
            try { if (GameLevel(root, k) >= 3) far = Far(root, k, unit, parts) != null; }
            catch (Exception ex) { farOff = true; far = false; MelonLogger.Error("FAMODELS far level: first error, turned off: " + ex); }
        }
        if (farRenderers.TryGetValue(k, out var fr) && fr != null && fr.enabled != far) fr.enabled = far;
        return far;
    }
}
