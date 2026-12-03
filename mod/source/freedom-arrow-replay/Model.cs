// replay_model.json: the game's own ReplayModel (NetworkCommon.Replays), written with the game's own Newtonsoft and
// read back the way ReplayStorageHelper.ReadModel reads it (0x60AF60): DeserializeObject<ReplayModel>, Summary and
// Details not null, Details.ToObject<ReplayDetails>().FightStatistic not null.
using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using JObject = Il2CppNewtonsoft.Json.Linq.JObject;
using JsonConvert = Il2CppNewtonsoft.Json.JsonConvert;
using ReplayModel = Il2CppNetworkCommon.Replays.ReplayModel;
using ReplaySummary = Il2CppNetworkCommon.Replays.ReplaySummary;
using ReplayParticipant = Il2CppNetworkCommon.Replays.ReplayParticipant;
using ReplayDetails = Il2CppNetworkCommon.Replays.ReplayDetails;
using ReplayUnit = Il2CppNetworkCommon.Replays.ReplayUnit;
using ReplayUnitInfo = Il2CppNetworkCommon.Replays.ReplayUnitInfo;
using ReplayUnitDeath = Il2CppNetworkCommon.Replays.ReplayUnitDeath;
using FightStatistic = Il2CppNetworkCommon.Messages.Clients.FightStatistic;
using ClientStatistic = Il2CppNetworkCommon.Messages.Clients.ClientStatistic;
using ClientInfo = Il2CppNetworkCommon.Messages.Clients.ClientInfo;
using RoomState = Il2CppNetworkCommon.Messages.Game.RoomState;
using TeamSide = Il2CppNetworkCommon.Enums.TeamSide;
using LobbyType = Il2CppNetworkCommon.Enums.LobbyType;
using EndMatchReason = Il2CppNetworkCommon.Enums.EndMatchReason;
using VictoryLevelType = Il2CppNetworkCommon.Enums.VictoryLevelType;
using DataBaseService = Il2CppBrokenArrow.Shared.Ecs.DataBaseService;

namespace FreedomArrowReplay
{
    static class GameModel
    {
        // main thread only. kind: "full" (end statistic), "no end" (minimal statistic), "plain" (hand-written fallback)
        internal static string Build(RoomState st, long fightId, FightStatistic stat, DateTime startedUtc, double seconds, string scenario, int mapId, out string kind)
        {
            if (stat != null)
            {
                try { string j = Make(st, fightId, stat, startedUtc, seconds, scenario, mapId); if (Check(j)) { kind = "full"; return j; } Mod.Log.Warning("Model with the end statistic did not read back."); }
                catch (Exception e) { Mod.Log.Warning("Model with the end statistic: " + e.Message); }
            }
            try { string j = Make(st, fightId, null, startedUtc, seconds, scenario, mapId); if (Check(j)) { kind = "no end"; return j; } Mod.Log.Warning("Model did not read back."); }
            catch (Exception e) { Mod.Log.Warning("Model: " + e.Message); }
            kind = "plain";
            return Plain(st, fightId, startedUtc, seconds, scenario, mapId);
        }

