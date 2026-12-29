"""Offline copy of the runtime 'Field type mismatch' rule: every patched field must have the JSON
type the live (vanilla) table uses for that field. null where vanilla never has null fails.
Usage: python3 check_field_types.py PACKAGE.bamod [VANILLA_DIR]"""
import json,sys,zipfile
from collections import defaultdict
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'pla-hotfix39-worktree'))
from pipeline.tables import FIELD_TO_FILE
num={'int','float'}
def off(rows,vanilla):
    """rows: table -> {id: patched row}. The fields whose JSON type the live table does not use; also called by the data step (batch_0_9_5b.py), ten minutes before package.py"""
    bad=[]
    for tab in FIELD_TO_FILE:
        types=defaultdict(set)
        for r in json.loads((Path(vanilla)/(tab+'.json')).read_text()):
            for k,v in r.items():types[k].add(type(v).__name__)
        for key,row in rows(tab).items():
            if row is None:continue
            for f,v in row.items():
                t=type(v).__name__;ok=types.get(f)
                if ok is None:continue
                if t in ok or (t in num and ok&num and 'bool' not in ok):continue
                bad.append([tab,key,f,t,sorted(ok)])
    return bad
if __name__=='__main__':
    V=Path(sys.argv[2] if len(sys.argv)>2 else '/home/sam/tars/work/ba-dev/replicas/codex/work/lateralus-infantry-20261110/vanilla')
    z=zipfile.ZipFile(sys.argv[1]);bad=off(lambda tab:json.loads(z.read('UserData/FreedomArrow/constants/'+FIELD_TO_FILE[tab])),V)
    from collections import Counter
    print(json.dumps({"package":sys.argv[1],"violations":len(bad),"by_field":{f"{a}.{c} {d}":n for (a,c,d),n in Counter((b[0],b[2],b[3]) for b in bad).items()},"first":bad[:8]},indent=1))
    sys.exit(1 if bad else 0)
