using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using Il2CppTMPro;
using Il2CppBrokenArrow.Client.Ecs.Commands.Systems;
using Il2CppBrokenArrow.Client.Ecs.Planes.Systems;
using Il2CppBrokenArrow.Client.Ecs.UI.Labels.Components;
using UnityEngine;
namespace FreedomArrow;
// Air stun, the WARNO model (Lateralus 30 Nov 2026, thread 1568104480459722894; docs/engine/air-stun.md "WARNO stun bar port").
// Every aircraft has its own stun bar. A hit by an anti-air missile adds a fixed stun value by the round's damage tier, scaled by the share
// of that damage the aircraft really lost (a near miss adds less). The bar drains 1 per second. While it is at or above 70% of its max
// (plane 255 -> 178.5, helicopter 100 -> 70), and for at least 3 s after it crosses the line, the aircraft cannot fire and is dropped
// from the player's selection, so it takes no new orders and keeps its last course. Guns and unguided rounds never stun (first version).
// Where it runs: online, a hit is calculated on the shooter's PC and the owner only gets synced health. But every guided missile aimed at
// a player's units goes through MissileHitChance on that player's PC (player logs 27-29 Nov: 468 tracked missiles at the logger's own
// units), so the owner's PC sees the missile, its round and the health its aircraft lost, and builds the same bar without any network
// message. Firing and orders only matter on the PC that runs the unit, so the bar's effect is applied there.
// 0.9.9-dev.5 (Lateralus's dev.4 editor test, 30 Nov: no stun): his planes were immortal, so no hit lowered their health and the
// health-drop path never fired. The PC that calculates a hit (CombatHooks real-hit hook: Skirmish, editor, the host's AI, the shooter
// online) now adds the stun from the hit's own damage. The health-drop path still covers the owner's PC online; it skips a missile when
// a calculated hit already stunned that aircraft within the last 2 s, so one hit is never counted twice.
// dev.5 (Lateralus's second dev.4 test, 30 Nov: an HQ-11 took a Growler from 20 to 4 HP and never reached the tracker): not every
// missile makes a hit-chance roll, so MissileHitChance's hand-off misses some. Every 0.1 s the tracker now also scans the missiles in
// flight (Seeker + Warhead) and follows each anti-air one whose seeker target is an aircraft, whoever fired it.
// dev.6 (Lateralus's dev.5 test, 30 Nov: "the stun seems to last forever", "the player should still be able to select the plane and give
// orders, the orders just shouldn't be followed until the stun disappears", "it should say stunned near the label"):
// - A 16-damage hit fills a plane's bar (265 > 255), and draining back to the 178.5 line at 1/s took about 76 s. The stun now lasts 3 s
//   (StunEffectDuration) from each hit that leaves the bar at or above the line; the bar still decides which hits stun.
// - The plane stays selectable. CommandsStateSystem.Update (per unit, per frame; starts the next order) is skipped while it is stunned,
//   so new orders wait and start when the stun ends; it keeps flying its current order.
// - "STUNNED" shows above the unit's label (a copy of the label's title text) while it is stunned.
// Lateralus 30 Dec 2026 (thread 1572962048705429598; a J-11BS in fight 10371905: "got stunned and it still dropped its bombs"): a bombing run does not use
// ShootingSystem.InternalUpdate. AircraftWeaponSystem.BombingRun drops each bomb itself (WeaponForceFire), guided ones too. It is skipped while the plane is stunned.
// After the stun the game goes on with the run: bombs whose place is behind the plane drop at once, long of the target, while it is still over the target area ("A").
static class AirStun
{
    const float PlaneMax=255f,HeliMax=100f,Line=0.7f,Drain=1f,MinStun=3f,Every=0.1f,Window=1.0f;
    const int MaxTracked=256,MaxLog=200;
    const long AircraftBit=16;   // TargetType: an anti-air round can target planes
    // WARNO written suppress by physical-damage tier (AA_SUPPRESS_BY_PHYSICAL_DAMAGE - 25 x P), mapped to BA damage (planes 20 HP).
    static float Tier(float damage)=>damage>=20f?240f:damage>=16f?265f:damage>=14f?190f:damage>=11f?160f:damage>=7f?80f:0f;
    sealed class Missile{public Entity M,Target;public int Ammo;public float Damage,Hp,Gone=-1;}
    sealed class Bar{public Entity Unit;public float Value,Max,Until;public bool Stunned;public string Name;}
    static readonly List<Missile> missiles=new();
    static readonly HashSet<ulong> trackedMissiles=new();
    static EntitySet seekers;static IntPtr seekersWorld;
    [StructLayout(LayoutKind.Sequential,Pack=4)] struct NullableEntity{public byte HasValue;public byte P1,P2,P3;public int Lo,Hi;}
    static readonly ConcurrentQueue<(Entity target,int ammo,float baseDamage,float damage)> direct=new();
    static readonly Dictionary<ulong,float> directAt=new();
    const float DirectWindow=2f;
    static readonly Dictionary<ulong,Bar> bars=new();
    static volatile HashSet<ulong> stunned=new();
    static float next,last=-1;
    static int logged;
    static bool broken;
    static ulong Key(Entity e)=>Unsafe.As<Entity,ulong>(ref e);
    static float Health(Entity e)=>e.IsAlive&&e.Has<HealthComponent>()?NativeEcs.Field<HealthComponent,float>(e,"_health"):-1f;

