using System.Globalization;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.DataBase.Enums;
using Il2CppBrokenArrow.DataBase.Models;
using MelonLoader;

namespace FreedomArrow;

// Lateralus, 15 Dec 2026. Only the detailed ammunition panel owns these rows.
static class WeaponFlightCard
{
    const string Tag = "FREEDOM_ARROW_WEAPON_FLIGHT_CARD";
    const string Target = "AmmoInfoExpansionPanel.Init";
    static bool disabled;
    static int speedLogs, motorLogs, ballisticLogs, strikeLogs;

    public static void Install(HarmonyLib.Harmony h)
    {
        try
        {
            var method = AccessTools.Method(typeof(AmmoInfoExpansionPanel), "Init") ?? throw new MissingMethodException(Target);
            h.Patch(method, postfix: new HarmonyMethod(typeof(WeaponFlightCard), nameof(After)) { priority = Priority.Last });
            MelonLogger.Msg($"{Tag} installed {Target} postfix");
        }
        catch (Exception e) { disabled = true; MelonLogger.Error($"{Tag} failed to install {Target}: {e.Message}"); }
    }

    static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    static bool ShowMotor(Weapons weapon, Ammunitions ammo) =>
        weapon != null && (weapon.Type is WeaponType.MANPAD or WeaponType.SAM or WeaponType.A2AMissileRadar or WeaponType.A2AMissileIR)
        && (ammo.TargetType & (TargetType.Aircraft | TargetType.Helicopter)) != 0
        && ammo.Acceleration > 0 && ammo.BurnTime > 0;

    // Lateralus 20 Dec 2026 (thread Lateralus2): "can we also show acceleration and burn time on ballistic/hypersonics/cruise missiles ...
    // on the stats". Every round of the game's cruise type (200: cruise missiles, the air-launched hypersonics, NLOS missiles) and ballistic
    // type (300: ballistic missiles, DF-17/ZF, Dark Eagle) with a motor gets the two rows. No seeker rows for these.
    static bool ShowStrikeMotor(Ammunitions ammo) =>
        ammo.TrajectoryType is TrajectoryType.CruiseMissile or TrajectoryType.BallisticMissile && ammo.Acceleration > 0 && ammo.BurnTime > 0;

    static StatisticItem Find(AmmoInfoExpansionPanel panel, string title)
    {
        var rows = panel._activeStatisticItems;
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row?.TitleText != null && row.gameObject.activeSelf && row.TitleText.text == title) return row;
        }
        return null;
    }

    static StatisticItem AddAfter(AmmoInfoExpansionPanel panel, StatisticItem anchor,
        string title, string value, string hint)
    {
        // The pool moves the requested item to the end. This can change the anchor's index.
        panel.SetStatisticLine(title, value, -1, title, hint);
        var items = panel._activeStatisticItems;
        var row = items[items.Count - 1];
        row.transform.SetSiblingIndex(anchor.transform.GetSiblingIndex() + 1);
        return row;
    }

    static void After(AmmoInfoExpansionPanel __instance, Weapons __0, Ammunitions __1)
    {
        if (disabled || __instance == null || __1 == null) return;
        try
        {
            string title = InfoCardLocalization.TextAmmoMaxSpeed;
            if (string.IsNullOrEmpty(title) || __instance._activeStatisticItems == null) return;
            var speed = Find(__instance, title);
            float max = __1.MaxSpeed;
            // Lateralus 20 Dec 2026 (thread Lateralus2): "ballistic missiles did not show their speed on the unit card stats like I asked".
            // Vanilla writes the Max Speed row only for trajectory types 100, 110, 120 and 200 (AmmoInfoExpansionPanel.Init, game code read),
            // so a ballistic missile (type 300) had no row for the m/s change of 15 Dec to act on. It gets the row here, last on the list.
            if (speed == null && __1.TrajectoryType == TrajectoryType.BallisticMissile && max > 0)
            {
                __instance.SetStatisticLine(title, Number(max) + " m/s", -1, title, Number(max * 3.6) + " km/h");
                var added = __instance._activeStatisticItems;
                speed = added[added.Count - 1];   // the pool puts the new row last; the motor rows below go after it
                if (ballisticLogs++ < 5) MelonLogger.Msg($"{Tag} ammo {__1.Id} ballistic missile: Max Speed row added, {Number(max)} m/s");
            }
            else
            {
                if (speed?.ValueText == null) return;

                // Read the original value. Vanilla converts to km/h and rounds to a multiple of five.
                speed.ValueText.text = Number(max) + " m/s";
                var tip = speed.Tooltip;
                if (tip != null)
                {
                    var data = tip.Data;
                    data.TitleLocKey = title;
                    data.TextLocKey = Number(max * 3.6) + " km/h";
                    TipText.Put(tip,data);
                }
                if (speedLogs++ < 5) MelonLogger.Msg($"{Tag} ammo {__1.Id} speed {speed.ValueText.text}");
            }
            bool antiAir = ShowMotor(__0, __1), strike = ShowStrikeMotor(__1);
            if (!antiAir && !strike) return;

            bool zh = HeliRangeCard.Chinese();
            string acceleration = zh ? "加速度" : "Acceleration";
            string burn = zh ? "发动机工作时间" : "Burn Time";
            if (Find(__instance, acceleration) != null || Find(__instance, burn) != null) return;
            string rate = Number(__1.Acceleration) + " m/s²";
            string duration = Number(__1.BurnTime) + " s";

            var rateRow = AddAfter(__instance, speed, acceleration, rate,
                zh ? "发动机工作时，导弹每秒增加的速度，直至达到最大速度。" :
                     "Speed gained each second while the motor burns, up to maximum speed.");
            var last = AddAfter(__instance, rateRow, burn, duration,
                !antiAir ? (zh ? "发动机从点火到停止提供推力的时间。" : "Time the motor provides thrust after ignition.") :
                zh ? "发动机从点火到停止提供推力的时间。之后导弹继续滑行并减速。" :
                     "Time the motor provides thrust after ignition. The missile then coasts and slows down.");

            float distance = __1.MaxSeekerDistance;
            float angle = __1.SeekerAngle;
            if (antiAir && __1.Seeker != SeekerType.None)
            {
                // Match the range rows on the card. One map unit is two displayed metres.
                if (distance > 0)
                    last = AddAfter(__instance, last, zh ? "导引头探测距离" : "Seeker Range", Number(distance * 2) + " m",
                        zh ? "从导弹自身位置算起的导引头最大探测距离。" :
                             "Maximum seeker distance measured from the missile.");
                if (angle > 0)
                    AddAfter(__instance, last, zh ? "导引头视场角" : "Seeker FOV", Number(angle) + "°",
                        zh ? "导引头视场的总角度。" : "Full angle of the seeker's field of view.");
            }
            if (!antiAir) { if (strikeLogs++ < 5) MelonLogger.Msg($"{Tag} ammo {__1.Id} trajectory type {(int)__1.TrajectoryType}: acceleration {rate}, burn {duration}"); return; }
            if (motorLogs++ < 5) MelonLogger.Msg($"{Tag} ammo {__1.Id} acceleration {rate}, burn {duration}, seeker {(int)__1.Seeker}, card range {distance * 2} m, FOV {angle}°");
        }
        catch (Exception e)
        {
            disabled = true;
            MelonLogger.Error($"{Tag} disabled {Target} display changes for this session: {e.Message}");
        }
    }
}
