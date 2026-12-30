// Seeking on the game's own replay timeline (game 1.3.0). The game seeks only to checkpoints (ReplayService._points,
// built in Play 0x6D0F90); our records have none, so its slider could only go back to the start.
//   points:  after Play, a record with only the start point gets one every SeekStepSec, up to 1 s before the match end
//            (its End status) or the record end. The slider hint («jump to N min») and ⏮/⏭ use them.
//   seek:    ReplayPanel.Seek(ReplayPoint) 0x1A6090 (reached from a slider click via OnSeek 0x1A5FF0, ⏮ 0x1A5F50 and
//            ⏭ 0x1A5A00) is taken over for them. A slider click goes to the clicked time, ⏮/⏭ to the point. Behind the
//            current time the game first restarts the record from 0 (ReplayService.SetPoint(0), LiteReload); then the
//            record runs fast (NetworkRoomService.SetReplayPlaybackSpeed: replay clock and battle time together) up to
//            the wanted time under the game's «rewinding» window with the sound off, and the player's speed or pause
//            comes back (ReplayService.RequestedTimeSpeed), as at the end of the game's SetPoint.
//   stop:    the window covers the panel, so a click beside it (PopupService.OnBackdropClick 0x612D50, which closes a
//            window that allows it) stops the run where it is and gives back the speed. So does the window going away.
// Never hooked: ReplayService.SetPoint (returns a UniTask through a hidden pointer). A fake point never reaches it: its
// only callers are ReplayPanel.Seek and the developers' ReplayDebugMenu.
using System;
using System.Reflection;
using UnityEngine;
using GalaxyConnection = Il2CppGalaxyCoreLib.GalaxyConnection;
using ReplayService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayService;
using ReplayPoint = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayPoint;
using ReplayPanel = Il2Cpp.ReplayPanel;
using NetworkRoomService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService;
using RoomStatus = Il2CppNetworkCommon.Enums.RoomStatus;
using PopupService = Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Popup.PopupService;
using LoaderPopupParams = Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Popup.LoaderPopupParams;
using LoaderData = Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Popup.LoaderData;
using UiPopupLoader = Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Popup.UiPopupLoader;
using PointList = Il2CppSystem.Collections.Generic.List<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayPoint>;
using IPointList = Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayPoint>;
using IPointCount = Il2CppSystem.Collections.Generic.IReadOnlyCollection<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayPoint>;

namespace FreedomArrowReplay
{
    static class Seek
    {
        const int EndMarginMs = 1000;                   // stop this far before the match end: past it the game shows the results
        internal const float FrameBudget = 0.33f;       // game seconds per frame while running fast (≤ 10 battle steps of 33 ms)
        const float MaxSpeed = 64f;
        const string Title = "ui_popup_replay_rewinding_title";   // the game's own «rewinding» window title

        static ReplayService _svc;                      // the player that has our points
        static IntPtr _points;                          // the list we gave it
        static int _endMs;
        static float _clickPos; static int _clickFrame = -1;

        // the running seek (_target < 0: none)
        static double _target = -1, _from, _lastMs, _runFrom;
        static bool _rewind, _restarted, _userPaused, _muted, _popupTried, _saidPopup, _clicked, _saidEnd;
        static float _userSpeed, _set, _dt, _startT, _runT, _phaseT, _movedT, _textT;
        static int _frames, _runFrames;                 // all frames of this seek; frames since the run (re)started
        static UiPopupLoader _loader;                   // our window while it is up (null once we close it)
        static string _hint;
        static bool _hooked;

        internal static bool Running => _target >= 0;

        internal static int Hook(HarmonyLib.Harmony h)
        {
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            int n = 0;
            n += Mod.Patch(h, typeof(ReplayPanel).GetMethod("OnSeek", I, null, new[] { typeof(float) }, null), typeof(Seek), nameof(BeforeOnSeek), null);       // 0x1A5FF0
            int seek = Mod.Patch(h, typeof(ReplayPanel).GetMethod("Seek", I, null, new[] { typeof(ReplayPoint) }, null), typeof(Seek), nameof(BeforePanelSeek), null); // 0x1A6090
            _hooked = seek == 1;                        // without it our points would reach the game's SetPoint
            n += Mod.Patch(h, typeof(PopupService).GetMethod("OnBackdropClick", I, null, Type.EmptyTypes, null), typeof(Seek), nameof(BeforeBackdrop), null); // 0x612D50
            return n + seek;
        }

