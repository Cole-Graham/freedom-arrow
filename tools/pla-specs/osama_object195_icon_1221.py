"""Object 195 unit icon (Osama 21 Dec 2026 17:4x PST, thread 1567745029781454889, Arsenal side view: "make the object 195 icon").
The Object 195 (row 'TEST RU Object 195') showed the T-14 label. Its own one, FA_PLA_VEH_RU_OBJ195 (+ _OUTLINE), is drawn from its Arsenal
model m_obj195_static with work/pla-unit-icons-20261114 (sil.py side view, style.py), nose right. ChinaUi registers every FA_PLA_* picture."""
from pathlib import Path
NAME, OLD, NEW = 'TEST RU Object 195', 'RU_T14-Label', 'FA_PLA_VEH_RU_OBJ195'
ICONS = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa/icons'


def apply(t, g, ok, rec):
    U = t['Units']
    (c,) = [i for i, u in U.items() if u and u.get('Name') == NAME]
    ok(U[c]['ThumbnailFileName'] == OLD, (NAME, 'before: the T-14 label', U[c]['ThumbnailFileName']))
    ok(all((ICONS / f'{NEW}{s}.png').is_file() for s in ('', '_OUTLINE')), (NEW, 'fill and outline files'))
    g.put('Units', c, {'ThumbnailFileName': NEW})
    ok(U[c]['ThumbnailFileName'] == NEW, (NAME, 'own icon'))
    rec['osama_object195_icon_1221'] = {'unit': c, 'icon': NEW}
    return rec['osama_object195_icon_1221']
