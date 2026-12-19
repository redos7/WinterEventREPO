"""Trees the line's embankment buries, stood somewhere else (Python 3, nothing else needed).

    python3 Authoring/bank_trees.py [--plan FILE.ppm]

The embankment of 2.17 (Authoring/snow_grounds.py) rose over the trunks of trees that stood beside the line: the
estate model's own spruces, birches and cedars, and spruces of Grounds/layout.json. A tree with its trunk in the bank
looks as if it had been buried, so each goes where nothing else is: on flat snow, 1.5 m or more from the bank's foot,
off the line, the props, the lamps and the other trees. Trees that stood together move together (each little grove is
slid off the bank as one, away from the line), so the grounds keep their twos and threes.
  - a spruce of the layout simply gets its new place in layout['trees'];
  - a tree of the estate model is written to layout['moved_trees'] (node name, new x and z): Mod/Grounds.cs stands that
    very node there, same mesh, materials and turn, and Server/export_map.py puts its trunk there. The model itself is
    not touched: its hash is the map's identity.
Run it after snow_grounds.py (it reads the bank from Mod/Grounds/terrain.json), then
    python3 Server/export_map.py . --props-only; python3 Authoring/snow_grounds.py; python3 Server/export_map.py . --props-only
(the drifts lay their tails of snow in the lee of the trunks where they now stand). Running it again moves nothing more.
Measure: the map's own, x east, y up, z north. With --plan it also draws the moves from above (P6 image).
"""
import json,math,pathlib,re,struct,sys
ROOT=pathlib.Path(__file__).resolve().parents[1]
layout_path=ROOT/'Mod/Grounds/layout.json';layout=json.loads(layout_path.read_text());PLAIN=layout['ground']
terrain=json.loads((ROOT/'Mod/Grounds/terrain.json').read_text());cab=json.loads((ROOT/'Server/data/cabaret.json').read_text())
glb=(ROOT/'Map/StarlightCabaret.glb').read_bytes();doc=json.loads(glb[20:20+struct.unpack_from('<I',glb,12)[0]])
FOOT=1.5         # how far from the bank's foot a trunk stands, at least
BURIED=.05       # how much bank over the plain within a trunk counts as burying it
APART=1.75       # how close a moved tree comes to a tree of another group

# ---- the bank and the drifts as heights over a grid (0.2 m), and every cell's distance to the bank's foot
B=2.
def bucket(parts):
    grid={}
    for p in parts:
        V=p['vertices']
        for t in p['triangles']:
            a,b,c=[V[k] for k in t]
            for i in range(int(math.floor(min(a[0],b[0],c[0])/B)),int(math.floor(max(a[0],b[0],c[0])/B))+1):
                for j in range(int(math.floor(min(a[2],b[2],c[2])/B)),int(math.floor(max(a[2],b[2],c[2])/B))+1):grid.setdefault((i,j),[]).append((a,b,c))
    return grid
def height(grid,x,z):
    best=None
    for a,b,c in grid.get((int(math.floor(x/B)),int(math.floor(z/B))),()):
        d=(b[2]-c[2])*(a[0]-c[0])+(c[0]-b[0])*(a[2]-c[2])
        if abs(d)<1e-12:continue
        l1=((b[2]-c[2])*(x-c[0])+(c[0]-b[0])*(z-c[2]))/d;l2=((c[2]-a[2])*(x-c[0])+(a[0]-c[0])*(z-c[2]))/d;l3=1-l1-l2
        if min(l1,l2,l3)<-1e-6:continue
        y=l1*a[1]+l2*b[1]+l3*c[1]
        if best is None or y>best:best=y
    return best
# The bank is everything of the terrain one stands on but the drifts (the embankment and the gallery's deck).
bank=bucket([p for p in terrain['parts'] if p.get('collide') and p['name']!='Grounds drifts'])
drifts=bucket([p for p in terrain['parts'] if p['name']=='Grounds drifts'])
place_snow=bucket([m for m in cab['meshes'] if m.get('snow') and m['name'].startswith('Places ')])
S=.2;GX0,GZ0,GX1,GZ1=-56.,-80.,59.,48.;GW=int((GX1-GX0)/S)+1;GH=int((GZ1-GZ0)/S)+1
INF=1e9;dist=[INF]*(GW*GH);lying=[0.]*(GW*GH)
for j in range(GH):
    for i in range(GW):
        x,z=GX0+i*S,GZ0+j*S;h=height(bank,x,z)
        if h is not None and h>PLAIN:dist[j*GW+i]=0.
        g=height(drifts,x,z);lying[j*GW+i]=g-PLAIN if g is not None else 0.
