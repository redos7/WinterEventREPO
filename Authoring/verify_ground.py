"""Audit the playable estate and quest floors from the shipped assets, without an Editor."""
from collections import Counter
import json
from math import degrees, hypot, atan2, isfinite
from pathlib import Path
from snow_world import accessor, estate, read_glb

ROOT = Path(__file__).resolve().parents[1]


def read(path):
    return json.loads((ROOT / path).read_text())


def floor_rect(box):
    x, y, z = box['center']
    w, h, d = box['size']
    assert not box['yaw'] and min(w, h, d) > 0
    return tuple(round(a, 6) for a in (x-w/2, z-d/2, x+w/2, z+d/2))


def uncovered(bounds, rects):
    """Partition at every edge. Unlike a grid, this also finds sub-step cracks."""
    x0, z0, x1, z1 = bounds
    xs = sorted({x0, x1} | {x for r in rects for x in r[::2] if x0 < x < x1})
    zs = sorted({z0, z1} | {z for r in rects for z in r[1::2] if z0 < z < z1})
    for a, b in zip(xs, xs[1:]):
        for c, d in zip(zs, zs[1:]):
            if not any(l <= a and b <= r and s <= c and d <= n for l,s,r,n in rects):
                yield a,c,b,d


def top(box):
    return round(box['center'][1] + box['size'][1]/2, 6)


def check_floors(world, extras, plain):
    doc, data = read_glb(ROOT / 'Map/StarlightCabaret.glb')
    scene = doc['scenes'][0]['extras']
    assert scene['accessibleBounds'] == world['bounds']
    x0,z0,x1,z1 = world['bounds']
    for boxes in (scene['colliders'] + extras['colliders'], world['colliders']):
        fields = [c for c in boxes if c['name'] in ('Outer snowfield','Inner snowfield')]
        assert all(top(c) == plain for c in fields)
        gaps = list(uncovered(world['bounds'], [floor_rect(c) for c in fields]))
        assert not gaps, ('missing snowfield support', gaps)
    # Verify the actual visible base spans the same rectangle.
    name = '19 | Winter horizon'
    base = [tri for material,tri in estate(lambda n:n == name)[name]
            if material == 'Ice blue' and all(round(p[1], 5) == plain for p in tri)]
    corners = {(x,z) for tri in base for x,_,z in tri}
    assert len(base) == 2 and len(corners) == 4
    xs,zs = zip(*corners)
    assert len(set(xs)) == len(set(zs)) == 2
    assert min(xs) <= x0 < x1 <= max(xs) and min(zs) <= z0 < z1 <= max(zs)
    diagonal = set(base[0]).intersection(base[1])
    assert len(diagonal)==2 and all(len({p[i] for p in diagonal})==2 for i in (0,2))
    print(f'{(x1-x0)*(z1-z0):,} m² estate base covered on client and server at {plain} m.')

    quest = world['quest']
    assert quest['colliders'] == read('Mod/Quest/wing.json')['colliders']
    slabs = [floor_rect(c) for c in quest['colliders'] if top(c)==0 and not c['yaw']]
    for room in quest['rooms']:
        if room['id'] == 'voyage':  # played on the moving train in the estate
            continue
        x,_,z = room['center']
        w,_,d = room['size']
        gaps = list(uncovered((x-w/2,z-d/2,x+w/2,z+d/2), slabs))
        expected = [(217,14.7,223,19.3)] if room['id']=='bridge' else []
        assert gaps == expected, (room['id'], gaps)
        for sx,_,sz in room['spawns']:
            assert any(a<=sx<=b and c<=sz<=d for a,c,b,d in slabs), (room['id'],sx,sz)
    print('Quest floors and spawns supported. The intentional 4.6 m bridge opening is clear.')

    # Reproduce StaticGltf and VenueModel on the unchanged map, including the
    # winding reversal and both copies of every corrected walkway seam.
    node = next(n for n in doc['nodes'] if n['name']=='Frostline road deck')
    primitives = doc['meshes'][node['mesh']]['primitives']
    positions, = {p['attributes']['POSITION'] for p in primitives}
    vertices = [[x,y,-z] for x,y,z in accessor(doc,data,positions)]
    for i, point in extras['deck']:
        vertices[i] = point
    faces = []
    for p in primitives:
        ids = [i for i, in accessor(doc,data,p['indices'])]
        faces.extend([a,c,b] for a,b,c in zip(ids[::3],ids[1::3],ids[2::3]))
    return dict(name=node['name'],vertices=vertices,triangles=faces)


