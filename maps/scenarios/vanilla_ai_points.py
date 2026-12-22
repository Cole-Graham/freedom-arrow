"""Where the vanilla Skirmish AI's named points go on our maps -> vanilla_ai_points.json (committed; the map build only reads the json).

Lateralus 22 Dec 2026: "make sure all the mod's maps have versions for our custom AI and the vanilla AI". The vanilla AI script (Dam_Skirmish) sends its
units to named points. TEMPLATE holds where Steel Balalaika puts each of them: the median over the 22 vanilla Skirmish maps, as a share of the way from the
side's own ground spawns to the enemy's (t) and sideways (s, share of that length, + = left of the way). Each point then moves to the nearest ground that
vehicles can reach from the spawns (the game's own navigation grid), inside the play area.
usage: vanilla_ai_points.py BUILT_SCENARIOS NAVIGATION_DIR NGLIB_DIR"""
import sys,json,math,zipfile
from pathlib import Path
import numpy as np
# own side: 0 = own ground spawns, 1 = the enemy's
TEMPLATE={'L1-1':(.27,.16),'L1-2':(.27,.11),'L1-3':(.29,.17),'R1-1':(.27,-.14),'R1-2':(.28,-.14),'R1-3':(.27,-.10),
 'L2-1':(.37,.17),'L2-2':(.36,.13),'L2-3':(.38,.09),'R2-1':(.38,-.08),'R2-2':(.38,-.12),'R2-3':(.37,-.15),
 'RAID TG1':(.34,-.24),'RAID TG2':(.35,.0),'RAID TG3':(.34,.26),'Patrol TG':(.49,.0),
 'Air Gate 1':(.07,-.22),'Air Gate 2':(.07,.0),'Air Gate 3':(.07,.25),'Tag Nuke 1':(.90,.0),'Tag Nuke 2':(.90,.12),
 'Check L':(.0,.15),'Check R':(.0,-.17)}
MIDDLE={'Air Check':(.52,.0)}
def nearest(ok,g,x,z,play):
    cz,cx=np.nonzero(ok);wx=g.wx0+cx*g.cell;wz=g.wy0+cz*g.cell
    keep=(wx>play[0]+150)&(wx<play[1]-150)&(wz>play[2]+150)&(wz<play[3]-150);wx,wz,cx,cz=wx[keep],wz[keep],cx[keep],cz[keep]
    i=int(np.argmin((wx-x)**2+(wz-z)**2));return float(wx[i]),float(wz[i]),float(g.elev[cz[i],cx[i]])
def reach(land,starts):
    seen=np.zeros_like(land);st=[]
    for y,x in starts:
        if land[y,x] and not seen[y,x]:seen[y,x]=True;st.append((y,x))
    H,W=land.shape
    while st:
        y,x=st.pop()
        for dy in(-1,0,1):
            for dx in(-1,0,1):
                a,b=y+dy,x+dx
                if 0<=a<H and 0<=b<W and land[a,b] and not seen[a,b]:seen[a,b]=True;st.append((a,b))
    return seen
def main():
    built,nav,ng=map(Path,sys.argv[1:4]);sys.path.insert(0,str(ng));import nglib
    out={};far=[]
    for f in sorted(built.glob('*.json')):   # plain dumps: {name,map,play:[x0,x1,z0,z1],spawns:{A:[[x,y,z,types]],B:[..]}}
        d=json.loads(f.read_text());g=nglib.load(str(nav/(d['map']+'.ng')));water=(g.mask&512)!=0;road=(g.mask&8)!=0;land=(g.deg>0)&(~water|road)
        ground={s:[p for p in d['spawns'][s] if 1 in p[3]] for s in 'AB'}
        cen={s:(sum(p[0] for p in v)/len(v),sum(p[2] for p in v)/len(v)) for s,v in ground.items()}
        starts=[]
        for v in ground.values():
            for p in v:
                cx,cy=g.world_to_cell(p[0],p[2])
                ys,xs=np.nonzero(land[max(0,cy-8):cy+9,max(0,cx-8):cx+9])
                if len(ys):k=int(np.argmin((ys+max(0,cy-8)-cy)**2+(xs+max(0,cx-8)-cx)**2));starts.append((int(ys[k])+max(0,cy-8),int(xs[k])+max(0,cx-8)))
        ok=reach(land,starts);pts={}
        # keep off the edge of a passage: a point needs reachable ground on all sides
        core=ok.copy();core[1:-1,1:-1]&=ok[:-2,1:-1]&ok[2:,1:-1]&ok[1:-1,:-2]&ok[1:-1,2:]
        for side,(o,e) in dict(A=('A','B'),B=('B','A')).items():
            (x0,z0),(x1,z1)=cen[o],cen[e];L=math.hypot(x1-x0,z1-z0);ux,uz=(x1-x0)/L,(z1-z0)/L
            for name,(t,s) in {**TEMPLATE,**(MIDDLE if side=='B' else {})}.items():
                x,z=x0+ux*t*L-uz*s*L,z0+uz*t*L+ux*s*L
                p=nearest(core,g,x,z,d['play']);moved=math.hypot(p[0]-x,p[1]-z)
                if moved>0.12*L:far.append((d['name'],side,name,round(moved),round(L)))
                pts[f'{side} {name}']=[round(p[0],1),round(p[2],1),round(p[1],1)]
        out[d['name'].rsplit(' ',1)[0]]=dict(map=d['map'],reachable=round(float(ok.sum()/max(1,land.sum())),3),points=pts)
        print(f"{d['name']:46} L {L:5.0f} reachable {ok.sum()/land.sum():.0%} of the land")
    Path(__file__).with_name('vanilla_ai_points.json').write_text(json.dumps(out,indent=1)+'\n');print(len(out),'maps; points moved more than 12 % of the length:',len(far))
    for x in far:print('  ',x)
if __name__=='__main__':main()
