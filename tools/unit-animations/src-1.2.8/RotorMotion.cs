using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Il2CppBrokenArrow.Client.Ecs.Selection;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppDefaultEcs;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Runtime;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace FAUnitAnimations;

internal static class RotorMotion
{
    private sealed class Rotor
    {
        internal Transform Root, Source, Target;
        internal Quaternion Rest, VisualRest;
        internal Vector3 SourceAxis, Axis;
        internal float VisualSpeed;
        internal EntityBinder Binder;
        internal bool Battle;
        internal float NextLookup;
    }
    private static readonly Dictionary<(int,string),Rotor> Rotors=new();
    private static readonly List<(int,string)> Gone=new();
    private sealed class DoorJoint
    {
        internal Transform Source,Target;
        internal Quaternion SourceRest,TargetRest,SourceBasis,TargetBasis;
    }
    private sealed class TwinDoor
    {
        internal GameObject Root;
        internal DoorJoint Yaw,Pitch;
    }
    private static readonly Dictionary<int,TwinDoor> Twins=new();
    private static readonly List<int> GoneTwins=new();
    private static class Getter<T>
    {
        internal static readonly (IntPtr Method,IntPtr Entry) Binding=BindGetter<T>();
    }

    private static bool Vector(string text,out Vector3 result)
    {
        result=Vector3.zero;
        var xyz=text.Split(',');
        if(xyz.Length!=3)return false;
        for(int i=0;i<3;i++){
            if(!float.TryParse(xyz[i],NumberStyles.Float,CultureInfo.InvariantCulture,out var f)||!float.IsFinite(f))return false;
            result[i]=f;
        }
        return true;
    }

    internal static Transform Source(Transform root,string tag)
    {
        var fields=tag.Split('|');
        return root && fields.Length==5 && fields[0]=="FAR" ? root.Find(fields[1]):null;
    }

    internal static bool TryResolve(Transform root,string tag,out Transform result)
    {
        result=null;
        if(!root)return false;
        var key=(root.GetInstanceID(),tag);
        if(Rotors.TryGetValue(key,out var found) && found.Root && found.Source && found.Target){
            result=found.Target;return true;
        }
        var fields=tag.Split('|');
        if(fields.Length!=5 || fields[0]!="FAR" || !Vector(fields[2],out var pivot) || !Vector(fields[3],out var axis))return false;
        var source=root.Find(fields[1]);
        float speed = fields[4] switch { "visual-main" => 335f, "visual-tail" => 755f, _ => 0f };
        if(axis.sqrMagnitude<.01f || (speed == 0 && (!source || !source.parent)))return false;
        var parent=root.Find("root/body");
        if(!parent)parent=root;
        if (!source) source=parent;
        var target=new GameObject("FA rotor "+fields[1].Split('/')[^1]).transform;
        target.SetParent(parent,false);
        target.localPosition=parent.InverseTransformPoint(root.TransformPoint(pivot));
        Rotors[key]=new Rotor{ Root=root,Source=source, Target=target, Rest=source.localRotation,
            VisualRest=target.localRotation, Axis=parent.InverseTransformDirection(root.TransformDirection(axis.normalized)),
            VisualSpeed=speed,
            SourceAxis=speed!=0 ? Vector3.zero : source.parent.InverseTransformDirection(root.TransformDirection(fields[4]=="X"?Vector3.right:Vector3.up)) };
        result=target;
        return true;
    }

    // 1.3.1 (Lateralus 19 Dec 2026 22:2x, "Close these"): the Z-11WB cabin gun is gone. It was a gun mesh made at runtime from the UH-60's
    // M240 and aimed by script every frame: not a turret of the model, so not one of the three temporary script animations. The weapon
    // itself is the game's and still fires; a visible gun needs a native model with a native turret.
    private static DoorJoint Door(Transform root,Transform source,Transform target)
    {
        return new DoorJoint{Source=source,Target=target,SourceRest=source.localRotation,TargetRest=target.localRotation,
            SourceBasis=Quaternion.Inverse(root.rotation)*source.parent.rotation,
            TargetBasis=Quaternion.Inverse(root.rotation)*target.parent.rotation};
    }

