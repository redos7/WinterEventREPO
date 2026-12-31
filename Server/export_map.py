"""Export owner-authored Cabaret collision metadata; never reads game assemblies."""
import argparse,hashlib,json,pathlib,struct,subprocess
p=argparse.ArgumentParser();p.add_argument('source_repo');p.add_argument('--drinks-only',action='store_true');p.add_argument('--props-only',action='store_true');p.add_argument('--ref',default='origin/main');a=p.parse_args()
# Physics props are authored by hand in data/props.json (see PROPS.md), not in the GLB.
props=json.loads((pathlib.Path(__file__).parent/'data/props.json').read_text())
# A prop on a pin (Server/src/hinge.rs) says so in props.json; the map keeps the pins apart, by the prop's index.
hinges=[dict(prop=i,**p.pop('hinge')) for i,p in enumerate(props) if 'hinge' in p]
# The quest wing (Authoring/quest_wing.py): its room props follow the estate's,
# so the room definitions' prop indices are shifted past them.
quest_path=pathlib.Path(__file__).parent/'data/quest.json';quest=None
if quest_path.exists():
 quest=json.loads(quest_path.read_text());base=len(props)
 props=props+json.loads((pathlib.Path(__file__).parent/'data/quest_props.json').read_text())
 for room in quest['rooms']:room['props']=[base+i for i in room['props']]
def collision_mesh(doc,binary,node,omit=(),cuts=()):
 """Mirror the triangles the venue loader gives Unity after its terrain cuts."""
 name=node['name']
 def accessor(index):
  a=doc['accessors'][index];v=doc['bufferViews'][a['bufferView']]
  fmt,width={5126:('f',4),5123:('H',2),5125:('I',4)}[a['componentType']]
  components={'SCALAR':1,'VEC3':3}[a['type']];stride=v.get('byteStride',width*components);offset=v.get('byteOffset',0)+a.get('byteOffset',0)
  return [struct.unpack_from('<'+fmt*components,binary,offset+i*stride) for i in range(a['count'])]
 assert node.get('rotation',[0,0,0,1])==[0,0,0,1] and node.get('scale',[1,1,1])==[1,1,1], 'Unsupported collision transform'
 translation=node.get('translation',[0,0,0]);vertices=[];triangles=[];bases={}
 for slot,primitive in enumerate(doc['meshes'][node['mesh']]['primitives']):
  if omit and doc['materials'][primitive['material']]['name'] in omit:continue
  assert primitive.get('mode',4)==4
  pos=primitive['attributes']['POSITION']
  if pos not in bases:
   bases[pos]=len(vertices)
   vertices += [[p[0]+translation[0],p[1]+translation[1],-p[2]-translation[2]] for p in accessor(pos)]
  indices=[i[0]+bases[pos] for i in accessor(primitive['indices'])]
  for cut in sorted((c for c in cuts if c['slot']==slot),key=lambda c:-c['start']):
   span=slice(cut['start'],cut['start']+cut['count'])
   # Check the actual bar before opening the path, even if the GLB is reordered.
   for axis in (0,2):
    coords=[vertices[i][axis] for i in indices[span]]
    assert abs((min(coords)+max(coords))/2-cut['center'][axis])<cut.get('reach',.01)
   del indices[span]
  triangles += [[indices[i],indices[i+2],indices[i+1]] for i in range(0,len(indices),3)]
 return dict(name=name,vertices=vertices,triangles=triangles)

# (2.30) Third chairs: (table index in the GLB's order, angle round it in degrees), see dress().
THIRD_CHAIRS=[(1,13.0),(2,173.5),(4,55.0),(7,287.5),(9,29.0),(10,156.0)]
# (2.34.46) Log seats round the courtyard's fire: degrees round it (0 = map +x, 90 = +z, towards the hall), their middles
# COURT_REACH from the fire. The south, where the paved walk passes, stays open. Then a small pile of firewood.
COURT_LOGS=[28.0,92.0,148.0,204.0];COURT_REACH=2.25;COURT_LOG=[1.30,.46,.52];COURT_WOOD=dict(at=[-7.15,-15.55],face=18.0,size=[.92,.42,.46])

# How far neighbouring slabs of the snowfield's floor reach into each other, metres.
SEAM=.5

