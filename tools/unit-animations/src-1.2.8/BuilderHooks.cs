using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.MemoryController;
using MelonLoader;

namespace FAUnitAnimations;

internal static class BuilderHooks
{
    internal static bool Patch(HarmonyLib.Harmony harmony,string feature,MethodInfo target,HarmonyMethod prefix=null,
        HarmonyMethod postfix=null,HarmonyMethod finalizer=null)
    {
        if(target==null)
        {
            MelonLogger.Warning("FA animation hook unavailable: "+feature);
            return false;
        }
        try
        {
            harmony.Patch(target,prefix:prefix,postfix:postfix,finalizer:finalizer);
            return true;
        }
        catch(Exception error)
        {
            MelonLogger.Warning("FA animation hook failed: "+feature+" at "+target+"; "+error);
            return false;
        }
    }

    internal static bool Install(HarmonyLib.Harmony harmony,HarmonyMethod afterInit,Type modelMod)
    {
        var assembly=typeof(UnitModelInfo).Assembly;
        var methods=new System.Collections.Generic.List<MethodInfo>();
        foreach(string name in new[]{"UnitModelBuilder","UnitBuilder"})
        {
            var type=assembly.GetType("Il2CppBrokenArrow.Client.Ecs.Spawn."+name,false);
            if(type!=null)methods.AddRange(type.GetMethods(BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly));
        }
        var init=methods.FirstOrDefault(m=>{
            var p=m.GetParameters();
            return m.Name=="InitAnimations" && m.IsStatic && m.ReturnType==typeof(void) && (p.Length==3 || p.Length==7) &&
                p[0].ParameterType==typeof(UnitModelInfo) && p[1].ParameterType==typeof(bool) && p[2].ParameterType==typeof(bool);
        });
        bool ok=Patch(harmony,"station calibration and preview",init,
            new HarmonyMethod(typeof(NativeStationResolver),nameof(NativeStationResolver.BeforeAnimationInit)){priority=Priority.First},afterInit);
        var create=methods.Where(m=>m.Name=="CreateUnitModel" && m.GetParameters().FirstOrDefault()?.ParameterType==typeof(Units)).ToArray();
        if(create.Length==0)ok &= Patch(harmony,"Sprut model selection",null);
        foreach(var method in create)
            ok &= Patch(harmony,"Sprut model selection",method,new HarmonyMethod(typeof(SprutVisualRepair),nameof(SprutVisualRepair.BeforeCreate)));
        var integrate=methods.FirstOrDefault(m=>{
            var p=m.GetParameters();
            return m.Name=="IntegrateBaseTurret" && (p.Length==7 || p.Length==8) &&
                p[0].ParameterType==typeof(UnitModelInfo) && p[2].ParameterType==typeof(int) &&
                p[4].ParameterType==typeof(Turrets) && p[^1].ParameterType==typeof(UnitPrefabTurretInfo).MakeByRefType();
        });
        string callback=integrate?.GetParameters().Length==8?nameof(RegisterRepairedCupola.AfterCurrent):nameof(RegisterRepairedCupola.AfterLegacy);
        ok &= Patch(harmony,"repaired cupola registration",integrate,postfix:new HarmonyMethod(typeof(RegisterRepairedCupola),callback));
        if(init?.DeclaringType?.Name=="UnitModelBuilder" && modelMod?.Module.ModuleVersionId==new Guid("6222c139-673b-45a7-b682-718053ebdce4") &&
            !methods.Any(m=>m.DeclaringType.Name=="UnitBuilder" && m.Name=="InitView" &&
                m.GetParameters().Length==4 && m.GetParameters()[1].ParameterType==typeof(Units)))
        {
            // The live armory dispatches the four-argument view even when the
            // generated assembly also exposes the explicit-settings overload.
            ok &= RestoreModelCallback(harmony,modelMod,init.DeclaringType,"InitView","After",4);
            ok &= RestoreModelCallback(harmony,modelMod,init.DeclaringType,"InitView","After",5);
            ok &= RestoreModelCallback(harmony,modelMod,init.DeclaringType,"InitInfantryView","AfterInfantryWeapons",4);
        }
        MelonLogger.Msg("FA_ANIMATION_BUILDER_HOOKS init="+init?.DeclaringType?.Name+"/"+init?.GetParameters().Length+
            " create="+create.Length+" cupola="+integrate?.GetParameters().Length+" complete="+ok);
        return ok;
    }

