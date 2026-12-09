"""Snow lying about the grounds, and the bank the express runs on (Python 3, nothing else needed).

    python3 Authoring/snow_grounds.py [--plan PREFIX]

Writes Mod/Grounds/terrain.json, which Mod/Grounds.cs draws and collides with:
  - drifts banked against the walls and fences, tails of snow in the lee of the trees, and low mounds over the
    fields, so that the snow lies the way snow lies and the ground is nowhere a table top;
  - the embankment: a shoulder either side of the line and a smooth slope down to the fields, in place of the
    retaining walls of the estate model (Grounds.cs takes those out); it runs down under the trestle at both ends;
  - a gallery either side of the trestle under the ice arcade, so that its arches and crystals stand on something
    (the snow shed's inner posts and the bell crossing's masts stand on the shoulders).
The server collides with the very same triangles: Server/export_map.py copies every part marked collide into
Server/data/cabaret.json, so run python3 Server/export_map.py . --props-only afterwards.
Trees whose trunks the bank would bury are stood elsewhere by Authoring/bank_trees.py (see there for the order to run them).
The estate model itself is not touched: its hash is the map's identity, and clients and the server compare it.
Measure: the map's own, x east, y up, z north (scenic_line.py has x, north, height).
With --plan PREFIX it also writes PREFIX-drifts.pgm (the snow's height seen from above) to look at.
"""
import json,math,pathlib,random,struct,sys
HERE=pathlib.Path(__file__).resolve().parent;ROOT=HERE.parent;sys.path.insert(0,str(HERE))
from scenic_line import POINTS

layout=json.loads((ROOT/'Mod/Grounds/layout.json').read_text())
cab=json.loads((ROOT/'Server/data/cabaret.json').read_text())
PLAIN=layout['ground']
N=len(POINTS)
def smooth(a,b,x):
    t=min(1.,max(0.,(x-a)/(b-a)));return t*t*(3-2*t)
def hashed(i,seed):
    v=(i*374761393+seed*668265263)&0xffffffff;v=((v^(v>>13))*1274126177)&0xffffffff;return (v^(v>>16))/4294967296
def wobble(x,seed):
    """Smooth noise along a line, 0..1, about one bump a unit."""
    i=math.floor(x);f=x-i;f=f*f*(3-2*f);return hashed(i,seed)*(1-f)+hashed(i+1,seed)*f

# ---- the line
def frame(i):
    x,y,z=POINTS[i%N];a,b=POINTS[(i-1)%N],POINTS[(i+1)%N]
    dx,dy=b[0]-a[0],b[1]-a[1];L=math.hypot(dx,dy)
    return x,y,z,-dy/L,dx/L,dx/L,dy/L
def at(i,off,y):
    """A point beside the line (as scenic_line.at: positive offsets are outside the loop), in the map's measure."""
    x,n,_,ox,on,_,_=frame(i);return (x+ox*off,y,n+on*off)
TRESTLE=(7*16,13*16)        # the timber trestle of scenic_line.build; retaining walls everywhere else
ROAD=(-2.75,1.56)           # the road deck's edges
SHOULDER=3.9                # where the shoulders end: the shed's posts (3.53) and the bell masts (3.6) stand on them
GALLERY=(163,187,4.4)       # samples, and how far out: the ice arcade (167..182) stands 3.55 out, its crystals to 4.0
YARD=(13.5,-53.,33.5,-14.)  # the express yard: a gravel floor level with the line

# ---- what must stay clear of drifts
floors=[c for c in cab['colliders'] if c.get('name') in ('Floor','Wing floor','Courtyard floor')]
def rect(c,grow=0.):
    x,_,z=c['center'];w,_,d=c['size'];return (x-w/2-grow,z-d/2-grow,x+w/2+grow,z+d/2+grow)
inside_rects=[rect(c,-.12) for c in floors]
RADIUS={'Bench':.95,'LogSeat':1.4,'Campfire':2.2,'MarketStall':4.5,'FreightPile':2.0,'LuggageCart':1.6,'Signpost':.9,'Sled':1.2,'Sleigh':2.2,'FirewoodStack':1.6,'SnowmanTall':1.6,'SnowmanSmall':1.4}
# Small things the snow may bank against (2.25): how far round them it stays clear, how high it lies, how long its tail.
SMALL={'Sled':(.75,.22,2.6),'Sleigh':(1.5,.34,4.),'Signpost':(.3,.2,2.),'FirewoodStack':(.8,.3,2.8)}
circles=[(p['at'][0],p['at'][1],(SMALL[p['model']][0] if p['model'] in SMALL else RADIUS.get(p['model'],1.5))*p.get('scale',1)) for p in layout['props']]
circles+=[(x,z,.3) for x,z in layout['lamps']]
# (the embankment keeps clear of things by the radii it always had: its shape is the one the line was laid on)
bank_clear=[(p['at'][0],p['at'][1],dict(RADIUS,Bench=1.5).get(p['model'],1.5)*p.get('scale',1)) for p in layout['props']]+[(x,z,.7) for x,z in layout['lamps']]
# Where the tests set people down, the snowmen's own field, and where the snowfall's tests look for open snow.
circles+=[(36.3,-23.6,4.),(17.3,-26.,4.),(-2.,-46.6,3.5),(-12.5,25.,3.),(27.4,-18.6,3.),(-40.,-22.,2.),(-8.,32.,2.),(18.,-57.,2.)]
# Moraine rocks (scenic_line.scenery).
circles+=[(x,z,5.5) for x,z in [(-48,-42),(-53,-35),(-30,-70),(15,36),(46,16),(-18,35)]]
# (and the strip of bare plain west of the trestle that the server's tests walk and jump on: world.rs stock_feel)
rects=[rect(c,.15) for c in floors]+[(33.5,-34.,42.5,-18.),(-42.5,-51.,-37.5,-26.)]
POND=layout['pond']
def pond_f(x,z):return math.hypot((x-POND['at'][0])/(POND['rx']*1.07),(z-POND['at'][1])/(POND['rz']*1.07))
CREEK=[(-65+i*.99,-29+3.4*math.sin(i*.13)+.035*i) for i in range(50)]

