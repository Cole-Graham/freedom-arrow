using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FAUnitAnimations;

// Two FA exteriors omit their selectable weapon assemblies. UnitBuilder has
// already created the selected station, with materials and live native bones.
internal static class NativeStationVisuals
{
    private sealed class Selected
    {
        internal GameObject Root;
        internal string Kind;
        internal readonly Dictionary<int, (SkinnedMeshRenderer Source, List<MeshFilter> Pieces)> Built = new();
        internal readonly Dictionary<int,(Renderer Original,MeshRenderer Visible,Transform Source)> Rigid=new();
        internal readonly Dictionary<int,(SkinnedMeshRenderer Skin,Transform[] Original)> Rebound=new();
        internal readonly Dictionary<int,(Renderer Renderer,bool Original,bool Applied)> Visibility=new();
    }
    private static readonly Dictionary<int, Selected> Roots = new();
    private static PropertyInfo File;
    private static int NextSweep;

    internal static bool Install(HarmonyLib.Harmony harmony, Type mod,MethodInfo apply,PropertyInfo file,MethodInfo find)
    {
        var kept = mod?.GetMethod("Kept",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,
            null,new[]{typeof(GameObject),typeof(Renderer)},null);
        File=file;
        bool ok=BuilderHooks.Patch(harmony,"selected station visuals and materials",File==null?null:apply,
            prefix: new HarmonyMethod(typeof(NativeStationVisuals), nameof(Before)),
            postfix: new HarmonyMethod(typeof(NativeStationVisuals), nameof(After)));
        ok &= BuilderHooks.Patch(harmony,"keep selected station renderers",kept,postfix:new HarmonyMethod(typeof(NativeStationVisuals),nameof(Keep)));
        ok &= BuilderHooks.Patch(harmony,"selected station bone",find,prefix:new HarmonyMethod(typeof(NativeStationVisuals),nameof(OptionBone)));
        NativeStationResolver.Changed += GunPivot.RefreshSelection;
        NativeStationResolver.Changed += Refresh;
        return ok;
    }

    private static void Release(Selected selected)
    {
        if(selected.Root && selected.Kind=="helicopter")RotorMotion.RemoveTwinDoor(selected.Root);
        foreach(var entry in selected.Rebound.Values)
            if(entry.Skin)entry.Skin.bones=entry.Original;
        foreach(var entry in selected.Visibility.Values)
            if(entry.Renderer && entry.Renderer.forceRenderingOff==entry.Applied)
                entry.Renderer.forceRenderingOff=entry.Original;
        selected.Rebound.Clear();
        selected.Visibility.Clear();
        foreach (var group in selected.Built.Values)
            foreach (var piece in group.Pieces)
                if (piece)
                {
                    UnityEngine.Object.Destroy(piece.sharedMesh);
                    UnityEngine.Object.Destroy(piece.gameObject);
                }
        selected.Built.Clear();
        foreach(var r in selected.Rigid.Values)if(r.Visible)UnityEngine.Object.Destroy(r.Visible.gameObject);
        selected.Rigid.Clear();
    }

    private static void Before(GameObject __0, object __1)
    {
        if (!__0 || __1 == null || H.StationVisuals.Off) return;
        try{
            Select(__0,File.GetValue(__1) as string);
            if(Roots.ContainsKey(__0.GetInstanceID()))H.StationVisuals.Acted("selected station "+(File.GetValue(__1) as string));
        }catch(Exception error){H.StationVisuals.Fail(error);}
    }

    internal static void Select(GameObject __0,string file)
    {
        if (Roots.Count != 0 && Time.frameCount >= NextSweep)
        {
            foreach (var pair in Roots.Where(p => !p.Value.Root).ToArray())
            {
                Release(pair.Value);
                Roots.Remove(pair.Key);
            }
            NextSweep = Time.frameCount + 180;
        }
        file??="";
        string kind = file.StartsWith("m_z20",StringComparison.OrdinalIgnoreCase) ? "helicopter" :
            file.StartsWith("m_fuchs_",StringComparison.OrdinalIgnoreCase) ? "fuchs" :
            file.StartsWith("m_panhard_",StringComparison.OrdinalIgnoreCase) ? "panhard" :
            file.StartsWith("m_mrap_",StringComparison.OrdinalIgnoreCase) ? "mrap" :
            file.StartsWith("m_z11wb_",StringComparison.OrdinalIgnoreCase) ? "z11" :
            file.StartsWith("m_k200_",StringComparison.OrdinalIgnoreCase) ? "k200" :
            file.StartsWith("m_zsd05_",StringComparison.OrdinalIgnoreCase) ? "zsd05" :
            file.StartsWith("m_vn3_",StringComparison.OrdinalIgnoreCase) ? "vn3" :
            file.StartsWith("m_lynx_cargo_",StringComparison.OrdinalIgnoreCase) ? "lynx" : "";
        bool selected = kind.Length!=0 && PivotDriver.IsOverlayFile(file);
        int id = __0.GetInstanceID();
        if (Roots.TryGetValue(id, out var previous))
        {
            if (selected && previous.Root == __0 && previous.Kind == kind) return;
            Release(previous);
            Roots.Remove(id);
        }
        if (selected) Roots[id] = new Selected { Root = __0, Kind = kind };
    }

