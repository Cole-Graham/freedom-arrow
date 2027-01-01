using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using HarmonyLib;
using Il2CppBrokenArrow.AudioSystem.AudioCommand;
using Il2CppBrokenArrow.AudioSystem.Move;
using Il2CppBrokenArrow.Client.Ecs.Audio;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using MelonLoader.Utils;
using FaAudio;
namespace FreedomArrow;

// 0.9.0-dev.10 (Osama 14 Nov 2026 23:3x PST: "for dev 10 also, remove all the voice lines for China"). China units (CountryId 4)
// borrow Russian and US sound presets, so they spoke Russian or C&C lines. AudioCommandSystem.PlayCommand(Entity) plays one
// unit's line through AudioCommandsCollection.GetEventByCommand, and plays nothing when that returns "". While PlayCommand runs
// for a China unit, GetEventByCommand returns "". Runs before FAMusic's postfix, so no other clip plays either.
// PlayCommand itself still runs, so the game's own command bookkeeping is unchanged.
// 0.9.0-dev.34 (Osama 16 Nov 2026 19:56 PST, thread 1571014792016171120): China units speak our own lines (work/china-voices,
// ElevenLabs, -16 LUFS like FAMusic's C&C clips). UserData/FreedomArrow/china-voices.json maps unit id -> voice set
// (ChinaVoice/<set>/<Trigger>/) and unit folder (ChinaVoice/Units/<unit>/<Trigger>/, added to the set's clips); unmapped China units
// use the set for their Type. The trigger comes from the command and from which collection slot the game picked (Selection or
// SelectionCBT, Move or MoveCBT, ...). With no clip the unit stays silent.
// Lateralus 18 Dec 2026 ("queue it", #ai-ops thread 1583495618754519063): clips play on the game's own FMOD system in the game's
// Voice commands bus (GameAudio.cs), not on an own FMOD system. If a clip cannot play, the game's own line plays instead of silence.
// Taiwan (Osama 30 Dec 2026 01:24 "we need voices for taiwan", 02:00 "these voices sare good"; Virgil V426): its units are country USA in the data, so a unit of ANY country that stands in
// china-voices.json speaks our lines too (tools/china-voice/stage_roc.py). Unlike a China unit it keeps the game's own line for a command that has no clip. Units outside the list are untouched.
// The pilot on the ground (Osama 31 Dec 2026 "we need a couple lines for the Chinese pilot right now it uses russian"; Virgil V715): a Chinese plane that is shot down puts out the game's own pilot unit, 322 to 327, which is
// Russian or American in the data. When its owner plays a China deck (a bot: a China nation) it speaks ChinaVoice/Pilot. Only the voice: unit, prefab and everything the game counts stay. Never the game's line for it: no clip = silent, the log names the command once.
internal static class ChinaVoice
{
    const int China=4;
    [ThreadStatic] static bool chinaSpeaking,listedSpeaking,droneSpeaking,pilotSpeaking;
    [ThreadStatic] static int speakerId,speakerType,speakerCategory;
    static bool broken;static int muted,played;
    static string dir="";static readonly Dictionary<int,(string set,string unit)> units=new();static readonly Dictionary<string,string> fallback=new();static readonly HashSet<int> silent=new();
    static float volume=0.234f;
    static bool ready;static IntPtr sound,channel;static int failed;
    static readonly Dictionary<string,List<string>> files=new(),bags=new();static string last="";
    static readonly System.Random rng=new();