    private static bool RestoreModelCallback(HarmonyLib.Harmony harmony,Type modelMod,Type builder,string name,string callbackName,int count)
    {
        var callback=modelMod.GetMethod(callbackName,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static);
        var named=builder.GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Where(m=>m.Name==name).ToArray();
        if(callback!=null && named.Any(m=>HarmonyLib.Harmony.GetPatchInfo(m)?.Postfixes.Any(p=>p.PatchMethod==callback)==true))return true;
        var target=named.FirstOrDefault(m=>{
            var p=m.GetParameters();
            if(p.Length!=count || p[^1].ParameterType!=typeof(bool) || p[0].ParameterType!=typeof(UnitModelInfo) ||
                p[1].ParameterType!=typeof(Units) || p[2].ParameterType.FullName!="Il2CppBrokenArrow.Shared.Ecs.MemoryController.IUnitLoadScope")return false;
            if(count==5 && p[3].ParameterType.FullName!="Il2CppBrokenArrow.Client.Ecs.GameSettings.Services.SettingsService")return false;
            if(callback==null || callback.ReturnType!=typeof(void))return false;
            var inputs=callback.GetParameters();
            return inputs.Length==3 && inputs.Select((arg,i)=>arg.Name==p[i].Name && arg.ParameterType==p[i].ParameterType).All(match=>match);
        });
        bool restored;
        if(name=="InitView" && target!=null)
        {
            afterView=callback.CreateDelegate<Action<UnitModelInfo,Units,IUnitLoadScope>>();
            var adapter=typeof(BuilderHooks).GetMethod(nameof(AfterNormalView),BindingFlags.NonPublic|BindingFlags.Static);
            if(HarmonyLib.Harmony.GetPatchInfo(target)?.Postfixes.Any(p=>p.PatchMethod==adapter)==true)return true;
            restored=Patch(harmony,"FAModels normal view "+count,target,
                new HarmonyMethod(typeof(BuilderHooks),nameof(BeginNormalView)),
                new HarmonyMethod(adapter),new HarmonyMethod(typeof(BuilderHooks),nameof(FinishNormalView)));
        }
        else restored=Patch(harmony,"FAModels 0.3.52 "+callbackName,target,postfix:callback==null?null:new HarmonyMethod(callback));
        if(restored)MelonLogger.Msg("FA_MODELS_VIEW_BRIDGE "+builder.Name+"."+name+"/"+count+" => "+callbackName);
        return restored;
    }

    private static Action<UnitModelInfo,Units,IUnitLoadScope> afterView;
    [ThreadStatic] private static System.Collections.Generic.HashSet<IntPtr> activeViews;

    private static void BeginNormalView(UnitModelInfo __0,out IntPtr __state)
    {
        __state=IntPtr.Zero;
        if(__0==null)return;
        activeViews??=new System.Collections.Generic.HashSet<IntPtr>();
        if(activeViews.Add(__0.Pointer))__state=__0.Pointer;
    }

    private static void AfterNormalView(UnitModelInfo __0,Units __1,IUnitLoadScope __2,IntPtr __state)
    {
        if(__state!=IntPtr.Zero)afterView(__0,__1,__2);
    }

    private static void FinishNormalView(IntPtr __state)
    {
        if(__state!=IntPtr.Zero)activeViews.Remove(__state);
    }
}
