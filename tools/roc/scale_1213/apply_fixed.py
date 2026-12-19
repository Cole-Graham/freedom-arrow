"""Apply the 13 Dec 2026 ROC scale fixes to the ROC model sources (run only after Osama approves the PR "ROC scale fixes + aircraft liveries").
The 54 fixed .fam files are not in git (ROC models live on the deck); they sit in work/roc-scale-1213/fixed/UserData/FAModels with the
sha256 in manifest.json. Each goes to its source folder (roc-20261125/veh/models, roc-20261125/cm11era, tw-models-1204/basic/fam), which
stage_roc.py copies into the ROC stage. The originals are backed up first.
usage: python3 apply_fixed.py            dry run: list every file, check hashes
       python3 apply_fixed.py --apply    back up the 54 originals to work/roc-scale-1213/backup-<time>/ and copy the fixed files in
Undo: copy the backup folder's files back to the source_dir named in its restore.json, then rerun stage_roc.py."""
import json,hashlib,os,shutil,sys,time
H=os.path.dirname(os.path.abspath(__file__));W='/home/sam/tars/work/ba-dev/replicas/codex/work'
FIX=W+'/roc-scale-1213/fixed/UserData/FAModels'
sha=lambda p:hashlib.sha256(open(p,'rb').read()).hexdigest()
m=json.load(open(H+'/manifest.json'));apply='--apply' in sys.argv;bad=0
for r in m:
    src=f"{FIX}/{r['file']}";dst=f"{W}/{r['source_dir']}/{r['file']}"
    ok=os.path.exists(src) and sha(src)==r['sha256'] and os.path.exists(dst)
    bad+=not ok;print(('ok ' if ok else 'BAD'),r['file'],'->',r['source_dir'])
if bad:sys.exit(f'{bad} problem(s); nothing applied')
if not apply:sys.exit(print('dry run: 54 files ready; rerun with --apply'))
B=W+'/roc-scale-1213/backup-'+time.strftime('%Y%m%d-%H%M%S');os.makedirs(B);restore=[]
for r in m:
    dst=f"{W}/{r['source_dir']}/{r['file']}";shutil.copy2(dst,f"{B}/{r['file']}");restore.append(dict(file=r['file'],source_dir=r['source_dir'],sha256=sha(dst)))
    shutil.copy2(f"{FIX}/{r['file']}",dst);assert sha(dst)==r['sha256'],dst
json.dump(restore,open(B+'/restore.json','w'),indent=1);print('applied 54 files; originals in',B)
