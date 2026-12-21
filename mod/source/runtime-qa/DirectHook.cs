using System.Reflection;
using System.Runtime.InteropServices;
using MelonLoader;
using MelonLoader.NativeUtils;

namespace FreedomArrow;

// Lateralus 21 Dec 2026 (thread Lateralus2, "it doesn't seem to be working", test logs of 0.9.15-dev.28): HypersonicIntercept never attached
// on his PC: five times "Could not create snapshot to process. Error 1450", the same error that kept InterceptLead off for his whole
// dev.23 and dev.24 sessions. MelonLoader's NativeHook.Attach calls BootstrapInterop.NativeHookAttach, which on Windows first runs
// CoreClrDelegateFixer.SanityCheckDetour: a ClrMD snapshot of the whole game process (DataTarget.CreateSnapshotAndAttach), only to check
// that the detour is not a bare managed method. Windows refuses that snapshot once the game process is large, so a retry does not help.
// MelonLoader skips the check under Wine/Proton, which is why the same hooks attach on the Linux test PC.
// This attaches through BootstrapInterop.NativeHookAttachDirect, the call MelonLoader itself makes after the check (and uses for its own
// IL2CPP hooks). Only for a detour that is the function pointer of an [UnmanagedFunctionPointer] delegate, which is what the check would
// confirm. When MelonLoader has no such method (another version), it falls back to NativeHook<T>.
// Lateralus 21 Dec 2026 ("go"): InterceptLead, LosToolCap, LosTooltipCap and BuildingLedger use it too. Their own retries (AttachRetry,
// InterceptLead.TryAttach) stay for the fallback path.
internal sealed unsafe class DirectHook<T> where T:Delegate
{
    static readonly Action<nint,nint> attach=Find("NativeHookAttachDirect"),detach=Find("NativeHookDetachDirect");
    readonly IntPtr target,detour;
    NativeHook<T> fallback;
    public T Trampoline{get;private set;}
    public bool IsHooked{get;private set;}
    public static bool Direct=>attach!=null&&detach!=null;
    public string How=>fallback==null?"attached directly, no process snapshot":"attached through MelonLoader NativeHook (direct attach not found in this MelonLoader)";

    static Action<nint,nint> Find(string name)
    {
        try
        {
            var method=typeof(MelonUtils).Assembly.GetType("MelonLoader.InternalUtils.BootstrapInterop")
                ?.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,null,new[]{typeof(nint),typeof(nint)},null);
            return method==null?null:(Action<nint,nint>)Delegate.CreateDelegate(typeof(Action<nint,nint>),method);
        }
        catch{return null;}
    }
    public DirectHook(IntPtr target,IntPtr detour)
    {
        if(target==IntPtr.Zero)throw new ArgumentNullException(nameof(target));
        if(detour==IntPtr.Zero)throw new ArgumentNullException(nameof(detour));
        this.target=target;this.detour=detour;
    }
    public void Attach()
    {
        if(IsHooked)return;
        if(!Direct)
        {
            fallback=new NativeHook<T>(target,detour);fallback.Attach();
            Trampoline=fallback.Trampoline;IsHooked=true;return;
        }
        // As NativeHook<T>.HookAttach: the native side replaces the target address with the address of the trampoline.
        IntPtr trampoline=target;
        attach((nint)(&trampoline),detour);
        if(trampoline==IntPtr.Zero)throw new InvalidOperationException("native hook attach returned no trampoline");
        Trampoline=Marshal.GetDelegateForFunctionPointer<T>(trampoline);IsHooked=true;
    }
    public void Detach()
    {
        if(!IsHooked)return;
        if(fallback!=null)fallback.Detach();
        else{IntPtr original=target;detach((nint)(&original),detour);}
        IsHooked=false;
    }
}
