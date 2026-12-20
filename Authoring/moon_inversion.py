"""The antipodes. Eight floating observatories beneath an upside-down village."""
from math import cos, pi, sin, tau, ceil
from places import Shape, add, mul, norm
from owlpost import turned
from pocket_room import Panel, LOCAL, UP, NIGHT, DARK, TEAL, GLASS, MOON, LIT, GOLD, GILT, SNOW, star
from winter_details import tube, egg, loop, cylinder

ISLES = [(0,-11.6),(11.3,-11.6),(11.3,0),(11.3,11.6),
         (0,11.6),(-11.3,11.6),(-11.3,0),(-11.3,-11.6)]
HALF, WALK = 3.2,1.2
HEIGHT, LIP, SEGMENTS = 7.626, -14.8, 40
RADIUS = HEIGHT / 2
# Axis-aligned footprints in the inverted town. Half extents are in X,Z.
OBSTACLES = [(0,-11.05,1.3,1.3,4.86), (11.3,0,2.12,.36,5.16),
             (0,11.6,.25,.25,2.54)] + [(x,z,1.94,1.73,4.46) for x,z in ISLES[1::2]]
AMBER, ICE = (1,.564,.237),(.224,.723,1)
BRASS, BLUE = 'Orbit brass','Grotto ice deep'


def arc(a,x=0,h=0):
    return x,RADIUS-(RADIUS-h)*cos(a),LIP-(RADIUS-h)*sin(a)


def upper_walk():
    """Floor points from the arrival dock around the inverted ring to the return lip."""
    path=[(0,0,-11.6)]+[arc(i*pi/SEGMENTS) for i in range(SEGMENTS+1)]
    path.extend((x,HEIGHT,z) for x,z in [
        (0,-13.42),(2.17,-13.42),(2.17,-11.6),
        (8.77,-11.6),(8.77,-9.32),(11.3,-9.32),
        (11.3,-2.4),(8.73,-2.4),(8.73,2.4),(11.3,2.4),
        (11.3,9.32),(8.77,9.32),(8.77,11.6),
        (2.3,11.6),(2.3,10.5),(-2.3,10.5),(-2.3,11.6),
        (-8.77,11.6),(-8.77,9.32),(-11.3,9.32),
        (-11.3,0),(-11.3,-9.32),(-8.77,-9.32),(-8.77,-11.6),
        (-2.17,-11.6),(-2.17,-13.42),(0,-13.42),(0,LIP)])
    return path


def solid(boxes,f,p,size):
    # All slab and rail frames are cardinal, so store their extents directly.
    xyz = tuple(round(v,4) for v in f.p(p))
    dims = tuple(round(abs(v),4) for v in f.d(size))
    boxes.append((xyz,dims,0,0))


def rail(s,boxes,f,x,z,length):
    """A continuous rail on the exposed edge. The stepping stones are one slab."""
    solid(boxes,f,(x,1.18,z-.063),(length,2.4,.126))
    for h,d,w,m in [(.084,.171,.167,NIGHT),(.179,.044,.166,GOLD),
                    (.381,.043,.071,'Patina'),(1.161,.093,.117,BRASS),(1.217,.023,.092,GLASS)]:
        s.box(m,f,(x,h,z-.069),(length,d,w))
    count = ceil(length/1.44)
    for i in range(count+1):
        u = x+(length-.142)*(i/count-.5)
        s.box(NIGHT,f,(u,.657,z-.069),(.101,1.226,.116),skip=('+y','-y'))
        # Each newel ends in an opal set into a chamfered brass bezel.
        turned(s,f,(u,0,z-.069),[(h,r,r,0,0) for h,r in [
            (1.256,.071),(1.299,.118),(1.328,.118),(1.367,.071),(1.413,.079),(1.473,0)]],
            4,lambda j,r:(BRASS,GILT,'Patina',LIT,MOON if j%2 else LIT)[r],pi/4)
        if i<count:
            # Paired faces keep the gilt diamond panes legible from other islands.
            half = (length-.142)/(2*count)
            for k in (-1,1):
                for j in (-1,1):
                    a,b = (u+half,.389,z-.069),(u+half+j*half*.934,.793,z-.069)
                    c,d = (u+half,1.135,z-.069),(u+half+j*half*.81,.793,z-.069)
                    for q in ((a,b,d),(d,b,c)):
                        s.tri(GILT,*[f.p(v) for v in (q if k==1 else q[::-1])],(0,0),(.5,1),(1,0))


def facet(s,f,top,base,m):
    for i in range(len(top)):
        s.quad(m[i%len(m)],f.p(top[i]),f.p(top[i-1]),f.p(base[i-1]),f.p(base[i]))


