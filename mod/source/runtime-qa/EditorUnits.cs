using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.MissionEditor.UI;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// The unit lists of the scenario editor (Lateralus 28 Dec 2026, thread 1577770382537134193: "we need to be able to filter by the mod's new nations in the
// scenario editor", "the green dev tag needs to display on the unit icons in this list"). UnitSearchPanel is the list of every editor window: Unit Creator,
// cargo, unit nodes. Editor only: nothing here runs in a battle.
// - Nation rows: UnitSearchPanel.Load (0x1DB280) makes specialization buttons only for the nations of its two flag buttons, Russia and the USA; the filter
//   behind them (CountryFilter, SpecializationFilter) takes any ID. After Load, each other nation with a specialization the game shows gets a copy of the
//   USA row. The rows stand in a layout group; the list below starts lower by the same height.
// - Tags: UnitLabels.Badge on each row's icon.
// - A release does not list DEV and TEST units (UnitLabels.EditorHides). Load asks <Load>b__32_0 for each unit whether to list it; that hook is there only
//   when the list is not empty. Scenarios that already use such a unit keep it.
// Hooks: UnitSearchPanel.Load (postfix), UnitSearchPanel.<>c.<Load>b__32_0 (postfix, releases only).
static class EditorUnits
{
    const string Row="FaCountry ";
    static bool rowsOff,tagsOff,hideOff;static int logs,hidden;
    public static void Install(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(UnitSearchPanel),"Load")??throw new MissingMethodException("UnitSearchPanel.Load"),postfix:new HarmonyMethod(typeof(EditorUnits),nameof(Loaded)));
        MelonLogger.Msg("FREEDOM_ARROW_EDITOR_UNITS installed: UnitSearchPanel.Load (nation rows, unit tags)");
        if(UnitLabels.EditorHides.Count==0)return;
        h.Patch(AccessTools.Method(typeof(UnitSearchPanel.__c),"_Load_b__32_0")??throw new MissingMethodException("UnitSearchPanel.<>c.<Load>b__32_0"),postfix:new HarmonyMethod(typeof(EditorUnits),nameof(Listed)));
        MelonLogger.Msg($"FREEDOM_ARROW_EDITOR_UNITS installed: UnitSearchPanel.<>c.<Load>b__32_0, {UnitLabels.EditorHides.Count} DEV and TEST units not listed");
    }
    static void Listed(IReadOnlyUnits __0,ref bool __result)
    {
        if(hideOff||!__result||__0==null)return;
        try{if(UnitLabels.EditorHides.Contains(__0.Id)){__result=false;hidden++;}}
        catch(Exception e){hideOff=true;MelonLogger.Error("FREEDOM_ARROW_EDITOR_UNITS_FAILED: DEV and TEST units are listed. "+e.Message);}
    }
    static void Loaded(UnitSearchPanel __instance)
    {
        if(__instance==null)return;
        int rows=0,items=0;
        if(!rowsOff)
            try{rows=Nations(__instance);}
            catch(Exception e){rowsOff=true;MelonLogger.Error("FREEDOM_ARROW_EDITOR_UNITS_FAILED: no more nation rows. "+e.Message);}
        if(!tagsOff)
            try
            {
                var list=__instance._scrollViewContent.transform;
                for(int i=0;i<list.childCount;i++)
                {
                    var item=list.GetChild(i).GetComponent<UnitSearchPanelItem>();var unit=item==null?null:item.UnitData;if(unit==null)continue;
                    UnitLabels.Badge(item.Icon,unit.Id);items++;
                }
            }
            catch(Exception e){tagsOff=true;MelonLogger.Error("FREEDOM_ARROW_EDITOR_UNITS_FAILED: no tags in the editor. "+e.Message);}
        if(logs++<4)MelonLogger.Msg($"FREEDOM_ARROW_EDITOR_UNITS {__instance.gameObject.name}: {rows} nation rows added, {items} units, {hidden} not listed");
        hidden=0;
    }
    static int Nations(UnitSearchPanel panel)
    {
        var usa=panel._usaFlagButton;var usaSpecs=panel._usaSpecsContainer;if(usa==null||usaSpecs==null)return 0;
        var row=usa.transform.parent;var box=row.parent;
        if(usaSpecs.parent!=row)throw new InvalidOperationException("the USA row is not built as expected");
        for(int i=0;i<box.childCount;i++)if(box.GetChild(i).name.StartsWith(Row))return 0;   // Load ran before
        var db=Il2CppBrokenArrow.Shared.Ecs.DataBaseService._instance??throw new InvalidOperationException("database not loaded");
        var specs=new SortedDictionary<int,List<Specializations>>();
        foreach(var s in db.RawAccess.Specializations._rows.Values)
            if(s!=null&&s.ShowInHangar&&s.CountryId!=usa.CountryID&&s.CountryId!=panel._rusFlagButton.CountryID)
            {if(!specs.TryGetValue(s.CountryId,out var l))specs[s.CountryId]=l=new();l.Add(s);}
        var after=Math.Max(row.GetSiblingIndex(),panel._rusFlagButton.transform.parent.GetSiblingIndex());int made=0;
        foreach(var (id,list) in specs)
        {
            if(!db.RawAccess.Countries._rows.TryGetValue(id,out var country)||country==null)continue;
            var copy=UnityEngine.Object.Instantiate(row.gameObject,box);copy.name=Row+country.Name;copy.transform.SetSiblingIndex(after+ ++made);
            var flag=copy.transform.GetChild(usa.transform.GetSiblingIndex()).GetComponent<UnitCreatorButtonFilter>();var holder=copy.transform.GetChild(usaSpecs.GetSiblingIndex());
            for(int i=holder.childCount-1;i>=0;i--)UnityEngine.Object.DestroyImmediate(holder.GetChild(i).gameObject);   // the copies of the USA's buttons
            flag.CountryID=id;IconsLoader.LoadSprite(country.FlagFileName,false,flag.Icon);
            flag.LoadAsCountry(Call(panel.CountryFilter));
            foreach(var s in list.OrderBy(s=>s.Id))
            {
                var b=UnityEngine.Object.Instantiate(panel._unitCreatorButtonFilterPrefab,holder).GetComponent<UnitCreatorButtonFilter>();
                b.SpecID=s.Id;IconsLoader.LoadSpecIcon(s.Icon,true,b.Icon);b.LoadAsSpec(Call(panel.SpecializationFilter));
            }
        }
        if(made==0)return 0;
        float more=made*(row.GetComponent<RectTransform>().rect.height+(box.GetComponent<VerticalLayoutGroup>()?.spacing??0f));
        var scroll=panel._scrollViewContent.GetComponentInParent<ScrollRect>(true).GetComponent<RectTransform>();scroll.offsetMax-=new Vector2(0f,more);
        return made;
    }
    static UnityEngine.Events.UnityAction<int,bool> Call(Action<int,bool> filter)
        =>DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction<int,bool>>(new Action<int,bool>((id,on)=>
        {
            try{filter(id,on);}
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_EDITOR_UNITS filter "+id+": "+e.Message);}
        }));
}
