"""One card where a European vehicle had two. Osama 1 Jan 2027, passed on by Virgil: 02:37 "you can remove the old bulldog, v2 is the new official" (V874); 02:39 "Ajax V2 replaces Ajax" (V875); 02:42 "use stormer v2" (V877); 02:45 "we use the GTK boxer v2" (V880).
The OLD unit stays, with its number, name, card, rides and seats, and the numbers of its slots and options where the v2 has the same choice: saved decks keep what they have. It takes over the v2's choices, turrets, weapons, icon and model; the
v2 row leaves. Dev builds only: the v2 models bring turrets that turn, and no new animation goes to the public line without Osama's word (31 Dec 2026 08:02). Until then a release keeps the old Bulldog; the Ajax and the Stormer are on the dev-only list anyway.
- Bulldog: the v2's card as it stood, 25 points: the plain hull with the M113A3's own armour, bar armour +10 (the M113A3's), Iraq 2007 +25 (the old card's armour: KE 75, HEAT 700). Until 2 Jan 2027 the merge kept the old card's 50 points and its armour as the standard, and the
  plain 25-point look was gone; Osama, 2 Jan, from the dev build: "what happened to the bulldog armor options? Default is bulldog now and there's not baseline transport that's cheap?" (V1154). SAVED DECKS: the old standard had the armour that is Iraq 2007 now, so its option number becomes Iraq 2007
  (25 + 25 = the same 50); the plain hull keeps the number it had on the v2 card. The old bars keep their number and are the v2's: 35 instead of 60, without the 700. Weapons are the v2's: L111A1 on the cupola, GMG, L111A1 on the remote station.
- Ajax: plain, bar armour +10, Iron Fist, engine, L111A1 on the remote station +10. BUSK and BUSK III leave, as on the v2. Stormer and GTK Boxer: same choices on both.
Runs after every section that finds these cards by name. New rows come from a number block of its own (ukone). The models: native_hook.DEV_MODEL_OF.
- Jackal 2 (Virgil V904 5, 1 Jan 2027): one card on the body of November, 40 points, the gun on the ring by choice: L7A2, M2 +10, GMG +10, as its prices stand. The bought HMG card (7209) leaves: the same vehicle, a coarser body, M2 only. The
  three guns are turret models of our own on that body (tools/native-models/parts.json), so each gets a turret row named 'UKP <tag>' with the same gun and numbers; the model comes from native_hook."""
