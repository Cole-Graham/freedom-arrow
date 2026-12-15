using MelonLoader;
using Il2CppDefaultEcs;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Spawn;
using Il2CppBrokenArrow.Client.Ecs.Transports.Components;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Messages.Units;

namespace FreedomArrow.Conquest;
// 0.9.11 (Osama 3 Dec 2026 05:59 PST: "start with their supply amount (let's say 0.25) but have a capacity of 0.5"; Lateralus 3 Dec,
// thread 1567745029781454889: IFV-style supply, every vehicle with it; "queue it for 0.9.11"; then "we want 250/500, 400/800, 800/1600 ...
// double their capacity but keep the starting amount the same"). tools/pla-specs/lateralus_ifv_supply_x2_1203.py doubles
// AbilitiesJson.ResupplyPoints (the pool's maximum); this hook spawns the pool at half of it, i.e. the old amount. The game's own
// refill tops the pool up to the maximum at a truck, FOB or depot and charges that supplier for it.
// Read from the game code (GameAssembly 27085931):
// - current points = SupplyDataComponent._currentPoints, maximum = ResupplyAbilityComponent.MaxSupplyPoints, both set from
//   ResupplyPoints in UnitEcsBuilder.InitializeAbilities (RVA 0x39CA50, one direct caller).
// - online, NetworkUnitSpawner.AddResupplyAbility (RVA 0x6AD2F0, two callers) sends ResupplyPoints to the server as the
//   UnitAbility.Resupply count; the server sends the value back (NetworkUnitValuesSync.RemoteUpdateSupplyAbilityPoints).
// - SupplySystem.ResupplyAbilities (RVA 0x37BBB0) refills current up to MaxSupplyPoints from nearby supply.
// Online check (Lateralus 3 Dec dev.4/dev.5, ACV-P 400 -> 800): with the spawn message at half, a refill from 24 to 800 took 800 kg
// from a cache, so the server does not cap the pool at the spawn count. dev.5's 'pay half after spawn' (A3) was not needed; removed.
public sealed partial class Prototype
{
    const float SupplyStartShare=0.5f;
    static bool supplyStartOff;
    static int supplyStartLogged, supplyNetLogged;
    static void InstallSupplyStart()
    {
        if(!NativeEcs.Compiled<SupplyDataComponent>()||!NativeEcs.Compiled<ResupplyAbilityComponent>())
            throw new InvalidOperationException("supply components have no compiled Has/Get");
        Patch(typeof(UnitEcsBuilder),"InitializeAbilities",null,nameof(SupplyStartAfter));
        MelonLogger.Msg("FREEDOM_ARROW_SUPPLY_START installed: UnitEcsBuilder.InitializeAbilities");
        Patch(typeof(NetworkUnitSpawner),"AddResupplyAbility",null,nameof(SupplyStartNetAfter));
        MelonLogger.Msg("FREEDOM_ARROW_SUPPLY_START installed: NetworkUnitSpawner.AddResupplyAbility");
    }
    static float SupplyStartValue(float max)=>MathF.Round(max*SupplyStartShare);
    public static void SupplyStartAfter(in Entity __2)
    {
        if(supplyStartOff)return;
        try
        {
            var e=__2;
            if(!e.IsAlive||!e.Has<ResupplyAbilityComponent>()||!e.Has<SupplyDataComponent>())return;
            if(NativeEcs.Field<SupplyDataComponent,bool>(e,"InfinityPoints"))return;
            float max=NativeEcs.Field<ResupplyAbilityComponent,float>(e,"MaxSupplyPoints");
            float current=NativeEcs.Field<SupplyDataComponent,float>(e,"_currentPoints");
            float start=SupplyStartValue(max);
            if(!(current>start))return;
            NativeEcs.WriteField<SupplyDataComponent,float>(e,"_currentPoints",start);
            if(supplyStartLogged++<5)MelonLogger.Msg($"FREEDOM_ARROW_SUPPLY_START local {current} -> {start} of {max}");
        }
        catch(Exception ex){supplyStartOff=true;MelonLogger.Error("FREEDOM_ARROW_SUPPLY_START_FAILED: UnitEcsBuilder.InitializeAbilities, both supply start hooks disabled. "+ex.Message);}
    }
    // AddResupplyAbility appends one Resupply entry to the spawn message; halve only that entry.
    public static void SupplyStartNetAfter(UnitInitData __0)
    {
        if(supplyStartOff)return;
        try
        {
            var list=__0?.Abilities?.Data;
            if(list==null||list.Count==0)return;
            var info=list[list.Count-1];
            if(info==null||info.Type!=UnitAbility.Resupply||info.Count<=0)return;
            int full=info.Count,start=(int)SupplyStartValue(full);
            if(start>=full)return;
            info.Count=start;
            if(supplyNetLogged++<5)MelonLogger.Msg($"FREEDOM_ARROW_SUPPLY_START spawn message unit {__0.UnitId} owner {__0.OwnerId}: {full} -> {start}");
        }
        catch(Exception ex){supplyStartOff=true;MelonLogger.Error("FREEDOM_ARROW_SUPPLY_START_FAILED: NetworkUnitSpawner.AddResupplyAbility, both supply start hooks disabled. "+ex.Message);}
    }
}