D1,D2=S,S*math.sqrt(2)
for j in range(GH):
    for i in range(GW):
        k=j*GW+i;v=dist[k]
        if i>0:v=min(v,dist[k-1]+D1)
        if j>0:
            v=min(v,dist[k-GW]+D1)
            if i>0:v=min(v,dist[k-GW-1]+D2)
            if i<GW-1:v=min(v,dist[k-GW+1]+D2)
        dist[k]=v
for j in range(GH-1,-1,-1):
    for i in range(GW-1,-1,-1):
        k=j*GW+i;v=dist[k]
        if i<GW-1:v=min(v,dist[k+1]+D1)
        if j<GH-1:
            v=min(v,dist[k+GW]+D1)
            if i<GW-1:v=min(v,dist[k+GW+1]+D2)
            if i>0:v=min(v,dist[k+GW-1]+D2)
        dist[k]=v
def cell(x,z):
    i=int(round((x-GX0)/S));j=int(round((z-GZ0)/S));return j*GW+i if 0<=i<GW and 0<=j<GH else None
def foot_d(x,z):
    k=cell(x,z);return INF if k is None else dist[k]
def drift_h(x,z):
    k=cell(x,z);return 0. if k is None else lying[k]
def over_trunk(x,z,r):
    """How high the bank stands over the plain anywhere in a trunk (None: nowhere)."""
    hs=[height(bank,x+rr*math.cos(q*math.pi/12),z+rr*math.sin(q*math.pi/12)) for rr in (r*.5,r) for q in range(24)]+[height(bank,x,z)]
    hs=[h-PLAIN for h in hs if h is not None and h>PLAIN];return max(hs) if hs else None

# ---- the trees, where they stand now (an estate tree moved before stands where it was moved to)
bounds=cab['bounds'];moved={m['node']:m['at'] for m in layout.get('moved_trees',[])};trees=[]
for n in doc['nodes']:
    kind=re.match(r'(Winter spruce|Frostline cedar grove|Frostline birch grove)',n.get('name',''))
    if not kind or 'mesh' not in n:continue
    t=n['translation'];x,z=moved.get(n['name'],(t[0],-t[2]))
    # Match the actual trunk used by Server/export_map.py. The painted cedar's
    # origin sits in the canopy, over two metres from the foot.
    primitive=doc['meshes'][n['mesh']]['primitives'][0]
    ox=oz=0.;r=.41 if kind.group(1)=='Winter spruce' else .3
    if doc['materials'][primitive['material']]['name']=='Tripo painted cedar':
        r=max(r,.36)
        q=n['rotation'];angle=-2*math.atan2(q[1],q[3])
        ox=-1.25*math.cos(angle)-1.68*math.sin(angle)
        oz=1.25*math.sin(angle)-1.68*math.cos(angle)
    trees.append(dict(node=n['name'],x=x+ox,z=z+oz,ox=ox,oz=oz,r=r))
for t in layout['trees']:trees.append(dict(tree=t,x=t['at'][0],z=t['at'][1],r=.41))
# (beyond the walkable ground and two metres more the server has no trunk for a tree, and nothing is built there)
trees=[t for t in trees if bounds[0]-2<t['x']<bounds[2]+2 and bounds[1]-2<t['z']<bounds[3]+2]
buried=[]
for t in trees:
    t['over']=over_trunk(t['x'],t['z'],t['r'])
    if t['over'] is not None and t['over']>BURIED:buried.append(t)

# ---- what a new place keeps clear of
track=[(p[0],p[2]) for p in cab['express_path']]
def track_d(x,z):return min(math.hypot(x-a,z-c) for a,c in track)
RADIUS={'Bench':1.5,'LogSeat':1.4,'Campfire':2.2,'MarketStall':4.5,'FreightPile':2.0,'LuggageCart':1.6,'Signpost':.9,'Sled':1.2,'Sleigh':2.2,'FirewoodStack':1.6,'SnowmanTall':1.6,'SnowmanSmall':1.4}
circles=[(p['at'][0],p['at'][1],RADIUS.get(p['model'],1.5)*p.get('scale',1)+.6) for p in layout['props']]
circles+=[(x,z,1.6) for x,z in layout['lamps']]+[(x,z,1.6) for x,y,z in layout.get('line_lamps',[])]
# Where the tests set people down and look for open snow (as snow_grounds.py keeps them free of drifts).
circles+=[(36.3,-23.6,4.5),(17.3,-26.,4.5),(-2.,-46.6,4.),(-12.5,25.,3.5),(27.4,-18.6,3.5),(-40.,-22.,2.5),(-8.,32.,2.5),(18.,-57.,2.5),(0,32,2.5)]
# Where one stands to look at the bell crossing (the grounds pictures e07, e08 of the probe).
circles+=[(12.,13.,2.4),(13.,35.,2.4)]
# Moraine rocks (scenic_line.scenery).
circles+=[(x,z,6.) for x,z in [(-48,-42),(-53,-35),(-30,-70),(15,36),(46,16),(-18,35)]]
circles+=[(p['position'][0],p['position'][2],1.2) for p in cab['props']]
for s in cab['snowmen']:circles.append((s['at'][0],s['at'][2],2.))
for p in cab['post_clues']+cab['rail_stations']+cab['festival_stations']:
    if isinstance(p,list) and len(p)>=3:circles.append((p[0],p[2],1.5))
