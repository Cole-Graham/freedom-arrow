"""Every unit card of ours also has the picture for the unit panel at the bottom of the battle screen (Lateralus 28 Dec 2026, thread 1580640410185764885: "make sure that for all the
new unit cards Osama is doing, the in-game bottom UI section versions are being done as well"). The runtime makes both versions, the grey cut-out and the colour oval for mouse-over, from
the card picture and its cut-out <card>.mask.png (CardArt.cs, docs/engine/unit-card-art.md). Without the cut-out the panel shows the whole rectangle and no change on mouse-over.
check(): every unit and loadout option with a picture of ours has the picture and the cut-out in runtime-qa/icons. On the final tables."""
import re
from pathlib import Path
QA = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa'
NO_CUTOUT = {'FA_BLACK_EAGLE-Portrait.png'}   # its card is a crop of a larger screenshot (CardIcons.cs)


def check(t, ok):
    files = dict(re.findall(r'\("(FA_[^"]+?-Portrait)","([^"]+)"\)', (QA / 'CardIcons.cs').read_text(encoding='utf-8')))
    used = {}
    for tab, field, name in (('Units', 'PortraitFileName', 'HUDName'), ('OptionsJson', 'PortraitOverride', 'Name')):
        for r in t[tab].values():
            if r and (r.get(field) or '').startswith('FA_'):
                used.setdefault(r[field], []).append(r.get(name))
    bad = {}
    for card, who in used.items():
        f = card + '.jpg' if card.startswith('FA_FOC_') else card + '.png' if card.startswith('FA_EU_INF_') else files.get(card)
        if not f or not (QA / 'icons' / f).is_file():
            bad[card] = ('no picture', who[:3])
        elif f not in NO_CUTOUT and not (QA / 'icons' / (f.rsplit('.', 1)[0] + '.mask.png')).is_file():
            bad[card] = ('no cut-out (.mask.png) for the battle panel', who[:3])
    ok(used and not bad, ('unit card without its battle panel version; see tools/cards/README.md step 4', bad))
    return len(used)
