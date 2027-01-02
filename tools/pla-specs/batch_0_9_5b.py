"""Freedom Arrow 0.9.4-dev.1 batch data over exact 0.9.3 (build 242). Opened by BA Codex thread 1567745029781454889 (Osama, Spetsnaz Alpha stand-off RPG-30).
Batch only: build when Osama or Lateralus say the batch is ready. Other threads: add your sections before the check-mode exit, keep the checks.
"""
import argparse,hashlib,json,sys,zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];REL=ROOT/'mod';SRC=REL/'source';sys.path[:0]=[str(ROOT),str(REL),str(Path(__file__).parent),str(Path(__file__).parent/'lateralus')]
from pipeline.tables import FIELD_TO_FILE
from pla_graph import Graph
V='1.0.1-rc.1';PREV='0.9.3'
# 0.9.3 (build 242, the playtest released 20 Nov 2026) was built in out/local-093r242.
BASE=json.loads((REL/f'out/receipts/FreedomArrow-{PREV}.json').read_text())['complete']['sha256']   # the one record of builds (repo cleanup step 1)
p=argparse.ArgumentParser(description=__doc__);p.add_argument('--vanilla',type=Path,required=True);p.add_argument('--vanilla-old',type=Path,help='BA 1.2.2.1 vanilla tables: rebase our patches onto --vanilla (port_27034064.py)');p.add_argument('--check',action='store_true',help='run the checks, write nothing');a=p.parse_args()
base=REL/f'out/local-093r242/FreedomArrow-{PREV}-complete.bamod'
with base.open('rb') as f:assert hashlib.file_digest(f,'sha256').hexdigest()==BASE
z=zipfile.ZipFile(base);t={};patches={};native={}
rec={}
for tab,fn in FIELD_TO_FILE.items():patches[tab]=json.loads(z.read('UserData/FreedomArrow/constants/'+fn))
# BA build 27034064 (1 Dec 2026): rebase the 0.9.3 patches from the 1.2.2.1 tables onto the new vanilla (stale copies dropped, id clashes moved).
import port_27034064;PORT_MOVED=port_27034064.rebase(patches,a.vanilla_old,a.vanilla,rec) if a.vanilla_old else {}
for tab,fn in FIELD_TO_FILE.items():
    t[tab]={r['Id']:r for r in json.loads((a.vanilla/(tab+'.json')).read_text())};native[tab]=set(t[tab])
    for k,v in patches[tab].items():
        if v is None:t[tab].pop(int(k),None)
        else:t[tab].setdefault(int(k),{'Id':int(k)}).update(v)
g=Graph(t,patches,native);U=t['Units'];checks=0;import model_line_check;model_line_check.watch(g,rec)
def ok(c,l):
    global checks
    assert c,l;checks+=1
O=t['OptionsJson'];SM=t['SquadMembersJson'];WA=t['WeaponAmmunitionsJson'];W=t['WeaponsJson']
# Apply before PLA and ROC copy the vanilla rows.
import balance_150
balance_150.apply(t,g,ok,rec)
# ---------- 1. Spetsnaz Alpha, stand-off loadout: 6 RPG-30 (Osama 20 Nov 2026 13:2x PST, thread 1567745029781454889: "Next patch, we need to give 6 rpg
# -30 to spets alpha stand off loadout"). The stand-off option (1511, Custom_Option_Standoff) swaps in unit 354. Disposable launchers are one round per
# carrier (SquadMembers.SpecialWeaponId x WeaponAmmunitions.Quantity 1, the vanilla pattern), so 6 RPG-30 = 6 carriers: the 4 existing (583, 584, 592,
# 593) plus riflemen 587 and 589 (AK-107, no special weapon). Squad size (14), primaries, cost and the close-quarters loadout (unit 131) stay as they are.
_RPG30=169;_NEW=(587,589)
ok(O[1511]['UIName']=='Custom_Option_Standoff' and O[1511]['ReplaceUnitId']==354 and U[354]['HUDName'].strip()=='Spetsnaz Alpha','stand-off option -> unit 354')
ok(W[_RPG30]['HUDName']=='RPG-30' and W[_RPG30]['Type']==63,'weapon 169 is the disposable RPG-30')
_carr=lambda:sorted(m['Id'] for m in SM.values() if m.get('UnitId')==354 and m.get('SpecialWeaponId')==_RPG30)
ok(_carr()==[583,584,592,593],('RPG-30 carriers before',_carr()))
_wa=[r for r in WA.values() if r.get('UnitId')==354 and r.get('WeaponId')==_RPG30]
ok(len(_wa)==1 and _wa[0]['Quantity']==1,('RPG-30 ammo row',_wa))
_men=sum(1 for m in SM.values() if m.get('UnitId')==354);ok(_men==14,('squad size',_men))
for mid in _NEW:
    ok(SM[mid]['UnitId']==354 and SM[mid]['PrimaryWeaponId']==911 and not SM[mid].get('SpecialWeaponId'),(mid,'AK-107 rifleman without a special weapon'))
    g.put('SquadMembersJson',mid,{'SpecialWeaponId':_RPG30})
ok(_carr()==[583,584,587,589,592,593] and sum(1 for m in SM.values() if m.get('UnitId')==354)==_men,('6 RPG-30 carriers, squad size unchanged',_carr()))
rec['spetsnaz_alpha_standoff_rpg30']={'unit':354,'option':1511,'carriers':[4,6],'new_carriers':list(_NEW),'rounds_per_carrier':1,'cost_unchanged':O[1511].get('Cost')}
# ---------- 2. Tank guns and autocannons hurt infantry less: anti-infantry rounds x0.55 (Osama 20 Nov 2026 14:1x PST, thread 1567745029781454889: "I liked
# how Tanks and IFV damage was before we removed the cover ... Maybe we should just do a % damage reduction for IFVs and etc across the board to match
# that?", "no no hook I'm just saying we go across the db and change all the values", "like tank cannon and autocannons"). Before 0.9.0-dev.44 calm infantry
# in the open took 0.36 + 0.02 x soldiers of a hit (8 men: 52 %; tank HE with IgnoreCover 0.25: about 64 %); 0.55 sits between. Scope: rounds of main guns
# (Weapons.Type 110) and autocannons (114) on deck ground vehicles (Units.Type 4, not artillery/MLRS/mortar/loitering roles 130-133) that can target infantry
# (TargetType bit 2) with PenetrationAtMinRange < 150, i.e. HE/frag/MP; AP, APFSDS and HEAT keep their damage, and so do rounds that can target planes (AA autocannons:
# ZU-23, 57 mm Derivatsiya, JRVG-1 76 mm). Damage is one value for every target, so these
# rounds also do 45 % less to light vehicles and (autocannons) helicopters: accepted by Osama. A round also fired by anything else (infantry, helicopters,
# planes, MG/AGL/AA weapons, artillery) gets a vehicle copy so the other users keep their damage.
# PARKED, not in the batch (Osama 20 Nov 2026 17:24 PST: "we are not pushing the tank and autocannon HE nerfs right? that's just a proposal?").
# Set _HE_NERF=True only when Osama or Lateralus approve it for a build.
# Superseded 21 Nov 2026 19:51 PST by section 22 (cover_damage_094.py, x0.8 with Ignore Cover 0): leave _HE_NERF False.
_HE_NERF=False
A=t['AmmunitionsJson']
if _HE_NERF:
    _F=0.55;_WT={110,114};_ART={130,131,132,133}
    _deck={r['UnitId'] for r in t['SpecializationAvailabilitiesJson'].values()}|{t['SpecializationAvailabilitiesJson'][r['SpecializationAvailabilityId']]['UnitId'] for r in t['TransportAvailabilitiesJson'].values() if r.get('SpecializationAvailabilityId') in t['SpecializationAvailabilitiesJson']}
    _veh=lambda u:u is not None and u.get('Type')==4 and u.get('Role') not in _ART
    _q=lambda wa:_veh(U.get(wa.get('UnitId'))) and W.get(wa.get('WeaponId'),{}).get('Type') in _WT
    _sel=lambda a:a is not None and (a.get('TargetType') or 0)&2 and not (a.get('TargetType') or 0)&16 and (a.get('PenetrationAtMinRange') or 0)<150   # plane-capable (AA gun) rounds keep their damage
    _rows=[wa for wa in WA.values() if wa.get('UnitId') in _deck and _q(wa) and _sel(A.get(wa.get('AmmunitionId')))]
    _ids=sorted({wa['AmmunitionId'] for wa in _rows})
    _users={}
    for wa in WA.values():_users.setdefault(wa.get('AmmunitionId'),[]).append(wa)
    _before={i:A[i].get('Damage') for i in _ids};_copies={};_inplace=[]
    for i in _ids:
        other=[wa for wa in _users[i] if not _q(wa)]
        nd=round((A[i].get('Damage') or 0)*_F,3)
        if other:
            c=g.add('AmmunitionsJson',A[i],{'Name':(A[i].get('Name') or '')+' FA vehicle','Damage':nd});_copies[i]=c
            for wa in _users[i]:
                if _q(wa):g.put('WeaponAmmunitionsJson',wa['Id'],{'AmmunitionId':c})
        else:
            g.put('AmmunitionsJson',i,{'Damage':nd});_inplace.append(i)
    ok((len(_ids),len(_rows),len(_copies))==(47,84,0),('scope: 47 rounds on 84 vehicle weapon rows, no copies',len(_ids),len(_rows),len(_copies)))
    ok(all(abs((A[_copies.get(i,i)].get('Damage') or 0)-round((_before[i] or 0)*_F,3))<1e-9 for i in _ids),'every selected round x0.55')
    ok(all(A[i].get('Damage')==_before[i] for i in _copies),'shared originals keep their damage for the other users')
    ok(all(A[wa['AmmunitionId']].get('Damage')==_before.get(wa['AmmunitionId'],A[wa['AmmunitionId']].get('Damage')) for wa in WA.values() if not _q(wa)),'no non-vehicle weapon row changed')
    ok(all((A[_copies.get(i,i)].get('PenetrationAtMinRange') or 0)<150 and not (A[_copies.get(i,i)].get('TargetType') or 0)&16 for i in _ids),'no AP/HEAT or AA round touched')
    ok(not any(_q(wa) and wa['AmmunitionId'] in _copies for wa in WA.values()),'vehicle rows now point at the copies')
    rec['vehicle_anti_infantry_x055']={'factor':_F,'rounds':len(_ids),'in_place':len(_inplace),'vehicle_copies':{str(k):v for k,v in _copies.items()},'weapon_rows':len(_rows),
      'examples':{A[i]['HUDName']:[_before[i],A[_copies.get(i,i)]['Damage']] for i in _ids[:12]}}
# ---------- 3. China special forces and line infantry armour (Osama 20 Nov 2026 15:xx PST, thread 1567745029781454889: "PLAAF Snipers have SF cqc kit,
# they need 8 armor and only 1 smoke like other sniper teams. Godswords, BloodWolvse, Falcons, Sea dragons 8 armor 1 smoke. Troopers and light riflement and
# moto riflemen need 8 armor."). ArmorValue 10 -> 8 (SF) and 6 -> 8 (spec 21 line infantry: Moto. Riflemen, Light Riflemen, AA and AT Troopers); HP stays.
# Own armour rows change in place. Godswords use vanilla row 283 (Elite 12Men, shared with units 113 and 150), so they link the existing vanilla row 314
# (Shock 12Men: the same row with ArmorValue 8). Snipers and Godswords use ability 81 (Sprint30 Smoke x4); they link the existing row 103 (Sprint30 Smoke:
# the same row with 1 smoke). Blood Wolves, Falcons and Sea Dragons already have 1 smoke.
AR=t['ArmorsJson'];UA=t['UnitArmorsJson'];AB=t['AbilitiesJson'];UAB=t['UnitAbilitiesJson']
_arm=lambda u:[r for r in UA.values() if r.get('UnitId')==u]
_abl=lambda u:[r for r in UAB.values() if r.get('UnitId')==u]
_same=lambda x,y,skip:all(x.get(k)==y.get(k) for k in set(x)|set(y) if k not in skip)
_OWN={1144:(2012047,10),1183:(2013150,10),1185:(2013216,10),1191:(2013404,10),1196:(2013556,6),1205:(2013818,6),1197:(2013583,6),1198:(2013610,6)}
_names={1144:'Snipers',1181:'Godswords',1183:'Blood Wolves',1185:'Falcons',1191:'Sea Dragons',1196:'Moto. Riflemen',1205:'Light Riflemen',1197:'AA Troopers',1198:'AT Troopers'}
for u,n in _names.items():ok(U[u]['HUDName'].startswith(n) and U[u].get('CountryId')==4 and len(_arm(u))==1,(u,n,'China infantry with one armour row'))
_hp={u:AR[_arm(u)[0]['ArmorId']].get('MaxHealthPoints') for u in _names}
for u,(aid,av) in _OWN.items():
    ok(_arm(u)[0]['ArmorId']==aid and AR[aid].get('ArmorValue')==av and sum(1 for r in UA.values() if r.get('ArmorId')==aid)==1,(u,'own armour row',aid,av))
    g.put('ArmorsJson',aid,{'ArmorValue':8})
ok(_arm(1181)[0]['ArmorId']==283 and _same(AR[283],AR[314],{'Id','Name','ArmorValue','IsDefault'}) and AR[314].get('ArmorValue')==8,'Godswords: row 314 = row 283 with ArmorValue 8')
g.put('UnitArmorsJson',_arm(1181)[0]['Id'],{'ArmorId':314})
ok(_same(AB[81],AB[103],{'Id','Name','SmokeAmmunitionQuantity'}) and (AB[81]['SmokeAmmunitionQuantity'],AB[103]['SmokeAmmunitionQuantity'])==(4,1),'ability 103 = ability 81 with 1 smoke')
for u in (1144,1181):
    r=[x for x in _abl(u) if x.get('AbilityId')==81];ok(len(r)==1,(u,'one Sprint30 Smoke x4 row'));g.put('UnitAbilitiesJson',r[0]['Id'],{'AbilityId':103})
ok(all(AR[_arm(u)[0]['ArmorId']].get('ArmorValue')==8 for u in _names),'all nine units ArmorValue 8')
ok(all(AR[_arm(u)[0]['ArmorId']].get('MaxHealthPoints')==_hp[u] for u in _names),'health points unchanged')
_smk=lambda u:sum(AB[x['AbilityId']].get('SmokeAmmunitionQuantity') or 0 for x in _abl(u))
ok(all(_smk(u)==1 for u in (1144,1181,1183,1185,1191)),'SF and Snipers: 1 smoke')
ok(AR[283].get('ArmorValue')==10 and sorted(r['UnitId'] for r in UA.values() if r.get('ArmorId')==283)==[113,150],'vanilla row 283 unchanged for units 113 and 150')
rec['china_infantry_armor_8']={'units':{str(u):_names[u] for u in _names},'armor_value':8,'godswords_armor_row':[283,314],'smoke_1_ability_row':[81,103],'linked_ability_units':[1144,1181]}
# ---------- 4. Infantry AT launchers aim their anti-tank round in 0.2 s (Osama 20 Nov 2026 16:3x PST, thread 1567745029781454889: "all AT launchers not atgms
# should get 0.2 second aim time only on their AT munition"; list approved 16:49 "Yes add it to the next build"). Launchers = Weapons.Type 62 (reloadable) and 63
# (disposable) carried by deck infantry; AT munition = TargetType 45 (vehicles only, no infantry bit), all HEAT/tandem. Ammunitions.AimTimeMin/MaxOverride 0 -> 0.2
# (the per-round fields vanilla uses for gun-launched ATGMs and direct-fire HEAT; the weapon's 1-2 s stays for HE, thermobaric, incendiary and smoke rounds).
# Kept at vanilla aim (Osama 17:2x: "dual purpose rounds no, leave them at normal vanilal aim time"): SMAW-D HEDP, C90-CR-AM, M72A7 HEDP, DZJ-08, SPG-9M PG-9V. Every user of a changed round must be a launcher on an
# infantry card (Carl Gustaf M3/M4 and RPG-7V2 rows on other cards share three rounds and get 0.2 s too), else the build stops.
_AIM=0.2;_LT={62,63}
_dinf={r['UnitId'] for r in t['SpecializationAvailabilitiesJson'].values() if U.get(r['UnitId'],{}).get('Type')==2}
_lw={m[k] for m in SM.values() if m.get('UnitId') in _dinf for k in ('PrimaryWeaponId','SpecialWeaponId') if m.get(k) and W.get(m[k],{}).get('Type') in _LT}
_at=sorted({wa['AmmunitionId'] for wa in WA.values() if wa.get('WeaponId') in _lw and wa.get('UnitId') in _dinf and A[wa['AmmunitionId']].get('TargetType')==45})
ok(len(_at)==20 and len(_lw)==37,('scope: 20 AT rounds on 37 launcher rows',len(_at),len(_lw)))
ok(all(not A[i].get('AimTimeMinOverride') and not A[i].get('AimTimeMaxOverride') for i in _at),'no override set before')
for i in _at:
    users=[wa for wa in WA.values() if wa.get('AmmunitionId')==i]
    ok(all(W.get(wa.get('WeaponId'),{}).get('Type') in _LT and U.get(wa.get('UnitId'),{}).get('Type')==2 for wa in users),(i,A[i].get('HUDName'),'only infantry launchers fire it'))
    g.put('AmmunitionsJson',i,{'AimTimeMinOverride':_AIM,'AimTimeMaxOverride':_AIM})
ok(all((A[i]['AimTimeMinOverride'],A[i]['AimTimeMaxOverride'])==(_AIM,_AIM) for i in _at),'20 AT rounds aim 0.2 s')
_lr=[a for a in {wa['AmmunitionId'] for wa in WA.values() if wa.get('WeaponId') in _lw} if a not in _at]
ok(all(not A[a].get('AimTimeMinOverride') for a in _lr),'other launcher rounds keep the weapon aim time')
_DP={128:'84mm HEDP',593:'90mm dual purpose',2001500:'66mm HEDP',2012025:'DZJ-08 ammunition',105:'PG-9V'}
ok(all(A[i]['HUDName']==n and i not in _at and not A[i].get('AimTimeMinOverride') and not A[i].get('AimTimeMaxOverride') for i,n in _DP.items()),'dual-purpose rounds and PG-9V keep vanilla aim')
rec['launcher_at_aim_0_2']={'aim_s':_AIM,'rounds':{str(i):A[i]['HUDName'] for i in _at},'launchers':len(_lw)}
# ---------- 5. China infantry cards from community art (Osama 20 Nov 2026 00:4x PST, thread 1572407822849810463: "Let's remove the broken arrow logo and use them
# for unit cards and art"; held 00:5x "Don't replace the unit cards yet"; released 16:50 "yes add them" to the earlier name-match mapping of 357c2e52).
# 12 images, BROKEN ARROW mark removed (work/osama-art-20261120; PAP support-hand finger fixed), 816x549 with the vanilla bottom fade -> mod/source/
# runtime-qa/icons/FA_CN_INF_<CARD>-Portrait.png, registered in CardIcons.cs (needs the runtime DLL rebuild). PortraitFileName only.
_CARDS={
 # Airborne and Assault Raiders keep their old portrait (Osama 21 Nov 2026 14:2x PST: "Chinese airborne unit icon should use the old one on the Airborne
 # and Assault Raiders units").
 'AIRBORNE_HELO':['Pathfinders 先遣队','Recon 侦察组'],
 'AIRBORNE_SOF':['Thunder Gods 雷神'],
 'HJ12':['HJ-12 Team'],
 'HJ73':['HJ-73D Team','HJ-8E Team'],
 'MANPAD':['QW-2 Team','Marine QW-2 Team','FN-6 Team','QW-12 Patrol 防空巡逻','AA Troopers 防空班','Air Defense Scouts 防空侦察'],
 'MARINE_JUNGLE':['Marines 陆战队','Marine HJ-8H Team'],
 'JIAO_LONG':['Sea Dragons 蛟龙','Marine Recon'],
 'MECH_INF':['Mech. Rifles 机步班','Armored Scouts 装甲侦察','Moto. Riflemen 摩步班','Infantry 步兵'],
 'PF98':['PF-98 Team','Tank Hunters 坦克杀手','AT Troopers 反坦克组'],
 'QJZ171':['QJZ-89 Team','Weapons Squad 火力班','QJY-201'],
 'SCOUT_SNIPER':['Snipers 狙击组','Armored Sniper Pair 狙击组'],
 'PAP':['PAP Snow Leopards 雪豹','Counter-Raid Team 反袭击队'],
}
_inspec={r['UnitId'] for r in t['SpecializationAvailabilitiesJson'].values() if r}
_cn=[i for i,u in U.items() if u and u.get('CountryId')==4 and u.get('Type')==2 and i in _inspec]
_icons=SRC/'runtime-qa/icons';_cs=(SRC/'runtime-qa/CardIcons.cs').read_text()
_done={}
for _c,_names in _CARDS.items():
    _p=f'FA_CN_INF_{_c}-Portrait'
    ok((_icons/(_p+'.png')).is_file(),(_p,'icon file'))
    for _x in ('','_BASIC','_HOVER'):ok(f'("{_p}{_x}","{_p}.png")' in _cs,(_p,_x,'CardIcons alias'))
    for _n in _names:
        _ids=[i for i in _cn if U[i]['HUDName']==_n];ok(_ids,(_n,'card exists'))
        for _i in _ids:
            ok(_i not in _done,(_i,'one card per unit'));_done[_i]=(_n,U[_i].get('PortraitFileName'),_p)
            g.put('Units',_i,{'PortraitFileName':_p});ok(U[_i]['PortraitFileName']==_p,_i)
_keep=[i for i in _cn if U[i]['HUDName'] in ('Airborne 空降兵','Assault Raiders 突击队')]
ok(_keep and all(i not in _done and U[i]['PortraitFileName']=='FA_CN_INF_AIRBORNE-Portrait' for i in _keep),('Airborne and Assault Raiders keep the old airborne portrait',[(i,U[i]['PortraitFileName']) for i in _keep]))
ok(len(_done)==34-len(_keep),('community cards (Snipers and QJZ-89 Team are two cards each)',len(_done),len(_keep)))
rec['community_cards']={str(i):{'name':n,'before':b,'after':a} for i,(n,b,a) in sorted(_done.items())}
# ---------- 6. Chinese community bug sheet (QQ "Freedom Arrow Bug反馈及意见收集表", Osama 20 Nov 2026 20:5x PST, thread 1573561286803980289: "bug fixes",
# "this is the Chinese community's ongoing bug fix"). Only clear data errors; balance and content requests wait for Osama.
# 6a. FA-005/FA-009 ZBD-05 shows two 30 mm cannons: turret 2018991 (mount 0 "no ATGM", only used by option 31062) is IsDefault True beside the real
# mount 0 turret 2011194, so the unit gets both. Vanilla option turrets are IsDefault False (3,032 of 3,180 option turrets). 2018991 -> False.
TT=t['TurretsJson'];TUn=t['TurretUnitsJson']
ok(TT[2018991]['Name']=='PLA ZBD-05 mount 0 no ATGM' and TT[2018991]['IsDefault'] is True and TT[2011194]['IsDefault'] is True,'ZBD-05 two default mount-0 turrets')
ok(sorted(r['TurretId'] for r in TUn.values() if r and r.get('UnitId')==1076)==[2011194,2011202,2018991],'ZBD-05 turret links')
ok([o['Id'] for o in O.values() if o and any(o.get(f'Turret{i}Id')==2018991 for i in range(21))]==[31062],'only the No ATGM option uses 2018991')
g.put('TurretsJson',2018991,{'IsDefault':False});ok(TT[2018991]['IsDefault'] is False,'no ATGM turret is option-only')
_def=sorted(r['TurretId'] for r in TUn.values() if r and r.get('UnitId')==1076 and TT[r['TurretId']].get('IsDefault'));ok(_def==[2011194,2011202],('ZBD-05 defaults',_def))
# 6b. FA-023 the guided 90 mm rocket is FS-90A, not FS-90 (display names only: 11 weapons, 1 round, 12 loadout names; stats unchanged).
import re as _re
_fs=_re.compile(r'FS-90(?!A)');_ren={}
for _tab,_f in (('WeaponsJson',('HUDName',)),('AmmunitionsJson',('HUDName',)),('OptionsJson',('UIName',))):
    for _i,_r in list(t[_tab].items()):
        if not _r:continue
        _d={k:_fs.sub('FS-90A',_r[k]) for k in _f if isinstance(_r.get(k),str) and _fs.search(_r[k])}
        if _d:g.put(_tab,_i,_d);_ren[f'{_tab}:{_i}']=_d
ok(len(_ren)==24,('FS-90 renames',len(_ren)))
ok(not any(isinstance(r.get(k),str) and _fs.search(r[k]) for tb,k in (('WeaponsJson','HUDName'),('AmmunitionsJson','HUDName'),('OptionsJson','UIName')) for r in t[tb].values() if r),'no FS-90 left')
rec['qq_bug_sheet']={'zbd05_option_turret_not_default':2018991,'fs90a_renames':_ren}
# ---------- Blue Dragon Japanese tanks: 4-5 s reload (Osama 21 Nov 2026 01:12 PST, thread 1573418243715113213: "lets do 4-5 seconds not flat 4";
# Japan's tank specialty). The hidden 0.9.3 Type 10 / Type 90 guns (flat 4.0 s since 0.9.3-dev.1) become 4.0-5.0 s. Found by name, not id.
_bd={}
for _gn in ('MainGun 120 Type 10 TKG autoloader','MainGun 120 Type 90 L44 autoloader'):
    _w=[i for i,r in W.items() if r and r.get('Name')==_gn];ok(len(_w)==1 and (W[_w[0]]['MagazineReloadTimeMin'],W[_w[0]]['MagazineReloadTimeMax'])==(4.0,4.0),(_gn,'one gun, flat 4 s'))
    g.put('WeaponsJson',_w[0],{'MagazineReloadTimeMin':4.0,'MagazineReloadTimeMax':5.0});ok((W[_w[0]]['MagazineReloadTimeMin'],W[_w[0]]['MagazineReloadTimeMax'])==(4.0,5.0),_gn+' 4-5 s')
    _bd[_gn]={'weapon':_w[0],'reload_s':[[4.0,4.0],[4.0,5.0]]}
rec['blue_dragon_japan_reload']=_bd
# ---------- Blue Dragon tank tab, hidden (Osama 21 Nov 2026 01:1x PST, thread 1573418243715113213: "lets build it all make sure their optics values
# are similar to the US values. I think KSTAM needs to be SA"): K2 (+KSTAM), K1A1, K1, Type 74 STB-2, T-80U (ROK), Type 16 MCV; Type 10/90 optics to US level.
import blue_dragon_tanks;blue_dragon_tanks.apply(t,g,ok,rec)
# Blue Dragon spec 23 'Blue Dragon (Testing Preview)' with those 9 cards (Osama 21 Nov 14:0x: "we can add the blue dragons spec in the next build").
blue_dragon_tanks.add_spec(t,g,ok,rec)
# Blue Dragon 0.9.4-dev.2 items (Osama 21 Nov 2026 14:5x PST, thread 1573418243715113213): K2 front HEAT 1100 -> 1075 and the Type 74 (G) hand-loaded card.
# They were written as a separate apply_0_9_4_dev2.py over the dev.1 package, which no build ran (not in build 249). Folded in here for 0.9.4-dev.3
# (Osama 21 Nov 18:08 "combine all the threads today and build the final build"); apply_0_9_4_dev2.py is retired.
import blue_dragon_dev2;blue_dragon_dev2.apply(t,g,ok,rec)
# ---------- 7. 105 mm tank guns: reload 5-6 s, ZTZ-100 4-5 s (Osama 21 Nov 2026 01:12 PST, thread 1567745029781454889: "I need this to start with all the
# 105 guns going to 5-6 second reload. Except ZTZ-100, that becomes 4-5 seconds"; the flat 4 s is now reserved for Japan's Type 10/90/74). Weapons.
# MagazineReloadTime Min/Max on the 105 mm main guns (Type 110, one round per load). Already 5-6 s: M68E1 (M60A1, M728), M35 (M8 AGS/Thunderbolt, M10
# Booker), ZTZ-80/59D1 gun. The AC-130's M102 is an aircraft howitzer and is left out.
# Stryker MGS (M68A2, 6-7 s) excluded (Osama 21 Nov 01:19 PST: "Stryker is not part of this change").
_R105={2009127:('105 mm high-pressure rifled gun',(4.0,4.0),(5.0,6.0)),2009665:('105 mm rifled gun',(6.0,7.0),(5.0,6.0)),
       2011297:('105 mm high-pressure rifled gun',(4.0,5.0),(5.0,6.0)),2010191:('Prototype 105 mm gun',(4.0,4.0),(4.0,5.0))}
_r=lambda w:(W[w].get('MagazineReloadTimeMin'),W[w].get('MagazineReloadTimeMax'))
for w,(n,old,new) in _R105.items():
    ok(W[w]['HUDName'].strip()==n and W[w].get('Type')==110 and W[w].get('MagazineSize')==1 and _r(w)==old,(w,n,'old reload',_r(w),old))
    g.put('WeaponsJson',w,{'MagazineReloadTimeMin':new[0],'MagazineReloadTimeMax':new[1]})
    ok(_r(w)==new,(w,'new reload',_r(w)))
ok(all(_r(w)==(5.0,6.0) for w in (11,258,657,2010845)),'other 105 mm tank guns already 5-6 s')
ok(_r(81)==(6.0,8.0),'AC-130 M102 unchanged')
ok(_r(24)==(6.0,7.0),'Stryker MGS M68A2 stays 6-7 s (Osama 01:19: "Stryker is not part of this change")')
_zw={wa['WeaponId'] for wa in WA.values() if wa.get('UnitId')==968}
ok(2010191 in _zw and U[968]['HUDName'].strip()=='ZTZ-100','ZTZ-100 (968) fires the prototype 105 mm gun')
rec['reload_105mm']={str(w):{'name':n,'old':list(o),'new':list(nw)} for w,(n,o,nw) in _R105.items()}
# ---------- 8. ZTZ-100 front KE armour 750 -> 700 (Osama 21 Nov 2026 01:18 PST, thread 1567745029781454889: "ZTZ-100 to 700 front armor KE").
# Its own armour row 2010183 (only unit 968); HEAT front 1050 and the other faces unchanged.
_ZA=t['ArmorsJson'];_ZUA=[r for r in t['UnitArmorsJson'].values() if r.get('UnitId')==968]
ok(len(_ZUA)==1 and _ZUA[0]['ArmorId']==2010183 and _ZA[2010183].get('KinArmorFront')==750,'ZTZ-100 armour row 2010183, KE front 750')
ok([r['UnitId'] for r in t['UnitArmorsJson'].values() if r.get('ArmorId')==2010183]==[968],'row used only by the ZTZ-100')
_zb={k:v for k,v in _ZA[2010183].items() if k!='KinArmorFront'}
g.put('ArmorsJson',2010183,{'KinArmorFront':700})
ok(_ZA[2010183]['KinArmorFront']==700 and {k:v for k,v in _ZA[2010183].items() if k!='KinArmorFront'}==_zb,'KE front 700, nothing else changed')
rec['ztz100_ke_front']=[750,700]
# ---------- 9. CTL-181 NLOS has no smoke (Osama 21 Nov 2026 01:38 PST, thread 1573561286803980289: "CTL NLOS remove its smoke"). Its only ability link
# (UnitAbilities 2010702) points at row 2000197 "Smoke x1 NoModel Default", shared by 57 units, so the row stays and the link moves to vanilla row 4
# "Empty ability" (93 vanilla users, no flags), per the ability-row-reuse rule. No option of the CTL-181 sets an ability.
UAb=t['UnitAbilitiesJson'];AB=t['AbilitiesJson']
ok(U[1054]['HUDName'].strip()=='CTL-181 NLOS','unit 1054 is the CTL-181 NLOS')
ok(sorted((r['Id'],r['AbilityId']) for r in UAb.values() if r and r.get('UnitId')==1054)==[(2010702,2000197)] and AB[2000197]['IsSmoke'] is True,'CTL-181 smoke link')
ok(AB[4]['Name']=='Empty ability' and not any(v for k,v in AB[4].items() if k.startswith('Is')),'row 4 has no ability')
_mods={m['Id'] for m in t['ModificationsJson'].values() if m and m.get('UnitId')==1054}
ok(not any(o.get(f'Ability{i}Id') for o in O.values() if o and o.get('ModificationId') in _mods for i in (1,2,3)),'no CTL-181 option sets an ability')
g.put('UnitAbilitiesJson',2010702,{'AbilityId':4})
ok([r['AbilityId'] for r in UAb.values() if r and r.get('UnitId')==1054]==[4] and AB[2000197]['IsSmoke'] is True,'CTL-181 links the empty row; shared smoke row unchanged')
rec['ctl181_no_smoke']={'unit':1054,'unit_ability':2010702,'ability':[2000197,4]}
# ---------- 10. China vehicle ammunition gets vanilla icons (Osama 21 Nov 2026 12:4x PST, thread 1572407822849810463: "can you make sure all Chinese vehicles
# have ammunition icons here? I'm sure all of them can use some icon from Vanilla"). China non-infantry rounds used our placeholder addresses FA_PLA_AMMO_*
# (CANNON/MG/AUTOCANNON draw three plain bullets in the unit panel). Each round now points at the vanilla HUDIcon of the matching vanilla round: tank guns by
# calibre and kind, artillery by calibre, missiles/rockets by their closest vanilla type, MGs/autocannons/AA and aircraft guns AMMO_BULLET_SHORT (as vanilla).
# HUDIcon only; every round touched is used by China units only (HJ-12 is also the HJ-12 Team's round and gets the Javelin icon there too).
import re
# HUDIcon for a China non-infantry round, from what the round is. Vanilla convention: MGs, autocannons, AA guns and aircraft guns all use AMMO_BULLET_SHORT.
NAMED=[ # (regex on HUDName, icon); first match wins
 (r'gun-launched missile','AMMO_RU_TANK_125_ATGM'),(r'^76 mm','AMMO_RU_TANK_125_HE'),(r'^73 mm','AMMO_SMAW_HEAA'),
 (r'^HJ-8','AMMO_TOW_2A'),(r'^HJ-9','AMMO_KORNET'),(r'^HJ-10','AMMO_HELLFIRE_2'),(r'^HJ-12','AMMO_JAVELIN'),(r'^HJ-16','AMMO_JAVELIN'),(r'^HJ-73','AMMO_KONKURS_M'),
 (r'^ABZ-13','AMMO_KORNET'),(r'^NLOS missile','AMMO_JAGM'),(r'^QN-502','AMMO_HERMES_A'),(r'^QN-201','AMMO_GRIFFIN'),(r'^UAV guided missile','AMMO_GRIFFIN'),
 (r'^HQ-7','AMMO_OSA_AKM'),(r'^FK-2000','AMMO_PANCIR_S1'),(r'^(FB-10|QW-)','AMMO_STINGER'),(r'^HQ-6','AMMO_BUK_M2'),(r'^HQ-11','AMMO_TOR_M2'),
 (r'^HQ-1[26]','AMMO_BUK_M3'),(r'^HQ-9','AMMO_S300'),(r'^PL-(2|8|10)\b','AMMO_AIM9M'),(r'^PL-1[25]\b','AMMO_AMRAAM'),
 (r'^DF-','AMMO_ISKANDER_M'),(r'^SY-400','AMMO_ATCAMS'),(r'^BRE','AMMO_SMERCH'),(r'^PHL-(11|81) 122','AMMO_GRAD'),(r'^90 mm unguided rockets','AMMO_S8'),
 (r'^LG3','AMMO_GRENADES'),(r'^120 mm gun-mortar','AMMO_RU_MORTAR_120'),
]
GUN={('125','AP'):'AMMO_RU_TANK_125_AP',('125','HE'):'AMMO_RU_TANK_125_HE',('125','HEAT'):'AMMO_RU_TANK_125_HEAT',
     ('120','AP'):'AMMO_US_TANK_120_AP',('120','HE'):'AMMO_US_TANK_120_HE',('120','HEAT'):'AMMO_US_TANK_120_HEAT',
     ('105','AP'):'AMMO_US_TANK_120_AP',('105','HE'):'AMMO_US_TANK_105_HE',('105','HEAT'):'AMMO_US_TANK_120_HEAT',
     ('100','AP'):'AMMO_RU_TANK_115_AP',('100','HE'):'AMMO_RU_TANK_115_HE',
     ('85','HE'):'AMMO_RU_TANK_115_HE',('85','HEAT'):'AMMO_RU_TANK_115_HEAT'}
