using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.MissionEditor.Data.Meta;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Systems;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;

namespace FreedomArrow.Conquest;

public sealed partial class Prototype
{
    const string OvalLog = "FREEDOM_ARROW_OVAL_CAPTURE ObjectiveZoneSystem.UpdateZoneUnits";
    static bool ovalOff;
    static int ovalChecks, ovalCorrections, pilotExclusions;

    static void InstallOvalCapture()
    {
        try
        {
            Patch(typeof(ObjectiveZoneSystem), "UpdateZoneUnits", null, nameof(AfterZoneUnits));
            MelonLogger.Msg(OvalLog + " installed (postfix): oval zones count units inside the oval only; ejected pilots do not count in any zone");
        }
        catch (Exception e)
        {
            ovalOff = true;
            MelonLogger.Error(OvalLog + " install failed: " + e);
        }
    }

    // BA 27085931: Update calls UpdateZoneUnits on a timer, then UpdateZones.
    // Keep native eligibility, height and distance checks. Narrow only the resulting
    // occupants of stretched circles before the game evaluates capture and contests.
    // Ejected pilots are taken out of every zone (Lateralus 28 Dec 2026, thread 1577770382537134193: "can we make it so pilots can't capture or
    // neutralize zones"): the zone acts as if they were not there, so they also do not hold it or block a capture.
    public static void AfterZoneUnits()
    {
        if (ovalOff || view == null || ledger == null || FixtureActive) return;
        try
        {
            if (!Guarded(view.Service) || !config.MapZoneWeights.ContainsKey(ledger.Map)) return;
            var zonesNow = view.LiveZones;
            if (zonesNow == null) return;
            foreach (var zone in zonesNow)
            {
                var data = zone?.Data;
                if (data == null || !data.IsVisible) continue;
                var size = data.Scale;
                var q = data.Rotate;
                CaptureEllipse ellipse = default;
                bool oval = q.X == 0 && q.Z == 0 && CaptureEllipse.TryCreate(data.ObjectiveZoneType == ObjectiveZoneType.Circle,
                    size.X, size.Z, q.Y, q.W, out ellipse);
                var units = zone.UnitsInside;
                if (units == null || units.Count == 0) continue;
                var center = data.Pos;
                var teams = zone.TeamsInside;
                if (oval && ovalChecks < 3)
                {
                    ovalChecks++;
                    MelonLogger.Msg($"{OvalLog} checking zone={data.UID} size={size.X}x{size.Z} occupants={units.Count}");
                }

                // Stage all reads before editing either collection. Use the same simulation
                // position and current owner as the native check, even after a player leaves.
                List<Entity> outside = null;
                int pilotsHere = 0;
                Dictionary<IntPtr, (TeamData team, int original, int remaining)> changes = null;
                foreach (var unit in units)
                {
                    var info = NativeEcs.Read<UnitComponent>(unit);
                    if (info.UnitData != null && PilotUnits.Contains(info.UnitData.Id)) pilotsHere++;
                    else
                    {
                        if (!oval) continue;
                        var p = NativeEcs.Field<TransformComponent, Vector3>(unit, "_globalPositionCache");
                        if (!ellipse.Outside((double)p.x - center.X, (double)p.z - center.Z)) continue;
                    }
                    var team = info.Owner?.TryCast<PlayerInfo>()?.TeamData;
                    if (team == null) throw new InvalidOperationException("Missing capture team");
                    changes ??= new();
                    if (!changes.TryGetValue(team.Pointer, out var count))
                    {
                        int original = teams[team];
                        count = (team, original, original);
                    }
                    if (count.remaining <= 0) throw new InvalidOperationException("Inconsistent capture count");
                    changes[team.Pointer] = (team, count.original, count.remaining - 1);
                    (outside ??= new()).Add(unit);
                }
                if (outside == null) continue;
                try
                {
                    foreach (var unit in outside)
                        if (!units.Remove(unit)) throw new InvalidOperationException("Capture occupant disappeared");
                    foreach (var change in changes.Values)
                    {
                        if (change.remaining > 0) teams[change.team] = change.remaining;
                        else if (!teams.Remove(change.team)) throw new InvalidOperationException("Capture team disappeared");
                    }
                }
                catch
                {
                    foreach (var unit in outside) units.Add(unit);
                    foreach (var change in changes.Values) teams[change.team] = change.original;
                    throw;
                }
                if (pilotsHere > 0 && pilotExclusions < 5)
                {
                    pilotExclusions++;
                    MelonLogger.Msg($"{OvalLog} zone={data.UID} pilots not counted={pilotsHere} remaining={units.Count}");
                }
                if (outside.Count > pilotsHere && ovalCorrections < 5)
                {
                    ovalCorrections++;
                    MelonLogger.Msg($"{OvalLog} zone={data.UID} excluded={outside.Count - pilotsHere} remaining={units.Count}");
                }
            }
        }
        catch (Exception e)
        {
            ovalOff = true;
            MelonLogger.Error(OvalLog + " disabled after error: " + e);
        }
    }
}
