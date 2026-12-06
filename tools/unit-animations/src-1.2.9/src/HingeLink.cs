using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FAUnitAnimations;

// The sleeve turns about the stationary eye while the rod follows the other eye.
internal static class HingeLink
{
    private sealed class Link
    {
        internal Transform Frame, Inner, Outer, Visual, Extension;
        internal Vector3 Lower, InnerEye, OuterEye, BindDirection, Up, InnerFoot, OuterFoot;
        internal Quaternion InnerOrientation, OuterOrientation, ShaftFrame;
        internal float PadHeight=1;
        internal bool FollowsUpper, Bed;
        internal bool LynxStrut;
        internal bool Carriage,Guide;
        internal Vector3 GuideFoot;
        internal Quaternion GuideRotation;
        internal FkCarriage Slide;
    }
    private static readonly Dictionary<(int,string),Link> Links = new();
    private static readonly List<(int,string)> Expired = new();

    private static bool Point(string value, out Vector3 point)
    {
        point=Vector3.zero;
        var parts=value.Split(',');
        if(parts.Length!=3)return false;
        for(int i=0;i<3;i++){
            if(!float.TryParse(parts[i],NumberStyles.Float,CultureInfo.InvariantCulture,out float f) || !float.IsFinite(f))return false;
            point[i]=f;
        }
        return true;
    }

    internal static bool TryResolve(Transform root,string tag,out Transform visual)
    {
        visual=null;
        if(!root)return false;
        var key=(root.GetInstanceID(),tag);
        if(Links.TryGetValue(key,out var known) && known.Inner && known.Outer && known.Visual &&
           known.Inner.IsChildOf(root) && known.Outer.IsChildOf(root) && known.Visual.IsChildOf(root)){
            visual=known.Visual;
            return true;
        }
        var fields=tag.Split('|');
        if(fields.Length!=5)return false;
        var part=fields[4].Split(':');
        if(part.Length!=2 || !part[0].StartsWith("weapon_",StringComparison.Ordinal))return false;
        var fit=part[1].Split('^');
        var foot=Vector3.zero;
        float padHeight=1f;
        if(fit[0]=="pad" || fit[0]=="guide"){
            if(fit.Length!=3 || !Point(fit[1],out foot) ||
               !float.TryParse(fit[2],NumberStyles.Float,CultureInfo.InvariantCulture,out padHeight) ||
               !(padHeight>0f && padHeight<=1f))return false;
        }else if(fit.Length!=1 || (fit[0]!="rod" && fit[0]!="base" && fit[0]!="bed" && fit[0]!="carriage" &&
            !(fit[0]=="lynxrod" && fields[1]=="id=2021323;root/body/turret_0/weapon_0")))return false;
        var ends=fields[3].Split('/');
        if(ends.Length!=2 || !Point(ends[0],out var a) || !Point(ends[1],out var b))return false;
        var channel=fields[1].Substring(fields[1].LastIndexOf('/')+1);
        var station="FAG|"+fields[1]+"|"+fields[2]+"|";
        string outerPath=fields[1].Substring(0,fields[1].Length-channel.Length)+part[0];
        if(!GunPivot.TryResolve(root,station+channel,out var inner) ||
           !GunPivot.TryResolve(root,"FAG|"+outerPath+"|"+fields[2]+"|"+part[0],out var outer) ||
           !GunPivot.TryResolve(root,station+"turret_0",out var frame))return false;
        var lower=frame.InverseTransformPoint(root.TransformPoint(a));
        var upper=frame.InverseTransformPoint(root.TransformPoint(b));
        var direction=upper-lower;
        if(direction.sqrMagnitude<1e-8f)return false;
        visual=new GameObject("FA joint link "+channel+" "+fields[4]).transform;
        visual.SetParent(frame,false);
        var link=new Link{Visual=visual,Inner=inner,Outer=outer,Frame=frame,Lower=lower,
            InnerEye=inner.InverseTransformPoint(root.TransformPoint(b)),OuterEye=outer.InverseTransformPoint(root.TransformPoint(b)),
            Up=frame.InverseTransformDirection(root.up),BindDirection=direction,
            FollowsUpper=fit[0]=="rod" || fit[0]=="lynxrod",LynxStrut=fit[0]=="lynxrod",
            Bed=fit[0]=="bed" || fit[0]=="pad",PadHeight=padHeight,
            Carriage=fit[0]=="carriage",Guide=fit[0]=="guide",GuideFoot=frame.InverseTransformPoint(root.TransformPoint(foot)),
            GuideRotation=Quaternion.Inverse(frame.rotation)*root.rotation,
            Slide=fields[1].StartsWith("id=2021323;",StringComparison.Ordinal)?null:FkCarriage.Resolve(root,inner,outer),
            InnerFoot=inner.InverseTransformPoint(root.TransformPoint(foot)),OuterFoot=outer.InverseTransformPoint(root.TransformPoint(foot)),
            InnerOrientation=Quaternion.Inverse(inner.rotation)*root.rotation,OuterOrientation=Quaternion.Inverse(outer.rotation)*root.rotation};
        if(link.FollowsUpper){
            link.Extension=new GameObject("FA piston extension "+channel).transform;
            link.Extension.SetParent(frame,false);
            link.ShaftFrame=Quaternion.FromToRotation(Vector3.forward,direction.normalized);
            visual.SetParent(link.Extension,false);
            visual.localRotation=Quaternion.Inverse(link.ShaftFrame);
        }
        Links[key]=link;
        Update(link,true);
        return true;
    }

