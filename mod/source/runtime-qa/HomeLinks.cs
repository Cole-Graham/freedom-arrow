using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Home page left column links (Osama 27 Nov 2026 13:2x PST, #Website thread: "leave the BA news alone, let's touch the left side buttons.
// Let's change the war in the Baltic to the guide button and the trick or treat to the tools website link").
// Read on Osama's PC (dev.6, FA_HOME_TREE dump): "Home menu content/Left Side Bar" (VerticalLayoutGroup) holds "QuickSearch Button",
// "Play Campaign Button" (War in the Baltic, 512x288), "ScenariosButton" (PvE carousel, 512x288) and two hidden vanilla cards of the same
// style, "HotKeys" and "Feedback"; Feedback carries the game's own OpenURL component (Link, ExtraPopup, AutoInit) on a UiButton. Each FA
// card is a copy of Feedback (vanilla look and hover), its OpenURL removed and its UiButton given our own click that opens our page, our picture on its "image",
// its TextTarget components removed (they would re-read the localization key) and our texts set. The copies take the Campaign and
// Scenarios places in the layout; those two are hidden, and kept hidden if the game switches them back on.
// Under each title a smaller line says what the page covers (Osama 27 Nov 13:4x: "add more description about what the guides cover and tools cover").
// Guides title (Osama 27 Nov 13:5x): "say learn what's different with FA along that line".
static class HomeLinks
{
    sealed class Card{public string Name,Replaces,Link,Pic,Kick,KickZh,Title,TitleZh,Desc,DescZh;public Action Go;public Sprite Sprite,SpriteZh;}
    static readonly Card[] cards={
        new Card{Name="FA Guides Card",Replaces="Play Campaign Button",Link="https://freedomarrow.app/#guides",Pic="home-guides.png",Kick="Guides",KickZh="指南",Title="Learn what's different in FA",TitleZh="了解自由之箭的不同之处",
            Desc="Damage, penetration, HEAT, optics, cover, scoring",
            DescZh="伤害、穿深、破甲、光学、掩体、计分"},
        // Ranked card in place of the Tools card (Osama 29 Nov 2026 00:2x PST, China cosmetic work thread: "for the current tools button, we should
        // say our ranked leaderboard has a $300 prize pool that is awarded at season end. Season end is planned for January 2027. the button
        // joins the ranked queue"). Its click opens the Ranked page (FIND MATCH), the same as the Play tab's Ranked card; picture home-ranked.png
        // (the Ranked menu art, Season Alpha). The Tools pictures stay in menu-art for the website link if it comes back.
        // No date here since 29 Dec 2026 (Lateralus: the season ends on 19 February): the Ranked menu shows it, from the hub (SeasonClock.cs).
        new Card{Name="FA Ranked Card",Replaces="ScenariosButton",Pic="home-ranked.png",Kick="Ranked",KickZh="排位赛",Title="$300 ranked prize pool",TitleZh="排位赛奖池 300 美元",
            Desc="Awarded at season end, date in the Ranked menu",
            DescZh="赛季结束时发放，结束日期见排位赛菜单",Go=RankedMenu.OpenFromHome},
        // Website card in place of Quick match (Osama 4 Dec 2026 06:4x PST, thread 1567745029781454889: "I want the freedom arrow website
        // button to replace the quick match button on the left hand side"; "it should be a native button"). Same Feedback copy as the cards
        // above, in the "QuickSearch Button" place (that button is hidden); picture home-tools.png (the site's tool pages, EN + ZH); the click
        // opens https://freedomarrow.app/. The top-centre banner (WebsiteButton.cs) now shows only the old-launcher warning.
        new Card{Name="FA Website Card",Replaces="QuickSearch Button",Link="https://freedomarrow.app/",Pic="home-tools.png",Kick="Website",KickZh="官网",Title="freedomarrow.app",TitleZh="freedomarrow.app",
            Desc="Guides, armory, DPM, price check, maps",
            DescZh="指南、军械库、DPM、价格查询、地图"}};
    static readonly List<Il2CppSystem.Action<GameObject,UnityEngine.EventSystems.PointerEventData.InputButton>> keep=new();
    static Transform bar; static float next;
    public static bool Visible=>FaUi.Alive(bar)&&bar.gameObject.activeInHierarchy;   // the Home page is on screen (DeckChangesPopup)
    public static void Install()
    {
        var dir=Path.Combine(MelonEnvironment.GameRootDirectory,"UserData","FreedomArrow","menu-art");
        foreach(var c in cards)
        {
            c.Sprite=Load(dir,c.Pic);
            // Chinese picture (home-guides-zh.png: the site's Chinese slides and tool pages); without it the English one is used.
            var zh=Path.GetFileNameWithoutExtension(c.Pic)+"-zh.png";c.SpriteZh=File.Exists(Path.Combine(dir,zh))?Load(dir,zh):c.Sprite;
        }
        MelonLogger.Msg("FREEDOM_ARROW_HOME_LINKS installed: Quick match -> Website, Campaign -> Guides, Scenarios -> Ranked on the Home page");
    }
    static Sprite Load(string dir,string pic)
    {
        var t=new Texture2D(2,2,TextureFormat.RGBA32,false){name="FA_"+pic,hideFlags=HideFlags.DontUnloadUnusedAsset};
        if(!ImageConversion.LoadImage(t,File.ReadAllBytes(Path.Combine(dir,pic)),true))throw new InvalidDataException(pic+" did not load");
        var sp=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(0.5f,0.5f),100f);sp.hideFlags=HideFlags.DontUnloadUnusedAsset;return sp;
    }
    // From WebsiteButton.Build (the Home page was just found) and every second from Tick while that page lives.
    public static void Apply(Transform page)
    {
        bar=null;
        for(int i=0;i<page.childCount;i++)if(page.GetChild(i).name=="Left Side Bar")bar=page.GetChild(i);
        if(bar==null){MelonLogger.Warning("FREEDOM_ARROW_HOME_LINKS: no Left Side Bar");return;}
        Keep();
    }
    public static void Tick()
    {
        if(bar==null||Time.unscaledTime<next)return;
        next=Time.unscaledTime+1f;
        try{if(bar.WasCollected){bar=null;return;}Keep();}catch(Exception e){bar=null;MelonLogger.Warning("FREEDOM_ARROW_HOME_LINKS: "+e.Message);}
    }
    static void Keep()
    {
        var tpl=bar.Find("Feedback");
        foreach(var c in cards)
        {
            var old=bar.Find(c.Replaces);
            var mine=bar.Find(c.Name);
            if(mine==null&&tpl!=null&&old!=null)mine=Make(c,tpl,old);
            if(old!=null&&old.gameObject.activeSelf&&mine!=null)old.gameObject.SetActive(false);
        }
    }
    static Transform Make(Card c,Transform tpl,Transform old)
    {
        bool zh=false;try{zh=HeliRangeCard.Chinese();}catch{}
        var go=UnityEngine.Object.Instantiate(tpl.gameObject,bar,false);go.name=c.Name;
        foreach(var tt in go.GetComponentsInChildren<Il2CppBrokenArrow.Shared.Ecs.Localization.TextTarget>(true))UnityEngine.Object.DestroyImmediate(tt);
        // Our own click (logged, testable) instead of the copied OpenURL component, which is removed so a click never opens two pages.
        var url=go.GetComponent<Il2CppBrokenArrow.ScriptEngine.UI.OpenURL>();if(url!=null)UnityEngine.Object.DestroyImmediate(url);
        var btn=go.GetComponent<Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.UiButton>();
        if(btn!=null){var link=c.Link;var go2=c.Go;var d=Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<GameObject,UnityEngine.EventSystems.PointerEventData.InputButton>>(
            new Action<GameObject,UnityEngine.EventSystems.PointerEventData.InputButton>((o,b)=>{if(b!=UnityEngine.EventSystems.PointerEventData.InputButton.Left)return;
                if(go2!=null){try{go2();MelonLogger.Msg("FREEDOM_ARROW_HOME_LINKS '"+c.Name+"' opened the Ranked page");}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_HOME_LINKS "+c.Name+": "+e.Message);}return;}
                Application.OpenURL(link);MelonLogger.Msg("FREEDOM_ARROW_HOME_LINKS opened "+link);}));
            keep.Add(d);btn.add_ClickEvent(d);}
        var img=go.transform.Find("image")?.GetComponent<Image>();
        if(img!=null){img.sprite=zh?c.SpriteZh:c.Sprite;img.color=Color.white;img.preserveAspect=false;}
        var kick=go.transform.Find("Texts/GUIDE")?.GetComponent<Il2CppTMPro.TextMeshProUGUI>();if(kick!=null)kick.SetText(zh?c.KickZh:c.Kick);
        // The card's text box is 380x30 at font 24 (log 27 Nov 20:58, 0.9.8-dev.8), centred on one line: a wrapped title and a 2-line
        // description spilled over the label and off the card (Osama 27 Nov 21:0x "you put too much and it is overflowing"). Now: one title
        // line, one small description line, no wrapping, the block anchored to the box bottom, and the label lifted by the extra height.
        var title=go.transform.Find("Texts/Text")?.GetComponent<Il2CppTMPro.TextMeshProUGUI>();
        if(title!=null)
        {
            title.enableWordWrapping=false;title.richText=true;title.alignment=Il2CppTMPro.TextAlignmentOptions.BottomLeft;
            title.SetText((zh?c.TitleZh:c.Title)+"\n<size=58%><color=#C4C9D0>"+(zh?c.DescZh:c.Desc)+"</color></size>");
            var box=title.rectTransform.rect;float h=title.preferredHeight,w=title.preferredWidth,lift=Mathf.Max(0f,h-box.height);
            if(kick!=null)kick.rectTransform.anchoredPosition+=new Vector2(0f,lift);
            MelonLogger.Msg($"FREEDOM_ARROW_HOME_LINKS text box {box.width:0}x{box.height:0}, text {w:0}x{h:0}, label lifted {lift:0}{(w>box.width?" WIDER THAN THE BOX":"")}");
        }
        var ort=old.GetComponent<RectTransform>();var rt=go.GetComponent<RectTransform>();
        // The hidden Feedback card is placed by hand (the layout group skips it), so the copy takes the replaced card's exact rect.
        if(ort!=null&&rt!=null){rt.anchorMin=ort.anchorMin;rt.anchorMax=ort.anchorMax;rt.pivot=ort.pivot;rt.sizeDelta=ort.sizeDelta;rt.anchoredPosition=ort.anchoredPosition;}
        var le=go.GetComponent<LayoutElement>()??go.AddComponent<LayoutElement>();le.ignoreLayout=true;
        go.transform.SetSiblingIndex(old.GetSiblingIndex());
        go.SetActive(true);
        MelonLogger.Msg($"FREEDOM_ARROW_HOME_LINKS: '{c.Name}' made from Feedback in place of '{c.Replaces}' (click {(btn!=null?"set":"missing")}, picture {(img!=null?"set":"missing")}, texts {(kick!=null&&title!=null?"set":"missing")}) -> {c.Link}");
        return go.transform;
    }
}
