"""Fail a build whose finished package is missing work that was queued for it (16 Nov 2026, thread 1571554273639006392).
Why: the SPAAG/SAM data queued for 0.9.0-dev.13 was in the commit but never in any package dev.13-dev.24 (its data step ran without the
section), and nothing noticed. From 0.9.0-dev.25 on, package.py runs this on every package.
Lateralus 3 Dec 2026 ("It seems strange to have checks for prices"; "go"): only structural checks stay - files and runtime hooks that must
ship, maps and PvE waves that must name existing units and options, and rules (no duplicate ability rows, OriginalCost 0, no ability slot
collisions, native War Goals out of reach). Pinned stat and price values (SPAAG/SAM, SEAD prices, ECM pods, M-SHORAD, SEAD availability,
China SF/recon, cover damage, infantry order and ammo, AR-2000, stress recovery) were removed: every later balance change tripped them, and
each apply script already checks a row's current value before it changes it.
Usage: queued_checks.py PACKAGE VERSION VANILLA_DIR"""
import json,re,sys,zipfile
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
pkg,V,van=sys.argv[1],sys.argv[2],Path(sys.argv[3])
sys.path.insert(0,str(Path(__file__).resolve().parents[1]));from fa_version import key   # 0.9.1-dev.N and 0.9.1 too (Lateralus 19 Nov)
m=key(V)
def _ge(minor,dev):return m>=key(f'0.{minor}.0-dev.{dev}')
if not _ge(9,25):print('queued_checks: not required before 0.9.0-dev.25');sys.exit(0)
import pkgview;z=pkgview.open_package(pkg);bad=[]
def merged(tab,fn):
    t={r['Id']:dict(r) for r in json.loads((van/tab).read_text())}
    for k,v in json.loads(z.read('UserData/FreedomArrow/constants/'+fn)).items():
        if v is None:t.pop(int(k),None)
        else:t.setdefault(int(k),{'Id':int(k)}).update(v)
    return t
Ut=merged('Units.json','units.json');Ot=merged('OptionsJson.json','options.json');At=merged('AbilitiesJson.json','abilities.json')
# No unit has two modifications filling one ability slot (mshorad_laser_slot.py; dev.26).
if _ge(9,26):
    import mshorad_laser_slot as MLS
    Mt=merged('ModificationsJson.json','modifications.json');SAt=merged('SpecializationAvailabilitiesJson.json','specialization_availabilities.json')
    bad+=[f'ability slot {k} collision on unit {u} {n}' for u,n,k in MLS.slot_collisions(Ut,Mt,Ot,At,{r.get('UnitId') for r in SAt.values()})]
if 'UserData/FreedomArrow/plane-refund.json' not in z.namelist():bad.append('plane-refund.json missing')
dll=z.read('Mods/FreedomArrow.Runtime.dll')
for s in ('plane_sale_installed','server_money_set'):
    if s.encode('utf-16-le') not in dll and s.encode() not in dll:bad.append(f'runtime DLL lacks {s}')
# Lateralus 16 Nov 2026 ("These builds do not have the yellow altitude changing indicator ... Was there anything else you forgot to keep?"):
# altitude intent, SEAD overkill 0.33 and SEAD re-target were in the sead3-sead5 test builds only. From dev.26 the package must have them,
# and the other dev.26 runtime work.
if _ge(9,26):
    for s in ('altitude_intent_installed','sead_overkill_installed','sead_retarget_installed','FREEDOM_ARROW_LOBBY_TABS installed','online_room_status','overlay_hidden_for_menu','leaving_match','FREEDOM_ARROW_LOBBY_SLOTS installed','same name in two places','deployment_in_clock'):
        if s.encode('utf-16-le') not in dll and s.encode() not in dll:bad.append(f'runtime DLL lacks {s}')
    if 'UserData/FreedomArrow/sead-overkill.json' not in z.namelist():bad.append('sead-overkill.json missing')
