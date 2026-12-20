"""Construction plan for the walk below the compass. Local zero is the well lip."""
from math import atan, atan2, cos, hypot, sin, tau
import json
from moon_stairs import DATA, FLOOR, TRACK, AXIS_Z, INNER, OUTER, TURN, TURNS, polar

WELL_Z = 6.92
SCALE = -6/FLOOR
FLIGHTS = 13
DEPTH = 6+3*FLIGHTS
CORNERS = ((-4.5,4.5),(-4.5,-4.5),(4.5,-4.5),(4.5,4.5))
PATH = DATA.parents[1]/'tests/data/library_abyss_path.json'


def layout():
    """A single plan for the builder, host contacts and the walk regression."""
    boxes, decks, rails, flights, route = [], [], [], [], []
    def deck(x,z,u,v,y):
        decks.append((x,z,u,v,y))
        boxes.append((((x+u)/2,y-.09,(z+v)/2),(u-x,.18,v-z),0,0))

    def rail(x,z,u,v,y,drop=0):
        rails.append(((x,y,z),(u,y-drop,v)))
        boxes.append((((x+u)/2,y+1.16-drop/2,(z+v)/2),
                      (.06,2.54+drop,hypot(x-u,z-v)+.045),atan2(u-x,v-z),0))

    # A narrow jetty catches the foot of the blue spiral at its tangent.
    l,r=-OUTER*SCALE,-INNER*SCALE
    deck(l,0,r,3.3,-6)
    deck(-3.3,3.3,r,5.7,-6)
    rail(l,0,l,3.3,-6)
    rail(r,0,r,5.7,-6)
    rail(-3.3,3.3,l,3.3,-6)
    rail(-3.3,5.7,r,5.7,-6)
    route.append((-TRACK*SCALE,-6,4.5))

    for i in range(FLIGHTS+1):
        x,z = CORNERS[i%4]
        y = -6-3*i
        route.append((x,y,z))
        deck(x-1.2,z-1.2,x+1.2,z+1.2,y)
        # The two branches interrupt the outer rail. The last flight
        # empties straight onto the village bridge at the inner edge.
        a,b = x*5.7/4.5,z*5.7/4.5
        if i!=2:rail(a,z-1.2,a,z+1.2,y)
        if i!=7:rail(x-1.2,b,x+1.2,b,y)
        if i in (2,7):
            # The sideways study is due east. The clock lies due north.
            def p(t,w):
                return (t,z+w) if i==2 else (x+w,t)
            deck(*p(5.7,-1.2),*p(11.7,1.2),y)
            deck(*p(11.7,-2.4),*p(16.5,2.4),y)
            for k in (-1,1):
                rail(*p(5.7,k*1.2),*p(11.7,k*1.2),y)
                rail(*p(11.7,k*1.2),*p(11.7,k*2.4),y)
                if i==2 and k<0:
                    rail(11.7,-6.9,12.9,-6.9,y)
                    rail(15.3,-6.9,16.5,-6.9,y)
                    from moon_paradox import wall_walk
                    wall_walk(boxes=boxes)
                else:
                    rail(*p(11.7,k*2.4),*p(16.5,k*2.4),y)
            rail(*p(16.5,-2.4),*p(16.5,2.4),y)
            for t,w in ((13,0),(15,1.23),(15,-1.23),(13,0),(4.5,0)):
                u,v=p(t,w)
                route.append((u,y,v))
        if i==FLIGHTS:break
        u,v=CORNERS[(i+1)%4]
        dx,dz=(u-x)/9,(v-z)/9
        start=(x+1.2*dx,y,z+1.2*dz)
        end=(u-1.2*dx,y-3,v-1.2*dz)
        flights.append((start,end))
        route.extend((start,end))
        pitch=atan(3/6.6)
        # Offset along the slope normal so the *top* spans both landing
        # edges, including a 5 mm overlap at each end for point queries.
        shift=.09*sin(pitch)
        boxes.append((((x+u)/2-dx*shift,y-1.5-.09*cos(pitch),(z+v)/2-dz*shift),
                      (2.4,.18,6.61/cos(pitch)),atan2(dx,dz),pitch))
        for k in (-1.2,1.2):
            rail(start[0]+dz*k,start[2]-dx*k,end[0]+dz*k,end[2]-dx*k,y,3)
    return boxes, decks, rails, flights, route


