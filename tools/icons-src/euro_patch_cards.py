"""Euro infantry card art (Osama 24 Dec 2026 03:2x: "make unit cards for them based on real life patches"): the real unit insignia sewn on the country's
camouflage, a role tab above, an amber DEV tab below. Input: RAW/<key>.png|jpg (Wikimedia Commons, docs/credits/euro-insignia.md). Output: OUT/FA_FOC_EU_<unit>-Portrait.jpg
(816x550, loaded on demand by CardIcons.cs) and .mask.png (816x548) for the battle card cut-out (CardArt.cs)."""
import sys,os,zlib,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
from scipy import ndimage as nd
RAW,OUT,FONT=sys.argv[1:4]; W,H=816,550; os.makedirs(OUT,exist_ok=True)
CARDS={ # unit name -> (patch, tab, country)
'DE Panzergrenadiere':('de_122','PANZERGRENADIERE','DE'),'DE MG-Gruppe':('de_122','MG3 GRUPPE','DE'),'DE sMG-Trupp':('de_122','sMG TRUPP','DE'),'DE Panzerpioniere':('de_10pd','PANZERPIONIERE','DE'),
'DE MELLS-Trupp':('de_45','MELLS','DE'),'DE Fliegerfaust-Trupp':('de_45','FLIEGERFAUST','DE'),'DE GMW-Trupp':('de_122','GMW 40 MM','DE'),'DE Heimatschutz':('de_bw','HEIMATSCHUTZ','DE'),
'DE Spaehtrupp':('de_aufkl8','SPÄHTRUPP','DE'),'DE ALADIN-Trupp':('de_aufkl8','ALADIN','DE'),'DE JFST':('de_art131','JFST','DE'),'DE Scharfschuetzen':('de_45','SCHARFSCHÜTZEN','DE'),
'FR Fantassins':('fr_2bb','FANTASSINS','FR'),'FR Voltigeurs':('fr_92ri','VOLTIGEURS','FR'),'FR Marsouins RMT':('fr_rmt','MARSOUINS','FR'),'FR Groupe LGI':('fr_2bb','LGI 51 MM','FR'),'FR Sapeurs':('fr_13rg','SAPEURS','FR'),
'FR Akeron MP':('fr_2bb','AKERON MP','FR'),'FR Mistral 3':('fr_40ra','MISTRAL 3','FR'),'FR Patrouille':('fr_12rc','PATROUILLE','FR'),'FR SAED':('fr_rmt','SAED','FR'),'FR Tireurs':('fr_92ri',"TIREURS D'ÉLITE",'FR'),
'UK Armoured Infantry':('uk_3div','ARMOURED INFANTRY','UK'),'UK Gurkhas':('uk_gurkha','GURKHA RIFLES','UK'),'UK Rangers':('uk_ranger','RANGER','UK'),'UK NLAW Section':('uk_3div','NLAW','UK'),'UK Assault Pioneers':('uk_3div','ASSAULT PIONEERS','UK'),
'UK Javelin':('uk_3div','JAVELIN','UK'),'UK Starstreak':('uk_ra','STARSTREAK','UK'),'UK Recce Patrol':('uk_3div','RECCE','UK'),'UK FST':('uk_ra','FIRE SUPPORT','UK'),'UK Sniper Pair':('uk_3div','SNIPER','UK'),
'IT Bersaglieri':('it_garibaldi','BERSAGLIERI','IT'),'IT Bersaglieri Assalto':('it_bers8','ASSALTO','IT'),'IT Guastatori':('it_genio21','GUASTATORI','IT'),'IT Lagunari':('it_lagunari','LAGUNARI','IT'),'IT Folgore':('it_bers1','FOLGORE 80 MM','IT'),
'IT Recupero':('it_log','RECUPERO','IT'),'IT Stinger':('it_garibaldi','STINGER','IT'),'IT Esploratori':('it_guide19','ESPLORATORI','IT'),'IT Acquisitori':('it_185','185° RRAO','IT'),'IT Tiratori scelti':('it_bers1','TIRATORI SCELTI','IT')}
CAMO={'DE':['#5a5f3c','#33421f','#7a5a38','#1d2016'],'FR':['#5d6b45','#8a7a55','#4a3524','#1a1b18'],'UK':['#8b8060','#5d6240','#5a4530','#39422c'],'IT':['#7f7a58','#4f5c38','#5b4632','#2e3a24']}
rgb=lambda s:np.array([int(s[i:i+2],16) for i in(1,3,5)],float)
def camo(c,seed):
    r=np.random.default_rng(seed); out=np.ones((H,W,3))*rgb(CAMO[c][0]); s=5 if c=='DE' else 24
    for k,col in enumerate(CAMO[c][1:]):
        n=nd.gaussian_filter(r.standard_normal((H,W)),(s,s*(1 if c in('DE','UK') else 2.2))); b=nd.gaussian_filter(r.standard_normal((H,W)),45); n=n/n.std()+(b/b.std()*.7 if c=='DE' else 0)
        out[n>(.75,.95,1.25)[k]]=rgb(col)
    y,x=np.mgrid[:H,:W]; weave=1+.05*((x%4<2)^(y%4<2))+r.normal(0,.035,(H,W)); fold=nd.gaussian_filter(r.standard_normal((H,W)),(30,90)); weave=weave*(1+.09*fold/fold.std())
    v=1-.62*np.clip(((x-W/2)/(W*.62))**2+((y-H/2)/(H*.72))**2,0,1); return out*(weave*v)[...,None]*.8
