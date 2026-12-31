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
    [Serializable] internal class TurretCfg { public int id; public string template, address; public string parts = "", mounts = "", vehicle = ""; public bool still; }
    [Serializable] internal class UnitCfg { public string name, slug, address, body; public int unit; public string[] fams; public float yaw, scale = 1; public float[] offset, dustPoint; public TurretCfg[] turrets; public bool still, holder, flat, armory, armoryOnly; public string keep = "", mounts = "", parts = "", vehicle = ""; public bool unrig, whole; }
    [Serializable] class Config { public UnitCfg[] units; }
    static Config Cfg => JsonUtility.FromJson<Config>(File.ReadAllText(Environment.GetEnvironmentVariable("FA_UNITS") ?? "/home/sam/ba-native/units-config.json"));
    internal static string SET => Environment.GetEnvironmentVariable("FA_SET") ?? "ROC";   // bundle set: ROC, PLA ...
    internal static string OUT => "Assets/FA/" + SET;
    internal static string IN => Environment.GetEnvironmentVariable("FA_IN") ?? "/home/sam/ba-native/in/roc";
    // 12 Dec 2026 (Lateralus, thread Lateralus4: "start the deterministic native-model build fix now"; plan work/native-determinism-1212/PLAN.md):
    // the set folder is kept between builds. A unit whose inputs did not change is not rebuilt, so its assets and bundle stay the same and
    // players download only changed models. Changed assets are written into the existing asset (same GUID), never replaced.
    // Input record: Assets/FA/<SET>/inputs.tsv (key, MD5): one line per unit/turret address and per texture ("fat:" + asset path).
    // Raise BUILDER when this file's output changes on purpose: every unit is then rebuilt once.
    const string BUILDER = "2026-12-13.1";   // 13 Dec: Armory model out of the battle address (armory split) + track renderers kept empty
    static string INPUTS => OUT + "/inputs.tsv";
    static Dictionary<string, string> inputs = new();
    // FA_SEED=1, once per set folder built before inputs.tsv existed (the 0.9.13 release sets): an address or texture with no record and an
    // existing asset is taken as built from the current inputs and only recorded, so its bundle stays as it was. Use only when the inputs have
    // not changed since that build.
    static bool Seed => Environment.GetEnvironmentVariable("FA_SEED") == "1";
    static readonly Dictionary<string, string> fileMd5 = new();

    [Serializable] internal class MatP { public string key; public float metallic, smoothness, cutoff = 0.5f, opacity = 1f; public string alpha = "OPAQUE"; public bool clearGlass, preserveSpecular; public float[] metallicRemap, smoothnessRemap, emissive; public string donor; public bool sourceCanopy, ownFilm; }
    [Serializable] class MatList { public MatP[] items; }
    [Serializable] class MatEntry { public string key; public MatP val; }

    public static void Run() {
        Directory.CreateDirectory(OUT);
        FixTemplateMaterials();
        var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
        var group = settings.FindGroup("FA_" + SET) ?? settings.CreateGroup("FA_" + SET, false, false, true, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
        foreach (var old in group.entries.ToList()) group.RemoveAssetEntry(old, false);   // entries of an earlier (aborted) build may name deleted prefabs
        // One set per build: the other FA_* groups (an earlier set) stay out of this catalog.
        foreach (var g in settings.groups) { var gs = g?.GetSchema<BundledAssetGroupSchema>(); if (gs != null && g.Name.StartsWith("FA_")) gs.IncludeInBuild = g == group; }
        var bs = group.GetSchema<BundledAssetGroupSchema>();
        bs.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
        bs.BundleNaming = BundledAssetGroupSchema.BundleNamingStyle.NoHash;
        // Bundles load from <game>/UserData/FreedomArrow/Native/ROC at run time ({UnityEngine.Application.dataPath} is evaluated by Addressables in the game).
        var prof = settings.profileSettings; var pid = settings.activeProfileId;
        prof.SetValue(pid, "Remote.BuildPath", "ServerData/FA_" + SET);
        prof.SetValue(pid, "Remote.LoadPath", "{UnityEngine.Application.dataPath}/../UserData/FreedomArrow/Native/" + SET);
        bs.BuildPath.SetVariableByName(settings, "Remote.BuildPath"); bs.LoadPath.SetVariableByName(settings, "Remote.LoadPath");
        settings.BuildRemoteCatalog = true; settings.RemoteCatalogBuildPath.SetVariableByName(settings, "Remote.BuildPath"); settings.RemoteCatalogLoadPath.SetVariableByName(settings, "Remote.LoadPath");
        settings.OverridePlayerVersion = "fa_" + SET.ToLower();
        // Test 9 Dec 02:16: the catalog named a monoscripts bundle under the game's own aa folder ("Failed to read data for the AssetBundle
        // aa\StandaloneWindows64\..._monoscripts_..."). Addressables 2.9.1 always builds the script-reference and built-in bundles separately: they are named fa_roc_*, and the default group builds
        // and loads from our folder too, so everything the catalog names ships in Native/ROC.
        settings.MonoScriptBundleNaming = UnityEditor.AddressableAssets.Build.MonoScriptBundleNaming.Custom; settings.MonoScriptBundleCustomNaming = "fa_" + SET.ToLower();
        settings.BuiltInBundleNaming = UnityEditor.AddressableAssets.Build.BuiltInBundleNaming.Custom; settings.BuiltInBundleCustomNaming = "fa_" + SET.ToLower();
        var dg = settings.DefaultGroup.GetSchema<BundledAssetGroupSchema>();
        if (dg != null) { dg.BuildPath.SetVariableByName(settings, "Remote.BuildPath"); dg.LoadPath.SetVariableByName(settings, "Remote.LoadPath"); }
        bs.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;   // one bundle per model: a unit loads only its own textures
        // 12 Dec 2026 (Lateralus, thread Lateralus4: "plan and implement it"): build-sets.sh puts back the previous bundle of a unit whose inputs did
        // not change when Unity wrote it with the same data in another order (animator name table). The catalog's bundle CRC would then not match
        // and AssetBundle.LoadFromFileAsync(path, crc) would refuse it; with the CRC off the catalog stores 0 = no check (Addressables
        // BuildScriptPackedMode: Crc = UseAssetBundleCrc ? info.Crc : 0). The launcher still checks every file's SHA-256.
        bs.UseAssetBundleCrc = false; bs.UseAssetBundleCrcForCachedBundles = false;
        var cfg = Cfg; var addrs = new List<string>(); var turretsDone = new HashSet<int>();
        inputs = File.Exists(INPUTS) ? File.ReadAllLines(INPUTS).Select(l => l.Split('\t')).Where(f => f.Length == 2).ToDictionary(f => f[0], f => f[1]) : new();
        int kept = 0, built = 0;
        // Fixed order (by address, ordinal), not the config's order.
        foreach (var u in cfg.units.OrderBy(x => x.address, StringComparer.Ordinal)) {
            var made = new List<(string path, string addr)>();
            made.Add((Unchanged(u.address, UnitHash(u), ref kept, ref built) ?? BuildBody(u), u.address));
            foreach (var t in (u.turrets ?? new TurretCfg[0]).OrderBy(x => x.id)) if (turretsDone.Add(t.id))
                made.Add((Unchanged(t.address, TurretHash(t), ref kept, ref built) ?? BuildTurret(t), t.address));
            foreach (var (path, addr) in made) {
                var e = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group, false, false); e.address = addr; addrs.Add(addr);
                Debug.Log($"FANATIVE entry {addr} -> {path}");
            }
        }
        foreach (var (path, addr) in SharedMaterials(cfg.units)) settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group, false, false).address = addr;
        foreach (var (path, addr) in BuildVehicle.Shared(cfg.units)) settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group, false, false).address = addr;
        foreach (var (path, addr) in BuildSoldiers.Shared(cfg.units)) settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group, false, false).address = addr;
        AssetDatabase.SaveAssets();
        File.WriteAllLines(INPUTS, inputs.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "\t" + kv.Value));
        Debug.Log($"FANATIVE inputs: {kept} prefab(s) unchanged and kept, {built} built; {INPUTS}");
        // The prefab work happened in an untitled scene; Addressables refuses to build with "Unsaved scenes" (9 Dec): start a fresh empty one.
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
        if (Environment.GetEnvironmentVariable("FA_CLEAN") != "0") AddressableAssetSettings.CleanPlayerContent();   // FA_CLEAN=0: test without (PLAN step 4)
        AddressableAssetSettings.BuildPlayerContent(out var res);
        Debug.Log($"FANATIVE build error='{res.Error}' duration={res.Duration:F1}s");
        File.WriteAllLines($"ServerData/FA_{SET}/addresses.txt", addrs);
        File.WriteAllText($"ServerData/FA_{SET}/builder.txt", BUILDER + "\n");   // build-sets.sh puts back previous bundles only from the same builder
        File.WriteAllLines($"ServerData/FA_{SET}/kept.txt", keptAddrs);   // build-sets.sh: units whose previous bundle may be put back
        if (!string.IsNullOrEmpty(res.Error)) EditorApplication.Exit(2);
    }

    // Prefab path when the address's inputs equal the recorded ones and its prefab exists; otherwise null (build it) and record the new hash.
    static readonly List<string> keptAddrs = new();
    static string Unchanged(string addr, string hash, ref int kept, ref int built) {
        string path = $"{OUT}/{addr.Replace('/', '_')}.prefab";
        bool same = (inputs.TryGetValue(addr, out var was) ? was == hash : Seed) && File.Exists(path);
        inputs[addr] = hash;
        if (same) { kept++; keptAddrs.Add(addr); Debug.Log($"FANATIVE keep {addr}: inputs unchanged"); return path; }
        built++; Debug.Log($"FANATIVE build {addr}: {(was == null ? "new" : "inputs changed")}"); return null;
    }
    // Unit inputs: config entry, every .fam with its .matflat.json, every texture file its sub-meshes or materials name (.fat, _n, _mask),
    // the template prefab and BUILDER.
    static string UnitHash(UnitCfg u) {
        var parts = new List<string> { BUILDER, JsonUtility.ToJson(u).Replace(",\"mounts\":\"\"", "").Replace(",\"parts\":\"\"", "").Replace(",\"vehicle\":\"\"", "").Replace(",\"unrig\":false", "").Replace(",\"whole\":false", "").Replace(",\"still\":false", ""), FileMd5(u.body) };   // no mounts, no parts = the hash from before they existed
        if (u.vehicle != "") return Md5(string.Join("\n", parts.Concat(BuildVehicle.Inputs(u.vehicle))));   // a vehicle made the vanilla way (BuildVehicle.cs)
        foreach (var f in PartFams(u.parts)) FamInputs(f, parts);
        if (u.address == "FA/PLA2/cathq11") parts.Add("mast-panel-1");
        if ((u.parts ?? "").Contains('@')) parts.Add("joint-4");   // kits on a joint are written the other way since 30 Dec 2026, and have a mesh name of their own (4): build them again
        if (BuildSoldiers.Is(u)) { foreach (var f in BuildSoldiers.Inputs(u)) parts.Add(Path.GetFileName(f) + "=" + FileMd5(f)); return Md5(string.Join("\n", parts)); }
        foreach (var fam in u.fams) FamInputs(fam, parts);
        return Md5(string.Join("\n", parts));
    }
    static string TurretHash(TurretCfg t) {
        if (t.vehicle != "") return Md5(string.Join("\n", BuildVehicle.Inputs(t.vehicle).Append(BUILDER).Append(FileMd5(t.template))));
        if (t.parts == "" && t.mounts == "") return Md5(BUILDER, File.ReadAllBytes(t.template));   // as before they existed
        var l = new List<string> { BUILDER, t.parts, t.mounts, FileMd5(t.template) }; foreach (var f in PartFams(t.parts)) FamInputs(f, l); if (t.parts.Contains('@')) l.Add("joint-3"); if (t.still) l.Add("still"); return Md5(string.Join("\n", l));
    }
    static IEnumerable<string> PartFams(string parts) => string.IsNullOrEmpty(parts) ? new string[0] : parts.Split(';').SelectMany(x => x.Split('=')[1].Split(',')).Where(f => f != "");
    static void FamInputs(string fam, List<string> parts) {
        {
            var f = Path.Combine(IN, fam); var dir = Path.GetDirectoryName(f); var mj = f[..^4] + ".matflat.json";
            parts.Add(fam + "=" + FileMd5(f)); parts.Add(FileMd5(mj));
            var tex = new SortedSet<string>(FamTextures(f), StringComparer.Ordinal);
            if (File.Exists(mj)) {
                var mats = ParseMatJson(File.ReadAllText(mj)); foreach (var k in mats.Keys) tex.Add(k.Split('|')[0]);
                // Only units with see-through materials are built again after a change of the glass code (GlassProgram, DonorGlass) or of a donor file.
                if (mats.Any(m => m.Value.clearGlass || m.Value.alpha == "BLEND" || m.Value.sourceCanopy || !string.IsNullOrEmpty(m.Value.donor) || !m.Key.EndsWith(",1.0000"))) {
                    parts.Add("glass-2");
                    foreach (var g in mats.Values.Select(m => m.donor).Where(g => !string.IsNullOrEmpty(g)).Distinct().OrderBy(g => g, StringComparer.Ordinal)) parts.Add("donor " + g + "=" + FileMd5(DonorFile(g)));
                }
            }
            foreach (var t in tex) { string stem = t.EndsWith(".png") ? t[..^4] : t; foreach (var suf in new[] { "", "_n", "_mask" }) parts.Add(stem + suf + "=" + FileMd5(Path.Combine(dir, stem + suf + ".fat"))); }
        }
    }
    static IEnumerable<string> FamTextures(string famPath) {
        using var br = new BinaryReader(File.OpenRead(famPath)); var s = br.BaseStream;
        if (new string(br.ReadChars(4)) != "FAM1") throw new Exception("not a .fam " + famPath);
        int np = br.ReadInt32(); var tex = new List<string>();
        for (int p = 0; p < np; p++) {
            Str(br); int ns = br.ReadInt32();
            for (int i = 0; i < ns; i++) {
                var t = Str(br); s.Seek(16, SeekOrigin.Current); int nv = br.ReadInt32(); s.Seek(nv * 32L, SeekOrigin.Current);
                int ni = br.ReadInt32(); s.Seek(ni * 4L, SeekOrigin.Current); if (t != "") tex.Add(t);
            }
        }
        return tex;
    }
    // MD5 of a file ("-" when it does not exist), once per run.
    static string FileMd5(string f) {
        if (fileMd5.TryGetValue(f, out var h)) return h;
        return fileMd5[f] = File.Exists(f) ? Md5(null, File.ReadAllBytes(f)) : "-";
    }
    static string Md5(string text) => Md5(null, System.Text.Encoding.UTF8.GetBytes(text));
    static string Md5(string prefix, byte[] data) {
        using var md5 = System.Security.Cryptography.MD5.Create();
        if (prefix != null) { var b = System.Text.Encoding.UTF8.GetBytes(prefix + "\n"); md5.TransformBlock(b, 0, b.Length, null, 0); }
        md5.TransformFinalBlock(data, 0, data.Length); return BitConverter.ToString(md5.Hash).Replace("-", "").ToLowerInvariant();
    }
    // Write an asset made in this run to its path: into the existing asset when there is one (GUID and references kept), else a new asset.
    // fresh: the old asset goes first. For meshes with a bone (kits on a joint): CopySerialized into one that was there left the OLD points under the new triangles, also with the bone set beforehand (seen in the Arsenal and by mesh_check.py, 30 Dec 2026).
    internal static T Put<T>(T made, string path, bool fresh = false) where T : UnityEngine.Object {
        if (fresh) AssetDatabase.DeleteAsset(path);
        var have = AssetDatabase.LoadAssetAtPath<T>(path);
        if (have == null) { AssetDatabase.CreateAsset(made, path); return made; }
        EditorUtility.CopySerialized(made, have); EditorUtility.SetDirty(have); UnityEngine.Object.DestroyImmediate(made); return have;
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

    internal static GameObject Instantiate(string template) {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(template) ?? throw new Exception("template missing " + template);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src); PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; return go;
    }

    // Vanilla mesh renderers off the prefab (their bones stay: the animation scripts drive them); particle, trail and line renderers (exhaust,
    // afterburners) stay. The POLY FEW LOD folders go entirely. Every skin list on the prefab is emptied: they name the removed renderers and the
    // game's SkinStorageData.CollectRendererMaterials throws on the null keys (CM-11 Armory test 9 Dec 02:22, turret prefab skins).
    static void StripRenderers(GameObject go, string keep) {
        var kr = string.IsNullOrEmpty(keep) ? null : new System.Text.RegularExpressions.Regex(keep, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        bool Kept(Transform t) { if (kr == null) return false; for (var x = t; x != null && x != go.transform; x = x.parent) if (kr.IsMatch(x.name)) return true; return false; }
        foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("(POLY FEW)")).ToList()) UnityEngine.Object.DestroyImmediate(t.gameObject);
        // 13 Dec 2026 (Lateralus: 0.9.13 freezes, user log: NullReferenceException at Tracks.cs:34 every frame): the game's track animation
        // (BoneContainer _traks Left/Right/Extra1/Extra2) scrolls the material of the renderer on those track objects. Removing that renderer
        // left the animation without a material. The renderer stays, empty (no mesh) and switched off, so it draws nothing and the material is there.
        var trackObjs = new HashSet<Transform>();
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) {
            if (mb == null) continue;
            var it = new SerializedObject(mb).GetIterator();
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.propertyPath.Contains("_traks.") && it.objectReferenceValue is Transform tt) trackObjs.Add(tt);
        }
        int trackKept = 0;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true).Where(r => (r is MeshRenderer || r is SkinnedMeshRenderer) && !Kept(r.transform)).ToList()) {
            if (trackObjs.Contains(r.transform)) {
                if (r is SkinnedMeshRenderer sk) sk.sharedMesh = null; else { var tmf = r.GetComponent<MeshFilter>(); if (tmf) tmf.sharedMesh = null; }
                r.enabled = false; trackKept++; continue;
            }
            var mf = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); if (mf) UnityEngine.Object.DestroyImmediate(mf);
        }
        if (trackKept > 0) Debug.Log($"FANATIVE {go.name}: {trackKept} track renderer(s) kept empty and off (track animation material)");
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

    // 11 Dec 22:1x (Lateralus, dev.7 Armory: "the textures are really low resolution and the geometry looks really bad"): the switch points
    // come from the stand-in's own LODGroup, as FAModels always did (SetLevels). 0.10/0.04/0.005 showed the crude last level from 4 % of the
    // screen; the vanilla stand-ins switch at about 0.10/0.01/0.0015. With an Armory model (cfg armory, fams[0] = the FAModels Armory 'file')
    // it is the most detailed level above the stand-in's first switch, and the battle levels follow: [h0, sqrt(h0*h1), h1, h2].
    // 13 Dec (Osama: "remove armory from battle lods"): an Armory-only address (mkset.py <address>_armory, the FAModels Armory model alone)
    // is shown only in the menus, close up; one level that never switches off, so a small preview still draws it.
    static float[] LevelHeights(GameObject template, UnitCfg u) => u.armoryOnly ? new[] { 0.0001f } : Heights(template, u.fams.Length, u.armory);
    static float[] Heights(GameObject template, int n, bool armory) {
        var src = template.GetComponentsInChildren<LODGroup>(true).Select(g => g.GetLODs()).Where(l => l.Length >= 2).OrderByDescending(l => l.Length).FirstOrDefault();
        var b = src != null ? src.Select(l => l.screenRelativeTransitionHeight).ToList() : new List<float> { 0.10f, 0.01f, 0.0015f };
        while (b.Count < 3) b.Add(b[b.Count - 1] * 0.15f);
        var h = armory ? new List<float> { b[0], Mathf.Sqrt(b[0] * b[1]), b[1], b[2] } : new List<float>(b);
        while (h.Count < n) h.Add(h[h.Count - 1] * 0.5f);
        Debug.Log($"FANATIVE LOD heights {template.name}: stand-in [{string.Join(", ", b.Select(x => x.ToString("0.####")))}] -> [{string.Join(", ", h.Take(n).Select(x => x.ToString("0.####")))}]{(armory ? " (Armory model first)" : "")}");
        return h.Take(n).ToArray();
    }

    static string BuildBody(UnitCfg u) {
        if (BuildSoldiers.Is(u)) return BuildSoldiers.Build(u);
        if (u.vehicle != "") return BuildVehicle.Build(u.vehicle, u.body, u.address, false);
        if (u.holder) return BuildBodyHolder(u);
        var go = Instantiate(u.body); var hs = LevelHeights(go, u); StripRenderers(go, "");
        var root = go.transform.Find("root") ?? go.transform;
        var off = u.offset != null && u.offset.Length == 3 ? new Vector3(u.offset[0], u.offset[1], u.offset[2]) : Vector3.zero;
        var H = Matrix4x4.TRS(off, Quaternion.Euler(0, u.yaw, 0), Vector3.one * (u.scale == 0 ? 1 : u.scale));
        var levels = new List<Renderer[]>();
        for (int L = 0; L < u.fams.Length; L++) {
            var lv = new GameObject($"FA_LOD{L}"); lv.transform.SetParent(root, false);
            levels.Add(ImportFam(Path.Combine(IN, u.fams[L]), lv.transform, u.address.Replace('/', '_') + $"_L{L}", H));
        }
        var lg = go.GetComponent<LODGroup>() ?? go.AddComponent<LODGroup>();
        lg.SetLODs(levels.Select((r, i) => new LOD(hs[i], r)).ToArray()); lg.RecalculateBounds();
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

    // PLA layout (FAModels 0.3.56): the model stays as FAModels builds it -- root/FAM_holder (the entry's offset, yaw, scale) with one
    // FAM_<bone> part per .fam part and level (FAM_<bone>_L1, _L2). FAModels' native hook moves each part onto its bone at spawn (Find, so the
    // animation-pivot mod sees it), hides the stand-in's own meshes (keep regex in the holder name) and paints it.
    static string BuildBodyHolder(UnitCfg u) {
        var go = Instantiate(u.body); var hs = LevelHeights(go, u); StripRenderers(go, u.keep ?? "");
        MoveMounts(go, u.mounts, u.address); AddParts(go, u.parts, u.address, hs, u.unrig); if (u.still) Still(go, u.address);
        var root = go.transform.Find("root") ?? go.transform;
        var h = new GameObject("FAM_holder" + (u.whole ? "|whole" : "") + (string.IsNullOrEmpty(u.keep) ? "" : "|keep=" + u.keep)).transform; h.SetParent(root, false);
        h.localPosition = u.offset != null && u.offset.Length == 3 ? new Vector3(u.offset[0], u.offset[1], u.offset[2]) : Vector3.zero;
        h.localRotation = Quaternion.Euler(0, u.yaw, 0); h.localScale = Vector3.one * (u.scale == 0 ? 1 : u.scale);
        var levels = new List<Renderer[]>();
        for (int L = 0; L < u.fams.Length; L++) levels.Add(ImportFamParts(Path.Combine(IN, u.fams[L]), h, u.address.Replace('/', '_') + $"_L{L}", L, u.flat));
        var lg = go.GetComponent<LODGroup>() ?? go.AddComponent<LODGroup>();
        lg.SetLODs(levels.Select((r, i) => new LOD(hs[i], r)).ToArray()); lg.RecalculateBounds();
        if (u.dustPoint != null && u.dustPoint.Length == 3)
            foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("dust_point"))) {
                var was = h.InverseTransformPoint(t.position);
                t.position = h.TransformPoint(new Vector3(Mathf.Abs(u.dustPoint[0]) * (was.x < 0 ? -1f : 1f), u.dustPoint[1], u.dustPoint[2]));
            }
        if (!u.flat && !u.armoryOnly && !u.unrig) AttachToBones(go, h, u.address);
        // FANative hides the turret file's kits by this name beside a whole Armory model: a kit of the Armory model itself with such a name would vanish too (Virgil V599)
        if (u.whole && go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("FAO_") && t.name.Contains("turret_")) is { } own) throw new Exception($"{u.address}: whole Armory model with a turret kit of its own: {own.name}");
        SetRootRenderers(go, levels.SelectMany(x => x).Concat(go.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("FAO_"))).ToArray());
        return Save(go, u.address);
    }

    // "turret_1=x,y,z;..." (mkset.py MOUNTS): the stand-in's weapon mounts go to our model's pylons, with everything on them (weapon and shell points). A name that is not there stops the build.
    static void MoveMounts(GameObject go, string mounts, string address) {
        if (string.IsNullOrEmpty(mounts)) return;
        foreach (var m in mounts.Split(';')) {
            var kv = m.Split('='); var f = kv[1].Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var b = Joint(go, kv[0], address); var was = b.position;
            b.position = go.transform.TransformPoint(new Vector3(f[0], f[1], f[2])); if (f.Length == 6) b.rotation = go.transform.rotation * Quaternion.Euler(f[3], f[4], f[5]);   // three more numbers: its angles (a tail rotor joint that is canted on the stand-in)
            Debug.Log($"FANATIVE {address}: mount {kv[0]} {was} -> {b.position}");
        }
    }

    // Armour choices and weapon stations that show on the model (Osama 29 Dec 2026: "Ajax can add bar armor as a protection option and the RWS as a weapon option"), the game's own way:
    // - An armour row names a node of the prefab (ArmorsJson.ModelFileName: "Brat", "Armored" ...). The game (UnitModelBuilder.InitArmors, and IntegrateBaseTurret for a turret prefab) switches that
    //   node on and the "BaseArmor" nodes off. parts "NODE=level0.fam,level1.fam,level2.fam;..." puts our kit under the node of that name; "+NODE" makes a new one beside the stand-in's own, switched off.
    // - A turret prefab of our own can carry a station the same way: NODE = one of its bones.
    // Each part has a LODGroup of its own: the game's BaLodGroup joins the groups under a unit level by level, and in the Armory, where FANative switches the body's group off, the part still shows one
    // level. Its objects are called FAO_*, not FAM_*: FANative's Armory swap removes loose FAM_* parts, and FAModels hides what is not FAM_* unless the holder's keep pattern names it (mkset.py: keep FAO_).
    // unrig (the Armory prefab of a vehicle whose turret is in the hull file): a part tied to a joint goes under its node without the joint, so that nothing hangs on a joint there. The choices still switch.
    static void AddParts(GameObject go, string parts, string address, float[] heights, bool unrig) {
        if (string.IsNullOrEmpty(parts)) return; var made = new HashSet<Transform>();
        // 30 Dec 2026: a base body without the plain-armour node (US_M60) gets an empty one under Chassis, on, so that a look can stand beside it or be the plain one (CM-11 ERA, M60A3 / Yongwu). Bodies that have it: nothing changes.
        if ((parts.Contains('+') || parts.Contains("BaseArmor")) && !go.GetComponentsInChildren<Transform>(true).Any(t => t.name == "BaseArmor")) {
            var chassis = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Chassis") ?? (address.Contains("/t_") ? go.transform : throw new Exception($"{address}: neither BaseArmor nor Chassis"));   // a turret file has its armour nodes at the top (DLC2_FV107_scimitar)
            new GameObject("BaseArmor").transform.SetParent(chassis, false); Debug.Log($"FANATIVE {address}: BaseArmor node made");
        }
        foreach (var x in parts.Split(';')) {
            var kv = x.Split('='); var at = kv[0].Split('@'); var name = at[0]; var all = go.GetComponentsInChildren<Transform>(true); Transform node;
            if (name[0] == '+') {
                name = name[1..]; node = all.FirstOrDefault(t => t.name == name && made.Contains(t));
                if (node == null && all.Any(t => t.name == name)) throw new Exception($"{address}: the stand-in has a node {name} already");
                var beside = all.FirstOrDefault(t => t.name == "BaseArmor") ?? throw new Exception($"{address}: no BaseArmor node to stand beside");
                if (node == null) { node = new GameObject(name).transform; node.SetParent(beside.parent, false); node.gameObject.SetActive(false); made.Add(node); }
            } else node = all.Where(t => t.name == name).OrderBy(t => Depth(t)).FirstOrDefault() ?? throw new Exception($"{address}: no node {name}");
            var tied = at.Length > 1 && !unrig;
            // The hull part and the turret part of one choice need meshes of their own names: until 30 Dec 2026 both were <address>_<choice>_L<n>, the second replaced the first, and the hull armour of the Warrior had no mesh (sets 0.2.198 to 0.2.201)
            if (kv[1] == "") continue;   // a node alone: the choice takes parts off and adds none here
            var h = new GameObject("FAO_" + name + (at.Length > 1 && at[1] != "body" ? "_" + at[1] : "")).transform;   // hull kits on the body joint keep their plain name: FANative finds the battle kit of an Armory kit by it h.position = Vector3.zero; h.rotation = Quaternion.identity;
            var fams = kv[1].Split(','); var levels = new List<LOD>();
            for (int L = 0; L < fams.Length; L++) levels.Add(new LOD(heights[Math.Min(L, heights.Length - 1)], ImportFamParts(Path.Combine(IN, fams[L]), h, $"{address.Replace('/', '_')}_{name}{(at.Length > 1 ? "_" + at[1] : "")}_L{L}", L, false, tied ? Joint(go, at[1], address) : null, parts.Contains('@'))));
            foreach (var t in h.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("FAM_")) t.name = "FAO_" + t.name[4..];
            // NODE@joint: shown with the node, moves with the joint (bar armour of a turret). As the game's own kits: a skinned mesh under the node with that one bone.
            if (tied) {
                var bone = Joint(go, at[1], address);
                for (int L = 0; L < levels.Count; L++) {
                    var rs = new List<Renderer>();
                    foreach (var r in levels[L].renderers) {
                        var g = r.gameObject; var mesh = g.GetComponent<MeshFilter>().sharedMesh; var mt = r.sharedMaterial;
                        UnityEngine.Object.DestroyImmediate(r); UnityEngine.Object.DestroyImmediate(g.GetComponent<MeshFilter>());
                        var sk = g.AddComponent<SkinnedMeshRenderer>(); sk.sharedMesh = mesh; sk.bones = new[] { bone }; sk.rootBone = bone; sk.sharedMaterial = mt; sk.quality = SkinQuality.Bone1;
                        var b = mesh.bounds; var m = mesh.bindposes[0]; var box = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
                        for (int c = 0; c < 8; c++) box.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1))));
                        sk.localBounds = box; rs.Add(sk);
                    }
                    levels[L] = new LOD(levels[L].screenRelativeTransitionHeight, rs.ToArray());
                }
            }
            var lg = h.gameObject.AddComponent<LODGroup>(); lg.SetLODs(levels.ToArray()); lg.RecalculateBounds();
            h.SetParent(node, true);
            Debug.Log($"FANATIVE {address}: part {name} on {node.parent?.name}/{node.name} ({(node.gameObject.activeSelf ? "shown" : "off until chosen")}), {string.Join("+", levels.Select(l => l.renderers.Length))} renderer(s)");
        }
    }
    // still (Osama 30 Dec 2026 on the UK vehicles: turrets turn in a match "like how we did the Chinese units", "Armory doesn't need rigging"; Virgil V568, V569): the borrowed turret idles in the Armory: AnimationHub._demoState holds an
    // AxisRandom that turns turret_0 by up to 45 degrees, and with it every kit on the joint, while our Armory model stands still. Without the list the joint stays at rest there. A match uses _gameState and does not change.
    static void Still(GameObject go, string address) {
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) {
            if (mb == null || mb.GetType().Name != "AnimationHub") continue;
            var so = new SerializedObject(mb); var l = so.FindProperty("_demoState") ?? throw new Exception($"{address}: AnimationHub without _demoState");
            int n = l.arraySize; l.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); Debug.Log($"FANATIVE {address}: {n} idle movement(s) of the Armory taken out");
        }
    }
    // A joint by name, or by the end of its path where two have one name ("turret_0/weapon_0" on the M109A6: its roof gun has a weapon_0 too).
    static Transform Joint(GameObject go, string name, string address) {
        string Path(Transform t) { var p = ""; for (; t != null; t = t.parent) p = "/" + t.name + p; return p; }
        var l = go.GetComponentsInChildren<Transform>(true).Where(t => Path(t).EndsWith("/" + name, StringComparison.Ordinal)).ToList();
        return l.Count == 1 ? l[0] : throw new Exception($"{address}: {l.Count} joints named {name}");
    }
    static int Depth(Transform t) { int n = 0; while (t.parent != null) { t = t.parent; n++; } return n; }
    // FANative gives the materials of a unit the game's shader when the body is made, before the game adds its turret prefab. A turret prefab with a mesh of ours therefore shares its material with the
    // body (same sheet), and the material needs a bundle of its own: two bundles with a copy each would give two materials, and the turret's would keep the build's shader.
    static IEnumerable<(string path, string addr)> SharedMaterials(IEnumerable<UnitCfg> units) {
        var paths = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var u in units) foreach (var t in u.turrets ?? new TurretCfg[0]) {
            if (t.parts == "") continue;
            var body = AssetDatabase.LoadAssetAtPath<GameObject>($"{OUT}/{u.address.Replace('/', '_')}.prefab").GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Select(AssetDatabase.GetAssetPath).ToHashSet();
            foreach (var m in AssetDatabase.LoadAssetAtPath<GameObject>($"{OUT}/{t.address.Replace('/', '_')}.prefab").GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("FAO_")).SelectMany(r => r.sharedMaterials).Select(AssetDatabase.GetAssetPath)) {
                if (!body.Contains(m)) throw new Exception($"{t.address}: material {m} is not on the body {u.address}"); paths.Add(m);
            }
        }
        foreach (var p in paths) yield return (p, "FA/" + SET + "/shared/" + Path.GetFileNameWithoutExtension(p).Replace("FAM_", "") + "_mat");
    }

    // 13 Dec 2026 (Lateralus, 0.9.13b: "the plan has to restore the most important animations while still using the native models ... turrets
    // turning, and firing effects ... The custom animations are low priority, we can just remove them for now"): parts go onto the stand-in's
    // bones when the model is built, so the game itself turns turrets, raises guns and recoils barrels, and the muzzle and firing effects on
    // those bones move with our model.
    // - A plain part (FAM_<bone>) goes onto the bone of that name, keeping its world pose, as FAModels' AttachNative did at every spawn.
    // - A gun part of the animation pack (FAG|<pitch bone path>|<trunnion x,y,z>,<ring x,y,z>[,...]|<follow bone>, FAUnitAnimationPivots 1.2.8
    //   GunPivot): the pitch bone's origin moves to our trunnion and its turret bone's origin to our turret ring (their children keep their world
    //   pose), so the game turns and raises them about our model's own axes. The part then goes onto the follow bone (turret_*, weapon_*,
    //   recoil_*), or the pitch bone when that name is not under the turret.
    // - Every other tagged part (wheels FAWR, hatches, launchers, radars, ...) stays where it is: custom animations are off for now.
    static void AttachToBones(GameObject go, Transform holder, string addr) {
        Transform FindBone(Transform t, string name) {
            if (t == holder) return null;
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var r = FindBone(t.GetChild(i), name); if (r != null) return r; }
            return null;
        }
        Transform YawParent(Transform pitch) {
            for (var t = pitch.parent; t != null; t = t.parent)
                if (t.name.StartsWith("turret_", StringComparison.OrdinalIgnoreCase) && t.name.Length > 7 && char.IsDigit(t.name[7])) return t;
            return pitch.parent;
        }
        // The pack's paths are the game's bone paths ("root/body/turret_0/weapon_0_1"). As in the pack's NativeStationResolver: a stand-in can
        // have extra levels in between (root/root_scale/body/...), and "weapon_0_1" / "recoil_0_1" name a station of channel weapon_0 /
        // recoil_0 (SameChannel) when no exact name exists. Each name is looked for below the previous one, nearest level first; an exact
        // name wins, else the only same-channel one.
        bool SameChannel(string a, string b) {
            if (a == b) return true;
            var x = a.Split('_'); var y = b.Split('_');
            return x.Length > 1 && y.Length > 1 && x[0] == y[0] && x[1] == y[1] && (x[0] == "weapon" || x[0] == "recoil") && int.TryParse(x[1], out _);
        }
        Transform Below(Transform from, string name, Vector3? near) {
            var level = new List<Transform> { from };
            while (level.Count > 0) {
                var next = new List<Transform>();
                foreach (var t in level) for (int i = 0; i < t.childCount; i++) { var c = t.GetChild(i); if (c != holder) next.Add(c); }
                var exact = next.FirstOrDefault(c => c.name == name); if (exact != null) return exact;
                var same = next.Where(c => SameChannel(c.name, name)).ToList(); if (same.Count == 1) return same[0];
                if (same.Count > 1) return near.HasValue ? same.OrderBy(c => (c.position - near.Value).sqrMagnitude).First() : null;   // several stations: the one at our trunnion
                level = next;
            }
            return null;
        }
        Transform FindPath(string path, Vector3? near = null) {
            Transform cur = go.transform;
            foreach (var seg in path.Split('/')) { cur = cur.name == seg ? cur : Below(cur, seg, near); if (cur == null) return null; }
            return cur;
        }
        var origin = new Dictionary<Transform, Vector3>();
        void MoveOrigin(Transform b, Vector3 world) {
            if (origin.ContainsKey(b)) return;
            origin[b] = world;
            var kids = Enumerable.Range(0, b.childCount).Select(i => b.GetChild(i)).Select(c => (c, c.position, c.rotation)).ToList();
            b.position = world;
            foreach (var (c, p, r) in kids) { c.position = p; c.rotation = r; }
        }
        Vector3 V3(string[] f, int at) => new Vector3(float.Parse(f[at], System.Globalization.CultureInfo.InvariantCulture),
            float.Parse(f[at + 1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(f[at + 2], System.Globalization.CultureInfo.InvariantCulture));
        int moved = 0, guns = 0, kept = 0; var miss = new SortedSet<string>();
        foreach (var part in Enumerable.Range(0, holder.childCount).Select(i => holder.GetChild(i)).ToList()) {
            if (!part.name.StartsWith("FAM_")) continue;
            var name = System.Text.RegularExpressions.Regex.Replace(part.name.Substring(4), @"_L\d+$", "");
            if (name == "root") continue;
            if (name.StartsWith("FAG|")) {
                var f = name.Split('|');
                if (f.Length != 4) { kept++; miss.Add(name.Length > 40 ? name[..40] : name); continue; }
                // @! marks a hull-mounted panel. Keep each HQ-11 LOD in the mast's model space.
                if (addr == "FA/PLA2/cathq11" && f[3].StartsWith("@!bigantenna.001~", StringComparison.Ordinal)) {
                    var body = go.transform.Find("root/body");
                    if (body == null) throw new System.InvalidOperationException("HQ-11 mast parent missing");
                    part.SetParent(body, true); moved++;
                    continue;
                }
                var path = f[1].Contains(';') ? f[1][(f[1].IndexOf(';') + 1)..] : f[1];
                var nums = f[2].Split(','); var target = f[3].Split('~')[0].TrimStart('@');
                if (nums.Length < 6) { kept++; miss.Add(path); continue; }
                var pitch = FindPath(path, go.transform.TransformPoint(V3(nums, 0)));
                if (pitch == null) { kept++; miss.Add(path); continue; }
                var yaw = YawParent(pitch);
                MoveOrigin(yaw, go.transform.TransformPoint(V3(nums, 3)));
                MoveOrigin(pitch, go.transform.TransformPoint(V3(nums, 0)));
                var onto = (yaw != null ? FindBone(yaw, target) : null) ?? pitch;
                part.SetParent(onto, true); guns++;
                continue;
            }
            if (name.Contains('|')) { kept++; continue; }   // other animation-pack parts: custom animations off
            var b = name.Contains('~') ? Joint(go, name.Replace('~', '/'), addr) : FindBone(go.transform, name);   // "turret_0~weapon_0": by the end of its path
            if (b == null) { kept++; miss.Add(name); continue; }
            part.SetParent(b, true); moved++;
        }
        Debug.Log($"FANATIVE {addr}: {moved} part(s) on their bones, {guns} gun/turret part(s) on the game's turret and gun bones ({origin.Count} bone origin(s) moved to our axes), {kept} left static{(miss.Count > 0 ? " (" + string.Join(", ", miss.Take(8)) + ")" : "")}");
    }
    // flat (9 Dec, Osama: "Just build it and ignore the animations. We will add it back in later"): every part of the file, animated ones
    // (FAG/FAWR/FAA tags) included, is built at its rest position under one FAM_root part, so the model is static and nothing moves.
    static Renderer[] ImportFamParts(string famPath, Transform holder, string tag, int L, bool flat = false, Transform joint = null, bool fresh = false) {
        var dir = Path.GetDirectoryName(famPath); var mj = famPath[..^4] + ".matflat.json";
        var mats = File.Exists(mj) ? ParseMatJson(File.ReadAllText(mj)) : new Dictionary<string, MatP>();
        var rs = new List<Renderer>(); var br = new BinaryReader(File.OpenRead(famPath));
        if (new string(br.ReadChars(4)) != "FAM1") throw new Exception("not a .fam " + famPath);
        int np = br.ReadInt32();
        // 9 Dec (Osama: "do another set of optimization"): sub-meshes of one part that share a material become one mesh and one renderer,
        // as FAModels 0.3.31 does at runtime (CSZ-181 had 3,405 renderers). Material names do not change, so FA paint still finds them.
        var byMat = new Dictionary<Material, List<CombineInstance>>(); var order = new List<Material>(); int subs = 0;
        void Emit(Transform part, string bone, int p) {
            for (int i = 0; i < order.Count; i++) {
                var src = byMat[order[i]];
                var mesh = new Mesh { name = $"{tag}_{p}_m{i}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(src.ToArray(), true, false);
                foreach (var c in src) UnityEngine.Object.DestroyImmediate(c.mesh);
                mesh.RecalculateTangents(); mesh.RecalculateBounds(); mesh.UploadMeshData(false);
                // The one bone of a kit on a joint goes on BEFORE the mesh is written to its asset. Until 30 Dec 2026 AddParts set it afterwards, on the asset: where that asset was there already from the last set, Unity took the OLD points
                // for it and kept the new triangles. In set 0.2.196 the turret kits of the Scimitar and the Warrior were heaps of torn triangles (Osama 02:31). mesh_check.py looks for it in every bundle
                if (joint != null) { mesh.boneWeights = Enumerable.Repeat(new BoneWeight { boneIndex0 = 0, weight0 = 1f }, mesh.vertexCount).ToArray(); mesh.bindposes = new[] { joint.worldToLocalMatrix * part.localToWorldMatrix }; }
                mesh = Put(mesh, $"{OUT}/{mesh.name}.asset", joint != null || fresh);
                var go = new GameObject(L == 0 ? $"FAM_{bone}_{i}" : $"FAM_{bone}_{i}_L{L}"); go.transform.SetParent(part, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = order[i]; rs.Add(mr);
            }
            Debug.Log($"FANATIVE merge {tag} part {bone} L{L}: {subs} sub-mesh(es) -> {order.Count} renderer(s)");
            byMat.Clear(); order.Clear(); subs = 0;
        }
        Transform flatPart = null;
        if (flat) { flatPart = new GameObject(L == 0 ? "FAM_root" : $"FAM_root_L{L}").transform; flatPart.SetParent(holder, false); }
        for (int p = 0; p < np; p++) {
            string bone = Str(br); int ns = br.ReadInt32();
            Transform part = flatPart;
            if (!flat) { part = new GameObject(L == 0 ? "FAM_" + bone : $"FAM_{bone}_L{L}").transform; part.SetParent(holder, false); }
            for (int s = 0; s < ns; s++) {
                string tex = Str(br); var col = new Color(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                int nv = br.ReadInt32();
                var pos = new Vector3[nv]; for (int k = 0; k < nv; k++) pos[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var nrm = new Vector3[nv]; for (int k = 0; k < nv; k++) nrm[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var uv = new Vector2[nv]; for (int k = 0; k < nv; k++) uv[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                int ni = br.ReadInt32(); var idx = new int[ni]; for (int k = 0; k < ni; k++) idx[k] = br.ReadInt32();
                var mesh = new Mesh { name = $"{tag}_{p}_{s}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                Film(mats, tex, col, pos, idx, uv, holder);
                mesh.vertices = pos; mesh.uv = uv; mesh.triangles = idx;
                if (nrm.Any(n => n != Vector3.zero)) mesh.normals = nrm; else mesh.RecalculateNormals();
                var m = Mat(dir, tex, col, mats);
                if (!byMat.TryGetValue(m, out var list)) { byMat[m] = list = new List<CombineInstance>(); order.Add(m); }
                list.Add(new CombineInstance { mesh = mesh }); subs++;
            }
            if (!flat) Emit(part, bone, p);
        }
        if (flat) Emit(flatPart, "root", 0);
        return rs.ToArray();
    }

    static string BuildTurret(TurretCfg t) {
        if (t.vehicle != "") return BuildVehicle.Build(t.vehicle, t.template, t.address, true);
        var go = Instantiate(t.template); var hs = Heights(go, 3, false); StripRenderers(go, "");
        var lg = go.GetComponent<LODGroup>(); if (lg) UnityEngine.Object.DestroyImmediate(lg);
        MoveMounts(go, t.mounts, t.address); AddParts(go, t.parts, t.address, hs, false); if (t.still) Still(go, t.address);
        SetRootRenderers(go, go.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("FAO_")).ToArray());
        return Save(go, t.address);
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

    // Two parts saved under one mesh name: the second replaced the first, and the hull armour of the Warrior was empty in every choice (sets 0.2.198 to 0.2.201). Every part of ours needs a mesh of its own; an armour part or station needs triangles.
    static void CheckParts(GameObject go, string addr) {
        var seen = new Dictionary<string, string>();
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) {
            if (!r.name.StartsWith("FAM_") && !r.name.StartsWith("FAO_")) continue;
            var m = r is SkinnedMeshRenderer k ? k.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; var who = r.transform.parent?.name + "/" + r.name;
            if (m == null) throw new Exception($"{addr}: part {who} has no mesh");
            if (r.name.StartsWith("FAO_") && Enumerable.Range(0, m.subMeshCount).Sum(i => (long)m.GetIndexCount(i)) == 0) throw new Exception($"{addr}: part {who} has 0 triangles");
            var id = AssetDatabase.GetAssetPath(m); if (id == "") id = m.name; if (seen.TryGetValue(id, out var other)) throw new Exception($"{addr}: {other} and {who} share the mesh {id}"); seen[id] = who;
        }
    }
    internal static string Save(GameObject go, string addr) {
        CheckParts(go, addr);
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
    static Renderer[] ImportFam(string famPath, Transform parent, string tag, Matrix4x4 H) {
        var dir = Path.GetDirectoryName(famPath); var mj = famPath[..^4] + ".matflat.json";   // flattened .mat.json (flatten in the input step)
        var mats = File.Exists(mj) ? ParseMatJson(File.ReadAllText(mj)) : new Dictionary<string, MatP>();
        var rs = new List<Renderer>(); var br = new BinaryReader(File.OpenRead(famPath));
        var byMat = new Dictionary<Material, List<CombineInstance>>(); var order = new List<Material>(); int subs = 0;
        if (new string(br.ReadChars(4)) != "FAM1") throw new Exception("not a .fam " + famPath);
        int np = br.ReadInt32();
        for (int p = 0; p < np; p++) {
            string bone = Str(br); int ns = br.ReadInt32();
            if (bone != "root") Debug.LogWarning($"FANATIVE {famPath}: part on bone {bone} placed under root (pilot handles root only)");
            for (int s = 0; s < ns; s++) {
                string tex = Str(br); var col = new Color(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                int nv = br.ReadInt32();
                var pos = new Vector3[nv]; for (int k = 0; k < nv; k++) pos[k] = H.MultiplyPoint3x4(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                var nrm = new Vector3[nv]; for (int k = 0; k < nv; k++) nrm[k] = H.MultiplyVector(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle())).normalized;
                var uv = new Vector2[nv]; for (int k = 0; k < nv; k++) uv[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                int ni = br.ReadInt32(); var idx = new int[ni]; for (int k = 0; k < ni; k++) idx[k] = br.ReadInt32();
                var mesh = new Mesh { name = $"{tag}_{s}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                Film(mats, tex, col, pos, idx, uv, parent);
                mesh.vertices = pos; mesh.uv = uv; mesh.triangles = idx;
                if (nrm.Any(n => n != Vector3.zero)) mesh.normals = nrm; else mesh.RecalculateNormals();
                var m = Mat(dir, tex, col, mats);
                if (!byMat.TryGetValue(m, out var list)) { byMat[m] = list = new List<CombineInstance>(); order.Add(m); }
                list.Add(new CombineInstance { mesh = mesh }); subs++;
            }
        }
        // 9 Dec: sub-meshes that share a material become one mesh and one renderer (see ImportFamParts).
        for (int i = 0; i < order.Count; i++) {
            var src = byMat[order[i]];
            var mesh = new Mesh { name = $"{tag}_m{i}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(src.ToArray(), true, false);
            foreach (var c in src) UnityEngine.Object.DestroyImmediate(c.mesh);
            mesh.RecalculateTangents(); mesh.RecalculateBounds(); mesh.UploadMeshData(false);
            mesh = Put(mesh, $"{OUT}/{mesh.name}.asset");
            var go = new GameObject($"part_{i}"); go.transform.SetParent(parent, false);
            // .fam positions are model-root space at rest; the root bone sits at the prefab origin, so local = model space.
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = order[i]; rs.Add(mr);
        }
        Debug.Log($"FANATIVE merge {tag}: {subs} sub-mesh(es) -> {order.Count} renderer(s)");
        return rs.ToArray();
    }
    internal static string Str(BinaryReader br) { int n = br.ReadInt32(); return System.Text.Encoding.UTF8.GetString(br.ReadBytes(n)); }
    internal static Dictionary<string, MatP> ParseMatJson(string s) => JsonUtility.FromJson<MatList>(s).items.ToDictionary(m => m.key, m => m);
    static readonly Dictionary<string, Material> matCache = new();
    internal static Material Mat(string dir, string tex, Color col, Dictionary<string, MatP> mats) {
        string key = $"{tex}|{col.r:F4},{col.g:F4},{col.b:F4},{col.a:F4}";
        mats.TryGetValue(key, out var p); p ??= new MatP();
        // 12 Dec (Lateralus: white J-31 / Z-9WA): the cache key includes this model's surface settings. With texture|colour alone, the first
        // model built in a set fixed the material for every later model with the same texture and colour, so one model's cockpit-glass entry
        // (clear glass, no colour map) became another model's body.
        string ck = key + "|" + JsonUtility.ToJson(p);
        if (matCache.TryGetValue(ck, out var cached)) return cached;
        // Vanilla canopy glass, built natively (Osama 21 Dec 2026: "please build the textures natively, lets start with the J-20"; 5th gen
        // = F-35 glass, Su-57D/Su-75 = Su-57 glass, 4th gen = F-16 Viper glass). A cockpitDonor entry names a vanilla glass material;
        // glass-donors/<name>.json holds every float, colour and texture of that material, read from the vanilla export. The copy is an
        // HDRP/Lit material like the game's own (same shader), made here at build time: nothing is borrowed at runtime.
        if (!string.IsNullOrEmpty(p.donor)) { var dm = DonorGlass(p.donor, ck); if (dm != null) { matCache[ck] = dm; return dm; } }
        // Name carries a hash of the key (Mono's string hash, stable between runs of this editor: the 0.9.13 assets keep their names; the no-change
        // test T1 checks it): one texture can serve two materials (F-CK-1 tex1 = body and canopy glass), and a shared name made the
        // second CreateAsset overwrite the first (9 Dec Armory test: whole F-CK-1 drawn with the glass material).
        var m = new Material(Shader.Find("HDRP/Lit")) { name = (tex == "" ? "colour" : Path.GetFileNameWithoutExtension(tex)) + "_" + ((uint)ck.GetHashCode()).ToString("x8") };
        m.SetColor("_BaseColor", col.gamma);
        string stem = tex.EndsWith(".png") ? tex[..^4] : tex;
        var bc = Fat(dir, stem); if (bc) m.SetTexture("_BaseColorMap", bc);
        var nm = Fat(dir, stem + "_n"); if (nm) { m.SetTexture("_NormalMap", nm); m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_NORMALMAP_TANGENT_SPACE"); }
        // Clear glass (clearGlass / cockpitDonor) takes no seller mask (Osama 21 Dec 2026, "a lot of glass on units are frosted"): 85 of 125
        // glass materials had one, and its metal and smoothness (Fennek: metallic 1, smoothness 0.31) overrode the clear-glass 0.95.
        var mk = p.clearGlass ? null : Fat(dir, stem + "_mask"); if (mk) { m.SetTexture("_MaskMap", mk); m.EnableKeyword("_MASKMAP"); }
        m.SetFloat("_Metallic", p.metallic); m.SetFloat("_Smoothness", p.smoothness);
        if (p.alpha == "MASK") { m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", p.cutoff); }
        if (p.clearGlass) { col = new Color(1, 1, 1, Mathf.Clamp01(p.opacity < 1 ? p.opacity : 0.025f)); m.SetColor("_BaseColor", col.gamma); m.SetTexture("_BaseColorMap", null); m.SetFloat("_Smoothness", 0.95f); m.SetFloat("_Metallic", 0f); }
        if (p.alpha == "BLEND" || col.a < 0.99f || p.clearGlass) {
            m.SetFloat("_SurfaceType", 1f); m.SetFloat("_BlendMode", 0f);
            m.SetFloat("_EnableBlendModePreserveSpecularLighting", p.preserveSpecular ? 1f : 0f);
            if (p.clearGlass) { m.SetFloat("_TransparentBackfaceEnable", 0f); }
        }
        if (p.emissive is { Length: 3 } em && em.Max() > 0) m.SetColor("_EmissiveColor", new Color(em[0], em[1], em[2]) * 1000f);
        if (mk) { var mr = p.metallicRemap is { Length: 2 } ? p.metallicRemap : new[] { 0f, 1f }; var sr = p.smoothnessRemap is { Length: 2 } ? p.smoothnessRemap : new[] { 0f, 1f };
                  m.SetFloat("_MetallicRemapMin", mr[0]); m.SetFloat("_MetallicRemapMax", mr[1]); m.SetFloat("_SmoothnessRemapMin", sr[0]); m.SetFloat("_SmoothnessRemapMax", sr[1]); }
        m.SetFloat("_DoubleSidedEnable", p.clearGlass ? 0f : 1f);
        // sourceCanopy (seller canopy that keeps its own image and alpha): smooth dielectric glass, as FAModels CanopyFinish.cs does. The native
        // builder skipped it, so these canopies were built as the entry's metallic 1 / smoothness 0: frosted metal (Osama 21 Dec, J-20).
        if (p.sourceCanopy) { m.SetFloat("_EnableBlendModePreserveSpecularLighting", 1f); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.95f);
            m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", 0f); m.SetFloat("_SmoothnessRemapMin", 0.90f); m.SetFloat("_SmoothnessRemapMax", 0.98f); }
        UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m);
        GlassProgram(m);
        m.name = "FAM_" + m.name; m = Put(m, $"{OUT}/{m.name}.mat"); matCache[ck] = m; return m;   // FAM_: FAModels paint swaps only these
    }
    // See-through materials must use a shader program the game ships (Osama 21 Dec 2026, white and frosted canopies). The game's units bundle has
    // 13 see-through HDRP/Lit programs (listed here without the keywords every one has: _SURFACE_TYPE_TRANSPARENT, _NORMALMAP_TANGENT_SPACE,
    // _ENABLE_FOG_ON_TRANSPARENT); for any other keyword set the game silently draws with the nearest one. All 13 have fog on, so fog stays on.
    static readonly HashSet<string> GlassPrograms = new[] {
        "_DISABLE_SSR_TRANSPARENT _DOUBLESIDED_ON _MASKMAP _MATERIAL_FEATURE_CLEAR_COAT _MATERIAL_FEATURE_IRIDESCENCE _NORMALMAP",
        "_ALPHATEST_ON _DOUBLESIDED_ON _MASKMAP _NORMALMAP", "_ALPHATEST_ON _DISABLE_SSR_TRANSPARENT _MASKMAP _NORMALMAP",
        "_DISABLE_SSR_TRANSPARENT _MASKMAP _NORMALMAP", "_DISABLE_SSR_TRANSPARENT _DOUBLESIDED_ON _MASKMAP", "_DISABLE_SSR_TRANSPARENT _MASKMAP",
        "_DISABLE_SSR_TRANSPARENT _DOUBLESIDED_ON _IRIDESCENCE_THICKNESSMAP _MATERIAL_FEATURE_CLEAR_COAT _MATERIAL_FEATURE_IRIDESCENCE",
        "_DISABLE_SSR_TRANSPARENT _DOUBLESIDED_ON _MATERIAL_FEATURE_IRIDESCENCE", "_DISABLE_SSR_TRANSPARENT _MATERIAL_FEATURE_TRANSMISSION",
        "_DISABLE_SSR_TRANSPARENT _NORMALMAP", "_ALPHATEST_ON _DISABLE_SSR_TRANSPARENT", "_DISABLE_SSR_TRANSPARENT _DOUBLESIDED_ON", "_DISABLE_SSR_TRANSPARENT" }.ToHashSet();
    static string GlassKeywords(Material m) => string.Join(" ", m.shaderKeywords.Where(k => k != "_SURFACE_TYPE_TRANSPARENT" && k != "_NORMALMAP_TANGENT_SPACE" && k != "_ENABLE_FOG_ON_TRANSPARENT").OrderBy(k => k, StringComparer.Ordinal));
    static void GlassProgram(Material m) {
        if (m.GetFloat("_SurfaceType") < 0.5f) return;
        bool Ships() => m.IsKeywordEnabled("_ENABLE_FOG_ON_TRANSPARENT") && GlassPrograms.Contains(GlassKeywords(m));
        if (Ships()) return;
        var was = GlassKeywords(m) + (m.IsKeywordEnabled("_ENABLE_FOG_ON_TRANSPARENT") ? "" : " (fog off)");
        m.SetFloat("_EnableFogOnTransparent", 1f); UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m);
        if (!Ships()) { m.SetFloat("_DoubleSidedEnable", 0f); UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m); }
        if (!Ships()) { m.SetFloat("_AlphaCutoffEnable", 0f); UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m); }   // cut-out on a see-through sheet (Shaanxi SX2220)
        if (Ships()) Debug.Log($"FA glass program {m.name}: {was} -> {GlassKeywords(m)}");
        else Debug.LogError($"FA glass program {m.name}: the game ships no see-through program for: {GlassKeywords(m)}");
    }
    [Serializable] class DonorTex { public string prop, file; }
    [Serializable] class DonorCol { public string prop; public float[] v; }
    [Serializable] class DonorFlt { public string prop; public float v; }
    [Serializable] class DonorSpec { public string name; public DonorTex[] tex; public DonorCol[] col; public DonorFlt[] flt; }
    static string DonorDir => Environment.GetEnvironmentVariable("FA_GLASS_DONORS") ?? "/home/sam/ba-native/glass-donors";
    // The vanilla canopy film (Soap_T thickness map) is made for glass whose texture layout covers 0.05 to 0.12 of the image per metre. Our panes
    // cover up to 0.5 (helicopter windows use a whole sheet), so the film showed as waves (Osama 21 Dec 2026: "Z-20 glass is too wavey", "same on
    // the Z-10 and Z-19"). The layout of each pane is shrunk to the vanilla density, around the spot of the film the vanilla glass uses. Only the
    // film reads it. ownFilm = the model keeps its layout (J-20, J-20S: look approved by Osama).
    static readonly Dictionary<string, Vector3> FilmAt = new() { ["US_F35B_Glass"] = new(.61f, .81f, .054f), ["US_F16_Glass"] = new(.08f, .96f, .045f), ["RU_SU-57glass"] = new(.90f, .21f, .045f),
        ["RU_MI28N_glass"] = new(.82f, .71f, .063f), ["US_AH_64_Glass"] = new(.58f, .73f, .065f), ["US_AH-1W_Glass"] = new(.50f, .70f, .080f), ["RU_MI38TGlass"] = new(.69f, .72f, .053f), ["US_AH_MH6_GLASS"] = new(.82f, .46f, .116f) };
    static void Film(Dictionary<string, MatP> mats, string tex, Color col, Vector3[] pos, int[] idx, Vector2[] uv, Transform holder) {
        if (!mats.TryGetValue($"{tex}|{col.r:F4},{col.g:F4},{col.b:F4},{col.a:F4}", out var p) || string.IsNullOrEmpty(p.donor) || p.ownFilm || !FilmAt.TryGetValue(p.donor, out var at)) return;
        double area = 0, flat = 0; Vector2 mid = Vector2.zero; float scale = holder ? holder.lossyScale.x : 1f;
        for (int i = 0; i + 2 < idx.Length; i += 3) {
            int a = idx[i], b = idx[i + 1], c = idx[i + 2]; var e = uv[b] - uv[a]; var f = uv[c] - uv[a];
            float w = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]).magnitude / 2 * scale * scale; area += w; flat += Mathf.Abs(e.x * f.y - e.y * f.x) / 2; mid += (uv[a] + uv[b] + uv[c]) / 3 * w;
        }
        if (area < 1e-6) return;
        float density = (float)Math.Sqrt(flat / area); if (density < at.z * 1.6f) return;
        mid /= (float)area; float k = at.z / density; for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(at.x, at.y) + (uv[i] - mid) * k;
        Debug.Log($"FA glass film {tex}: {density:0.000} -> {at.z:0.000} of the film image per metre ({p.donor})");
    }
    static string DonorFile(string donor) => Path.Combine(DonorDir, donor.Replace("!", "").Replace(" ", "_") + ".json");
    static Material DonorGlass(string donor, string ck) {
        var f = DonorFile(donor);
        if (!File.Exists(f)) { Debug.LogWarning($"FA glass donor {donor}: no spec {f}, clear glass used"); return null; }
        var d = JsonUtility.FromJson<DonorSpec>(File.ReadAllText(f));
        var m = new Material(Shader.Find("HDRP/Lit")) { name = "FAM_glass_" + donor.Replace("!", "").Replace(" ", "_") };
        foreach (var x in d.flt) if (m.HasProperty(x.prop)) m.SetFloat(x.prop, x.v);
        foreach (var x in d.col) if (m.HasProperty(x.prop) && x.v is { Length: 4 }) m.SetColor(x.prop, new Color(x.v[0], x.v[1], x.v[2], x.v[3]));
        foreach (var x in d.tex) {
            if (!m.HasProperty(x.prop)) continue;
            var dst = $"{OUT}/glassdonor_{x.file}";
            if (!File.Exists(dst) || FileMd5(dst) != FileMd5(Path.Combine(DonorDir, x.file))) { File.Copy(Path.Combine(DonorDir, x.file), dst, true); AssetDatabase.ImportAsset(dst); }
            if (AssetImporter.GetAtPath(dst) is TextureImporter ti && ti.sRGBTexture) { ti.sRGBTexture = false; ti.SaveAndReimport(); }   // thickness map: linear data
            m.SetTexture(x.prop, AssetDatabase.LoadAssetAtPath<Texture2D>(dst));
        }
        UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m);
        GlassProgram(m);
        Debug.Log($"FA glass donor {donor}: {d.flt.Length} floats, {d.col.Length} colours, {d.tex.Length} texture(s), material id {m.GetFloat("_MaterialID")}");
        return Put(m, $"{OUT}/{m.name}.mat");   // one material per donor and set, shared by every canopy that names it
    }
    // .fat: "FAT1", int32 width, height, TextureFormat, mips, linear, data length, mip data (bottom row first, as Unity stores it).
    internal static Texture2D Fat(string dir, string stem) {
        var f = Path.Combine(dir, stem + ".fat"); if (!File.Exists(f)) return null;
        // Asset (= object) name FAM_<texture>.png, the name FAModels gives its own textures: its paint schemes find <texture>@<Scheme> by it.
        // The existing texture is used only when its .fat is the one it was made from (inputs.tsv); a changed .fat is written into it.
        var outp = $"{OUT}/FAM_{stem}.png.asset"; var have = AssetDatabase.LoadAssetAtPath<Texture2D>(outp); var fh = FileMd5(f);
        bool same = inputs.TryGetValue("fat:" + outp, out var was) ? was == fh : Seed;
        inputs["fat:" + outp] = fh;
        if (have && same) return have;
        using var br = new BinaryReader(File.OpenRead(f)); br.ReadBytes(4);
        int w = br.ReadInt32(), h = br.ReadInt32(), fmt = br.ReadInt32(), mips = br.ReadInt32(), lin = br.ReadInt32(), n = br.ReadInt32();
        var t = new Texture2D(w, h, (TextureFormat)fmt, mips, lin != 0) { name = stem };
        t.LoadRawTextureData(br.ReadBytes(n)); t.Apply(false, false);
        return Put(t, outp);
    }
}
}
