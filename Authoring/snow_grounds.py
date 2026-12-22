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
SMALL={'Sled':(.62,.36,3.),'Sleigh':(1.35,.48,4.6),'Signpost':(.3,.26,2.4),'FirewoodStack':(.7,.42,3.2)}
circles=[(p['at'][0],p['at'][1],(SMALL[p['model']][0] if p['model'] in SMALL else RADIUS.get(p['model'],1.5))*p.get('scale',1)) for p in layout['props']]
circles+=[(x,z,.3) for x,z in layout['lamps']]
# (2.25 int) The firewood a fire is fed from (red/225-fire's `logs` in cabaret.json): a log put back must lie on its pile,
# not roll down the stack's bank, so the snow stays flat round each log.
circles+=[(l[0],l[2],.6) for f in cab.get('fire_sources',[]) for l in f.get('logs',[])]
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
# meets the yard's (no ditch at its foot). Its own higher layer is built in station_snow.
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
    # (drifts-b: the bank keeps its full height up to where the trestle takes over and ends there in a rounded nose;
    # it used to sink toward the plain over the last samples, and the deck then floated over it as a white ribbon)
    f=1.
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
    if d<gap+plateau:return hl*(1-.10*(d-gap)/plateau)
    # (drifts-b) the tail rises a little to a crest line, then breaks off in a steep slip face: the drift reads from afar
    if d<gap+plateau+tail:u=(d-gap-plateau)/tail;return hl*(.90-.10*u+.16*math.sin(math.pi*u**1.6))
    t=(d-gap-plateau-tail)/slip;return hl*.80*(1-sstep(t)**.6) if t<1 else 0.
def wall(a,b,out,H,seed,kind='wall',blank=False):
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
            hc=min(.8,.42*H)*a_*q
            h=windward_profile(d,hc,.30+.30*r,.55+.30*q,hc*7.5*r+1.)
            h*=corner;base=0.   # (the wind keeps the foot of a windward wall scoured: the moat stays)
        else:
            # (drifts-b: up to 1 m only against the blank walls; elsewhere at most 0.8 m, so one sees over it)
            hl=min(1.0 if blank else .8,.40*H)*a_*q
            h=lee_profile(d,hl,.25,.5+.6*r,hl*5.5*r+.8,.35+hl*.5)*corner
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
    """Wind dunes over the open fields (drifts-b): long crests across the wind, a gentle back to windward and a steep
    lee face, in patches, their crest lines bending; 0 most places between the patches."""
    u=x*WIND[0]+z*WIND[1];v=-x*WIND[1]+z*WIND[0]
    patch=.65*noise2(u/9.,v/14.,901)+.35*noise2(u/4.,v/6.,907)
    env=sstep((patch-.42)/.22)
    if env<=0:return 0.
    lam=6.5+2.*noise2(v/11.,u/30.,913)
    ph=u/lam+.55*noise2(v/7.,0,917)+.25*noise2(v/2.6,u/9.,919)
    f=ph-math.floor(ph)
    prof=sstep(f/.78) if f<.78 else 1-sstep((f-.78)/.22)
    return (.10+.26*noise2(v/5.,u/8.,923))*env*prof
# Walls: (a, b, the side the snow is on, how high the wall stands, kind).
walls=[((-7.5,-7.4),(-7.5,7.5),(-1,0),4.1,'wall'),((7.5,-7.4),(7.5,7.5),(1,0),4.1,'wall'),((-7.5,7.5),(7.5,7.5),(0,1),4.2,'wall'),
       ((-21,-7.5),(-7.5,-7.5),(0,1),3.5,'wall'),((7.5,-7.5),(14.5,-7.5),(0,1),3.5,'wall'),((-25,-10),(-21,-10),(0,1),3.5,'wall'),
       ((-25,-14),(-25,-10),(-1,0),3.5,'wall'),((-21,-10),(-21,-7.5),(-1,0),3.5,'wall'),((-25,-14),(-13.5,-14),(0,-1),3.5,'wall'),
       ((-13.4,-27.4),(-13.4,-14),(-1,0),1.3,'fence'),((-13,-35.5),(-13,-27.5),(-1,0),3.5,'wall'),((-13,-35.5),(-4,-35.5),(0,-1),3.5,'wall'),
       ((4,-35.5),(13,-35.5),(0,-1),3.5,'wall'),((-4,-41.5),(-4,-35.5),(-1,0),3.5,'wall'),((4,-41.5),(4,-35.5),(1,0),3.5,'wall'),
       ((13.6,-48),(13.6,-35.6),(-1,0),1.1,'fence'),((33.4,-46.5),(33.4,-35),(1,0),1.1,'fence')]
