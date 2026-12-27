using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppDefaultEcs;
using Il2CppInterop.Runtime;
using MelonLoader;
using MelonLoader.NativeUtils;

namespace FreedomArrow;

// Building damage online (Lateralus 10 Dec 2026, thread Lateralus4: "go code"). Two GBU-55s 0.01 s apart on two squads in one building left
// 2 men alive (his 0.9.12 shot log, fight 10115373): online the shooter's PC only sends each hit (ShellHitSystem.DealUnitDamage, client branch
// -> SendUnitGetDamage) and does not lower the target's health until the server's update arrives (median ~0.15 s, all within 0.4 s in that log).
// ShellHitSystem.DamageBuilding (RVA 0x8B8370) spreads a shell's damage over the squads in the struck segment and sizes each step from the
// squad's health, so the second bomb spent 4 of its 5 steps on a squad the first bomb had already killed.
// Fix: a short ledger of damage this PC has sent to each unit from inside the building loop (CalculateHitDamage postfix, last, only while
// the loop runs). Before the game's loop runs, each ledger unit's health is lowered to min(health, max(0.5, health at first hit - damage sent));
// after it, the real value is put back. Offline and on the host the game has already lowered health, so the min changes nothing; online the
// entry stops mattering once the server's health arrives. Entries end after 2 s; if the health then is still above the prediction, a
// "mismatch" line is logged (the server did not apply all of it).
// Hooks: native detour on ShellHitSystem.DamageBuilding(in HitDamageInfo, FastList<Entity>) - `in` is a pointer, so no Harmony ref-struct
// marshalling; 2 direct native callers (direct hit 0x8BBDE3, blast 0x8B9804); runs for every shell that hits a building, all units.
// Harmony postfix on BattleSystemHelpers.CalculateHitDamage (every hit, acts only inside the loop). Logs: install line, first lowered
// health (3 lines), mismatches (20), first error once, then off for the session.
internal static unsafe class BuildingLedger
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate void DamageBuildingNative(IntPtr damageInfo,IntPtr buffer,IntPtr method);
    static readonly DamageBuildingNative Callback=Thunk;
    static DirectHook<DamageBuildingNative> hook;   // DirectHook (Lateralus 21 Dec 2026, "go"): no MelonLoader process snapshot, which Windows refuses once the game is large
    sealed class Entry{public Entity Unit;public float Base,Sent;public long Until;}
    static readonly Dictionary<ulong,Entry> ledger=new();
    static readonly object gate=new();
    [ThreadStatic] static bool inLoop;
    static readonly long Life=Stopwatch.Frequency*2;
    // Never below 0.5 HP (review relayed by Lateralus 10 Dec): at 0 a dead squad costs only ~0.0016 of the pool per pick, so a bomb on a
    // building whose squads are all dead on the ledger would loop ~14,000 picks, each sending a damage message online. At 0.5 it is at most
    // about 46 picks per GBU-55 and about 10% of the damage lands on the dead squad.
    const float Floor=0.5f;
    static volatile bool off;
    static int lowered,mismatches;static long loops;
    static readonly ConcurrentQueue<string> lines=new();
    static Exception error;
    static ulong Key(Entity e)=>Unsafe.As<Entity,ulong>(ref e);

    public static void Install(HarmonyLib.Harmony h)
    {
        InterceptLead.CheckGameHash();
        var type=AccessTools.TypeByName("Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShellHitSystem")??throw new TypeLoadException("ShellHitSystem");
        var infos=type.GetFields(System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)
            .Where(f=>f.Name.StartsWith("NativeMethodInfoPtr_DamageBuilding_",StringComparison.Ordinal)).ToArray();
        if(infos.Length!=1)throw new MissingMethodException("ShellHitSystem.DamageBuilding: "+infos.Length+" overloads");
        var info=(IntPtr)infos[0].GetValue(null);
        if(info==IntPtr.Zero||Marshal.ReadIntPtr(info)==IntPtr.Zero)throw new MissingMethodException("ShellHitSystem.DamageBuilding");
        if(IL2CPP.il2cpp_method_get_param_count(info)!=2)throw new InvalidOperationException("ShellHitSystem.DamageBuilding parameter count");
        var calc=AccessTools.Method(typeof(BattleSystemHelpers),"CalculateHitDamage")??throw new MissingMethodException("BattleSystemHelpers.CalculateHitDamage");
        // Attach first, then the postfix (19 Dec 2026): a failed attach then leaves nothing patched, so AttachRetry can run Install again.
        hook=new DirectHook<DamageBuildingNative>(Marshal.ReadIntPtr(info),Marshal.GetFunctionPointerForDelegate(Callback));
        hook.Attach();
        tally=TallyOffsets();
        h.Patch(calc,postfix:new HarmonyMethod(typeof(BuildingLedger),nameof(AfterDamage)){priority=Priority.Last});
        MelonLogger.Msg($"FREEDOM_ARROW_BUILDING_LEDGER installed ({hook.How}): ShellHitSystem.DamageBuilding (native detour, every shell hitting a building, all units) + "
            +"BattleSystemHelpers.CalculateHitDamage (postfix, last; acts only inside the building loop); squads this PC already damaged count at the health it sent");
    }
    // vs AI tally (27 Dec 2026): FaTally.BuildingHit is told who hit which building, first thing in the same detour; it only reads. A moved field turns off this part alone.
    static bool tally;
    static bool TallyOffsets()
    {
        RuntimeHelpers.RunClassConstructor(typeof(HitDamageInfo).TypeHandle);
        var c=Il2CppClassPointerStore<HitDamageInfo>.NativeClassPtr;
        foreach(var (name,at) in new[]{("TargetBuildingSegment",0x10),("ShellOwner",0x30)})
        {
            var f=c==IntPtr.Zero?IntPtr.Zero:IL2CPP.il2cpp_class_get_field_from_name(c,name);
            if(f!=IntPtr.Zero&&IL2CPP.il2cpp_field_get_offset(f)==at+2*IntPtr.Size)continue;
            MelonLogger.Warning("FREEDOM_ARROW_BUILDING_LEDGER HitDamageInfo."+name+" moved: offline a squad in a destroyed building has no killer in the vs AI tally");return false;
        }
        return true;
    }
    internal static void Undo(){try{if(hook?.IsHooked==true)hook.Detach();}catch{}hook=null;}
    public static void SceneChanged(){lock(gate)ledger.Clear();}
    static float Health(Entity e)=>NativeEcs.Field<HealthComponent,float>(e,"_health");

    // Damage of each step of the building loop, after every other postfix (crit, overpressure, laser armour).
    static void AfterDamage(Entity __0,float __result)
    {
        if(!inLoop||off||__result<=0f)return;
        try
        {
            if(!__0.IsAlive||!__0.Has<HealthComponent>())return;
            ulong k=Key(__0);long now=Stopwatch.GetTimestamp();
            lock(gate)
            {
                if(!ledger.TryGetValue(k,out var e))ledger[k]=e=new Entry{Unit=__0,Base=Health(__0)};
                e.Sent+=__result;e.Until=now+Life;
            }
        }
        catch(Exception e){Fail(e);}
    }

    static void Thunk(IntPtr damageInfo,IntPtr buffer,IntPtr method)
    {
        if(tally&&FaTally.Offline&&Runtime.IsApplied&&damageInfo!=IntPtr.Zero)FaTally.BuildingHit(*(Entity*)(damageInfo+0x10),*(IntPtr*)(damageInfo+0x30));   // HitDamageInfo.TargetBuildingSegment, ShellOwner (TallyOffsets)
        if(off||!Runtime.IsApplied||inLoop){hook.Trampoline(damageInfo,buffer,method);return;}
        List<(Entity unit,float real,float set)> changed=null;
        try
        {
            long now=Stopwatch.GetTimestamp();
            lock(gate)
            {
                List<ulong> drop=null;
                foreach(var (k,e) in ledger)
                {
                    if(!e.Unit.IsAlive||!e.Unit.Has<HealthComponent>()){(drop??=new()).Add(k);continue;}
                    float real=Health(e.Unit),predicted=Math.Max(0f,e.Base-e.Sent);
                    if(now>e.Until)
                    {
                        (drop??=new()).Add(k);
                        if(real>predicted+0.01f&&mismatches++<20)lines.Enqueue($"FREEDOM_ARROW_BUILDING_LEDGER mismatch: unit health {real:0.###} 2 s after this PC sent {e.Sent:0.###} (health then {e.Base:0.###}, predicted {predicted:0.###})");
                        continue;
                    }
                    float set=Math.Max(Floor,predicted);
                    if(set<real){(changed??=new()).Add((e.Unit,real,set));}
                }
                if(drop!=null)foreach(var k in drop)ledger.Remove(k);
            }
            if(changed!=null)foreach(var c in changed)
            {
                NativeEcs.WriteField<HealthComponent,float>(c.unit,"_health",c.set);
                if(lowered++<3)lines.Enqueue($"FREEDOM_ARROW_BUILDING_LEDGER lowered a damaged squad for the building loop: health {c.real:0.###} -> {c.set:0.###} (server update not here yet)");
            }
        }
        catch(Exception e){Fail(e);changed=null;}
        inLoop=true;
        try{hook.Trampoline(damageInfo,buffer,method);}
        finally
        {
            inLoop=false;Interlocked.Increment(ref loops);
            if(changed!=null)foreach(var c in changed)
                try{if(c.unit.IsAlive&&Health(c.unit)==c.set)NativeEcs.WriteField<HealthComponent,float>(c.unit,"_health",c.real);}
                catch(Exception e){Fail(e);}
        }
    }
    static void Fail(Exception e){if(off)return;off=true;error=e;}

    // Main thread, now and then (Runtime.OnLateUpdate): logging stays off the game's hit path.
    internal static void Report()
    {
        while(lines.TryDequeue(out var l))MelonLogger.Msg(l);
        if(error!=null){MelonLogger.Error($"FREEDOM_ARROW_BUILDING_LEDGER_FAILED: off for this session (after {Interlocked.Read(ref loops)} building loops); building damage is vanilla again. "+error);error=null;}
    }
}
