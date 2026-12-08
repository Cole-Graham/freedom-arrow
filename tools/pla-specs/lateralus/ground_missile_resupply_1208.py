"""Ground-launched ballistic and cruise missiles: resupply time 60 -> 90 s (Lateralus 8 Dec 2026 07:3x PST, thread 1568104480459722894: "when I
changed all ballistic and cruise missiles from 120 -> 60 second reload, we want to make another adjustment and increase them back up a bit to 90
seconds"). The earlier change was the 0.9.2-dev.8 batch (8c0c1b14, 20 Nov: ResupplyTime x0.5, SupplyCost x0.75 on 16 ground missile rows, with
DF-17/ZF, DF-31A, CTL-181 and CH-901 kept). The same 16 rows, plus the ROC HF-IIE rows that copied those values (dev builds only), go to 90 s;
the rows that were 100 -> 50 (M270A2 PrSM, one Iskander 9M728 row, one ROC HF-IIE row) go to 75, the same 75 % of vanilla (Lateralus 8 Dec
12:2x: "Set those to 75"). SupplyCost is unchanged. Rows never halved (CJ-10, SY-400, DF-21D 120 s) are not touched."""
AMMO = {34: 'ATACMS', 218: '9M723-1F', 219: '9M728', 427: '400mm HE PrSM', 439: '9M79-1F', 440: '9M79-1K', 566: '9M723-1K5', 752: '9M728',
        903: '400mm HE PrSM', 2010363: 'DF-15 conventional test missile ammunition', 2010375: 'DF-21 conventional test missile ammunition',
        2011649: 'YJ-18', 2017443: 'Fire Dragon 480', 2017462: 'Fire Dragon 300', 2017463: 'Fire Dragon 480', 2018727: 'Fire Dragon 280A',
        2900018: 'HF-IIE', 2900019: 'HF-IIE'}
NEW = {60.0: 90.0, 50.0: 75.0}   # current -> new


def apply(t, g, ok, rec):
    A, U, WA = t['AmmunitionsJson'], t['Units'], t['WeaponAmmunitionsJson']
    done = {}
    for aid, h in AMMO.items():
        if aid >= 2900000 and aid not in A: continue   # ROC rows: dev builds only
        a = A[aid]
        ok(a['HUDName'].strip() == h and a['ResupplyTime'] in (60.0, 50.0) and a['TrajectoryType'] in (200, 300), (aid, h, a.get('HUDName'), a.get('ResupplyTime')))
        ok(all(U[r['UnitId']]['Type'] == 4 for r in WA.values() if r and r['AmmunitionId'] == aid and r['UnitId'] in U), (aid, 'ground launchers only'))
        old, cost = a['ResupplyTime'], a['SupplyCost']
        new = NEW[old]
        g.put('AmmunitionsJson', aid, {'ResupplyTime': new})
        ok(A[aid]['ResupplyTime'] == new and A[aid]['SupplyCost'] == cost, (aid, 'time, cost unchanged'))
        done[f'{aid} {h}'] = [old, new]
    for aid in (2010351, 2010399, 2018321, 2019891, 2019099, 2010559, 2010387):   # kept: DF-17/ZF, DF-31A, CTL-181, CH-901, CJ-10, SY-400, DF-21D
        ok(A[aid]['ResupplyTime'] not in (60.0, 50.0, 90.0, 75.0), (aid, A[aid]['HUDName'], 'not changed'))
    rec['ground_missile_resupply_1208'] = done
    ok(sum(v == [50.0, 75.0] for v in done.values()) == (3 if 2900019 in A else 2), ('100 -> 50 rows now 75', done))
    print('GROUND MISSILE RESUPPLY 1208', done)
