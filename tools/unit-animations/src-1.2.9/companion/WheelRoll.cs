using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FA099bAnimationFix;

// Center and radius are measured on the final visible model in unit-root space.
// Each rolling group owns only its replacement renderer. Native animation and game entities remain independent.
internal sealed class WheelRoll
{
    private readonly Transform root, visual, donor;
    private readonly Vector3 center, donorInRoot, axleInDonor;
    private readonly float radius;
    private Vector3 previousHub, previousForward, previousUp;
    private double phase;
    private bool initialized;
    private static readonly Dictionary<(int,string),WheelRoll> Wheels = new();
    private static readonly List<(int,string)> Expired = new();

    private WheelRoll(Transform root, Transform donor, Vector3 center, float radius)
    {
        this.root = root;
        this.donor = donor;
        this.center = center;
        this.radius = radius;
        if (donor)
        {
            donorInRoot = root.InverseTransformPoint(donor.position);
            // A donor can already have rolled when FAModels streams a second LOD.
            // Its physical axle is unchanged by roll. Use its parent frame for the initial steering angle.
            Transform axleFrame = donor.parent;
            Vector3 right = axleFrame ? axleFrame.right : root.right;
            // Donors use different rest bases. A sideways/vertical reference cannot describe steering.
            if (Mathf.Abs(Vector3.Dot(right,root.right)) < 0.75f) right = root.right;
            if (Vector3.Dot(right,root.right)<0) right=-right;
            axleInDonor = donor.InverseTransformDirection(right);
        }
        visual = new GameObject("FA rolling wheel " + (donor ? donor.name : "axle")).transform;
        visual.SetParent(root, false);
        visual.localPosition = center;
        visual.localRotation = Quaternion.identity;
    }

    private static Transform Source(Transform root,string path)
    {
        if (path=="-") return null;
        var source=root.Find(path);
        if (source || path.Contains("/")) return source;
        foreach(var child in root.GetComponentsInChildren<Transform>(true))
            if(child.name==path) return child;
        return null;
    }

    private static bool Read(string value,out float number) =>
        float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out number) && float.IsFinite(number);

    public static bool Resolve(Transform __0,string __1,ref Transform __result)
    {
        if (__1==null || !__1.StartsWith("FAWR|",StringComparison.Ordinal)) return true;
        __result=null;
        if (!__0) return false;
        var key=(__0.GetInstanceID(),__1);
        if (!Wheels.TryGetValue(key,out var wheel) || !wheel.visual || wheel.root!=__0)
        {
            var fields=__1.Split('|');
            if(fields.Length!=4 || !Read(fields[3],out float radius) || radius<=0) return false;
            var xyz=fields[2].Split(',');
            if(xyz.Length!=3 || !Read(xyz[0],out var x) || !Read(xyz[1],out var y) || !Read(xyz[2],out var z)) return false;
            wheel=new WheelRoll(__0,Source(__0,fields[1]),new Vector3(x,y,z),radius);
            Wheels[key]=wheel;
        }
        __result=wheel.visual;
        return false;
    }

    private void Tick()
    {
        if (!root.gameObject.activeInHierarchy) {initialized=false;return;}
        // Only suspension travel is borrowed. A donor with a different wheelbase must never move this axle fore/aft.
        float suspension = donor ? root.InverseTransformPoint(donor.position).y-donorInRoot.y : 0;
        visual.localPosition=center+Vector3.up*suspension;
        Vector3 up=root.up;
        Vector3 axle=donor ? donor.TransformDirection(axleInDonor) : root.right;
        Vector3 forward=Vector3.Cross(axle,up).normalized;
        if(forward.sqrMagnitude<.5f) forward=root.forward;
        Vector3 hub=root.TransformPoint(center);
        Vector3 delta=hub-previousHub;
        float worldRadius=root.TransformVector(Vector3.up*radius).magnitude;
        if(initialized && worldRadius>0 && delta.sqrMagnitude>0)
        {
            Vector3 normal=(up+previousUp).normalized;
            Vector3 rollingDirection=Vector3.ProjectOnPlane(forward+previousForward,normal).normalized;
            // Ignore a placement reset or teleport; scale the threshold with elapsed simulation time.
            float maxStep=Mathf.Max(3,160*Time.deltaTime);
            if(delta.sqrMagnitude<=maxStep*maxStep)
                phase=(phase+Vector3.Dot(delta,rollingDirection)/worldRadius*Mathf.Rad2Deg)%360.0;
        }
        previousHub=hub; previousForward=forward; previousUp=up; initialized=true;
        visual.rotation=Quaternion.LookRotation(forward,up)*Quaternion.AngleAxis((float)phase,Vector3.right);
    }

    internal static void UpdateAll()
    {
        Expired.Clear();
        foreach(var entry in Wheels)
        {
            if(entry.Value.root && entry.Value.visual) entry.Value.Tick();
            else Expired.Add(entry.Key);
        }
        foreach(var key in Expired) Wheels.Remove(key);
    }
}
