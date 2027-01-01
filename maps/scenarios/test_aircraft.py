"""FA TEST Aircraft in flight: every fixed-wing aircraft of the gear and bay work as a card in the plane panel, 99 of each, points and fuel without end, nobody there who shoots (Osama 31 Dec 2026, 19:38: "Make a scenario with all of these
aircraft please so I can inspect their models. Pack it with the next dev patch"; Virgil V757 A, V772 3). Dev builds only: package.py calls files() after the maps are built, with the tables of that very build, so a card or a load that changed cannot break it.
The name does not begin with "[FA]": then no lobby list, map label or conquest rule takes it for a map (ThirdPartyGuard.cs, map_labels.py). It is played from the scenario editor, group "Content from other sources", Play scenario.
The script is the game's own blocks, as in the vanilla mission "Welcome to Kadaga": start -> max money, no upkeep, a small scenario deck -> one "Add unit to deck" for each card; "On unit created" -> money back to full, endless fuel. No zones, no enemy.
Cards: the card's default load; aircraft with weapon bays get a second card with the heaviest other load, so that shut bays are seen with something big inside."""
import json, uuid, zipfile, collections, tempfile
from pathlib import Path
import common as C
ROOT = Path(__file__).resolve().parents[2]; NAME = 'FA TEST Aircraft in flight'

