"""Pack the private Meshy T3 GLB into StaticGltf's subset. Requires ffmpeg."""
from pathlib import Path
import hashlib
import json
import math
import struct
import subprocess
import sys

root = Path(__file__).resolve().parents[2] / 'Mod'
target = root / 'TreeDecor/ParlourWreath.glb'
source = Path(sys.argv[1]).read_bytes()
n, tag = struct.unpack_from('<I4s', source, 12)
assert tag == b'JSON'
doc = json.loads(source[20:20+n])
raw = source[28+n:]
views = doc['bufferViews']

def data(i):
    o = views[i].get('byteOffset', 0)
    return raw[o:o+views[i]['byteLength']]

# Convert glTF's linear roughness (G) and metallic (B) to Standard's metal (R)
# and smoothness (A). The main texture stays at native 2048 resolution.
def convert(index, name, filters):
    dst = root / ('FestiveSurfaces/parlour_wreath_' + name + '.png')
    subprocess.run(['ffmpeg','-loglevel','error','-y','-i','pipe:0','-vf',filters,
                    '-frames:v','1',str(dst)], input=data(index), check=True)

assert [i['bufferView'] for i in doc['images']] == [4,5,6]
convert(6, 'relief', 'scale=1024:1024:flags=lanczos,format=rgb24')
convert(5, 'metal', 'scale=512:512:flags=area,format=gbrap,geq=r=b(X\\,Y):g=0:b=0:a=255-g(X\\,Y),format=rgba')

# Keep topology, splitting corners only where an averaged vertex normal
# faces away from its triangle on overlapping needles or folds of the bow.
a = doc['accessors']
assert [v['bufferView'] for v in a] == [1,2,3,0] and a[3]['componentType'] == 5125
points = list(struct.iter_unpack('<fff',data(1)))
normal = list(struct.iter_unpack('<fff',data(3)))
uv = list(struct.iter_unpack('<ff',data(2)))
original, ntri = len(points), len(data(0))//12
indices = []
def dot(x,y):
    return sum(a*b for a,b in zip(x,y))
for face in struct.iter_unpack('<III',data(0)):
    p,q,r = (points[i] for i in face)
    d,e = ([x-y for x,y in zip(t,p)] for t in (q,r))
    f = [d[i-2]*e[i-1]-d[i-1]*e[i-2] for i in range(3)]
    area = math.sqrt(dot(f,f))
    if area < 1e-12:
        continue
    direction = [v/area for v in f]
    for i in face:
        if dot(direction,normal[i]) <= .01:
            indices.append(len(points))
            points.append(points[i])
            normal.append(direction)
            uv.append(uv[i])
        else:
            indices.append(i)
assert len(points) < 65536
a[0]['count'] = a[1]['count'] = a[2]['count'] = len(points)
a[3].update(componentType=5123, count=len(indices), min=[min(indices)], max=[max(indices)])
for key in ('min','max'):
    a[2].pop(key,None)
doc['images'] = doc['images'][:1]
doc['textures'] = doc['textures'][:1]
doc['samplers'] = doc['samplers'][:1]
doc['materials'][0].pop('normalTexture')
doc['materials'][0]['pbrMetallicRoughness'].pop('metallicRoughnessTexture')
doc['meshes'][0]['name'] = 'Alpine wreath'
def pack(fmt, array):
    return b''.join(struct.pack(fmt,*pt) for pt in array)
payload = bytearray()
chunks = [struct.pack('<%dH'%len(indices),*indices),pack('<3f',points),pack('<2f',uv),pack('<3f',normal),data(4)]
for i,chunk in enumerate(chunks):
    views[i].update(byteOffset=len(payload),byteLength=len(chunk))
    payload.extend(chunk)
    payload.extend(bytes((-len(payload))%4))
doc['bufferViews'] = views[:5]
doc['buffers'][0]['byteLength'] = len(payload)
header = json.dumps(doc,separators=(',',':')).encode()
header += b' ' * ((-len(header))%4)
glb = struct.pack('<4sIII4s',b'glTF',2,28+len(header)+len(payload),len(header),b'JSON')
glb += header + struct.pack('<I4s',len(payload),b'BIN\0') + payload
target.write_bytes(glb)
stats = dict(source='Meshy T3, private image-to-3D generation',source_sha256=hashlib.sha256(source).hexdigest(),
             runtime_sha256=hashlib.sha256(glb).hexdigest(),source_triangles=ntri,
             runtime_triangles=len(indices)//3,split_normals=len(points)-original)
target.with_suffix('.json').write_text(json.dumps(stats,indent=2)+'\n')
print(stats)
