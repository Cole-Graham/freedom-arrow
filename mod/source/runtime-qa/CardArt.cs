using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Battle unit card art (Lateralus 10 Dec 2026 17:0x, thread Lateralus: "look good, go ahead and run all of them"; samples approved 16:5x).
// The battle unit card (HUDUnitInfo) shows <portrait>_BASIC (_unitImageBase: the unit cut out, grey, on transparent) and, on mouse-over,
// <portrait>_HOVER (_unitImageHover: the colour picture in a soft oval); vanilla lines the two up on one 816x548 frame (US FORECON, M3A2_CFV).
// FA cards used the full rectangular card picture for both. For every card picture with an embedded cut-out mask (icons/<name>.mask.png,
// tools/icons-src/card_art_masks.py, rembg isnet-general-use) this builds both images from the card picture the first time a card asks,
// so the DLL carries one small grey mask per unit instead of two more pictures:
// - _BASIC: luminance stretched over the unit (2nd..99th percentile -> 35..250, gamma 0.85), alpha = mask; a unit cut by the frame
//   bottom (infantry) fades out over its lowest 22%.
// - _HOVER: the colour picture inside an oval around the unit (radii 62%/72% of the unit box, capped at 47%/42% of the frame, at least
//   34%/30%; 40 px inset, ~28 px soft edge), with the same bottom fade.
// Called from CardIcons.Seed (IconsLoader.LoadSprite / LoadSpriteAsync prefixes, already installed); no new game hook. Logs its install
// count, the first 3 images and every 25th, and its first error, after which it turns itself off (CardIcons then shows the card picture).
static class CardArt
{
    const int W=816,H=548;
    static readonly Dictionary<string,(string card,string mask,bool basic)> variants=new();
    static readonly Dictionary<string,Sprite> made=new();
    static int count;
    static bool broken;
    public static int Variants=>variants.Count;
    public static bool Has(string address)=>!broken&&address!=null&&variants.ContainsKey(address);

    // cardResource: embedded name of the card picture ("FreedomArrow.icons.X-Portrait.png"/".jpg"); aliases: the _BASIC/_HOVER addresses.
    public static void Register(string cardResource,string basicAddress,string hoverAddress)
    {
        var stem=cardResource.Substring(0,cardResource.LastIndexOf('.'));
        var mask=stem+".mask.png";
        if(typeof(CardArt).Assembly.GetManifestResourceInfo(mask)==null)return;
        variants[basicAddress]=(cardResource,mask,true);
        variants[hoverAddress]=(cardResource,mask,false);
    }

    public static Sprite Get(string address)
    {
        if(made.TryGetValue(address,out var s)&&s!=null)return s;
        try
        {
            var (card,mask,basic)=variants[address];
            s=made[address]=Build(card,mask,basic,address);
            if(++count<=3||count%25==0)MelonLogger.Msg($"FREEDOM_ARROW_CARD_ART {address} made ({count} so far)");
            return s;
        }
        catch(Exception x)
        {
            broken=true;
            MelonLogger.Error("FREEDOM_ARROW_CARD_ART_FAILED: off for this session; battle cards show the card picture. "+address+": "+x.Message);
            return null;
        }
    }

    static byte[] Bytes(string resource)
    {
        using var st=typeof(CardArt).Assembly.GetManifestResourceStream(resource)??throw new InvalidOperationException("missing "+resource);
        using var m=new MemoryStream();st.CopyTo(m);return m.ToArray();
    }
    static Color32[] Pixels(string resource,out int w,out int h)
    {
        var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try
        {
            if(!ImageConversion.LoadImage(t,(Il2CppStructArray<byte>)Bytes(resource),false))throw new InvalidOperationException("did not decode: "+resource);
            w=t.width;h=t.height;var p=t.GetPixels32();var a=new Color32[p.Length];for(int i=0;i<a.Length;i++)a[i]=p[i];return a;
        }
        finally{UnityEngine.Object.Destroy(t);}
    }