    private static void SetHidden(Selected s,Renderer r,bool hidden)
    {
        int id=r.GetInstanceID();
        bool original=s.Visibility.TryGetValue(id,out var saved) && saved.Renderer==r
            ? saved.Original:r.forceRenderingOff;
        s.Visibility[id]=(r,original,hidden);
        r.forceRenderingOff=hidden;
    }

    private static bool HasAncestor(Transform at, string name)
    {
        for (; at; at = at.parent) if (at.name == name) return true;
        return false;
    }

    // UnitBuilder mounts the entire two-sided module on each selected external
    // cabin station. A side uses exactly one gun at its actual external axis.
    private static Transform DoorSocket(Transform at)
    {
        for(;at;at=at.parent)
            if(at.name.StartsWith("US_UH60M_M240",StringComparison.OrdinalIgnoreCase))
                return at.parent && at.parent.name.StartsWith("weapon_")?at.parent:null;
        return null;
    }

    private static void DoorGun(Selected s,Renderer r)
    {
        if(r.name!="M240C_box" || !HasAncestor(r.transform,"m240_vech"))return;
        var socket=DoorSocket(r.transform);
        if(!socket || !socket.parent)return;
        SetHidden(s,r,true);
        Transform inner=r.transform;
        while(inner && !inner.name.StartsWith("turret_"))inner=inner.parent;
        if(!inner || inner.name!=socket.parent.name)return;
        int key=socket.GetInstanceID();
        if(s.Rigid.TryGetValue(key,out var existing) && existing.Visible)return;
        var filter=r.GetComponent<MeshFilter>();
        if(!filter || !filter.sharedMesh || filter.sharedMesh.name!="blast7")return;
        var obj=new GameObject("FAM_StockDoor_M240C");
        obj.layer=r.gameObject.layer;
        obj.transform.SetParent(socket,false);
        obj.transform.localRotation=Quaternion.Euler(0f,180f,0f);
        obj.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
        var copy=obj.AddComponent<MeshRenderer>();copy.sharedMaterials=r.sharedMaterials;
        s.Rigid[key]=(r,copy,socket);
    }

    private static bool StockRigid(Selected selected, Renderer renderer)
    {
        var t = renderer.transform;
        if(selected.Rebound.TryGetValue(renderer.GetInstanceID(),out var rebound) && rebound.Skin==renderer)return true;
        if(selected.Kind=="z11")
            return t.name=="FA cabin gun" && t.parent && t.parent.name=="FA cabin elevation" &&
                   t.parent.parent && t.parent.parent.name=="FA cabin station";
        if (selected.Kind=="helicopter")
        {
            if(t.name=="IDAP_M230")return t.GetComponent<MeshFilter>()?.sharedMesh?.name=="IDAP_M230";
            if(DoorSocket(t))return false;
            if (t.name == "M240C_box") return HasAncestor(t, "m240_vech");
            if (t.name != "Turret") return false;
            var skinned = t.GetComponent<SkinnedMeshRenderer>();
            return skinned && skinned.sharedMesh && skinned.sharedMesh.name == "Turret" &&
                skinned.sharedMesh.vertexCount == 1768 &&
                skinned.bones.Any(b => b && b.name == "helper" && HasAncestor(b, "turret_0")) &&
                skinned.bones.Any(b => b && b.name == "helper" && HasAncestor(b, "turret_1"));
        }
        if(selected.Kind=="k200" || selected.Kind=="zsd05")
            return (t.name=="MK19" || t.name=="box") && HasAncestor(t,"MK19_BOX") && HasAncestor(t,"weapon_0");
        if(selected.Kind=="vn3")return false;
        if(selected.Kind=="lynx")return false;
        if(selected.Kind=="panhard" || selected.Kind=="mrap")
        {
            var filter=t.GetComponent<MeshFilter>();
            if(filter && filter.sharedMesh)
            {
                var mesh=filter.sharedMesh.name;
                if(HasAncestor(t,"turret_0") && (mesh=="Browning_body" || mesh=="extracted_01" ||
                    mesh=="blast7" || mesh=="M2" || mesh=="MK19" || mesh=="box" ||
                    mesh=="Cylinder.004" || mesh=="Cylinder.005"))return true;
                return mesh=="M107" && HasAncestor(t,"turret_1");
            }
            var skin=t.GetComponent<SkinnedMeshRenderer>();
            if(!skin || !skin.sharedMesh)return false;
            var s=skin.sharedMesh.name;
            return (s=="turret" || s=="turret_1" || s=="turret_2" || s=="weapon") &&
                skin.bones.Any(b=>b && (b.name=="turret_0" || b.name=="weapon_0"));
        }
        if (t.name != "US_M2_Browning Unity 2k adaptation" && t.name != "M240C_coax" &&
            t.name != "extracted_01" && t.name != "tube" && t.name != "tube_2" && t.name != "javelin_crown")
            return false;
        return HasAncestor(t, "turret_0") && t.GetComponent<MeshFilter>();
    }

