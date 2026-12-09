// Freedom Arrow native ROC models (Osama 9 Dec 2026: "in the next dev build, lets try to do it with the Taiwan units").
// Builds vanilla-style unit prefabs from the FAModels files (.fam meshes, .fat GPU textures, .mat.json surfaces) on top of the vanilla
// stand-in prefabs (ripped templates in Assets/Rip), registers them as Addressables and builds an FA ROC catalog.
// Run: Unity -batchmode -quit -projectPath fa-native -executeMethod FANative.BuildRocNative.Run   (env FA_IN = folder with the FAModels files)
using System; using System.Collections.Generic; using System.IO; using System.Linq;
using UnityEditor; using UnityEngine;
using UnityEditor.AddressableAssets; using UnityEditor.AddressableAssets.Settings; using UnityEditor.AddressableAssets.Settings.GroupSchemas;

namespace FANative {
public static class BuildRocNative {
    // body address, body template, turret address, turret template, battle .fam + lighter levels
    static readonly (string addr, string body, string taddr, string turret, string[] fams)[] Units = {
        ("FA/ROC/CM11", "Assets/Rip/Resources_moved/ModelPrefabs/US/US_M60.prefab",
         "FA/ROC/CM11_TURRET", "Assets/Rip/Resources_moved/ModelPrefabs/US/Turrets/US_M60/US_M60_A1.prefab",
         new[]{"m_roc_cm11_lo_static.fam","m_roc_cm11_lo_static_l1.fam","m_roc_cm11_lo_static_l2.fam"}),
    };
    const string OUT = "Assets/FA/ROC";
    static string IN => Environment.GetEnvironmentVariable("FA_IN") ?? "/home/sam/ba-native/in/roc";

    [Serializable] class MatP { public float metallic, smoothness, cutoff = 0.5f; public string alpha = "OPAQUE"; }
    [Serializable] class MatEntry { public string key; public MatP val; }

    public static void Run() {
        Directory.CreateDirectory(OUT);
        FixTemplateMaterials();
        var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
        var group = settings.FindGroup("FA_ROC") ?? settings.CreateGroup("FA_ROC", false, false, true, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
        var bs = group.GetSchema<BundledAssetGroupSchema>();
        bs.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
        bs.BundleNaming = BundledAssetGroupSchema.BundleNamingStyle.NoHash;
        // Bundles load from <game>/UserData/FreedomArrow/Native/ROC at run time ({UnityEngine.Application.dataPath} is evaluated by Addressables in the game).
        var prof = settings.profileSettings; var pid = settings.activeProfileId;
        prof.SetValue(pid, "Remote.BuildPath", "ServerData/FA_ROC");
        prof.SetValue(pid, "Remote.LoadPath", "{UnityEngine.Application.dataPath}/../UserData/FreedomArrow/Native/ROC");
        bs.BuildPath.SetVariableByName(settings, "Remote.BuildPath"); bs.LoadPath.SetVariableByName(settings, "Remote.LoadPath");
        settings.BuildRemoteCatalog = true; settings.RemoteCatalogBuildPath.SetVariableByName(settings, "Remote.BuildPath"); settings.RemoteCatalogLoadPath.SetVariableByName(settings, "Remote.LoadPath");
        settings.OverridePlayerVersion = "fa_roc";
        // Test 9 Dec 02:16: the catalog named a monoscripts bundle under the game's own aa folder ("Failed to read data for the AssetBundle
        // aa\StandaloneWindows64\..._monoscripts_..."). Addressables 2.9.1 always builds the script-reference and built-in bundles separately: they are named fa_roc_*, and the default group builds
        // and loads from our folder too, so everything the catalog names ships in Native/ROC.
        settings.MonoScriptBundleNaming = UnityEditor.AddressableAssets.Build.MonoScriptBundleNaming.Custom; settings.MonoScriptBundleCustomNaming = "fa_roc";
        settings.BuiltInBundleNaming = UnityEditor.AddressableAssets.Build.BuiltInBundleNaming.Custom; settings.BuiltInBundleCustomNaming = "fa_roc";
        var dg = settings.DefaultGroup.GetSchema<BundledAssetGroupSchema>();
        if (dg != null) { dg.BuildPath.SetVariableByName(settings, "Remote.BuildPath"); dg.LoadPath.SetVariableByName(settings, "Remote.LoadPath"); }
        foreach (var u in Units) {
            string body = BuildBody(u.addr, u.body, u.fams), tur = BuildTurret(u.taddr, u.turret);
            foreach (var (path, addr) in new[]{(body, u.addr), (tur, u.taddr)}) {
                var e = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group, false, false); e.address = addr;
                Debug.Log($"FANATIVE entry {addr} -> {path}");
            }
        }
        AssetDatabase.SaveAssets();
        AddressableAssetSettings.CleanPlayerContent(); AddressableAssetSettings.BuildPlayerContent(out var res);
        Debug.Log($"FANATIVE build error='{res.Error}' duration={res.Duration:F1}s");
        File.WriteAllLines("ServerData/FA_ROC/addresses.txt", Units.SelectMany(u => new[] { u.addr, u.taddr }));
        if (!string.IsNullOrEmpty(res.Error)) EditorApplication.Exit(2);
    }

