"""addold.py RUN : the old DF-15 (m_df15, one piece, 0.8 as it was) as a second unit in the one run: Osama 2 Jan 2027 "I want to use our old DF-15 model, can we look at that one in the dev build? v2" (Virgil V1148, V1165 B). Files from the public package, kept in df15-0102/old"""
import json,os,shutil,sys,glob
H=os.path.dirname(os.path.abspath(__file__))+'/';R=H+sys.argv[1]+'/';S=os.path.abspath(H+'../../df15-0102/old')+'/';N=os.path.abspath(H+'../../land-wt/tools/native-models');sys.path.insert(0,N);import glass_map,surface
def flat(stem,out):      # as mkset.py does it
    d=json.load(open(S+stem+'.mat.json'));items=[]
    for k,v in d.items():
        if v.get('cockpitDonor'):v={**v,**(v.get('fallback') or {})};v.setdefault('clearGlass',True);v.setdefault('opacity',.025)
        items.append(dict(key=k,metallic=v.get('metallic',0),smoothness=v.get('smoothness',0),cutoff=v.get('cutoff',.5),alpha=v.get('alpha','OPAQUE'),clearGlass=bool(v.get('clearGlass')),opacity=v.get('opacity',1.),preserveSpecular=bool(v.get('preserveSpecular')),emissive=v.get('emissive') or [0,0,0],metallicRemap=v.get('metallicRemap') or [0,1],smoothnessRemap=v.get('smoothnessRemap') or [0,1]))
        if v.get('sourceCanopy'):items[-1]['sourceCanopy']=True
        g=glass_map.donor(stem,k,bool(v.get('clearGlass') or v.get('sourceCanopy')))
        if g:items[-1]['donor']=g
        if v.get('colorScale') and v['colorScale']!=[1,1,1]:print('LOST MULTIPLIER',stem,k,v['colorScale'])
    surface.apply(stem,items);json.dump(dict(items=items),open(out,'w'));return items
row=next(u for u in json.load(open(H+'../../build-inputs/native-sets/0.2.209/pla2-config.json'))['units'] if u['slug']=='catdf15');U=json.load(open(R+'units.json'))
if any(u['slug'].startswith('df15v2') for u in U['units']):sys.exit('already in it')
B='m_df15_lo_static';L=[B+'.fam',B+'_l1.fam',B+'_l2.fam']
for f in L+['m_df15_static.fam']+[os.path.basename(x) for x in glob.glob(S+'*.fat')]:shutil.copy(S+f,R+'in/')
for s in(B,'m_df15_static'):flat(s,R+f'in/{s}.matflat.json')
for a,f in(('',L),('_armory',['m_df15_static.fam'])):U['units'].append({**row,'name':'PLA DF-15 v2','slug':'df15v2'+a,'address':'FA/UKV/df15v2'+a,'fams':f,**({'armoryOnly':True} if a else {})})
json.dump(U,open(R+'units.json','w'),indent=1)
import arsenal_budget as A
for s in(B,'m_df15_static'):
    t={x for x,_ in A.parse_fam(open(S+s+'.fam','rb').read()) if x};print(s,len(t),'sheets',round(sum(A.memory(A.hdr(p)) for x in t for e in('','_n','_mask') for p in[S+x[:-4]+e+'.fat'] if os.path.exists(p))/2**20,1),'MiB')
