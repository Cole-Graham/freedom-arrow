using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppDefaultEcs;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppBrokenArrow.Shared.Ecs.Helpers;

namespace FreedomArrow.Conquest;
// Overpressure sliding scale (Lateralus 8 Dec 2026, thread 1572962048705429598, 15:3x "queue up the proposal for dev.1"; sheet
// 1oVtY7pUzf8b81OinXR7HPeXqVOj0ySVf4tyucBht3Mw). Replaces the HE/HEAT split (HeSplit.cs) and BombRoof.cs: HE targets HEAT armour again.
// Vanilla (docs/engine/overpressure.md): a unit closer than OverpressureRadius to the blast takes the whole hit on its roof, and one just outside takes
// it on the face picked from the impact angle. Here a hit the game forced to the roof by overpressure uses a blended armour value instead:
//   s = 0.1 + 0.9 x (1 - d / R)^2   (top share: 1 at the blast, 0.1 at the edge of R)
//   A = s x roof armour + (1 - s) x armour of the face the blast reaches (D1: armour blend, so damage falls to almost 0 at the edge)
//   result x f(A) / f(roof), f(A) = P^2 / (P^2 + A^2), P = the penetration the game used.
// d comes from the game's own linear falloff: base damage = Damage x (1 - d / HealthAOERadius), so d = (1 - base / Damage) x HealthAOERadius.
// d = 0 (the unit struck, or a unit touching the burst) gives s = 1: full roof, as vanilla (D2). The face is measured like
// GetArmorSideFromShotVector (that game method is not called on forced roof hits): the burst point (shell Position) to the target centre, roof when
// it comes down steeper than 30 degrees, front arc as CombatHooks (FrontArcDegrees). If the shell has no position the side armour is used (logged).
// Left alone: hits not forced to the roof, top-attack ammunition, NoDamageFalloff rounds (cluster), kinetic rounds, AI shot scoring (real hits only,
// CombatHooks.MarkRealHit), and units whose roof and face armour are equal (infantry).
// Postfix on BattleSystemHelpers.CalculateHitDamage, first in line so LaserArmour, CoverDamage, the crit queue, the shot log and air stun see the
// blended damage. Logs: install line, the first 5 blended hits, shot-log lines "overpressure_blend" (200), the first error, then off.
// Armour basis (0.9.12-dev.2, Lateralus 8 Dec 2026 17:5x, from his Calculator: "Squared curve shape, double the overpressure radius, and 25% HEAT +
// 100% KE armor basis"): for these blast rounds against ground vehicles and ships, the armour every step starts from is OpHeatShare x HEAT + KE of that
// face (roof and face alike), not HEAT alone: a forced roof hit at d = 0 uses the roof basis, 0 < d < R blends the two bases, and a hit the game did
// not force to the roof (outside R, or a direct hit by angle) uses the basis of the face the game picked. Infantry, helicopters and planes keep the
// game's armour. The radius x2 is data (overpressure_x2_1208.py).
public sealed partial class Prototype
{
    static bool opBlendOff,opPosition;
    static int opBlendLogged,opBlendNoPosition;
    [ThreadStatic] static Entity hitShell;
    [ThreadStatic] static bool hitShellSet;
    static void InstallOverpressureBlend()
    {
        var m=AccessTools.Method(typeof(BattleSystemHelpers),"CalculateHitDamage")??throw new MissingMethodException("BattleSystemHelpers","CalculateHitDamage");
        opPosition=NativeEcs.Compiled<TransformComponent>();
        if(!opPosition)MelonLogger.Warning("FREEDOM_ARROW_OVERPRESSURE_BLEND TransformComponent access not compiled: side armour used as the blast face");
        instance!.HarmonyInstance.Patch(m,postfix:new HarmonyMethod(typeof(Prototype),nameof(OverpressureBlendAfter)){priority=Priority.First});
        MelonLogger.Msg("FREEDOM_ARROW_OVERPRESSURE_BLEND installed: BattleSystemHelpers.CalculateHitDamage (postfix, runs for every hit; acts only on real hits the game forced to the roof by overpressure): top share 0.1 + 0.9 x (1 - d/R)^2, armour blend, basis 0.25 x HEAT + KE on ground vehicles and ships (also for this round's hits outside R); HE split off");
    }
    // Called from CombatHooks.MarkRealHit (GetPenetrationForShell postfix): the shell of the hit that follows.
    static void OverpressureShell(Entity shell){hitShell=shell;hitShellSet=true;}
    static T EnumOf<T>(T _,int v) where T:struct,Enum=>(T)(object)v;   // was in HeSplit.cs; LaserArmour uses it
    static float OpShare(float p,float a)=>p*p/(p*p+a*a);
    const float OpHeatShare=0.10f;   // 0.25 in 0.9.12-dev.2; 0.10 from dev.3 (Lateralus 9 Dec 2026 00:2x "Lets go with option B")
    // OpHeatShare x HEAT + KE of one face (ArmorTargeted HEAT = 2, KE = 1)
    static float OpBasis(Units data,Ammunitions a,ArmorSides side)=>OpHeatShare*BattleSystemHelpers.GetArmorBySideAndType(data,a.ArmorTargeted,side)+BattleSystemHelpers.GetArmorBySideAndType(data,EnumOf(a.ArmorTargeted,1),side);
    static int opBasisLogged;
    public static void OverpressureBlendAfter(Entity __0,float __1,Ammunitions __2,float __3,bool __4,ArmorSides __5,ref float __result)
    {
        bool shellSet=hitShellSet;hitShellSet=false;
        if(opBlendOff||!realHit||__2==null||__result<=0||__3<=0)return;
        try
        {
            float R=__2.OverpressureRadius,blast=__2.HealthAOERadius,raw=__2.Damage;
            if(R<=0||blast<=0||raw<=0||__2.NoDamageFalloff||__2.TopArmorAttack||__2.IsTopArmorArmorAttack||(int)__2.ArmorTargeted!=2)return;
            if(!__0.IsAlive||!__0.Has<UnitComponent>())return;
            var data=NativeEcs.Read<UnitComponent>(__0).UnitData;if(data==null)return;
            if(((int)data.Type&(2|8|16))!=0)return;   // infantry, helicopters, planes: the game's armour
            float d=Math.Max(0f,(1f-Math.Min(1f,__1/raw))*blast);
            if(!__4||d<=0.001f)
            {   // not forced to the roof (outside R, or a direct hit by angle), or a forced hit at d = 0: the basis of the face the game used
                if(__4&&d>=R)return;   // forced by something else (ForceTopAttack)
                var side=__4?ArmorSides.Top:__5;
                float game=BattleSystemHelpers.GetArmorBySideAndType(data,__2.ArmorTargeted,side),basis=OpBasis(data,__2,side);
                float fg=OpShare(__3,game);if(fg<=0||basis==game)return;
                float was=__result;__result=was*OpShare(__3,basis)/fg;
                int m=Interlocked.Increment(ref opBasisLogged);
                if(m<=5)MelonLogger.Msg($"FREEDOM_ARROW_OVERPRESSURE_BASIS {__2.Name} on {data.Name}: {side} HEAT {game} -> basis {basis:0.#} ({OpHeatShare:0.##} HEAT + KE), d {d:0.##} of R {R:0.##}, damage {was:0.###} -> {__result:0.###}");
                if(m<=200)ShotLine("overpressure_basis",new{ammo=__2.Name,ammoId=__2.Id,unit=data.Id,side=side.ToString(),forced=__4,d=Math.Round(d,2),R,heat=game,basis=Math.Round(basis,1),before=Math.Round(was,3),after=Math.Round(__result,3)});
                return;
            }
            if(d>=R)return;   // beyond R: forced by something else (ForceTopAttack)
            float s=0.1f+0.9f*(1f-d/R)*(1f-d/R);
            var face=ArmorSides.Sides;bool measured=false;
            if(opPosition&&shellSet&&hitShell.IsAlive&&hitShell.Has<TransformComponent>())
            try
            {
                var burst=NativeEcs.Property<TransformComponent,Vector3>(hitShell,"Position");
                var centre=NativeEcs.Property<TransformComponent,Vector3>(__0,"CenterPosition");
                var impact=centre-burst;
                if(impact.sqrMagnitude>1e-4f)
                {
                    measured=true;
                    if(impact.y<-0.5f*impact.magnitude)face=ArmorSides.Top;
                    else
                    {
                        var target=__0;
                        var local=TransformationHelper.ToLocalDirection(-impact,ref target);
                        BattleSystemHelpers.LocalDirectionToLocalAngles(local,out float h,out _);
                        float ah=Math.Abs(h);
                        face=ah<=45f?ArmorSides.Front:ah<=135f?ArmorSides.Sides:ArmorSides.Back;
                        if(face==ArmorSides.Sides&&config!=null&&config.FrontArcDegrees>45&&CritRule.WidenFront((int)face,h,config.FrontArcDegrees))face=ArmorSides.Front;
                    }
                }
            }
            catch(InvalidOperationException){measured=false;face=ArmorSides.Sides;}
            if(!measured&&Interlocked.Increment(ref opBlendNoPosition)==1)MelonLogger.Warning("FREEDOM_ARROW_OVERPRESSURE_BLEND no burst position for a hit: side armour used (logged once)");
            var heat=__2.ArmorTargeted;
            int topGame=BattleSystemHelpers.GetArmorBySideAndType(data,heat,ArmorSides.Top);   // the armour the game used for this forced roof hit
            float top=OpBasis(data,__2,ArmorSides.Top),faceArmour=OpBasis(data,__2,face);
            float blended=s*top+(1f-s)*faceArmour;
            float before=__result,ft=OpShare(__3,topGame);if(ft<=0)return;
            __result=before*OpShare(__3,blended)/ft;
            int n=Interlocked.Increment(ref opBlendLogged);
            if(n<=5)MelonLogger.Msg($"FREEDOM_ARROW_OVERPRESSURE_BLEND {__2.Name} on {data.Name}: d {d:0.##} of R {R:0.##}, top share {s:0.###}, roof {top:0.#} / {face} {faceArmour:0.#} (basis {OpHeatShare:0.##} HEAT + KE; game roof {topGame}) -> {blended:0.#}, damage {before:0.###} -> {__result:0.###}{(measured?"":" (no burst position)")}");
            if(n<=200)ShotLine("overpressure_blend",new{ammo=__2.Name,ammoId=__2.Id,unit=data.Id,d=Math.Round(d,2),R,share=Math.Round(s,3),face=face.ToString(),measured,top,faceArmour,blended=Math.Round(blended,1),penetration=__3,before=Math.Round(before,3),after=Math.Round(__result,3)});
        }
        catch(Exception e){opBlendOff=true;MelonLogger.Error("FREEDOM_ARROW_OVERPRESSURE_BLEND_FAILED: vanilla overpressure for this session. "+e.Message);}
    }
}
