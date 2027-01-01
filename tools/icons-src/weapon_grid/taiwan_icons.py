"""Taiwan's weapons and the CheyTac M200 to the standard of photo_cut.py (Osama 30 Dec 2026: the Taiwanese units showed American and Russian weapons; Virgil V453, V502, V509). Photos: docs/credits/taiwan-weapon-icons.md.
Infantry: cut-outs cuts/EU_TW_<name>.png, places in euro_fit.json, details in px of the photo (f - x: the photo is turned round). Vehicles and planes: drawn with Gear."""
import cv2
import numpy as np
import photo_cut
from euro_icons import Eu, FIT
from gear_icons import Gear


def T65K2():
    p=Eu('TW_T65K2',blur=4.5); p.box(700,165,832,188).dots((610,92,11))
    for x in range(960,1370,58): p.win((x,196),(x+26,196),(x+26,206),(x,206))
    return p.ln((884,142),(884,240)).ln((744,318),(782,488)).ln((786,316),(822,484)).ln((1402,150),(1402,240))


def T91K1():
    """cut out of Osama's photo of a show gun (31 Dec 2026, 17:39: "make the T91K1 icon out of this image"), turned level by 16 degrees: with its sight, front grip with the two legs and the two folding sights, and without a magazine, as there. Cable lock left out.
    The gun is turned a little away from the camera; only the teeth of the top rail are drawn evenly, the rest is the photo's own outline"""
    p=Eu('TW_T91K1',blur=4.); w=lambda x0,y0,x1,y1:p.win((x0,y0),(x1,y0),(x1,y1),(x0,y1))
    for i in range(23): p.rub((529+i*11.6,70),(534.5+i*11.6,70),(534.5+i*11.6,82),(529+i*11.6,82))
    for x in (556,600,643,685,727,770): w(x,97,x+34,102.5)
    for x in (556,600,643): w(x,117.5,x+37,123.5)
    w(434,115,515,133); w(49,160.5,91,165); p.win((70,252),(75,254),(95,218),(90,216)); p.dots((79,182.5,5))
    return p.ln((522,84),(522,142)).ln((249,106),(249,172)).ln((280,86),(280,144)).ln((300,112),(300,160)).ln((420,58),(516,58)).ln((725,108),(725,140))


def T91CQC():
    """the drawing the T91K1 had until 31 Dec 2026 (one icon, one gun)"""
    f = 1920; p=Eu('TW_T91CQC',blur=4.5); X=lambda *q:[(f-x,y) for x,y in q]; w=lambda x0,y0,x1,y1:p.win(*X((x0,y0),(x1,y0),(x1,y1),(x0,y1)))
    for x in (440,506,566): w(x,298,x+40,310)
    for x in (470,508,546,584): w(x,338,x+18,350); w(x,376,x+18,386)
    p.dots((f-822,180,26),(f-746,172,11),(f-880,166,11),(f-325,400,14)); w(712,312,772,336)
    return p.ln(*X((640,300),(640,400))).ln(*X((770,540),(762,712))).ln(*X((815,545),(806,722))).ln(*X((1300,300),(1300,432))).ln(*X((655,150),(655,232)))


def KESTREL():
    """traced on a side view (Wikimedia Commons, 52115233127, turned level by 6.2 degrees, x1.5); only the launcher, hands and the person left out"""
    f = 1980; p=Eu('TW_KESTREL',blur=4.5); X=lambda *q:[(f-x,y) for x,y in q]; r=lambda x0,y0,x1,y1:p.win(*X((x0+8,y0),(x1-8,y0),(x1,y0+9),(x1,y1-9),(x1-8,y1),(x0+8,y1),(x0,y1-9),(x0,y0+9)))
    r(232,288,850,304); r(462,360,522,388); r(885,276,1130,290); p.dots((f-1040,184,7),(f-965,184,7),(f-677,226,9)); r(1835,208,1858,275)
    return p.ln(*X((166,222),(166,384))).ln(*X((1722,224),(1722,404))).ln(*X((910,126),(910,176)))


