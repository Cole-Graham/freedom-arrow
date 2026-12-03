using Il2CppBrokenArrow.Client.Ecs.Selection;
using Il2CppBrokenArrow.Shared.Ecs.Components.Movement;
using Il2CppDefaultEcs;
using UnityEngine;

namespace FAUnitAnimations;

// A model-authored hinge on the chassis, independent of the targeting turret.
internal sealed class HqTransportMount
{
    private readonly Transform root,hull;
    private readonly float sourceElevation;
    private readonly bool separateTruckBed;
    private readonly Vector3 yawSeat,pitchSeat,axle,seatCalibration;
    private readonly Quaternion yawBind,pitchBind;
    private EntityBinder binder;
    private Entity owner;
    private float nextLookup,lastTime,openness=1f;
    private bool initialized,wasPreview;
    internal const float FullTravelSeconds=2f;

    internal HqTransportMount(Transform root,Transform yaw,Transform pitch,float elevation,float lift,Transform chassis=null)
    {
        this.root=root;
        separateTruckBed=chassis;
        hull=chassis?chassis:root.Find("root/body");
        if(!hull)hull=root;
        sourceElevation=elevation;
        seatCalibration=hull.InverseTransformVector(root.TransformVector(Vector3.up*lift));
        yawSeat=hull.InverseTransformPoint(yaw.position);
        pitchSeat=hull.InverseTransformPoint(pitch.position);
        yawBind=Quaternion.Inverse(hull.rotation)*yaw.rotation;
        pitchBind=Quaternion.Inverse(hull.rotation)*pitch.rotation;
        axle=hull.InverseTransformDirection(root.right);
    }

    private bool TryOwner(float now,out Entity unit)
    {
        unit=default;
        if(binder && binder.TryGetEntity(out unit) && unit.IsAlive)return true;
        var original=NativeStationResolver.BinderFor(root);
        if(original && original.TryGetEntity(out unit) && unit.IsAlive){
            binder=original;return true;
        }
        if(now<nextLookup)return false;
        nextLookup=now+.25f;
        foreach(var candidate in root.GetComponentsInChildren<EntityBinder>(true)){
            if(!candidate || !candidate.TryGetEntity(out unit) || !unit.IsAlive)continue;
            binder=candidate;return true;
        }
        return false;
    }

    internal void Apply(Transform yaw,Transform pitch,bool binding,float now)
    {
        // The same calibrated seat carries the fixed eye and the rotating
        // axle at every angle. Binding still uses the authored coordinates.
        var offset=binding?Vector3.zero:seatCalibration;
        yaw.SetPositionAndRotation(hull.TransformPoint(yawSeat+(separateTruckBed?Vector3.zero:offset)),hull.rotation*yawBind);
        var rotation=pitchBind;
        if(!binding){
            float elevation=90f;
            if(TryOwner(now,out var unit)){
                float target=unit.Has<MovingComponent>()?0f:1f;
                if(!initialized || !owner.Equals(unit)){
                    openness=wasPreview?1f:target;
                    wasPreview=false;
                    initialized=true;
                    lastTime=now;
                    owner=unit;
                }
                float elapsed=Mathf.Max(0f,now-lastTime);
                openness=Mathf.MoveTowards(openness,target,elapsed/FullTravelSeconds);
                lastTime=now;
                elevation=90f*Mathf.SmoothStep(0f,1f,openness);
            }else if(PivotDriver.IsArmory(root)){
                wasPreview=true;
                openness=1f;initialized=false;
            }else if(initialized){
                // The model stays visible while a pooled entity is being
                // rebound. Hold its last position until the new owner exists.
                lastTime=now;
                elevation=90f*Mathf.SmoothStep(0f,1f,openness);
            }
            rotation=Quaternion.AngleAxis(sourceElevation-elevation,axle)*pitchBind;
        }
        pitch.SetPositionAndRotation(hull.TransformPoint(pitchSeat+offset),hull.rotation*rotation);
    }
}