    static Sprite Build(string card,string mask,bool basic,string address)
    {
        var src=Pixels(card,out int sw,out int sh);
        var mp=Pixels(mask,out int mw,out int mh);
        // Both resampled to the 816x548 frame by nearest pixel; Unity rows run bottom-up, image row r = H-1-y.
        var rgb=new Color32[W*H];var m=new float[W*H];
        for(int y=0;y<H;y++)for(int x=0;x<W;x++)
        {
            rgb[y*W+x]=src[(y*sh/H)*sw+x*sw/W];
            m[y*W+x]=mp[(y*mh/H)*mw+x*mw/W].r/255f;
        }
        int x0=W,x1=-1,r0=H,r1=-1;var hist=new int[256];int n=0;var cols=new int[W];var rows=new int[H];
        for(int y=0;y<H;y++)for(int x=0;x<W;x++)
        {
            int i=y*W+x;if(m[i]<=0.5f)continue;
            int r=H-1-y;if(x<x0)x0=x;if(x>x1)x1=x;if(r<r0)r0=r;if(r>r1)r1=r;
            cols[x]++;rows[r]++;
            var c=rgb[i];hist[(int)Math.Round(0.299*c.r+0.587*c.g+0.114*c.b)]++;n++;
        }
        if(n==0)throw new InvalidOperationException("empty mask "+mask);
        // Lateralus 28 Dec 2026 ("some of these seem off-center from the actual vehicle"): the oval was centred on the outermost points, so an antenna pulled
        // it up and a gun barrel to the side, and a tall antenna alone faded the wheels. For a unit that stands free in the frame the oval and the fade
        // now follow its body: the columns and rows that hold a fair part of it. A unit cut by the frame (nearly every squad) keeps the first rule.
        bool cut=r1>=H-3||x0<=2||x1>=W-3;
        int b0=x0,b1=x1,t0=r0,t1=r1;
        if(!cut){Body(cols,0.14f,out b0,out b1);Body(rows,0.15f,out t0,out t1);}
        // bottom fade for a unit cut by the frame bottom or taller than 60% of it
        var fade=new float[H];for(int r=0;r<H;r++)fade[r]=1f;
        if(r1>=H-3||(t1-t0)>H*0.6f)
        {
            float f0=t1-(t1-t0)*0.22f;
            for(int r=0;r<H;r++)if(r>=f0)fade[r]=(float)Math.Pow(Math.Clamp((t1-r)/Math.Max(1f,t1-f0),0f,1f),1.5);
        }
        var outp=new Il2CppStructArray<Color32>(W*H);
        if(basic)
        {
            int lo=Pct(hist,n,0.02),hi=Pct(hist,n,0.99);float span=Math.Max(1,hi-lo);
            for(int y=0;y<H;y++)for(int x=0;x<W;x++)
            {
                int i=y*W+x;var c=rgb[i];
                double l=(0.299*c.r+0.587*c.g+0.114*c.b-lo)/span;l=Math.Clamp(l,0,1);
                byte g=(byte)Math.Round(Math.Pow(l,0.85)*215+35);
                byte a=(byte)Math.Round(Math.Clamp(m[i]*fade[H-1-y],0f,1f)*255);
                outp[i]=a==0?new Color32(255,255,255,0):new Color32(g,g,g,a);
            }
        }
        else
        {
            float cx=(x0+x1)/2f,cy=(r0+r1)/2f,bw=x1-x0,bh=r1-r0;
            float rx=Math.Min(W*0.47f,Math.Max(bw*0.62f,W*0.34f)),ry=Math.Min(H*0.42f,Math.Max(bh*0.72f,H*0.30f));
            cx=Math.Min(Math.Max(cx,rx+10),W-rx-10);cy=Math.Min(Math.Max(cy,ry+10),H-ry-10);
            if(!cut)
            {
                // at most 55 px from the middle of the whole unit, so a long wing stays in the light
                float mid=(x0+x1)/2f;cx=Math.Clamp((b0+b1)/2f,mid-55f,mid+55f);cy=(t0+t1)/2f;
                rx=Math.Min(Math.Min(Math.Max((b1-b0)*0.68f,W*0.38f),W*0.47f),Math.Min(cx,W-cx)-8f);
                ry=Math.Min(Math.Min(Math.Max((t1-t0)*0.90f,H*0.36f),H*0.42f),Math.Min(cy,H-cy)-8f);
            }
            float ex=rx-40,ey=ry-40;const float soft=28f;
            for(int y=0;y<H;y++)for(int x=0;x<W;x++)
            {
                int i=y*W+x,r=H-1-y;
                // distance (px, approx.) outside the ellipse edge; smooth 0..1 over +-2 soft
                float dx=(x-cx)/ex,dy=(r-cy)/ey;float d=(float)Math.Sqrt(dx*dx+dy*dy);
                float px=(d-1f)*Math.Min(ex,ey);
                float a=Math.Clamp(0.5f-px/(4f*soft),0f,1f);a=a*a*(3-2*a);
                if(!cut)a=Math.Max(a,m[i]);   // barrel, antenna and wing tips stay whole outside the oval, as in the game's own pictures
                a*=fade[r];var c=rgb[i];
                outp[i]=new Color32(c.r,c.g,c.b,(byte)Math.Round(a*255));
            }
        }
        var tex=new Texture2D(W,H,TextureFormat.RGBA32,false){name=address,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        tex.SetPixels32(outp);tex.Apply(false);tex.Compress(true);tex.Apply(false,true);tex.hideFlags=HideFlags.HideAndDontSave;
        var sprite=Sprite.Create(tex,new Rect(0,0,W,H),new Vector2(0.5f,0.5f),100f);
        sprite.name=address;sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprite;
    }
    // first and last line that holds at least this share of the fullest one
    static void Body(int[] lines,float share,out int first,out int last)
    {
        int need=Math.Max(1,(int)Math.Ceiling(lines.Max()*share));
        first=Array.FindIndex(lines,v=>v>=need);last=Array.FindLastIndex(lines,v=>v>=need);
    }
    static int Pct(int[] hist,int n,double q)
    {
        long want=(long)Math.Ceiling(n*q),acc=0;
        for(int v=0;v<256;v++){acc+=hist[v];if(acc>=want)return v;}
        return 255;
    }
}
