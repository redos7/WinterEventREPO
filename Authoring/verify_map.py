"""Check the shipped layout and the actual model's geometry and seating counts."""
import json
from collections import Counter, deque
from math import hypot, sin, cos, radians, isfinite
from pathlib import Path
from meshio_cabaret import read_glb, accessor

root=Path(__file__).resolve().parents[1]
doc,bin_data=read_glb(root/'Map/StarlightCabaret.glb')
nodes=doc['nodes'];extra=doc['scenes'][0]['extras']
def select(prefix):return [n for n in nodes if n['name'].startswith(prefix)]
seats=select('Seat ');tables=select('Table ')
tables=[t for t in tables if 'mesh' in t]
table_lanterns=[n for n in select('Lantern ') if n['name'].split()[-1].isdigit()]
assert len(seats)==30 and len(tables)==12 and len(table_lanterns)==12
assert len({n['mesh'] for n in seats})==1 and len({n['mesh'] for n in table_lanterns})==1
assert len(select('Parcel '))==4
triangles={}
for i,m in enumerate(doc['meshes']):
    total=0
    for pr in m['primitives']:
        ids=accessor(doc,bin_data,pr['indices'])
        pos=accessor(doc,bin_data,pr['attributes']['POSITION'])
        assert len(ids)%3==0 and min(j[0] for j in ids)>=0 and max(j[0] for j in ids)<len(pos)
        assert all(isfinite(c) for v in pos for c in v)
        total+=len(ids)//3
    triangles[i]=total
def floor_xy(n):
    x,z,y=n['translation'];return x,-y
capacity=[]
for t in tables:
    x,y=floor_xy(t);capacity.append(sum(hypot(px-x,py-y)<1.15 for px,py in map(floor_xy,seats)))
assert sorted(capacity)==[2]*6+[3]*6,capacity
# A 0.56 m diameter player footprint on a 0.125 m grid. Use the actual collision boxes.
# Include the fitted fixtures and relocated trees. Match boxes by value, since
# the client keeps the original order for seats and the server groups by type.
server=json.loads((root/'Server/data/cabaret.json').read_text())
beyond=json.loads((root/'Mod/Venue/extras.json').read_text())
client=[c for c in extra['colliders'] if c['name'] not in beyond['replaced']]
client=[c for c in client if not any((c['name'],c['center'])==(g['name'],g['center']) for g in beyond['gone'])]
for box in beyond['colliders']:
    if box.get('resize'):
        index,=[i for i,item in enumerate(client) if item['name']==box['name'] and item['center']==box['center']]
        client[index]=dict(client[index],size=box['size'])
    elif not box.get('unless'):
        client.append(box)
def signature(c):return (c['name'],*c['center'],*c['size'],c['yaw'])
assert Counter(map(signature,client))==Counter(map(signature,server['colliders']))
# Paid tickets rest on the oak slab, not the cabinet body 10 cm below it.
counter,=[c for c in client if c['name']=='Ticket counter']
slab,=[c for c in client if c['name']=='Fixture ticket counter']
x,y,z=slab['center'];w,h,d=slab['size']
assert slab['yaw']==0 and [x,z]==counter['center'][::2]
assert y-h/2<=counter['center'][1]+counter['size'][1]/2<y+h/2
assert abs(y+h/2-1.24)<.001
px,py,pz=server['rail_stations'][0]
for dx in (-.50,-.87,.82):
    assert abs(px+dx-x)+.16<w/2 and abs(pz-.23-z)+.08<d/2
assert .03<py-.172-(y+h/2)<.05
surfaces={m['name'] for m in server['meshes']}
assert {'Grounds gallery timber','Glasswater creek and moraine','Trestle towers and windbreaks'}<=surfaces
assert len(server['meshes'])<=16
# Clients keep separate roofs. Verify the export preserves every oriented face
# and its surface flag after joining them into the last free mesh slots.
places=json.loads((root/'Mod/Places/places.json').read_text())
def faces(meshes):
    return Counter((mesh['snow'], *(tuple(mesh['vertices'][i]) for i in tri))
                   for mesh in meshes for tri in mesh['triangles'])
