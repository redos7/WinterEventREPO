"""Audit the playable estate and quest floors from the shipped assets, without an Editor."""
from bisect import bisect_left, bisect_right
from collections import Counter
import json
from math import degrees, hypot, atan2, isfinite
from pathlib import Path
from snow_world import accessor, estate, placed_prop, read_glb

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
    # Accept a cut only where two connected faces span it at walking grade.
    cuts = extras['cuts']
    stairs = next(m for m in world['meshes'] if m['name']=='Places boiler stairs')
    assert stairs == next(m for m in read('Mod/Places/places.json')['meshes'] if m['name']==stairs['name'])
    def spans(cut, face, other):
        diagonal = set(face) & set(other)
        if len(diagonal)!=2: return False
        if any(len({stairs['vertices'][i][axis] for i in diagonal})!=2 for axis in (0,2)): return False
        verts=[stairs['vertices'][i] for i in set(face+other)]
        xs,ys,zs=zip(*verts)
        if max(ys)!=plain or min(ys)>plain-3: return False
        if set(zip(xs,zs))!={(a,b) for a in (min(xs),max(xs)) for b in (min(zs),max(zs))}:return False
        a,b,c,d=cut
        return min(xs)<=a<c<=max(xs) and min(zs)<=b<d<=max(zs) and (max(ys)-min(ys))<=.45*max(max(xs)-min(xs),max(zs)-min(zs))
    faces=stairs['triangles']
    for cut in cuts:
        assert any(spans(cut,f,g) for f,g in zip(faces[::2],faces[1::2])), ('unsupported stairwell',cut)
    drifts = next(m for m in world['meshes'] if m['name']=='Grounds drifts')
    for face in drifts['triangles']:
        xs,_,zs = zip(*(drifts['vertices'][i] for i in face))
        assert all(min(xs)>=c or max(xs)<=a or min(zs)>=d or max(zs)<=b for a,b,c,d in cuts), 'drift over stairwell'
    def continuous(rects,bounds):
        for a,b,c,d in cuts:
            assert all(x>=c or u<=a or z>=d or v<=b for x,z,u,v in rects), 'covered stairs'
        gaps=list(uncovered(bounds,rects+cuts))
        assert not gaps, ('missing snowfield support',gaps)
    for boxes in (scene['colliders'] + extras['colliders'], world['colliders']):
        fields = [c for c in boxes if c['name'] in ('Outer snowfield','Inner snowfield')]
        assert all(top(c) == plain for c in fields)
        continuous([floor_rect(c) for c in fields], world['bounds'])
    # Verify the actual visible base spans the same rectangle.
    name = '19 | Winter horizon'
    base = [tri for material,tri in estate(lambda n:n == name)[name]
            if material == 'Ice blue' and all(round(p[1], 5) == plain for p in tri)]
    corners = {(x,z) for tri in base for x,_,z in tri}
    assert len(base) == 2 and len(corners) == 4
    xs,zs = zip(*corners)
    assert len(set(xs)) == len(set(zs)) == 2
    assert min(xs) <= x0 < x1 <= max(xs) and min(zs) <= z0 < z1 <= max(zs)
    continuous(extras['surface'], (min(xs),min(zs),max(xs),max(zs)))
    diagonal = set(base[0]).intersection(base[1])
    assert len(diagonal)==2 and all(len({p[i] for p in diagonal})==2 for i in (0,2))
    print(f'{(x1-x0)*(z1-z0):,} m² base and {len(cuts)} stairways covered on client and server.')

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


def surface(mesh, plain, rail_samples, deck):
    name, v, t = mesh['name'], mesh['vertices'], mesh['triangles']
    def on_apron(p):
        return name=='Grounds drifts' and 13.5<=p[0]<=33.5 and -53<=p[2]<=-14 and p[1]>=-.012
    if name=='Grounds drifts':
        station = [p for p in v if on_apron(p) and p[1]>0]
        assert len(v)<65535 and len(v)==len(mesh['normals'])
        assert station and max(y for x,y,z in station)<.35, 'missing or excessive apron snow'
        # (South of the yard the snow lies over the old halt's paving, up to the trodden strip: trackside.py.)
        assert not any((27.5 if z<-34.8 else 26.6)<x<30.75 or (x<26.6 and abs(z+20.34)<.55)
            or (25.72<x<28 and abs(z+17.1)<2.52)
            or (14.875<x<19.525 and -33.23<z<-29.97)
            or (18.68<x<22.22 and -26.78<z<-23.22) for x,y,z in station), 'covered apron or track'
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
    if name=='Grounds drifts':
        from snow_margins import verify_margins
        buried = verify_margins(mesh, deck, border)
        border = [edge for edge in border if edge not in buried]
    if name=='Frostline road deck':
        assert len(border)==2*rail_samples, 'unexpected gap in walkway or rail bed'
    elif name=='Grounds gallery deck':
        # Each side of the arcade has one strip, open ends and two long edges.
        assert len(border)==len(t)+4
    else:
        # Both the station and court layers run into their own slabs.
        def on_slab(p):
            return on_apron(p) or (name=='Grounds drifts' and -13.5<=p[0]<=13.5 and -27.5<=p[2]<=-14)
        raised = [(p,q) for p,q in border if max(p[1],q[1])>(0 if on_slab(p) and on_slab(q) else plain)]
        assert not raised, (name,'open edge above plain',raised[:4])
    if name=='Grounds drifts':
        assert max_slope<50, ('abrupt drift',max_slope)
    print(f'{name}: {len(t):,} faces, seams OK' + (f', max slope {max_slope:.1f}°' if max_slope else ''))


