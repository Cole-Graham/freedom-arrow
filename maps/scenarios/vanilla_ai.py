"""The vanilla Skirmish AI on our Skirmish maps (Lateralus 22 Dec 2026: "make sure all the mod's maps have versions for our custom AI and the vanilla AI").

Until 0.9.15-dev.34 the 22 "[FA] ... Skirmish" maps had bot slots and no AI script, so their bots never did anything: Broken Arrow's Skirmish AI is not in the
engine, it is a script inside each vanilla Skirmish map. That script is the same on every vanilla map apart from its named points, and it finds its zones
by asking the game who owns what. So one copy (Dam_Skirmish, read from the installed game at build time) goes into each of our maps:
- its players, teams, zones, income option and points are linked to ours. The points come from vanilla_ai_points.json (vanilla_ai_points.py);
- all ground, helicopter and plane spawns of our map are used, not only the first one;
- left out: vanilla's Map-Size block (it hides zones and sets the vanilla score), its day time block, and its money (our economy pays bots and players);
- the zone garrisons ("DEF A" to "DEF L") go to our first 12 zones by value; on a map with fewer zones the others never start.
The script part is written unencrypted: encrypted it is 10 MB per map and cannot be compressed, plain it is about 1 MB. The game reads both."""
import copy, json
from pathlib import Path
import common as C
HOST='Dam_Skirmish'
POINTS=json.loads(Path(__file__).with_name('vanilla_ai_points.json').read_text())
LETTERS='ABCDEFGHIJKL'
MAX_PINS=8   # rndData has at least this many inputs in the vanilla script
def base(name):return name.rsplit(' ',1)[0]
def point(name):
    """vanilla point name -> (side, our point name)"""
    side='A' if name.endswith('A') or name.startswith(('Air Gate A','Check A')) else 'B'
    n=name.replace('Air Gate A','Air Gate ').replace('Check A-','Check ').replace('Check B-','Check ')
    if n.startswith('Tag Nuke'):n=n[:-1]
    elif n.endswith('A'):n=n[:-1]
    return f'{side} {n}'
