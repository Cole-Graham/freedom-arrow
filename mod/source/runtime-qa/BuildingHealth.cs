using System.Text.Json.Nodes;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppDefaultEcs;
using MelonLoader;
namespace FreedomArrow;
// Building health x2 (Lateralus 6 Dec 2026 19:4x PST, thread Lateralus: option A "double building health", reply "ok queue up A").
// BA 27085931: BuildingService.InitBuildingSegment gives each building segment HealthComponent(maxHealth = BuildingInitializer.Durability).
// ShellHitSystem.DamageBuilding takes BaseDamage x HealthAOE modifier (x DoT) minus BuildingDamageThreshold (5) off it per hit and destroys the
// building at 0. Doubling _health/MaxHealth/HalfHealth once per map halves building damage after the threshold; the damage pool for soldiers
// inside is unchanged. No Harmony hook: one pass over BuildingService.Buildings when the service reports IsInitialized, per game world.
// game-config.json "BuildingHealthMultiplier" (1 or missing = vanilla). docs/engine/buildings.md.
static class BuildingHealth
{
    const int MaxLog=20;
    static float mult=1;static bool off;static int logged;static float next;
    static System.IntPtr doneWorld;
    public static void Install(string root)
    {
        mult=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"game-config.json")))?["BuildingHealthMultiplier"]?.GetValue<float>()??1;
        if(!(mult>=1&&mult<=10))throw new InvalidDataException("BuildingHealthMultiplier out of range");
        MelonLogger.Msg($"FREEDOM_ARROW_BUILDING_HEALTH installed: no hooks; building health x{mult} once per map (BuildingService.Buildings)");
        DiagnosticLog.Write("building_health_installed",new{mult});
    }
    public static void SceneChanged(){doneWorld=System.IntPtr.Zero;}
    public static void LateUpdate()
    {
        if(off||mult==1||!Runtime.IsApplied)return;
        float now=UnityEngine.Time.unscaledTime;if(now<next)return;next=now+1;
        try
        {
            var world=ShootingSystem._gameContext;if(world==null||world._isDisposed||world.Pointer==doneWorld)return;
            var svc=ShellHitSystem._buildingService;if(svc==null||!svc.IsInitialized||svc.Buildings==null)return;
            int n=0,skipped=0;float sumBefore=0,sumAfter=0;
            foreach(var kv in svc.Buildings)
            {
                if(!svc.TryGetBuildingEntityById(kv.Key,out var e)||!e.IsAlive||!e.Has<HealthComponent>()){skipped++;continue;}
                float max=NativeEcs.Field<HealthComponent,float>(e,"MaxHealth"),hp=NativeEcs.Field<HealthComponent,float>(e,"_health");
                NativeEcs.WriteField<HealthComponent,float>(e,"MaxHealth",max*mult);
                NativeEcs.WriteField<HealthComponent,float>(e,"HalfHealth",max*mult*0.5f);
                NativeEcs.WriteField<HealthComponent,float>(e,"_health",hp*mult);
                n++;sumBefore+=max;sumAfter+=max*mult;
                if(logged<MaxLog){logged++;DiagnosticLog.Write("building_health",new{id=kv.Key,max,hp,newMax=max*mult});}
            }
            doneWorld=world.Pointer;
            MelonLogger.Msg($"FREEDOM_ARROW_BUILDING_HEALTH x{mult}: {n} building segments ({skipped} skipped), average max health {(n>0?sumBefore/n:0):0.#} -> {(n>0?sumAfter/n:0):0.#}");
            DiagnosticLog.Write("building_health_applied",new{mult,segments=n,skipped,avgBefore=n>0?sumBefore/n:0,avgAfter=n>0?sumAfter/n:0});
        }
        catch(System.Exception x){off=true;DiagnosticLog.Write("building_health_failed",new{error=x.ToString(),fallback="vanilla building health"});MelonLogger.Error("FREEDOM_ARROW_BUILDING_HEALTH_FAILED: off for this session, vanilla building health. "+x.Message);}
    }
}
