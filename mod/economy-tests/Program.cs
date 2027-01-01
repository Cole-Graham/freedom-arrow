using System.Text.Json;
using FreedomArrow.Conquest;
int checks = 0;
void Check(bool yes, string why) { if (!yes) throw new Exception(why); checks++; }
void Throws(Action action, string why)
{ try { action(); } catch { checks++; return; } throw new Exception("Expected rejection: " + why); }
// Refund time of a sold plane (Lateralus 27 Dec 2026). The first six rows are his F-16CJ numbers (180 fuel, both weapon types).
var refund=new FreedomArrow.PlaneRefundRule();Check(refund.Valid,"refund rule values");
foreach (var (ground, air, usedGround, usedAir, fuel, minutes) in new[] {
    (true,true,1f,0f,0f,3), (true,true,1f,0f,135f,4), (true,true,0f,0f,180f,3), (true,true,1f,0f,180f,4), (true,true,0f,1f,180f,4), (true,true,1f,1f,180f,5),
    (true,true,0f,0f,0f,2), (false,true,0f,0f,0f,1), (false,true,0f,0f,270f,3), (false,true,0f,0f,450f,4), (false,true,0f,1f,540f,4), (true,false,1f,0f,900f,4), (true,false,1f,0f,0f,3),
    (true,true,1f,0f,900f,4), (true,true,1f,.4f,900f,4), (true,true,1f,.5f,900f,5), (false,false,0f,0f,0f,1), (false,false,0f,0f,120f,2), (false,false,0f,0f,300f,3), (false,false,0f,0f,900f,4), (false,true,0f,.5f,135f,3) })
    Check(refund.Minutes(ground,air,usedGround,usedAir,fuel)==minutes,$"refund {ground} {air} {usedGround} {usedAir} {fuel}: {refund.Minutes(ground,air,usedGround,usedAir,fuel)} not {minutes}");
// BA 27085931. Heights above sampled terrain, in world units.
foreach (var (low, over, start, flight) in new[] {
    (false,false,800f,400f), (true,false,200f,100f),
    (false,true,1190f,595f), (true,true,695f,100f) })
foreach (float ground in new[] { -12f, 0f, 73.25f, 501.8f })
{
    bool Fix(float y, out float result) => FreedomArrow.PlaneSpawnPolicy.TryHeight(
        ground,100,400,low,over,0.65f,y,out result);
    Check(Fix(ground+start,out float target) && target==ground+flight, "single preset height");
    Check(!Fix(target,out var again) && again==target, "no second correction");
    Check(!Fix(ground+start+1,out var other) && other==ground+start+1, "preserve custom height");
}
Check(FreedomArrow.PlaneSpawnPolicy.TryHeight(5,80,320,false,true,0.5f,885,out var h) && h==445,
    "read config and override ratio");
Check(!FreedomArrow.PlaneSpawnPolicy.TryHeight(0,100,400,false,true,float.NaN,800,out _), "invalid ratio");
Check(!FreedomArrow.PlaneSpawnPolicy.TryHeight(float.NaN,100,400,false,false,0,800,out _), "invalid ground");
Check(!FreedomArrow.PlaneSpawnPolicy.TryHeight(0,100,400,false,false,0,float.NaN,out _), "invalid simulation");
// Jelgavas Pils 1v1 Bravo, fight 10181172. Both samples pass the horizontal
// distance and rotated box checks, but lie beyond the visible ellipse.
Check(CaptureEllipse.TryCreate(true,1200,500,0.704633832,0.7095711,out var bravo), "Bravo is an oval");
Check(bravo.Outside(7228-7404.535,4497-5062.91455), "exclude Force Recon at 154 s");
Check(bravo.Outside(7226-7404.535,4492-5062.91455), "exclude Force Recon at 169 s");
Check(!bravo.Outside(0,0) && !bravo.Outside(0,590) && bravo.Outside(260,0), "Bravo yaw and center");
Check(!CaptureEllipse.TryCreate(false,1200,500,0,1,out _), "leave rectangles alone");
Check(!CaptureEllipse.TryCreate(true,500,500,0,1,out _), "leave true circles alone");
Check(!CaptureEllipse.TryCreate(true,0,500,0,1,out _) && !CaptureEllipse.TryCreate(true,500,600,0,0,out _), "invalid geometry");
Check(CaptureEllipse.TryCreate(true,250,500,0,1,out var tall), "long Z axis");
Check(!tall.Outside(75,200) && !tall.Outside(-75,-200) && tall.Outside(76,200), "keep outline, reject beyond");
Check(CaptureEllipse.TryCreate(true,1200,500,Math.Sin(Math.PI/8),Math.Cos(Math.PI/8),out var tilted)
    && !tilted.Outside(400,-400) && tilted.Outside(400,400), "yaw direction");
Check(Math.Abs(EconomyWindow.PerSecond(200)*60-200)<0.0001, "minute/second conversion");
foreach (float bad in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity,-1,0,5001})
    Throws(()=>EconomyWindow.PerSecond(bad), "invalid configured income");
