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
// Hybrid rounds (Lateralus 6 Dec 2026, thread Lateralus3: tank HEAT, HESH, HEDP, M72A7 ...; he-split.json "hybrid", built by
// tools/pla-specs/lateralus/ammo_class_1206.py): against an infantry target (UnitData.Type == Infantry) the same postfix uses the round's hidden
// infantry penetration and its Infantry Damage: result x (infantryDamage / Damage) x f(infantryPen) / f(pen), armour unchanged. Direct hits and
// blast hits both reach CalculateHitDamage (ShellHitSystem.DealUnitDamage, docs/engine/damage-falloff.md), so both are covered. Vehicles keep HEAT.
// Logs: install line with both counts, the first 3 hybrid hits in Latest.log, every changed hit up to 200 in the shot log ("hybrid_inf"),
// first error then off for the session.
public sealed partial class Prototype
{
    static ConcurrentDictionary<int,bool> heSplit=null!;
    internal static bool IsHeSplitRound(int ammoId)=>heSplit!=null&&heSplit.ContainsKey(ammoId);   // AmmoTypeLabel.cs: these rounds read as HE on the card
    static Dictionary<int,(float pen,float dmg)> hybrid=new();
    internal static bool TryHybrid(int ammoId,out float pen,out float damage)   // AmmoTypeLabel.cs: "Infantry Damage" card line
    {if(hybrid.TryGetValue(ammoId,out var h)){pen=h.pen;damage=h.dmg;return true;}pen=damage=0;return false;}
    static int heSplitCap=250,heSplitLogged,hybridLogged;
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
        var hy=new Dictionary<int,(float,float)>();
        if(doc.RootElement.TryGetProperty("hybrid",out var hj))
            foreach(var p in hj.EnumerateObject())hy[int.Parse(p.Name)]=(p.Value.GetProperty("pen").GetSingle(),p.Value.GetProperty("damage").GetSingle());
        hybrid=hy;
        var m=AccessTools.Method(typeof(BattleSystemHelpers),"CalculateHitDamage")??throw new MissingMethodException("BattleSystemHelpers","CalculateHitDamage");
        instance!.HarmonyInstance.Patch(m,postfix:new HarmonyMethod(typeof(Prototype),nameof(HeSplitAfter)){priority=Priority.First});
        MelonLogger.Msg($"FREEDOM_ARROW_HE_SPLIT installed: postfix BattleSystemHelpers.CalculateHitDamage (runs for every unit hit); {set.Count} HE rounds use KE armour (cap {heSplitCap}) on real hits; {hy.Count} hybrid rounds use their infantry penetration and Infantry Damage against infantry");
    }
    static float HeShare(float p,float a)=>p*p/(p*p+a*a);
    public static void HeSplitAfter(Entity __0,Ammunitions __2,float __3,bool __4,ArmorSides __5,ref float __result)
    {
        if(heSplitOff||heSplit==null||!realHit||__2==null||__result<=0)return;
        bool isHe=heSplit.ContainsKey(__2.Id),isHybrid=hybrid.TryGetValue(__2.Id,out var hy);
        if(!isHe&&!isHybrid)return;
        try
        {
            if(!__0.IsAlive||!__0.Has<UnitComponent>())return;
            var data=NativeEcs.Read<UnitComponent>(__0).UnitData;if(data==null)return;
            var side=__4?ArmorSides.Top:__5;
            var heatType=__2.ArmorTargeted;
            if(isHybrid)
            {
                if((int)data.Type!=2||__3<=0||__2.Damage<=0)return;   // UnitType.Infantry
                int armour=BattleSystemHelpers.GetArmorBySideAndType(data,heatType,side);
                float b=__result,f=HeShare(__3,armour);if(f<=0)return;
                __result=b*(hy.dmg/__2.Damage)*HeShare(hy.pen,armour)/f;
                int n=Interlocked.Increment(ref hybridLogged);
                if(n<=3)MelonLogger.Msg($"FREEDOM_ARROW_HYBRID {__2.Name} vs infantry {data.Id}: pen {__3} -> {hy.pen}, armour {armour}, damage {b:0.###} -> {__result:0.###}");
                if(n<=200)ShotLine("hybrid_inf",new{ammo=__2.Name,ammoId=__2.Id,unit=data.Id,penetration=__3,infantryPen=hy.pen,armour,infantryDamage=hy.dmg,before=Math.Round(b,3),after=Math.Round(__result,3)});
                return;
            }
            int heat=BattleSystemHelpers.GetArmorBySideAndType(data,heatType,side);
            int ke=Math.Min(BattleSystemHelpers.GetArmorBySideAndType(data,EnumOf(heatType,1),side),heSplitCap);
            if(ke==heat||__3<=0)return;
            float before=__result,fh=HeShare(__3,heat);if(fh<=0)return;
            __result=before*HeShare(__3,ke)/fh;
            if(Interlocked.Increment(ref heSplitLogged)<=200)
                ShotLine("he_split",new{ammo=__2.Name,ammoId=__2.Id,unit=data.Id,side=side.ToString(),penetration=__3,heat,ke,before=Math.Round(before,3),after=Math.Round(__result,3)});
        }
        catch(Exception e){heSplitOff=true;MelonLogger.Error("FREEDOM_ARROW_HE_SPLIT_FAILED: vanilla HE armour and hybrid infantry values off for this session. "+e.Message);}
    }
}
