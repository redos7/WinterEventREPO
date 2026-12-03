"""Export owner-authored Cabaret collision metadata; never reads game assemblies."""
import argparse,hashlib,json,pathlib,struct,subprocess
p=argparse.ArgumentParser();p.add_argument('source_repo');p.add_argument('--drinks-only',action='store_true');p.add_argument('--props-only',action='store_true');p.add_argument('--ref',default='origin/main');a=p.parse_args()
# Physics props are authored by hand in data/props.json (see PROPS.md), not in the GLB.
props=json.loads((pathlib.Path(__file__).parent/'data/props.json').read_text())
# The quest wing (Authoring/quest_wing.py): its room props follow the estate's,
# so the room definitions' prop indices are shifted past them.
quest_path=pathlib.Path(__file__).parent/'data/quest.json';quest=None
if quest_path.exists():
 quest=json.loads(quest_path.read_text());base=len(props)
 props=props+json.loads((pathlib.Path(__file__).parent/'data/quest_props.json').read_text())
 for room in quest['rooms']:room['props']=[base+i for i in room['props']]
def dress(m):
 """What the server's map has beyond the GLB's own colliders. The same list is written to
 Mod/Venue/extras.json, which the client reads, so that prediction and authority stand on the same ground."""
 import re
 added=[]
 # The hall's tree is grown by the client (Mod/HallTree.cs): boughs out to 1.4 m and parcels round its foot.
 # The box in the GLB is the old narrow fir's; nobody should walk through the parcels.
 for c in m['colliders']:
  if c.get('name')=='Fir':c['size']=[2.3,c['size'][1],2.3];added.append(dict(c,resize=True))
 m['colliders']=[c for c in m['colliders'] if c.get('name') not in ('Inner snowfield','Tree trunk')]
 # The GLB floors the buildings and a ring of open snow round the estate, and nothing between them: in the
 # gardens beside the hall, west of the courtyard and south of the station one walked off the edge and
 # fell through the snow. The visible plain lies at -0.31 everywhere; this is the same plain to stand on.
 ring=[c for c in m['colliders'] if c.get('name')=='Outer snowfield']
 x0=max(c['center'][0]+c['size'][0]/2 for c in ring if c['center'][0]<-20 and c['size'][2]>50)
 x1=min(c['center'][0]-c['size'][0]/2 for c in ring if c['center'][0]>20 and c['size'][2]>50)
 z0=max(c['center'][2]+c['size'][2]/2 for c in ring if c['center'][2]<-40 and c['size'][0]>100)
 z1=min(c['center'][2]-c['size'][2]/2 for c in ring if c['center'][2]>10 and c['size'][0]>100)
 like=ring[0];plain=dict(name='Inner snowfield',center=[(x0+x1)/2,like['center'][1],(z0+z1)/2],size=[x1-x0,like['size'][1],z1-z0],yaw=0.0)
 m['colliders'].append(plain);added.append(plain)
 # Trees one can walk up to stand in the way, like the five in the courtyard that always did.
 glb=(pathlib.Path(__file__).resolve().parents[1]/'Map/StarlightCabaret.glb').read_bytes()
 size=struct.unpack_from('<I',glb,12)[0];nodes=json.loads(glb[20:20+size])['nodes'];b=m['bounds']
 for node in nodes:
  kind=re.match(r'(Winter spruce|Frostline cedar grove|Frostline birch grove)',node.get('name',''))
  if not kind or 'mesh' not in node:continue
  t=node.get('translation',[0,0,0]);x,z=t[0],-t[2]
  if not (b[0]-2<x<b[2]+2 and b[1]-2<z<b[3]+2):continue
  if any(c.get('name')=='Garden spruce' and abs(c['center'][0]-x)<.6 and abs(c['center'][2]-z)<.6 for c in m['colliders']):continue
  width=.82 if kind.group(1)=='Winter spruce' else .6
  trunk=dict(name='Tree trunk',center=[round(x,3),1.0,round(z,3)],size=[width,2.6,width],yaw=0.0)
  m['colliders'].append(trunk);added.append(trunk)
 # What the client stands about the grounds (Mod/Grounds.cs) from Mod/Grounds/layout.json: generated models,
 # lamp posts, more spruces. Each gets a box turned the way the model is turned and as wide as the solid part of it.
 grounds=pathlib.Path(__file__).resolve().parents[1]/'Mod/Grounds';layout=json.loads((grounds/'layout.json').read_text());floor=layout['ground']
 m['colliders']=[c for c in m['colliders'] if not c.get('name','').startswith('Grounds ')]
 for item in layout['props']:
  w,tall,d=json.loads((grounds/(item['model']+'.json')).read_text())['size'];k=item.get('scale',1);part=layout['solid'].get(item['model'],[.88,.88])
  box=dict(name='Grounds '+item['model'],center=[item['at'][0],round(floor+tall*k/2,3),item['at'][1]],size=[round(w*k*part[0],3),round(tall*k,3),round(d*k*part[1],3)],yaw=float((item['face']+layout['fronts'].get(item['model'],180))%360))
  m['colliders'].append(box);added.append(box)
 for x,z in layout['lamps']:
  box=dict(name='Grounds lamp post',center=[x,round(floor+1.45,3),z],size=[.3,2.9,.3],yaw=0.0);m['colliders'].append(box);added.append(box)
 for tree in layout['trees']:
  box=dict(name='Grounds spruce',center=[tree['at'][0],1.0,tree['at'][1]],size=[.82,2.6,.82],yaw=0.0);m['colliders'].append(box);added.append(box)
 out=pathlib.Path(__file__).resolve().parents[1]/'Mod/Venue/extras.json';out.parent.mkdir(exist_ok=True)
 out.write_text(json.dumps(dict(colliders=added),separators=(',',':'))+'\n')
 print(len(added),'colliders beyond the GLB:',sum(1 for c in added if c['name']=='Tree trunk'),'tree trunks,',sum(1 for c in added if c['name'].startswith('Grounds ')),'on the grounds, plain',plain['center'],plain['size'])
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
def accessor(index):
 a=doc['accessors'][index];v=doc['bufferViews'][a['bufferView']]
 fmt,width={5126:('f',4),5123:('H',2),5125:('I',4)}[a['componentType']]
 components={'SCALAR':1,'VEC3':3}[a['type']];stride=v.get('byteStride',width*components);offset=v.get('byteOffset',0)+a.get('byteOffset',0)
 return [struct.unpack_from('<'+fmt*components,binary,offset+i*stride) for i in range(a['count'])]
meshes=[]
for node in doc['nodes']:
 name=node.get('name','')
 if name not in [extra['stageMesh'],'Frostline road deck'] and not name.startswith('Walk ramp '):continue
 assert node.get('rotation',[0,0,0,1])==[0,0,0,1] and node.get('scale',[1,1,1])==[1,1,1], 'Unsupported collision transform'
 translation=node.get('translation',[0,0,0]);vertices=[];triangles=[];bases={}
 for primitive in doc['meshes'][node['mesh']]['primitives']:
  assert primitive.get('mode',4)==4
  pos=primitive['attributes']['POSITION']
  if pos not in bases:
   bases[pos]=len(vertices)
   vertices += [[p[0]+translation[0],p[1]+translation[1],-p[2]-translation[2]] for p in accessor(pos)]
  indices=[i[0]+bases[pos] for i in accessor(primitive['indices'])]
  triangles += [[indices[i],indices[i+2],indices[i+1]] for i in range(0,len(indices),3)]
 meshes.append(dict(name=name,vertices=vertices,triangles=triangles))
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