        // ---- points, after ReplayService.Play
        internal static void AddPoints(ReplayService svc)
        {
            if (svc == null) return;
            try
            {
                var cur = svc._points;
                if (cur != null && cur.Pointer == _points && _svc != null && _svc.Pointer == svc.Pointer) return;   // Play did nothing (busy)
                _svc = null; _points = IntPtr.Zero;
                if (!_hooked || !Mod.SeekOn.Value || svc.HasError || svc.Connection == null || cur == null) return;
                if (new IPointCount(cur.Pointer).Count != 1) return;           // a record with its own checkpoints
                var start = cur[0];
                int step = Math.Max(5, Math.Min(120, Mod.SeekStepSec.Value)) * 1000;
                int dur = svc.DurationMs;
                int end = EndLimit(svc, dur);
                if (start == null || end < step) return;
                var list = new PointList();
                list.Add(start);                                                 // the same object: the game's SetPoint looks for it
                int n = 0, t = step;
                for (; t <= end; t += step) list.Add(new ReplayPoint(++n, t));
                if (end - n * step >= 2000) list.Add(new ReplayPoint(++n, end)); // the furthest time
                var ro = list.AsReadOnly();
                svc._points = new IPointList(ro.Pointer);
                _svc = svc; _points = ro.Pointer; _endMs = end;
                Mod.Log.Msg($"Timeline: {n} points every {step / 1000} s, up to {Clock(end)}.");
            }
            catch (Exception e) { _svc = null; _points = IntPtr.Zero; Mod.Log.Warning("Timeline points: " + e.Message); }
        }

        // the first moment of the End status (the game's own list, GetRoomStatus 0x6D09B0), or the record end; minus the margin
        static int EndLimit(ReplayService svc, int dur)
        {
            int end = dur;
            try
            {
                if (svc.GetRoomStatus(dur) >= RoomStatus.End)
                {
                    int lo = 0, hi = dur;                                        // status at hi is End or later
                    while (hi - lo > 20) { int mid = lo + (hi - lo) / 2; if (svc.GetRoomStatus(mid) >= RoomStatus.End) hi = mid; else lo = mid; }
                    end = hi;
                }
            }
            catch (Exception e) { if (!_saidEnd) { _saidEnd = true; Mod.Log.Warning("Timeline end: " + e.Message); } }
            return end - EndMarginMs;
        }

        // ---- the panel
        static void BeforeOnSeek(float __0) { _clickPos = __0; _clickFrame = Time.frameCount; }

        static bool BeforePanelSeek(ReplayPanel __instance, ReplayPoint __0)
        {
            bool click = _clickFrame == Time.frameCount; _clickFrame = -1;
            var svc = _svc;
            if (svc == null || __0 == null) return true;
            bool ours = false;                          // a point we added: never to the game's SetPoint, it cannot start there
            try
            {
                if (svc.WasCollected) return true;
                var panelSvc = __instance._replayService;
                if (panelSvc == null || panelSvc.Pointer != svc.Pointer) return true;
                ours = __0.TimeMs != 0;
                if (!svc.CanSetPoint || svc.HasError) return !ours;             // the game does nothing then
                var conn = svc.Connection;
                if (conn == null) return !ours;
                double raw = click ? Math.Round(Mathf.Clamp01(_clickPos) * svc.DurationMs) : __0.TimeMs;
                double to = Math.Max(0, Math.Min(raw, _endMs));
                if (!ours && to < 1000) { Stop(false, "back to the start"); return true; }   // the game's own way
                __instance.ClearPreview();
                if (_target < 0 && raw > _endMs && _endMs < conn.ReplayTimeMs) return false;   // already past the furthest time
                Begin(svc, conn, to);
                return false;
            }
            catch (Exception e) { Mod.Log.Warning("Seek: " + e.Message); return !ours; }
        }

        // a click beside our window: the game closes it (we allow that), the run stops where it is
        static void BeforeBackdrop(PopupService __instance)
        {
            var l = _loader;
            if (_target < 0 || l == null) return;
            try
            {
                if (l.WasCollected || !l) return;
                var cur = __instance._currentPopup;
                if (cur != null && cur.Pointer == l.gameObject.Pointer) _clicked = true;
            }
            catch { }
        }

