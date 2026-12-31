"""The train's snow tunnel south-west of the pond (it takes the place of starfall_route.py's lantern snow shed, 16 m, over
points 76 to 94). It begins behind the sleigh's crossing, which stays open, and ends on the western bend, s 59.65 to 99.2:
  - the hall, s 59.65 to 80.2: a gabled roof, boards on the mountain's side, a parapet to the pond;
  - the arcade, s 80.2 to 99.2, past the great tree's square: lower and narrower, tall arches towards the tree, its roof
    falling away from the square, so that neither snow nor ice comes down there; from s 93 it stands on the trestle.

    python3 Authoring/snow_tunnel.py            writes Mod/Grounds/tunnel.json and its banks of snow into terrain.json
    python3 Server/export_map.py . --props-only then takes its boxes, banks and floor into the world's map
    ... snow_tunnel.py --short                  the hall alone, to point 95 (for comparison only)

The estate's model is not touched (its hash is the map's identity). The client draws this file (Mod/SnowTunnel.cs) and
leaves the old shed out when the world says it has `snow_tunnel`; the old shed's lips of snow and icicles, which
snow_caps.py baked into terrain.json, are kept there under `shed` for a world that does not.
Measure: the map's own, x east, y up, z north. s: metres along the rail (Mod/ScenicTrack.cs), o: metres beside it, positive
outwards (the mountain's side), h: metres over the rail bed. A front face is the one its right-handed normal points out of.
The free profile (a coach's corners, and a rider who leans 0.75 m out of it): 1.97 m either way at most, the coach's snowy
roof 4.03 m over the rail bed, 0.11 m more at its ends where the line climbs.
"""
import json,math,pathlib,random,sys
from bisect import bisect_right
HERE=pathlib.Path(__file__).resolve().parent;ROOT=HERE.parent;sys.path.insert(0,str(HERE))
from scenic_line import POINTS

SHORT='--short' in sys.argv
class Section:
    """A stretch with one roof. out, inn: the posts' middles; roof(o): the boards' underside; left, right: the eaves."""
    def __init__(self,name,s0,s1,bays,out,inn,roof,left,right):
        self.name,self.s0,self.s1,self.out,self.inn,self.roof,self.left,self.right=name,s0,s1,out,inn,roof,left,right
        self.ribs=[s0+(s1-s0)*k/bays for k in range(bays+1)];self.bays=list(zip(self.ribs,self.ribs[1:]))
RIDGE,EAVE,CREST=-.24,4.54,5.69     # the hall: where the ridge runs, how high the posts are, and the ridge
SLOPE=(CREST-EAVE)/(3.05-RIDGE)
hall=Section('hall',59.65,82.05 if SHORT else 80.20,9 if SHORT else 8,3.05,-3.53,lambda o:CREST-SLOPE*abs(o-RIDGE),-3.99,3.51)
arcade=Section('arcade',80.20,99.20,7,2.45,-2.55,lambda o:4.96-.16*(o+2.55),-2.62,2.95)
SECTIONS=[hall] if SHORT else [hall,arcade]
FROM,TO=SECTIONS[0].s0,SECTIONS[-1].s1
DOORS=[(s-.75,s+.75) for s in ((68.2,) if SHORT else (68.2,78.87,89.7))]      # the walkers' ways through
PARAPET=1.08                        # the wall on the pond's side, open above it
SILL=.95                            # and the arches' sill
STILTS=92.6                         # from here on the line runs on the trestle, and the ground lies up to 3 m below
N=len(POINTS);P=[(x,h,n) for x,n,h in POINTS];S=[0.]
for i in range(N):S.append(S[-1]+math.dist(P[i],P[(i+1)%N]))

def rail(s):
    s%=S[-1];i=min(N-1,bisect_right(S,s)-1);t=(s-S[i])/(S[i+1]-S[i]);a,b=P[i],P[(i+1)%N]
    return tuple(a[k]+(b[k]-a[k])*t for k in range(3))
def way(s):
    """The way the rail runs here, seen from above (as ScenicTrack.Frame, over 1.1 m, evened over the bend's joints)."""
    x=z=0.
    for d in (.35,.8,1.4):
        a,b=rail(s-d),rail(s+d);q=math.hypot(b[0]-a[0],b[2]-a[2]);x+=(b[0]-a[0])/q;z+=(b[2]-a[2])/q
    q=math.hypot(x,z);return x/q,z/q
def at(s,o,h=0.):
    p=rail(s);tx,tz=way(s);return (p[0]-tz*o,p[1]+h,p[2]+tx*o)
def section(s):return SECTIONS[-1] if s>SECTIONS[-1].s0 else SECTIONS[0]

def hashed(i,seed):
    v=(i*374761393+seed*668265263)&0xffffffff;v=((v^(v>>13))*1274126177)&0xffffffff;return (v^(v>>16))/4294967296
def wobble(x,seed):
    i=math.floor(x);f=x-i;f=f*f*(3-2*f);return hashed(i,seed)*(1-f)+hashed(i+1,seed)*f
def step(a,b,x):
    t=min(1.,max(0.,(x-a)/(b-a)));return t*t*(3-2*t)
def add(a,b,k=1.):return tuple(a[q]+b[q]*k for q in range(3))
def sub(a,b):return tuple(a[q]-b[q] for q in range(3))
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def dot(a,b):return sum(a[q]*b[q] for q in range(3))
def unit(a):
    q=math.sqrt(dot(a,a)) or 1.;return tuple(v/q for v in a)
def mix(a,b,t):return tuple(a[q]+(b[q]-a[q])*t for q in range(3))

# ---- the ground: the world's own snow as it lies before the tunnel's banks are laid on it
def ground_grid():
    terrain=json.loads((ROOT/'Mod/Grounds/terrain.json').read_text());cells={}
    banks=terrain.get('tunnel',{}).get('triangles')      # (a second run finds its own banks at the drifts' end)
    for part in terrain['parts']:
        if part['name'] not in ('Grounds drifts','Grounds embankment'):continue
        V=part['vertices'];T=part['triangles']
        if part['name']=='Grounds drifts' and banks is not None:T=T[:banks]
        for t in T:
            a,b,c=[V[k] for k in t]
            if max(a[0],b[0],c[0])<-24 or min(a[0],b[0],c[0])>38 or min(a[2],b[2],c[2])>-46:continue
            for i in range(math.floor(min(a[0],b[0],c[0])),math.floor(max(a[0],b[0],c[0]))+1):
                for j in range(math.floor(min(a[2],b[2],c[2])),math.floor(max(a[2],b[2],c[2]))+1):cells.setdefault((i,j),[]).append((a,b,c))
    for m in json.loads((ROOT/'Server/data/cabaret.json').read_text())['meshes']:
        if m['name']!='Glasswater creek and moraine':continue
        V=m['vertices']
        for t in m['triangles']:
            a,b,c=[V[k] for k in t]
            if max(a[0],b[0],c[0])<-24 or min(a[0],b[0],c[0])>38 or min(a[2],b[2],c[2])>-46:continue
            for i in range(math.floor(min(a[0],b[0],c[0])),math.floor(max(a[0],b[0],c[0]))+1):
                for j in range(math.floor(min(a[2],b[2],c[2])),math.floor(max(a[2],b[2],c[2]))+1):cells.setdefault((i,j),[]).append((a,b,c))
    return cells
