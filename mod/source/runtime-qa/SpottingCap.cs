using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.InfoCard;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
namespace FreedomArrow;
// Spotting cap: an observer never sees a ground target beyond the vanilla ground optics of its sensor tier.
// Both native vision paths pass their range result to CreateFilterTaskForTarget as maxDistance, so the cap is set there.
// The native air path (planes, helicopters and missiles) also ends there; Lateralus, 8 November 2026: planes and missiles
// are not capped; 9 November 2026: helicopters are not capped either, so every air target is seen at native
// low/high-altitude optics. Unit cards show real optics in metres (Proposal W, 28 Nov 2026: the ground value is no longer shown capped).
static class SpottingCap
{
    const int MaxLog=15;
    static readonly Dictionary<float,float> capTable=new();
    // Ground tier names on the unit card (optics-names.json, Lateralus 28 Nov 2026): (lowest optics, name, colour), ascending. Empty = metres.
    static (float min,string name,string color)[] groundNames=Array.Empty<(float,string,string)>();
    // The ground cap of an optics value (raw), for LosToolCap. Read-only after Install, so safe from the LoS tool's worker thread.
    internal static bool GroundCap(float optics,out float cap)=>capTable.TryGetValue(optics,out cap)&&cap>0;
    static readonly ConcurrentDictionary<(IntPtr,int),float> observerCaps=new();
    // 0.9.0-dev.13: whether a target is an aircraft, helicopter or fuse never changes, so it is looked up once per entity (3 native lookups
    // each time before); the observer cap is read without allocating a lambda per call.
    static readonly ConcurrentDictionary<ulong,bool> airTargets=new();
    static IntPtr hasFog,getFog,getFogCode,hasAircraft,hasHeli,hasFuse;
    static bool capBroken,cardBroken;public static bool Off=>capBroken;public static void Forget(){observerCaps.Clear();airTargets.Clear();}
    static long calls,capped,airSkipped;
    static int unknownLogged,cardLogged;
    internal static IntPtr Store(string name,Type component)
    {
        var type=typeof(Entity).GetNestedType(name,BindingFlags.NonPublic|BindingFlags.Public)?.MakeGenericType(component)??throw new MissingMemberException("Entity."+name);
        RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        var pointer=(IntPtr)(type.GetField("Pointer",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)??throw new MissingFieldException(name+".Pointer")).GetValue(null);
        return pointer!=IntPtr.Zero?pointer:throw new InvalidOperationException("Entity."+name+" is not compiled for "+component.Name);
    }
    public static unsafe void Install(HarmonyLib.Harmony harmony,string root)
    {
        var caps=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"spotting-caps.json")))["OpticsGroundCaps"].AsObject();
        foreach(var (k,v) in caps)capTable[float.Parse(k,System.Globalization.CultureInfo.InvariantCulture)]=v.GetValue<float>();
        if(capTable.Count==0)throw new InvalidDataException("spotting-caps.json is empty");
        var namesFile=Path.Combine(root,"optics-names.json");
        if(File.Exists(namesFile))
        {
            var cfg=JsonNode.Parse(File.ReadAllText(namesFile));var colors=cfg["Colors"].AsObject();
            groundNames=cfg["Ground"].AsArray().Select(t=>(t[0].GetValue<float>(),t[1].GetValue<string>(),colors[t[2].GetValue<string>()].GetValue<string>())).ToArray();
            if(groundNames.Length==0||groundNames[0].min!=0||groundNames.Zip(groundNames.Skip(1)).Any(p=>p.Second.min<=p.First.min))
                throw new InvalidDataException("optics-names.json: Ground must start at 0 and rise");
        }
        hasFog=Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1",typeof(FogOfWarComponent));
        getFog=Store("MethodInfoStoreGeneric_Get_Public_byref_T_0`1",typeof(FogOfWarComponent));
        getFogCode=*(IntPtr*)getFog;
        hasAircraft=Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1",typeof(UnitAircraftComponent));
        hasHeli=Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1",typeof(UnitHelicopterFlag));
        hasFuse=Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1",typeof(FuseComponent));
        if(getFogCode==IntPtr.Zero)throw new InvalidOperationException("Entity.Get<FogOfWarComponent> has no code");
        harmony.Patch(AccessTools.Method(typeof(FogOfWarUnit),"CreateFilterTaskForTarget"),prefix:new HarmonyMethod(typeof(SpottingCap),nameof(CapBefore)));
        try { harmony.Patch(AccessTools.Method(typeof(UnitInfoCard),"SetUnitStatistic"),postfix:new HarmonyMethod(typeof(SpottingCap),nameof(CardAfter))); }
        catch(Exception e) { MelonLogger.Error("FREEDOM_ARROW_OPTICS_CARD_FAILED: card optics hook not installed. "+e.Message); }
        MelonLogger.Msg("FREEDOM_ARROW_SPOTTING_CAP installed "+string.Join(", ",capTable.OrderBy(p=>p.Key).Select(p=>$"{p.Key:g}->{p.Value:g}"))+" (raw; displayed m = raw x 2); spotted-range diagnostics on (spot_range lines, at most "+SpotMax+")");
    }
    internal static unsafe bool Has(IntPtr store,Entity entity)
    {
        IntPtr error=IntPtr.Zero;
        IntPtr has=Il2CppInterop.Runtime.IL2CPP.il2cpp_runtime_invoke(store,(IntPtr)(&entity),null,ref error);
        Il2CppInterop.Runtime.Il2CppException.RaiseExceptionIfNecessary(error);
        return has!=IntPtr.Zero&&*(bool*)Il2CppInterop.Runtime.IL2CPP.il2cpp_object_unbox(has);
    }
    // Air targets as the native air branch sees them (FogOfWarUnit.CalculateVisionRangeForTarget): helicopter, aircraft or fuse.
    static bool IsAir(Entity target)=>Has(hasHeli,target)||Has(hasAircraft,target)||Has(hasFuse,target);
    static unsafe float ObserverCap(Entity observer)
    {
        if(!Has(hasFog,observer))return 0;
        float ground=*(float*)((delegate* unmanaged<Entity*,IntPtr,IntPtr>)getFogCode)(&observer,getFog);
        if(capTable.TryGetValue(ground,out float cap))return cap;
        if(Interlocked.Increment(ref unknownLogged)<=MaxLog)MelonLogger.Warning($"FREEDOM_ARROW_SPOTTING_CAP no cap for ground optics {ground:g}; this observer is not capped");
        return 0;
    }
    // Spotted-range diagnostics (Lateralus 12 Dec 2026, thread Lateralus: "ok add the logging"). His test: a stealth-1 unit in a hedgerow,
    // spotted at 917 m by Good optics, stayed visible out to the 2,150 m cap, where the native formula gives about 1,560 m (quiet 1.7) or
    // 2,020 m (2.2). For every spotted ground target this writes, at most once per 2 s per observer/target pair, the range the game
    // computed for it (maxDistance, before the cap), the cap, the target's stealth/flash/spotted penalty and the eye-to-eye distance
    // (diagnostics file, kind spot_range). If vision holds while distance > the applied range, a separate keep-visible path is the cause.
    // At most SpotMax lines per session; an error turns only this logging off, not the cap.
    const int SpotMax=1500;const long SpotEveryMs=2000;
    static readonly ConcurrentDictionary<(ulong,ulong),long> spotNext=new();
    static int spotLines;static volatile bool spotBroken;
    static unsafe void SpotLog(Entity observer,Entity target,UnityEngine.Vector3 eye,UnityEngine.Vector3 targetEye,float maxDistance,float cap)
    {
        if(spotBroken||spotLines>=SpotMax)return;
        try
        {
            if(!Has(hasFog,target))return;
            float* t=(float*)((delegate* unmanaged<Entity*,IntPtr,IntPtr>)getFogCode)(&target,getFog);
            if(t==null||t[5]<=1.0001f)return;   // only spotted targets (SpottedPenalty 0x14 > 1)
            ulong ok=Unsafe.As<Entity,ulong>(ref observer),tk=Unsafe.As<Entity,ulong>(ref target);
            long now=Environment.TickCount64;
            if(spotNext.TryGetValue((ok,tk),out long due)&&now<due)return;
            if(spotNext.Count>50000)spotNext.Clear();
            spotNext[(ok,tk)]=now+SpotEveryMs;
            if(!airTargets.TryGetValue(tk,out bool air)){air=IsAir(target);airTargets[tk]=air;}
            if(air)return;
            float* o=(float*)((delegate* unmanaged<Entity*,IntPtr,IntPtr>)getFogCode)(&observer,getFog);
            float dx=eye.x-targetEye.x,dy=eye.y-targetEye.y,dz=eye.z-targetEye.z,dist=MathF.Sqrt(dx*dx+dy*dy+dz*dz);
            int n=Interlocked.Increment(ref spotLines);if(n>SpotMax)return;
            float applied=cap>0?Math.Min(maxDistance,cap):maxDistance;
            DiagnosticLog.Write("spot_range",new{observer=ok.ToString("X16"),target=tk.ToString("X16"),opticsGround=o==null?-1f:o[0],
                antiVisible=t[3],flash=t[4],spotted=t[5],maxDistance,cap,applied,distance=dist,beyond=dist>applied});
            if(n<=3)MelonLogger.Msg($"FREEDOM_ARROW_SPOT_RANGE {n}: spotted target, game range {maxDistance:0.#} raw, cap {cap:0.#}, distance {dist:0.#}, spotted penalty {t[5]:0.##}, flash {t[4]:0.##}");
            if(n==SpotMax)MelonLogger.Msg($"FREEDOM_ARROW_SPOT_RANGE: {SpotMax} lines written, off for this session");
        }
        catch(Exception e)
        {
            spotBroken=true;
            MelonLogger.Error("FREEDOM_ARROW_SPOT_RANGE_FAILED: spotted-range logging off for this session (the spotting cap stays on). "+e.Message);
        }
    }
    public static void CapBefore(FogOfWarUnit __instance,Entity __0,UnityEngine.Vector3 __1,UnityEngine.Vector3 __2,ref float __3)
    {
        SightWatch.Check(__instance,__3);
        if(capBroken||!Runtime.IsApplied||SightWatch.Native(__instance))return;
        float asked=__3;
        try
        {
            long n=Interlocked.Increment(ref calls);
            if(n==1)MelonLogger.Msg($"FREEDOM_ARROW_SPOTTING_CAP first call thread {Environment.CurrentManagedThreadId} maxDistance {__3:0.#}");
            var observer=__instance.UnitEntity;
            var okey=(__instance.Pointer,observer.GetHashCode());
            if(!observerCaps.TryGetValue(okey,out float cap)){cap=ObserverCap(observer);observerCaps[okey]=cap;}
            SpotLog(observer,__0,__1,__2,__3,cap);
            if(cap<=0||__3<=cap)return;
            var target=__0;ulong tkey=System.Runtime.CompilerServices.Unsafe.As<Entity,ulong>(ref target);// world, version and id: a reused id gets a new version
            if(!airTargets.TryGetValue(tkey,out bool air)){air=IsAir(__0);if(airTargets.Count>20000)airTargets.Clear();airTargets[tkey]=air;}
            if(air)
            {
                long a=Interlocked.Increment(ref airSkipped);
                if(a<=MaxLog||IsPowerOfTen(a))MelonLogger.Msg($"FREEDOM_ARROW_SPOTTING_CAP air target not capped: {__3:0.#} raw kept (cap {cap:0.#}); {a} air skips");
                return;
            }
            long c=Interlocked.Increment(ref capped);
            // Log the first few, then each power of ten, so the log proves the cap without flooding it.
            if(c<=MaxLog||IsPowerOfTen(c))MelonLogger.Msg($"FREEDOM_ARROW_SPOTTING_CAP capped {__3:0.#} -> {cap:0.#} raw; capped {c} of {n} checks");
            __3=cap;
        }
        catch(Exception e)
        {
            capBroken=true;
            MelonLogger.Error("FREEDOM_ARROW_SPOTTING_CAP_FAILED: off for this session. "+e.Message);
        }
        finally{SightProbe.Range(__instance,true,asked,__3);}
    }
    static bool IsPowerOfTen(long v){while(v>=10&&v%10==0)v/=10;return v==1;}
    static readonly Regex Metres=new(@"\d[\d\s.,]*\s*m\b");
    // Display metres per raw optics unit, read from the native card text (EffectiveRangeMultiplier, 2 in vanilla).
    static float CardScale(string text,float raw)
    {
        var m=Metres.Match(text??"");
        if(!m.Success||raw<=0)return 2f;
        string digits=new string(m.Value.Where(char.IsDigit).ToArray());
        return float.TryParse(digits,out float shown)&&shown>0?shown/raw:2f;
    }
    static string M(float raw,float scale)=>$"{MathF.Round(raw*scale):0} m";
    static string Name(float ground){var t=groundNames.Last(n=>ground>=n.min);return $"<color={t.color}>{t.name}</color>";}
    // Distance a quiet target of this raw stealth is first seen at in the open: the same formula and cap as real spotting.
    static string Seen(float ground,float cap,float stealth,float scale)=>M(Math.Min(ground*stealth,cap),scale);
    // Bars layout (Lateralus 28 Nov 2026 13:4x, mockup 4 of work/tooltip-20261128: "I like the bars queue it up to see if its possible"): the tier
    // name, then one row per card stealth 1 / 2 / 3 (quiet, open ground) and one per native air line (its localized label and value), each
    // with a bar whose length is the distance over max(2,600 m, the longest row). Bars are TextMeshPro text: U+2588 when the card font has it
    // (fallbacks searched), else '|' drawn tight. Any line that does not parse returns null, so the caller keeps the plain text.
    static string barGlyph;static bool halfBlock;
    static bool barsLogged;
    static string Bars(string text,float ground,float low,float high,float cap,float scale,Il2CppTMPro.TMP_Text probe)
    {
        if(barGlyph==null)
        {
            var font=probe?.font;
            barGlyph=font!=null&&font.HasCharacter('\u2588',true,true)?"\u2588":"|";
            halfBlock=barGlyph!="|"&&font!=null&&font.HasCharacter('\u258C',true,true);
        }
        var rows=text.Replace("\r","").Split('\n');
        var air=new List<(string label,float m)>();
        for(int i=1;i<rows.Length;i++)
        {
            if(rows[i].Trim().Length==0)continue;
            var m=Metres.Match(rows[i]);int colon=rows[i].IndexOf(':');
            if(!m.Success||colon<=0||!float.TryParse(new string(m.Value.Where(char.IsDigit).ToArray()),out float v))return null;
            air.Add((rows[i][..colon].Trim(),v));
        }
        // HeliRangeCard (installed after this patch, so its postfix runs later) adds "Helicopter Range: N m" above the low-altitude line unless
        // the text already has that label; add it here as a bar row with the same value (HeliRange.sensorOptics, else low optics) so it skips.
        if(low>0&&!text.Contains("Helicopter Range"))
        {
            float heli=HeliRange.sensorOptics.TryGetValue((ground,low,high),out float h)?h:low;
            air.Insert(0,("Helicopter Range",MathF.Round(heli*scale)));
        }
        var t=groundNames.Last(n=>ground>=n.min);
        float[] seen={1f,0.5f,1f/3f};
        var g=seen.Select(st=>MathF.Round(Math.Min(ground*st,cap)*scale)).ToArray();
        float full=Math.Max(2600f,g.Concat(air.Select(a=>a.m)).DefaultIfEmpty(0).Max());
        // Lateralus 28 Nov 2026 18:1x (in-game screenshot, dev.12): "the optic tooltip bars cover up the range value". In the game font a block is
        // about 0.85 em, so 10 blocks (8.5 em) from 4.75 em ran under the right-aligned value (about 3.7 em) in the ~13.3 em text area. The bar is
        // now at most 5 blocks (4.25 em, ending near 9 em), in half-block steps (U+258C) when the font has it, so a value up to "2600 m" stays clear.
        bool solid=barGlyph!="|";int units=solid?5:12;
        string Fill(float v)
        {
            if(!solid)return new string('|',Math.Max(1,(int)MathF.Round(units*v/full)));
            int halves=Math.Clamp((int)MathF.Round(2*units*v/full),1,2*units);
            if(!halfBlock)return new string(barGlyph[0],Math.Max(1,(halves+1)/2));
            return new string(barGlyph[0],halves/2)+(halves%2==1?"\u258C":"");
        }
        // Layout 1 (Lateralus 28 Nov 2026 15:1x "Ok queue up 1", work/optics-tooltip-1128/proposals.png): the card's text area is about 265 px
        // (16.7 em), so dev.11's value at <pos=14.5em> wrapped ("21" / "50 m"). Each row is one <nobr> line: a label of at most 4.5 em, the bar from
        // 4.75 em (10 blocks, about 6.6 em), then the value right-aligned on the same line (TextMeshPro: zero line height, then <align=right>).
        string Row(string label,float v,string color)=>$"\n<nobr>{label}<pos=4.75em><color={color}>{(solid?"":"<cspace=-0.12em>")}{Fill(v)}{(solid?"":"</cspace>")}</color></nobr><line-height=0>\n<align=right><nobr>{v:0} m</nobr></align><line-height=100%>";
        string Short(string label)=>label.Contains("Heli")?"Heli":label.Contains("Low")?"Low alt.":label.Contains("High")?"High alt.":label;   // English labels; other languages keep the game's own
        var sb=new System.Text.StringBuilder();
        sb.Append($"<color={t.color}>{t.name}</color>\n<size=85%><color=#9E9E9E>Ground, unit quiet, in the open</color></size>");
        for(int i=0;i<3;i++)sb.Append(Row($"Stealth {i+1}",g[i],t.color));
        if(air.Count>0)
        {
            sb.Append("\n<size=85%><color=#9E9E9E>Air</color></size>");
            foreach(var a in air)sb.Append(Row(Short(a.label),a.m,"#80AAFF"));
        }
        if(!barsLogged){barsLogged=true;MelonLogger.Msg($"FREEDOM_ARROW_OPTICS_BARS glyph {(solid?"U+2588":"'|' (font has no U+2588)")}{(halfBlock?" + U+258C half steps":"")}, at most {units} per bar; {air.Count} air rows; scale {full:0} m");}
        return sb.ToString();
    }
    public static void CardAfter(UnitInfoCard __instance,Units __0)
    {
        ArmoryModelLog.Shown(__0);
        if(cardBroken||__0==null)return;
        try
        {
            float ground=0,low=0,high=0;
            var sensors=__0.Sensors;
            if(sensors==null||sensors.Count==0)return;
            for(int i=0;i<sensors.Count;i++)
            {
                var s=sensors[i];
                ground=Math.Max(ground,s.OpticsGround);low=Math.Max(low,s.OpticsLowAltitude);high=Math.Max(high,s.OpticsHighAltitude);
            }
            var sprite=__instance._infocardConfig?.Optics;
            if(sprite==null)return;
            // Proposal W (Lateralus 28 Nov 2026 11:5x): optics are not literal ground distances any more (one ground cap, 2150 m / 2600 m),
            // so the card shows the ground tier name and its tooltip shows only distances that are true: a quiet target in the open at card
            // stealth 1 / 2 / 3. Low and high altitude stay in metres (no cap there). No names file = real optics in metres.
            float groundShown=ground;
            float cap=capTable.TryGetValue(ground,out float c)&&c>0?c:float.MaxValue;
            // Main value = the native rule (SetUnitStatistic, 1.2.2.1 0x55F870): high-altitude optics for CategoryType Aircrafts (6), ground
            // optics for every other unit, helicopters and recon drones included (Lateralus 23 Nov 2026: helicopter cards showed the
            // low-altitude value, planes the ground value - 0 m on fighters; the 0.4 dev.19 code had assumed low-altitude for helicopters).
            bool plane=__0.CategoryType==Il2CppNetworkCommon.Enums.Common.UnitCategoryType.Aircrafts;
            foreach(var item in __instance.GetComponentsInChildren<UnitStatisticItem>(false))
            {
                var icon=item.Icon;
                if(icon==null||icon.sprite==null||icon.sprite.Pointer!=sprite.Pointer)continue;
                float scale=CardScale(item.Text.text,plane?high:ground);
                string name=plane||groundNames.Length==0?null:Name(ground);   // a plane's tooltip is the game's own, "Ground range: 0 m" (Lateralus 1 Jan 2027)
                string seen=$"{Seen(ground,cap,1f,scale)} / {Seen(ground,cap,0.5f,scale)} / {Seen(ground,cap,1f/3f,scale)} (stealth 1 / 2 / 3, quiet, open ground)";
                string main=plane?M(high,scale):name??M(groundShown,scale);
                string[] lines={name==null?M(groundShown,scale):$"{name}: {seen}",M(low,scale),M(high,scale)};
                item.Text.text=main;
                var tooltip=item.Tooltip;
                if(tooltip!=null)
                {
                    var data=tooltip.Data;
                    if(data.TextLocKey!=null)
                    {
                        string text=data.TextLocKey;
                        var parts=new System.Text.StringBuilder();
                        int at=0,i=0;
                        foreach(Match m in Metres.Matches(text))
                        {
                            if(i>=lines.Length)break;
                            parts.Append(text,at,m.Index-at).Append(lines[i++]);at=m.Index+m.Length;
                        }
                        string replaced=parts.Append(text,at,text.Length-at).ToString();
                        data.TextLocKey=name==null?replaced:Bars(replaced,ground,low,high,cap,scale,item.Text)??replaced;
                        TipText.Put(tooltip,data);
                    }
                }
                if(++cardLogged<=MaxLog)MelonLogger.Msg($"FREEDOM_ARROW_OPTICS_CARD {__0.Name}: ground {ground:g} (shown {groundShown:g}) low {low:g} high {high:g} raw; x{scale:0.##} -> {main}");
            }
        }
        catch(Exception e)
        {
            cardBroken=true;
            MelonLogger.Error("FREEDOM_ARROW_OPTICS_CARD_FAILED: off for this session; the card shows native optics. "+e.Message);
        }
    }
}
