"""No model changes that nobody asked for (Osama 30 Dec 2026 14:07: "I don't know why you touched the other vehicles", "they were fine"; Virgil V530, V532).
A relief pass over 741 sheets went into 1.0.1-dev.3 as "about 80 vehicles" and broke 184 models. So a model build prints every model whose mesh, sheet or native bundle differs from the base Models & music,
and stops when one is not in model-changes.json: {"<version>": [{"asked": "<link or V number of the order>", "models": ["ajaxv2", "ROC M41D as rocm41d", ...]}]}. Models that come new or leave are printed, not stopped.

  model_changes.py BASE.bamod NEW.bamod [VERSION]    the same list for two finished packages"""
import json, re, sys, zlib, collections
from pathlib import Path
LIST = Path(__file__).with_name('model-changes.json')
FA, NATIVE = 'UserData/FAModels/', 'UserData/FreedomArrow/Native/'


def model(n):
    """the model a file belongs to, None for a file that is not a model's (catalogs, lists)"""
    f = n.rsplit('/', 1)[-1]
    if n.startswith(NATIVE): m = re.match(r'fa_\w+?_assets_fa_(?:usru2|usru|pla2|pla|inf|roc)_(.+?)(?:_armory)?\.bundle$', f); return None if not m else re.sub(r'^shared_m_(.+?)_(?:lo_)?static.*', r'\1', m[1])
    if not n.startswith(FA) or '/' in n[len(FA):] or not f.endswith(('.fat', '.fam', '.fas', '.mat.json')): return None
    f = re.sub(r'\.(fat|fam|fas|mat\.json)$', '', f).split('@')[0]
    return re.sub(r'^m_', '', re.sub(r'(_lo)?_static.*$|(_lo)?_(tex\d+|body|wheel)(_n|_mask)?$|(_lo)?(_n|_mask)$', '', f))


def changes(base, names, crc):
    """{model: {'changed'|'new': [files]}}; base: the zip of the base package, names: files of the new one that may differ, crc(name) -> crc of the new bytes"""
    old = {i.filename: i.CRC for i in base.infolist()}; out = collections.defaultdict(lambda: collections.defaultdict(list)); had = {model(n) for n in old}
    for n in names:
        m = model(n)
        if m and old.get(n) != (c := crc(n)): out[m]['changed' if m in had else 'new'].append(n.rsplit('/', 1)[-1])
    return out


def check(found, version, listed=None):
    listed = json.loads(LIST.read_text()) if listed is None else listed; ok = {m for e in listed.get(version, []) for m in e['models'] if e.get('asked')}
    ch = {m: v['changed'] for m, v in found.items() if v['changed']}; bad = sorted(set(ch) - ok)
    print('Models changed against the base:', len(ch), '| new:', sorted(m for m, v in found.items() if not v['changed']), flush=True)
    for m in sorted(ch): print('  MODEL', '      ' if m in ok else 'NOT ASKED', m, len(ch[m]), 'file(s)', ', '.join(ch[m][:3]), flush=True)
    return bad


def gate(override, z, drops, version):
    def crc(n): v = override[n]; return zlib.crc32(v.read_bytes() if isinstance(v, Path) else v)
    bad = check(changes(z, [n for n in override if n not in drops and override[n] is not None], crc), version)
    if bad: raise SystemExit(f'{len(bad)} model(s) change that nobody asked for: {bad[:40]}\nPut their old files back, or name them with the order in tools/native-models/model-changes.json under "{version}" (Osama 30 Dec 2026)')


if __name__ == '__main__':
    import zipfile
    a, b = (zipfile.ZipFile(p) for p in sys.argv[1:3]); new = {i.filename: i.CRC for i in b.infolist()}; bad = check(changes(a, new, new.get), sys.argv[3] if len(sys.argv) > 3 else ''); print(len(bad), 'not on the list'); sys.exit(bool(bad))
