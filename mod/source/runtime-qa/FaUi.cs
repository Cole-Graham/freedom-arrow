using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.MainMenu;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Menu overhaul phase 3 (Lateralus 2 Dec 2026 16:5x, thread Lateralus3: "implement all 4 phases now"): one way to draw FA menus, in the
// game's own UI. FaPage = a full page beside the main menu tabs' content (the same placement as the Ranked page, RankedPage.cs): opening it
// deselects the game's tabs, a game tab click hides it. FaUi.Overlay = a screen-space canvas over the menu for popups (party-size warning).
// Widgets are uGUI images, buttons and TextMeshPro text in the game's font, laid out in design units from the top-left of their parent.
sealed class FaPage
{
    public readonly string Name;public readonly float DW,DH;
    public GameObject Page;public RectTransform Body,Keep;public bool Shown,Failed;   // Keep: same place as Body, not cleared by Clear() (inputs keep their focus)
    public Action<string> OnHidden;
    static readonly List<FaPage> pages=new();static bool patched;
    public FaPage(string name,float dw,float dh){Name=name;DW=dw;DH=dh;pages.Add(this);}

    public static void Install(HarmonyLib.Harmony h)
    {
        if(patched)return;patched=true;
        var m=AccessTools.Method(typeof(MainMenuButtonControling),"OnMainMenuButtonClick");
        if(m!=null)h.Patch(m,prefix:new HarmonyMethod(typeof(FaPage),nameof(GameTabClicked)));
        else MelonLogger.Error("FREEDOM_ARROW_MENU: MainMenuButtonControling.OnMainMenuButtonClick not found; FA pages do not close on a tab click");
    }
    internal static bool Reselecting;
    static void GameTabClicked(){if(Reselecting)return;foreach(var p in pages)if(p.Shown)p.Hide("game tab clicked");}

