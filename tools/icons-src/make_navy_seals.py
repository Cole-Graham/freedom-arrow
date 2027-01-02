"""Navy SEALs unit icon from the Special Warfare insignia, the trident (Osama 1 Jan 2027 16:50: "use their irl patch as their unit icon"; 16:57: "needs more contrast, you use graduation too much, it needs to be more distinct in the dark areas", "this icon is very small so details need to be extra pronounced";
17:06, after a flat drawing: "go back to extreme detail but just make the details more pronounced"). Picture: the US Navy's own drawing, dvidshub.net/graphic/34890/special-warfare-seal-insignia (public domain), 1,000 pixels wide. Every line and feather of it, white or see-through with no shade between, and its dark lines
made wider. usage: make_navy_seals.py IN.png OUT_DIR [CUT LINE]"""
import sys,cv2,numpy as np
CUT=float(sys.argv[3]) if len(sys.argv)>3 else .70;LINE=float(sys.argv[4]) if len(sys.argv)>4 else 3.2          # CUT: darker than this share of its surroundings = gap; LINE: least width of a gap on the 512 picture
a=cv2.imread(sys.argv[1],cv2.IMREAD_UNCHANGED).astype('f4');S=4;a=cv2.resize(a,None,fx=S,fy=S,interpolation=cv2.INTER_LANCZOS4);al=np.clip(a[...,3]/255,0,1);L=(np.clip(a[...,:3],0,255)@np.array([.10,.55,.35],'f4'));L=cv2.bilateralFilter(L,9,18,9)
W,H=512,320;ys,xs=np.where(al>.5);s=(xs.max()-xs.min()+1)/(W-8);E=lambda d:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(int(d)|1,)*2);body=(al>.5).astype('u1')
w=cv2.GaussianBlur(al,(0,0),70)+1e-3;m=cv2.GaussianBlur(L*al,(0,0),70)/w;g=cv2.GaussianBlur(L,(0,0),2.5);shade=g<CUT*m
edge=np.hypot(cv2.Sobel(g,cv2.CV_32F,1,0),cv2.Sobel(g,cv2.CV_32F,0,1))/8;hat=cv2.morphologyEx(g,cv2.MORPH_BLACKHAT,E(41));line=((edge>2.0)&(g<cv2.GaussianBlur(g,(0,0),8)-3)|(hat>26)).astype('u1')          # where a light part meets the shade of the next one, and every thin dark line
def drop(x,least):n,lab,st,_=cv2.connectedComponentsWithStats(x.astype('u1'));return np.isin(lab,1+np.where(st[1:,4]>=least)[0]).astype('u1')
line=drop(line,s*s*14);line=cv2.dilate(line,E(s*LINE*.45));inner=cv2.erode(body,E(s*2.2));dark=drop((shade|(line>0))&(body>0),s*s*12);rim=body&(1-inner)&(g>.62*m);white=body&((1-dark)|0);white=np.maximum(white,0);white=drop(white,s*s*9)
k=cv2.GaussianBlur(white.astype('f4'),(0,0),s*.45);k=np.clip((k-.5)*3.2+.5,0,1)[ys.min():ys.max()+1,xs.min():xs.max()+1]
q=cv2.resize(k,None,fx=1/s,fy=1/s,interpolation=cv2.INTER_AREA);o=np.zeros((H,W,4),'u1');y=(H-q.shape[0])//2;x=(W-q.shape[1])//2;o[y:y+q.shape[0],x:x+q.shape[1],3]=(np.clip(q,0,1)*255).astype('u1');o[o[...,3]>0,:3]=255
for e in('','_OUTLINE'):cv2.imwrite(f'{sys.argv[2]}/FA_PLA_INF_NAVY_SEALS{e}.png',o)
