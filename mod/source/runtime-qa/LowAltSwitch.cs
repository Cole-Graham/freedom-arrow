using System.Collections;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Tooltip;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace FreedomArrow;
// Low-altitude range switch for long-range SAMs (Lateralus 28 Dec 2026, thread 1577770382537134193: "I want it to change the low altitude range multiplier with options of
// 1.0, 1.5, and full", "It should only apply to planes", "it should only change the range multiplier, not the optics multiplier").
// - Row "LOW ALT  x1.0  x1.5  FULL" at the bottom of ActualArrow's AIR DEFENCE TARGETS panel (FlatIncomeMod.TargetFilter). Per unit, for all selected units at once; FULL
//   (the radar's own multiplier, x2) at the start of each match. No button is lit when the selected units differ.
// - Range: in the existing BattleSystemHelpers.GetAmmoShootingDistance postfix (HeliRange.RangeAfter, no new game hook) the range against a plane at low altitude is at most
//   the round's low range x the setting. With the radar off the range is already x1.0. Helicopters, missiles, high planes, sight and the search radius are not touched.
//   The game's targeting reticle works out its range itself (docs/engine/low-altitude-and-air-sight.md 5e), so it still shows the full range.
// - The panel also opens for the other units with the long-range radar (NASAMS, HQ-6A, HQ-11 ...; Lateralus: "Yes"): a postfix on FlatIncomeMod.TargetFilter.IsLongRangeAa,
//   a method of that mod, not of the game. It runs once for a unit, when the player first selects it.
// Logs: install line, first panel row, first 10 clicks, first 5 shortened ranges, first error then off for the session.
static class LowAltSwitch
{
    const float LongRangeRadar=2f,RowHeight=28;   // low-altitude range multiplier of the long-range radar (abilities 59, 123); no other radar has 2
    static readonly (string text,float mul)[] options={("x1.0",1f),("x1.5",1.5f),("FULL",0f)};
    static readonly Color Lit=new(0.16f,0.38f,0.24f,1f),LitOver=new(0.2f,0.46f,0.29f,1f),Dark=new(0.15f,0.17f,0.18f,1f),DarkOver=new(0.23f,0.26f,0.27f,1f);
    static readonly Dictionary<ulong,float> set=new();          // main thread; a unit on FULL is not in it
    static Dictionary<ulong,float> snap=new();                  // copy the range postfix reads from the game's worker threads
    static FieldInfo panelField,shownField,selectedField;static MethodInfo sound;
    static IntPtr hasPlane,getAlt,getAltCode;
    static bool tried,on;static int broken,cuts,clicks,opened;
    static RectTransform row;static GameObject tip;static readonly RectTransform[] rects=new RectTransform[3];
    static readonly Image[] images=new Image[3];static readonly TextMeshProUGUI[] texts=new TextMeshProUGUI[3];static int over=-1,press=-1;

