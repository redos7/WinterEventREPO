"""Tiny mechanical sleigh theatre, in metres relative to the music window."""
from math import cos, sin, tau
from places import Shape, draw_parts, add
from owl_clockwork import F, UP, FRONT
from owlpost import DARK, GOLD, LIT, RED, PINE, turned
from stargate import NAVY, PEARL
from winter_details import GILT, COPPER, cylinder, bead, tube, loop, egg, bow


def emblem(index):
    """A readable silhouette even in monochrome. Moon, star and sun from left to right."""
    s=Shape()
    paint=['Midnight','Plum','Cranberry'][index]
    cylinder(s,F,(0,0,0),FRONT,.055,.014,GOLD,paint,28)
    loop(s,F,GILT,(0,0,.008),.053,.004,2,26)
    if index==0:
        cylinder(s,F,(.004,0,.011),FRONT,.034,.006,'Mint glass',n=26)
        cylinder(s,F,(-.009,.008,.016),FRONT,.029,.005,paint,n=24)
    elif index==1:
        for j in range(5):
            a=j*tau/5
            tip=(.041*sin(a),.041*cos(a),.012)
            for k in (-1,1):
                d=a+k*tau/10
                v=(.018*sin(d),.018*cos(d),.012)
                p,q=(v,tip) if k==1 else (tip,v)
                s.tri(PEARL,(0,0,.018),p,q,(0,0),(0,1),(1,0))
    else:
        cylinder(s,F,(0,0,.012),FRONT,.021,.009,LIT,n=20)
        for i in range(8):
            a=tau*i/8
            tube(s,F,'Soft gold',[(r*cos(a),r*sin(a),.013) for r in (.026,.042)],.004)
    return draw_parts(s)


def mechanism(frame):
    for k in (-1,1):
        # Right-pointing chevrons on the cornice, visible with the shutters closed.
        x=k*.104
        tube(frame,F,GOLD,[(x+.017,.357,.338),(x-.013,.374,.338),(x+.017,.391,.338)],.008)
        for j in range(3):
            egg(frame,F,GILT,(k*(.276+j*.027),.369+.008*j,.329),
                (.029,.009,.011),k*(31-15*j),n=8,h=5)
    frame.box(DARK,F,(0,.37,.307),(.56,.053,.058))
    plate,post,halo,rein=Shape(),Shape(),Shape(),Shape()
    for m,y,w,h,d in [(GOLD,-.017,.724,.013,.125),(PINE,0,.707,.024,.12),
                       (GILT,.014,.72,.007,.123)]:
        plate.box(m,F,(0,y,0),(w,h,d))
    for x in (-.232,0,.232):
        egg(plate,F,'Wine velvet',(x,.017,0),(.099,.013,.051),n=18)
        for i in range(-2,3):
            bead(plate,F,LIT if i%2 else PEARL,(x+i*.034,.002,.061),.006)
    cylinder(post,F,(0,-.02,0),UP,.006,.381,GOLD,n=8)
    loop(halo,F,'Mint glass',(0,0,.006),.062,.005,2,24)
    for j in range(8):
        a=tau*j/8
        bead(halo,F,PEARL,(.063*cos(a),.063*sin(a),.011),.005)
    cylinder(rein,F,(0,0,.5),FRONT,.0027,1,'Soft gold',n=6)
    return dict(plate=draw_parts(plate),post=draw_parts(post),halo=draw_parts(halo),
                emblems=[emblem(i) for i in range(3)],rein=draw_parts(rein))


def sleigh():
    """Pair of curling runners and a leather-lined red shell with brass trim."""
    s=Shape()
    for k in (-1,1):
        z=k*.047
        tube(s,F,GILT,[(x,y,z) for x,y in [(-.143,-.067),(-.087,-.076),(.092,-.076),
            (.117,-.069),(.138,-.047),(.143,-.025),(.136,-.014),(.124,-.015),(.119,-.024)]],.006,8)
        for x in (-.079,.069):
            tube(s,F,GOLD,[(x,-.075,z),(x*.72,-.05,z),(x*.7,-.024,z)],.007)
        bead(s,F,LIT,(.119,-.024,z),.009)
    turned(s,F,(0,0,0),[(-.046,0,0,0,0),(-.043,.077,.046,0,0),
        (-.036,.095,.057,0,0),(-.003,.111,.065,0,0),(.015,.12,.068,0,0),
        (.02,.119,.067,0,0),(.017,0,0,0,0)],28,
        lambda i,j: GILT if j in (1,4) else 'Ruby' if j<5 else 'Wine velvet')
    for k in (-1,1):
        z=k*.056
        tube(s,F,GILT,[(x,y,z) for x,y in [(-.115,.078),(-.126,.084),(-.133,.079),
             (-.128,.061),(-.104,.033),(-.072,.017),(-.03,.014),(.069,.018),
             (.095,.032),(.099,.041)]],.006,7)
        bead(s,F,LIT,(.099,.041,z),.011)
        for i in range(-3,4):
            bead(s,F,'Soft gold' if i%2 else PEARL,(i*.021,-.008,.065*k*cos(i*.20)),.005)
    egg(s,F,'Cranberry',(-.096,.027,0),(.023,.062,.058),31)
    for x,y,z,h,m in [(-.081,.043,.023,.043,'Forest cloth'),(-.077,.053,-.022,.064,'Polar blue'),
                      (-.063,.076,.015,.027,'Ruby')]:
        s.box(m,F,(x,y,z),(.042,h,.039))
        s.box(GILT,F,(x,y,z),(.008,h+.002,.041))
        s.box(GOLD,F,(x,y+h*.5+.002,z),(.044,.004,.008))
        bow(s,F,(x,y+h*.5+.008,z),.011)
    return draw_parts(s)