# (the hall's east wall and the archive's are blank: the tall lee drifts stay there)
BLANK={1,5,6,7,8}
for n,(a,b,out,H,kind) in enumerate(walls):wall(a,b,out,H,100+n,kind,n in BLANK)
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
# Benches facing the pond and the one by the shed: snow against their backs (north, the windward side).
for p in layout['props']:
    if p['model']=='Bench' and (p.get('face',0)+layout['fronts']['Bench'])%360==0:behind(p['at'][0],p['at'][1],0,1,2.,.20,7300+int(p['at'][0]))
# ---- paths (drifts-b): trodden ways between the doors and the places people go, each with a bank ploughed up either
# side of it. The way itself lies at the plain (no drift on it) and is darker and smoother in the snow's mask.
trodden=[0.]*(NX*NZ)
def path(pts,width,bank,seed):
    for a,b in zip(pts,pts[1:]):
        L=math.dist(a,b);ux,uz=(b[0]-a[0])/L,(b[1]-a[1])/L;R=width/2+2.2
        for k,x,z in cells(min(a[0],b[0])-R,min(a[1],b[1])-R,max(a[0],b[0])+R,max(a[1],b[1])+R):
            s_=(x-a[0])*ux+(z-a[1])*uz;d=-(x-a[0])*uz+(z-a[1])*ux
            if s_<-width or s_>L+width:continue
            end=sstep((s_+width)/width)*sstep((L-s_+width)/width)
            off=.35*(wobble((s_+seed)/3.3,seed)-.5);w=width/2*(.85+.3*wobble(s_/2.1,seed+1))
            dd=abs(d-off)
            trodden[k]=max(trodden[k],(1-sstep((dd-w)/.45))*end)
            mask[k]=min(mask[k],1-(1-sstep((dd-w)/.3))*end)
            # the banks: thrown up a little off the edge, rounded, their crests wandering
            hb=bank*wander(s_+(d>off)*37,seed+5);bw=.55+.25*wobble(s_/1.7,seed+7)
            add(k,hb*end*math.exp(-((dd-w-.55)/bw)**2*2.))
PATHS=[([(2.,-42.6),(2.,-44.9)],1.4,.0),                                         # the station's south wall to the pond
       ([(-13.6,-36.),(-17.5,-42.),(-21.8,-45.2)],1.3,.34),                        # round the station's west to the far bench
       ([(-3.3,8.2),(-3.5,15.),(-6.8,24.9)],1.4,.38),                              # north of the hall through the handrail opening to the campfire
       ([(8.3,1.2),(10.2,1.0)],1.2,.0),                                            # the hall's east side to its bench
       ([(-8.3,6.4),(-10.6,6.),(-12.2,3.)],1.2,.30)]                               # the hall's west side to the sleigh
for n,(pts,width,bank) in enumerate(PATHS):path(pts,width,bank,9100+n*13)
# the pond's promenade: a ring of trodden snow outside the lamps
for k,x,z in cells(POND['at'][0]-15,POND['at'][1]-10,POND['at'][0]+15,POND['at'][1]+10):
    f=pond_f(x,z)
    trodden[k]=max(trodden[k],1-sstep(abs(f-1.62)/.22))
# Banks pushed up at the corners of the buildings (drifts-b): a rounded heap where the wind slows round a lee corner.
for n,(a,b,out,H,kind) in enumerate(walls):
    if kind!='wall':continue
    L=math.dist(a,b);ux,uz=(b[0]-a[0])/L,(b[1]-a[1])/L;facing=out[0]*WIND[0]+out[1]*WIND[1]
    if facing<=0:continue
    for e,(cx,cz),sgn in ((0,a,-1),(1,b,1)):
        mx,mz=cx+out[0]*.9+ux*sgn*.4,cz+out[1]*.9+uz*sgn*.4;r=1.5+.5*hashed(n*2+e,4401);hh=(.42+.2*hashed(n*2+e,4403))*min(1,H/3.5)
        for k,x,z in cells(mx-r*1.6,mz-r*1.6,mx+r*1.6,mz+r*1.6):
            add(k,hh*math.exp(-(math.hypot(x-mx,z-mz)/r)**2*1.8))
