using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Decks_v2.UI;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Tooltip;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.ArmyBuilder;
using Il2CppBrokenArrow.DataBase.Models;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Preview nations and specializations (Lateralus 28 Dec 2026, thread 1577130538488176651: "some players confused they can't build decks on preview
// nations/specs ... add small green circles with black outline ... somewhere nearby should show what the green dot means").
// - Dot: top right of each specialization icon with "(Preview)" in its name, and of a nation's flag when all its visible specializations are previews. In the
//   Arsenal filter bar and in the New battlegroup window.
// - Legend: one line in both places, "Preview: upcoming content, not playable yet" (his words).
// - CREATE stays grey while a preview specialization is chosen, with the reason as its tooltip ("Yes"). The game uses that tooltip for missing DLCs; its
//   own text comes back when no preview is chosen. Blue Dragon stands in the window with a dot (ArsenalOnlySpecs.cs hid it there, 21 Nov to 28 Dec 2026).
// - NEW on the flag of a whole new nation (China), bottom left in the same two places, until the player clicks the flag (Lateralus 29 Dec 2026 10:58: "If its an entirely
//   new faction, just tag the faction with the NEW tag instead of all the units"). Which nations and who has clicked: UnitLabels.cs.
// Hooks (menu only, nothing in a battle): CountryFilterButtonsGroup.OnSelected, CountryFilterButtonsGroup.Initialize, SpecializationFilterButton.Initialize, HangarUnitFilter.Initialize,
// DeckCreationPopup.RenderCountries, .RenderSpecs, .OnCountrySelected, .OnSpecSelected, .OnSpecDeselected, .OnSpecHover. All postfixes. An error turns off
// only its part (dots and legend, or the CREATE lock).
static class PreviewDots
{
    const string DotName="FaPreviewDot",LegendName="FaPreviewLegend";const float Size=13;
    static bool dotsOff,lockOff;static int logs;static float next;
    static HangarUnitFilter bar;static DeckCreationPopup popup;static RectTransform barLegend,popupLegend;
    static TooltipData gameTip;static bool gameQuiet;static IntPtr tipOwner;   // the game's own CREATE tooltip while ours is shown
    static Sprite dot,white;static readonly List<Transform> dots=new();
    public static void Install(HarmonyLib.Harmony h)
    {
        void Hook(Type t,string method,string after)=>h.Patch(AccessTools.Method(t,method)??throw new MissingMethodException(t.Name+"."+method),postfix:new HarmonyMethod(typeof(PreviewDots),after));
        try
        {
            Hook(typeof(DeckCreationPopup),"OnCountrySelected",nameof(Lock));Hook(typeof(DeckCreationPopup),"OnSpecSelected",nameof(Lock));
            Hook(typeof(DeckCreationPopup),"OnSpecDeselected",nameof(Lock));Hook(typeof(DeckCreationPopup),"OnSpecHover",nameof(Lock));
            MelonLogger.Msg("FREEDOM_ARROW_PREVIEW_DOTS lock installed: DeckCreationPopup.OnCountrySelected, OnSpecSelected, OnSpecDeselected, OnSpecHover");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_PREVIEW_DOTS_FAILED: CREATE is not locked for previews. "+e.Message);}
        try
        {
            Hook(typeof(CountryFilterButtonsGroup),"Initialize",nameof(BarNation));Hook(typeof(SpecializationFilterButton),"Initialize",nameof(BarSpec));
            Hook(typeof(HangarUnitFilter),"Initialize",nameof(BarReady));
            Hook(typeof(DeckCreationPopup),"RenderCountries",nameof(PopupNations));Hook(typeof(DeckCreationPopup),"RenderSpecs",nameof(PopupSpecs));
            Hook(typeof(CountryFilterButtonsGroup),"OnSelected",nameof(BarNationClicked));Hook(typeof(DeckCreationPopup),"OnCountrySelected",nameof(PopupNationClicked));
            MelonLogger.Msg("FREEDOM_ARROW_PREVIEW_DOTS installed: CountryFilterButtonsGroup.OnSelected, DeckCreationPopup.OnCountrySelected (NEW on a nation); CountryFilterButtonsGroup, SpecializationFilterButton and HangarUnitFilter.Initialize, DeckCreationPopup.RenderCountries, RenderSpecs");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_PREVIEW_DOTS_FAILED: no dots. "+e.Message);}
    }
    static void DotsFail(Exception e){dotsOff=true;MelonLogger.Error("FREEDOM_ARROW_PREVIEW_DOTS_FAILED: no more dots. "+e);}
    static bool Preview(Specializations s)=>s?.UIName!=null&&s.UIName.Contains("(Preview)");
    static bool Preview(Countries c)
    {
        var db=Il2CppBrokenArrow.Shared.Ecs.DataBaseService._instance;if(c==null||db==null)return false;
        int n=0;
        foreach(var s in db.RawAccess.Specializations._rows.Values)
            if(s!=null&&s.ShowInHangar&&s.CountryId==c.Id){if(!Preview(s))return false;n++;}
        return n>0;
    }

    // ---------- dots
    static void BarNation(CountryFilterButtonsGroup __instance,Countries country)
    {
        if(dotsOff)return;
        try{Mark(__instance._icon,Preview(country));if(country!=null){barNations[__instance.Pointer]=country.Id;New(__instance._icon,country.Id,15f);}}catch(Exception e){DotsFail(e);}
    }
    // ---------- NEW on a nation
    static readonly Dictionary<IntPtr,int> barNations=new();   // the button does not keep its nation
    static void New(Image icon,int country,float height){var t=UnitLabels.Nation(icon,country,height);if(t==null)return;KeepSize(t);if(!dots.Any(d=>FaUi.Alive(d)&&d.Pointer==t.Pointer))dots.Add(t);}
    static void BarNationClicked(CountryFilterButtonsGroup __instance)
    {
        if(dotsOff||__instance==null)return;
        try{if(barNations.TryGetValue(__instance.Pointer,out int id))UnitLabels.NationClicked(id);}catch(Exception e){DotsFail(e);}
    }
    static void PopupNationClicked(DeckCreationPopup __instance)
    {
        if(dotsOff||__instance==null)return;
        try{var c=__instance._countries;int i=__instance._selectedCountryIdx;if(c!=null&&i>=0&&i<c.Length&&c[i]!=null)UnitLabels.NationClicked(c[i].Id);}catch(Exception e){DotsFail(e);}
    }
    static void BarSpec(SpecializationFilterButton __instance,Specializations specialization)
    {
        if(dotsOff)return;
        try{Mark(__instance._icon,Preview(specialization));}catch(Exception e){DotsFail(e);}
    }
    static void PopupNations(DeckCreationPopup __instance)
    {
        if(dotsOff)return;
        try
        {
            var c=__instance._countries;var b=__instance._countryButtons;
            for(int i=0;c!=null&&b!=null&&i<c.Length&&i<b.Length;i++)if(b[i]!=null&&c[i]!=null){Mark(b[i]._icon,Preview(c[i]));New(b[i]._icon,c[i].Id,11f);}
            popup=__instance;next=0;
        }
        catch(Exception e){DotsFail(e);}
    }
    static void PopupSpecs(DeckCreationPopup __instance)
    {
        if(dotsOff)return;
        try
        {
            var s=__instance._specs;var b=__instance._specButtons;int n=0;
            for(int i=0;s!=null&&b!=null&&i<s.Length&&i<b.Length;i++)if(b[i]!=null){bool p=Preview(s[i]);Mark(b[i]._icon,p);if(p)n++;}
            if(logs++<6)MelonLogger.Msg($"FREEDOM_ARROW_PREVIEW_DOTS New battlegroup: {n} of {s?.Length??0} specializations are previews");
        }
        catch(Exception e){DotsFail(e);}
    }
    // The buttons can be used again for another nation or specialization, so a dot is also taken away.
    static void Mark(Image icon,bool on)
    {
        if(icon==null)return;
        var t=icon.transform.Find(DotName);
        if(t==null)
        {
            if(!on)return;
            t=Dot(icon.transform);dots.Add(t);
            var r=t.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=Vector2.one;r.anchoredPosition=new Vector2(-2,-2);
        }
        t.gameObject.SetActive(on);if(on)KeepSize(t);
    }
    static RectTransform Dot(Transform parent)
    {
        var go=new GameObject(DotName);var r=go.AddComponent<RectTransform>();r.SetParent(parent,false);r.pivot=new Vector2(0.5f,0.5f);r.sizeDelta=new Vector2(Size,Size);
        go.AddComponent<LayoutElement>().ignoreLayout=true;var i=go.AddComponent<Image>();i.sprite=Picture();i.raycastTarget=false;return r;
    }
    // The flags of the New battlegroup window are scaled down to fit (NationLayout.cs); a dot and the legend keep the size they have on the canvas.
    static void KeepSize(Transform t)
    {
        var canvas=t.GetComponentInParent<Canvas>();if(canvas==null||t.parent==null)return;
        float have=t.parent.lossyScale.x,want=canvas.rootCanvas.transform.lossyScale.x;if(have>1e-6f&&want>1e-6f&&Mathf.Abs(t.localScale.x-want/have)>1e-3f)t.localScale=Vector3.one*(want/have);
    }
    internal static Sprite Picture()=>FaUi.Alive(dot)?dot:dot=Draw(new Color(0.345f,0.84f,0.41f));
    internal static Sprite White()=>FaUi.Alive(white)?white:white=Draw(Color.white);   // the same dot in white: a tint on the green one stays green
    static Sprite Draw(Color fill)
    {
        const int n=64;const float edge=31.5f,ring=9f;   // black outline 2 of 13 units
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){hideFlags=HideFlags.DontUnloadUnusedAsset,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            float d=Mathf.Sqrt((x-31.5f)*(x-31.5f)+(y-31.5f)*(y-31.5f));
            var c=Color.Lerp(fill,Color.black,Mathf.Clamp01(d-(edge-ring)+0.5f));c.a=Mathf.Clamp01(edge-d+0.5f);tex.SetPixel(x,y,c);
        }
        tex.Apply();var s=Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(0.5f,0.5f));s.hideFlags=HideFlags.DontUnloadUnusedAsset;return s;
    }

    // ---------- legend
    static void BarReady(HangarUnitFilter __instance){bar=__instance;next=0;}
    static RectTransform Legend(Transform parent)
    {
        var old=parent.Find(LegendName);if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
        var keep=FaUi.Cur;
        try
        {
            FaUi.Cur=parent;var r=FaUi.Node(LegendName,0,0,340,20);r.pivot=new Vector2(0,0.5f);r.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            var d=Dot(r);d.anchorMin=d.anchorMax=new Vector2(0,0.5f);d.anchoredPosition=new Vector2(Size/2,0);
            FaUi.Cur=r;var t=FaUi.Txt(Size+7,0,320,20,FaUi.T("<b>Preview</b>: upcoming content, not playable yet","<b>预览</b>：即将推出的内容，暂不可用"),13,FaUi.Main);
            t.richText=true;t.overflowMode=Il2CppTMPro.TextOverflowModes.Overflow;return r;
        }
        finally{FaUi.Cur=keep;}
    }
    static readonly Vector3[] corners=new Vector3[4];
    // left, right, bottom, top of a UI object in the space of another
    static (float l,float r,float b,float t) Edges(Component c,Transform space)
    {
        var w=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);c.GetComponent<RectTransform>().GetWorldCorners(w);
        for(int i=0;i<4;i++)corners[i]=space.InverseTransformPoint(w[i]);
        return (corners[0].x,corners[2].x,corners[0].y,corners[1].y);
    }
    // Menu only, 5 times a second while one of the two is open: the game lays them out some frames later and the unit type icons change with the category.
    public static void Tick()
    {
        if(dotsOff||Time.unscaledTime<next)return;next=Time.unscaledTime+0.2f;
        try
        {
            dots.RemoveAll(d=>!FaUi.Alive(d));foreach(var d in dots)if(d.gameObject.activeInHierarchy)KeepSize(d);
            if(FaUi.Alive(bar)&&bar.gameObject.activeInHierarchy)PlaceBar();
            if(FaUi.Alive(popup)&&popup.gameObject.activeInHierarchy)PlacePopup();
        }
        catch(Exception e){DotsFail(e);}
    }
    static void PlaceBar()   // right of the unit type icons, or of the search field when the category has none
    {
        var search=bar._searchNameInputField;if(search==null)return;
        var parent=bar._countryButtonsContainer.parent;
        if(!FaUi.Alive(barLegend)||barLegend.parent!=parent)barLegend=Legend(parent);
        var (_,x,b,t)=Edges(search,parent);var types=bar._unitTypeFilterButtons;
        for(int i=0;types!=null&&i<types.Length;i++)if(types[i]!=null&&types[i].gameObject.activeInHierarchy)x=Mathf.Max(x,Edges(types[i],parent).r);
        Place(barLegend,x,24,(b+t)/2);
    }
    static void PlacePopup()   // between the specialization icons and CREATE, in line with the name field
    {
        var parent=popup._specContainer.parent;
        if(!FaUi.Alive(popupLegend)||popupLegend.parent!=parent)popupLegend=Legend(parent);
        float low=float.MaxValue;var specs=popup._specButtons;
        for(int i=0;specs!=null&&i<specs.Length;i++)if(specs[i]!=null&&specs[i].gameObject.activeInHierarchy)low=Mathf.Min(low,Edges(specs[i]._icon,parent).b);
        if(low==float.MaxValue)low=Edges(popup._specContainer,parent).b;
        Place(popupLegend,Edges(popup._nameInput,parent).l,0,(low+Edges(popup._createButton,parent).t)/2);
    }
    static void Place(RectTransform r,float x,float gap,float y)
    {
        KeepSize(r);var at=new Vector3(x+gap*r.localScale.x,y,0);
        if((r.localPosition-at).sqrMagnitude<0.01f)return;
        r.localPosition=at;if(logs++<12)MelonLogger.Msg($"FREEDOM_ARROW_PREVIEW_DOTS legend in {r.parent.name} at {at.x:0},{at.y:0} scale {r.localScale.x:0.##}");
    }

    // ---------- CREATE
    static void Lock(DeckCreationPopup __instance)
    {
        if(lockOff||__instance==null)return;
        try
        {
            var tip=__instance._createButtonTooltip;var specs=__instance._specs;var chosen=__instance._selectedSpecIndexes;bool preview=false;
            for(int i=0;specs!=null&&chosen!=null&&i<chosen.Length;i++)if(chosen[i]>=0&&chosen[i]<specs.Length&&Preview(specs[chosen[i]]))preview=true;
            bool ours=tip!=null&&tipOwner==tip.Pointer;
            if(preview)
            {
                __instance._createButton.SetInteractable(false);
                if(tip==null)return;
                if(!ours){gameTip=tip.Data;gameQuiet=tip._notShowIfButtonDisabled;tipOwner=tip.Pointer;}
                var d=tip.Data;   // a copy of its own: gameTip keeps the game's texts
                d.TitleLocKey=FaUi.T("Preview","预览");d.TextLocKey=FaUi.T("Upcoming content, not playable yet.","即将推出的内容，暂不可用。");d.Payload=null;TipText.Put(tip,d);tip._notShowIfButtonDisabled=false;
                tip.enabled=true;   // the game has just switched it off when no DLC is missing
            }
            else if(ours){TipText.Put(tip,gameTip);tip._notShowIfButtonDisabled=gameQuiet;tipOwner=IntPtr.Zero;}
        }
        catch(Exception e){lockOff=true;MelonLogger.Error("FREEDOM_ARROW_PREVIEW_DOTS_FAILED: CREATE is no longer locked for previews. "+e);}
    }
}
