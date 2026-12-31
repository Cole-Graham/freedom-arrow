using System.Text;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using Il2CppBrokenArrow.AudioSystem;
using FaAudio;

[assembly: MelonInfo(typeof(FAMusic.Player), "FA Music", "1.6.0", "Freedom Arrow development")]
[assembly: MelonGame(null, null)]
[assembly: HarmonyDontPatchAll]
namespace FAMusic;

// Plays audio files from UserData/FAMusic/Packs/<pack> instead of the game's music.
// A button on the main menu picks the pack, or "Game music" for the original soundtrack.
// 1.6.0 (Lateralus 31 Dec 2026, thread Lateralus4): the final phase of a match has its own song (FinalSongs.cs). The runtime says when, through SetFinal.
// 1.5.11 (Lateralus 20 Dec 2026, "Is there a better approach", "go"): inside the game's bus our sound plays at one fixed level
// (GameAudio.BusGain, measured); the bus applies the sliders. The level measured while playing (1.5.10) and the slider follow are gone.
// 1.5.10 (Osama 20 Dec 2026, "push the music fix"): GameAudio.Param reads the game's sliders as decibels (Master at 100% = 0 dB was read
// as volume 0: no music and no voice lines), and GameAudio.Scale raises our sound by the game bus's fixed mix level instead of applying
// the slider a second time. No hook added or changed.
// 1.5.9 (Lateralus 18 Dec 2026, "queue it", #ai-ops thread 1583495618754519063): music and voice lines play on the game's own FMOD
// system, in the game's Music and Voice commands buses (GameAudio.cs, shared with the runtime), no longer on an own FMOD system.
public sealed class Player : MelonMod
{
    static readonly string Root = Path.Combine(MelonEnvironment.GameRootDirectory, "UserData", "FAMusic");
    static readonly string PacksDir = Path.Combine(Root, "Packs");
    static readonly string PackFile = Path.Combine(Root, "pack.txt");
    static readonly string VoiceModeFile = Path.Combine(Root, "voice-lines.txt");   // "Mod" (default) or "Game"
    static string voiceMode = VoicePolicy.Mod;
    const string GameMusic = "Game music";
    static string pack = GameMusic;
    static int lastType = 2;
    // Battle clock for calm/combat music: starts when the battle music cue (type 50) arrives, game time (pauses and speed count).
    static float battleStart = -1f;
    static int OpeningSeconds()
    {
        // Freedom Arrow conquest: Round 1 (no scoring) lasts OpeningDelaySeconds. One home for the number: its settings file.
        try
        {
            var f = Path.Combine(MelonEnvironment.GameRootDirectory, "UserData", "FAConquestPrototype", "settings.json");
            var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(f), "\"OpeningDelaySeconds\"\\s*:\\s*(\\d+)");
            if (m.Success) return int.Parse(m.Groups[1].Value);
        }
        catch { }
        return 300;
    }
    static void TrackBattle(int type)
    {
        if (type == 50 && lastType != 50) battleStart = UnityEngine.Time.time;
        else if (type != 50 && type != 100) { battleStart = -1f; SetFinal(""); }
    }
    // Final phase of a match: "", "Winning", "Losing" or "Close", set by the runtime (mod/source/conquest/FinalPhase.cs). The song that plays
    // fades out, then finalFile plays once (Lateralus 31 Dec 2026: "Make the fade time 10 seconds, and don't repeat the song"). After it the
    // other battle songs go on, with the short pause; no song of the final phase plays twice in a match.
    static string final = "", finalFile, playingFile;
    const float FinalFade = 10f;
    static readonly HashSet<string> finalPlayed = new();
    static string PickFinal() => FinalSongs.For(pack, folder, final) is { } f && !finalPlayed.Contains(f) ? f : null;
    static float fadeEnd;
    public static void SetFinal(string state)
    {
        if (state == final) return;
        final = state;
        if (final == "") finalPlayed.Clear();
        finalFile = PickFinal();
        Melon<Player>.Logger.Msg($"FA_MUSIC final phase '{final}' -> {(finalFile == null ? "no song of its own" : Path.GetFileName(finalFile))}");
    }
    static readonly string[] Extensions = { ".mp3", ".ogg", ".wav", ".flac" };
    static readonly Random Rng = new();
    static Il2Cpp.MusicService service;
    static string folder;          // folder chosen for the current game music type
    // One shuffled queue per folder, kept across matches, so every song plays once before any song repeats.
    static readonly Dictionary<string, List<string>> queues = new();
    static readonly MenuSequence menuSequence = new();
    static IntPtr sound, channel;
    // Base level under the game's Music slider. Osama, 7 Nov 2026: slider 50% should sound like 12% did at 0.5.
    const float volume = 0.086f;   // Osama 7 Nov: old 50% level (0.12 x 0.5) now sits at 70%
    static float nextSliderRead;
    // Silence between battle songs (Osama, 7 Nov 2026: 2 minutes). The first song starts at once.
    const float BattleGap = 120f;
    const float CalmGap = 10f;    // Osama 7 Nov: 10 s between calm (Round 1) songs
    static string playingDir;     // folder of the song now playing (Battle or Battle/Calm)
    static float resumeAt;
    // Osama 8 Nov: victory and defeat music play once, then silence until the menu.
    static bool playedOnce;
    // Voice lines: UserData/FAMusic/Voice/<GROUP>/<Line>/ replaces event:/BrokenArrowGame/BA_Command/<GROUP>/<Line>.
    static readonly string VoiceRoot = Path.Combine(Root, "Voice");
    const float VoiceBase = 0.234f;   // Osama 7 Nov: the old 41% level (0.4 x 0.41) now sits at 70%
    // Osama 13 Nov: US lines were louder than the game's Russian lines. Extra gain in dB from
    // UserData/FAMusic/voice-gain-db.txt (one number; default -3.1, 70% of the original level) so it can be matched by ear without a rebuild.
    static readonly string VoiceGainFile = Path.Combine(Root, "voice-gain-db.txt");
    static float voiceGain = -1f;
    static float VoiceGain()
    {
        if (voiceGain >= 0f) return voiceGain;
        // Osama 13 Nov 11:22: -3.1 dB (70% of the original level). Lateralus 21 Dec 2026 ("Mod voice lines are still a lot quieter than vanilla"):
        // measured in the game's voice bus (work/voice-level-1221, FA Voice Probe on game 27569374): vanilla voice events median -36.4 dB RMS,
        // FA US lines -42.6 at -3.1 dB, so +6.2 dB puts them level with vanilla.
        float db = 3.1f;
        try { if (File.Exists(VoiceGainFile)) db = float.Parse(File.ReadAllText(VoiceGainFile).Trim(), System.Globalization.CultureInfo.InvariantCulture); } catch { }
        voiceGain = (float)Math.Pow(10.0, db / 20.0);
        Melon<Player>.Logger.Msg($"FA_MUSIC voice gain {db:0.0} dB (x{voiceGain:0.000}) from {(File.Exists(VoiceGainFile) ? "voice-gain-db.txt" : "default")}");
        return voiceGain;
    }
    static IntPtr voiceSound, voiceChannel;

    public override void OnInitializeMelon()
    {
        MusicMenu.Install(HarmonyInstance);
        Directory.CreateDirectory(Root);

        Directory.CreateDirectory(PacksDir);
        var packs = Packs();
        pack = File.Exists(PackFile) ? File.ReadAllText(PackFile).Trim() : (packs.Contains("USA") ? "USA" : packs.FirstOrDefault() ?? GameMusic);
        if (pack != GameMusic && !packs.Contains(pack)) pack = GameMusic;
        voiceMode = File.Exists(VoiceModeFile) && File.ReadAllText(VoiceModeFile).Trim() == VoicePolicy.Game ? VoicePolicy.Game : VoicePolicy.Mod;
        LoggerInstance.Msg("FA_MUSIC voice lines: " + voiceMode);

        GameAudio.Tag = "FA_MUSIC audio";

        // The game starts music through PlayByType or through PlayByEvent with a music type.
        var post = new HarmonyMethod(typeof(Player).GetMethod(nameof(PlayByTypeAfter)));
        foreach (var m in typeof(Il2Cpp.MusicService).GetMethods().Where(m =>
                     (m.Name == "PlayByType" || m.Name == "PlayByEvent") && m.GetParameters().Any(p => p.Name == "musicType")))
        {
            HarmonyInstance.Patch(m, postfix: post);
            LoggerInstance.Msg($"FA_MUSIC hooked {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.Name))})");
        }
        // The menu music starts through PlayByEvent(eventName, changeType, fadeInOut), with no music type.
        var byEvent = new HarmonyMethod(typeof(Player).GetMethod(nameof(PlayByEventAfter)));
        foreach (var m in typeof(Il2Cpp.MusicService).GetMethods().Where(m => m.Name == "PlayByEvent" && m.GetParameters().Length == 3))
            HarmonyInstance.Patch(m, postfix: byEvent);

        // Unit voice lines: AudioCommandSystem.PlayCommand skips playback when this returns an empty string.
        var voiceType = AccessTools.TypeByName("Il2CppBrokenArrow.AudioSystem.AudioCommand.AudioCommandsCollection");
        var voiceMethod = voiceType?.GetMethod("GetEventByCommand");
        if (voiceMethod != null && Directory.Exists(VoiceRoot))
        {
            HarmonyInstance.Patch(voiceMethod, postfix: new HarmonyMethod(typeof(Player).GetMethod(nameof(VoiceAfter))));
            LoggerInstance.Msg($"FA_MUSIC voice lines on: {Directory.GetDirectories(VoiceRoot, "*", SearchOption.AllDirectories).Length} folders");
        }

        // Diagnostic: log every music call so a missed start path shows in Latest.log.
        var log = new HarmonyMethod(typeof(Player).GetMethod(nameof(LogCall)));
        foreach (var m in typeof(Il2Cpp.MusicService).GetMethods().Where(m => m.Name is "PlayByEvent" or "PlayTEMP" or "Stop" or "SetIntensity"))
            HarmonyInstance.Patch(m, postfix: log);
        LoggerInstance.Msg($"FA_MUSIC ready: pack {pack}, packs [{string.Join(", ", packs)}], volume {volume}");
    }

    public static void PlayByTypeAfter(Il2Cpp.MusicService __instance, MusicType musicType)
    {
        service = __instance;
        TrackBattle((int)musicType);
        lastType = (int)musicType;
        var next = FolderFor(lastType);
        Melon<Player>.Logger.Msg($"FA_MUSIC game music {musicType} -> {(next == null ? "game music" : next)}");
        if (KeepThroughLoading(next)) return;
        Switch(next);
    }

    // Maps the last part of the FMOD event path, for example ".../Music_Hangar", to a music type.
    public static void PlayByEventAfter(Il2Cpp.MusicService __instance, string eventName)
    {
        var name = (eventName ?? "").Split('/').Last().ToLowerInvariant();
        int type = name.Contains("hangar") || name.Contains("menu") || name.Contains("intro") ? 20
            : name.Contains("loading") ? 40
            : name.Contains("victory") || name.Contains("win") ? 62
            : name.Contains("defeat") || name.Contains("lose") ? 61
            : name.Contains("draw") ? 63
            : name.Contains("multi") || name.Contains("battle") ? 50
            : -1;
        if (type < 0) return;
        service = __instance;
        TrackBattle(type);
        lastType = type;
        var next = FolderFor(type);
        Melon<Player>.Logger.Msg($"FA_MUSIC game event {name} -> {(next == null ? "game music" : next)}");
        if (KeepThroughLoading(next)) return;
        Switch(next);
    }

    // Shared slots (for example US_VEHICLE/Move) serve many units. A subfolder named after the unit's
    // selection event (for example Move/HUMVEE_TRANSP_Selection) wins over the shared clips.
    // Osama 7 Nov: move and attack orders speak about half as often. The first order after a quiet spell always speaks;
    // after that every second order stays silent.
    const float OrderQuiet = 6f;
    static float lastOrderLine = -100f;
    static bool skipNextOrder;
    static bool IsOrder(int c) => c is 1 or 2 or 3 or 4 or 5 or 6 or 27;   // attack, fire at position, move, move+attack, reverse, fast move, sprint

    // Clips for one event: <slot>/Spawn/ for a unit called in, then <slot>/<preset>/, <slot>/<selection event>/, <slot>/.
    static List<string> Pick(string evt, int cmd, string preset, string unit)
    {
        var parts = (evt ?? "").Split('/');
        if (parts.Length < 2) return new List<string>();
        var dir = Path.Combine(VoiceRoot, parts[^2], parts[^1]);
        if (cmd == 8 && Files(Path.Combine(dir, "Spawn")).Count > 0) return Files(Path.Combine(dir, "Spawn"));
        var clips = preset != null ? Files(Path.Combine(dir, preset)) : new List<string>();
        if (clips.Count == 0 && unit.Length > 0) clips = Files(Path.Combine(dir, unit));
        return clips.Count > 0 ? clips : Files(dir);
    }

    public static void VoiceAfter(Il2CppBrokenArrow.AudioSystem.AudioCommand.AudioCommandsCollection __instance, Il2CppBrokenArrow.AudioSystem.AudioCommand.AudioCommandType command, ref string __result)
    {
        try
        {
            if (!VoicePolicy.UseCustom(voiceMode)) return;
            int cmd = (int)command;
            if (string.IsNullOrEmpty(__result)) return;
            if (IsOrder(cmd))
            {
                var now = UnityEngine.Time.unscaledTime;
                if (now - lastOrderLine > OrderQuiet) skipNextOrder = false;
                if (skipNextOrder) { skipNextOrder = false; __result = ""; return; }
                skipNextOrder = true;
                lastOrderLine = now;
            }
            var unit = (__instance?.Selection ?? "").Split('/').Last();
            var preset = PresetOf(__instance);
            var slot = __result;
            var clips = Pick(slot, cmd, preset, unit);
            // Osama 7 Nov: radar, fire at position, laser and weapons-free orders use the unit's attack lines when they have none.
            if (clips.Count == 0 && (cmd is 2 or 20 or 22 or 24) && !string.IsNullOrEmpty(__instance?.Attack))
                clips = Pick(slot = __instance.Attack, 1, preset, unit);
            var parts = slot.Split('/');
            unit = preset ?? unit;
            // Osama 9 Nov: a US line with no C&C clip stays silent; never fall back to the vanilla voice.
            if (clips.Count == 0) { if (__result.Contains("/BA_Command/US_")) __result = ""; return; }
            var file = NextVoice(clips);
            GameAudio.Stop(ref voiceChannel, ref voiceSound);
            // 1.5.9: if our clip cannot play, the game's own line plays (__result untouched) instead of silence
            voiceChannel = GameAudio.Play(file, GameAudio.VoiceBus, VoiceBase * VoiceGain(), out voiceSound);
            if (voiceChannel == IntPtr.Zero) return;
            Melon<Player>.Logger.Msg($"FA_MUSIC voice {parts[^2]}/{parts[^1]} command {cmd} unit {unit} -> {Path.GetFileName(file)}");
            __result = "";
        }
        catch (Exception e) { Melon<Player>.Logger.Warning("FA_MUSIC voice failed: " + e.Message); }
    }

    // Osama 9 Nov: no repeated lines. Each folder plays all its clips in shuffled order before any repeats,
    // and the same line never plays twice in a row (clips are shared across folders).
    static readonly Dictionary<string, List<string>> voiceBags = new();
    static string lastVoice = "";
    static string NextVoice(List<string> clips)
    {
        var key = Path.GetDirectoryName(clips[0]) ?? "";
        if (!voiceBags.TryGetValue(key, out var bag) || bag.Count == 0)
            voiceBags[key] = bag = clips.OrderBy(_ => Rng.Next()).ToList();
        int i = bag.FindIndex(f => Path.GetFileName(f) != lastVoice);
        if (i < 0) i = 0;
        var file = bag[i]; bag.RemoveAt(i);
        lastVoice = Path.GetFileName(file);
        return file;
    }

    public static void LogCall(System.Reflection.MethodBase __originalMethod, object[] __args)
    {
        Melon<Player>.Logger.Msg($"FA_MUSIC call {__originalMethod.Name}({string.Join(", ", __args.Select(a => a?.ToString()))})");
    }

    // With no Loading folder in the pack, the song that is playing carries on through the loading screen.
    static bool KeepThroughLoading(string next)
    {
        if (lastType != 40 || next != null || folder == null) return false;
        Melon<Player>.Logger.Msg("FA_MUSIC loading screen: current song continues");
        return true;
    }

    // Unit sound presets (Units.AudioPreset, for example UNIT_SOUND_PRESET_A-GMV) each point at a command collection.
    // A collection used by exactly one preset names that preset; a shared collection gives null.
    static Dictionary<IntPtr, List<string>> presets = new();
    static float presetScan;
    static readonly Dictionary<IntPtr, float> presetMissing = new();   // unknown collection -> no rescan for it until this time (2 min)
    static string PresetOf(Il2CppBrokenArrow.AudioSystem.AudioCommand.AudioCommandsCollection c)
    {
        if (c == null) return null;
        // 1.5.3: a collection that is still unknown after a full scan is remembered for 2 min, so it no longer triggers a FindObjectsOfTypeAll walk
        // of every loaded asset every 5 s for the rest of the match (5v5 FPS test, 17 Nov 2026).
        if (!presets.ContainsKey(c.Pointer) && !(presetMissing.TryGetValue(c.Pointer, out var until) && UnityEngine.Time.unscaledTime < until) && UnityEngine.Time.unscaledTime > presetScan)
        {
            presetScan = UnityEngine.Time.unscaledTime + 5f;
            presets.Clear();
            var lines = new List<string>();
            foreach (var p in UnityEngine.Resources.FindObjectsOfTypeAll<Il2CppBrokenArrow.AudioSystem.Presets.UnitSoundsPreset>())
            {
                var a = p.AudioCommands;
                if (a == null) continue;
                if (!presets.TryGetValue(a.Pointer, out var l)) presets[a.Pointer] = l = new List<string>();
                l.Add(p.name);
                lines.Add($"{p.name} | {a.name} | {a.Selection}");
            }
            try { File.WriteAllLines(Path.Combine(Root, "voice-presets.txt"), lines.OrderBy(x => x)); } catch { }
            Melon<Player>.Logger.Msg($"FA_MUSIC voice presets: {lines.Count} presets, {presets.Count} command sets");
            if (!presets.ContainsKey(c.Pointer)) presetMissing[c.Pointer] = UnityEngine.Time.unscaledTime + 120f;
        }
        return presets.TryGetValue(c.Pointer, out var names) && names.Count == 1 ? names[0] : null;
    }

    static void Switch(string next)
    {
        if (next == folder) return;
        StopTrack();
        if (next == null)
        {
            try { service?.CurrentInstance?.SetVolume(1f); } catch { }
        }
        folder = next;
        finalFile = PickFinal();
        menuSequence.Reset();
        resumeAt = 0f;
        playedOnce = false;
    }

    // Twice a second: only when the song plays outside the game's Music bus (bus not found) does it follow the sliders itself.
    static void ReadSlider()
    {
        if (UnityEngine.Time.unscaledTime < nextSliderRead) return;
        nextSliderRead = UnityEngine.Time.unscaledTime + 0.5f;
        GameAudio.FollowSliders(channel, GameAudio.MusicBus, volume);
    }

    static List<string> Packs() => Directory.Exists(PacksDir)
        ? Directory.GetDirectories(PacksDir).Select(Path.GetFileName).OrderBy(n => n).ToList()
        : new List<string>();

    internal static string CurrentPack => pack;
    internal static string CurrentVoiceMode => voiceMode;

    internal static void CycleVoices()
    {
        voiceMode = VoicePolicy.Next(voiceMode);
        if (!VoicePolicy.UseCustom(voiceMode))
        {
            GameAudio.Stop(ref voiceChannel, ref voiceSound);
        }
        lastOrderLine = -100f;
        skipNextOrder = false;
        File.WriteAllText(VoiceModeFile, voiceMode + "\n");
        Melon<Player>.Logger.Msg("FA_MUSIC voice lines selected: " + voiceMode);
    }

    internal static void CyclePack()
    {
        var options = Packs();
        options.Add(GameMusic);
        pack = options[(options.IndexOf(pack) + 1) % options.Count];
        File.WriteAllText(PackFile, pack + "\n");
        Melon<Player>.Logger.Msg("FA_MUSIC pack selected: " + pack);
        Switch(FolderFor(lastType));
    }

    // A situation folder (Battle, Menu, ...) wins. If it is empty, files directly in UserData/FAMusic are used.
    static string FolderFor(int type)
    {
        if (pack == GameMusic) return null;
        var root = Path.Combine(PacksDir, pack);
        string name = type switch
        {
            2 or 20 or 30 => "Menu",
            40 => "Loading",
            50 or 100 => "Battle",   // 100 = MiniGames: the deployment phase (Music_Paint)
            60 or 62 or 63 => "Victory",
            61 => "Defeat",
            _ => null,
        };
        if (name == null) return null;
        var sub = Path.Combine(root, name);
        if (Files(sub).Count > 0 || (name == "Menu" && Files(Path.Combine(sub, "First")).Count > 0)) return sub;
        return Files(root).Count > 0 ? root : null;
    }

    static List<string> Files(string dir) => Directory.Exists(dir)
        ? Directory.GetFiles(dir).Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList()
        : new List<string>();

    public override void OnUpdate()
    {
        MusicMenu.Update();
        if (folder != null)
        {
            ReadSlider();
            MuteGameMusic();
            int playing = GameAudio.IsPlaying(channel) ? 1 : 0;
            var end = Path.GetFileName(folder);
            if (playing == 0 && channel != IntPtr.Zero && end is "Victory" or "Defeat")
            {
                StopTrack();
                channel = IntPtr.Zero;
                playedOnce = true;
                Melon<Player>.Logger.Msg($"FA_MUSIC {end} music finished: silence until the menu");
            }
            if (FinalFrame(playing != 0)) return;
            if (playing == 0 && !playedOnce)
            {
                if (channel != IntPtr.Zero && (Path.GetFileName(folder) == "Battle" || (Path.GetFileName(folder) == "Menu" && pack == "Black Hawk Down" && MenuSequence.CompilationFiles(pack, folder).Count == 0)))
                {
                    StopTrack();
                    var gap = Path.GetFileName(folder) == "Menu" ? MenuSequence.MenuGapSeconds(pack) : Path.GetFileName(playingDir) == "Calm" || final != "" ? CalmGap : BattleGap;
                    resumeAt = UnityEngine.Time.unscaledTime + gap;
                    Melon<Player>.Logger.Msg($"FA_MUSIC song pause {gap:0} s");
                }
                if (UnityEngine.Time.unscaledTime >= resumeAt) PlayNext();
            }
        }
    }

    // True while the final phase decides what plays.
    static bool FinalFrame(bool playing)
    {
        if (!playing && finalFile != null && playingFile == finalFile) { finalPlayed.Add(finalFile); finalFile = null; }   // played to its end
        if (finalFile == null || (playing && playingFile == finalFile))
        {
            if (fadeEnd > 0f) { fadeEnd = 0f; GameAudio.SetLevel(channel, GameAudio.MusicBus, volume); }
            return finalFile != null;
        }
        float now = UnityEngine.Time.unscaledTime;
        if (playing)
        {
            if (fadeEnd == 0f) fadeEnd = now + FinalFade;
            if (now < fadeEnd) { GameAudio.SetLevel(channel, GameAudio.MusicBus, volume * (fadeEnd - now) / FinalFade); return true; }
        }
        StopTrack();
        finalPlayed.Add(finalFile);
        if (!Start(finalFile, folder, "final phase, " + final)) finalFile = null;
        return true;
    }

    static void MuteGameMusic()
    {
        try
        {
            service?.CurrentInstance?.SetVolume(0f);
            service?.TempInstance?.SetVolume(0f);
        }
        catch (Exception e) { Melon<Player>.Logger.Warning("FA_MUSIC mute failed: " + e.Message); service = null; }
    }

    static void PlayNext()
    {
        StopTrack();
        // Battle/Calm plays in deployment and Round 1; combat songs (Battle/) from Round 2.
        var dir = folder;
        var calm = Path.Combine(folder, "Calm");
        if (Path.GetFileName(folder) == "Battle" && Files(calm).Count > 0
            && (battleStart < 0 || UnityEngine.Time.time - battleStart < OpeningSeconds())) dir = calm;
        if (!queues.TryGetValue(dir, out var queue) || queue.Count == 0)
            queues[dir] = queue = Files(dir).OrderBy(_ => Rng.Next()).ToList();
        string file;
        var isMenu = Path.GetFileName(dir) == "Menu";
        var compilations = isMenu ? MenuSequence.CompilationFiles(pack, dir) : new List<string>();
        var orderedMenu = isMenu && compilations.Count == 0 && MenuSequence.IsOrderedPack(pack);
        var intro = isMenu && compilations.Count == 0 ? Files(Path.Combine(dir, "First")) : new List<string>();
        if (orderedMenu && intro.Count == 0) intro = Files(dir);
        var regular = Files(dir);
        if (orderedMenu)
        {
            var battleTracks = Files(Path.Combine(Path.GetDirectoryName(dir), "Battle"));
            if (battleTracks.Count > 0) regular = battleTracks;
            regular = regular.Where(f => !intro.Any(i => Path.GetFileName(i).Equals(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase))).ToList();
        }
        if (compilations.Count > 0)
        {
            // Each complete mix is an independent equal-probability choice. Its gaps are embedded.
            file = compilations[Rng.Next(compilations.Count)];
        }
        else if (intro.Count > 0)
        {
            // Explicit menu opener once on entering this pack/menu; then the regular shuffled queue.
            file = menuSequence.Next(intro, regular, Rng);
        }
        else
        {
            // Packs with no designated opener keep their previous random menu behavior.
            if (Path.GetFileName(dir) == "Menu") queue = queues[dir] = Files(dir).OrderBy(_ => Rng.Next()).ToList();
            // The final phase: a song that stands for won, lost or close is not picked by the shuffle.
            if (final != "")
            {
                var other = queue.Where(f => !FinalSongs.Is(pack, folder, f)).ToList();
                if (other.Count == 0) other = Files(dir).Where(f => !FinalSongs.Is(pack, folder, f)).OrderBy(_ => Rng.Next()).ToList();
                if (other.Count > 0) queue = queues[dir] = other;
            }
            if (queue.Count == 0) { folder = null; return; }
            file = queue[0];
            queue.RemoveAt(0);
        }
        var remaining = intro.Count > 0 ? menuSequence.Remaining : queue.Count;
        Start(file, dir, $"{remaining} left before a repeat");
    }

    static bool Start(string file, string dir, string note)
    {
        // FMOD_CREATESTREAM | FMOD_2D | FMOD_LOOP_OFF
        channel = GameAudio.Play(file, GameAudio.MusicBus, volume, out sound);
        if (channel == IntPtr.Zero)
        {
            Melon<Player>.Logger.Warning("FA_MUSIC cannot play " + file);
            StopTrack();
            channel = IntPtr.Zero;
            return false;
        }
        playingDir = dir;
        playingFile = file;
        Melon<Player>.Logger.Msg($"FA_MUSIC playing {Path.GetFileName(file)} from {Path.GetFileName(dir)}" + (battleStart >= 0 ? $" at battle {UnityEngine.Time.time - battleStart:0} s" : ""));
        try { File.AppendAllText(Path.Combine(Root, "music-history.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {pack}/{Path.GetRelativePath(Path.Combine(PacksDir, pack), dir)}  {Path.GetFileName(file)}  ({note})\n"); } catch { }
        return true;
    }

    static void StopTrack()
    {
        GameAudio.Stop(ref channel, ref sound);
        playingFile = null;
        fadeEnd = 0f;
    }

}
