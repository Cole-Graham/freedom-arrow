using System.Globalization;
using System.Text.Json;
using HarmonyLib;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The Mod server card with one row per kind of game (Lateralus 31 Dec 2026, thread Lateralus2: "come up with a few proposals to make it more detailed showing status for different types of game modes", then "yeah go with C,
// and gold is good for ranked"). RANKED, PvP, LLM AI, FREEDOM ARROW AI: what goes on there now and a button. JOIN when a lobby is open, else PLAY: the Ranked page, the Multiplayer page with only that kind listed, or the
// DeepSeek pop-up.
// - Our panel is a child of ArrowQueue's card (ModStatus._copy) and covers it; the card's own parts are switched off under it. Without a connection the panel shows the reason (ModServerCard.NotConnected).
// - The numbers come from the hub (ModeStatus, every 5 s while the card is on screen). For them every client tells the hub what it plays (ReportMode), from its lobby; an older client counts only in the totals.
// - The right column of the Home page is three boxes placed by hand (measured on Osama's PC, 1080 units high): Server Status at 128, News at 280, 405 high, and the DLC carousel at 722, 150 high, which the game shows only to
//   players without the free Baltic DLC. ArrowQueue moved only the news, onto the DLC box. Now both stand under our panel: each frame a box that is too high is pushed down; 262 + 200 + 405 + 150 ends at 1037.
// Called from the postfix on ArrowQueue.ModStatus.Fill that was there before (ModServerCard.Fill); no new hook. Log: FREEDOM_ARROW_MOD_SERVER_MODES. The first error turns it off and ArrowQueue's card is back.
static partial class ModServerCard
{
    const float W=488,H=200;
    static bool modesOff;static GameObject panel;static Transform card;static string drawn="";static int modeLogs;
    static volatile string modesAnswer;static float nextModes;static readonly Dictionary<string,(int lobbies,int matches,int players)> rows=new();static int search1,searchT;static float modesAt=-100f;
    static void ModeLog(string s){if(modeLogs++<30)MelonLogger.Msg("FREEDOM_ARROW_MOD_SERVER_MODES "+s);}
    static void ModesFail(Exception e)
    {
        modesOff=true;MelonLogger.Error("FREEDOM_ARROW_MOD_SERVER_MODES first error, off for this session (the plain card is back): "+(e.InnerException??e));
        try{if(FaUi.Alive(panel))UnityEngine.Object.Destroy(panel);if(FaUi.Alive(card))for(int i=0;i<card.childCount;i++)card.GetChild(i).gameObject.SetActive(true);}catch{}
    }

    // once a second from ModServerCard.Fill; line = the version or connection message
    static void Modes(object online,bool fresh,string color,string line)
    {
        if(modesOff)return;
        try
        {
            if(AccessTools.Field(AccessTools.TypeByName("ArrowQueue.ModStatus"),"_copy")?.GetValue(null) is not GameObject go||!FaUi.Alive(go))return;
            card=go.transform;
            if(!FaUi.Alive(panel)||panel.transform.parent!=card)
            {
                for(int i=0;i<card.childCount;i++)card.GetChild(i).gameObject.SetActive(false);
                panel=new GameObject("FA_ServerModes");var rt=panel.AddComponent<RectTransform>();rt.SetParent(card,false);rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);rt.anchoredPosition=Vector2.zero;rt.sizeDelta=new Vector2(W,H);
                var g=go.GetComponent<CanvasGroup>();if(g!=null)g.interactable=g.blocksRaycasts=true;
                drawn="";ModeLog($"panel made on the card {go.GetComponent<RectTransform>().rect.size}");
            }
            if(modesAnswer is string a){modesAnswer=null;Read(a);}
            float now=Time.unscaledTime;if(fresh&&now>=nextModes&&go.activeInHierarchy){nextModes=now+5f;RankedMenu.HubCall("ModeStatus",j=>modesAnswer=j);}
            var st=Of2(online,"states");string counts=fresh?FaUi.T($"{Num(online,"total")} online  ·  {Num(st,"lobby")} in a lobby  ·  {Num(st,"battle")} in battle",$"{Num(online,"total")} 在线  ·  {Num(st,"lobby")} 在大厅  ·  {Num(st,"battle")} 战斗中"):"";
            bool known=now-modesAt<20f;string key=$"{fresh}|{color}|{line}|{counts}|{known}|{search1}|{searchT}|{string.Join(",",rows.Select(r=>r.Key+r.Value))}|{version}|{FaUi.Chinese()}";
            if(key==drawn)return;drawn=key;Draw(fresh,color,line,counts,known);
        }
        catch(Exception e){ModesFail(e);}
    }
    static object Of2(object o,string n)=>o==null?null:AccessTools.Property(o.GetType(),n)?.GetValue(o)??AccessTools.Field(o.GetType(),n)?.GetValue(o);
    static int Num(object o,string n)=>Of2(o,n) is int i?i:0;
    static void Read(string json)
    {
        using var d=JsonDocument.Parse(json);var r=d.RootElement;
        foreach(var k in new[]{"ranked","pvp","llm","fa"}){var m=r.GetProperty(k);rows[k]=(m.GetProperty("lobbies").GetInt32(),m.GetProperty("matches").GetInt32(),m.GetProperty("players").GetInt32());}
        var q=r.GetProperty("searching");search1=q.TryGetProperty("r1v1",out var a)?a.GetInt32():0;searchT=q.TryGetProperty("rteam",out var b)?b.GetInt32():0;
        if(modesAt<0)ModeLog("first numbers: "+json);modesAt=Time.unscaledTime;
    }

    static void Draw(bool fresh,string color,string line,string counts,bool known)
    {
        var was=FaUi.Cur;FaUi.ClearChildren(panel.transform);FaUi.Cur=panel.transform;
        try
        {
            FaUi.Img(0,0,W,H,new Color(0.043f,0.055f,0.059f,0.94f),true);FaUi.Frm(0,0,W,H,new Color(0.75f,0.8f,0.78f,0.6f));
            var title=FaUi.Txt(16,10,330,24,FaUi.T("Mod server · Freedom Arrow","模组服务器 · Freedom Arrow"),16,FaUi.Main,true);
            var dot=FaUi.Img(16+Mathf.Ceil(title.preferredWidth)+10,17,10,10,fresh?new Color(0.2f,0.88f,0.37f):new Color(0.95f,0.3f,0.25f));dot.sprite=PreviewDots.Picture();
            FaUi.Txt(W-16-120,10,120,24,"v"+version,13,FaUi.Main,false,TextAlignmentOptions.MidlineRight);
            ColorUtility.TryParseHtmlString(color,out var c);
            if(!fresh){FaUi.Txt(24,60,W-48,120,line,15,c,false,TextAlignmentOptions.Center,true);return;}
            // the counts go when the message is a long one (another version)
            bool good=color==Green;var msg=FaUi.Txt(16,34,good?160:W-32,20,line,13,c);msg.fontSizeMax=13;msg.fontSizeMin=9;msg.enableAutoSizing=true;
            if(good)FaUi.Txt(180,34,W-196,20,counts,13,FaUi.Dim,false,TextAlignmentOptions.MidlineRight);
            string N(int n,string one,string many,string zh)=>FaUi.T(n+" "+(n==1?one:many),n+" "+zh);
            for(int i=0;i<4;i++)
            {
                string k=i==0?"ranked":i==1?"pvp":i==2?"llm":"fa";var (lobbies,matches,_)=rows.TryGetValue(k,out var v)?v:default;float y=60+i*34;
                FaUi.Img(10,y,W-20,30,new Color(1,1,1,0.06f));
                if(i==0)FaUi.Tag(16,y+15,FaUi.T("RANKED","排位"),RankedGold,18);else FaUi.Tag(16,y+15,i-1,18);
                bool open=i==0?search1+searchT>0:lobbies>0;
                string text=!known?"…":i==0&&open?(search1>0&&searchT>0?FaUi.T($"1v1: {search1} · TEAM: {searchT} searching",$"1v1：{search1} · 组队：{searchT} 匹配中"):search1>0?FaUi.T($"{search1} searching 1v1",$"{search1} 人匹配 1v1"):FaUi.T($"{searchT} searching TEAM",$"{searchT} 人匹配组队"))
                    :open?N(lobbies,"open lobby","open lobbies","个开放大厅"):matches>0?N(matches,"match running","matches running","场比赛进行中"):i==0?FaUi.T("nobody is searching","无人匹配"):FaUi.T("no open lobbies","没有开放大厅");
                FaUi.Txt(190,y,208,30,text,13.5f,open?FaUi.Main:FaUi.Dim,open,TextAlignmentOptions.MidlineRight);
                int kind=i-1;FaUi.TextButton(W-16-62,y+3,62,24,i>0&&open?FaUi.T("JOIN","加入"):FaUi.T("PLAY","开始"),13,open?FaUi.Green:FaUi.Main,true,()=>Go(kind),"mod server card "+k);
            }
        }
        finally{FaUi.Cur=was;}
    }
    static readonly Color RankedGold=new Color32(168,126,24,255);
    static void Go(int kind)
    {
        ModeLog("clicked: "+(kind<0?"ranked":FaUi.Kinds[kind].Name));
        if(kind<0){RankedMenu.OpenFromHome(search1==0&&searchT>0?"rteam":search1>0?"r1v1":null);return;}
        MenuNav.SelectPlay("Mod server card");
        if(kind==1&&!RankedMenu.InGameLobby())DeepSeekLobby.Popup("");else ModLobbiesPage.OpenKind(kind);
    }

    // ---------- every frame in the menus ----------
    static RectTransform home,news,dlc;static float nextFind;static bool newsSaid,dlcSaid;
    static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> ca=new(4),cb=new(4);
    internal static void Tick(float now)
    {
        try{Report(now);}catch(Exception e){if(!reportOff){reportOff=true;MelonLogger.Error("FREEDOM_ARROW_MOD_SERVER_MODES report off for this session, this player counts only in the totals: "+(e.InnerException??e).Message);}}
        if(modesOff||!FaUi.Alive(panel)||!panel.activeInHierarchy)return;
        try
        {
            if(!FaUi.Alive(home)||card.parent!=home){home=card.parent.GetComponent<RectTransform>();news=dlc=null;}
            if((!FaUi.Alive(news)||!FaUi.Alive(dlc))&&now>=nextFind)
            {
                nextFind=now+2f;
                for(int i=0;i<home.childCount;i++){var t=home.GetChild(i);if(t.name=="News")news=t.GetComponent<RectTransform>();else if(t.name=="DLCButton")dlc=t.GetComponent<RectTransform>();}
            }
            var over=panel.GetComponent<RectTransform>();
            if(FaUi.Alive(news)&&news.gameObject.activeInHierarchy){Under(news,over,ref newsSaid,"news");over=news;}
            if(FaUi.Alive(dlc)&&dlc.gameObject.activeInHierarchy)Under(dlc,over,ref dlcSaid,"DLC box");
        }
        catch(Exception e){ModesFail(e);}
    }
    // only ever down: the game's fly-in puts the box back on its own place at its end, and the next frame it is pushed again
    static void Under(RectTransform box,RectTransform above,ref bool said,string what)
    {
        above.GetWorldCorners(ca);box.GetWorldCorners(cb);
        float d=box.parent.InverseTransformVector(new Vector3(0,cb[1].y-ca[0].y,0)).y+10f;if(d<=0.5f)return;
        box.anchoredPosition-=new Vector2(0,d);if(!said){said=true;ModeLog(FormattableString.Invariant($"{what} moved down by {d:0}, now at {box.anchoredPosition.y:0}"));}
    }

    // what this player plays: said when it changes and to each new connection. Kept through loading and the battle; cleared after 30 s in the menu without a lobby, so an offline game later is not counted under it.
    static bool reportOff;static float nextReport,idleSince=-1f;static string mode="",match="",toldMode="";static object toldLink;
    static void Report(float now)
    {
        if(reportOff||now<nextReport)return;nextReport=now+1f;
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService>(out var l,false);long id=l?.LobbyId??0;
        if(id!=0)
        {
            idleSince=-1f;string map=l.State?.ScenarioMeta?.Name??"";if(map.Length==0)return;
            mode=RankedMenu.InRankedLobby?"ranked":VsAiLobby.IsGpt(map)?"llm":VsAiLobby.Current||ModLobbiesPage.IsPveName(map)?"fa":"pvp";match=id.ToString(CultureInfo.InvariantCulture);
        }
        else if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Hangar_Scene"){if(idleSince<0f)idleSince=now;if(now-idleSince>30f)mode=match="";}
        var link=RankedMenu.Link;string tell=mode+"|"+match;if(link==null||tell==toldMode&&ReferenceEquals(link,toldLink))return;
        if(mode.Length==0&&toldMode.Length==0){toldLink=link;toldMode=tell;return;}   // nothing to clear
        if(RankedMenu.HubCall("ReportMode",_=>{},mode,match)){toldMode=tell;toldLink=link;}
    }
}