CELLS=ground_grid()
def ground(x,z):
    best=-.31
    for a,b,c in CELLS.get((math.floor(x),math.floor(z)),()):
        d=(b[2]-c[2])*(a[0]-c[0])+(c[0]-b[0])*(a[2]-c[2])
        if abs(d)<1e-12:continue
        u=((b[2]-c[2])*(x-c[0])+(c[0]-b[0])*(z-c[2]))/d;v=((c[2]-a[2])*(x-c[0])+(a[0]-c[0])*(z-c[2]))/d;w=1-u-v
        if min(u,v,w)<-1e-6:continue
        best=max(best,u*a[1]+v*b[1]+w*c[1])
    return best
def floor(s,o):
    """The ground's height over the rail bed at (s, o)."""
    p=at(s,o);return ground(p[0],p[2])-p[1]

# ---- shapes: flat faces with four corners of their own, a sheet of wood for whatever is timber
class Part:
    def __init__(self,name,material,smooth=False,**more):self.name,self.material,self.smooth,self.more=name,material,smooth,more;self.v=[];self.t=[];self.uv=[]
    def quad(self,a,b,c,d,out,uv=None):
        n=cross(sub(b,a),sub(c,a));i=len(self.v);uv=uv or [(0,0)]*4
        if dot(n,n)<1e-14:n=cross(sub(c,a),sub(d,a))
        ring=[(a,uv[0]),(b,uv[1]),(c,uv[2]),(d,uv[3])]
        if dot(n,out)<0:ring.reverse()
        for p,q in ring:self.v.append(p);self.uv.append(q)
        self.t+=[(i,i+1,i+2),(i,i+2,i+3)]
    def tri(self,a,b,c,out):
        i=len(self.v);ring=[a,b,c] if dot(cross(sub(b,a),sub(c,a)),out)>=0 else [a,c,b]
        self.v+=ring;self.uv+=[(0,0)]*3;self.t.append((i,i+1,i+2))
    def grid(self,rows,out):
        """A smooth sheet through rows of points that share their corners; `out(row, column)` is the side one sees."""
        i0=len(self.v);W=len(rows[0])
        for r in rows:self.v+=r;self.uv+=[(0,0)]*W
        for r in range(len(rows)-1):
            for k in range(W-1):
                a,b,c,d=i0+r*W+k,i0+r*W+k+1,i0+(r+1)*W+k+1,i0+(r+1)*W+k;n=out(r,k)
                for tri in ((a,b,c),(a,c,d)):
                    A,B,C=[self.v[q] for q in tri];m=cross(sub(B,A),sub(C,A))
                    if dot(m,m)<1e-12:continue
                    self.t.append(tri if dot(m,n)>=0 else (tri[0],tri[2],tri[1]))
wood=Part('Tunnel timber','wood');iron=Part('Tunnel iron','Iron');brass=Part('Tunnel brass','Bronze');panes=Part('Tunnel panes','Glacier glass')
glass=Part('Tunnel lamp glass','Filament honey')
ROWS=8   # the sheet's strips (snow_tunnel_wood.py): 0-2 three browns, 3 weathered grey, 4 dark beam, 5 beam with frost, 6 board with frost, 7 cut ends
def strip(row,length,wide,seed):
    """Corners on a strip of the sheet for a face `length` metres long; its start slides so that no two boards are alike."""
    u=hashed(seed,31);k=length/2.6;v0=(row+.04)/ROWS;v1=(row+.96)/ROWS
    if wide<.5:v1=v0+(v1-v0)*max(.35,min(1.,wide/.24))
    if hashed(seed,37)<.5:v0,v1=v1,v0
    return [(u,v0),(u+k,v0),(u+k,v1),(u,v1)]
SEED=[0]
BARE={5:4,6:0}
def timber(a,b,wide,high,row,up=(0,1,0),ends=True,part=None,bevel=0.,dry=None):
    """A squared timber from a to b, `wide` across and `high` along `up`. dry: the way that looks out of the weather; faces
    turned there, and faces turned down, wear the bare board of a frosted one (BARE)."""
    part=part or wood;SEED[0]+=1;seed=SEED[0];d=unit(sub(b,a));w=unit(cross(d,up));u=cross(w,d);L=math.dist(a,b);w=tuple(v*wide/2 for v in w);u=tuple(v*high/2 for v in u)
    c=[add(add((0,0,0),w,x),u,y) for x,y in ((-1,-1),(1,-1),(1,1),(-1,1))]
    if bevel:
        k=1-bevel;c=[add(add((0,0,0),w,x),u,y) for x,y in ((-k,-1),(k,-1),(1,-k),(1,k),(k,1),(-k,1),(-1,k),(-1,-k))]
    m=len(c)
    for q in range(m):
        p,r=c[q],c[(q+1)%m];out=add(p,r);size=math.dist(p,r)
        way_out=unit(out);kind=BARE.get(row,row) if row in BARE and (way_out[1]<-.4 or dry is None and abs(way_out[1])<.4 or dry is not None and dot(way_out,dry)>-.3 and way_out[1]<.4) else row
        part.quad(add(a,p),add(b,p),add(b,r),add(a,r),out,strip(kind,L,size,seed*7+q) if part is wood else None)
    if ends:
        for e,s in ((a,-1),(b,1)):
            out=tuple(v*s for v in d)
            if m==4:part.quad(*[add(e,p) for p in c],out,[(0.02,.885),(.1,.885),(.1,.99),(.02,.99)] if part is wood else None)
            else:
                for q in range(1,m-1):
                    part.tri(add(e,c[0]),add(e,c[q]),add(e,c[q+1]),out)
                    if part is wood:part.uv[-3:]=[(.03,.90),(.09,.90),(.09,.98)]
def lathe(part,c,profile,sides=8,phase=0.):
    for (y0,r0),(y1,r1) in zip(profile,profile[1:]):
        for q in range(sides):
            a0,a1=[phase+(q+e)*math.tau/sides for e in (0,1)]
            p=[(c[0]+math.cos(a)*r,c[1]+y,c[2]+math.sin(a)*r) for a,r,y in ((a0,r0,y0),(a1,r0,y0),(a1,r1,y1),(a0,r1,y1))]
            m=(a0+a1)/2;slope=(r0-r1);out=(math.cos(m)*(y1-y0),slope,math.sin(m)*(y1-y0))
            if r0<1e-4:part.tri(p[0],p[2],p[3],out)
            elif r1<1e-4:part.tri(p[0],p[1],p[2],out)
            else:part.quad(*p,out)

# ---- the posts, their boxes and the lamps
boxes=[];lamps=[];spots=[]
def solid(name,a,b,wide,y0,y1):
    """An upright box from a to b (seen from above), as Unity and the world turn it: yaw 0 has its length along x."""
    dx,dz=b[0]-a[0],b[2]-a[2];L=math.hypot(dx,dz)
    boxes.append(dict(name=name,center=[round((a[0]+b[0])/2,4),round((y0+y1)/2,4),round((a[2]+b[2])/2,4)],size=[round(L,3),round(y1-y0,3),wide],yaw=round(-math.degrees(math.atan2(dz,dx)),3)))
