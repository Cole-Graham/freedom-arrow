"""Eurocorp infantry patch icons in the game's own style (Osama 24 Dec 2026 03:58: "there's no room for the names on the top of the patches and the patches are a monotone icon").
White on transparent, 400x210 like the vanilla unitlabels sprites, emblem and weapon silhouettes only. Layouts from vanilla: E emblem (US_MARINES), X crossed weapons + emblem (US_MECH_RIFLEMEN),
W weapon + emblem (US_MECH_MMG), G emblem + small symbol (FA_PLA_INF_LINE_MARINE_RECON). Emblems: real insignia (emb.py). Weapons: the game's own label / weapon icons.
usage: icons.py WEAPONDIR LABELDIR OUT"""
import sys,os,numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage as nd
from emb import emblem
WD,VD,OUT=sys.argv[1:4]; os.makedirs(OUT,exist_ok=True); W,H,K=400,210,3
def solid(path,mirror):
    a=np.asarray(Image.open(path).convert('RGBA').getchannel('A')); m=np.pad(a>28,3); im=a.astype(float)
    full=a>200
    if full.mean()<.6*m.mean(): out=nd.binary_fill_holes(m); lines=np.pad(a>200,3); out=out&~(nd.binary_erosion(out,iterations=3)&lines)   # outline drawing: fill it, keep inner lines
    else: out=np.pad(full,3)
    lab,n=nd.label(out); z=nd.sum(out,lab,range(1,n+1)); out=np.isin(lab,[i+1 for i,v in enumerate(z) if v>12]); ys,xs=np.where(out); im=Image.fromarray((out[ys.min():ys.max()+1,xs.min():xs.max()+1]*255).astype('uint8')); return im.transpose(Image.Transpose.FLIP_LEFT_RIGHT) if mirror else im
wi=lambda n:solid(f'{WD}/{n}.png',True); lb=lambda n:solid(f'{VD}/{n}-Label.png',False)
WEAP={'g36':lambda:wi('INF_G36'),'g3':lambda:wi('INF_G3'),'mg3':lambda:lb('BLT_RESERVISTS'),'hk416':lambda:plain(wi('INF_HK416_D10RS')),'m27':lambda:wi('INF_M27'),'shotgun':lambda:wi('INF_M1014'),'m107':lambda:wi('INF_M107'),'axmc':lambda:lb('BLT_SNIPER'),
'at4':lambda:wi('INF_AT4'),'asm':lambda:wi('INF_M141'),'nlaw':lambda:wi('INF_SRAW'),'carl':lambda:wi('INF_Carl_M3'),'folgore':lambda:ours('FOLGORE'),'spike':lambda:lb('BLT_SPIKE'),'stinger':lambda:lb('US_STINGER_F'),'javelin':lambda:lb('US_JAVELIN'),'akeron':lambda:wi('JAVELIN'),
'mk19':lambda:lb('US_MK19'),'mortar':lambda:wi('MORTAR_80'),'rbs':lambda:wi('RBS70'),'mag':lambda:wi('INF_FN_MAG'),'cqbr':lambda:wi('INF_CQBR'),'m4':lambda:part('US_RANGERS',.5,1)}
def ours(name):   # a weapon picture of our own (weapon_grid/euro_icons.py) at four times its size, solid, muzzle right
    import importlib,contextlib; p=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../weapon_grid'); sys.path.insert(0,p); f,_=importlib.import_module('euro_icons').ICONS[f'FA_PLA_WP_EU_{name}']().render(4.)
    a=f[...,3]>127; ys,xs=np.where(a); return Image.fromarray((a[ys.min():ys.max()+1,xs.min():xs.max()+1]*255).astype('uint8'))
def part(label,y0,y1):   # the weapon drawn in one of the game's own unit labels: every shape whose middle lies between y0 and y1 of the label's height
    a=np.asarray(Image.open(f'{VD}/{label}-Label.png').getchannel('A'))>150; lab,k=nd.label(a); h=a.shape[0]; cs=nd.center_of_mass(a,lab,range(1,k+1)); m=np.isin(lab,[i+1 for i,c in enumerate(cs) if y0*h<=c[0]<=y1*h])
    ys,xs=np.where(m); return Image.fromarray((m[ys.min():ys.max()+1,xs.min():xs.max()+1]*255).astype('uint8'))
def plain(im):   # fill the drawing's small inner holes
    m=np.pad(np.asarray(im)>127,6); f=nd.binary_closing(m,iterations=3); h=nd.binary_fill_holes(f)&~f; lab,n=nd.label(h); z=nd.sum(h,lab,range(1,n+1)); big=np.isin(lab,[i+1 for i,v in enumerate(z) if v>900]); return Image.fromarray(((nd.binary_fill_holes(f)&~big)[6:-6,6:-6]*255).astype('uint8'))
