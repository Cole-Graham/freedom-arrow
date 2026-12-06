using System.Collections.Generic;
using Il2CppBrokenArrow.Client.Ecs.Selection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace FAUnitAnimations;

internal static class PgzTracks
{
    private sealed class BeltMesh
    {
        internal MeshFilter Filter;
        internal Mesh Instance;
        internal Il2CppStructArray<Vector2> Original, Current;
    }

    private sealed class Belt
    {
        internal Transform Root, Mount;
        internal EntityBinder Binder;
        internal Vector3 PreviousPoint, PreviousForward;
        internal float Across, Phase, NextScan;
        internal bool HasSample;
        internal readonly List<BeltMesh> Meshes=new();
    }

    private static readonly Dictionary<(int,bool),Belt> Belts=new();
    private static readonly List<(int,bool)> Expired=new();
    // FAModels applies the model's 0.9 import scale to its source vertices.
    private const float UvPerMetre=-.703f/.9f;

    internal static bool Bind(Transform root,string tag,out Transform mount)
    {
        mount=null;
        bool left=tag=="FAT|pgz95|L";
        if((!left && tag!="FAT|pgz95|R") || !root)return false;
        var key=(root.GetInstanceID(),left);
        if(Belts.TryGetValue(key,out var existing) && existing.Root==root && existing.Mount && existing.Mount.IsChildOf(root)){
            mount=existing.Mount;
            existing.NextScan=0;
            return true;
        }
        mount=new GameObject(left?"FA left tread":"FA right tread").transform;
        var body=root.Find("root/body");
        mount.SetParent(body?body:root,false);
        Belts[key]=new Belt{Root=root,Mount=mount,Across=(left?-1:1)*1.635f*.9f};
        return true;
    }

    private static void FindMeshes(Belt b)
    {
        b.NextScan=Time.unscaledTime+1f;
        for(int i=b.Meshes.Count-1;i>=0;i--){
            var old=b.Meshes[i];
            if(old.Filter && old.Filter.sharedMesh==old.Instance)continue;
            if(old.Instance)Object.Destroy(old.Instance);
            b.Meshes.RemoveAt(i);
        }
        foreach(var f in b.Mount.GetComponentsInChildren<MeshFilter>(true)){
            if(!f || !f.sharedMesh || b.Meshes.Exists(m=>m.Filter==f))continue;
            // Different copies of the same vehicle may travel in opposite
            // directions. Their original cached FAM mesh must stay immutable.
            var original=f.sharedMesh;
            var uv=original.uv;
            if(uv==null || uv.Length==0)continue;
            var copy=Object.Instantiate(original);
            copy.name=original.name;
            copy.MarkDynamic();
            var m=new BeltMesh{Filter=f,Instance=copy,Original=uv,Current=copy.uv};
            b.Meshes.Add(m);
            f.sharedMesh=copy;
            SetPhase(m,b.Phase);
        }
    }

    private static void SetPhase(BeltMesh m,float phase)
    {
        var original=m.Original.AsSpan();
        var current=m.Current.AsSpan();
        for(int i=0;i<original.Length;i++){
            var uv=original[i];uv.y+=phase;current[i]=uv;
        }
        m.Instance.uv=m.Current;
    }

    internal static void Tick()
    {
        Expired.Clear();
        foreach(var p in Belts){
            var b=p.Value;
            if(!b.Root || !b.Mount){
                foreach(var m in b.Meshes)if(m.Instance)Object.Destroy(m.Instance);
                Expired.Add(p.Key);continue;
            }
            if(!b.Root.gameObject.activeInHierarchy || PivotDriver.IsArmory(b.Root)){
                b.HasSample=false;continue;
            }
            if(Time.unscaledTime>=b.NextScan){
                FindMeshes(b);
                if(!b.Binder)b.Binder=NativeStationResolver.BinderFor(b.Root)??b.Root.GetComponent<EntityBinder>();
            }
            if(!b.Binder || !b.Binder.TryGetEntity(out var unit) || !unit.IsAlive){
                b.HasSample=false;continue;
            }
            var point=b.Root.TransformPoint(new Vector3(b.Across,0,0));
            var forward=b.Root.forward;
            if(b.HasSample){
                var delta=point-b.PreviousPoint;
                float travel=Vector3.Dot(delta,(forward+b.PreviousForward).normalized);
                float worldScale=b.Root.TransformVector(Vector3.forward).magnitude;
                // Re-seating a pooled or teleported vehicle is not driving.
                if(delta.sqrMagnitude<Mathf.Pow(2f+60f*Time.unscaledDeltaTime,2) &&
                   Mathf.Abs(travel)>1e-6f && worldScale>1e-5f){
                    b.Phase=Mathf.Repeat(b.Phase+travel*UvPerMetre/worldScale,1f);
                    foreach(var m in b.Meshes)if(m.Instance)SetPhase(m,b.Phase);
                }
            }
            b.PreviousPoint=point;b.PreviousForward=forward;b.HasSample=true;
        }
        foreach(var key in Expired)Belts.Remove(key);
    }
}