        static void Begin(ReplayService svc, GalaxyConnection conn, double to)
        {
            double now = conn.ReplayTimeMs;
            float t = Time.unscaledTime;
            if (_target < 0)
            {
                _userSpeed = svc.PlaybackSpeed; _userPaused = svc.IsPaused;
                _from = now; _startT = t; _frames = 0; _dt = 0f; _popupTried = false;
            }
            _clicked = false;
            _target = to; _set = -1f; _phaseT = t; _movedT = t; _lastMs = now; _runFrom = now; _runT = t; _runFrames = 0;
            _rewind = to + 500 < now;
            if (_rewind)
            {   // behind: the game restarts the record from 0 under its own window, then we run forward
                ClosePopup(); _popupTried = false; _restarted = false;
                Il2CppCysharp.Threading.Tasks.UniTaskExtensions.Forget(svc.SetPoint(0));
            }
            Mute(true);
        }

        // ---- every frame
        internal static void Update()
        {
            if (_target < 0) { if (_muted) Mute(false); return; }
            var svc = _svc;
            try
            {
                if (_clicked) { _loader = null; Stop(true, "stopped by a click"); return; }        // the game closes the window itself
                var l = _loader;
                if (!ReferenceEquals(l, null) && (l.WasCollected || !l)) { _loader = null; Stop(true, "the window was closed"); return; }   // Unity's == calls a destroyed one null
                if (svc == null || svc.WasCollected) { Stop(false, "replay closed"); return; }
                var conn = svc.Connection; var room = svc._roomService;
                if (conn == null || room == null || !room.IsReplay) { Stop(false, "replay closed"); return; }
                if (svc.HasError) { Stop(false, "replay error"); return; }
                if (svc.PlaybackSpeed != _userSpeed || svc.IsPaused != _userPaused) { Stop(false, "speed or pause pressed"); return; }
                float t = Time.unscaledTime;
                if (_rewind)
                {
                    if (svc.IsBusy) { _restarted = true; return; }
                    if (!_restarted) { if (t - _phaseT > 3f) Stop(true, "the record did not restart"); return; }
                    if (!conn.IsRecordPlaying) { if (t - _phaseT > 120f) Stop(true, "the record did not start"); return; }
                    _rewind = false; _set = -1f; _phaseT = t; _movedT = t; _lastMs = _runFrom = conn.ReplayTimeMs; _runT = t; _runFrames = 0;
                }
                if (svc.IsBusy) { Stop(false, "the game moved the record"); return; }
                if (svc.IsFinished || !conn.IsRecordPlaying) { Stop(false, "the record ended"); return; }   // the game holds its end
                if (_set > 0f && Math.Abs(conn.ReplayTimeSpeed - _set) > _set * 0.01f) { Stop(false, "speed changed"); return; }
                double now = conn.ReplayTimeMs;
                if (now >= _target - 1) { Stop(true, null); return; }
                if (now > _lastMs + 0.5) { _lastMs = now; _movedT = t; }
                else if (t - _movedT > 10f) { Stop(true, "no progress"); return; }

                if (t - _runT > 0.3f) ShowPopup(svc);                            // not for a step that ends at once
                if (t >= _textT) { _textT = t + 0.25f; SetText(Clock(now) + " / " + Clock(_target)); }

                // speed: about FrameBudget of game time per frame; slower near the target, so a long frame
                // (Time.deltaTime is capped at maximumDeltaTime) cannot carry the record far past it
                float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.004f, 0.5f);
                _dt = _dt <= 0f ? dt : _dt * 0.8f + dt * 0.2f;
                float s = Mathf.Clamp(FrameBudget / _dt, 1f, MaxSpeed);
                float left = (float)(_target - now);
                s = Mathf.Min(s, Mathf.Max(1f, left / (_dt * 1000f)));
                s = Mathf.Min(s, Mathf.Max(1f, (left + 500f) / (Mathf.Max(Time.maximumDeltaTime, 0.05f) * 1000f)));
                if (_set <= 0f || Math.Abs(s - _set) > _set * 0.05f) { room.SetReplayPlaybackSpeed(s); _set = s; }
                _frames++; _runFrames++;
            }
            catch (Exception e) { Stop(true, "error: " + e.Message); }
        }

