using System.Runtime.InteropServices;
using System.Text;
using MelonLoader;
using MelonLoader.Utils;
namespace FreedomArrow;

// Native crash and hang capture (Osama 29 Nov 2026 12:5x PST, thread 1573561286803980289: "regardless, we need proper crash logging, we're blind
// when the game crashes"). CrashReport.cs sends the previous session's logs on the next start, but a native crash (access violation in
// GameAssembly.dll, UnityPlayer.dll, a driver) leaves nothing in those logs: the game's own crash handler (crashpad -> Sentry) takes the minidump,
// sends it to the developers and deletes its .sentry-native run folder at the next start, before any mod runs (seen on Osama's PC 29 Nov: only the
// current run folder exists, reports/ empty). A frozen game leaves nothing at all. So this class writes its own evidence into
// UserData/FreedomArrow/diagnostics, and CrashReport attaches it to the crash report of that session:
// 1. crash-<session>.txt + .dmp: an unhandled-exception filter (kernel32 SetUnhandledExceptionFilter) writes the exception code, the faulting address
//    as module+offset, the handler thread's native stack (module+offset per frame) and a small minidump (dbghelp MiniDumpWriteDump, stacks and
//    thread info only, no heap), then hands the exception on to the filter that was there before (the game's crash handler), so Sentry still gets
//    its report. It runs on the crashing thread, so it does as little as it can and never touches the game.
// 2. hang-<session>.txt + .dmp: a watchdog thread notices when the main thread has not run OnUpdate for HangSeconds while no scene is loading, and
//    writes the same kind of minidump of the live process (the main thread's stack shows what it is stuck in). Once per session.
// The game's own handler can install its filter after ours (Sentry initialises after the mods), so the filter is re-armed at every scene load and
// chains to whatever was there. Offsets are resolved later on the deck against the GameAssembly dump of the current game build.
// Self-test (Osama's PC): an empty file UserData/FreedomArrow/diagnostics/crash-test makes the game raise a native exception 5 s after the menu;
// hang-test blocks the main thread for 2 minutes. Both files are deleted when used.
static class CrashHandler
{
    const int HangSeconds=90;
    [DllImport("kernel32.dll")] static extern IntPtr SetUnhandledExceptionFilter(IntPtr filter);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateFileW(string name,uint access,uint share,IntPtr sa,uint disposition,uint flags,IntPtr template);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool GetModuleHandleExW(uint flags,IntPtr address,out IntPtr module);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern uint GetModuleFileNameW(IntPtr module,StringBuilder name,uint size);
    [DllImport("kernel32.dll")] static extern ushort RtlCaptureStackBackTrace(uint skip,uint count,IntPtr[] frames,IntPtr hash);
    [DllImport("kernel32.dll")] static extern void RaiseException(uint code,uint flags,uint count,IntPtr args);
    [DllImport("dbghelp.dll",SetLastError=true)] static extern bool MiniDumpWriteDump(IntPtr process,uint pid,IntPtr file,int type,ref ExceptionInfo ex,IntPtr user,IntPtr cb);
    [DllImport("dbghelp.dll",SetLastError=true)] static extern bool MiniDumpWriteDump(IntPtr process,uint pid,IntPtr file,int type,IntPtr ex,IntPtr user,IntPtr cb);
    [StructLayout(LayoutKind.Sequential)] struct ExceptionInfo{public uint ThreadId;public IntPtr ExceptionPointers;public int ClientPointers;}
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int Filter(IntPtr exceptionPointers);
    // MiniDumpNormal | MiniDumpWithUnloadedModules | MiniDumpWithThreadInfo: stacks, modules and threads; no heap, so a few MB at most.
    const int DumpType=0x0|0x20|0x1000;
    const uint FromAddress=0x4,UnchangedRefcount=0x2;

    static Filter keepAlive;static IntPtr ours,previous;static string dir="",session="";
    static int fired,hangFired;static bool quitting;
    static long lastBeat=Environment.TickCount64;static volatile string phase="start";static volatile bool loading=true;
    static DateTime crashTestAt=DateTime.MaxValue;static bool hangTest;

    public static void Start(string logSession)
    {
        session=logSession;dir=Path.Combine(MelonEnvironment.UserDataDirectory,"FreedomArrow","diagnostics");Directory.CreateDirectory(dir);
        keepAlive=OnUnhandled;ours=Marshal.GetFunctionPointerForDelegate(keepAlive);
        Arm();
        var t=new Thread(Watchdog){IsBackground=true,Name="FreedomArrow crash watchdog"};t.Start();
        try{CrashCatch.Start(session,dir);}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_CRASH_CATCH off: "+e.Message);}
        MelonLogger.Msg($"FREEDOM_ARROW_CRASH_HANDLER on: filter armed (previous {previous.ToInt64():X}), hang watchdog {HangSeconds} s, files in {dir}");
    }

