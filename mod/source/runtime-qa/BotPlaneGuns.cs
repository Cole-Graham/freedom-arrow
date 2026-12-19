// Bot plane guns (Lateralus 19 Dec 2026, dev.16 test: "bots seem to try to use their plane guns against all targets, they should only try to use
// it against helicopters and enemy planes, the one exception is for guns that have strong anti-tank capability like the guns on the Su-25, A-10").
// The game's plane AI attacks a ground target in AirCombatSystem.VersusGroundTarget (helicopters and planes have their own methods,
// VersusHelicopter and VersusPlane). A prefix skips that ground attack for a plane of an FA Commander bot when the plane's default loadout has
// no ground weapon and its gun is weak (AiFacts: plane-gun ground penetration under 40; A-10, Harrier, Su-25 and AC-130 guns are 40-75 and keep
// strafing). Players' planes and planes with bombs, rockets or air-to-ground missiles are never touched; a strike plane that has used its
// ordnance is sold by the commander (MainWeaponEmpty).
// Hook: prefix on AirCombatSystem.VersusGroundTarget(Entity, Entity, float, float), a private method called every frame for every plane that
// has a ground target, for all players; it returns at once unless the commander runs (host of a vs AI match). Entity is a plain struct, no ref.
// Per plane the decision is cached (one owner/unit read per plane per match). Logs: install line, the first 8 skipped planes, the first error
// once, then the hook turns itself off.
using HarmonyLib;
using Il2CppDefaultEcs;
using MelonLoader;
namespace FreedomArrow;

internal static class BotPlaneGuns
{
    static bool off; static int logs; static IntPtr world; static long skipped;
    static readonly Dictionary<long, bool> skip = new();
    internal static void Install(HarmonyLib.Harmony h)
    {
        try
        {
            var t = AccessTools.TypeByName("Il2CppBrokenArrow.Client.Ecs.Planes.Systems.AirCombatSystem") ?? throw new MissingMemberException("AirCombatSystem");
            var m = AccessTools.Method(t, "VersusGroundTarget") ?? throw new MissingMethodException("AirCombatSystem.VersusGroundTarget");
            h.Patch(m, prefix: new HarmonyMethod(typeof(BotPlaneGuns), nameof(Before)));
            // air targets (Lateralus 19 Dec: "a MiG-31 with a khinzal ... was trying to use its gun against a helo or plane ... make them just fire
            // the khinzal missiles and then sell them"): a bot plane with no air-to-air missiles in its loadout skips air and helicopter attacks
            foreach (var name in new[] { "VersusHelicopter", "VersusPlane" })
                h.Patch(AccessTools.Method(t, name) ?? throw new MissingMethodException("AirCombatSystem." + name), prefix: new HarmonyMethod(typeof(BotPlaneGuns), nameof(BeforeAir)));
            MelonLogger.Msg("FA_BOT_PLANE_GUNS installed: prefixes on AirCombatSystem.VersusGroundTarget, VersusHelicopter and VersusPlane (every plane with a target, all players; act only for FA Commander bot planes: ground attacks skipped with no ground weapon and a weak gun, air attacks skipped with no air-to-air missiles)");
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS not installed (bot fighters may strafe ground targets): " + e.Message); }
    }
    static readonly Dictionary<long, bool> skipAir = new(); static int airLogs;
    public static bool BeforeAir(Entity planeEntity)
    {
        if (off || !Commander.Active) return true;
        try
        {
            var w = Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;
            if (w != null && w.Pointer != world) { world = w.Pointer; skip.Clear(); skipAir.Clear(); }
            long key = System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref planeEntity);
            if (!skipAir.TryGetValue(key, out bool no))
            {
                no = false;
                if (planeEntity.IsAlive && planeEntity.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>())
                {
                    var u = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity);
                    var owner = u.Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>(); int id = u.UnitData?.Id ?? 0;
                    bool air = AiFacts.AirWeapons(id);
                    if (NativeEcs.Compiled<Il2CppBrokenArrow.MissionEditor.Components.EditorObjectDataComponent>() && planeEntity.Has<Il2CppBrokenArrow.MissionEditor.Components.EditorObjectDataComponent>()
                        && Commander.PlaneAir.TryGetValue(NativeEcs.Field<Il2CppBrokenArrow.MissionEditor.Components.EditorObjectDataComponent, int>(planeEntity, "UID"), out bool chosen)) air = chosen;
                    no = owner != null && owner.IsBot && Commander.Plays(owner.UID) && AiFacts.Ready && !air;
                    if (no && airLogs++ < 8) MelonLogger.Msg($"FA_BOT_PLANE_GUNS: {u.UnitData?.Name} of bot {owner.UID}: no air-to-air missiles; air and helicopter attacks skipped (its gun is not risked)");
                }
                skipAir[key] = no;
            }
            return !no;
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS off after first error: " + (e.InnerException ?? e).Message); return true; }
    }
    public static bool Before(Entity planeEntity)
    {
        if (off || !Commander.Active) return true;
        try
        {
            var w = Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;
            if (w != null && w.Pointer != world) { world = w.Pointer; skip.Clear(); skipAir.Clear(); }
            long key = System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref planeEntity);
            if (!skip.TryGetValue(key, out bool no))
            {
                no = false;
                if (planeEntity.IsAlive && planeEntity.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>())
                {
                    var u = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity);
                    var owner = u.Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>(); int id = u.UnitData?.Id ?? 0;
                    bool ground = AiFacts.GroundOrdnance(id);   // default loadout, unless the commander chose one (Commander.PlaneGround, by unit UID)
                    if (NativeEcs.Compiled<Il2CppBrokenArrow.MissionEditor.Components.EditorObjectDataComponent>() && planeEntity.Has<Il2CppBrokenArrow.MissionEditor.Components.EditorObjectDataComponent>()
                        && Commander.PlaneGround.TryGetValue(NativeEcs.Field<Il2CppBrokenArrow.MissionEditor.Components.EditorObjectDataComponent, int>(planeEntity, "UID"), out bool chosen)) ground = chosen;
                    no = owner != null && owner.IsBot && Commander.Plays(owner.UID) && AiFacts.Ready && !ground && !AiFacts.StrongGun(id);
                    if (no && logs++ < 8) MelonLogger.Msg($"FA_BOT_PLANE_GUNS: {u.UnitData?.Name} of bot {owner.UID}: no ground weapon in its loadout, weak gun; ground attacks skipped (air and helicopter targets only)");
                }
                skip[key] = no;
            }
            if (no) skipped++;
            return !no;
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS off after first error: " + (e.InnerException ?? e).Message); return true; }
    }
}
