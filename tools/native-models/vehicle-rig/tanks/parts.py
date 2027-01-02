"""parts.py TANK : which joint each loose piece of the ARMORY model belongs to. Wheels are found by shape, the rest by the rules in tanks/TANK.json. Writes TANK/parts.npz (labelled triangles), TANK/joints.json, TANK/parts.png. No Blender"""
import sys,json,os;H=os.path.dirname(os.path.abspath(__file__))+'/';sys.path.insert(0,H)
from fam import *
K=sys.argv[1];C=json.load(open(H+f'tanks/{K}.json'));O=H+K+'/';os.makedirs(O,exist_ok=True);m=load(H+'../in/'+C['armory']+'.fam');lo,hi,n=boxes(m);c=(lo+hi)/2;s=hi-lo;N=len(n);g=np.zeros(N,int);g[m['piece']]=m['group'];lab=np.array(['']*N,object);J={}
hull=np.isin(g,C['hull']);side=np.where(c[:,0]<0,'L','R')
# wheels: round pieces seen from the side
W=np.where(hull&(s[:,1]>.55)&(s[:,1]<.9)&(abs(s[:,1]-s[:,2])<.06)&(s[:,0]<.75)&(abs(c[:,0])>1.0)&((c[:,1]>.3)&(c[:,1]<.5)|(c[:,1]>.75)&(c[:,1]<1.05))&(s[:,0]>.1))[0];X=[]
for S in'LR':
    w=sorted([i for i in W if side[i]==S],key=lambda i:-c[i,2]);G=[]
    for i in w:
        if G and abs(c[G[-1][0],2]-c[i,2])<.2:G[-1].append(i)
        else:G.append([i])
    hub=[dict(c=c[q].mean(0),r=s[q][:,1:].max()/2,x=(abs(c[q,0]).min()-s[q,0].max()/2,max(abs(lo[q,0]).max(),abs(hi[q,0]).max()))) for q in G];road=[h for h in hub if h['c'][1]<.55];end=[h for h in hub if h['c'][1]>=.55]
    assert len(end)==2,(S,[h['c'].round(2).tolist() for h in hub]);J['road'+S]=len(road)
    for h,b in [(end[0],S+'R000')]+[(h,f'{S}R{i+1:03d}') for i,h in enumerate(road)]+[(end[1],f'{S}R{len(road)+1:03d}')]:
        xm=(h['x'][0]+h['x'][1])/2;J[b]=[(-1 if S=='L' else 1)*xm,float(h['c'][1]),float(h['c'][2])];J[b+'_r']=float(h['r']);X.append((b,S,h))
for b,S,h in X:
    d=np.maximum(np.hypot(lo[:,1]-h['c'][1],lo[:,2]-h['c'][2]),np.hypot(hi[:,1]-h['c'][1],hi[:,2]-h['c'][2]));a=abs(c[:,0]);r=np.hypot(c[:,1]-h['c'][1],c[:,2]-h['c'][2])
    lab[hull&(side==S)&(lab=='')&(d<h['r']*1.45)&(r+.35*s[:,1:].max(1)<h['r'])&(a>h['x'][0]-.1)&(a<h['x'][1]+.1)]=b
for R in C['rules']:
    k=lab=='' 
    if 'g' in R:k&=np.isin(g,R['g'])
    if 'c' in R:
        b=np.array(R['c']).reshape(3,2);k&=((c>=b[:,0])&(c<=b[:,1])).all(1)
    if 'big' in R:k&=s.max(1)>R['big']
    if 'top' in R:k&=hi[:,1]>R['top']
    if 'not' in R:k&=~np.isin(np.arange(N),R['not'])
    if 'side' in R:k&=side==R['side']
    lab[k]=R['bone'];print(R['bone'],'rule takes',int(k.sum()),'pieces',int(n[k].sum()),'triangles')
lab[(lab=='')&hull]='body';lab[lab=='']='turret_0'
names=sorted(set(lab));L=np.array([names.index(x) for x in lab])[m['piece']];np.savez(O+'parts.npz',v=m['v'],f=m['f'],l=L,names=np.array(names),piece=m['piece'])
for b in names:print('PART',b,int((lab==b).sum()),'pieces',int((L==names.index(b)).sum()),'triangles','box',lo[lab==b].min(0).round(2).tolist(),hi[lab==b].max(0).round(2).tolist())
J.update(C['joints']);json.dump(J,open(O+'joints.json','w'),indent=1);print({k:np.round(v,3).tolist() for k,v in J.items()})
assert J['roadL']==J['roadR']
# picture: side from the left, from above; each joint its own colour
from PIL import Image;sys.path.insert(0,H+'..');from pic import sample,view
P,Nn,I=sample(m,np.ones(len(m['f']),bool),1600000);pal=np.random.default_rng(5).uniform(60,255,(len(names),3));pal[names.index('body')]=(150,155,160)
if 'turret_0' in names:pal[names.index('turret_0')]=(110,150,110)
Cc=pal[L[I]];k=150;z0,z1=P[:,2].min()-.1,P[:,2].max()+.1;w=int((z1-z0)*k);v=[view(P,Nn,Cc,(2,1),(1,1),(0,-1),k,(z0,-.1),(w,int(3.7*k))),view(P,Nn,Cc,(2,1),(0,1),(1,1),k,(z0,-1.95),(w,int(3.9*k)))];q=np.isin(L[I],[names.index(b) for b in names if b not in('body','turret_0')]);v.append(view(P[q],Nn[q],Cc[q],(2,1),(1,1),(0,-1),k,(z0,-.1),(w,int(3.7*k))))
Image.fromarray(np.vstack(v)).save(O+'parts.png')
