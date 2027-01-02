"""UKSF Trials Team, a stand-in squad of the SAS spec, dev builds only. Osama 2 Jan 2027: "I feel like we need unique weapons for UK SAS, hypothetical and near future weapons for the infantry and special forces"; "make a stand in unit that has all of the
stuff you can research, it can be weapons they trialed and etc" (Virgil V1156 C, V1158, V1172). Six loadouts of six men. In this game a loadout of a squad is another squad row behind the same card, so the weapons come in sets.
No number of our own: every weapon is a row the mod has (USE), or an exact copy of one under its own name (NEW), rounds and quantities as the squad named beside it carries them. All gun models are stand-ins, the ones their rows show.
Price: the SAS Sabre Troop's, for every loadout, one card. The anti-tank loadout keeps his rule of 24 Dec 2026, one launcher a squad. No UK squad has a paid Javelin choice, so there is no extra to copy.

Where each weapon comes from (Virgil's research of 2 Jan 2027, 65 entries; OFFICIAL = government or parliament, PRESS, TERTIARY = lists and fan sites, RUMOUR):
  Close quarters        SIG MCX .300 Blackout PRESS; MP7 NOT VERIFIED IN UK SERVICE (only named in a parliamentary question, numbers withheld); MP5SD TERTIARY; L128A1 OFFICIAL; Minimi Para L110A2 OFFICIAL ("remains in limited use", April 2025)
  Assault               L119A2 OFFICIAL for the contract, its users PRESS; L17A1 launcher TERTIARY; Carl-Gustaf M4 OFFICIAL (Army, 56 systems); L403A1 OFFICIAL, in UKSF hands RUMOUR; L2A1 name OFFICIAL ("remains in limited use", September 2025), that it is the HK417 TERTIARY; L130A1 PRESS
  Long range            L129A2 rifle OFFICIAL, 6.5 mm in Marine hands PRESS; L118A1 OFFICIAL that it exists (a suppressor has no source, so the row is the loud M40A5); L115A3 OFFICIAL; AS50 UK ownership OFFICIAL, its users not stated
  Anti-tank             Javelin with the lightweight launch unit OFFICIAL
  Trials and near future  Daniel Defense MK18 and Glock GR-115 PRESS (Project HUNTER, 2023, not chosen); FN Evolys for Project TROUBLER: project OFFICIAL, the gun press speculation; AXSR .300 Norma Magnum for Project SHAMER: project and calibre OFFICIAL, the rifle press speculation
                        (the G22A2 row gives it 1,050 m, 50 less than the L115A3: Virgil, "a row of its own beats a double")
  Hypothetical          FN ARKA PRESS, a bidder for Project GRAYBURN; MCX-SPEAR 6.8x51 PRESS, shown as the Assaulter K, our short Spear; SIG MMG 338 PRESS, a seller's pitch; XM250 OFFICIAL that it has not been looked at, shown as the M250A1
                        (the ARKA hits with 3.0 against the GR-115's 1.8: GRAYBURN asks for a rifle that defeats today's body armour, so the hypothetical one may hit harder than a trialled 5.56 carbine)
Left out as exact doubles: L143A2 and HK416 (= L119A2), L121A1 and L135A1 (= AS50), L2A1 20 in (= 16 in), Beretta NARP (= ARKA or GR-115). Left out for want of a row: Glock 19, tungsten anti-drone shot, SMASH sight, Drone40. Left out on Osama's word for Korea and Japan: loitering munitions."""
from pathlib import Path
from unit_status import DEV_ONLY
ICONS = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa/icons'
NAME, HUD, SABRE, SPEC, SQUADSLOT = 'EU UK UKSF Trials Team', 'UKSF Trials Team', 'EU UK SAS Sabre', 91, 401
CARD = 'FA_EU_INF_UKSF_TRIALS-Portrait'   # a plate, "PICTURE TO COME"
RIFLE, SNIPER, LAUNCH = 'Delta_Rifle1', 'US_Ranger_Sniper', 'US_Army_Weapon'
# key: (weapon row, the squad whose rounds and number of rounds it takes)
USE = {'MP5SD': ('SMG MP5 T3', 'ZOM Police'), 'L128': ('EU L128A1', 'EU UK SBS'), 'L110': ('Autorifle Minimi Para Silenced T3', 'EU UK SBS'), 'L119': ('EU L119A2', 'EU UK SAS Sabre'), 'CG4': ('RocketLauncher CarlGustavM4 [CG M4]', 'EU UK Paras'),
       'L403': ('EU L403A1', 'EU UK Rangers'), 'L129A2': ('EU L129A2', 'EU UK SAS Sabre'), 'L115': ('EU L115A3', 'EU UK Sniper Pair'), 'JAVELIN': ('ATGM Javelin LWCLU Infantry', 'EU UK SRR'), 'EVOLYS': ('EU FN Evolys', 'EU UK Paras'),
       'SPEAR': ('Rifle Sig Spear Shorty T2', 'FA Navy SEALs'), 'MMG338': ('MMG 8.6 Norma SIG338 Infantry', 'Rangers Stinger'), 'XM250': ('FA M250A1', 'FA Navy SEALs')}
