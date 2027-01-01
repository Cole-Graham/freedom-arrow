using HarmonyLib;
using MelonLoader;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Il2CppBrokenArrow.Client.Ecs.UI;
namespace FreedomArrow;
// Play tab layout (Lateralus 22 Nov 2026, picked from the previews): Campaign and Scenarios hidden; the row (Multiplayer, Skirmish and
// our Ranked card; since 20 Dec also Player vs. AI, see below) centred; Multiplayer art = PLA flag raising (FA_CN_LOADING_33), Skirmish art = Russian assault troops
// (FA_RU_LOADING_09), both baked 600x1200 with the cards' top fade (UserData/FreedomArrow/ranked/menu/). ArrowQueue's 'Mod game'
// header tab is hidden outside lobbies (the Multiplayer card opens the same page); ArrowQueue still shows it in a lobby.
// Lateralus 20 Dec 2026 (thread Lateralus UI, mock-up A, "go with A"): a fourth card, Player vs. AI, between Multiplayer and Skirmish, so
// players see that Skirmish (offline, vanilla AI) and the Freedom Arrow AI (Player vs. AI lobbies) are two things. It is a second copy of the
// Skirmish card (as the Ranked card is); its click opens the Mod Lobbies page on the PLAYER vs. AI tab and starts the same create flow as
// CREATE PLAYER vs. AI LOBBY (ModLobbiesPage.OpenVsAi). Art = Abrams column at dawn (FA_US_LOADING_38, "i like the art you chose") with the FA
// badge, menu/playervsai.png. The Skirmish card's description now says "Offline battles against the vanilla AI".
// Osama 24 Dec 2026 (thread 1567745029781454889): "so it's Multiplayer PVP, then ranked, then Deepseek (new button), then PVE, then Skirmish", "Maybe
// instead of Player vs AI we call it PVE so that way we can make a player vs Deepseek lobby". The row is one list (row) in that order; the DeepSeek card
// (menu/deepseek.png, DeepSeekLobby.cs) is in every build since 0.9.16-rc.2 (Osama 26 Dec 2026: "That's the main point of the patch").
static partial class RankedMenu
{
    sealed class PlayCard{public string Label,File;public Transform T;public Sprite Art;public List<Il2CppPlugins.GalaxyUI.Runtime.Animations.FlyFadeIn> Flies;public Vector2 Rest;public CanvasGroup Group;public RectTransform Rt=>T.GetComponent<RectTransform>();}
    static readonly List<PlayCard> row=new();static readonly Dictionary<string,Sprite> art=new();
    // Native Ranked card (Lateralus 24 Nov 2026, thread 1568104480459722894: proposal A, "queue it"). It replaces the IMGUI card, which was drawn
    // over the menu and copied the vanilla cards' fade, position and hover: it showed up late (Play tab and Play button searches every 1-2 s, a
    // cover check cached for 0.25 s) and snapped to the hovered size when the pointer crossed from Multiplayer to Skirmish. Now the Ranked card
    // is a copy of the Skirmish card inside the same HorizontalLayoutGroup, made while the Play tab is still closed, so the game's own GalaxyUiBase
    // plays its fade/fly-in and hover, AudioUiEffect its sounds, and the layout places it. The copy loses PlayTabSkirmishButton (it adds the
    // Skirmish click listener in its Start, which never runs on the copy) and the two TextTarget components (each re-reads its localization key
    // at Start and on every language change, so the copy would say "Skirmish"; see docs/engine/ui-fly-in-animation.md). Its button gets a new
    // click event that opens the Ranked page; its title and description are set here (English, or Chinese when the game is in Chinese) at every
    // opening of the Play tab.
    const string RankedCardName="Menu Picture Button - Ranked";
    // Home page Ranked card (HomeLinks.cs, Osama 29 Nov): the same click as the Play tab's Ranked card.
    internal static void OpenFromHome()=>OpenFromHome(null);
    internal static void OpenFromHome(string q){PlaySelected();try{if(q!=null&&!(pActive.GetValue(null) is true))queue=q;}catch{}Open();}
    const string AiCardName="Menu Picture Button - Player vs AI",DsCardName="Menu Picture Button - DeepSeek";
    static readonly List<UnityEngine.Events.UnityAction> cardClicks=new();
    // a copy of the Skirmish card with its own click
    static Transform MakeCopy(Transform sk,string name,string what,Action click)
    {
        var content=sk.parent;
        for(int i=0;i<content.childCount;i++)if(content.GetChild(i).name==name)return content.GetChild(i);
        var go=UnityEngine.Object.Instantiate(sk.gameObject,content,false);go.name=name;
        var skb=go.GetComponent<Il2CppBrokenArrow.BrokenArrow.Client.Ecs.UI.Menu.PlayTabSkirmishButton>();if(skb!=null)UnityEngine.Object.DestroyImmediate(skb);
        foreach(var tt in go.GetComponentsInChildren<Il2CppBrokenArrow.Shared.Ecs.Localization.TextTarget>(true))UnityEngine.Object.DestroyImmediate(tt);
        var b=go.GetComponent<Button>();
        b.onClick=new Button.ButtonClickedEvent();
        var ua=Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(new Action(()=>
        {
            try{PlaySelected();click();}catch(Exception e){MelonLogger.Warning($"FREEDOM_ARROW_PLAY_TAB {what} click: "+e.Message);}
        }));
        cardClicks.Add(ua);b.onClick.AddListener(ua);
        MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB native {what} card made from Skirmish: Skirmish click script {(skb!=null?"removed":"not found")}, text sources removed");
        return go.transform;
    }
    // The texts FA sets on the row (English, or Chinese when the game is in Chinese). The two copies have no text source of their own. The
    // Skirmish card keeps the game's (its localization component writes "Battles against AI opponents" at its start and at a language
    // change), so the texts are set at every opening, each frame of its first second and twice a second after that; a text is written only
    // when it differs.
    static int textSaid;
    static void SetText(Transform card,string child,string text)
    {
        var t=card.Find(child)?.GetComponent<Il2CppTMPro.TextMeshProUGUI>();if(t==null)return;
        if(child=="Title"&&!t.enableAutoSizing){t.enableWordWrapping=false;t.fontSizeMax=t.fontSize;t.fontSizeMin=18f;t.enableAutoSizing=true;}   // on one line
        string now=t.text;if(now==text)return;
        t.text=text;if(textSaid++<6)MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB {card.name} {child}: '{now}' -> '{text}'");
    }
    static void CardTexts()
    {
        bool zh=HeliRangeCard.Chinese();
        foreach(var c in row)
        {
            var (title,text)=c.Label switch
            {
                "Multiplayer"=>(zh?"多人游戏":"Multiplayer",null),
                "Ranked"=>(zh?"排位赛":"Ranked",zh?"与其他玩家较量，检验你的实力":"Test your skill against other players"),
                "DeepSeek"=>("DeepSeek",zh?"2v2、3v3 或 4v4，对抗不断学习的 AI 将军":"2v2, 3v3 or 4v4 against an AI general that is constantly learning"),
                "PvE"=>("PvE",zh?"单人或合作，对战 Freedom Arrow AI":"Fight the Freedom Arrow AI, solo or co-op"),
                _=>(null,zh?"离线对战原版 AI":"Offline battles against the vanilla AI"),
            };
            if(title!=null)SetText(c.T,"Title",title);if(text!=null)SetText(c.T,"Description",text);
            if(c.Label=="Multiplayer")KindRow(c);
        }
    }
    // "PvP ● LLM AI ● FREEDOM ARROW AI" as coloured rectangles under the title "Multiplayer" (Lateralus 31 Dec 2026, thread Lateralus2; before: title "Multiplayer PvP"). Made once per card, at the first opening
    // of the tab (text widths are measured on an active object). The title goes up 12 of the card's 600 units to make room. No hook.
    static bool kindRowOff;
    static void KindRow(PlayCard c)
    {
        if(kindRowOff||!c.T.gameObject.activeInHierarchy||c.T.Find("FA_Kinds")!=null)return;
        var was=FaUi.Cur;
        try
        {
            const float h=18,gap=7,dot=6;
            var root=new GameObject("FA_Kinds").AddComponent<RectTransform>();root.SetParent(c.T,false);root.anchorMin=root.anchorMax=new Vector2(0.5f,0);root.pivot=new Vector2(0.5f,0.5f);root.anchoredPosition=new Vector2(0,34);
            FaUi.Cur=root;float x=0;
            for(int i=0;i<FaUi.Kinds.Length;i++)
            {
                if(i>0){var d=FaUi.Img(x+gap,(h-dot)/2,dot,dot,new Color(0.78f,0.82f,0.81f));d.sprite=PreviewDots.Picture();x+=2*gap+dot;}
                x+=FaUi.Tag(x,h/2,i,h);
            }
            root.sizeDelta=new Vector2(x,h);float room=c.Rt.rect.width-20,s=room>50&&x>room?room/x:1;root.localScale=new Vector3(s,s,1);
            var title=c.T.Find("Title")?.GetComponent<RectTransform>();if(title!=null)title.anchoredPosition+=new Vector2(0,12);
            MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB Multiplayer card: {FaUi.Kinds.Length} lobby kinds under the title, {x:0} wide, scale {s:0.00}, card {c.Rt.rect.width:0}x{c.Rt.rect.height:0}, title y {(title==null?float.NaN:title.anchoredPosition.y):0}");
        }
        catch(Exception e){kindRowOff=true;MelonLogger.Error("FREEDOM_ARROW_PLAY_TAB_KINDS_FAILED: off for this session, the Multiplayer card has no lobby kinds. "+e);}
        finally{FaUi.Cur=was;}
    }
    static Sprite ArtSprite(string file)
    {
        var t=Load(Path.Combine(dir,"menu",file),"FA_play_"+file);if(t==null){MelonLogger.Warning("FREEDOM_ARROW_PLAY_TAB missing "+file);return null;}
        var s=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(0.5f,0.5f));s.hideFlags=HideFlags.DontUnloadUnusedAsset;return s;
    }
    // Lateralus 22 Nov 2026 (dev.35): at the first opening the vanilla cards (Campaign, Scenarios, old art) showed before ours, the row
    // ended off centre, and on every re-opening it started left and slid right while flashing. Causes: the fix-up ran every 0.5 s and the
    // game re-enables Campaign/Scenarios each time the tab opens; the centring measured cards during the game's opening animation.
    // Now: the Play tab is prepared while it is still closed (FindObjectsOfTypeAll) and checked every frame; Campaign and Scenarios move
    // into an inactive holder (the game can switch them on, they stay invisible and out of the layout); the centring padding is
    // computed from the layout values (card LayoutElement width, spacing, the Content's anchor/pivot/position), not from card positions.
    static RectTransform cContent;static HorizontalLayoutGroup cHlg;static float nextLayoutScan;static int origPad;
    static void PlayLayoutTick(float now)
    {
        try
        {
            if(cContent==null||cContent.WasCollected||cHlg==null||cHlg.WasCollected||row.Count==0||row.Any(c=>c.T==null||c.T.WasCollected))
            {
                cContent=null;
                if(now<nextLayoutScan)return;nextLayoutScan=now+0.25f;
                if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene")return;
                PlayTab p=null;foreach(var x in Resources.FindObjectsOfTypeAll<PlayTab>())if(x!=null&&x.gameObject.scene.IsValid()){p=x;break;}
                if(p==null)return;
                var c=p._buttonsContainer;if(c==null)return;
                Transform mp=null,sk=null,camp=null,scen=null;
                foreach(var t in c.GetComponentsInChildren<Transform>(true))
                {
                    var n=t.name;
                    if(n=="Menu Picture Button - Multiplayer")mp=t;else if(n=="Menu Picture Button - Skirmish")sk=t;
                    else if(n=="Menu Picture Button - Campaign")camp=t;else if(n=="Menu Picture Button - Scenarios")scen=t;
                }
                if(mp==null||sk==null)return;
                var content=mp.parent.GetComponent<RectTransform>();var hlg=content==null?null:content.GetComponent<HorizontalLayoutGroup>();if(hlg==null)return;
                var holder=new GameObject("FA hidden play cards");holder.SetActive(false);holder.transform.SetParent(p.transform,false);
                if(camp!=null)camp.SetParent(holder.transform,false);
                if(scen!=null)scen.SetParent(holder.transform,false);
                // left to right: Multiplayer, Ranked, DeepSeek, PvE, Skirmish
                int first=Math.Min(mp.GetSiblingIndex(),sk.GetSiblingIndex());row.Clear();
                void Add(string label,string file,Transform t){if(!art.ContainsKey(file))art[file]=ArtSprite(file);t.SetSiblingIndex(first+row.Count);row.Add(new PlayCard{Label=label,File=file,T=t,Art=art[file]});}
                Add("Multiplayer","multiplayer.png",mp);
                Add("Ranked","ranked.png",MakeCopy(sk,RankedCardName,"Ranked",Open));
                Add("DeepSeek","deepseek.png",MakeCopy(sk,DsCardName,"DeepSeek",()=>DeepSeekLobby.Popup("")));
                Add("PvE","playervsai.png",MakeCopy(sk,AiCardName,"PvE",ModLobbiesPage.OpenVsAi));
                Add("Skirmish","skirmish.png",sk);
                cContent=content;cHlg=hlg;origPad=hlg.padding.left;padL=float.NaN;placed=false;wasOpen=false;fixes=0;
                CardTexts();
                MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB prepared ({(p.isActiveAndEnabled?"open":"closed")}): Campaign/Scenarios moved to a hidden holder ({camp!=null}/{scen!=null}), cards {string.Join(", ",row.Select(c=>c.Label+(c.Art!=null?"":" (art missing)")))}");
            }
            foreach(var c in row)SetArt(c.T,c.Art);
            Centre();
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PLAY_TAB: "+e.Message);cContent=null;nextLayoutScan=now+10f;}
    }
    static float LayoutWidth(Transform card)
    {
        var le=card.GetComponent<LayoutElement>();
        if(le!=null&&le.preferredWidth>0f)return le.preferredWidth;
        return card.GetComponent<RectTransform>().rect.width;
    }
    // Lateralus 22 Nov 2026 21:0x (dev.38): "THEY STILL START LEFT ALIGNED AND THEN SUDDENLY POP INTO THE MIDDLE ... actually investigate".
    // Cause, read from GameAssembly 1.2.2.1 (FlyFadeIn RVA 0x5B20/0x5BC0/0x5AC0, GalaxyUiAnimation.PlayAnimation 0x49D050): on every
    // opening each card's GalaxyUiBase.OnEnable plays a FlyFadeIn.
    //   OnPreStart (at once, in OnEnable, before the layout runs): _startPosition = card.anchoredPosition.
    //   OnStart (after the random Delay, so after the HorizontalLayoutGroup has re-laid the row): flies from the layout's position minus
    //     _startValue to the layout's position (_currentPosition).
    //   OnComplete: card.anchoredPosition = _startPosition, the position from before the layout.
    // So the card flies to where the layout puts it, then snaps back to where it was before. With the vanilla prefab the two agree. With
    // Campaign/Scenarios gone, padding alone (dev.35/36) only moved the flight: the snap kept returning the cards to their prefab slots
    // (measured: padding 0 -> 406, cards still at x 1472 px of 3840). dev.37 moved the whole Content, dev.38 moved only the resting
    // position: in both the layout still said left, so the cards flew left and popped to the centre at the end.
    // Now both agree, set while the Play tab is still closed: the layout padding puts the row (the cards of the list row)
    // in the centre, and each card's resting anchoredPosition is set to the position that layout gives it. The fly-in then lands where
    // it started and there is nothing to snap. Each opening is checked once at rest (flight target vs resting position vs the screen
    // centre) and logged; if they still disagree the card is put on the layout position once (logged), so a wrong guess costs one pop,
    // not one per opening.
    static bool wasOpen,checkedOpen;static float openedAt,nextText;static int openings,fixes;
    // Row off the right side of the screen (a player's screenshot from Lateralus, 29 Dec 2026, 1.0.0 on 2560x1440: the row starts at 621 px, the centre is 193). The width of the menu is that of the screen in pixels until the game
    // scales it to its own 1080 units, a moment after the menu loads. On screens of more than 1080 lines a row placed before that is centred for a menu that is too wide, and it stayed there until the next match. Now the row is
    // placed again whenever that width changes (Centre, every frame, also while the tab is closed), so also after a change of resolution.
    static float padL=float.NaN,placedFor;static bool placed;static int placedAgain;
    static float MenuWidth(){var p=cContent.parent?.GetComponent<RectTransform>();return p==null?0f:p.rect.width;}
    static void Place()
    {
        placed=true;placedFor=MenuWidth();bool again=row.All(c=>c.Flies!=null);
        var par=cContent.parent?.GetComponent<RectTransform>();
        if(par==null)return;
        int n=row.Count;float w=LayoutWidth(row[0].T),sp=cHlg.spacing,W=par.rect.width;
        float ax=cContent.anchorMin.x;
        float left=Mathf.Abs(cContent.anchorMax.x-ax)<1e-4f?ax*W+cContent.anchoredPosition.x-cContent.pivot.x*cContent.rect.width:float.NaN;
        if(float.IsNaN(left)){MelonLogger.Warning($"FREEDOM_ARROW_PLAY_TAB Content has stretched anchors {cContent.anchorMin}-{cContent.anchorMax}: cards left where the game puts them");return;}
        if(float.IsNaN(padL))padL=Mathf.Round((W-(n*w+(n-1)*sp))/2f-left);
        cHlg.padding.left=(int)padL;
        for(int i=0;i<n;i++)SetRest(row[i].Rt,padL+i*(w+sp),w);
        LayoutRebuilder.MarkLayoutForRebuild(cContent);
        if(cContent.gameObject.activeInHierarchy)LayoutRebuilder.ForceRebuildLayoutImmediate(cContent);   // open already: the layout's place, not one on the way
        foreach(var c in row){var at=c.Rt.anchoredPosition;c.Flies=Flies(c.T,c.Rt);c.Rest=again?new Vector2(at.x,c.Rest.y):at;c.Group=c.T.GetComponent<CanvasGroup>();}
        MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB row placed ({n} cards): padding {origPad} -> {padL:0}, {string.Join(", ",row.Select(c=>$"{c.Label} x {c.Rt.anchoredPosition.x:0} y {c.Rest.y:0} (fly-ins {c.Flies.Count})"))} (card {w:0}, spacing {sp:0}, parent {W:0}, Content left {left:0}, align {cHlg.childAlignment})");
    }
    // the position HorizontalLayoutGroup gives a child at inset x from the Content's left edge (SetInsetAndSizeFromParentEdge, Left)
    static void SetRest(RectTransform rt,float x,float w)
    {
        rt.anchorMin=new Vector2(0f,rt.anchorMin.y);rt.anchorMax=new Vector2(0f,rt.anchorMax.y);
        var ap=rt.anchoredPosition;rt.anchoredPosition=new Vector2(x+w*rt.pivot.x,ap.y);
    }
    static List<Il2CppPlugins.GalaxyUI.Runtime.Animations.FlyFadeIn> Flies(Transform card,RectTransform rt)
    {
        var l=new List<Il2CppPlugins.GalaxyUI.Runtime.Animations.FlyFadeIn>();
        try
        {
            var gb=card.GetComponent<Il2CppBrokenArrow.Client.Ecs.UI.Galaxy.GalaxyUiBase>();
            var stack=new List<Il2CppBrokenArrow.Client.Ecs.UI.Galaxy.GalaxyUiAnimation>();
            if(gb?._onEnabled?.Animation!=null)stack.Add(gb._onEnabled.Animation);
            while(stack.Count>0)
            {
                var a=stack[stack.Count-1];stack.RemoveAt(stack.Count-1);
                var pc=a.TryCast<Il2CppPlugins.GalaxyUI.Runtime.Animations.ParallelCollection>();
                if(pc?._collection!=null){foreach(var c in pc._collection)if(c!=null)stack.Add(c);continue;}
                var f=a.TryCast<Il2CppPlugins.GalaxyUI.Runtime.Animations.FlyFadeIn>();
                if(f!=null&&f._target!=null&&f._target.Pointer==rt.Pointer)l.Add(f);
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PLAY_TAB fly-in: "+e.Message);}
        return l;
    }
    static void Centre()
    {
        if(!placed)Place();
        else if(Mathf.Abs(MenuWidth()-placedFor)>1f)
        {
            // fixes=1: a fly-in that is under way still names the old place, and the one correction of an opening must not go back to it
            if(placedAgain++<10)MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB menu width {placedFor:0} -> {MenuWidth():0}: row placed again");
            padL=float.NaN;fixes=1;Place();
        }
        if(row.Any(c=>c.Flies==null))return;
        bool open=cContent.gameObject.activeInHierarchy;
        float now=Time.unscaledTime;
        if(open&&!wasOpen){openings++;checkedOpen=guardSaid=false;openedAt=now;foreach(var c in row)ResetHover(c.T,c.Label);}
        if(open&&(now-openedAt<1f||now>=nextText)){nextText=now+0.5f;CardTexts();}
        wasOpen=open;
        if(!open)return;
        PinRest();
        if(row.Any(c=>!Done(c.Flies)))return;
        Guard();
        if(checkedOpen)return;
        var on=row.Select(c=>ScreenRect(c.Rt)).ToList();var mr=row[0].Rt;
        if(on[0].width<20f||on.Any(x=>Mathf.Abs(x.width-on[0].width)>1f)||mr.rect.width<1f)return;   // a card is hovered or not laid out
        checkedOpen=true;
        float unitsPerPx=mr.rect.width/on[0].width,rowWpx=row.Count*on[0].width+(row.Count-1)*cHlg.spacing/unitsPerPx,want=(Screen.width-rowWpx)/2f;
        string msg=$"opening {openings}: {string.Join(", ",row.Select(c=>$"{c.Label} flew to x {Target(c.Flies,c.Rt):0} and rests at x {c.Rt.anchoredPosition.x:0} y {c.Rt.anchoredPosition.y:0}"))}; row starts at {on[0].x:0} px, centre {want:0} px, screen {Screen.width}";
        if(!hoverLogged){hoverLogged=true;foreach(var c in row)LogHover(c.T,c.Label);}
        // dev.39 logs (Lateralus 22 Nov, 2560 px): the layout values put the row at 637 px, the exact centre, but the screen check measured the
        // centre as 626 and 607 px (a card still slightly scaled), moved the padding 6 and 15 units and so made a small jump. The screen check
        // now only logs; only a flight target / resting spot mismatch is corrected (once).
        if(fixes<1&&row.Any(c=>Mathf.Abs(Target(c.Flies,c.Rt)-c.Rt.anchoredPosition.x)>1f))
        {
            fixes++;foreach(var c in row){SetRestX(c.Rt,Target(c.Flies,c.Rt));c.Rest=new Vector2(c.Rt.anchoredPosition.x,c.Rest.y);}
            MelonLogger.Warning($"FREEDOM_ARROW_PLAY_TAB {msg}: corrected (rest put on the flight target)");
        }
        else MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB {msg}");
    }
    // Cards that end too low. Lateralus 1 Dec 2026 (dev.7: "2 of play menu buttons are getting misplaced when mousing over them") and 28 Dec (1.0.0-dev.10:
    // "sometimes the vertical position of some buttons becomes bugged"; screenshot: four cards 79-86 units low, Skirmish right). Cause: a fly-in starts
    // 100 units below the card's place, after a random delay. FlyFadeIn.OnPreStart saves the position the card has when the tab opens, and OnComplete puts
    // it there. If the tab is closed and opened again while cards still move, that is a place on the way, and every later opening keeps it. His log:
    // openings every 2-3 s, and a second flight of Skirmish (y -300 -> -397.6) 14 ms after all cards were done. The old guard took the place at the end
    // of the opening as the right one, and the check compared x only, so it kept the wrong height and logged nothing.
    // Now the right place is known from Place(), when the tab is still closed: PinRest writes it into the fly-in (checked each frame the tab is open),
    // so the game itself ends the flight there, and Guard puts a fully visible card back that is not there after the flights.
    // The hover only scales and fades a card (LogHover), it does not move it.
    static bool guardSaid,hoverLogged;static int pinSaid;
    static void PinRest()
    {
        foreach(var c in row)foreach(var f in c.Flies)
        {
            var p=f._startPosition;if(Mathf.Abs(p.x-c.Rest.x)<=0.5f&&Mathf.Abs(p.y-c.Rest.y)<=0.5f)continue;
            f._startPosition=new Vector3(c.Rest.x,c.Rest.y,0f);
            if((p.x!=0f||p.y!=0f)&&pinSaid++<10)MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_PLAY_TAB opening {openings}: {c.Label} would have ended at {p.x:0},{p.y:0} (opened while it still moved): set to {c.Rest.x:0},{c.Rest.y:0}"));
        }
    }
    static void Guard()
    {
        foreach(var c in row)
        {
            if(c.Group!=null&&c.Group.alpha<0.99f)continue;   // still fading in or out: its own animation moves it
            var rt=c.Rt;var at=rt.anchoredPosition;bool x=checkedOpen&&Mathf.Abs(at.x-c.Rest.x)>3f;   // x: the first check of an opening may still correct the row
            if(!x&&Mathf.Abs(at.y-c.Rest.y)<=3f)continue;
            if(!guardSaid){guardSaid=true;MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB opening {openings}: {c.Label} card was at {at} after its fly-in: put back to {c.Rest}");}
            rt.anchoredPosition=new Vector2(x?c.Rest.x:at.x,c.Rest.y);
        }
    }
    static void LogHover(Transform card,string n)
    {
        try
        {
            var gb=card.GetComponent<Il2CppBrokenArrow.Client.Ecs.UI.Galaxy.GalaxyUiBase>();if(gb==null){MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB {n} hover: no GalaxyUiBase");return;}
            string Tree(Il2CppBrokenArrow.Client.Ecs.UI.Galaxy.GalaxyUiAnimation a,int depth)
            {
                if(a==null||depth>4)return "";
                var pc=a.TryCast<Il2CppPlugins.GalaxyUI.Runtime.Animations.ParallelCollection>();
                if(pc?._collection!=null){var parts=new List<string>();foreach(var c in pc._collection)parts.Add(Tree(c,depth+1));return "["+string.Join(", ",parts)+"]";}
                return a.GetIl2CppType().Name;
            }
            MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB {n} hover: on {Tree(gb._onHover?.Animation,0)}, end {Tree(gb._onEndHover?.Animation,0)}, anchors {card.GetComponent<RectTransform>().anchorMin}-{card.GetComponent<RectTransform>().anchorMax}");
        }
        catch(Exception e){MelonLogger.Warning($"FREEDOM_ARROW_PLAY_TAB {n} hover log: {e.Message}");}
    }
    static bool Done(List<Il2CppPlugins.GalaxyUI.Runtime.Animations.FlyFadeIn> l){foreach(var f in l)if(!f.Completed)return false;return true;}
    static float Target(List<Il2CppPlugins.GalaxyUI.Runtime.Animations.FlyFadeIn> l,RectTransform rt)=>l.Count>0?l[0]._currentPosition.x:rt.anchoredPosition.x;
    static void SetRestX(RectTransform rt,float x){var ap=rt.anchoredPosition;rt.anchoredPosition=new Vector2(x,ap.y);}
    // Lateralus 20 Dec 2026 (thread Lateralus UI, "Yes if its an easy fix"): a card whose click opens a page (Multiplayer, Player vs. AI, Ranked)
    // stayed in its hover state (enlarged, white bar) when the player came back to the Play tab, until the pointer crossed it. Cause: the click
    // hides the Play tab under the pointer, so the card never gets a pointer exit and its end-of-hover animation never plays. At every opening
    // each card is put on the end values of its own end-of-hover animation (the size of its Scale, the alpha of its AlphaFade). The card's own
    // CanvasGroup is left alone: the opening fade owns it. A card the pointer is really over starts its hover again at the next pointer event.
    static bool hoverResetOff;static int hoverResetSaid;
    static void ResetHover(Transform card,string n)
    {
        if(hoverResetOff)return;
        try
        {
            var gb=card.GetComponent<Il2CppBrokenArrow.Client.Ecs.UI.Galaxy.GalaxyUiBase>();var root=gb?._onEndHover?.Animation;if(root==null)return;
            var own=card.GetComponent<CanvasGroup>();var did=new List<string>();
            var stack=new List<Il2CppBrokenArrow.Client.Ecs.UI.Galaxy.GalaxyUiAnimation>{root};
            while(stack.Count>0)
            {
                var a=stack[stack.Count-1];stack.RemoveAt(stack.Count-1);
                var pc=a.TryCast<Il2CppPlugins.GalaxyUI.Runtime.Animations.ParallelCollection>();
                if(pc?._collection!=null){foreach(var c in pc._collection)if(c!=null)stack.Add(c);continue;}
                var sc=a.TryCast<Il2CppPlugins.GalaxyUI.Runtime.Animations.Scale>();
                if(sc!=null)
                {
                    var t=sc._target;if(t==null||(t.localScale-sc._scale).sqrMagnitude<1e-6f)continue;
                    did.Add($"scale of '{t.name}' {t.localScale.x:0.###} -> {sc._scale.x:0.###}");t.localScale=sc._scale;continue;
                }
                var af=a.TryCast<Il2CppPlugins.GalaxyUI.Runtime.Animations.AlphaFade>();
                if(af!=null)
                {
                    var g=af._canvasGroup;if(g==null||(own!=null&&g.Pointer==own.Pointer)||Mathf.Abs(g.alpha-af._endValue)<0.001f)continue;
                    did.Add($"alpha of '{g.name}' {g.alpha:0.##} -> {af._endValue:0.##}");g.alpha=af._endValue;
                }
            }
            if(did.Count>0&&hoverResetSaid++<4)MelonLogger.Msg($"FREEDOM_ARROW_PLAY_TAB {n} card was left in its hover state: reset at the opening ({string.Join(", ",did)})");
        }
        catch(Exception e){hoverResetOff=true;MelonLogger.Error("FREEDOM_ARROW_PLAY_TAB_HOVER_RESET_FAILED: off for this session; a clicked card can stay enlarged until the pointer crosses it. "+e.Message);}
    }
    static void SetArt(Transform card,Sprite s)
    {
        if(s==null)return;
        var img=card.Find("image")?.GetComponent<Image>();
        if(img!=null&&(img.sprite==null||img.sprite.Pointer!=s.Pointer)){img.sprite=s;img.preserveAspect=false;}
    }
    // ArrowQueue's 'Mod game' header tab: skip its layout and keep it hidden everywhere (its own Layout re-shows it). Lateralus 29 Nov 2026:
    // "it still shows the old 'Mod game' button, that should be gone entirely": until then it came back inside a lobby (ModTab.Layout shows
    // it there when it fits), so the exception for lobbies is gone. ModTab.Open still works with the tab inactive (it only needs the object).
    static FieldInfo fModTab;static MethodInfo mRestoreLine;
    public static void InstallPlayTab(HarmonyLib.Harmony h)
    {
        var t=AccessTools.TypeByName("ArrowQueue.ModTab");var lay=t==null?null:AccessTools.Method(t,"Layout");
        if(lay==null){MelonLogger.Warning("FREEDOM_ARROW_PLAY_TAB no ArrowQueue ModTab.Layout: the Mod game tab stays");return;}
        fModTab=AccessTools.Field(t,"_tab");mRestoreLine=AccessTools.Method(t,"RestoreLine");
        h.Patch(lay,prefix:new HarmonyMethod(typeof(RankedMenu),nameof(ModTabLayout)));
    }
    static bool loggedModTab;
    static bool ModTabLayout()
    {
        try
        {
            var tab=fModTab?.GetValue(null) as GameObject;
            if(tab!=null&&!tab.WasCollected&&tab.activeSelf){tab.SetActive(false);mRestoreLine?.Invoke(null,null);if(!loggedModTab){loggedModTab=true;MelonLogger.Msg("FREEDOM_ARROW_PLAY_TAB ArrowQueue 'Mod game' tab hidden everywhere (Multiplayer opens the same page)");}}
            return false;
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PLAY_TAB mod tab: "+e.Message);return true;}
    }
}
