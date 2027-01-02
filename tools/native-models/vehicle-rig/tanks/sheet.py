"""sheet.py PULLDIR TANK : pictures from the BUILT files of a Unity run: today's tank, the own rig at 0 / 70 / 180 degrees, gun up, wheels moved, far levels, Armory pair, wreck, points. Writes TANK/built/job.json for v445/fview17.py and prints CHECK lines. Run from anywhere with rigging-prep/.venv"""
import sys,os,json,glob,shutil,struct,re,numpy as np
H=os.path.dirname(os.path.abspath(__file__))+'/';W=os.path.abspath(H+'../..')+'/';os.chdir(W);D=H+sys.argv[1].rstrip('/')+'/';k=sys.argv[2];C=json.load(open(H+f'tanks/{k}.json'));J=json.load(open(H+k+'/joints.json'));K=C['name'];sys.path[:0]=[W+'ajax-native']
import posed2,posed,pose
from pathlib import Path
from PIL import Image
P=Path(H+k+'/png');pose.P=P;L=Path(H+k+'/built');shutil.rmtree(L,ignore_errors=True);L.mkdir();sx=lambda x:struct.pack('<i',len(x.encode()))+x.encode()
for f in glob.glob(H+k+'/tex/*_c.png'):
    b=Path(f).name[:-6];shutil.copy(f,P/(b+'.png'));[shutil.copy(f[:-6]+x,P/(b+x)) for x in('_n.png','_mask.png') if os.path.exists(f[:-6]+x)]
COL=dict(exhaust=(255,120,0),smoke=(255,255,255),dust=(120,70,20),muzzle=(255,0,0),second=(0,200,255));[Image.new('RGB',(8,8),c).save(P/f'mark_{q}.png') for q,c in COL.items()]
def fam(out,parts):
    b=b'FAM1'+struct.pack('<i',1)+sx('root')+struct.pack('<i',len(parts));mj={}
    for m,p,n,uv,t,_ in parts:
        s=re.sub(r'^FAM_|_[0-9a-f]{8}$','',m).removesuffix('.png');assert (P/(s+'.png')).exists(),(m,s);q=(P/(s+'_mask.png')).exists();mj[s+'.png|1.0000,1.0000,1.0000,1.0000']=dict(metallic=1 if q else 0,smoothness=0 if q else .15)
        b+=sx(s+'.png')+struct.pack('<4f',1,1,1,1)+struct.pack('<i',len(p))+p.astype('<f4').tobytes()+n.astype('<f4').tobytes()+uv.astype('<f4').tobytes()+struct.pack('<i',t.size)+t.astype('<i4').tobytes()
    o=L/(out+'.fam');o.write_bytes(b);o.with_suffix('.mat.json').write_text(json.dumps(mj));return dict(fam=str(o),dir=str(P))
def ball(c,r,name):
    V=np.array([(1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1)],float);T=np.array([(0,2,4),(2,1,4),(1,3,4),(3,0,4),(2,0,5),(1,2,5),(3,1,5),(0,3,5)])
    for _ in range(2):q=V[T];m=[(q[:,i]+q[:,(i+1)%3])/2 for i in range(3)];n=len(V);V=np.r_[V,m[0],m[1],m[2]];V/=np.linalg.norm(V,axis=1,keepdims=True);g=len(T);a,b,c_=[n+i*g+np.arange(g) for i in range(3)];T=np.r_[np.c_[T[:,0],a,c_],np.c_[a,T[:,1],b],np.c_[c_,b,T[:,2]],np.c_[a,b,c_]]
    return ('mark_'+name,V*r+c,V,np.full((len(V),2),.5),T,'mark')
