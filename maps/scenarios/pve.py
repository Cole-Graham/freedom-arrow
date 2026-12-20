"""[FA] [PvE] maps (Osama 17 Nov 2026 13:0x-13:1x PST, thread 1571014792016171120): "a multiplayer scenario that has bots in it and people are
playing PVE against the Bots ... everyone joins one team", "it's a preset scenario", "option 1 add a section to our map selection that is PVE",
"make an AI PVE 1v1 2v2 and 3v3 scenario? Fighting China".

Each PvE map is an existing FA map: 1, 2 or 3 open human slots on Alpha and, from 0.9.2-dev.1, the same number of AI bot slots on Bravo
(the Workshop scenario "TEST YOUR DECK" pattern; ArrowQueue shows its "AI bot in the lobby" warning for these), every other slot locked. The map script spawns China waves for Bravo Player 1 at Bravo's ground spawns and
sends each wave to capture zones on roads, again and again; waves grow with time and with the number of players. Scoring is the normal FA
conquest. Script shape copied from vanilla Dam_Skirmish: node_player -> spawnMultiUnits.PlayerOwner, getSpMultUnData -> UnitInfo,
getTag (a type-6 tag object) -> TargetTag, then captureObj (tgz2 c-2, pathf Fast, moveAttack) for the wave's UnitGroup.
Answered by the dev.41 player logs: an empty, locked Bravo slot is not a player online, so units bought for it went to an empty Alpha slot
and stood idle. Hence the bot slots. Still untested: that the online bot slots start with 1-3 humans. The Skirmish flavor (offline
test) has bots as in every FA Skirmish flavor; offline, LocalSkirmish may swap the units spawned for a bot that has an AI deck (BALocalSkirmish.dll is carried unchanged).
"""
import copy, json, os, re, shutil, tempfile, uuid
from pathlib import Path
import common as C
import dead_center_1v1, highway_2v2, dam_3v3, klaipeda_rift_1v1, chkalovsk_2v2, baltiisk_3v3, jelgavas_pils_1v1, dead_center_2v2, airport_4v4, daugavpils_3v3, ruda_forest_4v4

# (players, base module, online base name, title, enemy specializations). Osama 13:2x PST: "I want to make sure as many specs are played in these
# scenarios. Dead center should be SF rocket". Every China specialization fights on at least one map. The base's zone weights are copied to the
# PvE names (settings.json MapZoneWeights).
# Osama 19 Nov 2026 22:3x PST (thread 1567745029781454889): "Can you make US versions and different maps? And Russia so people can play against
# their faction of choice"; names lead with the player count ("early on you need to say (1p) (2p) (3p)"). The title is the WAVES/AI_CARDS key.
BASES=[(1,dead_center_1v1,dead_center_1v1.NAME,'Dead Center vs China','PLAN Special Forces + PLARF Rocket Conscript Force'),
       (2,highway_2v2,highway_2v2.NAME,'Highway vs China','PLAGF Motorized + PLAGF Armored Force'),
       (3,dam_3v3,dam_3v3.NAME,'Dam vs China','PLAAF Air Force (airborne) + PLAGF Armored Force'),
       # Lateralus 28 Nov 2026: "yes replace the old PvE maps": the USA PvE maps move to [1v1] Klaipeda Rift, same waves and cards.
       (1,klaipeda_rift_1v1,klaipeda_rift_1v1.NAME,'Klaipeda Rift vs USA','USMC'),
       (2,chkalovsk_2v2,chkalovsk_2v2.NAME,'Chkalovsk vs USA','Stryker Cavalry regiment + Armored Brigade'),
       (3,baltiisk_3v3,baltiisk_3v3.NAME,'Baltiisk vs USA','Airborne infantry + Special Operations Forces'),
       # Lateralus 28 Nov 2026: "replace the PvE Jelgava maps with new PvE maps based on the new design": [1v1] Jelgavas Pils, same waves and cards.
       (1,jelgavas_pils_1v1,jelgavas_pils_1v1.NAME,'Jelgavas Pils vs Russia','VDV Brigade'),
       (2,dead_center_2v2,dead_center_2v2.NAME,'Dead Center vs Russia','Motorized Infantry + Mechanized Infantry'),
       (3,airport_4v4,airport_4v4.NAME,'Airport vs Russia','Guard Tank Brigade + Coastal Troops'),
       # Lateralus 7 Dec 2026 15:1x (thread Lateralus3): "a 3 player PVE version of the new Daugavpils map, and 4 player PVE version of the
       # new Ruda Forest map" / "ill go with you recommendations": Daugavpils vs Russia with the Airport vs Russia waves and cards, Ruda Forest
       # vs China (4 players, the first 4P PvE) with the Dam vs China waves and cards.
       (3,daugavpils_3v3,daugavpils_3v3.NAME,'Daugavpils vs Russia','Guard Tank Brigade + Coastal Troops'),
       (4,ruda_forest_4v4,ruda_forest_4v4.NAME,'Ruda Forest vs China','PLAAF Air Force (airborne) + PLAGF Armored Force')]
# Osama 19 Nov 2026 23:0x: "the scenario name ... gets cut off after about 20 characters": player count and enemy first, then the map.
# "[FA]" is kept (ThirdPartyGuard lists only [FA] maps); the lobby's PvE tab matches "[FA] PvE " (LobbyMapTabs.cs).
FACTION_CODE={'China':'CN','USA':'US','Russia':'RU'}
# Lateralus 1 Dec 2026 (thread 1568104480459722894): "PvE maps should always have design updates from their parent maps". The PvE maps
# are built from their parent's current layout, so a parent's design update reaches them on the next build; its version bump must reach
# their names too. REVISION: title -> (revision, the parent map name it is current for). A revision adds 0.1 to every PvE name of that
# title. The build fails when a parent's name (version) has moved on: then add 1 to the revision, set the new parent name and retire the
# old PvE names (Runtime.cs RetiredScenarios).
# Lateralus 11 Dec 2026 (thread Lateralus3): zone values on 13 maps; the 9 PvE titles built on them move up one revision.
REVISION={'Dead Center vs China':(1,'[FA] [1v1] Dead Center 0.4'),'Highway vs China':(1,'[FA] [2v2] Highway of Death 0.4'),
          'Dam vs China':(0,'[FA] [3v3] Dam 0.2'),'Klaipeda Rift vs USA':(0,'[FA] [1v1] Klaipeda Rift 0.1'),
          'Chkalovsk vs USA':(1,'[FA] [2v2] Chkalovsk Airbase 0.3'),'Baltiisk vs USA':(1,'[FA] [3v3] Baltiisk 0.3'),
          'Jelgavas Pils vs Russia':(2,'[FA] [1v1] Jelgavas Pils 0.3'),   # Lateralus 1 Dec: [1v1] Jelgavas Pils 0.2 (Alpha, playable zone); 11 Dec: 0.3 zone values
          'Dead Center vs Russia':(1,'[FA] [2v2] Dead Center 0.3'),'Airport vs Russia':(1,'[FA] [4v4] Airport 0.3'),
          'Daugavpils vs Russia':(0,'[FA] [3v3] Daugavpils 0.1'),'Ruda Forest vs China':(0,'[FA] [4v4] Ruda Forest 0.1'),
          'Random Dead Center 1P':(1,'[FA] [1v1] Dead Center 0.4'),'Random Dead Center 2P':(1,'[FA] [2v2] Dead Center 0.3')}
def check_revisions():
    parents={t:b for _,_,b,t,_ in BASES}|{f'Random Dead Center {p}P':b for p,_,b in RANDOM}
    assert parents.keys()==REVISION.keys(),('REVISION must list every PvE title',sorted(parents.keys()^REVISION.keys()))
    for t,b in parents.items():
        assert REVISION[t][1]==b,(f'PvE parent of {t!r} is now {b!r} (REVISION says {REVISION[t][1]!r}): add 1 to its revision, set the new '
                                  'parent name and retire the old PvE names in Runtime.cs RetiredScenarios')
def ver(base,title):return f'0.{base+REVISION[title][0]}'
def names(players,title):
    where,enemy=title.split(' vs ');v=ver(2,title)
    n=f'[FA] PvE {players}P {FACTION_CODE[enemy]} {where} {v}';return n,n.replace(f' {v}',f' Skirmish {v}')
# Retired with the 0.2 names (bot slots on Bravo): runtime-qa Runtime.cs RetiredScenarios lists their GUIDs.
OLD_NAMES=[f'[FA] [PvE] {t} vs China ({p}P){x} 0.1' for p,t in ((1,'Dead Center'),(2,'Highway of Death'),(3,'Dam')) for x in ('',' Skirmish')]
# Random Dead Center (Osama 24 Nov 2026 03:3x PST, thread "blue dragons": "I really want to give PVE people more replay ability", "Can you
# make these PVE maps on dead center and make them randomized?"). Each match rolls one of the 9 enemy setups above (DOCTRINES: the opening
# force of WAVES and the purchase cards of AI_CARDS of every BASES title: 3 China, 3 USA, 3 Russia) with the game's own random node, as
# vanilla Dead Center rolls its spawns (randomn2 -> compare3 Equal). Only the rolled setup's opening and purchase nodes ever start.
RANDOM=[(1,dead_center_1v1,dead_center_1v1.NAME),(2,dead_center_2v2,dead_center_2v2.NAME)]
DOCTRINES=[t for _,_,_,t,_ in BASES]
def random_names(players):
    v=ver(1,f'Random Dead Center {players}P')
    n=f'[FA] PvE {players}P Random Dead Center {v}';return n,n.replace(f' {v}',f' Skirmish {v}')
# vs AI (Osama 27 Nov 2026 20:0x-20:1x PST, bugs thread: "why not just make the ai 1 'player' like test your deck and then increase the points
# available to it based on map", "the budget is baked in to the maps", "apply these changes and do your best"): one human slot against ONE
# AI bot that owns the whole enemy side and pays for what it buys. Its wallet = one player's economy x the map's team size (1v1 x1 ... 4v4 x4)
# x difficulty (Osama 19:3x: "the current mode is easy. Then it's medium then hard then challenge mode. Challenge mode gives the AI 2.2x the
# income whereas medium is 1.2 and hard is 1.8"); the unit cap scales the same way. Each map x difficulty is its own online scenario, so the
# lobby list shows the difficulty and nothing reads settings at run time. Names start "[FA] PvE " so the lobby's PvE tab lists them.
DIFFICULTIES=[('Easy',1.0),('Medium',1.2),('Hard',1.8),('Challenge',2.2)]
# Zone scores of the vs AI commander (Osama 28 Nov 2026 16:1x: "the AI isn't aggressive enough on harder modes, it kinda just caps the zones on
# its own side"): (score of a zone the human holds, score lost per km from the AI's centre). A free zone scores 100. None = the toolkit's own
# (85, 6 per km), which on a 9 km map ranks every free zone on the AI's side above the human's zones. Hard: the human's zones rank like free
# ones, half the distance loss. Challenge: the human's zones rank first, a third of the distance loss.
AGGRESSION={'Easy':None,'Medium':None,'Hard':(100,3),'Challenge':(110,2)}
AI_START_POINTS,AI_INCOME_PER_MIN=1500,300   # one player: the lobby defaults StartingPoints 1500 / StartingIncome 300 of the FA maps
AI_CHANNEL_SHARE={'ch1':0.35,'ch2':0.65}     # air channel / ground channel share of the wallet
def map_size(base_name):
    import re
    m=re.search(r'\[(\d)v\d\]',base_name);assert m,base_name;return int(m.group(1))
def vsai_names(title,diff):
    where,enemy=title.split(' vs ');return f'[FA] PvE AI {diff} {FACTION_CODE[enemy]} {where} {ver(1,title)}'
def vsai_budget(base_name,mult):
    k=map_size(base_name)*mult
    return dict(start=round(AI_START_POINTS*k),income=round(AI_INCOME_PER_MIN*k),cap=max(1,round(AI_MAX_UNITS*k)),scale=map_size(base_name))
VSAI_NAMES=[vsai_names(t,d) for _,_,_,t,_ in BASES for d,_ in DIFFICULTIES]
# Local vs AI (Osama 28 Nov 2026 11:1x, bugs thread: "You can set the AI difficulty to map"; the overnight test showed the FA level had no effect
# on the local PvE maps, whose Lua AI never saw it): the same 36 maps as Skirmish (local) flavors, wallet and cap baked in per difficulty. The
# local setup's Difficulty row switches between the four maps of one base (LocalSkirmish.cs).
def vsai_local_names(title,diff):v=ver(1,title);return vsai_names(title,diff)[:-len(f' {v}')]+f' Skirmish {v}'
VSAI_LOCAL_NAMES=[vsai_local_names(t,d) for _,_,_,t,_ in BASES for d,_ in DIFFICULTIES]
check_revisions()
ALL_NAMES=[x for p,_,_,t,_ in BASES for x in names(p,t)]+[x for p,_,_ in RANDOM for x in random_names(p)]+VSAI_NAMES+VSAI_LOCAL_NAMES

# China units of those specializations, default options (0.9.0-dev.36 data): unitId -> (ucat = CategoryType, [(modification, option)]).
# Ground only: the waves are capture orders, which aircraft and artillery do not fly or fire well. queued_checks.py checks every id per build.
UNITS={1166:(1,[]),1175:(1,[]),1172:(1,[]),1183:(1,[]),1192:(1,[]),1181:(1,[]),1258:(0,[(2018888,31053)]),1060:(2,[]),1061:(2,[]),
       1272:(2,[]),1261:(2,[]),909:(3,[]),1051:(3,[]),
       1205:(1,[]),1201:(0,[]),1059:(2,[]),1196:(1,[]),938:(2,[]),1163:(1,[]),1082:(2,[]),1080:(2,[(2019214,31077)]),1052:(3,[]),
       904:(2,[(2019383,31098)]),905:(2,[]),1198:(1,[]),1049:(3,[]),
       1136:(1,[]),1146:(1,[]),1257:(0,[]),1268:(2,[]),1139:(1,[]),1083:(2,[(2019401,31101)]),925:(3,[]),1143:(1,[]),906:(2,[]),1137:(1,[]),
       # AI purchase cards (default loadouts): aircraft ucat 6, helicopters 5
       943:(6,[(2016862,24458)]),975:(6,[(2016971,24479)]),1092:(6,[(2016997,24483)]),1270:(5,[(2019263,31085)]),1041:(3,[]),
       917:(6,[(2016532,24398)]),955:(6,[(2016601,24406)]),1242:(6,[(2016697,24420)]),1103:(5,[(2017279,24523)]),1033:(3,[]),
       923:(6,[(2016794,24442)]),916:(6,[(2016642,24412)]),924:(6,[(2016825,24450)]),913:(5,[(2017056,24494)]),1040:(3,[])}