def island(s,lamps,boxes,i):
    x,z = ISLES[i]
    f = Panel((x,z),0)
    solid(boxes,f,(0,-.145,0),(2*HALF,.29,2*HALF))
    s.box('Night lake',f,(0,-.101,0),(6.4,.202,6.4))
    s.box(GOLD,f,(0,-.236,0),(6.41,.064,6.41))
    # Faceted roots hang straight down out of the floor.
    def ring(r,h):
        def corner(j):
            a = j*tau/16
            d = r/max(abs(cos(a)),abs(sin(a)))
            return (d*sin(a),h,d*cos(a))
        return [corner(j) for j in range(16)]
    top = ring(3.19,-.263)
    for r,h,paints in [(2.82,-.639,[NIGHT,'Post blue']),(2.781,-.701,[GLASS]),
                       (.732,-1.72,[BLUE,'Aurora blue','Grotto ice'])]:
        foot = ring(r,h)
        facet(s,f,top,foot,paints)
        top = foot
    for j in range(16):
        s.tri(GLASS if j%2 else 'Polar blue',f.p(top[j]),f.p(top[j-1]),f.p((0,-2.73,0)),
              (0,0),(1,0),(.5,1))
    # Clockwork compass rose, picked out in enamel and thin brass.
    colour = ('Aurora blue','Wool','Forest cloth','Plum')[i%4]
    def at(j,r,h):
        a = tau*j/48
        return f.p((r*sin(a),h,r*cos(a)))
    # Brass centre seal with a different cardinal jewel on every island.
    cylinder(s,f,(0,.006,0),UP,.271,.018,GILT,TEAL,24)
    for j in range(8):
        s.tri(GLASS if j==(i+4)%8 else GOLD,at(j*6,.238,.019),at(j*6+2,.08,.019),
              at(j*6-2,.08,.019),(0,0),(.5,1),(1,0))
    for j in range(48):
        for r,t,m in [(2.585,2.63,GILT),(2.356,2.381,GLASS),(.723,.782,BRASS)]:
            s.quad(m,at(j,r,.007),at(j,t,.007),at(j+1,t,.007),at(j+1,r,.007))
        s.tri(LIT if j%3==0 else GOLD,at(j,2.387,.009),at(j-.305,2.554,.009),at(j+.305,2.554,.009),
              (0,0),(.5,1),(1,0))
        if j%3: continue
        for side in (-1,1):
            q = [at(j,.235,.01),at(j,2.203 if j%6==0 else 1.518,.01),at(j+side*1.47,.573,.01)]
            s.tri(colour if side<0 else 'Honey silk',*(q if side>0 else q[::-1]),(0,0),(1,0),(.5,1))
    perimeter(s,boxes,i,False)
    for k in (-1,1):
        lamps.append((*f.p((k*1.46,1.981,1.516*(-1)**i*k)),*(ICE if k<0 else AMBER),4.7,6.415))


def perimeter(s,boxes,i,upper):
    x,z = ISLES[i]
    railing = snow_rail if upper else rail
    for k in range(4):
        edge = UpsideDown(x,HEIGHT,z,90*k) if upper else Panel((x,z),90*k)
        v = edge.d((0,0,1))
        connected = any((a-x)*v[0]+(b-z)*v[2]>11 and abs((a-x)*v[2]-(b-z)*v[0])<.001
                        for a,b in (ISLES[i-1],ISLES[(i+1)%8]))
        if connected or (i==0 and (k==2 or (not upper and k==0))):
            for side in (-1,1):
                railing(s,boxes,edge,side*(HALF+WALK)/2,HALF,HALF-WALK)
        else:
            railing(s,boxes,edge,0,HALF,2*HALF)