# ---- the grid the drifts are drawn on
G=.3;X0,Z0,X1,Z1=-46.,-70.,49.,33.
NX=int(round((X1-X0)/G))+1;NZ=int(round((Z1-Z0)/G))+1
def cells(x0,z0,x1,z1):
    i0=max(0,int(math.floor((x0-X0)/G)));i1=min(NX-1,int(math.ceil((x1-X0)/G)))
    j0=max(0,int(math.floor((z0-Z0)/G)));j1=min(NZ-1,int(math.ceil((z1-Z0)/G)))
    for j in range(j0,j1+1):
        z=Z0+j*G
        for i in range(i0,i1+1):yield j*NX+i,X0+i*G,z
mask=[1.]*(NX*NZ);acc=[0.]*(NX*NZ);track=[(99.,0)]*(NX*NZ)
def seg_dist(px,pz,a,b):
    dx,dz=b[0]-a[0],b[1]-a[1];L2=dx*dx+dz*dz or 1e-9;t=max(0.,min(1.,((px-a[0])*dx+(pz-a[1])*dz)/L2))
    return math.hypot(px-a[0]-t*dx,pz-a[1]-t*dz),t
for i in range(N):
    a=(POINTS[i][0],POINTS[i][1]);b=(POINTS[(i+1)%N][0],POINTS[(i+1)%N][1]);R=14.
    for k,x,z in cells(min(a[0],b[0])-R,min(a[1],b[1])-R,max(a[0],b[0])+R,max(a[1],b[1])+R):
        d,t=seg_dist(x,z,a,b)
        if d<track[k][0]:track[k]=(d,i if t<.5 else (i+1)%N)
# (round a bench the snow is cleared back further and falls away gently, a scoop not a pit: 2.25)
FALL={(p['at'][0],p['at'][1]):3. for p in layout['props'] if p['model']=='Bench'}
for cx,cz,r in circles:
    f=FALL.get((cx,cz),1.5)
    for k,x,z in cells(cx-r-f,cz-r-f,cx+r+f,cz+r+f):mask[k]=min(mask[k],smooth(r,r+f,math.hypot(x-cx,z-cz)))
for x0,z0,x1,z1 in rects:
    for k,x,z in cells(x0-1,z0-1,x1+1,z1+1):
        out=max(x0-x,x-x1,z0-z,z-z1);mask[k]=min(mask[k],smooth(0,.6,out))
# The express yard's floor stands a step over the plain: the snow is banked up against its edge (2.25), so that its top
# meets the yard's (no ditch at its foot), and nothing lies on the yard itself.
for k,x,z in cells(YARD[0]-.3,YARD[1]-.3,YARD[2]+.3,YARD[3]+.3):
    if YARD[0]-.02<=x<=YARD[2]+.02 and YARD[1]-.02<=z<=YARD[3]+.02:mask[k]=0.
for k,x,z in cells(POND['at'][0]-20,POND['at'][1]-12,POND['at'][0]+20,POND['at'][1]+12):mask[k]=min(mask[k],smooth(1.45,1.8,pond_f(x,z)))
for a,b in zip(CREEK,CREEK[1:]):
    for k,x,z in cells(min(a[0],b[0])-5,min(a[1],b[1])-5,max(a[0],b[0])+5,max(a[1],b[1])+5):mask[k]=min(mask[k],smooth(3.,4.5,seg_dist(x,z,a,b)[0]))
indoors=[False]*(NX*NZ)
for x0,z0,x1,z1 in inside_rects:
    for k,x,z in cells(x0,z0,x1,z1):
        if x0<=x<=x1 and z0<=z<=z1:indoors[k]=True

# ---- the embankment's reach either side (needed before the fields: nothing else lies on it)
def blocked(x,z):
    """Whether something stands here that a slope must not bury."""
    if any(x0<=x<=x1 and z0<=z<=z1 for x0,z0,x1,z1 in [rect(c,.2) for c in floors]):return True
    if any(math.hypot(x-cx,z-cz)<r*.55 for cx,cz,r in bank_clear):return True
    return pond_f(x,z)<1.4
