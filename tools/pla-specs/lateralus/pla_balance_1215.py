"""PLA game balance requested by Lateralus, 15 Dec 2026, Discord 1582542890754904174, 1582589011334139925 and 1582656293859233843."""

ARROWS, LEOPARDS = 1184, 1186
Z19_RECON, Z11WB, QBZ192 = 1134, 942, 2013087
PCL09, PCL181, HQ11, HQ12 = 1033, 1034, 1046, 1047
QTS, QN, QBU, QJB = 2019270, 2014236, 2012054, 2011834
GRENADE, MISSILE, BELT = 2019271, 2014237, 2011835
PEN = ('PenetrationAtMinRange', 'PenetrationAtGroundRange')


def apply(t, g, ok, rec):
    units, weapons, ammo = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']
    for uid, name in ((ARROWS, 'Whistling Arrows'), (LEOPARDS, 'Mountain Leopards'),
                      (PCL09, 'PCL-09'), (PCL181, 'PCL-181'), (HQ11, 'HQ-11'), (HQ12, 'HQ-12')):
        ok(units[uid]['HUDName'].startswith(name), ('PLA card', uid, name))
    for wid, name in ((QTS, 'QTS-11 grenade launcher'), (QN, 'QN-202'), (QBU, 'QBU-10'), (QJB, 'QJB-201')):
        ok(weapons[wid]['HUDName'] == name, ('PLA weapon', wid, name))

    links = [r for r in t['WeaponAmmunitionsJson'].values() if r]
    for wid, aid in ((QTS, GRENADE), (QN, MISSILE)):
        pairs = {(r['WeaponId'], r['AmmunitionId']) for r in links
                 if r['WeaponId'] == wid or r['AmmunitionId'] == aid}
        ok(pairs == {(wid, aid)}, ('shared round', wid, pairs))
    ok(all(ammo[GRENADE][k] == 40 for k in PEN), 'QTS-11 grenades before')
    g.put('AmmunitionsJson', GRENADE, {k: 30.0 for k in PEN})
    ok(all(ammo[GRENADE][k] == 30 for k in PEN), 'QTS-11 grenades after')

    # Only the playable squad gets the count change. The hidden TEST card shares the round.
    qn = [r for r in links if r['WeaponId'] == QN]
    ok(all(r['UnitId'] == ARROWS or (r['UnitId'] == 1219 and not units[1219]['DisplayInArmory'])
           for r in qn), 'QN-202 users')
    row, = [r for r in qn if r['UnitId'] == ARROWS]
    a = ammo[MISSILE]
    ok(row['Quantity'] == 10 and a['SupplyCost'] == 300 and a['TargetType'] == 3,
       'Whistling Arrows after whistling_qlu_1214')
    # Preserve the game arc and derived flag. AmmoTraitDisplay hides the icon only in the UI.
    ok(not a['TopArmorAttack'] and a['LoftAngle'] == 36 and a['OverflyHeight'] == 0
       and a['IsTopArmorArmorAttack'], 'QN-202 derived trait before')
    g.put('WeaponAmmunitionsJson', row['Id'], {'Quantity': 12})
    g.put('AmmunitionsJson', MISSILE, {'SupplyCost': 75.0})
    ok(row['Quantity'] == 12 and a['SupplyCost'] == 75 and a['TargetType'] == 3
       and a['LoftAngle'] == 36 and a['IsTopArmorArmorAttack'], 'QN-202 supply only, preserve arc and targets')

    # Keep the existing carrier and card slot. Use the same belt and count as other QJB squads.
    member, = [r for r in g.rows('SquadMembersJson', LEOPARDS) if r['PrimaryWeaponId'] == QBU]
    card, = [r for r in g.rows('SquadWeaponsJson', LEOPARDS) if r['WeaponId'] == QBU]
    load, = [r for r in g.rows('WeaponAmmunitionsJson', LEOPARDS) if r['WeaponId'] == QBU]
    ok({(r['AmmunitionId'], r['Quantity']) for r in links if r['WeaponId'] == QJB} == {(BELT, 400)},
       'standard QJB-201 squad load')
    g.put('SquadMembersJson', member['Id'], {'PrimaryWeaponId': QJB})
    g.put('SquadWeaponsJson', card['Id'], {'WeaponId': QJB})
    g.put('WeaponAmmunitionsJson', load['Id'], {'WeaponId': QJB, 'AmmunitionId': BELT, 'Quantity': 400})
    ok(member['PrimaryWeaponId'] == card['WeaponId'] == load['WeaponId'] == QJB
       and (load['AmmunitionId'], load['Quantity']) == (BELT, 400), 'Mountain Leopards QJB-201')

    # Only the playable Z-19 Recon. Leave the hidden Z-19E and the separate Z-19G Recon alone.
    ok(units[Z19_RECON]['HUDName'] == 'Z-19 Recon' and units[Z19_RECON]['DisplayInArmory'],
       'Z-19 Recon playable card')
    for uid, old, new in ((HQ11, 115, 130), (HQ12, 115, 100), (PCL181, 175, 220),
                          (Z19_RECON, 75, 100), (ARROWS, 95, 100)):
        ok(units[uid]['Cost'] == old, ('base price before', uid, old))
        g.put('Units', uid, {'Cost': new})
        ok(units[uid]['Cost'] == new, ('base price after', uid, new))

    heli = units[Z11WB]
    ok(heli['HUDName'] == 'Z-11WB' and heli['Stealth'] == heli['CurrentStealth'] == 1 / 1.25,
       'Z-11WB card stealth before')
    g.put('Units', Z11WB, {'Stealth': 1 / 1.75, 'CurrentStealth': 1 / 1.75})
    ok(heli['Stealth'] == heli['CurrentStealth'] and round(1 / heli['Stealth'], 2) == 1.75,
       'Z-11WB card stealth after')

    # Undo the extra rifleman after ID allocation so later additions keep their IDs.
    members = g.rows('SquadMembersJson', ARROWS)
    plain = [m for m in members if m['PrimaryWeaponId'] == QBZ192 and not m['SpecialWeaponId']]
    ok(len(members) == 4 and len(plain) == 2 and weapons[QBZ192]['HUDName'] == 'QBZ-192',
       'Whistling Arrows two plain riflemen')
    g.remove('SquadMembersJson', max(m['Id'] for m in plain))
    members = g.rows('SquadMembersJson', ARROWS)
    ok(len(members) == 3 and sum(m['PrimaryWeaponId'] == QBZ192 for m in members) == 2
       and sum(m['SpecialWeaponId'] == QN for m in members) == 1, 'Whistling Arrows retain QN-202 carrier')

    # The base profiles match. Let each loadout inherit the base without editing shared armor.
    def profile(uid):
        base, = g.rows('UnitArmorsJson', uid)
        return {k: v for k, v in t['ArmorsJson'][base['ArmorId']].items() if k not in ('Id', 'Name')}

    armor, = g.rows('UnitArmorsJson', ARROWS)
    before = profile(ARROWS)
    ok(before['MaxHealthPoints'] == 20, 'Whistling Arrows starting HP')
    g.put('UnitArmorsJson', armor['Id'], {'ArmorId': 279})
    ok(profile(ARROWS) == {**before, 'MaxHealthPoints': 15}, 'Whistling Arrows 5 HP per soldier, same armor')

    ok(profile(PCL181) == profile(PCL09), 'PCL-181 and PCL-09 base armor')
    mods = {m['Id'] for m in g.rows('ModificationsJson', PCL181)}
    options = [o for o in t['OptionsJson'].values() if o and o['ModificationId'] in mods]
    ok({o['Id']: o['ArmorId'] for o in options} == {31020: 180, 31021: 258}, 'PCL-181 overrides')
    extended = t['OptionsJson'][31021]
    ok(extended['UIName'] == 'Custom_Option_Extended_range' and extended['Cost'] == 70,
       'PCL-181 Extended Range surcharge before')
    g.put('OptionsJson', extended['Id'], {'Cost': 55})
    ok({o['Id']: units[PCL181]['Cost'] + o['Cost'] for o in options} == {31020: 220, 31021: 275},
       'PCL-181 standard and Extended Range totals')
    for o in options:
        g.put('OptionsJson', o['Id'], {'ArmorId': 0})
    smoke, = [r for r in g.rows('UnitAbilitiesJson', PCL181) if r['AbilityId'] == 5]
    g.remove('UnitAbilitiesJson', smoke['Id'])
    ok(all(r['AbilityId'] != 5 for r in g.rows('UnitAbilitiesJson', PCL181))
       and all(o['ArmorId'] == 0 and 5 not in (o['Ability1Id'], o['Ability2Id'], o['Ability3Id'])
               for o in options), 'PCL-181 both loadouts inherit base armor and have no smoke')
    rec['pla_balance_1215'] = dict(qts_pen=30, qn_count=12, qn_supply=75, qn_loft=36,
                                   z19_recon=100, z11wb_stealth=1.75, arrows_cost=100, arrows_men=3, arrows_hp=15,
                                   leopards_weapon=QJB, hq11=130, hq12=100, pcl181=units[PCL181]['Cost'],
                                   pcl181_extended_range_surcharge=extended['Cost'],
                                   pcl181_armor='PCL-09', pcl181_smoke=False)
    return rec['pla_balance_1215']
