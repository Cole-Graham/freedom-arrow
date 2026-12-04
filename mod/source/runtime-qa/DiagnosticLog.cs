using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MelonLoader;
namespace FreedomArrow;

// Independent, bounded evidence. A logging failure must never disable gameplay or scoring.
static class DiagnosticLog
{
    const long MaxBytes=16*1024*1024;   // 4 MB before the missile-hp lead log (15 Nov 2026)
    const int KeepSessions=8;
    static readonly object Gate=new();
    static StreamWriter writer;
    static long bytes;
    static int sequence;
    static long nextHeartbeat;
    static bool subscribed;
    // Lateralus 3 Dec 2026 (thread Lateralus3): "is it possible to have the mod automatically clean up diagnostics files and the .zip files in that
    // directory that are older than 5 days" / "go". At each game start, every file directly in UserData/FreedomArrow/diagnostics last written more
    // than 5 days ago is deleted: runtime/aa-targeting .jsonl, match-*.log, test-logs-*.zip, crash/hang dumps and notes. Kept whatever their age:
    // last-session.json (crash detection) and the crash-test / hang-test trigger files. Files of this session are new, so never old enough.
    const int KeepDays=5;
    static readonly HashSet<string> KeepNames=new(StringComparer.OrdinalIgnoreCase){"last-session.json","crash-test","hang-test"};
    static void CleanOld(string directory,string pattern="*")
    {
        int n=0,failed=0;long freed=0;var cutoff=DateTime.UtcNow.AddDays(-KeepDays);
        foreach(var f in new DirectoryInfo(directory).GetFiles(pattern))
        {
            if(KeepNames.Contains(f.Name)||f.LastWriteTimeUtc>=cutoff)continue;
            try{long len=f.Length;f.Delete();n++;freed+=len;}catch{failed++;}
        }
        if(n>0||failed>0)MelonLogger.Msg($"FREEDOM_ARROW_DIAGNOSTICS cleanup {Path.GetFileName(directory)}: {n} file(s) older than {KeepDays} days deleted, {freed/1048576.0:0.#} MB freed{(failed>0?$", {failed} in use or locked":"")}");
    }
    public static void Start(string root,string version)
    {
        try
        {
            string directory=Path.Combine(root,"diagnostics");
            Directory.CreateDirectory(directory);
            CleanOld(directory);
            // Lateralus 4 Dec 2026 (logging audit): the conquest logs (events, shots, state .jsonl) in UserData/FAConquestPrototype pile up too.
            try{string conquest=Path.Combine(Directory.GetParent(root)!.FullName,"FAConquestPrototype");if(Directory.Exists(conquest))CleanOld(conquest,"*.jsonl");}catch{}
            foreach(var old in new DirectoryInfo(directory).GetFiles("runtime-*.jsonl")
                .OrderByDescending(f=>f.LastWriteTimeUtc).Skip(KeepSessions-1))
                try{old.Delete();}catch{ }
            string path=Path.Combine(directory,$"runtime-{DateTime.UtcNow:yyyyMMdd-HHmmssfffffff}-{Environment.ProcessId}.jsonl");
            lock(Gate)
            {
                writer?.Dispose();
                writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.ReadWrite),new UTF8Encoding(false)){AutoFlush=true,NewLine="\n"};
                bytes=0;sequence=0;nextHeartbeat=0;
            }
            string gameRoot=Directory.GetParent(Directory.GetParent(root).FullName).FullName;
            string mods=Path.Combine(gameRoot,"Mods");
            var hashes=Directory.Exists(mods)?Directory.GetFiles(mods,"*.dll").OrderBy(f=>f).Take(128)
                .Select(f=>new{file=Path.GetFileName(f),sha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))).ToLowerInvariant()}).ToArray():null;
            Write("session_start",new{version,clr=Environment.Version.ToString(),pointerBytes=IntPtr.Size,mods=hashes,
                maxBytes=MaxBytes,keepSessions=KeepSessions,nativeDumpRequired=true});
            if(!subscribed)
            {
                subscribed=true;
                AppDomain.CurrentDomain.UnhandledException+=ManagedUnhandled;
            }
            MelonLogger.Msg("FREEDOM_ARROW_DIAGNOSTICS "+path);
        }
        catch(Exception e){StopAfterFailure(e);}
    }
    public static void Write(string kind,object data)
    {
        lock(Gate)
        {
            if(writer==null)return;
            try
            {
                string line=JsonSerializer.Serialize(new{sequence=++sequence,utc=DateTime.UtcNow,pid=Environment.ProcessId,kind,data});
                int size=Encoding.UTF8.GetByteCount(line)+1;
                if(bytes+size>MaxBytes-512)
                {
                    writer.WriteLine(JsonSerializer.Serialize(new{sequence=++sequence,utc=DateTime.UtcNow,pid=Environment.ProcessId,kind="log_limit",data=new{maxBytes=MaxBytes}}));
                    writer.Dispose();writer=null;
                    MelonLogger.Warning("FREEDOM_ARROW_DIAGNOSTICS size limit reached; gameplay continues");
                    return;
                }
                writer.WriteLine(line);bytes+=size;
            }
            catch(Exception e){StopAfterFailure(e);}
        }
    }
    static void ManagedUnhandled(object sender,UnhandledExceptionEventArgs e)
        =>Write("managed_unhandled",new{e.IsTerminating,error=e.ExceptionObject.ToString()});
    public static void Heartbeat()
    {
        long now=Stopwatch.GetTimestamp();
        if(now<nextHeartbeat)return;
        nextHeartbeat=now+10*Stopwatch.Frequency;
        Write("heartbeat",new{applied=Runtime.IsApplied,supply=SupplyStealth.Status()});
    }
    public static void Close(string reason)
    {
        Write("session_close",new{reason});
        lock(Gate){writer?.Dispose();writer=null;}
    }
    static void StopAfterFailure(Exception e)
    {
        try{writer?.Dispose();}catch{ }
        writer=null;
        MelonLogger.Error("FREEDOM_ARROW_DIAGNOSTICS_FAILED: logging off; gameplay continues. "+e);
    }
}
