"""Navy SEALs unit icon from the Special Warfare insignia, the trident (Osama 1 Jan 2027 16:50: "use their irl patch as their unit icon"). Picture: commons.wikimedia.org/wiki/File:United_States_Navy_Special_Warfare_insignia.png, public domain.
The picture as it is, in the white of the other squad icons: lit metal white, the recesses nearly see-through. usage: make_navy_seals.py IN.png OUT_DIR"""
import sys,cv2,numpy as np
a=cv2.imread(sys.argv[1],cv2.IMREAD_UNCHANGED).astype('f4');S=4;a=cv2.resize(a,None,fx=S,fy=S,interpolation=cv2.INTER_CUBIC);al=np.clip(a[...,3]/255,0,1);L=cv2.cvtColor(np.clip(a[...,:3],0,255).astype('u1'),cv2.COLOR_BGR2GRAY).astype('f4')
L=cv2.bilateralFilter(L,15,40,12);w=cv2.GaussianBlur(al,(0,0),28)+1e-3;m=cv2.GaussianBlur(L*al,(0,0),28)/w          # lit or not against its surroundings, not in all
k=np.clip((L-m*.62)/(m*.42+1e-3),0,1)**1.15;k=cv2.GaussianBlur(k,(0,0),1.2)
rim=np.clip(1-cv2.distanceTransform((al>.5).astype('u1'),cv2.DIST_L2,5)/26,0,1);k=np.maximum(k,rim*.85);k=al*(.16+.84*k)          # the rim of the casting is dark: kept light, so that the shape is whole
W,H=256,160;s=(W-6)/k.shape[1];q=cv2.resize(k,None,fx=s,fy=s,interpolation=cv2.INTER_AREA);o=np.zeros((H,W,4),'u1');y=(H-q.shape[0])//2;o[...,:3]=255;o[y:y+q.shape[0],3:3+q.shape[1],3]=(np.clip(q*1.08,0,1)*255).astype('u1');o[o[...,3]==0,:3]=0
for x in('','_OUTLINE'):cv2.imwrite(f'{sys.argv[2]}/FA_PLA_INF_NAVY_SEALS{x}.png',o)
