"""Package the next Freedom Arrow gameplay version over the previous gameplay package (and, in a model build, the next Models & music package).

Usage: package.py --prev VERSION --version VERSION --build N --base PREV_GAMEPLAY --outdir DIR [--assets ASSETS.bamod].
Changed constants, identity files and the version receipt go in. No complete package is written (gameplay builds since Lateralus
24 Nov 2026, model builds since 3 Dec 2026): a model build (--famodels / --asset / --drop-assets) reads the previous gameplay and
Models & music together (pkgview.Union), writes the gameplay package with the data files, and when model or music files changed
writes the next Models & music version (make_assets.py: previous assets - removed + changed). The checks read GAMEPLAY+ASSETS.
"""
from pathlib import Path
import argparse,hashlib,json,os,re,subprocess,sys,tempfile,zipfile
sys.path.insert(0,str(Path(__file__).parent));import make_assets
ROOT=Path(__file__).resolve().parents[2];REL=ROOT/'mod';SRC=REL/'source'
enc=lambda x:(json.dumps(x,indent=2,ensure_ascii=False)+'\n').encode()
sha=lambda b:hashlib.sha256(b).hexdigest()
def digest(p):
    with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
# 0.9.0-dev.4 (FAModels 0.3.26 textures, ~3,700 files): --asset files stay on disk until staged, not all in memory.
H=lambda x:digest(x) if isinstance(x,Path) else sha(x)
# BA build 27034064 (1 Dec 2026): the build checks read the vanilla tables of the game the package targets; FA_VANILLA overrides the 1.2.2.1 copy.
VANILLA_DIR=os.environ.get('FA_VANILLA','/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/vanilla-1.2.2.1')   # build-inputs since 12 Dec 2026 (old path is a link)
RENAMED_DLLS={f'Mods/{n}.dll':f'Mods/FA{n}.dll' for n in ('ArrowQueue','BALocalSkirmish','FlatIncomeMod','HudQuick','TeamVoice')}
ASSET=('Mods/FAModels.dll','Mods/FAMusic.dll','Mods/FAUnitAnimationPivots.dll','Mods/FA099bAnimationFix.dll','UserData/FAModels/','UserData/FAMusic/','UserData/FAAssets/','UserData/FreedomArrow/Native/')
NATIVE='UserData/FreedomArrow/Native/'   # native model sets (tools/native-models/native_hook.py): in Models & music, never pinned in a manifest
p=argparse.ArgumentParser(description=__doc__)
for x in('prev','version','base','outdir','zip'):p.add_argument('--'+x,required=x!='zip',default='zip' if x=='zip' else None)
p.add_argument('--drop-assets',help='file listing asset paths to remove from the package (0.9.0-dev.4: PNGs replaced by FAModels 0.3.26 .fat textures)');p.add_argument('--assets',help='assets .bamod that the gameplay package pairs with (default: the one in the previous receipt)');p.add_argument('--complete-only',action='store_true',help=argparse.SUPPRESS);p.add_argument('--game-dir',default='/home/sam/tars/work/ba-dev/replicas/codex/work/ba-tool-verification-20261102/baseline-vengeance',help='Broken Arrow folder with the pinned native missions the scenario builder reads');p.add_argument('--build',type=int,required=True);p.add_argument('--famodels',help='new Mods/FAModels.dll for the complete package only (launcher assets package unchanged)');p.add_argument('--asset',action='append',default=[],help='PKGPATH=LOCALFILE model/texture file for the complete package only');a=p.parse_args()
# Lateralus 24 Nov 2026 ("in the future don't let models be re-staged while another thread is building a dev build"): 0.9.7-dev.3's first run read
# work/model-rework-096/stage while another thread rebuilt it (FileNotFoundError on a .fas). The packager holds this lock (shared) until it exits;
# every model stage.py takes it exclusively and stops while it is held. A stage that is already running is waited for.
import fcntl, contextlib
_STAGE_LOCK=Path('/home/sam/tars/work/ba-dev/replicas/codex/work/.model-stage.lock')
if _STAGE_LOCK.parent.is_dir():
    _stage_lock=_STAGE_LOCK.open('a')
    try:fcntl.flock(_stage_lock,fcntl.LOCK_SH|fcntl.LOCK_NB)
    except BlockingIOError:print('A model stage is running; waiting for it to finish before packaging.',flush=True);fcntl.flock(_stage_lock,fcntl.LOCK_SH)
if a.complete_only:raise SystemExit('--complete-only is retired (Lateralus 13 Nov 2026: gameplay and assets are always available separately). A new assets version is made automatically.')
base=Path(a.base);out=Path(a.outdir);out.mkdir(parents=True,exist_ok=True);V=a.version
# Repo cleanup step 1 (Lateralus 22 Nov 2026, docs/development/REPO-CLEANUP-PLAN.md): out/receipts is the one record of builds. It replaced
# out/0.8 plus the receipts left in out/local-* (which let eleven different models files be called Assets 0.2.52). Every build reads and
# writes its receipt only there.
RCPT=REL/'out/receipts'
# A second packing of a version that is on no list (1.0.1-dev.10: 628, then 629; Virgil V848 A) stands on the first one: BA_FIRST_PACKING=<its receipt, put away>, --prev the same version.
_first=os.environ.get('BA_FIRST_PACKING');assert bool(_first)==(a.prev==a.version) and not (_first and (RCPT/f'FreedomArrow-{a.version}.json').exists()),'a version is built on itself only with BA_FIRST_PACKING, and its receipt must be put away'
prev=json.loads((Path(_first) if _first else RCPT/f'FreedomArrow-{a.prev}.json').read_text());_bd=digest(base)
MODEL_BUILD=bool(a.famodels or a.asset or a.drop_assets)
# Lateralus 3 Dec 2026 ("are complete mod packages even necessary anymore?", "Just tell me if its necessary", "go"): no complete package,
# not for gameplay builds (24 Nov) and not for model builds. A model build writes the gameplay package and, when model or music files
# changed, the next Models & music package directly; checks read GAMEPLAY+ASSETS through pkgview.py.
assert not (prev.get('complete') and _bd==prev['complete']['sha256']),f'--base is the {a.prev} complete package; complete packages are retired: pass its gameplay package'
assert _bd==prev['gameplay']['sha256'],f'--base is not the {a.prev} gameplay package'
PREV_ASSETS=Path(a.assets or prev['assets'].get('path') or sys.exit(f'{a.prev} receipt names no assets path; pass --assets'))
# Reapply the pinned battle fixes (dev.8 transport seats; the HQ-11 mast is in the native set itself since 0.2.185) whenever native models are restaged, 0.9.14 and every later
# version: the native sets predate them (16 Dec 2026: 0.9.15-dev.1 first built without them). Gameplay-only builds inherit the paired assets.
TRANSPORT_BATCH = V == '0.9.14-dev.8' or (MODEL_BUILD and tuple(int(x) for x in re.match(r'\d+\.\d+\.\d+',V)[0].split('.')) >= (0,9,14))
GAMEPLAY_ONLY = not (MODEL_BUILD or TRANSPORT_BATCH)
print('package mode:','gameplay only' if GAMEPLAY_ONLY else 'model build: gameplay + Models & music (no complete package)',flush=True)
# Osama 13 Nov 12:39 ("make sure the model fixes land with your other thread"): two threads build on this branch. Stack every
# build on the newest receipt, and refuse a package that drops the dev.35-38 model/camo/data fixes (check_model_carry.py; retired 3 Dec 2026).
# 0.9 (Osama 14 Nov 2026 11:05 PST, "launch this as 0.9"): 0.9.0-dev.N builds continue in out/0.8 after 0.8.0-dev.105.
# Lateralus 19 Nov 2026: playtests are 0.9.1, 0.9.2, ...; dev builds toward them 0.9.1-dev.N. fa_version orders all of them.
sys.path.insert(0,str(Path(__file__).resolve().parent));from fa_version import PATTERN as _VP,key as _vkey
sys.path.insert(0,str(Path(__file__).resolve().parent/"lateralus"));import roc_hook
ROC_STAGE=Path('/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels')   # build-inputs since 12 Dec 2026 (work/roc-20261125/stage is a link)   # ROC model stage (not in git)
_receipts=[(m[1],f) for f in RCPT.glob('FreedomArrow-[0-9]*.json') if (m:=re.fullmatch(r'FreedomArrow-('+_VP+r')\.json',f.name))]
# The record holds every line (main development, hotfixes, the model rework batch), so the base must be the newest build OLDER than
# the one being made: 0.9.5b-dev.2 builds on 0.9.5b-dev.1 even when a 0.9.6-dev.95 test build exists.
_vV=_vkey(re.match(_VP,V)[0])   # a test build such as 0.9.4-dev.1-test1 sorts as 0.9.4-dev.1
newest=max(((_vkey(v),v) for v,f in _receipts if _vkey(v)<_vV))
# 0.9.6 release (24 Nov 2026): the old 0.9.6-dev.90-97 receipts are Osama's retired 23 Nov model-rework test line (redone tonight on
# codex/development); they sort above dev.20, so the release names the reason to build on a different base: BA_PREV_REASON=<why>.
if a.prev!=newest[1] and os.environ.get('BA_PREV_REASON'):print(f'--prev {a.prev} kept over newer receipt {newest[1]}: {os.environ["BA_PREV_REASON"]}')
else: assert a.prev==newest[1],f'--prev {a.prev} is not the newest build before {V} ({newest[1]}); build on it so other threads\' fixes are kept'
# Osama 14 Nov 2026 15:39 PST ("make sure dev builds we aren't skipping"): the #build-install dev-build post fell behind from 0.8.0-dev.82
# to 0.9.0-dev.2. The next build may start only after the previous one is on that post (work/build-install/devpost.py).
_st=json.loads(Path('/home/sam/tars/work/ba-dev/replicas/codex/work/build-install/state.json').read_text()).get('dev_build',{}).get('version')
if _st!=a.prev and not os.environ.get('BA_DEVPOST_SKIP'):raise SystemExit(f'The #build-install dev-build post shows {_st}, not {a.prev}. Upload {a.prev} (gameplay, assets) and run work/build-install/devpost.py first, or set BA_DEVPOST_SKIP=<reason>.')
# Native-only rule (Lateralus 19 Dec 2026 22:0x, thread Lateralus2): every build stops when script-animation files changed or were added,
# the held companion animation DLL was released, or FANative/FAModels grew FAModels-style code (tools/native-models/native_only_gate.py).
sys.path.insert(0,str(ROOT/'tools/native-models'));import native_only_gate;print('Native-only gate:',json.dumps(native_only_gate.check(),ensure_ascii=False),flush=True)
# Lateralus 26 Dec 2026 ("make it standard to check everything whenever the vanilla game updates"): no build for a game version whose hooks were not swept.
if subprocess.run([sys.executable,str(ROOT/'tools/game-update/hook_sweep.py'),'gate']).returncode:raise SystemExit('The hooks were not checked against this game version (above): docs/development/GAME-UPDATE.md')
# Osama 1 Jan 2027: the host's deck choice for the bots stays in dev builds.
import bot_decks_gate;bot_decks_gate.gate(V)
# Lateralus 31 Dec 2026: every build has what the hotfixes of the live version brought.
if subprocess.run([sys.executable,str(ROOT/'tools/pla-specs/hotfix_gate.py'),V]).returncode:raise SystemExit('A hotfix of the live version is not in this tree (above). Carry it over; if it is here in another form, compare the two and write the line in tools/pla-specs/hotfix-carried.json')
# Lateralus 28 Dec 2026: the ordinary bots and the LLM's team share their unit behaviours; each difference has its line in AiRules.cs.
if subprocess.run([sys.executable,str(ROOT/'tools/ai-sim/rules.py'),'-q']).returncode:raise SystemExit('A behaviour of only one AI team is not in mod/source/runtime-qa/AiRules.cs (above)')
# The general's code is on this branch since 25 Dec 2026 (Osama: "keep everything on one branch", "On the dev branch"), and its live bridge is a copy of its own: with an old one ChatGPT is silent on every "vs AI ChatGPT" map. Every build has those maps since 0.9.16-rc.2 (Osama 26 Dec 2026: "That's the main point of the patch"), so every build is checked.
if not os.environ.get('BA_OLD_BRIDGE_OK'):   # with the python the live bridge runs on (fa-ai-public.service): since v914 its code needs 3.12 or later, and the packer's own 3.11 cannot read it
    if subprocess.run(['/run/current-system/sw/bin/python3','-I',str(ROOT/'tools/ai-general/live_gate.py')]).returncode:raise SystemExit('The live ChatGPT bridge is older than the general in this build (above). Update it with the build; BA_OLD_BRIDGE_OK=<why> builds all the same')
