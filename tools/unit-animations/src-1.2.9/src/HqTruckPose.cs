using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FAUnitAnimations;

// An articulated donor powers the wheels and local trunnion on two rigid truck models.
// Coordinates and orientations below are in the model root, so trailer swing does
// not displace wheels, deck, ram feet or either end of the trunnion.
internal sealed class HqTruckPose
{
    private readonly Transform root;
    private readonly Vector3 seat, hinge;
    private readonly float lift;
    private readonly Quaternion yawBind, pitchBind;
    private readonly float elevation;
    private Transform donor;
    private Quaternion donorRest;
    private Vector3 donorAxle;

    internal HqTruckPose(Transform root,Transform yaw,Transform pitch,Transform native,float sourceElevation,float lift)
    {
        this.root=root; elevation=sourceElevation; this.lift=lift;
        seat=root.InverseTransformPoint(yaw.position);
        hinge=root.InverseTransformPoint(pitch.position);
        yawBind=Quaternion.Inverse(root.rotation)*yaw.rotation;
        pitchBind=Quaternion.Inverse(root.rotation)*pitch.rotation;
        Capture(native);
    }

    private void Capture(Transform native)
    {
        donor=native;
        donorRest=native.localRotation;
        donorAxle=native.InverseTransformDirection(root.right);
    }

    private static float Twist(Quaternion q,Vector3 axis) =>
        Mathf.DeltaAngle(0,2*Mathf.Rad2Deg*Mathf.Atan2(Vector3.Dot(new Vector3(q.x,q.y,q.z),axis),q.w));

    internal void Apply(Transform yaw,Transform pitch,Transform native,bool binding)
    {
        if(native!=donor)Capture(native);
        float swing=binding?0:Twist(Quaternion.Inverse(donorRest)*native.localRotation,donorAxle);
        swing=Mathf.Clamp(swing,elevation-90,elevation);
        yaw.SetPositionAndRotation(root.TransformPoint(seat),root.rotation*yawBind);
        pitch.SetPositionAndRotation(root.TransformPoint(hinge+(binding?Vector3.zero:Vector3.up*lift)),root.rotation*Quaternion.AngleAxis(swing,Vector3.right)*pitchBind);
    }

    private sealed class Wheel
    {
        internal Transform Hub,Steering,Roll,Visual;
        internal Vector3 SteerAxis,RollAxis;
        internal bool Saddle;
        internal int ScanAt;
        internal Quaternion SteerBind,RollBind;
    }
    private static readonly Dictionary<(int,string),Wheel> Wheels=new();
    private static readonly List<(int,string)> Expired=new();

    internal static bool TryWheel(Transform root,string tag,out Transform result)
    {
        result=null;
        if(!root)return false;
        var key=(root.GetInstanceID(),tag);
        if(Wheels.TryGetValue(key,out var cached) && cached.Hub==root && cached.Visual && cached.Visual.IsChildOf(root) &&
           (cached.Saddle || (cached.Roll && cached.Roll.IsChildOf(root)))){result=cached.Visual;return true;}
        if(tag=="FAW|saddle"){
            result=new GameObject("FA truck saddle").transform;
            result.SetParent(root,false);
            Wheels[key]=new Wheel{Hub=root,Visual=result,Saddle=true};
            return true;
        }
        var parts=tag.Split('|');
        if(parts.Length!=3 || parts[0]!="FAW")return false;
        var native=root.Find(parts[1]);
        if(!native || !native.parent)return false;
        var xyz=parts[2].Split(',');
        var center=Vector3.zero;
        if(xyz.Length!=3)return false;
        for(int i=0;i<3;i++){
            if(!float.TryParse(xyz[i],NumberStyles.Float,CultureInfo.InvariantCulture,out var v)||!float.IsFinite(v))return false;
            center[i]=v;
        }
        var steering=native.parent;
        result=new GameObject("FA truck wheel "+native.name).transform;
        result.SetParent(root,false);
        result.localPosition=center;
        Wheels[key]=new Wheel{Hub=root,Visual=result,Roll=native,Steering=steering,
            SteerBind=steering.localRotation,RollBind=native.localRotation,
            SteerAxis=steering.InverseTransformDirection(root.up),RollAxis=native.InverseTransformDirection(root.right)};
        return true;
    }

    internal static void TickWheels(bool binding=false,bool newlyBound=false)
    {
        Expired.Clear();
        foreach(var entry in Wheels){
            var w=entry.Value;
            if(!w.Hub || !w.Visual || (!w.Saddle && (!w.Roll || !w.Steering))){Expired.Add(entry.Key);continue;}
            if(!w.Hub.gameObject.activeInHierarchy)continue;
            if(w.Saddle){
                w.Visual.localPosition=binding?Vector3.zero:Vector3.up*TruckSaddleMesh.Lift;
                if(!binding && (newlyBound || Time.frameCount>=w.ScanAt)){
                    TruckSaddleMesh.Fit(w.Visual); w.ScanAt=Time.frameCount+20;
                }
                continue;
            }
            float steer=binding?0:Twist(Quaternion.Inverse(w.SteerBind)*w.Steering.localRotation,w.SteerAxis);
            float roll=binding?0:Twist(Quaternion.Inverse(w.RollBind)*w.Roll.localRotation,w.RollAxis);
            w.Visual.localRotation=Quaternion.AngleAxis(steer,Vector3.up)*Quaternion.AngleAxis(roll,Vector3.right);
        }
        foreach(var key in Expired)Wheels.Remove(key);
    }
}