    private static void Keep(GameObject __0, Renderer __1, ref bool __result)
    {
        if (H.StationKeep.Off) return;
        try{
            if (!__result && __0 && __1 && Roots.TryGetValue(__0.GetInstanceID(), out var s) && s.Root == __0)
            {
                __result = StockRigid(s, __1);
                if(__result)H.StationKeep.Acted("kept renderer "+__1.name+" on "+__0.name);
            }
        }catch(Exception error){H.StationKeep.Fail(error);}
    }

    private static void After(GameObject __0, bool __result)
    {
        if(!__result || H.StationVisuals.Off)return;
        try{Refresh(__0);}catch(Exception error){H.StationVisuals.Fail(error);}
    }

    private static bool LynxArmed(Transform root) =>
        NativeStationResolver.HasTurret(root,2021282) || NativeStationResolver.HasTurret(root,2021286) ||
        NativeStationResolver.HasTurret(root,2021504) || NativeStationResolver.HasTurret(root,2021508);

    private static bool OptionBone(Transform __0,string __1,ref Transform __result)
    {
        if(H.StationBone.Off)return true;
        try{
            bool original=OptionBoneCore(__0,__1,ref __result);
            if(!original)H.StationBone.Acted("option bone "+__1+" -> "+(__result?__result.name:"null"));
            return original;
        }catch(Exception error){H.StationBone.Fail(error);return true;}
    }

    private static bool OptionBoneCore(Transform __0,string __1,ref Transform __result)
    {
        if(__1==null || !__1.StartsWith("FAO|",StringComparison.Ordinal) || !PivotDriver.Owns(__0))return true;
        if(__1!="FAO|stock" && !__1.StartsWith("FAO|lynx|FAG|",StringComparison.Ordinal) &&
            !__1.StartsWith("FAO|mk19|FAG|",StringComparison.Ordinal) &&
            !__1.StartsWith("FAO|rail|FAG|",StringComparison.Ordinal))return true;
        __result=null;
        if(!__0)return false;
        bool lynx=__1.StartsWith("FAO|lynx|",StringComparison.Ordinal);
        bool mk19=__1.StartsWith("FAO|mk19|",StringComparison.Ordinal);
        if(__1.StartsWith("FAO|rail|",StringComparison.Ordinal))
        {
            var rail=RailTag(__0,__1);
            GunPivot.TryResolve(__0,rail,out __result);
            return false;
        }
        Transform parent=__0;
        if((lynx||mk19) && GunPivot.TryResolve(__0,__1.Substring(9),out var calibrated) && calibrated)parent=calibrated;
        string label=lynx?"FA selectable Lynx station":mk19?"FA selectable machine gun":"FA replaced stock station";
        var marker=parent.Find(label);
        if(!marker){marker=new GameObject(label).transform;marker.SetParent(parent,false);}
        marker.gameObject.SetActive(lynx && LynxArmed(__0) || mk19 && !GrenadeLauncher(__0));
        __result=marker;
        return false;
    }