# The courtyard's edge (drifts-b): the snow swept off its paving lies banked against the garden rails, inside, broken at
# the gates. Its floor stands above the plain (COURT), so this bank is counted from there; under the floor it is hidden.
COURT=-.05
court=[0.]*(NX*NZ)
def court_bank(a,b,inward,hb,seed,gaps=()):
    L=math.dist(a,b);ux,uz=(b[0]-a[0])/L,(b[1]-a[1])/L
    for k,x,z in cells(min(a[0],b[0])-1.6,min(a[1],b[1])-1.6,max(a[0],b[0])+1.6,max(a[1],b[1])+1.6):
        s_=(x-a[0])*ux+(z-a[1])*uz;d=(x-a[0])*inward[0]+(z-a[1])*inward[1]
        if d<0 or d>1.5 or s_<-.3 or s_>L+.3:continue
        end=sstep((s_+.2)/.9)*sstep((L-s_+.2)/.9)
        for g0,g1 in gaps:end*=1-sstep((s_-g0+.6)/.8)*sstep((g1-s_+.6)/.8)
        h=hb*wander(s_,seed)*(1-sstep((d-.15)/(1.05+.3*wobble(s_/1.3,seed+2))))
        court[k]=max(court[k],(COURT-PLAIN+SINK-.06)+(h+.06)*end if end>.02 else 0.)
court_bank((-13.2,-27.2),(-7.6,-27.2),(0,1),.34,9301)
court_bank((-7.5,-27.2),(7.5,-27.2),(0,1),.30,9303)
court_bank((7.6,-27.2),(13.2,-27.2),(0,1),.34,9305)
court_bank((-13.2,-27.2),(-13.2,-14.2),(1,0),.38,9307)
court_bank((13.2,-27.2),(13.2,-22.2),(-1,0),.32,9309)
court_bank((13.2,-18.6),(13.2,-14.2),(-1,0),.32,9311)
mounds=0
for k,x,z in cells(X0,Z0,X1,Z1):
    h=swell(x,z)
    if h>.004 and track[k][0]>foot_at(k)+2.5:add(k,h);mounds+=1
height=[0.]*(NX*NZ)
for k in range(NX*NZ):
    if acc[k]>0 and not indoors[k]:
        i=track[k][1];d=track[k][0]
        # nothing lies on the bank or under the trestle: drifts end where the bank's foot does
        foot=max(shoulder[i][q]+reach[i][q] for q in (0,1)) if tops[i] is not None else 5.5
        height[k]=(acc[k]*mask[k]**4)**.25*smooth(foot+.3,foot+2.,d)
for k in range(NX*NZ):
    if court[k]>0:height[k]=max(height[k],court[k])

# Fit the ramp after the rail mask. The line passes close to the open
# approaches but its embankment stops short of the raised gravel slab.
def yard_edge():
    x0,z0,x1,z1=YARD
    rise=-PLAIN-.02+SINK  # default to a crest below the gravel and road deck
    west,east=sorted(rect(c) for c in cab['colliders'] if c.get('name')=='Express yard fence')
    for k,x,z in cells(x0-2,z0-2,x1+2,z1+2):
        out=max(x0-x,x-x1,z0-z,z-z1)
        if out<=-3*G or out>=2:continue
        width=1.2+.45*wobble((x+z)/2.3,331)
        # Bring the outside bank over the lip of the raised apron and
        # meet station_snow inside the slab. Otherwise a bright strip of
        # gravel shows between the two slopes. Keep the boarding lane,
        # the tracks and the junction with the garden level.
        exposed = smooth(26.4,25.6,x) + smooth(32.4,33.25,x)
        crest = rise + .083*exposed
        ramp=max(0.,crest+.70*min(0.,out+G/2))*(1-sstep(out/width))
        # Keep the snowfield alongside the east fence flat, and the west
        # pavement clear where the yard joins the courtyard and observatory.
        if x>x1-3*G:ramp*=1-smooth(east[1],east[1]+1.5,z)*smooth(east[3],east[3]-1.5,z)
        if x<x0+3*G:ramp*=smooth(west[1]+1.5,west[1],z)
        if z>z1-3*G:ramp*=smooth(20.,21.5,x)
        height[k]=max(height[k],ramp)
