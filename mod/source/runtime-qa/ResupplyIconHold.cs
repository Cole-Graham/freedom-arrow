using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.Transports.Components;
using Il2CppBrokenArrow.Client.Ecs.Transports.Systems;
using Il2CppBrokenArrow.Client.Ecs.UI.Labels.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Client.Ecs.UI.Labels;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;

namespace FreedomArrow;
// 0.9.11 (Lateralus 3 Dec 2026, thread Lateralus UI: "I want the icon to appear as long as the unit is still being supplied ammo"; "ok queue up
// your recommendation"). The game flashes the label's green ammo icon for 1 s each time a unit GAINS a round (LabelFacade.ShowResupplyStatus,
// see docs/engine/resupply-icon.md); online it is driven by the +1 ammo packets, so between rounds the icon is off. FA keeps it on steadily
// while the unit is being supplied, worked out on every client:
// - exact: the unit's ResupplyComponent.AmmoResupplier progress rose since the last check (only where this client runs the supply tick), or
// - estimate: a stocked friendly supply source (truck, depot, IFV supply ability) has the unit in its radius, the unit lacks ammo, and the
//   game's own blocks are clear (SupplySystem.IsGroundMoving / IsAiming / IsStressed). Infantry, vehicles and ships only: helicopters use the
//   exact data, because a helicopter flying past a truck is not being supplied.
// Holding: the label's own flash guard LabelFacade._isResupplyPlay is set, so LabelSystem.UpdateWeaponsStatus -> SetAmmoEmptyState (RVA
// 0x4D9E20, skips while the guard is set) cannot re-hide the icon and ShowResupplyStatus does not start another 1 s flash. The guard, colour
// and active state are re-applied every frame (LateUpdate, after the flash coroutine's end clears the guard), so there is no blink.
// When the unit stops being supplied the guard is cleared and the game's SetAmmoEmptyState(main weapon empty) puts the icon back.
// Not hooked; the supply check reads ECS state every 0.25 s, like SupplyBar.
static class ResupplyIconHold
{
    const float Every=0.25f;
    const int GroundTypes=2|4|32;   // Infantry | Vehicle | Ship (SupplySystem.SUPPLY_UNIT_TYPES 46 without Helicopter 8)
    static bool broken,checkedTypes;static float next;static int errors;
    static IntPtr world;static EntitySet units,supplies;
    sealed class Source{public Vector3 Pos;public float R2;public int Uid;public Il2CppNetworkCommon.Enums.TeamSide Side;public bool Allies;public int Mask;}
    static readonly List<Source> sources=new();
    static readonly Dictionary<int,float> progress=new();          // unit -> sum of AmmoResupplier progress last tick
    static readonly Dictionary<int,LabelFacade> held=new();
    static readonly HashSet<int> fed=new();
    static int saidHeld;

    public static void Tick()
    {
        if(broken||!Runtime.InBattle)return;
        Keep();
        if(Time.unscaledTime<next)return;
        next=Time.unscaledTime+Every;
        try
        {
            if(!checkedTypes)
            {
                checkedTypes=true;
                if(!NativeEcs.Compiled<SupplyDataComponent>()||!NativeEcs.Compiled<UnitLabelComponent>()||!NativeEcs.Compiled<AmmunitionBoxComponent>()||!NativeEcs.Compiled<ResupplyComponent>())
                {broken=true;MelonLogger.Warning("FREEDOM_ARROW_RESUPPLY_ICON off: supply/ammo/label components have no compiled Has/Get");return;}
                MelonLogger.Msg("FREEDOM_ARROW_RESUPPLY_ICON on: ammo icon stays on while a unit is being resupplied");
            }
            var ctx=Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;if(ctx==null||ctx._isDisposed)return;
            if(world!=ctx.Pointer)
            {
                try{units?.Dispose();supplies?.Dispose();}catch{}
                units=ctx.GetEntities().With<UnitComponent>().AsSet();supplies=ctx.GetEntities().With<SupplyDataComponent>().AsSet();
                world=ctx.Pointer;held.Clear();progress.Clear();errors=0;
            }
            Sources();
            fed.Clear();
            var list=units._entities;int n=Math.Min(units.Count,list?.Length??0);
            for(int i=0;i<n;i++)
            {
                var e=list[i];
                try{if(Fed(e))fed.Add(e.GetHashCode());else Release(e);}
                catch{}
            }
            if(held.Count>fed.Count)foreach(var k in held.Keys.ToList())if(!fed.Contains(k))held.Remove(k);   // dead or gone: the label goes with it
        }
        catch(Exception x){if(errors++<3)MelonLogger.Warning("FREEDOM_ARROW_RESUPPLY_ICON tick failed: "+x);}
    }

