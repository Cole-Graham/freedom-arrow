"""Freedom Arrow version order (Lateralus 19 Nov 2026: playtests are 0.9.1, 0.9.2, ...; dev builds toward them are 0.9.1-dev.N).
Hotfixes are lettered (Lateralus 22 Nov 2026: "0.9.4b, 0.9.4c"), with dev builds toward them as 0.9.4b-dev.N.
Release candidates (Lateralus 28 Nov 2026: "we should start marking dev builds that are release candidates with RC from now on") are 0.9.8-rc.N:
dev builds < release candidates < the release. Order: 0.9.0-dev.44 < 0.9.1-dev.1 < 0.9.1 < 0.9.1b-dev.1 < 0.9.1b < 0.9.1c < 0.9.2-dev.1 < 0.9.2-rc.1
< 0.9.2-rc.2 < 0.9.2. From 1.0.0 (Lateralus 27 Dec 2026: "the next patch will be 1.0.0") the first number counts too: 0.9.16c < 1.0.0-dev.1 < 1.0.0."""
import re
PATTERN=r'\d+\.(\d+)\.(\d+)([b-z])?(?:-(dev|rc)\.(\d+))?'
def key(v):
    m=re.fullmatch(PATTERN+r'(?:-[a-z]+\d*)?',v)   # a local test build such as 0.9.7-dev.9-roc1 sorts as 0.9.7-dev.9
    if not m:raise ValueError(f'not a Freedom Arrow version: {v}')
    major=int(v.split('.')[0]);minor,patch,letter,stage,n=int(m[1]),int(m[2]),(ord(m[3])-ord('a')) if m[3] else 0,m[4],m[5]
    t=(major,minor,patch,letter,{'dev':0,'rc':1}[stage],int(n)) if stage else (major,minor,patch,letter,2,0)
    return t+(1 if v!=m[0].split('-roc')[0] and re.search(r'-[a-z]+\d*$',v) and not re.fullmatch(PATTERN,v) else 0,)   # ROC branch: a test build sorts just after its base (it carries later changes)
def at_least(v,ref):return key(v)>=key(ref)
