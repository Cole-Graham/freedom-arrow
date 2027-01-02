// A vehicle the vanilla way (Lateralus 30 Dec 2026: "exactly the way its done by Steel Balalaika in vanilla BA"; Osama 31 Dec 2026: "Can we test his unity native method on the Ajax"; Virgil V627, V628).
// Hull and turret are Unity models (FBX) with their own skeleton, skin weights and detail levels. This puts the game's own components on them: they are taken over from a base-game vehicle with their numbers,
// and every link in them is set to OUR object of that name. A link that finds nothing stops the build. Of the base-game vehicle nothing else stays: no body, turret, track, wreck, bone. FANative attaches nothing to it.
// A config unit or turret with "vehicle": "<spec>.json" is built here (spec beside the .fat files). Guide: docs/models/vanilla-unity-package.md.
using System; using System.Collections.Generic; using System.IO; using System.Linq;
using UnityEditor; using UnityEngine;

namespace FANative {
static class BuildVehicle {
    [Serializable] class MatRef { public string slot, tex = "", matflat = "", png = ""; public float smoothness; }   // tex = one of our .fat sheets (the material of today's builder), png = <png>_c/_n/_mask.png in the vehicle's folder
    [Serializable] class Place { public string name; public float[] at; public float yaw; }
    [Serializable] class Gun { public string joint, weapon, shell; }
    [Serializable] class Spec {
        public string folder, fbx, wreck = "", wreckName = ""; public MatRef[] mats; public float lodSize; public float[] lodCenter, heights, wreckHeights;
        public Place[] keep = new Place[0];           // objects of the base-game vehicle that are only a place with a game script or collider (entrance, seats, smoke): moved under our body
        public Place[] turn = new Place[0];           // direction of our own points (exhaust)
        public Gun[] guns = new Gun[0];               // a second weapon on a station that has one in the base game: its own shell point (M1E3: M2 and Javelin)
        public float[] turretBox;                     // a tank with its turret in the same prefab, as the Abrams: collider of the turret, centre and size in the vehicle's metres
        public string wreckSlot = "";                  // and the burnt material of the turret that flies off
        public int arms, wheels; public float maxStroke, wheelSpeed, tracksSpeed;
    }
    const string VERSION = "vehicle-3";
    static string File_(string f) => Path.Combine(BuildRocNative.IN, f);
    static Spec Read(string f) => JsonUtility.FromJson<Spec>(File.ReadAllText(File_(f)));
    internal static IEnumerable<string> Inputs(string spec) {
        yield return VERSION; yield return Md5(File_(spec)); var s = Read(spec);
        foreach (var f in Directory.GetFiles(s.folder, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".fbx") || f.EndsWith(".png")).OrderBy(f => f, StringComparer.Ordinal)) yield return f + "=" + Md5(f);
        foreach (var m in s.mats) if (m.tex != "") foreach (var x in new[] { "", "_n", "_mask" }) yield return m.tex + x + "=" + Md5(File_(Path.GetFileNameWithoutExtension(m.tex) + x + ".fat"));
    }
    static string Md5(string f) { if (!File.Exists(f)) return "-"; using var h = System.Security.Cryptography.MD5.Create(); return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(f))).Replace("-", ""); }
    // The sheet's material is used by hull and turret: a bundle of its own, so that both get the one FANative gives the game's shader (as BuildRocNative.SharedMaterials)
    internal static IEnumerable<(string path, string addr)> Shared(IEnumerable<BuildRocNative.UnitCfg> units) {
        var done = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var u in units.Where(u => u.vehicle != "")) { var s = Read(u.vehicle); foreach (var m in s.mats) if (m.tex != "") done.Add(AssetDatabase.GetAssetPath(Mat(s, m))); }
        foreach (var p in done) yield return (p, "FA/" + BuildRocNative.SET + "/shared/" + Path.GetFileNameWithoutExtension(p).Replace("FAM_", "") + "_mat");
    }

    static readonly Dictionary<string, Material> made = new();
    static Material Mat(Spec s, MatRef r) {
        var key = s.folder + "|" + r.tex + r.png; if (made.TryGetValue(key, out var have)) return have;
        if (r.tex != "") return made[key] = BuildRocNative.Mat(BuildRocNative.IN, r.tex, Color.white, BuildRocNative.ParseMatJson(File.ReadAllText(File_(r.matflat))));
        Texture2D T(string x, bool normal, bool srgb) {
            var p = $"{s.folder}/Textures/{r.png}_{x}.png"; if (!File.Exists(p)) return null; AssetDatabase.ImportAsset(p); var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type || ti.sRGBTexture != (srgb && !normal) || ti.anisoLevel != 4) { ti.textureType = type; if (!normal) ti.sRGBTexture = srgb; ti.anisoLevel = 4; ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        var m = new Material(Shader.Find("HDRP/Lit")) { name = r.png };
        m.SetTexture("_BaseColorMap", T("c", false, true) ?? throw new Exception("no colour sheet " + r.png)); var n = T("n", true, false); if (n) m.SetTexture("_NormalMap", n); var k = T("mask", false, false); if (k) m.SetTexture("_MaskMap", k);
        m.SetFloat("_Metallic", k ? 1f : 0f); m.SetFloat("_Smoothness", k ? 0f : r.smoothness); m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f); m.SetFloat("_DoubleSidedEnable", 1f);
        UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(m);
        return made[key] = BuildRocNative.Put(m, $"{BuildRocNative.OUT}/{m.name}.mat");
    }

    static GameObject Model(string path) {
        AssetDatabase.ImportAsset(path); var mi = AssetImporter.GetAtPath(path) as ModelImporter ?? throw new Exception("not imported as a model: " + path);
        if (mi.animationType != ModelImporterAnimationType.Generic || mi.importNormals != ModelImporterNormals.Import || mi.isReadable || !mi.preserveHierarchy || mi.importTangents != ModelImporterTangents.CalculateMikk || mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard || mi.meshCompression != ModelImporterMeshCompression.Off) {
            mi.animationType = ModelImporterAnimationType.Generic; mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar; mi.optimizeGameObjects = false; mi.importAnimation = false; mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.isReadable = false; mi.preserveHierarchy = true; mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importBlendShapes = false; mi.importCameras = false; mi.importLights = false; mi.importVisibility = false; mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.SaveAndReimport();
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)); PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) { int i = t.name.IndexOf("__", StringComparison.Ordinal); if (i > 0) t.name = t.name[(i + 2)..]; }   // Blender wants every joint name once, the base game has a weapon_0 on each station: STATION__weapon_0
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (Quaternion.Angle(t.localRotation, Quaternion.identity) > .05f || (t.lossyScale - Vector3.one).magnitude > .001f) throw new Exception($"{path}: {t.name} is turned or scaled: {t.localEulerAngles} {t.lossyScale}");
        return go;
    }
    static string PathOf(Transform t, Transform top) { var p = ""; for (; t != null && t != top; t = t.parent) p = t.name + (p == "" ? "" : "/" + p); return p == "" ? "." : p; }
    static string Say(UnityEngine.Object o, Transform top) => o == null ? "EMPTY" : o is GameObject g ? "object " + (g.transform.root == top ? PathOf(g.transform, top) : AssetDatabase.GetAssetPath(g)) : o is Component c ? c.GetType().Name + " " + PathOf(c.transform, top) : AssetDatabase.GetAssetPath(o);
    static bool Script(string prop) => prop is "m_Script" or "m_GameObject" or "m_Father" or "m_CorrespondingSourceObject" or "m_PrefabInstance" or "m_PrefabAsset";
    static bool Kit(string n) => n != "Chassis" && !n.EndsWith("_Track") && n != "Turret" && n != "turret" && n != "Far";

    internal static string Build(string spec, string body, string addr, bool turret) {
        var s = Read(spec); var go = BuildRocNative.Instantiate(body); var top = go.transform; var old = go.GetComponentsInChildren<Transform>(true).Where(t => t != top).ToHashSet(); var given = old.ToList();
        var m = Model($"{s.folder}/Models/{s.fbx}.fbx"); var root = m.GetComponentsInChildren<Transform>(true).Single(t => t.name == "root"); root.SetParent(top, true);
        Transform Ours(string n) { var l = go.GetComponentsInChildren<Transform>(true).Where(t => t.name == n && !old.Contains(t)).ToList(); return l.Count == 1 ? l[0] : l.Count == 0 ? null : throw new Exception($"{addr}: {l.Count} of ours are named {n}"); }
        // the joint of ours that stands for one of the base-game vehicle: same name, and where a name comes twice the one under parents of the same names
        Transform For(Transform t) {
            var l = go.GetComponentsInChildren<Transform>(true).Where(x => x.name == t.name && !old.Contains(x)).ToList(); if (l.Count < 2) return l.FirstOrDefault();
            int Same(Transform x) { int k = 0; for (Transform a = x.parent, b = t.parent; a != null && b != null && a.name == b.name; a = a.parent, b = b.parent) k++; return k; }
            var best = l.Max(Same); l = l.Where(x => Same(x) == best).ToList(); return l.Count == 1 ? l[0] : throw new Exception($"{addr}: {l.Count} of ours could be {PathOf(t, top)}");
        }
        Transform Need(string n) => Ours(n) ?? throw new Exception($"{addr}: our skeleton has no {n}"); Vector3 V(float[] f) => new Vector3(f[0], f[1], f[2]);
        var ourBody = Need("body");
        foreach (var k in s.keep) {
            var t = given.FirstOrDefault(x => x.name == k.name) ?? throw new Exception($"{addr}: {body} has no {k.name}"); var mine = Ours(k.name); if (mine != null && !given.Contains(mine)) UnityEngine.Object.DestroyImmediate(mine.gameObject);
            if (!t.parent || old.Contains(t.parent)) t.SetParent(ourBody, true);     // a child of one that moved before keeps its parent
            t.position = V(k.at); t.rotation = Quaternion.Euler(0, k.yaw, 0); foreach (var c in t.GetComponentsInChildren<Transform>(true)) old.Remove(c);
        }
        foreach (var k in s.turn) Need(k.name).rotation = Quaternion.Euler(0, k.yaw, 0);
        // meshes: Chassis (hull) or Turret on top, everything else of level 0 below it; the lower levels of an armour choice below that choice, so that they go on and off with it
        var levels = new SortedDictionary<int, List<Renderer>>(); var all = new List<Renderer>(); Transform main = null, lodNode = null, tur = null, turLods = null; var kits = new Dictionary<string, Transform>();
        var smr = m.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => (r, f: System.Text.RegularExpressions.Regex.Match(r.name, @"^(?:(.*)_)?LOD(\d)$"))).Select(x => (x.r, n: x.f.Groups[1].Value == "" ? "Far" : x.f.Groups[1].Value, L: x.f.Success ? int.Parse(x.f.Groups[2].Value) : throw new Exception(x.r.name))).OrderBy(x => x.L).ThenBy(x => x.n is "Chassis" or "Turret" ? 0 : 1).ToList();
        foreach (var (r, n, L) in smr) {
            var t = r.transform;
            if (L == 0) { if (main == null) { main = t; t.SetParent(top, false); if (turret && smr.Any(x => x.L > 0)) { lodNode = new GameObject("LODs").transform; lodNode.SetParent(top, false); } else if (!turret) { lodNode = new GameObject("LODs").transform; lodNode.SetParent(main, false); } } else t.SetParent(main, false); t.name = n; if (Kit(n)) kits[n] = t; if (n == "turret") { tur = t; if (smr.Any(x => x.L > 0)) { turLods = new GameObject("LODs_turret").transform; turLods.SetParent(t, false); } } }
            else t.SetParent(Kit(n) ? kits[n] : n == "turret" ? turLods : lodNode, false);
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            r.sharedMaterials = r.sharedMaterials.Select(x => Mat(s, s.mats.FirstOrDefault(y => y.slot == x.name) ?? throw new Exception($"{addr}: no material for slot {x?.name} of {r.name}"))).ToArray();
            r.quality = Kit(n) || n == "Far" ? SkinQuality.Bone1 : SkinQuality.Bone2; r.rootBone = n == "turret" ? Need("turret_0") : ourBody; var b = r.sharedMesh.bounds; r.localBounds = new Bounds(b.center - r.rootBone.position, b.size + Vector3.one * .4f); r.renderingLayerMask = 513; r.skinnedMotionVectors = false;   // as the game's own vehicles: ground decals do not paint them, no second set of points for motion blur
            if (!levels.TryGetValue(L, out var l)) levels[L] = l = new(); l.Add(r); all.Add(r);
            Debug.Log($"FAVEHICLE {addr} mesh {PathOf(t, top)} level {L}: {Enumerable.Range(0, r.sharedMesh.subMeshCount).Sum(i => (long)r.sharedMesh.GetIndexCount(i)) / 3} triangles, {r.sharedMesh.subMeshCount} draw(s), {r.bones.Length} bones, size {b.size}");
        }
        foreach (var k in kits) if (k.Key != "BaseArmor") k.Value.gameObject.SetActive(false);      // the game shows the chosen one
        if (levels.Count != s.heights.Length) throw new Exception($"{addr}: {levels.Count} levels, {s.heights.Length} heights");
        var lg = go.GetComponent<LODGroup>() ?? go.AddComponent<LODGroup>(); lg.SetLODs(levels.Select((l, i) => new LOD(s.heights[i], l.Value.ToArray())).ToArray()); lg.RecalculateBounds(); if (s.lodSize > 0) { lg.localReferencePoint = V(s.lodCenter); lg.size = s.lodSize; }

        // components on the base-game vehicle's top and turret joint
        foreach (var t in old.Where(t => t.name.StartsWith("turret_"))) foreach (var c in t.GetComponents<MonoBehaviour>()) {
            var mine = For(t); if (mine == null && !turret) continue; if (mine == null) throw new Exception($"{addr}: {c.GetType().Name} on {t.name}, which we do not have"); EditorUtility.CopySerialized(c, mine.gameObject.AddComponent(c.GetType()));
        }
        if (s.turretBox is { Length: 6 }) { var q = Need("turret_0"); var c = q.gameObject.AddComponent<BoxCollider>(); c.center = new Vector3(s.turretBox[0], s.turretBox[1], s.turretBox[2]) - q.position; c.size = new Vector3(s.turretBox[3], s.turretBox[4], s.turretBox[5]); }
        foreach (var g in s.guns) {
            var info = Need(g.joint).GetComponents<MonoBehaviour>().Single(c => c.GetType().Name == "UnitPrefabTurretInfo"); var so = new SerializedObject(info); var a = so.FindProperty("Weapons"); a.arraySize++; var e = a.GetArrayElementAtIndex(a.arraySize - 1);
            e.FindPropertyRelative("WeaponTransform").objectReferenceValue = Need(g.joint).GetComponentsInChildren<Transform>(true).Single(t => t.name == g.weapon); e.FindPropertyRelative("ShellSpawn").objectReferenceValue = Need(g.joint).GetComponentsInChildren<Transform>(true).Single(t => t.name == g.shell); so.ApplyModifiedPropertiesWithoutUndo();
        }
        var log = new List<string>();
        foreach (var mb in go.GetComponents<MonoBehaviour>()) {
            var so = new SerializedObject(mb); SerializedProperty P(string p) => so.FindProperty(p) ?? throw new Exception($"{addr}: {mb.GetType().Name} has no {p}");
            void List(SerializedProperty a, IEnumerable<UnityEngine.Object> v) { var l = v.ToList(); a.arraySize = l.Count; for (int i = 0; i < l.Count; i++) a.GetArrayElementAtIndex(i).objectReferenceValue = l[i]; }
            switch (mb.GetType().Name) {
                case "AnimationManager" when !turret:
                    P("_container._settings.WheelSpeed").floatValue = s.wheelSpeed; P("_container._settings.TracksSpeed").floatValue = s.tracksSpeed;
                    foreach (var (side, c) in new[] { ("_left", 'L'), ("_right", 'R') }) List(P("_container._wheels." + side), Enumerable.Range(0, s.wheels).Select(i => (UnityEngine.Object)Need($"{c}R{i:000}")));
                    var el = P("_container._suspension.Elements"); el.arraySize = s.arms * 2;
                    for (int i = 0; i < s.arms * 2; i++) { var e = el.GetArrayElementAtIndex(i); var b = Need($"{(i < s.arms ? 'L' : 'R')}{i % s.arms + 1:000}"); e.FindPropertyRelative("Side").intValue = i < s.arms ? 1 : 2; e.FindPropertyRelative("AxisNumber").intValue = i % s.arms + 1; e.FindPropertyRelative("DefaultPosition").vector3Value = b.localPosition; e.FindPropertyRelative("Bone").objectReferenceValue = b; e.FindPropertyRelative("_maxStroke").floatValue = s.maxStroke; }
                    foreach (var (side, n) in new[] { ("Left", "L_Track"), ("Right", "R_Track") }) P("_container._traks." + side).objectReferenceValue = s.tracksSpeed == 0 ? null : Need(n);     // none when the links are modelled, as on a wheeled vehicle
                    break;
                case "AnimationHub":
                    if (s.wreck == "" && !turret) { P("_deathState").arraySize = 0; log.Add("_deathState: left out, an Armory model does not die"); }
                    foreach (var state in new[] { "_universalState", "_demoState", "_gameState", "_preDeathState", "_deathState" }) {
                        var a = P(state);
                        for (int i = a.arraySize - 1; i >= 0; i--) {
                            var e = a.GetArrayElementAtIndex(i); var type = e.managedReferenceFullTypename.Split('.').Last(); string why = null;
                            Transform Src(string p) => e.FindPropertyRelative(p).objectReferenceValue as Transform;
                            if (type == "MathConnect" && Src("_target") is { } tg && For(tg) == null) why = "no " + tg.name + " on ours";
                            if (type == "AnimatorConnect") why = "no Animator on ours";
                            if (type == "AxisRandom") {
                                var ax = new[] { "_x.Source", "_y.Source", "_z.Source" }.Where(x => Src(x) != null).ToList(); var gone = ax.Where(x => For(Src(x)) == null).ToList();
                                if (gone.Count == ax.Count) why = "none of its joints on ours"; else foreach (var x in gone) { log.Add($"{state}[{i}] {type} {x}: {Src(x).name} is not on ours, axis left out"); e.FindPropertyRelative(x).objectReferenceValue = null; }
                            }
                            if (why != null) { log.Add($"{state}[{i}] {type}: left out, {why}"); a.DeleteArrayElementAtIndex(i); }
                            else if (type == "ModelReplace") e.FindPropertyRelative("_newModel").objectReferenceValue = Wreck(s, addr);
                            else if (type == "TurretFly") { List(e.FindPropertyRelative("DestroyedRenderers"), smr.Where(x => x.n == "turret").Select(x => (UnityEngine.Object)x.r)); e.FindPropertyRelative("DestroyedMaterial").objectReferenceValue = Mat(s, s.mats.Single(x => x.slot == s.wreckSlot)); }
                        }
                    }
                    break;
                case "UnitPrefabRoot": List(P("Renderers"), all); P("Skins.Data").arraySize = 0; break;
            }
            if (so.FindProperty("Data") is { isArray: true } d) d.arraySize = 0;    // paint list of a turret: names the base game's sheets
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        if (go.GetComponent<Animator>() is { } an) UnityEngine.Object.DestroyImmediate(an);

        // every link that still names an object of the base-game vehicle goes to ours of the same name
        foreach (var c in go.GetComponentsInChildren<Component>(true).Where(c => !old.Contains(c.transform) && c is not Transform)) {
            var so = new SerializedObject(c); var it = so.GetIterator();
            while (it.Next(true)) {
                if (it.propertyType != SerializedPropertyType.ObjectReference || Script(it.name)) continue; var v = it.objectReferenceValue; var t = v is GameObject g ? g.transform : v is Component k ? k.transform : null;
                if (t == null || !old.Contains(t)) continue; var mine = For(t) ?? throw new Exception($"{addr}: {c.GetType().Name}.{it.propertyPath} names {PathOf(t, top)}, which we do not have");
                it.objectReferenceValue = v is GameObject ? mine.gameObject : v is Transform ? mine : mine.GetComponent(v.GetType()) ?? throw new Exception($"{addr}: {mine.name} has no {v.GetType().Name}");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (var t in Enumerable.Range(0, top.childCount).Select(i => top.GetChild(i)).Where(old.Contains).ToList()) UnityEngine.Object.DestroyImmediate(t.gameObject);
        UnityEngine.Object.DestroyImmediate(m);
        foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) {
            if (c == null) continue; var it = new SerializedObject(c).GetIterator(); var seen = new HashSet<string>();
            while (it.Next(true)) if (it.propertyType == SerializedPropertyType.ObjectReference && !Script(it.name) && seen.Add(it.propertyPath)) log.Add($"{c.GetType().Name} on {PathOf(c.transform, top)}: {it.propertyPath} -> {Say(it.objectReferenceValue, top)}");
        }
        foreach (var l in log) Debug.Log($"FAVEHICLE {addr} link {l}");
        var path = BuildRocNative.Save(go, addr); Own(path, addr); return path;
    }
    // nothing of another vehicle: what the prefab needs from the project, besides our own files, are the game's scripts
    static void Own(string path, string addr) {
        var other = AssetDatabase.GetDependencies(path, true).Where(p => p != path && !p.StartsWith(BuildRocNative.OUT + "/") && !p.StartsWith("Assets/FAVehicles/") && !p.EndsWith(".cs") && !p.EndsWith(".dll")).ToList();
        foreach (var p in other) Debug.Log($"FAVEHICLE {addr} also needs {p}");
        if (other.Any(p => p.StartsWith("Assets/Rip/"))) throw new Exception($"{addr}: still uses {string.Join(", ", other.Where(p => p.StartsWith("Assets/Rip/")))}");
    }
    static GameObject Wreck(Spec s, string addr) {
        var m = Model($"{s.folder}/Models/{s.wreck}.fbx"); var go = new GameObject(s.wreckName); var l = new SortedDictionary<int, Renderer[]>();
        foreach (var r in m.GetComponentsInChildren<MeshRenderer>(true)) { int L = r.name[^1] - '0'; r.transform.SetParent(go.transform, false); r.transform.localPosition = Vector3.zero; r.sharedMaterials = r.sharedMaterials.Select(x => Mat(s, s.mats.FirstOrDefault(y => y.slot == x.name) ?? throw new Exception($"{addr}: no material for slot {x?.name} of {r.name}"))).ToArray(); r.renderingLayerMask = 513; l[L] = new Renderer[] { r }; }
        UnityEngine.Object.DestroyImmediate(m); if (l.Count != s.wreckHeights.Length) throw new Exception($"{addr}: wreck with {l.Count} levels"); var lg = go.AddComponent<LODGroup>(); lg.SetLODs(l.Select((x, i) => new LOD(s.wreckHeights[i], x.Value)).ToArray()); lg.RecalculateBounds();
        var p = $"{BuildRocNative.OUT}/{s.wreckName}.prefab"; var made = PrefabUtility.SaveAsPrefabAsset(go, p); UnityEngine.Object.DestroyImmediate(go); Own(p, addr); return made;
    }
    // Unity -executeMethod FANative.BuildVehicle.Export: the vehicle as a package that opens in another project (guide, step 10). FA_PACKAGE = the file, FA_VEHICLE = its folder
    public static void Export() {
        var f = Environment.GetEnvironmentVariable("FA_VEHICLE"); var own = AssetDatabase.FindAssets("", new[] { f, BuildRocNative.OUT }).Select(AssetDatabase.GUIDToAssetPath).Where(p => !AssetDatabase.IsValidFolder(p) && !p.EndsWith(".tsv")).Distinct().ToArray();
        AssetDatabase.ExportPackage(own, Environment.GetEnvironmentVariable("FA_PACKAGE"), ExportPackageOptions.Default); foreach (var p in own) Debug.Log("FAVEHICLE package " + p);
    }
}
}