# key: (new name, weapon row, squad, name of its round or None for the row's own round, other model or None)
NEW = {'MCX300': ('SIG MCX .300 BLK', 'Rifle ASVAL T3', 'DLC3 Spetsnaz Vympel CQC', '.300 Blackout', 'HK416'), 'MP7': ('MP7', 'PU CPW', 'SG NDU', None, 'MP5SD'), 'L17': ('L17A1 UGL', 'EU L123A3 UGL', 'EU UK Paras', None, None),
       'L2A1S': ('L2A1 12 in', 'Rifle SCARH T3', 'KR 707th SMG', None, 'M7'), 'L130': ('L130A1', 'MMG Mk48 T3 Infantry', 'Green Berets', None, None), 'L2A1': ('L2A1 16 in', 'PU HK417', 'SG NDU', None, 'm110'), 'L118': ('L118A1', 'Sniper 7.62 M40A5 T2', 'Scout Snipers', None, 'AXMC_SR'),
       'AS50': ('AS50', 'Sniper 12.7 M107 AMR', 'Scout Snipers M107', None, None), 'MK18': ('DD MK18', 'Rifle MK18 CQBR T2', 'Marine Raiders CQC', None, None), 'GR115': ('Glock GR-115', 'Rifle M4 URGI T3', 'Rangers', None, 'M4A1_Block_2'),
       'AXSR': ('AXSR', 'EU G22A2', 'EU DE Scharfschuetzen', '.300 NM', None), 'ARKA': ('FN ARKA', 'PU SAR 21 RCF', 'SG Commandos', '5.56x45mm', 'SCAR-H')}
LOADOUTS = [('Close quarters', [('MCX300', None), ('MCX300', None), ('MP7', None), ('MP5SD', None), ('L128', None), ('L110', None)]),
            ('Assault', [('L119', 'L17'), ('L119', 'CG4'), ('L403', None), ('L403', None), ('L2A1S', None), ('L130', None)]),
            ('Long range', [('L129A2', None), ('L129A2', None), ('L2A1', None), ('L118', None), ('L115', None), ('AS50', None)]),
            ('Anti-tank', [('L403', 'JAVELIN')] + [('L403', None)] * 5),
            ('Trials and near future', [('MK18', None), ('MK18', None), ('GR115', None), ('GR115', None), ('EVOLYS', None), ('AXSR', None)]),
            ('Hypothetical', [('ARKA', None), ('ARKA', None), ('SPEAR', None), ('SPEAR', None), ('MMG338', None), ('XM250', None)])]
