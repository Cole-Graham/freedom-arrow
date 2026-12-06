using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Missiles;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Client.Ecs.Render.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// PAC-3 missile deconfliction (Lateralus 5 Dec 2026 18:5x, thread 1568104480459722894: "when a SEAD missile gets into range of multiple PAC's
// within a short window, they will both fire at the same SEAD missile ... make PAC's who have fired missiles at the same target, actively search
// for other targets to switch that missile to"; "build it straight on"; "it should only apply to missile intercepts, not to planes").
// Read from GameAssembly 27085931: each launcher's own TargetSearchHelper.RedirectMissiles (0x8ABB60, called from SearchForTargetsInZone)
// already moves that launcher's guided missiles between the targets it tracks (ActiveGuidanceComponent.ChangeMissileTarget, then
// OverkillScoringSystem.RemoveMissileScore for the old target), but it only counts its own missiles, so two batteries never split.
// Here, every 0.1 s: for each SEAD/cruise/ballistic missile with interceptor missiles from two or more different units steering at it, each
// Patriot missile except the one that arrives first (distance / measured speed) moves to another missile target that its own launcher tracks,
// that no interceptor is flying at yet and that is inside the missile's seeker cone (MissilesHelper.IsTargetWithinSeekerFOV). The move is the
// game's own: ChangeMissileTarget + RemoveMissileScore on the launcher, and the seeker target (NativeEcs.RetargetMissile, as SeadRetarget).
// One switch per missile. Aircraft targets are never touched, as the original or the new target. No free target: the missile keeps its target.
// Logs: missile_deconflict_switch (each switch), missile_deconflict_metrics every 5 s (shared targets seen, switches, no-alternative counts).
static class MissileDeconflict
{
    const float Period=0.1f;const int MaxLog=300;
    [StructLayout(LayoutKind.Sequential,Pack=4)] struct NullableEntity{public byte HasValue;public byte P1,P2,P3;public int Lo,Hi;}
    sealed class Shot{public Entity Missile,Launcher,Target;public ulong Unit;public bool Patriot;public float Eta,Speed;}
    static World world;static EntitySet launchers,projectiles;const float Reach=2f;static bool failed;static float next,nextMetrics;static int logged;
    static long shared,switches,noAlternative,notFirst;
    // What the scan saw since the last metrics line (dev.23 test showed 0 shared targets; these say why).
    static int maxLaunchersGuiding,maxGuided,maxOnMissileTargets,maxNonMissileTargets,maxPerTarget,maxUnitsPerTarget;
    static readonly Dictionary<ulong,(Vector3 pos,float t)> lastPos=new();
    static readonly HashSet<ulong> switched=new();
    static ulong Key(Entity e)=>Unsafe.As<Entity,ulong>(ref e);

    public static void Install()
    {
        if(Unsafe.SizeOf<Entity>()!=8)throw new InvalidOperationException("Entity layout changed");
        if(!NativeEcs.Compiled<ActiveGuidanceComponent>()||!NativeEcs.Compiled<SeekerComponent>())throw new InvalidOperationException("component getter not compiled");
        MelonLogger.Msg("FREEDOM_ARROW_MISSILE_DECONFLICT installed: a Patriot missile that shares a missile target with another unit's interceptor and would arrive later switches to a free missile within 2 s of flight in its seeker cone (never aircraft)");
        DiagnosticLog.Write("missile_deconflict_installed",new{period=Period});
    }

    static bool Projectile(Entity e)=>e.IsAlive&&e.Has<UnitComponent>()&&AaCooldownPolicy.ProjectileType((int)NativeEcs.Read<UnitComponent>(e).UnitData.Type);
    static object Side(Entity e){try{return NativeEcs.Read<UnitComponent>(e).Owner?.TeamSide;}catch{return null;}}
    static bool IsPatriot(WeaponComponent w){var i=w?.WeaponInfo;return i!=null&&(i.Id==2900032||(i.Name??"").IndexOf("Patriot",StringComparison.OrdinalIgnoreCase)>=0);}