# USA and Russia (Osama 19 Nov 2026 22:3x PST): base-game cards only (no DLC units), default option of each modification.
UNITS.update({4:(3,[(386, 1434)]),
       8:(5,[(128, 348), (129, 347)]),
       9:(2,[(237, 1449), (238, 624), (239, 626)]),
       10:(3,[(25, 65), (26, 67)]),
       14:(2,[(532, 1904), (575, 2041)]),
       20:(3,[(545, 1936), (33, 69)]),
       25:(2,[(424, 1528), (17, 43)]),
       27:(3,[(6, 16), (21, 55), (556, 1966)]),
       30:(2,[(9, 22), (8, 20)]),
       31:(3,[(136, 371)]),
       34:(3,[(573, 2037), (11, 26)]),
       35:(0,[(12, 28)]),
       46:(5,[(75, 208), (76, 211), (77, 213)]),
       50:(3,[(440, 1583), (36, 86)]),
       53:(2,[(46, 116), (398, 1470)]),
       54:(2,[(47, 118), (397, 1468)]),
       57:(1,[]),
       60:(1,[]),
       61:(0,[(401, 1477)]),
       62:(1,[]),
       63:(1,[]),   # BA 27034064: the old loadout modification 399 is gone
       65:(0,[]),
       66:(1,[]),
       70:(1,[(423, 1520)]),
       72:(1,[]),
       86:(5,[(57, 166), (58, 169), (59, 171)]),
       92:(3,[(445, 1605)]),
       94:(3,[(478, 1737)]),
       99:(0,[(68, 192)]),
       108:(1,[(743, 3128)]),
       109:(1,[]),
       110:(1,[(417, 1508)]),
       111:(1,[]),
       114:(0,[]),
       116:(0,[(414, 1502)]),
       117:(1,[(571, 2030)]),
       123:(0,[]),
       126:(1,[]),
       132:(1,[(551, 1955)]),
       133:(1,[]),
       134:(1,[]),
       144:(2,[(94, 260), (562, 1985)]),
       150:(1,[(518, 1849)]),
       151:(2,[(100, 275), (589, 2089)]),
       152:(0,[(101, 277)]),
       157:(2,[(240, 628), (241, 633)]),
       158:(2,[(217, 563)]),
       168:(6,[(346, 1164), (345, 1155), (344, 1140), (120, 1137)]),
       169:(6,[(343, 1999), (342, 1125), (121, 1119)]),
       182:(2,[(451, 1620)]),
       183:(2,[(140, 380), (141, 382)]),
       207:(3,[(175, 467)]),
       209:(0,[(180, 478), (470, 1709)]),
       211:(3,[(182, 482)]),
       213:(2,[(185, 489), (390, 1450)]),
       215:(0,[(471, 1711), (188, 496)]),
       217:(0,[(192, 506), (193, 508)]),
       233:(3,[(209, 546)]),
       236:(2,[(212, 553)]),
       238:(2,[(215, 559), (216, 561)]),
       239:(2,[(218, 567)]),
       240:(2,[(219, 572), (220, 574)]),
       243:(2,[(225, 588)]),
       244:(2,[(226, 594)]),
       245:(2,[(227, 597)]),
       247:(3,[(444, 1601)]),
       249:(0,[(230, 606), (231, 608), (559, 1972)]),
       256:(5,[(248, 649), (249, 653), (395, 1463)]),
       270:(5,[(263, 700), (264, 705), (265, 707)]),
       271:(5,[(267, 712), (268, 715)]),
       277:(0,[]),
       280:(6,[(379, 1391), (378, 1388), (377, 1387)]),
       283:(6,[(293, 831), (292, 824), (294, 834)]),
       285:(6,[(301, 868), (300, 865), (299, 856), (302, 872)]),
       286:(6,[(304, 882), (303, 877)]),
       287:(6,[(308, 900), (307, 897), (306, 891), (305, 884), (543, 1929)]),
       288:(6,[(312, 951), (311, 945), (310, 939), (309, 934)]),
       291:(6,[(320, 992), (319, 989), (318, 982)]),
       292:(6,[(538, 1921), (324, 1018), (323, 1788), (322, 1864)]),
       293:(6,[(325, 1024)]),
       300:(6,[(336, 1085), (337, 1094), (541, 1925)]),
       306:(6,[(349, 1192), (348, 1182), (347, 1172)]),
       307:(6,[(353, 1225), (352, 1218), (351, 1215), (350, 1203)]),
       310:(6,[(361, 1277), (360, 1269), (359, 1266)]),
       312:(6,[(368, 1324), (367, 1319), (366, 1312), (365, 1304)]),
       317:(6,[(380, 1398)]),
       319:(6,[(384, 1424), (383, 1417), (382, 1412), (381, 1408)]),
       350:(0,[(742, 3126)]),
       351:(1,[]),
       372:(1,[(452, 1622)]),
       398:(1,[]),
       401:(1,[]),
       407:(1,[]),   # BA 27034064: the old loadout modification 514 is gone
       408:(1,[]),
       416:(1,[]),
       449:(1,[]),
       452:(3,[(591, 2099), (547, 1945)]),
       453:(2,[(548, 1948), (549, 1950)]),
       459:(1,[(560, 1975)]),
       701:(1,[]),
       703:(2,[(806, 3323), (807, 3324)]),
       714:(0,[(2000250, 2049), (2000251, 20000)]),
       716:(2,[(2000294, 564)]),
       789:(2,[(2000351, 381), (2000352, 20008)]),   # 789 = M8 Thunderbolt (was 719 until BA build 27034064 took that id)
       722:(2,[(2000575, 261), (2000576, 20013)])})
# Waves for one player (unitId: count); counts are multiplied by the number of players. Minute = after the deployment pause. The last wave
# repeats every REPEAT_MINUTES.
WAVES={
 'Dead Center vs China':[(1,{1166:2,6007:1}),                                   # Reservists, ZZC-05
                (4,{1175:2,1172:1,1296:1}),                            # Infantry, PF-98 Team, ZTZ-59D
                (7,{1192:2,1061:2,1051:1}),                            # Marines, ZTZ-80, PGZ-88
                (10,{1191:1,6005:1,1411:1,1272:1,909:1})],             # Sea Dragons, Marines PF-98, ZTD-05, WZ1224, PGZ-09
 'Highway vs China':[(1,{1205:2,1201:1,1407:1}),                       # Light Riflemen, Recon Patrol, ZZC-07
                     (4,{1199:2,1163:1,6023:1}),                       # Weapons Squad, Mech. Rifles, ZBL-191 HJ-10
                     (7,{948:2,1080:1,1052:1}),                        # ZTZ-99G, ZTL-191, PGZ-95
                     (10,{904:1,968:1,1198:2,920:1})],                 # ZTZ-99A, ZTZ-100, AT Troopers, PGL-625
 'Dam vs China':[(1,{1136:1,1146:1,1443:1}),                                    # Airborne, Assault Raiders, Lynx Recon
        (4,{1163:2,1139:1,1268:1}),                                    # Mech. Rifles, Tank Hunters, ZTQ-15 Light
        (7,{948:1,1083:1,1143:1,1439:1}),                              # ZTZ-99G, ZTZ-99-II, Thunder Gods, Lynx SPAAG
        (10,{904:1,968:1,1268:1,1137:1,1052:1})]}                      # ZTZ-99A, ZTZ-100, ZTQ-15 Light, HJ-12 Team, PGZ-95
# Osama 3 Dec 2026 17:5x PST (thread 1573418243715113213): "make sure that all of our PVE scenarios use units that are up to date? Have decks
# that are also up to date?" The China waves and cards above now use only cards shown in the Arsenal and in the map's own two specializations
# (0.9.11-dev.6 data: the 1 Dec China spec rework moved the elite squads, PTL-02, ZTL-11, ZTZ-96A/B, HQ-17A, HQ-7B, J-11BS and Z-10U to
# other specs, and hid ZTZ-59, VT-5, ZBD-86/03 Recon, J-10S and PLZ-70). queued_checks.py now fails the build when a PvE card drifts again.
WAVES.update({
 'Klaipeda Rift vs USA':[(1, {407: 2, 99: 1}), (4, {63: 2, 30: 1, 14: 1}), (7, {70: 1, 408: 1, 53: 2, 34: 1}), (10, {54: 1, 61: 1, 63: 2, 53: 1})],
 'Chkalovsk vs USA':[(1, {701: 2, 277: 1, 35: 1}), (4, {57: 2, 25: 1, 453: 1}), (7, {245: 2, 62: 1, 20: 1}), (10, {243: 1, 244: 1, 449: 2, 27: 1})],
 'Baltiisk vs USA':[(1, {351: 1, 72: 1, 249: 1}), (4, {66: 1, 416: 1, 183: 1, 350: 1}), (7, {182: 2, 150: 1, 10: 1}), (10, {789: 2, 150: 1, 714: 1})],
 'Jelgavas Pils vs Russia':[(1, {111: 2, 152: 1}), (4, {132: 1, 108: 1, 144: 1}), (7, {111: 2, 722: 1, 109: 1, 114: 1}), (10, {151: 1, 116: 1, 722: 1, 110: 1})],
 'Dead Center vs Russia':[(1, {60: 2, 217: 1}), (4, {398: 2, 215: 1, 9: 1}), (7, {157: 2, 459: 1, 94: 1}), (10, {703: 1, 213: 1, 401: 2, 233: 1})],
 'Airport vs Russia':[(1, {133: 1, 126: 1, 209: 1}), (4, {158: 1, 240: 1, 117: 1}), (7, {236: 1, 239: 1, 134: 1, 31: 1}), (10, {238: 1, 716: 1, 372: 1, 211: 1})]})
# Lateralus 7 Dec 2026: the two new PvE maps reuse existing sets (see BASES).
WAVES['Daugavpils vs Russia']=copy.deepcopy(WAVES['Airport vs Russia']);WAVES['Ruda Forest vs China']=copy.deepcopy(WAVES['Dam vs China'])
REPEAT_MINUTES=3
# With the Lua AI: only the first wave is fixed (the opening deployment); after that the AI buys its own units. Cards it can buy, one per
# kind, each purchase = that card x number of players. ba_purchase.lua channel 1 (inputs 1-5): fighter, strike, bomber, attack helicopter,
# ground seed (rebuild when wiped out); channel 2: air defence, artillery, infantry, recon, main armour, picked by BA_MIND.scorePurchase
# from what the enemy fields and what it already has. Card cooldowns as a player's; at most AI_MAX_UNITS x players live units.
AI_CARDS={
 'Dead Center vs China':dict(ch1=[975,943,1092,1245,1175],ch2=[1051,1041,1192,6007,1061]),   # J-8D (Light CAP), J-15, J-7IIH, Z-20T, Infantry | PGZ-88, PLZ-83, Marines, ZZC-05, ZTZ-80
 'Highway vs China':dict(ch1=[917,1226,1242,1103,1205],ch2=[1052,1033,1205,1201,948]),  # J-10C, J-10B, J-11D, Z-19, Light Riflemen | PGZ-95, PCL-09, Light Riflemen, Recon Patrol, ZTZ-99G
 'Dam vs China':dict(ch1=[915,916,924,913,1136],ch2=[1439,1039,1136,1443,1083])}              # J-20, J-16, Su-30MKK, Z-10K, Airborne | Lynx SPAAG, PLZ-45A4, Airborne, Lynx Recon, ZTZ-99-II
# ch1 fighter, strike, bomber, attack helicopter, ground seed | ch2 AA, artillery, infantry, recon, main armour (as the China cards).
AI_CARDS.update({
 'Klaipeda Rift vs USA':dict(ch1=[291, 288, 292, 86, 407],ch2=[34, 247, 407, 61, 54]),
 'Chkalovsk vs USA':dict(ch1=[285, 286, 293, 8, 701],ch2=[20, 452, 701, 65, 244]),
 'Baltiisk vs USA':dict(ch1=[283, 287, 300, 270, 351],ch2=[10, 50, 351, 350, 789]),
 'Jelgavas Pils vs Russia':dict(ch1=[169, 168, 317, 46, 111],ch2=[109, 207, 111, 114, 722]),
 'Dead Center vs Russia':dict(ch1=[310, 307, 306, 256, 60],ch2=[233, 92, 398, 123, 157]),
 'Airport vs Russia':dict(ch1=[319, 312, 280, 271, 133],ch2=[31, 4, 133, 209, 238])})
AI_CARDS['Daugavpils vs Russia']=copy.deepcopy(AI_CARDS['Airport vs Russia']);AI_CARDS['Ruda Forest vs China']=copy.deepcopy(AI_CARDS['Dam vs China'])
AI_MAX_UNITS=14
INF_EXTRA=16   # Osama 7 Dec 2026: units per player the AI may buy past AI_MAX_UNITS for infantry (FA_INF_ROOM); a squad comes with its carrier
INF_PER_BUY=2   # squads per infantry-card purchase (each in its own carrier), per player; test 7 Dec: 1 per buy gave 5 infantry of 24 units
INF_COOLDOWN=60   # s; the AI's own card cooldown was cost/2 + 80 = 180 s for every ground card, about 2 squads per 3 minutes

# Opening ASF (Osama 19 Nov 2026 23:3x): the fighter card (AI_CARDS ch1[0]) flies an air-to-air loadout. These cards are used only in that slot.
UNITS.update({291:(6,[(320,992),(319,987),(318,982)]),   # F/A-18E: 2 + 4 + 4 AIM-120
              285:(6,[(299,857),(300,860),(301,867),(302,872)]),   # F-16C: 4 + 2 AIM-120, fuel, default ECM slot
              319:(6,[(384,1422),(383,1416),(382,1411),(381,1407)])})   # Su-30SM: 4 + 2 + 2 R-77, 4 R-73
UNITS[975]=(6,[(2016971,24639)])   # J-8D Light CAP (PL-12) in the fighter slot; its default is a heavy bomb strike (J-11BS moved to PLAGF Light)
# Loadouts (Lateralus 10 Dec 2026, thread Lateralus4: "go for proper fix", after the mortar rework changed the 2S9's default): UNITS says which
# modifications a card has; the option baked into the maps is that modification's CURRENT default in the package being built (IsDefault, else
# the lowest Order; read from the vanilla tables + the batch's constants, see default_option). The option IDs written in UNITS above are
# informational only. Deliberate non-default choices are named here by option Name, so they survive ID shifts and fail loudly when renamed.
PINNED={291:{320:'Fuselage FA18C 2xAIM120',319:'InnerPylons FA18C 4xAIM120',318:'OuterPylons FA18C 4xAIM120'},   # fighter slot: air-to-air
        285:{299:'OuterPylons F16 BLK52 4xAIM120',300:'MiddlePylons F16 BLK52 2xAIM120',301:'InnerPylons F16 BLK52 2xFuel'},
        319:{384:'Fuselage Su30SM 4xR77',383:'InnerPylons Su30SM 2xR77',382:'MiddlePylons Su30SM 2xR77',381:'OuterPylons Su30SM 4xR73'},
        975:{2016971:'PLA loadout J-8D x4'}}   # J-8D Light CAP (PL-12); its default is a heavy bomb strike
