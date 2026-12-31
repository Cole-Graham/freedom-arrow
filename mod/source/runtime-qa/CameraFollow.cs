using HarmonyLib;
using MelonLoader;
namespace FreedomArrow;
// Option "Camera follows units" in the Freedom Arrow settings tab, on by default (Osama 30 Dec 2026, passed on by Virgil V562: "for the next live build, I want to reintroduce the camera following the units", "From the
// vanilla game", "But make it an option to turn on and off, it's on by default"). In the base game, zooming in with the wheel over a unit makes the camera follow that unit. Freedom Arrow took that out on 7 Nov 2026 (07bf5f9fb,
// e5dc7dc8f, Osama: "it should still zome it, just not lock on"). On: the game's own code runs, nothing of ours in it. Off: the wheel only zooms (conquest/CameraZoomLock.cs). A double-click follows a unit either way.
// The choice is kept in UserData/FreedomArrow/Options.cfg and works at once, also in a battle. No hook of its own except the settings row (TeamVoice.SettingsPage.BattleHud postfix).
static class CameraFollow
{
    static MelonPreferences_Entry<bool> entry;
    static System.Reflection.MethodInfo ext,toggle;static System.Reflection.FieldInfo ru;
    static MelonPreferences_Entry<bool> Entry
    {
        get
        {
            if(entry!=null)return entry;
            var cat=MelonPreferences.CreateCategory("FreedomArrow");cat.SetFilePath("UserData/FreedomArrow/Options.cfg");
            entry=cat.CreateEntry("CameraFollowsUnit",true,description:"Zooming in over a unit makes the camera follow it (vanilla). False: the wheel only zooms");
            entry.OnEntryValueChanged.Subscribe((was,now)=>
            {
                if(was==now)return;
                try{Conquest.Prototype.SetCameraFollow(now);}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_CAMERA_FOLLOW switch: "+e.Message);}
            });
            return entry;
        }
    }
    internal static bool On{get{try{return Entry.Value;}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_CAMERA_FOLLOW option unreadable, on: "+e.Message);return true;}}}

    public static void Install(HarmonyLib.Harmony h)
    {
        var page=AccessTools.TypeByName("TeamVoice.SettingsPage");
        ext=page==null?null:AccessTools.Method(page,"Ext");toggle=page==null?null:AccessTools.Method(page,"Toggle");
        ru=AccessTools.Field(AccessTools.TypeByName("TeamVoice.Lang"),"Ru");
        var hud=page==null?null:AccessTools.Method(page,"BattleHud");
        if(hud==null||ext==null||toggle==null)MelonLogger.Warning("FREEDOM_ARROW_CAMERA_FOLLOW TeamVoice.SettingsPage.BattleHud/Ext/Toggle not found: no settings row (Options.cfg still works)");
        else h.Patch(hud,postfix:new HarmonyMethod(typeof(CameraFollow),nameof(Row)));
        MelonLogger.Msg($"FREEDOM_ARROW_CAMERA_FOLLOW installed: settings row {(hud==null?"missing":"in TeamVoice.SettingsPage.BattleHud (postfix)")}, option {(On?"on":"off")}");
    }
    static void Row(object s,object content,object holder)
    {
        try
        {
            var key=(string)ext.Invoke(null,new object[]{"FreedomArrow","CameraFollowsUnit",true});
            const string en="Camera follows units",
                enDesc="Zooming in with the mouse wheel over a unit makes the camera follow it (the game's own behaviour). Off: the wheel only zooms. Double-clicking a unit follows it either way.";
            bool r=ru?.GetValue(null) is true,z=ZhOptions.Zh();
            toggle.Invoke(null,new object[]{s,content,holder,key,
                z?ZhOptions.Table[en]:r?"Камера следует за юнитом":en,
                z?ZhOptions.Table[enDesc]:r?"При приближении колесом мыши над юнитом камера следует за ним (как в игре). Выкл — колесо только приближает. Двойной щелчок по юниту всегда включает слежение.":enDesc});
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_CAMERA_FOLLOW settings row: "+(e.InnerException??e).Message);}
    }
}
