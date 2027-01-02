"""Weapon icons of vehicles and aircraft in the style of photo_cut.py: missiles, launchers and the vehicles of a variant button. Nose or muzzle to the right here; build.py turns them:
LIST = weapon list (fill and outline both left), LOADOUT = loadout button (both right).
Their photos show the weapon under a wing, on a stand or on a vehicle, so nothing can be cut out: the parts are measured on the photo and drawn at those sizes. Photos: docs/credits/weapon-icon-photos.md."""
import cv2
import numpy as np
from photo_cut import Pic, W, S
from photo_icons import CH901, HICAR, SPEAR_SHORTY   # the same launcher as the infantry's


class Gear(Pic):
    """drawn from measured points; T turns the photo's units into grid px: k = scale, (ox, oy) = place of the unit origin, deg = turned up"""
    def __init__(s, k=1., ox=0., oy=45., deg=0., h=None):
        s.scale=1.; s.mv=np.zeros(2); s.w=np.array(((0,0),(234,0)),float); s.h=h or 90; s.main=None; s.ops=[]; s.m=np.zeros((int(s.h*S),W*S),bool); s.t=(k,ox,oy,np.radians(deg))
    def P(s, p):
        k,ox,oy,a=s.t; p=np.array(p,float); x,y=p[:,0]*k,p[:,1]*k
        return np.stack([ox+x*np.cos(a)+y*np.sin(a), oy-x*np.sin(a)+y*np.cos(a)],1)
    def fill(s, v, p, warp=0, r=0): return super().fill(v, s.P(p), 0, r)
    def ln(s, *p, close=0, w=1., warp=0): return super().ln(*s.P(p), close=close, w=w, warp=0)
    def win(s, *p, warp=0): return super().win(*s.P(p), warp=0)
    def ring(s, x, y, r, w=1.): t=np.linspace(0,2*np.pi,40,endpoint=False); return s.ln(*[(x+r*np.cos(a),y+r*np.sin(a)) for a in t], close=1, w=w)
    def dot(s, x, y, r=.8):
        """r in grid px"""
        r/=s.t[0]; t=np.linspace(0,2*np.pi,24,endpoint=False); return s.win(*[(x+r*np.cos(a),y+r*np.sin(a)) for a in t])
    def both(s, *p, r=0): return s.add(*p, r=r).add(*[(x,-y) for x,y in p], r=r)   # above and below the axis
    def turned(s, *p): return s.add(*p, *[(x,-y) for x,y in reversed(p)])             # a round body: half outline from the tail to the nose, y up to the axis
    def joint(s, x, r, w=1.): return s.ln((x,-r),(x,r), w=w)
    def bar(s, a, b, c, d): return s.win((a,b),(c,b),(c,d),(a,d))


def ogive(x0, tip, r, n=30, p=1.75):
    """half outline of a nose: full radius r at x0, point at tip"""
    return [(x0+(tip-x0)*t, -r*(1-t**p)) for t in np.linspace(0,1,n)]


def AARGMER():
    # the Navy's side drawing (NAVAIR public release 2019-350), in its pixels: body 60, 892 long; bands and long strakes as on the F/A-18F test photo
    p=Gear(.2489,117-474*.2489)
    p.turned((28,-22),(104,-22),(104,-30),(735,-30),(793,-28.5),(845,-22.8),(880,-15),(905,-7),(918,-1.5),(920,0))
    p.both((104,-28),(118,-36),(145,-42),(170,-44),(640,-44),(740,-30),(740,-28)).both((36,-20),(36,-32),(48,-45),(88,-45),(124,-22),(124,-20))
    p.both((36,-20),(36,-32),(48,-45),(88,-45),(124,-22),(124,-20))
    for y in (-1,1): p.ln((104,30*y),(740,30*y)).ln((36,22*y),(122,22*y))
    return p.joint(556,29).bar(664,-28,690,28).joint(735,29).joint(845,22).dot(322,0,1.2).dot(480,0,1.2)


