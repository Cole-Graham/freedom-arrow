using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

// Osama 5 Dec 2026 (thread 1567745029781454889): "the map is so small can we maybe have a menu option that allows you to choose a size? ...
// make sure it shifts other UI elements around the minimap" / "let's start with three sizes first". MINIMAP SIZE card in the Escape menu
// (EscapeMenuExtras) cycles 100 / 120 / 140 % (default 100 %; 100 / 150 / 200, default 150, until 5 Dec 21:0x), saved in UserData/FreedomArrow/minimap-size.txt.
// Layout read in game on 5 Dec (Vengeance, Dam, 1080 canvas units): MiniMap canvas MapBody 300x300 at (10,10), pivot bottom-left, holds the
// map images, unit dots (DynamicStuffImage), zones, camera box and click anchors, so scaling it scales all of them; PanelBG 351x194 behind it.
// HUD Canvas neighbours: MemorizedGroupsPanel (group numbers 1-0) right of the map, Map Markers Panel (ping buttons) and AlertsPanel above it.
// They move right / up by the map's growth. Bottom Panel (unit card) starts at x 702, clear of the 200 % map (x 10-610) and group column.
internal static class MinimapSize
{
    // Osama 5 Dec 21:0x "Lat said 120% and 140% are good, let's have those be the other 2 selections" / "no default is 100%": 100 / 120 / 140 %,
    // default 100 % (was 100 / 150 / 200, default 150).
    static readonly float[] Steps={1f,1.2f,1.4f};
    const float MapSide=300f;
    static int step=-1;
    static float next,applied=-1f;
    static bool off;
    static GameObject mapGo,hudGo;
    static readonly System.Collections.Generic.Dictionary<System.IntPtr,(Vector2 pos,Vector3 scale)> orig=new();
    static string File=>System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"FreedomArrow","minimap-size.txt");
    public static float Scale{get{if(step<0)Load();return Steps[step];}}
    public static string Label=>$"{Scale*100:0}%";
    static void Load()
    {
        step=0;   // default 100 % (Osama 5 Dec 21:0x "no default is 100%"; was 150 %) (Osama 5 Dec 17:1x "the minimap sweet spot is probably 150%"); a saved choice wins
        try{if(System.IO.File.Exists(File)&&float.TryParse(System.IO.File.ReadAllText(File).Trim(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var v)&&System.Array.IndexOf(Steps,v)>=0)step=System.Array.IndexOf(Steps,v);}   // an old 1.5 or 2 falls back to 100 %
        catch(System.Exception e){MelonLogger.Warning("FREEDOM_ARROW_MINIMAP_SIZE could not read "+File+": "+e.Message);}
    }
    public static void Cycle()
    {
        if(step<0)Load();
        step=(step+1)%Steps.Length;applied=-1f;next=0;
        try{System.IO.File.WriteAllText(File,Steps[step].ToString(System.Globalization.CultureInfo.InvariantCulture));}
        catch(System.Exception e){MelonLogger.Warning("FREEDOM_ARROW_MINIMAP_SIZE could not save: "+e.Message);}
    }
    public static void SceneChanged(){orig.Clear();mapGo=hudGo=null;applied=-1f;next=0;MinimapZones.SceneChanged();}
    public static void LateUpdate()
    {
        // Dev-only gate removed 6 Dec 22:5x: Osama "Please pack the minimap changes into the rc" (sign-off asked for on 5 Dec 23:2x).
        if(off||!Runtime.InBattle||Time.unscaledTime<next)return;
        next=Time.unscaledTime+0.5f;
        try
        {
            float k=Scale;
            if(mapGo==null||mapGo.WasCollected)mapGo=GameObject.Find("MiniMap");if(hudGo==null||hudGo.WasCollected)hudGo=GameObject.Find("HUD Canvas");
            var map=mapGo;var hud=hudGo;
            if(map==null||hud==null)return;
            int n=0;
            n+=Put(map.transform.Find("MapBody"),k,Vector2.zero,true);
            n+=Put(map.transform.Find("PanelBG"),k,Vector2.zero,true);
            float grow=(k-1f)*MapSide;
            n+=Put(hud.transform.Find("MemorizedGroupsPanel"),1f,new Vector2(grow,0f),false);
            n+=Put(hud.transform.Find("Map Markers Panel"),1f,new Vector2(0f,grow),false);
            n+=Put(hud.transform.Find("AlertsPanel"),1f,new Vector2(0f,grow),false);
            int zones=MinimapZones.Apply(map);   // real size, shape and angle since 28 Dec 2026; -1 = off, then the 1.6 x markers
            n+=zones>=0?zones:Zones(map.transform.Find("MapBody/MapContent/ObjectsContainer"));
            if(applied!=k){applied=k;DiagnosticLog.Write("minimap_size",new{scale=k,pieces=n});}
        }
        catch(System.Exception e){off=true;MelonLogger.Warning("FREEDOM_ARROW_MINIMAP_SIZE off for this session: "+e.Message);}
    }
    // Osama 5 Dec 17:0x "make sure the zones and units pop more clearly": objective markers (Minimap_ZoneRect/Circle, 18x18) at 1.6x, on top
    // of the map size. The game spawns them at mission load, so new ones are picked up on the next tick. Unit markers are drawn by the game's
    // compute shader into DynamicStuffImage; they grow only with the map size (halving MiniMapConfig.MapImageSize misplaces zones and units).
    const float ZoneScale=1.6f;
    static int Zones(Transform oc)
    {
        if(oc==null)return 0;int z=0;
        for(int i=0;i<oc.childCount;i++){var c=oc.GetChild(i);if(!c.name.StartsWith("Minimap_Zone"))continue;if(c.localScale.x!=ZoneScale)c.localScale=new Vector3(ZoneScale,ZoneScale,1f);z++;}
        return z;
    }
    // Scale about the piece's own pivot (MapBody/PanelBG: bottom-left) and/or move it from the position the game gave it.
    static int Put(Transform t,float k,Vector2 shift,bool scale)
    {
        var r=t?.GetComponent<RectTransform>();if(r==null)return 0;
        if(!orig.TryGetValue(r.Pointer,out var o)){o=(r.anchoredPosition,r.localScale);orig[r.Pointer]=o;}
        var pos=o.pos+shift;var sc=scale?o.scale*k:o.scale;
        if(r.anchoredPosition!=pos)r.anchoredPosition=pos;
        if(r.localScale!=sc)r.localScale=sc;
        return 1;
    }
}
