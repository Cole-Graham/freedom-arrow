"""Navy SEALs unit icon: the Special Warfare insignia, the trident (Osama 1 Jan 2027 16:50: "use their irl patch as their unit icon"; 16:54 "shape is ok but needs higher definition"; 16:57 "needs more contrast, you use graduation too much, it needs to be more distinct in the dark areas", "this icon is very small so
details need to be extra pronounced"). Traced part by part over the US Navy's own drawing, dvidshub.net/graphic/34890/special-warfare-seal-insignia (public domain); all positions are its pixels. Two tones, no shade: every part is solid white with a clear gap round it where it lies on another part, one
pixel wide on the card, where the icon is about 104 pixels wide. usage: make_navy_seals.py OUT_DIR [DRAWING.png]"""
import sys,cv2,numpy as np
S=4;W0,H0=1000,516;img=np.zeros((H0*S,W0*S),'u1');GAP,CUT=10,9
def smooth(p,n=3,closed=True):
    p=np.array(p,'f8')
    for _ in range(n):
        q=np.roll(p,-1,0) if closed else p[1:];a=p if closed else p[:-1];r=np.stack([.75*a+.25*q,.25*a+.75*q],1).reshape(-1,2);p=r if closed else np.vstack([p[:1],r,p[-1:]])
    return p
def px(p):return (np.array(p)*S*16).round().astype('i4')
def part(*shapes,gap=GAP,soft=2):
    """solid white, everything below it is cut away for GAP round it"""
    m=np.zeros_like(img)
    for s in shapes:cv2.fillPoly(m,[px(smooth(s,soft) if soft else s)],255,cv2.LINE_AA,4)
    k=int(gap*S);halo=cv2.dilate(m,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*k+1,2*k+1))) if gap else 0*m;np.minimum(img,255-halo,out=img);np.maximum(img,m,out=img)
def cut(p,w=CUT,closed=False,soft=3):cv2.polylines(img,[px(smooth(p,soft,closed))],closed,0,int(w*S),cv2.LINE_AA,4)
def hole(p,soft=2):cv2.fillPoly(img,[px(smooth(p,soft))],0,cv2.LINE_AA,4)
def disc(c,r,gap=GAP):part([(c[0]+r*np.cos(a),c[1]+r*np.sin(a)) for a in np.linspace(0,2*np.pi,40,endpoint=False)],gap=gap,soft=1)
# wings: one shape each, the arm above, the feathers cut apart below it
part([(36,97),(60,94),(150,76),(240,52),(310,36),(375,28),(440,42),(470,44),(470,80),(400,110),(345,120),(302,160),(292,152),(262,166),(236,160),(214,172),(190,160),(172,170),(150,158),(130,160),(112,146),(84,142),(50,118)])
cut([(168,112),(215,92),(290,78),(372,74)]);[cut(p,9) for p in([(104,146),(165,124),(236,104)],[(146,164),(205,138),(266,108)],[(194,170),(246,142),(298,110)],[(246,170),(290,140),(330,106)])]
part([(462,42),(560,46),(610,30),(668,20),(730,26),(850,52),(930,46),(966,42),(970,54),(945,74),(900,88),(862,96),(864,112),(810,120),(800,138),(750,142),(735,160),(716,166),(700,184),(655,182),(600,150),(520,160),(462,110)])
cut([(505,104),(570,84),(620,62),(668,50),(740,62),(820,80),(900,90)]);[cut(p,9) for p in([(540,124),(580,112),(604,90)],[(640,98),(672,86),(688,66)],[(716,98),(744,86),(756,72)],[(655,116),(740,118),(868,108)],[(664,142),(706,146),(758,140)])]
# the far leg with its feathers, the tail
part([(606,196),(672,186),(716,262),(700,300),(676,306),(640,312),(600,312),(580,280)]);cut([(652,205),(690,275)],9);cut([(624,215),(660,300)],9)
part([(520,178),(530,150),(560,126),(600,110),(626,111),(648,126),(660,160),(658,190),(610,200),(540,200)]);[cut(p,8) for p in([(566,196),(570,160),(586,138)],[(598,196),(600,160),(608,134)],[(632,194),(632,160),(622,134)])]
part([(380,206),(420,198),(462,200),(462,262),(440,286),(380,288),(348,280)]);cut([(366,276),(400,246),(414,212)],8);cut([(404,284),(434,250),(444,212)],8)
# anchor
part([(459,200),(500,200),(500,406),(508,424),(540,428),(566,418),(552,406),(538,394),(580,386),(624,366),(612,410),(584,456),(572,462),(562,440),(520,454),(498,468),(478,490),(458,468),(432,454),(396,440),(386,458),(372,440),(330,390),(322,362),(372,384),(404,404),(434,424),(452,420),(459,406)],soft=1)
cut([(394,420),(430,442),(478,450),(530,440),(572,420),(598,398)],8)
part([(404,178),(414,168),(440,168),(447,174),(508,174),(516,168),(540,168),(556,178),(556,198),(540,206),(510,208),(500,214),(458,214),(446,208),(416,206),(404,196)],soft=1);cut([(449,166),(449,212)],8);cut([(507,166),(507,212)],8)
disc((478,136),40);hole([(478+19*np.cos(a),136+19*np.sin(a)) for a in np.linspace(0,2*np.pi,30,endpoint=False)],1)
# trident
for q in((1,),(-1,)):
    y=lambda v:324+q[0]*(v-324);part([(597,y(312)),(618,y(276)),(650,y(252)),(690,y(238)),(740,y(232)),(790,y(236)),(838,y(246)),(770,y(262)),(725,y(284)),(724,y(260)),(690,y(266)),(658,y(282)),(632,y(312))],soft=1)
