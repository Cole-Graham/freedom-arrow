using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Missiles.Components;
using Il2CppDefaultEcs;
using MelonLoader;

namespace FreedomArrow;
// Interceptor gun target selection (Lateralus 5 Dec 2026, thread 1568104480459722894: "work out the hook for target selection", then
// "queue it up in shadow mode"). Read from GameAssembly 27085931: a gun picks its target in TargetSearchHelper.SearchForTargetsInZone ->
// TryAddTargetToCheckList (one call per candidate, 6 direct call sites, not inlined) -> TrySetTarget -> SelectTarget -> EvaluateTargets,
// and none of that asks OverkillScoringSystem.IsTargetOverkilled. The overkill flag is only computed after the target is set
// (WeaponOverkillParametersUpdate) and only blocks firing (ShootingSystem.InternalUpdate). 0.9.10 run 13: the C-RAM selected Kh-58 #2
// with overkilled=true (one PAC-3 missile incoming), turned 149 deg toward it, never fired, and reached Kh-58 #3 two seconds late.
// Rule: an interceptor gun (InterceptLeadPolicy.Gun or InterceptLead.ListedGuns) leaves out a rocket/SEAD/cruise/ballistic candidate when
// another unit's guided interceptor already covers it (IsTargetOverkilled with the firing step's arguments: ignoreOnHold, guided only,
// includeSEAD; AaCooldown's release applies because the call goes through the same postfix), unless it is a priority target, is aimed at
// the gun's own unit, or is 2 s or less from impact. The prefix only reads an immutable snapshot built in LateUpdate (AaCooldown pattern).
// Mode from spaag-weapons.json "interceptorSelectMode": "shadow" (default: count and log, change nothing), "on", "off".
// Logs: interceptor_select_metrics every 5 s (calls, interceptor-gun calls, would-skip, skipped, snapshot ms), interceptor_select_skip (first 300).
static class InterceptorSelect
{
    const float LastDitch=2f;
    sealed class Gun{public ulong Unit;public int Id;public string Name="?";}
    sealed class Missile{public float Impact;public bool Covered;public ulong Target;public int Incoming;}
    sealed class Frame{public readonly Dictionary<ulong,Gun> Guns;public readonly Dictionary<ulong,Missile> Missiles;
        public Frame(Dictionary<ulong,Gun> g,Dictionary<ulong,Missile> m){Guns=g;Missiles=m;}}
    static readonly Frame Empty=new(new(),new());
    static Frame frame=Empty;
    static string mode="shadow";static bool failed;
    static long calls,gunCalls,wouldSkip,skipped;static int reported;
    static readonly ConcurrentQueue<(ulong gun,ulong missile)> skips=new();
    static World world;static EntitySet weapons,units;static float next,nextMetrics;static double lastMs;
    static readonly Dictionary<ulong,(Gun gun,float at)> roles=new();
    [StructLayout(LayoutKind.Sequential,Pack=4)] struct NullableEntity{public byte HasValue;public byte P1,P2,P3;public int Lo,Hi;}
    static ulong Raw(NullableEntity n)=>n.HasValue==0?0:(uint)n.Lo|((ulong)(uint)n.Hi<<32);
    static ulong Key(Entity e)=>Unsafe.As<Entity,ulong>(ref e);

    public static void Install(HarmonyLib.Harmony h,string root)
    {
        try{var f=Path.Combine(root,"spaag-weapons.json");if(File.Exists(f))mode=JsonNode.Parse(File.ReadAllText(f))?["interceptorSelectMode"]?.GetValue<string>()??mode;}catch{}
        if(mode=="off"){MelonLogger.Msg("FREEDOM_ARROW_INTERCEPTOR_SELECT off (spaag-weapons.json)");return;}
        if(Unsafe.SizeOf<Entity>()!=8||Unsafe.SizeOf<NullableEntity>()!=12)throw new InvalidOperationException("Entity layout changed");
        if(!NativeEcs.Compiled<SeekerComponent>()||!NativeEcs.Compiled<UnitComponent>())throw new InvalidOperationException("component getter not compiled");
        var m=AccessTools.Method(typeof(TargetSearchHelper),"TryAddTargetToCheckList")??throw new MissingMethodException("TargetSearchHelper.TryAddTargetToCheckList");
        var p=m.GetParameters();
        if(p.Length<4||p[1].ParameterType!=typeof(Entity).MakeByRefType()||p[2].ParameterType!=typeof(Entity).MakeByRefType()||p[3].ParameterType!=typeof(bool))
            throw new InvalidOperationException("TryAddTargetToCheckList signature changed");
        h.Patch(m,prefix:new HarmonyMethod(typeof(InterceptorSelect),nameof(Before)));
        DiagnosticLog.Write("interceptor_select_installed",new{mode,lastDitchSeconds=LastDitch});
        MelonLogger.Msg($"FREEDOM_ARROW_INTERCEPTOR_SELECT installed, mode {mode}: interceptor guns leave out missiles another unit already covers");
    }

    // Runs for every candidate of every weapon search: only reads the snapshot.
    static bool Before(ref Entity __1,ref Entity __2,bool __3)
    {
        Interlocked.Increment(ref calls);
        if(failed||__3)return true;
        var f=Volatile.Read(ref frame);
        if(f.Guns.Count==0||f.Missiles.Count==0)return true;
        ulong w=Key(__1);if(!f.Guns.TryGetValue(w,out var g))return true;
        Interlocked.Increment(ref gunCalls);
        ulong t=Key(__2);if(!f.Missiles.TryGetValue(t,out var mi))return true;
        if(!mi.Covered||mi.Impact<=LastDitch||(mi.Target!=0&&mi.Target==g.Unit))return true;
        Interlocked.Increment(ref wouldSkip);
        if(skips.Count<64)skips.Enqueue((w,t));
        if(mode!="on")return true;
        Interlocked.Increment(ref skipped);
        return false;
    }