ART={'122':'AMMO_RU_ARTILLERY_122','152':'AMMO_RU_ARTILLERY_152mm','155':'AMMO_US_ARTILLERY_155'}
def icon(a):
    k,n=a['HUDIcon'],(a.get('HUDName') or '').strip()
    if n.startswith('100 mm gun / HJ-9'):return 'AMMO_RU_BMP_100_ATGM' if (a.get('PenetrationAtMinRange') or 0)>=300 else 'AMMO_RU_BMP_100_HE'
    for p,ic in NAMED:
        if re.search(p,n):return ic
    if k in('FA_PLA_AMMO_MG','FA_PLA_AMMO_AUTOCANNON'):return 'AMMO_BULLET_SHORT'
    if k in('FA_PLA_AMMO_HOWITZER','FA_PLA_AMMO_MORTAR'):return ART[re.search(r'(\d{3}) mm',n).group(1)]
    if k=='FA_PLA_AMMO_CANNON':
        cal=re.search(r'(\d{2,3}) mm',n).group(1);kind='AP' if re.search(r'APFSDS|\bAP\b',n) else 'HEAT' if 'HEAT' in n else 'HE' if re.search(r'\bHE\b',n) else None
        return GUN[(cal,kind)]
    raise KeyError((a['Id'],k,n))
_vic={A[i].get('HUDIcon') for i in native['AmmunitionsJson'] if i in A}
_cnv={i for i,u in U.items() if u and u.get('CountryId')==4 and u.get('Type')!=2}
_ar={wa['AmmunitionId'] for wa in WA.values() if wa and wa.get('UnitId') in _cnv and wa.get('AmmunitionId') in A and A[wa['AmmunitionId']].get('HUDIcon') not in _vic}
ok(len(_ar)==279 and all(A[i]['HUDIcon'].startswith('FA_PLA_AMMO_') for i in _ar),('279 China non-infantry rounds on placeholder icons',len(_ar)))
ok(all(U.get(wa.get('UnitId'),{}).get('CountryId')==4 for wa in WA.values() if wa and wa.get('AmmunitionId') in _ar),'only China units fire these rounds')
_ic={}
for i in sorted(_ar):
    _ic[i]=(A[i]['HUDIcon'],icon(A[i]));ok(_ic[i][1] in _vic,(i,_ic[i]))
    g.put('AmmunitionsJson',i,{'HUDIcon':_ic[i][1]})
ok(not any(A[wa['AmmunitionId']].get('HUDIcon') not in _vic for wa in WA.values() if wa and wa.get('UnitId') in _cnv and wa.get('AmmunitionId') in A),'every China vehicle round has a vanilla icon')
ok(A[2010195]['HUDIcon']=='AMMO_US_TANK_120_AP' and A[2010197]['HUDIcon']=='AMMO_US_TANK_105_HE' and A[2010199]['HUDIcon']=='AMMO_US_TANK_120_HEAT','ZTZ-100 gun rows')
rec['china_vehicle_ammo_icons']={str(i):{'name':A[i].get('HUDName'),'before':b,'after':n} for i,(b,n) in _ic.items()}
# ---------- 11. Tank Hunters 6 men (Osama 21 Nov 2026 13:16 PST, thread 1567745029781454889: "Tank hunters (which by the way should be 6 man)").
# The 15-per-minute launcher reload of this section is REVERTED (Osama 21 Nov 2026 15:4x PST, same thread: "revert all the RPG 15 rof changes like SMAW and
# Tank hunters and others"; 15:50 "we revert the MAAWS rof, all launcher ROF changes reverted"). Rangers RAWS (74), Rangers MAAWS (410), RPG-29 Vampyr (127)
# and Tank Hunters (1139) had 4 s in 0.9.4-dev.1 (build 248); all go back to the 0.9.3 reload of 6 s (10/min) and their weapon copies are gone.
SW=t['SquadWeaponsJson'];AR=t['ArmorsJson'];UA=t['UnitArmorsJson']
for _w in (202,787,505,788,172,2011919,2016259,61):
    ok(W[_w]['Type']==62 and (W[_w]['MagazineReloadTimeMin'],W[_w]['MagazineReloadTimeMax'])==(6.0,6.0),(_w,W[_w]['HUDName'],'launcher reload stays 6 s (15/min reverted)'))
ok(not any(w.get('MagazineReloadTimeMin')==4.0 and w.get('Type') in (62,63) and 'FA tank hunter' in (w.get('Name') or '') for w in W.values()),'no tank-hunter launcher copies')
# Tank Hunters 1139: 8 -> 6 men. Two plain QBZ-191 riflemen out (newest first); the PF-98A gunner stays; armour 8Men (84) -> vanilla 6Men (82), same AV 6.
_ms=[m for m in SM.values() if m.get('UnitId')==1139];_rf=[m for m in _ms if m.get('PrimaryWeaponId')==2003998 and not m.get('SpecialWeaponId')]
ok(len(_ms)==8 and len(_rf)==7,('Tank Hunters 8 men, 7 riflemen',len(_ms),len(_rf)))
for m in sorted(_rf,key=lambda m:m['Id'])[-2:]:g.remove('SquadMembersJson',m['Id'])
_ua=[r for r in UA.values() if r.get('UnitId')==1139];ok(len(_ua)==1 and _ua[0]['ArmorId']==84 and AR[82]['Name']=='Armor Infantry 6Men' and AR[82]['ArmorValue']==AR[84]['ArmorValue']==6,('Tank Hunters armour row',_ua))
g.put('UnitArmorsJson',_ua[0]['Id'],{'ArmorId':82})
_ms=[m for m in SM.values() if m.get('UnitId')==1139]
ok(len(_ms)==6 and sum(1 for m in _ms if m.get('SpecialWeaponId'))==1 and AR[82]['MaxHealthPoints']==30,'Tank Hunters 6 men, 1 PF-98A, 30 HP')
rec['tank_hunters_6_men']={'men':[8,6],'armor':[84,82]}
# ---------- 12. Helicopter range and optics (Lateralus 21 Nov 2026, thread 1568104480459722894; proposal in the Lateralus 0.9 Changelog, "Helicopter range"
# tab; tested in 0.9.4-dev.1-test1..test4 from codex/batch/lateralus/heli-range; 13:2x PST "queue up all of the proposal for the next 0.9.4 dev build").
# lateralus/heli_range.py: radar row 59 low-altitude optics 1.0 -> 2.0; long-range SAM sensor low optics 2650 -> 2000; long-range radar helicopter range x1.25;
# helicopter-range.json for runtime-qa/HeliRange.cs and HeliRangeCard.cs.
import heli_range as _HR
_HR.apply(t,g,ok);_heli=_HR.contract(t)
ok(len(_heli['radar'])>0 and not _HR.check(lambda tab:t[tab]),'helicopter range contract and radar row 59')
rec['heli_range']={'radar_low_optics':{str(k):list(v) for k,v in _HR.FIX.items()},'radar_groups':len(_heli['radar']),'ammo':len(_heli['ammo'])}
# ---------- 11b. Assaultmen SMAW 4 s reload, thermobaric 2.667 damage and 9 rounds: REVERTED 21 Nov 2026 15:4x PST (all launcher ROF changes reverted) (Osama: "revert all the RPG 15 rof
# changes like SMAW and Tank hunters and others"). The 9 rounds and lower damage only kept the total and per-second damage the same with the faster reload, so
# all three go back to 0.9.3: reload 6 s, thermobaric 4.0 damage, 6 rounds (shipped changed in 0.9.4-dev.1, build 248).
_tbwa=[r for r in WA.values() if r.get('AmmunitionId')==41]
ok(t['AmmunitionsJson'][41]['Damage']==4.0 and len(_tbwa)==1 and _tbwa[0]['Quantity']==6 and _tbwa[0]['UnitId']==63,'Assaultmen SMAW thermobaric: 4.0 damage, 6 rounds (0.9.3)')
# ---------- 13. Z-10K ground optics 3200 -> 2800 (Lateralus 21 Nov 2026 13:4x PST, thread 1568104480459722894: "lower the Z-10K to 2800"). 3200 (dev.44, Osama)
# is not a key in spotting-caps.json, so SpottingCap left the Z-10K uncapped: it saw ground targets at 3200 raw and the Optics tooltip showed 6400 m. 2800 is the
# Exceptional tier: capped at 1200 raw (2400 m). Its own sensor copy (2019482, used only by the Z-10K) changes in place; low/high stay 1250/1000 (card 2500 m).
SN,SUt=t['SensorsJson'],t['SensorUnitsJson']
_caps={float(k):v for k,v in json.loads(z.read('UserData/FreedomArrow/spotting-caps.json'))['OpticsGroundCaps'].items()}
_z10=[r['UnitId'] for r in SUt.values() if r.get('SensorId')==2019482]
ok(SN[2019482]['Name']=='Optics Z-10K 3200' and SN[2019482]['OpticsGround']==3200.0 and len(_z10)==1 and U[_z10[0]]['HUDName'].strip()=='Z-10K',('Z-10K sensor',_z10))
g.put('SensorsJson',2019482,{'Name':'Optics Z-10K 2800','OpticsGround':2800.0})
ok(_caps.get(2800.0)==1200.0 and (SN[2019482]['OpticsLowAltitude'],SN[2019482]['OpticsHighAltitude'])==(1250.0,1000.0),'Z-10K 2800 has a spotting cap (1200 raw)')
rec['z10k_optics']={'sensor':2019482,'ground':[3200.0,2800.0],'cap_raw':_caps[2800.0]}
# ---------- 14. China optics in line with the US and Russia (Lateralus 21 Nov 2026 13:43 PST, thread 1568104480459722894: "Chinese tank optics are way too strong,
# compare them to US and Russian tank optics and come up with a proposed fix. Also look at other chinese vehicles"; 14:1x "ok queue up all the fixes").
# US/RU: older tanks 1300, modernised 1450, top end 1650; recon tanks one each (240+ pts); armed recon IFVs 1650-2300. Ground optics only, raw.
# - Old/cheap line tanks 1450 -> 1300 (T-72A, T-62M, Sprut-SD level), own rows edited in place: ZTZ-59, ZTZ-80, PTL-02, ZTZ-96A. WZ1224 left at 1450 (open question).
# - Recon tanks 2300 -> 1650 (T-90M Razvedchik level): ZTZ-59D1, VT-5 Recon, ZTQ-15 Recon, ZTL-191 Recon -> vanilla row 1 "Good Optics" (1650/1100/1000).
# - ZBD-04A Recon 2800 -> 2300 (M3A3 CFV level) -> vanilla row 3 "Very Good Optics"; ZBD-03 Recon, ZBD-86 Recon 2300 -> 1650 -> row 1.
# - Z-9 1650 -> 1300 (AS-365 Dauphin); Z-20S recon 2800 -> 2300 (US/RU recon utility helicopters) -> row 3.
# Shared vanilla rows 3 and 5 are not edited: the China units are relinked (SensorUnits) to the existing vanilla row of the target tier.
SN,SUt=t['SensorsJson'],t['SensorUnitsJson']
_su=lambda u:[r for r in SUt.values() if r and r.get('UnitId')==u]
_cn={}
for _u,_n,_sid in ((1060,'ZTZ-59',2010815),(1061,'ZTZ-80',2010843),(1059,'PTL-02',2010787),(1082,'ZTZ-96A',2011351),(1107,'Z-9',2011637)):
    _r=_su(_u);_to=1300.0
    ok(U[_u]['HUDName'].strip()==_n and U[_u]['CountryId']==4 and len(_r)==1 and _r[0]['SensorId']==_sid and SN[_sid]['OpticsGround']==(1650.0 if _n=='Z-9' else 1450.0),(_n,'own sensor row'))
    ok({r['UnitId'] for r in SUt.values() if r and r.get('SensorId')==_sid}=={_u},(_n,'sensor row used only by this unit'))
    _cn[_n]={'sensor':_sid,'ground':[SN[_sid]['OpticsGround'],_to]};g.put('SensorsJson',_sid,{'OpticsGround':_to})
for _u,_n,_old,_new in ((1260,'ZTZ-59D1',3,1),(1262,'VT-5 Recon',3,1),(1240,'ZTQ-15 Recon',3,1),(1263,'ZTL-191 Recon',3,1),(1255,'ZBD-04A Recon',5,3),
                        (1257,'ZBD-03 Recon',3,1),(1258,'ZBD-86 Recon',3,1),(1243,'Z-20S',5,3)):
    _r=_su(_u)
    ok(U[_u]['HUDName'].strip()==_n and U[_u]['CountryId']==4 and len(_r)==1 and _r[0]['SensorId']==_old,(_n,'on vanilla sensor',_old))
    g.put('SensorUnitsJson',_r[0]['Id'],{'SensorId':_new});_cn[_n]={'sensor':[_old,_new],'ground':[SN[_old]['OpticsGround'],SN[_new]['OpticsGround']]}
ok((SN[1]['Name'],SN[1]['OpticsGround'],SN[3]['Name'],SN[3]['OpticsGround'],SN[5]['OpticsGround'])==('Good Optics',1650.0,'Very Good Optics',2300.0,2800.0),'vanilla tier rows unchanged')
_caps=_caps if '_caps' in dir() else {float(k):v for k,v in json.loads(z.read('UserData/FreedomArrow/spotting-caps.json'))['OpticsGroundCaps'].items()}
_SAv=t['SpecializationAvailabilitiesJson'];_av={r['UnitId'] for r in _SAv.values() if r}|{r['UnitId'] for r in t['TransportAvailabilitiesJson'].values() if r and r.get('SpecializationAvailabilityId') in _SAv}
ok(all(SN[r['SensorId']]['OpticsGround'] in _caps for r in SUt.values() if r and r.get('UnitId') in _av and U.get(r['UnitId'],{}).get('CountryId')==4),'every China sensor in a deck has a spotting cap')
rec['china_optics']=_cn
_heli=_HR.contract(t)  # sensor groups after sections 13-14
# ---------- 13. QN-506 to the Vehicles tab with BMPT optics (Osama 21 Nov 2026 14:2x PST, thread 1567745029781454889: "Move QN-506 to Vehicle tab and give
# it the same optics as BMPT"). Units.CategoryType 0 (Recon tab) -> 2 (Vehicles, BMPT's tab). Its own sensor row 2009631 already had the BMPT values
# (1450 / 900 / 1000); the unit now links BMPT's vanilla row 23 "Medium Plus Optics", so both always match.
_QN,_BMPT=937,240;SUJ=t['SensorUnitsJson'];SJ=t['SensorsJson']
ok(U[_QN]['HUDName'].strip()=='QN-506' and U[_QN]['CategoryType']==0 and U[_BMPT]['CategoryType']==2,('QN-506 in Recon, BMPT in Vehicles',U[_QN]['CategoryType']))
g.put('Units',_QN,{'CategoryType':U[_BMPT]['CategoryType']})
_qs=[r for r in SUJ.values() if r.get('UnitId')==_QN];_bs=[r for r in SUJ.values() if r.get('UnitId')==_BMPT]
ok(len(_qs)==1 and len(_bs)==1 and _bs[0]['SensorId']==23,('one sensor each, BMPT on row 23',_qs,_bs))
_old=_qs[0]['SensorId'];g.put('SensorUnitsJson',_qs[0]['Id'],{'SensorId':_bs[0]['SensorId']})
_k=('OpticsGround','OpticsLowAltitude','OpticsHighAltitude')
ok([SJ[[r for r in SUJ.values() if r.get('UnitId')==_QN][0]['SensorId']][k] for k in _k]==[SJ[23][k] for k in _k],'QN-506 optics = BMPT optics')
ok(not any(o.get('MainSensorId') or o.get('ExtraSensorId') for o in O.values() if o and t['ModificationsJson'].get(o.get('ModificationId'),{}).get('UnitId')==_QN),'no QN-506 loadout swaps its sensor')
rec['qn506_vehicle_tab']={'unit':_QN,'category':[0,2],'sensor':[_old,23],'optics':[SJ[23][k] for k in _k]}
# ---------- 14. QN-506 missile = CH-901 clone; HJ-10 laser-guided cruise missile with its own designator (Osama 21 Nov 2026 14:2x PST, thread
# 1567745029781454889: "QN-506 should just be a clone of the CH-901. Reworked. HJ-10 should also be reworked. HJ-10 is a cruise missile (NOT interceptable)
# like the CH-901. But it retains its current ATGM stats in terms of penetration and damage. HJ-10 gets its own laser designator. That way for the NLOS feature
# to work, it needs to be lazed"; earlier "QN-502 should be 30mm penetration", "QN-506 should not be able to hit aircraft").
# (a) QN-506's QN-502 launcher (2009647) and round (2009651) take every field of the Blood Wolves' CH-901 launcher (2018447) and round (2018448) except
#     Id/Name/HUDName: loitering, laser-guided, cruise path (TrajectoryType 200), not interceptable, 15 damage, 30 penetration, ground targets only (so no
#     helicopters). QN-506 keeps its 4 rounds and its own laser (ability "Laser Smoke x2").
# (b) HJ-10 (936) round 2009623: CH-901 flight (cruise path, not interceptable, laser-guided, speed/burn/turn/seeker of the CH-901) with its own ATGM numbers
#     kept: 13 damage, 90 penetration, 800 range, vehicle/ship targets, 25 m splash, top attack, stress 360, supply 75. Seeker distance = its 800 range.
# (c) HJ-10 gets a laser designator: a new ability row = its shared radar+smoke row 2009175 (PGZ-09, AFT-10 keep it) + vanilla "Laser Veh Default" laser
#     (1500, usable on the move). No existing row has radar + smoke + laser (ability-row-reuse rule: new row only for a unique combination).
# (d) nlos.json unchanged (Osama 14:35 "keep the hooks so we don't break anything"): HJ-10 keeps the NLOS fire hook and the keep-lock.
SKIP_F={'Id','Name','HUDName'}
_CHW,_CHA,_QW,_QA,_HJ,_HJA=2018447,2018448,2009647,2009651,936,2009623
ok(W[_CHW]['HUDName']=='CH-901' and A[_CHA]['HUDName']=='CH-901' and W[_QW]['HUDName'].startswith('QN-502') and A[_QA]['HUDName'].startswith('QN-502'),'CH-901 and QN-502 rows')
ok({r['UnitId'] for r in WA.values() if r.get('AmmunitionId')==_QA}=={937} and {r['UnitId'] for r in WA.values() if r.get('WeaponId')==_QW}=={937},'QN-502 rows only on QN-506')
_qnq=[r['Quantity'] for r in WA.values() if r.get('AmmunitionId')==_QA]
g.put('WeaponsJson',_QW,{k:v for k,v in W[_CHW].items() if k not in SKIP_F})
_qicon=A[_QA]['HUDIcon'];g.put('AmmunitionsJson',_QA,{k:v for k,v in A[_CHA].items() if k not in SKIP_F|{'HUDIcon'}})
ok(A[_QA]['HUDIcon']==_qicon and _qicon in _vic,('QN-502 round keeps its vanilla icon from section 10',_qicon))
ok(all(W[_QW].get(k)==W[_CHW].get(k) for k in W[_CHW] if k not in SKIP_F) and all(A[_QA].get(k)==A[_CHA].get(k) for k in A[_CHA] if k not in SKIP_F|{'HUDIcon'}),'QN-502 = CH-901 clone')
ok(A[_QA]['PenetrationAtMinRange']==30 and A[_QA]['CanBeIntercepted'] is False and not (int(A[_QA]['TargetType'])&(8|16)),'QN-502: 30 penetration, not interceptable, no helicopters or planes')
ok([r['Quantity'] for r in WA.values() if r.get('AmmunitionId')==_QA]==_qnq==[4],'QN-506 keeps 4 rounds')
ok(any(AB_.get('IsLaserDesignator') for AB_ in [t['AbilitiesJson'][r['AbilityId']] for r in t['UnitAbilitiesJson'].values() if r.get('UnitId')==937]),'QN-506 has its own laser')
ok({r['UnitId'] for r in WA.values() if r.get('AmmunitionId')==_HJA}=={_HJ} and A[_HJA]['HUDName']=='HJ-10 guided missile','HJ-10 round only on HJ-10 (936)')
_keep={k:A[_HJA][k] for k in ('Damage','PenetrationAtMinRange','PenetrationAtGroundRange','GroundRange','MinimalRange','TargetType','HealthAOERadius','IsTopArmorArmorAttack','TopArmorAttack','StressDamage','SupplyCost','ResupplyTime','ArmorTargeted')}
_fly=('TrajectoryType','CanBeIntercepted','CanBeTargeted','LaserGuided','Seeker','MaxSpeed','Acceleration','MuzzleVelocity','BurnTime','RotationSpeed','PreEgnitionRotationSpeed','SeekerAngle','CanReaquire','MainEngineIgnitionDelay','AimStartDelay','LoftAngle','LoftHeight','OverflyHeight')
g.put('AmmunitionsJson',_HJA,{**{k:A[_CHA][k] for k in _fly},'MaxSeekerDistance':_keep['GroundRange']})
ok(all(A[_HJA][k]==v for k,v in _keep.items()),'HJ-10 keeps its ATGM damage, penetration, range and targets')
ok(A[_HJA]['CanBeIntercepted'] is False and A[_HJA]['TrajectoryType']==200 and A[_HJA]['LaserGuided'] is True,'HJ-10: cruise path, not interceptable, laser-guided')
AB=t['AbilitiesJson'];UAB=t['UnitAbilitiesJson']
_hjab=[r for r in UAB.values() if r.get('UnitId')==_HJ]
ok(len(_hjab)==1 and _hjab[0]['AbilityId']==2009175 and AB[10]['Name']=='Laser Veh Default' and AB[10]['IsLaserDesignator'],('HJ-10 ability row',_hjab))
_las={k:AB[10][k] for k in ('IsLaserDesignator','LaserMaxRange','LaserUsableInMove')}
_nab=g.add('AbilitiesJson',AB[2009175],{'Name':'PLA HJ-10 radar smoke laser',**_las})
g.put('UnitAbilitiesJson',_hjab[0]['Id'],{'AbilityId':_nab})
ok(AB[_nab]['IsRadar'] and AB[_nab]['IsSmoke'] and AB[_nab]['IsLaserDesignator'] and AB[_nab]['LaserMaxRange']==1500,'HJ-10 ability: radar + smoke + laser')
ok(sorted(U[r['UnitId']]['HUDName'] for r in UAB.values() if r.get('AbilityId')==2009175 and U.get(r['UnitId']))==['AFT-10','PGZ-09'],'PGZ-09 and AFT-10 keep the shared row')
_nlos=json.loads(z.read('UserData/FreedomArrow/nlos.json'))
# (Superseded 24 Nov 2026 by nlos_cruise_1124.py: nlos.json lists no rounds; the two nlos.json checks here were removed.)
# Osama 21 Nov 14:35: "lets just keep the hooks so we don't break anything": nlos.json stays as it is (HJ-10 keeps both the fire hook and the keep-lock).
rec['qn506_ch901_hj10_laser']={'qn502_weapon':_QW,'qn502_round':_QA,'clone_of':[_CHW,_CHA],'hj10_round':_HJA,'hj10_ability':[2009175,_nab],'nlos_keep_lock':_nlos['ammunition']}
# ---------- 15. Tank front HEAT tiers (Osama 21 Nov 2026, thread 1567745029781454889: "top end tanks should die in 4 shots" (PF-98 and Kornet-M);
# "There needs to be step between the mid-high and mid tanks. 950 ... SEPV2, SEP, and BVM"; "SEPV2 TUA same as others. ZTZ-100 top end, BMPT and M1150 keep them
# in the mid-high tier HEAT armor. FEP will be mid-high tier"; 15:00 "I didn't see these tank armor changes on the patch you just pushed?"). Only HeatArmorFront
# changes; KE, sides, rear, top and HP stay. Tiers: top end 1075 (PF-98 4 frontal hits, Kornet-M 4), mid-high 950 (PF-98 4, Kornet-M 3); modern/mid/old unchanged.
# T-80BVM: its obr. 2018+ option is already 950; its base (800) stays until Osama decides. T-15 / VN20 (heavy IFV class) are not in this section.
_TOP={964:'Abrams X',503:'Leopard 2A8',191:'M1A2 SEP v3',13:'T-14 Armata',238:'T-90M',237:'T-90M Razvedchik',985:'Object 640',904:'ZTZ-99A',968:'ZTZ-100'}
_MH={243:'M1A2 SEP v2',2:'M1A2 SEP v2 TUA',244:'M1A2 SEP',54:'M1A1 FEP',240:'BMPT Terminator',457:'M1150 Assault Breacher'}
UAJ=t['UnitArmorsJson'];ARJ=t['ArmorsJson']
_users={}
for r in UAJ.values():_users.setdefault(r['ArmorId'],set()).add(r['UnitId'])
_tiers={};_before={}
for tier,units,val,allowed in (('top',_TOP,1075,(1100,1200,1050)),('mid-high',_MH,950,(1100,1200,1050))):
    for uid,name in units.items():
        ok(U[uid]['HUDName'].strip().startswith(name.split()[0]),(name,uid,U[uid]['HUDName']))
        for r in [r for r in UAJ.values() if r.get('UnitId')==uid]:
            aid=r['ArmorId'];ok(ARJ[aid]['HeatArmorFront'] in allowed,(name,aid,ARJ[aid]['HeatArmorFront']))
            ok(_users[aid]<=set(units),(name,aid,'row shared outside its tier',sorted(_users[aid]-set(units))))
            _before.setdefault(aid,ARJ[aid]['HeatArmorFront']);_tiers[aid]=(tier,val)
_snap={i:dict(r) for i,r in ARJ.items() if r and i not in _tiers}
for aid,(tier,val) in sorted(_tiers.items()):g.put('ArmorsJson',aid,{'HeatArmorFront':val})
ok(len(_tiers)==34,('34 armour rows (Abrams X shares the SEP v3 rows, Razvedchik shares T-90M base)',len(_tiers)))
ok(all(ARJ[a]['HeatArmorFront']==v for a,(tr,v) in _tiers.items()),'every tier row at its value')
ok(all(ARJ[i]==r for i,r in _snap.items()),'no other armour row changed')
ok(ARJ[2010183]['HeatArmorFront']==1075 and ARJ[2010183]['KinArmorFront']==700,'ZTZ-100: HEAT 1075, KE 700 (section 8)')
import math
_hits=lambda B,P,A,hp=14:math.ceil(hp/(B*P*P/(P*P+A*A))-1e-9)
ok((_hits(10,800,1075),_hits(10.5,950,1075),_hits(10,800,950),_hits(10.5,950,950))==(4,4,4,3),'PF-98 / Kornet-M: top 4 / 4, mid-high 4 / 3')
rec['tank_heat_tiers']={'top_1075':{str(a):_before[a] for a,(tr,v) in _tiers.items() if tr=='top'},'mid_high_950':{str(a):_before[a] for a,(tr,v) in _tiers.items() if tr=='mid-high'}}
# ---------- 16. High-end IFV class (Osama 21 Nov 2026, thread 1567745029781454889: "700mm will be the high end IFV armor then, reserved for AMPV Reactive armor,
# Bradley variants with BUSK 3 and the XM 30 (it should have 200 KE). T15 barbaris should be adjust to the (current) T-80U armor profile ... Stryker SRAT II armor
# also gets 700mm (but they keep lower KE). For China, only ZBD -20 gets it and the VN-20 get's the same T-80U armor profile as the T-15"; "the 700mm upgrades are
# +25 points and knock out 5 move speed for tracked vehicles and 10 move speed for wheeled vehicles"; "leave the bradley for now its slow anyways"; 15:04 "No just
# apply them"). Defaults taken where he had not answered: the +25 / speed rule applies to the 700 upgrades only (XM30 and ZBD-20 have 700 as base armour, no
# penalty); speed means road and cross-country, reverse unchanged. Bradley BUSK 3 keeps its speed. Stryker row 2000018 ("SRAT Trophy", HEAT 200) is used by no option.
_SRAT=(2000235,2000236,2000237,2000238,2000239,2000240,2000380,2000381,2000382,2000383,2000384,2000385,2000386,2000387)
_700=(2000015,2000026,2000027,2001818,2009807)+_SRAT
for a_ in _700:ok(ARJ[a_]['HeatArmorFront']==600,(a_,ARJ[a_]['Name'],'front HEAT 600'))
for a_ in _700:g.put('ArmorsJson',a_,{'HeatArmorFront':700})
ok(ARJ[2001818]['KinArmorFront']==300 and U[983]['HUDName'].strip()=='XM30','XM30 KE front 300');g.put('ArmorsJson',2001818,{'KinArmorFront':200})
_us={}
for r in UAJ.values():_us.setdefault(r['ArmorId'],set()).add(r['UnitId'])
ok(_us[2000015]=={16,26,37,28} and _us[2000026]==_us[2000027]=={41} and _us[2001818]=={983} and _us[2009807]=={945} and all(len(_us[x])==1 for x in _SRAT),'700 rows used only by their vehicles')
_T80=[r['ArmorId'] for r in UAJ.values() if r.get('UnitId')==239 and ARJ[r['ArmorId']].get('IsDefault')]
ok(_T80==[2000475],('T-80U base armour row',_T80))
_prof={k:ARJ[2000475][k] for k in ('KinArmorFront','KinArmorSides','KinArmorRear','KinArmorTop','HeatArmorFront','HeatArmorSides','HeatArmorRear','HeatArmorTop','MaxHealthPoints')}
for a_,uid in ((2000437,255),(2019365,1274)):
    ok(_us[a_]=={uid} and ARJ[a_]['HeatArmorFront']==1100,(a_,uid,'T-15 / VN20 own row'));g.put('ArmorsJson',a_,_prof)
    ok(all(ARJ[a_][k]==v for k,v in _prof.items()),(uid,'= T-80U profile'))
# costs: every 700 upgrade costs 25; armour+APS options keep their APS share. Exception, Stryker M-SHORAD only: its armour options keep
# Lateralus's point distribution, SRAT II 15 (70) and SRAT II / APS 45 (1934) (Osama 21 Nov 2026 17:27 PST, thread 1567745029781454889: "yeah lets keep
# Lateralus's point distribution", "for this unit only"; they were 25 and 55 in 0.9.4-dev.2, build 249). Its 700 armour and -10 speed stay.
_COST={1764:(20,25),1773:(20,25),1753:(25,25),1759:(25,25),60:(15,25),2082:(55,65),44:(10,25),50:(20,25),70:(15,15),1943:(10,25),1946:(10,25),8:(25,25),25:(25,25),42:(25,25),1934:(45,45),1944:(50,65),1947:(50,65),1894:(65,65)}
for o,(b,n) in _COST.items():
    ok(O[o]['Cost']==b and O[o]['ArmorId'] in _700,(o,O[o].get('UIName'),O[o]['Cost'],O[o]['ArmorId']))
    if b!=n:g.put('OptionsJson',o,{'Cost':n})
ok((O[70]['Cost'],O[1934]['Cost'])==(15,45) and O[70]['ArmorId'] in _700 and O[1934]['ArmorId'] in _700,'Stryker M-SHORAD keeps Lateralus prices 15/45 with 700 armour')
_unp=sorted((o['Id'],o.get('UIName'),o['ArmorId']) for o in O.values() if o and o.get('ArmorId') in _700 and o['Id'] not in _COST)
ok(all(x[2] in (2001818,2009807) for x in _unp),('every 700 upgrade option is priced; only XM30/ZBD-20 base-armour options left',_unp))
# speed: wheeled Strykers -10 (their SRAT rows 189/238 are used only by Stryker armour options); tracked AMPV -5 on a new row (206 is shared with the M1287 MCV)
MBJ=t['MobilityJson']
ok({o['MobilityId'] for o in O.values() if o and o.get('MobilityId') in (189,238)}=={189,238} and not [r for r in t['UnitPropulsionsJson'].values() if r.get('MobilityId') in (189,238) and r.get('UnitId') not in (5,20,21,22,24,25,33,452)],'Stryker armour speed rows only on Strykers')
for m in (189,238):
    ok((MBJ[m]['MaxSpeedRoad'],MBJ[m]['MaxCrossCountrySpeed'])==(100.0,50.0),(m,'100 / 50'));g.put('MobilityJson',m,{'MaxSpeedRoad':90.0,'MaxCrossCountrySpeed':40.0})
ok((MBJ[206]['MaxSpeedRoad'],MBJ[206]['MaxCrossCountrySpeed'])==(70.0,50.0) and O[60]['MobilityId']==0 and O[2082]['MobilityId']==0,'AMPV 70 / 50, armour options keep the base speed')
_am=g.add('MobilityJson',MBJ[206],{'Name':'Tracks AMPV armoured','MaxSpeedRoad':65.0,'MaxCrossCountrySpeed':45.0})
_amp=[r for r in t['UnitPropulsionsJson'].values() if r.get('UnitId')==41]
if not any(r.get('MobilityId')==_am for r in _amp):g.add('UnitPropulsionsJson',_amp[0],{'MobilityId':_am})
for o in (60,2082):g.put('OptionsJson',o,{'MobilityId':_am})
ok((MBJ[_am]['MaxSpeedRoad'],MBJ[_am]['MaxCrossCountrySpeed'],MBJ[_am]['MaxSpeedReverse'])==(65.0,45.0,MBJ[206]['MaxSpeedReverse']),'AMPV armoured 65 / 45')
ok(all(O[o]['MobilityId']==0 for o in (1753,1759,1764,1773)),'Bradley BUSK 3 keeps its speed')
rec['ifv_700_class']={'rows_700':list(_700),'xm30_ke':[300,200],'t80u_profile_to':{'2000437':255,'2019365':1274},'costs':{str(o):list(v) for o,v in _COST.items()},'stryker_speed':[[100,50],[90,40]],'ampv_mobility':_am}
# ---------- 17. Top-attack ATGMs kill top-end tanks in 2 hits; long-range AAMs give the shooter away (Osama 21 Nov 2026 15:1x PST, thread
# 1567745029781454889: "Top attack yes to 2 hit"; "All long range missiles R-37, JATM, PL-17, AIM-260, P-21 all need more flash so that a J-36 gets detected always
# and isn't invisible anymore"; "BVM base stays modern, QN-506 autocannon keeps helo range ... Other parked, hold for now").
# (a) The 140-penetration top-attack ATGMs (Javelin, Spike LR, TOW-2B, HJ-16, HJ-16 IIR, HJ-12E, GAM-102LR, Blue Dragon KSTAM) 10.5 -> 11 damage, and HJ-12 also 130 -> 140 penetration:
#     11 x 140^2 / (140^2 + 100^2) = 7.28 per hit, 2 hits = 14.6 > 14 HP on top armour 100. RBS 56 and Sokol-V already kill in 2 and keep 10.5.
# (b) FlashPerShot 1.0 -> 2.2 on every long-range AAM launcher (R-37, JATM / AIM-260, PL-17, PL-21): one shot takes the shooter's WeaponFlash to the
#     FA cap MaxFlashValue 2.2 (detection-config.json; vanilla 4.5), so any value above 2.2 is clipped. It was 3.5 until 26 Nov 2026 (Lateralus 23:3x:
#     "change Osama's 3.5 change value to 2.2, just for consistency ... I tested it and the spotting range is still fine at 2.2"). Air spotting uses
#     flash: docs/engine/low-altitude-and-air-sight.md section 2a.
_TA=[i for i,a_ in A.items() if a_ and a_.get('IsTopArmorArmorAttack') and a_.get('Seeker') and a_.get('ArmorTargeted')==2 and a_.get('Damage')==10.5
     and a_.get('PenetrationAtMinRange') in (130.0,140.0) and any(r.get('AmmunitionId')==i and U.get(r.get('UnitId'),{}).get('DisplayInArmory') for r in WA.values())]
