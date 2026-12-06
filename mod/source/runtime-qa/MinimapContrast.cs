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
    static readonly (byte r,byte g,byte b,float a)[] Src={(95,123,49,75),(181,171,161,148),(136,140,126,255),(8,5,130,45)};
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
    static readonly (byte r,byte g,byte b,float a)[] Dst={(17,19,17,255),(50,50,49,255),(38,38,37,255),(12,14,18,255)};
    static readonly Color Ground=new Color(22/255f,23/255f,22/255f,1f),Outside=new Color(0.5f,0.5f,0.5f,1f);
    static void Solid()
    {
        var bg=map.transform.Find("MapBody/MapBG")?.GetComponent<Graphic>();if(bg!=null&&bg.color!=Ground)bg.color=Ground;
        var bw=map.transform.Find("MapBody/MapContent/MapBW")?.GetComponent<Graphic>();if(bw!=null&&bw.color!=Outside)bw.color=Outside;
    }
    // 5 Dec 18:2x Osama "make the unit dots just a little bit bigger" / "the blue box gets blended into the rest of the map. Maybe it needs a sliver
    // of a border?": the unit markers are drawn by the game's compute shader into DynamicStuffImage (one RawImage), so eight black copies of that
    // image, offset 1.2 map units each way, sit under it: every marker gets a ~1 px dark rim. Checked in game on Vengeance 5 Dec (Dam, 150 %).
    // 5 Dec 19:1x Osama "the border is too thic, it should be white not black": offset halved to 0.6, and the copies drawn white. The image is
    // UI/Default (texture x tint), and a vertex tint cannot go above 1, so the copies use their own material with _Color 50: every channel of a
    // coloured marker saturates to white, alpha unchanged. Checked in game on Vengeance 5 Dec (Dam, 150 %).
    // 5 Dec 19:3x Osama "as thin as it can be and be on the outside of the box not the inside": the 300x300 unit image was drawn with bilinear
    // filtering, so each marker had a soft edge and the white showed through it, inside the box. The image is now point-filtered (crisp box
    // edge) and the copies move 0.67 map units = 1 screen pixel at 150 % on a 1080 canvas, so the rim is one pixel, outside. Checked in game 5 Dec.
    // 5 Dec 20:2x Osama "maybe the border should be a lighter gradient of the color": at each offset an opaque white copy with a copy in the
    // marker's own colour at half alpha over it, so the rim is a lighter shade of the unit colour (blue -> light blue, red -> light red).
    // 5 Dec 20:3x Osama "it looks entirely white": the first try had the white copy at half alpha on top, but its colour is x50 before blending,
    // so half alpha still gave white (measured 195,210,220). White underneath at full alpha is exact. Checked in game 5 Dec: rim 113,180,240.
    // 5 Dec 21:0x: with the 120 / 140 / 150 % sizes the offset is 1 / map scale map units, i.e. one screen pixel at every size (1080 canvas),
    // and the rim is rebuilt when the size changes.
    const float RimWhite=0.25f;
    static float rimScale;   // 5 Dec 20:5x Osama "still white for the most part": quarter of the way to white (rim 87,165,236 on blue)
    static Material rimMat;
    static void Rim()
    {
        var d=map.transform.Find("MapBody/MapContent/DynamicStuffImage");
        if(d==null)return;
        float k=MinimapSize.Scale,RimOffset=1f/k;
        if(d.parent.Find("FA unit rim")!=null)
        {
            if(rimScale==k)return;
            for(int i=d.parent.childCount-1;i>=0;i--){var o=d.parent.GetChild(i);if(o.name=="FA unit rim"){o.name="FA unit rim (old)";UnityEngine.Object.Destroy(o.gameObject);}}
        }
        rimScale=k;
        var at=d.GetComponent<RectTransform>().anchoredPosition;int i0=d.GetSiblingIndex();
        var tex=d.GetComponent<RawImage>()?.texture;if(tex!=null)tex.filterMode=FilterMode.Point;
        if(rimMat==null||rimMat.WasCollected){rimMat=new Material(d.GetComponent<Graphic>().materialForRendering){name="FA unit rim"};rimMat.SetColor("_Color",new Color(50f,50f,50f,1f));}
        foreach(var off in new[]{new Vector2(1,0),new Vector2(-1,0),new Vector2(0,1),new Vector2(0,-1),new Vector2(1,1),new Vector2(-1,-1),new Vector2(1,-1),new Vector2(-1,1)})
        {
            var g=UnityEngine.Object.Instantiate(d.gameObject,d.parent);g.name="FA unit rim";
            g.GetComponent<RectTransform>().anchoredPosition=at+off*RimOffset;
            var gr=g.GetComponent<Graphic>();if(gr!=null){gr.material=rimMat;gr.color=Color.white;}
            g.transform.SetSiblingIndex(i0);
            var c=UnityEngine.Object.Instantiate(d.gameObject,d.parent);c.name="FA unit rim";   // the unit colour at half alpha, over the white copy
            c.GetComponent<RectTransform>().anchoredPosition=at+off*RimOffset;
            var cg=c.GetComponent<Graphic>();if(cg!=null)cg.color=new Color(1f,1f,1f,1f-RimWhite);
            c.transform.SetSiblingIndex(i0+1);
        }
    }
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
            Rim();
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
        for(int i=0;i<n;i+=4)
        {
            if(p[i+3]==0)continue;
            int best=0,bd=int.MaxValue;
            for(int k=0;k<Src.Length;k++)
            {
                int d=System.Math.Abs(p[i]-Src[k].r)+System.Math.Abs(p[i+1]-Src[k].g)+System.Math.Abs(p[i+2]-Src[k].b);
                if(d<bd){bd=d;best=k;}
            }
            var o=Dst[best];
            p[i]=o.r;p[i+1]=o.g;p[i+2]=o.b;p[i+3]=(byte)System.Math.Min(255f,p[i+3]*o.a/Src[best].a);
        }
        tex.LoadRawTextureData((Il2CppStructArray<byte>)p);tex.Apply(false,true);
        return tex;
    }
}