def flood(im,tol,ref=None):
    a=np.asarray(im.convert('RGB')).astype(int); ref=np.array(ref) if ref else np.median(np.concatenate([a[:6].reshape(-1,3),a[-6:].reshape(-1,3),a[:,:3].reshape(-1,3)]),0); near=(np.abs(a-ref).max(2)<tol)
    lab,n=nd.label(near); edge=set(lab[0])|set(lab[-1])|set(lab[:,0])|set(lab[:,-1]); return ~np.isin(lab,[i for i in edge if i])
POLY={'fr_rmt':((230,560),[(245,43),(300,80),(350,120),(395,180),(425,248),(415,285),(402,300),(410,340),(403,390),(385,385),(340,425),(290,452),(250,472),(237,487),(222,472),(180,450),(130,415),(85,378),(72,385),(72,310),(85,285),(62,265),(58,240),(70,195),(110,140),(160,90)]),
'fr_92ri':((0,0),[(120,132),(347,132),(345,148),(362,155),(347,180),(347,352),(283,405),(283,423),(250,427),(230,445),(200,425),(180,418),(183,403),(117,352)])}
def patch(key):
    f=next(f'{RAW}/{key}.{e}' for e in('png','jpg') if os.path.exists(f'{RAW}/{key}.{e}')); im=Image.open(f).convert('RGBA'); a=np.asarray(im)[...,3]>127
    if key=='de_bw': im=im.crop((235,0,730,490)); a=np.asarray(im)[...,3]>127
    if key=='fr_40ra':
        im=im.crop((300,245,655,735)); w,h=im.size; m=Image.new('L',(w,h)); ImageDraw.Draw(m).polygon([(.03*w,.02*h),(.97*w,.02*h),(.97*w,.66*h),(.86*w,.83*h),(.5*w,.985*h),(.14*w,.83*h),(.03*w,.66*h)],fill=255); a=np.asarray(m)>0
    elif key in POLY:   # photographed badges: hand-traced outline
        (ox,oy),pts=POLY[key]; m=Image.new('L',im.size); ImageDraw.Draw(m).polygon([(x+ox,y+oy) for x,y in pts],fill=255); a=np.asarray(m)>0; c=np.asarray(im.convert('RGB')).astype(int)
        if key=='fr_92ri':   # open windows in the metal
            lab,n=nd.label(nd.binary_opening(a&(c.mean(2)>95)&(c.max(2)-c.min(2)<30),iterations=2)); sz=nd.sum(a,lab,range(1,n+1)); a&=~nd.binary_dilation(np.isin(lab,[i+1 for i,z in enumerate(sz) if z>350]),iterations=3)
    elif key.startswith('uk_gurkha'): a=np.ones(a.shape,bool)
    elif a.mean()>.97 or key in('uk_ranger','de_aufkl8'): a=flood(im,{'fr_rmt':38,'fr_92ri':60,'fr_12rc':70}.get(key,14),(255,255,255) if key=='de_aufkl8' else None)
    if key=='fr_12rc':
        a=nd.binary_opening(a,iterations=4); lab,n=nd.label(a); a=lab==1+np.argmax(nd.sum(a,lab,range(1,n+1))); a=nd.binary_fill_holes(nd.binary_closing(a,iterations=8))
    ys,xs=np.where(a); b=(xs.min(),ys.min(),xs.max()+1,ys.max()+1); c=np.asarray(im.convert('RGB')).copy(); im=Image.merge('RGBA',(*Image.fromarray(c).split(),Image.fromarray((a*255).astype('uint8')))).crop(b)
    s=min(340/im.height,430/im.width); return im.resize((round(im.width*s),round(im.height*s)),Image.Resampling.LANCZOS)