    // Some UH-60 configurations contain two complete door-gun meshes but
    // register only one actual weapon station. Mirror that station's relative
    // motion only onto the otherwise undriven, opposite visual mount.
    internal static void RegisterTwinDoor(GameObject root,Transform sourceYaw,Transform sourcePitch,Transform passiveYaw,Transform passivePitch)
    {
        if(!root || !sourceYaw || !sourcePitch || !passiveYaw || !passivePitch || sourceYaw==passiveYaw || sourcePitch==passivePitch)return;
        int key=root.GetInstanceID();
        if(Twins.TryGetValue(key,out var old) && old.Root==root && old.Yaw.Source==sourceYaw &&
           old.Pitch.Source==sourcePitch && old.Yaw.Target==passiveYaw && old.Pitch.Target==passivePitch)return;
        RemoveTwinDoor(root);
        Twins[key]=new TwinDoor{Root=root,Yaw=Door(root.transform,sourceYaw,passiveYaw),Pitch=Door(root.transform,sourcePitch,passivePitch)};
    }
    internal static void RemoveTwinDoor(GameObject root)
    {
        if(!root || !Twins.Remove(root.GetInstanceID(),out var old))return;
        if(old.Yaw.Target)old.Yaw.Target.localRotation=old.Yaw.TargetRest;
        if(old.Pitch.Target)old.Pitch.Target.localRotation=old.Pitch.TargetRest;
    }
    private static void Mirror(DoorJoint joint)
    {
        var local=joint.Source.localRotation*Quaternion.Inverse(joint.SourceRest);
        var body=joint.SourceBasis*local*Quaternion.Inverse(joint.SourceBasis);
        var reflected=new Quaternion(body.x,-body.y,-body.z,body.w);
        joint.Target.localRotation=Quaternion.Inverse(joint.TargetBasis)*reflected*joint.TargetBasis*joint.TargetRest;
    }
    private static void UpdateTwins()
    {
        GoneTwins.Clear();
        foreach(var pair in Twins){
            var t=pair.Value;
            if(!t.Root || !t.Yaw.Source || !t.Yaw.Target || !t.Pitch.Source || !t.Pitch.Target){GoneTwins.Add(pair.Key);continue;}
            if(t.Root.activeInHierarchy){Mirror(t.Yaw);Mirror(t.Pitch);}
        }
        foreach(int key in GoneTwins)Twins.Remove(key);
    }

    private static unsafe (IntPtr Method,IntPtr Entry) BindGetter<T>()
    {
        var entityType=Il2CppSystem.Type.internal_from_handle(IL2CPP.il2cpp_class_get_type(Il2CppClassPointerStore<Entity>.NativeClassPtr));
        var type=Il2CppSystem.Type.internal_from_handle(IL2CPP.il2cpp_class_get_type(Il2CppClassPointerStore<T>.NativeClassPtr));
        var method=entityType.GetMethods().First(m=>m.Name==nameof(Entity.Get) && m.IsGenericMethodDefinition &&
            m.ReturnType.IsByRef && m.GetParameters().Length==0);
        var closed=method.MakeGenericMethod(new[]{type});
        var pointer=IL2CPP.il2cpp_method_get_from_reflection(closed.Pointer);
        if(pointer!=IntPtr.Zero){
            var binding=UnityVersionHandler.Wrap((Il2CppMethodInfo*)pointer);
            if(binding.IsInflated && binding.MethodPointer!=IntPtr.Zero)return (pointer,binding.MethodPointer);
        }
        throw new MissingMethodException("Entity.Get<"+typeof(T).Name+">");
    }

