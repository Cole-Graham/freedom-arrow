"""ROC spec (60) tab points (Osama 27 Dec 2026 23:49 PST, Virgil's channel: "ROC spec, should take 250 pts from vehicles tab to support tab and 250 pts from aircraft tab to support. so its
750 vehicles, 1375 support, 750 aircraft"). It had the points of its template, the USMC. Vehicles 1000 -> 750, aircraft 1000 -> 750, support 875 -> 1375; the total and the slots stay.
Runs after deck_budget_1130. The spec exists in dev builds only."""
ROC, NAME = 60, 'ROC Joint Arms Coastal'
OLD = {'CombatPoints': 1000, 'SupportPoints': 875, 'AirPoints': 1000}
NEW = {'CombatPoints': 750, 'SupportPoints': 1375, 'AirPoints': 750}


def apply(t, g, ok, rec, dev):
    s = t['SpecializationsJson'].get(ROC)
    ok(bool(s) == bool(dev), 'the ROC spec is in dev builds only')
    if not s: return 'no ROC spec in this build'
    ok(s['Name'] == NAME and {k: s[k] for k in OLD} == OLD and sum(OLD.values()) == sum(NEW.values()), ('ROC spec points before', {k: s[k] for k in OLD}))
    same = {k: v for k, v in s.items() if k not in NEW}
    g.put('SpecializationsJson', ROC, NEW); s = t['SpecializationsJson'][ROC]
    ok({k: s[k] for k in NEW} == NEW and {k: v for k, v in s.items() if k not in NEW} == same, 'ROC spec: three tabs changed, nothing else')
    rec['osama_roc_points_1227'] = {'before': OLD, 'after': NEW, 'total': sum(v for k, v in s.items() if k.endswith('Points'))}
    return rec['osama_roc_points_1227']
