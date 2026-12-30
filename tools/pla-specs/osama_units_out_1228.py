"""Units and models Osama takes out (28 Dec 2026, #virgil-fable, relayed by Virgil as NOTE178 and NOTE179). 13:57 PST: "you can remove the following units/models (if I remove a unit
and there's a V2,v3, the v2,v3 takes over as the primary) VBCIA1, Leclerc AZUR, Leclerc AMX-56, GBC 180 Truck, EBRC Jaguar, crotale NG, Crotale 4x4, CAESAR, Tiger HAD/HAP (HAPv2 replaces
both ...), Wiesel AWCA1, Boxer MIV (replace the model with the GTK Boxer A2), copy boxer CRV to dutch spec"; 14:00: "remove VBMR Griffon and VOA";
17:49 (V216): "lets get rid of hawk T2, Jaguar and Tornado" = the planes of the SAS spec. The French EBRC Jaguar stays.
29 Dec 03:22 to 03:27: "I'll add the tornado model, you just add it back to the game and give them SEAD", "I guess we have the german one we cna remove the german sign from it",
"and replace it with the RAF roundels": the Tornado GR4 stays in the SAS spec (euro_packages_1225.py) on the Tornado model we have; the German Tornado IDS card still leaves.
17:53 (V220): "Germany doesn't get Tiger or Eurofighter or planes, Eurofighter goes to UK"; 18:17 in his thread: "1. A" = the German cards leave, the UK flies the model as Typhoon FGR4 and F2
(SAS spec, RAF paint). The Eurofighter card was in the public Germany preview, so it leaves the next release too.

- Where a v2 takes over, the OLD unit keeps its number, name, cards, loadouts and rides, so saved decks stay as they are, and shows the model of the v2 (tools/native-models/native_hook.py,
  MODEL_OF). The v2 cards were exact copies (every table compared here), so nothing is lost with them.
- All other units on the list leave: card, transports, loadouts, own armour and speed rows. After the last new row, so that no number moves.
- 21:06: "make another tiger for france that's the Tiger HAD": the HAD stays, with the model of the HAP v2 (osama_tiger_truck_1228.had).
- NL Boxer CRV: a unit of its own for spec 92 (one unit, one spec), copy of DE Boxer CRV, same model.
The old models stay in the native sets until the next build of USRU / USRU2 (docs/models/adding-a-unit.md); no unit names them.
His arsenal screen of 14:00 shows the cards VBCI and VBCI 2 as "VBCIA1" and "VBCI 2A1" (Virgil, NOTE180); in the tables they are VBCI and VBCI 2, and "Wiesel AWCA1" is Wiesel AWC."""
PRIMARY = {'TEST FR EBRC Jaguar': 'FR EBRC Jaguar v2', 'TEST FR Crotale NG': 'FR Crotale NG v2', 'TEST FR CAESAR': 'FR CAESAR v2', 'TEST FR Tiger HAP': 'FR Tiger HAP v2',
           'TEST FR VBCI': 'FR VBCI 2'}