def check_glasswater(meshes):
    # Reconstruct the original GLB surfaces with the same handedness as
    # Unity. Every triangle must occur once, on its correct contact surface.
    node = 'Glasswater creek and moraine'
    soft = {'Frost tips', 'Fresh snow', 'Deep glacial ice', 'Vein of ice'}
    expected = Counter((paint in soft,a,c,b) for paint,(a,b,c) in estate(lambda n:n==node)[node])
    exported = Counter()
    for name in (node,'Glasswater rock and fittings'):
        part = meshes[name]
        assert part['snow'] == (name==node)
        for face in part['triangles']:
            exported[(part['snow'],*(tuple(part['vertices'][i]) for i in face))] += 1
    assert exported==expected, 'missing, duplicated, inverted or misclassified Glasswater faces'
    print(f'Glasswater matches {sum(expected.values()):,} painted faces, with hard rock separate from snow and frost.')


def check_clearances(world, meshes, layout):
    plain = layout['ground']
    probes = [(x,z,plain, 'pond rim') for x,z in world['ice'][0]['outline']]
    lamps = {tuple(b['center'][::2]) for b in world['colliders'] if b['name']=='Grounds lamp post'}
    assert lamps == set(map(tuple,layout['lamps'])), 'stale lamp colliders'
    for x,z in lamps:
        probes.extend((x+i*.05,z+j*.05,plain,'lamp') for i in range(-3,4) for j in range(-3,4))
    pond = layout['pond']
    for prop in layout['props']:
        if prop['model']=='Sled' and hypot(*(a-b for a,b in zip(prop['at'],pond['at']))) < pond['rx']+3:
            # Place beds the runners 2 cm into the plain.
            probes.extend({(x,z,y+.02,'rink sled') for tri in placed_prop(prop,layout) for x,y,z in tri})
        if prop['model']!='Signpost':
            continue
        x,z = prop['at']
        box, = [b for b in world['colliders'] if b['name']=='Grounds Signpost' and b['center'][::2]==[x,z]]
        probes.append((x,z,box['center'][1]-box['size'][1]/2,'signpost'))
    trunks = [b['center'][::2] for b in world['colliders'] if b['name'] in ('Garden spruce','Grounds spruce','Tree trunk')]
    closest = min(hypot(x-a,z-b) for i,(x,z) in enumerate(trunks) for a,b in trunks[:i])
    assert closest >= .38, ('overlapping trunks',closest)
    for name in ('Grounds drifts','Grounds embankment','Grounds gallery deck','Glasswater creek and moraine','Glasswater rock and fittings','Places belfry knoll'):
        tests = probes
        if name in ('Grounds embankment','Grounds gallery deck'):
            # The tree placement tool allows 5 cm of railway bank at a trunk.
            tests = probes + [(x,z,plain+.04,'trunk') for x,z in trunks]
        tests = sorted(tests)
        xs = [p[0] for p in tests]
        mesh = meshes[name]
        for face in mesh['triangles']:
            (a,h,b),(c,k,d),(e,l,f) = (mesh['vertices'][i] for i in face)
            det = (c-a)*(f-b)-(d-b)*(e-a)
            if not det:
                continue
            left,right = min(a,c,e),max(a,c,e)
            for x,z,limit,feature in tests[bisect_left(xs,left):bisect_right(xs,right)]:
                if not min(b,d,f) <= z <= max(b,d,f):
                    continue
                u = ((x-a)*(f-b)-(z-b)*(e-a))/det
                w = ((z-b)*(c-a)-(x-a)*(d-b))/det
                if min(u,w,1-u-w)>=-1e-6:
                    assert h+(k-h)*u+(l-h)*w<=limit+.01, ('buried',feature,x,z,name)
    print(f'Signposts, {len(lamps)} lamp bases, rink sled and pond outline clear. '
          f'{len(trunks)} trunks clear of the railway bank, nearest pair {closest:.3f} m apart.')