def post_box(name,s,o,w,y0,y1):
    tx,tz=way(s);p=at(s,o);solid(name,(p[0]-tx*w/2,0,p[2]-tz*w/2),(p[0]+tx*w/2,0,p[2]+tz*w/2),w,y0,y1)
def along(s):return (way(s)[0],0,way(s)[1])
def outer(s):return (-way(s)[1],0,way(s)[0])
def lamp(s,o,h,toward,reach=.40):
    """An oil lamp on a bracket from its post: iron floor and hood, four bars, one glass."""
    q=at(s,o+toward*reach,h);root=at(s,o+toward*.10,h+.36);tip=at(s,o+toward*reach,h+.36)
    timber(root,tip,.045,.045,0,part=iron);timber(at(s,o+toward*.11,h+.10),at(s,o+toward*(reach-.10),h+.34),.03,.03,0,part=iron)
    lantern(q)
def lantern(q,k=1.):
    lathe(iron,q,[(-.20*k,.0),(-.20*k,.13*k),(-.155*k,.145*k),(-.12*k,.10*k),(-.12*k,0)]);lathe(brass,q,[(.13*k,0),(.13*k,.155*k),(.165*k,.16*k),(.25*k,.06*k),(.30*k,.03*k),(.36*k,.018*k),(.36*k,0)])
    for e in range(4):
        x=.108*k*math.cos(e*math.pi/2+.4);z=.108*k*math.sin(e*math.pi/2+.4);timber((q[0]+x,q[1]-.13*k,q[2]+z),(q[0]+x,q[1]+.14*k,q[2]+z),.02,.02,0,part=iron,ends=False)
    lathe(glass,q,[(-.12*k,0),(-.115*k,.055*k),(-.05*k,.088*k),(.03*k,.082*k),(.10*k,.045*k),(.125*k,0)]);lamps.append([round(v,3) for v in q])
def foot(s,o):return floor(s,o)-.35
def door_in(bay):return next((d for d in DOORS if bay[0]<d[0]<bay[1]),None)
def board(a,b,tall,row,ends=False,thick=.036,dry=None):timber(a,b,thick,tall,row,ends=ends,dry=dry)
def planks(s0,s1,o,h0,h1,seed,frost=0.,cuts=(),gaps=0.,most=.55):
    """Boards lying one over another from h0 to h1 between two posts. cuts: (from s, to s, from h, to h) left open.
    Whole boards are left out there; returned is how high the opening really is."""
    h=h0;k=0;opened=[9.,-9.]
    while h<h1-.03:
        q=seed*131+k;tall=min(.19+.06*hashed(q,12),h1-h);row=[0,0,1,2,3,1][int(hashed(q,13)*6)]
        if h<frost and hashed(q,14)<most or hashed(q,14)<.05:row=6
        out=.02*hashed(q,15);runs=[(s0,s1)]
        for a0,a1,g0,g1 in cuts:
            if g0<h+tall/2<g1:opened=[min(opened[0],h),max(opened[1],h+tall)];runs=[r for x,y in runs for r in ((x,min(y,a0)),(max(x,a1),y)) if r[1]-r[0]>.05]
        if not cuts and .9<h<h1-.6 and hashed(q,16)<gaps:c=s0+(s1-s0)*(.3+.4*hashed(q,17));runs=[(s0,c-.22),(c+.30,s1)]      # a broken board: a gap, no way through
        for x,y in runs:board(at(x-.02,o+out,h+tall/2+.014*(hashed(q,18)-.5)),at(y+.02,o+out,h+tall/2+.014*(hashed(q,19)-.5)),tall-.012,row,ends=len(runs)>1,dry=tuple(v*(-1 if o>0 else 1) for v in outer((x+y)/2)))
        h+=tall;k+=1
    return opened
def ceiling(sec,s0,s1,b):
    """The boards one sees from below, purlins under them and a fascia along each eave."""
    span=sec.right-sec.left;count=round(span/.225);wide=span/count
    for k in range(count):
        q=b*997+k;lo,hi=sec.left+k*wide+.007,sec.left+(k+1)*wide-.007;row=[0,1,2,0,1,3][int(hashed(q,5)*6)]
        parts=[(lo,hi)] if sec is not hall or not lo<RIDGE<hi else [(lo,RIDGE),(RIDGE,hi)]
        for x,y in parts:
            j0,j1=.012*hashed(q,8),.012*hashed(q,9);c=[at(s,o,sec.roof(o)-d) for s,o,d in ((s0,x,j0),(s1,x,j1),(s1,y,j1),(s0,y,j0))];wood.quad(*c,(0,-1,0),strip(row,s1-s0,wide,q))
    places=((RIDGE,.22),(sec.out-.02,.20),(sec.inn+.02,.20),((sec.out+RIDGE)/2,.13),((sec.inn+RIDGE)/2,.13)) if sec is hall else ((sec.out-.02,.20),(.75,.13),(-.95,.13))
    for o,sz in places:
        h=sec.roof(o)-(.10 if sz<.2 else .06);timber(at(s0,o,h),at(s1,o,h),sz*.8,sz,4,ends=False)
    for e,d in ((sec.left,-1),(sec.right,1)):timber(at(s0,e+d*.012,sec.roof(e)+.045),at(s1,e+d*.012,sec.roof(e)+.045),.035,.17 if d>0 or sec is hall else .30,6 if hashed(b*2+d,11)<.5 and d>0 else 1,ends=False)
def box_wall(name,s0,s1,o,wide,h0,h1):
    a,b=at(s0,o),at(s1,o);solid(name,a,b,wide,min(a[1],b[1])+h0,max(a[1],b[1])+h1)

# ---- the hall
OUT,IN=hall.out,hall.inn
for n,s in enumerate(hall.ribs):
    first=n==0;last=n==len(hall.ribs)-1;w=.44 if first else .34 if last else .25;row=5 if first or last else 4;tx,tz=way(s)
    for o,toward in ((OUT,-1),(IN,1)):
        p,q=at(s,o,foot(s,o)),at(s,o,EAVE);timber(p,q,w,w,row if o==OUT or first or last else 4,up=outer(s),bevel=.16,dry=along(s) if first else None);post_box('Snow tunnel post',s,o,round(w+.04,3),p[1],q[1])
        # the knee from the post to the rafter, clear of whoever leans out of a coach (2.0 m) and of the coach's roof (4.05 m)
        timber(at(s,o+toward*.08,3.22),at(s,o+toward*1.18,hall.roof(o+toward*1.18)-.17),.15,.15,4,up=along(s))
        end=o-toward*.36;timber(at(s,RIDGE,CREST-.12),at(s,end,hall.roof(end)-.12),.30 if first or last else .18,  .30 if first or last else .24,row,dry=along(s) if first else None)
        if first or last:lathe(iron,at(s,o,3.02),[(0,w*.70),(.09,w*.70)],8,.39)
    if not first:timber(at(s,RIDGE-1.05,CREST-.62),at(s,RIDGE+1.05,CREST-.62),.12,.16,4)      # the collar tie, 5.0 m over the rail
    if n%2==1 and not last:lamp(s,OUT,2.78,-1);spots.append(s);lamp(s,IN,2.78,1);spots.append(s)
