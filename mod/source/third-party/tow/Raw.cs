// The game's ECS components that are structs with references in them (UnitComponent, CriticalEffectComponent) or classes
// (CommandsComponent) cannot be read through Il2CppInterop's Entity.Get<T>(): it wraps the pointer into the component array
// as if it were an object, and the first use throws (or closes the game). So — as HudQuick's RawEcs and LoiterFx's Raw do —
// the component is found the way DefaultEcs keeps it, ComponentManager<T>.Pools[worldId]._components[_mapping[entityId]],
// with the field offsets from the running game's own metadata, every pointer checked to be readable memory (VirtualQuery)
// and every object to be of the class expected. Nothing is written raw: the objects found (the crit dictionary, the
// command queue) are changed through their own methods, as the game does. The exceptions, plain value fields written in
// place: MaxSpeedComponent.MaxSpeedLimit (0.2.0, see Speed below) and the transform's position / rotation with their
// «changed» marks (0.3.0, see SetPose below).
using System;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using UnityEngine;
using Entity = Il2CppDefaultEcs.Entity;
using CommandsComponent = Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent;
using CriticalEffectComponent = Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.CriticalEffectComponent;
using CriticalEffectTypes = Il2CppBrokenArrow.Client.Ecs.BattleSystem.CriticalEffectTypes;
using AutoRotationComponent = Il2CppBrokenArrow.Client.Ecs.AI.Components.AutoRotationComponent;
using BaseMoveCommand = Il2CppBrokenArrow.Client.Ecs.Commands.BaseMoveCommand;
using BoneContainer = Il2CppBrokenArrow.Client.Ecs.Animations.BoneContainer;
using AnimationManager = Il2CppBrokenArrow.Client.Ecs.Animations.AnimationManager;
using LabelDataComponent = Il2CppBrokenArrow.Client.Ecs.UI.Labels.Components.LabelDataComponent;
using MaxSpeedComponent = Il2CppBrokenArrow.Shared.Ecs.Components.Movement.MaxSpeedComponent;
using TerrainTypeComponent = Il2CppBrokenArrow.Shared.Ecs.Components.Movement.TerrainTypeComponent;
using UnitAnimationComponent = Il2CppBrokenArrow.Client.Ecs.Animations.Components.UnitAnimationComponent;
using NetworkUnitComponent = Il2CppBrokenArrow.Client.Ecs.GNetwork.Components.NetworkUnitComponent;
using TransformComponent = Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent;
using UnitComponent = Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent;
using Units = Il2CppBrokenArrow.DataBase.Models.Units;

namespace Tow
{
    static class Raw
    {
        const int ArrayData = 0x20;                                            // Il2CppArray: klass, monitor, bounds, length
        const int Header = 0x10;                                               // a struct's il2cpp field offsets count the object header

        sealed class Layout { public bool Ok; public int Size, At; }
        static Layout _unit, _owner, _crit, _pos, _rot, _posMark, _rotMark, _spIgnore, _spCur, _spMod, _spLimit;
        // looks and small corrections: the towing itself works without them
        static Layout _terrLast, _arHeat, _arKin, _arTarget, _anim, _popTimer, _popMsg;
        static int _orderLimitAt = -2;

        static Layout Lay<T>(string name, string field, int width, string without = "towing is off")
        {
            var l = new Layout();
            try
            {
                IntPtr k = Il2CppClassPointerStore<T>.NativeClassPtr;
                uint align = 0;
                l.Size = k == IntPtr.Zero ? -1 : IL2CPP.il2cpp_class_value_size(k, ref align);
                IntPtr f = k == IntPtr.Zero ? IntPtr.Zero : IL2CPP.GetIl2CppField(k, field);
                l.At = f == IntPtr.Zero ? -1 : (int)IL2CPP.il2cpp_field_get_offset(f) - Header;
                l.Ok = l.Size > 0 && l.At >= 0 && l.At + width <= l.Size;
                Mod.Log.Msg($"Raw ECS: {name}.{field} {(l.Ok ? "readable" : "NOT readable — " + without)}: size 0x{l.Size:X}, at 0x{l.At:X}.");
            }
            catch (Exception e) { l.Ok = false; Mod.Log.Error($"raw ecs layout {name}: {e.Message}"); }
            return l;
        }

