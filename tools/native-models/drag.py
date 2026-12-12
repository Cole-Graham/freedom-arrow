"""Drag with the left button on Vengeance, reusing vdesk's VirtualInput (BA Codex 9 Dec 2026: Army builder adds cards by drag-and-drop).
usage: python3 drag.py X1 Y1 X2 Y2 [X1 Y1 X2 Y2 ...]   (desktop logical coordinates; the target window must already be active)"""
import sys,time
sys.path.insert(0,'/home/sam/LINUXAI/scripts/vengeance');import vdesk as v
a=list(map(int,sys.argv[1:]))
with v.VirtualInput('ba-codex-drag') as h:
    for i in range(0,len(a),4):
        x1,y1,x2,y2=a[i:i+4]
        h.move_to(x1,y1);time.sleep(0.15)
        h._emit(v.EV_KEY,v.BTN_LEFT,1);h.syn();time.sleep(0.2)
        n=12
        for k in range(1,n+1):
            h.move_to(int(x1+(x2-x1)*k/n),int(y1+(y2-y1)*k/n),tries=3,tol=6);time.sleep(0.03)
        h.move_to(x2,y2);time.sleep(0.25)
        h._emit(v.EV_KEY,v.BTN_LEFT,0);h.syn();time.sleep(0.6)
        print('dragged',x1,y1,'->',x2,y2)
