using System.Runtime.InteropServices;
using System.Text;
using MelonLoader;
using MelonLoader.Utils;
namespace FaAudio;

// Lateralus 18 Dec 2026 (#ai-ops thread 1583495618754519063, "queue it"): FA music, US voice lines (FA Music) and China voice lines
// (runtime ChinaVoice) each ran their own FMOD system, a second and third audio engine with its own output to Windows. The game's
// mute, pause and output device never reached them, so when the game's sound died ours played on and it looked like a mod bug.
// Now every FA clip plays on the game's own FMOD core system, inside the game's own bus (voice lines in the Voice commands bus,
// music in the Music bus), the way AlertSounds already plays the alarms. One file, compiled into both the runtime and FA Music.
//
// The game's buses apply the sliders, Master, mute, pause and ducking themselves, so inside a bus our channel plays at one fixed
// level (BusGain) and nothing is read or measured. The game's sliders are FMOD global parameters (AudioSettings.VOLUME_*), written
// as decibels (Param); we read them only for a sound outside a bus (master output) and for the "sound settings" log line.
internal static class GameAudio
{
    public const string VoiceBus = "bus:/Volume_Voice_Commands/BA_Commands", MusicBus = "bus:/Volume_Music/BA_Music";
    // Lateralus 20 Dec 2026 (thread 1568104480459722894, "Is there a better approach", "go"): one fixed level inside a game bus, in
    // place of a level measured while playing (FA Music 1.5.10). Measured on 0.9.15-dev.22 (game 27471703) with a test sound in each
    // bus at 8 Master / slider settings, signal metered before and after:
    // - BA_Music and BA_Commands both have a fixed volume of 0.1259 (-18 dB). BA_Commands also has an equalizer (-3 dB at 124 Hz,
    //   -1.5 dB at 1.3 kHz), which the game's own voice lines pass through too.
    // - The slider is applied by the parent bus (Volume_Music, Volume_Voice_Commands) on the game's own curve: 100% = 1.00,
    //   70% = 0.811, 50% = 0.649, 25% = 0.420.
    // - The master bus applies Master (70% = 0.716, 50% = 0.510, 25% = 0.271) and a limiter with +5 dB gain (x1.778), ceiling -1 dB.
    // The old level on our own FMOD system (FA Music 1.5.8, live 0.9.14b) was base x slider x Master, with none of these. For the
    // same loudness at the game's default slider (70%): base x 0.7 / (0.1259 x 0.811 x 1.778) = base x 3.86 (metered: x3.72).
    // FA Music 1.5.10 measured about x6.8 at the default settings, 5 dB louder, because it did not know the limiter gain.
    // At other settings our sound follows the game's curve, as the game's own music and voice lines do.
    const float BusGain = 3.86f;
    public static string Tag = "FA_AUDIO";
    static readonly Dictionary<string, IntPtr> groups = new();
    static readonly Dictionary<string, float> nextTry = new();
    static int warned, plays;

    static GameAudio()
    {
        // The game's FMOD library is in BrokenArrow_Data/Plugins/x86_64, which is not on the search path.
        try { System.Runtime.InteropServices.NativeLibrary.Load(Path.Combine(MelonEnvironment.GameRootDirectory, "BrokenArrow_Data", "Plugins", "x86_64", "fmodstudio.dll")); }
        catch (Exception e) { Warn("fmodstudio.dll not loaded: " + e.Message); }
    }

    // The game's FMOD core system, or zero before the game has started its audio.
    public static IntPtr Core()
    {
        try { return Il2CppFMODUnity.RuntimeManager.CoreSystem.handle; } catch { return IntPtr.Zero; }
    }

    // The core channel group of one of the game's buses. Zero = not available (try again in 5 s); the clip then plays on the
    // game's master output and Level() applies the slider itself.
    public static IntPtr Group(string bus)
    {
        if (groups.TryGetValue(bus, out var g)) return g;
        float now = UnityEngine.Time.unscaledTime;
        if (nextTry.TryGetValue(bus, out var t) && now < t) return IntPtr.Zero;
        nextTry[bus] = now + 5f;
        try
        {
            var studio = Il2CppFMODUnity.RuntimeManager.StudioSystem.handle;
            int r = FMOD_Studio_System_GetBus(studio, Utf8(bus), out var b);
            if (r != 0) { Warn($"bus {bus} not found (FMOD {r}), playing on the game's master output"); return IntPtr.Zero; }
            FMOD_Studio_Bus_LockChannelGroup(b);   // a bus has a channel group only while something plays on it, unless locked
            FMOD_Studio_System_FlushCommands(studio);
            r = FMOD_Studio_Bus_GetChannelGroup(b, out g);
            if (r != 0 || g == IntPtr.Zero) { Warn($"bus {bus} has no channel group (FMOD {r}), playing on the game's master output"); return IntPtr.Zero; }
            groups[bus] = g;
            MelonLogger.Msg($"{Tag} using the game's {bus}");
            return g;
        }
        catch (Exception e) { Warn($"bus {bus}: {e.Message}"); return IntPtr.Zero; }
    }

