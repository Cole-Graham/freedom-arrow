"""Squad photo -> card in the game's art style. The people and their gear stay as photographed; background, light, colour and smoke are ours.
'sf' = the game's special forces look (Delta Force: near black, red smoke, red light from one side); others = one-tone dusk with dust, as the line squads."""
import cv2,numpy as np,sys
W,H=816,548; Z=2; w,h=W*Z,H*Z
def fbm(seed,sx,sy,oct=6,warp=0.):
    r=np.random.default_rng(seed); o=np.zeros((h,w),np.float32); a=1.;t=0
    for k in range(oct):
        n=r.random((int(sy*2**k)+3,int(sx*2**k)+3)).astype(np.float32); o+=a*cv2.resize(n,(w,h),interpolation=cv2.INTER_CUBIC); t+=a; a*=.53
    o/=t; 
    if warp:
        y,x=np.mgrid[0:h,0:w].astype(np.float32); u=fbm(seed+91,sx*.8,sy*.8,4)-.5; v=fbm(seed+92,sx*.8,sy*.8,4)-.5; o=cv2.remap(o,x+u*warp,y+v*warp,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
    return (o-o.min())/(o.max()-o.min())
ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
Y,X=np.mgrid[0:h,0:w].astype(np.float32); X/=w; Y/=h
def paint(a):   # brushed look: flat areas smooth, edges kept, some fine detail back
    u=(np.clip(a,0,1)*255).astype(np.uint8); p=cv2.edgePreservingFilter(u,flags=1,sigma_s=14,sigma_r=.28); d=a-cv2.GaussianBlur(a,(0,0),2.2); return np.clip(p/255.*.6+a*.4+d*.35,0,1)
def run(i,src,mask,kind,seed,side=-1,tone=None,box=None,bgk=1.,fg=1.,expo=1.,bgb=6.,cut=(.35,.75),feet=None):
    im=cv2.imread(src)[...,::-1].astype(np.float32)/255; m=cv2.imread(mask,0).astype(np.float32)/255
    im=cv2.resize(im,(w,h),interpolation=cv2.INTER_CUBIC if im.shape[1]<w else cv2.INTER_AREA); m=cv2.GaussianBlur(cv2.resize(m,(w,h),interpolation=cv2.INTER_CUBIC),(0,0),1.6); m=ss(*cut,m)[...,None]
    L=im@np.array([.3,.59,.11],np.float32); lab=cv2.createCLAHE(1.6,(6,4)).apply((np.clip(L,0,1)*255).astype(np.uint8)).astype(np.float32)/255; g=np.clip(im*(.55+.45*lab/np.maximum(L,.03))[...,None],0,1); g=paint(g).astype(np.float32); gl=g@np.array([.3,.59,.11],np.float32)
    # light from one side: slope of the figure's rounded shape plus the slope of its own shading
    dist=cv2.distanceTransform((m[...,0]>.5).astype(np.uint8),cv2.DIST_L2,5); hgt=np.sqrt(np.clip(cv2.GaussianBlur(np.minimum(dist,70),(0,0),7),0,None))*9+cv2.GaussianBlur(gl,(0,0),6)*9; hgt=hgt.astype(np.float32)
    gx=cv2.Sobel(hgt,cv2.CV_32F,1,0,ksize=5)/60; gy=cv2.Sobel(hgt,cv2.CV_32F,0,1,ksize=5)/60; n=1/np.sqrt(gx*gx+gy*gy+1); nx,ny=-gx*n,-gy*n
    rim=np.clip(nx*side*.88+ny*.35,0,1)**1.1; edge=ss(26,2,dist)*np.clip(nx*side+.15,0,1)
    if kind=='sf':
        s1,s2=fbm(seed,3,2.4,6,170),fbm(seed+5,5,4,6,120); base=np.stack([.085+.05*s1,.062+.035*s1,.078+.045*s1],-1); old=cv2.GaussianBlur(gl,(0,0),bgb); base=base*.8+old[...,None]*np.array([.21,.155,.185])*bgk
        lx=X if side<0 else 1-X; glow=np.exp(-((lx-.02)/.42)**2-((Y-.86)/.46)**2)+.42*np.exp(-((lx-.95)/.28)**2-((Y-.95)/.30)**2); smoke=ss(.36,.78,s2)*glow*1.35+.28*glow; red=np.stack([1.0*smoke,.055*smoke**1.6,.06*smoke**1.5],-1); bg=1-(1-base)*(1-np.clip(red*.82,0,1))
        body=(gl[...,None]*.72+g*.28)**1.2*np.array([.47,.41,.43])*expo; lit=(gl*(rim*1.9+.05)+edge*.42*(.18+gl))[...,None]*np.array([1.0,.085,.075])*expo; fig=1-(1-body)*(1-np.clip(lit,0,1))
        f=ss(.42,.85,fbm(seed+9,4,3,6,140))*np.exp(-((Y-1.02)/.26)**2)*(.35+.65*np.exp(-((lx-.1)/.45)**2))*fg; front=np.array([.72,.05,.05])
    else:
        sky,mid,lo,keyc=[np.array(c,np.float32) for c in tone]; s1,s2=fbm(seed,3,2.2,6,150),fbm(seed+5,5,3.6,6,120)
        old=cv2.GaussianBlur(g,(0,0),bgb*.5); ol=old@np.array([.3,.59,.11],np.float32); grad=(sky*(1-ss(.0,.62,Y))[...,None]+mid*ss(.0,.62,Y)[...,None])*(1-ss(.6,1,Y))[...,None]+lo*ss(.6,1,Y)[...,None]
        bg=(grad*(.30+1.0*ol[...,None])*.8+old*.24)*bgk; bg=bg*(1-.34*ss(.45,.8,s1)[...,None]*(1-Y[...,None]))+keyc*(ss(.5,.9,s2)*.34*np.exp(-((Y-.72)/.32)**2))[...,None]
        body=(gl[...,None]*.62+g*.38)*(.50+.50*(mid/mid.max()))*.80*expo; lit=(gl*(rim*.62+.02)+edge*.24*(.2+gl))[...,None]*keyc; fig=1-(1-np.clip(body,0,1)**1.18)*(1-np.clip(lit,0,1))
        f=ss(.45,.9,fbm(seed+9,4,3,6,140))*np.exp(-((Y-1.02)/.24)**2)*fg*.85; front=keyc*.8
    # figures farther back sink into the haze
    near=ss(.50,1.0,Y)[...,None]*.55*(kind!='sf'); bg=bg*(1-near)+np.clip(g*.62*(.45+.55*np.array(tone[1] if tone else (1,1,1))/max(tone[1] if tone else (1,)))*1.05,0,1)*near
    if feet: m=m*(1-ss(feet[0],feet[1],Y+.05*(fbm(seed+13,14,5,4,40)-.5)))[...,None]
    out=bg*(1-m)+fig*m; out=out*(1-f[...,None])+front*f[...,None]
    r=np.random.default_rng(seed+3); sp=np.zeros((h,w),np.float32)
    for _ in range(70 if kind=='sf' else 55):
        x,y=int(r.random()*w),int((r.random()**.6)*h); rr=r.choice([1,1,2,2,3]); cv2.line(sp,(x,y),(x+int(r.normal(0,5)),y-int(abs(r.normal(0,8)))),float(r.uniform(.25,1)),int(rr),cv2.LINE_AA)
    sp=np.clip(sp+cv2.GaussianBlur(sp,(0,0),5)*1.6,0,1)[...,None]*(np.array([1,.28,.16]) if kind=='sf' else np.array([1,.72,.40]))*(.55 if kind=='sf' else .38); out=1-(1-np.clip(out,0,1))*(1-sp)
    v=1-.62*ss(.30,.86,np.sqrt(((X-.5)*1.05)**2+((Y-.47)*1.15)**2)); out=out*v[...,None]; out=out+(np.random.default_rng(seed).normal(0,.011,(h,w,1))).astype(np.float32)
    o=cv2.resize((np.clip(out,0,1)*255).astype(np.float32),(W,H),interpolation=cv2.INTER_AREA); o=np.clip(o+.45*(o-cv2.GaussianBlur(o,(0,0),1.1)),0,255).astype(np.uint8); cv2.imwrite(f'b3/out/FA_FOC_{i}-Portrait.jpg',o[...,::-1],[cv2.IMWRITE_JPEG_QUALITY,93])
S=lambda i:(f'b2/src/FA_FOC_{i}-Portrait.png',f'b2/masks/FA_FOC_{i}-Portrait.mask.png')
if __name__=='__main__':
    run(7151,*S(7151),'sf',11,side=-1,expo=1.25,bgk=.9); run(7150,*S(7150),'sf',23,side=-1,expo=1.9,bgk=1.55,bgb=2.,fg=.8,cut=(.62,.95),feet=(.76,.86))
    run(7154,*S(7154),'line',31,side=-1,tone=((.46,.42,.38),(.66,.52,.38),(.36,.27,.19),(1.0,.68,.38)))
    run(7153,*S(7153),'line',47,side=1,tone=((.70,.57,.42),(.80,.62,.41),(.46,.33,.21),(1.0,.76,.46)))
    run(7156,*S(7156),'line',59,side=1,tone=((.44,.50,.55),(.50,.53,.52),(.27,.29,.26),(.90,.78,.60)),expo=.95)
    o=np.full((548*2+10,816*3+20,3),20,np.uint8)
    for k,i in enumerate((7151,7150,7154,7153,7156)): o[(k//3)*558:(k//3)*558+548,(k%3)*826:(k%3)*826+816]=cv2.imread(f'b3/out/FA_FOC_{i}-Portrait.jpg')
    cv2.imwrite('b3/look.png',cv2.resize(o,None,fx=.72,fy=.72,interpolation=cv2.INTER_AREA))