        static string Make(RoomState st, long fightId, FightStatistic stat, DateTime startedUtc, double seconds, string scenario, int mapId)
        {
            var lobby = st != null ? st.LobbyType : LobbyType.Scenario;
            var m = new ReplayModel();
            m.Id = fightId;
            m.ClientVersion = Application.version;
            m.LobbyType = lobby;
            m.IsPublic = false;
            m.MapId = mapId > 0 ? mapId : stat != null ? stat.MapId : 0;
            m.ScenarioName = scenario ?? "";
            m.Date = new Il2CppSystem.DateTime(startedUtc.Ticks, Il2CppSystem.DateTimeKind.Utc);
            m.PossibleTimeToDownloadReplay = m.Date;
            m.Duration = stat != null && stat.TotalPlayTimeInSec > 0 ? stat.TotalPlayTimeInSec : (int)Math.Round(seconds);

            // players: alpha then bravo, by slot
            var clients = new List<ClientInfo>(); int spectators = 0;
            try
            {
                var all = st != null ? st.AllClientsWithBots : null;
                if (all != null)
                    foreach (var kv in all)
                    {
                        var c = kv.Value;
                        if (c == null) continue;
                        if (c.TeamSide == TeamSide.Alpha || c.TeamSide == TeamSide.Bravo) clients.Add(c);
                        else if (c.TeamSide == TeamSide.Spectators) spectators++;
                    }
            }
            catch (Exception e) { clients.Clear(); Mod.Log.Warning("Model: players not read: " + e.Message); }
            clients.Sort((x, y) => x.TeamSide != y.TeamSide ? ((byte)x.TeamSide).CompareTo((byte)y.TeamSide) : x.SlotIdx.CompareTo(y.SlotIdx));

            var alpha = new List<int>(); var bravo = new List<int>(); var names = new List<string>(); var countries = new List<byte>();
            var parts = new List<ReplayParticipant>();
            var data = stat != null ? stat.Data : null;
            int filled = 0;
            foreach (var c in clients)
            {
                var p = new ReplayParticipant();
                p.Id = c.Id; p.Name = c.Name ?? ""; p.TeamSide = c.TeamSide; p.IsBot = c.IsBot; p.BotPresetId = c.BotPresetId; p.Country = (byte)c.Country;
                p.Specs = Specs(c, ref filled);
                if (c.Customization != null) p.Customization = c.Customization;
                ClientStatistic cs = null;
                if (data != null && data.ContainsKey(c.Id)) cs = data[c.Id];
                if (cs != null)
                {   // the game's own statistic, matched by field name (Points = VictoryPoints)
                    p.Destructions = cs.Destruction; p.Losses = cs.Losses; p.Points = cs.VictoryPoints; p.ObjectivesCaptured = cs.ObjectivesCaptured;
                    p.TotalExp = cs.TotalExp; p.OldRating = cs.OldRating; p.NewRating = cs.NewRating;
                    var medals = cs.Medals;
                    if (medals != null) { var arr = new int[medals.Count]; for (int i = 0; i < arr.Length; i++) arr[i] = medals[i]; p.Medals = arr; }
                }
                parts.Add(p);
                names.Add(p.Name);
                if (!c.IsBot) (c.TeamSide == TeamSide.Alpha ? alpha : bravo).Add(c.Id);
                byte country = (byte)c.Country;
                if (!countries.Contains(country) && Shown(country)) countries.Add(country);   // ReplaysTab.CanCreateItem skips hidden ones
            }
            if (filled > 0) Mod.Log.Msg($"Model: {filled} player(s) without a known specialisation.");
            m.ClientAlphaIds = alpha.ToArray();
            m.ClientBravoIds = bravo.ToArray();
            m.ClientNames = names.ToArray();
            m.Countries = countries.ToArray();
            m.SpectatorsCount = (byte)Math.Min(spectators, 255);
            m.Specs = new byte[0];
            int pa = 0, pb = 0;
            var points = stat != null ? stat.TeamMatchPoints : null;
            if (points != null)
            {
                if (points.ContainsKey(TeamSide.Alpha)) pa = points[TeamSide.Alpha];
                if (points.ContainsKey(TeamSide.Bravo)) pb = points[TeamSide.Bravo];
            }
            m.TeamMatchPoints = new byte[] { (byte)Math.Clamp(pa, 0, 255), (byte)Math.Clamp(pb, 0, 255) };
            m.WinnerTeam = stat != null ? stat.WinnerTeam : TeamSide.NotDefined;
            m.VictoryLevel = stat != null ? stat.VictoryLevel : VictoryLevelType.None;
            m.EndMatchReason = stat != null ? stat.EndMatchReason : EndMatchReason.None;

            var summary = new ReplaySummary();
            summary.Participants = new Il2CppReferenceArray<ReplayParticipant>(parts.ToArray());
            m.Summary = JObject.FromObject(summary);

            var details = new ReplayDetails();
            details.FightStatistic = stat ?? Minimal(lobby, m.MapId, seconds);
            details.UnitInfos = new Il2CppReferenceArray<ReplayUnitInfo>(0);
            details.Units = new Il2CppSystem.Collections.Generic.Dictionary<int, ReplayUnit>();
            details.UnitDeaths = new Il2CppReferenceArray<ReplayUnitDeath>(0);
            m.Details = JObject.FromObject(details);
            return JsonConvert.SerializeObject(m);
        }

        // a match that did not reach its end: no winner, no points (the constructor makes Data and TeamMatchPoints empty)
        static FightStatistic Minimal(LobbyType lobby, int mapId, double seconds)
        {
            var f = new FightStatistic();
            f.Type = lobby; f.MapId = mapId; f.TotalPlayTimeInSec = (int)Math.Round(seconds);
            f.WinnerTeam = TeamSide.NotDefined; f.VictoryLevel = VictoryLevelType.None; f.EndMatchReason = EndMatchReason.None;
            return f;
        }

