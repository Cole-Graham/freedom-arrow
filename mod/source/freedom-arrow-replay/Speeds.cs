// Faster speeds on the game's own replay panel (game 1.3.0). Its ⏪/⏩ (ReplayPanel.ChangeSpeed 0x1A4D90) take the next
// value of the static list ReplayPanel.Speeds (5 values, set in its .cctor 0x1A6720) around ReplayService.PlaybackSpeed;
// ReplayService.SetPlaybackSpeed has no upper limit. Here the list gets doublings up to MaxSpeed (x8, x16).
// Above the game's own top speed the record runs as fast as the computer keeps up with, up to the chosen one: at most
// Seek.FrameBudget of game time per frame (the game steps the battle in 33 ms steps with no cap per frame, so a slow
// frame would make the next one slower). The panel keeps showing the chosen speed. Only NetworkRoomService
// .SetReplayPlaybackSpeed is used (as Seek), so the player's choice (PlaybackSpeed) stays as it is.
// Also while a replay is on screen: FlatIncomeMod's map-notes pencil is put away (nobody to write notes to there).
using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using ReplayPanel = Il2Cpp.ReplayPanel;
using ReplayService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayService;

namespace FreedomArrowReplay
{
    static class Speeds
    {
        static float _gameMax = -1f;                    // the game's own top speed (from its list)
        static float _checkAt;
        static float _dt, _set = -1f;
        static bool _hold; static float _holdWant; static bool _holdPaused;   // the game set its own speed: leave it
        static float _lastWant = -1f; static bool _lastPaused;             // the player's last choice
        static IntPtr _ours;                            // our list, once it is in
        static bool _listSaid, _limitFailSaid, _limitSaid;
        static double _logMs = -1; static float _logT;
        static GameObject _pencil; static float _pencilAt;

        // every frame (cheap): the list once a second while a replay is on screen, then the speed limit
        internal static void Update(ReplayService svc)
        {
            if (!OnScreen(svc)) { _set = -1f; _pencil = null; return; }      // live matches and menus: nothing
            float now = Time.unscaledTime;
            if (now >= _checkAt) { _checkAt = now + 1f; List(); Pencil(now); }
            Limit(svc);
        }

        static bool OnScreen(ReplayService svc)
        {
            try
            {
                if (svc == null || svc.WasCollected) return false;
                var room = svc._roomService;
                return svc.Connection != null && room != null && room.IsReplay;
            }
            catch { return false; }
        }

        internal static void NewReplay() { _set = -1f; _dt = 0f; _hold = false; _lastWant = -1f; _limitSaid = false; _limitFailSaid = false; _logMs = -1; }

        // the game's list (x0.25 … x4, written only by its .cctor) + doublings up to MaxSpeed, once
        static void List()
        {
            try
            {
                var cur = ReplayPanel.Speeds;
                if (cur == null || cur.Length == 0) return;                   // the panel's class is not set up yet
                if (_ours != IntPtr.Zero && cur.Pointer == _ours) return;      // ours is in
                float top = cur[cur.Length - 1];
                int max = Math.Max(1, Math.Min(32, Mod.MaxSpeed.Value));
                _gameMax = top;
                if (max < top * 2f - 0.01f) { _ours = cur.Pointer; return; }  // nothing to add
                var list = new List<float>();
                for (int i = 0; i < cur.Length; i++) list.Add(cur[i]);
                for (float s = top * 2f; s <= max + 0.01f; s *= 2f) list.Add(s);
                var arr = new Il2CppStructArray<float>(list.Count);
                for (int i = 0; i < list.Count; i++) arr[i] = list[i];
                ReplayPanel.Speeds = arr;
                _ours = arr.Pointer;
                var text = new List<string>();
                foreach (var s in list) text.Add("x" + s.ToString("0.##", CultureInfo.InvariantCulture));
                Mod.Log.Msg("Replay speeds: " + string.Join(" ", text) + ".");
            }
            catch (Exception e) { if (!_listSaid) { _listSaid = true; Mod.Log.Warning("Replay speeds: " + e.Message); } }
        }

        // above the game's top speed: no more than FrameBudget of game time per frame
        static void Limit(ReplayService svc)
        {
            try
            {
                if (_gameMax <= 0f || Seek.Running) { _set = -1f; _hold = false; return; }
                float want = svc.PlaybackSpeed; bool paused = svc.IsPaused;
                if (Math.Abs(want - _lastWant) > 0.001f || paused != _lastPaused) { _lastWant = want; _lastPaused = paused; _set = -1f; }   // the player's own change: the game set that speed
                if (_hold)
                {   // until the player picks a speed or pause again
                    if (Math.Abs(want - _holdWant) < 0.001f && paused == _holdPaused) return;
                    _hold = false; _set = -1f;
                }
                if (want <= _gameMax + 0.01f || paused || svc.IsBusy) { _set = -1f; _logMs = -1; return; }
                var conn = svc.Connection; var room = svc._roomService;
                if (conn == null || room == null || !conn.IsRecordPlaying || room.EndMatchStatistic != null) { _set = -1f; return; }
                float cur = conn.ReplayTimeSpeed;
                if (_set > 0f && Math.Abs(cur - _set) > _set * 0.01f)
                {   // not ours: the game set it (leaving the replay sets 0 and loads the hangar) — never undo that
                    _hold = true; _holdWant = want; _holdPaused = paused; _set = -1f;
                    return;
                }
                // a slow frame counts at once, a fast one slowly: after a scenario pause the battle does not start at full speed
                float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.004f, 0.5f);
                _dt = _dt <= 0f || dt > _dt ? dt : _dt * 0.9f + dt * 0.1f;
                float s = Mathf.Clamp(Seek.FrameBudget / _dt, _gameMax, want);
                if (_set <= 0f || Math.Abs(s - cur) > s * 0.05f) { room.SetReplayPlaybackSpeed(s); _set = s; }
                Report(conn.ReplayTimeMs, want);
            }
            catch (Exception e) { _set = -1f; if (!_limitFailSaid) { _limitFailSaid = true; Mod.Log.Warning("Replay speed: " + e.Message); } }
        }

        // once a minute while a faster speed is on: how fast the record really ran
        static void Report(double ms, float want)
        {
            float now = Time.unscaledTime;
            if (_logMs < 0 || ms < _logMs) { _logMs = ms; _logT = now; return; }
            if (now - _logT < 60f) return;
            double x = (ms - _logMs) / 1000.0 / (now - _logT);
            if (!_limitSaid || x < want * 0.9) Mod.Log.Msg($"Replay x{want:0.##}: ran x{x:0.0} over the last {now - _logT:0} s ({_dt * 1000f:0} ms per frame).");
            _limitSaid = true; _logMs = ms; _logT = now;
        }

        // FlatIncomeMod's pencil hangs alone at the screen edge in the observer's HUD of a replay
        static void Pencil(float now)
        {
            try
            {
                if (_pencil != null && _pencil.WasCollected) _pencil = null;
                if (_pencil == null)
                {
                    if (now < _pencilAt) return;
                    _pencilAt = now + 5f;                                     // a scene search: not every second
                    _pencil = GameObject.Find("FlatIncomeMod_NoteButton");
                    if (_pencil == null) return;
                }
                if (_pencil.activeSelf) _pencil.SetActive(false);
            }
            catch { _pencil = null; }
        }
    }
}
