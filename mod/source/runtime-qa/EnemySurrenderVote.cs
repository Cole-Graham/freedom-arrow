using HarmonyLib;
using Il2CppNetworkCommon.Enums;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

// 2 Dec 2026 (Lateralus, thread Lateralus3): "the other team should be able to see the surrender vote in progress (but obviously not interact with it)",
// "the enemy vote progress should appear in a different location on the screen" (both teams can vote at once).
// Step 2, read-only. Fed by SurrenderVoteLog's hooks: the vanilla HandleVoteSurrender drops a VotingData (msg 55) whose TeamSide is not ours,
// so the native panel only ever shows our own team's vote, and this panel only ever shows the other team's. They share no state.
// Sources: msg 55 for the enemy side (votes) and/or the enemy side's VotingSurrender timer (30 Alpha / 32 Bravo) appearing (countdown).
// Ends on msg 56 for that side, on that timer going away, or 5 s after the countdown runs out. Not shown to spectators or in replays (local side not Alpha/Bravo).
// Draws nothing and sends nothing to the server; IMGUI box at the right edge, away from the native vote panel.
// Untested in a match where the other team votes (dev.3 log: only our own 1v1 vote).
static class EnemySurrenderVote
{
    // Lateralus 2 Dec 13:2x: "I don't want it to slide off the screen immediately after the vote is finished. It should just stay and show the
    // result for 10 seconds". Native panel: VotingView.DestroyAsync waits _showResultDuration (+0xA8) before it slides out; a prefix on
    // ShowResultAndRelease sets it to 10 s. This overlay: the result line stays 10 s after the end message.
    const float ResultSeconds=10f;
    static bool? result;static float resultUntil;
    public static void Install(HarmonyLib.Harmony h)
    {
        var view=AccessTools.TypeByName("Il2CppBrokenArrow.Client.Ecs.UI.HUD.VotingView")??throw new TypeLoadException("VotingView");
        var show=AccessTools.Method(view,"ShowResultAndRelease")??throw new MissingMethodException("VotingView.ShowResultAndRelease");
        h.Patch(show,prefix:new HarmonyMethod(typeof(EnemySurrenderVote),nameof(BeforeResult)));
        MelonLogger.Msg($"FREEDOM_ARROW_ENEMY_SURRENDER installed: vote results stay {ResultSeconds:0} s (native panel and enemy overlay)");
    }
    static void BeforeResult(Il2CppBrokenArrow.Client.Ecs.UI.HUD.VotingView __instance,bool __0)
    {
        try{float was=__instance._showResultDuration;__instance._showResultDuration=ResultSeconds;MelonLogger.Msg($"FREEDOM_ARROW_ENEMY_SURRENDER own vote result {(__0?"passed":"failed")}: shown {ResultSeconds:0} s (was {was:0.#} s)");}
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_ENEMY_SURRENDER result hold failed: "+e.Message);}
    }

    static bool active,haveVotes;
    static TeamSide side;
    static int accepted,refused,voters,required;
    static float ends;
    static bool logged;
    static GUIStyle box,title,body;
    static int styleSize;

    static bool Enemy(TeamSide voteSide,out TeamSide mine)
    {
        mine=TeamSide.NotDefined;
        try{var me=Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession?.CurrentPlayer;if(me==null)return false;mine=me.TeamSide;}catch{return false;}
        if(mine!=TeamSide.Alpha&&mine!=TeamSide.Bravo)return false;
        return voteSide!=mine&&(voteSide==TeamSide.Alpha||voteSide==TeamSide.Bravo);
    }

    // msg 55 for any side; fields as parsed from VotingData.
    public static void Vote(TeamSide voteSide,int acc,int refu,int vot,int req)
    {
        if(!Enemy(voteSide,out _))return;
        if(!active||result!=null){active=true;side=voteSide;ends=Time.unscaledTime+30f;logged=false;result=null;}
        if(voteSide!=side)return;
        haveVotes=true;accepted=acc;refused=refu;voters=vot;required=req;
        if(!logged){logged=true;MelonLogger.Msg($"FREEDOM_ARROW_ENEMY_SURRENDER shown: {side} vote {acc}/{req} (refused {refu}, voters {vot})");}
    }

