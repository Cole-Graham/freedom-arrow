using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppNetworkCommon.Enums;
namespace FreedomArrow.Conquest;
// Deployment ready button and beeps (Lateralus 2 Dec 2026, thread Lateralus UI: "add a ready button to the deployment phase, and if all
// players on both teams click ready a 10 second countdown should start with a beep sound on each second of the countdown. Also, for the regular
// deployment timer, add a double beep at 30 seconds and the same beep every 1 second when the regular deployment timer reaches the last 10
// seconds"; 14:06: the countdown can be cancelled, ranked uses it too, observers hear the beeps).
// - The deployment pause is each player's own (scenario pauseGame + FA's hold, NativeUi.cs); the server simulation runs. Ending it early is
//   every client unpausing at the same moment.
// - Ready goes through the FAQueue hub (GameHub.DeployReady, polled every 0.5 s): match key = room host id + seed, the human player count from
//   the room's occupied (non-bot) slots. When all humans are ready the hub sets goAt = now + 10 s; an un-ready before goAt cancels it. Each client
//   turns the hub time into its own clock with the hub's "now" in every answer.
// - At goAt the hold ends (ReadyEnded) and the game unpauses; the script's own unpause at the end of the 3:00 then does nothing.
// - Beeps (AlertSounds.Beep, alarm bus and volume): normal timer, a double beep at 0:30 and one each second from 0:10; ready countdown, one each
//   second from 10. Observers poll too (never ready, not counted), so they see the countdown and hear the beeps. No hub = no button, full 3:00.
public sealed partial class Prototype
{
    static bool readyEnded,readyHub;static int readyCount,readyNeed;static long goAtLocal;static IntPtr readySession;
    static readonly ReadyClick readyClick=new();static bool myReady=>readyClick.Ready;static readonly object readyGate=new();
    static float nextReadyPoll,nextDoubleBeep=-1;static int lastBeepSecond=-1;static string readyKey="";static bool readyLogged;
    static long NowMs()=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    internal static bool ReadyEnded=>readyEnded;
    static double readyEarly;   // seconds of the 3:00 left when everyone was ready
    static float readyGoAt=-1;  // Time.unscaledTime when the early start released the pause (live)
    // dev.10 test (Lateralus 2 Dec 20:1x, "it started at 43:23"): the native clock does not run before the full 3:00 of deployment has passed
    // (his log: native remaining stayed 2700 for 60 s after the early go, live and replay), so "native - saved seconds" stood still at 42:23.
    // After an early start FA counts the battle itself from the moment the pause was released: live = wall time since the go, replay = replay
    // clock since the recorded release. FA ends the match from its own clock (ModeControls), so the battle is 45:00 either way.
    internal static double? BattleSinceEarlyGo()
    {
        if(InReplay())
        {
            GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var g,false);
            var r=MatchRecord.ForReplay(g?._networkRoomService?.State?.FightId??0);
            if(r==null||r.deploySeconds<=0||r.deploySeconds>=config.OnlineDeploySeconds)return null;
            return ReplayDeployElapsed() is double e?Math.Max(0,e-r.deploySeconds):null;
        }
        return readyGoAt>=0?Math.Max(0,Time.unscaledTime-readyGoAt):null;
    }
    // live: from this match; replay: from the match record (the replay's clock needs the same shift)
    internal static double ReadyEarly=>readyEarly>0?readyEarly:ReplayEarly();
    static double ReplayEarly()
    {
        if(!InReplay())return 0;
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var g,false);
        var r=MatchRecord.ForReplay(g?._networkRoomService?.State?.FightId??0);
        return r!=null&&r.deploySeconds>0&&r.deploySeconds<config.OnlineDeploySeconds?config.OnlineDeploySeconds-r.deploySeconds:0;
    }
    // humans in the battle and whether this PC is one of them
    static int Humans(out bool me,out string key)
    {
        me=false;key="";int n=0;
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm,false);
        var room=gm?._networkRoomService;var st=room?.State;if(st?.Teams==null)return 0;
        key=$"{st.HostId}-{st.Seed}";int local=room.LocalClientId;
        foreach(var side in new[]{TeamSide.Alpha,TeamSide.Bravo})
        {
            if(!st.Teams.TryGetValue(side,out var t)||t?.Slots==null)continue;
            foreach(var sl in t.Slots){if(sl==null||sl.Status!=LobbySlotStatus.Occupied||sl.IsBot)continue;n++;if(sl.ClientId==local)me=true;}
        }
        return n;
    }
    // replay: the ready count and countdown of the recorded match, from MatchRecord.ready on the replay's own deployment clock
    static int recN=-1,recNeed=-1;static bool recCount;static double replayCountdown=-1;static int replayN,replayNeed;
    static void RecordReady(double left,int c)
    {
        if(c==0&&readyCount==recN&&readyNeed==recNeed)return;
        recN=readyCount;recNeed=readyNeed;
        MatchRecord.Ready(config.OnlineDeploySeconds-left,readyCount,readyNeed,c);
    }
    static void ReplayReady(double left)
    {
        replayCountdown=-1;replayN=0;replayNeed=0;
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var g,false);
        var ev=MatchRecord.ForReplay(g?._networkRoomService?.State?.FightId??0)?.ready;if(ev==null||ev.Count==0)return;
        double t=ReplayDeployElapsed()??(config.OnlineDeploySeconds-left);double start=-1;
        foreach(var e in ev)
        {
            if(e.t>t)break;
            replayN=e.n;replayNeed=e.need;
            if(e.c>0)start=e.t;else if(e.c<0)start=-1;
        }
        if(start>=0)replayCountdown=Math.Max(0,10-(t-start));
    }
    // Lateralus 3 Dec 2026 (thread Lateralus3, JayWT-10: "once the round starts, i get about 10 seconds in and then everything freezes, but i can
    // still click on units"): his 0.9.10 logs show three solo PvE games he left 26-110 s after an early READY start and no error, while
    // Lateralus's own solo early starts ran. Logging only, for 60 s after the go: every 5 s the session pause, Time.timeScale and how far game
    // time moved against real time, and at once any frame where the pause or the speed changes. A "paused" or "speed 0" line after the go is the freeze.
    static float watchUntil=-1,watchNext,watchScaled,watchReal;static bool watchPaused;static float watchScale=-1;
    static void AfterGoWatch()
    {
        var session=GameController.Instance?.GameSession;
        if(session==null||readyGoAt<0||InReplay())return;
        float now=Time.unscaledTime;
        if(watchUntil<0){watchUntil=readyGoAt+60f;watchNext=now+5f;watchScaled=Time.time;watchReal=now;watchPaused=session.IsPaused;watchScale=Time.timeScale;
            MelonLogger.Msg($"FREEDOM_ARROW_READY_WATCH go: paused {watchPaused}, speed {watchScale:0.##}, logging 60 s");}
        if(now>watchUntil)return;
        bool p=session.IsPaused;float sc=Time.timeScale;
        if(p!=watchPaused||Math.Abs(sc-watchScale)>0.001f)
        {
            MelonLogger.Warning($"FREEDOM_ARROW_READY_WATCH +{now-readyGoAt:0.0} s: paused {watchPaused} -> {p}, speed {watchScale:0.##} -> {sc:0.##}, FA hold done {onlineHoldDone}");
            watchPaused=p;watchScale=sc;
        }
        if(now>=watchNext)
        {
            float game=Time.time-watchScaled,real=now-watchReal;
            MelonLogger.Msg($"FREEDOM_ARROW_READY_WATCH +{now-readyGoAt:0} s: paused {p}, speed {sc:0.##}, game time moved {game:0.0} s in {real:0.0} s{(game<0.1f*real?" (STOPPED)":"")}");
            watchNext=now+5f;watchScaled=Time.time;watchReal=now;
        }
    }
    static readonly ReadySounds readySounds=new();static string soundKey="",ownTeam="";static int ownPlayers,enemyPlayers;   // ReadySounds.cs; key = match + own team, "" for an observer
    static void DeployBeep(){PulseClock();FreedomArrow.AlertSounds.Beep();}
    // this player's team for DeployReady3: "A" (Alpha) or "B" (Bravo), "" for an observer
    static string MyTeam()
    {
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm,false);
        var room=gm?._networkRoomService;var st=room?.State;if(st?.Teams==null)return "";int local=room.LocalClientId;
        foreach(var side in new[]{TeamSide.Alpha,TeamSide.Bravo})
            if(st.Teams.TryGetValue(side,out var t)&&t?.Slots!=null)
                foreach(var sl in t.Slots)if(sl!=null&&sl.Status==LobbySlotStatus.Occupied&&!sl.IsBot&&sl.ClientId==local)return side==TeamSide.Alpha?"A":"B";
        return "";
    }
    // one answer of the hub, on a network thread, one at a time; an answer of another match or an older one is not used
    static void ReadyAnswer(System.Text.Json.JsonElement r,string key,string team,int click)
    {
        int N(string name)=>r.TryGetProperty(name,out var v)?v.GetInt32():-1;
        long hubNow=r.GetProperty("now").GetInt64(),goAt=r.GetProperty("goAt").GetInt64();int inA=N("readyA"),inB=N("readyB");
        if(key!=readyKey||!readySounds.Answer(new(key+team,hubNow,N("soundUp"),N("soundDown"),r.TryGetProperty("soundLastUp",out var lu)&&lu.GetBoolean(),team=="B"?inB:inA,team=="B"?inA:inB)))return;
        readyHub=true;readyA=inA;readyB=inB;
        readyCount=r.GetProperty("ready").GetInt32();readyNeed=r.GetProperty("need").GetInt32();readyClick.Answer(click,r.GetProperty("mine").GetBoolean());
        RecordReady(liveLeft,0);
        long g=goAt>0?goAt-(hubNow-NowMs()):0;
        if(g>0&&goAtLocal==0){goAtLocal=g;RecordReady(liveLeft,1);MelonLogger.Msg($"FREEDOM_ARROW_DEPLOY_READY all {readyCount}/{readyNeed} ready: countdown 10 s");}
        else if(g>0&&Math.Abs(g-goAtLocal)>500)goAtLocal=g;   // a later, better clock estimate; small jitter is ignored
        else if(g==0&&goAtLocal>0){goAtLocal=0;lastBeepSecond=-1;RecordReady(liveLeft,-1);MelonLogger.Msg($"FREEDOM_ARROW_DEPLOY_READY countdown cancelled ({readyCount}/{readyNeed} ready)");}
    }
    static void ResetReady(IntPtr session)
    {
        lock(readyGate)   // an answer of the last match must not come in between
        {
        readyA=readyB=-1;readySounds.Reset();soundKey="";
        watchUntil=-1;
        recN=-1;recNeed=-1;replayCountdown=-1;replayN=0;replayNeed=0;readyGoAt=-1;
        readySession=session;readyClick.Reset();readyKey="";readyEnded=false;readyHub=false;readyCount=0;readyNeed=0;goAtLocal=0;lastBeepSecond=-1;nextDoubleBeep=-1;readyLogged=false;readyEarly=0;
        }
    }
    // Skirmish on this PC (vanilla AI; Lateralus 28 Dec 2026: "correctly integrated for all game types"): the same panel, ready button, countdown and beeps as
    // online, without the hub. One player, so his ready starts the 10 s and only the countdown beeps; taking it back stops it with the not ready sound.
    static bool offlineReady;
    static double OfflineSetupLeft()=>Math.Max(0,setupEnds-Time.unscaledTime);
    static void OfflineReadyFrame()
    {
        if(!offlineReady){offlineReady=true;readyClick.Reset();goAtLocal=0;lastBeepSecond=-1;ownTeam=MyTeam();}
        readyCount=myReady?1:0;readyNeed=1;
        if(myReady&&goAtLocal==0){goAtLocal=NowMs()+(long)(1000*Math.Min(10,OfflineSetupLeft()));lastBeepSecond=-1;}
        else if(!myReady&&goAtLocal>0){goAtLocal=0;lastBeepSecond=-1;PulseReady(new(-1,0,1));FreedomArrow.AlertSounds.Ready(false);}
        if(goAtLocal==0){TimerBeeps(OfflineSetupLeft(),Time.unscaledTime);return;}
        double s=(goAtLocal-NowMs())/1000.0;CountdownBeep(s);
        if(s<=0)EndSetup("ready");
    }
    static void CountdownBeep(double s)
    {
        int sec=(int)Math.Ceiling(s);
        if(sec!=lastBeepSecond&&sec>=1&&sec<=10){lastBeepSecond=sec;DeployBeep();}
    }
    static void TimerBeeps(double left,float now)
    {
        int whole=(int)Math.Ceiling(left);
        if(whole!=lastBeepSecond)
        {
            if(whole==30){DeployBeep();nextDoubleBeep=now+0.18f;}
            else if(whole>=1&&whole<=10)DeployBeep();
            lastBeepSecond=whole;
        }
        if(nextDoubleBeep>0&&now>=nextDoubleBeep){nextDoubleBeep=-1;DeployBeep();}
    }
    // every frame (OnUpdate): poll, count down, beep, release the pause at go
    static void DeployReadyFrame()
    {
        var session=GameController.Instance?.GameSession;
        if(session==null){if(readySession!=IntPtr.Zero)ResetReady(IntPtr.Zero);return;}
        if(session.Pointer!=readySession)ResetReady(session.Pointer);
        if(readyEnded){AfterGoWatch();return;}
        if(setupEnds>=0){OfflineReadyFrame();return;}
        if(offlineReady){offlineReady=false;readyClick.Reset();goAtLocal=0;}   // the time ran out during the countdown
        double? left=OnlineSetupLeft();
        if(left==null){lastBeepSecond=-1;return;}
        bool replay=InReplay();
        float now=Time.unscaledTime;
        if(replay)
        {
            ReplayReady(left.Value);
            if(replayCountdown>=0)
            {
                int rs=(int)Math.Ceiling(replayCountdown);
                if(rs!=lastBeepSecond&&rs>=1&&rs<=10){lastBeepSecond=rs;DeployBeep();}
                return;   // the recorded countdown replaces the normal timer beeps, as in the match
            }
        }
        else liveLeft=left.Value;
        if(!replay&&!joinedRunning&&now>=nextReadyPoll)
        {
            nextReadyPoll=now+0.5f;
            int need=Humans(out bool me,out string key);readyKey=key;
            // dev.5 test (Lateralus 2 Dec 2026): the countdown flickered (started, cancelled, started) because every poll re-sent this PC's ready
            // state. Now a poll only reads (-1); a click sends the wanted state until the hub's answer shows it (ReadyClick).
            var (send,click)=readyClick.Send();if(!me)send=-1;string team=MyTeam();soundKey=team.Length>0?key+team:"";ownTeam=team;
            TeamHumans(out int inA,out int inB);ownPlayers=team=="B"?inB:inA;enemyPlayers=team=="B"?inA:inB;
            // DeployReady3 (3 Dec 2026) also takes this player's team and answers ready counts per team for the panel's circles. Lateralus 28 Dec 2026
            // ("it says PLAYERS READY 3/3 but only one circle is filled"): 4 unanswered polls used to mean "a hub without DeployReady3" and switched
            // to DeployReady2 until the game was restarted. A reconnect to the hub in the deployment did that too (50 of 101 sessions of 28 Dec), the
            // hub never got that player's team and nobody saw their circle filled. Every hub has DeployReady3 now, so there is no switch any more.
            if(need>0&&key.Length>0)
            {
                Action<string> answer=j=>
                {
                    try{lock(readyGate)ReadyAnswer(System.Text.Json.JsonDocument.Parse(j).RootElement,key,team,click);}
                    catch(Exception e){if(!readyLogged){readyLogged=true;MelonLogger.Warning("FREEDOM_ARROW_DEPLOY_READY answer: "+e.Message);}}
                };
                // dev.7 test (Lateralus 3 Dec 20:2x, "the ready button/panel flickering or turning on and off ... happening before with the old
                // simple ready button design as well"): readyHub was the result of each send, and the send fails while ArrowQueue reconnects to
                // the hub (his log: a reconnect about once a minute), so the panel/button vanished until the next poll. Now readyHub is set by
                // the first hub answer and stays for the session; a failed send just waits for the next poll.
                RankedMenu.HubCall("DeployReady3",answer,key,send,need,team);
            }
        }
        if(!replay&&soundKey.Length>0)
        {
            ReadySounds.Sound sound;lock(readyGate)sound=readySounds.Next(soundKey,now);   // the lock: the circles of the panel are from the same answer
            if(sound.Play!=0){PulseReady(sound);FreedomArrow.AlertSounds.Ready(sound.Play>0);}
            if(readySounds.EnemyReady(soundKey,now,ownPlayers,enemyPlayers)){PulseEnemy();FreedomArrow.AlertSounds.EnemyReady();}
        }
        // countdown and its beeps
        if(goAtLocal>0)
        {
            double s=(goAtLocal-NowMs())/1000.0;
            CountdownBeep(s);
            if(s<=0)
            {
                readyEnded=true;readyEarly=Math.Max(0,left.Value);readyGoAt=Time.unscaledTime;
                // for the replay of this match: how long the deployment pause really lasted (MatchRecord.cs)
                MatchRecord.Deployment(onlineSetupStart>=0?Time.unscaledTime-onlineSetupStart:config.OnlineDeploySeconds-readyEarly);
                if(session.IsPaused)session.IsPaused=false;
                Log("online_deploy_ready_go",new{ready=readyCount,need=readyNeed,left,key=readyKey});
                MelonLogger.Msg($"FREEDOM_ARROW_DEPLOY_READY everyone ready: deployment ended {left:0} s early");
            }
            return;
        }
        // normal timer beeps
        TimerBeeps(left.Value,now);
    }
    // the countdown line replaces the timer in the banner
    static double liveLeft;
    static string ReadyBanner()=>replayCountdown>=0&&InReplay()?$"ALL READY · {Math.Max(0,(int)Math.Ceiling(replayCountdown))}":goAtLocal>0?$"ALL READY · {Math.Max(0,(int)Math.Ceiling((goAtLocal-NowMs())/1000.0))}":null;
    static GUIStyle readyStyle;
    // OnGUI, every event (a button needs the mouse events): the READY button under the deployment banner, players only
    static void DrawReadyButton()
    {
        // the HUD panel (DeployPanel.cs) has the button. Lateralus 3 Dec 21:3x: the old IMGUI button showed while the Escape menu was open,
        // because the panel hides for menus and this check only looked at "shown"; now any panel built for this battle stands in for it.
        if(DeployPanelShown||DeployPanelBuilt)return;
        if(InReplay()){DrawReplayReady();return;}
        if(readyEnded||!readyHub||joinedRunning||readySession==IntPtr.Zero)return;
        if(OnlineSetupLeft()==null)return;
        Humans(out bool me,out _);if(!me)return;
        int size=Math.Max(14,Screen.height/60);
        if(readyStyle==null||readyStyle.fontSize!=size)readyStyle=new GUIStyle(GUI.skin.button){fontSize=size,fontStyle=FontStyle.Bold};
        float w=size*11,h=size*2.2f,y=Screen.height*0.13f+Math.Max(16,Screen.height/38)*1.9f+size*1.8f;
        var old=GUI.backgroundColor;GUI.backgroundColor=myReady?new Color(0.3f,0.85f,0.4f):new Color(0.85f,0.85f,0.85f);
        string label=(myReady?"READY ✓":"READY")+$"   {readyCount} / {Math.Max(readyNeed,1)}";
        if(GUI.Button(new Rect((Screen.width-w)/2,y,w,h),label,readyStyle))
        {
            readyClick.Click();nextReadyPoll=0;
            MelonLogger.Msg("FREEDOM_ARROW_DEPLOY_READY "+(myReady?"ready":"not ready"));
        }
        GUI.backgroundColor=old;
    }
    // replay: the recorded ready count in the READY button's place, read only (no click)
    static void DrawReplayReady()
    {
        if(replayNeed<=0||OnlineSetupLeft()==null)return;
        int size=Math.Max(14,Screen.height/60);
        if(readyStyle==null||readyStyle.fontSize!=size)readyStyle=new GUIStyle(GUI.skin.button){fontSize=size,fontStyle=FontStyle.Bold};
        float w=size*11,h=size*2.2f,y=Screen.height*0.13f+Math.Max(16,Screen.height/38)*1.9f+size*1.8f;
        var old=GUI.backgroundColor;GUI.backgroundColor=replayN>=replayNeed?new Color(0.3f,0.85f,0.4f):new Color(0.6f,0.6f,0.6f);
        GUI.Box(new Rect((Screen.width-w)/2,y,w,h),$"READY   {replayN} / {replayNeed}",readyStyle);
        GUI.backgroundColor=old;
    }
}
