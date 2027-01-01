// The measuring part of the smoke test map (Virgil V785, V790, V791): how long from the order to a standing cloud, how many shells, how far off, one point against a wall. Runs only in a scenario whose name starts with "FA TEST Smoke"
// (maps/scenarios/test_smoke.py), offline, with the same order the bots give (Smoke in CommanderAdvance.cs). Nothing is patched: the clouds are read from the game's own list (SmokeHelper._allMapSmokes) five times a second.
// Every kind of gun has a lane of its own and fires west at 500, 1,000, 1,500 and 2,000 m, each time the one with the most smoke shells left: 3 shells on a point, 3 as a wall of 160 m, 3 as a wall of 320 m (80 and 160 units; 1 unit = 2 m), one shell (the salvo is cut after so many). Log: FA_SMOKE_TEST
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
namespace FreedomArrow;

internal static partial class Commander
{
    const float TestEach = 52f; static readonly float[] testFar = { 250f, 500f, 750f, 1000f }; static readonly string[] testHow = { "3 on a point", "wall of 160 m", "wall of 320 m", "1 shell" };
    sealed class SmokeLane { public readonly List<int> Guns = new(); public int Gun, Had, Last, Cut; public string Name = ""; public Vector3 At, From, To; public bool Ordered; public float FirstShot = -1f, LastShot = -1f; public readonly List<(IntPtr id, Vector3 at, float born, float full, float gone, float off, float radius)> Clouds = new(); }
    // who sees whom through the cloud (Virgil V802 1): an enemy vehicle stands on the 1,000 m target of the first lane, ours in a row towards it. From what distances he is seen, and sees them, before the cloud and while it is full
    static readonly List<int> eyesOn = new(); static int testFoe; static readonly SortedSet<int> seeBefore = new(), seeIn = new(), seenBefore = new(), seenIn = new();
    static bool SeesIt(int who, int whom) { try { var set = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components.FogOfWarComponent>(entByUid[whom]).VisibleTo; return set != null && set.Contains(entByUid[who]); } catch { return false; } }
    static void Look(SmokeLane x, bool full, float since)
    {
        if (testFoe == 0 || Flat(PosOf(testFoe), x.At) > 30f) return; foreach (int o in eyesOn) { int m = (int)(2f * Flat(PosOf(o), PosOf(testFoe)) / 10f) * 10; if (SeesIt(o, testFoe)) { if (full) seeIn.Add(m); else if (since < 2f) seeBefore.Add(m); } if (SeesIt(testFoe, o)) { if (full) seenIn.Add(m); else if (since < 2f) seenBefore.Add(m); } }
    }
    static IntPtr testScene; static float testNext, testBegan = -1f, testAt; static int testJob = -1; static bool testOff; static Bot testBot; static readonly List<SmokeLane> lanes = new();
    static void TestLog(string s) => MelonLoader.MelonLogger.Msg("FA_SMOKE_TEST " + s);
    internal static void SmokeTestTick()
    {
        float now = Time.unscaledTime; if (testOff || now < testNext) return; testNext = now + (testScene == IntPtr.Zero ? 2f : 0.2f);
        try
        {
            GameServices.TryGetService<ScenarioController>(out var s, false); if (s == null || !s.Loaded || s._unloaded || !System.IO.Path.GetFileName((s.ScenarioData?.FileName ?? "").Replace('\\', '/')).StartsWith("FA TEST Smoke")) { testScene = IntPtr.Zero; return; }
            var bus = s._eventBus; var me = s._gameSession?.CurrentPlayer; if (bus == null || me == null) return; try { if (bus.Gameplay.GetGameOnPause.Invoke()) return; } catch { return; }
            if (testScene != s.Pointer) { testScene = s.Pointer; testBegan = now; testJob = -1; lanes.Clear(); testBot = new Bot { P = me, Uid = me.UID, TeamUid = me.TeamUid, Side = me.TeamSide.ToString() }; TestLog("scenario runs, the first order comes after 15 s"); return; }
            if (now - testBegan < 15f || testJob >= testFar.Length * testHow.Length) return;
            if (testJob >= 0) { Watch(bus, now); if (now - testAt < TestEach) return; Result(); }
            testJob++; if (testJob >= testFar.Length * testHow.Length) { TestLog("DONE"); return; }
            ReadState(); NextJob(bus, s, now);
        }
        catch (Exception e) { testOff = true; TestLog("stopped: " + (e.InnerException ?? e)); }
    }
    static void NextJob(EcsEventBus bus, ScenarioController s, float now)
    {
        if (lanes.Count == 0)
        {
            var q = new CountUnitsData { WithPlayerUID = testBot.Uid, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true }; var l = new List<int>(); var r = bus.Gameplay.CountUnits.Invoke(ref q); if (r != null) foreach (var x in r) l.Add(x);
            foreach (var g in l.Where(u => PosOf(u) != Vector3.zero && SmokeRounds(bus, u) > 0).GroupBy(TestName).OrderBy(g => g.Average(u => PosOf(u).z))) { var x = new SmokeLane { Name = g.Key }; x.Guns.AddRange(g); lanes.Add(x); }
            eyesOn.Clear(); eyesOn.AddRange(l.Where(u => PosOf(u) != Vector3.zero && !lanes.Any(x => x.Guns.Contains(u)))); testFoe = lanes.Count == 0 ? 0 : entByUid.Keys.Where(u => !l.Contains(u) && Flat(PosOf(u), PosOf(lanes[0].Guns[0]) - new Vector3(500f, 0f, 0f)) < 40f).FirstOrDefault(); if (testFoe == 0) TestLog("no enemy on the 1,000 m target: who sees whom is not measured");
            TestLog($"{l.Count} units, {lanes.Count} with smoke shells: {string.Join(", ", lanes.Select(x => $"{x.Guns.Count} {x.Name} at z {PosOf(x.Guns[0]).z:0} with {string.Join("+", x.Guns.Select(u => SmokeRounds(bus, u)))}"))}"); if (lanes.Count == 0) { testJob = 999; return; }
        }
        testAt = now; float far = testFar[testJob / testHow.Length]; string how = testHow[testJob % testHow.Length];
        foreach (var x in lanes)
        {
            x.Gun = x.Guns.OrderByDescending(u => SmokeRounds(bus, u)).First(); var p = PosOf(x.Gun); x.Clouds.Clear(); x.FirstShot = x.LastShot = -1f; x.Cut = how == "1 shell" ? 1 : 3; x.Ordered = false; if (p == Vector3.zero) continue; x.Had = x.Last = SmokeRounds(bus, x.Gun);
            x.At = p - new Vector3(far, 0f, 0f); var across = new Vector3(0f, 0f, how == "wall of 320 m" ? 80f : how == "wall of 160 m" ? 40f : 0f); x.From = x.At - across; x.To = x.At + across;
            if (x.Had > 0) { Smoke(bus, testBot, x.Gun, x.From, x.To, DurationEnum.Short, now); x.Ordered = true; }
        }
        TestLog($"job {testJob + 1} of {testFar.Length * testHow.Length}: {how} at {2f * far:0} m");
    }
    static string TestName(int u) { try { return NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(entByUid[u])?.UnitData?.HUDName?.Trim() ?? "?"; } catch { return "?"; } }
    static void Watch(EcsEventBus bus, float now)
    {
        foreach (var x in lanes.Where(x => x.Ordered))
        {
            int left = SmokeRounds(bus, x.Gun); if (left < x.Last) { x.Last = left; x.LastShot = now - testAt; if (x.FirstShot < 0f) x.FirstShot = x.LastShot; if (x.Cut > 0 && x.Had - left >= x.Cut) { if (OrderOf(x.Gun).Contains("Fire")) ClearOrders(x.Gun); x.Cut = 0; } }
        }
        GameServices.TryGetService<SmokeHelper>(out var help, false); var all = help?._allMapSmokes; if (all == null) { if (now - testAt < 0.5f) TestLog("the game's list of clouds is not readable"); return; }
        if (lanes.Count > 0) { var f = lanes[0].Clouds; Look(lanes[0], f.Any(c => c.full > 0f && c.gone < 0f && now - testAt > c.full + 2f && now - testAt < c.born + 45f), now - testAt); }
        var here = new HashSet<IntPtr>();
        for (int i = 0; i < all.Count; i++)
        {
            var c = all[i]; if (c == null) continue; here.Add(c.Pointer); var at = c.Position; var x = lanes.Where(x => x.Ordered).OrderBy(x => Flat(x.At, at)).FirstOrDefault(); if (x == null || Flat(x.At, at) > 250f) continue; int k = x.Clouds.FindIndex(q => q.id == c.Pointer); bool full = c.Opacity >= 0.95f * c.MaxOpacity;
            if (k < 0) { if (c.SmokeTimeRemaining < TestEach - 2f || lanes.Any(y => y.Clouds.Any(q => q.id == c.Pointer))) continue; x.Clouds.Add((c.Pointer, at, now - testAt, full ? now - testAt : -1f, -1f, Off(x, at), c.Radius)); }
            else if (full && x.Clouds[k].full < 0f) { var q = x.Clouds[k]; x.Clouds[k] = (q.id, q.at, q.born, now - testAt, q.gone, q.off, q.radius); }
        }
        foreach (var x in lanes) for (int k = 0; k < x.Clouds.Count; k++) { var q = x.Clouds[k]; if (q.gone < 0f && !here.Contains(q.id)) x.Clouds[k] = (q.id, q.at, q.born, q.full, now - testAt, q.off, q.radius); }
    }
    // how far a cloud lies from the line it was ordered on
    static float Off(SmokeLane x, Vector3 at) { var d = x.To - x.From; d.y = 0f; float n = d.sqrMagnitude, t = n < 1f ? 0f : Mathf.Clamp01(((at.x - x.From.x) * d.x + (at.z - x.From.z) * d.z) / n); return Flat(x.From + d * t, at); }
    static void Result()
    {
        if (testFoe != 0 && lanes.Count > 0 && Flat(PosOf(testFoe), lanes[0].At) < 30f) TestLog($"SIGHT {testHow[testJob % testHow.Length]}: he is seen from m, before: {string.Join(" ", seeBefore)} | in the full cloud: {string.Join(" ", seeIn)} || he sees ours at m, before: {string.Join(" ", seenBefore)} | in the full cloud: {string.Join(" ", seenIn)}"); seeBefore.Clear(); seeIn.Clear(); seenBefore.Clear(); seenIn.Clear();
        float far = testFar[testJob / testHow.Length]; string how = testHow[testJob % testHow.Length];
        foreach (var x in lanes)
        {
            if (!x.Ordered) { TestLog($"RESULT {how} {2f * far:0} m | {x.Name} | no order: no smoke shells left"); continue; } var across = (x.To - x.From).normalized;
            TestLog(FormattableString.Invariant($"RESULT {how} {2f * far:0} m | {x.Name} | shells {x.Had - x.Last}, first shot {x.FirstShot:0.0} s, last {x.LastShot:0.0} s | clouds {x.Clouds.Count}: ") + string.Join("; ", x.Clouds.Select(c => FormattableString.Invariant($"there after {c.born:0.0} s, full after {c.full:0.0} s, {2f * c.off:0} m off, {4f * c.radius:0} m wide{(how.StartsWith("wall") ? $", {2f * Vector3.Dot(c.at - x.At, across):0} m along" : "")}"))));
        }
    }
}
