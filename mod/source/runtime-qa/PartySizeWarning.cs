using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network;
using Il2CppNetworkCommon.Enums;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Oversized-party warning (Osama 22 Nov 2026 00:40 PST, thread 1573561286803980289: "our game should have a big warning pop up whenever the
// players play a larger party compared to the map. for example when they play 5v5 on a 2v2 map, there should be a popup warning that covers the
// ready button and there's a button to remove the popup"). In a lobby on an [FA] [NvN] map, when a team has more than N players (humans and
// bots), a large English + 中文 panel is drawn over the top-centre Ready / Launch button (NetworkStatusTopPanel._button), and Ready and Launch
// are blocked (NetworkStatusTopPanel.OnButtonClick, NetworkLobbyService.ChangeClientReadyStatus) until the player presses Dismiss. It shows
// again if the map changes or the party grows. Other players' lobbies and maps without an [NvN] tag are not affected.
static class PartySizeWarning
{
    static bool inMenu;
    static string active,dismissed,map;
    static int mapSize,party;
    static RectTransform readyButton;
    static bool failed;
    static bool Showing=>inMenu&&active!=null&&active!=dismissed;

    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(NetworkStatusTopPanel),"OnButtonClick")??throw new MissingMethodException("NetworkStatusTopPanel.OnButtonClick"),
            prefix:new HarmonyMethod(typeof(PartySizeWarning),nameof(BlockClick)));
        h.Patch(AccessTools.Method(typeof(NetworkStatusTopPanel),"OnInitialize")??throw new MissingMethodException("NetworkStatusTopPanel.OnInitialize"),
            postfix:new HarmonyMethod(typeof(PartySizeWarning),nameof(TopPanel)));
        h.Patch(AccessTools.Method(typeof(NetworkLobbyService),nameof(NetworkLobbyService.ChangeClientReadyStatus))??throw new MissingMethodException("NetworkLobbyService.ChangeClientReadyStatus"),
            prefix:new HarmonyMethod(typeof(PartySizeWarning),nameof(BlockReady)));
        MelonLogger.Msg("FREEDOM_ARROW_PARTY_SIZE installed: warning over Ready when a team is larger than the [NvN] map");
    }

    public static void SceneChanged(string scene){inMenu=scene=="Hangar_Scene";if(!inMenu)active=null;}

    static void TopPanel(NetworkStatusTopPanel __instance)
    {
        LobbyParts.Seen(__instance);
        try{readyButton=__instance._button?.GetComponent<RectTransform>();}catch{readyButton=null;}
    }

    static bool BlockClick()
    {
        if(!Showing)return true;
        MelonLogger.Msg($"FREEDOM_ARROW_PARTY_SIZE Ready/Launch blocked until the warning is dismissed ({map}, {party} per team)");
        return false;
    }

    static bool BlockReady(bool __1)=>!(__1&&Showing);

    public static void Tick()
    {
        if(!inMenu||failed||Time.frameCount%15!=0)return;
        try
        {
            GameServices.TryGetService<NetworkLobbyService>(out var lobby,false);
            var st=lobby?.State;
            if(lobby==null||lobby.LobbyId==0||st?.Teams==null){active=null;return;}
            map=st.ScenarioMeta?.Name??"";mapSize=0;
            // 0.9.6: size from the map list (MapSizes.cs); a [4v4] map is made for up to 5 per team.
            if(MapSizes.SizeOf(map) is string size&&MapSizes.PlayersPerTeam(size) is int per&&per>0)mapSize=per;
            if(mapSize==0){active=null;return;}
            party=0;
            foreach(var side in new[]{TeamSide.Alpha,TeamSide.Bravo})
            {
                if(!st.Teams.TryGetValue(side,out var team)||team?.Slots==null)continue;
                int n=0;
                foreach(var s in team.Slots)if(s!=null&&(s.Status==LobbySlotStatus.Occupied||s.Status==LobbySlotStatus.OccupiedByBot))n++;
                party=Math.Max(party,n);
            }
            var key=party>mapSize?$"{lobby.LobbyId}|{map}|{party}":null;
            if(key!=null&&key!=active){PickLanguage();MelonLogger.Msg($"FREEDOM_ARROW_PARTY_SIZE warning: {map} is {mapSize}v{mapSize}, a team has {party}");}
            active=key;
        }
        catch(Exception e){failed=true;active=null;MelonLogger.Error("FREEDOM_ARROW_PARTY_SIZE_FAILED: warning off. "+e.Message);}
    }

    // Osama 22 Nov 16:1x: "Can we make the warning message change based on language selection" / "So we don't have Chinese and English in the
    // same pop up": one language, from the game's own language setting (LocalizationService.CurrentLanguage, as ArrowQueue and HudQuick read it).
    // A Chinese setting (code starting "zh" or containing "chin") shows Chinese; every other language shows English. Read each time the warning
    // appears; the code is logged once per change.
    static readonly string[] En={"WARNING: TOO MANY PLAYERS FOR THIS MAP","Oversized teams cause balance issues. We encourage playing maps at their recommended size.","Dismiss and play anyway"};
    static readonly string[] Zh={"警告：玩家人数超过地图设计","超出人数会导致平衡问题。我们鼓励按地图推荐人数进行游戏。","关闭并继续"};
    static string lang="";static string[] text=En;
    static void PickLanguage()
    {
        string code="";
        try
        {
            GameServices.TryGetService<Il2CppBrokenArrow.Shared.Ecs.Localization.LocalizationService>(out var loc,false);
            code=loc?.CurrentLanguage??"";
        }
        catch{code="";}
        if(code==lang)return;
        lang=code;var c=code.Trim().ToLowerInvariant();
        text=c.StartsWith("zh")||c.Contains("chin")?Zh:En;
        MelonLogger.Msg($"FREEDOM_ARROW_PARTY_SIZE language '{code}': {(text==Zh?"Chinese":"English")}");
    }
    // Osama 22 Nov 15:3x: "make the warning a little bit smaller it takes up a massive portion of the screen": about two thirds of the
    // approved size (860 px wide, body 24 px, title 34 px, button 560x46 at 1080p); wording and colours unchanged.
    // Seen in game 22 Nov 15:22 (1920x1080): the 53 px English title wrapped to two lines, so the title block overflowed the fixed 128 px row and
    // its top was cut off at the screen edge. The panel is now sized to its text: the English title shrinks (not below the body size) until it
    // Menu overhaul phase 3 (Lateralus 2 Dec 2026 16:5x): the panel is uGUI on an FA overlay canvas (FaUi.Overlay) instead of IMGUI, so it
    // uses the game's font and scaling and is clicked like any game button. Same size, colours, wording and placement over Ready / Launch.
    static Canvas canvas;static RectTransform panel;static string built;
    public static void Draw()
    {
        bool show=Showing;
        if(!show){if(FaUi.Alive(panel)&&panel.gameObject.activeSelf)panel.gameObject.SetActive(false);return;}
        try
        {
            if(!FaUi.Alive(canvas)){canvas=FaUi.Overlay("FA_PartySizeWarning");panel=null;}
            string key=active+"|"+text[0];
            if(!FaUi.Alive(panel)||built!=key){built=key;Build();}
            if(!panel.gameObject.activeSelf)panel.gameObject.SetActive(true);
            // Lateralus 17 Dec 2026 (dev.8): the READY panel moved to the left column (LobbyFrame), and the warning followed it over the flags. It
            // is now a compact bar in the top-centre strip of the screen, where the READY panel used to be (screen-space overlay, screen pixels).
            float sc=canvas.transform.localScale.x;
            panel.position=new Vector3(Screen.width/2f,Screen.height-6*sc,0);
            var half=panel.sizeDelta.x*sc/2;var pos=panel.position;panel.position=new Vector3(Mathf.Clamp(pos.x,half+10,Screen.width-half-10),Mathf.Min(pos.y,Screen.height-8*sc),0);
        }
        catch(Exception e){failed=true;active=null;MelonLogger.Error("FREEDOM_ARROW_PARTY_SIZE_FAILED: warning off. "+e.Message);}
    }
    static void Build()
    {
        if(FaUi.Alive(panel))UnityEngine.Object.Destroy(panel.gameObject);
        // compact bar (dev.8 request): title and text on the left, the dismiss button on the right, about 96 units tall
        const float W=1000,H=96,pad=10,BW=230;
        var go=new GameObject("Panel");panel=go.AddComponent<RectTransform>();panel.SetParent(canvas.transform,false);
        panel.anchorMin=panel.anchorMax=new Vector2(0,0);panel.pivot=new Vector2(0.5f,1);
        FaUi.Cur=panel;
        panel.sizeDelta=new Vector2(W,H);
        var border=FaUi.Img(-3,-3,W+6,H+6,new Color(1f,0.42f,0.42f,1f));
        var fill=FaUi.Img(0,0,W,H,new Color(0.70f,0.06f,0.08f,0.98f),true);
        float tw=W-BW-3*pad;
        var title=FaUi.Txt(pad,pad,tw,30,text[0],24,Color.white,true,Il2CppTMPro.TextAlignmentOptions.Left);
        title.enableAutoSizing=true;title.fontSizeMin=16;title.fontSizeMax=24;
        var body=FaUi.Txt(pad,pad+32,tw,H-pad*2-32,text[1],16,Color.white,false,Il2CppTMPro.TextAlignmentOptions.TopLeft,true);
        body.enableAutoSizing=true;body.fontSizeMin=12;body.fontSizeMax=16;
        float bx=W-BW-pad,by=(H-44)/2;
        var btn=FaUi.Img(bx,by,BW,44,new Color(0.15f,0.02f,0.03f,1f),true);FaUi.Frm(bx,by,BW,44,new Color(1,1,1,0.7f));
        var bt=FaUi.Txt(bx+6,by,BW-12,44,text[2],18,Color.white,true,Il2CppTMPro.TextAlignmentOptions.Center);bt.enableAutoSizing=true;bt.fontSizeMin=12;bt.fontSizeMax=18;
        FaUi.Click(bx,by,BW,44,()=>{dismissed=active;MelonLogger.Msg($"FREEDOM_ARROW_PARTY_SIZE dismissed ({map}, {party} per team)");},btn,"party warning dismiss");
    }
}
