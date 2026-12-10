"""ROC vehicles without airdrop (Tim Gery 9 Dec 2026 15:1x PST, #roc): "The M41D, CM32, CM33, CM34, and CM34 AACV "Antelope" (Land Sword) have had
their airdrop capability removed". Read as seven cards: M41D, CM-32, CM-33, CM-34, CM-34 AACV, Antelope, Land Sword II.
Tim Gery 10 Dec 02:3x (#roc): "Remove the airdrop capability from the CM32, CM33, CM34, Cheetah 105, and CM34 AACV": + Cheetah 105.
Airdrop is MobilityJson.IsAirDroppable. A card's movement row comes from UnitPropulsions AND from any option with a MobilityId (the armour
options; vanilla Stryker Base 12, Stryker Armored 189, ...), and the option's row wins (docs: truck cargo / HMV3 Cargo, dev.101). The 9 Dec
version changed only the UnitPropulsions rows, so the cards kept the airdroppable vanilla option rows (fixed 10 Dec). Now every row a card
uses either way is set False in place when only these cards use it, or copied (one copy per row, shared by these cards) when any other unit or
option uses it; the links move to the copy. The 'v2' model-comparison copies follow. Runs inside g.scope('roc') after every other ROC row
except speed_1210.py."""
NAMES = ('ROC M41D', 'ROC CM-32', 'ROC CM-33', 'ROC CM-34', 'ROC CM-34 AACV', 'ROC Antelope', 'ROC Land Sword II', 'ROC Cheetah 105')


def links(t, ids):
    """(table, row id, mobility id, unit id) for every movement link of these units: UnitPropulsions rows and options with a MobilityId."""
    U, UP, M, O = t['Units'], t['UnitPropulsionsJson'], t['ModificationsJson'], t['OptionsJson']
    mods = {m['Id']: m['UnitId'] for m in M.values() if m and m['UnitId'] in ids}
    return ([('UnitPropulsionsJson', r['Id'], r['MobilityId'], r['UnitId']) for r in UP.values() if r and r['UnitId'] in ids]
            + [('OptionsJson', o['Id'], o['MobilityId'], mods[o['ModificationId']]) for o in O.values() if o and o['ModificationId'] in mods and o.get('MobilityId')])


def private(g, t, ids, tag, fields):
    """Make every movement row of these units used only by them (copy shared rows once), then set fields. Returns {card: [lines]}."""
    U, MB = t['Units'], t['MobilityJson']
    mine = links(t, ids); keys = {(tb, i) for tb, i, _, _ in mine}
    UP, M, O = t['UnitPropulsionsJson'], t['ModificationsJson'], t['OptionsJson']
    def users(m):   # every link to row m that is not one of ours
        a = [('UnitPropulsionsJson', r['Id']) for r in UP.values() if r and r['MobilityId'] == m]
        b = [('OptionsJson', o['Id']) for o in O.values() if o and o.get('MobilityId') == m]
        return [k for k in a + b if k not in keys]
    out, copies = {}, {}
    for tb, i, m, u in sorted(mine):
        if users(m):
            if m not in copies: copies[m] = g.add('MobilityJson', MB[m], {'Name': MB[m]['Name'] + ' ' + tag})
            g.put(tb, i, {'MobilityId': copies[m]}); nm = copies[m]
        else:
            nm = m
        before = {k: MB[nm][k] for k in fields}
        g.put('MobilityJson', nm, fields)
        out.setdefault(U[u]['Name'], []).append(f"{'option' if tb == 'OptionsJson' else 'base'} {i}: row {m} {MB[m]['Name']}" + (f' -> own copy {nm}' if nm != m else '') + f': {before} -> {fields}')
    for tb, i, _, u in links(t, ids):
        m = (t[tb][i]['MobilityId']); ok_ = all(MB[m][k] == v for k, v in fields.items()) and not users(m)
        assert ok_, (U[u]['Name'], tb, i, m)
    return out


def apply(t, g, ok, rec):
    U = t['Units']
    us = {u['Name']: i for i, u in U.items() if u and i >= 5000 and u.get('Name') in NAMES}
    ok(set(us) == set(NAMES), ('ROC no-airdrop cards', sorted(set(NAMES) - set(us))))
    us.update({u['Name']: i for i, u in U.items() if u and i >= 5000 and u.get('Name') in {n + ' v2' for n in NAMES}})   # Osama's v2 model-comparison copies match
    ids = set(us.values())
    ok(all(any(u == i for _, _, _, u in links(t, ids)) for i in ids), ('every card has a mobility link', ids))
    out = private(g, t, ids, '(ROC no airdrop)', {'IsAirDroppable': False})
    ok(all(not t['MobilityJson'][m]['IsAirDroppable'] for _, _, m, _ in links(t, ids)), ('no-airdrop readback, base and option rows', out))
    rec['roc_airdrop_1209'] = out
    return out
