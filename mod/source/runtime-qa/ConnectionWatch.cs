using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Online freeze log (Lateralus 9 Dec 2026 15:3x PST, thread 1580361724630929449: "Yes queue it, as long as the hook is low risk").
// Jay (fight 10114018) and Lateralus (fight 10114190) saw battles stop: no unit moves, no input, the match clock stands still, and in
// Lateralus's game it went on when Blitzreplaycast reconnected. GameAssembly 6000.3.24f1 has a vanilla InstanceConnectionHealthHandler
// (GameController._connectionHealthHandler) that blocks input (_inputBlocked) and freezes game time (_gameTimeFrozen) while the server's
// frames do not arrive, and shows "ui_connection_health_reconnecting". This logs, in online battles only:
//   - each player whose RoomState ClientInfo.Online or Deserter flag changes (who dropped, who came back);
//   - each change of the game's own input block and game-time freeze flags, with how long they lasted;
//   - the battle clock (EcsLoader.GameTime) standing still for more than 5 s while the session is not paused, and how long it stood.
// No Harmony hook: it reads these fields once a second from Runtime.OnLateUpdate. The first error is logged once and the watch turns off.
static class ConnectionWatch
{
    const float Period=1f,StallSeconds=5f;
    static readonly Dictionary<int,(bool online,bool deserter,string name)> seen=new();
    static float next,lastGameTime=float.NaN,stillSince=-1;static bool stallLogged,blocked,frozen,started,broken;
    static float blockedAt,frozenAt;

    public static void SceneChanged(){seen.Clear();next=0;lastGameTime=float.NaN;stillSince=-1;stallLogged=blocked=frozen=started=false;}

    public static void LateUpdate()
    {
        if(broken||!Runtime.InBattle)return;
        float now=Time.unscaledTime;if(now<next)return;next=now+Period;
        try
        {
            GameServices.TryGetService<NetworkRoomService>(out var room,false);
            var st=room?.State;
            if(st==null||room.IsReplay)return;
            if(!started){started=true;MelonLogger.Msg($"FREEDOM_ARROW_CONNECTION watching fight {st.FightId}: player online/deserter flags, the game's connection-health input block and time freeze, battle clock stalls over {StallSeconds:0} s");}
            Players(st);
            Health(now);
            Clock(now,st.Status.ToString());
        }
        catch(Exception x){broken=true;MelonLogger.Error("FREEDOM_ARROW_CONNECTION off after its first error: "+x.Message);}
    }

    static void Players(Il2CppNetworkCommon.Messages.Game.RoomState st)
    {
        var all=st._allClientsWithBots??st._allClients;if(all==null)return;
        foreach(var kv in all)
        {
            var c=kv.Value;if(c==null||c.IsBot)continue;
            var now=(c.Online,c.Deserter,c.Name??"?");
            if(seen.TryGetValue(c.Id,out var was))
            {
                if(was.online!=now.Online)MelonLogger.Warning($"FREEDOM_ARROW_CONNECTION player {now.Item3} (client {c.Id}, {c.TeamSide}) {(now.Online?"came back online":"went offline")}");
                if(was.deserter!=now.Deserter)MelonLogger.Warning($"FREEDOM_ARROW_CONNECTION player {now.Item3} (client {c.Id}, {c.TeamSide}) deserter {was.deserter} -> {now.Deserter}");
            }
            else if(!now.Online||now.Deserter)MelonLogger.Msg($"FREEDOM_ARROW_CONNECTION player {now.Item3} (client {c.Id}, {c.TeamSide}) first seen offline {!now.Online} deserter {now.Deserter}");
            seen[c.Id]=now;
        }
    }

    static void Health(float now)
    {
        var h=GameController.Instance?._connectionHealthHandler;if(h==null)return;
        bool b=h._inputBlocked,f=h._gameTimeFrozen;
        if(b!=blocked){if(b)blockedAt=now;MelonLogger.Warning(b?"FREEDOM_ARROW_CONNECTION the game blocked input (connection health: server frames not arriving)":$"FREEDOM_ARROW_CONNECTION the game's input block ended after {now-blockedAt:0} s");blocked=b;}
        if(f!=frozen){if(f)frozenAt=now;MelonLogger.Warning(f?"FREEDOM_ARROW_CONNECTION the game froze game time (connection health)":$"FREEDOM_ARROW_CONNECTION the game's time freeze ended after {now-frozenAt:0} s");frozen=f;}
    }

    static void Clock(float now,string status)
    {
        var ecs=GameController.Instance?._ecsLoader;if(ecs==null)return;
        float t=ecs.GameTime;
        bool paused=GameController.Instance.GameSession?.IsPaused==true;
        if(float.IsNaN(lastGameTime)||t!=lastGameTime||paused)
        {
            if(stallLogged)MelonLogger.Warning($"FREEDOM_ARROW_CONNECTION battle clock moving again after {now-stillSince:0} s (game time {t:0.0}, room {status})");
            lastGameTime=t;stillSince=now;stallLogged=false;return;
        }
        if(!stallLogged&&now-stillSince>=StallSeconds)
        {
            stallLogged=true;
            MelonLogger.Warning($"FREEDOM_ARROW_CONNECTION battle clock stopped at game time {t:0.0} for {now-stillSince:0} s (not paused, room {status}, input block {blocked}, time freeze {frozen})");
        }
    }
}
