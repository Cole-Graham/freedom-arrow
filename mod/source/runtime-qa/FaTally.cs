// FA loss tally (Lateralus 17 Dec 2026, thread Lateralus2, dev.9 test: "the tab screen didn't seem to be properly tracking kills and deaths at
// all ... the mod's K/D income bonus didn't seem to be functioning"). In the dev.9 vs AI match the server's match statistics (ShortStatistic,
// the Tab list's numbers and KdIncome's online source) stayed empty, and StatisticService.OnUnitDeath never ran, so nothing counted.
// This counts every player's losses on every PC from game state, with no engine hook:
// - once a second, per player: units (CountUnits, cargo and hidden included, so riders in a live transport still count) and the value of those
//   units (GetBattlefieldValue);
// - when the unit count falls, the fall in value is that player's loss (rounded to 5, as unit prices are). Riders who die with their
//   transport leave the count and the value, so they count as losses.
// - a team's kills = the other team's losses (two-team games; the same rule KdIncome uses offline).
// KdIncome uses this when the server's statistics are empty; the Tab list's bot rows show the bots' losses from it.
// Not counted: which player made a kill (see the RemoteUnitDeath probe below; per-player kills need what it logs), and a sold unit counts as a
// loss (the count and value fall the same way).
// Logging: "FA_TALLY" start line per match, first 3 readings per player, first 6 losses, a summary each minute, first error once then off.
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

internal static class FaTally
{
    sealed class P { public int Count = -1; public float Value; public float Losses; public int UnitsLost, Reads; public TeamSide Side; public string Name = ""; }
    static readonly Dictionary<int, P> players = new();
    static IntPtr session; static float next, nextReport; static bool failed; static int lossLogs, probeLogs, errs;

    static void Log(string s) => MelonLogger.Msg("FA_TALLY " + s);

    internal static void Tick()
    {
        if (failed) return;
        float now = Time.unscaledTime; if (now < next) return; next = now + 1f;
        try
        {
            GameServices.TryGetService<ScenarioController>(out var sc, false);
            var s = sc?._gameSession; var bus = sc?._eventBus;
            if (s == null || bus == null) { if (session != IntPtr.Zero) { players.Clear(); session = IntPtr.Zero; } return; }
            if (s.Pointer != session) { players.Clear(); session = s.Pointer; nextReport = now + 60f; Log($"match start: counting losses for {s._players.Count} players"); }
            foreach (var kv in s._players)
            {
                var pi = kv.Value; if (pi == null) continue;
                if (!players.TryGetValue(pi.UID, out var p)) players[pi.UID] = p = new P();
                p.Side = pi.TeamSide; p.Name = pi.PlayerName ?? "";
                var q = new CountUnitsData { WithPlayerUID = pi.UID, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true };
                var r = bus.Gameplay.CountUnits.Invoke(ref q);
                int count = r?.Count ?? 0; float value = bus.Gameplay.GetBattlefieldValue.Invoke(pi.UID);
                if (p.Reads++ < 3 && count > 0) Log($"read {p.Name} uid {pi.UID} {p.Side}: {count} units, value {value:0}");
                if (p.Count >= 0 && count < p.Count && value < p.Value)
                {
                    float lost = Mathf.Round((p.Value - value) / 5f) * 5f;
                    p.Losses += lost; p.UnitsLost += p.Count - count;
                    if (lossLogs++ < 6) Log($"loss {p.Name} uid {pi.UID} {p.Side}: {p.Count} -> {count} units, value {p.Value:0} -> {value:0} (+{lost:0}, total {p.Losses:0})");
                }
                p.Count = count; p.Value = value;
            }
            if (now >= nextReport)
            {
                nextReport = now + 60f;
                Log("minute: " + string.Join("; ", players.Where(x => x.Value.Count >= 0).Select(x => $"{x.Value.Name} {x.Value.Side} lost {x.Value.Losses:0} ({x.Value.UnitsLost} units)")));
            }
        }
        catch (Exception e) { if (errs++ == 0) { failed = true; MelonLogger.Error("FA_TALLY ERROR (tally off for this session): " + e); } }
    }

    // A player's losses by value this match; false when not counted.
    internal static bool Losses(int uid, out float losses, out int units)
    {
        losses = 0; units = 0;
        if (failed || !players.TryGetValue(uid, out var p) || p.Count < 0) return false;
        losses = p.Losses; units = p.UnitsLost; return true;
    }

    // Losses per team this match (empty until something is lost or when the tally is off). Called by KdIncome on the same Unity thread.
    internal static Dictionary<TeamSide, float> TeamLosses()
    {
        var d = new Dictionary<TeamSide, float>();
        if (failed) return d;
        foreach (var p in players.Values) if (p.Count >= 0) d[p.Side] = (d.TryGetValue(p.Side, out var v) ? v : 0f) + p.Losses;
        return d;
    }

    // Probe for per-player kills: NetworkDeathService.RemoteUnitDeath(NetworkUnitComponent, byte[]) is the online death message. Postfix,
    // reference arguments only (no ref struct), logs the first 8 messages' bytes so the killer's place in them can be read from a test log.
    // Runs for every unit death received online; does nothing after the 8th.
    internal static void Install(HarmonyLib.Harmony h)
    {
        try
        {
            var m = HarmonyLib.AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.NetworkDeathService), "RemoteUnitDeath");
            if (m == null) { Log("probe: NetworkDeathService.RemoteUnitDeath not found (per-player kills stay unknown)"); return; }
            h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(FaTally), nameof(DeathProbe)));
            Log("installed: postfix on NetworkDeathService.RemoteUnitDeath (probe, logs the first 8 death messages; runs for every unit death received online)");
        }
        catch (Exception e) { Log("probe install failed: " + e.Message); }
    }
    static void DeathProbe(Il2CppStructArray<byte> data)
    {
        if (probeLogs >= 8) return;
        try
        {
            probeLogs++;
            int n = data?.Length ?? 0; var hex = new System.Text.StringBuilder();
            for (int i = 0; i < Math.Min(n, 48); i++) hex.Append(data[i].ToString("x2"));
            Log($"probe death message {probeLogs}: {n} bytes {hex}");
        }
        catch (Exception e) { probeLogs = 8; Log("probe ERROR (probe off): " + e.Message); }
    }
}
