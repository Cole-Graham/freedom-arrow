"""New / Updated map tags for the Create a lobby window (Lateralus 20 Nov 2026, MapLabels.cs).
Lateralus 1 Dec 2026 (thread 1568104480459722894): the tags last for the whole patch, hotfixes included ("those labels should stay unless we
do a major version change (e.g. 0.9.9 -> 0.9.10)"; "go"). Each lobby map in the new package is compared with the last playtest release of
an earlier patch: 0.9.9, 0.9.9b, 0.9.9c and the dev builds toward them compare with the newest 0.9.8 release; 0.9.10-dev.N with the newest
0.9.9 release. A name that release did not have is "new", or "updated" when it had the same name without the version number.
The live manifest keeps only the last two releases, so the map list of every release read here is recorded in MAP_LISTS (beside the
manifest); a release that has left the manifest is still found there."""
import hashlib, json, re, sys, urllib.request, zipfile
from pathlib import Path
WORK=Path('/home/sam/tars/work/ba-dev/replicas/codex/work');MANIFEST=WORK/'build-install/live-manifest.json';CACHE=WORK/'build-install/release-cache';MAP_LISTS=WORK/'build-install/map-lists.json'
sys.path.insert(0,str(Path(__file__).resolve().parent));from fa_version import key
PREFIX='UserData/FreedomArrow/scenarios/'
def base(name):return re.sub(r'\s+\d+(?:\.\d+)+$','',name.strip())
def lobby_maps(files):
    """files: package path -> bytes (or a zip). The map names the lobby lists: meta.json "scenario", Skirmish flavors left out."""
    names=set()
    for k in (files if isinstance(files,dict) else files.namelist()):
        if k.startswith(PREFIX) and k.endswith('/meta.json') and k.count('/')==4:
            raw=files[k] if isinstance(files,dict) else files.read(k)
            n=(json.loads(raw).get('scenario') or k.split('/')[3]).strip()
            if n.startswith('[FA]') and 'Skirmish' not in n:names.add(n)
    return names
def patch(v):return key(v)[:3]   # (major, minor, patch): 0.9.9b-dev.2 -> (0, 9, 9)
def package(v,g):
    """The gameplay package of release v (manifest entry g), found locally by sha256, else downloaded to CACHE."""
    for f in [CACHE/g['filename'],*WORK.glob('*/mod/out/*/'+g['filename'])]:
        if f.is_file() and f.stat().st_size==g['size'] and hashlib.sha256(f.read_bytes()).hexdigest()==g['sha256']:return zipfile.ZipFile(f)
    CACHE.mkdir(parents=True,exist_ok=True);f=CACHE/g['filename'];tmp=f.with_suffix('.part')
    # Cloudflare answers Python's default User-Agent with 403 (3 Dec 2026), so the download names itself.
    with urllib.request.urlopen(urllib.request.Request(g['url'],headers={'User-Agent':'freedom-arrow-build'}),timeout=600) as r,open(tmp,'wb') as w:
        while b:=r.read(1<<20):w.write(b)
    assert hashlib.sha256(tmp.read_bytes()).hexdigest()==g['sha256'],f'{g["url"]} does not match the manifest'
    tmp.rename(f);return zipfile.ZipFile(f)
def release(version):
    """(version, lobby map names) of the newest playtest release of an earlier patch than version."""
    rel={r['version']:r['gameplay'] for r in json.loads(MANIFEST.read_text())['releases']}
    lists=json.loads(MAP_LISTS.read_text()) if MAP_LISTS.exists() else {}
    older=[v for v in {*rel,*lists} if patch(v)<patch(version)]
    assert older,f'no playtest release before patch {patch(version)} in the manifest or {MAP_LISTS}'
    v=max(older,key=key)
    if v not in lists:
        lists[v]=sorted(lobby_maps(package(v,rel[v])))
        MAP_LISTS.write_text(json.dumps(dict(sorted(lists.items(),key=lambda x:key(x[0]))),indent=1,ensure_ascii=False)+'\n')
    return v,set(lists[v])
def labels(version,built):
    since,old=release(version);old_base={base(n) for n in old}
    maps={n:('updated' if base(n) in old_base else 'new') for n in sorted(lobby_maps(built)-old)}
    return since,(json.dumps({'since':since,'maps':maps},indent=1,ensure_ascii=False)+'\n').encode()
if __name__=='__main__':
    # map_labels.py VERSION SCENARIO_DIR: preview against a make_scenario.py output folder
    d=Path(sys.argv[2]);built={PREFIX+f.relative_to(d).as_posix():f.read_bytes() for f in d.rglob('meta.json')}
    print(labels(sys.argv[1],built)[1].decode())
