using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppTMPro;
using MelonLoader;
using System.Text.Json;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Ranked lobby panel (Lateralus 9 Dec 2026: "we should just design our own UI for the countdown and ranked instructions for the proceedings
// in the lobby"; "go" on the smaller preview, thread 1573561286803980289). Top centre, where the game's READY UP panel is (HideManual fades
// that out in ranked): RANKED tag, map and season, the hub's phase countdown and bar, the four steps (joined, deck 60 s, reveal 5 s, launch)
// and one instruction line. Gold "locked" strips on the map button, the nation rows and Additional settings (RankedLobby refuses those clicks).
// Built from FaUi parts on its own overlay canvas; no Harmony patch. The ArrowQueue card is hidden in ranked unless it shows a map download.
static partial class RankedMenu
{
    static Canvas panelCanvas;static RectTransform panelRoot;static string panelBuiltFor="";static bool panelBroken;
    static TextMeshProUGUI pTimer;static RectTransform pBar;static float nextStripTry;

    static readonly List<GameObject> lockStrips=new();
    const float PW=660,PH=137,BarW=PW-36;
    static readonly Color PanelBg=new(0.055f,0.063f,0.075f,1f),StepOff=new(0.37f,0.38f,0.41f),TipCol=new(0.78f,0.78f,0.78f);
    static Color PhaseColor=>phase=="deck"?Red:Green;
    static int PhaseSeconds=>phase=="deck"?60:phase=="reveal"?5:0;

    static void PanelTick()
    {
        if(panelBroken)return;
        try
        {
            if(!InRankedLobby){if(panelBuiltFor.Length>0)PanelClose();return;}
            var key=lobbyMatch+"|"+phase+"|"+FaUi.Chinese();
            if(key!=panelBuiltFor||!FaUi.Alive(panelRoot))PanelBuild(key);
            float left=Mathf.Max(0f,phaseEndAt-Time.unscaledTime);int total=PhaseSeconds;
            if(pTimer!=null){int s=Mathf.CeilToInt(left);pTimer.text=total>0?$"{s/60}:{s%60:00}":"";}
            if(pBar!=null)pBar.sizeDelta=new Vector2(BarW*(total>0?Mathf.Clamp01(left/total):phase=="launch"?1f:0f),pBar.sizeDelta.y);
            LockStrips();
        }
        catch(Exception e){panelBroken=true;MelonLogger.Error("FREEDOM_ARROW_RANKED_PANEL failed, the plain banner is used this session: "+e.Message);try{PanelClose();}catch{}}
    }
    static void PanelClose()
    {
        if(FaUi.Alive(panelCanvas))panelCanvas.gameObject.SetActive(false);
        foreach(var g in lockStrips)if(FaUi.Alive(g))UnityEngine.Object.Destroy(g);
        lockStrips.Clear();panelBuiltFor="";pTimer=null;pBar=null;
    }
    static string Season()
    {
        string s="SEASON";
        try{if(meJson.Length>0)s=SeasonLabel(JsonDocument.Parse(meJson).RootElement,true);}catch{}
        return FaUi.Chinese()?s.Replace("SEASON","赛季"):s;
    }
    static void PanelBuild(string key)
    {
        if(!FaUi.Alive(panelCanvas))panelCanvas=FaUi.Overlay("FA Ranked Lobby Panel",30000);
        panelCanvas.gameObject.SetActive(true);
        FaUi.ClearChildren(panelCanvas.transform);
        var prev=FaUi.Cur;FaUi.Cur=panelCanvas.transform;
        try
        {
            panelRoot=FaUi.Node("Panel",0,0,PW,PH);
            panelRoot.anchorMin=panelRoot.anchorMax=new Vector2(0.5f,1f);panelRoot.pivot=new Vector2(0.5f,1f);panelRoot.anchoredPosition=new Vector2(0,-10);
            FaUi.Cur=panelRoot;var acc=PhaseColor;const float L=18;
            FaUi.Img(0,0,PW,PH,PanelBg,true);FaUi.Frm(0,0,PW,PH,new Color(0.24f,0.25f,0.27f),1.5f);FaUi.Img(0,0,5,PH,acc);
            // RANKED 2v2 tag, map and season
            var tagBg=FaUi.Img(L,10,80,26,Gold);
            var tag=FaUi.Txt(L+10,10,200,26,FaUi.T("RANKED ","排位 ")+rankedFormat.ToUpperInvariant().Replace("V","v"),16.5f,new Color(0.08f,0.08f,0.08f),true);
            float tw=tag.preferredWidth;tag.rectTransform.sizeDelta=new Vector2(tw+2,26);tagBg.rectTransform.sizeDelta=new Vector2(tw+20,26);
            FaUi.Txt(L+tw+32,10,PW-tw-230,26,(rankedMap+" · "+Season()).ToUpperInvariant(),16f,FaUi.Dim,true);
            pTimer=FaUi.Txt(PW-18-170,4,170,60,"",42f,acc,true,TextAlignmentOptions.MidlineRight);
            // title
            string title=phase switch{"join"=>FaUi.T("WAITING FOR PLAYERS","等待玩家加入"),"deck"=>FaUi.T("PICK YOUR DECK","选择你的卡组"),
                "reveal"=>FaUi.T("DECKS REVEALED","卡组已公开"),_=>FaUi.T("LAUNCHING","正在开始")};
            FaUi.Txt(L,40,PW-220,28,title,22.5f,FaUi.Main,true);
            // countdown bar
            FaUi.Img(L,72,BarW,5,new Color(0.18f,0.19f,0.21f));pBar=FaUi.Img(L,72,BarW,5,acc).rectTransform;
            // steps
            string[] steps={FaUi.T("Players joined","玩家已加入"),FaUi.T("Pick deck · 60 s","选择卡组 · 60 秒"),FaUi.T("Decks revealed · 5 s","公开卡组 · 5 秒"),FaUi.T("Launch","开始")};
            int active=phase switch{"join"=>0,"deck"=>1,"reveal"=>2,_=>3};float xs=L;
            for(int i=0;i<steps.Length;i++)
            {
                bool done=i<active,cur=i==active;var col=done?Green:cur?acc:StepOff;
                if(done||cur)FaUi.Img(xs,91,14,14,col);else FaUi.Frm(xs,91,14,14,col,2);
                var t=FaUi.Txt(xs+20,87,260,22,steps[i],14f,cur?FaUi.Main:done?FaUi.Dim:StepOff,cur);
                xs+=20+t.preferredWidth+10;
                if(i<steps.Length-1){FaUi.Img(xs,97,10,2,StepOff);xs+=18;}
            }
            string tip=phase switch{"join"=>FaUi.T("Everyone in the match is joining this lobby.","比赛中的所有玩家正在加入此大厅。"),
                "deck"=>FaUi.T("Choose your deck under your name. Enemy decks stay hidden until the reveal.","在你的名字下方选择卡组。敌方卡组在公开前保持隐藏。"),
                "reveal"=>FaUi.T("Check the enemy decks. The match starts by itself, no ready button.","查看敌方卡组。比赛将自动开始，无需准备。"),
                _=>FaUi.T("The match is starting.","比赛即将开始。")};
            FaUi.Txt(L,111,BarW,20,tip,13.5f,TipCol);
        }
        finally{FaUi.Cur=prev;}
        panelBuiltFor=key;
        MelonLogger.Msg($"FREEDOM_ARROW_RANKED_PANEL {lobbyMatch} phase {phase} shown ({rankedFormat}, {rankedMap})");
    }

    // gold strips on the controls RankedLobby refuses; parented to the game's own objects so they follow its layout
    static void LockStrips()
    {
        if(lockStrips.Count==3&&lockStrips.TrueForAll(g=>FaUi.Alive(g)))return;
        if(Time.unscaledTime<nextStripTry)return;nextStripTry=Time.unscaledTime+1f;
        foreach(var g in lockStrips)if(FaUi.Alive(g))UnityEngine.Object.Destroy(g);lockStrips.Clear();
        var ls=UnityEngine.Object.FindObjectOfType<LobbySettings>();if(ls==null)return;
        Strip(ls._mapScenarioSelectionButton?.transform,FaUi.T("RANKED MAP · LOCKED","排位地图 · 已锁定"),0);
        Strip(ls._forcesContainer,FaUi.T("NATIONS LOCKED IN RANKED","排位中国家已锁定"),1);
        Strip(ls._publicOptionsButton?.transform,FaUi.T("LOCKED IN RANKED","排位中已锁定"),2);
        if(lockStrips.Count>0)MelonLogger.Msg($"FREEDOM_ARROW_RANKED_PANEL lock strips: {lockStrips.Count}/3");
    }
    // mode 0: inside the bottom edge, 1: just below, 2: covering the control
    static void Strip(Transform parent,string text,int mode)
    {
        if(parent==null||parent.WasCollected)return;
        var go=new GameObject("FaRankedLock");var rt=go.AddComponent<RectTransform>();rt.SetParent(parent,false);
        go.AddComponent<LayoutElement>().ignoreLayout=true;
        if(mode==2){rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;}
        else{rt.anchorMin=new Vector2(0,0);rt.anchorMax=new Vector2(1,0);rt.pivot=new Vector2(0.5f,mode==0?0f:1f);rt.anchoredPosition=new Vector2(0,mode==0?0:-6);rt.sizeDelta=new Vector2(0,28);}
        var bg=go.AddComponent<Image>();bg.color=new Color(0.04f,0.043f,0.05f,1f);bg.raycastTarget=false;
        void Edge(Vector2 a0,Vector2 a1,Vector2 size){var e=new GameObject("Edge").AddComponent<RectTransform>();e.SetParent(rt,false);e.anchorMin=a0;e.anchorMax=a1;e.pivot=new Vector2(0.5f,0.5f);e.sizeDelta=size;e.anchoredPosition=Vector2.zero;var i=e.gameObject.AddComponent<Image>();i.color=Gold;i.raycastTarget=false;}
        Edge(new Vector2(0,1),new Vector2(1,1),new Vector2(0,2));Edge(new Vector2(0,0),new Vector2(1,0),new Vector2(0,2));
        Edge(new Vector2(0,0),new Vector2(0,1),new Vector2(2,0));Edge(new Vector2(1,0),new Vector2(1,1),new Vector2(2,0));
        var t=new GameObject("Text").AddComponent<TextMeshProUGUI>();t.rectTransform.SetParent(rt,false);t.rectTransform.anchorMin=Vector2.zero;t.rectTransform.anchorMax=Vector2.one;
        t.rectTransform.offsetMin=t.rectTransform.offsetMax=Vector2.zero;var f=FaUi.GameFont();if(f!=null)t.font=f;
        t.fontSize=15;t.fontStyle=FontStyles.Bold;t.color=Gold;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;t.enableWordWrapping=false;t.text=text;
        lockStrips.Add(go);
    }
}
