"""China drone CAP loadouts (Osama 1 Dec 2026 15:0x, thread 1567745029781454889: "you forgot the CAP loadouts for the drones, FH-97A's Light CAP
PL-12 should have PL-15's, and the Heavy CAP should have been +50 for the 6x PL-16, same on gj 11"; earlier 14:0x: "GJ-11 should have 4x-PL-15
for the same price as 2 of the 2xAIM-120 loadout slots ... and then a 6xPL-16 loadout for +50").
- FH-97A Light CAP: 2x PL-12 -> 2x PL-15 (its existing PL-15 pylon), price stays 20 (jet pass).
- FH-97A Heavy CAP: 2x PL-15 -> 6x PL-16, +50.
- GJ-11: new Light CAP 4x PL-15 at +40 (two drone 2x CAP slots at the XQ-58A's new 20) and Heavy CAP 6x PL-16 at +50.
Reuses the China PL-15 pylon 2018509 (weapon 2018510) and PL-16 pylon 2017948 (weapon 2017949); the per-unit WeaponAmmunitions rows set the
missile count. Runs after osama_jet_ecm_1201, inside the plb block."""
FH, GJ = 1253, 967
PL15_T, PL15_W, PL15_A = 2018509, 2018510, 2016398
PL16_T, PL16_W, PL16_A = 2017948, 2017949, 2017953