def props(b):return {p['k']:p for p in b.get('props_v2',[])}
def graft(game,name,head,objects,nodes,meta):
    p=POINTS[base(name)];assert p['map']==head['map'],(name,head['map'])
    vn,vo,vm=copy.deepcopy(C.read_native(game,HOST)[1:]);blocks={b['id']:b for b in vn['b']};old={o['_uid']:o for o in vo}
    # ---- blocks that stay out ----
    kids={}
    for b in vn['b']:kids.setdefault(b.get('subid'),[]).append(b['id'])
    def tree(i):
        r=[i]
        for k in kids.get(i,[]):r+=tree(k)
        return r
    named={props(b)['keyName'].get('v'):b['id'] for b in vn['b'] if b['nnKey']=='subgraph'}
    root=next(b['id'] for b in vn['b'] if b['nnKey']=='subgraph' and b.get('subid') is None)
    out=set()
    for k in ('Map-Size','Time'):
        i=named[k];assert blocks[i]['subid']==root;out|=set(tree(i))
    money=[b['id'] for b in vn['b'] if b['nnKey'] in ('setMoney2','setIncome2')];assert len(money)==20;out|=set(money)
    # ---- zones: ours by value, then by letter ----
    zones=sorted((o for o in objects if o.get('_type')==15),key=lambda o:(-C.weights(name)[str(o['_uid'])],o['_dname']))[:len(LETTERS)]
    want=dict(zip(LETTERS,zones))
    value={b['id']:props(b)['value'].get('v') for b in vn['b'] if b['nnKey']=='mission_storage'}
    zone_node={}
    for c in vn['c']:
        if c['a'] in value and value[c['a']].startswith('OBJ') and blocks[c['b']]['nnKey']=='getObjZone':zone_node[value[c['a']][3:]]=c['b']
    assert sorted(zone_node)==list(LETTERS),zone_node
    def path(b):
        r=[]
        while b.get('subid') is not None:b=blocks[b['subid']];r.append(props(b)['keyName'].get('v'))
        return r
    chain={'A':[],'B':[]}   # the "do we hold our half?" gates that send a side from its first line to its second
    for c in vn['c']:
        if blocks[c['a']]['nnKey']!='ozCaptured' or not value.get(c['b'],'').startswith('OBJ'):continue
        w=path(blocks[c['a']])
        if 'DEF' in w:
            if value[c['b']][3:] not in want:out.add(c['a'])   # a zone letter our map does not have: its garrison never starts
        else:chain['A' if 'MOVE-A' in w else 'B'].append(c);assert 'MOVE-A' in w or 'MOVE-B' in w,w
    assert (len(chain['A']),len(chain['B']))==(13,14),{k:len(v) for k,v in chain.items()}
    # ---- objects: ours stay as they are, the script's points and triggers come in ----
    uid=C.new_uid(objects);link={0:0};by={(o['_type'],o['_dname']):o['_uid'] for o in objects}
    def add(o,label,pos):
        nonlocal uid
        o=copy.deepcopy(o);o.update(_uid=uid,_dname=label,pos=C.vec(dict(X=pos[0],Y=pos[1],Z=pos[2])));objects.append(o);uid+=1;return o['_uid']
    team={o['_uid']:o['_dname'][0] for o in objects if o.get('_type')==3}
    spawns={(s,t):[o['pos'] for o in objects if o.get('_type')==10 and team[o['team']['id']]==s and t in (o.get('spawnType2') or [1,4,5])] for s in 'AB' for t in (1,4,5)}
    extra={}
    for u,o in old.items():
        t,n=o['_type'],o['_dname']
        if t in (3,13):link[u]=by[(t,n)]
        elif t==6 and n.startswith('SPWN'):
            s=n[-2];kind=4 if ' H ' in n else 5 if ' AIR ' in n else 1;ps=(spawns[(s,kind)] or spawns[(s,1)])[:MAX_PINS];assert ps,(name,n)
            ids=[add(o,f'AI {n[:-1]}{i+1}',(q['X'],q['Y'],q['Z'])) for i,q in enumerate(ps)];link[u]=ids[0];extra[u]=ids[1:]
        elif t==14 or (t==6 and 'camera' not in n):link[u]=add(o,'AI '+n,p['points'][point(n)])
        elif n=='ui_lobby_Income_title':link[u]=next(q['_uid'] for q in objects if q.get('desc')=='ui_lobby_Income_desc')
        elif n=='ui_lobby_Size_Title' and (t,n) in by:link[u]=by[(t,n)]   # our map has the option already (Baltiisk, Dead Center)
        elif n=='ui_lobby_Size_Title':
            small=name.startswith(('[FA] [1v1]','[FA] [2v2]'));o=copy.deepcopy(o);d=2 if small else 0   # small: two active players per side
            o.update(_uid=uid,OptionUID=uid,defV=d,tstV=d,OptionDefaultValue=d,GetValue=d,ord=9,OptionOrder=9);objects.append(o);link[u]=uid
            opt=copy.deepcopy(next(q for q in vm['pblOpt'] if q['id']==u));opt.update(id=uid,ord=9)
            if d:opt['defV']=d
            meta['pblOpt'].append(opt);uid+=1
    for l,i in zone_node.items():props(blocks[i])['val']['v']=f"c{want[l]['_uid']}" if l in want else 'c0'
    # each side's half of the zones, those nearest its own ground spawns first
    def centre(s):q=spawns[(s,1)];return sum(p['X'] for p in q)/len(q),sum(p['Z'] for p in q)/len(q)
    ca,cb=centre('A'),centre('B');near=lambda o,q:(o['pos']['X']-q[0])**2+(o['pos']['Z']-q[1])**2
    half={s:sorted((o for o in objects if o.get('_type')==15),key=lambda o:near(o,own)-near(o,other)) for s,own,other in (('A',ca,cb),('B',cb,ca))}
    half={s:v[:max(1,min(6,len(v)//2))] for s,v in half.items()}   # an odd zone in the middle belongs to neither
    fixed=set(zone_node.values());made=[];model=blocks[zone_node['A']];num=max(blocks)+500000
    for s,cs in chain.items():
        for i,c in enumerate(cs):
            b=copy.deepcopy(model);b.update(id=num,subid=blocks[c['a']]['subid']);props(b)['val']['v']=f"c{half[s][i%len(half[s])]['_uid']}";made.append(b);c.update(b=num,e=num);num+=1
    for b in made:blocks[b['id']]=b;fixed.add(b['id'])
    vn['b']+=made
    # ---- our own few blocks get numbers the script does not use ----
    top=max(blocks)+1000;mine={b['id']:top+i for i,b in enumerate(nodes['b'])}
    own_modes=sum(b['nnKey']=='setConquestMode' for b in nodes['b'])
    for b in nodes['b']:
        b['id']=mine[b['id']]
        if b.get('subid') is not None:b['subid']=mine[b['subid']]
    for d in nodes.get('d',[]):
        for k in ('sa','sb','sc'):d[k]=mine.get(d[k],d[k])
    for c in nodes['c']:
        for k in ('a','b','e'):c[k]=mine[c[k]]
    # ---- link the script ----
    keep=[b for b in vn['b'] if b['id'] not in out];wires=[c for c in vn['c'] if c['a'] not in out and c['b'] not in out];nxt=top+1000
    for b in list(keep):
        if b['id'] in fixed:continue
        for q in b.get('props_v2',[]):
            v=q.get('v')
            if isinstance(v,str) and v[:1]=='c' and v[1:].isdigit() and v!='c0':
                u=int(v[1:]);assert u in link,(name,b['nnKey'],old.get(u,{}).get('_dname'));q['v']=f'c{link[u]}'
                if u in extra:   # the other spawns of that kind: one more input of the random pick each
                    for c in [c for c in wires if c['b']==b['id']]:
                        assert c['c']=='dt1' and blocks[c['a']]['nnKey']=='rndData',(b,c)
                        for i,e in enumerate(extra[u]):
                            n=copy.deepcopy(b);n['id']=nxt;props(n)['val']['v']=f'c{e}';keep.append(n);wires.append(dict(c,b=nxt,e=nxt,c=f'dt{i+2}'));nxt+=1
    nodes['b']+=keep;nodes['c']+=wires;gone=out
    nodes['d']=nodes.get('d',[])+[d for d in vn['d'] if not {d['sa'],d['sb'],d['sc']}&gone]
    # which bot sits in which slot: the setup panel needs it to offer a deck per bot ("Same as player" by default), as on the vanilla Skirmish maps. Only here:
    # on the PvE maps the waves are fixed, and a known bot would get its waves swapped for the player's deck
    for tm in meta['teams']:
        for s in tm['slots']:s['botId']=by[(13,s['playerName'])]
    for k in ('hasDiff','diff'):head[k]=C.read_native(game,HOST)[0][k]
    for k in ('hasDiff','meDiff'):meta[k]=vm[k]
    check(name,objects,nodes,own_modes)
def add(game,out,names):
    for name in names:
        assert base(name) in POINTS,(name,'has no AI points: maps/README.md "Bots on every map"')
        head,nodes,objects,meta=C.read_bascr(out/name,name);graft(game,name,head,objects,nodes,meta);C.write(out,name,head,objects,nodes,meta,plain_script=True)
def check(name,objects,nodes,own_modes):
    ids={b['id'] for b in nodes['b']};assert len(ids)==len(nodes['b']),(name,'block number used twice')
    assert all(c['a'] in ids and c['b'] in ids for c in nodes['c']),(name,'wire to a missing block')
    subs={b['subid'] for b in nodes['b'] if b.get('subid') is not None};assert subs<=ids,(name,'missing subgraph')
    uids=[o['_uid'] for o in objects];assert len(uids)==len(set(uids)),(name,'object number used twice');have=set(uids)|{0}
    for b in nodes['b']:
        for q in b.get('props_v2',[]):
            v=q.get('v')
            if isinstance(v,str) and v[:1]=='c' and v[1:].isdigit():assert int(v[1:]) in have,(name,b['nnKey'],q)
    k=[b['nnKey'] for b in nodes['b']];n={x:k.count(x) for x in ('spawnMultiUnits','moveComplex','captureObj','findObjZone','setConquestMode')}
    assert n['spawnMultiUnits']>=290 and n['captureObj']==188 and n['setConquestMode']==own_modes>=1,(name,n)   # the conquest mode of our map, not vanilla's
