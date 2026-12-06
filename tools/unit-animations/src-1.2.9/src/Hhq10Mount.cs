using System;
using System.Collections.Generic;
using UnityEngine;

namespace FAUnitAnimations;

// The original HHQ-10 asset has two mounting feet, with no turntable under
// them, and an open central space for the back of the launcher to descend.
internal sealed class Hhq10Mount
{
    internal const float Lift = .20f;
    internal readonly Vector3 Bore;
    private int lastChildCount = -1;
    private int nextScan;
    private static readonly Dictionary<int,Mesh> Extended = new();
    private static readonly List<int> Dead = new();

    internal Hhq10Mount(Transform root, Transform pitch)
    {
        Bore = pitch.InverseTransformDirection(root.TransformDirection(new Vector3(0,.36397f,1).normalized));
    }

    internal void Update(Transform yaw, Transform pitch, Transform native)
    {
        var bore = pitch.TransformDirection(Bore);
        pitch.rotation = Quaternion.FromToRotation(bore,native.forward)*pitch.rotation;
        if(lastChildCount == yaw.childCount && Time.frameCount < nextScan)return;
        lastChildCount = yaw.childCount;
        nextScan = Time.frameCount + 30;
        foreach(var filter in yaw.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = filter.sharedMesh;
            if(!mesh || !mesh.name.StartsWith("FAM_m_hhq10_",StringComparison.Ordinal)
                || !mesh.name.EndsWith("|turret_0_0",StringComparison.Ordinal))continue;
            int id = mesh.GetInstanceID();
            if(Extended.TryGetValue(id,out var previous) && previous==mesh)continue;
            AddSeat(mesh);
            Extended[id]=mesh;
        }
        Dead.Clear();
        foreach(var entry in Extended)if(!entry.Value)Dead.Add(entry.Key);
        foreach(int id in Dead)Extended.Remove(id);
    }

    private static void AddSeat(Mesh mesh)
    {
        // Extend the existing yoke mesh. Its renderer, paint, material, LOD,
        // visibility and layer therefore apply to the complete pedestal.
        var vertices=new List<Vector3>(mesh.vertices);
        var normals=new List<Vector3>(mesh.normals);
        var uv=new List<Vector2>(mesh.uv);
        var tangents=new List<Vector4>(mesh.tangents);
        bool hasTangents=tangents.Count==vertices.Count;
        var indices=new List<int>(mesh.triangles);
        const float bottom=2.06415f-Lift;

        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3? d=null)
        {
            int at=vertices.Count;
            var n=Vector3.Cross(b-a,c-a).normalized;
            var tangent=(b-a).normalized;
            vertices.AddRange(new[]{a,b,c});
            if(d.HasValue)vertices.Add(d.Value);
            for(int i=0;i<(d.HasValue?4:3);i++)
            {
                normals.Add(n);
                if(hasTangents)tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,1));
            }
            // An inset rectangle from the lower panel on the source uprights.
            uv.AddRange(new[]{new Vector2(.051f,.399f),new Vector2(.105f,.399f),new Vector2(.105f,.425f)});
            indices.AddRange(new[]{at,at+1,at+2});
            if(d.HasValue)
            {
                uv.Add(new Vector2(.051f,.425f));
                indices.AddRange(new[]{at,at+2,at+3});
            }
        }
        void Shoe(Vector2[] contour,float top)
        {
            var floor=new Vector3[contour.Length];
            var cap=new Vector3[contour.Length];
            Vector3 mid=Vector3.zero;
            for(int i=0;i<contour.Length;i++)
            {
                floor[i]=new Vector3(contour[i].x,bottom,contour[i].y);
                cap[i]=new Vector3(contour[i].x,top,contour[i].y);
                mid+=cap[i];
            }
            mid/=cap.Length;
            var lower=new Vector3(mid.x,bottom,mid.z);
            for(int i=0;i<contour.Length;i++)
            {
                int j=(i+1)%contour.Length;
                Face(floor[i],cap[i],cap[j],floor[j]);
                Face(mid,cap[j],cap[i]);
                Face(lower,floor[i],floor[j]);
            }
        }
        var right=new[]{new Vector2(.806f,-2.111f),new Vector2(1.031f,-2.111f),
            new Vector2(1.430f,-1.949f),new Vector2(1.430f,-.936f),
            new Vector2(1.031f,-.773f),new Vector2(.806f,-.773f)};
        var left=new Vector2[right.Length];
        for(int i=0;i<right.Length;i++)
        {
            var p=right[right.Length-1-i];
            left[i]=new Vector2(-p.x-.0055f,p.y);
        }
        Shoe(right,2.0558f);
        Shoe(left,2.0558f);
        Shoe(new[]{new Vector2(-.812f,-.94f),new Vector2(.807f,-.94f),
            new Vector2(.807f,-.81f),new Vector2(-.812f,-.81f)},2.0128f);
        mesh.vertices=vertices.ToArray();
        mesh.normals=normals.ToArray();
        mesh.uv=uv.ToArray();
        if(hasTangents)mesh.tangents=tangents.ToArray();
        mesh.triangles=indices.ToArray();
        mesh.RecalculateBounds();
    }
}
