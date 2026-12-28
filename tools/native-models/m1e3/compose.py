"""Bakes -> the M1E3's own sheets in the vanilla SEP v3's paint: colour, normal (OpenGL), mask (R metallic, G AO, A smoothness)."""
import numpy as np,sys
from PIL import Image
from scipy import ndimage as nd
D='/home/sam/linuxai/scratch/m1e3/'; B=D+'bk/'; TP,TD=np.load(D+'tile_paint.npy'),np.load(D+'tile_dust.npy')
import os; os.makedirs(D+'sheets',exist_ok=True)
ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
TRK=np.asarray(Image.open(D+'out/US_M1A2C/tex/US_Track_LP_TrackUS_BaseMap_28063.png').convert('RGB')).astype(np.float32)
def noise(p,s,seed):   # smooth value noise at object scale
    r=np.random.default_rng(seed).random((64,64,64),np.float32); q=(p/s)%64; return nd.map_coordinates(r,[q[:,0],q[:,1],q[:,2]],order=1,mode='grid-wrap')
def tri(t,p,n,ppu):   # box projection, sharp blend
    w=np.abs(n)**10; w/=w.sum(1,keepdims=True)+1e-9; o=np.zeros((len(p),3),np.float32); N=t.shape[0]
    for ax,(i,j) in enumerate(((1,2),(0,2),(0,1))):
        k=w[:,ax]>.02
        if not k.any(): continue
        u,v=(p[k,i]*ppu+ax*311)%N,(-p[k,j]*ppu+ax*157)%N
        c=np.stack([nd.map_coordinates(t[:,:,q],[v,u],order=1,mode='grid-wrap') for q in range(3)],1); o[k]+=c*w[k,ax:ax+1]
    s=np.where(w>.02,w,0).sum(1,keepdims=True); return o/np.maximum(s,1e-6)
def grow(img,ok,it=48):   # fill the gaps between the islands with the nearest colour
    d,i=nd.distance_transform_edt(~ok,return_indices=True); return img[i[0],i[1]]
