using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(FAUnitAnimations.PivotDriver), "FA Unit Animation Pivots", "1.2.10", "FA animation project")]

namespace FAUnitAnimations;

public sealed class PivotDriver : MelonMod
{
    private sealed class Pivot
    {
        internal readonly Transform Source, Target;
        internal readonly Vector3 Offset;
        internal DoorMotion Door;
        internal Pivot(Transform source, Transform target, Vector3 offset)
        {
            Source = source;
            Target = target;
            Offset = offset;
        }
    }
    private static readonly List<Pivot> Active = new();
    private static readonly Dictionary<(int, string), Pivot> Known = new();
    private const string RigMarker = "FA animated overlay";
    private sealed class Preview
    {
        internal GameObject Owner;
        internal float Started;
        internal readonly Dictionary<int, (Animator Animator, AnimatorCullingMode Mode)> Saved = new();
    }
    private static readonly Dictionary<int,Preview> Previews = new();
    private static PropertyInfo EntryFile;
    private static MethodInfo FindBone;

    public override void OnInitializeMelon()
    {
        MelonLogger.Msg("FA_PIVOTS_FAST 1.2.10: pivots grouped by unit; a unit on detail level 3+ (far) is skipped, others written every frame as in 1.2.8 (OnLateUpdate); FA_PIVOTS_PERF every 60 s; first error turns it off");
        var mod = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("FAModels.Mod", false)).FirstOrDefault(t => t != null);
        var find = mod?.GetMethod("Find", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
            null, new[] { typeof(Transform), typeof(string) }, null);
        if(find?.ReturnType!=typeof(Transform))find=null;
        bool complete=BuilderHooks.Patch(HarmonyInstance,"calibrated bone lookup",find,
            prefix:new HarmonyMethod(typeof(PivotDriver),nameof(Resolve)));
        FindBone=find;
        var apply=mod?.GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)
            .FirstOrDefault(m=>m.Name=="Apply" && m.ReturnType==typeof(bool) && m.GetParameters() is var p &&
                p.Length>=4 && p[0].ParameterType==typeof(GameObject) && p[3].ParameterType==typeof(bool));
        EntryFile=apply?.GetParameters()[1].ParameterType.GetProperty("file");
        complete &= NativeStationVisuals.Install(HarmonyInstance,mod,apply,EntryFile,find);
        if(find!=null)NativeStationResolver.Changed+=AttachAssembledStations;
        complete &= BuilderHooks.Patch(HarmonyInstance,"overlay bind pose and renderer calibration",EntryFile==null?null:apply,
            prefix:new HarmonyMethod(typeof(PivotDriver),nameof(BeforeApply)),
            postfix:new HarmonyMethod(typeof(PivotDriver),nameof(AfterApply)),
            finalizer:new HarmonyMethod(typeof(PivotDriver),nameof(FinishApply)));
        complete &= BuilderHooks.Install(HarmonyInstance,new HarmonyMethod(typeof(PivotDriver),nameof(AfterAnimationInit)),mod);
        // Off from 0.9.11-dev.29 (Lateralus 5 Dec 23:0x: vanilla guns fire in random directions, SEAD missiles fly sideways and
        // die without an explosion; removing this DLL fixed it). Both are new in 1.2.8 and are the only hooks here on code that every
        // unit shares: ZzcShotVisuals patches VfxHandler.Play/PlayWithLocalPoint and leaves _parentLocalOffset set on pooled effects,
        // which the game never clears; SamFieldVisual prefixes SpawnMissile, which takes the 0x60-byte ShellSpawnData by value.
        // Cost: ZZC-07 flash at the vanilla point; HQ-11/HQ-16 banks launch at the native angle.
        if(complete)LoggerInstance.Msg("FA_ANIMATION_PIVOTS_READY");
        else LoggerInstance.Warning("FA_ANIMATION_PIVOTS_PARTIAL: see individual missing hooks above.");
    }

    private static void BeforeApply(GameObject __0,object __1,ref List<StationBindPose.Pose> __state)
    {
        if(EntryFile.GetValue(__1) is string file && file.Contains("_faa_",StringComparison.Ordinal))
        {
            StationBindPose.Enter(__0,ref __state);
            RotorMotion.EnterBindPose(__0,ref __state);
        }
    }

    private static void FinishApply(List<StationBindPose.Pose> __state) => StationBindPose.Exit(__state);

    // The stock preview drives the demo pose and owns the orbit camera. Its skinned
    // renderers may be hidden by FAModels while our rigid renderers are still visible.
    private static void AfterApply(GameObject __0, object __1, bool __3, bool __result)
    {
        if (!__result || !__0 || EntryFile.GetValue(__1) is not string file) return;
        bool isOverlay=file.Contains("_faa_", StringComparison.Ordinal);
        if(isOverlay)BallisticDisplay.Register(__0.transform,file);
        if(isOverlay && file.StartsWith("m_hq11_",StringComparison.Ordinal))GunPivot.RefreshHq11(__0.transform);
        if(isOverlay && file.StartsWith("m_fk2000s_",StringComparison.Ordinal))FkCarriage.FitLugs(__0.transform);
        if(isOverlay && !__0.transform.Find(RigMarker))
            new GameObject(RigMarker).transform.SetParent(__0.transform, false);
        if(!__3)return;
        if (isOverlay && file.StartsWith("m_z11wb",StringComparison.OrdinalIgnoreCase))
            RotorMotion.RegisterCabin(__0);
        else
            RotorMotion.UnregisterCabin(__0);
        if(!isOverlay)return;
        if (Previews.TryGetValue(__0.GetInstanceID(), out var preview) && preview.Owner == __0)
            KeepPreviewAnimating(preview);
    }

    private static void AfterAnimationInit(UnitModelInfo __0, bool __1, bool __2)
    {
        if (__0 == null || !__0.PrefabRootScript) return;
        var root = __0.PrefabRootScript.gameObject;
        var key = root.GetInstanceID();
        if (!__1 || __2)
        {
            if (Previews.Remove(key, out var previous))
                foreach (var value in previous.Saved.Values)
                    if (value.Animator) value.Animator.cullingMode = value.Mode;
            return;
        }
        if (!Previews.TryGetValue(key, out var preview) || preview.Owner != root)
            Previews[key] = preview = new Preview { Owner = root, Started=Time.time };
        if (root.transform.Find(RigMarker)) KeepPreviewAnimating(preview);
    }

    private static void KeepPreviewAnimating(Preview preview)
    {
        foreach (var animator in preview.Owner.GetComponentsInChildren<Animator>(true))
        {
            if (!animator || !animator.runtimeAnimatorController) continue;
            preview.Saved.TryAdd(animator.GetInstanceID(), (animator, animator.cullingMode));
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    internal static float LauncherDemoElevation(Transform root)
    {
        if(!Previews.TryGetValue(root.gameObject.GetInstanceID(),out var preview) || preview.Owner.transform!=root)
            return 0;
        return 7f*(1f-Mathf.Cos(.72f*(Time.time-preview.Started)));
    }

    internal static bool IsArmory(Transform root) =>
        Previews.TryGetValue(root.gameObject.GetInstanceID(),out var preview) && preview.Owner==root.gameObject;

    // FAModels may finish a first LOD before UnitBuilder adds the selected turret.
    // Reattach the already-rendered pieces as soon as the final station set exists.
    private static void AttachAssembledStations(GameObject owner)
    {
        if (!owner || !owner.transform.Find(RigMarker)) return;
        List<StationBindPose.Pose> poses=null;
        StationBindPose.Enter(owner,ref poses);
        try{
            GunPivot.RefreshSelection(owner);
            AttachAtRest(owner);
        }finally{StationBindPose.Exit(poses);}
    }

    private static void AttachAtRest(GameObject owner)
    {
        var root=owner.transform;
        var visited=new HashSet<int>();
        foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var holder=renderer.transform.parent;
            if(!holder || !visited.Add(holder.GetInstanceID()))continue;
            var name=holder.name;
            if(!name.StartsWith("FAM_",StringComparison.Ordinal))continue;
            var tag=name.Substring(4);
            if(tag.EndsWith("_L1",StringComparison.Ordinal) || tag.EndsWith("_L2",StringComparison.Ordinal))
                tag=tag.Substring(0,tag.Length-3);
            bool calibrated=tag.StartsWith("FAG|",StringComparison.Ordinal) || tag.StartsWith("FAO|",StringComparison.Ordinal) ||
                            tag.StartsWith("FAH|",StringComparison.Ordinal) || tag.StartsWith("FAV|",StringComparison.Ordinal) ||
                            tag.StartsWith("FAW|",StringComparison.Ordinal) || tag.StartsWith("FAround|",StringComparison.Ordinal);
            bool native=tag.StartsWith("turret_",StringComparison.Ordinal) || tag.StartsWith("weapon_",StringComparison.Ordinal) || tag.StartsWith("recoil_",StringComparison.Ordinal);
            if(!(calibrated || native))continue;
            var target=(Transform)FindBone.Invoke(null,new object[]{root,tag});
            if(target && holder.parent!=target)holder.SetParent(target,true);
        }
    }

    private static bool Resolve(Transform __0, string __1, ref Transform __result)
    {
        if(__1?.StartsWith("FAround|",StringComparison.Ordinal)==true){
            __result=BallisticDisplay.Round(__0,__1);return false;
        }
        if(__1?.StartsWith("FAT|",StringComparison.Ordinal)==true){
            PgzTracks.Bind(__0,__1,out __result);
            return false;
        }
        if (__1?.StartsWith("FAW|", StringComparison.Ordinal) == true)
        {
            HqTruckPose.TryWheel(__0,__1,out __result);
            return false;
        }
        if (__1?.StartsWith("FAV|", StringComparison.Ordinal) == true)
        {
            HqTransportLink.TryResolve(__0,__1,out __result);
            return false;
        }
        if (__1?.StartsWith("FAH|", StringComparison.Ordinal) == true)
        {
            HingeLink.TryResolve(__0, __1, out __result);
            return false;
        }
        if (__1?.StartsWith("FAR|", StringComparison.Ordinal) == true ||
            __1?.StartsWith("FAE|", StringComparison.Ordinal) == true)
        {
            RotorMotion.TryResolve(__0, __1, out __result);
            return false;
        }
        if (__1?.StartsWith("FAG|", StringComparison.Ordinal) == true)
        {
            GunPivot.TryResolve(__0, __1, out __result);
            return false;
        }
        if (__1 == null || !__1.StartsWith("FAA|", StringComparison.Ordinal)) return true;
        __result = null;
        if (!__0) return false;
        var key = (__0.GetInstanceID(), __1);
        if (Known.TryGetValue(key, out var cached) && cached.Target && cached.Source)
        {
            __result = cached.Target;
            return false;
        }
        var fields = __1.Split('|');
        if (fields.Length < 3 || fields.Length > 4) return false;
        var source = __0.Find(fields[1]);
        if (!source || !source.parent) return false;
        var values = fields[2].Split(',');
        if (values.Length != 3 ||
            !Read(values[0], out var x) || !Read(values[1], out var y) || !Read(values[2], out var z)) return false;

        var target = new GameObject("FA animation pivot " + source.name).transform;
        target.SetParent(source.parent, false);
        target.localPosition = source.parent.InverseTransformPoint(__0.TransformPoint(new Vector3(x,y,z)));
        target.localRotation = source.localRotation;
        target.localScale = source.localScale;
        var pivot = new Pivot(source, target, target.localPosition - source.localPosition);
        if (fields.Length == 4) pivot.Door = new DoorMotion(__0, source, target, fields[3]);
        Known[key] = pivot;
        Active.Add(pivot);
        AddToUnit(__0, pivot);
        __result = target;
        return false;
    }

    private static bool Read(string value, out float number) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && float.IsFinite(number);

    // 1.2.10 (Lateralus 18 Dec "go", China FPS): pivots are grouped by unit. A pivot drives the same bone for all of the unit's detail
    // levels 0-2 (AttachNative puts the L0, L1 and L2 copies of a part on one bone), so it is needed whenever the unit is on one of those
    // levels. Each frame reads the unit's detail level once (BaLodGroup._currentLodLevel): on level 3 and beyond (our single-piece far level,
    // or vanilla's last level) no part on a pivot is drawn and the unit's pivots are skipped; otherwise every pivot is written as in 1.2.8.
    // 1.2.9 checked one renderer per pivot: about 0.6 ms for 1,300 pivots, and it froze the L1/L2 copies of animated parts while the L0
    // copy was hidden (mid distance). Units without a BaLodGroup are always written.
    private sealed class Unit
    {
        internal Transform Root; internal Il2CppBrokenArrow.Lods.BaLodGroup Lod; internal bool LodSearched; internal readonly List<Pivot> Pivots = new();
    }
    private static readonly Dictionary<int, Unit> Units = new();
    private static readonly List<Unit> UnitList = new();
    private static void AddToUnit(Transform root, Pivot p)
    {
        int id = root.GetInstanceID();
        if (!Units.TryGetValue(id, out var u)) { u = new Unit { Root = root }; Units[id] = u; UnitList.Add(u); }
        u.Pivots.Add(p);
    }
    static bool fastOff; static double perfMs; static int perfFrames, perfLogs; static long perfPivots, perfWritten, perfUnits, perfFar; static float perfAt;
    private static void WriteAll(Pivot p)
    {
        p.Target.localPosition = p.Source.localPosition + p.Offset;
        p.Target.localRotation = p.Door?.Rotation() ?? p.Source.localRotation;
        p.Target.localScale = p.Source.localScale;
    }

    public override void OnLateUpdate()
    {
        PgzTracks.Tick();
        HqTruckPose.TickWheels();
        NativeStationResolver.RefreshPending();
        GunPivot.Tick();
        BallisticDisplay.Tick();
        HingeLink.Tick();
        HqTransportLink.Tick();
        RotorMotion.Tick();
        if (Previews.Count != 0 && Time.frameCount % 120 == 0)
            foreach (var key in Previews.Where(pair => !pair.Value.Owner).Select(pair => pair.Key).ToArray())
                Previews.Remove(key);
        bool removed = false;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); int written = 0, far = 0; int frame = Time.frameCount;
        if (fastOff)
        {
            for (int i = Active.Count - 1; i >= 0; --i)
            {
                var p = Active[i];
                if (!p.Source || !p.Target) { if (p.Target) UnityEngine.Object.Destroy(p.Target.gameObject); Active.RemoveAt(i); removed = true; continue; }
                if (!p.Target.gameObject.activeInHierarchy) continue;
                WriteAll(p); written++;
            }
        }
        else
        {
            for (int ui = UnitList.Count - 1; ui >= 0; --ui)
            {
                var u = UnitList[ui];
                try
                {
                    // destroyed check: once every 30 frames per unit (staggered), and at once after an error
                    if ((frame + ui) % 30 == 0 || u.Pivots.Count == 0)
                    {
                        for (int i = u.Pivots.Count - 1; i >= 0; --i)
                        {
                            var p = u.Pivots[i];
                            if (!p.Source || !p.Target) { if (p.Target) UnityEngine.Object.Destroy(p.Target.gameObject); u.Pivots.RemoveAt(i); Active.Remove(p); removed = true; }
                        }
                        if (u.Pivots.Count == 0 || !u.Root) { UnitList.RemoveAt(ui); Units.Remove(Units.FirstOrDefault(kv => kv.Value == u).Key); continue; }
                    }
                    if (!u.LodSearched)
                    {
                        u.LodSearched = true;
                        u.Lod = u.Root.GetComponentInParent<Il2CppBrokenArrow.Lods.BaLodGroup>(true) ?? u.Root.GetComponentInChildren<Il2CppBrokenArrow.Lods.BaLodGroup>(true);
                    }
                    if (u.Lod != null && (int)u.Lod._currentLodLevel >= 3) { far++; continue; }
                    foreach (var p in u.Pivots) { WriteAll(p); written++; }
                }
                catch (Exception ex)
                {
                    // a part destroyed between checks: drop the unit's dead pivots now, keep the others
                    bool dead = false;
                    for (int i = u.Pivots.Count - 1; i >= 0; --i)
                    {
                        var p = u.Pivots[i];
                        if (!p.Source || !p.Target) { if (p.Target) UnityEngine.Object.Destroy(p.Target.gameObject); u.Pivots.RemoveAt(i); Active.Remove(p); removed = dead = true; }
                    }
                    if (!dead) { fastOff = true; MelonLogger.Error("FA_PIVOTS_FAST first error, back to writing every pivot every frame (1.2.8 loop): " + ex); break; }
                }
            }
        }
        long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
        perfMs += (t1 - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; perfFrames++; perfPivots += Active.Count; perfWritten += written; perfUnits += UnitList.Count; perfFar += far;
        if (Time.realtimeSinceStartup >= perfAt)
        {
            if (perfFrames > 0 && perfPivots > 0 && perfLogs++ < 30)
                MelonLogger.Msg($"FA_PIVOTS_PERF 60 s: {perfPivots / perfFrames} pivots on {perfUnits / perfFrames} units ({(double)perfFar / perfFrames:F1} units on the far level), {(double)perfWritten / perfFrames:F1} pivots written per frame, {perfMs / perfFrames:F3} ms per frame{(fastOff ? " (fast path off)" : "")}");
            perfAt = Time.realtimeSinceStartup + 60f; perfMs = 0; perfFrames = 0; perfPivots = 0; perfWritten = 0; perfUnits = 0; perfFar = 0;
        }
        GunPivot.ApplyGroundContacts();
        if (removed)
            foreach (var key in Known.Where(pair => !pair.Value.Target || !pair.Value.Source)
                                     .Select(pair => pair.Key).ToArray()) Known.Remove(key);
    }
}
