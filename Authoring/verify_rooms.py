"""Check runtime detail against the two embedded maps and the authoritative quest layout."""
import gzip
import hashlib
import json
import math
import sys
from room_detail import ROOT, OUTPUT, LAYOUT, design
from collections import Counter
from meshio_cabaret import read_glb, accessor


def bounds(part):
    # Conservative world bounds, including sloped and tapered rods.
    a, b = part[1:4], part[4:7]
    if len(part) == 13:
        pts = [part[i:i+3] for i in (1,4,7,10)]
        assert min(math.dist(pts[i], pts[(i+1)%3]) for i in range(3)) > .001
        return [(min(axis),max(axis)) for axis in zip(*pts)]
    if len(part) == 7:
        assert min(b) > 0
        return [(c-d/2, c+d/2) for c, d in zip(a, b)]
    r, s, n = part[7:]
    length = math.dist(a, b)
    assert length > .002 and min(r, s) > 0 and 3 <= n <= 24
    result = []
    for start, end in zip(a, b):
        k = math.sqrt(max(0, 1-((end-start)/length)**2))
        result.append((min(start-k*r, end-k*s), max(start+k*r, end+k*s)))
    return result


def clear(point, box, half):
    return any(p+h <= lo or p-h >= hi for p, h, (lo, hi) in zip(point, half, box))


details = json.loads(OUTPUT.read_text())
assert details == design(), 'Regenerate Mod/Venue/rooms.json with Authoring/room_detail.py'
wing = json.loads((ROOT/'Mod/Quest/wing.json').read_text())
quest = json.loads((ROOT/'Server/data/quest.json').read_text())
server = json.loads((ROOT/'Server/data/cabaret.json').read_text())
assert wing['colliders'] == quest['colliders'] == server['quest']['colliders']
assert wing['lights'] == LAYOUT['lights']
rooms = {r['id']: r for r in quest['rooms'] if r['id'] != 'voyage'}
assert len(rooms) == 21 and rooms.keys() <= details['rooms'].keys()
assert len(details['rooms']) == 31
maps = [read_glb(path)[0] for path in sorted((ROOT/'Map').glob('QuestWing*.glb'))]
placed = {n['name']: (mesh, n) for mesh in maps for n in mesh['nodes'] if 'room' in n.get('extras', {}) and (mesh is not maps[0] or n['name'] not in wing['retired'])}
assert details['fit'].keys() <= placed.keys()
for name, fit in details['fit'].items():
    assert len(fit) == 6 and all(map(math.isfinite, fit)) and min(fit[3:]) > 0
    mesh, n = placed[name]
    a = mesh['accessors'][mesh['meshes'][n['mesh']]['primitives'][0]['attributes']['POSITION']]
    scale = n.get('scale', [1]*3)[1]*fit[4]
    bottom, top = [a[key][1]*scale+n['translation'][1]+fit[1] for key in ('min', 'max')]
    if name.startswith('persian_rug'):
        assert -.005 <= bottom <= 0 and .01 <= top <= .02
    if name.startswith('pendant_lamp'):
        h = rooms[n['extras']['room']]['size'][1]
        assert bottom > 2.5 and min(abs(top-h), abs(top-(h-.22))) < .005

# Check the baked rack selected by RoomDetail.FitRack against the stone
# jambs. An art rebake must not leave a pad behind or split a triangle.
for path in (ROOT/'Map').glob('QuestWing*.glb'):
    doc, data = read_glb(path)
    rack = next((n for n in doc['nodes'] if n['name'] == 'Room.scales_fit'), None)
    if rack:
        break
assert rack
primitive, = doc['meshes'][rack['mesh']]['primitives']
vertices = accessor(doc, data, primitive['attributes']['POSITION'])
selected = {i for i, (x, y, z) in enumerate(vertices)
            if 193 < x < 198 and .24 < y < .60 and 29 < z < 29.65}
indices = [k for k, in accessor(doc, data, primitive['indices'])]
hits = [sum(k in selected for k in indices[i:i+3]) for i in range(0, len(indices), 3)]
assert set(hits) == {0, 3} and hits.count(3) == 7*12
center, scale = details['rack']
assert all(190 < center+(vertices[i][0]-195.5)*scale < 194.5 for i in selected)
for part in details['rooms']['scales']:
    if part[2] < .6 and part[3] > -29.65:
        assert bounds(part)[0][1] < 194.5

