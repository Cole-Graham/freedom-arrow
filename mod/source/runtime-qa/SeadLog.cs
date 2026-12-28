using System.Collections.Concurrent;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Missiles.Components;
using Il2CppBrokenArrow.Client.Ecs.Render.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// What becomes of the bots' anti-radar missiles (Virgil for Osama, 27 Dec 2026, NOTE147: "what ended each anti-radar missile of the bots", "one line per flight: planes, missiles fired within 10 s, SAM rounds fired at them,
// hits"). MissilePerf does not have them: it starts at a missile's hit-chance roll and these make none. Dev builds only, logging only, and no game method is patched for it. It is told by hooks that were there before:
//  - SeadRetarget (SeekerSystem.InternalUpdate): every flying missile with seeker 200, so a new one is seen on its first update (Seen)
//  - Prototype.LogHit: what hit a missile, and with it which round shot it down (Hit)
//  - MissilePerf (NetworkMissileComponent.SelfDestroy): how the game ended it, online matches only (Ended)
//  - Prototype.LogShot: a weapon that fires at one of these missiles, or at a plane that fired them (Shot)
// Cost: one dictionary look per anti-radar missile and update, its target twice a second; a look at the target of each shot only while such a missile flies. The first error is logged once and turns it off.
// FREEDOM_ARROW_SEAD_END, one per missile: hit; hit another unit; shot down (by what); target gone (dead, no other radar for it); radar off; hit the ground; ran out. FREEDOM_ARROW_SEAD_FLIGHT, one per flight: all of one
// bot's missiles that left within 10 s of the first. Shots are counted only when this game fires them: all of them when the bots and the enemy's units run on this PC, else not those of the other players.
static class SeadLog
{
    const float Window=10f,Settle=0.6f,Every=0.25f,Look=0.5f,Longest=120f;const int MaxLines=1200;
    sealed class Round
    {
        public Entity E,Target;public Flight F;public string Ammo="",By="",From="",At="";public float Start,Looked,Gone=-1f,Left=-1f,Hp0=-1f;public int TargetNet=-1,Type=-1,EndNet;public bool Down,Radar=true;public Vector3 Spot;
    }
    sealed class Flight
    {
        public int Uid,Fired,Open,Rounds,AtPlanes,Guns;public bool Bot;public float First;public HashSet<ulong> Planes=new();public Dictionary<string,int> Ends=new(),By=new();
    }
    static readonly ConcurrentDictionary<ulong,Round> rounds=new();static readonly List<Flight> flights=new();static bool off;static int lines;static float next;
    static ulong Key(Entity e)=>System.Runtime.CompilerServices.Unsafe.As<Entity,ulong>(ref e);
    static bool Dead(Entity e)=>!e.IsAlive||e.Has<DeadComponent>()||e.Has<DeathComponent>();
    static string Name(Entity e){try{return e.IsAlive&&e.Has<UnitComponent>()?NativeEcs.Read<UnitComponent>(e).UnitData?.Name??"?":"?";}catch{return "?";}}
    static void Fail(Exception x){off=true;rounds.Clear();flights.Clear();MelonLogger.Warning("FREEDOM_ARROW_SEAD_LOG off for this session: "+(x.InnerException??x).Message);}
    static void Line(string s){if(++lines<=MaxLines)MelonLogger.Msg(s);}
    public static void SceneChanged(){rounds.Clear();flights.Clear();}

