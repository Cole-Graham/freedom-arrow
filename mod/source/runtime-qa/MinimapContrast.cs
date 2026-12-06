using System.Runtime.InteropServices;
using Il2CppBrokenArrow.Client.Ecs.MiniMap;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;

// Osama 5 Dec 2026 (thread 1567745029781454889): "make the minimaps more readable ... I want more contrast", water "less blue since blue is
// for your own units" (slate teal picked), "apply this change to all maps". The play-area minimap (MiniMapBehaviour._mapImageActiveZone) is
// the map settings' MinimapImageColored sprite: four flat, faded classes over a dark panel (forest 95,123,49 a75; road 181,171,161 a148;
// building 136,140,126 a255; water 8,5,130 a45; open ground transparent). Once per texture this re-colours each pixel by its nearest class
// and scales its alpha (anti-aliased edges keep their shape), then swaps the RawImage texture. The grey image outside the play zone and the
// unit dots are unchanged. First palette preview: work/minimap-contrast-1205 (replaced 5 Dec 17:0x by the game hues below).
internal static class MinimapContrast
{
    // Osama 5 Dec 17:0x: "go back to default but ... Give the map more opacity but the units and zones stand out": the game's own colours, opacity raised
    // (forest 75 -> 150, roads 148 -> 215, water 45 -> 120 of 255; buildings already opaque). Checked in game on Vengeance 5 Dec.
    // 5 Dec 17:1x Osama "Why are the colors look so saturated ... I thought we went back to the original colors": at the higher opacity the game hues
    // read as saturated, so each hue is moved 55% toward its own grey (preview work/minimap-contrast-1205/Dam_desat.jpg, option C).
    // 5 Dec 17:2x Osama "try C for now but it really has to be a lot more see through ... I mean see through in game": same C hues, opacity lowered
    // (forest 95, roads 165, buildings 190, water 75 of 255), and the minimap's own dark backing (MapBG, alpha 0.63) and grey outside-zone image
    // (MapBW) at half alpha, so the battlefield shows through. Zone and unit markers are separate images and stay solid. Checked in game 5 Dec.
    // 5 Dec 17:5x Osama "units are still hard to see, I think the map needs to be darker and less contrast (bright and dark areas brought together
    // more)" / "but the zones are great": roads and buildings brought down toward the forest/ground value, all classes darker (preview
    // work/minimap-contrast-1205/Dam_dark.jpg). Zone markers and the see-through backing are unchanged.
    // 5 Dec 18:1x Osama "The map layer underneath still needs to be more see through do another step": class alphas x0.65 and the backing at
    // a quarter of the game's alpha (MapBG 0.63 -> 0.16). Checked in game on Vengeance 5 Dec (Dam, 150 %).
    // 5 Dec 23:2x Osama "Lat brought up a good point and that is the minimap should not have opacity, it should be solid, but we should make
    // our map almost greyscale so that the colors pop": every class opaque and near grey, and the minimap's backing (MapBG, game alpha 0.63)
    // made an opaque dark grey; the outside-zone image (MapBW) back to full alpha. Checked in game on Vengeance 5 Dec (Dam, 100 %).
    // 5 Dec 23:3x Osama "make the greyscale much darker" / "should be a dark grey so the colors pop against it": about half the brightness, and
    // the outside-zone image at half brightness too. Checked in game on Vengeance 5 Dec (Dam, 100 %).
    // 6 Dec 00:3x Osama "make it as dark as what we have now AND low contrast ... ready for deployment ... We should have no loss from our
    // original map image, it should just be filters": no class quantising any more. Per pixel: the original over a flat grey (Base), 85% toward
    // its own luminance (Sat 0.15), then a dark low-contrast linear map (out = Lift + Gain*v): every road, building and edge of the original stays,
    // only its brightness and colour change; output opaque. Same maths as work/minimap-filter-1206/filt.py (Dam: 20..59 of 255, mean 27).
    // 6 Dec 00:4x Osama/Lateralus liked a warmer, lighter, muted version: "we want low contrast, its the level of lighting we're differing about":
    // warm base, 35% colour kept, low contrast (Gain 0.45) and brightness halfway (Dam median 33 of 255; work/minimap-filter-1206/filt2.py).
    static readonly float[] Base={60f,56f,47f},GroundRgb={35f,33f,28f};
    const float Sat=1.5f,Gain=0.45f;   // 6 Dec 00:5x Osama "a bit more color again" (35% -> 100%); 01:4x 150% approved after the 5v5 shots ("this looks good as is")
    static readonly Color Outside=new Color(0.5f,0.5f,0.5f,1f);
    static void Solid()
    {
        var bg=map.transform.Find("MapBody/MapBG")?.GetComponent<Graphic>();if(bg!=null&&bg.color.a!=0f){var c=bg.color;c.a=0f;bg.color=c;}   // 6 Dec 01:0x: no backing; only the map itself is filled
        var bw=map.transform.Find("MapBody/MapContent/MapBW")?.GetComponent<Graphic>();if(bw!=null&&bw.color!=Outside)bw.color=Outside;
    }
    // Unit rim (5 Dec 18:2x-21:0x: copies of the unit image under it as a 1 px border) removed 6 Dec 00:0x, Osama "lets remove the white border";
    // the unit markers are the game's own again. History in git (commits 2eba03be..79607a1e).
    const float Every=1f;
    static float next;
    static Texture done;
    static System.IntPtr lastSrc;
    static Texture2D lastTex;
    static bool off;
    static MiniMapBehaviour map;
    public static void SceneChanged(){done=null;next=0;lastSrc=System.IntPtr.Zero;map=null;if(lastTex!=null)UnityEngine.Object.Destroy(lastTex);lastTex=null;}
    public static void LateUpdate()
    {
        if(!Runtime.DevBuild)return;   // Osama 5 Dec 23:2x "put it into the dev version but NOT LIVE until Lateralus or I checks off on it": dev builds only. Remove this gate on their sign-off.
        if(off||!Runtime.InBattle||Time.unscaledTime<next)return;
        next=Time.unscaledTime+Every;
        try
        {
            if(map==null||map.WasCollected)map=UnityEngine.Object.FindObjectOfType<MiniMapBehaviour>();   // one search per scene, not every second
            if(map==null)return;
            Solid();
            var img=map._mapImageActiveZone;
            var src=img?.texture;
            if(src==null||(done!=null&&src.Pointer==done.Pointer))return;
            if(src.Pointer==lastSrc&&lastTex!=null){img.texture=lastTex;done=lastTex;return;}   // the game put its own image back
            var sw=System.Diagnostics.Stopwatch.StartNew();
            var t=Recolour(src);
            if(lastTex!=null)UnityEngine.Object.Destroy(lastTex);
            lastSrc=src.Pointer;lastTex=t;img.texture=t;done=t;
            DiagnosticLog.Write("minimap_contrast",new{source=src.name,w=src.width,h=src.height,ms=sw.ElapsedMilliseconds});
        }
        catch(System.Exception e){off=true;MelonLogger.Warning("FREEDOM_ARROW_MINIMAP_CONTRAST off for this session: "+e.Message);}
    }
    static Texture2D Recolour(Texture src)
    {
        int w=src.width,h=src.height;
        var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var prev=RenderTexture.active;
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false,false){name="FA minimap "+src.name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        try
        {
            Graphics.Blit(src,rt);RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,w,h),0,0,false);
        }
        finally{RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);}
        var raw=tex.GetRawTextureData();int n=raw.Length;var p=new byte[n];
        Marshal.Copy(System.IntPtr.Add(raw.Pointer,4*System.IntPtr.Size),p,0,n);   // il2cpp array: data after the header
        // 6 Dec 01:0x Osama "can we please remove the side bars next to the map? we only want filling in where the actual map covers": the game's
        // image is square (Dam 1200x1200) with fully empty padding rows/columns around the map (Dam rows 200-999 used); the filter made that padding
        // opaque ground, shown as bars. Fully empty rows/columns at the edges stay empty. Checked in game on Vengeance 6 Dec.
        bool ColEmpty(int x){for(int y=0;y<h;y++)if(p[4*(y*w+x)+3]!=0)return false;return true;}
        bool RowEmpty(int y){for(int x=0;x<w;x++)if(p[4*(y*w+x)+3]!=0)return false;return true;}
        int x0=0,x1=w-1,y0=0,y1=h-1;
        while(x0<x1&&ColEmpty(x0))x0++;while(x1>x0&&ColEmpty(x1))x1--;while(y0<y1&&RowEmpty(y0))y0++;while(y1>y0&&RowEmpty(y1))y1--;
        float yb=(0.299f*Base[0]+0.587f*Base[1]+0.114f*Base[2])*(1f-Sat);var c=new float[3];
        for(int i=0;i<n;i+=4)
        {
            float al=p[i+3]/255f,y;
            for(int k=0;k<3;k++)c[k]=p[i+k]*al+Base[k]*(1f-al);
            y=(0.299f*c[0]+0.587f*c[1]+0.114f*c[2])*(1f-Sat);
            for(int k=0;k<3;k++)p[i+k]=(byte)System.Math.Clamp(GroundRgb[k]+Gain*((y+Sat*c[k])-(yb+Sat*Base[k]))+0.5f,0f,255f);
            int px=(i>>2)%w,py=(i>>2)/w;p[i+3]=(byte)(px<x0||px>x1||py<y0||py>y1?0:255);
        }
        tex.LoadRawTextureData((Il2CppStructArray<byte>)p);tex.Apply(false,true);
        return tex;
    }
}
