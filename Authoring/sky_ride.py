"""The open-sky Songbird Square, raised above the tunnel for the winter delivery flight."""
from math import sin, cos, tau, pi
from random import Random
from places import Shape, add, draw_parts
from snow_village import HOUSES
from owl_clockwork import F, UP, FRONT
from owlpost import DARK, RED, GOLD, PINE, LIT, turned
from stargate import NAVY, PEARL
from midnight import fir, SNOW
from winter_details import GILT, COPPER, cylinder, bead, tube, loop, egg, bow

MINT='Mint glass'
WRAPS=('Wine velvet','Post blue','Post green')


def landscape():
    s=Shape()
    rnd=Random(420)
    cylinder(s,F,(-1.3,-4.67,-2),UP,59,.82,'Night lake','Moonlit ice',64)
    # Broken banks and a distant rim of snow-capped peaks around the ice.
    for i in range(52):
        a=tau*i/52
        r=rnd.uniform(29,43)
        h=rnd.uniform(7,19)
        d=rnd.uniform(5,9)
        turned(s,F,(r*cos(a)-1.3,-4.54,r*sin(a)-2),
            [(0,d,d,0,0),(.41*h,.69*d,.64*d,.3,0),(.7*h,.36*d,.39*d,-.32,0),
             (h,0,0,rnd.uniform(-1.8,1.8),0)],8,
            lambda k,j:'Village snow' if j==2 else 'Grotto ice deep' if j==0 else 'Roof slate',a)
    for i in range(44):
        a=i*tau/44
        r=17+rnd.random()*5.4
        egg(s,F,'Village snow',(-1.3+r*cos(a),-4.53,-2+r*sin(a)),
            (rnd.uniform(3,6),rnd.uniform(.8,2.6),rnd.uniform(3,6)),n=11,h=6)
    for i in range(16):
        x=-1.3+(i-7.5)*2.12
        egg(s,F,SNOW,(x,-4.093,-14.5+.9*cos(i*7.1)),(3.67,.984+.252*sin(i),4.05),n=12)
    # Give the hanging island a continuation on all four edges.
    for k in (-1,1):
        for j in range(10):
            egg(s,F,SNOW,(-1.3+(j-4.5)*1.94,-4.149,-2.57+7.41*k),
                (1.55,.579+rnd.random()*.42,1.13),n=10,h=5)
            egg(s,F,SNOW,(-1.3+9.06*k,-4.128,-2.57+(j-4.5)*1.56),
                (1.49,.56+rnd.random()*.34,1.48),n=10,h=5)
    # The trees are instances, so the bake needs only one set of snow-covered boughs.
    trees=[]
    for i in range(74):
        a=(i+.41)*tau/74
        r=17.2+3.4*(i%2)+rnd.uniform(-1.2,1.2)
        x,z=cos(a)*r-1.3,sin(a)*r-2
        if -6<x<3 and z<-9: continue
        trees.append([round(x,3),-3.94,round(z,3),round(rnd.uniform(3.5,9.5),2)])
    for x,z in [(-11.4,-5.4),(-10.7,-8.1),(-9.2,-9.47),(-6.74,-8.94),
                (7.62,-8.91),(4.64,-9.32),(8.25,-6.42),(-4.64,-8.46),(2.35,-9.29)]:
        trees.append([x,-4.12,z,round(rnd.uniform(3.6,6.7),2)])
    pine=Shape()
    fir(pine,F,0,0,0,4)
    return dict(terrain=draw_parts(s),pine=draw_parts(pine),trees=trees)


def roof():
    s=Shape()
    # Open core. Lit bevel, dovetailed stone and white frosting.
    for layer in range(6):
        y=-1.116+.158*layer
        for k in (-1,1):
            for j in (-1,1):
                s.box('Stove brick' if (layer+j+k)%3 else 'Chestnut',F,
                    (j*.192,y,k*.332),(.374,.151,.124))
            s.box('Chestnut',F,(k*.318,y,0),(.126,.149,.532))
    s.box(NAVY,F,(0,-.365,0),(.58,.062,.57))
    for k in (-1,1):
        for y,m,d,w,h in [(-.214,GOLD,.351,.151,.11),(-.111,DARK,.359,.155,.087),
                           (-.046,'Fresh snow',.367,.189,.074)]:
            s.box(m,F,(0,y,k*d),(.927,h,w))
            s.box(m,F,(k*d,y,0),(w,h*.98,2*d-w+.013))
        tube(s,F,GILT,[(k*.28,-.904,.4),(k*.28,-.518,.4),(k*.369,-.341,.394)],.022)
        bead(s,F,LIT,(k*.373,-.333,.403),.045)
    for i in range(12):
        a=tau*i/12
        bead(s,F,'Star glass',(.241*cos(a),-.267,.241*sin(a)),.027)
    return draw_parts(s)