yard_edge()

# The swept-up rim belongs to the same mesh as the rest of the snow. Use the
# exported ice polygon, keeping a flat strip for skates, the path and the sled.
def pond_bank():
    shore=cab['ice'][0]['outline']
    edges=list(zip(shore,shore[1:]+shore[:1]))
    xs,zs=zip(*shore)
    benches=[p['at'] for p in layout['props'] if p['model']=='Bench' and pond_f(*p['at'])<1.5]
    for k,x,z in cells(min(xs)-2,min(zs)-2,max(xs)+2,max(zs)+2):
        if sum(1 for (a,b),(c,d) in edges if (b>z)!=(d>z) and x<a+(z-b)*(c-a)/(d-b))%2:continue
        dist=min(seg_dist(x,z,a,b)[0] for a,b in edges)
        if not .25<dist<1.8:continue
        clear=min(smooth(r,r+.65,math.hypot(x-u,z-v)) for u,v,r in bank_clear)
        # Leave the entire walk between the two rink benches level.
        clear*=smooth(.6,1.25,seg_dist(x,z,*benches)[0])
        crest=(.16+.15*noise2(x*.65,z*.65,88))*smooth(.25,.9,dist)*smooth(1.8,.9,dist)
        height[k]=max(height[k],crest*clear*(1-trodden[k]))
pond_bank()

def creek_banks():
    # The frost is 8.5 cm above the plain. Follow the actual quadrilateral
    # edges from scenic_line, including the transverse end by the west stair.
    # Let the two lips run a little onto the ice without hiding the channel.
    trunks=[p['center'][::2] for p in cab['colliders'] if p['name']=='Tree trunk'
            and p['center'][0]<-14 and -36<p['center'][2]<-21]
    for k,x,z in cells(X0,-36,-14,-21):
        if indoors[k]:continue
        f=min(len(CREEK)-1.,(x-CREEK[0][0])/.99)
        i=min(len(CREEK)-2,int(f))
        mid=CREEK[i][1]+(CREEK[i+1][1]-CREEK[i][1])*(f-i)
        width=2.1+.65*((1-f+i)*math.sin(i*.19)+(f-i)*math.sin((i+1)*.19))
        d=max(abs(z-mid)-width,x-CREEK[-1][0])
        if d>1.45:continue
        swell=noise2(.52*x,.52*z,605)
        ripple=noise2(1.7*x,1.7*z,606)
        d+=.16*(ripple-.5)
        edge=(.18+.13*swell+.047*ripple)*smooth(-.51-.33*swell,.09,d)*smooth(1.02+.33*swell,.09,d)
        clear=min(smooth(r,r+.48,math.hypot(x-u,z-v)) for u,v,r in bank_clear)
        # The old ice ribbon runs through a few spruces. Round the
        # banks around the trunks so they emerge from snowy ground.
        island=max(.32*smooth(1.12+.25*swell,.24,math.hypot(x-a,z-b)) for a,b in trunks)
        # The open bend between the birches is a level place to build
        # snowmen. Sweep a low approach from the north down to the ice.
        ford=smooth(-31.9,-30.7,x)*smooth(-24.15,-25.45,x)*smooth(-29.95,-29.05,z)
        height[k]=max(height[k],max(edge,island)*clear*(1-ford))
creek_banks()

# Cut clearings once, before baking the triangles, lighting normals and wind mask.
# Fade through the plain rather than leaving two snow surfaces at exactly -0.31.
clearings=json.loads((ROOT/'Mod/Places/places.json').read_text())['flat']
# The room and the grove share a level sill. Leave a little packed snow
# on either side and blend back into the grove before the next tree.
clearings.append(dict(centre=(-42.25,27.45),half=(3.8,4.92),facing=0,band=1.05))
def clearance(x,z):
    blend=1.
    for f in clearings:
        cx,cz=f['centre'];hx,hz=f['half']
        a=math.radians(f['facing']);c,s=math.cos(a),math.sin(a)
        u=(x-cx)*c+(z-cz)*s;v=-(x-cx)*s+(z-cz)*c
        blend*=smooth(0,f['band'],max(abs(u)-hx,abs(v)-hz))
    return blend

