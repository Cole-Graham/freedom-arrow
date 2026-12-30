"""New unit cards for Osama's model downloads of 28 Dec 2026 (blue dragons thread 1573418243715113213, 00:56 PST: "add them all as units to the mod").
Each card is a copy of the closest existing unit with its options: stats, weapons and prices are placeholders until Osama gives values.
All of them are on tools/pla-specs/dev-only-units.json. Runs after the Eurocorp infantry (it adds the ride options). The Serval has a number
of the 'uk' block; the block was full after it, so the others are in the 'euro' block (units 7200-7299).

  FR Serval         the 4x4 truck of the Crotale NG download (its shape is a GAZ Tigr; 01:19: "add it as a Serval for now"). Real Serval: 8 seats.
  FR Crotale NG v2  the same truck pulls the launcher, one vehicle (01:24: "the Crotale should have the MRAP pulling it and that should be one vehicle").
  ... v2            a second model next to the card the mod has already, to compare them (as Osama 21 Dec: "make dev unit coppies").
  FR VAB 4x4        the old FR VAB (1428) stays hidden (euro_held_1125.py); its card row is made new here.
  FR AMX-10RCR, IT Centauro II   copies of the ZTL-11 as well. IT Freccia: copy of the BALT Vilkas (30 mm and Spike on a wheeled 8x8).
  IT                the first vehicles of the Italian preview spec. The Centauro copies the ZTL-11: the one wheeled 105 mm gun vehicle in the game.
The Skyranger 30 and GTK Boxer models need no card: they go on DE Skyranger 30 and DE GTK Boxer of spec 92 (nlde_marines_1227.py)."""
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')
FR, DE, UK, SAS, IT, EURO = 24, 25, 80, 91, 90, 5
IT_RIDE = '*IT'   # no Italian vehicle carries squads yet: every Italian squad that fits may ride
# Name (= models.json key): (card name, source unit Name, changed fields, rides like this unit or None, spec or None = the source's own specs)
CARDS = {
    'FR Serval': ('Serval', 'FR Panhard GD', {'InfantrySlots': 8}, 'TEST FR VBMR Griffon', None),
    'FR VAB 4x4': ('VAB', 'FR VAB', {}, 'TEST FR VBMR Griffon', FR),
    'FR BvS10 VHM': ('BvS10 VHM', 'UK Bulldog', {'InfantrySlots': 12}, 'TEST FR VBMR Griffon', FR),
    'FR EBRC Jaguar v2': ('EBRC Jaguar v2', 'TEST FR EBRC Jaguar', {}, None, None),
    'FR CAESAR v2': ('CAESAR v2', 'TEST FR CAESAR', {}, None, None),
    'FR Crotale NG v2': ('Crotale NG v2', 'TEST FR Crotale NG', {}, None, None),
    'FR Tiger HAP v2': ('Tiger HAP v2', 'TEST FR Tiger HAP', {}, None, None),
    'DE Boxer CRV': ('Boxer CRV', 'BALT Vilkas', {'InfantrySlots': 4}, 'DE TPz Fuchs', DE),
    'DE Dingo 2': ('ATF Dingo 2', 'M-ATV', {'InfantrySlots': 6}, 'DE TPz Fuchs', DE),
    'UK Challenger 2 v2': ('Challenger 2 v2', 'UK Challenger 2', {}, None, None),
    'UK Jackal 2 HMG': ('Jackal 2 HMG', 'TEST UK Jackal 2 MWMIK', {}, 'TEST UK Jackal 2 MWMIK', None),
    'UK MRZR': ('MRZR', 'TEST UK LSV', {}, None, None),
    'IT Ariete': ('C1 Ariete', 'DE Leopard 2A6', {}, None, IT),
    'IT Centauro': ('B1 Centauro', 'PLA ZTL-11', {}, None, IT),
    # 28 Dec 01:4x: the rest of the downloads (01:38 "build it all I want all the models in the next dev build"; 01:4x "downloaded 2 more italian units")
    'FR VAB HOT': ('VAB HOT', 'TEST FR AMX-10P HOT', {}, None, None),
    'FR Leclerc XLR v3': ('Leclerc XLR v3', 'FR Leclerc XLR', {}, None, None),
    'FR Leclerc AMX-56': ('Leclerc AMX-56', 'FR Leclerc XLR', {}, None, None),
    'FR AMX-10RCR': ('AMX-10RCR', 'PLA ZTL-11', {}, None, FR),
    'IT Centauro II': ('Centauro II', 'PLA ZTL-11', {}, None, IT),
    'IT Freccia': ('VBM Freccia', 'BALT Vilkas', {'InfantrySlots': 8}, IT_RIDE, IT),
    # 28 Dec 02:49: "i told you to add the vbci and leclerc". File-name prefixes m_azur_ and m_vbci2_ are on release-banned-models.txt.
    'FR Leclerc AZUR': ('Leclerc AZUR', 'FR Leclerc XLR', {}, None, None),
    'FR VBCI 2': ('VBCI 2', 'TEST FR VBCI', {}, 'TEST FR VBCI', None),
    # 28 Dec 17:44: "also downloaded more Italy models, please add them to the next build": the 120 mm mortar carrier of the Freccia family. Last in the block (LATER), so that no number moves
    'IT Freccia AMC': ('VBM Freccia AMC', 'Stryker MC', {}, None, IT),
    # 28 Dec 18:17: "This is a separate warrior card" (his 3dexport model, two TOW launchers); "6. Add" (OTOMATIC: tracked 76 mm anti-aircraft gun, a copy of the JRVG-1)
    'UK Warrior TOW': ('FV510 Warrior TOW', 'UK Warrior', {}, 'UK Warrior', None),
    'IT OTOMATIC': ('OTOMATIC', 'PLA JRVG-1', {}, None, IT),
    # 28 Dec 20:55: "where's my puma 6x6? and iveco LMV?" (Stb3D models, bought 28 Dec 17:42). Both models have an M2 in a remote station and smoke launchers. His board has a Puma 4x4 in this slot; the model is the 6x6, so the card says so
    'IT Puma 6x6': ('Puma 6x6', 'NL Fennek LVB', {'InfantrySlots': 8}, IT_RIDE, IT),
    'IT VTLM Lince': ('VTLM Lince', 'NL Fennek LVB', {}, IT_RIDE, IT),
    # 28 Dec 21:03: "I got another HIMARs model we can use for italy" (artillery on his Mech board). The German army truck with swap body is from the same evening's downloads
    'IT HIMARS': ('HIMARS', 'M142 HIMARS', {}, None, IT),
    'DE UTF WLS': ('MAN UTF WLS', 'DE MAN HX77', {}, None, DE),
    # his model of 23 Nov ("KongJiang4x4", the airborne troops' wheeled armoured car) that never had a card (Osama 28 Dec 20:57: "why ... do we have models not in the dev build?"). The name does not start with
    # "PLA ", so the model goes into set USRU2 and the PLA sets stay as they are
    'CN Airborne 4x4': ('Airborne 4x4', 'PLA Catalogue ZSL-92 family', {'CountryId': 4, 'DisplayInArmory': True, 'ThumbnailFileName': 'FA_PLA_VEH_AIRBORNE4X4'}, 'PLA Airborne Tracked Carrier', 17),
    # 28 Dec 21:2x: "germany should get the Leopard 2A8", "a copy of it": the base game's own 2A8 (DLC 2: the copy keeps the DLC flag, model and numbers)
    'DE Leopard 2A8': ('Leopard 2A8', 'DLC2 Leopard 2A8', {}, None, DE),
    # 28 Dec 21:3x: "VBM freccia AMC is the APC model": the troop carrier of his Mech board, on the model of the AMC without its mortar. Gun and price: osama_italy_1228.py
    'IT Freccia APC': ('Freccia APC', 'DE GTK Boxer', {}, IT_RIDE, IT),
    # 28 Dec 22:02: "Grifo just copy Sky Sabre": every number, weapon, price and the model (native_hook.MODEL_OF); only the name is its own
    'IT Grifo': ('Grifo', 'TEST UK Sky Sabre', {}, None, IT),
}
LATEST = ('IT Puma 6x6', 'IT VTLM Lince', 'IT HIMARS', 'DE UTF WLS', 'CN Airborne 4x4', 'DE Leopard 2A8', 'IT Freccia APC', 'IT Grifo')   # after the planes, so that no number moves
LATER = ('IT Freccia AMC', 'UK Warrior TOW', 'IT OTOMATIC')   # the OTOMATIC shares the JRVG-1's gun and round, so it gets the numbers the later sections give them