def T75():
    """traced on a side view (Wikimedia Commons "T75 light machine gun.jpg", CC BY-SA 4.0), gun only; the stock is hidden there and drawn after the skeleton stock on "52646148485" """
    f = 2200; p=Eu('TW_T75',blur=4.5); X=lambda *q:[(f-x,y) for x,y in q]; w=lambda x0,y0,x1,y1:p.win(*X((x0,y0),(x1,y0),(x1,y1),(x0,y1)))
    w(870,234,1045,246); w(895,264,1045,278); w(1140,128,1250,150); p.dots((f-672,190,8),(f-930,302,10),(f-648,316,9))
    for y in range(415,700,44): p.dots((f-(658-(y-415)*.09),y,9))
    return p.ln(*X((775,172),(775,250),(862,300),(872,326))).ln(*X((1070,190),(1070,326))).ln(*X((1300,176),(1590,176))).ln(*X((1592,98),(1600,262)))


def T112():
    """traced on a side view (Wikimedia Commons "XT-112.png", turned level by 5.2 degrees); without the grip pod of the show gun"""
    f = 1900; p=Eu('TW_T112',blur=4.); X=lambda *q:[(f-x,y) for x,y in q]; w=lambda x0,y0,x1,y1:p.win(*X((x0,y0),(x1,y0),(x1,y1),(x0,y1)))
    for x in (405,484,562,641,720,800): w(x+4,254,x+56,266)
    for x in (412,490,568,646,726,806): w(x+4,218,x+52,226)
    w(952,226,1000,248); p.dots((f-1686,344,9),(f-1052,118,11),(f-1250,526,1)); w(976,430,990,545)
    return p.ln(*X((916,192),(916,302))).ln(*X((1424,224),(1424,290))).ln(*X((890,84),(890,157))).ln(*X((1100,82),(1100,158)))


def KESTREL2():
    """traced on the Kestrel II on its stand (Wikimedia Commons "NCSIST Kestrel II anti armor rocket.jpg", turned level by 10.5 degrees); the near front cap brought back to the size it has from the side; no strap, no stand"""
    f = 1980; p=Eu('TW_KESTREL2',blur=4.5); X=lambda *q:[(f-x,y) for x,y in q]; w=lambda *q:p.win(*X(*q))
    w((940,348),(1036,348),(1036,374),(940,374)); w((1735,320),(1800,330),(1826,400),(1762,398)); w((1756,450),(1822,452),(1800,520),(1744,516)); p.dots((f-926,390,9),(f-1052,398,9),(f-1072,374,7))
    for x in range(856,960,22): w((x,532),(x+9,532),(x+5,574),(x-4,574))
    return p.ln(*X((446,306),(446,506))).ln(*X((850,314),(850,508))).ln(*X((1090,342),(1090,508))).ln(*X((160,300),(150,380),(168,498))).ln(*X((1614,342),(1614,512)))


# the T85 grenade launcher under the T91, in px of the same photo
T85_ = dict(gun=[[(386,298),(640,296),(640,376),(390,376)],[(636,280),(935,288),(935,380),(900,388),(640,386)],[(478,258),(1094,258),(1094,330),(1000,354),(936,378),(930,292),(545,290),(478,280)],[(432,208),(474,208),(474,284),(432,284)],[(984,350),(998,394),(1010,406),(1058,406),(1072,392),(1076,352)]], ghole=[[(1000,356),(1012,388),(1022,394),(1050,394),(1060,380),(1060,356)]])