    public static void Install(HarmonyLib.Harmony harmony,string root)
    {
        var play=AccessTools.Method(typeof(AudioCommandSystem),"PlayCommand")??throw new InvalidOperationException("AudioCommandSystem.PlayCommand not found");
        var pick=AccessTools.Method(typeof(AudioCommandsCollection),nameof(AudioCommandsCollection.GetEventByCommand))??throw new InvalidOperationException("GetEventByCommand not found");
        harmony.Patch(play,prefix:new HarmonyMethod(typeof(ChinaVoice),nameof(PlayBefore)),finalizer:new HarmonyMethod(typeof(ChinaVoice),nameof(PlayDone)));
        harmony.Patch(pick,postfix:new HarmonyMethod(typeof(ChinaVoice),nameof(PickAfter)){priority=Priority.First});
        dir=Path.Combine(root,"ChinaVoice");
        try{LoadConfig(Path.Combine(root,"china-voices.json"));ready=true;}
        catch(Exception e){ready=false;MelonLogger.Warning("FREEDOM_ARROW_CHINA_VOICE lines off, China units stay silent: "+e.Message);}
        MelonLogger.Msg($"FREEDOM_ARROW_CHINA_VOICE installed: {units.Count} units mapped, {(ready?"own lines on, game's "+GameAudio.VoiceBus:"silent")}");
    }

    static void LoadConfig(string f)
    {
        var j=JsonNode.Parse(File.ReadAllText(f))!;
        foreach(var kv in j["units"]!.AsObject())units[int.Parse(kv.Key)]=((string)kv.Value!["set"]!,(string)kv.Value["unit"]);
        foreach(var kv in j["fallback"]!.AsObject())fallback[kv.Key]=(string)kv.Value!;
        volume=(float?)j["volume"]??volume;
        foreach(var x in j["silent"]?.AsArray()??new JsonArray())silent.Add((int)x!);
    }

    // The game's FMOD system updates itself; Tick only logs the game's sound settings when they change (GameAudio.Watch).
    public static void Tick(){GameAudio.Watch();}

    // 5 Dec 2026 (Lateralus, thread 1568104480459722894: "investigate the voice command error"): the game's own PlayCommand reads
    // AudioUnitComponent without checking it (AudioCommandSystem.cs:82), so an entity that has an AudioCommandComponent but no
    // AudioUnitComponent throws "Get failed ... AudioUnitComponent". Seen in 15 of 895 player sessions on 4-5 Dec (live 0.9.10 too),
    // always while aircraft were being hit. Vanilla throws the same; through this hook Il2CppInterop catches it and logs an [ERROR].
    // 27 Dec 2026 (Osama: "how come I don't hear the hongkong sdu voicelines?"): squads have an AudioInfantryComponent instead (PlayCommand reads its Preset for infantry), so this
    // check silenced every infantry squad of every nation from 0.9.11 to 0.9.16b. Only an entity with neither is skipped.
    // Such an entity has no voice to play, so skip the call and name the entity once per unit id.
    static readonly HashSet<int> noVoiceLogged=new();
    public static bool PlayBefore(in Entity __0)
    {
        chinaSpeaking=listedSpeaking=droneSpeaking=pilotSpeaking=false;
        try
        {
            var e=__0;
            if(e.IsAlive&&!e.Has<AudioUnitComponent>()&&!e.Has<AudioInfantryComponent>())
            {
                int id=-1;string name="?";int type=-1;int cmd=-1;
                try{if(e.Has<UnitComponent>()){var d=NativeEcs.Read<UnitComponent>(e).UnitData;id=d?.Id??-1;name=d?.HUDName??d?.Name??"?";type=(int)(d?.Type??0);}}catch{}
                try{if(e.Has<AudioCommandComponent>())cmd=(int)NativeEcs.Field<AudioCommandComponent,int>(e,"Command");}catch{}
                if(noVoiceLogged.Count<50&&noVoiceLogged.Add(id))MelonLogger.Msg($"FREEDOM_ARROW_CHINA_VOICE no audio component: skipped voice command {cmd} for unit {id} {name} type {type} (game would throw)");
                return false;
            }
        }
        catch{}
        if(broken||!Runtime.IsApplied)return true;
        try
        {
            var unit=__0;
            if(!unit.IsAlive||!unit.Has<UnitComponent>())return true;
            var d=NativeEcs.Read<UnitComponent>(unit).UnitData;
            // dev.35 (Osama 16 Nov 22:2x: "remove all voicelines from drones"): drones of every country (unit sound preset named Drone) say nothing.
            droneSpeaking=d!=null&&((d.AudioPreset??"").IndexOf("drone",StringComparison.OrdinalIgnoreCase)>=0||silent.Contains(d.Id));   // + china-voices.json "silent"
            chinaSpeaking=!droneSpeaking&&d?.CountryId==China;
            listedSpeaking=ready&&!droneSpeaking&&!chinaSpeaking&&d!=null&&units.ContainsKey(d.Id);
            if(d!=null&&!droneSpeaking&&!chinaSpeaking&&Commander.IsPilot(d.Id)){pilotSpeaking=chinaSpeaking=ChinesePilot(d.Id,OwnerCountry(unit));if(pilotSpeaking)listedSpeaking=false;if(pilotLogs++<6)MelonLogger.Msg($"FREEDOM_ARROW_CHINA_VOICE pilot {d.Id} on the ground, owner country {lastCountry}: {(pilotSpeaking?"our Chinese pilot lines":"the game's own")}");}
            if(chinaSpeaking||listedSpeaking){speakerId=d!.Id;speakerType=(int)d.Type;speakerCategory=(int)d.CategoryType;}
        }
        catch(Exception e){broken=true;MelonLogger.Warning("FREEDOM_ARROW_CHINA_VOICE disabled, China units use their preset voices: "+e.Message);}
        return true;
    }

    public static Exception PlayDone(Exception __exception){chinaSpeaking=listedSpeaking=droneSpeaking=pilotSpeaking=false;return __exception;}

    static int pilotLogs,lastCountry;static readonly HashSet<int> pilotSilent=new();
    static void PilotSilent(int cmd,string why){if(pilotSilent.Add(cmd))MelonLogger.Msg($"FREEDOM_ARROW_CHINA_VOICE Chinese pilot silent for command {cmd}: {why}");}
    // the nation its owner plays: a bot's as the Commander chose it, a player's from his deck; 0 = not known
    static int OwnerCountry(Entity e)
    {
        lastCountry=0;
        try{var p=NativeEcs.Read<UnitComponent>(e).Owner;if(p==null)return 0;lastCountry=Commander.BotCountry(p.UID);if(lastCountry==0&&Il2CppBrokenArrow.Client.Ecs.Decks_v2.SharedPlayerDeck.TryGetDeck(p.UID,out var deck)&&deck!=null)lastCountry=deck.CountryID;}
        catch(Exception x){if(pilotLogs++<6)MelonLogger.Warning("FREEDOM_ARROW_CHINA_VOICE owner of a pilot not read: "+x.Message);}
        return lastCountry;
    }
    static bool ChinesePilot(int unit,int owner)=>Commander.IsPilot(unit)&&owner==China;
    // the pilot's commands; anything else he says nothing to
    static string[] PilotTriggers(int cmd)=>cmd switch{0=>new[]{"Selection"},1=>new[]{"Attack"},>=2 and <=6 or 9 or 27=>new[]{"Move"},12 or 32 or 33=>new[]{"Board"},31=>new[]{"Garrison"},34=>new[]{"Hurt"},48=>new[]{"EnemyDestroyed"},49=>new[]{"AmmoOut"},51=>new[]{"Panicked"},_=>Array.Empty<string>()};

    public static void PickAfter(AudioCommandsCollection __instance,AudioCommandType command,bool isUp,ref string __result)
    {
        if(droneSpeaking){__result="";return;}
        if(!chinaSpeaking&&!listedSpeaking)return;
        var slot=__result??"";__result="";
        bool done;
        try{done=Speak(__instance,(int)command,isUp,slot);}
        catch(Exception e){done=false;if(muted++<20)MelonLogger.Warning("FREEDOM_ARROW_CHINA_VOICE line failed: "+e.Message);}
        // our clip could not play: the game's own line plays instead of silence
        if(!done&&pilotSpeaking){PilotSilent((int)command,"the clip did not play");return;}
        if(!done){__result=slot;if(keepGame)keepGame=false;else if(failed++<5)MelonLogger.Warning($"FREEDOM_ARROW_CHINA_VOICE clip did not play, game line instead: {slot}");}
    }

    // Osama 7 Nov (FAMusic, same rule here): move and attack orders speak about half as often. The first order after 6 s quiet
    // always speaks; after that every second order stays silent.
    static float lastOrder=-100f;static bool skipOrder;
    static bool IsOrder(int c)=>c is 1 or 2 or 3 or 4 or 5 or 6 or 27;

    [ThreadStatic] static bool keepGame;   // Speak: no clip for this command on a listed unit, so the game's line is meant to play
    // true = handled (played, or silent on purpose); false = a clip should have played and did not
    static bool Speak(AudioCommandsCollection c,int cmd,bool isUp,string slot)
    {
        if(!ready)return true;
        (string set,string unit) map;
        if(pilotSpeaking)map=("Pilot",null!);
        else if(!units.TryGetValue(speakerId,out map))
        {
            if(!fallback.TryGetValue($"{speakerType}:{speakerCategory}",out var s)&&!fallback.TryGetValue(speakerType.ToString(),out s))return true;
            map=(s,null!);
        }
        var clips=Clips(map,pilotSpeaking?PilotTriggers(cmd):Triggers(c,cmd,isUp,slot));
        if(clips.Count==0&&pilotSpeaking){PilotSilent(cmd,"no clip");return true;}
        if(clips.Count==0&&listedSpeaking){keepGame=true;return false;}
        if(clips.Count==0){if(muted++<20)MelonLogger.Msg($"FREEDOM_ARROW_CHINA_VOICE no line: unit {speakerId} command {cmd} {map.set}");return true;}
        if(IsOrder(cmd))
        {
            var now=UnityEngine.Time.unscaledTime;
            if(now-lastOrder>6f)skipOrder=false;
            if(skipOrder){skipOrder=false;return true;}
            skipOrder=true;lastOrder=now;
        }
        var file=Next(map.set+"|"+map.unit+"|"+cmd+"|"+slot,clips);
        GameAudio.Stop(ref channel,ref sound);
        channel=GameAudio.Play(file,GameAudio.VoiceBus,volume,out sound);
        if(channel==IntPtr.Zero)return false;
        if(played++<200)MelonLogger.Msg($"FREEDOM_ARROW_CHINA_VOICE unit {speakerId} command {cmd} -> {Path.GetRelativePath(dir,file)}");
        return true;
    }

    // Folders to try, in order; the first one with clips wins. Names are the trigger folders under each set.
    static string[] Triggers(AudioCommandsCollection c,int cmd,bool isUp,string slot)
    {
        bool cbt(string s)=>!string.IsNullOrEmpty(s)&&slot==s;
        return cmd switch
        {
            0=>cbt(c.SelectionCBT)?new[]{"Selection_CBT","Selection"}:new[]{"Selection"},
            1=>new[]{"Attack","Missile","Strike"},
            2=>new[]{"FireAtPosition","FireAtWill","Attack"},
            3=>cbt(c.MoveCBT)?new[]{"Move_CBT","Move"}:new[]{"Move"},
            4=>new[]{"MoveAndAttack","Attack"},
            5=>new[]{"ReverseMove","Move"},
            6=>new[]{"FastMove","Move"},
            7=>new[]{"Smoke"},
            8=>new[]{"Spawn"},
            11=>new[]{isUp?"Heli_Up":"Heli_Down"},
            12=>new[]{"Board","LoadInfantry"},
            // dev.35 (Osama 16 Nov 22:2x: "getting out buildings triggers vehicle unloading lines"): infantry get this order when they leave a
            // building (a vehicle speaks its own unload), so infantry use their move lines, not the dismount lines.
            13=>speakerType==2?new[]{"Move"}:new[]{"UnloadNow"},
            19 or 29=>new[]{"RTB"},   // 29, Refund, is what the game's own way home gives (BackToBaseSystem.CreateRefundCommand)
            20=>new[]{"Laser","Attack"},
            21=>new[]{"AirDrop"},
            22=>new[]{cbt(c.RadarOn)?"Radar_ON":"Radar_OFF"},
            25=>cbt(c.CancelCommandCBT)?new[]{"Cancel_CBT","Cancel"}:new[]{"Cancel"},
            26=>new[]{"Impossible"},
            27=>new[]{"Sprint","FastMove","Move"},
            28=>new[]{"DefenceSmoke","Smoke"},
            30=>new[]{"Afterburner"},
            31=>cbt(c.GarrisonCBT)?new[]{"Garrison_CBT","Garrison"}:new[]{"Garrison"},
            32=>new[]{"Board"},
            33=>new[]{"LoadInfantry"},
            34=>new[]{"Hurt","Hurt_Panicked"},
            35=>new[]{"Fly_High"},
            36=>new[]{"Fly_Low"},
            37 or 38=>new[]{"Strike_Complete"},
            39=>new[]{"Bomb"},
            40=>new[]{"Strafe"},
            41 or 50=>new[]{"Flares"},
            43=>new[]{"Eject"},
            44=>new[]{"Fuel_Warning"},
            45=>new[]{"Fuel_Out"},
            46=>new[]{"Death"},
            48=>new[]{"EnemyDestroyed"},
            49=>new[]{"AmmoOut"},
            51=>new[]{"Panicked","Hurt_Panicked"},
            _=>Array.Empty<string>()
        };
    }

    // Attack also pools the plane Missile and Strike lines; every other command uses the first folder that has clips.
    static List<string> Clips((string set,string unit) map,string[] triggers)
    {
        var all=new List<string>();
        for(int i=0;i<triggers.Length;i++)
        {
            var t=triggers[i];
            all.AddRange(Files(Path.Combine(dir,map.set,t)));
            if(map.unit!=null)all.AddRange(Files(Path.Combine(dir,"Units",map.unit,t)));
            if(all.Count>0&&!(triggers[0]=="Attack"&&i<2))break;
        }
        return all;
    }

    static List<string> Files(string d)
    {
        if(!files.TryGetValue(d,out var l))files[d]=l=Directory.Exists(d)?Directory.GetFiles(d,"*.mp3").OrderBy(x=>x).ToList():new List<string>();
        return l;
    }

    // Each pool plays all its clips in shuffled order before any repeats, and the same file never plays twice in a row.
    static string Next(string key,List<string> clips)
    {
        if(!bags.TryGetValue(key,out var bag)||bag.Count==0)bags[key]=bag=clips.OrderBy(_=>rng.Next()).ToList();
        int i=bag.FindIndex(f=>f!=last);if(i<0)i=0;
        var file=bag[i];bag.RemoveAt(i);last=file;return file;
    }

    // Announcements (nuclear launch, AlertSounds.cs) on their own channel at the voice-line volume, so a unit line does not cut them off.
    static IntPtr annSound,annChannel;
    public static void Announce(string file)
    {
        try
        {
            if(!File.Exists(file))return;
            GameAudio.Stop(ref annChannel,ref annSound);
            annChannel=GameAudio.Play(file,GameAudio.VoiceBus,volume,out annSound);
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_CHINA_VOICE announcement failed: "+e.Message);}
    }

    // Master slider: also used by AlertSounds and NuclearLaunchWarning for sounds on the master output.
    internal static float Main()=>GameAudio.Param("Volume_Main")??1f;
}
