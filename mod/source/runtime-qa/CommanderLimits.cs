using System.Collections.Concurrent;
using Il2CppDefaultEcs;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;
// Unit limits (Osama 29 Dec 2026, 21:57: "can we make sure the AI follows unit limitations on deck building? he can have unlimited points for deck building but he can't bring above the unit limit"; Virgil V382). That evening the general's
// three bots bought 51 AT Troopers (4 to a deck) and 12 ZTZ-100 (2).
// The rule is the deck editor's (DeckHelper.GetMaxAvailabilityXp0, build 27569374): of one unit at most its number in the specialization (MaxAvailabilityXp0), one card = one unit; the first of the deck's two that has the unit counts.
// Bought minus returned may not pass it. Destroyed = used up. Returned = the game refunded the unit (RefundSystem.RefundUnit, by the hook PlaneSale has on it): planes that land, empty trucks, whatever goes back to base.
// A squad's ride belongs to the squad's card, as in the deck editor, and is not counted; a vehicle bought on its own card is, also a supply truck.
// For the general's bots. The ordinary ones stay as Lateralus set them on 17 Dec ("the only limit should be the points"); the server can turn it on for them: unit_limits 2.
internal static partial class Commander
{
    static readonly ConcurrentQueue<long> refunds = new(); static readonly HashSet<int> refunded = new(); static int limitLogs;
    // PlaneSale.After, any unit of any player
    internal static void Refunded(Entity e) { if (active && refunds.Count < 1000) refunds.Enqueue(System.Runtime.CompilerServices.Unsafe.As<Entity, long>(ref e)); }
    static bool LimitsOn(Bot b) => Tune.UnitLimits.For(b.Uid) is var v && (v >= 1.5f || v >= 0.5f && AiRules.UnitLimits.On(b.Group.Plus));
    static void LimitsReset() { refunds.Clear(); refunded.Clear(); limitLogs = 0; }
    // (used, most) of a card's unit; most 0 = no limit known or none asked for
    static (int used, int most) LimitOf(Bot b, int unit) => (b.Used.GetValueOrDefault(unit), LimitsOn(b) && gameDb?.Get(unit)?.Type != 16 ? AiFacts.DeckLimit(b.Specs, unit) : 0);   // planes have none (Osama 30 Dec 2026, 02:22: "for planes the AI doesn't need to follow unit limitations"); helicopters and the ground do
    static void Uses(Bot b, AiBuy.Buy buy, int sign)
    {
        foreach (var c in buy.Extra.Prepend(buy.Card)) b.Used[c.U.Id] = Math.Max(0, b.Used.GetValueOrDefault(c.U.Id) + sign);
        if (sign > 0 && LimitOf(b, buy.Card.U.Id) is { most: > 0 } l && l.used >= l.most && Few(limitLogs++, 60)) Log($"bot {b.Uid}: {buy.Card.U.Name.Trim()} is used up, {l.used} of {l.most}");
    }
    static void ReadRefunds() { while (refunds.TryDequeue(out long k)) if (uidByEnt.TryGetValue(k, out int u)) refunded.Add(u); }
    // a unit is gone: refunded = back in the deck
    static void Gone(Bot b, int u)
    {
        if (!b.Counted.Remove(u, out int card) || !refunded.Remove(u)) return; int unit = unitIdOf.GetValueOrDefault(u); if (unit != 0 && b.Cards.FirstOrDefault(c => c.UnitId == unit) is { } own) card = own.U.Id;   // two squads in one ride: which of them
        b.Used[card] = Math.Max(0, b.Used.GetValueOrDefault(card) - 1); S(b, "units_returned"); if (LimitOf(b, card) is { most: > 0 } l && Few(limitLogs++, 60)) Log($"bot {b.Uid}: {gameDb?.Get(card)?.Name.Trim()} came back, {l.used} of {l.most} used");
    }
}
