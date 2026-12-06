using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FAUnitAnimations;

internal static class GunPivot
{
    private sealed class Slide
    {
        internal Transform Native, Visual;
        internal Vector3 Offset, NativeRest;
        internal Quaternion TravelRotation = Quaternion.identity;
        internal Vector3? ModelAxisCenter;
        internal Vector3 SweepUp;
        internal Quaternion BindRotation, NativeSweepRest;
        internal bool FoldingMast;
        internal string[] NativePath;
        internal bool FromPitch,HullMounted;
    }

    private sealed class Station
    {
        internal Transform Root, Native, Visual, NativeYaw, VisualYaw, SharedYaw;
        internal Vector3 PositionOffset, YawOffset;
        internal Vector3 PtlSeatOffset;
        internal bool PtlRoof,PtlMainPath;
        internal bool Plz70Traverse;
        internal Vector3 PlzYawAxis;
        internal Vector3 ModelBore, ModelHeading;
        internal float BoreSideSlope;
        internal Matrix4x4 PtlModelToYaw;
        internal float TubeSlope,Azimuth;
        internal Hhq10Mount Hhq10;
        internal PgzBattlePose Pgz;
        internal PgzBattlePose PodCarrier;
        internal Vector3? FkBore;
        internal float FkMinimumSine = -1f;
        internal Vector3? LimitedBore;
        internal float MinimumSine;
        internal HqTransportMount Transport;
        internal HqTruckPose Truck;
        internal Quaternion NativeRest,AxisCorrection;
        internal Quaternion YawRest;
        internal Vector3 ElevationAxis;
        internal bool FixedHeading,Nlos,FlattenYaw,FlattenPitch;
        internal Hq11GroundClearance Clearance;
        internal readonly List<Slide> Slides = new();
    }

    private static readonly Dictionary<(int, string, string), Station> Stations = new();
    private static readonly List<(int, string, string)> Expired = new();
    private static readonly List<Station> Grounded = new();

    internal static void ApplyGroundContacts()
    {
        for(int i=Grounded.Count-1;i>=0;i--){
            var s=Grounded[i];
            if(!PivotDriver.Owns(s.Root) || !s.Visual || !s.VisualYaw){Grounded.RemoveAt(i);continue;}
            if(s.Root.gameObject.activeInHierarchy)s.Clearance.Apply(s.Root,s.VisualYaw,s.Visual);
        }
    }

    internal static void RefreshHq11(Transform root)
    {
        foreach(var item in Stations)
            if(item.Value.Root==root && item.Value.Transport==null &&
               item.Key.Item2=="root/body/turret_anim_container/turret_0/weapon_anim_container/weapon_0")
            {
                if(item.Value.Clearance==null){
                    item.Value.Clearance=new Hq11GroundClearance();
                    Grounded.Add(item.Value);
                }
                item.Value.Clearance.Invalidate();
            }
    }

    internal static void RefreshSelection(GameObject owner)
    {
        if(!owner || !PivotDriver.Owns(owner.transform))return;
        int id=owner.transform.GetInstanceID();
        foreach(var entry in Stations)
        {
            if(entry.Key.Item1!=id || entry.Value.Root!=owner.transform || !entry.Value.Visual)continue;
            string tag="FAG|"+entry.Key.Item2+"|"+entry.Key.Item3+"|";
            if(!Parse(tag,out _,out var anchor,out var ring,out _,out _,out _,out _,out _))continue;
            var actual=FindPitch(owner.transform,entry.Key.Item2,anchor);
            if(actual && actual.IsChildOf(owner.transform) && actual!=entry.Value.Native)Reconnect(entry.Value,actual,anchor,ring);
        }
    }

