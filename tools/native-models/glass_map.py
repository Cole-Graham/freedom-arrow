"""Which vanilla glass each FA aircraft canopy gets (Osama 21 Dec 2026, thread 1567745029781454889: 5th gen = F-35, Su-57D / Su-75 = Su-57,
4th gen = F-16 Viper, helicopters = vanilla helicopter glass, "z-19 maybe from the Mi-28"; "apply the fixes to all of the canopies ... don't
forget the helos"). mkset.py calls donor() for every material of a model; BuildRocNative.cs DonorGlass copies glass-donors/<name>.json.
Models that are not listed keep their own glass (ground vehicles; Y-20, C-130 and B-21, whose vanilla relatives have painted windows).
Usage on the PC, on inputs that mkset.py already wrote: glass_map.py ~/ba-native/in/pla ~/ba-native/in/pla2 ~/ba-native/in/usru"""
import json,re,sys,glob,os
F35='US_F35B_Glass';SU57='RU_SU-57glass';F16='US_F16_Glass';MI28='RU_MI28N_glass';AH64='US_AH_64_Glass';AH1W='US_AH-1W_Glass';MI38='RU_MI38TGlass';MH6='US_AH_MH6_GLASS'
# (model file name pattern, glass, extra see-through materials that are canopy although not marked as clear glass)
MAP=[(r'm_j20',F35,r'canopy|0\.5500,0\.5000,0\.3500,0\.3500'),(r'm_j35_|m_j36_|m_j50_',F35,'source_canopy'),(r'm_j31_|m_kf21|m_f35|m_yf23',F35,None),
 (r'm_su57d|m_su75',SU57,None),
 (r'm_jh7a2',F16,r'_tex1\.png'),(r'm_j10|j10t|m_j11|m_j15|m_j16|m_j[5678]_|m_j8ii|m_su47n|m_f2_|m_f15se|m_f111|m_mirage2k|m_rafale|m_typhoon|m_tornado|m_roc_(f16|f5f|fck1|mirage)',F16,None),
 (r'm_tiger_',AH64,None),   # Tiger HAP v2 (Osama 28 Dec 2026: "the tiger glass looks wrong, should look more like vanilla"): flat panes as the Apache's
 (r'm_z10me',MI28,r'^\|0\.0000,0\.0000,0\.0000,0\.[14]000'),(r'm_z10|m_z19|m_z9|m_tiger',MI28,None),(r'm_z21',AH64,r'^\|0\.5000,0\.5000,0\.5000,0\.4500'),
 (r'm_roc_ah64e',AH64,None),(r'm_roc_ah1w',AH1W,None),(r'm_roc_ec225',MI38,r'^\|'),(r'm_z20|m_roc_uh60m',MH6,None)]
def donor(stem,key,clear):
    """vanilla glass name for one material of a model, or '' (stem = model file name without .fam)"""
    for pat,glass,extra in MAP:
        if re.match(pat,stem):return glass if clear or (extra and re.search(extra,key)) else ''
    return ''
def own_film(stem):
    """True: keep the seller's film layout (J-20 and J-20S, look approved by Osama 21 Dec 2026); others get the vanilla film scale (BuildRocNative.Film)"""
    return stem.startswith('m_j20')
if __name__=='__main__':
    n=0
    for d in sys.argv[1:]:
        for f in sorted(glob.glob(os.path.join(d,'*.matflat.json'))):
            j=json.load(open(f));stem=os.path.basename(f)[:-13];was=json.dumps(j)
            for i in j['items']:
                g=donor(stem,i['key'],i['clearGlass'] or i.get('sourceCanopy'));i.pop('donor',None);i.pop('ownFilm',None)
                if g and own_film(stem):i['ownFilm']=True
                if g:i['donor']=g   # no empty entry: a changed input file makes the builder rebuild the unit
            if json.dumps(j)!=was:open(f,'w').write(json.dumps(j));n+=1
            g={i['donor'] for i in j['items'] if i.get('donor')}
            if g:print(os.path.basename(d),stem,*g)
    print(n,'file(s) changed')
