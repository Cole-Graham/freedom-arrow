using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.Transports.Components;
using Il2CppBrokenArrow.Client.Ecs.UI.Labels;
using Il2CppBrokenArrow.Client.Ecs.UI.Labels.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace FreedomArrow;
// 0.9.11 (Lateralus 3 Dec 2026, thread 1567745029781454889: "add a bar like this for vehicles with IFV supply, which shows how much supply
// is left"; "a vertical bar with a 1 pixel black outline the exact height of the flat side of the unit label ... 6 x 35 pixels (including the
// 1 pixel black outline) and has 4 pixels of space between the unit label and the black outline" at 1440p; "only IFV-style supply vehicles").
// A green bar left of the label of every friendly unit with a resupply ability (ResupplyAbilityComponent), filled from the bottom by
// SupplyDataComponent current / ResupplyAbilityComponent.MaxSupplyPoints, the same ratio the game uses for the crate colour
// (LabelSystem.UpdateResupplyStatus, GameAssembly 27085931 0x4F9CA0). Not hooked: UpdateResupplyStatus takes LabelDataComponent (object
// fields) by ref and LabelFacade.SetResupplyIconState a Nullable<float>, both argument kinds whose Harmony trampolines broke before
// (SetMissileDead, UnitInfoCard.Init). The bar is a child of the label's BorderImage, so it moves, hides and scales with the label; sizes are
// fractions of the label height (35 px at 1440p) and the outline is snapped to whole screen pixels (1 at 1080p/1440p, 2 at 4K).
static class SupplyBar
{
    const float Every=0.25f;
    const float RefHeight=35f,RefWidth=6f,RefGap=4f,RefOutline=1f;   // 1440p reference pixels (Lateralus's measurement)
    static readonly Color Fill=new(0.165f,0.749f,0.4f,1f);           // label crate green (42,191,102) from his screenshot
    static readonly Color Empty=new(0f,0f,0f,0.55f);
    static bool broken,checkedTypes,sizeLogged;static float next;static int errors;
    static IntPtr world;static EntitySet units;
    sealed class Bar{public GameObject Root;public RectTransform Rt,Inner,FillRt;public Image FillImg;public IntPtr Label;}
    static readonly Dictionary<int,Bar> bars=new();
    static readonly HashSet<int> seen=new();