_OPTS=None
def _tables():
    """Options and modifications of the package being built: vanilla (FA_VANILLA, as package.py) + mod/source constants written by the batch."""
    global _OPTS
    if _OPTS is None:
        van=Path(os.environ.get('FA_VANILLA','/home/sam/tars/work/ba-dev/replicas/codex/work/lateralus-infantry-20261110/vanilla'))
        con=Path(__file__).resolve().parents[2]/'mod/source/UserData/FreedomArrow/constants'
        out={}
        for vf,cf in (('OptionsJson.json','options.json'),('ModificationsJson.json','modifications.json')):
            t={r['Id']:dict(r) for r in json.loads((van/vf).read_text())}
            assert (con/cf).is_file(),('PvE loadouts need the batch constants (run batch_0_9_5b.py first)',con/cf)
            for k,v in json.loads((con/cf).read_text()).items():
                if v is None:t.pop(int(k),None)
                else:t.setdefault(int(k),{'Id':int(k)}).update(v)
            out[vf]=t
        _OPTS=out
    return _OPTS
def default_option(mod):
    opts=[o for o in _tables()['OptionsJson.json'].values() if o.get('ModificationId')==mod]
    assert opts,('PvE: modification has no options',mod)
    d=[o for o in opts if o.get('IsDefault')] or sorted(opts,key=lambda o:(o.get('Order',0),o['Id']))
    return d[0]['Id']
def option_for(uid,mod):
    """The option the PvE maps bake for card uid's modification mod: its PINNED option (by Name) or the modification's current default."""
    M=_tables()['ModificationsJson.json'];assert M.get(mod,{}).get('UnitId')==uid,('PvE: modification is not this card\'s',uid,mod)
    name=PINNED.get(uid,{}).get(mod)
    if name is None:return default_option(mod)
    hit=[o['Id'] for o in _tables()['OptionsJson.json'].values() if o.get('ModificationId')==mod and o.get('Name')==name]
    assert len(hit)==1,('PvE: pinned option not found (renamed or removed?)',uid,mod,name,hit)
    return hit[0]
# 3 Dec 2026: the bombers were in each other's decks (B-52H is Airborne, B-1B is Stryker Cavalry) and are swapped above. Neither Stryker
# Cavalry nor Armored Brigade has a helicopter, so Chkalovsk keeps the AH-64D Longbow (Airborne) as its attack helicopter, the one card
# from outside its two decks (queued_checks.py allows only the entries here).
SPEC_EXCEPTIONS={('Chkalovsk vs USA',8),('Airport vs Russia',240),('Daugavpils vs Russia',240)}   # 240: BMPT moved to Mechanized (NightxBandit row 3, 4 Dec); the minute-4 wave keeps it
# AI money is unlimited (Osama 19 Nov 2026 22:4x: "the AI gets access to everything ... no cap for points"); the live-unit cap and purchase
# intervals still apply. Random whole-faction decks were asked for too, but held back for now (Osama 22:5x: "be conservative with the decks").
TRANSPORT={57:41,60:253,62:22,63:180,66:82,70:180,72:392,75:184,108:141,109:142,110:141,111:141,112:141,117:254,119:212,122:216,126:212,127:365,130:253,132:141,133:254,134:254,146:41,150:392,351:82,353:254,370:41,372:212,398:365,399:365,401:365,407:180,408:180,416:184,419:212,449:33,459:253,701:22,1136:1228,1137:1228,1139:1228,1143:1228,1146:1228,1154:1248,1157:1248,1163:1248,1166:1230,1172:1064,1175:1064,1176:1064,1181:1230,1182:1076,1183:1076,1185:1076,1192:1076,1196:1079,1198:1079,1205:1079}
# Osama 27 Nov 2026 19:5x: "no walking squads ever". These recon squads had no carrier and walked from the spawn; each gets a same-faction
# carrier with enough seats (0.9.8 data: men -> seats): Force Recon 6 -> ACV 14, Cavalry Scouts 3 / Scouts Stryker 6 -> Stryker ICV 9,
# VDV Razvedka / VDV Spetsnaz 5 -> BTR-D 10, Razvedka Mech 7 -> K16 Bumerang 8, Airborne Recce 4 -> RSOV 6, Recon Patrol 6 -> ZSD-89 10.
# queued_checks.py fails the build if any spawned infantry squad is not inside a carrier.
TRANSPORT.update({61:180,65:22,277:22,114:141,116:141,123:253,350:184,1201:1064})
UNITS.update({22:(2,[(4, 9), (3, 7)]),
       33:(2,[(13, 31), (16, 41)]),
       41:(2,[(24, 61), (23, 59)]),
       82:(2,[(279, 754)]),
       141:(2,[(88, 244)]),
       142:(2,[(385, 1430), (590, 2091)]),
       180:(2,[(139, 377), (552, 1957)]),
       184:(0,[(142, 384)]),
       212:(2,[(183, 484), (184, 487)]),
       216:(2,[(189, 498)]),
       253:(2,[(242, 635), (244, 639)]),
       254:(2,[(245, 641), (246, 644)]),
       365:(2,[(448, 1612), (449, 1616)]),
       392:(2,[(503, 1809)]),
       1064:(2,[]),
       1076:(2,[(2018994, 31061)]),
       1079:(2,[]),
       1228:(2,[(2016080, 24360)]),
       1230:(2,[]),
       1248:(2,[])})
# China cards added 3 Dec 2026 (default options, 0.9.11-dev.6 data).
UNITS.update({6007:(0,[]),1296:(2,[]),1191:(1,[]),6005:(1,[]),1411:(2,[(2020683,31340),(2020684,31341)]),1407:(0,[]),1199:(1,[]),
       6023:(2,[(3000015,29045)]),948:(2,[(3000007,29022)]),968:(2,[(2021567,31425)]),920:(3,[]),1443:(0,[]),1439:(3,[]),1039:(3,[]),
       943:(6,[(2016862,24458)]),1245:(5,[(2017548,24569),(2017567,24577)]),1226:(6,[(2016771,24437)]),915:(6,[(2016374,24381)]),
       1230:(2,[]),1413:(2,[(2020746,31353),(2020745,31350)]),1403:(2,[]),6011:(2,[(3000005,29017)])})
# Carriers the specs allow today (TransportAvailabilities), seats >= men: ZSD-89, ZSL-92B and the old Lynx ATV are hidden, ZBD-05 is 1413 now.
TRANSPORT.update({1175:1230,1172:1230,1192:1413,1191:1413,6005:1413,1205:1403,1201:1403,1199:1403,1198:1403,
                  1136:6011,1146:6011,1139:6011,1143:6011,1137:6011})
# US/RU recon carriers the decks allow (3 Dec 2026; the 27 Nov picks ACV, Stryker ICV, RSOV and K16 are not in these squads' transport lists).
TRANSPORT.update({61:29,277:21,65:37,350:82,123:214})
UNITS.update({29:(0,[(7,18)]),21:(0,[(19,757),(5,49)]),37:(0,[(22,57),(489,1765),(490,1767)]),214:(2,[(186,491),(187,494)])})
def opening(waves,cards=None):
    """The AI's opening deployment, as a player's first buy: waves 1 and 2 together (infantry mounted), 1 minute after the deployment pause.
    Osama 19 Nov 2026 22:4x: "opening should be moto, helo and air heavy": plus attack helicopters (OPENING_HELOS per player); fixed-wing aircraft come from the
    purchase channel, which starts buying at 20 s (FIRST_BUY 45 -> 20)."""
    merged={}
    for _,c in waves[:2]:
        for u,n in c.items():merged[u]=merged.get(u,0)+n
    # Osama 2 Dec 2026 09:17 PST (thread 1572407822849810463): "we need to tune down PVE ai helos at start of game"; planned as a cut of about
    # half (patch-notes/next/PLANNED-after-0.9.10.md), made 3 Dec on his "And we toned down the helo rush right": 2 -> 1 per player.
    OPENING_HELOS=1
    if cards:merged[cards['ch1'][3]]=merged.get(cards['ch1'][3],0)+OPENING_HELOS
    # Osama 20 Nov 2026 00:0x: "Can we make it so units spawn at start of game I don't know why you made it one minute delay": minute 0, and the
    # online flavor hooks it to the script start, so the opening force spawns during deployment like the players' units.
    return [(0,merged)]

# ---- Lua decision AI (Osama 13:2x PST: "we should be using real AI", "Plug it into all of them but make sure they fast move and use roads").
# BrokenArrowAI (seaborndan/BrokenArrowAI 4e4e6450, the pinned checkout on the deck; NOT copied into this repo, see LICENSE NOTE) commands the
# China units: it reads the battlefield every few seconds, picks objectives, supports, flanks, pulls damaged units back and moves on roads
# (MoveToFast) for anything further than FAST_MOVE_MIN, attack-moving the last leg. The waves above stay as its reinforcements; the scripted
# capture/escort orders are left out when the AI is in, so two commanders never fight over one unit. Terrain (cover, chokepoints, overwatch)
# comes from pve_terrain/ba_terrain_<scene>.lua, baked from the game's Navigation files by its tools/bake_terrain.py.
# Changes to the pinned source, applied here so the checkout stays pristine:
# - commanders: the Bravo players (AI bot slots online from 0.9.2-dev.1, and offline), instead of IsBot only;
# - FAST_MOVE_MIN 700 -> 150 m; a unit's first order after it is called in, and any non-attack move beyond 100 m, use the roads (Osama 19 Nov 2026:
#   "sometimes when it calls in a new unit they don't use the roads").
# LICENSE NOTE: the repository has no licence file; ask the author before shipping it outside the team.
import os
AI_SRC=Path(os.environ.get('FA_PVE_AI_SRC','/home/sam/tars/work/ba-dev/replicas/codex/work/ba-tool-verification-20261102/toolkit/sources/BrokenArrowAI'))
AI_FILES=['ba_tactics.lua','ba_roles.lua','ba_doctrine.lua','ba_field.lua','ba_mind.lua','ba_brain.lua']
# Roles 31 (Marines-type assault infantry: Marines, Sea Dragons, Marines PF-98) and 32 (recon infantry: Recon Patrol, Scouts) are missing from
# BrokenArrowAI's role table, so the brain logged them "<-- UNMAPPED ROLE" and moved them as "other" (6 Dec 2026 dev.29 PvE logs, also 28/29 Nov).
# Both now count as infantry (they dismount, hold and capture like riflemen); 32 buys in the recon slot (Osama 6 Dec "apply the fixes, play PVE").
def ai_file(f):
    t=(AI_SRC/'ai'/f).read_text(encoding='utf-8')
    if f!='ba_roles.lua':return t
    for a,b in (('  [34] = { "aa",    "MANPADS"      },','  [34] = { "aa",    "MANPADS"      },\n  [31] = { "inf",   "Infantry"     },  -- FA: Marines\n  [32] = { "inf",   "ReconInfantry"},  -- FA: Recon Patrol, Scouts'),
                ('  [15] = true, [16] = true, [30] = true, [34] = true,','  [15] = true, [16] = true, [30] = true, [34] = true, [31] = true, [32] = true,'),
                ('  [34] = "manpads",','  [34] = "manpads", [31] = "infantry", [32] = "recon",')):
        assert t.count(a)==1,('BrokenArrowAI roles changed: '+a[:40]);t=t.replace(a,b)
    return t
TERRAIN=Path(__file__).resolve().parent/'pve_terrain'
# MoonSharp 2.0 (the game's Lua) can leave a stale value in a local declared without a value ("local best, bd"): found 12 Dec 2026 with
# the MoonSharp bench (tools/pve-ai-bench), where the toolkit's sim_world.lua picked up a leftover table {1, 2} as its "best" target on
# its first combat pass. Standard Lua sets them to nil. Every such line in the AI chunks gets an explicit "= nil" (same meaning in Lua).
_BARE_LOCAL=re.compile(r'^(\s*local [A-Za-z_]\w*(?:\s*,\s*[A-Za-z_]\w*)*)(\s*)(--.*)?$',re.M)
def nil_locals(code):return _BARE_LOCAL.sub(lambda m:m.group(1)+' = nil'+(('  '+m.group(3)) if m.group(3) else ''),code)
# Middle zones first (Osama 28 Nov 2026 16:2x PST: "preprogram each map AI to target the middle zones", "prioritize"). Each map's build bakes the
# centre of each side's ground spawns; a zone the AI does not hold gets up to MIDDLE_BONUS points when it lies halfway between them (share of
# the way from the AI's side 0.5), falling to 0 at 0.25 / 0.75 (zones near either side's spawns get none). A free zone scores 100.
MIDDLE_BONUS=30
def sides(objects):
    """Centre (x, z) of Bravo's (AI) and Alpha's (human) ground spawns."""
    out={}
    for team in ('Bravo team','Alpha team'):
        tid=next(o['_uid'] for o in objects if o.get('_type')==3 and o['_dname']==team)
        sp=[o['pos'] for o in objects if o.get('_type')==10 and o['team']['id']==tid and 5 not in o.get('spawnType2',[])]
        assert sp,(team,'no ground spawn')
        out[team]=(sum(q['X'] for q in sp)/len(sp),sum(q['Z'] for q in sp)/len(sp))
    return out['Bravo team'],out['Alpha team']
