// Economy audit (Lateralus 19 Dec 2026: "add debug logging to make sure the bots are getting and spending income just like players, including
// the extra k/d income, and that the plane selling income is going to the bot that owned the plane when it was sold"). Vs AI matches only.
// Sources, each recorded where the points actually move:
// - Income: the points each player gained inside the game's own income tick (PlayerEconomyService.Update, measured before/after by
//   FlatEconomy), split into flat and K/D by the rates FlatEconomy set for that tick.
// - Plane sales: each PlaneSale payout share, credited to the player the payout belongs to (the plane's owner at the sale), plus the sale
//   itself (owner, plane, amount).
// - Spending: every FA Commander purchase (bot, unit, cost).
// Once a minute one line per player: points then and now, income (flat / K/D), plane-sale payouts, commander spending, and "other" = the
// change not explained by those (a human's own shop purchases and non-plane refunds land there; for a bot it should stay near 0).
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

internal static class EconomyAudit
{
    sealed class Acc { public string Name = ""; public bool Bot; public string Side = ""; public float Start = float.NaN, Flat, Kd, Planes, Spent; public int Sales, Buys; }
    static readonly Dictionary<int, Acc> acc = new();
    static IntPtr session; static float next; static int minute, errs;
    static bool On => FaTally.Active;   // a vs AI match (FaTally: twin map)
    static Acc A(Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo p)
    {
        if (!acc.TryGetValue(p.UID, out var a)) acc[p.UID] = a = new Acc();
        a.Name = p.PlayerName ?? ""; a.Bot = p.IsBot; a.Side = p.TeamSide.ToString(); return a;
    }
    internal static void Income(Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo p, float credited, float kdShare)
    {
        try { if (p == null || credited == 0f) return; var a = A(p); a.Kd += credited * kdShare; a.Flat += credited * (1f - kdShare); }
        catch (Exception e) { if (errs++ < 3) MelonLogger.Warning("FA_ECONOMY_AUDIT income: " + e.Message); }
    }
    internal static void PlanePayout(Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo p, float amount)
    {
        try { if (p != null) A(p).Planes += amount; } catch (Exception e) { if (errs++ < 3) MelonLogger.Warning("FA_ECONOMY_AUDIT plane: " + e.Message); }
    }
    internal static void PlaneSold(Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo p, string plane, float amount, float seconds)
    {
        try
        {
            if (p == null) return; var a = A(p); a.Sales++;
            MelonLogger.Msg($"FA_ECONOMY_AUDIT plane sold: {plane} of {(p.IsBot ? "bot" : "player")} {p.PlayerName} (uid {p.UID}, {p.TeamSide}): {amount:0} points paid to it over {seconds:0} s");
        }
        catch (Exception e) { if (errs++ < 3) MelonLogger.Warning("FA_ECONOMY_AUDIT sale: " + e.Message); }
    }
    internal static void Spend(Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo p, float cost)
    {
        try { if (p == null) return; var a = A(p); a.Spent += cost; a.Buys++; } catch (Exception e) { if (errs++ < 3) MelonLogger.Warning("FA_ECONOMY_AUDIT spend: " + e.Message); }
    }
    internal static void Tick()
    {
        float now = Time.unscaledTime; if (now < next) return; next = now + 60f;
        try
        {
            var s = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession; if (s == null || !On) return;
            if (s.Pointer != session) { session = s.Pointer; acc.Clear(); minute = 0; foreach (var kv in s._players) if (kv.Value != null) A(kv.Value).Start = kv.Value.Points.Value; return; }
            minute++;
            foreach (var kv in s._players)
            {
                var p = kv.Value; if (p == null) continue; var a = A(p); float pts = p.Points.Value;
                if (float.IsNaN(a.Start)) { a.Start = pts; continue; }
                float change = pts - a.Start, other = change - a.Flat - a.Kd - a.Planes + a.Spent;
                if (!a.Bot || a.Flat + a.Kd + a.Planes + a.Spent > 0f || Commander.Plays(p.UID))   // the twin map's empty bot slots stay quiet
                    MelonLogger.Msg($"FA_ECONOMY_AUDIT minute {minute}: {(a.Bot ? "bot" : "player")} {a.Name} (uid {p.UID}, {a.Side}): points {a.Start:0} -> {pts:0}; income +{a.Flat + a.Kd:0} (flat +{a.Flat:0}, K/D +{a.Kd:0}); plane-sale payouts +{a.Planes:0} ({a.Sales} sale(s)); commander spent {a.Spent:0} in {a.Buys} buy(s); other {other:+0;-0;0}");
                a.Start = pts; a.Flat = a.Kd = a.Planes = a.Spent = 0f; a.Sales = a.Buys = 0;
            }
        }
        catch (Exception e) { if (errs++ < 3) MelonLogger.Warning("FA_ECONOMY_AUDIT: " + e.Message); }
    }
}
