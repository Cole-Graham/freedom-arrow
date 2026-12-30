"""Pacific Union, a new nation (country 6), with two Korean and two Japanese specs. Osama 30 Dec 2026 01:37 to 01:51 PST, passed on by Virgil (V421, V423, V424): "this is the pacific union", "for
previews ... Korea and Japan specs"; flag FA_PACIFIC_UNION_FLAG (sun over waves, his second picture, "Use this flag instead").
- A preview like Eurocorp: every spec name ends in "(Preview)", battlegroup size 0, so it is for looking at in the Arsenal; PreviewDots.cs locks CREATE.
- Dev builds only. PUBLIC = True is the one step that puts it into a release in place of "Blue Dragon (Preview)"; that needs Osama's word (Virgil V423, 1). Units on dev-only-units.json stay out of a release either way.
- Blue Dragon (spec 23, USA) is the same idea of November. One unit has one country, so its cards move here with their numbers (saved decks have none: it was never playable) and the empty spec hides.
- Type 10 has no card for now (V423, 2: the Japanese tanks are "tanks, but not strong ones").
Later: Taiwan and an Australian mechanized spec join (his words). Rows come from the 'pacific' reserved block."""
PUBLIC = False
COUNTRY, OLD, TEMPLATE = 6, 23, 90   # OLD: Blue Dragon; TEMPLATE: Italy (Preview), battlegroup size 0
MARINES, ARMORED, MECH, SOG = 110, 111, 112, 113
SPECS = {   # id: (internal name, shown name, icon, description)
    MARINES: ('PU Korea Marines Preview', 'Korea: 2nd Marine Division "Blue Dragon" (Preview)', 'FA_US_BLUE_DRAGON', 'PREVIEW. Republic of Korea Marine Corps with Army, Navy and Air Force support; stats, models and prices are a first proposal.'),
    ARMORED: ('PU Korea Armored Preview', 'Korea: Capital Mechanized Infantry Division (Preview)', 'FA_KR_ARMORED', 'PREVIEW. Korean tanks and infantry fighting vehicles; stats, models and prices are a first proposal.'),
    MECH: ('PU Japan Mechanized Preview', 'Japan: 2nd Division (Preview)', 'FA_JP_MECH', 'PREVIEW. Japanese mechanized and motorized infantry with light tanks; stats, models and prices are a first proposal.'),
    SOG: ('PU Japan Special Forces Preview', 'Japan: Special Operations Group (Preview)', 'FA_JP_SOG', 'PREVIEW. Japanese special forces, amphibious and airborne troops; stats, models and prices are a first proposal.'),
}
MOVES = {   # internal name: spec, or None = no card for now
    'K263 Vulcan': MARINES, 'M48A5K': MARINES, 'F-35B (ROKN)': MARINES, 'KF-21 Block 1': MARINES,
    'K2 Black Panther': ARMORED, 'K21 KNIFV': ARMORED, 'TEST KR K21 105': ARMORED, 'TEST KR AS21 Redback': ARMORED, 'K200 KIFV': ARMORED, 'KR K-SAM Chunma': ARMORED, 'T-80U (ROK)': ARMORED,
    'KF-21 Boramae': ARMORED, 'BD Korean Riflemen': ARMORED,
    'Type 90': MECH, 'Type 16 MCV': MECH, 'Type 89 FV': MECH, 'Type 87 AW': MECH, 'Type 93 Kin-SAM': MECH, 'TEST JP Type 87 RCV': MECH, 'TEST JP RCV (P)': MECH, 'BD Japanese Riflemen': MECH,
    'F-2A': SOG,
    'Type 10': None,
}


def apply(t, g, ok, rec, dev):
    if not (dev or PUBLIC): return 'not in this build (Blue Dragon stays)'
    C, S, SA, TA, U = (t[k] for k in ('CountriesJson', 'SpecializationsJson', 'SpecializationAvailabilitiesJson', 'TransportAvailabilitiesJson', 'Units'))
    ok(COUNTRY not in C and not any(s in S for s in SPECS), 'country 6 and specs 110 to 113 free')
    ok(S[OLD]['UIName'] == 'Blue Dragon (Preview)' and S[TEMPLATE]['UIName'].endswith('(Preview)') and not any(v for k, v in S[TEMPLATE].items() if k.endswith(('Slots', 'Points'))), 'Blue Dragon; Italy preview with battlegroup size 0')
    g.put('CountriesJson', COUNTRY, {**{k: v for k, v in C[5].items() if k != 'Id'}, 'Name': 'Pacific Union', 'UIName': 'Pacific Union (Preview)', 'FlagFileName': 'FA_PACIFIC_UNION_FLAG'})
    for i, (name, ui, icon, text) in SPECS.items():
        g.put('SpecializationsJson', i, {**{k: v for k, v in S[TEMPLATE].items() if k != 'Id'}, 'Name': name, 'UIName': ui, 'Icon': icon, 'UIDescription': text, 'CountryId': COUNTRY, 'ShowInHangar': True})
    cards = {U[r['UnitId']]['Name']: i for i, r in SA.items() if r and r['SpecializationId'] == OLD}
    ok(set(cards) == set(MOVES), ('every Blue Dragon card has a place', set(cards) ^ set(MOVES)))
    for name, spec in MOVES.items():
        card = cards[name]; uid = SA[card]['UnitId']
        ok([i for i, r in SA.items() if r and r['UnitId'] == uid] == [card], (name, 'one card'))
        g.put('Units', uid, {'CountryId': COUNTRY})
        if spec: g.put('SpecializationAvailabilitiesJson', card, {'SpecializationId': spec}); continue
        for i in [i for i, r in TA.items() if r and r['SpecializationAvailabilityId'] == card]: g.remove('TransportAvailabilitiesJson', i)
        g.remove('SpecializationAvailabilitiesJson', card); g.put('Units', uid, {'DisplayInArmory': False})
    g.put('SpecializationsJson', OLD, {'ShowInHangar': False})
    out = {S[i]['UIName']: sorted(U[r['UnitId']]['HUDName'] for r in SA.values() if r and r['SpecializationId'] == i) for i in SPECS}
    ok(not any(r and r['SpecializationId'] == OLD for r in SA.values()) and all(out.values()), 'Blue Dragon is empty, each new spec has a card')
    ok(all(U[r['UnitId']]['CountryId'] == COUNTRY for r in SA.values() if r and r['SpecializationId'] in SPECS), 'every card of the specs is Pacific Union')
    rec['pacific_union_1230'] = out
    return {k: len(v) for k, v in out.items()}
