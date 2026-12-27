"""Airframe prices, ECM and ECM pods from Osama's "Jet pricing (ECM rule)" tab (cheat sheet 1YzO1xrU…, gid 1276676721), approved 1 Dec 2026 13:5x PST
(thread 1567745029781454889: "apply all the new airframe prices according to my sheet" + "and stat changes of course" + "1. Yes").
- Airframe price = Units.Cost (the sheet's "New airframe price": his override, else the rule price).
- Base ECM = the sheet's New ECM, with his notes: F-21 40 %, Su-47 45 % (stealth untouched), J-16D 40 %, J-11D 40 % ("pods built in"),
  J-15D 40 % (missed on 1 Dec; Osama 27 Dec 02:08 "it should have pods built in and get the ECM bonus"),
  EA-18G 40 %, EA-6B 25 % (every ECM option), F-22 unchanged (coating stays 50 %, Osama 13:29).
- ECM pods (Su-34 note: "all pods cost should be 30 and +10% ecm"): pod ECM = base + 10 %; pure pod price = the sheet's pod-cost column; a bundle
  (missiles + pod) keeps its missiles' price (bundle - today's pure pod) plus the new pod price. Default loadouts unchanged.
- CAP loadouts from his notes: FH-97A Light 20 / Heavy 40, XQ-58A Light 20, J-10C Light 25 / Heavy 90.
- GJ-11 (X-47B note): airframe 140 and Air tab (CategoryType 6); 14:0x: stealth 2.2, sensor and laser/ECM/flares ability = X-47B's. It has no PL-15 loadout, so "+25 each" has nothing to apply to (asked).
- F-16V and F-16C Block 50 ASF: an empty inner-pylons option (his notes).
ECM is linked, not edited: each unit's default/option ability is pointed at an existing ability row that is identical except for its ECM
(ability-row reuse rule); a new row is made only when none exists. Runs before the S-70 = X-47B clone, inside the plb block."""
JETS = {  # uid: (airframe, base ECM, pod ECM or None, pure pod price or None)
    1253: (175, .15, None, None), 1307: (175, .15, None, None), 969: (140, .15, None, None), 916: (155, .30, None, None),
    917: (155, .30, None, None), 1242: (130, .40, None, None), 980: (220, .45, None, None), 168: (175, .30, .40, 30),
    743: (225, .15, .25, 30), 319: (140, .15, .25, 30), 169: (165, .30, .40, 30), 981: (215, .40, None, None),
    289: (150, .30, None, None), 284: (145, .30, .40, 30), 744: (125, .15, None, None), 308: (140, .15, None, None),
    740: (100, .15, .25, 30), 977: (150, .40, None, None), 974: (150, .40, None, None), 742: (230, .40, None, None), 377: (80, .25, None, None),
    315: (220, .15, .25, 30), 465: (135, .15, .25, 30), 312: (135, .15, .25, 30), 285: (115, .15, .25, 30),
    314: (60, .15, .25, 20), 286: (170, .25, .35, 30)}
NO_POD = {377, 742}            # EA-6B: every ECM option is its base ECM; EA-18G: centerline ability is its base ECM
PURE = {'Custom_Option_ECM_pods', 'Custom_Option_ECM_pod', 'Custom_Option_2xECM'}
CAP = {1253: {'Light CAP': 20, 'Heavy CAP': 40}, 1307: {'Light CAP': 20}, 917: {'Light CAP': 25, 'Heavy CAP': 90}}
GJ11, X47 = 967, 969
EMPTY_INNER = (284, 740)