gameplay=out/f'FreedomArrow-{V}.bamod'
import pkgview, unit_status
# A model build reads the previous gameplay and Models & music together (every file); a gameplay build reads the gameplay package only.
with (pkgview.Union([base,PREV_ASSETS]) if MODEL_BUILD else zipfile.ZipFile(base)) as z:
    whole=json.loads(z.read('UserData/FreedomArrow/pla-package-manifest.json'));assert whole['label']=='Freedom Arrow '+a.prev
    core=json.loads(z.read('UserData/FreedomArrow/payload-manifest.json'))
    # preview.png (Osama 23 Nov 2026: the launcher card showed an F-22 texture): BAModManager stores a root preview.* as the pack's picture
    # (ModService, PreviewNames) and installs nothing into the game for it, so it stays out of the payload lists below.
    override={'mod.json':(REL/'mod.json').read_bytes(),'README.md':(ROOT/'README.md').read_bytes(),'preview.png':(REL/'preview.png').read_bytes(),'Mods/FreedomArrow.Runtime.dll':(SRC/'runtime-qa/bin/Release/net6.0/FreedomArrow.Runtime.dll').read_bytes()}
    dll=override['Mods/FreedomArrow.Runtime.dll'];assert [dll[m.end():m.end()+m.group(1)[0]].decode() for m in re.finditer(rb'\x0dFreedom Arrow(.)',dll,re.S)]==[V]   # re.S: a 10-character version has length byte 0x0a (newline)
    for f in (SRC/'UserData/FreedomArrow/constants').glob('*.json'):
        k=f.relative_to(SRC).as_posix()
        if f.read_bytes()!=z.read(k):override[k]=f.read_bytes()
    for name in ['channel.json','pla-build.json','pla-spec-assignments.json',f'pla-{V}.json']:k='UserData/FreedomArrow/'+name;override[k]=(SRC/k).read_bytes()
    # nlos.json: NLOS trait list (0.8.0-dev.7). projectile-health.json: interceptable missile HP; spaag-weapons.json: SPAAG card DPS and burst refill (Lateralus missile-hp tests, 15 Nov 2026). dazzler.json: ZTZ-99A laser dazzler (Osama 16 Nov 2026). mirror-skins.json + FA_F22_MIRROR_*.png: F-22 mirror-finish option (Osama 16 Nov 2026, MirrorSkin.cs). FA_ROC_M1A2T_*.png: ROC M1A2T camo (Osama 29 Nov 2026).
    # compatibility.json: game build pins (BA 1.2.2.1 port, 16 Nov 2026: dev.19 shipped the old GameAssembly pin because this file was carried from the base).
    # squad-reload.json: written by batch_0_9_5b from 0.9.8-dev.1 (Reserve Marines LAW 5 -> 8 carriers, Lateralus 26 Nov 2026); before, taken from the base package.
    # game-config.json: from 0.9.0-dev.36 it carries StressRecoveryMultiplier (Lateralus 17 Nov 2026); before, it was taken from the base package.
    # detection-config.json: forest Opacity/Multiplier from 0.9.8 (option B). It was carried from the base before, so dev.9 shipped the new 7-value
    # parser with the old 5-value file and the whole detection hook failed (Lateralus 28 Nov 2026). spotting-caps.json: Proposal W, from 0.9.8.
    for k in ('UserData/FreedomArrow/detection-config.json','UserData/FreedomArrow/spotting-caps.json','UserData/FreedomArrow/optics-names.json','UserData/FreedomArrow/game-config.json','UserData/FreedomArrow/squad-reload.json','UserData/FreedomArrow/deck-migration.json','UserData/FreedomArrow/crit-heat.json','UserData/FreedomArrow/weapon-hud-references.json','UserData/FreedomArrow/infantry-damage.json','UserData/FreedomArrow/sniper-rof.json','UserData/FreedomArrow/card-order.json','UserData/FreedomArrow/nlos.json','UserData/FreedomArrow/projectile-health.json','UserData/FreedomArrow/spaag-weapons.json','UserData/FreedomArrow/dazzler.json','UserData/FreedomArrow/compatibility.json','UserData/FreedomArrow/plane-refund.json','UserData/FreedomArrow/sead-overkill.json','UserData/FreedomArrow/helicopter-range.json','UserData/FreedomArrow/mirror-skins.json','UserData/FreedomArrow/skin-donors.json','UserData/FreedomArrow/FA_F22_MIRROR_ALBEDO.png','UserData/FreedomArrow/FA_F22_MIRROR_MASK.png','UserData/FreedomArrow/FA_F22_MIRROR_LITMASK.png'):
        if (SRC/k).exists() and (k not in z.namelist() or (SRC/k).read_bytes()!=z.read(k)):override[k]=(SRC/k).read_bytes()
    # ROC M1A2T camo (Osama 29 Nov 2026, MirrorSkin.cs): dev and test builds only, like the rest of ROC; a release or RC gets mirror-skins.json
    # without the 'ROC ...' entries and no FA_ROC_*.png (roc_hook.release_has_roc refuses either).
    _msk='UserData/FreedomArrow/mirror-skins.json';_ms=json.loads((SRC/_msk).read_text())
    if roc_hook.dev_version(V):
        for f in sorted((SRC/'UserData/FreedomArrow').glob('FA_ROC_*.png')):
            k=f.relative_to(SRC).as_posix()
            if k not in z.namelist() or f.read_bytes()!=z.read(k):override[k]=f.read_bytes()
    else:
        _ms['skins']=[e for e in _ms['skins'] if not unit_status.is_dev_only(e['unit'])];_b=(json.dumps(_ms,indent=2,ensure_ascii=False)+'\n').encode()
        if _msk not in z.namelist() or _b!=z.read(_msk):override[_msk]=_b
        else:override.pop(_msk,None)
    # F-35 with British and Dutch markings (Osama 28 Dec 2026, tools/euro/f35_markings.py): the picture goes with its mirror-skins.json entry.
    _eus={'UserData/FreedomArrow/'+e['albedo'] for e in _ms['skins'] if e['albedo'].startswith('FA_EU_')}
    for k in sorted(_eus):
        if k not in z.namelist() or (SRC/k).read_bytes()!=z.read(k):override[k]=(SRC/k).read_bytes()
    # China voice lines (Osama 16 Nov 2026 19:56 PST, dev.34): tools/china-voice/stage.py writes ChinaVoice/ and china-voices.json; ChinaVoice.cs plays them.
    # dev.35 warning sounds (AlertSounds.cs): nuclear announcements by faction, C-RAM ballistic alarm, Burke aircraft alarm.
    # Loading screens (Osama 18 Nov 2026, LoadingScreens.cs): UserData/FreedomArrow/loading/*.png replace every vanilla loading picture.
    for f in sorted([*(SRC/'UserData/FreedomArrow/loading').glob('*.png'),*(SRC/'UserData/FreedomArrow/menu-art').glob('*.png'),*(SRC/'UserData/FreedomArrow/ranked').rglob('*.png'),SRC/'UserData/FreedomArrow/menu-art/menu-art.json',SRC/'UserData/FreedomArrow/china-voices.json',*(SRC/'UserData/FreedomArrow/ChinaVoice').rglob('*.mp3'),*(SRC/'UserData/FreedomArrow/audio').glob('*.mp3'),*(SRC/'UserData/FreedomArrow/audio').glob('*.ogg')]):
        k=f.relative_to(SRC).as_posix()
        if f.is_file() and (k not in z.namelist() or f.read_bytes()!=z.read(k)):override[k]=f.read_bytes()
    # Lateralus 13 Nov 2026: maps live in maps/scenarios (moved from the frozen 0.7 branch) and their zone values in
    # maps/source/UserData/FAConquestPrototype/settings.json. Rebuild every scenario from source on each build.
    with tempfile.TemporaryDirectory() as built_dir:
        scenario_cmd=[sys.executable,str(ROOT/'maps/scenarios/make_scenario.py'),'--game-dir',a.game_dir,'--out',built_dir]
        subprocess.run(scenario_cmd,check=True)
        built={'UserData/FreedomArrow/scenarios/'+f.relative_to(built_dir).as_posix():f.read_bytes() for f in Path(built_dir).rglob('*') if f.is_file()}
    # Lateralus 23 Nov 2026 (0.9.6): the map list (exact names, IDs, size, ranked pool) from maps/maps.json, checked by make_scenario.py.
    # The game (MapSizes.cs) and the ranked hub read it instead of the [NvN] tag in the name.
    k='UserData/FreedomArrow/maps.json';built_registry=built.pop('UserData/FreedomArrow/scenarios/_maps.json',None)
    if _vkey(V)>=_vkey('0.9.6-dev.1'):
        assert built_registry,'make_scenario.py wrote no map list'
        if k not in z.namelist() or z.read(k)!=built_registry:override[k]=built_registry
    for k,b in built.items():
        if k not in z.namelist() or z.read(k)!=b:override[k]=b
    # Lateralus 20 Nov 2026: New / Updated tags on the Create a lobby map cards, against the last release of an earlier patch (map_labels.py, MapLabels.cs).
    if _vkey(V)>=_vkey('0.9.2-dev.8'):
        import map_labels;_since,_labels=map_labels.labels(V,built);k='UserData/FreedomArrow/map-labels.json'
        if k not in z.namelist() or z.read(k)!=_labels:override[k]=_labels
        print(f'map labels against {_since}:',json.loads(_labels)['maps'])
    # Osama 3 Dec 2026: yellow NEW tag on new US / Russian units until the player clicks them; green DEV tag on dev-build units the live
    # release does not have (dev builds only). unit_labels.py, UnitLabels.cs.
    if _vkey(V)>=_vkey('0.9.11-dev.1'):
        import unit_labels;k='UserData/FreedomArrow/unit-labels.json'
        _ul=unit_labels.labels(lambda n:override[n] if n in override else z.read(n) if n in z.namelist() else None,VANILLA_DIR,roc_hook.dev_version(V))
        if k not in z.namelist() or z.read(k)!=_ul:override[k]=_ul
        print('UNIT TAGS',{k:len(v) if isinstance(v,dict) else v for k,v in json.loads(_ul).items()})
    retired_scenarios=[n for n in z.namelist() if n.startswith('UserData/FreedomArrow/scenarios/') and not n.endswith('/') and n not in built and not (roc_hook.dev_version(V) and '/scenarios/FA TEST ' in n)]
    # 0.9.0-dev.43 (Osama 18 Nov: Delta loading screen 'third hand'): the loading folder is exact, so a replaced picture leaves the package.
    retired_scenarios+=[n for n in z.namelist() if n.startswith('UserData/FreedomArrow/loading/') and not n.endswith('/') and not (SRC/n).is_file()]
    # The zone sounds of 1.0.1-dev.2 and dev.3 were taken out (Lateralus 30 Dec 2026; archive/zone-sounds): their files leave the package too.
    retired_scenarios+=[n for n in z.namelist() if re.fullmatch(r'UserData/FreedomArrow/audio/zone-[\w-]+\.ogg',n) and not (SRC/n).is_file()]
    # ROC skin pictures from a dev base leave a release or RC (see the ROC M1A2T camo note above).
    if not roc_hook.dev_version(V):retired_scenarios+=[n for n in z.namelist() if n.startswith('UserData/FreedomArrow/FA_ROC_')]
    retired_scenarios+=[n for n in z.namelist() if re.fullmatch(r'UserData/FreedomArrow/FA_EU_\w+_ALBEDO\.png',n) and n not in _eus]
    conquest=ROOT/'maps/source/UserData/FAConquestPrototype'
    settings=(conquest/'settings.json').read_bytes();compat=json.loads((conquest/'compatibility.json').read_text())
    compat['UserData/FAConquestPrototype/settings.json']=sha(settings)
    # 28 Nov 2026 (overnight test, bugs thread 1573561286803980289): dev.8 and dev.9 shipped the 25 Nov FABALocalSkirmish.dll from the base package, so
    # the 27 Nov local AI work (always-transport, Easy..Challenge, Skirmish button -> vs-AI lobby) never reached a build. The DLL is now taken
    # from mod/source/offline-mod/bin/Release (build it before packaging; it must be newer than LocalSkirmish.cs) and pinned in compatibility.json.
    _ls=SRC/'offline-mod/bin/Release/BALocalSkirmish.dll'
    _src=[SRC/'offline-mod'/n.replace('\\','/') for n in re.findall(r'<Compile Include="([^"]+)"',(SRC/'offline-mod/BALocalSkirmish.csproj').read_text())];assert len(_src)>=4,_src
    assert _ls.is_file() and _ls.stat().st_mtime>=max(f.stat().st_mtime for f in _src),'build mod/source/offline-mod (dotnet build BALocalSkirmish.csproj -c Release) first: the DLL is missing or older than one of its sources'
    if z.read('Mods/FABALocalSkirmish.dll')!=_ls.read_bytes():override['Mods/FABALocalSkirmish.dll']=_ls.read_bytes()
    compat['Mods/FABALocalSkirmish.dll']=sha(_ls.read_bytes());compat=enc(compat)
    for k,b in (('UserData/FAConquestPrototype/settings.json',settings),('UserData/FAConquestPrototype/compatibility.json',compat)):
        if z.read(k)!=b:override[k]=b
    # Lateralus 19 Nov 2026 (thread 1572724406642286692, "queue it"; asked 18 Nov: "rename any .dll our mod uses to include FA, e.g.
    # FAArrowQueue.dll"): from 0.9.1-dev.2 the five third-party DLLs ship as FA + their old name. MelonLoader loads a mod whatever its file
    # name; assembly names, MelonPreferences and UserData/ArrowQueue.cfg do not change. The launcher's update removes files the new package
    # no longer has (BAModManager ModService.RemovePackageFiles), so the old copies go. ThirdPartyGuard keeps FATeamVoice/FAHudQuick cosmetic.
    if _vkey(V)>=_vkey('0.9.1-dev.2'):
        for old,new in RENAMED_DLLS.items():
            if old in z.namelist():
                assert new not in z.namelist() and new not in override,new
                override[new]=z.read(old);retired_scenarios.append(old)
                if old in core['sha256']:core['sha256'][new]=H(override[new])
                whole['core_paths']=[new if x==old else x for x in whole['core_paths']]
            else:assert new in z.namelist(),('neither name in the base package',old)
    # BA build 27034064 (Osama 1 Dec 2026 10:04: "patch our own copy"): our patched third-party DLLs (mod/source/third-party/patched, made by
    # tools/third-party/Patcher) replace the copies in the base package.
    for _n in ('ArrowQueue','TeamVoice','HudQuick','FlatIncomeMod'):   # FlatIncomeMod: its embedded SteamAvatars (1 Dec 11:4x)
        _f=SRC/f'third-party/patched/{_n}.dll'
        if _f.is_file() and (f'Mods/FA{_n}.dll' not in z.namelist() or z.read(f'Mods/FA{_n}.dll')!=_f.read_bytes()):override[f'Mods/FA{_n}.dll']=_f.read_bytes()
    # Osama 2 Dec 2026 (thread 1573418243715113213, "Provide logging and add it to the next dev build"): Aurka's ArrowReplay 0.7.4 (tools/arrow-replay)
    # went in dev builds only and is pinned in the payload manifest.
    # Lateralus 2 Dec 2026 ("can we rename it to FreedomArrowReplay"): from 0.9.10-dev.7 dev builds ship FA's fork, Mods/FreedomArrowReplay.dll
    # (mod/source/freedom-arrow-replay, built to tools/freedom-arrow-replay); Aurka's Mods/ArrowReplay.dll leaves every package.
    # Lateralus 2 Dec 2026 21:0x (Lateralus3, 0.9.10-rc.1): "patch notes should say that replays are functioning in this patch now, its the main
    # reason for the patch": FreedomArrowReplay ships in every build from 0.9.10 on, RCs and releases too.
    _ar='Mods/FreedomArrowReplay.dll'
    _arb=(ROOT/'tools/freedom-arrow-replay/FreedomArrowReplay.dll').read_bytes()
    if _ar not in z.namelist() or z.read(_ar)!=_arb:override[_ar]=_arb
    core['sha256'][_ar]=sha(_arb)
    if 'Mods/ArrowReplay.dll' in z.namelist():retired_scenarios.append('Mods/ArrowReplay.dll')
    # Osama 9 Dec 2026 (bugs thread 1573561286803980289, "Add to Dev but warn lateralus that this doesn't go into rc or live without his ok"):
    # Aurka's Tow 0.4.6-test (mod/source/third-party/tow, built to tools/tow/FATow.dll; rules UserData/FreedomArrow/Tow/fa/_tow.json) ships in
    # dev builds only (until 29 Dec 2026, see below).
    _tw,_twr='Mods/FATow.dll','UserData/FreedomArrow/Tow/fa/_tow.json'
    # Lateralus 10 Dec 2026 21:0x (thread Lateralus4): Tow left dev builds in 0.9.13-dev.4 while a stutter against the AI was suspected.
    # 22:2x, after perf-detail showed the stutter is the PvE AI's 1 s planning pass (mod code 0.7-2 ms of each slow frame): "restore the
    # other thing I removed". Back in dev builds from 0.9.13-dev.5.
    # Osama 29 Dec 2026 01:02 (thread 1567745029781454889), asked about the RC and the public 1.0.0: "just add the towing". He takes back his own
    # condition of 9 Dec: towing ships in every build, RC and release too, from 1.0.0-rc.1. TOW = False takes it out of every build again.
    TOW = True
    if TOW:
        _twb=(ROOT/'tools/tow/FATow.dll').read_bytes();_twj=(SRC/'third-party/tow/_tow.example.json').read_bytes()
        if _tw not in z.namelist() or z.read(_tw)!=_twb:override[_tw]=_twb
        if _twr not in z.namelist() or z.read(_twr)!=_twj:override[_twr]=_twj
        core['sha256'][_tw]=sha(_twb)
    else:
        retired_scenarios+=[n for n in (_tw,_twr) if n in z.namelist()];core['sha256'].pop(_tw,None)
    assert json.loads(override['mod.json'])['version']==V and json.loads(override['UserData/FreedomArrow/channel.json'])['package_version']==V
    assert not any(n.startswith(ASSET) for n in override),'models/music must not change'
    if a.famodels:override['Mods/FAModels.dll']=Path(a.famodels).read_bytes()   # goes into the Models & music package
    for spec in a.asset:
        k,f=spec.split('=',1);assert k.startswith(('UserData/FAModels/','UserData/FAMusic/','Mods/FAMusic.dll')),k;override[k]=Path(f)
    # Osama 28 Nov 2026 00:1x ("make sure all the 130 files are pushed in the following build"): dev.9 was packed with dev.8's --asset list,
    # so 130 files staged since then (e.g. the Lynx Laser ball sheet its .fam asks for) were left out and 481 shipped in their dev.8 versions.
    # A model build that takes any file from a model stage folder must take every file in that folder (infantry-weapons.json excepted).
    _stages={Path(str(f)).parent for f in override.values() if isinstance(f,Path) and '/stage/UserData/FAModels' in str(f)}
    for _sd in {Path(str(d).split('/stage/UserData/FAModels')[0]+'/stage/UserData/FAModels') for d in _stages}:
        _given={str(f) for f in override.values() if isinstance(f,Path)}
        _miss=sorted(str(q.relative_to(_sd)) for q in _sd.rglob('*') if q.is_file() and q.name!='infantry-weapons.json' and str(q) not in _given)
        assert not _miss,(f'model stage {_sd}: {len(_miss)} staged files not passed as --asset (stale list?)',_miss[:10])
    # ROC (Lateralus 28 Nov 2026: "there is absolutely no reason ROC can't be visible in dev builds. We only need it to be hidden from public
    # release"): a dev or test model build adds the ROC model add-on, i.e. every file of the ROC stage (tools/roc/models/pipeline/stage_roc.py;
    # not in git), its models.json entries (tools/roc/models/roc-models.json) and its infantry weapon rules (roc-weapon-rules.json). A public
    # release adds none of it, and the release check at the end refuses a package that has any.
    _rocm=ROOT/'tools/roc/models';_rocstale=set()
    # Gameplay-only builds keep the paired Models & music untouched, so the add-on comes with the next model build.
    if MODEL_BUILD and roc_hook.loads(V) and (_rocm/'roc-models.json').is_file():
        assert ROC_STAGE.is_dir(),('ROC model stage missing; run tools/roc/models/pipeline/stage_roc.py',ROC_STAGE)
        _rf=[q for q in sorted(ROC_STAGE.rglob('*')) if q.is_file()]
        # Shawn 28 Nov 18:5x (Land Sword II still rough in dev.12): a model build adds the stage over the previous Assets, so ROC model files the
        # stage no longer has stayed in the pack (Assets 0.2.119: the 10 LSW2 normal maps truck_tone.py removed, 1 TB2000 map), and FAModels
        # loads <tex>_n.fat whenever it exists. The stage is the whole ROC model set (stage_roc.py rebuilds it), so drop the rest.
        for q in _rf:
            k='UserData/FAModels/'+q.relative_to(ROC_STAGE).as_posix();assert k not in override,('ROC stage file already given',k);override[k]=q
        _rocstale={n for n in z.namelist() if n.startswith('UserData/FAModels/') and n.rsplit('/',1)[-1].startswith(('m_roc_','roc_','w_roc_')) and n not in override}
        _mk='UserData/FAModels/models.json';_mj=json.loads(Path(override[_mk]).read_bytes() if isinstance(override.get(_mk),Path) else override.get(_mk) or z.read(_mk))
        _roc=json.loads((_rocm/'roc-models.json').read_text())
        # 0.9.9-dev.7 (1 Dec 2026): a model build over a dev base (whose Assets already carry the ROC add-on) replaces the ROC entries
        _mj={k:v for k,v in _mj.items() if not k.startswith('ROC ')}
        assert all(k.startswith('ROC ') for k in _roc) and not set(_roc)&set(_mj),('ROC models.json entries must be new and named ROC ...',sorted(set(_roc)&set(_mj))[:5])
        _mj.update(_roc);override[_mk]=(json.dumps(_mj,indent=1,ensure_ascii=False)+'\n').encode()
        _wk='UserData/FAModels/infantry-weapons.json';_wl=json.loads(Path(override[_wk]).read_bytes() if isinstance(override.get(_wk),Path) else override.get(_wk) or z.read(_wk))
        _rw=json.loads((_rocm/'roc-weapon-rules.json').read_text());_wl=[r for r in _wl if not 5000<=r['unitId']<=5999]
        assert all(5000<=r['unitId']<=5999 for r in _rw) and not {r['unitId'] for r in _wl}&{r['unitId'] for r in _rw},'ROC weapon rules must be ROC units only'
        override[_wk]=(json.dumps(_wl+_rw,indent=1,ensure_ascii=False)+'\n').encode()
        print('ROC model add-on:',len(_rf),'stage files,',len(_roc),'models.json entries,',len(_rw),'weapon rules')
    # Lateralus 28 Nov 2026 23:1x: "ROC stays out of RC builds, it will have to wait until 0.9.9". A release/RC model build is made over the
    # previous Assets, which a dev model build gave the ROC add-on (0.2.120: 946 files, 28 models.json entries, 13 weapon rules), so it takes
    # all of that out again: the files release_has_roc looks for, models.json and paint-schemes.json entries named 'ROC ...', and ROC
    # infantry weapon rules (units 5000-5999).
    elif MODEL_BUILD and not roc_hook.loads(V):
        def _jl(k):v=override.get(k);return json.loads(v.read_bytes() if isinstance(v,Path) else v if v is not None else z.read(k))
        _rocstale={n for n in set(override)|set(z.namelist()) if re.search(r'UserData/FAModels/(.*/)?(m_roc_|roc_|w_roc_|ROC_)|-roc\.json$',n)}
        for n in _rocstale:override.pop(n,None)
        _rocstale&=set(z.namelist())
        _n={}
        for _k,_f in (('UserData/FAModels/models.json',lambda d:{k:v for k,v in d.items() if not k.startswith('ROC ')}),
                      ('UserData/FAModels/paint-schemes.json',lambda d:{k:v for k,v in d.items() if not k.startswith('ROC ')}),
                      ('UserData/FAModels/infantry-weapons.json',lambda d:[r for r in d if not 5000<=r.get('unitId',0)<=5999])):
            if _k in override or _k in z.namelist():
                _d=_jl(_k);_o=_f(_d);_n[_k.rsplit('/',1)[-1]]=len(_d)-len(_o);override[_k]=(json.dumps(_o,indent=1,ensure_ascii=False)+'\n').encode()
        print('ROC out of release/RC:',len(_rocstale),'files from the previous Assets,',_n)
    # Test units never ship in a release or a release candidate (Lateralus 28 Nov 2026 14:2x: "test units should never be in any release builds or RC
    # builds"; their cards go in lateralus/release_content_1128.py). A release/RC model build leaves out every models.json entry of a unit on the
    # dev-only list (tools/pla-specs/dev-only-units.json; Lateralus 20 Dec 2026: the list, not the word TEST in a name), its paint scheme, and the Arsenal files only those entries use (e.g. the ol_* one-layer copies, file name + its _tex/.mat.json).
    # Files another entry uses (the parents' battle models) stay. The release check at the end refuses a package that still has such an entry.
    _test_drop=set()
    if MODEL_BUILD and not roc_hook.dev_version(V):
        from release_content_1128 import is_dev_only as _dev_only   # the list tools/pla-specs/dev-only-units.json (Lateralus 20 Dec 2026), not the name
        def _jload(k):v=override.get(k);return json.loads(v.read_bytes() if isinstance(v,Path) else v if v is not None else z.read(k))
        _mk='UserData/FAModels/models.json';_mj=_jload(_mk)
        _tk=[k for k in _mj if _dev_only(k)]
        def _meshes(e):return {f for x in [e,*e.get('variants',[])] for f in [x.get('file'),x.get('battle'),*x.get('lods',[])] if f}
        _keep=set().union(*(_meshes(e) for k,e in _mj.items() if k not in _tk)) if len(_mj)>len(_tk) else set()
        _stems=sorted({f[:-4] for k in _tk for f in _meshes(_mj[k])-_keep if f.endswith('.fam')})
        _kstems=tuple(f[:-4] for f in _keep if f.endswith('.fam'))
        for n in sorted(set(override)|set(z.namelist())):
            b=n.rsplit('/',1)[-1]
            if n.startswith('UserData/FAModels/') and any(b.startswith(st) and b[len(st):len(st)+1] in ('.','_','@') for st in _stems) and not b.startswith(_kstems):
                _test_drop.add(n);override.pop(n,None)
        for k in _tk:del _mj[k]
        override[_mk]=(json.dumps(_mj,indent=1,ensure_ascii=False)+'\n').encode()
        _pk='UserData/FAModels/paint-schemes.json'
        if _pk in override or _pk in z.namelist():
            _ps=_jload(_pk);override[_pk]=(json.dumps({k:v for k,v in _ps.items() if not _dev_only(k)},indent=1,ensure_ascii=False)+'\n').encode()
        print('Test models out of release/RC:',len(_tk),'models.json entries,',len(_test_drop),'files')
    drops=sorted({l.strip() for l in Path(a.drop_assets).read_text().splitlines() if l.strip()}) if a.drop_assets else []
    drops=sorted(set(drops)|{n for n in _test_drop if n in z.namelist()})
    if _rocstale:drops=sorted(set(drops)|_rocstale);print('ROC model files no longer in the stage, dropped:',len(_rocstale),sorted(_rocstale)[:12])
    # Osama 22 Nov 2026 00:4x PST ("wait until next model asset update"): the grunt-only C&C voice clips leave with the next Assets
    # version, i.e. any build that changes models (--famodels / --asset). Gameplay-only hotfixes keep the current Assets untouched.
    _gd=Path(__file__).with_name('voice-grunt-drops.txt')
    if (a.famodels or a.asset) and _gd.exists():drops=sorted(set(drops)|{l.strip() for l in _gd.read_text().splitlines() if l.strip() and l.strip() in z.namelist()})
    # Osama 24 Nov 2026 22:1x ("keep this in our storage in case we want to readd them since they're game ready, pull them away"): 1,484 model
    # files no models.json entry uses (75 old models, 1.8 GB) leave with the next Assets version, i.e. any model build. The files are kept, with
    # their former units, in work/model-archive/leftovers-20261124 (index.json). To bring one back, copy it into the stage and remove its lines here.
    _bm=Path(__file__).with_name('banned-models.txt')
    _ban=tuple('UserData/FAModels/'+l.strip() for l in _bm.read_text().splitlines() if l.strip() and not l.startswith('#')) if _bm.exists() else ()
    if _ban:
        assert not [k for k in override if k.startswith(_ban)],('banned model files (banned-models.txt) in this build',[k for k in override if k.startswith(_ban)][:5])
        if a.famodels or a.asset:drops=sorted(set(drops)|{n for n in z.namelist() if n.startswith(_ban)})
    # Release-only bans (Osama 4 Dec 2026: KF51, KF41, Gepard, MAN HX77 back in dev builds only). A release/RC drops these files, from the stage and
    # from the base Assets, and every models.json entry that points at one; dev builds keep them.
    _rb=Path(__file__).with_name('release-banned-models.txt')
    _rban=tuple('UserData/FAModels/'+l.strip() for l in _rb.read_text().splitlines() if l.strip() and not l.startswith('#')) if _rb.exists() else ()
    if _rban and not roc_hook.dev_version(V):
        for _k in [k for k in override if k.startswith(_rban)]:del override[_k]
        if a.famodels or a.asset:drops=sorted(set(drops)|{n for n in z.namelist() if n.startswith(_rban)})
        _mk='UserData/FAModels/models.json'
        if _mk in override or _mk in z.namelist():
            _v=override.get(_mk);_mj=json.loads(_v.read_bytes() if isinstance(_v,Path) else _v if _v is not None else z.read(_mk))
            _pre=tuple(p.rsplit('/',1)[1] for p in _rban)
            def _hit(e):return any(str(f).startswith(_pre) for x in [e,*e.get('variants',[])] for f in (x.get('file'),x.get('battle'),*x.get('lods',[])) if f)
            _gone=[k for k,e in _mj.items() if _hit(e)]
            if _gone:
                for k in _gone:del _mj[k]
                override[_mk]=(json.dumps(_mj,indent=1,ensure_ascii=False)+'\n').encode()
            print('Release-banned models out of release/RC:',_gone)
    _ld=Path(__file__).with_name('leftover-model-drops.txt')
    if (a.famodels or a.asset) and _ld.exists():
        _left={l.strip() for l in _ld.read_text().splitlines() if l.strip()}
        # The model stage passes its whole set (--asset for every file), leftovers included: the list wins over the stage.
        _gone=_left&set(override)
        for k in sorted(_gone):del override[k]
        drops=sorted(set(drops)|{n for n in _left if n in z.namelist()})
        _gone|=set(drops)
        # Guard: no unit of the new models.json may use a dropped mesh (file, battle, LODs, variants).
        _mj=override.get('UserData/FAModels/models.json') or z.read('UserData/FAModels/models.json')
        _mj=json.loads(_mj.read_bytes() if isinstance(_mj,Path) else _mj);_use=set()
        for _e in _mj.values():
            for _x in [_e,*_e.get('variants',[])]:_use|={'UserData/FAModels/'+f for f in [_x.get('file'),_x.get('battle'),*_x.get('lods',[])] if f}
        # 25 Nov 2026 15:4x: the infantry weapon and body lists name model files too. The 24 Nov list dropped w_qbb95 (QBB-95), which only
        # infantry-weapons.json uses; FAModels then rejected the whole weapon list from Assets 0.2.100 on ("infantry rules rejected", every
        # China soldier on vanilla weapon models), found in Lateralus's dev.19 / dev.21 test logs.
        for _jn,_keys in (('infantry-weapons.json',('file','battle')),('infantry-bodies.json',('file',))):
            _j=override.get('UserData/FAModels/'+_jn) or (z.read('UserData/FAModels/'+_jn) if 'UserData/FAModels/'+_jn in z.namelist() else b'[]')
            for _r in json.loads(_j.read_bytes() if isinstance(_j,Path) else _j):
                _use|={'UserData/FAModels/'+f for f in [*(_r.get(k) for k in _keys),*_r.get('lods',[])] if f}
        assert not _use&_gone,('models.json or an infantry list uses a dropped leftover model',sorted(_use&_gone)[:5])
    # Osama 25 Nov 2026 00:2x ("lets not encrypt but lets rename at least"): model files named after a seller's model number or tag get our own
    # names in every model build (model-renames.txt). The renamed files go in, the old names leave, and the names inside the .fam files
    # (int32 length + UTF-8) and the FAModels .json files are rewritten. The launcher downloads the renamed files once.
    _rn=Path(__file__).with_name('model-renames.txt')
    if (a.famodels or a.asset) and _rn.exists():
        _map=dict(l.split() for l in _rn.read_text().splitlines() if l.strip() and not l.startswith('#'))
        _pat=re.compile(r'(?<![A-Za-z0-9_])('+'|'.join(map(re.escape,sorted(_map,key=len,reverse=True)))+r')(?=[_.])')
        _rb=re.compile(_pat.pattern.encode())
        def _fam(b):
            out,i=bytearray(),0
            for m in _rb.finditer(b):
                p0=m.start();n=int.from_bytes(b[p0-4:p0],'little');s0=b[p0:p0+n]
                assert 0<n<=512 and s0.startswith(m.group(1)) and s0.isascii(),('a model name in a .fam that is not a length-prefixed string',s0[:40])
                new=_pat.sub(lambda x:_map[x.group(1)],s0.decode()).encode()
                out+=b[i:p0-4]+len(new).to_bytes(4,'little')+new;i=p0+n
            return bytes(out+b[i:])
        _tmp=Path(tempfile.mkdtemp(prefix='renamed-models-',dir=out));import atexit,shutil;atexit.register(shutil.rmtree,_tmp,True)
        _names=set(z.namelist())|set(override);_done=0
        for n in sorted(_names):
            if not n.startswith('UserData/FAModels/') or n in drops:continue
            src=override.get(n)
            b=None
            if _pat.match(n.rsplit('/',1)[1]):
                d0,b0=n.rsplit('/',1);new=d0+'/'+_pat.sub(lambda x:_map[x.group(1)],b0,count=1)
                # 0.9.7-dev.18: a later model build stages the seller-named file again while the base Assets already holds the renamed one
                # (dev.11 renamed them): the newly staged file replaces the base copy. Two staged files that map to one name still stop the build.
                assert new not in override and not (new in _names and new not in z.namelist()),('renamed model file already exists',new)
                b=(src.read_bytes() if isinstance(src,Path) else src) if src is not None else z.read(n)
                if n.endswith('.fam'):b=_fam(b)
                elif n.endswith(('.json','.txt')):b=_pat.sub(lambda x:_map[x.group(1)],b.decode()).encode()
                f=_tmp/new;f.parent.mkdir(parents=True,exist_ok=True);f.write_bytes(b);override[new]=f;_done+=1
                if n in override:del override[n]
                if n in z.namelist():drops.append(n)
            elif n.endswith(('.json','.txt')):
                t=(src.read_bytes() if isinstance(src,Path) else src) if src is not None else z.read(n)
                if _rb.search(t):override[n]=_pat.sub(lambda x:_map[x.group(1)],t.decode()).encode()
        drops=sorted(set(drops))
        # Guard: no old name is left in a file name or inside a model or .json file, and every file models.json names is in the package.
        _final={n for n in (set(z.namelist())|set(override))-set(drops) if n.startswith('UserData/FAModels/')}
        assert not [n for n in _final if _pat.match(n.rsplit('/',1)[1])],'an old model name is still a file name'
        for n in _final:
            if n.endswith(('.fam','.json','.txt')):
                v=override.get(n);v=(v.read_bytes() if isinstance(v,Path) else v) if v is not None else z.read(n)
                assert not _rb.search(v),('an old model name is still inside',n)
        # 0.9.9-rc.1 (1 Dec 2026): the unit-animation step below puts the originals it moved out of the pack back from the deck store, so a model
        # it restores counts as present here (first release model build after the add-on: m_ztz96b_green_lo.fam).
        if 'UserData/FAModels/unit-animations.json' in z.namelist():
            _final|={'UserData/FAModels/'+f for f in json.loads(z.read('UserData/FAModels/unit-animations.json')).get('moved',{})}
        _mj=override.get('UserData/FAModels/models.json') or z.read('UserData/FAModels/models.json')
        _mj=json.loads(_mj.read_bytes() if isinstance(_mj,Path) else _mj)
        for _e in _mj.values():
            for _x in [_e,*_e.get('variants',[])]:
                for f in [_x.get('file'),_x.get('battle'),*_x.get('lods',[])]:assert not f or 'UserData/FAModels/'+f in _final,('models.json names a missing file',f)
        # FAModels rejects the whole infantry weapon list if one rule names a missing file (25 Nov 2026: w_qbb95), so check both lists too.
        for _jn,_keys in (('infantry-weapons.json',('file','battle')),('infantry-bodies.json',('file',))):
            _j=override.get('UserData/FAModels/'+_jn) or (z.read('UserData/FAModels/'+_jn) if 'UserData/FAModels/'+_jn in z.namelist() else b'[]')
            for _r in json.loads(_j.read_bytes() if isinstance(_j,Path) else _j):
                for f in [*(_r.get(k) for k in _keys),*_r.get('lods',[])]:assert not f or 'UserData/FAModels/'+f in _final,(_jn+' names a missing file',f)
        print(f'Renamed {_done} model files of {len(_map)} models (model-renames.txt).',flush=True)
    # focolate's unit animations (Osama 30 Nov 2026 00:4x, thread 1576879892048511068: "please apply this animation pack to the chinese
    # units in our dev build"): every model build undoes the add-on of the base Assets, then a dev/test build applies it again from
    # tools/unit-animations (rigged copies <model>_faa_<family>.fam, models.json names, FAUnitAnimationPivots.dll). A release/RC removes it.
    _done=os.environ.get('BA_ANIMATIONS_DONE')=='1'
    if MODEL_BUILD:
        sys.path.insert(0,str(ROOT/'tools/unit-animations'));import anim_hook
        # 1.0.1b: its loose models are the finished files of the public Models & music, which went through this step in 1.0.0-rc.2; the kit wants the whole stage and would rig them again
        print('Unit animations:','as in the files that came in' if _done else json.dumps(anim_hook.apply(override,z,drops,roc_hook.dev_version(V) or anim_hook.IN_RELEASES,out),ensure_ascii=False),flush=True)
    # Native models (Lateralus 11 Dec 2026, thread Lateralus Models: "pass" on the FANative hook, then "B": every dev build is native).
    # Releases and RCs too since 0.9.13 (Lateralus 12 Dec 15:2x), from the release set (no ROC/TEST units; native_hook.newest_set(release=True)).
    if True:
        sys.path.insert(0,str(ROOT/'tools/native-models'));import native_hook;_rel=not roc_hook.dev_version(V)
        if MODEL_BUILD:print('Native models (Models & music):',json.dumps(native_hook.model_step(override,z,_rel),ensure_ascii=False),flush=True)
        # 20 Dec 2026 (Lateralus, #roc: "I'm setting a hard limit of 4x vanilla budget for arsenal, cut them all down to that"): every Arsenal
        # model that ships as FAModels files (the units of famodels-frozen.json) must be within tools/native-models/arsenal-budget.json.
        # Native Arsenal bundles are built on Vengeance from files cut the same way (arsenal_budget.py fit --scope all).
        if MODEL_BUILD:
            import arsenal_budget
            _fz=set(json.loads((ROOT/'tools/native-models/famodels-frozen.json').read_text())['units'])
            _am={k:v for k,v in json.loads(native_hook._bytes(override,z,native_hook.MODELS)).items() if k in _fz}
            _ur={int(u['Id']):dict(u) for u in json.load(open(os.path.join(VANILLA_DIR,'Units.json')))}
            for _k,_o in json.loads(native_hook._bytes(override,z,native_hook.UNITS)).items():
                if isinstance(_o,dict):_ur.setdefault(int(_k),{}).update(_o)
            _zn=set(z.namelist())
            def _ard(n):
                n='UserData/FAModels/'+n;v=override.get(n)
                if v is not None:return v.read_bytes() if isinstance(v,Path) else v
                return z.read(n) if n in _zn and n not in drops else None
            def _asz(n):   # the first 28 bytes of a .fat: size, format and mip levels give its size in memory (a crunched file is smaller on disk)
                n='UserData/FAModels/'+n;v=override.get(n)
                if v is not None:return open(v,'rb').read(28) if isinstance(v,Path) else v[:28]
                if n not in _zn or n in drops:return None
                with z.open(n) as _f:return _f.read(28)
            _ap=arsenal_budget.gate(_am,_ard,_asz,{u['Name']:u.get('Role') for u in _ur.values() if u.get('Name')})
            print('Arsenal texture limit:',len(_am),'FAModels units checked,',len(_ap),'problem(s)',flush=True)
            if _ap:
                for _p in _ap:print('  ARSENAL LIMIT',_p,flush=True)
                raise SystemExit('Arsenal texture limit failed (tools/native-models/arsenal-budget.json, Lateralus 20 Dec 2026): cut the models above with arsenal_budget.py fit')
            # Lateralus 20 Dec 2026 16:0x (#roc): "all skins should follow the new standards". A paint scheme sheet (<sheet>@<Scheme>.fat) may not be
            # larger than its default sheet, and is crunched when the default sheet is (native units too: FAModels loads their scheme sheets).
            _sn={n[18:] for n in (_zn|set(override)) if n.startswith('UserData/FAModels/') and n not in drops and '/' not in n[18:] and override.get(n,1) is not None}
            _sp=arsenal_budget.scheme_gate(_sn,_asz)
            print('Paint scheme sheets:',sum(1 for n in _sn if '@' in n and n.endswith('.fat')),'checked,',len(_sp),'problem(s)',flush=True)
            if _sp:
                for _p in _sp[:40]:print('  SCHEME SHEET',_p,flush=True)
                raise SystemExit('Paint scheme sheets over their default sheet (Lateralus 20 Dec 2026): size and crunch them like the default sheet')
        # 12 Dec: native files of the base Models & music that this build's set doesn't have (e.g. an RC built on a dev build: the dev set's
        # ROC/TEST bundles) are dropped, so Models & music holds exactly one set.
        if MODEL_BUILD:
            _ns=[n for n in z.namelist() if n.startswith(NATIVE) and not n.endswith('/') and n not in override and (_rel or n!=NATIVE+'measure.txt')]   # measure.txt: data_step writes it in a dev build
            if _ns:drops=sorted(set(drops)|set(_ns));print('Native files of the base not in this set, dropped:',len(_ns),_ns[:6],flush=True)
        with (contextlib.nullcontext(z) if MODEL_BUILD else zipfile.ZipFile(PREV_ASSETS)) as _na:
            print('Native models (data):',json.dumps(native_hook.data_step(override,z,_na,_rel),ensure_ascii=False),flush=True)
            # a gameplay build writes no model file: what the native step writes anew is left out when the paired Models & music has the very same (measure.txt of a dev build)
            if GAMEPLAY_ONLY:
                for _k in [k for k in override if k.startswith(NATIVE) and k in _na.namelist() and _na.read(k)==override[k]]:del override[_k]
            # Osama 31 Dec 2026, 19:38: a scenario to look at the aircraft models in flight, dev builds only (maps/scenarios/test_aircraft.py); made from the tables of this build. It runs after the native step, which writes the model names the map looks for (1 Jan 2027: before it, a build that did not start from a native table found 7 of 59).
            if roc_hook.dev_version(V):
                sys.path.append(str(ROOT/'maps/scenarios'));import test_aircraft,test_turrets,test_smoke,test_squads,test_weapons,unit_labels
                _tab=unit_labels.tables(lambda n:override[n] if n in override else z.read(n) if n in z.namelist() else None,VANILLA_DIR);_air={**test_aircraft.files(_tab,V),**test_turrets.files(_tab,V),**test_smoke.files(_tab,V),**test_squads.files(_tab,V),**test_weapons.files(_tab,V)}   # test_turrets.py: Osama 31 Dec 2026, 20:33
                for k,b in _air.items():
                    if k not in z.namelist() or z.read(k)!=b:override[k]=b
            if TRANSPORT_BATCH and not _done:   # 1.0.1b: the public bundles are past this step and past the packing after it
                import transport_batch
                _cache = Path('/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/transport-0914d8')
                _transport = transport_batch.package_delta(_na, override, drops, _cache)
                override.update(_transport)
                print('Native battle transport updates:', sorted(_transport), flush=True)
            # 18 Dec 2026 (Lateralus: "DO IT FOR ALL THE CHINESE MODELS ... close the rest of the performance gap"): packed battle bundles for
            # every native Chinese model (tools/native-models/native_pack.py; pins in pack_inputs.json, files in build-inputs/pack-1218).
            if MODEL_BUILD and Path(ROOT/'tools/native-models/pack_inputs.json').exists():
                import native_pack
                _packed = native_pack.package_delta(_na, override, drops, Path('/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/pack-1218'), _rel)
                override.update(_packed)
                print('Native packed bundles:', len([k for k in _packed if k.endswith('.bundle')]), flush=True)
            # 19 Dec 2026 (Lateralus: "we need a system that prevents anyone working on models or new units from re-introducing these
            # performance problems"): every native battle model in this build must meet tools/native-models/perf_budget.json.
            if MODEL_BUILD:
                import perf_gate
                _nf = {n: (lambda n=n: (override[n].read_bytes() if isinstance(override[n], Path) else override[n]) if n in override else _na.read(n))
                       for n in set(_na.namelist()) | set(override) if n.startswith(NATIVE) and n.endswith('.bundle') and n not in drops}
                _problems, _report = perf_gate.gate(_nf, _rel, json.loads(native_hook._bytes(override, z, native_hook.UNITS)))
                print('Model performance gate:', len(_report), 'battle models checked,', len(_problems), 'problem(s)', flush=True)
                print('  without a triangle or texture limit (no unit row, or no vanilla median for the Role):', [n.rsplit('/', 1)[-1] for n, m in _report.items() if m.get('no_limit')], flush=True)
                if _problems:
                    for _p in _problems: print('  PERF GATE', _p, flush=True)
                    raise SystemExit('Model performance gate failed: fix the models above or add an exemption approved by Osama or Lateralus '
                                     'to tools/native-models/perf_budget.json (see docs/models/performance-budget.md)')
                # A repair that was lost on the way (Osama 1 Jan 2027: "also the skyranger is still showing orange stubs?"; Virgil V1003).
                import repaired_sheets
                _bad, _seen = repaired_sheets.package(lambda n: _nf[n](), list(_nf))
                print('Repaired sheets:', _seen, flush=True)
                if _bad:
                    for _p in _bad: print('  REPAIR LOST', _p, flush=True)
                    raise SystemExit('A fault that was repaired is back in a sheet above: put the repaired file into the inputs of the native set and build the set again (tools/native-models/repaired-sheets.json)')
                # 31 Dec 2026 (Osama: "this is a standing rule that all battle models have their gears and bays up"): every plane and drone in this build.
                import gear_gate, unit_labels
                _gn = set(z.namelist()) | set(override)
                _gt = unit_labels.tables(lambda n: native_hook._bytes(override, z, n) if n in _gn else None, VANILLA_DIR)
                _problems, _count = gear_gate.gate(_nf, _rel, _gt['Units'], gear_gate.carded(_gt, unit_status))
                print('Gear and bays gate:', _count, 'aircraft battle models checked,', len(_problems), 'problem(s)', flush=True)
                if _problems:
                    for _p in _problems: print('  GEAR GATE', _p, flush=True)
                    raise SystemExit('An aircraft above flies with wheels, a leg or an open bay, or was never looked at from below: close it (docs/models/gear-and-bays.md) and enter its file in tools/native-models/gear-clean.json')
    assert all(n.startswith(('UserData/FAModels/','UserData/FAMusic/Voice/',NATIVE,*((anim_hook.DLL,anim_hook.FIX_DLL) if MODEL_BUILD else ()))) and n in z.namelist() and n not in override for n in drops),('--drop-assets: FAModels or FAMusic voice files of the base package only',[n for n in drops if n not in z.namelist() or n in override][:20])
    if a.famodels or a.asset or drops:
        fa=json.loads(z.read('UserData/FAAssets/manifest.json'))
        for k in override:
            if k.startswith(ASSET) and not k.startswith(NATIVE) and k!='UserData/FAAssets/manifest.json':fa['files'][k]=H(override[k])
        for n in drops:fa['files'].pop(n,None)
        override['UserData/FAAssets/manifest.json']=enc(fa)
    import private_traces   # no path of our work folder in what players get (Virgil V1016)
    _np=private_traces.no_paths(sorted(set(z.namelist())|set(override)),lambda n:(override[n].read_bytes() if isinstance(override[n],Path) else override[n]) if n in override else z.read(n));override.update(_np);print('Paths of our work folder taken out of:',[n.rsplit('/',1)[-1] for n in _np],flush=True)
    core['version']=V
    for n,b in override.items():
        if not n.startswith(NATIVE) and (n in core['sha256'] or n.startswith('UserData/FreedomArrow/')):core['sha256'][n]=H(b)
    # Drop retired maps before the manifest is written: 0.8.0-dev.98-lat.1 pinned the deleted 0.1 map files, so the
    # runtime's payload check failed ("verification failed") on every install.
    for n in retired_scenarios+drops:core['sha256'].pop(n,None);whole['sha256'].pop(n,None)
    override['UserData/FreedomArrow/payload-manifest.json']=enc(core)
    whole.update(build=a.build,label='Freedom Arrow '+V)
    for n,b in override.items():
        if n not in ['mod.json','README.md','preview.png'] and not n.startswith(NATIVE):whole['sha256'][n]=H(b)
    whole['core_paths']=sorted(set(whole['core_paths'])|{n for n in override if n.startswith('UserData/FreedomArrow/') and not n.startswith(NATIVE)})
    # The runtime refuses the payload unless this set is exactly 257 files plus 0 or 58 battle copies (Runtime.cs;
    # 0.9.0-dev.13 first failed in game with 315). Keep this in step with that check.
    inf=[n for n in whole['sha256'] if n in ('Mods/FAModels.dll','UserData/FAModels/infantry-bodies.json') or n.startswith('UserData/FAModels/pla2_')]
    bc=sum(n.endswith(('_b.fat','_b_n.fat')) for n in inf)
    # 0.9.5-dev.30: or 266 + 0 or 60 with the recon frog-shirt body (Osama 22 Nov "Pla recon snipers use this model").
    # 0.9.7: or 287 + 0 or 66 with the SF NVG gear atlas too (woodland + desert, 3 LODs x diffuse + normal, 2 battle copies each).
    # 0.9.7: or 290 + 0 or 66 with the no-NVG goggles-up desert body for the Medium CAB (3 meshes, existing textures; Osama 25 Nov).
    # 0.9.7: or 275 + 0 or 62 with the Fictional 1 airborne body (Osama 25 Nov "Fictional 1 soldier body no?", "please apply this model to all the PLAAF").
    assert (len(inf)-bc,bc) in ((257,0),(257,58),(266,0),(266,60),(275,0),(275,62),(287,0),(287,66),(290,0),(290,66)),f'infantry files {len(inf)} with {bc} battle copies; the runtime expects 257 + 0 or 58, 266 + 0 or 60, 275 + 0 or 62, 287 + 0 or 66, or 290 + 0 or 66'
    override['UserData/FreedomArrow/pla-package-manifest.json']=enc(whole)
    if MODEL_BUILD:import model_changes;model_changes.gate(override,z,set(drops),V)   # every changed model is named with its order (Osama 30 Dec 2026, after 1.0.1-dev.3)
    data_over={n:b for n,b in override.items() if not n.startswith(ASSET)}
    data_gone=[n for n in [*retired_scenarios,*drops] if not n.startswith(ASSET) and n in z.namelist()]
    subprocess.run(['cp','--reflink=auto',str(base.resolve()),str(gameplay.resolve())],check=True)
    if data_gone:
        with tempfile.NamedTemporaryFile('w',delete=False) as dl:dl.write('\n'.join(data_gone)+'\n')
        subprocess.run(f'{a.zip} -q -nw -d {gameplay.resolve()} -@ < {dl.name}',shell=True,check=True)   # -nw: map names contain [ ], which zip reads as wildcards
    with tempfile.TemporaryDirectory() as tmp:
        stage=Path(tmp)
        for n,b in data_over.items():
            f=stage/n;f.parent.mkdir(parents=True,exist_ok=True)
            if isinstance(b,Path):os.link(b,f) if os.stat(b).st_dev==os.stat(stage).st_dev else f.write_bytes(b.read_bytes())
            else:f.write_bytes(b)
        subprocess.run([a.zip,'-q','-nw',str(gameplay.resolve()),*sorted(data_over)],cwd=stage,check=True)
