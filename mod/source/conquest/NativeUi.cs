using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Il2CppTMPro;
using Il2CppBrokenArrow.Client.Ecs.UI.HUD.GameModes.WarGoals;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppNetworkCommon.Enums;

namespace FreedomArrow.Conquest;
public sealed partial class Prototype
{
    static bool updatingHud;
    static bool uiEnabled;
    static View labelView;
    static string labelMap;
    static GUIStyle labelStyle,bannerStyle;
    static bool labelsOff,labelsLogged,barsOff,barsLogged,matchEnded;
    static bool uiFault;
    static UiSnapshot uiSnapshot;
    sealed class UiSnapshot
    {
        public WarGoalsPanel Panel;
        public string Phase,Time;
        public float PhaseSize;
        public Color TimerColor;
        public bool AlphaBar,BravoBar,AlphaConquest,BravoConquest,PhaseActive,ProgressActive,MessageActive;
        public readonly List<(GameObject widget,bool active)> HiddenRoots=new();
        public readonly List<Image> PhaseBoxes=new();
    }
    static void HidePhaseRoot(WarGoalsPanel panel,Transform phasePart)
    {
        // Select only a phase branch. Never hide an ancestor of essential HUD widgets.
        var protectedWidgets=new[]{panel._timeText.transform,panel._alphaVictoryPointsText.transform,
            panel._bravoVictoryPointsText.transform,panel._alphaPlayersContainer,panel._bravoPlayersContainer,
            panel._zonesAlphaContainer,panel._zonesNeutralContainer,panel._zonesBravoContainer};
        var chosen=phasePart;
        for(var parent=phasePart.parent;parent!=null&&parent.Pointer!=panel.transform.Pointer;parent=parent.parent)
        {
            if(protectedWidgets.Any(p=>p!=null&&(p.Pointer==parent.Pointer||p.IsChildOf(parent))))break;
            chosen=parent;
        }
        if(!uiSnapshot.HiddenRoots.Any(x=>x.widget.Pointer==chosen.gameObject.Pointer))
            uiSnapshot.HiddenRoots.Add((chosen.gameObject,chosen.gameObject.activeSelf));
        chosen.gameObject.SetActive(false);
    }
    // The boxes mark the three native phases. Only the fill bar stays. Turn off the Image and not the
    // object, because the fill bar can be a child of a box.
    const float PhaseTextScale=0.75f;
    static void HidePhaseBoxes(WarGoalsPanel panel)
    {
        var fill=panel._phasePeriodProgressImage;
        foreach(var root in uiSnapshot.HiddenRoots)
        {
            if(root.widget==null)continue;
            foreach(var image in root.widget.GetComponentsInChildren<Image>(true))
            {
                bool keep=image.Pointer==fill.Pointer;
                Log("phase_image",new{name=image.name,keep,width=image.rectTransform.rect.width});
                if(keep||!image.enabled)continue;
                image.enabled=false;
                uiSnapshot.PhaseBoxes.Add(image);
            }
        }
    }
    // The green number under each team bar: the points that team gets on the next tick.
    static TextMeshProUGUI alphaNextTick,bravoNextTick;
    static bool nextTickOff;
    static TextMeshProUGUI NextTickText(GoalsBar bar,TextMeshProUGUI label)
    {
        if(label!=null)return label;
        var source=bar._progressText;
        var clone=UnityEngine.Object.Instantiate(source.gameObject,source.transform.parent);
        clone.name="FA_NextTick";
        var text=clone.GetComponent<TextMeshProUGUI>();
        var rect=text.rectTransform;
        rect.anchoredPosition=rect.anchoredPosition-new Vector2(0,rect.rect.height);
        text.color=Color.green;
        return text;
    }
    static void ShowNextTick(WarGoalsPanel panel)
    {
        if(nextTickOff||zones==null)return;
        try
        {
            var next=ledger.Forecast(zones);
            alphaNextTick=NextTickText(panel._alphaConquestBar,alphaNextTick);
            bravoNextTick=NextTickText(panel._bravoConquestBar,bravoNextTick);
            bool bravo=LocalIsBravo(panel);
            alphaNextTick.text=Settings.NextTickLabel(bravo?next.Bravo:next.Alpha);
            bravoNextTick.text=Settings.NextTickLabel(bravo?next.Alpha:next.Bravo);
        }
        catch(Exception e)
        {
            nextTickOff=true;MelonLogger.Error("FREEDOM_ARROW_NEXT_TICK_FAILED: off for this session. "+e.Message);
        }
    }
    public static void SetNativeUi(bool enabled)
    {
        if(view==null||!Guarded(view.Service))throw new InvalidOperationException("Native UI experiment requires guarded local battle");
        if(!enabled&&config.PhasePolicy=="continuous")throw new InvalidOperationException("Continuous policy requires the phase-free HUD; use the native policy to restore phase widgets");
        if(uiFault&&enabled)throw new InvalidOperationException("UI experiment failed; inspect log");
        uiEnabled=enabled;
        if(!enabled)RestoreNativeUi();
        Log("native_ui_mode",new{enabled,scope="native WarGoalsPanel; F10 toggle; does not change scoring state"});
    }
    public static void SetScoringOverlay(bool enabled)
    {
        if(view==null||!Guarded(view.Service))throw new InvalidOperationException("No guarded local battle");
        config.ShowOverlay=enabled;Log("scoring_overlay_mode",new{enabled});
    }
    // Timer ticks also run during deployment, so the labels can show before combat starts.
    static void NoteLabelMode(View candidate)
    {
        if(labelView!=null&&labelView.Pointer==candidate.Pointer)return;
        labelView=candidate;labelMap=null;labelsOff=false;labelsLogged=false;barsLogged=false;matchEnded=false;leaving=false;
    }
    // Osama, 7 November: the zone point labels and round banner go away when the match ends, not when the player leaves.
    static void HideLabels(string reason){if(matchEnded||labelView==null)return;matchEnded=true;Log("zone_labels_hidden",new{reason});}
    // Set when the player confirms leaving (Escape menu); cleared when the next match's mode or preview screen comes up.
    static bool leaving,readyFrameFailed;
    public static void LeavingMatch(){leaving=true;try{Log("leaving_match",new{t=Time.unscaledTime});}catch{}}
    static void ClearLabelMode(){labelView=null;labelMap=null;}
    static double clockOffset=-1;
    static float clockStart;
    static double ShownElapsed()=>Settings.ShownElapsed(ledger.Elapsed,clockOffset,Time.unscaledTime-clockStart);
    // Online, the scenario script pauses the game before the mode exists. There is no match clock or panel yet.
    static float onlineSetupStart=-1;
    // Lateralus 3 Dec 2026 18:2x (the banner and READY covered the buy-menu unit card): the online deployment banner and button are now the HUD
    // panel in DeployPanel.cs, under the game's own HUD, so the card draws over it. The 71f1b38a step-aside check (a FindObjectsOfType 4 times
    // a second) is gone with it.
    static void DrawBanner(string text,int size)
    {
        if(bannerStyle==null||bannerStyle.fontSize!=size)bannerStyle=new GUIStyle(GUI.skin.label){fontSize=size,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
        float y=Screen.height*0.13f+stackBannerDrop,h=size*1.8f;
        GUI.contentColor=Color.black;GUI.Label(new Rect(2,y+2,Screen.width,h),text,bannerStyle);
        GUI.contentColor=Color.white;GUI.Label(new Rect(0,y,Screen.width,h),text,bannerStyle);
    }
    // Lateralus 16 Nov 2026: the DEPLOYMENT banner started on the "BATTLE STARTS IN" map preview screen, which is paused too. Read from
    // GameAssembly 6000.3.24f1 (GameModeService.OnlineTick 0x441430): the room server's NetworkRoomService.State.Status is 0/1 while players
    // connect, 10 (RoomStatus.DeploymentPhase) on that preview screen, and 20 (InProcess) once the battle runs. Our deployment is the
    // scenario script's pause inside the battle, so the banner runs only at InProcess.
    static string lastRoomStatus;
    // Set on the "BATTLE STARTS IN" preview screen; the online deployment hold starts only after it (not for a player who rejoins mid-match).
    static bool sawPreview;
    // Preview screen seen before this battle started running; joinedRunning = this client joined the running battle without it (a reconnect).
    static bool previewThisMatch,joinedRunning;
    // The local deployment countdown starts when this client first sees the paused battle, so a client that joined mid-match would show
    // the full time again: it shows the banner without a countdown.
    static string SetupText(double left)=>joinedRunning?"DEPLOYMENT":Settings.SetupBanner(left);
    static bool BattleRunning()
    {
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var service,false);
        var status=service?._networkRoomService?.State?.Status;
        string state=status?.ToString()??"none";
        if(state!=lastRoomStatus)
        {
            lastRoomStatus=state;Log("online_room_status",new{status=state,t=Time.unscaledTime});
            if(status==RoomStatus.DeploymentPhase){leaving=false;sawPreview=true;previewThisMatch=true;}
            // Osama 28 Nov 2026 16:4x (vs AI lobby, 'I'm getting this now'): a lobby with 1 human and an AI bot goes WaitClients ->
            // AllClientsConnected -> InProcess with no preview screen, so every vs AI match counted as a rejoin and showed DEPLOYMENT without
            // its countdown. A client that saw AllClientsConnected was there for the start; a reconnect lands straight in InProcess.
            // Osama 29 Nov 2026 12:0x ('apply it'): FA online lobbies never report DeploymentPhase either (0 of 157 match starts on 29 Nov,
            // none in 22/25 Nov samples), so sawPreview stayed false and the deployment hold skipped itself as a 'rejoin' in every match.
            if(status==RoomStatus.AllClientsConnected){previewThisMatch=true;sawPreview=true;}
            // Lateralus 28 Nov 2026 (ranked game): a player who reconnected saw the deployment banner at 3:00 again and, after a second
            // reconnect, the match clock at 45:00. A client that reaches the running battle without the preview screen joined mid-match.
            if(status==RoomStatus.InProcess){joinedRunning=!previewThisMatch;previewThisMatch=false;Log("online_battle_joined",new{midMatch=joinedRunning});
                if(joinedRunning){sawPreview=false;MelonLogger.Msg("FREEDOM_ARROW_REJOIN: joined a running battle (no preview screen); deployment banner without a countdown, clock from the server time");}}
        }
        return status==RoomStatus.InProcess;
    }
    // Seconds of the online deployment pause left, or null. From 16 Nov 2026 the conquest mode starts with the pause (scenarios/common.py
    // conquest_during_deployment), so this also runs while the mode and its labels are up.
    // Replay (Lateralus 2 Dec 2026): show the deployment countdown only, timed by the replay's own clock (ReplayService.TimeMs), so it
    // follows the playback speed, pauses with the replay and goes back with a seek. The first frame of the recorded scenario pause on an FA
    // map is the start; it is kept until the replay is left. No hold is started in a replay (see OnlineDeployFrame).
    static double replayDeployStartMs=-1;static bool replayReleased;
    static double? ReplaySetupLeft()
    {
        Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayService rs=null;
        try{GameServices.TryGetService(out rs,false);}catch{}
        if(rs==null)return null;
        double t=rs.TimeMs;
        if(replayDeployStartMs<0)
        {
            if(GameController.Instance?.GameSession?.IsPaused!=true||!BattleRunning()
                ||!config.MapZoneWeights.ContainsKey(Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenariosService.ActiveScenario?.Name??""))return null;
            replayDeployStartMs=t;replayReleased=false;
            Log("replay_setup_banner_started",new{timeMs=t,config.OnlineDeploySeconds,speed=rs.PlaybackSpeed});
        }
        if(t<replayDeployStartMs)return null;   // seeked to before the deployment began
        // Everyone ready ended the live deployment early (MatchRecord): the replay's script pause runs the full 3:00, so the replay lets go at the
        // recorded length instead (Lateralus 2 Dec 2026, dev.5: units stood still while the recorded match played on).
        double deploy=config.OnlineDeploySeconds;
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gms,false);
        var rec=MatchRecord.ForReplay(gms?._networkRoomService?.State?.FightId??0);
        if(rec!=null&&rec.deploySeconds>0&&rec.deploySeconds<deploy)
        {
            deploy=rec.deploySeconds;
            if((t-replayDeployStartMs)/1000.0>=deploy&&!replayReleased)
            {
                replayReleased=true;
                // dev.6 test (Lateralus 2 Dec 16:5x): unpausing alone did nothing. ArrowReplay's ScenarioPause keeps its own "held" flag from the
                // script's pause node and re-pauses on every UpdateReplayGameTime until the node's unpause at 3:00. Its flag is cleared
                // (ScenarioPause.Reset), then the game recomputes the replay's pause state (speed, status) the way ArrowReplay's own "off" does.
                try{var arp=HarmonyLib.AccessTools.TypeByName("FreedomArrowReplay.ScenarioPause")??HarmonyLib.AccessTools.TypeByName("ArrowReplay.ScenarioPause");HarmonyLib.AccessTools.Method(arp,"Reset")?.Invoke(null,null);}
                catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_DEPLOY_READY replay: ArrowReplay pause not cleared: "+e.Message);}
                var ss=GameController.Instance?.GameSession;if(ss!=null&&ss.IsPaused)ss.IsPaused=false;
                try{gms?._networkRoomService?.UpdateReplayGameTime();}catch{}
                Log("replay_deploy_released",new{deploy,timeMs=t});MelonLogger.Msg($"FREEDOM_ARROW_DEPLOY_READY replay: deployment released at {deploy:0.0} s (everyone was ready)");
            }
        }
        // the recording unpaused before 3:00 (everyone ready, Lateralus 2 Dec 2026): the deployment is over
        if(GameController.Instance?.GameSession?.IsPaused!=true&&t-replayDeployStartMs>2000)return null;
        double left=deploy-(t-replayDeployStartMs)/1000.0;
        return left>0?left:null;
    }
    // dev.10 test (Lateralus 2 Dec 20:1x): seconds since the replay's deployment began, on the replay clock (null before / outside it). ReplaySetupLeft
    // counts down from the RECORDED length (22.9 s), so "3:00 - left" was 157 s off and every recorded ready event looked already past.
    static double? ReplayDeployElapsed()
    {
        if(replayDeployStartMs<0)return null;
        Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayService rs=null;
        try{GameServices.TryGetService(out rs,false);}catch{}
        if(rs==null)return null;
        double s=(rs.TimeMs-replayDeployStartMs)/1000.0;return s<0?null:s;
    }
    static double? OnlineSetupLeft()
    {
        if(ReadyEnded)return null;
        if(InReplay())return ReplaySetupLeft();
        replayDeployStartMs=-1;
        if(economyOnlineGuard?.Invoke()!=true||GameController.Instance?.GameSession?.IsPaused!=true
            ||!config.MapZoneWeights.ContainsKey(Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenariosService.ActiveScenario?.Name??"")
            ||!BattleRunning()){onlineSetupStart=-1;return null;}
        if(onlineSetupStart<0){onlineSetupStart=Time.unscaledTime;Log("online_setup_banner_started",new{t=onlineSetupStart,config.OnlineDeploySeconds,modeUp=view!=null,
            elapsed=ledger?.Elapsed});}
        double left=config.OnlineDeploySeconds-(Time.unscaledTime-onlineSetupStart);
        return left>0?left:null;
    }
    static void DrawOnlineSetup()
    {
        if(DeployPanelShown)return;
        if(OnlineSetupLeft() is double left)DrawBanner(ReadyBanner()??SetupText(left),Math.Max(16,Screen.height/38));
    }
    // Option 4 (Lateralus 28 Nov 2026): when this PC's score lacks points after a reconnect, say so under the banner instead of showing a
    // short total as if it were complete.
    static GUIStyle noteStyle;
    static void DrawScoreNote()
    {
        if(!ScoreIncomplete)return;
        string text=resumeGap>0?$"Score is missing {resumeGap} scoring tick{(resumeGap==1?"":"s")} from your reconnect":"Score counted only since you reconnected";
        int size=Math.Max(11,Screen.height/80);
        if(noteStyle==null||noteStyle.fontSize!=size)noteStyle=new GUIStyle(GUI.skin.label){fontSize=size,alignment=TextAnchor.MiddleCenter};
        float y=Screen.height*0.13f+stackBannerDrop+Math.Max(16,Screen.height/38)*1.9f,h=size*1.8f;
        GUI.contentColor=Color.black;GUI.Label(new Rect(1,y+1,Screen.width,h),text,noteStyle);
        GUI.contentColor=new Color(0.85f,0.85f,0.85f);GUI.Label(new Rect(0,y,Screen.width,h),text,noteStyle);
    }
    static void DrawRoundBanner()
    {
        if(ledger==null||view==null||view.Pointer!=labelView.Pointer)return;
        if(DeployPanelShown&&setupEnds<0)return;   // online deployment: the HUD panel shows the timer
        string setup=setupEnds>=0?Settings.SetupBanner(setupEnds-Time.unscaledTime)
            :view.Service._isOnline&&!DeployPanelShown&&OnlineSetupLeft() is double left?ReadyBanner()??SetupText(left):null;
        if(setup==null&&RoundBannerUi)return;   // round texts: the HUD strip (ScoreStack.UpdateRoundBanner)
        string text=setup??config.RoundAnnouncement(ShownElapsed(),ledger.Duration);
        if(text==null)return;
        DrawBanner(text,Math.Max(setup!=null?16:12,Screen.height/(setup!=null?38:64)));
    }
    // Lateralus 16 Nov 2026: the zone values stayed on screen over the Escape menu. Nothing of ours draws while it (or the settings it
    // opens) is up. EscapeMenu.IsActive is the game's own flag; the settings screen is looked up at most once a second.
    // 0.9.0-dev.37 (Osama 17 Nov 2026, 5v5 FPS test, FREEDOM_ARROW_SLOW_FRAME lines): FindObjectOfType searches every object in the scene and took
    // 7-11 ms in a 5v5 battle, once a second, every second, so it caused most of the >50 ms frames. The settings screen can only be opened from
    // the Escape menu, so the search now runs only while the Escape menu is up, for 10 s after it closes, or while settings is open, and the
    // found screen is kept, so later checks are a cheap activeInHierarchy read. SettingsSearches is in the FREEDOM_ARROW_HOOK_HEALTH line.
    static float menuCheckedAt=-10,escapeSeenAt=-100;static bool settingsOpen,menuLogged;
    static Il2CppBrokenArrow.Client.Ecs.UI.Menu.Settings.SettingsScreen settingsScreen;
    public static int SettingsSearches;
    static bool MenuOpen()
    {
        float now=Time.unscaledTime;
        if(Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.EscapeMenu.IsActive){escapeSeenAt=now;return true;}
        // Lateralus 23 Nov 2026: the zone values and the setup banner also showed over the scoreboard (Tab). The scoreboard is
        // PlayersListPanel; IsOpened is the game's own static flag, set while it is open.
        if(Il2CppBrokenArrow.Client.Ecs.UI.HUD.PlayersListPanel.IsOpened)return true;
        if(settingsScreen!=null&&settingsScreen.WasCollected)settingsScreen=null;
        if(settingsScreen!=null){settingsOpen=settingsScreen.gameObject.activeInHierarchy;return settingsOpen;}
        if(!settingsOpen&&now-escapeSeenAt>10f)return false;
        if(now-menuCheckedAt>=1f)
        {
            menuCheckedAt=now;SettingsSearches++;
            settingsScreen=UnityEngine.Object.FindObjectOfType<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Settings.SettingsScreen>();
            settingsOpen=settingsScreen!=null&&settingsScreen.gameObject.activeInHierarchy;
        }
        return settingsOpen;
    }
    // Lateralus 3 Dec 2026 20:3x ("when viewing a replay the zones do not display the zone values for the map"): a dev.10 replay on 3 Dec drew
    // all 5 labels, so it is not every replay. In a replay, the first time (and each change) the labels are not drawn, one line names the
    // reason: FREEDOM_ARROW_REPLAY_LABELS hidden: <reason>.
    static string replayWhy="";static float replayWhyNext;
    static string ReplayModeDetail()
    {
        try
        {
            GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm,false);
            if(gm==null)return "no GameModeService";
            var cur=gm.CurrentGameMode;
            return $"current mode {(cur==null?"none":((Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)cur).Cast<Il2CppSystem.Object>().GetIl2CppType().Name)}, mode active {gm._gameModeIsActive}, {GuardDetail(gm)}";
        }
        catch(Exception e){return "mode read failed: "+e.Message;}
    }
    static void ReplayLabelWhy()
    {
        if(Time.unscaledTime<replayWhyNext)return;replayWhyNext=Time.unscaledTime+2f;
        bool replay=false;try{replay=InReplay();}catch{}
        if(!replay){replayWhy="";return;}
        string menu=Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.EscapeMenu.IsActive?"Escape menu open":Il2CppBrokenArrow.Client.Ecs.UI.HUD.PlayersListPanel.IsOpened?"scoreboard (PlayersListPanel) open":"settings open";
        string why=leaving?"leaving":MenuOpen()?menu:labelsOff?"labels switched off after a fault":!config.ShowOverlay?"overlay setting off"
            :labelView==null?"no FA game mode seen (no ConquestMode timer tick yet); "+ReplayModeDetail():matchEnded?"match end reached":!Guarded(labelView.Service)?"not a guarded FA scenario battle: "+GuardDetail(labelView.Service)
            :labelMap==null&&labelView.ZoneIds().Count==0?"the mode has no zones":"";
        if(why==replayWhy)return;replayWhy=why;
        MelonLogger.Msg(why.Length==0?"FREEDOM_ARROW_REPLAY_LABELS shown":"FREEDOM_ARROW_REPLAY_LABELS hidden: "+why);
    }
    public void OnGUI()
    {
        DrawVersionLabel();
        // 28 Nov 2026 (run P2: Freedom Arrow.OnGUI 0.15 ms per frame, called for the layout and the repaint event): everything below draws on
        // the repaint event only, so the menu checks are skipped for the other events.
        try{if(!leaving)DrawReadyButton();}catch(Exception e){if(!readyFrameFailed){readyFrameFailed=true;MelonLogger.Error("FREEDOM_ARROW_DEPLOY_READY_FAILED: "+e.Message);}}
        if(Event.current.type==EventType.Repaint)ReplayLabelWhy();
        if(leaving||Event.current.type!=EventType.Repaint)return;
        try{if(MenuOpen()){if(!menuLogged){menuLogged=true;Log("overlay_hidden_for_menu",new{});}return;}}
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_MENU_CHECK_FAILED: "+e.Message);}
        if(!labelsOff&&config.ShowOverlay&&Event.current.type==EventType.Repaint&&labelView==null)
        {
            // A banner fault must not stop the match.
            try{DrawOnlineSetup();}catch(Exception e){labelsOff=true;MelonLogger.Error("FREEDOM_ARROW_ONLINE_SETUP_FAILED: off for this session. "+e.Message);}
            return;
        }
        if(labelsOff||matchEnded||labelView==null||!config.ShowOverlay||Event.current.type!=EventType.Repaint)return;
        try
        {
            if(!Guarded(labelView.Service))return;
            if(labelMap==null)
            {
                if(labelView.ZoneIds().Count==0)return;
                labelMap=MapName(labelView);
            }
            int size=Math.Max(12,Screen.height/56);
            if(labelStyle==null||labelStyle.fontSize!=size)labelStyle=new GUIStyle(GUI.skin.label){fontSize=size,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
            var color=GUI.contentColor;
            DrawRoundBanner();
            DrawScoreNote();
            int drawn=labelView.DrawWeights(labelMap,config,labelStyle);
            GUI.contentColor=color;
            if(!labelsLogged){labelsLogged=true;Log("zone_labels",new{map=labelMap,drawn,camera=drawn>=0});}
        }
        catch(Exception e)
        {
            // A label fault must not stop scoring.
            labelsOff=true;MelonLogger.Error("FREEDOM_ARROW_ZONE_LABELS_FAILED: off for this match. "+e.Message);
        }
    }
    // F8 only. Vanilla pauses the session for its deployment phase; online, the room server controls that phase.
    static float setupEnds=-1;
    static IntPtr setupSession;
    static void StartSetup(View candidate)
    {
        if(candidate.Service._isOnline||config.SetupSeconds<=0)return;
        // A setup fault must not stop scoring.
        try
        {
            var session=GameController.Instance.GameSession;
            session.IsPaused=true;
            setupSession=session.Pointer;
            setupEnds=Time.unscaledTime+config.SetupSeconds;
            Log("setup_started",new{config.SetupSeconds});
        }
        catch(Exception e){setupEnds=-1;MelonLogger.Error("FREEDOM_ARROW_SETUP_FAILED: setup phase off. "+e.Message);}
    }
    // offline LLM test (CommanderGeneral.ReadyCheck): ends the offline setup pause, which SetupFrame would otherwise put back every frame
    internal static void SkipSetup(){EndSetup("ready check");}
    static void EndSetup(string reason)
    {
        if(setupEnds<0)return;
        setupEnds=-1;
        var session=GameController.Instance?.GameSession;
        if(session!=null&&session.Pointer==setupSession)session.IsPaused=false;
        Log("setup_ended",new{reason});
    }
    static void SetupFrame()
    {
        if(setupEnds<0)return;
        try
        {
            var session=GameController.Instance?.GameSession;
            if(session==null||session.Pointer!=setupSession||view==null){EndSetup("session closed");return;}
            if(Time.unscaledTime>=setupEnds){EndSetup("time");return;}
            // The pause button must not end the setup phase early.
            if(!session.IsPaused)session.IsPaused=true;
        }
        catch(Exception e){setupEnds=-1;MelonLogger.Error("FREEDOM_ARROW_SETUP_FAILED: setup phase off. "+e.Message);}
    }
    // Online deployment hold (Osama 22 Nov 2026: "we had a person spawn before the game started"). Every online FA map's script pauses
    // each player's own game for OnlineDeploySeconds at battle start (scenarios/common.py add_deployment: pauseGame true, delay,
    // pauseGame false); Skirmish copies have no pause. The pause is local (GameSessionContext.IsPaused, game speed 0 on this PC only), so
    // a client whose pause does not hold keeps its purchase timers and income running while the others wait. R2 logs 21-22 Nov 2026:
    // 3 matches had one such player (9835965, 9842400 on 0.9.3; 9851894 on 0.9.4); in 9851894 TNTScientist's first unit was on the map 12 s into the
    // pause, he had 19 units and +733 points at the end of it, the other five players none and +0. This holds the pause on this client
    // from its first battle frame until HoldMargin before the window ends; the script's own pauseGame(false) then ends deployment. If this
    // hold had to restore the pause and the game is still paused HoldMargin after the window, the hold releases it itself. A player who
    // rejoins a running match (no preview screen first) gets no hold.
    const double HoldMargin=5;
    static float onlineHoldStart=-1;
    static IntPtr onlineHoldSession;
    static int onlineHoldRestores;
    static bool onlineHoldDone,onlineHoldFailed,onlineHoldSkipLogged;
    static bool OnlineDeployMap(string name)=>name!=null&&config.MapZoneWeights.ContainsKey(name)&&!name.Contains(" Skirmish ");
    // Lateralus 2 Dec 2026 (0.9.10-dev.2, ArrowReplay test): in a replay the hold re-paused the playback for 180 real seconds whatever the replay
    // speed, so after ArrowReplay ended the recorded deployment at 3:20 the units stood still while the recorded kills and shots played on, and
    // the DEPLOYMENT banner counted down in real time. A replay plays the recorded pause by itself: no hold, no countdown banner.
    static bool InReplay()
    {
        try{GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var s,false);return s?._networkRoomService?.IsReplay==true;}
        catch{return false;}
    }
    static bool replaySkipLogged;
    static void OnlineDeployFrame()
    {
        if(onlineHoldFailed)return;
        try
        {
            // BattleRunning() also records the room status and sets sawPreview on the "BATTLE STARTS IN" screen, so it runs first and on
            // every frame. Before 27 Nov 2026 it sat last in the chain below: on the preview screen an earlier test failed, sawPreview was
            // never set, and the hold skipped itself silently in every online match (no FREEDOM_ARROW_DEPLOY_HOLD line in any 0.9.6/0.9.7
            // log; Osama 26 Nov 23:1x, a player moving 90 s into the deployment of [4v4] Airport 0.2).
            bool running=BattleRunning();
            if(InReplay())
            {
                if(!replaySkipLogged){replaySkipLogged=true;MelonLogger.Msg("FREEDOM_ARROW_DEPLOY_HOLD not started: replay (the recording plays its own deployment pause)");}
                onlineHoldStart=-1;onlineHoldDone=false;onlineHoldRestores=0;return;
            }
            replaySkipLogged=false;
            var session=GameController.Instance?.GameSession;
            string scenario=Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenariosService.ActiveScenario?.Name;
            bool guard=economyOnlineGuard?.Invoke()==true,map=OnlineDeployMap(scenario);
            if(session==null||!guard||!map||!running)
            {
                if(running&&!onlineHoldSkipLogged&&(map||guard))
                {
                    onlineHoldSkipLogged=true;
                    MelonLogger.Msg($"FREEDOM_ARROW_DEPLOY_HOLD not started: session {(session!=null)}, online guard {guard}, online FA map {map} ('{scenario}')");
                }
                if(!running)onlineHoldSkipLogged=false;
                onlineHoldStart=-1;onlineHoldDone=false;onlineHoldRestores=0;return;
            }
            if(onlineHoldStart<0||session.Pointer!=onlineHoldSession)
            {
                if(!sawPreview)
                {
                    onlineHoldDone=true;onlineHoldStart=Time.unscaledTime;onlineHoldSession=session.Pointer;
                    MelonLogger.Msg("FREEDOM_ARROW_DEPLOY_HOLD not started: no preview screen seen (rejoin into a running match)");
                    return;
                }
                sawPreview=false;
                onlineHoldStart=Time.unscaledTime;onlineHoldSession=session.Pointer;onlineHoldRestores=0;onlineHoldDone=false;
                Log("online_deploy_hold_started",new{paused=session.IsPaused,config.OnlineDeploySeconds});
                MelonLogger.Msg($"FREEDOM_ARROW_DEPLOY_HOLD started: {config.OnlineDeploySeconds} s, game paused {session.IsPaused}");
            }
            if(onlineHoldDone)return;
            if(ReadyEnded)
            {   // everyone ready: the hold lets go now (DeployReady.cs unpauses)
                onlineHoldDone=true;if(session.IsPaused)session.IsPaused=false;
                Log("online_deploy_hold_ended",new{restores=onlineHoldRestores,ready=true});MelonLogger.Msg("FREEDOM_ARROW_DEPLOY_HOLD ended early: everyone ready");return;
            }
            double left=config.OnlineDeploySeconds-(Time.unscaledTime-onlineHoldStart);
            if(left>HoldMargin)
            {
                if(!session.IsPaused)
                {
                    session.IsPaused=true;
                    if(++onlineHoldRestores==1)MelonLogger.Warning($"FREEDOM_ARROW_DEPLOY_HOLD this game was not paused {Time.unscaledTime-onlineHoldStart:0.0} s into deployment; pause restored");
                }
                return;
            }
            if(left>-HoldMargin)return;
            onlineHoldDone=true;
            bool released=onlineHoldRestores>0&&session.IsPaused;
            if(released)session.IsPaused=false;
            Log("online_deploy_hold_ended",new{restores=onlineHoldRestores,released});
            MelonLogger.Msg($"FREEDOM_ARROW_DEPLOY_HOLD ended: pause restored {onlineHoldRestores} time(s){(released?", released by the hold":"")}");
        }
        catch(Exception e){onlineHoldFailed=true;MelonLogger.Error("FREEDOM_ARROW_DEPLOY_HOLD_FAILED: off for this session. "+e.Message);}
    }
    public void OnUpdate()
    {
        SetupFrame();
        OnlineDeployFrame();
        try{MatchRecord.Tick();}catch{}
        try{DeployReadyFrame();}catch(Exception e){if(!readyFrameFailed){readyFrameFailed=true;MelonLogger.Error("FREEDOM_ARROW_DEPLOY_READY_FAILED: "+e.Message);}}
        DeployPanelFrame();
        StateFrame();
        CombatFrame();
        try{ZoneLabels.Frame();}catch{}
        EconomyFrame();
        DispatchPendingEnding();
        if(uiSnapshot!=null&&uiSnapshot.Panel==null){uiEnabled=false;RestoreNativeUi();}
        bool retainContinuousUi=view!=null&&continuousModePointer==view.Pointer;
        if(uiSnapshot!=null&&!retainContinuousUi&&(view==null||!Guarded(view.Service))) {uiEnabled=false;RestoreNativeUi();}
        if(config.EnableDeveloperFixtures&&view!=null&&Guarded(view.Service)&&Input.GetKeyDown(KeyCode.F10))
        {
            if(config.PhasePolicy=="continuous"||uiFault)Log("native_ui_toggle_refused",new{reason="Continuous policy or UI fault requires retained HUD state"});
            else SetNativeUi(!uiEnabled);
        }
        if(config.EnableDeveloperFixtures&&view!=null&&Guarded(view.Service)&&Input.GetKeyDown(KeyCode.F11))SetScoringOverlay(!config.ShowOverlay);
        // Ctrl+F9: destruction round now (dev builds; offline or vs AI with one human; DestructionScore.cs DestructionTest)
        if(view!=null&&Input.GetKeyDown(KeyCode.F9)&&(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl))&&Guarded(view.Service))DestructionTest(view);
    }
    // The panel's "alpha" widgets show the local player's own team, as the native UpdateConquestPoints does
    // (it reads _session.CurrentPlayer.TeamSide). A Bravo player sees Bravo on the "alpha" bar.
    static bool LocalIsBravo(WarGoalsPanel panel)=>panel._session?.CurrentPlayer?.TeamSide==TeamSide.Bravo;
    // Native conquest bars show points out of the score limit. A bar fault turns off the bars, not the scoring.
    static bool ShowScoreBars(WarGoalsPanel panel)
    {
        if(barsOff||ledger.ScoreLimit<=0)return false;
        try
        {
            bool bravo=LocalIsBravo(panel);
            ShowScoreBar(panel._alphaConquestBar,bravo?ledger.TotalBravo:ledger.TotalAlpha);
            ShowScoreBar(panel._bravoConquestBar,bravo?ledger.TotalAlpha:ledger.TotalBravo);
            if(!stackOff&&stackRows!=null)   // score box A (ScoreStack.cs): "/300" labels, conquest fill + gold destruction fill
            {
                ShowStackBar(panel._alphaConquestBar,stackGoldLeft,stackTeamLeft,bravo?ledger.Bravo:ledger.Alpha,bravo?ledger.TotalBravo:ledger.TotalAlpha);
                ShowStackBar(panel._bravoConquestBar,stackGoldRight,stackTeamRight,bravo?ledger.Alpha:ledger.Bravo,bravo?ledger.TotalAlpha:ledger.TotalBravo);
            }
            if(!barsLogged)
            {
                barsLogged=true;
                Log("score_bars",new{limit=ledger.ScoreLimit,alphaVisible=panel._alphaConquestBar.gameObject.activeInHierarchy,bravoVisible=panel._bravoConquestBar.gameObject.activeInHierarchy});
            }
            return true;
        }
        catch(Exception e)
        {
            barsOff=true;MelonLogger.Error("FREEDOM_ARROW_SCORE_BARS_FAILED: off for this session. "+e.Message);
            return false;
        }
    }
    static void ShowScoreBar(GoalsBar bar,int points)
    {
        bar.gameObject.SetActive(true);
        bar._progress.fillAmount=Mathf.Clamp01(points/(float)ledger.ScoreLimit);
        // Auto-size so that three digit scores stay in the box and are not cut off.
        var text=bar._progressText;
        if(!text.enableAutoSizing)
        {
            text.fontSizeMax=text.fontSize;
            text.fontSizeMin=text.fontSize*0.4f;
            text.enableAutoSizing=true;
        }
        text.text=$"{points}/{ledger.ScoreLimit}";
        // The stars and markers belong to the native three-goal mode.
        foreach(var marker in new Component[]{bar._goalPointA,bar._goalPointB,bar._goalPointC,bar._goalIconA,bar._goalIconB,bar._goalIconC,bar._progressLineMain,bar._limiterParent})
            if(marker!=null&&marker.gameObject.activeSelf)marker.gameObject.SetActive(false);
    }
    static int lastTimerShown=-1;static string lastTimerText;
    public static void UpdateNativeUi(WarGoalsPanel __instance)
    {
        if(updatingHud||!uiEnabled||uiFault||ledger==null||view==null||!Guarded(view.Service))return;
        if(view.Panel==null||view.Panel.Pointer!=__instance.Pointer)return;
        if(!__instance.isActiveAndEnabled)return;
        try
        {
            updatingHud=true;
            if(uiSnapshot!=null&&(uiSnapshot.Panel==null||uiSnapshot.Panel.Pointer!=__instance.Pointer))RestoreNativeUi();
            if(uiSnapshot==null)
            {
                lastUiSecond=-1;
                uiSnapshot=new UiSnapshot {Panel=__instance,Phase=__instance._phaseText.text,Time=__instance._timeText.text,
                    PhaseSize=__instance._phaseText.fontSize,TimerColor=__instance._timeText.color,
                    AlphaBar=__instance._alphaDestructionBar.gameObject.activeSelf,BravoBar=__instance._bravoDestructionBar.gameObject.activeSelf,
                    AlphaConquest=__instance._alphaConquestBar.gameObject.activeSelf,BravoConquest=__instance._bravoConquestBar.gameObject.activeSelf,
                    PhaseActive=__instance._phaseText.gameObject.activeSelf,ProgressActive=__instance._phasePeriodProgressImage.gameObject.activeSelf,
                    MessageActive=__instance._message.gameObject.activeSelf};
                Log("native_ui_before",new{uiSnapshot.Phase,uiSnapshot.Time,uiSnapshot.PhaseSize,uiSnapshot.AlphaBar,uiSnapshot.BravoBar});
                HidePhaseRoot(__instance,__instance._phasePeriodProgressImage.transform);
                HidePhaseRoot(__instance,__instance._phaseText.transform);
                HidePhaseBoxes(__instance);
                __instance._phaseText.fontSize=uiSnapshot.PhaseSize*PhaseTextScale;
            }
            double shown=ShownElapsed();
            int remaining=(int)Math.Ceiling(Math.Max(0,ledger.Duration-shown));
            // 28 Nov 2026 (run P2: this postfix 0.08 ms every frame): the timer text is written only when it differs from what is shown; assigning it
            // every frame made the text mesh rebuild every frame.
            // The game may write the field itself, so the shown text is compared, not a cached second.
            string timer=remaining==lastTimerShown&&lastTimerText!=null?lastTimerText:(lastTimerText=$"{remaining/60:00}:{remaining%60:00}");lastTimerShown=remaining;
            if(__instance._timeText.text!=timer)__instance._timeText.text=timer;
            if(__instance._timeText.color!=Color.cyan)__instance._timeText.color=Color.cyan;
            // The native phase bar shows the rounds. It stays hidden during the setup phase, which has the large banner.
            bool showRound=setupEnds<0&&!(view.Service._isOnline&&OnlineSetupLeft()!=null);   // online deployment has the banner too
            foreach(var root in uiSnapshot.HiddenRoots)if(root.widget!=null&&root.widget.activeSelf!=showRound)root.widget.SetActive(showRound);
            __instance._phaseText.gameObject.SetActive(showRound);
            __instance._phasePeriodProgressImage.gameObject.SetActive(showRound);
            if(showRound)
            {
                var round=config.RoundBar(shown,ledger.Duration);
                __instance._phaseText.text=round.Text;
                __instance._phasePeriodProgressImage.fillAmount=round.Progress;
            }
            __instance._message.gameObject.SetActive(false);
            if(ShowScoreBars(__instance)){ShowNextTick(__instance);UpdateStack(__instance,view);}
            else
            {
                __instance._alphaConquestBar.gameObject.SetActive(false);
                __instance._bravoConquestBar.gameObject.SetActive(false);
            }
            __instance._alphaDestructionBar.gameObject.SetActive(false);
            __instance._bravoDestructionBar.gameObject.SetActive(false);
            int second=(int)ledger.Elapsed;
            if(second!=lastUiSecond||Time.unscaledTime-lastUiWallTime>=2)
            {
                lastUiSecond=second;lastUiWallTime=Time.unscaledTime;
                Log("native_ui_readback",new{phase=__instance._phaseText.text,time=__instance._timeText.text,
                    phaseFontSize=__instance._phaseText.fontSize,
                    phaseVisible=__instance._phaseText.gameObject.activeSelf,phaseProgressVisible=__instance._phasePeriodProgressImage.gameObject.activeSelf,
                    phaseProgress=__instance._phasePeriodProgressImage.fillAmount,
                    modeBannerVisible=__instance._message.gameObject.activeSelf,alphaConquestVisible=__instance._alphaConquestBar.gameObject.activeSelf,
                    hiddenPhaseRoots=uiSnapshot.HiddenRoots.Select(x=>new{name=x.widget.name,visible=x.widget.activeSelf}).ToArray(),
                    timerVisible=__instance._timeText.gameObject.activeInHierarchy,
                    alphaScoreVisible=__instance._alphaVictoryPointsText.gameObject.activeInHierarchy,
                    bravoScoreVisible=__instance._bravoVictoryPointsText.gameObject.activeInHierarchy,
                    bravoConquestVisible=__instance._bravoConquestBar.gameObject.activeSelf,alphaDestructionVisible=__instance._alphaDestructionBar.gameObject.activeSelf,
                    bravoDestructionVisible=__instance._bravoDestructionBar.gameObject.activeSelf});
                Log("native_scoreboard_readback",new{
                    alpha=__instance._alphaVictoryPointsText.text,bravo=__instance._bravoVictoryPointsText.text,
                    time=__instance._timeText.text,ledger.Alpha,ledger.Bravo,ledger.Elapsed,
                    customHudPresent=GameObject.Find("FA_ConquestMatchHud")!=null,
                    alphaPlayersActive=__instance._alphaPlayersContainer.gameObject.activeInHierarchy,
                    bravoPlayersActive=__instance._bravoPlayersContainer.gameObject.activeInHierarchy,
                    alphaZonesActive=__instance._zonesAlphaContainer.gameObject.activeInHierarchy,
                    neutralZonesActive=__instance._zonesNeutralContainer.gameObject.activeInHierarchy,
                    bravoZonesActive=__instance._zonesBravoContainer.gameObject.activeInHierarchy});
            }
        }
        catch(Exception e){uiFault=true;uiEnabled=false;if(config.PhasePolicy=="continuous")Fail(e);else RestoreNativeUi();Log("native_ui_failed",new{error=e.ToString()});}
        finally{updatingHud=false;}
    }
    static void InvalidateHudPresentation() { config.ShowOverlay=true; }
    static int lastUiSecond=-1;
    static float lastUiWallTime=-100;
    static void RestoreUiPart(Action action,string part)
    {try{action();}catch(Exception e){Log("native_ui_part_restore_unavailable",new{part,message=e.Message});}}
    static void RestoreNativeUi()
    {
        var s=uiSnapshot;uiSnapshot=null;
        if(s==null)return;
        try
        {
            if(s.Panel==null)return;
            // Do not replay stale phase/time strings after the native phase or clock changed.
            RestoreUiPart(()=>s.Panel._phaseText.fontSize=s.PhaseSize,"phase font");
            foreach(var image in s.PhaseBoxes)if(image!=null)RestoreUiPart(()=>image.enabled=true,"phase box");
            RestoreUiPart(()=>{if(alphaNextTick!=null)UnityEngine.Object.Destroy(alphaNextTick.gameObject);if(bravoNextTick!=null)UnityEngine.Object.Destroy(bravoNextTick.gameObject);},"next tick");
            RestoreUiPart(RemoveStack,"score box A");
            RestoreUiPart(()=>s.Panel._timeText.color=s.TimerColor,"timer color");
            RestoreUiPart(()=>s.Panel._phaseText.gameObject.SetActive(s.PhaseActive),"phase label");
            RestoreUiPart(()=>s.Panel._phasePeriodProgressImage.gameObject.SetActive(s.ProgressActive),"phase progress");
            RestoreUiPart(()=>s.Panel._message.gameObject.SetActive(s.MessageActive),"message");
            RestoreUiPart(()=>s.Panel._alphaConquestBar.gameObject.SetActive(s.AlphaConquest),"Alpha conquest");
            RestoreUiPart(()=>s.Panel._bravoConquestBar.gameObject.SetActive(s.BravoConquest),"Bravo conquest");
            RestoreUiPart(()=>s.Panel._alphaDestructionBar.gameObject.SetActive(s.AlphaBar),"Alpha destruction");
            RestoreUiPart(()=>s.Panel._bravoDestructionBar.gameObject.SetActive(s.BravoBar),"Bravo destruction");
            foreach(var root in s.HiddenRoots)if(root.widget!=null)RestoreUiPart(()=>root.widget.SetActive(root.active),"phase parent");
            Log("native_ui_restored",new{phaseFontSize=s.Panel._phaseText.fontSize,alphaBar=s.Panel._alphaDestructionBar.gameObject.activeSelf,bravoBar=s.Panel._bravoDestructionBar.gameObject.activeSelf});
        }
        catch(Exception e){Log("native_ui_restore_unavailable",new{message=e.Message,scope="panel may already be destroyed"});}
    }
}
