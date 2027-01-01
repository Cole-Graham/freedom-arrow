using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using Il2CppNetworkCommon.Messages.Clients;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// "INVITE TO LOBBY" on the Multiplayer page's WHO IS ONLINE (Lateralus 31 Dec 2026, thread Lateralus2: "add "invite to lobby" button to WHO IS ONLINE page, for the multiplayer menu. and for ranked page, the existing
// invite buttons should say "invite to group""). The Ranked page's button still invites into the ranked group; this one invites into the game lobby you are in, and makes no group.
// - Sender: the game's own lobby invite (GetInviteMessage) goes to the hub (InviteToLobby), which passes it to that one player. Steam's invite is not used: it reaches friends only.
// - Receiver: a card at the top centre for 60 s with JOIN and DECLINE, in every menu, never in a battle or in a ranked lobby. Sound as for a group invite (ArrowQueue's Popup cue, with its own option).
//   JOIN ends a search, leaves the lobby you are in and joins as a Steam invite does.
// - Players in a battle have no button. Without a lobby the button is grey and says what to do.
// No hook: the message comes through ArrowQueue's own connection (HubLink.On). Log: FREEDOM_ARROW_LOBBY_INVITE; the first error turns it off for the session.
static partial class RankedMenu
{
    internal static class LobbyInvite
    {
        sealed class Got{public string From="",Name="",Scenario="";public int Kind;public JsonElement Invite;public float At;}
        static readonly ConcurrentQueue<JsonElement> inbox=new();static readonly List<Got> waiting=new();static Got shown;
        static bool off;static int logs;static object link;
        static void Log(string s){if(logs++<40)MelonLogger.Msg("FREEDOM_ARROW_LOBBY_INVITE "+s);}

        // every frame in the menus, from RankedMenu.Tick
        internal static void Tick(float now)
        {
            if(off)return;
            try
            {
                Listen();Loading(now);
                while(inbox.TryDequeue(out var j))Take(j,now);
                if(reply is string r){reply=null;Reply(r,now);}
                if(asked!=null&&now-askedSince>5f){Say(FaUi.T("The invite was not sent. Try again.","邀请未发送，请重试。"),now);asked=null;}
                Move(now);Card(now);
            }
            catch(Exception e){off=true;try{Hide();}catch{}MelonLogger.Error("FREEDOM_ARROW_LOBBY_INVITE first error, off for this session: "+e);}
        }

        // ---------- send ----------
        static volatile string reply;static string asked,askedName;static float askedSince;static string say="";static float sayUntil;
        static readonly Dictionary<string,float> invited=new();   // Steam id -> when the button comes back
        static void Say(string s,float now){say=s;sayUntil=now+6f;}
        internal static string Note=>Time.unscaledTime<sayUntil?say:"";
        internal static bool CanInvite=>!off&&InGameLobby()&&!InRankedLobby;
        internal static bool Invited(string id)=>invited.TryGetValue(id,out var t)&&Time.unscaledTime<t;
        internal static HashSet<string> Mates()
        {
            var r=new HashSet<string>();if(!InGameLobby()||mLobbyClients==null)return r;
            try{if(mLobbyClients.Invoke(null,null) is System.Collections.IEnumerable all)foreach(var o in all)if(o is ClientInfo c&&!c.IsBot&&SteamOf(c) is {Length:>0} id)r.Add(id);}catch{}
            return r;
        }
        internal static string Sig()=>$"{CanInvite}|{Note}|{string.Join(",",invited.Where(x=>Time.unscaledTime<x.Value).Select(x=>x.Key))}|{string.Join(",",Mates().OrderBy(x=>x))}";
        internal static void Send(string id,string name)
        {
            float now=Time.unscaledTime;if(asked!=null)return;
            if(!CanInvite){Say(InRankedLobby?FaUi.T("Nobody can be invited into a ranked lobby.","排位大厅无法邀请玩家。"):FaUi.T("Create or join a lobby first, then invite.","请先创建或加入大厅，再邀请。"),now);return;}
            var l=LobbyService();var i=l.GetInviteMessage();
            if(i==null||string.IsNullOrEmpty(i.Ip)||i.Port==0){Say(FaUi.T("The game has no invite for this lobby yet. Try again.","游戏尚未提供此大厅的邀请，请重试。"),now);Log("no invite from the game (host: "+l.IsHost+")");return;}
            string scenario=l.State?.ScenarioMeta?.Name??"";
            var body=new Dictionary<string,object>{["kind"]=VsAiLobby.IsGpt(scenario)?1:VsAiLobby.Current?2:0,["scenario"]=scenario,
                ["invite"]=new Dictionary<string,object>{["ip"]=i.Ip,["port"]=(int)i.Port,["proxyPort"]=(int)i.ProxyPort,["instanceId"]=(int)i.InstanceId,["password"]=i.Password??"",["md5"]=i.Md5??"",["lobbyType"]=(int)i.LobbyType}};
            if(!HubCall("InviteToLobby",j=>reply=j,id,body)){Say(FaUi.T("No connection to the lobby server.","无法连接大厅服务器。"),now);return;}
            asked=id;askedName=name;askedSince=now;Log($"invite sent to {name} ('{scenario}')");
        }
        static void Reply(string json,float now)
        {
            if(asked==null)return;
            using var d=JsonDocument.Parse(json);string why=d.RootElement.GetProperty("why").GetString()??"";
            if(why.Length==0||why=="wait")invited[asked]=now+20f;
            Say(why switch
            {
                ""=>FaUi.T($"Invitation sent to {askedName}.",$"已向 {askedName} 发送邀请。"),
                "offline"=>FaUi.T($"{askedName} is not online any more.",$"{askedName} 已离线。"),
                "battle"=>FaUi.T($"{askedName} is in a battle.",$"{askedName} 正在战斗中。"),
                "build"=>FaUi.T($"{askedName} has another build.",$"{askedName} 使用其他版本。"),
                "wait"=>FaUi.T("Too many invites. Wait a moment.","邀请过于频繁，请稍候。"),
                _=>FaUi.T("The invite was not sent. Try again.","邀请未发送，请重试。"),
            },now);
            if(why.Length>0)Log($"not delivered to {askedName}: {why}");asked=null;
        }

