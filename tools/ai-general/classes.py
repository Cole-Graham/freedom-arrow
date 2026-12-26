# the classes the general is told instead of names (Osama 25 Dec 2026: "I'd generalize it like heavy tank, super heavy tank, light tank", "AT infantry (for atgm), elite infantry, line infantry, etc"). The same rule as AiClass.cs, over the tables of
# teams.py; to show which unit falls where and to check the log line "FA_GENERAL classes" of a match against it. usage: classes.py [-a] [RUN: only the units both sides had in that match]; classes.py --check FILE: against the list of "ai-sim TABLES SPAAG classes", which is the code of the game
import json,sys,collections,functools
import teams,report
r=lambda n:json.load(open(teams.D+n+'.json'))
GROUND=1|2|4|32
@functools.lru_cache(None)
def facts():
    U={u['Id']:u for u in r('Units')}; A={a['Id']:a for a in r('ArmorsJson')}; mod={m['Id']:m['UnitId'] for m in r('ModificationsJson')}; O=r('OptionsJson'); armor={}
    for x in r('UnitArmorsJson'): armor[x['UnitId']]=A.get(x['ArmorId'],{}).get('KinArmorFront') or 0
    T=collections.defaultdict(set); D={t['Id']:t for t in r('TurretsJson')}
    for x in r('TurretUnitsJson'):
        if D.get(x['TurretId'],{}).get('IsDefault'): T[x['UnitId']].add(x['TurretId'])
    opt=collections.defaultdict(set); slot=collections.defaultdict(list)   # slot: the loadout a unit comes with when no option is marked, the cheapest one
    for o in O:
        u=mod.get(o['ModificationId']); ts={o[f'Turret{k}Id'] for k in range(21) if o.get(f'Turret{k}Id')}
        if o.get('IsDefault'):
            T[u]|=ts
            if o.get('ArmorId') in A: armor[u]=A[o['ArmorId']]['KinArmorFront']
        if not o.get('ReplaceUnitId'): opt[u]|=ts; slot[u,o['ModificationId']].append((not o.get('IsDefault'),o.get('Cost') or 0,len(slot[u,o['ModificationId']]),ts))
    first=collections.defaultdict(set)
    for (u,_),l in slot.items(): first[u]|=min(l,key=lambda q:q[:3])[3]
    W=collections.defaultdict(set); [W[x['TurretId']].add(x['WeaponId']) for x in r('TurretWeaponsJson')]; G={w['Id']:w for w in r('WeaponsJson')}; M={a['Id']:a for a in r('AmmunitionsJson')}
    kids=collections.defaultdict(set); [kids[t['ParentTurretId']].add(t['Id']) for t in D.values() if t.get('ParentTurretId')]
    ammo=collections.defaultdict(list); [ammo[x['UnitId']].append((x['WeaponId'],M.get(x['AmmunitionId']))) for x in r('WeaponAmmunitionsJson')]
    f={}
    for u in U:
        ts=set(T[u]); ts|={k for t in ts for k in kids[t]}; ws={w for t in ts for w in W[t]}; ot=opt[u]|{k for t in opt[u] for k in kids[t]}; ow={w for t in ot for w in W[t]}; fw={w for t in first[u]|{k for t in first[u] for k in kids[t]} for w in W[t]}; q=dict(cannon=False,missile=False,ground=False)
        for w,a in ammo[u]:
            if not a or w not in G: continue
            ty=G[w].get('Type'); gun=ty in(114,110)
            if gun and a['PenetrationAtGroundRange']>=40 and w in ws|ow: q['cannon']=True
            if w in fw and ty!=116 and (a.get('Seeker') or 0)>0 and a['TargetType']&(8|16) and not a['TargetType']&GROUND: q['missile']=True
            if w not in ws: continue
            plane=ty==116 or G[w]['Name'].startswith('PlaneGun')
            if not plane and a['TargetType']&(8|16) and (a.get('Seeker') or 0) not in(0,200): q['missile']=True
            if not plane and a['TargetType']&GROUND: q['ground']=True
        f[u]=q
    return U,armor,f