def section(i):
    """None where there is no bank (the yard, the trestle); otherwise how high its top is and how far it reaches."""
    x,n,z,ox,on,_,_=frame(i)
    if YARD[0]-.3<=x<=YARD[2]+.3 and YARD[1]-.3<=n<=YARD[3]+.3:return None
    lo,hi=TRESTLE;ramp=8
    if lo+ramp<=i<hi-ramp:return None
    f=1. if not lo<=i<hi else (1-(i-lo+1)/(ramp+1) if i<lo+ramp else 1-(hi-i)/(ramp+1))
    top=PLAIN+(z-PLAIN)*f
    return top
tops=[section(i) for i in range(N)]
# Full shoulders where something stands on them: the snow shed's posts and the bell crossing's masts.
FULL=[(73,98),(236,260)]
reach=[[0.,0.] for _ in range(N)];shoulder=[[SHOULDER,SHOULDER] for _ in range(N)];warnings=[]
for i in range(N):
    if tops[i] is None:continue
    h=tops[i]-PLAIN;want=max(.8,1.8*h);full=any(a<=i<b for a,b in FULL)
    for s,(side,edge) in enumerate(((-1,-ROAD[0]),(1,ROAD[1]))):
        sw=SHOULDER-edge;clear=sw+want
        for step in range(1,int((sw+want+1.5)/.25)+1):
            d=step*.25;p=at(i,side*(edge+d),0)
            if blocked(p[0],p[2]):clear=d-.45;break
        got=want
        if sw+want>clear:
            got=max(h*.9,clear-sw)
            if not full and sw+got>clear:sw=max(.35,clear-got)
            if sw+got>clear+.05 and h>.5:warnings.append((i,side,round(h,2),round(clear,2)))
        reach[i][s]=got;shoulder[i][s]=edge+sw
# Smoothed along the line (never further out than a sample allows), and not quite the same everywhere.
smoothed=[[0.,0.] for _ in range(N)]
for i in range(N):
    if tops[i] is None:continue
    for s in (0,1):
        near=[reach[(i+k)%N][s] for k in range(-4,5) if tops[(i+k)%N] is not None]
        avg=sum(near)/len(near);lim=min(reach[(i+k)%N][s] for k in range(-1,2) if tops[(i+k)%N] is not None)
        smoothed[i][s]=min(lim,avg)*(1+.14*(wobble(i*.11,17+s)-.5))
reach=smoothed
for s in (0,1):
    shoulder=[[min(shoulder[(i+k)%N][q] for k in range(-2,3)) if q==s else shoulder[i][q] for q in (0,1)] for i in range(N)]

# ---- drifts (2.25): snow the wind has laid
# One wind off the north-west (WIND is where it blows to). Against a solid wall it lays a drift on the windward face,
# kept off the wall by a scoured moat, with a gentle slope out into the wind and a steeper face toward the moat; behind
# a wall (in its lee) the snow piles high against the wall and runs out downwind in a long tail that ends in a steep
# slip face. A rail fence lets the wind through: low snow on both sides of it, and a drift a little way off in its lee.
# Trees: a low horseshoe upwind of the trunk, a well round it, and a teardrop tail downwind. The open fields lie
# smooth, with only broad, low swells running across the wind. Every height wanders along its length (two scales of
# smooth noise), so no two drifts are alike. Heights combine as a soft maximum (overlapping drifts merge, not stack).
WIND=(.8,-.6);SINK=.03
def add(k,h):
    if h>0:acc[k]+=h**4
def sstep(t):
    t=min(1.,max(0.,t));return t*t*(3-2*t)
def noise2(x,z,seed):
    """Smooth value noise in the plane, 0..1, a bump about every unit."""
    i,j=math.floor(x),math.floor(z);fx,fz=x-i,z-j;fx=fx*fx*(3-2*fx);fz=fz*fz*(3-2*fz)
    h=lambda a,b:hashed(a*7919+b*104729,seed)
    return (h(i,j)*(1-fx)+h(i+1,j)*fx)*(1-fz)+(h(i,j+1)*(1-fx)+h(i+1,j+1)*fx)*fz
def wander(s,seed):
    """Along a drift: 0.6..1.4, two scales."""
    return .6+.55*wobble(s/3.1,seed)+.25*wobble(s/1.1,seed+3)
def windward_profile(d,hc,moat,face,tail):
    """Height at distance d out from a wall whose face the wind strikes."""
    if d<moat:return hc*.10*sstep(d/moat)
    if d<moat+face:return hc*(.10+.90*sstep((d-moat)/face))
    t=(d-moat-face)/tail;return hc*(1-t)**1.6 if t<1 else 0.
def lee_profile(d,hl,gap,plateau,tail,slip):
    """Height at distance d downwind of a wall the wind passes over."""
    if d<gap:return hl*(.55+.45*sstep(d/gap))
    if d<gap+plateau:return hl*(1-.12*(d-gap)/plateau)
    if d<gap+plateau+tail:return hl*(.88-.38*sstep((d-gap-plateau)/tail))
    t=(d-gap-plateau-tail)/slip;return hl*.50*(1-sstep(t)) if t<1 else 0.