    // Our filter first, the one found before it (the game's crash handler) after it. Called again at every scene load, because the game's handler
    // may install itself after the mods; if ours is already in place nothing changes.
    static void Arm()
    {
        var before=SetUnhandledExceptionFilter(ours);
        if(before==ours)return;
        previous=before;
    }

    public static void Beat(){lastBeat=Environment.TickCount64;loading=false;}
    public static void Scene(string name)
    {
        phase=name;lastBeat=Environment.TickCount64;loading=true;   // the next OnUpdate ends the loading state
        try{Arm();}catch{}
        if(name=="Hangar_Scene")
        {
            try
            {
                string ct=Path.Combine(dir,"crash-test"),ht=Path.Combine(dir,"hang-test");
                if(File.Exists(ct)){File.Delete(ct);crashTestAt=DateTime.UtcNow.AddSeconds(5);MelonLogger.Msg("FREEDOM_ARROW_CRASH_HANDLER self-test: native exception in 5 s");}
                if(File.Exists(ht)){File.Delete(ht);hangTest=true;MelonLogger.Msg("FREEDOM_ARROW_CRASH_HANDLER self-test: main thread blocked for 120 s at the next frame");}
            }
            catch{}
        }
    }
    public static void Tick()
    {
        if(hangTest){hangTest=false;Thread.Sleep(120000);return;}
        if(DateTime.UtcNow>=crashTestAt){crashTestAt=DateTime.MaxValue;if(Runtime.DevBuild)Il2CppInterop.Runtime.IL2CPP.il2cpp_string_length((IntPtr)8);RaiseException(0xC0000005,1,0,IntPtr.Zero);}   // dev: a real bad read inside GameAssembly.dll (CrashCatch.cs)
    }
    public static void Stop(){quitting=true;}

    static int OnUnhandled(IntPtr ep)
    {
        if(Interlocked.Exchange(ref fired,1)==0)
        {
            try
            {
                var rec=Marshal.ReadIntPtr(ep);uint code=(uint)Marshal.ReadInt32(rec);var addr=Marshal.ReadIntPtr(rec,16);
                var sb=new StringBuilder();
                sb.Append($"crash {DateTime.UtcNow:o} session {session} scene {phase} loading {loading}\n");
                sb.Append($"exception 0x{code:X8} at 0x{addr.ToInt64():X} = {Where(addr)}; thread {GetCurrentThreadId()}; last frame {(Environment.TickCount64-lastBeat)/1000.0:F1} s before\n");
                if(code==0xC0000005){int n=Marshal.ReadInt32(rec,24);if(n>=2){long kind=Marshal.ReadIntPtr(rec,32).ToInt64(),at=Marshal.ReadIntPtr(rec,40).ToInt64();sb.Append($"access violation: {(kind==0?"read":kind==1?"write":"execute")} of 0x{at:X}\n");}}
                sb.Append("stack of the crashing thread (handler frames first):\n").Append(Stack());
                File.WriteAllText(Path.Combine(dir,$"crash-{session}.txt"),sb.ToString());
                var info=new ExceptionInfo{ThreadId=GetCurrentThreadId(),ExceptionPointers=ep,ClientPointers=0};
                Dump(Path.Combine(dir,$"crash-{session}.dmp"),(file)=>MiniDumpWriteDump(GetCurrentProcess(),GetCurrentProcessId(),file,DumpType,ref info,IntPtr.Zero,IntPtr.Zero));
            }
            catch{}
        }
        if(previous!=IntPtr.Zero&&previous!=ours){try{return Marshal.GetDelegateForFunctionPointer<Filter>(previous)(ep);}catch{}}
        return 0;   // EXCEPTION_CONTINUE_SEARCH: the OS ends the process as it would without us
    }

    static void Watchdog()
    {
        bool kept=false;
        while(!quitting)
        {
            Thread.Sleep(5000);
            if(quitting||loading||hangFired!=0)continue;
            double age=(Environment.TickCount64-lastBeat)/1000.0;
            if(age<15)kept=false;else if(!kept){kept=true;CrashReport.KeepLog();}   // the game's own handler ends a frozen game after 20 to 30 s, long before HangSeconds
            if(age<HangSeconds)continue;
            hangFired=1;
            try
            {
                string text=$"hang {DateTime.UtcNow:o} session {session} scene {phase}: the main thread has not run a frame for {age:F0} s\n"
                    +$"process {Environment.WorkingSet/1048576} MB working set\n";
                File.WriteAllText(Path.Combine(dir,$"hang-{session}.txt"),text);
                Dump(Path.Combine(dir,$"hang-{session}.dmp"),(file)=>MiniDumpWriteDump(GetCurrentProcess(),GetCurrentProcessId(),file,DumpType,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero));
                MelonLogger.Warning($"FREEDOM_ARROW_CRASH_HANDLER hang: no frame for {age:F0} s in '{phase}', dump written");
            }
            catch(Exception e){try{File.AppendAllText(Path.Combine(dir,$"hang-{session}.txt"),"dump failed: "+e.Message+"\n");}catch{}}
        }
    }

