"""Copy the dependency closure of vanilla template prefabs (ripped project) into the native build project, keeping .meta files (GUIDs).
Ripped .shader files are empty stand-ins and .dll are stubs already in Plugins/BA: both skipped. usage: copy_templates.py RIPASSETS DESTASSETS PREFAB..."""
import sys,os,re,shutil
A,D=sys.argv[1],sys.argv[2];G={}
for r,_,fs in os.walk(A):
    for f in fs:
        if f.endswith('.meta'):
            m=re.search(r'^guid: ([0-9a-f]{32})',open(os.path.join(r,f),errors='ignore').read(4000),re.M)
            if m:G[m.group(1)]=os.path.join(r,f[:-5])
seen=set();todo=[os.path.join(A,p) for p in sys.argv[3:]];n=0
while todo:
    p=todo.pop()
    if p in seen:continue
    seen.add(p);e=os.path.splitext(p)[1].lower()
    if e in('.shader','.dll'):continue
    if e in('.prefab','.mat','.asset','.controller','.anim','.overrideController','.vfx','.mask'):
        for g in set(re.findall(r'guid: ([0-9a-f]{32})',open(p,errors='ignore').read())):
            if g in G:todo.append(G[g])
    rel=os.path.relpath(p,A);dst=os.path.join(D,'Rip',rel);os.makedirs(os.path.dirname(dst),exist_ok=True)
    shutil.copy2(p,dst);shutil.copy2(p+'.meta',dst+'.meta');n+=1
print('copied',n,'files')