for k,x,z in cells(X0,Z0,X1,Z1):
    if height[k]:
        edge_distance=min(x-X0,z-Z0,X0+(NX-1)*G-x,Z0+(NZ-1)*G-z)
        height[k]*=smooth(0,1.2,edge_distance)*clearance(x,z)
# A hard exclusion (doorway, tree, rail bed) can shear off nearly a metre
# of snow in one cell. Trim just the steep shoulders, never fill a clear path.
rise=G*.72
for _ in range(math.ceil(max(height)/rise)):
    for k,h in enumerate(height):
        if h>rise:
            height[k]=min(h,rise+min(height[k-1],height[k+1],height[k-NX],height[k+NX]))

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
def bank_angles():
    """Spread tight turns over nearby sections so the inside slopes don't fold back.

    At radius r the inside of a bend loses r*sin(turn) of forward travel.
    Limit the turn at both ends of each span, preserving the track centres.
    """
    angles={i:math.atan2(frame(i)[4],frame(i)[3]) for i,h in enumerate(tops) if h is not None}
    spans=[]
    for i in angles:
        j=(i+1)%N
        if j not in angles:continue
        x,z,_=POINTS[i];xx,zz,_=POINTS[j]
        radii=[max(shoulder[p][s]+reach[p][s] for p in (i,j)) for s in (0,1)]
        spans.append((i,j,xx-x,zz-z,radii))
    for _ in range(1000):
        worst=0.
        for i,j,dx,dz,radii in spans:
            a,b=angles[i],angles[j];turn=math.remainder(b-a,math.tau)
            travel=min(dx*math.sin(q)-dz*math.cos(q) for q in (a,b))
            excess=abs(turn)-(travel-.07)/radii[turn>0]
            if excess>0:
                adjust=math.copysign(excess*.5,turn)
                angles[i]+=adjust;angles[j]-=adjust
                worst=max(worst,excess)
        if worst<1e-5:return angles
    raise ValueError("Rail embankment still folds over itself")

def bank_mesh():
    K=6;verts=[];tris=[];rows={}
    angles=bank_angles()
    def bank_point(i,offset,y):
        x,z,_=POINTS[i];a=angles[i]
        return x+math.cos(a)*offset,y,z+math.sin(a)*offset
    def profile(t):return 1-t*t*(3-2*t)
    for i in range(N):
        top=tops[i]
        if top is None:continue
        row=[]
        sl,sr=shoulder[i]
        for k in range(K,0,-1):
            t=k/K;row.append(bank_point(i,-(sl+reach[i][0]*t),PLAIN-.04+(top-PLAIN+.04)*profile(t)))
        row+=[bank_point(i,off,top) for off in (-sl,*ROAD,sr)]
        for k in range(1,K+1):
            t=k/K;row.append(bank_point(i,sr+reach[i][1]*t,PLAIN-.04+(top-PLAIN+.04)*profile(t)))
        rows[i]=len(verts);verts+=[[round(c,3) for c in p] for p in row]
    W=2*K+4
    for i in rows:
        j=(i+1)%N
        if j in rows:
            a,b=rows[i],rows[j]
            for k in range(W-1):tris+=[[a+k,b+k,b+k+1],[a+k,b+k+1,a+k+1]]
        # the end of a run: down to the fields ahead (or behind) in a rounded nose (drifts-b: it was a cone, whose
        # apex read as a spike and whose flat facets as folded paper)
        for nxt,sign in ((j,1),((i-1)%N,-1)):
            if nxt in rows:continue
            x,n,z,ox,on,tx,tn=frame(i);h=tops[i]-PLAIN;far=max(1.2,2.4*h)
            prev=rows[i];base_row=verts[prev:prev+W]
            STEPS=5
            for q in range(1,STEPS+1):
                f=q/STEPS;shrink=math.sqrt(max(0.,1-f*f))       # a quarter circle seen from above
                row=[]
                for v in base_row:
                    # toward the line's middle as the nose closes, down toward the plain as it falls
                    vx,vy,vz=v;cx,cz=x,n
                    px=cx+(vx-cx)*(.25+.75*shrink)+tx*far*sign*f;pz=cz+(vz-cz)*(.25+.75*shrink)+tn*far*sign*f
                    py=PLAIN-.04+(vy-PLAIN+.04)*(1-f*f)**1.5
                    row.append([round(px,3),round(py,3),round(pz,3)])
                cur=len(verts);verts+=row
                for k in range(W-1):
                    if sign>0:tris+=[[prev+k,cur+k,cur+k+1],[prev+k,cur+k+1,prev+k+1]]
                    else:tris+=[[cur+k,prev+k,prev+k+1],[cur+k,prev+k+1,cur+k+1]]
                prev=cur
    for p in verts:
        x,y,z=p
        if y>PLAIN-SINK:p[1]=round(PLAIN-SINK+(y-PLAIN+SINK)*clearance(x,z),4)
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
       dict(name='Grounds embankment',material='Ice blue',collide=True,snow=True,vertices=bank[0],triangles=bank[1],normals=__import__('snow_caps').smooth_normals(bank[0],bank[1])),
       dict(name='Grounds gallery deck',material='Fresh snow',collide=True,snow=True,vertices=deck[0],triangles=deck[1]),
       dict(name='Grounds gallery fascia',material='Oak',collide=False,vertices=fascia[0],triangles=fascia[1]),
       dict(name='Grounds gallery timber',material='Walnut',collide=True,vertices=timber[0],triangles=timber[1])]