        // every layout this mod needs; false = something is not as expected and the mod must stay off
        internal static bool Ready()
        {
            _unit ??= Lay<UnitComponent>("UnitComponent", "UnitData", 8);
            _owner ??= Lay<UnitComponent>("UnitComponent", "Owner", 8);
            _crit ??= Lay<CriticalEffectComponent>("CriticalEffectComponent", "CriticalEffectStatus", 8);
            _pos ??= Lay<TransformComponent>("TransformComponent", "_globalPositionCache", 12);
            _rot ??= Lay<TransformComponent>("TransformComponent", "_globalRotationCache", 16);
            _posMark ??= Lay<TransformComponent>("TransformComponent", "_positionChanged", 1);
            _rotMark ??= Lay<TransformComponent>("TransformComponent", "_rotationChanged", 1);
            _spIgnore ??= Lay<MaxSpeedComponent>("MaxSpeedComponent", "IgnoreModifiers", 1);
            _spCur ??= Lay<MaxSpeedComponent>("MaxSpeedComponent", "CurrentValue", 4);
            _spMod ??= Lay<MaxSpeedComponent>("MaxSpeedComponent", "MaxSpeedModifier", 4);
            _spLimit ??= Lay<MaxSpeedComponent>("MaxSpeedComponent", "MaxSpeedLimit", 8);
            return _unit.Ok && _owner.Ok && _crit.Ok && _pos.Ok && _rot.Ok && _posMark.Ok && _rotMark.Ok && _spIgnore.Ok && _spCur.Ok && _spMod.Ok && _spLimit.Ok;
        }

        static void Extras()
        {
            _terrLast ??= Lay<TerrainTypeComponent>("TerrainTypeComponent", "IsLastCheck", 1, "a towed unit keeps the terrain (forest, road) of where it stood");
            _arHeat ??= Lay<AutoRotationComponent>("AutoRotationComponent", "SameArmorHeat", 1, "a towed unit may turn its hull to an enemy");
            _arKin ??= Lay<AutoRotationComponent>("AutoRotationComponent", "SameArmorKinetic", 1, "a towed unit may turn its hull to an enemy");
            _arTarget ??= Lay<AutoRotationComponent>("AutoRotationComponent", "TargetRotation", 0x14, "a towed unit may turn its hull to an enemy");
            _anim ??= Lay<UnitAnimationComponent>("UnitAnimationComponent", "_animationManager", 8, "a towed unit's tracks do not roll");
            _popTimer ??= Lay<LabelDataComponent>("LabelDataComponent", "PopupTimer", 4, "no tow text over a unit's label");
            _popMsg ??= Lay<LabelDataComponent>("LabelDataComponent", "PopupMessage", 4, "no tow text over a unit's label");
        }

        static IntPtr Unit(Entity e)
        {
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<UnitComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return IntPtr.Zero;
            var pool = pools[e.WorldId];
            return pool == null ? IntPtr.Zero : At(e.EntityId, pool._mapping, pool._components, _unit.Size);
        }

        // the unit's database row (UnitComponent.UnitData), null if none
        internal static Units Data(Entity e)
        {
            var p = Unit(e);
            return p == IntPtr.Zero ? null : Obj<Units>(p + _unit.At);
        }

        // the unit's owner as a raw pointer (UnitComponent.Owner is an interface: only compared, never used)
        internal static IntPtr Owner(Entity e)
        {
            var p = Unit(e);
            return p == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(p + _owner.At);
        }

