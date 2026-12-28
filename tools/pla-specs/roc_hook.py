"""ROC specialization hook and reserved-ID check (Osama 25 Nov 2026 00:5x PST, thread 1575071006240931931: "create a seperate branch that is the ROC
specialization. Please reserve unit and weapon ID's so that we don't have conflicts when merging with the live build ... keep it compartmentalized").
The ROC work lives in tools/roc/roc.py. Since 28 Nov 2026 it is on codex/development (Lateralus: "there is absolutely no reason ROC can't be
visible in dev builds. We only need it to be hidden from public release"; "Queue up a merge for the next dev build, I'm okaying it"): it loads in
dev and test builds (a version with a '-' suffix, e.g. 0.9.8-dev.11) and never in a public release (0.9.8, 0.9.8b) or a
release candidate (0.9.8-rc.1). package.py refuses a release
package that contains ROC rows or ROC models (release_has_roc).
ROC rows take IDs from the 'roc' block in mod/id-reservations.json (g.scope). The check fails the build if any row sits in a reserved block that its
owner did not create, so live sections can never use ROC IDs. Called after every live section and the final checks; recheck runs those checks again
on the ROC rows."""
import importlib.util,json,re,sys,zipfile
from pathlib import Path
sys.path[:0]=[str(Path(__file__).resolve().parents[2]),str(Path(__file__).resolve().parents[2]/'mod')]
from pla_graph import reserved_owner
ROC=Path(__file__).resolve().parents[1]/'roc'/'roc.py'

# Dev content (ROC, test units) loads only in dev and test builds: 0.9.8-dev.11, 0.9.8-dev.2-roc12. Never in a public release (0.9.8, 0.9.4b) or a
# release candidate (0.9.8-rc.1; Lateralus 28 Nov 2026 14:2x: "test units should never be in any release builds or RC builds").
def is_rc(version):return re.search(r'-rc\.\d+',version) is not None
def dev_version(version):return '-' in version and not is_rc(version)
# ROC ships in a release when its line leaves dev-only-units.json (name_starts), the one list (Lateralus 28 Dec 2026).
def loads(version):
    from unit_status import is_dev_only
    return ROC.is_file() and (dev_version(version) or not is_dev_only('ROC '))