    bool Attach()
    {
        if(FaUi.Alive(Page)&&FaUi.Alive(Body))return true;
        var ctl=UnityEngine.Object.FindObjectOfType<MainMenuButtonControling>()??throw new InvalidOperationException("no MainMenuButtonControling");
        var buttons=ctl._buttons;GameObject content=null;MainMenuButton any=null;
        for(int i=0;buttons!=null&&i<buttons.Length;i++){var b=buttons[i];if(b==null)continue;any??=b;if(content==null&&b._showTargetContent!=null)content=b._showTargetContent;}
        if(content==null||any==null)throw new InvalidOperationException("no tab content to sit next to");
        if(any._buttonText!=null)FaUi.Font=any._buttonText.font;
        Page=new GameObject(Name);var prt=Page.AddComponent<RectTransform>();prt.SetParent(content.transform.parent,false);
        var crt=content.GetComponent<RectTransform>();
        if(crt!=null){prt.anchorMin=crt.anchorMin;prt.anchorMax=crt.anchorMax;prt.pivot=crt.pivot;prt.offsetMin=crt.offsetMin;prt.offsetMax=crt.offsetMax;}
        else{prt.anchorMin=Vector2.zero;prt.anchorMax=Vector2.one;prt.offsetMin=prt.offsetMax=Vector2.zero;}
        Page.SetActive(true);Canvas.ForceUpdateCanvases();
        var corners=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
        any.transform.parent.GetComponent<RectTransform>().GetWorldCorners(corners);
        var tl=prt.InverseTransformPoint(corners[0]);var r=prt.rect;
        float left=Mathf.Max(r.xMin+40,tl.x),top=Mathf.Min(r.yMax-40,tl.y-64),right=r.xMax-60,bottom=r.yMin+40;
        // Lateralus 2 Dec 18:1x ("the lobby information square at the top, clashes with the mod lobbies screen"): the game's top-centre status
        // panel (Pending / LAUNCH or BACK TO LOBBY / Players ready) hangs below the tab row while in a lobby; the body starts under it.
        try
        {
            foreach(var sp in Resources.FindObjectsOfTypeAll<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.NetworkStatusTopPanel>())
            {
                if(sp==null||!sp.gameObject.scene.IsValid())continue;var srt=sp.GetComponent<RectTransform>();if(srt==null)continue;
                var spc=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);srt.GetWorldCorners(spc);
                float sb=prt.InverseTransformPoint(spc[0]).y;if(sb<top&&sb>r.yMin+300)top=sb-16;
                MelonLogger.Msg($"FREEDOM_ARROW_MENU page {Name}: lobby status panel bottom {sb:0}, body top {top:0}");break;
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MENU status panel: "+e.Message);}
        var bg=new GameObject("Backdrop");var brt=bg.AddComponent<RectTransform>();brt.SetParent(prt,false);
        brt.anchorMin=brt.anchorMax=new Vector2(0,1);brt.pivot=new Vector2(0,1);
        brt.anchoredPosition=new Vector2(0,top+24-r.yMax);brt.sizeDelta=new Vector2(r.width,top+24-r.yMin);
        var bgi=bg.AddComponent<Image>();bgi.color=new Color(0.02f,0.03f,0.04f,0.86f);bgi.raycastTarget=true;
        var go=new GameObject("Body");Body=go.AddComponent<RectTransform>();Body.SetParent(prt,false);
        Body.anchorMin=Body.anchorMax=new Vector2(0,1);Body.pivot=new Vector2(0,1);
        float w=right-left,hgt=top-bottom,sc=Mathf.Min(w/DW,hgt/DH);
        Body.anchoredPosition=new Vector2(left-r.xMin+(w-DW*sc)/2,top-r.yMax);Body.sizeDelta=new Vector2(DW,DH);Body.localScale=new Vector3(sc,sc,1);
        var kg=new GameObject("Keep");Keep=kg.AddComponent<RectTransform>();Keep.SetParent(prt,false);
        Keep.anchorMin=Keep.anchorMax=Body.anchorMin;Keep.pivot=Body.pivot;Keep.anchoredPosition=Body.anchoredPosition;Keep.sizeDelta=Body.sizeDelta;Keep.localScale=Body.localScale;
        Page.SetActive(false);
        MelonLogger.Msg($"FREEDOM_ARROW_MENU page {Name} attached next to '{content.name}': body {w:0}x{hgt:0}, scale {sc:0.00}, font {(FaUi.Font!=null?FaUi.Font.name:"default")}");
        return true;
    }
    public bool Show()
    {
        if(Failed)return false;
        // not in the main menu (loading screen, battle): no page and no failure mark, the menu is simply not there
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene"||UnityEngine.Object.FindObjectOfType<MainMenuButtonControling>()==null)
        {MenuNav.State($"page {Name} not shown: main menu not on screen");return false;}
        try
        {
            Attach();
            foreach(var p in pages)if(p!=this&&p.Shown)p.Hide("another FA page opened");
            RankedMenu.HideForFaPage("FA page "+Name+" opened");
            var ctl=UnityEngine.Object.FindObjectOfType<MainMenuButtonControling>();var buttons=ctl?._buttons;
            for(int i=0;buttons!=null&&i<buttons.Length;i++)if(buttons[i]!=null)buttons[i].Selected=false;
            Page.SetActive(true);Page.transform.SetAsLastSibling();Shown=true;
            MenuNav.State($"page {Name} shown");
            return true;
        }
        catch(Exception e){Failed=true;MelonLogger.Error($"FREEDOM_ARROW_MENU page {Name} failed: "+e);return false;}
    }
    public void Hide(string why)
    {
        if(!Shown)return;Shown=false;
        if(FaUi.Alive(Page))Page.SetActive(false);
        MenuNav.State($"page {Name} hidden: {why}");
        try{OnHidden?.Invoke(why);}catch{}
    }
    // Removes the previous build and makes Body the parent for new widgets.
    public void Clear(){FaUi.ClearChildren(Body);FaUi.Cur=Body;}
}

static class FaUi
{
    public static TMP_FontAsset Font;public static Transform Cur;
    public static readonly Color Main=new(0.9f,0.91f,0.9f),Dim=new(0.62f,0.66f,0.65f),Green=new(0.49f,0.95f,0.6f),Red=new(0.886f,0.212f,0.243f),
        Line=new(1,1,1,0.1f),Panel=new(0,0,0,0.45f),Border=new(1,1,1,0.22f);
    static readonly List<UnityEngine.Events.UnityAction> keep=new();
    public static bool Alive(UnityEngine.Object o)=>o!=null&&!o.WasCollected;
    public static void ClearChildren(Transform t){if(!Alive(t))return;for(int i=t.childCount-1;i>=0;i--)UnityEngine.Object.Destroy(t.GetChild(i).gameObject);}
    public static bool Chinese()
    {
        try{GameServices.TryGetService<Il2CppBrokenArrow.Shared.Ecs.Localization.LocalizationService>(out var loc,false);
            var c=(loc?.CurrentLanguage??"").ToLowerInvariant();return c.StartsWith("zh")||c.Contains("chin");}
        catch{return false;}
    }
    public static string T(string en,string zh)=>Chinese()?zh:en;
    public static TMP_FontAsset GameFont()
    {
        if(Font!=null&&!Font.WasCollected)return Font;
        try{var ctl=UnityEngine.Object.FindObjectOfType<MainMenuButtonControling>();var b=ctl?._buttons;for(int i=0;b!=null&&i<b.Length;i++)if(b[i]?._buttonText!=null){Font=b[i]._buttonText.font;break;}}catch{}
        return Font;
    }