        // the unit's critical effects (CriticalEffectComponent.CriticalEffectStatus), null if it has none — only ground
        // vehicles have the component (UnitBuilder). Never kept: a full repair replaces the dictionary object
        // (CriticalEffectComponent.SetCriticalEffectsZero, 0x81FCD0)
        internal static Il2CppSystem.Collections.Generic.Dictionary<CriticalEffectTypes, int> Crits(Entity e)
        {
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<CriticalEffectComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return null;
            var pool = pools[e.WorldId];
            if (pool == null) return null;
            var p = At(e.EntityId, pool._mapping, pool._components, _crit.Size);
            return p == IntPtr.Zero ? null : Obj<Il2CppSystem.Collections.Generic.Dictionary<CriticalEffectTypes, int>>(p + _crit.At);
        }

        static IntPtr TransformAt(Entity e)
        {
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<TransformComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return IntPtr.Zero;
            var pool = pools[e.WorldId];
            return pool == null ? IntPtr.Zero : At(e.EntityId, pool._mapping, pool._components, _pos.Size);
        }

        // where the unit is (TransformComponent._globalPositionCache), false if it has no transform
        internal static bool Position(Entity e, out Vector3 at)
        {
            at = default;
            var p = TransformAt(e);
            if (p == IntPtr.Zero) return false;
            at = Marshal.PtrToStructure<Vector3>(p + _pos.At);
            return !(float.IsNaN(at.x) || float.IsNaN(at.y) || float.IsNaN(at.z));
        }

        // where the unit is and how it is turned (the world rotation, TransformComponent._globalRotationCache)
        internal static bool Pose(Entity e, out Vector3 at, out Quaternion rot)
        {
            at = default; rot = Quaternion.identity;
            var p = TransformAt(e);
            if (p == IntPtr.Zero) return false;
            at = Marshal.PtrToStructure<Vector3>(p + _pos.At);
            rot = Marshal.PtrToStructure<Quaternion>(p + _rot.At);
            if (float.IsNaN(at.x) || float.IsNaN(at.y) || float.IsNaN(at.z)) return false;
            float n = rot.x * rot.x + rot.y * rot.y + rot.z * rot.z + rot.w * rot.w;
            return n > 0.5f && n < 1.5f;                                       // NaN fails too
        }

        // Moves the unit the way the game's own setters do (TransformComponent.set_Position 0x2B6F10 / set_Rotation
        // 0x2B6F40: the cache, then the «pending» mark that makes the render step move the model). The game's logic reads
        // the cache, so the unit is there for everything at once.
        internal static bool SetPose(Entity e, Vector3 at, Quaternion rot, bool turn)
        {
            var p = TransformAt(e);
            if (p == IntPtr.Zero) return false;
            Marshal.StructureToPtr(at, p + _pos.At, false);
            Marshal.WriteByte(p + _posMark.At, 1);
            if (turn)
            {
                Marshal.StructureToPtr(rot, p + _rot.At, false);
                Marshal.WriteByte(p + _rotMark.At, 1);
            }
            return true;
        }

        // the unit's orders (CommandsComponent: Commands — the queue, _currentCommand). A class component: its pool holds
        // object pointers
        internal static CommandsComponent Commands(Entity e)
        {
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<CommandsComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return null;
            var pool = pools[e.WorldId];
            if (pool == null) return null;
            var p = At(e.EntityId, pool._mapping, pool._components, IntPtr.Size);
            return p == IntPtr.Zero ? null : Obj<CommandsComponent>(p);
        }

        // The unit's speed numbers (MaxSpeedComponent, a struct of plain values; 1.2.2: MaxSpeedComponent.get_Value 0x2B04A0 =
        // CurrentValue × (IgnoreModifiers ? 1 : MaxSpeedModifier), capped by MaxSpeedLimit when it has a value).
        // MaxSpeedLimit is a Nullable<float>: hasValue (1 byte) then value at +4.
        static IntPtr SpeedAt(Entity e)
        {
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<MaxSpeedComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return IntPtr.Zero;
            var pool = pools[e.WorldId];
            return pool == null ? IntPtr.Zero : At(e.EntityId, pool._mapping, pool._components, _spIgnore.Size);
        }