def wall(a,b,out,H,seed,kind='wall'):
    """Snow laid by the wind on the side `out` of a wall from a to b, H metres high."""
    L=math.dist(a,b);ux,uz=(b[0]-a[0])/L,(b[1]-a[1])/L;nx,nz=out
    facing=nx*WIND[0]+nz*WIND[1]          # <0: the wind strikes this face; >0: this face is in the lee
    reach=9. if kind=='wall' else 6.
    for k,x,z in cells(min(a[0],b[0])-reach,min(a[1],b[1])-reach,max(a[0],b[0])+reach,max(a[1],b[1])+reach):
        s=(x-a[0])*ux+(z-a[1])*uz;d=(x-a[0])*nx+(z-a[1])*nz
        if d<0 or d>reach:continue
        # past the ends: the drift wraps round the corner a little and dies away
        over=max(-s,s-L,0.)
        if over>2.2:continue
        q=wander(s,seed);r=wander(s*.7+5,seed+11)
        # the wind scours round a windward corner, and lets snow lie in the lee of one
        corner=sstep(min(s,L-s)/2.5) if facing<0 else .55+.45*sstep(min(s,L-s)/1.5)
        end=1-sstep(over/2.2)
        if kind=='fence':
            # a rail fence: a low ridge right along it on either side and a soft drift a metre or two off in its lee
            h=.16*q*(1-sstep(d/1.1))
            if facing>0:h=max(h,.30*q*math.exp(-((d-1.7*r)/1.1)**2))
            add(k,h*end);continue
        a_=abs(facing)**.7
        base=.16*q*(1-sstep(d/1.6))       # every wall has a little snow banked at its foot, whatever its side
        if facing<0:
            hc=min(.85,.42*H)*a_*q
            h=windward_profile(d,hc,.30+.30*r,.55+.30*q,hc*7.5*r+1.)
            h*=corner;base=0.   # (the wind keeps the foot of a windward wall scoured: the moat stays)
        else:
            hl=min(1.0,.40*H)*a_*q
            h=lee_profile(d,hl,.25,.5+.6*r,hl*5.5*r+.8,hl*1.4+.4)*corner
        add(k,max(h,base*.7)*end)
def tree(x,z,size,seed):
    """A trunk in the open: a well round it, a low horseshoe upwind, a teardrop of snow downwind."""
    rnd=random.Random(seed);turn=rnd.uniform(-.25,.25);c,s=math.cos(turn),math.sin(turn)
    wx,wz=WIND[0]*c-WIND[1]*s,WIND[0]*s+WIND[1]*c
    tail=(2.2+2.0*rnd.random())*size;hl=(.20+.16*rnd.random())*size;wide=(.75+.30*rnd.random())*size;hw=(.10+.08*rnd.random())*size
    for k,X,Z in cells(x-tail-1.5,z-tail-1.5,x+tail+1.5,z+tail+1.5):
        u=(X-x)*wx+(Z-z)*wz;v=-(X-x)*wz+(Z-z)*wx;rr=math.hypot(u,v)
        well=sstep((rr-.35)/.55)
        h=0.
        if u>0:  # the tail: rises out of the well, peaks a metre on, slips off at its end
            along=u/tail
            if along<1:
                width=wide*(1.1-.7*along)*(1+.25*(noise2(u*.8,v*.8,seed)-.5))
                prof=sstep(along/.22)*(1-sstep((along-.70)/.30))
                h=hl*prof*math.exp(-(v/width)**2*1.6)
        # the horseshoe upwind
        ring=math.exp(-((rr-1.0*size)/(.45*size))**2)*(1 if u<0 else math.exp(-(u/1.0)**2))
        h=max(h,hw*ring*(.75+.5*noise2(math.atan2(v,u)*1.3,0,seed+1)))
        add(k,h*well)
def tail_of(x,z,r,height,length,seed):
    """A small thing standing in the snow (a lamp post, a signpost, a sled): banked a little upwind, a tail behind."""
    for k,X,Z in cells(x-length-1,z-length-1,x+length+1,z+length+1):
        u=(X-x)*WIND[0]+(Z-z)*WIND[1];v=-(X-x)*WIND[1]+(Z-z)*WIND[0];rr=math.hypot(u,v)
        if rr<r:continue
        h=0.
        if u>0 and u<length:
            along=u/length;h=height*sstep((u-r*.4)/.5)*(1-sstep((along-.6)/.4))*math.exp(-(v/(r+.35*(1-along)+.15))**2*1.5)
        h=max(h,height*.6*math.exp(-((rr-r-.25)/.35)**2)*(1 if u<.2 else .4))
        add(k,h*(.8+.4*noise2(X*1.3,Z*1.3,seed)))
def swell(x,z):
    """Broad, low swells across the wind over the open fields (0 most places)."""
    u=x*WIND[0]+z*WIND[1];v=-x*WIND[1]+z*WIND[0]
    n=.65*noise2(u/7.5,v/17.,901)+.35*noise2(u/3.4,v/7.,907)
    return .13*sstep((n-.52)/.30)
