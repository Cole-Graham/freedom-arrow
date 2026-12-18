// FreedomArrowReplay (Lateralus 2 Dec 2026: "since our version of ArrowReplay is being adapted to our mod, can we rename it to
// FreedomArrowReplay"): Freedom Arrow's fork of Aurka's ArrowReplay 0.7.4-test (source tools/arrow-replay/ArrowReplay-0.7.4-source.zip,
// sent by Osama for Freedom Arrow on 2 Dec 2026). Renamed: assembly, mod name, namespace, settings (UserData/FreedomArrowReplay.cfg).
// Kept: the recorder tag in replay files ("aaRecorder":"ArrowReplay"), so earlier records are still recognised and trimmed, and the file names
// the game's Replays tab looks for. If Aurka's ArrowReplay is also installed, this one stands down so the game is not hooked twice.
// ArrowReplay: records scenario-lobby matches with the game's own recorder (GalaxyConnection.StartRecord) and saves
// them in the game's own replay format and folder, so Profile → Replays lists them and the game's player plays them.
// The mod has no interface of its own: in replays it works through the game's own replay panel (Seek.cs) and keeps a
// scenario pause from stopping the replay (Pause.cs). Game 1.3.0 (builds 27034064 and the 02.12 hotfix 27085931).
using System;
using System.Linq;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using NetworkRoomService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService;
using ReplayService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayService;
using ReplayInfo = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Replay.ReplayInfo;
using ReplayStorageHelper = Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.Tabs.Replays.ReplayStorageHelper;
using ReplayFileData = Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.Tabs.Replays.ReplayFileData;
using NetworkDownloadingService = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Downloading.NetworkDownloadingService;
using DownloadingType = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Downloading.DownloadingType;
using TargetResolver = Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Downloading.IDownloadTargetResolver;
using FightStatistic = Il2CppNetworkCommon.Messages.Clients.FightStatistic;
using RoomState = Il2CppNetworkCommon.Messages.Game.RoomState;
using SessionRecord = Il2CppGalaxyCoreCommon.SessionRecord;
using MessageSeparator = Il2CppGalaxyCoreLib.Network.MessageSeparator;
using GalaxyConnection = Il2CppGalaxyCoreLib.GalaxyConnection;
using TeamSide = Il2CppNetworkCommon.Enums.TeamSide;
using RoomStatus = Il2CppNetworkCommon.Enums.RoomStatus;
using RoomType = Il2CppNetworkCommon.Enums.RoomType;
using LobbyType = Il2CppNetworkCommon.Enums.LobbyType;

[assembly: MelonInfo(typeof(FreedomArrowReplay.Mod), "FreedomArrowReplay", FreedomArrowReplay.Mod.Version, "Aurka (ArrowReplay), Freedom Arrow")]
[assembly: MelonGame(null, null)]
[assembly: HarmonyDontPatchAll]

namespace FreedomArrowReplay
{
    public class Mod : MelonMod
    {
        internal const string Version = "0.7.4-fa.1";
        internal static MelonLogger.Instance Log;
        internal static MelonPreferences_Entry<bool> Record, OwnUnits, SeekOn;
        internal static MelonPreferences_Entry<int> KeepLast, SeekStepSec, MaxSpeed;

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            if (MelonBase.RegisteredMelons.Any(m => m.Info.Name == "ArrowReplay"))
            {   // Aurka's ArrowReplay is installed too: both would hook the same methods and record twice
                Off = true;
                LoggerInstance.Error("Aurka's ArrowReplay is also installed (Mods/ArrowReplay.dll). FreedomArrowReplay stays off; remove one of them.");
                return;
            }
            Log = LoggerInstance;
            var cat = MelonPreferences.CreateCategory("FreedomArrowReplay");
            cat.SetFilePath("UserData/FreedomArrowReplay.cfg");
            Record = cat.CreateEntry("Record", true, description: "Record matches in scenario lobbies. Records appear in Profile → Replays");
            KeepLast = cat.CreateEntry("KeepLast", 30, description: "How many of the newest records to keep (0 = all)");
            OwnUnits = cat.CreateEntry("OwnUnits", true, description: "Include your own units' actions in records and replays");
            SeekOn = cat.CreateEntry("Seek", true, description: "Moving through records on the replay timeline (click, previous and next buttons)");
            SeekStepSec = cat.CreateEntry("SeekStepSec", 10, description: "Seconds between timeline points for the previous and next buttons (5-120)");
            MaxSpeed = cat.CreateEntry("MaxSpeed", 16, description: "Top speed on the replay speed buttons: 8, 16 or 32 (the game's own top is 4). Above 4 a replay runs as fast as the computer keeps up with, up to the chosen speed");
            Recorder.CleanTemp();

