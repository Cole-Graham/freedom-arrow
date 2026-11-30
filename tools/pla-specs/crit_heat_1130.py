"""HEAT crit rounds (Osama 30 Nov 2026 14:2x: "HEAT crit should also affect infantry AT"; "it should be KE crit (tank cannons) or HEAT crit
(inf and ground launchers only)"). Writes the set the runtime uses (UserData/FreedomArrow/crit-heat.json): every HEAT round that is not top
attack, flies direct or guided (trajectory 10 or 100-120), can hit vehicles with at least 100 penetration, is a launcher round (an infantry
rocket, ATGM or gun-launched missile, not a gun shell, grenade, mortar or SAM), and is carried only by infantry or ground vehicles.
Rounds that any helicopter or plane carries stay out, so air-launched missiles never get the front/side HEAT crit. Tank cannons keep the
tank-gun (KE) crit instead."""
import collections
GROUND={2,4,32};AIR={8,16}
def tank_gun(a):
    if a.get('TrajectoryType')!=10 or a.get('ArmorTargeted') not in (1,2) or not a.get('Name'):return False
    w=a['Name'].split()
    if not any(x in ('AP','APFSDS','HEAT','HEAT-MP') for x in w):return False
    if 'Round' in w:
        i=w.index('Round')
        if i+1<len(w):return w[i+1].isdigit() and int(w[i+1])>=100
        return i==0 and len(w)>2
    if 'mm' in w and w[0]=='PLA':
        i=w.index('mm');return i>0 and w[i-1].isdigit() and int(w[i-1])>=100
    return False
MINPEN=100
def launcher(a):
    n=a['Name'];w=n.split();low=n.lower()
    if not(int(a.get('TargetType') or 0)&4) or (a.get('PenetrationAtMinRange') or 0)<MINPEN:return False
    if w[0] in ('Round','Shell','Grenade','InfGrenade','Special') or n.startswith('Missile AA') or ' Round ' in n or 'Mortar' in n:return False
    if w[0] in ('PLA','ROC') and 'mm' in w and not any(k in low for k in ('missile','rocket','launcher','rpg','pf-','recoilless','hj-')):return False
    if a.get('TrajectoryType')==10 and 'gun' in low and 'missile' not in low:return False
    return True
def build(t,ok,rec):
    U=t['Units'];A=t['AmmunitionsJson'];car=collections.defaultdict(set)
    for r in t['WeaponAmmunitionsJson'].values():
        u=U.get(r.get('UnitId'))
        if u:car[r['AmmunitionId']].add(u['Type'])
    ids=[];shared=[]
    for a in A.values():
        if a.get('ArmorTargeted')!=2 or not a.get('Damage') or a.get('IsTopArmorArmorAttack') or tank_gun(a):continue
        if not(a.get('TrajectoryType')==10 or 100<=(a.get('TrajectoryType') or 0)<=120):continue
        if not launcher(a):continue
        c=car.get(a['Id'],set())
        if not c&GROUND:continue
        if c&AIR:shared.append(a['Id']);continue
        ids.append(a['Id'])
    ids.sort()
    for need in (63,5,2018802):ok(need in ids,f'crit-heat: ground round {need} missing')   # Kornet, TOW-2A, HJ-8H
    for air in (13,164,83):ok(air not in ids,f'crit-heat: air-launched round {air} listed')   # Hellfire Longbow, Hellfire, Vikhr
    rec['crit_heat']=dict(rounds=len(ids),shared_with_aircraft=sorted(shared))
    return {'note':'Rounds that can take a front/side HEAT crit (AtgmCritDamage in FAConquestPrototype/settings.json). Built by tools/pla-specs/crit_heat_1130.py.','ammo':ids}