    // msg 56 for any side.
    public static void End(TeamSide voteSide,bool surrendered)
    {
        if(!active||voteSide!=side||result!=null)return;
        result=surrendered;resultUntil=Time.unscaledTime+ResultSeconds;
        MelonLogger.Msg($"FREEDOM_ARROW_ENEMY_SURRENDER ended: {side} vote {(surrendered?"passed":"failed")}, result shown {ResultSeconds:0} s");
    }

    // Surrender vote timer (30 Alpha, 32 Bravo) appeared (seconds) or went away.
    public static void Timer(TeamSide timerSide,bool set,float seconds)
    {
        if(!Enemy(timerSide,out _))return;
        if(set)
        {
            if(!active||result!=null){active=true;side=timerSide;haveVotes=false;logged=false;result=null;}
            if(timerSide==side&&seconds>0&&seconds<=600)ends=Time.unscaledTime+seconds;
            if(!logged&&timerSide==side){logged=true;MelonLogger.Msg($"FREEDOM_ARROW_ENEMY_SURRENDER shown: {side} vote timer {seconds:0} s");}
        }
        else if(active&&timerSide==side&&result==null){active=false;haveVotes=false;}   // a result on screen keeps its 10 s
    }

    public static void Reset(){active=false;haveVotes=false;result=null;}

    public static void OnGUI()
    {
        if(!active)return;
        float left=ends-Time.unscaledTime;
        if(result!=null?Time.unscaledTime>resultUntil:left<-5f){active=false;haveVotes=false;result=null;return;}
        float k=Screen.height/1080f;
        int fs=Mathf.Max(11,Mathf.RoundToInt(18*k));
        if(box==null||styleSize!=fs)
        {
            styleSize=fs;
            var bg=new Texture2D(1,1);bg.SetPixel(0,0,new Color(0.07f,0.08f,0.09f,0.82f));bg.Apply();bg.hideFlags=HideFlags.HideAndDontSave;
            box=new GUIStyle(GUI.skin.box){normal={background=bg}};
            title=new GUIStyle(GUI.skin.label){fontSize=fs,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft,normal={textColor=new Color(1f,0.42f,0.32f)}};
            body=new GUIStyle(GUI.skin.label){fontSize=fs,alignment=TextAnchor.MiddleLeft,normal={textColor=Color.white}};
        }
        bool zh=HeliRangeCard.Chinese();
        string head=zh?"敌方正在投票投降":"ENEMY SURRENDER VOTE";
        string secs=Mathf.Max(0,Mathf.CeilToInt(left))+" s";
        string line=result is bool passed
            ?(zh?(passed?"投票通过：敌方投降":"投票未通过"):(passed?"Vote passed: enemy surrenders":"Vote failed"))
            :haveVotes
            ?(zh?$"同意 {accepted}/{required}   反对 {refused}   {secs}":$"Yes {accepted}/{required}   No {refused}   {secs}")
            :(zh?$"剩余 {secs}":$"{secs} left");
        float w=300*k,h=2*fs+30*k,pad=10*k;
        // Right edge, a third of the way down: clear of the native vote panel and the top score bar.
        var r=new Rect(Screen.width-w-24*k,Screen.height*0.30f,w,h);
        GUI.Box(r,GUIContent.none,box);
        GUI.Label(new Rect(r.x+pad,r.y+pad*0.6f,w-2*pad,fs+8*k),head,title);
        GUI.Label(new Rect(r.x+pad,r.y+pad*0.6f+fs+8*k,w-2*pad,fs+8*k),line,body);
        if(result==null&&haveVotes&&required>0)
        {
            float bw=w-2*pad,by=r.y+h-6*k;
            GUI.DrawTexture(new Rect(r.x+pad,by,bw,3*k),Texture2D.whiteTexture,ScaleMode.StretchToFill,false,0,new Color(1,1,1,0.25f),0,0);
            GUI.DrawTexture(new Rect(r.x+pad,by,bw*Mathf.Clamp01(accepted/(float)required),3*k),Texture2D.whiteTexture,ScaleMode.StretchToFill,false,0,new Color(1f,0.42f,0.32f),0,0);
        }
    }
}
