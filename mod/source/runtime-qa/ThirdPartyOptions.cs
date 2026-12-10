using HarmonyLib;
using MelonLoader;
namespace FreedomArrow;
// The settings tab of the shipped ActualArrow mods (FlatIncomeMod builds it, TeamVoice adds rows), cut down to what fits Freedom Arrow
// (Lateralus 10 Dec 2026, thread Lateralus UI: "Remove the obsolete options", "The economy bar is useless, just remove it from our mod
// entirely", "The compact score panel ... in replays it doesn't reposition correctly", "rename 'Mods' to 'Freedom Arrow'").
// All four are prefixes on the ActualArrow DLLs' own managed methods; the DLLs are not changed.
// - Rows: TeamVoice.SettingsPage.Ext(cat, id, def) returns the row key; null makes Choice/Toggle/NewRow build no row. Removed:
//   ArrowQueue Mode ("Search format": mod lobbies have no search since 22 Nov, the hub refuses non-ranked searches) and ArrowQueue CreateOpen
//   ("Own lobby open to the search": FA lists every lobby itself, ModLobbyNoGroup), HudQuick EconomyBar (the bar is removed, below).
// - Economy bar: HudQuick.Economy.Draw (its only builder, called from its game-update postfix) is skipped, and HudQuick's EconomyBar setting is
//   kept off (Economy also shifts the unit cards when the setting is on).
// - Compact score panel: FlatIncomeMod.CompactScorePanel.Update is skipped in replays (NetworkRoomService.IsReplay), so the game's own panel
//   stays (FlatIncomeMod's own Restore() is called once when a replay is recognised, in case it applied in the first second). It places itself from the "top right buttons" it finds on screen (small Selectables in the top 10% of the screen), and a replay's
//   controls change that set. In a live match it runs as before.
// - Tab name: TeamVoice.SpeerTab.Rename(name) names the merged tab ("Mods" / "Моды"); it gets "Freedom Arrow".
// Logs: one install line per part with the patched method, the first time each part acts, the first error (that part then stays out).
static class ThirdPartyOptions
{
    static readonly HashSet<string> Hidden=new(){"ArrowQueue.Mode","ArrowQueue.CreateOpen","HudQuick.EconomyBar"};
    const string TabName="Freedom Arrow";
    static bool rowsBroken,econBroken,scoreBroken,tabBroken,econSaid,scoreSaid,tabSaid;
    static int rowsSaid;
    static float nextReplayCheck=-1f;static bool replay,wasReplay;static System.Reflection.MethodInfo restore;

    public static void Install(HarmonyLib.Harmony h)
    {
        Patch(h,"TeamVoice.SettingsPage","Ext",nameof(NoRow),"settings rows ArrowQueue Mode / CreateOpen, HudQuick EconomyBar not built");
        Patch(h,"HudQuick.Economy","Draw",nameof(NoEconomy),"economy bar not drawn");
        Patch(h,"FlatIncomeMod.CompactScorePanel","Update",nameof(NoCompactInReplay),"compact score panel off in replays");
        restore=AccessTools.Method(AccessTools.TypeByName("FlatIncomeMod.CompactScorePanel"),"Restore");
        Patch(h,"TeamVoice.SpeerTab","Rename",nameof(Rename),$"settings tab named '{TabName}'");
        EconomyOff();
    }
    static void Patch(HarmonyLib.Harmony h,string type,string method,string prefix,string what)
    {
        var t=AccessTools.TypeByName(type);var m=t==null?null:AccessTools.Method(t,method);
        if(m==null){MelonLogger.Warning($"FREEDOM_ARROW_THIRD_PARTY_OPTIONS {type}.{method} not found: {what} skipped");return;}
        h.Patch(m,prefix:new HarmonyMethod(typeof(ThirdPartyOptions),prefix));
        MelonLogger.Msg($"FREEDOM_ARROW_THIRD_PARTY_OPTIONS installed: {type}.{method} (prefix): {what}");
    }

    static bool NoRow(string cat,string id,ref string __result)
    {
        if(rowsBroken)return true;
        try
        {
            if(!Hidden.Contains(cat+"."+id))return true;
            __result=null;
            if(rowsSaid++<Hidden.Count)MelonLogger.Msg($"FREEDOM_ARROW_THIRD_PARTY_OPTIONS settings row {cat}.{id} left out");
            return false;
        }
        catch(Exception e){rowsBroken=true;MelonLogger.Error("FREEDOM_ARROW_THIRD_PARTY_OPTIONS rows: "+e.Message);return true;}
    }

    static void EconomyOff()
    {
        try
        {
            var e=MelonPreferences.GetEntry<bool>("HudQuick","EconomyBar");
            if(e==null||!e.Value)return;
            e.Value=false;MelonPreferences.Save();
            MelonLogger.Msg("FREEDOM_ARROW_THIRD_PARTY_OPTIONS HudQuick EconomyBar switched off");
        }
        catch(Exception x){MelonLogger.Warning("FREEDOM_ARROW_THIRD_PARTY_OPTIONS EconomyBar setting: "+x.Message);}
    }
    static bool NoEconomy()
    {
        if(econBroken)return true;
        try
        {
            if(!econSaid){econSaid=true;EconomyOff();MelonLogger.Msg("FREEDOM_ARROW_THIRD_PARTY_OPTIONS economy bar skipped (first battle frame)");}
            return false;
        }
        catch(Exception e){econBroken=true;MelonLogger.Error("FREEDOM_ARROW_THIRD_PARTY_OPTIONS economy: "+e.Message);return true;}
    }

    static bool NoCompactInReplay()
    {
        if(scoreBroken)return true;
        try
        {
            if(UnityEngine.Time.unscaledTime>=nextReplayCheck)
            {
                nextReplayCheck=UnityEngine.Time.unscaledTime+1f;
                GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm,false);
                replay=gm?._networkRoomService?.IsReplay??false;
            }
            if(!replay){wasReplay=false;return true;}
            if(!wasReplay){wasReplay=true;restore?.Invoke(null,null);}   // undo a compact layout applied before the replay was recognised
            if(!scoreSaid){scoreSaid=true;MelonLogger.Msg("FREEDOM_ARROW_THIRD_PARTY_OPTIONS replay: compact score panel left off, the game's score panel stays");}
            return false;
        }
        catch(Exception e){scoreBroken=true;MelonLogger.Error("FREEDOM_ARROW_THIRD_PARTY_OPTIONS compact score: "+e.Message);return true;}
    }

    static void Rename(ref string name)
    {
        if(tabBroken)return;
        try
        {
            if(name==TabName)return;
            if(!tabSaid){tabSaid=true;MelonLogger.Msg($"FREEDOM_ARROW_THIRD_PARTY_OPTIONS settings tab '{name}' named '{TabName}'");}
            name=TabName;
        }
        catch(Exception e){tabBroken=true;MelonLogger.Error("FREEDOM_ARROW_THIRD_PARTY_OPTIONS tab name: "+e.Message);}
    }
}