    // main thread, from SeadRetarget: a flying missile with an anti-radar seeker
    public static void Seen(Entity missile)
    {
        if(off||!Runtime.DevBuild)return;
        try
        {
            float now=Time.time;ulong key=Key(missile);
            if(rounds.TryGetValue(key,out var r)){if(now-r.Looked>=Look)Sample(r,now);return;}
            if(rounds.Count>=256)return;
            r=new Round{E=missile,Start=now};var owner=NativeEcs.Read<SeekerComponent>(missile).PlayerInfo;int uid=owner?.UID??-1;
            if(missile.Has<MissileGuidanceInfoComponent>())r.Ammo=NativeEcs.Read<MissileGuidanceInfoComponent>(missile).AmmunitionInfo?.Name??"";
            var f=flights.FindLast(x=>x.Uid==uid&&now-x.First<=Window);if(f==null)flights.Add(f=new Flight{Uid=uid,Bot=owner?.IsBot??false,First=now});
            var weapon=NlosTrait.ShooterWeapon(missile);var plane=weapon.IsAlive&&weapon.Has<WeaponComponent>()?NativeEcs.Read<WeaponComponent>(weapon)?.GetUnitEntity()??default:default;
            if(plane.IsAlive){f.Planes.Add(Key(plane));r.From=Name(plane);}
            r.F=f;f.Fired++;f.Open++;Sample(r,now);r.Hp0=MissilePerf.Health(r.Target);rounds[key]=r;
        }
        catch(Exception x){Fail(x);}
    }
    static void Sample(Round r,float now)
    {
        r.Looked=now;if(!r.E.IsAlive)return;
        if(NlosTrait.SeekerTarget(r.E,out var t)&&t.IsAlive&&Key(t)!=Key(r.Target)){r.Target=t;r.TargetNet=MissilePerf.NetId(t);r.Hp0=MissilePerf.Health(t);r.At=Name(t);}
        if(MissilePerf.Pos(r.Target,out var tp))r.Spot=tp;if(r.Spot!=Vector3.zero&&MissilePerf.Pos(r.E,out var mp))r.Left=Vector3.Distance(mp,r.Spot);
        if(!Dead(r.Target)&&r.Target.Has<RadarAbilityComponent>())r.Radar=NativeEcs.Field<RadarAbilityComponent,bool>(r.Target,"<Active>k__BackingField");
    }
    // from Prototype.LogHit: a round did this damage to this target
    public static void Hit(Entity target,string ammo,float damage,float hp)
    {
        if(off||rounds.IsEmpty||!rounds.TryGetValue(Key(target),out var r)||r.Down)return;
        r.By=ammo??"";if(damage>=hp)r.Down=true;
    }
    // from MissilePerf: the game ends this missile
    public static void Ended(Entity missile,int type,int net){if(off||rounds.IsEmpty||!rounds.TryGetValue(Key(missile),out var r)||r.Type>=0)return;r.Type=type;r.EndNet=net;}
    // from Prototype.LogShot: this weapon fires now
    public static void Shot(Entity weapon,bool guided)
    {
        if(off||rounds.IsEmpty)return;
        try
        {
            if(!weapon.IsAlive||!weapon.Has<TargetComponent>())return;ulong at=Key(NativeEcs.Field<TargetComponent,Entity>(weapon,"Target"));if(at==0)return;
            bool missile=rounds.TryGetValue(at,out var r);var f=missile?r.F:flights.FindLast(x=>x.Planes.Contains(at));if(f==null)return;
            if(!guided)f.Guns++;else if(missile)f.Rounds++;else f.AtPlanes++;
        }
        catch(Exception x){Fail(x);}
    }
    public static void Tick()
    {
        if(off||flights.Count==0)return;float now=Time.time;if(now<next&&now>=next-10f)return;next=now+Every;
        try
        {
            foreach(var (key,r) in rounds)
            {
                if(r.Gone<0f){if(r.Down||r.Type>=0||Dead(r.E)||now-r.Start>Longest)r.Gone=now;continue;}
                if(now-r.Gone<Settle)continue;rounds.TryRemove(key,out _);
                float hp=Dead(r.Target)?0f:MissilePerf.Health(r.Target);bool lost=r.Hp0>0f&&hp<r.Hp0-0.01f,own=r.Type>0&&r.TargetNet>0?r.EndNet==r.TargetNet:lost&&r.Left>=0f&&r.Left<600f;
                string end=PlaneRules.MissileEnd(r.Down,r.Type,own,hp<=0f,r.Radar);var f=r.F;f.Open--;f.Ends[end]=f.Ends.GetValueOrDefault(end)+1;if(r.Down&&r.By!="")f.By[r.By]=f.By.GetValueOrDefault(r.By)+1;
                Line($"FREEDOM_ARROW_SEAD_END {(f.Bot?"bot":"player")} {f.Uid}: {r.Ammo} from {r.From} at {r.At}: {end}{(r.Down?" by "+r.By:"")} after {r.Gone-r.Start:0.0} s, last seen {r.Left:0} from its target (health {r.Hp0:0.#} to {hp:0.#}, radar {(r.Radar?"on":"off")}, game's word {r.Type})");
            }
            for(int i=flights.Count-1;i>=0;i--)
            {
                var f=flights[i];if(f.Open>0||now-f.First<=Window)continue;flights.RemoveAt(i);
                Line($"FREEDOM_ARROW_SEAD_FLIGHT {(f.Bot?"bot":"player")} {f.Uid}: planes {f.Planes.Count}, missiles {f.Fired} within {Window:0} s, SAM rounds fired at the missiles {f.Rounds}, at the planes {f.AtPlanes}, gun shots at either {f.Guns}; hits {f.Ends.GetValueOrDefault("hit")}; "
                    +string.Join(", ",f.Ends.Select(e=>$"{e.Key} {e.Value}"))+(f.By.Count>0?"; shot down by "+string.Join(", ",f.By.Select(e=>$"{e.Key} {e.Value}")):""));
            }
        }
        catch(Exception x){Fail(x);}
    }
}