# From dev.36: the six [FA] [PvE] maps ship, and every China wave in them names units and options that exist in this package (Osama 17 Nov
# 13:2x PST: "do units update when we update the armory": the maps store only unit and option ids, so stats follow the armory, but a removed
# or renumbered unit/option would break a wave).
if _ge(9,36):
    sys.path.insert(0,str(Path(__file__).resolve().parents[3]/'maps/scenarios'))
    import common as SC,pve as PVE
    Mt=merged('ModificationsJson.json','modifications.json')
    # Lateralus 10 Dec 2026 ("go for proper fix"): a baked option must be its modification's current default, or the option named in pve.PINNED.
    _om={}
    for o in Ot.values():_om.setdefault(o.get('ModificationId'),[]).append(o)
    def _dflt(mid):
        d=[o for o in _om.get(mid,[]) if o.get('IsDefault')] or sorted(_om.get(mid,[]),key=lambda o:(o.get('Order',0),o['Id']))
        return d[0]['Id'] if d else None
    for name in PVE.ALL_NAMES:
        f=f'UserData/FreedomArrow/scenarios/{name}/{name}.bascr'
        if f not in z.namelist():bad.append(f'PvE map missing: {name}');continue
        waves=[json.loads(next(q['v'] for q in b['props_v2'] if q['k']=='val').replace('\u00a8','"')) for b in SC.load(SC.dec(zipfile.ZipFile(z.open(f)).read('nodes.bam')))['b'] if b['nnKey']=='getSpMultUnData']
        # Random Dead Center (24 Nov 2026): at least one opening group per doctrine; fixed maps: one group per wave.
        want=(1 if name in getattr(PVE,'VSAI_NAMES',()) or name in getattr(PVE,'VSAI_LOCAL_NAMES',()) else len(PVE.DOCTRINES) if 'Random' in name
              else next(len(PVE.WAVES[t]) for p_,_,_,t,_ in PVE.BASES if name in PVE.names(p_,t)))
        if len(waves)<want:bad.append(f'{name}: {len(waves)} wave groups (want at least {want} waves)')
        for w in waves:
            for u in w['Units']:
                if u['unitId'] not in Ut:bad.append(f'{name}: wave unit {u["unitId"]} not in the package')
                # Osama 27 Nov 2026: "no walking squads ever": an infantry squad spawned by the AI must sit in a carrier.
                elif (Ut[u['unitId']] or {}).get('Type')==2:bad.append(f'{name}: infantry {u["unitId"]} spawns on foot (no carrier in pve.TRANSPORT)')
                for it in u['items']:
                    if Mt.get(it['mod'],{}).get('UnitId')!=u['unitId'] or Ot.get(it['opt'],{}).get('ModificationId')!=it['mod']:bad.append(f'{name}: unit {u["unitId"]} option {it} not in the package')
                    else:
                        pin=getattr(PVE,'PINNED',{}).get(u['unitId'],{}).get(it['mod'])
                        if pin is not None and Ot[it['opt']].get('Name')!=pin:bad.append(f'{name}: unit {u["unitId"]} bakes option {it["opt"]}, not the pinned {pin!r}')
                        if pin is None and it['opt']!=_dflt(it['mod']):bad.append(f'{name}: unit {u["unitId"]} bakes option {it["opt"]}, the default is now {_dflt(it["mod"])}')
# Step A of the PvE AI plan (Lateralus 12 Dec 2026: "all units are being controlled by 1 AI on the enemy team"): in every online PvE map with
# N Bravo bots, the spawn nodes are owned by N different Bravo players and every bot has its own Buy_BPn channel.
if _ge(9,36) and getattr(PVE,'SPLIT_OWNERS',False):
    for p_,_,_,t_,_ in PVE.BASES:
        name=PVE.names(p_,t_)[0];f=f'UserData/FreedomArrow/scenarios/{name}/{name}.bascr'
        if f not in z.namelist():continue
        _sc=zipfile.ZipFile(z.open(f));_n=SC.load(SC.dec(_sc.read('nodes.bam')));_B={b['id']:b for b in _n['b']}
        _pl={b['id']:next(q['v'] for q in b['props_v2'] if q['k']=='value') for b in _n['b'] if b['nnKey']=='node_player'}
        _own={_pl.get(c['b']) for c in _n['c'] if c['c']=='PlayerOwner' and _B[c['a']]['nnKey']=='spawnMultiUnits'}
        _buy={next(q['v'] for q in b['props_v2'] if q['k']=='EnterMethod') for b in _n['b'] if b['nnKey']=='LuaNode'}
        if len(_own)!=p_:bad.append(f'{name}: spawn nodes owned by {len(_own)} player(s), want {p_} (one per Bravo bot)')
        if not all(f'Buy_BP{j}' in _buy and f'Buy2_BP{j}' in _buy for j in range(1,p_+1)):bad.append(f'{name}: a Bravo bot has no buying channel ({sorted(_buy)})')
