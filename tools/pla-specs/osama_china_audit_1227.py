"""Two fixes from the China audit (Osama 27 Dec 2026 19:52 PST, Virgil's channel):
- "1, fix that": ZTL-11 (938) HEAT armor on the sides 100 -> 40. The tank pass of 30 Nov lowered its front from 200 to 60 and left the sides, so they were stronger
  than the front, the only vehicle in the game like that. 60 / 40 is the Stryker MGS, the vehicle it is matched to.
- "we should not have test ammo anywhere": every weapon and round name with "(test)", "test missile" or "(analog)" gets its plain name, the ones no card uses too.
  The nuclear round of the DF-31A keeps its name; its launcher said "conventional test missile". No number changes.
check() runs on the final tables of every build: no weapon or round in play has test wording in its name, so it cannot come back."""
import re
ZTL11, ZTL11_ARMOR = 938, 2009657
ROUNDS = {2004001: ('QBU-191 ammo (test)', '5.8 mm ammunition'), 2004003: ('QLU-11 ammo (test)', '35 mm grenade'), 2004005: ('QTS-11 ammo (test)', '5.8 mm ammunition'),
          2004007: ('QTS-11 grenade launcher ammo (test)', '20 mm grenade'), 2019271: ('QTS-11 grenade launcher ammo (test)', '20 mm grenade'),
          2010351: ('DF-17 conventional test missile ammunition', 'DF-17 missile'), 2010363: ('DF-15 conventional test missile ammunition', 'DF-15 missile'),
          2010375: ('DF-21 conventional test missile ammunition', 'DF-21 missile'), 2010387: ('DF-21D conventional test missile ammunition', 'DF-21D missile'),
          2011519: ('PL-2 short-range missile (analog) ammunition', 'PL-2'), 2011921: ('DZT-98 thermobaric (analog)', 'DZT-98 thermobaric'),
          2016058: ('DZT-98 thermobaric (analog)', 'DZT-98 thermobaric')}
WEAPONS = {2010347: ('DF-17 conventional test missile', 'DF-17'), 2010359: ('DF-15 conventional test missile', 'DF-15'), 2010371: ('DF-21 conventional test missile', 'DF-21'),
           2010383: ('DF-21D conventional test missile', 'DF-21D'), 2010395: ('DF-31A conventional test missile', 'DF-31A'), 2011515: ('PL-2 short-range missile (analog)', 'PL-2')}
WORDS = re.compile(r'\btest\b|\(analog\)', re.I)


def apply(t, g, ok, rec):
    U, AR = t['Units'], t['ArmorsJson']
    a = AR[ZTL11_ARMOR]
    ok(U[ZTL11]['HUDName'] == 'ZTL-11' and [r['UnitId'] for r in t['UnitArmorsJson'].values() if r and r['ArmorId'] == ZTL11_ARMOR] == [ZTL11], 'ZTL-11 has its own armor row')
    ok((a['HeatArmorFront'], a['HeatArmorSides'], a['KinArmorFront'], a['KinArmorSides']) == (60, 100, 60, 30), ('ZTL-11 armor before', a['HeatArmorFront'], a['HeatArmorSides']))
    g.put('ArmorsJson', ZTL11_ARMOR, {'HeatArmorSides': 40})
    ok(a['HeatArmorFront'] > a['HeatArmorSides'] > a['HeatArmorRear'] > a['HeatArmorTop'], 'ZTL-11: front, sides, rear, top in that order')
    for tab, names in (('AmmunitionsJson', ROUNDS), ('WeaponsJson', WEAPONS)):
        for i, (old, new) in names.items():
            ok(t[tab][i]['HUDName'] == old, (tab, i, t[tab][i]['HUDName'], old)); g.put(tab, i, {'HUDName': new})
        left = sorted(str(r['HUDName']) for r in t[tab].values() if r and WORDS.search(str(r.get('HUDName') or '')))
        ok(not left, (tab, 'test wording left', left))
    rec['osama_china_audit_1227'] = {'ZTL-11 HEAT sides': [100, 40], 'names': len(ROUNDS) + len(WEAPONS)}
    return rec['osama_china_audit_1227']


def check(t, ok):
    cards = {r['UnitId'] for tab in ('SpecializationAvailabilitiesJson', 'TransportAvailabilitiesJson') for r in t[tab].values() if r}
    bad = sorted({(t['Units'][r['UnitId']]['HUDName'].strip(), n) for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in cards
                  for n in (t['WeaponsJson'][r['WeaponId']]['HUDName'], t['AmmunitionsJson'][r['AmmunitionId']]['HUDName']) if WORDS.search(str(n or ''))})
    ok(not bad, ('test wording on a card', bad))
    return len(cards)
