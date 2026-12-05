"""CM-34 AACV card in the Support tab (Tim Gery 5 Dec 2026 10:4x, #roc: "Add one CM34 AACV to the Support category within the ROC
specialization."). 'ROC CM-34 AACV' is a full copy of the transport-only CM-34 (same price, 30mm turret, two T74, Full Load and Add-on Armor
options, on-board resupply, model) with its own ROC spec row (one card), CategoryType 3 = the Support tab. It is not an infantry transport
card for any squad: the CM-34's transport links stay on the CM-34 only. The CM-34 itself is unchanged (transport-only, no deck card).
Runs inside g.scope('roc') after the CM-33 / CM-34 Armory script, so no earlier ROC row ID moves."""
SRC, NAME, HUD = 'ROC CM-34', 'ROC CM-34 AACV', 'CM-34 AACV'
TEMPLATE = 'ROC CM-11'   # a ROC vehicle card: its spec row is the template (spec, XP columns)
SUPPORT = 3              # CategoryType 3 = Support tab
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')


def apply(t, g, ok, rec):
    U, TA = t['Units'], t['TransportAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    uid_ = {u['Name']: i for i, u in U.items() if u and u.get('Name') in (SRC, NAME, TEMPLATE)}
    src = uid_[SRC]
    links = lambda u: sorted(r['SpecializationAvailabilityId'] for r in TA.values() if r and r['UnitId'] == u)
    src_links = links(src)
    ok(NAME not in uid_ and not rows('SpecializationAvailabilitiesJson', UnitId=src) and src_links and U[src]['CategoryType'] == 2
       and not U[src]['IsUnitModification'], ('CM-34 transport-only before the AACV copy, name free', U[src]['CategoryType']))
    (tsa,) = rows('SpecializationAvailabilitiesJson', UnitId=uid_[TEMPLATE])
    d = dict(U[src]); d.pop('Id'); d.update({'Name': NAME, 'HUDName': HUD, 'CategoryType': SUPPORT})
    uid = g.add('Units', d)
    for tab in LINKS:
        for r in rows(tab, UnitId=src): g.add(tab, r, {'UnitId': uid})
    for m in rows('ModificationsJson', UnitId=src):
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm})
    g.add('SpecializationAvailabilitiesJson', tsa, {'UnitId': uid, 'MaxAvailabilityXp0': 1})
    opts = lambda u: [(o['UIName'], o['Cost'], o['IsDefault']) for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])]
    same = lambda tab, u: sorted(tuple(sorted((k, str(v)) for k, v in r.items() if k not in ('Id', 'UnitId'))) for r in rows(tab, UnitId=u))
    (sa,) = rows('SpecializationAvailabilitiesJson', UnitId=uid)
    ok(all(same(tab, uid) == same(tab, src) for tab in LINKS) and opts(uid) == opts(src) and opts(src)
       and {k: v for k, v in U[uid].items() if k not in ('Id', 'Name', 'HUDName', 'CategoryType')}
           == {k: v for k, v in U[src].items() if k not in ('Id', 'Name', 'HUDName', 'CategoryType')}
       and U[uid]['CategoryType'] == SUPPORT and sa['SpecializationId'] == tsa['SpecializationId'] and sa['MaxAvailabilityXp0'] == 1
       and not links(uid) and links(src) == src_links and not rows('SpecializationAvailabilitiesJson', UnitId=src),
       ('CM-34 AACV = CM-34 copy, one Support card; CM-34 unchanged and transport-only', src, uid, opts(uid)))
    rec['roc_cm34_aacv_1205'] = {'unit': uid, 'copy_of': src, 'hud': HUD, 'cost': U[uid]['Cost'], 'cards': 1, 'category': SUPPORT,
                                 'seats': U[uid].get('InfantrySlots'), 'options': opts(uid),
                                 'abilities': [t['AbilitiesJson'][r['AbilityId']].get('Name') for r in rows('UnitAbilitiesJson', UnitId=uid)]}
    print('ROC CM-34 AACV', rec['roc_cm34_aacv_1205'])
