"""Iris, the instant photographer. The print and the knotted scarf have separate pivots."""
from math import cos, pi, sin, tau

from mens import arc_points, finish, moving_detail
from staff_dj_duo import nape, plaque
from staff_hosts import panel
from staff_operators import glowing, sling
from winter_men import disk_xz, finished_box, ring_xz


def postcard(w, inks, center, angle, face, size):
    """A tiny sunset landscape with a broad white instant-film margin."""
    paper, sky, hills, sun = inks
    x,y,z = center
    def point(u,v,layer):
        return x+size*(u*cos(angle)-v*sin(angle)), y+face*layer, z+size*(u*sin(angle)+v*cos(angle))
    parts = []
    def cut(label, outline, layer, mat):
        indices = tuple(range(len(outline)))
        parts.append(w.mesh(label,[point(u,v,layer) for u,v in outline],
                            [indices if face<0 else indices[::-1]],mat))
    frame=[(-.5,-.55),(.5,-.55),(.5,.55),(-.5,.55)]
    parts.append(w.rings('white instant print',[[point(u,v,d) for u,v in frame]
                         for d in (.005,-.005)],paper,smooth=False))
    cut('sunset sky',[(-.427,-.315),(.427,-.315),(.427,.474),(-.427,.474)],.006,sky)
    cut('amber sun',[(.19+.118*cos(tau*j/12),.267+.118*sin(tau*j/12)) for j in range(12)],.007,sun)
    cut('distant hills',[(-.427,-.315),(.427,-.315),(.427,-.045),(.224,.082),
                         (.084,-.082),(-.152,.194),(-.427,-.087)],.008,hills)
    return parts


def camera(w,p,inks,red,blue,white):
    w.socket='Body'
    for side in (-1,1):
        panel(w,'peter pan collar',[(z,min(a*side,b*side),max(a*side,b*side)) for z,a,b in
              [(.376,.145,.155),(.401,.076,.217),(.439,.021,.26),(.497,.004,.29)]],p['trim'],.024)
        sling(w,p,(.335*side,.48),(.193*side,.266))
        sling(w,p,(.335*side,.48),(.184*side,.225),True)
        w.orb('brass rivet',(.285*side,-.366,.396),(.019,.013,.019),p['metal'],8)

    # Ivory chassis, sloping film tray, glass flash and the five-colour stripe.
    finished_box(w,'instant camera',(.486,.192,.248),(0,-.438,.282),.035,p['ivory'])
    finished_box(w,'flash bezel',(.143,.048,.089),(-.142,-.526,.346),.014,p['dark'])
    finished_box(w,'flash diffuser',(.113,.018,.058),(-.142,-.552,.346),.007,white)
    for j in range(4):
        x=-.181+.026*j
        w.cord('flash ribs',[(x,-.562,.321),(x,-.562,.371)],.003,p['trim'],5)
    glass=finish('Iris / coated lens','124a5d',.49,.17)
    for j,mat in enumerate((red,inks[3],p['metal'],blue,glass)):
        finished_box(w,'spectrum',(.018,.01,.183),(.123+.019*j,-.536,.29),.002,mat)
    disk_xz(w,'shutter button',(-.154,-.53,.243),[(0,.043),(.018,.04)],red,segments=14)
    disk_xz(w,'objective',(0,-.518,.29),[(0,.108),(.052,.108),(.07,.093)],p['dark'],segments=22)
    ring_xz(w,'focus brass',(0,-.587,.29),.087,.008,p['metal'],sides=5)
    w.orb('front element',(0,-.59,.29),(.077,.021,.077),glass,16)
    w.orb('aperture',(0,-.606,.29),(.043,.01,.043),p['dark'],12)
    w.orb('lens glint',(-.028,-.617,.321),(.016,.005,.014),blue,8)
    finished_box(w,'film tray',(.506,.208,.066),(0,-.452,.161),.019,p['dark'])
    finished_box(w,'exit lip',(.285,.017,.019),(0,-.553,.143),.004,p['metal'])
    # At 103 mm extension the leading edge reaches the waistband, the trailing
    # edge stays inside the tray. The card is occluded by the opaque case at rest.
    printout=postcard(w,inks,(0,-.507,.225),0,-1,.188)
    moving_detail(printout,'Photo',(0,-.507,.128),'InstantPrint',motionAxis=(0,0,-1))

    finished_box(w,'satchel',(.504,.16,.225),(0,.424,.165),.043,p['lower'])
    for j,a in enumerate((.36,-.29,.045)):
        x=(-.128,.13,.009)[j]
        postcard(w, (inks[0],(blue,red,inks[1])[j],inks[2],inks[3]),
                 (x,.468+.019*j,.326-.017*j),a,1, .204)
    finished_box(w,'leather pouch',(.48,.042,.148),(0,.513,.145),.024,p['cloth'])
    w.cord('bag piping',[(-.231,.534,.187),(-.195,.537,.206),(.195,.537,.206),(.231,.534,.187)],
           .009,p['trim'],6)
    for side in (-1,1):
        finished_box(w,'loop',(.046,.026,.132),(side*.146,.537,.149),.007,p['lower'])
        w.orb('button stud',(side*.146,.552,.126),(.017,.007,.017),p['metal'],8)
    plaque(w,'satchel clasp',[(0,-.046),(.042,0),(0,.046),(-.042,0)],
           (0,.531,.145),.018,p['metal'],1)
    w.orb('clasp pin',(0,.552,.145),(.012,.005,.012),p['lower'],8)


