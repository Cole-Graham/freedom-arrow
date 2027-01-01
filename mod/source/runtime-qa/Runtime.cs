using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Shared.Ecs;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

[assembly: MelonInfo(typeof(FreedomArrow.Runtime), "Freedom Arrow", "1.0.1-dev.11", "Freedom Arrow development")]
[assembly: MelonGame(null, null)]
[assembly: HarmonyDontPatchAll]
namespace FreedomArrow;

public class Runtime : MelonMod
{
    static readonly byte[] Key = Encoding.ASCII.GetBytes("09234237536700238099172758697347");
    static readonly byte[] Marker = Encoding.ASCII.GetBytes("fhk3s0g3");
    static string Root => Path.Combine(MelonEnvironment.GameRootDirectory, "UserData", "FreedomArrow");
    static bool applied, failed;
    public static bool IsApplied => applied && !failed;
    static int count;
    static string PackageVersion="unknown";
    // "commit=... dirty=0": the test tools write it before they compile (tools/ai-sim/match/testdll.sh), so the log of a match names the code that ran. Empty in packages: they have a version
    internal const string BuildCommit="";
    // Dev builds only (x.y.z-dev.N): debug logs that cost frame time for every player (Lateralus 4 Dec 2026, logging audit: "go straight to the
    // cuts and cleanup"). Releases and RCs leave them off.
    internal static readonly string DllVersion=System.Reflection.CustomAttributeExtensions.GetCustomAttribute<MelonInfoAttribute>(typeof(Runtime).Assembly)?.Version??"";
    internal static readonly bool DevBuild=TestSpec.Dev(DllVersion);
    public static string DisplayLabel { get; private set; } = "Freedom Arrow (not verified)";
    internal static string DiagnosticPackageVersion=>PackageVersion;
    static readonly DateTime DiagnosticSessionStart=DateTime.UtcNow;
    static readonly Dictionary<string, string> Files = new()
    {
        ["Units"]="units.json", ["AbilitiesJson"]="abilities.json", ["UnitAbilitiesJson"]="unit_abilities.json",
        ["AmmunitionsJson"]="ammunitions.json", ["ArmorsJson"]="armors.json", ["MobilityJson"]="mobility.json",
        ["FlyPresetsJson"]="fly_presets.json", ["UnitPropulsionsJson"]="unit_propulsions.json", ["CountriesJson"]="countries.json",
        ["TurretsJson"]="turrets.json", ["TurretUnitsJson"]="turret_units.json", ["WeaponsJson"]="weapons.json",
        ["TurretWeaponsJson"]="turret_weapons.json", ["WeaponAmmunitionsJson"]="weapon_ammunitions.json",
        ["SensorUnitsJson"]="sensor_units.json", ["SensorsJson"]="sensors.json", ["SquadMembersJson"]="squad_members.json",
        ["SquadWeaponsJson"]="squad_weapons.json", ["ModificationsJson"]="modifications.json", ["OptionsJson"]="options.json",
        ["UnitArmorsJson"]="unit_armors.json", ["SpecializationAvailabilitiesJson"]="specialization_availabilities.json",
        ["SpecializationsJson"]="specializations.json", ["TransportAvailabilitiesJson"]="transport_availabilities.json"
    };
    static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    // Batch (Lateralus, 8 November 2026): the conquest mode (formerly FreedomArrow.ConquestBatch.dll) is compiled into this
    // DLL. It starts first, as it did when MelonLoader loaded its DLL before this one, and fails on its own.
    static Conquest.Prototype conquest;
    const string RetiredConquestDll="FreedomArrow.ConquestBatch";
    void StartConquest()
    {
        if(AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetName().Name==RetiredConquestDll))
        {
            LoggerInstance.Error($"FREEDOM_ARROW_CONQUEST_FAILED: old Mods/{RetiredConquestDll}.dll is loaded; the built-in conquest stays off. Delete that file and restart.");
            return;
        }
        try { File.Delete(Path.Combine(MelonEnvironment.GameRootDirectory,"Mods",RetiredConquestDll+".dll")); } catch { }
        conquest=new Conquest.Prototype(Info);
        try { conquest.OnInitializeMelon(); }
        catch (Exception e) { LoggerInstance.Error("FREEDOM_ARROW_CONQUEST_FAILED: "+e); }
    }
    // 28 Nov 2026 (Osama "keep optimizing and testing the FPS ... Measure our hooks too"; run P2, perf-detail.txt): the menu, lobby and deck-builder
    // ticks ran every frame in battle too. In a battle scene only the battle ticks run (InBattle, set from the scene name like FAModels).
    internal static bool InBattle;
    public override void OnUpdate()
    {
        CrashHandler.Beat(); CrashHandler.Tick(); TipTest.Tick(); long tc=System.Diagnostics.Stopwatch.GetTimestamp(); conquest?.OnUpdate(); long t0=System.Diagnostics.Stopwatch.GetTimestamp(); try{CommanderProbe.Tick();}catch(Exception e){MelonLogger.Warning("FA_PROBE tick: "+e.Message);} long t1=System.Diagnostics.Stopwatch.GetTimestamp(); try{Commander.Tick();}catch(Exception e){MelonLogger.Warning("FA_COMMANDER tick: "+e.Message);} Commander.SmokeTestTick(); long t2=System.Diagnostics.Stopwatch.GetTimestamp(); FaTally.Tick(); EconomyAudit.Tick(); if (InBattle) VsAiLobby.PreviewTick(); BotRows.Tick(); BotRows.EndTick(); EndScore.Tick(); long t3=System.Diagnostics.Stopwatch.GetTimestamp(); MissilePerf.Tick(); SeadLog.Tick(); AirStun.Tick(); MirrorSkin.Tick(); ChinaVoice.Tick(); LogUpload.Tick(); MemoryCleanup.Tick(); EscapeMenuExtras.Tick(); ObserverRuler.Tick(); long t4=System.Diagnostics.Stopwatch.GetTimestamp();
        TickParts.Add(tc,t0,t1,t2,t3,t4);
        if (InBattle) return;
        NullableHookGuard.Tick(HarmonyInstance.Id);
        MenuArt.Tick(); ArmoryModelLog.Tick(); EuroStill.Tick(); HangarIndoors.Tick(); DeckReorder.Tick(); DeckCodes.Tick(); HomeLinks.Tick(); DeckChangesPopup.Tick(); PreviewDots.Tick(); MenuNav.Tick(); PartySizeWarning.Draw(); ModLobbyNoGroup.Draw(); RankedMenu.Tick(); WebsiteButton.Tick(); PartySizeWarning.Tick(); NationLayout.Tick(); LobbyFlags.Tick(); LobbyParts.Tick();   // map menu as in 0.9.7 (Osama 29 Nov 2026: "revert it to 9.7")
    }
    // 18 Dec 2026 (Lateralus "go", thread 1583499670162907299): on an older game build AaCooldown.LateUpdate threw MissingMethodException
    // while being compiled, before its own try/catch could run: 20,368 errors in 4 sessions, and every module after it skipped each frame.
    // Each late-update module now runs in its own catch; its first error is logged once and turns only that module off.
    static readonly (string name,Action run)[] lateModules={
        ("InterceptLead.LateUpdate",InterceptLead.LateUpdate),
        ("AttachRetry.Tick",AttachRetry.Tick),
        ("HypersonicIntercept.LateUpdate",HypersonicIntercept.LateUpdate),
        ("LosToolCap.Report",LosToolCap.Report),
        ("LosTooltipCap.Report",LosTooltipCap.Report),
        ("BuildingLedger.Report",BuildingLedger.Report),
        ("LuaGuard.Report",LuaGuard.Report),
        ("SeadOverkill.LateUpdate",SeadOverkill.LateUpdate),
        ("LobbySlotDefaults.LateUpdate",LobbySlotDefaults.LateUpdate),
        ("AaCooldown.LateUpdate",AaCooldown.LateUpdate),
        ("SpaagWeapons.LateUpdate",SpaagWeapons.LateUpdate),
        ("SniperRof.LateUpdate",SniperRof.LateUpdate),
        ("SharedAmmo.LateUpdate",SharedAmmo.LateUpdate),
        ("TargetRestrict.LateUpdate",TargetRestrict.LateUpdate),
        ("LowAltSwitch.LateUpdate",LowAltSwitch.LateUpdate),
        ("OrderHintBar.LateUpdate",OrderHintBar.LateUpdate),
        ("BuildingHealth.LateUpdate",BuildingHealth.LateUpdate),
        ("SameUnitClaim.LateUpdate",SameUnitClaim.LateUpdate),
        ("MissileDeconflict.LateUpdate",MissileDeconflict.LateUpdate),
        ("Dazzler.LateUpdate",Dazzler.LateUpdate),
        ("PlaneSale.LateUpdate",PlaneSale.LateUpdate),
        ("ServerMoney.LateUpdate",ServerMoney.LateUpdate),
        ("ConnectionWatch.LateUpdate",ConnectionWatch.LateUpdate),
        ("GroundAaLog.LateUpdate",GroundAaLog.LateUpdate),
        ("GroundAaLog.Flush",GroundAaLog.Flush),
        ("SupplyStealth.LateUpdate",SupplyStealth.LateUpdate),
        ("QuietSpotted.LateUpdate",QuietSpotted.LateUpdate),
        ("VfxImpactSwap.LateUpdate",VfxImpactSwap.LateUpdate),
        ("CanisterLook.LateUpdate",CanisterLook.LateUpdate),
        ("PlayableBorders.Update",PlayableBorders.Update),
        ("MinimapContrast.LateUpdate",MinimapContrast.LateUpdate),
        ("MinimapSize.LateUpdate",MinimapSize.LateUpdate),
        ("HideTextureTest.LateUpdate",HideTextureTest.LateUpdate),
        ("BotRows.Dashes",BotRows.Dashes)
    };
    static readonly bool[] lateOff=new bool[lateModules.Length];
    public override void OnLateUpdate()
    {
        DiagnosticLog.Heartbeat();
        HookHealth.LateUpdate(); InfantryGuard.Repair(); try{MatchLog.Tick();}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MATCH_LOG tick: "+e.Message);} Commander.MarkNames(); SupplyBar.Tick(); SupplyBar.Paint(); SupplyWatch.Tick(); ResupplyIconHold.Tick();
        for(int i=0;i<lateModules.Length;i++)
        {
            if(lateOff[i])continue;
            try{lateModules[i].run();}
            catch(Exception e){lateOff[i]=true;MelonLogger.Error($"FREEDOM_ARROW_LATE_MODULE_OFF {lateModules[i].name}: off for this session after its first error. "+e);}
        }
    }
    public override void OnGUI() { conquest?.OnGUI(); if (InBattle) { EnemySurrenderVote.OnGUI(); ObserverRuler.OnGUI(); FreedomArrow.Conquest.MatchRecord.OnGUI(); return; } RankedMenu.OnGUI(); }   // menu overhaul phase 3: party warning and Mod Lobbies box are uGUI now; RankedMenu.OnGUI is only its fallback overlay
    public override void OnSceneWasLoaded(int buildIndex,string sceneName)
    {
        DeckCodeLog.Clear();
        DiagnosticLog.Write("scene_loaded",new{buildIndex,sceneName});
        EnemySurrenderVote.Reset(); SurrenderVoteLog.Reset();
        InBattle = sceneName != "Hangar_Scene" && sceneName != "Void" && sceneName != "EntryPoint";
        TipText.SceneChanged();   // before the upload, so that its line goes up with the match
        try { LogUpload.SceneLoaded(sceneName); } catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_LOG_UPLOAD scene: "+e.Message); }
        TipTest.Scene(sceneName);
        try { CrashHandler.Scene(sceneName); } catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_CRASH_HANDLER scene: "+e.Message); }
        if(InBattle)StaleTables.BattleStarts(sceneName);
        GroundAaLog.SceneChanged();
        ConnectionWatch.SceneChanged();
        InterceptLead.SceneChanged();
        HypersonicIntercept.SceneChanged();
        SeadOverkill.SceneChanged();
        SeadRetarget.SceneChanged(); SeadLog.SceneChanged();
        AltitudeIntent.SceneChanged();
        AaCooldown.SceneChanged();
        SpaagWeapons.SceneChanged();
        SniperRof.SceneChanged();
        TargetRestrict.SceneChanged();
        LowAltSwitch.SceneChanged();
        BuildingHealth.SceneChanged();
        SameUnitClaim.SceneChanged();
        MissileDeconflict.SceneChanged();
        AirStun.SceneChanged();
        Dazzler.SceneChanged();
        PlaneSale.SceneChanged();
        KdIncomeHud.SceneChanged();
        ShopHud.SceneChanged();
        QuietSpotted.SceneChanged();
        LosStealthPicker.SceneChanged();
        BuildingLedger.SceneChanged();
        ServerMoney.SceneChanged();
        PlayableBorders.SceneChanged();
        MinimapContrast.SceneChanged();
        MinimapSize.SceneChanged();
        MenuArt.SceneChanged();
        MemoryCleanup.SceneChanged(sceneName);
        PartySizeWarning.SceneChanged(sceneName);
        LobbyFlags.SceneChanged(sceneName);
        conquest?.OnSceneWasLoaded(buildIndex,sceneName);
    }
    public override void OnDeinitializeMelon()
    {
        NuclearLaunchWarning.Shutdown();
        try { conquest?.OnDeinitializeMelon(); }
        finally
        {
            try { InterceptLead.Close(); } catch(Exception e) { MelonLogger.Warning("FREEDOM_ARROW_INTERCEPT_LEAD_CLOSE_FAILED: "+e.Message); }
            AaCooldown.SceneChanged();
            GroundAaLog.Close();DiagnosticLog.Close("deinitialize");
            PlayableBorders.Clear();
            WriteTestBundle("deinitialize");
            // Osama 21 Nov 2026: the game hung for minutes after quit on Linux; end the process if it is still alive 10 s after this.
            try { ExitWatchdog.Start(); } catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_EXIT_WATCHDOG_FAILED: "+e.Message);}
        }
    }
    public override void OnInitializeMelon()
    {
        ThirdPartyCfg.Redirect();   // ActualArrow mods' settings in UserData/FreedomArrow/ThirdParty (Lateralus 22 Nov 2026)
        StartConquest();
        Directory.CreateDirectory(Root);
        try { PackageVersion=JsonNode.Parse(File.ReadAllText(Path.Combine(Root,"channel.json")))["package_version"].GetValue<string>(); } catch { }
        DiagnosticLog.Start(Root,PackageVersion);
        try { LogUpload.Start(PackageVersion); } catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_LOG_UPLOAD off: "+e.Message); }
        try { CrashHandler.Start(LogUpload.Session); } catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_CRASH_HANDLER off: "+e.Message); }
        try { UpdateNotice.Start(PackageVersion); } catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_UPDATE_NOTICE off: "+e.Message); }
        // 0.9.0-dev.3: before the payload check, so even a refused package never loads or rewrites vanilla decks.
        try { NullableHookGuard.Install(HarmonyInstance); } catch (Exception e) { LoggerInstance.Warning("FREEDOM_ARROW_COMPAT nullable guard: "+e.Message); }
        try { GameServices.InstallLive(HarmonyInstance); } catch (Exception e) { LoggerInstance.Warning("FREEDOM_ARROW_COMPAT live lobby service hook: "+e.Message); }
        try { DeckFolder.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_DECK_FOLDER_FAILED: decks use the vanilla folder. "+e.Message); }
        File.Delete(Path.Combine(Root,"runtime-receipt.json"));
        File.Delete(Path.Combine(Root,"runtime-failure.txt"));
        try
        {
            var manifest=JsonNode.Parse(File.ReadAllText(Path.Combine(Root,"payload-manifest.json"))).AsObject();
            int files=PayloadVerifier.Verify(MelonEnvironment.GameRootDirectory,manifest["sha256"].AsObject());
            var identity=JsonNode.Parse(File.ReadAllText(Path.Combine(Root,"pla-package-manifest.json"))).AsObject();
            string label=BuildIdentity.ResolveLabel(Info.Version,PackageVersion,identity["build"].GetValue<int>(),identity["label"].GetValue<string>());
            // Check the actual infantry files before claiming that this build is loaded.
            var infantryHashes=new JsonObject();
            foreach(var entry in identity["sha256"].AsObject())
                if(entry.Key=="Mods/FAModels.dll" || entry.Key=="UserData/FAModels/infantry-bodies.json" || entry.Key.StartsWith("UserData/FAModels/pla2_",StringComparison.Ordinal))
                    infantryHashes[entry.Key]=JsonValue.Create(entry.Value.GetValue<string>());
            // 0.8.0-dev.101: 25 body types + 2 Type 21 backpack bodies (x3 meshes, diffuse + normal) + 2 backpack gear atlases (x3 LODs, diffuse + normal), loader and rules.
            // 0.9.0-dev.13: FAModels 0.3.30 adds battle copies (X_b.fat, X_b_n.fat) of the 29 infantry texture pairs. They are verified
            // with the rest but not counted, so the count still checks the armory set.
            int battleCopies=infantryHashes.Count(e=>e.Key.EndsWith("_b.fat",StringComparison.Ordinal)||e.Key.EndsWith("_b_n.fat",StringComparison.Ordinal));
            // 0.9.5-dev.30 (Osama 22 Nov 2026: "Pla recon snipers use this model"): the recon frog-shirt body adds 9 files (3 LODs, diffuse +
            // normal) and 2 battle copies. Packages with the older Assets keep 257 + 0 or 58.
            // 0.9.7 (Osama 25 Nov 2026: "please apply this model to all the PLAAF"): the Fictional 1 airborne body adds the same 9 + 2.
            // 0.9.7 (Osama 25 Nov 2026, SF "NVGs always, goggles mixed"): the NVG gear atlas, woodland and desert, adds 12 + 4.
            int armorySet=infantryHashes.Count-battleCopies;
            if(!(armorySet==257&&(battleCopies==0||battleCopies==58)) && !(armorySet==266&&(battleCopies==0||battleCopies==60)) && !(armorySet==275&&(battleCopies==0||battleCopies==62)) && !(armorySet==287&&(battleCopies==0||battleCopies==66)) && !(armorySet==290&&(battleCopies==0||battleCopies==66)))
                throw new InvalidDataException($"Expected 257 infantry files with 0 or 58 battle copies, 266 with 0 or 60 (recon frog-shirt body) 275 with 0 or 62 (Fictional 1 airborne body) 287 with 0 or 66 (SF NVG gear) or 290 with 0 or 66 (Medium CAB goggles body without NVG); found {armorySet} with {battleCopies}");
            int infantryFiles=PayloadVerifier.Verify(MelonEnvironment.GameRootDirectory,infantryHashes);
            DisplayLabel=label;
            File.WriteAllText(Path.Combine(Root,"loaded-build.json"),JsonSerializer.Serialize(new { label,version=PackageVersion,process_id=Environment.ProcessId,loaded_at_utc=DateTime.UtcNow,core_files=files,infantry_files=infantryFiles },new JsonSerializerOptions { WriteIndented=true }));
            LoggerInstance.Msg($"PLA_BUILD_LOADED: {label}; core={files}; infantry={infantryFiles}; process={Environment.ProcessId}");
            InstallScenarios();
            LoggerInstance.Msg($"FREEDOM_ARROW_PAYLOAD_VERIFIED: {files} files");
            DiagnosticLog.Write("payload_verified",new{files,version=PackageVersion});
        }
        catch(Exception e)
        {
            DiagnosticLog.Write("payload_failed",new{error=e.ToString()});
            DisplayLabel="Freedom Arrow (verification failed)";failed=true;File.WriteAllText(Path.Combine(Root,"runtime-failure.txt"),e.ToString());
            LoggerInstance.Error("FREEDOM_ARROW_FAILED: payload refused before database hook: "+e.Message);return;
        }
        // Scenarios can route to another database. This line shows which one a battle uses.
        try { HarmonyInstance.Patch(AccessTools.Method(typeof(DataBaseService), "LoadCompiled"),prefix: new HarmonyMethod(typeof(Runtime), nameof(LogDatabase))); }
        catch(Exception e) { LoggerInstance.Error("FREEDOM_ARROW_DB_SOURCE_FAILED: "+e.Message); }
        HarmonyInstance.Patch(AccessTools.Method(typeof(DataBaseCompiled), "LoadSource"),
            prefix: new HarmonyMethod(typeof(Runtime), nameof(Apply)) { priority=HarmonyLib.Priority.First });
        LoggerInstance.Msg($"Freedom Arrow {PackageVersion} package initialized. Main database constants hook installed.");
        try {PlayableBorders.Install(HarmonyInstance);}
        catch(Exception e){LoggerInstance.Error("FREEDOM_ARROW_PLAYABLE_BORDERS_INSTALL_FAILED: "+e.Message);}
        try{Conquest.ZoneIconScale.Install(HarmonyInstance);}   // Lateralus 27 Dec 2026: zone icons stay bigger when zoomed out (conquest/ZoneLabels.cs)
        catch(Exception e){LoggerInstance.Error("FREEDOM_ARROW_ZONE_ICON_SCALE_FAILED: not installed, zone icons as in the game. "+e.Message);}
        try { DetectionConfig.Install(HarmonyInstance,Root); }
        catch(Exception e) { LoggerInstance.Error("FREEDOM_ARROW_DETECTION_FAILED: config hook not installed. "+e.Message); }
        try { CoverDamage.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_COVER_DAMAGE_FAILED: not installed. "+e.Message); }
        try { InfantryDamage.Install(HarmonyInstance,Root); }   // Lateralus 26 Dec 2026: own damage against infantry for listed launcher rounds
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_INFANTRY_DAMAGE_FAILED: not installed; infantry takes the normal damage. "+e.Message); }
        try { SpottingCap.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SPOTTING_CAP_FAILED: not installed. "+e.Message); }
        // After SpottingCap: the LoS tool reads its cap table (Lateralus 28 Nov 2026, Proposal W).
        // Lateralus 19 Dec 2026: the three native-detour installs below retry a Windows snapshot error (AttachRetry); other errors as before.
        try { AttachRetry.Run("FREEDOM_ARROW_LOS_TOOL_CAP","not installed; the LoS tool shows uncapped optics.",()=>LosToolCap.Install(HarmonyInstance),LosToolCap.Undo); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_LOS_TOOL_CAP_FAILED: not installed; the LoS tool shows uncapped optics. "+e.Message); }
        try { AttachRetry.Run("FREEDOM_ARROW_LOS_TOOLTIP_CAP","not installed; the tooltip shows uncapped optics.",LosTooltipCap.Install,LosTooltipCap.Undo); }   // Lateralus 10 Dec 2026: LoS hover tooltip shows the capped optics
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_LOS_TOOLTIP_CAP_FAILED: not installed; the tooltip shows uncapped optics. " + e.Message); }
        try { AttachRetry.Run("FREEDOM_ARROW_BUILDING_LEDGER","not installed; building damage is vanilla.",()=>BuildingLedger.Install(HarmonyInstance),BuildingLedger.Undo); }   // Lateralus 10 Dec 2026: online building loop counts damage already sent
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_BUILDING_LEDGER_FAILED: not installed; building damage is vanilla. "+e.Message); }
        try { LuaGuard.Install(HarmonyInstance); }   // Lateralus 10 Dec 2026: Lua calls on dead units no longer end the AI script; Lua call timing
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_LUA_GUARD_FAILED: not installed; Lua calls are vanilla. "+e.Message); }
        try { LosStealthPicker.Install(HarmonyInstance); }   // Lateralus 10 Dec 2026: LoS cover buttons + stealth slider on real values
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_LOS_PICKER_FAILED: not installed; the native stealth slider is used. "+e.Message); }
        try { HeliRange.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_HELI_RANGE_FAILED: not installed. "+e.Message); }
        try { SupplyCard.Install(HarmonyInstance); }   // 3 Dec 2026 (Lateralus): card shows the IFV supply starting amount, tooltip start/capacity
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SUPPLY_CARD_FAILED: UnitInfoCard.SetUnitAbilities not patched. Card shows the capacity. "+e.Message); }
        try { ShotReloadRow.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SHOT_RELOAD_FAILED: not installed; no Shot Reload line. "+e.Message); }
        try { ArmorHeatText.Install(HarmonyInstance); }   // Lateralus 8 Dec 2026: armour tooltip reads 'HEAT armor'
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_ARMOR_HEAT_TEXT_FAILED: " + e.Message); }
        try { EndScreenSpecs.Install(HarmonyInstance); }   // Osama 29 Dec 2026: no nation and specialization progress after a match
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_END_SPECS_FAILED: " + e.Message); }
        try { HeliRangeCard.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_HELI_CARD_FAILED: not installed. "+e.Message); }
        AmmoTraitDisplay.Install(HarmonyInstance);
        LauncherClassCard.Install(HarmonyInstance);   // logs its own failure
        UnitLabels.Install(HarmonyInstance,Root);   // Osama 3 Dec 2026: yellow NEW tag on new units' cards (UnitLabels.cs); logs its own failure
        try { EditorUnits.Install(HarmonyInstance); }   // Lateralus 28 Dec 2026: China and Eurocorp rows and unit tags in the scenario editor; after UnitLabels, whose lists it reads
        catch(Exception e) { LoggerInstance.Error("FREEDOM_ARROW_EDITOR_UNITS_FAILED: not installed, the scenario editor is as in the game. "+(e.InnerException??e).Message); }
        // HeliRangeReticle removed 19 Dec 2026 (Lateralus, thread 1583991972694196339: "never actually necessary ... the game seems to correctly
        // understand the range limitation"). Live logs 15-19 Dec: it never changed a range in 1,262 sessions and failed with an NRE in 27%.
        try { CardStatFit.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_CARD_STAT_FIT_FAILED: not installed; vanilla wrapping. "+e.Message); }
        try { PlaneReturnCurve.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_PLANE_RETURN_FAILED: not installed; vanilla plane return times. "+e.Message); }
        try { PlaneResupplyCostRow.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_PLANE_RESUPPLY_COST_FAILED: not installed; the line stays visible. "+e.Message); }
        try { BurstDamageRow.Install(HarmonyInstance); }   // Lateralus 8 Dec 2026: 'Burst Damage' on SPAAG-list weapons
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_BURST_DAMAGE_FAILED: not installed. " + e.Message); }
        WeaponFlightCard.Install(HarmonyInstance);
        Commander.InstallMarks(HarmonyInstance);
        try { ModLobbyNoGroup.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP_FAILED: not installed; the Mod Lobbies page keeps group and search. "+e.Message); }
        try { SmokeGroundFire.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SMOKE_GROUND_FAILED: not installed; Fire at position still shoots through smoke. "+e.Message); }
        try { MissileHitChance.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MISSILE_CHANCE_FAILED: not installed; vanilla missile hit chance. "+e.Message); }
        LrSamPreset.Install(HarmonyInstance);
        try { MissilePerf.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MISSILE_END_FAILED: not installed; missile results use the 0.2 s rules only. "+e.Message); }
        try { NlosTrait.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_NLOS_FAILED: not installed; NLOS missiles use vanilla seekers. "+e.Message); }
        try { BuildingHealth.Install(Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_BUILDING_HEALTH_FAILED: not installed; vanilla building health. "+e.Message); }
        try { ProjectileHealth.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_PROJECTILE_HEALTH_FAILED: not installed; projectiles keep 1 HP. "+e.Message); }
        try { SameUnitClaim.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SAME_UNIT_CLAIM_FAILED: not installed; native targeting. "+e.Message); }
        try { MissileDeconflict.Install(); }   // 5 Dec 2026 (Lateralus): later Patriot missile on a shared missile target switches to a free one
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MISSILE_DECONFLICT_FAILED: not installed; vanilla missile guidance. "+e.Message); }
        try { AirStun.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_AIR_STUN_FAILED: not installed; no air stun. "+e.Message); }
        try { TurretDiag.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_TURRET_DIAG_FAILED: "+e.Message); }
        try { LoadingScreens.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_LOADING_SCREENS_FAILED: not installed; vanilla loading screens. "+e.Message); }
        try { MusicVolumeOnLaunch.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MUSIC_ON_LAUNCH_FAILED: not installed; the Music slider keeps the player's value. "+e.Message); }
        try { DeckReorder.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_DECK_REORDER_FAILED: not installed; deck units keep their order. "+e.Message); }
        try { DeckCodes.Install(HarmonyInstance); }   // Osama 26 Nov 2026: Wargame-style deck codes (DeckCodes.cs)
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_DECK_CODES_FAILED: not installed; decks are unchanged. " + e.Message); }
        try { DeckCodeLog.Install(HarmonyInstance); }   // Osama 2 Dec 2026: every player's deck code in the game log (DeckCodeLog.cs)
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_DECK_CODE_LOG not installed: " + e.Message); }
        try { HomeLinks.Install(); }   // Osama 27 Nov 2026: Home left column Guides/Tools cards (HomeLinks.cs); the FA news panel was dropped ("leave the BA news alone")
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_HOME_LINKS_FAILED: not installed; Campaign and PvE cards stay vanilla. " + e.Message); }
        try { MenuArt.Install(Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MENU_ART_FAILED: not installed; vanilla start screen. "+e.Message); }
        try { MirrorSkin.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MIRROR_SKIN_FAILED: not installed; mirror finishes show the normal skin. "+e.Message); }
        try { SharedMount.Install(HarmonyInstance); }   // Tim Gery 2 Dec 2026: second gun on a one-point turret (ROC CM-32/33 T74), SharedMount.cs
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SHARED_MOUNT_FAILED: not installed; a turret marked [shared mount] keeps one weapon point. "+e.Message); }
        try { SkinDonors.Install(HarmonyInstance,Root); }
        catch (Exception ex) { MelonLogger.Error("FREEDOM_ARROW_SKIN_DONORS not installed: " + ex.Message); }
        try { Dazzler.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_DAZZLER_FAILED: not installed; ZTZ-99A APS is a vanilla point-blank APS. "+e.Message); }
        try { TipText.Install(HarmonyInstance); }   // 30 Dec 2026: crash of 1.0.0 on tooltips, texts the collector did not know about
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_TIP_TEXT_FAILED: no guard on tooltips. "+e.Message); }
        PlaneSpawnAltitude.Install(HarmonyInstance);
        PlaneSpawnInterval.Install(HarmonyInstance);
        try { PlaneSale.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_PLANE_SALE_FAILED: not installed; native refunds. "+e.Message); }
        try { PlaneRefundTime.Install(HarmonyInstance); }   // Lateralus 27 Dec 2026: refund time from ammunition and fuel used, card lines
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_PLANE_REFUND_TIME_FAILED: no refund lines on the card. "+e.Message); }
        try { ShopHud.Install(HarmonyInstance); }   // Lateralus 26 Dec 2026: plane-sale and K/D income lines, missing since Broken Arrow 1.5.0
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SHOP_HUD_FAILED: not installed; no plane-sale or K/D income line at the points. "+e.Message); }
        try { KdIncomeHud.Install(HarmonyInstance); } catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_KD_HUD_FAILED install: " + e.Message); }
        try { ServerMoney.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SERVER_MONEY_FAILED: not installed; no server points log. "+e.Message); }
        try { SeadOverkill.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SEAD_OVERKILL_FAILED: not installed; vanilla SEAD overkill (0.99). "+e.Message); }
        try { SeadRetarget.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SEAD_RETARGET_FAILED: not installed; SEAD missiles keep flying to a dead radar. "+e.Message); }
        try { AltitudeIntent.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_ALTITUDE_INTENT_FAILED: not installed; the game's own altitude icon. "+e.Message); }
        try { AltitudeIntent.InstallCards(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_ALTITUDE_CARDS_FAILED: not installed; no altitude arrow on the plane cards. "+e.Message); }
        try { LobbySlotDefaults.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_LOBBY_SLOTS_FAILED: not installed; new lobbies open every slot. "+e.Message); }
        try { SpaagWeapons.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SPAAG_WEAPONS_FAILED: not installed; vanilla card DPS and bursts. "+e.Message); }
        try { SniperRof.Install(HarmonyInstance,Root); } catch (Exception e) { LoggerInstance.Error("FREEDOM_ARROW_SNIPER_ROF_FAILED: "+e.Message); }
        try { ChinaVoice.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_CHINA_VOICE_FAILED: not installed; China units use their preset voices. "+e.Message); }
        if(!DevBuild) MelonLogger.Msg("FREEDOM_ARROW_AA_LOG off: dev builds only (per-frame AA observer, 1.5 MB per 8 min of battle)");
        if(!DevBuild) MelonLogger.Msg("FREEDOM_ARROW_MISSILE_LOG off: dev builds only (per-event intercept lead, hit-chance, missile result, deconflict, same-unit claim, AA cooldown and SEAD lines; install lines and end-of-session summaries stay)");
        else try { GroundAaLog.Install(Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_AA_LOG_FAILED: not installed; gameplay unchanged. "+e.Message); }
        try { InterceptLead.Install(); }
        catch (Exception e)
        {
            DiagnosticLog.Write("intercept_lead_install_failed",new{error=e.ToString(),fallback="native leading"});
            MelonLogger.Error("FREEDOM_ARROW_INTERCEPT_LEAD_FAILED: not installed; native leading. "+e);
        }
        // Lateralus 20 Dec 2026 ("A"): SAM fire check against DF-17 and Dark Eagle predicts along the missile's stored flight path.
        try { AttachRetry.Run("FREEDOM_ARROW_HYPERSONIC_INTERCEPT","not installed; SAMs use the game's straight-line prediction against DF-17 and Dark Eagle.",HypersonicIntercept.Install,HypersonicIntercept.Undo); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_HYPERSONIC_INTERCEPT_FAILED: not installed; SAMs use the game's straight-line prediction against DF-17 and Dark Eagle. "+e.Message); }
        try { AaCooldown.Install(HarmonyInstance,Root); }
        catch(Exception e)
        {
            DiagnosticLog.Write("aa_cooldown_install_failed",new{error=e.ToString(),fallback="native overkill"});
            MelonLogger.Error("FREEDOM_ARROW_AA_COOLDOWN_FAILED: not installed; native overkill. "+e);
        }
        try { SupplyStealth.Install(); }
        catch (Exception e)
        {
            DiagnosticLog.Write("supply_bind_failed",new{error=e.ToString()});
            MelonLogger.Error("FREEDOM_ARROW_SUPPLY_STEALTH_FAILED: not installed; caches keep stealth 1.0. "+e);
        }
        try { QuietSpotted.Install(HarmonyInstance); } catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_QUIET_SPOTTED_FAILED install: " + e.Message); }
        SightWatch.Install();
        StaleTables.Install();
        SightProbe.Install(HarmonyInstance);
        try { CanisterLook.Install(); } catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_CANISTER_LOOK_FAILED install: " + e.Message); }
        try { VfxImpactSwap.Install(); } catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_VFX_SWAP_FAILED install: " + e.Message); }
        try { CardIcons.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_CARD_ICONS_FAILED: not installed; vanilla card icons. "+e.Message); }
        try { ChinaUi.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("PLA_CHINA_UI_FAILED: "+e.Message); }
        try { NationLayout.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_NATION_LAYOUT_FAILED: native layout kept. "+e.Message); }
        try { SupportSlots.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SUPPORT_SLOTS_FAILED: SUP tab keeps 7 slots. "+e.Message); }
        try { SpectatorStats.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SPECTATOR_STATS install failed: " + e.Message); }
        try { DeckPreviewSlots.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_DECK_PREVIEW install failed: " + e.Message); }
        try { ThirdPartyGuard.Ensure(); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_THIRD_PARTY_FAILED: "+e.Message); }
        try { NuclearLaunchWarning.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("PLA_NUCLEAR_WARNING_FAILED: "+e.Message); }
        try { AlertSounds.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_ALERT_SOUNDS_FAILED: old alarms stay. "+e.Message); }
        HideTextureTest.Install(Root);
    }
    public override void OnLateInitializeMelon()
    {
        ThirdPartyCfg.Redirect();   // the rest of the ActualArrow categories, before FA changes any of their values
        try { ThirdPartyOptions.Install(HarmonyInstance); }   // Lateralus 10 Dec 2026: ActualArrow settings tab cut down, economy bar removed, tab 'Freedom Arrow'
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_THIRD_PARTY_OPTIONS_FAILED: " + e.Message); }
        try { FireMissionHotkey.Install(HarmonyInstance); }   // Lateralus 10 Dec 2026: option 'Fire mission key changes ammo' (default on = vanilla)
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_FIRE_MISSION_KEY_FAILED: vanilla key. " + e.Message); }
        try { CameraFollow.Install(HarmonyInstance); }   // Osama 30 Dec 2026: option 'Camera follows units' (default on = vanilla)
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_CAMERA_FOLLOW_FAILED: no settings row. " + e.Message); }
        try { ZhOptions.Install(HarmonyInstance); }   // Lateralus 10 Dec 2026: Chinese for the whole Freedom Arrow settings tab
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_ZH_OPTIONS_FAILED: tab stays English/Russian. " + e.Message); }
        try { NuclearLaunchWarning.Install(HarmonyInstance); }
        catch (Exception e) { MelonLogger.Error("PLA_NUCLEAR_WARNING_FAILED: "+e.Message); }
        try { AlertSounds.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_ALERT_SOUNDS_FAILED: old alarms stay. "+e.Message); }
        try { conquest?.OnLateInitializeMelon(); }
        catch (Exception e) { LoggerInstance.Error("FREEDOM_ARROW_CONQUEST_FAILED: late "+e.Message); }
        try { MatchLog.Install(HarmonyInstance,Root,LogUpload.Session); }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_MATCH_LOG failed: "+e.Message); }
        try { ReplayLog.Install(HarmonyInstance); }   // 2 Dec 2026 (Osama): ArrowReplay pause logging; after every mod has registered
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_REPLAY_LOG_FAILED: no replay pause logging. "+e.Message); }
        try { ReplayTeams.Install(HarmonyInstance); }   // 2 Dec 2026 (Lateralus): replay result screen showed both players under Friendly forces
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_REPLAY_TEAMS_FAILED: replay result screens unchanged. "+e.Message); }
        try { EnemySurrenderVote.Install(HarmonyInstance); }   // 2 Dec 2026 (Lateralus): surrender vote results stay 10 s
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_ENEMY_SURRENDER_FAILED: results keep the game's timing. "+e.Message); }
        try { SurrenderVoteLog.Install(HarmonyInstance); }   // 2 Dec 2026 (Lateralus): log both teams' surrender votes; step 1 of the enemy vote display
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SURRENDER_VOTE_FAILED: no surrender vote logging. "+e.Message); }
        try { OverkillHooks.Install(HarmonyInstance); }   // after AaCooldown, SameUnitClaim and SeadOverkill registered (0.9.0-dev.37)
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_OVERKILL_HOOK_FAILED: native overkill for all three. "+e); }
        try { PerfProbe.Install(HarmonyInstance,Root); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_PERF_FAILED: "+e.Message); }
        try { ThirdPartyGuard.Ensure(); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_THIRD_PARTY_FAILED: "+e.Message); }
        try { ThirdPartyGuard.PointArrowQueue(); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MATCHMAKING_FAILED: "+e.Message); }
        try { FaRoute.Install(HarmonyInstance); }   // Osama 1 Jan 2027: the game finds another address of our server when a provider blocks the first
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SITE_FAILED: only the first address is used. "+e.Message); }
        try { ThirdPartyGuard.NameArrowQueue(HarmonyInstance,PackageVersion); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MATCHMAKING_FAILED: names "+e.Message); }
        FaTally.Install(HarmonyInstance);
        BotPlaneGuns.Install(HarmonyInstance);   // Lateralus 19 Dec: bot fighters do not strafe ground targets with weak guns   // Lateralus 17 Dec (dev.9 test): K/D in vs AI matches
        try { MenuNav.Install(HarmonyInstance); }   // Lateralus 2 Dec 2026: menu overhaul (router, native Mod Lobbies page, health, walk test); replaces MultiplayerToModLobbies
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MENU_FAILED: "+e.Message); }
        PreviewDots.Install(HarmonyInstance);   // Lateralus 28 Dec 2026: green dots and a legend on preview nations and specializations, CREATE locked for them
        try { PreviewCards.Install(HarmonyInstance,Root,DllVersion); }   // 0.9.7 (Osama 24 Nov 2026): Blue Dragon / Eurocorp specs visible, stat cards hidden (dev builds show them, 25 Dec)
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_PREVIEW_CARDS_FAILED: native card kept. "+e.Message); }
        try { WebsiteButton.Install(HarmonyInstance); }   // Osama 22 Nov 2026: Home tab banner that opens freedomarrow.app
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_WEBSITE_BUTTON_FAILED: no website button. "+e.Message); }
        try { RankedMenu.Install(HarmonyInstance); }   // Lateralus 22 Nov 2026: Ranked card, ranked menu and leaderboard
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_RANKED_FAILED: no ranked menu. "+e.Message); }
        try { RankedMenu.InstallNotice(HarmonyInstance); } catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_RANKED_NOTICE not installed: "+e.Message); }   // Lateralus 31 Dec 2026: notice while somebody searches ranked
        try { PartySizeWarning.Install(HarmonyInstance); }   // Osama 22 Nov 2026: warning over Ready when a team is larger than the [NvN] map (0.9.5)
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_PARTY_SIZE_FAILED: not installed; no oversized-party warning. "+e.Message); }
        try { BotWarningOff.Install(HarmonyInstance); }   // Osama 27 Nov 2026: no ArrowQueue "AI bot = ban risk" lobby warning
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_BOT_WARNING_OFF_FAILED: the ArrowQueue bot warning stays. "+e.Message); }
        try { LangNames.Install(HarmonyInstance,Root); }   // Osama 23 Nov 2026: bilingual names show English OR Chinese, by game language
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_LANG_NAMES_FAILED: not installed; bilingual names show both languages. "+e.Message); }
        try { SingleOptionHide.Install(HarmonyInstance); }   // Osama 27 Dec 2026: no card category with only one option
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_SINGLE_OPTION_HIDE_FAILED: not installed; categories with one option are shown. "+e.Message); }
        try { Type100ShopFix.Install(HarmonyInstance); }   // focolate 26 Nov 2026, Osama "Definitely port it": Type 100 CSV transport loadouts redeploy
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_TYPE100_SHOP_FIX_FAILED: not installed; Type 100 swap loadouts can stop deploying. "+e.Message); }
        try { TargetSearchGuard.Install(HarmonyInstance); } catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_TARGET_GUARD install: " + e.Message); }   // Lateralus 13 Dec 2026: a unit without TurretComponent froze its owner (ZBD-86G, Jelgavas Pils)
        try { InfantryGuard.Install(HarmonyInstance); }   // Osama 29 Nov 2026: a squad with a bad soldier handle stopped the whole sim (Cold Harbor); skip + log
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_INFANTRY_GUARD_FAILED: not installed; a bad infantry squad can still stop the simulation. "+e.Message); }
        try { HangarIndoors.Install(HarmonyInstance); }   // Osama 27 Nov 2026: "Basic Hangar Indoors" hangar option (default), every unit on the plane spot
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_HANGAR_INDOORS_FAILED: not installed; only the vanilla hangars. "+e.Message); }
    }
    // Lateralus 1 Dec 2026 (dev.7, BA 27034064): quit normally, no test-logs zip. His Latest.log ends with ArrowQueue's "the game is closing
    // normally" at 13:35:20 and our quit upload reached the server at that second, but nothing from OnDeinitializeMelon was written: on the new
    // game build the process can end before MelonLoader's deinitialize step. The zip is now written here, in OnApplicationQuit, before the
    // upload; deinitialize only writes it if this step did not.
    static bool bundleWritten;
    static void WriteTestBundle(string when)
    {
        if(bundleWritten)return;bundleWritten=true;
        try
        {
            var bundle=TestLogBundle.Create(MelonEnvironment.GameRootDirectory,DiagnosticSessionStart,PackageVersion);
            MelonLogger.Msg("FREEDOM_ARROW_TEST_LOG_BUNDLE ("+when+") "+bundle);
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_TEST_LOG_BUNDLE_FAILED: "+e.Message);}
    }
    public override void OnApplicationQuit()
    {
        TipText.Report();   // before the quit upload
        DiagnosticLog.Write("application_quit",new{});
        WriteTestBundle("application quit");
        CrashHandler.Stop();
        LogUpload.Quit();
        try { ThirdPartyGuard.RestoreArrowQueue(); }
        catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_MATCHMAKING_FAILED: restore "+e.Message); }
    }
    // Previous packaged names. Remove leftover copies so the lobby does not list both.
    internal static readonly string[] RetiredScenarioFolders={"[FA] Central Village","[FA] Central Village Skirmish","[FA] Dead Center 0.1"};
    // Maps we no longer ship, by folder and the exact GUID we published. Lateralus (12 November 2026) still saw the old
    // vanilla-built Airport, Baltiisk and Dam in the mod lobby list after the [5v5]/[3v3] redesigns replaced them; their
    // GUIDs match no packaged map, so the rename cleanup above never removed them. A different GUID (someone else's map) stays.
    internal static readonly (string Folder,string Guid)[] RetiredScenarios={
        ("[FA] Airport 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c01a"),("[FA] Airport Skirmish 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c01b"),
        ("[FA] Baltiisk 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c02a"),("[FA] Baltiisk Skirmish 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c02b"),
        ("[FA] Dam 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c03a"),("[FA] Dam Skirmish 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c03b"),
        // Lateralus 14 Nov 2026: the 0.2 versions replace these (GUID = uuid5(URL namespace, name), as common.py makes them).
        ("[FA] [5v5] Oil Rush 0.1","45ab8340-2c7f-54ca-9ec4-aa8f625472c0"),("[FA] [5v5] Oil Rush Skirmish 0.1","2bace80d-9e50-557a-a2c1-a864e8aacaf1"),
        ("[FA] [5v5] Airport 0.1","7d8ec986-71aa-5f4c-832c-9997babdbf2f"),("[FA] [5v5] Airport Skirmish 0.1","986a0190-74a4-5182-81ec-26dae52deb73"),
        ("[FA] [5v5] Cold Harbor 0.1","931bc088-091f-59a7-9764-08b11e6f3bfa"),("[FA] [5v5] Cold Harbor Skirmish 0.1","56545179-c383-5ea9-b6e6-36ca3a16cb02"),
        // Lateralus 16 Nov 2026: "Remove Central Village 1v1 and Chernyakhovsky from our mod, they are not suitable designs" (shipped 0.9.0-dev.11 to dev.25).
        // Chernyakhovsky came back the same day as Lateralus's new design under the same name and GUID, so it is not retired.
        ("[FA] [1v1] Central Village 0.1","8007113c-143e-5b93-a5c5-d1515ce0e8e6"),("[FA] [1v1] Central Village Skirmish 0.1","fd87c5c8-5b82-5567-88da-613af880c648"),
        // Lateralus 16 Nov 2026: the 0.2 versions (his zone and spawn edits) replace these.
        ("[FA] [2v2] Highway of Death 0.1","35645673-5d88-500b-8ddf-6ad4900f79d6"),("[FA] [2v2] Highway of Death Skirmish 0.1","fa8367be-1748-5e68-8b34-eb3caea31251"),
        ("[FA] [3v3] Baltiisk 0.1","4822100d-5d11-57f9-8d2f-63dfc816e735"),("[FA] [3v3] Baltiisk Skirmish 0.1","f203ec91-e074-5557-a946-ab4eb6fc7bb6"),
        ("[FA] [3v3] Dam 0.1","0286f6b4-b70d-5a15-9bf0-39c4df27fd0e"),("[FA] [3v3] Dam Skirmish 0.1","eff1170e-8014-5993-b0e3-66adee16e306"),
        ("[FA] [2v2] Chkalovsk Airbase 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c007"),("[FA] [2v2] Chkalovsk Airbase Skirmish 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c008"),
        ("[FA] [2v2] Dead Center 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c003"),("[FA] [2v2] Dead Center Skirmish 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c004"),
        ("[FA] [1v1] Dead Center 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c005"),("[FA] [1v1] Dead Center Skirmish 0.1","6fa0c3d4-5b1e-4e0a-9b7c-0f4a3e21c006"),
        // Osama 19 Nov 2026: PvE maps renamed (player count first) and given AI bot slots; the 0.2 names replace these.
        ("[FA] [PvE] Dead Center vs China (1P) 0.1","b001c57c-c600-5d77-981e-8e6543a08721"),("[FA] [PvE] Dead Center vs China (1P) Skirmish 0.1","d06dc805-8e31-5d46-908b-5bee0258b1db"),("[FA] [PvE] Highway of Death vs China (2P) 0.1","da056b8c-dffc-5c53-9500-0e9de20ee17f"),("[FA] [PvE] Highway of Death vs China (2P) Skirmish 0.1","6b2691fa-d73c-5b8f-8393-5736cd401b54"),("[FA] [PvE] Dam vs China (3P) 0.1","22f35646-50ca-5140-8e33-3954ab147582"),("[FA] [PvE] Dam vs China (3P) Skirmish 0.1","c40aedda-5a93-54cc-9223-827508f2d853"),
        // Lateralus 23 Nov 2026 (0.9.6): the three [5v5] maps are now [4v4] (same layout and zone values, new name and GUID).
        ("[FA] [5v5] Airport 0.2","b28f9451-d7cc-56a4-b536-7cbc89a2fd38"),("[FA] [5v5] Airport Skirmish 0.2","99dd9bc5-dff6-5356-b7e3-8f83a979133d"),
        ("[FA] [5v5] Oil Rush 0.2","7c9c5eb7-37b7-56ce-b33f-c5390ea6e9e0"),("[FA] [5v5] Oil Rush Skirmish 0.2","c9e53f60-a3da-5359-ad6a-058247cac84b"),
        ("[FA] [5v5] Cold Harbor 0.2","1fef0897-64e8-5238-bc01-66687b1598c1"),("[FA] [5v5] Cold Harbor Skirmish 0.2","8ae843b6-d6e9-5271-a308-c4cd1098089c"),
        // Lateralus 23 Nov 2026 (0.9.6): new zone values; the 0.3 versions replace these.
        ("[FA] [2v2] Highway of Death 0.2","32e238bc-e2df-5aed-93ca-a74b406e292d"),("[FA] [2v2] Highway of Death Skirmish 0.2","f22e8f35-e2bc-5b70-b6f3-893705babf14"),
        ("[FA] [1v1] Dead Center 0.2","a8726371-f049-5a03-8bfa-5ad4867936ad"),("[FA] [1v1] Dead Center Skirmish 0.2","fc9a8f06-f10e-5f7c-a829-c0a962eff198"),
        // Lateralus 28 Nov 2026: "remove 1v1 Jelgava from the mod"; [1v1] Jelgavas Pils 0.1 replaces it.
        ("[FA] [1v1] Jelgava 0.1","0ce3d77a-13b8-5d8e-9074-bbc96ab469b9"),("[FA] [1v1] Jelgava Skirmish 0.1","d78167d6-7984-5fe9-87de-0e3a7ce97efc"),
        // Lateralus 28 Nov 2026: "replace the PvE Jelgava maps with new PvE maps based on the new design"; the RU Jelgavas Pils PvE maps replace these.
        ("[FA] PvE 1P RU Jelgava 0.2","ec9548a6-bc98-506b-9716-8d219bf61ced"),("[FA] PvE 1P RU Jelgava Skirmish 0.2","498b2cba-4856-5b27-8204-a7517d2b10b8"),("[FA] PvE AI Easy RU Jelgava 0.1","1f4780a8-8245-594a-9445-3ae3bf18ba60"),("[FA] PvE AI Medium RU Jelgava 0.1","650edaa0-688e-5333-af82-eff1652bee7f"),("[FA] PvE AI Hard RU Jelgava 0.1","0a2bdfe3-a277-5943-b694-95126ae50b5d"),("[FA] PvE AI Challenge RU Jelgava 0.1","15fa1691-e7e4-5415-a66d-168178448023"),
        // Lateralus 28 Nov 2026: "Remove Kadaga 1v1, and add this completely new design"; [1v1] Kadaga Military Base 0.1 replaces it.
        ("[FA] [1v1] Kadaga 0.1","0c513881-6a4f-5f3d-be1a-b9863528eafb"),("[FA] [1v1] Kadaga Skirmish 0.1","59be0c0c-88f6-552e-be30-023a007c04b2"),
        // Lateralus 28 Nov 2026: "remove Klaipeda 1v1 from the mod entirely, and replace it with this entirely new design"; [1v1] Klaipeda Rift 0.1 replaces it.
        ("[FA] [1v1] Klaipeda 0.1","1d68da8b-b83b-509d-bddf-94b5ac129232"),("[FA] [1v1] Klaipeda Skirmish 0.1","f4e5b177-6718-5445-aae2-5131c9f03ec4"),
        // Lateralus 28 Nov 2026: "yes replace the old PvE maps"; the US Klaipeda Rift PvE maps replace these.
        // Lateralus 1 Dec 2026: "PvE maps should always have design updates from their parent maps": the RU Jelgavas Pils PvE maps follow
        // [1v1] Jelgavas Pils 0.2 (pve.py REVISION); the new names replace these.
        ("[FA] PvE 1P RU Jelgavas Pils 0.2","d040000a-cd61-5562-93e6-0de047868b69"),("[FA] PvE 1P RU Jelgavas Pils Skirmish 0.2","bdcf63f6-e7df-5f74-86c7-cea2e57c294c"),("[FA] PvE AI Easy RU Jelgavas Pils 0.1","9be8e130-0c7a-5df7-9751-8350a082b012"),("[FA] PvE AI Easy RU Jelgavas Pils Skirmish 0.1","f275995b-852d-5f6d-8b11-79c63c521bd4"),("[FA] PvE AI Medium RU Jelgavas Pils 0.1","a6ce5589-21ab-5ae2-901a-8a7a18b4a58c"),("[FA] PvE AI Medium RU Jelgavas Pils Skirmish 0.1","50cb59b5-9504-5944-b08f-4cbe9e863fde"),("[FA] PvE AI Hard RU Jelgavas Pils 0.1","e8b942be-36e2-5645-aef6-9abd169a6f74"),("[FA] PvE AI Hard RU Jelgavas Pils Skirmish 0.1","bf04e767-579b-5ba7-a2c7-04885fb9c7b3"),("[FA] PvE AI Challenge RU Jelgavas Pils 0.1","242db975-7edb-55cb-b09b-f99d38323c0e"),("[FA] PvE AI Challenge RU Jelgavas Pils Skirmish 0.1","c377ece0-05f5-5445-9cc2-5d99004974c2"),
        ("[FA] PvE 1P US Klaipeda 0.2","ae4007a5-1a38-5008-9a81-8a8242748ba0"),("[FA] PvE 1P US Klaipeda Skirmish 0.2","d6b16629-e5cb-5c07-aaa2-4d8b26f0f819"),("[FA] PvE AI Easy US Klaipeda 0.1","51a92395-3097-5d77-8921-f9f71d70f059"),("[FA] PvE AI Medium US Klaipeda 0.1","379d9d22-a347-5c5d-8409-7d863c5b4cbf"),("[FA] PvE AI Hard US Klaipeda 0.1","22a2a15b-f542-50cb-951c-3c9a9821523c"),("[FA] PvE AI Challenge US Klaipeda 0.1","c04a6f4f-8441-5974-947e-a739978c9d3c"),("[FA] PvE AI Easy US Klaipeda Skirmish 0.1","30913135-5439-50bd-bc08-7e7d89512795"),("[FA] PvE AI Medium US Klaipeda Skirmish 0.1","d5667cf1-e06c-593f-a839-84118fb34c88"),("[FA] PvE AI Hard US Klaipeda Skirmish 0.1","3b343e84-2490-5531-a65d-2acee14ea418"),("[FA] PvE AI Challenge US Klaipeda Skirmish 0.1","5167b0f4-f984-5e9e-8473-09bdbcdbc763"),
        // Lateralus 1 Dec 2026: new zone positions / playable zone, version bump; the 0.2 versions replace these.
        ("[FA] [1v1] Kadaga Military Base 0.1","5f7b5e42-b99c-503e-b5b6-35d4b20a5a27"),("[FA] [1v1] Kadaga Military Base Skirmish 0.1","47fea604-fef9-54e7-8f01-fefcff7aea43"),("[FA] [1v1] Jelgavas Pils 0.1","6743f314-1fa5-54a3-9159-a26c432f691c"),("[FA] [1v1] Jelgavas Pils Skirmish 0.1","c7c07bcd-3b29-5edf-a98c-ef69c6505245"),("[FA] [2v2] Jelgavas Pils 0.1","7564c9ed-370b-5e2f-896c-9dfd8ac0bcb1"),("[FA] [2v2] Jelgavas Pils Skirmish 0.1","5e9c3e78-fc2d-5d30-82fe-a5f359cb9d3a"),
        // Lateralus 11 Dec 2026 (thread Lateralus3): new zone values on 13 maps, version bump; the new versions replace these PvP names.
        ("[FA] [1v1] Chernyakhovsky 0.1","4df6945f-58b4-5220-9aba-a7d17dbfba7c"),("[FA] [1v1] Chernyakhovsky Skirmish 0.1","e2460289-851f-5fb2-9dc3-a6d4df08cf08"),
        ("[FA] [1v1] Dead Center 0.3","48e25d41-882f-509c-bbf4-84056665d42d"),("[FA] [1v1] Dead Center Skirmish 0.3","22788204-eeca-56fe-8274-f26e32e92f22"),("[FA] [1v1] Jelgavas Pils 0.2","6dea57a8-f301-56b4-a354-c2c3f10d84a3"),
        ("[FA] [1v1] Jelgavas Pils Skirmish 0.2","0464bc39-a5bd-5ed4-8667-529e8cf175da"),("[FA] [2v2] Chkalovsk Airbase 0.2","5fb5b69e-96ae-5b83-b705-0e6af1eaa2a6"),
        ("[FA] [2v2] Chkalovsk Airbase Skirmish 0.2","a4e435bc-7b5c-5a3e-b618-03644ad3db27"),("[FA] [2v2] Coal Mountain 0.1","9feed5d0-1a41-508c-94cf-5a92b04e8240"),
        ("[FA] [2v2] Coal Mountain Skirmish 0.1","033b297a-c289-5a6c-8b4d-3100fbd717d2"),("[FA] [2v2] Dead Center 0.2","36e941e0-bb25-5992-bca0-9df93df03b46"),
        ("[FA] [2v2] Dead Center Skirmish 0.2","9f4ac404-2b77-52c4-a072-6bccd07555ee"),("[FA] [2v2] Highway of Death 0.3","c6814016-41a5-5f10-b759-6a283c945902"),
        ("[FA] [2v2] Highway of Death Skirmish 0.3","6b8745b3-b4b1-5e5b-b4eb-9a170e7c932b"),("[FA] [2v2] Jelgavas Pils 0.2","0d3d08b4-3abb-5170-b6ba-2375fd7accc1"),
        ("[FA] [2v2] Jelgavas Pils Skirmish 0.2","15f204fe-f097-50da-a2c2-7c172137d11f"),("[FA] [3v3] Baltiisk 0.2","e1c86117-8fb3-58e3-928b-25d615ac0ee6"),
        ("[FA] [3v3] Baltiisk Skirmish 0.2","a4bf6100-c65f-5d11-9b48-944c453346f6"),("[FA] [3v3] Bay of Winds 0.1","fcc9502f-4f81-5511-afce-3982a500febc"),
        ("[FA] [3v3] Bay of Winds Skirmish 0.1","8b43cc47-8ea7-54e0-900f-84cfe42f138c"),("[FA] [4v4] Airport 0.2","fcaa167e-cad4-5d99-a8c7-919497a4a078"),("[FA] [4v4] Airport Skirmish 0.2","a13778bc-e1b2-5c16-9103-755496d4aa30"),
        ("[FA] [4v4] Cold Harbor 0.2","889ab1e1-a69f-57f0-92fb-f4ab7f4a3563"),("[FA] [4v4] Cold Harbor Skirmish 0.2","1d19658b-e450-5c7d-aa67-66c4d8c086a3"),("[FA] [4v4] Oil Rush 0.2","fe647836-d130-54cb-a5b8-eb22793b0616"),
        ("[FA] [4v4] Oil Rush Skirmish 0.2","19620acf-a9e8-5b6d-8531-9f033c2c9985"),
        // Same change: the 9 PvE titles built on those maps moved up one revision (pve.py REVISION).
        ("[FA] PvE 1P CN Dead Center 0.2","860db227-3d5b-5049-86a7-7967dd872839"),("[FA] PvE 1P CN Dead Center Skirmish 0.2","84f47bd3-4e55-5ed9-a949-d4974553fa41"),
        ("[FA] PvE 1P RU Jelgavas Pils 0.3","249b9157-53a9-54a6-8d0e-de41ccb816ea"),("[FA] PvE 1P RU Jelgavas Pils Skirmish 0.3","fc74f613-2b34-58a5-aa54-530d2db29f59"),
        ("[FA] PvE 1P Random Dead Center 0.1","ae174ba8-19a4-5ef4-b684-850b2321d85e"),("[FA] PvE 1P Random Dead Center Skirmish 0.1","85743859-daa3-5b9d-aff7-78f578cda466"),
        ("[FA] PvE 2P CN Highway 0.2","388d5560-f106-5f6c-818b-e07bf1d1cf52"),("[FA] PvE 2P CN Highway Skirmish 0.2","f1e2f821-82be-59af-91c3-74ecedaa534a"),
        ("[FA] PvE 2P RU Dead Center 0.2","ee97570e-b530-5927-81d6-c65dce8c293d"),("[FA] PvE 2P RU Dead Center Skirmish 0.2","49c75c61-af60-5ea1-bad8-94f1323ff2d6"),
        ("[FA] PvE 2P Random Dead Center 0.1","938d7621-7d65-5a0a-90be-4cf52d317738"),("[FA] PvE 2P Random Dead Center Skirmish 0.1","8473e5d5-cdbc-5dd0-8466-59d6ac84b495"),
        ("[FA] PvE 2P US Chkalovsk 0.2","c6b8b3ef-8a98-51bd-ba05-be6a497b0aa1"),("[FA] PvE 2P US Chkalovsk Skirmish 0.2","fc5c402d-5619-5116-9753-482cdbe77d54"),
        ("[FA] PvE 3P RU Airport 0.2","d6b72150-07cd-50f4-bbb3-95d261803c8d"),("[FA] PvE 3P RU Airport Skirmish 0.2","f933b7fb-9fcd-5edc-b0ac-cccedf3a6db1"),("[FA] PvE 3P US Baltiisk 0.2","b3e322b7-9400-5525-94b9-0b3b2489fbcf"),
        ("[FA] PvE 3P US Baltiisk Skirmish 0.2","6e88eba3-0353-5140-9d1d-30ddd5cad1c8"),("[FA] PvE AI Challenge CN Dead Center 0.1","8bfec410-41a9-5d91-80b0-5fae4f05d77e"),
        ("[FA] PvE AI Challenge CN Dead Center Skirmish 0.1","fb82b1e0-8ed2-5cdf-b14d-252d18c22e26"),("[FA] PvE AI Challenge CN Highway 0.1","b1d8f62f-18f1-5d36-97d0-0b5a45010035"),
        ("[FA] PvE AI Challenge CN Highway Skirmish 0.1","bed666a3-4362-54d8-b2f4-106c122d31ff"),("[FA] PvE AI Challenge RU Airport 0.1","c82c411b-5114-566d-9b06-172b7dabc31e"),
        ("[FA] PvE AI Challenge RU Airport Skirmish 0.1","e0d6b506-ed13-5401-8b89-0b772f9cb61b"),("[FA] PvE AI Challenge RU Dead Center 0.1","095f12ca-cd03-55ca-bea8-c837e1d318e3"),
        ("[FA] PvE AI Challenge RU Dead Center Skirmish 0.1","e4d57778-9d6a-5e0d-8aa1-8698d3a055bd"),("[FA] PvE AI Challenge RU Jelgavas Pils 0.2","a1a28ac9-bd3a-5074-a771-b79d2c7dfd95"),
        ("[FA] PvE AI Challenge RU Jelgavas Pils Skirmish 0.2","85c9d3d4-d3dd-58eb-baf5-a2ff793f86eb"),("[FA] PvE AI Challenge US Baltiisk 0.1","7daf9bfa-351a-5365-bd61-51cc8d6a906e"),
        ("[FA] PvE AI Challenge US Baltiisk Skirmish 0.1","fbf28d35-59c2-5deb-b01c-d95bc70f9e75"),("[FA] PvE AI Challenge US Chkalovsk 0.1","f1c4d128-f1b2-591f-8bb8-ace238998dbe"),
        ("[FA] PvE AI Challenge US Chkalovsk Skirmish 0.1","4ab7d0f2-20e9-56e7-8784-5f5fbacaef0c"),("[FA] PvE AI Easy CN Dead Center 0.1","1277e6b8-af99-5a8b-8155-af5977cb0f9c"),
        ("[FA] PvE AI Easy CN Dead Center Skirmish 0.1","24164e2b-4ad3-553e-88f1-887962e43f70"),("[FA] PvE AI Easy CN Highway 0.1","bdd9133b-f94d-511a-8b8d-30e94288c1bf"),
        ("[FA] PvE AI Easy CN Highway Skirmish 0.1","10b36989-8734-5dc9-a9dd-6cd07cf74e9b"),("[FA] PvE AI Easy RU Airport 0.1","d1db5a53-5ff8-536b-8ca3-a36e1b48f7b3"),
        ("[FA] PvE AI Easy RU Airport Skirmish 0.1","f02e074e-61a7-5761-9233-4b60f7468432"),("[FA] PvE AI Easy RU Dead Center 0.1","701fa450-bb39-5b6f-bfd1-1e24fe004ca7"),
        ("[FA] PvE AI Easy RU Dead Center Skirmish 0.1","a075e4e2-b9bd-58c2-9a72-4500ea878ab2"),("[FA] PvE AI Easy RU Jelgavas Pils 0.2","a5dbf2b5-62ef-53ac-b162-c192085685ea"),
        ("[FA] PvE AI Easy RU Jelgavas Pils Skirmish 0.2","18c70628-b1e0-50b5-847e-a4149d6a0c9f"),("[FA] PvE AI Easy US Baltiisk 0.1","bd1a4441-9548-5a87-8529-31f8da9f5857"),
        ("[FA] PvE AI Easy US Baltiisk Skirmish 0.1","0e7ac277-030c-5f46-908f-61d32e315e0c"),("[FA] PvE AI Easy US Chkalovsk 0.1","7bf04616-af5c-53de-b456-1dbd8c9efb73"),
        ("[FA] PvE AI Easy US Chkalovsk Skirmish 0.1","1b5a6424-fefd-565f-aa83-73f77e5e15f5"),("[FA] PvE AI Hard CN Dead Center 0.1","1f3ce44f-4b7c-5c35-a6c2-59c82c76a18f"),
        ("[FA] PvE AI Hard CN Dead Center Skirmish 0.1","35ab7a4a-1b73-56cc-8ebf-01c228b121d6"),("[FA] PvE AI Hard CN Highway 0.1","ed691f30-79b0-5515-ba8d-d3b48e8edf97"),
        ("[FA] PvE AI Hard CN Highway Skirmish 0.1","e6db8937-4913-59c3-a16c-e17f8c6470fe"),("[FA] PvE AI Hard RU Airport 0.1","e35b059e-d5c0-58be-bc4e-ab462951236b"),
        ("[FA] PvE AI Hard RU Airport Skirmish 0.1","445d178b-db86-5137-a2ee-2b65dfbb3fd5"),("[FA] PvE AI Hard RU Dead Center 0.1","38b5b4db-0271-5fe6-b6c9-7bd2380e83ea"),
        ("[FA] PvE AI Hard RU Dead Center Skirmish 0.1","96c7017b-b8fb-5d15-9fa0-8362ebd5c9a8"),("[FA] PvE AI Hard RU Jelgavas Pils 0.2","38be45dd-ed77-54cb-ba95-1fa0240bbdd6"),
        ("[FA] PvE AI Hard RU Jelgavas Pils Skirmish 0.2","5ceb6e3f-5076-5b13-85c1-1cb45b8778d6"),("[FA] PvE AI Hard US Baltiisk 0.1","1b9ecb1f-214f-5183-b61f-a06cdeca5460"),
        ("[FA] PvE AI Hard US Baltiisk Skirmish 0.1","875e05e3-339d-557b-ac33-48754df7141c"),("[FA] PvE AI Hard US Chkalovsk 0.1","3102a7ae-3088-5470-88fc-dffcf414c7bd"),
        ("[FA] PvE AI Hard US Chkalovsk Skirmish 0.1","8af2ed58-8b79-5c28-875f-801c6fe9f473"),("[FA] PvE AI Medium CN Dead Center 0.1","e0220795-7235-5737-86d9-6cd76a67936a"),
        ("[FA] PvE AI Medium CN Dead Center Skirmish 0.1","dca482e4-0b8c-5bc2-9ed3-6227baaa1913"),("[FA] PvE AI Medium CN Highway 0.1","1b41520b-6e5e-5183-afad-84f270e61779"),
        ("[FA] PvE AI Medium CN Highway Skirmish 0.1","7e52d608-40e4-5fa5-ad8c-cfae5caf795a"),("[FA] PvE AI Medium RU Airport 0.1","8b3e9d75-88cf-5814-abc8-3efaab39f60e"),
        ("[FA] PvE AI Medium RU Airport Skirmish 0.1","fa0897b2-f3ca-5d33-8f1c-e7039101ac8d"),("[FA] PvE AI Medium RU Dead Center 0.1","ce704a75-9326-5711-a5ce-8d65075fae20"),
        ("[FA] PvE AI Medium RU Dead Center Skirmish 0.1","7607a8ef-b03b-5c8f-aea8-e56c184faee2"),("[FA] PvE AI Medium RU Jelgavas Pils 0.2","bf36ae9c-7c8c-5437-a617-9e501870669c"),
        ("[FA] PvE AI Medium RU Jelgavas Pils Skirmish 0.2","2044b6b3-afe3-5f9b-9031-a3d1320b1244"),("[FA] PvE AI Medium US Baltiisk 0.1","f2eb4aec-8bba-58de-9c23-7dae38e1c3f1"),
        ("[FA] PvE AI Medium US Baltiisk Skirmish 0.1","fef96623-076f-56e4-bed2-ccd8b99d3a0d"),("[FA] PvE AI Medium US Chkalovsk 0.1","5c0de4f0-bea0-5f46-bb97-a6cdeb94ec1b"),
        ("[FA] PvE AI Medium US Chkalovsk Skirmish 0.1","8ed6063b-5937-555a-9458-ccc0c2f3712c"),
    };
    static void RemoveRetiredScenarios()
    {
        foreach(var (folder,guid) in RetiredScenarios)
            foreach(string root in new[]{Path.Combine(MelonEnvironment.GameRootDirectory,"Scenarios"),Path.Combine(MelonEnvironment.GameRootDirectory,"Mods","Scenarios")})
            {
                string leftover=Path.Combine(root,folder),meta=Path.Combine(leftover,"meta.json");
                if(!File.Exists(meta)||JsonNode.Parse(File.ReadAllText(meta))?["guid"]?.GetValue<string>()!=guid)continue;
                Directory.Delete(leftover,true);
                MelonLogger.Msg("FREEDOM_ARROW_SCENARIO: removed retired "+folder);
            }
    }
    // The mod manager only installs Mods and UserData. Copy packaged scenarios to the game's scenario folder.
    static void InstallScenarios()
    {
        string source=Path.Combine(Root,"scenarios");
        if(!Directory.Exists(source))return;
        try
        {
            foreach(string folder in Directory.GetDirectories(source))
            {
                // Online lobbies leave out the game's local Scenarios folder. They list Mods/Scenarios as manually downloaded.
                string target=Path.Combine(MelonEnvironment.GameRootDirectory,"Mods","Scenarios",Path.GetFileName(folder));
                string old=Path.Combine(MelonEnvironment.GameRootDirectory,"Scenarios",Path.GetFileName(folder));
                // Remove only our own old copy. A map author's copy under the same name has another GUID and stays.
                if(Directory.Exists(old)&&SameGuid(old,folder))Directory.Delete(old,true);
                Directory.CreateDirectory(target);
                foreach(string file in Directory.GetFiles(folder))
                {
                    string copy=Path.Combine(target,Path.GetFileName(file));
                    if(!File.Exists(copy)||Sha(File.ReadAllBytes(copy))!=Sha(File.ReadAllBytes(file)))File.Copy(file,copy,true);
                }
                foreach(string retired in RetiredScenarioFolders)
                {
                    if(retired==Path.GetFileName(folder))continue;
                    foreach(string root in new[]{Path.Combine(MelonEnvironment.GameRootDirectory,"Scenarios"),Path.Combine(MelonEnvironment.GameRootDirectory,"Mods","Scenarios")})
                    {
                        string leftover=Path.Combine(root,retired);
                        if(Directory.Exists(leftover)&&SameGuid(leftover,folder))Directory.Delete(leftover,true);
                    }
                }
                MelonLogger.Msg("FREEDOM_ARROW_SCENARIO: installed "+Path.GetFileName(folder));
            }
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_SCENARIO_FAILED: "+e.Message);}
        try{RemoveRetiredScenarios();}
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_SCENARIO_RETIRE_FAILED: "+e.Message);}
    }
    static bool SameGuid(string a,string b)
    {
        string Read(string folder)
        {
            string meta=Path.Combine(folder,"meta.json");
            return File.Exists(meta)?JsonNode.Parse(File.ReadAllText(meta))?["guid"]?.GetValue<string>():null;
        }
        string guid=Read(a);
        return guid!=null&&guid==Read(b);
    }
    static byte[] Decrypt(string input)
    {
        var bytes=Convert.FromBase64String(input);
        if (bytes.Length < 40 || !bytes.Take(8).SequenceEqual(Marker)) throw new InvalidDataException("Unexpected table marker");
        using var aes=Aes.Create(); aes.Key=Key; aes.IV=bytes.Skip(8).Take(16).ToArray();
        return aes.CreateDecryptor().TransformFinalBlock(bytes,24,bytes.Length-24);
    }
    static string Encrypt(byte[] input)
    {
        using var aes=Aes.Create(); aes.Key=Key; aes.GenerateIV();
        var bytes=aes.CreateEncryptor().TransformFinalBlock(input,0,input.Length);
        return Convert.ToBase64String(Marker.Concat(aes.IV).Concat(bytes).ToArray());
    }
    static JsonNode Clone(JsonNode node) => node==null ? null : JsonNode.Parse(node.ToJsonString());
    static JsonValueKind Kind(JsonNode node) => JsonTypes.Kind(node);
    static void LogDatabase(DataBaseCompiled dataBase,string sourceId)
    {
        try { MelonLogger.Msg($"FREEDOM_ARROW_DB_SOURCE {dataBase?.name} main={dataBase?.MainBuildDatabase} source={sourceId} patched={applied}"); }
        catch(Exception e) { MelonLogger.Error("FREEDOM_ARROW_DB_SOURCE_FAILED: "+e.Message); }
    }
    // Osama 26 Nov 2026 15:5x "Rearrange the order of the specs. So it's heavy, medium light cab then marine, air, rocket": the China rows take the
    // slots they already hold in the table, in this order. Ids stay, so decks keep their specs. Missing ids (Light CAB on other branches) are skipped.
    static readonly int[] ChinaSpecOrder={18,21,70,20,17,19};
    static void SpecOrder(JsonArray rows)
    {
        var pick=ChinaSpecOrder.Select(id=>rows.FirstOrDefault(r=>r?["Id"]?.GetValue<int>()==id)).Where(r=>r!=null).ToList();
        var slots=pick.Select(r=>rows.IndexOf(r)).OrderBy(i=>i).ToList();
        foreach(var r in pick)rows.Remove(r);
        for(int k=0;k<pick.Count;k++)rows.Insert(slots[k],pick[k]);
        MelonLogger.Msg("FREEDOM_ARROW_SPEC_ORDER "+string.Join(",",pick.Select(r=>r!["Id"]!.GetValue<int>())));
    }
    static void Apply(DataBaseCompiled __instance)
    {
        if (applied || failed) return;
        var original=new Dictionary<PropertyInfo,string>();
        try
        {
            var main=typeof(DataBaseCompiled).GetProperty("MainBuildDatabase") ?? throw new InvalidDataException("Missing main database flag");
            if (!(main.GetValue(__instance) is bool yes) || !yes) return;
            var compatibility=JsonNode.Parse(File.ReadAllText(Path.Combine(Root,"compatibility.json"))).AsObject();
            string assembly=Path.Combine(MelonEnvironment.GameRootDirectory,"GameAssembly.dll");
            if (!File.Exists(assembly)) assembly=Path.Combine(MelonEnvironment.GameRootDirectory,"BrokenArrow_Data","GameAssembly.dll");
            string gameHash=Sha(File.ReadAllBytes(assembly));
            if (gameHash != compatibility["game_assembly_sha256"].GetValue<string>())
            {
                try { UpdateNotice.GameUpdated(gameHash,(string)compatibility["game_version"]); } catch (Exception n) { MelonLogger.Warning("FREEDOM_ARROW_GAME_UPDATED_NOTICE off: "+n.Message); }
                throw new InvalidDataException("GameAssembly build mismatch");
            }
            var schema=JsonNode.Parse(File.ReadAllText(Path.Combine(Root,"reference-schema.json"))).AsObject();
            var prospective=new Dictionary<string,JsonArray>();
            var patchedTables=new Dictionary<string,JsonObject>();
            var ready=new Dictionary<PropertyInfo,string>();
            var receipt=new List<object>();
            foreach (var table in Files)
            {
                string path=Path.Combine(Root,"constants",table.Value);
                if (!File.Exists(path)) continue;
                var overrides=JsonNode.Parse(File.ReadAllText(path)).AsObject();
                if (overrides.Count==0) continue;
                var property=typeof(DataBaseCompiled).GetProperty(table.Key) ?? throw new InvalidDataException("Missing table "+table.Key);
                string cipher=(string)property.GetValue(__instance);
                byte[] plain=Decrypt(cipher);
                if (Sha(plain) != compatibility["source_plaintext_sha256"][table.Key].GetValue<string>())
                    throw new InvalidDataException("Source table mismatch: "+table.Key);
                var rows=RowPlanner.Apply(JsonNode.Parse(Encoding.UTF8.GetString(plain)).AsArray(),overrides,
                    compatibility["allow_new_rows"]?.GetValue<bool>()==true,
                    (id,field,before,after,added)=>receipt.Add(new {table=table.Key,id,field,before,after,action=added?"add_row":"edit"}));
                if(table.Key=="SpecializationsJson")SpecOrder(rows);   // Osama 26 Nov 2026: China spec order
                prospective[table.Key]=rows;
                patchedTables[table.Key]=overrides;
                original[property]=cipher;
                ready[property]=Encrypt(Encoding.UTF8.GetBytes(rows.ToJsonString(new JsonSerializerOptions { WriteIndented=false })));
            }
            foreach (var table in patchedTables)
            {
                if (!schema.TryGetPropertyValue(table.Key,out var linksNode)) continue;
                foreach (var patch in table.Value)
                foreach (var link in linksNode.AsObject())
                {
                    var fields=patch.Value?.AsObject();
                    if (fields==null || !fields.ContainsKey(link.Key)) continue;
                    if (!int.TryParse(fields[link.Key]?.ToJsonString(),out int value) || value<0)
                        throw new InvalidDataException("Invalid Int32 reference "+table.Key+"."+link.Key);
                    var rule=link.Value.AsArray();string target=rule[0].GetValue<string>();
                    if (value==0 && rule[1].GetValue<bool>()) continue;
                    if (!prospective.TryGetValue(target,out var targetRows))
                    {
                        string targetCipher=(string)typeof(DataBaseCompiled).GetProperty(target).GetValue(__instance);
                        byte[] bytes=Decrypt(targetCipher);
                        if (Sha(bytes)!=compatibility["source_plaintext_sha256"][target].GetValue<string>())
                            throw new InvalidDataException("Reference target table mismatch: "+target);
                        prospective[target]=targetRows=JsonNode.Parse(Encoding.UTF8.GetString(bytes)).AsArray();
                    }
                    if (value==0 || !targetRows.Any(r=>r["Id"].GetValue<int>()==value))
                        throw new InvalidDataException("Dangling reference "+table.Key+"."+link.Key+" -> "+target+" "+value);
                }
            }
            if (ready.Count==0) throw new InvalidDataException("No nonempty gameplay constants were packaged");
            if(patchedTables.ContainsKey("TurretWeaponsJson")||patchedTables.ContainsKey("SquadWeaponsJson"))
            {
                foreach(string table in WeaponCoverage.Tables)
                {
                    if(prospective.ContainsKey(table))continue;
                    byte[] bytes=Decrypt((string)typeof(DataBaseCompiled).GetProperty(table).GetValue(__instance));
                    if(Sha(bytes)!=compatibility["source_plaintext_sha256"][table].GetValue<string>())throw new InvalidDataException("Weapon dependency table mismatch: "+table);
                    prospective[table]=JsonNode.Parse(Encoding.UTF8.GetString(bytes)).AsArray();
                }
                WeaponCoverage.Validate(prospective,patchedTables);
            }
            // Commit only after every table, field, type and build precondition validates.
            foreach (var pair in ready) pair.Key.SetValue(__instance,pair.Value);
            count=receipt.Count;applied=true;
            // FA Commander unit facts (Lateralus 19 Dec 2026): squad sizes, default loadouts and abilities, from the merged tables the game now
            // runs on (AiFacts.cs). Plain JSON, read once by the commander and then dropped.
            try
            {
                foreach (var key in AiFacts.Tables)
                    AiFacts.Source[key]=prospective.TryGetValue(key,out var rows)?rows.ToJsonString():Encoding.UTF8.GetString(Decrypt((string)typeof(DataBaseCompiled).GetProperty(key).GetValue(__instance)));
            }
            catch (Exception e) { AiFacts.Source.Clear(); MelonLogger.Warning("FA_AI_FACTS off: tables not kept: "+e.Message); }
            File.WriteAllText(Path.Combine(Root,"runtime-receipt.json"),JsonSerializer.Serialize(new { package="freedomarrow.gameplay",version=PackageVersion,tables=ready.Count,fields=count,changes=receipt },new JsonSerializerOptions { WriteIndented=true }));
            MelonLogger.Msg($"FREEDOM_ARROW_APPLIED: {ready.Count} tables, {count} fields; receipt saved. This is a data-load result, not a behavior test.");
        }
        catch (Exception e)
        {
            foreach (var pair in original) try { pair.Key.SetValue(__instance,pair.Value); } catch { }
            failed=true;
            File.WriteAllText(Path.Combine(Root,"runtime-failure.txt"),e.ToString());
            MelonLogger.Error("FREEDOM_ARROW_FAILED: constants not applied; original fields restored. "+e.Message);
        }
    }
    // Player UI is owned by the native match HUD; diagnostics stay in logs.

}