# Walls: (a, b, the side the snow is on, how high the wall stands, kind).
walls=[((-7.5,-7.4),(-7.5,7.5),(-1,0),4.1,'wall'),((7.5,-7.4),(7.5,7.5),(1,0),4.1,'wall'),((-7.5,7.5),(7.5,7.5),(0,1),4.2,'wall'),
       ((-21,-7.5),(-7.5,-7.5),(0,1),3.5,'wall'),((7.5,-7.5),(14.5,-7.5),(0,1),3.5,'wall'),((-25,-10),(-21,-10),(0,1),3.5,'wall'),
       ((-25,-14),(-25,-10),(-1,0),3.5,'wall'),((-21,-10),(-21,-7.5),(-1,0),3.5,'wall'),((-25,-14),(-13.5,-14),(0,-1),3.5,'wall'),
       ((-13.4,-27.4),(-13.4,-14),(-1,0),1.3,'fence'),((-13,-35.5),(-13,-27.5),(-1,0),3.5,'wall'),((-13,-35.5),(-4,-35.5),(0,-1),3.5,'wall'),
       ((4,-35.5),(13,-35.5),(0,-1),3.5,'wall'),((-4,-41.5),(-4,-35.5),(-1,0),3.5,'wall'),((4,-41.5),(4,-35.5),(1,0),3.5,'wall'),
       ((13.6,-48),(13.6,-35.6),(-1,0),1.1,'fence'),((33.4,-46.5),(33.4,-35),(1,0),1.1,'fence')]
for n,(a,b,out,H,kind) in enumerate(walls):wall(a,b,out,H,100+n,kind)
def foot_at(k):
    i=track[k][1];return max(shoulder[i][q]+reach[i][q] for q in (0,1)) if tops[i] is not None else 5.
rng=random.Random(2017);trees=0
for c in cab['colliders']:
    if c.get('name') not in ('Tree trunk','Grounds spruce'):continue
    x,_,z=c['center']
    if not (X0+2<x<X1-2 and Z0+2<z<Z1-2):continue
    k=int(round((z-Z0)/G))*NX+int(round((x-X0)/G))
    if track[k][0]<foot_at(k)+1. or mask[k]<.5 or indoors[k]:continue
    tree(x,z,.85+.35*rng.random(),5000+trees);trees+=1
smalls=0
for p in layout['props']:
    if p['model'] in SMALL:
        r,hh,ln=SMALL[p['model']];x,z=p['at'];tail_of(x,z,r,hh,ln,7000+smalls);smalls+=1
for x,z in layout['lamps']:tail_of(x,z,.18,.16,1.6,7100+smalls);smalls+=1
def ridge(a,b,height,width,seed,gaps=()):
    """A bank thrown up along a line (snow ploughed off a cleared yard): rounded, its crest wandering, broken at the gaps."""
    L=math.dist(a,b);ux,uz=(b[0]-a[0])/L,(b[1]-a[1])/L
    for k,x,z in cells(min(a[0],b[0])-width*2,min(a[1],b[1])-width*2,max(a[0],b[0])+width*2,max(a[1],b[1])+width*2):
        s=(x-a[0])*ux+(z-a[1])*uz;d=-(x-a[0])*uz+(z-a[1])*ux
        if s<-1 or s>L+1:continue
        end=sstep((s+.6)/1.4)*sstep((L-s+.6)/1.4)
        for g0,g1 in gaps:end*=1-sstep((s-g0+.7)/.9)*sstep((g1-s+.7)/.9)
        w=width*(.8+.4*wobble(s/1.9,seed));hh=height*wander(s,seed+1)
        off=.25*width*(wobble(s/2.7,seed+2)-.5)
        add(k,hh*end*math.exp(-((d-off)/w)**2*2.2))
def behind(x,z,dx,dz,length,height,seed):
    """Snow banked against the back of a bench, out of the way of its seat."""
    ux,uz=-dz,dx
    for k,X,Z in cells(x-length-1.5,z-length-1.5,x+length+1.5,z+length+1.5):
        s=(X-x)*ux+(Z-z)*uz;d=(X-x)*dx+(Z-z)*dz
        if d<.35 or abs(s)>length/2+1:continue
        end=sstep((length/2+.8-abs(s))/1.)
        h=height*(.8+.4*wobble(s+seed,seed))*sstep((d-.35)/.25)*(1-sstep((d-.6)/1.1))
        add(k,h*end)
def yard_edge():
    x0,z0,x1,z1=YARD;rise=-PLAIN-.02+SINK
    for k,x,z in cells(x0-3,z0-3,x1+3,z1+3):
        out=max(x0-x,x-x1,z0-z,z-z1)
        if out<=0 or out>3:continue
        s=x+z;w=.9+.9*wobble(s/2.3,331)
        edge[k]=max(edge[k],rise*(1-sstep(out/w))**1.3)