    // A later UnitBuilder option can leave the old, identically named turret
    // alive. Reconnect the existing visible pieces to the selected station.
    private static void Reconnect(Station station,Transform native,Vector3 anchor,Vector3 center)
    {
        var yaw=YawParent(native);
        if(!yaw || !yaw.parent || !station.VisualYaw)return;
        foreach(var slide in station.Slides)
        {
            var substitute=slide.FromPitch?native:yaw;
            foreach(var member in slide.NativePath)
            {
                substitute=NativeStationResolver.Member(substitute,member);
                if(!substitute)break;
            }
            if(substitute){slide.Native=substitute;slide.NativeRest=substitute.localPosition;}
        }
        station.Native=native;station.NativeYaw=yaw;
        CalibrateAxis(station);
        var yawFrame=YawFrame(yaw);
        station.FlattenYaw=yawFrame!=yaw.parent;
        station.VisualYaw.SetParent(yawFrame,false);
        station.VisualYaw.localPosition=yawFrame.InverseTransformPoint(station.Root.TransformPoint(center));
        station.VisualYaw.localRotation=YawRotation(station);
        station.VisualYaw.localScale=yaw.localScale;
        station.YawOffset=station.VisualYaw.localPosition-yaw.localPosition;
        if(station.PtlMainPath)station.PtlModelToYaw=station.VisualYaw.worldToLocalMatrix*station.Root.localToWorldMatrix;
        if(station.PtlRoof)SetPtlRoofOffset(station);
        station.FlattenPitch=native.parent.name.StartsWith("weapon_anim_container",StringComparison.OrdinalIgnoreCase);
        var parent=station.FlattenPitch?station.VisualYaw:ResolveDescendant(station,native.parent);
        if(parent){
            station.Visual.SetParent(parent,false);
            station.Visual.localPosition=parent.InverseTransformPoint(station.Root.TransformPoint(anchor));
            station.Visual.localRotation=PitchRotation(station);
            station.Visual.localScale=native.localScale;
            station.PositionOffset=station.Visual.localPosition-native.localPosition;
        }
        CalibrateAxis(station);
        CalibrateModelBore(station);
        LinkNestedStations(station);
        foreach(var slide in station.Slides)
            if(slide.ModelAxisCenter.HasValue && slide.Native && slide.Visual)
                SeatScanner(station,slide,slide.ModelAxisCenter.Value);
    }

    private static float Distance(Vector3 a, Vector3 b) => (a-b).sqrMagnitude;

    private static Transform YawParent(Transform pitch)
    {
        for(var t=pitch.parent;t;t=t.parent)
            if(t.name.StartsWith("turret_",StringComparison.OrdinalIgnoreCase) &&
               t.name.Length>7 && char.IsDigit(t.name[7])) return t;
        return pitch.parent;
    }

    private static Transform FindPitch(Transform root, string path, Vector3 anchor)
    {
        if(NativeStationResolver.TryFind(root,path,anchor,out var selected))
        {
            if(!selected && path=="id=2010806;root/body/turret_2/weapon_0")
            {
                // RegisterRepairedCupola already placed the PTL's Kord under
                // the main turret. The first streamed FAM can arrive before
                // InitAnimations publishes the station-ID lookup.
                return root.Find("root/body/turret_0/turret_2/weapon_0");
            }
            if(!selected && IsMeasuredBorePath(path))
                return root.Find(path.Substring(path.IndexOf(';')+1));
            return selected;
        }
        var direct = root.Find(path);
        if (direct) return direct;
        // UnitBuilder can merge a turret prefab into its hull. Select the longest
        // matching native path suffix; use the authored mount only to break ties.
        var names = path.Split('/');
        var world = root.TransformPoint(anchor);
        Transform best = null;
        int matched = 0;
        float distance = float.PositiveInfinity;
        foreach (var bone in root.GetComponentsInChildren<Transform>(true))
        {
            if (!bone || bone.name != names[^1]) continue;
            int count = 0;
            for (var node=bone; node && count<names.Length &&
                 node.name==names[names.Length-1-count]; node=node.parent) count++;
            if (count<2) continue;
            float sq = Distance(bone.position, world);
            if (count>matched || (count==matched && sq<distance))
            {
                matched=count; distance=sq; best=bone;
            }
        }
        return best;
    }

