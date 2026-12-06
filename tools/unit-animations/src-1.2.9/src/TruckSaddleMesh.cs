using System;
using System.Collections.Generic;
using UnityEngine;

namespace FAUnitAnimations;

internal static class TruckSaddleMesh
{
    internal const float Lift=.50f;
    private static readonly Dictionary<int,Mesh> Done=new();
    private static readonly List<int> Expired=new();

    internal static void Fit(Transform saddle)
    {
        foreach(var filter in saddle.GetComponentsInChildren<MeshFilter>(true)){
            var mesh=filter.sharedMesh;
            if(!mesh || !mesh.name.StartsWith("FAM_m_hq22g_",StringComparison.Ordinal) ||
               !mesh.name.EndsWith("|saddle_0",StringComparison.Ordinal))continue;
            // Saddle vertices use the model origin. A delayed FAM section
            // can compensate for the already raised seat when parenting it.
            // Restore the authored offset for this renderer, including when
            // the same mesh is streamed again on a fresh instance.
            filter.transform.position=saddle.position;
            int id=mesh.GetInstanceID();
            if(Done.TryGetValue(id,out var previous) && previous==mesh)continue;
            Extend(mesh);
            Done[id]=mesh;
        }
        Expired.Clear();
        foreach(var item in Done)if(!item.Value)Expired.Add(item.Key);
        foreach(var id in Expired)Done.Remove(id);
    }

    private static void Extend(Mesh mesh)
    {
        var points=new List<Vector3>(mesh.vertices);
        var norms=new List<Vector3>(mesh.normals);
        var tex=new List<Vector2>(mesh.uv);
        var tangents=new List<Vector4>(mesh.tangents);
        bool hasTangents=tangents.Count==points.Count;
        var indices=new List<int>(mesh.triangles);
        Vector2 paint=tex[0];
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
            int first=points.Count;
            Vector3 n=Vector3.Cross(b-a,c-a).normalized, t=(b-a).normalized;
            points.AddRange(new[]{a,b,c,d});
            for(int j=0;j<4;j++){
                norms.Add(n); tex.Add(paint);
                if(hasTangents)tangents.Add(new Vector4(t.x,t.y,t.z,1));
            }
            indices.AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
        }
        foreach(float side in new[]{-1f,1f}){
            float cx=side*.041f, cz=-4.166f;
            Vector3[] lower=new Vector3[4],upper=new Vector3[4];
            float bed=mesh.name.Contains("_l2_")?1.626f:1.699f;
            for(int i=0;i<4;i++){
                float sx=i<2?-1:1,sz=i==0 || i==3?-1:1;
                lower[i]=new Vector3(cx+sx*.030f,bed-Lift,cz+sz*.055f);
                upper[i]=new Vector3(cx+sx*.027f,1.810f,cz+sz*.042f);
            }
            for(int i=0;i<4;i++){
                int j=(i+1)%4;
                Quad(lower[i],lower[j],upper[j],upper[i]);
            }
            Quad(upper[0],upper[1],upper[2],upper[3]);
            Quad(lower[3],lower[2],lower[1],lower[0]);
        }
        // The middle opening between the four canisters remains free through
        // the sweep. The cross-pin meets both original bearing sleeves.
        var beam=new Vector3[8];
        for(int i=0;i<8;i++)beam[i]=new Vector3((i&4)!=0?.334f:-.334f,
            (i&2)!=0?1.824f:1.798f,(i&1)!=0?-4.153f:-4.179f);
        Quad(beam[0],beam[1],beam[3],beam[2]); Quad(beam[4],beam[6],beam[7],beam[5]);
        Quad(beam[0],beam[4],beam[5],beam[1]); Quad(beam[2],beam[3],beam[7],beam[6]);
        Quad(beam[0],beam[2],beam[6],beam[4]); Quad(beam[1],beam[5],beam[7],beam[3]);
        mesh.vertices=points.ToArray(); mesh.normals=norms.ToArray(); mesh.uv=tex.ToArray();
        if(hasTangents)mesh.tangents=tangents.ToArray();
        mesh.triangles=indices.ToArray();
        mesh.RecalculateBounds();
    }
}