edge=[0.]*(NX*NZ);yard_edge()
# The station apron is a yard kept clear: the snow off it lies in a ploughed bank along its open north edge, broken
# where the path from the hall comes in.
ridge((21.6,-13.3),(33.,-13.3),.34,.75,301,gaps=((3.6,8.2),))
# Benches facing the pond and the one by the shed: snow against their backs (north, the windward side).
for p in layout['props']:
    if p['model']=='Bench' and (p.get('face',0)+layout['fronts']['Bench'])%360==0:behind(p['at'][0],p['at'][1],0,1,2.,.20,7300+int(p['at'][0]))
mounds=0
for k,x,z in cells(X0,Z0,X1,Z1):
    h=swell(x,z)
    if h>.004 and track[k][0]>foot_at(k)+2.5:add(k,h);mounds+=1
height=[0.]*(NX*NZ)
for k in range(NX*NZ):
    if (acc[k]>0 or edge[k]>0) and not indoors[k]:
        i=track[k][1];d=track[k][0]
        # nothing lies on the bank or under the trestle: drifts end where the bank's foot does
        foot=max(shoulder[i][q]+reach[i][q] for q in (0,1)) if tops[i] is not None else 5.5
        height[k]=((acc[k]*mask[k]**4+edge[k]**4)**.25)*smooth(foot+.3,foot+2.,d)   # (merged softly: no crease where they meet)

# ---- meshes
def drift_y(k):
    h=height[k];return PLAIN-SINK+h if h>.004 else PLAIN-.05