def apply(t, g, ok, rec):
    O, TU, WA, TW = t['OptionsJson'], t['TurretUnitsJson'], t['WeaponAmmunitionsJson'], t['TurretWeaponsJson']
    ok({r['WeaponId'] for r in TW.values() if r and r['TurretId'] == PL15_T} == {PL15_W}, ('PL-15 pylon weapon', PL15_T))
    ok({r['WeaponId'] for r in TW.values() if r and r['TurretId'] == PL16_T} == {PL16_W}, ('PL-16 pylon weapon', PL16_T))
    out = {}

    def turret(uid, tid):
        if not any(r and r['UnitId'] == uid and r['TurretId'] == tid for r in TU.values()):
            g.add('TurretUnitsJson', next(r for r in TU.values() if r and r['UnitId'] == uid), {'UnitId': uid, 'TurretId': tid, 'Order': 0})

    def ammo(uid, wid, aid, n):
        have = [r for r in WA.values() if r and r['UnitId'] == uid and r['WeaponId'] == wid]
        if have: g.put('WeaponAmmunitionsJson', have[0]['Id'], {'Quantity': n})
        else: g.add('WeaponAmmunitionsJson', next(r for r in WA.values() if r and r['WeaponId'] == wid), {'UnitId': uid, 'Order': 0, 'Quantity': n, 'AmmunitionId': aid})

    def opt(oid, name, tid, cost, pic):
        g.put('OptionsJson', oid, {'UIName': name, 'Turret0Id': tid, 'Turret1Id': tid, 'Cost': cost, 'OptionPicture': pic})

    mods = {m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId'] == FH}
    lc = [o for o in O.values() if o and o['ModificationId'] in mods and str(o['UIName']).startswith('Light CAP')]
    hc = [o for o in O.values() if o and o['ModificationId'] in mods and str(o['UIName']).startswith('Heavy CAP')]
    ok(len(lc) == 1 and len(hc) == 1, ('FH-97A CAP options', [o['UIName'] for o in lc + hc]))
    pic16 = next((o['OptionPicture'] for o in O.values() if o and o.get('UIName') == 'Heavy CAP (PL-16)'), 'JATM')
    # The pylon sits on both weapon slots (Turret0Id and Turret1Id), and the game gives each slot the unit's WeaponAmmunitions Quantity, so the
    # Quantity is HALF the loadout total. 1 Dec 16:5x (Osama): "You doubled up on the anti air missiles for the Chinese drones" (were 2x the label).
    turret(FH, PL16_T); ammo(FH, PL15_W, PL15_A, 2); ammo(FH, PL16_W, PL16_A, 3)
    opt(lc[0]['Id'], 'Light CAP (4x PL-15)',   # 17:2x Osama: "Light cap is 4 missiles total"
        PL15_T, lc[0]['Cost'], 'JATM')
    opt(hc[0]['Id'], 'Heavy CAP (6x PL-16)', PL16_T, 50, pic16)
    out['FH-97A'] = {'Light CAP': (lc[0]['Id'], '4x PL-15', lc[0]['Cost']), 'Heavy CAP': (hc[0]['Id'], '6x PL-16', 50)}
    gmods = [m for m in t['ModificationsJson'].values() if m and m['UnitId'] == GJ]
    ok(len(gmods) == 1, ('GJ-11 loadout slot', len(gmods)))
    so = [o for o in O.values() if o and o['ModificationId'] == gmods[0]['Id']]
    if not any(str(o['UIName']).startswith('Light CAP') for o in so):
        turret(GJ, PL15_T); turret(GJ, PL16_T); ammo(GJ, PL15_W, PL15_A, 2); ammo(GJ, PL16_W, PL16_A, 3)   # per slot, 2 slots
        tpl = next(o for o in so if o.get('IsDefault')); top = max((o.get('Order') or 0) for o in so)
        for i, (name, tid, cost, pic) in enumerate((('Light CAP (4x PL-15)', PL15_T, 40, 'JATM'), ('Heavy CAP (6x PL-16)', PL16_T, 50, pic16))):
            nid = g.add('OptionsJson', tpl, {'Name': f'PLA loadout GJ-11 cap{i}', 'UIName': name, 'IsDefault': False, 'Order': top + 1 + i,
                                             'Cost': cost, 'OptionPicture': pic, 'Turret0Id': tid, 'Turret1Id': tid})
            out.setdefault('GJ-11', []).append((nid, name, cost))
    # XQ-58A Light CAP (2x AIM-120) had the same doubling (Quantity 2 on both slots = 4 AMRAAMs); 1 Dec 16:5x Osama asked whether the other drones
    # have it: only this one does (the audit of every same-pylon-on-both-slots loadout found no other mismatch). Quantity 2 -> 1.
    XQ, XQ_AMRAAM_T = 1307, 2020214
    xq = [r for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] == XQ and r['WeaponId'] in {r2['WeaponId'] for r2 in TW.values() if r2 and r2['TurretId'] == XQ_AMRAAM_T}]
    ok(t['Units'][XQ]['HUDName'].strip() == 'XQ-58A Valkyrie' and len(xq) == 1 and xq[0]['Quantity'] in (1, 2), ('XQ-58A Light CAP AMRAAM row', xq))
    # 1 Dec 17:2x (Osama): "Light cap is 4 missiles total" -> keep 2 per slot (4 AMRAAMs, as in 0.9.8d) and correct the name to 4x.
    g.put('WeaponAmmunitionsJson', xq[0]['Id'], {'Quantity': 2})
    xo = [o for o in O.values() if o and o['ModificationId'] in {m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId'] == XQ} and str(o['UIName']).startswith('Light CAP')]
    ok(len(xo) == 1, ('XQ-58A Light CAP option', [o['UIName'] for o in xo]))
    g.put('OptionsJson', xo[0]['Id'], {'UIName': 'Light CAP (4x AIM-120 AMRAAM)'})
    # Missiles carried = pylon slots x per-unit Quantity; must equal the number in the loadout name.
    import re
    WA_ = t['WeaponAmmunitionsJson']; TWq = {r['TurretId']: r['WeaponId'] for r in TW.values() if r}
    for uid in (FH, GJ, XQ):
        mids = {m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId'] == uid}
        for o in O.values():
            if o and o['ModificationId'] in mids and str(o['UIName']).split(' (')[0] in ('Light CAP', 'Heavy CAP'):
                slots = [o[f'Turret{i}Id'] for i in range(2) if o.get(f'Turret{i}Id')]
                q = next(r['Quantity'] for r in WA_.values() if r and r['UnitId'] == uid and r['WeaponId'] == TWq[slots[0]])
                n = int(re.search(r'\((\d+)x', o['UIName']).group(1))
                ok(len(slots) == 2 and slots[0] == slots[1] and 2 * q == n, (uid, o['UIName'], 'missiles', len(slots), q))
    rec['osama_drone_cap_1201'] = out
    print('DRONE CAP', out)
