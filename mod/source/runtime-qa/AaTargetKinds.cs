using System.Collections;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppDefaultEcs;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// AIR DEFENCE TARGETS panel: SEAD, AIR, BALLISTIC, CRUISE (Lateralus 28 Dec 2026, thread 1577130538488176651: "Our mod does not have interceptable MLRS rockets, and
// I want seperate buttons for Ballistic and Cruise missiles"). The panel is ActualArrow's (FlatIncomeMod.TargetFilter) and had SEAD, AIR, BM/CM, MLRS.
// - No MLRS round in our data can be targeted (Ammunitions.CanBeTargeted), so that button did nothing. Its place and its bit in the block mask (8) are for cruise missiles
//   now; BM/CM (4) keeps the ballistic ones.
// - Which is which: the game's own kinds, UnitType.BallisticMissile (TrajectoryType 300) and CruiseMissile (200). SEAD missiles have their own button and go first.
//   Two groups the game has as cruise stand under BALLISTIC ("Yes move all of them and the sy-400 to ballistic"): those that fly at the high level (Kinzhal, ARRW, MAKO,
//   YJ-21: LoftHeight % 10 >= 5, the game's own rule in MakeShellTargetable, so a new one follows by itself) and the SY-400 rockets. Only the button; flight and
//   interception are as before.
// - How: TargetFilter sorts all targets into sets each frame it needs them (RefreshKinds). A postfix takes the cruise missiles out of its ballistic + cruise set and puts
//   them in the place of the guided rockets. Its own lock removal and our range rule (TargetRestrict.cs) read those sets, so both follow.
// - A postfix on Build (once, when the panel is first made) sets the names and the picture of the last button (icons/FA_ADTarget_CRUISE*.png, tools: work/aa-buttons-1228).
// No game method is hooked. Logs: install line, buttons line, the first 12 cruise missiles with their button, first error (then the sets are ActualArrow's again).
static class AaTargetKinds
{
    static readonly string[] States={"","_Hover","_Click","_On","_On_Hover","_On_Click"};
    const string Key="FA_CRUISE";
    static HashSet<long> both,cruise,rockets;static Type filter;static bool off,readOff;static int logs;
    static readonly Dictionary<long,bool> ballistic=new();static readonly List<(Entity e,long key)> found=new();static Action<UnitType,List<(Entity e,long key)>> query;   // cruise missiles seen: does it stand under BALLISTIC
    // from TargetRestrict.Install, with the type it has found
    internal static void Install(Type t)
    {
        const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Static;filter=t;
        both=t.GetField("_ballCruise",F)?.GetValue(null) as HashSet<long>;cruise=t.GetField("_cruise",F)?.GetValue(null) as HashSet<long>;rockets=t.GetField("_rockets",F)?.GetValue(null) as HashSet<long>;
        var kinds=t.GetMethod("RefreshKinds",F);var build=t.GetMethod("Build",F);
        if(both==null||cruise==null||rockets==null||kinds==null||build==null||t.GetField("_btns",F)==null){MelonLogger.Warning("FREEDOM_ARROW_AA_TARGETS off: FlatIncomeMod TargetFilter changed; the panel keeps BM/CM and MLRS");return;}
        query=t.Assembly.GetType("FlatIncomeMod.Game",false)?.GetMethod("Query",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static)?.CreateDelegate<Action<UnitType,List<(Entity e,long key)>>>()??throw new MissingMethodException("FlatIncomeMod.Game.Query");
        var h=Melon<Runtime>.Instance.HarmonyInstance;
        h.Patch(kinds,postfix:new HarmonyMethod(typeof(AaTargetKinds),nameof(Sorted)));h.Patch(build,postfix:new HarmonyMethod(typeof(AaTargetKinds),nameof(Buttons)));
        MelonLogger.Msg("FREEDOM_ARROW_AA_TARGETS installed: FlatIncomeMod.TargetFilter.RefreshKinds and Build (that mod's own methods); no game hook");
        Buttons();   // the panel may be there already
    }
    // RefreshKinds leaves early when it has run in this frame: doing this again changes nothing
    static void Sorted()
    {
        if(off)return;
        try
        {
            rockets.Clear();
            foreach(long k in cruise){if(!ballistic.ContainsKey(k)){Read();break;}}
            foreach(long k in cruise)if(ballistic.TryGetValue(k,out bool high)&&high)both.Add(k);else{both.Remove(k);rockets.Add(k);}
        }
        catch(Exception e){off=true;MelonLogger.Error("FREEDOM_ARROW_AA_TARGETS_FAILED: the BALLISTIC button is for both kinds again. "+e);}
    }
    // the round of each cruise missile not seen before; once for a missile
    static void Read()
    {
        if(readOff)return;
        try
        {
            if(ballistic.Count>4096)ballistic.Clear();
            query(UnitType.CruiseMissile,found);
            foreach(var (e,k) in found)
            {
                if(ballistic.ContainsKey(k)||!e.IsAlive)continue;
                var ammo=e.Has<WarheadComponent>()?NativeEcs.Read<WarheadComponent>(e).AmmunitionInfo:null;
                bool high=ballistic[k]=ammo!=null&&(ammo.LoftHeight%10>=5||ammo.Name?.Contains("SY-400")==true);
                if(logs++<12)MelonLogger.Msg($"FREEDOM_ARROW_AA_TARGETS missile {ammo?.HUDName??"?"} ({ammo?.Id??0}): {(high?"BALLISTIC":"CRUISE")}");
            }
        }
        catch(Exception e){readOff=true;MelonLogger.Error("FREEDOM_ARROW_AA_TARGETS_FAILED: high-flying cruise missiles and the SY-400 stand under CRUISE. "+e);}
    }
    static void Buttons()
    {
        try
        {
            const BindingFlags S=BindingFlags.NonPublic|BindingFlags.Static,I=BindingFlags.Public|BindingFlags.Instance;
            if(filter.GetField("_btns",S)!.GetValue(null) is not IList list||list.Count==0)return;
            foreach(var b in list)
            {
                var type=b.GetType();var key=type.GetField("Key",I)!;var name=type.GetField("Name",I)!;var label=type.GetField("Label",I)!.GetValue(b) as TextMeshProUGUI;
                switch(key.GetValue(b) as string)
                {
                    case "BMCM":name.SetValue(b,"BALLISTIC");Name(label,"BALLISTIC");break;
                    case "MLRS":Pictures();key.SetValue(b,Key);name.SetValue(b,"CRUISE");Name(label,"CRUISE");break;
                }
            }
            MelonLogger.Msg("FREEDOM_ARROW_AA_TARGETS buttons: SEAD, AIR, BALLISTIC, CRUISE");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_AA_TARGETS_FAILED: the buttons keep ActualArrow's names. "+e);}
    }
    // "BALLISTIC" is as wide as the 62 units of its place: the text box is wider, centred on the same spot, and never breaks into two lines
    static void Name(TextMeshProUGUI label,string text)
    {
        if(label==null)return;
        label.text=text;label.enableWordWrapping=false;label.overflowMode=TextOverflowModes.Overflow;var r=label.rectTransform;r.sizeDelta=new Vector2(80,r.sizeDelta.y);
    }
    // TargetFilter.Paint takes "ADTarget_<key><state>.png" from FlatIncomeMod.Game's picture store, so ours go in there
    static void Pictures()
    {
        var store=filter.Assembly.GetType("FlatIncomeMod.Game",true)!.GetField("_tex",BindingFlags.NonPublic|BindingFlags.Static)?.GetValue(null) as Dictionary<string,Texture2D>??throw new MissingFieldException("FlatIncomeMod.Game._tex");
        foreach(var s in States)store[$"ADTarget_{Key}{s}.png"]=LauncherClassCard.Load($"FA_ADTarget_CRUISE{s}.png").texture;
    }
}