def bridge(s,lamps,boxes,a,b):
    """Endpoints are the insides of the openings, not the centres of the islands."""
    x,z = a
    u,v = b
    length = abs(u-x)+abs(v-z)
    f = Panel(((x+u)/2,(z+v)/2),0 if x==u else 90)
    solid(boxes,f,(0,-.103,0),(2*WALK,.206,length))
    s.box(NIGHT,f,(0,-.109,0),(2*WALK,.202,length))
    count = ceil(length/.433)
    for j in range(count):
        d = length*((j+.5)/count-.5)
        s.box('Moonlit ice' if j%3 else 'Grotto ice',f,(0,-.031,d),
              (2.23,.062,length/count-.023),skip=('-y','-x','+x'))
        if not j%3:
            # Compass points on the glass sleepers, with a luminous core.
            for k in (-1,1):
                for sign,m in ((-1,GOLD),(1,'Honey silk')):
                    q=[f.p((x,.004,d+z)) for x,z in [(.096*k,0),(.436*k,0),(.157*k,.056*sign)]]
                    s.tri(m,*(q if sign*k<0 else q[::-1]),(0,0),(1,0),(0,1))
            s.box(MOON,f,(0,.003,d),(.113,.009,.113),turn=45,skip=('-y',))
    for k in (-1,1):
        rail(s,boxes,Panel(f.p((0,0,0))[::2],90*k if x==u else 90+90*k),0,WALK,length)
        for t,w,m in [(.911,.031,GILT),(.992,.021,GLASS)]:
            s.box(m,f,(t*k,.002,0),(w,.01,length))
    lamps.append((*f.p((0,1.871,0)),*ICE,3.318,4.614))


def paths(s,lamps,boxes):
    # The eastern edge of the final stair landing is x=-3.3. The elbow and
    # both links share their full 2.4 m aperture with the adjoining surfaces.
    corner = Panel((0,-4.5),0)
    solid(boxes,corner,(0,-.11,0),(2.4,.22,2.4))
    s.box('Moonlit ice',corner,(0,-.11,0),(2.4,.22,2.4))
    for angle in (0,-90):
        rail(s,boxes,Panel((0,-4.5),angle),0,1.2,2.4)
    bridge(s,lamps,boxes,(-3.3,-4.5),(-1.2,-4.5))
    bridge(s,lamps,boxes,(0,-5.7),(0,-8.4))
    for i,(x,z) in enumerate(ISLES):
        island(s,lamps,boxes,i)
        u,v = ISLES[i-1]
        a,b = norm((u-x,0,v-z))[::2]
        bridge(s,lamps,boxes,(x+HALF*a,z+HALF*b),(u-HALF*a,v-HALF*b))


def inversion():
    s,lamps,boxes = Shape(),[],[]
    paths(s,lamps,boxes)
    half_loop(s,lamps,boxes)
    upper_ring(s,lamps,boxes)
    skyline(s,lamps)
    book_wheel(s,lamps)
    sun_gate(s,lamps)
    endless_steps(s,lamps)
    path = [(x,0,z) for x,z in [(-4.5,-4.5),(0,-4.5),*ISLES,ISLES[0]]]
    return s,lamps,boxes,path


class UpsideDown(Panel):
    """Roll a building about its front axis so the winding stays outward."""
    def __init__(self,x,y,z,angle):
        super().__init__((x,z),angle)
        self.h = y

    def d(self,v):
        return super().d((-v[0],-v[1],v[2]))

    def p(self,v):
        return add((self.at[0],self.h,self.at[1]),self.d(v))


def chevron(s,point,m):
    """A split-tail arrow cut into a flat or curved moving frame."""
    for k in (-1,1):
        q=[point(0,.058),point(k*.267,-.114),point(k*.267,-.034),point(0,.147)]
        s.quad(m,*(q if k<0 else q[::-1]))


