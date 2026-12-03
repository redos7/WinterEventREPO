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
RADIUS={'Bench':1.5,'LogSeat':1.4,'Campfire':2.2,'MarketStall':4.5,'FreightPile':2.0,'LuggageCart':1.6,'Signpost':.9,'Sled':1.2,'Sleigh':2.2,'FirewoodStack':1.6,'SnowmanTall':1.6,'SnowmanSmall':1.4}
circles=[(p['at'][0],p['at'][1],RADIUS.get(p['model'],1.5)*p.get('scale',1)) for p in layout['props']]
circles+=[(x,z,.7) for x,z in layout['lamps']]
# Where the tests set people down, the snowmen's own field, and where the snowfall's tests look for open snow.
circles+=[(36.3,-23.6,4.),(17.3,-26.,4.),(-2.,-46.6,3.5),(-12.5,25.,3.),(27.4,-18.6,3.),(-40.,-22.,2.),(-8.,32.,2.),(18.,-57.,2.)]
# Moraine rocks (scenic_line.scenery).
circles+=[(x,z,5.5) for x,z in [(-48,-42),(-53,-35),(-30,-70),(15,36),(46,16),(-18,35)]]
# (and the strip of bare plain west of the trestle that the server's tests walk and jump on: world.rs stock_feel)
rects=[rect(c,.15) for c in floors]+[(33.5,-34.,42.5,-18.),YARD,(-42.5,-51.,-37.5,-26.)]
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
for cx,cz,r in circles:
    for k,x,z in cells(cx-r-1.5,cz-r-1.5,cx+r+1.5,cz+r+1.5):mask[k]=min(mask[k],smooth(r,r+1.5,math.hypot(x-cx,z-cz)))
for x0,z0,x1,z1 in rects:
    for k,x,z in cells(x0-1,z0-1,x1+1,z1+1):
        out=max(x0-x,x-x1,z0-z,z-z1);mask[k]=min(mask[k],smooth(0,.6,out))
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
    if any(math.hypot(x-cx,z-cz)<r*.55 for cx,cz,r in circles[:len(layout['props'])+len(layout['lamps'])]):return True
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

# ---- drifts
WIND=(.8,-.6)
def add(k,h):
    if h>0:acc[k]+=h**4
def wall(a,b,out,height,width,seed):
    """Snow banked against a wall from a to b, out to one side."""
    L=math.dist(a,b);ux,uz=(b[0]-a[0])/L,(b[1]-a[1])/L;nx,nz=out
    x0=min(a[0],b[0])-width*1.5-.5;x1=max(a[0],b[0])+width*1.5+.5;z0=min(a[1],b[1])-width*1.5-.5;z1=max(a[1],b[1])+width*1.5+.5
    for k,x,z in cells(x0,z0,x1,z1):
        s=(x-a[0])*ux+(z-a[1])*uz;d=(x-a[0])*nx+(z-a[1])*nz
        if s<-.4 or s>L+.4 or d<-.25:continue
        w=width*(.75+.5*wobble(s/2.3,seed));hh=height*(.8+.4*wobble(s/1.7,seed+5))
        end=smooth(-.4,1.8,s)*smooth(-.4,1.8,L-s)
        add(k,hh*end*(1-smooth(0,w,max(0.,d))))
def mound(cx,cz,height,along,across,turn):
    c,s=math.cos(turn),math.sin(turn);r=max(along,across)*2.6
    for k,x,z in cells(cx-r,cz-r,cx+r,cz+r):
        u=((x-cx)*c+(z-cz)*s)/along;v=(-(x-cx)*s+(z-cz)*c)/across;q=u*u+v*v
        if q<9:add(k,height*math.exp(-q))
walls=[((-7.5,-7.4),(-7.5,7.5),(-1,0),.65,2.4),((7.5,-7.4),(7.5,7.5),(1,0),.6,2.2),((-7.5,7.5),(7.5,7.5),(0,1),.7,2.6),
       ((-21,-7.5),(-7.5,-7.5),(0,1),.65,2.4),((7.5,-7.5),(14.5,-7.5),(0,1),.6,2.2),((-25,-10),(-21,-10),(0,1),.6,2.1),
       ((-25,-14),(-25,-10),(-1,0),.6,2.2),((-21,-10),(-21,-7.5),(-1,0),.55,1.8),((-25,-14),(-13.5,-14),(0,-1),.6,2.2),
       ((-13.4,-27.4),(-13.4,-14),(-1,0),.4,1.5),((-13,-35.5),(-13,-27.5),(-1,0),.6,2.2),((-13,-35.5),(-4,-35.5),(0,-1),.65,2.4),
       ((4,-35.5),(13,-35.5),(0,-1),.65,2.4),((-4,-41.5),(-4,-35.5),(-1,0),.5,1.8),((4,-41.5),(4,-35.5),(1,0),.5,1.8),
       ((13.6,-48),(13.6,-35.6),(-1,0),.32,1.3),((33.4,-46.5),(33.4,-35),(1,0),.32,1.3)]
for n,(a,b,out,h,w) in enumerate(walls):wall(a,b,out,h,w,100+n)
def foot_at(k):
    i=track[k][1];return max(shoulder[i][q]+reach[i][q] for q in (0,1)) if tops[i] is not None else 5.