for b,(s0,s1) in enumerate(hall.bays):
    ceiling(hall,s0,s1,b);door=door_in((s0,s1));face=OUT+.15;g=[min(floor(s,face+d) for d in (0,.25)) for s in (s0,s1)];low=min(g)-.22
    # the mountain's side: boards from the ground to the eaves, nailed to the posts' outer faces; a window in every third bay
    window=not door and b%3==1;w0,w1,h0,h1=(s0+s1)/2-.48,(s0+s1)/2+.48,1.62,2.46
    if door:w0,w1,h0,h1=door[0],door[1],-9,2.34
    opened=planks(s0,s1,face,low,EAVE+.04,300+b,max(g)+.75,[(w0,w1,h0,h1)] if window or door else (),.05)
    if window:h0,h1=opened
    if door:h1=opened[1]-.10
    if window:
        for y in (h0,h1):timber(at(w0-.08,face-.01,y),at(w1+.08,face-.01,y),.13,.09,2)
        for a0 in (w0,w1):timber(at(a0,face-.01,h0),at(a0,face-.01,h1),.13,.09,2,up=along(a0))
        c=(w0+w1)/2;timber(at(c,face,h0),at(c,face,h1),.05,.04,2,up=along(c));timber(at(w0,face,(h0+h1)/2),at(w1,face,(h0+h1)/2),.04,.05,2)
        for d in (1,-1):panes.quad(*[at(s,face+d*.012,y) for s,y in ((w0,h0),(w1,h0),(w1,h1),(w0,h1))],tuple(v*d for v in outer(c)))
    ends=[(s0,s1)] if not door else [(s0,door[0]),(door[1],s1)]
    for a0,a1 in ends:box_wall('Snow tunnel wall',a0,a1,face,.16,low,EAVE)
    if door:
        for d in door:timber(at(d,face-.02,floor(d,face)-.2),at(d,face-.02,h1+.10),.17,.17,2,up=along(d))
        timber(at(door[0]-.22,face-.02,h1+.10),at(door[1]+.22,face-.02,h1+.10),.20,.20,5);box_wall('Snow tunnel wall',door[0],door[1],face,.16,h1+.05,EAVE)
    # the pond's side: a parapet of boards on short posts with a rail on top, open above
    face=IN-.13
    for a0,a1 in ends:
        g=min(floor(a0+(a1-a0)*k/4,face-.05) for k in range(5));planks(a0,a1,face,g-.2,PARAPET-.02,400+b*2+(a0>s0),g+.5)
        timber(at(a0-.03,IN,PARAPET),at(a1+.03,IN,PARAPET),.27,.09,2);m=max(1,round((a1-a0)/1.3))
        for q2 in range(1,m):s=a0+(a1-a0)*q2/m;timber(at(s,IN,foot(s,IN)),at(s,IN,PARAPET-.04),.13,.13,4,up=along(s))
        box_wall('Snow tunnel parapet',a0,a1,IN,.28,g-.2,PARAPET+.05)
def newels(door,o):
    for d in door:timber(at(d,o,foot(d,o)),at(d,o,1.42),.18,.18,5,up=along(d),bevel=.2);post_box('Snow tunnel post',d,o,.2,at(d,o,foot(d,o))[1],at(d,o,1.42)[1])
for d in DOORS:
    if d[1]<hall.s1:newels(d,IN)

# ---- the arcade past the great tree
def arch(s0,s1,o,spring,crown,top,thick=.13):
    """An arched opening between two posts: the arc's own timber, and boards over its shoulders up to the beam."""
    a,b=s0+.09,s1-.09;m=(a+b)/2;half=(b-a)/2;K=12;pts=[(m-half*math.cos(math.pi*k/K),spring+(crown-spring)*math.sin(math.pi*k/K)) for k in range(K+1)]
    for (x,y),(u,v) in zip(pts,pts[1:]):
        def out(sx,h):q=at(sx,o,h);c=at(m,o,spring);return sub(q,c)
        for side in (1,-1):
            f=o+side*thick/2;wood.quad(at(x,f,y),at(u,f,v),at(u,f,min(v+.17,top)),at(x,f,min(y+.17,top)),tuple(w*side for w in outer(m)),strip(5 if side<0 else 4,.5,.2,int(x*77)+side))
            if min(y,v)+.17<top:
                g=o+side*thick*.32;q=int(x*31)+side*5;wood.quad(at(x,g,min(y+.15,top)),at(u,g,min(v+.15,top)),at(u,g,top),at(x,g,top),tuple(w*side for w in outer(m)),strip([0,1,2][q%3],.6,.3,q))
        mid=(x+u)/2;n=sub(at(m,o,spring-.4),at(mid,o,(y+v)/2));wood.quad(at(x,o-thick/2,y),at(u,o-thick/2,v),at(u,o+thick/2,v),at(x,o+thick/2,y),n,strip(4,.5,.13,int(x*53)))
