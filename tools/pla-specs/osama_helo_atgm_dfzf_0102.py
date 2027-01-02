"""Two orders of Osama, 2 Jan 2027, from his running match, for the next patch after 1.0.1 (Virgil V1144).
1. 03:43: "chinese helo atgms should be 12 damage akd-10 and the long range ones even akd-9". AKD-9, AKD-10, AKD-11 and HJ-8 were at 12 already (1.0.1, build 635). The one that was not is the long-range CM-501GA of the Z-21, at 10.5 since
   3 Dec 2026 (osama_cm501_javelin_1203.py: the Javelin's numbers, his word then). Damage only: penetration 140, range and targets stay.
2. 03:46: "give china 2x DFZF availability next patch". The card DF-17/ZF (PLARF Rocket Conscript Force, its only one): 1 -> 2. The price stays."""
ATGM = {'PLA air AKD-9', 'PLA air AKD-10', 'PLA AR-2000 AKD-11', 'PLA air HJ-8', 'PLA air CM-501GA'}; LONG, DAMAGE, DFZF = 'PLA air CM-501GA', 12.0, 'PLA Catalogue DF-17'


def apply(t, g, ok, rec):
    U, A = t['Units'], t['AmmunitionsJson']; helos = {i for i, u in U.items() if u and u['Type'] == 8 and u['CountryId'] == 4 and u['DisplayInArmory']}
    # every guided round on a Chinese helicopter in the Armory that goes for vehicles alone (TargetType 36): a new one must be looked at here
    mine = {r['AmmunitionId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in helos}; at = {A[a]['Name']: a for a in mine if A[a]['TrajectoryType'] == 110 and A[a]['TargetType'] == 36 and A[a]['GroundRange'] > 0}
    ok(set(at) == ATGM, ('anti-tank missiles of the Chinese helicopters', sorted(at))); before = {n: A[a]['Damage'] for n, a in at.items()}; ok(before == {n: 10.5 if n == LONG else DAMAGE for n in ATGM}, ('damage before', before))
    g.put('AmmunitionsJson', at[LONG], {'Damage': DAMAGE}); ok({A[a]['Damage'] for a in at.values()} == {DAMAGE}, 'all at 12')
    u, = [i for i, x in U.items() if x and x['Name'] == DFZF]; cards = [r for r in t['SpecializationAvailabilitiesJson'].values() if r and r['UnitId'] == u]; ok(len(cards) == 1 and cards[0]['MaxAvailabilityXp0'] == 1, ('DF-17/ZF cards', cards))
    g.put('SpecializationAvailabilitiesJson', cards[0]['Id'], {'MaxAvailabilityXp0': 2})
    rec['osama_helo_atgm_dfzf_0102'] = out = {'damage before': before, 'CM-501GA': DAMAGE, 'DF-17/ZF': {'unit': u, 'card': cards[0]['Id'], 'number': [1, 2]}}; return out
