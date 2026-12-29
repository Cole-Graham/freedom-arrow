using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// The bar with an order's name and hotkey stands above the AIR DEFENCE TARGETS panel (Lateralus 28 Dec 2026, thread 1577130538488176651: "it makes the air
// defense targets menu jump up and down. I'm wondering if we can make the bar appear above the air defense targets menu").
// - Cause: ActualArrow's panel (FlatIncomeMod.TargetFilter) is placed each frame on top of everything that shows in the game's OrdersPanel. The game's name bar
//   and its description (ButtonHints._titleObject, ._descriptionObject) are in there, 8 units above the orders, so the panel jumped over them on every mouse-over.
// - Now: a prefix on FlatIncomeMod.TargetFilter.Place leaves the two out of that measure (scale 0 for the length of the call), so the panel stays on the orders. The
//   postfix lifts the two above the panel, by its height, also while they are off: they show at the right place from the first frame.
// - Without the panel (any unit that is not air defence) they are where the game puts them. The game places them with fixed numbers and never moves them (HUD Canvas
//   prefab: OrdersPanel/HintsTitle at y 200, HintsDescription at y 240, no layout group).
// The plane cards bottom right go up as well (Lateralus 29 Dec 2026, same thread: "make the airplane buttons move up when the player has a unit selected that opens the
// air defence targets panel"). The panel covered their lowest row (cards at y 252, panel from about 198 to 332). Now they keep the 60 units they have above the orders,
// which leaves the name bar its place.
// - The cards' Viewport and scrollbar are moved inside AirVignettePanel, not AirVignettePanel itself: FlatIncomeMod's HUD editor (F10) watches that one, and takes a
//   place it did not set as the new base, so a moved panel would run away. The Viewport is free: its ScrollRect hides the scrollbar without resizing the Viewport.
// - They come down when the panel has closed and the mouse is off them. A click on a card selects the plane and closes the panel; the second click of a double click
//   (AirVignetteButton, camera to the plane) must still hit the card.
// No game method is hooked; Place is a method of FlatIncomeMod and runs only while its panel shows. Logs: install line, first lift, first error (then off, places given back).
static class OrderHintBar
{
    const float Gap=8;   // the game's own space between the orders and the name bar
    static FieldInfo panelField,shownField,ordersField;static bool tried,off,said;
    const float CardGap=60;   // the game's own space between the orders and the plane cards
    static RectTransform planes,cards;static readonly List<(RectTransform rt,Vector2 home)> cardParts=new();static float rise;static bool cardsSaid;
    static Transform orders;static readonly List<(RectTransform rt,Vector2 home,Vector3 scale)> bars=new();static float lift;
    static void Install()
    {
        tried=true;Type t=null;
        foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){t=a.GetType("FlatIncomeMod.TargetFilter",false);if(t!=null)break;}
        if(t==null){off=true;MelonLogger.Msg("FREEDOM_ARROW_ORDER_HINT off: FlatIncomeMod TargetFilter not loaded");return;}
        const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Static;
        panelField=t.GetField("_panel",F);shownField=t.GetField("_shown",F);ordersField=t.GetField("_orders",F);var place=t.GetMethod("Place",F);
        if(panelField==null||shownField==null||ordersField==null||place==null){off=true;MelonLogger.Warning("FREEDOM_ARROW_ORDER_HINT off: FlatIncomeMod TargetFilter changed");return;}
        Melon<Runtime>.Instance.HarmonyInstance.Patch(place,prefix:new HarmonyMethod(typeof(OrderHintBar),nameof(Before)),postfix:new HarmonyMethod(typeof(OrderHintBar),nameof(After)));
        MelonLogger.Msg("FREEDOM_ARROW_ORDER_HINT installed: FlatIncomeMod.TargetFilter.Place (runs only while the AIR DEFENCE TARGETS panel shows); no game hook");
    }
    static void Fail(Exception e){off=true;MelonLogger.Error("FREEDOM_ARROW_ORDER_HINT_FAILED: the bar is back in the game's place. "+e);try{Scale(true);Lift(0);Rise(0);}catch{}}
    // once a frame in a battle
    public static void LateUpdate()
    {
        if(off||!Runtime.InBattle)return;
        try
        {
            if(!tried&&Runtime.IsApplied)Install();
            if(!tried||off||lift==0&&rise==0||(bool)shownField.GetValue(null))return;
            Lift(0);   // the panel is closed
            if(rise!=0&&!MouseOnCards())Rise(0);
        }
        catch(Exception e){Fail(e);}
    }
    static void Before()
    {
        if(off)return;
        try
        {
            var now=ordersField.GetValue(null) as Transform;
            if(!FaUi.Alive(now)){bars.Clear();cardParts.Clear();orders=null;lift=rise=0;return;}   // Place looks for it itself; ours follows with the next call
            if(!FaUi.Alive(orders)||orders.Pointer!=now.Pointer)
            {
                Lift(0);Rise(0);orders=now;bars.Clear();FindCards();
                foreach(var h in now.GetComponentsInChildren<ButtonHints>(true))
                    foreach(var go in new[]{h._titleObject,h._descriptionObject})
                        if(go!=null&&go.transform.TryCast<RectTransform>() is RectTransform r&&!bars.Any(b=>b.rt.Pointer==r.Pointer))bars.Add((r,r.anchoredPosition,r.localScale));
                if(bars.Count==0)MelonLogger.Warning("FREEDOM_ARROW_ORDER_HINT: no order name bar in the OrdersPanel");
            }
            Scale(false);
        }
        catch(Exception e){Fail(e);}
    }
    static void FindCards()
    {
        cardParts.Clear();planes=cards=null;
        var scroll=orders.parent?.Find("AirVignettePanel")?.GetComponent<ScrollRect>();
        if(scroll==null||scroll.viewport==null||scroll.content==null){MelonLogger.Warning("FREEDOM_ARROW_ORDER_HINT: no plane cards beside the OrdersPanel; they stay in the game's place");return;}
        planes=scroll.transform.TryCast<RectTransform>();cards=scroll.content;cardParts.Add((scroll.viewport,scroll.viewport.anchoredPosition));
        if(scroll.verticalScrollbar?.transform.TryCast<RectTransform>() is RectTransform bar)cardParts.Add((bar,bar.anchoredPosition));
    }
    static bool MouseOnCards()
    {
        var mouse=UnityEngine.InputSystem.Mouse.current;
        return mouse!=null&&FaUi.Alive(cards)&&cards.gameObject.activeInHierarchy&&RectTransformUtility.RectangleContainsScreenPoint(cards,mouse.position.ReadValue(),null);
    }
    static void PlaceCards(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> panel)
    {
        if(cardParts.Count==0||!FaUi.Alive(planes)||!FaUi.Alive(cards))return;
        Vector3 low=planes.InverseTransformPoint(panel[0]),high=planes.InverseTransformPoint(panel[2]);var box=planes.rect;
        float tall=Mathf.Min(cards.rect.height,box.height);   // the rows that show, from the bottom; 0 without planes
        bool inTheWay=tall>1f&&low.x<box.xMax&&high.x>box.xMin&&low.y<box.yMin+tall&&high.y>box.yMin;
        float room=planes.InverseTransformPoint(new Vector3(0f,Screen.height,0f)).y-box.yMax;   // never above the screen
        Rise(inTheWay?Mathf.Max(0f,Mathf.Min(high.y+CardGap-box.yMin,room)):0f);
        if(!cardsSaid&&rise>0){cardsSaid=true;MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_ORDER_HINT plane cards lifted {rise:0.#} above the panel (rows {tall:0.#} high, room {room:0.#})"));}
    }
    static void After()
    {
        if(off)return;
        try
        {
            Scale(true);
            if(panelField.GetValue(null) is not RectTransform panel||!FaUi.Alive(panel))return;
            // both canvases are screen overlays, so their world places are screen pixels
            var c=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);panel.GetWorldCorners(c);
            PlaceCards(c);
            if(bars.Count==0)return;
            var first=bars[0];var parent=first.rt.parent.TryCast<RectTransform>();if(parent==null)return;
            // the bars are anchored to the bottom of the OrdersPanel
            Vector3 low=parent.InverseTransformPoint(c[0]),high=parent.InverseTransformPoint(c[2]);var box=parent.rect;
            float bottom=low.y-box.yMin,top=high.y-box.yMin,home=bars.Min(b=>b.home.y),end=bars.Max(b=>b.home.y+b.rt.rect.height);
            // a player can move the panel with the HUD editor (F10): the bars go up only when it stands in their place
            bool inTheWay=low.x<box.xMax&&high.x>box.xMin&&bottom<end&&top>home;
            Lift(inTheWay?top+Gap-home:0);
            if(!said&&lift>0){said=true;MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_ORDER_HINT {bars.Count} bars lifted {lift:0.#} above the panel (home y {first.home.y:0.#})"));}
        }
        catch(Exception e){Fail(e);}
    }
    static void Scale(bool on){foreach(var b in bars)if(FaUi.Alive(b.rt)&&b.rt.gameObject.activeInHierarchy)b.rt.localScale=on?b.scale:Vector3.zero;}
    static void Lift(float up)
    {
        if(Mathf.Abs(up-lift)<0.25f)return;
        lift=up;foreach(var b in bars)if(FaUi.Alive(b.rt))b.rt.anchoredPosition=b.home+new Vector2(0,up);
    }
    static void Rise(float up)
    {
        if(Mathf.Abs(up-rise)<0.25f)return;
        rise=up;foreach(var p in cardParts)if(FaUi.Alive(p.rt))p.rt.anchoredPosition=p.home+new Vector2(0,up);
    }
}