for g in sys.argv[1:] or ('turret','hull','run'):
    L=lambda k:np.load(B+f'{g}_{k}.npy'); c4=L('color').astype(np.float32); ok=c4[:,:,3]>.5; n0=ok.shape[0]
    ao=L('ao').astype(np.float32)[:,:,0]; ao=np.asarray(Image.fromarray(ao).resize((n0,n0),Image.BILINEAR)); c=c4[ok][:,:3]; ao=ao[ok]; p=L('pos')[ok].astype(np.float32); n=L('gn')[ok].astype(np.float32)
    ro,me=L('rough').astype(np.float32)[ok][:,0],L('metal').astype(np.float32)[ok][:,0]
    mx,mn=c.max(1),c.min(1); sat=(mx-mn)/np.maximum(mx,1e-4); d=np.maximum(mx-mn,1e-4); r_,g_,b_=c.T
    hue=np.where(mx==g_,2+(b_-r_)/d,np.where(mx==r_,((g_-b_)/d)%6,4+(r_-g_)/d))*60; lum=c@np.array([.3,.59,.11],np.float32)
    green=ss(48,62,hue)*ss(178,165,hue)*ss(.05,.10,sat); brown=ss(8,16,hue)*ss(58,46,hue)*ss(.10,.18,sat)*ss(.62,.5,sat); yel=(hue>38)&(hue<56)&(sat>.55)&(mx>.4)
    paint=np.clip(green+brown,0,1); paint[yel]=0; dark=ss(.16,.09,lum); paint*=1-dark*ss(.16,.08,sat)
    med=np.median(lum[(green>.9)&(ao>.8)]); rel=lum/med
    shade=np.clip(rel,.30,1.0)**.55; edge=ss(.992,.88,L('edge').astype(np.float32)[ok][:,0])*np.clip(ao*1.6,0,1); edge=np.maximum(edge,ss(1.18,1.5,rel)*green*.6)
    f1,f2=noise(p,3.1,1),noise(p,.7,2); f3=noise(p,16,3)
    pt=tri(TP,p,n,5.2); dt=tri(TD,p,n,5.2)
    z=p[:,2]; low=ss(40,8,z)*.75+ss(52,30,z)*.18; dust=np.clip(low*(.45+.9*f1*f3*2)+brown*.55*(.4+f1)+np.clip(n[:,2],0,1)*.16*f3*(z<52),0,.92)
    dust*=.6+.4*ss(.25,.7,f2*.5+f1*.5+.12)
    if g=='run': dust=np.clip(dust+.25,0,.9)
    base=pt*(1-dust[:,None])+dt*dust[:,None]
    f4=noise(p,7,5); mud=ss(.50,.86,.45*f3+.3*f4+.25*f1+.42*ss(44,6,z)-.10)*ss(56,26,z)*(.35+.65*f2)*(.75 if g!='run' else .9)   # dried mud, low on the hull and on the running gear
    base=base*(1-mud[:,None])+np.array([104,93,74],np.float32)*(.82+.36*f2[:,None])*mud[:,None]
    streak=ss(.62,.8,noise(p*np.array([1,1,.12],np.float32),1.6,7))*ss(.5,.7,f3)*(np.abs(n[:,2])<.5)*.16; base=base*(1-streak[:,None])+np.array([96,92,82],np.float32)*streak[:,None]
    ch=ss(.38,.62,.55*f2+.45*f1)   # broken scratches, as on the vanilla edges
    scr=np.array([112,119,130],np.float32)*(.8+.35*f2[:,None]); w=(edge*(.22+.78*ch)*.92)[:,None]
    aoc=.50+.50*np.clip(ao,0,1)**.8
    k=shade*aoc; k=np.clip(k/np.median(k[paint>.9]),.18,1.22)[:,None]; new=base*k*(1-w)+scr*w*np.clip(k,.6,1)
    old=c*255*np.array([.86,.86,.88])   # rubber, glass, lamps, labels keep their colour
    col=new*paint[:,None]+old*(1-paint[:,None])
    met=.10*paint+me*(1-paint)*.8; met=np.maximum(met,w[:,0]*.55); smo=(.30+.10*(f2-.5)-.12*dust-.14*mud)*paint+(1-ro)*(1-paint)*.9; smo=np.maximum(smo,w[:,0]*.45)
    if g=='run':   # track: steel and rubber of the vanilla track
        tr=(np.abs(p[:,0])>31.5)&(paint<.5)
        steel=TRK[:,350:470].reshape(-1,3); print('track steel',steel.mean(0))
    im=np.zeros((n0,n0,3),np.float32); im[ok]=np.clip(col,0,255); im=grow(im,ok); Image.fromarray(im.astype(np.uint8)).save(D+f'sheets/{g}_color.png')
    mk=np.zeros((n0,n0,3),np.float32); mk[ok]=np.stack([met,np.clip(ao,0,1)**.8,smo],1)*255; mk=np.clip(grow(mk,ok),0,255).astype(np.uint8)
    Image.fromarray(np.dstack([mk[:,:,1],255-mk[:,:,2],mk[:,:,0]])).save(D+f'sheets/{g}_orm.png')   # glTF: R occlusion, G roughness, B metallic
    nr=L('nrm').astype(np.float32); nr=np.where(ok[...,None],nr,np.array([.5,.5,1],np.float32)); nr=grow(nr,ok); Image.fromarray(np.clip(nr*255,0,255).astype(np.uint8)).save(D+f'sheets/{g}_normal.png')
    print(g,n0,'paint %.2f dust %.2f edge %.3f'%(paint.mean(),(dust*paint).mean(),w.mean()),'median colour',np.median(col[paint>.9],0).round(1),flush=True)
