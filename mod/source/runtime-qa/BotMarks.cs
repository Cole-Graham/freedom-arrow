// FA Commander: the bots' pings in the deployment phase (rules: AiMarks.cs). Host only, except the names on the pings.
// Read from the game code (BA 1.5.0, GameAssembly): a map marker goes over the network as id, owner UID, spawn or remove, position, type; every client shows
// it to the owner's team only (NetworkMapPingMarkerService.RemoteMarker). SendMarker sends it only when the owner is the local player, so the host is the
// bot for the length of that one call. The same id again only moves the marker, without a new alert and without its minimap icon. Marker time does not run while the game is paused, so a mark
// stays up for the whole deployment and fades after it, on every PC by itself.
// Hook: NetworkMapPingMarkerService.RemoteMarker (prefix, runs for every ping of another player, reads only). The host's own game drops the other team's
// pings, and its bots must see them.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppNetworkCommon.Enums;
using Il2CppBrokenArrow.Shared.Ecs.Other;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.UI.MapMarkers;
using Il2CppBrokenArrow.Client.Ecs.UI.MapMarkers.PingMarkers;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services;
namespace FreedomArrow;

internal static partial class Commander
{
    const string MTag = "FA_BOT_MARKS";
    sealed class Claim { public int Uid; public Vector3 At; }
    static readonly Dictionary<ulong, Claim> claims = new();
    static readonly Dictionary<int, MapPingMarker> marks = new(); static readonly Dictionary<int, int> marked = new();
    static readonly HashSet<string> markWarn = new(); static int orderWide;
    static readonly Dictionary<int, bool> pushes = new();   // team -> this battle's coin: push a zone on the enemy's side, or spread out (AiMarks.cs)
    static bool marksOff, listening, hookSeen, flip; static float markNext, marksAt, resendAt, namesNext; static int markLogs;
    static MapMarkerService markers; static NetworkMapPingMarkerService markNet;

