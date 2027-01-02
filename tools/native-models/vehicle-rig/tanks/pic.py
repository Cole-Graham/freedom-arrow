import sys;sys.path[:0]=['tanks-0101/rig'];from fam import *;from PIL import Image
def sample(m,sel,n=900000):
    f=m['f'][sel];T=m['v'][f];c=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);a=np.linalg.norm(c,axis=1)+1e-12;g=np.random.default_rng(1);k=g.choice(len(f),n,p=a/a.sum());u=np.sort(g.random((n,2)),1);w=np.stack([u[:,0],u[:,1]-u[:,0],1-u[:,1]],1);return (T[k]*w[:,:,None]).sum(1),(c/a[:,None])[k],np.where(sel)[0][k]
def view(P,N,C,ax,ay,ad,s,box,sz):
    x=(P[:,ax[0]]*ax[1]-box[0])*s;y=sz[1]-(P[:,ay[0]]*ay[1]-box[1])*s;d=P[:,ad[0]]*ad[1];o=np.argsort(d);im=np.full((sz[1],sz[0],3),235,'u1');sh=(.35+.65*np.abs(N@np.array([.35,.5,.75])[[0,1,2]]))[:,None]
    x=x.astype(int);y=y.astype(int);ok=(x>0)&(x<sz[0]-1)&(y>0)&(y<sz[1]-1);o=o[ok[o]];c=(C*sh).clip(0,255).astype('u1')
    for dx in(0,1):
        for dy in(0,1):im[y[o]-dy,x[o]+dx]=c[o]
    return im
if __name__=='__main__':
    m=load('tanks-0101/in/'+sys.argv[1]);gs=[int(x) for x in sys.argv[2].split(',')];sel=np.isin(m['group'],gs);P,N,L=sample(m,sel);r=np.random.default_rng(3).uniform(70,255,(m['piece'].max()+1,3));C=r[m['piece'][L]];lo,hi=P.min(0),P.max(0);k=float(sys.argv[4]);z0,z1=lo[2]-.1,hi[2]+.1;h=int((min(hi[1],3.6)-lo[1]+.2)*k);w=int((z1-z0)*k)
    a=view(P,N,C,(2,1),(1,1),(0,-1),k,(z0,lo[1]-.1),(w,h));b=view(P,N,C,(2,1),(0,1),(1,1),k,(z0,-1.95),(w,int(3.9*k)));Image.fromarray(np.vstack([a,b])).save(sys.argv[3])
