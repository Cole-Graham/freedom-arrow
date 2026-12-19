import json,sys,numpy as np,re
CREW=re.compile(r'US_Army_|driver|gunner|commander|pilot|crew|soldier',re.I)
LOD=re.compile(r'POLY FEW|/lod_[12]$|_LOD[12]',re.I)
def verts(name,extra=()):
    j=json.load(open('vanilla/%s.json'%name));z=np.load('vanilla/%s.npz'%name);out=[];used=[]
    for r in j['renderers']:
        if 'key' not in r or not r['active'] or not r['enabled'] or CREW.search(r['path']) or LOD.search(r['path']):continue
        out.append(z[r['key']]);used.append((r['path'].rsplit('/',1)[-1],r['skinned']))
    return np.concatenate(out),used
def robust_h(v,floor=0.0):
    # top of the body: highest height that still has >= 2% of the vertices above it within the central footprint (drops antennas/whips)
    y=np.sort(v[:,1]);return float(np.quantile(v[:,1],0.995))
if __name__=='__main__':
    for n in sys.argv[1:]:
        v,used=verts(n);mn=v.min(0);mx=v.max(0);s=mx-mn
        print(n,'W %.2f H %.2f L %.2f'%tuple(s),'| ymin %.2f'%mn[1],'| H99.5 %.2f'%(np.quantile(v[:,1],0.995)-mn[1]),used)
