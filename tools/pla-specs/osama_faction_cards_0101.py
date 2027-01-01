"""Two kinds of card that every faction gets. Dev builds only; every number is the row's it is copied from unless this text says otherwise.
1. Cheap recon helicopters. Osama 1 Jan 2027 03:00: "we need cheap recon helos for all of these factions", "for sas it can be the scout" (Virgil V888). One card for all: the MH-6 Little Bird Recon (736) as the Ka-226T Razvedchik (728) has it: recon tab, Good Optics as
   the only sensor, no choices, no weapon, 4 cards. 40 points, what the base game asks for the unarmed MH-6 (V900; 45 on the first day). Real names, chosen by Virgil. MODELS: the Scout is our own; the 500MD and the OH-6 are the airframe of the MH-6; the Fennec is the airframe of China's Z-11, which we have. Gazelle, H145M and A109 show the MH-6
   until a model is bought (a step away from native), and their card text says so. Not for Japan's 2nd Division ("shouldn't get helos").
2. Mortars. 03:0x: "we need mortars in all the EU specs...gotta find out how" (V888 2). Germany: the base game's M113 Panzermörser. France: Griffon MEPAC, every number of our Freccia AMC (the same 120 mm 2R2M). SAS and the Dutch and German marines: a Viking with the
   81 mm L16 of our FV432 Mortar, 60 points as that one (the same hull armour); in real life its crew fires dismounted. Our model of the Griffon left on 28 Dec and had no tube; it shows the Freccia AMC for now."""
import osama_mars_1228
EURO, PACIFIC = 5, 6
LITTLE_BIRD, OPTICS, COST, CARDS = 'FA MH-6 Little Bird Recon', 'FA Ka-226T Razvedchik', 40, 4
MH6 = 'MH-6 Little Bird'
# internal name: (card name, spec, nation, own look: (icon, card picture) or None = the MH-6's, the model it stands in for or None)
HELI = {
    'UK Scout AH.1 Recon': ('Scout AH.1 Recon', 91, EURO, ('FA_PLA_VEH_EU_UKSCOUTAH1', 'FA_FOC_7045-Portrait'), None), 'KR 500MD Scout': ('500MD Scout', 111, PACIFIC, None, None), 'KR 500MD Scout Marines': ('500MD Scout (ROKMC)', 110, PACIFIC, None, None),
    'JP OH-6D': ('OH-6D', 113, PACIFIC, None, None), 'FR Gazelle': ('Gazelle SA 342M', 24, EURO, None, MH6), 'UK Gazelle': ('Gazelle AH.1', 80, EURO, None, MH6), 'DE H145M LKH': ('H145M LKH', 25, EURO, None, MH6), 'DE H145M SOF': ('H145M LUH SOF', 92, EURO, None, MH6),
    'IT A109 EOA': ('A109 EOA', 90, EURO, None, MH6), 'SG Fennec': ('AS550 Fennec', 114, PACIFIC, ('DLC3_KA226T-Label', 'FA_FOC_942-Portrait'), "Z-11WB, China's version of this helicopter"),
}
# internal name: (card name, the unit it copies, spec, icon, card picture, what the card text says)
MORTARS = {
    'DE M113 Panzermorser': ('M113 Panzermörser', 'DLC2 M113 Panzermorser', 25, None, None, None),
    'FR Griffon MEPAC': ('Griffon MEPAC', 'IT Freccia AMC', 24, 'FA_PLA_VEH_EU_ITFRECCIAAMC', 'FA_FOC_7222-Portrait', 'Placeholder model: VBM Freccia AMC. Stats and price are a first proposal.'),
    'UK BvS10 Mortar': ('BvS10 Viking Mortar', 'UK FV432 Mortar', 91, 'FA_PLA_VEH_EU_FRBVS10VHM', 'FA_FOC_7201-Portrait', 'An idea of ours: in real life the crew fires its mortar dismounted. The model does not show the mortar yet. Stats and price are a first proposal.'),
    'NL BvS10 Mortar': ('BvS10 Viking Mortar', 'UK FV432 Mortar', 92, 'FA_PLA_VEH_EU_FRBVS10VHM', 'FA_FOC_7201-Portrait', 'An idea of ours: in real life the crew fires its mortar dismounted. The model does not show the mortar yet. Stats and price are a first proposal.'),
}
NAMES = {*HELI, *MORTARS}
GUN = {'FR Griffon MEPAC': ('MG 42/59', 'FN MAG')}   # the roof gun under its French name, every number of the Italian one's (V900 2)