            // each target is one method at its own address in 1.3.0; arguments are classes, a string or none
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var room = typeof(NetworkRoomService);
            int n = 0;
            n += Hook(room.GetMethod("OnEnterInInstance", I), null, nameof(AfterEnterInstance));                   // 0x6C6CF0
            n += Hook(room.GetMethod("Dispose", I, null, Type.EmptyTypes, null), nameof(BeforeRoomGone), null);    // 0x6C2A20
            n += Hook(room.GetMethod("DisposeRoom", I, null, Type.EmptyTypes, null), nameof(BeforeRoomGone), null);// 0x6C24F0
            n += Hook(room.GetMethod("OnDisconnect", I), nameof(BeforeRoomGone), null);                            // 0x6C6010
            n += Hook(room.GetMethod("OnServerEndGameMessage", I), null, nameof(AfterEndGame));                    // 0x6C90D0
            n += Hook(typeof(ReplayService).GetMethod("Play", I), nameof(BeforePlay), nameof(AfterPlay));          // 0x6D0F90
            n += Hook(typeof(ReplayStorageHelper).GetMethod("LoadAllDownloadedReplays", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic),
                      nameof(BeforeListing), null);                                                                 // 0x60AD40
            int own = OwnUnits.Value && Record.Value ? Own.Hook(HarmonyInstance) : 0;
            int pause = ScenarioPause.Hook(HarmonyInstance);
            Own.SkipPause = !ScenarioPause.Ready;                                                                   // 0.6.2 way, only without them
            int seek = SeekOn.Value ? FreedomArrowReplay.Seek.Hook(HarmonyInstance) : 0;
            Log.Msg($"Loaded {Version} ({n} of 7 hooks, scenario pause: {pause} of 3, timeline: {(SeekOn.Value ? seek + " of 3" : "off")}, " +
                    $"own units: {(OwnUnits.Value && Record.Value ? own + " of 5" : "off")}). Record = {Record.Value}, KeepLast = {KeepLast.Value}.");
        }

        int Hook(MethodInfo m, string prefix, string postfix) => Patch(HarmonyInstance, m, typeof(Mod), prefix, postfix);

