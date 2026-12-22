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
// The spare time is the tuning number: it is added to the returned time, so the meeting must be that long before impact (0 = fire
// whenever the round can just get there; more = more careful; less than 0 = more eager).
// Lateralus 20 Dec 2026 23:4x ("can you also add a seperate tunable value for the 1000 m/s hypersonics"): the 7 cruise-type hypersonic
// rounds (LrSamPreset.Eligible type 200: Kinzhal, ARRW, MAKO, YJ-12, YJ-21; top speed 1000) have no stored path, so they keep the game's
// straight-line prediction and get their own spare time added to its time. At 0 their result is not touched.
// Lateralus 21 Dec 2026 15:31 ("2850m missiles seem to have a sharp cutoff issue for regular ballistic missiles, this is probably true
// for the 2750m LR SAMs as well"): the regular ballistic rounds (TrajectoryType 300, top speed 800: ATACMS, PrSM, Iskander, Tochka, DF-15/21,
// Fire Dragon ...) fly the same stored height table, so they get the same stored-path prediction, with a third spare time of their own.
// Release builds use DefaultPathSpare, DefaultCruiseSpare and DefaultBallisticSpare (Lateralus names the release values). Dev builds read
// them from UserData/FreedomArrow/hypersonic-intercept.txt at each scene load (lines "1200 = seconds", "1000 = seconds" and
// "800 = seconds"; written with the defaults when it is missing, and a missing line is added).
// Native detour with an explicit pointer ABI, like InterceptLead (build 27471703: arguments in rcx, rdx, r8, r9d, the 8-byte
// ValueTuple<float,float> comes back in rax; the function and the fire check are instruction-identical to 1.2.2.1).
// GetPredictedShootParametersToTarget runs for every weapon-against-target time prediction (callers: the fire check and CalculateTimeToHit).
internal static unsafe class HypersonicIntercept
{
    const string Log="FREEDOM_ARROW_HYPERSONIC_INTERCEPT";
    const int Df17=2010351,DarkEagle=2020150;
    // Release values, Lateralus 21 Dec 2026 16:22 PST ("i want to use these values for release"). Also the defaults a dev build writes to a new file.
    const float DefaultPathSpare=0.1f,DefaultCruiseSpare=0.13f,DefaultBallisticSpare=0.1f;
    const float MaxPathOffset=40f,LogEvery=0.25f;
    const string FileName="hypersonic-intercept.txt";
    const int MaxLines=3000;
    // TrajectoryShellComponent and TrajectoryStruct field offsets, checked against the game's metadata at install.
    const int InitialPosition=0x0,InitialAzimuth=0xC,CurrentDistance=0x18,HorizontalSpeed=0x1C,Trajectory=0x28,DistanceDelta=0x0,PointHeights=0x8;
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate ulong PredictNative(IntPtr shooterPosition,IntPtr ammo,IntPtr target,int cycles,IntPtr method);
    static readonly PredictNative Callback=Thunk;
    static DirectHook<PredictNative> hook;   // not NativeHook: its process snapshot fails on Windows once the game is large (DirectHook.cs)
    static bool installed;
    static volatile bool off;
    static int mainThread,lines;
    static long calls,guided,changed,cruise,ballistic,offThread,summaryCalls;
    static float pathSpare=DefaultPathSpare,cruiseSpare=DefaultCruiseSpare,ballisticSpare=DefaultBallisticSpare,nextSummary;
    static string spareSource="defaults",pendingError;
    static string Spares=>$"spare time: DF-17 and Dark Eagle {pathSpare:0.###} s, 1000 m/s hypersonics {cruiseSpare:0.###} s, regular ballistic missiles {ballisticSpare:0.###} s ({spareSource})";
    // Path: on a stored path (Hypersonic: DF-17 or Dark Eagle; else a regular ballistic round). Not Path: a cruise-type hypersonic round. Id 0: none.
    readonly record struct Missile(int Id,string Name,bool Path,bool Hypersonic);
    readonly record struct Round(bool Guided,int Id,string Name,HypersonicInterceptPolicy.Sam Sam);
    static readonly Dictionary<IntPtr,Round> rounds=new();
    static readonly Dictionary<ulong,Missile> targets=new();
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
        hook=new DirectHook<PredictNative>(Marshal.ReadIntPtr(info),Marshal.GetFunctionPointerForDelegate(Callback));
        hook.Attach();installed=true;
        MelonLogger.Msg($"{Log} installed ({hook.How}): native detour on BattleSystemHelpers.GetPredictedShootParametersToTarget (runs for every weapon-against-target "+
            $"time prediction; the result changes only for guided rounds aimed at a ballistic missile on a stored path (DF-17 {Df17}, Dark Eagle {DarkEagle} and the regular ballistic rounds), which get the meeting point on the "+
            $"missile's stored flight path, and for guided rounds aimed at the 1000 m/s cruise-type hypersonic rounds, whose time gets their spare time). {Spares}.");
    }
    // AttachRetry: a failed attach leaves nothing patched; drop the hook object.
    internal static void Undo(){try{if(hook?.IsHooked==true)hook.Detach();}catch{}hook=null;installed=false;}
    static IntPtr Check(IntPtr klass,string name,int offset)
    {
        var field=IL2CPP.il2cpp_class_get_field_from_name(klass,name);
        if(field==IntPtr.Zero||IL2CPP.il2cpp_field_get_offset(field)!=offset+2*IntPtr.Size)throw new InvalidOperationException("Ballistic path field mismatch: "+name);
        return field;
    }
    // Dev builds only: UserData/FreedomArrow/hypersonic-intercept.txt replaces the default spare times.
    static readonly (string Key,string Text)[] Keys={("1200","DF-17 and Dark Eagle"),("1000","Kinzhal, ARRW, MAKO, YJ-12, YJ-21"),
        ("800","regular ballistic missiles: ATACMS, PrSM, Iskander, Tochka, DF-15, DF-21, Fire Dragon and others")};
    static void ReadSpare()
    {
        var value=new Dictionary<string,float>{["1200"]=DefaultPathSpare,["1000"]=DefaultCruiseSpare,["800"]=DefaultBallisticSpare};
        string source="defaults";
        if(Runtime.DevBuild)
            try
            {
                string file=Path.Combine(MelonEnvironment.GameRootDirectory,"UserData","FreedomArrow",FileName);
                if(!File.Exists(file))
                    File.WriteAllText(file,"# Freedom Arrow dev builds: SAM fire check against ballistic and hypersonic missiles. Read at each match load.\n"+
                        "# Spare time in seconds: the intercept must happen this long before the missile lands.\n"+
                        "# 0 = fire whenever the SAM can just reach it, more = more careful, below 0 = more eager. From -5 to 10.\n"+
                        string.Concat(Keys.Select(k=>$"# {k.Key} = {k.Text}.\n")));
                var seen=new HashSet<string>();
                foreach(string raw in File.ReadAllLines(file))
                {
                    string line=raw.Trim();if(line.Length==0||line[0]=='#')continue;
                    string[] part=line.Split('=');string key=part.Length==2?part[0].Trim():"";
                    if(value.ContainsKey(key)&&float.TryParse(part[1].Trim(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float v)&&v>=-5f&&v<=10f)
                    {value[key]=v;seen.Add(key);source=FileName;}
                    else MelonLogger.Warning($"{Log} {FileName}: line not used: \"{(line.Length>40?line[..40]:line)}\" (wanted \"1200 = seconds\", \"1000 = seconds\" or \"800 = seconds\", from -5 to 10)");
                }
                var missing=Keys.Where(k=>!seen.Contains(k.Key)).ToArray();
                if(missing.Length>0)
                    File.AppendAllText(file,string.Concat(missing.Select(k=>FormattableString.Invariant($"{k.Key} = {value[k.Key]}\n"))));
            }
            catch(Exception e){MelonLogger.Warning($"{Log} {FileName} not read: {e.Message}");}
        bool differs=value["1200"]!=pathSpare||value["1000"]!=cruiseSpare||value["800"]!=ballisticSpare||source!=spareSource;
        pathSpare=value["1200"];cruiseSpare=value["1000"];ballisticSpare=value["800"];spareSource=source;
        if(installed&&differs)MelonLogger.Msg($"{Log} {Spares}");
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
            if(!targets.TryGetValue(key,out var missile))
            {
                missile=default;
                if(target.IsAlive&&target.Has<WarheadComponent>()&&target.Has<TransformComponent>())
                {
                    var row=NativeEcs.Read<WarheadComponent>(target).AmmunitionInfo;
                    int type=row==null?0:(int)row.TrajectoryType;
                    if(type==300&&target.Has<TrajectoryShellComponent>())missile=new(row.Id,row.HUDName,true,row.Id is Df17 or DarkEagle);
                    else if(type==200&&LrSamPreset.Eligible(row.Id,200))missile=new(row.Id,row.HUDName,false,true);
                }
                if(targets.Count>=4096)targets.Clear();
                targets[key]=missile;
            }
            if(missile.Id==0)return game;
            float gameTime=BitConverter.UInt32BitsToSingle((uint)game),gameDist=BitConverter.UInt32BitsToSingle((uint)(game>>32));
            if(!missile.Path)
            {
                // No stored path: the game's straight-line prediction stays, its time gets the spare time of these rounds.
                if(!target.IsAlive){Fallback("target_gone");return game;}
                cruise++;
                float later=gameTime+cruiseSpare;
                if(Due(key,round.Id))
                {
                    float remains=BattleSystemHelpers.GetProjectileTimeToTarget(target);
                    Say(key,round,missile,$"time left {remains:0.00} s | game: meets in {gameTime:0.00} s at {gameDist:0} -> {(gameTime<=remains?"in time":"TOO LATE")}"+
                        $" | spare {cruiseSpare:0.##} s -> {(later<=remains?"in time":"TOO LATE")}");
                }
                if(cruiseSpare==0f||!float.IsFinite(later))return game;
                return BitConverter.SingleToUInt32Bits(later)|(game&0xFFFFFFFF00000000UL);
            }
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
                if(Due(key,round.Id))Say(key,round,missile,$"the stored path does not pass the missile (off by {offset.Length():0}); game result kept");
                return game;
            }
            if(!HypersonicInterceptPolicy.Solve(path,heights,offset,shooter,round.Sam,out float time,out float dist,out bool reachable)){Fallback("no_solution");return game;}
            float pathSpareNow=missile.Hypersonic?pathSpare:ballisticSpare;
            float left=HypersonicInterceptPolicy.TimeLeft(path,HypersonicInterceptPolicy.Points),result=time+pathSpareNow;
            if(missile.Hypersonic)changed++;else ballistic++;
            if(Due(key,round.Id))
                Say(key,round,missile,$"time left {left:0.00} s | game: meets in {gameTime:0.00} s at {gameDist:0} -> {(gameTime<=left?"in time":"TOO LATE")}"+
                    $" | stored path: {(reachable?"meets":"reaches the end point")} in {time:0.00} s at {dist:0}, spare {pathSpareNow:0.##} s -> {(result<=left?"in time":"TOO LATE")}"+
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
    static void Say(ulong key,Round round,Missile missile,string text)
    {
        MelonLogger.Msg($"{Log} t={Time.time:0.00} missile {key:X} ({missile.Id} {missile.Name}) round {round.Id} ({round.Name}): {text}");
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
            MelonLogger.Msg($"{Log} summary: {calls} predictions seen, {guided} for guided rounds, {changed} on a stored path (DF-17 or Dark Eagle target), {ballistic} on a stored path (regular ballistic), {cruise} at a 1000 m/s hypersonic, "+
                $"{Interlocked.Read(ref offThread)} off the main thread (not handled), kept the game result: "+
                (fallbacks.Count==0?"never":string.Join(", ",fallbacks.Select(f=>f.Key+" "+f.Value)))+$"; {Spares}{(off?"; OFF":"")}");
        }
    }
}
