"""A new card that is a copy of one of our vehicles or aircraft must have its line in MODEL_OF (tools/native-models/native_hook.py). Our models are given by the unit's name, in the packer, after the tables: a copy without a line stands there with the
base-game body its source was built on. 1.0.1-dev.10, first packing: the K2 PIP as an Abrams, the KF-21EJ as an F-16 (Virgil V848 A, 1 Jan 2027).
Where a row comes from: rec['copied_from'] {new name: source name}, kept by pacific_union_1230.vehicles (Korea, Japan, Singapore) and by watch() for every g.add('Units', row, changes). A module that copies the row into a dict first must write its
own line there; comparing rows instead does not work, because many of ours have the same numbers as the vehicle of the base game they stand on."""
import json, sys
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]


def watch(g, rec):
    add = g.add; frm = rec.setdefault('copied_from', {})
    def add_(tab, row, *a, **k):
        if tab == 'Units' and a and isinstance(a[0], dict) and a[0].get('Name') and row.get('Name') and a[0]['Name'] != row['Name']: frm[a[0]['Name']] = row['Name']
        return add(tab, row, *a, **k)
    g.add = add_


def check(t, ok, rec):
    sys.path.insert(0, str(ROOT / 'tools/native-models')); import native_hook as h
    own = set(json.loads((h.newest_set(False) / 'native-map.json').read_text())['units']) | set(h.MODEL_OF); frozen = set(json.loads((ROOT / 'tools/native-models/famodels-frozen.json').read_text())['units']); kind = {u['Name']: u.get('Type') for u in t['Units'].values() if u and u.get('Name')}; frm = rec['copied_from']
    bad = sorted(f'{n} (a copy of {s})' for n, s in frm.items() if kind.get(n) in (4, 8, 16) and s in own and n not in own and n not in frozen); ok(not bad, ('copies of our models without a line in MODEL_OF (native_hook.py)', bad)); return {'copies known': len(frm), 'of ours': sum(s in own and kind.get(n) in (4, 8, 16) for n, s in frm.items())}