def build(T, version, out):
    """T: {table name: {id: row}}, Units, ModificationsJson, OptionsJson, SpecializationsJson. Writes out/NAME"""
    U,M,O=T['Units'],T['ModificationsJson'],T['OptionsJson'];goals=C.native_goals_out_of_reach
    D={k.split('_assets_')[1][:-7] for k in json.loads((ROOT/'tools/native-models/gear-lists/dev.json').read_text())};CLEAN=('Y-20','B-21 Raider','F-111F Aardvark','Typhoon F2','Typhoon FGR4','Rafale C F3-R')      # the ones that were closed before
    L=[i for i,u in U.items() if u.get('Type')==16 and ((u.get('ModelFileName') or '').replace('/','_').lower() in D or (u.get('HUDName') or '').strip() in CLEAN)];nm=lambda i:U[i]['HUDName'].strip()
    seen={(U[i].get('ModelFileName') or '').replace('/','_').lower() for i in L};missing=sorted(D-seen)
    BAY=('J-20','J-20S','J-31','J-35','J-36','J-50','GJ-11','MD-22','FH-97A','Su-57D','Su-75 Checkmate','F-35B (JASDF)','F-35B (ROKN)','F-35C','X-47B','YF-23 Black Widow II','XQ-58A Valkyrie','B-21 Raider','F-15SE Silent Eagle','WZ-8')
    def items(i,heavy):
        r=[]
        for m in sorted((m for m in M.values() if m['UnitId']==i),key=lambda m:(m.get('Order',0),m['Id'])):
            l=sorted((o for o in O.values() if o['ModificationId']==m['Id']),key=lambda o:(o.get('Order',0),o['Id']))
            if not l:continue
            d=next((o for o in l if o.get('IsDefault')),l[0]);h=[o for o in l if o is not d and not o.get('ReplaceUnitId') and 'mpty' not in (o.get('UIName') or o.get('Name') or '')];w=lambda o:('eavy' in (o.get('UIName') or o.get('Name') or ''),o.get('Cost') or 0)
            r.append((m['Id'],(max(h,key=w) if heavy and h and 'oad' in (m.get('Name') or '')+(m.get('UIName') or '')+'' or heavy and h and 'Bay' in (m.get('Name') or '') else d)['Id']))
        return r
    say=lambda it:', '.join((O[o].get('UIName') or O[o].get('Name') or '').replace('Custom_Option_','').replace('_',' ') for _,o in it)
    GR={4:'China',1:'Russia',5:'Europe',6:'Korea',7:'Japan',2:'USA'};grp=lambda i:'Taiwan' if U[i]['Name'].startswith('ROC') else 'Korea' if 'KF-21' in nm(i) or 'ROKN' in nm(i) else 'Japan' if 'JASDF' in nm(i) or nm(i)=='F-2A' else GR.get(U[i].get('CountryId'),'?')
    ORDER=['China','USA','Russia','Taiwan','Korea','Japan','Europe'];L.sort(key=lambda i:(ORDER.index(grp(i)),nm(i).lower(),i));cards=[]
    for i in L:
        a=items(i,False);cards.append((i,a,say(a)))
        if nm(i) in BAY:
            b=items(i,True)
            if b!=a:cards.append((i,b,say(b)))
    head,nodes,objects,meta=C.read_bascr(Path(__file__).resolve().parent/'airport_4v4','layout');me=next(o for o in objects if o.get('_type')==13 and o['_dname']=='Alpha Player 1')['_uid'];DECK='fa_aircraft_01'
    B,K=[],[]
    def block(key,x,y,v=0,**p):B.append(dict(v=v,nnKey=key,px=float(x),py=float(y),id=len(B)+1,rtpt=True,props_v2=[dict(k=k,v=str(a),t=t) for k,(a,t) in p.items()]));return len(B)
    def wire(a,pin,b,pout):K.append(dict(a=a,b=b,c=pin,d=pout,e=b))
    info=lambda i,it:json.dumps(dict(a=dict(unitId=i,ucat=U[i].get('CategoryType') or 0,items=[dict(mod=m,opt=o) for m,o in it],skin=0,cargo=dict(totals=0,taken=0,totalHL=0,takenHL=0,cargos=[],supply=0)),b=dict(totals=0,taken=0,totalHL=0,takenHL=0,cargos=[],supply=0)),separators=(',',':')).replace('"','¨')
    P=(f'c{me}',1);MONEY=100000;start=block('start',-2000,0,Start=('True',2));mx=block('setMaxMoney',-1700,0,moneyValue=(MONEY*2,1));up=block('setUpkeepMul',-1400,0,UpkeepMultiplier=('0',1));inc=block('setIncome2',-1100,0,amount=(MONEY,1),tp2=P);mo=block('setMoney2',-800,0,amount=(MONEY,1),tp2=P);dk=block('changePlayerDeck',-500,0,1,player=P,deck=(DECK,1))
    wire(mx,'in',start,'flow');wire(up,'in2',mx,'out');wire(inc,'in2',up,'out2');wire(mo,'in2',inc,'out2');wire(dk,'in',mo,'out2');last=dk
    for n,(i,it,_) in enumerate(cards):q=block('addUnitToDeck2',-200+300*(n%12),400+300*(n//12),player=P,unitInfo=(info(i,it),1),Count=(99,1));wire(q,'in',last,'out');last=q
    ev=block('onUnitCreated2',-2000,-600,plr=P,team=('c0',1),type=('Aircraft',1),cat2=('None',1),startup=('True',3),once=('False',3));m2=block('setMoney2',-1600,-700,amount=(MONEY,1),tp2=P);fu=block('nSetFuelV2',-1600,-400,group=('',1),fuel=(100,1),infFuel=('True',1),unitTrgt=('c0',3));wire(m2,'in2',ev,'out');wire(fu,'in',ev,'out');wire(fu,'inUnits',ev,'Unit')
    nodes['b'],nodes['c']=B,K;objects[:]=[o for o in objects if o.get('_type')!=15]
    for o in objects:
        if o.get('_type')==13:o['isBot']=False
    by=collections.OrderedDict();[by.setdefault(grp(i),[]).append(nm(i)) for i in L];what=f'Freedom Arrow {version}: {len(L)} aircraft in flight, to look at their models. Pick a card in the plane panel, click on the map, the plane flies in. 99 of each, points and fuel do not run out, nobody shoots. '+' '.join(f'{k}: {", ".join(dict.fromkeys(v))}.' for k,v in by.items())
    C.stamp(head,meta,NAME,str(uuid.uuid5(uuid.NAMESPACE_URL,NAME)),what,'BA Codex',0,False)
    for t in meta.get('teams',[]):
        for s in t.get('slots',[]):s['bot']=False
    C.native_goals_out_of_reach=lambda *a:None      # no conquest in it
    try:C.write(out,NAME,head,objects,nodes,meta)
    finally:C.native_goals_out_of_reach=goals
    # the scenario deck: seven empty places in each class and the first card, in the form of the vanilla missions
    CAT={'Recon':0,'Infantry':1,'GroundCombatVehicles':2,'Support':3,'Logistic':4,'Helicopters':5,'Aircrafts':6};S={k:[dict(cat=c,slot=s,modList=[],modListTr=[]) for s in range(7)] for k,c in CAT.items()};i,it,_=cards[0]
    S['Aircrafts'][0]=dict(unitId=i,cat=6,slot=0,modList=[dict(modId=m,optId=o,cost=0,run='',cwun='',type=7) for m,o in it],modListTr=[],count=1);spec=next(s for s,r in T['SpecializationsJson'].items() if r and r.get('Name')=='PLA PLAAF Air Force' or r and 'Air Force' in (r.get('Name') or '') and r.get('CountryId')==4)
    f=out/NAME/(NAME+'.bascr')
    with zipfile.ZipFile(f,'a',zipfile.ZIP_DEFLATED) as z:x=zipfile.ZipInfo(DECK+'.dek',(2026,11,4,0,0,0));x.create_system=3;x.external_attr=0o600<<16;z.writestr(x,C.enc(C.dump(dict(set2=S,v=6,name='Aircraft',spec1=spec,spec2=0,country=4))),zipfile.ZIP_DEFLATED)
    print(f'{NAME}: {len(L)} aircraft, {len(cards)} cards'+(f', NOT IN A UNIT: {missing}' if missing else ''))
    assert not missing and len(L)>=50,(NAME,'an aircraft of gear-lists/dev.json has no unit any more',missing)
    return [dict(unit=i,name=nm(i),nation=grp(i),load=s) for i,_,s in cards]

def files(T, version):
    """{path in the package: bytes}"""
    with tempfile.TemporaryDirectory() as d:
        build(T, version, Path(d)); return {'UserData/FreedomArrow/scenarios/'+f.relative_to(d).as_posix(): f.read_bytes() for f in Path(d).rglob('*') if f.is_file()}