    internal static void InstallMarks(HarmonyLib.Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(NetworkMapPingMarkerService), "RemoteMarker"), prefix: new HarmonyMethod(typeof(Commander), nameof(RemotePing)));
            MelonLogger.Msg(MTag + " installed: NetworkMapPingMarkerService.RemoteMarker (reads players' pings on the host of a Player vs. AI match, deployment only)");
        }
        catch (Exception e) { MelonLogger.Error($"{MTag}_FAILED: RemoteMarker not hooked, bots do not see the other team's pings: {(e.InnerException ?? e).Message}"); }
    }
    static void MLog(string s) { if (Few(markLogs++, 120)) MelonLogger.Msg(MTag + " " + s); }
    static void MarksReset() { OrderPingsReset(); claims.Clear(); marks.Clear(); marked.Clear(); pushes.Clear(); listening = false; markNext = marksAt = resendAt = 0f; markers = null; markNet = null; flip = rng.Next(2) == 0; }

    static void RemotePing(Il2CppStructArray<byte> __0)
    {
        if (!listening || marksOff || __0 == null) return;
        try
        {
            var g = new Il2CppGalaxyCoreCommon.BitGalaxy(__0); ulong id = (ulong)g.ReadLong(); int uid = g.ReadInt(); bool put = g.ReadBool();
            if (!hookSeen) { hookSeen = true; MLog($"first remote ping read: player {uid}, {(put ? "put or moved" : "removed")}"); }
            if (!put)
            {   // removed by hand (a ping that ran out is no change of mind; ping time stands still in the deployment pause)
                if (claims.Remove(id)) { MLog($"player {uid} removed a ping"); claimsAt = Time.unscaledTime; }
                return;
            }
            var p = g.ReadGalaxyVector3(); int type = g.ReadByte(); if (type == (int)MapMarkerType.Supply) return;
            Claimed(id, uid, new Vector3(p.X, p.Y, p.Z));
        }
        catch (Exception e) { marksOff = true; MelonLogger.Error($"{MTag} off for this session, a remote ping could not be read: {e.Message}"); }
    }
    static float claimsAt;
    static void Claimed(ulong id, int uid, Vector3 at)
    {
        float now = Time.unscaledTime;
        if (!claims.TryGetValue(id, out var c)) claims[id] = c = new Claim { Uid = uid };
        else if (Flat(c.At, at) < 5f) return;
        c.At = at; claimsAt = now;
    }

    static bool MarkServices()
    {
        if (markers != null) return true;
        GameServices.TryGetService<MapMarkerService>(out var m, false); GameServices.TryGetService<NetworkMapPingMarkerService>(out var n, false);
        if (m == null || (n == null && !offlineTest))
        {   // the ping panel of the battle HUD holds both
            var panel = UnityEngine.Object.FindObjectOfType<HUDMapPingMarkerPanel>(true); if (panel != null) { m ??= panel._mapMarkerService; n ??= panel._netPingMarkerMapPingService; }
        }
        markers = m; markNet = n; return m != null;
    }

    // every half second of the deployment pause
    static void Deploy(GameSessionContext session, float now)
    {
        if (marksOff || now < markNext) return; markNext = now + 0.5f;
        try
        {
            if (!MarkServices()) { if (markWarn.Add("svc")) MLog("map marker service not found yet"); return; }
            if (zones == null || zones.Length == 0 || zones.Any(z => z == null)) zones = UnityEngine.Object.FindObjectsOfType<ObjectiveZoneScript>(); if (zones.Length == 0) return;
            if (marksAt == 0f) { marksAt = now; listening = true; }
            if (now - marksAt < 3f) return;   // the players' screens are up first
            // pings on this PC: the host's own and its team mates' (a ping that is still on the cursor does not count)
            var held = markers.ActivePingMarker; var onMap = new HashSet<ulong>(); int myTeam = session.CurrentPlayer?.TeamUid ?? -1;
            foreach (var kv in markers._mapPingMarkers)
            {
                var m = kv.Value; if (m == null || (held != null && held.Pointer == m.Pointer) || m.Type == MapMarkerType.Supply || m.Owner == null || m.Owner.IsBot) continue;
                onMap.Add(kv.Key); Claimed(kv.Key, m.Owner.UID, m.transform.position);
            }
            foreach (var id in claims.Keys.Where(k => !onMap.Contains(k)).ToList())   // removed by hand: ping time stands still in the pause, so none runs out
                if (session._players.TryGetValue(claims[id].Uid, out var o) && o != null && o.TeamUid == myTeam) { MLog($"player {claims[id].Uid} removed a ping"); claims.Remove(id); claimsAt = now; }
            if (now - claimsAt < 1.5f) return;   // the player is still placing pings
            foreach (var team in bots.GroupBy(b => b.TeamUid)) DeployTeam(session, team.ToList(), now);
            if (resendAt == 0f) resendAt = now + 30f;
            else if (resendAt > 0f && now >= resendAt) { resendAt = -1f; foreach (var b in bots) if (marks.TryGetValue(b.Uid, out var m) && m != null) SendAs(b, m, true); }   // for a player who was still loading
        }
        catch (Exception e) { marksOff = true; MelonLogger.Error($"{MTag} off for this session: {e}"); }
    }
    static void DeployTeam(GameSessionContext session, List<Bot> team, float now)
    {
        var a = team[0]; var me = session.CurrentPlayer; int humans = 0, others = 0; var uids = new HashSet<int>();
        foreach (var kv in session._players) { var p = kv.Value; if (p == null || p.IsBot || p.TeamUid != a.TeamUid) continue; humans++; uids.Add(p.UID); if (me == null || p.UID != me.UID) others++; }
        if (offlineTest && !marksTest) humans = 0;   // offline bot matches: the one player only watches
        if (!pushes.TryGetValue(a.TeamUid, out bool push)) pushes[a.TeamUid] = push = rng.Next(3) == 0;   // the riskier plan, so one time in three
        var groups = Groups(a); var oz = OpsZones(a, zones, zones.Where(z => RearZone(a, z, groups)).ToList());
        var taken = new HashSet<int>(); foreach (var c in claims.Values) if (uids.Contains(c.Uid)) { int z = AiMarks.ZoneOfPing(oz, c.At.x, c.At.z); if (z >= 0) taken.Add(z); }
        var before = team.Where(b => marked.ContainsKey(b.Uid)).ToDictionary(b => b.Uid, b => marked[b.Uid]);
        var plan = AiMarks.Assign(team.Select(b => b.Uid).ToList(), humans, oz, taken, before, a.Spawn.x, a.Spawn.z, a.EnemySpawn.x, a.EnemySpawn.z, flip, push);
        var next = AiMarks.Deeper(plan, oz, taken);
        string Name(int id) => zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == id)?.Data.HUDText ?? id.ToString();
        if (before.Count == 0)
        {
            var line = AiMarks.Contested(oz); int goal = push && team.Count >= 3 ? AiMarks.PushZone(oz, taken) : -1;
            MLog($"{a.Side}: {team.Count} bots, {humans} players; middle zones {string.Join(", ", line.Select(z => Name(z.Id)))}, bots take {AiMarks.Share(line.Count, team.Count, humans)}; plan: {(goal >= 0 ? "push " + Name(goal) : "spread out")}");
        }
        foreach (var b in team)
        {
            int deep = !b.Group.Plus && next.TryGetValue(b.Uid, out int to) ? to : -1;   // the groups an LLM leads go where it sends them
            if (deep != b.Group.Deeper) { b.Group.Deeper = deep; MLog($"bot {b.Uid} ({b.Side}) {(deep >= 0 ? "has no zone of its own, pushes on to " + Name(deep) : "has no deeper zone any more")}"); }
            if (!plan.TryGetValue(b.Uid, out int id) || (marked.TryGetValue(b.Uid, out int had) && had == id)) continue;
            MLog($"bot {b.Uid} ({b.Side}) {(marked.ContainsKey(b.Uid) ? $"moves from {Name(had)} to" : humans > 0 ? "marks" : "opens on")} {Name(id)}{(taken.Count > 0 ? "; players marked " + string.Join(", ", taken.Select(Name)) : "")}");
            marked[b.Uid] = id; b.Group.Zone = id; b.Group.Why = "opening plan"; b.Group.Promised = true; b.Group.ZoneSince = now;
            var at = zones.First(z => z != null && z.Data != null && z.Data.UID == id).transform.position; int n = team.Count(x => x != b && marked.TryGetValue(x.Uid, out int o) && o == id);
            if (n > 0) at += new Vector3(Mathf.Cos(n * 1.26f), 0f, Mathf.Sin(n * 1.26f)) * 90f;   // two bots, one zone: marks side by side
            if (humans > 0) Put(b, at, me != null && me.TeamUid == b.TeamUid, others > 0);
        }
    }
    static void Put(Bot b, Vector3 at, bool ours, bool send)
    {
        if (!ours && !send) return;
        // a new mark, not a moved one: the game does not move the icon on the minimap (offline test, 22 Dec 2026)
        if (marks.Remove(b.Uid, out var old) && old != null) { if (send) SendAs(b, old, false); markers.DestroyPingMarkerById(old.Id, true); }
        markers.AssignPingMarkerForPlayer(b.Uid);   // the game's own count per player; its clean-up needs the entry
        var m = markers.CreatePingMarker(MapMarkerType.Attack, ref at, b.P.Cast<IPlayerInfo>(), 0UL); if (m == null) { MLog($"bot {b.Uid}: no marker made"); return; }
        marks[b.Uid] = m; if (ours) { m.CreateMinimapMarker(); m.SpawnAnimate(); } else m.gameObject.SetActive(false);   // the other team's plan is not for the host's eyes
        if (send) SendAs(b, m, true);
    }
    static void SendAs(Bot b, MapPingMarker m, bool put)
    {
        var s = sc?._gameSession; if (markNet == null || s == null) return; var me = s.CurrentPlayer; if (me == null) return;
        try { s._CurrentPlayer_k__BackingField = b.P; markNet.SendMarker(m, put); }
        finally { s._CurrentPlayer_k__BackingField = me; }
    }

    // every PC: a bot's ping carries the name the bot has in the lobby, not "Alpha Player 3"
    internal static void MarkNames()
    {
        if (marksOff || Time.unscaledTime < namesNext) return; namesNext = Time.unscaledTime + 0.5f;
        if (VsAiLobby.BotNames.Count == 0 && !offlineTest) return;
        try
        {
            GameServices.TryGetService<MapMarkerService>(out var s, false); s ??= markers; if (s == null || s._mapPingMarkers == null || s._mapPingMarkers.Count == 0) return;
            foreach (var kv in s._mapPingMarkers)
            {
                var m = kv.Value; if (m == null || m.Owner == null || !m.Owner.IsBot || m._playerName == null) continue;
                string pn = m.Owner.PlayerName ?? "", side = m.Owner.TeamSide.ToString(), n = "AI · " + pn.Replace(" Player ", " ");
                if (pn.StartsWith(side + " Player ") && int.TryParse(pn[(side.Length + 8)..], out int i)) n = VsAiLobby.BotName(side, i - 1, n);
                if (pingText.TryGetValue(kv.Key, out var order))
                {   // the general's order (CommanderOrderPings.cs). The field is made for a player name and cut the longer ones ("the pings are getting cut off", Osama 24 Dec 2026): one line, as wide as the text
                    n = order; var t = m._playerName; if (t.enableWordWrapping || t.overflowMode != Il2CppTMPro.TextOverflowModes.Overflow) { if (orderWide++ < 1) MLog($"ping text field: {t.rectTransform.rect.width:0.#} wide, \"{order}\" needs {t.GetPreferredValues(order).x:0.#}, {t.overflowMode}, wrap {t.enableWordWrapping}"); t.enableWordWrapping = false; t.enableAutoSizing = false; t.overflowMode = Il2CppTMPro.TextOverflowModes.Overflow; }
                }
                if (m._playerName.text != n) m._playerName.text = n;
            }
        }
        catch (Exception e) { namesNext = float.MaxValue; MelonLogger.Warning($"{MTag} bot names on pings off: {e.Message}"); }
    }
}