def furniture():
 """Solid furniture and posts added by the client or missing from the original GLB."""
 def block(name,x,z,w,d,height,base=0):
  return dict(name='Fixture '+name,center=[round(x,4),round(base+height/2,4),round(z,4)],size=[w,height,d],yaw=0.)
 # The desk stands on the raised floor. Its trailing cables and the aisle to the mic stay clear.
 yield block('DJ desk',-2.2,4.85,1.94,.91,1.06,.47)
 # winterglass.py gives the cabinet a solid but the oak top extends 10 cm above it.
 yield block('ticket counter',-10.15,-34.48,4.6,1.32,.12,1.12)
 # Only the freestanding frame is solid in the grove. The library shares
 # the snowfield's floor, with walls that only exist for visitors inside.
 yield block('moon door lintel',-42.25,24.35,2.68,.42,.64,2.29)
 for side in (-1,1):
  yield block('moon door post',-42.25+side*1.145,24.35,.39,.42,2.6,-.31)
  yield block('PA stack',side*4.26,4.23,.52,.47,1.97)
  yield block('carillon upright',7.67+side*1.56,-8.38,.21,.21,2.30)
  yield block('lantern court',side*2.85,-40.94,.19,.19,1.85)
 # The low rims of the bells are above a crouched player.
 yield block('carillon crossbar',7.69,-8.38,3.35,.27,.19,2.195)
 for i in range(3):
  diameter=round(.68-.074*i,3)
  yield block('brass bell',6.75+i*.92,-8.38,diameter,diameter,.54,1.35+.095*i)
 # The five shelves sit in the archive extension, beside the stair and landing.
 yield block('archive bookcases',-23.3,-10.46,3.33,.56,2.92)
 for z in (-17.1,):   # (the canopy of Frost Halt at -42.7 went with the halt, 2.34.42)
  for dz in (-2.22,2.22):
   yield block('canopy post',25.98,z+dz,.16,.17,2.91)
  yield block('platform canopy',26.88,z,2.32,5.05,.26,2.91)
 for i in (0,3,6,9):
  yield block('crossing lamp',14.24+i*1.27,-21.15,.14,.14,.73)