    private static void CalibrateAxis(Station s)
    {
        s.NativeRest=PitchRotation(s);
        s.YawRest=YawRotation(s);
        if(s.Plz70Traverse)s.PlzYawAxis=s.NativeYaw.InverseTransformDirection(s.Root.up).normalized;
        s.ElevationAxis=s.Native.InverseTransformDirection(s.Root.right).normalized;
        s.AxisCorrection=Quaternion.AngleAxis(s.Azimuth,s.Native.InverseTransformDirection(s.Root.up));
    }

    private static Transform YawFrame(Transform yaw)
    {
        var frame=yaw.parent;
        while(frame.parent && frame.name.StartsWith("turret_anim_container",StringComparison.OrdinalIgnoreCase))
            frame=frame.parent;
        return frame;
    }
    private static Quaternion YawRotation(Station s) => s.FlattenYaw ?
        Quaternion.Inverse((s.PtlRoof?YawFrame(s.NativeYaw):s.VisualYaw.parent).rotation)*s.NativeYaw.rotation:s.NativeYaw.localRotation;
    private static Quaternion PitchRotation(Station s) => s.FlattenPitch ?
        Quaternion.Inverse(s.NativeYaw.rotation)*s.Native.rotation:s.Native.localRotation;

    private static bool Parse(string tag, out string[] fields, out Vector3 anchor, out Vector3 yaw, out float slope, out float azimuth, out Vector3? scanner, out int mode, out float? minimum)
    {
        fields = tag.Split('|');
        anchor = yaw = Vector3.zero;
        slope=azimuth=0;
        scanner=null;
        mode=0;
        minimum=null;
        if (fields.Length!=4 || fields[0]!="FAG") return false;
        int suffix=fields[3].IndexOf('~');
        if(suffix>=0)
        {
            if(!fields[3].StartsWith("@",StringComparison.Ordinal))return false;
            var coords=fields[3].Substring(suffix+1).Split(',');
            if(coords.Length!=3)return false;
            var p=Vector3.zero;
            for(int i=0;i<3;i++){
                if(!float.TryParse(coords[i],NumberStyles.Float,CultureInfo.InvariantCulture,out float f)||!float.IsFinite(f))return false;
                p[i]=f;
            }
            fields[3]=fields[3].Substring(0,suffix);
            scanner=p;
        }
        var xyz=fields[2].Split(',');
        if (xyz.Length<6 || xyz.Length>10) return false;
        for (int i=0; i<xyz.Length; ++i)
        {
            if (!float.TryParse(xyz[i],NumberStyles.Float,CultureInfo.InvariantCulture,
                                out var value) || !float.IsFinite(value)) return false;
            if (i<3) anchor[i]=value;
            else if (i<6) yaw[i-3]=value;
            else if(i==6)slope=value;
            else if(i==7)azimuth=value;
            else if(i==8 && (value==0 || value==1 || value==2 || value==3 ||
                    (value==4 && fields[1]=="id=2010806;root/body/turret_2/weapon_0") ||
                    (value==5 && fields[1]=="root/body/turret_0/weapon_0")))mode=(int)value;
            else if(i==9 && value>=-90 && value<=0)minimum=value;
            else return false;
        }
        return true;
    }

    internal static Transform Source(Transform root, string tag)
    {
        if (!root || !Parse(tag,out var fields,out var anchor,out _,out _,out _,out _,out _,out _)) return null;
        var pitch=FindPitch(root,fields[1],anchor);
        if (!pitch || NativeStationResolver.SameChannel(fields[3],pitch.name)) return pitch;
        var yaw=YawParent(pitch);
        if (yaw && yaw.name==fields[3]) return yaw;
        if (fields[3].StartsWith("@",StringComparison.Ordinal))
            return NativeStationResolver.Member(yaw,fields[3].Substring(fields[3].StartsWith("@!",StringComparison.Ordinal)?2:1));
        return NativeStationResolver.Member(pitch,fields[3]);
    }