override_assets={n for n in override if n.startswith(ASSET)}
asset_gone=sorted({n for n in [*retired_scenarios,*drops] if n.startswith(ASSET)})
if GAMEPLAY_ONLY:assert not override_assets and not asset_gone,('a gameplay build changes no model or music file',sorted(override_assets)[:9],asset_gone[:9])
if TRANSPORT_BATCH and not MODEL_BUILD:
    assert override_assets == set(_transport) and not asset_gone, 'unexpected asset change in transport batch'
# Lateralus 13 Nov 2026: dev.18-20 changed FAModels.dll and ZSL-92 textures in the complete package only, but the receipt
# kept saying assets 0.2.0, so "gameplay + assets 0.2.0" failed the runtime's hash check. The new assets package is checked below.
vt=lambda v:tuple(int(x) for x in re.match(r'\d+(?:\.\d+)*',v).group(0).split('.'))   # ROC branch: tolerate a -rocN suffix
import zlib
MAN=make_assets.MAN
_ob=lambda n:(lambda b:b.read_bytes() if isinstance(b,Path) else b)(override[n])
with zipfile.ZipFile(PREV_ASSETS) as a0:
    AV=json.loads(a0.read('mod.json'))['version'];an={i.filename:i for i in a0.infolist()}
    # A model build passes the whole model stage (--asset for every staged file); only files that differ go into the new Models & music.
    asset_changed={}
    for n in sorted(override_assets-{MAN}):
        b=_ob(n)
        if n not in an or an[n].file_size!=len(b) or an[n].CRC!=zlib.crc32(b):asset_changed[n]=override[n]
    asset_gone=[n for n in asset_gone if n in an and n not in asset_changed]
    man=json.loads(_ob(MAN) if MAN in override else a0.read(MAN));man_changed=man['files']!=json.loads(a0.read(MAN))['files']