def ai_code(scene,aggr=None,side=None):
    """One Lua chunk: PvE flag + baked terrain + the AI modules + the commander (tools/deploy_lua.py order).
    aggr: the vs AI difficulty's zone scores (AGGRESSION), or None for the toolkit's own."""
    parts=['BA_FA_PVE = true   -- Freedom Arrow PvE: the AI commands the Bravo players',
           f'FA_AGGR = {{ enemy = {aggr[0]}, km = {aggr[1]} }}   -- vs AI difficulty (pve.py AGGRESSION)' if aggr else 'FA_AGGR = nil',
           (f'FA_SIDES = {{ ai = {{ x = {side[0][0]:.1f}, z = {side[0][1]:.1f} }}, human = {{ x = {side[1][0]:.1f}, z = {side[1][1]:.1f} }}, middle = {MIDDLE_BONUS} }}'
            '   -- spawn centres: middle zones first (pve.py MIDDLE_BONUS)') if side else 'FA_SIDES = nil',
           'FA_SLICES = 3   -- per-unit decisions over 3 planning passes (28 Nov)',
           'FA_FRAME_UNITS = 4   -- Part 1 (12 Dec): unit decisions per frame; a pass is spread over frames (0 = all in one frame)',
           'local FA_STATICS = {}\nfunction FA_STATIC(u, uid)\n  local s = uid ~= nil and FA_STATICS[uid]\n  if s then return s end\n'
           '  s = {}\n'
           '  local ok, v = pcall(function() return u.UnitRole end); s[1] = ok and v or nil\n'
           '  ok, v = pcall(function() return u.Name end); s[2] = ok and v or nil\n'
           '  ok, v = pcall(function() return u.Cost end); s[3] = ok and v or nil\n'
           '  if uid ~= nil then FA_STATICS[uid] = s end\n  return s\nend',
           (TERRAIN/f"ba_terrain_{scene.replace(' ','_')}.lua").read_text(encoding='utf-8')]
    parts+=[ai_file(f) for f in AI_FILES]
    code='\n'.join(parts)
    old_cond="    if safe(function() return p.IsBot end, false) then\n      local uid = safe(function() return p.UID end)"
    # The Bravo players: AI bot slots online (from 0.9.2-dev.1) and offline. LuaPlayer.TeamName is the team
    # object's name ("Bravo team" in every FA map); TeamID 1 = TeamSide.Bravo is the fallback.
    new_cond=("    local fa_bravo = string.find(tostring(safe(function() return p.TeamName end, '')), 'Bravo', 1, true) ~= nil\n"
              "                     or safe(function() return p.TeamID end, -1) == 1\n"
              "    if (BA_FA_PVE and fa_bravo) or (not BA_FA_PVE and safe(function() return p.IsBot end, false)) then\n"
              "      local uid = safe(function() return p.UID end)")
    for a,b in ((old_cond,new_cond),('  FAST_MOVE_MIN   = 700,','  FAST_MOVE_MIN   = 150,'),
                ("    far = (dx * dx + dz * dz) > (CFG.FAST_MOVE_MIN * CFG.FAST_MOVE_MIN)\n",
                 "    local d2 = dx * dx + dz * dz\n"
                 "    local uid0 = safe(function() return u.UID end)\n"
                 "    BA.faFirst = BA.faFirst or {}\n"
                 "    local first = uid0 ~= nil and not BA.faFirst[uid0]\n"
                 "    if uid0 ~= nil then BA.faFirst[uid0] = true end\n"
                 "    far = d2 > (CFG.FAST_MOVE_MIN * CFG.FAST_MOVE_MIN) or (first and d2 > 2500) or (not attack and d2 > 10000)\n"
                 "    BA.faD = math.sqrt(d2)\n"),
                # Move log (Osama 19 Nov 2026 23:1x "they dont fast move"): the first 80 orders and the fast-move count, so a test log shows
                # which command each unit got.
                ("  if ok and far then BA.stats.fastMoves = (BA.stats.fastMoves or 0) + 1 end\n",
                 "  if ok and far then BA.stats.fastMoves = (BA.stats.fastMoves or 0) + 1 end\n"
                 "  BA.faLog = (BA.faLog or 0) + 1\n"
                 "  if BA.faLog <= 300 then say(string.format(\"[MOVE] %s fast=%s d=%.0f attack=%s kind=%s ok=%s\", tostring(safe(function() return u.Name end)), tostring(far), BA.faD or -1, tostring(attack), tostring(kind), tostring(ok))) end\n"),
                ('      BA.stats.orders, BA.stats.latched, BA.stats.fires, BA.stats.withdraws,',
                 '      BA.stats.orders .. " fast=" .. tostring(BA.stats.fastMoves or 0), BA.stats.latched, BA.stats.fires, BA.stats.withdraws,'),
                ('"orders=%d latched=%d','"orders=%s latched=%d'),
                # Osama 28 Nov 2026 16:1x: "the AI isn't aggressive enough on harder modes, it kinda just caps the zones on its own side".
                # 15:47 Challenge US Chkalovsk log: 'objectives worked=1' for the whole match. distributeObjectives gives each BOT one focus
                # zone (written for 5-9 bot teams); a vs AI side is ONE bot, so all 20-36 units always worked one zone. A bot with fewer
                # bots than focus zones now also claims the other focus zones; stickyTarget already spreads units over a bot's claims.
                ("\n  end\n\n  for i = 1, n do\n    if teamBots[i] ~= nil then teamBots[i].claimed = claims[i] end",
                 # 6 Dec 2026 (dev.29 logs, Osama "apply the fixes, play PVE"): the local Skirmish vs AI maps and the PvE wave maps have 5 Bravo
                 # bot slots but one of them owns every unit, so n (5) >= focus and the rule above never fired: 'objectives worked=1' all match.
                 # Count only bots that have units.
                 "\n    local fa_active = 0\n"
                 "    for i = 1, n do local u = teamBots[i] and teamBots[i].units; if u ~= nil and #u > 0 then fa_active = fa_active + 1 end end\n"
                 "    if BA_FA_PVE and fa_active < focus then\n"
                 "      for i = 1, n do\n"
                 "        if claims[i][1] ~= nil then\n"
                 "          for j = 1, focus do\n"
                 "            if targets[j].o.key ~= claims[i][1].o.key then claims[i][#claims[i] + 1] = targets[j] end\n"
                 "          end\n"
                 "        end\n"
                 "      end\n"
                 "    end\n"
                 "  end\n\n  for i = 1, n do\n    if teamBots[i] ~= nil then teamBots[i].claimed = claims[i] end"),
                # Zone scores per difficulty (AGGRESSION): a zone the enemy holds against a free one, and the loss per km from the AI's centre.
                ("    if free then score = 100 elseif not mine then score = 85 else score = 25 end\n",
                 "    if free then score = 100 elseif not mine then score = (FA_AGGR and FA_AGGR.enemy) or 85 else score = 25 end\n"),
                # Osama 28 Nov 2026 16:3x ("make the fixes please ... for the AI", after "I just don't see a lot of infantry in pve"): the
                # 15:47 log had 3 logged dismounts. Transports unload only 180-700 m from their target, but the AI stages its assaults 800-2,200 m
                # short of a zone, so a carrier waiting at its staging point never put its squad down. In PvE the window was 150-1,000 m.
                # Osama 7 Dec 2026 16:2x "We need the AI to buy way more infantry and fit them to unload closer": every logged unload on 6 Dec
                # (dev.29, Dead Center) was 967-991 m short of the zone, so the squads walked the last kilometre and the IFVs arrived alone.
                # The window is now 120-450 m.
                ('  UNLOAD_RANGE    = 700,','  UNLOAD_RANGE    = BA_FA_PVE and 450 or 700,'),
                ('  UNLOAD_MIN      = 180,','  UNLOAD_MIN      = BA_FA_PVE and 120 or 180,'),
                # The status line also counts every unload (the "dismounted" line is printed for the first 3 only).
                ('.. "%d capture slots", BA.stats.assaults','.. "%d capture slots, %d unloads", BA.stats.assaults'),
                ('BA.stats.captures))','BA.stats.captures, BA.stats.unloads or 0))'),
                ("      score = score - (dist(centre, o.pos) / 1000.0) * CFG.DISTANCE_PENALTY\n",
                 "      score = score - (dist(centre, o.pos) / 1000.0) * ((FA_AGGR and FA_AGGR.km) or CFG.DISTANCE_PENALTY)\n"
                 # Middle zones first (MIDDLE_BONUS): share of the way from the AI's spawns to the human's, 0.5 = halfway.
                 "    end\n"
                 "    if FA_SIDES ~= nil and not mine and o.pos ~= nil then\n"
                 "      local da = math.sqrt((o.pos.x - FA_SIDES.ai.x) ^ 2 + (o.pos.z - FA_SIDES.ai.z) ^ 2)\n"
                 "      local dh = math.sqrt((o.pos.x - FA_SIDES.human.x) ^ 2 + (o.pos.z - FA_SIDES.human.z) ^ 2)\n"
                 "      if da + dh > 1 then\n"
                 "        local off = math.abs(da / (da + dh) - 0.5)\n"
                 "        if off < 0.25 then score = score + FA_SIDES.middle * (1 - off / 0.25) end\n"
                 "      end\n")):
        assert code.count(a)==1,('BrokenArrowAI changed: '+a[:40]);code=code.replace(a,b)
    # Osama 28 Nov 2026 16:2x (thread 1573561286803980289), after a Challenge US Chkalovsk game on dev.11: "the ai game is very laggy ... lots of
    # stutters", "the ai doesn't drop off its infantry", "they tend to drive out of the middle past us into the zones on our side of the map".
    # His log: 260 frames over 50 ms in 9 min, one every 1-2 s (80-350 ms), none with FAModels work, growing with the AI's unit count: the 1 s
    # planning pass. Offline (Lua 5.2, Airbase terrain, self-play) the pass is census 15 %, influence field 15 %, per-unit decisions 66 %.
    for a,b in (
        # 1. Per-unit decisions split over FA_SLICES passes (a unit is decided every 3rd pass, a new unit at once); orders already latch.
        ("  BA.nextPlan = BA.t + CFG.PLAN_INTERVAL\n",
         "  BA.nextPlan = BA.t + CFG.PLAN_INTERVAL\n  BA.faPass = (BA.faPass or 0) + 1\n"),
        ("      local why = needsWithdraw(rec)\n      if why ~= nil then",
         "      local why = needsWithdraw(rec)\n"
         "      if BA_FA_PVE and FA_SLICES > 1 and BA.intent[rec.uid] ~= nil and (rec.uid % FA_SLICES) ~= (BA.faPass % FA_SLICES) then\n"
         "        -- Freedom Arrow: decided on another pass\n"
         "      elseif why ~= nil then"),
        # 2. Census and field: name, role and cost never change, so they are read once per unit (UID) instead of every pass.
        ("      local role = safe(function() return u.UnitRole end)\n      local name = safe(function() return u.Name end)\n"
         "      local cost = safe(function() return u.Cost end)\n",
         "      local uid0 = safe(function() return u.UID end)\n"
         "      local fs = FA_STATIC(u, uid0)\n"
         "      local role, name, cost = fs[1], fs[2], fs[3]\n"),
        ("                    uid = safe(function() return u.UID end),\n","                    uid = uid0,\n"),
        ("              local role = safe(function() return u.UnitRole end)\n              local nm = safe(function() return u.Name end)\n",
         "              local fs = FA_STATIC(u, safe(function() return u.UID end))\n              local role, nm = fs[1], fs[2]\n"),
        ("                          cost = safe(function() return u.Cost end, 100),\n","                          cost = fs[3] or 100,\n"),
        # 3. Transports drop their squad at the staging point too (assaults stage 800-2200 m short, outside the 180-700 m window, so squads
        #    rode around mounted), and may drop again 30 s later if a squad got back in.
        ("          if not BA.unloaded[rec.uid] then\n",
         "          if not BA.unloaded[rec.uid] or (BA_FA_PVE and BA.t - BA.unloaded[rec.uid] > 30) then\n"),
        ("               and near < CFG.UNLOAD_RANGE and near > CFG.UNLOAD_MIN then\n",
         "               and ((near < CFG.UNLOAD_RANGE and near > CFG.UNLOAD_MIN)\n"
         "                    or (BA_FA_PVE and ph ~= nil and ph.mode == \"stage\" and stagePos ~= nil and rec.pos ~= nil\n"
         "                        and dist(rec.pos, stagePos) < CFG.STAGE_R and dist(stagePos, tpos) < 600)) then\n"),
        ("                BA.unloaded[rec.uid] = true\n","                BA.unloaded[rec.uid] = BA.t\n"),
        ("                if (BA.stats.unloads or 0) <= 3 then\n","                if (BA.stats.unloads or 0) <= 20 then\n"),
        ):
        assert code.count(a)==1,('BrokenArrowAI changed (28 Nov perf/unload): '+a[:50]);code=code.replace(a,b)
    # PvE AI plan Part 1 (Lateralus 12 Dec 2026, thread Lateralus: "start implementing as much of the plan"): a planning pass no longer decides
    # every unit in one frame. The pass's first frame does the census, the field, the objectives and the team plan; the per-unit decisions
    # then run FA_FRAME_UNITS units per frame in the following frames (executeBot is called once per frame with only that frame's units).
    # A unit is checked alive again in the frame it is decided (the census may be a few frames old; Lateralus's rule: no stale unit list for
    # orders). Artillery runs in the first decision frame only. A new pass starts only after the last one is finished ("overrun" counted).
    for a,b in (
        ("  if BA.t < BA.nextPlan then return end\n  BA.nextPlan = BA.t + CFG.PLAN_INTERVAL\n  BA.faPass = (BA.faPass or 0) + 1\n",
         "  if BA_FA_PVE and FA_FRAME_UNITS > 0 and BA.faWork ~= nil then\n"
         "    FA_SLICE_STEP()\n"
         "    return\n"
         "  end\n"
         "  if BA.t < BA.nextPlan then return end\n  BA.nextPlan = BA.t + CFG.PLAN_INTERVAL\n  BA.faPass = (BA.faPass or 0) + 1\n"),
        ("      for _, bot in ipairs(teamBots) do\n        local okb, errb = pcall(function() executeBot(bot, threats, objs) end)\n",
         "      if BA_FA_PVE and FA_FRAME_UNITS > 0 then\n"
         "        BA.faNext = BA.faNext or {}\n"
         "        for _, bot in ipairs(teamBots) do BA.faNext[#BA.faNext + 1] = { bot = bot, threats = threats, objs = objs } end\n"
         "      end\n"
         "      for _, bot in ipairs((BA_FA_PVE and FA_FRAME_UNITS > 0) and {} or teamBots) do\n"
         "        local okb, errb = pcall(function() executeBot(bot, threats, objs) end)\n"),
        ("    if BA.t >= BA.nextReport then\n",
         "    if BA_FA_PVE and FA_FRAME_UNITS > 0 and BA.faNext ~= nil then\n"
         "      -- the units this pass decides (FA_SLICES: the others keep their orders), FA_FRAME_UNITS per frame\n"
         "      local sl, i = {}, 0\n"
         "      for _, w in ipairs(BA.faNext) do\n"
         "        for _, rec in ipairs(w.bot.units or {}) do\n"
         "          if rec.uid ~= nil and (FA_SLICES <= 1 or BA.intent[rec.uid] == nil or (rec.uid % FA_SLICES) == (BA.faPass % FA_SLICES)) then\n"
         "            sl[rec.uid] = math.floor(i / FA_FRAME_UNITS); i = i + 1\n"
         "          end\n"
         "        end\n"
         "      end\n"
         "      BA.faWork, BA.faNext, BA.faSliceOf, BA.faSlice = BA.faNext, nil, sl, 0\n"
         "      BA.faSlices = math.max(1, math.ceil(i / FA_FRAME_UNITS))\n"
         "    end\n"
         "    if BA.t >= BA.nextReport then\n"),
        ("      local why = needsWithdraw(rec)\n      if BA_FA_PVE and FA_SLICES > 1",
         "      local why = needsWithdraw(rec)\n"
         "      if BA_FA_PVE and BA.faSliceOf ~= nil and BA.faSliceOf[rec.uid] ~= BA.faSlice then\n"
         "        -- Freedom Arrow: decided in another frame of this pass\n"
         "      elseif BA_FA_PVE and BA.faSliceOf ~= nil and not alive(rec.u) then\n"
         "        BA.stats.faGone = (BA.stats.faGone or 0) + 1   -- died since the census\n"
         "      elseif BA_FA_PVE and FA_SLICES > 1"),
        ("  runArtillery(bot, threats)\n",
         "  if not (BA_FA_PVE and BA.faSlice ~= nil and BA.faSlice > 0) then runArtillery(bot, threats) end\n"),
        ("function AiTick()\n",
         "-- Freedom Arrow (PvE AI plan Part 1): one frame of a spread planning pass.\n"
         "function FA_SLICE_STEP()\n"
         "  for _, w in ipairs(BA.faWork) do\n"
         "    local okb, errb = pcall(function() executeBot(w.bot, w.threats, w.objs) end)\n"
         "    if not okb then\n"
         "      BA.stats.errors = BA.stats.errors + 1\n"
         "      if BA.stats.errors <= 5 then say(\"bot \" .. tostring(w.bot.uid) .. \" ERROR \" .. tostring(errb)) end\n"
         "    end\n"
         "  end\n"
         "  BA.faSlice = BA.faSlice + 1\n"
         "  if BA.faSlice >= BA.faSlices then\n"
         "    BA.faWork, BA.faSliceOf, BA.faSlice = nil, nil, nil\n"
         "    if BA.t > BA.nextPlan then BA.stats.faOverruns = (BA.stats.faOverruns or 0) + 1 end\n"
         "  end\n"
         "end\n\n"
         "function AiTick()\n"),
        ):
        assert code.count(a)==1,('BrokenArrowAI changed (Part 1 frames): '+a[:50]);code=code.replace(a,b)
    # Part 1 item 5: the influence field is rebuilt over several frames into new tables (FIELD_FRAME_UNITS units, FIELD_FRAME_CELLS
    # cleared cells per frame) and swapped in only when complete, so decisions never read a half-built field. The first build is spread
    # too (Lateralus 16 Dec 2026, option A); the first decision pass waits for it (below). Same stamps, same order, same arithmetic as F.rebuild.
    for a,b in (
        ("  F.built = (F.built or 0) + 1\nend\n",
         "  F.built = (F.built or 0) + 1\nend\n\n"
         "-- Freedom Arrow (PvE AI plan Part 1): the same rebuild spread over frames, into new tables swapped in at the end.\n"
         "FIELD_FRAME_UNITS, FIELD_FRAME_CELLS = 12, 2048\n"
         "function F.faBegin(units, n)\n"
         "  if not F.ready then F.init() end\n"
         "  F.faJob = { units = units, n = n, i = 0, c = 0, t = {}, a = {}, v = {}, f = {} }\n"
         "end\n"
         "function F.faStep()\n"
         "  local j = F.faJob\n"
         "  if j == nil then return end\n"
         "  local cells = F.w * F.h\n"
         "  if j.c < cells then\n"
         "    local c1 = math.min(cells, j.c + FIELD_FRAME_CELLS)\n"
         "    local t, a, v, f = j.t, j.a, j.v, j.f\n"
         "    for i = j.c + 1, c1 do t[i], a[i], v[i], f[i] = 0, 0, 0, 0 end\n"
         "    j.c = c1\n"
         "    return\n"
         "  end\n"
         "  if j.i == 0 then F.faStamped = 0 end\n"
         "  local i1 = math.min(j.n, j.i + FIELD_FRAME_UNITS)\n"
         "  local was = F.stamped\n"
         "  F.stamped = F.faStamped\n"
         "  for i = j.i + 1, i1 do\n"
         "    local u = j.units[i]\n"
         "    if u ~= nil and u.pos ~= nil then\n"
         "      local k = u.kind or \"unknown\"\n"
         "      local r = reach(k)\n"
         "      local worth = u.cost or 100\n"
         "      if u.enemy then\n"
         "        local conc = concentration(k)\n"
         "        stamp(j.t, u.pos.x, u.pos.z, r, vsGround(k) * worth * 0.01 * conc)\n"
         "        stamp(j.a, u.pos.x, u.pos.z, r, vsAir(k) * worth * 0.01 * conc)\n"
         "        stamp(j.v, u.pos.x, u.pos.z, 400, worth * 0.01)\n"
         "      else\n"
         "        stamp(j.f, u.pos.x, u.pos.z, 800, worth * 0.01)\n"
         "      end\n"
         "    end\n"
         "  end\n"
         "  F.faStamped, F.stamped = F.stamped, was\n"
         "  j.i = i1\n"
         "  if j.i >= j.n then\n"
         "    F.threat, F.airThreat, F.value, F.friend, F.stamped = j.t, j.a, j.v, j.f, F.faStamped\n"
         "    F.built = (F.built or 0) + 1\n"
         "    F.faJob = nil\n"
         "  end\n"
         "end\n"),
        ("      BA_FIELD.rebuild(all, an)\n",
         "      if BA_FA_PVE and FA_FRAME_UNITS > 0 and BA_FIELD.faBegin ~= nil then BA_FIELD.faBegin(all, an) else BA_FIELD.rebuild(all, an) end\n"),
        # first pass of the match (Lateralus 16 Dec 2026, option A): while the first field build is still spread over frames, the pass stops
        # after the census and is retried next frame, so no decision reads an empty field and the first pass is no longer one 30-45 ms frame.
        ("      say(\"found \" .. count(BA.bots) .. \" bot players\")\n      reportPlayers()\n    end\n",
         "      say(\"found \" .. count(BA.bots) .. \" bot players\")\n      reportPlayers()\n"
         "      if BA_FA_PVE and FA_FRAME_UNITS > 0 then BA.nextPlan = BA.t; return end   -- census and field start next frame\n"
         "    end\n"),
        ("    local objs = gatherObjectives()\n",
         "    if BA_FA_PVE and FA_FRAME_UNITS > 0 and BA_FIELD ~= nil and BA_FIELD.faJob ~= nil and BA_FIELD.built == nil then\n"
         "      BA.nextPlan = BA.t; BA.stats.faFirstWait = (BA.stats.faFirstWait or 0) + 1\n"
         "      return\n"
         "    end\n"
         "    local objs = gatherObjectives()\n"),
        ("  if BA_FA_PVE and FA_FRAME_UNITS > 0 and BA.faWork ~= nil then\n    FA_SLICE_STEP()\n",
         "  if BA_FA_PVE and FA_FRAME_UNITS > 0 and BA_FIELD ~= nil and BA_FIELD.faJob ~= nil then pcall(BA_FIELD.faStep) end\n"
         "  if BA_FA_PVE and FA_FRAME_UNITS > 0 and BA.faWork ~= nil then\n    FA_SLICE_STEP()\n"),
        ):
        assert code.count(a)==1,('BrokenArrowAI changed (Part 1 field): '+a[:50]);code=code.replace(a,b)
    # Lateralus 10 Dec 2026 23:xx (thread Lateralus4, dev.6 log: LuaNode.Frame 3-5.7 s per minute, frames up to 228 ms, but only 20-35 ms of
    # it in calls into the game; the rest is the AI's own Lua): the three biggest costs in self-play made cheaper with the same results.
    # 1. stamp (influence fields, ~40 %): same arithmetic, bounds clipped once, idx/worldOf inlined. 2. bestTargetCell (~16 %, a full-grid
    # scan per call): cached until the next field rebuild. 3. classOf/kindOf/isAirUnit (~11 %, string matching per unit per pass): cached.
    a='local function stamp(field, x, z, r, amount)\n  if r <= 0 or amount <= 0 then return end\n  -- Bound the footprint. A 16km MLRS would otherwise stamp a 107x107 cell\n  -- square -- around 11,000 cell-writes for ONE unit, every rebuild, in\n  -- MoonSharp. Beyond this radius the falloff contribution is negligible and\n  -- indirect fire is already weighted down per-cell, so the cap costs accuracy\n  -- nothing and keeps a 90-unit board inside a few thousand writes.\n  if r > CFG.MAX_STAMP then r = CFG.MAX_STAMP end\n  local cr = math.ceil(r / CFG.CELL)\n  local cx, cz = F.cellOf(x, z)\n  for gz = cz - cr, cz + cr do\n    for gx = cx - cr, cx + cr do\n      local i = idx(gx, gz)\n      if i ~= nil then\n        local wx, wz = F.worldOf(gx, gz)\n        local dx, dz = wx - x, wz - z\n        local d = math.sqrt(dx * dx + dz * dz)\n        if d <= r then\n          local f = 1.0 - (d / r)\n          field[i] = field[i] + amount * f\n          F.stamped = F.stamped + 1\n        end\n      end\n    end\n  end\nend'
    assert code.count(a)==1,'BrokenArrowAI changed: field stamp';code=code.replace(a,"local function stamp(field, x, z, r, amount)\n  if r <= 0 or amount <= 0 then return end\n  if r > CFG.MAX_STAMP then r = CFG.MAX_STAMP end\n  -- Freedom Arrow (Lateralus 10 Dec 2026): same cells, same arithmetic, same order as before; the grid bounds are\n  -- clipped once and idx/worldOf are inlined (it was the AI's biggest cost: 40 % of its time in self-play).\n  local cell, w, h, x0, z0 = CFG.CELL, F.w, F.h, F.x0, F.z0\n  local cr = math.ceil(r / cell)\n  local cx, cz = F.cellOf(x, z)\n  local gx0, gx1, gz0, gz1 = cx - cr, cx + cr, cz - cr, cz + cr\n  if gx0 < 1 then gx0 = 1 end\n  if gx1 > w then gx1 = w end\n  if gz0 < 1 then gz0 = 1 end\n  if gz1 > h then gz1 = h end\n  local n = 0\n  for gz = gz0, gz1 do\n    local dz = (z0 + (gz - 0.5) * cell) - z\n    local row = (gz - 1) * w\n    for gx = gx0, gx1 do\n      local dx = (x0 + (gx - 0.5) * cell) - x\n      local d = math.sqrt(dx * dx + dz * dz)\n      if d <= r then\n        local i = row + gx\n        field[i] = field[i] + amount * (1.0 - (d / r))\n        n = n + 1\n      end\n    end\n  end\n  F.stamped = F.stamped + n\nend")
    code+='\n-- Freedom Arrow (Lateralus 10 Dec 2026, thread Lateralus4: "Making the work itself cheaper is the only viable option"): results cached,\n-- not changed. bestTargetCell scans the whole grid and gives the same answer until the fields are rebuilt; the role helpers are pure\n-- string matching on a unit\'s role and name.\ndo\n  local scan, best, builtAt = BA_FIELD.bestTargetCell, {}, -1\n  BA_FIELD.bestTargetCell = function(minValue, avoidAirThreat)\n    if not BA_FIELD.ready then return nil, 0 end\n    local b = BA_FIELD.built or 0\n    if b ~= builtAt then best, builtAt = {}, b end\n    local key = tostring(minValue) .. (avoidAirThreat and "|a" or "|g")\n    local c = best[key]\n    if c == nil then\n      local p, v = scan(minValue, avoidAirThreat)\n      c = { p ~= nil, p and p.x, p and p.z, v }\n      best[key] = c\n    end\n    if not c[1] then return nil, c[4] end\n    return { x = c[2], y = 100, z = c[3] }, c[4]\n  end\n  local function memo2(fn)\n    local m = {}\n    return function(a, b)\n      local k = tostring(a) .. "\\1" .. tostring(b)\n      local v = m[k]\n      if v == nil then v = fn(a, b); m[k] = v end\n      return v\n    end\n  end\n  BA_ROLE.classOf = memo2(BA_ROLE.classOf)\n  BA_ROLE.kindOf = memo2(BA_ROLE.kindOf)\n  local air, airM = BA_ROLE.isAirUnit, {}\n  BA_ROLE.isAirUnit = function(role, class, name)\n    local k = tostring(role) .. "\\1" .. tostring(class) .. "\\1" .. tostring(name)\n    local v = airM[k]\n    if v == nil then v = air(role, class, name); airM[k] = v end\n    return v\n  end\nend\n'
    # Lateralus 19 Dec 2026 (thread 1583991972694196339, "go"): the LuaNode error -> own input link was refused by the game ("Self node
    # connection!", 58 live sessions 15-19 Dec), so a Lua error ended the AI for the match. ba_brain's AiTick runs init() and the FA frame
    # and field steps outside its own pcall; every AiTick now runs inside one more pcall and the node never sees an error.
    code+=('\n-- Freedom Arrow: one error never ends the AI script (Lateralus 19 Dec 2026).\n'
           'FA_AI_TICK = AiTick\nFA_TICK_ERRORS = 0\n'
           'function AiTick()\n'
           '  local ok, err = pcall(FA_AI_TICK)\n'
           '  if not ok then\n'
           '    FA_TICK_ERRORS = FA_TICK_ERRORS + 1\n'
           '    if FA_TICK_ERRORS <= 5 or FA_TICK_ERRORS % 100 == 0 then\n'
           '      pcall(function() API.Print("[AI] FA AiTick error " .. FA_TICK_ERRORS .. ": " .. tostring(err)) end)\n'
           '    end\n'
           '  end\n'
           'end\n')
    return nil_locals(code)