from passage import cut_drifts
cut_drifts(parts[0])
# The yard sits 31 cm above the plain, so its snow is a separate skin.
# Use the same triangles for the shader, footing, paw prints and snowballs.
def station_snow():
    x0,z0,x1,z1=YARD
    # From the garden crossing to the shop, then between the photo lodge
    # and the freight pile, with a short branch to the north-facing door.
    walks=[[(15.,-20.8),(17.4,-23.1),(17.5,-25.1),(17.4,-27.),(18.,-28.23),
            (19.63,-29.14),(20.55,-30.28),(20.72,-31.8),(19.66,-34.92),
            (19.84,-37.6),(21.2,-40.9),(25.7,-42.8)],[(17.4,-27.),(17.2,-30.)],
           [(17.6,-24.2),(20.7,-21.7),(25.9,-21.9)]]
    paths=[(a,b) for walk in walks for a,b in zip(walk,walk[1:])]
    # Follow the outside of the rail bed as it swings out of the yard.
    rail=[at(i,ROAD[1],0) for i in range(N)]
    def track_edge(z):
        return max(a[0]+(b[0]-a[0])*(z-a[2])/(b[2]-a[2])
                   for a,b in zip(rail,rail[1:]+rail[:1]) if min(a[2],b[2])<=z<max(a[2],b[2]))
    def cover(x,z,edge):
        def box(l,s,r,n):
            return max(l-x,x-r,s-z,z-n)
        # Leave the station canopies, stall awning, menu and the firewood
        # clear. A return to the log pile must land on its original level.
        bare=min(box(18.82,-26.65,22.11,-23.33),box(18.86,-27.32,19.23,-26.71),
                 box(19.55,-27.94,20.61,-26.85),box(20.42,-27.12,21.64,-26.65))
        bare+=.22*(wobble((z+x)*2.45,735)-.5)
        # EstatePhotoBooth builds this after the map loads. Follow its
        # 4.65 x 3.26 canopy, keeping the boards, sill and posing rug dry.
        bare=min(bare,box(14.875,-33.23,19.525,-29.97))
        wind=wobble(z*.84+x*.19,731)*.6+wobble((x-z)*.57,732)*.4
        # The plough leaves a scalloped shoulder just over the outer edge
        # of the tiled platform. Retain the central lane and the crossing.
        canopy=min(abs(z+17.1),abs(z+42.7))
        platform=25.54+.78*smooth(2.58,3.55,canopy)+.38*(wind-.5)
        lane=abs(z+20.34)-.68+.23*(wobble(x*1.5,733)-.5)
        side=max(min(platform-x,lane),x-edge)
        clearance=min(bare,side,x-x0,x1-x,z-z0,z1-z)
        distance=min(seg_dist(x,z,a,b)[0] for a,b in paths)
        packed=1-smooth(.49,1.17,distance+.32*(wind-.5))
        # Windrows along the railings, the cleared crossings, and a few
        # soft wind-scoured ripples on the open side of the platform.
        wave=wobble(.77*x+.35*z+.24*math.sin(z*1.9),734)
        depth=.031+.037*wave+.031*wind
        fence=min(box(13.48,-48,13.87,-27.43),box(33.18,-46.5,33.5,-16))
        depth+=.18*wind*(1-smooth(.1,1.32,fence))
        depth=depth*(1-.74*packed)+.05*wind*math.exp(-((distance-1.28)/.43)**2)
        depth+=.125*(.56+wind)*math.exp(-((side-.52)/.56)**2)
        # The shop cat, cart and luggage stand on shallower packed snow.
        depth*=.27+.73*smooth(.1,1.15,min(bare,math.hypot(x-23.5,z+31.5)-.72,
                                            math.hypot(x-21.5,z+35)-.62,math.hypot(x-26.3,z+49.4)-.32))
        depth+=.028*wind*math.exp(-((bare-.49)/.38)**2)
        return -.012+(depth+.012)*smooth(0,.51,clearance),packed
    # The normal wind, contact shade and compressed path channels of the
    # ground mask also apply here. The field below has already been baked.
    for k,x,z in cells(*YARD):
        if x0<x<x1 and z0<z<z1:
            h,path=cover(x,z,track_edge(z))
            height[k]=max(0,h)
            trodden[k]=max(trodden[k],path*.86)
    # Bury each open edge in the stone rather than leaving a floating lip
    # or a second coplanar face. Don't span bare areas with hidden triangles.
    vertices=[];faces=[];ids={}
    def point(p):
        if p not in ids:
            ids[p]=len(vertices)
            vertices.append(p)
        return ids[p]
    def triangle(a,b,c):
        if max(a[1],b[1],c[1])>0:faces.append([point(a),point(b),point(c)])
    for j in range(4*int(z1-z0)+1):
        z=z0+j*.25;edge=track_edge(z)
        row=[]
        for i in range(4*int(x1-x0)+1):
            x=x0+i*.25
            y=round(cover(x,z,edge)[0],3)
            row.append((x,y or -.001,z))
            if i and j:
                a,b,c,d=last[i-1],row[i-1],row[i],last[i]
                if (i+j)%2:triangle(a,b,c);triangle(c,d,a)
                else:triangle(b,c,d);triangle(d,a,b)
        last=row
    # The yard and the fields share a material, a draw call and a physics
    # mesh. Keep the vertices separate so the ramp below the slab cannot
    # pull down its surface normals or weld to the exposed snow.
    field=parts[0]
    offset=len(field['vertices'])
    field['vertices'].extend(vertices)
    field['triangles'].extend([[offset+a,offset+b,offset+c] for a,b,c in faces])
    field['normals'].extend(__import__('snow_caps').smooth_normals(vertices,faces))
