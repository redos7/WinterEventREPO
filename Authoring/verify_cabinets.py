"""Check the geometry, paint ramps, finish layers and local effect anchors."""
from collections import Counter
import hashlib
from pathlib import Path
import re
import struct
import sys
import numpy as np

from meshio_cabaret import read_glb, accessor

root = Path(__file__).resolve().parents[1]
path = root / 'Mod/TreeDecor/WinterCabinets.glb'
doc,data = read_glb(path)
family = doc['extras']['finishes']
assert set(family) == set(range(4))
assert len(doc['images']) == 5
for image, size in zip(doc['images'], [(256,len(family)*16)]*2 + [(1024,1024)]*2 + [(8,len(family)*8)]):
    view = doc['bufferViews'][image['bufferView']]
    assert struct.unpack_from('>II',data,view['byteOffset']+16) == size
assert len(doc['materials']) == 1
counts, bulbs = Counter(), 0
for entry in doc['meshes']:
    name = entry['name']
    assert name not in counts, name
    prim, = entry['primitives']
    assert prim['material'] == 0
    pos,norm,uv = [np.array(accessor(doc,data,prim['attributes'][k]))
                   for k in ('POSITION','NORMAL','TEXCOORD_0')]
    assert len(pos)==len(norm)==len(uv) and 0<len(pos)<65536, name
    assert np.isfinite(pos).all() and np.isfinite(norm).all()
    assert uv.min()>0 and uv.max()<1 and np.max(abs(1-np.linalg.norm(norm,axis=1))) < .0005, name
    faces = np.array(accessor(doc,data,prim['indices'])).reshape(-1,3)
    assert faces.max()<len(pos) and faces.min()>=0
    a,b,c = pos[faces].transpose(1,0,2)
    cross = np.cross(b-a,c-a)
    orientation = (cross*norm[faces].mean(axis=1)).sum(axis=1)
    assert np.all(orientation>0), (name,(orientation<=0).sum(),a[orientation<=0][:3])
    pigments = (uv[:,1]*len(family)).astype(int)[faces]
    assert (pigments==pigments[:,0:1]).all()
    for anchor in entry.get('extras',{}).get('glows',[]):
        assert len(anchor)==4 and np.isfinite(anchor).all() and 0<anchor[3]<1
        bulbs+=1
    counts[name]=len(faces)
code = '\n'.join(x.read_text() for x in (root/'Mod').glob('Estate*.cs'))
for name in counts:
    assert re.sub('[0-9]+$','',name) in code,name
if '--built' in sys.argv:
    dll = (root/'ci/plugin/StarlightCabaret.dll').read_bytes()
    assert path.read_bytes() in dll
print(f'Cabinets passed, {len(counts)} meshes, {sum(counts.values()):,} unique triangles, {bulbs} light anchors, 5 maps')
print('Cabinet SHA256',hashlib.sha256(path.read_bytes()).hexdigest())
