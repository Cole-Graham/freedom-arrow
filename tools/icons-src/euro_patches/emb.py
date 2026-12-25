"""Real unit insignia -> white line emblems (alpha masks, ~400 px high)."""
import os,numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage as nd
RAW=os.environ.get('RAW','raw')
def load(k,crop=None,h=420):
    f=next(f'{RAW}/{k}.{e}' for e in('png','jpg') if os.path.exists(f'{RAW}/{k}.{e}')); im=Image.open(f).convert('RGBA')
    if crop: im=im.crop(crop)
    im=im.resize((round(im.width*h/im.height),h),Image.Resampling.LANCZOS); a=np.asarray(im).astype(int); return a[...,0],a[...,1],a[...,2],a[...,3]
def sil(al,rgb=None,white=False):
    m=al>127
    if white:
        w=(np.min(rgb,0)>235); lab,n=nd.label(w); e=set(lab[0])|set(lab[-1])|set(lab[:,0])|set(lab[:,-1]); m=~np.isin(lab,[i for i in e if i])&(al>127)
    return nd.binary_fill_holes(m)
def ring(s,out=10,gap=9): 
    s=np.pad(s,2); d=nd.distance_transform_edt(s)[2:-2,2:-2]; return (d>0)&(d<=out), d>out+gap
clean=lambda m,n=40:(lambda l:np.isin(l[0],[i+1 for i,z in enumerate(nd.sum(m,l[0],range(1,l[1]+1))) if z>=n]))(nd.label(m))
def bold(m,hole=260,speck=120,grow=1,soft=1.6):
    """Readable at card size (Osama 24 Dec 19:4x "can you make sure it's more clear"): lettering and shading holes closed, specks gone, lines a little thicker, edges smooth."""
    m=np.pad(m,8); inv=~m; lab,n=nd.label(inv); z=nd.sum(inv,lab,range(1,n+1)); m=m|np.isin(lab,[i+1 for i,v in enumerate(z) if v<hole])
    lab,n=nd.label(m); z=nd.sum(m,lab,range(1,n+1)); m=np.isin(lab,[i+1 for i,v in enumerate(z) if v>=speck])
    if grow: m=nd.binary_dilation(m,iterations=grow)
    return (nd.gaussian_filter(m.astype(float),soft)>.5)[8:-8,8:-8]
def emblem(k):
    m=_emblem(k); return nd.gaussian_filter(np.pad(m,4).astype(float),1.3)>.5
