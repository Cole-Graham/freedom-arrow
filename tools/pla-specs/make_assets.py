"""Make the next Freedom Arrow assets package (models, music, voices) from the previous one plus the model build's changes.

Lateralus 13 Nov 2026: gameplay and assets are ALWAYS published separately. Lateralus 3 Dec 2026 ("Just tell me if its necessary", "go"):
no complete package any more, not even inside a model build. The new assets package = the previous assets package, minus the asset
files the build drops, plus the asset files that differ. Only mod.json, README.md and the version line of UserData/FAAssets/manifest.json
are written here; the runtime does not pin those three. Called by package.py."""
from pathlib import Path
import hashlib,json,os,subprocess,tempfile,zipfile,zlib
ASSET=('Mods/FAModels.dll','Mods/FAMusic.dll','Mods/FAUnitAnimationPivots.dll','Mods/FA099bAnimationFix.dll','UserData/FAModels/','UserData/FAMusic/','UserData/FAAssets/','UserData/FreedomArrow/Native/')
MAN='UserData/FAAssets/manifest.json'
enc=lambda x:(json.dumps(x,indent=2,ensure_ascii=False)+'\n').encode()
def digest(p):
    with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
def _bytes(b):return b.read_bytes() if isinstance(b,Path) else b
def build(prev,changed,gone,man,V,GV,out,zip='zip'):
    """prev: previous assets .bamod; changed: {name: bytes or Path} new or different asset files (MAN excluded); gone: asset names to remove;
    man: the manifest dict to write (its version and notes are set here)."""
    prev,out=Path(prev),Path(out)
    assert all(n.startswith(ASSET) and n!=MAN for n in changed) and all(n.startswith(ASSET) for n in gone),'only asset files'
    with zipfile.ZipFile(prev) as p:
        mod=json.loads(p.read('mod.json'));old={i.filename:i.CRC for i in p.infolist()}
    gone=sorted(n for n in gone if n in old and n not in changed)
    new=[n for n in changed if n not in old];upd=[n for n in changed if n in old]
    PV=mod['version']
    mod.update(version=V,description=f'Freedom Arrow 0.8 models (China/PLA and live RU/US), music and voices. Made from gameplay {GV}; '
               f'a gameplay build names the assets version it needs. Assets {PV} plus {len(new)} new and {len(upd)} changed files.')
    readme=(f'# Freedom Arrow — Models and Music {V}\n\nThe models, music and voices of Freedom Arrow {GV}. Install it with the gameplay '
            f'package of the same build. Assets {PV} plus {len(new)} new and {len(upd)} changed files.\n')
    man=dict(man);man.update(version=V,notes=[f'Freedom Arrow 0.8 models, music and voices {V}, made from gameplay {GV}.'])
    subprocess.run(['cp','--reflink=auto',str(prev.resolve()),str(out.resolve())],check=True)
    with tempfile.TemporaryDirectory() as tmp:
        if gone:
            lst=Path(tmp)/'drop.txt';lst.write_text('\n'.join(gone)+'\n')
            with lst.open() as f:subprocess.run([zip,'-q','-nw','-d',str(out.resolve()),'-@'],stdin=f,check=True)   # -nw: names contain [ ]
        stage=Path(tmp)/'stage'
        files={**changed,'mod.json':enc(mod),'README.md':readme.encode(),MAN:enc(man)}
        for n,b in files.items():
            f=stage/n;f.parent.mkdir(parents=True,exist_ok=True)
            if isinstance(b,Path):os.link(b,f) if os.stat(b).st_dev==os.stat(stage).st_dev else f.write_bytes(b.read_bytes())
            else:f.write_bytes(b)
        lst=Path(tmp)/'add.txt';lst.write_text('\n'.join(sorted(files))+'\n')
        with lst.open() as f:subprocess.run([zip,'-q','-nw',str(out.resolve()),'-@'],stdin=f,cwd=stage,check=True)
    with zipfile.ZipFile(out) as o:
        got={i.filename:i.CRC for i in o.infolist()}
        assert set(got)==(set(old)-set(gone))|set(files),'assets package = previous - gone + changed'
        assert all(got[n]==zlib.crc32(_bytes(b)) for n,b in changed.items()),'a changed asset file was not written'
        assert all(got[n]==old[n] for n in got if n not in files),'an unchanged asset file differs from the previous assets'
        assert json.loads(o.read('mod.json'))['version']==V and json.loads(o.read(MAN))['version']==V
    return {'file':out.name,'sha256':digest(out),'size':out.stat().st_size,'files':len(got),'previous':PV,'new':len(new),'changed':len(upd),'removed':len(gone)}