def check_boiler(world):
    # A walking capsule can bridge a gap under a sliding panel. Check every
    # floor seam across its full width, including the recess below the door.
    places = read('Mod/Places/places.json')
    boiler, = [site for site in places['places'] if site['id']=='boiler']
    lock = boiler['route']['lock']
    assert lock == world['boiler'] and lock['travel'] >= lock['size'][2]
    _,_,z = lock['wall']
    half = lock['size'][2]/2
    rects = [floor_rect(box) for box in world['colliders']
             if box['name'].startswith('Places boiler ') and top(box)==-3.65]
    gaps = list(uncovered((-5.8,round(z-half,5),6.8,round(z+half,5)),rects))
    assert not gaps, ('gap in the secret passage',gaps)
    stars = lock['stars']
    roof, = [site for site in places['places'] if site['id']=='rooftops']
    assert stars['lens'] == roof['route']['eyepiece']
    assert len(boiler['route']['planets']) == len(stars['start']) == len(stars['target']) == 3
    assert all(0 <= i < 8 for i in stars['start']+stars['target'])
    assert stars['start'] != stars['target']
    assert stars['travel'] >= stars['size'][1]
    x,_,z = stars['wall']
    half = stars['size'][0]/2
    gaps = list(uncovered((round(x-half,5),z-1,round(x+half,5),z+2.4),rects))
    assert not gaps, ('gap in the star door threshold',gaps)
    line = stars['line']
    x,_,z = line['wall']
    half = line['size'][2]/2
    assert line['travel'] >= line['size'][1]
    gaps = list(uncovered((-3.1,round(z-half,5),x+1.32,round(z+half,5)),rects))
    assert not gaps, ('gap through the moon shutter or ticket hall',gaps)
    for key in ['lever','bell']:
        a,h,b = line[key]
        assert not list(uncovered((a-.29,b-1.02,a+.29,b-.5),rects)), ('unreachable console',key)
    # Geometry must allow the fixed twelve-second timetable to decelerate
    # to the stop and leave enough space for the outside wheel flange.
    from math import pi
    paths = boiler['route']['miniature']
    r,curve,lead = (paths[k] for k in ('radius','curve','lead'))
    distance = lead + curve*pi/2 + r - curve
    assert 0 < curve < r and 2.4 < distance/(r*pi/6) < 4.8
    assert abs(lead+curve+boiler['route']['railCentre'][2]-paths['platform'][2]+.491) < .001
    ride = line['ride']
    assert paths['clockAt'] == ride['clock']
    assert len(paths['tickets']) == 2 and all(paths['night'][k] for k in
        ('engine','coach','route','hour','rod','blind','seal'))
    x,y,z = ride['platform']
    assert not list(uncovered((x-1.1,z-1.1,x+1.1,z+.35),rects)), 'boarding platform floor'
    assert abs(y+2.8)<.001 and ride['spacing']>.4
    assert ride['dock'][0]==x and ride['dock'][2]-z>2.
    assert 0 < ride['approach'] < ride['duration'] and ride['boarding']>0
    stop = ride['village']
    assert len(stop['birds']) == len(paths['village']['birds']) == 3
    assert all(paths['village'][part] for part in ('bell','shade','dance','town'))
    assert not list(uncovered((-9.95,-9.24,7.36,4.08),rects)), 'gaps in village floor'
    gx,gy,gz = stop['platform']
    assert gx == x and gy == y and 2.4<ride['dock'][2]+2*ride['radius']-gz<2.9
    for a,h,b in stop['birds']:
        assert not list(uncovered((a-.42,b+.5,a+.42,b+4),rects)), 'gap between square and workbench'
    print('Valve anchors, sky chart, rails, thresholds, both platforms, village floor and three songbird houses verified.')


if __name__=='__main__':
    world = read('Server/data/cabaret.json')
    layout = read('Mod/Grounds/layout.json')
    deck = check_floors(world,read('Mod/Venue/extras.json'),layout['ground'])
    meshes = {p['name']:p for p in world['meshes']}
    assert meshes['Grounds drifts']['snow'], 'missing packable field and apron snow'
    parts = read('Mod/Grounds/terrain.json')['parts'] + read('Mod/Grounds/crawlway.json')['parts']
    for part in [deck] + [p for p in parts if p['collide']]:
        name = part['name']
        assert all(meshes[name][k]==part[k] for k in ('vertices','triangles')), ('stale collision mesh',name)
        if part.get('snow') or part is deck:
            surface(part,layout['ground'],len(world['express_path']),deck)
    check_glasswater(meshes)
    check_clearances(world,meshes,layout)
    check_boiler(world)
