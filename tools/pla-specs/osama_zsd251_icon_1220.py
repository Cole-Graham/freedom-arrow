"""ZSD-251 unit icon (Osama 20 Dec 2026 22:3x PST, thread 1567745029781454889, Arsenal side view: "can you make a unit icon for the ZSD-251?
right now it uses the ZBD").
The ZSD-251 (row 'PLA Airborne Tracked Carrier') showed the ZBD-251's white silhouette. Its own one, FA_PLA_VEH_ZSD251 (+ _OUTLINE), is drawn
from its Arsenal model m_paranm_static (the base model without missiles) with work/pla-unit-icons-20261114 (sil.py side view, style.py), as
the other China vehicle icons. The battle model was not used: it has no road wheels or tracks. ChinaUi registers every FA_PLA_* picture."""
from pathlib import Path
NAME, OLD, NEW = 'PLA Airborne Tracked Carrier', 'FA_PLA_VEH_ZBD251', 'FA_PLA_VEH_ZSD251'
ICONS = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa/icons'


def apply(t, g, ok, rec):
    U = t['Units']
    (c,) = [i for i, u in U.items() if u and u.get('Name') == NAME]
    ok(U[c]['HUDName'] == 'ZSD-251' and U[c]['ThumbnailFileName'] == OLD, (NAME, 'before: the ZBD-251 icon', U[c]['ThumbnailFileName']))
    ok(all((ICONS / f'{NEW}{s}.png').is_file() for s in ('', '_OUTLINE')), (NEW, 'fill and outline files'))
    g.put('Units', c, {'ThumbnailFileName': NEW})
    ok(U[c]['ThumbnailFileName'] == NEW and sum(1 for u in U.values() if u and u.get('ThumbnailFileName') == NEW) == 1, (NAME, 'own icon'))
    rec['osama_zsd251_icon_1220'] = {'unit': c, 'icon': NEW}
    return rec['osama_zsd251_icon_1220']
