// Freedom Arrow native ROC models (Osama 9 Dec 2026: "in the next dev build, lets try to do it with the Taiwan units").
// Builds vanilla-style unit prefabs from the FAModels files (.fam meshes, .fat GPU textures, .mat.json surfaces) on top of the vanilla
// stand-in prefabs (ripped templates in Assets/Rip), registers them as Addressables and builds an FA ROC catalog.
// Run: Unity -batchmode -quit -projectPath fa-native -executeMethod FANative.BuildRocNative.Run   (env FA_IN = folder with the FAModels files)
using System; using System.Collections.Generic; using System.IO; using System.Linq;
using UnityEditor; using UnityEngine;
using UnityEditor.AddressableAssets; using UnityEditor.AddressableAssets.Settings; using UnityEditor.AddressableAssets.Settings.GroupSchemas;

namespace FANative {
public static class BuildRocNative {
    // Build list: units-config.json (mkconfig.py: roc-units.json + the ripped templates). One body prefab per unit, one stripped turret prefab
    // per ROC-only turret row. yaw/scale/offset/dustPoint are the FAModels entry's holder transform, baked into the meshes here.
    [Serializable] class TurretCfg { public int id; public string template, address; }
    [Serializable] class UnitCfg { public string name, slug, address, body; public int unit; public string[] fams; public float yaw, scale = 1; public float[] offset, dustPoint; public TurretCfg[] turrets; }
    [Serializable] class Config { public UnitCfg[] units; }
    static Config Cfg => JsonUtility.FromJson<Config>(File.ReadAllText(Environment.GetEnvironmentVariable("FA_UNITS") ?? "/home/sam/ba-native/units-config.json"));
    // FA_SET names the model set (ROC by default; CHINA for the China pilot, End 9 Dec). Each set is its own group, catalog and folder
    // <game>/UserData/FreedomArrow/Native/<SET>; addresses are FA/<SET>/...
    static readonly string SET = (Environment.GetEnvironmentVariable("FA_SET") ?? "ROC").ToUpperInvariant();
    static readonly string set = SET.ToLowerInvariant();
    static string OUT => "Assets/FA/" + SET;
    static string IN => Environment.GetEnvironmentVariable("FA_IN") ?? "/home/sam/ba-native/in/" + set;

    [Serializable] class MatP { public string key; public float metallic, smoothness, cutoff = 0.5f, opacity = 1f; public string alpha = "OPAQUE"; public bool clearGlass, preserveSpecular; public float[] metallicRemap, smoothnessRemap, emissive; }
    [Serializable] class MatList { public MatP[] items; }
    [Serializable] class MatEntry { public string key; public MatP val; }

