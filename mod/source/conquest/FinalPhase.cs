using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.AudioSystem.FmodBridge;

namespace FreedomArrow.Conquest;
// Music for the last part of a match (Lateralus 31 Dec 2026, thread Lateralus4: "when the game gets near the end or one team gets close to 300 points, the music
// doesn't really change"; his songs per pack for likely won / likely lost / close game: tools/music-player/FinalSongs.cs).
// - It starts when a team has 80 % of the score limit (240 of 300) or 5 minutes are left, and stays on until the match ends.
// - Winning or Losing: the leader has more than MajorVictoryMarginPercent (30) % more points than the other team, the rule of a Major victory on the result screen
//   (Lateralus, same day: "These should be a percentage lead instead of nominal value"), seen from this player's team. Everything else, and an observer: Close.
//   A change counts after 60 s, so the song does not jump back and forth.
// - Music packs: FA Music (Models & music) plays the song, through Player.SetFinal by reflection. An older FA Music has no SetFinal: nothing changes there.
// - Game music: the game's own tracks have an ending, started by the FMOD parameter EndPhase (1-3), which ConquestMode.OnTimerTick sends 60 s before a phase
//   ends. Our continuous clock skips that code (ConquestTimerBefore), so it is sent from here: 3, the last phase.
// No hook. Logs: FREEDOM_ARROW_FINAL_PHASE at each change; the first error turns it off for the session.
sealed class FinalRule
{
    const double StartShare=0.8;const int StartSeconds=300,Hold=60;
    string shown="",want="";int since;
    // points of the own and the other team, score limit (0 = time only), seconds left, lead in percent; returns "" before the final phase
    public string Next(int own,int other,int limit,int left,int percent,bool observer)
    {
        if(shown==""&&left>StartSeconds&&!(limit>0&&Math.Max(own,other)>=limit*StartShare))return "";
        bool Leads(int a,int b)=>a*100>b*(100+percent);
        string s=observer?"Close":Leads(own,other)?"Winning":Leads(other,own)?"Losing":"Close";
        if(shown=="")return shown=want=s;
        if(s!=want){want=s;since=left;}
        if(want!=shown&&since-left>=Hold)shown=want;
        return shown;
    }
}
public sealed partial class Prototype
{
    static FinalRule finalRule=new();static object finalLedger;static string finalShown="";static float finalNext,finalOver;static bool finalOff,finalBound;static Action<string> finalMusic;
    static void FinalPhaseFrame()
    {
        if(finalOff||Time.unscaledTime<finalNext)return;finalNext=Time.unscaledTime+1;
        try
        {
            if(ledger==null||view==null||!Guarded(view.Service)||finalLedger!=null&&!ReferenceEquals(finalLedger,ledger)){FinalReset();return;}
            if(ledger.Finished){if(finalOver==0)finalOver=Time.unscaledTime+5;else if(Time.unscaledTime>finalOver)FinalReset();return;}   // the victory or defeat song plays by then
            finalOver=0;if(ScoreNow() is not { } s)return;
            string team=MyTeam();bool observer=team==""&&view.Service._isOnline,bravo=team=="B"||team==""&&view.Panel is { } panel&&LocalIsBravo(panel);
            finalLedger=ledger;string now=finalRule.Next(bravo?s.bravo:s.alpha,bravo?s.alpha:s.bravo,s.limit,s.left,config.MajorVictoryMarginPercent,observer);
            if(now==finalShown)return;
            MelonLogger.Msg($"FREEDOM_ARROW_FINAL_PHASE {now}: {(observer?"observer":bravo?"Bravo":"Alpha")}, Alpha {s.alpha} : {s.bravo} Bravo, limit {s.limit}, {s.left} s left");
            if(finalShown=="")BAFmod.Core?.SetGlobalProperty("EndPhase",3f);
            finalShown=now;SendFinal(now);
        }
        catch(Exception e){finalOff=true;MelonLogger.Error("FREEDOM_ARROW_FINAL_PHASE_FAILED: off for this session. "+e.Message);}
    }
    static void FinalReset()
    {
        if(finalLedger==null)return;finalLedger=null;finalRule=new();finalOver=0;if(finalShown=="")return;
        finalShown="";SendFinal("");BAFmod.Core?.SetGlobalProperty("EndPhase",0f);MelonLogger.Msg("FREEDOM_ARROW_FINAL_PHASE over");
    }
    static void SendFinal(string state)
    {
        if(!finalBound)
        {
            finalBound=true;var m=AccessTools.TypeByName("FAMusic.Player")?.GetMethod("SetFinal");
            if(m!=null)finalMusic=(Action<string>)Delegate.CreateDelegate(typeof(Action<string>),m);
            else MelonLogger.Msg("FREEDOM_ARROW_FINAL_PHASE: this FA Music has no songs for the final phase");
        }
        finalMusic?.Invoke(state);
    }
}
