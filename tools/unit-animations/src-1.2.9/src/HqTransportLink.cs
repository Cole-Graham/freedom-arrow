using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FAUnitAnimations;

internal static class HqTransportLink
{
    private sealed class Link
    {
        internal Transform Frame, Pitch, Shaft, Visual;
        internal Vector3 Foot, Head, HeadInPitch, Axis;
        internal Quaternion ShaftFrame;
        internal float BaseReach, RodReach;
        internal bool Rod, Whole;
    }

    private static readonly Dictionary<(int,string),Link> Links = new();
    private static readonly List<(int,string)> Expired = new();

    private static bool Number(string s,out float v) =>
        float.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out v) && float.IsFinite(v);

    private static bool Point(string s,out Vector3 v)
    {
        v=Vector3.zero;
        var xyz=s.Split(',');
        if(xyz.Length!=3 || !Number(xyz[0],out var x) || !Number(xyz[1],out var y) || !Number(xyz[2],out var z))return false;
        v=new Vector3(x,y,z);
        return true;
    }

    internal static bool TryResolve(Transform root,string tag,out Transform visual)
    {
        visual=null;
        if(!root)return false;
        var key=(root.GetInstanceID(),tag);
        if(Links.TryGetValue(key,out var known) && known.Frame && known.Pitch && known.Visual &&
           known.Frame.IsChildOf(root) && known.Pitch.IsChildOf(root) && known.Visual.IsChildOf(root)){
            visual=known.Visual;
            return true;
        }
        var p=tag.Split('|');
        if(p.Length!=5 || p[0]!="FAV" || (p[4]!="base" && p[4]!="rod" && p[4]!="whole"))return false;
        var geometry=p[3].Split('/');
        if(geometry.Length!=3 || !Point(geometry[0],out var a) || !Point(geometry[1],out var b))return false;
        var lengths=geometry[2].Split(',');
        if(lengths.Length!=2 || !Number(lengths[0],out var baseReach) || !Number(lengths[1],out var rodReach) ||
           baseReach<=0f || rodReach<=0f)return false;
        string station="FAG|"+p[1]+"|"+p[2]+"|";
        if(!GunPivot.TryResolve(root,station+"turret_0",out var frame) ||
           !GunPivot.TryResolve(root,station+"weapon_0",out var pitch))return false;
        Vector3 foot=frame.InverseTransformPoint(root.TransformPoint(a));
        Vector3 head=frame.InverseTransformPoint(root.TransformPoint(b));
        Vector3 axis=head-foot;
        if(axis.sqrMagnitude<1e-8f)return false;
        var shaft=new GameObject("FA transport telescope "+p[4]).transform;
        shaft.SetParent(frame,false);
        visual=new GameObject("FA transport telescope mesh").transform;
        visual.SetParent(shaft,false);
        Quaternion orientation=Quaternion.FromToRotation(Vector3.forward,axis.normalized);
        visual.localRotation=Quaternion.Inverse(orientation);
        var link=new Link{Frame=frame,Pitch=pitch,Shaft=shaft,Visual=visual,Foot=foot,Head=head,Axis=axis,
            ShaftFrame=orientation,HeadInPitch=pitch.InverseTransformPoint(root.TransformPoint(b)),
            BaseReach=baseReach,RodReach=rodReach,Rod=p[4]=="rod",Whole=p[4]=="whole"};
        Links[key]=link;
        Update(link,true);
        return true;
    }

    private static void Update(Link link,bool binding)
    {
        Vector3 head=binding?link.Head:link.Frame.InverseTransformPoint(link.Pitch.TransformPoint(link.HeadInPitch));
        Vector3 direction=head-link.Foot;
        float relative=direction.magnitude/link.Axis.magnitude;
        if(relative<1e-5f)return;
        float scale=1f;
        if(link.Whole)scale=relative;
        else if(!binding){
            // Preserve each visible eye at its pivot and keep the two nested
            // surfaces overlapping. Only their shared longitudinal axis scales.
            float sleeve=Mathf.Min(1f,.95f*relative/link.BaseReach);
            float exposed=(relative-sleeve*link.BaseReach+.008f)/link.RodReach;
            scale=link.Rod?Mathf.Min(Mathf.Max(1f,exposed),.95f*relative/link.RodReach):sleeve;
        }
        link.Shaft.localPosition=link.Rod?head:link.Foot;
        link.Shaft.localRotation=Quaternion.FromToRotation(link.Axis,direction)*link.ShaftFrame;
        link.Shaft.localScale=new Vector3(1,1,scale);
    }

    internal static void Tick(bool binding=false)
    {
        Expired.Clear();
        foreach(var entry in Links){
            var link=entry.Value;
            if(!link.Frame || !link.Pitch || !link.Visual || !link.Shaft){Expired.Add(entry.Key);continue;}
            Update(link,binding);
        }
        foreach(var key in Expired)Links.Remove(key);
    }
}
