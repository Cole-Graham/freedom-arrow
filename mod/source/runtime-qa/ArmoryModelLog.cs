using System;using MelonLoader;using UnityEngine;using Il2CppBrokenArrow.DataBase.Models;
namespace FreedomArrow;
// One log line per unit card shown in the menu: how long its model held the game up (Osama 30 Dec 2026 21:12 "why does the M1a2T take so long to load?", Virgil V574, V582). A base-game model leaves no name in the
// log, so nobody could say which one a long frame belongs to. Dev builds only, menu only: SpottingCap.CardAfter (already there, runs when a card is filled) names the unit, Tick looks at the frame times of the
// next three seconds. No hook of its own.
static class ArmoryModelLog
{
    const float Seconds=3f,Slow=.05f;
    static string unit;static float until,longest;static int slow,frames;static bool broken;
    internal static void Shown(Units u)
    {
        if(broken||!Runtime.DevBuild||Runtime.InBattle||u==null)return;
        try{Write();unit=$"{u.Name} ({u.ModelFileName})";until=Time.realtimeSinceStartup+Seconds;longest=0;slow=frames=0;}
        catch(Exception e){Fail(e);}
    }
    internal static void Tick()
    {
        if(unit==null||broken)return;
        try{float d=Time.unscaledDeltaTime;frames++;if(d>longest)longest=d;if(d>Slow)slow++;if(Time.realtimeSinceStartup>=until)Write();}
        catch(Exception e){Fail(e);}
    }
    static void Write()
    {
        if(unit==null)return;
        MelonLogger.Msg($"FREEDOM_ARROW_ARMORY_MODEL {unit}: longest frame {longest*1000:0} ms, {slow} of {frames} frames over {Slow*1000:0} ms");unit=null;
    }
    static void Fail(Exception e){broken=true;unit=null;MelonLogger.Error("FREEDOM_ARROW_ARMORY_MODEL off for this session: "+e.Message);}
}