assert vt(AV)>=vt(prev['assets_version']),f'--assets {AV} is older than {prev["assets_version"]} of {a.prev}'
made=None;assets=PREV_ASSETS
if asset_changed or asset_gone or man_changed:
    # Lateralus 22 Nov 2026: "two different models files should never have the same version number". 0.9.5-dev.10 to dev.34 were built with
    # --prev 0.9.4 and their receipts stayed in their own out/local-* folders, so out/0.8 alone always gave 0.2.51 + 1 and eleven different
    # files were all named 0.2.52. The next number counts every build in the one record, out/receipts (repo cleanup step 1).
    known=[json.loads(f.read_text()).get('assets_version','0.0.0') for f in RCPT.glob('FreedomArrow-[0-9]*.json')]
    x=max([AV,*known],key=vt).split('.');NV='.'.join(x[:-1]+[str(int(x[-1])+1)])
    if re.search(r'-roc\d+$',V):NV=AV.split('-')[0]+'-'+V.rsplit('-',1)[1]   # ROC branch: a ROC test build's models never take a live number (0.2.104-roc4)
    print(f'Model files differ from assets {AV} ({len(asset_changed)} changed or new, {len(asset_gone)} removed: {sorted(asset_changed)[:5]}). Making assets {NV}.',flush=True)
    assets=out/f'FreedomArrow-Assets-{NV}.bamod';made=make_assets.build(PREV_ASSETS,asset_changed,asset_gone,man,NV,V,assets,a.zip);AV=NV
