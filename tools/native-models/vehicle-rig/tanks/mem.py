"""mem.py RUN : video memory of every tank's battle sheets in a run, in MiB (limit for a tank 9.1, for an IFV and the Type 16 13.4). The tank's own track and wreck sheets count as Unity packs them (BC7, all steps)"""
import json,os,sys,glob,struct;from PIL import Image
sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'../..'));import arsenal_budget as A
R=sys.argv[1]+'/'
for u in json.load(open(R+'units.json'))['units']:
    if not u.get('vehicle') or u['slug'].endswith('_armory'):continue
    v=json.load(open(R+'in/'+u['vehicle']));D=R+f"veh/{v['folder'].split('/')[-1]}/Textures/";s=o=w=0
    for m in v['mats']:
        if 'tex' in m:s+=sum(A.memory(A.hdr(f)) for e in('','_n','_mask') for f in[R+'in/'+m['tex'][:-4]+e+'.fat'] if os.path.exists(f))
        else:
            x=sum(Image.open(f).size[0]*Image.open(f).size[1]*4/3 for f in glob.glob(D+m['png']+('_[cnm]*.png' if m['png'].endswith(('Track','wreck','wreck_track')) else '*.png')));w+=x if 'wreck' in m['png'] else 0;o+=0 if 'wreck' in m['png'] else x
    print(f"{u['slug']:12} sheets {s/2**20:6.2f}  own track {o/2**20:5.2f}  wreck {w/2**20:5.2f}  together {(s+o)/2**20:6.2f}")
