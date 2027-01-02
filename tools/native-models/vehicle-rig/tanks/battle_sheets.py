"""battle_sheets.py TANK : battle-size copies of the Armory sheets, for a tank whose battle levels come from the Armory model and whose old battle sheets have another layout (M1E3). Without them the battle model draws the Armory's 100 MiB (limit for a tank 9.1).
Sizes stand in the settings: "battle_sheets_made": {"tex0": [colour, relief, mask], ..}, made from the sheets of "battle" in the settings. Also for a tank that is over the limit already and gets a track sheet on top (Challenger 2: masks halved). Writes ../in/<battle_sheets>_texN{,_n,_mask}.fat (DXT1, BC5, BC7, own small steps) and .matflat.json. Run with rigging-prep/.venv"""
import sys,os,json,struct,numpy as np,etcpak;from PIL import Image
H=os.path.dirname(os.path.abspath(__file__))+'/';sys.path.insert(0,H);from uvsame import rd
C=json.load(open(H+f'tanks/{sys.argv[1]}.json'));A=C['battle'];B=C['battle_sheets'];I=H+'../in/';P=etcpak.BC7CompressBlockParams();tot=0
for t,S in C['battle_sheets_made'].items():
    for e,s in zip(('','_n','_mask'),S):
        im,h=rd(I+f'{A}_{t}{e}.fat')
        if e=='_n':      # x in alpha and y in green when packed as DXT5; z made before the reduction, or every tilt gets weaker
            a=np.asarray(im).astype('f4')/127.5-1;x,y=(a[...,3],a[...,1]) if h[2] in(29,12) else (a[...,0],a[...,1]);z=np.sqrt(np.clip(1-x*x-y*y,0,1));im=Image.fromarray(((np.dstack([x,y,z,np.ones_like(z)])+1)*127.5).round().clip(0,255).astype('u1'),'RGBA')
        q=im.resize((s,s),Image.LANCZOS);out=[];n=0
        while True:
            r=q
            if e=='_n':v=np.asarray(q,'f4')/127.5-1;l=np.linalg.norm(v[...,:3],axis=-1,keepdims=True);l[l==0]=1;v=v.copy();v[...,:3]/=l;r=Image.fromarray(((v+1)*127.5).clip(0,255).astype('u1'),'RGBA')
            elif e=='' and h[2] in(10,28):r=q.convert('RGB').convert('RGBA')
            b=r.tobytes();out.append(etcpak.compress_bc1(b,q.width,q.height) if e=='' and h[2] in(10,28) else etcpak.compress_bc5(b,q.width,q.height) if e=='_n' else etcpak.compress_bc7(b,q.width,q.height,P));n+=1;F={'':10 if h[2] in(10,28) else 25,'_n':27,'_mask':25}[e]
            if q.width//2<4:break
            q=q.resize((q.width//2,)*2,Image.LANCZOS)
        d=b''.join(out);f=I+f'{B}_{t}{e}.fat';open(f,'wb').write(b'FAT1'+struct.pack('<6i',s,s,F,n,h[4],len(d))+d);tot+=len(d);k,_=rd(f);a=np.asarray(k.resize((256,256)).convert('RGB'),float);o=np.asarray((im if e!='' else im.convert('RGB')).resize((256,256)).convert('RGB'),float)
        if e=='_n':a,o=a[...,:2],o[...,:2]
        print(t,e or 'colour',s,f'{len(d)/2**20:.2f} MiB, same picture {np.corrcoef(a.ravel(),o.ravel())[0,1]:.3f}')
m=json.load(open(I+A+'.matflat.json'))
for i in m['items']:i['key']=i['key'].replace(A+'_tex',B+'_tex')
json.dump(m,open(I+B+'.matflat.json','w'));print(f'{sys.argv[1]}: {tot/2**20:.2f} MiB in battle')
