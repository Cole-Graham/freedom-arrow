// Raw SignalR JSON client that talks like ArrowQueue's HubLink: direct WebSocket, 0x1e frames, no negotiate.
using System.Net.WebSockets; using System.Text; using System.Text.Json; using System.Collections.Concurrent;
var url = args.Length > 0 ? args[0] : "ws://127.0.0.1:8651/hubs/game";
int fails = 0; void Check(bool ok, string what) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }
var a = await C.Open(url, "76561190000000001", "Alpha"); var b = await C.Open(url, "76561190000000002", "Bravo");
const string build = "fa-0.6-test";
var ha = await a.Invoke("HelloKeyed", a.Id, a.Name, build, "0.10.31", "", "k"); Check(ha.GetProperty("ok").GetBoolean(), "HelloKeyed ok");
await b.Invoke("HelloUnverified", b.Id, b.Name, build, "0.10.31", "FA 0.6.0-dev.11");
var snap = await a.Invoke("SubscribeDirectory", build); Check(snap.GetProperty("players").GetArrayLength() == 2, "directory snapshot has 2 players");
var online = await b.Invoke("GetOnlinePlayers");
var fb = online.EnumerateArray().First(x => x.GetProperty("player").GetProperty("steamId").GetString() == b.Id).GetProperty("player"); Check(fb.GetProperty("version").GetString() == "0.6.0-dev.11" && fb.GetProperty("pack").GetString() == "", "FA player shows FA version, no pack label"); Check(online.GetArrayLength() == 2 && online[0].GetProperty("player").GetProperty("name").GetString() != null, "GetOnlinePlayers 2 with names");
// mod lobbies have no search since 9 Dec 2026 (Program.cs FindMatch): the host opens his game lobby to the list, the others join from it
try { await a.Invoke("FindMatch", "1v1"); Check(false, "a search outside ranked is refused"); } catch (Exception e) { Check(e.Message.Contains("no search"), "a search outside ranked is refused: " + e.Message); }
var lobby = (await a.Invoke("OpenExistingLobby", "1v1", 0, JsonSerializer.SerializeToElement(new { scenario = "TestMap", playerCount = 1, slotsA = 0, slotsB = 1 }))).GetString()!; Check(lobby.Length > 0, "A opens lobby " + lobby);
var ra = await a.Invoke("JoinLobby", lobby); Check(ra[0].GetProperty("isHost").GetBoolean(), "A is host in roster");
var list = await b.Invoke("GetLobbyList", build); Check(list.GetArrayLength() == 1 && list[0].GetProperty("sameBuild").GetBoolean(), "B sees 1 same-build lobby");
await a.Invoke("ReportGameLobby", lobby, JsonSerializer.SerializeToElement(new { invite = new { ip = "1.2.3.4", password = "pw", md5 = "m", port = 7777, proxyPort = 0, instanceId = 1, lobbyType = 3 }, scenario = "TestMap", playerCount = 1, slotsA = 0, slotsB = 1 }));
await b.Invoke("JoinOpenLobby", lobby);
var mfb = await b.Wait("MatchFound"); Check(mfb.GetProperty("lobbyId").GetString() == lobby, "B joins A's lobby from the list");
var rb = await b.Invoke("JoinLobby", lobby); Check(rb.GetArrayLength() == 2, "roster 2 players");
var jg = await b.Wait("JoinGameServer"); Check(jg.GetProperty("invite").GetProperty("ip").GetString() == "1.2.3.4", "B got host invite");
var pj = await a.WaitWhere("PlayerJoined", e => e.GetProperty("player").GetProperty("steamId").GetString() == b.Id); Check(pj.GetProperty("player").GetProperty("steamId").GetString() == b.Id, "A told B joined");
await b.Invoke("ConfirmJoined", lobby);
await a.Invoke("ReportStarted", lobby);
var ms = await b.Wait("MatchStarted"); Check(ms.GetProperty("lobbyId").GetString() == lobby, "B MatchStarted");
var sess = await b.Invoke("GetSessionState"); Check(sess.GetProperty("status").GetString() == "battle", "B status battle");
// deployment: the client asks for DeployReady3 and falls back to DeployReady2 on a hub without it
var d3 = await a.Invoke("DeployReady3", "m1", 1, 2, "A"); Check(d3.GetProperty("ready").GetInt32() == 1 && d3.GetProperty("readyA").GetInt32() == 1 && d3.GetProperty("readyB").GetInt32() == 0, "DeployReady3: one ready, in team A");
var d2 = await b.Invoke("DeployReady2", "m1", 1, 2); Check(d2.GetProperty("ready").GetInt32() == 2, "DeployReady2 in the same match: two ready");
var d4 = await a.Invoke("DeployReady3", "m1", -1, 2, "A"); Check(d4.GetProperty("ready").GetInt32() == 2 && d4.GetProperty("readyA").GetInt32() == -1 && d4.GetProperty("readyB").GetInt32() == -1, "a ready player without a team: no team counts, the panel fills from the total");
var d5 = await b.Invoke("DeployReady3", "m1", -1, 2, "A"); Check(d5.GetProperty("readyA").GetInt32() == 2 && d5.GetProperty("readyB").GetInt32() == 0, "team known again: two ready in team A");
// ready sounds: own team only, 4 per player in 10 s, the 5th change mutes his sounds for 15 s
async Task<(int up, int down, int ready)> Snd(int state, string match = "m2") { var r = await a.Invoke("DeployReady3", match, state, 9, "A"); return (r.GetProperty("soundUp").GetInt32(), r.GetProperty("soundDown").GetInt32(), r.GetProperty("ready").GetInt32()); }
await Snd(-1); Check(await Snd(1) == (1, 0, 1) && await Snd(1) == (1, 0, 1), "ready: one sound, the same state again none");
await Snd(0); await Snd(1); var lu = await a.Invoke("DeployReady3", "m2", -1, 9, "A"); Check(lu.GetProperty("soundLastUp").GetBoolean(), "the last sound was ready"); Check(await Snd(0) == (2, 2, 0), "4 sounds in a row");
Check(await Snd(1) == (2, 2, 1), "5th change: counted as ready, no sound");
var mate = await b.Invoke("DeployReady3", "m2", 1, 9, "A"); Check(mate.GetProperty("soundUp").GetInt32() == 3 && mate.GetProperty("soundDown").GetInt32() == 2, "a team mate still has his own sounds");
var foe = await b.Invoke("DeployReady3", "m3", -1, 9, "B"); await Snd(-1, "m3"); await Snd(1, "m3"); foe = await b.Invoke("DeployReady3", "m3", -1, 9, "B"); Check(foe.GetProperty("ready").GetInt32() == 1 && foe.GetProperty("soundUp").GetInt32() == 0, "the enemy gets no sound");
await Task.Delay(11_000); Check(await Snd(0) == (3, 2, 1), "11 s later: still muted");
await Task.Delay(4_500); Check(await Snd(1) == (4, 2, 2), "after 15 s: sounds again");
await Snd(-1, "m4"); await Snd(1, "m4"); await Snd(0, "m4"); await Snd(1, "m4"); await Snd(0, "m4"); await Task.Delay(10_200); Check(await Snd(1, "m4") == (3, 2, 1), "4 sounds, then 10 s: the count starts again");
// the last player of both teams starts the countdown: its beeps, no ready sound
async Task<(int up, int down, bool go)> Last(dynamic p, int state, string team) { JsonElement r = await p.Invoke("DeployReady3", "m5", state, 2, team); return (r.GetProperty("soundUp").GetInt32(), r.GetProperty("soundDown").GetInt32(), r.GetProperty("goAt").GetInt64() > 0); }
await Last(a, -1, "A"); await Last(b, -1, "B"); Check(await Last(a, 1, "A") == (1, 0, false), "first of two players ready: a sound");
Check(await Last(b, 1, "B") == (0, 0, true) && await Last(a, -1, "A") == (1, 0, true), "last player ready: countdown, no sound for either team");
Check(await Last(b, 0, "B") == (0, 1, false) && await Last(b, 1, "B") == (0, 1, true), "he takes it back: a not ready sound; ready again: countdown, no sound");
var upd = await a.Wait("DirectoryUpdated"); Check(upd.GetProperty("updates").GetArrayLength() >= 1, "directory updates arrive");
var inv = await a.Invoke("PartyAction", "invite", b.Id, null); Check(inv.GetProperty("party").GetProperty("members").GetArrayLength() == 1, "party created");
var bst = await b.Invoke("PartyAction", "state", null, null); var pid = bst.GetProperty("incoming")[0].GetProperty("partyId").GetString();
var acc = await b.Invoke("PartyAction", "accept", null, pid); Check(acc.GetProperty("party").GetProperty("members").GetArrayLength() == 2, "party accept → 2 members");
try { await a.Invoke("JoinOpenLobby", "nope"); Check(false, "error expected"); } catch (Exception e) { Check(e.Message.Contains("no_lobby"), "error code text: " + e.Message); }
await b.Close();   // the hub keeps a dropped player for ReconnectGraceSec
var gone = await a.WaitWhere("DirectoryUpdated", e => e.GetProperty("updates").EnumerateArray().Any(u => u.GetProperty("kind").GetString() == "player.removed"), 60); Check(gone.ValueKind == JsonValueKind.Object, "player.removed on disconnect");
Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails;

