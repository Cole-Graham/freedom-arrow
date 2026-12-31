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
// - HUD editors off for 1.0.0 (Lateralus 29 Dec 2026, thread Lateralus UI: "Can we just disable the button for 1.0.0 and fix it in a later patch";
//   what is wrong with them: docs/engine/hud-editor.md). While HudEditors is false:
//   HudQuick.Corner.Update and .Build are skipped = no HUD button top right in battle, so no menu and no editor behind it;
//   HudQuick.Hider.Apply is skipped = a panel hidden earlier in that menu (chat, minimap, ...) shows again, there would be no way back to it;
//   the settings rows "HUD button in battle" (HudQuick Enabled) and "Move HUD panels" are left out. "Reset all moved HUD panels" stays.
//   No player's setting or saved layout is changed: set HudEditors to true and all of it is back.
// - Score panel stays put (Lateralus 29 Dec 2026, same thread, "Yes"): FlatIncomeMod.Layout.Heal pulls a panel back when part of it is off the screen and saves
//   that shift for good. It checked the score panel every 2 s, also when nobody had moved it. Skipped for the score panel only, whatever HudEditors is.
// - A changed row is saved at once (Osama 31 Dec 2026: the follow camera needs "an option to turn on and off"; Virgil V653). FlatIncomeMod hides the Apply button on our tab, because its own rows
//   save at once, but the rows TeamVoice adds there (its own, HudQuick's, ours) wait for that button: Back threw the change away. SettingsPage.Pump runs every frame; the prefix looks at
//   the number of waiting changes and does nothing while it is 0. Else, on our tab and with the mouse button up (a slider is saved when it is let go), it calls TeamVoice's own ApplyPending.
//   On the game's own tabs nothing changes, their Apply button is there.
// Logs: one install line per part with the patched method, the first time each part acts, the first error (that part then stays out).
static class ThirdPartyOptions
{
    static readonly HashSet<string> Hidden=new(){"ArrowQueue.Mode","ArrowQueue.CreateOpen","HudQuick.EconomyBar"};
    const string TabName="Freedom Arrow";
    static readonly bool HudEditors=false;
    static bool hudBroken,hudSaid,rowSaid,shiftSaid;
    static bool rowsBroken,econBroken,scoreBroken,tabBroken,econSaid,scoreSaid,tabSaid;
    static int rowsSaid;
    static float nextReplayCheck=-1f;static bool replay,wasReplay;static System.Reflection.MethodInfo restore;

    public static void Install(HarmonyLib.Harmony h)
    {
        SaveAtOnce(h);
        Patch(h,"TeamVoice.SettingsPage","Ext",nameof(NoRow),"settings rows ArrowQueue Mode / CreateOpen, HudQuick EconomyBar not built");
        Patch(h,"HudQuick.Economy","Draw",nameof(NoEconomy),"economy bar not drawn");
        Patch(h,"FlatIncomeMod.CompactScorePanel","Update",nameof(NoCompactInReplay),"compact score panel off in replays");
        restore=AccessTools.Method(AccessTools.TypeByName("FlatIncomeMod.CompactScorePanel"),"Restore");
        Patch(h,"TeamVoice.SpeerTab","Rename",nameof(Rename),$"settings tab named '{TabName}'");
        EconomyOff();
        Patch(h,"FlatIncomeMod.Layout","Heal",nameof(NoScoreShift),"score panel no longer shifted by itself");
        if(HudEditors)return;
        Hidden.Add("HudQuick.Enabled");
        Patch(h,"HudQuick.Corner","Update",nameof(NoHudMenu),"HUD button in battle off (search)");
        Patch(h,"HudQuick.Corner","Build",nameof(NoHudMenu),"HUD button in battle off");
        Patch(h,"HudQuick.Hider","Apply",nameof(NoHudMenu),"panels hidden in the HUD menu show again");
        Patch(h,"FlatIncomeMod.SettingsTab","Build",nameof(NoEditorRow),"settings row 'Move HUD panels' left out",true);
    }
    static void Patch(HarmonyLib.Harmony h,string type,string method,string prefix,string what,bool post=false)
    {
        var t=AccessTools.TypeByName(type);var m=t==null?null:AccessTools.Method(t,method);
        if(m==null){MelonLogger.Warning($"FREEDOM_ARROW_THIRD_PARTY_OPTIONS {type}.{method} not found: {what} skipped");return;}
        var ours=new HarmonyMethod(typeof(ThirdPartyOptions),prefix){priority=Priority.First};   // First: before TeamVoice translates the rows
        if(post)h.Patch(m,postfix:ours);else h.Patch(m,prefix:ours);
        MelonLogger.Msg($"FREEDOM_ARROW_THIRD_PARTY_OPTIONS installed: {type}.{method} ({(post?"postfix":"prefix")}): {what}");
    }

