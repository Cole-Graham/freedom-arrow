"""Yongwu v2: a third option in the M60A3 TTS turret slot, after "Yongwu" (Tim Gery 11 Dec 2026 07:4x #roc: "Based on this version, create a new,
upgraded version - Yongwu v2 - with data identical to that of Yongwu"). Same cost, guns, rounds and armour as the Yongwu option
(tools/roc/yongwu_1211.py), but on its own turret, cupola and armour rows, so later v2 changes do not touch the Yongwu. Rounds are per unit and
weapon (WeaponAmmunitions), so both options share the M60A3's XT112 and M2 rows. Card name "Yongwu v2". Its model is its own roc-models.json variant
(m_roc_yongwu2_*, Tim Gery 11 Dec 07:4x: preview v2 with the turret 110 %, weapon station not scaled). Runs right after yongwu_1211.py."""
NAME, HUD = 'ROC M60A3 Yongwu v2', 'Yongwu v2'


def apply(t, g, ok, rec):
    T, O = t['TurretsJson'], t['OptionsJson']
    y = rec['roc']['yongwu_1211']; base = O[y['option']]; nt, nk, arm = y['turret'], y['cupola'], y['armor']
    uid = rec['roc']['cards']['ROC M60A3 TTS']['unit'] if 'ROC M60A3 TTS' in rec['roc'].get('cards', {}) else \
        [i for i, u in t['Units'].items() if u and u.get('Name') == 'ROC M60A3 TTS'][0]

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(not any(o and o.get('Name') == NAME for o in O.values()), (NAME, 'name free'))
    vt = g.add('TurretsJson', T[nt], {'Name': T[nt]['Name'] + ' v2'})
    for x in rows('TurretWeaponsJson', TurretId=nt): g.add('TurretWeaponsJson', x, {'TurretId': vt})
    vk = g.add('TurretsJson', T[nk], {'Name': T[nk]['Name'] + ' v2', 'ParentTurretId': vt})
    for x in rows('TurretWeaponsJson', TurretId=nk): g.add('TurretWeaponsJson', x, {'TurretId': vk})
    for r in rows('TurretUnitsJson', UnitId=uid):
        if r['TurretId'] in (nt, nk): g.add('TurretUnitsJson', r, {'TurretId': {nt: vt, nk: vk}[r['TurretId']]})
    va = g.add('ArmorsJson', t['ArmorsJson'][arm], {'Name': t['ArmorsJson'][arm]['Name'] + ' v2'})
    (la,) = rows('UnitArmorsJson', UnitId=uid, ArmorId=arm); g.add('UnitArmorsJson', la, {'ArmorId': va})
    oid = g.add('OptionsJson', base, {'Name': NAME, 'UIName': HUD, 'ReplaceUnitName': HUD, 'Order': base['Order'] + 1, 'ArmorId': va, 'Turret0Id': vt})
    # readback: identical to the Yongwu option except names and row ids
    o = O[oid]; A = t['ArmorsJson']
    same = lambda a, b, skip: all(a[k] == b[k] for k in a if k not in skip)
    tw = lambda tid: sorted((x['WeaponId'], x['Order'], x.get('WeaponPriority')) for x in rows('TurretWeaponsJson', TurretId=tid))
    opts = [x['UIName'] for x in sorted(rows('OptionsJson', ModificationId=base['ModificationId']), key=lambda x: x['Order'])]
    ok(same(o, base, ('Id', 'Name', 'UIName', 'ReplaceUnitName', 'Order', 'ArmorId', 'Turret0Id')) and same(A[va], A[arm], ('Id', 'Name'))
       and same(T[vt], T[nt], ('Id', 'Name')) and same(T[vk], T[nk], ('Id', 'Name', 'ParentTurretId')) and T[vk]['ParentTurretId'] == vt
       and tw(vt) == tw(nt) and tw(vk) == tw(nk) and opts == ['M60A1', 'Yongwu', HUD], (NAME, 'readback', opts))
    out = {'option': oid, 'cost': o['Cost'], 'turret': vt, 'cupola': vk, 'armor': va}
    rec['roc']['yongwu_v2_1211'] = out
    return out
