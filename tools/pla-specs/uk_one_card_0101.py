"""One card where a European vehicle had two. Osama 1 Jan 2027, passed on by Virgil: 02:37 "you can remove the old bulldog, v2 is the new official" (V874); 02:39 "Ajax V2 replaces Ajax" (V875); 02:42 "use stormer v2" (V877); 02:45 "we use the GTK boxer v2" (V880).
The OLD unit stays, with its number, name, card, rides and seats, and the numbers of its slots and options where the v2 has the same choice: saved decks keep what they have. It takes over the v2's choices, turrets, weapons, icon and model; the
v2 row leaves. Dev builds only: the v2 models bring turrets that turn, and no new animation goes to the public line without Osama's word (31 Dec 2026 08:02). Until then a release keeps the old Bulldog; the Ajax and the Stormer are on the dev-only list anyway.
- Bulldog: 50 points. The v2 card was 25 with the M113A3's plain armour and sold the old card's armour as "Iraq 2007" for 25. The old card had that armour as its standard: so the vehicle stands in the Iraq 2007 kit, bar armour +10 with the old
  card's numbers; the plain 25-point look leaves (told to Virgil in C810). Weapons are the v2's: L111A1 on the cupola, GMG, L111A1 on the remote station.
- Ajax: plain, bar armour +10, Iron Fist, engine, L111A1 on the remote station +10. BUSK and BUSK III leave, as on the v2. Stormer and GTK Boxer: same choices on both.
Runs after every section that finds these cards by name. New rows come from a number block of its own (ukone). The models: native_hook.DEV_MODEL_OF.
- Jackal 2 (Virgil V904 5, 1 Jan 2027): one card on the body of November, 40 points, the gun on the ring by choice: L7A2, M2 +10, GMG +10, as its prices stand. The bought HMG card (7209) leaves: the same vehicle, a coarser body, M2 only. The
  three guns are turret models of our own on that body (tools/native-models/parts.json), so each gets a turret row named 'UKP <tag>' with the same gun and numbers; the model comes from native_hook."""
from uk_packs_1229 import SLOTS, _tools
LINKS = ('TurretUnitsJson', 'WeaponAmmunitionsJson', 'UnitArmorsJson')
CARDS = {'UK Bulldog': 'UK Bulldog v2', 'TEST UK Ajax': 'UK Ajax v2', 'TEST UK Stormer HVM': 'UK Stormer HVM v2', 'DE GTK Boxer': 'DE GTK Boxer v2'}   # also native_hook.DEV_MODEL_OF
GONE = {('TEST UK Ajax', 'Custom_Option_BUSK'), ('TEST UK Ajax', 'Custom_Option_BUSK3')}


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, AR, O, M = (t[k] for k in ('Units', 'ArmorsJson', 'OptionsJson', 'ModificationsJson')); rows, one = _tools(t, ok); out = {}
    opts = lambda m: sorted(rows('OptionsJson', ModificationId=m), key=lambda o: o['Order'] or 0)
    for keep, new in CARDS.items():
        a, b = one('Units', keep), one('Units', new); cost = U[a]['Cost']; slots = {m['UIName']: m for m in rows('ModificationsJson', UnitId=a)}; ok([(r['SpecializationId'], r['MaxAvailabilityXp0']) for r in rows('SpecializationAvailabilitiesJson', UnitId=a)] == [(r['SpecializationId'], r['MaxAvailabilityXp0']) for r in rows('SpecializationAvailabilitiesJson', UnitId=b)], (keep, 'same spec, same number of cards'))
        if keep == 'UK Bulldog':   # the v2's kits with the old card's prices and armour
            m, = [m for m in rows('ModificationsJson', UnitId=b) if m['UIName'] == 'Custom_Slot_Armor']; plain, cage, iraq = opts(m['Id']); was = {o['UIName']: AR[o['ArmorId']] for o in opts(slots['Custom_Slot_Armor']['Id'])}; num = [k for k in AR[iraq['ArmorId']] if 'Armor' in k or k == 'MaxHealthPoints']
            ok((iraq['UIName'], AR[iraq['ArmorId']]['ModelFileName']) == ('Iraq 2007', 'Iraq') and all(AR[iraq['ArmorId']][k] == was['Custom_Option_Default'][k] for k in num), (keep, 'Iraq 2007 = the old card\'s armour'))
            g.put('ArmorsJson', iraq['ArmorId'], {'IsDefault': True}); g.put('ArmorsJson', cage['ArmorId'], {k: was['Custom_Option_Cage_armor_smoke'][k] for k in num})
            for r in rows('UnitArmorsJson', UnitId=b, ArmorId=plain['ArmorId']): g.remove('UnitArmorsJson', r['Id'])
            icon = iraq['ThumbnailOverride']; g.put('OptionsJson', plain['Id'], {'ArmorId': iraq['ArmorId'], 'OptionPicture': 'ARMOR3', 'IsDefault': True}); g.remove('OptionsJson', iraq['Id'])
        else: icon = U[b]['ThumbnailFileName']; ok(U[b]['Cost'] == cost, (keep, 'same price'))
        seen = set()
        for m in rows('ModificationsJson', UnitId=b):
            mine = slots.get(m['UIName']); mid = mine['Id'] if mine else g.add('ModificationsJson', m, {'UnitId': a, 'Name': m['Name'].replace(' v2', '')}); have = {o['UIName']: o for o in opts(mid)}
            for o in opts(m['Id']):
                f = {k: v for k, v in o.items() if k not in ('Id', 'ModificationId', 'Name')}; old = have.get(o['UIName'])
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
