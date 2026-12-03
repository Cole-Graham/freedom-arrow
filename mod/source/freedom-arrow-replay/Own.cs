// The recording player's own units. What a unit's owner sends (unloading, shots, supply, synced values, the scenario's
// room messages when he runs it) does not come back to him, so the game's record of his match lacks it. While recording,
// those outgoing messages are copied into aa/own.bin; while that record plays, they are handed in again.
// Hooks (1.3.0, each one method at its own address): ClientNetEntity.SendMessage(byte, byte[] …) 0xCA1B70,
// ClientNetEntity.SendMessage(byte, INetworkSerrializeble …) 0xCA18D0 with MessRouteNetEntity.Serialize 0xC88720,
// EntityMessageBuffer.SendInFrame 0xC7CDF0, GalaxyConnection.SendToServer (7 args) 0xC8FEB0,
// GalaxyVars.<>c__DisplayClass4_0.<.ctor>b__1(byte[]) 0xCB1EA0.
// Playback: NetEntityManager.GetById → ClientNetEntity.CallOnInMessage / NetEntityManager.SyncVars, and
// NetworkRoomService.OnIncomingMessage for room messages.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ClientNetEntity = Il2CppGalaxyCoreLib.NetEntity.ClientNetEntity;
using EntityMessageBuffer = Il2CppGalaxyCoreCommon.InternalMessages.EntityMessageBuffer;
using GalaxyConnection = Il2CppGalaxyCoreLib.GalaxyConnection;
using INetworkSerrializeble = Il2CppGalaxyCoreCommon.INetworkSerrializeble;
using NetworkRoomService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService;

namespace FreedomArrowReplay
{
    static class Own
    {
        internal const string Entry = "aa/own.bin";
        const int Magic = 0x314F4141;                       // "AAO1"
        const int Room = -1;                                // entity id of a room message; -id-2 = synced values of entity id
        const byte Scenario = 0x51;
        const int DelayMs = 200;                            // own messages are stamped when sent, the rest of the record on arrival

        // ------------------------------------------------------------------------------------------------ recording
        static readonly object _lock = new object();
        static MemoryStream _stream; static BinaryWriter _writer;
        static DateTime _start;
        static int _count; static long _ticks;
        [ThreadStatic] static byte[] _tmp;

        internal static int Hook(HarmonyLib.Harmony h)
        {
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            int n = 0;
            foreach (var m in typeof(ClientNetEntity).GetMethods(I))
            {
                if (m.Name != "SendMessage") continue;
                var p = m.GetParameters();
                if (p.Length != 5 || p[0].ParameterType != typeof(byte)) continue;          // the 6-argument one is the library's own
                if (p[1].ParameterType == typeof(Il2CppStructArray<byte>)) n += Patch(h, m, nameof(BeforeSendBytes));
                else if (p[1].ParameterType == typeof(INetworkSerrializeble))
                {
                    var route = typeof(Il2CppGalaxyCoreCommon.InternalMessages.MessRouteNetEntity).GetMethod("Serialize", I, null, Type.EmptyTypes, null);
                    if (route == null) { Mod.Log.Warning("Own units: MessRouteNetEntity.Serialize not found."); continue; }
                    try
                    {
                        h.Patch(m, prefix: new HarmonyMethod(typeof(Own).GetMethod(nameof(BeforeSendObject), BindingFlags.Static | BindingFlags.NonPublic)),
                                   postfix: new HarmonyMethod(typeof(Own).GetMethod(nameof(AfterSendObject), BindingFlags.Static | BindingFlags.NonPublic)));
                        h.Patch(route, prefix: new HarmonyMethod(typeof(Own).GetMethod(nameof(BeforeRoute), BindingFlags.Static | BindingFlags.NonPublic)));
                        n++;
                    }
                    catch (Exception e) { Mod.Log.Warning("Own units: hook failed (object message): " + e.Message); }
                }
            }
            n += Patch(h, typeof(EntityMessageBuffer).GetMethod("SendInFrame", I), nameof(BeforeSendInFrame));
            MethodInfo toServer = null;
            foreach (var m in typeof(GalaxyConnection).GetMethods(I)) if (m.Name == "SendToServer" && m.GetParameters().Length == 7) toServer = m;
            n += Patch(h, toServer, nameof(BeforeSendToServer));
            MethodInfo vars = null;
            try
            {
                var closure = typeof(Il2CppGalaxyCoreLib.NetEntity.GalaxyVars).GetNestedType("__c__DisplayClass4_0", BindingFlags.Public | BindingFlags.NonPublic);
                _closureEntity = closure != null ? closure.GetProperty("netEntity", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
                if (closure != null && _closureEntity != null)
                    foreach (var m in closure.GetMethods(I)) { var p = m.GetParameters(); if (m.Name.Contains("b__1") && p.Length == 1 && p[0].ParameterType == typeof(Il2CppStructArray<byte>)) vars = m; }
            }
            catch { }
            n += Patch(h, vars, nameof(BeforeSendVars));
            return n;
        }

        static int Patch(HarmonyLib.Harmony h, MethodInfo m, string prefix)
        {
            if (m == null) { Mod.Log.Warning("Own units: a hook was not found (" + prefix + ")."); return 0; }
            try { h.Patch(m, prefix: new HarmonyMethod(typeof(Own).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic))); return 1; }
            catch (Exception e) { Mod.Log.Warning("Own units: hook failed (" + prefix + "): " + e.Message); return 0; }
        }