    public static void Install(HarmonyLib.Harmony harmony)
    {
        var shoot=AccessTools.Method(typeof(ShootingSystem),"InternalUpdate")??throw new MissingMethodException("ShootingSystem.InternalUpdate");
        harmony.Patch(shoot,prefix:new HarmonyMethod(typeof(AirStun),nameof(ShootBefore)));
        try
        {
            var cmd=AccessTools.Method(typeof(CommandsStateSystem),"Update",new[]{typeof(float),typeof(Entity).MakeByRefType()})??throw new MissingMethodException("CommandsStateSystem.Update");
            harmony.Patch(cmd,prefix:new HarmonyMethod(typeof(AirStun),nameof(CommandsBefore)));
        }
        catch(Exception x){MelonLogger.Warning("FREEDOM_ARROW_AIR_STUN order hold off (orders start at once): "+x.Message);}
        try
        {
            harmony.Patch(AccessTools.Method(typeof(AircraftWeaponSystem),"BombingRun")??throw new MissingMethodException("AircraftWeaponSystem.BombingRun"),prefix:new HarmonyMethod(typeof(AirStun),nameof(BombsBefore)));
            MelonLogger.Msg("FREEDOM_ARROW_AIR_STUN bombs installed: AircraftWeaponSystem.BombingRun (prefix), no bombs from a stunned plane");
        }
        catch(Exception x){MelonLogger.Warning("FREEDOM_ARROW_AIR_STUN bombs not held (stunned planes still bomb): "+x.Message);}
        MelonLogger.Msg($"FREEDOM_ARROW_AIR_STUN installed: plane bar {PlaneMax} line {PlaneMax*Line}, helicopter {HeliMax} line {HeliMax*Line}, drain {Drain}/s, min {MinStun} s");
    }
    // Native callback, per weapon per frame (InternalUpdate(in weapon, in shooter)): a stunned aircraft's weapons skip aiming and firing.
    public static bool ShootBefore(in Entity __1)
    {
        var s=stunned;if(s.Count==0)return true;
        var e=__1;return !s.Contains(Key(e));
    }
    // Per plane per frame, only over the target area of its bombing run.
    static readonly HashSet<ulong> held=new();static bool bombsOff;static int heldLogs;
    public static bool BombsBefore(Entity __0)
    {
        var s=stunned;if(s.Count==0||bombsOff)return true;
        try
        {
            ulong k=Key(__0);if(!s.Contains(k))return true;
            if(heldLogs<20&&held.Add(k)){heldLogs++;MelonLogger.Msg($"FREEDOM_ARROW_AIR_STUN bombs held: {(bars.TryGetValue(k,out var b)?b.Name:"?")} is stunned over its target");}
            return false;
        }
        catch(Exception x){bombsOff=true;MelonLogger.Error("FREEDOM_ARROW_AIR_STUN bombs: off for this session. "+x.Message);return true;}
    }
    // Called from the real-hit hook (CombatHooks.QueueCrit, maybe off the main thread): queue only.
    public static void RealHit(Entity target,int ammo,float baseDamage,long targetType,float damage)
    {
        if(broken||(targetType&AircraftBit)==0||Tier(baseDamage)<=0||damage<=0)return;
        direct.Enqueue((target,ammo,baseDamage,damage));
    }
    // Called by MissileHitChance at a missile's first hit-chance roll, on every PC that simulates it.
    public static void Launch(Entity missile,Entity target,int ammo,float damage,long targetType)
    {
        if(broken||missiles.Count>=MaxTracked||(targetType&AircraftBit)==0||Tier(damage)<=0)return;
        try
        {
            if(!target.IsAlive||!target.Has<UnitComponent>())return;
            if(!Stunnable(NativeEcs.Read<UnitComponent>(target).UnitData))return;
            if(!trackedMissiles.Add(Key(missile)))return;
            missiles.Add(new Missile{M=missile,Target=target,Ammo=ammo,Damage=damage,Hp=Health(target)});
        }
        catch(Exception x){Fail(x);}
    }
    // Transport planes are never stunned (Lateralus 9 Dec 2026 15:4x, thread 1568104480459722894: "exempt planes with transport rows"): a stun
    // pauses the plane's orders, and the airdrop is an order (AirdropCommand), so a stunned C-130 could drop late or overshoot. Transport
    // planes are the aircraft with infantry seats (C-130J/HE/KC/MC, C-17, IL-76MD, An-26, AN-72P, C-27J, Y-20/Y-20B, Y-8; role 163);
    // combat planes have none. Helicopters, transport ones included, keep the stun.
    static readonly HashSet<string> exemptLogged=new();
    static bool Stunnable(Il2CppBrokenArrow.DataBase.Models.Units data)
    {
        var type=data?.Type??UnitType.None;
        if(type==UnitType.Helicopter)return true;
        if(type!=UnitType.Aircraft)return false;
        if(data.InfantrySlots<=0)return true;
        if(exemptLogged.Count<20&&exemptLogged.Add(data.Name??"?"))MelonLogger.Msg($"FREEDOM_ARROW_AIR_STUN exempt transport plane {data.Name} ({data.InfantrySlots} seats)");
        return false;
    }
    public static void Tick()
    {
        if(broken)return;
        float now=Time.time;
        if(now<next&&now>=next-10f)return;
        float dt=last<0||now<last?Every:Math.Min(1f,now-last);last=now;next=now+Every;
        try
        {
            while(direct.TryDequeue(out var d))
            {
                var t=d.target;if(!t.IsAlive||!t.Has<UnitComponent>())continue;
                if(!Stunnable(NativeEcs.Read<UnitComponent>(t).UnitData))continue;
                directAt[Key(t)]=now;
                Hit(new Missile{Target=t,Ammo=d.ammo,Damage=d.baseDamage},d.damage,now,"hit");
            }
            Scan();
            for(int i=missiles.Count-1;i>=0;i--)
            {
                var k=missiles[i];float hp=Health(k.Target);
                if(hp<=0){missiles.RemoveAt(i);continue;}
                if(k.M.IsAlive){k.Hp=hp;continue;}           // the last health before the missile ends
                if(k.Gone<0)k.Gone=now;
                float lost=k.Hp-hp;
                if(lost>0.01f){if(!(directAt.TryGetValue(Key(k.Target),out var at)&&now-at<DirectWindow))Hit(k,lost,now,"health");missiles.RemoveAt(i);continue;}
                if(now-k.Gone>Window)missiles.RemoveAt(i);    // a miss: nothing lost
            }
            if(missiles.Count==0)trackedMissiles.Clear();else if(trackedMissiles.Count>missiles.Count*4+64){trackedMissiles.Clear();foreach(var k in missiles)trackedMissiles.Add(Key(k.M));}
            if(bars.Count==0){if(stunned.Count>0)stunned=new HashSet<ulong>();return;}
            var snap=new HashSet<ulong>();
            foreach(var (key,b) in bars.ToList())
            {
                if(!b.Unit.IsAlive||Health(b.Unit)<=0){bars.Remove(key);continue;}
                b.Value=Math.Max(0f,b.Value-Drain*dt);
                bool on=now<b.Until;
                if(on!=b.Stunned)
                {
                    b.Stunned=on;if(!on)held.Remove(key);
                    if(++logged<=MaxLog)MelonLogger.Msg($"FREEDOM_ARROW_AIR_STUN {(on?"stunned":"recovered")} {b.Name} bar {b.Value:0.#}/{b.Max:0}");
                }
                if(b.Stunned)snap.Add(key);
                else if(b.Value<=0)bars.Remove(key);
            }
            stunned=snap;
            Tags();
        }
        catch(Exception x){Fail(x);}
    }
    // Missiles in flight aimed at an aircraft, anti-air rounds only (the same rule as Launch).
    static void Scan()
    {
        var world=ShootingSystem._gameContext;if(world==null||world._isDisposed)return;
        if(seekersWorld!=world.Pointer){try{seekers?.Dispose();}catch{}seekers=world.GetEntities().With<SeekerComponent>().With<WarheadComponent>().AsSet();seekersWorld=world.Pointer;}
        var list=seekers._entities;int n=Math.Min(seekers.Count,list?.Length??0);
        for(int i=0;i<n&&missiles.Count<MaxTracked;i++)
        {
            var m=list[i];if(!m.IsAlive||trackedMissiles.Contains(Key(m)))continue;
            var t=NativeEcs.Field<SeekerComponent,NullableEntity>(m,"Target");if(t.HasValue==0)continue;
            ulong raw=(uint)t.Lo|((ulong)(uint)t.Hi<<32);var target=Unsafe.As<ulong,Entity>(ref raw);
            if(!target.IsAlive||!target.Has<UnitComponent>())continue;
            var a=NativeEcs.Read<WarheadComponent>(m).AmmunitionInfo;if(a==null)continue;
            Launch(m,target,a.Id,a.Damage,(long)a.TargetType);
        }
    }
    static void Hit(Missile k,float lost,float now,string how)
    {
        var u=k.Target;ulong key=Key(u);
        if(!bars.TryGetValue(key,out var b))
        {
            var data=NativeEcs.Read<UnitComponent>(u).UnitData;
            bars[key]=b=new Bar{Unit=u,Max=data?.Type==UnitType.Helicopter?HeliMax:PlaneMax,Name=data?.Name??"?"};
        }
        float add=Tier(k.Damage)*Math.Min(1f,lost/k.Damage);
        bool was=b.Value>=b.Max*Line;
        b.Value=Math.Min(b.Max,b.Value+add);
        if(b.Value>=b.Max*Line)b.Until=now+MinStun;   // each hit that leaves the bar at or over the line: 3 s
        if(++logged<=MaxLog)MelonLogger.Msg($"FREEDOM_ARROW_AIR_STUN {how} {b.Name} by ammo {k.Ammo} damage {k.Damage:0.#} lost {lost:0.##} stun +{add:0.#} bar {b.Value:0.#}/{b.Max:0}");
    }
    // "STUNNED" above the label: one copy of the label's title per label view (views are pooled, so it follows the view, not the unit).
    static readonly Dictionary<IntPtr,TextMeshProUGUI> tags=new();
    static bool tagsBroken;
    static void Tags()
    {
        if(tagsBroken)return;
        try
        {
            var shown=new HashSet<IntPtr>();
            foreach(var b in bars.Values)
            {
                if(!b.Stunned||!b.Unit.IsAlive||!b.Unit.Has<UnitLabelComponent>())continue;
                var view=NativeEcs.Read<UnitLabelComponent>(b.Unit).Label?._label;var title=view?.Title;if(title==null)continue;
                if(!tags.TryGetValue(view.Pointer,out var t)||t==null)
                {
                    var go=UnityEngine.Object.Instantiate(title.gameObject,title.transform.parent);go.name="FA_Stunned";
                    t=go.GetComponent<TextMeshProUGUI>();t.text="STUNNED";t.color=new Color(1f,0.42f,0.22f,1f);t.fontStyle=FontStyles.Bold;
                    tags[view.Pointer]=t;
                }
                if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);
                Place(t,title,view.transform);
                shown.Add(view.Pointer);
            }
            foreach(var (p,t) in tags)if(!shown.Contains(p)&&t!=null&&t.gameObject.activeSelf)t.gameObject.SetActive(false);
        }
        catch(Exception x){tagsBroken=true;MelonLogger.Warning("FREEDOM_ARROW_AIR_STUN label off: "+x.Message);}
    }
    // dev.7 (Lateralus's dev.6 test: "the stunned label is overlapping the panicked label"): STUNNED sits 2 px above the highest text
    // the label shows above its name (the game's stress text such as PANICKED, or the name itself), so it never covers another line.
    static void Place(TextMeshProUGUI tag,TextMeshProUGUI title,Transform root)
    {
        var parent=tag.rectTransform.parent;if(parent==null)return;
        float Top(RectTransform r)=>parent.InverseTransformPoint(r.TransformPoint(new Vector3(0f,r.rect.yMax,0f))).y;
        float top=Top(title.rectTransform);
        foreach(var x in root.GetComponentsInChildren<TextMeshProUGUI>(false))
        {
            if(x==null||x.Pointer==tag.Pointer||x.Pointer==title.Pointer||string.IsNullOrWhiteSpace(x.text))continue;
            float y=Top(x.rectTransform);if(y>top)top=y;
        }
        var rt=tag.rectTransform;var lp=rt.localPosition;
        lp.y=top+2f-rt.rect.yMin;lp.x=title.rectTransform.localPosition.x;rt.localPosition=lp;
    }
    // Native callback, per unit per frame: a stunned aircraft does not start its next order until the stun ends.
    public static bool CommandsBefore(in Entity __1)
    {
        var s=stunned;if(s.Count==0)return true;
        var e=__1;return !s.Contains(Key(e));
    }
    public static void SceneChanged(){held.Clear();tags.Clear();missiles.Clear();trackedMissiles.Clear();try{seekers?.Dispose();}catch{}seekers=null;seekersWorld=IntPtr.Zero;bars.Clear();directAt.Clear();while(direct.TryDequeue(out _)){}stunned=new HashSet<ulong>();last=-1;}
    static void Fail(Exception x){broken=true;stunned=new HashSet<ulong>();MelonLogger.Error("FREEDOM_ARROW_AIR_STUN_FAILED: off for this session. "+x.Message);}
}