        // top = the speed the unit would have by the game's own numbers (no tow limit); false if it has no speed component
        internal static bool Speed(Entity e, out float current, out float top)
        {
            current = top = 0f;
            var p = SpeedAt(e);
            if (p == IntPtr.Zero) return false;
            current = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(p + _spCur.At));
            float mod = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(p + _spMod.At));
            top = current * (Marshal.ReadByte(p + _spIgnore.At) != 0 ? 1f : mod);
            return !(float.IsNaN(current) || float.IsNaN(top));
        }

        // ignore: null = leave IgnoreModifiers as it is. limit: negative = no limit
        internal static void SetSpeed(Entity e, bool? ignore, float limit)
        {
            var p = SpeedAt(e);
            if (p == IntPtr.Zero) return;
            if (ignore.HasValue) { byte b = (byte)(ignore.Value ? 1 : 0); if (Marshal.ReadByte(p + _spIgnore.At) != b) Marshal.WriteByte(p + _spIgnore.At, b); }
            bool has = limit >= 0f;
            int bits = BitConverter.SingleToInt32Bits(has ? limit : 0f);
            if (Marshal.ReadInt32(p + _spLimit.At + 4) != bits) Marshal.WriteInt32(p + _spLimit.At + 4, bits);
            byte h = (byte)(has ? 1 : 0);
            if (Marshal.ReadByte(p + _spLimit.At) != h) Marshal.WriteByte(p + _spLimit.At, h);
        }

        // The game looks up the terrain under a unit (forest, road, building — its concealment and its cover icon) once a
        // second while it has a move order, and once more when it stops (UpdateTerrainTypeSystem.Update 0x3EA060:
        // TerrainTypeComponent.IsLastCheck false → one more look, then true). A towed unit has no order: the mark is
        // put back to false now and then, and the game looks again by itself.
        internal static void LookAtTerrain(Entity e)
        {
            Extras();
            if (!_terrLast.Ok) return;
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<TerrainTypeComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return;
            var pool = pools[e.WorldId];
            if (pool == null) return;
            var p = At(e.EntityId, pool._mapping, pool._components, _terrLast.Size);
            if (p != IntPtr.Zero && Marshal.ReadByte(p + _terrLast.At) != 0) Marshal.WriteByte(p + _terrLast.At, 0);
        }

        // A standing vehicle turns its hull's front to the enemy weapon that threatens it (AutoRotateSystem.Update
        // 0x8673E0, the owner's client) — unless its armour is the same all round: the two flags SameArmorHeat /
        // SameArmorKinetic (set once from the armour numbers, read nowhere else) make that system pick no target.
        // still = true: both flags on, and a turn already asked for is dropped (AutoRotationComponent.TargetRotation, a
        // Nullable<Quaternion>: 0x14 bytes, as the game clears it); saved < 0 → takes the flags as they were.
        // still = false: the flags as they were.
        internal static void HullStill(Entity e, bool still, ref int saved)
        {
            Extras();
            if (!_arHeat.Ok || !_arKin.Ok || !_arTarget.Ok) return;
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<AutoRotationComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return;
            var pool = pools[e.WorldId];
            if (pool == null) return;
            var p = At(e.EntityId, pool._mapping, pool._components, _arHeat.Size);
            if (p == IntPtr.Zero) return;
            if (still)
            {
                if (saved < 0)
                {
                    saved = (Marshal.ReadByte(p + _arHeat.At) != 0 ? 1 : 0) | (Marshal.ReadByte(p + _arKin.At) != 0 ? 2 : 0);
                    for (int i = 0; i < 0x14; i++) Marshal.WriteByte(p + _arTarget.At + i, 0);
                }
                if (Marshal.ReadByte(p + _arHeat.At) != 1) Marshal.WriteByte(p + _arHeat.At, 1);
                if (Marshal.ReadByte(p + _arKin.At) != 1) Marshal.WriteByte(p + _arKin.At, 1);
            }
            else if (saved >= 0)
            {
                Marshal.WriteByte(p + _arHeat.At, (byte)(saved & 1));
                Marshal.WriteByte(p + _arKin.At, (byte)((saved >> 1) & 1));
                saved = -1;
            }
        }

        // the part of the unit's model that rolls its tracks and wheels (UnitAnimationComponent._animationManager._container);
        // null if the unit has none
        internal static BoneContainer Bones(Entity e)
        {
            Extras();
            if (!_anim.Ok) return null;
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<UnitAnimationComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return null;
            var pool = pools[e.WorldId];
            if (pool == null) return null;
            var p = At(e.EntityId, pool._mapping, pool._components, _anim.Size);
            return p == IntPtr.Zero ? null : Obj<AnimationManager>(p + _anim.At)?._container;
        }

        // the speed limit of the unit's move order (a group's common speed — BaseMoveCommand.SpeedLimit, which the game
        // puts into MaxSpeedLimit when the order starts, InitMovement 0x76F070); negative: no order or no limit
        internal static float OrderLimit(Entity e)
        {
            try
            {
                var cur = Commands(e)?._currentCommand;
                var move = cur == null ? null : cur.TryCast<BaseMoveCommand>();
                if (move == null) return -1f;
                if (_orderLimitAt == -2)
                {
                    IntPtr k = Il2CppClassPointerStore<BaseMoveCommand>.NativeClassPtr;
                    IntPtr f = k == IntPtr.Zero ? IntPtr.Zero : IL2CPP.GetIl2CppField(k, "SpeedLimit");
                    if (f == IntPtr.Zero && k != IntPtr.Zero) f = IL2CPP.GetIl2CppField(k, "<SpeedLimit>k__BackingField");
                    _orderLimitAt = f == IntPtr.Zero ? -1 : (int)IL2CPP.il2cpp_field_get_offset(f);
                    Mod.Log.Msg($"Raw: BaseMoveCommand.SpeedLimit {(_orderLimitAt > 0 ? $"at 0x{_orderLimitAt:X}" : "not found — a group's common speed is not kept while towing")}.");
                }
                if (_orderLimitAt <= 0 || !Readable(move.Pointer + _orderLimitAt, 8)) return -1f;
                if (Marshal.ReadByte(move.Pointer + _orderLimitAt) == 0) return -1f;
                float v = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(move.Pointer + _orderLimitAt + 4));
                return float.IsNaN(v) || v <= 0f ? -1f : v;
            }
            catch { return -1f; }
        }

        // The text the game shows on a unit's label for a moment when it gets a critical hit, panics or its active
        // protection fires («IMMOBILIZED», «SHOCKED»…): LabelView.PopupText, driven by two numbers of the unit's
        // LabelDataComponent — PopupMessage (which text; 0 = none) and PopupTimer. The label pass shows it for 2 s, fades it
        // for 0.5 s and switches it off (LabelSystem.UpdateAliveLabels 0x487910); the game itself sets the two numbers
        // from outside that pass for the active protection (CounterMeasuresSystem.FireAPS 0x7ECDB0). A text of ours: the
        // message set to a number that is none of the game's, the timer to 0 — the game then fades and hides it by itself.
        internal const int PopupOurs = 100;
        static IntPtr LabelDataAt(Entity e)
        {
            Extras();
            if (!_popTimer.Ok || !_popMsg.Ok) return IntPtr.Zero;
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<LabelDataComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return IntPtr.Zero;
            var pool = pools[e.WorldId];
            return pool == null ? IntPtr.Zero : At(e.EntityId, pool._mapping, pool._components, _popTimer.Size);
        }

        // (re)starts the game's clock for a text of ours; false: no such unit label data — nobody would hide the text
        internal static bool PopupStart(Entity e)
        {
            var p = LabelDataAt(e);
            if (p == IntPtr.Zero) return false;
            Marshal.WriteInt32(p + _popMsg.At, PopupOurs);
            Marshal.WriteInt32(p + _popTimer.At, 0);
            return true;
        }

        // which text the label shows now: 0 none, PopupOurs ours, else one of the game's; −1 unknown
        internal static int PopupNow(Entity e)
        {
            var p = LabelDataAt(e);
            return p == IntPtr.Zero ? -1 : Marshal.ReadInt32(p + _popMsg.At);
        }

        // the unit's network part (a class component); null offline or before the unit is registered
        internal static NetworkUnitComponent NetUnit(Entity e)
        {
            var pools = Il2CppDefaultEcs.Internal.ComponentManager<NetworkUnitComponent>.Pools;
            if (pools == null || !e.IsAlive || e.WorldId < 0 || e.WorldId >= pools.Length) return null;
            var pool = pools[e.WorldId];
            if (pool == null) return null;
            var p = At(e.EntityId, pool._mapping, pool._components, IntPtr.Size);
            return p == IntPtr.Zero ? null : Obj<NetworkUnitComponent>(p);
        }

        // the number every client knows the unit by (ClientNetEntity.NetID); −1 offline or before the unit is registered
        internal static int NetId(Entity e)
        {
            var ne = NetUnit(e)?.NetEntity;
            return ne == null ? -1 : ne.NetID;
        }

        // an entity from its numbers (the label object's name has them: «Entity world:id.version»)
        internal static Entity Make(short world, int id, short version)
        {
            long bits = (ushort)version | ((long)(ushort)world << 16) | ((long)(uint)id << 32);   // Version 0x0, WorldId 0x2, EntityId 0x4
            Entity e = default;
            unsafe { *(long*)&e = bits; }
            return e;
        }

        static T Obj<T>(IntPtr at) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
        {
            IntPtr o = Marshal.ReadIntPtr(at);
            if (o == IntPtr.Zero || (o.ToInt64() & 7) != 0 || !Readable(o, 0x10)) return null;
            IntPtr want = Il2CppClassPointerStore<T>.NativeClassPtr, k = Marshal.ReadIntPtr(o);
            if (want == IntPtr.Zero) return null;
            for (int i = 0; i < 8 && k != IntPtr.Zero; i++)
            {
                if (k == want) return (T)Activator.CreateInstance(typeof(T), o);
                if ((k.ToInt64() & 7) != 0 || !Readable(k, 0x100)) return null;
                k = IL2CPP.il2cpp_class_get_parent(k);
            }
            return null;
        }

        static IntPtr At(int id, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int> map, Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase comps, int elementSize)
        {
            if (map == null || comps == null || id < 0 || id >= map.Length || elementSize <= 0) return IntPtr.Zero;
            int index = map[id];
            if (index < 0) return IntPtr.Zero;
            IntPtr arr = comps.Pointer;
            if (arr == IntPtr.Zero || index >= Marshal.ReadInt64(arr + 0x18)) return IntPtr.Zero;
            IntPtr p = arr + ArrayData + index * elementSize;
            return Readable(p, elementSize) ? p : IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MemInfo { public IntPtr Base, AllocBase; public uint AllocProtect; public ushort Partition; public IntPtr Size; public uint State, Protect, Type; }
        [DllImport("kernel32.dll")] static extern UIntPtr VirtualQuery(IntPtr address, out MemInfo info, UIntPtr length);

        // committed, readable (not guard / no access), and [p, p + len) inside one region
        static bool Readable(IntPtr p, int len)
        {
            long a = p.ToInt64();
            if (a < 0x10000 || a > 0x7FFFFFFEFFFFL) return false;
            if (VirtualQuery(p, out var m, (UIntPtr)Marshal.SizeOf<MemInfo>()) == UIntPtr.Zero) return false;
            if (m.State != 0x1000 || (m.Protect & 0xEE) == 0 || (m.Protect & 0x101) != 0) return false;
            return a + len <= m.Base.ToInt64() + m.Size.ToInt64();
        }
    }
}