    private static void Update(Link link,bool binding)
    {
        var offset=binding || link.Slide==null?Vector3.zero:link.Frame.InverseTransformVector(link.Slide.Displacement);
        if(link.Guide){
            link.Visual.localPosition=link.GuideFoot;
            link.Visual.localRotation=link.GuideRotation;
            link.Visual.localScale=new Vector3(1,binding?1:1+link.Slide.Travel/link.PadHeight,1);
            return;
        }
        if(link.Carriage){link.Visual.localPosition=offset;return;}
        var lower=link.Lower+offset;
        var a=link.Frame.InverseTransformPoint(link.Inner.TransformPoint(link.InnerEye));
        var b=link.Frame.InverseTransformPoint(link.Outer.TransformPoint(link.OuterEye));
        bool inboardLower=Vector3.Dot(a-b,link.Up)<=0f;
        if(link.Bed){
            var selected=inboardLower?link.Inner:link.Outer;
            if(link.PadHeight<1f){
                var foot=inboardLower?link.InnerFoot:link.OuterFoot;
                var orientation=inboardLower?link.InnerOrientation:link.OuterOrientation;
                link.Visual.SetPositionAndRotation(selected.TransformPoint(foot),selected.rotation*orientation);
                link.Visual.localScale=new Vector3(1f,binding?1f:link.PadHeight,1f);
            }else link.Visual.SetPositionAndRotation(selected.position,selected.rotation);
            return;
        }
        var upper=inboardLower?a:b;
        var delta=upper-lower;
        if(delta.sqrMagnitude<1e-8f)return;
        var swing=Quaternion.FromToRotation(link.BindDirection,delta);
        if(link.FollowsUpper){
            // All four source LODs have >= .90329 m of sleeve and >= .82697 m
            // of rod, at a 1.47479 m pin spacing. Extend only at the end of
            // travel, keeping the eye seated and the tube diameter unchanged.
            float distance=delta.magnitude/link.BindDirection.magnitude*1.47479253f;
            float length=binding?1f:Mathf.Max(1f,(distance-.9030f+.018f)/.8267f);
            if(link.LynxStrut)
                length=binding?1f:Mathf.Max(1f,2f*delta.magnitude/link.BindDirection.magnitude-1f);
            link.Extension.localPosition=upper;
            link.Extension.localRotation=swing*link.ShaftFrame;
            link.Extension.localScale=new Vector3(1f,1f,length);
        }else{
            link.Visual.localRotation=swing;
            link.Visual.localPosition=lower;
        }
    }

    internal static void Tick(bool binding=false)
    {
        FkCarriage.Tick(binding);
        foreach(var row in Links){
            var link=row.Value;
            if(!link.Visual || !link.Inner || !link.Outer || !link.Frame)Expired.Add(row.Key);
            else if(link.Visual.gameObject.activeInHierarchy)Update(link,binding);
        }
        foreach(var key in Expired)Links.Remove(key);
        Expired.Clear();
    }
}
