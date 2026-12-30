using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Tooltip;
using Il2CppInterop.Runtime;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
namespace FreedomArrow;
// Proof for TipText.cs (Virgil V519, 30 Dec 2026), dev builds only and off: an empty file UserData/FreedomArrow/diagnostics/tip-test starts it once, 10 s after the menu, no battle
// needed. 300 tooltips get new texts all the time while the game's collector is driven on, 60 s with the old write (tip.Data = d) and 60 s with TipText.Put. A text the collector
// freed under its tooltip is counted, not used, so the old write shows its fault without a crash. Expected: old above 0, new 0.
// Before that, the guard: TipText.ProveGuard. Expected: PROVEN, and two "dead ... caught" lines.
static class TipTest
{
    const int Tips=300,PerFrame=15;const float Seconds=60f;
    static readonly List<UiTooltip> tips=new();static GameObject root;static float startAt=-1,modeAt;static int mode=-1,next,frame,writes;static readonly int[] dead=new int[2];
    public static void Scene(string name)
    {
        if(name!="Hangar_Scene"||mode>=0||!Runtime.DevBuild)return;
        try{var f=Path.Combine(MelonEnvironment.UserDataDirectory,"FreedomArrow","diagnostics","tip-test");if(!File.Exists(f))return;File.Delete(f);startAt=Time.unscaledTime+10f;MelonLogger.Msg("FREEDOM_ARROW_TIP_TEST starts in 10 s");}
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_TIP_TEST "+e.Message);}
    }
    public static void Tick()
    {
        if(startAt<0||Time.unscaledTime<startAt)return;
        try{Run();}catch(Exception e){startAt=-1;MelonLogger.Error("FREEDOM_ARROW_TIP_TEST stopped: "+e);}
    }
    static void Run()
    {
        if(mode<0)
        {
            root=new GameObject("FA_TipTest");for(int i=0;i<Tips;i++){var g=new GameObject("tip"+i);g.transform.SetParent(root.transform);var t=KdIncomeHud.MakeTip(g);if(t==null){startAt=-1;MelonLogger.Warning("FREEDOM_ARROW_TIP_TEST no tooltip to copy");return;}tips.Add(t);}
            MelonLogger.Msg("FREEDOM_ARROW_TIP_TEST guard "+TipText.ProveGuard(tips[0]));TipText.Put(tips[0],new TooltipData());
            mode=0;modeAt=Time.unscaledTime;
        }
        for(int i=0;i<PerFrame;i++)
        {
            var t=tips[next];next=(next+1)%Tips;var d=t.Data;d.TitleLocKey=$"title {++writes} of the tooltip test";d.TextLocKey=$"text {writes}, long enough to be a real tooltip of a refund ring";
            if(mode==0)t.Data=d;else TipText.Put(t,d);
        }
        for(int i=0;i<400;i++)IL2CPP.ManagedStringToIl2Cpp($"filler {i} of frame {frame}, as long as the text of a refund ring, about");   // fills the freed places
        if(++frame%20==0)GC.Collect();   // our own wrappers hold a text until .NET lets go of them
        UnityEngine.Scripting.GarbageCollector.CollectIncremental(2_000_000);
        foreach(var t in tips){int n=TipText.DeadTexts(t);if(n==0)continue;dead[mode]+=n;var d=new TooltipData();TipText.Put(t,d);}
        if(Time.unscaledTime-modeAt<Seconds)return;
        MelonLogger.Msg($"FREEDOM_ARROW_TIP_TEST {(mode==0?"old write (tip.Data = d)":"TipText.Put")}: {dead[mode]} dead texts, {writes} writes, {frame} frames");
        if(mode==0){mode=1;modeAt=Time.unscaledTime;writes=frame=0;foreach(var t in tips)TipText.Put(t,new TooltipData());return;}
        startAt=-1;UnityEngine.Object.Destroy(root);tips.Clear();MelonLogger.Msg($"FREEDOM_ARROW_TIP_TEST done: old {dead[0]}, new {dead[1]}");
    }
}
