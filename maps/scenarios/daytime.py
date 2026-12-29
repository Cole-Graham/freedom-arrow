"""Time of day as a lobby setting on every map, and no map size (Lateralus 28 Dec 2026, thread 1568104480459722894: "Yes remove map size", "Add it to all maps that have multiple lighting settings").

- daytimes.json: the lighting versions of each terrain, read from the game's EnvironmentService (BA 1.5.0, data.unity3d of build 27569374; the Halloween versions are left out). Every terrain of ours has three to five.
- The setting starts at the time the map file has (head 'dtp', else the terrain's own default), so a match nobody touches looks as before: that choice runs no script at all. The others, and Random, use the blocks of the
  vanilla missions (getPblEnum, compare3, randomn2, dtpch).
- Baltiisk, Dead Center 2v2 and Airport had the vanilla blocks: they go, and get the same ones as every other map.
- Map size (Baltiisk, Dead Center 2v2) goes with its blocks: all zones were on and the play area was the same in every size. The match starts through the block of the large size, as on all other maps.
- PvE maps are made from these maps and get the setting with them; so do the vs AI maps. The lobby shows it in our box (LobbyOptionsBox.cs)."""
import json
from pathlib import Path
TIMES=json.loads(Path(__file__).with_name('daytimes.json').read_text())
SIZE,DAY,RANDOM='ui_lobby_Size_Title','ui_lobby_Daytime_Title','ui_lobby_random_nation'
WORDS={k:'ui_set_hangar_'+k for k in ('morning','day','day_overcast','evening','night')}
def prop(b,k):return next((p.get('v') for p in b.get('props_v2',[]) if p['k']==k),None)
def cut(nodes,gone):
    kids=lambda ids:{b['id'] for b in nodes['b'] if b.get('subid') in ids}
    while kids(gone)-gone:gone|=kids(gone)
    nodes['b']=[b for b in nodes['b'] if b['id'] not in gone];nodes['c']=[c for c in nodes['c'] if c['a'] not in gone and c['b'] not in gone]
    if 'd' in nodes:nodes['d']=[d for d in nodes['d'] if not {d['sa'],d['sb'],d['sc']}&gone]
def option(objects,meta,name):
    """Take the option out of the map; its number, or None."""
    o=[q for q in meta['pblOpt'] if q['name']==name];assert len(o)<2,name
    if not o:return None
    uid=o[0]['id'];meta['pblOpt'].remove(o[0]);mine=[q for q in objects if q['_uid']==uid];assert len(mine)==1 and mine[0]['_dname']==name;objects.remove(mine[0]);return uid
def readers(nodes,uid):return {b['id'] for b in nodes['b'] if b['nnKey']=='getPblEnum' and prop(b,'val')==f'c{uid}'}
def drop_size(objects,nodes,meta):
    uid=option(objects,meta,SIZE)
    if uid is None:return
    kind={b['id']:b for b in nodes['b']};read=readers(nodes,uid);tests={c['a'] for c in nodes['c'] if c['b'] in read};assert len(read)==1 and len(tests)==3 and all(kind[t]['nnKey']=='compare3' for t in tests)
    large=next(t for t in tests if prop(kind[t],'Signal_B')=='1');go=[c for c in nodes['c'] if c['b']==large];assert len(go)==1 and go[0]['d']=='true2'
    first=[c for c in nodes['c'] if c['a']==large and c['c']=='in2'];assert len(first)==1
    # everything only the size blocks lead to
    gone=read|tests
    while True:
        more={b['id'] for b in nodes['b'] if b['id'] not in gone and b['id']!=go[0]['a'] and (src:=[c['b'] for c in nodes['c'] if c['a']==b['id'] and c['c'].startswith('in')]) and all(s in gone for s in src)}
        if not more:break
        gone|=more
    cut(nodes,gone);nodes['c'].append(dict(first[0],a=go[0]['a'],c=go[0]['c']))
