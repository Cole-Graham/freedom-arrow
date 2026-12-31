using System.Diagnostics;
using System.Runtime.InteropServices;
using MelonLoader;

namespace FreedomArrow.Conquest;
// Pinned native call sites, not native-to-managed detours. ScrollForward checks the cursor target first;
// Update then checks it again and skips its altitude zoom when that second check succeeds. Both must
// return false for wheel input to pass through unit labels. Other camera controls and UI gates remain native.
public sealed partial class Prototype
{
    // BA 1.2.2.1 (16 Nov 2026): both call sites moved by -0x680 with identical bytes (old 0x7B3B19, 0x7C0FCB; found by
    // surrounding-byte search, twin site 0x7C02B9 -> 0x7BFC39 moved the same). The byte check below still guards every write.
    // BA build 27034064 (1 Dec 2026): sites 0x7B3499 -> 0x873D99 and 0x7C094B -> 0x88DBBB (calls to the same two functions with the same
    // test/jne tails; twin 0x7BFC39 -> 0x88CEA9). Call operands changed with the new callee addresses.
    // BA build 27085931 (2 Dec 2026 hotfix): both sites moved +0x320 (0x873D99 -> 0x8740B9, 0x88DBBB -> 0x88DEDB), identical call/tail bytes.
    // BA 1.5.0 (27387233): 0x88D009, 0x89B2D7. Steam build 27471703 (17 Dec 2026): both sites +0x90 with identical call and tail bytes
    // (the callees moved the same). The other call at 0x89A639 must stay unchanged.
    // BA 1.5.0.2 hotfix (Steam build 27569374, 21 Dec 2026): both sites +0xB0 (0x88D149, 0x89B417), identical call and tail bytes; the other
    // call moved to 0x89A6E9 and stays unchanged.
    internal static readonly int[] ZoomCallRvas={0x88D149,0x89B417};
    internal static readonly byte[][] ZoomCallsOld={new byte[]{0xE8,0x12,0x03,0x00,0x00},new byte[]{0xE8,0x54,0x23,0xFF,0xFF}};
    internal static readonly byte[][] ZoomTails={new byte[]{0x84,0xC0,0x0F,0x85,0xAD,0x02,0x00,0x00},new byte[]{0x84,0xC0,0x0F,0x85,0x88,0x00,0x00,0x00}};
    internal static readonly byte[] ZoomCallNew={0x31,0xC0,0x90,0x90,0x90};
    [DllImport("kernel32.dll")] static extern bool VirtualProtect(IntPtr address,UIntPtr size,uint protect,out uint old);
    [DllImport("kernel32.dll")] static extern bool FlushInstructionCache(IntPtr process,IntPtr address,UIntPtr size);

    // Validate the complete pair before any write. Accept our earlier one-site patch and repeat installs.
    // free = our patch (the wheel only zooms), false = the game's own code (zooming in on a unit makes the camera follow it).
    internal static bool[] PlanCameraZoom(byte[][] current,bool free=true)
    {
        if(current.Length!=ZoomCallRvas.Length)throw new ArgumentException("expected both camera call sites");
        var change=new bool[current.Length];
        for(int i=0;i<current.Length;i++)
        {
            var bytes=current[i];
            if(bytes.Length!=13||!bytes.Skip(5).SequenceEqual(ZoomTails[i])||
                (!bytes.Take(5).SequenceEqual(ZoomCallsOld[i])&&!bytes.Take(5).SequenceEqual(ZoomCallNew)))
                throw new InvalidOperationException($"unexpected camera code at RVA {ZoomCallRvas[i]:X}; camera patch aborted before writes");
            change[i]=!bytes.Take(5).SequenceEqual(free?ZoomCallNew:ZoomCallsOld[i]);
        }
        return change;
    }
    static void WriteCameraZoom(IntPtr at,byte[] bytes)
    {
        if(!VirtualProtect(at,(UIntPtr)5,0x40,out uint old))throw new InvalidOperationException("camera VirtualProtect failed");
        try
        {
            Marshal.Copy(bytes,0,at,5);
            if(!FlushInstructionCache(Process.GetCurrentProcess().Handle,at,(UIntPtr)5))throw new InvalidOperationException("camera instruction-cache flush failed");
        }
        finally
        {
            if(!VirtualProtect(at,(UIntPtr)5,old,out _))throw new InvalidOperationException("camera protection restore failed");
        }
    }
    static void InstallCameraZoomLock()=>SetCameraFollow(CameraFollow.On);
    // Osama 30 Dec 2026 ("I want to reintroduce the camera following the units", "from the vanilla game", "make it an option to turn on and off, it's on by default"): runtime-qa/CameraFollow.cs has the option.
    internal static void SetCameraFollow(bool follow)
    {
        var module=Process.GetCurrentProcess().Modules.Cast<ProcessModule>().FirstOrDefault(m=>m.ModuleName.Equals("GameAssembly.dll",StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("GameAssembly.dll not found");
        var previous=ZoomCallRvas.Select(rva=>{var b=new byte[13];Marshal.Copy(module.BaseAddress+rva,b,0,b.Length);return b;}).ToArray();
        var change=PlanCameraZoom(previous,!follow);var touched=new List<int>();
        try
        {
            for(int i=0;i<change.Length;i++)if(change[i])
            {
                touched.Add(i);WriteCameraZoom(module.BaseAddress+ZoomCallRvas[i],follow?ZoomCallsOld[i]:ZoomCallNew);
            }
            var after=ZoomCallRvas.Select(rva=>{var b=new byte[13];Marshal.Copy(module.BaseAddress+rva,b,0,b.Length);return b;}).ToArray();
            if(PlanCameraZoom(after,!follow).Any(x=>x))throw new InvalidOperationException("camera patch readback failed");
        }
        catch
        {
            foreach(int i in touched.AsEnumerable().Reverse())
            {
                try{WriteCameraZoom(module.BaseAddress+ZoomCallRvas[i],previous[i].Take(5).ToArray());}
                catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_CAMERA_ROLLBACK_FAILED: "+e.Message);}
            }
            throw;
        }
        if(follow){MelonLogger.Msg($"FREEDOM_ARROW_CAMERA_FOLLOW on: the game's own code at both wheel sites ({change.Count(x=>x)} put back); zooming in on a unit makes the camera follow it");return;}
        MelonLogger.Msg("FREEDOM_ARROW_CAMERA_ZOOM_LOCK installed: both wheel follow checks bypassed; unit labels no longer consume zoom; native UI gates retained (2/2 sites verified)");
    }
}