# Check both the solid fittings and the passages beside them at player height.
def blocked(x, z):
    for box in wing['colliders']:
        u, y, v = box['center']
        w, h, d = box['size']
        if y+h/2 <= .02 or y-h/2 >= 1.7:
            continue
        a = math.radians(box['yaw'])
        dx = abs((x-u)*math.cos(a)-(z-v)*math.sin(a))-w/2
        dz = abs((x-u)*math.sin(a)+(z-v)*math.cos(a))-d/2
        if math.hypot(max(dx, 0), max(dz, 0)) < .19:
            return True
    return False


for x, z in [(192.35, -29.35), (200, -44.65), (209, -43.8), (188, 4.2), (199.15, -6.02)]:
    assert blocked(x, z), ('missing quest fixture', x, z)
for x, z in [(201.4, -44.65), (199.15, -4.55), (186, -2), (190, -2)]:
    assert not blocked(x, z), ('blocked quest aisle', x, z)

extras = json.loads((ROOT/'Mod/Venue/extras.json').read_text())
def trunks(scene):
    return [c for c in scene['colliders'] if c['name'] in ('Tree trunk', 'Grounds spruce', 'Tree gap')]
assert trunks(extras) == trunks(server)

# TextMeshPro labels face the low-Z wall in these rooms. Verify the fitted
# plates against the server zones so a moved bin cannot leave its sign behind.
for name in ('library',):
    plates = [bounds(p) for p in details['rooms'][name] if p[0] == 'iron' and len(p) == 7 and p[5] == .424]
    bins = rooms[name]['puzzle']['bins']
    assert len(plates) == len(bins)
    for zone in bins:
        x, _, z = zone['max']
        left = zone['min'][0]
        plate, = [b for b in plates if math.isclose(b[0][0], left) and math.isclose(b[0][1], x)]
        assert .04 < plate[2][0]-z < .06, (name, zone, plate)
        assert math.isclose(sum(plate[1])/2, 1.46 if name == 'mail' else 1.75)
        if name == 'mail':
            assert plate[1][1] < rooms[name]['board'][1]-.525

# Drawers have 75 mm pulls on their centreline. The label sits on the
# left of each pull and the live text is 15 mm in front of the plate.
drawers = rooms['memory']['puzzle']['drawers']
plates = [bounds(p) for p in details['rooms']['memory'] if p[0] == 'iron' and len(p) == 7 and p[4] == .39]
assert len(plates) == len(drawers)
for x, y, z in drawers:
    plate, = [b for b in plates if math.isclose(sum(b[0])/2, x-.36) and math.isclose(sum(b[1])/2, y)]
    assert plate[0][1] < x-.12 and .01 < plate[2][0]-(z-.41) < .02

# Reserve the full height of both sets of working doors and the routes
# through the side openings. The raised floor patterns sit below 7 cm.
passages = [(x,z,1.24,.33) for x,z in [(-9,-14),(0,-14),(9,-14),(-9,-27.5),(9,-27.5),(0,-35.5)]]
passages += [(x,-10.75,.36,1.24) for x in (-13,-5,5,13)]
passages += [(x,-31.5,.36,1.34) for x in (-5,5)]
interiors = set(details['estate']) - {'conservatory'}
assert len(interiors) == 9
triangles = Counter()
for name, parts in details['rooms'].items():
    assert parts and sum(24 if len(p)==7 else 8 if len(p)==13 else 10*p[-1] for p in parts) < 65536
    for part in parts:
        assert part[0] in details['finishes'] or part[0] in ('iron','wood','gold','ice','jade','honey','red')
        assert len(part) in (7,10,13) and all(map(math.isfinite, part[1:]))
        if len(part) == 13:
            triangles[name] += 2 if part[7:10] == part[10:13] else 4
        else:
            triangles[name] += 12 if len(part) == 7 else 4*part[-1]
        box = bounds(part)
        if name in rooms:
            room = rooms[name]
            for spawn in room['spawns']:
                assert clear(spawn, box, (.3,.85,.3)), (name, spawn, part)
            x,y,z,yaw = room['board']
            if name == 'wardrobe':
                # The portrait takes the lower board. Its caption is on a separate header.
                assert clear((x, y+.92, z-.245), box, (1.1,.31,.10)), (name, part)
            # Reserve the live text plane and the first 20 cm in front of it.
            dx,dz = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))
            assert clear((x+.13*dx,y,z+.13*dz), box, (1-.9*abs(dx),.525,1-.9*abs(dz))), (name,part)
        else:
            if name in interiors:
                for x,z,w,d in passages:
                    assert clear((x,1.34,z), box, (w,1.27,d)), (name,part,x,z)
            for spawn in server['arrivals']:
                assert clear(spawn, box, (.3,.85,.3)), (name, spawn, part)
            if name in ('foyer','conservatory'):
                assert clear((0,1.45,-7.5), box, (1.2,1.45,.38)), part
