using System.Text.Json;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The pop-up behind the Play tab's DeepSeek card (Lateralus 31 Dec 2026, thread Lateralus2: "when a player clicks on the DeepSeek button in play menu, it should pop up with an option to create new lobby or join existing
// lobby. If there are no existing public deepseek lobbies, the join existing lobby button should be greyed out. A public lobby is any that have the "show in lobby list" box checked off. Make sure it handles race
// conditions between multiple users trying to join the same existing lobby").
// - The number of open lobbies comes from the hub (DeepSeekOpen), every 2 s while the pop-up is open: same build, box on, a slot free that nobody is on his way to.
// - JOIN asks the hub (DeepSeekJoin), which picks the fullest lobby and reserves one of its slots in the same step. Then the game moves as for a team the matchmaker found (MoveStep). PLAY in the lobby list and a
//   lobby invite into a DeepSeek lobby go the same way, so no slot is given twice. When the lobby is full or gone, the pop-up says so and offers the next one.
// - On the way the hub is asked every 3 s if the lobby is still there, for a team the matchmaker found as well. A failed join gives the slot back (giveUp).
// - Steam invites and join links do not ask the hub. If one of those takes the slot, the host's game removes the player without a slot (Seats) and the pop-up comes back with the reason.
// No hook. Log: FREEDOM_ARROW_DEEPSEEK.
static partial class DeepSeekLobby
{
    static Canvas pop;static bool popShown;static string popNote="",popDrawn="";
    static volatile string openAnswer,joinAnswer,wayAnswer;static int openLobbies=-1,openSlots;static float openAt=-1f,nextOpen,joinAsked=-1f,nextWay;static bool wayGone;
    static bool joinMove,unseated;static int want=Old;   // the team size picked in the pop-up; kept until the game closes

    internal static void Popup(string why)
    {
        popNote=why;popShown=true;popDrawn="";nextOpen=0;openLobbies=-1;openAt=Time.unscaledTime;
        Say("pop-up opened"+(why.Length>0?": "+why:""));
    }
    static void ClosePopup(){popShown=false;popDrawn="";if(FaUi.Alive(pop))pop.gameObject.SetActive(false);}

    internal static void Join(string how,string id)
    {
        float now=Time.unscaledTime;if(moving||joinAsked>0f)return;
        if(RankedMenu.InRankedLobby){Say("join refused: in a ranked lobby");return;}
        long at=Lobby()?.LobbyId??0;var r=new Dictionary<string,object>{["at"]=at==0?"":at.ToString()};if(how.Length>0)r[how]=id;
        joinAnswer=null;if(!RankedMenu.HubCall("DeepSeekJoin",j=>joinAnswer=j,r)){Popup(NoServer);return;}
        joinAsked=now;Say($"asked for a slot ({(how.Length>0?how+" "+id:"any open lobby")})");
    }
    static string NoServer=>FaUi.T("No connection to the lobby server.","无法连接大厅服务器。");
    static void GiveUp()=>RankedMenu.HubCall("DeepSeekSync",_=>{},new Dictionary<string,object>{["lobby"]="",["giveUp"]=true});
    // the move to an open lobby did not work; false when it was a move of the matchmaker
    static bool JoinFailed(string why)
    {
        if(!joinMove)return false;
        joinMove=false;goodbyeUntil=-1f;GiveUp();Say("join failed: "+why);
        if(here!=0)Left(Time.unscaledTime);goodbyeUntil=-1f;Popup(why);return true;
    }