    internal static bool TryResolve(Transform root, string tag, out Transform result)
    {
        result=null;
        if (!root || !Parse(tag,out var fields,out var anchor,out var center,out var slope,out var azimuth,out var scanner,out var mode,out var minimum)) return false;
        if(mode==0 && SamFieldVisual.IsLegacyTransport(fields))mode=2;
        var key=(root.GetInstanceID(),fields[1],fields[2]);
        var selected=FindPitch(root,fields[1],anchor);
        if(selected && !selected.IsChildOf(root))return false;
        if (!Stations.TryGetValue(key,out var station) || station.Root!=root ||
            !station.Native || !station.Native.IsChildOf(root) || !station.Visual || !station.VisualYaw || !station.VisualYaw.IsChildOf(root))
        {
            var native=selected;
            if (!native || !native.parent || !native.parent.parent) return false;
            var nativeYaw=YawParent(native);
            var visualYaw=new GameObject("FA turret ring "+nativeYaw.name).transform;
            var yawFrame=YawFrame(nativeYaw);
            visualYaw.SetParent(yawFrame,false);
            visualYaw.localPosition=yawFrame.InverseTransformPoint(root.TransformPoint(center));
            visualYaw.localRotation=Quaternion.Inverse(yawFrame.rotation)*nativeYaw.rotation;
            visualYaw.localScale=nativeYaw.localScale;
            var visual=new GameObject("FA trunnion "+native.name).transform;
            station = new Station { Root=root, Native=native, Visual=visual,
                                    NativeYaw=nativeYaw, VisualYaw=visualYaw,TubeSlope=mode==2||mode==3?0:slope,Azimuth=mode==2||mode==3?0:azimuth,FixedHeading=mode>=1 && mode<=3,
                                    Plz70Traverse=mode==5,
                                    PtlRoof=mode==4,PtlMainPath=fields[1]=="root/body/turret_0/weapon_0",
                                    Nlos=fields[1].StartsWith("id=2010706;",StringComparison.Ordinal),
                                    FlattenYaw=yawFrame!=nativeYaw.parent,
                                    FlattenPitch=native.parent.name.StartsWith("weapon_anim_container",StringComparison.OrdinalIgnoreCase),
                                    YawOffset=visualYaw.localPosition-nativeYaw.localPosition };
            CalibrateAxis(station);
            if(station.PtlRoof) SetPtlRoofOffset(station);
            if(station.PtlMainPath)station.PtlModelToYaw=visualYaw.worldToLocalMatrix*root.localToWorldMatrix;
            station.Pgz=PgzBattlePose.For(fields[1]);
            station.BoreSideSlope=fields[1]=="id=2009460;root/body/turret_0/weapon_0"?.013f:0f;
            if(fields[1]=="id=2009648;root/body/turret_2/weapon_0")station.PodCarrier=new PgzBattlePose(2009633);
            // The FA QN-506's missile boxes bolt to the main turret. Its FA
            // weapon slot controls their independent elevation on another
            // donor subtree; only the azimuth comes from the visible turret.
            if(fields[1].StartsWith("id=2009648;",StringComparison.Ordinal) &&
               NativeStationResolver.TryFind(root,"id=2009634;root/body/turret_0/weapon_0_1_2",anchor,
                   out var mainPitch) && mainPitch)
                station.SharedYaw=YawParent(mainPitch);
            var pitchParent=station.FlattenPitch?station.VisualYaw:ResolveDescendant(station,native.parent);
            visual.SetParent(pitchParent,false);
            visual.localPosition=pitchParent.InverseTransformPoint(root.TransformPoint(anchor));
            visual.localRotation=PitchRotation(station);
            visual.localScale=native.localScale;
            station.PositionOffset=visual.localPosition-native.localPosition;
            if(minimum.HasValue){
                station.LimitedBore=visual.InverseTransformDirection(root.forward);
                station.MinimumSine=Mathf.Sin(minimum.Value*Mathf.Deg2Rad);
            }
            if(mode==2)station.Transport=new HqTransportMount(root,visualYaw,visual,slope,azimuth,
                fields[1]=="root/pritsep/turret_0/weapon_0"?root:null);
            if(mode==3)station.Truck=new HqTruckPose(root,visualYaw,visual,native,slope,azimuth);
            // Capture the source bore in the same prefab pose FAModels uses to bind.
            if(fields[1].StartsWith("id=2019359;",StringComparison.Ordinal))
                station.Hhq10=new Hhq10Mount(root,visual);
            if(fields[1].StartsWith("id=2009600;",StringComparison.Ordinal)){
                station.FkBore=visual.InverseTransformDirection(root.forward);
                // The FK's two front brackets are asymmetric. Each gun
                // stops just above its own bracket; the four missile banks
                // retain their full independent elevation ranges.
                if(fields[1].EndsWith("/weapon_0",StringComparison.Ordinal))
                    station.FkMinimumSine=Mathf.Sin(-8.20f*Mathf.Deg2Rad);
                else if(fields[1].EndsWith("/weapon_4",StringComparison.Ordinal))
                    station.FkMinimumSine=Mathf.Sin(-6.60f*Mathf.Deg2Rad);
            }
            CalibrateModelBore(station);
            Stations[key]=station;
            LinkNestedStations(station);
        }
        else if(selected && selected!=station.Native)
            Reconnect(station,selected,anchor,center);
        if (fields[3]==station.NativeYaw.name)
        {
            result=station.VisualYaw;
            return true;
        }
        if (NativeStationResolver.SameChannel(fields[3],station.Native.name))
        {
            result=station.Visual;
            return true;
        }
        bool onHull=fields[3].StartsWith("@!",StringComparison.Ordinal);
        var source=fields[3].StartsWith("@",StringComparison.Ordinal)
            ? NativeStationResolver.Member(station.NativeYaw,fields[3].Substring(onHull?2:1)) : NativeStationResolver.Member(station.Native,fields[3]);
        result=ResolveDescendant(station,source);
        if(result && scanner.HasValue)
            foreach(var slide in station.Slides)
                if(slide.Visual==result && !slide.ModelAxisCenter.HasValue)
                { slide.HullMounted=onHull; SeatScanner(station,slide,scanner.Value); break; }
        return result;
    }