    public static RectTransform Node(string name,float x,float y,float w,float h)
    {
        var go=new GameObject(name);var rt=go.AddComponent<RectTransform>();rt.SetParent(Cur,false);
        rt.anchorMin=rt.anchorMax=new Vector2(0,1);rt.pivot=new Vector2(0,1);rt.anchoredPosition=new Vector2(x,-y);rt.sizeDelta=new Vector2(w,h);
        return rt;
    }
    public static Image Img(float x,float y,float w,float h,Color c,bool ray=false){var i=Node("Img",x,y,w,h).gameObject.AddComponent<Image>();i.color=c;i.raycastTarget=ray;return i;}
    public static void Frm(float x,float y,float w,float h,Color c,float t=1){Img(x,y,w,t,c);Img(x,y+h-t,w,t,c);Img(x,y,t,h,c);Img(x+w-t,y,t,h,c);}
    public static TextMeshProUGUI Txt(float x,float y,float w,float h,string s,float size,Color c,bool bold=false,TextAlignmentOptions a=TextAlignmentOptions.MidlineLeft,bool wrap=false)
    {
        var t=Node("Txt",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        var f=GameFont();if(f!=null)t.font=f;
        t.fontSize=size;t.color=c;t.alignment=a;t.raycastTarget=false;t.enableWordWrapping=wrap;t.overflowMode=wrap?TextOverflowModes.Overflow:TextOverflowModes.Ellipsis;t.richText=false;
        if(bold)t.fontStyle=FontStyles.Bold;
        t.text=s??"";return t;
    }
    public static Button Click(float x,float y,float w,float h,Action a,Image look=null,string log="click")
    {
        var img=look??Img(x,y,w,h,new Color(0,0,0,0),true);img.raycastTarget=true;
        var b=img.gameObject.AddComponent<Button>();b.targetGraphic=img;
        var cb=b.colors;cb.highlightedColor=new Color(1.25f,1.25f,1.25f,1);cb.pressedColor=new Color(0.8f,0.8f,0.8f,1);cb.selectedColor=Color.white;b.colors=cb;
        b.onClick.AddListener(Action(a,log));return b;
    }
    public static UnityEngine.Events.UnityAction Action(Action a,string log)
    {
        var ua=DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(new Action(()=>{try{a();}catch(Exception e){MelonLogger.Warning($"FREEDOM_ARROW_MENU {log}: "+(e.InnerException??e).Message);}}));
        keep.Add(ua);return ua;
    }
    // A text button in the ArrowQueue / Ranked style: dark fill, thin frame, coloured label; greyed and inert when off.
    public static void TextButton(float x,float y,float w,float h,string label,float size,Color c,bool on,Action a,string log)
    {
        var bg=Img(x,y,w,h,new Color(0,0,0,on?0.6f:0.3f),on);Frm(x,y,w,h,on?new Color(c.r,c.g,c.b,0.7f):Border);
        Txt(x,y,w,h,label,size,on?c:new Color(Dim.r,Dim.g,Dim.b,0.6f),true,TextAlignmentOptions.Center);
        if(on)Click(x,y,w,h,a,bg,log);
    }
    public static void Tab(float x,float y,float w,float h,string label,bool on,Action a,string log)
    {
        var t=Txt(x,y,w,h,label,22,on?Main:Dim,true);
        if(on)Img(x,y+h-2,Mathf.Min(w,t.preferredWidth),2,Green);
        Click(x,y,w,h,a,null,log);
    }
    // The coloured rectangles of the lobby kinds (Lateralus 31 Dec 2026, thread Lateralus2: "use the same colored rectangle designs as the "LLM AI" and "FREEDOM ARROW AI" as on the other play buttons", "change the
    // freedom arrow AI rectangle to orange, and PvP rectangle to red"). One place for name and colour: Multiplayer card, lobby list, its filters and create buttons. The DeepSeek and PvE cards have theirs painted in the picture.
    public static readonly (string Name,Color C)[] Kinds={("PvP",new Color32(205,45,55,255)),("LLM AI",new Color32(77,107,254,255)),("FREEDOM ARROW AI",new Color32(226,112,18,255))};
    // left edge x, middle y, height h; returns the width
    public static float Tag(float x,float mid,int kind,float h)=>Tag(x,mid,Kinds[kind].Name,Kinds[kind].C,h);
    public static float Tag(float x,float mid,string name,Color c,float h)
    {
        var box=Img(x,mid-h/2,10,h,c);var t=Txt(x,mid-h/2,400,h,name,h*0.62f,Color.white,true,TextAlignmentOptions.Center);
        float w=Mathf.Ceil(t.preferredWidth+h*0.62f);box.rectTransform.sizeDelta=new Vector2(w,h);t.rectTransform.sizeDelta=new Vector2(w,h);return w;
    }
    public static void HLine(float x,float y,float w)=>Img(x,y,w,1,Line);
    // One-line text box in the current parent (as ArrowQueue's own search field): placeholder in italics, 32 characters.
    public static TMP_InputField Input(float x,float y,float w,float h,string placeholder,float size=15)
    {
        var box=Node("Input",x,y,w,h);box.gameObject.SetActive(false);
        var bg=box.gameObject.AddComponent<Image>();bg.color=new Color(1,1,1,0.08f);bg.raycastTarget=true;
        var area=new GameObject("TextArea").AddComponent<RectTransform>();area.SetParent(box,false);area.anchorMin=Vector2.zero;area.anchorMax=Vector2.one;
        area.offsetMin=new Vector2(10,2);area.offsetMax=new Vector2(-10,-2);area.gameObject.AddComponent<RectMask2D>();
        TextMeshProUGUI Part(string n,Color c){var t=new GameObject(n).AddComponent<TextMeshProUGUI>();t.rectTransform.SetParent(area,false);
            t.rectTransform.anchorMin=Vector2.zero;t.rectTransform.anchorMax=Vector2.one;t.rectTransform.offsetMin=t.rectTransform.offsetMax=Vector2.zero;
            if(Font!=null)t.font=Font;t.fontSize=size;t.color=c;t.alignment=TextAlignmentOptions.MidlineLeft;t.enableWordWrapping=false;t.richText=false;t.raycastTarget=false;return t;}
        var text=Part("Text",Main);var ph=Part("Placeholder",Dim);ph.text=placeholder;ph.fontStyle=FontStyles.Italic;
        var f=box.gameObject.AddComponent<TMP_InputField>();f.textViewport=area;f.textComponent=text;f.placeholder=ph;if(Font!=null)f.fontAsset=Font;
        f.characterLimit=32;f.lineType=TMP_InputField.LineType.SingleLine;
        box.gameObject.SetActive(true);return f;
    }


    // Screen-space canvas over the menu (popups). Sorting 32000, scaled like the game's 1920x1080 reference.
    public static Canvas Overlay(string name,int order=32000)
    {
        var go=new GameObject(name);UnityEngine.Object.DontDestroyOnLoad(go);
        var c=go.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=order;
        var s=go.AddComponent<CanvasScaler>();s.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;s.referenceResolution=new Vector2(1920,1080);s.matchWidthOrHeight=1;
        go.AddComponent<GraphicRaycaster>();
        return c;
    }

    // 64 x 64 tick box frame / checkmark, made once (moved from ModLobbyNoGroup's IMGUI box).
    static Sprite frame,check;
    public static Sprite Tick(bool isCheck)
    {
        var s=isCheck?check:frame;if(s!=null&&!s.WasCollected)return s;
        const int n=64;var t=new Texture2D(n,n,TextureFormat.RGBA32,false){name=isCheck?"FA_check":"FA_tickbox",hideFlags=HideFlags.DontUnloadUnusedAsset,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        static float Seg(float px,float py,float ax,float ay,float bx,float by)
        {
            float dx=bx-ax,dy=by-ay,u=Mathf.Clamp01(((px-ax)*dx+(py-ay)*dy)/(dx*dx+dy*dy));
            float ex=ax+u*dx-px,ey=ay+u*dy-py;return Mathf.Sqrt(ex*ex+ey*ey);
        }
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            float a;
            if(isCheck){float d=Mathf.Min(Seg(x,y,14,33,27,19),Seg(x,y,27,19,51,47));a=Mathf.Clamp01(5.5f-d);}
            else{bool edge=x<5||y<5||x>=n-5||y>=n-5;a=edge?1f:0f;}
            t.SetPixel(x,y,isCheck||a>0?new Color(1,1,1,a):new Color(0,0,0,0.35f));
        }
        t.Apply();
        s=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(0.5f,0.5f));s.hideFlags=HideFlags.DontUnloadUnusedAsset;
        if(isCheck)check=s;else frame=s;return s;
    }
}