assert faces(places['meshes'])==faces(m for m in server['meshes'] if m['name'].startswith('Places '))
assert not any(c['name']=='Canopy overhead' for c in client)
# Places attaches moving fixtures by their physical pin. An unmounted
# lantern (such as the cellar light) must never acquire a suspension wire.
for mount,kind in [('lantern','lantern'),('door','lodge_door'),('bell','bell')]:
    hooks=[p[mount] for p in places['places'] if p.get(mount)]
    pins=[(h,server['props'][h['prop']]) for h in server['hinges']
          if server['props'][h['prop']]['kind']==kind]
    assert len(hooks)==len(pins)>0 and len({tuple(h['anchor']) for h in hooks})==len(hooks)
    for hook in hooks:
        prop,=[p for h,p in pins if h['anchor']==hook['anchor']]
        assert prop['position']==hook['position']
        if kind=='lantern':
            assert .18 < hook['anchor'][1]-hook['position'][1] < 1.
# ClockTower.Build uses the shared solid to position the dials and the base.
# Check it against the inspection case and actual ridge deck, including the
# half-metre overhang of the snow cap and the rear gear's turning clearance.
clock,=[c for c in places['colliders'] if c['name']=='Places rooftops clock']
case,=[c for c in places['colliders'] if c['name']=='Places rooftops clock case']
assert clock in client and case in client and clock['yaw']==case['yaw']==0
roof,=[m for m in places['meshes'] if m['name']=='Places rooftops roof']
# Match the snow collider to the top of each painted slope. The GLB and
# collision mesh can use opposite diagonals across the same rectangle.
snow,=[m for m in places['meshes'] if m['name']=='Places rooftops snow']
station,=[site for site in places['places'] if site['id']=='rooftops']
assert {roof['name'],snow['name']}<=set(station['meshes']) and snow['snow'] and not roof['snow']
canopy,=select('32 | Station canopy')
paint,=[p for p in doc['meshes'][canopy['mesh']]['primitives'] if doc['materials'][p['material']]['name']=='Fresh snow']
points=[(round(x,3),round(y,3),round(-z,3)) for x,y,z in accessor(doc,bin_data,paint['attributes']['POSITION'])]
ids=[i for i, in accessor(doc,bin_data,paint['indices'])]
def span(tri): return tuple((min(v),max(v)) for v in zip(*tri))
painted=[span(points[i] for i in ids[k:k+3]) for k in range(0,len(ids),3)]
slopes=[s for s in painted if s[1][0]==3.61<s[1][1] and s[0][0]<s[0][1]]
tops=[tuple(snow['vertices'][i] for i in tri) for tri in snow['triangles']]
assert len(slopes)==16 and Counter(slopes)==Counter(map(span,tops))
assert all((b[2]-a[2])*(c[0]-a[0])>(b[0]-a[0])*(c[2]-a[2]) for a,b,c in tops)
deck=max(z for x,y,z in roof['vertices'] if abs(x)==4.96 and y==5.52)
gear=station['route']['pivot']
x,y,z=clock['center'];w,h,d=clock['size']
cx,cy,cz=case['center'];cw,ch,cd=case['size']
assert x==cx==gear[0] and w>=cw and 0<=z-d/2-(cz+cd/2)<=.02
assert deck < gear[2]-.08 < gear[2]+.08 < cz-cd/2 and deck < z-d/2-.49
assert abs(gear[1]-cy)+.51 < ch/2 and cy+ch/2 < y+h/2-.12
# The single row of dials is centred on the actual gear. The front bezel
# clears the sill and cornice. Side plates stand outside the old mullions.
axis=y+h/2-.12-1.16
assert abs(axis-gear[1])<.001 and axis-1.035>4.925 and axis+1.035<y+h/2-.23 and w/2>1.492
assert abs(y-h/2-4.18)<.001 and abs(y+h/2-7.365)<.001
print('Place triangle winding, snow flags and fitted station roofs match on client and server.')
blockers=[]
for c in client:
    x,z,y=c['center'];w,h,d=c['size']
    if z+h/2<.06 or z-h/2>1.65:continue
    a=radians(c['yaw']);blockers.append((x,y,w/2,d/2,cos(a),sin(a)))
