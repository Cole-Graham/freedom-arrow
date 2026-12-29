using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The bar with an order's name and hotkey stands above the AIR DEFENCE TARGETS panel (Lateralus 28 Dec 2026, thread 1577130538488176651: "it makes the air
// defense targets menu jump up and down. I'm wondering if we can make the bar appear above the air defense targets menu").
// - Cause: ActualArrow's panel (FlatIncomeMod.TargetFilter) is placed each frame on top of everything that shows in the game's OrdersPanel. The game's name bar
//   and its description (ButtonHints._titleObject, ._descriptionObject) are in there, 8 units above the orders, so the panel jumped over them on every mouse-over.
// - Now: a prefix on FlatIncomeMod.TargetFilter.Place leaves the two out of that measure (scale 0 for the length of the call), so the panel stays on the orders. The
//   postfix lifts the two above the panel, by its height, also while they are off: they show at the right place from the first frame.
// - Without the panel (any unit that is not air defence) they are where the game puts them. The game places them with fixed numbers and never moves them (HUD Canvas
//   prefab: OrdersPanel/HintsTitle at y 200, HintsDescription at y 240, no layout group).
// No game method is hooked; Place is a method of FlatIncomeMod and runs only while its panel shows. Logs: install line, first lift, first error (then off, places given back).
static class OrderHintBar
{
    const float Gap=8;   // the game's own space between the orders and the name bar
    static FieldInfo panelField,shownField,ordersField;static bool tried,off,said;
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
    static void Fail(Exception e){off=true;MelonLogger.Error("FREEDOM_ARROW_ORDER_HINT_FAILED: the bar is back in the game's place. "+e);try{Scale(true);Lift(0);}catch{}}
    // once a frame in a battle
    public static void LateUpdate()
    {
        if(off||!Runtime.InBattle)return;
        try
        {
            if(!tried&&Runtime.IsApplied)Install();
            if(tried&&!off&&lift!=0&&!(bool)shownField.GetValue(null))Lift(0);   // the panel is closed
        }
        catch(Exception e){Fail(e);}
    }
    static void Before()
    {
        if(off)return;
        try
        {
            var now=ordersField.GetValue(null) as Transform;
            if(!FaUi.Alive(now)){bars.Clear();orders=null;lift=0;return;}   // Place looks for it itself; ours follows with the next call
            if(!FaUi.Alive(orders)||orders.Pointer!=now.Pointer)
            {
                orders=now;bars.Clear();lift=0;
                foreach(var h in now.GetComponentsInChildren<ButtonHints>(true))
                    foreach(var go in new[]{h._titleObject,h._descriptionObject})
                        if(go!=null&&go.transform.TryCast<RectTransform>() is RectTransform r&&!bars.Any(b=>b.rt.Pointer==r.Pointer))bars.Add((r,r.anchoredPosition,r.localScale));
                if(bars.Count==0)MelonLogger.Warning("FREEDOM_ARROW_ORDER_HINT: no order name bar in the OrdersPanel");
            }
            Scale(false);
        }
        catch(Exception e){Fail(e);}
    }
    static void After()
    {
        if(off||bars.Count==0)return;
        try
        {
            Scale(true);
            if(panelField.GetValue(null) is not RectTransform panel||!FaUi.Alive(panel))return;
            var first=bars[0];var parent=first.rt.parent.TryCast<RectTransform>();if(parent==null)return;
            // both canvases are screen overlays, so their world places are screen pixels; the bars are anchored to the bottom of the OrdersPanel
            var c=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);panel.GetWorldCorners(c);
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
}