def pilot():
    s=Shape()
    egg(s,F,NAVY,(0,.042,0),(.042,.052,.036))
    egg(s,F,'Ivory',(0,.037,.019),(.029,.038,.023))
    for k in (-1,1):
        egg(s,F,'Glacier',(k*.036,.043,.004),(.013,.039,.024),k*21)
        egg(s,F,COPPER,(k*.029,.121,0),(.012,.033,.016),-k*27)
    egg(s,F,NAVY,(0,.095,0),(.054,.044,.042))
    for k in (-1,1):
        x=k*.023
        cylinder(s,F,(x,.098,.037),FRONT,.026,.014,GOLD,'Ivory',n=16)
        bead(s,F,'Owl pupil',(x,.098,.044),.016)
        bead(s,F,PEARL,(x-.004,.103,.059),.0045)
    egg(s,F,'Soft gold',(0,.082,.052),(.008,.013,.01))
    loop(s,F,'Ruby',(0,.064,0),.038,.009,1,16)
    bow(s,F,(0,.058,.043),.016)
    return draw_parts(s)


def skyline():
    mountains,sky,comet=Shape(),Shape(),Shape()
    for i in range(9):
        x=(i-4)*.081
        height=.096+.078*cos(i*2.3)**2
        turned(mountains,F,(x,-.239,-.132+i%2*.013),
            [(0,.084,.048,0,0),(height*.66,.03,.018,0,0),(height,0,0,.005,0)],7,
            lambda a,j: 'Ice blue' if j==0 else 'Fresh snow')
    # Rolling foreground masks the return of the moving toy village.
    egg(mountains,F,'Village snow',(0,-.29,.014),(.384,.051,.135),n=28)
    for j in range(7):
        x=(j-3)*.107
        egg(mountains,F,'Moon snow',(x,-.286,.076),(.092,.046+.008*cos(j*2.8),.044),n=12)
    for j in range(28):
        x=.361*cos(j*4.23)
        y=-.063+.311*(.5+.5*sin(j*2.906))
        bead(mountains,F,PEARL if j%3 else LIT,(x,y,-.171),.003+j%3*.001)
    ribbon=[]
    for j in range(52):
        x=(j-25.5)*.0133
        y=.162+.041*cos(j*.184)+.025*sin(j*.30)
        h=.036+.024*cos(j*.356)
        ribbon.append((x,y-.52*h,.009))
        egg(sky,F,['Mint glass','Aurora blue','Aurora violet','Aurora blue'][j%4],
            (x,y,0),(.008,h,.005),-10,n=6,h=4)
    tube(sky,F,'Mint glass',ribbon,.0048,6)
    bead(comet,F,PEARL,(0,0,0),.009)
    for i in range(1,13):
        bead(comet,F,'Mint glass',(-i*.009,0,0),.005*(1-i/14))
    return dict(peaks=draw_parts(mountains),aurora=draw_parts(sky),comet=draw_parts(comet))


def village(style):
    s=Shape()
    egg(s,F,'Moon snow',(0,0,0),(.083,.032,.062),n=14)
    if style==2:
        for k in (-1,1):
            for j in range(3):
                turned(s,F,(k*.028,.021+.022*j,0),
                    [(0,.034-j*.005,.032-j*.005,0,0),(.035,.015,.013,0,0),
                     (.065+k*.009,0,0,0,0)],9,lambda i,n: PINE if n==0 else 'Fresh snow')
    else:
        h=.062+style*.025
        s.box('Rose siding' if style==0 else 'Blue siding',F,(0,.016+h/2,0),(.086,h,.069))
        s.box(DARK,F,(.028,h+.036,-.009),(.014,.046,.015))
        s.tri('Chestnut',(-.05,h+.015,.033),(.05,h+.015,.033),(0,h+.054,.033),
              (0,0),(1,0),(.5,1))
        for k in (-1,1):
            s.plank('Fresh snow',F,(0,h+.054,0),(.055*k,h+.013,0),.014,.087,FRONT)
            s.box('Window glass',F,(k*.023,h-.005,.035),(.017,.021,.004))
        s.box(DARK,F,(0,.041,.036),(.019,.036,.006))
        bead(s,F,LIT,(0,h+.027,.034),.007)
    return draw_parts(s)


def starfall(frame):
    from sky_ride import make as sky_delivery
    return dict(air=sky_delivery(),**mechanism(frame),**skyline(),sleigh=sleigh(),pilot=pilot(),
                village=[village(i) for i in range(3)])
