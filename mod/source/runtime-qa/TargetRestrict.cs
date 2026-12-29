using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Il2CppDefaultEcs;
using MelonLoader;
namespace FreedomArrow;
// Air defence target restriction that the game respects (Lateralus 7-8 Dec 2026, thread Lateralus3: a PAC-2 set to AIR only "wouldn't fire at the
// growlers. The aim reticle would keep turning on repeatedly but it would never fire"; "queue it for dev.1").
// ActualArrow's FlatIncomeMod TargetFilter (the "AIR DEFENCE TARGETS" panel: SEAD / AIR / BALLISTIC / CRUISE since 28 Dec 2026, AaTargetKinds.cs) removes a blocked lock after the game has
// chosen it. The game scores an incoming SEAD missile +500000 (+500000 again when it is aimed at this unit; docs/engine/target-and-ammo-selection.md),
// so it chose the same blocked missile again every frame and never the allowed aircraft.
// Here a blocked target is out of range for that unit: in the existing BattleSystemHelpers.GetAmmoShootingDistance postfix (HeliRange.RangeAfter,
// no new hook) the range is 0 when the shooter unit has the target's kind switched off, so EvaluateTargets drops it ("Can't select good shell")
// and the weapon picks the next target. FlatIncomeMod's own lock removal stays as a fallback.
// Data: read once a frame (LateUpdate, main thread) from FlatIncomeMod.TargetFilter by reflection: _blocked (unit key -> kind mask: Sead 1, Air 2,
// Missile 4 = ballistic, Rocket 8 = cruise) and its target sets (_seadGame + _seadTree, _air, _ballCruise, _rockets, as AaTargetKinds.cs sorts them), copied into one immutable snapshot that the range
// postfix only reads. No FlatIncomeMod, no blocked unit, or a reflection failure = no change (vanilla FlatIncomeMod behaviour).
// Logs: install line, the first 5 blocked ranges (unit, target kind), first error then off for the session.
static class TargetRestrict
{
    sealed class Snap{public readonly Dictionary<ulong,int> Units;public readonly Dictionary<ulong,int> Kinds;public Snap(Dictionary<ulong,int> u,Dictionary<ulong,int> k){Units=u;Kinds=k;}}
    static readonly Snap Empty=new(new(),new());
    static Snap snap=Empty;
    static FieldInfo blocked,air,seadGame,seadTree,ballCruise,rockets;
    static bool on,broken,tried;static int logged;static long blocks;static float next;
    // ActualArrow's own key (FlatIncomeMod Game.Key), so both sides name an entity the same way.
    internal static ulong Key(Entity e)=>((ulong)(ushort)e.WorldId<<48)|((ulong)(ushort)e.Version<<32)|(uint)e.EntityId;
    // Runs on the first battle-scene LateUpdate, when every mod assembly is loaded (MelonLoader load order does not matter).
    static void Install()
    {
        tried=true;Type t=null;
        foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){t=a.GetType("FlatIncomeMod.TargetFilter",false);if(t!=null)break;}
        if(t==null){MelonLogger.Msg("FREEDOM_ARROW_TARGET_RESTRICT off: FlatIncomeMod TargetFilter not loaded");return;}
        const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Static;
        blocked=t.GetField("_blocked",F);air=t.GetField("_air",F);seadGame=t.GetField("_seadGame",F);seadTree=t.GetField("_seadTree",F);
        ballCruise=t.GetField("_ballCruise",F);rockets=t.GetField("_rockets",F);
        if(blocked==null||air==null||seadGame==null||seadTree==null||ballCruise==null||rockets==null)
        {MelonLogger.Warning("FREEDOM_ARROW_TARGET_RESTRICT off: FlatIncomeMod TargetFilter fields changed");return;}
        on=true;
        MelonLogger.Msg("FREEDOM_ARROW_TARGET_RESTRICT installed: no new hook; BattleSystemHelpers.GetAmmoShootingDistance postfix (HeliRange, runs for every range query) returns 0 for a target kind the unit has switched off in the AIR DEFENCE TARGETS panel");
        AaTargetKinds.Install(t);
    }
    static void Copy(FieldInfo f,int bit,Dictionary<ulong,int> into)
    {
        if(f.GetValue(null) is not IEnumerable set)return;
        foreach(var o in set){ulong k=unchecked((ulong)(long)o);into[k]=(into.TryGetValue(k,out int m)?m:0)|bit;}
    }
    public static void LateUpdate()
    {
        if(!tried&&Runtime.IsApplied)try{Install();}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_TARGET_RESTRICT_FAILED install: "+e.Message);}
        if(!on||broken)return;
        float now=UnityEngine.Time.time;if(now<next)return;next=now+.1f;
        try
        {
            var u=new Dictionary<ulong,int>();
            if(blocked.GetValue(null) is IDictionary d)foreach(DictionaryEntry e in d){int m=Convert.ToInt32(e.Value);if(m!=0)u[unchecked((ulong)(long)e.Key)]=m;}
            if(u.Count==0){Volatile.Write(ref snap,Empty);return;}
            var k=new Dictionary<ulong,int>();
            Copy(seadGame,1,k);Copy(seadTree,1,k);Copy(air,2,k);Copy(ballCruise,4,k);Copy(rockets,8,k);
            Volatile.Write(ref snap,new Snap(u,k));
        }
        catch(Exception e){broken=true;Volatile.Write(ref snap,Empty);MelonLogger.Error("FREEDOM_ARROW_TARGET_RESTRICT_FAILED: off for this session, ActualArrow's own lock removal only. "+e.Message);}
    }
    public static void SceneChanged()=>Volatile.Write(ref snap,Empty);
    // Called first in HeliRange.RangeAfter. True = the range is now 0.
    internal static bool Block(Entity shooter,Entity target,ref float range)
    {
        var s=Volatile.Read(ref snap);if(s.Units.Count==0)return false;
        if(!s.Units.TryGetValue(Key(shooter),out int mask))return false;
        if(!s.Kinds.TryGetValue(Key(target),out int kind)||(kind&mask)==0)return false;
        range=0;
        Interlocked.Increment(ref blocks);
        if(Interlocked.Increment(ref logged)<=5)MelonLogger.Msg($"FREEDOM_ARROW_TARGET_RESTRICT unit {Key(shooter):X} skips target {Key(target):X} (kind {Kind(kind&mask)}, blocked {Kind(mask)})");
        return true;
    }
    static string Kind(int m)=>string.Join("+",new[]{(m&1)!=0?"SEAD":null,(m&2)!=0?"AIR":null,(m&4)!=0?"BALLISTIC":null,(m&8)!=0?"CRUISE":null}.Where(x=>x!=null));
}