    public static void Tick()
    {
        if(broken||!Runtime.InBattle||Time.unscaledTime<next)return;
        next=Time.unscaledTime+Every;
        try
        {
            if(!checkedTypes)
            {
                checkedTypes=true;
                if(!NativeEcs.Compiled<ResupplyAbilityComponent>()||!NativeEcs.Compiled<SupplyDataComponent>()||!NativeEcs.Compiled<UnitLabelComponent>())
                {broken=true;MelonLogger.Warning("FREEDOM_ARROW_SUPPLY_BAR off: supply/label components have no compiled Has/Get");return;}
                MelonLogger.Msg("FREEDOM_ARROW_SUPPLY_BAR on: supply bar beside labels of friendly IFV-style supply vehicles");
            }
            var ctx=Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;if(ctx==null||ctx._isDisposed)return;
            var me=Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession?.CurrentPlayer;if(me==null)return;
            if(world!=ctx.Pointer){try{units?.Dispose();}catch{}units=ctx.GetEntities().With<UnitComponent>().AsSet();world=ctx.Pointer;Clear();errors=0;}
            var side=me.TeamSide;seen.Clear();
            var list=units._entities;int n=Math.Min(units.Count,list?.Length??0);
            for(int i=0;i<n;i++)
            {
                var e=list[i];if(!e.IsAlive||!e.Has<ResupplyAbilityComponent>()||!e.Has<SupplyDataComponent>()||!e.Has<UnitLabelComponent>())continue;
                var owner=NativeEcs.Read<UnitComponent>(e).Owner;if(owner==null||owner.TeamSide!=side)continue;
                if(!NativeEcs.Field<ResupplyAbilityComponent,bool>(e,"IsEnabled")||NativeEcs.Field<SupplyDataComponent,bool>(e,"InfinityPoints"))continue;
                float max=NativeEcs.Field<ResupplyAbilityComponent,float>(e,"MaxSupplyPoints");if(!(max>0f))continue;
                float ratio=Mathf.Clamp01(NativeEcs.Field<SupplyDataComponent,float>(e,"_currentPoints")/max);
                var view=NativeEcs.Read<UnitLabelComponent>(e).Label?._label;var border=view?.BorderImage;if(border==null)continue;
                int key=e.GetHashCode();seen.Add(key);
                if(!bars.TryGetValue(key,out var b)||b.Root==null||b.Label!=view.Pointer){if(b?.Root!=null)UnityEngine.Object.Destroy(b.Root);bars[key]=b=Make(border.rectTransform,view.Pointer);}
                Layout(b,border.rectTransform);
                b.FillRt.anchorMax=new Vector2(1f,ratio);
                if(!b.Root.activeSelf)b.Root.SetActive(true);
            }
            foreach(var k in bars.Keys.ToList())if(!seen.Contains(k)){var b=bars[k];if(b.Root!=null)UnityEngine.Object.Destroy(b.Root);bars.Remove(k);}
        }
        // 0.9.11-dev.1 switched itself off for the whole session on the first error (Lateralus 3 Dec: shown once, then never again). Now an error
        // skips this tick only; the first 3 per game are logged.
        catch(Exception x){if(errors++<3)MelonLogger.Warning("FREEDOM_ARROW_SUPPLY_BAR tick failed (bars stay on): "+x);}
    }
    static void Clear(){foreach(var b in bars.Values)if(b.Root!=null)UnityEngine.Object.Destroy(b.Root);bars.Clear();}
    static Bar Make(RectTransform parent,IntPtr label)
    {
        var root=new GameObject("FA_SupplyBar");var rt=root.AddComponent<RectTransform>();rt.SetParent(parent,false);
        var outline=root.AddComponent<Image>();outline.color=Color.black;outline.raycastTarget=false;
        var inner=new GameObject("Back");var irt=inner.AddComponent<RectTransform>();irt.SetParent(rt,false);
        var back=inner.AddComponent<Image>();back.color=Empty;back.raycastTarget=false;
        var fill=new GameObject("Fill");var frt=fill.AddComponent<RectTransform>();frt.SetParent(irt,false);
        var fi=fill.AddComponent<Image>();fi.color=Fill;fi.raycastTarget=false;
        frt.anchorMin=Vector2.zero;frt.anchorMax=Vector2.one;frt.offsetMin=Vector2.zero;frt.offsetMax=Vector2.zero;
        irt.anchorMin=Vector2.zero;irt.anchorMax=Vector2.one;
        return new Bar{Root=root,Rt=rt,Inner=irt,FillRt=frt,FillImg=fi,Label=label};
    }
    // Size in screen pixels (Lateralus 3 Dec, after dev.1): 6 x 35 px with a 1 px black outline and a 4 px gap at 1440p, scaled by screen
    // height (4K: 9 x 53, outline 2, gap 6), top aligned with the label's top so it covers the label's flat side only. dev.1 sized it from
    // the whole label rect, and its "(RectTransform)transform" cast threw in IL2CPP before layout, so the first bars kept the default size.
    static void Layout(Bar b,RectTransform border)
    {
        float h=border.rect.height;if(!(h>0f))return;
        var c=new Vector3[4];border.GetWorldCorners(c);
        var cam=border.GetComponentInParent<Canvas>()?.worldCamera;
        float screenH=Mathf.Abs(RectTransformUtility.WorldToScreenPoint(cam,c[1]).y-RectTransformUtility.WorldToScreenPoint(cam,c[0]).y);
        if(!(screenH>0f))return;
        float pxPerUnit=screenH/h;                                // screen pixels per local unit
        float k=Screen.height/1440f;                              // Lateralus measured at 1440p
        float px(float refPx,float min)=>Mathf.Max(min,Mathf.Round(refPx*k))/pxPerUnit;   // whole screen pixels, in local units
        float outline=px(RefOutline,1f);
        if(!sizeLogged){sizeLogged=true;MelonLogger.Msg($"FREEDOM_ARROW_SUPPLY_BAR size: screen {Screen.width}x{Screen.height}, label {screenH:0} px tall, bar {Mathf.Round(RefWidth*k)}x{Mathf.Round(RefHeight*k)} px, outline {Mathf.Max(1f,Mathf.Round(RefOutline*k))}, gap {Mathf.Round(RefGap*k)}");}
        var rt=b.Rt;
        rt.anchorMin=rt.anchorMax=new Vector2(0f,1f);rt.pivot=new Vector2(1f,1f);
        rt.sizeDelta=new Vector2(px(RefWidth,3f),px(RefHeight,10f));rt.anchoredPosition=new Vector2(-px(RefGap,1f),0f);
        b.Inner.offsetMin=new Vector2(outline,outline);b.Inner.offsetMax=new Vector2(-outline,-outline);
    }
}
