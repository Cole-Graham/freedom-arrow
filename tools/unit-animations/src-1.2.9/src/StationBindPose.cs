using System;
using System.Collections.Generic;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Spawn;

namespace FAUnitAnimations;

// FAModels parents model-space vertices with worldPositionStays and caches
// the resulting local transform for later LODs. Bind against the prefab
// pose even when the armory animator is already moving.
internal static class StationBindPose
{
    internal readonly struct Pose
    {
        internal readonly Transform Bone;
        internal readonly Vector3 Position;
        internal readonly Quaternion Rotation;
        internal Pose(Transform bone)
        {
            Bone=bone;
            Position=bone.localPosition;
            Rotation=bone.localRotation;
        }
        internal void Restore()
        {
            if(!Bone)return;
            Bone.localPosition=Position;
            Bone.localRotation=Rotation;
        }
    }

    private sealed class Snapshot
    {
        internal Transform Owner;
        internal readonly Dictionary<int,Pose> Bones=new();
    }
    private static readonly Dictionary<int,Snapshot> Rest=new();
    private static readonly List<int> Dead=new();
    private static int captured;

    internal static void Capture(UnitModelInfo model)
    {
        if(model==null || !model.PrefabRootScript)return;
        var owner=model.PrefabRootScript.transform;
        var id=owner.GetInstanceID();
        if(!Rest.TryGetValue(id,out var row)||row.Owner!=owner)
            Rest[id]=row=new Snapshot{Owner=owner};
        // Some FA launchers use an articulated donor branch that is a sibling
        // of the selected UnitPrefabTurretInfo, including unarmed variants.
        foreach(var t in owner.GetComponentsInChildren<Transform>(true))
        {
            var name=t.name;
            if(name.StartsWith("turret_",StringComparison.OrdinalIgnoreCase)||
               name.StartsWith("weapon_",StringComparison.OrdinalIgnoreCase)||
               name.StartsWith("recoil_",StringComparison.OrdinalIgnoreCase)||
               name.StartsWith("radar",StringComparison.OrdinalIgnoreCase)||
               name.StartsWith("special_radar",StringComparison.OrdinalIgnoreCase)||
               name.StartsWith("bigantenna",StringComparison.OrdinalIgnoreCase))
            {
                int boneId=t.GetInstanceID();
                if(!row.Bones.TryGetValue(boneId,out var existing) || existing.Bone!=t)
                    row.Bones[boneId]=new Pose(t);
            }
        }
        if(++captured%128!=0)return;
        foreach(var item in Rest)if(!item.Value.Owner)Dead.Add(item.Key);
        foreach(var key in Dead)Rest.Remove(key);
        Dead.Clear();
    }

    internal static void Enter(GameObject owner,ref List<Pose> saved)
    {
        if(!owner||!Rest.TryGetValue(owner.transform.GetInstanceID(),out var row)||row.Owner!=owner.transform)return;
        foreach(var rest in row.Bones.Values)
        {
            var t=rest.Bone;
            if(!t || !t.IsChildOf(row.Owner) || ((t.localPosition-rest.Position).sqrMagnitude<1e-12f &&
                Math.Abs(Quaternion.Dot(t.localRotation,rest.Rotation))>0.99999994f))continue;
            (saved??=new List<Pose>()).Add(new Pose(t));
            rest.Restore();
        }
        GunPivot.Tick(true);
        HqTruckPose.TickWheels(true);
        HingeLink.Tick(true);
        HqTransportLink.Tick(true);
    }

    internal static void Exit(List<Pose> saved)
    {
        if(saved!=null)
            foreach(var pose in saved)pose.Restore();
        GunPivot.Tick();
        HqTruckPose.TickWheels(newlyBound:true);
        HingeLink.Tick();
        HqTransportLink.Tick();
        GunPivot.ApplyGroundContacts();
    }
}