def apply(t,g,ok,rec,recheck,version):
    load=loads(version)
    if load:
        spec=importlib.util.spec_from_file_location('roc',ROC);m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
        with g.scope('roc'):
            m.apply(t,g,ok,rec)
            # Taiwan v2 cards (Osama 4 Dec 20:3x "call it the same unit but maybe v2 so we can side by side compare"): copies of 4 ROC cards that show
            # the teammate's layered models in the Arsenal (tools/roc/v2_cards_1204.py; models in roc-models.json).
            _v2=importlib.util.spec_from_file_location('roc_v2',ROC.with_name('v2_cards_1204.py'));v2=importlib.util.module_from_spec(_v2);_v2.loader.exec_module(v2)
            v2.apply(t,g,ok,rec)
            # IDF split (Tim Gery 4 Dec 20:4x #roc "Split the IDF into two variants ... F-CK-1 C ... F-CK-1 A MLU", "go"): tools/roc/fck1_split_1204.py.
            _fs=importlib.util.spec_from_file_location('roc_fck1',ROC.with_name('fck1_split_1204.py'));fs=importlib.util.module_from_spec(_fs);_fs.loader.exec_module(fs)
            fs.apply(t,g,ok,rec)
            # IDF variant loadouts (Tim Gery 4 Dec 21:2x #roc load_out_1.pdf): C = CAP + Super Air Superiority (TC-3); A MLU = CAP, SEAD, Standoff Strike.
            _fl=importlib.util.spec_from_file_location('roc_fck1_lo',ROC.with_name('fck1_loadouts_1205.py'));fl=importlib.util.module_from_spec(_fl);_fl.loader.exec_module(fl)
            fl.apply(t,g,ok,rec)
            # CM-33 / CM-34 shown in the Armory like the CM-32, still transport-only, no deck card (Tim Gery 5 Dec 04:3x #roc): tools/roc/cm33_cm34_armory_1205.py.
            _cm=importlib.util.spec_from_file_location('roc_cm3334',ROC.with_name('cm33_cm34_armory_1205.py'));cm=importlib.util.module_from_spec(_cm);_cm.loader.exec_module(cm)
            cm.apply(t,g,ok,rec)
            # Marine Frogmen "Fire Support" squad loadout, +15: one T91K1 -> M107 (Tim Gery 5 Dec 04:4x #roc): tools/roc/frogmen_fire_support_1205.py.
            _ff=importlib.util.spec_from_file_location('roc_frogfs',ROC.with_name('frogmen_fire_support_1205.py'));ff=importlib.util.module_from_spec(_ff);_ff.loader.exec_module(ff)
            ff.apply(t,g,ok,rec)
            # CM-34 AACV: a copy of the CM-34 with one card in the Support tab (Tim Gery 5 Dec 10:4x #roc): tools/roc/cm34_aacv_1205.py.
            _aa=importlib.util.spec_from_file_location('roc_cm34aacv',ROC.with_name('cm34_aacv_1205.py'));aa=importlib.util.module_from_spec(_aa);_aa.loader.exec_module(aa)
            aa.apply(t,g,ok,rec)
            # F-5E Strike loadout, 2x AIM-9 + 4x Mk82 Snakeye (Tim Gery 5 Dec 19:4x #roc "Add a new loadout for the F-5E"): an aircraft package of
            # stage 'after-aacv-1205' in tools/roc/aircraft-loadouts-20261201.json, made here after every other ROC row so no ROC option ID moves.
            m.AIR_STAGE('after-aacv-1205')
            # Cheetah 105: a copy of the Stryker MGS in the ROC spec (Tim Gery 9 Dec 02:2x #roc): tools/roc/cheetah105_1209.py, after every other ROC row.
            _ch=importlib.util.spec_from_file_location('roc_cheetah105',ROC.with_name('cheetah105_1209.py'));ch=importlib.util.module_from_spec(_ch);_ch.loader.exec_module(ch)
            print('ROC CHEETAH 105',ch.apply(t,g,ok,rec))
            # Marine Frogmen CQC shown in the Armory and the Scenario Editor (Tim Gery 9 Dec 06:1x #roc): tools/roc/frogmen_cqc_armory_1209.py.
            _fq=importlib.util.spec_from_file_location('roc_frogmen_cqc',ROC.with_name('frogmen_cqc_armory_1209.py'));fq=importlib.util.module_from_spec(_fq);_fq.loader.exec_module(fq)
            fq.apply(t,g,ok,rec)
            # ROC rifle damage for Tim's DPS at the 9 Dec card rates (Tim Gery 9 Dec 13:xx #roc): tools/roc/rifle_damage_1209.py, own round copies, after every other ROC row.
            _rd=importlib.util.spec_from_file_location('roc_rifle_dmg',ROC.with_name('rifle_damage_1209.py'));rd=importlib.util.module_from_spec(_rd);_rd.loader.exec_module(rd)
            rd.apply(t,g,ok,rec)
            # CM-34 AACV: mobile IR/radar sensor 2021461, PABM helicopter range 1,300 m (Tim 14:3x), PABM intercepts cruise missiles (Tim Gery 9 Dec 14:2x #roc): tools/roc/cm34_aacv_1209.py.
            _a9=importlib.util.spec_from_file_location('roc_aacv_1209',ROC.with_name('cm34_aacv_1209.py'));a9=importlib.util.module_from_spec(_a9);_a9.loader.exec_module(a9)
            print('ROC CM-34 AACV 1209',a9.apply(t,g,ok,rec))
            # ROC Marine, Marine Frogmen and ASSC swim: their own mobility rows take vanilla 191's IsAmphibious + water speed 18 (Tim Gery 9 Dec 14:4x #roc): tools/roc/amphibious_1209.py.
            _am=importlib.util.spec_from_file_location('roc_amphibious',ROC.with_name('amphibious_1209.py'));am=importlib.util.module_from_spec(_am);_am.loader.exec_module(am)
            print('ROC AMPHIBIOUS 1209',am.apply(t,g,ok,rec))
            # M41D, CM-32/33/34, CM-34 AACV, Antelope, Land Sword II cannot be airdropped (Tim Gery 9 Dec 15:1x #roc): tools/roc/airdrop_1209.py.
            _ad=importlib.util.spec_from_file_location('roc_airdrop',ROC.with_name('airdrop_1209.py'));ad=importlib.util.module_from_spec(_ad);_ad.loader.exec_module(ad)
            print('ROC AIRDROP 1209',ad.apply(t,g,ok,rec))
            # CM-32/33/34, Cheetah 105, CM-34 AACV road 105 / reverse 30 on every movement row they use (Tim Gery 10 Dec 02:3x #roc): tools/roc/speed_1210.py.
            _sp=importlib.util.spec_from_file_location('roc_speed',ROC.with_name('speed_1210.py'));sp=importlib.util.module_from_spec(_sp);_sp.loader.exec_module(sp)
            print('ROC SPEED 1210',sp.apply(t,g,ok,rec))
            # Shawn1989 9 Dec 17:3x #roc: F-CK-1 A MLU SEAD 6x / Standoff 4x TC-2A, MICA EM (helicopters, 6,000 m, heli 2,500 m, reload -25%, AIM-9 turn rate),
            # Kestrel ATGM 650 mm / 600 m/s / 100-1,200 m, SMAW Team card name -> Combined Arms Team: tools/roc/shawn_1209.py, after every other ROC row.
            _sh=importlib.util.spec_from_file_location('roc_shawn_1209',ROC.with_name('shawn_1209.py'));sh=importlib.util.module_from_spec(_sh);_sh.loader.exec_module(sh)
            print('ROC SHAWN 1209',sh.apply(t,g,ok,rec))
            # Cheetah 105 "Experimental Autoloader" weapon option, +20: XT112 autoloaded, 3 s reload (Tim Gery 10 Dec 03:xx #roc):
            # tools/roc/cheetah105_autoloader_1210.py, after every other ROC row.
            _al=importlib.util.spec_from_file_location('roc_ch105_al',ROC.with_name('cheetah105_autoloader_1210.py'));al=importlib.util.module_from_spec(_al);_al.loader.exec_module(al)
            print('ROC CHEETAH 105 AUTOLOADER 1210',al.apply(t,g,ok,rec))
            # Cheetah 105 card price 85 -> 70 (Tim Gery 10 Dec 05:1x #roc): tools/roc/cheetah105_price_1210.py.
            _cp=importlib.util.spec_from_file_location('roc_ch105_price',ROC.with_name('cheetah105_price_1210.py'));cp=importlib.util.module_from_spec(_cp);_cp.loader.exec_module(cp)
            print('ROC CHEETAH 105 PRICE 1210',cp.apply(t,g,ok,rec))
            # Cheetah 105 passive IR countermeasures, +10, 20% ECM (Tim Gery 10 Dec 05:3x #roc): tools/roc/cheetah105_ecm_1210.py.
            _ce=importlib.util.spec_from_file_location('roc_ch105_ecm',ROC.with_name('cheetah105_ecm_1210.py'));ce=importlib.util.module_from_spec(_ce);_ce.loader.exec_module(ce)
            print('ROC CHEETAH 105 ECM 1210',ce.apply(t,g,ok,rec))
            # CM-11 / CM-12 engine upgrade option removed (Tim Gery 10 Dec 05:4x #roc): tools/roc/cm11_cm12_engine_1210.py.
            _ce2=importlib.util.spec_from_file_location('roc_cm1112_engine',ROC.with_name('cm11_cm12_engine_1210.py'));ce2=importlib.util.module_from_spec(_ce2);_ce2.loader.exec_module(ce2)
            print('ROC CM-11 CM-12 ENGINE 1210',ce2.apply(t,g,ok,rec))
            # ROC Marine / Marine AT: T85 -> M320 under-barrel grenade launcher (Tim Gery 10 Dec 07:0x #roc): tools/roc/marine_m320_1210.py.
            _mm=importlib.util.spec_from_file_location('roc_marine_m320',ROC.with_name('marine_m320_1210.py'));mm=importlib.util.module_from_spec(_mm);_mm.loader.exec_module(mm)
            print('ROC MARINE M320 1210',mm.apply(t,g,ok,rec))
            # ASSC Stand-off: its 2 M203 -> the ROC M320 copy (Tim Gery 13 Dec 16:1x UTC #roc): tools/roc/assc_standoff_m320_1213.py.
            _sm=importlib.util.spec_from_file_location('roc_assc_m320',ROC.with_name('assc_standoff_m320_1213.py'));sm_=importlib.util.module_from_spec(_sm);_sm.loader.exec_module(sm_)
            print('ROC ASSC STAND-OFF M320 1213',sm_.apply(t,g,ok,rec))
            # CM-33 T74-primary swap (ef8ef1f4) removed: Tim Gery 10 Dec 20:5x #roc asked for T91 primary, T74 secondary again (the base priorities).
            # Guard: on the CM-33 station the T91 keeps the lower WeaponPriority (the game's active gun).
            _tw=[r for r in t['TurretWeaponsJson'].values() if r and r['TurretId']==2900030];_pr={t['WeaponsJson'][r['WeaponId']]['HUDName'].strip():r['WeaponPriority'] for r in _tw}
            ok(_pr.get('T91 40mm AGL',9)<_pr.get('T74',-1),('ROC CM-33 T91 primary, T74 secondary',_pr));print('ROC CM-33 T91 PRIMARY',_pr)
            # CM-34 AACV 30x173mm PABM IgnoreCover 0.15 (Tim Gery 10 Dec 09:1x #roc): tools/roc/pabm_cover_1210.py.
            _pc=importlib.util.spec_from_file_location('roc_pabm_cover',ROC.with_name('pabm_cover_1210.py'));pc=importlib.util.module_from_spec(_pc);_pc.loader.exec_module(pc)
            print('ROC PABM COVER 1210',pc.apply(t,g,ok,rec))
            # M456A2 HEAT (M830A1 copy: 350 pen, 1,200 m, 9 dmg) on CM-11 / CM-12 / M60A3 TTS, 21 AP / 21 HEAT / 21 HE (Tim Gery 10 Dec 09:3x #roc): tools/roc/m456a2_1210.py.
            _m4=importlib.util.spec_from_file_location('roc_m456a2',ROC.with_name('m456a2_1210.py'));m4=importlib.util.module_from_spec(_m4);_m4.loader.exec_module(m4)
            print('ROC M456A2 1210',m4.apply(t,g,ok,rec))
            # FGM-148 Team card icon = vanilla CAAT Javelin icon (Tim Gery 10 Dec 09:3x #roc): tools/roc/fgm148_icon_1210.py.
            _fi=importlib.util.spec_from_file_location('roc_fgm148_icon',ROC.with_name('fgm148_icon_1210.py'));fi=importlib.util.module_from_spec(_fi);_fi.loader.exec_module(fi)
            print('ROC FGM-148 ICON 1210',fi.apply(t,g,ok,rec))
            # Kestrel ATGM Team card icon = Assaultmen SRAW B card icon (Tim Gery 10 Dec 09:4x #roc): tools/roc/kestrel_atgm_icon_1210.py.
            _ki=importlib.util.spec_from_file_location('roc_kestrel_icon',ROC.with_name('kestrel_atgm_icon_1210.py'));ki=importlib.util.module_from_spec(_ki);_ki.loader.exec_module(ki)
            print('ROC KESTREL ATGM ICON 1210',ki.apply(t,g,ok,rec))
            # T91K1 and T-112 range 600 m (Tim Gery 10 Dec 09:4x #roc): tools/roc/rifle_range_1210.py.
            _rr=importlib.util.spec_from_file_location('roc_rifle_range',ROC.with_name('rifle_range_1210.py'));rr=importlib.util.module_from_spec(_rr);_rr.loader.exec_module(rr)
            print('ROC RIFLE RANGE 1210',rr.apply(t,g,ok,rec))
            # ROC AA Team 50, SF Section 70 + Infantry tab (Tim Gery 10 Dec 09:4x #roc): tools/roc/aa_sf_price_1210.py.
            _as=importlib.util.spec_from_file_location('roc_aa_sf',ROC.with_name('aa_sf_price_1210.py'));as_=importlib.util.module_from_spec(_as);_as.loader.exec_module(as_)
            print('ROC AA SF 1210',as_.apply(t,g,ok,rec))
            # SF Section 'Long Range' squad loadout +10 -> SF Section LR, armour 8, 4 T91K1 / 2 T75 SFAW / 1 REPR-20 + 2 M320 / 1 Carl Gustaf M4 (Tim Gery 10 Dec 09:5x #roc): tools/roc/sf_section_lr_1210.py.
            _lr=importlib.util.spec_from_file_location('roc_sf_lr',ROC.with_name('sf_section_lr_1210.py'));lr=importlib.util.module_from_spec(_lr);_lr.loader.exec_module(lr)
            print('ROC SF SECTION LR 1210',lr.apply(t,g,ok,rec))
            # T91K1 and T-112 DPS 0.4, rate of fire unchanged (Tim Gery 10 Dec 09:5x #roc): tools/roc/rifle_dps_1210.py.
            _rd2=importlib.util.spec_from_file_location('roc_rifle_dps',ROC.with_name('rifle_dps_1210.py'));rd2=importlib.util.module_from_spec(_rd2);_rd2.loader.exec_module(rd2)
            print('ROC RIFLE DPS 1210',rd2.apply(t,g,ok,rec))
            # F-CK-1 A MLU CAS package: 2x TC-1, 2x Qingyun FAE (ODAB-500 copy: 80 dmg, 200 m, high drag), 95 provisional (Tim Gery 10 Dec 10:2x #roc): tools/roc/fck1_cas_1210.py.
            _fc=importlib.util.spec_from_file_location('roc_fck1_cas',ROC.with_name('fck1_cas_1210.py'));fc=importlib.util.module_from_spec(_fc);_fc.loader.exec_module(fc)
            print('ROC F-CK-1 CAS 1210',fc.apply(t,g,ok,rec))
            # CM-32 / CM-33 stations on the Dragoon turret prefab: T74 on its own coax point (Tim Gery 10 Dec 21:0x #roc): tools/roc/cm32_cm33_dragoon_1210.py.
            _dg=importlib.util.spec_from_file_location('roc_cm3x_dragoon',ROC.with_name('cm32_cm33_dragoon_1210.py'));dg=importlib.util.module_from_spec(_dg);_dg.loader.exec_module(dg)
            print('ROC CM-32/33 DRAGOON 1210',dg.apply(t,g,ok,rec))
            # F-CK-1 A MLU, F-CK-1 C, F-5E and Mirage 2000-5 turn like the F-16C (Tim Gery 10 Dec 20:5x #roc: "match that of the F-16"): their 600 m
            # turn presets (Mirage 5 Dec, F-5E 9 Dec, F-CK-1 10 Dec) are removed, so their own mobility rows keep the F-16's fly preset 18. Guard:
            # every mobility row of the four cards and of their options is on the F-16C's preset (card 2 x MaxSpeed x (1 + 1/tan MaxSpeedYaw)).
            import math as _m
            _U=t['Units'];_card=lambda f:int(round(2*f['MaxSpeed']*(1+1/_m.tan(_m.radians(f['MaxSpeedYaw'])))))//5*5
            _f16={t['MobilityJson'][r['MobilityId']]['FlyPresetId'] for r in t['UnitPropulsionsJson'].values() if r and r['UnitId']==285}
            _turn={}
            for _n in ('ROC F-CK-1 A MLU','ROC F-CK-1','ROC F-5F','ROC Mirage 2000-5'):
                (_u,)=[i for i,x in _U.items() if x and x.get('Name')==_n];_md={m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId']==_u}
                _mb={r['MobilityId'] for r in t['UnitPropulsionsJson'].values() if r and r['UnitId']==_u}|{o['MobilityId'] for o in t['OptionsJson'].values() if o and o['ModificationId'] in _md and o.get('MobilityId')}
                _turn[_U[_u]['HUDName'].strip()]=sorted({_card(t['FlyPresetsJson'][t['MobilityJson'][m]['FlyPresetId']]) for m in _mb})
                ok({t['MobilityJson'][m]['FlyPresetId'] for m in _mb}==_f16=={18},(_n,'turns like the F-16C',_mb))
            print('ROC JET TURN = F-16C',_card(t['FlyPresetsJson'][18]),_turn)
            # ROCLT: M41D weapon-slot option +40 that swaps to its own unit on the M1A1 HC stand-in, M68E1 105 mm, 16 M900A1 + 20 M393A1, Good
            # optics (Tim 21 Dec; was Very Good), road 80 / reverse 40 (Shawn1989 11 Dec 01:5x, Tim Gery 11 Dec 02:4x #roc): tools/roc/roclt_1211.py, after every other ROC row.
            _lt=importlib.util.spec_from_file_location('roc_roclt',ROC.with_name('roclt_1211.py'));lt=importlib.util.module_from_spec(_lt);_lt.loader.exec_module(lt)
            print('ROC ROCLT 1211',lt.apply(t,g,ok,rec))
            # Yongwu Project: M60A3 TTS turret-slot option +30 with the Cheetah 105 turret guns (manual XT112, M240, M2), 21 TC113 APFSDS + 42 canister,
            # front 500 KE / 700 HEAT, M60A3 optics and speed (Tim Gery 11 Dec 04:29 + 07:2x #roc): tools/roc/yongwu_1211.py, after every other ROC row.
            _yw=importlib.util.spec_from_file_location('roc_yongwu',ROC.with_name('yongwu_1211.py'));yw=importlib.util.module_from_spec(_yw);_yw.loader.exec_module(yw)
            print('ROC YONGWU 1211',yw.apply(t,g,ok,rec))
            # Yongwu v2: a second Yongwu option, identical data on its own turret/armour rows (Tim Gery 11 Dec 07:4x #roc): tools/roc/yongwu_v2_1211.py.
            _y2=importlib.util.spec_from_file_location('roc_yongwu_v2',ROC.with_name('yongwu_v2_1211.py'));y2=importlib.util.module_from_spec(_y2);_y2.loader.exec_module(y2)
            print('ROC YONGWU V2 1211',y2.apply(t,g,ok,rec))
            # CM-12: an additional T74 on the main turret, shared mount, 800 rounds (Tim Gery 11 Dec 08:4x #roc): tools/roc/cm12_t74_1211.py.
            _c12=importlib.util.spec_from_file_location('roc_cm12_t74',ROC.with_name('cm12_t74_1211.py'));c12=importlib.util.module_from_spec(_c12);_c12.loader.exec_module(c12)
            print('ROC CM-12 T74 1211',c12.apply(t,g,ok,rec))
            # M60A3 TTS engine upgrade +20, road 60 / reverse 30 on the card's own SLEP row (Tim Gery 11 Dec 08:5x #roc): tools/roc/m60a3_engine_1211.py.
            _me=importlib.util.spec_from_file_location('roc_m60a3_engine',ROC.with_name('m60a3_engine_1211.py'));me=importlib.util.module_from_spec(_me);_me.loader.exec_module(me)
            print('ROC M60A3 ENGINE 1211',me.apply(t,g,ok,rec))
            # Yongwu + Yongwu v2: 20% ECM (reused Passive IR row) in Ability2, price +45 (Tim Gery 11 Dec 08:5x #roc): tools/roc/yongwu_ecm_1211.py.
            _ye=importlib.util.spec_from_file_location('roc_yongwu_ecm',ROC.with_name('yongwu_ecm_1211.py'));ye=importlib.util.module_from_spec(_ye);_ye.loader.exec_module(ye)
            print('ROC YONGWU ECM 1211',ye.apply(t,g,ok,rec))
            # Reserver T65K2 0.3/s (own 'T65K2 (Reserve)') and T75 (Reserve) 1/s by rate of fire (Tim Gery 13 Dec 17:4x #roc): tools/roc/reserver_1213.py.
            _rv=importlib.util.spec_from_file_location('roc_reserver_1213',ROC.with_name('reserver_1213.py'));rv=importlib.util.module_from_spec(_rv);_rv.loader.exec_module(rv)
            print('ROC RESERVER 1213',rv.apply(t,g,ok,rec))
            # Reserve Marine: its own 'T74 (Reserve)', same stats (Tim Gery 13 Dec 18:1x #roc): tools/roc/reserve_marine_t74_1213.py.
            _rm=importlib.util.spec_from_file_location('roc_reserve_marine_t74',ROC.with_name('reserve_marine_t74_1213.py'));rm=importlib.util.module_from_spec(_rm);_rm.loader.exec_module(rm)
            print('ROC RESERVE MARINE T74 1213',rm.apply(t,g,ok,rec))
            # T74 1.3 damage a second, rate unchanged, own ROC round (Tim Gery 13 Dec 18:13 UTC #roc): tools/roc/t74_dps_1213.py.
            _t7=importlib.util.spec_from_file_location('roc_t74_dps',ROC.with_name('t74_dps_1213.py'));t7=importlib.util.module_from_spec(_t7);_t7.loader.exec_module(t7)
            print('ROC T74 DPS 1213',t7.apply(t,g,ok,rec))
            # Marine Frogmen -> Marine Frogmen LR, 100, the Fire Support squad as base, upgrade removed (Tim Gery 13 Dec 18:2x UTC #roc): tools/roc/frogmen_lr_1213.py.
            _fl=importlib.util.spec_from_file_location('roc_frogmen_lr',ROC.with_name('frogmen_lr_1213.py'));fl=importlib.util.module_from_spec(_fl);_fl.loader.exec_module(fl)
            print('ROC FROGMEN LR 1213',fl.apply(t,g,ok,rec))
            # Deck card limits: Marine 6, CM-12 4, MTWV 6, HEMTT 2, Mirage 2000-5 2, F-CK-1 A MLU 3 (Tim Gery 13 Dec 18:33 UTC #roc): tools/roc/card_limits_1213.py.
            _cl=importlib.util.spec_from_file_location('roc_card_limits',ROC.with_name('card_limits_1213.py'));cl=importlib.util.module_from_spec(_cl);_cl.loader.exec_module(cl)
            print('ROC CARD LIMITS 1213',cl.apply(t,g,ok,rec))
            # ROC infantry casualty order: two riflemen first (DeathPriority 3), everyone else 2 (Tim Gery 13 Dec 17:3x #roc, "A X"): tools/roc/death_order_1213.py, last.
            _do=importlib.util.spec_from_file_location('roc_death_order',ROC.with_name('death_order_1213.py'));do=importlib.util.module_from_spec(_do);_do.loader.exec_module(do)
            print('ROC DEATH ORDER 1213',do.apply(t,g,ok,rec))
            # ROC aircraft packages: unused pylon slots get the empty pylon 160 as in vanilla, so switching loadouts clears the old stores from the
            # unit panel (Tim Gery 18 Dec #roc: weapons overlap after a loadout switch): tools/roc/air_empty_pylons_1218.py, last.
            _ep=importlib.util.spec_from_file_location('roc_air_empty',ROC.with_name('air_empty_pylons_1218.py'));ep=importlib.util.module_from_spec(_ep);_ep.loader.exec_module(ep)
            print('ROC AIR EMPTY PYLONS 1218',ep.apply(t,g,ok,rec))
            # Kestrel HEAT / HESH split, ASSC Stand-off 4 Kestrel ATGM for the Javelin, Combined Arms Team without the Stinger, Kestrel ATGM Team and
            # Reserve Marine off the deck (Osama 20 Dec 03:5x, blue dragons thread): tools/roc/osama_infantry_1220.py, after every other ROC row.
            _oi=importlib.util.spec_from_file_location('roc_osama_infantry_1220',ROC.with_name('osama_infantry_1220.py'));oi=importlib.util.module_from_spec(_oi);_oi.loader.exec_module(oi)
            print('ROC OSAMA INFANTRY 1220',json.dumps(oi.apply(t,g,ok,rec),ensure_ascii=False))
            # Reserve Marine without the FIM-92F, Combined Arms Team card name -> SMAW Team, TC113 Canister 12 damage (Tim Gery 20 Dec 04:04 #roc);
            # M60A3 TTS option "Yongwu v2" -> "M60A3 MLU" (Tim Gery 20 Dec 04:3x #roc): tools/roc/tim_1220.py, last.
            _tg=importlib.util.spec_from_file_location('roc_tim_1220',ROC.with_name('tim_1220.py'));tg=importlib.util.module_from_spec(_tg);_tg.loader.exec_module(tg)
            print('ROC TIM 1220',json.dumps(tg.apply(t,g,ok,rec),ensure_ascii=False))
            # Card 'Reserver' -> 'ROC Reserver' (Osama 20 Dec 19:4x): tools/roc/osama_names_1220.py, last.
            _on=importlib.util.spec_from_file_location('roc_osama_names_1220',ROC.with_name('osama_names_1220.py'));on=importlib.util.module_from_spec(_on);_on.loader.exec_module(on)
            print('ROC OSAMA NAMES 1220',json.dumps(on.apply(t,g,ok,rec),ensure_ascii=False))
            # ROC Patriot PAC-3 MSE and ROC M142 HIMARS off the ROC deck (Osama 20 Dec 19:4x 'hide Patriot Pac 3 and Himars ... from the ROC spec'): tools/roc/osama_hide_1220.py, last.
            _oh=importlib.util.spec_from_file_location('roc_osama_hide_1220',ROC.with_name('osama_hide_1220.py'));oh=importlib.util.module_from_spec(_oh);_oh.loader.exec_module(oh)
            print('ROC OSAMA HIDE 1220',json.dumps(oh.apply(t,g,ok,rec),ensure_ascii=False))
            # Cheetah 105 autoloader reload 3-4 s (Osama 20 Dec 22:4x 'cheetah 105 autoloader reload is 3-4 seconds not 3 seconds'): tools/roc/osama_cheetah_reload_1220.py, last.
            _oc=importlib.util.spec_from_file_location('roc_osama_cheetah_reload_1220',ROC.with_name('osama_cheetah_reload_1220.py'));oc=importlib.util.module_from_spec(_oc);_oc.loader.exec_module(oc)
            print('ROC OSAMA CHEETAH RELOAD 1220',json.dumps(oc.apply(t,g,ok,rec),ensure_ascii=False))
            # M41D weapon-package options all name a unit (ROCLT switch-back), Mobile AT Task Force 4 T91 + TOW-2A + 2 Mk19, CM-12 two T74
            # (Tim Gery 21 Dec 18:1x #roc): tools/roc/tim_1221.py, last.
            _t2=importlib.util.spec_from_file_location('roc_tim_1221',ROC.with_name('tim_1221.py'));t2=importlib.util.module_from_spec(_t2);_t2.loader.exec_module(t2)
            print('ROC TIM 1221',json.dumps(t2.apply(t,g,ok,rec),ensure_ascii=False))
            # ROC aircraft loadout names in the China scheme, "Role (main weapon)" (Osama 24 Dec 20:38): tools/roc/osama_loadout_names_1224.py, last.
            _ln=importlib.util.spec_from_file_location('roc_osama_loadout_names_1224',ROC.with_name('osama_loadout_names_1224.py'));ln=importlib.util.module_from_spec(_ln);_ln.loader.exec_module(ln)
            print('ROC LOADOUT NAMES 1224',ln.apply(t,g,ok,rec))
            # ROC plane loadouts at the price level of China's packages (Osama 26 Dec 19:27 'Do it for ROC planes and load outs too'): tools/roc/osama_china_prices_1226.py, last.
            _cp=importlib.util.spec_from_file_location('roc_osama_china_prices_1226',ROC.with_name('osama_china_prices_1226.py'));cp=importlib.util.module_from_spec(_cp);_cp.loader.exec_module(cp)
            print('ROC CHINA PRICES 1226',cp.apply(t,g,ok,rec))
        recheck()
        # Shawn 28 Nov 15:4x: "all the paint options for vanilla models from US are missing". The game keys a unit's vanilla paint schemes by
        # unit ID (UserItemsConfig.Skins); the ROC copies are new IDs, so cards that show the vanilla model had none. skin-donors.json maps each
        # such card to its parent; SkinDonors.cs gives it the parent's schemes. Cards with their own ROC model use FAModels paint instead.
        own=set(getattr(m,'ICONS',{}))
        # ROC audit 28 Nov: a ROC copy of a weapon on the same-unit SEAD claim list (SameUnitClaim.cs) must be on it too, or Land Sword II /
        # Tien Kung III fire several missiles at one SEAD missile while their US parents do not.
        _claim=set(json.loads((Path(__file__).resolve().parents[2]/'mod/source/UserData/FreedomArrow/spaag-weapons.json').read_text())['sameUnitClaimWeapons'])
        _cp=[(n,int(s_),int(i_)) for n,s_,i_ in re.findall(r'"([^"]*\(copy of (\d+)\))": (\d+)',json.dumps(rec['roc']))]
        ok(all(i_ in _claim for n,s_,i_ in _cp if s_ in _claim),('ROC copies of same-unit-claim weapons missing from spaag-weapons.json',[(n,i_) for n,s_,i_ in _cp if s_ in _claim and i_ not in _claim]))
        rec['skin_donors']={str(c['unit']):int(c['parent'].rsplit('(',1)[1][:-1]) for n,c in rec['roc']['cards'].items()
                            if n not in own and t['Units'][c['unit']].get('Type')!=2}
    else:g.sealed=True;rec['skin_donors']={}
    held=sorted((tab,i) for tab,rows in t.items() for i in rows if reserved_owner(tab,i))
    ok(set(held)<=g.owned,('rows in reserved ID blocks that their owner did not create',sorted(set(held)-g.owned)[:20]))
    if not load:ok(not any(reserved_owner(tab,i)=='roc' for tab,i in held),'no ROC rows in a build that does not load ROC')
    rec['reserved_ids']={'roc_loaded':load,'rows':len(held)}
    print('ROC','loaded' if load else 'not loaded',version)

def release_has_roc(gameplay,assets):
    """What a public release must not contain (package.py runs this for every version without a '-'): rows in the ROC ID blocks in any constants
    table, ROC entries in models.json, ROC model files, and ROC skin pictures and mirror-skins.json entries. Returns the offending names; empty means clean."""
    from pipeline.tables import FIELD_TO_FILE
    bad=[]
    with zipfile.ZipFile(gameplay) as gz:
        names=set(gz.namelist())
        for tab,fn in FIELD_TO_FILE.items():
            n='UserData/FreedomArrow/constants/'+fn
            if n in names:bad+=[f'{tab} {k}' for k,v in json.loads(gz.read(n)).items() if v is not None and reserved_owner(tab,int(k))=='roc']
        # ROC M1A2T camo (29 Nov 2026): skin pictures and mirror-skins.json entries for ROC units.
        bad+=[n for n in names if re.search(r'UserData/FreedomArrow/FA_ROC_',n)]
        if 'UserData/FreedomArrow/mirror-skins.json' in names:
            bad+=['mirror-skins '+e['unit'] for e in json.loads(gz.read('UserData/FreedomArrow/mirror-skins.json'))['skins'] if e['unit'].startswith('ROC ')]
    with zipfile.ZipFile(assets) as az:
        bad+=[k for k in json.loads(az.read('UserData/FAModels/models.json')) if k.startswith('ROC ')]
        bad+=[n for n in az.namelist() if re.search(r'UserData/FAModels/(.*/)?(m_roc_|roc_|w_roc_|ROC_)|-roc\.json$',n)]
    return bad
