"""Tien Kung III (Sky Bow III): the old model back as a second choice under "Unit's Variant" (Osama 30 Dec 2026 18:0x: "Can you bring the old sky bow model back as a different version"; Virgil V542).
Two models of the same launcher: today's with the angular military tractor (Armory m_roc_tk3v2, on the card since Osama's word of 20 December) and the one before it with the Mercedes tractor (m_roc_tk3).
As the base game swaps whole units in this slot (2S43 Malva / 2S44, option field ReplaceUnitId; the Abrams X / M1E3 card is built the same way), so no code: unit 5068, the full copy of the card from the v2 comparison
of 4 December (v2_cards_1204.py), which has no card since the 20th, becomes the variant. Every number of it is the card's, checked below; both choices cost 0.
It waits for its model: until the newest native set has unit 5068 with a model of its own nothing is changed here (new-assets-1228/NEXT-SET.txt, item 34)."""
import json, sys
from pathlib import Path
CARD, OTHER = 'ROC Tien Kung III', 'ROC Tien Kung III v2'
NAMES = ('Military Truck', 'Commercial Truck')   # the two buttons: today's model, the old one. PROPOSALS, Virgil decides
HUD = 'Tien Kung III (Commercial)'   # the variant's name in battle: no two units share one
SLOT = {'Name': 'UnitVariant ROC Tien Kung III', 'Type': 7, 'UIName': 'Custom_Slot_Unit_variant', 'ThumbnailFileName': None, 'Order': 0}
LOOK = {CARD: ('FA_PLA_VEH_ROC_TK3V2', 'FA_ROC_VEH_TK3V2-Portrait', 'FA_PLA_LOADOUT_TK3V2'), OTHER: ('FA_PLA_VEH_ROC_TK3', 'FA_ROC_VEH_TK3-Portrait', 'FA_PLA_LOADOUT_TK3')}   # card icon, photo, button; the card showed the old truck's until now
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')
FREE = {'Id', 'Name', 'HUDName', 'ModelFileName', 'ThumbnailFileName', 'PortraitFileName', 'IsUnitModification'}   # everything else of the two rows must be the same


def ready():
    sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'native-models')); import native_hook
    return OTHER in json.loads((native_hook.newest_set() / 'native-map.json').read_text())['units']


def apply(t, g, ok, rec, dev, go=None):
    if not dev: return {'skipped': 'ROC is dev only'}
    if not (ready() if go is None else go): return {'waits': 'no native model for ' + OTHER}
    U, M, O = t['Units'], t['ModificationsJson'], t['OptionsJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    (a,), (b,) = ([i for i, u in U.items() if u and u.get('Name') == n] for n in (CARD, OTHER))
    bare = lambda tab, u: sorted(json.dumps({k: v for k, v in r.items() if k not in ('Id', 'UnitId')}, sort_keys=True) for r in rows(tab, UnitId=u))
    same = lambda: {k: v for k, v in U[a].items() if k not in FREE} == {k: v for k, v in U[b].items() if k not in FREE} and all(bare(tab, a) == bare(tab, b) for tab in LINKS)
    ok(same(), ('both variants have the same numbers', [tab for tab in LINKS if bare(tab, a) != bare(tab, b)]))
    ok(not rows('ModificationsJson', UnitId=a) and not rows('ModificationsJson', UnitId=b) and not rows('SpecializationAvailabilitiesJson', UnitId=b) and len(rows('SpecializationAvailabilitiesJson', UnitId=a)) == 1, 'one card, no slot yet')
    for u in (a, b): icon, photo, _ = LOOK[U[u]['Name']]; g.put('Units', u, {'ThumbnailFileName': icon, 'PortraitFileName': photo})
    ok(not any(u and u.get('HUDName') == HUD for u in U.values()), 'the name is free'); g.put('Units', b, {'HUDName': HUD, 'IsUnitModification': True})
    like = O[3113]; ok(like['ReplaceUnitId'] == 636 and M[like['ModificationId']]['UIName'] == SLOT['UIName'] and M[like['ModificationId']]['Type'] == 7, 'the 2S43 Malva unit variant slot is the pattern')
    slot = g.add('ModificationsJson', M[like['ModificationId']], {'UnitId': a, **SLOT})
    for n, u in enumerate((a, b)):
        icon, _, button = LOOK[U[u]['Name']]
        g.add('OptionsJson', like, {'ModificationId': slot, 'Name': f'UnitVariant ROC Tien Kung III {NAMES[n]}', 'UIName': NAMES[n], 'ReplaceUnitName': U[u]['HUDName'], 'ReplaceUnitId': u, 'Cost': 0, 'Order': n, 'IsDefault': n == 0,
                                    'OptionPicture': button, 'ThumbnailOverride': icon})
    opts = rows('OptionsJson', ModificationId=slot)
    ok([(o['ReplaceUnitId'], o['Cost'], bool(o['IsDefault'])) for o in opts] == [(a, 0, True), (b, 0, False)] and not any(o[k] for o in opts for k in ('Turret0Id', 'ArmorId', 'MobilityId', 'MainSensorId', 'Ability1Id')) and same() and U[a]['Cost'] == U[b]['Cost'],
       ('Tien Kung III, two trucks at one price', opts))
    out = {'card': a, 'variant_unit': b, 'slot': slot, 'options': [(o['Id'], o['UIName'], o['ReplaceUnitId']) for o in opts], 'cost': U[a]['Cost']}
    rec['osama_skybow_1230'] = out
    return out