def dress(m):
 """What the server's map has beyond the GLB's own colliders. The same list is written to
 Mod/Venue/extras.json, which the client reads, so that prediction and authority stand on the same ground."""
 import re,math
 added=[]
 # The hall's tree is grown by the client (Mod/HallTree.cs): boughs out to 1.4 m and parcels round its foot.
 # The box in the GLB is the old narrow fir's; nobody should walk through the parcels.
 for c in m['colliders']:
  if c.get('name')=='Fir':c['size']=[2.3,c['size'][1],2.3];added.append(dict(c,resize=True))
 m['colliders']=[c for c in m['colliders'] if c.get('name') not in ('Inner snowfield','Tree trunk','Tree gap')]
 # The train's second stop is gone (2.34.42): its call post is still in the GLB, whose hash is the map's identity.
 gone=[dict(name='Call pedestal',center=[26.42,.57,-42.7])]
 m['colliders']=[c for c in m['colliders'] if not any(c.get('name')==g['name'] and math.dist(c['center'],g['center'])<.01 for g in gone)]
 # The GLB floors the buildings and a ring of open snow round the estate, and nothing between them: in the
 # gardens beside the hall, west of the courtyard and south of the station one walked off the edge and
 # fell through the snow. The visible plain lies at -0.31 everywhere; this is the same plain to stand on.
 offpath=json.loads((pathlib.Path(__file__).resolve().parents[1]/'Mod/Places/places.json').read_text())
 m['boiler']=next(site['route']['lock'] for site in offpath['places'] if site['id']=='boiler')
 cuts=offpath['cuts']
 replaced=['Canopy overhead','Trestle handrail']
 m['colliders']=[c for c in m['colliders'] if c.get('name') not in replaced]
 def subtract(rect,over=0):
  """The rectangle less the stairwells, in tiles; `over` widens each tile where it meets the one beside it."""
  tiles=[rect]
  for l,s,r,n in cuts:
   rest=[]
   for a,b,c,d in tiles:
    if c<=l or a>=r or d<=s or b>=n:
     rest.append((a,b,c,d));continue
    for x,z,u,v,side in [(a,b,l,d,0),(r,b,c,d,0),(max(a,l),b,min(c,r),s,over),(max(a,l),n,min(c,r),d,over)]:
     if x<u and z<v:rest.append((x-side,z,u+side,v))
   tiles=rest
  return tiles
 surface=subtract((-87.5,-100.5,87.5,82.5))
 # The ring as the GLB has it: this map may already carry the widened one.
 glb=(pathlib.Path(__file__).resolve().parents[1]/'Map/StarlightCabaret.glb').read_bytes()
 size=struct.unpack_from('<I',glb,12)[0];doc=json.loads(glb[20:20+size])
 ring=[c for c in doc['scenes'][0]['extras']['colliders'] if c['name']=='Outer snowfield']
 x0=max(c['center'][0]+c['size'][0]/2 for c in ring if c['center'][0]<-20 and c['size'][2]>50)
 x1=min(c['center'][0]-c['size'][0]/2 for c in ring if c['center'][0]>20 and c['size'][2]>50)
 z0=max(c['center'][2]+c['size'][2]/2 for c in ring if c['center'][2]<-40 and c['size'][0]>100)
 z1=min(c['center'][2]-c['size'][2]/2 for c in ring if c['center'][2]>10 and c['size'][0]>100)
 like=ring[0]
 # Slabs that only touched let a body that landed on the seam at a run slip between them and out of the world
 # (z 7.60, off the west gallery's deck). Each now reaches SEAM into its neighbour, at the same height. The snow one
 # sees is `surface` above, which still has no overlap.
 drawn={}
 for c in m['colliders']:
  if c.get('name')!='Outer snowfield':continue
  own,=[r for r in ring if r['center']==c['center']];drawn[tuple(c['center'])]=own['size']
  c['size']=[own['size'][0]+2*SEAM,own['size'][1],own['size'][2]+2*SEAM];added.append(dict(c,resize=True))
 for a,b,c,d in subtract((x0,z0,x1,z1),SEAM):
  plain=dict(name='Inner snowfield',center=[(a+c)/2,like['center'][1],(b+d)/2],size=[c-a,like['size'][1],d-b],yaw=0.0)
  m['colliders'].append(plain);added.append(plain)
  drawn[tuple(plain['center'])]=next(([z-x,plain['size'][1],n-s] for x,s,z,n in subtract((x0,z0,x1,z1)) if abs((x+z)-(a+c))<1e-6 and abs((s+n)-(b+d))<1e-6))
 # Trees one can walk up to stand in the way, like the five in the courtyard that always did.
 nodes=doc['nodes'];b=m['bounds']
 # The inside edge turns back on itself just south of the yard. Fair the
 # walkway between samples 39 and 48, keeping the rail bed and grade fixed.
 # The exported ribbon duplicates both ends of every span for flat shading.
 deck=next(mesh for mesh in m['meshes'] if mesh['name']=='Frostline road deck')
 # --props-only may start from an already fitted map.
 node=next(n for n in nodes if n.get('name')==deck['name'])
 deck.update(collision_mesh(doc,glb[28+size:],node))
 vertices=deck['vertices'];edits=[]
 start,end=39,48
 for i in range(start+1,end):
  t=(i-start)/(end-start)
  assert vertices[4*i]==vertices[4*i-3] and abs(vertices[4*i][0]-28)<.2
  for index in (4*i,4*i-3):
   for dim,control in [(0,28.12),(2,-52.87)]:
    vertices[index][dim]=round((1-t)**2*vertices[4*start][dim]+2*t*(1-t)*control+t*t*vertices[4*end][dim],6)
   edits.append([index,vertices[index]])
 # Keep the supports and cross braces. The retired mountain skirts would
 # put a vertical wall across both ends of the walk beneath the railway.
 surfaces={'Trestle towers and windbreaks':{'Mountain'}, 'Glasswater creek and moraine':set()}
 m['meshes']=[v for v in m['meshes'] if v['name'] not in surfaces and v['name']!='Glasswater rock and fittings']
 # The trail to the campfire crosses the inside rail. scenic_line.build emits
 # one bronze beam per handrail box, in the same order. Keep both end posts.
 rails=[c for c in doc['scenes'][0]['extras']['colliders'] if c['name']=='Trestle handrail']
 gap,=[i for i,c in enumerate(rails) if math.hypot(c['center'][0]+3.37,c['center'][2]-16.28)<.1]
 crossing=rails.pop(gap)
 # Beside the rails inside the snow tunnel: its own walls stand there now (the client keeps the bars for a world without `snow_tunnel`).
 tunnel=json.loads((pathlib.Path(__file__).resolve().parents[1]/'Mod/Grounds/tunnel.json').read_text());track=m['express_path'];along=[0.]
 for a,b2 in zip(track,track[1:]+track[:1]):along.append(along[-1]+math.dist(a,b2))
 def inside(c,beyond=0.):
  i=min(range(len(track)),key=lambda i:math.hypot(track[i][0]-c['center'][0],track[i][2]-c['center'][2]))
  return tunnel['span'][0]-beyond<along[i]<tunnel['span'][1]+beyond and math.hypot(track[i][0]-c['center'][0],track[i][2]-c['center'][2])<3.4
 walled=[c for c in rails if inside(c,1.2)];tunnelRails=[]
 m['colliders'].extend(c for c in rails if c not in walled);added.extend(dict(c,unless='snow_tunnel') if c in walled else c for c in rails)
 # The old shed's posts are in the GLB, whose hash is the map's identity; the tunnel's posts and walls in their place.
 m['colliders']=[c for c in m['colliders'] if c.get('name')!='Snow shed pier' and not c.get('name','').startswith('Snow tunnel ')]
 for c in doc['scenes'][0]['extras']['colliders']:
  if c['name']=='Snow shed pier':gone.append(dict(name=c['name'],center=c['center']));added.append(dict(c,unless='snow_tunnel'))
 for box in tunnel['colliders']:m['colliders'].append(box);added.append(dict(box,needs='snow_tunnel'))
 for name,omit in surfaces.items():
  node=next(n for n in nodes if n.get('name')==name)
  removed=[]
  if name=='Trestle towers and windbreaks':
   primitives=doc['meshes'][node['mesh']]['primitives']
   slot,=[i for i,p in enumerate(primitives) if doc['materials'][p['material']]['name']=='Bronze']
   count,remainder=divmod(doc['accessors'][primitives[slot]['indices']]['count'],len(rails)+1)
   assert not remainder and count==60
   railCut=dict(mesh=node['mesh'],slot=slot,start=gap*count,count=count,center=crossing['center']);removed=[railCut]
   # The snow tunnel (Authoring/snow_tunnel.py) has walls where the handrails stood from s 74 on: their bars and posts leave
   # the mesh. scenic_line.build emits a chestnut post and a bronze bar for each box, in the same order; the numbers are the GLB's own.
   posts,=[i for i,p in enumerate(primitives) if doc['materials'][p['material']]['name']=='Chestnut']
   assert doc['accessors'][primitives[posts]['indices']]['count']==count*(len(rails)+1)
   for i,c in enumerate(rails):
    if c not in walled:continue
    n=i+(i>=gap)
    for s in (slot,posts):tunnelRails.append(dict(mesh=node['mesh'],slot=s,start=n*count,count=count,center=c['center'],reach=2.4))
   removed+=tunnelRails
  if name=='Glasswater creek and moraine':
   # Same material split as Grounds.Glasswater. A single hard collider
   # swallowed every snow step on the ridge above the southern railway.
   snow={'Fresh snow','Frost tips','Deep glacial ice','Vein of ice'}
   hard={doc['materials'][p['material']]['name'] for p in doc['meshes'][node['mesh']]['primitives']}-snow
   for exclude,label,soft in [(hard,name,True),(snow,'Glasswater rock and fittings',False)]:
    part=collision_mesh(doc,glb[28+size:],node,exclude)
    # GLB primitives may share a POSITION buffer. Keep only referenced
    # points so the hard surfaces do not enlarge the drift height grid.
    used=sorted({i for t in part['triangles'] for i in t})
    remap={old:i for i,old in enumerate(used)}
    assert used
    m['meshes'].append(dict(name=label,snow=soft,vertices=[part['vertices'][i] for i in used],
                            triangles=[[remap[i] for i in t] for t in part['triangles']]))
  else:
   m['meshes'].append(collision_mesh(doc,glb[28+size:],node,omit,removed))
 m['colliders']=[c for c in m['colliders'] if not c['name'].startswith('Fixture ')]
 for box in furniture():
  m['colliders'].append(box);added.append(box)
 # VenueModel fits the first parcel clear of the stage. Always start from its authored home.
 parcel=next(n['translation'] for n in nodes if n.get('name')=='Parcel 01')
 m['gifts'][0]=[round(parcel[0]+.23,3),parcel[1],round(-parcel[2]+.31,3)]
 # The garden brazier has an authored interaction point; the fireplace's lamp marks the indoor flame.
 hearth=next(n['translation'] for n in nodes if n.get('name')=='Hearth fire')
 m['fires']=[doc['scenes'][0]['extras']['firepit'],[hearth[0],hearth[1],-hearth[2]]]
 # Trees of the model the line's embankment would bury stand elsewhere (Authoring/bank_trees.py; Mod/Grounds.cs
 # stands the very same nodes there), and so do their trunks.
 moved={t['node']:t['at'] for t in json.loads((pathlib.Path(__file__).resolve().parents[1]/'Mod/Grounds/layout.json').read_text()).get('moved_trees',[])}
 for node in nodes:
  kind=re.match(r'(Winter spruce|Frostline cedar grove|Frostline birch grove)',node.get('name',''))
  if not kind or 'mesh' not in node:continue
  t=node.get('translation',[0,0,0]);x,z=moved.get(node['name'],(t[0],-t[2]))
  # The painted cedar's pivot is in the canopy, about two metres from
  # the base. Use the trunk centre in mesh space, including on relocated trees.
  mesh=doc['meshes'][node['mesh']]
  material=doc['materials'][mesh['primitives'][0]['material']]['name']
  if material=='Tripo painted cedar':
   q=node['rotation'];angle=-2*math.atan2(q[1],q[3])
   x+=-1.25*math.cos(angle)-1.68*math.sin(angle)
   z+=1.25*math.sin(angle)-1.68*math.cos(angle)
  if not (b[0]-2<x<b[2]+2 and b[1]-2<z<b[3]+2):continue
  if any(c.get('name')=='Garden spruce' and abs(c['center'][0]-x)<.6 and abs(c['center'][2]-z)<.6 for c in m['colliders']):continue
  width=.72 if material=='Tripo painted cedar' else .46 if material=='Tripo painted birch' else .38
  trunk=dict(name='Tree trunk',center=[round(x,3),1.0,round(z,3)],size=[width,2.6,width],yaw=0.0)
  m['colliders'].append(trunk);added.append(trunk)
 # Allow the 40 cm capsule and two contact margins between neighbouring trunks.
 # Trunks closer together than a body is wide: nobody passes between them, and one who jumped into the gap was
 # wedged there, climbed it and was thrown up out of it by the solver. A box from trunk to trunk closes the gap.
 trunks=[c for c in added if c['name']=='Tree trunk']
 for i,a in enumerate(trunks):
  for c in trunks[i+1:]:
   dx,dz=c['center'][0]-a['center'][0],c['center'][2]-a['center'][2];d=math.hypot(dx,dz)
   if d<.05 or d-(a['size'][0]+c['size'][0])/2>=.46:continue
   gap=dict(name='Tree gap',center=[round(a['center'][0]+dx/2,3),1.0,round(a['center'][2]+dz/2,3)],size=[round(d,3),2.6,min(a['size'][0],c['size'][0])],yaw=round(math.degrees(math.atan2(-dz,dx)),2))
   m['colliders'].append(gap);added.append(gap)
 # What the client stands about the grounds (Mod/Grounds.cs) from Mod/Grounds/layout.json: generated models,
 # lamp posts, more spruces. Each gets a box turned the way the model is turned and as wide as the solid part of it.
 grounds=pathlib.Path(__file__).resolve().parents[1]/'Mod/Grounds';layout=json.loads((grounds/'layout.json').read_text());floor=layout['ground']
 m['colliders']=[c for c in m['colliders'] if not c.get('name','').startswith('Grounds ')]
 def placed(item,x,z):
  """Where a point of a model (in its file's own measure: x to its right, z out of its front) stands on the grounds."""
  turn=math.radians(item['face']+layout['fronts'].get(item['model'],180));k=item.get('scale',1)
  return [round(item['at'][0]+k*(x*math.cos(turn)-z*math.sin(turn)),3),round(item['at'][1]+k*(-x*math.sin(turn)-z*math.cos(turn)),3)]
 m.pop('stall',None);stall=None;snowmen=[]
 # Ground the estate model lays higher than the plain (the station's stone apron): what stands there stands on it.
 raised=layout.get("raised",[]);ground=floor
 for item in layout['props']:
  floor=next((r["top"] for r in raised if r["min"][0]<=item["at"][0]<=r["max"][0] and r["min"][1]<=item["at"][1]<=r["max"][1]),ground)
  w,tall,d=json.loads((grounds/(item['model']+'.json')).read_text())['size'];k=item.get('scale',1);part=layout['solid'].get(item['model'],[.88,.88]);yaw=float((item['face']+layout['fronts'].get(item['model'],180))%360)
  if item['model'].startswith('Snowman'):
   # Snowmen are not scenery any more: the server builds each of three lumps of snow (Server/src/snow.rs),
   # and they are knocked about, taken apart and built again like any others.
   snowmen.append(dict(at=[item['at'][0],floor,item['at'][1]],face=float(item['face']),radii=[.42,.31,.21] if item['model']=='SnowmanTall' else [.32,.23,.16]))
   # (The client keeps the block a server from before 2.17 has there, for when it is on such a server.)
   added.append(dict(name='Grounds '+item['model'],center=[item['at'][0],round(floor+tall*k/2,3),item['at'][1]],size=[round(w*k*part[0],3),round(tall*k,3),round(d*k*part[1],3)],yaw=yaw,unless='snow'));continue
  if item['model']=='Campfire':m['fires'].append([item['at'][0],round(floor+.55,3),item['at'][1]])
  if item['model']=='MarketStall':
   # The stall is a hut with a counter before it and an awning over the counter, not one block: one walks up
   # to the counter, and what is bought stands on it. (Measured on the model: the counter's top is 0.75 m up
   # and runs from 0.50 to 1.54 m out of the middle; the hut is 3 m wide.) The awning is cloth and stops nobody:
   # a box there left a gap over the counter too low to stand in, and whoever jumped up was squeezed out of it.
   # 2.25 (Authoring/stall225/build_stall.py): the hut is as wide and deep as before but its roof is a snowy gable,
   # so the block stops under the eaves and the roof is six steps, each no more than about 15 cm under the snow,
   # for a lump or a snowball to lie on; the two counter posts that carry the canopy stand on the counter's front
   # corners; the crates beside it and the chalk easel are solid now too. The cloth is still cloth.
   boxes=[('',-1.5,1.5,0,2.30,-1.40,.50),(' counter',-1.5,1.5,0,.75,.50,1.54)]
   # 2.25 pass 3 (stall-d): the lowest step ends at the wall line (was 1.72, the drawn eave): a player standing on the
   # woodpile (.74) or the side crates (.86) had his head in the eave's box and was pushed up onto the roof (stand, y 2.38).
   for n,(edge,top) in enumerate(((1.56,2.47),(1.40,2.65),(1.08,2.81),(.76,2.96),(.44,3.11),(.12,3.28))):
    boxes.append((' roof %d'%n,-edge,edge,2.30 if n==0 else boxes[-1][4],top,-1.62,.43))   # pass 3: front at the hut's wall (was .72, over the counter)
   boxes+=[(' post',-1.50,-1.38,.75,1.98,1.41,1.53),(' post',1.38,1.50,.75,1.98,1.41,1.53),
           (' crates',-2.27,-1.63,0,.86,.06,.54),(' crate',-2.17,-1.63,0,.40,.66,1.10),(' easel',1.72,2.44,0,1.30,1.19,1.81),
           # 2.25 pass 2 (Authoring/stall225/build_props.py): a covered woodpile against the right wall, solid as drawn
           (' woodpile',1.58,2.22,0,.74,-1.19,.09),
           # 2.25 pass 3 (build_stall.py back_wall()): a crate, a sled and a broom against the back wall, low (top .55)
           (' back',-.92,1.18,0,.55,-1.82,-1.40),
           # 2.25 pass 3 (stall-d): a stock jump is ~2 m, so from anything half a metre high beside the hut a player got onto
           # the roof (stand: feet 2.74 m off the woodpile) and could stand on its ridge. Over each such pile, its own outline
           # stands up to above the ridge: nobody stands on the piles, everybody still bumps into them as drawn.
           (' woodpile guard',1.58,2.22,.74,3.6,-1.19,.09),(' crates guard',-2.27,-1.63,.86,3.6,.06,.54),(' crate guard',-2.17,-1.63,.40,3.6,.66,1.10),
           # and the counter: its back half was under the roof's front edge, and from its top (.75) a stock jump reached it
           # (stand: feet 2.9 m there, then the ridge). The roof now starts at the wall, and a board stands before the gable
           # from the eave's top (above the head of whoever stands on the counter) to above the ridge.
           (' roof guard',-1.72,1.72,2.47,3.6,.43,.49),
           (' easel guard',1.72,2.44,1.30,3.6,1.19,1.81),(' back guard',-.92,1.18,.55,3.6,-1.82,-1.40)]
   for label,x0,x1,y0,y1,z0,z1 in boxes:
    at=placed(item,(x0+x1)/2,(z0+z1)/2);box=dict(name='Grounds MarketStall'+label,center=[at[0],round(floor+k*(y0+y1)/2,3),at[1]],size=[round(k*(x1-x0),3),round(k*(y1-y0),3),round(k*(z1-z0),3)],yaw=yaw)
    m['colliders'].append(box);added.append(box)
   spot=lambda x,z,y:(lambda at:[at[0],round(floor+k*y,3),at[1]])(placed(item,x,z))
   stall=dict(counter=spot(0,2.0,.9),serve=[spot(x,1.36,.75) for x in (-1.15,-.69,-.23,.23,.69,1.15)],stock=[item['at'][0],round(floor-1.2,3),item['at'][1]])
   m['stall']=stall;continue
  box=dict(name='Grounds '+item['model'],center=[item['at'][0],round(floor+tall*k/2,3),item['at'][1]],size=[round(w*k*part[0],3),round(tall*k,3),round(d*k*part[1],3)],yaw=yaw)
  m['colliders'].append(box);added.append(box)
 floor=ground
 for x,z in layout['lamps']:
  box=dict(name='Grounds lamp post',center=[x,round(floor+1.45,3),z],size=[.3,2.9,.3],yaw=0.0);m['colliders'].append(box);added.append(box)
 # Lanterns along the express's line (Authoring/line_dressing.py): each stands on the bank beside the track.
 for x,y,z in layout.get('line_lamps',[]):
  # LineLanterns extends each pole right down to the snow under the trestle.
  bottom=min(y-1.6,ground-.08);top=y+2.4
  box=dict(name='Grounds line lantern',center=[x,round((bottom+top)/2,3),z],size=[.15,round(top-bottom,3),.15],yaw=0.0)
  if inside(box):added.append(dict(box,unless='snow_tunnel'))     # (the tunnel has lamps of its own)
  else:m['colliders'].append(box);added.append(box)
 for tree in layout['trees']:
  box=dict(name='Grounds spruce',center=[tree['at'][0],1.0,tree['at'][1]],size=[.38,2.6,.38],yaw=0.0);m['colliders'].append(box);added.append(box)
 # The places off the paths (Authoring/places.py -> Mod/Places/places.json; Mod/Places.cs draws them): their walls,
 # loft and bench as boxes, their roofs and blown-in snow as triangles, and the pins the doors and lanterns turn on.
 m['colliders']=[c for c in m['colliders'] if not c.get('name','').startswith('Places ')]
 m['meshes']=[x for x in m['meshes'] if not x['name'].startswith('Places ')]
 for box in offpath['colliders']:m['colliders'].append(box);added.append(box)
 # The live map accepts 16 triangle meshes. Batch the static roofs,
 # preserving every face, winding and snow flag. Clients keep the individual meshes for surface sounds.
 batches={}
 for mesh in offpath['meshes']:
  name=mesh['name']
  if name.endswith(' roof') or name=='Places owlpost walks':name='Places roofs and walks'
  if name in ('Places lodge drift','Places rooftops snow'):name='Places drifts'
  batch=batches.setdefault(name,dict(name=name,vertices=[],triangles=[],snow=mesh['snow']))
  assert batch['snow']==mesh['snow']
  offset=len(batch['vertices'])
  batch['vertices'].extend(mesh['vertices'])
  batch['triangles'].extend([[i+offset for i in tri] for tri in mesh['triangles']])
 m['meshes'].extend(batches.values())
 m['hinges']=hinges
 # Ice: the pond, by the very outline the client draws its shore with (sixty-four radii in the layout). On it
 # the walk is slow to start and slow to stop (Server/src/motor.rs), and things and fallen bodies slide.
 pond=layout['pond'];n=len(pond['shore'])
 m['ice']=[dict(outline=[[round(pond['at'][0]+pond['rx']*.985*k*math.cos(i*2*math.pi/n),3),round(pond['at'][1]+pond['rz']*.985*k*math.sin(i*2*math.pi/n),3)] for i,k in enumerate(pond['shore'])],level=[round(floor-.3,3),round(floor+.6,3)])]
 # Somewhere to sit out of doors: two to a bench, one to a log by the fire. They follow the hall's thirty
 # chairs in the list of seats. A seat's position is half a metre under what one sits on, as the chairs' are;
 # the sitter looks the way the thing faces (0 is north, 90 east).
 m['seats']=m['seats'][:30];outdoor=[]
 for item in layout['props']:
  places,height={'Bench':((-.42,.42),.47),'LogSeat':((0,),.56)}.get(item['model'],((),0))
  face=math.radians(item['face']);fx,fz=math.sin(face),math.cos(face);k=item.get('scale',1)
  for side in places:
   turn=math.radians(item['face']+180)
   seat=dict(index=len(m['seats']),position=[round(item['at'][0]+fz*side*k+fx*.04,3),round(floor+height*k-.5,3),round(item['at'][1]-fx*side*k+fz*.04,3)],rotation=[0,round(math.sin(turn/2),6),0,round(math.cos(turn/2),6)])
   m['seats'].append(seat);outdoor.append(dict(seat,face=item['face'],on=item['model']))
 # (2.30) A third chair at each of the hall's six tables that had two (Authoring/build_hall.py lays out the first
 # thirty): the same chair, 1.04 m out from the table's centre, put into the widest gap but kept 0.6 m off the stage
 # outline and 0.62 m off the middle of the central aisle (chair corners). They follow the seats out of doors so that
 # no seat a 2.29 client knows changes its number; the client draws them from Mod/Venue/extras.json (on='Chair').
 # Angles are the build_hall convention (0 = map +x, 90 = map +z towards the stage); the sitter faces the table.
 m['colliders']=[c for c in m['colliders'] if not c.get('name','').startswith('Third chair ')]
 for table,degrees in THIRD_CHAIRS:
  x,_,z=m['tables'][table];t=math.radians(degrees);ux,uz=math.cos(t),math.sin(t);yaw=round(90-degrees,3)
  half=math.radians(yaw)/2;px,pz=round(x+1.04*ux,4),round(z+1.04*uz,4)
  seat=dict(index=len(m['seats']),position=[px,0,pz],rotation=[0,round(math.sin(half),6),0,round(math.cos(half),6)])
  m['seats'].append(seat);outdoor.append(dict(seat,face=round((270-degrees)%360,3),on='Chair'))
  n=seat['index']+1
  for box in (dict(name=f'Third chair seat {n}',center=[px,.25,pz],size=[.51,.5,.49],yaw=yaw),
              dict(name=f'Third chair back {n}',center=[round(x+1.24*ux,4),.68,round(z+1.24*uz,4)],size=[.48,.42,.105],yaw=yaw)):
   m['colliders'].append(box);added.append(box)
 # (2.34.46) The two logs that stood close by the courtyard's fire give way to four one sits on, after every seat a client
 # knows. The client keeps the old two for a server without `court_logs` (Mod/CourtFire.cs) and leaves the new ones out there.
 m['colliders']=[c for c in m['colliders'] if c.get('name')!='Fireside log']
 fire=doc['scenes'][0]['extras']['firepit']
 for c in doc['scenes'][0]['extras']['colliders']:
  if c['name']=='Fireside log':gone.append(dict(name=c['name'],center=c['center']));added.append(dict(c,unless='court_logs'))
 for degrees in COURT_LOGS:
  t=math.radians(degrees);x,z=round(fire[0]+COURT_REACH*math.cos(t),3),round(fire[2]+COURT_REACH*math.sin(t),3)
  face=(270-degrees)%360;turn=math.radians(face+180)
  box=dict(name='Grounds LogSeat',center=[x,round(COURT_LOG[1]/2,3),z],size=[COURT_LOG[0],COURT_LOG[1],COURT_LOG[2]],yaw=round((face+180)%360,3))
  m['colliders'].append(box);added.append(dict(box,needs='court_logs'))
  seat=dict(index=len(m['seats']),position=[x,round(COURT_LOG[1]-.5,3),z],rotation=[0,round(math.sin(turn/2),6),0,round(math.cos(turn/2),6)])
  m['seats'].append(seat);outdoor.append(dict(seat,face=round(face,3),on='LogSeat',needs='court_logs'))
 box=dict(name='Grounds court firewood',center=[COURT_WOOD['at'][0],COURT_WOOD['size'][1]/2,COURT_WOOD['at'][1]],size=COURT_WOOD['size'],yaw=COURT_WOOD['face'])
 m['colliders'].append(box);added.append(dict(box,needs='court_logs'))
 # (2.34.46) And a cup before each third chair, as far from the table's middle and as high as the thirty others are.
 cups=[]
 for table,degrees in THIRD_CHAIRS:
  x,_,z=m['tables'][table];t=math.radians(degrees);cups.append([round(x+.445*math.cos(t),4),m['drinks'][0][1],round(z+.445*math.sin(t),4)])
 m['third_drinks']=cups
 m['snowmen']=snowmen
 # Snow lying about the grounds, the embankment the line runs on and the gallery under the ice arcade
 # (Authoring/snow_grounds.py; Mod/Grounds.cs draws Mod/Grounds/terrain.json and collides with it): the very same
 # triangles to stand on, slide down and throw at. The drifts and the embankment are snow one packs a snowball on.
 m['meshes']=[x for x in m['meshes'] if not x['name'].startswith('Grounds ')]
 terrain=json.loads((grounds/'terrain.json').read_text())
 # Snow has already been fitted around the buildings before baking its normals.
 for part in terrain['parts']:
  if part.get('collide'):m['meshes'].append(dict(name=part['name'],vertices=part['vertices'],triangles=part['triangles'],snow=bool(part.get('snow'))))
 # (2.25) and the crawlway's snow bank in the west field (Authoring/crawlway.py), the same triangles the client draws.
 for part in json.loads((grounds/'crawlway.json').read_text())['parts']:
  if part.get('collide'):m['meshes'].append(dict(name=part['name'],vertices=part['vertices'],triangles=part['triangles'],snow=bool(part.get('snow'))))
 # Ground that is snow (one packs a snowball on it, and a lump rolled over it grows): the plain round the
 # buildings, the fields beyond it and the courtyard.
 # (Each slab's own part, without what it reaches into its neighbours.)
 field=lambda c:drawn.get(tuple(c['center']),c['size'])
 m['snow']=[dict(min=[round(c['center'][0]-field(c)[0]/2,3),round(c['center'][2]-field(c)[2]/2,3)],max=[round(c['center'][0]+field(c)[0]/2,3),round(c['center'][2]+field(c)[2]/2,3)],top=round(c['center'][1]+c['size'][1]/2,3)) for c in m['colliders'] if c.get('name') in ('Inner snowfield','Outer snowfield','Courtyard floor') and not c.get('yaw')]
 out=pathlib.Path(__file__).resolve().parents[1]/'Mod/Venue/extras.json';out.parent.mkdir(exist_ok=True)
 out.write_text(json.dumps(dict(colliders=added,replaced=replaced,gone=gone,surface=surface,cuts=cuts,ice=m['ice'],seats=outdoor,cups=cups,stall=stall,snow=m['snow'],deck=edits,railCut=railCut,tunnelRails=tunnelRails),separators=(',',':'))+'\n')
 print(len(m['ice']),'sheet of ice,',len(outdoor),'seats out of doors,',len(snowmen),'snowmen on',len(m['snow']),'fields of snow')
 print(len(added),'colliders beyond the GLB:',sum(1 for c in added if c['name']=='Tree trunk'),'tree trunks,',sum(1 for c in added if c['name']=='Tree gap'),'gaps between them closed,',sum(1 for c in added if c['name'].startswith('Grounds ')) ,'on the grounds, stairwells',cuts)
