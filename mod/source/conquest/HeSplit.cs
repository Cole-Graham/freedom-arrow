using System.Collections.Concurrent;
using System.Text.Json;
using HarmonyLib;
using MelonLoader;
using Il2CppDefaultEcs;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;

namespace FreedomArrow.Conquest;
// HE / HEAT split (Lateralus + Osama 2-3 Dec 2026; Osama 4 Dec 07:3x "this he/heat split is good to go now ... queue it for dev").
// Vanilla: every HE blast uses DamageFormulaHEAT against the HEAT armour of the face hit, so slat, ERA and composite kits stop artillery,
// bombs and cruise missiles. Here an in-scope round (UserData/FreedomArrow/he-split.json, built by tools/pla-specs/he_split_1204.py:
// howitzer, mortar and MLRS HE, bombs, land-attack and anti-ship cruise missiles) uses the KE armour of the same face, capped at 250, in the
// same formula. Only real hits (CombatHooks.MarkRealHit: GetPenetrationForShell ran first); AI shot scoring keeps HEAT.
// Postfix on BattleSystemHelpers.CalculateHitDamage, first in line so CombatHooks.QueueCrit, the shot log and air stun see the new damage:
//   result x f(min(KE, 250)) / f(HEAT), f(A) = P^2 / (P^2 + A^2), P = the penetration the game used, A from GetArmorBySideAndType.
// Infantry (ArmorValue for every face and type) and units with equal KE and HEAT armour are unchanged. The face is Top when forceTop is set.
// Each changed hit is written to the shot log as "he_split" (round, face, both armour values, damage before and after).
public sealed partial class Prototype
{
    static ConcurrentDictionary<int,bool> heSplit=null!;
    internal static bool IsHeSplitRound(int ammoId)=>heSplit!=null&&heSplit.ContainsKey(ammoId);   // AmmoTypeLabel.cs: these rounds read as HE on the card
    static int heSplitCap=250,heSplitLogged;
    static bool heSplitOff;
    static T EnumOf<T>(T _,int v) where T:struct,Enum=>(T)(object)v;
    static void InstallHeSplit()
    {
        var path=Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory,"UserData","FreedomArrow","he-split.json");
        if(!File.Exists(path)){MelonLogger.Warning("FREEDOM_ARROW_HE_SPLIT he-split.json missing: vanilla HE armour");return;}
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        heSplitCap=doc.RootElement.GetProperty("cap").GetInt32();
        var set=new ConcurrentDictionary<int,bool>();
        foreach(var p in doc.RootElement.GetProperty("rounds").EnumerateObject())set[int.Parse(p.Name)]=true;
        heSplit=set;
        var m=AccessTools.Method(typeof(BattleSystemHelpers),"CalculateHitDamage")??throw new MissingMethodException("BattleSystemHelpers","CalculateHitDamage");
        instance!.HarmonyInstance.Patch(m,postfix:new HarmonyMethod(typeof(Prototype),nameof(HeSplitAfter)){priority=Priority.First});
        MelonLogger.Msg($"FREEDOM_ARROW_HE_SPLIT installed: {set.Count} HE rounds use KE armour (cap {heSplitCap}) on real hits");
    }
    static float HeShare(float p,float a)=>p*p/(p*p+a*a);
    public static void HeSplitAfter(Entity __0,Ammunitions __2,float __3,bool __4,ArmorSides __5,ref float __result)
    {
        if(heSplitOff||heSplit==null||!realHit||__2==null||__result<=0||!heSplit.ContainsKey(__2.Id))return;
        try
        {
            if(!__0.IsAlive||!__0.Has<UnitComponent>())return;
            var data=NativeEcs.Read<UnitComponent>(__0).UnitData;if(data==null)return;
            var side=__4?ArmorSides.Top:__5;
            var heatType=__2.ArmorTargeted;
            int heat=BattleSystemHelpers.GetArmorBySideAndType(data,heatType,side);
            int ke=Math.Min(BattleSystemHelpers.GetArmorBySideAndType(data,EnumOf(heatType,1),side),heSplitCap);
            if(ke==heat||__3<=0)return;
            float before=__result,fh=HeShare(__3,heat);if(fh<=0)return;
            __result=before*HeShare(__3,ke)/fh;
            if(Interlocked.Increment(ref heSplitLogged)<=200)
                ShotLine("he_split",new{ammo=__2.Name,ammoId=__2.Id,unit=data.Id,side=side.ToString(),penetration=__3,heat,ke,before=Math.Round(before,3),after=Math.Round(__result,3)});
        }
        catch(Exception e){heSplitOff=true;MelonLogger.Error("FREEDOM_ARROW_HE_SPLIT_FAILED: vanilla HE armour for this session. "+e.Message);}
    }
}
