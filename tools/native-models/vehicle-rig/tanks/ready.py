"""ready.py RUN [OLD] : is everything one Unity run reads in its folder? and what differs from an older run"""
import json,os,glob,sys
R,O=sys.argv[1]+'/',(sys.argv[2]+'/' if len(sys.argv)>2 else None);b=json.load(open(R+'units.json'))['units'];bad=[];w=0
for u in b:
    bad+=[f for f in u.get('fams',[]) if not os.path.exists(R+'in/'+f)]
    if not u.get('vehicle'):continue
    v=json.load(open(R+'in/'+u['vehicle']));D=R+f"veh/{v['folder'].split('/')[-1]}/";bad+=[f for f in(v['fbx'],v['wreck']) if f and not os.path.exists(D+f'Models/{f}.fbx')];w+=bool(v['wreck'])
    for m in v['mats']:bad+=[str(m)] if not(os.path.exists(R+'in/'+m['tex'][:-4]+'.fat') if 'tex' in m else glob.glob(D+f"Textures/{m['png']}*.png")) else []
    if O and os.path.exists(O+'in/'+u['vehicle']):
        o=json.load(open(O+'in/'+u['vehicle']));k=[x for x in v if o.get(x)!=v[x]]
        if k:print(u['slug'],'spec changed:',[(x,o.get(x),v[x]) if len(str(v[x]))<90 else x for x in k])
print(f'{len(b)} prefabs, {w} wrecks,',f'MISSING {bad}' if bad else 'every file is there');sys.exit(bool(bad))
