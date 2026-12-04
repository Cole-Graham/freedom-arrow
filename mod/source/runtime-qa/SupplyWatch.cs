using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.Transports.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;

namespace FreedomArrow;
// Lateralus 3 Dec 2026 17:0x (dev.5 IFV supply test): "its absolutley insane that you are not logging enough information at this point to
// answer all these basic questions yourself". FREEDOM_ARROW_SUPPLY_WATCH logs EVERY supply pool in the match (caches, FOBs, trucks,
// IFV-style vehicles; own, allied, enemy and AI), read from SupplyDataComponent, which online is the server's value
// (NetworkUnitValuesSync.RemoteUpdateSupplyAbilityPoints -> set_CurrentPoints):
//   - "seen": first sighting with name, owner (you / ally / enemy, AI or human), current and, for IFV-style pools, the capacity;
//   - "change": each burst of change as one line once it has been quiet for 1.5 s: from -> to, the difference and how long it took.
// A cache test then reads straight from the log: the cache's change line next to the vehicle's refill line. At most 600 lines a game.
static class SupplyWatch
{
    sealed class Pool{public float Last,From,Since,Changed;public bool Burst;public string Name="?";}
    static readonly Dictionary<int,Pool> pools=new();
    static IntPtr world;static EntitySet set;static float next;static int lines;static bool off;
    static void Say(string m){if(lines++<600)MelonLogger.Msg("FREEDOM_ARROW_SUPPLY_WATCH "+m);}
    public static void Tick()
    {
        if(off||!Runtime.InBattle||Time.unscaledTime<next)return;
        next=Time.unscaledTime+0.25f;
        try
        {
            var ctx=Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;if(ctx==null||ctx._isDisposed)return;
            var me=Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession?.CurrentPlayer;
            if(world!=ctx.Pointer){try{set?.Dispose();}catch{}set=ctx.GetEntities().With<SupplyDataComponent>().AsSet();world=ctx.Pointer;pools.Clear();lines=0;
                bool online=false;try{online=Il2CppBrokenArrow.Client.Ecs.Transports.Systems.SupplySystem._netSupplyService!=null;}catch{}
                Say($"match: {(online?"online (supply values come from the server)":"offline")}, you are {me?.PlayerName??"?"} uid {me?.UID} team {me?.TeamSide}");}
            var list=set._entities;int n=Math.Min(set.Count,list?.Length??0);float now=Time.unscaledTime;
            for(int i=0;i<n;i++)
            {
                var e=list[i];if(!e.IsAlive||!e.Has<SupplyDataComponent>())continue;
                if(NativeEcs.Field<SupplyDataComponent,bool>(e,"InfinityPoints"))continue;
                float cur=NativeEcs.Field<SupplyDataComponent,float>(e,"_currentPoints");
                int key=e.GetHashCode();
                if(!pools.TryGetValue(key,out var p))
                {
                    p=new Pool{Last=cur,Name=Describe(e,key,me)};pools[key]=p;
                    string cap=e.Has<ResupplyAbilityComponent>()?$" of {NativeEcs.Field<ResupplyAbilityComponent,float>(e,"MaxSupplyPoints"):0} (IFV-style pool)":"";
                    Say($"seen {p.Name}: {cur:0}{cap}");
                    continue;
                }
                if(Mathf.Abs(cur-p.Last)>=0.5f)
                {
                    if(!p.Burst){p.Burst=true;p.From=p.Last;p.Since=now;}
                    p.Last=cur;p.Changed=now;
                }
                else if(p.Burst&&now-p.Changed>=1.5f)
                {
                    p.Burst=false;float d=p.Last-p.From;
                    Say($"change {p.Name}: {p.From:0} -> {p.Last:0} ({(d>=0?"+":"")}{d:0}) over {p.Changed-p.Since:0.0} s");
                }
            }
        }
        catch(Exception x){off=true;MelonLogger.Warning("FREEDOM_ARROW_SUPPLY_WATCH off: "+x);}
    }
    static string Describe(Entity e,int key,Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo me)
    {
        try
        {
            if(!e.Has<UnitComponent>())return $"supply point #{key}";
            var u=NativeEcs.Read<UnitComponent>(e);var o=u.Owner;
            string who=o==null?"no owner":me!=null&&o.UID==me.UID?"you":(me!=null&&o.TeamSide==me.TeamSide?"ally ":"enemy ")+(o.IsBot?"AI":o.PlayerName);
            return $"{u.UnitData?.HUDName?.Trim()??"?"} #{key} ({who})";
        }
        catch{return $"#{key}";}
    }
}
