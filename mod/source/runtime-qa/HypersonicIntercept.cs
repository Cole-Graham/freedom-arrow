using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Ballistics.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Runtime;
using MelonLoader;
using MelonLoader.NativeUtils;
using MelonLoader.Utils;
using UnityEngine;
using NVector=System.Numerics.Vector3;

namespace FreedomArrow;

// Lateralus 20 Dec 2026 (thread Lateralus2, "A"): SAMs stop firing at a Dark Eagle past a sharp range, far short of where they still
// engage regular ballistic missiles. Cause (docs/engine/missile-interception-range.md section 7): the fire check
// BattleSystemHelpers.IsKinematicallyAbleToInterceptTarget asks GetPredictedShootParametersToTarget where the round and the target meet,
// and that prediction moves the target in a straight line at its present velocity. A DF-17 or Dark Eagle flies at a constant ground speed
// along a stored height table and its path speed goes from about 420 at the top to about 1,170 in the dive, so the straight line is wrong.
// For guided rounds aimed at those two rounds this returns the meeting point on the stored path instead (HypersonicInterceptPolicy.Solve).
// Every other weapon and target keeps the game's result. The fire check itself is not changed: it still compares the returned time with
// the target's time to impact and the returned distance with the weapon's range.
// The spare time (DefaultSpare) is the one tuning number: it is added to the returned time, so the meeting must be that long before impact (0 = fire
// whenever the round can just get there; more = more careful; less than 0 = more eager). Dev builds read it from
// UserData/FreedomArrow/hypersonic-intercept.txt (one number) at each scene load.
// Native detour with an explicit pointer ABI, like InterceptLead (build 27471703: arguments in rcx, rdx, r8, r9d, the 8-byte
// ValueTuple<float,float> comes back in rax; the function and the fire check are instruction-identical to 1.2.2.1).
// GetPredictedShootParametersToTarget runs for every weapon-against-target time prediction (callers: the fire check and CalculateTimeToHit).
internal static unsafe class HypersonicIntercept
{
    const string Log="FREEDOM_ARROW_HYPERSONIC_INTERCEPT";
    const int Df17=2010351,DarkEagle=2020150;
    const float DefaultSpare=0f,MaxPathOffset=40f,LogEvery=0.25f;
    const int MaxLines=3000;
    // TrajectoryShellComponent and TrajectoryStruct field offsets, checked against the game's metadata at install.
    const int InitialPosition=0x0,InitialAzimuth=0xC,CurrentDistance=0x18,HorizontalSpeed=0x1C,Trajectory=0x28,DistanceDelta=0x0,PointHeights=0x8;
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate ulong PredictNative(IntPtr shooterPosition,IntPtr ammo,IntPtr target,int cycles,IntPtr method);
    static readonly PredictNative Callback=Thunk;
    static NativeHook<PredictNative> hook;
    static bool installed;
    static volatile bool off;
    static int mainThread,lines;
    static long calls,guided,changed,offThread,summaryCalls;
    static float spare=DefaultSpare,nextSummary;
    static string spareSource="default",pendingError;
    readonly record struct Round(bool Guided,int Id,string Name,HypersonicInterceptPolicy.Sam Sam);
    static readonly Dictionary<IntPtr,Round> rounds=new();
    static readonly Dictionary<ulong,int> targets=new();       // target entity -> its round ID, 0 = not a DF-17 or Dark Eagle path
    static readonly Dictionary<(ulong,int),float> lastLine=new();
    static readonly Dictionary<string,long> fallbacks=new();

