"""Five tuned ribbon bells and the shuttered music window of the Snow Shop."""
from math import sin, cos, tau
from places import Shape, draw_parts, add
from owl_clockwork import F, UP, FRONT
from owlpost import DARK, PINE, RED, GOLD, LIT, light, turned
from stargate import NAVY, PEARL
from winter_details import GILT, COPPER, cylinder, bead, tube, loop, egg
from bell_score import PITCHES, ROUTE, BEAT

WINDOW = (21.16, .82, -23.20)
# Hook, scale, visible face, depth of bracket, enamel.
CASTS = [
    ((1.56,6.78,-30.19),.94,-1,.42,'Forest cloth'),
    ((20.25,2.10,-23.02),.88,1,.46,'Ruby'),
    ((41.008,7.17,-22.62),.76,-1,.43,'Plum'),
    ((36.154,1.93,-31.73),.82,1,.37,'Polar blue'),
]


def bracket(p, hook, face, depth):
    s = p.shape
    def pt(y,z):
        return add(hook,(0,y,-face*z))
    s.box(DARK,F,pt(-.076,depth),(.119,.282,.061))
    for y in (-.186,.043):
        bead(s,F,GILT,pt(y,depth-.033),.019)
    s.log(GOLD,F,pt(.02,-.046),pt(.02,depth),.018,9,GILT)
    tube(s,F,COPPER,[pt(y,depth*d) for y,d in
         [(-.134,1),(-.119,.8),(-.08,.66),(-.014,.58),(.016,.45)]],.013)
    loop(s,F,GILT,pt(-.038,.813*depth),.057,.009,0,16)
    loop(s,F,GOLD,hook,.035,.009,2,16)
    bead(s,F,LIT,pt(.023,-.052),.026)


def badge(rank, enamel):
    """Pierced pitch badge above the bow. More pearls mean a higher note."""
    s = Shape()
    cylinder(s,F,(0,-.129,.021),FRONT,.094,.023,GOLD,enamel,n=22)
    loop(s,F,GILT,(0,-.129,.034),.09,.008,2,22)
    for i in range(rank):
        t = (i-(rank-1)*.5)*.032
        bead(s,F,LIT,(t,-.106-7*t*t,.037),.012)
    # An eighth note in relief. Local right is -X when viewed from the front.
    egg(s,F,'Ivory',(.004,-.163,.04),(.023,.016,.009),-24,n=9,h=5)
    tube(s,F,'Ivory',[(-.014,-.159,.04),(-.014,-.114,.04),(-.032,-.135,.04)],.006)
    return draw_parts(s)


def shutter(k):
    s = Shape()
    # The inner edges meet just short of the centreline.
    def pt(x,y,z): return (-k*x,y,z)
    s.box(PINE,F,pt(.198,0,0),(.387,.574,.032))
    s.box('Starlit',F,pt(.198,0,.017),(.338,.515,.009))
    for side in (-1,1):
        s.box(GOLD,F,pt(.198,side*.267,.021),(.36,.014,.013))
        s.box(GILT,F,pt(.198+side*.177,0,.021),(.011,.539,.014))
        cylinder(s,F,pt(0,side*.208,0),UP,.019,.086,COPPER,GILT,n=10)
        s.box('Chestnut',F,pt(.198,side*.185,-.022),(.353,.04,.011))
        bead(s,F,GOLD,pt(.337,side*.185,-.032),.016)
    # Two gilded owls face the keyhole.
    egg(s,F,COPPER,pt(.2,-.036,.035),(.099,.129,.023),k*8)
    egg(s,F,'Ivory',pt(.228,-.035,.05),(.073,.103,.018))
    for i in range(3):
        egg(s,F,'Glacier',pt(.121+i*.023,-.063+i*.015,.066),
            (.023,.096-i*.011,.012),-k*18)
    for j in (-1,1):
        egg(s,F,GILT,pt(.217+.063*j,.11,.039),(.033,.07,.022),k*j*27)
        x=.217+j*.047
        cylinder(s,F,pt(x,.061,.063),FRONT,.051,.037,GOLD,'Ivory',n=16)
        bead(s,F,NAVY,pt(x+.006,.058,.086),.028)
        bead(s,F,LIT,pt(x+.011,.067,.11),.009)
    egg(s,F,'Soft gold',pt(.217,.021,.091),(.014,.024,.014))
    for i in range(7):
        bead(s,F,PEARL,pt(.055+.048*i,.194+.028*sin(i*2.37),.026),.006+i%3*.002)
    for x in (.162,.246):
        bead(s,F,GILT,pt(x,-.157,.041),.023)
    tube(s,F,GOLD,[pt(.064,-.168,.035),pt(.192,-.174,.037),pt(.329,-.16,.033)],.013)
    bead(s,F,GILT,pt(.345,-.021,.042),.024)
    return draw_parts(s)


