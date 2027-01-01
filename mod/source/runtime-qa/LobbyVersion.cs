using System.Text.Json;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Messages.Clients;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// One Freedom Arrow version in a lobby (Lateralus 1 Jan 2027, thread Lateralus2, "yes" to the version check of the 1.0.1 review). The lobby list, ranked, the DeepSeek search and INVITE TO LOBBY keep versions apart by the build; a Steam invite,
// Steam's "Join Game" and the join link do not know it. On 31 Dec 2026 three matches had 1.0.0c and 1.0.0d players together. With other unit data a PC throws away shots and units of the other version ("unit doesnt have such ammo").
// - The lobby server tells the version of everybody in the lobby (hub LobbyVersions, asked when somebody new is here).
// - The host's game removes a player with another version; a guest whose host has another version leaves. Both read why, and who has to update.
// - Who is not known to the server (no connection, a hub without this call, the test server against the live one) stays. Players of one version with another build (an extra mod) stay too, as before. A ranked lobby has its own door.
// No hook. Log: FREEDOM_ARROW_LOBBY_VERSION; the first error turns it off for the session.
static partial class RankedMenu
{
    internal static class LobbyVersion
    {
        static readonly Dictionary<string,(string version,string build)> known=new();static readonly Dictionary<int,float> removed=new();
        static volatile string answer;static long lobby;static float next,nextAsk;static int asks,logs;static bool off;
        static void Log(string s){if(logs++<40)MelonLogger.Msg("FREEDOM_ARROW_LOBBY_VERSION "+s);}

        // every frame in the menus, from RankedMenu.Tick
        internal static void Tick(float now)
        {
            if(off||now<next)return;next=now+0.5f;
            try{Check(now);Card(now);}
            catch(Exception e){off=true;try{Hide();}catch{}MelonLogger.Error("FREEDOM_ARROW_LOBBY_VERSION first error, off for this session: "+(e.InnerException??e));}
        }
        static void Check(float now)
        {
            var l=LobbyService();long id=l?.LobbyId??0;
            if(id!=lobby){lobby=id;known.Clear();removed.Clear();answer=null;asks=0;nextAsk=now+0.5f;}
            if(id==0||InRankedLobby||l.State==null||l.State.Status!=LobbyStatus.Pending||mLobbyClients==null)return;
            int me=MyClientId();var here=new List<(ClientInfo c,string id)>();
            if(mLobbyClients.Invoke(null,null) is System.Collections.IEnumerable all)foreach(var o in all)if(o is ClientInfo c&&!c.IsBot&&SteamOf(c) is {Length:>0} s)here.Add((c,s));
            if(answer is string a)
            {
                answer=null;using var d=JsonDocument.Parse(a);
                foreach(var p in d.RootElement.EnumerateObject())known[p.Name]=(p.Value.GetProperty("version").GetString()??"",p.Value.GetProperty("build").GetString()??"");
            }
            foreach(var k in known.Keys.Where(k=>here.All(x=>x.id!=k)).ToList())known.Remove(k);foreach(var k in removed.Keys.Where(k=>here.All(x=>x.c.Id!=k)).ToList())removed.Remove(k);   // he may come back with an update
            if(here.Count<2)return;
            if(here.Any(x=>!known.ContainsKey(x.id))&&now>=nextAsk)
            {
                nextAsk=now+(asks++<5?2f:15f);HubCall("LobbyVersions",j=>answer=j,(object)here.Select(x=>x.id).ToArray());
            }
            string my=here.FirstOrDefault(x=>x.c.Id==me).id;if(my==null||!known.TryGetValue(my,out var mine)||mine.version.Length==0)return;
            bool Other(string s,out string v){v="";if(!known.TryGetValue(s,out var k)||k.version.Length==0||k.version==mine.version||k.build==mine.build)return false;v=k.version;return true;}
            if(l.IsHost)
            {
                foreach(var (c,s) in here)
                {
                    if(c.Id==me||!Other(s,out var v))continue;
                    if(!removed.TryGetValue(c.Id,out var t)){removed[c.Id]=now;continue;}   // 3 s: a guest with this check leaves by himself and reads why; an older one is removed
                    if(now-t<3f)continue;removed[c.Id]=now;l.KickClient(c.Id);Log($"{c.Name} has {v}, this lobby {mine.version}: removed");
                    Note(FaUi.T($"{c.Name} was removed from your lobby",$"{c.Name} 已被移出你的大厅"),Why(c.Name,v,mine.version),now);
                }
                return;
            }
            var host=here.FirstOrDefault(x=>x.c.Id==l.State.HostId);
            if(host.id==null||!Other(host.id,out var hv))return;
            Log($"the host {host.c.Name} has {hv}, this game {mine.version}: left lobby {id}");
            Note(FaUi.T("You left the lobby: different Freedom Arrow versions","你已离开大厅：Freedom Arrow 版本不同"),Why(host.c.Name,hv,mine.version),now);
            next=now+3f;l.ExitLobby();
        }
        static string Why(string name,string his,string mine)=>FaUi.T($"{name} has {his}, you have {mine}. ",$"{name} 的版本是 {his}，你的版本是 {mine}。")+(UpdateNotice.Newer(his,mine)?FaUi.T("Close the game and press PLAY in the launcher to update.","请关闭游戏，在启动器中点击 PLAY 更新。")
            :UpdateNotice.Newer(mine,his)?FaUi.T($"{name} has to update first.",$"{name} 需要先更新。"):FaUi.T("Everyone in a lobby needs the same version.","同一大厅的所有玩家需要使用相同版本。"));

        // ---------- the note: top centre, under the place of the invite card ----------
        const float W=640,H=84,Life=25;static Canvas canvas;static string title="",text="";static float until;static bool drawn;
        static void Note(string t,string s,float now){title=t;text=s;until=now+Life;drawn=false;}
        static void Hide(){if(FaUi.Alive(canvas))UnityEngine.Object.Destroy(canvas.gameObject);canvas=null;drawn=false;}
        static void Card(float now)
        {
            if(now>=until||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene"){if(canvas!=null)Hide();return;}
            if(drawn&&FaUi.Alive(canvas))return;
            Hide();canvas=FaUi.Overlay("FA_LobbyVersion");var root=new GameObject("Card").AddComponent<RectTransform>();root.SetParent(canvas.transform,false);
            root.anchorMin=root.anchorMax=root.pivot=new Vector2(0.5f,1);root.anchoredPosition=new Vector2(0,-102);root.sizeDelta=new Vector2(W,H);
            var was=FaUi.Cur;FaUi.Cur=root;
            try
            {
                FaUi.Img(0,0,W,H,new Color(0.06f,0.07f,0.08f,0.96f),true);FaUi.Frm(0,0,W,H,FaUi.Border);FaUi.Img(0,0,4,H,FaUi.Red);
                FaUi.Txt(20,8,W-40,26,title,17,FaUi.Main,true);FaUi.Txt(20,34,W-140,44,text,14,FaUi.Main,false,TextAlignmentOptions.TopLeft,true);
                FaUi.TextButton(W-106,42,90,30,FaUi.T("CLOSE","关闭"),13,FaUi.Main,true,()=>until=0f,"lobby version close");
            }
            finally{FaUi.Cur=was;}
            drawn=true;
        }
    }
}