if a.props_only:
 path=pathlib.Path(__file__).parent/'data/cabaret.json';previous=json.loads(path.read_text());previous['props']=props
 if quest:previous['quest']=quest
 dress(previous)
 path.write_text(json.dumps(previous,separators=(',',':'))+'\n');print(len(props),'props');raise SystemExit
commit=subprocess.check_output(['git','-C',a.source_repo,'rev-parse',a.ref],text=True).strip()
data=subprocess.check_output(['git','-C',a.source_repo,'show',commit+':Map/StarlightCabaret.glb'])
magic,version,length=struct.unpack_from('<III',data);assert (magic,version,length)==(0x46546c67,2,len(data))
size,tag=struct.unpack_from('<II',data,12);assert tag==0x4e4f534a
doc=json.loads(data[20:20+size]);extra=doc['scenes'][0]['extras'];seats=[]
for node in doc['nodes']:
 if not node.get('name','').startswith('Seat '):continue
 v=node.get('translation',[0,0,0]);q=node.get('rotation',[0,0,0,1])
 seats.append(dict(index=int(node['name'][5:])-1,position=[v[0],v[1],-v[2]],rotation=[-q[0],-q[1],q[2],q[3]]))
output=dict(schema=1,name='Starlight Cabaret',source_commit=commit,glb_sha256=hashlib.sha256(data).hexdigest(),origin=[0,0,-68],colliders=extra['colliders'],arrivals=extra['arrivalSlots'],bounds=extra['accessibleBounds'],seats=sorted(seats,key=lambda s:s['index']),post_clues=extra['postClues'],seal_buttons=extra['sealButtons'],express_path=extra['expressPath'],rail_stations=extra['railStations'])
output.update(microphone=extra['microphone'],telescope=extra['telescope'],festival_stations=extra['festivalStations'],express_south_index=extra['expressSouthIndex'])
for prefix,key in [('Table ','tables'),('Parcel ','gifts'),('Place ','drinks')]:
 output[key]=[[n.get('translation',[0,0,0])[0],n.get('translation',[0,0,0])[1],-n.get('translation',[0,0,0])[2]] for n in doc['nodes'] if n.get('name','').startswith(prefix) and n['name'][len(prefix):].isdigit()]

# The Unity view has three additional MeshColliders beyond extras.colliders:
# the stage, archive walking ramp and raised Frostline road. Export the owner's
# triangles too, otherwise native players fall through the road/upper archive.
binary_start=20+size+8
binary=data[binary_start:]
meshes=[]
for node in doc['nodes']:
 name=node.get('name','')
 if name not in [extra['stageMesh'],'Frostline road deck'] and not name.startswith('Walk ramp '):continue
 meshes.append(collision_mesh(doc,binary,node))
output['meshes']=meshes
assert len(meshes)==3

assert len(output['arrivals'])==len(seats)==30
path=pathlib.Path(__file__).parent/'data/cabaret.json'
if a.drinks_only:
 previous=json.loads(path.read_text());previous['drinks']=output['drinks'];output=previous
output['props']=props
if quest:output['quest']=quest
dress(output)
path.write_text(json.dumps(output,separators=(',',':'))+'\n')
print(commit,output['glb_sha256'],len(output['colliders']),'colliders')