        static void BeforeSendBytes(ClientNetEntity __instance, byte __0, Il2CppStructArray<byte> __1)
        {
            if (_writer == null) return;
            try { Add(__instance.NetID, __0, __1); } catch (Exception e) { HookFailed(e); }
        }

        // an object message: remember whose and which, take its bytes when the game wraps them (not serialised twice)
        [ThreadStatic] static bool _pending; [ThreadStatic] static int _pendingId; [ThreadStatic] static byte _pendingCode;

        static void BeforeSendObject(ClientNetEntity __instance, byte __0)
        {
            if (_writer == null) return;
            try { _pendingId = __instance.NetID; _pendingCode = __0; _pending = true; } catch { _pending = false; }
        }

        static void AfterSendObject() { _pending = false; }

        static void BeforeRoute(Il2CppGalaxyCoreCommon.InternalMessages.MessRouteNetEntity __instance)
        {
            if (!_pending) return;
            _pending = false;
            try { if (_writer != null && __instance.NetId == _pendingId) Add(_pendingId, _pendingCode, __instance.Data); } catch (Exception e) { HookFailed(e); }
        }

        static void BeforeSendInFrame(EntityMessageBuffer __instance, byte __0, Il2CppStructArray<byte> __2, bool __5)
        {
            if (_writer == null || __5) return;                                           // __5: an RPC, the game sends none
            try { Add(__instance.EntityId, __0, __2); } catch (Exception e) { HookFailed(e); }
        }

        static PropertyInfo _closureEntity;
        static void BeforeSendVars(object __instance, Il2CppStructArray<byte> __0)
        {
            if (_writer == null || __0 == null || __instance == null) return;
            try
            {
                var entity = _closureEntity.GetValue(__instance) as ClientNetEntity;
                int id = entity != null ? entity.NetID : 0;
                if (id > 0) Add(-id - 2, 0, __0);
            }
            catch (Exception e) { HookFailed(e); }
        }

        // internalCode 1 = to the room, code 0x51 = scenario data
        static void BeforeSendToServer(GalaxyConnection __instance, byte __0, byte __1, Il2CppStructArray<byte> __2)
        {
            if (_writer == null || __0 != 1 || __1 != Scenario || __2 == null) return;
            try { if (__instance.Pointer == Recorder.Connection) Add(Room, __1, __2); } catch (Exception e) { HookFailed(e); }
        }

        static int _hookFails;
        static void HookFailed(Exception e)
        {
            int n = System.Threading.Interlocked.Increment(ref _hookFails);
            if (n == 1) Mod.Log.Warning("Own units: a send hook failed: " + e);
            if (n == 50) { lock (_lock) { _writer = null; } Mod.Log.Warning("Own units: 50 failures, off for this match."); }
        }