# From 0.9.11-dev.7 (Osama 3 Dec 2026 17:5x PST, thread 1573418243715113213: "make sure that all of our PVE scenarios use units that are up to
# date? Have decks that are also up to date?"): every PvE wave unit and AI card is shown in the Arsenal and in one of its map's two
# specializations (BASES; pve.SPEC_EXCEPTIONS lists the deliberate exceptions), every baked option is that modification's current default (pve.PINNED: the fighter-slot air-to-air
# loadouts), every infantry card rides a carrier its spec allows, with enough seats. Fix: pick a current card/option in pve.py.
if m>=key('0.9.11-dev.7'):
    import collections as _col
    _SA=merged('SpecializationAvailabilitiesJson.json','specialization_availabilities.json');_S=merged('SpecializationsJson.json','specializations.json')
    _TA=merged('TransportAvailabilitiesJson.json','transport_availabilities.json');_SM=merged('SquadMembersJson.json','squad_members.json')
    _men=_col.Counter(r['UnitId'] for r in _SM.values());_car=_col.defaultdict(set)
    for r in _TA.values():_car[r['SpecializationAvailabilityId']].add(r['UnitId'])
    _opts=_col.defaultdict(list)
    for o in Ot.values():_opts[o.get('ModificationId')].append(o)
    def _default(mid):
        d=[o for o in _opts[mid] if o.get('IsDefault')] or sorted(_opts[mid],key=lambda o:o.get('Order',0))[:1]
        return d[0]['Id'] if d else None
    for _,_,_,title,specnames in PVE.BASES:
        want={i for i,r in _S.items() if r.get('ShowInHangar') and any((r.get('Name') or '').lower().endswith(x.split(' (')[0].strip().lower()) for x in specnames.split(' + '))}
        if len(want)!=len(specnames.split(' + ')):bad.append(f'PvE {title}: specializations {specnames!r} match ids {sorted(want)}');continue
        cards=[u for _,w in PVE.WAVES[title] for u in w]+PVE.AI_CARDS[title]['ch1']+PVE.AI_CARDS[title]['ch2']
        for u in dict.fromkeys(cards):
            r=Ut.get(u)
            if not r or not r.get('DisplayInArmory',True):bad.append(f'PvE {title}: card {u} {(r or {}).get("HUDName")} is not shown in the Arsenal');continue
            rows=[a for a in _SA.values() if a['UnitId']==u and a['SpecializationId'] in want and any(a.get(f'MaxAvailabilityXp{k}',0) for k in range(4))]
            if not rows and (title,u) not in getattr(PVE,'SPEC_EXCEPTIONS',()):bad.append(f'PvE {title}: card {u} {r.get("HUDName")} is not in {specnames}')
            for mid,name_ in getattr(PVE,'PINNED',{}).get(u,{}).items():   # pinned loadouts must still exist by name (baked options are checked above)
                if not [o for o in _opts[mid] if o.get('Name')==name_]:bad.append(f'PvE {title}: card {u} {r.get("HUDName")} pins {name_!r}, not an option of modification {mid}')
            if u in PVE.TRANSPORT and rows:
                c=PVE.TRANSPORT[u];ok={x for a in rows for x in _car.get(a['Id'],())}
                if c not in ok:bad.append(f'PvE {title}: {r.get("HUDName")} rides {c}, not in its transport list {sorted(ok)}')
                elif (Ut.get(c) or {}).get('InfantrySlots',0)<_men[u]:bad.append(f'PvE {title}: carrier {c} has fewer seats than {r.get("HUDName")} has men')

