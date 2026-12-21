using System.Runtime.InteropServices;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.VisualTools;
using Il2CppInterop.Runtime;
using MelonLoader;
using MelonLoader.NativeUtils;

namespace FreedomArrow;

// LoS tool shows the ground spotting cap (Lateralus 28 Nov 2026 11:5x, Proposal W: "the LOS tool would tell them they can spot to 3900m
// in the open... but that isn't actually true because we introduced a wargame-style cap"). FOWToolService.Filter(ref FowToolTask) walks
// one ray of the tool (1.2.2.1 RVA 0x6BBFB0, docs/engine/low-altitude-and-air-sight.md 3f): the red line ends where the walk cost passes
// MaxVisionDistance (+0x1C, the unit's raw ground optics); the green line where it passes MaxVisionDistance / LosToolDefaultStealthMax
// (+0x28, the stealth the player picked, FOWToolConfig.StealthMinMax.y). Real spotting caps the budget (SpottingCap.cs), so in ground mode:
//   red   = min(optics, cap)            (a stealth-1 target)
//   green = min(optics / stealth, cap)  (a target at the picked stealth)
// written as MaxVisionDistance = red and stealth = red / green. Optics with no cap entry are left alone.
// 10 Dec 2026 (Lateralus: AH-1Z red line still at 3900 m): until then rays were skipped when FOWToolService._airMode (+0x40) was set, but
// FOWToolScript.InitializeUnitOptics passes airMode = true for every selected unit (r15b = 1 at 0x760F65) and only false with nothing selected,
// and Filter never reads it (UpdateTools only uses it for the drawn points' height, 0x76EFEA). So the cap never applied to a selected unit
// (player logs: "200 walked, 0 capped"). The flag is no longer checked. A native detour with
// an explicit pointer ABI, like InterceptLead: FowToolTask holds an int[] and Harmony ref-struct patches have crashed the game before.
// Filter has one direct native caller (the tool's UpdateTools state machine, 1.2.2.1 0x6C6B6B), so the detour is reached; that caller runs on
// a thread-pool thread, so the thunk only reads and writes the task.
internal static unsafe class LosToolCap
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate void FilterNative(IntPtr service,IntPtr task,IntPtr method);
    static readonly FilterNative Callback=Thunk;
    static DirectHook<FilterNative> hook;   // DirectHook (Lateralus 21 Dec 2026, "go"): no MelonLoader process snapshot, which Windows refuses once the game is large
    static volatile bool off;
    static long rays,capped;
    // Lateralus 10 Dec 2026 14:4x ("past the optics cap, there is a huge red shaded area ... As far they're concerned the 'optics' ends at
    // the cap"): the tool is started at the capped distance (FOWToolService.StartVisualTools prefix: maxDistance -> min(optics, cap); it is
    // FOWToolPoints.MaxDistance +0x28, the rays' length and the shaded area's outer edge). The rays then arrive with MaxVisionDistance = cap;
    // the thunk swaps the true optics back in for the green line (green = min(optics / stealth, cap)).
    static volatile float startOptics,startCap;static bool saidStart;
    const int MaxVision=0x1C,StealthMax=0x28;

    public static void Install(HarmonyLib.Harmony harmony)
    {
        InterceptLead.CheckGameHash();
        var info=(IntPtr)(typeof(FOWToolService).GetFields(System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)
            .Single(f=>f.Name.StartsWith("NativeMethodInfoPtr_Filter_",StringComparison.Ordinal)).GetValue(null)??throw new MissingMethodException("FOWToolService.Filter metadata"));
        if(info==IntPtr.Zero||Marshal.ReadIntPtr(info)==IntPtr.Zero)throw new MissingMethodException("FOWToolService.Filter");
        var service=IL2CPP.il2cpp_method_get_declaring_type(info);
        var task=IL2CPP.il2cpp_class_from_name(IL2CPP.il2cpp_class_get_image(service),"BrokenArrow.Client.Ecs.FogOfWar.VisualTools","FowToolTask");
        if(task==IntPtr.Zero||!IL2CPP.il2cpp_class_is_valuetype(task))throw new InvalidOperationException("FowToolTask missing");
        // Every offset the thunk touches is checked against the game's own metadata (value-type offsets include the 16-byte object header).
        Check(task,"MaxVisionDistance",MaxVision+2*IntPtr.Size);Check(task,"LosToolDefaultStealthMax",StealthMax+2*IntPtr.Size);
        hook=new DirectHook<FilterNative>(Marshal.ReadIntPtr(info),Marshal.GetFunctionPointerForDelegate(Callback));
        hook.Attach();
        harmony.Patch(HarmonyLib.AccessTools.Method(typeof(FOWToolService),"StartVisualTools")??throw new MissingMethodException("FOWToolService.StartVisualTools"),
            prefix:new HarmonyLib.HarmonyMethod(typeof(LosToolCap),nameof(StartCapped)));
        MelonLogger.Msg("FREEDOM_ARROW_LOS_TOOL_CAP: FOWToolService.StartVisualTools prefix installed (tool starts at the capped distance)");
        MelonLogger.Msg($"FREEDOM_ARROW_LOS_TOOL_CAP installed ({hook.How}): FOWToolService.Filter (native detour); ground lines use the spotting cap (red = min(optics, cap), green = min(optics / stealth, cap))");
    }
    // AttachRetry: a failed attach leaves the Harmony prefix unpatched (it is added after the attach); drop the hook object.
    internal static void Undo(){try{if(hook?.IsHooked==true)hook.Detach();}catch{}hook=null;}
    static void Check(IntPtr klass,string name,int offset)
    {
        var field=IL2CPP.il2cpp_class_get_field_from_name(klass,name);
        if(field==IntPtr.Zero||IL2CPP.il2cpp_field_get_offset(field)!=offset)throw new InvalidOperationException("LoS tool field mismatch: "+name);
    }
    // Runs on the LoS tool's worker thread: no Unity calls, no allocation, no logging here.
    static void Thunk(IntPtr service,IntPtr task,IntPtr method)
    {
        if(!off&&Runtime.IsApplied&&service!=IntPtr.Zero&&task!=IntPtr.Zero)
        {
            try
            {
                float* max=(float*)(task+MaxVision),stealth=(float*)(task+StealthMax);
                float optics=*max,s=*stealth;
                float c0=startCap;if(c0>0f&&MathF.Abs(optics-c0)<0.01f)optics=startOptics;   // started capped: the true optics for green
                if(s>=1f&&SpottingCap.GroundCap(optics,out float cap))
                {
                    float red=Math.Min(optics,cap),green=Math.Min(optics/s,cap);
                    if(red<optics||green<optics/s){*max=red;*stealth=red/green;Interlocked.Increment(ref capped);}
                }
                Interlocked.Increment(ref rays);
            }
            catch{off=true;}
        }
        hook.Trampoline(service,task,method);
    }
    // Main thread, when the tool starts for a unit.
    static void StartCapped(ref float __1)
    {
        if(off||!Runtime.IsApplied)return;
        try
        {
            if(SpottingCap.GroundCap(__1,out float cap)&&cap<__1)
            {
                startOptics=__1;startCap=cap;
                if(!saidStart){saidStart=true;MelonLogger.Msg($"FREEDOM_ARROW_LOS_TOOL_CAP tool started at {cap:0} instead of {__1:0} (raw; card x2)");}
                __1=cap;
            }
            else startCap=0f;
        }
        catch(Exception e){off=true;MelonLogger.Error("FREEDOM_ARROW_LOS_TOOL_CAP_FAILED (start): "+e.Message);}
    }
    // Called from the main thread now and then (Runtime.OnLateUpdate) so the log proves the hook ran.
    internal static void Report()
    {
        if(hook==null)return;
        long r=Interlocked.Read(ref rays);
        if(r>0&&!reported){reported=true;MelonLogger.Msg($"FREEDOM_ARROW_LOS_TOOL_CAP first rays: {r} walked, {Interlocked.Read(ref capped)} capped");}
        if(off&&!offReported){offReported=true;MelonLogger.Error("FREEDOM_ARROW_LOS_TOOL_CAP_FAILED: off for this session; the LoS tool shows uncapped optics");}
    }
    static bool reported,offReported;
}