_tan=sorted({(A[i].get('HUDName') or '').strip() for i in _TA})
ok(_tan==['GAM-102LR ammunition','HJ-12 ammunition','HJ-12E ammunition','HJ-16','HJ-16 IIR','Javelin','KSTAM','Spike LR','TOW-2B'],('top-attack ATGM rounds (KSTAM = Blue Dragon K2 gun missile)',_tan))
for i in _TA:
    f={'Damage':11.0}
    if A[i]['PenetrationAtMinRange']==130.0:f.update(PenetrationAtMinRange=140.0,PenetrationAtGroundRange=140.0)
    g.put('AmmunitionsJson',i,f)
ok(all(A[i]['Damage']==11.0 and A[i]['PenetrationAtMinRange']==A[i]['PenetrationAtGroundRange']==140.0 for i in _TA),'top-attack ATGMs 11 damage, 140 penetration')
ok(all(math.ceil(14/(11*140**2/(140**2+a_**2))-1e-9)==2 for a_ in (60,80,100)),'2 hits on every tank top')
ok(A[572]['Damage']==10.5 and A[2000161]['Damage']==10.5,'RBS 56 and Sokol-V unchanged')
_LR={437:'R-37',675:'JATM',2001659:'JATM',2016472:'PL-17',2016476:'PL-21',2016482:'PL-17',2016509:'PL-17',2017635:'PL-17'}
for w_,n_ in _LR.items():ok(W[w_]['HUDName']==n_ and W[w_]['FlashPerShot']==1.0,(w_,n_,W[w_].get('FlashPerShot')));g.put('WeaponsJson',w_,{'FlashPerShot':2.2})
ok(not [w_ for w_,x in W.items() if x and (x.get('HUDName') or '') in ('R-37','JATM','PL-17','PL-21','AIM-260') and w_ not in _LR],'every long-range AAM launcher covered')
rec['top_attack_and_aam_flash']={'top_attack_rounds':_TA,'damage':[10.5,11.0],'hj12_pen':[130,140],'aam_flash':{str(k):[1.0,2.2] for k in _LR}}
# ---------- 18. Split-loadout cards show in the Arsenal again (Osama 21 Nov 2026 15:3x PST: "we lost our American Airborne, not the NGSW. We need both in US
# air"). 0.9.0-dev.11 turned the Rangers / Airborne / Mech. Riflemen squad-loadout swaps into separate cards (new specialization rows), but the variant units kept
# Units.IsUnitModification = True, the flag for "reached only through a loadout option". With the options gone, those cards were hidden. Clear the flag on every
# unit that has its own card and is no longer the target of any option: Airborne (64), Rangers CQC (409), Mech. Riflemen MAAWS (707).
SAJ_=t['SpecializationAvailabilitiesJson']
_rep={o['ReplaceUnitId'] for o in O.values() if o and o.get('ReplaceUnitId')}
_lost=sorted({a_['UnitId'] for a_ in SAJ_.values() if a_ and U.get(a_.get('UnitId'),{}).get('IsUnitModification') and a_['UnitId'] not in _rep})
ok(_lost==[64,409,707],('hidden split cards',_lost,[U[x]['HUDName'] for x in _lost]))
for x in _lost:g.put('Units',x,{'IsUnitModification':False})
ok(not [a_ for a_ in SAJ_.values() if a_ and U.get(a_.get('UnitId'),{}).get('IsUnitModification') and a_['UnitId'] not in _rep],'no card left on a loadout-only unit')
ok(len([a_ for a_ in SAJ_.values() if a_ and a_.get('UnitId') in (64,351) and a_.get('SpecializationId')==5])==2,'US Airborne infantry has both Airborne and Airborne NGSW')
rec['split_cards_visible']={str(x):U[x]['HUDName'].strip() for x in _lost}
# ---------- 19. China balance patch (Osama 21 Nov 2026 18:2x PST, thread 1567745029781454889: Doc "China changes 9.4" 1uhNb7jt, "I have a list of new
# changes for you", "Balance patch"). All 37 lines; HJ-10 = 140 points (18:3x). Readings and rows: china_balance_094.py.
import china_balance_094;china_balance_094.apply(t,g,ok,rec)
# ---------- 20. Helicopter launcher layouts (Osama 21 Nov 2026 19:1x PST, thread 1567745029781454889: "Z-10 Fire support TY-90's should only have 2
# launchers (but 8 missiles) ... see if there are any launcher oddities"). Z-10 family Fire support and Z-21 Heavy anti-armor: same missiles, fewer and even
# launchers. Z-19 / Z-9WA (2-pylon Dauphin body) not changed: asked. See heli_launchers_094.py.
import heli_launchers_094;heli_launchers_094.apply(t,g,ok,rec)
# ---------- 21. Z-19 family and armed Z-9WAs on the AH-1W SuperCobra stand-in (Osama 21 Nov 2026 19:3x PST, thread 1567745029781454889: "Z-19 should
# just use the Cobra as its standin", "Z-9 and Z-19 that way we have more pylons, but just don't change the stats"). See donor_cobra_094.py.
import donor_cobra_094;donor_cobra_094.apply(t,g,ok,rec)
# ---------- 22. Infantry cover and damage (Osama 21 Nov 2026 19:08-19:43 PST, thread 1573561286803980289, "you can push this into the build" 19:51): tank
# guns, autocannons and HMGs x0.8 on anti-infantry rounds (0.5 / 0.2 / 0.1 steps), Ignore Cover 0, tank HEAT = HE, SPAAG main guns kept except JRVG-1.
# Buildings 30 % = game-config.json BuildingDamageFloor 0.3. See cover_damage_094.py and the Balance notes Doc 1if0iWzQ.
import cover_damage_094;cover_damage_094.apply(t,g,ok,rec,_heli)
# ---------- 23. China truck names (Osama 21 Nov 2026 20:57 PST, thread 1572407822849810463: "Let's make these recommended changes to the names of the cargo
# trucks"): Shaanxi SX2121 4x4 / SX2220 6x6 / SX2306 8x8 by the model each card shows; shown name only. See truck_names_094.py.
import truck_names_094;truck_names_094.apply(t,g,ok,rec)
# ---------- 24. Reservists (Osama 21 Nov 2026 21:2x PST, thread 1572407822849810463, a Chinese player: "这个义务兵我们称之为预备役"; "yeah we should
# update it"): 1166 Conscripts 义务兵 -> Reservists 预备役, 1213 Conscript Recon -> Reservist Recon; shown name only. See reserve_names_094.py.
import reserve_names_094;reserve_names_094.apply(t,g,ok,rec)
# ---------- 25. ZBD-251 air-droppable (Osama 21 Nov 2026 21:3x PST, thread 1572407822849810463: "ZBD-251 next patch should be air droppable"): its own
# mobility row IsAirDroppable True, as the BMD-4M / ZBD-03. See zbd251_airdrop_094.py.
import zbd251_airdrop_094;zbd251_airdrop_094.apply(t,g,ok,rec)
# ---------- 26. NLOS cruise missiles (Osama 21 Nov 2026 23:3x PST, thread 1567745029781454889, testing 0.9.5-dev.1: "The HJ-10 still doesn't fire",
# "the blood wolves NLOS still goes haywire after lazing"): HJ-10, QN-502, CTL-181 and CH-901 rounds LaserGuided False on the cruise path (the
# 13 Nov 0.8.0-dev.25 CTL-181 fix); HJ-10 launcher Type 81 -> 82 cruise launcher, vertical. See nlos_cruise_fix_095.py.
import nlos_cruise_fix_095;nlos_cruise_fix_095.apply(t,g,ok,rec)
# ---------- 27. Blue Dragon Japanese vehicles (Osama 21 Nov 2026 23:4x PST, thread 1573418243715113213: "I just installed a bunch of Japanese units,
# can you please add them to the units in our armory"): Type 89 FV, Type 87 AW, Type 93 Kin-SAM cards in spec 23 (Arsenal only). Their models and the
# Type 10 / Type 90 models + paint schemes are ASSETS (work/blue-dragon-models-20261122). See blue_dragon_jp.py.
import blue_dragon_jp;blue_dragon_jp.apply(t,g,ok,rec)
# ---------- 28. Blue Dragon: the rest of Shawn's folder as units (Osama 22 Nov 2026 00:3x PST, thread 1573418243715113213: "all of these models should
# be made into units"): F-2A, KF-21 Boramae, F-35B (JASDF), F-35B (ROKN), Type 19 in spec 23 (Arsenal only), copies of F-16C / F-16V / F-35B /
# PCL-181 with their loadout options. See blue_dragon_jp2.py.
import blue_dragon_jp2;blue_dragon_jp2.apply(t,g,ok,rec)
# ---------- ZTZ-99B (next patch, batch codex/batch/osama/ztz99b; Osama 22 Nov 2026 01:0x PST, thread 1572407822849810463): ZTZ-99A protection
# slot gets GL-6 APS +70 and LSDW + GL-6 APS +120 (APS row 82 overrides the LSDW defence, LSDW weapon kept); the two APS options show the ZTZ-99B
# model (FAModels models.json variants). See ztz99b_095.py.
import ztz99b_095;ztz99b_095.apply(t,g,ok,rec)
# ---------- ZBD-100 (Osama 22 Nov 2026, thread 1572407822849810463): new China unit, Type 100 model on a Bradley stand-in, ZBD-20 armour and
# drive (ZBD-20 no longer amphibious), 35 mm gun, 80 pts, APS +40, 8x CH-901 loadout. Merged for 0.9.5-dev.19 (Osama 22 Nov 02:50 "please add it"). See zbd100.py.
import zbd100;zbd100.apply(t,g,ok,rec)
# ---------- Turret weapon Order <= weapon count (Osama 22 Nov 2026 03:2x PST, thread 1567745029781454889: "Fix and test all of these issues"):
# the ZTZ-99A / ZTZ-99 Arsenal cards threw in RefundSystem.GetAmmoResupplyTime because the 12.7 mm 'mount 1' had its only weapon at Order 2.
# 30 turrets on 35 China units, Order 2 -> 1. See turret_order_0941.py.
import turret_order_0941;turret_order_0941.apply(t,g,ok,rec)
# ---------- New cards for new models (Osama 22 Nov 2026 11:xx PST, thread 1572407822849810463): ZTZ-59D in the Rocket Force Vehicles tab; Korea:
# K263 Vulcan (M163) and K200 KIFV (M113). See new_cards_1122.py.
import new_cards_1122;new_cards_1122.apply(t,g,ok,rec)
# ---------- Card names (Osama 22 Nov 2026 12:1x PST): ZBD-100 -> Type 100 CSV, ZBD-20 -> VN-17 (HUDName only). See rename_1122.py.
import rename_1122;rename_1122.apply(t,g,ok,rec)
# ---------- AR-2000 on a helicopter stand-in (Osama 22 Nov 2026 13:2x PST, thread 1573561286803980289; QQ sheet FA-041): Kiowa body, AKD-11 on the
# left and right pylons through a default loadout option, stats kept (launch refused and retried every frame on the Termit pylon). See ar2000_heli_095.py.
import ar2000_heli_095;ar2000_heli_095.apply(t,g,ok,rec)
# ---------- HQ-9 rework (Osama 22 Nov 2026 15:2x PST): HQ-9C card -> HQ-9B with a 4x HQ-9B / 8x HQ-9C (+50, PAC-3 MSE round at 1175) slot; HQ-9B card
# -> HQ-9A, semi-active. See hq9_rework_1122.py.
import hq9_rework_1122;hq9_rework_1122.apply(t,g,ok,rec)
# ---------- China infantry casualty order + weapon list order (Lateralus 22 Nov 2026 16:4x PST, thread 1572962048705429598: "queue both"):
# SquadMembers.DeathPriority (highest dies first; one keeper per squad at 1) on 498 rows and SquadWeapons.Order (card/HUD list only) on 452 rows,
# 136 China infantry units. See infantry_order_1122.py and docs/engine/infantry-casualty-and-weapon-order.md.
import infantry_order_1122;infantry_order_1122.apply(t,g,ok,rec)
# ---------- China infantry ammunition (Lateralus 22 Nov 2026 17:1x PST, thread 1572962048705429598): QCW-05 SMG 20 -> 160 per soldier, the MP5SD6
# value (KNT); QBU-191 60 -> 100. See infantry_ammo_1122.py.
import infantry_ammo_1122;infantry_ammo_1122.apply(t,g,ok,rec)
# ---------- Light Riflemen 5 PF-89; DXL-4 rate of fire 8 -> 6, OSV-96 6 -> 8 (Lateralus 22 Nov 2026 17:2x PST, thread 1572962048705429598).
# See infantry_1122b.py.
import infantry_1122b;infantry_1122b.apply(t,g,ok,rec)
# ---------- ZTQ-15 Recon / ZTL-191 Recon optics Good -> Very Good; PLAAF Snipers (1144) laser (Lateralus 22 Nov 2026 17:4x PST,
# thread 1572962048705429598). See recon_sniper_1122.py.
import recon_sniper_1122;recon_sniper_1122.apply(t,g,ok,rec)
# ---------- PRP-5G 35 -> 60 points (Lateralus 22 Nov 2026 17:5x PST, thread 1572962048705429598). See prices_1122.py.
import prices_1122;prices_1122.apply(t,g,ok,rec)
# ---------- HJ-16 ground only (Osama 22 Nov 2026 17:5x PST, thread 1567745029781454889: "They should all be ground only"). See hj16_ground_1122.py.
import hj16_ground_1122;hj16_ground_1122.apply(t,g,ok,rec)
# ---------- Vanilla icons on the HQ-9 cards and the HJ-10 NLOS loadout picture (Osama 22 Nov 2026 17:5x PST). See vanilla_icons_1122.py.
rec['_native_icons']={'ammo':{A[i].get('HUDIcon') for i in native['AmmunitionsJson'] if i in A},'weapons':{W[i].get('HUDIcon') for i in native['WeaponsJson'] if i in W}}
import vanilla_icons_1122;vanilla_icons_1122.apply(t,g,ok,rec)
rec.pop('_native_icons')
# ---------- Helicopter flares 10 -> 15 on Z-10K Recon, Z-10 Recon and Mi-8 Cargo (Lateralus 22 Nov 2026 19:4x PST, thread 1568104480459722894):
# their links move to the matching 15-flare rows; guard: every helicopter with flares has 15. See heli_flares_1122.py.
import heli_flares_1122;heli_flares_1122.apply(t,g,ok,rec)
# ---------- AKF-98A <-> KD-88 names swapped (Osama 23 Nov 2026; QQ FA-002/032). See akf98_kd88_names_1123.py.
import akf98_kd88_names_1123;akf98_kd88_names_1123.apply(t,g,ok,rec)
# ---------- ZBD-251: Type 100 CSV 40 mm CT gun, 75 -> 90 pts (Osama 23 Nov 2026). See zbd251_gun_1123.py.
import zbd251_gun_1123;zbd251_gun_1123.apply(t,g,ok,rec)
# ---------- F-35A and F-35C: 1x MAKO per weapon bay, exactly like the F-22 (Osama 23 Nov 2026 00:1x PST, thread 1567745029781454889). See mako_f35_1123.py.
import mako_f35_1123;mako_f35_1123.apply(t,g,ok,rec)
# ---------- PLARF planes renamed as drones: "J-x Drone 歼-x无人机", J-8D stays manned, J-7 -> J-7IIH (Osama 23 Nov 2026 00:2x-01:0x PST, thread 1567745029781454889). See rocket_drones_1123.py.
import rocket_drones_1123;rocket_drones_1123.apply(t,g,ok,rec)
# ---------- PL-15C removed: all become PL-15, +5 pts per swapped missile, "Heavy CAP (PL-15)", MD-22/FH-97A duplicates removed (Osama 23 Nov 2026 01:5x-02:0x PST,
# thread 1567745029781454889; Doc 1kNAPyBk0vK8DRY8JY3JhS3VXlJvAuWzoZUQKojZlgPA). See pl15c_to_pl15_1123.py.
import pl15c_to_pl15_1123;pl15c_to_pl15_1123.apply(t,g,ok,rec)
# ---------- J-8D health 20 -> 10, the same as J-7IIH, J-6W and J-5 (Osama 23 Nov 2026 12:5x PST, thread 1567745029781454889). See j8_health_1123.py.
import j8_health_1123;j8_health_1123.apply(t,g,ok,rec)
# ---------- MD-22: no stray 2x PL-12 in the gun slot; empty default mount + bay slots 3-4 empty on every loadout (Osama 23 Nov 2026 13:0x PST, thread 1567745029781454889). See md22_slots_1123.py.
import md22_slots_1123;md22_slots_1123.apply(t,g,ok,rec)
# ---------- J-10A card renamed J-10B (Osama 23 Nov 2026 14:2x PST, thread 1567745029781454889). See j10b_name_1123.py.
import j10b_name_1123;j10b_name_1123.apply(t,g,ok,rec)
# ---------- 0.9.6 model rework data, merged into main development (Osama 23 Nov 2026 13:1x: "I need you to give me the dev build with models");
# from branch codex/batch/osama/model-rework-096: France (Testing Preview) spec 24 (france_preview.py), US LRHW Dark Eagle (lrhw_1123.py),
# KF-21 Block 1 and US XQ-58A Valkyrie (c5_cards_1123.py). Their models come from work/model-rework-096/stage (asset args).
# France (Testing Preview) unloaded for now (Osama 23 Nov 14:0x: "please unload all the french models for now and lets keep the model build focused on blue dragons").
# France back (Osama 23 Nov 16:2x): EBRC Jaguar, Mirage 2000D, Leclerc XLR only, FA_FRANCE icon.
import france_preview;france_preview.apply(t,g,ok,rec)
# ---------- Eurocorp (preview): country 5 with France (spec 24, moved from the USA) and Germany (spec 25, no cards yet) (Osama 23 Nov 2026 16:4x PST,
# thread 1567745029781454889). See eurocorp_1123.py; layout runtime-qa/NationLayout.cs.
import eurocorp_1123;eurocorp_1123.apply(t,g,ok,rec)
# ---------- Germany (Preview) cards: Leopard 2A6, Puma, Marder 1A3 (Osama 23 Nov 2026 16:5x PST, thread "blue dragons"). See germany_cards_1123.py.
import germany_cards_1123;germany_cards_1123.apply(t,g,ok,rec)
import lrhw_1123;lrhw_1123.apply(t,g,ok,rec)
import c5_cards_1123;c5_cards_1123.apply(t,g,ok,rec)
# ---------- Thermobaric Assault PF-97 ammo corrected 3 -> 6 (Lateralus 23 Nov 2026 14:4x PST, thread 1568104480459722894): 3 carriers x 2.
# See thermobaric_pf97_1123.py.
import thermobaric_pf97_1123;thermobaric_pf97_1123.apply(t,g,ok,rec)
# ---------- Combat Engineers: Thermobaric Rocket loadout (unit 1162) armour 8 -> 10, 8 -> 7 men, HP 40 -> 35, QBZ-191 5 -> 4; smoke 1 on both loadouts (1156 4 -> 1)
# (Lateralus 23 Nov 2026 14:5x PST, thread 1568104480459722894). See thermobaric_breachers_1123.py.
import thermobaric_breachers_1123;thermobaric_breachers_1123.apply(t,g,ok,rec)
# ---------- Taishan Eagles smoke 4 -> 1 and armour 10 -> 8; Whistling Arrows armour 10 -> 8 (Lateralus 23 Nov 2026 15:1x PST, thread 1568104480459722894).
# See sf_recon_armor_1123.py.
import sf_recon_armor_1123;sf_recon_armor_1123.apply(t,g,ok,rec)
# ---------- ZBD-04 for the PLARF Rocket Conscript Force: ZBD-04A copy with BMP-3 base armour, transport for the 12 PLARF infantry cards
# (Osama 23 Nov 2026 15:1x PST, thread "blue dragons"). See zbd04_rf_1123.py.
import zbd04_rf_1123;zbd04_rf_1123.apply(t,g,ok,rec)
# ---------- PLA ZTZ-98 (Osama 23 Nov 2026 15:0x: Shawn's model, "we'll give it to the rocket force"): ZTZ-99 copy in spec 19. See ztz98_1123.py.
import ztz98_1123;ztz98_1123.apply(t,g,ok,rec)
# ---------- Rangers RRC Standoff +0 -> +5; laser for Taishan Eagles, Whistling Arrows, Sharp Swords, Mountain Leopards (Beijing Swords already has it)
# (Lateralus 23 Nov 2026 15:2x PST, thread 1568104480459722894). Existing rows only. See sf_laser_rangers_1123.py.
import sf_laser_rangers_1123;sf_laser_rangers_1123.apply(t,g,ok,rec)
# ---------- Blue Dragon K9 Thunder (K9 Kõu stats on the non-DLC M109A6 body) and K21 KNIFV (M2A3 copy) cards for Shawn's 23 Nov models
# (Osama 23 Nov 2026 15:3x PST, thread "blue dragons"). See blue_dragon_k9_k21_1123.py.
import blue_dragon_k9_k21_1123;blue_dragon_k9_k21_1123.apply(t,g,ok,rec)
# ---------- Thermobaric Assault (1209): QBS-09 2 -> 3, QBZ-191 7 -> 6, armour 6 -> 8, price 60 -> 70 (Lateralus 23 Nov 2026 15:3x PST,
# thread 1568104480459722894). See thermobaric_assault_1123.py.
import thermobaric_assault_1123;thermobaric_assault_1123.apply(t,g,ok,rec)
# ---------- Disposable launchers one per round: Thermobaric Assault 6 PF-97 = 6 carriers x 1 (Lateralus 23 Nov 2026 22:4x PST, thread
# 1572962048705429598). See disposable_launchers_1123.py; its check runs at the end.
import disposable_launchers_1123;disposable_launchers_1123.apply(t,g,ok,rec)
# ---------- China recon infantry stealth: card 2.5 at minimum, sniper teams (2-3 men with a QBU-10) card 3.0 (Lateralus 23 Nov 2026,
# thread 1568104480459722894). See recon_stealth_1123.py.
import recon_stealth_1123;recon_stealth_1123.apply(t,g,ok,rec)
# ---------- Blue Dragon test infantry: Korean and Japanese rifle squads, copies of US Mech. Riflemen with the rigged seller bodies (Osama 23 Nov 2026
# 17:3x PST, thread 1567745029781454889). See blue_dragon_infantry_1123.py; bodies work/bd-inf-20261123.
import blue_dragon_infantry_1123;blue_dragon_infantry_1123.apply(t,g,ok,rec)
# ---------- YJ-18 removed from the game: out of its spec and hidden in the Armory (Osama 23 Nov 2026 17:4x PST, thread 1567745029781454889).
# See yj18_removed_1123.py.
import yj18_removed_1123;yj18_removed_1123.apply(t,g,ok,rec)
# ---------- Baseline QBZ-191 uses the iron-sight icon (Osama 23 Nov 2026 17:5x PST, bugs thread 1573561286803980289: "we do have a qbz 191
# icone without the optic right? can we use that one for the baseline QBZ-191?"). After the KIAyuyu video review: the QBZ-191 (1.2 damage) and the
# QMK (1.5 damage, the scoped rifle) showed the same optic icon. QBZ-191 2003998 -> FA_PLA_WP_QBZ191_PLAIN (already used by the iron-sight rows
# 2014500/2014501); QMK 2019300 keeps FA_PLA_WP_QBZ191 (optic).
ok(W[2003998]['HUDName']=='QBZ-191' and W[2003998]['HUDIcon']=='FA_PLA_WP_QBZ191' and W[2019300]['HUDName']=='QMK' and W[2019300]['HUDIcon']=='FA_PLA_WP_QBZ191','QBZ-191 and QMK share the optic icon before')
ok(W[2014500]['HUDIcon']==W[2014501]['HUDIcon']=='FA_PLA_WP_QBZ191_PLAIN','iron-sight icon exists in the data')
g.put('WeaponsJson',2003998,{'HUDIcon':'FA_PLA_WP_QBZ191_PLAIN'})
ok(W[2003998]['HUDIcon']=='FA_PLA_WP_QBZ191_PLAIN' and W[2019300]['HUDIcon']=='FA_PLA_WP_QBZ191','baseline QBZ-191 plain icon, QMK optic icon')
rec['qbz191_plain_icon']={'weapon':2003998,'icon':'FA_PLA_WP_QBZ191_PLAIN','qmk_keeps':'FA_PLA_WP_QBZ191'}
# ---------- Type 19 removed (Osama 23 Nov 2026 18:0x PST, thread "blue dragons": "and remove the Type 19"). See type19_removed_1123.py.
import type19_removed_1123;type19_removed_1123.apply(t,g,ok,rec)
# ---------- China roster: VN20, VN-17, VT-5 (+Recon), ZTZ-59 and ZTZ-98 hidden but kept; ZTQ-15 Armored -> Motorized; Z-10K / Z-10U names swapped
# (Osama 23 Nov 2026 18:0x-18:1x PST, thread 1567745029781454889). See roster_1123b.py.
import roster_1123b;roster_1123b.apply(t,g,ok,rec)
# ---------- QBZ-95 -> 'QBZ-95-1', QBZ-03 -> 'QBZ-95' (icon), QJZ-89 Team (Armored) hidden (Osama 23 Nov 2026 18:2x-18:3x PST, thread
# 1567745029781454889). See qbz95_qjz89_1123.py.
import qbz95_qjz89_1123;qbz95_qjz89_1123.apply(t,g,ok,rec)
# ---------- China specialization names and explanations (Osama 23 Nov 2026 18:2x PST, bugs thread 1573561286803980289: "PLAGF Heavy Combined Arms
# Brigade", "PLARF Rocket/Reservist Force (should be Rocket force combined with Reservist Foce)", "PLAN Naval/Special Forces (PLAN AND SOF merged together.
# This does NOT mean PLAN special forces)", "PLAGF Medium Combined Arms Brigade (motorized)"; then "can you update the brigade explanation with these new
# explanations"). Only the English half of UIName and the UIDescription change; the internal Name stays (other scripts check it) and the Chinese half
# stays as it is until the QQ poll on the Chinese names (LangNames.cs shows one half per game language).
# QQ poll 23 Nov 18:3x (8 voters, work/qq-spec-names-20261123/tally.md); Osama 18:4x: 1 B 解放军空军, 2 A 陆军重型合成旅, 4 B 海军与特战部队 (Navy AND
# special operations forces), 5 A 陆军中型合成旅. 18:4x: 3 B 火箭军与预备役部队 (Rocket Force AND reserve forces).
_SP=t['SpecializationsJson']
_specs={17:('PLAAF Air Force 空军','PLAAF Air Force 解放军空军',None),
 18:('PLAGF Armored Force 陆军装甲兵','PLAGF Heavy Combined Arms Brigade 陆军重型合成旅',"A heavy combined arms brigade of the PLA Ground Force: China's heaviest tanks and tracked infantry fighting vehicles, backed by self-propelled artillery and mobile air defense. This firepower comes at the cost of having no fixed-wing aircraft."),
 19:('PLARF Rocket Conscript Force 火箭军','PLARF Rocket/Reservist Force 火箭军与预备役部队',"The PLA Rocket Force and the reservist force combined in one specialization. Reservist infantry and older tanks hold the line while the Rocket Force's ballistic missiles and long-range artillery strike deep into enemy territory. An aging fleet of jets provides the air cover."),
 20:('PLAN Special Forces 海军特种部队','PLAN Naval/Special Forces 海军与特战部队',"The PLA Navy and the special operations forces combined in one specialization (not the Navy's own special forces). Marines and elite special forces, supported by carrier aviation and long-range drones, strike from the sea and the air deep behind enemy lines."),
 21:('PLAGF Motorized 陆军摩托化部队','PLAGF Medium Combined Arms Brigade 陆军中型合成旅',"A medium combined arms brigade of the PLA Ground Force: fast wheeled vehicles carry a large infantry force, supported by mobile rocket artillery and air defense, to hit hard and keep moving.")}
for _i,(_old,_new,_desc) in _specs.items():
    ok(_SP[_i]['UIName']==_old,('spec name before',_i,_SP[_i]['UIName']))
    if _new!=_old or _desc:g.put('SpecializationsJson',_i,{'UIName':_new,**({'UIDescription':_desc} if _desc else {})})
    ok(_SP[_i]['UIName']==_new and (not _desc or _SP[_i]['UIDescription']==_desc),('spec name after',_i))
