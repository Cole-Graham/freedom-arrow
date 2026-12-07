"""Sniper / anti-materiel rifle rate of fire by target distance (Lateralus 7 Dec 2026 11:0x PST, thread Lateralus3: today's rate at 60 % of max
range, "Rate of Fire 4 - 13" for snipers; anti-materiel recommendation "3 - 10"; "queue it for 0.9.11-rc.3"; not the VSSK (500 m)).
Writes UserData/FreedomArrow/sniper-rof.json for mod/source/runtime-qa/SniperRof.cs: every squad weapon of WeaponType 3 (sniper rifle, cap 13 a
minute) or 4 (anti-materiel rifle, cap 10) whose round reaches at least 400 raw (800 m on the card). The VSSK (type 4, 250 raw) is left out by range.
Checks: one shot per burst, more than one round in the magazine, card rate within 5-10 a minute (8 snipers, 6 AMR today)."""
import json
CAPS = {3: 13.0, 4: 10.0}
MIN_RANGE = 400.0


def build(t, ok, rec):
    W, A, WA, SM = t['WeaponsJson'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson'], t['SquadMembersJson']
    carried = {m.get(k) for m in SM.values() if m for k in ('PrimaryWeaponId', 'SpecialWeaponId')} - {None, 0}
    out, skipped = {}, []
    for wid in sorted(carried):
        w = W.get(wid)
        if not w or w.get('Type') not in CAPS:
            continue
        rng = max((A[r['AmmunitionId']].get('GroundRange') or 0) for r in WA.values() if r and r['WeaponId'] == wid and r['AmmunitionId'] in A) if any(r and r['WeaponId'] == wid for r in WA.values()) else 0
        if rng < MIN_RANGE:
            skipped.append((wid, w.get('HUDName'), rng)); continue
        mag, spb = w.get('MagazineSize', 1), w.get('ShotsPerBurstMax', 1)
        tm = (w.get('TimeBetweenBurstsMin', 0) + w.get('TimeBetweenBurstsMax', 0)) / 2
        rl = (w.get('MagazineReloadTimeMin', 0) + w.get('MagazineReloadTimeMax', 0)) / 2
        g = max(1, -(-mag // max(1, spb)) - 1)
        card = 60 * (g + 1) / (g * tm + rl) if tm > 0 else 0
        ok(spb == 1 and mag > 1 and 5 <= card <= 10, ('sniper/AMR rifle shape', wid, w.get('HUDName'), spb, mag, round(card, 2)))
        out[str(wid)] = {'name': w.get('HUDName'), 'type': w['Type'], 'cap': CAPS[w['Type']], 'rangeRaw': rng, 'cardRate': round(card, 2)}
    ok(out and all(v['type'] != 4 or v['rangeRaw'] >= MIN_RANGE for v in out.values()), 'sniper-rof list')
    ok(any(n == 'VSSK' for _, n, _ in skipped), ('VSSK left out', skipped))
    rec['sniper_rof_1207'] = {'rifles': len(out), 'snipers': sum(v['type'] == 3 for v in out.values()), 'amr': sum(v['type'] == 4 for v in out.values()),
                              'skipped': skipped}
    print('SNIPER ROF', rec['sniper_rof_1207'])
    return json.dumps({'note': __doc__.split('\n')[0], 'rule': 'm(x) = 1 + (0.6 - x) * 1.25 clamped to [0.5, cap / card rate]; x = distance / GroundRange',
                       'weapons': out}, indent=1, ensure_ascii=False) + '\n'