        static void Add(int netId, byte code, Il2CppStructArray<byte> data)
        {
            long t0 = Stopwatch.GetTimestamp();
            int n = data != null ? data.Length : 0;
            var tmp = _tmp;
            if (tmp == null || tmp.Length < n) _tmp = tmp = new byte[Math.Max(256, n * 2)];
            if (n > 0) Marshal.Copy(IntPtr.Add(data.Pointer, 4 * IntPtr.Size), tmp, 0, n);   // il2cpp array: data after the 0x20 header
            lock (_lock)
            {
                var w = _writer;
                if (w == null) return;
                double ms = (DateTime.UtcNow - _start).TotalMilliseconds;                  // the clock of the game's record
                w.Write(ms <= 0 ? 0 : ms >= int.MaxValue ? int.MaxValue : (int)ms);
                w.Write(netId); w.Write(code); w.Write(n);
                if (n > 0) w.Write(tmp, 0, n);
                _count++;
                _ticks += Stopwatch.GetTimestamp() - t0;
            }
        }

        internal static void Begin(DateTime start)
        {
            if (!Mod.OwnUnits.Value) return;
            lock (_lock)
            {
                _stream = new MemoryStream(); _writer = new BinaryWriter(_stream);
                _writer.Write(Magic);
                _start = start; _count = 0; _ticks = 0; _hookFails = 0;
            }
        }

        // the bytes for the zip (null = nothing to save)
        internal static byte[] End()
        {
            lock (_lock)
            {
                if (_writer == null) return null;
                _writer.Flush();
                var bytes = _count > 0 ? _stream.ToArray() : null;
                Mod.Log.Msg($"Own units: {_count} messages, {(bytes != null ? bytes.Length / 1024.0 : 0):0} KB, {_ticks * 1000.0 / Stopwatch.Frequency:0.0} ms.");
                _writer = null; _stream = null;
                return bytes;
            }
        }

        // ------------------------------------------------------------------------------------------------- playback
        static int[] _time, _id; static byte[] _code; static byte[][] _data;
        static int _next; static double _prev = -1;
        static int _ok, _missing, _failed, _roomOk, _varsOk, _skipped;
        static readonly Dictionary<byte, int> _failedBy = new Dictionary<byte, int>();

        internal static bool Loaded => _time != null;
        internal static bool SkipPause;                 // scenario pause nodes are left out (only when Pause.cs is not hooked)

        internal static void Load(string path)
        {
            Unload();
            try
            {
                using (var zip = ZipFile.OpenRead(path))
                {
                    var e = zip.GetEntry(Entry);
                    if (e == null) return;
                    using (var ms = new MemoryStream())
                    {
                        using (var s = e.Open()) s.CopyTo(ms);
                        ms.Position = 0;
                        var r = new BinaryReader(ms);
                        if (ms.Length < 4 || r.ReadInt32() != Magic) { Mod.Log.Warning("Own units: " + Entry + " is not ours, skipped."); return; }
                        var time = new List<int>(); var id = new List<int>(); var code = new List<byte>(); var data = new List<byte[]>();
                        while (ms.Position + 13 <= ms.Length)
                        {
                            int t = r.ReadInt32(), netId = r.ReadInt32(); byte c = r.ReadByte(); int n = r.ReadInt32();
                            if (n < 0 || ms.Position + n > ms.Length) break;
                            time.Add(t); id.Add(netId); code.Add(c); data.Add(r.ReadBytes(n));
                        }
                        _time = time.ToArray(); _id = id.ToArray(); _code = code.ToArray(); _data = data.ToArray();
                    }
                }
                Mod.Log.Msg($"Own units: {_time.Length} messages in this record.");
            }
            catch (Exception e) { Unload(); Mod.Log.Warning("Own units: could not read " + Entry + ": " + e.Message); }
        }

        internal static void Unload()
        {
            if (_time != null && (_ok + _missing + _failed + _skipped) > 0) Report();
            _time = null; _id = null; _code = null; _data = null;
            _next = 0; _prev = -1; _ok = _missing = _failed = _roomOk = _varsOk = _skipped = 0; _failedBy.Clear();
        }

        static void Report()
        {
            string by = "";
            foreach (var kv in _failedBy) by += " code " + kv.Key + ": " + kv.Value + ";";
            Mod.Log.Msg($"Own units: handed over {_ok} (room: {_roomOk}, values: {_varsOk}), entity not there {_missing}, failed {_failed}, left out {_skipped}{(by.Length > 0 ? " (" + by.Trim() + ")" : "")}.");
        }