def apply(t, g, ok, rec):
    U, M, O, UA, A = t['Units'], t['ModificationsJson'], t['OptionsJson'], t['UnitAbilitiesJson'], t['AbilitiesJson']
    out = {}
    ecm = lambda a: round(1 - A[a]['ECMAccuracyMultiplier'], 2) if a in A and (A[a].get('ECMAccuracyMultiplier') or 0) > 0 else None
    made = {}

    def link(old, want):
        if ecm(old) == round(want, 2): return old
        key = (old, round(want, 2))
        if key in made: return made[key]
        base = {k: v for k, v in A[old].items() if k not in ('Id', 'Name', 'ECMAccuracyMultiplier')}
        mult = round(1 - want, 2)
        same = sorted(a['Id'] for a in A.values() if a and abs((a.get('ECMAccuracyMultiplier') or 0) - mult) < 1e-6
                      and {k: v for k, v in a.items() if k not in ('Id', 'Name', 'ECMAccuracyMultiplier')} == base)
        made[key] = same[0] if same else g.add('AbilitiesJson', A[old], {'ECMAccuracyMultiplier': mult,
                                                                        'Name': f"{A[old]['Name']} (FA ECM {round(want * 100)})"})
        return made[key]

    for uid, (air, base, pod, podcost) in JETS.items():
        u = U[uid]; ok(u.get('OriginalCost', 0) == 0, ('OriginalCost set', uid)); r = out[u['HUDName'].strip()] = {}
        if u['Cost'] != air: r['airframe'] = (u['Cost'], air); g.put('Units', uid, {'Cost': air})
        remap = {}
        # default abilities with ECM
        for ua in [x for x in UA.values() if x and x['UnitId'] == uid]:
            a = ua['AbilityId']
            if A.get(a, {}).get('IsDefault') and ecm(a):
                n = link(a, base)
                if n != a: remap.setdefault(a, set()).add(n); r.setdefault('default ECM', []).append((ecm(a), base))
        # option abilities with ECM
        mods = {m['Id'] for m in M.values() if m and m['UnitId'] == uid}
        opts = [o for o in O.values() if o and o['ModificationId'] in mods]
        for o in opts:
            for k in ('Ability1Id', 'Ability2Id', 'Ability3Id'):
                a = o.get(k)
                if not a or not ecm(a): continue
                ispod = uid not in NO_POD and pod is not None and 'ECM' in (str(o['UIName']) + str(o['Name'])).upper() \
                    and o['UIName'] != 'Custom_Option_Default' and not str(o['Name']).endswith('Base')
                want = pod if ispod else base
                n = link(a, want)
                if n != a: remap.setdefault(a, set()).add(n); g.put('OptionsJson', o['Id'], {k: n}); r.setdefault('option ECM', []).append((o['UIName'], ecm(a), want))
        # UnitAbilities: the unit must list every ability its defaults/options use
        used = set()
        for ua in [x for x in UA.values() if x and x['UnitId'] == uid]:
            if not (A.get(ua['AbilityId'], {}).get('IsDefault') and ua['AbilityId'] in remap): continue
            n = next(iter(remap[ua['AbilityId']])); g.put('UnitAbilitiesJson', ua['Id'], {'AbilityId': n})
        for o in [o for o in O.values() if o and o['ModificationId'] in mods]:
            used |= {o[k] for k in ('Ability1Id', 'Ability2Id', 'Ability3Id') if o.get(k)}
        have = {x['AbilityId'] for x in UA.values() if x and x['UnitId'] == uid}
        tmpl = next(x for x in UA.values() if x and x['UnitId'] == uid)
        for a in sorted(used - have): g.add('UnitAbilitiesJson', tmpl, {'UnitId': uid, 'AbilityId': a}); r.setdefault('linked', []).append(a)
        # pod prices
        if podcost is not None:
            for mid in mods:
                so = [o for o in opts if o['ModificationId'] == mid]
                pure = [o for o in so if o['UIName'] in PURE]
                if not pure: continue
                old_pure = pure[0]['Cost']
                for o in so:
                    if 'ECM' not in str(o['UIName']).upper() or o['UIName'] == 'Custom_Option_Default': continue
                    new = podcost if o['UIName'] in PURE else o['Cost'] - old_pure + podcost
                    ok(new > 0, ('pod price', uid, o['Id'], new))
                    if new != o['Cost']: r.setdefault('pod price', []).append((o['UIName'], o['Cost'], new)); g.put('OptionsJson', o['Id'], {'Cost': new})
    # CAP loadouts
    for uid, want in CAP.items():
        mods = {m['Id'] for m in M.values() if m and m['UnitId'] == uid}
        for name, cost in want.items():
            hit = [o for o in O.values() if o and o['ModificationId'] in mods and str(o['UIName']).startswith(name)]
            ok(len(hit) == 1, ('CAP option', uid, name, [o['UIName'] for o in hit]))
            out[U[uid]['HUDName'].strip()].setdefault('CAP', []).append((hit[0]['UIName'], hit[0]['Cost'], cost))
            g.put('OptionsJson', hit[0]['Id'], {'Cost': cost})
    # GJ-11
    ok(U[GJ11]['HUDName'].strip() == 'GJ-11', ('GJ-11 id', U[GJ11]['HUDName']))
    out['GJ-11'] = {'airframe': (U[GJ11]['Cost'], 140), 'CategoryType': (U[GJ11]['CategoryType'], U[X47]['CategoryType'])}
    g.put('Units', GJ11, {'Cost': 140, 'CategoryType': U[X47]['CategoryType']})
    # Osama 1 Dec 14:0x: "GJ-11 remove its ground optics and make it match the X-47B, stealth to 2.2 and give it laser and ECM and flares just like
    # the X-47B". Stealth 2.2 in the card = raw 1/2.2 = 0.4545, the X-47B's value; sensor and default ability (laser + 15 % ECM + flares, set above)
    # are linked to the X-47B's rows.
    ok(abs(1 / 2.2 - U[X47]['Stealth']) < 1e-3, ('X-47B stealth is not 2.2', U[X47]['Stealth']))
    st = {k: U[X47][k] for k in ('Stealth', 'CurrentStealth')}
    out['GJ-11']['stealth'] = (U[GJ11]['Stealth'], st['Stealth']); g.put('Units', GJ11, st)
    for tab, col in (('SensorUnitsJson', 'SensorId'), ('UnitAbilitiesJson', 'AbilityId')):
        src = sorted(r[col] for r in t[tab].values() if r and r['UnitId'] == X47)
        dst = sorted((r[col], r['Id']) for r in t[tab].values() if r and r['UnitId'] == GJ11)
        ok(len(src) == len(dst) == 1, (tab, 'GJ-11/X-47B row count', src, dst))
        if src[0] != dst[0][0]: out['GJ-11'][tab] = (dst[0][0], src[0]); g.put(tab, dst[0][1], {col: src[0]})
    # empty inner pylons
    for uid in EMPTY_INNER:
        mod = [m for m in M.values() if m and m['UnitId'] == uid and m['UIName'] == 'Custom_Slot_Inner_pylons']
        ok(len(mod) == 1, ('inner pylons slot', uid)); mod = mod[0]
        so = [o for o in O.values() if o and o['ModificationId'] == mod['Id']]
        if any(o['UIName'] == 'Custom_Option_Empty' for o in so): continue
        tpl = max(so, key=lambda o: o['Id'])
        turrets = {f'Turret{i}Id': 160 for i in range(1, 13) if tpl.get(f'Turret{i}Id')}
        nid = g.add('OptionsJson', tpl, {'Name': mod['Name'].replace('Weapons ', '') + ' Empty', 'UIName': 'Custom_Option_Empty', 'OptionPicture': 'EMPTY',
                                         'Cost': 0, 'IsDefault': False, 'MobilityId': 0, 'Order': max((o.get('Order') or 0) for o in so) + 1, **turrets})
        out[U[uid]['HUDName'].strip()]['empty inner pylons'] = nid
    rec['osama_jet_ecm_1201'] = out
    for k, v in out.items(): print('JET', k, v)