def glyph(n):
    if n in('binos','cross'):
        im=Image.open(f'{VD}/{"US_CAVALRY_SCOUTS" if n=="binos" else "US_ARMY_SNIPERS"}-Label.png').getchannel('A'); a=np.asarray(im)>150; lab,k=nd.label(nd.binary_closing(a,iterations=1)); h,w=a.shape
        if n=='binos': ids=set(lab[int(h*.62):,int(w*.5):].ravel())-{0}
        else: ids=set(lab[:int(h*.45),int(w*.38):int(w*.62)].ravel())-{0}
        m=np.isin(lab,list(ids))&a; ys,xs=np.where(m); return Image.fromarray((m[ys.min():ys.max()+1,xs.min():xs.max()+1]*255).astype('uint8'))
    S=600; im=Image.new('L',(S,S)); d=ImageDraw.Draw(im); c=S/2
    if n=='gear':
        for t in range(8): 
            q=np.pi*t/4; p=[(c+R*np.cos(q+o),c+R*np.sin(q+o)) for R,o in((200,-.22),(285,-.15),(285,.15),(200,.22))]; d.polygon(p,fill=255)
        d.ellipse((c-215,c-215,c+215,c+215),fill=255); d.ellipse((c-95,c-95,c+95,c+95),fill=0)
    if n=='drone':   # hand-launched ALADIN: wing, body, tail, propeller
        d.rounded_rectangle((10,230,590,300),35,fill=255); d.rounded_rectangle((268,120,332,520),30,fill=255); d.rounded_rectangle((200,470,400,520),22,fill=255); d.rounded_rectangle((215,92,385,112),10,fill=255)
    return im.crop(im.getbbox())
def fit(im,w,h,rot=0,smooth=0):
    if rot: im=im.convert('L').rotate(rot,Image.Resampling.BICUBIC,expand=True); im=im.crop(im.getbbox())
    s=min(w*K/im.width,h*K/im.height); im=im.resize((max(1,round(im.width*s)),max(1,round(im.height*s))),Image.Resampling.BICUBIC)
    if not smooth: return im
    a=nd.gaussian_filter(np.pad(np.asarray(im)/255.,8),smooth); return Image.fromarray((np.clip((a-.5)*3+.5,0,1)*255).astype('uint8'))   # soft edges instead of pixel steps
class C:
    def __init__(s): s.m=np.zeros((H*K,W*K),float)
    def put(s,im,cx,cy,gap=5):
        L=Image.new('L',(W*K,H*K)); L.paste(im,(round(cx*K-im.width/2),round(cy*K-im.height/2))); a=np.asarray(L)/255.
        if gap: body=nd.binary_fill_holes(a>.5); near=nd.distance_transform_edt(~body)<=gap*K; s.m[near]=0
        s.m=np.maximum(s.m,a)
E_=lambda k:Image.fromarray((emblem(k)*255).astype('uint8'))
def draw(kind,emb,x=None):
    c=C(); e=E_(emb)
    if kind=='E': c.put(fit(e,330,196),200,105,0)
    if kind=='X':
        g=WEAP[x](); a=fit(g,232,178,34,2.2); hw=a.width/2/K; c.put(a,6+hw,100,0); c.put(a.transpose(Image.Transpose.FLIP_LEFT_RIGHT),394-hw,100,0); c.put(fit(e,116,106),200,152,6)
    if kind=='W':
        g=WEAP[x](); r=0 if x in('spike','mk19','mortar','akeron','javelin','stinger') else 14; w=fit(g,{'spike':262,'akeron':270}.get(x,300),150,r,2.2); c.put(w,8+w.width/2/K,6+w.height/2/K,0); f=fit(e,130,122); c.put(f,394-f.width/2/K,205-f.height/2/K,6)
    if kind=='C':   # crest: the badge at full height in the middle, the squad's weapon crossed behind it (US_MECH_RIFLEMEN, US_ARMY_SNIPERS)
        g=WEAP[x](); a=fit(g,238,186,{'axmc':30}.get(x,36),{'m4':.7}.get(x,2.0)); hw=a.width/2/K; c.put(a,4+hw,108,0); c.put(a.transpose(Image.Transpose.FLIP_LEFT_RIGHT),396-hw,108,0); c.put(fit(e,170,204),200,105,7)
    if kind=='B':   # tall badge at full height on the left, the squad's weapon on the right (Osama 24 Dec 19:4x: clearer)
        f=fit(e,160,202); c.put(f,6+f.width/2/K,105,0); g=WEAP[x](); w=fit(g,392-f.width/K-20,{'javelin':128,'carl':112}.get(x,150),0 if x in('javelin','carl','spike','stinger') else 12,1.2); c.put(w,396-w.width/2/K,105,0)
    if kind=='G':
        f=fit(e,230,196); c.put(f,150,105,0); q=fit(glyph(x),128,92,0,2.0 if emb.startswith('uk_') and emb in ('uk_srr','uk_pf') else 0); c.put(q,150+f.width/2/K+q.width/2/K-(70 if emb=='it_185' else 34),200-q.height/2/K,6)
    m=nd.binary_opening(c.m>.5,iterations=1); c.m=np.where(nd.binary_dilation(m,iterations=2),c.m,0)
    a=Image.fromarray((c.m*255).astype('uint8')).resize((W,H),Image.Resampling.LANCZOS); im=Image.new('RGBA',(W,H),(255,255,255,0)); im.putalpha(a); b=a.point(lambda v:255*(v>20)).getbbox(); return im.crop((max(b[0]-2,0),max(b[1]-2,0),min(b[2]+2,W),min(b[3]+2,H)))
