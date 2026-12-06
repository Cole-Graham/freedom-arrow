"""Fire Dragon 480: one weapon, unitary, PHL-191 only (Lateralus 6 Dec 2026 14:0x PST, thread Lateralus3: "ok lets go with your suggestion,
queue it up"). BA Codex built two different rounds with the same name on 12 Nov (PLA Build50): the PHL-191 round 2017443 copied the vanilla
ATACMS cluster (34: 20 damage, 400 penetration, 4500 m, NoDamageFalloff = Cluster trait); the SR-5 round 2017463 copied the unitary PrSM
(427: 50 damage, 200 penetration, 5000 m). The real Fire Dragon 480 (BRE8) is a 750 mm ballistic missile with a 480 kg warhead for the AR3/PHL-16
family; the SR-5 is linked to the Fire Dragon 70 and Fire Dragon 300 only (secondary sources: en.wikipedia.org/wiki/BRE_(rocket),
armyrecognition.com sr5-gmlrs-mlrs).
- Round 2017443 (PHL-191): every field from the SR-5 round 2017463 except Id/Name/HUDName, so it is unitary with no Cluster trait.
  Fields the SR-5 round does not set are set to their empty value (False / 0).
- SR-5: the 'Fire Dragon 480' loadout option, its WeaponAmmunitions row for 2017463 and the SR-5's TurretUnits link to that launcher turret are
  removed. The round, weapon and turret rows stay unused. 0.9.11-dev.30 removed the ammo row but kept the turret link, so the game's
  WeaponCoverage check refused ALL Freedom Arrow data (Lateralus 6 Dec 14:2x: "all the mod's changes are missing"); fixed in dev.31."""
SRC, DST = 2017463, 2017443
KEEP = {'Id', 'Name', 'HUDName'}


def apply(t, g, ok, rec):
    A, O, M, WA, U = t['AmmunitionsJson'], t['OptionsJson'], t['ModificationsJson'], t['WeaponAmmunitionsJson'], t['Units']
    s, d = A[SRC], A[DST]
    ok(s.get('HUDName') == d.get('HUDName') == 'Fire Dragon 480', ('Fire Dragon 480 rows', s.get('HUDName'), d.get('HUDName')))
    ok(d.get('NoDamageFalloff') and not s.get('NoDamageFalloff'), 'PHL-191 round still the cluster copy')
    new = {}
    for k in sorted(set(s) | set(d)):
        if k in KEEP or k.startswith('_'):
            continue
        if k in s:
            v = s[k]
        else:
            v = d[k]; v = False if isinstance(v, bool) else 0 if isinstance(v, (int, float)) else v
        if d.get(k) != v:
            new[k] = v
    g.put('AmmunitionsJson', DST, new)
    sr5 = [u for u, r in U.items() if r and r.get('HUDName') == 'SR-5']
    ok(len(sr5) == 1, ('one SR-5', sr5))
    sr5 = sr5[0]
    mods = {m['Id'] for m in M.values() if m and m['UnitId'] == sr5}
    opt = [o for o in O.values() if o and o['ModificationId'] in mods and o.get('UIName') == 'Fire Dragon 480']
    ok(len(opt) == 1 and not opt[0].get('IsDefault'), ('one non-default SR-5 Fire Dragon 480 option', [(o['Id'], o.get('IsDefault')) for o in opt]))
    g.remove('OptionsJson', opt[0]['Id'])
    wa = [r for r in WA.values() if r and r['AmmunitionId'] == SRC]
    ok(len(wa) == 1 and wa[0]['UnitId'] == sr5, ('2017463 used only by the SR-5', [(r['UnitId'], r['WeaponId']) for r in wa]))
    g.remove('WeaponAmmunitionsJson', wa[0]['Id'])
    turrets = {x for i in range(21) for x in [opt[0].get(f'Turret{i}Id')] if x}
    tu = [r for r in t['TurretUnitsJson'].values() if r and r['UnitId'] == sr5 and r['TurretId'] in turrets
          and any(w['TurretId'] == r['TurretId'] and w['WeaponId'] == wa[0]['WeaponId'] for w in t['TurretWeaponsJson'].values() if w)]
    ok(len(tu) == 1, ('one SR-5 link to the Fire Dragon 480 launcher turret', [(r['Id'], r['TurretId']) for r in tu]))
    g.remove('TurretUnitsJson', tu[0]['Id'])
    rec['fire_dragon_480_1206'] = {'round_fields': new, 'sr5_option_removed': opt[0]['Id'], 'sr5_weapon_ammo_removed': wa[0]['Id'], 'sr5_turret_link_removed': tu[0]['Id']}
    return new, opt[0]['Id'], wa[0]['Id'], tu[0]['Id']