    // The donor may put its scanner behind or above this model's actual mast.
    // Keep the array centred over its own bearing while mirroring the donor's
    // local azimuth. Its parent's rotation already includes main turret yaw.
    private static void SeatScanner(Station station,Slide slide,Vector3 center)
    {
        if(slide.HullMounted){
            var hull=station.Root.Find("root/body");
            slide.Visual.SetParent(hull?hull:station.Root,false);
        }
        // Tor's rear array slews around its own up axis above a folding mast.
        // The FA mesh already represents the deployed array and pedestal.
        slide.FoldingMast=slide.Native.name=="RadarRear_1" && slide.Native.parent.name=="RadarRear";
        if(slide.FoldingMast)slide.Visual.SetParent(station.VisualYaw,false);
        var parent=slide.Visual.parent;
        slide.ModelAxisCenter=center;
        slide.NativeRest=slide.Native.localPosition;
        slide.NativeSweepRest=slide.Native.localRotation;
        slide.BindRotation=slide.HullMounted||slide.FoldingMast?Quaternion.Inverse(parent.rotation)*slide.Native.rotation:slide.Native.localRotation;
        slide.Visual.localPosition=parent.InverseTransformPoint(station.Root.TransformPoint(center));
        slide.Offset=slide.Visual.localPosition-slide.NativeRest;
        slide.SweepUp=parent.InverseTransformDirection(station.Root.up).normalized;
        slide.Visual.localRotation=slide.BindRotation;
    }

    // A cupola can be discovered before or after its parent station when
    // FAModels streams an LOD. Link both orders using the actual donor tree.
    private static void LinkNestedStations(Station added)
    {
        foreach (var parent in Stations.Values)
        {
            if (parent==added || parent.Root!=added.Root || !parent.NativeYaw || !parent.VisualYaw) continue;
            ReparentNested(added,parent);
            ReparentNested(parent,added);
        }
    }