def PL17():
    # lengths from the stand photo (perspective taken out), length to width 18:1 from the side photo under a J-16
    L=360; R=10; p=Gear(222/L,6); X=lambda t: L*(1-t)
    p.turned((0,-8.4),(3,-9.3),(X(.82),-9.3),(X(.80),-R),*ogive(X(.17),L,R,p=1.6))
    p.both((X(.915),-8),(X(.955),-18.5),(X(.985),-18.5),(X(.975),-8))
    p.ln((X(.915),-8.6),(X(.972),-8.6)).ln((X(.915),8.6),(X(.972),8.6))
    return p.joint(X(.21),R).joint(X(.82),9.4).joint(X(.905),9).bar(X(.955),-3,X(.94),-1.4).bar(X(.955),1.4,X(.94),3)


def AIM424():
    # US Navy numbers: 162 in long, body 13.5 in, span 26.2 in; places of the joints, bands and the long low fairings from the photos of the F/A-18E test load
    L=162; R=6.75; p=Gear(222/L,6); X=lambda t: L*(1-t)
    p.turned((0,-4.6),(3,-5.2),(X(.90),-R),(X(.24),-R),*ogive(X(.215),L,R,p=1.55))
    p.both((X(.80),-6),(X(.765),-9.4),(X(.26),-9.4),(X(.215),-6)).both((X(.865),-5.5),(X(.915),-13.1),(X(.955),-13.1),(X(.985),-9),(X(.975),-4.5))
    for y in (-1,1): p.ln((X(.80),6.75*y),(X(.215),6.75*y)).ln((X(.868),6.2*y),(X(.976),5*y))
    return p.joint(X(.096),4.8).joint(X(.205),6.6).bar(X(.245),-5.4,X(.232),5.4).bar(X(.327),-5.4,X(.314),5.4).ln((X(.395),-4),(X(.40),4)).dot(X(.52),-1.6,1.1)


def HJ10():
    # Red Arrow 10A on its stand (perspective taken out): four straight blades, black collar, slanted nozzles before the tail fins
    L=165; R=7.6; p=Gear(1.,35); X=lambda t: L*(1-t)
    p.turned((0,-6.6),(1.6,-R),(X(.05),-R),(X(.028),-7),(X(.02),-6),(X(.006),-3.6),(X(0),0))
    p.both((X(.572),-6),(X(.590),-39),(X(.528),-39),(X(.505),-6)).both((X(.905),-6),(X(.915),-17),(X(.862),-17),(X(.850),-6))
    for y in (-1,1): p.ln((X(.572),7.3*y),(X(.505),7.3*y)).ln((X(.905),7.3*y),(X(.850),7.3*y))
    p.joint(X(.022),6).joint(X(.131),R).joint(X(.495),R).joint(X(.655),R).joint(X(.965),R)
    t=np.linspace(0,2*np.pi,30); return p.win(*[(X(.775)+4.*np.cos(a),2.2*np.sin(a)) for a in t]).bar(X(.18),-6.2,X(.135),-4.8)


def PL21():
    # no photo of this missile is public; this keeps the layout of the older icon: long body, inlet duct below from the middle to the tail, one wing above, four tail fins
    L=222; R=5.6; p=Gear(1.,6,43); X=lambda t: L*(1-t)
    p.turned((0,-4.6),(2,-R),(X(.12),-R),*ogive(X(.115),L,R,p=1.7)).add((2,3),(X(.505),3),(X(.505),5),(X(.535),R+4.2),(X(.80),R+4.2),(X(.83),R+3.4),(2,R+3.4))
    p.add((X(.60),-4),(X(.60),-14.5),(X(.585),-14.5),(X(.49),-4)).both((X(.985),-4),(X(1),-18.5),(X(.985),-19),(X(.875),-4)).add((X(.985),4),(X(1),22),(X(.985),22.5),(X(.875),4))
    p.ln((X(1),R),(X(.51),R)).ln((X(.985),-R),(X(.88),-R)).ln((X(.60),-R),(X(.49),-R))
    return p.joint(X(.115),R).joint(X(.30),R).joint(X(.46),R).bar(X(.36),-2,X(.33),2).ln((X(.80),R),(X(.80),R+4))


