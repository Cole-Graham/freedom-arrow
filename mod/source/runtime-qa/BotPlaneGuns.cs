// Bot plane guns (Lateralus 19 Dec 2026, dev.16 test: "bots seem to try to use their plane guns against all targets, they should only try to use
// it against helicopters and enemy planes, the one exception is for guns that have strong anti-tank capability like the guns on the Su-25, A-10").
// The game's plane AI attacks a ground target in AirCombatSystem.VersusGroundTarget (helicopters and planes have their own methods,
// VersusHelicopter and VersusPlane). A prefix skips that ground attack for a plane of an FA Commander bot when the plane's default loadout has
// no ground weapon and its gun is weak (AiFacts: plane-gun ground penetration under 40; A-10, Harrier, Su-25 and AC-130 guns are 40-75 and keep
// strafing). Since 20 Dec 2026 the rule is per target: anti-tank gun, rockets aboard, or a missile that reaches this target (see Before).
// Players' planes are never touched.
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
            h.Patch(AccessTools.Method(t, "VersusPlane") ?? throw new MissingMethodException("AirCombatSystem.VersusPlane"), prefix: new HarmonyMethod(typeof(BotPlaneGuns), nameof(BeforeAir)));
            h.Patch(AccessTools.Method(t, "VersusHelicopter") ?? throw new MissingMethodException("AirCombatSystem.VersusHelicopter"), prefix: new HarmonyMethod(typeof(BotPlaneGuns), nameof(BeforeHeli)));
            // strafing runs (20 Dec): the game turns a plane's attack order on a ground unit into an AirstrikeCommand (MainCommandSystem.GetAttackCommand),
            // which never reaches VersusGroundTarget; its PreActivate picks strafe or bombing from the usable weapon groups and returns false when none is
            var at = AccessTools.TypeByName("Il2CppBrokenArrow.Client.Ecs.Commands.AirstrikeCommand") ?? throw new MissingMemberException("AirstrikeCommand");
            h.Patch(AccessTools.Method(at, "PreActivate") ?? throw new MissingMethodException("AirstrikeCommand.PreActivate"), prefix: new HarmonyMethod(typeof(BotPlaneGuns), nameof(BeforeAirstrike)));
            MelonLogger.Msg("FA_BOT_PLANE_GUNS installed: prefix on AirstrikeCommand.PreActivate (every airstrike order as it starts, all players; acts only for FA Commander bot planes: no strafing or bombing run without an anti-tank gun, unguided rockets or bombs aboard)");
            MelonLogger.Msg("FA_BOT_PLANE_GUNS installed: prefixes on AirCombatSystem.VersusGroundTarget, VersusHelicopter and VersusPlane (every plane with a target, all players; act only for FA Commander bot planes: ground attacks only with an anti-tank gun, with unguided rockets aboard, or from range with a missile that can hit the target; new plane attacks skipped with no air-to-air missile left; helicopter attacks only while a missile that can hit helicopters is aboard, checked every 0.5 s, so no gun runs on helicopters)");
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS not installed (bot fighters may strafe ground targets): " + e.Message); }
    }
    // Air targets, per attack (Lateralus 19 Dec: the rule should also cover planes that run out of air-to-air missiles, "but it shouldn't
    // interrupt attacks if they run out of air to air ammo while on an attack run"): when a bot plane takes a new air or helicopter target, it
    // may attack only if it still has an air-to-air missile aboard (a round with a seeker that hits aircraft or helicopters, quantity > 0, from
    // its AmmunitionBoxComponent; guns have no seeker). The answer holds for that target until the plane changes target, so an attack that
    // has started is never broken off. A plane with no missiles left keeps flying its patrol; the return rule sells it once its bombs and
    // missiles are used.
    static readonly Dictionary<long, bool> botPlane = new(); static readonly Dictionary<long, int> plusPlane = new();   // plusPlane: the bot, -1 when the general does not lead it
    static readonly Dictionary<long, (long target, bool allow)> attack = new(); static int airLogs;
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
    // Helicopter targets (Lateralus 21 Dec 2026: "bots are losing a lot of planes by gun running low altitude helicopters, they end up crashing
    // into the ground/buildings"): a bot plane attacks a helicopter only while it has a missile aboard that can hit helicopters (seeker > 0,
    // TargetType Helicopter = 8, quantity > 0). The answer is checked again every 0.5 s, so the attack is broken off once those missiles are
    // used and the plane never makes a gun run on a helicopter. Logs: the first 8 refusals, a total every 2 min.
    static readonly Dictionary<long, (long target, float until, bool allow)> heliAttack = new(); static int heliLogs; static long heliSkipped; static float heliTotalsAt;
    public static bool BeforeHeli(Entity planeEntity, Entity targetEntity)
    {
        if (off || !Commander.Active) return true;
        try
        {
            var w = Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;
            if (w != null && w.Pointer != world) { world = w.Pointer; skip.Clear(); botPlane.Clear(); attack.Clear(); heliAttack.Clear(); plusPlane.Clear(); }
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
            // the LLM's team: never (Osama 23 Dec 2026: "diving for helos using planes is never a good idea") after the opening
            if (!plusPlane.TryGetValue(key, out int plus)) { plus = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity).Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>()?.UID ?? -1; plusPlane[key] = plus = Commander.PlusBot(plus) ? plus : -1; }
            if (plus >= 0 && !Commander.HuntsHelis(plus)) { heliSkipped++; return false; }   // in the opening by the missile rule below, when the server says open_heli_hunt 1 (CommanderPlanes.cs)
            float now = UnityEngine.Time.unscaledTime;
            if (now >= heliTotalsAt) { heliTotalsAt = now + 120f; if (heliSkipped > 0) MelonLogger.Msg($"FA_BOT_PLANE_GUNS totals: helicopter attack frames of bot planes skipped (no anti-helicopter missile aboard) {heliSkipped}"); }
            if (heliAttack.TryGetValue(key, out var a) && a.target == tkey && now < a.until) { if (!a.allow) heliSkipped++; return a.allow; }
            bool allow = MissileFor(planeEntity, 8);
            bool changed = a.target != tkey || a.allow != allow;
            heliAttack[key] = (tkey, now + 0.5f, allow);
            if (!allow) { heliSkipped++; if (changed && heliLogs++ < 8) MelonLogger.Msg($"FA_BOT_PLANE_GUNS: {NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity).UnitData?.Name} of a bot: no missile for helicopters aboard; helicopter not attacked (no gun run at low altitude)"); }
            return allow;
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS off after first error: " + (e.InnerException ?? e).Message); return true; }
    }
    // the air-to-air missiles left against planes: how many, and how far the longest of them goes. Unknown or unlimited: 99 and 4,000
    internal static (int left, float reach) AgainstPlanes(Entity plane) => Missiles(plane, 16); internal static int AgainstHelis(Entity plane) => Missiles(plane, 8).left;
    static (int left, float reach) Missiles(Entity plane, int target)
    {
        if (!plane.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>()) return (99, 4000f); var box = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>(plane); var ammo = box.AmmunitionBox; if (ammo == null) return (99, 4000f);
        int left = 0; float reach = 0f; bool unlimited = box.InfinityAmmo.Value;
        foreach (var kv in ammo) { var c = kv.Value; var info = c?.AmmunitionInfo; if (info == null || (int)info.Seeker <= 0 || ((int)info.TargetType & target) == 0 || !unlimited && c.AmmoQuantity.Value <= 0) continue; left += unlimited ? 99 : c.AmmoQuantity.Value; reach = Math.Max(reach, Math.Max(info.LowAltRange, info.HighAltRange)); }
        return (left, reach);
    }
    internal static bool HitsHelis(Entity plane) => MissileFor(plane, 8);   // the same question as in BeforeHeli: a patrol order gives a radius for helicopters only when the attack is allowed
    static bool MissileFor(Entity plane, int targetBit)
    {
        if (!plane.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>()) return true;   // unknown: do not block
        var box = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>(plane);
        if (box.InfinityAmmo.Value) return true;
        var ammo = box.AmmunitionBox; if (ammo == null) return true;
        foreach (var kv in ammo)
        {
            var c = kv.Value; var info = c?.AmmunitionInfo; if (info == null) continue;
            if ((int)info.Seeker > 0 && ((int)info.TargetType & targetBit) != 0 && c.AmmoQuantity.Value > 0) return true;
        }
        return false;
    }
    internal static bool AirMissilesLeft(Entity plane, float reach = 0f)   // reach: only missiles that go that far (2,000: AIM-7, AMRAAM and the like, not AIM-9)
    {
        if (!plane.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>()) return true;   // unknown: do not block
        var box = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>(plane);
        if (box.InfinityAmmo.Value) return true;
        var ammo = box.AmmunitionBox; if (ammo == null) return true;
        foreach (var kv in ammo)
        {
            var c = kv.Value; var info = c?.AmmunitionInfo; if (info == null) continue;
            if ((int)info.Seeker > 0 && ((int)info.TargetType & (8 | 16)) != 0 && c.AmmoQuantity.Value > 0 && Math.Max(info.LowAltRange, info.HighAltRange) >= reach) return true;
        }
        return false;
    }
    // Ground attacks. Lateralus 20 Dec 2026 (dev.22 test: a Su-24MP with one Kh-31P made gun runs): "The only planes that should be diving
    // ground targets are those with dumb rockets, or those with anti-tank guns. SEAD and other kinds of air-to-ground missiles can be fired
    // just by flying over the target, they don't need to gun run."
    // How the game does it (GameAssembly 27387233): a plane's ground target is an AttackCommand; AttackCommand.HasValidTargetAmmo gives it the
    // attack range of the rounds aboard that can hit THIS target, and AirCombatSystem.VersusGroundTarget(plane, target, minRange, maxRange)
    // flies the plane in to that range. When the gun is the only round that can hit the target, the range is the gun's and the plane dives:
    // the Kh-31P cannot be fired at anything but a radar, so every other target was a gun run. The dev.20 rule let any plane through while it
    // had a ground round aboard, whatever the target.
    // Rule now, checked for every ground attack of an FA Commander bot plane (decision kept 0.5 s per plane and target):
    // - an anti-tank gun (A-10, Su-25, Harrier, AC-130 class: AiFacts.StrongGun): always allowed;
    // - unguided rockets aboard (direct-fire round that is not a gun round, no seeker, not laser guided, quantity > 0): allowed;
    // - else only when the game's attack range for this target is longer than every direct-fire round aboard (gun range + 50): a missile
    //   that can hit this target sets the range, so the plane launches from range and does not dive. When that missile is used up the range
    //   falls back to the gun's and the attack is skipped from then on.
    // Unguided bombs are dropped by the commander's bombing runs (Commander.Bombing, AirstrikeCommand), not through this method.
    static readonly Dictionary<long, (bool bot, bool strong)> groundPlane = new(); static readonly Dictionary<long, (long target, float until, bool allow)> groundAttack = new();
    static int allowLogs; static long allowedStrong, allowedRockets, allowedMissile; static float nextTotals;
    public static bool Before(Entity planeEntity, Entity targetEntity, float __3)
    {
        if (off || !Commander.Active) return true;
        try
        {
            var w = Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;
            if (w != null && w.Pointer != world) { world = w.Pointer; skip.Clear(); botPlane.Clear(); attack.Clear(); groundAttack.Clear(); groundPlane.Clear(); }
            long key = System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref planeEntity), tkey = System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref targetEntity);
            if (!groundPlane.TryGetValue(key, out var gp))
            {
                gp = (false, false);
                if (planeEntity.IsAlive && planeEntity.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>())
                {
                    var u = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity);
                    var owner = u.Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>(); int id = u.UnitData?.Id ?? 0;
                    gp = (owner != null && owner.IsBot && Commander.Plays(owner.UID) && AiFacts.Ready, AiFacts.StrongGun(id));
                }
                groundPlane[key] = gp;
            }
            if (!gp.bot) return true;
            float now = UnityEngine.Time.unscaledTime;
            if (now >= nextTotals) { nextTotals = now + 120f; if (allowedStrong + allowedRockets + allowedMissile + skipped > 0) MelonLogger.Msg($"FA_BOT_PLANE_GUNS totals (ground attack frames of bot planes): anti-tank gun {allowedStrong}, rockets aboard {allowedRockets}, missile from range {allowedMissile}, skipped {skipped}"); }
            if (gp.strong) { allowedStrong++; return true; }
            if (groundAttack.TryGetValue(key, out var a) && a.target == tkey && now < a.until) { if (!a.allow) skipped++; return a.allow; }
            bool rockets = Aboard(planeEntity, out float directRange);
            bool allow = rockets || __3 > directRange + 50f;
            groundAttack[key] = (tkey, now + 0.5f, allow);
            if (!allow) skipped++; else if (rockets) allowedRockets++; else allowedMissile++;
            bool first = !a.Equals(default((long, float, bool))) ? a.target != tkey || a.allow != allow : true;   // one line per new decision, not per 0.5 s
            if (first && (allow ? allowLogs++ < 16 : logs++ < 16))
            {
                string name = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(planeEntity).UnitData?.Name ?? "?";
                MelonLogger.Msg(allow
                    ? $"FA_BOT_PLANE_GUNS: {name} of a bot: ground attack allowed, {(rockets ? "unguided rockets aboard" : $"a missile aboard reaches this target from {__3:0} (its direct-fire range is {directRange:0})")}"
                    : $"FA_BOT_PLANE_GUNS: {name} of a bot: ground target not attacked: no anti-tank gun, no rockets aboard, and only its gun can hit this target (attack range {__3:0}, gun range {directRange:0})");
            }
            return allow;
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS off after first error: " + (e.InnerException ?? e).Message); return true; }
    }
    // What is aboard for ground targets (AmmunitionBoxComponent, quantity > 0). rockets = unguided rockets (direct-fire round that is not a gun
    // round, no seeker, not laser guided); bombs = any bomb (LowDragBomb 400 / HighDragBomb 410); missile = a guided round for ground targets
    // that is not anti-radar (seeker 200) and not a bomb; directRange = the longest ground range of the direct-fire rounds left (guns and
    // rockets). An unreadable ammo box gives known = false (unknown: do not block).
    internal struct Load { public bool known, rockets, bombs, missile, guidedBombs, bigBombs; public bool sead; public int bombCount, rounds; public float directRange, reach;   // rounds: all for ground targets, guns too; sead: an anti-radar missile
    }
    internal static Load Read(Entity plane)
    {
        var l = new Load();
        if (!plane.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>()) return l;
        var box = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AmmunitionBoxComponent>(plane);
        var ammo = box.AmmunitionBox; if (ammo == null) return l;
        l.known = true; bool unlimited = box.InfinityAmmo.Value;
        foreach (var kv in ammo)
        {
            var c = kv.Value; var info = c?.AmmunitionInfo; if (info == null) continue;
            if (((int)info.TargetType & (1 | 2 | 4 | 32)) == 0 || (!unlimited && c.AmmoQuantity.Value <= 0)) continue;
            if (!unlimited) l.rounds += c.AmmoQuantity.Value; if (!AiFacts.GunRound(info.Id)) l.reach = Math.Max(l.reach, info.GroundRange); if ((int)info.Seeker == 200) l.sead = true; int traj = (int)info.TrajectoryType; bool gun = AiFacts.GunRound(info.Id);
            if (traj == 10) { l.directRange = Math.Max(l.directRange, info.GroundRange); if (!gun && (int)info.Seeker == 0 && !info.LaserGuided) l.rockets = true; }   // 10 = DirectShot
            else if (traj == 400 || traj == 410) { l.bombs = true; l.bombCount += unlimited ? 1 : c.AmmoQuantity.Value; if (info.LaserGuided || (int)info.Seeker > 0) { l.guidedBombs = true; if (!AiFacts.SmallBomb(info.Id)) l.bigBombs = true; } }   // guided: laser-guided / seeker (GBU, KAB)
            else if ((int)info.Seeker != 200) l.missile = true;
        }
        return l;
    }
    static bool Aboard(Entity plane, out float directRange) { var l = Read(plane); directRange = l.directRange; return !l.known || l.rockets; }
    // For the commander's own orders (counter-battery, patrol radius): may this bot plane be sent at ground targets? Anti-tank gun, or
    // unguided rockets, bombs or a guided air-to-ground missile (not anti-radar) still aboard.
    internal static bool Striker(Entity plane, int unitId) { if (AiFacts.StrongGun(unitId)) return true; var l = Read(plane); return !l.known || l.rockets || l.bombs || l.missile; }
    internal static bool HasBombs(Entity plane) { var l = Read(plane); return !l.known || l.bombs; }
    internal static Load Bombs(Entity plane) => Read(plane);

    // Airstrike orders. An airstrike is a strafing or bombing run: the plane dives on the point. For an FA Commander bot plane it starts only
    // with an anti-tank gun, unguided rockets or bombs aboard; otherwise PreActivate answers false, as the game itself does when no weapon
    // group is usable, and the order does not start. Runs once per airstrike order, for all players; players' planes pass untouched.
    static int strikeLogs, strikeVetoLogs; static long strikeVetoes;
    public static bool BeforeAirstrike(Entity entity, ref bool __result)
    {
        if (off || !Commander.Active) return true;
        try
        {
            if (!entity.IsAlive || !entity.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>()) return true;
            var u = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(entity);
            var owner = u.Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>(); int id = u.UnitData?.Id ?? 0;
            if (owner == null || !owner.IsBot || !Commander.Plays(owner.UID) || !AiFacts.Ready) return true;
            if (u.UnitData == null || (int)u.UnitData.Type != 16) return true;   // planes only (helicopters keep the game's rules)
            bool strong = AiFacts.StrongGun(id); var l = Read(entity);
            bool allow = strong || !l.known || l.rockets || l.bombs;
            if (allow) { if (strikeLogs++ < 12) MelonLogger.Msg($"FA_BOT_PLANE_GUNS: {u.UnitData.Name} of a bot: strafing / bombing run starts ({(strong ? "anti-tank gun" : l.rockets ? "unguided rockets aboard" : l.bombs ? "bombs aboard" : "ammo unknown")})"); return true; }
            strikeVetoes++;
            if (strikeVetoLogs++ < 16) MelonLogger.Msg($"FA_BOT_PLANE_GUNS: {u.UnitData.Name} of a bot: strafing run NOT started: no anti-tank gun, no rockets, no bombs aboard (its gun stays for aircraft); {strikeVetoes} so far");
            __result = false; return false;
        }
        catch (Exception e) { off = true; MelonLogger.Warning("FA_BOT_PLANE_GUNS off after first error: " + (e.InnerException ?? e).Message); return true; }
    }
}