part([(128,338),(150,311),(728,311),(722,290),(842,324),(722,358),(728,337)],soft=0)
# the eagle: neck and head
part([(302,162),(330,128),(354,98),(366,70),(400,54),(440,42),(468,44),(488,64),(496,86),(470,98),(444,114),(434,140),(434,164),(410,172),(404,200),(386,210),(376,236),(354,274),(334,285),(312,280),(300,262),(300,226),(294,190)],soft=2)
cut([(372,62),(372,104),(352,136)],9);[cut(p,9) for p in([(402,66),(420,84),(444,74)],[(440,58),(458,76),(482,70)],[(392,100),(410,118),(430,104)],[(374,136),(392,152),(416,136)])]
hole([(328,208),(364,182),(360,206),(344,212)],1);cut([(392,212),(362,222),(338,246),(332,270)],11);cut([(376,232),(352,256)],8)          # eye, beak
# pistol
part([(372,308),(420,266),(434,284),(458,288),(560,236),(676,174),(686,194),(660,212),(652,236),(560,284),(540,300),(484,326),(470,346),(430,368),(398,372),(366,366),(384,334)],soft=1);cut([(474,300),(570,252),(668,204)],8)
part([(350,370),(400,384),(396,400),(386,440),(386,470),(372,498),(340,506),(312,496),(298,470),(304,436),(330,420),(346,396)],soft=2);cut([(346,392),(398,404)],8);[cut(p,7) for p in([(296,452),(330,462),(350,482),(384,480)],[(296,474),(324,482),(344,502)])]
disc((424,332),15,8)
# claws
for c in([(262,272),(274,276),(270,300),(282,336),(262,340),(250,322),(246,290)],[(294,264),(306,272),(300,296),(312,336),(292,342),(276,322),(272,288)],[(326,284),(336,296),(330,318),(342,340),(330,364),(308,352),(296,330),(298,300)]):part(c,gap=9)
for c in([(536,208),(554,214),(552,236),(566,256),(548,260),(530,240),(526,220)],[(566,194),(584,204),(576,222),(594,242),(574,246),(556,228),(552,208)],[(594,182),(612,192),(602,210),(620,228),(600,234),(580,214),(578,194)],[(570,250),(590,262),(608,270),(604,288),(584,290),(568,272)]):part(c,gap=8)
ys,xs=np.where(img>20);k=img[ys.min():ys.max()+1,xs.min():xs.max()+1];W,H=512,320;f=(W-8)/k.shape[1];q=cv2.resize(k,None,fx=f,fy=f,interpolation=cv2.INTER_AREA);o=np.zeros((H,W,4),'u1');y=(H-q.shape[0])//2;x=(W-q.shape[1])//2;o[y:y+q.shape[0],x:x+q.shape[1],3]=q;o[o[...,3]>0,:3]=255
for e in('','_OUTLINE'):cv2.imwrite(f'{sys.argv[1]}/FA_PLA_INF_NAVY_SEALS{e}.png',o)
if len(sys.argv)>2:
    b=cv2.imread(sys.argv[2],-1);b=b[...,:3]*(b[...,3:]/255.);i=cv2.resize(img,(W0,H0),interpolation=cv2.INTER_AREA);b[...,0]=np.maximum(b[...,0],i*.0);e=cv2.Canny(i,80,160);b[e>0]=(255,0,255);cv2.imwrite('over.png',b)
