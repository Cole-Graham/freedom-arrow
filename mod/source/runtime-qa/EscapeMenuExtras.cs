using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile;
using Il2CppTMPro;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Escape menu extras (Lateralus 3 Dec 2026, thread Lateralus UI: "can we add these music and voice line selectors somewhere to the escape menu
// in game?", "replace the Broken Arrow title with our mod's title to the escape menu", "when in editor the menu is more crowded, make sure the
// selectors fit in this menu as well"; "go" to the compact-cards proposal).
// - FA title: the game's BROKEN ARROW logo image is hidden and menu-art/title.png (the main-menu title) is drawn in its place, as large as fits
//   between the top of the menu and the first visible button.
// - MUSIC PACK and VOICE LINES cards, the same look as FA Music's Home tab cards, side by side in the free gap between the last button above
//   Resume (Exit to desktop) and Resume. Fit check: the visible buttons are measured every time the menu is laid out; if the gap is too low
//   for readable cards they are shrunk, and below 48 units they go right of the menu column instead.
// The cards call FA Music (FAMusic.Player, the Models & music add-on) by reflection: CyclePack switches the song at once, CycleVoices takes
// effect at the next voice line. Without FA Music no cards are made; the title swap does not need it.
// Everything is native uGUI inside the EscapeMenu object, so it opens, closes and fades with the game's menu. No hook.
static class EscapeMenuExtras
{
    static EscapeMenu menu;static RectTransform host;
    static GameObject title,cards;static Graphic logo;static bool logoSearched;
    static RectTransform musicCard,voiceCard,mapCard;static TextMeshProUGUI packText,voiceText,mapText;static string mapShown;static Image flag;
    static string packShown,voiceShown,layoutShown="";
    static float next;static bool broken;static int errors;
    static Texture2D titleArt;static Sprite titleSprite;
    static Type player;static Func<string> pack,voice;static Action cyclePack,cycleVoices;static System.Reflection.Assembly music;
    static readonly Dictionary<string,Sprite> flags=new();
    static readonly List<UnityEngine.Events.UnityAction> keep=new();
    static readonly Color Ink=new(.79f,.86f,.76f,1),Panel=new(.04f,.06f,.05f,.72f);
    const float CardH=84f,MinH=48f,Gap=8f;   // canvas units (1080 reference): 84 = 112 px at 1440p

    public static void Tick()
    {
        if(broken||!EscapeMenu.IsActive||Time.unscaledTime<next)return;
        next=Time.unscaledTime+0.5f;
        try
        {
            if(menu==null||menu.WasCollected||host==null||host.WasCollected){menu=UnityEngine.Object.FindObjectOfType<EscapeMenu>();host=menu?.GetComponent<RectTransform>();title=cards=null;logo=null;logoSearched=false;layoutShown="";}
            if(menu==null||host==null)return;
            Layout();
            Refresh();
        }
        catch(Exception x){if(errors++<3)MelonLogger.Warning("FREEDOM_ARROW_ESCAPE_MENU failed: "+x);if(errors>=3)broken=true;}
    }

    static void Bind()
    {
        if(player!=null)return;
        player=AccessTools.TypeByName("FAMusic.Player");if(player==null)return;
        music=player.Assembly;
        var p=AccessTools.Property(player,"CurrentPack");var v=AccessTools.Property(player,"CurrentVoiceMode");
        var cp=AccessTools.Method(player,"CyclePack");var cv=AccessTools.Method(player,"CycleVoices");
        if(p==null||v==null||cp==null||cv==null){MelonLogger.Warning("FREEDOM_ARROW_ESCAPE_MENU FA Music found but its selector API is missing: no cards");player=typeof(EscapeMenuExtras);return;}
        pack=()=>p.GetValue(null)?.ToString()??"";voice=()=>v.GetValue(null)?.ToString()??"";
        cyclePack=()=>cp.Invoke(null,null);cycleVoices=()=>cv.Invoke(null,null);
    }

    // Host-local rectangle (x,y = bottom left) of a RectTransform.
    static Rect Local(RectTransform r)
    {
        var c=new Il2CppStructArray<Vector3>(4);r.GetWorldCorners(c);
        Vector3 a=host.InverseTransformPoint(c[0]),b=host.InverseTransformPoint(c[2]);
        return Rect.MinMaxRect(Math.Min(a.x,b.x),Math.Min(a.y,b.y),Math.Max(a.x,b.x),Math.Max(a.y,b.y));
    }
    static IEnumerable<RectTransform> Buttons()
    {
        Component[] all={menu._hotkeysButton,menu._returnToMEButton,menu._restartMissionButton,menu._surrenderButton,menu._leaveMatchButton,
            menu._endReplayButton,menu._settingsButton,menu._returnToMainMenuButton,menu._exitToDesktopButton};
        foreach(var b in all)if(b!=null&&b.gameObject.activeInHierarchy)yield return b.GetComponent<RectTransform>();
    }

    static void Layout()
    {
        var resume=menu._resumeButton;if(resume==null||!resume.gameObject.activeInHierarchy)return;
        var r=Local(resume.GetComponent<RectTransform>());
        var above=Buttons().Where(b=>b!=null).Select(Local).Where(b=>b.center.y>r.center.y).ToList();
        if(above.Count==0)return;
        float firstTop=above.Max(b=>b.yMax),lowBottom=above.Where(b=>b.center.y>r.yMax).Select(b=>b.yMin).DefaultIfEmpty(r.yMax+CardH*2).Min();
        string key=$"{r.xMin:0},{r.yMax:0},{lowBottom:0},{firstTop:0},{above.Count}";
        if(key==layoutShown)return;
        layoutShown=key;
        Title(firstTop,r);
        Bind();
        if(cyclePack==null)return;
        float room=lowBottom-r.yMax-2*Gap,w=r.width;string where;
        if(cards==null)Cards(resume);
        if(room>=MinH)
        {
            float h=Math.Min(CardH,room),y=r.yMax+Gap+(room-h)/2f;
            float a=w*0.42f-Gap/2f,b=w*0.29f-Gap/2f;Place(musicCard,r.xMin,y,a,h);Place(voiceCard,r.xMin+a+Gap,y,b,h);Place(mapCard,r.xMin+a+b+2*Gap,y,w-a-b-2*Gap,h);
            where=$"in the gap above Resume ({room:0} units free, cards {h:0} high)";
        }
        else
        {
            float x=r.xMax+24f,y=lowBottom-CardH;
            Place(musicCard,x,y,260f,CardH);Place(voiceCard,x,y-CardH-Gap,260f,CardH);Place(mapCard,x,y-2*(CardH+Gap),260f,CardH);
            where=$"right of the menu (gap above Resume only {room:0} units)";
        }
        MelonLogger.Msg($"FREEDOM_ARROW_ESCAPE_MENU cards {where}; {above.Count} buttons above Resume");
    }
    static void Place(RectTransform rt,float x,float y,float w,float h)
    {
        rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);rt.pivot=Vector2.zero;rt.sizeDelta=new Vector2(w,h);
        rt.localPosition=new Vector3(x,y,0f);
        foreach(var t in rt.GetComponentsInChildren<TextMeshProUGUI>(true))t.fontSizeMax=Math.Max(10f,h*(t.name=="Note"?0.15f:0.22f));
    }

    // --- FA title over the game's logo
    static void Title(float firstTop,Rect resume)
    {
        if(!logoSearched)
        {
            logoSearched=true;
            var found=new List<(Graphic g,Rect r)>();
            foreach(var g in menu.GetComponentsInChildren<Graphic>(true))
            {
                if(g==null||g is TextMeshProUGUI||!(g is Image||g is RawImage)||!g.gameObject.activeInHierarchy||g.GetComponentInParent<Selectable>()!=null)continue;
                var lr=Local(g.rectTransform);
                if(lr.yMin<firstTop-4f||lr.height>host.rect.height*0.4f||lr.width>host.rect.width*0.5f||lr.width<20f)continue;
                found.Add((g,lr));
            }
            string Name(Graphic g)=>(g.name+" "+((g as Image)?.sprite?.name??(g as RawImage)?.texture?.name??"")).ToLowerInvariant();
            var pick=found.Where(f=>Name(f.g).Contains("logo")).Concat(found.OrderByDescending(f=>f.r.width*f.r.height)).Select(f=>f.g).FirstOrDefault();
            MelonLogger.Msg("FREEDOM_ARROW_ESCAPE_MENU logo candidates: "+(found.Count==0?"none":string.Join("; ",found.Select(f=>$"{f.g.name} [{Name(f.g)}] {f.r.width:0}x{f.r.height:0}")))+(pick!=null?" -> "+pick.name:""));
            logo=pick;
        }
        if(logo==null||logo.WasCollected)return;
        var lr2=Local(logo.rectTransform);
        logo.enabled=false;
        if(titleArt==null)
        {
            var file=Path.Combine(MelonEnvironment.GameRootDirectory,"UserData","FreedomArrow","menu-art","title.png");
            titleArt=new Texture2D(2,2,TextureFormat.RGBA32,false){name="FA_escape_title",hideFlags=HideFlags.DontUnloadUnusedAsset};
            if(!File.Exists(file)||!ImageConversion.LoadImage(titleArt,File.ReadAllBytes(file),true)){logo.enabled=true;broken=true;MelonLogger.Warning("FREEDOM_ARROW_ESCAPE_MENU title.png missing: BA logo kept");return;}
            titleSprite=Sprite.Create(titleArt,new Rect(0,0,titleArt.width,titleArt.height),new Vector2(.5f,.5f),100f);titleSprite.hideFlags=HideFlags.DontUnloadUnusedAsset;
        }
        if(title==null||title.WasCollected)
        {
            var rt=Node("FA Escape Title",host);
            var img=rt.gameObject.AddComponent<Image>();img.sprite=titleSprite;img.preserveAspect=true;img.raycastTarget=false;
            title=rt.gameObject;
        }
        // From the first button up to the logo's top plus 60% of its height, never past the top of the screen.
        float bottom=firstTop+10f,top=Math.Min(lr2.yMax+lr2.height*0.6f,host.rect.yMax-8f),h=Math.Max(top-bottom,lr2.height);
        float wd=h*titleArt.width/titleArt.height;
        Place(title.GetComponent<RectTransform>(),lr2.center.x-wd/2f,bottom,wd,h);
        MelonLogger.Msg($"FREEDOM_ARROW_ESCAPE_MENU title: BA logo '{logo.name}' hidden, FA title {wd:0}x{h:0} units");
    }

    // --- cards
    static RectTransform Node(string name,Transform parent)
    {
        var g=new GameObject(name);g.layer=parent.gameObject.layer;
        var rt=g.AddComponent<RectTransform>();rt.SetParent(parent,false);return rt;
    }
    static RectTransform Box(string name,Transform parent,float x0,float y0,float x1,float y1)
    {
        var rt=Node(name,parent);rt.anchorMin=new Vector2(x0,y0);rt.anchorMax=new Vector2(x1,y1);rt.sizeDelta=Vector2.zero;rt.anchoredPosition=Vector2.zero;return rt;
    }
    static TextMeshProUGUI Text(string name,Transform parent,TMP_FontAsset font,string text,float x0,float y0,float x1,float y1)
    {
        var t=Box(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();
        if(font!=null)t.font=font;
        t.enableAutoSizing=true;t.fontSizeMin=8f;t.fontSizeMax=18f;t.fontStyle=FontStyles.Bold;
        t.alignment=TextAlignmentOptions.Center;t.color=Ink;t.raycastTarget=false;t.text=text;t.enableWordWrapping=false;
        return t;
    }
    static RectTransform Card(string name,TMP_FontAsset font,string heading,Action click)
    {
        var rt=Node(name,cards.transform);
        var panel=rt.gameObject.AddComponent<Image>();panel.color=Panel;
        var b=rt.gameObject.AddComponent<Button>();b.targetGraphic=panel;b.transition=Selectable.Transition.ColorTint;
        var c=b.colors;c.normalColor=Color.white;c.highlightedColor=new Color(1.45f,1.6f,1.4f,1);c.pressedColor=new Color(.65f,.9f,.65f,1);c.selectedColor=Color.white;c.fadeDuration=.12f;b.colors=c;
        var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;
        var ua=DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(new Action(()=>{try{click();Refresh();}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_ESCAPE_MENU click: "+e.Message);}}));
        keep.Add(ua);b.onClick.AddListener(ua);
        Text("Heading",rt,font,heading,.04f,.68f,.96f,.97f);
        Text("Cycle",rt,font,"›",.88f,.25f,.99f,.65f);
        var line=Box("Border",rt,0f,0f,1f,0f);line.sizeDelta=new Vector2(0f,2f);line.anchoredPosition=new Vector2(0f,1f);
        var li=line.gameObject.AddComponent<Image>();li.color=Ink;li.raycastTarget=false;
        return rt;
    }
    static void Cards(Button resume)
    {
        var font=resume.GetComponentInChildren<TextMeshProUGUI>(true)?.font;
        cards=Node("FA Escape Music",host).gameObject;
        cards.GetComponent<RectTransform>().anchorMin=Vector2.zero;cards.GetComponent<RectTransform>().anchorMax=Vector2.one;cards.GetComponent<RectTransform>().sizeDelta=Vector2.zero;
        musicCard=Card("Music pack",font,"MUSIC PACK",()=>cyclePack());
        var f=Box("Flag",musicCard,.04f,.12f,.30f,.64f);flag=f.gameObject.AddComponent<Image>();flag.preserveAspect=true;flag.raycastTarget=false;
        packText=Text("Pack",musicCard,font,"",.32f,.12f,.88f,.64f);
        voiceCard=Card("Voice lines",font,"VOICE LINES",()=>cycleVoices());
        voiceText=Text("Mode",voiceCard,font,"",.04f,.36f,.88f,.68f);
        var note=Text("Note",voiceCard,font,"China: always FA lines",.04f,.06f,.96f,.34f);note.fontStyle=FontStyles.Normal;
        mapCard=Card("Minimap size",font,"MINIMAP SIZE",()=>MinimapSize.Cycle());   // Osama 5 Dec 2026 (MinimapSize.cs)
        mapText=Text("Size",mapCard,font,"",.04f,.12f,.96f,.64f);
        mapCard.gameObject.SetActive(true);   // minimap options in every build since Osama 6 Dec 22:5x "Please pack the minimap changes into the rc"
        packShown=voiceShown=mapShown=null;
        MelonLogger.Msg("FREEDOM_ARROW_ESCAPE_MENU music cards built (FA Music "+music.GetName().Version+")");
    }
    static void Refresh()
    {
        if(cards==null||cards.WasCollected||pack==null)return;
        var p=pack();
        if(p!=packShown)
        {
            packShown=p;packText.text=p=="Game music"?"GAME SOUNDTRACK":p.ToUpperInvariant();
            string key=p switch{"USA"=>"usa","Russia"=>"russia","China"=>"china","Black Hawk Down"=>"rangers",_=>"game"};
            if(!flags.TryGetValue(key,out var s))
            {
                using var st=music.GetManifestResourceStream("FAMusic.icons."+key+".png");
                if(st!=null)
                {
                    using var mem=new MemoryStream();st.CopyTo(mem);
                    var tex=new Texture2D(2,2,TextureFormat.RGBA32,false){name="FA escape pack "+key,hideFlags=HideFlags.DontUnloadUnusedAsset};
                    if(ImageConversion.LoadImage(tex,(Il2CppStructArray<byte>)mem.ToArray(),true)){s=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100f);s.hideFlags=HideFlags.DontUnloadUnusedAsset;}
                }
                flags[key]=s;
            }
            flag.sprite=s;flag.enabled=s!=null;
        }
        var v=voice();
        if(v!=voiceShown){voiceShown=v;voiceText.text=v=="Game"?"GAME":"MOD";}
        var m=MinimapSize.Label;
        if(m!=mapShown){mapShown=m;mapText.text=m;}
    }
}