floor_v=[];floor_t=[]
LOGS=(84.15,86.8)          # between these the arcade is nearer than 8.62 m to the great tree: the log wall of its square stands there, 0.3 to 0.5 m over the rail bed
def on_logs(s):return LOGS[0]<s<LOGS[1]
if not SHORT:
    A=arcade
    for n,s in enumerate(A.ribs):
        first=n==0;last=n==len(A.ribs)-1;w=.34 if last else .22;tx,tz=way(s)
        for o,toward in ((A.out,-1),(A.inn,1)):
            if first and o==A.inn or first:pass
            h=A.roof(o)-.06;p,q=at(s,o,foot(s,o)),at(s,o,h);stands=.50 if o==A.inn and on_logs(s) else None          # (on the heads of the square's log wall, great_tree.json: there it is nearer than its foot would be)
            if stands:p=at(s,o,stands)
            timber(p,q,w,w,5 if last else 4,up=outer(s),bevel=.16,dry=tuple(-v for v in along(s)) if last else None);post_box('Snow tunnel post',s,o,round(w+.02,3),at(s,o,foot(s,o))[1],q[1])
        timber(at(s,A.left+.02,A.roof(A.left)-(.10 if not last else -.05)),at(s,A.right-.02,A.roof(A.right)-(.10 if not last else -.05)),.30 if last else .16,.20 if not last else .34,5 if last else 4,dry=tuple(-v for v in along(s)) if last else None)
        timber(at(s,A.out-.06,3.05),at(s,A.out-.62,A.roof(A.out-.62)-.18),.12,.12,4,up=along(s))
        if s>STILTS:      # on the trestle: a strut from the foot of the post to the deck's edge
            timber(at(s,A.out,foot(s,A.out)+1.3),at(s,1.45,-.30),.13,.13,4,up=along(s));timber(at(s,A.inn-.02,foot(s,A.inn)+1.3),at(s,-2.1,-.32),.12,.12,4,up=along(s))
    for b,(s0,s1) in enumerate(A.bays):
        ceiling(A,s0,s1,60+b);door=door_in((s0,s1));face=A.out+.13
        ends=[(s0,s1)] if not door else [(s0,door[0]),(door[1],s1)]
        # the mountain's side: boards from the ground, or from below the deck where the line runs on the trestle
        g=[floor(s0+(s1-s0)*k/4,face+.1) for k in range(5)];low=max(min(g)-.22,-.42);top=A.roof(face)-.02
        window=not door and b in (1,5);w0,w1,h0,h1=(s0+s1)/2-.48,(s0+s1)/2+.48,1.50,2.30
        if door:w0,w1,h0,h1=door[0],door[1],-9,2.30
        opened=planks(s0,s1,face,low,top,500+b,max(g)+.75,[(w0,w1,h0,h1)] if window or door else (),.05)
        if window:h0,h1=opened
        if door:h1=opened[1]-.09
        if window:
            for y in (h0,h1):timber(at(w0-.08,face-.01,y),at(w1+.08,face-.01,y),.13,.09,2)
            for a0 in (w0,w1):timber(at(a0,face-.01,h0),at(a0,face-.01,h1),.13,.09,2,up=along(a0))
            c=(w0+w1)/2;timber(at(c,face,h0),at(c,face,h1),.05,.04,2,up=along(c));timber(at(w0,face,(h0+h1)/2),at(w1,face,(h0+h1)/2),.04,.05,2)
            for d in (1,-1):panes.quad(*[at(s,face+d*.012,y) for s,y in ((w0,h0),(w1,h0),(w1,h1),(w0,h1))],tuple(v*d for v in outer(c)))
        for a0,a1 in ends:box_wall('Snow tunnel wall',a0,a1,face,.16,low,top)
        if door:
            for d in door:timber(at(d,face-.02,floor(d,face)-.2),at(d,face-.02,h1+.10),.15,.15,2,up=along(d))
            timber(at(door[0]-.20,face-.02,h1+.10),at(door[1]+.20,face-.02,h1+.10),.18,.18,5);box_wall('Snow tunnel wall',door[0],door[1],face,.16,h1+.05,top)
        if b%2==0:s=(s0+s1)/2;lamp(s,face+.08,2.60,-1,.30);spots.append(s)          # (on the wall, not on the posts: a rider leans out to 2.0 m)
        # towards the tree: a sill of boards and the arch over it
        arch(s0,s1,A.inn,3.12,4.36,A.roof(A.inn)-.13)
        timber(at(s0,A.inn,A.roof(A.inn)-.12),at(s1,A.inn,A.roof(A.inn)-.12),.20,.20,4,ends=False)
        for a0,a1 in ends:
            g=min(floor(a0+(a1-a0)*k/4,A.inn-.06) for k in range(5));g=max(g,-.30);cuts=sorted({a0,a1}|{q for q in LOGS if a0<q<a1})
            for n,(x,y) in enumerate(zip(cuts,cuts[1:])):planks(x,y,A.inn-.05,.52 if on_logs((x+y)/2) else g-.15,SILL-.04,600+b*2+(a0>s0),g+.35)
            timber(at(a0-.02,A.inn-.01,SILL),at(a1+.02,A.inn-.01,SILL),.22,.08,2);box_wall('Snow tunnel parapet',a0,a1,A.inn,.20,g-.15,SILL+.04)
    newels(DOORS[-1],A.inn)
    # where the two roofs meet: the hall's end wall over the arcade's roof, and boards from its posts in to the arcade's
    s=hall.s1;y=A.roof(A.right)-.12;n=0
    while y<CREST-.04:
        # from the lower roof's boards (a hand's breadth behind them) up to the upper roof
        lo=max(RIDGE-(CREST+.02-y-.02)/SLOPE,hall.left+.3,A.inn-.14 if y+.17>A.roof(A.inn)-.10 else A.inn+(4.96-.10-y-.17)/.16);hi=min(RIDGE+(CREST+.02-y-.02)/SLOPE,hall.out+.15)
        if hi-lo>.12:board(at(s+.02,hi,y+.085),at(s+.02,lo,y+.085),.18,[0,1,2,1,0][n%5],ends=True,thick=.05)
        y+=.168;n+=1
    for o0,o1,seed in ((A.out,hall.out+.15,701),(hall.inn-.13,A.inn,702)):
        g=min(floor(s,o0),floor(s,o1))-.2;y=g;n=0
        while y<EAVE+.12:
            tall=min(.21,EAVE+.13-y);board(at(s,o0,y+tall/2),at(s,o1,y+tall/2),tall-.012,[0,1,2,3,1][int(hashed(seed+n,3)*5)],ends=True,thick=.045);y+=tall;n+=1
        p,q=at(s,o0),at(s,o1);solid('Snow tunnel wall',p,q,.14,p[1]+g,p[1]+EAVE)
    # the floor beside the rails where the bank falls away: a strip of boards on joists, snow on it (the gallery's own deck, terrain.json)
    s=85.4;rows=[]
    while s<=TO+.001:rows.append((s,[at(s,o,-.016) for o in (1.545,2.62)]));s+=(TO-85.4)/11
    for r,(s,(p,q)) in enumerate(rows):
        floor_v+=[p,q]
        if r:floor_t+=[(2*r-2,2*r,2*r+1),(2*r-2,2*r+1,2*r-1)]
        if s>86.5:timber(at(s,1.2,-.16),at(s,2.6,-.16),.12,.16,4)
    for (a0,_),(a1,_) in zip(rows,rows[1:]):
        if a0<86:continue
        for k in range(4):
            lo,hi=1.56+k*.265,1.56+(k+1)*.265-.01;wood.quad(at(a0,lo,-.06),at(a1,lo,-.06),at(a1,hi,-.06),at(a0,hi,-.06),(0,-1,0),strip(k%3,a1-a0,.26,int(a0*9)+k))

# ---- the portals: a heavy frame, a boarded gable, its lintel, a board for the name (Mod/SnowTunnel.cs letters it)
names=[]
def gable(s,d):
    k=.10*d;f=s-k;timber(at(f,OUT+.46,EAVE+.12),at(f,IN-.46,EAVE+.12),.42,.46,5,dry=tuple(-v*d for v in along(s)))      # the lintel: 4.43 m over the rail, the coach's snow at 4.05
    for o in (OUT+.10,IN-.10):timber(at(f,o,floor(s,o)-.05),at(f,o,floor(s,o)+.32),.66,.66,3,up=along(s))
    y=EAVE+.36;n=0
    while y<CREST-.05:
        half=(CREST+.02-y)/SLOPE
        if half>.12:board(at(s,RIDGE+half,y+.08),at(s,RIDGE-half,y+.08),.165,[1,0,2,3][n%4],ends=True,thick=.05)
        y+=.172;n+=1
    t=along(s);names.append(dict(at=[round(v,3) for v in at(s+d*.115,RIDGE,EAVE+.12)],out=[round(v*d,4) for v in t]))
