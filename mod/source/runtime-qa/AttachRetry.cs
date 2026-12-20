using MelonLoader;

namespace FreedomArrow;

// Lateralus 19 Dec 2026 (thread 1583991972694196339, "queue it up"): live logs 15-19 Dec showed the building ledger, LoS tool cap and LoS
// tooltip cap off for the whole session in ~3.5% of sessions with "Could not create snapshot to process. Error 1450" (or Error 5).
// MelonLoader's NativeHook.Attach takes a Windows snapshot of the game process first; Windows sometimes refuses it. InterceptLead already
// retries that attach (16 Nov); this gives the same 5/15/30/60 s retries to any install that fails with the snapshot error.
// Other install errors are rethrown unchanged. Retries run from Runtime's late update (main thread).
internal static class AttachRetry
{
    static readonly int[] Seconds={5,15,30,60};
    sealed class Job{public string Name="",Failed="";public Action Install=()=>{},Undo=()=>{};public int Attempts;public long At;}
    static readonly List<Job> jobs=new();

    internal static bool IsSnapshotError(Exception e)=>e.ToString().Contains("Could not create snapshot",StringComparison.Ordinal);

    // name: log tag (e.g. FREEDOM_ARROW_BUILDING_LEDGER); failed: the text after "_FAILED: " that is logged when every retry is used up.
    internal static void Run(string name,string failed,Action install,Action undo)
    {
        var job=new Job{Name=name,Failed=failed,Install=install,Undo=undo,Attempts=1};
        try{install();}
        catch(Exception e) when(IsSnapshotError(e)){Failed(job,e);}
    }
    static void Failed(Job job,Exception e)
    {
        try{job.Undo();}catch(Exception u){MelonLogger.Warning($"{job.Name} retry cleanup: {u.Message}");}
        bool again=job.Attempts<=Seconds.Length;
        if(again)
        {
            int s=Seconds[job.Attempts-1];job.At=Environment.TickCount64+s*1000L;
            if(!jobs.Contains(job))jobs.Add(job);
            MelonLogger.Warning($"{job.Name} attach attempt {job.Attempts} failed ({e.Message}); retrying in {s} s");
        }
        else
        {
            jobs.Remove(job);
            MelonLogger.Error($"{job.Name}_FAILED: {job.Failed} (gave up after {job.Attempts} attempts) {e.Message}");
        }
    }
    internal static void Tick()
    {
        if(jobs.Count==0)return;
        long now=Environment.TickCount64;
        foreach(var job in jobs.ToArray())
        {
            if(now<job.At)continue;
            job.Attempts++;
            try{job.Install();jobs.Remove(job);MelonLogger.Msg($"{job.Name} installed on attempt {job.Attempts}");}
            catch(Exception e) when(IsSnapshotError(e)){Failed(job,e);}
            catch(Exception e)
            {
                jobs.Remove(job);
                try{job.Undo();}catch{}
                MelonLogger.Error($"{job.Name}_FAILED: {job.Failed} (retry {job.Attempts}) {e.Message}");
            }
        }
    }
}
