import sys,time,glob,json,resource
sys.path.insert(0,sys.argv[1])
from lazybundle import open_bundle
B=glob.glob('/home/sam/tars/work/ba-dev/game/BrokenArrow_Data/StreamingAssets/aa/PC/units_assets_all_*.bundle')[0]
t=time.time();env,bf=open_bundle(B);print('open',round(time.time()-t,1),'s',list(bf.files)[:5],flush=True)
for name,f in bf.files.items():
    if hasattr(f,'objects'):
        print(name,'objects',len(f.objects))
        for o in f.objects.values():
            if o.type.name=='AssetBundle':
                ab=o.read();keys=[k for k,v in ab.m_Container];print('container',len(keys));json.dump([[k,v.asset.path_id] for k,v in ab.m_Container],open('container.json','w'));break
print('time',round(time.time()-t,1),'maxrss MB',resource.getrusage(resource.RUSAGE_SELF).ru_maxrss//1024)
