// Scenario pause in a replay (game 1.3.0). A scenario Pause node (NodePause.OnActivated 0x528AB0 → EcsEventBus
// SetGameOnPause → TimeSpeedSystem.SetPause 0x7E0B90) in a replay room goes to ReplayService.SetPaused: the replay clock
// stops (ReplayTimeSpeed 0) and the node that ends the pause, further on in the record, never comes. It does so for every
// record: the node comes in the stream (codes 50 and 51) or from aa/own.bin.
// Here, in a replay room only, such a node pauses the battle and not the clock, as in the match and in 1.2.2:
// GameSessionContext.IsPaused, the same switch the game's replay uses while the status is not InProcess
// (NetworkRoomService.UpdateReplayGameTime 0x6CBC50, which is kept from undoing it). ReplayPlayback.Tick 0xC96FE0 goes on
// Time.deltaTime × replay speed; nothing in the game sets Time.timeScale, and IsPaused only reaches the ECS and the HUD.
// The panel's ▶/❚❚ call ReplayService.SetPaused directly (0x1A5AC0/0x1A5A90) and are not touched.
// Hooks (each one method at its own address, void, no struct arguments): NodePause.OnActivated() prefix + postfix,
// TimeSpeedSystem.SetPause(bool) prefix, NetworkRoomService.UpdateReplayGameTime() postfix.
using System;
using System.Reflection;
using GalaxyConnection = Il2CppGalaxyCoreLib.GalaxyConnection;
using GameSessionContext = Il2CppBrokenArrow.Client.Ecs.Configs.GameSessionContext;
using NetworkRoomService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService;
using NodePause = Il2CppBrokenArrow.ScriptEngine.Nodes.Gameplay.NodePause;
using ReplayService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayService;
using TimeSpeedSystem = Il2CppBrokenArrow.Client.Ecs.Configs.TimeSpeed.Systems.TimeSpeedSystem;

namespace FreedomArrowReplay
{
    static class ScenarioPause
    {
        internal static bool Ready;                     // all hooks in: otherwise Own leaves the pause node out (0.6.2)
        static bool _inNode;                            // SetPause is called from a Pause node right now
        static bool _on;                                // the battle is held by a scenario pause in this replay
        static GameSessionContext _session;
        static ReplayService _replay;                   // the player whose battle is held
        static double _last = -1;
        static int _said;

        internal static int Hook(HarmonyLib.Harmony h)
        {
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            int n = 0;
            n += Mod.Patch(h, typeof(NodePause).GetMethod("OnActivated", I, null, Type.EmptyTypes, null), typeof(ScenarioPause), nameof(BeforeNode), nameof(AfterNode));   // 0x528AB0
            n += Mod.Patch(h, typeof(TimeSpeedSystem).GetMethod("SetPause", I, null, new[] { typeof(bool) }, null), typeof(ScenarioPause), nameof(BeforeSetPause), null); // 0x7E0B90
            n += Mod.Patch(h, typeof(NetworkRoomService).GetMethod("UpdateReplayGameTime", I, null, Type.EmptyTypes, null), typeof(ScenarioPause), null, nameof(AfterGameTime)); // 0x6CBC50
            Ready = n == 3;
            return n;
        }

        static void BeforeNode() { _inNode = true; }
        static void AfterNode() { _inNode = false; }

        // live match (no replay service) and anything that is not a Pause node: the game's own way
        static bool BeforeSetPause(TimeSpeedSystem __instance, bool __0)
        {
            if (!_inNode) return true;
            try
            {
                var svc = __instance._replayService;
                if (svc == null) return true;
                var session = __instance._gameSessionContext;
                if (session == null) return false;                              // nothing to hold; the clock goes on
                _session = session; _replay = svc; _on = __0; _last = -1;
                if (__0) session.IsPaused = true;
                else
                {
                    var room = svc._roomService;
                    if (room != null) room.UpdateReplayGameTime();              // the game's own state for speed and status
                    else session.IsPaused = false;
                }
                if (_said++ < 20) Mod.Log.Msg($"Replay: scenario pause {(__0 ? "on" : "off")} at {Clock(svc)}.");
                return false;
            }
            catch (Exception e) { Mod.Log.Warning("Scenario pause in the replay: " + e.Message); return true; }
        }

        // speed, pause and status changes recompute IsPaused: keep the battle held while the scenario pause is on
        static void AfterGameTime(NetworkRoomService __instance)
        {
            if (!_on) return;
            try
            {
                var s = _session;
                if (s != null && !s.WasCollected && __instance.IsReplay && !s.IsPaused) s.IsPaused = true;
            }
            catch { }
        }

        // every frame: the replay ended, restarts or went back to its start → the record brings its pause state again
        internal static void Update(ReplayService svc)
        {
            _inNode = false;                            // OnActivated threw before its postfix: never carried into a later SetPause
            if (!_on) return;
            try
            {
                if (_replay != null) svc = _replay;
                GalaxyConnection conn = svc != null && !svc.WasCollected ? svc.Connection : null;
                if (conn == null || svc.IsBusy) { Reset(); return; }
                double now = conn.ReplayTimeMs;
                if (_last >= 0 && now + 1.0 < _last) { Reset(); return; }
                _last = now;
            }
            catch { Reset(); }
        }

        internal static void Reset() { _on = false; _inNode = false; _session = null; _replay = null; _last = -1; }

        internal static void NewReplay() { Reset(); _said = 0; }

        static string Clock(ReplayService svc)
        {
            try { var c = svc.Connection; return c != null ? Seek.Clock(c.ReplayTimeMs) : "?"; } catch { return "?"; }
        }
    }
}