gable(FROM,-1)
if SHORT:gable(TO,1)
# the great portal's own lanterns, out in front of its posts, and walls of logs that hold the snow back from its mouth
for o in (OUT,IN):
    q=at(FROM-.62,o,3.05);timber(at(FROM-.2,o,3.53),at(FROM-.66,o,3.53),.06,.06,0,part=iron);timber(at(FROM-.22,o,3.10),at(FROM-.52,o,3.50),.04,.04,0,part=iron);timber(at(FROM-.62,o,3.52),at(FROM-.62,o,3.50),.03,.03,0,part=iron);lantern(q,1.3);spots.append(FROM-.62)
for side,o in ((1,OUT),(-1,IN)):
    for j in range(6):
        reach=1.9-.27*j;a=at(FROM-.02,o+side*.22,floor(FROM,o)+.08+j*.185);b=at(FROM+.42,o+side*(.22+reach),floor(FROM+.4,o)+.08+j*.185);timber(a,b,.19,.19,[4,0,4,5,5,5][j],bevel=.3)
    a,b=at(FROM-.02,o+side*.22),at(FROM+.42,o+side*1.9);solid('Snow tunnel wall',a,b,.22,min(at(FROM,o,floor(FROM,o))[1],a[1])-.6,a[1]+.75)

# ---- snow on it: the roofs', rounded and uneven, its lips over the eaves, the lintels', the parapet's
snow=Part('Tunnel roof snow','Fresh snow',smooth=True);lips=Part('Grounds tunnel eave snow','Fresh snow',smooth=True);under=Part('Tunnel snow between the boards','Fresh snow')
def thick(sec,s,o):
    """How deep it lies: 14 to 38 cm, more on the mountain's side, two sizes of waves; on the arcade it begins behind the edge towards the square."""
    d=.17+.13*wobble(s/2.3+7,41)+.07*wobble(s/.8+o*.9,43)+.05*wobble(o*1.4+s*.3,47)+(.05 if o>0 else 0.);d*=.55+.45*step(0,.6,min(s-sec.s0+.25,sec.s1-s+.25))
    return d*step(-2.52,-1.7,o)+.02 if sec is not hall else d
for sec in SECTIONS:
    a0=sec.s0-(.12 if sec is hall else -.03);a1=sec.s1+(.12 if sec is SECTIONS[-1] else .02);n=int((a1-a0)/.33);rows=[];reach=sec.right-.13;start=sec.left+(.13 if sec is hall else .10);K=18
    for r in range(n+1):
        s=a0+(a1-a0)*r/n;rows.append([at(s,o,sec.roof(o)+.035+thick(sec,s,o)*(1-.35*(1-min(1,abs(o-RIDGE)/.65))**2 if sec is hall else 1)) for o in (start+(reach-start)*k/K for k in range(K+1))])
    snow.grid(rows,lambda r,k:(0,1,0))
    for r0,d in ((0,-1),(-1,1)):          # the verge over each mouth: rolled down over its front
        if sec is arcade and d<0:continue
        s=a0 if r0==0 else a1;edge=rows[r0];t=along(s);roll=[[(p[0]+t[0]*d*off,p[1]-drop*1.25,p[2]+t[2]*d*off) for p in edge] for off,drop in ((0,0),(.05,.05),(.065,.13),(.03,.20),(-.03,.23))]
        snow.grid(roll,lambda r,k,t=(t[0]*d,.15,t[2]*d):t)
    for side in ((1,-1) if sec is hall else (1,)):          # (no lip, no ice on the edge over the great tree's square)
        ring=[];prof=[(-.13,1.),(-.02,.93),(.09,.78),(.155,.45),(.165,.08),(.12,-.28),(.03,-.36),(-.05,-.26)];e=sec.right if side>0 else sec.left
        for r in range(n+1):
            s=a0+(a1-a0)*r/n;t=thick(sec,s,e-side*.13);sag=.75+.6*wobble(s/1.35+side*9,53);row=[]
            for x,u in prof:o=e+side*x*(1 if x<0 else sag);row.append(at(s,o,sec.roof(e+side*min(0,x))+.035+(t*u if u>0 else .17*u*sag)))
            ring.append(row)
        def outward(r,k,ring=ring):
            c=mix(ring[r][0],ring[r][5],.5);return sub(mix(ring[r][k],ring[r][k+1],.5),(c[0],c[1]-.02,c[2]))
        lips.grid(ring,outward)
    for s0,s1 in sec.bays:
        for x,y in (((sec.left,RIDGE),(RIDGE,sec.right)) if sec is hall else ((sec.left+.12,sec.right),)):under.quad(*[at(s,o,sec.roof(o)+.03) for s,o in ((s0,x),(s1,x),(s1,y),(s0,y))],(0,-1,0))
def cushion(points,wide,high,seed,part=snow):
    """Snow lying along a line of points: a soft ridge, thin at both ends."""
    rows=[];m=len(points)
    for r,p in enumerate(points):
        a,b=points[max(0,r-1)],points[min(m-1,r+1)];d=unit((b[0]-a[0],0,b[2]-a[2]));x,z=-d[2],d[0];h=high*(.6+.7*wobble(r*.55+seed,seed))*min(1.,.25+.75*min(r,m-1-r)/2.)
        rows.append([(p[0]+x*wide*off,p[1]+h*u,p[2]+z*wide*off) for off,u in ((-.56,-.05),(-.52,.38),(-.34,.82),(0,1.),(.34,.82),(.52,.38),(.56,-.05))])
    part.grid(rows,lambda r,k:sub(mix(rows[r][k],rows[r][k+1],.5),(points[r][0],points[r][1]-.05,points[r][2])))
def line(s0,s1,o,h,n=None):
    n=n or max(3,int((s1-s0)/.28));return [at(s0+(s1-s0)*k/n,o,h) for k in range(n+1)]
for b,bay in enumerate(hall.bays):
    d=door_in(bay)
    for a0,a1 in ([bay] if not d else [(bay[0],d[0]-.12),(d[1]+.12,bay[1])]):
        if a1-a0>.7:cushion(line(a0+.14,a1-.14,IN,PARAPET+.045),.27,.085,60+b)
    if b%3==1 and not d:c=(bay[0]+bay[1])/2;cushion(line(c-.5,c+.5,OUT+.24,1.67,5),.16,.07,90+b)
for s,d in ((FROM,-1),)+(((TO,1),) if SHORT else ()):f=s-.10*d;cushion([at(f+d*.10,OUT+.44+(IN-OUT-.88)*k/22,EAVE+.35) for k in range(23)],.26,.13,120+d)
for d in DOORS:
    sec=section((d[0]+d[1])/2)
    for e in d:lathe(snow,at(e,sec.inn,1.42),[(-.01,.12),(.05,.13),(.12,.09),(.15,0)],8)
    cushion(line(d[0]-.18,d[1]+.18,sec.out+.13,2.54 if sec is hall else 2.49,7),.2,.09,140)
for side,o in ((1,OUT),(-1,IN)):cushion([mix(at(FROM-.02,o+side*.30,floor(FROM,o)+1.10),at(FROM+.30,o+side*.95,floor(FROM,o)+.86),k/6) for k in range(7)],.24,.10,150+side)

