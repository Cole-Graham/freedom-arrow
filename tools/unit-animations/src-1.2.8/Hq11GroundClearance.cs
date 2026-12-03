using System;
using System.Collections.Generic;
using UnityEngine;

namespace FAUnitAnimations;

// The authored vertical bank reaches the rear tire's contact patch at rest.
// On the Buk donor's elevation cycle the lower corners can cross that plane.
internal sealed class Hq11GroundClearance
{
    private sealed class Level
    {
        internal Renderer Bank;
        internal Transform Tire;
        internal List<Vector3> Sole = new();
        internal List<Vector3> Tread = new();
    }

    private readonly Dictionary<string,Level> levels = new();
    private int nextScan;
    internal void Invalidate()
    {
        levels.Clear();
        nextScan=0;
    }

    private static float Cross(Vector3 a,Vector3 b,Vector3 c) =>
        (b.z-a.z)*(c.y-a.y)-(b.y-a.y)*(c.z-a.z);

    private static List<Vector3> Profile(List<Vector3> vertices,bool full)
    {
        // The rack elevates around its transverse axis. The rolling tire also
        // needs the upper chain because any tread segment can reach the road.
        vertices.Sort((a,b)=>a.z!=b.z?a.z.CompareTo(b.z):a.y.CompareTo(b.y));
        var hull=new List<Vector3>();
        foreach(var p in vertices)
        {
            while(hull.Count>=2 && Cross(hull[^2],hull[^1],p)<=0)hull.RemoveAt(hull.Count-1);
            hull.Add(p);
        }
        if(full && hull.Count>1){
            int lower=hull.Count;
            for(int i=vertices.Count-2;i>=0;i--){
                var p=vertices[i];
                while(hull.Count>lower && Cross(hull[^2],hull[^1],p)<=0)hull.RemoveAt(hull.Count-1);
                hull.Add(p);
            }
            hull.RemoveAt(hull.Count-1);
        }
        return hull;
    }

    private static float Lowest(Matrix4x4 matrix,List<Vector3> points)
    {
        float minimum=float.PositiveInfinity;
        foreach(var point in points)minimum=Mathf.Min(minimum,matrix.MultiplyPoint3x4(point).y);
        return minimum;
    }

    private void Collect(Transform root,Transform pitch)
    {
        foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh=f.sharedMesh;
            if(!mesh)continue;
            string name=mesh.name;
            if(!name.StartsWith("FAM_m_hq11_",StringComparison.Ordinal))continue;
            int split=name.IndexOf(".fam_",StringComparison.Ordinal);
            if(split<0)continue;
            bool tire=name.Contains("_FAA|root/R007/RR007|",StringComparison.Ordinal);
            bool bank=name.Contains("|weapon_0_",StringComparison.Ordinal) && f.transform.IsChildOf(pitch);
            if(!tire && !bank)continue;
            var key=name.Substring(0,split);
            if(!levels.TryGetValue(key,out var level))levels[key]=level=new Level();
            if(bank)
            {
                var renderer=f.GetComponent<Renderer>();
                if(!renderer)continue;
                if(!level.Bank)level.Bank=renderer;
                // Every FAM part in this rigid group shares the original
                // model-space vertex coordinates and its pitch transform.
                foreach(var p in mesh.vertices)level.Sole.Add(p);
            }
            else {
                if(!level.Tire)level.Tire=f.transform;
                foreach(var p in mesh.vertices)level.Tread.Add(p);
            }
        }
        var incomplete=new List<string>();
        foreach(var entry in levels)
        {
            var level=entry.Value;
            if(!level.Bank || !level.Tire || level.Sole.Count==0 || level.Tread.Count==0)incomplete.Add(entry.Key);
            else {
                level.Sole=Profile(level.Sole,false);
                level.Tread=Profile(level.Tread,true);
            }
        }
        foreach(var key in incomplete)levels.Remove(key);
        nextScan=Time.frameCount+60;
    }

    internal void Apply(Transform root,Transform yaw,Transform pitch)
    {
        if(levels.Count==0 && Time.frameCount>=nextScan)Collect(root,pitch);
        float lift=0;
        var worldToModel=root.worldToLocalMatrix;
        foreach(var level in levels.Values)
        {
            if(!level.Bank || !level.Tire || level.Sole.Count==0 || !level.Bank.enabled ||
               level.Bank.forceRenderingOff || !level.Bank.gameObject.activeInHierarchy)continue;
            float minimum=Lowest(worldToModel*level.Bank.transform.localToWorldMatrix,level.Sole);
            float contact=Lowest(worldToModel*level.Tire.localToWorldMatrix,level.Tread);
            lift=Mathf.Max(lift,contact+.001f-minimum);
        }
        // Move the lower yoke, slew ring, and trunnion together. The separate
        // forward radar mast and the entire chassis retain their native pose.
        if(lift>0)yaw.position+=root.TransformVector(new Vector3(0,lift,0));
    }
}