# Require ground from the actual exported collision boxes so the search cannot take
# a shortcut through the decorative landscape. Index obstacles by metre for speed.
from math import floor, ceil
bins={}
for item in blockers:
    x,y,w,d,co,si=item
    ex=abs(w*co)+abs(d*si)+.31;ey=abs(w*si)+abs(d*co)+.31
    for ix in range(floor(x-ex),ceil(x+ex)+1):
        for iy in range(floor(y-ey),ceil(y+ey)+1):
            bins.setdefault((ix,iy),[]).append(item)
floors=[]
for collider in extra['colliders']:
    x,z,y=collider['center'];w,h,d=collider['size']
    if collider['name'] in ('Floor','Courtyard floor','Wing floor'):
        assert abs(z+h*.5)<.002
        floors.append((x-w/2,y-d/2,x+w/2,y+d/2))
assert len(floors)==13
def walk(x,y):
    if not any(x0<=x<=x1 and y0<=y<=y1 for x0,y0,x1,y1 in floors):return False
    for cx,cy,w,d,co,si in bins.get((floor(x),floor(y)),()):
        dx=x-cx;dy=y-cy
        lx=abs(co*dx-si*dy)-w;ly=abs(si*dx+co*dy)-d
        if max(0,lx)**2+max(0,ly)**2<.28**2:return False
    return True
scale=8
def flood(locked):
    start=(0,-55);q=deque([start]);seen={start};tested={start}
    while q:
        ix,iy=q.popleft()
        for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)):
            key=(ix+dx,iy+dy)
            if key in tested:continue
            tested.add(key)
            x,y=key[0]/scale,key[1]/scale
            if locked and abs(x)<1.38+.28 and abs(y+35.49)<.355+.28:continue
            if walk(x,y):
                q.append(key);seen.add(key)
    return seen
closed=flood(True)
assert not any(y/scale < -36.1 and abs(x/scale)<3.7 for x,y in closed),'Hidden room accessible through closed screen'
seen=flood(False)
def reach(x,y,r=.26):
    assert min(hypot(ix/scale-x,iy/scale-y) for ix,iy in seen)<=r,(x,y)
for x,y in [(0,2.8),(0,4.95),(-5,-10.75),(5,-10.75),(-9,-14),(0,-14),(9,-14),
            (-8,-20.3),(8,-20.3),(0,-26.7),(-9,-11.1),(8,-11.1),(0,-10.8)]:
    reach(x,y)
for x,y in [(-9,-27.5),(9,-27.5),(-5,-31.5),(5,-31.5),(0,-35.49),(0,-36.8)]:reach(x,y)
for x,_,y in extra['railStations']:reach(x,y,1.5)
for x,z in [(-2.2,4.85),(-4.26,4.22),(4.26,4.22),(-23.3,-10.46),(25.98,-19.32)]:
    assert not walk(x,z), ('missing solid',x,z)
for x,z in [(-2.2,5.85),(-22.6,-11.34),(25.98,-17.1),(25.98,-42.7),
            (25.98,-44.92),(25.98,-40.48),(26.42,-42.7)]:   # the last three: where Frost Halt's canopy and call post stood
    reach(x,z)
x,_,y=extra['exit'];reach(x,y,1.15)
for x,_,y in extra['festivalStations']:reach(x,y,1.44)
fire_x,_,fire_y=extra['firepit'];reach(fire_x+1.35,fire_y,.30)
assert len(select('Toasting fork'))==1
for x in [6.76,7.68,8.60]:reach(x,-9.12)
for y in (-17.1,-26,-34,-42.7,-49):reach(27.3,y,.2)
path=extra['expressPath'];from math import dist
assert len(path)>=300 and len(set(map(tuple,path)))==len(path)
assert path[0]==[29.65,0,-22.4] and path[extra['expressSouthIndex']]==[29.65,0,-48.]
length=sum(dist(p,path[(i+1)%len(path)]) for i,p in enumerate(path))
assert 240<length<400 and max(p[1] for p in path)>4.7
assert all(.05<dist(p,path[(i+1)%len(path)])<2 for i,p in enumerate(path))
assert len(select('Frostline road deck'))==1 and len(select('Frostline rails and sleepers'))==1
for c in client:
    if c['name'] in ('Floor','Wing floor','Courtyard floor'):continue
    x,h,y=c['center'];w,ch,d=c['size'];angle=radians(c['yaw'])
    for px,pz,py in path:
        dx,dy=px-x,py-y
        if h+ch*.5<pz+.18 or h-ch*.5>pz+3.2:continue
        assert hypot(max(abs(cos(angle)*dx-sin(angle)*dy)-w*.5,0),max(abs(sin(angle)*dx+cos(angle)*dy)-d*.5,0))>1.03,(c['name'],px,py)