def drop_day(objects,nodes,meta):
    uid=option(objects,meta,DAY)
    if uid is None:return
    kind={b['id']:b for b in nodes['b']};gone=readers(nodes,uid)|{b['id'] for b in nodes['b'] if b['nnKey'] in ('dtpch','randomn2')}
    gone|={c['a'] for c in nodes['c'] if c['b'] in gone and kind[c['a']]['nnKey']=='compare3'}
    gone|={b['id'] for b in nodes['b'] if b['nnKey']=='delay' and (to:={c['a'] for c in nodes['c'] if c['b']==b['id']}) and to<=gone}
    cut(nodes,gone)
def add_day(head,objects,nodes,meta):
    times=TIMES[head['map']];now=head.get('dtp') or next(t['key'] for t in times if t.get('default'));default=[t['key'] for t in times].index(now)
    head['dtp']=meta['dtp']=now;count=len(times);assert 2<=count<=5
    uid=max(o['_uid'] for o in objects)+1;words={str(i):WORDS[t['word']] for i,t in enumerate(times)};words[str(count)]=RANDOM;assert len(set(words.values()))==count+1
    text='ui_lobby_Daytime_Description'
    objects.append({'desc':text,'nt':0,'defV':default,'tstV':default,'sld':False,'vals':dict(words),'ord':4,'v':1,'_uid':uid,'_type':102,'_dname':DAY,'OptionDescription':text,'OptionDefaultValue':default,'OptionNetworkType':0,
                    'GetValue':default,'OptionOrder':4,'OptionUID':uid})
    meta['pblOpt'].append({'id':uid,'name':DAY,'t':102,'desc':text,**({'defV':default} if default else {}),'drpdV':dict(words),'ord':4})
    start=[b['id'] for b in nodes['b'] if b['nnKey']=='start'];assert len(start)==1;top=max(b['id'] for b in nodes['b'])
    def node(key,x,y,*props):
        nonlocal top;top+=1;nodes['b'].append(dict(v=0,nnKey=key,px=float(x),py=float(y),id=top,rtpt=True,props_v2=[dict(k=k,v=v,t=t) for k,v,t in props]));return top
    def wire(a,pin,b,out):nodes['c'].append(dict(a=a,b=b,c=pin,d=out,e=b))
    def test(value,x,y):return node('compare3',x,y,('a','0',1),('Signal_B',str(value),1),('CompareAB','Equal',3))
    go=node('delay',-2600,-4000,('Time','0',1),('igGmSp','True',1));read=node('getPblEnum',-2600,-4300,('val',f'c{uid}',3));wire(go,'in2',start[0],'flow')
    light=[node('dtpch',-900,-4600+i*200,('dtp',t['key'],3)) for i,t in enumerate(times)]
    for i in range(count):
        if i==default:continue
        t=test(i,-2100,-4600+i*200);wire(t,'a',read,'outV');wire(t,'in2',go,'out2');wire(light[i],'in2',t,'true2')
    dice=test(count,-2100,-3500);wire(dice,'a',read,'outV');wire(dice,'in2',go,'out2')
    roll=node('randomn2',-1800,-3500,('MinValue','0.5001',1),('MaxValue',f'{count}.4999',1),('Round','True',3));wire(roll,'in2',dice,'true2')
    for i in range(count):t=test(i+1,-1400,-3500+i*200);wire(t,'a',roll,'Random');wire(t,'in2',roll,'out2');wire(light[i],'in2',t,'true2')
def apply(name,head,objects,nodes,meta):
    drop_size(objects,nodes,meta);drop_day(objects,nodes,meta);assert not [b for b in nodes['b'] if b['nnKey'] in ('getPblEnum','dtpch')],(name,'day or size blocks left')
    add_day(head,objects,nodes,meta)
    ids=[b['id'] for b in nodes['b']];assert len(ids)==len(set(ids)) and all(c['a'] in ids and c['b'] in ids for c in nodes['c']),(name,'wire to a missing block')