GROWN = {'TEST FR Tiger HAP': ('loadouts', 'TurretUnitsJson', 'WeaponAmmunitionsJson')}   # more than its v2 since osama_tiger_truck_1228.py: the Hellfires
# 29 Dec 2026: euro_vehicle_weapons_1229.options took the loadouts of another army's vehicle off the old cards (the v2 cards leave below, so they were not touched)
GROWN.update({n: ('loadouts', 'TurretUnitsJson', 'UnitAbilitiesJson') for n in ('TEST FR EBRC Jaguar', 'TEST FR Crotale NG', 'TEST FR CAESAR')})
OUT = ['FR Leclerc AZUR', 'FR Leclerc AMX-56', 'TEST FR GBC 180', 'FR Crotale 4x4', 'DE Wiesel AWC', 'TEST FR VBMR Griffon', 'TEST FR VBMR Griffon VOA',
       'UK Hawk T2', 'UK Jaguar GR3A',   # the Tornado GR4 is back since 29 Dec 2026 03:22 (see above)
       'DE Eurofighter Typhoon', 'TEST DE Tornado IDS', 'TEST DE Tiger UHT',
       'FR Rafale C F3-R', 'FR Leclerc XLR v2',   # 21:16-21:19, osama_france_1228.py
       'NL Boxer CRV',   # 21:43: the Boxer CRV is recon of the German spec only (osama_boxer_recon_1228.py); without this line the Dutch card stays
       'UK Wolfram', 'UK Tempest',   # 21:54 to 21:57: "Wolfram, I can't find a model ... if not remove it", "remove the tempest" (V255)
       'UK DragonFire',   # 30 Dec 2026 03:0x: "remove the dragon fire"
       'DE Schakal v2',   # 30 Dec 2026 03:1x: "Schakal remove the V2" (V445); the Schakal (7078) stays, the pack's files stay
       'UK A400M Atlas']   # 22:23: "remove A400M atlas from uk sas" (V272); its ten squads keep the C-17 for the jump
CRV, NL_CRV, SPEC_NL = 'DE Boxer CRV', 'NL Boxer CRV', 92
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')
_rows = lambda t, tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])


def _id(t, ok, name):
    ids = [i for i, u in t['Units'].items() if u and u.get('Name') == name]; ok(len(ids) == 1, (name, 'one unit', ids)); return ids[0]


def add(t, g, ok, rec):
    """The Boxer CRV of the Dutch and German marines (new rows: before remove)."""
    U, SA = t['Units'], t['SpecializationAvailabilitiesJson']; src = _id(t, ok, CRV); ok(not any(u and u.get('Name') == NL_CRV for u in U.values()), 'name free')
    d = dict(U[src]); d.pop('Id'); d['Name'] = NL_CRV; uid = g.add('Units', d)
    for tab in LINKS:
        for r in _rows(t, tab, UnitId=src): g.add(tab, r, {'UnitId': uid})
    for m in _rows(t, 'ModificationsJson', UnitId=src):
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in _rows(t, 'OptionsJson', ModificationId=m['Id']): ok(not o.get('ReplaceUnitId'), 'no unit swap'); g.add('OptionsJson', o, {'ModificationId': nm})
    (sa,) = _rows(t, 'SpecializationAvailabilitiesJson', UnitId=src); g.add('SpecializationAvailabilitiesJson', sa, {'UnitId': uid, 'SpecializationId': SPEC_NL})
    pat = _rows(t, 'TransportAvailabilitiesJson', UnitId=_id(t, ok, 'DE GTK Boxer')); squads = []
    for r in pat:   # the squads of the spec that ride its Boxer and fit in four seats
        s = SA[r['SpecializationAvailabilityId']]['UnitId']
        if len(_rows(t, 'SquadMembersJson', UnitId=s)) <= U[uid]['InfantrySlots']: g.add('TransportAvailabilitiesJson', r, {'UnitId': uid}); squads.append(U[s]['HUDName'])
    ok(len(squads) >= 4, ('squads that ride it', squads))
    rec['osama_boxer_crv_nl_1228'] = {'unit': uid, 'cost': U[uid]['Cost'], 'seats': U[uid]['InfantrySlots'], 'squads': squads}; return rec['osama_boxer_crv_nl_1228']