def _emblem(k):
    if k=='de_bw': r,g,b,a=load(k,(235,0,730,490)); return a>127
    if k=='uk_3div':
        r,g,b,a=load(k); red=(r>140)&(a>127); blk=(a>127)&~red; return blk&~nd.binary_dilation(red,iterations=5)
    if k=='uk_gurkha': r,g,b,a=load(k,(100,90,860,640)); return (g<45)
    if k=='uk_ranger':
        r,g,b,a=load(k,h=420); L=(r+g+b)/3.; s=nd.binary_closing(sil(a,(r,g,b),True),iterations=2); loc=nd.gaussian_filter(np.where(s,L,L[s].mean()),16); return clean(s&(nd.gaussian_filter(L,1.2)>loc-13),60)
    if k=='uk_sas': r,g,b,a=load(k); L=(r+g+b)/3.; return bold(clean((L>95)&(a>127),40),hole=420)                      # wings, dagger and a plain scroll, without the black shield
    if k=='uk_sbs':   # the dagger over the two waves; the scroll and the banner are left out (they read as an anchor at card size)
        r,g,b,a=load(k); L=(r+g+b)/3.; gold=(r>180)&(g>120)&(b<110); m=clean((L>95)&(a>127)&~gold,40); h,w=m.shape; y,x=np.mgrid[:h,:w]; xs=np.where(m[:int(h*.2)].any(0))[0]; cx=(xs.min()+xs.max())/2; m&=(y<h*.40)|(np.abs(x-cx)<w*.075); m[int(h*.72):]=False; return bold(m,hole=420,grow=2)
    if k=='uk_sfsg': r,g,b,a=load(k); green=(g>r+25)&(g>b+25); return bold(clean(nd.binary_opening(~green&(a>127),iterations=1),60),hole=2000,grow=1)   # dagger and lightning flash
    if k=='uk_pf': r,g,b,a=load(k); L=(r+g+b)/3.; body=nd.binary_closing((a>127)&(L>105),iterations=3); tri=nd.binary_fill_holes((a>127)&(L<70)); o,i=ring(tri,10,0); return bold(body|(o&~nd.binary_dilation(body,iterations=6)),hole=900,speck=400,grow=1)
    if k=='uk_para': r,g,b,a=load(k); return bold(nd.binary_closing(a>127,iterations=2),hole=900,speck=400,grow=0)   # the badge as one solid shape
    if k=='uk_srr':   # the cap badge on the beret photo: the helmet as one solid shape with its eye and mouth opening, no scroll
        r,g,b,a=load(k,(385,300,590,605)); L=(r+g+b)/3.; m=(L>70)&((r-b>24)|(L>190)); m=nd.binary_closing(m,iterations=5); m[int(m.shape[0]*.74):]=False; lab,n=nd.label(m); z=nd.sum(m,lab,range(1,n+1)); m=nd.binary_fill_holes(lab==1+int(np.argmax(z)))
        slot=nd.binary_opening((L<58),iterations=4)&nd.binary_erosion(m,iterations=10); return bold(m&~nd.binary_dilation(slot,iterations=2),hole=60,speck=600,grow=0,soft=2.2)
    r,g,b,a=load(k,{'fr_40ra':None}.get(k)); mx=np.maximum(np.maximum(r,g),b); mn=np.minimum(np.minimum(r,g),b); L=(r+g+b)/3.; sat=mx-mn
    if k=='de_122': s=sil(a); o,i=ring(s,9,8); green=(g>r+30)&(g>b+20); return o|(i&green)
    if k=='de_45': s=sil(a); o,i=ring(s,9,8); sw=(sat<40)&(L>95); return o|clean(i&((L<60)|((r>150)&(g<90))|sw),30)
    if k=='de_10pd': s=sil(a); o,i=ring(s,9,24); return o|clean(i&((L<70)),60)
    if k=='de_aufkl8': s=sil(a,(r,g,b),True); o,i=ring(s,9,14); org=(r>200)&(b<90)&(g>120); blk=nd.binary_opening(L<90,iterations=1); return o|clean(i&~org&((L>175)|blk|(b>r+30)),40)
    if k=='de_art131':
        s=sil(a); o,i=ring(s,9,14); h,w=L.shape; x=np.mgrid[:h,:w][1]; red=(r>170)&(g<90); wh=L>215; body=np.where(x<w/2,red,wh)
        P=Image.new('L',(w,h)); d=ImageDraw.Draw(P); x0,x1,y0,y1=.27*w,.72*w,.30*h,.75*h; d.rectangle((x0,y0,x1,y0+.5*(y1-y0)),fill=255); d.ellipse((x0,y0-.05*(y1-y0),x1,y1),fill=255); d.rectangle((0,0,w,y0),fill=0)
        sh=np.asarray(P)>0; q=nd.distance_transform_edt(sh)   # the small lion shield, simplified
        return o|clean(i&body&~nd.binary_dilation(sh,iterations=9),400)|((q>0)&(q<9))|(q>19)
    if k=='fr_2bb': return clean((r>150)&(g>150)&(b<175)&(sat>40),60)
    if k=='fr_rmt': 
        r,g,b,a=load(k,(230,595,662,1055)); m=Image.new('L',(432,460)); pts=[(245,43),(300,80),(350,120),(395,180),(425,248),(415,285),(402,300),(410,340),(403,390),(385,385),(340,425),(290,452),(250,472),(237,487),(222,472),(180,450),(130,415),(85,378),(72,385),(72,310),(85,285),(62,265),(58,240),(70,195),(110,140),(160,90)]
        ImageDraw.Draw(m).polygon([(x,y-35) for x,y in pts],fill=255); s=np.asarray(m.resize((r.shape[1],420)))>127; o,i=ring(s,7,0); gold=(r>150)&(r-b>45)&(g>120); return o|clean(nd.binary_opening(s&gold,iterations=1),60)
    if k=='fr_13rg': s=sil(a,(r,g,b),True); o,i=ring(s,7,6); return o|clean(i&(((sat<45)&(L>130))|((r>140)&(g>110)&(b<130)&(r-b>40))),40)
    if k=='fr_12rc': 
        blue=(b>90)&(b>r+45); s=nd.binary_fill_holes(clean(blue,3000)); s=nd.binary_dilation(s,iterations=16); o,i=ring(s,9,12); return o|clean(i&(L>165)&(sat<60),200)
    if k=='uk_ra': return clean((r>150)&(g>130)&(b<140)|((L>200)&(a>127)),25)
    if k=='it_garibaldi': s=sil(a); o,i=ring(s,12,8); return o|clean(i&(((r>170)&(g>140))|((sat<40)&(L>95))|((g>r+25)&(g>60))),40)
    box={'it_lagunari':(80,129,330,384),'it_genio21':(81,130,204,260),'it_185':(206,130,328,268)}[k]; r,g,b,a=load(k,box); L=(r+g+b)/3.
    blue=(b>140)&(r<90)&(g<90)
    if k=='it_lagunari': lion=(r>190)&(g>120)&(b<90)&(np.mgrid[:L.shape[0]][:,None]<200); m=~blue&(L>45)&~lion
    elif k=='it_185': m=(r>170)&(g>120)
    else: m=~blue&(L>48)
    m[:4]=m[-3:]=False; m[:,:4]=m[:,-4:]=False
    return clean(m,120)
if __name__=='__main__':
    ks=['de_122','de_45','de_10pd','de_aufkl8','de_art131','de_bw','fr_2bb','fr_rmt','fr_13rg','fr_12rc','uk_3div','uk_gurkha','uk_ranger','uk_ra','it_garibaldi','it_lagunari','it_genio21','it_185','uk_sas','uk_sbs','uk_sfsg','uk_pf','uk_para','uk_srr']
    S=Image.new('RGB',(6*260,4*270),(35,48,58)); D=ImageDraw.Draw(S)
    for i,k in enumerate(ks):
        m=Image.fromarray((emblem(k)*255).astype('uint8')); m.thumbnail((250,240)); S.paste((255,255,255),((i%6)*260+5,(i//6)*270+5),m); D.text(((i%6)*260+5,(i//6)*270+252),k,fill='yellow')
    S.save('v/emb.png')