    public static void Run() {
        Directory.CreateDirectory(OUT);
        FixTemplateMaterials();
        var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
        var group = settings.FindGroup("FA_" + SET) ?? settings.CreateGroup("FA_" + SET, false, false, true, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
        foreach (var old in group.entries.ToList()) group.RemoveAssetEntry(old, false);   // entries of an earlier (aborted) build may name deleted prefabs
        // Only this set goes into this catalog: the other FA_ groups are left out of the build.
        foreach (var g in settings.groups.Where(g => g != null && g != group && g.Name.StartsWith("FA_")))
            if (g.GetSchema<BundledAssetGroupSchema>() is { } other) { other.IncludeInBuild = false; EditorUtility.SetDirty(g); }
        bsInclude(group);
        var bs = group.GetSchema<BundledAssetGroupSchema>();
        bs.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
        bs.BundleNaming = BundledAssetGroupSchema.BundleNamingStyle.NoHash;
        // Bundles load from <game>/UserData/FreedomArrow/Native/ROC at run time ({UnityEngine.Application.dataPath} is evaluated by Addressables in the game).
        var prof = settings.profileSettings; var pid = settings.activeProfileId;
        prof.SetValue(pid, "Remote.BuildPath", "ServerData/FA_" + SET);
        prof.SetValue(pid, "Remote.LoadPath", "{UnityEngine.Application.dataPath}/../UserData/FreedomArrow/Native/" + SET);
        bs.BuildPath.SetVariableByName(settings, "Remote.BuildPath"); bs.LoadPath.SetVariableByName(settings, "Remote.LoadPath");
        settings.BuildRemoteCatalog = true; settings.RemoteCatalogBuildPath.SetVariableByName(settings, "Remote.BuildPath"); settings.RemoteCatalogLoadPath.SetVariableByName(settings, "Remote.LoadPath");
        settings.OverridePlayerVersion = "fa_" + set;
        // Test 9 Dec 02:16: the catalog named a monoscripts bundle under the game's own aa folder ("Failed to read data for the AssetBundle
        // aa\StandaloneWindows64\..._monoscripts_..."). Addressables 2.9.1 always builds the script-reference and built-in bundles separately: they are named fa_roc_*, and the default group builds
        // and loads from our folder too, so everything the catalog names ships in Native/ROC.
        settings.MonoScriptBundleNaming = UnityEditor.AddressableAssets.Build.MonoScriptBundleNaming.Custom; settings.MonoScriptBundleCustomNaming = "fa_" + set;
        settings.BuiltInBundleNaming = UnityEditor.AddressableAssets.Build.BuiltInBundleNaming.Custom; settings.BuiltInBundleCustomNaming = "fa_" + set;
        var dg = settings.DefaultGroup.GetSchema<BundledAssetGroupSchema>();
        if (dg != null) { dg.BuildPath.SetVariableByName(settings, "Remote.BuildPath"); dg.LoadPath.SetVariableByName(settings, "Remote.LoadPath"); }
        bs.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;   // one bundle per model: a unit loads only its own textures
        var cfg = Cfg; var addrs = new List<string>(); var turretsDone = new HashSet<int>();
        foreach (var u in cfg.units) {
            var made = new List<(string path, string addr)> { (BuildBody(u), u.address) };
            foreach (var t in u.turrets) if (turretsDone.Add(t.id)) made.Add((BuildTurret(t.address, t.template), t.address));
            foreach (var (path, addr) in made) {
                var e = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group, false, false); e.address = addr; addrs.Add(addr);
                Debug.Log($"FANATIVE entry {addr} -> {path}");
            }
        }
        AssetDatabase.SaveAssets();
        // The prefab work happened in an untitled scene; Addressables refuses to build with "Unsaved scenes" (9 Dec): start a fresh empty one.
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
        AddressableAssetSettings.CleanPlayerContent(); AddressableAssetSettings.BuildPlayerContent(out var res);
        Debug.Log($"FANATIVE build error='{res.Error}' duration={res.Duration:F1}s");
        File.WriteAllLines($"ServerData/FA_{SET}/addresses.txt", addrs);
        if (!string.IsNullOrEmpty(res.Error)) EditorApplication.Exit(2);
    }

    static void bsInclude(AddressableAssetGroup g) { var b = g.GetSchema<BundledAssetGroupSchema>(); if (b != null) b.IncludeInBuild = true; }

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

