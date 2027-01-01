"""Run the player's actual menu/update methods with a fake clock and FMOD channel.

No Unity or sound device is required. Source methods are copied without edits.
"""
from pathlib import Path
import os, subprocess, sys

here = Path(__file__).resolve().parent
source = Path(sys.argv[1]) if len(sys.argv) > 1 else here.parent / 'music-player/FAMusic.cs'
text = source.read_text()
def method(signature):
    start = text.index('    ' + signature)
    brace = text.index('{', start)
    depth, end = 1, brace + 1
    while depth:
        depth += (text[end] == '{') - (text[end] == '}')
        end += 1
    return text[start:end]

methods = '\n'.join(method(s) for s in ['public override void OnUpdate()', 'static void PlayNext()', 'static void StopTrack()', 'static void Switch(', 'static string FolderFor(', 'static bool FinalFrame(', 'static bool Start(', 'public static void SetFinal('])
prefix = r'''
using System.Text;
namespace FAMusic;
class FixedRandom(int choice) : Random { public override int Next(int max) { if(max!=2)throw new Exception("Expected two choices"); return choice; } }
class Base { public virtual void OnUpdate() {} }
class Logger { public readonly List<string> Lines = new(); public void Msg(string s)=>Lines.Add(s); public void Warning(string s)=>Lines.Add(s); }
class Melon<T> { public static Logger Logger = new(); }
static class UnityEngine { public static class Time { public static float time, unscaledTime; } }
static class Fmod { public static bool Playing; public static float Volume; public static List<string> Started = new(); }
static class GameAudio {   // the interface of mod/source/runtime-qa/GameAudio.cs
 public const string MusicBus="music";
 public static IntPtr Play(string file,string bus,float level,out IntPtr sound) { Fmod.Started.Add(file);Fmod.Playing=true;Fmod.Volume=level;sound=(IntPtr)2;return (IntPtr)3; }
 public static void Stop(ref IntPtr channel,ref IntPtr sound) { Fmod.Playing=false;channel=sound=IntPtr.Zero; }
 public static bool IsPlaying(IntPtr c)=>c!=IntPtr.Zero&&Fmod.Playing;
 public static void SetLevel(IntPtr c,string bus,float level)=>Fmod.Volume=level;
}
static class MusicMenu { public static void Update(){} }
class Service { public Instance CurrentInstance = new(); }
class Instance { public void SetVolume(float x){} }
partial class Player : Base {
 static string Root=Path.Combine(Path.GetTempPath(),"fa-music-test-"+Guid.NewGuid()), PacksDir=Path.Combine(Root,"Packs");
 static string pack="Black Hawk Down",folder,playingDir;
 const string GameMusic="Game music";
 static float resumeAt,battleStart=-1,volume=.086f,slider=1;
 const float BattleGap=120,CalmGap=10;
 static bool playedOnce;
 static string final="",finalFile,playingFile;
 const float FinalFade=10;
 static float fadeEnd;
 static readonly HashSet<string> finalPlayed=new();
 static string PickFinal()=>FinalSongs.For(pack,folder,final) is { } f&&!finalPlayed.Contains(f)?f:null;
 static IntPtr system=(IntPtr)1,sound,channel;
 static Service service=new();
 static Random Rng=new(42);
 static Dictionary<string,List<string>> queues=new();
 static MenuSequence menuSequence=new();
 static int OpeningSeconds()=>300;
 static void ReadSlider(){} static void MuteGameMusic(){}
 static List<string> Files(string d)=>Directory.Exists(d)?Directory.GetFiles(d).Where(p=>p.EndsWith(".mp3")).ToList():new();
'''
suffix = r'''
 static void Check(bool ok,string msg) { if(!ok)throw new Exception(msg); }
 static void FileAt(string p) { p=Path.Combine(PacksDir,p);Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,""); }
 static string Last=>Path.GetFileName(Fmod.Started.Last());
 static void End(Player p,float t) { Fmod.Playing=false;UnityEngine.Time.unscaledTime=t;p.OnUpdate(); }
 static void Gap(Player p,float t,float gap) {
  int count=Fmod.Started.Count;End(p,t);
  Check(Fmod.Started.Count==count,"Track restarted before gap");
  UnityEngine.Time.unscaledTime=t+gap-.01f;p.OnUpdate();Check(Fmod.Started.Count==count,"Track started early");
  UnityEngine.Time.unscaledTime=t+gap;p.OnUpdate();Check(Fmod.Started.Count==count+1,"Track did not start at gap boundary");
 }
 static void Frame(Player p,float t) { UnityEngine.Time.unscaledTime=t;p.OnUpdate(); }
 static void FinalMusic(Player p) {
  foreach(var f in new[]{"Main Menu Vanilla","USA - Fight For Peace","USA - Comanche Down"})FileAt($"USA/Battle/{f}.mp3");
  FileAt("Black Hawk Down/Battle/Final/GLA theme 09.mp3");
  pack="USA";queues.Clear();Switch(null);Switch(FolderFor(50));queues[folder]=new(){Path.Combine(folder,"Combat.mp3")};Frame(p,20000);Check(Last=="Combat.mp3","Final: battle song first");
  foreach(var i in Enumerable.Range(1,4))FileAt($"USA/Battle/Other{i}.mp3");
  bool Outcome()=>FinalSongs.Is(pack,folder,Fmod.Started.Last());
  SetFinal("Close");Frame(p,20001);Check(Last=="Combat.mp3","Final: no hard cut");Frame(p,20006);Check(Math.Abs(Fmod.Volume-volume/2)<.001,"Final: 10 s fade");
  Frame(p,20010.9f);Check(Last=="Combat.mp3","Final: fade not over");Frame(p,20011);Check(Last=="USA - Comanche Down.mp3"&&Fmod.Volume==volume,"Final: close song at full level");
  for(int i=0;i<8;i++){Gap(p,20200+i*100,10);Check(!Outcome(),"Final: an outcome song came again or from the shuffle");}
  SetFinal("Winning");Frame(p,21001);Frame(p,21011);Check(Last=="Main Menu Vanilla.mp3","Final: winning song");
  SetFinal("Losing");Frame(p,21012);SetFinal("Winning");Frame(p,21014);int n=Fmod.Started.Count;Frame(p,21030);Check(Fmod.Started.Count==n&&Fmod.Volume==volume,"Final: cancelled fade");
  SetFinal("Close");Frame(p,21031);Frame(p,21042);Check(Fmod.Started.Count==n,"Final: close song again in one match");
  SetFinal("Losing");Frame(p,21043);Frame(p,21053);Check(Last=="USA - Fight For Peace.mp3","Final: losing song");
  Switch(FolderFor(62));Frame(p,21054);Check(Last=="Win.mp3","Final: end song wins");End(p,21100);Check(playedOnce,"Final: end song once");
  pack="Black Hawk Down";SetFinal("");Check(finalPlayed.Count==0,"Final: new match starts clean");Switch(FolderFor(50));SetFinal("Close");End(p,21101);Check(Last=="GLA theme 09.mp3","Final: GLA 09");
  SetFinal("Winning");Check(finalFile==null,"Final: missing song falls back");Gap(p,21200,10);
  FileAt("Black Hawk Down/Battle/GLA theme 09.mp3");Check(FinalSongs.Is(pack,folder,Path.Combine(folder,"GLA theme 09.mp3")),"Final: an old copy counts too");File.Delete(Path.Combine(folder,"GLA theme 09.mp3"));
  SetFinal("");Gap(p,21400,120);Check(!Files(folder).Any(f=>f.Contains("GLA theme 09")),"GLA 09 in the shuffle");
  Console.WriteLine("PASS final phase: 10 s fade, each song once a match, then other songs with 10 s pauses, change of state, cancelled fade, end song wins, missing song falls back, GLA 09 only here");
 }
 static void Rule() {
  string R(params (int own,int other,int left,int times)[] m){var r=new FreedomArrow.Conquest.FinalRule();var o=new List<string>();foreach(var x in m)for(int i=0;i<x.times;i++)o.Add(r.Next(x.own,x.other,300,x.left-i,30,false));return string.Join(",",o.Distinct());}
  Check(R((239,100,1500,3))=="","Rule: 239 points is not final");Check(R((240,184,1500,1))=="Winning","Rule: 30.4 % ahead");Check(R((240,185,1500,1))=="Close","Rule: 29.7 % ahead");Check(R((260,200,1500,1))=="Close","Rule: 30 % sharp is close");
  Check(R((100,240,1500,1))=="Losing","Rule: behind");Check(R((40,31,301,1))==""&&R((40,31,300,1))=="Close","Rule: 5 minutes left");Check(R((40,30,300,1))=="Winning"&&R((30,40,300,1))=="Losing","Rule: low scores count in percent");Check(R((0,0,300,1))=="Close","Rule: no points");
  Check(R((240,190,1500,1),(250,190,1470,30),(250,200,1440,5))=="Close","Rule: short change ignored");Check(R((240,190,1500,1),(250,190,1470,61))=="Close,Winning","Rule: change after 60 s");
  Check(new FreedomArrow.Conquest.FinalRule().Next(250,10,300,1500,30,true)=="Close","Rule: observer");Check(new FreedomArrow.Conquest.FinalRule().Next(250,10,0,1500,30,false)=="","Rule: no limit, time only");
  Console.WriteLine("PASS final phase rule: 240 points or 5 minutes, more than 30 % lead, 60 s hold, observer");
 }
 public static void Main() {
  Rule();
  try {
   FileAt("Black Hawk Down/Menu/GLA11.mp3");
   foreach(var i in Enumerable.Range(1,10))FileAt($"Black Hawk Down/Battle/GLA{i:00}.mp3");
   FileAt("China/Menu/First/China11.mp3");FileAt("China/Menu/China01.mp3");
   FileAt("USA/Menu/USA1.mp3");FileAt("USA/Menu/USA2.mp3");FileAt("USA/Battle/Combat.mp3");FileAt("USA/Battle/Calm/Calm.mp3");FileAt("USA/Victory/Win.mp3");
   var p=new Player();Switch(FolderFor(20));p.OnUpdate();Check(Last=="GLA11.mp3","GLA opener wrong");
   var cycle=new List<string>();
   for(int i=0;i<10;i++){Gap(p,1000+i*500,120);cycle.Add(Last);}
   Check(cycle.Distinct().Count()==10&&!cycle.Contains("GLA11.mp3"),"GLA cycle repeated or replayed opener");
   Check(!cycle.SequenceEqual(cycle.OrderBy(x=>x)),"GLA cycle not shuffled");
   Gap(p,7000,120);Check(Last!="GLA11.mp3","GLA opener relooped");
   End(p,7500);Switch(FolderFor(20));int n=Fmod.Started.Count;UnityEngine.Time.unscaledTime=7550;p.OnUpdate();Check(Fmod.Started.Count==n,"Duplicate cue cancelled gap");
   pack="China";Switch(FolderFor(20));p.OnUpdate();Check(Last=="China11.mp3","China theme11 not first");
   End(p,8000);Check(Last=="China01.mp3","China second track wrong");
   End(p,8500);Check(Last=="China01.mp3","China opener repeated within menu session");
   Switch(null);Switch(FolderFor(20));p.OnUpdate();Check(Last=="China11.mp3","China opener not reset on menu entry");
   pack="USA";Switch(FolderFor(20));p.OnUpdate();n=Fmod.Started.Count;End(p,9000);Check(Fmod.Started.Count==n+1,"USA timing changed");
   Switch(FolderFor(50));p.OnUpdate();Check(Last=="Calm.mp3","Calm selection wrong");Gap(p,9500,10);
   battleStart=0;UnityEngine.Time.time=400;Switch(null);Switch(FolderFor(50));p.OnUpdate();Check(Last=="Combat.mp3","Combat selection wrong");Gap(p,10000,120);
   Switch(FolderFor(62));p.OnUpdate();n=Fmod.Started.Count;End(p,11000);Check(Fmod.Started.Count==n&&playedOnce,"Victory replayed");
   FinalMusic(p);
   foreach(var which in new[]{"China","Black Hawk Down"}) {
    FileAt($"{which}/Menu/Menu - {which} Compilation 1.mp3");
    FileAt($"{which}/Menu/Menu - {which} Compilation 2.mp3");
    FileAt($"{which}/Menu/stray legacy opener.mp3");
    pack=which;Switch(null);Switch(FolderFor(20));
    Rng=new FixedRandom(0);p.OnUpdate();Check(Last==$"Menu - {which} Compilation 1.mp3","First RNG outcome wrong");
    Rng=new FixedRandom(1);n=Fmod.Started.Count;End(p,12000);
    Check(Fmod.Started.Count==n+1&&Last==$"Menu - {which} Compilation 2.mp3","Second outcome or extra menu delay wrong");
    n=Fmod.Started.Count;Switch(FolderFor(20));p.OnUpdate();Check(Fmod.Started.Count==n,"Duplicate cue interrupted compilation");
    Rng=new Random(42);var draws=new Dictionary<string,int>();
    for(int i=0;i<4000;i++){End(p,13000+i);draws[Last]=draws.GetValueOrDefault(Last)+1;}
    Check(draws.Count==2&&draws.Values.All(v=>v>1800&&v<2200),"Equal draw smoke check or legacy file exclusion failed");
    Console.WriteLine($"PASS {which}: two choices, each forced RNG outcome, no extra gap, duplicate cue retained; 4000 draws: {string.Join(", ",draws.Values)}");
   }
   Console.WriteLine("PASS legacy playback compatibility, new compiled menus, USA timing, battle120s/calm10s, victory once; simulated clock/FMOD only.");
  } finally { Directory.Delete(Root,true); }
 }
}
'''
rule = (here.parents[1] / 'mod/source/conquest/FinalPhase.cs').read_text()
rule = 'namespace FreedomArrow.Conquest { ' + rule[rule.index('sealed class FinalRule'):rule.index('public sealed partial class Prototype')] + '}'
(here/'Rule.cs').write_text(rule)
(here/'Generated.cs').write_text(prefix+methods+suffix)
(here/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><Compile Include="'+os.path.relpath(source.resolve().with_name('MenuSequence.cs'),here)+'" Link="MenuSequence.cs" /><Compile Include="'+os.path.relpath(source.resolve().with_name('FinalSongs.cs'),here)+'" Link="FinalSongs.cs" /></ItemGroup></Project>')
subprocess.run([sys.argv[2] if len(sys.argv)>2 else 'dotnet','run','--project',str(here/'Test.csproj'),'-c','Release'],check=True)