        // a player's two specialisations. Specs must not be null (MatchPlayerInfoItem.SetupSpecs 0x304B30), and the
        // battle-end History tab (HistoryTab.InitReplayAsync 0x5B994B) reads Specs[0] and Specs[1] and needs both in
        // the DB (GetSpecializationsById 0x2D3080: 0 or unknown = null). Deck ones first; an unknown one is replaced by
        // a known one of the player's country, else any known one.
        static byte[] Specs(ClientInfo c, ref int filled)
        {
            byte a = 0, b = 0;
            try { var d = c.ShortDeck; if (d != null) { a = d.Spec1Id; b = d.Spec2Id; } } catch { }
            var r = new byte[] { a, b };
            DataBaseService db = null;
            try { db = DataBaseService._instance; } catch { }
            if (db == null) return r;
            bool okA = Spec(db, a) != null, okB = Spec(db, b) != null;
            if (okA && okB) return r;
            filled++;
            int country = (byte)c.Country;
            var known = new List<byte>();
            for (int pass = 0; pass < 2 && known.Count < 4; pass++)
                for (int id = 1; id < 256 && known.Count < 4; id++)
                {
                    var s = Spec(db, (byte)id);
                    if (s == null || known.Contains((byte)id) || (pass == 0 && s.CountryId != country)) continue;
                    known.Add((byte)id);
                }
            if (!okA) r[0] = Pick(known, okB ? b : (byte)0, a);
            if (!okB) r[1] = Pick(known, r[0], b);
            return r;
        }

        // the first known id that is not 'avoid' (two different icons if possible)
        static byte Pick(List<byte> known, byte avoid, byte fallback)
        {
            foreach (var id in known) if (id != avoid) return id;
            return known.Count > 0 ? known[0] : fallback;
        }

        static Il2CppBrokenArrow.DataBase.Models.Specializations Spec(DataBaseService db, byte id)
        {
            try { return id > 0 ? db.GetSpecializationsById(id) : null; } catch { return null; }
        }

        // the same checks as ReplayStorageHelper.ReadModel, plus the Summary the Replays tab reads
        static bool Check(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            var o = JsonConvert.DeserializeObject(json, Il2CppType.Of<ReplayModel>());
            var m = o != null ? o.TryCast<ReplayModel>() : null;
            if (m == null || m.Summary == null || m.Details == null) return false;
            var s = m.Summary.ToObject(Il2CppType.Of<ReplaySummary>());
            var summary = s != null ? s.TryCast<ReplaySummary>() : null;
            if (summary == null) return false;
            var ps = summary.Participants;   // every player needs Specs with two entries (see Specs)
            if (ps != null)
                for (int i = 0; i < ps.Length; i++) { var p = ps[i]; if (p == null || p.Specs == null || p.Specs.Length < 2) return false; }
            var d = m.Details.ToObject(Il2CppType.Of<ReplayDetails>());
            var details = d != null ? d.TryCast<ReplayDetails>() : null;
            return details != null && details.FightStatistic != null;
        }

        static bool Shown(byte country)
        {
            try
            {
                var db = DataBaseService._instance;
                var c = db != null ? db.GetCountryById(country) : null;
                return c != null && !c.Hidden;
            }
            catch { return false; }
        }

        // last resort, without the game's serializer: the fields ReadModel needs, nothing else
        static string Plain(RoomState st, long fightId, DateTime startedUtc, double seconds, string scenario, int mapId)
        {
            int lobby = 2;
            try { if (st != null) lobby = (int)st.LobbyType; } catch { }
            var ci = CultureInfo.InvariantCulture;
            return "{\"Id\":" + fightId.ToString(ci) +
                   ",\"ClientVersion\":" + Recorder.Json(Application.version) +
                   ",\"LobbyType\":" + lobby.ToString(ci) +
                   ",\"MapId\":" + Math.Max(0, mapId).ToString(ci) +
                   ",\"ScenarioName\":" + Recorder.Json(scenario ?? "") +
                   ",\"Date\":" + Recorder.Json(startedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", ci)) +
                   ",\"Duration\":" + ((int)Math.Round(seconds)).ToString(ci) +
                   ",\"ClientAlphaIds\":[],\"ClientBravoIds\":[],\"ClientNames\":[],\"Countries\":\"\",\"TeamMatchPoints\":\"AAA=\",\"Specs\":\"\"" +   // byte[] as base64, as Newtonsoft writes it
                   ",\"WinnerTeam\":255,\"Summary\":{\"Participants\":[]},\"Details\":{\"FightStatistic\":{\"WinnerTeam\":255}}}";
        }
    }
}
