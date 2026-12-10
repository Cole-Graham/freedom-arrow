// A vehicle is not repaired by a supply while it is pulled along on the rope; once the pair stands, it is repaired as
// any other (0.4.2, Aurka 19.11: «it gets repaired while moving… at a supply» — «Yes, forbid it, UNLESS it is standing still too»).
//
// The game (1.2.2, read):
//   * RepairSystem.InternalUpdate 0x31EFF0 goes over the units in a supply's reach and asks
//     RepairSystem.IsNeedRepairing(ref Entity unit, bool isLoadedInfantry, out Nullable<float> hpCap) 0x31F780 for each
//     (its only caller); «yes» → health is added each supply tick, and when the health is full the unit's critical hits
//     are taken off (ApplyRepairAndHealthNewValues 0x31EA00).
//   * supply trucks and helicopters repair moving units too (their abilities have CanWorkOnMove), so the game's own
//     «is it moving» test (SupplySystem.IsGroundMoving) is not even asked for them — a hook there would do nothing.
//   * the repair of a unit is counted by the client that moves it (not for a unit with NetworkUnitRemoteComponent) —
//     the same client that pulls it «for real» in Trailer.cs.
// How: a native hook on IsNeedRepairing that answers «no» for a unit this client pulled within the last moments
// (Trailer.Dragged); for every other unit, and for a towed unit that stands, the game's own answer.
//   * native, not Harmony: the method has an out Nullable<float> argument.
//   * attached only when the method the interop found is static, returns bool and takes exactly (ref Entity, bool,
//     out Nullable<float>) — the interop is made from the running game, so this holds on any game build; else the mod
//     works without it (a towed unit is then repaired on the move, as before).
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Il2CppInterop.Common;
using Il2CppInterop.Runtime.Runtime;
using MelonLoader.NativeUtils;
using Entity = Il2CppDefaultEcs.Entity;
using RepairSystem = Il2CppBrokenArrow.Client.Ecs.Transports.Systems.RepairSystem;

namespace Tow
{
    static unsafe class Repair
    {
        // bool IsNeedRepairing(Entity* unit, bool isLoadedInfantry, Nullable<float>* hpCap, MethodInfo* method)
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate byte NeedFn(IntPtr unit, byte isLoadedInfantry, IntPtr hpCap, IntPtr method);

        static NativeHook<NeedFn> _hook;
        static NeedFn _detour;                                                 // kept alive: the game's code calls it
        // the way back into the game's own function, called straight at its address (the hook's delegate for it costs a
        // marshalling step more, and the game asks this for every unit in a supply's reach)
        static delegate* unmanaged[Cdecl]<IntPtr, byte, IntPtr, IntPtr, byte> _orig;
        static bool _tried;
        static int _errors;

        internal static void Install()
        {
            if (_tried) return;
            _tried = true;
            const string off = "a towed unit is repaired by a supply also while it is pulled along";
            try
            {
                var mi = typeof(RepairSystem).GetMethod("IsNeedRepairing", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (mi == null) { Mod.Log.Warning($"RepairSystem.IsNeedRepairing not found: {off}."); return; }
                var ps = mi.GetParameters();
                bool known = mi.IsStatic && mi.ReturnType == typeof(bool) && ps.Length == 3
                             && ps[0].ParameterType == typeof(Entity).MakeByRefType() && ps[1].ParameterType == typeof(bool)
                             && ps[2].ParameterType.IsByRef && ps[2].ParameterType.GetElementType() == typeof(Il2CppSystem.Nullable<float>);
                if (!known)
                {
                    Mod.Log.Warning($"RepairSystem.IsNeedRepairing has another shape in this game build ({mi}): {off}.");
                    return;
                }
                var field = Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(mi);
                IntPtr info = field == null ? IntPtr.Zero : (IntPtr)field.GetValue(null);
                IntPtr target = info == IntPtr.Zero ? IntPtr.Zero : UnityVersionHandler.Wrap((Il2CppMethodInfo*)info).MethodPointer;
                if (target == IntPtr.Zero) { Mod.Log.Warning($"RepairSystem.IsNeedRepairing has no address: {off}."); return; }
                _detour = Detour;
                _hook = new NativeHook<NeedFn>(target, Marshal.GetFunctionPointerForDelegate(_detour));
                _hook.Attach();
                _orig = (delegate* unmanaged[Cdecl]<IntPtr, byte, IntPtr, IntPtr, byte>)_hook.TrampolineHandle;
                Mod.Log.Msg("Hooked RepairSystem.IsNeedRepairing: a unit that is pulled along on the rope is not repaired until the pair stands.");
            }
            catch (Exception e) { _hook = null; Mod.Log.Warning($"The hook on RepairSystem.IsNeedRepairing failed ({e.Message}): {off}."); }
        }

        // Called by the game's native code: nothing may throw out of here.
        static byte Detour(IntPtr unit, byte isLoadedInfantry, IntPtr hpCap, IntPtr method)
        {
            try
            {
                if (unit != IntPtr.Zero && Trailer.Dragged(*(long*)unit))
                {
                    if (hpCap != IntPtr.Zero) *(long*)hpCap = 0;               // the out value, as the game leaves it for «no»: no cap
                    return 0;
                }
            }
            catch { }
            try { return _orig != null ? _orig(unit, isLoadedInfantry, hpCap, method) : _hook.Trampoline(unit, isLoadedInfantry, hpCap, method); }
            catch (Exception e)
            {
                if (++_errors <= 3) Mod.Log.Warning("RepairSystem.IsNeedRepairing (the game's own): " + e.Message);
                return 0;
            }
        }
    }
}
