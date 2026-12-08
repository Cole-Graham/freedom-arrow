"""Support-tab health cap 14 (Lateralus 8 Dec 2026 07:3x PST, thread 1568104480459722894: "Tor-M2DT 18 -> 14 HP, and look for any other units in
support tabs that have more than 14 HP and lower them to the standard for their type"). In decks, every support-tab (CategoryType 3) unit has 14 HP
or less except these four; 14 is the standard for the heaviest support vehicles (tracked SAMs, howitzers, MLRS). The Tor-M2DT is the DT-30AA.
Armor 284 'Armor DT30' (18) is used only by the three DT-30 cards; 160/161 'Armor TOS1 Base/Armored' (16) only by the TOS-1. Every value is
checked first."""
ARMORS = {284: ('Armor DT30', 18, {381, 382, 394}), 160: ('Armor TOS1 Base', 16, {198}), 161: ('Armor TOS1 Armored', 16, {198})}
NEW = 14


def apply(t, g, ok, rec):
    A, UA, U, SA = t['ArmorsJson'], t['UnitArmorsJson'], t['Units'], t['SpecializationAvailabilitiesJson']
    for aid, (name, old, users) in ARMORS.items():
        got = {r['UnitId'] for r in UA.values() if r and r['ArmorId'] == aid and r['UnitId'] in U}
        ok(A[aid]['Name'] == name and A[aid]['MaxHealthPoints'] == old and got == users and all(U[u]['CategoryType'] == 3 for u in got), (aid, name, A[aid]['MaxHealthPoints'], got))
        g.put('ArmorsJson', aid, {'MaxHealthPoints': NEW})
    decked = {r['UnitId'] for r in SA.values() if r}
    over = sorted((u, U[u]['HUDName'], A[r['ArmorId']]['MaxHealthPoints']) for r in UA.values()
                  if r and r['UnitId'] in decked and r['UnitId'] in U and U[r['UnitId']]['CategoryType'] == 3 and A.get(r['ArmorId']) and A[r['ArmorId']]['MaxHealthPoints'] > NEW
                  for u in [r['UnitId']])
    ok(not over, ('support units above 14 HP', over))
    rec['support_hp_1208'] = {'DT-30AA (Tor-M2DT), DT-30PM Vityaz, 2S39 Magnolia': [18, 14], 'TOS-1': [16, 14]}
    print('SUPPORT HP 1208', rec['support_hp_1208'])