    internal static void WriteDump(string path,uint thread,IntPtr pointers)   // CrashCatch.cs
    {
        var info=new ExceptionInfo{ThreadId=thread,ExceptionPointers=pointers,ClientPointers=0};
        Dump(path,(file)=>MiniDumpWriteDump(GetCurrentProcess(),GetCurrentProcessId(),file,DumpType,ref info,IntPtr.Zero,IntPtr.Zero));
    }
    static void Dump(string path,Func<IntPtr,bool> write)
    {
        var file=CreateFileW(path,0x40000000,0,IntPtr.Zero,2,0x80,IntPtr.Zero);   // GENERIC_WRITE, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL
        if(file==new IntPtr(-1)){File.AppendAllText(path+".txt","dump file not created: error "+Marshal.GetLastWin32Error()+"\n");return;}
        bool ok=write(file);int err=Marshal.GetLastWin32Error();CloseHandle(file);
        if(!ok){try{File.Delete(path);}catch{}File.AppendAllText(Path.ChangeExtension(path,".txt"),$"minidump not written: error {err}\n");}
    }

    static string Where(IntPtr addr)
    {
        try
        {
            if(GetModuleHandleExW(FromAddress|UnchangedRefcount,addr,out var mod)&&mod!=IntPtr.Zero)
            {
                var name=new StringBuilder(260);GetModuleFileNameW(mod,name,260);
                return $"{Path.GetFileName(name.ToString())}+0x{addr.ToInt64()-mod.ToInt64():X}";
            }
        }
        catch{}
        return "(no module)";
    }

    static string Stack()
    {
        var frames=new IntPtr[62];int n=RtlCaptureStackBackTrace(0,62,frames,IntPtr.Zero);var sb=new StringBuilder();
        for(int i=0;i<n;i++)sb.Append($"  {i:D2} 0x{frames[i].ToInt64():X} {Where(frames[i])}\n");
        return n==0?"  (no frames)\n":sb.ToString();
    }

    // For CrashReport: this class's files of the crashed session (text as is, dump base64 up to 8 MB).
    public static string Report(string crashedSession)
    {
        var sb=new StringBuilder();
        try
        {
            foreach(var kind in new[]{"crash","hang"})
            {
                string t=Path.Combine(dir,$"{kind}-{crashedSession}.txt"),d=Path.Combine(dir,$"{kind}-{crashedSession}.dmp");
                if(File.Exists(t))sb.Append("== ").Append(Path.GetFileName(t)).Append('\n').Append(File.ReadAllText(t)).Append('\n');
                if(File.Exists(d))
                {
                    var fi=new FileInfo(d);sb.Append($"== {fi.Name} {fi.Length} bytes\n");
                    if(fi.Length<=8<<20)sb.Append(Convert.ToBase64String(File.ReadAllBytes(d),Base64FormattingOptions.InsertLineBreaks)).Append('\n');
                    else sb.Append("(too big to upload)\n");
                }
            }
        }
        catch(Exception e){sb.Append("(read failed: ").Append(e.Message).Append(")\n");}
        return sb.Length>0?sb.ToString():"(no crash handler files for that session)\n";
    }

    // Windows keeps the faulting module and offset of every crash (Application log, event 1000) and every hang (1002). Not on Wine/Proton.
    public static string EventLog()
    {
        try
        {
            var psi=new System.Diagnostics.ProcessStartInfo("wevtutil.exe","qe Application \"/q:*[System[(EventID=1000 or EventID=1002)]]\" /c:6 /rd:true /f:text")
                {CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
            using var p=System.Diagnostics.Process.Start(psi);if(p==null)return "(not started)\n";
            string text=p.StandardOutput.ReadToEnd();if(!p.WaitForExit(10000)){try{p.Kill();}catch{}return "(timed out)\n";}
            var pieces=text.Replace("\r","").Split("\nEvent[");var keep=new List<string>();
            for(int i=0;i<pieces.Length;i++)if(pieces[i].Contains("BrokenArrow"))keep.Add(i==0?pieces[i]:"Event["+pieces[i]);
            return keep.Count>0?string.Join("\n",keep)+"\n":"(no BrokenArrow events among the last 6)\n";
        }
        catch(Exception e){return "(unavailable: "+e.Message+")\n";}
    }
}