def surface(mesh, plain, rail_samples):
    name, v, t = mesh['name'], mesh['vertices'], mesh['triangles']
    assert all(isfinite(n) for p in v for n in p)
    edges = Counter()
    max_slope = 0.
    for face in t:
        assert len(set(face))==3 and min(face)>=0 and max(face)<len(v)
        a,b,c = (tuple(v[i]) for i in face)
        x,y,z = (p-q for p,q in zip(b,a))
        u,w,s = (p-q for p,q in zip(c,a))
        rise = hypot(y*s-z*w,x*w-y*u)
        area = z*u-x*s
        assert hypot(rise,area)>1e-9, ('degenerate',name,a)
        if name != 'Grounds crawlway bank':  # tunnel ceiling faces down
            assert area>0, ('folded ground',name,a)
            max_slope = max(max_slope,degrees(atan2(rise,area)))
        assert any(abs(p[1]-plain)>.0001 for p in (a,b,c)), ('coplanar with plain',name,a)
        edges.update(((a,b),(b,c),(c,a)))
    assert max(edges.values())==1, ('overlapping or reversed faces',name)
    border = [(p,q) for p,q in edges if (q,p) not in edges]
    if name=='Frostline road deck':
        assert len(border)==2*rail_samples, 'unexpected gap in walkway or rail bed'
    elif name=='Grounds gallery deck':
        # Each side of the arcade has one strip, open ends and two long edges.
        assert len(border)==len(t)+4
    else:
        raised = [(p,q) for p,q in border if max(p[1],q[1])>plain]
        assert not raised, (name,'open edge above plain',raised[:4])
    if name=='Grounds drifts':
        assert max_slope<50, ('abrupt drift',max_slope)
    print(f'{name}: {len(t):,} faces, seams OK' + (f', max slope {max_slope:.1f}°' if max_slope else ''))


def check_clearances(world, meshes, layout):
    probes = [(x,z,layout['ground'], 'pond rim') for x,z in world['ice'][0]['outline']]
    for prop in layout['props']:
        if prop['model']!='Signpost':
            continue
        x,z = prop['at']
        box, = [b for b in world['colliders'] if b['name']=='Grounds Signpost' and b['center'][::2]==[x,z]]
        probes.append((x,z,box['center'][1]-box['size'][1]/2,'signpost'))
    for name in ('Grounds drifts','Grounds embankment','Glasswater creek and moraine','Places belfry knoll'):
        mesh = meshes[name]
        for face in mesh['triangles']:
            (a,h,b),(c,k,d),(e,l,f) = (mesh['vertices'][i] for i in face)
            det = (c-a)*(f-b)-(d-b)*(e-a)
            if not det:
                continue
            left,right = min(a,c,e),max(a,c,e)
            for x,z,limit,feature in probes:
                if not left <= x <= right:
                    continue
                u = ((x-a)*(f-b)-(z-b)*(e-a))/det
                w = ((z-b)*(c-a)-(x-a)*(d-b))/det
                if min(u,w,1-u-w)>=-1e-6:
                    assert h+(k-h)*u+(l-h)*w<=limit+.01, ('buried',feature,x,z,name)
    print('All signpost bases and pond rim samples clear of raised banks.')


if __name__=='__main__':
    world = read('Server/data/cabaret.json')
    layout = read('Mod/Grounds/layout.json')
    deck = check_floors(world,read('Mod/Venue/extras.json'),layout['ground'])
    meshes = {p['name']:p for p in world['meshes']}
    parts = read('Mod/Grounds/terrain.json')['parts'] + read('Mod/Grounds/crawlway.json')['parts']
    for part in [deck] + [p for p in parts if p['collide']]:
        name = part['name']
        assert all(meshes[name][k]==part[k] for k in ('vertices','triangles')), ('stale collision mesh',name)
        if part.get('snow') or part is deck:
            surface(part,layout['ground'],len(world['express_path']))
    check_clearances(world,meshes,layout)