    static void JoinTick(float now)
    {
        if(joinAnswer is string j)
        {
            joinAnswer=null;if(joinAsked>0f){joinAsked=-1f;
            using var d=JsonDocument.Parse(j);var r=d.RootElement;
            if(r.GetProperty("ok").GetBoolean())
            {
                if(!Ready()){GiveUp();Popup(FaUi.T("Could not get into the lobby.","无法进入大厅。"));return;}
                mStop.Invoke(null,new object[]{true,false});   // a ranked search of this player ends
                var l=Lobby();BeginMove(r.GetProperty("move"),r.GetProperty("moveHost").GetString()??"",l,l?.LobbyId??0,now);joinMove=true;nextWay=now+3f;wayAnswer=null;ClosePopup();
            }
            else Popup(r.GetProperty("why").GetString() switch
            {
                "full"=>FaUi.T("That lobby has just been filled.","该大厅刚刚满员。"),
                "gone"=>FaUi.T("That lobby is closed.","该大厅已关闭。"),
                _=>FaUi.T("The last open slot has just been taken.","最后一个空位刚刚被占用。"),
            });}
            else GiveUp();   // an answer after the 6 s: nobody waits for that slot any more
        }
        if(joinAsked>0f&&now-joinAsked>6f){joinAsked=-1f;Popup(FaUi.T("The lobby server did not answer. Try again.","大厅服务器没有响应，请重试。"));}
        if(moving)   // a team the matchmaker found asks too (Virgil V783 2): before, it waited the whole 45 s for a lobby that was closed
        {
            if(wayAnswer is string w)
            {
                wayAnswer=null;bool gone;using(var d=JsonDocument.Parse(w))gone=d.RootElement.TryGetProperty("gone",out var g)&&g.ValueKind==JsonValueKind.True;
                wayGone|=gone;   // the hub says it once, and he may still be on his way out of his old lobby then
            }
            if(wayGone)
            {
                var l=Lobby();long at=l?.LobbyId??0;string shut=FaUi.T("The host closed the lobby.","房主已关闭大厅。");
                if(at==0){moving=wayGone=false;EndJoin(l);if(!JoinFailed(shut))MoveFailed(shut,now);return;}
                if(at==moveFrom&&nextMove==0f&&!joinMove){moving=wayGone=false;note=shut;noteUntil=now+12f;Say("the lobby that was found is closed: he stays in his own");return;}
            }
            if(now>=nextWay){nextWay=now+3f;RankedMenu.HubCall("DeepSeekSync",a=>wayAnswer=a,new Dictionary<string,object>{["lobby"]=""});}
        }
        if(!popShown)return;
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene"||moving||createAt>0f){ClosePopup();return;}
        if(openAnswer is string o){openAnswer=null;using var d=JsonDocument.Parse(o);openLobbies=d.RootElement.GetProperty("lobbies").GetInt32();openSlots=d.RootElement.GetProperty("slots").GetInt32();openAt=now;}
        if(now-openAt>6f)openLobbies=-2;   // no answer: an old hub or no connection
        if(now>=nextOpen){nextOpen=now+2f;RankedMenu.HubCall("DeepSeekOpen",a=>openAnswer=a);}
        string key=$"{openLobbies}|{openSlots}|{joinAsked>0f}|{popNote}|{want}|{FaUi.Chinese()}";if(key==popDrawn&&FaUi.Alive(pop))return;
        popDrawn=key;DrawPopup();
    }
    static void DrawPopup()
    {
        if(!FaUi.Alive(pop))pop=FaUi.Overlay("FA DeepSeek Pop-up",31000);
        pop.gameObject.SetActive(true);FaUi.ClearChildren(pop.transform);
        var was=FaUi.Cur;FaUi.Cur=pop.transform;
        try
        {
            const float W=560,L=28,BW=W-2*L;float sh=Sizes?62:0,H=336+sh;
            var back=FaUi.Img(0,0,10,10,new Color(0,0,0,0.6f),true);var brt=back.rectTransform;brt.anchorMin=Vector2.zero;brt.anchorMax=Vector2.one;brt.offsetMin=brt.offsetMax=Vector2.zero;
            FaUi.Click(0,0,10,10,ClosePopup,back,"deepseek pop-up outside");
            var root=FaUi.Node("Card",0,0,W,H);root.anchorMin=root.anchorMax=root.pivot=new Vector2(0.5f,0.5f);root.anchoredPosition=Vector2.zero;FaUi.Cur=root;
            FaUi.Img(0,0,W,H,Bg,true);FaUi.Frm(0,0,W,H,new Color(0.24f,0.25f,0.27f),1.5f);FaUi.Img(0,0,W,4,Blue);
            var title=FaUi.Txt(L,22,300,34,"DEEPSEEK",26,FaUi.Main,true);FaUi.Tag(L+Mathf.Ceil(title.preferredWidth)+14,40,1,22);
            FaUi.Txt(L,58,BW,24,popNote.Length>0?popNote:Sizes?FaUi.T("Your team against an AI general that is constantly learning.","与队友一起对抗不断学习的 AI 将军。"):FaUi.T("Your team against an AI general that thinks.","与队友一起对抗会思考的 AI 将军。"),15,popNote.Length>0?new Color(1f,0.75f,0.3f):FaUi.Dim);
            void Big(float y,string text,string sub,Color c,bool on,Action a)
            {
                var b=FaUi.Img(L,y,BW,72,on?c:new Color(0.13f,0.14f,0.15f),on);
                FaUi.Txt(L,y+10,BW,30,text,20,on?Color.white:new Color(1,1,1,0.3f),true,TextAlignmentOptions.Center);
                FaUi.Txt(L,y+40,BW,22,sub,14,on?new Color(1,1,1,0.8f):FaUi.Dim,false,TextAlignmentOptions.Center);
                if(on)FaUi.Click(L,y,BW,72,a,b,"deepseek pop-up");
            }
            bool busy=joinAsked>0f;
            if(Sizes)
            {   // the size belongs to the new lobby only: a box round both (mock-up mp-menu-1231/s3_sizes.png). JOIN takes the fullest lobby of any size
                FaUi.Img(L,92,BW,134,new Color(0.11f,0.12f,0.13f));
                for(int i=1;i<=4;i++){int n=i;float bw=(BW-24-24)/4f,x=L+12+(i-1)*(bw+8);bool on=n==want;var b=FaUi.Img(x,104,bw,38,on?Blue:Bg,!busy);if(!on)FaUi.Frm(x,104,bw,38,new Color(0.3f,0.31f,0.33f),1.5f);FaUi.Txt(x,104,bw,38,$"{n}v{n}",17,on?Color.white:FaUi.Dim,true,TextAlignmentOptions.Center);if(!busy)FaUi.Click(x,104,bw,38,()=>{want=n;popDrawn="";},b,$"deepseek pop-up {n}v{n}");}
                var make=FaUi.Img(L+12,152,BW-24,62,busy?new Color(0.13f,0.14f,0.15f):new Color(0.25f,0.27f,0.31f),!busy);FaUi.Txt(L+12,152,BW-24,62,want==1?FaUi.T("PLAY 1v1","开始 1v1"):FaUi.T($"CREATE NEW {want}v{want} LOBBY",$"创建新的 {want}v{want} 大厅"),20,busy?new Color(1,1,1,0.3f):Color.white,true,TextAlignmentOptions.Center);
                if(!busy)FaUi.Click(L+12,152,BW-24,62,()=>{ClosePopup();Create(false,want);},make,"deepseek pop-up create");
            }
            else Big(96,FaUi.T("CREATE NEW LOBBY","创建新大厅"),FaUi.T("You are the host","你将成为房主"),new Color(0.2f,0.22f,0.25f),!busy,()=>{ClosePopup();Create();});
            Big(180+sh,busy?FaUi.T("JOINING","正在加入"):FaUi.T("JOIN EXISTING LOBBY","加入现有大厅"),openLobbies switch
            {
                -2=>FaUi.T("No answer from the lobby server","大厅服务器没有响应"),-1=>FaUi.T("Looking for open lobbies","正在查找开放的大厅"),0=>FaUi.T("No open lobbies right now","目前没有开放的大厅"),
                _=>FaUi.T($"{openLobbies} open {(openLobbies==1?"lobby":"lobbies")} · {openSlots} free {(openSlots==1?"slot":"slots")}",$"{openLobbies} 个开放大厅 · {openSlots} 个空位"),
            },Blue,openLobbies>0&&!busy,()=>Join("",""));
            FaUi.TextButton(L,270+sh,BW,40,FaUi.T("CANCEL","取消"),15,FaUi.Main,true,ClosePopup,"deepseek pop-up cancel");
        }
        finally{FaUi.Cur=was;}
    }
}