# ---- ice: icicles from the lips and the lintels, six vertices each (SnowShedding counts them so: a snowball knocks them off)
ice=Part('Grounds tunnel icicles','Frost star',smooth=True);rnd=random.Random(4127)
def icicle(p,L,r):
    base=len(ice.v);turn=rnd.random()*6.28
    for q in range(5):a=turn+q*math.tau/5;ice.v.append((p[0]+math.cos(a)*r,p[1],p[2]+math.sin(a)*r))
    ice.v.append((p[0]+(rnd.random()-.5)*.02,p[1]-L,p[2]+(rnd.random()-.5)*.02));ice.uv+=[(0,0)]*6
    for q in range(5):
        f=(base+q,base+(q+1)%5,base+5);A,B,C=[ice.v[k] for k in f];m=cross(sub(B,A),sub(C,A));o=((A[0]+B[0])/2-p[0],0,(A[2]+B[2])/2-p[2]);ice.t.append(f if dot(m,o)>0 else (f[0],f[2],f[1]))
for sec in SECTIONS:
    for side in ((1,-1) if sec is hall else (1,)):
        s=sec.s0+.1;e=(sec.right if side>0 else sec.left)+side*.05
        while s<sec.s1-.1:
            s+=.13+.40*rnd.random()*rnd.random()+(.55 if rnd.random()<.14 else 0);L=.12+.62*rnd.random()**2.2
            if s<sec.s1-.1:icicle(at(s,e,sec.roof(e-side*.05)-.03),L,.022+.018*rnd.random()+L*.045)
for s,d in ((FROM,-1),)+(((TO,1),) if SHORT else ()):
    o=IN+.3
    while o<OUT-.2:
        o+=.10+.34*rnd.random();icicle(at(s+d*.07,o,EAVE-.10),(.10+.16*rnd.random()) if abs(o)<1.45 else .16+.50*rnd.random()**1.6,.024+.016*rnd.random())     # (over the train they stay short: 4.2 m clear)

# ---- banks of snow against the walls: ground one walks on (they join the drifts in terrain.json and in the world's map)
bank=Part('banks','Ice blue',smooth=True)
HOLD=.66                              # how steep drifted snow lies here on the whole (its foot a little more: 43 degrees)
def by_wall(s,o,d):
    """d metres out from a wall that stands at o: its boards run straight from post to post, not along the curve of the line."""
    bay=next(b for q in SECTIONS for b in q.bays if b[0]-1e-6<=s<=b[1]+1e-6);p=mix(at(bay[0],o),at(bay[1],o),(s-bay[0])/(bay[1]-bay[0]));t=way(s);return (p[0]-t[1]*d,p[1],p[2]+t[0]*d)
def shore(s0,s1,o0,side,wide,high,seed):
    """Drifted against a wall from s0 to s1; it dies away at both ends. No higher than it can lie at HOLD on the ground that is
    there: where the bank falls away beside the wall there is hardly any. Every open edge lies in the ground, or in the wall."""
    m=max(4,int((s1-s0)/.42));K=7;tops=[]
    for r in range(m+1):
        s=s0+(s1-s0)*r/m;foot=by_wall(s,o0,0);base=ground(foot[0],foot[2]);h=high*(.45+.8*wobble(s/1.9,seed)+.25*wobble(s/.7,seed+2));reach=wide*(1.1+.4*wobble(s/2.6,seed+4))
        far=by_wall(s,o0,side*reach);tops.append([s,base,min(h,ground(far[0],far[2])-base+HOLD*reach),reach])
    for _ in range(3):          # and along the wall: no steeper than that either
        for q in (range(1,m+1),range(m-1,-1,-1)):
            for r in q:n=r-1 if q.step>0 else r+1;tops[r][2]=min(tops[r][2],(tops[n][2]+tops[n][1]-tops[r][1])+HOLD*.7*abs(tops[r][0]-tops[n][0])) if 0<n<m else min(tops[r][2],HOLD*.7*min(tops[r][0]-s0,s1-tops[r][0]))
    rows=[]
    for r,(s,base,h,reach) in enumerate(tops):
        row=[]          # (h may be below nothing: where the bank falls away the sheet stays under it, and lay() leaves it out)
        for k in range(K+1):
            t=k/K;p=by_wall(s,o0,side*reach*t);g=ground(p[0],p[2]);y=base+h-HOLD*reach*(t-.08*math.sin(math.pi*t));row.append((p[0],g-.07 if r in (0,m) else g-.045 if k==K else max(g-.06,y),p[2]))
        rows.append(row)
    lay(rows)
def lay(rows):
    """A sheet of the bank, without the faces that lie under the ground there anyway."""
    i0,t0=len(bank.v),len(bank.t);bank.grid(rows,lambda r,k:(0,1,0));deep=[p[1]<ground(p[0],p[2])-.03 for p in bank.v[i0:]]
    bank.t[t0:]=[f for f in bank.t[t0:] if not all(deep[q-i0] for q in f)]
    used=sorted({q for f in bank.t[t0:] for q in f});new={q:i0+n for n,q in enumerate(used)};bank.v[i0:]=[bank.v[q] for q in used];bank.uv[i0:]=[(0,0)]*len(used);bank.t[t0:]=[tuple(new[q] for q in f) for f in bank.t[t0:]]
edges=[FROM+.75]+[q for d in DOORS for q in (d[0]-.4,d[1]+.4)]+[min(TO-.2,91.6)]
for n,(a0,a1) in enumerate(zip(edges[::2],edges[1::2])):
    for lo,hi,sec in ((a0,min(a1,hall.s1-.05),hall),(max(a0,arcade.s0+.05),min(a1,84.4),arcade)):          # (from there on the old moraine is broken in steps: the boards stand on it as it is)
        if hi-lo<.8 or sec not in SECTIONS:continue
        shore(lo,hi,sec.out+(.16 if sec is hall else .14),1,1.75 if sec is hall else 1.0,1.15 if sec is hall else .7,71+n*2)
        if sec is hall:shore(lo,hi,IN-.13,-1,1.26,.42,101+n*2)
if not SHORT:          # a ramp of trodden snow up to the western door, whose sill lies over the falling bank
    d=DOORS[-1];rows=[]
    for s,edge in [(d[0]-1.75,1)]+[(d[0]-.30+(d[1]-d[0]+.6)*r/5,0) for r in range(6)]+[(d[1]+3.1,1)]:
        row=[];far=at(s,6.4);low=ground(far[0],far[2])-.07
        for k in range(10):
            o=2.60+3.8*k/9;p=at(s,o);g=ground(p[0],p[2])-.07;y=p[1]-.03;row.append((p[0],g if edge or k==9 else max(g,y-(y-low)*(k/9)**1.1),p[2]))
        rows.append(row)
    lay(rows)

def smooth(v,t):
    weld={};ids=[weld.setdefault(tuple(round(c,3) for c in p),len(weld)) for p in v];acc=[[0.,0.,0.] for _ in weld]
    for a,b,c in t:
        n=cross(sub(v[b],v[a]),sub(v[c],v[a]))
        for q in (a,b,c):
            for k in range(3):acc[ids[q]][k]+=n[k]
    return [[round(c,3) for c in unit(acc[i])] for i in ids]
