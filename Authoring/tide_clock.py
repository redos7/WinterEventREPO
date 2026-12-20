"""Clockwork seascape at the foot of the hidden Winterglass incline."""
from math import cos, sin, tau
from places import Shape, add, draw_parts, mul
from owlpost import GOLD, INK, LIT, RED, SNOW, light, turned
from winter_details import cylinder, loop

FOOT = (-30.7, -6.65, -30.85)
SKY, SEA, FOAM = 'Cave sky', 'Night lake', 'Mint glass'
BRIGHT, NAVY = 'Moon enamel', 'Night enamel'


def at(x, h, z):
    return add(FOOT, (x, h, z))


def star(s, centre, r, angle=0):
    """A folded brass star. Both faces are visible from the circular walk."""
    def tip(i):
        a = i*tau/10
        d = r if i%2 == 0 else .43*r
        return add(centre, (-sin(angle)*sin(a)*d, cos(a)*d, cos(angle)*sin(a)*d))
    for side in (-1, 1):
        peak = add(centre, mul((cos(angle), 0, sin(angle)), .31*r*side))
        for i in range(10):
            s.tri('Gilt' if i%2 else LIT, peak, tip(i), tip(i+side), (.5, 1), (0, 0), (1, 0))


def optic(p):
    """Gold rays and beads revolve with the twin lenses, inside the fixed gallery."""
    s, f = Shape(), p.F
    for side in (-1, 1):
        for x, r, depth, m in [(.142,.298,.253,GOLD), (.28,.249,.082,LIT), (.33,.17,.038,BRIGHT)]:
            cylinder(s, f, (side*x,0,0), (1,0,0), r, depth, m, n=16)
        for j in range(7):
            a = j*tau/7
            def ray(d):
                r = .055 + .099*d
                return side*d, r*sin(a), r*cos(a)
            # Broken filaments leave a clear view of the sky behind the light.
            for d in (.42, 1.16, 2.03):
                s.log('Gilt' if j%2 else LIT, f, ray(d), ray(d+.47+.17*cos(j)), .012, 4, LIT)
            star(s, ray(2.83+.18*cos(j)), .085, a)
        star(s, (side*3.09,0,0), .245, tau/4)
    p.route.update(beaconTurn=draw_parts(s), beaconAt=at(0,3.62,0))


def lighthouse(p):
    s, f = p.shape, p.F
    # A square clock case at foot level, with a wide toothed crown.
    p.solid('lighthouse', at(0,2.16,0), (2.08,4.32,2.08))
    for h, width, depth, m in [(.08,2.08,.16,NAVY), (.174,2.04,.035,GOLD), (.238,1.98,.098,'Patina')]:
        s.box(m, f, at(0,h,0), (width,depth,width))
    for i in range(24):
        a = tau*i/24
        s.box(GOLD, f, at(.957*cos(a),.32,.957*sin(a)), (.198,.109,.116), turn=-i*15)
    # One continuous lathed surface, so there are no seams between the painted bands.
    profile = [
        (.28,1.0,INK), (.38,1.0,GOLD), (.425,.917,NAVY), (.636,.867,GOLD),
        (.68,.85,RED), (1.212,.775,'Snow face'), (1.718,.70,RED),
        (2.176,.634,'Snow face'), (2.624,.57,RED), (2.903,.532,GOLD),
        (2.95,.61,'Patina'), (3.063,.871,NAVY), (3.143,.871,GOLD),
        (3.194,.882,SNOW), (3.224,.854,INK), (3.225,0,None)]
    turned(s, f, FOOT, [(h,r,r,0,0) for h,r,m in profile], 24, lambda i,j: profile[j][2])
    # Portholes spiral up the tower, each with two crossing glazing bars.
    for i in range(8):
        a = i*tau/8
        u = (cos(a),0,sin(a))
        h = 1.03+.251*i
        def port(offset):
            return add(at(0,h,0), mul(u,.95-.145*h+offset))
        cylinder(s,f,port(0),u,.174,.135,GOLD,n=12)
        cylinder(s,f,port(.066),u,.133,.033,LIT,n=12)
        for v in ((0,.138,0),(-.138*sin(a),0,.138*cos(a))):
            s.log(NAVY,f,add(port(.085),v),add(port(.085),mul(v,-1)),.015,5,GOLD)
    for i in range(12):
        a = i*tau/12
        for r,h,thick in [(.795,3.55,.019),(.456,4.052,.032)]:
            x,z = r*cos(a),r*sin(a)
            s.log(GOLD if r>.5 else INK,f,at(x,3.213,z),at(x,h,z),thick,6,GOLD)
    for h in (3.365,3.55):
        loop(s,f,GOLD,at(0,h,0),.797,.021,steps=24)
    optic(p)
    turned(s,f,FOOT,[(h,r,r,0,0) for h,r in
           [(4.0,0),(4.0,.664),(4.09,.695),(4.471,.17),(4.57,0)]],16,
           lambda i,j: [INK,GOLD,'Patina' if i%2 else 'Post green',SNOW][j])
    cylinder(s,f,at(0,4.68,0),(0,1,0),.034,.436,GOLD,n=8)
    star(s,at(0,4.92,0),.288)


