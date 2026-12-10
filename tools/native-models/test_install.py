"""Install or remove a native model test set on a local Freedom Arrow game (test only, not for releases).
usage: python test_install.py GAME_DIR            install the set in this kit folder
       python test_install.py GAME_DIR --revert   put the backed-up files back and remove the set
The kit folder holds: Native/<SET>/ (catalog, bundles, addresses.txt), Mods/FANative.dll and native-units.json.
Close the game first. The first install backs up every file it changes to UserData/FreedomArrow/Native/_backup-<SET>."""
import hashlib, json, os, shutil, sys

kit = os.path.dirname(os.path.abspath(__file__))
game = sys.argv[1]
cfg = json.load(open(os.path.join(kit, 'native-units.json')))
SET = cfg['set']
U = os.path.join(game, 'UserData')
native = os.path.join(U, 'FreedomArrow', 'Native')
backup = os.path.join(native, '_backup-' + SET)
CHANGED = ['UserData/FreedomArrow/constants/units.json', 'UserData/FreedomArrow/constants/turrets.json',
           'UserData/FAModels/models.json', 'UserData/FreedomArrow/skin-donors.json']
MANIFESTS = ['UserData/FreedomArrow/payload-manifest.json', 'UserData/FreedomArrow/pla-package-manifest.json']


def p(rel): return os.path.join(game, *rel.split('/'))


def load(rel): return json.load(open(p(rel), encoding='utf-8'))


def save(rel, d): json.dump(d, open(p(rel), 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))


if '--revert' in sys.argv:
    if not os.path.isdir(backup): sys.exit('no backup at ' + backup)
    for rel in CHANGED + MANIFESTS:
        b = os.path.join(backup, rel.replace('/', '__'))
        if os.path.exists(b): shutil.copy2(b, p(rel))
    shutil.rmtree(os.path.join(native, SET), ignore_errors=True)
    if not [d for d in os.listdir(native) if not d.startswith('_backup-')] and os.path.exists(p('Mods/FANative.dll')):
        os.remove(p('Mods/FANative.dll'))
    print('reverted', SET, '(backup kept at', backup + ')')
    sys.exit()

os.makedirs(backup, exist_ok=True)
for rel in CHANGED + MANIFESTS:
    b = os.path.join(backup, rel.replace('/', '__'))
    if os.path.exists(p(rel)) and not os.path.exists(b): shutil.copy2(p(rel), b)
# Always start from the backup so a second install does not stack on the first.
for rel in CHANGED + MANIFESTS:
    b = os.path.join(backup, rel.replace('/', '__'))
    if os.path.exists(b): shutil.copy2(b, p(rel))

units, turrets, models = load(CHANGED[0]), load(CHANGED[1]), load(CHANGED[2])
donors = load(CHANGED[3]) if os.path.exists(p(CHANGED[3])) else None
for u in cfg['units']:
    row = units.get(str(u['unit']))
    if row is None: sys.exit('unit %s not in this game build' % u['unit'])
    print('unit', u['unit'], u['name'], row.get('ModelFileName'), '->', u['address'])
    row['ModelFileName'] = u['address']
    models.pop(u['name'], None)
    if donors: donors.get('units', {}).pop(str(u['unit']), None)
    for t in u.get('turrets', []):
        turrets[str(t['id'])]['ModelFileName'] = t['address']
save(CHANGED[0], units); save(CHANGED[1], turrets); save(CHANGED[2], models)
if donors: save(CHANGED[3], donors)

# The runtime refuses a payload whose files no longer match its manifests: re-pin the changed files (local test install only).
digest = lambda rel: hashlib.sha256(open(p(rel), 'rb').read()).hexdigest()
for m in MANIFESTS:
    if not os.path.exists(p(m)): continue
    d = load(m); n = 0
    def walk(o):
        global n
        if isinstance(o, dict):
            for k, v in list(o.items()):
                kk = k.replace('\\', '/')
                if kk in CHANGED and isinstance(v, str) and len(v) == 64: o[k] = digest(kk); n += 1
                else: walk(v)
        elif isinstance(o, list):
            for v in o: walk(v)
    walk(d); save(m, d); print(os.path.basename(m), 're-pinned', n)

dst = os.path.join(native, SET)
shutil.rmtree(dst, ignore_errors=True); shutil.copytree(os.path.join(kit, 'Native', SET), dst)
shutil.copy2(os.path.join(kit, 'Mods', 'FANative.dll'), p('Mods/FANative.dll'))
print('installed', SET, len(cfg['units']), 'unit(s); revert: python test_install.py "%s" --revert' % game)