# From dev.36: the lobby list of packaged maps only and the altitude arrow traces (stress recovery is a game-config value, not checked).
if _ge(9,36):
    for s in ('FREEDOM_ARROW_STRESS_RECOVERY','local [FA] maps not in this package','still_shown','icon_left_modified'):
        if s.encode('utf-16-le') not in dll and s.encode() not in dll:bad.append(f'runtime DLL lacks {s}')
# From 0.9.1-dev.4 (Lateralus 19 Nov 2026 13:2x PST: "only create new rows when we ask for a unique combination of abilities"; "that also goes for
# when we are making new units"): no FA ability row has the same values (all fields except Id and Name) as another row. Link the existing row instead.
if m>=key('0.9.1-dev.4'):
    _vab={r['Id'] for r in json.loads((van/'AbilitiesJson.json').read_text())}
    _sig={};[_sig.setdefault(json.dumps({k:v for k,v in r.items() if k not in ('Id','Name')},sort_keys=True),[]).append(i) for i,r in sorted(At.items())]
    bad+=[f'ability rows {ids} have the same values: link {ids[0]} instead of adding a row' for ids in _sig.values() if len(ids)>1 and any(i not in _vab for i in ids)]
# From 0.9.1-dev.5 (Lateralus 19 Nov 2026 13:5x PST: "we should never have OriginalCost anything except 0"): a non-zero Units.OriginalCost replaces
# Cost at load (LoadUnits.PrepareForMods), so the card shows the old price. Vanilla has 0 on every unit.
if m>=key('0.9.1-dev.5'):
    bad+=[f'unit {i} {u.get("HUDName")} OriginalCost {u["OriginalCost"]} (want 0; Cost {u.get("Cost")} is the price)' for i,u in sorted(Ut.items()) if u.get('OriginalCost')]
# From 0.9.2-dev.8 (Lateralus 20 Nov 2026, thread 1572962048705429598): the [3v3] Bay of Winds map ships, and the Create a lobby cards carry
# New / Updated tags: map-labels.json is the comparison with the last release of an earlier patch (map_labels.py), and the runtime draws it (MapLabels.cs).
if m>=key('0.9.2-dev.8'):
    # 11 Dec 2026 (0.9.13-dev.7): any version of the map counts; the 13-map zone-value pass (f02af4eb) made it 0.2.
    for f in ('[FA] [3v3] Bay of Winds','[FA] [3v3] Bay of Winds Skirmish'):
        if not any(re.fullmatch(r'UserData/FreedomArrow/scenarios/'+re.escape(f)+r' [0-9.]+/'+re.escape(f)+r' [0-9.]+\.bascr',n) for n in z.namelist()):bad.append(f'map missing: {f} (any version)')
    import map_labels as ML
    if 'UserData/FreedomArrow/map-labels.json' not in z.namelist():bad.append('map-labels.json missing')
    elif z.read('UserData/FreedomArrow/map-labels.json')!=ML.labels(V,z)[1]:bad.append('map-labels.json differs from the comparison with the last release of an earlier patch')
    dll=z.read('Mods/FreedomArrow.Runtime.dll')
    if 'FREEDOM_ARROW_MAP_LABELS'.encode('utf-16-le') not in dll:bad.append('runtime DLL lacks FREEDOM_ARROW_MAP_LABELS')
# From 0.9.4-dev.1 (Lateralus 21 Nov 2026: "queue up the fix for force firing through smoke for 0.9.4"): Fire at position does not shoot
# through smoke (SmokeGroundFire.cs, ActualArrow's SmokeGroundPatch).
if m>=key('0.9.4-dev.1'):
    if 'FREEDOM_ARROW_SMOKE_GROUND'.encode('utf-16-le') not in z.read('Mods/FreedomArrow.Runtime.dll'):bad.append('runtime DLL lacks FREEDOM_ARROW_SMOKE_GROUND')