    // Ripped template materials point at the game's UnitV3 shader graph, which the rip cannot rebuild: give them HDRP/Lit (wreck only).
    static void FixTemplateMaterials() {
        var lit = Shader.Find("HDRP/Lit");
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[]{"Assets/Rip"})) {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || !m.shader.isSupported) {
                var tex = m.GetTexturePropertyNames().Select(n => m.GetTexture(n)).FirstOrDefault(t => t != null);
                m.shader = lit; if (tex != null) m.SetTexture("_BaseColorMap", tex); EditorUtility.SetDirty(m);
                Debug.Log($"FANATIVE template material {m.name} -> HDRP/Lit (base {(tex ? tex.name : "none")})");
            }
        }
    }

    static GameObject Instantiate(string template) {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(template) ?? throw new Exception("template missing " + template);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src); PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; return go;
    }

    // Vanilla renderers off the prefab (their bones stay: the animation scripts drive them). The POLY FEW LOD folders go entirely.
    static void StripRenderers(GameObject go) {
        foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("(POLY FEW)")).ToList()) UnityEngine.Object.DestroyImmediate(t.gameObject);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true).ToList()) {
            var mf = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); if (mf) UnityEngine.Object.DestroyImmediate(mf);
        }
    }

    static string BuildBody(string addr, string template, string[] fams) {
        var go = Instantiate(template); StripRenderers(go);
        var root = go.transform.Find("root") ?? go.transform;
        var levels = new List<Renderer[]>();
        for (int L = 0; L < fams.Length; L++) {
            var lv = new GameObject($"FA_LOD{L}"); lv.transform.SetParent(root, false);
            levels.Add(ImportFam(Path.Combine(IN, fams[L]), lv.transform, addr.Replace('/', '_') + $"_L{L}"));
        }
        var lg = go.GetComponent<LODGroup>() ?? go.AddComponent<LODGroup>();
        float[] h = { 0.10f, 0.04f, 0.005f };
        lg.SetLODs(levels.Select((r, i) => new LOD(h[Math.Min(i, h.Length - 1)], r)).ToArray()); lg.RecalculateBounds();
        SetRootRenderers(go, levels.SelectMany(x => x).ToArray());
        return Save(go, addr);
    }

    static string BuildTurret(string addr, string template) {
        var go = Instantiate(template); StripRenderers(go);
        var lg = go.GetComponent<LODGroup>(); if (lg) UnityEngine.Object.DestroyImmediate(lg);
        SetRootRenderers(go, new Renderer[0]);
        return Save(go, addr);
    }

    // UnitPrefabRoot.Renderers lists every renderer; Skins (vanilla paint sets) point at the removed vanilla renderers, so they are cleared.
    static void SetRootRenderers(GameObject go, Renderer[] rs) {
        foreach (var mb in go.GetComponents<MonoBehaviour>()) {
            if (mb == null || mb.GetType().Name != "UnitPrefabRoot") continue;
            var so = new SerializedObject(mb); var p = so.FindProperty("Renderers"); p.arraySize = rs.Length;
            for (int i = 0; i < rs.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = rs[i];
            var sk = so.FindProperty("Skins"); if (sk != null) { var d = sk.FindPropertyRelative("Data"); if (d != null) d.arraySize = 0; }
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"FANATIVE {go.name}: UnitPrefabRoot renderers={rs.Length} skins cleared");
        }
    }

    static string Save(GameObject go, string addr) {
        string path = $"{OUT}/{addr.Replace('/', '_')}.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, path); UnityEngine.Object.DestroyImmediate(go); return path;
    }

    // ---------- FAModels files ----------
    static Renderer[] ImportFam(string famPath, Transform parent, string tag) {
        var dir = Path.GetDirectoryName(famPath); var mj = famPath[..^4] + ".mat.json";
        var mats = File.Exists(mj) ? ParseMatJson(File.ReadAllText(mj)) : new Dictionary<string, MatP>();
        var rs = new List<Renderer>(); var br = new BinaryReader(File.OpenRead(famPath));
        if (new string(br.ReadChars(4)) != "FAM1") throw new Exception("not a .fam " + famPath);
        int np = br.ReadInt32();
        for (int p = 0; p < np; p++) {
            string bone = Str(br); int ns = br.ReadInt32();
            if (bone != "root") Debug.LogWarning($"FANATIVE {famPath}: part on bone {bone} placed under root (pilot handles root only)");
            for (int s = 0; s < ns; s++) {
                string tex = Str(br); var col = new Color(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                int nv = br.ReadInt32();
                var pos = new Vector3[nv]; for (int k = 0; k < nv; k++) pos[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var nrm = new Vector3[nv]; for (int k = 0; k < nv; k++) nrm[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var uv = new Vector2[nv]; for (int k = 0; k < nv; k++) uv[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                int ni = br.ReadInt32(); var idx = new int[ni]; for (int k = 0; k < ni; k++) idx[k] = br.ReadInt32();
                var mesh = new Mesh { name = $"{tag}_{s}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.vertices = pos; mesh.uv = uv; mesh.triangles = idx;
                if (nrm.Any(n => n != Vector3.zero)) mesh.normals = nrm; else mesh.RecalculateNormals();
                mesh.RecalculateTangents(); mesh.RecalculateBounds(); mesh.UploadMeshData(false);
                AssetDatabase.CreateAsset(mesh, $"{OUT}/{mesh.name}.asset");
                var go = new GameObject($"part_{s}"); go.transform.SetParent(parent, false);
                // .fam positions are model-root space at rest; the root bone sits at the prefab origin, so local = model space.
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(dir, tex, col, mats); rs.Add(mr);
            }
        }
        return rs.ToArray();
    }
    static string Str(BinaryReader br) { int n = br.ReadInt32(); return System.Text.Encoding.UTF8.GetString(br.ReadBytes(n)); }
    static Dictionary<string, MatP> ParseMatJson(string s) {
        // {"tex|r,g,b,a": {...}, ...} -> JsonUtility cannot read a dictionary: split by top-level entries.
        var d = new Dictionary<string, MatP>(); int i = 0;
        while ((i = s.IndexOf('"', i)) >= 0) {
            int j = s.IndexOf('"', i + 1); string key = s.Substring(i + 1, j - i - 1); int a = s.IndexOf('{', j), b = s.IndexOf('}', a);
            // inner objects hold one nested array only (emissive), no nested braces
            d[key] = JsonUtility.FromJson<MatP>(s.Substring(a, b - a + 1)); i = b + 1;
        }
        return d;
    }
    static readonly Dictionary<string, Material> matCache = new();
    static Material Mat(string dir, string tex, Color col, Dictionary<string, MatP> mats) {
        string key = $"{tex}|{col.r:F4},{col.g:F4},{col.b:F4},{col.a:F4}";
        if (matCache.TryGetValue(key, out var cached)) return cached;
        mats.TryGetValue(key, out var p); p ??= new MatP();
        var m = new Material(Shader.Find("HDRP/Lit")) { name = Path.GetFileNameWithoutExtension(tex) + "_mat" };
        m.SetColor("_BaseColor", col.gamma);
        string stem = tex.EndsWith(".png") ? tex[..^4] : tex;
        var bc = Fat(dir, stem); if (bc) m.SetTexture("_BaseColorMap", bc);
        var nm = Fat(dir, stem + "_n"); if (nm) { m.SetTexture("_NormalMap", nm); m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_NORMALMAP_TANGENT_SPACE"); }
        var mk = Fat(dir, stem + "_mask"); if (mk) { m.SetTexture("_MaskMap", mk); m.EnableKeyword("_MASKMAP"); }
        m.SetFloat("_Metallic", p.metallic); m.SetFloat("_Smoothness", p.smoothness);
        if (p.alpha == "MASK") { m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", p.cutoff); }
        if (p.alpha == "BLEND" || col.a < 0.99f) { m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 0f); }
        m.SetFloat("_DoubleSidedEnable", 1f);
        UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m);
        AssetDatabase.CreateAsset(m, $"{OUT}/{m.name}.mat"); matCache[key] = m; return m;
    }
    // .fat: "FAT1", int32 width, height, TextureFormat, mips, linear, data length, mip data (bottom row first, as Unity stores it).
    static Texture2D Fat(string dir, string stem) {
        var f = Path.Combine(dir, stem + ".fat"); if (!File.Exists(f)) return null;
        var outp = $"{OUT}/{stem}.asset"; var have = AssetDatabase.LoadAssetAtPath<Texture2D>(outp); if (have) return have;
        var br = new BinaryReader(File.OpenRead(f)); br.ReadBytes(4);
        int w = br.ReadInt32(), h = br.ReadInt32(), fmt = br.ReadInt32(), mips = br.ReadInt32(), lin = br.ReadInt32(), n = br.ReadInt32();
        var t = new Texture2D(w, h, (TextureFormat)fmt, mips, lin != 0) { name = stem };
        t.LoadRawTextureData(br.ReadBytes(n)); t.Apply(false, false);
        AssetDatabase.CreateAsset(t, outp); return t;
    }
}
}
