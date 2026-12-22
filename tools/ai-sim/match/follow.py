#!/usr/bin/env python3
"""follow.py AITRACK [ROLE] [N]: the life of N squads / vehicles: state, order and place, one entry per change"""
import json,sys,math
J=[json.loads(l) for l in open(sys.argv[1]) if l.strip().endswith('}')];role=sys.argv[2] if len(sys.argv)>2 else 'Inf';n=int(sys.argv[3]) if len(sys.argv)>3 else 12
Z={}
for j in J:
    if 'zones' in j:
        for z in j['zones']:Z[z[0]]=(z[1],z[2])
L={}
for j in J:
    if 'bot' not in j: continue
    for u in j['units']:
        if u[3]==role: L.setdefault((j['bot'],u[0]),[]).append((j['t'],u[6],u[7],u[4],u[5],j['zone'],j['mx'],j['mz']))
ks=sorted(L)[::max(1,len(L)//n)][:n]
for k in ks:
    out=[];last=None;l=L[k]
    for t,f,o,x,z,zn,mx,mz in l:
        s=(f,o,zn)
        if s!=last:
            zx,zz=Z.get(zn,(0,0));out.append(f"{t}s {f or 'free'}/{o or '-'} {zn[:4]} zone {math.hypot(x-zx,z-zz):.0f} muster {math.hypot(x-mx,z-mz):.0f}");last=s
    x,z,zn=l[-1][3:6];zx,zz=Z.get(zn,(0,0))
    print(f"bot {k[0]} {role} {k[1]}: "+' | '.join(out)+f" | end {l[-1][0]}s zone {math.hypot(x-zx,z-zz):.0f}")
