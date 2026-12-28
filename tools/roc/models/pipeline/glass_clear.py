"""Clear windows on the ROC vehicles (Osama 28 Dec 2026, thread 1567745029781454889: "on my screen, glass is still cloudy for a lot of taiwanese
units, like the MTWV, Thunderbolt 2000, can you make it clear?"). Clear glass is drawn as a WHITE sheet at its opacity (BuildRocNative.cs, FAModels):
Thunderbolt-2000 had 0.35, MTWV 0.25, Kung Feng VI 0.15, six others 0.10. Now 0.025, as on the Chinese trucks (PHL-16); what is at 0.03 or less stays (Tien Kung III, Land Sword II and Antelope in battle).
Aircraft whose canopy is a vanilla glass (tools/native-models/glass_map.py) keep their entry. stage_roc.py calls it last, so a new stage keeps it.
usage: glass_clear.py DIR   (every m_roc_*.mat.json in it; prints what changed)"""
import glob,json,os,re,sys
CLEAR=0.025;KEEP=re.compile(r'm_roc_(ah1w|ah64e|f16a|f16v|f5f|fck1|mirage|uh60m|ec225)_')
def run(d):
    out={}
    for f in sorted(glob.glob(os.path.join(d,'m_roc_*.mat.json'))):
        b=os.path.basename(f)
        if KEEP.match(b):continue
        j=json.load(open(f));was=json.dumps(j)
        for v in j.values():
            for e in (v,v.get('fallback') or {}):
                if e.get('clearGlass') and e.get('opacity',CLEAR)>0.03:out.setdefault(b,[]).append(e['opacity']);e['opacity']=CLEAR
        if json.dumps(j)!=was:
            t=f+'.new';json.dump(j,open(t,'w'),indent=1);os.replace(t,f)   # a new file: the stage holds hard links
    return out
if __name__=='__main__':
    for b,o in run(sys.argv[1]).items():print(b,o,'->',CLEAR)
