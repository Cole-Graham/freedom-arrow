"""mkone.py RUN [glass=A|B|AB] : the ONE Unity run of order V1160, made on the deck: eleven tanks with wrecks, the Z-20KA with the curved glass (run7), and the trucks' glass when it has passed"""
import json,os,shutil,subprocess,sys
H=os.path.dirname(os.path.abspath(__file__))+'/';run=sys.argv[1];g=dict(a.split('=') for a in sys.argv[2:]).get('glass','')
T='m1e3 abramsx k2 m48a5k type10 type90 type16 chal2 leo2a6 leo2a7 leclerc'.split()
for t in T:
    L=open(H+t+'/check.log').read();bad=[l for l in L.split('=== CHECK')[1:] if l.split()[1] in('l0','l1') and any('| FAIL' in z and 'contact' not in z for z in l.splitlines())]
    if bad or '=== MEMORY' not in L or '| PASS' not in L.split('=== MEMORY')[-1].split('\n')[0] or ' l1 ' not in L or os.path.getmtime(H+t+'/check.log')<os.path.getmtime(H+t+f"/lab_l1.npz"):sys.exit(f'STOP: {t} has no good check.log newer than its levels (bash deck.sh {t} look)')
subprocess.run([sys.executable,H+'mkrun.py',run,*T],check=True,stdout=subprocess.DEVNULL);R=H+run+'/'
for f in os.listdir(H+'run7/in'):shutil.copy(H+'run7/in/'+f,R+'in/')
U=json.load(open(R+'units.json'));U['units']+=json.load(open(H+'run7/units.json'))['units'];json.dump(U,open(R+'units.json','w'),indent=1)
S=H+'../../build-inputs/native-sets/0.2.209/';rows={(s,u['slug']):u for s in('pla2',) for u in json.load(open(S+s+'-config.json'))['units']};X=[]
NEW=dict(A=[.005,.006,.0064,.8],B=[.035,.05,.048,.2])      # the two looks of C1205. Virgil's pick: A, dark tinted (V1169, 2 January 2027); Osama may still say B
TRUCKS=dict(catphl16='m_phl16',catdf17='m_df17n',catdf15='m_df15bn',catphl191ar3='m_phl191b',phl03='m_phl03n',catpcl181sh15='m_pcl181n',sr5='m_sr5',csk131mengshi='m_csk4c',csk131transport='m_csk4c',csk1814x4='m_csk4c',fk3000='m_fk3000',catctl181loiteringmunitionlauncher='m_ctl181')
def pane(f):      # the exact colour of the pale pane in this file, or None (the CTL-181's Armory model has clear glass already)
    import struct;m=f[:-4].split('_faa_')[0];m=m[3:] if m.startswith('ol_') else m;d=json.load(open(S_+m+'.mat.json'));k=[x for x,v in d.items() if x.startswith('|') and v.get('colorScale') and max(v['colorScale'])<=.021 and not v.get('clearGlass')]
    if not k:return None
    assert len(k)==1,(f,k);c=[float(z) for z in k[0][1:].split(',')];b=open(S_+m+'.fam','rb').read();o=0
    while (o:=b.find(bytes(4),o))>=0:
        v=struct.unpack_from('<4f',b,o+4) if o+20<=len(b) else ()
        if v and all(abs(p-q)<6e-5 for p,q in zip(v,c)):return list(v)
        o+=1
    raise SystemExit('no pane bytes in '+f)
S_=H+'../../build-inputs/model-stage/UserData/FAModels/'
assert all(c in 'AB' for c in g)
for c in g:
    for s in TRUCKS:
        for a in('','_armory'):
            r=rows['pla2',s+a];o=pane(r['fams'][0])
            if o:X.append(dict(set='pla2',slug=s+a,new=f'{s}glass{c.lower()}{a}',row=r,glass=[o,NEW[c]]))
            else:print('left as it is, clear glass already:',s+a)
subprocess.run([sys.executable,H+"addold.py",run],check=True)
json.dump(X,open(R+'extras.json','w'),indent=1);shutil.copy(H+'extras.py',R);print(f"{run}: {len(U['units'])} prefabs ready, {len(X)} more with changed glass")