def grid_mesh(tol=.012,top=16):
    """The drifts as a crack-free quadtree over the grid: big squares where the snow is smooth, the grid itself where it
    is not (no square may border one less than half its size; a square with smaller neighbours fans out to their corners)."""
    PX=((NX-1+top-1)//top)*top;PZ=((NZ-1+top-1)//top)*top
    def Y(i,j):return drift_y(min(j,NZ-1)*NX+min(i,NX-1))
    def live(i,j,s):return any(height[min(jj,NZ-1)*NX+min(ii,NX-1)]>.004 for jj in range(j,j+s+1) for ii in range(i,i+s+1))
    def flat(i,j,s):
        a,b,c,d=Y(i,j),Y(i+s,j),Y(i+s,j+s),Y(i,j+s)
        for jj in range(j,j+s+1):
            v=(jj-j)/s
            for ii in range(i,i+s+1):
                u=(ii-i)/s;guess=(a*(1-u)+b*u)*(1-v)+(d*(1-u)+c*u)*v
                if abs(Y(ii,jj)-guess)>tol:return False
        return True
    leaves={}
    def split(i,j,s):
        if i>=NX-1 or j>=NZ-1 or not live(i,j,s):return
        edge=i+s>NX-1 or j+s>NZ-1
        if s==1 or (not edge and flat(i,j,s)):leaves[(i,j)]=s;return
        h=s//2
        for di,dj in ((0,0),(h,0),(0,h),(h,h)):split(i+di,j+dj,h)
    for j in range(0,PZ,top):
        for i in range(0,PX,top):split(i,j,top)
    size=[0]*(PX*PZ)
    def paint(i,j,s,value):
        for jj in range(j,j+s):
            for ii in range(i,i+s):size[jj*PX+ii]=value
    for (i,j),s in leaves.items():paint(i,j,s,s)
    def nb(i,j):return size[j*PX+i] if 0<=i<PX and 0<=j<PZ else 0
    changed=True
    while changed:
        changed=False
        for (i,j),s in list(leaves.items()):
            if s==1:continue
            small=min([x for x in [nb(i+q,j-1) for q in range(s)]+[nb(i+q,j+s) for q in range(s)]+[nb(i-1,j+q) for q in range(s)]+[nb(i+s,j+q) for q in range(s)] if x>0] or [s])
            if small*2<s:
                del leaves[(i,j)];h=s//2
                for di,dj in ((0,0),(h,0),(0,h),(h,h)):leaves[(i+di,j+dj)]=h
                paint(i,j,s,h);changed=True
    verts=[];index={};tris=[]
    def v(i,j):
        if (i,j) not in index:
            index[(i,j)]=len(verts);verts.append([round(X0+min(i,NX-1)*G,3),round(Y(i,j),3),round(Z0+min(j,NZ-1)*G,3)])
        return index[(i,j)]
    for (i,j),s in sorted(leaves.items(),key=lambda e:(e[0][1],e[0][0])):
        if i>=NX-1 or j>=NZ-1:continue
        if s==1:
            a,b,c,d=v(i,j),v(i+1,j),v(i+1,j+1),v(i,j+1)
            ks=[(i,j),(i+1,j),(i+1,j+1),(i,j+1)];hs=[Y(*q) for q in ks]
            if abs(hs[0]-hs[2])<abs(hs[1]-hs[3]):tris+=[[a,d,c],[a,c,b]]
            else:tris+=[[a,d,b],[b,d,c]]
            continue
        h=s//2;ring=[]
        # round the square (south edge west to east, east, north, west), with the middle of an edge where the square
        # across it is smaller (the cell just outside the edge's middle tells)
        for (ci,cj),(mi,mj),(ni,nj) in (((i,j),(i+h,j),(i+h,j-1)),((i+s,j),(i+s,j+h),(i+s,j+h)),((i+s,j+s),(i+h,j+s),(i+h,j+s)),((i,j+s),(i,j+h),(i-1,j+h))):
            ring.append((ci,cj))
            if 0<nb(ni,nj)<s:ring.append((mi,mj))
        centre=v(i+h,j+h);ids=[v(*q) for q in ring]
        for q in range(len(ids)):tris.append([centre,ids[q],ids[(q+1)%len(ids)]])
    return verts,tris
def normals_of(verts):
    """Normals from the grid itself (smooth across the quadtree's seams), and straight up where the snow meets the plain."""
    out=[]
    for x,y,z in verts:
        i=min(NX-1,max(0,int(round((x-X0)/G))));j=min(NZ-1,max(0,int(round((z-Z0)/G))))
        hx=(drift_y(j*NX+min(NX-1,i+1))-drift_y(j*NX+max(0,i-1)))/(2*G);hz=(drift_y(min(NZ-1,j+1)*NX+i)-drift_y(max(0,j-1)*NX+i))/(2*G)
        if height[j*NX+i]<=.03:hx*=height[j*NX+i]/.03;hz*=height[j*NX+i]/.03
        L=math.sqrt(hx*hx+1+hz*hz);out.append([round(-hx/L,3),round(1/L,3),round(-hz/L,3)])
    return out
def up(verts,tris):
    """Turn every triangle to face up (front faces are clockwise seen from above)."""
    out=[]
    for t in tris:
        a,b,c=[verts[k] for k in t];n=(b[2]-a[2])*(c[0]-a[0])-(b[0]-a[0])*(c[2]-a[2])
        out.append(t if n>=0 else [t[0],t[2],t[1]])
    return out
def bank_mesh():
    K=6;verts=[];tris=[];rows={}
    def profile(t):return 1-t*t*(3-2*t)
    for i in range(N):
        top=tops[i]
        if top is None:continue
        row=[]
        sl,sr=shoulder[i]
        for k in range(K,0,-1):
            t=k/K;row.append(at(i,-(sl+reach[i][0]*t),PLAIN-.04+(top-PLAIN+.04)*profile(t)))
        row+=[at(i,-sl,top),at(i,ROAD[0],top),at(i,ROAD[1],top),at(i,sr,top)]
        for k in range(1,K+1):
            t=k/K;row.append(at(i,sr+reach[i][1]*t,PLAIN-.04+(top-PLAIN+.04)*profile(t)))
        rows[i]=len(verts);verts+=[[round(c,3) for c in p] for p in row]
    W=2*K+4
    for i in rows:
        j=(i+1)%N
        if j in rows:
            a,b=rows[i],rows[j]
            for k in range(W-1):tris+=[[a+k,b+k,b+k+1],[a+k,b+k+1,a+k+1]]
        # the end of a run: down to the fields ahead (or behind) in a cone
        for nxt,sign in ((j,1),((i-1)%N,-1)):
            if nxt in rows:continue
            x,n,z,ox,on,tx,tn=frame(i);h=tops[i]-PLAIN;far=max(1.,2.*h)
            apex=len(verts);verts.append([round(x+tx*far*sign,3),round(PLAIN-.04,3),round(n+tn*far*sign,3)])
            a=rows[i]
            for k in range(W-1):tris.append([a+k,a+k+1,apex])
    return verts,up(verts,tris)
def box_beam(verts,tris,a,b,half):
    """A square bar from a to b."""
    ax,ay,az=a;bx,by,bz=b;d=(bx-ax,by-ay,bz-az);L=math.sqrt(sum(c*c for c in d));d=tuple(c/L for c in d)
    ref=(1,0,0) if abs(d[1])>.9 else (0,1,0)
    u=(d[1]*ref[2]-d[2]*ref[1],d[2]*ref[0]-d[0]*ref[2],d[0]*ref[1]-d[1]*ref[0]);m=math.sqrt(sum(c*c for c in u));u=tuple(c/m*half for c in u)
    w=(d[1]*u[2]-d[2]*u[1],d[2]*u[0]-d[0]*u[2],d[0]*u[1]-d[1]*u[0])
    corners=[(u[0]+w[0],u[1]+w[1],u[2]+w[2]),(u[0]-w[0],u[1]-w[1],u[2]-w[2]),(-u[0]-w[0],-u[1]-w[1],-u[2]-w[2]),(-u[0]+w[0],-u[1]+w[1],-u[2]+w[2])]
    mid=((ax+bx)/2,(ay+by)/2,(az+bz)/2)
    for q in range(4):
        p,r=corners[q],corners[(q+1)%4];base=len(verts)
        quad=[(ax+p[0],ay+p[1],az+p[2]),(bx+p[0],by+p[1],bz+p[2]),(bx+r[0],by+r[1],bz+r[2]),(ax+r[0],ay+r[1],az+r[2])]
        verts+=[[round(c,3) for c in v] for v in quad];outward(verts,tris,base,mid)
    for end,(cx,cy,cz) in ((0,a),(1,b)):
        base=len(verts);verts+=[[round(cx+c[0],3),round(cy+c[1],3),round(cz+c[2],3)] for c in corners]
        outward(verts,tris,base,mid)
def outward(verts,tris,base,mid):
    """A quad of four new vertices, turned to face away from a point inside what it bounds."""
    a,b,c=verts[base],verts[base+1],verts[base+2]
    n=((b[1]-a[1])*(c[2]-a[2])-(b[2]-a[2])*(c[1]-a[1]),(b[2]-a[2])*(c[0]-a[0])-(b[0]-a[0])*(c[2]-a[2]),(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]))
    centre=[sum(verts[base+k][q] for k in range(4))/4 for q in range(3)]
    if sum(n[q]*(centre[q]-mid[q]) for q in range(3))>=0:tris+=[[base,base+1,base+2],[base,base+2,base+3]]
    else:tris+=[[base,base+2,base+1],[base,base+3,base+2]]
