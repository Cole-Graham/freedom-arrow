using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using Il2CppFMOD;
using Il2CppFMODUnity;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// LY-1 beam sound (Lateralus 6 Dec 2026, thread 1572962048705429598: "we wouldn't want the sound effect to play on every tick, but loop smoothly
// over multiple ticks"; 13:15 "ok queue M3 up"). One looping sound per firing unit (audio/ly1-laser-loop.ogg: deep transformer hum with a very
// quiet hiss). Dazzler.LaserBeam calls Shot() for each shot of a listed weapon; the loop starts on the first shot of a beam (fade in) and fades
// out holdSeconds after the last shot. No game method is hooked here: it rides on Dazzler's existing WeaponForceFire postfix, which only queues
// laser weapons. Settings: dazzler.json "loopSound". Volume = volume x game Main x SFX Weapon slider (FMOD globals Volume_Main and
// Volume_SFX_Weapon) x distance falloff from the camera (2D sound, linear from minDistance to maxDistance).
// Clip mode ("mode": "clip", Lateralus 6 Dec 13:5x "burst-length sound clip" -> "go"): one game shot = one beam, so each shot plays the
// whole clip once (its own fade in/out) instead of the loop; a new shot from the same unit restarts it.
// Logs: one install line, the first 5 starts and stops, the first error (then the loop turns itself off).
static class LaserLoop
{
    sealed class Loop{public Channel Ch;public Vector3 Pos;public float Last,Level;}
    static readonly Dictionary<ulong,Loop> loops=new();
    static readonly HashSet<string> names=new();
    static string file="";static float volume=0.6f,hold=0.3f,fadeIn=0.15f,fadeOut=0.3f,minDist=50,maxDist=1500;
    static Sound sound;static bool loaded,enabled,broken,clip;static int logs;
    static float slider=1;static float nextSlider;

    public static void Install(JsonNode cfg,string root)
    {
        try
        {
            var c=cfg?["loopSound"];if(c==null){MelonLogger.Msg("FREEDOM_ARROW_LASER_LOOP off: no loopSound in dazzler.json");return;}
            file=Path.Combine(root,"audio",c["file"]!.GetValue<string>());
            foreach(var n in c["weaponNames"]!.AsArray())names.Add(n!.GetValue<string>());
            volume=c["volume"]?.GetValue<float>()??volume;hold=c["holdSeconds"]?.GetValue<float>()??hold;
            fadeIn=c["fadeIn"]?.GetValue<float>()??fadeIn;fadeOut=c["fadeOut"]?.GetValue<float>()??fadeOut;
            clip=(c["mode"]?.GetValue<string>()??"loop")=="clip";
            minDist=c["minDistance"]?.GetValue<float>()??minDist;maxDist=c["maxDistance"]?.GetValue<float>()??maxDist;
            if(!File.Exists(file))throw new FileNotFoundException(file);
            enabled=true;
            MelonLogger.Msg($"FREEDOM_ARROW_LASER_LOOP installed: {Path.GetFileName(file)} for {string.Join(", ",names)}; mode {(clip?"clip per shot":"loop")}, volume {volume}, hold {hold} s, no game method patched (uses Dazzler's laser fire queue)");
        }
        catch(Exception x){MelonLogger.Error("FREEDOM_ARROW_LASER_LOOP_FAILED: no beam sound. "+x.Message);}
    }
    public static bool Wants(string weaponName)=>enabled&&!broken&&weaponName!=null&&names.Contains(weaponName);

    // One shot of a looped weapon (main thread, from Dazzler.LaserBeam).
    public static void Shot(ulong unit,Vector3 pos,float now)
    {
        if(!enabled||broken)return;
        try
        {
            if(loops.TryGetValue(unit,out var l))
            {
                if(!clip){l.Last=now;l.Pos=pos;return;}
                l.Ch.stop();loops.Remove(unit);   // clip mode: a new beam restarts the clip
            }
            if(!loaded){if(RuntimeManager.CoreSystem.createSound(file,(clip?MODE.LOOP_OFF:MODE.LOOP_NORMAL)|MODE._2D|MODE.CREATESAMPLE,out sound)!=RESULT.OK)throw new InvalidOperationException("createSound "+file);loaded=true;}
            if(RuntimeManager.CoreSystem.playSound(sound,default,true,out var ch)!=RESULT.OK)throw new InvalidOperationException("playSound");
            ch.setVolume(0);ch.setPaused(false);
            loops[unit]=new Loop{Ch=ch,Pos=pos,Last=now,Level=clip?1:0};
            if(logs++<5)MelonLogger.Msg($"FREEDOM_ARROW_LASER_LOOP start unit {unit:X16} (loops {loops.Count})");
        }
        catch(Exception x){Fail(x);}
    }

    // Every frame: fades, distance, stop after the hold.
    public static void Update()
    {
        if(loops.Count==0||broken)return;
        try
        {
            float now=Time.time,dt=Time.deltaTime;
            if(now>=nextSlider){nextSlider=now+1;slider=Param("Volume_Main")*Param("Volume_SFX_Weapon");}
            var cam=Camera.main;Vector3 ear=cam!=null?cam.transform.position:Vector3.zero;
            List<ulong> done=null;
            foreach(var (k,l) in loops)
            {
                if(clip){l.Ch.isPlaying(out bool playing);if(!playing){(done??=new()).Add(k);continue;}}
                bool on=clip||now-l.Last<=hold;
                l.Level=on?Mathf.Min(1,l.Level+dt/Mathf.Max(fadeIn,0.01f)):l.Level-dt/Mathf.Max(fadeOut,0.01f);
                if(l.Level<=0){l.Ch.stop();(done??=new()).Add(k);continue;}
                float d=cam!=null?Vector3.Distance(ear,l.Pos):0,fall=d<=minDist?1:Mathf.Clamp01(1-(d-minDist)/Mathf.Max(maxDist-minDist,1));
                l.Ch.setVolume(volume*slider*fall*l.Level);
            }
            if(done!=null)foreach(var k in done){loops.Remove(k);if(logs++<5)MelonLogger.Msg($"FREEDOM_ARROW_LASER_LOOP stop unit {k:X16}");}
        }
        catch(Exception x){Fail(x);}
    }
    public static void StopAll()
    {
        try{foreach(var l in loops.Values)l.Ch.stop();}catch{}
        loops.Clear();
    }
    static void Fail(Exception x)
    {
        if(broken)return;broken=true;StopAll();
        DiagnosticLog.Write("laser_loop_failed",new{error=x.ToString()});
        MelonLogger.Error("FREEDOM_ARROW_LASER_LOOP_FAILED: beam sound off for this session. "+x.Message);
    }
    // FMOD Studio global volume parameter: 0..1, or dB (20*log10) in some builds, as ChinaVoice.Slider.
    static float Param(string name)
    {
        try
        {
            if(FMOD_Studio_System_GetParameterByName(RuntimeManager.StudioSystem.handle,Encoding.UTF8.GetBytes(name+"\0"),out _,out float v)==0)
                return v>=0f&&v<=1f?v:(float)Math.Pow(10,Math.Min(v,0f)/20);
        }
        catch{}
        return 1f;
    }
    [DllImport("fmodstudio")] static extern int FMOD_Studio_System_GetParameterByName(IntPtr system,byte[] name,out float value,out float finalValue);
}
