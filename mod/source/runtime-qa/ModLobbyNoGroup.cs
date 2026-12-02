using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Mod Lobbies page without the group and search systems (Lateralus 22 Nov 2026, thread 1572962048705429598: "the whole group and search
// system for mod lobbies is really pointless, we just want to remove it (but don't remove it from the ranked system)"; "we still want the
// unranked mod lobbies, but everyone just manually joins lobbies"). ArrowQueue's ModPage.Build (decompiled ArrowQueue.dll 0ab2455b, 0.10.31)
// makes the left column: FORMAT squares (Mode_*), the FIND bar (Action), the search Status line, GROUP (GroupHead, Leave, Member0-4,
// MemberName0-4, GroupHint), CREATE YOUR OWN LOBBY (Create) and ONLINE WITH THE MOD (ModHead/ModCount/ModSub). The postfix moves the
// format, find, status and group parts into an inactive holder (ArrowQueue's own refresh can switch them on, they stay hidden) and moves
// Create and the online count up. Who is online keeps its list, without the Invite/Remove buttons (FillPeople postfix). ArrowQueue's
// party backend is unchanged: the Ranked page's group uses it.
static class ModLobbyNoGroup
{
    static FieldInfo fRows,fHint,fOffer,fNextOffer,fHad;static MethodInfo mText;static bool logged;
    static void T(out Type t,string n)=>t=AccessTools.TypeByName(n);
    static MethodInfo pActive,mStop,pWatching,mOpen,pInLobby,pIsHost,mInvite,mAllowed,mPaused;static FieldInfo fMode,fCard,fLobbyType,fMapText;
    static bool autoOff,listedByUs;static float nextAuto;
    static bool B(MethodInfo m)=>m.Invoke(null,null) is true;
    static bool Ranked()=>(fMode.GetValue(null) as string)?.StartsWith("r",StringComparison.Ordinal)==true;
    static bool hidden,showBox;static long boxLobby;static RectTransform privateButton;static GUIStyle boxStyle;
    static bool PrivateLobby()=>hidden;
    static void ForcePrivate(ref bool isPrivateLobby){if(!isPrivateLobby){isPrivateLobby=true;MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: lobby created private (mod lobbies stay out of the game's own list)");}}
    static void HidePrivate(Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby.LobbySettings __instance)
    {
        try
        {
            var go=__instance?._privateLobbyButton?.gameObject;if(go==null)return;
            var g=go.GetComponent<CanvasGroup>()??go.AddComponent<CanvasGroup>();
            g.alpha=0;g.interactable=false;g.blocksRaycasts=false;
            privateButton=go.GetComponent<RectTransform>();
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_LIST: Private button not hidden: "+e.Message);}
    }
    static long LobbyId()
    {
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService>(out var lobby,false);
        return lobby?.LobbyId??0;
    }
    // Our box: host of a scenario lobby only. Drawn under the game's Private button when that button is on screen, else at the top right.
    public static void OnGUI()
    {
        if(!showBox||autoOff)return;
        // Lateralus 29 Nov 2026: "the mod lobby list tick box appears in this location when moving out of the lobby screen, it should just
        // disappear". The player is still in the lobby on other screens (Arsenal, Profile...), so the box is drawn only while the lobby
        // screen's own (hidden) Private button is on screen; the top-right fallback is gone.
        if(privateButton==null||privateButton.WasCollected||!privateButton.gameObject.activeInHierarchy)return;
        try
        {
            float k=Screen.height/1080f;int fs=Mathf.Max(11,Mathf.RoundToInt(18*k));
            if(boxStyle==null||boxStyle.fontSize!=fs)boxStyle=new GUIStyle(GUI.skin.label){fontSize=fs,alignment=TextAnchor.MiddleLeft,normal={textColor=Color.white}};
            string label=Zh()?"在模组大厅列表中显示":"Show in Mod Lobbies list";
            float bs=Mathf.Round(fs*1.15f),pad=8*k;   // the tick box: a little taller than the text
            float w=pad+bs+pad+boxStyle.CalcSize(new GUIContent(label)).x+pad,h=fs*1.8f,x=Screen.width-w-24*k,y=110*k;
            if(privateButton!=null&&privateButton.gameObject.activeInHierarchy)
            {
                var c=new Vector3[4];privateButton.GetWorldCorners(c);   // screen-space overlay canvas: corners are screen pixels
                x=c[0].x;y=Screen.height-c[1].y;h=Mathf.Max(h,c[1].y-c[0].y);   // in the hidden Private button's place
            }
            var r=new Rect(Mathf.Clamp(x,4,Screen.width-w-4),Mathf.Clamp(y,4,Screen.height-h-4),w,h);
            var old=GUI.color;GUI.color=new Color(0,0,0,0.6f);GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;
            // Lateralus 2 Dec 12:1x: "can you change the visuals of this tick box to checkmark". The default IMGUI toggle was a tiny grey square;
            // now a white-framed box with a green checkmark when on, empty when off. The whole strip is the click area.
            var box=new Rect(r.x+pad,r.y+(r.height-bs)/2,bs,bs);
            GUI.DrawTexture(box,TickTex(false));
            if(!hidden){GUI.color=new Color(0.27f,0.9f,0.35f);GUI.DrawTexture(box,TickTex(true));GUI.color=old;}
            GUI.Label(new Rect(box.xMax+pad,r.y,r.width-(box.xMax+pad-r.x),r.height),label,boxStyle);
            bool on=!hidden;if(GUI.Button(r,GUIContent.none,GUIStyle.none))on=hidden;
            if(on==hidden){hidden=!on;nextAuto=0;MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: Show in Mod Lobbies "+(on?"on":"off"));}
        }
        catch{}
    }
    static Texture2D frameTex,checkTex;
    // 64 x 64, drawn once: the box frame (white, 5 px, faint dark inside) or the checkmark (two thick strokes, soft edges).
    static Texture2D TickTex(bool check)
    {
        var t=check?checkTex:frameTex;if(t!=null&&!t.WasCollected)return t;
        const int n=64;t=new Texture2D(n,n,TextureFormat.RGBA32,false){name=check?"FA_check":"FA_tickbox",hideFlags=HideFlags.DontUnloadUnusedAsset,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        static float Seg(float px,float py,float ax,float ay,float bx,float by)
        {   // distance from (px,py) to the segment a-b
            float dx=bx-ax,dy=by-ay,u=Mathf.Clamp01(((px-ax)*dx+(py-ay)*dy)/(dx*dx+dy*dy));
            float ex=ax+u*dx-px,ey=ay+u*dy-py;return Mathf.Sqrt(ex*ex+ey*ey);
        }
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            float a;
            if(check){float d=Mathf.Min(Seg(x,y,14,33,27,19),Seg(x,y,27,19,51,47));a=Mathf.Clamp01(5.5f-d);}   // y counts up: short stroke down-left, long stroke up-right
            else{bool edge=x<5||y<5||x>=n-5||y>=n-5;a=edge?1f:0f;}
            t.SetPixel(x,y,check||a>0?new Color(1,1,1,a):new Color(0,0,0,0.35f));
        }
        t.Apply();if(check)checkTex=t;else frameTex=t;return t;
    }
    static bool Zh()
    {
        try{GameServices.TryGetService<Il2CppBrokenArrow.Shared.Ecs.Localization.LocalizationService>(out var loc,false);
            var c=(loc?.CurrentLanguage??"").ToLowerInvariant();return c.StartsWith("zh")||c.Contains("chin");}
        catch{return false;}
    }
    static void NoOffer(float now,object v)
    {
        try{fHad!.SetValue(null,v!=null);fOffer!.SetValue(null,false);fNextOffer!.SetValue(null,float.PositiveInfinity);}catch{}
        if(autoOff||now<nextAuto)return;
        nextAuto=now+1f;
        try
        {
            bool inLobby=B(pInLobby);
            if(!inLobby){listedByUs=false;showBox=false;return;}
            long id=LobbyId();if(id!=boxLobby){boxLobby=id;hidden=false;privateButton=null;}   // each new lobby starts listed
            var probe=new object[]{null};
            // Lateralus 29 Nov 2026: "make sure this tick box doesn't appear in ranked lobbies": a ranked lobby (RankedLobby.cs follows the hub's
            // match) never shows it, whether or not a search is active
            showBox=B(pIsHost)&&!(B(pActive)&&Ranked())&&!RankedMenu.InRankedLobby&&mInvite.Invoke(null,probe) is true&&probe[0]!=null&&(fLobbyType??=AccessTools.Field(probe[0].GetType(),"lobbyType"))?.GetValue(probe[0]) is 2;
            if(showBox&&(privateButton==null||privateButton.WasCollected))
            {
                var ls=UnityEngine.Object.FindObjectOfType<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby.LobbySettings>();
                privateButton=ls?._privateLobbyButton?.GetComponent<RectTransform>();
            }
            if(B(pActive))
            {
                // Lateralus 29 Nov 2026 ("when unticking this box, it doesn't remove the lobby from the mod lobbies list"): the listing is
                // asynchronous, so Api.Active was still false right after BeginOpenExisting and listedByUs stayed false; the untick then did
                // nothing. Now any listing of a non-ranked lobby is taken down when the box is off.
                if(PrivateLobby()&&!Ranked()){listedByUs=false;mStop.Invoke(null,new object[]{true,false});MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: box unticked, lobby taken out of the Mod Lobbies list");}
                else listedByUs=true;
                return;
            }
            listedByUs=false;
            if(!B(pIsHost)||B(pWatching)||PrivateLobby())return;
            var a=new object[]{null};
            if(mInvite.Invoke(null,a) is not true||a[0]==null)return;
            fLobbyType??=AccessTools.Field(a[0].GetType(),"lobbyType");
            if(fLobbyType?.GetValue(a[0]) is not int lt||lt!=2)return;
            var w=new object[]{null};if(mAllowed.Invoke(null,w) is not true)return;
            if(mPaused.Invoke(null,null) is int p&&p>0)return;
            mOpen.Invoke(null,new object[]{now,false});
            listedByUs=B(pActive);
            if(listedByUs)MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: your lobby is in the Mod Lobbies list (untick Private to keep it listed; tick it to hide)");
        }
        catch(Exception e){autoOff=true;MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_LIST_FAILED: off for this session; use OPEN TO THE SEARCH is gone, so lobbies are not listed. "+(e.InnerException??e).Message);}
    }
    // A listed non-ranked lobby: no search card, bar or search message (Ui.Pump hides the bar and message when Pump returns true).
    static void PumpAfter(ref bool __result)
    {
        if(autoOff)return;
        try
        {
            if(!B(pActive)||Ranked()||fMapText?.GetValue(null) is string)return;
            if(fCard.GetValue(null) is GameObject c&&c!=null&&c.activeSelf)c.SetActive(false);
            __result=true;
        }
        catch{}
    }
    public static void Install(HarmonyLib.Harmony h)
    {
        var page=AccessTools.TypeByName("ArrowQueue.ModPage");
        var build=page==null?null:AccessTools.Method(page,"Build");var fill=page==null?null:AccessTools.Method(page,"FillPeople");
        fRows=page==null?null:AccessTools.Field(page,"_rows");fHint=page==null?null:AccessTools.Field(page,"_hint");
        mText=AccessTools.Method(AccessTools.TypeByName("ArrowQueue.Text"),"T");
        if(build==null||fill==null){MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP: ArrowQueue ModPage.Build/FillPeople not found; the group and search stay");return;}
        h.Patch(build,postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(AfterBuild)));
        h.Patch(fill,postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(AfterPeople)));
        // Lateralus 28 Nov 2026 16:2x ("this whole search system for mod lobbies is completely pointless") and 16:3x ("I want mod lobbies to just
        // always [be] in the mod lobby list by default, unless the player ticks off the 'private' checkbox in the lobby"). ArrowQueue lists a game
        // lobby in the Mod Lobbies list only after its host presses OPEN TO THE SEARCH on its LobbyCard (Flow.BeginOpenExisting -> hub
        // OpenExistingLobby). Now the host's scenario lobby is opened to the list by itself, once a second. The game's own Private box can't decide
        // it: mod lobbies are created Private so they stay out of the game's list (Lateralus 16:3x "the mod lobbies tick off the private lobby by
        // default ... I think we need our own separate checkbox"). So the host gets our own box, "Show in Mod Lobbies", on by default for each new
        // lobby, drawn under the game's Private button; unticking it takes the lobby out of the list (Api.Stop), ticking puts it back.
        // The card's offer stays off (_offer), and for a listed non-ranked lobby the card, the search bar and the search messages stay hidden
        // (Pump result true); a ranked search (Signal._mode r1v1 / rteam) and the lobby map download keep them.
        var card=AccessTools.TypeByName("ArrowQueue.LobbyCard");var pump=card==null?null:AccessTools.Method(card,"Pump");
        fOffer=card==null?null:AccessTools.Field(card,"_offer");fNextOffer=card==null?null:AccessTools.Field(card,"_nextOffer");fHad=card==null?null:AccessTools.Field(card,"_hadSearch");
        if(pump==null||fOffer==null||fNextOffer==null||fHad==null)MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP: ArrowQueue LobbyCard.Pump/_offer not found; the lobby still offers OPEN TO THE SEARCH");
        else
        {
            h.Patch(pump,prefix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(NoOffer)),postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(PumpAfter)));
            T(out var api,"ArrowQueue.Api");T(out var flow,"ArrowQueue.Flow");T(out var game,"ArrowQueue.Game");T(out var sig,"ArrowQueue.Signal");T(out var md,"ArrowQueue.MapDownload");
            pActive=AccessTools.PropertyGetter(api,"Active");mStop=AccessTools.Method(api,"Stop");pWatching=AccessTools.PropertyGetter(flow,"Watching");
            mOpen=AccessTools.Method(flow,"BeginOpenExisting");pInLobby=AccessTools.PropertyGetter(game,"InLobby");pIsHost=AccessTools.PropertyGetter(game,"IsHost");
            mInvite=AccessTools.Method(game,"TryGetInvite");mAllowed=AccessTools.Method(game,"ScenarioAllowed");mPaused=AccessTools.Method(sig,"OpenPausedFor");
            fMode=AccessTools.Field(sig,"_mode");fMapText=AccessTools.Field(md,"Text");fCard=AccessTools.Field(card,"_card");
            autoOff=new object[]{pActive,mStop,pWatching,mOpen,pInLobby,pIsHost,mInvite,mAllowed,mPaused,fMode,fCard}.Any(x=>x==null);
            // Lateralus 28 Nov 2026 16:3x ("can we hide the vanilla private checkbox, since there is no legitimate reason to uncheck it in our mods?"):
            // a public modded lobby would show in the game's own lobby list to unmodded players. The game's Private button in the lobby settings is
            // made invisible and unclickable (it keeps its place, and our box is drawn there), and every lobby is created private.
            h.Patch(AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby.LobbySettings),"Init"),postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(HidePrivate)));
            h.Patch(AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyLauncher),"CreateLobby"),prefix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(ForcePrivate)));
            if(autoOff)MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_LIST: an ArrowQueue member was not found; lobbies are not listed by themselves");
        }
        MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP installed: Mod Lobbies page without group and search, no OPEN TO THE SEARCH card in lobbies (Ranked keeps them)");
    }
    static readonly string[] Hide={"FormatHead","Action","Status","GroupHead","Leave","GroupHint"};
    static void AfterBuild(Transform body)
    {
        try
        {
            var left=body==null?null:body.Find("Left");if(left==null){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP: no Left column");return;}
            var holder=new GameObject("FA hidden group and search");holder.SetActive(false);holder.transform.SetParent(left,false);
            var move=new List<Transform>();
            for(int i=0;i<left.childCount;i++){var c=left.GetChild(i);var n=c.name;if(Array.IndexOf(Hide,n)>=0||n.StartsWith("Mode_")||n.StartsWith("Member"))move.Add(c);}
            foreach(var c in move)c.SetParent(holder.transform,false);
            // Create goes where FORMAT was; ONLINE WITH THE MOD follows it (the same 60/20/24 spacing as before)
            Y(left,"Create",70f);Y(left,"ModHead",130f);Y(left,"ModCount",150f);Y(left,"ModSub",154f);
            if(!logged){logged=true;MelonLogger.Msg($"FREEDOM_ARROW_MOD_LOBBY_NO_GROUP page built: {move.Count} group/search parts hidden");}
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP build: "+e.Message);}
    }
    static void Y(Transform parent,string name,float y)
    {
        var t=parent.Find(name);var rt=t==null?null:t.GetComponent<RectTransform>();
        if(rt!=null)rt.anchoredPosition=new Vector2(rt.anchoredPosition.x,-y);
    }
    static void AfterPeople()
    {
        try
        {
            if(fRows?.GetValue(null) is Transform rows)
                foreach(var t in rows.GetComponentsInChildren<Transform>(true))if(t.name=="Invite"||t.name=="Kick")t.gameObject.SetActive(false);
            if(fHint?.GetValue(null) is Il2CppTMPro.TextMeshProUGUI hint)
                hint.text=mText?.Invoke(null,new object[]{"Игроки в сети с модом. Серые — другая сборка.","Players online with the mod. Grey: another build."}) as string??"Players online with the mod. Grey: another build.";
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP people: "+e.Message);}
    }
}
