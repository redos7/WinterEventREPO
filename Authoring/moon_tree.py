"""The little brass-trimmed fir in the winter library's western corner."""
from math import cos, sin, pi, tau
from routes import WorldFrame
from owlpost import turned, GOLD, LIT, DARK
from winter_details import cylinder, tube, egg

X, Z = -2.77, 6.97
F = WorldFrame((0,0),0)
GILT = 'Gilt'


def floor(x):
    return .015+.063*max(0, -x-7*6/22)


def parcel(s,x,z,yaw,w,h,d,cloth,ribbon):
    # Follow the grade of the last five boards, including the bottom corners.
    class Parcel(WorldFrame):
        def p(self,v):
            u,y,q = self.d(v)
            return x+u,floor(x+u)+y,z+q
    f = Parcel((0,0),yaw)
    s.box(cloth,f,(0,h*.5,0),(w,h,d))
    s.box(cloth,f,(0,h-.015,0),(w+.01,.03,d+.01))
    s.box(ribbon,f,(0,h*.5+.002,0),(.041,h+.004,d+.018))
    s.box(ribbon,f,(0,h*.5+.003,0),(w+.018,h+.006,.04))
    for k in (-1,1):
        tube(s,f,ribbon,[(0,h+.014,0),(.042*k,h+.054,.012),(.072*k,h+.056,.015),
                        (.082*k,h+.035,0),(.058*k,h+.018,-.014),(0,h+.016,0)],.012,5)
    egg(s,f,ribbon,(0,h+.029,0),(.024,.021,.021),n=7,h=4)


def crown(s):
    # Point the folded star towards the room's centre rather than along a wall.
    def vertex(i,scale=1,depth=0):
        r = (.175 if i%2==0 else .081)*scale
        a = i*tau/10
        return X+.8*r*sin(a)+.6*depth, 2.214+r*cos(a), Z+.6*r*sin(a)-.8*depth
    for k in (-1,1):
        for i in range(10):
            j = i+k
            a,b = vertex(i,.87,.009*k),vertex(j,.87,.009*k)
            s.quad(GOLD,vertex(i),vertex(j),b,a)
            s.tri(LIT if i%2 else GILT,vertex(i,0,.064*k),a,b,(.5,1),(0,0),(1,0))
    cylinder(s,F,(X,2.072,Z),(0,1,0),.019,.191,GOLD,n=8)


def boughs(s,j,h,r,count):
    phase = .43*j
    def point(i,scale,y,sag):
        a = phase+pi*i/count
        radius = r*scale*(1-.193*(i%2)+.037*cos(3*a))
        return X+radius*cos(a),h+y+.022*sin(5*a)+sag*(i%2),Z+radius*sin(a)
    # Each drooping point has a dark underside, a lighter raised ridge, then
    # a second spray above it. Phase shifts keep successive tiers interleaved.
    profile = [(.134,.095,0),(1,0,.084),(.794,.142,.054),
               (.893,.111,.065),(.587,.23,.047),(.067,.408,.008)]
    for n,(a,b) in enumerate(zip(profile,profile[1:])):
        for i in range(2*count):
            m = ('Spruce shadow','Fir tip','Night pine','Evergreen','Post green')[n]
            if n==3 and (i+j)%3==1: m='Fir tip'
            p,q,u,v = point(i,*a),point(i,*b),point(i+1,*b),point(i+1,*a)
            s.tri(m,p,q,u,(0,0),(1,0),(1,1))
            s.tri(m,p,u,v,(0,0),(1,1),(0,1))
    if j==5: return
    swags = 6-j//2
    def cord(t):
        a = phase+tau*t
        dip = .5-.5*cos(swags*tau*t)
        d = r*(.744+.153*dip)+.021
        return X+d*cos(a),h+.204-.103*dip,Z+d*sin(a)
    # A radial section returns to the same orientation after a full turn.
    def wire(i,k):
        t = i/(6*swags)
        a,b = phase+tau*t,tau*k/5
        x,y,z = cord(t)
        return x+.011*cos(b)*cos(a),y+.011*sin(b),z+.011*cos(b)*sin(a)
    for i in range(6*swags):
        for k in range(5):
            s.quad(GILT,wire(i,k),wire(i,k+1),wire(i+1,k+1),wire(i+1,k))
    for i in range(2*swags):
        x,y,z = cord(i/(2*swags))
        if i%2==0:
            egg(s,F,LIT if i%3 else 'Moon enamel',(x,y,z),(.026,.036,.026),n=6,h=3)
        else:
            m = ('Ruby','Celestial','Aurora blue','Cranberry')[(j+i//2)%4]
            cylinder(s,F,(x,y-.016,z),(0,1,0),.019,.034,GOLD,n=5)
            egg(s,F,m,(x,y-.077,z),(.052,.061,.052),n=8,h=4)


def tree(s, lamps):
    base = floor(X)
    cylinder(s,F,(X,base+.295,Z),(0,1,0),.078,.561,DARK,n=10)
    rings = [(0,.161),(.033,.18),(.168,.222),(.197,.236),(.218,.225),(.218,0)]
    turned(s,F,(X,base-.012,Z),[(h,r,r,0,0) for h,r in rings],14,
           lambda i,j: (GOLD,'Chestnut' if i%2 else DARK,'Patina',GOLD,DARK)[j])
    for j,r in enumerate((.546,.477,.405,.329,.25,.169)):
        boughs(s,j,.437+j*.239,r,12-j)
    crown(s)
    parcel(s,-3.053,6.543, 13,.283,.188,.257,'Wine velvet',GILT)
    parcel(s,-2.715,6.422, -8,.264,.229,.241,'Post blue','Soft gold')
    parcel(s,-2.387,6.655, 11,.303,.171,.276,'Ivory','Ribbon')
    parcel(s,-2.355,7.009,-14,.234,.284,.233,'Cranberry',GILT)
    lamps.extend([(-2.575,2.222,6.695,1,.701,.316,1.37,2.292),
                  (-2.326,1.061,6.311,1,.577,.254,1.58,2.167)])
