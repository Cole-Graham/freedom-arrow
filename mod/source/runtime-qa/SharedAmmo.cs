using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;

namespace FreedomArrow;
// One ammunition pool for two rounds of a weapon (Osama 29 Dec 2026: "can we have it so the direct fire HE shares the same ammo pool as the
// indirect fire mission ammo?"). First use: the French LGI Mle F1, a mortar round for fire missions and a direct-fire round.
// The game keeps one AmmunitionContainer for each round of a unit (AmmunitionBoxComponent, by Ammunitions.Id) and has no shared count. A round
// whose internal name ends with "[shares N]" belongs to the pool of round N of the same unit. Both start with the same Quantity (checked in the
// batch); ten times a second the change of either count goes to both, so a shot of one round is gone from the other too.
// - Works on every client for every unit: a client that gets the owner's count of one round (RemoteUnitAmmoCountPackage) lowers the other itself.
// - Supply: the "[shares N]" round has SupplyCost 0, which SupplySystem.InternalUpdate skips, so a truck fills and is charged for round N only.
// - A dead or healed carrier: the game sets both maxima by the same rule, the counts stay equal.
// - A round that is already loaded when the pool runs out can still be fired.
// Not hooked: ReduceAmmo and AddAmmo share their machine code with other classes and run for every shot of the match.
static class SharedAmmo
{
    const string Tag="[shares ";
    const float Every=0.1f,Look=1f;
    sealed class Pool{public Entity Unit;public AmmunitionContainer A,B;public int Last;}
    static readonly Dictionary<int,Pool> pools=new();
    static readonly Dictionary<int,(int a,int b)> types=new();      // unit type -> its two rounds, (0,0) = none
    static readonly List<int> gone=new();
    static IntPtr world;static EntitySet units;static float next,look;static int errors,said;static bool broken;

    // The round N of "... [shares N]", 0 when the name has no such end.
    internal static int Partner(string name)
    {
        int i=name==null?-1:name.LastIndexOf(Tag,StringComparison.Ordinal);
        return i>=0&&name.EndsWith(']')&&int.TryParse(name.AsSpan(i+Tag.Length,name.Length-i-Tag.Length-1),out int n)?n:0;
    }
    // Both counts after shots and supply since the last check: every change of either count changes the one pool. Equal counts are taken as they are.
    // A dead carrier lowers the maximum and the game cuts both counts to it: the last count is cut too, or a shot in the same tenth of a second
    // would take the cut off again (40 left, a carrier dies, the other fires: 20 and 19 are 19, not 0).
    internal static int Merge(int last,int a,int b,int max)=>a==b?a:Math.Clamp(a+b-Math.Min(last,max),0,Math.Max(0,max));

    public static void LateUpdate()
    {
        if(broken||!Runtime.InBattle||Time.unscaledTime<next)return;
        next=Time.unscaledTime+Every;
        try
        {
            var ctx=Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;if(ctx==null||ctx._isDisposed)return;
            if(world!=ctx.Pointer)
            {
                try{units?.Dispose();}catch{}
                pools.Clear();units=ctx.GetEntities().With<UnitComponent>().With<AmmunitionBoxComponent>().AsSet();world=ctx.Pointer;look=0;errors=0;
            }
            if(Time.unscaledTime>=look){look=Time.unscaledTime+Look;Find();}
            gone.Clear();
            foreach(var (key,p) in pools)
            {
                if(!p.Unit.IsAlive){gone.Add(key);continue;}
                int a=p.A.AmmoQuantity.Value,b=p.B.AmmoQuantity.Value;if(a==b){p.Last=a;continue;}
                int n=Merge(p.Last,a,b,Math.Min(p.A.MaxAmmoQuantity.Value,p.B.MaxAmmoQuantity.Value));
                if(a!=n)p.A.OverrideAmmo(n);
                if(b!=n)p.B.OverrideAmmo(n);
                if(said++<5)MelonLogger.Msg($"FA_SHARED_AMMO unit {key}: {a} and {b} of {p.Last} -> {n}");
                p.Last=n;
            }
            foreach(int key in gone)pools.Remove(key);
        }
        catch(Exception x){if(++errors<=3)MelonLogger.Warning("FA_SHARED_AMMO: "+x);if(errors>20){broken=true;MelonLogger.Error("FA_SHARED_AMMO off: too many errors");}}
    }

    static void Find()
    {
        var list=units._entities;int n=Math.Min(units.Count,list?.Length??0);
        for(int i=0;i<n;i++)
        {
            var e=list[i];if(!e.IsAlive)continue;
            int key=e.GetHashCode();if(pools.TryGetValue(key,out var old)&&old.Unit.Equals(e))continue;
            var data=NativeEcs.Read<UnitComponent>(e).UnitData;if(data==null)continue;
            if(types.TryGetValue(data.Id,out var t)&&t.a==0)continue;
            var box=NativeEcs.Read<AmmunitionBoxComponent>(e).AmmunitionBox;if(box==null||box.Count==0)continue;
            if(t.a==0)
            {
                foreach(var kv in box){int p=Partner(kv.Value?.AmmunitionInfo?.Name);if(p!=0&&box.ContainsKey(p)){t=(p,kv.Key);break;}}
                types[data.Id]=t;if(t.a==0)continue;
                MelonLogger.Msg($"FA_SHARED_AMMO unit type {data.Id} ({data.HUDName}): rounds {t.a} and {t.b} are one pool");
            }
            if(!box.ContainsKey(t.a)||!box.ContainsKey(t.b))continue;
            var a=box[t.a];var b=box[t.b];pools[key]=new Pool{Unit=e,A=a,B=b,Last=Math.Max(a.AmmoQuantity.Value,b.AmmoQuantity.Value)};
        }
    }
}