    static unsafe void Install()
    {
        tried=true;Type t=null;
        foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){t=a.GetType("FlatIncomeMod.TargetFilter",false);if(t!=null)break;}
        if(t==null){MelonLogger.Msg("FREEDOM_ARROW_LOW_ALT_SWITCH off: FlatIncomeMod TargetFilter not loaded");return;}
        const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Static;
        panelField=t.GetField("_panel",F);shownField=t.GetField("_shown",F);selectedField=t.GetField("_selected",F);var role=t.GetMethod("IsLongRangeAa",F);
        if(panelField==null||shownField==null||selectedField==null||role==null){MelonLogger.Warning("FREEDOM_ARROW_LOW_ALT_SWITCH off: FlatIncomeMod TargetFilter changed");return;}
        sound=t.Assembly.GetType("FlatIncomeMod.Game",false)?.GetMethod("UiSound",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static);
        hasPlane=SpottingCap.Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1",typeof(UnitAircraftComponent));
        getAlt=SpottingCap.Store("MethodInfoStoreGeneric_Get_Public_byref_T_0`1",typeof(AltitudeComponent));getAltCode=*(IntPtr*)getAlt;
        if(getAltCode==IntPtr.Zero)throw new InvalidOperationException("Entity.Get<AltitudeComponent> has no code");
        Melon<Runtime>.Instance.HarmonyInstance.Patch(role,postfix:new HarmonyMethod(typeof(LowAltSwitch),nameof(RoleAfter)));
        on=true;
        MelonLogger.Msg("FREEDOM_ARROW_LOW_ALT_SWITCH installed: no new game hook; range against low planes in BattleSystemHelpers.GetAmmoShootingDistance postfix (HeliRange, runs for every range query); "+
            "postfix on FlatIncomeMod.TargetFilter.IsLongRangeAa (that mod's own method) opens the panel for every unit with the long-range radar");
    }
    static void Fail(string where,Exception e)
    {
        if(Interlocked.Exchange(ref broken,1)!=0)return;
        Volatile.Write(ref snap,new());
        MelonLogger.Error($"FREEDOM_ARROW_LOW_ALT_SWITCH_FAILED ({where}): off for this session, full range for every unit. "+e);
    }
    static unsafe void RoleAfter(Entity __0,ref bool __result)
    {
        if(__result||Volatile.Read(ref broken)!=0)return;
        try
        {
            byte* c=HeliRange.Radar(__0);if(c==null||*(float*)(c+0x14)<LongRangeRadar)return;
            __result=true;if(opened++<5)MelonLogger.Msg($"FREEDOM_ARROW_LOW_ALT_SWITCH unit {TargetRestrict.Key(__0):X} has the long-range radar: AIR DEFENCE TARGETS panel opened");
        }
        catch(Exception e){Fail("panel units",e);}
    }
    // From HeliRange.RangeAfter, on any thread. True = the target is a low plane and the shooter is not on FULL.
    internal static unsafe bool Cap(Entity shooter,Entity target,Ammunitions a,ref float range)
    {
        var s=Volatile.Read(ref snap);if(s.Count==0||!s.TryGetValue(TargetRestrict.Key(shooter),out float mul))return false;
        try
        {
            if(!SpottingCap.Has(hasPlane,target))return false;
            if(*((byte*)((delegate* unmanaged<Entity*,IntPtr,IntPtr>)getAltCode)(&target,getAlt)+0x18)!=1)return false;   // GlobalAltitudeLevel Low
            float max=(a.LowAltRange>0?a.LowAltRange:a.GroundRange)*mul,before=range;
            if(range>max)
            {
                range=max;
                if(Volatile.Read(ref cuts)<5&&Interlocked.Increment(ref cuts)<=5)MelonLogger.Msg($"FREEDOM_ARROW_LOW_ALT_SWITCH {a.Name} vs low plane: {before:0.#} -> {max:0.#} (x{mul:0.0})");
            }
            return true;
        }
        catch(Exception e){Fail("range",e);return false;}
    }
    public static void SceneChanged()
    {
        set.Clear();Volatile.Write(ref snap,new());over=press=-1;
        if(tip!=null)UnityEngine.Object.Destroy(tip);tip=null;   // copied from a tooltip of the old scene; made again with the next panel
    }
    public static void LateUpdate()
    {
        if(Volatile.Read(ref broken)!=0||!Runtime.InBattle)return;
        try
        {
            if(!tried&&Runtime.IsApplied)Install();
            if(!on||!(bool)shownField.GetValue(null)){over=press=-1;return;}
            var panel=panelField.GetValue(null) as RectTransform;if(panel==null||selectedField.GetValue(null) is not List<long> units||units.Count==0)return;
            if(row==null)Build(panel);
            if(tip==null)MakeTip();
            Mouse(units);
            Paint(units);
        }
        catch(Exception e){Fail("panel",e);if(row!=null)row.gameObject.SetActive(false);}
    }
    static float Of(long unit)=>set.TryGetValue(unchecked((ulong)unit),out float m)?m:0f;
    static void Mouse(List<long> units)
    {
        var mouse=UnityEngine.InputSystem.Mouse.current;if(mouse==null)return;
        var at=mouse.position.ReadValue();int now=-1;
        for(int i=0;i<rects.Length;i++)if(RectTransformUtility.RectangleContainsScreenPoint(rects[i],at,null)){now=i;break;}
        if(now!=over){over=now;if(now>=0)Sound(false);}
        if(mouse.leftButton.wasPressedThisFrame)press=now;
        if(!mouse.leftButton.wasReleasedThisFrame){if(!mouse.leftButton.isPressed)press=-1;return;}
        if(press>=0&&press==now)
        {
            foreach(long u in units){ulong k=unchecked((ulong)u);if(options[now].mul>0)set[k]=options[now].mul;else set.Remove(k);}
            Volatile.Write(ref snap,new(set));Sound(true);
            if(clicks++<10)MelonLogger.Msg($"FREEDOM_ARROW_LOW_ALT_SWITCH {units.Count} selected unit(s) set to {options[now].text}; {set.Count} unit(s) below full");
        }
        press=-1;
    }
    static void Sound(bool click){try{sound?.Invoke(null,new object[]{click});}catch{sound=null;}}
    static void Paint(List<long> units)
    {
        float first=Of(units[0]);bool same=units.TrueForAll(u=>Of(u)==first);
        for(int i=0;i<options.Length;i++)
        {
            bool lit=same&&options[i].mul==first;
            images[i].color=lit?(i==over?LitOver:Lit):(i==over?DarkOver:Dark);
            texts[i].color=lit?new Color(0.88f,0.97f,0.88f,1f):new Color(0.62f,0.67f,0.65f,1f);
        }
    }
    // The panel is anchored at its bottom right corner: it grows upward, its icons and their names move up, the row takes the free strip.
    static void Build(RectTransform panel)
    {
        var like=panel.Find("Title")?.GetComponent<TextMeshProUGUI>()??throw new InvalidOperationException("the AIR DEFENCE TARGETS panel has no title to copy the font from");
        for(int i=0;i<panel.childCount;i++)
        {
            var c=panel.GetChild(i).TryCast<RectTransform>();if(c!=null&&c.anchorMin.y==0f&&c.anchorMax.y==0f)c.anchoredPosition+=new Vector2(0f,RowHeight);
        }
        panel.sizeDelta+=new Vector2(0f,RowHeight);
        float width=panel.sizeDelta.x-20f;const float label=62f,gap=4f;float w=(width-label-2*gap)/3f;
        row=Node("FA_LowAlt",panel,10f,5f,width,22f);
        Text(like,row,"LOW ALT",new Color(0.72f,0.76f,0.76f,1f),TextAlignmentOptions.Left,label);
        for(int i=0;i<options.Length;i++)
        {
            rects[i]=Node("FA_LowAlt"+options[i].text,row,label+i*(w+gap),0f,w,22f);images[i]=rects[i].gameObject.AddComponent<Image>();images[i].raycastTarget=false;
            texts[i]=Text(like,rects[i],options[i].text,Color.white,TextAlignmentOptions.Center,w);texts[i].fontStyle=FontStyles.Bold;
        }
        MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_LOW_ALT_SWITCH row added to the panel ({panel.sizeDelta.x:0}x{panel.sizeDelta.y:0})"));
    }
    static RectTransform Node(string name,Transform parent,float x,float y,float w,float h)
    {
        var rt=new GameObject(name).AddComponent<RectTransform>();rt.SetParent(parent,false);rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.zero;
        rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(w,h);return rt;
    }
    static TextMeshProUGUI Text(TextMeshProUGUI like,Transform parent,string text,Color color,TextAlignmentOptions align,float w)
    {
        var t=Node("Text",parent,0f,0f,w,22f).gameObject.AddComponent<TextMeshProUGUI>();t.font=like.font;t.fontSize=12f;t.color=color;t.alignment=align;
        t.raycastTarget=false;t.enableWordWrapping=false;t.text=text;return t;
    }
    static void MakeTip()
    {
        var rt=Node("FA_LowAltTip",row,0f,0f,row.sizeDelta.x,row.sizeDelta.y);tip=rt.gameObject;
        var area=tip.AddComponent<Image>();area.color=Color.clear;area.raycastTarget=true;
        try
        {
            UiTooltip t=KdIncomeHud.MakeTip(tip);if(t==null)return;
            var d=t.Data;bool zh=FaUi.Chinese();
            d.TitleLocKey=zh?"低空射程":"Low-altitude range";
            d.TextLocKey=zh?"雷达开启时对低空飞机的射程倍率。FULL = 雷达自身的倍率 (x2.0)。\n不影响视野、直升机、导弹和高空飞机。":
                "Range multiplier against low-flying planes with the radar on. FULL is the radar's own x2.0.\nSight, helicopters, missiles and high planes are not affected.";
            t.Data=d;
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOW_ALT_SWITCH no tooltip: "+e.Message);}
    }
}
