"""Unit icons of the European vehicles, helicopters and aircraft. Osama 31 Dec 2026, 15:58: "can you send TARS to do the unit ICON of all the euro vehicles?"; 16:50: "IF units are the same from vanilla just use the vanilla unit icon, were only doing
it for vechiles that dont exist in the vanilal game". Drawn by TARS from our full models (#887), looked at one by one by Virgil (V722). Until then 15 units showed the M2A3 Bradley, 12 the F-16 and so on.
osama_euro_icons_1231.json: per card MAKE and SHARES = an icon of our own (a shared one is the same vehicle on two cards), KEEP = the base game's vehicle with its icon, HOLD = a stand-in model, unchanged until it has its own. Options that change the
outline (cage, another gun) carry their own icon; when two of them are chosen the game takes the first one that has an icon (UnitsInfoService.ApplyCurrentMods), so nothing breaks.
Runs on the final tables. check(): every European card that is no squad has an icon that exists, and shows a base-game one only where the list says KEEP or HOLD."""
import json
from pathlib import Path
LIST = json.loads(Path(__file__).with_suffix('.json').read_text())
ICONS = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa/icons'
EUROPE, SQUAD, OWN = 5, 2, 'FA_PLA_VEH_EU_'
whole = lambda stem: (ICONS / f'{stem}.png').exists() and (ICONS / f'{stem}_OUTLINE.png').exists()


def apply(t, g, ok, rec, dev):
    """dev: a release may lack some of the units, a dev build none"""
    U, M, O = t['Units'], t['ModificationsJson'], t['OptionsJson']; by = {u['Name']: i for i, u in U.items() if u}; n = {'changed': 0, 'same': 0, 'options': 0, 'not in this build': []}
    for name, card, kind, was, icon in LIST['cards']:
        if name not in by: n['not in this build'].append(name); continue
        i = by[name]; ok(U[i]['ThumbnailFileName'] == was, (name, 'showed', U[i]['ThumbnailFileName'], 'the list says', was)); ok(not icon.startswith(OWN) or whole(icon), (icon, 'filled and outline'))
        if icon != was: g.put('Units', i, {'ThumbnailFileName': icon})
        n['changed' if icon != was else 'same'] += 1
    for name, slot, option, was, icon in LIST['options']:
        if name not in by: continue
        l = [o for o in O.values() if o and o['UIName'] == option and (m := M.get(o['ModificationId'])) and m['UnitId'] == by[name] and m['UIName'] == slot]
        ok(len(l) == 1 and l[0]['ThumbnailOverride'] == was and whole(icon), (name, slot, option, 'one option with', was, [o['ThumbnailOverride'] for o in l])); g.put('OptionsJson', l[0]['Id'], {'ThumbnailOverride': icon}); n['options'] += 1
    ok(not (dev and n['not in this build']), ('European units of the icon list are missing', n['not in this build']))
    rec['osama_euro_icons_1231'] = n
    return n


def check(t, ok, vanilla):
    """every European card on the final tables -> how many"""
    S = t['SpecializationsJson']; shown = {r['UnitId'] for r in t['SpecializationAvailabilitiesJson'].values() if r and (S.get(r['SpecializationId']) or {}).get('ShowInHangar')}
    game = {u['ThumbnailFileName'] for u in json.loads((Path(vanilla) / 'Units.json').read_text())}; may = {name: icon for name, _, kind, _, icon in LIST['cards'] if kind in ('KEEP', 'HOLD')}; bad = []; n = 0
    for i in shown:
        u = t['Units'].get(i)
        if not u or u['CountryId'] != EUROPE or u['Type'] == SQUAD: continue
        n += 1; icon = u['ThumbnailFileName'] or ''
        if not (whole(icon) if icon.startswith('FA_') else icon in game): bad.append((i, u['HUDName'], icon, 'no such icon'))
        elif not icon.startswith('FA_') and may.get(u['Name']) != icon: bad.append((i, u['HUDName'], icon, 'an icon of the base game that is not KEEP or HOLD in osama_euro_icons_1231.json: a new vehicle needs its own'))
    ok(not bad, ('European unit icons', bad))
    return n