def french(t, g, ok, u, old, new):
    rows = lambda tab, **kw: [r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())]; W = t['WeaponsJson']
    (link, tw), = [(l, x) for l in rows('TurretUnitsJson', UnitId=u) for x in rows('TurretWeaponsJson', TurretId=l['TurretId']) if W[x['WeaponId']]['HUDName'] == old]; slots = [o for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])]
    ok(len(rows('TurretWeaponsJson', TurretId=link['TurretId'])) == 1 and not any(o.get(f'Turret{i}Id') == link['TurretId'] for o in slots for i in range(21)), (u, old, 'one fixed roof gun'))
    w = g.add('WeaponsJson', W[tw['WeaponId']], {'Name': f'FR {new} (MMG 7.62 MG3 Vehicles)', 'HUDName': new}); n = g.add('TurretsJson', t['TurretsJson'][link['TurretId']]); g.add('TurretWeaponsJson', tw, {'TurretId': n, 'WeaponId': w}); g.put('TurretUnitsJson', link['Id'], {'TurretId': n})
    for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=tw['WeaponId']): g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': w})


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, S = t['Units'], t['SensorsJson']; rows = lambda tab, **kw: [r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())]; out = {}; kam, = [i for i, u in U.items() if u and u['Name'] == OPTICS]; eye, = [r['SensorId'] for r in rows('SensorUnitsJson', UnitId=kam)]
    ok(S[eye]['Name'].strip() == 'Good Optics' and U[kam]['Cost'] == COST + 5 and U[kam]['Stealth'] == .571, ('the pattern of the cheap scout', S[eye]['Name'], U[kam]['Cost']))
    for name, (hud, spec, nation, look, stand_in) in HELI.items():
        c = osama_mars_1228.clone(t, g, ok, LITTLE_BIRD, name, hud, spec); u = c['unit']; ok(U[u]['CategoryType'] == 0 and U[u]['Type'] == 8 and c['cards'] == CARDS and not rows('TurretUnitsJson', UnitId=u) and not U[u]['IsUnitModification'], (name, 'an unarmed scout on the recon tab, four cards'))
        for m in rows('ModificationsJson', UnitId=u):
            for o in rows('OptionsJson', ModificationId=m['Id']): g.remove('OptionsJson', o['Id'])
            g.remove('ModificationsJson', m['Id'])
        sen = rows('SensorUnitsJson', UnitId=u)
        for r in sen[1:]: g.remove('SensorUnitsJson', r['Id'])
        g.put('SensorUnitsJson', sen[0]['Id'], {'SensorId': eye})
        g.put('Units', u, {'Cost': COST, 'CountryId': nation, **({'ThumbnailFileName': look[0], 'PortraitFileName': look[1]} if look else {}), **({'Description': f'Placeholder model: {stand_in}. Stats and price are a first proposal.'} if stand_in else {})}); out[name] = [u, COST, CARDS, spec]
    for name, (hud, src, spec, icon, pic, text) in MORTARS.items():
        c = osama_mars_1228.clone(t, g, ok, src, name, hud, spec); u = c['unit']; ok(c['cards'] == 3, (name, 'three cards', c['cards'])); g.put('Units', u, {**({'ThumbnailFileName': icon, 'PortraitFileName': pic} if icon else {}), **({'Description': text} if text else {})}); out[name] = [u, c['cost'], 3, spec]
        if name in GUN: french(t, g, ok, u, *GUN[name])
    rec['osama_faction_cards_0101'] = out; return out
