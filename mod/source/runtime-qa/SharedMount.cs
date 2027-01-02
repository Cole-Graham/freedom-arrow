using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
namespace FreedomArrow;
// A second gun on a turret whose model has one weapon point (Tim Gery 2 Dec 2026, #roc: "Equip the remote weapon stations on the CM32/33 vehicles
// with a T74 general-purpose machine gun each"; option 2, a mount point at the main gun like the T90M Kord coax).
// The prefab turret script (UnitPrefabTurretInfo.Weapons) has one entry per weapon point; UnitEcsBuilder.SetupWeaponComponents reads
// Weapons[k] for the turret's k-th weapon and throws IndexOutOfRange past the end, so the unit gets no turret (QN-506 / Type 86, 19 Nov). The
// Stryker M2 and Mk19 stations have 1 point; the Dragoon turret has 2 (Bushmaster II + M240 on one transform).
// For a data turret whose Name ends with " [shared mount]", after UnitModelBuilder.InitCombatSystem(UnitModelInfo, Units) has paired data
// turrets with prefab turrets (and before the ECS builder reads them), the prefab turret's point list is extended to the weapon count with
// copies of point 0: the extra gun fires from the main gun, as the Dragoon's coax shares its weapon transform. Other turrets are not touched.
// A secondary turret (ParentTurretId, e.g. the commander's station on the main turret) has no prefab turret in UnitModelInfo.Turrets: InitCombatSystem (0x3B8CF0)
// leaves its entry without one there, and AddChildTurrets (0x3B7D30, called inside InitCombatSystem) pairs it in UnitModelInfo.ChildTurrets under the parent's Id.
// UnitEcsBuilder.InitCombatSystem reads that list too and gives it to the same SetupWeaponComponents. So both lists are walked (M1E3 Abrams, M2 and Javelin on
// one station: no Javelin in the game, Osama 1 Jan 2027; the ROC and Singapore cards have the tag on main turrets). The game goes one level deep, and so does this.
static class SharedMount
{
    const string Tag=" [shared mount]";static int logs;
    public static void Install(HarmonyLib.Harmony harmony)
    {
        var m=AccessTools.Method(typeof(UnitModelBuilder),"InitCombatSystem",new[]{typeof(UnitModelInfo),typeof(Units)});
        if(m==null){MelonLogger.Error("FREEDOM_ARROW_SHARED_MOUNT_FAILED: UnitModelBuilder.InitCombatSystem(UnitModelInfo, Units) not found");DiagnosticLog.Write("shared_mount_failed",new{where="install"});return;}
        harmony.Patch(m,postfix:new HarmonyMethod(typeof(SharedMount),nameof(After)));
        MelonLogger.Msg("FREEDOM_ARROW_SHARED_MOUNT installed");DiagnosticLog.Write("shared_mount_installed",new{tag=Tag.Trim()});
    }
    static void After(UnitModelInfo unitModel,Units unitData)
    {
        try
        {
            var ts=unitModel?.Turrets;if(ts==null)return;
            for(int i=0;i<ts.Length;i++)
            {
                var pair=ts[i];var turret=pair?.Item1;if(turret==null)continue;
                Extend(turret,pair.Item2,null,unitData);
                // the game's own list is opened only for a unit that has such a secondary turret; every other unit is left as it was
                bool any=false;var kids=turret.ChildTurrets;for(int k=0;k<(kids?.Count??0);k++)any|=kids[k]?.Name?.EndsWith(Tag)==true;if(!any)continue;
                var all=unitModel.ChildTurrets?.TryCast<Il2CppSystem.Collections.Generic.Dictionary<long,Il2CppSystem.Collections.Generic.List<Il2CppSystem.ValueTuple<Turrets,UnitPrefabTurretInfo>>>>();
                if(all==null||!all.ContainsKey(turret.Id)){if(logs++<40)DiagnosticLog.Write("shared_mount_failed",new{unit=unitData?.Name,turret=turret.Id,error="no secondary turrets listed for it"});continue;}
                var l=all[turret.Id];for(int k=0;k<(l?.Count??0);k++){var c=l[k];if(c?.Item1!=null)Extend(c.Item1,c.Item2,turret.Id,unitData);}
            }
        }
        catch(Exception x){if(logs++<40){MelonLogger.Error("FREEDOM_ARROW_SHARED_MOUNT_FAILED: "+x.Message);DiagnosticLog.Write("shared_mount_failed",new{unit=unitData?.Name,error=x.Message});}}
    }
    static void Extend(Turrets turret,UnitPrefabTurretInfo info,int? parent,Units unitData)
    {
        if(info==null||turret.Name==null||!turret.Name.EndsWith(Tag))return;
        int need=turret.Weapons?.Count??0;var pts=info.Weapons;int have=pts?.Length??0;
        if(have==0||need<=have)return;
        var grown=new Il2CppReferenceArray<UnitPrefabTurretInfo.WeaponPointData>(need);
        for(int k=0;k<need;k++)grown[k]=pts[k<have?k:0];
        TipText.Announce(grown.Pointer,need,Il2CppClassPointerStore<UnitPrefabTurretInfo.WeaponPointData>.NativeClassPtr);   // two Transforms each, copied past the collector
        info.Weapons=grown;
        if(logs++<40)DiagnosticLog.Write("shared_mount",new{unit=unitData?.Name,turret=turret.Id,name=turret.Name,parent,points_before=have,points_after=info.Weapons.Length});
    }
}
