"""makecards.py [--put]: puts every full-quality render on focolate's hangar -> cards/<slug>.jpg + .mask.png and a contact sheet; --put copies them into mod/source/runtime-qa/icons and writes the table"""
import json,os,sys,re,math
from PIL import Image,ImageDraw
import comp
U=json.load(open('units.json'));ids=json.load(open('ids_europe.json' if os.path.exists('ids_europe.json') else 'ids.json'));C=json.load(open('comp_eu.json')) if os.path.exists('comp_eu.json') else {}
dims={l.split()[0]:[float(x) for x in re.search(r"dims_game ([\d. ]+)",l).group(1).split()] for l in open('out/low.log') if 'dims_game' in l};AIR={'typhoon','tiger','uklynx','ukscout','tigeruht','tornado'};os.makedirs('cards',exist_ok=True);done=[]
for s in U:
    if not os.path.exists(f'g/{s}_basic.png') or ('--put' in sys.argv and not os.path.exists(f'g/{s}.png')): continue
    L=max(dims[s][:2]); a=dict(W=round(min(640,max(440,430+(L-4.0)*28))),gain=1.0,gamma=.95,shadow=1.0)
    if s in AIR: a.update(plate='foc_air.png',W=650,shadow=1.0)
    a.update(C.get(s,{})); im,m=comp.make(s,**a); im.save(f'cards/{s}.jpg',quality=93); m.save(f'cards/{s}.mask.png'); done.append(s)
W,H=408,274;N=5;sh=Image.new('RGB',(N*W,math.ceil(len(done)/N)*H))
for i,s in enumerate(done): im=Image.open(f'cards/{s}.jpg').resize((W,H));ImageDraw.Draw(im).text((6,4),s,fill=(255,230,90));sh.paste(im,(i%N*W,i//N*H))
sh.save('out/cards.jpg',quality=88);print(len(done),im.size)
if '--put' in sys.argv:
    import shutil;NAME={r['id']:r['name'] for r in json.load(open('/tmp/eu.json'))};NAME.update({7222:'IT Freccia AMC',7223:'UK Warrior TOW',7224:'IT OTOMATIC'})
    R='../gen-note138-wt/';I=R+'mod/source/runtime-qa/icons/';V=json.load(open(R+'mod/source/UserData/FreedomArrow/constants/units.json'));T={}
    for s in done:
        ids_=sorted(ids[s]);shutil.copy(f'cards/{s}.jpg',I+f'FA_FOC_{ids_[0]}-Portrait.jpg');shutil.copy(f'cards/{s}.mask.png',I+f'FA_FOC_{ids_[0]}-Portrait.mask.png');T[str(ids_[0])]={str(i):NAME[i] for i in ids_}
    json.dump(dict(sorted(T.items(),key=lambda x:int(x[0]))),open(R+'tools/pla-specs/osama_cards_europe_1228.json','w'),indent=1,ensure_ascii=False);assert set(done)==set(U),set(U)-set(done);print('put',len(done),'pictures',sum(map(len,T.values())),'cards')