def out(part):
    d=dict(name=part.name,material=part.material,vertices=[[round(c,3) for c in p] for p in part.v],triangles=[list(t) for t in part.t])
    if part.smooth:d['normals']=smooth(part.v,part.t)
    if part is wood:d['uv']=[[round(a,4),round(1-b,4)] for a,b in part.uv]      # (the sheet is drawn from the top, Unity counts from the bottom)
    return d
parts=[wood,iron,brass,panes,glass,snow,under,lips,ice]

def beside(x,z):
    """(s, o) of a point near the line."""
    i=min(range(60,130),key=lambda i:math.hypot(P[i][0]-x,P[i][2]-z));best=(99.,0.,0.);s=S[i]-1.2
    while s<S[i]+1.2:
        p=rail(s);q=math.hypot(p[0]-x,p[2]-z)
        if q<best[0]:tx,tz=way(s);best=(q,s,(z-p[2])*tx-(x-p[0])*tz)
        s+=.05
    return best[1],best[2]
def roofed():
    """The half-metre cells of snow under the roof, as SnowPrints.CoveredLive finds them (the cell and five of eight points 0.9 m
    round it): no marks, no snowballs, nothing grows there. It covers 169 of the 180 cells the probe had listed for the old shed, and the gravel between them."""
    def inside(x,z):
        s,o=beside(x,z);q=section(s);return FROM-.12<=s<=TO+.12 and q.left-.1<=o<=q.right+.1
    ring=[(.9,0),(.64,.64),(0,.9),(-.64,.64),(-.9,0),(-.64,-.64),(0,-.9),(.64,-.64)];cells=[]
    for i in range(-80,24):
        for j in range(-140,-88):
            x,z=(i+.5)/2,(j+.5)/2
            if min(math.hypot(P[k][0]-x,P[k][2]-z) for k in range(66,126,2))>5.5:continue
            s,o=beside(x,z)
            if not inside(x,z) or sum(inside(x+a,z+b) for a,b in ring)<5:continue      # (the road's own cells too: at its edges half of one is snow)
            y=ground(x,z)
            if o>1.56 and 85.4<s<TO:y=max(y,rail(s)[1]-.016)
            cells.append([i,j,round(y,2)])
    return cells

def main():
    assert not SHORT,'the short one is for stills only'
    file=ROOT/'Mod/Grounds/tunnel.json'
    # the old shed's lips and icicles leave the terrain once and are kept for a world without the tunnel
    path=ROOT/'Mod/Grounds/terrain.json';terrain=json.loads(path.read_text());old=terrain.get('shed')
    def over_shed(p):
        """On or under the old shed's eaves: beside points 76 to 94, within 4.3 m of the rail, higher than anybody."""
        best=min(range(74,97),key=lambda i:math.hypot(P[i][0]-p[0],P[i][2]-p[2]));return math.hypot(P[best][0]-p[0],P[best][2]-p[2])<4.6 and p[1]>P[best][1]+3.4
    if old is None:
        old=[]
        for part in terrain['parts']:
            if part['name'] not in ('Grounds eave snow','Grounds icicles'):continue
            V,T,M=part['vertices'],part['triangles'],part.get('normals');hit=[over_shed(p) for p in V];assert all(len({hit[k] for k in t})==1 for t in T),part['name']
            def take(want):
                keep=[i for i,h in enumerate(hit) if h==want];new={o:n for n,o in enumerate(keep)};d=dict(part,vertices=[V[i] for i in keep],triangles=[[new[i] for i in t] for t in T if t[0] in new])
                if M:d['normals']=[M[i] for i in keep]
                return d
            gone,rest=take(True),take(False);assert gone['triangles'];gone['name']='Old '+part['name'];old.append(gone);part.update(rest);print(part['name'],'gives up',len(gone['triangles']),'triangles of the old shed')
        terrain['shed']=old
    # the banks lie at the end of the drifts: every triangle before them keeps its number
    drifts=next(p for p in terrain['parts'] if p['name']=='Grounds drifts');had=terrain.get('tunnel')
    if had:drifts['vertices']=drifts['vertices'][:had['vertices']];drifts['triangles']=drifts['triangles'][:had['triangles']];drifts['normals']=drifts['normals'][:had['vertices']]
    terrain['tunnel']=dict(vertices=len(drifts['vertices']),triangles=len(drifts['triangles']));base=len(drifts['vertices'])
    drifts['vertices']+=[[round(c,3) for c in p] for p in bank.v];drifts['normals']+=smooth(bank.v,bank.t);drifts['triangles']+=[[base+k for k in t] for t in bank.t]
    deck=next(p for p in terrain['parts'] if p['name']=='Grounds gallery deck')
    if had and 'deck' in had:deck['vertices']=deck['vertices'][:had['deck'][0]];deck['triangles']=deck['triangles'][:had['deck'][1]]
    terrain['tunnel']['deck']=[len(deck['vertices']),len(deck['triangles'])];base=len(deck['vertices']);deck['vertices']+=[[round(c,3) for c in p] for p in floor_v]
    for a,b,c in floor_t:n=cross(sub(floor_v[b],floor_v[a]),sub(floor_v[c],floor_v[a]));deck['triangles'].append([base+a,base+b,base+c] if n[1]>0 else [base+a,base+c,base+b])
    path.write_text(json.dumps(terrain,separators=(',',':'))+'\n')
    # the list of snow under roofs that the world and the client share: the old shed's cells give way to the tunnel's
    path=ROOT/'Server/data/snow_roofs.json';roofs=json.loads(path.read_text());cells=roofed();mine={tuple(c[:2]) for c in cells}
    def of_line(c):s,o=beside((c[0]+.5)/2,(c[1]+.5)/2);return 57<s<101 and abs(o)<6 and math.hypot(rail(s)[0]-(c[0]+.5)/2,rail(s)[2]-(c[1]+.5)/2)<6
    roofs['cells']=[c for c in roofs['cells'] if not(-80<c[0]<24 and -140<c[1]<-88 and of_line(c))]+cells;path.write_text(json.dumps(roofs,separators=(',',':'))+'\n');print(len(cells),'cells of snow under the roof')
    made=[out(p) for p in parts]
    file.write_text(json.dumps(dict(about='Authoring/snow_tunnel.py',span=[FROM,TO],doors=[list(d) for d in DOORS],sections=[dict(name=q.name,s=[q.s0,q.s1],posts=[q.out,q.inn],roof=[[o,round(q.roof(o),3)] for o in ((q.left,RIDGE,q.right) if q is hall else (q.left,q.right))],ribs=[round(s,3) for s in q.ribs]) for q in SECTIONS],lamps=[dict(at=p,s=round(s,2)) for p,s in zip(lamps,spots)],names=names,colliders=boxes,parts=made),separators=(',',':'))+'\n')
    for p in parts:print('%-32s %6d triangles'%(p.name,len(p.t)))
    print('all',sum(len(p.t) for p in parts),'triangles;',len(boxes),'boxes;',len(lamps),'lamps;',len(bank.t),'triangles of banks;',round(file.stat().st_size/1e6,2),'MB')
if __name__=='__main__':main()