# Every box of the estate and the grounds below head height but the fields and the trees themselves.
skip={'Inner snowfield','Outer snowfield','Tree trunk','Tree gap','Grounds spruce','Garden spruce'}
boxes=[c for c in cab['colliders'] if c.get('name') not in skip and c['center'][1]-c['size'][1]/2<=3]
def in_box(x,z,c,grow):
    yaw=math.radians(c.get('yaw',0));dx,dz=x-c['center'][0],z-c['center'][2]
    u=dx*math.cos(yaw)-dz*math.sin(yaw);v=dx*math.sin(yaw)+dz*math.cos(yaw)
    return abs(u)<=c['size'][0]/2+grow and abs(v)<=c['size'][2]/2+grow
# The express yard, the strip west of the trestle the server's tests walk, the bare plain south of the yard, the court.
rects=[(33.5,-34.,42.5,-18.),(13.5,-53.,33.5,-14.),(-42.5,-51.,-37.5,-26.),(-10.5,-27.,10.5,-13.5)]
POND=layout['pond']
def pond_f(x,z):return math.hypot((x-POND['at'][0])/(POND['rx']*1.07),(z-POND['at'][1])/(POND['rz']*1.07))
CREEK=[(-65+i*.99,-29+3.4*math.sin(i*.13)+.035*i) for i in range(50)]
def seg_d(px,pz,a,b):
    dx,dz=b[0]-a[0],b[1]-a[1];L2=dx*dx+dz*dz or 1e-9;t=max(0.,min(1.,((px-a[0])*dx+(pz-a[1])*dz)/L2));return math.hypot(px-a[0]-t*dx,pz-a[1]-t*dz)
def why_not(x,z,r,others):
    if not (bounds[0]-6<x<bounds[2]+6 and bounds[1]-6<z<bounds[3]+6):return 'out of the grounds'
    if foot_d(x,z)<r+FOOT:return 'the bank'
    if track_d(x,z)<5.:return 'the line'
    if drift_h(x,z)>.2:return 'a drift'
    if height(place_snow,x,z) is not None:return 'a snow-covered place'
    for cx,cz,cr in circles:
        if math.hypot(x-cx,z-cz)<cr+r:return 'a prop'
    for c in boxes:
        if in_box(x,z,c,r+.8):return c.get('name','a box')
    for x0,z0,x1,z1 in rects:
        if x0-1<=x<=x1+1 and z0-1<=z<=z1+1:return 'an open place'
    if pond_f(x,z)<1.9:return 'the pond'
    if min(seg_d(x,z,p,q) for p,q in zip(CREEK,CREEK[1:]))<4.5:return 'the creek'
    for o in others:
        if math.hypot(x-o[0],z-o[1])<APART:return 'a tree'
    return None

# ---- little groves: buried trees less than 3.2 m apart, no more than three to a grove
groups=[]
for t in buried:
    near=[g for g in groups if any(math.hypot(t['x']-u['x'],t['z']-u['z'])<3.2 for u in g)]
    groups=[g for g in groups if g not in near]+[[t]+[u for g in near for u in g]]
def split(g):
    # Moving an entire grove must not preserve overlapping trunks.
    if any(math.hypot(t['x']-u['x'],t['z']-u['z'])<t['r']+u['r'] for i,t in enumerate(g) for u in g[:i]):
        return [[t] for t in g]
    if len(g)<=3:return [g]
    a,c=max(((u,v) for u in g for v in g),key=lambda p:math.hypot(p[0]['x']-p[1]['x'],p[0]['z']-p[1]['z']))
    A=[t for t in g if math.hypot(t['x']-a['x'],t['z']-a['z'])<=math.hypot(t['x']-c['x'],t['z']-c['z'])]
    return split(A)+split([t for t in g if t not in A])