    public static void LateUpdate()
    {
        if(failed)return;
        if(!Runtime.IsApplied||!Conquest.Prototype.DiagnosticSceneActive)return;
        float now=Time.time;if(now<next)return;next=now+Period;
        try
        {
            var current=ShootingSystem._gameContext;
            if(current==null||current._isDisposed)return;
            if(world==null||world.Pointer!=current.Pointer)
            {
                try{launchers?.Dispose();projectiles?.Dispose();}catch{}
                world=current;lastPos.Clear();switched.Clear();
                launchers=world.GetEntities().With<ActiveGuidanceComponent>().With<WeaponComponent>().AsSet();
                projectiles=world.GetEntities().With<UnitComponent>().With<ShootPriorityComponent>().AsSet();
            }
            // Every guided interceptor missile in flight, grouped by its missile target.
            var byTarget=new Dictionary<ulong,List<Shot>>();var guidance=new Dictionary<ulong,ActiveGuidanceComponent>();
            var seenMissiles=new HashSet<ulong>();int guiding=0,guided=0,onMissile=0,nonMissile=0;
            var la=launchers._entities;int lc=Math.Min(launchers.Count,la?.Length??0);
            for(int i=0;i<lc;i++)
            {
                var l=la[i];if(!l.IsAlive||!l.Has<ActiveGuidanceComponent>()||!l.Has<WeaponComponent>())continue;
                var g=NativeEcs.Read<ActiveGuidanceComponent>(l);var all=g?.GetAllMissiles();if(all==null||all.Length==0)continue;
                var w=NativeEcs.Read<WeaponComponent>(l);var unit=w.GetUnitEntity();bool patriot=IsPatriot(w);
                guidance[Key(l)]=g;guiding++;guided+=all.Length;
                foreach(var m0 in all)
                {
                    var m=m0;if(!m.IsAlive||!m.Has<ViewComponent>()||!g.DoesMissileHaveTarget(ref m))continue;
                    var t=g.GetMissileTarget(ref m);if(!Projectile(t)||!t.Has<ViewComponent>()){nonMissile++;continue;}
                    onMissile++;
                    ulong mk=Key(m);seenMissiles.Add(mk);
                    var mp=NativeEcs.Read<ViewComponent>(m).transform.position;var tp=NativeEcs.Read<ViewComponent>(t).transform.position;
                    float speed=0;if(lastPos.TryGetValue(mk,out var lp)&&now>lp.t)speed=Vector3.Distance(mp,lp.pos)/(now-lp.t);
                    lastPos[mk]=(mp,now);
                    float eta=speed>1?Vector3.Distance(mp,tp)/speed:float.MaxValue;
                    ulong tk=Key(t);if(!byTarget.TryGetValue(tk,out var list))byTarget[tk]=list=new();
                    list.Add(new Shot{Missile=m,Launcher=l,Target=t,Unit=Key(unit),Patriot=patriot,Eta=eta,Speed=speed});
                }
            }
            foreach(var k in lastPos.Keys.Where(k=>!seenMissiles.Contains(k)).ToList())lastPos.Remove(k);
            maxLaunchersGuiding=Math.Max(maxLaunchersGuiding,guiding);maxGuided=Math.Max(maxGuided,guided);
            maxOnMissileTargets=Math.Max(maxOnMissileTargets,onMissile);maxNonMissileTargets=Math.Max(maxNonMissileTargets,nonMissile);
            foreach(var l2 in byTarget.Values){maxPerTarget=Math.Max(maxPerTarget,l2.Count);maxUnitsPerTarget=Math.Max(maxUnitsPerTarget,l2.Select(x=>x.Unit).Distinct().Count());}
            // Shared targets: interceptors from two or more units.
            // dev.25 test: adding the new target to byTarget inside this loop threw 'Collection was modified' after the first switch and
            // turned the module off for the session. New targets go to a separate claimed set.
            var claimed=new HashSet<ulong>();
            foreach(var (tk,list) in byTarget.ToList())
            {
                if(list.Select(s=>s.Unit).Distinct().Count()<2)continue;
                shared++;
                var first=list.OrderBy(s=>s.Eta).First();
                foreach(var s in list)
                {
                    if(s==first||!s.Patriot||s.Unit==first.Unit||s.Eta==float.MaxValue||first.Eta==float.MaxValue)continue;   // both speeds measured (one tick after launch)
                    ulong mk=Key(s.Missile);if(switched.Contains(mk))continue;
                    notFirst++;
                    var g=guidance[Key(s.Launcher)];
                    // Lateralus 5 Dec 19:5x ("widen it to within 2s of flight"): the launcher's own tracked targets were only the shared one (dev.24:
                    // 20 checks, 0 alternatives). Candidates are now any missile of the same side as the old target that no interceptor is chasing,
                    // inside this missile's seeker cone and within 2 s of flight at its measured speed.
                    var mpos=NativeEcs.Read<ViewComponent>(s.Missile).transform.position;float reach=s.Speed*Reach;
                    var enemy=Side(s.Target);
                    Entity best=default;float bestAngle=float.MaxValue,bestDist=0;
                    var pa=projectiles._entities;int pc=Math.Min(projectiles.Count,pa?.Length??0);
                    for(int j=0;j<pc;j++)
                    {
                        var a=pa[j];ulong ak=Key(a);if(ak==tk||byTarget.ContainsKey(ak)||claimed.Contains(ak)||!Projectile(a)||!a.Has<ViewComponent>())continue;
                        if(enemy!=null&&!Equals(Side(a),enemy))continue;   // boxed TeamSide: compare by value
                        float d=Vector3.Distance(mpos,NativeEcs.Read<ViewComponent>(a).transform.position);if(d>reach)continue;
                        var m=s.Missile;
                        if(!MissilesHelper.IsTargetWithinSeekerFOV(ref m,ref a,out float angle))continue;
                        if(angle<bestAngle){bestAngle=angle;best=a;bestDist=d;}
                    }
                    if(bestAngle==float.MaxValue){noAlternative++;continue;}
                    var missile=s.Missile;var old=s.Target;
                    g.ChangeMissileTarget(ref missile,ref best);
                    OverkillScoringSystem.RemoveMissileScore(ref missile,ref old);
                    NativeEcs.RetargetMissile(missile,best);
                    switched.Add(mk);switches++;
                    claimed.Add(Key(best));
                    if(logged++<MaxLog)DiagnosticLog.Write("missile_deconflict_switch",new{t=now,missile=mk.ToString("X16"),launcherUnit=s.Unit.ToString("X16"),
                        oldTarget=tk.ToString("X16"),newTarget=Key(best).ToString("X16"),angle=bestAngle,distance=bestDist,reach,etaThis=s.Eta,etaFirst=first.Eta,firstUnit=first.Unit.ToString("X16"),interceptorsOnOld=list.Count});
                }
            }
            if(now>=nextMetrics)
            {
                nextMetrics=now+5;
                DiagnosticLog.Write("missile_deconflict_metrics",new{t=now,sharedTargetChecks=shared,laterPatriotMissiles=notFirst,switches,noAlternative,tracked=lastPos.Count,
                    maxLaunchersGuiding,maxGuidedMissiles=maxGuided,maxOnMissileTargets,maxOnAircraftOrOther=maxNonMissileTargets,maxInterceptorsOnOneTarget=maxPerTarget,maxUnitsOnOneTarget=maxUnitsPerTarget});
                maxLaunchersGuiding=maxGuided=maxOnMissileTargets=maxNonMissileTargets=maxPerTarget=maxUnitsPerTarget=0;
            }
        }
        catch(Exception e)
        {
            failed=true;
            DiagnosticLog.Write("missile_deconflict_failed",new{error=e.ToString(),fallback="vanilla missile guidance"});
            MelonLogger.Error("FREEDOM_ARROW_MISSILE_DECONFLICT_FAILED: vanilla missile guidance for this session. "+e.Message);
        }
    }
    public static void SceneChanged(){try{launchers?.Dispose();projectiles?.Dispose();}catch{}launchers=null;projectiles=null;world=null;lastPos.Clear();switched.Clear();}
}
