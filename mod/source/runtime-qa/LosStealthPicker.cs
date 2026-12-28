using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.VisualTools;
using Il2CppBrokenArrow.Client.Ecs.UI.HUD;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// LoS tool target picker (Lateralus 10 Dec 2026, thread Lateralus4, mock-up: cover icons over the stealth slider). Ground units and helicopters:
// - Cover buttons (open, forest, building) above the slider. Cover = the game's own FogOfWarConfig cover (forest terrain 2, buildings 3;
//   FA detection-config.json writes 3.0 and 3.5), read when pressed.
// - The slider only takes stealth values that ground units and helicopters really have (Units table, Type Infantry/Vehicle/Helicopter,
//   UI value 1/Stealth), without 1.75, with a notch at each one except 1, 2 and 3; the scroll wheel does nothing. The slider label shows the unit stealth.
// - The tool gets stealth x cover (the real spotting range is optics x raw stealth / cover, so the divisor is UI stealth x cover); the total
//   is shown over the slider label as "= x.xx". LosToolCap then caps the green line as before.
// Planes: no cover buttons (cover counts as open); the slider still snaps.
// - A release leaves out the DEV and TEST units (UnitLabels.EditorHides, from the one list; Lateralus 28 Dec 2026): two dev-only squads with stealth 4
//   stretched the live 0.9.16c slider to 4. A dev build, where they can be played, keeps every value.
// Lateralus 10 Dec 2026 14:4x / 14:5x (dev.2 screenshot vs the mock-up): open, forest and building ABOVE the slider, left-aligned over the
// slider row, then the total "= x.xx". dev.2 drew them right of the LoS button because the slider's parent lays its children out in a row
// and the picker row was one of them; it now ignores that layout. No notches at 1.0, 2.0 and 3.0 (the game's big ones are there); 1.75 is
// off the slider ("we don't intend to use 1.75 for ground units anymore"). The scroll wheel does not move the slider.
// The slider calls HUDUnitInfo.OnFOWStealthChanged (RVA 0x64E1F0) -> FOWToolScript.ChangeStealthValue (0x75F360, no clamp). The scroll wheel
// calls HUDUnitInfo.ChangeStealthValue (0x64D6F0), which steps the slider by StepValue. Hooks (all on the selected unit's HUD panel only):
// HUDUnitInfo.Init postfix (build/show the picker), OnFOWStealthChanged prefix (snap, pass stealth x cover), ChangeStealthValue prefix
// (scroll step). One install line, the stealth list once, the first change, first error once, then the native slider is left alone.
static class LosStealthPicker
{
    const int Forest=2,Buildings=3;
    static bool broken,saidChange;
    static float[] values;                      // UI stealth values, ascending
    static float unit=1f;static int cover;      // 0 open, 1 forest, 2 building
    static bool plane;                          // selected unit is a plane: cover counts as open
    static HUDUnitInfo hud;static GameObject row;static readonly Image[] icons=new Image[3];static TextMeshProUGUI total;
    static readonly List<UnityEngine.Events.UnityAction> keep=new();
    static readonly Color On=new(0.49f,0.95f,0.6f,1f),Off=new(1f,1f,1f,0.35f),Amber=new(1f,0.65f,0.19f);
    public static void Install(HarmonyLib.Harmony h)
    {
        var t=typeof(HUDUnitInfo);
        h.Patch(AccessTools.Method(t,"Init")??throw new MissingMethodException("HUDUnitInfo.Init"),postfix:new HarmonyMethod(typeof(LosStealthPicker),nameof(AfterInit)));
        h.Patch(AccessTools.Method(t,"OnFOWStealthChanged")??throw new MissingMethodException("HUDUnitInfo.OnFOWStealthChanged"),prefix:new HarmonyMethod(typeof(LosStealthPicker),nameof(BeforeChanged)));
        h.Patch(AccessTools.Method(t,"ChangeStealthValue")??throw new MissingMethodException("HUDUnitInfo.ChangeStealthValue"),prefix:new HarmonyMethod(typeof(LosStealthPicker),nameof(BeforeScroll)));
        MelonLogger.Msg("FREEDOM_ARROW_LOS_PICKER installed: HUDUnitInfo.Init (postfix), OnFOWStealthChanged and ChangeStealthValue (prefixes); selected unit's panel only; cover buttons + stealth slider snapped to real unit stealth values");
    }
    public static void SceneChanged(){hud=null;row=null;total=null;Array.Clear(icons);}
    static void Fail(Exception e)
    {
        if(broken)return;broken=true;
        MelonLogger.Error("FREEDOM_ARROW_LOS_PICKER_FAILED: off for this session; the native stealth slider is used. "+e);
        try{if(FaUi.Alive(row))row.SetActive(false);}catch{}
    }
    // Every stealth value a ground unit or helicopter has, as the game's UI shows it (1 / raw), rounded to 0.01.
    static float[] Values()
    {
        var db=Il2CppBrokenArrow.Shared.Ecs.DataBaseService._instance??throw new InvalidOperationException("database not loaded");
        var set=new SortedSet<float>();
        foreach(var u in db.RawAccess.Units._rows.Values)
        {
            if(u==null||u.Stealth<=0f||UnitLabels.EditorHides.Contains(u.Id))continue;
            int type=(int)u.Type;if(type!=2&&type!=4&&type!=8)continue;
            float v=MathF.Round(1f/u.Stealth,2);if(v>=1f&&MathF.Abs(v-1.75f)>0.001f)set.Add(v);   // 1.75 left off (Lateralus 10 Dec 14:5x)
        }
        if(set.Count<2)throw new InvalidDataException("only "+set.Count+" stealth values");
        var a=set.ToArray();
        MelonLogger.Msg("FREEDOM_ARROW_LOS_PICKER stealth values (ground units and helicopters): "+string.Join(", ",a.Select(v=>v.ToString("0.00"))));
        return a;
    }
    static float Snap(float v){float best=values[0];foreach(var x in values)if(MathF.Abs(x-v)<MathF.Abs(best-v))best=x;return best;}
    static float CoverValue()
    {
        if(cover==0||plane)return 1f;
        var cfg=GameConfig.Instance?.FogOfWarConfig??throw new InvalidOperationException("Fog config missing");
        int type=cover==1?Forest:Buildings;
        foreach(var row in cfg.SourceValues)if((int)row.TerrainType==type)return MathF.Max(1f,row.Cover);
        throw new InvalidDataException("Missing terrain "+type);
    }
    static bool Plane(HUDUnitInfo h)=>h._isAircraft;
    static void AfterInit(HUDUnitInfo __instance)
    {
        if(broken||__instance==null||!Runtime.IsApplied)return;
        try
        {
            var slider=__instance._losStealthSlider;if(slider==null)return;
            values??=Values();
            if(hud==null||hud.Pointer!=__instance.Pointer||!FaUi.Alive(row)){hud=__instance;Build(slider);}
            plane=Plane(__instance);
            row.SetActive(!plane);
            unit=Snap(unit);
            Show(slider);Push();
        }
        catch(Exception e){Fail(e);}
    }
    // Picker widgets: slider range = first..last value, notches in the handle's travel area, a row of icons and the total above the slider.
    static void Build(Il2CppBrokenArrow.BrokenArrow.Client.Ecs.UI.BaseElements.UiSlider slider)
    {
        var s=slider._slider??throw new InvalidOperationException("slider has no Slider");
        unit=Snap(s.value);
        slider.MinValue=values[0];slider.MaxValue=values[^1];slider.WholeNumbersOnly=false;slider.ChangeValueByMouseScroll=false;
        s.wholeNumbers=false;s.minValue=values[0];s.maxValue=values[^1];
        var area=(s.handleRect!=null?s.handleRect.parent:s.transform).Cast<RectTransform>();
        var sr=slider.transform.Cast<RectTransform>();
        // A rebuilt panel object can keep the old widgets: remove them first.
        for(int i=area.childCount-1;i>=0;i--)if(area.GetChild(i).name=="FA_LosNotch")UnityEngine.Object.Destroy(area.GetChild(i).gameObject);
        for(int i=sr.parent.childCount-1;i>=0;i--)if(sr.parent.GetChild(i).name=="FA_LosCover")UnityEngine.Object.Destroy(sr.parent.GetChild(i).gameObject);
        foreach(var v in values)
        {
            if(MathF.Abs(v-MathF.Round(v))<0.001f)continue;   // big native notches at 1/2/3
            var n=new GameObject("FA_LosNotch",Il2CppType.Of<RectTransform>()).GetComponent<RectTransform>();n.SetParent(area,false);
            float f=(v-values[0])/(values[^1]-values[0]);
            n.anchorMin=n.anchorMax=new Vector2(f,0.5f);n.pivot=new Vector2(0.5f,0.5f);n.sizeDelta=new Vector2(2f,10f);
            var img=n.gameObject.AddComponent<Image>();img.color=new Color(1f,1f,1f,0.6f);img.raycastTarget=false;
            n.SetAsFirstSibling();
        }
        // Cover buttons and the total ABOVE the slider row (mock-up), left edge of the row that holds the slider; ignored by its layout group.
        var lb=hud._losButton?.transform.Cast<RectTransform>();
        var p=sr.parent.Cast<RectTransform>();
        for(int i=p.childCount-1;i>=0;i--)if(p.GetChild(i).name=="FA_LosCover")UnityEngine.Object.Destroy(p.GetChild(i).gameObject);
        float h=Mathf.Max(18f,lb!=null?lb.rect.height:sr.rect.height),size=Mathf.Round(h*0.8f),gap=Mathf.Round(size*0.8f);
        var c=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);sr.GetWorldCorners(c);
        float top=p.InverseTransformPoint(c[1]).y;
        var r=new GameObject("FA_LosCover",Il2CppType.Of<RectTransform>()).GetComponent<RectTransform>();r.SetParent(p,false);
        r.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
        r.anchorMin=r.anchorMax=new Vector2(0.5f,0.5f);r.pivot=new Vector2(0f,0f);
        r.sizeDelta=new Vector2(3*(size+gap)+80f,size);
        r.localPosition=new Vector3(p.rect.xMin+4f,top+4f,0f);
        row=r.gameObject;
        string[] files={"FA_LOS_COVER_OPEN.png","FA_LOS_COVER_FOREST.png","FA_LOS_COVER_BUILDING.png"};
        for(int i=0;i<3;i++)
        {
            int pick=i;
            var bt=new GameObject("FA_LosCover"+i,Il2CppType.Of<RectTransform>()).GetComponent<RectTransform>();bt.SetParent(r,false);
            bt.anchorMin=bt.anchorMax=new Vector2(0f,0.5f);bt.pivot=new Vector2(0f,0.5f);bt.sizeDelta=new Vector2(size,size);bt.anchoredPosition=new Vector2(i*(size+gap),0f);
            var img=bt.gameObject.AddComponent<Image>();img.sprite=LauncherClassCard.Load(files[i]);img.preserveAspect=true;icons[i]=img;
            var btn=bt.gameObject.AddComponent<Button>();btn.targetGraphic=img;btn.transition=Selectable.Transition.None;
            var nav=btn.navigation;nav.mode=Navigation.Mode.None;btn.navigation=nav;
            var ua=DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(new Action(()=>{try{cover=pick;Show(hud?._losStealthSlider);Push();}catch(Exception e){Fail(e);}}));
            keep.Add(ua);btn.onClick.AddListener(ua);
        }
        var label=slider._text;
        if(label!=null)
        {
            var go=UnityEngine.Object.Instantiate(label.gameObject,r);go.name="FA_LosTotal";
            total=go.GetComponent<TextMeshProUGUI>();total.raycastTarget=false;total.color=Amber;
            total.alignment=TextAlignmentOptions.Left;total.enableWordWrapping=false;
            var tr=total.rectTransform;tr.anchorMin=tr.anchorMax=new Vector2(0f,0.5f);tr.pivot=new Vector2(0f,0.5f);
            tr.sizeDelta=new Vector2(80f,size);tr.anchoredPosition=new Vector2(3*(size+gap)-gap+8f,0f);
        }
        MelonLogger.Msg($"FREEDOM_ARROW_LOS_PICKER built on the unit panel: slider {values[0]:0.00}..{values[^1]:0.00}, {values.Length} notches, cover buttons, total label {(total!=null?"yes":"no")}");
    }
    // Slider, label, icons and total from the current state; no event is raised.
    static void Show(Il2CppBrokenArrow.BrokenArrow.Client.Ecs.UI.BaseElements.UiSlider slider)
    {
        if(slider!=null){slider.SetValue(unit,false);if(slider._text!=null)slider._text.text=unit.ToString("0.00");}
        for(int i=0;i<3;i++)if(icons[i]!=null)icons[i].color=i==cover?On:Off;
        if(total!=null){total.text="= "+(unit*CoverValue()).ToString("0.00");total.gameObject.SetActive(cover!=0&&!plane);}
    }
    // The LoS tool gets stealth x cover.
    static void Push()
    {
        var tool=FOWToolScript.Instance;if(tool==null)return;
        float v=unit*CoverValue();tool.ChangeStealthValue(v);
        if(!saidChange&&CoverValue()>1f){saidChange=true;MelonLogger.Msg($"FREEDOM_ARROW_LOS_PICKER first change: stealth {unit:0.00} x cover {CoverValue():0.##} = {v:0.00} sent to the LoS tool");}
    }
    // Slider moved: snap to a real value, then let the game pass stealth x cover to the tool.
    static void BeforeChanged(HUDUnitInfo __instance,ref float __0)
    {
        if(broken||values==null||!Runtime.IsApplied||__instance==null||hud==null||__instance.Pointer!=hud.Pointer)return;
        try
        {
            unit=Snap(__0);
            Show(__instance._losStealthSlider);
            __0=unit*CoverValue();
            if(!saidChange){saidChange=true;MelonLogger.Msg($"FREEDOM_ARROW_LOS_PICKER first change: stealth {unit:0.00} x cover {CoverValue():0.##} = {__0:0.00} sent to the LoS tool");}
        }
        catch(Exception e){Fail(e);}
    }
    // Scroll wheel: does not move the slider (Lateralus 10 Dec 14:4x "the mouse scroll wheel is interacting with the slider now, I don't want that").
    static bool BeforeScroll(HUDUnitInfo __instance)
    {
        if(broken||values==null||!Runtime.IsApplied||__instance==null||hud==null||__instance.Pointer!=hud.Pointer)return true;
        return false;
    }
}
