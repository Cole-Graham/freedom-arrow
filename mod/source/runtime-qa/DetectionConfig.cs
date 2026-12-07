using System.Text.Json;
using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.Systems;
using MelonLoader;
namespace FreedomArrow;
// Writes FogOfWarConfig values before the battle systems copy them, whenever the tables applied.
static class DetectionConfig
{
    const int Forest=2,Buildings=3;
    static DetectionSettings target,vanilla;
    static float startingPoints;
    static float? originalPoints;
    static (int ground,int lowHeli)? originalCargoKill;
    static int? originalCollapseKill;static int collapseKill;
    static float buildingFloor,buildingPerSoldier;
    static (float floor,float perSoldier)? originalBuilding;
    static float minorMobility;
    static float? originalMinorMobility;
    // Suppression move speed (Lateralus batch, 8 November 2026): Buff Config StressModifiers[Shocked/Panicked].MovementSpeedMultiplier, vanilla 0.6 / 0.2.
    static float shockedSpeed,panickedSpeed;
    static (float shocked,float panicked)? originalStressSpeed;
    // Flare re-roll cap (Lateralus batch, 9 November 2026): BattleSystemSettings.MAX_FLARES_COUNT_MISSILE_REROLL, vanilla 1.
    // A missile re-rolls at each new flare; this is how many burning flares that re-roll counts (MissileHitChance.cs).
    static int flareRerollCap;
    static int? originalFlareRerollCap;
    // Stress recovery (Lateralus 17 Nov 2026, thread 1571554273639006392: "increase recovery time from max stress from 44 seconds to around 1:15"):
    // BuffConfig.StressRecoveryMultiplier, vanilla 1. Each quiet second StressSystem removes floor(seconds since the last stress) x multiplier + 1
    // (docs/engine/stress.md); 0.33 empties a full 1000 bar in 75 s (panicked to shocked 32 s, to calm 52 s). StressSystem copies the value
    // in its constructor (_stressRecoveryMultiplayer), so it is written here, before the battle systems are built.
    static float stressRecovery;
    static float? originalStressRecovery;
    // No stress protection in the open (Osama 18 Nov 2026 15:4x PST, thread 1567745029781454889: "remove the panicked cover too. All infantry in
    // the open don't receive cover"). ShellHitSystem.DealUnitDamage scales each hit on infantry outside buildings and vehicles by
    // g + (1-g) x IgnoreCover, g = InfantryDmgModFloor + InfantryDmgModPerSoldier x soldiers alive from this row (vanilla Calm and Shocked
    // 0.36/0.02, Panicked 0.10/0.10). 1/0 on all three levels makes g 1: full damage whatever the stress and squad size.
    static float openFloor,openPerSoldier;
    static (float floor,float perSoldier)[] originalOpen;
    static void WriteBuildings()
    {
        var b=GameConfig.Instance?.BuildingsConfig??throw new InvalidDataException("Buildings config missing");
        originalBuilding??=(b.DamageModifierFloor,b.DamageModifierPerSoldier);
        (b.DamageModifierFloor,b.DamageModifierPerSoldier)=Runtime.IsApplied?(buildingFloor,buildingPerSoldier):originalBuilding.Value;
        MelonLogger.Msg($"FREEDOM_ARROW_BUILDING_DAMAGE floor {b.DamageModifierFloor} perSoldier {b.DamageModifierPerSoldier}");
        // Yellow mobility crit speed. The battle systems keep this same config object.
        var buff=GameConfig.Instance.BuffConfig??throw new InvalidDataException("Buff config missing");
        originalMinorMobility??=buff.MinorMobilityMultiplier;
        buff.MinorMobilityMultiplier=Runtime.IsApplied?minorMobility:originalMinorMobility.Value;
        MelonLogger.Msg($"FREEDOM_ARROW_YELLOW_MOBILITY speed {buff.MinorMobilityMultiplier} turn {buff.MinorMobilityMultiplierRotation}");
        var shocked=buff.StressModifiers[StressLevel.Shocked];var panicked=buff.StressModifiers[StressLevel.Panicked];
        originalStressSpeed??=(shocked.MovementSpeedMultiplier,panicked.MovementSpeedMultiplier);
        (shocked.MovementSpeedMultiplier,panicked.MovementSpeedMultiplier)=Runtime.IsApplied?(shockedSpeed,panickedSpeed):originalStressSpeed.Value;
        MelonLogger.Msg($"FREEDOM_ARROW_STRESS_SPEED shocked {shocked.MovementSpeedMultiplier} panicked {panicked.MovementSpeedMultiplier}");
        originalStressRecovery??=buff.StressRecoveryMultiplier;
        buff.StressRecoveryMultiplier=Runtime.IsApplied?stressRecovery:originalStressRecovery.Value;
        MelonLogger.Msg($"FREEDOM_ARROW_STRESS_RECOVERY multiplier {buff.StressRecoveryMultiplier} (vanilla {originalStressRecovery})");
        var levels=new[]{StressLevel.Calm,StressLevel.Shocked,StressLevel.Panicked};
        originalOpen??=levels.Select(l=>(buff.StressModifiers[l].InfantryDmgModFloor,buff.StressModifiers[l].InfantryDmgModPerSoldier)).ToArray();
        for(int i=0;i<levels.Length;i++)
        {
            var m=buff.StressModifiers[levels[i]];
            (m.InfantryDmgModFloor,m.InfantryDmgModPerSoldier)=Runtime.IsApplied?(openFloor,openPerSoldier):originalOpen[i];
        }
        MelonLogger.Msg("FREEDOM_ARROW_OPEN_DAMAGE "+string.Join(" ",levels.Select(l=>$"{l} {buff.StressModifiers[l].InfantryDmgModFloor}+{buff.StressModifiers[l].InfantryDmgModPerSoldier}/soldier")));
        var battle=GameConfig.Instance.BattleSystemSettings??throw new InvalidDataException("Battle system settings missing");
        originalFlareRerollCap??=battle.MAX_FLARES_COUNT_MISSILE_REROLL;
        battle.MAX_FLARES_COUNT_MISSILE_REROLL=Runtime.IsApplied?flareRerollCap:originalFlareRerollCap.Value;
        MelonLogger.Msg($"FREEDOM_ARROW_FLARE_REROLL_CAP {battle.MAX_FLARES_COUNT_MISSILE_REROLL} (initial roll {battle.MAX_FLARES_COUNT_MISSILE_INITIAL})");
    }
    static void Log(string stage,object data)=>MelonLogger.Msg("FREEDOM_ARROW_DETECTION "+stage+" "+JsonSerializer.Serialize(data));
    public static void Install(HarmonyLib.Harmony harmony,string root)
    {
        target=DetectionSettings.Parse(File.ReadAllText(Path.Combine(root,"detection-config.json")));
        harmony.Patch(AccessTools.Method(typeof(EcsLoader),"InitBattleSequentialSystem"),
            prefix:new HarmonyMethod(typeof(DetectionConfig),nameof(Before)),postfix:new HarmonyMethod(typeof(DetectionConfig),nameof(After)));
        var game=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"game-config.json")));
        startingPoints=game["DefaultPlayerMoney"].GetValue<float>();
        if(!(startingPoints>=0&&startingPoints<=5000))throw new InvalidDataException("DefaultPlayerMoney out of range");
        buildingFloor=game["BuildingDamageFloor"].GetValue<float>();buildingPerSoldier=game["BuildingDamagePerSoldier"].GetValue<float>();
        if(!(buildingFloor>=0&&buildingFloor<=1&&buildingPerSoldier>=0&&buildingPerSoldier<=0.1f))throw new InvalidDataException("Building damage settings out of range");
        collapseKill=game["BuildingCollapseKillPercent"].GetValue<int>();
        if(!(collapseKill>=0&&collapseKill<=100))throw new InvalidDataException("BuildingCollapseKillPercent out of range");
        minorMobility=game["MinorMobilityMultiplier"].GetValue<float>();
        if(!(minorMobility>0&&minorMobility<=1))throw new InvalidDataException("MinorMobilityMultiplier out of range");
        shockedSpeed=game["ShockedMoveSpeed"].GetValue<float>();panickedSpeed=game["PanickedMoveSpeed"].GetValue<float>();
        if(!(shockedSpeed>0&&shockedSpeed<=1&&panickedSpeed>0&&panickedSpeed<=1))throw new InvalidDataException("Stress move speed out of range");
        flareRerollCap=game["FlareRerollCap"].GetValue<int>();
        if(!(flareRerollCap>=1&&flareRerollCap<=100))throw new InvalidDataException("FlareRerollCap out of range");
        stressRecovery=game["StressRecoveryMultiplier"].GetValue<float>();
        if(!(stressRecovery>0&&stressRecovery<=5))throw new InvalidDataException("StressRecoveryMultiplier out of range");
        openFloor=game["InfantryOpenDamageFloor"].GetValue<float>();openPerSoldier=game["InfantryOpenDamagePerSoldier"].GetValue<float>();
        if(!(openFloor>=0&&openFloor<=1&&openPerSoldier>=0&&openPerSoldier<=0.2f))throw new InvalidDataException("Infantry open damage settings out of range");
        harmony.Patch(AccessTools.Method(typeof(ScenarioController),"LoadTeamsAndPlayers"),prefix:new HarmonyMethod(typeof(DetectionConfig),nameof(BeforePlayers)));
        Log("installed",new{target,startingPoints,status="invocation unproved until a before line appears"});
    }
    static VisibleTerrainType Terrain(FogOfWarConfig cfg,int type)
    {
        VisibleTerrainType found=null;
        foreach(var row in cfg.SourceValues)if((int)row.TerrainType==type){if(found!=null)throw new InvalidDataException("Duplicate terrain "+type);found=row;}
        return found??throw new InvalidDataException("Missing terrain "+type);
    }
    static DetectionSettings Read(FogOfWarConfig c)
    {
        var forest=Terrain(c,Forest);
        return new(c.MaxFlashValue,c.SpottedPenalty,c.SpottedPenaltyBuildings,forest.Cover,Terrain(c,Buildings).Cover,forest.Opacity,forest.Multiplier);
    }
    static void Write(FogOfWarConfig c,DetectionSettings s)
    {
        var forest=Terrain(c,Forest);var buildings=Terrain(c,Buildings);
        c.MaxFlashValue=s.MaxFlashValue;c.SpottedPenalty=s.SpottedPenalty;c.SpottedPenaltyBuildings=s.SpottedPenaltyBuildings;
        forest.Cover=s.ForestCover;buildings.Cover=s.BuildingCover;
        forest.Opacity=s.ForestOpacity;forest.Multiplier=s.ForestMultiplier;
    }
    // Scenario lobby options can still set their own starting points after this.
    static void BeforePlayers()
    {
        try
        {
            var game=GameConfig.Instance??throw new InvalidDataException("Game config missing");
            originalPoints??=game.DefaultPlayerMoney;
            game.DefaultPlayerMoney=Runtime.IsApplied?startingPoints:originalPoints.Value;
            MelonLogger.Msg($"FREEDOM_ARROW_START_POINTS {game.DefaultPlayerMoney}");
            // Passengers die with their transport (Osama 18 Nov 2026 13:1x PST, thread 1567745029781454889: "units should die when the transport
            // dies"). GameConfig "Dead Container Modifiers": each soldier's minimum % chance to die when the transport is killed. Vanilla ground
            // 30 (plus last damage x1), low-flying helicopter 50 (plus x0.5); high-flying helicopter and plane are already 100.
            originalCargoKill??=(game.OnTransportDeathCargoKillFloor,game.OnTransportDeathCargoKillHLFloor);
            (game.OnTransportDeathCargoKillFloor,game.OnTransportDeathCargoKillHLFloor)=Runtime.IsApplied?(100,100):originalCargoKill.Value;
            MelonLogger.Msg($"FREEDOM_ARROW_CARGO_DIES_WITH_TRANSPORT ground {game.OnTransportDeathCargoKillFloor}% low helicopter {game.OnTransportDeathCargoKillHLFloor}% high helicopter {game.OnTransportDeathCargoKillHHFloor}% plane {game.OnTransportDeathCargoKillAirFloor}% (vanilla 30/50/100/100)");
            // Building collapse (Lateralus 6 Dec 2026 19:4x PST, thread Lateralus: "make the fixed kill chance 30%"). When a building is destroyed,
            // UnitUnloadingSystem.UpdateDeadContainerSquad kills each soldier inside if Random(0,100) < OnBuildingDestroyPrecentage (BA 27085931).
            originalCollapseKill??=game.OnBuildingDestroyPrecentage;
            game.OnBuildingDestroyPrecentage=Runtime.IsApplied?collapseKill:originalCollapseKill.Value;
            MelonLogger.Msg($"FREEDOM_ARROW_BUILDING_COLLAPSE kill chance {game.OnBuildingDestroyPrecentage}% per soldier (vanilla {originalCollapseKill}%)");
            WriteBuildings();
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_START_POINTS_FAILED: "+e.Message);}
    }
    static void Before()
    {
        FogOfWarConfig cfg=null;
        try
        {
            cfg=GameConfig.Instance?.FogOfWarConfig??throw new InvalidDataException("Fog config missing");
            vanilla??=Read(cfg);
            bool apply=Runtime.IsApplied;
            var before=Read(cfg);
            var want=apply?target:vanilla;
            Write(cfg,want);
            var after=Read(cfg);
            if(!after.Same(want))throw new InvalidDataException("Read-back mismatch");
            Log("before",new{apply,before,after});
            WriteBuildings();
        }
        catch(Exception e)
        {
            if(cfg!=null&&vanilla!=null)try{Write(cfg,vanilla);}catch{}
            MelonLogger.Error("FREEDOM_ARROW_DETECTION_FAILED: vanilla config kept. "+e.Message);
        }
    }
    static void After()
    {
        try
        {
            var cfg=GameConfig.Instance?.FogOfWarConfig;
            Log("after",new{game=cfg?.Pointer.ToInt64(),fog=FogOfWarSystem.Instance?._config?.Pointer.ToInt64(),shooting=ShootingSystem._fogOfWarConfig?.Pointer.ToInt64(),
                current=cfg==null?null:Read(cfg)});
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_DETECTION_FAILED: after check. "+e.Message);}
    }
}
