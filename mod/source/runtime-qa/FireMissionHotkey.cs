using HarmonyLib;
using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.Input.Systems;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppBrokenArrow.Client.Ecs.UI.Orders;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
namespace FreedomArrow;
// Option "Fire mission key changes ammo" in the Freedom Arrow settings tab (Lateralus 10 Dec 2026, thread Lateralus2: "disables the behavior of
// the fire mission hotkey changing the ammo type when pressed multiple times. The vanilla behavior should be the default").
// Game code (build 27085931): HotKeysInputSystem.HandleHotKeysForSelectedUnits (0x4561F0), on the OrderFireMission key with the fire mission panel
// already open (FireMissionUI.IsActive), picks the next ammo with HasAmmo and calls FireMissionUI.SetAmmunitionType (call at 0x456F54). With the
// panel closed it opens it instead: HotKeysInputSystem.SetFireMission -> ValidOrdersSystem.FireMissionTurnOn (0x4CEDC0), which loads the saved or
// default settings through SetAmmunitionType too. The 0x456F54 call is the only other SetAmmunitionType call inside the hotkey method.
// With the option off, SetAmmunitionType is skipped only when it runs inside the hotkey method and not inside FireMissionTurnOn. Ammo buttons
// on the panel are not affected.
// Hooks: HotKeysInputSystem.HandleHotKeysForSelectedUnits prefix+postfix (once per frame, sets a flag), ValidOrdersSystem.FireMissionTurnOn
// prefix+postfix (depth counter), FireMissionUI.SetAmmunitionType prefix. None run per unit. TeamVoice.SettingsPage.BattleHud postfix adds the row.
// Logs: one install line per hook, the first 3 skipped presses, the first error (the option then stops acting and the game runs as vanilla).
static class FireMissionHotkey
{
    static MelonPreferences_Entry<bool> cycle;
    static bool inHotkeys,broken;static int turnOnDepth,said,hotFrame=-1;
    static System.Reflection.MethodInfo ext,toggle;static System.Reflection.FieldInfo ru;

    public static void Install(HarmonyLib.Harmony h)
    {
        var cat=MelonPreferences.CreateCategory("FreedomArrow");
        cat.SetFilePath("UserData/FreedomArrow/Options.cfg");
        cycle=cat.CreateEntry("FireMissionKeyCyclesAmmo",true,description:"Pressing the fire mission key again while the fire mission panel is open picks the next ammo (vanilla). False: the key only opens the panel");
        Patch(h,AccessTools.Method(typeof(HotKeysInputSystem),"HandleHotKeysForSelectedUnits"),nameof(HotkeysIn),nameof(HotkeysOut));
        Patch(h,AccessTools.Method(typeof(ValidOrdersSystem),"FireMissionTurnOn"),nameof(TurnOnIn),nameof(TurnOnOut));
        Patch(h,AccessTools.Method(typeof(FireMissionUI),"SetAmmunitionType"),nameof(KeepAmmo),null);
        var page=AccessTools.TypeByName("TeamVoice.SettingsPage");
        ext=page==null?null:AccessTools.Method(page,"Ext");toggle=page==null?null:AccessTools.Method(page,"Toggle");
        ru=AccessTools.Field(AccessTools.TypeByName("TeamVoice.Lang"),"Ru");
        var hud=page==null?null:AccessTools.Method(page,"BattleHud");
        if(hud==null||ext==null||toggle==null)MelonLogger.Warning("FREEDOM_ARROW_FIRE_MISSION_KEY TeamVoice.SettingsPage.BattleHud/Ext/Toggle not found: no settings row (Options.cfg still works)");
        else{h.Patch(hud,postfix:new HarmonyMethod(typeof(FireMissionHotkey),nameof(Row)));MelonLogger.Msg("FREEDOM_ARROW_FIRE_MISSION_KEY installed: TeamVoice.SettingsPage.BattleHud (postfix): settings row");}
        MelonLogger.Msg($"FREEDOM_ARROW_FIRE_MISSION_KEY key cycles ammo: {cycle.Value}");
    }
    static void Patch(HarmonyLib.Harmony h,System.Reflection.MethodBase m,string pre,string post)
    {
        if(m==null)throw new MissingMethodException("fire mission key hook target");
        h.Patch(m,prefix:new HarmonyMethod(typeof(FireMissionHotkey),pre),postfix:post==null?null:new HarmonyMethod(typeof(FireMissionHotkey),post));
        MelonLogger.Msg($"FREEDOM_ARROW_FIRE_MISSION_KEY installed: {m.DeclaringType?.Name}.{m.Name} ({(post==null?"prefix":"prefix+postfix")})");
    }

    static void HotkeysIn(){inHotkeys=true;turnOnDepth=0;hotFrame=UnityEngine.Time.frameCount;}
    static void HotkeysOut(){inHotkeys=false;}
    static void TurnOnIn(){turnOnDepth++;}
    static void TurnOnOut(){if(turnOnDepth>0)turnOnDepth--;}

    static bool KeepAmmo(FireMissionAmmoEnum ammo)
    {
        if(broken||!inHotkeys||turnOnDepth>0||hotFrame!=UnityEngine.Time.frameCount)return true;   // only the direct call from the hotkey method, this frame
        try
        {
            if(cycle.Value)return true;
            if(said++<3)MelonLogger.Msg($"FREEDOM_ARROW_FIRE_MISSION_KEY key pressed with the panel open: ammo kept (would have changed to {ammo})");
            return false;
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_FIRE_MISSION_KEY: "+e.Message+" (option off, vanilla key)");return true;}
    }

    static void Row(object s,object content,object holder)
    {
        try
        {
            var key=(string)ext.Invoke(null,new object[]{"FreedomArrow","FireMissionKeyCyclesAmmo",true});
            const string en="Fire mission key changes ammo",
                enDesc="With the fire mission panel open, pressing the fire mission key again picks the next ammo type (the game's own behaviour). Off: the key only opens the panel; change the ammo with the panel's buttons.";
            bool r=ru?.GetValue(null) is true,z=ZhOptions.Zh();
            toggle.Invoke(null,new object[]{s,content,holder,key,
                z?ZhOptions.Table[en]:r?"Клавиша огневой задачи меняет снаряд":en,
                z?ZhOptions.Table[enDesc]:r?"Если панель огневой задачи открыта, повторное нажатие клавиши выбирает следующий тип снаряда (как в игре). Выкл — клавиша только открывает панель, снаряд меняется кнопками на панели.":enDesc});
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_FIRE_MISSION_KEY settings row: "+(e.InnerException??e).Message);}
    }
}