def T91(cutname='T91',launcher=False):
    """traced on a level side view of a T91 with the T85 launcher (Wikimedia Commons "T85 Grenade Launcher set under T91 Rifle 20120211.jpg", turned level)"""
    f = 1900; p=Eu('TW_'+cutname,blur=4.); X=lambda *q:[(f-x,y) for x,y in q]; w=lambda x0,y0,x1,y1:p.win(*X((x0,y0),(x1,y0),(x1,y1),(x0,y1)))
    if launcher:
        k,ox,oy=FIT['TW_'+cutname][:3]; S=photo_cut.S; h=np.zeros((90*S,234*S),np.uint8)
        for P,v in [(q,1) for q in T85_['gun']]+[(q,0) for q in T85_['ghole']]: cv2.fillPoly(h,[np.round(np.array([((f-x)*k+ox,y*k+oy) for x,y in P])*S*16).astype(np.int32)],v,cv2.LINE_8,4)
        p.launcher(h>0)
        for x in range(676,915,34): p.ln(*X((x,300),(x,380)))
        return p.ln(*X((448,300),(448,374))).ln(*X((640,298),(640,376)))
    w(1086,204,1215,220); p.dots((f-1088,152,9),(f-1300,132,9),(f-650,175,8),(f-1276,152,7))
    for x in range(790,1000,30): w(x,214,x+12,250)
    return p.ln(*X((1052,172),(1052,262))).ln(*X((1132,340),(1112,505))).ln(*X((1168,344),(1150,512))).ln(*X((1560,198),(1560,262)))


def T85(): return T91('T85', True)


def SFAW():
    """traced on the special forces' light machine gun of 24 January 2023 (Wikimedia Commons, president's visit, 52645965824), turned level by 5.5 degrees; hand and the legs in the front grip left out, the back end of the stock after its visible edge. The silencer is drawn: the weapon is silent in our data"""
    a=np.radians(5.5); c,s=np.cos(a),np.sin(a); T=lambda q:[((x+260)*c+(y-60)*s+20,-(x+260)*s+(y-60)*c+260) for x,y in q]; f = 2200
    p=Eu('TW_SFAW',blur=4.5); X=lambda *q:[(f-x,y) for x,y in T(q)]; w=lambda *q:p.win(*X(*q))
    for x in(585,672,758): w((x,322),(x+62,330),(x+62,346),(x,338))
    for x in range(672,850,30): w((x,466),(x+13,467),(x+13,505),(x,504))
    w((975,425),(1085,435),(1083,450),(973,440)); p.dots((f-T([(1398,480)])[0][0],T([(1398,480)])[0][1],11),(f-T([(1300,285)])[0][0],T([(1300,285)])[0][1],13),(f-T([(810,170)])[0][0],T([(810,170)])[0][1],13))
    for x in(1010,1055,1090): p.ln(*X((x-20,570),(x+10,700),(x+18,825)))
    return p.ln(*X((215,306),(215,394))).ln(*X((600,90),(590,262))).ln(*X((848,165),(842,270))).ln(*X((930,335),(930,535))).ln(*X((1438,440),(1432,556))).ln(*X((548,302),(545,498))).ln(*X((548,885),(636,893))).ln(*X((1140,225),(1132,286)))


def M200():
    """from a level photo (public domain, Wikimedia Commons CheyTacIntervention.jpg); numbers in px of the enlarged photo"""
    p = Eu('M200', blur=7).add((1640,690),(1925,690),(1925,745),(1640,745)).dots(*[(x,719,15) for x in (1665,1724,1782,1840,1896)], (1250,326,22), (802,882,20), (3275,478,13), (3222,478,10))
    for x in (1262, 1326, 1390): p.win((x,650),(x+16,650),(x+16,820),(x,820))
    return p.box(1172,476,1466,522).ln((1606,452),(1606,556)).ln((1786,450),(1786,520)).ln((2346,432),(2346,520))


def WANCHIEN():
    """measured on two photos of the missile (trolley, Central News Agency; under the wing, NASIC; both on missilethreat.csis.org), perspective taken out: 3.5 m long, 0.63 m high (CSIS), flat-sided body, blunt nose with a chin, folded wing on top, scoop below the middle, tail drawn in"""
    p=Gear(1.,9,46); t=np.linspace(0,1,22)
    p.add((0,-9),(48,-18),(163,-18),*[(163+54*np.sin(k*np.pi/2)**.92,3-21*np.cos(k*np.pi/2)**.8) for k in t],*[(163+54*np.cos(k*np.pi/2)**.7,3+14*np.sin(k*np.pi/2)**.8) for k in t],(60,17),(0,9))
    p.add((52,-18),(56,-22.5),(150,-22.5),(156,-18)).add((74,16),(80,24),(106,24),(116,16)).add((2,-8),(-4,-31),(9,-31),(32,-13)).add((2,8),(-4,27),(9,27),(32,12))
    p.ln((163,-18),(163,17)).ln((52,-17.6),(156,-17.6)).ln((74,17),(116,17)).ln((48,-17.6),(48,15)).ln((3,-9.4),(33,-15.2)).ln((3,9.4),(33,13.4))
    for x in range(62,160,14): p.dot(x,-12.5,.8).dot(x,11.5,.8)
    return p.bar(96,-3.4,128,.4).dot(142,-1.5,1.6)