station_snow()
from snow_margins import add_margins
add_margins(parts[0],cab)
from snow_frames import courtyard
courtyard(cab,parts[0])
import trackside
trackside.drift(parts[0])
# ---- the snow's mask (drifts-b), read by the Snow shader in the grounds' frame, a texel per grid point:
# R contact shade (dark where snow meets a wall, a rail, a trunk, a post), G trodden, B exposed to the wind (windward
# faces rippled, lee faces smooth), A crest (convex: a soft rim of light). Mod/Grounds/snowmask.png.
import zlib
contact=[1.]*(NX*NZ)
def shade(k,d,reach=.9,deep=.42):contact[k]=min(contact[k],1-deep*(1-sstep(d/reach)))
for a,b,out_,H,kind in walls:
    for k,x,z in cells(min(a[0],b[0])-1.2,min(a[1],b[1])-1.2,max(a[0],b[0])+1.2,max(a[1],b[1])+1.2):shade(k,seg_dist(x,z,a,b)[0],1.1 if kind=='wall' else .6,.45 if kind=='wall' else .3)
for c in cab['colliders']:
    nm=c.get('name','')
    if nm in('Tree trunk','Grounds spruce','Grounds lamp post','Grounds line lantern','Archive rail post','Lantern post','Queue post','Snow shed pier') or nm.startswith('Grounds '):
        x,_,z=c['center'];w,_,dz=c['size'];r=max(w,dz)/2
        for k,X,Z in cells(x-r-1,z-r-1,x+r+1,z+r+1):shade(k,max(0.,math.hypot(X-x,Z-z)-r),.75,.4)
for x0,z0,x1,z1 in [rect(c) for c in floors]:
    for k,x,z in cells(x0-1.2,z0-1.2,x1+1.2,z1+1.2):
        dd=max(x0-x,x-x1,z0-z,z-z1)
        if dd>0:shade(k,dd,1.,.35)