def walk(village_path):
    path = [(-TRACK,FLOOR,AXIS_Z),(-TRACK*SCALE,FLOOR,WELL_Z-1.69)]
    for i in range(24*TURNS+1):
        x,y,z=polar(tau*i/24,TRACK,-TURN*i/24)
        path.append((x*SCALE,FLOOR+y*SCALE,WELL_Z+(z-AXIS_Z)*SCALE))
    path.extend((x,FLOOR+y,WELL_Z+z) for x,y,z in layout()[-1])
    assert tuple(village_path[0])==(-4.5,0,-4.5)
    path.extend((x,FLOOR+y-DEPTH,WELL_Z+z) for x,y,z in village_path[1:])
    return [[round(v,6) for v in p] for p in path]


def write_walk(village_path):
    PATH.write_text('[\n'+',\n'.join('  '+json.dumps(p) for p in walk(village_path))+'\n]\n')


def lamp(s,x,y,z):
    """Fluted ship's lantern with a ribbed brass hood and a cut-glass finial."""
    from pocket_room import LOCAL, NIGHT, GILT, GOLD, LIT, GLASS, TEAL
    from owlpost import turned
    def profile(rings,material):
        turned(s,LOCAL,(x,y,z),[(h,r,r,0,0) for h,r in rings],8,material)
    profile([(-.019,.117),(.14,.117),(.213,.072),(1.086,.053),(1.117,.084),
             (1.173,.084),(1.229,.164),(1.283,.176),(1.314,.137)],
            lambda i,j: (GILT,TEAL,NIGHT,GOLD,GILT,TEAL,GILT,GOLD)[j])
    profile([(1.314,.122),(1.704,.158)],LIT)
    for i in range(4):
        a=tau*i/4
        def at(h,r):
            return x+r*sin(a),y+h,z+r*cos(a)
        s.log(NIGHT,LOCAL,at(1.307,.12),at(1.714,.16),.016,5,GOLD)
    profile([(1.697,.157),(1.708,.196),(1.746,.196),(1.834,.079),
             (1.864,.058),(1.915,.076),(2.006,0)],
            lambda i,j: (GOLD,GILT,TEAL if i%2 else NIGHT,GOLD,GLASS,GLASS)[j])