// LoS tool hover tooltip shows the capped optics (Lateralus 10 Dec 2026, thread Lateralus UI: "when LoS is activate and player hovers over a unit,
// a tooltip pops up and displays the optics but it doesn't respect the spotting caps", screenshot: AH-1Z Viper "Ally optics: 3900").
// FOWToolScript.CreateTooltipPayload puts raw ground optics x 2 (card metres) into TooltipFOWToolPayload.Optics (+0x4; addss xmm0,xmm0 at
// 0x75F7C4), and FOWTooltip.HandlePayload (RVA 0x7665A0) formats it ("Ally / Enemy / My optics: N"). Its two direct native callers (FOWTooltip.Init
// 0x76697D, FOWToolScript.<ShowTooltip> 0x76E20A) both reach this detour. The number becomes min(optics, cap) x 2, the same
// distance the red line (a stealth-1 target) now ends at: AH-1Z raw 1950 -> cap 1075 -> 2150. The detour passes the game a copy of the
// payload with the capped value; the caller's own struct is not written. Optics with no cap entry are left alone.
internal static unsafe class LosTooltipCap
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate void HandleNative(IntPtr tooltip,IntPtr payload,IntPtr method);
    static readonly HandleNative Callback=Thunk;
    static DirectHook<HandleNative> hook;   // DirectHook (Lateralus 21 Dec 2026, "go"): no MelonLoader process snapshot, which Windows refuses once the game is large
    static IntPtr copy;
    const int Size=0x14,Optics=0x4;
    static volatile bool off;
    static int logged;static string firstLine;static Exception error;
    public static void Install()
    {
        var info=(IntPtr)(typeof(FOWTooltip).GetFields(System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)
            .Single(f=>f.Name.StartsWith("NativeMethodInfoPtr_HandlePayload_",StringComparison.Ordinal)).GetValue(null)??throw new MissingMethodException("FOWTooltip.HandlePayload metadata"));
        if(info==IntPtr.Zero||Marshal.ReadIntPtr(info)==IntPtr.Zero)throw new MissingMethodException("FOWTooltip.HandlePayload");
        var tooltip=IL2CPP.il2cpp_method_get_declaring_type(info);
        var payload=IL2CPP.il2cpp_class_from_name(IL2CPP.il2cpp_class_get_image(tooltip),"BrokenArrow.Client.Ecs.UI.BaseElements.Tooltip","TooltipFOWToolPayload");
        if(payload==IntPtr.Zero||!IL2CPP.il2cpp_class_is_valuetype(payload))throw new InvalidOperationException("TooltipFOWToolPayload missing");
        var f=IL2CPP.il2cpp_class_get_field_from_name(payload,"Optics");
        if(f==IntPtr.Zero||IL2CPP.il2cpp_field_get_offset(f)!=Optics+2*IntPtr.Size)throw new InvalidOperationException("TooltipFOWToolPayload.Optics offset");
        if(copy==IntPtr.Zero)copy=Marshal.AllocHGlobal(32);   // kept across AttachRetry attempts
        hook=new DirectHook<HandleNative>(Marshal.ReadIntPtr(info),Marshal.GetFunctionPointerForDelegate(Callback));
        hook.Attach();
        MelonLogger.Msg($"FREEDOM_ARROW_LOS_TOOLTIP_CAP installed ({hook.How}): FOWTooltip.HandlePayload (native detour, LoS tool hover tooltip only); ground optics shown capped");
    }
    internal static void Undo(){try{if(hook?.IsHooked==true)hook.Detach();}catch{}hook=null;}
    // Main thread (UI). No Unity calls or logging here; Report() logs.
    static void Thunk(IntPtr tooltip,IntPtr payload,IntPtr method)
    {
        IntPtr pass=payload;
        if(!off&&payload!=IntPtr.Zero&&Runtime.IsApplied)
        {
            try
            {
                float shown=*(float*)(payload+Optics);
                if(shown>0&&SpottingCap.GroundCap(shown/2f,out float cap)&&cap*2f<shown)
                {
                    Buffer.MemoryCopy((void*)payload,(void*)copy,32,Size);
                    *(float*)(copy+Optics)=cap*2f;pass=copy;
                    if(logged<3){logged++;firstLine??=$"FREEDOM_ARROW_LOS_TOOLTIP_CAP tooltip type {*(int*)payload}: optics {shown:0} shown as {cap*2f:0} (raw {shown/2f:0} capped at {cap:0})";}
                }
            }
            catch(Exception e){off=true;error=e;}
        }
        hook.Trampoline(tooltip,pass,method);
    }
    internal static void Report()
    {
        if(firstLine!=null){MelonLogger.Msg(firstLine);firstLine=null;}
        if(error!=null){MelonLogger.Error("FREEDOM_ARROW_LOS_TOOLTIP_CAP_FAILED: off for this session; the tooltip shows uncapped optics. "+error.Message);error=null;}
    }
}
