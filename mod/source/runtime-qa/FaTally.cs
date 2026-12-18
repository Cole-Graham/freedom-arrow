// FA loss tally (Lateralus 17 Dec 2026, thread Lateralus2, dev.9 test: "the tab screen didn't seem to be properly tracking kills and deaths at
// all ... the mod's K/D income bonus didn't seem to be functioning"; then "if a unit worth 35 point dies then it counts as 35"). In the dev.9
// vs AI match the server's match statistics (ShortStatistic, the Tab list's numbers and KdIncome's online source) stayed empty, and
// StatisticService.OnUnitDeath never ran, so nothing counted.
// This counts every player's losses on every PC from game state, with no engine hook. Once a second, per player:
// - units by UID (CountUnits, cargo and hidden included, so riders in a live transport are not lost) and the value of the player's units
//   (GetBattlefieldValue, the game's own price, options included);
// - a new unit's price = the rise in value that second. When several units come at once (infantry with its transport, the deployment
//   wave), the rise is split by each unit's base price in the unit database (GetUnitInfo name), rounded to 5;
// - a unit that is gone counts its price as a loss, once. Riders who die with their transport are gone too, so they count.
// - a team's kills = the other team's losses (two-team games; the same rule KdIncome uses offline).
// KdIncome uses this when the server's statistics are empty; the Tab list's bot rows show the bots' losses from it.
// Not counted: which player made a kill (see the RemoteUnitDeath probe below), and a sold unit counts as a loss (it leaves the same way).
// Logging: "FA_TALLY" start line per match, first 3 readings per player, first 8 priced units, first 6 losses, a summary each minute,
// first error once then off.
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

internal static class FaTally
{
    sealed class P { public float Value = -1; public float Losses; public int UnitsLost, Reads; public TeamSide Side; public string Name = ""; public readonly Dictionary<int, float> Price = new(); }
    static readonly Dictionary<int, P> players = new();
    static Dictionary<string, int> basePrice;
    static IntPtr session; static float next, nextReport; static bool failed; static int lossLogs, priceLogs, probeLogs, errs;

    static void Log(string s) => MelonLogger.Msg("FA_TALLY " + s);

    static int BasePrice(EcsEventBus bus, int uid)
    {
        if (basePrice == null)
        {
            basePrice = new();
            GameServices.TryGetService<DataBaseService>(out var db, false);
            if (db != null) foreach (var u in Commander.Each(db.GetAllUnits())) if (u != null && u.Cost > 0 && !string.IsNullOrEmpty(u.Name)) basePrice.TryAdd(u.Name, u.Cost);
            Log($"unit database: {basePrice.Count} priced names");
        }
        string name = null, groups = null;
        try { if (!bus.Gameplay.GetUnitInfo.Invoke(uid, out name, out groups)) return 0; } catch { return 0; }
        return name != null && basePrice.TryGetValue(name, out var c) ? c : 0;
    }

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
            var live = new HashSet<int>(); var fresh = new List<int>();
            foreach (var kv in s._players)
            {
                var pi = kv.Value; if (pi == null) continue;
                if (!players.TryGetValue(pi.UID, out var p)) players[pi.UID] = p = new P();
                p.Side = pi.TeamSide; p.Name = pi.PlayerName ?? "";
                var q = new CountUnitsData { WithPlayerUID = pi.UID, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true };
                var r = bus.Gameplay.CountUnits.Invoke(ref q);
                float value = bus.Gameplay.GetBattlefieldValue.Invoke(pi.UID);
                live.Clear(); fresh.Clear();
                if (r != null) foreach (var u in r) { live.Add(u); if (!p.Price.ContainsKey(u)) fresh.Add(u); }
                if (p.Reads++ < 3 && live.Count > 0) Log($"read {p.Name} uid {pi.UID} {p.Side}: {live.Count} units, value {value:0}");
                // gone: each counts its own price, once
                foreach (var u in p.Price.Keys.Where(u => !live.Contains(u)).ToList())
                {
                    float lost = p.Price[u]; p.Price.Remove(u); p.Losses += lost; p.UnitsLost++;
                    if (lossLogs++ < 6) Log($"loss {p.Name} uid {pi.UID} {p.Side}: unit {u} ({lost:0}), total {p.Losses:0}");
                }
                // new: the value rise this second, split by base price
                if (fresh.Count > 0)
                {
                    float kept = p.Price.Values.Sum(), rise = Math.Max(0f, value - kept);
                    var bases = fresh.Select(u => BasePrice(bus, u)).ToList(); float sum = bases.Sum();
                    for (int i = 0; i < fresh.Count; i++)
                    {
                        float share = sum > 0 ? rise * bases[i] / sum : rise / fresh.Count;
                        p.Price[fresh[i]] = Mathf.Round(share / 5f) * 5f;
                        if (priceLogs++ < 8) Log($"priced {p.Name} unit {fresh[i]}: {p.Price[fresh[i]]:0} (value rise {rise:0} over {fresh.Count} new unit(s), base {bases[i]})");
                    }
                }
                p.Value = value;
            }
            if (now >= nextReport)
            {
                nextReport = now + 60f;
                Log("minute: " + string.Join("; ", players.Where(x => x.Value.Value >= 0).Select(x => $"{x.Value.Name} {x.Value.Side} lost {x.Value.Losses:0} ({x.Value.UnitsLost} units)")));
            }
        }
        catch (Exception e) { if (errs++ == 0) { failed = true; MelonLogger.Error("FA_TALLY ERROR (tally off for this session): " + e); } }
    }

    // A player's losses by value this match; false when not counted.
    internal static bool Losses(int uid, out float losses, out int units)
    {
        losses = 0; units = 0;
        if (failed || !players.TryGetValue(uid, out var p) || p.Value < 0) return false;
        losses = p.Losses; units = p.UnitsLost; return true;
    }

    // Losses per team this match (empty until something is lost or when the tally is off). Called by KdIncome on the same Unity thread.
    internal static Dictionary<TeamSide, float> TeamLosses()
    {
        var d = new Dictionary<TeamSide, float>();
        if (failed) return d;
        foreach (var p in players.Values) if (p.Value >= 0) d[p.Side] = (d.TryGetValue(p.Side, out var v) ? v : 0f) + p.Losses;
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
