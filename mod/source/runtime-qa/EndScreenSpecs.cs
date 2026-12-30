using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.BattleEnd.Tabs.Scores;
using MelonLoader;
namespace FreedomArrow;
// Osama 29 Dec 2026 16:27 (Virgil V339, end screen of an online match on 1.0.0): "and there's spec wip pregression? can we get rid of that". Under LEVEL PROGRESSION the game shows a flag, the specializations, their bars
// and locks. In the mod no experience is gained, and specializations without a progress picture show the game's "WIP" stand-in. The game can leave the block out by itself: LevelProgressionScript.Init has the argument
// hideSpecsProgression (it hides _nationAndSpecsContainer and skips loading and moving the bars). This prefix sets it. Rank, level bar and awards stay. Runs only when the screen after a match opens, never in battle.
static class EndScreenSpecs
{
    static bool off;static int said;
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(LevelProgressionScript),nameof(LevelProgressionScript.Init))??throw new MissingMethodException("LevelProgressionScript.Init"),prefix:new HarmonyMethod(typeof(EndScreenSpecs),nameof(Before)));
        MelonLogger.Msg("FREEDOM_ARROW_END_SPECS installed: LevelProgressionScript.Init (prefix), no nation and specialization progress after a match");
    }
    static void Before(ref bool hideSpecsProgression)
    {
        if(off)return;
        try{bool was=hideSpecsProgression;hideSpecsProgression=true;if(said++<3)MelonLogger.Msg($"FREEDOM_ARROW_END_SPECS hidden (the game's own value was {was})");}
        catch(Exception e){off=true;MelonLogger.Error("FREEDOM_ARROW_END_SPECS_FAILED: off, the game shows the block. "+e.Message);}
    }
}