U={'DE Panzergrenadiere':('X','de_122','g36'),'DE MG-Gruppe':('W','de_122','mg3'),'DE sMG-Trupp':('X','de_122','mg3'),'DE Panzerpioniere':('W','de_10pd','at4'),'DE MELLS-Trupp':('W','de_45','spike'),'DE Fliegerfaust-Trupp':('W','de_45','stinger'),
'DE GMW-Trupp':('W','de_122','mk19'),'DE Heimatschutz':('W','de_bw','g3'),'DE Spaehtrupp':('G','de_aufkl8','binos'),'DE ALADIN-Trupp':('G','de_aufkl8','drone'),'DE JFST':('E','de_art131'),'DE Scharfschuetzen':('X','de_45','axmc'),
'FR Fantassins':('X','fr_2bb','hk416'),'FR Voltigeurs':('W','fr_2bb','hk416'),'FR Marsouins RMT':('E','fr_rmt'),'FR Groupe LGI':('W','fr_2bb','mortar'),'FR Sapeurs':('E','fr_13rg'),'FR Akeron MP':('W','fr_2bb','akeron'),'FR Mistral 3':('W','fr_2bb','rbs'),
'FR Patrouille':('G','fr_12rc','binos'),'FR SAED':('G','fr_rmt','binos'),'FR Tireurs':('X','fr_2bb','m107'),
'UK Armoured Infantry':('E','uk_3div'),'UK Gurkhas':('E','uk_gurkha'),'UK Rangers':('E','uk_ranger'),'UK NLAW Section':('W','uk_3div','nlaw'),'UK Assault Pioneers':('W','uk_3div','asm'),'UK Javelin':('W','uk_3div','javelin'),'UK Starstreak':('W','uk_3div','rbs'),
'UK Recce Patrol':('G','uk_3div','binos'),'UK FST':('E','uk_ra'),'UK Sniper Pair':('X','uk_3div','axmc'),
'IT Bersaglieri':('E','it_garibaldi'),'IT Bersaglieri Assalto':('X','it_garibaldi','shotgun'),'IT Guastatori':('E','it_genio21'),'IT Lagunari':('E','it_lagunari'),'IT Folgore':('W','it_garibaldi','folgore'),'IT Recupero':('G','it_garibaldi','gear'),
'UK SAS Sabre':('C','uk_sas','m4'),'UK SAS Fire Team':('B','uk_sas','rbs'),'UK SAS Snipers':('C','uk_sas','axmc'),'UK SBS':('E','uk_sbs'),'UK SRR':('G','uk_srr','binos'),'UK SFSG':('B','uk_sas','nlaw'),
'UK Pathfinders':('G','uk_pf','binos'),'UK Paras':('E','uk_para'),
'IT Stinger':('W','it_garibaldi','stinger'),'IT Esploratori':('G','it_garibaldi','binos'),'IT Acquisitori':('G','it_185','binos'),'IT Tiratori scelti':('X','it_garibaldi','axmc'),
# Netherlands / Germany marine spec (Osama 27 Dec 2026): Korps Mariniers and NLMARSOF; Seebataillon, its coastal and boarding companies, Kommando Spezialkräfte der Marine
'NL Mariniers':('B','nl_km','m4'),'NL MARSOF':('E','nl_marsof'),'NL Verkenners':('G','nl_km','binos'),'NL Scherpschutters':('C','nl_km','axmc'),'NL Spike':('B','nl_km','spike'),'NL Stinger':('B','nl_km','stinger'),
'DE Kuesteneinsatz':('B','de_kek','m4'),'DE Bordeinsatz':('B','de_bek','cqbr'),'DE Kampfschwimmer':('E','de_ksm'),'DE Marinescharfschuetzen':('C','de_seebtl','axmc'),
# Osama 29 Dec 2026 03:21: "Scots Guards sounds good lets add that one", "NLMARSOF M-Squadron are good add those". The regiment's badge; NLMARSOF's badge with the squad's shotgun
'UK Scots Guards':('E','uk_sg'),'NL M-Squadron':('B','nl_marsof','shotgun'),
# Osama 30 Dec 2026: the Italian Spike LR2 team, as the Italian Stinger team
'IT Spike':('W','it_garibaldi','spike')}
if __name__=='__main__':
    n=6; S=Image.new('RGB',(n*300,-(-len(U)//n)*180),(35,48,58)); D=ImageDraw.Draw(S)
    for i,(u,v) in enumerate(U.items()):
        im=draw(*v)
        for s in('','_OUTLINE'): im.save(f'{OUT}/FA_PLA_INF_EU_{u.replace(" ","_").replace("-","_")}{s}.png',optimize=True)
        t=im.copy(); t.thumbnail((280,150)); S.paste(t,((i%n)*300+150-t.width//2,(i//n)*180+3),t); D.text(((i%n)*300+8,(i//n)*180+160),u,fill='#8fb')
    S.save('v/icons.png'); print(len(U),'icons')