def cabinet(p):
    s=Shape()
    s.box('Starlit',F,(0,0,-.249),(.888,.65,.075))
    for k in (-1,1):
        s.box('Chestnut',F,(.423*k,0,.024),(.064,.673,.483))
        s.box(GILT,F,(.431*k,0,.268),(.019,.594,.024))
        s.box(DARK,F,(0,.332*k,.013),(.97,.069,.583))
        s.box(PINE,F,(0,.341*k,.303),(.956,.047,.028))
        s.box(GOLD,F,(0,.309*k,.308),(.989,.015,.031))
        s.box(COPPER,F,(0,.367*k,.03),(1.015,.016,.604))
        for j in range(3):
            x=k*(.261+j*.049)
            h=.119+.091*j
            for a in range(3):
                y=-.292+h*a*.22
                turned(s,F,(x,y,-.16+j*.038),
                    [(0,.063-a*.01,.045-a*.008,0,0),(.57*h,0,0,0,0)],8,
                    'Mint glass' if a==2 and j==1 else PINE)
        for x in (.32,.394):
            bead(s,F,LIT,(x*k,.336,.322),.012)
        tube(s,F,GOLD,[(k*.381,-.36,.23),(k*.381,-.417,.19),
                      (k*.381,-.498,-.114),(k*.381,-.512,-.263)],.019)
        for j in range(4):
            bead(s,F,'Mint glass',(k*(.27+.03*j),.163+.061*cos(j*1.97),-.202),.012)
    for i in range(6):
        cylinder(s,F,((i-2.5)*.132,-.341,.327),FRONT,.031,.023,GILT,NAVY,16)
    light(p,(21.07,1.37,-22.25),1.63,2.86)
    jewel=Shape()
    bead(jewel,F,'Mint glass',(0,0,0),.023)
    from starfall import starfall
    flight=starfall(s)
    return dict(at=WINDOW, flight=flight, frame=draw_parts(s), doors=[shutter(k) for k in (-1,1)],
                gem=draw_parts(jewel), wheel=roundabout(), deer=hart())


def roundabout():
    s=Shape()
    for r,y,h,m in [(.212,-.278,.024,GOLD),(.232,-.254,.029,RED),
                    (.237,-.233,.013,GILT),(.214,-.216,.021,PINE)]:
        cylinder(s,F,(0,y,0),UP,r,h,m,n=36)
    cylinder(s,F,(0,0,0),UP,.034,.441,'Ivory')
    for k in (-1,1):
        for i in range(3):
            loop(s,F,GILT,(0,k*(.131+i*.022),0),.039+i*.008,.01,1,14)
    turned(s,F,(0,.135,0),[(0,.226,.226,0,0),(.039,.233,.233,0,0),
          (.072,.16,.16,0,0),(.096,.083,.083,0,0),(.136,.022,.022,0,0)],36,
          lambda i,j: COPPER if j==0 else ('Ruby' if (i//3)%2 else 'Ivory'))
    for y,r in [(.135,.228),(.175,.234),(.251,.058)]:
        loop(s,F,GILT,(0,y,0),r,.008)
    bead(s,F,LIT,(0,.267,0),.021)
    for i in range(12):
        a=(i+.5)*tau/12
        egg(s,F,PINE if i%2 else 'Ruby',(.218*sin(a),.127,.218*cos(a)),
            (.061,.034,.012),yaw=360*(i+.5)/12,n=10,h=5)
        for y,r in [(.118,.233),(-.253,.232)]:
            bead(s,F,LIT if i%2 else 'Mint glass',(r*sin(a),y,r*cos(a)),.011)
    return draw_parts(s)


def hart():
    """Porcelain reindeer in profile, one mesh instanced on three sliding poles."""
    s=Shape()
    egg(s,F,'Ivory',(0,0,0),(.078,.039,.033))
    egg(s,F,'Ivory',(.054,.033,0),(.026,.055,.023),-29)
    egg(s,F,'Ivory',(.088,.066,0),(.033,.024,.023),-11)
    egg(s,F,'Ruby',(.121,.06,0),(.009,.008,.011))
    egg(s,F,'Snow face',(-.078,.022,0),(.029,.014,.016),-34)
    egg(s,F,'Ruby',(-.007,.016,0),(.043,.026,.037))
    for k in (-1,1):
        bead(s,F,NAVY,(.092,.072,k*.021),.005)
        bead(s,F,GILT,(0,.014,k*.036),.013)
        z=k*.012
        tube(s,F,GILT,[(.073,.079,z),(.064,.107,z*1.3),(.038,.12,z*1.7),(.032,.13,z*2)],.004)
        tube(s,F,GILT,[(.052,.113,z*1.5),(.053,.138,z*2)],.004)
        egg(s,F,'Soft gold',(.062,.081,z),(.019,.008,.008),-31,n=9,h=5)
        for j in (-1,1):
            foot=(j*(.097+.015*k),-.056+k*.016,z)
            tube(s,F,'Ivory',[(j*.041,-.01,z),(j*(.05+.02*k),-.048,z),foot],.009)
            bead(s,F,COPPER,foot,.011)
    return draw_parts(s)


def make(p,tea):
    # Arm fixed to the outer right stile of the rooftop clock.
    p.shape.box(DARK,F,(1.34,6.699,-29.747),(.55,.157,.132))
    p.shape.log(GOLD,F,(1.124,6.362,-29.747),(1.509,6.687,-29.747),.031,8,GOLD)
    bells=[]
    for i,(hook,scale,face,depth,colour) in enumerate([(tea,1,-1,0,'Midnight'),*CASTS]):
        if i:
            bracket(p,hook,face,depth)
        rank=sorted(PITCHES).index(PITCHES[i])+1
        bells.append(dict(hook=hook,scale=scale,face=face,key=PITCHES[i],badge=badge(rank,colour)))
    p.route['concert']=dict(bells=bells,notes=ROUTE,beat=BEAT,box=cabinet(p))
