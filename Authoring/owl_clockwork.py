"""Working brass instruments for the rooftop, the tea chest and Owl Post."""
from math import cos, sin, tau
from places import Shape, draw_parts, add
from routes import WorldFrame
from winter_details import bead, loop, egg, tube, turned, GILT, COPPER, cylinder, SILVER, bow
from owlpost import GOLD, DARK, PINE, RED, INK, LIT
from stargate import NAVY, PEARL

F = WorldFrame((0, 0), 0)
UP = (0, 1, 0)
FRONT = (0, 0, 1)
CASE = (.045, 5.44, -39.64)


def stamp(p, pt):
    s, f = p.shape, p.F
    s.box(PINE, f, pt(-.819,.964,2.987), (.192,.052,.185))
    s.box(RED, f, pt(-.819,.997,2.987), (.169,.015,.16))
    # A separate blank label. Keep the guest's original handwritten note free.
    s.box('Vellum', f, pt(-.819,.943,2.614), (.208,.014,.268))
    for k in (-1, 1):
        s.box(GOLD, f, pt(-.819,.952,2.614+k*.114), (.184,.004,.008))
    handle, wax = Shape(), Shape()
    turned(handle, F, (0,0,0), [(0,.067,.067,0,0),(.041,.067,.067,0,0),
        (.058,.044,.044,0,0),(.075,.027,.027,0,0),(.136,.021,.021,0,0),
        (.174,.056,.056,0,0),(.211,.043,.043,0,0),(.217,0,0,0,0)], 16,
        lambda i,j: GOLD if j<3 or j==6 else 'Chestnut')
    loop(handle,F,GILT,(0,.042,0),.068,.006)
    cylinder(wax,F,(0,.006,0),UP,.059,.012,'Cranberry',n=16)
    loop(wax,F,'Ruby',(0,.013,0),.049,.006)
    for k in (-1,1):
        loop(wax,F,GILT,(.017*k,.014,0),.014,.003,1,12)
        wax.log(GILT,F,(.012*k,.014,-.013),(0,.014,-.03),.0035,6,GILT)
        wax.log(GILT,F,(.016*k,.015,.012),(.03*k,.015,.024),.004,6,GILT)
    return dict(at=f.p(pt(-.819,1.006,2.987)), label=f.p(pt(-.819,.951,2.614)),
                handle=draw_parts(handle), wax=draw_parts(wax))


def chime(p, hook):
    bell, tongue = Shape(), Shape()
    loop(p.shape,p.F,GOLD,hook,.036,.009,2,14)
    cylinder(bell,F,(0,-.137,0),UP,.012,.28,'Hemp',n=8)
    bow(bell,F,(0,-.263,-.042),.082)
    turned(bell,F,(0,-.29,0), [(0,.022,.022,0,0),(-.02,.083,.083,0,0),
        (-.057,.107,.107,0,0),(-.168,.124,.124,0,0),(-.21,.163,.163,0,0),
        (-.229,.164,.164,0,0),(-.229,.144,.144,0,0),(-.092,.091,.091,0,0),
        (-.065,0,0,0,0)], 24, lambda i,j:GOLD if j<2 or j in (3,5) else DARK if j>=6 else COPPER)
    for y,r in [(-.354,.109),(-.447,.123),(-.501,.164)]:
        loop(bell,F,GILT,(0,y,0),r,.006)
    for i in range(12):
        a=i*tau/12
        bead(bell,F,PEARL if i%2 else PINE,(.116*cos(a),-.397,.116*sin(a)),.013)
    cylinder(tongue,F,(0,-.114,0),UP,.009,.232,GOLD,n=8)
    bead(tongue,F,GILT,(0,-.209,0),.039,12)
    cylinder(tongue,F,(0,-.304,0),UP,.011,.168,'Ribbon',n=8)
    loop(tongue,F,GOLD,(0,-.429,0),.056,.012,2,18)
    p.route['chime']=dict(at=hook, bell=draw_parts(bell), tongue=draw_parts(tongue))


def plumage(side):
    s = Shape()
    egg(s,F,NAVY,(side*.055,0,0),(.095,.065,.038),side*23)
    for i in range(6):
        x = side*(.143-.012*i)
        y = .053-i*.022
        angle = side*(32-i*12)
        egg(s,F,GOLD,(x,y,.007*i),(.152-.013*i,.027,.017),angle,n=15)
        egg(s,F,'Glacier' if i%2 else 'Polar blue',(x,y,.007*i+.009),
            (.139-.013*i,.02,.015),angle,n=12)
        bead(s,F,PEARL,(x,.006+y,.007*i+.024),.008)
    cylinder(s,F,(side*.025,0,.053),FRONT,.039,.027,COPPER,GILT)
    bead(s,F,'Ruby',(side*.025,0,.069),.021)
    return draw_parts(s)