    private static void ReparentNested(Station child,Station parent)
    {
        var nativeParent=child.NativeYaw.parent;
        if (!nativeParent) return;
        Transform target;
        if (child.PtlRoof && parent.PtlMainPath) target=parent.VisualYaw;
        else if (nativeParent==parent.NativeYaw) target=parent.VisualYaw;
        else if (nativeParent==parent.Native) target=parent.Visual;
        else return;
        if (child.VisualYaw.parent==target) return;
        child.VisualYaw.SetParent(target,true);
        child.YawOffset=child.VisualYaw.localPosition-child.NativeYaw.localPosition;
        if(child.PtlRoof && parent.PtlMainPath)
        {
            // A newly selected station can arrive while the previous one's
            // corrected pose is already on screen. Use the original model
            // frame so its roof displacement is applied exactly once.
            child.YawOffset=parent.PtlModelToYaw.MultiplyPoint3x4(PtlBracket)-child.NativeYaw.localPosition;
            child.PtlSeatOffset=parent.PtlModelToYaw.MultiplyVector(PtlSocket-PtlBracket);
            child.VisualYaw.localPosition=child.YawOffset+child.NativeYaw.localPosition;
        }
    }

    private static readonly Vector3 PtlBracket=new(-.3423f,3.0536f,-.3317f);
    private static readonly Vector3 PtlSocket=new(-.6050f,3.0140f,-1.9800f);

    private static void SetPtlRoofOffset(Station station)
    {
        // PTL source brackets float in front of the main turret. Seat the
        // two feet on the flat roof immediately in front of its left hatch.
        station.PtlSeatOffset=station.VisualYaw.parent.InverseTransformVector(station.Root.TransformVector(PtlSocket-PtlBracket));
    }

    private static bool IsMeasuredBorePath(string path) =>
        path.StartsWith("id=2010570;",StringComparison.Ordinal) ||
        path.StartsWith("id=2010598;",StringComparison.Ordinal) ||
        path.StartsWith("id=2009446;",StringComparison.Ordinal) ||
        path.StartsWith("id=2021484;",StringComparison.Ordinal) ||
        path.StartsWith("id=2009460;",StringComparison.Ordinal) ||
        path.StartsWith("id=2021323;",StringComparison.Ordinal) ||
        path.StartsWith("id=2021336;",StringComparison.Ordinal) ||
        path.StartsWith("id=2019447;",StringComparison.Ordinal);

    private static void CalibrateModelBore(Station s)
    {
        if(s.Pgz?.AlignBore!=true)return;
        s.ModelHeading=s.VisualYaw.InverseTransformDirection(s.Root.forward);
        var bore=new Vector3(s.BoreSideSlope,s.TubeSlope,1).normalized;
        s.ModelBore=s.Visual.InverseTransformDirection(s.Root.TransformDirection(bore));
    }