paired=assets
# Checks below read the data and the models together: GAMEPLAY+ASSETS (pkgview.py).
view=f'{gameplay.resolve()}+{assets.resolve()}'
with zipfile.ZipFile(gameplay) as gz,zipfile.ZipFile(base) as bz,zipfile.ZipFile(assets) as az:
    pinned=lambda n:az if n.startswith(ASSET) else gz
    names=gz.namelist()+[n for n in az.namelist() if n.startswith(ASSET)];asset_names=[n for n in az.namelist() if n.startswith(ASSET)]
    assert not [n for n in gz.namelist() if n.startswith(ASSET)],'model/music files in the gameplay package'
    # UserData/FAAssets/manifest.json: the assets package carries its own copy (its version line differs).
    for n,pin in whole['sha256'].items():assert n==MAN or sha(pinned(n).read(n))==pin,n
    for n,pin in json.loads(gz.read('UserData/FreedomArrow/payload-manifest.json'))['sha256'].items():assert sha(pinned(n).read(n))==pin,('core pin',n)
    _data_over={n for n in override if not n.startswith(ASSET)}
    assert set(gz.namelist())==(set(bz.namelist())-set(retired_scenarios)-set(drops))|_data_over,'gameplay package = previous gameplay - retired + changed'
    for n in gz.namelist():assert n in _data_over or gz.getinfo(n).CRC==bz.getinfo(n).CRC,n
    for n in override_assets:assert n==MAN or az.getinfo(n).CRC==zlib.crc32(_ob(n)),('model file not in Models & music',n)
    assert not [n for n in drops if n in gz.namelist() or n in az.namelist()],'a dropped file is still in a package'
    assert json.loads(gz.read('mod.json'))['version']==V
    if _vkey(V)>=_vkey('0.9.1-dev.2'):assert not set(RENAMED_DLLS)&set(names) and set(RENAMED_DLLS.values())<=set(gz.namelist()),'old DLL names left or FA names missing'
