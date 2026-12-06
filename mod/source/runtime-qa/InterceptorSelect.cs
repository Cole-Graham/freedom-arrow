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
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppDefaultEcs;
using MelonLoader;

namespace FreedomArrow;
// Interceptor gun target selection (Lateralus 5 Dec 2026, thread 1568104480459722894: "work out the hook for target selection", then
// "queue it up in shadow mode"; after dev.18, "redo the hook and queue it for dev.19"). Read from GameAssembly 27085931: a gun picks its target in
// TargetSearchHelper.SearchForTargetsInZone -> TryAddTargetToCheckList (one call per candidate) -> SelectTarget -> EvaluateTargets, and none of
// that asks OverkillScoringSystem.IsTargetOverkilled. 0.9.10 run 13: the C-RAM selected Kh-58 #2 with overkilled=true (one PAC-3 missile
// incoming), turned 149 deg toward it, never fired, and reached Kh-58 #3 two seconds late.
// dev.18 put a Harmony prefix on TryAddTargetToCheckList itself (11 args: in Entity x3, in Vector3 x2, floats). With that detour installed no
// weapon of any kind acquired a target (Lateralus 23:18 log: Patriot 319 and C-RAM 297 samples with no target, Growlers 3.1 km away; Osama: LY-1
// and JRVG silent), although the prefix always returned true. Never patch that method again.
// Now: a postfix on BattleSystemHelpers.GetAmmoShootingDistance(Entity unit, Entity target, Ammunitions ammo), the method HeliRange has
// postfixed in every build since 0.9.4. TryAddTargetToCheckList (0x8AECB0) calls it per candidate and ammo at 0x8AF20F and skips the ammo when
// distance > range (comiss xmm6,xmm0; ja 0x8AF170), so a range of 0 leaves the missile out of the candidate list for that gun's ammo.
// The same range also gates firing, so a gun already on a missile lets it go once another unit covers it.
// Rule: an interceptor gun (InterceptLeadPolicy.Gun or InterceptLead.ListedGuns; matched by unit + selected ammo ID) leaves out a
// rocket/SEAD/cruise/ballistic target when another unit's guided interceptor already covers it (IsTargetOverkilled with the firing step's
// arguments: ignoreOnHold, guided only, includeSEAD), unless it is aimed at the gun's own unit or is 2 s or less from impact.
// The postfix only reads an immutable snapshot built in LateUpdate (AaCooldown pattern).
// Mode from spaag-weapons.json "interceptorSelectMode": "shadow" (count and log, change nothing), "on", "off" (not installed).
// "on" since 5 Dec 18:1x (Lateralus: "lets turn it on and do a real test, but also add the killer to the logs").
// Logs: interceptor_select_metrics every 5 s (calls, interceptor-gun calls, would-skip, skipped, snapshot ms), interceptor_select_skip (first 300), interceptor_select_outcome (what each would-skip missile did and what killed it, first 300).
static class InterceptorSelect
{
    // Lateralus 5 Dec 17:3x ("ok set the margin to 0.7 and keep it on shadow"): 2 s never let the rule act for the C-RAM; in the dev.20 Dam runs
    // every C-RAM missile engagement was 0.41-1.22 s from the C-RAM (median 0.82). Trade-off: the C-RAM needs ~1.1-1.3 s to aim, so a skipped
    // missile the cover then misses cannot be taken back. interceptor_select_outcome records what each would-skip missile did.
    const float LastDitch=0.7f;
    sealed class Gun{public ulong Unit;public int Id;public string Name="?";public HashSet<int> Ammo=new();}
    sealed class Missile{public float Impact;public bool Covered;public ulong Target;public int Incoming;}
    sealed class Frame{public readonly Dictionary<ulong,Gun> Guns;public readonly Dictionary<ulong,Missile> Missiles;
        public Frame(Dictionary<ulong,Gun> g,Dictionary<ulong,Missile> m){Guns=g;Missiles=m;}}
    static readonly Frame Empty=new(new(),new());
    static Frame frame=Empty;
    static string mode="shadow";static bool failed;
    static long calls,gunCalls,wouldSkip,skipped;static int probeErrors;static int reported;
    static readonly ConcurrentQueue<(ulong gun,ulong missile)> skips=new();
    // Would-skip missiles followed to their end: target unit, its health at the first skip, the gun's unit.
    static readonly Dictionary<ulong,(ulong target,float hp,ulong gunUnit,float at,float impact)> watch=new();static int outcomes;
    // Killer of each watched missile (Lateralus 5 Dec 18:1x "add the killer to the logs"): every real hit on a watched missile, from
    // CombatHooks.QueueCrit (the same call that writes the shot log's hit lines). Last covering-missile count seen before it vanished.
    sealed class Fate{public int Hits;public int KillerAmmo;public string KillerName;public float KillerAt=-1;public int LastIncoming=-1;public float LastImpact=-1;}
    static readonly Dictionary<ulong,Fate> fates=new();static readonly object fateLock=new();
    public static void RealHit(Entity target,Il2CppBrokenArrow.DataBase.Models.Ammunitions a,float damage)
    {
        if(failed||a==null)return;
        try
        {
            ulong k=Key(target);
            lock(fateLock)
            {
                if(!fates.TryGetValue(k,out var f))return;
                float hp=target.IsAlive&&target.Has<HealthComponent>()?NativeEcs.Field<HealthComponent,float>(target,"_health"):0f;
                f.Hits++;
                if(f.KillerAmmo==0&&damage>=hp-1e-3f){f.KillerAmmo=a.Id;f.KillerName=a.Name;f.KillerAt=UnityEngine.Time.time;}
            }
        }
        catch{}
    }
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
        var m=AccessTools.Method(typeof(BattleSystemHelpers),"GetAmmoShootingDistance")??throw new MissingMethodException("BattleSystemHelpers.GetAmmoShootingDistance");
        var p=m.GetParameters();
        if(p.Length!=3||p[0].ParameterType!=typeof(Entity)||p[1].ParameterType!=typeof(Entity)||p[2].ParameterType!=typeof(Ammunitions)||m.ReturnType!=typeof(float))
            throw new InvalidOperationException("GetAmmoShootingDistance signature changed");
        h.Patch(m,postfix:new HarmonyMethod(typeof(InterceptorSelect),nameof(RangeAfter)){priority=Priority.Last});
        DiagnosticLog.Write("interceptor_select_installed",new{mode,lastDitchSeconds=LastDitch});
        MelonLogger.Msg($"FREEDOM_ARROW_INTERCEPTOR_SELECT installed on GetAmmoShootingDistance, mode {mode}: interceptor guns leave out missiles another unit already covers");
    }

    // Runs for every range check of every weapon (candidate search and firing): only reads the snapshot.
    public static void RangeAfter(Entity __0,Entity __1,Ammunitions __2,ref float __result)
    {
        Interlocked.Increment(ref calls);
        if(failed||__result<=0)return;
        var f=Volatile.Read(ref frame);
        if(f.Guns.Count==0||f.Missiles.Count==0||__2==null)return;
        ulong u=Key(__0);if(!f.Guns.TryGetValue(u,out var g))return;
        int ammo=__2.Id;if(!g.Ammo.Contains(ammo))return;
        Interlocked.Increment(ref gunCalls);
        ulong t=Key(__1);if(!f.Missiles.TryGetValue(t,out var mi))return;
        if(!mi.Covered||mi.Impact<=LastDitch||(mi.Target!=0&&mi.Target==u))return;
        Interlocked.Increment(ref wouldSkip);
        if(skips.Count<64)skips.Enqueue((u,t));
        if(mode!="on")return;
        Interlocked.Increment(ref skipped);
        __result=0;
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
                if(r.gun==null)continue;
                // One entry per unit (the hook sees the unit and the ammo, not the weapon); merge the unit's interceptor guns.
                if(!guns.TryGetValue(r.gun.Unit,out var u))guns[r.gun.Unit]=u=new Gun{Unit=r.gun.Unit,Id=r.gun.Id,Name=r.gun.Name};
                u.Ammo.UnionWith(r.gun.Ammo);
            }
            var missiles=new Dictionary<ulong,Missile>();
            if(guns.Count>0)
            {
                var ua=units._entities;int uc=Math.Min(units.Count,ua?.Length??0);
                for(int i=0;i<uc&&clock.Elapsed.TotalMilliseconds<3;i++)
                {
                    var e=ua[i];
                    if(!e.IsAlive||!e.Has<UnitComponent>()||!e.Has<ShootPriorityComponent>()||!e.Has<WarheadComponent>()||!e.Has<HealthComponent>())continue;
                    if(!AaCooldownPolicy.ProjectileType((int)NativeEcs.Read<UnitComponent>(e).UnitData.Type))continue;
                    float impact=BattleSystemHelpers.GetProjectileTimeToTarget(e);
                    if(!float.IsFinite(impact))continue;
                    var none=default(Entity);var me=e;
                    // dev.19 test (Lateralus 5 Dec 23:49): IsTargetOverkilled threw 'entity does not have HealthComponent' on a projectile
                    // and the whole module turned itself off. The Has check above covers that; one bad projectile now only skips itself.
                    bool covered;
                    try{covered=OverkillScoringSystem.IsTargetOverkilled(ref me,true,true,ref none,false,false,true,false,false,false);}
                    catch(Exception x){if(probeErrors++<5)DiagnosticLog.Write("interceptor_select_probe_error",new{t=now,error=x.Message});continue;}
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
            {
                if(!watch.ContainsKey(s.missile)&&watch.Count<256&&missiles.TryGetValue(s.missile,out var wm)){watch[s.missile]=(wm.Target,Hp(wm.Target),s.gun,now,wm.Impact);lock(fateLock)fates[s.missile]=new Fate();}
                if(reported++<300)
                {
                    guns.TryGetValue(s.gun,out var g);missiles.TryGetValue(s.missile,out var mi);
                    DiagnosticLog.Write("interceptor_select_skip",new{t=now,mode,gun=g?.Name,gunId=g?.Id,unit=s.gun.ToString("X16"),missile=s.missile.ToString("X16"),
                        impact=mi?.Impact,incoming=mi?.Incoming,applied=mode=="on"});
                }
            }
            // A would-skip missile that has left the snapshot is gone (hit, intercepted or fell short): log its target's health now.
            if(watch.Count>0)
                foreach(var k in watch.Keys.ToList())
                {
                    if(missiles.TryGetValue(k,out var still)){lock(fateLock)if(fates.TryGetValue(k,out var sf)){sf.LastIncoming=still.Incoming;sf.LastImpact=still.Impact;}continue;}
                    var w=watch[k];watch.Remove(k);float hp=Hp(w.target);
                    Fate fate;lock(fateLock){fates.TryGetValue(k,out fate);fates.Remove(k);}fate??=new Fate();
                    guns.TryGetValue(w.gunUnit,out var wg);
                    string killer=fate.KillerAmmo==0?"none seen (reached its target, fell short or no logged hit)":wg!=null&&wg.Ammo.Contains(fate.KillerAmmo)?"skipping gun's own ammo":"other weapon";
                    if(outcomes++<300)DiagnosticLog.Write("interceptor_select_outcome",new{t=now,mode,missile=k.ToString("X16"),target=w.target.ToString("X16"),
                        hpAtSkip=w.hp,hpNow=hp,targetDamaged=w.hp>=0&&hp<w.hp,gunUnit=w.gunUnit.ToString("X16"),gunUnitHp=Hp(w.gunUnit),firstSkipAt=w.at,impactAtSkip=w.impact,trackedSeconds=now-w.at,
                        killer,killerAmmoId=fate.KillerAmmo,killerAmmo=fate.KillerName,killedAt=fate.KillerAt,hitsTaken=fate.Hits,coveringMissilesLastSeen=fate.LastIncoming,impactLastSeen=fate.LastImpact});
                }
            if(now>=nextMetrics)
            {
                nextMetrics=now+5;
                DiagnosticLog.Write("interceptor_select_metrics",new{t=now,mode,calls=Interlocked.Read(ref calls),interceptorGunCalls=Interlocked.Read(ref gunCalls),
                    wouldSkip=Interlocked.Read(ref wouldSkip),skipped=Interlocked.Read(ref skipped),guns=guns.Count,missiles=missiles.Count,
                    covered=missiles.Values.Count(x=>x.Covered),probeErrors,snapshotMs=Math.Round(lastMs,3)});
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
    // Health of a unit by raw entity key; -1 if unknown, 0 if the entity is gone.
    static float Hp(ulong raw)
    {
        if(raw==0)return -1f;
        try{var e=Unsafe.As<ulong,Entity>(ref raw);if(!e.IsAlive)return 0f;return e.Has<HealthComponent>()?NativeEcs.Field<HealthComponent,float>(e,"_health"):-1f;}catch{return -1f;}
    }
    static Gun Role(Entity e)
    {
        if(!e.IsAlive||!e.Has<WeaponComponent>())return null;
        var w=NativeEcs.Read<WeaponComponent>(e);var info=w?.WeaponInfo;var ammo=w?.SelectedAmmunition;
        if(info==null)return null;
        bool gun=InterceptLead.ListedGuns.Contains(info.Id)||ammo!=null&&InterceptLeadPolicy.Gun((int)info.Type,info.IsRadarDependent,
            (int)ammo.TrajectoryType,(int)ammo.Seeker,(long)ammo.TargetType);
        if(!gun)return null;
        var unit=w.GetUnitEntity();if(!unit.IsAlive)return null;
        var g=new Gun{Unit=Key(unit),Id=info.Id,Name=info.HUDName};if(ammo!=null)g.Ammo.Add(ammo.Id);return g;
    }
}
