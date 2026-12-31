"""Reads the seller's Ajax v2 (parts still apart) and says which bone each piece belongs to. Writes parts.npz: labelled triangles in Unity space + the joints."""
import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/ajax-native')
from common import *
import json
P={}
for o in bpy.data.objects:
    if o.type!='MESH':continue
    me=o.data;me.calc_loop_triangles();v=np.array([o.matrix_world@w.co for w in me.vertices]);P[o.name.split(':')[1]]=(b2u(v),np.array([t.vertices for t in me.loop_triangles]))
lab={}                                       # bone -> list of (v,f)
add=lambda b,v,f:lab.setdefault(b,[]).append((v,f));J={}
def pieces(n):
    v,f=P[n];c=comps(v,f)
    for k in np.unique(c):g=f[c[f[:,0]]==k];i=np.unique(g);yield v[i],np.searchsorted(i,g)
mid=lambda v:(v.min(0)+v.max(0))/2
S={'L':-1,'R':1}
for s in 'LR':
    for i in range(1,8):
        v,f=P[f'RoadWheel_{s}{i}'];c=mid(v);J[f'{s}R{i:03d}']=c.tolist();J[f'{s}{i:03d}']=[S[s]*1.09,c[1],c[2]];add(f'{s}R{i:03d}',v,f)
    for n,b in(('Sprocket',f'{s}R000'),('Idler',f'{s}R008')):v,f=P[f'{n}_{s}'];J[b]=mid(v).tolist();add(b,v,f)
    add(f'{s}_Track',*P[f'Track_{s}'])
roll={}
for v,f in pieces('Suspension'):
    c=mid(v);s='L' if c[0]<0 else 'R';h=v[:,1]
    if h.min()>.8 and abs(c[0])>1.15:roll.setdefault((s,round(c[2]*2)),[]).append((v,f))
    elif h.min()<.4:
        i=min(range(1,8),key=lambda i:abs(J[f'{s}R{i:03d}'][2]-v[h<h.min()+.1][:,2].mean()));add(f'{s}{i:03d}',v,f)
    else:add('body',v,f)
for k,((s,_),L) in enumerate(sorted(roll.items(),key=lambda q:(q[0][0],-q[0][1]))):
    b=f'{s}R{9+k%3:03d}';J[b]=mid(np.concatenate([v for v,_ in L])).tolist();[add(b,v,f) for v,f in L]
door=[]
for v,f in pieces('Hull_Rear'):
    lo,hi=v.min(0),v.max(0);c=mid(v)
    d=abs(c[0])<.56 and lo[1]>1.13 and hi[1]<2.06 and c[2]<-2.88                       # the panel, its handle and its hinge straps
    (door if d else lab.setdefault('body',[])).append((v,f))
lab['door']=door;dv=np.concatenate([v for v,_ in door]);J['door_n']=len(door);J['door_box']=[dv.min(0).tolist(),dv.max(0).tolist()]
# turret: gun mantlet, barrel, tall antennas on bones of their own, the rest is the turret. Two choices on its roof: the sight and the weapon station
T={n for n in P if n.startswith('Turret_')}|{'Stow_Turret','Gun_CT40','Mantlet'}
opt={'sight':['Turret_Sight_Drum','Turret_Sight_Head'],'rws':[n for n in P if 'RWS' in n]}
rods=[(v,f) for v,f in pieces('Turret_Antennas_Std') if np.ptp(v[:,1])>.8 and max(np.ptp(v[:,0]),np.ptp(v[:,2]))<.3*np.ptp(v[:,1])]
rods.sort(key=lambda q:(round(q[0][:,0].mean(),1),q[0][:,2].mean()));feet=[]
for v,_ in rods:
    c=v[v[:,1].argmin()];k=next((k for k,q in enumerate(feet) if np.hypot(*(q-c)[[0,2]])<.12),None)
    if k is None:feet.append(c)
    elif c[1]<feet[k][1]:feet[k]=c
near=lambda v:min(range(len(feet)),key=lambda k:np.hypot(*(mid(v)-feet[k])[[0,2]]))
add('turret_0',*P['Turret_Antenna_ECM'])                                  # the jammer masts are stiff
for n in('Turret_Antennas_Std',):
    for v,f in pieces(n):
        k=near(v) if feet else 0;up=feet and np.hypot(*(mid(v)-feet[k])[[0,2]])<.12 and v[:,1].min()>=feet[k][1]-.01;add(f'antenna{k:02d}' if up else 'turret_0',v,f)
for k in range(len(feet)):
    q=np.concatenate([v for v,_ in lab[f'antenna{k:02d}']]);J[f'antenna{k:02d}']=q[q[:,1].argmax()].tolist()          # the bone sits at the tip, as in vanilla
add('weapon_0_1_2',*P['Mantlet']);add('recoil_0_0',*P['Gun_CT40'])
for n in T-{'Turret_Antennas_Std','Turret_Antenna_ECM','Mantlet','Gun_CT40'}-set(opt['sight'])-set(opt['rws']):add('turret_0',*P[n])
add('scope00',*P['Turret_Sight_Head']);J['scope00']=[float(x) for x in mid(P['Turret_Sight_Head'][0])];add('sight_drum',*P['Turret_Sight_Drum'])
g=P['Gun_CT40'][0];tip=g[g[:,2]>g[:,2].max()-.01];J['muzzle']=mid(tip).tolist()
used={'Suspension','Hull_Rear'}|T|set(opt['rws'])
for n,(v,f) in P.items():
    if n not in used and not n.startswith(('RoadWheel','Sprocket','Idler','Track_')):add('kit' if n in('Bar_Armour','Nose_Bars','Side_Armour_Smooth') else 'body',v,f)
V=[];F=[];L=[];k=0;names=sorted(lab)
for i,b in enumerate(names):
    for v,f in lab[b]:V.append(v);F.append(f+k);L+=[i]*len(f);k+=len(v)
np.savez(A+'parts.npz',v=np.concatenate(V),f=np.concatenate(F),l=np.array(L),names=np.array(names));json.dump(J,open(A+'joints.json','w'),indent=1)
print('LAB',{b:(len(lab[b]),sum(len(f) for _,f in lab[b])) for b in names});print('LAB',{k:np.round(v,3).tolist() for k,v in J.items()})