    public static void Install()
    {
        InterceptLead.CheckGameHash();
        var info=(IntPtr)(typeof(BattleSystemHelpers).GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)
            .Single(f=>f.Name.StartsWith("NativeMethodInfoPtr_GetPredictedShootParametersToTarget_",StringComparison.Ordinal)).GetValue(null)
            ??throw new MissingMethodException("GetPredictedShootParametersToTarget metadata"));
        if(info==IntPtr.Zero||Marshal.ReadIntPtr(info)==IntPtr.Zero)throw new MissingMethodException("BattleSystemHelpers.GetPredictedShootParametersToTarget");
        RuntimeHelpers.RunClassConstructor(typeof(TrajectoryShellComponent).TypeHandle);
        var shell=Il2CppClassPointerStore<TrajectoryShellComponent>.NativeClassPtr;
        if(shell==IntPtr.Zero||!IL2CPP.il2cpp_class_is_valuetype(shell))throw new InvalidOperationException("TrajectoryShellComponent missing");
        Check(shell,"InitialPosition",InitialPosition);Check(shell,"InitialAzimuth",InitialAzimuth);Check(shell,"CurrentDistance",CurrentDistance);
        Check(shell,"HorizontalSpeed",HorizontalSpeed);
        var table=IL2CPP.il2cpp_class_from_type(IL2CPP.il2cpp_field_get_type(Check(shell,"Trajectory",Trajectory)));
        if(table==IntPtr.Zero||!IL2CPP.il2cpp_class_is_valuetype(table))throw new InvalidOperationException("TrajectoryStruct missing");
        Check(table,"DistanceDelta",DistanceDelta);Check(table,"PointHeights",PointHeights);
        uint align=0;int size=IL2CPP.il2cpp_class_value_size(shell,ref align);
        if(size<Trajectory+PointHeights+IntPtr.Size)throw new InvalidOperationException("TrajectoryShellComponent size "+size);
        mainThread=Environment.CurrentManagedThreadId;
        ReadSpare();
        hook=new NativeHook<PredictNative>(Marshal.ReadIntPtr(info),Marshal.GetFunctionPointerForDelegate(Callback));
        hook.Attach();installed=true;
        MelonLogger.Msg($"{Log} installed: native detour on BattleSystemHelpers.GetPredictedShootParametersToTarget (runs for every weapon-against-target "+
            $"time prediction; the result changes only for guided rounds aimed at DF-17 {Df17} or Dark Eagle {DarkEagle}, which get the meeting point on the "+
            $"missile's stored flight path). Spare time {spare:0.###} s ({spareSource}).");
    }
    // AttachRetry: a failed attach leaves nothing patched; drop the hook object.
    internal static void Undo(){try{if(hook?.IsHooked==true)hook.Detach();}catch{}hook=null;installed=false;}
    static IntPtr Check(IntPtr klass,string name,int offset)
    {
        var field=IL2CPP.il2cpp_class_get_field_from_name(klass,name);
        if(field==IntPtr.Zero||IL2CPP.il2cpp_field_get_offset(field)!=offset+2*IntPtr.Size)throw new InvalidOperationException("Ballistic path field mismatch: "+name);
        return field;
    }
    // Dev builds only: one number in UserData/FreedomArrow/hypersonic-intercept.txt replaces the default spare time.
    static void ReadSpare()
    {
        float value=DefaultSpare;string source="default";
        if(Runtime.DevBuild)
            try
            {
                string file=Path.Combine(MelonEnvironment.GameRootDirectory,"UserData","FreedomArrow","hypersonic-intercept.txt");
                if(File.Exists(file))
                {
                    string text=File.ReadAllText(file).Trim();
                    if(float.TryParse(text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float v)&&v>=-5f&&v<=10f)
                    {value=v;source="hypersonic-intercept.txt";}
                    else MelonLogger.Warning($"{Log} hypersonic-intercept.txt not used: \"{(text.Length>40?text[..40]:text)}\" is not one number from -5 to 10; spare time {DefaultSpare} s");
                }
            }
            catch(Exception e){MelonLogger.Warning($"{Log} hypersonic-intercept.txt not read: {e.Message}");}
        if(installed&&(value!=spare||source!=spareSource))MelonLogger.Msg($"{Log} spare time {value:0.###} s ({source}), was {spare:0.###} s ({spareSource})");
        spare=value;spareSource=source;
    }
    static void Fallback(string reason)=>fallbacks[reason]=fallbacks.GetValueOrDefault(reason)+1;

    static ulong Thunk(IntPtr shooterPosition,IntPtr ammoPointer,IntPtr targetPointer,int cycles,IntPtr method)
    {
        ulong game=hook.Trampoline(shooterPosition,ammoPointer,targetPointer,cycles,method);
        if(off||!Runtime.IsApplied)return game;
        if(Environment.CurrentManagedThreadId!=mainThread){Interlocked.Increment(ref offThread);return game;}
        try
        {
            calls++;
            if(shooterPosition==IntPtr.Zero||ammoPointer==IntPtr.Zero||targetPointer==IntPtr.Zero)return game;
            var ammo=*(IntPtr*)ammoPointer;if(ammo==IntPtr.Zero)return game;
            if(!rounds.TryGetValue(ammo,out var round))
            {
                var a=Il2CppObjectPool.Get<Ammunitions>(ammo);
                round=new((int)a.TrajectoryType!=10&&a.Acceleration>0&&a.MaxSpeed>0,a.Id,a.HUDName,
                    new(a.MuzzleVelocity,a.MaxSpeed,a.Acceleration,a.MainEngineIgnitionDelay));
                if(rounds.Count>=4096)rounds.Clear();
                rounds[ammo]=round;
            }
            if(!round.Guided)return game;
            guided++;
            var target=Unsafe.ReadUnaligned<Entity>((void*)targetPointer);
            ulong key=Unsafe.As<Entity,ulong>(ref target);
            if(!targets.TryGetValue(key,out int id))
            {
                id=0;
                if(target.IsAlive&&target.Has<TrajectoryShellComponent>()&&target.Has<WarheadComponent>()&&target.Has<TransformComponent>())
                {
                    int row=NativeEcs.Read<WarheadComponent>(target).AmmunitionInfo?.Id??0;
                    if(row is Df17 or DarkEagle)id=row;
                }
                if(targets.Count>=4096)targets.Clear();
                targets[key]=id;
            }
            if(id==0)return game;
            if(!target.IsAlive||!target.Has<TrajectoryShellComponent>()||!target.Has<TransformComponent>()){Fallback("target_gone");return game;}
            byte* shell=(byte*)NativeEcs.Pointer<TrajectoryShellComponent>(target);
            var path=new HypersonicInterceptPolicy.Path(Unsafe.ReadUnaligned<NVector>(shell+InitialPosition),Unsafe.ReadUnaligned<NVector>(shell+InitialAzimuth),
                Unsafe.ReadUnaligned<float>(shell+CurrentDistance),Unsafe.ReadUnaligned<float>(shell+HorizontalSpeed),Unsafe.ReadUnaligned<float>(shell+Trajectory+DistanceDelta));
            var array=Unsafe.ReadUnaligned<IntPtr>(shell+Trajectory+PointHeights);
            if(array==IntPtr.Zero||IL2CPP.il2cpp_array_length(array)!=HypersonicInterceptPolicy.Points){Fallback("path_table");return game;}
            var heights=new ReadOnlySpan<float>((byte*)array+4*IntPtr.Size,HypersonicInterceptPolicy.Points);
            var shooter=Unsafe.ReadUnaligned<NVector>((void*)shooterPosition);
            var centre=NativeEcs.Property<TransformComponent,Vector3>(target,"CenterPosition");
            // The stored path must pass through the missile's present position; if not, the path is not what this code takes it to be.
            var offset=new NVector(centre.x,centre.y,centre.z)-HypersonicInterceptPolicy.Position(path,heights,0);
            if(!(offset.Length()<=MaxPathOffset))
            {
                Fallback("path_offset");
                if(Due(key,round.Id))Say(key,round,id,$"the stored path does not pass the missile (off by {offset.Length():0}); game result kept");
                return game;
            }
            if(!HypersonicInterceptPolicy.Solve(path,heights,offset,shooter,round.Sam,out float time,out float dist,out bool reachable)){Fallback("no_solution");return game;}
            float gameTime=BitConverter.UInt32BitsToSingle((uint)game),gameDist=BitConverter.UInt32BitsToSingle((uint)(game>>32));
            float left=HypersonicInterceptPolicy.TimeLeft(path,HypersonicInterceptPolicy.Points),result=time+spare;
            changed++;
            if(Due(key,round.Id))
                Say(key,round,id,$"time left {left:0.00} s | game: meets in {gameTime:0.00} s at {gameDist:0} -> {(gameTime<=left?"in time":"TOO LATE")}"+
                    $" | stored path: {(reachable?"meets":"reaches the end point")} in {time:0.00} s at {dist:0}, spare {spare:0.##} s -> {(result<=left?"in time":"TOO LATE")}"+
                    $" | shooter to missile now {(new NVector(centre.x,centre.y,centre.z)-shooter).Length():0}, path offset {offset.Length():0.0}");
            return BitConverter.SingleToUInt32Bits(result)|((ulong)BitConverter.SingleToUInt32Bits(dist)<<32);
        }
        catch(Exception e){off=true;pendingError=e.ToString();return game;}
    }
    // Dev builds: one line per missile and round every LogEvery seconds, MaxLines per session. Release builds: the first 5 lines only.
    static bool Due(ulong key,int round)
    {
        if(lines>=(Runtime.DevBuild?MaxLines:5))return false;
        float now=Time.time;
        if(lastLine.TryGetValue((key,round),out float last)&&now>=last&&now-last<LogEvery)return false;
        if(lastLine.Count>=2048)lastLine.Clear();
        lastLine[(key,round)]=now;
        return true;
    }
    static void Say(ulong key,Round round,int id,string text)
    {
        MelonLogger.Msg($"{Log} t={Time.time:0.00} missile {key:X} ({(id==Df17?"DF-17":"Dark Eagle")}) round {round.Id} ({round.Name}): {text}");
        if(++lines==MaxLines)MelonLogger.Msg($"{Log} {MaxLines} lines logged, no more decision lines this session");
    }
    public static void SceneChanged()
    {
        if(!installed)return;
        rounds.Clear();targets.Clear();lastLine.Clear();
        ReadSpare();
    }
    public static void LateUpdate()
    {
        if(!installed)return;
        mainThread=Environment.CurrentManagedThreadId;
        if(pendingError!=null)
        {
            MelonLogger.Error($"{Log}_FAILED: off for this session, the game's own prediction is used. {pendingError}");pendingError=null;
        }
        if(Runtime.DevBuild&&calls!=summaryCalls&&(Time.time>=nextSummary||Time.time<nextSummary-30))
        {
            nextSummary=Time.time+30;summaryCalls=calls;
            MelonLogger.Msg($"{Log} summary: {calls} predictions seen, {guided} for guided rounds, {changed} changed (DF-17 or Dark Eagle target), "+
                $"{Interlocked.Read(ref offThread)} off the main thread (not handled), kept the game result: "+
                (fallbacks.Count==0?"never":string.Join(", ",fallbacks.Select(f=>f.Key+" "+f.Value)))+$"; spare time {spare:0.###} s ({spareSource}){(off?"; OFF":"")}");
        }
    }
}
