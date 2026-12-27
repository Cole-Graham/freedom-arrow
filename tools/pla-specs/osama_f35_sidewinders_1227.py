"""F-35A, F-35B, F-35C and F-35A TR3: the Sidewinders move from wingtip points the model does not have into a bay (Osama 27 Dec 2026 00:00-00:13,
Virgil's channel: "why are wingtip Aim-9's on the f-35 still missing?", "we've been trying to solve this for so long", "can we make it so instead of 2 bay
stations with an aim-120 each, it's 2 aim-120's in one bay?", "isn't that the more sane option?", "I don't want any of the AIM-120's or 9's displayed",
"visually", "add it to the next rc").

Before: every bay option carried one AMRAAM of its own on the bay's second station (mounts 3 and 4; F-35B 2 and 3), and the "Wingtips" slot of 0.6 dev.52
(8 Nov) put two Sidewinders on mounts 5 and 6. The game's F-35 models have mounts 0 to 4 only, so those Sidewinders never showed
(check_mount_weapons.py: "never confirmed in a game").
Now, on mounts the models have:
- the port bay's second station holds both AMRAAM, on one mount without a model (the game's own double AMRAAM weapon);
- the starboard bay's second station is the Sidewinder slot: empty, or two AIM-9 on one mount without a model (the game's own double Sidewinder weapon), +20
  as before;
- mounts 5 and 6 are used by no option any more; the links to the wingtip pylon and its single Sidewinder weapon are removed.
Nothing of these four missiles is drawn (the game does the same for the cruise missile in the B-2's bay, 'BayTurret B2 AGM181A Nuke'). What a bay's main
station shows is unchanged. Counts are unchanged: two AMRAAM that come with the plane, two Sidewinders as an option, the bay loadouts.
The slot keeps its name ("Wingtips") and its two options keep their numbers, so saved decks keep their choice. The F-35B of Japan and Korea have no
Sidewinder slot and the British F-35 have packages: not touched.
Runs after osama_malice_1226 (its two options are bay options too). New rows last in the plb block. Not seen in a game."""
UNITS = {294: 'F-35A', 295: 'F-35B', 741: 'F-35C', 6025: 'F-35A TR3'}
AMRAAM1, AMRAAM2, AIM9X2, AIM9TIP, EMPTY, TIP_WEAPON, AMRAAM2_WEAPON, AIM9X2_WEAPON = 173, 573, 172, 300, 160, 113, 231, 378
PORT, STARBOARD, TIPS = 'Custom_Slot_Portside_bay', 'Custom_Slot_Starboard_bay', 'Custom_Slot_Wingtips'
SLOTS = [f'Turret{n}Id' for n in range(21)]


