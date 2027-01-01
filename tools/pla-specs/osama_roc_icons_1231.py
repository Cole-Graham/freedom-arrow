"""Unit icons of Taiwan. Osama 31 Dec 2026, 17:08 (Virgil V724, V734): drawn by TARS from our full models (#891), as the European ones (osama_euro_icons_1231.py, which explains the list). MAKE = an icon of our own, KEEP = the base game's vehicle in Taiwanese paint,
with the base game's icon. Both F-CK-1 share one. Three options that change the outline carry their own. Dev builds only, as all of Taiwan."""
import json
from pathlib import Path
from osama_euro_icons_1231 import whole
LIST = json.loads(Path(__file__).with_suffix('.json').read_text())


def apply(t, g, ok, rec, vanilla):
    U, M, O = t['Units'], t['ModificationsJson'], t['OptionsJson']; by = {u['Name']: i for i, u in U.items() if u}; n = {'cards': 0, 'options': 0}; game = {u['ThumbnailFileName'] for u in json.loads((Path(vanilla) / 'Units.json').read_text())}
    if 'ROC M60A3 TTS' not in by: return n
    for name, card, kind, was, icon in LIST['cards']:
        i = by[name]; ok(U[i]['ThumbnailFileName'] == was and (whole(icon) if kind == 'MAKE' else icon in game), (name, 'showed', U[i]['ThumbnailFileName'], 'the list says', was, 'new', icon)); n['cards'] += 1
        if icon != was: g.put('Units', i, {'ThumbnailFileName': icon})
    for name, slot, option, was, icon in LIST['options']:
        l = [o for o in O.values() if o and o['UIName'] == option and (m := M.get(o['ModificationId'])) and m['UnitId'] == by[name] and m['UIName'] == slot]
        ok(len(l) == 1 and not l[0]['ThumbnailOverride'] and whole(icon), (name, slot, option, 'one option without an icon', [o['ThumbnailOverride'] for o in l])); g.put('OptionsJson', l[0]['Id'], {'ThumbnailOverride': icon}); n['options'] += 1
    rec['osama_roc_icons_1231'] = n
    return n
