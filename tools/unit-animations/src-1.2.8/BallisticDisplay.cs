using System;
using System.Collections.Generic;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.Selection;
using Il2CppDefaultEcs;
using UnityEngine;

namespace FAUnitAnimations;

// Read-only battle presentation. FAM round holders contain only the exposed
// projectile mesh. The canister, launch frame and native shell spawns stay live.
internal sealed class BallisticDisplay
{
    private static readonly Dictionary<int,BallisticDisplay> Carriers=new();
    private static readonly List<int> Expired=new();
    private static readonly Dictionary<int,int> Ammunition=new(){
        {2010347,2010351},{2010359,2010363},{2010371,2010375},{2010383,2010387},
        {2010395,2010399},{2020149,2020150},{2018667,2017443},{2018672,2018727},
        {2018779,2017462},{2018782,2017463}
    };
    private readonly Transform root;
    private EntityBinder binder;
    private Entity unit,station;
    private WeaponComponent weapon;
    private float retry,angle,restSlope;
    private int lastFrame=-1;
    private bool show=true;
    private readonly List<Transform> rounds=new();
    private BallisticDisplay(Transform owner){root=owner;}

    internal static void Register(Transform root,string file)
    {
        if(!(file.StartsWith("m_df15bn_")||file.StartsWith("m_df17n_")||
             file.StartsWith("m_df21_")||file.StartsWith("m_df31a_")||
             file.StartsWith("m_phl191b_")||file.StartsWith("m_sr5_")||
             file.StartsWith("m_lrhw_")))return;
        var s=Get(root);
        s.restSlope=file.StartsWith("m_df15bn_")?8.81973f:
            file.StartsWith("m_df17n_")?4.96990f:file.StartsWith("m_lrhw_")?2.39311f:0f;
    }
    private static BallisticDisplay Get(Transform root)
    {
        int id=root.GetInstanceID();
        if(!Carriers.TryGetValue(id,out var s)||s.root!=root)Carriers[id]=s=new BallisticDisplay(root);
        return s;
    }
    internal static Transform Round(Transform root,string marker)
    {
        int end=marker.IndexOf('|',8);
        if(end<0||!int.TryParse(marker.Substring(8,end-8),out int id)||!Ammunition.ContainsKey(id)||
           !GunPivot.TryResolve(root,marker.Substring(end+1),out var parent)||!parent)return null;
        var s=Get(root);
        foreach(var child in s.rounds)if(child&&child.parent==parent)return child;
        var round=new GameObject("FA exposed round "+id).transform;
        round.SetParent(parent,false);
        // Keep unit scale during streamed mesh registration and rebinding.
        s.rounds.Add(round);return round;
    }
    internal static void Elevate(Transform root,Transform pitch,Quaternion rest,Vector3 localAxis)
    {
        if(!Carriers.TryGetValue(root.GetInstanceID(),out var s)||s.root!=root||PivotDriver.IsArmory(root))return;
        s.Update();
        if(s.weapon==null||s.angle<=0)return;
        // Override the visual hinge only while the game is preparing a ballistic shot.
        float native=Quaternion.Angle(rest,pitch.localRotation);
        float correction=Mathf.Max(0,s.angle-s.restSlope);
        if(native<correction)pitch.localRotation=rest*Quaternion.AngleAxis(-correction,localAxis);
    }
    private void Update()
    {
        if(lastFrame==Time.frameCount)return;
        lastFrame=Time.frameCount;
        if(!binder && Time.unscaledTime>=retry){
            binder=NativeStationResolver.BinderFor(root);
            if(!binder)binder=root.GetComponentInParent<EntityBinder>();
            retry=Time.unscaledTime+.3f;
        }
        if(!binder||!binder.TryGetEntity(out var owner)||!owner.IsAlive){weapon=null;angle=0;show=true;return;}
        if(!owner.Equals(unit)||!station.IsAlive||weapon==null){
            if(owner.Equals(unit)&&Time.unscaledTime<retry)return;
            unit=owner;retry=Time.unscaledTime+.3f;weapon=null;show=true;angle=0;
            var info=RotorMotion.ReadComponent<UnitBattleInfoSetComponent>(unit);
            if(info==null)return;
            foreach(var e in info.Weapons.ToArray()){
                if(e.Weapon?.WeaponInfo!=null && Ammunition.ContainsKey(e.Weapon.WeaponInfo.Id)&&e.WeaponEntity.IsAlive){
                    weapon=e.Weapon;station=e.WeaponEntity;break;
                }
            }
        }
        if(weapon==null)return;
        int ammo=Ammunition[weapon.WeaponInfo.Id];
        var box=RotorMotion.ReadComponent<AmmunitionBoxComponent>(unit);
        if(box?.AmmunitionBox==null || !box.AmmunitionBox.TryGetValue(ammo,out var roundsLeft))return;
        bool loaded=roundsLeft.AmmoQuantity.Value>0;
        bool reloading=station.Has<MagazineReloadingComponent>();
        show=loaded && !reloading && weapon.AmmoInMagazine.Value>0;
        // Vertical ground launchers keep AimingComponent even when parked.
        // The ground mission is attached to the selected station when ordered.
        bool preparing=station.Has<GroundTargetComponent>();
        bool vertical=weapon.WeaponInfo.IsVerticalLauncher;
        float goal=preparing&&loaded&&!reloading?(vertical?90f:Mathf.Clamp(weapon.TargetVerticalAngle,0,85)):0;
        angle=Mathf.MoveTowards(angle,goal,Time.deltaTime*60);
    }
    internal static void Tick()
    {
        foreach(var kv in Carriers){
            var s=kv.Value;
            if(!s.root){Expired.Add(kv.Key);continue;}
            if(!s.root.gameObject.activeInHierarchy)continue;
            if(PivotDriver.IsArmory(s.root)){s.show=true;s.angle=0;}else s.Update();
            foreach(var round in s.rounds)if(round && round.gameObject.activeSelf!=s.show)
                round.gameObject.SetActive(s.show);
        }
        foreach(var id in Expired)Carriers.Remove(id);
        Expired.Clear();
    }
}
