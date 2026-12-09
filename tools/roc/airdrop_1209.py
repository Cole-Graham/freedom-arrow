"""ROC vehicles without airdrop (Tim Gery 9 Dec 2026 15:1x PST, #roc): "The M41D, CM32, CM33, CM34, and CM34 AACV "Antelope" (Land Sword) have had
their airdrop capability removed". Read as seven cards: M41D, CM-32, CM-33, CM-34, CM-34 AACV, Antelope, Land Sword II.
Airdrop is MobilityJson.IsAirDroppable. A mobility row used only by these cards is set False in place; a row shared with any other unit is
copied first so the other unit keeps it. The 'v2' model-comparison copies of these cards (v2_cards_1204.py) follow them. Runs inside g.scope('roc') after every other ROC row, so no earlier ROC ID moves."""
NAMES = ('ROC M41D', 'ROC CM-32', 'ROC CM-33', 'ROC CM-34', 'ROC CM-34 AACV', 'ROC Antelope', 'ROC Land Sword II')


def apply(t, g, ok, rec):
    U, M, UP = t['Units'], t['MobilityJson'], t['UnitPropulsionsJson']
    us = {u['Name']: i for i, u in U.items() if u and i >= 5000 and u.get('Name') in NAMES}
    ok(set(us) == set(NAMES), ('ROC no-airdrop cards', sorted(set(NAMES) - set(us))))
    us.update({u['Name']: i for i, u in U.items() if u and i >= 5000 and u.get('Name') in {n + ' v2' for n in NAMES}})   # Osama's v2 model-comparison copies match
    ids = set(us.values())
    links = [r for r in UP.values() if r and r['UnitId'] in ids]
    ok(all(any(r['UnitId'] == i for r in links) for i in ids), ('every card has a mobility link', ids))
    out, copies = {}, {}
    for r in sorted(links, key=lambda r: r['Id']):
        m = r['MobilityId']
        before = M[m].get('IsAirDroppable')
        if not before:
            out.setdefault(U[r['UnitId']]['Name'], []).append(f'{m} {M[m]["Name"]}: already no airdrop'); continue
        shared = any(x and x['MobilityId'] == m and x['UnitId'] not in ids for x in UP.values())
        if shared:
            if m not in copies: copies[m] = g.add('MobilityJson', M[m], {'Name': M[m]['Name'] + ' (ROC no airdrop)', 'IsAirDroppable': False})
            g.put('UnitPropulsionsJson', r['Id'], {'MobilityId': copies[m]}); nm = copies[m]
        else:
            g.put('MobilityJson', m, {'IsAirDroppable': False}); nm = m
        kept = sorted({U[x['UnitId']]['Name'] for x in UP.values() if x and x['MobilityId'] == m and x['UnitId'] not in ids})
        out.setdefault(U[r['UnitId']]['Name'], []).append(f'{m} {M[m]["Name"]}: airdrop on -> off' + (f' (own copy {nm}; {kept} keep {m})' if shared else ''))
    ok(all(not M[r['MobilityId']]['IsAirDroppable'] for r in UP.values() if r and r['UnitId'] in ids), ('no-airdrop readback', out))
    rec['roc_airdrop_1209'] = out
    return out