def LAUNCH10():
    # one side of the HJ-10 launcher: two boxes on their frame, from the side photo of the Chinese Ministry of Defence (launch from vehicle 6504), handles as on the photo of the launch near the lake
    p=Gear(.64,-3,-56)
    for y in (97,143):
        p.add((57,y),(300,y),(300,y+43),(57,y+43)).add((300,y+3),(318,y+7),(318,y+36),(300,y+40))
        for x in (57,106,155,204,253,292): p.add((x,y-3.4),(x+8,y-3.4),(x+8,y+46),(x,y+46))
        for x in (65,106,114,155,163,204,212,253,261,292,300): p.ln((x,y),(x,y+43),w=.8)
        for x in (75,173,271): p.ln((x,y+16),(x,y+24),(x+3,y+27),(x+15,y+27),(x+18,y+24),(x+18,y+16),w=1.1)
    p.ln((58,140.4),(299,140.4))
    p.add((80,189),(290,189),(290,197),(80,197)).add((86,194),(118,194),(112,218),(92,218),r=.5).add((222,195),(230,195),(182,222),(172,222))
    return p.add((78,214),(214,214),(222,223),(70,223)).ln((82,189),(290,189))


def QN502():
    # launcher box of the QN-506 from the front corner, as the game's TOW_x2 and STINGER_x4: face with ten small and two big tubes from the show photos (Airshow China 2018)
    p=Gear(1.,-21,0); F=lambda x,y: (178+x*.50, 12+y*.76+x*.085)                          # face in the photo's units: 78 wide, 88 high
    p.add(F(0,0),F(72,0),F(78,6),F(78,80),F(70,88),F(6,88),(66,82),(60,76),(60,24),(66,20),(182,10),(200,11),F(72,0),F(0,0))
    p.ln(F(0,0),F(0,80),F(6,88)).ln(F(0,0),F(4,0),F(72,0)).ln((60,71),F(0,78))
    el=lambda x,y,r: [F(x+r*np.cos(t),y+r*np.sin(t)) for t in np.linspace(0,2*np.pi,30,endpoint=False)]
    for x in (10,24.5,39,53.5,68):
        for y in (13,33): p.win(*el(x,y,5.4))
    for x in (21,56.5): p.ln(*el(x,63,15),close=1).win(*el(x,63,11.5))
    for x in (68,92,116,140,164): p.dot(x,28-(x-60)*.075,.7).dot(x,67+(x-60)*.02,.7)
    return p.add((96,82),(150,83),(142,89),(104,89)).ln((67,82.2),F(6,88))


def HJ16():
    # tube with its cap, middle clamp and bracket as on the turret side of the VN-17 (Airshow China 2018 photos), level view
    p=Gear(1.,24,60,deg=12); R=9.2
    p.add((0,-R),(168,-R),(168,R),(0,R)).add((166,-R-1.8),(176,-R-1.8),(181,-R+.4),(183,-4),(183,4),(181,R-.4),(176,R+1.8),(166,R+1.8)).add((-2,-R-1),(5,-R-1),(5,R+1),(-2,R+1),r=.6)
    p.add((74,-R-1.8),(84,-R-1.8),(84,R+1.8),(74,R+1.8),r=.6).add((112,-R-1.2),(118,-R-1.2),(118,R+1.2),(112,R+1.2),r=.5).add((86,4),(108,4),(110,8),(110,16),(106,19),(88,19),(86,15),r=.8)
    p.ln((5,-R),(5,R)).ln((74,-R),(74,R)).ln((84,-R),(84,R)).ln((112,-R),(112,R)).ln((118,-R),(118,R)).ln((166,-R-1),(166,R+1)).ln((177,-R),(177,R)).ln((86,R),(110,R)).bar(20,-4.4,50,-2.8).bar(126,-4.4,150,-2.8)
    q=p.t; p.t=(1.,0,0,0.)
    p.add((94,58),(104,56),(109,65),(134,65),(144,52),(145,40),(156,38),(157,52),(146,72),(92,72)).add((88,71),(150,71),(150,83),(147,86),(91,86),(88,83)).ln((88,72),(150,72))
    p.dot(94,76,.9).dot(144,76,.9).dot(94,81.6,.9).dot(144,81.6,.9); p.t=q; return p


