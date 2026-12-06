using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(FAUnitAnimations.PivotDriver), "FA Unit Animation Pivots", "1.2.9", "FA animation project")]

namespace FAUnitAnimations;

public sealed class PivotDriver : MelonMod
{
    private sealed class Pivot
    {
        internal readonly Transform Root, Source, Target;
        internal readonly (int,string) Key;
        internal readonly Vector3 Offset;
        internal DoorMotion Door;
        internal Pivot((int,string) key,Transform root, Transform source, Transform target, Vector3 offset)
        {
            Key=key;
            Root = root;
            Source = source;
            Target = target;
            Offset = offset;
        }
    }
    private static readonly List<Pivot> Active = new();
    private static readonly Dictionary<(int, string), Pivot> Known = new();
    private const string RigMarker = "FA animated overlay";
    // Find is shared by every FAM. It runs inside Apply, then again when a
    // streamed LOD or a late station arrives on an already accepted root.
    private static readonly Dictionary<int,(Transform Owner,string File)> Overlays = new();
    private sealed class ApplyState
    {
        internal GameObject Owner;
        internal string Previous;
        internal bool Overlay, Accepted;
        internal List<StationBindPose.Pose> Poses;
    }
    internal static bool IsOverlayFile(string file) =>
        !string.IsNullOrEmpty(file) && System.IO.Path.GetFileName(file).Contains("_faa_",StringComparison.OrdinalIgnoreCase);
    internal static bool Owns(Transform root) =>
        root && Overlays.TryGetValue(root.GetInstanceID(),out var entry) && entry.Owner==root;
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
            prefix:new HarmonyMethod(typeof(PivotDriver),nameof(BeforeApply)){priority=HarmonyLib.Priority.First},
            postfix:new HarmonyMethod(typeof(PivotDriver),nameof(AfterApply)),
            finalizer:new HarmonyMethod(typeof(PivotDriver),nameof(FinishApply)));
        complete &= BuilderHooks.Install(HarmonyInstance,new HarmonyMethod(typeof(PivotDriver),nameof(AfterAnimationInit)),mod);
        complete &= ZzcShotVisuals.Install(HarmonyInstance);

        if(complete)LoggerInstance.Msg("FA_ANIMATION_PIVOTS_READY");
        else LoggerInstance.Warning("FA_ANIMATION_PIVOTS_PARTIAL: see individual missing hooks above.");
    }

    private static void BeforeApply(GameObject __0,object __1,ref ApplyState __state)
    {
        if(H.OverlayApply.Off)return;
        try{
            BeforeApplyCore(__0,__1,ref __state);
            if(__state!=null)H.OverlayApply.Acted("apply "+(EntryFile.GetValue(__1) as string)+" overlay="+__state.Overlay);
        }catch(Exception error){__state=null;H.OverlayApply.Fail(error);}
    }

    private static void BeforeApplyCore(GameObject __0,object __1,ref ApplyState __state)
    {
        if(!__0 || __1==null)return;
        int id=__0.transform.GetInstanceID();
        string file=EntryFile.GetValue(__1) as string;
        bool overlay=IsOverlayFile(file);
        string previous=Overlays.TryGetValue(id,out var old) && old.Owner==__0.transform ? old.File:null;
        if(!overlay && previous==null)return;
        __state=new ApplyState{Owner=__0,Previous=previous,Overlay=overlay};
        if(!overlay){Overlays.Remove(id);return;}
        Overlays[id]=(__0.transform,file);
        StationBindPose.Enter(__0,ref __state.Poses);
        RotorMotion.EnterBindPose(__0,ref __state.Poses);
    }

    private static void FinishApply(ApplyState __state)
    {
        if(__state==null)return;
        try{FinishApplyCore(__state);}catch(Exception error){H.OverlayApply.Fail(error);}
    }

    private static void FinishApplyCore(ApplyState __state)
    {
        if(__state==null)return;
        var owner=__state.Owner;
        if(owner && !__state.Accepted)
        {
            int id=owner.transform.GetInstanceID();
            if(__state.Previous==null)Overlays.Remove(id);
            else Overlays[id]=(owner.transform,__state.Previous);
            NativeStationVisuals.Select(owner,__state.Previous);
            if(__state.Previous!=null)NativeStationVisuals.Refresh(owner);
        }
        if(__state.Overlay)StationBindPose.Exit(__state.Poses);
    }

    private static void RestorePreview(Preview preview)
    {
        foreach(var saved in preview.Saved.Values)
            if(saved.Animator)saved.Animator.cullingMode=saved.Mode;
        preview.Saved.Clear();
    }

    // The stock preview drives the demo pose and owns the orbit camera. Its skinned
    // renderers may be hidden by FAModels while our rigid renderers are still visible.
    private static void AfterApply(GameObject __0, object __1, bool __3, bool __result,ApplyState __state)
    {
        if(__state==null || H.OverlayApply.Off)return;
        try{AfterApplyCore(__0,__1,__3,__result,__state);}catch(Exception error){H.OverlayApply.Fail(error);}
    }

    private static void AfterApplyCore(GameObject __0, object __1, bool __3, bool __result,ApplyState __state)
    {
        if (!__result || !__0 || __state==null) return;
        __state.Accepted=true;
        if(!__state.Overlay)
        {
            var marker=__0.transform.Find(RigMarker);
            if(marker){marker.name="FA retired overlay";UnityEngine.Object.Destroy(marker.gameObject);}
            if(Previews.TryGetValue(__0.GetInstanceID(),out var old) && old.Owner==__0)RestorePreview(old);
            RotorMotion.UnregisterCabin(__0);
            return;
        }
        var file=(string)EntryFile.GetValue(__1);
        BallisticDisplay.Register(__0.transform,file);
        if(file.StartsWith("m_hq11_",StringComparison.Ordinal))GunPivot.RefreshHq11(__0.transform);
        if(file.StartsWith("m_fk2000s_",StringComparison.Ordinal))FkCarriage.FitLugs(__0.transform);
        if(!__0.transform.Find(RigMarker))
            new GameObject(RigMarker).transform.SetParent(__0.transform, false);
        if(!__3)return;
        if (file.StartsWith("m_z11wb",StringComparison.OrdinalIgnoreCase))
            RotorMotion.RegisterCabin(__0);
        else
            RotorMotion.UnregisterCabin(__0);
        if (Previews.TryGetValue(__0.GetInstanceID(), out var preview) && preview.Owner == __0)
            KeepPreviewAnimating(preview);
    }

    private static void AfterAnimationInit(UnitModelInfo __0, bool __1, bool __2)
    {
        if(H.AnimInit.Off)return;
        try{
            AfterAnimationInitCore(__0,__1,__2);
            if(__0!=null && __0.PrefabRootScript && Owns(__0.PrefabRootScript.transform))
                H.AnimInit.Acted("animated model init "+__0.PrefabRootScript.name+" armory="+__1);
        }catch(Exception error){H.AnimInit.Fail(error);}
    }

    private static void AfterAnimationInitCore(UnitModelInfo __0, bool __1, bool __2)
    {
        if (__0 == null || !__0.PrefabRootScript) return;
        var root = __0.PrefabRootScript.gameObject;
        var key = root.GetInstanceID();
        if (!__1 || __2)
        {
            if (Previews.Remove(key, out var previous))RestorePreview(previous);
            return;
        }
        if (!Previews.TryGetValue(key, out var preview) || preview.Owner != root)
            Previews[key] = preview = new Preview { Owner = root, Started=Time.time };
        if (Owns(root.transform)) KeepPreviewAnimating(preview);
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
        if (!owner || !Owns(owner.transform) || !owner.transform.Find(RigMarker)) return;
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
            if(target && target.IsChildOf(root) && holder.parent!=target)holder.SetParent(target,true);
        }
    }

    private static bool Resolve(Transform __0, string __1, ref Transform __result)
    {
        if(H.BoneLookup.Off)return true;
        try{
            bool original=ResolveCore(__0,__1,ref __result);
            if(!original)H.BoneLookup.Acted("bone "+__1+" -> "+(__result?__result.name:"null"));
            return original;
        }catch(Exception error){H.BoneLookup.Fail(error);return true;}
    }

    private static bool ResolveCore(Transform __0, string __1, ref Transform __result)
    {
        if(__1==null || !__1.StartsWith("FA",StringComparison.Ordinal) || !Owns(__0))return true;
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
        var fields = __1.Split('|');
        if (fields.Length < 3 || fields.Length > 4 || fields[1].Length==0 || fields[1][0]=='/' ||
            (fields.Length==4 && fields[3] is not ("X-65" or "Y-85" or "Y+85"))) return false;
        var source = __0.Find(fields[1]);
        if (!source || !source.parent || !source.IsChildOf(__0)) return false;
        if (Known.TryGetValue(key, out var cached) && cached.Root==__0 && cached.Target &&
            cached.Source==source && cached.Target.parent==source.parent)
        {
            __result = cached.Target;
            return false;
        }
        var values = fields[2].Split(',');
        if (values.Length != 3 ||
            !Read(values[0], out var x) || !Read(values[1], out var y) || !Read(values[2], out var z)) return false;

        var target = new GameObject("FA animation pivot " + source.name).transform;
        target.SetParent(source.parent, false);
        target.localPosition = source.parent.InverseTransformPoint(__0.TransformPoint(new Vector3(x,y,z)));
        target.localRotation = source.localRotation;
        target.localScale = source.localScale;
        var pivot = new Pivot(key,__0, source, target, target.localPosition - source.localPosition);
        if (fields.Length == 4) pivot.Door = new DoorMotion(__0, source, target, fields[3]);
        Known[key] = pivot;
        Active.Add(pivot);
        __result = target;
        return false;
    }

    private static bool Read(string value, out float number) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && float.IsFinite(number);

    public override void OnDeinitializeMelon() => FA129.ScopedFlash.Clear();

    public override void OnLateUpdate()
    {
        FA129.ScopedFlash.Update();
        PgzTracks.Tick();
        HqTruckPose.TickWheels();
        NativeStationResolver.RefreshPending();
        GunPivot.Tick();
        BallisticDisplay.Tick();
        HingeLink.Tick();
        HqTransportLink.Tick();
        RotorMotion.Tick();
        if (Overlays.Count != 0 && Time.frameCount % 120 == 0)
            foreach(var key in Overlays.Where(pair=>!pair.Value.Owner).Select(pair=>pair.Key).ToArray())
                Overlays.Remove(key);
        if (Previews.Count != 0 && Time.frameCount % 120 == 0)
            foreach (var key in Previews.Where(pair => !pair.Value.Owner).Select(pair => pair.Key).ToArray())
                Previews.Remove(key);
        for (int i = Active.Count - 1; i >= 0; --i)
        {
            var p = Active[i];
            if (!p.Source || !p.Target || !Owns(p.Root) || p.Target.parent!=p.Source.parent || !p.Source.IsChildOf(p.Root) ||
                !Known.TryGetValue(p.Key,out var current) || current!=p)
            {
                if (p.Target) UnityEngine.Object.Destroy(p.Target.gameObject);
                Active.RemoveAt(i);
                if(Known.TryGetValue(p.Key,out var cached) && cached==p)Known.Remove(p.Key);
                continue;
            }
            if (!p.Target.gameObject.activeInHierarchy) continue;
            p.Target.localPosition = p.Source.localPosition + p.Offset;
            p.Target.localRotation = p.Door?.Rotation() ?? p.Source.localRotation;
            p.Target.localScale = p.Source.localScale;
        }
        GunPivot.ApplyGroundContacts();
    }
}
