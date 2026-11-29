"""Medium CAB (PLA PLAGF Motorized, spec 21) additions (Osama 29 Nov 2026 00:5x PST, thread 1567745029781454889).
- "ZTQ-15 in the tank tab goes to medium CAB spec": ZTQ-15 (906) card 2008168 PLAN Special Forces (20) -> Medium CAB (21); availability
  and category unchanged. It went Medium CAB -> PLAN on 26 Nov (pla_light_brigade_specs_1126.py). ZTQ-15 Recon and ZTQ-15 Light untouched.
- "PLAGF medium Cab gets the J-31": the J-31 (1251) was hidden on 27 Nov (j31_held_1127.py, "hide J-31 from the game first"; that section is
  no longer run). Its one card 2014513 moves Light CAB (70) -> Medium CAB (21), availability unchanged, so the Light CAB stays without it."""
SP_MED, SP_PLAN, SP_LIGHT = 21, 20, 70
ZTQ, ZTQ_CARD, J31, J31_CARD = 906, 2008168, 1251, 2014513


def apply(t, g, ok, rec):
    U, S, SA = t['Units'], t['SpecializationsJson'], t['SpecializationAvailabilitiesJson']
    ok(S[SP_MED]['Name'] == 'PLA PLAGF Motorized' and S[SP_LIGHT]['Name'] == 'PLA PLAGF Light' and S[SP_PLAN]['Name'] == 'PLA PLAN Special Forces', 'specs 20 / 21 / 70')
    r = SA[ZTQ_CARD]
    ok(r['UnitId'] == ZTQ and U[ZTQ]['HUDName'] == 'ZTQ-15' and r['SpecializationId'] == SP_PLAN, ('ZTQ-15 card before', r['SpecializationId']))
    ok(not [x for x in SA.values() if x and x['UnitId'] == ZTQ and x['SpecializationId'] == SP_MED], 'ZTQ-15 not already in Medium CAB')
    g.put('SpecializationAvailabilitiesJson', ZTQ_CARD, {'SpecializationId': SP_MED})
    j = [(i, x['SpecializationId']) for i, x in SA.items() if x and x['UnitId'] == J31]
    ok(U[J31]['HUDName'] == 'J-31' and j == [(J31_CARD, SP_LIGHT)], ('J-31: one card, Light CAB', j))
    g.put('SpecializationAvailabilitiesJson', J31_CARD, {'SpecializationId': SP_MED})
    if U[J31].get('DisplayInArmory') is False: g.put('Units', J31, {'DisplayInArmory': True})
    ok(U[J31].get('DisplayInArmory') is not False, 'J-31 shown in the Armory')
    rec['osama_medium_cab_1129'] = {'ztq15': (ZTQ_CARD, SP_PLAN, SP_MED), 'j31': (J31_CARD, SP_LIGHT, SP_MED, SA[J31_CARD]['MaxAvailabilityXp0'])}
    print('MEDIUM CAB 1129', rec['osama_medium_cab_1129'])
