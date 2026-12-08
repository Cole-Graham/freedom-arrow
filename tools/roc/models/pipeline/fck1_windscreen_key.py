"""F-CK-1 front windscreen glass (Shawn1989 7 Dec 12:33: "I can see the mesh but it is too transparent. Could you rebuild it or replace the
texture of front cockpit canopy?"). The forward windscreen piece (162 triangles, z 2.99-4.08 m) carries the canopy glass colour
(0.85, 0.90, 0.95, 0.15) but kept the body texture name (tex1), so its .mat.json key had no entry: FAModels drew it as the body sheet at 15 %
opacity, smoothness 0.3, with no reflections. This adds that key with the same entry as the canopy (vanilla F-16 glass, donorAlpha 0.45), and
makes every F-16-glass fallback (used until an F-16 has loaded the donor) a visible, reflective smoked glass: opacity 0.30, preserveSpecular.
All four F-CK-1 .mat.json files in roc-20261125/quality-1202/FAModels; originals in roc-20261125/pre_fckglass_1207/."""
import sys,os,json,shutil,copy
sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
Q='/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/quality-1202/FAModels';B=Q+'/../../pre_fckglass_1207';os.makedirs(B,exist_ok=True)
def key(t,c):return t+'|'+','.join(f'{x:.4f}' for x in c)
for st in ('m_roc_fck1_static','m_roc_fck1_lo_static','m_roc_fck1_lo_static_l1','m_roc_fck1_lo_static_l2'):
    f=f'{Q}/{st}.mat.json'
    if not os.path.exists(f'{B}/{st}.mat.json'):shutil.copy(f,B)
    d=json.load(open(f'{B}/{st}.mat.json'));glass=d['|0.8500,0.9000,0.9500,0.1500'];added=[]
    for b,ss in read_fam(f'{Q}/{st}.fam'):
        for x in ss:
            k=key(x['tex'],x['col'])
            if abs(x['col'][3]-0.15)<1e-3 and k not in d:d[k]=copy.deepcopy(glass);added.append((k,len(x['idx'])//3))
    for v in d.values():
        if v.get('cockpitDonor')=='US_F16_Glass':v['fallback'].update(opacity=0.3,preserveSpecular=True)
    missing=[key(x['tex'],x['col']) for b,ss in read_fam(f'{Q}/{st}.fam') for x in ss if key(x['tex'],x['col']) not in d]
    json.dump(d,open(f,'w'),indent=1);print(st,'added',added,'keys without entry',missing)