rec['china_spec_names']={i:_SP[i]['UIName'] for i in _specs}
# ---------- Chinese descriptions for the 5 China specs + 海军参谋部远域特种作战大队 (Osama 24 Nov 2026 11:0x PST, thread 1567745029781454889,
# community file work/loc-096-1124/0.9.6.txt). See china_spec_zh_1124.py.
import china_spec_zh_1124;china_spec_zh_1124.apply(t,g,ok,rec)
# ---------- Marine HJ-8H Team -> Marine HJ-12 Team (HJ-12 x4, 105 pts); Motorized GAM-102LR Team -> HJ-8H Team (HJ-8H x6, 65 pts) (Osama 23 Nov
# 2026 18:2x PST, thread 1567745029781454889). See hj_teams_1123.py.
import hj_teams_1123;hj_teams_1123.apply(t,g,ok,rec)
# ---------- US recon helicopters (Lateralus 23 Nov 2026 18:3x PST, thread 1572962048705429598). See recon_helis_us_1123.py.
import recon_helis_us_1123;recon_helis_us_1123.apply(t,g,ok,rec)
# ---------- Russian recon helicopters (Lateralus 23 Nov 2026 18:5x PST, thread 1572962048705429598). See recon_helis_ru_1123.py.
import recon_helis_ru_1123;recon_helis_ru_1123.apply(t,g,ok,rec)
# ---------- China recon helicopters (Lateralus 23 Nov 2026 19:0x PST, thread 1572962048705429598). See recon_helis_cn_1123.py.
import recon_helis_cn_1123;recon_helis_cn_1123.apply(t,g,ok,rec)
# Lateralus 23 Nov 19:5x: 'Mech. Riflemen MMG should get sprint back, everything else is fine'
import mech_mmg_sprint_1123;mech_mmg_sprint_1123.apply(t,g,ok,rec)
# ---------- HQ-17 hidden, not the HQ-17A (Osama 24 Nov 2026 01:1x PST, thread 1567745029781454889). Before the test spec. See hq17_removed_1124.py.
import hq17_removed_1124;hq17_removed_1124.apply(t,g,ok,rec)
# ---------- ZTL-191 Recon hidden, not the ZTL-191 (Osama 24 Nov 2026 02:1x PST, thread 1567745029781454889). Before the test spec. See ztl191_recon_removed_1124.py.
import ztl191_recon_removed_1124;ztl191_recon_removed_1124.apply(t,g,ok,rec)
# ---------- Base ZTZ-96 removed (its model can't ship; the ZTZ-96A stays) (Osama 24 Nov 2026 03:0x PST, thread 1567745029781454889). Before the
# test spec. See ztz96_removed_1124.py.
import ztz96_removed_1124;ztz96_removed_1124.apply(t,g,ok,rec)
# ---------- ZBD-04 out of the Rocket Force: its 12 PLARF transport links go, unit hidden (Osama 24 Nov 2026 03:1x PST, thread 1567745029781454889).
# Before the test spec. See zbd04_rf_removed_1124.py.
import zbd04_rf_removed_1124;zbd04_rf_removed_1124.apply(t,g,ok,rec)
# ---------- China hidden-units test spec 26, off unless UserData/FreedomArrow/test-spec.json switches it on (Osama 23 Nov 2026 18:5x PST,
# thread 1567745029781454889). See test_specs_1123.py and runtime-qa/TestSpec.cs.
import test_specs_1123;test_specs_1123.apply(t,g,ok,rec)
# ---------- ZTQ-15 Light air-droppable (Osama 23 Nov 2026 19:5x PST, thread 1567745029781454889). See ztq15_light_airdrop_1123.py.
import ztq15_light_airdrop_1123;ztq15_light_airdrop_1123.apply(t,g,ok,rec)
# ---------- FH-97A (and the model build's XQ-58A) as UCAVs: 10 HP, no afterburner (Osama 23 Nov 2026 20:3x PST, thread 1567745029781454889).
# See ucav_fh97_xq58_1123.py.
import ucav_fh97_xq58_1123;ucav_fh97_xq58_1123.apply(t,g,ok,rec)
# ---------- X-47B to the Marines (Osama 23 Nov 2026 20:4x PST, thread 1567745029781454889). See x47b_marines_1123.py.
import x47b_marines_1123;x47b_marines_1123.apply(t,g,ok,rec)
# ---------- UCAVs get flares (Osama 23 Nov 2026 20:4x PST, thread 1567745029781454889). See ucav_flares_1123.py.
import ucav_flares_1123;ucav_flares_1123.apply(t,g,ok,rec)
# ---------- X-47B: Air tab, plane optics, ECM 45% + flares (Osama 23 Nov 2026 22:0x PST, thread 1567745029781454889). See x47b_air_tab_1123.py.
import x47b_air_tab_1123;x47b_air_tab_1123.apply(t,g,ok,rec)
# ---------- X-47B bay prices: AIM-120 +15, AIM-260 +40 per bay (Osama 23 Nov 2026 22:1x PST, thread 1567745029781454889). See x47b_bay_prices_1123.py.
import x47b_bay_prices_1123;x47b_bay_prices_1123.apply(t,g,ok,rec)
# ---------- VN-3 (airborne, Kord clone) and ZSL-191 (motorized, ZSL-92 family clone) transports for the MarkII_ China models (Osama 23 Nov 2026
# 20:4x PST, thread "blue dragons"). MODEL BUILD ONLY. See mk_china_1123.py.
import mk_china_1123;mk_china_1123.apply(t,g,ok,rec)
# ---------- QBZ rounds read '5.8 mm ammunition' (Osama 23 Nov 2026 22:4x PST, thread 1567745029781454889). See qbz_58_ammo_1123.py.
import qbz_58_ammo_1123;qbz_58_ammo_1123.apply(t,g,ok,rec)
# ---------- Weapons Squad 火力班: one QJZ-171, 45 -> 60 pts (Osama 23 Nov 2026 21:3x PST, thread 1567745029781454889). See weapons_squad_1123.py.
import weapons_squad_1123;weapons_squad_1123.apply(t,g,ok,rec)
# ---------- Rafale C (France preview) + Eurofighter Typhoon (Germany preview) set-piece jets (Osama 23 Nov 2026 20:1x PST, thread "China cosmetic
# work"). Last, so their new unit ids follow every existing card. See euro_jets_1123.py.
import euro_jets_1123;euro_jets_1123.apply(t,g,ok,rec)
# ---------- PLA ZBL-08 Recon (ZZC-07), MarkII_ model (Osama 23 Nov 2026 21:3x PST, thread "China cosmetic work"). See zbl08_recon_1123.py.
import zbl08_recon_1123;zbl08_recon_1123.apply(t,g,ok,rec)
# ---------- PLA PLZ-25 (MarkII_ model) in the navy spec (Osama 23 Nov 2026 21:5x PST, thread "China cosmetic work"). See plz25_navy_1123.py.
import plz25_navy_1123;plz25_navy_1123.apply(t,g,ok,rec)
# ---------- VN-3: 30 pts with the 2A72, +10 HJ-73D option; Kord and Spitsa options removed (Osama 23 Nov 2026 21:4x PST, thread
# 1567745029781454889). MODEL BUILD ONLY (the VN-3 is from mk_china_1123.py). See vn3_loadout_1123.py.
import vn3_loadout_1123;vn3_loadout_1123.apply(t,g,ok,rec)
# ---------- ZSL-191: 30 pts, ZBL-191 armour (12 HP), MG only (Osama 23 Nov 2026 21:5x PST, thread 1567745029781454889). MODEL BUILD ONLY.
# See zsl191_stats_1123.py.
import zsl191_stats_1123;zsl191_stats_1123.apply(t,g,ok,rec)
# ---------- PLZ-10 (Armored Force): PLA PLZ-25 (Vena clone) copy, after plz25_navy_1123 (Osama 23 Nov 2026 22:1x PST, thread "blue dragons").
# MODEL BUILD ONLY. See mk_mortars_1123.py.
import mk_mortars_1123;mk_mortars_1123.apply(t,g,ok,rec)
# ---------- PLA ZRZ-100 UGV in PLAN Special Forces: Uran-9 copy with QJC-88 12.7 mm, 2x HJ-16, 2x ABZ-13 (Osama 23 Nov 2026 22:2x PST, thread
# "blue dragons"). MODEL BUILD ONLY. See zrz100_1123.py.
import zrz100_1123;zrz100_1123.apply(t,g,ok,rec)
# ---------- ZTD-05 = amphibious M10 Booker copy in PLAN Naval/SF (Osama 23 Nov 2026 22:2x PST, thread 1567745029781454889). MODEL BUILD ONLY.
# Last, so its new unit id follows every existing card. See ztd05_booker_1123.py.
import ztd05_booker_1123;ztd05_booker_1123.apply(t,g,ok,rec)
# ---------- ZSD-05 = amphibious 8-seat AMPV transport for PLAN infantry (Osama 23 Nov 2026 22:3x PST, thread 1567745029781454889). MODEL BUILD ONLY.
# Last, so its new unit id follows every existing card. See zsd05_ampv_1123.py.
import zsd05_ampv_1123;zsd05_ampv_1123.apply(t,g,ok,rec)
# ---------- ZBD-05 = ZSD-05 with the autocannon, +10 HJ-73D (Osama 23 Nov 2026 22:3x PST, thread 1567745029781454889). MODEL BUILD ONLY.
# See zbd05_ifv_1123.py.
import zbd05_ifv_1123;zbd05_ifv_1123.apply(t,g,ok,rec)
# ---------- Chinese weapon / round / loadout names on ZTD-05, ZSD-05, ZBD-05, VN-3 (Osama 23 Nov 2026 22:4x PST, thread 1567745029781454889).
# MODEL BUILD ONLY. See sinicize_1123.py.
import sinicize_1123;sinicize_1123.apply(t,g,ok,rec)
# ---------- No HJ-12 / APS / reactive armour loadouts on ZSD-05, ZBD-05, ZTD-05 (Osama 23 Nov 2026 22:4x PST, thread 1567745029781454889).
# MODEL BUILD ONLY. See plan_trim_options_1123.py.
import plan_trim_options_1123;plan_trim_options_1123.apply(t,g,ok,rec)
# ---------- ZRZ-100: turret via a default loadout option (it had no weapons), QJY-201 + 2x ABZ-13 + 2x HJ-16, 45 pts, 90 road / 20 reverse
# (Osama 24 Nov 2026 00:5x PST, thread 1567745029781454889). MODEL BUILD ONLY. See zrz100_fix_1123.py.
import zrz100_fix_1123;zrz100_fix_1123.apply(t,g,ok,rec)
# ---------- Infantry launcher batch: SRAW MPV, hybrid ignore cover, Bur, Thermobaric Assault, engineer loadouts, Shturmoviki (Lateralus 24 Nov 2026
# 11:3x PST, thread 1572962048705429598). See infantry_launchers_1124.py.
import infantry_launchers_1124;infantry_launchers_1124.apply(t,g,ok,rec)
# ---------- Type 100 CSV loadouts: one four-way swap slot (APS kept with CH-901) and own rows for the transport copies (Osama 24 Nov 2026 00:1x PST,
# bugs thread 1573561286803980289, "make the fix"; MODEL BUILD: needs the 6 new models.json names from work/model-rework-096/stage.py). See type100_fix_1124.py.
import type100_fix_1124;type100_fix_1124.apply(t,g,ok,rec)
# ---------- Type 100 CSV transport only: the recon card goes (Osama 24 Nov 2026 01:0x PST, thread 1567745029781454889). See type100_transport_only_1124.py.
import type100_transport_only_1124;type100_transport_only_1124.apply(t,g,ok,rec)
# ---------- Type 100 CSV 40 mm CT: 2A91 57 mm sound, effects and rate of fire, own damage/pen/range (Osama 24 Nov 2026 01:3x PST, bugs thread
# 1573561286803980289). See type100_2a91_1124.py.
import type100_2a91_1124;type100_2a91_1124.apply(t,g,ok,rec)
# ---------- Type 100 CH-901 loadout rows in the base tab + CH-901 +60 / CH-901+APS +100 (Osama 24 Nov 2026 23:4x PST, bugs thread
# 1573561286803980289). See type100_cat_price_1124.py.
import type100_cat_price_1124;type100_cat_price_1124.apply(t,g,ok,rec)
# ---------- PLAAF infantry air-droppable (SmallWD report, Osama 24 Nov 2026 01:3x PST, bugs thread 1573561286803980289). See plaaf_para_1124.py.
import plaaf_para_1124;plaaf_para_1124.apply(t,g,ok,rec)
# ---------- Chinese bug sheet FA-081/082/084/085 answers (Osama 23 Nov 2026 23:2x PST, bugs thread 1573561286803980289). See qq_sheet_fixes_1123.py.
import qq_sheet_fixes_1123;qq_sheet_fixes_1123.apply(t,g,ok,rec)
# ---------- Falcons: QJZ-171 -> QJY-201, QBU-10 -> QBU-201 (M40A5 stat clone, own icon) (Osama 24 Nov 2026 02:2x PST, thread 1567745029781454889).
# See falcons_weapons_1124.py.
import falcons_weapons_1124;falcons_weapons_1124.apply(t,g,ok,rec)
# ---------- Marine Recon = Force Recon pattern: QTS-11 out, 2 x QBZ-192 + QLG-10A, 2 x QBU-191, death priorities as Force Recon (Osama 24 Nov 2026
# 02:3x PST, thread 1567745029781454889). See marine_recon_1124.py.
import marine_recon_1124;marine_recon_1124.apply(t,g,ok,rec)
# ---------- After 0.9.6: PGL-625 gun damage 4.9 -> 3.5 (QQ FA-101) and the LSDW laser pulse ignores armour (QQ FA-098) (Osama 24 Nov 2026 10:5x PST,
# thread 1567745029781454889). See pgl625_lsdw_1124.py.
import pgl625_lsdw_1124;pgl625_lsdw_1124.apply(t,g,ok,rec)
# ---------- J-5 Drone and J-6W Drone +20 pts (Osama 24 Nov 2026 11:3x PST, thread 1567745029781454889). See j5_j6_price_1124.py.
import j5_j6_price_1124;j5_j6_price_1124.apply(t,g,ok,rec)
# ---------- DF-31A nuclear warhead resupply time 600 -> 6000 (Osama 24 Nov 2026 11:4x PST, thread 1567745029781454889). See df31a_resupply_1124.py.
import df31a_resupply_1124;df31a_resupply_1124.apply(t,g,ok,rec)
# ---------- PF-98 Team (PLARF): HE ignore cover 25% -> 0, AT round range 800 -> 600 m (Osama 24 Nov 2026 11:4x PST, thread
# 1567745029781454889). See pf98_team_1124.py.
import pf98_team_1124;pf98_team_1124.apply(t,g,ok,rec)
# ---------- J-11BHG gets the J-16's Heavy CAP loadout, 175 pts (Osama 24 Nov 2026 11:5x PST, thread 1567745029781454889). See j11bhg_heavy_cap_1124.py.
import j11bhg_heavy_cap_1124;j11bhg_heavy_cap_1124.apply(t,g,ok,rec)
# ---------- Blue Dragon + Euro preview weapons and rounds marked '[TEST] ' (Osama 23 Nov 2026 23:5x PST, thread "China cosmetic work"). LAST.
# See test_weapon_names_1123.py.
import test_weapon_names_1123;test_weapon_names_1123.apply(t,g,ok,rec)
# ---------- (Unit cards English only + guard, 8add5fcd, withdrawn 24 Nov 01:0x: Osama "English and Chinese are fine" about the 42 bilingual
# China infantry cards. They keep "English 中文" as since 0.9.4. The J-5 / J-6W drone cards stay English only, rocket_drones_1123.py.)
# ---------- PLA ZZC-06 (ZBD-04A Recon copy without the 100 mm gun, 45 pts) replaces the ZBD-04A Recon in the Heavy Combined Arms Brigade
# (Osama 24 Nov 2026 01:1x-01:23 PST, threads "China cosmetic work" + "blue dragons"). See zzc06_recon_1124.py.
import zzc06_recon_1124;zzc06_recon_1124.apply(t,g,ok,rec)
# ---------- China vehicle card pictures from Osama's Armory shots (24 Nov 2026 00:5x PST, thread "China cosmetic work"). After the ZZC-06 card
# (its picture, Osama 24 Nov 03:1x). See card_portraits_1124.py.
import card_portraits_1124;card_portraits_1124.apply(t,g,ok,rec)
# ---------- ZTZ-96B front armour = ZTZ-96A, 220 -> 195 pts (Osama 24 Nov 2026 01:25 PST, thread "blue dragons", "96B not 99B"). See ztz96b_1124.py.
import ztz96b_1124;ztz96b_1124.apply(t,g,ok,rec)
# ---------- VN-3 air-droppable (Osama 24 Nov 2026 01:2x PST, thread "China cosmetic work"). See vn3_airdrop_1124.py.
import vn3_airdrop_1124;vn3_airdrop_1124.apply(t,g,ok,rec)
# ---------- China vehicle unit icons (card silhouettes) rendered from their own models (Osama 24 Nov 2026 01:1x PST, thread "China cosmetic
# work": "where are the unit icons"). See card_icons_1124.py.
import card_icons_1124;card_icons_1124.apply(t,g,ok,rec)
# ---------- ZTZ-59D1 removed (Osama 24 Nov 2026 01:1x PST, thread "blue dragons"). Last, after the test-spec section. See ztz59d1_removed_1124.py.
import ztz59d1_removed_1124;ztz59d1_removed_1124.apply(t,g,ok,rec)
# ---------- QBU-10 weapon icon from Osama's photo (24 Nov 2026 02:0x PST, thread "blue dragons"). See qbu10_icon_1124.py.
import qbu10_icon_1124;qbu10_icon_1124.apply(t,g,ok,rec)
# ---------- QCW-05 -> QCQ-171, cosmetic only: name, icon, 9x19 mm round name (Osama 24 Nov 2026 02:1x PST, thread "blue dragons"). See qcq171_1124.py.
import qcq171_1124;qcq171_1124.apply(t,g,ok,rec)
# ---------- France / Germany preview specs: battlegroup size 0 (Osama 24 Nov 2026 02:0x PST, thread "China cosmetic work"). See euro_bg_zero_1124.py.
import euro_bg_zero_1124;euro_bg_zero_1124.apply(t,g,ok,rec)
# ---------- QJB-201 weapon icon from Osama's photo (24 Nov 2026 02:3x PST, thread "China cosmetic work"). See qjb201_icon_1124.py.
import qjb201_icon_1124;qjb201_icon_1124.apply(t,g,ok,rec)
# ---------- Thunder Gods kit: 3 QCQ-171, 1 QJS-161 (Osama 24 Nov 2026 02:4x PST, thread "China cosmetic work"). See thunder_gods_1124.py.
import thunder_gods_1124;thunder_gods_1124.apply(t,g,ok,rec)
# ---------- Euro set 2 (Osama 24 Nov 2026 11:1x PST, thread "blue dragons"): 7 Germany + 2 France preview cards, US MaxxPro MRAP transport. Last. See euro_set_1124.py.
import euro_set_1124;euro_set_1124.apply(t,g,ok,rec)
# ---------- Lynx airborne family stat cards: 9 cards + 2 transports in the airborne spec 17 (Osama 24 Nov 2026 16:0x PST, thread "blue dragons"). See lynx_cards_1124.py.
import lynx_cards_1124;lynx_cards_1124.apply(t,g,ok,rec)
# ---------- Delta Force: base 95, Close Quarters default +0, Standoff +5 = 100 (Lateralus 24 Nov 2026 14:5x PST, thread 1572962048705429598).
# See delta_force_1124.py.
import delta_force_1124;delta_force_1124.apply(t,g,ok,rec)
# ---------- Air-launched HJ-10 shown as AKD-10 on helicopters + Wing Loong (Osama 24 Nov 2026 16:0x PST, thread "China cosmetic work").
# Names only. See akd10_names_1124.py.
import akd10_names_1124;akd10_names_1124.apply(t,g,ok,rec)
# Assaultmen SRAW A creates new unit/weapon/round/option rows: keep it LAST so no row created above changes its id (saved decks keep units by id).
# ---------- Assaultmen SRAW A (new anti-tank SRAW, 140mm HEAT top attack) / B (SRAW MPV) card; Assaultmen SMAW loses its loadout slot
# (Lateralus 24 Nov 2026 12:5x/13:2x, thread 1572962048705429598). See sraw_split_1124.py.
# ---------- NLOS missiles act like vanilla cruise missiles (Osama 24 Nov 2026 17:2x PST, bugs thread 1573561286803980289). See nlos_cruise_1124.py.
import nlos_cruise_1124;nlos_cruise_1124.apply(t,g,ok,rec)
import sraw_split_1124;sraw_split_1124.apply(t,g,ok,rec)
# ---------- Lynx placeholder cards for the four received models with no card (Osama 24 Nov 2026 17:5x, bugs thread 1573561286803980289: "please make
# sure all models have a unit entry so I can at least see"). After the SRAW split so no earlier unit id moves. See lynx_cards_1124.py CARDS_EXTRA.
lynx_cards_1124.apply_extra(t,g,ok,rec)
# ---------- SHORAD radar split (Lateralus 24 Nov 2026 15:5x-16:4x PST, thread 1568104480459722894): SA SHORAD rows 58/60/62 Low range + optics
# 1.25 -> 1.5; gun/IR units on new IR SHORAD rows (range 1.25, optics 1.5); IR rounds of SA units get compensated copies; option B burn times;
# helicopters stay x1.25; radar icon labels. Adds ability/ammo rows: after the SRAW A unit so its ids stay. See lateralus/shorad_radar_1124.py.
# FB-10 = AMRAAM stat clone (Lateralus 24 Nov 2026 18:4x PST); runs BEFORE the SHORAD split so the PGL-625 / Lynx 66 SPAAG count as radar-guided (SA)
# and the FB-10 takes the AMRAAM burn there (Lateralus 18:5x 'queue it': China radar proposal).
import fb10_amraam_1124;print('FB-10',fb10_amraam_1124.apply(t,g,ok,rec,_heli)['changed'])
import shorad_radar_1124;_sr=shorad_radar_1124.apply(t,g,ok,rec,_HR,_heli)
_heli['radar']=_HR.contract(t)['radar'];_heli['ammo'].update({str(k):v for k,v in _sr['heli_ammo'].items()})
ok(sum(1 for r in _heli['radar'] if r.get('label'))>=3,'radar groups with an icon label')
# ---------- Per-weapon radar use (Lateralus 24 Nov 2026 22:2x 'Build it'): IR rounds (except AIM-9) and the Fletcher get no radar range bonus; the card
# shows a radar trait icon on weapons that use it. Lists in helicopter-range.json. See lateralus/radar_weapons_1124.py.
import radar_weapons_1124;print('RADAR WEAPONS',radar_weapons_1124.apply(t,ok,rec,_heli)['exempt'])
print('SHORAD RADAR',{k:_sr[k] for k in ('ir_rows','china_rows','ir_round_copies','heli_ammo')},[(r['abilities'],r.get('label'),r['lowAltRange'],r['lowAltOptics'],r['helicopterRangeMultiplier'],r['helicopterOpticsMultiplier']) for r in _heli['radar']])
# ---------- FK-3000 card (FK-2000 copy) + PCL-181 in the Medium CAB (Osama 24 Nov 2026 17:2x/18:0x PST, thread "China cosmetic work").
# Creates rows: after every other row-creating section. See fk3000_pcl181_1124.py.
import fk3000_pcl181_1124;fk3000_pcl181_1124.apply(t,g,ok,rec)
# ---------- Combat Engineers unit icon (Osama 24 Nov 2026 19:1x PST, #Website: "turn it into a unit icon and then add it"). See engineer_icon_1124.py.
import engineer_icon_1124;engineer_icon_1124.apply(t,g,ok,rec)
# ---------- Lynx family rework (Osama 24 Nov 2026 19:15 PST, thread 1567745029781454889): renames, 4 cards hidden, ammo cuts, Lynx Laser weapon,
# SPAAG without radar (QW-2), Rapid-Fire Gun HJ-8H, Recon optics, Troop Carrier 9 seats. Creates rows: after every other row-creating section, so no
# earlier id moves. See lynx_rework_1124.py.
import lynx_rework_1124;lynx_rework_1124.apply(t,g,ok,rec)
# ---------- Blue Dragon / Eurocorp previews (Osama 24 Nov 2026 21:2x PST: "see the spec and look around ... don't want people to click on it and see the
# stats. Hide the K-1's too"): K1 / K1A1 to the US test spec; stat cards hidden by PreviewCards.cs. Changes rows only. See preview_specs_1124.py.
import preview_specs_1124;preview_specs_1124.apply(t,g,ok,rec)
# ---------- Air speed (Lateralus 15 Dec) and existing prices (Osama 24 Nov).
import air_hypersonic_600_1124
air_hypersonic_600_1124.apply(t,g,ok,rec)
# ---------- ZBD-03 x2 hidden for now, ZSD-89A out of Airborne (Osama 24 Nov 2026 23:2x PST, thread "China cosmetic work"). Removes rows only.
# See zbd03_zsd89a_hidden_1124.py.
import zbd03_zsd89a_hidden_1124;zbd03_zsd89a_hidden_1124.apply(t,g,ok,rec)
# ---------- Lynx SPAAG gun 7 damage/s (Osama 24 Nov 2026 23:4x PST, thread "China cosmetic work"). Changes one row. See lynx_spaag_dps_1124.py.
import lynx_spaag_dps_1124;lynx_spaag_dps_1124.apply(t,g,ok,rec)
# ---------- QTS-11 grenade launcher under-barrel (Osama 25 Nov 2026 00:0x PST, thread "blue dragons": a second QTS-11 on every soldier's back).
# Changes IsUnderbarrel only. See qts11_underbarrel_1124.py.
import qts11_underbarrel_1124;qts11_underbarrel_1124.apply(t,g,ok,rec)
# ---------- Lynx unit icons; Lynx Laser weapon "50 kW laser" (Osama 25 Nov 2026 00:1x PST, thread "China cosmetic work"). Creates one weapon row.
# See lynx_icons_1125.py.
import lynx_icons_1125;lynx_icons_1125.apply(t,g,ok,rec)
# ---------- Lynx IFV (Type 100 40 mm CT, 65 pts, no supplies), new Lynx ATV (Troop Carrier with 7 seats), Lynx icons (Osama 25 Nov 2026 00:1x-00:2x
# PST, thread "China cosmetic work"). Creates rows. See lynx_ifv_atv_1125.py.
import lynx_ifv_atv_1125;lynx_ifv_atv_1125.apply(t,g,ok,rec)
# ---------- PF-98 tripod crewed like the SPG-9 (Osama 25 Nov 2026 00:3x PST, thread "blue dragons"). Changes ModelFileName on 2016259 only.
# See pf98_tripod_spg9_1125.py.
import pf98_tripod_spg9_1125;pf98_tripod_spg9_1125.apply(t,g,ok,rec)
# ---------- HQ-7B and PLL-05 to the Medium CAB, CSK-131 9 seats (Osama 25 Nov 2026 00:3x PST, thread "China cosmetic work"). Changes rows only.
# See medcab_moves_1125.py.
import medcab_moves_1125;medcab_moves_1125.apply(t,g,ok,rec)
# ---------- QN-202: Javelin model, 7 damage, 70 mm penetration, 18 rounds (Osama 25 Nov 2026 00:4x PST, thread "blue dragons").
# See qn202_javelin_1125.py.
import qn202_javelin_1125;qn202_javelin_1125.apply(t,g,ok,rec)
# ---------- ZTD-05: the ZTL-11's 105 mm gun-launched missile, 8 rounds (Osama 25 Nov 2026 00:5x PST, thread 1567745029781454889).
# See ztd05_glatgm_1125.py.
import ztd05_glatgm_1125;ztd05_glatgm_1125.apply(t,g,ok,rec)
# ---------- ZBD-05 and VN-3 loadout options showed vanilla icons (Osama 25 Nov 2026 01:1x PST). See option_icon_overrides_1125.py.
import option_icon_overrides_1125;option_icon_overrides_1125.apply(t,g,ok,rec)
# ---------- Lynx Troop Carrier: Unarmed default + HMG / AGL options +5 (Osama 25 Nov 01:5x), Lynx ATV retired (01:1x). See lynx_tc_unarmed_1125.py.
import lynx_tc_unarmed_1125;lynx_tc_unarmed_1125.apply(t,g,ok,rec)
# ---------- Lynx NLOS, CSK-131 out of Airborne, Lynx Laser APS symbol (Osama 25 Nov 2026 01:4x-01:5x PST). See lynx_nlos_csk_1125.py.
import lynx_nlos_csk_1125;lynx_nlos_csk_1125.apply(t,g,ok,rec)
# ---------- Audit fixes after dev.11: Lynx NLOS on the CTL-181's Tigr body and mount (it was hidden), Lynx Cargo 2500 (Osama 25 Nov 2026). See lynx_nlos_body_1125.py.
import lynx_nlos_body_1125;lynx_nlos_body_1125.apply(t,g,ok,rec)
# ---------- Lynx Cargo icon from its own model, crewman removed (Osama 25 Nov 2026 10:0x: "lynx cargo make icon (try to remove the person)").
# See lynx_cargo_icon_1125.py.
import lynx_cargo_icon_1125;lynx_cargo_icon_1125.apply(t,g,ok,rec)
# ---------- ZSD-89A out of PLAN Naval/Special Forces (Osama 25 Nov 2026 01:5x PST). See zsd89a_plan_removed_1125.py.
import zsd89a_plan_removed_1125;zsd89a_plan_removed_1125.apply(t,g,ok,rec)
# ---------- VN-3 30 -> 35 pts (Osama 25 Nov 2026 01:5x PST). See vn3_cost_1125.py.
import vn3_cost_1125;vn3_cost_1125.apply(t,g,ok,rec)
# ---------- Falcons: 4 QMK, the QJY-201 gunner's own gun (Osama 25 Nov 2026 02:3x PST). See falcons_qjy_1125.py.
import falcons_qjy_1125;falcons_qjy_1125.apply(t,g,ok,rec)
# ---------- Lynx Howitzer 80 pts / 3600 m / Hawkeye dispersion / 40 kg; Lynx 120 mm Mortar 8 smoke, 65 pts (Osama 25 Nov 2026 03:1x PST).
# See lynx_arty_1125.py. Creates rows: before the test-spec check, which stays last among the spec sections.
import lynx_arty_1125;lynx_arty_1125.apply(t,g,ok,rec)
# ---------- Lynx 81 mm Mortar: Hawkeye MWS range and dispersion, 60 pts (Osama 25 Nov 2026 03:2x PST). See lynx_m81_1125.py.
import lynx_m81_1125;lynx_m81_1125.apply(t,g,ok,rec)
# ---------- Lynx MRL: one 12-rocket salvo, 24 rockets, 2800 m, HE base + smoke-only loadout +20 (Osama 25 Nov 2026 03:2x PST). See lynx_mrl_1125.py.
import lynx_mrl_1125;lynx_mrl_1125.apply(t,g,ok,rec)
# ---------- ZBD-251 for every Airborne team (Osama 25 Nov 2026 10:0x PST). See zbd251_airborne_1125.py.
import zbd251_airborne_1125;zbd251_airborne_1125.apply(t,g,ok,rec)
# ---------- FK-3000 into the hidden China test spec 26 (Osama 25 Nov 2026 11:4x PST). See fk3000_hidden_1125.py.
# Restored 25 Nov 14:1x (Osama "Make sure glass is tinted and we can add to the release candidate"): Shawn's fixed model (work/fk3000-shawn-1125)
# replaces the tipped-cab one, so the card is back in Medium CAB and in the Armory.
#import fk3000_hidden_1125;fk3000_hidden_1125.apply(t,g,ok,rec)
# ---------- KF51, KF41, Gepard, MAN HX77, VAB preview cards hidden, models held back (Osama 25 Nov 2026 11:4x PST). See euro_held_1125.py.
import euro_held_1125;euro_held_1125.apply(t,g,ok,rec,V)   # V: KF51/KF41/Gepard/HX77 stay in dev builds (Osama 4 Dec)
# ---------- No shown card in the hidden test specs: PCL-181 out of spec 26 (Osama 25 Nov 2026 03:0x PST). See test_spec_visible_1125.py.
import test_spec_visible_1125;test_spec_visible_1125.apply(t,g,ok,rec)
# ---------- ZBD-05 family swims at 50 (Osama 25 Nov 2026 01:2x PST, thread "China cosmetic work"). May add mobility rows. See zbd05_swim_1125.py.
import zbd05_swim_1125;zbd05_swim_1125.apply(t,g,ok,rec)
# ---------- QQ sheet fixes: QBU-203 name, ZBD-86 Recon card out, CSK-181 transport = CTL-181 with a QJZ-89 RWS (Osama 25 Nov 2026 03:4x PST,
# bugs thread 1573561286803980289). See qq_fixes_1125.py.
import qq_fixes_1125;qq_fixes_1125.apply(t,g,ok,rec)
# ---------- HJ-10 NLOS range = HJ-10 FNF (1600 m) (Osama 25 Nov 2026 10:1x PST, bugs thread). See hj10_nlos_range_1125.py.
import hj10_nlos_range_1125;hj10_nlos_range_1125.apply(t,g,ok,rec)
# ---------- Every APS 2 charges (Osama 25 Nov 2026 12:1x PST, bugs thread; replaces the FEP-only fep_aps_1125.py). See aps_two_charges_1125.py.
import aps_two_charges_1125;aps_two_charges_1125.apply(t,g,ok,rec)
# ---------- ZTZ-99 LSDW +60; LSDW pulse stress 80 -> 70 (Osama 25 Nov 2026 12:2x PST, bugs thread). See ztz99_lsdw_1125.py.
import ztz99_lsdw_1125;ztz99_lsdw_1125.apply(t,g,ok,rec)
# ---------- Thunder Gods second QJS-161 (Osama 25 Nov 2026 18:2x PST, bugs thread). See thunder_gods_qjs2_1125.py.
import thunder_gods_qjs2_1125;thunder_gods_qjs2_1125.apply(t,g,ok,rec)
# ---------- PAP Snow Leopards: one QCQ-171 -> QBS-09 (Osama 25 Nov 2026 18:3x PST, bugs thread). See snow_leopards_qbs_1125.py.
import snow_leopards_qbs_1125;snow_leopards_qbs_1125.apply(t,g,ok,rec)
# ---------- XM25 Punisher shown as the MTL-30, new icon (Osama 25 Nov 2026 19:4x PST, bugs thread). See mtl30_1125.py.
import mtl30_1125;mtl30_1125.apply(t,g,ok,rec)
# ---------- PGL-625 main gun 7 damage/s (Osama 25 Nov 2026 23:0x PST, bugs thread). See pgl625_dps_1125.py.
import pgl625_dps_1125;pgl625_dps_1125.apply(t,g,ok,rec)
# ---------- PGZ-95 QW-2 on the guns' turret, slot 0 (Osama 26 Nov 2026 10:5x PST, bugs thread). See pgz95_missiles_1126.py.
import pgz95_missiles_1126;pgz95_missiles_1126.apply(t,g,ok,rec)
# ---------- M-ATV Javelin smoke x1 (Osama 26 Nov 2026 13:4x PST, bugs thread). See matv_javelin_smoke_1126.py.
import matv_javelin_smoke_1126;matv_javelin_smoke_1126.apply(t,g,ok,rec)
# ---------- ZTQ-15, ZTQ-15 Recon, ZTQ-15 Light 25 points cheaper (Osama 25 Nov 2026 11:3x PST). See ztq15_cost_1125.py.
import ztq15_cost_1125;ztq15_cost_1125.apply(t,g,ok,rec)
# ---------- Z-20S 0 -> 4 seats, MH-60M SOAR Recon 60 -> 65 pts (Lateralus 25 Nov 2026 18:0x PST). See recon_helo_1125.py.
import recon_helo_1125;recon_helo_1125.apply(t,g,ok,rec)
# ---------- Plane guns: ActualArrow 1.2.2 values on the US/RU rows, China and preview copies by class; existing rows only (Lateralus 25 Nov 2026
# 08:5x, thread 1572962048705429598: "1. Copy 2. Copy 3. Copy 4. Copy 5. A, queue it"). See plane_guns_aa_1125.py.
import plane_guns_aa_1125;plane_guns_aa_1125.apply(t,g,ok,rec)
# ---------- US Combat Engineers: M-25 CDTE 2 -> 1, 75 -> 70 pts (Lateralus 25 Nov 2026 11:5x). See us_combat_engineers_1125.py.
import us_combat_engineers_1125;us_combat_engineers_1125.apply(t,g,ok,rec)
# ---------- Radar only on loadouts with a radar weapon; HHQ-10 and SeaRAM on SA radar (Lateralus 25 Nov 2026 09:17 PST, thread 1568104480459722894:
# "1. Yes that is what I want 2. (a) 3. HHQ-10 ... and the RIM-116 (SeaRAM) ... should benefit from radar and have SA radar"). Creates one ability row and
# one link: keep it the last row-creating section. Then the radar groups (new row) and the per-weapon lists are rebuilt, and every radar loadout must
# carry a radar weapon. See lateralus/radar_loadouts_1125.py.
import radar_loadouts_1125;print('RADAR LOADOUTS',radar_loadouts_1125.apply(t,g,ok,rec,_HR))
_heli['radar']=_HR.contract(t)['radar'];radar_weapons_1124.apply(t,ok,rec,_heli)
radar_loadouts_1125.check(t,ok,rec,_heli['radarWeapons'])
# ---------- SAM ranges brought into line + AMRAAM burn 3.35 (Lateralus 25 Nov 2026 11:0x PST, thread 1568104480459722894: "1.-6. agreed", "AMRAAM: yes
# increase the burn", "queue it all"). Data only, existing rows. See lateralus/sam_ranges_1125.py.
import sam_ranges_1125;print('SAM RANGES',sam_ranges_1125.apply(t,g,ok,rec,_heli))
# ---------- FB-10 = HQ-17A missile stat clone instead of AMRAAM (Lateralus 25 Nov 2026 11:1x PST, "ok queue it"). Existing row only; after sam_ranges.
# See lateralus/fb10_hq17a_1125.py.
import fb10_hq17a_1125;print('FB-10 HQ-17A',fb10_hq17a_1125.apply(t,g,ok,rec,_heli))
# ---------- China tripod weapons crewed like vanilla: gunner kneels at the weapon on the ground (Osama 25 Nov 2026 10:2x: "We need this for all
# the tripod based weapons"). See crew_weapons_1125.py.
import crew_weapons_1125;crew_weapons_1125.apply(t,g,ok,rec)
# ---------- KS-23 slug 4.99 -> 3.5 and GM-94 thermobaric 5 -> 3 base damage (Lateralus 25 Nov 2026 19:0x PST). Existing rows only.
# See lateralus/ks23_gm94_damage_1125.py.
import ks23_gm94_damage_1125;ks23_gm94_damage_1125.apply(t,g,ok,rec)

