"""Lateralus 4 Dec 2026 12:2x PST (thread 1567745029781454889): "can we increase the cone angle to 45?", then 12:3x "change it to 35 degrees instead" - the SEAD seeker cone used by the
radar-off target switch (SeekerSystem, IsTargetWithinSeekerFOV) and by SeadRetarget.cs. Every in-use SEAD round (Seeker 200) with
SeekerAngle 30 -> 35: AGM-88 HARM, Kh-58UShK, LD-8A, TC-2A, Kh-31P (3500 version), YJ-91. Rounds already wider (AGM-122 Sidearm and the
short Kh-31P at 90) are unchanged. Reach (MaxSeekerDistance) unchanged."""


def apply(t, g, ok, rec):
    A, WA = t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    used = {x['AmmunitionId'] for x in WA.values() if x}
    sead = {i: a for i, a in A.items() if a and a.get('Seeker') == 200 and i in used}
    ok(len(sead) >= 8, ('SEAD rounds in use', len(sead)))
    out = {}
    for i, a in sorted(sead.items()):
        if a['SeekerAngle'] == 30.0:
            g.put('AmmunitionsJson', i, {'SeekerAngle': 35.0})
            out[f"{a['HUDName']} {i}"] = '30 -> 35'
        else:
            ok(a['SeekerAngle'] >= 35, (a['HUDName'], i, 'SEAD cone below 35 left unchanged', a['SeekerAngle']))
    ok(out and all(A[i]['SeekerAngle'] >= 35 for i in sead), 'every SEAD cone >= 35')
    rec['lateralus_sead_cone_1204'] = out
    print('SEAD CONE', out)
