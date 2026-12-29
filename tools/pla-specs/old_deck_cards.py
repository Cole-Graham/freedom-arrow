"""Old deck cards: a card saved in the base game keeps the numbers of its loadout options. This mod moved some of them to units of their own (M8 AGS with 120 mm -> M8 Thunderbolt)
and removed others. Lateralus 28 Dec 2026, thread 1580640410185764885, after a player went into battle with an M8 AGS without any weapon: "What should we do to prevent this?" / "yes ok".
moved(): the options that are on another unit today, for deck-migration.json. The game reads it (offline-mod/LocalSkirmish.cs takes the option off the old card, DeckConvert.cs turns the card
into the new unit). It is made from the tables in every build, so a new split needs no second list.
check(): every option of the base game on every unit, so also every card of the two default decks, leaves a unit with a weapon. On the final tables."""
import json


def _vanilla(folder, tab):
    return {r['Id']: r for r in json.loads((folder / (tab + '.json')).read_text())}


def _live(rows):
    return {i: r for i, r in rows.items() if r}


def moved(t, vanilla, ok):
    vo, vm = _vanilla(vanilla, 'OptionsJson'), _vanilla(vanilla, 'ModificationsJson')
    o, m, u = _live(t['OptionsJson']), _live(t['ModificationsJson']), _live(t['Units'])
    out, reused = {}, []
    for i, old in vo.items():
        now, slot = o.get(i), vm.get(old['ModificationId'])
        if not now or not slot or now['ModificationId'] not in m:
            continue
        unit = m[now['ModificationId']]['UnitId']
        if unit == slot['UnitId'] or slot['UnitId'] not in u:
            continue
        if now['UIName'] != old['UIName']:
            reused.append((i, old['UIName'], now['UIName'], u[unit]['Name']))
        out[str(i)] = slot['UnitId']
    ok(not reused, ('an option number of the base game is used for something else on another unit; old decks would turn into that unit', reused))
    return out


def _armed(t, unit, chosen):
    """The unit has a weapon with these options: on a turret no option controls, or on a turret of a chosen option, their child turrets included."""
    tur, mods = t['turrets'], t['mods'].get(unit, [])
    controlled = {x for m in mods for o in t['options'].get(m, []) for x in t['slots'](o)}
    on = {x for x in t['on'].get(unit, ()) if x not in controlled} | {x for o in chosen for x in t['slots'](o)}

    def shown(x):
        parent = (tur.get(x) or {}).get('ParentTurretId')
        return x in on and (not parent or shown(parent))
    return any(shown(x) and t['weapons'].get(x) for x in on)


def _index(units, options, mods, turrets, turret_units, turret_weapons):
    d = {'turrets': turrets, 'units': units, 'mods': {}, 'options': {}, 'on': {}, 'weapons': {}}
    for i, m in mods.items():
        d['mods'].setdefault(m['UnitId'], []).append(i)
    for o in options.values():
        d['options'].setdefault(o['ModificationId'], []).append(o)
    for r in turret_units.values():
        d['on'].setdefault(r['UnitId'], set()).add(r['TurretId'])
    for r in turret_weapons.values():
        d['weapons'].setdefault(r['TurretId'], []).append(r['WeaponId'])
    d['slots'] = lambda o: [o[k] for k in o if k.startswith('Turret') and k.endswith('Id') and o[k]]
    return d


def _standard(d, unit, chosen=()):
    """The options of a card after DeckLoadout.Fill: what is chosen, and the standard option in every other category."""
    have = {o['ModificationId'] for o in chosen}
    return list(chosen) + [min(d['options'][m], key=lambda o: (not o.get('IsDefault'), o.get('Order') or 0, o['Id'])) for m in d['mods'].get(unit, []) if m not in have and d['options'].get(m)]


TABS = ('Units', 'OptionsJson', 'ModificationsJson', 'TurretsJson', 'TurretUnitsJson', 'TurretWeaponsJson')


def check(t, vanilla, ok):
    now, old = _index(*(_live(t[x]) for x in TABS)), _index(*(_vanilla(vanilla, x) for x in TABS))
    cur, bad, n = _live(t['OptionsJson']), {}, 0
    for unit, mods in old['mods'].items():
        if unit not in now['units']:
            continue
        for m in mods:
            for o in old['options'].get(m, []):
                if o.get('ReplaceUnitId') or not _armed(old, unit, _standard(old, unit, [o])):
                    continue   # another unit's loadout, or a card without a weapon in the base game too
                n += 1
                keep = cur.get(o['Id'])
                keep = [keep] if keep and keep['ModificationId'] in now['mods'].get(unit, []) else []
                if not _armed(now, unit, _standard(now, unit, keep)):
                    bad.setdefault(now['units'][unit]['Name'], []).append((o['Id'], o['UIName']))
    ok(not bad, ('a card from a base-game deck has no weapon in this build', bad))
    return n
