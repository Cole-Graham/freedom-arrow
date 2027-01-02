"""Navy SEALs, USMC recon (Osama 31 Dec 2026 22:14 and 22:15 PST, thread 1567745029781454889: "I want to make a Navy Seals unit for USMC recon. They use the Shorty sig spear as shown in the images, it's a sig
spear that has 0.65 dps. Navy Seals 6 man, MTL-30, and then we need a 3rd weapon, what do you recommend? make the unit (it does NOT go to live until we ok it, stays in dev)"; "we want a futuristic weapon").
Dev builds only: on dev-only-units.json.
- Sig Spear Shorty (spear_shorty_1126.py, an M7 Spear): its own copy of the M7's round with 3.0 damage for 1.5. 30 shots in 29 x 4.0 + 4.0 s = 0.25 a second, so 0.75 a second for 0.375. Range, penetration and rate are the M7's.
- 1 Jan 2027 16:50: "remove the pike", "sig spear shorty make it 0.75 dps", "should be called assaulter k", "also suppressed": no third weapon, 3.0 damage a shot, the name Assaulter K, and the game's Silent mark (its sound was a suppressed one already).
- 17:00: "M250A1 Navy seals get 2x of these and it's the M250 but 1.3 dps. same icon as the m250 but shorter barrel": a copy of the M250 LMG with a round of its own, 2.687 damage for 2.25: 30 shots in 29 x 2.0 + 4.0 s. 17:03: "actually only give them 1 mg and we'll see their dps after": one of the six carries it: four rifles, one M250A1, one MTL-30.
- 17:13, in #virgil: "the navy seals other loadout is hte HICAR, its a HK-416 D10RS with 10-20mm penetration" (Virgil V1018): a second loadout, +0 points: the four rifles become the HICAR, a copy of the HK 416 D10RS with its own copy of the round, penetration 20 near and 10 at full range for 15 and 7.
  Damage, rate, 400 m, Silent and CQC are the D10RS's. M250A1, MTL-30 and everything else of the card stay. The second row is a loadout of the first (IsUnitModification, no place in a deck of its own), as Force Recon CQC of Force Recon.
- The Pike's rows stay for Korea's Special Warfare Team (pacific_infantry_1230.py): Pike, Raytheon's laser guided 40 mm missile fired from an M320. Every number is the QN-202's, ours of the same kind (1,300 m, 7 damage, 70 mm); in his hands the M320.
- Six men with the base game's rows of such a squad: armour 10 and 30 HP (Force Recon CQC), stealth 2.5, optics and rides of Force Recon, on foot + airdrop + amphibious (PDSS).
- 80 points, MY PROPOSAL: Green Berets 55 with four men and one MTL-30, Rangers RRC 65 and STT 75 with six. Bodies: the Green Berets'.
Pictures: the card is painted in the game's style (tools/cards/README.md), no photo behind it but his of the rifle; on land since 1 Jan 2027 17:05 ("it doesn't make sense that they're in the water"), with the straight 6.8 mm magazine of his photo ("right now its using an AR style mag not a ngsw mag") and the M250A1 in the man on the right; the icon is their trident, the Special Warfare insignia (1 Jan 2027, tools/icons-src/make_navy_seals.py); the Pike is drawn after Raytheon's photo of the missile and the M320's, both to scale."""
from pathlib import Path
from unit_status import DEV_ONLY
ICONS = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa/icons'
NAME, LIKE, BERETS, CQC, USMC = 'FA Navy SEALs', 61, 177, 336, 3
SHORTY, M7ROUND, DAMAGE, DPS = 'Rifle Sig Spear Shorty T2', 129, 1.5, .75
M250, M250ROUND, M250DPS, M250PIC = 209, 472, 1.3, 'FA_PLA_WP_M250A1'
MTL30, MTLROUND, QN, QNROUND, AMPHIBIOUS = 365, 273, 2014236, 2014237, 191
HK416, HKROUND, HICARPEN, HICARPIC, SQUADSLOT = 210, 469, (20., 10.), 'FA_PLA_WP_HICAR', 401
COST, CARDS, QTY = 80, 4, {'shorty': 160, 'hicar': 160, 'mtl': 100, 'lmg': 200}
MEN = [('GreenBerets_Rifle1', 'shorty', None, 4), ('GreenBerets_Rifle2', 'mtl', None, 2), ('GreenBerets_Rifle3', 'shorty', None, 1), ('GreenBerets_Rifle4', 'lmg', None, 3), ('GreenBerets_Rifle1', 'shorty', None, 4), ('GreenBerets_Rifle3', 'shorty', None, 3)]
PIC, CARD, ICON = 'FA_PLA_WP_PIKE', 'FA_EU_INF_US_SEALS-Portrait', 'FA_PLA_INF_NAVY_SEALS'


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, W, A, AR = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'ArmorsJson')); of = lambda tab, u: [r for r in t[tab].values() if r and r['UnitId'] == u]
    (shorty,) = [i for i, w in W.items() if w and w['Name'] == SHORTY]; w = W[shorty]
    ok(NAME in DEV_ONLY and not any(u and NAME in (u['Name'], 'FA ' + str(u['HUDName']).strip()) for u in U.values()) and not any(r and shorty in (r.get('PrimaryWeaponId'), r.get('SpecialWeaponId')) for r in t['SquadMembersJson'].values()), 'Navy SEALs: on the dev-only list, new name, nobody carries the Shorty yet')
    ok((U[LIKE]['HUDName'], U[BERETS]['HUDName'], U[CQC]['HUDName'], W[MTL30]['HUDName'], W[QN]['HUDName'], A[M7ROUND]['Damage']) == ('Force Recon', 'Green Berets', 'Force Recon CQC', 'MTL-30', 'QN-202', DAMAGE), 'Navy SEALs: the rows they are made from')
    rate = w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin']); round_ = g.add('AmmunitionsJson', A[M7ROUND], {'Name': 'FA Sig Spear Shorty 6.8x51', 'Damage': round(DPS / rate, 3)}); ok(abs(rate * A[round_]['Damage'] - DPS) < 1e-6 and A[M7ROUND]['Damage'] == DAMAGE, ('Shorty 0.75 a second, the M7 as before', rate)); g.put('WeaponsJson', shorty, {'HUDName': 'Assaulter K', 'Silent': True})
    pic = [(ICONS / f'{PIC}{x}.png').is_file() for x in ('', '_OUTLINE', '_SMALL', '_OUTLINE_SMALL')]; ok(all(pic) or not any(pic), ('all four files of the Pike picture', pic))
    missile = g.add('AmmunitionsJson', A[QNROUND], {'Name': 'FA Pike', 'HUDName': 'Pike'}); pike = g.add('WeaponsJson', W[QN], {'Name': 'FA Pike', 'HUDName': 'Pike', 'HUDIcon': PIC if all(pic) else W[533]['HUDIcon'], 'ModelFileName': W[533]['ModelFileName'], 'AudioPreset': 'WEAPON_SOUND_PRESET_GENERIC_ATGM_US'})
    ok(W[533]['HUDName'] == 'M320' and any(x and x['AudioPreset'] == W[pike]['AudioPreset'] and x['Id'] != pike for x in W.values()) and {k for k in W[QN] if W[QN][k] != W[pike][k]} <= {'Id', 'Name', 'HUDName', 'HUDIcon', 'ModelFileName', 'AudioPreset'} and {k for k in A[QNROUND] if A[QNROUND][k] != A[missile][k]} == {'Id', 'Name', 'HUDName'}, 'Pike: every number of the QN-202')
    lw = W[M250]; lrate = lw['MagazineSize'] / ((lw['MagazineSize'] - 1) * lw['TimeBetweenBurstsMin'] + lw['MagazineReloadTimeMin']); ok(lw['HUDName'] == 'M250 LMG' and A[M250ROUND]['Damage'] == 2.25 and all((ICONS / f'{M250PIC}{x}.png').is_file() for x in ('', '_OUTLINE', '_SMALL', '_OUTLINE_SMALL')), 'the M250 and the four files of the M250A1 picture')
    lmg = g.add('WeaponsJson', lw, {'Name': 'FA M250A1', 'HUDName': 'M250A1', 'HUDIcon': M250PIC}); lround = g.add('AmmunitionsJson', A[M250ROUND], {'Name': 'FA M250A1 6.8x51', 'Damage': round(M250DPS / lrate, 3)}); ok(abs(lrate * A[lround]['Damage'] - M250DPS) < 1e-3, ('M250A1 1.3 a second', lrate))
    hk, hr = W[HK416], A[HKROUND]; was = (dict(hk), dict(hr)); hpic = all((ICONS / f'{HICARPIC}{x}.png').is_file() for x in ('', '_OUTLINE', '_SMALL', '_OUTLINE_SMALL'))
    ok((hk['HUDName'], hk['Silent'], hk['CQC'], hr['Damage'], hr['PenetrationAtMinRange'], hr['PenetrationAtGroundRange'], hr['GroundRange'], hr['HUDName']) == ('HK 416 D10RS', True, True, 3.1, 15., 7., 200., '5.56x45mm'), 'the D10RS and its round')
    hicar = g.add('WeaponsJson', hk, {'Name': 'FA HICAR', 'HUDName': 'HICAR', **({'HUDIcon': HICARPIC} if hpic else {})}); hround = g.add('AmmunitionsJson', hr, {'Name': 'FA HICAR 5.56x45', 'PenetrationAtMinRange': HICARPEN[0], 'PenetrationAtGroundRange': HICARPEN[1]})
    ok((dict(W[HK416]), dict(A[HKROUND])) == was and {k for k in hk if hk[k] != W[hicar][k]} <= {'Id', 'Name', 'HUDName', 'HUDIcon'} and {k for k in hr if hr[k] != A[hround][k]} == {'Id', 'Name', 'PenetrationAtMinRange', 'PenetrationAtGroundRange'}, 'HICAR: the D10RS in all but penetration; the D10RS as before')
    gun = {'shorty': (shorty, round_), 'hicar': (hicar, hround), 'lmg': (lmg, lround), 'mtl': (MTL30, MTLROUND)}; card = (ICONS / f'{CARD}.png').is_file(); ok((ICONS / f'{ICON}.png').is_file(), 'an icon of their own: no two units share one (Osama 31 Dec 2026)')
    u = g.add('Units', U[LIKE], {'Name': NAME, 'HUDName': 'Navy SEALs', 'Cost': COST, 'ThumbnailFileName': ICON, 'ContentMembership': -1, **({'PortraitFileName': CARD} if card else {'PortraitFileName': U[BERETS]['PortraitFileName']})})
    armour = of('UnitArmorsJson', CQC)[0]; a = AR[armour['ArmorId']]; ok((a['ArmorValue'], a['MaxHealthPoints'], len(MEN)) == (10, 30, 6), ('armour 10, 5 HP a man', a['Name'])); second = g.add('Units', U[u], {'Name': NAME + ' HICAR', 'HUDName': 'Navy SEALs HICAR', 'IsUnitModification': True})
    for x in (u, second): g.add('UnitArmorsJson', armour, {'UnitId': x})
    move = of('UnitPropulsionsJson', LIKE)[0]; m = t['MobilityJson'][AMPHIBIOUS]; ok(m['IsAmphibious'] and m['IsAirDroppable'] and m['MaxCrossCountrySpeed'] == t['MobilityJson'][move['MobilityId']]['MaxCrossCountrySpeed'], 'swims and jumps, no faster on land'); [g.add('UnitPropulsionsJson', move, {'UnitId': x, 'MobilityId': AMPHIBIOUS}) for x in (u, second)]
    for tab in ('SensorUnitsJson', 'UnitAbilitiesJson'):
        for r in of(tab, LIKE): [g.add(tab, r, {'UnitId': x}) for x in (u, second)]
    member, sw, wa = of('SquadMembersJson', LIKE)[0], of('SquadWeaponsJson', LIKE)[0], of('WeaponAmmunitionsJson', LIKE)[0]
    for x, rifle in ((u, 'shorty'), (second, 'hicar')):
        for body, main, _, late in MEN: g.add('SquadMembersJson', member, {'UnitId': x, 'ModelFileName': body, 'PrimaryWeaponId': gun[rifle if main == 'shorty' else main][0], 'SpecialWeaponId': 0, 'DeathPriority': late})
        for n, k in enumerate((rifle, 'lmg', 'mtl')): wid, a_ = gun[k]; g.add('SquadWeaponsJson', sw, {'UnitId': x, 'WeaponId': wid, 'Order': n}); g.add('WeaponAmmunitionsJson', wa, {'UnitId': x, 'WeaponId': wid, 'AmmunitionId': a_, 'Order': 0, 'Quantity': QTY[k]})
    M, O = t['ModificationsJson'], t['OptionsJson']; ok(M[SQUADSLOT]['UnitId'] == LIKE and M[SQUADSLOT]['UIName'] == 'Custom_Slot_Squad_loadout', 'the squad loadout slot of Force Recon'); like = next(o for o in O.values() if o and o['ModificationId'] == SQUADSLOT and o['ReplaceUnitId'] == LIKE); slot = g.add('ModificationsJson', M[SQUADSLOT], {'Name': 'Squad Navy SEALs', 'UnitId': u})
    for n, (x, k, name) in enumerate(((u, 'shorty', 'Assaulter K'), (second, 'hicar', 'HICAR'))): g.add('OptionsJson', like, {'ModificationId': slot, 'Name': 'Squad Navy SEALs ' + name, 'UIName': name, 'Order': n, 'IsDefault': n == 0, 'ReplaceUnitId': x, 'Cost': 0, 'OptionPicture': 'FA_PLA_LOADOUT_' + name.replace(' ', '').upper()})
    ok(not U[u].get('IsUnitModification') and not of('SpecializationAvailabilitiesJson', second) and U[second]['Cost'] == COST, 'the HICAR row is no card of its own')
    (home,) = [r for r in of('SpecializationAvailabilitiesJson', LIKE) if r['SpecializationId'] == USMC]; c = g.add('SpecializationAvailabilitiesJson', home, {'UnitId': u, 'MaxAvailabilityXp0': CARDS}); rides = [r for r in list(t['TransportAvailabilitiesJson'].values()) if r and r['SpecializationAvailabilityId'] == home['Id']]
    for r in rides: g.add('TransportAvailabilitiesJson', r, {'SpecializationAvailabilityId': c})
    ok(rides and all(U[r['UnitId']]['InfantrySlots'] >= 6 for r in rides), ('a seat for each man', [U[r['UnitId']]['HUDName'] for r in rides]))
    rec['osama_navy_seals_1231'] = out = {'unit': u, 'card': c, 'cost': COST, 'men': len(MEN), 'shorty': shorty, 'shorty_round': round_, 'hicar': {'unit': second, 'weapon': hicar, 'round': hround, 'own picture': hpic, 'penetration': HICARPEN}, 'pike': pike, 'pike_round': missile, 'own weapon picture': all(pic), 'own card picture': card, 'rides': [U[r['UnitId']]['HUDName'] for r in rides]}; return out
