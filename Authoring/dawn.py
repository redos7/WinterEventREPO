"""The Garden of the First Sun. Run with python3 to bake geometry and the shared walking plan.

Starlight's miniature stage craft, here in the shape of a tree made of cloisonné.
Bark in plum and walnut, boughs of jade, pools of amber, a turquoise thread to follow.
Its night light comes from the fruit. The bird brings in the first direct sunlight.
"""
import math
from math import atan2, sin, cos, pi, tau, sqrt, hypot, degrees
import gzip, json, random, struct
from pathlib import Path

root = Path(__file__).resolve().parents[1]
random.seed(125)
rand = random.uniform
pick = random.choice

class V(tuple):
    def __new__(cls, x=0, y=0, z=0):
        return super().__new__(cls, (x, y, z))
    def __add__(a,b): return V(a[0]+b[0],a[1]+b[1],a[2]+b[2])
    def __sub__(a,b): return V(a[0]-b[0],a[1]-b[1],a[2]-b[2])
    def __mul__(a,k): return V(a[0]*k,a[1]*k,a[2]*k)
    def dot(a,b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
    def cross(a,b): return V(a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
    def unit(a): return a*(1/max(1e-8,sqrt(a.dot(a))))
X,Y,Z=V(1,0,0),V(0,1,0),V(0,0,1)
def radial(a): return V(sin(a),0,cos(a))
def mix(a,b,t): return a+(b-a)*t

walk = [V(0,0,-22),V(0,0,-13),V(14,5,-6),V(13,10,10),V(-4,16,16),V(-15,21,3),V(-10,25,-9),V(0,25,-9)]
summit = walk[-1]
buds = walk[1:6]
plan = dict(entry=V(-19.3,-.31,3.5), spawn=walk[0], stand=V(4.15,25,-8.4), exit=V(-3.1,25,-11.65),
            summit=summit, buds=buds, walk=walk, solids=[])
def box(p,w,h,d,yaw=0,pitch=0):
    plan['solids'].append([round(q,5) for q in (*p,w,h,d,degrees(yaw),degrees(pitch))])

bridges=[]
for p in walk[:-1]:
    for i in range(4): box(p-Y*.21,5.18,.42,2.16,i*pi/4)
box(summit-Y*.21,11,.42,8.4)
# Low rails round the viewing balcony. Leave the mouth of the last bridge clear.
for side in (-1,1):
    box(summit+Z*(4.08*side)+Y*.24,10.7,.54,.105)
    box(summit-X*5.28+Z*(2.85*side)+Y*.24,.105,.54,2.48)
box(summit+X*5.28+Y*.24,.105,.54,8.16)
for i,(a,b) in enumerate(zip(walk,walk[1:])):
    v=b-a
    yaw=atan2(v[0],v[2])
    run=hypot(v[0],v[2])-2.46-(5.36 if b==summit else 2.46)
    pitch=-atan2(v[1],run)
    length=hypot(run,v[1])
    side=radial(yaw+pi/2)
    along=radial(yaw)*cos(pitch)-Y*sin(pitch)
    up=along.cross(side)
    p=a+radial(yaw)*2.46
    bridges.append((p,side,up,along,length))
    mid=p+along*(length*.5)
    box(mid-up*.14,3,.28,length+.16,yaw,pitch)
    for k in (-1,1): box(mid+side*(1.45*k)+up*.34,.10,.86,length-.12,yaw,pitch)

(root/'Server/data/dawn.json').write_text(json.dumps(plan,indent=None,separators=(',',':')).replace('],[','],\n[')+'\n')

# Each piece uses one pass: StillLand (wood grain, moving leaves and twelve local lamps),
# StillUnder (the painted sky), HighGlow (view-facing stars and sparks).
def colour(code):
    return V(*(int(code[i:i+2],16)/255 for i in (0,2,4)))
gold,honey,white,jade,blue,night,wood,plum,rose,teal,sage=map(colour,
    'e69a47 ffd279 fff1bd 41d4b3 263956 131b3d 954644 512944 f94355 176572 92efcb'.split())
light=V(-.43,.82,.37)
def byte(t): return max(0,min(255,round(t*255)))
pieces={}
def piece(name):
    global verts,indices,cache,land
    verts,indices,cache=bytearray(),bytearray(),{}
    pieces[name]=(verts,indices)
    land=name[0] not in '*@'
def vertex(p,c,n=Y,kind=0,glow=0,sway=0,phase=0):
    # Colours in the painter's sRGB. StillLand decodes its baked radiance as c*c*2.
    if land:
        # The Windows player blends in gamma space. Keep chromatic fill in
        # the shade and reserve the top fifth of the range for live lamps.
        rgb=V(*(sqrt(.5*max(0, .72*x + .038*x*x)) for x in c))
    elif kind or sway:
        rgb=V(*(x**1.65 for x in c))
    else:
        rgb=V(*(x**1.3 for x in c))
    raw=struct.pack('<fffbbbB4BHBB',*p,*(int(x*127) for x in n),kind,
                    *(byte(x) for x in rgb),byte(glow),round(sway*1000),byte(phase),0)
    i=cache.get(raw)
    if i is None:
        i=cache[raw]=len(cache)
        verts.extend(raw)
    return i
def tri(a,b,c): indices.extend(struct.pack('<III',a,b,c))
def face(a,b,c,d,col,kind=0,glow=0,lit=True):
    n=(b-a).cross(c-a).unit()
    if lit and land and not glow:
        col=col*(.61+.5*max(0,n.dot(light))+.1*max(0,-n[0]))
    def add(p): return vertex(p,col,n,kind,glow)
    i,j,k=add(a),add(b),add(c)
    tri(i,j,k)
    if d is not None: tri(i,k,add(d))
def quad(row,nextrow):
    for a,b,c,d in zip(row,row[1:],nextrow[1:],nextrow):
        tri(a,b,c);tri(a,c,d)
def glowat(p,size,col,flare=0):
    # Low two bits of kind are the four corners of the billboard.
    a,b,c,d=[vertex(p,col,kind=i,glow=flare,sway=size) for i in range(4)]
    tri(a,b,c);tri(a,c,d)
def profile(pos,rings,n=12,kind=0,glow=0,rot=0):
    # rings are (height, radius, colour)
    last=None
    for y,r,c in rings:
        ring=[]
        for i in range(n):
            v=radial(i*tau/n+rot)
            k=1 if glow else .65+.36*max(0,v.dot(light))+.08*sin(i*3.21)
            ring.append(vertex(pos+v*r+Y*y,c*k,v,kind,glow))
        ring.append(ring[0])
        if last: quad(last,ring)
        last=ring
def disc(p,r,c,n=32,glow=0):
    for i in range(n):
        face(p,p+radial(i*tau/n)*r,p+radial((i+1)*tau/n)*r,None,c,glow=glow)
def ring(p,r,w,c,n=36,glow=0,u=X,v=Z):
    def edge(i): return u*sin(tau*i/n)+v*cos(tau*i/n)
    for i in range(n):
        a,b=edge(i),edge(i+1)
        face(p+a*(r-w),p+a*r,p+b*r,p+b*(r-w),c,glow=glow,lit=False)
def bend(pts,radii,c,n=7,kind=0,glow=0,twist=0):
    # Tapering branch, carrying the same facet along its length.
    last=None
    for k,p in enumerate(pts):
        tangent=(pts[min(k+1,len(pts)-1)]-pts[max(k-1,0)]).unit()
        if last is None: axis=Z if abs(tangent[2])<.93 else X
        d=tangent.cross(axis).unit()
        axis=d.cross(tangent)
        row=[]
        for i in range(n):
            a=i*tau/n+k*twist
            ray=axis*cos(a)+d*sin(a)
            shade=1 if glow else .62+.47*max(0,light.dot(ray))+.08*cos(i*3.25)
            row.append(vertex(p+ray*radii[k],c*shade,ray,kind,glow))
        row.append(row[0])
        if last: quad(last,row)
        last=row
def line(a,b,w,c,n=5,glow=0): bend([a,b],[w,w],c,n,glow=glow)
def pod(p,w,h,c,n=8,glow=0):
    profile(p,[(-h,0,c*.51),(-h*.52,.85*w,c*.82),(.13*h,w,c),(.7*h,.69*w,c*1.17),(h,0,c*1.3)],n,glow=glow)
def tile(p,side,up,along,w,h,d,c):
    a,b,e=side*(w/2),up*(h/2),along*(d/2)
    for u,v,t in [(a,e,b),(e,b,a),(b,a,e)]:
        for s in (-1,1):
            q=p+t*s
            face(q-u-v*s,q-u+v*s,q+u+v*s,q+u-v*s,c,1)
def leaf(p,way,w,c,sway=.35,phase=None):
    # A raised central rib, curling to a point, with two different enamel faces.
    side=way.cross(Y).unit()
    if not side.dot(side): side=X
    if phase is None: phase=random.random()
    last=None
    for f,r,b in [(0,0,0),(.43,.98,.33),(.7,.75,.22),(1,0,-.09)]:
        row=[]
        for s in (-1,0,1):
            point=p+way*f+side*(w*r*s)+Y*(w*(b-abs(s)*r*.38))
            tint=c*((.62+.48*f)*(.8 if s==1 else 1 if s==-1 else 1.23))
            row.append(vertex(point,tint,Y,6,0,sway*f,phase))
        if last: quad(last,row)
        last=row
def rosette(p,r,n,col,centre,tilt=.3):
    for i in range(n):
        a=radial(i*tau/n)
        leaf(p,(a+Y*tilt)*r,r*1.35/n,col*(.95+.11*sin(i*13)),.02)
    pod(p+Y*(r*.2),r*.23,r*.21,centre,8,1)

lamps=[]
def lantern(p,s=1):
    # Fine brass ribs and a chain of cut glass below each fruit.
    profile(p,[(y*s,r*s,c) for y,r,c in [(-.33,0,gold),(-.27,.13,plum),(-.24,.105,gold),(-.06,.185,honey),(.095,.17,white),(.24,.075,honey),(.27,.13,gold),(.35,0,plum)]],10,glow=1)
    for i in range(5):
        r=radial(i*tau/5)
        bend([p+(Y*y+r*w)*s for y,w in [(-.26,.1),(-.07,.194),(.09,.18),(.27,.085)]],[.013*s]*4,wood,4)
        side=r.cross(Y)
        for sign in (-1,1):
            at=p+(Y*.071+r*.183)*s
            face(at+r*.012*s,at+(side*.033+Y*.065*sign)*s,at+(Y*.127*sign-r*.045)*s,
                 at+(Y*.065*sign-side*.033)*s,gold,glow=.74)
    profile(p,[(y*s,r*s,c) for y,r,c in [(.239,.098,plum),(.267,.138,gold),(.29,.128,honey),(.31,.072,teal),(.35,.045,jade)]],8)
    lamps.append((p,.84*s,colour('cc6a30')))
def arch(p,side,forward,scale):
    for w,c in [(1.03,wood),(.99,gold),(.94,jade)]:
        pts=[p+(side*(w*x)+Y*(y*w))*scale for x,y in [
            (-1.76,0),(-1.76,1.86),(-1.63,2.45),(-1.32,2.94),(-.78,3.22),
            (-.36,3.41),(0,3.85),(.36,3.41),(.78,3.22),(1.32,2.94),(1.63,2.45),(1.76,1.86),(1.76,0)]]
        bend(pts,[(.14 if w>1 else .046)*scale]*len(pts),c,8,glow=1 if w<1 else 0)
    for k in (-1,1):
        a=p+side*(k*1.78*scale)
        profile(a,[(y*scale,r*scale,c) for y,r,c in [(0,.35,plum),(.08,.35,gold),(.14,.30,honey),(.3,.23,teal),(.58,.15,jade),(.62,.25,gold),(.68,.2,plum)]])
        for j in range(9):
            b=a+Y*((j*.26+.72)*scale)-side*k*max(0,(j-5)*.10)*scale
            leaf(b,(side*(k*(.25+rand(0,.4)))+forward*rand(-.4,.4)+Y*.47)*scale,.15*scale,pick([teal,jade,gold]))
        rosette(a+Y*.66*scale,.42*scale,8,rose,honey)
    line(p+Y*3.62*scale,p+Y*3.1*scale,.012*scale,gold)
    lantern(p+Y*2.95*scale,.92*scale)
    # Serrated gilt crest and hanging turquoise drops. Work on both faces of the gate.
    for s in (-1,1):
        for j in range(7):
            t=j/6
            a=p+(side*s*(.12+t*1.35)+Y*(3.6-.65*t-.116*sin(t*pi)))*scale
            b=a+(side*s*(.14+.43*t)+Y*(.84-.52*t))*scale
            w=(side*s*(1-t*.42)-Y*t*.66)*.15*scale
            m=mix(a,b,.48)
            for f in (-1,1):
                d=forward*f*scale
                q=m+d*.15
                for k,c in [(1,gold),(.81,teal if j%2 else plum),(.48,jade if j%2 else rose)]:
                    q+=d*.009
                    face(q+(a-m)*k,q-w*k,q+(b-m)*k,q+w*k,c,glow=.72)
                pod(q+d*.025,.038*scale,.057*scale,honey,5,1)
        for j in range(3):
            a=p+(side*s*(.77+j*.29)+Y*(3.12-.17*j))*scale
            b=a-Y*(.37+j*.12)*scale
            line(a,b,.009*scale,gold,4,1)
            pod(b,.062*scale,.14*scale,jade,6,1)
            pod(b-Y*.16*scale,.022*scale,.046*scale,white,5,1)
            lamps.append((b,.26*scale,teal))
    for f in (-1,1):
        q=p+(forward*f*.21+Y*3.67)*scale
        ring(q,.202*scale,.035*scale,gold,22,.87,side,Y)
        pod(q,.128*scale,.225*scale,jade,8,1)

piece('Bridges')
for index,(p,side,up,along,length) in enumerate(bridges):
    def at(x,y,z): return p+side*x+up*y+along*z
    count=math.ceil(length/.39)
    for j in range(count):
        d=length/count
        c=mix(wood,plum,rand(.22,.57)) if index%2==0 else mix(teal,blue,rand(.37,.85))
        tile(at(0,-.086,(j+.5)*d),side,up,along,3,.17,d-.009,c)
        for s in (-1,1):
            for x,w in [(1.19,.026),(.94,.009)]:
                a,b=at(x*s,.004,j*d),at(x*s,.004,(j+1)*d)
                face(a-side*w,b-side*w,b+side*w,a+side*w,honey if x<1 else gold,glow=.35)
            # The vine growing up the steps points in the direction of travel.
            if j%3==1:
                f=at(s*.17,.012,(j+.56)*d)
                face(f-side*s*.18+along*.14,f+side*s*.04+along*.07,f+side*s*.22-along*.12,f-side*s*.045, jade if j%6==1 else honey,glow=.84)
            # Brass rivets and a sprig on every other board, in the wood.
            if j%2==0:
                a=at(s*.73,.009,(j+.5)*d)
                face(a-side*.14,a+along*.051,a+side*.14,a-along*.051,gold,glow=.4)
            a=at(s*1.3,.008,(j+.5)*d)
            face(a-side*.033,a+along*.03,a+side*.033,a-along*.03,honey,glow=.6)
    for k in (-1,1):
        x=k*1.455
        tile(at(x,-.22,length/2),side,up,along,.2,.34,length+.1,blue)
        line(at(x,.73,0),at(x,.73,length),.06,gold,7)
        line(at(x,.8,0),at(x,.8,length),.018,honey,5,1)
        cnt=math.ceil(length/1.6)
        for j in range(cnt+1):
            z=j*length/cnt
            foot=at(x,0,z)
            line(foot,at(x,.8,z),.056,plum,6)
            pod(at(x,.83,z),.08,.12,gold,6)
            if j in (0,cnt) or j%3==1: lantern(at(x,1.08,z),.74)
            if j==cnt: continue
            linepts=[at(x,.72-.40*sin(pi*h/10),z+h/10*length/cnt) for h in range(11)]
            bend(linepts,[.018]*11,jade,4,glow=.73)
            for h in range(1,10,2):
                leaf(linepts[h],side*(k*.17)+along*rand(-.17,.17)-Y*rand(.18,.43),.094,pick([teal,jade,sage]))
        for j in range(12):
            a=at(x,-.2,rand(0,length))
            leaf(a,side*(k*rand(.36,1.2))-Y*rand(.25,1.1)+along*rand(-.46,.46),.29,pick([teal,blue,jade]))
    if index in (0,2,4,6):
        arch(p+along*(length*.5),side,along,1 if index else 1.22)

piece('Bowers')
for j,p in enumerate(walk[:-1]):
    profile(p,[(-2,.04,plum),(-1.34,1.23,teal),(-.78,2,blue),(-.62,2.35,gold),(-.50,2.32,plum),(-.28,2.64,teal),(-.20,2.66,honey),(-.07,2.7,plum),(0,2.68,blue)],40,7)
    disc(p,2.68,blue,48)
    for r,w,c in [(2.65,.03,gold),(2.56,.07,jade),(2.41,.024,gold),(1.47,.07,teal),(1.32,.02,honey),(.98,.046,gold)]:
        ring(p+Y*.007,r,w,c,48,.42)
    for i in range(24):
        v=radial(i*tau/24)
        u=v.cross(Y)
        a=p+Y*.008+v*1.56
        face(a,a+v*.41+u*.16,a+v*.79,a+v*.41-u*.16,teal if i%2 else plum,glow=.3)
        if i%2==0: pod(a+v*.43,.045,.024,honey,6,1)
        leaf(p+v*2.3-Y*.52,v*rand(.7,1.5)-Y*rand(.3,1.4),.49,pick([teal,blue,jade]))
        if any(v.dot(V(o[0]-p[0],0,o[2]-p[2]).unit())>.69 for o in walk[max(0,j-1):j+2]):continue
        q=p+v*2.48
        for s in (-1,1): leaf(q,v*.50+Y*rand(.29,.76)+u*s*.32,.23,pick([teal,jade]))
        if i%2: rosette(q,.29,6,rose,gold,.85)
    if j in (0,6):
        arch(p-Z*1.65,X,Z,1.02)
# A fan of petals inlaid in the floor around the calling circle.
for i in range(28):
    tile(summit+Z*((i-13.5)*.30)-Y*.115,X,Y,Z,11,.23,.296,mix(blue,teal,rand(.03,.29)))
for r,w,c in [(3.97,.1,gold),(3.8,.026,honey),(2.27,.07,gold),(1.84,.035,honey),(1.2,.15,teal),(.94,.018,jade)]:
    ring(summit+Y*.009,r,w,c,84,.62)
for i in range(32):
    v=radial(i*tau/32)
    u=v.cross(Y)
    a=summit+Y*.01+v*2.33
    for side,c in [(1,teal),(-1,jade if i%2 else gold)]:
        face(a,a+v*.52+u*.22*side,a+v*1.39,None,c,glow=.25)
    pod(a+v*1.07,.068,.023,honey,6,1)
for s in (-1,1):
    tile(summit+Z*(4.18*s)-Y*.29,X,Y,Z,11,.48,.14,gold)
    for i in range(8):
        q=summit+X*((i-3.5)*1.51)+Z*(s*4.08)
        line(q,q+Y*.52,.049,gold)
        if i in (0,1,6,7):lantern(q+Y*.69,.64)
        if i:line(q+Y*.48,q+Y*.48-X*1.51,.037,gold)
for side in (-1,1):
    for k in range(5):
        x=5.28*side
        if side < 0 and k == 2:continue
        q=summit+X*x+Z*((k-2)*1.63)
        line(q,q+Y*.52,.048,gold)
        pod(q+Y*.52,.085,.12,honey,7,1)
        for s in (-1,1): leaf(q-Y*.24,X*(side*.54)+Z*(s*.35)+Y*.56,.22,jade)
    for end in (-1,1):
        line(summit+X*x+Y*.48+Z*(4.08*end),summit+X*x+Y*.48+Z*((1.63 if side<0 else 0)*end),.037,gold)
for s in (plan['exit'],walk[0],plan['stand']):
    for r,w,c in [(1.03,.034,gold),(.92,.06,jade),(.81,.018,honey)]:ring(s+Y*.018,r,w,c,36,.9)
# Seen from below at the entry, the balcony is a pendant lotus.
profile(summit,[(-.32,4.12,plum),(-.53,3.96,gold),(-.61,3.84,jade),(-1.38,2.34,teal),
                (-1.52,2.36,honey),(-1.74,1.83,plum),(-1.83,1.74,gold),(-2.24,.21,wood)],48)
for j in range(24):
    r=radial(j*tau/24)
    p=summit+r*3.83-Y*.54
    a=summit+r*2.24-Y*1.49
    u=r.cross(Y)*.34
    face(p,mix(p,a,.44)+u-Y*.11,a,mix(p,a,.44)-u-Y*.11,jade if j%2 else gold,glow=.43)
    if j%2==0:
        q=p-Y*(1+.48*cos(j*pi/2))
        line(p,q,.022,gold,5)
        lantern(q,.9)
for s in (-1,1):
    for i in range(9):
        q=summit+X*(1.17*(i-4))+Z*(4.24*s)-Y*.37
        for j in range(2):
            d=Z*s*j*.012
            w=.52-.135*j
            face(q+d-X*w,q+d-Y*w*.28,q+d+X*w,q+d+Y*w*.28,plum if not j else jade,glow=.7)
# Branch supports. In the middle the tree opens a cradle for the egg.
piece('Heartwood')
for i in range(9):
    a=i*tau/9
    pts=[]
    for j in range(30):
        y=j*1.32-14
        r=1.74+.45*sin(j*.28)+.32*sin(j*.63+i)+max(0,4-j)*1.4+max(0,j-25)*.19
        pts.append(radial(a+j*.108)*r+Y*y+X*(1.27*sin(y*.23))*(1-max(0,j-24)/5))
    bend(pts,[1.12+.29*sin(j*.42+i) for j in range(30)],mix(plum,wood,rand(.14,.8)),10,7,twist=.085)
    bend([p+radial(a+j*.108)*1.30 for j,p in enumerate(pts)],[.045]*30,gold,5,glow=.78)
for i,p in enumerate(walk):
    q=V(0,p[1]-9,0)
    pts=[mix(q,p,t)+Y*(-.7-2.4*sin(t*pi))+radial(i)*sin(t*pi) for t in [j/14 for j in range(15)]]
    bend(pts,[1.35-.64*j/14 for j in range(15)],mix(wood,plum,.38),11,7)
    bend([a+Y*.29+radial(i)*(.97-.36*j/14) for j,a in enumerate(pts)],[.115]*15,teal,6)
    for k in range(3,14):
        direction=radial(rand(0,tau))
        leaf(pts[k]+direction*.82,direction*rand(1,2)-Y*rand(.55,1.26),.55,jade if k%2 else teal)
nest=V(0,25,0)
profile(nest,[(-1.8,2.07,wood),(-1.2,2.6,teal),(-.7,3.54,blue),(-.56,3.61,gold),(-.45,3.48,plum),(-.18,3.78,teal),(-.06,3.82,honey),(0,3.67,gold)],56)
disc(nest,3.67,plum,64)
for i in range(36):
    v=radial(i*tau/36)
    leaf(nest+v*2.2-Y*.65,v*2.3+Y*(.7+.63*(i%2)),.52,rose if i%2 else gold)
    leaf(nest+v*2.8-Y*.68,v*2.41-Y*.84,.46,teal if i%2 else jade)
    pod(nest+v*3.65-Y*.34,.17,.22,honey,6,1)
    ringpos=nest+v*3.18
    pod(ringpos,.11,.23,honey,8,1)
    lamps.append((ringpos,.51,colour('d86933')))
for r in (1,1.3,2.6,2.8,3.5):ring(nest+Y*.015,r,.034,honey,72,1)
piece('Canopy')
for i in range(28):
    a=i*2.40
    v=radial(a)
    u=v.cross(Y)
    h=2.3+i*.69
    end=v*rand(5.1,8.3)+Y*h
    # The cradle and the sightline from the calling platform remain unobstructed.
    if h>17 and v[2]<-.25: end-=Y*4
    twig=[end-Y*4.8-v*5.5,end-Y*2.6-v*3.6+u*1.3,end-Y*2.3-v*1.7,end-Y*.86-v*.65,end]
    bend(twig,[.54,.38,.27,.16,.06],wood,8,7)
    for s in [-1,1]:
        q=end+u*s*1.18-Y*rand(.12,1.5)
        bend([twig[2],q-u*s*.7-Y*.43,q],[.16,.085,.028],plum,6)
        for _ in range(24):
            d=radial(rand(0,tau))
            leaf(q+d*rand(0,.75),d*rand(.4,1.32)+Y*rand(-.69,.48),rand(.13,.39),pick([teal,teal,jade,blue,sage]))
        z=q-Y*rand(1.1,2.8)
        line(q,z,.011,gold,4)
        lantern(z,rand(.79,1.67))
    for j in range(34):
        d=radial(rand(0,tau))
        leaf(end+d*rand(0,.85),d*rand(.8,1.48)+Y*rand(-.6,.89),rand(.21,.5),pick([teal,blue,jade,teal]))
    rosette(end+Y*.46,rand(.65,1.3),10,rose if i%3 else honey,honey,.36)
    for j in range(8):
        p=end+radial(rand(0,tau))*rand(.3,1.8)-Y*rand(.1,1)
        pod(p,.12,.16,honey,6,1)
        lamps.append((p,.43,colour('ab5925')))
# Each blossom springs from a different stave on the way up. Flower centres sit just
# outside the walking line so the interacting guest can see the change at arm's length.

for j,p in enumerate(buds):
    off=V(-p[0],0,-p[2]).unit()*1.72
    q=p+off
    h=[.72,.28,1.35,.28,.72][j]
    bend([q,q+Y*h*.5+X*.09,q+Y*h],[.09,.054,.044],jade,8)
    for i in range(9):
        leaf(q+Y*.14,radial(i*tau/9)*.61+Y*rand(.01,.29),.15,pick([teal,jade]))
    profile(q,[(.035,.37,plum),(.094,.35,gold),(.15,.23,teal),(.17,.19,honey)],14)
    ring(p+Y*.012,.82,.045,teal,36,.67)
    for i in range(j+1):
        r=radial((i-j*.5)*.33+atan2(-p[0],-p[2]))
        pod(p+r*.74+Y*.03,.067,.043,honey,7,1)
# A different flower for each note. Gold rims, curved ridges and patterned throats.
for index,code in enumerate(['fb4545','ba64f2','26ded4','f777aa','ff9621','136775']):
    c=colour(code)
    name='Petal'+str(index) if index<5 else 'Sepal'
    piece(name)
    last=None
    for j in range(13):
        t=j/12
        wave=sin(pi*t)
        w=[.244,.29,.171,.273,.2,.24][index]*max(wave,.003)**(.44 if index in (1,3) else .71)
        row=[]
        for i in range(9):
            s=i/4-1
            flute=.024*cos(s*pi*3)*t*t if index in (1,3) else 0
            curve=.09*wave*s*s+flute+.086*wave*wave*sin(index*2.16)
            point=V(w*s,.08+.61*t*t+curve-.15*t,.83*t+.08*wave)
            tint=mix(plum,c,min(1,t*2.1))
            tint=mix(tint,honey,max(.88*t**8, .79*abs(s)**7,.47 if i==4 else 0))
            row.append(vertex(point,tint,Y,6,.46))
        if last: quad(last,row)
        last=row
piece('Heart')
pod(V(0,.19,0),.18,.26,honey,12,1)
for k in range(12):
    p=radial(k*tau/12)*.26+Y*(.37+.12*(k%2))
    line(V(0,.04,0),p,.011,gold,4,1)
    pod(p,.037,.053,white,6,1)
piece('Key')
# The same curved, double-sided quill marks the door and falls from the bird.
def quill(t): return V(.074*sin(t*3.6),t*.76,.06*sin(t*pi))
bend([quill(j/32) for j in range(-8,34)],[.009]*42,honey,6,glow=1)
for s in (-1,1):
    for j in range(34):
        t=j/34
        w=(.012+.152*sin(t*pi)**.78)*s*(.79 if j in (6,21+s,26-s) else 1)
        a=quill(t)
        c=mix(rose,honey,t*t)
        prev=None
        for k in range(6):
            f=k/5
            b=mix(a,quill(t+.16*f),.9)+V(w*f,.047*sin(f*pi),-.036*f*f)
            col=mix(c,white if j%4==0 else gold,f**3)
            if j%6==0 and k<5: col=mix(plum,col,.57)
            row=[vertex(b+Y*dy,col,glow=.94) for dy in (0,.024-.009*f)]
            if prev:quad(prev,row)
            prev=row
for s in (-1,1):
    last=None
    for i,(r,c) in enumerate([(.147,wood),(.138,honey),(.123,plum),(.113,jade),(.095,teal),(.076,gold),(.067,blue),(.048,teal),(0,teal)]):
        o=quill(.727)+Z*(i*.0064)*s
        row=[vertex(o+V(sin(a),cos(a)*1.21,0)*r,c,glow=.94) for a in (k*tau/32 for k in range(33))]
        if last:quad(last,row)
        last=row
    pod(o+V(-.021,.028,.004*s),.013,.021,white,7,1)
piece('*Motes')
for j in range(16):
    glowat(V(.33*sin(j*2.4),.47+.38*cos(j*2.4),.17*sin(j*4)),.031+.015*(j%3),honey,.7)
piece('Wing')
# The guide folds its two wings independently around the body.
for k,(a,b,c) in enumerate([(V(.018,0,0),V(.34,.04,.16),V(.255,.02,-.06)),
                             (V(.018,0,0),V(.23,.024,-.09),V(.118,0,-.246))]):
    m=(a+b+c)*(1/3)
    for j,(r,col) in enumerate([(1,honey),(.88,plum),(.73,rose if k else jade),(.42,honey),(.24,blue)]):
        for s in (-1,1):
            v=m+Y*(j*.0025*s)
            face(v+(a-m)*r,v+(b-m)*r,v+(c-m)*r,None,col,glow=1)
line(V(),V(.11,.09,.134),.006,white,4,1)
pod(V(.11,.09,.134),.015,.017,honey,5,1)
piece('*Pollen')
for i in range(520):
    a=rand(0,tau)
    p=radial(a)*rand(2,22)+Y*rand(-3,33)
    glowat(p,rand(.025,.13),pick([honey,rose,jade]),.83)
piece('*Fireflies')
for i in range(100):
    p=radial(rand(0,tau))*rand(.18,1.1)+Y*rand(-.18,1.1)
    glowat(p,rand(.024,.134),pick([white,honey,rose]),1)
piece('*Halo')
glowat(V(),.94,honey,.33)
piece('*Ember trail')
for i in range(38):
    f=i/38
    glowat(V(.038*sin(f*29),-.11*f+.041*cos(f*29),-f*1.6),.32*(1-f)+.035,mix(honey,rose,f),.75)
piece('*Spark')
glowat(V(),.28,honey,1)
# Mountain islands suspended in the distance, spires, deep bells, amber windows.
piece('Hanging palaces')
for i in range(16):
    a=(i+.53)*tau/16
    at=radial(a)*rand(37,59)+Y*rand(-2,19)
    w=rand(2.5,5.2)
    profile(at,[(-3*w,0,night),(-1.2*w,w*.68,blue),(-.4*w,w,teal),(0,w*.95,blue),(.22,w*.89,jade),(.35,0,blue)],12)
    for k in range(6):
        q=at+radial(k*tau/6)*w*.65
        bend([q,q-Y*rand(2,10)],[.54,.02],blue,6)
        if i%3==0 or k%2:
            h=rand(1.6,4.7)
            for t in range(3):
                profile(q,[(h*(.21*t),h*(.26-.045*t),blue),(h*(.54+t*.24),0,jade)],8)
    if i%3==0:continue
    for k in range(4):
        q=at+(radial(k*tau/3)*w*.57 if k!=3 else V())
        s=w*(.24 if k==3 else rand(.10,.17))
        h=s*rand(3.6,6.1)
        profile(q,[(0,s*1.26,plum),(h*.75,s,blue),(h*.8,s*1.33,gold),(h*.89,s*1.35,teal),(h,s*.72,plum),
                   (h+s*.48,s*1.15,teal),(h+s*1.11,s, jade),(h+s*1.73,s*.26,gold),(h+s*2.9,0,honey)],10)
        for j in range(8):
            r=radial(j*pi/4)
            pod(q+r*s*1.13+Y*h*.59,s*.118,s*.51,honey,5,1)
        pod(q+Y*(h+s*2.55),s*.17,s*.2,honey,6,1)
        profile(q,[(h*.24,s*1.21,teal),(h*.28,s*1.27,gold),(h*.31,s*1.18,honey),
                   (h*.73,s*1.07,wood),(h*.76,s*1.19,gold)],10)
        for j in range(8):
            v=radial((j+.5)*tau/8)
            top=q+v*s*1.16+Y*h*.76
            line(top-Y*h*.48,top,.044*s,gold,4)
            pod(top,.105*s,.23*s,honey,5,1)
    # The roots of the floating islands hang in the air like the roots of
    # the great tree. A handful of them still carry a lamp from the palace.
    profile(at,[(-w*.34,w*1.02,blue),(-w*.28,w*1.05,gold),(-w*.22,w*1.04,plum),(-w*.19,w*1.035,honey)],24)
    for j in range(16):
        v=radial(j*tau/16)
        foot=at+v*rand(.92,1.0)*w
        tip=at+v*rand(.29,.85)*w-Y*rand(1.1,2.6)*w
        bend([foot,mix(foot,tip,.46)+v*.39,tip],[.25*w,.13*w,.01],pick([plum,teal,blue]),5)
        if j%4==0:
            pod(tip,.12,.33,honey,6,1)
            lamps.append((tip,1.32,gold))
        leaf(foot-Y*.1,v*1.42-Y*1.1,.51,teal,0)

piece('*Lantern light')
for p,r,c in lamps: glowat(p,r,c,.14)
# Five paths in the sky, one revealed by each bud. The curve of every path
# traces the centre of a feather with the eye picked out at its high end.
for i in range(5):
    piece('*Vane'+str(i))
    yaw=atan2(buds[i][0],buds[i][2])+.54
    for j in range(80):
        t=j/79
        a=yaw-t*.87
        at=radial(a)*66+Y*(7+19*t+10*sin(2.7*t)+4*i)
        side=(Y*.75+radial(a+pi/2)*.68).unit()
        if j%6==0:
            glowat(at,.84,white,1)
            for s in (-1,1):
                for k in range(1,7):
                    glowat(at+(side*s-radial(a+pi/2)*.43+Y*.54)*k*sqrt(sin(pi*t))*.87,.32,teal if s>0 else gold,.36)
        glowat(at,.47,sage,.33)
    for j in range(26):
        a=j*tau/26
        glowat(at+(side*cos(a)+Y*sin(a))*2.64,.58,honey,.48)
    glowat(at,2.31,jade,1)
# Sky gradients in two translucent shells. The second, slightly smaller shell fades
# up over the first. Both surround all the hanging islands and seal off the estate.
for day in [0,1]:
    piece('@Sunrise' if day else '@Midnight')
    prev=None
    for j in range(57):
        a=(j/56-.5)*pi
        h=sin(a)
        row=[]
        for i in range(113):
            b=i/112*tau
            ray=radial(b)*cos(a)+Y*h
            hor=math.exp(-((h-.046)*5)**2)
            if day:
                c=mix(colour('423882'),colour('d24d68'),max(0,1-abs(h)*2.4)**1.3)
                c=mix(c,colour('ffcf85'),hor*max(0,.48+.51*cos(b)))
            else:
                c=mix(colour('121b4e'),colour('526caa'),max(0,1-abs(h)*1.6)**1.8)
                c=mix(c,colour('763560'),.72*hor)
            if h<-.06: c=mix(c,colour('24305f'),min(1,(-h-.06)*2.6))
            flow=sin(b*3+a*4.5)+.53*sin(b*6+a*7)+.34*sin(a*9-b*7)
            depth=math.exp(-((h-.29-.105*flow)*8)**2)
            c=mix(c,colour('ffb578') if day else colour('4ac2bd'),depth*(.12 if day else .21))
            row.append(vertex(ray*(84-day)+Y*10,c,glow=1))
        if prev:quad(prev,row)
        prev=row
piece('*Stars')
for i in range(1980):
    y=rand(-1,1)
    p=radial(rand(0,tau))*sqrt(1-y*y)+Y*y
    glowat(p*79+Y*10,rand(.064,.29) if i%19 else rand(.34,.82),pick([white,sage,colour('94b0ff')]),1)
piece('@Clouds')
for layer in range(5):
    # A bank of scalloped, nacreous clouds. Edge light breaks over the distant ridges.
    prev=None
    for j in range(14):
        row=[]
        for i in range(241):
            a=i*tau/240
            r=(11+layer*10.6+j*.67)
            q=sin(7*a+layer)+.45*cos(16*a-2*layer)+.22*sin(47*a+layer)
            y=-19+layer*2.47+q*(.4+layer*.42)+sqrt(max(0,42-(j-6.5)**2))*.84
            c=mix(blue,colour('846caa'),(.76+.12*q)*sin(pi*j/13)**2)
            row.append(vertex(radial(a)*r+Y*y,c,glow=1))
        if prev:quad(prev,row)
        prev=row
piece('@Sun')
for r,c in [(11,white),(11.5,honey),(12.3,gold),(14,rose)]:
    ring(V(),r,r if r==11 else .105,c,112,1,X,Y)
for i in range(96):
    a=i*tau/96
    u=X*sin(a)+Y*cos(a)
    v=u.cross(Z)
    face(u*14+v*.15,u*(16 if i%2 else 19),u*14-v*.15,None,honey,glow=1)
piece('*Sun fire')
glowat(V(),29,colour('f36e4a'))
# A pleated double curtain. The strands meet on whole turns so the slowly
# rotating shells never show a seam. Their colour fades before the sunrise.
for layer in range(2):
    piece('@Veil'+str(layer))
    last=None
    for j in range(721):
        a=j*tau/720
        r=63+5*layer+3*sin(7*a+layer)+1.3*cos(17*a)+.6*sin(43*a)
        y=21+9*layer+6*sin(3*a+layer)+4*sin(6*a+1)+1.6*sin(18*a)+.55*cos(39*a)
        size=11+3.4*cos(4*a)+2.1*sin(21*a)
        glow=(.58+.26*sin(5*a)+.16*sin(16*a+layer))*(.78+.22*cos(191*a))*(.77 if layer else 1)
        row=[]
        for t,c,alpha in [(-.28,blue,0),(-.07,jade, .23),(0,sage,.5),(.12,jade,.49),
                          (.34,teal,.37),(.85,colour('5853ac'),.29),(1.4,colour('b662b9'),.24),(2,blue,0)]:
            # Keep the highest folds inside the sky shell through the full heave.
            origin=Y*10
            d=radial(a+.035*t)*(r-t*3)+Y*(y+t*size)-origin
            p=origin+d*min(1,76/sqrt(d.dot(d)))
            row.append(vertex(p,c,glow=glow*alpha))
        if last:quad(last,row)
        last=row
# Each blossom releases a little procession of painted silk lanterns.
piece('Lanterns')
floating=[]
for j in range(11):
    q=V(rand(-4,4),rand(0,6),rand(-4,4))
    s=rand(.63,1.04)
    profile(q,[(y*s,w*s,c) for y,w,c in [(-.31,.154,rose),(-.275,.172,gold),(-.18,.226,honey),
               (.14,.235,white),(.28,.19,gold),(.3,.041,rose)]],8,glow=1)
    for k in range(4):
        d=radial(k*pi/2)
        line(q+d*.18*s-Y*.27*s,q+d*.256*s+Y*.21*s,.011,rose,4,1)
    pod(q-Y*.388*s,.06*s,.19*s,rose,5,1)
    floating.append((q,s))
piece('*Lanterns')
for q,s in floating:glowat(q,s*1.23,colour('e36720'),.18)
# A star inside the summoning circle answers each of the five bells.
piece('Seal')
for i in range(12):
    d=radial(i*tau/12)
    u=d.cross(Y)
    face(d*.06,d*.18+u*.058,d*(.34 if i%3==0 else .26),d*.18-u*.058,honey,glow=1)
pod(V(),.095,.051,jade,8,1)
piece('*Ribbon')
for i in range(76):
    t=i/76
    a=t*11.6
    glowat(V(cos(a),t*1.92,sin(a)),.063+.18*(i%6==0),jade if i%4==0 else honey,1)
piece('*Halo of the sun')
for i in range(64):
    a=tau*i/64
    glowat(radial(a)*.84,.13 if i%4 else .31,honey if i%4 else white,.3 if i%4 else 1)
# A bronze lotus waits where the last feather will settle.
piece('Cradle')
profile(V(),[(0,.67,plum),(.065,.72,gold),(.084,.72,honey),(.155,.65,teal),
             (.18,.61,gold),(.28,.44,plum),(.31,.51,honey),(.32,0,plum)],32)
for i in range(14):
    v=radial(i*tau/14)
    m=v*.59+Y*.38
    u=v.cross(Y)*.16
    q=v*.71+Y*(.48+.19*(i%2))
    base=v*.25+Y*.22
    for sign,c in [(-1,teal),(1,jade)]:
        p=m+u*sign
        face(base,p,q,m+v*.073,c,glow=.42)
        line(p,q,.011,honey,4,1)
    pod(q,.027,.036,honey,6,1)
piece('Drop')
profile(V(),[(-.44,0,teal),(-.14,.22,jade),(0,.26,honey),(.17,.21,jade),(.43,0,white)],10,glow=.82)
for i in range(5):
    p=radial(i*tau/5)
    bend([Y*(-.44),p*.27,p*.226+Y*.17,Y*.43],[.015]*4,gold,5,glow=.92)
ring(V(),.32,.024,honey,44,.92,X,Y*1.62)
ring(V(),.315,.018,gold,44,.92,Z,Y*1.62)
pod(Y*.53,.037,.067,white,6,1)
# Deterministic little-endian mesh stream. All indices reference their own piece.
with open(root/'Mod/Places/dawn.bin','wb') as out, gzip.GzipFile(fileobj=out,mode='wb',compresslevel=6,mtime=0) as f:
    f.write(struct.pack('<I',len(pieces)))
    for name,(v,t) in pieces.items():
        n=name.encode()
        f.write(struct.pack('<III',len(n),len(v)//24,len(t)//4)+n+v+t)
        print(name,len(v)//24,len(t)//12)
