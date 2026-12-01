"""S-70 Okhotnik = X-47B at the airframe level, now and for every later X-47B change (Osama 30 Nov 2026 20:1x PST, thread 1567745029781454889:
"S-70 okhotnic becomes clone of X-47 at an airframe level (and future changes)"). The X-47B (969) was built on the S-70 airframe, so before this
they already share armour 429 (10 HP), mobility 309, model, price 180 and stealth 0.4545. The S-70 differed in: sensor (33 'Optics Drone 2250',
ground 5250 / high 1000 -> 6 'Optics Plane Air Superiority', high 7250 / low 2000) and default ability (2020408 laser + decoys, no ECM ->
2001399 'ECM Plane 20 + Laser Default FA 0.55', i.e. 45% ECM, same laser and decoys). Kept as the S-70's own: name, country, card art, audio,
Role, specs/availability and loadouts. Runs after every other data module, so later X-47B airframe edits carry over to the S-70."""
SRC, DST = 969, 633
KEEP = {'Id', 'OriginalName', 'HUDName', 'Name', 'CountryId', 'Description', 'PortraitFileName', 'ThumbnailFileName', 'AudioPreset', 'Role',
        'ContentMembership', 'DisplayInArmory', 'OwnerInfantryID', 'IsUnitModification'}
LINKS = (('UnitArmorsJson', 'ArmorId'), ('UnitPropulsionsJson', 'MobilityId'), ('SensorUnitsJson', 'SensorId'), ('UnitAbilitiesJson', 'AbilityId'))


def apply(t, g, ok, rec):
    U = t['Units']
    ok(U[SRC]['HUDName'].strip() == 'X-47B' and U[DST]['HUDName'].strip() == 'S-70 Okhotnik', ('units', U[SRC]['HUDName'], U[DST]['HUDName']))
    changed = {}
    f = {k: v for k, v in U[SRC].items() if k not in KEEP and U[DST].get(k) != v}
    if f:
        changed['Units'] = {k: (U[DST].get(k), v) for k, v in f.items()}; g.put('Units', DST, f)
    for tab, col in LINKS:
        src = sorted(r[col] for r in t[tab].values() if r and r['UnitId'] == SRC)
        dst = sorted((r[col], r['Id']) for r in t[tab].values() if r and r['UnitId'] == DST)
        ok(len(src) == len(dst), (tab, 'row count differs', src, dst))
        for v, (old, rid) in zip(src, dst):
            if v != old:
                changed.setdefault(tab, []).append((old, v)); g.put(tab, rid, {col: v})
    rec['s70_x47_clone_1130'] = changed
    print('S-70 = X-47B airframe', changed)
