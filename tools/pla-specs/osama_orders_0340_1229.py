"""Orders of Osama, 29 Dec 2026, 03:40 to 03:41 PST (#virgil-fable):
"BvS10VHM gets shared to all nations that use it in Eurocorpe"; "and we're sure the Germans or french don't use the M270?"; "Scorpion is a recon vehicle it gets optics".

- BvS10: the French card (FR BvS10 VHM, spec 24) gets a twin in the spec of every other European country that has the vehicle: BvS10 Viking for the United Kingdom (Royal Marines;
  the Special Air Service spec 91, where the Special Boat Service is), BvS10 Viking for the Netherlands (Korps Mariniers, spec 92) and BvS10 for Germany (ordered in 2022 with Sweden
  and the United Kingdom, spec 25). Twins, not one unit with four cards: no unit stands in two specs of its country (UNIT-STANDARDS.md, One unit, one spec), as with the Boxer CRV of
  the marine spec. Every number, option and seat of the French card; each shows its model (native_hook.MODEL_OF) and its card picture. Every squad of the spec that fits rides it.
- M270: both armies have it. Germany as MARS II, which has its card since 28 Dec. France as LRU (lance-roquettes unitaire), nine in service with the 1er regiment d'artillerie in
  2025, to leave by the end of 2027. France gets the card LRU, an exact copy of the base game's M270A2 GMLRS as the MARS II is (Virgil's decision on his question; his to strike).
  Since 13:46 the same day both are copies of the M270A1 MLRS, the launcher without the extended range (osama_mars_1228.py, osama_orders_1317_1229.py).
- FV101 Scorpion: a recon vehicle like its sister in the base game, the Scimitar (DLC2 Scimitar, 543): Recon tab, the Scimitar's role, optics (Good Optics), stealth and smoke
  launcher. Gun, armour, speed and price stay.
Runs in the 'euro' block after every squad is made. Nothing here has been seen in the game."""
import osama_mars_1228
VHM = 'FR BvS10 VHM'
TWINS = {'UK BvS10 Viking': ('BvS10 Viking', 91), 'NL BvS10 Viking': ('BvS10 Viking', 92), 'DE BvS10': ('BvS10', 25)}   # Name: (card name, spec)
LRU = ('M270 MLRS', 'FR LRU', 'LRU', 24)   # the M270A1 MLRS since 29 Dec 13:46 ("Germany's M270 and the French one are not the extended range versions"), the M270A2 GMLRS until then
SCORPION, SCIMITAR = 'TEST UK FV101 Scorpion', 'DLC2 Scimitar'


def apply(t, g, ok, rec):
    U, SE = t['Units'], t['SensorsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(n): ids = [i for i, r in U.items() if r and (r.get('Name') or '').strip() == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    out = {'BvS10': {}}; src = one(VHM); seats = U[src]['InfantrySlots']; ride = rows('TransportAvailabilitiesJson')[0]
    ok([r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=src)] == [24] and seats == 12, (VHM, 'the French card, twelve seats'))
    for name, (hud, spec) in TWINS.items():
        c = osama_mars_1228.clone(t, g, ok, VHM, name, hud, spec); u = c['unit']; card, = rows('SpecializationAvailabilitiesJson', UnitId=u); squads = []
        for a in rows('SpecializationAvailabilitiesJson', SpecializationId=spec):
            if U[a['UnitId']]['Type'] == 2 and len(rows('SquadMembersJson', UnitId=a['UnitId'])) <= seats:
                g.add('TransportAvailabilitiesJson', ride, {'SpecializationAvailabilityId': a['Id'], 'UnitId': u}); squads.append(U[a['UnitId']]['HUDName'])
        ok(len(squads) >= 6, (name, 'squads that ride it', squads))
        out['BvS10'][name] = {'unit': u, 'hud': hud, 'spec': spec, 'cost': c['cost'], 'cards': c['cards'], 'seats': seats, 'squads': len(squads)}
    c = osama_mars_1228.clone(t, g, ok, *LRU); out['LRU'] = {k: c[k] for k in ('unit', 'copy_of', 'cost', 'cards', 'options')}
    s, m = one(SCORPION), one(SCIMITAR); a, b = U[s], U[m]
    ok((a['CategoryType'], b['CategoryType'], b['Role']) == (2, 0, 13) and [SE[r['SensorId']]['Name'] for r in rows('SensorUnitsJson', UnitId=m)] == ['Good Optics'], ('Scorpion not recon yet; the Scimitar: recon, Good Optics', a['CategoryType'], b['CategoryType'], b['Role']))
    g.put('Units', s, {k: b[k] for k in ('CategoryType', 'Role', 'Stealth', 'CurrentStealth')})
    mine = rows('SensorUnitsJson', UnitId=s); ok(len(mine) == 1, (SCORPION, 'one sensor row')); g.put('SensorUnitsJson', mine[0]['Id'], {'SensorId': rows('SensorUnitsJson', UnitId=m)[0]['SensorId']})
    ok(not rows('UnitAbilitiesJson', UnitId=s), (SCORPION, 'no ability yet'))
    for r in rows('UnitAbilitiesJson', UnitId=m): g.add('UnitAbilitiesJson', r, {'UnitId': s})
    out['Scorpion'] = {'unit': s, 'tab': 'Recon', 'role': U[s]['Role'], 'optics': [SE[r['SensorId']]['Name'] for r in rows('SensorUnitsJson', UnitId=s)], 'stealth_card': round(1 / U[s]['Stealth'], 2),
                       'abilities': [t['AbilitiesJson'][r['AbilityId']]['Name'] for r in rows('UnitAbilitiesJson', UnitId=s)], 'cost': U[s]['Cost']}
    rec['osama_orders_0340_1229'] = out; return out