assert sum(n for room,n in triangles.items() if room not in interiors) < 45000
assert sum(triangles[room] for room in interiors) < 80000
assert max(triangles.values()) < 14000
print(f"{sum(triangles.values()):,} additional triangles in 31 batches. Spawn, board and hall entrance clearance passed.")
print(f"{len(wing['colliders'])} quest colliders identical on client and server.")
# RouteFigures carries geometry only. The skin and the original atlas are
# supplied by RouteModels.cs. Check seams by position across all UV islands.
ground = ROOT/'Mod/Grounds'
figures = ground/'RouteFigures.glb'
model, binary = read_glb(figures)
assert {node['name'] for node in model['nodes']} == {'route_fox', 'route_villager'}
assert not model.get('images')
for node in model['nodes']:
    name = node['name']
    primitive, = model['meshes'][node['mesh']]['primitives']
    attr = primitive['attributes']
    vertices = accessor(model, binary, attr['POSITION'])
    uv = accessor(model, binary, attr['TEXCOORD_0'])
    assert len(vertices) == len(uv) == len(accessor(model, binary, attr['NORMAL']))
    left, right, top = (.5, .75, .75) if name == 'route_villager' else (.875, 1, .5)
    bottom = .625 if name == 'route_fox' else 1
    assert all(left <= u <= right and top <= v <= bottom for u,v in uv), name
    points = [vertices[k] for k, in accessor(model, binary, primitive['indices'])]
    assert len(points)%3 == 0 and 450 < len(points)//3 <= 1600
    edges = Counter()
    for a,b,c in zip(points[::3], points[1::3], points[2::3]):
        assert a != b and a != c and b != c
        edges.update(((a,b), (b,c), (c,a)))
    assert all(n == edges[b,a] == 1 for (a,b),n in edges.items()), name
    print(f"{name} has {len(points)//3} triangles, closed seams and UVs inside its atlas cell.")
skins = [ground/(name+'.glb') for name in ('Bellwood','Vixen')]
for path in skins:
    record = json.loads((ROOT/'Authoring/estate'/(path.stem+'.json')).read_text())
    assert hashlib.sha256(path.read_bytes()).hexdigest() == record['runtimeSHA256']
    doc, data = read_glb(path)
    prim, = doc['meshes'][0]['primitives']
    attr = prim['attributes']
    vertices = accessor(doc,data,attr['POSITION'])
    uv = accessor(doc,data,attr['TEXCOORD_0'])
    assert len(vertices) == len(uv) == len(accessor(doc,data,attr['NORMAL']))
    assert all(-.001 <= c <= 1.001 for pair in uv for c in pair)
    assert abs(min(v[1] for v in vertices)) < .001
    points = [vertices[k] for k, in accessor(doc,data,prim['indices'])]
    assert len(points) == record['triangles']*3 <= 48000
    edges = Counter()
    for a,b,c in zip(points[::3],points[1::3],points[2::3]):
        assert a != b and b != c and c != a
        edges.update(((a,b),(b,c),(c,a)))
    assert all(n == edges[b,a] == 1 for (a,b),n in edges.items()), path
    print(f"{path.stem} has {len(points)//3:,} triangles, paired edges, valid UVs and grounded paws.")
if '--built' in sys.argv:
    dll = (ROOT/'Mod/bin/Release/netstandard2.1/StarlightCabaret.dll').read_bytes()
    assert all(p.read_bytes() in dll for p in skins)
    assert OUTPUT.read_bytes() in dll
    assert figures.read_bytes() in dll and (ground/"RouteModels.glb").read_bytes() in dll
    for path in (ROOT/'Map').glob('*.glb'):
        packed = (ROOT/'Mod/obj/Release/netstandard2.1/packed'/(path.name+'.gz')).read_bytes()
        assert packed in dll and gzip.decompress(packed) == path.read_bytes(), path
    client = (ROOT/'Mod/NativeCabaretClient.cs').read_text()
    assert hashlib.sha256((ROOT/'Map/StarlightCabaret.glb').read_bytes()).hexdigest() in client
    assert server['glb_sha256'] in client
    print('Release DLL contains the current maps, both foxes and the matching room detail manifest.')