# From 0.9.4-dev.1 (Lateralus 21 Nov 2026: "queue up the fix but at 5 seconds before the match ends"): online, the host sends the FA winner
# 5 s before time up (ModeControls.QueueScoreLimitEnding; it logs "online_early_end").
if m>=key('0.9.4-dev.1'):
    if 'online_early_end'.encode('utf-16-le') not in z.read('Mods/FreedomArrow.Runtime.dll'):bad.append('runtime DLL lacks the online early time-up end (online_early_end)')
# From 0.9.4-dev.1 (Lateralus 21 Nov 2026: "queue both"): every packaged FA map's native War Goals can never award a victory point (capture
# goals 1000000, destruction off; scenarios/common.py native_goals_out_of_reach), so a time-out without an FA winner is a
# server draw; and the result screen shows Major/Minor from the FA score (conquest/ResultLevel.cs, logs "result_level").
if m>=key('0.9.4-dev.1'):
    sys.path.insert(0,str(Path(__file__).resolve().parents[3]/'maps/scenarios'))
    import common as SC2
    # Lateralus, 16 Dec 2026. Earlier packages selected the all-zones timer with deathByScore=False.
    no_sudden_death=m>=key('0.9.14-dev.9')
    expected=dict(goal1='1000000',goal2='1000000',goal3='1000000',isDestructionEnabled='False',deathByScore='False')
    if no_sudden_death:
        expected.update(deathByScore='True',deathGoal='1000000')
        if b'set_SuddenDeathScore' not in dll or 'native_sudden_death_evaluation'.encode('utf-16-le') in dll:
            bad.append('runtime DLL lacks the sudden death removal')
    scenarios=[n for n in z.namelist() if n.startswith('UserData/FreedomArrow/scenarios/') and n.endswith('.bascr') and '/FA TEST ' not in n]   # FA TEST: dev builds only, no conquest in it (maps/scenarios/test_aircraft.py)
    if not scenarios:bad.append('no packaged scenarios')
    for f in scenarios:
        nodes=SC2.load(SC2.dec(zipfile.ZipFile(z.open(f)).read('nodes.bam')))
        modes=[b for b in nodes['b'] if b['nnKey']=='setConquestMode']
        if not modes:bad.append(f'{f}: no setConquestMode')
        for b in modes:
            q={x['k']:x['v'] for x in b['props_v2']}
            wired={c['c'] for c in nodes['c'] if c['a']==b['id']}
            for k,v in expected.items():
                if k in wired or q.get(k)!=v:
                    actual='wired' if k in wired else q.get(k)
                    bad.append(f"{f}: setConquestMode {b['id']} {k} is {actual}, expected {v}")
    if 'result_level'.encode('utf-16-le') not in z.read('Mods/FreedomArrow.Runtime.dll'):bad.append('runtime DLL lacks the result-screen level hook (result_level)')
# From 0.9.5-dev.6 (Osama 22 Nov 2026 00:05 PST, thread 1573561286803980289: "we need to clear the memory before and after every match"):
# GC + Resources.UnloadUnusedAssets on Void (between menu and map, both ways) and back in Hangar_Scene (MemoryCleanup.cs).
if m>=key('0.9.5-dev.6'):
    if 'FREEDOM_ARROW_MEMORY_CLEANUP'.encode('utf-16-le') not in z.read('Mods/FreedomArrow.Runtime.dll'):bad.append('runtime DLL lacks the match memory cleanup (FREEDOM_ARROW_MEMORY_CLEANUP)')
# From 0.9.5-dev.16 (Osama 22 Nov 2026 01:42 PST, thread 1573561286803980289: "in the main menu we need a button with our art that opens our
# website"): Home tab banner (WebsiteButton.cs) and its art.
if m>=key('0.9.5-dev.16'):
    if 'FREEDOM_ARROW_WEBSITE_BUTTON'.encode('utf-16-le') not in z.read('Mods/FreedomArrow.Runtime.dll'):bad.append('runtime DLL lacks the website button (FREEDOM_ARROW_WEBSITE_BUTTON)')
    if 'UserData/FreedomArrow/menu-art/website-button.png' not in z.namelist():bad.append('menu-art/website-button.png missing')