new Settings { FixedIncomePerMinute = 200 }.Validate(); checks++;
new Settings { FixedIncomePerMinute = 0 }.Validate(); checks++;
Throws(()=>new Settings { FixedIncomePerMinute = float.NaN }.Validate(), "configuration NaN");
var window = new EconomyWindow();
var original = new EconomyState(true, 1.6666666f, 0.15f);
var state = original;
void Write(EconomyState s) => state = s;
Throws(()=>window.Begin(()=>throw new Exception("injected snapshot failure"),Write),"snapshot failure");
Check(!window.Active && state==original,"snapshot failure does not leave an active window");
window.Begin(()=>state,Write);
Check(window.Active && state == new EconomyState(false,0,0), "both native reductions scoped off");
Throws(()=>window.Begin(()=>state,Write), "nested transaction");
window.End(Write);
Check(!window.Active && state == original, "full restoration");
window.End(Write);Check(state==original, "idempotent close");
// A setter can fail after changing some state. Begin must retain the original snapshot.
Throws(()=>window.Begin(()=>state,s=>{state=s;throw new Exception("injected partial write");}), "partial begin");
Check(window.Active,"rollback remains pending");window.End(Write);Check(state==original,"partial begin rollback");
window.Begin(()=>state,Write);
Throws(()=>window.End(s=>throw new Exception("injected restore fault")),"restore fault");
Check(window.Active,"failed restore can retry");window.End(Write);Check(state==original,"restore retry");
// New sessions must not be overwritten with an older session's saved globals.
window.Begin(()=>state,Write);state=new EconomyState(false,0.7f,0.2f);window.Discard();
window.End(Write);Check(state==new EconomyState(false,0.7f,0.2f),"discard preserves newer owner");
for(int i=0;i<3;i++)
{var before=state;window.Begin(()=>state,Write);window.End(Write);Check(state==before,"repeat lifecycle");}
// Online, the native clock can be running before the mode starts. Ticks keep their absolute schedule.
var noZones=new List<Zone>();var lateSettings=new Settings{OpeningDelaySeconds=180,TickSeconds=30};lateSettings.Validate();
var late=new Ledger(lateSettings,"map",2700);Check(late.Advance(80,noZones).Count==0&&late.NextTick==lateSettings.OpeningDelaySeconds,"late attach before the opening delay keeps the first tick");
var later=new Ledger(lateSettings,"map",2700);later.Advance(lateSettings.OpeningDelaySeconds+95,noZones);Check(later.NextTick==300&&later.MissedTicks==0,"late attach joins the shared schedule");
var hitch=new Ledger(lateSettings,"map",2700);hitch.Advance(0,noZones);Check(hitch.Advance(lateSettings.OpeningDelaySeconds+65,noZones).Count==0&&hitch.MissedTicks==3&&hitch.NextTick==lateSettings.OpeningDelaySeconds+90,"a long stall skips ticks and does not fault");Check(hitch.Advance(lateSettings.OpeningDelaySeconds+90,noZones).Count==1,"scoring continues after a stall");
Check(Math.Abs(FreedomArrow.CoverDamagePolicy.Factor(0.7f,0)-0.7f)<1e-6,"forest total");
Check(FreedomArrow.CoverDamagePolicy.Factor(0.7f,1)==1&&Math.Abs(FreedomArrow.CoverDamagePolicy.Factor(0.7f,0.5f)-0.85f)<1e-6,"IgnoreCover removes protection in proportion");
Throws(()=>FreedomArrow.CoverDamagePolicy.Factor(0,0),"zero taken refused");
// 0.4 crit rules. Sides: front 0, sides 1, back 2, top 3.
const int direct=10,missile=110,artillery=20,mlrs=40,bomb=400;
bool Rear(int trajectory,long target,float pen)=>FreedomArrow.Conquest.CritRule.RearAntiTank(trajectory,target,pen,250);
Check(Rear(direct,4,840)&&Rear(direct,6,300)&&Rear(missile,5,1000)&&Rear(100,4,600),"rear: sabot, RPG and ATGM count");
Check(!Rear(direct,6,100)&&!Rear(artillery,5,350)&&!Rear(mlrs,5,350)&&!Rear(bomb,5,900)&&!Rear(missile,24,900),"rear: autocannon, artillery, bombs and AA missiles excluded");
bool Gun(string name,int armor=1)=>FreedomArrow.Conquest.CritRule.TankGun(direct,armor,name);
Check(Gun("Round 120 M256 AP M1A2C T3")&&Gun("Round 125 HEAT T1",2)&&Gun("Round 105 M68 AP T1")&&Gun("Round 120 Leo2A8 DM73 AP"),"tank-gun sabot and HEAT count");
Check(!Gun("Round 125 2A46M HE T72B T72A T1",2)&&!Gun("Missile GLAT Invar",2)&&!Gun("Round 30 2A42 AP")&&!FreedomArrow.Conquest.CritRule.TankGun(missile,2,"Round 125 HEAT T1"),"tank HE, gun missiles, autocannon and missiles excluded");
int Kind(int side,float dmg,bool rear,bool gun)=>FreedomArrow.Conquest.CritRule.Kind(side,dmg,9.3f,rear,gun);
Check(Kind(2,1,true,false)==1&&Kind(2,10,false,true)==0,"rear hit by anti-tank weapon is red; other rear hits are not");
Check(Kind(1,10,true,true)==2&&Kind(0,9.3f,true,true)==2&&Kind(0,9.2f,true,true)==0&&Kind(1,12,true,false)==0&&Kind(3,12,true,true)==0&&Kind(1,0,true,true)==0,"front and side tank-gun hits at 9.3 or more give yellow");
bool Atgm(string name,bool top=false,int traj=missile,int armor=2)=>FreedomArrow.Conquest.CritRule.Atgm(traj,armor,top,name);
Check(Atgm("Missile AT Kornet")&&Atgm("Missile GLAT InvarM")&&Atgm("Missile AT TOW2A"),"ATGMs and gun-launched missiles count");
Check(Atgm("PLA Marine HJ-8H missile")&&Atgm("PLA infantry HJ-73D 0")&&Atgm("PLA ZTL-11 105 mm gun-launched missile")&&Atgm("PLA QN-506 QN-201 guided support missile ammunition"),"Chinese ATGMs count");
Check(!Atgm("PLA ZBD-04 100 mm gun / HJ-9 launcher HE",false,direct)&&!Atgm("PLA HJ-10 FNF",true)&&!Atgm("PLA HQ-16 ammunition"),"Chinese gun HE, top attack and other missiles excluded");
Check(!Atgm("Missile AT Javelin",true)&&!Atgm("Missile AT TOW2B",true)&&!Atgm("Missile AGM AGM65H Plane")&&!Atgm("Missile AT Kornet Thermobaric",false,missile,0)&&!Atgm("Round 125 HEAT T1",false,direct),"top attack, AGMs, thermobaric and gun rounds excluded");
int KindA(int side,float dmg)=>FreedomArrow.Conquest.CritRule.Kind(side,dmg,9.3f,true,false,true,8.9f);
Check(KindA(1,8.9f)==2&&KindA(0,10.5f)==2&&KindA(1,8.8f)==0&&KindA(3,10.5f)==0&&KindA(2,1)==1&&Kind(1,9,true,false)==0,"ATGM front and side hits at 8.9 or more give yellow; rear is red");
Check(FreedomArrow.Conquest.CritRule.Target(10)&&FreedomArrow.Conquest.CritRule.Target(11)&&!FreedomArrow.Conquest.CritRule.Target(12),"tanks and IFVs only");
Check(FreedomArrow.Conquest.CritRule.WidenFront(1,55,60)&&FreedomArrow.Conquest.CritRule.WidenFront(1,-59.9f,60)&&!FreedomArrow.Conquest.CritRule.WidenFront(1,61,60)&&!FreedomArrow.Conquest.CritRule.WidenFront(2,10,60),"front arc 60: side hits inside 60 degrees become front");
// [FA] [2v2] Dead Center 0.1 zone values, from the packaged settings.
var fa=JsonSerializer.Deserialize<Settings>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"../../../../source/UserData/FAConquestPrototype/settings.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;fa.Validate();
const string cv="[FA] [2v2] Dead Center 0.1";var cvIds=Enumerable.Range(53,10).ToArray();
Check(cvIds.Select(i=>fa.Weight(cv,i)).SequenceEqual(new[]{4,4,3,3,2,2,4,4,4,4})&&fa.Weight("other map",53)==1,"2v2 Dead Center zone values");
Check(fa.ZoneLabel(cv,53)=="+4"&&fa.ZoneLabel(cv,55)=="+3"&&fa.ZoneLabel(cv,57)=="+2"&&fa.ZoneLabel("other map",53)=="+1","zone labels");
Check(new[]{31,32,33,35,36,37,50,159,178,179}.Select(i=>fa.Weight("[FA] [2v2] Dead Center Skirmish 0.1",i)).SequenceEqual(new[]{4,4,3,3,2,2,4,4,4,4}),"2v2 Dead Center Skirmish zone values");
// [FA] [1v1] Dead Center 0.1 zone values. A B C are 2. D E are 3.
const string dc="[FA] [1v1] Dead Center 0.1";const string dcsk="[FA] [1v1] Dead Center Skirmish 0.1";var dcIds=Enumerable.Range(38,5).ToArray();
Check(dcIds.Select(i=>fa.Weight(dc,i)).SequenceEqual(new[]{2,2,2,3,3})&&fa.ZoneLabel(dc,38)=="+2"&&fa.ZoneLabel(dc,42)=="+3","Dead Center zone values");
Check(dcIds.Select(i=>fa.Weight(dcsk,i)).SequenceEqual(new[]{2,2,2,3,3}),"1v1 Dead Center Skirmish zone values");
Check(fa.ResolveMap(Settings.OnlineUnknownMap,dcIds)==dc,"Dead Center map resolution");
// [FA] [2v2] Chkalovsk Airbase 0.1 zone values. A B C are 2. D E are 3. F G are 4. UIDs 31-37.
const string ck="[FA] [2v2] Chkalovsk Airbase 0.1";var ckIds=Enumerable.Range(31,7).ToArray();
Check(ckIds.Select(i=>fa.Weight(ck,i)).SequenceEqual(new[]{2,2,2,3,3,4,4})&&ckIds.Select(i=>fa.Weight("[FA] [2v2] Chkalovsk Airbase Skirmish 0.1",i)).SequenceEqual(new[]{2,2,2,3,3,4,4}),"Chkalovsk zone values");
Check(fa.ResolveMap(Settings.OnlineUnknownMap,ckIds)==ck,"Chkalovsk map resolution");
var dcWin=new Ledger(fa,dc,2700);var dcAll=dcIds.Select(i=>new Zone(i,0,false)).ToList();
for(int t=300;t<=990;t+=30)dcWin.Advance(t,dcAll);Check(dcWin.Alpha==288&&!dcWin.ReachedScoreLimit,"288 of 300 does not end a Dead Center match");
dcWin.Advance(1020,dcAll);Check(dcWin.Alpha==300&&dcWin.ScoreLimitWinner==0,"Dead Center ends at 17:00 at the fastest");
Check(fa.SetupSeconds==180&&fa.OpeningDelaySeconds==300,"3 minute setup and 5 minute Round 1");
Check(Settings.SetupBanner(180)=="DEPLOYMENT  3:00"&&Settings.SetupBanner(0.5)=="DEPLOYMENT  0:01","setup banner");
Check(fa.RoundAnnouncement(0)=="ROUND 1: FIRST CONTACT"&&fa.RoundAnnouncement(8)==null&&fa.RoundAnnouncement(300)=="ROUND 2: CONQUEST"&&fa.RoundAnnouncement(308)==null,"round announcements");
Check(fa.RoundBar(0,2700)==("ROUND 1: FIRST CONTACT",0f)&&fa.RoundBar(150,2700)==("ROUND 1: FIRST CONTACT",0.5f),"Round 1 bar fills over 5 minutes");
Check(fa.RoundBar(300,2700)==("ROUND 2: CONQUEST",0f)&&fa.RoundBar(1200,2700)==("ROUND 2: CONQUEST",0.5f)&&fa.RoundBar(2099,2700).Text=="ROUND 2: CONQUEST","Round 2 bar fills from 5:00 to the destruction round");
Check(fa.RoundBar(2100,2700)==("ROUND 3: DESTRUCTION",0f)&&fa.RoundBar(2700,2700)==("ROUND 3: DESTRUCTION",1f),"Round 3 bar fills over the last 10 minutes");
Check(fa.RoundAnnouncement(2100,2700)=="ROUND 3: DESTRUCTION + CONQUEST"&&fa.RoundAnnouncement(2109,2700)==null&&fa.RoundAnnouncement(300,2700)=="ROUND 2: CONQUEST","Round 3 announcement");
var faLedger=new Ledger(fa,cv,2700);var faHeld=new List<Zone>{new(53,0,false)};Check(faLedger.Advance(299,faHeld).Count==0&&faLedger.Advance(300,faHeld).Count==1&&faLedger.Alpha==4,"no score before 5:00, first tick at 5:00");
Check(fa.Ending=="score_or_time"&&fa.ScoreLimit==300,"first to 300");
Check(Settings.ShownElapsed(60,60,0)==0&&Settings.ShownElapsed(60,60,30)==30&&Settings.ShownElapsed(61,60,61)==61&&Settings.ShownElapsed(5,0,5)==5,"online clock shows true time during the native hold");
Check(fa.OnlineDeploySeconds==180,"online deployment 3 minutes");
Check(Settings.NextTickLabel(2)=="+2"&&Settings.NextTickLabel(0)=="","next tick label");
Check(Settings.TotalTickLabel(6,0)=="+6"&&Settings.TotalTickLabel(6,13)=="+7.3"&&Settings.TotalTickLabel(0,4)=="+0.4"&&Settings.TotalTickLabel(12,10)=="+13.0"&&Settings.TotalTickLabel(0,0)=="","total tick label = conquest + destruction");
var faWin=new Ledger(fa,cv,2700);var faAll=cvIds.Select(i=>new Zone(i,1,false)).ToList();
for(int t=0;t<=150;t+=30)faWin.Advance(t,faAll);
Check(!faWin.Finished&&faWin.Bravo==0,"holding every zone past 120 seconds does not end the opening round");
var faDraw=new Ledger(fa,cv,2700);
for(int t=0;t<=2700;t+=30)faDraw.Advance(t,Array.Empty<Zone>());
Check(faDraw.Finished&&faDraw.TimeUp&&faDraw.TimeWinner==null,"a tied timeout ends in a draw");
for(int t=300;t<=510;t+=30)faWin.Advance(t,faAll);Check(faWin.Bravo==272&&!faWin.ReachedScoreLimit,"272 of 300 does not end the match");
faWin.Advance(540,faAll);Check(faWin.Bravo==306&&faWin.ReachedScoreLimit&&faWin.ScoreLimitWinner==1&&faWin.Finished,"300 ends the match at 9:00 at the fastest");
Check(fa.ResolveMap(Settings.OnlineUnknownMap,cvIds)==cv&&fa.ResolveMap(Settings.OnlineUnknownMap,cvIds.Skip(1))==Settings.OnlineUnknownMap&&fa.ResolveMap("other map",cvIds)=="other map","2v2 Dead Center map resolution");
var cvTick=new Ledger(fa,cv,2700).Forecast(new List<Zone>{new(53,0,false),new(54,0,false),new(57,0,false),new(55,1,false),new(62,1,true)});
Check(cvTick.AlphaHeld==10&&cvTick.BravoHeld==3&&cvTick.Alpha==7&&cvTick.Bravo==0,"2v2 Dead Center weighted advantage");
// Osama 15 Nov 2026 01:04 PST: "1v1 should all be 100 points". Per-map score limits; other maps keep ScoreLimit.
var perMap=new Settings{Ending="score_or_time",ScoreLimit=300,OpeningDelaySeconds=0,TickSeconds=30,MapScoreLimits=new(){["one"]=100},MapZoneWeights=new(){["one"]=new(){["1"]=10}}};perMap.Validate();
var oneMap=new Ledger(perMap,"one",2700);var held=new List<Zone>{new(1,0,false)};
for(int t=30;t<=270;t+=30)oneMap.Advance(t,held);Check(oneMap.ScoreLimit==100&&oneMap.Alpha==90&&!oneMap.ReachedScoreLimit,"90 of 100 does not end a 1v1 match");
oneMap.Advance(300,held);Check(oneMap.Alpha==100&&oneMap.ScoreLimitWinner==0,"a 1v1 match ends at 100");
Check(new Ledger(perMap,"two",2700).ScoreLimit==300,"maps without their own limit keep 300");
Throws(()=>new Settings{Ending="score_or_time",ScoreLimit=300,MapScoreLimits=new(){["one"]=0}}.Validate(),"per-map limit must be at least 1");
var packaged=JsonSerializer.Deserialize<Settings>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"../../../../../maps/source/UserData/FAConquestPrototype/settings.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;packaged.Validate();
var oneVsOne=packaged.MapZoneWeights.Keys.Where(m=>m.Contains("[1v1]")).ToList();
// Lateralus 16 Nov 2026 reversed the 1v1 = 100 rule (c0858c6e): every packaged map, 1v1 included, ends at 300. The per-map limit code above stays.
Check(oneVsOne.Count>=4&&oneVsOne.All(m=>packaged.ScoreLimitFor(m)==300)&&packaged.ScoreLimitFor("[FA] [2v2] Dead Center 0.1")==300,"packaged: every map ends at 300, 1v1 included");
// ---- Destruction score (Lateralus 11 Dec 2026, work/trade-score-1211/SPEC.md)
var ds=new Settings{DestructionRate=0.07,Ending="score_or_time",ScoreLimit=300,OpeningDelaySeconds=0,TickSeconds=30,MapZoneWeights=new(){["m"]=new(){["1"]=2,["2"]=2}}};ds.Validate();
Check(new Settings().DestructionRate==0.10&&packaged.DestructionRate==0.10&&packaged.DestructionWindowSeconds==600,"destruction rate 0.10 (Lateralus 28 Dec 2026), also with the packaged settings");   // the checks below keep the 0.07 of the 11 Dec examples
var dl=new Ledger(ds,"m",2700);
Check(!dl.InDestructionWindow(2099)&&dl.InDestructionWindow(2100)&&dl.InDestructionWindow(2130)&&dl.InDestructionWindow(2700)&&!dl.InDestructionWindow(2730),"window: from 10:00 left to the end");
// Lateralus's example: average score 100, lead 1270 on 7000 income -> 1.27 at full weight = 13 tenths (1.27 rounds to 1.3)
var lead=new DestructionInput{LostAlpha=0,LostBravo=1270,TeamIncome=7000};
Check(dl.DestructionTenths(2220,124,76,lead)==(13,0),"1270 lead, avg 100: +1.3 at full weight");
Check(dl.DestructionTenths(2100,124,76,lead)==(13,0),"same at 10:00 left: full weight from the first window tick (no ramp)");
Check(dl.DestructionTenths(2070,124,76,lead)==(0,0),"nothing before the window");
Check(dl.DestructionTenths(2220,124,76,new DestructionInput{LostAlpha=1270,LostBravo=0,TeamIncome=7000})==(0,13),"the other team's lead goes to Bravo");
Check(dl.DestructionTenths(2220,124,76,new DestructionInput{LostAlpha=500,LostBravo=500,TeamIncome=7000})==(0,0),"no lead, no award");
// C3 trade strip (Lateralus 18 Dec 2026): same formula as the tick, outside the window too; tiers 1 <0.5, 2 0.5-1.5, 3 >1.5 per tick
Check(dl.TradeForecast(new TickForecast(0,0,124,76),lead)==(1270,13),"trade forecast: 1270 lead on avg 100 = 13 tenths, outside the window too");
Check(dl.TradeForecast(new TickForecast(0,0,124,76),new DestructionInput{LostAlpha=1270,LostBravo=0,TeamIncome=7000}).lead==-1270,"trade forecast: Bravo ahead = negative lead");
Check(dl.TradeForecast(new TickForecast(0,0,124,76),null)==(0,0)&&dl.TradeForecast(new TickForecast(0,0,124,76),new DestructionInput{LostAlpha=500,LostBravo=500,TeamIncome=7000})==(0,0),"trade forecast: no input or no lead = nothing");
Check(Ledger.TradeTier(0)==1&&Ledger.TradeTier(4)==1&&Ledger.TradeTier(5)==2&&Ledger.TradeTier(15)==2&&Ledger.TradeTier(16)==3,"trade tiers: 1 under +0.5, 2 from +0.5 to +1.5, 3 over +1.5");
Check(dl.DestructionTenths(2220,0,0,lead)==(0,0),"average score 0, no award");
Check(dl.DestructionTenths(2220,124,76,new DestructionInput{LostAlpha=0,LostBravo=1270,TeamIncome=0})==(0,0),"no income, no award");
Check(dl.DestructionTenths(2220,124,76,null)==(0,0),"no input, no award");
Check(Ledger.RoundTenths(4)==0&&Ledger.RoundTenths(5)==1&&Ledger.RoundTenths(14)==1&&Ledger.RoundTenths(15)==2,"earned score rounds half up");
// Ticks: the destruction step uses the conquest score after this tick's conquest step; totals drive the limit.
var dt=new Ledger(ds,"m",2700);var dz=new List<Zone>{new(1,0,false)};
for(int t=30;t<=2070;t+=30)dt.Advance(t,dz,lead);Check(dt.Alpha==138&&dt.DestructionAlphaTenths==0,"no destruction before 10:00 left");
var aw=dt.Advance(2100,dz,lead).Single();Check(aw.DestructionAlphaTenths>0&&aw.TotalAlpha==140&&dt.DestructionAlphaTenths==aw.DestructionTotalAlphaTenths,"destruction from the window's first tick");
Check(dt.TotalAlpha==dt.Alpha+dt.DestructionAlpha,"total = conquest + rounded destruction");
// The limit counts the total: 299 conquest + 1 destruction ends the match.
var lim=new Ledger(ds,"m",2700);lim.Resume(299,0,2670,2669,4,0);Check(lim.TotalAlpha==299&&!lim.ReachedScoreLimit,"299 + 0.4 is 299");
var lim2=new Ledger(ds,"m",2700);lim2.Resume(299,0,2670,2669,5,0);Check(lim2.TotalAlpha==300&&lim2.ScoreLimitWinner==0,"299 + 0.5 rounds to 300 and wins");
// Both teams over the limit in one tick: higher total wins; equal totals -> higher conquest; still equal -> no winner yet.
var both=new Ledger(ds,"m",2700);both.Resume(296,300,2670,2669,60,0);Check(both.TotalAlpha==302&&both.TotalBravo==300&&both.ScoreLimitWinner==0,"higher total wins when both pass 300");
var tie=new Ledger(ds,"m",2700);tie.Resume(296,300,2670,2669,40,0);Check(tie.TotalAlpha==300&&tie.TotalBravo==300&&tie.ScoreLimitWinner==1,"equal totals: higher conquest wins");
var dead=new Ledger(ds,"m",2700);dead.Resume(300,300,2670,2669,0,0);Check(dead.ScoreLimitWinner==null&&!dead.ReachedScoreLimit,"equal totals and equal conquest: no winner yet");
// Time-out margin uses the totals: 200 vs 185 conquest (8 %) + 7 destruction -> 207 vs 185 (11.9 %) wins.
var tm=new Ledger(ds,"m",2700);tm.Resume(200,185,2700,2700,70,0);Check(Ledger.MarginWinner(200,185,10)==null&&tm.CurrentWinner==0,"destruction counts in the 10 % time-out margin");
// A replay with a match record replays the recorded tenths, whatever the inputs say.
var rp=new Ledger(ds,"m",2700);rp.Resume(0,0,2220,2219);var raw=rp.Advance(2220,dz,new DestructionInput{RecordedAlphaTenths=7,RecordedBravoTenths=0}).Single();Check(raw.Recorded&&rp.DestructionAlphaTenths==7,"replay uses recorded awards");
// Pending (HUD) uses the next tick's window and the conquest forecast.
var pd=new Ledger(ds,"m",2700);pd.Resume(124,76,2220,2219);Check(pd.PendingDestructionTenths(pd.Forecast(new List<Zone>()),lead)==(13,0),"pending = next tick's award");
// Score box tooltips (ScoreTips.cs, Lateralus 27 Dec 2026). The round 2 example of the preview, then Round 3 seen by Bravo.
var tipCfg=new Settings{OpeningDelaySeconds=300,TickSeconds=30,Ending="score_or_time",ScoreLimit=300,TimeWinMarginPercent=10};
var tl=new Ledger(tipCfg,"m",2700);tl.Resume(40,0,540,534);var tz=new List<Zone>{new(1,0,false),new(2,1,true),new(3,101,false)};
var tin=new DestructionInput{LostAlpha=1850,LostBravo=5150,TeamIncome=16500};var tn=new TickForecast(18,12,6,0);var (tLead,tTen)=tl.TradeForecast(tn,tin);
ScoreTipState Tip(Ledger g,double t,bool bravo,bool obs,bool zh,TickForecast n,double ld,int te,DestructionInput inp)=>new(){Ledger=g,Shown=t,BravoLeft=bravo,Observer=obs,Zh=zh,Zones=tz,Next=n,Lead=ld,LeadTenths=te,LeadKnown=inp!=null,Input=inp};
var t2=Tip(tl,534,false,false,false,tn,tLead,tTen,tin);
string Plain(string x)=>System.Text.RegularExpressions.Regex.Replace(x,"<[^>]*>","");
Check(Plain(ScoreTips.Build(ScoreTip.FlagL,t2).Text).StartsWith("+6 in 0:06\n"),"tip: next conquest points and time");
Check(ScoreTips.Build(ScoreTip.Round,t2).Text.Contains("26:06"),"tip: Round 3 starts at 10:00 left");
Check(tTen==5&&Plain(ScoreTips.Build(ScoreTip.LeadL,t2).Text).Contains("3,300 trade lead\n/ 16,500 team income\nx 23 average conquest score\nx 0.1 fixed rate\n= +0.5 every 30 seconds"),"tip: trade lead math = the tick's formula, one step a line");
Check(ScoreTips.Build(ScoreTip.Clock,t2).Text.Contains("your team would win"),"tip: who wins at time-up");
var tl3=new Ledger(tipCfg,"m",2700);tl3.Resume(120,90,2130,2110,15,0);var (l3,e3)=tl3.TradeForecast(new TickForecast(9,9,0,0),tin);var t3=Tip(tl3,2110,true,false,false,new TickForecast(9,9,0,0),l3,e3,tin);
Check(ScoreTips.Build(ScoreTip.Clock,t3).Text.Contains("the enemy would win")&&ScoreTips.Build(ScoreTip.Total,t3).Title=="Total: 90 to 122","tip: Bravo's view has Bravo on the left");
Check(Plain(ScoreTips.Build(ScoreTip.SkullR,t3).Text).StartsWith($"+{e3/10.0:0.0} in ")&&Plain(ScoreTips.Build(ScoreTip.SkullL,t3).Text).StartsWith("+0.0 in "),"tip: only the team ahead on trades scores");
var tipStates=new[]{("ROUND 2",t2),("ROUND 1",Tip(new Ledger(tipCfg,"m",2700),60,false,false,false,tn,0,0,tin)),("ROUND 3 BRAVO",t3),("OBSERVER",Tip(tl,534,false,true,false,tn,tLead,tTen,tin)),("ZH",Tip(tl,534,false,false,true,tn,tLead,tTen,tin)),("REPLAY RECORD",Tip(tl3,2110,false,true,false,tn,7,7,null))};
// Lateralus 28 Dec 2026, "the linebreaks are bad": the game breaks a line after about 31 letters, so no line may be longer than 30 (a Chinese sign counts 2)
foreach(var (nm,st) in tipStates)foreach(var k in Enum.GetValues<ScoreTip>()){var (a,b)=ScoreTips.Build(k,st);foreach(var line in Plain(a+"\n"+b).Split('\n')){int w=line.Sum(ch=>ch>0x2E80?2:1);Check(w<=30,$"tip line fits: {nm} {k}: '{line}' ({w})");}
 if(k is not (ScoreTip.LeadL or ScoreTip.LeadR))Check(!Plain(b).Contains(" = ")&&b.Split('\n').Length<=3,$"tip: no math, at most 3 lines: {nm} {k}");
 if(args.Contains("tips"))Console.WriteLine($"[{nm} {k}]\n{Plain(a)}\n{Plain(b)}\n");}