def owl():
    body, face = Shape(), Shape()
    for radius,y,h,m in [(.155,.017,.035,NAVY),(.163,.039,.014,GILT),(.13,.051,.018,'Starlit')]:
        cylinder(body,F,(0,y,0),UP,radius,h,m,n=32)
    for i in range(16):
        a=tau*i/16
        bead(body,F,LIT,(.141*cos(a),.049,.141*sin(a)),.008)
    egg(body,F,NAVY,(0,.17,0),(.115,.127,.091),n=19,h=12)
    egg(body,F,'Ivory',(0,.163,.043),(.093,.106,.063),n=19,h=10)
    for k in (-1,1):
        for j in (-1,0,1):
            egg(body,F,GILT,(k*.057+.017*j,.074,.072),(.013,.016,.049),yaw=j*15,n=9)
        for j in range(3):
            egg(body,F,COPPER,(k*.043,.122+j*.024,.099),(.018,.005,.006),k*27)
        tube(body,F,GILT,[(k*.099,.227,.051),(k*.054,.203,.098),(0,.19,.116)],.006,6)
    cylinder(body,F,(0,.18,.118),FRONT,.036,.016,GOLD)
    egg(body,F,'Ruby',(0,.18,.129),(.025,.025,.014),n=12)
    egg(face,F,NAVY,(0,0,0),(.151,.125,.107),n=22,h=12)
    for k in (-1,1):
        for j in range(3):
            egg(face,F,GILT if j==0 else 'Midnight',(k*(.113-.019*j),.094,.001+j*.009),
                (.027,.068-.009*j,.03),-k*33,n=11)
        egg(face,F,'Ivory',(k*.062,-.008,.064),(.081,.09,.054),-k*18,n=16,h=10)
        for radius,z,mat in [(.052,.108,GOLD),(.042,.117,'Owl pupil')]:
            cylinder(face,F,(k*.06,.001,z),FRONT,radius,.014,mat)
        loop(face,F,GILT,(k*.06,.001,.121),.047,.005,2,20)
        bead(face,F,PEARL,(k*.06-.009,.018,.126),.01)
        egg(face,F,GILT,(k*.064,.058,.113),(.069,.012,.013),k*18)
        egg(face,F,'Peach',(k*.092,-.051,.098),(.016,.009,.009))
    turned(face,F,(0,-.031,.118),[(-.037,0,0,0,.025),(.011,.021,.023,0,0),
           (.025,0,0,0,0)],10,GOLD)
    bead(face,F,'Mint glass',(0,.084,.091),.017)
    return draw_parts(body),draw_parts(face)


def build(p):
    s,f=p.shape,p.F
    # A piano hinge opens towards the snowy edge, away from the person at the key.
    def pos(x,y,z):return add(CASE,(x,y,z))
    for m,y,w,h,d in [(DARK,-.065,.801,.066,.464),(GOLD,-.042,.814,.021,.476),
                      (NAVY,-.023,.795,.033,.461),('Starlit',-.005,.746,.006,.422)]:
        s.box(m,f,pos(0,y,-.063),(w,h,d))
    for k in (-1,1):
        cylinder(s,f,pos(.306*k,.018,-.306),(1,0,0),.027,.094,GOLD)
        for j in range(5):
            bead(s,f,'Mint glass',pos(.365*k,-.004,-.231+j*.085),.008)
    cover=Shape()
    cover.box(GOLD,F,(0,0,.235),(.797,.05,.466))
    cover.box('Starlit',F,(0,.025,.235),(.766,.018,.437))
    cover.box('Moon shadow',F,(0,-.026,.235),(.765,.015,.432))
    # The engraved outline matches the stars projected by the village postbox.
    for k in (-1,1):
        path=[(0,-.48),(.271,-.244),(.505,-.128),(.764,.052),(1.11,.507),(.685,.369),(.336,.081),(.29,.429),(0,.278)]
        pts=[(k*x*.292,.047,.235-y*.3) for x,y in path]
        tube(cover,F,GILT,pts,.007,6)
        for j in (4,6,7):
            bead(cover,F,PEARL,pts[j],.015)
        for j in range(4):
            a=tau*(j+1)/20
            end=(k*.31*cos(a),-.039,.234+.16*sin(a))
            cover.log(GOLD,F,(k*.142*cos(a),-.04,.234+.082*sin(a)),end,.006,6,GOLD)
            bead(cover,F,LIT,end,.011)
        loop(cover,F,GILT,(k*.041,.047,.21),.031,.005,1,18)
    bead(cover,F,LIT,pts[0],.022)
    bead(cover,F,'Mint glass',pts[-1],.015)
    loop(cover,F,GOLD,(0,.044,.234),.186,.004,1,42)
    key=Shape()
    cylinder(key,F,(0,0,.023),FRONT,.023,.135,COPPER)
    for k in (-1,1):
        loop(key,F,GILT,(.062*k,0,.092),.055,.014,2,24)
    bead(key,F,'Ruby',(0,0,.095),.029)
    cylinder(s,f,pos(0,-.033,.172),FRONT,.056,.027,GOLD)
    body,face=owl()
    p.route['clockOwl']=dict(at=CASE, lid=draw_parts(cover), key=draw_parts(key),
                             body=body, head=face, wings=[plumage(k) for k in (-1,1)])