    // Plays a file as a 2D stream on the game's FMOD system, inside the bus. level = the base level of the sound.
    // Returns the channel, or zero if it could not play (the caller then falls back to the game's line).
    public static IntPtr Play(string file, string bus, float level, out IntPtr sound)
    {
        sound = IntPtr.Zero;
        var core = Core();
        if (core == IntPtr.Zero) { Warn("the game's sound system is not ready"); return IntPtr.Zero; }
        var g = Group(bus);
        int r = FMOD_System_CreateSound(core, Utf8(file), 0x80 | 0x8 | 0x1, IntPtr.Zero, out sound);   // CREATESTREAM | 2D | LOOP_OFF
        if (r != 0) { sound = IntPtr.Zero; Warn($"cannot open {Path.GetFileName(file)} (FMOD {r})"); return IntPtr.Zero; }
        r = FMOD_System_PlaySound(core, sound, g, 1, out var ch);   // start paused, set the level, then unpause
        if (r != 0) { FMOD_Sound_Release(sound); sound = IntPtr.Zero; Warn($"cannot play {Path.GetFileName(file)} (FMOD {r})"); return IntPtr.Zero; }
        float s = Level(bus, g);
        FMOD_Channel_SetVolume(ch, level * s);
        FMOD_Channel_SetPaused(ch, 0);
        if (plays++ < 3) MelonLogger.Msg($"{Tag} play {Path.GetFileName(file)} on {(g != IntPtr.Zero ? bus : "master output")}, level {level:0.000} x {s:0.00}");
        return ch;
    }

    // Follows the game's sliders for a playing channel that is outside a bus (music on the master output). Inside a bus the bus
    // follows them and this does nothing.
    public static void FollowSliders(IntPtr channel, string bus, float level)
    {
        if (channel == IntPtr.Zero || groups.ContainsKey(bus)) return;
        FMOD_Channel_SetVolume(channel, level * Level(bus, IntPtr.Zero));
    }

    // A new base level for a playing channel (FA Music fades a song out with it).
    public static void SetLevel(IntPtr channel, string bus, float level)
    {
        if (channel != IntPtr.Zero) FMOD_Channel_SetVolume(channel, level * Level(bus, groups.TryGetValue(bus, out var g) ? g : IntPtr.Zero));
    }

    public static void Stop(ref IntPtr channel, ref IntPtr sound)
    {
        if (channel != IntPtr.Zero) FMOD_Channel_Stop(channel);   // a finished channel's handle is stale: FMOD returns an error, no harm
        if (sound != IntPtr.Zero) FMOD_Sound_Release(sound);
        channel = sound = IntPtr.Zero;
    }

    public static bool IsPlaying(IntPtr channel) => channel != IntPtr.Zero && FMOD_Channel_IsPlaying(channel, out int p) == 0 && p != 0;

    // The channel level over the base level: BusGain inside a game bus; on the master output (no bus) the bus's slider x Master,
    // linear, as on our own FMOD system (FA Music 1.5.8 and earlier).
    static float Level(string bus, IntPtr g) => g != IntPtr.Zero ? BusGain
        : (Param(bus == MusicBus ? "Volume_Music" : "Volume_Voice_Commands") ?? 1f) * (Param("Volume_Main") ?? 1f);

    // A game slider (FMOD global parameter) as linear volume; null if it cannot be read. The game writes decibels, 20*log10(slider):
    // 70% = -3.098, 0% = -100, 100% = 0 (live logs 15-19 Dec 2026: 1,136 music values, none between 0 and 1). Until 20 Dec 2026 a
    // value in 0..1 was taken as linear, so exactly 0 dB (the slider at 100%) became volume 0: with Master at 100% FA music, US and
    // China voice lines were silent (FA Music 1.5.8 / 0.9.12 onward; 213 of 296 0.9.14b sessions; Osama's own PC, 20 Dec).
    public static float? Param(string name)
    {
        try
        {
            if (FMOD_Studio_System_GetParameterByName(Il2CppFMODUnity.RuntimeManager.StudioSystem.handle, Utf8(name), out _, out float v) == 0)
                return (float)Math.Pow(10, Math.Min(v, 0f) / 20);
        }
        catch { }
        return null;
    }