for species in ('cedar','birch'):
    grove=select('Frostline '+species+' grove')
    assert len(grove)==20 and len({n['mesh'] for n in grove})==1
    for n in grove:
        x,y=floor_xy(n);assert min(hypot(x-px,y-py) for px,_,py in path)>=5.19
print(f'{length:.1f} m of continuous railway, 40 new Tripo trees, both platforms reachable.')
assert len(select('Cabaret chandelier'))==1 and len(select('Chandelier bay '))==2
for t in tables:
    x,y=floor_xy(t);reach(x,y,1.32)
for g in select('Parcel '):
    x,y=floor_xy(g);reach(x,y,1)
assert len(select('Festival light '))==3 and len(select('Winter spruce '))>70
assert len(select('Festival beacon glow'))==1
for a,_,b in extra['arrivalSlots']:reach(a,b,.14)
assert len(extra['arrivalSlots'])==30
for i,(a,_,b) in enumerate(extra['arrivalSlots']):
    assert all(hypot(a-x,b-y)>.85 for x,_,y in extra['arrivalSlots'][:i])
for node in seats:reach(*floor_xy(node),.90)
for a,_,b in extra['postClues']+extra['sealButtons']+[extra['telescope']]:reach(a,b,1.23)
for x in [-13,13]:reach(x,-10.75)
assert len(select('Meteor '))==9 and len(select('Audience star '))==12
assert len(doc['animations'])==7
for clip in doc['animations']:
    assert clip['channels']
    for channel in clip['channels']:
        sampler=clip['samplers'][channel['sampler']]
        times=[row[0] for row in accessor(doc,bin_data,sampler['input'])]
        values=accessor(doc,bin_data,sampler['output'])
        assert len(times)==len(values) and all(a<b for a,b in zip(times,times[1:]))
        assert all(isfinite(v) for row in values for v in row)
        if channel['target']['path']=='rotation':
            assert all(abs(sum(v*v for v in row)-1)<1e-5 for row in values)
for mesh_name,file in [('Frostline cedar','Frostline-Cedar'),('Frostline birch','Frostline-Birch'),('Clockwork carousel','Midnight-Post-Carousel'),('Turning telescope','Midnight-Post-Telescope'),
                       ('Tripo chair','Winterglass-Chair'),('Tripo chamberstick','Midwinter-Chamberstick'),('Carillon carved fireplace','Midwinter-Hearth'),
                       ('Winterglass ticket press','Winterglass-Press'),('Winterglass locomotive','Winterglass-Locomotive'),
                       ('Tripo parcel sleigh','Winterglass-Sleigh'),('Excursion engine','Noel-Express'),
                       ('Cabaret ribbon microphone','Noel-Microphone'),
                       ('Cabaret chandelier','Noel-Chandelier'),('Noel decorated fir','Starfall-Nordmann')]:
    mesh=next(m for m in doc['meshes'] if m['name']==mesh_name)
    pr=mesh['primitives'][0]
    folder = 'Authoring/train' if mesh_name=='Excursion engine' else 'Tripo'
    source,original=read_glb(root/folder/f'{file}.glb')
    for attr in ['NORMAL','TEXCOORD_0']:
        values=accessor(doc,bin_data,pr['attributes'][attr])
        assert all(isfinite(c) for v in values for c in v)
    def texture_bytes(model,raw,primitive):
        tex=model['materials'][primitive['material']]['pbrMetallicRoughness']['baseColorTexture']['index']
        img=model['images'][model['textures'][tex]['source']]
        view=model['bufferViews'][img['bufferView']]
        return raw[view['byteOffset']:view['byteOffset']+view['byteLength']]
    assert texture_bytes(doc,bin_data,pr)==texture_bytes(source,original,source['meshes'][0]['primitives'][0])