def pve_header(objects,players,budget=None,split=False):
    """split: this LuaNode buys for one Bravo bot (one of several), so the unit cap and the infantry extra are per bot (players = 1)."""
    bravo=next(o['_uid'] for o in objects if o.get('_type')==3 and o['_dname']=='Bravo team')
    sp=[o['pos'] for o in objects if o.get('_type')==10 and o['team']['id']==bravo and 5 not in o.get('spawnType2',[])]
    spawns=', '.join(f"{{x={q['X']:.1f}, y={q['Y']:.1f}, z={q['Z']:.1f}}}" for q in sp)
    return f'''BA_FA_PVE = true   -- Freedom Arrow PvE: the AI commands and buys for the Bravo players
FA_SPLIT_OWNERS = {'true' if split else 'false'}   -- true: this channel buys for its own Bravo slot (storage BPn), not for all bots in turn
BA_FA_MAX_UNITS = {budget["cap"] if budget else AI_MAX_UNITS*(1 if split else players)}
FA_UNLIMITED = true   -- card ranking only; vs AI maps charge a wallet (FA_PAY) per purchase
FA_INF_SHARE = 0.5   -- Osama 7 Dec 2026: the AI aims for infantry as half of its ground units
FA_INF_COOLDOWN = {INF_COOLDOWN}   -- s between purchases of the same infantry card (other ground cards: cost/2 + 80 s)
FA_INF_EXTRA = {INF_EXTRA*(1 if split else players)}   -- infantry it may buy past BA_FA_MAX_UNITS
function FA_INF_ROOM(units)
  if BA_ROLE == nil or #units >= BA_FA_MAX_UNITS + FA_INF_EXTRA then return false end
  local inf, gnd = 0, 0
  for i = 1, #units do
    local okr, r = pcall(function() return units[i].UnitRole end)
    local okn, n = pcall(function() return units[i].Name end)
    local k = BA_ROLE.kindOf(okr and r or nil, okn and n or nil)
    if k == "infantry" then inf = inf + 1
    elseif not (BA_ROLE.AIR_KINDS and BA_ROLE.AIR_KINDS[k]) then gnd = gnd + 1 end
  end
  return inf < math.max(2, (inf + gnd) * FA_INF_SHARE)
end
BA_FA_SPAWNS = {{ {spawns} }}   -- Bravo ground spawns: purchases arrive here, as a player's do
local fa_pick = 0
function FA_SPAWN()
  fa_pick = fa_pick % #BA_FA_SPAWNS + 1
  local s = BA_FA_SPAWNS[fa_pick]
  return Vectors.CreateVector3(s.x, s.y, s.z)
end
local function fa_isbravo(p)
  local ok, n = pcall(function() return p.TeamName end)
  if ok and n ~= nil and string.find(tostring(n), 'Bravo', 1, true) ~= nil then return true end
  local ok2, t = pcall(function() return p.TeamID end)
  return ok2 and t == 1
end
function FA_IS_BRAVO(uid)
  local ok, ps = pcall(function() return API.GetAllPlayers() end)
  if not ok or ps == nil then return false end
  for _, p in pairs(ps) do
    local ok2, u = pcall(function() return p.UID end)
    if ok2 and u == uid then return fa_isbravo(p) end
  end
  return false
end
-- Budget parity: the richest human's current money.
function FA_HUMAN_MONEY()
  local ok, ps = pcall(function() return API.GetAllPlayers() end)
  if not ok or ps == nil then return 0 end
  local best = 0
  for _, p in pairs(ps) do
    if not fa_isbravo(p) then
      local ok2, m = pcall(function() return p:GetMoney() end)
      if ok2 and type(m) == 'number' and m > best then best = m end
    end
  end
  return best
end
-- The owner of the bought units: the Bravo AI players in turn (online they are bot slots, as in "TEST YOUR DECK"), so each bot in a
-- 2v2 or 3v3 gets its share. If no Bravo player is a bot, "Bravo Player 1", else the lowest Bravo UID.
local fa_turn = 0
function FA_BRAVO_UID()
  local ok, ps = pcall(function() return API.GetAllPlayers() end)
  if not ok or ps == nil then return nil end
  local bots, first, best = {{}}, nil, nil
  for _, p in pairs(ps) do
    if fa_isbravo(p) then
      local ok2, u = pcall(function() return p.UID end)
      local ok3, nm = pcall(function() return p.PlayerName end)
      local ok4, b = pcall(function() return p.IsBot end)
      if ok2 and u ~= nil then
        if ok4 and b then bots[#bots + 1] = u end
        if ok3 and nm == 'Bravo Player 1' then first = u end
        if best == nil or u < best then best = u end
      end
    end
  end
  if #bots > 0 then
    table.sort(bots)
    fa_turn = fa_turn % #bots + 1
    return bots[fa_turn]
  end
  return first or best
end
-- Step A fix (Lateralus 17 Dec 2026: "the AI seemed to stop buying units"): buying channel BPn's owner. The mission storage value BPn
-- (upstream ownerUID) came back empty online and offline in 0.9.15-dev.1/dev.2, so every channel skipped its slot and the AI never
-- bought. The storage value is still used when it resolves; otherwise BPn is the n-th Bravo AI bot (sorted by UID), nil if there is none.
local fa_slot_said = {{}}
function FA_SLOT_UID(slot)
  local ok, pd = pcall(function() return API.GetMissionStorageData(slot) end)
  if ok and pd ~= nil then
    local ok2, u = pcall(function() return API.ConvertToPlayerUID(pd) end)
    if ok2 and u ~= nil and u >= 0 then return u end
  end
  local j = tonumber(string.match(tostring(slot), '(%d+)$'))
  local okp, ps = pcall(function() return API.GetAllPlayers() end)
  if j == nil or not okp or ps == nil then return nil end
  local bots = {{}}
  for _, p in pairs(ps) do
    if fa_isbravo(p) then
      local okb, isb = pcall(function() return p.IsBot end)
      local oku, u = pcall(function() return p.UID end)
      if okb and isb and oku and u ~= nil then bots[#bots + 1] = u end
    end
  end
  table.sort(bots)
  local u = bots[j]
  if not fa_slot_said[slot] then
    fa_slot_said[slot] = true
    print('[BUY] ' .. tostring(slot) .. ': owner from the Bravo bot list (' .. tostring(#bots) .. ' bots) -> ' .. tostring(u))
  end
  return u
end
'''
PURCHASE_FILES=['ba_tactics.lua','ba_roles.lua','ba_doctrine.lua','ba_field.lua','ba_mind.lua','ba_purchase.lua']
def purchase_code(scene,header):
    parts=[header,(TERRAIN/f"ba_terrain_{scene.replace(' ','_')}.lua").read_text(encoding='utf-8')]
    parts+=[ai_file(f) for f in PURCHASE_FILES]
    code='\n'.join(parts)
    for a,b in (('local function rallyPoint(units)\n','local function rallyPoint(units)\n  if BA_FA_SPAWNS ~= nil then return FA_SPAWN() end\n'),
                ('local function fallbackDrop(uid)\n','local function fallbackDrop(uid)\n  if BA_FA_SPAWNS ~= nil then return FA_SPAWN() end\n'),
                ('local function ownerUID(slot)\n','local function ownerUID(slot)\n  if BA_FA_PVE and not FA_SPLIT_OWNERS then return FA_BRAVO_UID() end\n  if BA_FA_PVE then return FA_SLOT_UID(slot) end\n'),
                ('local function isBotUID(uid)\n','local function isBotUID(uid)\n  if BA_FA_PVE then return FA_IS_BRAVO(uid) end\n'),
                ('  MAX_UNITS   = 26,','  MAX_UNITS   = BA_FA_MAX_UNITS or 26,'),
                ('  FIRST_BUY   = 45.0,','  FIRST_BUY   = 20.0,'),
                # Osama 19 Nov 2026 23:3x: "force the AI to buy ASF at the start", "at least 1 per player": the first channel-1 purchase is the
                # fighter pin (input_1, 1 x players), without waiting for an enemy-air mission; later air buys stay mission-driven.
                ('  local kind = CYCLE[((BUY.slot[slot].step - 1) % #CYCLE) + 1]\n',
                 '  local kind = CYCLE[((BUY.slot[slot].step - 1) % #CYCLE) + 1]\n'
                 '  if BA_FA_PVE and not BUY.slot[slot].faAsf then BUY.slot[slot].faAsf = true; kind = "fighter"; say(slot .. ": opening ASF (forced)") end\n'
                 '  if faOver then kind = "ground" end   -- FA: over the unit cap only infantry is bought\n'),
                # Osama 7 Dec 2026 16:2x "We need the AI to buy way more infantry": in PvE the cap (AI_MAX_UNITS x players, 14 for one player)
                # was full after the opening, so the AI bought nothing until it lost units. Both channels may now buy INFANTRY past the cap,
                # up to FA_INF_EXTRA more units, while infantry is under half of its ground units (FA_INF_SHARE; was a third).
                # The two infantry cards (channel 1 "pin input_5", channel 2 "kind:infantry") come back after FA_INF_COOLDOWN.
                ('  local wait = cooldownFor(kind, cost, true)\n',
                 '  local wait = cooldownFor(kind, cost, true)\n'
                 '  if BA_FA_PVE and (name == "kind:infantry" or name == "pin input_5") then wait = FA_INF_COOLDOWN end\n'),
                ('  local units = aliveList(BUY.slot[slot].uid)\n\n  if #units >= CFG.MAX_UNITS then return end\n',   # channel 1
                 '  local units = aliveList(BUY.slot[slot].uid)\n\n  local faOver = false\n'
                 '  if #units >= CFG.MAX_UNITS then\n'
                 '    if not (BA_FA_PVE and FA_INF_ROOM ~= nil and FA_INF_ROOM(units)) then return end\n'
                 '    faOver = true\n'
                 '  end\n'),
                ('  local units = aliveList(BUY.slot[slot].uid)\n  if #units >= CFG.MAX_UNITS then return end\n',   # channel 2
                 '  local units = aliveList(BUY.slot[slot].uid)\n  local faOver = false\n'
                 '  if #units >= CFG.MAX_UNITS then\n'
                 '    if not (BA_FA_PVE and FA_INF_ROOM ~= nil and FA_INF_ROOM(units)) then return end\n'
                 '    faOver = true\n'
                 '  end\n'),
                # Upstream bug: tick() calls situation() before its `local function` line, so with ba_field/ba_mind loaded (the deploy
                # order its README uses) channel 1 hit a nil global and never bought. Measured with its own test_purchase.lua: 9 of 24 fail
                # with field+mind loaded, all 24 pass with this forward declaration.
                ('local function tick(slot)','local situation   -- forward declaration (see pve.py)\nlocal function tick(slot)'),
                ('local function situation(uid, team, units)','situation = function(uid, team, units)'),
                # Budget parity (the toolkit's own principle): the empty Bravo slot has no money, so channel 2 would rate every card
                # unaffordable. In PvE it is rated against the richest human's money instead; spending is still capped by the purchase
                # interval, card cooldowns and BA_FA_MAX_UNITS.
                ('  ctx.money = (type(money) == "number") and money or 0','  ctx.money = (type(money) == "number") and money or 0\n  if BA_FA_PVE then ctx.money = FA_UNLIMITED and 1000000000 or FA_HUMAN_MONEY() end'),
                # Osama 28 Nov 2026 16:3x "I just don't see a lot of infantry in pve": the 15:47 Challenge match had 8 infantry of 34-36 units
                # (armour 14-15). In PvE the infantry card gets +0.6 while infantry is under a third of the AI's ground units (at least 2).
                ('      local sc = BA_MIND.scorePurchase(kind, ctx)\n',
                 '      local sc = BA_MIND.scorePurchase(kind, ctx)\n'
                 '      if BA_FA_PVE and kind == "infantry" and sc > -1e8 then\n'
                 '        local tot = 0\n'
                 '        for k2, v2 in pairs(ctx.have) do if not (BA_ROLE ~= nil and BA_ROLE.AIR_KINDS and BA_ROLE.AIR_KINDS[k2]) then tot = tot + v2 end end\n'
                 '        if (ctx.have.infantry or 0) < math.max(2, tot * FA_INF_SHARE) then sc = sc + 1.2 end\n'
                 '      end\n'),
                # Osama 29 Nov 2026 00:2x "the AI in the pve modes don't buy any infantry ... its just a spam of ifvs driving around". His
                # 00:09 [FA] PvE AI Medium CN Highway log: channel 2 bought infantry twice in 11 minutes and nothing else, because with the
                # +0.6 above infantry stayed its best kind and buy2 returns while that one card is on cooldown (about 3 min); channel 1 kept
                # buying copies of field vehicles (PTL-02 x2, ZTL-11, Z-19, an empty ZSD-89 carrier). Now in PvE:
                # 1. channel 2 scores only kinds whose card is off cooldown, so it buys the next best kind instead of nothing;
                ('    if pinValue(pin) ~= nil then\n',
                 '    if pinValue(pin) ~= nil and (not BA_FA_PVE or cardReady(slot, "kind:" .. kind, t)) and (not faOver or kind == "infantry") then\n'),
                # 2. channel 1's ground buy takes its infantry card (input_5, the ground seed: an infantry squad on every map) while infantry is
                #    under a third of the AI's ground units (at least 2) and that card is off cooldown, instead of copying a vehicle;
                ('    payload, label, unitCost = fromClone(units, slot, t, wants)\n    src = "clone"\n',
                 '    if BA_FA_PVE then\n'
                 '      local inf, gnd = 0, 0\n'
                 '      for i = 1, #units do\n'
                 '        local k = (BA_ROLE ~= nil) and BA_ROLE.kindOf(safe(function() return units[i].UnitRole end), safe(function() return units[i].Name end)) or "unknown"\n'
                 '        if k == "infantry" then inf = inf + 1\n'
                 '        elseif not (BA_ROLE ~= nil and BA_ROLE.AIR_KINDS and BA_ROLE.AIR_KINDS[k]) then gnd = gnd + 1 end\n'
                 '      end\n'
                 '      if inf < math.max(2, (inf + gnd) * FA_INF_SHARE) then\n'
                 '        local p5, l5 = fromPins("ground")\n'
                 '        if p5 ~= nil and cardReady(slot, l5, t) then\n'
                 '          payload, label, src = p5, l5, "infantry"\n'
                 '          say(string.format("%s: infantry %d of %d ground units, buying the infantry card", slot, inf, inf + gnd))\n'
                 '        end\n'
                 '      end\n'
                 '    end\n'
                 '    if payload == nil and faOver then return end\n'
                 '    if payload == nil then\n'
                 '      payload, label, unitCost = fromClone(units, slot, t, wants)\n'
                 '      src = "clone"\n'
                 '    end\n'),
                # 3. a clone is never an empty carrier (kind apc / supply): copying a ZSD-89 gives a transport with no squad.
                ('      local score = (rank[kind] or 0) * 10 - n\n      if bestScore == nil or score > bestScore then\n',
                 '      local score = (rank[kind] or 0) * 10 - n\n'
                 '      if BA_FA_PVE and (kind == "apc" or kind == "supply") then score = -1e9 end\n'
                 '      if score > -1e8 and (bestScore == nil or score > bestScore) then\n')):
        assert code.count(a)==1,('BrokenArrowAI ba_purchase changed: '+a[:40]);code=code.replace(a,b)
    return nil_locals(code)
