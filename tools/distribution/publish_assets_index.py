"""Publish an Assets package as single files for the launcher (Lateralus 17 Nov 2026, thread 1571554273639006392: "change the updates for
the assets on the dedicated launcher, so that only changed and new models have to be downloaded, instead of the entire assets pack").
Each installed file of the .bamod (Mods/, Plugins/, UserData/, UserLibs/) goes to R2 once, gzipped, named by the SHA-256 of its content:
https://freedomarrow.app/assets/files/<sha256>.gz. Files already on R2 are not uploaded again, so a new Assets version uploads only its
changed files. The file list goes to https://freedomarrow.app/assets/index/<package>.files.json. The full .bamod stays as it is for dev
builds and for launchers up to 1.1.4; bin/ba-publish-manifest links the list from the manifest when it exists.
Bundles (Lateralus 10 Dec 2026, thread 1567745029781454889: "even if we bring it down to 1000-3000 thats a lot better"; "bundle the paint
variants"): the same files are also packed into download bundles, so a fresh install makes ~1,500 requests instead of ~18,000. One bundle
per model (mesh, detail levels, textures), one per model paint variant (@Name), one per voice faction/command folder, one for the paint
.png files and one for other small UserData files. DLLs, music tracks and files of 64 MB or more stay single. A bundle is a zip of the
installed paths, named by the SHA-256 of its sorted path/content list: https://freedomarrow.app/assets/bundles/<id>.zip, so an unchanged
bundle keeps its name and is not uploaded again. The index lists them under "bundles"; launchers before 1.1.24 ignore that field and keep
using the single files. Nothing on R2 is replaced or deleted.
Usage: publish_assets_index.py ASSETS.bamod [--dry-run] [--index-name NAME]"""
import argparse,gzip,hashlib,json,os,re,shutil,subprocess,tempfile,urllib.request,zipfile
from pathlib import Path
RCLONE='/nix/store/42rnb5c0v5pjzhlcx46ww02jpa917f23-rclone-1.74.4/bin/rclone';RCONF=str(Path.home()/'.config/ba-codex/r2-rclone.conf')
BASE='https://freedomarrow.app/assets/files/';BUNDLES='https://freedomarrow.app/assets/bundles/';SINGLE=64<<20;SHACACHE=Path.home()/'.cache/fa-bundle-sha';ROOTS=('Mods/','Plugins/','UserData/','UserLibs/');BATCH=1<<30
def rc(*args):return subprocess.run([RCLONE,'--config',RCONF,*args],check=True,capture_output=True,text=True).stdout
p=argparse.ArgumentParser();p.add_argument('bamod',type=Path);p.add_argument('--dry-run',action='store_true')
p.add_argument('--index-name',help='index file name (default <package>.files.json); for tests that must not replace a published list')
a=p.parse_args()
def bundle_key(path,size):
    """The bundle a file goes in, or None for a single file."""
    if size>=SINGLE:return None
    parts=path.split('/')
    if path.startswith('UserData/FAModels/paint/'):return 'paint'
    if path.startswith('UserData/FAModels/') and len(parts)==3:
        name=parts[2];stem,variant=(name.split('@',1)+[''])[:2]
        base=re.split(r'_(?:lo\d*|static|tex\d+|l\d|n|mask)(?:_|$)',os.path.splitext(stem)[0])[0]
        return 'model:'+base+('@'+os.path.splitext(variant)[0] if variant else '')
    if path.startswith('UserData/FAMusic/Voice/') and len(parts)>5:return 'voice:'+'/'.join(parts[3:5])
    if path.startswith('UserData/FAMusic/Packs/'):return None
    if path.startswith('UserData/') and size<(1<<20):return 'small'
    return None
z=zipfile.ZipFile(a.bamod);mod=json.loads(z.read('mod.json'))
assert mod['id']=='freedomarrow.assets.live',mod['id']
entries=[i for i in z.infolist() if not i.is_dir() and i.filename.replace('\\','/').startswith(ROOTS)]
paths=[i.filename.replace('\\','/') for i in entries];assert len(set(p.lower() for p in paths))==len(paths),'two entries differ only in case'
have={x.removesuffix('.gz') for x in rc('lsf','r2:freedomarrow/assets/files/').split()}
files,todo=[],{}
for i,path in zip(entries,paths):
    h=hashlib.sha256()
    with z.open(i) as s:
        for chunk in iter(lambda:s.read(1<<20),b''):h.update(chunk)
    sha=h.hexdigest();files.append({'path':path,'size':i.file_size,'sha256':sha})
    if sha not in have:todo.setdefault(sha,i)
todo=[(i,sha) for sha,i in todo.items()]
print(f'{a.bamod.name}: {len(files)} files, {sum(f["size"] for f in files)/1e9:.2f} GB; {len(todo)} not on R2 yet ({sum(i.file_size for i,_ in todo)/1e9:.2f} GB)')
groups={}
for i,f in zip(entries,files):
    k=bundle_key(f['path'],f['size'])
    if k:groups.setdefault(k,[]).append((i,f))
bundles=[]
for k,members in sorted(groups.items()):
    members.sort(key=lambda m:m[1]['path'].lower())
    bid=hashlib.sha256(''.join(f"{f['path']}\0{f['sha256']}\n" for _,f in members).encode()).hexdigest()
    bundles.append({'id':bid,'key':k,'members':members})