def seal(i):
    # Repeat the shop signs and the colour of each letter in the mail puzzle.
    s=Shape()
    cylinder(s,F,(0,0,0),FRONT,.35,.091,GOLD,WRAPS[i],28)
    loop(s,F,GILT,(0,0,.048),.345,.02,2)
    if i==0:
        egg(s,F,'Brioche',(0,0,.076),(.253,.115,.075),25,n=15)
        for j in (-1,0,1):
            egg(s,F,'Glaze',(.11*j,.046*j,.14),(.021,.067,.016),-16,n=8)
    elif i==1:
        cylinder(s,F,(0,0,.059),FRONT,.258,.023,'Cream',n=22)
        for j in range(12):
            a=j*tau/12
            bead(s,F,COPPER,(.222*sin(a),.222*cos(a),.074),.017)
        tube(s,F,NAVY,[(-.09,.081,.079),(0,0,.079),(.105,.153,.079)],.025)
        bead(s,F,RED,(0,0,.107),.026)
    else:
        s.box('Ivory',F,(0,0,.077),(.435,.286,.029))
        tube(s,F,COPPER,[(-.205,.13,.109),(0,-.028,.109),(.205,.13,.109)],.016)
        bead(s,F,RED,(0,-.031,.107),.062)
    return draw_parts(s)


def parcel(i):
    s=Shape()
    s.box(WRAPS[i],F,(0,0,0),(.434,.401,.434))
    s.box(GILT,F,(0,0,0),(.081,.407,.442))
    s.box(GOLD,F,(0,.018,0),(.442,.37,.071))
    s.box(WRAPS[i],F,(0,.154,0),(.461,.082,.461))
    for k in (-1,1):
        s.box('Soft gold',F,(0,.156,k*.23),(.088,.079,.011))
        s.box('Soft gold',F,(k*.23,.156,0),(.011,.079,.088))
    for j in range(4):
        a=j*pi/2
        tube(s,F,'Soft gold',[(r*cos(a),h,r*sin(a)) for r,h in
            [(0,.221),(.07,.305),(.147,.304),(.171,.256),(.131,.218),(.034,.229)]],.023)
    bead(s,F,PEARL,(0,.249,0),.052)
    for j in range(8):
        a=j*tau/8
        bead(s,F,'Ivory',(.164*sin(a),-.035+.13*cos(a),.217),.016)
    return draw_parts(s)


def ring(mat):
    s=Shape()
    for j in range(12):
        a=tau*j/12
        tube(s,F,mat,[(.64*cos(a+k*.081),0,.64*sin(a+k*.081)) for k in range(5)],.026,6)
        if j%3==0:
            bead(s,F,PEARL,(.641*cos(a),0,.641*sin(a)),.049)
    return draw_parts(s)


def spark():
    s=Shape()
    egg(s,F,PEARL,(0,0,0),(.031,.107,.03),n=6,h=4)
    egg(s,F,'Star glass',(0,0,0),(.081,.027,.034),n=6,h=4)
    return draw_parts(s)