def wallet_lua(ch,budget):
    """vs AI: the AI pays for what it buys. One wallet per buying channel (the two LuaNodes may not share a Lua state, so each gets its own
    functions); the channel's share of the start points and income. Pins are priced from AI_COST (the payload's units and carriers);
    clones carry the cloned unit's own Cost; anything unpriced counts 200."""
    start,per_min,share=budget['start'],budget['income'],AI_CHANNEL_SHARE[ch]
    return f'''FA_VSAI = true
FA_WALLET_{ch} = {{ start = {start*share:.0f}, perMin = {per_min*share:.0f}, spent = 0, told = -999 }}
function FA_PAY_{ch}(label, cost)
  local w = FA_WALLET_{ch}
  local t = loopTime or 0.0
  if type(cost) ~= "number" or cost <= 0 then cost = FA_PIN_COST_{ch}[label] or 200 end
  local have = w.start + w.perMin * t / 60.0 - w.spent
  if have < cost then
    if t - w.told > 60 then w.told = t; pcall(function() API.Print(string.format("[FA AI] {ch} wallet %.0f, %s costs %.0f: saving", have, tostring(label), cost)) end) end
    return false
  end
  w.spent = w.spent + cost
  return true
end
'''
SPLIT_OWNERS=True   # read by queued_checks.py: online PvE maps give every Bravo bot its own spawn nodes
def bravo_owners(objects,players):
    """Step A of the PvE AI plan (Lateralus 12 Dec 2026: "all units are being controlled by 1 AI on the enemy team"): the Bravo player objects
    that each get their own buying channels and wave share, "Bravo Player 1" .. "Bravo Player <players>"."""
    names={o['_dname']:o['_uid'] for o in objects if o.get('_type')==13}
    owners=[f'Bravo Player {j}' for j in range(1,players+1)]
    assert all(n in names for n in owners),('Bravo player objects missing',[n for n in owners if n not in names])
    return owners