def HJ8V():
    # two HJ-8 tubes over each other on a rail; the tube from the side photo of the HJ-8 launcher (flared ends, collar near the front)
    p=Gear()
    for y in (19,52):
        p.t=(.455,-7.5,y,0.)
        p.add((58,-22),(486,-22),(486,22),(58,22)).add((48,-20),(52,-29),(58,-33),(64,-33),(68,-26),(76,-24),(76,24),(68,26),(64,33),(58,33),(52,29),(48,20))
        p.add((446,-26),(482,-26),(488,-33),(494,-33),(499,-24),(499,24),(494,33),(488,33),(482,26),(446,26)).add((150,-25),(166,-25),(166,25),(150,25)).add((356,-25),(372,-25),(372,25),(356,25))
        for x in (66,150,166,356,372,446,484): p.ln((x,-24),(x,24))
        p.bar(454,-13,472,-7).bar(196,-11,326,-7.5)
    p.t=(1.,0,0,0.); [p.add((x,y),(x+7.3,y),(x+7.3,y+13),(x,y+13)) for x in (60.7,154.5) for y in (29,57)]
    p.add((44,66),(174,66),(176,68),(176,74),(172,78),(48,78),(44,74)).add((88,77),(130,77),(138,86),(80,86)).ln((82,77.6),(136,77.6))
    for x in (54,146,160): p.bar(x,70,x+8,73.6)
    return p.ln((44,66.6),(176,66.6))


def M1E3():
    # prototype at the Detroit show (January 2026), photo mirrored; its seven road wheels give the level line and take the perspective out: unit = distance between two wheels
    s=lambda x: 132+.029*(x-255); M=lambda *q: [(np.log(1+.029*(x-255)/132)/.029, (y-(480+.052*(x-255)))/s(x)) for x,y in q]
    k=18.; p=Gear(k,6+1.9*k,73)
    p.add(*M((5,262),(30,249),(340,245),(560,262),(1120,285),(1300,312),(1516,368),(1490,437),(1400,527),(1035,503),(830,490),(445,467),(200,452),(192,430),(150,372),(30,362),(28,300),(5,296)))
    for i in range(7): p.add(*[(i+.43*np.cos(t),.43*np.sin(t)) for t in np.linspace(0,2*np.pi,40)])
    c=(-1.,-.55); p.add(*[(c[0]+(.44 if j%2 else .37)*np.cos(t),c[1]+(.44 if j%2 else .37)*np.sin(t)) for j,t in enumerate(np.linspace(0,2*np.pi,33))])
    p.add((-1.1,-.3),(-.4,.42),(6.4,.42),(7.55,-.2),(7.7,-.15),(6.5,.53),(-.45,.53),(-1.25,-.2))
    p.add(*M((470,230),(510,140),(600,142),(620,128),(700,132),(800,150),(960,158),(1015,168),(1040,232),(975,286),(620,281),(548,273)))
    p.add(*M((765,64),(848,62),(848,72),(960,62),(975,52),(1003,54),(1003,130),(850,134),(832,136),(832,160),(775,160),(775,134),(765,128))).add(*M((820,14),(1000,30),(1000,42),(930,44),(925,64),(850,68),(815,40)))
    y=M((1060,224))[0][1]; X=lambda x: M((x,0))[0][0]
    p.add((X(1010),y-.26),(X(1075),y-.24),(X(1080),y-.19),(X(1225),y-.17),(X(1240),y-.26),(X(1350),y-.26),(X(1375),y-.18),(X(1750),y-.15),(X(1755),y-.21),(X(1868),y-.21),(X(1870),y+.17),(X(1755),y+.17),(X(1750),y+.14),(X(1375),y+.16),(X(1350),y+.24),(X(1240),y+.24),(X(1225),y+.16),(X(1080),y+.18),(X(1075),y+.24),(X(1010),y+.26))
    p.ln(*M((200,330),(445,338),(830,350),(1035,357),(1200,372),(1488,412))).ln(*M((200,330),(200,452)))
    for a,b in ((587,(345,475)),(830,(350,490)),(1035,(357,503))): p.ln(*M((a,b[0]),(a,b[1])))
    p.ln(*M((548,273),(612,146))).ln(*M((700,281),(765,160))).ln(*M((975,286),(948,160))).ln(*M((548,273),(975,286),(1040,232)),w=.8).ln(*M((765,131),(1003,131)))
    p.win(*M((982,178),(1006,180),(1006,206),(982,204))).win(*M((776,72),(795,72),(795,92),(776,92))).win(*M((803,72),(822,72),(822,92),(803,92)))
    for x in (1240,1350,1755): p.ln((X(x),y-.22),(X(x),y+.2))
    for i in range(7): p.dot(i,.03,1.1)
    return p


