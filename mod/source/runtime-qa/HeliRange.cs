using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
namespace FreedomArrow;
// Helicopter range and optics (Lateralus 21 Nov 2026; Lateralus 0.9 Changelog, "Helicopter range" tab). Driven by helicopter-range.json.
// Range: BattleSystemHelpers.GetAmmoShootingDistance gives a helicopter at Low altitude the ammo's LowAltRange (GroundRange if 0) x the shooter's
// radar LowAltWeaponRangeModifier when the radar is on. This postfix uses the helicopter range of the ammo (if listed) and the radar row's
// helicopter range multiplier instead. Optics: FogOfWarUnit.CreateFilterTaskForTarget receives the vision range of every observer-target check;
// for a helicopter target seen by a unit with radar on, the range is scaled by helicopter optics multiplier / LowAltOpticsModifier.
// Radar rows are found by the values the game copies into RadarAbilityComponent (switched on = byte 0x0, multipliers 0xC-0x18, cooldown 0x1C,
// static 0x20). Calls and time spent are logged every perfLogSeconds (test builds: performance check).
static class HeliRange
{
    const int MaxLog=12;
    internal static readonly Dictionary<int,float> ammoRange=new();
    // Per-weapon radar use (Lateralus 24 Nov 2026 22:2x, thread 1568104480459722894): rounds in radarExempt get no radar range bonus (IR missiles
    // except the AIM-9, and the Fletcher); radarAmmo = rounds that use the radar and can engage air targets (card trait icon). helicopter-range.json.
    internal static readonly HashSet<int> radarExempt=new(),radarAmmo=new(),radarWeapons=new();
    static long exemptChanged;
    internal static readonly Dictionary<(float,float,float,float,float,bool),(float range,float optics)> radar=new();
    // Radar icon label per radar group (SA SHORAD / IR SHORAD / LR SAM; Lateralus 24 Nov 2026), from helicopter-range.json "label"/"labelZh".
    internal static readonly Dictionary<(float,float,float,float,float,bool),(string en,string zh,string title,string titleZh)> radarLabel=new();
    // Helicopter optics per sensor, matched by the observer's ground/low/high optics (FogOfWarComponent.DistanceGround/LowAlt/HighAlt).
    internal static readonly Dictionary<(float,float,float),float> sensorOptics=new();
    internal static readonly HashSet<int> heliUnits=new();
    static readonly ConcurrentDictionary<ulong,bool> fogUnits=new();
    static readonly ConcurrentDictionary<ulong,bool> heliTargets=new();
    static readonly ConcurrentDictionary<ulong,bool> radarUnits=new();
    static IntPtr hasHeli,hasRadar,getRadar,getRadarCode,getAlt,getAltCode,hasFog,getFog,getFogCode;
    static bool rangeBroken,opticsBroken;public static bool Off=>opticsBroken;
    static long sensorHits,sensorMisses,rangeCalls,rangeChanged,rangeTicks,opticsCalls,opticsChanged,opticsTicks,lastLog;
    static int logged,unknown;
    static long logEvery;
    public static unsafe void Install(HarmonyLib.Harmony harmony,string root)
    {
        var path=Path.Combine(root,"helicopter-range.json");
        if(!File.Exists(path)){MelonLogger.Msg("FREEDOM_ARROW_HELI_RANGE not installed: no helicopter-range.json");return;}
        var j=JsonNode.Parse(File.ReadAllText(path));
        foreach(var (k,v) in j["ammo"].AsObject())ammoRange[int.Parse(k)]=v.GetValue<float>();
        foreach(var r in j["radar"].AsArray())
        {
            var key=(r["lowAltOptics"].GetValue<float>(),r["highAltOptics"].GetValue<float>(),r["lowAltRange"].GetValue<float>(),r["highAltRange"].GetValue<float>(),
                     r["switchCooldown"].GetValue<float>(),r["static"].GetValue<bool>());
            radar[key]=(r["helicopterRangeMultiplier"].GetValue<float>(),r["helicopterOpticsMultiplier"].GetValue<float>());
            var label=r["label"]?.GetValue<string>();
            if(!string.IsNullOrEmpty(label))radarLabel[key]=(label,r["labelZh"]?.GetValue<string>()??label,r["title"]?.GetValue<string>(),r["titleZh"]?.GetValue<string>());
        }
        foreach(var r in j["sensors"]?.AsArray()??new JsonArray())
            sensorOptics[(r["ground"].GetValue<float>(),r["low"].GetValue<float>(),r["high"].GetValue<float>())]=r["helicopterOptics"].GetValue<float>();
        foreach(var u in j["heliUnits"]?.AsArray()??new JsonArray())heliUnits.Add(u.GetValue<int>());
        foreach(var x in j["radarExempt"]?.AsArray()??new JsonArray())radarExempt.Add(x.GetValue<int>());
        foreach(var x in j["radarAmmo"]?.AsArray()??new JsonArray())radarAmmo.Add(x.GetValue<int>());
        foreach(var x in j["radarWeapons"]?.AsArray()??new JsonArray())radarWeapons.Add(x.GetValue<int>());
        logEvery=Stopwatch.Frequency*(long)(j["perfLogSeconds"]?.GetValue<int>()??60);
        hasHeli=SpottingCap.Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1",typeof(UnitHelicopterFlag));
        hasRadar=SpottingCap.Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1",typeof(RadarAbilityComponent));
        getRadar=SpottingCap.Store("MethodInfoStoreGeneric_Get_Public_byref_T_0`1",typeof(RadarAbilityComponent));
        getAlt=SpottingCap.Store("MethodInfoStoreGeneric_Get_Public_byref_T_0`1",typeof(AltitudeComponent));
        hasFog=SpottingCap.Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1",typeof(FogOfWarComponent));
        getFog=SpottingCap.Store("MethodInfoStoreGeneric_Get_Public_byref_T_0`1",typeof(FogOfWarComponent));
        getRadarCode=*(IntPtr*)getRadar;getAltCode=*(IntPtr*)getAlt;getFogCode=*(IntPtr*)getFog;
        if(getRadarCode==IntPtr.Zero||getAltCode==IntPtr.Zero)throw new InvalidOperationException("Entity.Get<RadarAbilityComponent/AltitudeComponent> has no code");
        harmony.Patch(AccessTools.Method(typeof(BattleSystemHelpers),"GetAmmoShootingDistance"),postfix:new HarmonyMethod(typeof(HeliRange),nameof(RangeAfter)));
        harmony.Patch(AccessTools.Method(typeof(FogOfWarUnit),"CreateFilterTaskForTarget"),prefix:new HarmonyMethod(typeof(HeliRange),nameof(OpticsBefore)));
        lastLog=Stopwatch.GetTimestamp();
        MelonLogger.Msg($"FREEDOM_ARROW_HELI_RANGE installed: {ammoRange.Count} ammo helicopter ranges, {sensorOptics.Count} sensor groups, {heliUnits.Count} units with helicopter weapons, {radar.Count} radar groups: "+
            string.Join("; ",radar.Select(p=>$"low optics {p.Key.Item1:g}/range {p.Key.Item3:g} -> heli range x{p.Value.range:g}, heli optics x{p.Value.optics:g}")));
    }
    static ulong Key(Entity e)=>System.Runtime.CompilerServices.Unsafe.As<Entity,ulong>(ref e);
    static bool IsHeli(Entity e)
    {
        ulong k=Key(e);
        if(heliTargets.TryGetValue(k,out bool h))return h;
        h=SpottingCap.Has(hasHeli,e);if(heliTargets.Count>20000)heliTargets.Clear();heliTargets[k]=h;return h;
    }
    // The unit's radar when it is switched on; null otherwise.
    internal static unsafe byte* ActiveRadar(Entity e){byte* c=Radar(e);return c!=null&&c[0]!=0?c:null;}
    // The unit's radar, on or off; null = no radar. Units never gain or lose the radar component, so that test is cached.
    internal static unsafe byte* Radar(Entity e)
    {
        ulong k=Key(e);
        if(!radarUnits.TryGetValue(k,out bool has)){has=SpottingCap.Has(hasRadar,e);if(radarUnits.Count>20000)radarUnits.Clear();radarUnits[k]=has;}
        if(!has)return null;
        return (byte*)((delegate* unmanaged<Entity*,IntPtr,IntPtr>)getRadarCode)(&e,getRadar);
    }
    internal static unsafe bool Lookup(byte* c,out (float range,float optics) m)
    {
        var k=(*(float*)(c+0xC),*(float*)(c+0x10),*(float*)(c+0x14),*(float*)(c+0x18),*(float*)(c+0x1C),c[0x20]!=0);
        if(radar.TryGetValue(k,out m))return true;
        if(Interlocked.Increment(ref unknown)<=MaxLog)MelonLogger.Warning($"FREEDOM_ARROW_HELI_RANGE no radar entry for {k}; low-altitude values kept");
        return false;
    }
    // GetAmmoShootingDistance (1.2.2.1, 0x7D6330; docs/engine/missile-interception-range.md) returns, with the radar on and m = its low (0x14) or
    // high (0x18) weapon range modifier: aircraft R x m; missiles with no override 1.0 x R x m x m; a fixed override v >= 100: v x m (R = the
    // round's Low/High range, Ground if 0). For a radar-exempt round the matching value is replaced by the one without radar (R or v). Ground
    // targets and a switched-off radar are not touched. Helicopters (always Low) get their helicopter range x 1 instead of x the radar row.
    static readonly float[] cand=new float[12],plain=new float[12];
    static unsafe bool Exempt(Entity shooter,Entity target,Ammunitions a,ref float r)
    {
        byte* c=ActiveRadar(shooter);if(c==null)return false;
        float mL=*(float*)(c+0x14),mH=*(float*)(c+0x18),g=a.GroundRange,rl=a.LowAltRange>0?a.LowAltRange:g,rh=a.HighAltRange>0?a.HighAltRange:g;
        float before=r;
        if(IsHeli(target)&&*((byte*)((delegate* unmanaged<Entity*,IntPtr,IntPtr>)getAltCode)(&target,getAlt)+0x18)==1)
            r=ammoRange.TryGetValue(a.Id,out float h)?h:rl;
        else
        {
            int n=0;
            void Add(float v,float m,float p){cand[n]=v*m;plain[n]=p;n++;}
            lock(cand)
            {
                Add(rl,mL,rl);Add(rl,mL*mL,rl);Add(rh,mH,rh);Add(rh,mH*mH,rh);
                float sead=a.SeadProjectileRangeOverride,non=a.NonSeadProjectileRangeOverride;
                if(sead>=100){Add(sead,mL,sead);Add(sead,mH,sead);}
                if(non>=100){Add(non,mL,non);Add(non,mH,non);}
                int best=-1;float d=float.MaxValue;
                for(int i=0;i<n;i++){float e=Math.Abs(r-cand[i]);if(e<d){d=e;best=i;}}
                if(best<0||d>0.01f*Math.Max(1f,Math.Abs(r)))return true;   // no radar term recognised (ground target): keep the game's value
                r=plain[best];
            }
        }
        if(r!=before)
        {
            Interlocked.Increment(ref exemptChanged);
            if(Interlocked.Increment(ref logged)<=MaxLog)MelonLogger.Msg($"FREEDOM_ARROW_RADAR_EXEMPT {a.Name}: {before:0.#} -> {r:0.#} (no radar bonus; radar low x{mL:g} high x{mH:g})");
        }
        return true;
    }
    public static unsafe void RangeAfter(Entity __0,Entity __1,Ammunitions __2,ref float __result)
    {
        if(rangeBroken||!Runtime.IsApplied)return;
        long t0=Stopwatch.GetTimestamp();
        try
        {
            Interlocked.Increment(ref rangeCalls);
            try{if(TargetRestrict.Block(__0,__1,ref __result))return;}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_TARGET_RESTRICT_FAILED (range): "+e.Message);}   // AIR DEFENCE TARGETS panel (Lateralus 8 Dec)
            if(__2==null)return;
            if(radarExempt.Contains(__2.Id)&&Exempt(__0,__1,__2,ref __result))return;
            if(LowAltSwitch.Cap(__0,__1,__2,ref __result))return;   // LOW ALT row of the same panel (Lateralus 28 Dec)
            if(!IsHeli(__1))return;
            if(*((byte*)((delegate* unmanaged<Entity*,IntPtr,IntPtr>)getAltCode)(&__1,getAlt)+0x18)!=1)return;   // GlobalAltitudeLevel Low
            bool listed=ammoRange.TryGetValue(__2.Id,out float heli);
            float mod=1;bool changedMod=false;
            byte* c=ActiveRadar(__0);
            if(c!=null){float low=*(float*)(c+0x14);mod=low;if(Lookup(c,out var m)&&m.range!=low){mod=m.range;changedMod=true;}}
            if(!listed&&!changedMod)return;
            float baseRange=listed?heli:(__2.LowAltRange>0?__2.LowAltRange:__2.GroundRange);
            float before=__result;__result=baseRange*mod;
            Interlocked.Increment(ref rangeChanged);
            if(Interlocked.Increment(ref logged)<=MaxLog)MelonLogger.Msg($"FREEDOM_ARROW_HELI_RANGE range {__2.Name} vs helicopter: {before:0.#} -> {__result:0.#} (radar x{mod:g})");
        }
        catch(Exception e){rangeBroken=true;MelonLogger.Error("FREEDOM_ARROW_HELI_RANGE_FAILED: range part off for this session. "+e.Message);}
        finally{Interlocked.Add(ref rangeTicks,Stopwatch.GetTimestamp()-t0);Report();}
    }
    public static unsafe void OpticsBefore(FogOfWarUnit __instance,Entity __0,ref float __3)
    {
        if(opticsBroken||!Runtime.IsApplied||SightWatch.Native(__instance))return;
        long t0=Stopwatch.GetTimestamp();float asked=__3;
        try
        {
            Interlocked.Increment(ref opticsCalls);
            if(!IsHeli(__0))return;
            var obs=__instance.UnitEntity;float ratio=1;
            // Helicopter optics of the observer's sensor, matched by its ground/low/high optics.
            ulong ok=Key(obs);
            if(!fogUnits.TryGetValue(ok,out bool fog)){fog=SpottingCap.Has(hasFog,obs);if(fogUnits.Count>20000)fogUnits.Clear();fogUnits[ok]=fog;}
            if(fog)
            {
                float* d=(float*)((delegate* unmanaged<Entity*,IntPtr,IntPtr>)getFogCode)(&obs,getFog);
                if(sensorOptics.TryGetValue((d[0],d[1],d[2]),out float heliOptics)){Interlocked.Increment(ref sensorHits);if(d[1]>0&&heliOptics!=d[1])ratio*=heliOptics/d[1];}
                else if(Interlocked.Increment(ref sensorMisses)<=MaxLog)MelonLogger.Warning($"FREEDOM_ARROW_HELI_RANGE no sensor entry for optics {d[0]:g}/{d[1]:g}/{d[2]:g}; low-altitude optics kept");
            }
            // Helicopter optics multiplier of the observer's radar while it is on.
            byte* c=ActiveRadar(obs);
            if(c!=null){float low=*(float*)(c+0xC);if(low>0&&Lookup(c,out var m)&&m.optics!=low)ratio*=m.optics/low;}
            if(ratio==1)return;
            float before=__3;__3*=ratio;
            Interlocked.Increment(ref opticsChanged);
            if(Interlocked.Increment(ref logged)<=MaxLog)MelonLogger.Msg($"FREEDOM_ARROW_HELI_RANGE optics vs helicopter: {before:0.#} -> {__3:0.#} (x{ratio:0.###})");
        }
        catch(Exception e){opticsBroken=true;MelonLogger.Error("FREEDOM_ARROW_HELI_RANGE_FAILED: optics part off for this session. "+e.Message);}
        finally{SightProbe.Range(__instance,false,asked,__3);Interlocked.Add(ref opticsTicks,Stopwatch.GetTimestamp()-t0);Report();}
    }
    static void Report()
    {
        long now=Stopwatch.GetTimestamp(),last=Interlocked.Read(ref lastLog);
        if(now-last<logEvery||Interlocked.CompareExchange(ref lastLog,now,last)!=last)return;
        double s=(double)(now-last)/Stopwatch.Frequency,us=1e6/Stopwatch.Frequency;
        long rc=Interlocked.Exchange(ref rangeCalls,0),rt=Interlocked.Exchange(ref rangeTicks,0),rx=Interlocked.Exchange(ref rangeChanged,0);
        long oc=Interlocked.Exchange(ref opticsCalls,0),ot=Interlocked.Exchange(ref opticsTicks,0),ox=Interlocked.Exchange(ref opticsChanged,0);
        MelonLogger.Msg($"FREEDOM_ARROW_HELI_PERF {s:0}s: range {rc/s:0}/s, {(rc>0?rt*us/rc:0):0.00} us/call, {rt*us/s/1000:0.000} ms/s, changed {rx}, radar-exempt {Interlocked.Exchange(ref exemptChanged,0)}; "+
                        $"optics {oc/s:0}/s, {(oc>0?ot*us/oc:0):0.00} us/call, {ot*us/s/1000:0.000} ms/s, changed {ox}; sensor matched {Interlocked.Read(ref sensorHits)}, unmatched {Interlocked.Read(ref sensorMisses)}");
    }
}