def half_loop(s,lamps,boxes):
    """A continuous 180-degree bend. The top of each slab is a chord
    between consecutive points on the same circle as the walking surface.
    Positive pitch turns +Y towards +Z. Forward at the lower lip is -Z.
    """
    da=pi/SEGMENTS
    inset=RADIUS*(1-cos(da/2))
    length=2*RADIUS*sin(da/2)
    # Pick up the glowing trail before the player steps onto the bend.
    for z in (-13.11,-13.65,-14.41):
        chevron(s,lambda x,h:(-x,.025,z-h),GLASS)
    for side in (-1,1):
        chevron(s,lambda x,h:(side*(.71+h),HEIGHT-.009,-13.54+side*x),TEAL)
    for i in range(SEGMENTS):
        a,b=i*da,(i+1)*da
        t=(a+b)/2
        boxes.append((arc(t,0,inset-.10),(2*WALK,.20,length+.006),0,t))
        # Sapphire sky behind the centre of the tread, bordered with ice.
        def strip(m,u,v,h=0):
            s.quad(m,arc(a,u,h),arc(a,v,h),arc(b,v,h),arc(b,u,h))
        strip('Starlit',-.732,.732)
        strip(NIGHT,WALK,-WALK,-.2)
        for k in (-1,1):
            x=k*(WALK-.063)
            boxes.append((arc(t,x,inset+1.18),(.126,2.4,length+.018),0,t))
            for l,r,m in ((.732,.773,GOLD),(.773,1.048,SNOW),(1.048,WALK,BRASS)):
                strip(m,l if k>0 else -r,r if k>0 else -l)
            q=(arc(a,k*WALK),arc(a,k*WALK,-.2),arc(b,k*WALK,-.2),arc(b,k*WALK))
            s.quad(GILT if i%4==0 else NIGHT,*(q if k>0 else q[::-1]))
            # Paired panes of gilt inlay on the glowing edge of the ramp.
            u=k*.909
            s.quad(GILT,arc(a,u,.005),arc(t,u+.042,.005),arc(b,u,.005),arc(t,u-.042,.005))
        if i%4==1:
            chevron(s,lambda x,d:arc(t+d/RADIUS,-x,.014),MOON if i%8==1 else GLASS)
        if i%8==3:
            lamps.append((*arc(t,(-1)**(i//8)*.812,1.48),*(AMBER if i%16==3 else ICE),4.4,4.82))
    # Handrails and footlights follow concentric arcs. Spokes align to
    # the local gravity vector all the way through the vertical section.
    for k in (-1,1):
        x=k*(WALK-.063)
        for h,r,m in [(.086,.071,TEAL),(.157,.018,GLASS),(.573,.024,BRASS),
                      (1.093,.058,GILT),(1.156,.019,MOON),(-.14,.033,GLASS)]:
            u=k*WALK if h<0 else x
            tube(s,LOCAL,m,[arc(j*da,u,h) for j in range(SEGMENTS+1)],r,6)
        for j in range(0,SEGMENTS+1,2):
            a=j*da
            s.log(BRASS,LOCAL,arc(a,x,.04),arc(a,x,1.102),.044,6,GOLD)
            egg(s,LOCAL,LIT,arc(a,x,1.167),(.071,)*3,n=7,h=4)
            if j<SEGMENTS:
                for side in (-1,1):
                    v=arc(a+da*(1+side*.856),x,.573)
                    points=[arc(a+da,x,.183),v,arc(a+da,x,1.061)]
                    tube(s,LOCAL,GILT,points,.018,4)


def snow_rail(s,boxes,f,x,z,length):
    """Lacquer and brass balustrades on the reverse side of the world."""
    solid(boxes,f,(x,1.18,z-.063),(length,2.4,.126))
    for h,d,w,m in ((.102,.191,.138,TEAL),(.212,.033,.119,GILT),(.58,.042,.045,GOLD),
                    (1.065,.094,.132,DARK),(1.129,.039,.119,GILT)):
        s.box(m,f,(x,h,z-.067),(length,d,w))
    count=ceil(length/1.43)
    for i in range(count+1):
        u=x+(length-.128)*(i/count-.5)
        s.box(BRASS,f,(u,.588,z-.067),(.088,1.007,.088),skip=('-y','+y'))
        turned(s,f,(u,1.143,z-.067),[(0,.069,.069,0,0),(.075,.089,.089,0,0),
               (.18,0,0,0,0)],4,lambda j,n:LIT if n else GOLD,pi/4)
        if i<count:
            # Enamel lozenges hang from the centre crosspiece.
            w=(length-.128)/count
            p=(u+w/2,.582,z-.067)
            for k in (-1,1):
                q=[f.p(add(p,v)) for v in ((0,.336,0),(.104,0,0),(0,-.336,0),(-.104,0,0))]
                s.quad(GILT if i%2 else GLASS,*(q if k>0 else q[::-1]))


def upper_ring(s,lamps,boxes):
    for i,(x,z) in enumerate(ISLES):
        f=UpsideDown(x,HEIGHT,z,0)
        solid(boxes,f,(0,-.126,0),(2*HALF,.252,2*HALF))
        s.box(NIGHT,f,(0,-.145,0),(6.4,.206,6.4))
        s.box(GOLD,f,(0,-.227,0),(6.422,.047,6.422))
        s.box(SNOW,f,(0,-.028,0),(6.407,.056,6.407))
        for k in (-1,1):
            for u,w,m in [(2.875,.056,GILT),(2.777,.026,'Patina')]:
                s.box(m,f,(u*k,.001,0),(w,.009,2*u),skip=('-y',))
                s.box(m,f,(0,.001,u*k),(2*u+w,.009,w),skip=('-y',))
        perimeter(s,boxes,i,True)
        # The bridge's local +Z points clockwise to the next snow square.
        u,v=ISLES[(i+1)%len(ISLES)]
        yaw=(-90 if x<u else 90) if z==v else (0 if z<v else 180)
        width=abs(u-x)+abs(v-z)-2*HALF
        bx,bz=(x+u)/2,(z+v)/2
        f=UpsideDown(bx,HEIGHT,bz,yaw)
        solid(boxes,f,(0,-.105,0),(2*WALK,.21,width))
        s.box('Chestnut',f,(0,-.112,0),(2*WALK,.196,width),top=SNOW)
        s.box(GOLD,f,(0,-.19,0),(2.421,.043,width))
        for k in (-1,1):
            snow_rail(s,boxes,UpsideDown(bx,HEIGHT,bz,yaw+90*k),0,WALK,width)
            s.box(GOLD,f,(k*.84,-.005,0),(.062,.021,width))
        count=ceil(width/.41)
        for j in range(count):
            d=((j+.5)/count-.5)*width
            s.box('Peacock velvet' if i%2 else 'Port velvet',f,(0,-.011,d),
                  (1.63,.022,width/count-.009),skip=('-y','-x','+x'))
            if j%4==2:
                chevron(s,lambda x,h:f.p((x,.006,d+h)),LIT)
        lamps.append((*f.p((0,1.844,0)),*AMBER,4.83,5.17))
    for x,z,rx,rz,h in OBSTACLES:
        boxes.append(((x,HEIGHT-h/2,z),(2*rx,h,2*rz),0,0))


def hanging_rock(s,f):
    def contour(r,y):
        return [(r*sin(i*pi/8),y,r*cos(i*pi/8)) for i in range(16)]
    rim = contour(3.01,-.172)
    for r,y,paints in [(3.047,-.193,[SNOW]),(3.14,-.268,[GOLD]),(2.946,-.477,[NIGHT]),
                       (2.91,-.532,[GLASS]),(2.342,-.938,[BLUE,'Patina'])]:
        base = contour(r,y)
        facet(s,f,rim,base,paints)
        rim = base
    for i in range(16):
        s.tri('Grotto ice' if i%2 else 'Grotto ice deep',
              f.p(rim[i]),f.p(rim[i-1]),f.p((0,-2.437,0)),(0,0),(1,0),(.5,1))
    # Spires grow out of the underside, toward the sky above this island.
    for j in range(10):
        a = j*tau/10
        turned(s,f,(1.734*sin(a),-.961,1.734*cos(a)),[
            (-1.371-.344*cos(j*3.14),0,0,.231*sin(a),.231*cos(a)),(-.317,.37,.37,0,0),
            (.072,.481,.481,0,0)],6,lambda i,n: 'Crystal glass' if i%3==0 else 'Grotto ice')


def lanterns(s,f,start,end,drop,count):
    def point(t):
        return add(add(mul(start,1-t),mul(end,t)),(0,-drop*sin(pi*t),0))
    tube(s,f,GOLD,[point(j/count) for j in range(count+1)],.017,5)
    for j in range(1,count):
        x,y,z = point(j/count)
        egg(s,f,(LIT,GLASS,MOON)[j%3],(x,y-.034,z),(.053,.074,.053),n=6,h=3)


def chalet(s,f,colour,clock):
    # Timber-framed houses have glass on all four sides. The cross gables
    # and chimney pots are visible from the next span as well as underneath.
    roof = 2.736
    s.box(colour,f,(0,1.351,0),(3.161,2.702,2.441))
    for y,h,d,m in [(.166,.327,.029,DARK),(.362,.067,.044,GOLD),(1.952,.081,.033,DARK),
                    (2.578,.158,.08,'Chestnut'),(2.682,.082,.113,GOLD)]:
        s.box(m,f,(0,y,0),(3.166+2*d,h,2.445+2*d))
    def pane(x,z,dx,dz,h,w):
        def box(m,u,v,d,width,height):
            s.box(m,f,(x+dx*d-dz*u,h+v,z+dz*d+dx*u),
                  (.078,height,width) if dx else (width,height,.078))
        box(DARK,0,0,.015,w+.176,1.197)
        box(GILT,0,0,.041,w+.088,1.104)
        box('Window glass',0,0,.073,w,.998)
        box(DARK,0,0,.116,.044,1.067)
        box(DARK,0,.167,.117,w+.067,.053)
        box(SNOW,0,-.588,.123,w+.196,.104)
        for k in (-1,1):
            # Split shutters in a second wood, the copper hinges just proud
            # of the frame. The under-window consoles carry the snow sill.
            box('Chestnut',k*(.5*w+.096),0,.077,.104,1.083)
            box(GILT,k*(.5*w+.096),-.339,.118,.121,.058)
            box(GOLD,k*.359*w,-.697,.083,.086,.144)
    for k in (-1,1):
        for j in (-1,1):
            pane(1.582*k,.55*j,k,0,1.197,.612)
            pane(j*1.017,1.222*k,0,k,1.197,.601)
            s.box(DARK,f,(1.542*k,1.354,1.201*j),(.16,2.686,.16))
        s.box(DARK,f,(0,1.036,1.251*k),(.876,2.052,.091))
        s.box('Post green',f,(0,.986,1.306*k),(.728,1.972,.063))
        cylinder(s,f,(0,1.516,k*1.354),(0,0,1),.213,.052,GOLD,LIT,14)
        cylinder(s,f,(.244,.918,k*1.379),(0,0,1),.054,.078,GILT,n=8)
        for j in (-1,1):
            s.plank(GILT,f,(.295*j,.267,1.345*k),(.295*j,1.18,1.345*k),
                    .034,.028,up=(0,0,1))
        star(s,f,(0,.717,1.361*k),.188,GOLD)
        # The gable fan sits behind the fascia and its snowy eaves.
        tri = [(-1.594,2.699,1.231*k),(1.594,2.699,1.231*k),(0,4.015,1.231*k)]
        s.tri(colour,*[f.p(v) for v in (tri if k>0 else tri[::-1])],(0,0),(1,0),(.5,1))
        for j in (-1,1):
            s.plank(DARK,f,(0,4.107,1.256*j),(k*1.768,2.601,1.256*j),.183,.164)
        eave = (k*1.817,roof-.153,0)
        for lift,w,h,m in [(0,3.247,.184,'Roof slate'),(.139,3.331,.112,SNOW)]:
            s.plank(m,f,(0,4.112+lift,0),add(eave,(0,lift,0)),w,h)
        for j in range(9):
            d = .187+.234*(1+cos(j*4.385))
            turned(s,f,(k*1.788,2.612,(j-4)*.354),
                   [(-d,0,0,0,0),(0,.061,.061,0,0)],6,'Icicle')
        lanterns(s,f,(-1.647,2.629,1.468*k),(1.647,2.629,1.468*k),.456,12)
        if clock:
            for z,r,m in [(1.471,.703,GOLD),(1.528,.631,'Vellum')]:
                cylinder(s,f,(0,3.119,k*z),(0,0,1),r,.085,m,n=32)
            for j in range(12):
                def tick(r):
                    return (r*sin(j*tau/12),3.119+r*cos(j*tau/12),k*1.581)
                s.log(NIGHT,f,tick(.491),tick(.583),.027,5,NIGHT)
            for u,v in ((.357,.129),(-.101,.476)):
                s.log(NIGHT,f,(0,3.119,k*1.597),(u,3.119+v,k*1.597),.032,6,NIGHT)
            cylinder(s,f,(0,3.119,k*1.602),(0,0,1),.088,.063,GOLD,'Ruby',10)
        else:
            cylinder(s,f,(0,3.155,1.397*k),(0,0,1),.434,.054,GILT,NIGHT,24)
            star(s,f,(0,3.155,1.475*k),.341,GLASS)
    for y,h,w,m in [(3.794,.964,.357,'Stove brick'),(4.269,.104,.423,DARK),(4.365,.09,.447,SNOW)]:
        s.box(m,f,(.754,y,-.615),(w,h,w))
    # A run of scalloped snow along the ridge ties the two roof pitches together.
    for i in range(7):
        egg(s,f,SNOW,(0,4.238,.442*(i-3)),(.15,.13+.031*cos(i*2),.329),n=8,h=4)
    # Potted firs tucked against the gable leave space to walk on all sides.
    for k in (-1,1):
        for n in range(4):
            r = .224-.043*n
            y = .028+n*.209
            turned(s,f,(1.572*k,0,-1.48*k),[(y,r,r,0,0),(y+.072,r*.891,r*.891,0,0),
                   (y+.394,0,0,0,0)],9,lambda j,n:'Fir tip' if n==0 else SNOW)


def solstice(s,lamps,f):
    # Echo the wrapped parcels in the study. The entire tree, including its
    # light sources, now hangs over four metres tall above the arrival dock.
    from moon_tree import tree, X, Z
    small, lights = Shape(),[]
    tree(small,lights)
    def point(v):
        return f.p(mul(add(v,(-X,-.065,-Z)),1.86))
    for m,part in small.parts.items():
        dest = s.part(m)
        offset = len(dest['v'])
        dest['v'].extend([point(v) for v in part['v']])
        dest['n'].extend([f.d(n) for n in part['n']])
        dest['uv'].extend(part['uv'])
        dest['t'].extend([[offset+i for i in q] for q in part['t']])
    for x,y,z,r,g,b,power,reach in lights:
        lamps.append((*point((x,y,z)),r,g,b,4*power,2*reach))
    # The ornaments descend from a high halo rather than crossing the
    # snowy footpath around the base of the tree.
    loop(s,f,GILT,(0,2.667,0),2.239,.026,steps=48)
    for i in range(12):
        a = tau*i/12
        x,z = 2.239*sin(a),2.239*cos(a)
        h = 3.483+.401*sin(1.83*i)
        s.log(GILT,f,(x,2.663,z),(x,h,z),.012,5,GOLD)
        egg(s,f,'Ruby' if i%2 else GOLD,(x,h,z),(.163,)*3,n=9,h=5)
        star(s,f,(x,h+.283,z),.151,LIT)


def skyline(s,lamps):
    for i,(x,z) in enumerate(ISLES):
        f = UpsideDown(x,HEIGHT,z,0)
        hanging_rock(s,f)
        if i==0: solstice(s,lamps,UpsideDown(x,HEIGHT,OBSTACLES[0][1],0))
        if i%2: chalet(s,f,['Rose siding','Spruce siding','Blue siding','Stove brick'][i//2],i in (1,5))
        for k in (-1,1):
            lamps.append((*f.p((1.492*k,2.479,2.286)),*AMBER,4.57,4.968))
            lamps.append((*f.p((-2.592*k,2.404,-2.07)),*ICE,5.317,5.763))


def book_wheel(s,lamps):
    """A compass rose of open books. The ribbons trail inward to the hub."""
    from moon_abyss import folio
    centre = (11.3,4.866,0)
    for r,w,m in [(1.957,.075,BRASS),(1.849,.021,GLASS),(1.313,.017,GILT),(.746,.049,GOLD)]:
        loop(s,LOCAL,m,centre,r,w,2,48)
    for i in range(12):
        a = i*tau/12
        b = Shape()
        folio(b,-pi/2,0,0,.283,('Wine velvet','Post blue','Forest cloth')[i%3],.067)
        # Rotate a reading surface toward the approach from the south.
        def vector(v):
            x,y,z = v
            return x*cos(a)+z*sin(a),-x*sin(a)+z*cos(a),-y
        origin = add(centre,(1.637*sin(a),1.637*cos(a),-.17))
        for m,p in b.parts.items():
            dest = s.part(m)
            offset = len(dest['v'])
            dest['v'].extend([add(vector(v),origin) for v in p['v']])
            dest['n'].extend([vector(n) for n in p['n']])
            dest['uv'].extend(p['uv'])
            dest['t'].extend([[offset+i for i in q] for q in p['t']])
        s.log(GOLD,LOCAL,add(centre,(.619*sin(a),.619*cos(a),0)),
              add(centre,(1.959*sin(a),1.959*cos(a),0)),.018,5,GILT)
    for k in (-1,1):
        star(s,LOCAL,add(centre,(0,0,.026*k)),.851,MOON)
        s.log(GOLD,LOCAL,(11.3+k*.796,6.658,0),(11.3+k*.796,7.648,0),.028,6,GOLD)
        lamps.append((11.3,4.62,1.68*k,*AMBER,3.95,4.433))


def sun_gate(s,lamps):
    """Two nested eclipses at the lookout, seen through a crown of icy rays."""
    centre = (0,3.331,15.826)
    for z,r,m in [(.26,2.361,GLASS),(.14,2.259,NIGHT),(.02,2.021,'Starlit')]:
        cylinder(s,LOCAL,add(centre,(0,0,z)),(0,0,1),r,.106,m,n=64)
    for z,r,w,m in [(-.069,2.192,.038,GOLD),(-.084,1.819,.042,GOLD),(-.189,1.638,.026,GLASS),
                    (-.269,1.037,.022,GILT),(-.441,.812,.035,LIT)]:
        loop(s,LOCAL,m,add(centre,(0,0,z)),r,w,2,60)
    for i in range(64):
        def ray(j,r,z):
            a = j*tau/64
            return add(centre,(r*sin(a),r*cos(a),z))
        # Small tick marks on the bezel and diamonds between the grooves.
        s.log(GILT,LOCAL,ray(i,1.96,-.093),ray(i,2.129,-.093),.014,5,GOLD)
        for side in (-1,1):
            for r,t,u,z,m in [(.814,1.513,1.14,-.48,LIT),(2.365,2.791+(i%4==0)*.465,2.663,.176,GLASS)]:
                a,b,c = ray(i,r,z),ray(i,t,z),ray(i+.43*side,u,z-.081)
                s.tri(m if side>0 else BRASS,a,b if side>0 else c,c if side>0 else b,(0,0),(.5,1),(1,0))
        if i%8==0:
            egg(s,LOCAL,'Celestial',ray(i,1.679,-.212),(.107,)*3,n=9,h=5)
    egg(s,LOCAL,'Celestial',add(centre,(0,0,-.397)),(.711,.711,.38),n=28,h=13)
    star(s,LOCAL,add(centre,(0,0,-.821)),.539,MOON)
    lamps.append((0,3.477,14.217,*AMBER,3.11,4.077))
    # Suspended temple bells over the viewing deck, open beneath.
    f = Panel(ISLES[4],0)
    cylinder(s,f,(0,6.211,0),UP,.162,2.84,BRASS,n=12)
    for h in (5.1,6.643,7.47):
        cylinder(s,f,(0,h,0),UP,.231,.131,GILT,n=12)
    loop(s,f,GOLD,(0,4.955,0),2.224,.056,steps=48)
    for i in range(8):
        a = i*tau/8
        x,z = 2.224*sin(a),2.224*cos(a)
        y = 3.642-.407*cos(3*a)
        s.log(BRASS,f,(0,4.955,0),(x,4.955,z),.036,6,GOLD)
        s.log(GOLD,f,(x,4.955,z),(x,y+.813,z),.031,6,GOLD)
        turned(s,f,(x,y,z),[(h,r,r,0,0) for h,r in [(0,.449),(.082,.438),(.226,.328),
               (.596,.26),(.754,.18),(.838,0)]],12,lambda j,k:GOLD if k%3==0 else 'Patina')
        # The viewer stands underneath. Give each casting an actual inner
        # bell, rolled lip and gold fillet below its shoulder.
        turned(s,f,(x,y,z),[(h,r,r,0,0) for h,r in [
               (.742,0),(.552,.219),(.187,.302),(.004,.407),(0,.449)]],
               12,lambda j,k:(BRASS,'Warm copper','Patina',GILT)[k])
        turned(s,f,(x,y,z),[(h,r,r,0,0) for h,r in [
               (.374,.312),(.412,.296),(.469,.302),(.484,.285)]],12,
               lambda j,k: GILT if k!=1 else NIGHT)
        loop(s,f,GILT,(x,y,z),.438,.025,steps=16)
        cylinder(s,f,(x,y+.236,z),UP,.027,.573,GOLD,n=6)
        egg(s,f,LIT,(x,y-.121,z),(.116,)*3,n=7,h=4)


def endless_steps(s,lamps):
    """One continuous half-twisted flight. Walking surfaces stay below the sculpture."""
    x = -11.3
    count = 68
    for i in range(count):
        t = tau*i/count
        def at(u,v,w=0):
            a = t+u*tau/count
            r = 2.202+v*cos(.5*a)-w*sin(.5*a)
            return (x+r*sin(a),RADIUS+.674*sin(a*2)+v*sin(.5*a)+w*cos(.5*a),r*cos(a))
        for k in (-1,1):
            # One silk face, one blue velvet face, and gilt lips on both ends.
            q = [at(a,b,.048*k) for a,b in [(-.463,-.52),(-.463,.52),(.463,.52),(.463,-.52)]]
            s.quad('Wine velvet' if k>0 else 'Post blue',*(q if k>0 else q[::-1]))
            q=[at(a,k*.52,w) for a,w in [(-.463,-.048),(.463,-.048),(.463,.048),(-.463,.048)]]
            s.quad(GILT,*(q if k>0 else q[::-1]))
            for u in (-1,1):
                q = [at(u*.463,b*k,w*k) for b,w in [(.52,-.048),(.52,.048),(0,.048),(0,-.048)]]
                s.quad(GOLD,*(q if u<0 else q[::-1]))
            s.log(GLASS,LOCAL,at(-.50,.508*k),at(.50,.508*k),.029,5,GLASS)
    for i,m in enumerate(('Polar blue','Celestial','Planet vermilion')):
        a = i*tau/3
        p = x+1.17*sin(a),RADIUS+.691*cos(2*a),1.17*cos(a)
        egg(s,LOCAL,m,p,(.267,)*3,n=13,h=7)
        tube(s,LOCAL,GILT,[add(p,(.46*cos(t*tau/24),.147*sin(t*tau/24),.427*sin(t*tau/24)))
                           for t in range(24)],.018,5,True)
    star(s,LOCAL,(x,RADIUS,0),1.038,MOON)
    lamps.append((x,4.372,.218,*ICE,5.41,4.93))
