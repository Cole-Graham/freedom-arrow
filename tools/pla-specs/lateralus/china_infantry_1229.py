"""China infantry (Lateralus 29 Dec 2026 11:46 PST, thread 1580640410185764885: "Mountaineers: 75 -> 85 points / Weapons Squad: 8 -> 6 armor, 60 -> 65 points /
QLU-11: 1000 -> 800m range, and change it so it requires the unit being static to fire / PF-98 (tripod): make the weapon require being static to fire").
- Weapons Squad = the China card 1199 (60 points); the US one (66) costs 85. Armor 6 = the vanilla row 'Armor Infantry 8Men' (84), 40 HP as before, as AT Troopers in infantry_batch_1227.py.
- Ranges in the table are half the card's metres: 500 -> 400. The QLU-11 is one weapon and one round for every squad that has it.
- Static = CanShootOnTheMove off, as the QLZ-87 (tripod) and the HJ-8E. The PF-98 carried by hand (2011832) and the PF-98A (3000004) stay as they are."""
MOUNTAINEERS, SQUAD, ARMOR6 = 1196, 1199, 84
QLU11, GRENADE, PF98_TRIPOD, PF98 = 2004002, 2004003, 2016259, 2011832


def apply(t, g, ok, rec):
    U, W, A, AR, O, M = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'ArmorsJson', 'OptionsJson', 'ModificationsJson'))
    rows = lambda tab, **kw: [r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())]
    for uid, name, old, new in ((MOUNTAINEERS, 'Mountaineers', 75, 85), (SQUAD, 'Weapons Squad', 60, 65)):
        ok(U[uid]['HUDName'].startswith(name) and U[uid]['CountryId'] == 4 and U[uid]['Cost'] == old and not U[uid].get('OriginalCost'), (name, 'before', U[uid]['HUDName'], U[uid]['Cost']))
        ok(not rows('ModificationsJson', UnitId=uid) and not rows('OptionsJson', ReplaceUnitId=uid), (name, 'has no loadouts and no swap row'))
        g.put('Units', uid, {'Cost': new})
    ar = rows('UnitArmorsJson', UnitId=SQUAD)
    ok(len(ar) == 1 and (AR[ar[0]['ArmorId']]['ArmorValue'], AR[ar[0]['ArmorId']]['MaxHealthPoints']) == (8, 40) and (AR[ARMOR6]['ArmorValue'], AR[ARMOR6]['MaxHealthPoints']) == (6, 40), 'Weapons Squad armor before')
    g.put('UnitArmorsJson', ar[0]['Id'], {'ArmorId': ARMOR6})
    ok({r['WeaponId'] for r in rows('WeaponAmmunitionsJson', AmmunitionId=GRENADE)} == {QLU11} and {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=QLU11)} == {GRENADE}
       and A[GRENADE]['GroundRange'] == 500 and W[QLU11]['HUDName'].strip() == 'QLU-11' and W[QLU11]['CanShootOnTheMove'], ('QLU-11 before', A[GRENADE]['GroundRange']))
    ok(not [w['Id'] for w in W.values() if w and 'QLU-11' in (w['HUDName'] or '') and w['Id'] != QLU11], 'one QLU-11 weapon')
    g.put('AmmunitionsJson', GRENADE, {'GroundRange': 400.0})
    ok(W[PF98_TRIPOD]['HUDName'].strip() == 'PF-98 (tripod)' and W[PF98_TRIPOD]['CanShootOnTheMove'], 'PF-98 (tripod) before')
    for w in (QLU11, PF98_TRIPOD):
        g.put('WeaponsJson', w, {'CanShootOnTheMove': False})
    ok(not W[QLU11]['CanShootOnTheMove'] and not W[PF98_TRIPOD]['CanShootOnTheMove'] and W[PF98]['CanShootOnTheMove'] and A[GRENADE]['GroundRange'] == 400, 'QLU-11 800 m and static, PF-98 (tripod) static')
    rec['china_infantry_1229'] = {'Mountaineers': '75 -> 85', 'Weapons Squad': '60 -> 65, armor 8 -> 6', 'QLU-11': '1000 -> 800 m, static to fire', 'PF-98 (tripod)': 'static to fire'}
    return rec['china_infantry_1229']