P=functools.lru_cache(None)(report.prices)
def cls(i):
    U,armor,F=facts(); u=U.get(i)
    if not u: return '?'
    t,o,ke,p,f=u['Type'],u['Role'],armor.get(i,0),P().get(i,0),F[i]; recon=u['CategoryType']==RECON
    if t==2:
        n,men,at,team=teams.table().get(i,('',0,0,False))
        if o==34: return 'AA infantry'
        if o in(32,33) : return 'recon infantry'
        if i in ENGINEERS: return 'engineer squad'
        if at>=450: return 'AT infantry'
        return 'elite infantry' if o==36 or p>=75 else 'weapon team' if 0<men<=4 else 'line infantry'
    if t==4:
        if o==15: return 'long-range SAM'
        if o==16: return 'short-range SAM' if f['missile'] else 'AA gun'
        if o in(130,132): return 'rocket artillery'
        if o in(131,133): return 'tube artillery'
        if o==14: return 'supply truck'
        if o==11: return 'light tank' if ke<400 else 'medium tank' if ke<550 else 'super heavy tank' if ke>=750 and p>=200 else 'heavy tank'
        if recon: return 'recon vehicle'
        if u['InfantrySlots']>0 and (o==10 or f['cannon']) or o==10: return 'heavy IFV' if p>=50 else 'light IFV'
        return 'AT vehicle' if o==13 and u['InfantrySlots']<4 else 'transport'
    if t==8: return 'recon helicopter' if o==70 or recon else 'attack helicopter' if o==73 else 'transport helicopter'
    if t==16: return 'drone' if o==100 else 'transport plane' if o==163 else 'strike plane' if o in(160,161,162) or f['ground'] else 'fighter'
    return 'ship'
RECON=0
# AiClass.Engineers (Osama 25 Dec 2026: "engineers are specialist squads, not line infantry"); NAMED: what a squad that belongs on the list is called, so a new one cannot fall under line infantry unseen
ENGINEERS={117,122,146,358,405,449,708,1018,1147,1156,1162,1195,1204,7103,7142}; NAMED=('ngineer','ionier','uastator','ngenery','gnemet','apper','reacher','\u5de5\u5175')
def unlisted(U): return [(i,(u.get('HUDName') or u['Name']).strip()) for i,u in U.items() if u['Type']==2 and i not in ENGINEERS and any(k in (u.get('HUDName') or '')+' '+u['Name'] for k in NAMED)]
def main():
    global RECON
    U,armor,_=facts(); c=collections.Counter((u['CategoryType'],u['Role']) for u in U.values()); RECON=max(set(u['CategoryType'] for u in U.values()),key=lambda k:sum(n for (a,b),n in c.items() if a==k and b in(32,33)))
    args=sys.argv[1:]
    if '--check' in args:
        C=dict(l.rstrip('\n').split(' ',1) for l in open(args[-1]) if l[0].isdigit()); bad=[(i,U[i]['HUDName'],cls(i),C.get(str(i))) for i in U if cls(i)!=C.get(str(i))]; print(len(U)-len(bad),'of',len(U),'the same',bad[:20]); new=unlisted(U); eng=sum(v=='engineer squad' for v in C.values()); print('engineer squads',eng,'of',len(ENGINEERS),'on the list; with an engineer\'s name and not on it:',new); sys.exit(bool(bad or new or eng!=len(ENGINEERS)))
    run=next((a for a in args if a[0]!='-'),None)
    if run:
        S=collections.defaultdict(set)
        for l in open(report.W+f'runs/{run}/ai-track.jsonl'):
            try:d=json.loads(l)
            except ValueError: continue
            for x in d.get('units') or []: S[d['side']].add(x[2])
    else: S={'all':set(U)}
    for s,ids in S.items():
        g=collections.defaultdict(list); [g[cls(i)].append(i) for i in ids if i in U]; print('##',s,'recon category',RECON)
        for k in sorted(g): print(f'{k} ({len(g[k])}):',', '.join(f"{(U[i]['HUDName'] or U[i]['Name']).strip()} {P().get(i,0)}" for i in sorted(g[k],key=lambda i:P().get(i,0))[::1 if run or '-a' in args else max(1,len(g[k])//14)]))
if __name__=='__main__': main()
