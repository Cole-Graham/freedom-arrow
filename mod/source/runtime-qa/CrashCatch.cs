using System.Runtime.InteropServices;
using System.Text;
using MelonLoader;
namespace FreedomArrow;
// A minidump of an access violation in the game's own code, dev builds only (Virgil V519-5 for Osama, 30 Dec 2026). CrashHandler.cs waits for the unhandled-exception filter; in all 17
// crashes that Windows recorded from 10 to 30 Dec it wrote nothing, so something ends the process before that filter runs. This one sees the exception first (vectored handler, last
// in the list, so .NET has already taken its own null references). The handler is 120 bytes of machine code, not C#: .NET code must not run on a thread that has just crashed.
// It acts once a session, only on 0xC0000005 with the address inside GameAssembly.dll or UnityPlayer.dll: it wakes the waiting thread below and holds the crashed thread, up to
// 20 s, while that one writes crash-<session>.txt and .dmp. Then the exception goes on as it would without us.
// The text names the address and every return address into those modules on the crashed stack: with the dump of the game build that gives the callers.
static class CrashCatch
{
    [DllImport("kernel32.dll")] static extern IntPtr VirtualAlloc(IntPtr at,nuint size,uint type,uint protect);
    [DllImport("kernel32.dll")] static extern bool VirtualProtect(IntPtr at,nuint size,uint protect,out uint old);
    [DllImport("kernel32.dll")] static extern IntPtr AddVectoredExceptionHandler(uint first,IntPtr handler);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateEventW(IntPtr sa,bool manual,bool set,string name);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module,string name);
    [DllImport("kernel32.dll")] static extern bool SetEvent(IntPtr h);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h,uint ms);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr process,IntPtr at,byte[] into,nuint size,out nuint read);
    // push rbx; code == 0xC0000005? address in module 1 or 2? first time? keep the pointers and the thread id, SetEvent(1), WaitForSingleObject(2, 20 s); return 0 (go on searching).
    // Source and listing: docs/development/crash-catch.md. Data from byte 128: base 1, size 1, base 2, size 2, fired, pointers, thread, event 1, SetEvent, event 2, WaitForSingleObject.
    static readonly byte[] Code=Convert.FromHexString(
        "534883EC204889CB488B018138050000C0755D488B40104C8D05620000004889C2492B10493B5008720D4889C2492B5010493B50187339B80100000041874020"+
        "85C0752C49895828658B04254800000041894030498B483841FF50404C8D051D000000498B4848BA204E000041FF505031C04883C4205BC30F1F840000000000");
    const int Data=128;
    static IntPtr stub,woke,done;static string file="";static readonly List<(string name,long at,long size)> mods=new();
    public static void Start(string session,string dir)
    {
        if(!Runtime.DevBuild)return;
        foreach(var n in new[]{"GameAssembly.dll","UnityPlayer.dll"}){var m=GetModuleHandleW(n);if(m==IntPtr.Zero)throw new InvalidOperationException(n+" not loaded");mods.Add((n,m.ToInt64(),(uint)Marshal.ReadInt32(m,Marshal.ReadInt32(m,0x3C)+0x50)));}
        if(Code.Length!=Data)throw new InvalidOperationException("stub length "+Code.Length);
        file=Path.Combine(dir,$"crash-{session}");woke=CreateEventW(IntPtr.Zero,true,false,null!);done=CreateEventW(IntPtr.Zero,true,false,null!);
        var k=GetModuleHandleW("kernel32.dll");stub=VirtualAlloc(IntPtr.Zero,4096,0x3000,4);if(stub==IntPtr.Zero)throw new InvalidOperationException("no memory for the stub");
        Marshal.Copy(Code,0,stub,Code.Length);var d=new long[]{mods[0].at,mods[0].size,mods[1].at,mods[1].size,0,0,0,woke.ToInt64(),GetProcAddress(k,"SetEvent").ToInt64(),done.ToInt64(),GetProcAddress(k,"WaitForSingleObject").ToInt64()};
        Marshal.Copy(d,0,stub+Data,d.Length);
        if(!VirtualProtect(stub,4096,0x40,out _))throw new InvalidOperationException("stub not executable");
        new Thread(Wait){IsBackground=true,Name="FreedomArrow crash catch"}.Start();
        if(AddVectoredExceptionHandler(0,stub)==IntPtr.Zero)throw new InvalidOperationException("handler refused");
        MelonLogger.Msg("FREEDOM_ARROW_CRASH_CATCH on: first access violation in GameAssembly.dll or UnityPlayer.dll writes crash-"+session);
    }
    static void Wait()
    {
        WaitForSingleObject(woke,0xFFFFFFFF);
        try
        {
            var ep=Marshal.ReadIntPtr(stub+Data+40);uint thread=(uint)Marshal.ReadInt32(stub+Data+48);var rec=Marshal.ReadIntPtr(ep);var ctx=Marshal.ReadIntPtr(ep,8);
            long at=Marshal.ReadInt64(rec,16);var sb=new StringBuilder();
            sb.Append($"crash {DateTime.UtcNow:o} caught at first sight (CrashCatch.cs)\nexception 0xC0000005 at 0x{at:X} = {Where(at)}; thread {thread}\n");
            if(Marshal.ReadInt32(rec,24)>=2){long kind=Marshal.ReadInt64(rec,32);sb.Append($"access violation: {(kind==0?"read":kind==1?"write":"execute")} of 0x{Marshal.ReadInt64(rec,40):X}\n");}
            string[] names={"rax","rcx","rdx","rbx","rsp","rbp","rsi","rdi","r8","r9","r10","r11","r12","r13","r14","r15"};
            for(int i=0;i<16;i++)sb.Append($"{names[i]}={Marshal.ReadInt64(ctx,0x78+8*i):X} ");
            sb.Append("\naddresses of the game's code on the crashed stack, newest first (a list, not an exact call chain):\n").Append(Stack(Marshal.ReadInt64(ctx,0x98)));
            File.WriteAllText(file+".txt",sb.ToString());
            CrashHandler.WriteDump(file+".dmp",thread,ep);
        }
        catch(Exception e){try{File.AppendAllText(file+".txt","catch failed: "+e.Message+"\n");}catch{}}
        SetEvent(done);
    }
    static string Where(long at){foreach(var m in mods)if((ulong)(at-m.at)<(ulong)m.size)return $"{m.name}+0x{at-m.at:X}";return "";}
    static string Stack(long sp)
    {
        var sb=new StringBuilder();int n=0;var page=new byte[4096];
        for(int p=0;p<8&&n<60;p++)
        {
            if(!ReadProcessMemory(new IntPtr(-1),new IntPtr(sp+4096L*p),page,4096,out var got)||got==0)break;
            for(int i=0;i+8<=(int)got&&n<60;i+=8){var w=Where(BitConverter.ToInt64(page,i));if(w=="")continue;sb.Append($"  sp+0x{4096*p+i:X4} {w}\n");n++;}
        }
        return n==0?"  (none)\n":sb.ToString();
    }
}