# Every disposable launcher: one round per carrier, or the vanilla row unchanged (Lateralus 23 Nov 2026 22:4x). Keep this the last section.
rec['disposable_vanilla_multi_round']=disposable_launchers_1123.check(t,ok,a.vanilla)
import osama_mh6_recon_back_1204;osama_mh6_recon_back_1204.apply(t,g,ok,rec)   # MH-6 Little Bird Recon back in Special Operations Forces (Osama 4 Dec 07:0x); its own old row Id, before the first reserved scope seals live rows
# The game's WeaponCoverage rule on the patches this build writes: one weapon row without an ammo row and the game applies NO Freedom Arrow data
# (0.9.7-dev.1 / SRAW A, Lateralus 24 Nov 18:0x). See weapon_coverage_check.py.
import weapon_coverage_check;rec['weapon_coverage_rows']=weapon_coverage_check.check(t,patches,ok)
# ---------- ROC specialization and reserved IDs (Osama 25 Nov 2026 00:5x PST, thread 1575071006240931931). Loads tools/roc/roc.py only on its branch
# (codex/batch/shawn/roc) and runs the two checks above again on its rows; on other branches it adds nothing. Fails if any row uses a reserved ID that its
# owner did not make (mod/id-reservations.json), or if a section after this line makes rows. New sections go above the disposable-launcher check.
# ---------- Back-pocket China weapons, no squad yet: QJY-88, QBZ-192 MLOK, VQX191, QBU-202 (Osama 25 Nov 13:3x). See backpocket_weapons_1125.py.
import backpocket_weapons_1125;backpocket_weapons_1125.apply(t,g,ok,rec)
# ---------- (after the back-pocket weapons so their row ids stay) Sig Spear Shorty, back pocket: M7 Spear stat clone with its own suppressed icon (Osama 26 Nov 2026 01:5x). See spear_shorty_1126.py.
import spear_shorty_1126;spear_shorty_1126.apply(t,g,ok,rec)
# ---------- PLA Light Brigade build (branch codex/batch/osama/pla-light-brigade only): QJY-201 gunners -> QJY-88, QJY-201 = VDV PKP-M stat copy
# (Osama 26 Nov 2026 01:2x PST). See pla_light_brigade_mg_1126.py.
import pla_light_brigade_mg_1126;pla_light_brigade_mg_1126.apply(t,g,ok,rec)
# ---------- PLA Light Brigade: Troopers AA one M240L -> M4A1, mixed loadout one M-25 man fewer; Troopers 70, Moto. Riflemen 75 (Osama 26 Nov 01:3x).
import pla_light_brigade_troopers_1126;pla_light_brigade_troopers_1126.apply(t,g,ok,rec)
# ---------- PLA Light Brigade: ZTQ-15 + ZTL-11 Medium CAB -> China marines (PLAN 20); ZTQ-15 Recon Heavy -> Medium CAB (Osama 26 Nov 01:4x).
import pla_light_brigade_specs_1126;pla_light_brigade_specs_1126.apply(t,g,ok,rec)
# ---------- PLA Light Brigade: HQ-22 (HQ-9A copy) + J-50 into PLAN, new PLAGF Light CAB spec with the SX2121 (Osama 26 Nov 01:4x). New rows use the
# 'plb' reserved ID block (mod/id-reservations.json).
# Lateralus's infantry-tier section from codex/development, placed before the plb scope (rows after the scope are refused).
# ---------- Infantry weapons: one name, one set of stats; M240L T3, PKP-N, PKP 2.1, PKM 1.8, M249 -> M249E3, M249 Para 2.4, R-20 Rahe T1,
# HK 416A5 Zaliukai; unused variants removed (Lateralus 26 Nov 2026 13:1x). Makes one round: keep it the last row-making section before
# the ROC hook so no other ID moves. See lateralus/infantry_tiers_1126.py.
import infantry_tiers_1126;infantry_tiers_1126.apply(t,g,ok,rec,patches)
# ---------- Gvardii Motostrelki 60 -> 65, Motopekhota 55 -> 60, Shturmoviki 50 -> 55 points; VDV PKP RPG-7D3 ammo 4 -> 6 (Lateralus 26 Nov 2026 15:1x).
# Existing rows only. See lateralus/infantry_prices_1126.py.
import infantry_prices_1126;infantry_prices_1126.apply(t,g,ok,rec)
# ---------- Reserve Marines M72A7 LAW ammo 5 -> 8 = 3 more LAW carriers (disposable: one round each) (Lateralus 26 Nov 2026 17:0x). Existing rows
# only. Its squad-reload.json entry is rewritten below with the build. See lateralus/reserve_marines_law_1126.py.
import reserve_marines_law_1126;reserve_marines_law_1126.apply(t,g,ok,rec)
# ---------- Reserve Marines 65 -> 70, Standard loadout 75 -> 85 with 2 M240L (die last) in place of 2 M27 IAR; China Marines 65 -> 60 points
# (Lateralus 26 Nov 2026 17:3x). See lateralus/marines_prices_1126.py.
import marines_prices_1126;marines_prices_1126.apply(t,g,ok,rec)
# ---------- Troopers AA Standard without the M-25 CDTE, Mixed 55 -> 70; Mech. Riflemen AA 45 -> 40, 4 M4A1 + 2 M249E3, Stinger 5 -> 6; QJY-201 =
# PKP-N stats (Lateralus 26 Nov 2026 18:4x). After the Light Brigade Troopers AA and MG sections. See lateralus/aa_squads_qjy_1126.py.
import aa_squads_qjy_1126;aa_squads_qjy_1126.apply(t,g,ok,rec)
# ---------- QJB-201 2.55 -> 2.4 damage, pen 20 -> 10; QJY-201 = Mk.48 stats; QJY-88 = PKM stats (Lateralus 26 Nov 2026 19:4x). See
# lateralus/china_mg_clones_1126.py.
import china_mg_clones_1126;china_mg_clones_1126.apply(t,g,ok,rec)
# ---------- Troopers AA Multipurpose (Mixed) 8 -> 9 men, M4A1 x7 -> x8 (Lateralus 26 Nov 2026 19:5x). See lateralus/troopers_aa_mixed_1126.py.
import troopers_aa_mixed_1126;troopers_aa_mixed_1126.apply(t,g,ok,rec)
# ---------- PLA Light Brigade (Osama), merged into codex/development for 0.9.8-dev.1 (Lateralus 26 Nov 2026 18:4x). Its rows are in the reserved
# 'plb' ID block, so they keep the IDs of the 0.9.7l test builds. The development sections run before it (no live row after the block).
import pla_light_brigade_units_1126
import pla_light_brigade_jiaolong_1126
# Jiaolong CQC (Osama 26 Nov 02:0x): QBZ URGI (Mk18 copy) + Sea Dragons CQC kit; same 'plb' scope, after the Test SF copy.
import pla_light_brigade_transports_1126   # Moto. Riflemen -> Light CAB, ZBL-08 for PLAN, WZ-551 for Light CAB (Osama 26 Nov 02:2x)
import pla_light_brigade_tiger_1126   # Tiger Brigade (Marines Assault) 80 pts, PTL-02 + CSK-131/CSK-181 to Light CAB (Osama 26 Nov 02:3x-02:4x)
import pla_light_brigade_falcons_1126   # Falcons take the 'Falcons New' kit: 2 MGs -> QLZ-87 + QBZ-192, QMK -> QBZ-192 (Osama 26 Nov 02:4x, 04:1x)
import pla_light_brigade_transports2_1126   # ZSL-191 off Light CAB (Medium CAB), ZBD-05/ZSD-05 off Light CAB (PLAN) (Osama 26 Nov 02:5x)
import pla_light_brigade_j50_hq22_1126   # J-50 = J-20S clone (turn800, stealth 2.2, 275), PL-16 flash 2.2, HQ-22 range 2200 card / 125 pts, Y-8 -> Light CAB (Osama 26 Nov 03:0x)
import pla_light_brigade_names_1126   # Beijing Swords -> Flying Tigers (Osama 26 Nov 03:0x)
import pla_light_brigade_sf_1126   # Flying Tigers kit (SIG 516, SPAS-12, MP5SD, ARWEN 37) + icon, Marine Scouts (Osama 26 Nov 03:2x-03:3x)
import pla_light_brigade_pap_1126   # Moto. Riflemen -> PAP Rifle Patrol; PAP AA Patrol copy with QW-2 (Osama 26 Nov 03:4x)
import pla_light_brigade_skywolf_1126   # Test SF -> Sky Wolf Commandos, long-range PF-98, PF-98A names -> PF-98, J-11BS/BHG -> Light CAB (Osama 26 Nov 03:4x)
import pla_light_brigade_zsl92_1126   # ZSL-92 / ZSL-92B transports, HQ-17A + PHL-03 -> Light CAB (Osama 26 Nov 03:5x)
import pla_light_brigade_late_1126   # PAP Rifle Patrol -> Mountaineers, ZBD-04 card in PLAN (Osama 26 Nov 04:0x)
import pla_light_brigade_transport_rules_1126   # ZBL-191 / ZSL-191 Medium CAB only, ZBL-08 PLAN + Medium CAB only (Osama 26 Nov 04:2x)
import pla_light_brigade_hq13_sam_1127   # HQ-13 SHORAD: 12 HQ-13 missiles = HHQ-10 copy (Osama 27 Nov 21:2x; was FK-2000), 170 pts
import osama_ztz99_split_1127   # ZTZ-99 split: 1083 = ZTZ-99-II; ZTZ-99G (948) front 700/800, APFSDS 475/425, 180 pts (Osama 27 Nov 04:2x)
import pla_light_brigade_lynx81_heat_1127   # Lynx 81mm Mortar HEAT copy at 30 kg (Osama 27 Nov 04:0x)
import pla_light_brigade_h6_1126   # H-6K high altitude only (Osama 26 Nov 21:0x)
import pla_light_brigade_z20ka_1126   # Z-20KA off the 10 PLAAF infantry cards as a transport (Osama 26 Nov 20:5x)
import pla_light_brigade_carrier_1126   # Airborne Tracked Carrier 45 pts, AGL + QJC-88 12.7 mm, +10 HJ-8H option (Osama 26 Nov 20:4x)
import pla_light_brigade_late5_1126   # Mountain Leopards 100 -> 110 (Osama 26 Nov 20:4x)
import pla_light_brigade_zbd86_1126   # ZBD-86 transport on PLARF infantry (<= 8 men), 8 HP (Osama 26 Nov 20:3x)
import pla_light_brigade_z20s_1126   # Z-20S card copied to PLAN (Osama 26 Nov 20:1x)
import pla_light_brigade_late4_1126   # Airborne QBU-10 -> QBU-202 (Osama 26 Nov 18:3x)
import pla_light_brigade_late3_1126   # QLU-11 Team 65; Tank Hunters 55 pts, no DZT-98, 8 PF-98A, QMK rifles (Osama 26 Nov 18:3x)
import pla_light_brigade_late2_1126   # ZZC-06 back to Heavy CAB; Marine Scouts sniper stealth 3.0 (Osama 26 Nov 16:3x)
import pla_light_brigade_df15_1126   # DF-15 range 10000 -> 8000 card m, the Tochka-U's (Osama 26 Nov 15:5x)
import pla_light_brigade_fk3000_1126   # FK-3000 out of the Medium CAB, Light CAB card only (Osama 26 Nov 15:5x)
import pla_light_brigade_pf98a_1126   # PF-98A 700 m (the Sky Wolf long-range PF-98) for Tank Hunters; Tank Hunters card PLAAF -> PLAN (Osama 26 Nov 12:5x)
import pla_light_brigade_smoke_1126   # Flying Tigers ARWEN 37 Smoke: tiny 10 s cloud, one shot per 10 s (Osama 26 Nov 12:0x)
import pla_light_brigade_order_1126   # vanilla weapon list order + death priority for the re-kitted squads (Osama 26 Nov 10:4x)
import pla_light_brigade_qlu11_1126   # PLAAF QLU-11 Team 4 men, 2 QLU-11, 60 pts (Osama 26 Nov 02:1x)
import pla_light_brigade_zsd05hj10_1126   # ZSD-05 HJ-10 for the Marines: Heavy CAB HJ-10 copy on the ZSD-05 chassis (Osama 26 Nov 13:3x)
import pla_light_brigade_zsd05zzc_1126   # ZSD-05 ZZC: ZZC-06 copy on the ZSD-05 chassis, PLAN (Osama 26 Nov 13:4x)
import pla_light_brigade_spec_icon_1126   # Light CAB spec icon FA_CHINA_LIGHT: SOF badge sword + lightning (Osama 26 Nov 15:5x)
import pla_light_brigade_fk3000_out_1126   # FK-3000 out of the game: its last card (Light CAB) removed (Osama 26 Nov 20:1x)
import pla_light_brigade_cj10_1126   # CJ-10 in the Medium CAB: Iskander cruise launcher copy, 3 missiles, 250 pts (Osama 26 Nov 19:1x)
import default_turret_fix_1127   # units without loadouts get a default turret (HQ-13 'no weapons', Osama 27 Nov 21:0x)
import zsl92b_atgm_1127   # ZSL-92B '+ 4x HJ-73D' loadout +10 (Osama 27 Nov 17:4x)
import osama_vut10_speed_1127   # VU-T10 speed 60/20 on its own mobility row (Osama 27 Nov 17:3x)
import pla_light_brigade_vut10_para_1126   # VU-T10 (ZRZ-100 copy) in the Light CAB; Airborne Tracked Carrier (ZBD-251 copy, AGL + 4 HJ-8H, airborne transport) (Osama 26 Nov 19:3x)
import pla_light_brigade_hq13_1126   # HQ-13 SHORAD for PLAN: PGL-625 FB-10 only (8) on the ZSD-05 chassis (Osama 26 Nov 16:2x)
import pla_light_brigade_ztz98_1127   # ZTZ-98 back (new seller model): current ZTZ-99 stats, PLARF card (Osama 27 Nov 02:5x)
# ---------- ZTZ-100 APS as a +60 loadout, base 355 -> 275 (Osama 27 Nov 17:3x). Adds rows, so before the plb scope. See ztz100_aps_option_1127.py.
import ztz100_aps_option_1127;ztz100_aps_option_1127.apply(t,g,ok,rec)
# ---------- Whistling Arrows 5 -> 4 HP per man (pool 15 -> 12) (Osama 27 Nov 21:2x). May add an armour row, so before the plb scope. See osama_whistling_hp_1127.py.
import osama_whistling_hp_1127;osama_whistling_hp_1127.apply(t,g,ok,rec)
import osama_mountaineers_12man_1127   # Mountaineers 12 men: 10 QBZ-191, QJY-88, QLU-11, no PF-98, 60 HP; transport seats checked (Osama 27 Nov 22:5x)
import onelayer_test_units_1128   # the ten one-layer copies of 28 Nov: only hold their IDs, remove() at the end of the batch takes them out (28 Dec 2026)
import osama_jiaolong_cqc_1127   # Sea Dragons 蛟龙: vanilla flashbang + Sprint30 Smoke x4, the CQC SF kit (Osama 27 Nov 22:4x)
import osama_jiaolong_cqc2_1129   # Sea Dragons 蛟龙: QJS-161 men -> QBZ URGI + QBS-09; no Flashbang, QBS-09 men + PF-97 (Osama 29 Nov 15:1x-15:5x, next patch)
import osama_ztz98_1128   # ZTZ-98: Heavy CAB, 135 pts, front KE 650 / HEAT 850, own APFSDS 400 / 350 (Osama 28 Nov 15:3x)
import osama_pf89b_1128   # PF-89B (AT4CS HP copy, 750 mm) on Marines 陆战队 (was PF-89) and Airborne 空降兵 (was PF-98) (Osama 28 Nov 01:4x)
import osama_skywolf_loadouts_1128   # Sky Wolf Commandos AA (QW-12 4 -> 6, default) / AT (PF-98A 4 -> 6) loadouts (Osama 28 Nov 01:3x)
import osama_ognemetchiki_1128   # Ognemetchiki 6 men, 6 single-shot MRO-Z (Osama 28 Nov 21:5x)
import osama_marines_split_1128   # US Marines / Reserve Marines: two cards (Osama 28 Nov 22:0x)
import osama_falcons_9man_1127   # Falcons 9 men: 5 QBZ-192, 2 QLU-11, 2 QLZ-87, no PF-98, 75 pts (Osama 27 Nov 22:3x)
import osama_zsl92_package_1127   # ZSL-92 base + ZSL-92B weapons package, WZ-551 / ZSL-92B off the transport lists (Osama 27 Nov 21:4x)
import pla_light_brigade_qlz87_range_1127   # hand-held QLZ-87 700 m, own round (Osama 27 Nov 17:4x)
import osama_phz11_1129   # PHZ-11, Heavy CAB: PHL-11 copy on the PLZ-07B tracks (Osama 29 Nov 01:4x); 0.9.9 builds and later
import ognemetchiki_rpom_1130   # Ognemetchiki RPO-M reloadable + default, MRO-Z 7 men +10, Mech. Engineers SMAW-D 6 (Lateralus 30 Nov 15:3x)
import osama_zbl191_hj10_1129   # ZBL-191 HJ-10, Medium CAB: HJ-10 copy on the ZBL-191 chassis; ZSD-05 HJ-10 120 pts (Osama 29 Nov 01:3x)
# ---------- QQ open-items answers 30 Nov (Osama 18:2x): Z-9 Type 23-2 gun option (FA-137). New rows, so above the reserved-ID scopes. See qq_answers_1130.py.
import qq_answers_1130;qq_answers_1130.apply(t,g,ok,rec)
# ---------- F-21 Super Tomcat 2x AIM-120 on the Inner Pylons (Lateralus 30 Nov 22:4x). Adds rows, so before the plb scope. See lateralus/f21_inner_amraam_1130.py.
import f21_inner_amraam_1130;f21_inner_amraam_1130.apply(t,g,ok,rec)
import osama_littlebird_flares_1204;osama_littlebird_flares_1204.apply(t,g,ok,rec)   # Little Birds + Killer Egg: flares (ECM Heli 00), MH-6 +5, Recon +5, AH-6 +10 (Osama 4 Dec 07:1x). New rows: last live section, so no later Id moves
import nightbandit_approved_1204;nightbandit_approved_1204.apply(t,g,ok,rec)   # NightxBandit sheet, Approve rows 1/3/13/18/19/22/23 (Osama 4 Dec 07:4x). Adds 2 option rows: before the plb scope
# ---------- Mortar rework, part 1 (Lateralus 10 Dec 13:0x 'go', thread Lateralus4): new 3OF49 shell / 2S9 bomb / PLL-05 RAP rows and the Nona and
# PLL-05 loadouts. Creates rows, so it stays above the first reserved-ID scope (plb), which seals new rows; part 2 (values) is the last data section. See lateralus/mortar_rework_1210.py.
import mortar_rework_1210;print('MORTAR REWORK build',mortar_rework_1210.build(t,g,ok,rec))
with g.scope('plb'):pla_light_brigade_units_1126.apply(t,g,ok,rec);pla_light_brigade_jiaolong_1126.apply(t,g,ok,rec);pla_light_brigade_qlu11_1126.apply(t,g,ok,rec);pla_light_brigade_transports_1126.apply(t,g,ok,rec);pla_light_brigade_tiger_1126.apply(t,g,ok,rec);pla_light_brigade_falcons_1126.apply(t,g,ok,rec);pla_light_brigade_transports2_1126.apply(t,g,ok,rec);pla_light_brigade_j50_hq22_1126.apply(t,g,ok,rec);pla_light_brigade_names_1126.apply(t,g,ok,rec);pla_light_brigade_sf_1126.apply(t,g,ok,rec);pla_light_brigade_pap_1126.apply(t,g,ok,rec);pla_light_brigade_skywolf_1126.apply(t,g,ok,rec);pla_light_brigade_zsl92_1126.apply(t,g,ok,rec);pla_light_brigade_late_1126.apply(t,g,ok,rec);pla_light_brigade_transport_rules_1126.apply(t,g,ok,rec);pla_light_brigade_order_1126.apply(t,g,ok,rec);pla_light_brigade_smoke_1126.apply(t,g,ok,rec);pla_light_brigade_pf98a_1126.apply(t,g,ok,rec);pla_light_brigade_zsd05hj10_1126.apply(t,g,ok,rec);pla_light_brigade_zsd05zzc_1126.apply(t,g,ok,rec);pla_light_brigade_spec_icon_1126.apply(t,g,ok,rec);pla_light_brigade_hq13_1126.apply(t,g,ok,rec);pla_light_brigade_fk3000_1126.apply(t,g,ok,rec);pla_light_brigade_df15_1126.apply(t,g,ok,rec);pla_light_brigade_late2_1126.apply(t,g,ok,rec);pla_light_brigade_late3_1126.apply(t,g,ok,rec);pla_light_brigade_late4_1126.apply(t,g,ok,rec);pla_light_brigade_cj10_1126.apply(t,g,ok,rec);pla_light_brigade_fk3000_out_1126.apply(t,g,ok,rec);pla_light_brigade_vut10_para_1126.apply(t,g,ok,rec);pla_light_brigade_z20s_1126.apply(t,g,ok,rec);pla_light_brigade_zbd86_1126.apply(t,g,ok,rec);pla_light_brigade_late5_1126.apply(t,g,ok,rec);pla_light_brigade_carrier_1126.apply(t,g,ok,rec);pla_light_brigade_z20ka_1126.apply(t,g,ok,rec);pla_light_brigade_h6_1126.apply(t,g,ok,rec);pla_light_brigade_ztz98_1127.apply(t,g,ok,rec);pla_light_brigade_lynx81_heat_1127.apply(t,g,ok,rec);pla_light_brigade_hq13_sam_1127.apply(t,g,ok,rec);osama_ztz99_split_1127.apply(t,g,ok,rec);osama_vut10_speed_1127.apply(t,g,ok,rec);zsl92b_atgm_1127.apply(t,g,ok,rec);pla_light_brigade_qlz87_range_1127.apply(t,g,ok,rec);osama_zsl92_package_1127.apply(t,g,ok,rec);osama_falcons_9man_1127.apply(t,g,ok,rec);osama_jiaolong_cqc_1127.apply(t,g,ok,rec);osama_jiaolong_cqc2_1129.apply(t,g,ok,rec);osama_mountaineers_12man_1127.apply(t,g,ok,rec);onelayer_test_units_1128.apply(t,g,ok,rec);osama_skywolf_loadouts_1128.apply(t,g,ok,rec);osama_pf89b_1128.apply(t,g,ok,rec);osama_ztz98_1128.add_round(t,g,ok,rec);osama_ognemetchiki_1128.apply(t,g,ok,rec);osama_marines_split_1128.apply(t,g,ok,rec);osama_zbl191_hj10_1129.apply(t,g,ok,rec,V);osama_phz11_1129.apply(t,g,ok,rec,V);ognemetchiki_rpom_1130.apply(t,g,ok,rec)
default_turret_fix_1127.apply(t,g,ok,rec)   # after every unit exists
# ---------- QLZ-87 icon from Osama's photo (26 Nov 2026 02:2x); stats already = QLZ-04, min range 25 for Lateralus. See qlz87_icon_1126.py.
import qlz87_icon_1126;qlz87_icon_1126.apply(t,g,ok,rec)
# PLARF tripod QLZ-87 named 'QLZ-87 (tripod)'; the hand-held squad copy keeps 'QLZ-87' (Osama 26 Nov 10:4x). See pla_light_brigade_qlz87_tripod_1126.py.
import pla_light_brigade_qlz87_tripod_1126;pla_light_brigade_qlz87_tripod_1126.apply(t,g,ok,rec)
# ---------- MV-22B Osprey GAU-17 loadout +5 -> +10, the CV-22B's (Osama 26 Nov 19:4x). See osprey_gau17_1126.py.
import osprey_gau17_1126;osprey_gau17_1126.apply(t,g,ok,rec)
# ---------- Type 74 preview cards out; Leopard 2A8 PSO Trophy APS x2 (Osama 26 Nov 20:2x). See osama_fixes_1126.py.
import osama_fixes_1126;osama_fixes_1126.apply(t,g,ok,rec)
# ---------- CV-9035 Mk.IV Spike LR ammo 2 -> 4 (Lateralus 26 Nov 2026 20:3x). Existing row only. See lateralus/cv9035_spike_1126.py.
import cv9035_spike_1126;cv9035_spike_1126.apply(t,g,ok,rec)
# ---------- ZTZ-99 front armour 700 / 850 -> 750 / 950 (Osama 26 Nov 22:5x, corrected 22:58 from the 99A). See ztz99_front_1126.py.
import ztz99_front_1126;ztz99_front_1126.apply(t,g,ok,rec)
# ---------- PGZ-95 + Lynx SPAAG 8 QW-2; Lynx 81mm Mortar range 2,600 m (Osama 26 Nov 22:58). See qw2_lynx81_1126.py.
import qw2_lynx81_1126;qw2_lynx81_1126.apply(t,g,ok,rec)
# ---------- Z-21 'Air escort' loadout +50 -> +90 (Osama 26 Nov 23:1x). See z21_air_escort_1126.py.
import z21_air_escort_1126;z21_air_escort_1126.apply(t,g,ok,rec)
# ---------- ZTZ-99A / ZTZ-96 family availability, armour, prices, 96B speed; HJ-10 120 + NLOS +60; M1A2 SEP v2 220 (Osama 27 Nov 00:0x). See osama_tanks_1127.py.
import osama_tanks_1127;osama_tanks_1127.apply(t,g,ok,rec)
# ---------- J-7IIH 90 -> 120 (Osama 27 Nov 04:1x "J-7 +30 points"). See osama_j7_1127.py.
import osama_j7_1127;osama_j7_1127.apply(t,g,ok,rec)
# ---------- HQ-16 range 1,850 -> 1,950 m low and high, 150 -> 165 pts (Osama 27 Nov 04:3x). See osama_hq16_1127.py.
import osama_hq16_1127;osama_hq16_1127.apply(t,g,ok,rec)
# ---------- Sprut-SD 55 -> 80, Sprut-SDM 70 -> 95 (Osama 27 Nov 03:1x "+25 across the board"). See osama_sprut_1127.py.
import osama_sprut_1127;osama_sprut_1127.apply(t,g,ok,rec)
# ---------- M8 AGS/Thunderbolt base front 100/100, ZTQ-15 Light front KE 100 / HEAT 150 (15:2x); airborne tanks 12 HP, Thunderbolt 95, ZTQ-15 Light 135 (15:3x). See osama_m8_ztq15_1127.py.
import osama_m8_ztq15_1127;osama_m8_ztq15_1127.apply(t,g,ok,rec)
# ---------- FH-97A "Light strike (4x LS-6 500kg)" removed (Osama 27 Nov 15:5x). See osama_fh97_4xls6_1127.py.
import osama_fh97_4xls6_1127;osama_fh97_4xls6_1127.apply(t,g,ok,rec)
# ---------- PHL-16 '2x Fire Dragon 480' loadout removed (Osama 28 Nov 12:15 'Phl-16 should have lost that option'). See osama_phl16_fd480_1128.py.
import osama_phl16_fd480_1128;osama_phl16_fd480_1128.apply(t,g,ok,rec)
# ---------- Helicopter ATGMs turn at least 160 deg/s (Osama 27 Nov 16:1x). See heli_atgm_turn_1127.py.
import heli_atgm_turn_1127;heli_atgm_turn_1127.apply(t,g,ok,rec)
# ---------- CJ-10 held back (card removed, hidden) for model quality (Osama 27 Nov 04:4x). See cj10_held_1127.py.
import cj10_held_1127;cj10_held_1127.apply(t,g,ok,rec)
# ---------- J-31 hidden (Osama 27 Nov 21:1x, j31_held_1127.py) is lifted: Osama 29 Nov 00:5x 'PLAGF medium Cab gets the J-31'. Its one card moves
# Light CAB -> Medium CAB in osama_medium_cab_1129.py below.
# ---------- Infantry hidden (cards + their transport rows removed, hidden in the Armory): PAP AA Patrol (Osama 27 Nov 22:4x), Tiger Brigade (23:4x). See hidden_infantry_1127.py.
import hidden_infantry_1127;hidden_infantry_1127.apply(t,g,ok,rec)
# ---------- Light CAB points = SOF with recon 1250 -> 1000, vehicles 0 -> 250, helicopters 1000 -> 750, support 250 -> 500 (Osama 27 Nov 23:0x). See osama_light_cab_points_1127.py.
import osama_light_cab_points_1127;osama_light_cab_points_1127.apply(t,g,ok,rec)
# ---------- Whistling Arrows 95 pts (Osama 27 Nov 23:0x). See osama_whistling_price_1127.py.
import osama_whistling_price_1127;osama_whistling_price_1127.apply(t,g,ok,rec)
# ---------- M10 Booker 85 (XM913 95), ZTL-11 80, M8 AGS 65 (Osama 28 Nov 00:3x). See osama_light_tank_prices_1128.py.
import osama_light_tank_prices_1128;osama_light_tank_prices_1128.apply(t,g,ok,rec)
# ---------- Artillery smoke: Lynx Howitzer 10 -> 6; PLZ-10, PLZ-25, PLL-09, PLL-05 -> 8 (Osama 27 Nov 04:4x). See osama_arty_smoke_1127.py.
import osama_arty_smoke_1127;osama_arty_smoke_1127.apply(t,g,ok,rec)
# ---------- Mortars back to vanilla (range, smoke rows, prices); China mortars matched to their vanilla twins (Osama 27 Nov 11:3x). Replaces the
# 11:0x smoke cap (smoke_standard_1127.py, no longer run). See mortars_vanilla_1127.py.
import mortars_vanilla_1127;mortars_vanilla_1127.apply(t,g,ok,rec)
# ---------- ZTZ-99 split, part 2 (Osama 27 Nov 04:2x): final ZTZ-99 values into the ZTZ-99G rows made in the plb scope; 99G front 700/800, APFSDS 475/425,
# 180 pts; 1083 shown as ZTZ-99-II. After ztz99_front_1126. See osama_ztz99_split_1127.py.
osama_ztz99_split_1127.finish(t,g,ok,rec)
# ---------- Hidden: ZSD-89 family and J-10S; ZSD-05 ZZC shown as ZZC-05 (Osama 27 Nov 04:2x-04:4x). See osama_hide_1127.py.
import osama_hide_1127;osama_hide_1127.apply(t,g,ok,rec)
# ---------- Plane high-altitude optics 16,000 -> 14,500 m (sensor 6, 8000 -> 7250 raw) (Lateralus 27 Nov 2026 10:0x). See lateralus/plane_high_optics_1127.py.
import plane_high_optics_1127;plane_high_optics_1127.apply(t,g,ok,rec)
# ---------- Plane low-altitude optics 4,000 -> 5,000 m, against helicopters still 4,000 m (Lateralus 1 Jan 2027). See lateralus/plane_low_optics_0101.py.
import plane_low_optics_0101;plane_low_optics_0101.apply(t,g,ok,rec)
# ---------- Airborne Tracked Carrier -> ZSD-251, 45 -> 35 pts, HJ-8H stays +10; no-missile model by default (Osama 27 Nov 15:5x). See zsd251_1127.py.
import zsd251_1127;zsd251_1127.apply(t,g,ok,rec)
# ---------- ZTZ-99G 180 -> 165 pts (Osama 27 Nov 17:2x). See osama_ztz99g_price_1127.py.
import osama_ztz99g_price_1127;osama_ztz99g_price_1127.apply(t,g,ok,rec)
# ---------- ZTZ-96B 150, ZTZ-96A 125, both front KE 600, both cards to PLAN (Osama 27 Nov 17:2x). See osama_ztz96_marines_1127.py.
import osama_ztz96_marines_1127;osama_ztz96_marines_1127.apply(t,g,ok,rec)
# ---------- PLAN spec renamed 'PLAN & PLAGF Amphibious CAB 海军陆战队·陆军两栖合成旅' (Osama 27 Nov 17:3x). See plan_spec_name_1127.py.
import plan_spec_name_1127;plan_spec_name_1127.apply(t,g,ok,rec)
# ---------- HJ-10 4 cards, 130 pts, FNF and NLOS 1,800 m (Osama 27 Nov 17:4x). See osama_hj10_1127.py.
import osama_hj10_1127;osama_hj10_1127.apply(t,g,ok,rec)
# ---------- ZTQ-15 Light side HEAT 250 -> 100 (Osama 27 Nov 17:5x). See osama_ztq15_side_1127.py.
import osama_ztq15_side_1127;osama_ztq15_side_1127.apply(t,g,ok,rec)
# ---------- SEP v3 280, T-90M 205, ZTZ-99A 280, T-14 380 (Osama 27 Nov 17:5x). See osama_mbt_prices_1127.py.
import osama_mbt_prices_1127;osama_mbt_prices_1127.apply(t,g,ok,rec)
# ---------- ZTZ-100 front KE back to 750 (Osama 27 Nov 18:0x). See osama_ztz100_ke_1127.py.
import osama_ztz100_ke_1127;osama_ztz100_ke_1127.apply(t,g,ok,rec)
# ---------- ARWEN 37 rounds penetration 0 -> 20 (vanilla 40 mm GL) so attack and Fire Position orders can use them (Osama 27 Nov 21:4x). See osama_arwen_pen_1127.py.
import osama_arwen_pen_1127;osama_arwen_pen_1127.apply(t,g,ok,rec)
# ---------- ARWEN 37 smoke round damage 0.01 -> 0.1 so it fires like the less-lethal round (Osama 29 Nov 13:3x). See osama_arwen_smoke_dmg_1129.py.
import osama_arwen_smoke_dmg_1129;osama_arwen_smoke_dmg_1129.apply(t,g,ok,rec)
# ---------- Marines 陆战队 line squad QBZ-191 -> QMK (Osama 27 Nov 22:0x; weapons teams keep the QBZ-191). See osama_marines_qmk_1127.py.
import osama_marines_qmk_1127;osama_marines_qmk_1127.apply(t,g,ok,rec)
# ---------- Tiger Brigade (Marines): no PF-98, 3 QBZ-192 + 3 QJY-201 + QBU-203 + QLZ-87 (Osama 27 Nov 22:4x). See osama_tiger_brigade_1127.py.
import osama_tiger_brigade_1127;osama_tiger_brigade_1127.apply(t,g,ok,rec)
# ---------- ZTZ-98 Heavy CAB, 135 pts, front 650 / 850, APFSDS 400 / 350 (Osama 28 Nov 15:3x). After every price / armour section. See osama_ztz98_1128.py.
osama_ztz98_1128.apply(t,g,ok,rec)
import osama_ztz98_protection_1202;osama_ztz98_protection_1202.apply(t,g,ok,rec)   # ZTZ-98: no LSDW / JD-3 jammer options (Osama 2 Dec 00:2x)
# ---------- Type 100 CSV base 145 -> 160, loadout rows follow (Osama 28 Nov 16:0x). See osama_type100_price_1128.py.
import osama_type100_price_1128;osama_type100_price_1128.apply(t,g,ok,rec)
# ---------- 'Test: Hidden Units' heading gone: shown units lose leftover test-spec cards (Osama 28 Nov 17:5x). See test_spec_leftovers_1128.py.
import test_spec_leftovers_1128;test_spec_leftovers_1128.apply(t,g,ok,rec)
# ---------- T-72B3 125 -> 140 (Osama 28 Nov 18:0x). See osama_t72b3_1128.py.
import osama_t72b3_1128;osama_t72b3_1128.apply(t,g,ok,rec)
# ---------- M3 Rangers RAWS sprint (Osama 28 Nov 21:2x; the MAAWS +0 and RPG-team point changes were undone 23:1x). See osama_rangers_1128.py.
import osama_rangers_1128;osama_rangers_1128.apply(t,g,ok,rec)
import unit_standards
# ---------- Player reports 30 Nov evening: helicopter fixed extra pylon (slot 0 empty), HQ-22 own missile. See qq_sheet_1130b.py.
import qq_sheet_1130b
with g.scope("plb"):qq_sheet_1130b.apply(t,g,ok,rec)
# ---------- United Kingdom (Preview) spec 80 + 5 cards (Osama 1 Dec 2026 10:4x-11:1x, thread 1573418243715113213): dev builds only, rows from the
# uk reserved block (mod/id-reservations.json), placed before the ROC hook because a reserved scope seals live rows. See uk_preview_1201.py.
import roc_hook,uk_preview_1201
# Osama 1 Dec 21:5x: "the UK preview is in the live version" -> every build, releases included (was dev builds only).
import warno_test_units_1202   # TEST cards for the 20 WARNO-mod models; out of releases/RCs by release_content_1128 (Osama 2 Dec 02:0x)
import uk_models_test_1204   # TEST cards for the 12 UK seller models with the 99B layers + glass (Osama 4 Dec 16:4x)
import new_models_test_1204   # TEST cards for the 9 new seller models, as shipped (Osama 4 Dec 05:3x); out of releases/RCs like the WARNO set
import osama_object195_1219   # TEST Object 195 (T-95), Russia, dev builds only, 4 Dec proposal stats (Osama 19 Dec 00:0x)
import osama_new_assets_1221   # dev unit copies for the 21 Dec model downloads: Leclerc XLR v2, M1E3 Abrams, K-SAM Chunma, Crotale 4x4 (Osama 21 Dec 03:1x)
with g.scope('uk'):uk_preview_1201.apply(t,g,ok,rec);warno_test_units_1202.apply(t,g,ok,rec);new_models_test_1204.apply(t,g,ok,rec);uk_models_test_1204.apply(t,g,ok,rec);osama_object195_1219.apply(t,g,ok,rec);osama_new_assets_1221.apply(t,g,ok,rec)
# ---------- Eurocorp infantry + recon infantry for Germany, France, the UK and Italy, spec 90 Italy (Osama 24 Dec 2026 02:33 / 02:3x). Dev builds only
# (dev-only-units.json). Rows from the euroinf reserved block. See eurocorp_infantry_1224.py.
import eurocorp_infantry_1224
with g.scope('euroinf'):print('EUROCORP INFANTRY 1224',json.dumps(eurocorp_infantry_1224.apply(t,g,ok,rec,roc_hook.dev_version(V))))
# ---------- United Kingdom: Special Air Service (Preview), spec 91: planes, helicopters and vehicles with British weapons, the Iron Division's helicopters move here
# (Osama 24 Dec 2026 19:30 / 19:4x). After the squads above (the spec row is theirs). Rows from the uk reserved block. See uk_sas_1224.py.
import uk_sas_1224
with g.scope('uk'):print('UK SAS 1224',json.dumps(uk_sas_1224.apply(t,g,ok,rec)))
# ---------- European aircraft: one Weapon package slot with role loadouts like the China aircraft, European weapons, loads from CMO; Tornado GR4 and Harrier GR9A for the
# Special Air Service spec (Osama 25 Dec 2026 18:53-18:55). After uk_sas_1224, whose weapons it uses. See euro_packages_1225.py.
import euro_packages_1225
with g.scope('uk'):print('EURO PACKAGES 1225',json.dumps(euro_packages_1225.apply(t,g,ok,rec)))
# ---------- Netherlands / Germany: Korps Mariniers and Seebataillon (Preview), spec 92: nine vehicles and the squads' rides (Osama 27 Dec 2026 12:20 / 12:2x). The ten
# squads and the spec row are eurocorp_infantry_1224's. Last section of the uk block, so that no older row moves. See nlde_marines_1227.py.
import nlde_marines_1227
with g.scope('uk'):print('NLDE MARINES 1227',json.dumps(nlde_marines_1227.apply(t,g,ok,rec,roc_hook.dev_version(V))))
# ---------- The air wing of spec 92: NH90, CH-47F, AH-64E, F-35A (Osama 27 Dec 2026 17:24 "Planes and helos....yes do it"; 17:27 "Make sure you price similar units").
# Last section of the uk block. See nlde_air_1227.py.
import nlde_air_1227
with g.scope('uk'):print('NLDE AIR 1227',json.dumps(nlde_air_1227.apply(t,g,ok,rec)))
# ---------- New unit cards for Osama's model downloads of 28 Dec 2026 (00:56 "add them all as units to the mod"), dev only: the Serval first.
# Last section of the uk block. See osama_models_1228.py.
import osama_models_1228
for _o,_n in (('uk',['FR Serval']),('euro',[n for n in osama_models_1228.CARDS if n!='FR Serval' and n not in osama_models_1228.LATER+osama_models_1228.LATEST])):
    with g.scope(_o):print('OSAMA MODELS 1228',json.dumps(osama_models_1228.apply(t,g,ok,rec,_n),ensure_ascii=False))
