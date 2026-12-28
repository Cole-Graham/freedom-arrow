using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Shop.UI;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The points/income corner of the shop button, each frame of a match, for the lines we add there: PlaneSale (RefundRings.cs: "+N" per minute and a ring for each sold plane),
// KdIncomeHud (amber K/D "+N") and ServerMoney (which player's points to watch).
// Lateralus 26 Dec 2026 17:54 PST (thread Lateralus2): "the UI indicator for the plane sale refund amount per minute went missing at some point".
// All three were postfixes on MainShopButtonUI.GameUpdate. Broken Arrow 1.5.0 (Steam 27387233, 16 Dec) compiles that method into its only caller,
// ShopPanelUI.Update: one direct native caller in 27085931, none in 1.5.0, so the hooks still installed but never ran. Logs: plane_sale_hud in
// 7 of 7 sessions with a sale up to 0.9.13c, in 0 of 10 from 0.9.15-dev.2 on.
// ShopPanelUI.Update has one direct caller, EcsLoader.Update. It returns early when the panel is disposed, has no card grid or shows a spectator;
// this does the same, and passes the player it shows (GameSessionContext.CurrentPlayer).
static class ShopHud
{
    static bool broken,ran;static IntPtr panel;static MainShopButtonUI button;
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(ShopPanelUI),"Update")??throw new MissingMethodException("ShopPanelUI.Update"),
            postfix:new HarmonyMethod(typeof(ShopHud),nameof(After)));
        MelonLogger.Msg("FREEDOM_ARROW_SHOP_HUD installed: ShopPanelUI.Update (postfix, once per frame in a match); draws the plane-sale and K/D income lines at the shop button");
    }
    public static void SceneChanged(){panel=IntPtr.Zero;button=null;}
    static void After(ShopPanelUI __instance)
    {
        if(broken||__instance==null)return;
        try
        {
            if(__instance._disposed||__instance._isSpectator||__instance._cardGrid==null)return;
            PlayerInfo player=__instance._session?.CurrentPlayer;if(player==null)return;
            if(panel!=__instance.Pointer||button==null){button=__instance._view?.ShopButton;panel=__instance.Pointer;}
            if(button==null)return;
            if(!ran){ran=true;DiagnosticLog.Write("shop_hud_first_run",new{t=Time.time,player=player.PlayerName});MelonLogger.Msg("FREEDOM_ARROW_SHOP_HUD running: first frame with the shop button");}
            PlaneSale.Hud(button,player);
            KdIncomeHud.Shop(button,player);
            ServerMoney.Hud(player);
        }
        catch(Exception e){broken=true;DiagnosticLog.Write("shop_hud_failed",new{error=e.ToString()});MelonLogger.Error("FREEDOM_ARROW_SHOP_HUD_FAILED: plane-sale and K/D income lines off for this session. "+e.Message);}
    }
}