def add_purchase(nodes,objects,scene,players,cards,after=None,doctrine=None,budget=None,split=False):
    """Two buying channels per buying Bravo slot (ba_purchase.lua Buy_BPn / Buy2_BPn), wired as tools/inject_purchase.py does: start -> looped
    LuaNode, static payloads on input_1..5, output_1 -> spawn.UnitInfo, output_2 -> spawn.targetVec, out -> spawn.in (Buy_* catch their own errors; the error -> self link was refused by the game).
    split=False: one slot (Bravo Player 1) whose cards are x players (vs AI: the one AI bot). split=True (PvE, Step A of the AI plan, 12 Dec
    2026): every Bravo bot slot gets its own two channels, cards x 1 and its own unit cap, and its spawn nodes are owned by that slot's player,
    so each AI commands its own units. The Lua resolves the slot's owner from its mission storage (upstream ownerUID); a slot without a
    present Bravo player is skipped, logged once."""
    owners=bravo_owners(objects,players) if split else ['Bravo Player 1']
    mult=1 if split else players
    start=[b['id'] for b in nodes['b'] if b['nnKey']=='start'][0]
    header=pve_header(objects,players,budget,split=split)
    if doctrine:header+=f'FA_DOCTRINE = "{doctrine}"   -- Random Dead Center: the setup this match rolled\nprint("[FA PvE] doctrine: " .. FA_DOCTRINE)\n'
    code=purchase_code(scene,header)
    nid=max(b['id'] for b in nodes['b'])+500
    def node(key,props,x,y):
        nonlocal nid;nid+=1;nodes['b'].append({'v':0,'nnKey':key,'px':x,'py':y,'id':nid,'rtpt':True,'props_v2':props});return nid
    def wire(a,c,b,d):nodes['c'].append({'a':a,'b':b,'c':c,'d':d,'e':b})
    for j,oname in enumerate(owners,1):
        owner=next(o['_uid'] for o in objects if o.get('_type')==13 and o['_dname']==oname)
        oy=8000.0+(j-1)*1600.0
        player=node('node_player',[p('value',f'c{owner}')],-3400.0,oy)
        store=node('mission_storage',[p('value',f'BP{j}'),p('actOnSt','False')],-3000.0,oy);wire(store,'in',player,'out')
        for k,(enter,ids) in enumerate(((f'Buy_BP{j}',cards['ch1']),(f'Buy2_BP{j}',cards['ch2']))):
            y=oy+300.0+k*600.0
            ch=f'ch{k+1}';ccode=code
            # Osama 7 Dec 2026 "buy way more infantry": the infantry pins (channel 1 input_5, channel 2 input_3) give INF_PER_BUY squads.
            per=lambda i:INF_PER_BUY if (k,i) in ((0,4),(1,2)) else 1
            if budget:
                # vs AI: the AI has a wallet; every bought card is paid for (the burst repeats too) and waits when the wallet is short.
                costs='{ '+', '.join(f'["pin input_{i+1}"] = {pin_cost(uid,budget["scale"])*per(i)}' for i,uid in enumerate(ids))+' }'
                ccode=purchase_code(scene,header+wallet_lua(ch,budget)+f'FA_PIN_COST_{ch} = {costs}\n')
                for a,b in (('  deploy(slot, payload, drop, t, false)\n',f'  if FA_VSAI and not FA_PAY_{ch}(label, unitCost) then return end\n  deploy(slot, payload, drop, t, false)\n'),
                            ('      BUY.slot[slot].burstLeft = BUY.slot[slot].burstLeft - 1\n      deploy(slot, p, d, t, true)\n',
                             f'      if FA_VSAI and not FA_PAY_{ch}(BUY.slot[slot].lastCard, nil) then BUY.slot[slot].burstLeft = 0; return end\n'
                             '      BUY.slot[slot].burstLeft = BUY.slot[slot].burstLeft - 1\n      deploy(slot, p, d, t, true)\n')):
                    assert ccode.count(a)==1,('BrokenArrowAI ba_purchase changed: '+a[:40]);ccode=ccode.replace(a,b)
            lua=node('LuaNode',[p('EnterMethod',enter),p('Loop','True'),p('Code',ccode),p('hotreload','False')],-2600.0,y)
            wire(lua,'in',*(after or (start,'flow')))   # no error -> self link: the game refuses it (19 Dec); Buy_* pcall themselves
            for i,uid in enumerate(ids):
                data=node('getSpMultUnData',[p('val',payload({uid:per(i)},mult))],-3000.0,y+100+i*60);wire(lua,f'input_{i+1}',data,'out')
            grp=f'FAPVEBUY{k+1}'+('' if j==1 else f'P{j}')
            spawn=node('spawnMultiUnits',[p('TargetTag','',1),p('TargetSpawnPoint','',1),p('PlayerOwner','c0',1),p('UnitInfo','',1),
                                          p('UnitGroup',grp),p('CargoUnitGroup',grp+'C'),p('assign','False')],-2000.0,y)
            wire(spawn,'UnitInfo',lua,'output_1');wire(spawn,'targetVec',lua,'output_2');wire(spawn,'in',lua,'out');wire(spawn,'PlayerOwner',player,'out')
    return len(owners)

def add_ai(nodes,objects,scene,aggr=None):
    """start.flow -> LuaNode(AiTick, looped, code embedded so no file path is needed); errors are caught inside AiTick."""
    start=[b['id'] for b in nodes['b'] if b['nnKey']=='start'];assert len(start)==1,start
    nid=max(b['id'] for b in nodes['b'])+1
    nodes['b'].append({'v':0,'nnKey':'LuaNode','px':-3000.0,'py':3600.0,'id':nid,'rtpt':True,'props_v2':[
        p('EnterMethod','AiTick'),p('Loop','True'),p('Code',ai_code(scene,aggr,sides(objects))),p('hotreload','False')]})
    nodes['c'].append({'a':nid,'b':start[0],'c':'in','d':'flow','e':start[0]})
    return nid

def _unit(uid,cargos=()):
    ucat,items=UNITS[uid]
    return {'unitId':uid,'ucat':ucat,'items':[{'mod':m,'opt':option_for(uid,m)} for m,_ in items],'skin':0,
            'cargo':{'totals':0,'taken':0,'totalHL':0,'takenHL':0,'cargos':list(cargos),'supply':0}}
def payload(counts,players):
    units=[]
    for uid,n in counts.items():
        for _ in range(n*players):
            units.append(_unit(TRANSPORT[uid],[_unit(uid)]) if uid in TRANSPORT else _unit(uid))
    return json.dumps({'Units':units,'TotalUnitsCount':len(units)},separators=(',',':')).replace('"','¨')

def p(k,v,t=3):return {'k':k,'v':v,'t':t}

# Doctrine (Osama 13:2x PST: "make sure the AI are pre programmed with a smart strategy", "It should play like a PVP game and get players ready
# for pvp"). Each wave is split by role into its own group, the way a player uses combined arms:
# - recon (ucat 0): takes the nearest open zone first and stays there as a forward screen;
# - infantry (ucat 1, and recon infantry): takes a zone and holds it for HOLD_SECONDS, then takes the next;
# - armour (ucat 2): overwatch: every 20 s it attack-moves to its infantry; with no infantry left it spearheads zone to zone itself;
# - air defence (ucat 3): escorts the armour every 15 s (the infantry when no armour is left).
# Scripted, not adaptive: no retreat, no artillery fire missions, no aircraft yet.
HOLD_SECONDS=120
INF_RECON={1201}   # Recon Patrol: infantry that scouts, moves with the infantry group
def role(uid):
    ucat=UNITS[uid][0]
    return 'I' if ucat==1 or uid in INF_RECON else {0:'R',2:'A',3:'S',5:'A',6:'A'}[ucat]   # helicopters in the opener (22:5x) go with the armour

def add_waves(nodes,objects,players,after,waves,orders=True,split=False):
    """after = (node id, out port) that fires when the deployment pause ends.
    split=True (PvE online flavor, Step A of the AI plan, 12 Dec 2026): each wave group is spawned once per Bravo bot slot, x 1 each, owned by
    that slot's player, instead of x players for Bravo Player 1. Same units in total; each AI commands its share."""
    bravo=next(o['_uid'] for o in objects if o.get('_type')==3 and o['_dname']=='Bravo team')
    owners=[next(o['_uid'] for o in objects if o.get('_type')==13 and o['_dname']==n) for n in (bravo_owners(objects,players) if split else ['Bravo Player 1'])]
    mult=1 if split else players
    spawns=[o for o in objects if o.get('_type')==10 and o['team']['id']==bravo and 5 not in o.get('spawnType2',[])]
    assert spawns,'no Bravo ground spawn'
    uid=C.new_uid(objects);tags=[]
    for i,s in enumerate(spawns):
        objects.append({'info':'','noArrow':False,'color':0,'pos':copy.deepcopy(s['pos']),'rotate':copy.deepcopy(s['rotate']),
                        'scale':{'X':1.0,'Y':1.0,'Z':1.0,'SqrMagnitude':3.0},'v':1,'_uid':uid+i,'_type':6,'_dname':f'PVE spawn {i+1}'})
        tags.append(uid+i)
    nid=max(b['id'] for b in nodes['b'])+1000
    def node(key,props,x,y):
        nonlocal nid;nid+=1;nodes['b'].append({'v':0,'nnKey':key,'px':x,'py':y,'id':nid,'rtpt':True,'props_v2':props});return nid
    def wire(a,c,b,d):nodes['c'].append({'a':a,'b':b,'c':c,'d':d,'e':b})
    def delay(sec,x,y,real=False):return node('delay',[p('Time',str(sec),1),p('igGmSp','True' if real else 'False',1)],x,y)
    def capture(group,x,y):
        return node('captureObj',[p('tgz2','c-2',1),p('AggressiveRadius2','600:0:0',1),p('forUnit2','c0'),p('forGroup2',group),p('pathf','Fast'),
                                  p('moveAttack','True'),p('lt','60'),p('bl','True')],x,y)
    def follow(group,leader,radius,x,y):
        """getObjPos(leader centre) -> moveComplex(group, attack-move). Returns (position node, move node)."""
        pos=node('getObjPos',[p('forGroup',leader),p('center','True')]+[p(k,'c0') for k in ('targetUnitLink','targetTriggerLink','targetTagLink',
                 'targetZoneLink','targetWayLink','targetSPLink')],x,y)
        mv=node('moveComplex',[p('tt2','c0',1),p('AggressiveRadius2',f'{radius}:0:0',1),p('forUnit2','c0'),p('forGroup2',group),p('pathf','Fast'),
                p('moveAttack','True'),p('speedLimit','True'),p('tranBeh','LoadInTransport'),p('duringRide','UnloadWhenEngaged'),p('atDest','Nothing'),
                p('ErrorRadius','80'),p('lt','-1'),p('bl','True')],x+400,y)
        wire(mv,'targetVec3',pos,'outPos');wire(mv,'in2',pos,'outFound')
        return pos,mv
    owner_nodes=[node('node_player',[p('value',f'c{o}')],-3000.0,4000.0-j*150.0) for j,o in enumerate(owners)]
    prev,prev_port,t=after[0],after[1],0
    for i,(minute,counts) in enumerate(waves):
        y=4300.0+i*1200.0;g=f'FAPVE{i+1}'
        real=minute==0   # a minute-0 wave runs in real time, so it also spawns while the deployment pause holds game time
        wait=delay((minute-t)*60,-3000.0,y,real);t=minute;wire(wait,'in2',prev,prev_port)
        go=delay(1,-2700.0,y,real);wire(go,'in2',wait,'out2')
        roles={}
        for u,n in counts.items():roles.setdefault(role(u),{})[u]=n
        tag=node('getTag',[p('val',f'c{tags[i%len(tags)]}')],-2400.0,y-150)
        settled={}
        for k,(r,c) in enumerate(sorted(roles.items())):
            yy=y+k*250.0
            data=node('getSpMultUnData',[p('val',payload(c,mult))],-2400.0,yy+100)
            settled[r]=delay(3,-1600.0,yy)
            for player in owner_nodes:
                spawn=node('spawnMultiUnits',[p('TargetTag','c0',1),p('TargetSpawnPoint','c0',1),p('PlayerOwner','c0',1),p('UnitInfo','',1),
                                              p('UnitGroup',g+r),p('CargoUnitGroup',g+r+'C'),p('assign','False')],-2000.0,yy)
                wire(spawn,'in',go,'out2');wire(spawn,'UnitInfo',data,'out');wire(spawn,'TargetTag',tag,'out');wire(spawn,'PlayerOwner',player,'out')
            wire(settled[r],'in2',spawn,'out')   # the scripted orders wait for the last owner's spawn
        x=-1200.0
        if not orders:prev,prev_port=wait,'out2';continue   # the Lua AI gives the orders
        if 'R' in settled:   # recon: one zone, then stay as a screen
            cap=capture(g+'R',x,y);wire(cap,'in2',settled['R'],'out2')
            retry=delay(30,x+400,y);wire(retry,'in2',cap,'outFailed');wire(cap,'in2',retry,'out2')
        if 'I' in settled:   # infantry: take a zone, hold it, take the next
            cap=capture(g+'I',x,y+250);wire(cap,'in2',settled['I'],'out2')
            hold=delay(HOLD_SECONDS,x+400,y+250);wire(hold,'in2',cap,'out2');wire(cap,'in2',hold,'out2')
            retry=delay(30,x+400,y+350);wire(retry,'in2',cap,'outFailed');wire(cap,'in2',retry,'out2')
        if 'A' in settled:   # armour: overwatch on its infantry, else spearhead
            tick=delay(20,x,y+500);wire(tick,'in2',settled['A'],'out2')
            if 'I' in settled:
                pos,mv=follow(g+'A',g+'I',500,x+400,y+500)
                wire(pos,'in',tick,'out2');wire(tick,'in2',mv,'out2');wire(tick,'in2',mv,'outFailed')
                lead=capture(g+'A',x+1200,y+500);wire(lead,'in2',pos,'outMiss')
            else:
                lead=capture(g+'A',x+400,y+500);wire(lead,'in2',tick,'out2')
            wire(tick,'in2',lead,'out2');wire(tick,'in2',lead,'outFailed')
        if 'S' in settled:   # air defence: escort the armour, else the infantry
            leader=g+'A' if 'A' in settled else g+'I' if 'I' in settled else None
            tick=delay(15,x,y+750);wire(tick,'in2',settled['S'],'out2')
            if leader:
                pos,mv=follow(g+'S',leader,300,x+400,y+750)
                wire(pos,'in',tick,'out2');wire(tick,'in2',mv,'out2');wire(tick,'in2',mv,'outFailed');wire(tick,'in2',pos,'outMiss')
            else:
                lead=capture(g+'S',x+400,y+750);wire(lead,'in2',tick,'out2');wire(tick,'in2',lead,'out2');wire(tick,'in2',lead,'outFailed')
        prev,prev_port=wait,'out2'
    # The last wave again every REPEAT_MINUTES (scripted mode only; the Lua AI buys its own reinforcements).
    if orders:
        loop=delay(REPEAT_MINUTES*60,-3000.0,4300.0+len(waves)*1200.0)
        wire(loop,'in2',go,'out2');wire(go,'in2',loop,'out2')
    return len(waves),len(tags)