    static void Sources()
    {
        sources.Clear();
        var list=supplies._entities;int n=Math.Min(supplies.Count,list?.Length??0);
        for(int i=0;i<n;i++)
        {
            var s=list[i];
            try
            {
                if(!s.IsAlive||!NativeEcs.Field<SupplyDataComponent,bool>(s,"CanResupply"))continue;
                if(!NativeEcs.Field<SupplyDataComponent,bool>(s,"InfinityPoints")&&!(NativeEcs.Field<SupplyDataComponent,float>(s,"_currentPoints")>0f))continue;
                Il2CppBrokenArrow.Shared.Ecs.Other.IPlayerInfo owner;int mask=GroundTypes;
                bool ability=s.Has<ResupplyAbilityComponent>();
                if(ability)
                {
                    if(!NativeEcs.Field<ResupplyAbilityComponent,bool>(s,"IsEnabled"))continue;
                    if(!NativeEcs.Field<ResupplyAbilityComponent,bool>(s,"CanWorkOnMove")&&SupplySystem.IsGroundMoving(ref s))continue;
                    mask&=(int)NativeEcs.Field<ResupplyAbilityComponent,Il2CppNetworkCommon.Enums.Common.UnitType>(s,"TargetsMask");
                }
                if(s.Has<SupplyComponent>())owner=NativeEcs.Read<SupplyComponent>(s).Owner;
                else if(s.Has<UnitComponent>())owner=NativeEcs.Read<UnitComponent>(s).Owner;
                else continue;
                if(owner==null||mask==0)continue;
                float r=NativeEcs.Field<SupplyDataComponent,float>(s,"SupplyRadius");if(!(r>0f))continue;
                sources.Add(new Source{Pos=NativeEcs.Property<TransformComponent,Vector3>(s,"CenterPosition"),R2=r*r,Uid=owner.UID,Side=owner.TeamSide,
                    Allies=NativeEcs.Field<SupplyDataComponent,bool>(s,"CanHelpAllies"),Mask=mask});
            }
            catch{}
        }
    }

    static bool Fed(Entity e)
    {
        if(!e.IsAlive||!e.Has<UnitLabelComponent>()||!e.Has<AmmunitionBoxComponent>())return false;
        int key=e.GetHashCode();
        // exact: AmmoResupplier progress rose
        bool exact=false;
        if(e.Has<ResupplyComponent>())
        {
            var d=NativeEcs.Read<ResupplyComponent>(e).AmmoResupplier;float sum=0;
            if(d!=null)foreach(var kv in d)sum+=kv.Value;
            exact=progress.TryGetValue(key,out float was)&&sum>was+1e-4f;
            progress[key]=sum;
        }
        var facade=NativeEcs.Read<UnitLabelComponent>(e).Label;
        if(facade?._label?.AmmoIcon==null)return false;
        if(!exact&&!Estimate(e))return false;
        Hold(key,facade);
        return true;
    }

    static bool Estimate(Entity e)
    {
        if(sources.Count==0)return false;
        var box=NativeEcs.Read<AmmunitionBoxComponent>(e);if(box.InfinityAmmo.Value)return false;
        bool short_=false;var ammo=box.AmmunitionBox;
        if(ammo!=null)foreach(var kv in ammo){var c=kv.Value;if(c!=null&&c.AmmoQuantity.Value<c.MaxAmmoQuantity.Value){short_=true;break;}}
        if(!short_)return false;
        var u=NativeEcs.Read<UnitComponent>(e);var owner=u.Owner;if(owner==null||u.UnitData==null)return false;
        int type=(int)u.UnitData.Type;
        if(SupplySystem.IsGroundMoving(ref e)||SupplySystem.IsAiming(ref e)||SupplySystem.IsStressed(ref e))return false;
        var pos=NativeEcs.Property<TransformComponent,Vector3>(e,"CenterPosition");int uid=owner.UID;var side=owner.TeamSide;
        foreach(var s in sources)
        {
            if((s.Mask&type)==0)continue;
            if(s.Uid!=uid&&!(s.Allies&&s.Side==side))continue;
            if((s.Pos-pos).sqrMagnitude<=s.R2)return true;
        }
        return false;
    }

    static void Hold(int key,LabelFacade facade)
    {
        if(held.TryAdd(key,facade)&&saidHeld++<3)MelonLogger.Msg($"FREEDOM_ARROW_RESUPPLY_ICON holding unit {key}");
        Show(facade);
    }
    static void Show(LabelFacade facade)
    {
        var label=facade._label;var icon=label?.AmmoIcon;if(icon==null)return;
        facade._isResupplyPlay=true;
        if(icon.color!=label.AmmoIconColorResupply)icon.color=label.AmmoIconColorResupply;
        if(!icon.gameObject.activeSelf)icon.gameObject.SetActive(true);
    }
    static void Keep()
    {
        foreach(var f in held.Values){try{if(f!=null&&!f.WasCollected)Show(f);}catch{}}
    }

    static void Release(Entity e)
    {
        if(!held.Remove(e.GetHashCode(),out var facade)||facade==null||facade.WasCollected)return;
        facade._isResupplyPlay=false;
        facade.SetAmmoEmptyState(e.IsAlive&&e.Has<AmmunitionBoxComponent>()&&NativeEcs.Read<AmmunitionBoxComponent>(e).MainWeaponAmmoIsEmpty);
    }
}