    // The default generated interop accessor boxes by-reference component
    // returns. Read the validated closed getter from the current ECS store.
    internal static unsafe T ReadComponent<T>(Entity entity) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        if(!entity.IsAlive || !entity.Has<T>())return null;
        var (method,entry)=Getter<T>.Binding;
        var get=(delegate* unmanaged[Cdecl]<Entity*,IntPtr,IntPtr>)entry;
        var address=get(&entity,method);
        return address==IntPtr.Zero?null:IL2CPP.PointerToValueGeneric<T>(address,isFieldPointer:true,valueTypeWouldBeBoxed:true);
    }

    private static bool TryBattleEntity(Transform root,ref EntityBinder binder,out Entity entity)
    {
        entity=default;
        if(binder && binder.TryGetEntity(out entity) && entity.IsAlive && entity.Has<UnitBattleInfoSetComponent>())return true;
        foreach(var candidate in root.GetComponentsInChildren<EntityBinder>(true)){
            if(!candidate || !candidate.TryGetEntity(out entity) || !entity.IsAlive || !entity.Has<UnitBattleInfoSetComponent>())continue;
            binder=candidate;
            return true;
        }
        binder=root.GetComponentInParent<EntityBinder>();
        return binder && binder.TryGetEntity(out entity) && entity.IsAlive && entity.Has<UnitBattleInfoSetComponent>();
    }

    // FA (Osama 3 Dec: "Take off the helicopters spinning in armory"): a visual rotor turns only on a battle unit.
    // Arsenal and Armory models have no battle entity, so their blades stay at rest. Checked once a second until found.
    private static bool InBattle(Rotor r)
    {
        if(r.Battle || Time.unscaledTime<r.NextLookup)return r.Battle;
        r.NextLookup=Time.unscaledTime+1f;
        try{r.Battle=TryBattleEntity(r.Root,ref r.Binder,out _);}
        catch(Exception error){MelonLogger.Warning("FA rotor battle lookup: "+error.Message);r.NextLookup=Time.unscaledTime+10f;}
        return r.Battle;
    }

    // A second LOD can be built while a rotor is turning. FAModels needs
    // the original mesh frame while it parents the new blade geometry.
    internal static void EnterBindPose(GameObject owner,ref List<StationBindPose.Pose> saved)
    {
        if (!owner) return;
        foreach (var rotor in Rotors.Values)
        {
            if (rotor.Root != owner.transform || !rotor.Target || rotor.VisualSpeed == 0) continue;
            (saved ??= new List<StationBindPose.Pose>()).Add(new StationBindPose.Pose(rotor.Target));
            rotor.Target.localRotation=rotor.VisualRest;
        }
    }

    internal static void Tick()
    {
        Gone.Clear();
        foreach(var kv in Rotors){
            var r=kv.Value;
            if(!r.Root||!r.Source||!r.Target){if(r.Target)UnityEngine.Object.Destroy(r.Target.gameObject);Gone.Add(kv.Key);continue;}
            if(!r.Root.gameObject.activeInHierarchy)continue;
            if(LodGate.Far(r.Root))continue;   // 1.3.0: detail level 2 every 4th frame, 3+ not at all
            if (r.VisualSpeed != 0)
            {
                if(!InBattle(r)){r.Target.localRotation=r.VisualRest;continue;}
                float phase=(float)((Time.timeAsDouble*r.VisualSpeed)%360d);
                r.Target.localRotation=Quaternion.AngleAxis(phase,r.Axis)*r.VisualRest;
                continue;
            }
            var q=r.Source.localRotation*Quaternion.Inverse(r.Rest);
            float angle=2f*Mathf.Rad2Deg*Mathf.Atan2(Vector3.Dot(new Vector3(q.x,q.y,q.z),r.SourceAxis),q.w);
            r.Target.localRotation=Quaternion.AngleAxis(angle,r.Axis)*r.VisualRest;
        }
        foreach(var key in Gone)Rotors.Remove(key);
        // 1.3.0: twin cabin doors are no longer animated (UpdateTwins removed). 1.3.1: no cabin gun (UpdateCabins removed).
    }
}