def gallery():
    lo,hi,out=GALLERY;deck=([],[]);fascia=([],[]);timber=([],[])
    for side,edge in ((-1,ROAD[0]),(1,ROAD[1])):
        dv,dt=deck;base=len(dv)
        for i in range(lo,hi):
            z=POINTS[i][2]-.02;dv+=[[round(c,3) for c in at(i,edge,z)],[round(c,3) for c in at(i,side*out,z)]]
        for k in range(hi-lo-1):
            a=base+2*k;dt+=[[a,a+2,a+3],[a,a+3,a+1]]
        fv,ft=fascia
        for i in range(lo,hi-1):
            for y0,y1,o0,o1 in ((-.02,-.30,side*out,side*out),(-.30,-.30,side*out,edge)):
                z0,z1=POINTS[i][2],POINTS[i+1][2];b=len(fv)
                fv+=[[round(c,3) for c in p] for p in (at(i,o0,z0+y0),at(i+1,o0,z1+y0),at(i+1,o1,z1+y1),at(i,o1,z0+y1))]
                mid=at(i,side*(out-.6),z0-.1);outward(fv,ft,b,mid)
        tv,tt=timber;posts=list(range(lo,hi,3))
        for i in posts:
            z=POINTS[i][2];box_beam(tv,tt,at(i,side*(out-.12),PLAIN-.05),at(i,side*(out-.12),z-.29),.075)
            box_beam(tv,tt,at(i,side*(out-.12),z-1.1),at(i,side*(edge+side*.25),z-.3),.05)
        for i,j in zip(posts,posts[1:]):
            zi,zj=POINTS[i][2],POINTS[j][2];o=side*(out-.12)
            box_beam(tv,tt,at(i,o,PLAIN+.35),at(j,o,zj-.4),.04);box_beam(tv,tt,at(i,o,zi-.4),at(j,o,PLAIN+.35),.04)
    deck=(deck[0],up(*deck))
    return deck,fascia,timber
drifts=grid_mesh();drifts=(drifts[0],up(*drifts));drift_normals=normals_of(drifts[0]);bank=bank_mesh();(deck,fascia,timber)=gallery()
parts=[dict(name='Grounds drifts',material='Ice blue',collide=True,snow=True,vertices=drifts[0],triangles=drifts[1],normals=drift_normals),
       dict(name='Grounds embankment',material='Ice blue',collide=True,snow=True,vertices=bank[0],triangles=bank[1]),
       dict(name='Grounds gallery deck',material='Fresh snow',collide=True,snow=True,vertices=deck[0],triangles=deck[1]),
       dict(name='Grounds gallery fascia',material='Oak',collide=False,vertices=fascia[0],triangles=fascia[1]),
       dict(name='Grounds gallery timber',material='Walnut',collide=False,vertices=timber[0],triangles=timber[1])]
out=dict(cut=[dict(part='Trestle towers and windbreaks',material='Mountain')],parts=parts)
(ROOT/'Mod/Grounds/terrain.json').write_text(json.dumps(out,separators=(',',':'))+'\n')
print('drifts',len(drifts[0]),'vertices',len(drifts[1]),'triangles;',trees,'trees,',smalls,'small things,',mounds,'cells of swell,',len(walls),'walls')
print('embankment',len(bank[0]),'vertices',len(bank[1]),'triangles; gallery',len(deck[1]),'+',len(fascia[1]),'+',len(timber[1]),'triangles')
print('highest drift',round(max(height),2),'m; bank reaches',round(min(min(r) for r,t in zip(reach,tops) if t is not None),2),'..',round(max(max(r) for r in reach),2),'m')
for w in warnings:print('NOTE: the bank buries something: sample',w[0],'side',w[1],'height',w[2],'clear from the road',w[3])
if '--plan' in sys.argv:
    prefix=sys.argv[sys.argv.index('--plan')+1]
    with open(prefix+'-drifts.pgm','wb') as f:
        f.write(b'P5 %d %d 255\n'%(NX,NZ))
        f.write(bytes(min(255,int(height[(NZ-1-j)*NX+i]/.7*255)) if not indoors[(NZ-1-j)*NX+i] else 40 for j in range(NZ) for i in range(NX)))
