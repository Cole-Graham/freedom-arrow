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
    static int speedLogs, motorLogs;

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

    static void After(AmmoInfoExpansionPanel __instance, Weapons __0, Ammunitions __1)
    {
        if (disabled || __instance == null || __1 == null) return;
        try
        {
            string title = InfoCardLocalization.TextAmmoMaxSpeed;
            if (string.IsNullOrEmpty(title) || __instance._activeStatisticItems == null) return;
            var speed = Find(__instance, title);
            if (speed?.ValueText == null) return;

            // Read the original value. Vanilla converts to km/h and rounds to a multiple of five.
            float max = __1.MaxSpeed;
            speed.ValueText.text = Number(max) + " m/s";
            var tip = speed.Tooltip;
            if (tip != null)
            {
                var data = tip.Data;
                data.TitleLocKey = title;
                data.TextLocKey = Number(max * 3.6) + " km/h";
                tip.Data = data;
            }
            if (speedLogs++ < 5) MelonLogger.Msg($"{Tag} ammo {__1.Id} speed {speed.ValueText.text}");
            if (!ShowMotor(__0, __1)) return;

            bool zh = HeliRangeCard.Chinese();
            string acceleration = zh ? "加速度" : "Acceleration";
            string burn = zh ? "发动机工作时间" : "Burn Time";
            if (Find(__instance, acceleration) != null || Find(__instance, burn) != null) return;
            string rate = Number(__1.Acceleration) + " m/s²";
            string duration = Number(__1.BurnTime) + " s";

            // Use the game's pool. Position relative to the actual speed row, even with hidden stats.
            var items = __instance._activeStatisticItems;
            int at = speed.transform.GetSiblingIndex() + 1;
            __instance.SetStatisticLine(acceleration, rate, -1, acceleration,
                zh ? "发动机工作时，导弹每秒增加的速度，直至达到最大速度。" :
                     "Speed gained each second while the motor burns, up to maximum speed.");
            items[items.Count - 1].transform.SetSiblingIndex(at);
            __instance.SetStatisticLine(burn, duration, -1, burn,
                zh ? "发动机从点火到停止提供推力的时间。之后导弹继续滑行并减速。" :
                     "Time the motor provides thrust after ignition. The missile then coasts and slows down.");
            items[items.Count - 1].transform.SetSiblingIndex(at + 1);
            if (motorLogs++ < 5) MelonLogger.Msg($"{Tag} ammo {__1.Id} acceleration {rate}, burn {duration}");
        }
        catch (Exception e)
        {
            disabled = true;
            MelonLogger.Error($"{Tag} disabled {Target} display changes for this session: {e.Message}");
        }
    }
}