    static Dictionary<string,object> waiting;static System.Reflection.FieldInfo ourTab,gameWaits;static System.Reflection.MethodInfo apply,button;static bool saveBroken,saveSaid;
    static void SaveAtOnce(HarmonyLib.Harmony h)
    {
        try   // reading _pending starts TeamVoice.SettingsPage earlier than before: a failure there costs only this part
        {
            var page=AccessTools.TypeByName("TeamVoice.SettingsPage");
            waiting=page==null?null:AccessTools.Field(page,"_pending")?.GetValue(null) as Dictionary<string,object>;ourTab=page==null?null:AccessTools.Field(page,"_inSpeer");apply=page==null?null:AccessTools.Method(page,"ApplyPending");
            gameWaits=page==null?null:AccessTools.Field(page,"_gameChanges");button=page==null?null:AccessTools.Method(page,"SetApplyButton");
            if(waiting==null||ourTab==null||apply==null||gameWaits==null||button==null){MelonLogger.Warning("FREEDOM_ARROW_THIRD_PARTY_OPTIONS TeamVoice.SettingsPage._pending/_inSpeer/ApplyPending/_gameChanges/SetApplyButton not found: changed rows on our tab still wait for Apply");return;}
            Patch(h,"TeamVoice.SettingsPage","Pump",nameof(SaveChanged),"a changed row on our tab is saved at once");
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_THIRD_PARTY_OPTIONS save at once not installed, changed rows on our tab still wait for Apply: "+(e.InnerException??e).Message);}
    }
    static void SaveChanged()
    {
        if(waiting.Count==0||saveBroken)return;
        try
        {
            if(ourTab.GetValue(null) is not true||UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed==true)return;
            var rows=string.Join(", ",waiting.Keys);apply.Invoke(null,null);button.Invoke(null,new[]{gameWaits.GetValue(null)});   // the Apply button of the game's tabs stays lit only for the game's own waiting changes
            if(!saveSaid){saveSaid=true;MelonLogger.Msg($"FREEDOM_ARROW_THIRD_PARTY_OPTIONS saved at once: {rows}");}
        }
        catch(Exception e){saveBroken=true;MelonLogger.Error("FREEDOM_ARROW_THIRD_PARTY_OPTIONS save at once: "+(e.InnerException??e).Message);}
    }

    static bool NoScoreShift(string __0)   // __0 = the panel's path; false = skip
    {
        if(__0==null||!__0.EndsWith("/War Goals",StringComparison.Ordinal))return true;
        if(!shiftSaid){shiftSaid=true;MelonLogger.Msg("FREEDOM_ARROW_THIRD_PARTY_OPTIONS score panel left where it is (automatic shift skipped)");}
        return false;
    }
    static bool NoHudMenu()
    {
        if(!hudSaid){hudSaid=true;MelonLogger.Msg("FREEDOM_ARROW_THIRD_PARTY_OPTIONS HUD menu and its button skipped");}
        return false;
    }
    static void NoEditorRow()
    {
        if(hudBroken)return;
        try
        {
            if(AccessTools.Field(AccessTools.TypeByName("FlatIncomeMod.SettingsTab"),"_opts")?.GetValue(null) is not System.Collections.IList rows)throw new MissingFieldException("SettingsTab._opts");
            for(int i=rows.Count-1;i>=0;i--)
            {
                if(rows[i] is not object row||AccessTools.Field(row.GetType(),"Label")?.GetValue(row) as string!="Move HUD panels")continue;
                rows.RemoveAt(i);
                if(!rowSaid){rowSaid=true;MelonLogger.Msg("FREEDOM_ARROW_THIRD_PARTY_OPTIONS settings row 'Move HUD panels' left out");}
            }
        }
        catch(Exception e){hudBroken=true;MelonLogger.Error("FREEDOM_ARROW_THIRD_PARTY_OPTIONS HUD editor row stays: "+e.Message);}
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
