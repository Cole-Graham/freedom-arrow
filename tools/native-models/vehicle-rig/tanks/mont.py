"""mont.py TANK : two sheets from TANK/built"""
import cv2,numpy as np,sys,os
B=os.path.dirname(os.path.abspath(__file__))+f'/{sys.argv[1]}/built/'
def im(n,t,sz=(840,560)):
    x=cv2.resize(cv2.imread(B+n+'.jpg'),sz,interpolation=cv2.INTER_AREA);cv2.putText(x,t,(12,32),0,.8,(20,20,20),5,cv2.LINE_AA);cv2.putText(x,t,(12,32),0,.8,(255,255,255),2,cv2.LINE_AA);return x
cv2.imwrite(B+'S1.jpg',np.vstack([np.hstack([im('old_rf','TODAY'),im('own_rf','OWN RIG, 0 degrees')]),np.hstack([im('turn70','OWN RIG, turret 70, gun up 15, wheels moved, points'),im('turn180','OWN RIG, turret 180')]),np.hstack([im('side','side, wheels up and down'),im('wreck','OWN WRECK (the turret flies off)')])]),[1,90])
cv2.imwrite(B+'S2.jpg',np.vstack([np.hstack([im('level1','level 1'),im('level2','level 2'),im('level3','last level')]),np.hstack([im('old_armory','ARMORY TODAY'),im('own_armory','ARMORY, OWN RIG'),im('own_armory_turned','ARMORY, turned')])]),[1,90])
