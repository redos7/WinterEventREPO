"""Validate the nine toys, including reachable positions and parity with native physics."""
from collections import deque
from math import cos, radians, sin
from pathlib import Path
import json
import re
import sys
import wave

ROOT = Path(__file__).resolve().parents[1]
client = (ROOT / 'Mod/EstateParlours.cs').read_text()
server = (ROOT / 'Server/src/parlour.rs').read_text()
venue = json.loads((ROOT / 'Server/data/cabaret.json').read_text())
rooms = json.loads((ROOT / 'Mod/Venue/rooms.json').read_text())['estate']
names = ['foyer', 'ribbons', 'hearth', 'archive', 'observatory', 'tickets', 'station', 'icehouse', 'keeper']
assert set(names) == set(rooms) - {'conservatory'}


def numbers(text):
    return tuple(map(float, re.findall(r'-?\d+(?:\.\d*)?', text)))


def section(text, start, end):
    return text.split(start, 1)[1].split(end, 1)[0]


points = numbers(section(client, 'contacts = {', '};'))
assert len(points) == 27 and points == numbers(section(server, 'CONTACTS: [[f32; 3]; 9] = [', '];'))
assert numbers(section(client, 'choices = {', '};')) == numbers(section(server, 'MODES: [u8; 9] = [', '];'))
parts = numbers(section(client, 'box.size=size;', 'void BuildParlours()'))
assert parts == numbers(section(server, 'fn colliders()', '.into_iter()'))
assert len(parts) == 6 * 16

# Find walking paths from both foyers to interaction range. Use a 56 cm wide
# footprint against the actual oriented solid boxes, including all new cases.
floors = [(-21, 21, -14, -7.5), (-13, 13, -35.5, -27.5), (-4, 4, -41.5, -35.5)]
free = {(x, z) for a,b,c,d in floors for x in range(round(a*5)+1, round(b*5))
        for z in range(round(c*5), round(d*5))}
boxes = [(c['center'], c['size'], c['yaw']) for c in venue['colliders']]
boxes += [(parts[k:k+3], parts[k+3:k+6], 0) for k in range(0, len(parts), 6)]
for (x, y, z), (w, h, d), yaw in boxes:
    if y-h/2 > 1.62 or y+h/2 < .12:
        continue
    a, b = cos(radians(yaw)), sin(radians(yaw))
    r = (w+d)/2+.3
    if abs(x) > 21+r or z < -42-r or z > -7+r:
        continue
    for i in range(max(-105, int((x-r)*5)-1), min(106, int((x+r)*5)+2)):
        for j in range(max(-208, int((z-r)*5)-1), min(-36, int((z+r)*5)+2)):
            u, v = i/5-x, j/5-z
            if abs(u*a-v*b) < w/2+.28 and abs(u*b+v*a) < d/2+.28:
                free.discard((i,j))

queue = deque([(0, -40), (0, -157)])
reached = set()
while queue:
    x,z = queue.popleft()
    if (x,z) in free and (x,z) not in reached:
        reached.add((x,z))
        queue.extend(((x+1,z), (x-1,z), (x,z+1), (x,z-1)))

keys = 0
for i, name in enumerate(names):
    x,y,z = points[3*i:3*i+3]
    dx,dz = [(0,1),(0,-1),(0,-1),(-1,0),(-1,0),(-1,0),(0,1),(0,1),(-1,0)][i]
    for offset in ([0,-7.04] if i == 0 else [-1.16,-.58,0,.58,1.16] if i == 7 else [0]):
        def in_range(cell):
            a,b = cell[0]/5-x-offset, cell[1]/5-z
            return (.7 < a*dx+b*dz < 1.95 and abs(a*dz-b*dx) < .38
                    and a*a+b*b+(y-.55)**2 < 2.3**2)
        assert any(map(in_range, reached)), (name,offset)
        keys += 1
print(f'{len(names)} rooms, {keys} reachable keys and {len(parts)//6} matching solid cases.')

built = (ROOT / 'Mod/bin/Release/netstandard2.1/StarlightCabaret.dll').read_bytes() if '--built' in sys.argv else None
clips = sorted(ROOT.glob('Audio/winter-room-*.wav'))
assert len(clips) == 16
for clip in clips:
    with wave.open(str(clip)) as audio:
        assert audio.getparams()[:3] == (1, 2, 32000) and audio.getnframes() > 16000
    if built:
        assert clip.read_bytes() in built, clip
atlas = (ROOT / 'Mod/FestiveSurfaces/parlours.png').read_bytes()
assert atlas[16:24] == (3*640).to_bytes(4,'big') * 2
if built:
    assert atlas in built
print('16 mono cues and 9 textile cells verified' + (' in the Release assembly.' if built else '.'))

# The surface maps have independent resolutions and the same 6x5 slot layout.
from hashlib import sha256
import struct
surfaces = {'pigment':(1920,1600), 'relief':(960,800), 'glow':(384,320),
            'reflectance':(144,120), 'cards':(1536,1024), 'clock':(1024,1024),
            'orrery':(1024,1024), 'wreath_relief':(1024,1024)}
for kind in ('boards','walnut','brocade','brass','frost','wreath_metal'):
    surfaces[kind] = (512,512)
for kind, size in surfaces.items():
    path = ROOT / ('Mod/FestiveSurfaces/parlour_' + kind + '.png')
    data = path.read_bytes()
    assert struct.unpack_from('>II', data, 16) == size, path
    if built:
        assert data in built, path
model = ROOT / 'Mod/TreeDecor/ParlourWreath.glb'
asset = model.read_bytes()
record = json.loads(model.with_suffix('.json').read_text())
assert record['runtime_sha256'] == sha256(asset).hexdigest()
length, = struct.unpack_from('<I', asset, 12)
doc = json.loads(asset[20:20+length])
assert len(doc['meshes']) == 1 and len(doc['images']) == 1
primitive = doc['meshes'][0]['primitives'][0]
assert doc['accessors'][primitive['indices']]['count'] == record['runtime_triangles'] * 3
if built:
    assert asset in built
print(f"{len(surfaces)} finish maps and {record['runtime_triangles']} wreath triangles verified.")