    // Diagnostics for "no sound" reports: every 5 s, one log line when the game's sliders, mute or output device change.
    static float nextWatch; static string lastState;
    public static void Watch()
    {
        float now = UnityEngine.Time.unscaledTime;
        if (now < nextWatch || now < 30f) return;   // first read 30 s after start, when the game's sound is surely up
        nextWatch = now + 5f;
        try
        {
            var core = Core();
            if (core == IntPtr.Zero) return;
            string P(string n) { var v = Param(n); return v.HasValue ? $"{v.Value * 100f:0}%" : "?"; }
            string device = "?";
            if (FMOD_System_GetDriver(core, out int d) == 0)
            {
                var buf = new byte[256];
                if (FMOD_System_GetDriverInfo(core, d, buf, buf.Length, IntPtr.Zero, out _, out _, out _) == 0) device = $"{d} {Encoding.UTF8.GetString(buf).TrimEnd('\0')}";
            }
            FMOD_System_GetNumDrivers(core, out int n);
            // RuntimeManager.MuteAllEvents/PauseAllEvents (replay seek, focus loss) act on the master bus "bus:/"
            string muted = "?", paused = "?";
            if (FMOD_Studio_System_GetBus(Il2CppFMODUnity.RuntimeManager.StudioSystem.handle, Utf8("bus:/"), out var master) == 0)
            {
                if (FMOD_Studio_Bus_GetMute(master, out int m) == 0) muted = m != 0 ? "yes" : "no";
                if (FMOD_Studio_Bus_GetPaused(master, out int pz) == 0) paused = pz != 0 ? "yes" : "no";
            }
            var state = $"Main {P("Volume_Main")}, SFX unit {P("Volume_SFX_Unit")}, SFX weapon {P("Volume_SFX_Weapon")}, Voice {P("Volume_Voice_Commands")}, " +
                        $"Dialogs {P("Volume_Dialogs")}, Music {P("Volume_Music")}, UI {P("Volume_UI")}, Ambience {P("Volume_Ambience")}; game muted {muted}, paused {paused}; output device {device} of {n}";
            if (state == lastState) return;
            lastState = state;
            MelonLogger.Msg($"{Tag} sound settings: {state}");
        }
        catch (Exception e) { if (warned++ < 3) MelonLogger.Warning($"{Tag} sound settings not readable: {e.Message}"); }
    }

    static void Warn(string m) { if (warned++ < 6) MelonLogger.Warning($"{Tag} {m}"); }
    static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s + "\0");

    const string Dll = "fmodstudio";
    [DllImport(Dll)] static extern int FMOD_System_CreateSound(IntPtr system, byte[] name, uint mode, IntPtr exinfo, out IntPtr sound);
    [DllImport(Dll)] static extern int FMOD_System_PlaySound(IntPtr system, IntPtr sound, IntPtr group, int paused, out IntPtr channel);
    [DllImport(Dll)] static extern int FMOD_System_GetDriver(IntPtr system, out int driver);
    [DllImport(Dll)] static extern int FMOD_System_GetNumDrivers(IntPtr system, out int count);
    [DllImport(Dll)] static extern int FMOD_System_GetDriverInfo(IntPtr system, int id, byte[] name, int namelen, IntPtr guid, out int rate, out int speakermode, out int channels);
    [DllImport(Dll)] static extern int FMOD_Channel_SetVolume(IntPtr channel, float volume);
    [DllImport(Dll)] static extern int FMOD_Channel_SetPaused(IntPtr channel, int paused);
    [DllImport(Dll)] static extern int FMOD_Channel_Stop(IntPtr channel);
    [DllImport(Dll)] static extern int FMOD_Channel_IsPlaying(IntPtr channel, out int playing);
    [DllImport(Dll)] static extern int FMOD_Sound_Release(IntPtr sound);
    [DllImport(Dll)] static extern int FMOD_Studio_System_GetBus(IntPtr system, byte[] path, out IntPtr bus);
    [DllImport(Dll)] static extern int FMOD_Studio_System_FlushCommands(IntPtr system);
    [DllImport(Dll)] static extern int FMOD_Studio_Bus_LockChannelGroup(IntPtr bus);
    [DllImport(Dll)] static extern int FMOD_Studio_Bus_GetMute(IntPtr bus, out int mute);
    [DllImport(Dll)] static extern int FMOD_Studio_Bus_GetPaused(IntPtr bus, out int paused);
    [DllImport(Dll)] static extern int FMOD_Studio_Bus_GetChannelGroup(IntPtr bus, out IntPtr group);
    [DllImport(Dll)] static extern int FMOD_Studio_System_GetParameterByName(IntPtr system, byte[] name, out float value, out float finalValue);
}
