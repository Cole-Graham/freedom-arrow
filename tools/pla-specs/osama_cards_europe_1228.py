"""Unit cards of the European vehicles and aircraft in focolate's style (Osama 28 Dec 2026 17:52 PST, #virgil-fable: "make unit cards for all the european units"). They replace photos of the
American unit each card was copied from. Rendered from our own models by tools/cards (README there); pictures FA_FOC_<unit id>-Portrait.jpg, the prefix CardIcons.cs loads on demand.
- PICTURES: number in the picture's name -> the units that show it. Units with the same model share one picture (tools/native-models/native_hook.py MODEL_OF).
  The two Rafale variants show focolate's card of the Rafale C (1404).
- A unit that shows a model of the base game keeps the game's own picture of that vehicle or aircraft. Squads keep the photo of the unit they were copied from.
check(): no European vehicle or aircraft with a model of ours shows a picture of another vehicle."""
import json, os
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
PICTURES = {int(k): v for k, v in json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'osama_cards_europe_1228.json'), encoding='utf-8')).items()}
EUROPE = 5
# Cards that wait for their picture: unit name -> why. The Tornado GR4 came back on 29 Dec 2026 03:22 (Osama: "add it back to the game", "remove the german sign from it and
# replace it with the RAF roundels"); its card is rendered once the model has its Royal Air Force sheet (V299). Until then it shows the photo of the unit it was copied from.
# The check fails on a name listed here that has its picture, so the line leaves with the wait.
WAITING = {'UK Tornado GR4': 'Royal Air Force sheet first (V299)'}


def apply(t, g, ok, rec):
    U = t['Units']; before = {}
    for pic, names in PICTURES.items():
        addr = f'FA_FOC_{pic}-Portrait'; ok(all(os.path.isfile(os.path.join(ICONS, addr + e)) for e in ('.jpg', '.mask.png')), (addr, 'picture and cut-out in runtime-qa/icons'))
        for i, name in names.items():
            u = U.get(int(i)); ok(u and u['Name'] == name, (i, name, u and u['Name'])); before[u['HUDName']] = u['PortraitFileName']; g.put('Units', int(i), {'PortraitFileName': addr})
    rec['osama_cards_europe_1228'] = {'pictures': len(PICTURES), 'cards': len(before), 'before': before}; return {'pictures': len(PICTURES), 'cards': len(before)}


def check(t, ok, native):
    """native: names of the units that show a model of ours."""
    U = t['Units']; mine = [i for i, u in U.items() if u and u['CountryId'] == EUROPE and u['Type'] != 2 and u.get('DisplayInArmory') and u['Name'] in native]
    bad = sorted((i, U[i]['HUDName'], U[i]['PortraitFileName']) for i in mine if not (U[i]['PortraitFileName'] or '').startswith('FA_'))
    ok({U[i]['Name'] for i, _, _ in bad} == set(WAITING) & {U[i]['Name'] for i in mine}, ('European card on our own model with a photo of another vehicle (or a card in WAITING that has its picture)', bad)); return len(mine)
