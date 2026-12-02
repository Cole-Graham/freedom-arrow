"""PHZ-11 = the Grad's price and loadouts (Osama 1 Dec 2026 19:3x, thread 1572407822849810463 "China cosmetic work": "Can you please make sure
that this unit matches the same cost as a grad because it's identically the same thing right? And it has the same loadouts.").
The PHZ-11 (6024) was a copy of the PHL-11 (922): 100 pts, one 122 mm round, no ammunition choice. The 9K51 Grad (92) is 100 pts with four
warhead options: HE +25 (default), Cluster +75, Incendiary +75, Smoke +0. Both use the RU_BM_21_Grad game body, so the Grad's own launcher
turrets, rounds and options fit the PHZ-11 as they are.
finish() runs after every other data module: it replaces the PHZ-11's turrets and rounds with copies of the Grad's rows, copies the Grad's
warhead options (same prices), and sets the unit price to the Grad's. Card count = the Grad's too (Osama 19:4x "match the grad": 3 -> 2); the card stays in the Heavy CAB. Armour, tracks, sensor and abilities stay
the PHZ-11's.
Next patch only (next_patch.py), like the PHZ-11 itself. Not yet tested in a game."""
import next_patch
PHZ=6024
def _rows(t):
    return lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
def info(t,u):
    rows=_rows(t);U=t['Units'];W,A=t['WeaponsJson'],t['AmmunitionsJson']
    return {'id':u,'name':U[u]['Name'],'cost':U[u]['Cost'],'orig':U[u].get('OriginalCost'),'disp':U[u].get('DisplayInArmory'),'body':U[u].get('ModelFileName'),
            'weapons':[(A[r['AmmunitionId']].get('Name'),r.get('Quantity'),r.get('AmmunitionId')) for r in rows('WeaponAmmunitionsJson',UnitId=u)],
            'opts':[(m['UIName'] if 'UIName' in m else m.get('Name'),o['UIName'],o.get('Cost',0),o.get('Turret0Id'),o.get('IsDefault')) for m in rows('ModificationsJson',UnitId=u) for o in rows('OptionsJson',ModificationId=m['Id'])],
            'cards':[(c['SpecializationId'],c['MaxAvailabilityXp0']) for c in rows('SpecializationAvailabilitiesJson',UnitId=u)]}
def finish(t,g,ok,rec,version):
    if not next_patch.on(version):return
    U=t['Units']
    rows=_rows(t);GRAD=92
    ok(U[GRAD]['Name']=='9K51 Grad' and U[PHZ]['Name']=='PLA PHZ-11' and U[GRAD]['ModelFileName']==U[PHZ]['ModelFileName']=='RU_BM_21_Grad','Grad and PHZ-11 rows, same game body')
    ok(not rows('ModificationsJson',UnitId=PHZ),'PHZ-11 had no loadouts')
    before=info(t,PHZ)
    for tab in ('TurretUnitsJson','WeaponAmmunitionsJson'):
        for r in rows(tab,UnitId=PHZ):g.remove(tab,r['Id'])
        for r in rows(tab,UnitId=GRAD):g.add(tab,r,{'UnitId':PHZ})
        ok(sorted(x.get('TurretId',x.get('AmmunitionId')) for x in rows(tab,UnitId=PHZ))==sorted(x.get('TurretId',x.get('AmmunitionId')) for x in rows(tab,UnitId=GRAD)),(tab,'= the Grad'))
    for m in rows('ModificationsJson',UnitId=GRAD):
        nm=g.add('ModificationsJson',m,{'UnitId':PHZ})
        for o in rows('OptionsJson',ModificationId=m['Id']):g.add('OptionsJson',o,{'ModificationId':nm})
    g.put('Units',PHZ,{'Cost':U[GRAD]['Cost'],'OriginalCost':U[GRAD].get('OriginalCost',0)})
    (gc,)=rows('SpecializationAvailabilitiesJson',UnitId=GRAD);(pc,)=rows('SpecializationAvailabilitiesJson',UnitId=PHZ)
    g.put('SpecializationAvailabilitiesJson',pc['Id'],{k:v for k,v in gc.items() if k.startswith('MaxAvailability')})
    after,grad=info(t,PHZ),info(t,GRAD)
    ok(after['cost']==grad['cost'] and after['weapons']==grad['weapons'] and [o[1:4] for o in after['opts']]==[o[1:4] for o in grad['opts']],'PHZ-11 price, rounds and loadouts = the Grad')
    ok([c[1] for c in after['cards']]==[c[1] for c in grad['cards']],('PHZ-11 cards = the Grad',after['cards'],grad['cards']))
    rec['osama_phz11_grad_1201']={'before':before,'after':after,'grad':grad}
    print('PHZ-11 = GRAD',after)