SH=glob.glob(D+'*_shared_*_mat.bundle');B=D+'fa_ukv_assets_fa_ukv_';O=[];V=[];_,st,slug=C['address'].split('/');OLD=W+f'build-inputs/native-sets/0.2.209/Native/{st}/fa_{st.lower()}_assets_fa_{st.lower()}_'
def add(n,parts,dist=13,az=-40,el=16,aim=(0,-.6,1.4)):O.append(fam(n,parts));V.append(dict(out=str(L/(n+'.jpg')),only=[len(O)-1],az=az,el=el,dist=dist,aim=list(aim),lens=50));return sum(len(x[4]) for x in parts),len(parts)
old=lambda a='':posed.model(OLD,slug+a,None,(),0,0)[0]
def top(a=''):return next(t for t in posed2.load(B+k+'own'+a+'.bundle',SH) if t.name.startswith('FA_UKV'))
def find(t,path):
    for n in path.split('/'):t=next(x for x in t.all() if x.name==n and x is not t)
    return t
def own(a='',yaw=0,pitch=0,level=0,arms=None,roof=0,marks=0):
    t=top(a);j=find(t,'body/turret_0');w=find(j,'weapon_0_1_2');RG='turret_0_0' in J;s=find(j,'turret_0_0') if RG else None;q=find(s,'weapon_0') if RG else None
    for b,d in (arms or {}).items():
        if int(b[1:])>J['roadL']:continue
        x=find(t,b);x.L=x.L.copy();x.L[1,3]+=d
    j.L=j.L@posed2.ry(np.radians(yaw));w.L=w.L@posed2.rx(np.radians(-pitch));
    if RG:s.L=s.L@posed2.ry(np.radians(roof));q.L=q.L@posed2.rx(np.radians(-pitch))
    parts=posed2.draw([t],level)
    if marks:
        for n,c,r in(('body/exhaust','exhaust',.13),('body/dust_point_left','dust',.12),('body/dust_point_right','dust',.12),('weapon_0_1_2/shell_spawn_0_0','muzzle',.09),('weapon_0_1_2/shell_spawn_1_0','muzzle',.05),*([('turret_0_0/weapon_0/shell_spawn_0','muzzle',.05)] if RG else []),*[(f"{g['joint']}/{g['weapon']}/{g['shell']}",'second',.06) for g in C.get('guns',[])]):p=find(t,n).world()[:3,3];print('CHECK point',n,p.round(2).tolist());parts.append(ball(p,r,c))
    return parts
E=[]
for s,az in(('rf',-40),('lb',140)):E.append(('old_'+s,add('old_'+s,old(),az=az)));E.append(('own_'+s,add('own_'+s,own(),az=az)))
E+=[('turn70',add('turn70',own(yaw=70,pitch=15,roof=-60,arms=dict(L001=.12,L003=-.06,L005=.1,L007=.08),marks=1),az=-140)),('turn180',add('turn180',own(yaw=180),az=-40)),('side',add('side',own(arms=dict(R001=.12,R003=-.06,R005=.1,R007=.08)),az=-90,el=4,dist=12)),('level1',add('level1',own(level=1))),('level2',add('level2',own(level=2))),('level3',add('level3',own(level=3))),('old_armory',add('old_armory',old('_armory'))),('own_armory',add('own_armory',own('_armory'))),('own_armory_turned',add('own_armory_turned',own('_armory',yaw=35,pitch=8,roof=40),az=140))]
w=[t for t in posed2.load(B+k+'own.bundle',SH) if t.name=='Destroyed_'+K];E.append(('wreck',add('wreck',posed2.draw(w,0))))
for n,(t,d) in E:print('CHECK',n,'triangles',t,'draws',d)
gone=posed2.draw([top()],0);ow=old()
bx=lambda q:(np.concatenate([x[1] for x in q]).min(0).round(2).tolist(),np.concatenate([x[1] for x in q]).max(0).round(2).tolist());print('CHECK box today',bx(ow),'own',bx(gone));m=max(float(x[1][:,2].max()) for x in gone);print('CHECK barrel end',round(m,2),'muzzle point',C['points']['shell_spawn_0_0'][2])
json.dump({'objects':O,'views':V,'size':[840,560],'samples':16,'threads':8},open(L/'job.json','w'))