def hair(w,p,red):
    w.socket='Head'
    base=finish('Iris / espresso','3d2229',.08,.38)
    copper=finish('Iris / chestnut','874238',.12,.38)
    w.lathe('rounded bob',[(.005,.524,.445),(.13,.515,.448),(.232,.446,.38),
            (.303,.309,.262),(.341,.13,.109),(.348,.028,.024)],base)
    nape(w,base,copper,True)
    for side in (-1,1):
        # Full curved locks frame the eyes and turn in at the jaw.
        for j in range(5):
            a=-.47+j*.289
            path=[(side*rx*cos(a+.08*t),ry*sin(a+.08*t),z) for t,(rx,ry,z) in enumerate(
                [(.389,.333,.125),(.485,.411,-.013),(.551,.467,-.131),
                 (.571,.48,-.296),(.58,.466,-.442),(.542,.434,-.495)])]
            w.cord('rolled bob',path,lambda t:.056+.051*sin(t*pi),base if j!=1 else copper,9)
        w.orb('gold earclip',(side*.57,-.228,-.436),(.047,.031,.052),p['metal'],10)
    for j in range(4):
        w.cord('side swept bangs',[(x,y+.028*j,z+.029*j) for x,y,z in
               ((-.398,-.245,.115),(-.292,-.379,.08),(-.152,-.441,.035),(.032,-.456,.026),
                (.229,-.404,.053),(.363,-.302,.086),(.403,-.193,.1))],
               lambda t:.017+.038*sin(pi*t),copper if j==1 else base,9)

    def twist(x,y,z,a):
        return x,y,z+.043*cos(a+.5)
    w.lathe('silk headscarf',[(.051,.533,.46),(.079,.552,.472),(.157,.523,.456),
            (.203,.486,.417)],red,twist,count=48)
    for z,rx,ry in ((.061,.544,.466),(.184,.507,.437)):
        w.cord('silk piping',arc_points(49,lambda t:twist(rx*sin(t*tau),-ry*cos(t*tau),z,t*tau)),
               .008,p['trim'],6)
    for j in range(20):
        a=tau*j/20
        w.orb('scarf dot',twist(.548*sin(a),-.474*cos(a),.123,a),(.017,.017,.017),p['ivory'],7)

    # Two folded silk loops anchored at an off-centre knot.
    knot=(-.29,-.37,.235)
    loops=[]
    for side in (-1,1):
        def fold(t):
            u=.5-.5*cos(t*tau)
            v=sin(t*tau)*(.034+.056*u)
            return (knot[0]+side*u*(.21 if side<0 else .159)-v*.34,
                    knot[1]+.016*u+.045*sin(t*tau),
                    knot[2]+(.094 if side<0 else .219)*u+v)
        loops.append(w.cord('scarf bow',arc_points(21,fold),lambda t:.025+.029*sin(pi*t),red,9))
        loops.append(w.cord('silk bow hem',[(x,y-.046,z+.018) for x,y,z in arc_points(21,fold)],.007,p['trim'],5))
    moving_detail(loops,'Plume',knot,'ScarfBow')
    w.orb('silk knot',knot,(.079,.086,.073),red,12)
    w.orb('knot pin',(-.29,-.454,.235),(.033,.013,.033),p['metal'],10)


def dress(w,name,p):
    red=glowing('Iris / cherry','eb4247',.94)
    blue=glowing('Iris / mint','5ce6d7',.94)
    white=glowing('Iris / flash','fff2c2',1.3)
    sky=finish('Iris / evening sky','e67865',.04,.68)
    sun=finish('Iris / sunset','ffb735',.06,.58)
    camera(w,p,(p['ivory'],sky,p['lower'],sun),red,blue,white)
    hair(w,p,finish('Iris / scarf','cf2841',.07,.46))
