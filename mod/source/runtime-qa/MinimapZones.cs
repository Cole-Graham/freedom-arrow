using Il2CppBrokenArrow.Client.Ecs.MiniMap;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UI.Extensions;
namespace FreedomArrow;

// Lateralus 28 Dec 2026 (thread Lateralus UI): "improve the engine so that the zones are drawn on the minimap in a way that reflects their actual size and
// shape"; "the game already color codes the zones that are captured on the minimap, just keep the default behavior"; "account for round and oval shaped zones";
// "always use exactly to scale". So: no minimum size, no fill, no letters, the game's own colours.
// The game (MiniMapBehaviour.LoadObjectiveZones) puts one fixed 18 x 18 marker per zone at the zone's place and never sizes or turns it. Marker = Minimap_ZoneRect
// or Minimap_ZoneCircle: ZoneBg (dark, stretched to the marker) + ZoneImg (the frame). It colours the marker with MiniMapObject.ColorObject.color.
// Here the marker gets the zone's size and angle, and a line outline of even width takes the place of ZoneImg, also as ColorObject: the game colours it itself.
// Size = ObjectiveZoneData.Scale X/Z, the size that capture uses (OvalCapture.cs for ovals) and that the borders in the 3D view have. The marker is a child
// of the map's object layer, which the game turns with the minimap rotation option. No hook: MinimapSize calls Apply twice a second.
internal static class MinimapZones
{
    const float Line=1.2f;        // width in minimap units (300 = the whole map at 100 %)
    const int OvalPoints=32;
    sealed class Mark{public RectTransform Root;public Vector2 OldSize;public Quaternion OldTurn;public MiniMapObject Owner;public Graphic OldGraphic;public UILineRenderer Outline;public float W,H,Yaw;public bool Oval;}
    static readonly Dictionary<IntPtr,Mark> marks=new();
    static MiniMapBehaviour map;static bool off,said;
    public static void SceneChanged()   // a scene can also load in a match: a marker that still lives keeps its outline
    {
        foreach(var k in marks.Where(x=>x.Value.Root==null).Select(x=>x.Key).ToArray())marks.Remove(k);
        map=null;said=false;
    }
    // The zones drawn to scale, or -1 when this is off (MinimapSize then keeps its 1.6 x markers).
    public static int Apply(GameObject mapGo)
    {
        if(off)return -1;
        try
        {
            if(map==null||map.WasCollected)map=mapGo.GetComponentInChildren<MiniMapBehaviour>(true);
            var zones=map?._objectiveZones;if(zones==null)return 0;
            var o=map.GetMinimapPosition(Vector3.zero,false);
            float k=(map.GetMinimapPosition(new Vector3(1000f,0f,0f),false)-o).x/1000f;   // one scale for both axes
            if(!(k>0f)||!float.IsFinite(k))return 0;
            int n=0;
            foreach(var z in zones)
            {
                if(z==null||z.WasCollected||z.Data==null||z.MinimapObject==null)continue;
                Fit(z,k);n++;
            }
            if(!said&&n>0)
            {
                said=true;
                MelonLogger.Msg($"FREEDOM_ARROW_MINIMAP_ZONES {n} zones to scale ({k*1000f:0.##} map units per 1000)");
                DiagnosticLog.Write("minimap_zones",new{zones=n,scale=k,marks=marks.Values.Select(m=>new{m.W,m.H,m.Yaw,m.Oval}).ToArray()});
            }
            return n;
        }
        catch(Exception e)
        {
            off=true;
            foreach(var m in marks.Values)try{Undo(m);}catch{}
            marks.Clear();
            DiagnosticLog.Write("minimap_zones_failed",new{error=e.ToString()});
            MelonLogger.Error("FREEDOM_ARROW_MINIMAP_ZONES off for this session: the game's own square markers. "+e.Message);
            return -1;
        }
    }
    static void Fit(ObjectiveZoneScript z,float k)
    {
        var data=z.Data;var size=data.Scale;bool oval=data.ObjectiveZoneType==ObjectiveZoneType.Circle;
        float w=Mathf.Abs(size.X)*k,h=Mathf.Abs(size.Z)*k,yaw=z.transform.eulerAngles.y;
        var go=z.MinimapObject;
        if(!marks.TryGetValue(go.Pointer,out var m)||m.Root==null)
        {
            var root=go.GetComponent<RectTransform>();var owner=go.GetComponent<MiniMapObject>();var old=owner?.ColorObject;
            if(root==null||old==null)throw new InvalidOperationException("minimap marker without a colour object: "+go.name);
            var rt=new GameObject("FA Outline").AddComponent<RectTransform>();rt.SetParent(root,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0.5f,0.5f);rt.anchoredPosition=Vector2.zero;rt.sizeDelta=Vector2.zero;   // size 0: the points are plain marker units
            var line=rt.gameObject.AddComponent<UILineRenderer>();
            line.RelativeSize=false;line.LineList=false;line.LineCaps=false;line.LineThickness=Line;line.LineJoins=UILineRenderer.JoinType.Miter;
            line.raycastTarget=false;line.color=old.color;
            m=new Mark{Root=root,OldSize=root.sizeDelta,OldTurn=root.localRotation,Owner=owner,OldGraphic=old,Outline=line,W=-1f};
            marks[go.Pointer]=m;
            old.enabled=false;owner.ColorObject=line;root.localScale=Vector3.one;
        }
        if(Mathf.Abs(m.W-w)<0.01f&&Mathf.Abs(m.H-h)<0.01f&&Mathf.Abs(Mathf.DeltaAngle(m.Yaw,yaw))<0.05f&&m.Oval==oval)return;
        m.W=w;m.H=h;m.Yaw=yaw;m.Oval=oval;
        m.Root.sizeDelta=new Vector2(w,h);m.Root.localRotation=Quaternion.Euler(0f,0f,-yaw);   // yaw is clockwise from above, map up = +Z
        m.Outline.Points=Outline(w,h,oval);
    }
    // A closed outline. The line runs a little past its start, so that the first corner is closed too.
    static Il2CppStructArray<Vector2> Outline(float w,float h,bool oval)
    {
        int n=oval?OvalPoints:4;var p=new Vector2[n+2];
        for(int i=0;i<n;i++)
        {
            if(oval){float t=2f*Mathf.PI*i/n;p[i]=new Vector2(Mathf.Cos(t)*w/2f,Mathf.Sin(t)*h/2f);}
            else p[i]=new Vector2(i is 0 or 3?-w/2f:w/2f,i<2?-h/2f:h/2f);
        }
        p[n]=p[0];p[n+1]=Vector2.Lerp(p[0],p[1],oval?1f:0.5f);
        return new Il2CppStructArray<Vector2>(p);
    }
    static void Undo(Mark m)
    {
        if(m.Root==null)return;
        m.Root.sizeDelta=m.OldSize;m.Root.localRotation=m.OldTurn;
        if(m.OldGraphic!=null){if(m.Outline!=null)m.OldGraphic.color=m.Outline.color;m.OldGraphic.enabled=true;if(m.Owner!=null)m.Owner.ColorObject=m.OldGraphic;}
        if(m.Outline!=null)UnityEngine.Object.Destroy(m.Outline.gameObject);
    }
}
