using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppSystem.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Text.Json;

namespace FAUnitAnimations;

// FA leaves the base turret visual empty on this particular Sprut-derived model.
// Clone the per-call resolved unit before the native visual builder examines it.
internal static class SprutVisualRepair
{
    internal const string Address="RU_SprutSD/RU_SPRUT_SD";
    internal const string RoofAddress="DLC3_TyphoonK/DLC3_TyphoonK_Kord";
    private static readonly System.Lazy<System.Collections.Generic.HashSet<string>> Animated=new(UsesAnimatedModel);

    private static System.Collections.Generic.HashSet<string> UsesAnimatedModel()
    {
        var names=new System.Collections.Generic.HashSet<string>();
        var file=Path.Combine("UserData","FAModels","models.json");
        if(!File.Exists(file))return names;
        try
        {
            using var doc=JsonDocument.Parse(File.ReadAllBytes(file));
            foreach(var row in doc.RootElement.EnumerateObject())
                if(row.Value.TryGetProperty("file",out var model) &&
                    model.GetString()?.Contains("_faa_",System.StringComparison.Ordinal)==true)
                    names.Add(row.Name);
        }
        catch(IOException){}
        catch(JsonException){}
        return names;
    }
    internal static void BeforeCreate(ref Units __0)
    {
        if(H.Sprut.Off)return;
        var before=__0;
        try{
            BeforeCreateCore(ref __0);
            if(!ReferenceEquals(before,__0))H.Sprut.Acted("visible station copy for "+__0?.Name);
        }catch(System.Exception error){__0=before;H.Sprut.Fail(error);}
    }

    private static void BeforeCreateCore(ref Units __0)
    {
        if(__0==null || __0.Turrets==null || !Supports(__0.Id,__0.Name,__0.ModelFileName) || !Animated.Value.Contains(__0.Name)) return;
        var stations=__0.Turrets;
        List<Turrets> visible=null;
        for(int i=0;i<stations.Count;i++)
        {
            var target=stations[i];
            if(target==null || (target.Id!=2009852 && !IsRoof(__0.Id,target.Id)) || !string.IsNullOrEmpty(target.ModelFileName))continue;
            if(visible==null){visible=new List<Turrets>();for(int j=0;j<stations.Count;j++)visible.Add(stations[j]);}
            var turret=target.MemberwiseClone().Cast<Turrets>();
            turret.ModelFileName=target.Id==2009852?Address:RoofAddress;
            visible[i]=turret;
        }
        if(visible==null)return;
        var copy=__0.MemberwiseClone().Cast<Units>();
        copy.Turrets=visible;__0=copy;
    }
    private static bool Supports(int id,string name,string hull) =>
        (id==947 && name=="PLA PTZ-89" && hull=="RU_SPRUT") ||
        (id==958 && name=="PLA ZTQ-62-I" && hull=="RU_PT76B") ||
        (id==1059 && name=="PLA Catalogue PTL-02" && hull=="US_STRYKER_MGS");
    internal static bool IsRoof(int unit,int gun) =>
        (unit==947 && gun==2009866) || (unit==958 && gun==2010078) || (unit==1059 && gun==2010806);
    internal static bool IsFittedLauncher(int unit,Turrets station) =>
        ((unit==1259 && station.Id==2010902) || ((unit==1063 || unit==1258) && station.Id==2018885)) &&
        station.ModelFileName=="RU_BMP1/RU_BMP1PG" &&
        Animated.Value.Contains("PLA Catalogue Type 86 — original turret");
}

internal static class RegisterRepairedCupola
{
    internal static void AfterCurrent(UnitModelInfo __0,int __2,Turrets __4,UnitPrefabTurretInfo __7)
        => AfterLegacy(__0,__2,__4,__7);

    internal static void AfterLegacy(UnitModelInfo __0,int __2,Turrets __4,UnitPrefabTurretInfo __6)
    {
        if(H.Cupola.Off)return;
        try{AfterLegacyCore(__0,__2,__4,__6);}catch(System.Exception error){H.Cupola.Fail(error);}
    }

    private static void AfterLegacyCore(UnitModelInfo __0,int __2,Turrets __4,UnitPrefabTurretInfo __6)
    {
        if(__0==null || __4==null || !__6 || __2<=0)return;
        bool roof=__4.ModelFileName==SprutVisualRepair.RoofAddress && SprutVisualRepair.IsRoof(__0.Id,__4.Id);
        if(!roof && !SprutVisualRepair.IsFittedLauncher(__0.Id,__4))return;
        var root=__0.PrefabRootScript;
        if(!root || !__6.transform.IsChildOf(root.transform))return;
        // IntegrateBaseTurret instantiated the donor on this unit, retaining the
        // donor's local slot 0. The game registers the returned info by that slot.
        H.Cupola.Acted("cupola registered at slot "+__2+" on unit "+__0.Id);
        __6.TurretIndex=__2;
        __6.name="turret_"+__2;
        if(__6.Weapons!=null)
        {
            // Each FA station has one weapon at database order 1. Cover both
            // its ordinal in the selected list and its configured order. The
            // BMP donor stores two coax points before its separate launcher.
            string barrel=roof?"weapon_0":"weapon_1";
            foreach(var point in __6.Weapons)
            {
                if(point?.WeaponTransform?.name!=barrel || !point.ShellSpawn)continue;
                var points=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<UnitPrefabTurretInfo.WeaponPointData>(2);
                points[0]=point; points[1]=point; __6.Weapons=points;
                break;
            }
        }
        if(root.MainTurrets==null)return;
        root.MainTurrets[__2]=__6;
        if(root.MainTurrets.TryGetValue(0,out var main) && main && main!=__6 &&
           main.transform.parent==__6.transform.parent)
            __6.transform.SetParent(main.transform,true);
    }
}