# The gameplay description names the assets version it needs (Mod Manager shows it). Keep it true.
m=json.loads(override['mod.json']);need=f'Needs Freedom Arrow — Models and Music {AV}.'
d=re.sub(r'Needs Freedom Arrow — Models and Music [0-9.]+\.',need,m['description']);d=d if need in d else d+' '+need
if d!=m['description']:
    m['description']=d;(REL/'mod.json').write_bytes(enc(m))
    with tempfile.TemporaryDirectory() as tmp:
        (Path(tmp)/'mod.json').write_bytes(enc(m))
        subprocess.run([a.zip,'-q','-nw',str(gameplay.resolve()),'mod.json'],cwd=tmp,check=True)
with zipfile.ZipFile(gameplay) as c:assert c.read('mod.json')==enc(m),gameplay.name
import private_traces
if _pt:=private_traces.traces(gameplay):raise SystemExit(f'STOP: traces of this PC in the package: {_pt[:8]}')   # Osama 1 Jan 2027; private_traces.py
_home,_other=private_traces.numbers(gameplay)
if _home:raise SystemExit(f'STOP: numbers of a home network in the package: {list(_home.items())[:8]}')
print('Private traces: none; other numbers of four parts:',{k:sorted(v)[:2] for k,v in sorted(_other.items())})
receipt={'version':V,'build':a.build,'previous':a.prev,'assets_version':AV,
 'assets':{'file':assets.name,'path':str(assets.resolve()),'sha256':digest(assets),'size':assets.stat().st_size,'files':len(zipfile.ZipFile(assets).namelist()),'new_in_this_build':made is not None},
 'assets_compatible':True,
 'complete':None,
 'gameplay':{'file':gameplay.name,'sha256':digest(gameplay),'size':gameplay.stat().st_size,'files':len(set(names)-set(asset_names))},
 'changed_paths':sorted(override),'native_verified':False}
