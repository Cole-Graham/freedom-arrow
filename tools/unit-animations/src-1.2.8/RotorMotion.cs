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
    private sealed class Cabin
    {
        internal Transform Root,Yaw,Pitch;
        internal EntityBinder Binder;
        internal float NextLookup;
        internal WeaponComponent Weapon;
        internal Entity YawEntity;
        internal Quaternion ClosedYaw;
        internal bool Shown;
    }
    private static readonly Dictionary<int,Cabin> Cabins=new();
    private static readonly List<int> GoneCabins=new();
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
    private static AsyncOperationHandle<GameObject> gunLoad;
    private static bool requested,loadError;
    private static Mesh gunMesh;
    private static Material[] gunMaterials;
    private static Vector3 gunPosition,gunScale;
    private static Quaternion gunRotation;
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

    // The Z-11WB payload specifies weapon 2009771 but the stock Ka-226 hull
    // has no mounted gun or gun transform. Add only a rendered gun, leaving
    // the native weapon, target selection and original fixed racks untouched.
    internal static void RegisterCabin(GameObject root)
    {
        if(!root || Cabins.ContainsKey(root.GetInstanceID()))return;
        var body=root.transform.Find("root/body");
        if(!body)body=root.transform;
        var yaw=new GameObject("FA cabin station").transform;
        yaw.SetParent(body,false);
        yaw.localPosition=body.InverseTransformPoint(root.transform.TransformPoint(new Vector3(.88f,1.31f,.35f)));
        yaw.rotation=root.transform.rotation;
        var pitch=new GameObject("FA cabin elevation").transform;
        pitch.SetParent(yaw,false);pitch.localPosition=yaw.InverseTransformVector(root.transform.TransformVector(new Vector3(0,.17f,0)));
        Cabins[root.GetInstanceID()]=new Cabin{Root=root.transform,Yaw=yaw,Pitch=pitch,ClosedYaw=yaw.localRotation};
        if(!requested){
            requested=true;
            gunLoad=Addressables.LoadAssetAsync<GameObject>(new Il2CppSystem.Object(IL2CPP.ManagedStringToIl2Cpp("US_UH-60M/US_UH60M_M240")));
        }
    }

    internal static void UnregisterCabin(GameObject root)
    {
        if(root && Cabins.Remove(root.GetInstanceID(),out var old) && old.Yaw)
            UnityEngine.Object.Destroy(old.Yaw.gameObject);
    }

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

    private static void PrepareGun()
    {
        if(!requested || loadError || gunMesh || !gunLoad.IsDone)return;
        if(gunLoad.Status!=AsyncOperationStatus.Succeeded || !gunLoad.Result){loadError=true;MelonLogger.Warning("FA cabin gun donor unavailable");return;}
        var source=gunLoad.Result.transform;
        try{
            var pivot=source.Find("root/body/turret_1/weapon_0");
            var barrel=pivot?pivot.Find("m240_vech/M240C_box"):null;
            var mesh=barrel?barrel.GetComponent<MeshFilter>()?.sharedMesh:null;
            var renderer=barrel?barrel.GetComponent<MeshRenderer>():null;
            if(!mesh || !renderer)throw new InvalidOperationException("missing starboard gun mesh");
            // Despite the object name M240C_box, this rigid mesh contains the
            // full 1.18 m receiver and barrel. The separate skin contains the mounts.
            gunPosition=source.InverseTransformPoint(barrel.position)-source.InverseTransformPoint(pivot.position);
            gunRotation=Quaternion.Inverse(source.rotation)*barrel.rotation;
            var local=source.worldToLocalMatrix*barrel.localToWorldMatrix;
            gunScale=local.lossyScale;
            gunMaterials=renderer.sharedMaterials.ToArray();gunMesh=mesh;
        }catch(Exception e){loadError=true;MelonLogger.Warning("FA cabin gun: "+e.Message);}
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

    internal static void ApplyCabinPose(Transform yaw,Transform pitch,Quaternion closedYaw,float azimuth,float elevation)
    {
        // The imported starboard gun points along +X. Rotate about the 
        // vertical hull axis, then about the local +Z transverse axis.
        yaw.localRotation=closedYaw*Quaternion.AngleAxis(azimuth,Vector3.up);
        pitch.localRotation=Quaternion.AngleAxis(elevation,Vector3.forward);
    }

    private static bool TryCabinEntity(Cabin c,out Entity entity)=>TryBattleEntity(c.Root,ref c.Binder,out entity);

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

    private static void UpdateCabins()
    {
        if(Cabins.Count==0)return;
        PrepareGun();
        GoneCabins.Clear();
        foreach(var pair in Cabins){
            var c=pair.Value;
            if(!c.Root||!c.Pitch){GoneCabins.Add(pair.Key);continue;}
            if(!c.Shown && gunMesh){
                var visual=new GameObject("FA cabin gun");visual.transform.SetParent(c.Pitch,false);
                visual.layer=c.Root.gameObject.layer;
                visual.transform.localPosition=gunPosition;visual.transform.localRotation=gunRotation;
                visual.transform.localScale=gunScale;
                visual.AddComponent<MeshFilter>().sharedMesh=gunMesh;
                visual.AddComponent<MeshRenderer>().sharedMaterials=gunMaterials;c.Shown=true;
            }
            if(!c.Root.gameObject.activeInHierarchy)continue;
            if(LodGate.Far(c.Root))continue;   // 1.3.0: detail level 2 every 4th frame, 3+ not at all
            if(c.Weapon==null && Time.unscaledTime>=c.NextLookup){
                c.NextLookup=Time.unscaledTime+1;
                try{
                    if(!TryCabinEntity(c,out var entity))continue;
                    var weapons=ReadComponent<UnitBattleInfoSetComponent>(entity);
                    if(weapons==null)continue;
                    foreach(var entry in weapons.Weapons.ToArray()){
                        var w=entry.Weapon;
                        if(w?.WeaponInfo?.Id!=2009771)continue;
                        if(w.TurretParrent.IsAlive && w.TurretParrent.Has<TurretComponent>()){
                            c.YawEntity=w.TurretParrent;c.Weapon=w;
                        }
                        break;
                    }
                }catch(Exception error){MelonLogger.Warning("FA cabin pose lookup: "+error.Message);c.NextLookup=Time.unscaledTime+10f;}
            }
            if(c.Weapon!=null){
                // TurretComponent is an IL2CPP value type; keep the entity
                // handle and obtain its current value for every displayed pose.
                var turret=ReadComponent<TurretComponent>(c.YawEntity);
                if(turret==null){c.Weapon=null;continue;}
                float a=turret.CurrentHorizontalAngle-turret.IdleAngle;
                float e=c.Weapon.CurrentVerticalAngle-c.Weapon.IdleAngle;
                ApplyCabinPose(c.Yaw,c.Pitch,c.ClosedYaw,a,e);
            }
        }
        foreach(var id in GoneCabins)Cabins.Remove(id);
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
        // 1.3.0: twin cabin doors are no longer animated (UpdateTwins removed); door guns still aim.
        UpdateCabins();
    }
}

