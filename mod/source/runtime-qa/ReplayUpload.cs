using System.Net;
using System.Net.Http;
using MelonLoader;
namespace FreedomArrow;
// Every player's replay of every online match goes to the server (Osama 3 Dec 2026, thread 1573561286803980289: "After each game would it be
// possible for the server to get one replay from each user?"; "We only store them for 7 days. Ranked are kept permanently"; "For now we do every
// player for debugging"; "Would this lag players with poor internet? Especially our Chinese players").
// After a match, back in the menus, the replay the recorder wrote (Downloads/Replays/[env_]fight_<fight>.replay.zip, once it has not changed for
// 20 s, so MatchRecord has added freedom-arrow/match.json) is posted to https://freedomarrow.app/replays/upload. The Worker stores it in the
// private bucket under replays/ranked/... (kept) or replays/casual/... (a bucket rule removes it after 7 days).
// Poor connections: one upload at a time on a background thread, at most 128 KB/s, and only in the menus; when a battle starts the upload stops
// and starts again from the beginning at the next return to the menus. A file is tried 3 times, then left alone. The game never waits for it.
static class ReplayUpload
{
    static readonly string Url=FaSite.Root+"/replays/upload";const string Key="ISX9XIxTlI3LO85gxWK0ePRar6eeQ8eI";   // the same not-secret key as LogUpload
    const int BytesPerSecond=128*1024,MaxBytes=32*1024*1024,Tries=3;
    sealed class Item{public long fight;public bool ranked;public int tries;public DateTime since;}
#nullable disable
    static readonly List<Item> pending=new();
    static readonly HttpClient http=new(){Timeout=Timeout.InfiniteTimeSpan};
    static string replayDir="";static bool ranked;static int busy;static CancellationTokenSource battle=new();
    // LogUpload.SceneLoaded: a battle starts (inBattle) or the menus are back after one (fight = that battle's FightId).
    public static void BattleStarted()
    {
        battle.Cancel();battle=new();
        try{ranked=RankedMenu.InRankedLobby;}catch{ranked=false;}
    }
    public static void MenusAfterBattle(long fight,string persistentDataPath)
    {
        replayDir=Path.Combine(persistentDataPath,"Downloads","Replays");
        lock(pending)if(fight>0&&!pending.Any(p=>p.fight==fight))pending.Add(new Item{fight=fight,ranked=ranked,since=DateTime.UtcNow});
        Next();
    }
    static void Next()
    {
        Item item;
        lock(pending){pending.RemoveAll(p=>p.tries>=Tries||DateTime.UtcNow-p.since>TimeSpan.FromHours(24));item=pending.FirstOrDefault();}
        if(item==null||LogUpload.Session.Length==0||Interlocked.CompareExchange(ref busy,1,0)!=0)return;
        var stop=battle.Token;
        _=Run(item,stop);   // runs on until its first await (a file listing), then off the main thread
    }
    static async Task Run(Item item,CancellationToken stop)
    {
        try{if(await (Send(item,stop)).ConfigureAwait(false)){lock(pending)pending.Remove(item);}}
        catch(OperationCanceledException){MelonLogger.Msg($"FREEDOM_ARROW_REPLAY_UPLOAD fight {item.fight}: stopped for the battle, again in the menus");}
        catch(Exception e){item.tries++;MelonLogger.Warning($"FREEDOM_ARROW_REPLAY_UPLOAD fight {item.fight} try {item.tries}/{Tries} failed: {e.Message}");}
        finally{busy=0;}
    }
    static async Task<bool> Send(Item item,CancellationToken stop)
    {
        await Task.Yield();   // leave the caller (main thread) at once
        await Task.Run(()=>{},stop).ConfigureAwait(false);   // ConfigureAwait(false) everywhere below: the work stays off Unity's main thread
        // Wait (up to 3 min) for the recorder and MatchRecord to finish the file.
        FileInfo file=null;
        for(int i=0;i<36&&!stop.IsCancellationRequested;i++)
        {
            file=Directory.Exists(replayDir)?new DirectoryInfo(replayDir).GetFiles($"*fight_{item.fight}.replay.zip").OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault():null;
            if(file!=null&&DateTime.UtcNow-file.LastWriteTimeUtc>TimeSpan.FromSeconds(20))break;
            file=null;await (Task.Delay(5000,stop)).ConfigureAwait(false);
        }
        stop.ThrowIfCancellationRequested();
        if(file==null){item.tries=Tries;MelonLogger.Msg($"FREEDOM_ARROW_REPLAY_UPLOAD fight {item.fight}: no replay file (not recorded), skipped");return false;}
        if(file.Length>MaxBytes){item.tries=Tries;MelonLogger.Msg($"FREEDOM_ARROW_REPLAY_UPLOAD fight {item.fight}: {file.Length/1048576} MB, over the 32 MB limit, skipped");return false;}
        var bytes=await (File.ReadAllBytesAsync(file.FullName,stop)).ConfigureAwait(false);
        var started=DateTime.UtcNow;
        var req=new HttpRequestMessage(HttpMethod.Post,Url){Content=new Slow(bytes)};
        req.Content.Headers.ContentLength=bytes.Length;
        void H(string n,string v)=>req.Headers.TryAddWithoutValidation("X-FA-"+n,Uri.EscapeDataString(v??""));
        req.Headers.TryAddWithoutValidation("X-FA-Key",Key);
        H("SteamId",LogUpload.SteamId);H("Player",LogUpload.Player);H("Session",LogUpload.Session);H("Version",LogUpload.Version);
        H("Fight",item.fight.ToString());H("Ranked",item.ranked?"1":"0");H("Day",DateTime.UtcNow.ToString("yyyy-MM-dd"));
        var res=await (http.SendAsync(req,stop)).ConfigureAwait(false);
        if(!res.IsSuccessStatusCode)throw new HttpRequestException($"HTTP {(int)res.StatusCode}");
        MelonLogger.Msg($"FREEDOM_ARROW_REPLAY_UPLOAD fight {item.fight} {(item.ranked?"ranked":"casual")} {bytes.Length/1024} KB sent in {(DateTime.UtcNow-started).TotalSeconds:F0} s");
        return true;
    }
    // Request body written at most BytesPerSecond, in 16 KB pieces.
    sealed class Slow:HttpContent
    {
        readonly byte[] data;public Slow(byte[] d){data=d;}
        protected override async Task SerializeToStreamAsync(Stream s,TransportContext c)
        {
            const int piece=16*1024;var t0=DateTime.UtcNow;
            for(int off=0;off<data.Length;off+=piece)
            {
                await (s.WriteAsync(data.AsMemory(off,Math.Min(piece,data.Length-off)))).ConfigureAwait(false);
                var ahead=TimeSpan.FromSeconds((off+piece)/(double)BytesPerSecond)-(DateTime.UtcNow-t0);
                if(ahead>TimeSpan.Zero)await (Task.Delay(ahead)).ConfigureAwait(false);
            }
        }
        protected override bool TryComputeLength(out long length){length=data.Length;return true;}
    }
}