        // ---------- receive ----------
        // Each connection is a new HubLink. Its table of handlers is read on another thread, so it is replaced by a copy with ours in it, not changed.
        static void Listen()
        {
            var l=fLink?.GetValue(null);if(l==null||ReferenceEquals(l,link)||!Traverse.Create(l).Property("Open").GetValue<bool>())return;link=l;
            var f=AccessTools.Field(l.GetType(),"_on");
            if(f?.GetValue(l) is not Dictionary<string,Action<JsonElement[]>> on)throw new InvalidOperationException("ArrowQueue HubLink._on not found: no lobby invites can arrive");
            f.SetValue(l,new Dictionary<string,Action<JsonElement[]>>(on){["LobbyInvite"]=a=>{if(a.Length>0)inbox.Enqueue(a[0].Clone());}});
            Log("listening on the lobby server's connection (HubLink._on)");
        }
        static void Take(JsonElement j,float now)
        {
            string S(string k)=>j.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
            if(!j.TryGetProperty("invite",out var inv)||inv.ValueKind!=JsonValueKind.Object)return;
            var g=new Got{From=S("from"),Name=S("name"),Scenario=S("scenario"),Kind=j.TryGetProperty("kind",out var k)&&k.TryGetInt32(out int n)?Math.Clamp(n,0,2):0,Invite=inv,At=now};
            waiting.RemoveAll(x=>x.From==g.From);if(shown?.From==g.From)shown=null;if(waiting.Count<10)waiting.Add(g);
            Log($"from {g.Name}: '{g.Scenario}'");
        }

        // A lobby that launches is gone 5 to 10 s before the battle's scene comes (8 of 8 launches measured, 1.0.1 review 1 Jan 2027). JOIN in that gap would start a second connection beside the one to the match, so there is no card.
        static float quietUntil;
        static void Loading(float now)
        {
            var l=LobbyService();if(l==null||l.LobbyId==0||l.State==null)return;
            quietUntil=l.State.Status==Il2CppNetworkCommon.Enums.LobbyStatus.Launching?now+30f:0f;   // a cancelled launch: at once again
        }