groups=[h for g in groups for h in split(g)]
# Each grove slides as one, nearest place first, never toward the line; the trees keep their spacing within it.
OFFS=sorted(((i*.25,j*.25) for i in range(-60,61) for j in range(-60,61)),key=lambda p:(math.hypot(*p),p))
moving={id(t) for t in buried};placed=[(t['x'],t['z']) for t in trees if id(t) not in moving];report=[];lost=0
for g in sorted(groups,key=lambda g:(-len(g),min(t['x'] for t in g),min(t['z'] for t in g))):
    cx=sum(t['x'] for t in g)/len(g);cz=sum(t['z'] for t in g)/len(g);px,pz=min(track,key=lambda p:math.hypot(cx-p[0],cz-p[1]))
    ox,oz=cx-px,cz-pz;spots=None
    for sx,sz in OFFS:
        if sx*ox+sz*oz<0:continue
        here=[(t['x']+sx,t['z']+sz) for t in g]
        if all(why_not(x,z,t['r'],placed) is None for t,(x,z) in zip(g,here)):spots=here;break
    if spots is None:
        lost+=len(g);print('NOTE: nowhere to put',', '.join(t.get('node') or 'layout tree at %s'%t['tree']['at'] for t in g));continue
    placed+=spots
    for t,(x,z) in zip(g,spots):
        x,z=round(x,2),round(z,2);report.append((t.get('node') or 'layout spruce',round(t['x'],2),round(t['z'],2),x,z,round(t['over'],2)))
        if 'tree' in t:t['tree']['at']=[x,z]
        else:moved[t['node']]=[round(x-t['ox'],2),round(z-t['oz'],2)]
layout['moved_trees']=[dict(node=k,at=v) for k,v in sorted(moved.items())]
# (written as the layout is, a value to a line; the apron and the moved trees one to a line, as they are read)
text=json.dumps(layout,indent=1)
for key,line in (('raised',lambda v:json.dumps(v)),('moved_trees',lambda v:'[\n'+',\n'.join('  '+json.dumps(m) for m in v)+'\n ]')):
    text=re.sub(r'"%s": \[.*?\n \]'%key,lambda _:'"%s": %s'%(key,line(layout[key])),text,count=1,flags=re.S)
assert json.loads(text)==layout
if report:layout_path.write_text(text+'\n')
for name,x0,z0,x1,z1,h in report:print('%-26s (%7.2f,%7.2f) -> (%7.2f,%7.2f)  %.2f m of bank on its trunk, moved %.1f m'%(name,x0,z0,x1,z1,h,math.hypot(x1-x0,z1-z0)))
print(len(report),'trees off the bank,',lost,'left on it;',len(layout['moved_trees']),'trees of the estate model stand elsewhere')

if '--plan' in sys.argv:
    # From above, north up: the bank (light), the band 1.5 m round its foot (mid grey), the line, what is kept clear
    # (yellow rings, blue boxes), trees that stay (green), where moved trees stood (red) and stand (cyan).
    P=8;X0,Z0,X1,Z1=-50.,-72.,54.,40.;W=int((X1-X0)*P);H=int((Z1-Z0)*P);img=bytearray(W*H*3)
    def put(x,z,c):
        i=int((x-X0)*P);j=int((Z1-z)*P)
        if 0<=i<W and 0<=j<H:img[(j*W+i)*3:(j*W+i)*3+3]=bytes(c)
    for j in range(H):
        for i in range(W):
            k=cell(X0+i/P,Z1-j/P);v=40
            if k is not None:v=min(255,(150 if dist[k]==0 else 95 if dist[k]<FOOT+.41 else 40)+int(lying[k]*150))
            img[(j*W+i)*3:(j*W+i)*3+3]=bytes((v,v,min(255,v+15)))
    for a,c in zip(track,track[1:]+track[:1]):
        for q in range(20):put(a[0]+(c[0]-a[0])*q/20,a[1]+(c[1]-a[1])*q/20,(120,70,30))
    def disc(x,z,r,c,fill=True):
        for dx in range(-int(r*P)-1,int(r*P)+2):
            for dz in range(-int(r*P)-1,int(r*P)+2):
                d=math.hypot(dx,dz)/P
                if (d<=r if fill else abs(d-r)<.08):put(x+dx/P,z+dz/P,c)
    for cx,cz,cr in circles:disc(cx,cz,cr,(200,180,40),False)
    for c in boxes:
        yaw=math.radians(c.get('yaw',0))
        for dx in range(int(c['size'][0]*P)+1):
            for dz in range(int(c['size'][2]*P)+1):
                u=-c['size'][0]/2+dx/P;v=-c['size'][2]/2+dz/P;put(c['center'][0]+u*math.cos(yaw)+v*math.sin(yaw),c['center'][2]-u*math.sin(yaw)+v*math.cos(yaw),(60,80,160))
    for t in trees:
        if id(t) not in moving:disc(t['x'],t['z'],.41,(40,170,60))
    for name,x0,z0,x1,z1,h in report:
        for q in range(30):put(x0+(x1-x0)*q/30,z0+(z1-z0)*q/30,(230,120,120))
        disc(x0,z0,.41,(220,40,40));disc(x1,z1,.41,(40,220,230))
    pathlib.Path(sys.argv[sys.argv.index('--plan')+1]).write_bytes(b'P6 %d %d 255\n'%(W,H)+bytes(img))