    public static void LateUpdate()
    {
        if(failed||mode=="off")return;
        if(!Runtime.IsApplied||!Conquest.Prototype.DiagnosticSceneActive){Volatile.Write(ref frame,Empty);return;}
        float now=UnityEngine.Time.time;if(now<next)return;next=now+.05f;
        var clock=Stopwatch.StartNew();
        try
        {
            var current=ShootingSystem._gameContext;
            if(current==null||current._isDisposed){Volatile.Write(ref frame,Empty);return;}
            if(world==null||world.Pointer!=current.Pointer)
            {
                try{units?.Dispose();weapons?.Dispose();}catch{}
                world=current;roles.Clear();
                units=world.GetEntities().With<UnitComponent>().AsSet();
                weapons=world.GetEntities().With<WeaponComponent>().AsSet();
            }
            var guns=new Dictionary<ulong,Gun>();var wa=weapons._entities;int wc=Math.Min(weapons.Count,wa?.Length??0);
            if(roles.Count>wc*4+1024)roles.Clear();
            for(int i=0;i<wc;i++)
            {
                var e=wa[i];ulong k=Key(e);
                if(!roles.TryGetValue(k,out var r)||now-r.at>2f){r=(Role(e),now);roles[k]=r;}
                if(r.gun!=null)guns[k]=r.gun;
            }
            var missiles=new Dictionary<ulong,Missile>();
            if(guns.Count>0)
            {
                var ua=units._entities;int uc=Math.Min(units.Count,ua?.Length??0);
                for(int i=0;i<uc&&clock.Elapsed.TotalMilliseconds<3;i++)
                {
                    var e=ua[i];
                    if(!e.IsAlive||!e.Has<UnitComponent>()||!e.Has<ShootPriorityComponent>()||!e.Has<WarheadComponent>())continue;
                    if(!AaCooldownPolicy.ProjectileType((int)NativeEcs.Read<UnitComponent>(e).UnitData.Type))continue;
                    float impact=BattleSystemHelpers.GetProjectileTimeToTarget(e);
                    if(!float.IsFinite(impact))continue;
                    var none=default(Entity);var me=e;
                    bool covered=OverkillScoringSystem.IsTargetOverkilled(ref me,true,true,ref none,false,false,true,false,false,false);
                    ulong target=0;
                    if(e.Has<SeekerComponent>())
                    {
                        target=Raw(NativeEcs.Field<SeekerComponent,NullableEntity>(e,"Target"));
                        if(target!=0)target=UnitOf(target);
                    }
                    int incoming=0;try{incoming=NativeEcs.Read<ShootPriorityComponent>(e).IncommingMissiles?.Count??0;}catch{}
                    missiles[Key(e)]=new Missile{Impact=impact,Covered=covered,Target=target,Incoming=incoming};
                }
            }
            Volatile.Write(ref frame,new Frame(guns,missiles));
            lastMs=clock.Elapsed.TotalMilliseconds;
            int n=0;
            while(n++<32&&skips.TryDequeue(out var s))
                if(reported++<300)
                {
                    guns.TryGetValue(s.gun,out var g);missiles.TryGetValue(s.missile,out var mi);
                    DiagnosticLog.Write("interceptor_select_skip",new{t=now,mode,gun=g?.Name,gunId=g?.Id,weapon=s.gun.ToString("X16"),missile=s.missile.ToString("X16"),
                        impact=mi?.Impact,incoming=mi?.Incoming,applied=mode=="on"});
                }
            if(now>=nextMetrics)
            {
                nextMetrics=now+5;
                DiagnosticLog.Write("interceptor_select_metrics",new{t=now,mode,calls=Interlocked.Read(ref calls),interceptorGunCalls=Interlocked.Read(ref gunCalls),
                    wouldSkip=Interlocked.Read(ref wouldSkip),skipped=Interlocked.Read(ref skipped),guns=guns.Count,missiles=missiles.Count,
                    covered=missiles.Values.Count(x=>x.Covered),snapshotMs=Math.Round(lastMs,3)});
            }
        }
        catch(Exception e)
        {
            failed=true;Volatile.Write(ref frame,Empty);
            DiagnosticLog.Write("interceptor_select_failed",new{error=e.ToString(),fallback="native target selection"});
            MelonLogger.Error("FREEDOM_ARROW_INTERCEPTOR_SELECT_FAILED: native target selection. "+e.Message);
        }
    }
    // A seeker's target can be a unit or one of its parts; compare by owning unit where the entity is a weapon/turret child.
    static ulong UnitOf(ulong target)=>target;
    static Gun Role(Entity e)
    {
        if(!e.IsAlive||!e.Has<WeaponComponent>())return null;
        var w=NativeEcs.Read<WeaponComponent>(e);var info=w?.WeaponInfo;var ammo=w?.SelectedAmmunition;
        if(info==null)return null;
        bool gun=InterceptLead.ListedGuns.Contains(info.Id)||ammo!=null&&InterceptLeadPolicy.Gun((int)info.Type,info.IsRadarDependent,
            (int)ammo.TrajectoryType,(int)ammo.Seeker,(long)ammo.TargetType);
        if(!gun)return null;
        var unit=w.GetUnitEntity();if(!unit.IsAlive)return null;
        return new Gun{Unit=Key(unit),Id=info.Id,Name=info.HUDName};
    }
}