def galleries():
    from math import ceil, degrees
    from places import Shape, add, mul, sub
    from pocket_room import LOCAL, NIGHT, GILT, GOLD, LIT, GLASS, MOON, DARK, TEAL
    from winter_details import loop
    s, lamps = Shape(), []
    _,decks,rails,flights,_=layout()

    # Open strings, deep blue runners, bright nosings and a continuous rail.
    for x,z,u,v,y in decks:
        mid=((x+u)/2,y-.093,(z+v)/2)
        s.box(NIGHT,LOCAL,mid,(u-x,.19,v-z),top='Night lake')
        s.box(GOLD,LOCAL,add(mid,(0,-.086,0)),(u-x+.012,.04,v-z+.012))
        for k in (.076,.156):
            a,b,c,d=x+k,z+k,u-k,v-k
            points=[(a,b),(c,b),(c,d),(a,d)]
            for (ex,ez),(fx,fz) in zip(points,points[1:]+points[:1]):
                s.plank(GOLD if k<.1 else GILT,LOCAL,(ex,y+.009,ez),(fx,y+.009,fz),.025,.012)
    for i,(p,q) in enumerate(flights):
        dx,dz=(q[0]-p[0])/6.6,(q[2]-p[2])/6.6
        turn=degrees(atan2(dx,dz))
        def point(run,w,h):
            return p[0]+dx*run+dz*w,p[1]+h,p[2]+dz*run-dx*w
        for j in range(20):
            d,h=(j+.5)*.33,-(j+.5)*.15
            s.box(DARK,LOCAL,point(d,0,h-.112),(2.401,.24,.33),turn=turn,top='Chestnut')
            s.box('Peacock velvet' if i<7 else 'Port velvet',LOCAL,point(d,0,h+.012),
                  (1.657,.015,.329),turn=turn,skip=('-y',))
            s.box(GOLD,LOCAL,point(d+.151,0,h+.017),(2.36,.018,.026),turn=turn)
            def stitch(run,w):
                return point(d+run,w,h+.023)
            for k in (-1,1):
                # Flat silk inlays keep the edge of the velvet thin. Cut
                # diamonds fall halfway between the two braid colours.
                for width,half,m in [(.791,.014,GILT),(.671,.008,'Honey silk')]:
                    left,right=width*k-half,width*k+half
                    s.quad(m,stitch(-.161,left),stitch(.132,left),stitch(.132,right),stitch(-.161,right))
                w=.73*k
                s.quad('Honey silk' if j%2 else GILT,stitch(-.119,w),stitch(-.013,w-.039),
                       stitch(.093,w),stitch(-.013,w+.039))
                s.box(GLASS,LOCAL,point(d+.15,1.054*k,h+.019),(.136,.016,.032),turn=turn)
                if j%5==1:
                    s.plank(MOON,LOCAL,point(d-.078,.202*k,h+.025),point(d+.061,0,h+.025),.041,.01)
        for k in (-1.09,1.09):
            s.plank(NIGHT,LOCAL,point(0,k,-.243),point(6.6,k,-3.243),.18,.215)

    for p,q in rails:
        length=hypot(q[0]-p[0],q[2]-p[2])
        def at(t,h): return add(add(p,mul(sub(q,p),t)),(0,h,0))
        for h,m,w,d in [(.166,TEAL,.082,.123),(.236,GILT,.06,.02),(.76,GOLD,.037,.028),
                        (.93,GOLD,.085,.081),(.981,GLASS,.033,.022)]:
            s.plank(m,LOCAL,at(0,h),at(1,h),w,d)
        n=ceil(length/.9)
        for i in range(n+1):
            # A tiny inset keeps clear of the adjoining cap at corners.
            t=(.045+(length-.09)*i/n)/length
            s.box(GOLD,LOCAL,at(t,.438),(.055,1.033,.055))
            if i<n:
                for k in (-1,1):
                    s.plank(GILT,LOCAL,at((i+.5)/n,.766),at((i+.5+k*.43)/n,.491),.025,.024)
                    s.plank(GILT,LOCAL,at((i+.5)/n,.219),at((i+.5+k*.43)/n,.491),.025,.024)

    for i in range(FLIGHTS+1):
        x,z = CORNERS[i%4]
        y=-6-3*i
        a,b=x*5.58/4.5,z*5.58/4.5
        lamp(s,a,y,b)
        lamps.append((a*.955,y+1.54,b*.955,1,.542,.218,4.94,5.5))
        lamps.append((x*.654,y+1.97,z*.654,.228,.752,1,4.61,5.39))
        for r,m in ((.68,GOLD),(.72,GILT),(.788,GOLD)):
            loop(s,LOCAL,m,(x,y+.014,z),r,.014,steps=40)
        # The compass graduations count actual metres descended from the lip.
        X,Z=CORNERS[(i-1)%4] if i else (4.5,4.5)
        u,v=(x-X)/9,(z-Z)/9
        def mark(a,b):
            return x+a*v+b*u,y+.023,z-a*u+b*v
        # Pieced enamel quadrant in the corners. The centre stays quiet
        # around the depth number and the arrow leading to the next flight.
        for k in range(4):
            def leaf(i,r):
                a=tau*(k/4+.125+i/64)
                return mark(r*sin(a),r*cos(a))
            for side,m in ((-1,GOLD),(1,'Honey silk')):
                q=[leaf(0,.886),leaf(0,1.339),leaf(side,1.131)]
                s.tri(m,*(q if side>0 else q[::-1]),(0,0),(.5,1),(1,0))
                q=[leaf(1.415*side,1.057),leaf(1.52*side,1.175),leaf(3.529*side,1.009)]
                s.tri(TEAL,*(q if side>0 else q[::-1]),(0,0),(.5,1),(1,0))
        for j in range(16):
            a=tau*j/16
            s.plank(GLASS if j%4==0 else GILT,LOCAL,mark(.809*sin(a),.809*cos(a)),
                    mark(.893*sin(a),.893*cos(a)),.03,.012)
        segments=('abcdef','bc','abged','abgcd','fgbc','afgcd','afgecd','abc','abcdefg','abcdfg')
        for k,digit in enumerate(f'{6+i*3:02}'):
            nodes=[(-1,1),(1,1),(1,0),(1,-1),(-1,-1),(-1,0)]
            pts=[mark(.34*k-.17+.117*a,.239*b) for a,b in nodes]
            for side in segments[int(digit)]:
                j=ord(side)-97
                s.plank(MOON,LOCAL,pts[j if j<6 else 5],pts[(j+1)%6 if j<6 else 2],.048,.014)
        if i<FLIGHTS:
            X,Z=CORNERS[(i+1)%4]
            for k in (-1,1):
                s.plank(LIT,LOCAL,(x+.11*(X-x)+.021*k*(Z-z),y+.023,z+.11*(Z-z)-.021*k*(X-x)),
                        (x+.128*(X-x),y+.023,z+.128*(Z-z)),.052,.014)
    return s,lamps
