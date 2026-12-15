"""PLA game balance requested by Lateralus, 15 Dec 2026, Discord 1582542890754904174."""

ARROWS, LEOPARDS = 1184, 1186
PCL09, PCL181, HQ11 = 1033, 1034, 1046
QTS, QN, QBU, QJB = 2019270, 2014236, 2012054, 2011834
GRENADE, MISSILE, BELT = 2019271, 2014237, 2011835
PEN = ('PenetrationAtMinRange', 'PenetrationAtGroundRange')


def apply(t, g, ok, rec):
    units, weapons, ammo = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']
    for uid, name in ((ARROWS, 'Whistling Arrows'), (LEOPARDS, 'Mountain Leopards'),
                      (PCL09, 'PCL-09'), (PCL181, 'PCL-181'), (HQ11, 'HQ-11')):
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
    # Build 27085931 derives the trait from the manual flag, loft >= 30 or positive overfly.
    ok(not a['TopArmorAttack'] and a['LoftAngle'] == 36 and a['OverflyHeight'] == 0
       and a['IsTopArmorArmorAttack'], 'QN-202 derived trait before')
    g.put('WeaponAmmunitionsJson', row['Id'], {'Quantity': 12})
    g.put('AmmunitionsJson', MISSILE, {'SupplyCost': 75.0, 'LoftAngle': 29, 'IsTopArmorArmorAttack': False})
    ok(row['Quantity'] == 12 and a['SupplyCost'] == 75 and a['TargetType'] == 3
       and not (a['TopArmorAttack'] or a['LoftAngle'] >= 30 or a['OverflyHeight'] > 0
                or a['IsTopArmorArmorAttack']), 'QN-202 final supply, targeting and trait')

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

    for uid, old, new in ((HQ11, 115, 130), (PCL181, 175, 240)):
        ok(units[uid]['Cost'] == old, ('base price before', uid, old))
        g.put('Units', uid, {'Cost': new})
        ok(units[uid]['Cost'] == new, ('base price after', uid, new))

    # The base profiles match. Let each loadout inherit the base without editing shared armor.
    def profile(uid):
        base, = g.rows('UnitArmorsJson', uid)
        return {k: v for k, v in t['ArmorsJson'][base['ArmorId']].items() if k not in ('Id', 'Name')}

    ok(profile(PCL181) == profile(PCL09), 'PCL-181 and PCL-09 base armor')
    mods = {m['Id'] for m in g.rows('ModificationsJson', PCL181)}
    options = [o for o in t['OptionsJson'].values() if o and o['ModificationId'] in mods]
    ok({o['Id']: o['ArmorId'] for o in options} == {31020: 180, 31021: 258}, 'PCL-181 overrides')
    for o in options:
        g.put('OptionsJson', o['Id'], {'ArmorId': 0})
    smoke, = [r for r in g.rows('UnitAbilitiesJson', PCL181) if r['AbilityId'] == 5]
    g.remove('UnitAbilitiesJson', smoke['Id'])
    ok(all(r['AbilityId'] != 5 for r in g.rows('UnitAbilitiesJson', PCL181))
       and all(o['ArmorId'] == 0 and 5 not in (o['Ability1Id'], o['Ability2Id'], o['Ability3Id'])
               for o in options), 'PCL-181 both loadouts inherit base armor and have no smoke')
    rec['pla_balance_1215'] = dict(qts_pen=30, qn_count=12, qn_supply=75, qn_loft=29,
                                   leopards_weapon=QJB, hq11=130, pcl181=240,
                                   pcl181_armor='PCL-09', pcl181_smoke=False)
    return rec['pla_balance_1215']
