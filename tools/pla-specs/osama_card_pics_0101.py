"""Big card pictures from our own models in place of the base game's vehicle they were copied from: K21 105, K-SAM Chunma and AS21 Redback (Virgil V856 B, V899, V905). Singapore's Hunter 105 shows the K21 105's model and its Hunter AFV the Redback's, so they show those pictures too. Dev builds only.
Rendered with tools/cards; pictures FA_FOC_<number>-Portrait.jpg with their cut-outs in mod/source/runtime-qa/icons."""
from pathlib import Path
ICONS = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa/icons'
CARDS = {'TEST KR K21 105': 7033, 'SG Hunter 105': 7033, 'KR K-SAM Chunma': 7052, 'TEST KR AS21 Redback': 7032, 'SG Hunter': 7032}   # internal name: number of the picture


def apply(t, g, ok, rec):
    U = t['Units']; out = {}
    for name, n in CARDS.items():
        u, = [i for i, x in U.items() if x and x['Name'] == name]; pic = f'FA_FOC_{n}-Portrait'; ok(all((ICONS / (pic + e)).is_file() for e in ('.jpg', '.mask.png')) and not U[u]['PortraitFileName'].startswith('FA_'), (name, 'picture and cut-out', U[u]['PortraitFileName'])); g.put('Units', u, {'PortraitFileName': pic}); out[name] = pic
    rec['osama_card_pics_0101'] = out; return out
