"""ROC IDF split into two cards (Tim Gery 4 Dec 2026 20:4x, #roc: "Split the IDF into two variants: The first is designated F-CK-1 C. The second
is designated F-CK-1 A MLU."; "go" on the default: both cards the same until he gives the differences). The existing 'ROC F-CK-1' card becomes
'F-CK-1 C'; 'ROC F-CK-1 A MLU' is a full copy of it (same stats, packages, upgrades, card count, model). Runs inside g.scope('roc') after roc.apply,
so the copy takes every ROC change made to the F-CK-1 (TC-2C, Wan Chien, stealth coating)."""
SRC, C_HUD, MLU_NAME, MLU_HUD = 'ROC F-CK-1', 'F-CK-1 C', 'ROC F-CK-1 A MLU', 'F-CK-1 A MLU'
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')


def apply(t, g, ok, rec):
    U = t['Units']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    (src,) = [i for i, u in U.items() if u and u.get('Name') == SRC]
    sas = rows('SpecializationAvailabilitiesJson', UnitId=src)
    ok(len(sas) == 1 and not any(u and u.get('Name') == MLU_NAME for u in U.values()), ('F-CK-1 split: one ROC card, A MLU name free', len(sas)))
    g.put('Units', src, {'HUDName': C_HUD})
    d = dict(U[src]); d.pop('Id'); d.update({'Name': MLU_NAME, 'HUDName': MLU_HUD})
    uid = g.add('Units', d)
    for tab in LINKS:
        for r in rows(tab, UnitId=src): g.add(tab, r, {'UnitId': uid})
    for m in rows('ModificationsJson', UnitId=src):
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm})
    g.add('SpecializationAvailabilitiesJson', sas[0], {'UnitId': uid})
    opts = lambda u: [(o['UIName'], o['Cost'], o['IsDefault']) for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])]
    same = lambda tab, u: sorted(tuple(sorted((k, str(v)) for k, v in r.items() if k not in ('Id', 'UnitId'))) for r in rows(tab, UnitId=u))
    ok(all(same(tab, uid) == same(tab, src) for tab in LINKS) and opts(uid) == opts(src) and len(opts(src)) == 8
       and {k: v for k, v in U[uid].items() if k not in ('Id', 'Name', 'HUDName')} == {k: v for k, v in U[src].items() if k not in ('Id', 'Name', 'HUDName')}
       and (U[src]['HUDName'], U[uid]['HUDName'], U[uid]['Cost']) == (C_HUD, MLU_HUD, U[src]['Cost']),
       ('F-CK-1 C / F-CK-1 A MLU identical cards (Tim 4 Dec "go")', src, uid, U[src]['Cost'], opts(src)))
    rec['roc_fck1_split_1204'] = {'F-CK-1 C': src, 'F-CK-1 A MLU': uid, 'cost': U[src]['Cost'], 'cards': sas[0]['MaxAvailabilityXp0'], 'options': opts(uid)}
    print('ROC F-CK-1 SPLIT', rec['roc_fck1_split_1204'])