rng=random.Random(2017);trees=0
for c in cab['colliders']:
    if c.get('name') not in ('Tree trunk','Grounds spruce'):continue
    x,_,z=c['center']
    if not (X0+2<x<X1-2 and Z0+2<z<Z1-2):continue
    k=int(round((z-Z0)/G))*NX+int(round((x-X0)/G))
    if track[k][0]<foot_at(k)+1. or mask[k]<.5 or indoors[k]:continue
    h=.22+.16*rng.random();turn=math.atan2(WIND[1],WIND[0])+rng.uniform(-.3,.3)
    mound(x+WIND[0]*.9,z+WIND[1]*.9,h,1.3+.6*rng.random(),.6+.25*rng.random(),turn)
    mound(x,z,.13,.75,.75,0);trees+=1
mounds=0
for gz in [Z0+2+2.6*n for n in range(int((Z1-Z0-3)/2.6))]:
    for gx in [X0+2+2.6*n for n in range(int((X1-X0-3)/2.6))]:
        x,z=gx+rng.uniform(-1.1,1.1),gz+rng.uniform(-1.1,1.1);k=int(round((z-Z0)/G))*NX+int(round((x-X0)/G))
        if rng.random()>.55 or mask[k]<.95 or indoors[k] or track[k][0]<foot_at(k)+2.:continue
        mound(x,z,.08+.17*rng.random(),1.4+1.3*rng.random(),.9+.8*rng.random(),math.atan2(WIND[1],WIND[0])+rng.uniform(-.5,.5));mounds+=1
height=[0.]*(NX*NZ)
for k in range(NX*NZ):
    if acc[k]>0 and not indoors[k]:
        i=track[k][1];d=track[k][0]
        # nothing lies on the bank or under the trestle: drifts end where the bank's foot does
        foot=max(shoulder[i][q]+reach[i][q] for q in (0,1)) if tops[i] is not None else 5.5
        height[k]=acc[k]**.25*mask[k]*smooth(foot+.3,foot+2.,d)

# ---- meshes
SINK=.03
def grid_mesh():
    verts=[];tris=[];index={}
    def v(i,j):
        k=j*NX+i
        if k not in index:
            index[k]=len(verts);h=height[k]
            verts.append([round(X0+i*G,3),round(PLAIN-SINK+h if h>.004 else PLAIN-.05,3),round(Z0+j*G,3)])
        return index[k]
    for j in range(NZ-1):
        for i in range(NX-1):
            ks=[j*NX+i,j*NX+i+1,(j+1)*NX+i+1,(j+1)*NX+i]
            if max(height[k] for k in ks)<=SINK+.004:continue
            a,b,c,d=v(i,j),v(i+1,j),v(i+1,j+1),v(i,j+1)
            # (clockwise seen from above: Unity's front faces up)
            if abs(height[ks[0]]-height[ks[2]])<abs(height[ks[1]]-height[ks[3]]):tris+=[[a,d,c],[a,c,b]]
            else:tris+=[[a,d,b],[b,d,c]]
    return verts,tris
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
drifts=grid_mesh();drifts=(drifts[0],up(*drifts));bank=bank_mesh();(deck,fascia,timber)=gallery()
parts=[dict(name='Grounds drifts',material='Ice blue',collide=True,snow=True,vertices=drifts[0],triangles=drifts[1]),
       dict(name='Grounds embankment',material='Ice blue',collide=True,snow=True,vertices=bank[0],triangles=bank[1]),
       dict(name='Grounds gallery deck',material='Fresh snow',collide=True,snow=True,vertices=deck[0],triangles=deck[1]),
       dict(name='Grounds gallery fascia',material='Oak',collide=False,vertices=fascia[0],triangles=fascia[1]),
       dict(name='Grounds gallery timber',material='Walnut',collide=False,vertices=timber[0],triangles=timber[1])]
out=dict(cut=[dict(part='Trestle towers and windbreaks',material='Mountain')],parts=parts)
(ROOT/'Mod/Grounds/terrain.json').write_text(json.dumps(out,separators=(',',':'))+'\n')
print('drifts',len(drifts[0]),'vertices',len(drifts[1]),'triangles;',trees,'trees,',mounds,'mounds,',len(walls),'walls')
print('embankment',len(bank[0]),'vertices',len(bank[1]),'triangles; gallery',len(deck[1]),'+',len(fascia[1]),'+',len(timber[1]),'triangles')
print('highest drift',round(max(height),2),'m; bank reaches',round(min(min(r) for r,t in zip(reach,tops) if t is not None),2),'..',round(max(max(r) for r in reach),2),'m')
for w in warnings:print('NOTE: the bank buries something: sample',w[0],'side',w[1],'height',w[2],'clear from the road',w[3])
if '--plan' in sys.argv:
    prefix=sys.argv[sys.argv.index('--plan')+1]
    with open(prefix+'-drifts.pgm','wb') as f:
        f.write(b'P5 %d %d 255\n'%(NX,NZ))
        f.write(bytes(min(255,int(height[(NZ-1-j)*NX+i]/.7*255)) if not indoors[(NZ-1-j)*NX+i] else 40 for j in range(NZ) for i in range(NX)))