def _same(t, a, b):
    """Every row of two units, without the numbers."""
    f = lambda r, *no: tuple(sorted((k, repr(v)) for k, v in r.items() if k not in ('Id', 'UnitId', 'ModificationId', *no)))
    def all_(i):
        d = {tab: sorted(f(r) for r in _rows(t, tab, UnitId=i)) for tab in LINKS if tab != 'UnitArmorsJson'}
        d['armour'] = sorted(f(t['ArmorsJson'][r['ArmorId']], 'Name') for r in _rows(t, 'UnitArmorsJson', UnitId=i))
        d['cards'] = sorted(f(r) for r in _rows(t, 'SpecializationAvailabilitiesJson', UnitId=i)); d['rides'] = sorted(r['SpecializationAvailabilityId'] for r in _rows(t, 'TransportAvailabilitiesJson', UnitId=i))
        d['loadouts'] = [(f(m, 'Name'), [f(o, 'Name') for o in _rows(t, 'OptionsJson', ModificationId=m['Id'])]) for m in _rows(t, 'ModificationsJson', UnitId=i)]
        d['unit'] = f(t['Units'][i], 'Name', 'HUDName', 'ModelFileName'); return d
    x, y = all_(a), all_(b); return [k for k in x if x[k] != y[k]]


def remove(t, g, ok, rec):
    U, SA, TA, O, M = (t[k] for k in ('Units', 'SpecializationAvailabilitiesJson', 'TransportAvailabilitiesJson', 'OptionsJson', 'ModificationsJson')); kept = {}
    for old, new in PRIMARY.items():
        a, b = _id(t, ok, old), _id(t, ok, new); diff = [k for k in _same(t, a, b) if k not in GROWN.get(old, ())]; ok(not diff, (old, new, 'the v2 is a copy of the old card', diff)); kept[U[a]['HUDName']] = {'unit': a, 'shows the model of': new, 'leaves': b}
        ok(' v2' not in U[a]['HUDName'], U[a]['HUDName'])
    gone = {_id(t, ok, n): n for n in [*PRIMARY.values(), *OUT]}
    ok(not any(o and o.get('ReplaceUnitId') in gone for o in O.values()), 'no loadout swaps to a unit that leaves')
    rides = lambda: {a: {r['UnitId'] for r in TA.values() if r and r['SpecializationAvailabilityId'] == a} for a in {r['SpecializationAvailabilityId'] for r in TA.values() if r}}
    before = rides(); ok(not any(SA[a]['UnitId'] in gone for a in before), 'none of them is a squad'); n = 0; own = {}
    for tab, field, target in (('UnitArmorsJson', 'ArmorId', 'ArmorsJson'), ('UnitPropulsionsJson', 'MobilityId', 'MobilityJson')):
        own[target] = {r[field] for r in t[tab].values() if r and r['UnitId'] in gone} - {r[field] for r in t[tab].values() if r and r['UnitId'] not in gone} - {o.get(field) for o in O.values() if o}
    mods = {i for i, m in M.items() if m and m['UnitId'] in gone}
    for i in [i for i, o in O.items() if o and o['ModificationId'] in mods]: g.remove('OptionsJson', i); n += 1
    for tab in t:
        if tab == 'Units': continue
        for i in [i for i, r in t[tab].items() if r and r.get('UnitId') in gone]: g.remove(tab, i); n += 1
    for tab, ids in own.items():
        for i in ids:
            if i in t[tab] and i >= 2000000: g.remove(tab, i); n += 1   # rows of the mod only
    names = {i: U[i]['HUDName'] for i in gone}
    for i in gone: g.remove('Units', i); rec.get('skin_donors', {}).pop(str(i), None)
    after = rides(); lost = {U[SA[a]['UnitId']]['HUDName']: [names[i] for i in l if i in gone] for a, l in before.items() if l & set(gone)}
    ok(all(after.get(a) for a in before), ('every squad still has a ride', [U[SA[a]['UnitId']]['HUDName'] for a in before if not after.get(a)]))
    ok(not any(r and r.get('UnitId') in gone for tab in t if tab != 'Units' for r in t[tab].values()), 'no row of them is left')
    left = {U[SA[a]['UnitId']]['HUDName']: sorted(U[i]['HUDName'] for i in after[a]) for a, l in before.items() if l & set(gone)}
    rec['osama_units_out_1228'] = {'kept with the model of the v2': kept, 'removed': names, 'rows': n, 'squads that lose a ride': lost, 'rides they keep': left}; return rec['osama_units_out_1228']