have_b={x.removesuffix('.zip') for x in rc('lsf','r2:freedomarrow/assets/bundles/').split()}
new_b=[b for b in bundles if b['id'] not in have_b]
singles=len(files)-sum(len(b['members']) for b in bundles)
print(f'bundles: {len(bundles)} ({len(new_b)} not on R2 yet, {sum(f["size"] for b in new_b for _,f in b["members"])/1e9:.2f} GB) + {singles} single files = {len(bundles)+singles} downloads for a fresh install')
if a.dry_run:raise SystemExit
uploaded=0
with tempfile.TemporaryDirectory(dir=a.bamod.parent) as tmp:   # on disk next to the package, not in RAM-backed /tmp
    tmp=Path(tmp);batch=0
    def flush():
        global uploaded
        if not any(tmp.iterdir()):return
        rc('copy',str(tmp),'r2:freedomarrow/assets/files/','--transfers','8','--no-traverse','--header-upload','Cache-Control: public, max-age=31536000, immutable')
        uploaded+=sum(1 for _ in tmp.iterdir());shutil.rmtree(tmp);tmp.mkdir()
        print(f'  uploaded {uploaded}/{len(todo)}',flush=True)
    for i,sha in todo:
        with z.open(i) as s,gzip.GzipFile(tmp/(sha+'.gz'),'wb',compresslevel=6,mtime=0) as g:shutil.copyfileobj(s,g,1<<20)
        batch+=i.file_size
        if batch>=BATCH:flush();batch=0
    flush()
    # Bundles: deterministic zips (sorted entries, fixed time), uploaded in batches like the single files.
    done_b=0;batch=0
    def flush_b():
        global done_b
        n=sum(1 for _ in tmp.iterdir())
        if not n:return
        rc('copy',str(tmp),'r2:freedomarrow/assets/bundles/','--transfers','8','--no-traverse','--header-upload','Cache-Control: public, max-age=31536000, immutable')
        done_b+=n;shutil.rmtree(tmp);tmp.mkdir();print(f'  bundles uploaded {done_b}/{len(new_b)}',flush=True)
    for b in new_b:
        with zipfile.ZipFile(tmp/(b['id']+'.zip'),'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as out:
            for i,f in b['members']:
                zi=zipfile.ZipInfo(f['path'],date_time=(1980,1,1,0,0,0));zi.compress_type=zipfile.ZIP_DEFLATED;zi.external_attr=0o644<<16
                with z.open(i) as src,out.open(zi,'w',force_zip64=f['size']>(1<<31)) as dst:shutil.copyfileobj(src,dst,1<<20)
        zp=tmp/(b['id']+'.zip');h=hashlib.sha256()
        with open(zp,'rb') as fh:
            for chunk in iter(lambda:fh.read(1<<20),b''):h.update(chunk)
        SHACACHE.mkdir(parents=True,exist_ok=True);(SHACACHE/f"{b['id']}.{zp.stat().st_size}").write_text(h.hexdigest())
        batch+=sum(f['size'] for _,f in b['members'])
        if batch>=BATCH:flush_b();batch=0
    flush_b()
# Every bundle's zip size and SHA-256, read from R2 (also the ones uploaded for earlier versions).
meta={o['Name'].removesuffix('.zip'):o for o in json.loads(rc('lsjson','--hash','--hash-type','md5','r2:freedomarrow/assets/bundles/') or '[]')}
blist=[]
with tempfile.TemporaryDirectory() as tmp:
    for b in bundles:
        o=meta[b['id']];sha=None
        SHACACHE.mkdir(parents=True,exist_ok=True);cf=SHACACHE/(b['id']+'.'+str(o['Size']))
        if cf.exists():sha=cf.read_text().strip()
        else:
            with urllib.request.urlopen(urllib.request.Request(BUNDLES+b['id']+'.zip',headers={'User-Agent':'publish_assets_index'}),timeout=600) as r:
                h=hashlib.sha256()
                for chunk in iter(lambda:r.read(1<<20),b''):h.update(chunk)
            sha=h.hexdigest();cf.write_text(sha)
        blist.append({'id':b['id'],'size':o['Size'],'sha256':sha,'files':[f['path'] for _,f in b['members']]})
index={'schema':1,'id':mod['id'],'version':mod['version'],'package':a.bamod.name,'files_base':BASE,'mod_json':z.read('mod.json').decode('utf-8'),
       'files':sorted(files,key=lambda f:f['path'].lower()),'bundles_base':BUNDLES,'bundles':blist}
data=(json.dumps(index,separators=(',',':'))+'\n').encode()
name=a.index_name or a.bamod.name.removesuffix('.bamod')+'.files.json'
with tempfile.TemporaryDirectory() as tmp:
    (Path(tmp)/name).write_bytes(data);rc('copyto',str(Path(tmp)/name),'r2:freedomarrow/assets/index/'+name)
url='https://freedomarrow.app/assets/index/'+name
with urllib.request.urlopen(urllib.request.Request(url,headers={'User-Agent':'publish_assets_index'}),timeout=60) as r:assert r.read()==data,'index readback differs'
# Spot-check three uploaded files through the public address.
for f in files[:1]+files[len(files)//2:len(files)//2+1]+files[-1:]:
    with urllib.request.urlopen(urllib.request.Request(BASE+f['sha256']+'.gz',headers={'User-Agent':'publish_assets_index'}),timeout=120) as r:
        assert hashlib.sha256(gzip.decompress(r.read())).hexdigest()==f['sha256'],f['path']
print(json.dumps({'index':url,'size':len(data),'sha256':hashlib.sha256(data).hexdigest(),'files':len(files),'uploaded':uploaded,'bundles':len(blist),'bundles_uploaded':len(new_b)}))
