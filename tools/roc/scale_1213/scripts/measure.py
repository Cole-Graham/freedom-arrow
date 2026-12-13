"""Robust model dimensions from triangle surfaces (metres, model axes: x width, y up, z length).
L_all/W_all/H_all: raw bounds. H_body: 25th-highest 0.1 m cell top (needs >= 0.25 m2 of roof: drops antennas, whips, thin masts).
W_body: 6th-widest 0.1 m length slice (needs >= 0.6 m of length at that width: drops mirrors). L_hull: 6th-longest 0.1 m width slice
(needs >= 0.6 m of width: drops gun barrels, so it is hull/body length)."""
import json,re,sys,os,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
CREW=re.compile(r'US_Army_|driver|gunner|commander|pilot|crew|soldier',re.I)
LOD=re.compile(r'POLY FEW|/lod_[12]$|_LOD[12]',re.I)
rng=np.random.default_rng(1)
def sample(P,F,dens=900):
    if len(F)==0:return P
    a=P[F[:,0]];b=P[F[:,1]];c=P[F[:,2]];ar=0.5*np.linalg.norm(np.cross(b-a,c-a),axis=1)
    n=np.minimum(np.ceil(ar*dens).astype(int),400);idx=np.repeat(np.arange(len(F)),n)
    u=rng.random(len(idx));v=rng.random(len(idx));m=u+v>1;u[m]=1-u[m];v[m]=1-v[m]
    S=a[idx]+u[:,None]*(b[idx]-a[idx])+v[:,None]*(c[idx]-a[idx]);return np.concatenate([P,S])
def kth(vals,k):
    v=np.sort(np.asarray(vals))[::-1];return float(v[min(k-1,len(v)-1)])
def dims(pts):
    mn=pts.min(0);mx=pts.max(0);g=mn[1]
    q=np.floor((pts[:,[0,2]]-mn[[0,2]])/0.1).astype(int);key=q[:,0]*100000+q[:,1]
    order=np.argsort(key);ks=key[order];ys=pts[order,1];br=np.r_[0,np.flatnonzero(np.diff(ks))+1]
    tops=np.maximum.reduceat(ys,br)
    def slicew(ax,other):
        s=np.floor((pts[:,ax]-mn[ax])/0.1).astype(int);o=np.argsort(s);ss=s[o];vv=pts[o,other];br=np.r_[0,np.flatnonzero(np.diff(ss))+1]
        return np.maximum.reduceat(vv,br)-np.minimum.reduceat(vv,br)
    return {'L_all':float(mx[2]-mn[2]),'W_all':float(mx[0]-mn[0]),'H_all':float(mx[1]-g),
            'H_body':kth(tops,25)-g,'W_body':kth(slicew(2,0),6),'L_hull':kth(slicew(0,2),6),
            'z':[float(mn[2]),float(mx[2])],'x':[float(mn[0]),float(mx[0])],'ymin':float(g)}
def vanilla(name):
    j=json.load(open('vanilla/%s.json'%name));z=np.load('vanilla/%s.npz'%name);P=[];used=[]
    for r in j['renderers']:
        if 'key' not in r or not r['active'] or not r['enabled'] or CREW.search(r['path']) or LOD.search(r['path']):continue
        P.append(sample(z[r['key']].astype(np.float64),z[r['key']+'f']));used.append(r['path'].rsplit('/',1)[-1])
    return np.concatenate(P),used
def fam(path,scale=1.0):
    from famread import read_fam
    P=[]
    for bone,ss in read_fam(path):
        for s in ss:
            p=np.array(s['pos'],dtype=np.float64).reshape(-1,3);f=np.array(s['idx'],dtype=np.int64).reshape(-1,3)
            P.append(sample(p,f))
    return np.concatenate(P)*scale
if __name__=='__main__':
    for n in sys.argv[1:]:
        p,used=vanilla(n);d=dims(p)
        print('%-40s L_all %.2f L_hull %.2f | W_all %.2f W_body %.2f | H_all %.2f H_body %.2f'%(n,d['L_all'],d['L_hull'],d['W_all'],d['W_body'],d['H_all'],d['H_body']),used)
