// The Armory model of a vehicle with a rig of its own (BuildVehicle.cs: hull and turret are complete Unity prefabs, no FAM_holder). Osama 31 Dec 2026 18:17: "I only care about battle and armory"; Virgil V856, 1 Jan 2027.
// Battle and Armory prefab are made on the same skeleton and call their parts the same, so nothing is made, moved or taken away here: in the menu each part of the model the game has made gets the mesh, the sheets and the
// joint order of the part of that name in <address>_armory. A turret is a file of its own that the game adds later, or changes with a loadout; its main part carries the name of its prefab, so it is found on the model.
// All parts of a prefab or none: when one has no partner or a joint is missing, the battle model stays and the log says why. A model with FAM_holder never comes here (QueueArmory). In a match nothing runs: the list is filled in the menu only.
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace FANative;

public partial class Mod
{
    static readonly List<GameObject> rigs = new();          // models on the stage
    static readonly HashSet<int> rigDone = new();           // model or turret part that has its answer
    static bool rigOff; static float rigAt; static int rigActs, rigWarn;

    static void ClearRigs() { rigs.Clear(); rigDone.Clear(); }
    static void SwapRigs()
    {
        float now = Time.realtimeSinceStartup; if (now < rigAt) return; rigAt = now + .1f;
        for (int i = rigs.Count - 1; i >= 0; i--)
        {
            var root = rigs[i]; if (root == null || !InMenu) { rigs.RemoveAt(i); continue; }
            var n = root.name; Rig(root, root, n.EndsWith("(Clone)") ? n[..^7] : n);
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name.StartsWith("FA_")) Rig(root, r.gameObject, r.name);
        }
    }
    static void Rig(GameObject root, GameObject part, string name)
    {
        int id = part.GetInstanceID(); if (rigDone.Contains(id) || !armory.TryGetValue(name, out var a)) return;
        if (!trimLooked) try { LookTrim(); } catch (Exception ex) { trimOff = true; log.Error($"FANATIVE Armory memory turned off: {ex.Message}"); }
        if (!armoryLoads.TryGetValue(a, out var h)) armoryLoads[a] = h = Addressables.LoadAssetAsync<GameObject>(a);
        armoryUsed.Remove(a); armoryUsed.Add(a); if (!h.IsDone) return;
        rigDone.Add(id);
        var plan = new List<(SkinnedMeshRenderer to, SkinnedMeshRenderer from, Transform[] joints)>();
        var why = h.Status != AsyncOperationStatus.Succeeded || h.Result == null ? "did not load" : Partners(root, h.Result, plan);
        if (why != null) { if (++rigWarn <= 10) log.Warning($"FANATIVE Armory own rig: {a}: {why}; battle model kept"); return; }
        var was = plan.Select(p => (p.to, mesh: p.to.sharedMesh, mats: p.to.sharedMaterials, joints: p.to.bones, box: p.to.localBounds, q: p.to.quality)).ToArray(); int mats = 0;
        lit ??= Shader.Find("HDRP/Lit");
        try
        {
            foreach (var (to, from, joints) in plan)
            {
                foreach (var m in from.sharedMaterials)
                {
                    if (m == null || !litDone.Add(m.GetInstanceID())) continue;
                    if (!armoryMats.TryGetValue(a, out var ids)) armoryMats[a] = ids = new(); ids.Add(m.GetInstanceID());
                    BindLit(m); mats++;
                }
                to.sharedMesh = from.sharedMesh; to.bones = new Il2CppReferenceArray<Transform>(joints); to.sharedMaterials = from.sharedMaterials; to.localBounds = from.localBounds; to.quality = from.quality;
            }
        }
        catch { foreach (var w in was) { w.to.sharedMesh = w.mesh; w.to.bones = w.joints; w.to.sharedMaterials = w.mats; w.to.localBounds = w.box; w.to.quality = w.q; } throw; }
        armoryShown.Add((root, a)); if (hasPaint?.Invoke(null, new object[] { root }) is true) painted.Add(a); trimAt = Time.realtimeSinceStartup + 1f;
        if (++rigActs <= 5) log.Msg($"FANATIVE Armory own rig: {name} -> {a}: {plan.Count} part(s) ({string.Join(", ", plan.Select(p => p.to.name))}) with the Armory mesh and sheets, {mats} material(s) put on HDRP/Lit");
    }
    // Which part of the model takes which part of the Armory prefab, with its joints; the answer is null, or what is missing.
    static string Partners(GameObject root, GameObject fine, List<(SkinnedMeshRenderer to, SkinnedMeshRenderer from, Transform[] joints)> plan)
    {
        var ours = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToArray(); ILookup<string, Transform> all = null;
        foreach (var from in fine.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var l = ours.Where(r => r.name == from.name).ToArray(); if (l.Length != 1) return $"{l.Length} parts named {from.name} on the battle model";
            var have = new Dictionary<string, Transform>(); foreach (var b in l[0].bones) if (b != null) have[b.name] = b;      // its own joints first: a turret file brings a second "body"
            var src = from.bones; var joints = new Transform[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                if (src[i] == null) return $"{from.name} has an empty joint";
                var n = src[i].name; if (have.TryGetValue(n, out joints[i])) continue;
                all ??= root.GetComponentsInChildren<Transform>(true).ToLookup(t => t.name); var c = all[n].ToArray(); if (c.Length != 1) return $"{from.name}: {c.Length} joints named {n}";
                joints[i] = c[0];
            }
            plan.Add((l[0], from, joints));
        }
        return plan.Count > 0 ? null : "no parts";
    }
}
