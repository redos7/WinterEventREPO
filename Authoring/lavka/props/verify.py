"""Validate the new prop set against the live shelf dimensions and the server's pickup shape."""
from pathlib import Path
import hashlib
import io
import json
import struct
import sys

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[3]
grounds = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT/'Mod/Grounds'
raw = (grounds/'MarketStallProps.glb').read_bytes()
info = json.loads((grounds/'MarketStallProps.json').read_text())
assert hashlib.sha256(raw).hexdigest() == info['runtime_sha256']
assert struct.unpack_from('<I', raw, 8)[0] == len(raw) == info['bytes']
length, = struct.unpack_from('<I', raw, 12)
doc = json.loads(raw[20:20+length])
data = raw[28+length:]
assert len(doc['materials']) == 1 and len(doc['images']) == 2
assert sorted(m['name'] for m in doc['meshes']) == sorted(info['meshes'])
assert len(doc['meshes']) == 13


def view(index):
    b = doc['bufferViews'][index]
    start = b.get('byteOffset', 0)
    assert start % 4 == 0 and start + b['byteLength'] <= len(data)
    return data[start:start+b['byteLength']]


def array(index):
    a = doc['accessors'][index]
    return np.frombuffer(view(a['bufferView']), {5123: '<u2', 5126: '<f4'}[a['componentType']]).reshape(a['count'], -1)


def triangles(name):
    p, = next(m for m in doc['meshes'] if m['name'] == name)['primitives']
    pos = array(p['attributes']['POSITION'])
    faces = array(p['indices']).reshape(-1, 3)
    assert len(faces) == info['triangles'][name] and faces.max() < len(pos)
    uv = array(p['attributes']['TEXCOORD_0'])
    assert len(uv) == len(pos) and uv.min() >= 0 and uv.max() <= 1
    return pos[faces]


for img, size in zip(doc['images'], [2048, 512]):
    im = Image.open(io.BytesIO(view(img['bufferView'])))
    assert im.size == (size, size)
    im.verify()
assert sum(len(triangles(k)) for k in info['meshes']) == info['runtime_triangles']
mugs = [p for p in json.loads((ROOT/'Server/data/props.json').read_text()) if p['kind'] == 'stall_mug']
assert len(mugs) == 2 and mugs[0]['shape'] == mugs[1]['shape']
cup = triangles('phys_mug').reshape(-1, 3)
half, radius = [mugs[0]['shape'][k] for k in ['half_height', 'radius']]
assert np.allclose([cup[:, 1].min(), cup[:, 1].max()], [-half, half])
# The handle protrudes. Measure the barrel away from the handle and rolled lip.
wall = cup[(cup[:, 0] < 0) & (np.abs(cup[:, 1]) < .8*half)]
assert len(wall) and np.max(np.linalg.norm(wall[:, [0, 2]], axis=1)) <= radius + .002
stock = triangles('shelf_kind_0')
bounds = []
for i in range(6):
    cone = stock[199*i:199*(i+1)]
    holder = stock[1194+i*58:1194+(i+1)*58]
    item = np.vstack([cone, holder]).reshape(-1, 3)
    assert abs(item[:, 1].min()-1.015) < .0001 and item[:, 1].max() < 1.385
    assert item[:, 2].min() > -1.22 and item[:, 2].max() < -.96
    bounds.append([item[:, 0].min(), item[:, 0].max()])
gap = min(b[0]-a[1] for a, b in zip(bounds, bounds[1:]))
assert gap > .009
all_props = triangles('StallProps')
samovar = all_props[6666:8866].reshape(-1, 3)
jar = all_props[8866:10316].reshape(-1, 3)
assert np.allclose([samovar[:, 1].min(), samovar[:, 1].max(), jar[:, 1].min()], [.75, 1.25, .75])
assert jar[:, 0].min() > all_props[:800, :, 0].max()
lid = samovar[samovar[:, 1] > 1.245].mean(0)
steam = next(n for n in doc['nodes'] if n['name'] == 'samovar_steam')['translation']
assert np.linalg.norm(lid-steam) < .01
layout = json.loads((ROOT/'Mod/Grounds/layout.json').read_text())
stall, = (p for p in layout['props'] if p['model'] == 'MarketStall')
assert stall['face'] + layout['fronts']['MarketStall'] == 450 and stall['scale'] == 1
slots = json.loads((ROOT/'Mod/Venue/extras.json').read_text())['stall']['serve']
clear = stall['at'][0] - max(jar[:, 2].max(), samovar[:, 2].max()) - max(x for x, _, _ in slots)
assert clear > .3
print(f"PASS {info['runtime_triangles']} triangles, 13 meshes, 1 material, two {2000*half:.0f} mm mugs")
print(f"Minimum popper gap {gap*1000:.1f} mm. Serving centres to new counter props >= {clear*100:.1f} cm.")