def ABRAMSX():
    # straight side silhouette of the unit's card label; lines from the GDLS photos (skirt with its stepped edge, turret plates, sights)
    k=.1365; p=Pic('ABRAMSX',k,6,6.); D=lambda *q: [((x-31)*2.394*k+6,(y-67)*2.394*k+6) for x,y in q]                 # q = places on the label at 741 px width
    p.ln(*D((46,243),(236,247),(252,232),(346,235),(362,219),(452,222),(468,206),(600,211)))
    p.ln(*D((136,162),(300,166),(500,160))).ln(*D((420,163),(440,192))).ln(*D((254,120),(280,120))).ln(*D((364,133),(426,133)))
    p.win(*D((330,170),(352,170),(352,180),(330,180))).ring(*D((268,98))[0],1.7).dot(*D((380,112))[0],1.2).dot(*D((411,115))[0],1.)
    for x in (300,392,520): p.ln(*D((x,208 if x>460 else 196),(x,233 if x<350 else 220 if x<460 else 208)))
    for x in (145,203,260,317,373,429,484): p.dot(*D((x,283))[0],1.2)
    return p


def BRIMSTONE():
    # 1.8 m long, 0.18 m thick; places of the fins from the close-up photo of three on their rack (perspective taken out). One missile, as the game's own plane missiles
    L=218; R=L/20; p=Gear(1.,8); X=lambda t: L*(1-t)
    p.both((X(.655),-R*.8),(X(.765),-R*1.85),(X(.955),-R*1.85),(X(.972),-R*1.3),(X(.972),-R*.8)).both((X(.275),-R*.8),(X(.295),-R*1.55),(X(.335),-R*1.55),(X(.345),-R*.8))
    p.turned((X(.99),-R*.94),(X(.97),-R),(X(.075),-R),*[(X(.05)+.05*L*np.cos(a),-R*.97*np.sin(a)) for a in np.linspace(np.pi/2,0,12)])
    for v in (-R,R): p.ln((X(.655),v),(X(.972),v)).ln((X(.275),v),(X(.345),v))
    return p.joint(X(.075),R).joint(X(.36),R).joint(X(.955),R).bar(X(.60),-1.2,X(.48),.8).dot(X(.42),0,.9)


def MARTLET():
    # the five-round launcher under the Wildcat's weapon wing (photo of ZZ518, HMS Defender's flight): two tubes above three, so two rows from the side; tubes with thick front caps, open frame with ribs, collar in front, two lugs on top
    p=Gear(1.)
    for y in (-8.5,13.5): p.add((8,y-7.6),(12,y-8.6),(27,y-8.6),(27,y+8.6),(12,y+8.6),(8,y+7.6)).add((140,y-8.),(210,y-8.),(210,y+8.),(140,y+8.)).add((203,y-9.),(206,y-10.4),(222,y-10.4),(226,y-7.6),(226,y+7.6),(222,y+10.4),(206,y+10.4),(203,y+9.))
    p.add((30,-15),(40,-20.5),(127,-20.5),(132,-19.5),(144,-19.5),(144,25),(34,25),(25,19),(25,-9)).add((56,-20),(63,-30),(111,-30),(118,-20)).add((69,-36),(77,-36),(77,-29),(69,-29)).add((97,-36),(105,-36),(105,-29),(97,-29))
    p.win((36,-14.5),(56,-14.5),(50,-1),(36,-1)).win((66,-14.5),(91,-14.5),(98,-1),(60,-1)).win((101,-14.5),(122,-14.5),(122,-1),(108,-1))
    for x in (42,72,102): p.win((x,3.2),(x+11,3.2),(x+11,6.2),(x,6.2)).win((x-4,11),(x+18,11),(x+15,20.4),(x-6,20.4))
    for y in (-8.5,13.5): p.win((132.6,y-4.2),(139,y-4.2),(139,y+4.2),(132.6,y+4.2)).ln((206,y-10),(206,y+10)).ln((16,y-8.2),(16,y+8.2))
    return p.ln((127,-20),(127,24.6)).ln((61,-20.4),(113,-20.4)).dot(73,-25,1.1).dot(101,-25,1.1)