def tab(text,fg,bg,size):
    f=ImageFont.truetype(FONT,size); w=f.getlength(text); im=Image.new('RGBA',(int(w)+44,size+22),(0,0,0,0)); d=ImageDraw.Draw(im); d.rounded_rectangle((0,0,im.width-1,im.height-1),9,fill=bg); d.text((im.width/2,im.height/2),text,font=f,fill=fg,anchor='mm'); return im
def sew(C,M,im,x,y,border,photo=False):
    L=Image.new('RGBA',(W,H)); L.paste(im,(x,y),im); L=np.asarray(L).astype(float); a=L[...,3]/255; core=a>.5; pad=0 if photo else 7
    g=nd.binary_closing(np.pad(core,30),iterations=12)[30:-30,30:-30] if not photo else core; dist=nd.distance_transform_edt(~g); full=a.copy() if photo else np.clip(pad+.5-dist,0,1)
    sh=nd.shift(nd.gaussian_filter((full>0).astype(float),9),(9,8)); C*=(1-.72*sh)[...,None]
    Y,X=np.mgrid[:H,:W]; st=.80+.28*(((X+Y)%7)<4); B=rgb(border)[None,None]*st[...,None]; C[:]=C*(1-full[...,None])+B*full[...,None]
    th=1 if photo else (.93+.10*(((X*2+Y)%5)<3)); lum=nd.gaussian_filter(L[...,:3].mean(2)*a,1.2); em=0 if photo else np.clip((lum-nd.shift(lum,(2,2)))*.35,-26,26); P=np.clip(L[...,:3]*(th[...,None] if not photo else 1)*.95+(em[...,None] if not photo else 0),0,255)
    C[:]=C*(1-a[...,None])+P*a[...,None]; M[:]=np.maximum(M,full)
EDGE={'DE':'#23261c','FR':'#20242e','UK':'#2b2a22','IT':'#2a2a20'}; TAB={'DE':('#e8dfb8','#2f3a22'),'FR':('#f0e6c0','#1f2a4a'),'UK':('#e9dcb0','#4a1518'),'IT':('#f2e3a6','#4d1030')}
for n,(k,t,c) in CARDS.items():
    C=camo(c,zlib.crc32(n.encode())); M=np.zeros((H,W)); p=patch(k); tb=tab(t,*TAB[c],34); dv=tab('DEV','#1a1200','#f0a818',26); tot=tb.height+26+p.height+24+dv.height; y=(H-tot)//2
    ph=k in('fr_rmt','fr_92ri','fr_12rc'); sew(C,M,tb,(W-tb.width)//2,y,TAB[c][0]); y+=tb.height+26; sew(C,M,p,(W-p.width)//2,y,EDGE[c],ph); y+=p.height+24; sew(C,M,dv,(W-dv.width)//2,y,'#8a5c00')
    s=f'{OUT}/FA_FOC_EU_{n.replace(" ","_").replace("-","_")}-Portrait'; Image.fromarray(np.clip(C,0,255).astype('uint8')).save(s+'.jpg',quality=91,subsampling=0); Image.fromarray((M[:548]*255).astype('uint8')).save(s+'.mask.png',optimize=True)
print(len(CARDS),'cards')
