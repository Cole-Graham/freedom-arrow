using System.Text.Json;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Configs.UserItems;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// ROC (Shawn 28 Nov 2026 15:4x: "it looks like all the paint options for vanilla models from US are missing, could you bring them back?").
// The game keys a unit's vanilla paint schemes by unit ID (UserItemsConfig.Skins, unit ID -> skin list). Dev-only copies of US units (the ROC
// cards that still show the vanilla model) have new IDs, so the Arsenal offered them no paint. UserData/FreedomArrow/skin-donors.json
// ({"units": {"5026": 467, ...}}, written by the batch, empty in releases) maps each such card to its parent; before the first unit card or skin
// set-up, the parent's skin list is added under the card's ID (the same skin items, so ownership and DLC checks are the parent's).
static class SkinDonors
{
    static readonly Dictionary<int,int> donors=new();static bool done;
    public static void Install(HarmonyLib.Harmony h,string root)
    {
        var f=Path.Combine(root,"skin-donors.json");if(!File.Exists(f))return;
        using(var d=JsonDocument.Parse(File.ReadAllBytes(f)))
            foreach(var p in d.RootElement.GetProperty("units").EnumerateObject())donors[int.Parse(p.Name)]=p.Value.GetInt32();
        if(donors.Count==0)return;
        var pre=new HarmonyMethod(typeof(SkinDonors),nameof(Ensure));
        h.Patch(AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.Customization.Skins.UnitSkinStorage),"Initialize"),prefix:pre);
        h.Patch(AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard.UnitInfoCard),"SetUnitSkins"),prefix:pre);
        MelonLogger.Msg($"FREEDOM_ARROW_SKIN_DONORS installed: {donors.Count} card(s) take their parent's paint schemes");
    }
    static void Ensure()
    {
        if(done)return;
        try
        {
            int added=0,missing=0;
            foreach(var cfg in Resources.FindObjectsOfTypeAll<UserItemsConfig>())
            {
                var skins=cfg.Skins;if(skins==null)continue;
                foreach(var (unit,parent) in donors)
                {
                    if(skins.ContainsKey(unit))continue;
                    if(!skins.ContainsKey(parent)){missing++;continue;}
                    skins[unit]=skins[parent];added++;
                }
                done=true;
            }
            if(done)MelonLogger.Msg($"FREEDOM_ARROW_SKIN_DONORS {added} card(s) given their parent's paint schemes; {missing} parent(s) have none");
        }
        catch(Exception ex){done=true;MelonLogger.Warning("FREEDOM_ARROW_SKIN_DONORS failed: "+ex.Message);}
    }
}