# From 0.9.5-dev.17 (Osama 22 Nov 2026, thread 1573505321010331651): out-of-date banner for launchers older than 1.1.9 (WebsiteButton.cs).
if m>=key('0.9.5-dev.17'):
    if 'FREEDOM_ARROW_LAUNCHER_NOTICE'.encode('utf-16-le') not in z.read('Mods/FreedomArrow.Runtime.dll'):bad.append('runtime DLL lacks the old-launcher banner (FREEDOM_ARROW_LAUNCHER_NOTICE)')
    if 'UserData/FreedomArrow/menu-art/launcher-update.png' not in z.namelist():bad.append('menu-art/launcher-update.png missing')
# From 0.9.5-dev.19 (Osama 22 Nov 2026 02:40 PST, thread 1573505321010331651: "MAKE SURE IT LANDS IN THE NEXT BUILD"): the website banner
# follows the music pack selector's rule (Home tab selected) - WebsiteButton.cs 087971bf, log reason 'not on the Home tab'.
if m>=key('0.9.5-dev.19'):
    # 795a7323 (Osama 22 Nov 14:4x "put it under the same hook as the music player"): the rule became "shown while the FA Music pack selector
    # is visible" (log reason 'music pack selector hidden'); either string proves the banner is not the old always-on one.
    _rt=z.read('Mods/FreedomArrow.Runtime.dll')
    if m<key('0.9.5b-dev.2') and not any(x.encode('utf-16-le') in _rt for x in ('not on the Home tab','music pack selector hidden')):bad.append('runtime DLL has the old website banner, not the Home-tab / music-selector rule (WebsiteButton.cs 087971bf, 795a7323)')
# From 0.9.5b-dev.2 (Lateralus 23 Nov 2026: "make sure its display follows the vanilla menu asset design architecture"): the banner is a native
# Image + Button inside the Home page "Home menu content" (WebsiteButton.cs a65a7f1c), not IMGUI. The old IMGUI show rules must be gone.
if m>=key('0.9.5b-dev.2'):
    if 'FA Website Banner'.encode('utf-16-le') not in _rt:bad.append('runtime DLL lacks the native website banner (FA Website Banner in Home menu content, WebsiteButton.cs a65a7f1c)')
    if 'title screen (Press any key)'.encode('utf-16-le') in _rt:bad.append('runtime DLL still has the IMGUI website banner rules (title screen check)')