        // ---------- the card ----------
        const float W=600,H=86,Life=60;static Canvas canvas;static RectTransform root;static Image line;static string drawn="";
        static void Hide(){if(FaUi.Alive(canvas)&&canvas.gameObject.activeSelf)canvas.gameObject.SetActive(false);drawn="";}
        static void Card(float now)
        {
            waiting.RemoveAll(x=>now-x.At>Life);if(shown!=null&&now-shown.At>Life)shown=null;
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene"||InRankedLobby||moving||now<quietUntil){Hide();return;}
            if(shown==null&&waiting.Count>0){shown=waiting[0];waiting.RemoveAt(0);Sound();}
            if(shown==null){Hide();return;}
            bool lobby=InGameLobby();string sig=$"{shown.From}|{shown.At}|{lobby}|{SteamPic(shown.From)!=null}|{FaUi.Chinese()}";
            if(!FaUi.Alive(canvas))
            {
                canvas=FaUi.Overlay("FA_LobbyInvite");root=new GameObject("Card").AddComponent<RectTransform>();root.SetParent(canvas.transform,false);
                root.anchorMin=root.anchorMax=root.pivot=new Vector2(0.5f,1);root.anchoredPosition=new Vector2(0,-8);root.sizeDelta=new Vector2(W,H);
            }
            if(!canvas.gameObject.activeSelf)canvas.gameObject.SetActive(true);
            if(sig!=drawn){drawn=sig;Draw(lobby);}
            line.rectTransform.sizeDelta=new Vector2(W*Mathf.Clamp01(1-(now-shown.At)/Life),2);
        }
        static void Draw(bool lobby)
        {
            var g=shown;var was=FaUi.Cur;FaUi.ClearChildren(root);FaUi.Cur=root;
            try
            {
                FaUi.Img(0,0,W,H,new Color(0.06f,0.07f,0.08f,0.96f),true);FaUi.Frm(0,0,W,H,FaUi.Border);line=FaUi.Img(0,H-2,W,2,FaUi.Green);
                FaUi.Img(12,12,62,62,new Color(1,1,1,0.1f));var pic=SteamPic(g.From);
                if(pic!=null)FaUi.Img(12,12,62,62,Color.white).sprite=Spr(pic);else FaUi.Txt(12,12,62,62,g.Name.Length>0?g.Name[..1].ToUpperInvariant():"?",26,FaUi.Main,true,TextAlignmentOptions.Center);
                FaUi.Txt(88,8,340,18,lobby?FaUi.T("LOBBY INVITE · JOIN leaves your lobby","大厅邀请 · 加入将离开当前大厅"):FaUi.T("LOBBY INVITE","大厅邀请"),13,FaUi.Dim,true);
                FaUi.Txt(88,26,340,28,g.Name,20,FaUi.Main,true);
                float w=FaUi.Tag(88,68,g.Kind,18);
                var size=System.Text.RegularExpressions.Regex.Match(g.Scenario,@"\[(\dv\d)\]").Groups[1].Value;
                string map=g.Kind==1?FaUi.T("random map","随机地图"):ModLobbiesPage.Map(g.Scenario);
                FaUi.Txt(88+w+10,57,340-w-10,22,string.Join(" · ",new[]{size,map}.Where(x=>x.Length>0)),14,FaUi.Main);
                FaUi.TextButton(W-152,12,140,30,FaUi.T("JOIN","加入"),14,FaUi.Green,true,()=>{shown=null;Join(g);},"lobby invite join");
                FaUi.TextButton(W-152,46,140,28,FaUi.T("DECLINE","拒绝"),13,FaUi.Main,true,()=>{shown=null;Log("declined: "+g.Name);},"lobby invite decline");
            }
            finally{FaUi.Cur=was;}
            Log("shown: "+g.Name);
        }
        static void Sound()
        {
            try{var win=AccessTools.TypeByName("ArrowQueue.Win");var m=AccessTools.Method(win,"Alert");m?.Invoke(null,new[]{Enum.Parse(m.GetParameters()[0].ParameterType,"Popup")});}catch(Exception e){Log("no sound: "+(e.InnerException??e).Message);}
        }

        // ---------- join ----------
        static bool moving,joined;static float moveAt,nextMove;static long moveFrom;static object ticket;static string host="";
        static void Join(Got g)
        {
            if(g.Kind==1){if(ModLobbiesPage.Page.Shown)ModLobbiesPage.Page.Hide("lobby invite");if(pageShown)HidePage("lobby invite",false);MenuNav.SelectPlay("lobby invite");DeepSeekLobby.Join("with",g.From);return;}   // few slots: the hub keeps one for him first
            var t=AccessTools.TypeByName("ArrowQueue.Invite")??throw new InvalidOperationException("ArrowQueue.Invite not found");
            ticket=Activator.CreateInstance(t,true);
            foreach(var f in t.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic))
                if(g.Invite.TryGetProperty(f.Name,out var v))f.SetValue(ticket,f.FieldType==typeof(string)?v.GetString():v.GetInt32());
            mStop.Invoke(null,new object[]{true,false});   // a search ends
            moveFrom=LobbyService()?.LobbyId??0;host=g.Name;moveAt=Time.unscaledTime;nextMove=0;joined=false;moving=true;
            if(ModLobbiesPage.Page.Shown)ModLobbiesPage.Page.Hide("lobby invite");if(pageShown)HidePage("lobby invite",false);
            MenuNav.SelectPlay("lobby invite");   // the game's lobby screen is on the Play tab
            Log($"JOIN: {host}{(moveFrom!=0?", leaving lobby "+moveFrom+" first":"")}");
        }
        static void Move(float now)
        {
            if(!moving)return;
            var l=LobbyService();long id=l?.LobbyId??0;
            if(id!=0&&id!=moveFrom){moving=false;Log($"in lobby {id} of {host}");return;}
            if(now-moveAt>45f)
            {
                moving=false;Log("not in the lobby after 45 s: given up");
                l?.ExitLobby();if(GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Popup.PopupService>(out var pop,false))pop?.ClosePopup();   // and the game's "Loading..." box
                return;
            }
            if(id!=0){if(now>=nextMove){nextMove=now+4f;l.ExitLobby();}joined=false;return;}
            if(moveFrom!=0){moveFrom=0;nextMove=now+1.5f;return;}   // the game closes the old lobby screen first
            if(now>=nextMove&&!joined){joined=true;AccessTools.Method(tGame,"Join").Invoke(null,new[]{ticket});}   // once: a second try while the first connects opens the game's "already in a lobby" warning
        }
    }
}
