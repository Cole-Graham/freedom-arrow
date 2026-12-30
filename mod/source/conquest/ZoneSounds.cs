using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.UI.AlertsPanel;
using Il2CppBrokenArrow.Client.Ecs.UI.AlertsPanel.Systems;
using Il2CppBrokenArrow.MissionEditor.Systems;

namespace FreedomArrow.Conquest;
// Sounds for captured zones and own zones under attack (Lateralus 29 Dec 2026, thread 1568104480459722894; the rules: ZoneSoundRules.cs; docs/engine/zone-sounds.md).
// Read from the game code (27569374, ObjectiveZoneSystem.UpdateZones 0x210C70): a zone with an owner falls when another team is alone in it, and also when
// it is contested if its data has ForceNeutral (all our maps). Every PC works this out itself from TeamsInside, just after UpdateZoneUnits; the postfix
// here reads the same numbers, after OvalCapture has corrected them (units outside an oval and pilots do not count).
// The game's own three zone sounds (AlertsSystem.PlayAlertSound, types 11 threatened, 12 lost, 13 captured) are silent while ours are on; its texts stay.
// Spectators, replays, other maps, or the option off (Freedom Arrow settings, "Zone sounds"): the game's own sounds as before.
// Hooks: ObjectiveZoneSystem.UpdateZoneUnits (postfix, about twice a second, one pass over the zones), AlertsSystem.PlayAlertSound (prefix, once per alert).
public sealed partial class Prototype
{
    static bool zoneSoundOff,zoneTickSaid;static int zoneSoundLogs,zoneMuteLogs;
    static ZoneSoundRules zoneRules;static object zoneRulesFor;static float zoneSoundsAt=float.NegativeInfinity;
    static readonly List<ZoneSoundRules.Zone> zoneSeen=new();
    static void InstallZoneSounds()
    {
        Patch(typeof(ObjectiveZoneSystem),"UpdateZoneUnits",null,nameof(ZoneSoundTick));   // after InstallOvalCapture: postfixes run in this order
        Patch(typeof(AlertsSystem),"PlayAlertSound",nameof(ZoneAlertBefore),null);
        MelonLogger.Msg($"FREEDOM_ARROW_ZONE_SOUNDS installed: ObjectiveZoneSystem.UpdateZoneUnits (postfix), AlertsSystem.PlayAlertSound (prefix); option {(FreedomArrow.ZoneSoundOption.On?"on":"off")}");
    }
    public static void ZoneSoundTick()
    {
        if(zoneSoundOff)return;
        try
        {
            if(view==null||ledger==null||ledger.Finished||FixtureActive||!FreedomArrow.ZoneSoundOption.On||!Guarded(view.Service)
                ||!config.MapZoneWeights.ContainsKey(ledger.Map)||FreedomArrow.ObserverRuler.Observer()){zoneRules=null;return;}
            var me=Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession?.CurrentPlayer;var live=view.LiveZones;
            if(me==null||live==null)return;
            var side=me.TeamSide;
            if(zoneRules==null||!ReferenceEquals(zoneRulesFor,ledger)){zoneRules=new();zoneRulesFor=ledger;}
            zoneSeen.Clear();
            foreach(var zone in live)
            {
                var data=zone?.Data;if(data==null||!data.IsVisible)continue;
                var by=zone.CapturedBy;int owner=by==null?ZoneSoundRules.Nobody:by.TeamSide==side?ZoneSoundRules.Own:ZoneSoundRules.Enemy;
                bool own=false,enemy=false;
                if(owner==ZoneSoundRules.Own&&zone.TeamsInside!=null)
                    foreach(var t in zone.TeamsInside)if(t.Key!=null&&t.Value>0){if(t.Key.TeamSide==side)own=true;else enemy=true;}
                zoneSeen.Add(new(data.UID,config.Weight(ledger.Map,data.UID),owner,enemy&&(!own||data.ForceNeutral)));
            }
            float now=Time.unscaledTime;zoneSoundsAt=now;
            if(!zoneTickSaid){zoneTickSaid=true;MelonLogger.Msg($"FREEDOM_ARROW_ZONE_SOUNDS watching {zoneSeen.Count} zones on '{ledger.Map}' for {side}");}
            var kind=zoneRules.Next(now,zoneSeen);
            if(kind==ZoneSoundRules.Kind.None)return;
            bool played=FreedomArrow.AlertSounds.Zone(kind switch{ZoneSoundRules.Kind.OwnCapture=>"zone-own.ogg",ZoneSoundRules.Kind.EnemyCapture=>"zone-enemy.ogg",
                ZoneSoundRules.Kind.Attack1=>"zone-attack-1.ogg",ZoneSoundRules.Kind.Attack4=>"zone-attack-4.ogg",_=>"zone-attack-6.ogg"});
            if(!played){zoneSoundOff=true;MelonLogger.Error("FREEDOM_ARROW_ZONE_SOUNDS off: the sound could not play; the game's own zone sounds are back");return;}
            if(zoneSoundLogs++<12)MelonLogger.Msg($"FREEDOM_ARROW_ZONE_SOUNDS {kind} at {ledger.Elapsed:0} s");
        }
        catch(Exception e){zoneSoundOff=true;MelonLogger.Error("FREEDOM_ARROW_ZONE_SOUNDS off, the game's own zone sounds are back: "+e.Message);}
    }
    // false = the game's sound does not play. Only while ours are running (a tick in the last 3 s).
    public static bool ZoneAlertBefore(AlertType __0)
    {
        if(zoneSoundOff||zoneRules==null||Time.unscaledTime-zoneSoundsAt>3||__0 is not(AlertType.ObjectiveThreatened or AlertType.ObjectiveLost or AlertType.ObjectiveCaptured))return true;
        if(zoneMuteLogs++<3)MelonLogger.Msg($"FREEDOM_ARROW_ZONE_SOUNDS the game's own sound for {__0} left out");
        return false;
    }
}
