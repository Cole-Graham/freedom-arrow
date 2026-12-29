"""Boxer CRV, Osama 28 Dec 2026, 21:43 PST: "Boxer CRV move to German Armored spec RECON ONLY", "it's a recon vehicle" (V246).
The card goes to the recon tab of the Germany preview. It leaves the Dutch / German marines (NL Boxer CRV in osama_units_out_1228.OUT: take that name out of the list to keep the Dutch card, also as recon).
Optics: Very Good, 1,950 m, as the other recon vehicles with an autocannon on a hull of this size (M3A3 CFV, ZZC-07); it had 1,050. Stealth stays 1.0, as theirs.
Price 75 -> 90: the base game's step for the same optics on the same vehicle is 15 (M2A3 Bradley 65, M3A3 CFV 80). Role 13 = recon vehicle, as the BRM-3K. The four seats and the squads that ride in it stay."""
WAS, NOW, OPTICS, NAMES = 75, 90, 'Very Good Optics', ('DE Boxer CRV', 'NL Boxer CRV')


def apply(t, g, ok, rec):
    U, S = t['Units'], t['SensorsJson']; rows = lambda tab, **kw: [r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())]; out = {}
    m3, = [i for i, u in U.items() if u and u.get('Name') == 'M3A3 CFV']; s = rows('SensorUnitsJson', UnitId=m3)[0]['SensorId']; ok(S[s]['Name'] == OPTICS and S[s]['OpticsGround'] == 1950, (OPTICS, S[s]['OpticsGround']))
    for name in NAMES:
        ids = [i for i, u in U.items() if u and u.get('Name') == name]
        if not ids: continue
        u, = ids; q, = rows('SensorUnitsJson', UnitId=u); ok(U[u]['Cost'] == WAS and U[u]['CategoryType'] == 2 and S[q['SensorId']]['OpticsGround'] == 1050 and U[u]['Stealth'] == 1, (name, 'as in dev.11', U[u]['Cost'], S[q['SensorId']]['OpticsGround']))
        g.put('SensorUnitsJson', q['Id'], {'SensorId': s}); g.put('Units', u, {'CategoryType': 0, 'Role': 13, 'Cost': NOW}); out[name] = {'unit': u, 'cost': NOW, 'optics': S[s]['OpticsGround'], 'specs': [r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=u)]}
    rec['osama_boxer_recon_1228'] = out; return out