class Nuclear(Gear):
    """a weapon with the game's orange trefoil over it, as its B61_NUKE and AGM86_NUKE; at = its middle on the grid, R = its radius in grid px"""
    at=(117,45); R=37
    def render(s, G=1., edge=.95, inner=None):
        f,o=super().render(G,edge,inner); x0,y0=s.at; X,Y=np.meshgrid((np.arange(W*S)+.5)/S-x0,(np.arange(s.h*S)+.5)/S-y0); r=np.hypot(X,Y); a=np.degrees(np.arctan2(X,-Y))
        near=np.abs((a+60)%120-60); R=s.R; dist=r*np.sin(np.radians(np.clip(near-29,-90,90)))                       # three blades: up, lower left, lower right; the gap beside a blade has one width
        blade=lambda e:(dist<e)&(near<90)&(r<R+e)&(r>R*.30-e); disc=lambda e:r<R*.19+e; w,h=int(W*G),int(s.h*G); dn=lambda m:cv2.resize(m.astype(np.float32),(w,h),interpolation=cv2.INTER_AREA)
        sign,gap=dn(blade(0)|disc(0)),dn(blade(1.5)|disc(1.7)); core=dn(blade(-1.)|disc(-1.)); O=np.array((237,122,39),np.float32)
        for im,alpha,rim in ((f,1.,None),(o,.42,(246,226,196))):
            im[...,3]*=1-gap; k=sign*alpha if rim is None else core*alpha+(sign-core).clip(0,1); c=O if rim is None else (O*(core*alpha)[...,None]+np.array(rim,np.float32)*(sign-core).clip(0,1)[...,None])/np.maximum(k,1e-6)[...,None]
            n=k+im[...,3]/255*(1-k); im[...,:3]=np.where(n[...,None]>0,(c*k[...,None]+im[...,:3]*(im[...,3]/255*(1-k))[...,None])/np.maximum(n,1e-6)[...,None],0); im[...,3]=n*255
        return f,o


def ASMPA():
    # ASMP-A of the Rafale B: 5.4 m long, 0.38 m thick; places of the intakes, joints and fins from the side drawing and the photo from the front (Wikimedia Commons), intakes on both flanks, four fins at the tail
    p=Nuclear(.352,6,45); L=622; X=lambda x:L-x      # px of the drawing, nose at 0
    p.turned((X(622),-10),(X(606),-14),(X(570),-20),(X(100),-20),*[(X(95-95*t),-20*(1-t**1.75)) for t in np.linspace(0,1,24)])
    p.both((X(536),-19),(X(556),-46),(X(571),-46),(X(571),-19))
    p.ln((X(116),-20),(X(116),20)).ln((X(236),-11),(X(298),6),(X(298),11),(X(536),11)).ln((X(236),-11),(X(536),-11)).ln((X(430),-11),(X(430),11)).ln((X(571),-11),(X(571),11)).dot(X(170),0,1.2)
    return p


def sagger(p, probe, tip=True):
    """HJ-73 in mm, tail at 0, 125 mm thick: the HJ-73D with the long nose probe after the side photo of the 9M14-2T "Super Malyutka" (Wikimedia Commons, Malyutka.JPG), the HJ-73 with the
    pointed nose after the 9M14 on its suitcase (auction photo) and on a turret rail (Wikimedia Commons, 9M14 Malyutka Kecel 1.jpg). Four fins seen from the side: two up, two down.
    tip=False: no lines on the thin probe, for the unit icon with its thick lines"""
    nose=[(638,-63),(756,-31),(770,-29),(836,-20),(842,-17),(944,-17),(944,-11),(966,-10),(974,-5),(974,0)] if probe else [(610,-63),(642,-60),(812,-21),(822,-17),(838,-17),(850,-11),(853,0)]
    body=[(0,-46),(12,-52),(56,-56),(56,-59),(420,-59),(424,-63),*nose]; p.front(*body,*[(x,-y) for x,y in reversed(body)])
    p.add((398,-70),(446,-70),(446,-60),(398,-60)).joint(56,58).joint(424,60).joint(nose[0][0]-4,60)
    if probe:
        p.joint(756,29)
        if tip: p.joint(840,17).joint(944,15)
    else: p.joint(816,18)
    p.win(*[(436+36*np.cos(t),1+11*np.sin(t)) for t in np.linspace(0,2*np.pi,24,endpoint=False)]).bar(500,-26,582,-14)
    for v in (-1,1): p.front((286,40*v),(204,140*v),(62,140*v),(132,40*v))
    return p


