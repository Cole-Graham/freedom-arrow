// The worth of what really fights on both sides, one number for the server: worth_ratio, the general's side divided by the players' side (Osama 30 Dec 2026, 00:04: the general earns more when "the worth of his units are 0.8 of the enemy
// team" and less when they "are worth 1.4 of the enemy"; 00:1x: "supplies don't count for unit worth", "and planes dont"; Virgil V406). All living ground units, squads and helicopters of a side at the price of their card, also those aboard.
// Left out: planes, supply units (cargo trucks; trucks and helicopters that lift cargo and have no seats), pilots (they cost nothing), money. The server uses it for the income only (income.py) and takes it out of the state before the question
// goes to DeepSeek: he must not know what the enemy really has (Osama 28 Dec 2026: "No don't let Deepseek see the whole army").
// Counted in Picture(), every 2 s, on the host. Log at every question: "FA_GENERAL worth". The first error is logged once, then no number is sent for that match and the server falls back to its own estimate.
using System;
using System.Collections.Generic;
using Il2CppBrokenArrow.Shared.Ecs.Components;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly Dictionary<long, bool> fightsOf = new(); static float worthOurs, worthTheirs; static int worthLeftOut; static bool worthBroken;
    static void WorthReset() { fightsOf.Clear(); worthOurs = worthTheirs = 0f; worthLeftOut = 0; worthBroken = false; }
    static void WorthBegin() { worthOurs = worthTheirs = 0f; worthLeftOut = 0; }
    static bool SupplyUnit(AiUnit u) => u.Type is 4 or 8 && (u.Role == AiUnit.CargoTruck || u.Seats == 0 && AiFacts.Lift(u.Id) > 0f);
    static void WorthAdd(Il2CppDefaultEcs.Entity e, long k, (string side, int cost, int role, int type) u)
    {
        if (llm == null || worthBroken || u.side is not ("Alpha" or "Bravo")) return;
        try
        {
            if (e.Has<DeadComponent>() || e.Has<DeathComponent>()) return;   // a wreck keeps its entity for a while
            if (!fightsOf.TryGetValue(k, out bool fights)) { int id = NativeEcs.Read<UnitComponent>(e)?.UnitData?.Id ?? 0; var card = id > 0 ? gameDb?.Get(id) : null; fights = fightsOf[k] = u.type != 16 && (card == null || !SupplyUnit(card)); }
            if (!fights) worthLeftOut++; else if (u.side == llmSide) worthOurs += u.cost; else worthTheirs += u.cost;
        }
        catch (Exception x) { worthBroken = true; Err("worth of both sides, no worth_ratio for the rest of this match", x); }
    }
    static float? WorthRatio() => worthBroken || worthOurs <= 0f || worthTheirs <= 0f ? null : (float)Math.Round(Math.Clamp(worthOurs / worthTheirs, 0.01f, 99f), 2);   // never 0: the bridge refuses that, and he would fall silent (TARS #862 H)
    static void WorthLog(float age) => MelonLoader.MelonLogger.Msg(FormattableString.Invariant($"FA_GENERAL worth t={age:0} ours={worthOurs:0} theirs={worthTheirs:0} ratio={WorthRatio()?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) ?? "none"} (ground and helicopters, {worthLeftOut} planes and supply units left out)"));
}