def guardian():
    """Moon-white stag with a high ruff and branched, star-tipped antlers."""
    s,head=Shape(),Shape()
    fur='Porcelain cream'
    ice='Village snow'
    # Forequarters, haunches, tail and the long convex throat.
    egg(s,F,ice,(0,3.08,-.12),(1.04,1.16,2.03),n=22,h=12)
    egg(s,F,fur,(0,3.21,.98),(.99,1.26,.986),n=18,h=11)
    egg(s,F,ice,(0,3.165,-1.52),(1.11,1.23,1.01),n=18,h=10)
    egg(s,F,'Snow face',(0,3.78,-2.34),(.299,.59,.294),yaw=2)
    turned(s,F,(0,3.3,1.03),[(0,.84,.86,0,0),(.91,.884,.861,0,.184),
        (1.71,.701,.691,0,.502),(2.5,.579,.531,0,.671),(2.919,.502,.472,0,.732)],20,ice)
    for k in (-1,1):
        for j in (-1,1):
            x,z=k*.645,j*1.33
            shift=.22*k*j
            egg(s,F,fur,(x,2.55,z),(.416,.804,.453))
            tube(s,F,ice,[(x,2.49,z),(x,1.72,z+shift-.213),(x,1.43,z+shift-.217),
                          (x,.451,z+shift+.118)],.183,12)
            egg(s,F,fur,(x,1.58,z+shift-.21),(.205,.262,.245))
            egg(s,F,NAVY,(x,.273,z+shift+.198),(.235,.27,.322))
            loop(s,F,GILT,(x,.477,z+shift+.11),.198,.047,1,14)
        for i in range(5):
            egg(s,F,'Moon snow',(k*(.22+.113*i),3.54+.174*i,1.928-.057*i),
                (.202,.691,.217),-k*(11+4*i))
    for i in range(3):
        loop(s,F,GILT if i!=1 else 'Forest cloth',(0,4.636+i*.104,1.43),.768-i*.021,.063)
    cylinder(s,F,(0,4.189,2.203),FRONT,.367,.127,GOLD,NAVY,24)
    loop(s,F,MINT,(0,4.189,2.279),.292,.037,2)
    bead(s,F,PEARL,(0,4.189,2.29),.164)
    egg(head,F,fur,(0,0,0),(.769,.94,.723),n=21,h=13)
    egg(head,F,'Moon snow',(0,-.421,.579),(.519,.585,.742),n=18,h=10)
    egg(head,F,'Owl pupil',(0,-.463,1.179),(.352,.232,.234))
    for k in (-1,1):
        egg(head,F,ice,(k*.93,.422,-.102),(.612,.267,.193),k*34,n=16)
        egg(head,F,'Polar blue',(k*.991,.478,.052),(.402,.148,.051),k*34)
        x=k*.441
        egg(head,F,NAVY,(x,.078,.507),(.202,.244,.159),-k*16)
        bead(head,F,GOLD,(x,.071,.616),.16)
        bead(head,F,'Owl pupil',(x,.086,.697),.117)
        bead(head,F,PEARL,(x-.032,.144,.786),.047)
        for j in range(4):
            bead(head,F,GILT,(k*(.351+.068*j),.394+.061*j,.553-.094*j),.047)
        # Broad crown with split tines. The tips hold stars.
        def tine(path,r):
            pts=[(k*x,y,z) for x,y,z in path]
            tube(head,F,GILT,pts,r,10)
            bead(head,F,MINT,pts[-1],r*1.65)
        tine([(.414,.57,-.2),(.667,1.268,-.39),(1.348,1.678,-.58),
              (2.446,1.982,-.609),(3.327,2.61,-.382),(3.72,3.423,.026)],.149)
        for j in range(3):
            x=.817+j*.86
            y=1.38+j*.344
            tine([(x,y,-.515),(x+.076,y+.684,-.207),(x-.174,y+1.422,.128),
                  (x+.009,y+1.924,.506)],.108)
            tine([(x+.052,y+.749,-.152),(x+.471,y+1.136,.064),(x+.53,y+1.52,.151)],.069)
        tine([(2.89,2.32,-.483),(3.72,2.474,-.503),(4.402,3.008,-.318)],.102)
    for i in range(15):
        a=tau*i/15
        bead(head,F,'Star glass',(.318*cos(a),.438+.328*sin(a),.677-.134*sin(a)),.049)
    egg(head,F,MINT,(0,.435,.705),(.092,.217,.064))
    return draw_parts(s),draw_parts(head)


def make():
    body,head=guardian()
    return dict(**landscape(),body=body,head=head,stack=roof(),spark=spark(),
                ready=ring(LIT),filled=ring(MINT),labels=[seal(i) for i in range(3)],
                gifts=[parcel(i) for i in range(3)],
                targets=[[x,.02,z] for x,z in HOUSES])
