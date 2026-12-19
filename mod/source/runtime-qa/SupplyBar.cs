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
    static bool broken,checkedTypes,sizeLogged,observerSaid;static float next;static int errors;
    static IntPtr world;static EntitySet units;
    sealed class Bar{public GameObject Root;public RectTransform Rt,Inner,FillRt;public Image FillImg;public IntPtr Label;
        public readonly List<RectTransform> Divs=new();public float DivMax=-1,InnerPx,PxPerUnit,Line,LastValue=-1,ActiveUntil;public Image Icon;public Color Tint;}
    static readonly Dictionary<int,Bar> bars=new();
    static readonly HashSet<int> seen=new();
    // Lateralus 3 Dec 15:1x (dev.3: "the new supply capacity doesn't seem to fill up double the starting capacity"): the log had no supply
    // levels. FREEDOM_ARROW_SUPPLY_LEVEL logs each friendly IFV-style pool when first seen and whenever it moves by 25 points or more, or
    // reaches its maximum, so a test shows how far a refill goes. At most 120 lines a game.
    static readonly Dictionary<int,float> logged=new();static int levelLines;
    static void LogLevel(Entity e,float cur,float max)
    {
        if(levelLines>=120)return;
        int id=e.GetHashCode();bool first=!logged.TryGetValue(id,out float last);
        if(!first&&Mathf.Abs(cur-last)<25f&&!(cur>=max&&last<max))return;
        logged[id]=cur;levelLines++;
        string name;try{name=NativeEcs.Read<UnitComponent>(e).UnitData?.HUDName?.Trim()??"?";}catch{name="?";}
        MelonLogger.Msg($"FREEDOM_ARROW_SUPPLY_LEVEL t {Time.timeSinceLevelLoad:0} s, {name} #{id}: {cur:0} of {max:0}{(first?" (first seen)":cur>=max?" (full)":cur>last?" (refilling)":" (spent)")}");
    }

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
            // Lateralus 19 Dec 2026 ("in replays, the IFV-style supply gauges don't appear, and from the observer's perspective the supply icon is
            // green"): bars and the four-colour crate were drawn only for the viewer's own team, so a replay or a live spectator (no team) got
            // none and saw the game's own crate (green from 0.33 up, so a half-full pool showed green). Observers now get both teams.
            bool all=ObserverRuler.Observer();
            var me=Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession?.CurrentPlayer;if(me==null&&!all)return;
            if(all&&!observerSaid){observerSaid=true;MelonLogger.Msg("FREEDOM_ARROW_SUPPLY_BAR observer view: bars and crate colours for both teams");}
            if(world!=ctx.Pointer){try{units?.Dispose();}catch{}units=ctx.GetEntities().With<UnitComponent>().AsSet();world=ctx.Pointer;Clear();errors=0;logged.Clear();levelLines=0;}
            var side=me?.TeamSide??Il2CppNetworkCommon.Enums.TeamSide.Spectators;seen.Clear();
            var list=units._entities;int n=Math.Min(units.Count,list?.Length??0);
            for(int i=0;i<n;i++)
            {
                var e=list[i];if(!e.IsAlive||!e.Has<ResupplyAbilityComponent>()||!e.Has<SupplyDataComponent>()||!e.Has<UnitLabelComponent>())continue;
                var owner=NativeEcs.Read<UnitComponent>(e).Owner;if(owner==null||(!all&&owner.TeamSide!=side))continue;
                if(!NativeEcs.Field<ResupplyAbilityComponent,bool>(e,"IsEnabled")||NativeEcs.Field<SupplyDataComponent,bool>(e,"InfinityPoints"))continue;
                float max=NativeEcs.Field<ResupplyAbilityComponent,float>(e,"MaxSupplyPoints");if(!(max>0f))continue;
                float cur=NativeEcs.Field<SupplyDataComponent,float>(e,"_currentPoints");
                float ratio=Mathf.Clamp01(cur/max);
                LogLevel(e,cur,max);
                var view=NativeEcs.Read<UnitLabelComponent>(e).Label?._label;var border=view?.BorderImage;if(border==null)continue;
                int key=e.GetHashCode();seen.Add(key);
                if(!bars.TryGetValue(key,out var b)||b.Root==null||b.Label!=view.Pointer){if(b?.Root!=null)UnityEngine.Object.Destroy(b.Root);bars[key]=b=Make(border.rectTransform,view.Pointer);}
                // 0.9.11-dev.2 (Lateralus 3 Dec 14:5x, screenshot: big green squares): Layout returned before sizing every time, so each bar kept
                // Unity's default 100 x 100 rect on the label. A bar is now shown only after Layout has sized it.
                bool sized=Layout(b,border.rectTransform);
                if(sized)Dividers(b,max);
                b.FillRt.anchorMax=new Vector2(1f,ratio);
                b.Tint=Level(ratio);b.FillImg.color=b.Tint;b.Icon=view.ResupplyIcon;
                // Lateralus 3 Dec 17:3x: shown only while the vehicle is supplying/re-arming others or being refilled, and for 10 s after.
                // Activity = its pool changed (handing out lowers it, a refill raises it) or the game flagged it as supplying this tick.
                bool supplying=false;try{supplying=NativeEcs.Field<SupplyDataComponent,bool>(e,"SuppliedUnitsOnThisTick");}catch{}
                if(supplying||(b.LastValue>=0f&&Mathf.Abs(cur-b.LastValue)>=0.5f))b.ActiveUntil=Time.unscaledTime+ShowFor;
                b.LastValue=cur;
                bool show=sized&&Time.unscaledTime<b.ActiveUntil;
                if(b.Root.activeSelf!=show)b.Root.SetActive(show);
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
        var root=new GameObject("FA_SupplyBar");root.SetActive(false);var rt=root.AddComponent<RectTransform>();rt.SetParent(parent,false);
        rt.sizeDelta=Vector2.zero;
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
    static bool layoutSaid;
    // Screen pixels per local unit of the label: from the label's corners on screen; if that gives nothing (dev.2: no size line at all, so
    // every call returned early), from the transform scale on a screen-space-overlay canvas, where world units are screen pixels.
    static bool Layout(Bar b,RectTransform border)
    {
        float h=border.rect.height;
        var canvas=border.GetComponentInParent<Canvas>();var mode=canvas!=null?canvas.renderMode:RenderMode.ScreenSpaceOverlay;
        var cam=canvas==null||mode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera??Camera.main;
        var c=new Vector3[4];border.GetWorldCorners(c);
        float screenH=Mathf.Abs(RectTransformUtility.WorldToScreenPoint(cam,c[1]).y-RectTransformUtility.WorldToScreenPoint(cam,c[0]).y);
        float pxPerUnit=h>0f&&screenH>0f?screenH/h:0f;string how="corners";
        if(!(pxPerUnit>0f)&&mode==RenderMode.ScreenSpaceOverlay){pxPerUnit=Mathf.Abs(border.lossyScale.y);how="scale";}
        if(!layoutSaid){layoutSaid=true;MelonLogger.Msg($"FREEDOM_ARROW_SUPPLY_BAR layout: canvas {mode}, camera {(cam!=null?cam.name:"none")}, label rect height {h:0.##}, on screen {screenH:0.#} px, scale {border.lossyScale.y:0.####}, {pxPerUnit:0.####} px per unit ({how})");}
        if(!(pxPerUnit>0f)||float.IsInfinity(pxPerUnit))return false;
        if(!(h>0f))h=screenH/pxPerUnit;
        float k=Screen.height/1440f;                              // Lateralus measured at 1440p
        float px(float refPx,float min)=>Mathf.Max(min,Mathf.Round(refPx*k))/pxPerUnit;   // whole screen pixels, in local units
        float outline=px(RefOutline,1f);
        if(!sizeLogged){sizeLogged=true;MelonLogger.Msg($"FREEDOM_ARROW_SUPPLY_BAR size: screen {Screen.width}x{Screen.height}, label {screenH:0} px tall, bar {Mathf.Round(RefWidth*k)}x{Mathf.Round(RefHeight*k)} px, outline {Mathf.Max(1f,Mathf.Round(RefOutline*k))}, gap {Mathf.Round(RefGap*k)}");}
        var rt=b.Rt;
        rt.anchorMin=rt.anchorMax=new Vector2(0f,1f);rt.pivot=new Vector2(1f,1f);
        rt.sizeDelta=new Vector2(px(RefWidth,3f),px(RefHeight,10f));rt.anchoredPosition=new Vector2(-px(RefGap,1f),0f);
        b.Inner.offsetMin=new Vector2(outline,outline);b.Inner.offsetMax=new Vector2(-outline,-outline);
        float barPx=Mathf.Max(10f,Mathf.Round(RefHeight*k)),linePx=Mathf.Max(1f,Mathf.Round(RefOutline*k));
        b.PxPerUnit=pxPerUnit;b.Line=outline;b.InnerPx=barPx-2f*linePx;
        return true;
    }
    // Lateralus 3 Dec 17:2x: a black divider every 250 supply, the bar keeps its 6 x 35 size and the leftover top segment stays
    // (800 = 3 full + 0.2, 1600 = 6 full + 0.4). Dividers are outline-thick and snapped to whole screen pixels, drawn over the fill.
    const float Segment=250f,ShowFor=10f;
    static void Dividers(Bar b,float max)
    {
        int n=0;for(float v=Segment;v<max-0.5f;v+=Segment)n++;
        if(b.DivMax!=max||b.Divs.Count!=n)
        {
            foreach(var d in b.Divs)if(d!=null)UnityEngine.Object.Destroy(d.gameObject);
            b.Divs.Clear();
            for(int i=0;i<n;i++)
            {
                var g=new GameObject("Div");var rt=g.AddComponent<RectTransform>();rt.SetParent(b.Inner,false);
                var im=g.AddComponent<Image>();im.color=Color.black;im.raycastTarget=false;
                rt.anchorMin=new Vector2(0f,0f);rt.anchorMax=new Vector2(1f,0f);rt.pivot=new Vector2(0.5f,0.5f);
                b.Divs.Add(rt);
            }
            b.DivMax=max;
        }
        for(int i=0;i<b.Divs.Count;i++)
        {
            var rt=b.Divs[i];if(rt==null)continue;
            float y=Mathf.Round(b.InnerPx*Segment*(i+1)/max)/b.PxPerUnit;
            rt.sizeDelta=new Vector2(0f,b.Line);rt.anchoredPosition=new Vector2(0f,y);
        }
    }
    // Lateralus 3 Dec 17:4x: "add a yellow when above 0.33 and below 0.66, and then make the bar use the same rule". The game colours the
    // label's supply crate in LabelFacade.SetResupplyIconState (0x4DABA0): 0 = BAColors.Red, below 0.33 = Orange, else Green. FA adds
    // Yellow from 0.33 to below 0.66, for the bar and the crate. That method takes a Nullable<float> (whose Harmony trampolines broke
    // before), so the crate of each friendly IFV-style unit is recoloured in LateUpdate every frame (Paint), after the game's label update.
    static Color Level(float r)=>r<=0f?Il2CppBrokenArrow.Client.Ecs.UI.BAColors.Red:r<0.33f?Il2CppBrokenArrow.Client.Ecs.UI.BAColors.Orange
        :r<0.66f?Il2CppBrokenArrow.Client.Ecs.UI.BAColors.Yellow:Il2CppBrokenArrow.Client.Ecs.UI.BAColors.Green;
    static bool paintOff;
    public static void Paint()
    {
        if(paintOff||broken||bars.Count==0)return;
        try{foreach(var b in bars.Values){var i=b.Icon;if(i!=null&&i.color!=b.Tint)i.color=b.Tint;}}
        catch(Exception x){paintOff=true;MelonLogger.Warning("FREEDOM_ARROW_SUPPLY_BAR crate colour off: "+x.Message);}
    }
}
