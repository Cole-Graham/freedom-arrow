"""mkone.py RUN [glass=A|B|AB] : the ONE Unity run of order V1160, made on the deck: eleven tanks with wrecks, the Z-20KA with the curved glass (run7), and the trucks' glass when it has passed"""
import json,os,shutil,subprocess,sys
H=os.path.dirname(os.path.abspath(__file__))+'/';run=sys.argv[1];g=dict(a.split('=') for a in sys.argv[2:]).get('glass','')
T='m1e3 abramsx k2 m48a5k type10 type90 type16 chal2 leo2a6 leo2a7 leclerc'.split()
for t in T:
    L=open(H+t+'/check.log').read();bad=[l for l in L.split('=== CHECK')[1:] if l.split()[1] in('l0','l1') and any('| FAIL' in z and 'contact' not in z for z in l.splitlines())]
    if bad or ' l1 ' not in L or os.path.getmtime(H+t+'/check.log')<os.path.getmtime(H+t+f"/lab_l1.npz"):sys.exit(f'STOP: {t} has no good check.log newer than its levels (bash deck.sh {t} look)')
subprocess.run([sys.executable,H+'mkrun.py',run,*T],check=True,stdout=subprocess.DEVNULL);R=H+run+'/'
for f in os.listdir(H+'run7/in'):shutil.copy(H+'run7/in/'+f,R+'in/')
U=json.load(open(R+'units.json'));U['units']+=json.load(open(H+'run7/units.json'))['units'];json.dump(U,open(R+'units.json','w'),indent=1)
S=H+'../../build-inputs/native-sets/0.2.209/';rows={(s,u['slug']):u for s in('pla2',) for u in json.load(open(S+s+'-config.json'))['units']};X=[]
OLD=[.25,.30,.32,.8];NEW=dict(A=[.005,.006,.0064,.8],B=[.035,.05,.048,.2])      # the two looks of C1205: A dark tinted, B dark and see-through
assert all(c in 'AB' for c in g)
for c in g:
    for s in('catphl16','catdf17','catdf15','catphl191ar3','phl03','catpcl181sh15','sr5','csk131mengshi'):
        for a in('','_armory'):X.append(dict(set='pla2',slug=s+a,new=f'{s}glass{c.lower()}{a}',row=rows['pla2',s+a],glass=[OLD,NEW[c]]))
json.dump(X,open(R+'extras.json','w'),indent=1);shutil.copy(H+'extras.py',R);print(f"{run}: {len(U['units'])} prefabs ready, {len(X)} more with changed glass")