        // restore: give back the player's speed or pause (not when the player or the game has just set it)
        static void Stop(bool restore, string why)
        {
            if (_target < 0) { ClosePopup(); Mute(false); return; }
            var svc = _svc; double to = _target;
            _target = -1; _rewind = false; _clicked = false;
            double at = -1;
            try
            {
                var conn = svc != null && !svc.WasCollected ? svc.Connection : null;
                if (conn != null) at = conn.ReplayTimeMs;
                var room = conn != null ? svc._roomService : null;
                if (restore && room != null) room.SetReplayPlaybackSpeed(svc.RequestedTimeSpeed);
            }
            catch (Exception e) { Mod.Log.Warning("Seek: speed not restored: " + e.Message); }
            ClosePopup(); Mute(false);
            float t = Time.unscaledTime, secs = t - _startT, run = t - _runT;
            double avg = at >= _runFrom && run > 0.05f ? (at - _runFrom) / 1000.0 / run : 0;
            string frames = _runFrames > 0 && run > 0.05f ? $"{_frames} frames, {run * 1000f / _runFrames:0} ms each while running" : $"{_frames} frames";
            if (why == null) Mod.Log.Msg($"Seek {Clock(_from)} → {Clock(to)}: {secs:0.0} s, running x{avg:0.0} on average, {frames}.");
            else Mod.Log.Msg($"Seek {Clock(_from)} → {Clock(to)} stopped at {(at >= 0 ? Clock(at) : "?")} after {secs:0.0} s ({frames}): {why}.");
        }

        // a new Play: nothing of the last replay is kept
        internal static void Reset() { Stop(false, "new replay"); _svc = null; _points = IntPtr.Zero; _saidEnd = false; }

        // ---- the window and the sound
        static void ShowPopup(ReplayService svc)
        {
            if (_popupTried) return;
            _popupTried = true;
            try
            {
                var popups = svc._popupService;
                if (popups == null) return;
                var p = new LoaderPopupParams();                                 // as the game's SetPoint does (0x6ECC1C),
                p.UseBlur = true; p.ForbidBackdropClick = false; p.SkipSoundOnCreate = true;   // but a click beside it closes it
                var data = new LoaderData(); data.TitleLocKey = Title;
                data.MessageLocKey = Title;                                      // without one Init hides the description line (0x6247A0)
                p.Data = data;
                _loader = popups.ShowPopup<UiPopupLoader, LoaderData>(p);
                _hint = Hint(_loader);
            }
            catch (Exception e) { _loader = null; if (!_saidPopup) { _saidPopup = true; Mod.Log.Warning("Seek window: " + e.Message); } }
        }

        static void SetText(string s)
        {
            try { if (_loader != null && !_loader.WasCollected && _loader) _loader.DescriptionText = _hint != null ? s + "\n" + _hint : s; } catch { }
        }

        static string Hint(UiPopupLoader l)
        {
            string lang = null;
            try { var loc = l != null ? l._localizationService : null; if (loc != null) lang = loc.CurrentLanguage; } catch { }
            bool ru = string.IsNullOrEmpty(lang) ? Application.systemLanguage == SystemLanguage.Russian : lang.Trim().ToLowerInvariant().StartsWith("ru");   // empty in some Russian games: then the language of Windows (29 Dec 2026)
            return ru ? "клик — стоп" : "click to stop";
        }

        static void ClosePopup()
        {
            var l = _loader; _loader = null;
            if (l == null) return;
            try
            {
                var svc = _svc;
                var popups = svc != null && !svc.WasCollected ? svc._popupService : null;
                if (!l.WasCollected && l && popups != null) popups.ClosePopup(l);
            }
            catch (Exception e) { Mod.Log.Warning("Seek window: " + e.Message); }
        }

        // Lateralus 18 Dec 2026 (#ai-ops thread 1583495618754519063, "queue it"): this is the only place FA mutes all game sound.
        // A failed unmute used to count as done, so the game could stay silent until a restart. Now _muted stays set until the
        // unmute succeeds: Update retries every frame and Release (scene change) tries once more. Only our own mute is undone.
        static int _muteFails;
        static void Mute(bool on)
        {
            if (on == _muted) return;
            try { Il2CppFMODUnity.RuntimeManager.MuteAllEvents(on); _muted = on; if (!on && _muteFails > 0) Mod.Log.Msg($"Seek sound: game sound back on after {_muteFails} failed tries."); if (!on) _muteFails = 0; }
            catch (Exception e) { if (on) _muted = false; else if (_muteFails++ < 3) Mod.Log.Warning("Seek sound: unmute failed, retrying every frame: " + e.Message); }
        }

        // scene change (replay closed, menu, battle): never leave the game muted by us
        internal static void Release() { if (_muted) { Mod.Log.Msg("Seek sound: scene change during a seek mute, unmuting."); Mute(false); } }

        internal static string Clock(double ms)
        {
            if (ms < 0) ms = 0;
            int s = (int)(ms / 1000);
            return (s / 60).ToString() + ":" + (s % 60).ToString("00");
        }
    }
}
