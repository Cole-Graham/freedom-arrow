using Il2CppBrokenArrow.Client.Ecs.Shop.UI;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Tooltip;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Sold planes that are still paying back, as rings in the top bar right of the player's points (Lateralus 27 Dec 2026, thread 1568104480459722894: "a segmented green circle
// around them that follows the remaining time, with each segment representing 1 minute. Each plane should use its own icon", "similar aesthetic ... as the IFV-style supply
// indicator we designed (but only use green for the segments)", then "design 1 with A"; mock-up work/refund-ring-1227). It replaces the F-15C icon with "+N".
// - Row: the points a minute from all sold planes first, then one ring a plane, the oldest sale first. Rings that do not fit before the player pictures count in a "+N" at the end.
// - Ring: as many segments as the refund has minutes; the green runs out clockwise from the top. Colours, outline and dividers of SupplyBar.cs.
// - Mouse over a ring: the plane, its points a minute, what is left and the time (the game's own tooltip, as KdIncomeHud).
// Native uGUI under the parent of the shop button's income text, sized from that text, so it follows resolution and UI scale. No hook of its own: ShopHud -> PlaneSale.Hud.
static class RefundRings
{
    internal struct Refund{public int Id;public string Icon,Name;public float Amount,Paid,Left,Seconds;}
    // 1440p pixels of the mock-up; the income text is TextPx tall there (measured on a 1440p screenshot: digits 11 px high)
    const float TextPx=15.3f,Size=66,Band=8,Outline=1,Divider=3,Gap=9,IconWidth=46,FromPoints=48,NumberWidth=44,NumberGap=12,MiddleBlock=395;
    static readonly Color Green=new(0.165f,0.749f,0.4f,1f),Used=new(0.204f,0.22f,0.235f,0.92f),Back=new(0.03f,0.04f,0.047f,0.51f);   // green = SupplyBar.Fill
    sealed class Ring{public GameObject Root;public RectTransform Rt;public Image Fill;public UiTooltip Tip;public float Shown=-1;public int Second=-1;}
    static readonly Dictionary<int,Ring> rings=new();
    static RectTransform row;static MainShopButtonUI owner;static TextMeshProUGUI number,more;static string numberText,moreText;
    static Sprite disc,outer,inner;static int spritePx;static float unit;static bool broken,said;static int missing;
    public static void SceneChanged(){rings.Clear();row=null;owner=null;number=more=null;numberText=moreText=null;}
    // each frame of a match, from PlaneSale.Hud; list = this player's running refunds, oldest first
    internal static void Draw(MainShopButtonUI button,List<Refund> list)
    {
        if(broken)return;
        try
        {
            if(list.Count==0){if(row!=null&&row.gameObject.activeSelf){Trim(list);row.gameObject.SetActive(false);}return;}
            var inc=button._incomeText;var score=button._scoreText;if(inc==null||score==null)return;
            if(row==null||owner==null||owner.Pointer!=button.Pointer)Make(button,inc);
            if(!row.gameObject.activeSelf)row.gameObject.SetActive(true);
            int fit=Place(inc,score),n=Math.Min(list.Count,fit);
            float perMin=0;foreach(var r in list)perMin+=r.Amount/r.Seconds*60f;
            Set(number,ref numberText,"+"+Mathf.RoundToInt(perMin),(FromPoints+NumberWidth)*unit,true);
            float x=FromPoints+NumberWidth+NumberGap;
            for(int i=0;i<n;i++,x+=Size+Gap)
            {
                if(!rings.TryGetValue(list[i].Id,out var ring))rings[list[i].Id]=ring=MakeRing(list[i]);
                var at=new Vector2(x*unit,0);if(ring.Rt.anchoredPosition!=at)ring.Rt.anchoredPosition=at;
                Update(ring,list[i]);
            }
            if(rings.Count>n)Trim(list.GetRange(0,n));   // paid back, or no room any more
            bool over=list.Count>n;if(more.gameObject.activeSelf!=over)more.gameObject.SetActive(over);
            if(over)Set(more,ref moreText,"+"+(list.Count-n),(x-Gap+6)*unit,false);
        }
        catch(Exception e)
        {
            broken=true;try{if(row!=null)row.gameObject.SetActive(false);}catch{}
            DiagnosticLog.Write("refund_rings_failed",new{error=e.ToString()});MelonLogger.Error("FREEDOM_ARROW_REFUND_RINGS_FAILED: no refund rings this session, the points are still paid. "+e.Message);
        }
    }
    static void Trim(List<Refund> keep)
    {
        foreach(int id in rings.Keys.ToList())if(!keep.Exists(r=>r.Id==id)){var g=rings[id].Root;if(g!=null)UnityEngine.Object.Destroy(g);rings.Remove(id);}
    }
    static void Make(MainShopButtonUI button,TextMeshProUGUI inc)
    {
        if(row!=null)UnityEngine.Object.Destroy(row.gameObject);
        rings.Clear();numberText=moreText=null;spritePx=0;owner=button;
        row=Node("FA_RefundRings",inc.transform.parent);row.pivot=new Vector2(0f,0.5f);row.sizeDelta=Vector2.zero;
        number=Label(inc,"Income");more=Label(inc,"More");more.gameObject.SetActive(false);
    }
    static RectTransform Node(string name,Transform parent)
    {
        var rt=new GameObject(name).AddComponent<RectTransform>();rt.SetParent(parent,false);rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0.5f,0.5f);return rt;
    }
    static TextMeshProUGUI Label(TextMeshProUGUI like,string name)
    {
        var go=UnityEngine.Object.Instantiate(like.gameObject,row);go.name=name;var t=go.GetComponent<TextMeshProUGUI>();t.raycastTarget=false;t.enableWordWrapping=false;t.text="";go.SetActive(true);return t;
    }
    // text with its right (or left) edge at x, on the middle line of the row
    static void Set(TextMeshProUGUI t,ref string last,string text,float x,bool right)
    {
        string key=text+"|"+x;if(key==last)return;last=key;t.text=text;t.ForceMeshUpdate();
        var r=t.rectTransform;var b=t.textBounds;r.localPosition=new Vector3(x-(right?b.max.x:b.min.x)*r.localScale.x,-b.center.y*r.localScale.y,0f);
    }
    // the row starts at the right edge of the points (both numbers end there) on the middle line between them; returns how many rings fit before the player pictures
    static int Place(TextMeshProUGUI inc,TextMeshProUGUI score)
    {
        var ir=inc.rectTransform;var sr=score.rectTransform;var canvas=inc.canvas.rootCanvas;
        float u=inc.fontSize*ir.localScale.x/TextPx,px=u*row.lossyScale.x/canvas.transform.lossyScale.x*canvas.scaleFactor;   // px = screen pixels for one 1440p pixel
        if(!(px>0f)||float.IsInfinity(px))throw new InvalidOperationException($"no size for the row: font {inc.fontSize}, scale {canvas.scaleFactor}");
        int sprite=Math.Max(24,Mathf.RoundToInt(Size*px));
        if(sprite!=spritePx||Mathf.Abs(u-unit)>1e-4f)
        {
            unit=u;spritePx=sprite;float line=Math.Max(1f,Mathf.Round(Outline*px)),r=sprite/2f,band=Band*px;
            Free(ref disc);Free(ref outer);Free(ref inner);disc=Circle(sprite,0,r-band+0.5f);outer=Circle(sprite,r-band,r);inner=Circle(sprite,r-band+line,r-line);
            foreach(var g in rings.Values)if(g.Root!=null)UnityEngine.Object.Destroy(g.Root);
            rings.Clear();numberText=moreText=null;
        }
        float right=ir.localPosition.x+inc.textBounds.max.x*ir.localScale.x,top=sr.localPosition.y+score.textBounds.max.y*sr.localScale.y,low=ir.localPosition.y+inc.textBounds.min.y*ir.localScale.y;
        var at=new Vector3(right,(top+low)/2f,0f);if((row.localPosition-at).sqrMagnitude>0.01f)row.localPosition=at;
        var cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
        float start=RectTransformUtility.WorldToScreenPoint(cam,row.position).x+(FromPoints+NumberWidth+NumberGap)*px,end=Screen.width/2f-MiddleBlock*px;
        int fit=Math.Max(1,Mathf.FloorToInt((end-start+Gap*px)/((Size+Gap)*px)));
        if(!said)
        {
            said=true;MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_REFUND_RINGS first row: screen {Screen.width}x{Screen.height}, ring {sprite} px, starts at x {start:0}, room for {fit} rings"));
            DiagnosticLog.Write("refund_rings_first",new{screen=Screen.width+"x"+Screen.height,ringPx=sprite,start,end,fit,font=inc.fontSize,canvas=canvas.renderMode.ToString()});
        }
        return fit;
    }
    static void Free(ref Sprite s){if(s!=null&&!s.WasCollected){var t=s.texture;UnityEngine.Object.Destroy(s);if(t!=null)UnityEngine.Object.Destroy(t);}s=null;}
    // white ring (or disc) between two radii in screen pixels, soft over one pixel
    internal static Sprite Circle(int n,float from,float to)
    {
        var t=new Texture2D(n,n,TextureFormat.RGBA32,false){name="FA_ring",hideFlags=HideFlags.DontUnloadUnusedAsset,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        float c=n/2f;
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            float d=Mathf.Sqrt((x+0.5f-c)*(x+0.5f-c)+(y+0.5f-c)*(y+0.5f-c)),a=Mathf.Clamp01(to-d+0.5f);if(from>0)a*=Mathf.Clamp01(d-from+0.5f);
            t.SetPixel(x,y,new Color(1,1,1,a));
        }
        t.Apply();
        var s=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(0.5f,0.5f));s.hideFlags=HideFlags.DontUnloadUnusedAsset;return s;
    }
    static Image Part(string name,Transform parent,Sprite sprite,Color color,float size)
    {
        var rt=Node(name,parent);rt.sizeDelta=new Vector2(size,size);var i=rt.gameObject.AddComponent<Image>();i.sprite=sprite;i.color=color;i.raycastTarget=false;return i;
    }
    static Ring MakeRing(Refund r)
    {
        float size=Size*unit;var root=Node("Ring",row);root.pivot=new Vector2(0f,0.5f);root.sizeDelta=new Vector2(size,size);
        var area=root.gameObject.AddComponent<Image>();area.sprite=disc;area.color=Back;area.raycastTarget=true;   // dark middle, and what the mouse hits
        Part("Outline",root,outer,Color.black,size);Part("Used",root,inner,Used,size);
        var fill=Part("Left",root,inner,Green,size);fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Radial360;fill.fillOrigin=(int)Image.Origin360.Top;fill.fillClockwise=false;
        int n=Math.Max(1,Mathf.RoundToInt(r.Seconds/60f));
        if(n>1)for(int i=0;i<n;i++)
        {
            float a=360f*i/n,m=(Size-Band)/2f*unit;var d=Node("Divider",root);d.sizeDelta=new Vector2(Divider*unit,Band*unit);
            d.anchoredPosition=new Vector2(Mathf.Sin(a*Mathf.Deg2Rad)*m,Mathf.Cos(a*Mathf.Deg2Rad)*m);d.localRotation=Quaternion.Euler(0f,0f,-a);
            var im=d.gameObject.AddComponent<Image>();im.color=Color.black;im.raycastTarget=false;
        }
        var icon=Part("Icon",root,null,Color.white,size);icon.rectTransform.sizeDelta=new Vector2(IconWidth*unit,IconWidth*unit);icon.preserveAspect=true;
        var sp=string.IsNullOrEmpty(r.Icon)?null:IconsLoader.LoadSprite(r.Icon,false,icon);
        if(sp==null){icon.gameObject.SetActive(false);if(missing++<5)MelonLogger.Warning($"FREEDOM_ARROW_REFUND_RINGS no icon '{r.Icon}' for {r.Name}");}
        else icon.sprite=sp;
        return new Ring{Root=root.gameObject,Rt=root,Fill=fill,Tip=KdIncomeHud.MakeTip(root.gameObject)};
    }
    static void Update(Ring g,Refund r)
    {
        float share=Mathf.Clamp01(r.Left/r.Seconds);if(Mathf.Abs(share-g.Shown)>=0.001f||share<=0f&&g.Shown>0f){g.Shown=share;g.Fill.fillAmount=share;}
        if(g.Tip==null)return;
        int left=Mathf.CeilToInt(r.Left);if(left==g.Second)return;g.Second=left;
        int points=Mathf.RoundToInt(r.Amount-r.Paid);string time=$"{left/60}:{left%60:00}";
        string text=FaUi.Chinese()?$"每分钟 +{r.Amount/r.Seconds*60f:0}\n剩余 {points} / {r.Amount:0} 点，{time}":$"+{r.Amount/r.Seconds*60f:0} per minute\n{points} of {r.Amount:0} points left, {time}";
        var d=g.Tip.Data;d.TitleLocKey=r.Name;d.TextLocKey=text;TipText.Put(g.Tip,d);
    }
}