        // A scenario pause node (room code 0x51: field 1 = 50 Node, field 2 = node message whose field 1 = NodeType 3 Pause).
        // In a replay the game routes it to the player itself (NodePause → SetGameOnPause → TimeSpeedSystem.SetPause →
        // ReplayService.SetPaused), so the replay clock stops and the resume, further on in this file, never comes.
        // Since 0.7.0 ScenarioPause turns it into a battle pause and it is handed over like any room message; it is left
        // out only if those hooks are missing.
        static bool IsPauseNode(byte code, byte[] d)
        {
            if (code != Scenario || d == null) return false;
            int i = 0, end = d.Length; long scenarioCode = 0; int innerAt = -1, innerEnd = 0;
            while (i < end && ReadField(d, ref i, end, out int f, out long v, out int at, out int len))
            {
                if (f == 1) scenarioCode = v;
                else if (f == 2 && at >= 0) { innerAt = at; innerEnd = at + len; }
            }
            if (scenarioCode != 50 || innerAt < 0) return false;
            long nodeType = 0;                                                    // NodeType Default (0) is not written
            for (i = innerAt; i < innerEnd && ReadField(d, ref i, innerEnd, out int f, out long v, out _, out _);) if (f == 1) nodeType = v;
            return nodeType == 3;
        }

        // one protobuf field: varint value in v, or bytes at [at, at + len)
        static bool ReadField(byte[] d, ref int i, int end, out int field, out long v, out int at, out int len)
        {
            field = 0; v = 0; at = -1; len = 0;
            if (!ReadVarint(d, ref i, end, out long key)) return false;
            field = (int)(key >> 3);
            switch ((int)(key & 7))
            {
                case 0: return ReadVarint(d, ref i, end, out v);
                case 1: i += 8; return i <= end;
                case 5: i += 4; return i <= end;
                case 2:
                    if (!ReadVarint(d, ref i, end, out long n) || n < 0 || i + n > end) return false;
                    at = i; len = (int)n; i += len; return true;
                default: return false;
            }
        }

        static bool ReadVarint(byte[] d, ref int i, int end, out long v)
        {
            v = 0;
            for (int s = 0; s < 64 && i < end; s += 7)
            {
                byte b = d[i++];
                v |= (long)(b & 0x7F) << s;
                if ((b & 0x80) == 0) return true;
            }
            return false;
        }

        // every frame while the record plays
        internal static void Pump(GalaxyConnection conn, NetworkRoomService room)
        {
            if (_time == null || conn == null || !conn.IsRecordPlaying) return;      // not while the battle loads or restarts
            double now = conn.ReplayTimeMs;
            if (now + 1.0 < _prev)
            {   // the record went back to its start: begin again from the new clock
                Report(); _next = 0; _ok = _missing = _failed = _roomOk = _varsOk = _skipped = 0; _failedBy.Clear();
                _prev = now;
                return;
            }
            double upTo = _prev - DelayMs;            // one frame behind what the game has taken in, and a ping later
            _prev = now;
            if (_next >= _time.Length || _time[_next] > upTo) return;
            var api = conn.Api; var mgr = api != null ? api.NetEntity : null;
            if (mgr == null) return;
            while (_next < _time.Length && _time[_next] <= upTo)
            {
                int i = _next++;
                try
                {
                    if (_id[i] <= -2)
                    {
                        int netId = -_id[i] - 2;
                        if (mgr.GetById(netId) == null) { _missing++; continue; }
                        mgr.SyncVars(netId, (Il2CppStructArray<byte>)_data[i]);
                        _ok++; _varsOk++;
                        continue;
                    }
                    if (_id[i] == Room)
                    {
                        if (room == null) { _missing++; continue; }
                        if (SkipPause && IsPauseNode(_code[i], _data[i])) { _skipped++; continue; }   // would pause the replay itself
                        room.OnIncomingMessage(_code[i], (Il2CppStructArray<byte>)_data[i]);
                        _ok++; _roomOk++;
                        continue;
                    }
                    var entity = mgr.GetById(_id[i]);
                    if (entity == null) { _missing++; continue; }
                    entity.CallOnInMessage(_code[i], (Il2CppStructArray<byte>)_data[i]);
                    _ok++;
                }
                catch (Exception e)
                {
                    _failed++;
                    _failedBy.TryGetValue(_code[i], out int k); _failedBy[_code[i]] = k + 1;
                    if (_failed <= 3) Mod.Log.Warning($"Own units: message code {_code[i]} for entity {_id[i]} at {_time[i]} ms was not taken: {e.Message}");
                }
            }
        }
    }
}