from uk_packs_1229 import SLOTS, _tools
LINKS = ('TurretUnitsJson', 'WeaponAmmunitionsJson', 'UnitArmorsJson')
CARDS = {'UK Bulldog': 'UK Bulldog v2', 'TEST UK Ajax': 'UK Ajax v2', 'TEST UK Stormer HVM': 'UK Stormer HVM v2', 'DE GTK Boxer': 'DE GTK Boxer v2'}   # also native_hook.DEV_MODEL_OF
SAME = {('UK Bulldog', 'Custom_Slot_Armor'): {'Custom_Option_Default': None, 'Iraq 2007': 'Custom_Option_Default'}}   # which old choice a v2 choice carries on, where the names do not say it; None: the v2's row itself moves over, with its number: a new number would move every option made after it, and saved decks hold those
GONE = {('TEST UK Ajax', 'Custom_Option_BUSK'), ('TEST UK Ajax', 'Custom_Option_BUSK3')}


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, AR, O, M = (t[k] for k in ('Units', 'ArmorsJson', 'OptionsJson', 'ModificationsJson')); rows, one = _tools(t, ok); out = {}
    opts = lambda m: sorted(rows('OptionsJson', ModificationId=m), key=lambda o: o['Order'] or 0)
    for keep, new in CARDS.items():
        a, b = one('Units', keep), one('Units', new); cost = U[a]['Cost']; slots = {m['UIName']: m for m in rows('ModificationsJson', UnitId=a)}; ok([(r['SpecializationId'], r['MaxAvailabilityXp0']) for r in rows('SpecializationAvailabilitiesJson', UnitId=a)] == [(r['SpecializationId'], r['MaxAvailabilityXp0']) for r in rows('SpecializationAvailabilitiesJson', UnitId=b)], (keep, 'same spec, same number of cards'))
        icon = U[b]['ThumbnailFileName']
        if keep == 'UK Bulldog':   # the v2's price and kits, as uk_packs_1229.py set them
            m, = [m for m in rows('ModificationsJson', UnitId=b) if m['UIName'] == 'Custom_Slot_Armor']; kits = [(o['UIName'], o['Cost'] or 0) for o in opts(m['Id'])]; iraq = AR[opts(m['Id'])[2]['ArmorId']]; old = AR[[o for o in opts(slots['Custom_Slot_Armor']['Id']) if o['UIName'] == 'Custom_Option_Default'][0]['ArmorId']]
            ok(kits == [('Custom_Option_Default', 0), ('Custom_Option_Cage_armor_smoke', 10), ('Iraq 2007', 25)] and U[b]['Cost'] == 25 and cost == 50 and all(iraq[k] == old[k] for k in old if 'Armor' in k or k == 'MaxHealthPoints'), (keep, 'the v2 card; Iraq 2007 = the old standard, 25 + 25 = 50', U[b]['Cost'], kits)); cost = 25; g.put('Units', a, {'Cost': cost})
        else: ok(U[b]['Cost'] == cost, (keep, 'same price'))
        seen = set()
        for m in rows('ModificationsJson', UnitId=b):
            mine = slots.get(m['UIName']); mid = mine['Id'] if mine else g.add('ModificationsJson', m, {'UnitId': a, 'Name': m['Name'].replace(' v2', '')}); have = {o['UIName']: o for o in opts(mid)}
            for o in opts(m['Id']):
                f = {k: v for k, v in o.items() if k not in ('Id', 'ModificationId', 'Name')}; old = have.get(SAME.get((keep, m['UIName']), {}).get(o['UIName'], o['UIName']))
                if (keep, m['UIName']) in SAME and SAME[keep, m['UIName']].get(o['UIName'], 0) is None: g.put('OptionsJson', o['Id'], {'ModificationId': mid, 'Name': o['Name'].replace(' v2', '')}); seen.add(o['Id']); continue
                if old: g.put('OptionsJson', old['Id'], {**{k: None for k in old if k not in f and k not in ('Id', 'ModificationId', 'Name')}, **f}); seen.add(old['Id'])
                else: seen.add(g.add('OptionsJson', o, {'ModificationId': mid, 'Name': o['Name'].replace(' v2', '')}))
                g.remove('OptionsJson', o['Id'])
            g.remove('ModificationsJson', m['Id'])
        left = [o for m in rows('ModificationsJson', UnitId=a) for o in opts(m['Id']) if o['Id'] not in seen]; ok({(keep, o['UIName']) for o in left} == {x for x in GONE if x[0] == keep}, (keep, 'choices the v2 does not have', [o['UIName'] for o in left]))
        for o in left: g.remove('OptionsJson', o['Id'])
        for tab in LINKS:
            for r in rows(tab, UnitId=a): g.remove(tab, r['Id'])
            for r in rows(tab, UnitId=b): g.put(tab, r['Id'], {'UnitId': a})
        g.put('Units', a, {'ThumbnailFileName': icon, 'PortraitFileName': U[b]['PortraitFileName']})
        for tab in ('UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'SpecializationAvailabilitiesJson', 'TransportAvailabilitiesJson'):
            ok(tab in ('SpecializationAvailabilitiesJson', 'TransportAvailabilitiesJson') or [[v for k, v in r.items() if k not in ('Id', 'UnitId')] for r in rows(tab, UnitId=a)] == [[v for k, v in r.items() if k not in ('Id', 'UnitId')] for r in rows(tab, UnitId=b)], (keep, 'same as the v2', tab))
            for r in rows(tab, UnitId=b): g.remove(tab, r['Id'])
        ok(not any(r and b in (r.get('UnitId'), r.get('ReplaceUnitId')) for tab in t for r in t[tab].values() if isinstance(r, dict)), (new, 'nothing names it any more')); g.remove('Units', b)
        on = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=a)}; used = {o[k] for m in rows('ModificationsJson', UnitId=a) for o in opts(m['Id']) for k in SLOTS if o.get(k)}; ok(used <= on and (keep in ('TEST UK Stormer HVM', 'DE GTK Boxer') or {o['ArmorId'] for m in rows('ModificationsJson', UnitId=a) for o in opts(m['Id']) if o.get('ArmorId')} == {r['ArmorId'] for r in rows('UnitArmorsJson', UnitId=a)}), (keep, 'every choice has its turret and armour'))   # the choices of these two name the Linebacker's and the Stryker's armour rows, the card its own copies of them, as before
        ok(' v2' not in U[a]['HUDName'], U[a]['HUDName']); out[U[a]['HUDName']] = {'unit': a, 'cost': cost, 'gone': b, 'choices': {m['UIName']: [(o['UIName'], o['Cost']) for o in opts(m['Id'])] for m in rows('ModificationsJson', UnitId=a)}}
    rec['uk_one_card_0101'] = out; return out


