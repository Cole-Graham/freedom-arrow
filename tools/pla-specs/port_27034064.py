"""BA build 27034064 (Steam update 1 Dec 2026 09:21 PST) rebase of Freedom Arrow's table patches (Osama 1 Dec: "the game updated and our mod breaks").
Three-way merge per field: old vanilla (1.2.2.1, --vanilla-old), our patch, new vanilla (--vanilla).
- A patch field equal to the OLD vanilla value is a stale copy, not a decision: it is dropped, so the game's new value comes through.
- A patch field that differs from old vanilla is our change and is kept, even where the game also changed it (listed in rec as conflicts).
- Our rows whose Id the game now uses for a new vanilla row are moved to free Ids, and every reference to them inside our patches follows
  (Units 718 M728 CEV -> 788, 719 M8 Thunderbolt -> 789; the game's new ESTSOF / USMC Officer took 718 / 719). Saved decks that hold those cards point at the officers."""
import json
from pathlib import Path

UNIT_REF = ('UnitId', 'ReplaceUnitId', 'TransportUnitId', 'OwnerInfantryID')


def load(d):
    from pipeline.tables import FIELD_TO_FILE
    return {tab: {r['Id']: r for r in json.loads((Path(d) / (tab + '.json')).read_text())} for tab in FIELD_TO_FILE}


def rebase(patches, old_dir, new_dir, rec):
    old, new = load(old_dir), load(new_dir)
    stale, conflicts, moved = {}, [], {}
    # 1. id clashes: our new rows on ids the game now uses
    for tab, p in patches.items():
        clash = sorted(int(k) for k, v in p.items() if v is not None and int(k) in new[tab] and int(k) not in old[tab])
        if not clash: continue
        used = set(new[tab]) | {int(k) for k in p}
        # a gap no build has used (750-789 never used; new units created later take max(Units)+1 at their step, which these must stay under); later sections keep their ids
        nxt = 788
        assert all(i not in used for i in range(nxt, nxt + len(clash))), ('port ids taken', tab, clash)
        for i in clash:
            moved.setdefault(tab, {})[i] = nxt; row = dict(p.pop(str(i))); row.pop("Id", None); p[str(nxt)] = row; nxt += 1   # new rows carry no Id field (runtime check)
    um = moved.get('Units', {})
    if um:
        for tab, p in patches.items():
            for k, v in p.items():
                if not v: continue
                for f in UNIT_REF:
                    if v.get(f) in um: v[f] = um[v[f]]
    for tab, m in moved.items():
        if tab != 'Units': raise AssertionError(('id clash outside Units needs reference rules', tab, m))
    # 2. stale copies of old vanilla values
    for tab, p in patches.items():
        for k, v in p.items():
            i = int(k)
            if not v or i not in old[tab] or i not in new[tab]: continue
            for f in list(v):
                if f == 'Id' or f not in old[tab][i]: continue
                if v[f] == old[tab][i][f] and new[tab][i].get(f) != old[tab][i][f]:
                    del v[f]; stale.setdefault(tab, []).append((i, f))
                elif v[f] != old[tab][i][f] and new[tab][i].get(f) != old[tab][i][f]:
                    conflicts.append((tab, i, f, old[tab][i][f], new[tab][i].get(f), v[f]))
    rec['port_27034064'] = {'moved': {t: {str(a): b for a, b in m.items()} for t, m in moved.items()},
                            'stale_dropped': {t: len(x) for t, x in stale.items()}, 'conflicts_kept_ours': conflicts}
    print('PORT 27034064 moved', rec['port_27034064']['moved'], 'stale dropped', rec['port_27034064']['stale_dropped'], 'conflicts kept', len(conflicts))
    for c in conflicts: print('   conflict (tab, id, field, old vanilla, new vanilla, ours):', c)
    return um
