using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Client.Ecs.Render.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Sniper and anti-materiel rifle rate of fire by target distance (Lateralus 7 Dec 2026 11:0x PST, thread Lateralus3: the current rate at 60 % of
// max range, "Rate of Fire 4 - 13" for snipers; anti-materiel "3 - 10" (recommended, "queue it for 0.9.11-rc.3"); not the VSSK).
// UserData/FreedomArrow/sniper-rof.json (built by tools/pla-specs/lateralus/sniper_rof_1207.py): weapon IDs with a cap in rounds a minute.
// Rate multiplier at x = distance / ammo GroundRange: m(x) = 1 + (0.6 - x) * 1.25, clamped to [0.5, cap / card rate] (m = 1 at 60 %, 0.5 at max).
// 1. Battle, no hook. BurstCooldownSystem.InternalUpdate (BA 27085931, 0x89F530) adds frame time x carriers to BurstCooldownComponent.CooldownTime
//    and ends the pause when it passes WeaponComponent._timeBetweenBursts (x the stress modifier). When a listed weapon's pause starts, this moves
//    the timer start once: CooldownTime += T * (1 - f), T = the rolled pause; f stretches the pause so the whole magazine cycle
//    (gaps x pause + reload, as WeaponHelper.RateOfFireSecond counts it) runs at m times the card rate: f = ((g*Tm + R) / m - R) / (g*Tm).
//    Polled in LateUpdate (listed weapons only, rescanned every 2 s). Target: the weapon's TargetComponent.Target when the pause starts.
// 2. Card: postfix on UnitInfoCard.OnWeaponButtonSelected (card UI only) rewrites the Rate of fire value "N" as "round(N/2) - min(cap, round(1.75 N))".
// Logs: install line with the patched method; the first 5 battle adjustments and first 3 card lines; first error per part, then that part is off.
static class SniperRof
{
    static Dictionary<int,float> caps=new();
    static bool battleBroken,cardBroken;static int battleLogged,cardLogged,adjusted;
    static World world;static EntitySet weapons;static float nextScan;
    static readonly List<Entity> listed=new();static readonly HashSet<ulong> inPause=new();
    static ulong Key(Entity e)=>Unsafe.As<Entity,ulong>(ref e);
    internal static float Multiplier(float x,float cardRate,float cap)=>Math.Clamp(1f+(0.6f-x)*1.25f,0.5f,cardRate>0?Math.Max(0.5f,cap/cardRate):1.75f);
    public static void Install(HarmonyLib.Harmony h,string root)
    {
        var file=Path.Combine(root,"sniper-rof.json");if(!File.Exists(file))return;
        var w=JsonNode.Parse(File.ReadAllText(file))?["weapons"]?.AsObject();if(w==null||w.Count==0)return;
        caps=w.ToDictionary(kv=>int.Parse(kv.Key),kv=>kv.Value!["cap"]!.GetValue<float>());
        var m=AccessTools.Method(typeof(UnitInfoCard),"OnWeaponButtonSelected")??throw new MissingMethodException("UnitInfoCard.OnWeaponButtonSelected");
        h.Patch(m,postfix:new HarmonyMethod(typeof(SniperRof),nameof(Card)));
        MelonLogger.Msg($"FREEDOM_ARROW_SNIPER_ROF installed: {caps.Count} rifles; UnitInfoCard.OnWeaponButtonSelected (postfix, card only); battle: BurstCooldownComponent.CooldownTime start moved when a listed rifle's pause starts (no battle hook)");
    }
    public static void SceneChanged(){try{if(world!=null&&!world._isDisposed)weapons?.Dispose();}catch{}world=null;weapons=null;listed.Clear();inPause.Clear();nextScan=0;}
    public static void LateUpdate()
    {
        if(battleBroken||caps.Count==0||!Runtime.IsApplied||!Conquest.Prototype.DiagnosticSceneActive)return;
        try
        {
            var current=ShootingSystem._gameContext;if(current==null||current._isDisposed)return;
            if(world==null||world.Pointer!=current.Pointer){SceneChanged();world=current;weapons=world.GetEntities().With<WeaponComponent>().AsSet();}
            float now=Time.time;
            if(now>=nextScan)
            {
                nextScan=now+2;listed.Clear();var wa=weapons._entities;int n=Math.Min(weapons.Count,wa?.Length??0);
                for(int i=0;i<n&&i<8192;i++){var e=wa[i];if(!e.IsAlive||!e.Has<WeaponComponent>())continue;var info=NativeEcs.Read<WeaponComponent>(e)?.WeaponInfo;if(info!=null&&caps.ContainsKey(info.Id))listed.Add(e);}
            }
            foreach(var e in listed)
            {
                if(!e.IsAlive)continue;ulong k=Key(e);
                if(!e.Has<BurstCooldownComponent>()){inPause.Remove(k);continue;}
                if(!inPause.Add(k))continue;   // already adjusted this pause
                Adjust(e);
            }
        }
        catch(Exception x){battleBroken=true;MelonLogger.Error("FREEDOM_ARROW_SNIPER_ROF_FAILED: battle part off, vanilla rate of fire. "+x.Message);}
    }
    static void Adjust(Entity e)
    {
        var w=NativeEcs.Read<WeaponComponent>(e);var info=w?.WeaponInfo;var ammo=w?.SelectedAmmunition;if(info==null||ammo==null||!(ammo.GroundRange>0))return;
        var t=e.Has<TargetComponent>()?NativeEcs.Field<TargetComponent,Entity>(e,"Target"):default;var u=w.GetUnitEntity();
        if(!t.IsAlive||!u.IsAlive||!t.Has<ViewComponent>()||!u.Has<ViewComponent>())return;
        float d=Vector3.Distance(NativeEcs.Read<ViewComponent>(u).transform.position,NativeEcs.Read<ViewComponent>(t).transform.position);
        float tm=(info.TimeBetweenBurstsMin+info.TimeBetweenBurstsMax)/2,r=(info.MagazineReloadTimeMin+info.MagazineReloadTimeMax)/2;
        int g=Math.Max(1,(int)Math.Ceiling(info.MagazineSize/(double)Math.Max(1,info.ShotsPerBurstMax))-1);
        if(!(tm>0))return;
        float card=60f/((g*tm+r)/(g+1));   // rounds a minute as RateOfFireSecond counts it, one shot per burst
        float m=Multiplier(d/ammo.GroundRange,card,caps[info.Id]);
        float f=MathF.Max(0.05f,((g*tm+r)/m-r)/(g*tm));
        float T=w._timeBetweenBursts.Value,before=NativeEcs.EncodedField<BurstCooldownComponent>(e,"CooldownTime");
        NativeEcs.WriteEncodedField<BurstCooldownComponent>(e,"CooldownTime",before+T*(1-f));
        adjusted++;
        if(battleLogged++<5)MelonLogger.Msg($"FREEDOM_ARROW_SNIPER_ROF {info.Name}: target {d*2:0} m of {ammo.GroundRange*2:0} m, rate x{m:0.00}, pause {T:0.0} s -> {T*f:0.0} s");
    }
    static void Card(UnitInfoCard __instance,GameObject __0)
    {
        if(cardBroken||__instance==null||__0==null)return;
        try
        {
            WeaponListButton sel=null;var btns=__instance._activeWeaponListButtons;
            if(btns!=null)for(int i=0;i<btns.Count;i++){var b=btns[i];if(b==null)continue;if(b.gameObject.Pointer==__0.Pointer||(b.Button!=null&&b.Button.gameObject.Pointer==__0.Pointer)){sel=b;break;}}
            if(sel==null)sel=__0.GetComponentInParent<WeaponListButton>();
            var w=sel?.Weapon;if(w==null||!caps.TryGetValue(w.Id,out float cap))return;
            var items=__instance._activeStatisticItems;string title=InfoCardLocalization.TextWeaponRateOfFire;if(items==null)return;
            for(int i=0;i<items.Count;i++)
            {
                var it=items[i];if(it?.TitleText==null||it.TitleText.text!=title||it.ValueText==null)continue;
                var v=it.ValueText.text;var mt=Regex.Match(v,@"\d+(\.\d+)?");if(!mt.Success)return;
                float n=float.Parse(mt.Value,System.Globalization.CultureInfo.InvariantCulture);
                string range=$"{MathF.Round(n*0.5f):0} - {MathF.Min(cap,MathF.Round(n*1.75f)):0}";
                it.ValueText.text=v.Substring(0,mt.Index)+range+v.Substring(mt.Index+mt.Length);
                if(cardLogged++<3)MelonLogger.Msg($"FREEDOM_ARROW_SNIPER_ROF card {w.Name}: '{v}' -> '{it.ValueText.text}'");
                return;
            }
        }
        catch(Exception x){cardBroken=true;MelonLogger.Error("FREEDOM_ARROW_SNIPER_ROF_CARD_FAILED: card line off. "+x.Message);}
    }
}
