using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
namespace FreedomArrow;
// How long a sold plane takes to pay back, from the ammunition and fuel it used (PlaneRefundRule.cs), and the same times on the unit card.
// Lateralus 27 Dec 2026 (thread 1568104480459722894): 1 to 5 minutes instead of 4 for all; guns, flares and damage do not count; transports always take 4.
// - Sale (PlaneSale.After, only for a plane that is really sold): AmmunitionBoxComponent gives rounds left and rounds at the start, each round weighted with Ammunitions.ResupplyTime
//   as the return delay does (RefundSystem.GetAmmoResupplyTime); FuelComponent gives the fuel. docs/engine/plane-return-and-refund.md.
// - Card (postfix on UnitInfoCard.SetUnitStatistic, every unit card, planes only act): lines under "Return to battlegroup delay". The weapon lines include a full tank of fuel.
// Off when plane-refund.json has no "Time" block: every sale takes PayoutSeconds and the card is the game's. No hook in battle of its own.
static class PlaneRefundTime
{
    static PlaneRefundRule rule;static float fixedSeconds=240;static bool saleBroken,cardBroken;static int cardLogs;
    internal static bool On=>rule!=null;
    internal static void Load(JsonNode time,float payoutSeconds)
    {
        rule=null;fixedSeconds=payoutSeconds;if(time==null)return;
        float F(string k,float d)=>time[k]?.GetValue<float>()??d;var d=new PlaneRefundRule();
        var r=new PlaneRefundRule{Min=F("MinMinutes",d.Min),Max=F("MaxMinutes",d.Max),Limit=F("LimitMinutes",d.Limit),BasePerType=F("BaseMinutesPerWeaponType",d.BasePerType),
            AllWeapons=F("AllWeaponsMinutes",d.AllWeapons),FuelPerSecond=F("FuelSecondsPerRefundSecond",d.FuelPerSecond),Transport=F("TransportMinutes",d.Transport)};
        if(!r.Valid)throw new InvalidDataException("plane-refund.json: Time values out of range");
        rule=r;
    }
    public static void Install(HarmonyLib.Harmony h)
    {
        if(rule==null){MelonLogger.Msg($"FREEDOM_ARROW_PLANE_REFUND_TIME off: every sold plane pays over {fixedSeconds:0} s");return;}
        h.Patch(AccessTools.Method(typeof(UnitInfoCard),"SetUnitStatistic")??throw new MissingMethodException("UnitInfoCard.SetUnitStatistic"),postfix:new HarmonyMethod(typeof(PlaneRefundTime),nameof(CardAfter)));
        MelonLogger.Msg($"FREEDOM_ARROW_PLANE_REFUND_TIME installed: {rule.Min}-{rule.Max} min from ammunition and fuel used, {rule.TransportMinutes} min for transports; card lines on UnitInfoCard.SetUnitStatistic");
    }
    // 1 = air-to-ground, 2 = air-to-air, 0 = not counted (WeaponType: guns 110-116 and 141)
    static int Group(int weaponType)=>weaponType switch{87 or 88=>2,80 or 81 or 82 or 84 or 89 or 140 or 160 or 161 or 162=>1,_=>0};
    static void Walk(Il2CppSystem.Collections.Generic.List<Turrets> turrets,Dictionary<int,int> groups,int depth)
    {
        if(turrets==null||depth>4)return;
        for(int i=0;i<turrets.Count;i++)
        {
            var t=turrets[i];if(t==null)continue;var ws=t.Weapons;
            if(ws!=null)for(int k=0;k<ws.Count;k++)
            {
                var w=ws[k];if(w?.Ammunitions==null)continue;int g=Group((int)w.Type);if(g==0)continue;
                for(int n=0;n<w.Ammunitions.Count;n++){var a=w.Ammunitions[n];if(a!=null)groups[a.Id]=g;}
            }
            Walk(t.ChildTurrets,groups,depth+1);
        }
    }
    // UnitRole.TransportPlane, armed ones too (MC-130H, KC-130J, An-26, AN-72P). The AC-130 is an assault plane (160) and follows the rule.
    static bool IsTransport(Units u)=>(int)u.Role==163;
    static Dictionary<int,int> Rounds(Units u){var d=new Dictionary<int,int>();Walk(u.Turrets,d,0);return d;}
    // Seconds to pay the plane back; used = what counted, for the log
    internal static float Seconds(Entity e,Units u,out string used)
    {
        used="fixed";if(rule==null||saleBroken)return fixedSeconds;
        try
        {
            if(IsTransport(u)){used="transport";return rule.TransportMinutes*60f;}
            var groups=Rounds(u);float[] all=new float[3],left=new float[3];float fuel=0;
            if(groups.Count>0)
            {
                if(!e.Has<AmmunitionBoxComponent>())throw new InvalidOperationException("no ammunition box on "+u.HUDName);
                var box=NativeEcs.Read<AmmunitionBoxComponent>(e);bool endless=box.InfinityAmmo.Value;var ammo=box.AmmunitionBox;
                if(ammo!=null)foreach(var kv in ammo)
                {
                    var c=kv.Value;var info=c?.AmmunitionInfo;if(info==null||!groups.TryGetValue(info.Id,out int g))continue;
                    int max=c.MaxAmmoQuantity.Value;if(max<=0)continue;
                    all[g]+=max*info.ResupplyTime;left[g]+=(endless?max:Math.Clamp(c.AmmoQuantity.Value,0,max))*info.ResupplyTime;
                }
            }
            if(e.Has<FuelComponent>()){var f=NativeEcs.Read<FuelComponent>(e);if(!f.InfiniteFuel.Value)fuel=Math.Clamp(f.MaxFuel-f.CurrentFuel,0,f.MaxFuel);}
            float Share(int g)=>all[g]>0?1f-left[g]/all[g]:0f;
            int minutes=rule.Minutes(all[1]>0,all[2]>0,Share(1),Share(2),fuel);
            used=FormattableString.Invariant($"ground {(all[1]>0?Share(1).ToString("P0",System.Globalization.CultureInfo.InvariantCulture):"none")}, air {(all[2]>0?Share(2).ToString("P0",System.Globalization.CultureInfo.InvariantCulture):"none")}, fuel {fuel:0} s = {minutes} min");
            return minutes*60f;
        }
        catch(Exception x)
        {
            saleBroken=true;MelonLogger.Error($"FREEDOM_ARROW_PLANE_REFUND_TIME_FAILED: sold planes pay over {fixedSeconds:0} s from now on. "+x.Message);
            DiagnosticLog.Write("plane_refund_time_failed",new{where="sale",error=x.ToString()});return fixedSeconds;
        }
    }
    static void CardAfter(UnitInfoCard __instance,Units __0)
    {
        if(cardBroken||rule==null||__0==null||(int)__0.CategoryType!=6||!Runtime.IsApplied)return;
        try
        {
            string mark=InfoCardLocalization.TextMainRefundTimeNoAmmo;if(string.IsNullOrEmpty(mark))return;
            foreach(var item in __instance.GetComponentsInChildren<UnitStatisticItem>(false))
            {
                var tip=item?.Tooltip;if(tip==null)continue;var data=tip.Data;string text=data.TextLocKey;
                if(string.IsNullOrEmpty(text)||!text.Contains(mark)||text.Contains(Title))continue;
                data.TextLocKey=text.TrimEnd()+"\n\n"+Lines(__0);tip.Data=data;
                if(cardLogs++<12)MelonLogger.Msg($"FREEDOM_ARROW_PLANE_REFUND_TIME card {__0.HUDName}: {data.TextLocKey.Replace("\n"," | ")}");
                return;
            }
            if(cardLogs++<12)MelonLogger.Warning($"FREEDOM_ARROW_PLANE_REFUND_TIME card {__0.HUDName}: no tooltip with '{mark}'");
        }
        catch(Exception x)
        {
            cardBroken=true;MelonLogger.Error("FREEDOM_ARROW_PLANE_REFUND_TIME_FAILED: no refund lines on the card. "+x.Message);
            DiagnosticLog.Write("plane_refund_time_failed",new{where="card",error=x.ToString()});
        }
    }
    static string Title=>HeliRangeCard.Chinese()?"退款时间（约）":"Refund time (approximate)";
    static string Lines(Units u)
    {
        bool zh=HeliRangeCard.Chinese();
        if(IsTransport(u))return $"<b>{Title}</b>\n{(zh?"固定":"Always")} - {rule.TransportMinutes}:00";
        var groups=Rounds(u).Values;bool g=groups.Contains(1),a=groups.Contains(2);float fuel=u.CurrentMobility?.LoiteringTime??0f;
        string T(string en,string cn,float ug,float ua)=>$"\n{(zh?cn:en)} - {rule.Minutes(g,a,ug,ua,fuel)}:00";
        string s="<b>"+Title+"</b>";
        s+=T("Out of fuel","燃油耗尽",0,0);
        if(g)s+=T("Out of Air-to-Ground","对地弹药耗尽",1,0);
        if(a)s+=T("Out of Air-to-Air","对空弹药耗尽",0,1);
        if(g&&a)s+=T("Out of both","对地和对空弹药均耗尽",1,1);
        return s;
    }
}
