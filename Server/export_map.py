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
 # The hall's tree is grown by the client (Mod/HallTree.cs): boughs out to 1.4 m and parcels round its foot.
 # The box in the GLB is the old narrow fir's; nobody should walk through the parcels.
 for c in m['colliders']:
  if c.get('name')=='Fir':c['size']=[2.3,c['size'][1],2.3]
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