(RCPT/f'FreedomArrow-{V}.json').write_bytes(enc(receipt));(ROOT/f'tools/pla-specs/{V}-package-checks.json').write_bytes(enc(receipt))
print(json.dumps({k:v for k,v in receipt.items() if k!='changed_paths'},indent=2))
# Lateralus 28 Nov 2026: ROC never ships in a public release (no '-' in the version). Refuse a release package with any row in the ROC ID
# blocks (mod/id-reservations.json) or any ROC model file or models.json entry.
if not roc_hook.dev_version(V):
    if not roc_hook.loads(V):
        _bad=roc_hook.release_has_roc(gameplay,assets);assert not _bad,('public release contains ROC',_bad[:10])
        print('ROC release check: no ROC rows or models')
    # Test units (release_content_1128): no card and no Arsenal model entry in a release or RC.
    from release_content_1128 import is_dev_only as _dev_only
    with zipfile.ZipFile(assets) as _az:
        _bad=[k for k in json.loads(_az.read('UserData/FAModels/models.json')) if _dev_only(k)] if 'UserData/FAModels/models.json' in _az.namelist() else []
    assert not _bad,('release/RC contains test unit models',_bad[:10])
    print('Test unit release check: no test models')
# Towing is the pair DLL + rules file: both in the package, or neither (Osama 29 Dec 2026: in every build).
with zipfile.ZipFile(gameplay) as _gz:_tn=[n for n in _gz.namelist() if n in ('Mods/FATow.dll','UserData/FreedomArrow/Tow/fa/_tow.json')]
assert len(_tn)==(2 if TOW else 0),('Tow',TOW,_tn);print('Tow check:',', '.join(_tn) or 'out')
# check_model_carry.py (work/pla-audit-20261112, outside git) retired 3 Dec 2026 (Lateralus "go"): it compared every file with the 0.8.0-dev.105
# package and was skipped silently when missing; dev builds now build on the previous package, so the dev.35-38 fixes ride along.
# dev.93 (Osama 13 Nov 22:58): no armory-vs-multiplayer equipment fault that vanilla does not have (lost default abilities,
# unlinked option abilities, child turrets without parents, weapons without ammo, option ids above 32767).
subprocess.run([sys.executable,str(Path(__file__).parent/'audit_mp_equipment.py'),str(gameplay),VANILLA_DIR],check=True)
# 0.9.0-dev.3 (12the12 bug report, Osama 14 Nov 14:58): a loadout swap row costs base + option, or the Arsenal overview and editor disagree.
# 0.9.0-dev.4 (Osama 14 Nov 16:28): every battle model at most 60,000 triangles.
subprocess.run([sys.executable,str(Path(__file__).parent/'check_battle_tris.py'),view],check=True)
# 0.9.0-dev.7: a mount may not carry more weapons than its body slot holds in vanilla (QN-506 stall, J-20 freeze).
subprocess.run([sys.executable,str(Path(__file__).parent/'check_slot_weapons.py'),str(gameplay),str(a.vanilla) if getattr(a,'vanilla',None) else VANILLA_DIR],check=True)
# 0.9.0-dev.5 (Osama's PC 14 Nov 18:56 PST: dev.4 refused its constants, "Field type mismatch OriginalName"): the runtime's field-type
# rule runs at build time, so a package the game would refuse can't be built.
subprocess.run([sys.executable,str(Path(__file__).parent/'check_field_types.py'),str(gameplay),VANILLA_DIR],check=True,env={**os.environ,'PYTHONPATH':str(ROOT)+os.pathsep+os.environ.get('PYTHONPATH','')})
subprocess.run([sys.executable,str(Path(__file__).parent/'audit_swap_prices.py'),str(gameplay),VANILLA_DIR],check=True)
subprocess.run([sys.executable,str(Path(__file__).parent/'check_mount_weapons.py'),str(gameplay),VANILLA_DIR],check=True)
# Virgil 25 Dec 2026: no loadout option of any country has another number than in the build before (saved decks store the numbers). BA_OPTIONS_MOVED=<reason> lets it pass.
subprocess.run([sys.executable,str(Path(__file__).parent/'option_ids.py'),str(base),str(gameplay),VANILLA_DIR],check=True)
# 0.9.2-dev.1 (Osama 19 Nov 2026, QQ bug FA-003): every infantry squad has 5 HP per soldier, like vanilla.
subprocess.run([sys.executable,str(Path(__file__).parent/'check_squad_hp.py'),str(gameplay),VANILLA_DIR],check=True)
# 0.9.2-dev.2 (Osama 19 Nov 2026): China airborne/marine/engineer/SF cards keep at least their vanilla counterparts' armour.
subprocess.run([sys.executable,str(Path(__file__).parent/'check_infantry_armor.py'),str(gameplay),VANILLA_DIR],check=True)
# Lateralus 16 Nov 2026: the dev.13 SPAAG/SAM data never reached a package; fail if queued changes are missing (lateralus/queued_checks.py).
subprocess.run([sys.executable,str(Path(__file__).parent/'lateralus/queued_checks.py'),view,V,VANILLA_DIR],check=True)
# Lateralus 2 Dec 2026 ("you should be automatically cleaning up old builds", "auto"): after a build that passed every check, the deck keeps
# the 10 newest dev / RC builds, the live build, the release before it and pinned packages, and deletes older .bamod files in out/local-*
# (receipts stay). Rule and ledger: replicas/codex/bin/ba-build-retention. BA_RETENTION=off skips it; a failure never fails the build.
_ret=Path('/home/sam/tars/work/ba-dev/replicas/codex/bin/ba-build-retention')
if os.environ.get('BA_RETENTION','on')!='off' and _ret.exists():subprocess.run([sys.executable,str(_ret),'--apply'],check=False)