for name in ['Clockwork carousel','Music chest lid','Turning telescope']:assert len(select(name))==1
reach(-21.25,-12.85)
assert len(select('Walk ramp archive'))==1 and len(select('22 | Octagonal'))==1
assert len(select('Candle wick '))==12 and len(select('Hearth tongue '))==10 and len(select('Brazier tongue '))==10
assert len(select('Moon and aurora sky'))==1 and len(select('Moon shaft '))==4
assert any('KHR_materials_unlit' in m.get('extensions',{}) for m in doc['materials'])
assert len(select('Express reverser handle'))==1
assert all(len(select(n))==1 for n in ('Passing cirrus','Auroral curtains','Lunar mare'))
mats={m['name']:m for m in doc['materials']}
assert all(mats[n]['alphaMode']=='BLEND' for n in ('Sky cirrus','Sky aurora'))
assert all('baseColorTexture' in mats[n]['pbrMetallicRoughness'] for n in ('Wick radiance','Fire radiance','Lunar surface'))
circuits=[mats['Tree lamp '+str(i)] for i in range(8)]
assert len(select('Tree bough '))==3 and all(m['emissiveFactor'] for m in circuits)
assert len({n['mesh'] for n in select('Candle wick ')+select('Hearth tongue ')+select('Brazier tongue ')})==32
assert len(select('Express wheel '))==8 and len({n['mesh'] for n in select('Express wheel ')})==1
assert len(select('Express side rod '))==2 and len(select('Crossing bell '))==3
assert all(len(select(name))==1 for name in ('Lantern snow shed','Blue ice arcade','Solstice bell crossing','Express fitted chassis','Express wreath and lamps','Express carriage lantern'))
starfield=doc['meshes'][select('Winter star field')[0]['mesh']]
assert len(starfield['primitives'])==12 and triangles[select('Winter star field')[0]['mesh']]==552*8
assert set(mats['Stellar '+str(i)]['extensions']['KHR_materials_emissive_strength']['emissiveStrength'] for i in range(12))=={1.8}
# Weld UV seams by position and ensure every lunar edge has exactly two incident faces.
moon=doc['meshes'][select('Lunar mare')[0]['mesh']]['primitives'][0]
assert mats['Lunar surface'].get('alphaMode','OPAQUE')=='OPAQUE'
moon_points=[tuple(round(x,3) for x in pos) for pos in accessor(doc,bin_data,moon['attributes']['POSITION'])]
indices=[i for i, in accessor(doc,bin_data,moon['indices'])]
edges=Counter()
for i,j,k in zip(indices[::3],indices[1::3],indices[2::3]):
    for a,b in ((i,j),(j,k),(k,i)):edges[tuple(sorted((moon_points[a],moon_points[b])))]+=1
assert set(edges.values())=={2}
print('Verified a watertight opaque moon, 552 stars on 12 circuits, eight driving wheels, two coupling rods and three lit rail landmarks.')
area=sum((x1-x0)*(y1-y0) for x0,y0,x1,y1 in floors)
print(f'{area:.1f} square metres of modeled floor and courtyard. {len(seen)/scale**2:.1f} square metres reached by the player-footprint test.')
actual=sum(triangles[n['mesh']] for n in nodes if 'mesh' in n)
print(f'{len(seats)} seats / {len(tables)} tables with capacities {capacity} / 4 gifts. {actual:,} instanced triangles.')
print('Verified table and seat access, all thirty arrival positions, all station triggers, locked and open keeper room, clue stations, seven animation clips and east platform access and baked Tripo atlases.')

coach_rims=select('Coach wheel ')
assert len(coach_rims)==4 and len({n['mesh'] for n in coach_rims})==1
assert all(abs(n['translation'][1]-.511)<.001 for n in coach_rims)
