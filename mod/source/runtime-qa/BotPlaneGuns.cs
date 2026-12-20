// Bot plane guns (Lateralus 19 Dec 2026, dev.16 test: "bots seem to try to use their plane guns against all targets, they should only try to use
// it against helicopters and enemy planes, the one exception is for guns that have strong anti-tank capability like the guns on the Su-25, A-10").
// The game's plane AI attacks a ground target in AirCombatSystem.VersusGroundTarget (helicopters and planes have their own methods,
// VersusHelicopter and VersusPlane). A prefix skips that ground attack for a plane of an FA Commander bot when the plane's default loadout has
// no ground weapon and its gun is weak (AiFacts: plane-gun ground penetration under 40; A-10, Harrier, Su-25 and AC-130 guns are 40-75 and keep
// strafing). Since dev.20 the check is per attack on what is still aboard (see Before). Players' planes are never touched.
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
            MelonLogger.Msg("FA_BOT_PLANE_GUNS installed: prefixes on AirCombatSystem.VersusGroundTarget, VersusHelicopter and VersusPlane (every plane with a target, all players; act only for FA Commander bot planes: new ground attacks skipped once no bomb, rocket or air-to-ground missile is left (weak guns), new air attacks skipped with no air-to-air missile left; an attack already started is never broken off)");
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS not installed (bot fighters may strafe ground targets): " + e.Message); }
    }
    // Air targets, per attack (Lateralus 19 Dec: the rule should also cover planes that run out of air-to-air missiles, "but it shouldn't
    // interrupt attacks if they run out of air to air ammo while on an attack run"): when a bot plane takes a new air or helicopter target, it
    // may attack only if it still has an air-to-air missile aboard (a round with a seeker that hits aircraft or helicopters, quantity > 0, from
    // its AmmunitionBoxComponent; guns have no seeker). The answer holds for that target until the plane changes target, so an attack that
    // has started is never broken off. A plane with no missiles left keeps flying its patrol; the return rule sells it once its bombs and
    // missiles are used.
    static readonly Dictionary<long, bool> botPlane = new(); static readonly Dictionary<long, (long target, bool allow)> attack = new(); static int airLogs;
    public static bool BeforeAir(Entity planeEntity, Entity targetEntity)
    {
        if (off || !Commander.Active) return true;
        try
        {
            var w = Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;
            if (w != null && w.Pointer != world) { world = w.Pointer; skip.Clear(); botPlane.Clear(); attack.Clear(); }
            long key = System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref planeEntity), tkey = System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref targetEntity);
            if (!botPlane.TryGetValue(key, out bool bot))
            {
                bot = false;
                if (planeEntity.IsAlive && planeEntity.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>())
                {
                    var owner = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity).Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>();
                    bot = owner != null && owner.IsBot && Commander.Plays(owner.UID);
                }
                botPlane[key] = bot;
            }
            if (!bot) return true;
            if (attack.TryGetValue(key, out var a) && a.target == tkey) return a.allow;   // same attack: keep the decision
            bool allow = AirMissilesLeft(planeEntity);
            attack[key] = (tkey, allow);
            if (!allow && airLogs++ < 8)
                MelonLogger.Msg($"FA_BOT_PLANE_GUNS: {NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity).UnitData?.Name} of a bot: no air-to-air missile left; new air or helicopter target not attacked (its gun is not risked)");
            return allow;
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS off after first error: " + (e.InnerException ?? e).Message); return true; }
    }
    static bool AirMissilesLeft(Entity plane)
    {
        if (!plane.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>()) return true;   // unknown: do not block
        var box = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>(plane);
        if (box.InfinityAmmo.Value) return true;
        var ammo = box.AmmunitionBox; if (ammo == null) return true;
        foreach (var kv in ammo)
        {
            var c = kv.Value; var info = c?.AmmunitionInfo; if (info == null) continue;
            if ((int)info.Seeker > 0 && ((int)info.TargetType & (8 | 16)) != 0 && c.AmmoQuantity.Value > 0) return true;
        }
        return false;
    }
    // Ground attacks (Lateralus 19 Dec, dev.19 test: "bots keep trying to shoot their guns at ground targets too often, the fix we made so this
    // is only done with guns designed for anti-tank doesn't seem to work at all"). The first version only stopped planes whose default loadout
    // had no ground weapon at all; a plane carrying any bomb or missile was let through, and in the dev.19 shot log MiG-35s (Kh-38), F-16CJs
    // (HARM) and an F-16C (Mk 82) fired 13-43 gun rounds each. Now, per attack like the air rule: a bot plane with a weak gun (not A-10,
    // Su-25, Harrier, AC-130 class) may start a ground attack only while it still has a non-gun round that hits ground targets aboard
    // (AmmunitionBoxComponent, quantity > 0; gun rounds = the rounds of PlaneGun weapons). Once its bombs, rockets and air-to-ground
    // missiles are gone it takes no new ground target; an attack already started is not broken off.
    static readonly Dictionary<long, (long target, bool allow)> groundAttack = new(); static readonly Dictionary<long, bool> weakGunBot = new();
    public static bool Before(Entity planeEntity, Entity targetEntity)
    {
        if (off || !Commander.Active) return true;
        try
        {
            var w = Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;
            if (w != null && w.Pointer != world) { world = w.Pointer; skip.Clear(); botPlane.Clear(); attack.Clear(); groundAttack.Clear(); weakGunBot.Clear(); }
            long key = System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref planeEntity), tkey = System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref targetEntity);
            if (!weakGunBot.TryGetValue(key, out bool weak))
            {
                weak = false;
                if (planeEntity.IsAlive && planeEntity.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>())
                {
                    var u = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity);
                    var owner = u.Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>(); int id = u.UnitData?.Id ?? 0;
                    weak = owner != null && owner.IsBot && Commander.Plays(owner.UID) && AiFacts.Ready && !AiFacts.StrongGun(id);
                }
                weakGunBot[key] = weak;
            }
            if (!weak) return true;
            if (groundAttack.TryGetValue(key, out var a) && a.target == tkey) { if (!a.allow) skipped++; return a.allow; }   // same attack: keep the decision
            bool allow = GroundOrdnanceLeft(planeEntity);
            groundAttack[key] = (tkey, allow);
            if (!allow && logs++ < 12)
                MelonLogger.Msg($"FA_BOT_PLANE_GUNS: {NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity).UnitData?.Name} of a bot: no bomb, rocket or air-to-ground missile left, weak gun; new ground target not attacked");
            if (!allow) skipped++;
            return allow;
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS off after first error: " + (e.InnerException ?? e).Message); return true; }
    }
    static bool GroundOrdnanceLeft(Entity plane)
    {
        if (!plane.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>()) return true;   // unknown: do not block
        var box = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>(plane);
        if (box.InfinityAmmo.Value) return true;
        var ammo = box.AmmunitionBox; if (ammo == null) return true;
        foreach (var kv in ammo)
        {
            var c = kv.Value; var info = c?.AmmunitionInfo; if (info == null) continue;
            if (((int)info.TargetType & (1 | 2 | 4 | 32)) != 0 && !AiFacts.GunRound(info.Id) && c.AmmoQuantity.Value > 0) return true;
        }
        return false;
    }
}