def shore(p, block, a, b):
    """Cut-paper breakers edged in ice. The front of each wall runs from a to b."""
    s,f = p.shape,p.F
    x,z = a
    dx,dz = b[0]-x,b[1]-z
    length = abs(dx)+abs(dz)
    def point(t,h,d):
        return at(x+t*dx-d*dz/length,h,z+t*dz+d*dx/length)
    def size(w,h,d):
        return (w,h,d) if dx else (d,h,w)
    block(p,'tide wall',SKY,point(.5,2.65,-.1),size(length+(.4 if dx else 0),5.3,.2))
    trim = length - (.88 if dx else 0)
    block(p,'breakwater',NAVY,point(.5,.25,.22),size(trim,.5,.44))
    for h,m in [(.123,GOLD),(.436,'Patina'),(.504,GOLD)]:
        s.box(m,f,point(.5,h,.422),size(trim,.046,.055))
    # Draw the wave profiles from the wall inward, crest by crest.
    n = round(length*.81)*12
    for layer, m in enumerate(('Grotto ice deep','Grotto ice','Moonlit ice')):
        def crest(i,trim=0):
            t = tau*i/12+2.11*layer
            h = 1.5-.302*layer+.18*sin(t)+.086*sin(2*t+.93)+.116*cos(t*.353)
            return point(i/n,h+trim,.07+layer*.126)
        for i in range(n):
            s.quad(m,point(i/n,.483,.07+layer*.126),point((i+1)/n,.483,.07+layer*.126),crest(i+1),crest(i))
            s.quad(FOAM if layer==1 else SNOW,crest(i),crest(i+1),crest(i+1,.048),crest(i,.048))
    for i in range(round(length*2)):
        t = (i+.5)/round(length*2)
        star(s,point(t,3.23+1.396*sin(i*2.42),.054),.058+.092*cos(i)**4, tau/4 if dx else 0)


def tide_clock(p, block):
    s,f = p.shape,p.F
    # Leave a 2.4 m by 2.65 m mouth in the east wall for the descent.
    block(p,'tide floor',SEA,at(.5,-.12,0),(8,.24,9))
    block(p,'tide vault','Starlit',at(.5,5.42,0),(8.4,.24,9.4))
    block(p,'tide lintel',SKY,at(4.6,3.975,0),(.2,2.65,2.4))
    edge = [(4.5,1.2),(4.5,4.5),(-3.5,4.5),(-3.5,-4.5),(4.5,-4.5),(4.5,-1.2)]
    for a,b in zip(edge,edge[1:]):
        shore(p,block,a,b)
    # A compass rose inlaid in the ice. The long bearings point to the large stars.
    for r in (1.66,2.766,2.866):
        loop(s,f,GOLD,at(0,.013,0),r,.012,steps=56)
    for j in range(32):
        a = tau*j/32
        def dial(r,angle=a):
            return at(r*cos(angle),.018,r*sin(angle))
        s.plank(FOAM if j%4==0 else GOLD,f,dial(2.716),dial(2.544 if j%4==0 else 2.641),.034,.021)
        if j%2==0:
            for k in (-1,1):
                s.plank('Gilt',f,dial(1.69,a+.108*k),dial(2.423 if j%4==0 else 2.019),.037,.014)
    # Suspended stars face both aisles, high enough to pass underneath.
    for x,z,h,r in [(-2.18,-3.34,2.99,.75),(-2.19,3.23,3.915,.817),
                    (1.85,3.49,2.86,.475),(1.89,-3.51,3.99,.594)]:
        s.log(GOLD,f,at(x,h,z),at(x,5.3,z),.013,5,GOLD)
        star(s,at(x,h,z),r,-.71 if x*z<0 else .71)
        light(p,at(x,h-.37,z),1.64,3.72)
        p.lamps[-1]['colour'] = [.188,.632,1]
    lighthouse(p)
    light(p,at(0,3.62,0),2.6,5.32)
    light(p,at(1.71,1.62,-.42),1.54,3.91)
    light(p,at(-2.17,1.94,.97),1.23,3.85)
