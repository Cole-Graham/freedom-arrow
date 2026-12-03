using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.Selection;
using Il2CppDefaultEcs;
using UnityEngine;

namespace FAUnitAnimations;

// The tagged ground vehicles use their chosen station's current angles in battle.
// The armory has no battle entity and continues to use its prefab animation.
internal sealed class PgzBattlePose
{
    private readonly int weaponId, alternateWeaponId;
    private EntityBinder binder;
    private Entity owner, turret, weapon;
    private WeaponComponent state;
    private float nextLookup;
    internal Vector3? AimInModelSpace;
    internal bool AlignBore;
    internal bool AboveDeck;

    internal PgzBattlePose(int id,int alternate=0) { weaponId=id; alternateWeaponId=alternate; }

    internal static PgzBattlePose For(string source)
    {
        const string truckPath=";root/body/turret_anim_container/turret_0/weapon_anim_container/weapon_0";
        if(source=="ids=292,293;root/body/turret_0/weapon_0_1_2")return new PgzBattlePose(266);
        if(source=="id=15;root/body/turret_0/weapon_0_1_2")return new PgzBattlePose(367);
        if(source=="id=2010570"+truckPath)return new PgzBattlePose(2010569){AlignBore=true,AboveDeck=true};
        if(source=="id=2010598"+truckPath)return new PgzBattlePose(2010597){AlignBore=true,AboveDeck=true};
        if(source=="id=2009446;root/body/turret_0/weapon_0")return new PgzBattlePose(2009445){AlignBore=true};
        if(source=="id=2021484;root/body/turret_0/weapon_0_1")return new PgzBattlePose(2009365,2009561){AlignBore=true};
        if(source=="id=2009460;root/body/turret_0/weapon_0")return new PgzBattlePose(2009459){AlignBore=true};
        if(source=="id=2021323;root/body/turret_0/weapon_0")return new PgzBattlePose(2021324){AlignBore=true};
        if(source=="id=2021336;root/body/turret_0/weapon_0")return new PgzBattlePose(2021337){AlignBore=true};
        if(source=="id=2019447;root/body/turret_0/weapon_0")return new PgzBattlePose(2019445){AlignBore=true};
        if(source=="id=2009182;root/body/turret_0/weapon_0")return new PgzBattlePose(2009181);
        if(source=="id=2010660;root/body/turret_0/weapon_0")return new PgzBattlePose(2010659);
        if(source=="id=2009948;root/body/turret_0/weapon_0_1")return new PgzBattlePose(2009947);
        if(source=="ids=2009620,2019708;root/body/turret_0/weapon_0")return new PgzBattlePose(2009619,2019707);
        if(source=="id=2010722;root/body/turret_0/weapon_0")return new PgzBattlePose(2010721);
        if(source=="id=2011140;root/body/turret_0/weapon_0_1_2")return new PgzBattlePose(2011139);
        if(source=="id=2009634;root/body/turret_0/weapon_0_1_2")return new PgzBattlePose(2009633);
        if(source=="id=2009648;root/body/turret_2/weapon_0")return new PgzBattlePose(2009647);
        if(source=="id=2009100;root/body/turret_0/weapon_0_1")return new PgzBattlePose(2009099);
        if(source=="id=2011354;root/body/turret_0/weapon_0_1")return new PgzBattlePose(2011353);
        if(source=="ids=2011382,2019395;root/body/turret_0/weapon_0_1")return new PgzBattlePose(2011381);
        if(source=="id=2021035;root/body/turret_0/weapon_0_1_2")return new PgzBattlePose(2009027);
        if(source=="id=2020658;root/body/turret_0/weapon_0")return new PgzBattlePose(2011045);
        if(source=="id=2020747;root/body/turret_0/weapon_0_1")return new PgzBattlePose(2020748);
        if(source=="id=2009002;root/body/turret_0/weapon_0")return new PgzBattlePose(2009001);
        if(source=="id=2010888;root/body/turret_0/weapon_0")return new PgzBattlePose(2010887);
        if(source=="id=3000004;root/body/turret_0/weapon_0_1_2" ||
           source=="id=3000003;root/body/turret_0/weapon_0_1_2")return new PgzBattlePose(2018609);
        if(source=="ids=2020759,2020761;root/body/turret_0/weapon_0")return new PgzBattlePose(2020753,2020762);
        return null;
    }

    internal void Apply(Transform root, Transform yaw, Transform pitch,
                        Quaternion restYaw, Quaternion restPitch, Vector3 elevationAxis, bool yawOnly=false)
    {
        AimInModelSpace=null;
        if(!binder && Time.unscaledTime>=nextLookup){
            nextLookup=Time.unscaledTime+.5f;
            binder=NativeStationResolver.BinderFor(root);
            if(!binder)binder=root.GetComponent<EntityBinder>();
        }
        if(!binder || !binder.TryGetEntity(out var current) || !current.IsAlive){
            state=null;
            return;
        }
        if(state==null || !current.Equals(owner) || !weapon.IsAlive || !turret.IsAlive){
            state=null;
            if(!current.Equals(owner))nextLookup=0;
            owner=current;
            if(Time.unscaledTime<nextLookup)return;
            nextLookup=Time.unscaledTime+.5f;
            var set=RotorMotion.ReadComponent<UnitBattleInfoSetComponent>(owner);
            if(set==null)return;
            foreach(var entry in set.Weapons.ToArray()){
                var w=entry.Weapon;
                if(w?.WeaponInfo==null || (w.WeaponInfo.Id!=weaponId && w.WeaponInfo.Id!=alternateWeaponId) || !entry.WeaponEntity.IsAlive ||
                   !w.TurretParrent.IsAlive || !w.TurretParrent.Has<TurretComponent>())continue;
                state=w;weapon=entry.WeaponEntity;turret=w.TurretParrent;
                break;
            }
            if(state==null)return;
        }
        var t=RotorMotion.ReadComponent<TurretComponent>(turret);
        if(t==null){state=null;return;}
        float azimuth=Mathf.DeltaAngle(t.IdleAngle,t.CurrentHorizontalAngle);
        float elevation=Mathf.DeltaAngle(state.IdleAngle,state.CurrentVerticalAngle);
        if(!float.IsFinite(azimuth) || !float.IsFinite(elevation))return;
        if(AlignBore){
            var actualElevation=Mathf.Clamp(state.CurrentVerticalAngle,state.WeaponInfo.LowerVerticalAngle,state.WeaponInfo.UpperVerticalAngles);
            AimInModelSpace=Quaternion.Euler(-actualElevation,t.CurrentHorizontalAngle,0f)*Vector3.forward;
        }
        yaw.localRotation=Quaternion.AngleAxis(azimuth,yaw.parent.InverseTransformDirection(root.up))*restYaw;
        if(!yawOnly)pitch.localRotation=restPitch*Quaternion.AngleAxis(-elevation,elevationAxis);
    }
}
