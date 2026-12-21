"""ZTZ-99A: every protection option names its armour, so the ZTZ-99B2 package's 150 / 500 sides no longer stay on the other loadouts.
Osama 20 Dec 2026 17:01 PST (thread 1567745029781454889): "why does the ZTZ-99A now ahave 500 side armor on all variants?"

Cause (game code, BA 1.5.0 build 27471703): UnitsInfoService.ApplyCurrentMods (RVA 0x7E5CD0) sets the unit's CurrentArmor only when one of the
selected options has an Armor (0x7E6896-0x7E68B3); with no such option it leaves CurrentArmor as it is, and LoadUnits.PrepareForMods does not
put the default back. LoadUnits.LoadArmor sets the default once, when the database loads. Vanilla never meets this: in all 127 vanilla
slots that hold an armour option, every option names an armour. Our ZTZ-99A protection slot 2019383 had five options without an armour and
the ZTZ-99B2 package (shawn_ztz99b2_1204.py, 4 Dec) with its own row (sides KE 150 / HEAT 500). After the B2 package was applied to the
unit once in a session (looked at in the Armory, or a deck with a ZTZ-99B2 card loaded), every other ZTZ-99A loadout kept the B2 armour.
The data was right all along (base row 2009063 sides 150 / 200); in the packages of 0.9.14, 0.9.14b and 0.9.15-dev.18 to dev.22.

Fix, the vanilla pattern: the five other options name the unit's default armour row. Values unchanged (Shawn 4 Dec: five packages
150 / 200, ZTZ-99B2 150 / 500).
Check for every unit with a deck card: when any of its options names an armour, one of its slots must name an armour on every option
(then every loadout sets the armour). Runs after every section that adds options, before the release-only sections."""
U99, SLOT, BASE = 904, 2019383, 2009063


def apply(t, g, ok, rec):
    U, O, M, AR, UA, SA = (t[k] for k in ('Units', 'OptionsJson', 'ModificationsJson', 'ArmorsJson', 'UnitArmorsJson', 'SpecializationAvailabilitiesJson'))
    opts = sorted([o for o in O.values() if o and o['ModificationId'] == SLOT], key=lambda o: o['Order'])
    default = [r['ArmorId'] for r in UA.values() if r and r['UnitId'] == U99 and AR[r['ArmorId']].get('IsDefault')]
    ok(U[U99]['HUDName'] == 'ZTZ-99A' and default == [BASE] and (AR[BASE]['KinArmorSides'], AR[BASE]['HeatArmorSides']) == (150, 200),
       ('ZTZ-99A default armour row, sides 150 / 200', default))
    b2 = [o for o in opts if o.get('ArmorId')]
    ok(len(opts) == 6 and len(b2) == 1 and b2[0].get('ReplaceUnitName') == 'ZTZ-99B2' and
       (AR[b2[0]['ArmorId']]['KinArmorSides'], AR[b2[0]['ArmorId']]['HeatArmorSides']) == (150, 500),
       ('before: 6 protection options, only the ZTZ-99B2 package names an armour (150 / 500)', [(o['Id'], o.get('UIName'), o.get('ArmorId')) for o in opts]))
    done = []
    for o in opts:
        if not o.get('ArmorId'):
            g.put('OptionsJson', o['Id'], {'ArmorId': BASE}); done.append((o['Id'], o.get('UIName')))
    ok(len(done) == 5 and all(O[o['Id']]['ArmorId'] for o in opts), ('every ZTZ-99A protection option names an armour', done))

    carded = {r['UnitId'] for r in SA.values() if r}
    slots = {}
    for o in O.values():
        if o: slots.setdefault(o['ModificationId'], []).append(o)
    bad = []
    for uid in sorted(carded):
        mine = [slots.get(m['Id'], []) for m in M.values() if m and m.get('UnitId') == uid]
        if any(o.get('ArmorId') for s in mine for o in s) and not any(s and all(o.get('ArmorId') for o in s) for s in mine):
            bad.append((uid, U[uid].get('HUDName')))
    ok(not bad, ('a unit with a card has an armour option, but no slot where every option names an armour: the armour of one loadout would '
                 'stay on the others (ApplyCurrentMods). Give every option of that slot an ArmorId', bad))
    rec['option_armor_1220'] = {'unit': U99, 'slot': SLOT, 'options_given_default_armour': done, 'default_armour': BASE, 'b2_armour': b2[0]['ArmorId']}
    print('OPTION ARMOUR', rec['option_armor_1220'])