    internal static string RailTag(Transform root,string optionTag)
    {
        const string mount="id=2010902;root/body/turret_2/";
        if(NativeStationResolver.HasTurret(root,2010902))
            foreach(var member in new[]{"weapon_1","weapon_2","weapon_0"})
            {
                string node=mount+member;
                if(NativeStationResolver.TryFind(root,node,new Vector3(.38f,2.23f,-.86f),out var native) && native)
                    return "FAG|"+node+"|.38,2.23,-.86,.38,2.17,-.86|"+member;
            }
        return optionTag.Substring(9);
    }

    private static bool GrenadeLauncher(Transform root) =>
        NativeStationResolver.HasTurret(root,280) || NativeStationResolver.HasTurret(root,2020761);

    private static void LinkCabinPair(Selected s)
    {
        var driven=NativeStationResolver.TurretRoots(s.Root.transform,2009262);
        Transform first=null,second=null;
        if(driven.Count==1)
        {
            foreach(var r in s.Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!r || r.name!="M240C_box" || !r.gameObject.activeInHierarchy ||
                   !HasAncestor(r.transform,"m240_vech") || DoorSocket(r.transform))continue;
                var t=r.transform;
                while(t && t.name!="weapon_0")t=t.parent;
                if(!t || !t.parent)continue;
                if(t.parent==driven[0])first=t;else second=t;
            }
        }
        if(first && second)RotorMotion.RegisterTwinDoor(s.Root,first.parent,first,second.parent,second);
        else RotorMotion.RemoveTwinDoor(s.Root);
    }

    private static string Calibration(string kind) => kind switch {
        "panhard"=>".33,2.13,.21,.33,1.72,.21","mrap"=>"0,3.45,-.635,0,2.82,-.635",
        "k200"=>".66,2.19,.74,.65,1.97,.46","zsd05"=>"0.0100,2.6200,-1.4250,0.0000,2.2200,-1.7580",
        "vn3"=>"-.59,2.23,-.89,0,1.65,-.72",_=>null};

    private static Transform Calibrated(Selected s,Transform native)
    {
        string coords=Calibration(s.Kind);
        if(coords==null || !native)return native;
        var pitch=native.name.StartsWith("weapon_")?native:native.Find("weapon_0");
        if(!pitch)return native;
        var chain=new Stack<string>();
        for(var t=pitch;t && t!=s.Root.transform;t=t.parent)chain.Push(t.name);
        var path=s.Kind=="zsd05" ? "ids=2020759,2020761;root/body/turret_0/weapon_0" : string.Join("/",chain);
        var tag="FAG|"+path+"|"+coords+"|"+native.name;
        return GunPivot.TryResolve(s.Root.transform,tag,out var visual)&&visual?visual:native;
    }

    internal static Transform NativePitch(GameObject root,MeshRenderer renderer)
    {
        if(root && Roots.TryGetValue(root.GetInstanceID(),out var s) && s.Root==root)
            foreach(var p in s.Rigid.Values)if(p.Visible==renderer)return p.Source;
        return null;
    }

    private static bool Reposition(Selected s,Renderer r)
    {
        if(Calibration(s.Kind)==null)return false;
        var filter=r.GetComponent<MeshFilter>();
        if(filter && filter.sharedMesh)
        {
            var source=r.transform.parent;
            while(source && !source.name.StartsWith("weapon_"))source=source.parent;
            if(!source)return false;
            int id=r.GetInstanceID();
            if(!s.Rigid.TryGetValue(id,out var p) || !p.Visible)
            {
                var axis=Calibrated(s,source);
                if(axis==source)return false;
                var obj=new GameObject("FAM_StockWeapon_"+r.name);
                obj.layer=r.gameObject.layer;
                obj.transform.SetParent(r.transform,false);
                obj.transform.SetParent(source,true);
                obj.transform.SetParent(axis,false);
                obj.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                var copy=obj.AddComponent<MeshRenderer>();
                copy.sharedMaterials=r.sharedMaterials;
                s.Rigid[id]=(r,copy,source);
            }
            SetHidden(s,r,true);
            return true;
        }
        var skin=r.GetComponent<SkinnedMeshRenderer>();
        if(skin && (!s.Rebound.TryGetValue(r.GetInstanceID(),out var prior) || prior.Skin!=skin)){
            var bones=skin.bones;
            s.Rebound[r.GetInstanceID()]=(skin,bones.ToArray());
            for(int i=0;i<bones.Length;i++)if(bones[i])bones[i]=Calibrated(s,bones[i]);
            skin.bones=bones;
        }
        return false;
    }

    internal static void Refresh(GameObject __0)
    {
        if (!__0 || !Roots.TryGetValue(__0.GetInstanceID(), out var s) || s.Root != __0) return;
        if(s.Kind=="lynx")
        {
            bool armed=LynxArmed(__0.transform);
            foreach(var t in __0.GetComponentsInChildren<Transform>(true))
                if(t && t.name=="FA selectable Lynx station")t.gameObject.SetActive(armed);
            return;
        }
        if(s.Kind=="k200" || s.Kind=="zsd05")
            foreach(var t in __0.GetComponentsInChildren<Transform>(true))
                if(t && t.name=="FA selectable machine gun")t.gameObject.SetActive(!GrenadeLauncher(__0.transform));
        foreach(var p in s.Rigid.ToArray())
        {
            var v=p.Value;
            if(!v.Original || !v.Source){
                if(v.Visible)UnityEngine.Object.Destroy(v.Visible.gameObject);
                s.Rigid.Remove(p.Key);
            }
            else if(v.Visible)v.Visible.enabled=v.Original.enabled && v.Original.gameObject.activeInHierarchy;
        }
        foreach (var r in __0.GetComponentsInChildren<Renderer>(true))
        {
            if(!r)continue;
            if(s.Kind=="helicopter")
            {
                if(DoorSocket(r.transform) && (r.name=="Turret" || r.name=="M240C_box")) SetHidden(s,r,true);
                DoorGun(s,r);
            }
            if(StockRigid(s,r) && !Reposition(s,r))SetHidden(s,r,false);
        }
        if(s.Kind=="helicopter")LinkCabinPair(s);
        if (s.Kind!="fuchs" && s.Kind!="vn3") return;
        foreach (var item in s.Built.ToArray())
        {
            if (item.Value.Source && item.Value.Source.gameObject.activeInHierarchy) continue;
            foreach (var f in item.Value.Pieces)
                if (f) { UnityEngine.Object.Destroy(f.sharedMesh); UnityEngine.Object.Destroy(f.gameObject); }
            s.Built.Remove(item.Key);
        }
        foreach (var skin in __0.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!skin || !skin.gameObject.activeSelf || !skin.sharedMesh ||
                !NativeStationTriangles.Maps.TryGetValue(skin.sharedMesh.name, out var map) ||
                skin.sharedMesh.vertexCount != map.Vertices || s.Built.ContainsKey(skin.GetInstanceID())) continue;
            var pieces = Extract(s,skin, map.Ranges);
            if (pieces.Count != 0) s.Built[skin.GetInstanceID()] = (skin, pieces);
        }
    }

    // Stock module meshes have read/write disabled. Bake the selected module
    // at its current pose and keep only the triangles weighted to station bones.
    private static List<MeshFilter> Extract(Selected s,SkinnedMeshRenderer skin, int[] ranges)
    {
        var pieces = new List<MeshFilter>();
        var baked = new Mesh();
        try
        {
            skin.BakeMesh(baked, false);
            var bones = skin.bones;
            var materials = skin.sharedMaterials;
            foreach (var section in Enumerable.Range(0, ranges.Length / 4)
                         .GroupBy(i => (Material: ranges[i*4], Bone: ranges[i*4+1])))
            {
                var (material, bone) = section.Key;
                if (bone >= bones.Length || !bones[bone] || material >= materials.Length || material >= baked.subMeshCount) continue;
                var indices = baked.GetTriangles(material);
                var selected = new List<int>();
                foreach (var i in section)
                {
                    int offset = ranges[i*4+2], count = ranges[i*4+3];
                    if (offset + count > indices.Length) continue;
                    for (int j = offset; j < offset + count; ++j) selected.Add(indices[j]);
                }
                if (selected.Count == 0) continue;
                var mesh = UnityEngine.Object.Instantiate(baked);
                mesh.subMeshCount = 1;
                mesh.triangles = selected.ToArray();
                mesh.RecalculateBounds();
                var obj = new GameObject("FAM_StockStation_" + bones[bone].name);
                obj.layer = skin.gameObject.layer;
                obj.transform.SetParent(skin.transform, false);
                obj.transform.SetParent(bones[bone], true);
                obj.transform.SetParent(Calibrated(s,bones[bone]),false);
                var filter = obj.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial = materials[material];
                pieces.Add(filter);
            }
        }
        finally { UnityEngine.Object.Destroy(baked); }
        return pieces;
    }
}
