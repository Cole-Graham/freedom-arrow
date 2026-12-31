using System;using MelonLoader;using UnityEngine;using Il2CppBrokenArrow.Client.Ecs.Animations;using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal;using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace FreedomArrow;
// Euro units stand still in the Armory (Osama 30 Dec 2026 21:50 "turn off the animations for euro in the Armory? Keep the battle animations", Virgil V589, V591). Our own models stand still by their files; this is for
// the Euro cards that show a base-game model: the game's idle list of the copy on the stage is emptied. Dev builds only, no hook. Only while the Armory's own stage (ArsenalUnitPreview) is on and shows a Euro
// unit: a lobby, the main menu and a match have no such stage, and a match uses another list. The list is written by the game's own setter, which tells the garbage collector (store, then the dirty mark).
static class EuroStill
{
    const int Euro=5;static ArsenalUnitPreview stage;static bool broken;static int unit,acts;static float next,since,nextStage;
    internal static void Tick()
    {
        if(broken||!Runtime.DevBuild||Runtime.InBattle)return;float now=Time.realtimeSinceStartup;if(now<next)return;next=now+.25f;
        try
        {
            if(stage==null){if(now<nextStage)return;nextStage=now+2f;stage=UnityEngine.Object.FindObjectOfType<ArsenalUnitPreview>();}   // a search through the whole scene: not more often than every 2 s
            var u=stage!=null&&stage.isActiveAndEnabled?stage.DisplayedUnit:null;if(u==null||u.CountryId!=Euro){unit=0;return;}
            if(u.Id!=unit){unit=u.Id;since=now;}
            if(now-since<ModelWait)next=0;   // a new card: every frame, so that the turret stops on its centre
            var models=stage._spawnedModel;if(models==null)return;
            foreach(var e in models)if(e.Value?.PrefabRootScript is {} m&&m!=null)foreach(var h in m.GetComponentsInChildren<AnimationHub>(true))      // only the model on the stage, no search through the scene
            {
                if(h.State!=AnimatorHubState.Demo||h.DemoState==null||h.DemoState.Length==0)continue;
                int n=h.DemoState.Length;h.DemoState=new Il2CppReferenceArray<IAnimationBehaviour>(0);if(++acts<=40)MelonLogger.Msg($"FREEDOM_ARROW_EURO_STILL {u.Name}: {h.name}: {n} idle movement(s) off, {now-since:0.00} s after the card");
            }
        }
        catch(Exception e){broken=true;MelonLogger.Error("FREEDOM_ARROW_EURO_STILL off for this session: "+e.Message);}
    }
    const float ModelWait=2f;   // a model can take over a second to load the first time
}
