// FA Commander, the LLM's team only: its orders as map pings (Osama 24 Dec 2026: "I want the LLM to use pings to say what it wants to do, so commands are turned into pings"). The orders come anyway, so the model is not asked for
// anything more. A new order for a group puts one ping on its zone, a new fire order one too: attack and push = Attack, hold = Defense, gather, retreat and shells = Attention. An order that is only repeated gives no new ping.
// "the AI should use the custom pings to write what it's doing on the map": the ping stays on the map as long as the order stands and its text follows what the group does now ("4A gathers: Charlie 65 %").
// The ping belongs to the group's bot and only its own team sees it (docs/engine/map-pings.md). The text is written on the host's PC; the game sends no text, so on other PCs the ping carries the bot's name and runs out by itself.
using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs.Other;
using Il2CppNetworkCommon.Enums;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Client.Ecs.UI.MapMarkers;
using Il2CppBrokenArrow.Client.Ecs.UI.MapMarkers.PingMarkers;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly Dictionary<string, (int zone, string stance)> pingedOrder = new(); static readonly Dictionary<string, ulong> orderPing = new(); static readonly Dictionary<ulong, string> pingText = new();
    static readonly HashSet<FireOrder> pingedFires = new(); static bool orderPingsOff; static float orderPingNext; static int orderPingLogs, orderPingErrors;
    static void OrderPingsReset() { pingedOrder.Clear(); orderPing.Clear(); pingText.Clear(); pingedFires.Clear(); orderPingNext = 0f; }

    // once a second at most one ping: a player hears each of them
    static void OrderPings(GameSessionContext session, float now, float age)
    {
        if (llm == null || orderPingsOff || marksOff || zones == null || now < orderPingNext) return; orderPingNext = now + 1f;
        try
        {
            var team = bots.Where(b => b.Side == llmSide).ToList(); var me = session?.CurrentPlayer; if (team.Count == 0) return; bool ours = me != null && me.TeamUid == team[0].TeamUid, others = false;
            foreach (var kv in session._players) { var p = kv.Value; if (p != null && !p.IsBot && p.TeamUid == team[0].TeamUid && (me == null || p.UID != me.UID)) others = true; }
            if (!ours && !others || !MarkServices()) return;   // nobody there to see them
            foreach (var (who, id) in orderPing.ToList())
            {
                if (!markers._mapPingMarkers.TryGetValue(id, out var m) || m == null) { orderPing.Remove(who); pingText.Remove(id); continue; }
                var g = team.SelectMany(b => b.Army.G).FirstOrDefault(g => g.Id == who); bool stands = g != null ? g.Command != null && age < g.Command.Until : llm.Fires.Any(f => who == "Shells " + f.Zone);
                if (!stands) { orderPing.Remove(who); pingText.Remove(id); pingedOrder.Remove(who); if (others) foreach (var b in team) if (b.Army.G.Contains(g)) SendAs(b, m, false); markers.DestroyPingMarkerById(id, true); continue; }
                m.TimeLeft = m.NonScaleTimeLeft = Math.Max(m.TimeLeft, 6f); if (g != null) pingText[id] = Doing(g);
            }
            foreach (var b in team) for (int n = 0; n < b.Army.G.Length; n++)
            {
                var g = b.Army.G[n]; var c = g.Command; if (c == null || age >= c.Until) continue; string stance = c.Told ?? c.Stance; if (pingedOrder.TryGetValue(g.Id, out var was) && was == (c.Zone, stance)) continue;
                pingedOrder[g.Id] = (c.Zone, stance); if (PingAt(b, g.Id, Doing(g), c.Zone, stance is "push" or "attack" ? MapMarkerType.Attack : stance == "hold" ? MapMarkerType.Defense : MapMarkerType.Attention, team.IndexOf(b) * 4 + n, ours, others)) return;
            }
            foreach (var f in llm.Fires) if (pingedFires.Add(f) && PingAt(team[0], "Shells " + f.Zone, "Shells on " + ZoneName(f.Zone), f.Zone, MapMarkerType.Attention, 11, ours, others)) return;
        }
        catch (Exception e) { orderPingNext = now + 5f; orderPingsOff = ++orderPingErrors >= 20; if (orderPingErrors <= 3 || orderPingsOff) MelonLogger.Error($"{MTag} order pings, error {orderPingErrors}{(orderPingsOff ? ", off for this session" : "")}: {e}"); }
    }
    static string ZoneName(int zone) => zones?.FirstOrDefault(q => q != null && q.Data != null && q.Data.UID == zone)?.Data.HUDText ?? zone.ToString();
    static string Doing(BattleGroup g)
    {
        string z = ZoneName(g.Zone), s = g.State ?? "", to = ZoneName(g.Command?.Zone ?? g.Zone); if (g.Command != null && g.Command.Zone != g.Zone) return $"{g.Id} {g.Command.Told ?? g.Command.Stance} {to}";
        return $"{g.Id} " + (s.StartsWith("gathers") ? $"gathers: {z} {100f * g.Ready / Math.Max(1f, g.Value):0} %" : s.StartsWith("falls") ? $"back from {z}" : s.StartsWith("waits") ? $"shells first: {z}" : s.StartsWith("holds") ? $"holds {z}" : s.StartsWith("wave") || s.StartsWith("fights") ? $"attacks {z}" : $"to {z}");
    }
    static bool PingAt(Bot b, string who, string text, int zone, MapMarkerType type, int slot, bool ours, bool send)
    {
        var z = zones.FirstOrDefault(q => q != null && q.Data != null && q.Data.UID == zone); if (z == null) return false;
        if (orderPing.Remove(who, out ulong old)) { pingText.Remove(old); if (markers._mapPingMarkers.TryGetValue(old, out var m0) && m0 != null) { if (send) SendAs(b, m0, false); markers.DestroyPingMarkerById(old, true); } }
        var at = z.transform.position + new Vector3(Mathf.Cos(slot * 0.52f), 0f, Mathf.Sin(slot * 0.52f)) * 90f;   // twelve places round the zone, so two groups' pings do not cover each other
        // the game keeps a list of each player's pings and throws when it is empty at the wrong moment (match g72, 5:05: one such error ended all order pings of the match): the ping is made all the same
        try { markers.AssignPingMarkerForPlayer(b.Uid); } catch (Exception e) { S(b, "order_ping_no_slot"); if (Few(orderPingLogs++, 80)) MLog($"order ping of {who}: no free slot ({(e.InnerException ?? e).Message.Split('\n')[0]}), made without"); }
        var m = markers.CreatePingMarker(type, ref at, b.P.Cast<IPlayerInfo>(), 0UL); if (m == null) { MLog($"order ping of {who}: no marker made"); return false; }
        orderPing[who] = m.Id; pingText[m.Id] = text; if (ours) { m.CreateMinimapMarker(); m.SpawnAnimate(); } else m.gameObject.SetActive(false); if (send) SendAs(b, m, true);
        S(b, "order_ping"); if (Few(orderPingLogs++, 80)) MelonLogger.Msg($"{MTag} order ping: {pingText[m.Id]} ({type})"); return true;
    }
}