        internal static int Patch(HarmonyLib.Harmony h, MethodInfo m, Type owner, string prefix, string postfix)
        {
            string name = owner.Name + "." + (prefix ?? postfix);
            if (m == null) { Log.Warning("A hook was not found: " + name); return 0; }
            try
            {
                HarmonyMethod pre = prefix != null ? new HarmonyMethod(owner.GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic)) : null;
                HarmonyMethod post = postfix != null ? new HarmonyMethod(owner.GetMethod(postfix, BindingFlags.Static | BindingFlags.NonPublic)) : null;
                h.Patch(m, prefix: pre, postfix: post);
                return 1;
            }
            catch (Exception e) { Log.Warning("Hook failed (" + name + "): " + e.Message); return 0; }
        }

        static void AfterEnterInstance(NetworkRoomService __instance) { try { Recorder.Begin(__instance); } catch (Exception e) { Recorder.Fail("begin", e); } }
        static void BeforeRoomGone(NetworkRoomService __instance) { try { Recorder.End(__instance, false); } catch (Exception e) { Recorder.Fail("end", e); } }
        static void AfterEndGame(NetworkRoomService __instance, FightStatistic __0) { try { Recorder.EndStatistic(__instance, __0); } catch (Exception e) { Recorder.Fail("statistic", e); } }
        static void BeforePlay(ReplayService __instance, ReplayInfo __0) { try { Player.Starting(__instance, __0 != null ? __0.Path : null); } catch (Exception e) { Log.Warning("Play: " + e.Message); } }
        static void AfterPlay(ReplayService __instance)
        {
            try { Player.Started(__instance); } catch (Exception e) { Log.Warning("Play: " + e.Message); }
            FreedomArrowReplay.Seek.AddPoints(__instance);
        }
        // Replays tab (InitTab) is about to list the folder: our records get the name the game looks for now
        static void BeforeListing(NetworkDownloadingService __0) { try { Recorder.Rename(__0); } catch (Exception e) { Log.Warning("Record names: " + e.Message); } }

        internal static bool Off;
        public override void OnSceneWasLoaded(int buildIndex, string sceneName) { FreedomArrowReplay.Seek.Release(); }
        public override void OnUpdate() { if (Off) { FreedomArrowReplay.Seek.Release(); return; } Recorder.Update(); ScenarioPause.Update(Player.Service); FreedomArrowReplay.Seek.Update(); Speeds.Update(Player.Service); Player.Update(); }
        public override void OnApplicationQuit() { try { Recorder.End(null, true); } catch { } try { Recorder.WaitPack(4000); } catch { } }
    }

    // ------------------------------------------------------------------------------------------------ recording
    static class Recorder
    {
        internal static string ExtraFolder => Path.Combine(Environment.CurrentDirectory, "Replays", "extra");
        const string Tail = ".replay.zip";

        static IntPtr _room;                              // the recorded room (il2cpp pointer), 0 = none
        static NetworkRoomService _roomObj;
        static RoomState _state;
        static GalaxyConnection _conn;
        static SessionRecord _record;
        static MessageSeparator _separator;
        static FightStatistic _endStat;
        static byte[] _roomState;
        static string _meta, _map, _scenario;
        static int _mapId;
        static long _fightId;
        static DateTime _started;
        static IntPtr _skipped;

        internal static IntPtr Connection => _conn != null ? _conn.Pointer : IntPtr.Zero;

        internal static void Fail(string where, Exception e) { Mod.Log.Warning("Recorder " + where + ": " + e); }

        internal static void Begin(NetworkRoomService room)
        {
            if (room == null || !Mod.Record.Value || room.IsReplay) return;
            if (room._roomType != RoomType.GameRoom) return;
            if (_room != IntPtr.Zero) { if (_room == room.Pointer) return; End(null, false); }
            var state = room.State; var conn = room.Connection;
            if (state == null || conn == null) { Mod.Log.Warning("Game room without state or connection: not recorded."); return; }
            if (state.LobbyType != LobbyType.Scenario)
            {
                if (_skipped != room.Pointer) { _skipped = room.Pointer; Mod.Log.Msg($"Not recorded: {state.LobbyType} match."); }
                return;
            }

            _roomState = Managed(state.Serialize());
            if (_roomState == null || _roomState.Length == 0) { Mod.Log.Warning("Room state is empty: not recorded."); return; }

            // map and scenario; a scenario lobby keeps its map in ScenarioMeta
            var map = state.Map;
            string mapName = map != null ? map.Name : null, scene = map != null ? map.SceneName : null, metaScenario = null, srcScenario = null;
            int mapId = map != null ? map.Id : 0;
            string sId = "null", sWorkshop = "null", sGuid = null, sHash = null;
            try
            {
                var sm = state.ScenarioMeta;
                if (sm != null)
                {
                    metaScenario = sm.Name; sGuid = sm.Guid; sHash = sm.Hash;
                    sId = sm.Id.ToString(CultureInfo.InvariantCulture); sWorkshop = sm.WorkshopId.ToString(CultureInfo.InvariantCulture);
                    var m2 = sm.Map;
                    if (m2 != null) { if (string.IsNullOrEmpty(mapName)) { mapName = m2.Name; scene = m2.SceneName; } if (mapId <= 0) mapId = m2.Id; }
                }
            }
            catch { }
            try { var src = room.Scenario; if (src != null) srcScenario = src.Name; } catch { }
            _scenario = !string.IsNullOrEmpty(srcScenario) ? srcScenario : metaScenario;   // the installed scenario's name
            _map = !string.IsNullOrEmpty(_scenario) ? _scenario : mapName;
            _mapId = mapId;

            int a = TeamCount(state, TeamSide.Alpha), b = TeamCount(state, TeamSide.Bravo);
            string startStatus = ""; try { startStatus = state.Status.ToString(); } catch { }
            _meta = "{" +
                "\"fightId\":" + state.FightId.ToString(CultureInfo.InvariantCulture) +
                ",\"lobbyType\":" + Json(state.LobbyType.ToString()) +
                ",\"mapId\":" + (mapId > 0 ? mapId.ToString(CultureInfo.InvariantCulture) : "null") +
                ",\"mapName\":" + Json(mapName) +
                ",\"mapSceneName\":" + Json(scene) +
                ",\"scenarioId\":" + sId +
                ",\"scenarioWorkshopId\":" + sWorkshop +
                ",\"scenarioName\":" + Json(metaScenario ?? srcScenario) +
                ",\"scenarioGuid\":" + Json(sGuid) +
                ",\"scenarioHash\":" + Json(sHash) +
                ",\"aaRecorder\":\"ArrowReplay\",\"aaVersion\":" + Json(Mod.Version) + ",\"aaGame\":" + Json(Application.version) +
                ",\"aaRole\":" + Json(Role(room)) + ",\"aaTeams\":" + Json(a + "x" + b) + ",\"aaStart\":" + Json(startStatus);

            MessageSeparator sep = null;
            try { var core = conn.NetworkCore; sep = core != null ? core.separator : null; } catch { }
            if (sep == null) { Mod.Log.Warning("Message separator not found: not recorded."); return; }
            conn.StartRecord();
            _record = sep._sessionRecord;
            if (_record == null) { sep._recordMode = false; Mod.Log.Warning("The record did not start."); return; }
            _separator = sep; _conn = conn; _roomObj = room; _state = state; _room = room.Pointer;
            _fightId = state.FightId; _endStat = null; _started = DateTime.UtcNow;
            Own.Begin(_started);
            Mod.Log.Msg($"Recording: {a}v{b}, {_map}, fight {_fightId}, status {startStatus}.");
        }

        internal static void EndStatistic(NetworkRoomService room, FightStatistic stat)
        {
            if (_room == IntPtr.Zero || room == null || stat == null || room.Pointer != _room) return;
            _endStat = stat;
        }

        // room == null: close whatever is open. quitting: pack before returning
        internal static void End(NetworkRoomService room, bool quitting)
        {
            if (_room == IntPtr.Zero || (room != null && room.Pointer != _room)) return;
            var roomObj = room ?? _roomObj; var record = _record; var sep = _separator; var state = _state;
            var job = new Job { RoomState = _roomState, Meta = _meta, Map = _map, FightId = _fightId, Started = _started };
            var stat = _endStat; string scenario = _scenario; int mapId = _mapId;
            _room = IntPtr.Zero; _record = null; _separator = null; _conn = null; _roomObj = null; _state = null; _roomState = null; _endStat = null;

            double seconds = (DateTime.UtcNow - job.Started).TotalSeconds;
            job.Own = Own.End();
            int messages = -1;
            try
            {
                var rec = (sep != null ? sep._sessionRecord : null) ?? record;
                if (rec != null)
                {
                    var list = rec.Messages; messages = list != null ? list.Count : 0;
                    if (messages > 0) job.Stream = Managed(rec.Serialize());
                }
            }
            finally { try { if (sep != null) { sep._recordMode = false; sep._sessionRecord = null; } } catch { } }
            if (job.Stream == null || job.Stream.Length == 0) { Mod.Log.Warning($"Record is empty ({messages} messages): not saved."); return; }

            if (stat == null) try { stat = roomObj != null ? roomObj.EndMatchStatistic : null; } catch { }
            try { if (roomObj != null && roomObj.State != null) state = roomObj.State; } catch { }
            job.Complete = stat != null;
            job.Target = TargetPath(job.FightId);
            if (job.FightId <= 0) Mod.Log.Msg("No fight id: the record goes to Replays/extra.");
            job.Model = GameModel.Build(state, job.FightId, stat, job.Started, seconds, scenario, mapId, out string kind);
            job.Meta += ",\"matchDurationSeconds\":" + seconds.ToString("0.0", CultureInfo.InvariantCulture) +
                        ",\"savedUtc\":" + Json(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)) +
                        ",\"aaEnd\":" + (job.Complete ? "true" : "false") + "}";
            Mod.Log.Msg($"Recording ended: {seconds:0} s, {messages} messages, {job.Stream.Length / 1048576.0:0.0} MB, match end {(job.Complete ? "reached" : "not reached")}, model: {kind}.");
            if (quitting) Pack(job); else Task.Run(() => Pack(job));
        }

        // where the game keeps the file of this fight (NetworkDownloadingService → DownloadTargetResolver.ResolveTargetFilePath).
        // The name is {env}_fight_{id}.replay.zip, and env follows the REST address the game picked (see Rename); since the
        // 02.12 hotfix the live servers (env "prod") have no env part: fight_{id}.replay.zip
        static NetworkDownloadingService _downloads;
        static string TargetPath(long fightId)
        {
            if (fightId <= 0) return null;
            try
            {
                if (_downloads == null || _downloads.WasCollected)
                {
                    _downloads = BaCompat.BaCompatCore.Get<NetworkDownloadingService>();
                    if (_downloads == null)
                    {
                        var svc = Player.Service ?? BaCompat.BaCompatCore.Get<ReplayService>();
                        _downloads = svc != null ? svc._networkDownloadingService : null;
                    }
                }
                if (_downloads == null) { Mod.Log.Warning("The game's replay folder is not known: the record goes to Replays/extra."); return null; }
                var resolver = _downloads.TargetResolver;
                if (resolver == null) { _downloads.EnsureInitialized(); resolver = _downloads.TargetResolver; }
                return resolver != null ? resolver.ResolveTargetFilePath(DownloadingType.Replay, fightId.ToString(CultureInfo.InvariantCulture)) : null;
            }
            catch (Exception e) { Mod.Log.Warning("Replay folder: " + e.Message); return null; }
        }

        sealed class Job
        {
            internal byte[] RoomState, Stream, Own;
            internal string Meta, Model, Map, Target;
            internal long FightId;
            internal DateTime Started;
            internal bool Complete;
        }

        // ---- files (managed code only from here: runs off the main thread)
        static readonly object _lock = new object();
        static readonly ConcurrentQueue<string> _check = new ConcurrentQueue<string>();
        static readonly List<KeyValuePair<string, float>> _retry = new List<KeyValuePair<string, float>>();   // path, when

        // a record packed in the background is finished before the game closes (at most ms)
        internal static void WaitPack(int ms) { if (Monitor.TryEnter(_lock, ms)) Monitor.Exit(_lock); }

        static void Pack(Job j)
        {
            lock (_lock)
            {
                try
                {
                    string dest = j.Target;
                    bool extra = string.IsNullOrEmpty(dest);
                    if (!extra)
                    {
                        string dir = Path.GetDirectoryName(dest);
                        Directory.CreateDirectory(dir);
                        foreach (var f in Directory.GetFiles(dir, "*" + Tail + ".tmp")) try { File.Delete(f); } catch { }   // left by 0.6.0
                        string same = SameFight(dir, dest, j.FightId);
                        if (same != null)
                        {
                            // one file per fight: the record that reached the match end stays here, the other goes to extra
                            // (after a reconnect the start of the match ends up in extra; the game does not list that folder)
                            var old = Inspect(same); string moved = null;
                            if (old.Ours && j.Complete && !old.Complete && (moved = MoveToExtra(same)) != null) Mod.Log.Msg("An earlier record of this match was moved to Replays/extra: " + Path.GetFileName(moved) + ".");
                            else extra = true;
                        }
                    }
                    string extraPath = Path.Combine(ExtraFolder, "AA_" + j.Started.ToLocalTime().ToString("yyyy-MM-dd_HH-mm", CultureInfo.InvariantCulture) + "_" + Safe(j.Map) + "_" + j.FightId.ToString(CultureInfo.InvariantCulture) + Tail);
                    if (extra) dest = Unique(extraPath);
                    try { Write(dest, j, extra ? null : TempDir(dest)); }
                    catch (Exception e) when (!extra)
                    {
                        Mod.Log.Warning("Writing to the game's replay folder failed (" + e.Message + "): the record goes to Replays/extra.");
                        extra = true; dest = Unique(extraPath);
                        Write(dest, j, null);
                    }
                    Mod.Log.Msg($"Saved {dest} ({new FileInfo(dest).Length / 1048576.0:0.0} MB).");
                    if (!extra) { _check.Enqueue(dest); Trim(Path.GetDirectoryName(dest), false); }
                    Trim(ExtraFolder, true);
                }
                catch (Exception e) { Mod.Log.Warning("Saving the record: " + e); }
            }
        }

        // tmpDir: where the zip is written before it is moved in (null = next to it, for Replays/extra)
        static void Write(string path, Job j, string tmpDir)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (tmpDir != null)
                try
                {
                    Directory.CreateDirectory(tmpDir);
                    foreach (var f in Directory.GetFiles(tmpDir)) try { File.Delete(f); } catch { }   // left by a crash: one save at a time
                }
                catch { tmpDir = null; }
            string tmp = tmpDir != null ? Path.Combine(tmpDir, Path.GetFileName(path) + ".tmp") : path + ".tmp";
            try
            {
                using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
                {
                    Put(zip, "metadata.json", Encoding.UTF8.GetBytes(j.Meta));
                    Put(zip, "replay_model.json", Encoding.UTF8.GetBytes(j.Model));
                    Put(zip, "bootstrap/room-state.bin", j.RoomState);
                    Put(zip, "stream/session.bin", j.Stream);
                    if (j.Own != null) Put(zip, Own.Entry, j.Own);
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);                     // same disk: a rename, the game sees only the finished file
            }
            catch { try { File.Delete(tmp); } catch { } throw; }
        }

        // next to the game's replay folder, not in it: its watcher (0x6D3000) and lists look at Replays/*.replay.zip only
        static string TempDir(string dest)
        {
            string parent = Path.GetDirectoryName(Path.GetDirectoryName(dest));
            return string.IsNullOrEmpty(parent) ? null : Path.Combine(parent, "ArrowReplay_tmp");
        }

        // a file of this fight already in the game's folder: under the current name or under another env
        static string SameFight(string dir, string dest, long fightId)
        {
            if (File.Exists(dest)) return dest;
            if (fightId <= 0) return null;
            foreach (var f in Directory.GetFiles(dir, "*fight_" + fightId.ToString(CultureInfo.InvariantCulture) + Tail))
                if (NameId(f) == fightId) return f;
            return null;
        }

        static void Put(ZipArchive zip, string entry, byte[] data)
        {
            using (var s = zip.CreateEntry(entry, System.IO.Compression.CompressionLevel.Fastest).Open()) s.Write(data, 0, data.Length);
        }

        struct FileKind { internal bool Ours, Complete, Renamed; internal long FightId; }
        static readonly Regex FightInMeta = new Regex("\"fightId\":(\\d+)", RegexOptions.CultureInvariant);
        static readonly Regex FightInName = new Regex("(?:^|_)fight_(\\d+)\\.replay\\.zip$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);   // {env}_fight_ or, since the 02.12 hotfix on prod, fight_

        // ours = has an aa/ entry or our marker in metadata.json; renamed = the player gave it a name in the game
        static FileKind Inspect(string path)
        {
            var k = new FileKind();
            try
            {
                using (var zip = ZipFile.OpenRead(path))
                {
                    foreach (var e in zip.Entries)
                    {
                        if (e.FullName.StartsWith("aa/", StringComparison.Ordinal)) k.Ours = true;
                        else if (e.FullName == "rename.txt") k.Renamed = true;
                    }
                    var m = zip.GetEntry("metadata.json");
                    if (m != null && m.Length < 65536)
                    {
                        string text; using (var r = new StreamReader(m.Open())) text = r.ReadToEnd();
                        if (text.Contains("\"aaRecorder\":\"ArrowReplay\"")) k.Ours = true;
                        k.Complete = text.Contains("\"aaEnd\":true");
                        var id = FightInMeta.Match(text);
                        if (id.Success) long.TryParse(id.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out k.FightId);
                    }
                }
            }
            catch { k.Ours = false; }
            return k;
        }

        static string MoveToExtra(string path)
        {
            try
            {
                string name = "AA_" + File.GetLastWriteTime(path).ToString("yyyy-MM-dd_HH-mm", CultureInfo.InvariantCulture) + "_" + Safe(Stem(Path.GetFileName(path))) + Tail;
                string to = Unique(Path.Combine(ExtraFolder, name));
                Directory.CreateDirectory(ExtraFolder);
                File.Move(path, to);
                return to;
            }
            catch (Exception e) { Mod.Log.Warning("Moving a record to Replays/extra: " + e.Message); return null; }
        }

        // the newest KeepLast stay. Game folder: only our files that the player did not rename. Extra: AA_* files
        static void Trim(string dir, bool extra)
        {
            int keep = Mod.KeepLast.Value;
            if (keep <= 0 || string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            try
            {
                var files = new DirectoryInfo(dir).GetFiles(extra ? "AA_*" + Tail : "*" + Tail);
                Array.Sort(files, (x, y) => y.LastWriteTimeUtc.CompareTo(x.LastWriteTimeUtc));
                int n = 0;
                foreach (var f in files)
                {
                    if (!f.Name.EndsWith(Tail, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!extra) { var k = Inspect(f.FullName); if (!k.Ours || k.Renamed) continue; }
                    if (++n <= keep) continue;
                    try { f.Delete(); Mod.Log.Msg("Old record deleted: " + f.Name); } catch (Exception e) { Mod.Log.Warning("Delete " + f.Name + ": " + e.Message); }
                }
            }
            catch (Exception e) { Mod.Log.Warning("Old records: " + e.Message); }
        }

        internal static void CleanTemp()
        {
            try { if (Directory.Exists(ExtraFolder)) foreach (var f in Directory.GetFiles(ExtraFolder, "*" + Tail + ".tmp")) File.Delete(f); } catch { }
        }

        // ---- names. The game finds a fight's file only as {env}_fight_{id}.replay.zip (fight_{id}.replay.zip on prod since the
        // 02.12 hotfix: DownloadTargetResolver.FormatPattern drops "{env}_" there): Play/Download in the Replays tab
        // is File.Exists of that one name (UpdateActionButtonState 0x3026B0 → IsDownloaded 0x6FC390 → ResolveTargetFilePath
        // 0x6F6800). env comes from the REST address the game picks at start (DetectRuntimeEnvironment 0x6F6110: api…tech
        // and api…ru → "ru", api…store → "rc"). The tab lists every *.replay.zip, so a record saved while the game used the
        // other address shows Download and fails. Before the tab lists the folder, our records get the current name.
        static readonly HashSet<string> _saidTaken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal static void Rename(NetworkDownloadingService d)
        {
            var resolver = d != null ? d.TargetResolver : null;
            if (resolver == null) { Skip("downloads not ready"); return; }
            string dir = d.GetTargetDirectory(DownloadingType.Replay);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            if (!Monitor.TryEnter(_lock, 100)) { Skip("a record is being saved"); return; }   // next time
            int n = 0; string env = null;
            try
            {
                foreach (var f in Directory.GetFiles(dir, "*" + Tail))
                {
                    try
                    {
                        if (!f.EndsWith(Tail, StringComparison.OrdinalIgnoreCase)) continue;
                        long id = NameId(f);
                        if (id > 0 && SamePath(f, Resolve(resolver, id))) continue;   // already the name the game looks for
                        var k = Inspect(f);
                        if (!k.Ours || k.FightId <= 0) continue;                       // only our records
                        string to = Resolve(resolver, k.FightId);
                        if (string.IsNullOrEmpty(to) || SamePath(f, to)) continue;
                        if (File.Exists(to)) { if (_saidTaken.Add(f)) Mod.Log.Msg("Not renamed, " + Path.GetFileName(to) + " already exists: " + Path.GetFileName(f)); continue; }
                        File.Move(f, to);
                        n++;
                    }
                    catch (Exception e) { Mod.Log.Warning("Rename " + Path.GetFileName(f) + ": " + e.Message); }
                }
                if (n > 0) try { env = resolver.GetCurrentEnvironment(); } catch { }
            }
            finally { Monitor.Exit(_lock); }
            if (n > 0) Mod.Log.Msg($"{n} record(s) renamed to the game's current name ({(string.IsNullOrEmpty(env) || string.Equals(env, "prod", StringComparison.OrdinalIgnoreCase) ? "" : env + "_")}fight_<id>).");
        }

        static readonly HashSet<string> _saidSkip = new HashSet<string>();
        static void Skip(string why) { if (_saidSkip.Add(why)) Mod.Log.Msg("Record names not checked this time: " + why + "."); }

        static string Resolve(TargetResolver r, long id)
            => r.ResolveTargetFilePath(DownloadingType.Replay, id.ToString(CultureInfo.InvariantCulture));

        static long NameId(string path)
        {
            var m = FightInName.Match(Path.GetFileName(path) ?? "");
            return m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? id : 0;
        }

        static bool SamePath(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        }

        // ---- main thread: ask the game itself to read the new file, the way its Replays tab and player do
        internal static void Update()
        {
            string path = null; bool second = false;
            for (int i = 0; i < _retry.Count; i++)
                if (Time.unscaledTime >= _retry[i].Value) { path = _retry[i].Key; _retry.RemoveAt(i); second = true; break; }
            if (path == null && !_check.TryDequeue(out path)) return;
            if (!File.Exists(path))                       // renamed by the Replays tab meanwhile (the game changed its address)
                try { var r = _downloads != null && !_downloads.WasCollected ? _downloads.TargetResolver : null; long id = NameId(path); if (r != null && id > 0) path = Resolve(r, id); } catch { }
            string why = null; bool ok = false;
            try
            {
                if (ReplayStorageHelper.TryLoad(path, out ReplayFileData data) && data != null && data.Model != null)
                {
                    var info = ReplayService.ReadReplayInfo(path);
                    ok = info != null && info.HasRoomState && info.Metadata != null && info.Metadata.fightId == data.Model.Id;
                    if (!ok) why = info == null ? "no info" : !string.IsNullOrEmpty(info.Error) ? info.Error : "metadata";
                }
                else why = "model";
            }
            catch (Exception e) { why = e.Message; }
            if (ok) { Mod.Log.Msg("Record check: ok."); return; }
            if (!second) { _retry.Add(new KeyValuePair<string, float>(path, Time.unscaledTime + 2f)); return; }   // once more, in case the file was busy
            Mod.Log.Warning("Record check failed (" + why + "): moved to Replays/extra.");
            Task.Run(() => { lock (_lock) MoveToExtra(path); });
        }

        internal static string ReadText(string path, string entry)
        {
            try
            {
                using (var zip = ZipFile.OpenRead(path))
                {
                    var e = zip.GetEntry(entry);
                    if (e == null || e.Length > 65536) return null;
                    using (var r = new StreamReader(e.Open())) return r.ReadToEnd();
                }
            }
            catch { return null; }
        }

        // ---- helpers
        static string Role(NetworkRoomService room)
        {
            try
            {
                var me = room._authService != null ? room._authService.CurrentUser : null;
                if (me == null) return null;
                return me.TeamSide == TeamSide.Spectators ? "spectator" : "player";
            }
            catch { return null; }
        }

        static int TeamCount(RoomState state, TeamSide side)
        {
            try
            {
                var teams = state.Teams;
                if (teams == null || !teams.ContainsKey(side)) return 0;
                var team = teams[side];
                return team != null && team.Clients != null ? team.Clients.Count : 0;
            }
            catch { return -1; }
        }

        // il2cpp byte[] -> managed copy (array data starts after the 0x20 header on x64)
        static byte[] Managed(Il2CppStructArray<byte> a)
        {
            if (a == null) return null;
            int n = a.Length; var r = new byte[n];
            if (n > 0) Marshal.Copy(IntPtr.Add(a.Pointer, 4 * IntPtr.Size), r, 0, n);
            return r;
        }

        internal static string Json(string s)
        {
            if (s == null) return "null";
            var b = new StringBuilder("\"");
            foreach (char c in s) { if (c == '"' || c == '\\') b.Append('\\').Append(c); else if (c < ' ') b.Append(' '); else b.Append(c); }
            return b.Append('"').ToString();
        }

        static string Stem(string name) => name.EndsWith(Tail, StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - Tail.Length) : Path.GetFileNameWithoutExtension(name);

        static string Unique(string path)
        {
            if (!File.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path), stem = Stem(Path.GetFileName(path));
            for (int i = 2; i < 1000; i++) { string p = Path.Combine(dir, stem + "_" + i + Tail); if (!File.Exists(p)) return p; }
            return Path.Combine(dir, stem + "_" + DateTime.UtcNow.Ticks + Tail);
        }

        // Latin letters and digits only: under Proton the game's folder reader fails on other letters
        static string Safe(string s)
        {
            if (string.IsNullOrEmpty(s)) return "match";
            var b = new StringBuilder();
            foreach (char c in s) b.Append(c < 127 && (char.IsLetterOrDigit(c) || c == '-') ? c : '_');
            return b.Length > 40 ? b.ToString(0, 40) : b.ToString();
        }
    }

    // ------------------------------------------------------------------------------------------------- playback
    // The game plays the file (Profile → Replays → ReplayService.Play). Here: the recording player's own messages are
    // handed in while that replay runs, and a record that begins mid-match gets its room put into InProcess.
    static class Player
    {
        static ReplayService _svc;
        static bool _midMatch, _midSaid, _midFailSaid; static float _midNext;

        internal static ReplayService Service => _svc != null && !_svc.WasCollected ? _svc : null;

        internal static void Starting(ReplayService svc, string path)
        {
            _svc = svc;
            if (svc.IsBusy) return;                       // Play returns at once then (0x6D1114)
            FreedomArrowReplay.Seek.Reset(); ScenarioPause.NewReplay(); Speeds.NewReplay();
            Own.Unload();
            _midMatch = false; _midSaid = false; _midFailSaid = false; _midNext = 0f;
            if (string.IsNullOrEmpty(path)) return;
            string meta = Recorder.ReadText(path, "metadata.json");
            _midMatch = meta != null && meta.Contains("\"aaStart\":\"InProcess\"");
            if (Mod.OwnUnits.Value) Own.Load(path);
        }

        internal static void Started(ReplayService svc)
        {
            if (svc.HasError) { Own.Unload(); _midMatch = false; }
        }

        internal static void Update()
        {
            var svc = Service;
            if (svc == null || (!Own.Loaded && !_midMatch)) return;
            GalaxyConnection conn;
            try { conn = svc.Connection; } catch { return; }
            if (conn == null) { Own.Unload(); _midMatch = false; return; }        // the replay is over
            NetworkRoomService room = null;
            try { room = svc._roomService; } catch { }
            Own.Pump(conn, room);
            if (_midMatch) MidMatch(svc, conn, room);
        }

        // Play starts every record in DeploymentPhase and a record that begins later has no status change in it
        static void MidMatch(ReplayService svc, GalaxyConnection conn, NetworkRoomService room)
        {
            try
            {
                if (room == null || !room.IsReplay || svc.IsBusy || !conn.IsRecordPlaying || Time.unscaledTime < _midNext) return;
                var st = room.State;
                if (st == null) return;
                if (st.Status != RoomStatus.WaitClients && st.Status != RoomStatus.AllClientsConnected && st.Status != RoomStatus.DeploymentPhase) return;
                room.ApplyReplayRoomStatus(RoomStatus.InProcess);
                if (!_midSaid) { _midSaid = true; Mod.Log.Msg("Record begins mid-match: room set to InProcess."); }
            }
            catch (Exception e) { _midNext = Time.unscaledTime + 1f; if (!_midFailSaid) { _midFailSaid = true; Mod.Log.Warning("Mid-match record: " + e.Message); } }
        }
    }
}
