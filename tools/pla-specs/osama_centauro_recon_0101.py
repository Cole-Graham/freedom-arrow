"""Recon versions of both Centauros. Osama 1 Jan 2027 02:5x: "there should be recon versions for both centauros" (Virgil V883). Made as our ZTQ-15 Recon (1240) from the ZTQ-15 (906): recon tab, Very Good Optics, 10 points more; gun, rounds,
armour, speed and stealth stay. 2 cards each as the 1240; the two Centauros keep theirs. No laser designator. Dev builds only."""
import osama_mars_1228
CARDS = {'IT Centauro Recon': ('B1 Centauro Recon', 'IT Centauro', 90, 'FA_PLA_VEH_EU_ITCENTAURO'), 'IT Centauro II Recon': ('Centauro II Recon', 'IT Centauro II', 105, 'FA_PLA_VEH_EU_CENTAUROII')}   # internal name: (card name, the unit it copies, points, icon)
SPEC, N, STEP, OPTICS = 90, 2, 10, 'Very Good Optics'


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, S = t['Units'], t['SensorsJson']; rows = lambda tab, u: [r for r in t[tab].values() if r and r['UnitId'] == u]; eye = 3; ok(S[eye]['Name'].strip() == OPTICS and eye in [r['SensorId'] for r in t['SensorUnitsJson'].values() if r and U[r['UnitId']]['Name'] == 'PLA ZTQ-15 Recon'], 'the optics of the ZTQ-15 Recon'); out = {}
    for name, (hud, src, cost, icon) in CARDS.items():
        c = osama_mars_1228.clone(t, g, ok, src, name, hud, SPEC); u = c['unit']; sen, = rows('SensorUnitsJson', u); card, = rows('SpecializationAvailabilitiesJson', u); old = S[sen['SensorId']]; ok(c['cost'] + STEP == cost and not U[u]['IsUnitModification'], (name, 'ten points over', src, c['cost']))
        ok(not any(o.get('MainSensorId') for m in rows('ModificationsJson', u) for o in t['OptionsJson'].values() if o and o['ModificationId'] == m['Id']), (name, 'no choice brings other optics'))
        pic = next(i for i, x in U.items() if x and x['Name'] == src); g.put('Units', u, {'CategoryType': 0, 'Cost': cost, 'ThumbnailFileName': icon, 'PortraitFileName': f'FA_FOC_{pic}-Portrait'});   # icon and picture of its donor, which gets them later in the batch
        g.put('SensorUnitsJson', sen['Id'], {'SensorId': eye}); g.put('SpecializationAvailabilitiesJson', card['Id'], {'MaxAvailabilityXp0': N})
        out[name] = {'unit': u, 'cost': cost, 'cards': N, 'optics': [old['Name'], OPTICS]}
    rec['osama_centauro_recon_0101'] = out; return out