sealed class C
{
    public string Id = "", Name = ""; ClientWebSocket ws = new(); int inv; 
    ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> pending = new();
    List<(string t, JsonElement a)> events = new(); SemaphoreSlim evs = new(0);
    public static async Task<C> Open(string url, string id, string name)
    {
        var c = new C { Id = id, Name = name }; c.ws.Options.SetRequestHeader("User-Agent", "ArrowQueue/0.10.31");
        await c.ws.ConnectAsync(new Uri(url), default); await c.Send("{\"protocol\":\"json\",\"version\":1}");
        _ = c.Loop(); await Task.Delay(200); return c;
    }
    Task Send(string s) => ws.SendAsync(Encoding.UTF8.GetBytes(s + "\u001e"), WebSocketMessageType.Text, true, default);
    async Task Loop()
    {
        var buf = new byte[1 << 16]; var sb = new StringBuilder();
        while (ws.State == WebSocketState.Open)
        {
            WebSocketReceiveResult r; try { r = await ws.ReceiveAsync(buf, default); } catch { return; }
            sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count));
            var all = sb.ToString(); int i;
            while ((i = all.IndexOf('\u001e')) >= 0)
            {
                var msg = all[..i]; all = all[(i + 1)..];
                if (msg.Length == 0) continue; var j = JsonDocument.Parse(msg).RootElement;
                int type = j.TryGetProperty("type", out var t) ? t.GetInt32() : 0;
                if (type == 3) { var id = j.GetProperty("invocationId").GetString()!; if (pending.TryRemove(id, out var tcs)) { if (j.TryGetProperty("error", out var er)) tcs.SetException(new Exception(er.GetString())); else tcs.SetResult(j.TryGetProperty("result", out var res) ? res.Clone() : default); } }
                else if (type == 1) { lock (events) events.Add((j.GetProperty("target").GetString()!, j.GetProperty("arguments").GetArrayLength() > 0 ? j.GetProperty("arguments")[0].Clone() : default)); evs.Release(); }
            }
            sb.Clear(); sb.Append(all);
        }
    }
    public async Task<JsonElement> Invoke(string m, params object?[] a)
    {
        var id = (++inv).ToString(); var tcs = new TaskCompletionSource<JsonElement>(); pending[id] = tcs;
        await Send(JsonSerializer.Serialize(new { type = 1, invocationId = id, target = m, arguments = a }));
        var done = await Task.WhenAny(tcs.Task, Task.Delay(5000)); if (done != tcs.Task) throw new Exception("timeout " + m); return await tcs.Task;
    }
    public Task<JsonElement> Wait(string t) => WaitWhere(t, _ => true);
    public async Task<JsonElement> WaitWhere(string t, Func<JsonElement, bool> f, int seconds = 5)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            lock (events) { var k = events.FindIndex(e => e.t == t && f(e.a)); if (k >= 0) { var e = events[k]; events.RemoveAt(k); return e.a; } }
            await evs.WaitAsync(200);
        }
        throw new Exception("no event " + t);
    }
    public Task Close() => ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", default);
}