def _box(p,L,H,ribs,w,cap):
    """two rows of launch boxes from the side, origin at the lower back corner"""
    for r in(0,1):
        y=-H*(r+1)-1.6*r; p.add((0,y),(L,y),(L,y+H),(0,y+H)); p.add((L-1,y+cap),(L+3.4,y+cap),(L+3.4,y+H-cap),(L-1,y+H-cap)); p.ln((L,y),(L,y+H))
        for x in ribs: p.ln((x,y),(x,y+H),w=w)
    return p.ln((0,-H-.8),(L,-H-.8),w=1.6)


def TK3():
    """from the photo of the launcher at the Military Academy (Wikimedia Commons "Tien Kung III Missile Launcher Trailer Display .. 20140531.jpg", CC BY-SA 3.0): ribbed boxes, clamps at three places, inspection hatch near the foot; lengths from our model of it"""
    p=Gear(1.,30,79,deg=9); L,H=172,25; _box(p,L,H,[x for x in np.linspace(7,165,24) if min(abs(x-c) for c in(30,86,142))>5.5],.9,3.5)
    for x in(30,86,142):
        for y in(-2*H-1.6,-H-1.6-1,-1): p.add((x-4.5,y-2.6),(x+4.5,y-2.6),(x+4.5,y+3.4),(x-4.5,y+3.4),r=.6)
        p.ln((x-4.5,-2*H-1),(x-4.5,-1)).ln((x+4.5,-2*H-1),(x+4.5,-1))
    q=p.t; p.t=(1.,0,0,0.); p.add((26,80),(150,80),(150,86),(26,86)).add((112,62),(120,60),(150,81),(138,81)).ln((27,80.4),(149,80.4)); p.t=q; return p


def HF2E():
    """from the photos of the launcher on the road and at the launch (Army Recognition, January 2026): two rows of boxes with heavy frames, raised to fire; number of frames and lengths from our model of it"""
    p=Gear(1.,34,78,deg=11); L,H=152,20.5; _box(p,L,H,[],1.,1.)
    for x in np.linspace(0,L,9): 
        for r in(0,1): y=-H*(r+1)-1.6*r; p.add((x-1.8,y-1.6),(x+1.8,y-1.6),(x+1.8,y+H+1.),(x-1.8,y+H+1.))
        if 0<x<L: p.ln((x-1.8,-2*H-1.6),(x-1.8,0)).ln((x+1.8,-2*H-1.6),(x+1.8,0))
    for x in(20,137): p.dot(x-10 if x<50 else x+9,-H*1.5-1.6,1.5).dot(x-10 if x<50 else x+9,-H*.5,1.5)
    q=p.t; p.t=(1.,0,0,0.); p.add((28,79),(172,79),(172,85),(28,85)).add((118,58),(127,56),(150,80),(138,80)).add((30,70),(42,70),(46,80),(28,80)).ln((29,79.4),(171,79.4)); p.t=q; return p


ICONS = {**{f'FA_PLA_WP_TW_{n}': globals()[n] for n in 'T91 T91K1 T91CQC T112 T65K2 T75 SFAW T85 KESTREL KESTREL2'.split()}, 'FA_PLA_WP_EU_M200': M200}
LIST = {f'FA_PLA_TW_{n}': globals()[n] for n in 'WANCHIEN TK3 HF2E'.split()}   # weapon list of vehicles and planes: fill and outline both left
LOADOUT = {'FA_PLA_LOADOUT_WANCHIEN': WANCHIEN, 'FA_PLA_LOADOUT_HF2E': HF2E}   # loadout buttons: both right
