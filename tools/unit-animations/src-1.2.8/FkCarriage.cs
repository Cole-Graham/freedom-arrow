using System.Collections.Generic;
using System;
using UnityEngine;

namespace FAUnitAnimations;

// Each pair of FK missile banks shares its own vertical carriage. The
// original game directs each bank independently; this translates their
// mounts without changing either game's native aiming direction.
internal sealed class FkCarriage
{
    private readonly Transform root, inner, outer;
    private readonly Vector3 innerBore, outerBore;
    private static readonly Dictionary<int,FkCarriage> Sides = new();
    private static readonly List<int> Dead = new();
    private static readonly Dictionary<int,Mesh> FittedLugs = new();
    internal float Travel { get; private set; }
    internal Vector3 Displacement { get; private set; }

    // (fore-aft coordinate, height) of the lower metal surfaces. Each
    // section encloses the source mesh in all four LODs in FK mesh units.
    private static readonly Vector2[] Tube = {
        new(-1.492f,3.18f),new(-1.455f,3.045f),new(-.746f,3.015f),
        new(1.192f,3.015f),new(2.148f,3.027f),new(2.494f,3.045f),new(2.531f,3.18f)};
    private static readonly Vector2[] Bed = {
        new(-1.294f,2.849f),new(-1.270f,2.801f),new(-1.228f,2.768f),new(-1.176f,2.760f),
        new(-.601f,2.746f),new(.686f,2.714f),new(1.193f,2.763f),new(1.259f,2.819f)};
    // Only surfaces underneath the physical bank's lateral footprint.
    // The separate inboard latches end before the inner tube begins.
    private static readonly Vector2[][] Surfaces = {
        new Vector2[]{new(-6,2.275f),new(6,2.275f)},
        new Vector2[]{new(.348f,2.758f),new(1.955f,2.758f)},
        new Vector2[]{new(1.277f,2.933f),new(1.286f,2.951f),new(2.015f,2.951f),new(2.030f,2.752f)}
    };

    private FkCarriage(Transform owner,Transform inner,Transform outer)
    {
        root=owner;this.inner=inner;this.outer=outer;
        innerBore=inner.InverseTransformDirection(root.forward);
        outerBore=outer.InverseTransformDirection(root.forward);
    }
    internal static FkCarriage Resolve(Transform root,Transform inner,Transform outer)
    {
        var id=inner.GetInstanceID();
        if(!Sides.TryGetValue(id,out var found)||found.inner!=inner)
            Sides[id]=found=new FkCarriage(root,inner,outer);
        return found;
    }
    internal static void FitLugs(Transform owner)
    {
        foreach(var filter in owner.GetComponentsInChildren<MeshFilter>(true)){
            var mesh=filter.sharedMesh;
            if(!mesh || !mesh.name.StartsWith("FAM_m_fk2000s_",StringComparison.Ordinal) ||
               !mesh.name.Contains(":carriage_",StringComparison.Ordinal))continue;
            int id=mesh.GetInstanceID();
            if(FittedLugs.TryGetValue(id,out var fitted) && fitted==mesh)continue;
            var points=mesh.vertices;
            for(int i=0;i<points.Length;i++){
                var point=points[i];
                // Only the rear contact face of the low clevis reaches this
                // strip. Its pin bore, its front face, and the upper forks
                // all lie outside it. Seat the weld in the sloping shoe.
                if(point.y<2.50f && point.z<-.96f && point.z>-.995f){
                    point.z-=.052f;
                    points[i]=point;
                }
            }
            mesh.vertices=points;
            mesh.RecalculateBounds();
            FittedLugs[id]=mesh;
        }
        foreach(var item in FittedLugs)if(!item.Value)Dead.Add(item.Key);
        foreach(var id in Dead)FittedLugs.Remove(id);
        Dead.Clear();
    }
    internal static void Tick(bool binding)
    {
        foreach(var item in Sides){
            var side=item.Value;
            if(!side.root || !side.inner || !side.outer){Dead.Add(item.Key);continue;}
            if(!side.root.gameObject.activeInHierarchy)continue;
            side.Apply(binding);
        }
        foreach(var id in Dead)Sides.Remove(id);
        Dead.Clear();
    }
    private void Apply(bool binding)
    {
        Travel=0;
        Displacement=Vector3.zero;
        if(binding)return;
        var up=root.up;
        float sineA=Mathf.Clamp(Vector3.Dot(inner.TransformDirection(innerBore),up),-1,1);
        float sineB=Mathf.Clamp(Vector3.Dot(outer.TransformDirection(outerBore),up),-1,1);
        float lower=Mathf.Min(sineA,sineB);
        // Above three degrees every source has clearance at both ends.
        if(lower>.05234f)return;
        float cosineA=Mathf.Sqrt(1-sineA*sineA);
        float cosineB=Mathf.Sqrt(1-sineB*sineB);
        float cosineLower=sineA<=sineB?cosineA:cosineB;
        float lift=Mathf.Max(Section(Tube,sineA,cosineA),Section(Tube,sineB,cosineB));
        lift=Mathf.Max(lift,Section(Bed,lower,cosineLower));
        var eye=Turn(new Vector2(.563f,2.875f),lower,cosineLower);
        eye.y-=.077f;
        lift=Mathf.Max(lift,Required(new Vector2(-.844f,2.357f),eye));
        lift=Mathf.Max(lift,Required(eye,eye+new Vector2(.065f,0)));
        Travel=Mathf.Max(0,lift+.010f);
        Displacement=root.TransformVector(Vector3.up*(.9f*Travel));
        inner.position+=Displacement;
        outer.position+=Displacement;
    }
    private static Vector2 Turn(Vector2 p,float sine,float cosine)
    {
        float z=p.x+1.177f, y=p.y-2.900f;
        return new Vector2(-1.177f+z*cosine-y*sine,2.900f+y*cosine+z*sine);
    }
    private static float Section(Vector2[] section,float sine,float cosine)
    {
        var a=Turn(section[0],sine,cosine);
        float lift=float.NegativeInfinity;
        for(int i=1;i<section.Length;i++){
            var b=Turn(section[i],sine,cosine);
            lift=Mathf.Max(lift,Required(a,b));a=b;
        }
        return lift;
    }
    private static float Required(Vector2 a,Vector2 b)
    {
        if(a.x>b.x)(a,b)=(b,a);
        float lift=float.NegativeInfinity;
        foreach(var surface in Surfaces){
            for(int i=1;i<surface.Length;i++){
                var c=surface[i-1];var d=surface[i];
                float lo=Mathf.Max(a.x,c.x),hi=Mathf.Min(b.x,d.x);
                if(lo>hi)continue;
                float delta=b.x-a.x;
                float y0=delta<1e-6f?Mathf.Min(a.y,b.y):a.y+(lo-a.x)*(b.y-a.y)/delta;
                float y1=delta<1e-6f?y0:a.y+(hi-a.x)*(b.y-a.y)/delta;
                float slope=(d.y-c.y)/(d.x-c.x);
                lift=Mathf.Max(lift,Mathf.Max(c.y+(lo-c.x)*slope-y0,c.y+(hi-c.x)*slope-y1));
            }
        }
        return lift;
    }
}