def Hgt(i,j):return height[min(NZ-1,max(0,j))*NX+min(NX-1,max(0,i))]
pix=bytearray()
for j in range(NZ-1,-1,-1):
    pix.append(0)
    for i in range(NX):
        k=j*NX+i
        hx=(Hgt(i+1,j)-Hgt(i-1,j))/(2*G);hz=(Hgt(i,j+1)-Hgt(i,j-1))/(2*G)
        du=hx*WIND[0]+hz*WIND[1]          # >0: the ground rises downwind: a face the wind strikes
        exposed=min(1.,max(0.,.55+2.6*du)) if height[k]>.02 else .55
        lap=(Hgt(i+1,j)+Hgt(i-1,j)+Hgt(i,j+1)+Hgt(i,j-1)-4*height[k])/(G*G)
        crest=min(1.,max(0.,-lap*.55)) if height[k]>.05 else 0.
        pix+=bytes((int(255*contact[k]),int(255*min(1,trodden[k])),int(255*exposed),int(255*crest)))
def chunk(t,d):return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
png=b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',NX,NZ,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(bytes(pix),9))+chunk(b'IEND',b'')
(ROOT/'Mod/Grounds/snowmask.png').write_bytes(png)
# ---- caps and icicles (drifts-b, Authoring/snow_caps.py): visual only
import snow_caps
cap_parts,cap_summary=snow_caps.build(layout,cab)
for name,material,cv,cf,cn in cap_parts:
    if cf:parts.append(dict(name=name,material=material,collide=False,vertices=cv,triangles=up(cv,cf) if 'caps' in name else cf,normals=cn))
print('caps and icicles:',', '.join(f'{k} {v}' for k,v in cap_summary.items()),'; triangles',sum(len(p[3]) for p in cap_parts))
# crests the wind lifts spindrift off (drifts-b, Mod/SnowSurface.cs Spindrift): one point per 1.2 m square at most
crest_pts={}
for j in range(1,NZ-1):
    for i in range(1,NX-1):
        k=j*NX+i
        if height[k]<.22 or indoors[k]:continue
        lap=(height[k+1]+height[k-1]+height[k+NX]+height[k-NX]-4*height[k])/(G*G)
        if -lap*.55<.45:continue
        key=(int((X0+i*G)//1.2),int((Z0+j*G)//1.2))
        if key not in crest_pts or crest_pts[key][1]<height[k]:crest_pts[key]=((round(X0+i*G,2),round(drift_y(k),2),round(Z0+j*G,2)),height[k])
print('spindrift crests',len(crest_pts))
out=dict(cut=[dict(part='Trestle towers and windbreaks',material='Mountain')],parts=parts,
         crests=[v[0] for v in crest_pts.values()],mask=[round(X0-G/2,3),round(Z0-G/2,3),round(X0+(NX-.5)*G,3),round(Z0+(NZ-.5)*G,3)])
trackside.bare(parts)
(ROOT/'Mod/Grounds/terrain.json').write_text(json.dumps(out,separators=(',',':'))+'\n')
print('drifts',len(parts[0]['vertices']),'vertices',len(parts[0]['triangles']),'triangles;',trees,'trees,',smalls,'small things,',mounds,'cells of swell,',len(walls),'walls')
print('embankment',len(bank[0]),'vertices',len(bank[1]),'triangles; gallery',len(deck[1]),'+',len(fascia[1]),'+',len(timber[1]),'triangles')
print('highest drift',round(max(height),2),'m; bank reaches',round(min(min(r) for r,t in zip(reach,tops) if t is not None),2),'..',round(max(max(r) for r in reach),2),'m')
for w in warnings:print('Check bank clearance near sample',w[0],'side',w[1],'height',w[2],'clear from the road',w[3])
if '--plan' in sys.argv:
    prefix=sys.argv[sys.argv.index('--plan')+1]
    with open(prefix+'-drifts.pgm','wb') as f:
        f.write(b'P5 %d %d 255\n'%(NX,NZ))
        f.write(bytes(min(255,int(height[(NZ-1-j)*NX+i]/.7*255)) if not indoors[(NZ-1-j)*NX+i] else 40 for j in range(NZ) for i in range(NX)))
