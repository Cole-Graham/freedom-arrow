"""Second cards of a vehicle that differ from the first in the optics and the price only. Dev builds only; gun or missile, rounds, armour, speed and stealth are the first card's.
- Recon versions of both Centauros, Osama 1 Jan 2027 02:5x: "there should be recon versions for both centauros" (Virgil V883). As our ZTQ-15 Recon (1240) from the ZTQ-15 (906): recon tab, Very Good Optics, 10 points more, 2 cards. No laser designator.
- Tracked Rapier TOTE for the SAS spec, 02:5x: "isn't there a version of the tracked rapier that uses EO?", "we can give it to SAS" (V886). The last version of the real vehicle had a thermal tracker. Nothing on the first card is a radar; the step is the
  one from Optics SHORAD +Bad to +Med (ground sight 1,100 -> 1,600 m, the sight against aircraft is the same in both). 10 points: what better optics alone cost in the base game (BRDM-2M, BTR-82AT, Ka-50, Korsar).
- Cheetah 105 Recon, Taiwan, 03:0x: "Cheetah 105 should have a recon version" (V891). The base game asks 10 points for the same step (M1A2 SEP v2 250, Medium Plus -> M1A2 SEP v2 TUA 260, Very Good)."""
import osama_mars_1228
# internal name: (card name, the unit it copies, spec, points, cards, category or None = as the unit, sensor row, its name, icon)
CARDS = {
    'IT Centauro Recon': ('B1 Centauro Recon', 'IT Centauro', 90, 90, 2, 0, 3, 'Very Good Optics', 'FA_PLA_VEH_EU_ITCENTAURO'), 'IT Centauro II Recon': ('Centauro II Recon', 'IT Centauro II', 90, 105, 2, 0, 3, 'Very Good Optics', 'FA_PLA_VEH_EU_CENTAUROII'),
    'UK Tracked Rapier TOTE': ('Tracked Rapier TOTE', 'TEST UK Tracked Rapier', 91, 140, 2, None, 18, 'Optics SHORAD +Med', 'FA_PLA_VEH_EU_UKTRACKEDRAPIER'),
    'ROC Cheetah 105 Recon': ('Cheetah 105 Recon', 'ROC Cheetah 105', 60, 80, 4, 0, 3, 'Very Good Optics', 'FA_PLA_VEH_ROC_CHEETAH105'),
}
STEP = 10


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, S = t['Units'], t['SensorsJson']; rows = lambda tab, u: [r for r in t[tab].values() if r and r['UnitId'] == u]; out = {}
    for name, (hud, src, spec, cost, n, tab, eye, optics, icon) in CARDS.items():
        c = osama_mars_1228.clone(t, g, ok, src, name, hud, spec); u = c['unit']; sen, = rows('SensorUnitsJson', u); card, = rows('SpecializationAvailabilitiesJson', u); old = S[sen['SensorId']]['Name']; ok(c['cost'] + STEP == cost and not U[u]['IsUnitModification'] and S[eye]['Name'].strip() == optics and S[eye]['IsDefault'], (name, 'ten points over', src, c['cost'], optics))
        ok(not any(o.get('MainSensorId') for m in rows('ModificationsJson', u) for o in t['OptionsJson'].values() if o and o['ModificationId'] == m['Id']), (name, 'no choice brings other optics'))
        pic = next(i for i, x in U.items() if x and x['Name'] == src); g.put('Units', u, {'Cost': cost, 'ThumbnailFileName': icon, 'CountryId': U[pic]['CountryId'], 'PortraitFileName': 'FA_ROC_VEH_CHEETAH105-Portrait' if src == 'ROC Cheetah 105' else f'FA_FOC_{pic}-Portrait', **({} if tab is None else {'CategoryType': tab})})   # icon and picture of the first card, which gets them later in the batch
        g.put('SensorUnitsJson', sen['Id'], {'SensorId': eye}); g.put('SpecializationAvailabilitiesJson', card['Id'], {'MaxAvailabilityXp0': n}); out[name] = {'unit': u, 'cost': cost, 'cards': n, 'optics': [old, optics]}
    rec['osama_sensor_cards_0101'] = out; return out
