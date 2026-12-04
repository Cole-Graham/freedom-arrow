using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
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
public sealed partial class Prototype
{
    const float SupplyStartShare=0.5f;
    static bool supplyStartOff;
    static int supplyStartLogged;
    static void InstallSupplyStart()
    {
        if(!NativeEcs.Compiled<SupplyDataComponent>()||!NativeEcs.Compiled<ResupplyAbilityComponent>())
            throw new InvalidOperationException("supply components have no compiled Has/Get");
        Patch(typeof(UnitEcsBuilder),"InitializeAbilities",null,nameof(SupplyStartAfter));
        Patch(typeof(NetworkUnitSpawner),"AddResupplyAbility",null,nameof(SupplyStartNetAfter));
        MelonLogger.Msg("FREEDOM_ARROW_SUPPLY_START installed: resupply pools spawn at "+SupplyStartShare+" of capacity");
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
            if(SupplyOnline())return;   // online: the server holds the pool; SupplyPayFrame pays the half right after spawn
            float max=NativeEcs.Field<ResupplyAbilityComponent,float>(e,"MaxSupplyPoints");
            float current=NativeEcs.Field<SupplyDataComponent,float>(e,"_currentPoints");
            float start=SupplyStartValue(max);
            if(!(current>start))return;
            NativeEcs.WriteField<SupplyDataComponent,float>(e,"_currentPoints",start);
            if(supplyStartLogged++<20)MelonLogger.Msg($"FREEDOM_ARROW_SUPPLY_START local {current} -> {start} of {max}");
        }
        catch(Exception ex){supplyStartOff=true;MelonLogger.Error("FREEDOM_ARROW_SUPPLY_START_FAILED: "+ex.Message);}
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
            // A3 (Lateralus 3 Dec 16:45 'go'): the spawn message keeps the FULL count, because the server takes it as both start and cap
            // (dev.4: a 1600-capacity IFV sent as 800 took only 800 kg from a cache). SupplyPayFrame then pays full - start right away.
            supplyOwed.Add((full,full-start,Time.unscaledTime));
            if(supplyStartLogged++<60)MelonLogger.Msg($"FREEDOM_ARROW_SUPPLY_START spawn message unit {__0.UnitId} owner {__0.OwnerId}: keeps {full} (server cap), owes {full-start}");
        }
        catch(Exception ex){supplyStartOff=true;MelonLogger.Error("FREEDOM_ARROW_SUPPLY_START_FAILED: "+ex.Message);}
    }

    // ---- A3: pay the owed half to the server right after an online spawn ----
    // NetworkSupplyService.SetDiffSupplyToPackage(supplier, consumer, diff) is the message the game sends for every supply transfer
    // (SupplySystem.ResupplyAbilities sends diff = -cost with the cache as supplier). The server caps a transfer at the receiver's room
    // when the receiver has its own pool, and takes the full amount from the supplier when it has none (dev.4: resupplying infantry
    // emptied the IFV on the server). The server's answer comes back into the IFV's SupplyDataComponent, so the payment is verified by
    // watching that value drop by the owed amount. Receivers tried in order: a. the IFV itself, c. one of the player's own units with no
    // supply pool, also the AI's (dev.5: the room's AI bot spawns through the host PC, so its IFVs owed too). (An empty receiver is not tried: the package needs a live entity's network id.)
    static readonly List<(int full,int owe,float at)> supplyOwed=new();
    sealed class Pay{public Entity E;public int Full,Owe,Stage,Owner;public float Sent;public string Name="?";}
    static readonly List<Pay> paying=new();
    static readonly HashSet<int> payHandled=new(),payNotMine=new();
    static float payNext;static IntPtr payWorld;static EntitySet payUnits;static int payLines;
    static bool SupplyOnline()
    {
        try{return !InReplay()&&Il2CppBrokenArrow.Client.Ecs.Transports.Systems.SupplySystem._netSupplyService!=null;}catch{return false;}
    }
    static void PayLog(string m){if(payLines++<80)MelonLogger.Msg("FREEDOM_ARROW_SUPPLY_PAY "+m);}
    static void SupplyPayFrame()
    {
        if(supplyStartOff||(supplyOwed.Count==0&&paying.Count==0)||Time.unscaledTime<payNext)return;
        payNext=Time.unscaledTime+0.2f;
        try
        {
            var net=Il2CppBrokenArrow.Client.Ecs.Transports.Systems.SupplySystem._netSupplyService;
            var ctx=Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;
            var me=GameController.Instance?.GameSession?.CurrentPlayer;
            if(net==null||ctx==null||ctx._isDisposed||me==null)return;
            if(payWorld!=ctx.Pointer){try{payUnits?.Dispose();}catch{}payUnits=ctx.GetEntities().With<UnitComponent>().AsSet();payWorld=ctx.Pointer;payHandled.Clear();paying.Clear();payNotMine.Clear();}
            for(int i=supplyOwed.Count-1;i>=0;i--)if(Time.unscaledTime-supplyOwed[i].at>300f){PayLog($"owed {supplyOwed[i].owe} of a {supplyOwed[i].full} spawn dropped: no matching unit appeared in 300 s");supplyOwed.RemoveAt(i);}
            var list=payUnits._entities;int n=Math.Min(payUnits.Count,list?.Length??0);
            // new own IFVs at full: match them to what their spawn message owes
            for(int i=0;i<n&&supplyOwed.Count>0;i++)
            {
                var e=list[i];if(!e.IsAlive||!e.Has<ResupplyAbilityComponent>()||!e.Has<SupplyDataComponent>())continue;
                int key=e.GetHashCode();if(payHandled.Contains(key))continue;
                var owner=NativeEcs.Read<UnitComponent>(e).Owner;if(owner==null||(owner.UID!=me.UID&&!owner.IsBot)){if(owner!=null&&payNotMine.Add(e.GetHashCode()))PayLog($"#{e.GetHashCode()} {NativeEcs.Read<UnitComponent>(e).UnitData?.HUDName?.Trim()}: not paid, owner {(owner.IsBot?"AI":owner.PlayerName)} uid {owner.UID} (you are uid {me.UID}); open owes {supplyOwed.Count}");continue;}
                float max=NativeEcs.Field<ResupplyAbilityComponent,float>(e,"MaxSupplyPoints"),cur=NativeEcs.Field<SupplyDataComponent,float>(e,"_currentPoints");
                int k=supplyOwed.FindIndex(o=>Mathf.Abs(o.full-max)<0.5f);if(k<0)continue;
                payHandled.Add(key);
                if(cur<max-0.5f){PayLog($"#{key}: already below full ({cur:0} of {max:0}) when found; nothing paid");supplyOwed.RemoveAt(k);continue;}
                var p=new Pay{E=e,Full=supplyOwed[k].full,Owe=supplyOwed[k].owe,Owner=owner.UID};supplyOwed.RemoveAt(k);
                try{p.Name=NativeEcs.Read<UnitComponent>(e).UnitData?.HUDName?.Trim()??"?";}catch{}
                if(owner.IsBot)PayLog($"#{key} {p.Name}: AI unit spawned through this PC's spawn message; paying for it too");
                paying.Add(p);
            }
            for(int i=paying.Count-1;i>=0;i--)
            {
                var p=paying[i];
                if(!p.E.IsAlive){paying.RemoveAt(i);continue;}
                float cur=NativeEcs.Field<SupplyDataComponent,float>(p.E,"_currentPoints");
                if(p.Stage>0&&cur<=p.Full-p.Owe+1f)
                {PayLog($"{p.Name} #{p.E.GetHashCode()}: paid {p.Owe}, server now {cur:0} of {p.Full} (receiver {(p.Stage==1?"a: the IFV itself":"c: own unit without a pool")}, {Time.unscaledTime-p.Sent:0.0} s)");paying.RemoveAt(i);continue;}
                if(p.Stage>0&&Time.unscaledTime-p.Sent<3f)continue;    // wait for the server's answer
                Entity consumer=default;bool found=false;
                if(p.Stage==0){consumer=p.E;found=true;}
                else if(p.Stage==1)
                {
                    for(int j=0;j<n;j++)
                    {
                        var c=list[j];if(!c.IsAlive||c.Has<ResupplyAbilityComponent>()||c.Has<SupplyDataComponent>())continue;
                        var o=NativeEcs.Read<UnitComponent>(c).Owner;if(o==null||o.UID!=p.Owner)continue;
                        consumer=c;found=true;break;
                    }
                    if(!found){if(Time.unscaledTime-p.Sent>120f){PayLog($"{p.Name}: FAILED, no own unit without a pool for 120 s; server still {cur:0} of {p.Full}");paying.RemoveAt(i);}continue;}
                }
                else{PayLog($"{p.Name} #{p.E.GetHashCode()}: FAILED, the server did not take the payment with either receiver; server {cur:0} of {p.Full}");paying.RemoveAt(i);continue;}
                var s=p.E;net.SetDiffSupplyToPackage(ref s,ref consumer,-p.Owe);
                p.Stage++;p.Sent=Time.unscaledTime;
                PayLog($"{p.Name} #{s.GetHashCode()}: sent -{p.Owe} to the server, receiver {(p.Stage==1?"a: the IFV itself":"c: own unit #"+consumer.GetHashCode())}; server {cur:0} of {p.Full}");
            }
        }
        catch(Exception ex){supplyStartOff=true;MelonLogger.Error("FREEDOM_ARROW_SUPPLY_PAY_FAILED: "+ex);}
    }
}