def configure_slots(objects,meta,players):
    """Online lobby, as in the Workshop scenario "TEST YOUR DECK" (Osama 19 Nov 2026 19:26 PST: "Test your deck scenario is what we should
    copy"): Alpha's first `players` slots are open for humans; Bravo's first `players` slots are AI bot slots (meta bot=True, botId = the
    player object's _uid, player object isBot=True); all other slots locked. Until 0.9.2-dev.1 Bravo had no bot, and online the units bought
    for the empty Bravo slot went to an empty Alpha slot and stood idle (dev.41 player logs)."""
    uid={o['_dname']:o['_uid'] for o in objects if o.get('_type')==13}
    for t in meta['teams']:
        for i,s in enumerate(t['slots']):
            s.pop('botId',None)
            human=t['teamName']=='Alpha team' and i<players
            bot=t['teamName']=='Bravo team' and i<players
            s['bot']=bot;s['lock']=not(human or bot)
            if bot:s['botId']=uid[s['playerName']]
    slots={s['playerName']:s for t in meta['teams'] for s in t['slots']}
    for o in objects:
        if o.get('_type')==13 and o['_dname'] in slots:
            s=slots[o['_dname']];o['isBot']=s['bot'];o['lock']=s['lock']
    humans=[n for n,s in slots.items() if not s['lock'] and not s['bot']];bots=[n for n,s in slots.items() if s['bot']]
    assert len(humans)==players and len(bots)==players and 'Bravo Player 1' in bots,(humans,bots)
    assert all(n.startswith('Alpha') for n in humans) and all(n.startswith('Bravo') for n in bots),(humans,bots)

def add_roll(nodes,entry,n):
    """randomn2 (0..2n, rounded) -> one compare3 Equal per value; value v starts doctrine v % n. Values 0..2n with both rounding and
    truncation give every doctrine the same chance (rounding: the two end values have half weight and both map to doctrine 0).
    Returns one entry node per doctrine (a real-time 0.1 s delay, so it also runs in the deployment pause); its out2 starts that doctrine."""
    nid=max(b['id'] for b in nodes['b'])+3000
    def node(key,props,x,y):
        nonlocal nid;nid+=1;nodes['b'].append({'v':0,'nnKey':key,'px':x,'py':y,'id':nid,'rtpt':True,'props_v2':props});return nid
    def wire(a,c,b,d):nodes['c'].append({'a':a,'b':b,'c':c,'d':d,'e':b})
    roll=node('randomn2',[p('MinValue','0',1),p('MaxValue',str(2*n),1),p('Round','True')],-4200.0,2000.0);wire(roll,'in2',*entry)
    starts=[node('delay',[p('Time','0.1',1),p('igGmSp','True',1)],-3600.0,2000.0+k*300.0) for k in range(n)]
    for v in range(2*n+1):
        cmp=node('compare3',[p('a',str(v),1),p('Signal_B','0',1),p('CompareAB','Equal')],-3900.0,2000.0+v*150.0)
        wire(cmp,'in2',roll,'out2');wire(cmp,'Signal_B',roll,'Random');wire(starts[v%n],'in2',cmp,'true2')
    return starts

def build_random(game,out,settings):
    """Random Dead Center: the 1P (1v1 layout) and 2P (2v2 layout) maps, online and Skirmish, built like the fixed PvE maps but with every
    doctrine's opening and purchase nodes behind add_roll."""
    for players,mod,base_name in RANDOM:
        name,skirmish=random_names(players)
        W=settings['MapZoneWeights'];assert W.get(name)==W[base_name] and W.get(skirmish)==W[mod.SKIRMISH_NAME],(name,'zone weights must equal those of',base_name)
        with tempfile.TemporaryDirectory() as tmp:
            mod.build(game,Path(tmp))
            base={k:C.read_bascr(Path(tmp)/nm,nm) for k,nm in ((2,base_name),(3,mod.SKIRMISH_NAME))}
        desc=(f'Freedom Arrow PvE, Random: {players} player{"s" if players>1 else ""} on Alpha against AI bots on Bravo. Every match rolls one of '
              f'{len(DOCTRINES)} enemy forces (China, USA or Russia). '+base[2][0]['desc'])
        for flavor,kind in ((name,2),(skirmish,3)):
            h,n,o,m=copy.deepcopy(base[kind])
            st=[b['id'] for b in n['b'] if b['nnKey']=='start'];assert len(st)==1
            starts=add_roll(n,(st[0],'flow'),len(DOCTRINES))
            for k,title in enumerate(DOCTRINES):
                add_waves(n,o,players,(starts[k],'out2'),opening(WAVES[title],AI_CARDS[title]),orders=False,split=kind==2)
                add_purchase(n,o,h['map'],players,AI_CARDS[title],after=(starts[k],'out2'),doctrine=title,split=True)
            add_ai(n,o,h['map'])
            if kind==2:configure_slots(o,m,players)
            C.check_spawns(flavor,h,o)
            C.check_limit(flavor,desc)
            C.stamp(h,m,flavor,str(uuid.uuid5(uuid.NAMESPACE_URL,flavor)),desc,'Freedom Arrow',kind,kind==2)
            C.write(out,flavor,h,o,n,m)
            print(f'{flavor}: {len(DOCTRINES)} doctrines rolled at start, {players} human slot(s)')

# Unit point costs (0.9.11-dev.6 Units.Cost, refreshed 3 Dec 2026) for the vs AI wallet. A card's pin costs its unit (plus its carrier) x the map
# size, the units the pin spawns. Drift after a price change only shifts the AI's spending a little; refresh with the batch when prices move.
AI_COST={4:140,8:110,9:110,10:90,14:70,20:110,21:40,22:30,25:70,27:110,29:40,30:60,31:150,33:30,34:140,35:25,37:80,41:25,46:135,50:80,53:160,54:220,
 57:40,60:60,61:60,62:105,63:65,65:90,66:95,70:90,72:75,82:30,86:110,92:160,94:110,99:25,108:50,109:35,110:55,111:65,114:60,116:60,117:60,
 123:55,126:65,132:50,133:65,134:40,141:20,142:20,144:80,150:95,151:70,152:20,157:140,158:85,168:175,169:165,180:35,182:60,183:65,184:35,
 207:90,209:50,211:130,212:25,213:100,214:30,215:40,217:45,233:175,236:125,238:205,239:135,240:140,243:220,244:205,245:160,247:130,249:35,
 253:30,254:45,256:85,270:115,271:135,277:50,280:200,283:145,285:115,286:170,287:160,288:60,291:185,292:175,293:200,300:100,306:150,307:75,
 310:150,312:135,317:200,319:140,350:55,351:75,365:25,372:90,392:40,398:50,401:55,407:70,408:110,416:110,449:70,452:110,453:80,459:55,701:70,
 703:235,714:90,716:170,722:95,789:95,904:265,909:120,913:120,915:250,916:155,917:155,920:170,924:140,943:135,948:165,968:275,975:130,
 1033:75,1039:130,1041:80,1051:90,1052:130,1061:65,1080:110,1083:200,1092:120,1103:115,1136:80,1137:90,1139:40,1143:80,1146:60,1163:45,
 1166:35,1172:45,1175:35,1191:70,1192:60,1198:80,1199:60,1201:50,1205:50,1226:115,1230:35,1242:130,1245:95,1248:40,1268:135,1272:95,1296:75,
 1403:30,1407:50,1411:100,1413:35,1439:80,1443:25,6005:75,6007:45,6011:35,6023:120}
def pin_cost(uid,scale):
    return (AI_COST.get(uid,200)+(AI_COST.get(TRANSPORT[uid],30) if uid in TRANSPORT else 0))*scale

def build_vsai(game,out,settings):
    """vs AI maps: online flavor only, 1 human slot on Alpha, 1 AI bot (Bravo Player 1) owning every enemy unit, wallet and cap baked in."""
    W=settings['MapZoneWeights']
    for _,mod,base_name,title,enemy in BASES:
        size=map_size(base_name)
        with tempfile.TemporaryDirectory() as tmp:
            mod.build(game,Path(tmp))
            base=C.read_bascr(Path(tmp)/base_name,base_name)
            sk=C.read_bascr(Path(tmp)/mod.SKIRMISH_NAME,mod.SKIRMISH_NAME)
        for diff,mult in DIFFICULTIES:
            # local flavor: the base Skirmish map with the opening force, the Lua AI and the paying purchase channels (no slot change: bots)
            lflavor=vsai_local_names(title,diff);budget=vsai_budget(base_name,mult)
            assert W.get(lflavor)==W[mod.SKIRMISH_NAME],(lflavor,'zone weights must equal those of',mod.SKIRMISH_NAME)
            ldesc=(f'Freedom Arrow vs AI, local ({diff}): one AI commander playing {title.split(" vs ")[1]} ({enemy}): {budget["start"]} starting '
                   f'points and {budget["income"]} per minute, at most {budget["cap"]} units, infantry always mounted. '+sk[0]['desc'])
            h,n,o,m=copy.deepcopy(sk)
            st=[b['id'] for b in n['b'] if b['nnKey']=='start'];assert len(st)==1
            add_waves(n,o,size,(st[0],'flow'),opening(WAVES[title],AI_CARDS[title]),orders=False)
            add_ai(n,o,h['map'],AGGRESSION[diff]);add_purchase(n,o,h['map'],size,AI_CARDS[title],budget=budget)
            C.check_spawns(lflavor,h,o);C.check_limit(lflavor,ldesc)
            C.stamp(h,m,lflavor,str(uuid.uuid5(uuid.NAMESPACE_URL,lflavor)),ldesc,'Freedom Arrow',3,False)
            C.write(out,lflavor,h,o,n,m)
            print(f'{lflavor}: local, wallet {budget["start"]} + {budget["income"]}/min, cap {budget["cap"]}')
            flavor=vsai_names(title,diff);budget=vsai_budget(base_name,mult)
            assert W.get(flavor)==W[base_name],(flavor,'zone weights must equal those of',base_name)
            desc=(f'Freedom Arrow vs AI ({diff}): you against one AI commander playing {title.split(" vs ")[1]} ({enemy}). It buys like a player: '
                  f'{budget["start"]} starting points and {budget["income"]} per minute ({size}v{size} map x{mult:g}), at most {budget["cap"]} units, '
                  'infantry always mounted. '+base[0]['desc'])
            h,n,o,m=copy.deepcopy(base)
            st=[b['id'] for b in n['b'] if b['nnKey']=='start'];assert len(st)==1
            # opening force sized for the map (as `players` = team size), bought for the one AI player
            add_waves(n,o,size,(st[0],'flow'),opening(WAVES[title],AI_CARDS[title]),orders=False)
            add_ai(n,o,h['map'],AGGRESSION[diff]);add_purchase(n,o,h['map'],size,AI_CARDS[title],budget=budget)
            configure_slots(o,m,1)
            C.check_spawns(flavor,h,o)
            C.check_limit(flavor,desc)
            C.stamp(h,m,flavor,str(uuid.uuid5(uuid.NAMESPACE_URL,flavor)),desc,'Freedom Arrow',2,True)
            C.write(out,flavor,h,o,n,m)
            print(f'{flavor}: 1 human slot vs 1 AI bot, wallet {budget["start"]} + {budget["income"]}/min, cap {budget["cap"]}')

def build(game,out):
    settings=C.settings();ai=(AI_SRC/'ai'/'ba_brain.lua').exists()
    print('PvE commander:','BrokenArrowAI Lua' if ai else f'scripted orders ({AI_SRC} not found)')
    for players,mod,base_name,title,enemy in BASES:
        name,skirmish=names(players,title)
        W=settings['MapZoneWeights'];assert W.get(name)==W[base_name] and W.get(skirmish)==W[mod.SKIRMISH_NAME],(name,'zone weights must equal those of',base_name)
        with tempfile.TemporaryDirectory() as tmp:
            mod.build(game,Path(tmp))
            base={k:C.read_bascr(Path(tmp)/nm,nm) for k,nm in ((2,base_name),(3,mod.SKIRMISH_NAME))}
        desc=(f'Freedom Arrow PvE: {players} player{"s" if players>1 else ""} on Alpha against {title.split(" vs ")[1]} ({enemy}; AI bots on Bravo). '
              +base[2][0]['desc'])
        for flavor,kind in ((name,2),(skirmish,3)):
            h,n,o,m=copy.deepcopy(base[kind])
            if kind==3:
                start=[b['id'] for b in n['b'] if b['nnKey']=='start'];assert len(start)==1
                waves=add_waves(n,o,players,(start[0],'flow'),opening(WAVES[title],AI_CARDS[title]) if ai else WAVES[title],orders=not ai)
                if ai:add_ai(n,o,h['map']);add_purchase(n,o,h['map'],players,AI_CARDS[title],split=True)   # the base Skirmish flavor: bots, no deployment pause
            else:
                # Waves start when the deployment pause ends: the delay that unpauses the game.
                off=[b['id'] for b in n['b'] if b['nnKey']=='pauseGame' and any(q['k']=='val' and q['v']=='False' for q in b['props_v2'])];assert len(off)==1,off
                wait=[c['b'] for c in n['c'] if c['a']==off[0] and c['d']=='out2'];assert len(wait)==1,wait
                st=[b['id'] for b in n['b'] if b['nnKey']=='start'];assert len(st)==1
                # Step A (12 Dec 2026): online the Bravo slots are bots (configure_slots), so waves and purchases are split between them. The
                # Skirmish flavor above keeps its waves on Bravo Player 1 (its lobby may leave Bravo slots empty) and splits only the purchases,
                # whose Lua skips a slot without a Bravo player.
                waves=add_waves(n,o,players,(st[0],'flow') if ai else (wait[0],'out2'),opening(WAVES[title],AI_CARDS[title]) if ai else WAVES[title],orders=not ai,split=True)
                if ai:add_ai(n,o,h['map']);add_purchase(n,o,h['map'],players,AI_CARDS[title],split=True)
                configure_slots(o,m,players)
            C.check_spawns(flavor,h,o)
            C.check_limit(flavor,desc)
            C.stamp(h,m,flavor,str(uuid.uuid5(uuid.NAMESPACE_URL,flavor)),desc,'Freedom Arrow',kind,kind==2)
            C.write(out,flavor,h,o,n,m)
            print(f'{flavor}: {waves[0]} waves from {waves[1]} Bravo spawns, {players} human slot(s)')
    if ai:build_random(game,out,settings);build_vsai(game,out,settings)
