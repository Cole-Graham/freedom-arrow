using HarmonyLib;
using MelonLoader;
namespace FreedomArrow;
// Option "Zone sounds" in the Freedom Arrow settings tab (Lateralus 29 Dec 2026; the sounds: conquest/ZoneSounds.cs). On by default. Off = the game's own zone sounds.
// The row is made as FireMissionHotkey makes its row: TeamVoice.SettingsPage.BattleHud postfix. Logs: one install line, the first error.
static class ZoneSoundOption
{
    static MelonPreferences_Entry<bool> on;
    static System.Reflection.MethodInfo ext,toggle;static System.Reflection.FieldInfo ru;
    public static bool On=>on?.Value??true;
    public static void Install(HarmonyLib.Harmony h)
    {
        var cat=MelonPreferences.CreateCategory("FreedomArrow");
        cat.SetFilePath("UserData/FreedomArrow/Options.cfg");
        on=cat.CreateEntry("ZoneSounds",true,description:"Freedom Arrow's sounds for captured zones and own zones under attack. False: the game's own zone sounds");
        var page=AccessTools.TypeByName("TeamVoice.SettingsPage");
        ext=page==null?null:AccessTools.Method(page,"Ext");toggle=page==null?null:AccessTools.Method(page,"Toggle");
        ru=AccessTools.Field(AccessTools.TypeByName("TeamVoice.Lang"),"Ru");
        var hud=page==null?null:AccessTools.Method(page,"BattleHud");
        if(hud==null||ext==null||toggle==null){MelonLogger.Warning("FREEDOM_ARROW_ZONE_SOUNDS TeamVoice.SettingsPage.BattleHud/Ext/Toggle not found: no settings row (Options.cfg still works)");return;}
        h.Patch(hud,postfix:new HarmonyMethod(typeof(ZoneSoundOption),nameof(Row)));
        MelonLogger.Msg($"FREEDOM_ARROW_ZONE_SOUNDS installed: TeamVoice.SettingsPage.BattleHud (postfix): settings row; zone sounds {(On?"on":"off")}");
    }
    static void Row(object s,object content,object holder)
    {
        try
        {
            var key=(string)ext.Invoke(null,new object[]{"FreedomArrow","ZoneSounds",true});
            const string en="Zone sounds",
                enDesc="Sounds when a zone is captured and when one of your team's zones is under attack. They follow the voice commands volume. Off: the game's own zone sounds.";
            bool r=ru?.GetValue(null) is true,z=ZhOptions.Zh();
            toggle.Invoke(null,new object[]{s,content,holder,key,
                z?ZhOptions.Table[en]:r?"Звуки зон":en,
                z?ZhOptions.Table[enDesc]:r?"Звуки при захвате зоны и при атаке на зону вашей команды. Громкость — как у голосовых команд. Выкл — обычные звуки игры.":enDesc});
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_ZONE_SOUNDS settings row: "+(e.InnerException??e).Message);}
    }
}
