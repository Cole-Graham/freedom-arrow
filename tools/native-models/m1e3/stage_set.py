"""M1E3 Abrams in the SEP v3's paint (Osama 28 Dec 2026): model stage + native set 0.2.189 + packed copy + pin + effects unchanged.
Order: PC build done and pulled (pull/), then this. Old M1E3 stage files go to m1e3v2/old-stage."""
import fcntl, json, os, shutil, sys, hashlib, zlib, subprocess
from pathlib import Path
W = Path('/home/sam/tars/work/ba-dev/replicas/codex/work'); X = W/'new-assets-1221/m1e3v2'; H = W/'model-rework-096'; S = H/'stage/UserData/FAModels'; SRC = X/'stage/UserData/FAModels'; P = X/'pull'; NS = W/'build-inputs/native-sets'
R = Path(sys.argv[1])   # repo worktree
sha = lambda b: hashlib.sha256(b if isinstance(b, bytes) else b.read_bytes()).hexdigest()
lock = open(W/'.model-stage.lock', 'a')
try: fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
except BlockingIOError: sys.exit('model stage is locked: nothing changed')
assert sorted(p.name for p in NS.iterdir() if p.name[0].isdigit())[-1] == '0.2.188' and not (NS/'0.2.189').exists(), 'another set was made meanwhile'
files = sorted(f.name for f in SRC.iterdir() if f.name.startswith('m_m1e3_')); assert len(files) == 26, len(files)
for l in (X/'SHA256SUMS').read_text().splitlines(): h, f = l.split(); assert sha(SRC/f) == h, f
ent = json.load(open(SRC/'models.json'))['M1E3 Abrams']; mj = json.load(open(S/'models.json')); assert mj['M1E3 Abrams'] == ent
users = [k for k, v in mj.items() if k != 'M1E3 Abrams' and 'm_m1e3_' in json.dumps(v)]; assert not users
# 1. model stage
old = sorted(f.name for f in S.iterdir() if f.name.startswith('m_m1e3_')); (X/'old-stage').mkdir(exist_ok=True)
for f in old:
    if not (X/'old-stage'/f).exists(): shutil.copy2(S/f, X/'old-stage'/f)
    os.unlink(S/f)
for f in files: shutil.copy(SRC/f, S/f)
gone = set(old) - set(files); print('stage: files', len(old), '->', len(files), 'gone', len(gone))
for name in ('asset-args.txt', 'asset-args-full.txt'):
    p = H/name; lines = p.read_text().splitlines(keepends=True); b = H/(name + '.pre-m1e3v2')
    if not b.exists(): shutil.copy(p, b)
    keep = [l for l in lines if not (l.startswith('--asset UserData/FAModels/m_m1e3_') and l.split('=')[0].split('/')[-1] in gone)]; have = {l.split('=')[0].split('/')[-1] for l in keep if l.startswith('--asset ')}
    missing = [f for f in files if f not in have]; assert not missing, missing; p.write_text(''.join(keep)); print(name, len(lines), '->', len(keep))
drops = sorted('UserData/FAModels/' + f for f in gone); (X/'drop-assets.txt').write_text('\n'.join(drops) + '\n'); print('drop list for package.py --drop-assets:', len(drops))
# 2. native set
N = X/'set-0.2.189'; assert not N.exists(); subprocess.run(['cp', '-al', str(NS/'0.2.188'), str(N)], check=True)
def put(path, data):
    if path.exists(): os.remove(path)
    (path.write_bytes if isinstance(data, bytes) else path.write_text)(data)
U = N/'Native/USRU2'; o = dict(reversed(l.split()) for l in (U/'bundles.sha256').read_text().splitlines()); n = dict(reversed(l.split()) for l in (P/'bundles.sha256').read_text().splitlines())
mine = {'fa_usru2_assets_fa_usru2_m1e3abrams.bundle', 'fa_usru2_assets_fa_usru2_m1e3abrams_armory.bundle'}; cat = {'catalog_fa_usru2.bin', 'catalog_fa_usru2.hash'}
assert set(o) == set(n) and {k for k in o if o[k] != n[k]} == mine | cat and (P/'builder.txt').read_bytes() == (U/'builder.txt').read_bytes()
for f in sorted(mine | cat | {'bundles.sha256'}): put(U/f, (P/f).read_bytes())
bad = [l for l in (U/'bundles.sha256').read_text().splitlines() if sha(U/l.split()[1]) != l.split()[0]]; assert not bad, bad
assert (P/'usru2-config.json').read_bytes() == (N/'usru2-config.json').read_bytes(), 'config changed'
stamp = json.loads((N/'stamp.json').read_text()); assert stamp['M1E3 Abrams']['entry'] == ent and json.loads((N/'native-map.json').read_text())['units']['M1E3 Abrams'] == 'FA/USRU2/m1e3abrams'
stamp['M1E3 Abrams'] = {'entry': ent, 'files': {'UserData/FAModels/' + f: zlib.crc32((S/f).read_bytes()) for f in files}}; put(N/'stamp.json', json.dumps(stamp, ensure_ascii=False))
assert (N/'Native/effects.tsv').read_bytes().count(b'FA_USRU2_m1e3abrams\t') > 0
prev = (N/'README.txt').read_text(); put(N/'README.txt', '''0.2.188 set with the M1E3 Abrams rebuilt (Osama 28 Dec 2026 00:10-00:14 PST, Virgil's channel: "can you please use the vanilla Abrams textures? the current textures kinda suck", "there are these streaks on the textures"). The sheets that came with the model were cut into thousands of strips without gaps, which bled into each other in the smaller mip levels. New texture layout (3 sheets in place of 12), painted from the vanilla SEP v3's sheet US_Abrams_1 by box projection, new battle levels (50,481 / 21,712 / 6,964 triangles, 8.0 MiB textures). Only the two m1e3abrams bundles and the USRU2 catalog changed; every other bundle is byte-identical to 0.2.188. Built 28 Dec 2026 00:51 PST on Vengeance by build-sets.sh --config dev USRU2; inputs ~/ba-native/m1e3-1228 (old inputs in its backup folder). Tools and sources: work/new-assets-1221/m1e3v2 (tools/uv.py, bake.py, edge.py, tile.py, compose.py, export.py, stage_set.py).

--- 0.2.188 ---
''' + prev)
# 3. packed copy and pin
sys.path.insert(0, str(R/'tools/native-models')); import native_pack
f = 'fa_usru2_assets_fa_usru2_m1e3abrams.bundle'; b = (U/f).read_bytes(); r = native_pack.transform(b); assert r; out, stats = r; p = W/'build-inputs/pack-1218'/(sha(out) + '.bundle')
if not p.exists(): p.write_bytes(out)
pj = R/'tools/native-models/pack_inputs.json'; pins = json.loads(pj.read_text()); pins['UserData/FreedomArrow/Native/USRU2/' + f] = [sha(b), sha(out)]; pj.write_text(json.dumps(dict(sorted(pins.items())), indent=1) + '\n'); print('packed', len(b), '->', len(out), stats, 'pins', len(pins))
os.rename(N, NS/'0.2.189'); print('native set 0.2.189 in place')
