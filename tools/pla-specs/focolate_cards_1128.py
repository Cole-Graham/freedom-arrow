"""focolate's coloured unit cards (focolate 28 Nov 2026 09:4x PST, thread 1575040931457929327: "I made some colored unit cards ... let him decide";
Osama 28 Nov 18:0x, thread "blue dragons": "can you show me and implement them into the game"). 172 pictures, one per unit id (focolate_cards_1128.json:
id -> HUDName when made, 0.9.7), made in the indoor hangar at night like vanilla. Images: mod/source/runtime-qa/icons/FA_FOC_<id>-Portrait.jpg
(816x550 JPEG, work/focolate-cards-1128), loaded by CardIcons.cs only when a card asks for them. Sets PortraitFileName on the card and on its own
loadout rows (Name = card name + ' ...', unless that row has its own picture here), as card_portraits_1124.py. Units that already have an FA-made picture (PortraitFileName FA_...) keep it."""
import os, json
HERE = os.path.dirname(os.path.abspath(__file__))
ICONS = os.path.join(HERE, '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
CARDS = {int(k): v for k, v in json.load(open(os.path.join(HERE, 'focolate_cards_1128.json'))).items()}


def apply(t, g, ok, rec):
    U = t['Units']; done, kept, renamed = {}, {}, {}
    for i, name in sorted(CARDS.items()):
        addr = f'FA_FOC_{i}-Portrait'
        ok(os.path.isfile(os.path.join(ICONS, addr + '.jpg')), addr + '.jpg in runtime-qa/icons')
        u = U.get(i); ok(u is not None, (i, name, 'unit exists'))
        if (u.get('HUDName') or '').replace('/', '_') != name: renamed[i] = (name, u.get('HUDName'))
        if (u.get('PortraitFileName') or '').startswith('FA_') and not u['PortraitFileName'].startswith('FA_FOC_'): kept[i] = (u.get('HUDName'), u['PortraitFileName']); continue
        card = u['Name']
        def own_row(j, v):   # a loadout row of this card that has no picture of its own here and no FA-made picture
            n = v.get('Name') or ''; p = v.get('PortraitFileName') or ''
            return (j not in CARDS and n.startswith(card + ' ') and '(old' not in n and 'Catalogue' not in n
                    and not (p.startswith('FA_') and not p.startswith('FA_FOC_')))
        ids = sorted(j for j, v in U.items() if v and (j == i or own_row(j, v)))
        for j in ids: g.put('Units', j, {'PortraitFileName': addr})
        done[i] = ids
    ok(all(U[j]['PortraitFileName'] == f'FA_FOC_{i}-Portrait' for i, ids in done.items() for j in ids), 'portraits set')
    rec['focolate_cards_1128'] = {'cards': len(done), 'rows': sum(len(v) for v in done.values()), 'kept_fa_picture': kept, 'renamed_since_0_9_7': renamed}
    print('FOCOLATE CARDS', len(done), 'cards,', sum(len(v) for v in done.values()), 'rows; kept FA pictures', kept, '; renamed', renamed)