    // Vanilla mesh renderers off the prefab (their bones stay: the animation scripts drive them); particle, trail and line renderers (exhaust,
    // afterburners) stay. The POLY FEW LOD folders go entirely. Every skin list on the prefab is emptied: they name the removed renderers and the
    // game's SkinStorageData.CollectRendererMaterials throws on the null keys (CM-11 Armory test 9 Dec 02:22, turret prefab skins).
    static void StripRenderers(GameObject go) {
        foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("(POLY FEW)")).ToList()) UnityEngine.Object.DestroyImmediate(t.gameObject);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToList()) {
            var mf = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); if (mf) UnityEngine.Object.DestroyImmediate(mf);
        }
        int cleared = 0;
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) {
            if (mb == null) continue;
            // Skin lists: UnitPrefabRoot.Skins.Data on bodies, and a separate skin component with a top-level Data list on turrets (FPS run A,
            // 9 Dec 04:11: 148 SkinStorageData null-key errors from turret units) -- any Data array whose entries carry skinsSerializedRefs.
            var so = new SerializedObject(mb); bool ch = false;
            foreach (var d in new[] { so.FindProperty("Skins")?.FindPropertyRelative("Data"), so.FindProperty("Data") })
                if (d != null && d.isArray && d.arraySize > 0 && (d.propertyPath != "Data" || d.GetArrayElementAtIndex(0).FindPropertyRelative("skinsSerializedRefs") != null)) { d.arraySize = 0; cleared++; ch = true; }
            if (ch) so.ApplyModifiedPropertiesWithoutUndo();
        }
        Debug.Log($"FANATIVE {go.name}: vanilla mesh renderers removed, {cleared} skin list(s) cleared");
    }

    static string BuildBody(UnitCfg u) {
        var go = Instantiate(u.body); StripRenderers(go);
        var root = go.transform.Find("root") ?? go.transform;
        var off = u.offset != null && u.offset.Length == 3 ? new Vector3(u.offset[0], u.offset[1], u.offset[2]) : Vector3.zero;
        var H = Matrix4x4.TRS(off, Quaternion.Euler(0, u.yaw, 0), Vector3.one * (u.scale == 0 ? 1 : u.scale));
        var levels = new List<Renderer[]>();
        var moved = new HashSet<Transform>();
        for (int L = 0; L < u.fams.Length; L++) {
            var lv = new GameObject($"FA_LOD{L}"); lv.transform.SetParent(root, false);
            levels.Add(ImportFam(Path.Combine(IN, u.fams[L]), lv.transform, u.address.Replace('/', '_') + $"_L{L}", H, go, moved));
        }
        var lg = go.GetComponent<LODGroup>() ?? go.AddComponent<LODGroup>();
        float[] h = { 0.10f, 0.04f, 0.005f };
        lg.SetLODs(levels.Select((r, i) => new LOD(h[Math.Min(i, h.Length - 1)], r)).ToArray()); lg.RecalculateBounds();
        // FAModels dustPoint: the stand-in's dust_point transforms move to (±x, y, z) in the model's own space, keeping their side.
        if (u.dustPoint != null && u.dustPoint.Length == 3)
            foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("dust_point"))) {
                var was = H.inverse.MultiplyPoint3x4(t.position);
                t.position = H.MultiplyPoint3x4(new Vector3(Mathf.Abs(u.dustPoint[0]) * (was.x < 0 ? -1f : 1f), u.dustPoint[1], u.dustPoint[2]));
                Debug.Log($"FANATIVE {u.name}: {t.name} -> {t.position}");
            }
        SetRootRenderers(go, levels.SelectMany(x => x).ToArray());
        return Save(go, u.address);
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
        // Components whose script lives in the game's Assembly-CSharp-firstpass (crew/driver markers, e.g. AH-1W 'Pilot_Helicopter') have no stub
        // here and Unity refuses to save a prefab with a missing script: removed, and every removal logged.
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) {
            int n = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            if (n > 0) Debug.Log($"FANATIVE {addr}: removed {n} missing-script component(s) on '{t.name}'");
        }
        string path = $"{OUT}/{addr.Replace('/', '_')}.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, path); UnityEngine.Object.DestroyImmediate(go); return path;
    }

    // ---------- FAModels files ----------
    static Renderer[] ImportFam(string famPath, Transform parent, string tag, Matrix4x4 H, GameObject unit, HashSet<Transform> moved) {
        var dir = Path.GetDirectoryName(famPath); var mj = famPath[..^4] + ".matflat.json";   // flattened .mat.json (flatten in the input step)
        var mats = File.Exists(mj) ? ParseMatJson(File.ReadAllText(mj)) : new Dictionary<string, MatP>();
        var rs = new List<Renderer>(); var br = new BinaryReader(File.OpenRead(famPath));
        if (new string(br.ReadChars(4)) != "FAM1") throw new Exception("not a .fam " + famPath);
        int np = br.ReadInt32();
        for (int p = 0; p < np; p++) {
            string bone = Str(br); int ns = br.ReadInt32();
            var holder = Place(unit, parent, bone, H, moved, famPath);
            for (int s = 0; s < ns; s++) {
                string tex = Str(br); var col = new Color(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                int nv = br.ReadInt32();
                var pos = new Vector3[nv]; for (int k = 0; k < nv; k++) pos[k] = H.MultiplyPoint3x4(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                var nrm = new Vector3[nv]; for (int k = 0; k < nv; k++) nrm[k] = H.MultiplyVector(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle())).normalized;
                var uv = new Vector2[nv]; for (int k = 0; k < nv; k++) uv[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                int ni = br.ReadInt32(); var idx = new int[ni]; for (int k = 0; k < ni; k++) idx[k] = br.ReadInt32();
                var mesh = new Mesh { name = $"{tag}_{p}_{s}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.vertices = pos; mesh.uv = uv; mesh.triangles = idx;
                if (nrm.Any(n => n != Vector3.zero)) mesh.normals = nrm; else mesh.RecalculateNormals();
                mesh.RecalculateTangents(); mesh.RecalculateBounds(); mesh.UploadMeshData(false);
                AssetDatabase.CreateAsset(mesh, $"{OUT}/{mesh.name}.asset");
                // .fam positions are model space at rest and the prefab sits at the origin: the part is made at the origin and then
                // parented with its world pose kept, so it follows its bone (turret, gun, rotor, wheel, door) the vanilla way.
                var go = new GameObject($"part_{p}_{s}"); go.transform.SetParent(parent, false);
                if (holder != parent) go.transform.SetParent(holder, true);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(dir, tex, col, mats); rs.Add(mr);
            }
        }
        return rs.ToArray();
    }
    // FAModels part names (FAModels + FAUnitAnimations 1.2.8 conventions): "root"; a plain bone name ("body", "special_anim");
    // FAG|<pitch path>|ax,ay,az,rx,ry,rz|<member> (gun: anchor = pitch pivot, ring = yaw centre; member = turret_*, the pitch node or recoil_*);
    // FAR|<path>|px,py,pz|axis|X (rotor); FAWR|<path>|cx,cy,cz|radius (wheel); FAA|<path>|hx,hy,hz|... (door or hatch hinge).
    // Native placement: the stand-in transform named by the path is moved to the model's pivot (its children keep their world pose, so
    // muzzle and shell points stay put) and the part is parented under it. A missing transform keeps the part static under the LOD node.
    static Transform Place(GameObject unit, Transform level, string bone, Matrix4x4 H, HashSet<Transform> moved, string fam) {
        if (bone == "root") return level;
        var f = bone.Split('|');
        if (f.Length == 1) { var t = ByName(unit.transform, bone); if (!t) Debug.LogWarning($"FANATIVE {fam}: bone '{bone}' not on the stand-in; part static"); return t ? t : level; }
        var target = ByPath(unit.transform, f[1]);
        if (!target) { Debug.LogWarning($"FANATIVE {fam}: path '{f[1]}' not on the stand-in ({f[0]}); part static"); return level; }
        var c = f.Length > 2 ? f[2].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : new float[0];
        Vector3 P(int i) => H.MultiplyPoint3x4(new Vector3(c[i], c[i + 1], c[i + 2]));
        switch (f[0]) {
            case "FAG": {
                string member = f.Length > 3 ? f[3] : target.name;
                if (member == target.name) { if (c.Length >= 3) Move(target, P(0), moved, fam); return target; }
                if (member.StartsWith("turret")) {
                    var yaw = target.parent; while (yaw && yaw != unit.transform && yaw.name != member) yaw = yaw.parent;
                    if (!yaw || yaw == unit.transform) { yaw = target.parent; while (yaw && yaw != unit.transform && !yaw.name.StartsWith("turret")) yaw = yaw.parent; }
                    if (!yaw || yaw == unit.transform) { Debug.LogWarning($"FANATIVE {fam}: no yaw node for {member}; part static"); return level; }
                    if (c.Length >= 6) Move(yaw, P(3), moved, fam); return yaw;
                }
                var sub = ByName(target, member) ?? ByName(unit.transform, member);
                if (!sub) Debug.LogWarning($"FANATIVE {fam}: gun member '{member}' not found; part on {target.name}");
                return sub ? sub : target;
            }
            case "FAR":
                if (c.Length >= 3) { Move(target, P(0), moved, fam); if (target.parent && target.parent.name.StartsWith("Rotorangle")) Move(target.parent, P(0), moved, fam); }
                return target;
            case "FAWR": case "FAA":
                if (c.Length >= 3) Move(target, P(0), moved, fam);
                return target;
            default: return target;
        }
    }
    static void Move(Transform t, Vector3 world, HashSet<Transform> moved, string fam) {
        if (!moved.Add(t)) return;
        var kids = Enumerable.Range(0, t.childCount).Select(i => t.GetChild(i)).Select(k => (k, k.position, k.rotation)).ToList();
        var was = t.position; t.position = world;
        foreach (var (k, pos, rot) in kids) { k.position = pos; k.rotation = rot; }
        Debug.Log($"FANATIVE {fam}: pivot {t.name} {was} -> {world}");
    }
    static Transform ByPath(Transform root, string path) {
        var parts = path.Split('/'); var t = root;
        for (int i = 0; i < parts.Length; i++) { var n = t.Find(parts[i]); if (!n) return null; t = n; }
        return t;
    }
    static Transform ByName(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name && !t.name.StartsWith("FA_LOD"));
    static string Str(BinaryReader br) { int n = br.ReadInt32(); return System.Text.Encoding.UTF8.GetString(br.ReadBytes(n)); }
    static Dictionary<string, MatP> ParseMatJson(string s) => JsonUtility.FromJson<MatList>(s).items.ToDictionary(m => m.key, m => m);
    static readonly Dictionary<string, Material> matCache = new();
    static Material Mat(string dir, string tex, Color col, Dictionary<string, MatP> mats) {
        string key = $"{tex}|{col.r:F4},{col.g:F4},{col.b:F4},{col.a:F4}";
        if (matCache.TryGetValue(key, out var cached)) return cached;
        mats.TryGetValue(key, out var p); p ??= new MatP();
        // Name carries a hash of the key: one texture can serve two materials (F-CK-1 tex1 = body and canopy glass), and a shared name made the
        // second CreateAsset overwrite the first (9 Dec Armory test: whole F-CK-1 drawn with the glass material).
        var m = new Material(Shader.Find("HDRP/Lit")) { name = (tex == "" ? "colour" : Path.GetFileNameWithoutExtension(tex)) + "_" + ((uint)key.GetHashCode()).ToString("x8") };
        m.SetColor("_BaseColor", col.gamma);
        string stem = tex.EndsWith(".png") ? tex[..^4] : tex;
        var bc = Fat(dir, stem); if (bc) m.SetTexture("_BaseColorMap", bc);
        var nm = Fat(dir, stem + "_n"); if (nm) { m.SetTexture("_NormalMap", nm); m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_NORMALMAP_TANGENT_SPACE"); }
        var mk = Fat(dir, stem + "_mask"); if (mk) { m.SetTexture("_MaskMap", mk); m.EnableKeyword("_MASKMAP"); }
        m.SetFloat("_Metallic", p.metallic); m.SetFloat("_Smoothness", p.smoothness);
        if (p.alpha == "MASK") { m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", p.cutoff); }
        if (p.clearGlass) { col = new Color(1, 1, 1, Mathf.Clamp01(p.opacity < 1 ? p.opacity : 0.025f)); m.SetColor("_BaseColor", col.gamma); m.SetTexture("_BaseColorMap", null); m.SetFloat("_Smoothness", 0.95f); }
        if (p.alpha == "BLEND" || col.a < 0.99f || p.clearGlass) {
            m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 0f);
            m.SetFloat("_EnableBlendModePreserveSpecularLighting", p.preserveSpecular ? 1f : 0f);
            if (p.clearGlass) { m.SetFloat("_EnableFogOnTransparent", 0f); m.SetFloat("_TransparentBackfaceEnable", 0f); }
        }
        if (p.emissive is { Length: 3 } em && em.Max() > 0) m.SetColor("_EmissiveColor", new Color(em[0], em[1], em[2]) * 1000f);
        if (mk) { var mr = p.metallicRemap is { Length: 2 } ? p.metallicRemap : new[] { 0f, 1f }; var sr = p.smoothnessRemap is { Length: 2 } ? p.smoothnessRemap : new[] { 0f, 1f };
                  m.SetFloat("_MetallicRemapMin", mr[0]); m.SetFloat("_MetallicRemapMax", mr[1]); m.SetFloat("_SmoothnessRemapMin", sr[0]); m.SetFloat("_SmoothnessRemapMax", sr[1]); }
        m.SetFloat("_DoubleSidedEnable", p.clearGlass ? 0f : 1f);
        UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m);
        m.name = "FAM_" + m.name; AssetDatabase.CreateAsset(m, $"{OUT}/{m.name}.mat"); matCache[key] = m; return m;   // FAM_: FAModels paint swaps only these
    }
    // .fat: "FAT1", int32 width, height, TextureFormat, mips, linear, data length, mip data (bottom row first, as Unity stores it).
    static Texture2D Fat(string dir, string stem) {
        var f = Path.Combine(dir, stem + ".fat"); if (!File.Exists(f)) return null;
        // Asset (= object) name FAM_<texture>.png, the name FAModels gives its own textures: its paint schemes find <texture>@<Scheme> by it.
        var outp = $"{OUT}/FAM_{stem}.png.asset"; var have = AssetDatabase.LoadAssetAtPath<Texture2D>(outp); if (have) return have;
        var br = new BinaryReader(File.OpenRead(f)); br.ReadBytes(4);
        int w = br.ReadInt32(), h = br.ReadInt32(), fmt = br.ReadInt32(), mips = br.ReadInt32(), lin = br.ReadInt32(), n = br.ReadInt32();
        var t = new Texture2D(w, h, (TextureFormat)fmt, mips, lin != 0) { name = stem };
        t.LoadRawTextureData(br.ReadBytes(n)); t.Apply(false, false);
        AssetDatabase.CreateAsset(t, outp); return t;
    }
}
}