def apply(t, g, ok, rec, names):
    U, SA = t['Units'], t['SpecializationAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    def one(name):
        ids = [i for i, u in U.items() if u and u.get('Name') == name]
        ok(len(ids) == 1, (name, 'one unit', ids)); return ids[0]

    res = {}
    for name, (hud, source, change, like, spec) in [(n, CARDS[n]) for n in names]:
        src = one(source); sas = rows('SpecializationAvailabilitiesJson', UnitId=src)[:1 if spec else None]
        if not sas: sas = rows('SpecializationAvailabilitiesJson', UnitId=one('FR Panhard GD'))   # the hidden FR VAB
        ok(sas and not any(u and name in (u.get('Name'), u.get('HUDName')) for u in U.values()), (name, 'source has a deck card, name free'))
        d = dict(U[src]); d.pop('Id'); ok(set(change) <= set(d), (name, 'fields', change))
        d.update({'Name': name, 'HUDName': hud, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': EURO, **change}); uid = g.add('Units', d)
        for tab in LINKS:
            for r in rows(tab, UnitId=src): g.add(tab, r, {'UnitId': uid})
        if U[src]['CountryId'] != EURO:   # own armour: later sections tune the other country's row (tank_pass_1130)
            for r in rows('UnitArmorsJson', UnitId=uid): g.put('UnitArmorsJson', r['Id'], {'ArmorId': g.add('ArmorsJson', t['ArmorsJson'][r['ArmorId']])})
        for m in rows('ModificationsJson', UnitId=src):
            nm = g.add('ModificationsJson', m, {'UnitId': uid})
            for o in rows('OptionsJson', ModificationId=m['Id']):
                ok(not o.get('ReplaceUnitId'), (name, 'source option swaps the unit', o['Id'])); g.add('OptionsJson', o, {'ModificationId': nm})
        if name == 'IT Freccia AMC':   # the Stryker MC's standard mortar (weapon 5) has no rounds in the game either: it gets those of 'Mostly HE' (weapon 564)
            ok(not rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=5), (name, 'standard mortar without rounds'))
            for r in rows('WeaponAmmunitionsJson', UnitId=src, WeaponId=564): g.add('WeaponAmmunitionsJson', r, {'UnitId': uid, 'WeaponId': 5})
        for sa in sas: g.add('SpecializationAvailabilitiesJson', sa, {'UnitId': uid, **({'SpecializationId': spec} if spec else {})})
        riders = []
        if like == IT_RIDE:   # a transport row like the French ones, for every squad with a card in the Italian spec
            pat = rows('TransportAvailabilitiesJson', UnitId=one('TEST FR VBMR Griffon'))[0]
            for a in rows('SpecializationAvailabilitiesJson', SpecializationId=IT):
                n = len(rows('SquadMembersJson', UnitId=a['UnitId']))
                if n and n <= U[uid]['InfantrySlots']: g.add('TransportAvailabilitiesJson', pat, {'UnitId': uid, 'SpecializationAvailabilityId': a['Id']}); riders.append(U[a['UnitId']]['HUDName'])
        elif like:
            for r in rows('TransportAvailabilitiesJson', UnitId=one(like)):
                squad = SA[r['SpecializationAvailabilityId']]['UnitId']
                if len(rows('SquadMembersJson', UnitId=squad)) <= U[uid]['InfantrySlots']:
                    g.add('TransportAvailabilitiesJson', r, {'UnitId': uid}); riders.append(U[squad]['HUDName'])
        ok(riders or not like, (name, 'carries a squad'))
        for tab in LINKS + ('ModificationsJson',): ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=src)) + (2 if (name, tab) == ('IT Freccia AMC', 'WeaponAmmunitionsJson') else 0), (name, tab, 'copied'))
        res[name] = {'unit': uid, 'hud': hud, 'copy_of': f'{source} ({src})', 'cost': U[uid]['Cost'], 'spec': spec or [x['SpecializationId'] for x in sas], 'changed': change, 'riders': riders}
    rec.setdefault('osama_models_1228', {}).update(res)
    return res