// Team sizes (TeamSizeRule.cs, Lateralus 28 Dec 2026): what a player gets a minute, whatever the game's own multiplier on that PC is
bool Near(float a,float b)=>Math.Abs(a-b)<0.01f;float Paid(int own,int enemy,int away,float native)=>TeamSizeRule.Rate(200f,TeamSizeRule.Bonus(own,enemy),TeamSizeRule.Leavers(own,away),native)*native;
foreach(float native in new[]{1f,1.5f,2f,5f})
{
 Check(Near(Paid(5,5,0,native),200),$"even teams: 200, game's own x{native}");Check(Near(Paid(4,5,0,native),250),"4 against 5: x1.25");Check(Near(Paid(5,4,0,native),200),"the larger side: nothing");
 Check(Near(Paid(3,3,1,native),300),"one of three gone: x1.5");Check(Near(Paid(1,2,0,native),400),"1 against 2: x2");Check(Near(Paid(1,5,0,native),1000),"1 against 5: x5, no upper limit");
 Check(Near(Paid(2,3,1,native),600),"2 against 3, one gone: the side keeps its 600");
}
Check(TeamSizeRule.Leavers(3,3)==1f&&TeamSizeRule.Leavers(0,0)==1f&&TeamSizeRule.Bonus(0,5)==1f,"nobody left or side not known: x1");
// The real average income of both teams (TeamIncomeRule.cs, Lateralus 28 Dec 2026): 1,500 to start, 200 a minute, 25 minutes
double Inc(int h,int b,double bonus=1,double start=1,double income=1)=>TeamIncomeRule.Side(h,b,1500,200,25,bonus,start,income);bool Same(double a,double b)=>Math.Abs(a-b)<1e-6;
Check(Same(TeamIncomeRule.Average(Inc(3,0),Inc(0,3)),3*6500),"normal bots: as before");
Check(Same(TeamIncomeRule.Average(Inc(3,0),Inc(0,3,start:2,income:2)),29250)&&Same(Math.Round(100*(7500/29250d)*0.10,1),2.6),"3 players, 3 bots at 200 % (start and income): 29,250 and 2.6 points for a lead of 7,500");
Check(Same(Inc(2,1,start:2,income:2),2*6500+13000),"a bot in the players' team: only the bot has more");
Check(Same(TeamIncomeRule.Average(Inc(1,0,3),Inc(0,3)),3*6500),"1 against 3: the larger side for both, as before");
Check(Same(Inc(0,3,start:1.5,income:1.5),3*(2250+7500)),"DeepSeek: 1.5 x start and income");Check(Same(Inc(0,2,1.5,1.5,1.5),2*1.5*1.5*(1500+200*25)),"DeepSeek with 2 bots against 3: team size and his factor multiply, start and income, as it is paid (Lateralus 31 Dec 2026)");
Check(Same(Inc(0,1,3,1.5,1.5),6750+200*4.5*25),"DeepSeek with 1 bot against 3 starts with 6,750");
// what his side was really paid (PaidIncome.cs): 1.5 for 10 minutes, then 2.0 for 5 minutes
var pf=new PaidFactor(1.5f);pf.Add(1.5f,0);pf.Add(1.5f,300);pf.Add(2f,600);pf.Add(2f,900);Check(Math.Abs(pf.Average-1.667f)<1e-6,"average 1.667");pf.Add(2f,900);pf.Add(2f,880);Check(Math.Abs(pf.Average-1.667f)<1e-6,"no time passed: no change");Check(new PaidFactor(1.1f).Average==1.1f,"before the first second");
var rep=new Dictionary<int,(float start,float income)>{[840]=(1.5f,1.6f),[870]=(1.5f,1.62f),[900]=(1.5f,1.65f)};
Check(TeamIncomeRule.Pick(rep,900,30,out var pk)&&pk.income==1.62f,"the tick at 900 s takes the report of 870 s, also when the one of 900 s is there");
Check(TeamIncomeRule.Pick(rep,960,30,out pk)&&pk.income==1.65f&&!TeamIncomeRule.Pick(rep,860,30,out _)&&!TeamIncomeRule.Pick(new Dictionary<int,(float,float)>(),900,30,out _),"a missing report: the one before; none: not known");
Check(TeamIncomeRule.BotFactor(100)==1f&&TeamIncomeRule.BotFactor(175)==1.75f&&TeamIncomeRule.BotFactor(600)==2f&&TeamIncomeRule.BotFactor(0)==1f,"100 to 200 %, nothing else");
// one of the bot's two human teammates left: x1.5 for the side; a bot at 200 % gets its 400 and the same 100 as the others
Check(Math.Abs(200*1.5f*TeamIncomeRule.WithLeavers(2f,1.5f)-500)<0.01&&TeamIncomeRule.WithLeavers(1f,1.5f)==1f&&TeamIncomeRule.WithLeavers(2f,1f)==2f,"a bot's extra part does not grow with a leaver's share");
// Sold planes pay in the income tick (RefundClock, Lateralus 31 Dec 2026): a match of 400 s with five sales, the game's one-second timer, every frame as PlaneSale and FlatEconomy call it
foreach(var (name,fps,ticks) in new[]{("240 fps",240f,true),("60 fps",60f,true),("23 fps",23f,true),("5 fps",5f,true),("2 fps",2f,true),("60 fps with hitches",-60f,true),("no income tick",60f,false)})
{
    var clock=new FreedomArrow.RefundClock();var sales=new List<(float amount,float start,float seconds)>{(150,10.3f,60),(333,10.3f,240),(95,77.77f,120),(1,80,300),(410,99.5f,180)};var got=new float[5];var end=new float[5];var rnd=new Random(7);
    float time=0,timer=0;int off=0,income=0,pays=0,twice=0;float worst=0,lastPay=-9,early=0;
    while(time<400)
    {
        float step=fps>0?1/fps:rnd.Next(40)==0?0.333f:1/60f;time+=step;bool tick=false,paid=false;
        void Pay(){clock.Paid(time);if(paid)twice++;paid=true;pays++;if(lastPay>0&&sales.Exists(s=>s.start<lastPay&&s.start+s.seconds>time))worst=Math.Max(worst,time-lastPay);lastPay=time;
            for(int i=0;i<5;i++)if(sales[i].start<=time&&got[i]<sales[i].amount){float due=FreedomArrow.RefundClock.Due(sales[i].amount,sales[i].start,sales[i].seconds,time);if(due<got[i])early++;got[i]+=due-got[i];if(got[i]>=sales[i].amount-1e-4f)end[i]=time;}if(!tick)off++;}
        var open=sales.Where((s,i)=>s.start<=time&&end[i]==0).ToList();
        if(ticks){timer+=step;if(timer>=1){timer-=1;tick=true;income++;}if(clock.Ticked(timer)&&open.Count>0)Pay();}
        open=sales.Where((s,i)=>s.start<=time&&end[i]==0).ToList();if(open.Count>0&&clock.Overdue(time,open.Min(s=>s.start)))Pay();
    }
    float last=Enumerable.Range(0,5).Max(i=>end[i]-sales[i].start-sales[i].seconds);
    Check(Enumerable.Range(0,5).All(i=>Math.Abs(got[i]-sales[i].amount)<0.01f),$"refunds at {name}: every sale pays its full amount, not more");
    Check(end.All(t=>t>0)&&last>=-0.01f&&last<=(ticks?1.35f:2.1f)&&early==0&&twice==0,$"refunds at {name}: done {last:0.00} s after the time at the latest, never back, never twice in a frame");
    Check(ticks?off==0:off==pays&&pays>0,$"refunds at {name}: {pays} payments, {off} outside the income tick");Check(worst<=(ticks?1.35f:2.1f),$"refunds at {name}: longest wait {worst:0.00} s");
}
// A slow PC (CutTime): the player gets the full income, the bots what the game counts; 5 points a second
foreach(var (name,frames,full,low,high) in new (string,IEnumerable<(float real,float scale)>,float,float,float)[]{
    ("60 fps",Enumerable.Repeat((1/60f,1f),36000),3000,1,1),("10.5 fps",Enumerable.Repeat((1/10.5f,1f),6300),3000,1,1),("6.6 fps",Enumerable.Repeat((1/6.6f,1f),3960),3000,0.65f,0.67f),("2 fps",Enumerable.Repeat((0.5f,1f),1200),3000,0.19f,0.21f),
    ("paused at 4 fps",Enumerable.Repeat((0.25f,0f),2400),0,0,0),("a freeze of 50 s",Enumerable.Repeat((1/60f,1f),6000).Append((50f,1f)).Concat(Enumerable.Repeat((1/60f,1f),6000)),1025,0.97f,0.98f)})
{
    var cut=new CutTime();var tc=new FreedomArrow.RefundClock();float timer=0;double player=0,bot=0;bool seen=true;
    foreach(var (real,scale) in frames){float game=Math.Min(real,0.1f);timer+=game*scale;bool pay=timer>=1;if(pay)timer-=1;cut.Frame(real,game,scale);seen&=tc.Ticked(timer)==pay;if(pay){double l=cut.Take();bot+=5;player+=5+5*l;}}
    Check(seen,$"lost time at {name}: every tick is seen");Check(full==0?player==0&&bot==0:player<=full*1.003&&player>=full*0.99,$"lost time at {name}: player {player:0} of {full}");if(full>0)Check(bot/full>=low-0.005&&bot/full<=high+0.005,$"lost time at {name}: bot {bot:0} of {full}");
}
Console.WriteLine($"PASS: {checks} host policy/configuration checks. No native hook, HUD, credit or upkeep measurement.");