JACKAL, HMG = 'TEST UK Jackal 2 MWMIK', 'UK Jackal 2 HMG'


def jackal(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, T = t['Units'], t['TurretsJson']; rows, one = _tools(t, ok); a, b = one('Units', JACKAL), one('Units', HMG); m, = rows('ModificationsJson', UnitId=a); opts = sorted(rows('OptionsJson', ModificationId=m['Id']), key=lambda o: o['Order'] or 0)
    ok([(o['UIName'], o['Cost']) for o in opts] == [('L7A2 GPMG', 0), ('Custom_Option_M2_HMG', 10), ('GMG', 10)] and U[a]['Cost'] == 40, (JACKAL, 'three guns, 40 points', [(o['UIName'], o['Cost']) for o in opts]))
    cards = lambda u: [(r['SpecializationId'], r['MaxAvailabilityXp0']) for r in rows('SpecializationAvailabilitiesJson', UnitId=u)]; rides = lambda u: {r['SpecializationAvailabilityId'] for r in rows('TransportAvailabilitiesJson', UnitId=u)}
    ok(cards(a) == cards(b) and rides(b) <= rides(a), (JACKAL, 'same spec and cards, every squad of the second card rides in it')); own = {}
    for r in rows('TurretUnitsJson', UnitId=a):
        x = T[r['TurretId']]; tag = 'jackal_' + x['ModelFileName'].split('/')[-1].lower(); own[r['TurretId']] = n = g.add('TurretsJson', x, {'Name': f'UKP {tag}'}); g.put('TurretUnitsJson', r['Id'], {'TurretId': n})
        for w in rows('TurretWeaponsJson', TurretId=x['Id']): g.add('TurretWeaponsJson', w, {'TurretId': n})
    for o in opts: g.put('OptionsJson', o['Id'], {'Turret0Id': own[o['Turret0Id']]})
    for o in rows('OptionsJson', ModificationId=rows('ModificationsJson', UnitId=b)[0]['Id']): g.remove('OptionsJson', o['Id'])
    for tab in t:
        if tab != 'Units':
            for i in [i for i, r in t[tab].items() if isinstance(r, dict) and r.get('UnitId') == b]: g.remove(tab, i)
    ok(not any(r and b in (r.get('UnitId'), r.get('ReplaceUnitId')) for tab in t for r in t[tab].values() if isinstance(r, dict)), (HMG, 'nothing names it any more')); g.remove('Units', b); g.put('Units', a, {'HUDName': 'Jackal 2'})
    rec['jackal_0101'] = {'unit': a, 'gone': b, 'guns': {o['UIName']: (o['Cost'], T[own_id]['Name']) for o in opts for own_id in [t['OptionsJson'][o['Id']]['Turret0Id']]}}; return rec['jackal_0101']