# From 0.9.5-dev.19 (Osama 22 Nov 2026 02:50 PST, thread 1572407822849810463: "please add it"): the ZBD-100 (zbd100.py, merge e57b6cc1) and its
# Type 100 model (work/type100-model-20261122: stage/ files + merge_models.py entry and Dust/Plain paint), and the ZTZ-99B variant of the ZTZ-99A APS
# loadouts (work/ztz99b-20261122/merge_models.py) are in the complete package. Until dev.18 the 99B models.json entry only reached Osama's PC by a
# separate installer, never a package.
if m>=key('0.9.5-dev.19'):
    _zb=[u for u in Ut.values() if u and u.get('Name')=='PLA ZBD-100']
    if not _zb:bad.append('no PLA ZBD-100 unit (zbd100.py)')
    _fm=json.loads(z.read('UserData/FAModels/models.json'));_ps=json.loads(z.read('UserData/FAModels/paint-schemes.json'));_n=set(z.namelist())
    # 11 Dec 2026 (Lateralus "B": every dev build native, tools/native-models/native_hook.py): a unit whose units.json row names a native
    # address (FA/...) loads its model natively and has no FAModels entry on purpose.
    _nat={u['Name'] for u in Ut.values() if u and str(u.get('ModelFileName','')).startswith('FA/')}
    _e=_fm.get('PLA ZBD-100')
    if not _e and 'PLA ZBD-100' in _nat:pass
    elif not _e:bad.append('models.json has no PLA ZBD-100 entry (type100-model-20261122/merge_models.py)')
    else:bad+=[f'ZBD-100 model file {f} missing' for f in [_e['file'],_e['battle'],*_e.get('lods',[])] if 'UserData/FAModels/'+f not in _n]
    # 22 Nov 13:4x (Osama "default Type 100 CSV should be the desert camo"): desert is the base texture, the creator's green the Green scheme.
    # dev.28: the CH-901 / APS loadouts are unit swap rows; FAModels keys by unit Name, so every PLA ZBD-100* row needs its own entry
    bad+=[f'models.json has no entry for loadout row {u["Name"]}' for u in Ut.values() if u and (u.get('Name') or '').startswith('PLA ZBD-100') and u['Name'] not in _fm and u['Name'] not in _nat]
    _v=(_fm.get('PLA ZTZ-99A') or {}).get('variants') or []
    # 1 Dec 2026: the unit-animation pack (tools/unit-animations) moves the model to m_ztz99b_static_faa_<hash>.fam; kit 1.2.8 (3 Dec) adds _rev
    # 30 Dec 2026 (Osama 19:48, Virgil V552; osama_looks_1230.py): the ZTZ-99A is native and its ZTZ-99B looks are unit rows of their own; then the rows and their model files must be there
    if 'PLA ZTZ-99A' in _nat:
        for _r,_a in (('PLA ZTZ-99A GL-6 APS (ZTZ-99B)','FA/PLA/ztz99b'),('PLA ZTZ-99A LSDW + GL-6 APS (ZTZ-99B)','FA/PLA/ztz99b'),('PLA ZTZ-99A Full Upgrade Package (ZTZ-99B2)','FA/PLA/ztz99b2')):
            _u=[u for u in Ut.values() if u and u.get('Name')==_r];_b=_a.lower().replace('/','_')
            if [u.get('ModelFileName') for u in _u]!=[_a]:bad.append(f'{_r}: no unit row with the model {_a}')
            elif not all(f'UserData/FreedomArrow/Native/PLA/fa_pla_assets_{_b}{x}.bundle' in _n for x in ('','_armory')):bad.append(f'{_a}: native model file missing')
    elif not any(__import__('re').sub(r'_faa_[0-9a-z_]+\.fam$','.fam',x.get('file',''))=='m_ztz99b_static.fam' for x in _v):bad.append('models.json: PLA ZTZ-99A has no ZTZ-99B variant (ztz99b-20261122/merge_models.py)')
    elif not all('UserData/FAModels/'+f in _n for x in _v for f in [x['file'],x['battle'],*x.get('lods',[])]):bad.append('ZTZ-99B variant files missing')
# From 0.9.5-dev.20 (Osama 22 Nov 2026 03:07 PST: "the website button dissappears when you click anywhere on the menu"): no click-outside
# hiding; the banner shows exactly while the music pack selector would (Home tab selected).
if m>=key('0.9.5-dev.20'):
    if 'click outside the banner'.encode('utf-16-le') in z.read('Mods/FreedomArrow.Runtime.dll'):bad.append('runtime DLL still hides the website banner on a click outside it')
# From 0.9.5-dev.46 (Osama 23 Nov 2026 04:4x PST, thread 1573505321010331651: "chinese players are reporting no ranked button"): the Play and Home
# tabs are found by their pages, not by the English labels "Play" / "Home" (RankedMenu.cs, WebsiteButton.cs); log 'Play tab found by its'.
if m>=key('0.9.5-dev.46'):
    if 'Play tab found by its'.encode('utf-16-le') not in z.read('Mods/FreedomArrow.Runtime.dll'):bad.append('runtime DLL still finds the Play tab only by the English label "Play" (no Ranked card in Chinese)')
# Osama 23 Nov 2026 12:5x: the launcher card picture must be the FA logo, not a guessed texture (BAModManager falls back to an image beside a
# package file, which picked an F-22 texture). From the build after 0.9.5b the package root carries preview.png = mod/preview.png (FA-patch-v2-square-512).
if m>key('0.9.5b'):
    _pv=(Path(__file__).resolve().parents[3]/'mod/preview.png').read_bytes()
    if 'preview.png' not in z.namelist() or z.read('preview.png')!=_pv:bad.append('preview.png (FA logo for the launcher card) missing or different at the package root')
if bad:sys.exit('QUEUED LATERALUS CHANGES MISSING FROM THE PACKAGE ('+str(len(bad))+'):\n'+'\n'.join(bad[:30]))
print(f'queued_checks: structural checks passed for {Path(pkg).name}')