def apply(t, g, ok, rec):
    U, T, M, O, W = t['Units'], t['TurretsJson'], t['ModificationsJson'], t['OptionsJson'], t['WeaponsJson']
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    weapons = lambda turret: [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=turret)]
    ok(T[AMRAAM2]['Name'] == 'PylonTurret AMRAAM x2 Alt' and weapons(AMRAAM2) == [AMRAAM2_WEAPON] and W[AMRAAM2_WEAPON]['MagazineSize'] == 2
       and T[AIM9X2]['Name'] == 'PylonTurret AIM9 x2' and weapons(AIM9X2) == [AIM9X2_WEAPON] and W[AIM9X2_WEAPON]['MagazineSize'] == 2
       and T[AIM9TIP]['Name'] == 'PylonTurret AIM9 Wingtip' and weapons(AIM9TIP) == [TIP_WEAPON] and T[EMPTY]['Name'] == 'Turret Empty' and not weapons(EMPTY),
       'the double AMRAAM, the double Sidewinder, the wingtip Sidewinder and the empty mount of the game')
    with g.scope('plb'):   # reserved block of the live China and later rows: no other row number moves
        amraam = g.add('TurretsJson', T[AMRAAM2], {'Name': 'BayTurret F35 AMRAAM x2 NoModel', 'ModelFileName': ''})
        g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=AMRAAM2)[0], {'TurretId': amraam})
        aim9 = g.add('TurretsJson', T[AIM9X2], {'Name': 'BayTurret F35 AIM9 x2 NoModel', 'ModelFileName': ''})
        g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=AIM9X2)[0], {'TurretId': aim9})
        out = {}
        for uid, hud in UNITS.items():
            ok(U[uid]['HUDName'].strip() == hud, (uid, hud))
            mods = {m['UIName']: m for m in rows('ModificationsJson', UnitId=uid)}
            ok(set(mods) == {PORT, STARBOARD, TIPS}, (hud, 'two bays and the wingtip slot', sorted(mods)))
            port, star, tips = (rows('OptionsJson', ModificationId=mods[k]['Id']) for k in (PORT, STARBOARD, TIPS))
            # the second station of a bay: the mount that holds one AMRAAM in every option of the bay (the main station changes with the option)
            second = lambda opts: [k for k in SLOTS if all(o.get(k) == AMRAAM1 for o in opts)]
            a, b = second(port), second(star)
            ok(len(a) == 1 and len(b) == 1 and a != b, (hud, 'one second station a bay, each with one AMRAAM', a, b))
            empty = [o for o in tips if {k: o[k] for k in SLOTS if o.get(k)} == {'Turret5Id': EMPTY, 'Turret6Id': EMPTY}]
            two = [o for o in tips if {k: o[k] for k in SLOTS if o.get(k)} == {'Turret5Id': AIM9TIP, 'Turret6Id': AIM9TIP}]
            ok(len(tips) == 2 and len(empty) == 1 and len(two) == 1 and empty[0]['IsDefault'] and not two[0]['IsDefault'], (hud, 'wingtip slot: empty by default, or two Sidewinders on mounts 5 and 6'))
            for o in port: g.put('OptionsJson', o['Id'], {a[0]: amraam})
            for o in star: g.put('OptionsJson', o['Id'], {b[0]: 0})
            g.put('OptionsJson', empty[0]['Id'], {'Turret5Id': 0, 'Turret6Id': 0, b[0]: EMPTY})
            g.put('OptionsJson', two[0]['Id'], {'Turret5Id': 0, 'Turret6Id': 0, b[0]: aim9})
            link = rows('TurretUnitsJson', UnitId=uid, TurretId=AMRAAM1)[0]
            g.add('TurretUnitsJson', link, {'TurretId': amraam}); g.add('TurretUnitsJson', link, {'TurretId': aim9})
            ok(len(rows('TurretUnitsJson', UnitId=uid, TurretId=EMPTY)) == 1, (hud, 'the empty mount is linked'))
            if not rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=AMRAAM2_WEAPON):
                g.add('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', WeaponId=AMRAAM2_WEAPON)[0], {'UnitId': uid})
            g.add('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', WeaponId=AIM9X2_WEAPON)[0], {'UnitId': uid})
            out[hud] = {'amraam_on': a[0], 'sidewinders_on': b[0], 'options': [empty[0]['Id'], two[0]['Id']], 'bay_options': len(port) + len(star)}
    for uid, hud in UNITS.items():
        # the wingtip pylon and its weapon are used by no option of these planes any more
        for r in rows('TurretUnitsJson', UnitId=uid, TurretId=AIM9TIP): g.remove('TurretUnitsJson', r['Id'])
        for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=TIP_WEAPON): g.remove('WeaponAmmunitionsJson', r['Id'])
        opts = [o for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])]
        used = {k for o in opts for k in SLOTS if o.get(k)}; body = {'Turret0Id', 'Turret1Id', 'Turret2Id', 'Turret3Id', 'Turret4Id'}
        ok(used <= body and not any(o.get(k) in (AIM9TIP, AMRAAM1) and k in (out[hud]['amraam_on'], out[hud]['sidewinders_on']) for o in opts for k in SLOTS), (hud, 'only mounts the model has', sorted(used - body)))
        linked = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)}; armed = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
        need = {o[k] for o in opts for k in SLOTS if o.get(k)}
        ok(need <= linked and all(w in armed for x in need for w in weapons(x)), (hud, 'every mount of an option is linked and has its rounds', sorted(need - linked)))
        port = [o for o in opts if M[o['ModificationId']]['UIName'] == PORT]; star = [o for o in opts if M[o['ModificationId']]['UIName'] == STARBOARD]
        ok(all(o[out[hud]['amraam_on']] == amraam for o in port) and all(not o.get(out[hud]['sidewinders_on']) for o in star), (hud, 'both AMRAAM in the port bay, the starboard second station free for the slot'))
    ok(not (T[amraam]['ModelFileName'] or T[aim9]['ModelFileName']), 'neither mount has a model')
    rec['osama_f35_sidewinders_1227'] = {'amraam_mount': amraam, 'sidewinder_mount': aim9, 'planes': out}
    return rec['osama_f35_sidewinders_1227']