    private static void AlignModelBore(Station s)
    {
        var target=!PivotDriver.IsArmory(s.Root) && s.Pgz.AimInModelSpace.HasValue ?
            s.Root.TransformDirection(s.Pgz.AimInModelSpace.Value):s.Native.forward;
        var up=s.Root.up;
        var desired=Vector3.ProjectOnPlane(target,up);
        var heading=Vector3.ProjectOnPlane(s.VisualYaw.TransformDirection(s.ModelHeading),up);
        if(s.Pgz.AboveDeck && Vector3.Dot(target,up)<0)
            target=desired.sqrMagnitude>1e-6f ? desired.normalized : s.Root.forward;
        if(desired.sqrMagnitude>1e-6f && heading.sqrMagnitude>1e-6f)
            s.VisualYaw.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(heading,desired,up),up)*s.VisualYaw.rotation;
        var bore=s.Visual.TransformDirection(s.ModelBore);
        s.Visual.rotation=Quaternion.FromToRotation(bore,target)*s.Visual.rotation;
    }

    private static Transform ResolveDescendant(Station s,Transform source)
    {
        if (!source) return null;
        if (source==s.NativeYaw) return s.VisualYaw;
        if (source==s.Native) return s.Visual;
        foreach (var joint in s.Slides)
            if (joint.Native==source && joint.Visual) return joint.Visual;
        var parent=ResolveDescendant(s,source.parent);
        if (!parent) return null;
        var visual=new GameObject("FA mount "+source.name).transform;
        visual.SetParent(parent,false);
        CopyLocal(source,visual);
        // Secondary mounts have their own local articulation. Keep their
        // original bind center while they inherit the corrected main ring.
        Vector3 offset = Vector3.zero;
        if (source.parent==s.NativeYaw)
        {
            visual.localPosition=parent.InverseTransformPoint(source.position);
            offset=visual.localPosition-source.localPosition;
        }
        var jointSlide=new Slide { Native=source, Visual=visual, Offset=offset, NativeRest=source.localPosition };
        var path=new Stack<string>();
        var cursor=source;
        while(cursor && cursor!=s.Native && cursor!=s.NativeYaw){path.Push(cursor.name);cursor=cursor.parent;}
        jointSlide.FromPitch=cursor==s.Native;
        jointSlide.NativePath=path.ToArray();
        if (s.TubeSlope!=0 && source.parent==s.Native && source.name.StartsWith("recoil",StringComparison.OrdinalIgnoreCase))
        {
            var original=source.parent.InverseTransformDirection(s.Root.forward);
            var corrected=parent.InverseTransformDirection(s.Root.TransformDirection(new Vector3(0,s.TubeSlope,1).normalized));
            jointSlide.TravelRotation=Quaternion.FromToRotation(original,corrected);
        }
        s.Slides.Add(jointSlide);
        return visual;
    }

    private static void CopyLocal(Transform source,Transform target)
    {
        target.localPosition=source.localPosition;
        target.localRotation=source.localRotation;
        target.localScale=source.localScale;
    }

    internal static void Tick(bool binding=false)
    {
        Expired.Clear();
        foreach (var pair in Stations)
        {
            var s=pair.Value;
            if (!PivotDriver.Owns(s.Root) || !s.Native || !s.Visual || !s.NativeYaw || !s.VisualYaw ||
                !s.Native.IsChildOf(s.Root) || !s.NativeYaw.IsChildOf(s.Root) || !s.VisualYaw.IsChildOf(s.Root))
            {
                if (s.VisualYaw) UnityEngine.Object.Destroy(s.VisualYaw.gameObject);
                Expired.Add(pair.Key);
                continue;
            }
            if (!s.Root.gameObject.activeInHierarchy) continue;
            s.VisualYaw.localPosition=s.NativeYaw.localPosition+s.YawOffset;
            if(s.PtlRoof && !binding)s.VisualYaw.localPosition+=s.PtlSeatOffset;
            if(s.FixedHeading || s.Nlos)
                s.VisualYaw.localRotation=s.YawRest;
            else if(s.SharedYaw)
                s.VisualYaw.rotation=s.SharedYaw.rotation;
            else
                s.VisualYaw.localRotation=YawRotation(s);
            if(s.Plz70Traverse && !binding)
            {
                // Standalone armory animations can rotate the donor beyond
                // the FA gun's total 45-degree traverse on this open mount.
                var delta=Quaternion.Inverse(s.YawRest)*s.VisualYaw.localRotation;
                var vector=new Vector3(delta.x,delta.y,delta.z);
                var angle=2f*Mathf.Rad2Deg*Mathf.Atan2(Vector3.Dot(vector,s.PlzYawAxis),delta.w);
                s.VisualYaw.localRotation=s.YawRest*Quaternion.AngleAxis(Mathf.Clamp(Mathf.DeltaAngle(0,angle),-22.5f,22.5f),s.PlzYawAxis);
            }
            if(!binding && s.Hhq10!=null)
            {
                s.VisualYaw.position+=s.Root.TransformVector(Vector3.up*Hhq10Mount.Lift);
                s.VisualYaw.rotation=Quaternion.AngleAxis(180,s.Root.up)*s.VisualYaw.rotation;
            }
            if(!binding && s.FkBore.HasValue)
                s.VisualYaw.rotation=Quaternion.AngleAxis(180,s.Root.up)*s.VisualYaw.rotation;
            s.VisualYaw.localScale=s.NativeYaw.localScale;
            s.Visual.localPosition=s.Native.localPosition+s.PositionOffset;
            var pitch=PitchRotation(s);
            s.Visual.localRotation=s.Azimuth==0?pitch:
                s.NativeRest*s.AxisCorrection*(Quaternion.Inverse(s.NativeRest)*pitch)*Quaternion.Inverse(s.AxisCorrection);
            if(s.Nlos)
            {
                // Both NLOS banks are fixed in heading relative to the chassis.
                // Keep only the native rotation around their elevation hinge.
                var delta=Quaternion.Inverse(s.NativeRest)*pitch;
                var vector=new Vector3(delta.x,delta.y,delta.z);
                float degrees=2f*Mathf.Atan2(Vector3.Dot(vector,s.ElevationAxis),delta.w)*Mathf.Rad2Deg;
                if(!binding)degrees-=PivotDriver.LauncherDemoElevation(s.Root);
                s.Visual.localRotation=s.NativeRest*Quaternion.AngleAxis(degrees,s.ElevationAxis);
            }
            s.Visual.localScale=s.Native.localScale;
            if(!binding && s.Pgz!=null && !PivotDriver.IsArmory(s.Root))
            {
                s.Pgz.Apply(s.Root,s.VisualYaw,s.Visual,s.YawRest,s.NativeRest,s.ElevationAxis);
                s.PodCarrier?.Apply(s.Root,s.VisualYaw,s.Visual,s.YawRest,s.NativeRest,s.ElevationAxis,true);
            }
            if(!binding && s.Pgz?.AlignBore==true)AlignModelBore(s);
            s.Transport?.Apply(s.VisualYaw,s.Visual,binding,Time.time);
            s.Truck?.Apply(s.VisualYaw,s.Visual,s.Native,binding);
            if(!binding && pair.Key.Item2.EndsWith("/weapon_0",StringComparison.Ordinal))
                BallisticDisplay.Elevate(s.Root,s.Visual,s.NativeRest,s.ElevationAxis);
            if(!binding && s.Hhq10!=null)s.Hhq10.Update(s.VisualYaw,s.Visual,s.Native);
            var localBore=s.FkBore ?? s.LimitedBore;
            if(!binding && localBore.HasValue){
                var bore=s.Visual.TransformDirection(localBore.Value);
                var aim=s.FkBore.HasValue?s.Native.forward:bore;
                float sine=s.FkBore.HasValue?s.FkMinimumSine:s.MinimumSine;
                var up=s.Root.up;
                if(Vector3.Dot(aim,up)<sine){
                    var forward=Vector3.ProjectOnPlane(aim,up);
                    // Preserve turret heading even at the exact vertical
                    // limit, where the horizontal projection disappears.
                    if(forward.sqrMagnitude<1e-10f)
                        forward=Vector3.Cross(s.Native.right,up);
                    aim=forward.normalized*Mathf.Sqrt(1-sine*sine)+up*sine;
                }
                s.Visual.rotation=Quaternion.FromToRotation(bore,aim)*s.Visual.rotation;
            }
            for(int i=s.Slides.Count-1;i>=0;--i)
            {
                var slide=s.Slides[i];
                if (slide.Native && slide.Visual)
                {
                    CopyLocal(slide.Native,slide.Visual);
                    slide.Visual.localPosition=slide.NativeRest+slide.Offset+
                        slide.TravelRotation*(slide.Native.localPosition-slide.NativeRest);
                    if(slide.ModelAxisCenter.HasValue)
                    {
                        var current=slide.HullMounted?Quaternion.Inverse(slide.Visual.parent.rotation)*slide.Native.rotation:slide.Native.localRotation;
                        var delta=current*Quaternion.Inverse(slide.FoldingMast?slide.NativeSweepRest:slide.BindRotation);
                        var axis=new Vector3(delta.x,delta.y,delta.z);
                        float half=Mathf.Atan2(Vector3.Dot(axis,slide.FoldingMast?Vector3.up:slide.SweepUp),delta.w);
                        slide.Visual.localRotation=Quaternion.AngleAxis(2*half*Mathf.Rad2Deg,slide.SweepUp)*slide.BindRotation;
                        slide.Visual.localPosition=slide.NativeRest+slide.Offset;
                    }
                }
                else
                {
                    if (slide.Visual) UnityEngine.Object.Destroy(slide.Visual.gameObject);
                    s.Slides.RemoveAt(i);
                }
            }
        }
        foreach (var key in Expired) Stations.Remove(key);
    }
}
