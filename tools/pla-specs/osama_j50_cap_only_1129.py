"""J-50 CAP loadouts only (Osama 29 Nov 2026 00:1x PST, thread 1567745029781454889: "J-50 can only have CAP loadouts, remove the others").
J-50 (944) weapon package slot: the three Heavy CAP options stay (PL-15 +115, PL-12 +130 default, PL-16 +155). The strike and SEAD options are
removed, with every mount link (TurretUnits) and ammunition row (WeaponAmmunitions) that only they used, as for the F-35C MAKO (osama_air_1128).
Mounts and weapons still used by a CAP option or the unit's own default mounts stay. Runs at the end."""
J50 = 944
KEEP_PREFIX = 'Heavy CAP'


def apply(t, g, ok, rec):
    U, O, M, TU, TW, WA, W = (t[k] for k in ('Units', 'OptionsJson', 'ModificationsJson', 'TurretUnitsJson', 'TurretWeaponsJson', 'WeaponAmmunitionsJson', 'WeaponsJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    ok(U[J50]['HUDName'] == 'J-50', 'J-50 944')
    mods = [m['Id'] for m in rows('ModificationsJson', UnitId=J50)]
    opts = [o for o in O.values() if o and o['ModificationId'] in mods]
    keep = [o for o in opts if (o.get('UIName') or '').startswith(KEEP_PREFIX)]
    drop = [o for o in opts if o not in keep]
    ok(sorted(o['UIName'] for o in keep) == ['Heavy CAP (PL-12)', 'Heavy CAP (PL-15)', 'Heavy CAP (PL-16)'] and len(drop) == 7, ('J-50 options', sorted(o['UIName'] for o in opts)))
    ok(any(o.get('IsDefault') for o in keep), 'default loadout is a CAP')
    tur = lambda os: {o[k] for o in os for k in o if k.startswith('Turret') and k.endswith('Id') and o[k]}
    kept_t = tur(keep) | {160}
    option_t = tur(opts)
    dead_t = (tur(drop) - kept_t)
    links = [r for r in rows('TurretUnitsJson', UnitId=J50) if r['TurretId'] in dead_t]
    live_t = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=J50)} - dead_t
    live_w = {x['WeaponId'] for x in TW.values() if x and x['TurretId'] in live_t}
    dead_w = {x['WeaponId'] for x in TW.values() if x and x['TurretId'] in dead_t} - live_w
    ammo = [r for r in rows('WeaponAmmunitionsJson', UnitId=J50) if r['WeaponId'] in dead_w]
    removed = [(o['Id'], o['UIName']) for o in sorted(drop, key=lambda o: o['Order'])]
    for o in drop: g.remove('OptionsJson', o['Id'])
    for r in links: g.remove('TurretUnitsJson', r['Id'])
    for r in ammo: g.remove('WeaponAmmunitionsJson', r['Id'])
    left = sorted((o['Order'], o['UIName'], o['Cost'], bool(o.get('IsDefault'))) for o in O.values() if o and o['ModificationId'] in mods)
    ok([x[1] for x in left] == ['Heavy CAP (PL-15)', 'Heavy CAP (PL-12)', 'Heavy CAP (PL-16)'], ('J-50 options after', left))
    for o in (o for o in O.values() if o and o['ModificationId'] in mods):
        ok(all(o[k] in {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=J50)} | {160} for k in o if k.startswith('Turret') and k.endswith('Id') and o[k]), (o['UIName'], 'mounts linked'))
    still = {x['WeaponId'] for r in rows('TurretUnitsJson', UnitId=J50) for x in TW.values() if x and x['TurretId'] == r['TurretId']}
    ok(still <= {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=J50)}, 'every linked weapon keeps its ammunition row')
    rec['osama_j50_cap_only_1129'] = {'removed_options': removed, 'removed_mount_links': len(links), 'removed_ammo_rows': len(ammo),
                                      'removed_weapons': sorted(W[w]['HUDName'] for w in dead_w), 'kept': left}
    print('J-50 CAP ONLY', rec['osama_j50_cap_only_1129'])