ON_SNIPER = {'L118', 'L115', 'AS50', 'AXSR'}


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, W, A, AR = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'ArmorsJson')); of = lambda tab, u: sorted((r for r in t[tab].values() if r and r['UnitId'] == u), key=lambda r: r['Id'])
    def one(tab, n): l = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == n]; ok(len(l) == 1, (n, 'one row in', tab, l)); return l[0]
    ok(NAME in DEV_ONLY and not any(u and u['Name'].startswith(NAME) for u in U.values()), (NAME, 'on the dev-only list, new'))
    sabre = one('Units', SABRE); gun = {}
    def rounds(w, squad): l = [(r['AmmunitionId'], r['Quantity'], r['Order']) for r in of('WeaponAmmunitionsJson', one('Units', squad)) if r['WeaponId'] == w]; ok(l, (W[w]['HUDName'], 'rounds of', squad)); return l
    for k, (row, squad) in USE.items(): w = one('WeaponsJson', row); gun[k] = (w, rounds(w, squad))
    huds = {(w.get('HUDName') or '').strip() for w in W.values() if w}
    for k, (hud, row, squad, calibre, model) in NEW.items():
        p = one('WeaponsJson', row); l = rounds(p, squad); ok(hud not in huds, (hud, 'a name of its own')); huds.add(hud)
        w = g.add('WeaponsJson', W[p], {'Name': f'UKSF {hud}', 'HUDName': hud, **({'ModelFileName': model} if model else {})})
        if calibre: l = [(g.add('AmmunitionsJson', A[a], {'Name': f'UKSF {hud} {calibre}', 'HUDName': calibre}), q, o) for a, q, o in l]
        ok({x for x in W[p] if W[p][x] != W[w][x]} <= {'Id', 'Name', 'HUDName', 'ModelFileName'} and (not model or any(x and x['ModelFileName'] == model and x['Name'] != W[w]['Name'] for x in W.values())), (hud, 'every number of', W[p]['HUDName'])); gun[k] = (w, l)
    icon = 'FA_PLA_INF_' + NAME.replace(' ', '_'); ok(all((ICONS / f'{icon}{x}.png').is_file() for x in ('', '_OUTLINE')) and (ICONS / f'{CARD}.png').is_file(), (NAME, 'an icon of its own'))
    armour = [i for i, a in AR.items() if a and a['Name'].startswith('Armor Infantry Elite') and (a['ArmorValue'], a['MaxHealthPoints']) == (10, 30)]; base = AR[of('UnitArmorsJson', sabre)[0]['ArmorId']]; ok(armour and (base['ArmorValue'], base['MaxHealthPoints']) == (10, 40), ('armour of the Sabre Troop, five points a man', armour))
    member, sw, wa = (of(x, sabre)[0] for x in ('SquadMembersJson', 'SquadWeaponsJson', 'WeaponAmmunitionsJson')); units = []; out = {}
    for n, (name, men) in enumerate(LOADOUTS):
        u = g.add('Units', U[sabre], {'Name': NAME + (f' {name}' if n else ''), 'HUDName': HUD, 'ThumbnailFileName': icon, 'PortraitFileName': CARD, 'IsUnitModification': bool(n)}); units.append(u)
        g.add('UnitArmorsJson', of('UnitArmorsJson', sabre)[0], {'UnitId': u, 'ArmorId': min(armour)})
        for tab in ('UnitPropulsionsJson', 'SensorUnitsJson', 'UnitAbilitiesJson'): [g.add(tab, r, {'UnitId': u}) for r in of(tab, sabre)]
        keys = list(dict.fromkeys(k for m in men for k in m if k)); many = {k: sum(k in m for m in men) for k in keys}
        for a, b in men: g.add('SquadMembersJson', member, {'UnitId': u, 'ModelFileName': LAUNCH if b == 'JAVELIN' else SNIPER if a in ON_SNIPER else RIFLE, 'PrimaryWeaponId': gun[a][0], 'SpecialWeaponId': gun[b][0] if b else 0, 'DeathPriority': 1 if b else 4 if many[a] > 1 else 2})
        for o, k in enumerate(keys):
            g.add('SquadWeaponsJson', sw, {'UnitId': u, 'WeaponId': gun[k][0], 'Order': o})
            for a, q, i in gun[k][1]: g.add('WeaponAmmunitionsJson', wa, {'UnitId': u, 'WeaponId': gun[k][0], 'AmmunitionId': a, 'Order': i, 'Quantity': q})
        got = [(W[r['PrimaryWeaponId']]['HUDName'], W[r['SpecialWeaponId']]['HUDName'] if r['SpecialWeaponId'] else None) for r in of('SquadMembersJson', u)]
        ok(len(got) == 6 and len(keys) <= 8 and sum(W[gun[k][0]]['Type'] in (61, 62, 63, 64, 65) or 'RocketLauncher' in W[gun[k][0]]['Name'] or 'ATGM' in W[gun[k][0]]['Name'] for k in keys) <= 1, (name, 'six men, at most one launcher', got)); out[name] = {'unit': u, 'men': got}
    M, O = t['ModificationsJson'], t['OptionsJson']; ok(M[SQUADSLOT]['UIName'] == 'Custom_Slot_Squad_loadout', 'the squad loadout slot of Force Recon'); like = next(o for o in O.values() if o and o['ModificationId'] == SQUADSLOT); slot = g.add('ModificationsJson', M[SQUADSLOT], {'Name': 'Squad UKSF Trials Team', 'UnitId': units[0]})
    for n, (name, men) in enumerate(LOADOUTS): g.add('OptionsJson', like, {'ModificationId': slot, 'Name': 'Squad UKSF Trials Team ' + name, 'UIName': name, 'Order': n, 'IsDefault': n == 0, 'ReplaceUnitId': units[n], 'Cost': 0, 'OptionPicture': W[gun[men[0][0]][0]]['HUDIcon'], 'ThumbnailOverride': None, 'PortraitOverride': None, 'ReplaceUnitName': None, 'ConcatenateWithUnitName': None})
    (home,) = [r for r in of('SpecializationAvailabilitiesJson', sabre) if r['SpecializationId'] == SPEC]; c = g.add('SpecializationAvailabilitiesJson', home, {'UnitId': units[0], 'MaxAvailabilityXp0': 1}); rides = [r for r in list(t['TransportAvailabilitiesJson'].values()) if r and r['SpecializationAvailabilityId'] == home['Id']]
    for r in rides: g.add('TransportAvailabilitiesJson', r, {'SpecializationAvailabilityId': c})
    ok(rides and all(U[r['UnitId']]['InfantrySlots'] >= 6 for r in rides) and len({U[u]['Cost'] for u in units}) == 1 and U[units[0]]['Cost'] == U[sabre]['Cost'] and not any(of('SpecializationAvailabilitiesJson', u) for u in units[1:]), ('a seat for each man, one price, one card'))
    rec['uksf_trials_0102'] = {'cost': U[sabre]['Cost'], 'cards': 1, 'new weapons': {NEW[k][0]: (gun[k][0], NEW[k][1]) for k in NEW}, 'loadouts': out}; return rec['uksf_trials_0102']
