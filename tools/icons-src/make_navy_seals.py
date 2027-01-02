"""Navy SEALs unit icon from the Special Warfare insignia, the trident (Osama 1 Jan 2027 16:50: "use their irl patch as their unit icon"; 16:54: "clean that icon up a lot more, shape is ok but needs higher definition"). Picture: the US Navy's own drawing,
dvidshub.net/graphic/34890/special-warfare-seal-insignia (public domain), 1,000 pixels wide. The drawing as it is, in the white of the other squad icons: lit metal white, every dark edge of the drawing see-through. Twice the size of the others. usage: make_navy_seals.py IN.png OUT_DIR"""
import sys,cv2,numpy as np
a=cv2.imread(sys.argv[1],cv2.IMREAD_UNCHANGED).astype('f4');S=4;a=cv2.resize(a,None,fx=S,fy=S,interpolation=cv2.INTER_LANCZOS4);al=np.clip(a[...,3]/255,0,1);L=(np.clip(a[...,:3],0,255)@np.array([.10,.55,.35],'f4'))
L=cv2.bilateralFilter(L,9,18,9);w=cv2.GaussianBlur(al,(0,0),60)+1e-3;m=cv2.GaussianBlur(L*al,(0,0),60)/w                      # a broad mean: the shaded half of a wing stays light, its feather edges stay dark
t=np.clip((L-.52*m)/(.40*m+1e-3),0,1);t=t*t*(3-2*t)
g=cv2.GaussianBlur(L,(0,0),2);gx,gy=cv2.Sobel(g,cv2.CV_32F,1,0),cv2.Sobel(g,cv2.CV_32F,0,1);edge=np.hypot(gx,gy)/8;dark=L<cv2.GaussianBlur(L,(0,0),9)          # the drawing's own lines: where a light part meets the shade of the next one, on the dark side
ln=cv2.GaussianBlur((np.clip((edge-2.2)/3,0,1)*dark).astype('f4'),(0,0),2.2);inner=cv2.erode((al>.5).astype('u1'),np.ones((13,13)))
k=al*t*(1-np.clip(ln*1.7,0,1)*inner)
ys,xs=np.where(al>.5);k=k[ys.min():ys.max()+1,xs.min():xs.max()+1]
W,H=512,320;s=(W-10)/k.shape[1];q=cv2.resize(k,None,fx=s,fy=s,interpolation=cv2.INTER_AREA);o=np.zeros((H,W,4),'u1');y=(H-q.shape[0])//2;x=(W-q.shape[1])//2;o[y:y+q.shape[0],x:x+q.shape[1],3]=(np.clip(q,0,1)*255).astype('u1');o[o[...,3]>0,:3]=255
for e in('','_OUTLINE'):cv2.imwrite(f'{sys.argv[2]}/FA_PLA_INF_NAVY_SEALS{e}.png',o)