# ---------- Boxer CRV for spec 92 (Osama 28 Dec 13:57 "copy boxer CRV to dutch spec"): new rows of the 'euro' block. See osama_units_out_1228.py.
import osama_units_out_1228
with g.scope('euro'):print('BOXER CRV NL 1228',json.dumps(osama_units_out_1228.add(t,g,ok,rec),ensure_ascii=False))
# ---------- Tiger HAP with Hellfires, MAN HX77 for France (Osama 28 Dec 14:5x): new rows of the 'euro' block. See osama_tiger_truck_1228.py.
import osama_tiger_truck_1228
with g.scope('euro'):print('TIGER TRUCK FR 1228',json.dumps(osama_tiger_truck_1228.apply(t,g,ok,rec),ensure_ascii=False))
with g.scope('euro'):print('TIGER HAD 1228',json.dumps(osama_tiger_truck_1228.had(t,g,ok,rec),ensure_ascii=False))
with g.scope('euro'):print('OSAMA MODELS 1228 LATER',json.dumps(osama_models_1228.apply(t,g,ok,rec,osama_models_1228.LATER),ensure_ascii=False))
# Rafale variants and Dutch planes (Osama 28 Dec 18:17). See osama_planes_1228.py.
import osama_planes_1228
with g.scope('euro'):print('OSAMA PLANES 1228',json.dumps(osama_planes_1228.apply(t,g,ok,rec),ensure_ascii=False))
with g.scope('euro'):print('OSAMA MODELS 1228 LATEST',json.dumps(osama_models_1228.apply(t,g,ok,rec,osama_models_1228.LATEST),ensure_ascii=False))   # Puma 6x6, VTLM Lince
# France: one Rafale C F3-R card, CAP loadouts for the F5, Leclerc names (Osama 28 Dec 21:16-21:19). See osama_france_1228.py.
import osama_france_1228
with g.scope('euro'):print('FRANCE 1228',json.dumps(osama_france_1228.apply(t,g,ok,rec),ensure_ascii=False))
with g.scope('euro'):print('MIRAGE 1228',json.dumps(osama_france_1228.mirage(t,g,ok,rec),ensure_ascii=False))
import osama_starstreak_1228
with g.scope('euro'):print('STARSTREAK 1228',json.dumps(osama_starstreak_1228.apply(t,g,ok,rec)))
# Freccia APC with one MG 42/59, Lagunari with the Folgore and its HEAT round (Osama 28 Dec 21:3x-21:40). See osama_italy_1228.py.
import osama_italy_1228
with g.scope('euro'):print('ITALY 1228',json.dumps(osama_italy_1228.apply(t,g,ok,rec),ensure_ascii=False))
with g.scope('euro'):print('DUTCH 1228',json.dumps(osama_italy_1228.dutch(t,g,ok,rec),ensure_ascii=False))
with g.scope('euro'):print('MARTLET 1228',json.dumps(osama_italy_1228.martlet(t,g,ok,rec)))
import osama_sfsg_1228
with g.scope('euro'):print('SFSG 1228',json.dumps(osama_sfsg_1228.apply(t,g,ok,rec),ensure_ascii=False))
with g.scope('euro'):print('UK INFANTRY 1228',json.dumps(osama_sfsg_1228.uk(t,g,ok,rec),ensure_ascii=False))
import osama_uk_air_1228
with g.scope('euro'):print('UK F-35 1228',json.dumps(osama_uk_air_1228.apply(t,g,ok,rec),ensure_ascii=False))
import osama_bulldog_1228
with g.scope('euro'):print('BULLDOG 1228',json.dumps(osama_bulldog_1228.apply(t,g,ok,rec),ensure_ascii=False))
import osama_bordeinsatz_1228
with g.scope('euro'):print('BORDEINSATZ 1228',json.dumps(osama_bordeinsatz_1228.apply(t,g,ok,rec),ensure_ascii=False))
import osama_kuesten_1228
with g.scope('euro'):print('KUESTEN 1228',json.dumps(osama_kuesten_1228.apply(t,g,ok,rec),ensure_ascii=False))
import osama_mars_1228
with g.scope('euro'):print('MARS II 1228',json.dumps(osama_mars_1228.apply(t,g,ok,rec),ensure_ascii=False))
import osama_nl_f16_1228
with g.scope('euro'):print('NL F-16 1228',json.dumps(osama_nl_f16_1228.apply(t,g,ok,rec),ensure_ascii=False))
import osama_hx2_1228
with g.scope('euro'):print('HX-2 1228',json.dumps(osama_hx2_1228.apply(t,g,ok,rec),ensure_ascii=False))
import osama_decided_1228
with g.scope('euro'):print('DECIDED 1228',json.dumps(osama_decided_1228.apply(t,g,ok,rec),ensure_ascii=False))
# European ground vehicles get their own weapons and rounds under the base game's naming, and the tanks stand in tiers (Osama 29 Dec 2026 02:09-02:2x). Last section of the 'euro' block.
# See euro_vehicle_weapons_1229.py.
import euro_vehicle_weapons_1229
with g.scope('euro'):print('EURO VEHICLE WEAPONS 1229: options',json.dumps(euro_vehicle_weapons_1229.options(t,g,ok,rec),ensure_ascii=False))   # the weapons themselves: at the end of the batch
# Dutch F-16s on the weapon package slot, CV9035NL as the base game's shipped CV-9035 (Osama 29 Dec 2026 02:49). See osama_nl_orders_1229.py.
import osama_nl_orders_1229
with g.scope('euro'):print('NL ORDERS 1229: packages, CV-9035',json.dumps(osama_nl_orders_1229.early(t,g,ok,rec),ensure_ascii=False))
with g.scope('euro'):print('NL ORDERS 1229: squads',json.dumps(osama_nl_orders_1229.squads(t,g,ok,rec),ensure_ascii=False))   # squad sizes, L403A1 at 500 m, NLAW and L129A2 (02:52-02:58); before the squad rate table of the disposable launchers is taken
# F-16C Block 50 OCU, the Dutch SEAD F-16 (Osama 29 Dec 2026 03:20). After the squads, so that no row of an older section moves. See osama_f16_ocu_1229.py.
import osama_f16_ocu_1229
with g.scope('euro'):print('F-16 OCU 1229',json.dumps(osama_f16_ocu_1229.apply(t,g,ok,rec),ensure_ascii=False))
# BvS10 for every European country that has it, the French LRU, the Scorpion as a recon vehicle (Osama 29 Dec 2026 03:40). See osama_orders_0340_1229.py.
import osama_orders_0340_1229
with g.scope('euro'):print('ORDERS 0340 1229',json.dumps(osama_orders_0340_1229.apply(t,g,ok,rec),ensure_ascii=False))
# Rafale B F3-R with the ASMP-A for France, no PrSM on the LRU and the MARS II (Osama 29 Dec 2026 13:17-13:19). Last in the 'euro' block. See osama_orders_1317_1229.py.
import osama_orders_1317_1229
with g.scope('euro'):print('ORDERS 1317 1229',json.dumps(osama_orders_1317_1229.early(t,g,ok,rec),ensure_ascii=False))
# Armour and weapon choices that show on the models of his British packs, the Ares and the Ares Recce (Osama 29 Dec 2026 14:03-14:27). See uk_packs_1229.py.
import uk_packs_1229
with g.scope('euro'):print('UK PACKS 1229',json.dumps(uk_packs_1229.early(t,g,ok,rec),ensure_ascii=False))
# Italy's two Typhoons (Osama 30 Dec 2026 03:1x). After every other new European card, so that no unit moves. See osama_italy_typhoon_1230.py.
import osama_italy_typhoon_1230
with g.scope('euro'):print('ITALY TYPHOONS 1230',json.dumps(osama_italy_typhoon_1230.apply(t,g,ok,rec),ensure_ascii=False))
# ---------- M1E3 Abrams: a tank choice on the Abrams X card, its own armour, guns and speed; the M1147 AMP round for both (Osama 28 Dec 2026 00:10-00:12). Rows from the uk block.
# See osama_m1e3_1228.py.
import osama_m1e3_1228
with g.scope('uk'):print('M1E3 1228',json.dumps(osama_m1e3_1228.apply(t,g,ok,rec)))
# ---------- Pacific Union (Preview): a new nation with two Korean and two Japanese specs (Osama 30 Dec 2026 01:37). Dev builds only.
# Rows from the 'pacific' reserved block. See pacific_union_1230.py.
import pacific_union_1230
with g.scope('pacific'):print('PACIFIC UNION 1230',json.dumps(pacific_union_1230.nation(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
import option_ids;print('OPTION IDS',option_ids.check(g,ok))   # after the last section of 'uk': no number of a slot or option moves (saved decks; Virgil 25 Dec 2026)
import roc_hook;roc_hook.apply(t,g,ok,rec,recheck=lambda:(disposable_launchers_1123.check(t,ok,a.vanilla),weapon_coverage_check.check(t,patches,ok),unit_standards.check(t,ok,rec)),version=V)
# Shawn1989 9 Dec 2026 (#roc): MICA EM helicopter range 1250 raw (2,500 m) below its 3000 raw low altitude (tools/roc/shawn_1209.py HELI_AMMO; dev builds only).
_heli['ammo'].update(rec.get('roc_shawn_1209',{}).get('heli_ammo',{}))
_heli['ammo'].update(rec['euro_heli_ammo']);print('MICA',osama_decided_1228.check(t,ok,rec))   # Osama 28 Dec 2026: the French MICA has the Taiwanese numbers
# ROC audit 28 Nov 2026: helicopter-range.json lists (heliUnits, radarWeapons, radarAmmo) were built before ROC exists, so Land Sword II /
# Tien Kung III showed no radar icon and ROC helicopters no range circle on the card (battle ranges were already right). Add the ROC rows only
# (reserved 'roc' IDs, dev builds); nothing else in the lists changes.
from pla_graph import reserved_owner as _ro
_old={k:list(_heli[k]) for k in ('heliUnits','radarWeapons','radarAmmo')};_RW=radar_weapons_1124
# Same rules as radar_weapons_1124.apply (radar units -> their anti-air rounds, IR seekers and MGs exempt), applied to ROC rows only:
# re-running it here would trip its exempt-list guard on rows added after section 15 that are not ROC's.
_AB,_UA,_WA,_A,_W=t['AbilitiesJson'],t['UnitAbilitiesJson'],t['WeaponAmmunitionsJson'],t['AmmunitionsJson'],t['WeaponsJson']
_radar={r['UnitId'] for r in _UA.values() if r and _AB.get(r['AbilityId'],{}).get('IsRadar') and _ro('Units',r['UnitId'])=='roc'}
for _o in t['OptionsJson'].values():
    if _o and _ro('OptionsJson',_o['Id'])=='roc' and any(_AB.get(_o.get(k),{}).get('IsRadar') for k in ('Ability1Id','Ability2Id','Ability3Id')):_radar.add(t['ModificationsJson'][_o['ModificationId']]['UnitId'])
_rows=[r for r in _WA.values() if r and r.get('UnitId') in _radar and int(_A[r['AmmunitionId']].get('TargetType') or 0)&_RW.AIR]
_ex=lambda r:(r['AmmunitionId'] in set(_heli['radarExempt']) or (_A[r['AmmunitionId']].get('Seeker')==10 and r['AmmunitionId'] not in _RW.KEEP_IR)
               or _W[r['WeaponId']].get('Type') in _RW.MG)
_new={'heliUnits':_HR.contract(t)['heliUnits'],'radarAmmo':sorted({r['AmmunitionId'] for r in _rows if not _ex(r)}),
      'radarWeapons':sorted({r['WeaponId'] for r in _rows if not _ex(r)}-{r['WeaponId'] for r in _rows if _ex(r)})}
for _k,_tab in (('heliUnits','Units'),('radarWeapons','WeaponsJson'),('radarAmmo','AmmunitionsJson')):
    _add=[x for x in _new[_k] if _ro(_tab,int(x))=='roc' and x not in _old[_k]];_heli[_k]=sorted(_old[_k]+_add,key=int)
    rec.setdefault('heli_range_roc',{})[_k]=_add
ok(all(set(map(str,_old[k]))<=set(map(str,_heli[k])) for k in _old),'helicopter-range lists keep every entry after the ROC rows')
print('HELI RANGE ROC',{k:len(v) for k,v in rec['heli_range_roc'].items()})
# ---------- Ground optics Proposal W (Lateralus 28 Nov 2026 10:4x, "Ok queue up W proposal"): tiers 900/1300/1450/1650/2300/2800 -> 550/800/1050/1375/1950/2500 (Bad/Medium/Medium+ raised 30 Nov),
# one spotting cap 1075 (Exceptional 1300). After roc_hook so ROC sensor rows move too. See lateralus/optics_w_1128.py.
import optics_w_1128;spotting_caps,optics_names=optics_w_1128.apply(t,g,ok,rec)
# ---------- C-RAM tier 3 SPAAG, 110 points; SeaRAM loadout stays 200 (Lateralus 28 Nov 12:0x). See lateralus/cram_tier3_1128.py.
import cram_tier3_1128;cram_tier3_1128.apply(t,g,ok,rec)
# ---------- Test units out of release and RC builds (Lateralus 28 Nov 14:2x: "test units should never be in any release builds or RC builds"). Last
# card change, so later sections cannot add one back. See lateralus/release_content_1128.py.
# ---------- Option turrets not default (ZSD-251 double HJ-8H, Osama 28 Nov 22:4x). See option_turret_default_1128.py.
import option_turret_default_1128;option_turret_default_1128.apply(t,g,ok,rec)
# ---------- HQ-11 = PAC-3 with range 1850; HQ-22 -> PLARF, HQ-9A -> PLAN (Osama 28 Nov 22:4x). See osama_hq11_pac3_1128.py.
import osama_hq11_pac3_1128;osama_hq11_pac3_1128.apply(t,g,ok,rec)
# ---------- Stealth drones 2.2, S-70 air tab, J-50 810, FH-97A / XQ-58A Heavy CAP (Osama 28 Nov 22:3x). See osama_drones_air_1128.py.
import osama_drones_air_1128;osama_drones_air_1128.apply(t,g,ok,rec)
# ---------- Flying Tigers 55 -> 60 (Osama 28 Nov 22:2x). See osama_flying_tigers_1128.py.
import osama_flying_tigers_1128;osama_flying_tigers_1128.apply(t,g,ok,rec)
# ---------- Flying Tigers Chinese name (Osama 29 Nov 00:0x). See osama_flying_tigers_name_1129.py.
import osama_flying_tigers_name_1129;osama_flying_tigers_name_1129.apply(t,g,ok,rec)
# ---------- J-50 CAP loadouts only (Osama 29 Nov 00:1x). See osama_j50_cap_only_1129.py.
import osama_j50_cap_only_1129;osama_j50_cap_only_1129.apply(t,g,ok,rec)
# ---------- PTL-02 10 HP, 45 pts (Osama 29 Nov 00:1x). See osama_ptl02_1129.py.
import osama_ptl02_1129;osama_ptl02_1129.apply(t,g,ok,rec)
# ---------- WZ-8 300 -> 250 (Osama 29 Nov 00:2x). See osama_wz8_1129.py.
import osama_wz8_1129;osama_wz8_1129.apply(t,g,ok,rec)
# ---------- PLARF INF tab: every card Medium+ optics (Osama 28 Nov 22:1x). See osama_plarf_inf_optics_1128.py.
import osama_plarf_inf_optics_1128;osama_plarf_inf_optics_1128.apply(t,g,ok,rec)
# ---------- US Marines / Reserve Marines two cards, loadout slot removed (Osama 28 Nov 22:0x). See osama_marines_split_1128.py.
osama_marines_split_1128.finish(t,g,ok,rec)
# ---------- No China TEST units in any build (Osama 28 Nov 21:5x). See osama_china_test_units_1128.py.
import osama_china_test_units_1128;osama_china_test_units_1128.apply(t,g,ok,rec)
# ---------- F-35C MAKO options removed; B-1B <-> B-52 specs swapped (Osama 28 Nov 22:5x). See osama_air_1128.py.
import osama_air_1128;osama_air_1128.apply(t,g,ok,rec)
# ---------- Rangers RAWS, Rangers MAAWS and VDV PKP carry 2 launchers, same overall ammo (Lateralus 28 Nov 23:0x). See lateralus/two_launchers_1128.py.
import two_launchers_1128;two_launchers_1128.apply(t,g,ok,rec)
# ---------- VDV PKP sprint (Lateralus 29 Nov 09:1x). See lateralus/vdv_pkp_sprint_1129.py.
import vdv_pkp_sprint_1129;vdv_pkp_sprint_1129.apply(t,g,ok,rec)
# ---------- BARS FS 90, BARS Kornet 90, Rangers Stinger 90, Stinger team 50 (Lateralus 30 Nov 18:5x, 1 Dec 12:5x, 21:1x). See lateralus/aa_prices_1130.py.
import aa_prices_1130;aa_prices_1130.apply(t,g,ok,rec)
# ---------- AA infantry prices + QW-12 / QW-2 armour 8, AA Troopers armour 6, China MANPAD optics (Lateralus 1 Dec 13:2x, 15:0x, 21:1x). See lateralus/aa_infantry_1201.py.
import aa_infantry_1201;aa_infantry_1201.apply(t,g,ok,rec)
# ---------- Mech. Engineers Multipurpose weapon order M4A1, M590A1, SMAW-D (Lateralus 1 Dec 13:5x). See lateralus/mech_engineers_order_1201.py.
import mech_engineers_order_1201;mech_engineers_order_1201.apply(t,g,ok,rec)
# ---------- M-25 CDTE carriers DeathPriority 2 (Lateralus 1 Dec 21:4x). See lateralus/cdte_death_priority_1201.py.
import cdte_death_priority_1201;cdte_death_priority_1201.apply(t,g,ok,rec)
# ---------- SRAW MPV damage 14 -> 9, Assaultmen SRAW 65 -> 75 with loadouts +0 (Lateralus 1 Dec 23:4x, 2 Dec 11:2x). See lateralus/sraw_1201.py.
import sraw_1201;sraw_1201.apply(t,g,ok,rec)
# ---------- Chinese Airborne 6 PF-89B rounds = 6 carriers x 1 (Osama 29 Nov 04:2x, hotfix). See osama_airborne_pf89b6_1129.py.
import osama_airborne_pf89b6_1129;osama_airborne_pf89b6_1129.apply(t,g,ok,rec)
# ---------- ZSD-05 and ZBD-05 seats 8 -> 12 (Osama 29 Nov 02:3x). See osama_zsd05_zbd05_seats_1129.py.
import osama_zsd05_zbd05_seats_1129;osama_zsd05_zbd05_seats_1129.apply(t,g,ok,rec)
# ---------- ZTQ-15 tank card PLAN -> Medium CAB; J-31 card check (Osama 29 Nov 00:5x). See osama_medium_cab_1129.py.
import osama_medium_cab_1129;osama_medium_cab_1129.apply(t,g,ok,rec)
# ---------- Light Riflemen (Medium CAB) PF-89 -> PF-89B, 5 carriers (Osama 29 Nov 00:5x). See osama_light_riflemen_pf89b_1129.py.
import osama_light_riflemen_pf89b_1129;osama_light_riflemen_pf89b_1129.apply(t,g,ok,rec)
# ---------- Godswords rate of fire +11%: QTS-11 rifle + GL 4.0 -> 3.6 s between bursts (Osama 29 Nov 00:4x). See osama_godswords_rof_1129.py.
import osama_godswords_rof_1129;osama_godswords_rof_1129.apply(t,g,ok,rec)
# ---------- Light CAB description: light CAB with SF and PAP, English + Chinese (Osama 29 Nov 03:5x). See osama_light_cab_desc_1129.py.
import osama_light_cab_desc_1129;osama_light_cab_desc_1129.apply(t,g,ok,rec)
# ---------- ZBL-191 HJ-10 (Medium CAB) takes the HJ-10's final price, cards and loadouts; ZSD-05 HJ-10 140 -> 120 (Osama 29 Nov 01:3x). 0.9.9 builds and later only (next_patch.py). See osama_zbl191_hj10_1129.py.
osama_zbl191_hj10_1129.finish(t,g,ok,rec,V)
# ---------- ZZC-06 front HEAT 350 -> 200 (Osama 30 Nov 15:5x). See osama_zzc06_heat_1130.py.
import osama_zzc06_heat_1130;osama_zzc06_heat_1130.apply(t,g,ok,rec)
# ---------- No test specs in a release / RC (Osama 29 Nov 00:3x). See test_specs_release_1129.py.
import test_specs_release_1129;test_specs_release_1129.apply(t,g,ok,rec,V)
import release_content_1128;release_content_1128.apply(t,g,ok,rec,V)
# ---------- focolate's coloured unit cards for 172 China / Blue Dragon / Eurocorp units (Osama 28 Nov 18:0x). After every rename. See focolate_cards_1128.py.
import focolate_cards_1128;focolate_cards_1128.apply(t,g,ok,rec)
# ---------- J-50 card label icon: white silhouette from its model (Osama 29 Nov 00:0x 'the unit ICON'). See j50_icon_1129.py.
import j50_icon_1129;j50_icon_1129.apply(t,g,ok,rec)
# ---------- QQ bug sheet 30 Nov: AKD-10 loadout names (FA-120/142), PHL-16 salvo = ready rounds (FA-138). See qq_sheet_1130.py.
import qq_sheet_1130;qq_sheet_1130.apply(t,g,ok,rec)
# ---------- Tank pass 30 Nov (Osama 15:00): armour, prices, T-72B3AM Arena only. See tank_pass_1130.py.
import tank_pass_1130;tank_pass_1130.apply(t,g,ok,rec)
# ---------- PHL-16 300 mm BRE3 damage 33 -> 38 (Osama 30 Nov). See osama_phl16_dmg_1130.py.
import osama_phl16_dmg_1130;osama_phl16_dmg_1130.apply(t,g,ok,rec)
# ---------- LS-6 250 kg guided bomb overpressure 0 -> 5, as the GBU-54 (Osama 30 Nov). See osama_ls6_op_1130.py.
import osama_ls6_op_1130;osama_ls6_op_1130.apply(t,g,ok,rec)
# ---------- F-21 Super Tomcat card turn radius 900 (Osama 30 Nov 22:4x, from Lateralus). See lateralus_f21_turn_1130.py.
import lateralus_f21_turn_1130;lateralus_f21_turn_1130.apply(t,g,ok,rec)
# ---------- PTL-02 45 -> 35 (Osama 30 Nov 23:2x). See osama_ptl02_cost_1130.py.
import osama_ptl02_cost_1130;osama_ptl02_cost_1130.apply(t,g,ok,rec)
# ---------- QQ open-items answers 30 Nov (Osama 18:2x): Flying Tigers SDU (FA-144; the Z-9 gun is above the plb scope). See qq_answers_1130.py.
qq_answers_1130.rename(t,g,ok,rec)
# ---------- Deck budget 10000 -> 10500: +125 INF and +125 SUP points on every playable spec (Lateralus 30 Nov 17:0x, corrected 1 Dec 13:4x). See lateralus/deck_budget_1130.py.
import deck_budget_1130;deck_budget_1130.apply(t,g,ok,rec)
# ---------- Airframe prices, ECM and ECM pods from Osama's Jet pricing (ECM rule) tab (Osama 1 Dec 13:5x "1. Yes"). See osama_jet_ecm_1201.py.
import osama_jet_ecm_1201
import osama_drone_cap_1201
# ---------- US air: F-35C, EA-18G, F-21 to the USMC; spec 5 shown as Airborne; F-35A TR3 (F-35A copy) in Airborne (Osama 1 Dec 15:5x). See osama_us_air_1201.py.
import osama_us_air_1201
# ---------- F-15SE Silent Eagle in Airborne, F-15E/EX speed 900 (Osama 1 Dec 16:1x). See osama_f15se_1201.py.
import osama_f111_1201   # F-111F Aardvark card in Airborne: MiG-31BM airframe, F-15E placeholder loadouts (Osama 1 Dec 16:4x)
import osama_f15se_1201
import osama_f111_loadouts_1201   # F-111F CMO loadouts, GBU-28 = KAB-1500 clone (Osama 1 Dec 20:1x)
import osama_akd10_cm501_1201   # AKD-10 = Longbow AGM-114L, CM-501GA = LMUR, Z-21 Multirole 8x CM-501GA +160 (Osama 1 Dec 23:1x)
import osama_heli_hp_1201   # Z-10 family armour 20, health 15 (Osama 1 Dec 23:19; corrected 3 Dec from health 20)
import unit_icons_1201   # XQ-58A, F-111F, VU-T10, PHZ-11 card label icons (Osama 1 Dec 20:4x / 23:0x)
import osama_phz11_grad_1201   # PHZ-11 = the Grad's price, rounds and warhead options (Osama 1 Dec 19:3x)
# ---------- ZBD-86G: shown, 30 pts, 30 mm autocannon, HJ-73 +10 option (Osama 1 Dec 20:2x). See osama_zbd86g_1201.py.
import osama_zbd86g_1201, lateralus_zbd86_hj73_1213, lateralus_heli_aam_1213, lateralus_zbd86g_ac_1213
# ---------- Grad / PHZ-11 / Lynx MRL: range 2700 m card, HE 9 dmg / 25 pen, 160 / 160 / 100 pts, Lynx MRL 2 cards (Osama 1 Dec 23:2x). See osama_light_mlrs_1201.py.
import osama_light_mlrs_1201
import osama_z20_akd9_1202   # Z-20KA / Z-20T AKD-10 -> AKD-9 semi-active (Osama 2 Dec 00:17)
import osama_heli_atgm_reload_1202   # PLA helicopter AKD-9 / HJ-8 / AKD-11 pause 24-64 s -> vanilla heli 1.5-2 s (Osama 2 Dec 00:28)
import osama_phl16_bre_1202   # PHL-16 BRE3 = Smerch guided HE clone, BRE6/BRE8 48 -> 38; next patch only (Osama 2 Dec 01:0x)
import osama_mlrs_no_cover_1202   # every MLRS rocket IgnoreCover -> 0 except Zubr Ogon; next patch only (Osama 2 Dec 01:0x)
import osama_howitzer_cover_1202   # every howitzer shell with ignore cover -> 0.30; next patch only (Osama 2 Dec 01:1x)
import osama_m8_smoke_1202
import osama_no_laser_1202
import osama_hj10_nlos_speed_1203
import osama_z9_z11_no_laser_1203
import lateralus_ifv_supply_x2_1203
import osama_qq_fixes_1202   # QQ sheet: ZBD-86 BMP-1 armour, PL-15C 4500, J-5/J-6 pod salvo = magazine, ZTZ-98 to Rocket Force (Osama 2 Dec 14:0x)   # M8 AGS + M8 Thunderbolt get the M10 Booker's smoke x1 (Osama 2 Dec 13:1x)
with g.scope("plb"):osama_jet_ecm_1201.apply(t,g,ok,rec);osama_drone_cap_1201.apply(t,g,ok,rec);osama_us_air_1201.apply(t,g,ok,rec);osama_f15se_1201.apply(t,g,ok,rec);osama_f111_1201.apply(t,g,ok,rec);osama_f111_loadouts_1201.apply(t,g,ok,rec);osama_phz11_grad_1201.finish(t,g,ok,rec,V);unit_icons_1201.apply(t,g,ok,rec);osama_akd10_cm501_1201.apply(t,g,ok,rec);osama_heli_hp_1201.apply(t,g,ok,rec);osama_zbd86g_1201.apply(t,g,ok,rec);lateralus_zbd86_hj73_1213.apply(t,g,ok,rec);lateralus_heli_aam_1213.apply(t,g,ok,rec);lateralus_zbd86g_ac_1213.apply(t,g,ok,rec);osama_light_mlrs_1201.apply(t,g,ok,rec);osama_z20_akd9_1202.apply(t,g,ok,rec);osama_heli_atgm_reload_1202.apply(t,g,ok,rec);osama_phl16_bre_1202.apply(t,g,ok,rec,V);osama_mlrs_no_cover_1202.apply(t,g,ok,rec,V);osama_howitzer_cover_1202.apply(t,g,ok,rec,V);osama_m8_smoke_1202.apply(t,g,ok,rec);osama_no_laser_1202.apply(t,g,ok,rec);osama_hj10_nlos_speed_1203.apply(t,g,ok,rec);osama_z9_z11_no_laser_1203.apply(t,g,ok,rec);lateralus_ifv_supply_x2_1203.apply(t,g,ok,rec);osama_qq_fixes_1202.apply(t,g,ok,rec)
import osama_z10k_no_akd10_1203;osama_z10k_no_akd10_1203.apply(t,g,ok,rec)   # Z-10K: no AKD-10 loadouts, AKD-9 default (Osama 3 Dec 09:39)
import osama_cm501_javelin_1203;osama_cm501_javelin_1203.apply(t,g,ok,rec)   # CM-501GA vehicles only, Javelin damage/pen; Z-21 'Long range anti-armor' (Osama 3 Dec 09:4x)
import osama_csz181_name_1203;osama_csz181_name_1203.apply(t,g,ok,rec)   # CSK-181 transport card shows CSZ-181 (Osama 3 Dec 21:4x)
import shawn_ztz99b2_1204;shawn_ztz99b2_1204.apply(t,g,ok,rec)   # ZTZ-99A sides 150/200 + Full Upgrade Package ZTZ-99B2 (Shawn 4 Dec 22:4x)
import shawn_ztz96b1_1206;shawn_ztz96b1_1206.apply(t,g,ok,rec)   # ZTZ-96B1: GL-6 APS option +60 on the ZTZ-96B (Shawn 6 Dec 16:1x, Osama 16:2x)
import osama_ptl02_ly1_1203;osama_ptl02_ly1_1203.apply(t,g,ok,rec)   # PTL-02 AP 275/225; LY-1 rate of fire 40 (Osama 3 Dec 21:5x)
import osama_type100_aps_1203;osama_type100_aps_1203.apply(t,g,ok,rec)   # Type 100 CSV APS +60, CH-901 + APS +120 (Osama 3 Dec 22:0x)
import osama_phl16_supply_1203;osama_phl16_supply_1203.apply(t,g,ok,rec)   # PHL-16 370 mm rocket supply 165 -> 500 kg (Osama 3 Dec 23:1x)
import osama_china_arty_supply_1203;osama_china_arty_supply_1203.apply(t,g,ok,rec)   # SR-5 220 mm 300 kg, PLL-05 120 mm gun-mortar 20 kg (Osama 3 Dec 23:3x)
import osama_lsdw_99g_99ii_1204;osama_lsdw_99g_99ii_1204.apply(t,g,ok,rec)   # LSDW on ZTZ-99G and ZTZ-99-II +60 -> +80 (Osama 4 Dec 06:3x)
# HE/HEAT split (he_split_1204, Osama 4 Dec 07:3x) removed for 0.9.12-dev.1: the overpressure rework replaces it (Lateralus 8 Dec, overpressure_rework_1208 below).
import lateralus_sead_cone_1204;lateralus_sead_cone_1204.apply(t,g,ok,rec)   # SEAD seeker cone 30 -> 35 (Lateralus 4 Dec 12:2x-12:3x)
import osama_jrvg_missiles_1204;osama_jrvg_missiles_1204.apply(t,g,ok,rec)   # JRVG-1 proximity round engages missiles, not ballistic (Osama 4 Dec 15:1x)
import osama_ztz99_tusk_1205;osama_ztz99_tusk_1205.apply(t,g,ok,rec)   # ZTZ-99 family on the Abrams SEP v2 TUSK body: QJC-88 + LSDW cupolas, B2 30 mm on the turret (Osama 5 Dec 04:5x, dev test)
# ---------- Range rework: Long-Range SAM Radar SAMs + optics +10%, SEAD +10%, artillery/MLRS x 5200/5500 (Lateralus 3 Dec). See lateralus/range_rework_1203.py.
import range_rework_1203;range_rework_1203.apply(t,g,ok,rec)
# ---------- SEAD plane prices (Lateralus 3 Dec 13:4x). See lateralus/sead_prices_1203.py.
import sead_prices_1203;sead_prices_1203.apply(t,g,ok,rec)
# ---------- Fire Dragon 480: PHL-191 unitary, off the SR-5 (Lateralus 6 Dec 14:0x). See lateralus/fire_dragon_480_1206.py.
import fire_dragon_480_1206;print('FD-480',fire_dragon_480_1206.apply(t,g,ok,rec))
# ---------- LY-1 4-pulse salvo as one burst, SPAAG burst refill (Lateralus 6 Dec 19:0x option B). See lateralus/ly1_salvo4_1206.py.
import ly1_salvo4_1206;print('LY-1 SALVO4',ly1_salvo4_1206.apply(t,g,ok,rec))
# ---------- KEEP LAST among data sections: the game's WeaponCoverage rule again, on the final patches. The first run (above, ~line 1022) misses
# sections added after it: 0.9.11-dev.30 shipped an SR-5 turret link without its ammo row and the game applied no Freedom Arrow data (Lateralus 6 Dec 14:2x).
rec['weapon_coverage_rows_final']=weapon_coverage_check.check(t,patches,ok)
import osama_ty90_gap_1206;osama_ty90_gap_1206.apply(t,g,ok,rec)   # TY-90 3-4 s between shots like the other helicopter AAMs (Osama 6 Dec 16:1x)
# ---------- S-70 Okhotnik = X-47B airframe, now and later (Osama 30 Nov 20:1x). KEEP THIS AFTER EVERY OTHER DATA MODULE. See s70_x47_clone_1130.py.
import s70_x47_clone_1130;s70_x47_clone_1130.apply(t,g,ok,rec)
# Unit standards on the final data (docs/development/UNIT-STANDARDS.md, Lateralus 26 Nov 2026): fails on a new squad that breaks the launcher or
# one-name-one-damage rules, and rebuilds the disposable-launcher squad rate table (squad-reload.json) from this build's squads.
squad_reload=unit_standards.check(t,ok,rec)
_old=json.loads(z.read('UserData/FreedomArrow/squad-reload.json'))['squads'];_new=squad_reload['squads']
print('SQUAD RELOAD',len(_old),'->',len(_new),'entries; changed',sorted(k for k in _old if k in _new and _old[k]!=_new[k]),'added',len(set(_new)-set(_old)),'gone',sorted(set(_old)-set(_new)))
# HEAT crits for infantry and ground launchers only (Osama 30 Nov 14:2x). See crit_heat_1130.py.
import crit_heat_1130;crit_heat=crit_heat_1130.build(t,ok,rec)
# 3 Dec 2026 (Lateralus, thread 1572962048705429598: "HQ-13 needs radar trait on its missile, and it is missing helicopter range on its missile, it
# should have 200 - 2100 m helicopter range"): the ammo, heliUnits and radar lists were taken at sections 12-15 (ROC rows added above). Every unit,
# weapon and round added later (Light Brigade incl. HQ-13, HQ-22, Type 100, Lynx, UK/WARNO test cards ...) was missing: 25 rounds had no
# Helicopter Range card line, 105 units no helicopter range circle, HQ-22 and HQ-13 no radar trait. Card only: in battle an unlisted round already
# used its LowAltRange, and HQ-13 / HQ-22 already got the radar bonus (not in radarExempt). Refresh from the final tables: add what is missing,
# remove nothing. radarExempt is not changed (no battle change); IR rounds outside KEEP_IR still get no trait.
_c=_HR.contract(t);_n0={k:len(_heli[k]) for k in ('ammo','heliUnits','radarWeapons','radarAmmo')}
_heli['ammo'].update({k:v for k,v in _c['ammo'].items() if k not in _heli['ammo']})
_heli['heliUnits']=sorted(set(_heli['heliUnits'])|set(_c['heliUnits']))
_radar={r['UnitId'] for r in _UA.values() if r and _AB.get(r['AbilityId'],{}).get('IsRadar')}
for _o in t['OptionsJson'].values():
    if _o and any(_AB.get(_o.get(k),{}).get('IsRadar') for k in ('Ability1Id','Ability2Id','Ability3Id')):_radar.add(t['ModificationsJson'][_o['ModificationId']]['UnitId'])
_rows=[r for r in _WA.values() if r and r.get('UnitId') in _radar and int(_A[r['AmmunitionId']].get('TargetType') or 0)&_RW.AIR]
_heli['radarAmmo']=sorted(set(_heli['radarAmmo'])|{r['AmmunitionId'] for r in _rows if not _ex(r)})
_heli['radarWeapons']=sorted(set(_heli['radarWeapons'])|({r['WeaponId'] for r in _rows if not _ex(r)}-{r['WeaponId'] for r in _rows if _ex(r)}))
rec['heli_range_final']={k:len(_heli[k])-_n0[k] for k in _n0}
ok(_heli['ammo'].get('3000006')==1050.0 and _A[3000006]['MinimalRange']==100.0 and _A[3000006]['HUDName']=='HQ-13 ammunition',
   ('HQ-13 helicopter range 100-1050 raw = 200-2100 m on the card',_heli['ammo'].get('3000006'),_A[3000006].get('MinimalRange')))
ok({3000008,3000010,3000011}<=set(_heli['radarWeapons']) and 6008 in _heli['heliUnits'] and 3000006 not in _heli['radarExempt'],'HQ-13 and HQ-22 radar trait, HQ-13 range circle')
ok(set(map(int,_c['ammo']))<=set(map(int,_heli['ammo'])) and set(_c['heliUnits'])<=set(_heli['heliUnits']),'helicopter-range lists cover the final tables')
print('HELI RANGE FINAL',rec['heli_range_final'])
# ---------- JRVG-1 proximity round: helicopter/low 2100 m, high 1600 m, dispersion like its other round (Lateralus 6 Dec 18:5x). See lateralus/jrvg_prox_range_1206.py.
import jrvg_prox_range_1206;print('JRVG PROX',jrvg_prox_range_1206.apply(t,g,ok,rec,_heli))
# ---------- Sniper / anti-materiel rate of fire by distance (Lateralus 7 Dec 11:0x). See lateralus/sniper_rof_1207.py and runtime-qa/SniperRof.cs.
import sniper_rof_1207;sniper_rof=sniper_rof_1207.build(t,ok,rec)
# ---------- TOW-BB ignore cover 0.25 (Lateralus 6 Dec 19:0x). See lateralus/tow_bb_cover_1206.py.
import tow_bb_cover_1206;print('TOW-BB COVER',tow_bb_cover_1206.apply(t,g,ok,rec))
# Antelope (roc.py): Lateralus 3 Dec 18:0x option B (no radar, Sosna ranges), then Tim Gery 3 Dec 19:5x: mobile SA radar 60. Dev builds only (ROC rows).
_ant=[u for u,v in U.items() if v and v.get('HUDName')=='Antelope']
if _ant:
    _tc=[_A[r['AmmunitionId']] for r in _WA.values() if r and r.get('UnitId')==_ant[0] and _A[r['AmmunitionId']]['HUDName']=='TC-1L Sky Sword I']
    # Tim Gery 3 Dec 19:5x (#roc): mobile SA radar 60 'Radar SHORAD' and fire on the move; TC-1L back to 1050/775 raw; the radar trait and range bonus apply.
    _antab=[r['AbilityId'] for r in _UA.values() if r and r['UnitId']==_ant[0] and _AB.get(r['AbilityId'],{}).get('IsRadar')]
    _tw=[r for r in _WA.values() if r and r.get('UnitId')==_ant[0] and _A[r['AmmunitionId']]['HUDName']=='TC-1L Sky Sword I']
    ok(_antab==[60] and not _AB[60].get('IsRadarStatic') and _tc and all((x['LowAltRange'],x['HighAltRange'])==(1050.0,775.0) for x in _tc)
       and all(t['WeaponsJson'][r['WeaponId']].get('CanShootOnTheMove') for r in _tw) and all(r['WeaponId'] in _heli['radarWeapons'] for r in _tw)
       and not any(x['Id'] in _heli['radarExempt'] for x in _tc),
       ('Antelope mobile radar 60, TC-1L 1050/775 raw, on the move, radar trait',_antab,[(x['Id'],x['LowAltRange'],x['HighAltRange'],x.get('Seeker')) for x in _tc]))
    print('ANTELOPE',_ant[0],'TC-1L',[(x['Id'],x['LowAltRange'],x['HighAltRange']) for x in _tc])
# Tim Gery 5 Dec 04:5x (#roc, roc.py): Land Sword II TC-2 SAM 25% faster than the SLAMRAAM AIM-120 = MaxSpeed 750, Acceleration 375 (2700 on the
# card, MaxSpeed x 3.6; replaces the 3 Dec 1200 / 600, which showed 4320). Dev builds only (ROC rows).
_lsw=[u for u,v in U.items() if v and v.get('HUDName')=='Land Sword II']
if _lsw:
    _t2=[_A[r['AmmunitionId']] for r in _WA.values() if r and r.get('UnitId')==_lsw[0] and _A[r['AmmunitionId']]['HUDName']=='TC-2 Sky Sword II']
    ok(_t2 and all((x['MaxSpeed'],x['Acceleration'],x['BurnTime'],x['LowAltRange'],x['HighAltRange'])==(750.0,375.0,3.35,1100.0,900.0) for x in _t2)
       and not [r for r in _WA.values() if r and r['AmmunitionId'] in {x['Id'] for x in _t2} and r['UnitId'] not in {u for u,v in U.items() if v and v.get('HUDName') in ('Land Sword II','Land Sword II v2')}],   # + the v2 Arsenal-comparison copy (4 Dec)
       ('TC-2 SAM 750 / 375, Land Sword II only',[(x['Id'],x['MaxSpeed'],x['Acceleration']) for x in _t2]))
    print('TC-2 SAM',[(x['Id'],x['MaxSpeed'],x['Acceleration'],x['BurnTime']) for x in _t2])
# ---------- Ground anti-air price cut (Lateralus 5 Dec 21:1x, 'queue it up'; sheet 1yBX69K2). See lateralus/aa_price_1205.py.
import aa_price_1205;aa_price_1205.apply(t,g,ok,rec)
# ---------- J-50 ECM 45% -> 50% (Osama 9 Dec 00:3x 'J-50 should be 50% ecm'). See osama_j50_ecm_1209.py.
import osama_j50_ecm_1209;osama_j50_ecm_1209.apply(t,g,ok,rec)
# ---------- Ground anti-air prices, second pass (Lateralus 7 Dec, "queue it for rc.5"). See lateralus/aa_price_1207.py.
import aa_price_1207;aa_price_1207.apply(t,g,ok,rec)
# C-RAM 110 points, SeaRAM loadout stays 160 (Lateralus 28 Dec 2026). See lateralus/cram_price_1228.py.
import cram_price_1228;cram_price_1228.apply(t,g,ok,rec)
# ---------- 0.9.12-dev.1 (Lateralus 8 Dec 07:3x): MANPADS squads 4 -> 6 cards; ground ballistic/cruise missile resupply 60 -> 90 s; support-tab HP cap 14.
import manpads_cards_1208;manpads_cards_1208.apply(t,g,ok,rec)
import ground_missile_resupply_1208;ground_missile_resupply_1208.apply(t,g,ok,rec)
import support_hp_1208;support_hp_1208.apply(t,g,ok,rec)
# ---------- MTL-30 icon + loadout name on the Green Berets Punishers (Lateralus 8 Dec 13:0x, thread Lateralus UI). See lateralus/mtl30_1208.py.
import mtl30_1208;mtl30_1208.apply(t,g,ok,rec)
# ---------- Overpressure rework (Lateralus 8 Dec 15:3x 'queue up the proposal for dev.1'): HE/HEAT split out, overpressure back and scaled by explosive
# mass (155 mm = 15 m), squared sliding scale in OverpressureBlend.cs. See lateralus/overpressure_rework_1208.py.
import overpressure_rework_1208;overpressure_rework_1208.apply(t,g,ok,rec)
# ---------- 0.9.12-dev.2 (Lateralus 8 Dec 17:5x, from his Calculator): overpressure radius x2. See lateralus/overpressure_x2_1208.py; 25% HEAT + KE basis in OverpressureBlend.cs.
import overpressure_x2_1208;overpressure_x2_1208.apply(t,g,ok,rec)
# ---------- 0.9.12-dev.3 (Lateralus 9 Dec 00:2x 'Lets go with option B'): artillery overpressure ring x2 again (+ 10% HEAT basis in OverpressureBlend.cs). See lateralus/overpressure_arty_x2_1209.py.
import overpressure_arty_x2_1209;overpressure_arty_x2_1209.apply(t,g,ok,rec)
# ---------- 0.9.12-dev.3 (Lateralus 9 Dec 00:3x 'queue it'): 122 mm rockets 60 m, 107 mm rockets 35 m overpressure by explosive mass. See lateralus/overpressure_rockets_1209.py.
import overpressure_rockets_1209;overpressure_rockets_1209.apply(t,g,ok,rec)
# ---------- 0.9.12-dev.2 (Lateralus 8 Dec 21:2x): overpressure + blast radius by yield for the 36 other HE rounds. See lateralus/overpressure_other_1208.py.
import overpressure_other_1208;overpressure_other_1208.apply(t,g,ok,rec)
# ---------- 0.9.12-dev.2 (Lateralus 8 Dec 22:0x 'lets test the LY-1 fix'): LY-1 pulse without its proximity fuse. See lateralus/ly1_nofuse_1208.py.
import ly1_nofuse_1208;print('LY-1 NOFUSE',ly1_nofuse_1208.apply(t,g,ok,rec))
# ---------- 0.9.12-dev.4 (Lateralus 9 Dec 11:0x 'go and build the next dev build'): intercept guns fuse 5 / blast 10, Tunguska blast 5 as the
# comparison, LY-1 fuse 15 / blast 20. See lateralus/spaag_fuse_test_1209.py.
import spaag_fuse_test_1209
for _k,_v in spaag_fuse_test_1209.apply(t,g,ok,rec).items():print('SPAAG FUSE',_k,_v)
# ---------- Lateralus 9 Dec 12:1x: QBZ-192 suppressed (Silent + AK-74 SSO suppressed sound). See lateralus/qbz192_suppressed_1209.py.
import qbz192_suppressed_1209;print('QBZ192 SUPPRESSED',qbz192_suppressed_1209.apply(t,g,ok,rec))
# ---------- Lateralus 9 Dec 15:4x 'queue it': HJ-73 / HJ-73D burn 4 -> 9.5 s so they reach their range. See lateralus/hj73_burn_1209.py.
import hj73_burn_1209;print('HJ73 BURN',hj73_burn_1209.apply(t,g,ok,rec))
# ---------- Mortar HE Ignore Cover -> 0 (Osama 9 Dec 19:1x 'cue up the ignore cover removal on mortars for Dev but again does not go live before being
# checked'). See osama_mortar_ic_1209.py.
# Approved for release by Lateralus 10 Dec 11:3x PST (thread Lateralus4: "Yes I approve this change for release"): every build, RC and release too.
import osama_mortar_ic_1209
for _k,_v in osama_mortar_ic_1209.apply(t,g,ok,rec).items():print('MORTAR IC',_k,_v)
# ---------- JRVG-1: AP round out, HE penetration 60 -> 100 (Osama 9 Dec 20:0x 'Ok 100 is a good starting place for now'). Dev builds only until
# checked, like the mortar change. See osama_jrvg_he_1209.py.
# Approved for release by Lateralus 10 Dec 11:3x PST (thread Lateralus4: "Yes I approve this change for release"): every build.
import osama_jrvg_he_1209
print('JRVG HE',osama_jrvg_he_1209.apply(t,g,ok,rec))
# ---------- ROC M110A2 price 170, range 4,000 m, reload 24-30 s, aim 20-24 s (Tim Gery 10 Dec 01:5x #roc). See tools/roc/m110a2_1210.py. After the
# artillery passes (range rework, overpressure x2) that change round 481 by ID, so the M110A2's own copy of it starts from the final 481. ROC is dev only.
if roc_hook.dev_version(V):
    import importlib.util as _iu;_s=_iu.spec_from_file_location('roc_m110a2',ROOT/'tools/roc/m110a2_1210.py');_m=_iu.module_from_spec(_s);_s.loader.exec_module(_m)
    with g.scope('roc'):print('ROC M110A2 1210',_m.apply(t,g,ok,rec))
    # Thunderbolt-2000 180mm HE damage 16 (Tim Gery 10 Dec 02:0x #roc). See tools/roc/tb2000_he_1210.py.
    _s=_iu.spec_from_file_location('roc_tb2000_he',ROOT/'tools/roc/tb2000_he_1210.py');_m=_iu.module_from_spec(_s);_s.loader.exec_module(_m)
    with g.scope('roc'):print('ROC TB2000 HE 1210',_m.apply(t,g,ok,rec))
# ---------- Chinese descriptions for the Medium CAB, Light CAB and Amphibious CAB (SmallWD, localization team, 3 Dec 2026 20:3x PST, thread
# 1578265945716293744). See smallwd_spec_zh_1203.py.
import smallwd_spec_zh_1203;smallwd_spec_zh_1203.apply(t,g,ok,rec)
# ---------- English descriptions for the same 3 specs, rewritten to match that Chinese (Osama 4 Dec 2026 17:0x PST, same thread). See osama_spec_en_1204.py.
import osama_spec_en_1204;osama_spec_en_1204.apply(t,g,ok,rec)
rec['verified']='data checks only'
# ---------- MGM-166 LOSAT optics Medium -> Medium Plus (Lateralus 10 Dec 13:0x, thread Lateralus2). See lateralus/losat_optics_1210.py.
import losat_optics_1210;print('LOSAT OPTICS 1210',losat_optics_1210.apply(t,g,ok,rec))
# ---------- PLA optics: ZBL-191, ZBD-251, Lynx IFV Medium -> Medium+; ZTZ-99A Good -> Medium+, its ZTZ-99B/99B2 loadouts stay Good (Lateralus 12 Dec
# 14:5x, thread Lateralus). See lateralus/optics_1212.py.
import optics_1212;print('OPTICS 1212',optics_1212.apply(t,g,ok,rec))
# ---------- Mortar rework, part 2: range/dispersion for every mortar, fill-based damage, supply and PLL-05 counts (last, so nothing overwrites it).
print('MORTAR REWORK finish',mortar_rework_1210.finish(t,g,ok,rec))
# ---------- 9K51 Grad HE: 152 mm shell damage 12, supply 150 per rocket, no IgnoreCover (Lateralus 11 Dec 17:4x, thread Lateralus3). After the mortar
# rework finish so nothing later overwrites it. See lateralus/grad_152_1211.py.
import grad_152_1211;print('GRAD 152 1211',grad_152_1211.apply(t,g,ok,rec))
# Lateralus 14 Dec 2026, Lateralus3. Apply after the earlier QN-202 default of 18.
import whistling_qlu_1214;print('WHISTLING / QLU-11',whistling_qlu_1214.apply(t,g,ok,rec))
# Lateralus 15 Dec. Recheck the final squad links after the Mountain Leopards swap.
import pla_balance_1215;print('PLA BALANCE 1215',pla_balance_1215.apply(t,g,ok,rec))
import supply_cards_1215;print('SUPPLY CARDS 1215',supply_cards_1215.apply(t,g,ok,rec))
# Lateralus 19 Dec 2026: ARWEN 37 smoke round gets a smoke effect (live logs: 'Smoke collection is null'). See arwen_smoke_vfx_1219.py.
import arwen_smoke_vfx_1219;print('ARWEN SMOKE VFX 1219',arwen_smoke_vfx_1219.apply(t,g,ok,rec))
# ---------- ZTZ-99A: every protection option names its armour, so the ZTZ-99B2 package's 500 HEAT sides do not stay on the other loadouts
# (Osama 20 Dec 17:01). Late: after shawn_ztz99b2_1204 and every other section that adds options. See option_armor_1220.py.
import option_armor_1220;option_armor_1220.apply(t,g,ok,rec)
# Lateralus, 16 Dec. Keep dev.9 settings across builds. Only development also has the ROC card.
_pac2_expected = {163, 5050} if roc_hook.dev_version(V) else {163}
_pac2 = t['AmmunitionsJson'][154]
_pac2_users = {r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['AmmunitionId'] == 154}
ok(_pac2_users == _pac2_expected and all(t['Units'][i]['HUDName'] == 'Patriot PAC-2' for i in _pac2_users),
   ('PAC-2 card links', _pac2_users))
ok((_pac2['Acceleration'], _pac2['BurnTime'], _pac2['MaxSpeed']) == (300, 4.6, 800), 'PAC-2 dev.5 baseline')
g.put('AmmunitionsJson', 154, {'Acceleration': 400.0, 'BurnTime': 4.0})
ok((_pac2['Acceleration'], _pac2['BurnTime'], _pac2['MaxSpeed']) == (400, 4.0, 800), 'PAC-2 final values')

# Lateralus, 15 Dec. Only the three 2,850 m cards and the 48N6P-01 option.
for _aid, _label, _uid, _burn in (
    (211, '9M82MD', 156, 5.1),
    (220, '40N6', 227, 5.1),
    (2014556, 'HQ-9B missile', 911, 5.1),
    (548, '48N6P-01', 466, 4.9),
):
    _row = t['AmmunitionsJson'][_aid]
    _users = {r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['AmmunitionId'] == _aid}
    ok(_users == {_uid} and _row['HUDName'] == _label, ('LR card links', _label, _users))
    ok(_row['BurnTime'] == 4.6, ('LR burn time before', _label))
    g.put('AmmunitionsJson', _aid, {'BurnTime': _burn})
    ok(_row['BurnTime'] == _burn and _row['Acceleration'] == 300, ('LR card after', _label))

# ---------- ZBD-251: 40 mm gun first on its turret, HJ-16 2, ABZ-13 3, as vanilla IFVs (Osama 20 Dec 20:5x: "the zbd-251 won't shoot its
# autocannon if the HE atgm is being fired"). See osama_zbd251_priority_1220.py.
import osama_zbd251_priority_1220;print('ZBD-251 PRIORITY 1220',json.dumps(osama_zbd251_priority_1220.apply(t,g,ok,rec)))
# ---------- ZSD-251 gets its own unit icon (Osama 20 Dec 22:3x: "can you make a unit icon for the ZSD-251? right now it uses the ZBD"). See
# osama_zsd251_icon_1220.py.
import osama_zsd251_icon_1220;print('ZSD-251 ICON 1220',json.dumps(osama_zsd251_icon_1220.apply(t,g,ok,rec)))
# Object 195 unit icon (Osama 21 Dec 17:4x: "make the object 195 icon"). See osama_object195_icon_1221.py.
import osama_object195_icon_1221;print('OBJECT 195 ICON 1221',json.dumps(osama_object195_icon_1221.apply(t,g,ok,rec)))
# ---------- J-36 fuel 360 / 120, the J-20's (Osama 20 Dec 22:1x: "J-36 should have extended fuel range ... the 360/120 level"). See
# osama_j36_fuel_1220.py.
import osama_j36_fuel_1220;print('J-36 FUEL 1220',json.dumps(osama_j36_fuel_1220.apply(t,g,ok,rec)))
# ---------- PL-17 / PL-21 / HJ-10 pictures face right in the weapon list and the loadout list (Osama 20 Dec 21:3x: "PL-21 and PL-17 are
# poiting the wrong way in their icons and even loadout icons"). Files + a loadout address; see osama_pl_icons_1220.py.
import osama_pl_icons_1220;print('PL ICONS 1220',json.dumps(osama_pl_icons_1220.apply(t,g,ok,rec)))
# ---------- ZTQ-15: 40 mm AGL before the 12.7 mm HMG on the shared turret part (Osama 20 Dec 21:2x: "if we priority swap the hmg and agl it
# should let us shoot the agl"). See osama_ztq15_agl_priority_1220.py.
import osama_ztq15_agl_priority_1220;print('ZTQ-15 AGL PRIORITY 1220',json.dumps(osama_ztq15_agl_priority_1220.apply(t,g,ok,rec)))
# ---------- Z-10 family PL-7 and PL-5E: helicopter timing, as the 13 Dec PL-9 / PL-10 fix (Osama 20 Dec 20:5x: "PL-7 on Z-10k reload seems
# overly long too"). See osama_heli_aam_1220.py.
import osama_heli_aam_1220;print('HELI AAM 1220',json.dumps(osama_heli_aam_1220.apply(t,g,ok,rec)))
# ---------- J-20 / J-20S / J-50: the two PL-10 of the PL-12 and PL-16 loadouts fire like those of the PL-15 loadout (Osama 23 Dec 03:20: "Why should
# swapping other parts of your loadout change pl-10 speed"). See osama_pl10_pair_1223.py.
import osama_pl10_pair_1223;print('PL-10 PAIR 1223',json.dumps(osama_pl10_pair_1223.apply(t,g,ok,rec)))
# ---------- ROC Tien Kung III range 2,750 m and burn time 4.9 s, the 48N6P-01's, price 220 (28 Dec; Osama 20 Dec 19:51 PST: "Tien Kung III should have
# 2750m range like the S-300PM2 with the 48N6P-01 missiles"; 20:2x: "it should get the increased burn time 4.9s, we should reprice it to 230").
# After the range rework, the AA price pass and the block above, which set these rows. See tools/roc/osama_tk3_range_1220.py. ROC is dev only.
if roc_hook.dev_version(V):
    import importlib.util as _iu;_s=_iu.spec_from_file_location('roc_osama_tk3_range_1220',ROOT/'tools/roc/osama_tk3_range_1220.py');_m=_iu.module_from_spec(_s);_s.loader.exec_module(_m)
    with g.scope('roc'):print('ROC OSAMA TK3 RANGE 1220',json.dumps(_m.apply(t,g,ok,rec)))

# ---------- China transport options always seat at least one loadout of the squad (Godswords lose the CSK-131 and ZSL-92), Sky Wolf Commandos lose the
# ZSL-92, Ambush Team 40 -> 50 (Lateralus 20 Dec 20:48, thread Lateralus). Late: after every section that adds transports, squads or seats.
# The seat rule is checked again on the final tables below. See lateralus/transport_seats_1220.py.
import transport_seats_1220;print('TRANSPORT SEATS 1220',json.dumps(transport_seats_1220.apply(t,g,ok,rec),ensure_ascii=False))
# ---------- DF-17/ZF and LRHW Dark Eagle: burn time 8 s -> 6 s (Lateralus 20 Dec 21:5x, thread Lateralus2: "lower the Dark Eagle and DF-17 burn
# time from 8s -> 6s"). See lateralus/hypersonic_burn_1220.py.
import hypersonic_burn_1220;print('HYPERSONIC BURN 1220',json.dumps(hypersonic_burn_1220.apply(t,g,ok,rec)))
# Long-range SAM prices, 40N6 supply 250 -> 350 kg, Dark Eagle US voice (Lateralus 21 Dec 15:2x, thread 1580640410185764885). See lateralus/sam_prices_1221.py.
import sam_prices_1221;print('SAM PRICES 1221',json.dumps(sam_prices_1221.apply(t,g,ok,rec)))
# SAM prices, HQ-22 and HQ-9C missiles, radar guns 2 interceptions per burst (Lateralus 21 Dec 17:3x, thread 1572962048705429598). See lateralus/sam_prices_1221b.py.
import sam_prices_1221b;print('SAM PRICES 1221B',json.dumps(sam_prices_1221b.apply(t,g,ok,rec)))
# Sea Dragons QCQ-05 ammunition 20 -> 160 per man (Lateralus 26 Dec 15:1x, thread 1568104480459722894). See lateralus/sea_dragons_ammo_1226.py.
import sea_dragons_ammo_1226;print('SEA DRAGONS AMMO 1226',json.dumps(sea_dragons_ammo_1226.apply(t,g,ok,rec)))
# M72A7 LAW suppression 132 -> 33, as the M72A10 (Lateralus 26 Dec 19:06, thread 1568104480459722894). See lateralus/m72a7_stress_1226.py.
import m72a7_stress_1226;print('M72A7 STRESS 1226',json.dumps(m72a7_stress_1226.apply(t,g,ok,rec)))
# Infantry launchers: own damage against infantry (M72A7 4, C90 6, PG-9V 4, SRAW MPV 9), SRAW MPV 9 -> 15 against vehicles; Kestrel HESH suppression 33
# (Lateralus 26 Dec 20:55 "go", thread 1568104480459722894). See lateralus/launcher_damage_1226.py.
import launcher_damage_1226;infantry_damage=launcher_damage_1226.apply(t,g,ok,rec,crit_heat);print('LAUNCHER DAMAGE 1226',json.dumps(rec['launcher_damage_1226']))
# Infantry rebalance 1 and 2: one main gun per soldier, half ammunition for two-gun men of small elite teams, buffed slugs 7.0 -> 5.5
# (Lateralus 26 Dec 21:14 go, thread 1568104480459722894). See lateralus/infantry_main_guns_1226.py.
import infantry_main_guns_1226;print('MAIN GUNS 1226',json.dumps(infantry_main_guns_1226.apply(t,g,ok,rec),ensure_ascii=False))
# AIM-424 Malice on the F-35C: one to a bay beside the bay's AMRAAM, the R-37's numbers, 40 a bay (Osama 26 Dec 21:43: "I wanted it to be a r37 like
# missile but it goes the f-35c ... add it to the game as a missile option"). New rows last in the plb block. See osama_malice_1226.py.
import osama_malice_1226;print('MALICE 1226',json.dumps(osama_malice_1226.apply(t,g,ok,rec)))
# F-35A / B / C / A TR3: both AMRAAM on one bay station, the Sidewinders on the other, none of them drawn; the wingtip mounts 5 and 6 the model never had are
# used no more (Osama 27 Dec 00:12: "instead of 2 bay stations with an aim-120 each, it's 2 aim-120's in one bay", "I don't want any of the AIM-120's or 9's
# displayed", "add it to the next rc"). After the Malice, whose options are bay options. See osama_f35_sidewinders_1227.py.
import osama_f35_sidewinders_1227;print('F-35 SIDEWINDERS 1227',json.dumps(osama_f35_sidewinders_1227.apply(t,g,ok,rec)))
# VU-T10: one smoke charge, 45 -> 50 points (Osama 27 Dec 02:11, QQ FA-153). See osama_vut10_smoke_1227.py.
import osama_vut10_smoke_1227;print('VU-T10 SMOKE 1227',json.dumps(osama_vut10_smoke_1227.apply(t,g,ok,rec)))
# Mk.48 close quarter; Marine Raiders and Delta Force 100 points, every loadout +0 (Lateralus 27 Dec 16:35). See lateralus/mk48_raiders_delta_1227.py.
import mk48_raiders_delta_1227;print('MK48 RAIDERS DELTA 1227',json.dumps(mk48_raiders_delta_1227.apply(t,g,ok,rec)))
# FHJ-84 for Thunder Gods (an exact M202 Flash copy, 12 rockets); the Rocket Force's Thermobaric Team becomes the FHJ-02 Team, a fire support squad
# (Osama 27 Dec 19:11-19:14). New rows last in the plb block. See osama_fhj84_fhj02_1227.py.
import osama_fhj84_fhj02_1227;print('FHJ-84 FHJ-02 1227',json.dumps(osama_fhj84_fhj02_1227.apply(t,g,ok,rec)))
# ZTL-11 HEAT sides 100 -> 40, no test wording in weapon and round names (Osama 27 Dec 19:52). See osama_china_audit_1227.py.
import osama_china_audit_1227;print('CHINA AUDIT 1227',json.dumps(osama_china_audit_1227.apply(t,g,ok,rec)))
# 21 China unit cards in focolate's style, from our own models (Osama 27 Dec 19:57). See osama_cards_1227.py and tools/cards.
import osama_cards_1227;print('CARDS 1227',json.dumps(osama_cards_1227.apply(t,g,ok,rec)))
# ZSD-89A 40 -> 30 points with its 12.7 mm machine gun back (Osama 27 Dec 20:56). See osama_zsd89a_1227.py.
import osama_zsd89a_1227;print('ZSD-89A 1227',json.dumps(osama_zsd89a_1227.apply(t,g,ok,rec)))
# Launcher pictures of their own for the HJ-16, HJ-10 and CH-901 (Osama 27 Dec 21:34, 22:07). See osama_cn_launchers_1227.py.
import osama_cn_launchers_1227;print('CN LAUNCHERS 1227',json.dumps(osama_cn_launchers_1227.apply(t,g,ok,rec)))
# HJ-8E and HJ-8H: squad and weapon pictures of their own (Osama 27 Dec 23:02). See osama_hj8_icons_1227.py.
import osama_hj8_icons_1227;print('HJ-8 ICONS 1227',json.dumps(osama_hj8_icons_1227.apply(t,g,ok,rec)))
# Every PF-98 squad shows the PF-98 (Osama 29 Dec 15:04). See osama_pf98_labels_1229.py.
import osama_pf98_labels_1229;print('PF-98 LABELS 1229',json.dumps(osama_pf98_labels_1229.apply(t,g,ok,rec),ensure_ascii=False))
# QN-202: the thin launcher; CH-901 and QN-502 no longer borrow its picture (Osama 27 Dec 23:08). See osama_qn202_icon_1227.py.
import osama_qn202_icon_1227;print('QN-202 ICON 1227',json.dumps(osama_qn202_icon_1227.apply(t,g,ok,rec)))
# ROC spec: 250 points from aircraft to support (Osama 28 Dec 00:0x). See osama_roc_points_1227.py.
import osama_roc_points_1227;print('ROC POINTS 1227',json.dumps(osama_roc_points_1227.apply(t,g,ok,rec,roc_hook.dev_version(V))))
# ROC cards: CM-32 / CM-33 one card, CM-34 full load, M41D, ASSC Stand-off, SF Section, Cheetah 105 (Osama 27 Dec 23:51 to 28 Dec 00:0x). See osama_roc_cards_1228.py.
import osama_roc_cards_1228;print('ROC CARDS 1228',json.dumps(osama_roc_cards_1228.apply(t,g,ok,rec,roc_hook.dev_version(V))))
# The ROCLT gets a card of its own, 65 / 35 km/h (Osama 30 Dec 2026 03:4x). See osama_roclt_1230.py.
import osama_roclt_1230
with g.scope('roc'):print('ROCLT 1230',json.dumps(osama_roclt_1230.apply(t,g,ok,rec,roc_hook.dev_version(V))))
# The old Sky Bow III model back as a second unit variant of its card; waits for its native model (Osama 30 Dec 2026 18:0x). See osama_skybow_1230.py.
import osama_skybow_1230
with g.scope('roc'):print('SKY BOW 1230',json.dumps(osama_skybow_1230.apply(t,g,ok,rec,roc_hook.dev_version(V))))
import osama_m60a3_name_1230
if roc_hook.dev_version(V):
    with g.scope('roc'):print('M60A3 NAME 1230',json.dumps(osama_m60a3_name_1230.apply(t,g,ok,rec)))
# Canister effect of the Cheetah 105 and the M60A3 TTS, one look since 1 Jan 2027 (Virgil V895). See osama_canister_fx_1230.py.
import osama_canister_fx_1230
if roc_hook.dev_version(V):
    with g.scope('roc'):print('CANISTER FX 1230',json.dumps(osama_canister_fx_1230.apply(t,g,ok,rec)))
# T91 CQC: 0.75 damage a second, own round (Osama 30 Dec 2026 03:33). See osama_t91cqc_1230.py.
import osama_t91cqc_1230
with g.scope('roc'):print('T91 CQC 1230',json.dumps(osama_t91cqc_1230.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
# T75 SFAW: suppressed as the base game's Mk.46 (Osama 30 Dec 2026 03:40). See osama_t75sfaw_1230.py.
import osama_t75sfaw_1230;print('T75 SFAW 1230',json.dumps(osama_t75sfaw_1230.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
# Six Taiwanese units answered in Russian: the American sound preset of the same kind of vehicle (Virgil V426, 30 Dec 2026). See osama_roc_voices_1230.py.
import osama_roc_voices_1230;print('ROC VOICES 1230',osama_roc_voices_1230.apply(t,g,ok,rec))
# The Taiwanese APILAS shows its own picture instead of the AT4's (Osama 30 Dec 2026 03:2x). See osama_roc_icons_1230.py.
import osama_roc_icons_1230;print('ROC ICONS 1230',json.dumps(osama_roc_icons_1230.apply(t,g,ok,rec,roc_hook.dev_version(V))))
# ---------- Chinese names on the ROC infantry cards (Tim Gery's list, Osama 28 Dec 2026 02:54 "apply these names to the ROC units"). See tools/roc/tim_names_1228.py. After every check of the English names.
sys.path.append(str(Path(__file__).resolve().parents[1]/'roc'));import tim_names_1228;print('ROC NAMES 1228',json.dumps(tim_names_1228.apply(t,g,ok),ensure_ascii=False))
# Infantry prices, ammunition and kits (Lateralus 27 Dec 21:07). See lateralus/infantry_batch_1227.py.
import infantry_batch_1227;print('INFANTRY BATCH 1227',json.dumps(infantry_batch_1227.apply(t,g,ok,rec),ensure_ascii=False))
# Two more PF-97 carriers: the disposable squad rate of the Sea Dragons follows (squad-reload.json); no other squad's.
_old=squad_reload['squads'];squad_reload=unit_standards.check(t,ok,rec);_new=squad_reload['squads']
ok({k for k in set(_old)|set(_new) if _old.get(k)!=_new.get(k)}=={'1191:2012515'},'only the Sea Dragons PF-97 squad rate changes')
print('SEA DRAGONS PF-97 RATE',_old['1191:2012515'],'->',_new['1191:2012515'])
# FHJ-02: 1.0 s between shots, 12 s reload, 21 rockets (Lateralus 28 Dec 10:32). See lateralus/fhj02_rate_1228.py.
import fhj02_rate_1228;print('FHJ-02 RATE 1228',json.dumps(fhj02_rate_1228.apply(t,g,ok,rec)))
# Brimstone 3 gets its own picture (Lateralus 28 Dec 15:0x). See lateralus/brimstone_icon_1228.py.
import brimstone_icon_1228;print('BRIMSTONE ICON 1228',json.dumps(brimstone_icon_1228.apply(t,g,ok,rec)))
print('MARTLET ICON 1228',json.dumps(osama_decided_1228.icons(t,g,ok,rec)))
# FB-10 engine delay and the JRVG-1 proximity burst (Lateralus 28 Dec 20:14). See lateralus/dev10_log_fixes_1228.py.
import dev10_log_fixes_1228;print('DEV10 LOG FIXES 1228',json.dumps(dev10_log_fixes_1228.apply(t,g,ok,rec)))
# HQ-13 SHORAD 170 -> 145 points (Lateralus 29 Dec 09:53). See lateralus/hq13_price_1229.py.
import hq13_price_1229;print('HQ-13 PRICE 1229',json.dumps(hq13_price_1229.apply(t,g,ok,rec)))
# Weapons Squad (USA) 95 -> 85 points (Lateralus 29 Dec 10:20). See lateralus/weapons_squad_price_1229.py.
import weapons_squad_price_1229;print('WEAPONS SQUAD PRICE 1229',json.dumps(weapons_squad_price_1229.apply(t,g,ok,rec)))
# HJ-73D Team 30 -> 35 points (Lateralus 29 Dec 10:33). See lateralus/hj73d_team_price_1229.py.
import hj73d_team_price_1229;print('HJ-73D TEAM PRICE 1229',json.dumps(hj73d_team_price_1229.apply(t,g,ok,rec)))
# Mountaineers, Weapons Squad (China), QLU-11 and PF-98 (tripod) (Lateralus 29 Dec 11:46). See lateralus/china_infantry_1229.py.
import china_infantry_1229;print('CHINA INFANTRY 1229',json.dumps(china_infantry_1229.apply(t,g,ok,rec)))
# Blood Wolves: 8 CH-901 instead of 12 (Lateralus 29 Dec 11:49). See lateralus/blood_wolves_ch901_1229.py.
import blood_wolves_ch901_1229;print('BLOOD WOLVES CH-901 1229',json.dumps(blood_wolves_ch901_1229.apply(t,g,ok,rec)))
# ZRZ-100 HJ-16 1,600 m, VU-T10 55 points (Osama 29 Dec 22:07). See osama_zrz100_vut10_1229.py.
import osama_zrz100_vut10_1229;print('ZRZ-100 VU-T10 1229',json.dumps(osama_zrz100_vut10_1229.apply(t,g,ok,rec)))
# KF51 Panther: its own 130 mm gun, autoloader, 12 / 6 / 6 rounds (Osama 29 Dec 02:15-02:17). New rows last in the uk block. See osama_kf51_1229.py.
import osama_kf51_1229
with g.scope('uk'):print('KF51 1229',json.dumps(osama_kf51_1229.apply(t,g,ok,rec)))
# German Leopard 2A8: Trophy in the armour package's name, +70; M1E3 6-7 s (Osama 29 Dec 02:18-02:20). See osama_armour_1229.py.
import osama_armour_1229
with g.scope('uk'):print('ARMOUR 1229',json.dumps(osama_armour_1229.apply(t,g,ok,rec)))
# Leopard 2A8 of the public version: armour package with Trophy +60, and its name says so (Osama 1 Jan 2027 15:44). See osama_leopard_0101.py.
import osama_leopard_0101;print('LEOPARD 0101',json.dumps(osama_leopard_0101.apply(t,g,ok,rec)))
# KF41 Lynx: the Type 100 CSV's numbers under German names, seven seats (Osama 29 Dec 02:23). See osama_kf41_1229.py.
import osama_kf41_1229
with g.scope('uk'):print('KF41 1229',json.dumps(osama_kf41_1229.apply(t,g,ok,rec)))
# VBM Freccia: four Spike LR in pairs (Osama 29 Dec 02:36). See osama_freccia_1229.py.
import osama_freccia_1229
with g.scope('uk'):print('FRECCIA 1229',json.dumps(osama_freccia_1229.apply(t,g,ok,rec)))

balance_150.align_proximity(t,g,ok,rec,dev=roc_hook.dev_version(V))
# Lateralus, 16 Dec. Ejected crews add no second loss. PilotRescue uses the former costs only for refunds.
for _crew_id, _crew_name, _old_cost in (
    (322, 'US Pilot', 100), (323, 'US Crew', 100), (324, 'US Bomber Crew', 120),
    (325, 'RU Pilot', 100), (326, 'RU Crew', 100), (327, 'RU Bomber Crew', 120),
):
    _crew = t['Units'][_crew_id]
    ok((_crew['Name'].strip(), _crew['Cost']) == (_crew_name, _old_cost), ('crew identity and refund basis', _crew_id))
    g.put('Units', _crew_id, {'Cost': 0})
    ok(_crew['Cost'] == patches['Units'][str(_crew_id)]['Cost'] == 0, ('crew loss value', _crew_id))


# ---------- The ten one-layer copies of 28 Nov leave (Lateralus 28 Dec 2026). After the last new row, so that no ID moves. See onelayer_test_units_1128.py.
onelayer_test_units_1128.remove(t,g,ok,rec)
# ---------- Units and models Osama takes out, v2 models on the old cards (28 Dec 13:57, 14:00). After the last new row. See osama_units_out_1228.py.
import osama_boxer_recon_1228;print('BOXER RECON 1228',json.dumps(osama_boxer_recon_1228.apply(t,g,ok,rec),ensure_ascii=False))
print('UNITS OUT 1228',json.dumps(osama_units_out_1228.remove(t,g,ok,rec),ensure_ascii=False))
with g.scope('euro'):print('EURO VEHICLE WEAPONS 1229',json.dumps(euro_vehicle_weapons_1229.apply(t,g,ok,rec),ensure_ascii=False))   # after every section that tunes a donor row by its number
with g.scope('euro'):print('ORDERS 1317 1229: ASMP-A',json.dumps(osama_orders_1317_1229.late(t,g,ok,rec),ensure_ascii=False))   # after the vehicle weapons: their rows keep their numbers
with g.scope('euro'):print('UK PACKS 1229: turrets',json.dumps(uk_packs_1229.late(t,g,ok,rec),ensure_ascii=False))   # after the ASMP-A, whose rows keep their numbers
# Multipurpose round of the Italian Spike LR2 team (Osama 30 Dec 2026 01:0x). Last in the 'euro' block. See osama_spike_it_1230.py.
import osama_spike_it_1230
with g.scope('euro'):print('SPIKE ITALY 1230',json.dumps(osama_spike_it_1230.apply(t,g,ok,rec),ensure_ascii=False))
# The Gurkhas' Carl Gustaf fires the FFV 502 (Osama 30 Dec 2026 01:18). See osama_gurkha_1230.py.
import osama_gurkha_1230
with g.scope('euro'):print('GURKHA 1230',json.dumps(osama_gurkha_1230.apply(t,g,ok,rec),ensure_ascii=False))
# SF Section: a REPR-20 for a T91 CQC, the APILAS stay (Osama 30 Dec 2026 03:35-03:45). See osama_sf_section_1230.py.
import osama_sf_section_1230
with g.scope('roc'):print('SF SECTION 1230',json.dumps(osama_sf_section_1230.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
# Taiwanese squads: a weapon that goes never takes the man (Osama 30 Dec 2026 03:46-03:54). See osama_roc_squads_1230.py.
import osama_roc_squads_1230
with g.scope('roc'):print('ROC SQUADS 1230',json.dumps(osama_roc_squads_1230.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
with g.scope('roc'):print('ROC MARINES 1230',json.dumps(osama_roc_squads_1230.marines(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))   # twelve men (Osama 30 Dec 2026 03:48)
print('ROC MARINES PRICE 1230',json.dumps(osama_roc_squads_1230.prices(t,g,ok,rec,roc_hook.dev_version(V))))   # 85 points (03:49)
print('ROC RIFLEMEN 1230',json.dumps(osama_roc_squads_1230.riflemen(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))   # one T74 less (03:54)
# CM-32, CM-33, CM-34, CM-34 AACV: the ACV's armour (Osama 30 Dec 2026 03:57). See osama_cm32_armour_1230.py.
import osama_cm32_armour_1230;print('CM-32 ARMOUR 1230',json.dumps(osama_cm32_armour_1230.apply(t,g,ok,rec,roc_hook.dev_version(V))))
print('ROC SMAW TEAM 1230',json.dumps(osama_roc_squads_1230.smaw(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))   # no machine guns (03:51)
import osama_kampfschwimmer_1231;print('KAMPFSCHWIMMER 1231',json.dumps(osama_kampfschwimmer_1231.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))   # Panzerfaust 3 for the Enforcer (Osama 31 Dec 2026 22:39)
# The Blue Dragon cards move to the Pacific Union (Osama 30 Dec 2026 01:37), and exact copies of the base game's units of the same type join them. After every section that changes one of those units. See pacific_union_1230.py.
with g.scope('pacific'):
    print('PACIFIC UNION 1230: cards',json.dumps(pacific_union_1230.moves(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
    print('PACIFIC UNION 1230: vehicles',json.dumps(pacific_union_1230.vehicles(t,g,ok,rec,roc_hook.dev_version(V),_heli),ensure_ascii=False))
    import pacific_infantry_1230
    print('PACIFIC UNION 1230: squads',json.dumps(pacific_infantry_1230.squads(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False),'| rides',pacific_infantry_1230.rides(t,g,ok,roc_hook.dev_version(V)))
    print('PACIFIC UNION 1230: later',json.dumps(pacific_union_1230.vehicles(t,g,ok,rec,roc_hook.dev_version(V),_heli,pacific_union_1230.LATER),ensure_ascii=False))   # last in the block: no unit above gets another number
    print('PACIFIC UNION 1230: later squads',json.dumps(pacific_infantry_1230.squads(t,g,ok,rec,roc_hook.dev_version(V),pacific_infantry_1230.LATER),ensure_ascii=False),'| rides',pacific_infantry_1230.rides(t,g,ok,roc_hook.dev_version(V)))   # Osama 30 Dec 2026 20:53 (Virgil V565)
    import pacific_toys_1231;print('PACIFIC TOYS 1231',json.dumps(pacific_toys_1231.apply(t,g,ok,rec,roc_hook.dev_version(V),_heli),ensure_ascii=False))   # last in the block, as the lists above
    import pacific_loads_1231;print('PACIFIC LOADS 1231',json.dumps(pacific_loads_1231.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
if roc_hook.dev_version(V):
    import redback_rounds_1231;print('REDBACK ROUNDS 1231',json.dumps(redback_rounds_1231.apply(t,g,ok,rec)))   # Virgil V829
# Singapore: 3rd Singapore Division, a spec of the Pacific Union, dev builds only (Osama 31 Dec 2026 22:45, Virgil V821). See singapore_1231.py.
import singapore_1231
with g.scope('pacific'):print('SINGAPORE 1231: spec',singapore_1231.spec(t,g,ok,rec,roc_hook.dev_version(V)))
with g.scope('singapore'):print('SINGAPORE 1231',json.dumps(singapore_1231.units(t,g,ok,rec,roc_hook.dev_version(V),_heli),ensure_ascii=False))
# K200 mortar carrier for both Korean specs, dev builds only, once the native set has its model (Virgil V814, V853, V855). See k200_mortar_0101.py.
import k200_mortar_0101
with g.scope('koreamortar'):print('K200 MORTAR 0101',json.dumps(k200_mortar_0101.apply(t,g,ok,rec,roc_hook.dev_version(V),_heli),ensure_ascii=False))
_d=roc_hook.dev_version(V)
with g.scope('pacific2'):print('PACIFIC 0101',json.dumps([pacific_infantry_1230.squads(t,g,ok,rec,_d,pacific_infantry_1230.LATEST),pacific_union_1230.vehicles(t,g,ok,rec,_d,_heli,pacific_union_1230.MORE),pacific_union_1230.k1(t,g,ok,_d),pacific_infantry_1230.rides(t,g,ok,_d,last=True)],ensure_ascii=False))   # Virgil V864 to V870
import osama_heavy_aa_0101
with g.scope('ukone'):print('HEAVY AA 0101',json.dumps(osama_heavy_aa_0101.apply(t,g,ok,rec,_d),ensure_ascii=False))
import osama_sensor_cards_0101
with g.scope('ukone'):print('SENSOR CARDS 0101',json.dumps(osama_sensor_cards_0101.apply(t,g,ok,rec,_d),ensure_ascii=False))
import osama_faction_cards_0101
with g.scope('ukone'):print('FACTION CARDS 0101',json.dumps(osama_faction_cards_0101.apply(t,g,ok,rec,_d),ensure_ascii=False))
import osama_card_pics_0101
if _d:
    with g.scope('ukone'):print('CARD PICTURES 0101',json.dumps(osama_card_pics_0101.apply(t,g,ok,rec)))
import osama_vulcano_0101
with g.scope('ukone'):print('VULCANO 0101',json.dumps(osama_vulcano_0101.apply(t,g,ok,rec,_d),ensure_ascii=False))
import osama_pacific_places_0101
if _d:
    with g.scope('pacific2'):print('PACIFIC PLACES 0101',json.dumps(osama_pacific_places_0101.apply(t,g,ok,rec),ensure_ascii=False))
import osama_aacv_ride_0101   # CM-34 AACV: transport of the ROC AA Team only (Osama 1 Jan 2027, Virgil V891)
if _d:
    with g.scope('ukone'):print('AACV RIDE 0101',json.dumps(osama_aacv_ride_0101.apply(t,g,ok,rec),ensure_ascii=False))
_old=squad_reload['squads'];squad_reload=unit_standards.check(t,ok,rec);_pu={str(v['unit']) for v in (rec.get('pacific_infantry_1230') or {}).values()}
ok(all(squad_reload['squads'].get(k)==v for k,v in _old.items()) and all(k.split(':')[-1] in _pu or k.split(':')[0] in _pu for k in set(squad_reload['squads'])-set(_old)),('only the new squads get a reload row',sorted(set(squad_reload['squads'])-set(_old))))
print('PF-98 LABELS 1229: at the end',json.dumps(osama_pf98_labels_1229.verify(t,ok,rec),ensure_ascii=False))
import own_names_1231;print('OWN NAMES 1231',json.dumps(own_names_1231.apply(t,g,ok),ensure_ascii=False))   # no Bradley or Linebacker name on our vehicles (31 Dec 2026)
print('UK PACKS 1229: at the end',json.dumps(uk_packs_1229.verify(t,ok,rec),ensure_ascii=False))
print('ORDERS 1317 1229: at the end',json.dumps(osama_orders_1317_1229.verify(t,ok,rec),ensure_ascii=False))
import osama_j36_heavy_sead_1231;print('J-36 HEAVY SEAD 1231',json.dumps(osama_j36_heavy_sead_1231.apply(t,g,ok,rec)))   # +100 instead of +70 (Osama 31 Dec 2026 22:57)
import osama_tank_caliber_1231;print('TANK CALIBER 1231',json.dumps(osama_tank_caliber_1231.apply(t,g,ok,rec),ensure_ascii=False))   # "M35 105mm" (Osama 31 Dec 2026)
# ---------- Unit cards of the European vehicles and aircraft in focolate's style (Osama 28 Dec 17:52). After the removals. See osama_cards_europe_1228.py.
import osama_cards_europe_1228;print('CARDS EUROPE 1228',osama_cards_europe_1228.apply(t,g,ok,rec))
# Photos for the European squads: the SAS at night with the red glow, the Parachute Regiment (Osama 29 Dec 03:02). See osama_cards_squads_1229.py.
import osama_cards_squads_1229;print('CARDS SQUADS 1229',osama_cards_squads_1229.apply(t,g,ok,rec))
print('F-16 OCU 1229: prices against the finished F-16CJ',json.dumps(osama_f16_ocu_1229.verify(t,ok)))
# ---------- No DEV or TEST in a unit name: the tag says it (Lateralus 28 Dec 2026). See unit_status.py.
# F-35: bay weapons fire again (Lateralus 29 Dec 2026: "the MAKO no longer fires"). A plane mount without a model needs a weapon the game does not merge. After every section that makes loadouts. See lateralus/bay_mount_merge_1229.py.
import bay_mount_merge_1229
with g.scope('plb'):print('BAY MOUNT MERGE 1229',json.dumps(bay_mount_merge_1229.apply(t,g,ok,rec)))
# Navy SEALs for the Marines' recon tab, dev builds only (Osama 31 Dec 2026 22:14). A number block of its own (usinf): new American squads go after it. See osama_navy_seals_1231.py.
import osama_navy_seals_1231
with g.scope('usinf'):print('NAVY SEALS 1231',json.dumps(osama_navy_seals_1231.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
with g.scope('pacific'):print('PACIFIC ARMS 0101',json.dumps(pacific_infantry_1230.seals(t,g,ok,roc_hook.dev_version(V)),ensure_ascii=False))   # SNT 6.8 mm and Pike on the SEALs' rows (Virgil V864)
import unit_status;print('UNIT NAMES without DEV / TEST:',unit_status.check_names(t,ok),'units')
rec['weapon_coverage_rows_final']=weapon_coverage_check.check(t,patches,ok)
ok(unit_standards.check(t,ok,rec)==squad_reload, 'PLA balance preserves disposable squad reloads')
balance_150.verify(t,squad_reload,ok,dev=roc_hook.dev_version(V))
# HJ-73 and HJ-73D: pictures of their own instead of a white box, a Konkurs or a Javelin (Osama 30 Dec 13:48). See osama_hj73_icons_1230.py.
import osama_hj73_icons_1230;print('HJ-73 ICONS 1230',json.dumps(osama_hj73_icons_1230.apply(t,g,ok,rec)))
# KQ-200: 125 seats as the Y-20 (Osama 31 Dec 2026 16:52). See osama_kq200_seats_1231.py.
import osama_kq200_seats_1231;print('KQ-200 SEATS 1231',json.dumps(osama_kq200_seats_1231.apply(t,g,ok,rec)))
# One machine gun in each Taiwanese reserve squad (Osama 31 Dec 2026 17:38). See osama_roc_reserve_mg_1231.py.
import osama_roc_reserve_mg_1231;print('ROC RESERVE MG 1231',json.dumps(osama_roc_reserve_mg_1231.apply(t,g,ok,rec)))
# PLL-09: fire missions of 3, 6 and 9 shells instead of 10, 20 and 30 (Osama 31 Dec 2026 21:55). See osama_pll09_salvo_1231.py.
import osama_pll09_salvo_1231;print('PLL-09 SALVO 1231',osama_pll09_salvo_1231.apply(t,g,ok,rec))
# Icons of the European vehicles and aircraft: our own, or the base game's for what the base game has (Osama 31 Dec 2026 15:58, 16:50; TARS #887). The check stays. See osama_euro_icons_1231.py.
import osama_euro_icons_1231;print('EURO ICONS 1231',json.dumps(osama_euro_icons_1231.apply(t,g,ok,rec,roc_hook.dev_version(V))),'| cards checked',osama_euro_icons_1231.check(t,ok,a.vanilla))
# The same for Taiwan (TARS #891). See osama_roc_icons_1231.py.
import osama_roc_icons_1231;print('ROC ICONS 1231',json.dumps(osama_roc_icons_1231.apply(t,g,ok,rec,a.vanilla)))
# SHORAD and MANPADS aim in 0.8 to 1.2 s instead of 1 to 2 s (Lateralus 31 Dec 2026 22:28, 22:39). See lateralus/shorad_aim_1231.py.
import shorad_aim_1231
with g.scope('plb'):print('SHORAD AIM 1231',json.dumps(shorad_aim_1231.apply(t,g,ok,rec,_heli)))
# Helicopter air-to-air missiles aim in 1 to 2 s, never 0, and have rounds of their own (Lateralus 1 Jan 2027). See lateralus/heli_aam_aim_0101.py.
import heli_aam_aim_0101
with g.scope('plb'):print('HELI AAM AIM 0101',json.dumps(heli_aam_aim_0101.apply(t,g,ok,rec,_heli)))
# Type 100 CSV 40 mm: 1.5 times the shots, HE 3.0 and AP 2.2 damage a second, KF41 with it; HQ-7B 100 / 35 km/h (Osama 1 Jan 2027 16:14, 16:21). See osama_csv_rate_0101.py.
import osama_csv_rate_0101
with g.scope('plb'):print('CSV RATE 0101',json.dumps(osama_csv_rate_0101.apply(t,g,ok,rec)),'HQ-7B',json.dumps(osama_csv_rate_0101.apply_hq7b(t,g,ok,rec)))
# ---------- Weapon icon rules (Lateralus 10 Dec 16:0x): FA_PLA_ files, solid white fill, fill/outline face opposite ways, 2.6:1. See lateralus/weapon_icons_1210.py.
import weapon_icons_1210;print('WEAPON ICONS',len(weapon_icons_1210.check(t,ok,a.vanilla)))
# Aircraft loadout names "Role (main weapon)", no quantities (Osama 24 Dec 21:02 'Clean up all the loadout names'): last, on the final tables.
import osama_loadout_names_1224;print('LOADOUT NAMES 1224',osama_loadout_names_1224.apply(t,g,ok))
# No stealth above 3 (Lateralus 28 Dec 2026): on the final tables.
# Every anti-radar missile of a plane is the AGM-88 HARM (Osama 28 Dec 21:46). See unit_standards.py.
print('SEAD MISSILES 1228',json.dumps(unit_standards.sead_apply(t,g,ok,rec),ensure_ascii=False));print('SEAD MISSILES: checked',unit_standards.sead(t,ok))
print('STEALTH: highest',round(unit_standards.max_stealth(t,ok),2))
import check_squad_hp;_hp=check_squad_hp.off({k:{i:r for i,r in t[k].items() if r} for k in check_squad_hp.TABS});ok(not _hp,('squad HP is not 5 per soldier (package.py stops on it too, ten minutes later)',_hp));print('SQUAD HP: 5 per soldier')
# Every loadout category has an option a fresh card can get (Virgil, V209 of 28 Dec 2026): on the final tables.
print('STANDARD OPTIONS: categories checked',unit_standards.default_options(t,ok))
# Cards of base-game decks (Lateralus 28 Dec 2026): the options that moved to another unit, and no such card without a weapon: on the final tables.
import old_deck_cards;_moved=old_deck_cards.moved(t,a.vanilla,ok);print('OLD DECK CARDS: options on another unit',len(_moved),'| cards with a weapon checked',old_deck_cards.check(t,a.vanilla,ok))
# No unit with cards in two specs, except a supply truck (Osama 25 Dec 2026 18:56): on the final tables.
print('ONE SPEC: units shared by two specs, all known before the rule:',unit_standards.one_spec(t,ok,rec))
# One main gun per soldier, except small elite teams (Lateralus 26 Dec 2026): on the final tables.
print('MAIN GUNS: squads with two-gun men',json.dumps(unit_standards.main_guns(t,ok,rec),ensure_ascii=False))
# No test wording in a weapon or round name on any card (Osama 27 Dec 2026 "we should not have test ammo anywhere"): on the final tables.
print('NO TEST AMMO: units checked',osama_china_audit_1227.check(t,ok))
print('CHINA CARD PHOTOS: units checked',osama_cards_1227.check(t,ok))
import card_cutouts;print('BATTLE PANEL PICTURES: cards checked',card_cutouts.check(t,ok))   # every card picture of ours has its cut-out (Lateralus 28 Dec 2026)
import native_models_list;print('EUROPE CARD PHOTOS: units checked',osama_cards_europe_1228.check(t,ok,native_models_list.names()))
# ---------- The hidden units as a nation of their own with a white flag, dev builds only (Osama 30 Dec 2026 02:12). Last change of all: every section above finds these units under their old nation. See testing_nation_1230.py.
import testing_nation_1230
with g.scope('pacific'):print('TESTING NATION 1230',json.dumps(testing_nation_1230.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
# Loadouts with a model of their own become unit rows, as the base game does it (Osama 30 Dec 2026 19:48, Virgil V553, V557): after every section that finds these cards by name or changes a value. Waits, card by card, for the native models. See osama_looks_1230.py.
import osama_looks_1230
_looks={**osama_looks_1230.read(SRC/'UserData/FreedomArrow'),'helicopter-range.json':_heli}
with g.scope('looks'):print('LOOKS 1230',json.dumps(osama_looks_1230.apply(t,g,ok,rec,_looks),ensure_ascii=False));print('LOOKS 1230: parts',json.dumps(osama_looks_1230.parts(t,g,ok,rec) if roc_hook.dev_version(V) else 'ROC is dev only',ensure_ascii=False))
# CM-11, M60A3 TTS and CM-21: turret rows that name our turret files, so that the turret turns with its loadout look (Osama 30 Dec 2026 21:58). See roc_turrets_1230.py.
import roc_turrets_1230
if roc_hook.dev_version(V):
    with g.scope('looks'):print('ROC TURRETS 1230',json.dumps(roc_turrets_1230.apply(t,g,ok,rec),ensure_ascii=False))
# Bulldog, Ajax and Stormer: one card each, with the newer model (Osama 1 Jan 2027 02:37 to 02:42). See uk_one_card_0101.py.
import uk_one_card_0101
with g.scope('ukone'):print('UK ONE CARD 0101',json.dumps(uk_one_card_0101.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
with g.scope('ukone'):print('JACKAL 0101',json.dumps(uk_one_card_0101.jackal(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
# Leopard 2A7 and 2A8 penetration (Osama 1 Jan 2027 16:11). See osama_leopard_ap_0101.py.
import osama_leopard_ap_0101
with g.scope('ukone'):print('LEOPARD AP 0101',json.dumps(osama_leopard_ap_0101.apply(t,g,ok,rec)))
# PzH 2000 = the Koalitsiya, 3 shells in 10 s, 60 km/h (Osama 1 Jan 2027, Virgil V1009). See osama_pzh_0101.py.
import osama_pzh_0101
with g.scope('ukone'):print('PZH 0101',json.dumps(osama_pzh_0101.apply(t,g,ok,rec),ensure_ascii=False))
# Chinese helicopter anti-tank missiles all at 12 damage, two DF-17/ZF (Osama 2 Jan 2027, Virgil V1144). See osama_helo_atgm_dfzf_0102.py.
import osama_helo_atgm_dfzf_0102
with g.scope('ukone'):print('HELO ATGM, DF-ZF 0102',json.dumps(osama_helo_atgm_dfzf_0102.apply(t,g,ok,rec),ensure_ascii=False))
# Tracked Rapier: 2,200 / 1,800 m, hits SEAD and cruise missiles, tracks; the TOTE guides without a radar. Skyranger 30 = the PGL-625 in stats (Osama 1 Jan 2027, Virgil V1005). See osama_rapier_skyranger_0101.py.
import osama_rapier_skyranger_0101
with g.scope('ukone'):print('RAPIER SKYRANGER 0101',json.dumps(osama_rapier_skyranger_0101.apply(t,g,ok,rec),ensure_ascii=False))
# Puma and KF41 cards: protection classes, Spike, MUSS or Iron Fist; the 55 mm gun on no vehicle; dev builds only (Osama 1 Jan 2027). See osama_puma_kf41_cards_0101.py.
import osama_puma_kf41_cards_0101
with g.scope('ukone'):print('PUMA KF41 0101',json.dumps(osama_puma_kf41_cards_0101.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
# SR-5 = a stat clone of the HIMARS (Osama 1 Jan 2027 16:17). See osama_sr5_0101.py.
import osama_sr5_0101;print('SR-5 0101',json.dumps(osama_sr5_0101.apply(t,g,ok,rec),ensure_ascii=False))
# Ajax v2 made the vanilla way, two test rows for the test map, dev builds only (Osama 31 Dec 2026 07:43). See own_rig_test_1231.py.
import own_rig_test_1231
with g.scope('ownrig'):print('OWN RIG TEST 1231',json.dumps(own_rig_test_1231.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
# Turret rows without a file for tanks with hull and turret in one prefab, dev builds only; no tank is named yet, so nothing changes (Virgil V1132, V1160). See own_rig_turrets_0102.py.
import own_rig_turrets_0102
with g.scope('ownrig'):print('OWN RIG TURRETS 0102',json.dumps(own_rig_turrets_0102.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
# DF-15 v2: today's DF-15 card once more with the old model, dev builds only, once the native set has it (Osama 2 Jan 2027, Virgil V1165 B). See osama_df15_v2_0102.py.
import osama_df15_v2_0102
with g.scope('df15v2'):print('DF-15 V2 0102',json.dumps(osama_df15_v2_0102.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
# UKSF Trials Team: six loadouts of UK weapons in service, trialled and hypothetical, dev builds only (Osama 2 Jan 2027, Virgil V1158, V1172). See uksf_trials_0102.py.
import uksf_trials_0102
with g.scope('uksf'):print('UKSF TRIALS 0102',json.dumps(uksf_trials_0102.apply(t,g,ok,rec,roc_hook.dev_version(V)),ensure_ascii=False))
plane_low_optics_0101.check(t,ok);_heli['heliUnits']=sorted(set(_heli['heliUnits'])|set(_HR.contract(t)['heliUnits']));print('OLD DECK CARDS after the looks',old_deck_cards.check(t,a.vanilla,ok))
import check_field_types;_ft=check_field_types.off(lambda tab:patches[tab],a.vanilla);ok(not _ft,('field types the game would refuse (package.py stops on it too, ten minutes later)',len(_ft),_ft[:8]));print('FIELD TYPES: as the live tables')
import weapon_name_width,model_line_check;print('WEAPON NAME WIDTH',weapon_name_width.check(t,ok),'MODEL LINES',model_line_check.check(t,ok,rec))   # Virgil V848 (1 Jan 2027): main gun names fit the card's list; copies of our models have their line
# A row with IsUnitModification is a loadout of another unit: the game shows no card for it (the base game has 80 such rows and no card for one). The Lynx NLOS was hidden that way in November, the SBS and the Kampfschwimmer until 1 Jan 2027.
_hid=sorted({t['Units'][r['UnitId']]['Name'] for r in t['SpecializationAvailabilitiesJson'].values() if r and t['Units'][r['UnitId']].get('IsUnitModification')});ok(not _hid,('cards the game would not show: IsUnitModification is set',_hid))
if a.check:print('checks',checks,'(check only, nothing written)');sys.exit(0)
rec.update(version=V,base=PREV,base_sha256=BASE,checks=checks,verified='data checks only')
def save(n,d):f=SRC/n;f.parent.mkdir(parents=True,exist_ok=True);f.write_bytes((json.dumps(d,indent=2,ensure_ascii=z.read(n).isascii() if n in z.namelist() else False)+'\n').encode())
for tab,fn in FIELD_TO_FILE.items():save('UserData/FreedomArrow/constants/'+fn,patches[tab])
# squad-reload.json (SquadReload.cs disposable rate per squad): rebuilt from this build's data by unit_standards (Lateralus 26 Nov 2026); before,
# it came unchanged from the 0.9.3 base. package.py takes it from mod/source when it differs from the base.
osama_looks_1230.write(SRC/'UserData/FreedomArrow',_looks)
(SRC/'UserData/FreedomArrow/crit-heat.json').write_text(json.dumps(crit_heat,indent=0)+'\n')
(SRC/'UserData/FreedomArrow/infantry-damage.json').write_text(json.dumps(infantry_damage,indent=1)+'\n')   # InfantryDamage.cs (Lateralus 26 Dec)
(SRC/'UserData/FreedomArrow/sniper-rof.json').write_text(sniper_rof)   # SniperRof.cs (Lateralus 7 Dec)
(SRC/'UserData/FreedomArrow/squad-reload.json').write_text(json.dumps(squad_reload,indent=1,sort_keys=True)+'\n')
# deck-migration.json (offline-mod/LocalSkirmish.cs, DeckConvert.cs): options of the base game that are on another unit now (old_deck_cards.py); before, it came from the base package.
(SRC/'UserData/FreedomArrow/deck-migration.json').write_text(json.dumps(_moved,indent=2,sort_keys=True)+'\n')
# skin-donors.json (SkinDonors.cs): dev-only cards that show a vanilla model get their parent's vanilla paint schemes; empty in releases (roc_hook).
# The other dev-only units on a vanilla body (Osama 28 Dec 2026 "unlock the paint schemes button for me for dev units") take the paints of the game's unit with that body. A unit with a
# native model of ours leaves the list in native_hook.data_step.
if '-dev.' in V:
    from unit_status import is_dev_only
    _body={}
    for _u in sorted(json.loads((a.vanilla/'Units.json').read_text()),key=lambda r:r['Id']):_body.setdefault(_u.get('ModelFileName'),_u['Id'])
    for _i,_u in t['Units'].items():
        if _u and _u.get('Type')!=2 and is_dev_only(_u['Name']) and _u.get('ModelFileName') in _body:rec.setdefault('skin_donors',{}).setdefault(str(_i),_body[_u['ModelFileName']])
    print('PAINT DONORS',len(rec['skin_donors']))
(SRC/'UserData/FreedomArrow/skin-donors.json').write_text(json.dumps({'units':rec.get('skin_donors',{})},indent=1,sort_keys=True)+'\n')
# spotting-caps.json (SpottingCap.cs, OpticsGround -> cap): written from optics_w_1128 from 0.9.8 (Proposal W); before, it came from the 0.9.3 base.
(SRC/'UserData/FreedomArrow/spotting-caps.json').write_text(json.dumps(spotting_caps,indent=2)+'\n')
# optics-names.json (SpottingCap.CardAfter): ground tier names and colours on the unit card, Lateralus 28 Nov 2026.
(SRC/'UserData/FreedomArrow/optics-names.json').write_text(json.dumps(optics_names,indent=2)+'\n')
# Type 100 CSV CH-901 round (zbd100.py, Osama 22 Nov 13:5x "Give its CH-901 60mm penetration"): an own copy of 2018448 keeps the NLOS seeker lock
# only if nlos.json lists it. The previous build's copy id (type100_ch901) is replaced, so a shifted row id never leaves a stale entry.
_nf=SRC/'UserData/FreedomArrow/nlos.json';_nl=json.loads(_nf.read_text());_old=_nl.get('type100_ch901');_new=rec['zbd100']['ch901_round']
# 0.9.7 (nlos_cruise_1124.py, Osama 24 Nov 2026 "it should just act like a cruise missile"): nlos.json stays empty; the Type 100 CH-901 round uses the
# Iskander-M guidance like the other NLOS rounds, so it is not added back here.
if 'nlos_cruise_1124' in rec:
    ok(_nl['ammunition']==[] and 'type100_ch901' not in _nl,('nlos.json stays empty',_nl['ammunition']))
else:
    _nl['ammunition']=[x for x in _nl['ammunition'] if x!=_old]+[_new];_nl['type100_ch901']=_new;_nf.write_text(json.dumps(_nl,indent=2)+'\n')
# 3 Dec 2026 (Lateralus, 0.9.10 logs: "HELI_RANGE no sensor entry for optics 0/2000/7250"): the sensor groups were taken at section 13-14, before
# later sections changed sensors (plane_high_optics_1127: sensor 6 high 8000 -> 7250, used by 70 deck planes). HeliRange matches the observer by
# ground/low/high optics, so those planes missed the table and kept their low-altitude optics (2000 = their helicopter optics, so no gameplay change).
# The groups are now taken from the final tables.
_heli['sensors']=_HR.contract(t)['sensors']
ok(any(6 in r['sensors'] and r['high']==t['SensorsJson'][6]['OpticsHighAltitude'] for r in _heli['sensors']),'helicopter-range sensor groups match the final sensor rows (sensor 6)')
print('TRANSPORT SEATS CHECK',transport_seats_1220.check(t,ok))   # final tables, every country (Lateralus 20 Dec: "that should never happen")
(SRC/_HR.FILE).write_text(json.dumps(_heli,indent=2)+'\n');save(f'UserData/FreedomArrow/pla-{V}.json',rec);(ROOT/f'tools/pla-specs/{V}-checks.json').write_text(json.dumps(rec,indent=2,ensure_ascii=False)+'\n')
print('checks',checks)