def HJ73(probe=False):
    # on the launch rail of a turret: long channel under the missile, stand at its rear end (rail photos of the BMP-1)
    k=.222 if probe else .235; p=Gear(k,12.5 if probe else 17,41 if probe else 40.4,deg=7)
    p.add((-34,74),(706,74),(716,82),(716,112),(706,118),(-34,118)).add((-46,66),(-18,66),(-18,126),(-46,126)).add((330,60),(372,60),(372,76),(330,76)).add((90,60),(130,60),(130,76),(90,76))
    p.ln((-18,97),(716,97)).ln((-18,72),(-18,120))
    q=p.t; p.t=(k,q[1],q[2],0.); p.add((66,96),(300,70),(262,150),(262,164),(40,164),(40,150)).add((10,160),(306,160),(306,200),(10,200),r=1).ln((10,162),(306,162)).rub((112,122),(214,112),(192,146),(112,146),warp=0).dot(40,181,.9).dot(276,181,.9); p.t=q
    return sagger(p,probe)


def HJ73D(): return HJ73(True)


def WP_HJ73D(tip=True):
    # on the ground: the carrying case is the launch stand (photo of the Super Malyutka on its case); tall picture as the other tripod weapons
    k=.179; p=Gear(k,30,30.8,deg=7,h=108)
    p.t=(k,30,30.8,0.); p.add((-26,196),(574,196),(574,402),(-26,402),r=5).add((40,184),(520,184),(520,200),(40,200)).add((20,90),(96,90),(110,190),(20,190))
    p.add((424,56),(442,54),(492,188),(474,190)).add((458,180),(520,180),(520,190),(458,190)).add((40,398),(100,398),(100,412),(40,412)).add((448,398),(508,398),(508,412),(448,412))
    p.ln((-26,280),(574,280)).ln((40,199),(520,199),w=.8)
    for x in (84,412): p.win((x,258),(x+50,258),(x+50,268),(x,268)).win((x+6,290),(x+44,290),(x+44,334),(x+6,334))
    p.ln((200,296),(200,322),(346,322),(346,296),w=1.3)
    p.t=(k,30,30.8,np.radians(7)); p.add((-20,74),(462,74),(462,106),(-20,106)).add((-36,58),(-10,58),(-10,116),(-36,116)).add((330,58),(372,58),(372,76),(330,76)).ln((-10,72),(-10,112))
    return sagger(p,True,tip)


DRAW={'AARGMER':AARGMER,'PL17':PL17,'AIM424':AIM424,'HJ10':HJ10,'PL21':PL21,'CH901':CH901,'HJ16':HJ16,'HJ8H':HJ8V,'QN502':QN502,'LOADOUT_HJ10':LAUNCH10,'ABRAMSX':ABRAMSX,'M1E3':M1E3,'BRIMSTONE':BRIMSTONE,'MARTLET':MARTLET,'ASMPA':ASMPA,'HJ73':HJ73,'HJ73D':HJ73D,'HICAR':HICAR,'ASSAULTERK':SPEAR_SHORTY}
LIST={f'FA_PLA_{n}' for n in 'AARGMER PL17 AIM424 HJ10 PL21 CH901 HJ16 HJ8H QN502 BRIMSTONE MARTLET ASMPA HJ73 HJ73D'.split()}
LOADOUT={f'FA_PLA_LOADOUT_{n}' for n in 'AARGMER PL17 AIM424 CH901 HJ16 HJ8H HJ10 ABRAMSX M1E3 BRIMSTONE MARTLET ASMPA HJ73 HJ73D HICAR ASSAULTERK'.split()}   # the last two: squad loadout buttons of the Navy SEALs, the infantry's own drawings
ICONS={n:DRAW.get(n.removeprefix('FA_PLA_')) or DRAW[n.removeprefix('FA_PLA_LOADOUT_')] for n in LIST|LOADOUT}|{'FA_PLA_WP_HJ73D':WP_HJ73D}   # the last one is an infantry weapon: build.py turns only its outline
