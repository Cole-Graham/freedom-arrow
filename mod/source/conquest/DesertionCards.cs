using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room;
using Il2CppBrokenArrow.Client.Ecs.Shop;
using Il2CppNetworkCommon.Enums;
using Il2CppBrokenArrow.Client.Ecs.Controllers;

namespace FreedomArrow.Conquest;
// More cards when a teammate abandons (Lateralus 10 Dec 2026, thread Lateralus2: "the card count should be based on the % increase in income a
// player receives ... For units with very low card counts (e.g. 1-2), its ok to just round down to +0 cards"; "abandon for the cards").
// - Abandon = the server's desertion message: NetworkUserRoomStateHandler.OnClientDeserted (0x6CE720) sets ClientInfo.Deserter. A disconnect
//   alone (Online false) only triggers the vanilla income split (FlatEconomy.cs), not cards.
// - On each abandon on the local player's team: factor = team players / (team players - abandoned). Each slot of the local player's own deck
//   gets Count = floor(original x factor) and TransportCount the same; counts only go up. 4v4 with one gone: x4/3, 3 cards -> 4, 2 -> 2.
//   The shop then reloads its deck (ShopService.ReloadCurrentDeck = ApplyNewDeck(same deck, force)).
// - Each PC changes only its own player's deck; nothing is sent. Whether the game server checks purchases against the deck it received is
//   unknown (docs/engine/desertion.md); the log shows each change for an online test.
// - The original counts are put back when the battle's shop is disposed (ShopService.Dispose), so a saved deck never keeps the extra cards.
// Hooks (not per unit, not per frame): NetworkUserRoomStateHandler.OnClientDeserted postfix, ShopService.ApplyNewDeck postfix (remembers the
// shop), ShopService.Dispose prefix. Logs: install, every abandon with the factor and each changed slot, the first error (then off).
public sealed partial class Prototype
{
    static ShopService desertionShop;
    static readonly Dictionary<IntPtr, (DeckSlotModel slot, int count, int transport)> desertionOriginal = new();
    static bool desertionFailed;
    static void InitializeDesertionCards()
    {
        try
        {
            Patch(typeof(NetworkUserRoomStateHandler), "OnClientDeserted", null, nameof(DesertedAfter));
            Patch(typeof(ShopService), "ApplyNewDeck", null, nameof(DesertionShopAfter));
            Patch(typeof(ShopService), "Dispose", nameof(DesertionShopDispose), null);
            MelonLogger.Msg("FREEDOM_ARROW_DESERTION_CARDS installed: NetworkUserRoomStateHandler.OnClientDeserted (postfix), ShopService.ApplyNewDeck (postfix), ShopService.Dispose (prefix): cards x larger side/(own side - abandoned) at battle start (uneven teams) and on abandon");
        }
        catch (Exception e) { desertionFailed = true; MelonLogger.Error("FREEDOM_ARROW_DESERTION_CARDS_FAILED install: no extra cards. " + e.Message); }
    }
    public static void DesertionShopAfter(ShopService __instance)
    {
        if (desertionFailed) return;
        desertionShop = __instance;
        RaiseOnShop();
    }
    public static void DesertionShopDispose(ShopService __instance)
    {
        if (desertionFailed) return;
        try
        {
            if (desertionOriginal.Count > 0)
            {
                foreach (var (slot, count, transport) in desertionOriginal.Values)
                    if (slot != null && !slot.WasCollected) { slot.Count = count; slot.TransportCount = transport; }
                MelonLogger.Msg($"FREEDOM_ARROW_DESERTION_CARDS battle over: {desertionOriginal.Count} deck slots back to their own counts");
            }
            desertionOriginal.Clear();
            if (desertionShop != null && desertionShop.Pointer == __instance.Pointer) desertionShop = null;
        }
        catch (Exception e) { desertionFailed = true; MelonLogger.Error("FREEDOM_ARROW_DESERTION_CARDS restore: " + e.Message); }
    }
    // Uneven teams (Lateralus 10 Dec 2026, thread Lateralus4: "make it so the new income splitting and card count increase works in games where
    // players intentionally start with uneven teams, such a starting a 1v2 game from a lobby", "make sure it works in the PvE games, such as when
    // a player tries to fight against 2 AI by themselves"): a side plays as if it had the larger side's size. Roster = every client and bot on
    // Alpha / Bravo (NetworkRoomState.AllClientsWithBots), spectators left out. Cards: x larger side / (own side - abandoned). Income: FlatEconomy.cs.
    internal static bool Roster(NetworkRoomService room, TeamSide side, out int own, out int enemy, out int online, out int stay)
    {
        own = enemy = online = stay = 0;
        var clients = room?.State?.AllClientsWithBots;
        if (clients == null || room.IsReplay || (side != TeamSide.Alpha && side != TeamSide.Bravo)) return false;
        foreach (var kv in clients)
        {
            var c = kv.Value;
            if (c == null || (c.TeamSide != TeamSide.Alpha && c.TeamSide != TeamSide.Bravo)) continue;
            if (c.TeamSide != side) { enemy++; continue; }
            own++;
            if (c.Online || c.IsBot) online++;
            if (!c.Deserter) stay++;
        }
        return own > 0 && enemy > 0;
    }
    static NetworkRoomService CurrentRoom()
    {
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm, false);
        return gm?._networkRoomService;
    }
    static bool desertionRaising;
    public static void DesertedAfter(NetworkUserRoomStateHandler __instance)
    {
        if (desertionFailed) return;
        RaiseCards(__instance._netRoomService, "abandon");
    }
    // Battle shop got its deck: an uneven start already raises the cards (no abandon needed). ReloadCurrentDeck calls ApplyNewDeck again; the
    // second pass finds nothing to raise.
    static void RaiseOnShop()
    {
        if (desertionFailed || desertionRaising) return;
        RaiseCards(CurrentRoom(), "battle shop");
    }
    static void RaiseCards(NetworkRoomService room, string why)
    {
        if (desertionRaising) return;
        desertionRaising = true;
        try
        {
            var me = room?._authService?.CurrentUser;
            if (me == null || me.Deserter || !Roster(room, me.TeamSide, out int team, out int enemy, out _, out int stay)) return;
            int size = Math.Max(team, enemy);
            if (stay <= 0 || size <= stay) { if (why == "abandon") MelonLogger.Msg($"FREEDOM_ARROW_DESERTION_CARDS {why}: own side {team} ({stay} staying), other side {enemy}: no change"); return; }
            float factor = (float)size / stay;
            var deck = desertionShop != null && !desertionShop.WasCollected ? desertionShop.GetPlayerDeck : null;
            if (deck == null) { MelonLogger.Warning($"FREEDOM_ARROW_DESERTION_CARDS {why} (own side {team}, {stay} staying, other side {enemy}) but no battle shop deck: no change"); return; }
            int changed = 0;
            var lines = new List<string>();
            foreach (var cat in deck.GetSlots)
            {
                var slots = cat.Value;
                if (slots == null) continue;
                foreach (var slot in slots)
                {
                    if (slot == null || slot.UnitID <= 0) continue;
                    if (!desertionOriginal.TryGetValue(slot.Pointer, out var orig))
                        desertionOriginal[slot.Pointer] = orig = (slot, slot.Count, slot.TransportCount);
                    int count = (int)Math.Floor(orig.count * factor + 1e-4f), transport = (int)Math.Floor(orig.transport * factor + 1e-4f);
                    if (count <= slot.Count && transport <= slot.TransportCount) continue;
                    lines.Add($"{slot.UnitID}:{slot.Count}->{Math.Max(count, slot.Count)}" + (transport > slot.TransportCount ? $" tr {slot.TransportCount}->{transport}" : ""));
                    if (count > slot.Count) slot.Count = count;
                    if (transport > slot.TransportCount) slot.TransportCount = transport;
                    changed++;
                }
            }
            if (changed == 0) return;
            MelonLogger.Msg($"FREEDOM_ARROW_DESERTION_CARDS {why}: own side {team} ({stay} staying), other side {enemy}, cards x{factor:0.###}, {changed} slots raised: {string.Join(", ", lines)}");
            desertionShop.ReloadCurrentDeck();
        }
        catch (Exception e) { desertionFailed = true; MelonLogger.Error("FREEDOM_ARROW_DESERTION_CARDS: " + e.Message + " (no more card changes this session)"); }
        finally { desertionRaising = false; }
    }
}
