"""Run by dig.py --dig ways: two more ways out, seen from inside, into Map/PrisonWays.glb. Names, pivots, sizes: parts.md in the notes of this work.
The shelf that swings: Way.shelf (hinge), Way.point (the gold point of its crown, the latch), Way.latch, Way.board0-2, Way.nail;
behind it Way.mouth (the wall of rock with a cleft in it), Way.passage, Way.cellar, Way.hatch.L/.R, a light by itself: Way.flame.
The shelf is dig_cart.py's own, so nothing on it moves; its back is lit apart (Way.back) and joined to it afterwards."""
import ast
from mathutils.bvhtree import BVHTree
def borrow(file, *names):
    """Single functions out of a script that would build its own parts if it were run."""
    for n in ast.parse((ROOT / 'Authoring/prison' / file).read_text()).body:
        if isinstance(n, ast.FunctionDef) and n.name in names: exec(compile(ast.Module([n], []), file, 'exec'), globals())
borrow('escape.py', 'boulder', 'ground', 'facing', 'chalk', 'nail', 'earthen', 'inwards', 'old_stone')
HINGE_ = (-7.95, 0, 5.68); POINT = (-7.879, 2.32, 4.75); HOOK = (-7.925, 2.27, 4.75); C0, C1, CH = 3.95, 4.55, 1.80; CM = (C0 + C1) / 2; REC = -8.20       # the cleft; the front of its timber
BOARDS = ((.30, .035), (.72, -.05), (1.14, .025)); BX = REC + .016; CELLAR = dict(x0=-13.6, x1=-10.6, z0=2.9, z1=5.6, spring=1.22, top=1.95); HATCH_ = dict(x0=-13.55, x1=-12.45, z0=3.65, z1=4.85, y=2.32); B0, B1 = 4.65, 5.25; BM = (B0 + B1) / 2      # the cleft's far end, broken into the cellar

M['nailhead'] = iron('NailHead', (.20, .20, .21), (.24, .10, .04), .05); M['chalkline'] = Mat('ChalkLine').done((.56, .55, .50), .95); M['old'] = old_stone('OldStone', (.080, .078, .080), (.150, .140, .134), (.245, .225, .200)); M['hollow'] = flat('Hollow', (.006, .005, .005), 1.)
def bricks(name, a, b, joint):
    """Hand-made bricks, wide joints; lies by the layer 'Brick' in metres."""
    m = Mat(name); u = m.nt.nodes.new('ShaderNodeUVMap'); u.uv_map = 'Brick'; w = m.node('ShaderNodeVectorMath'); w.operation = 'MULTIPLY_ADD'; m.nt.links.new(m.node('ShaderNodeTexNoise', Vector=u.outputs[0], Scale=3.1, Detail=3.).outputs['Color'], w.inputs[0]); w.inputs[1].default_value = (.022, .022, 0); m.nt.links.new(u.outputs[0], w.inputs[2])
    t = m.node('ShaderNodeTexBrick', Vector=w.outputs[0], Color1=(*a, 1), Color2=(*b, 1), Mortar=(*joint, 1), Scale=1., Mortar_Size=.011, Mortar_Smooth=.35, Bias=-.1, Brick_Width=.31, Row_Height=.118); f = m.noise(14, 8, .7); n = m.noise(1.5, 6, .65)
    c = m.mix(t.outputs['Color'], m.ramp(f, [(.34, (.55,) * 3), (.68, (1.35,) * 3)]), .85, 'MULTIPLY'); c = m.mix(c, m.ramp(n, [(.36, (.50, .50, .53)), (.62, (1.15, 1.1, 1.05))]), .85, 'MULTIPLY')
    h = m.node('ShaderNodeMath', Value=t.outputs['Fac']); h.operation = 'MULTIPLY_ADD'; m.nt.links.new(t.outputs['Fac'], h.inputs[0]); h.inputs[1].default_value = -1.; m.nt.links.new(m.mix((0., 0., 0.), f, .35), h.inputs[2]); return m.done(c, .92, 0, h.outputs[0], .85, .03)
M['brick'] = bricks('Bricks', (.21, .095, .058), (.30, .150, .092), (.105, .092, .080))
def laid(name, rows, uvs, mat, face):
    """An open sheet with its own metres for the bricks."""
    bm = bmesh.new(); lay = bm.loops.layers.uv.new('Brick'); vs = [[bm.verts.new(P(p)) for p in r] for r in rows]
    for i in range(len(rows) - 1):
        for j in range(len(rows[0]) - 1):
            if rows[i][j] is None or uvs[i][j] is None: continue
            k = ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)); f = bm.faces.new([vs[a][b] for a, b in k])
            for l, (a, b) in zip(f.loops, k): l[lay].uv = uvs[a][b]
    if sum((f.normal * f.calc_area() for f in bm.faces if not f.normal_update()), Vector()).dot(P(face)) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob); me.materials.append(M[mat]); me.shade_smooth(); me.set_sharp_from_angle(angle=.7); return ob


# ---- the shelf
def back():
    """What one sees of it from behind: rough planks, two battens, his sign. Built where the shelf stands, 1 cm behind its own boards."""
    q = random.Random(41); a, b = 3.80, 5.70; f = -7.966; y = .42
    while y < 2.28: block('Back', (f - .010, y, a + .02), (f, y + .138, b - .02), 'pale' if q.random() < .35 else 'timber', turn=Matrix.Rotation(q.uniform(-.006, .006), 3, 'Y'), rough=.003); y += .152
    for z in (a + .30, b - .34): block('Batten', (f - .036, .46, z - .045), (f - .010, 2.24, z + .045), 'timber', turn=Matrix.Rotation(q.uniform(-.02, .02), 3, 'X'), rough=.004); [nail((f - .038, y_, z + q.uniform(-.015, .015)), (-1, 0, 0), .010) for y_ in (.55, .86, 1.18, 1.62, 1.92, 2.15)]
    for zz in (a + .035, b - .035): block('BackPost', (f - .004, 0, zz - .036), (f + .010, 2.34, zz + .036), 'timber', rough=.003)
    at = lambda u, v: (f - .012, 1.22 + v, CM + .02 + u); side = (-1, 0, 0)                      # his crown, on the side nobody was meant to see
    chalk([at(*v) for v in ((-.15, 0), (-.165, .15), (-.085, .075), (-.04, .18), (.005, .075), (.06, .17), (.085, .0), (-.15, 0))], side, .0075)
def golden():
    """The middle point of the crown and its ball leave the shelf and become the latch."""
    p = PARTS['Way.shelf']; gold = [o for o in p['obs'] if o.data.materials[0] is M['gold']]; assert len(gold) == 2, len(gold); p['obs'] = [o for o in p['obs'] if o not in gold]
    for o in gold: o['part'] = 'Way.point'
    part('Way.point', 'WayShelf', lambda: (rod('Pin', (POINT[0], 2.23, POINT[2]), (POINT[0], 2.335, POINT[2]), .012, 'brass', 10), rod('Collar', (POINT[0], 2.312, POINT[2]), (POINT[0], 2.326, POINT[2]), .026, 'brass', 14)), POINT); PARTS['Way.point']['obs'] += gold
def hook():
    x, y, z = HOOK; rod('Pin', (x, y, z - .035), (x, y, z + .035), .009, 'steel', 8); board('Hook', (x, y, z), (x - .15, y + .012, z), .030, .012, 'rust', (0, 0, 1)); board('Hook', (x - .147, y + .016, z), (x - .150, y - .055, z), .030, .012, 'rust', (0, 0, 1)); block('Hook', (x - .020, y - .02, z - .022), (x + .014, y + .02, z + .022), 'iron', .004)
def plank(k):
    y, a = BOARDS[k]; h = (.215, .235, .20)[k]; t = Matrix.Rotation(a, 3, 'X'); block('Plank', (BX - .014, y - h / 2, CM - .40), (BX + .014, y + h / 2, CM + .40), ('timber', 'pale', 'timber')[k], turn=t, rough=.006)
    for s in (-1, 1): rod('NailHole', (BX + .0135, y - s * a * .32, CM + s * .32), (BX + .0158, y - s * a * .32, CM + s * .32), .010, 'hollow', 7, .008)
def bent_nail():
    """Its point at the pivot, its head towards the room; square and forged, tired of holding."""
    path = [(0, 0, 0), (.030, .000, .000), (.056, .0015, .0010), (.074, .0045, .0025), (.086, .0095, .0045)]; w = (.0012, .0038, .0050, .0054, .0056); rows = [[(x, y + sy_ * k, z + sz_ * k) for sy_, sz_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for (x, y, z), k in zip(path, w)]; skin('Shank', rows, 'nailrust', True, True)
    c = Vector(path[-1]); d = (c - Vector(path[-2])).normalized(); rod('Head', tuple(c - d * .001), tuple(c + d * .0055), .0150, 'nailrust', 7, .0115)
M['nailrust'] = iron('NailRust', (.27, .26, .26), (.34, .15, .06), .03)


# ---- the wall behind it, with the cleft
def outline(n=26):
    """The cleft as one sees it from the room, from its left foot round to the right one: (z, y)."""
    pts = [(C0 - .015, -.10), (C0 - .03, .34), (C0 + .000, .74), (C0 - .035, 1.16), (C0 + .000, 1.56), (C0 + .06, 1.80), (C0 + .19, 1.93), (CM + .03, 1.98), (C1 - .14, 1.91), (C1 - .03, 1.74), (C1 + .035, 1.40), (C1 + .0, .98), (C1 + .03, .52), (C1 + .01, -.10)]
    return pts
def mouth():
    """The triangles the game drops from Rock, put back with a hole in them: so its edge is exactly the old one."""
    global ROCKFACE
    left = bpy.data.objects['Left']; poly = outline(); bm = bmesh.new(); bm.from_mesh(left.data); ROCKFACE = BVHTree.FromBMesh(bm); keep = []
    for f in bm.faces:
        v = [x.co for x in f.verts]; lo, hi = [Vector([fn(p[i] for p in v) for i in range(3)]) for fn in (min, max)]
        if hi.y > C0 and lo.y < C1 and lo.z < CH and hi.z > .06 and lo.x < -7.9: keep.append(f)
    print('CUT', len(keep), 'triangles of Rock'); mine = bm.copy(); mine.faces.ensure_lookup_table(); idx = {f.index for f in keep}; bmesh.ops.delete(mine, geom=[f for f in mine.faces if f.index not in idx], context='FACES'); bmesh.ops.delete(bm, geom=keep, context='FACES'); bm.to_mesh(left.data); bm.free()
    for (a, b), (c, d) in zip(poly, poly[1:] + poly[:1]): bmesh.ops.bisect_plane(mine, geom=mine.verts[:] + mine.edges[:] + mine.faces[:], plane_co=(0, a, b), plane_no=Vector((0, d - b, -(c - a))).normalized(), dist=1e-5)
    bmesh.ops.delete(mine, geom=[f for f in mine.faces if within((f.calc_center_median().y, f.calc_center_median().z), poly)], context='FACES'); me = bpy.data.meshes.new('Patch'); mine.to_mesh(me); mine.free(); ob = bpy.data.objects.new('Patch', me); scene.collection.objects.link(ob); me.materials.append(M['rock']); me.shade_smooth(); me.set_sharp_from_angle(angle=.30)
    q = random.Random(61); f = REC                                                                   # props and a lintel that somebody put there long ago; the boards are nailed to them
    for z, s in ((C0 - .075, 1), (C1 + .075, -1)): block('Prop', (f - .16, -.03, z - .055), (f, 1.88, z + .055), 'timber', turn=Matrix.Rotation(.022 * s, 3, 'X'), rough=.008)
    block('Lintel', (f - .14, 1.86, C0 - .22), (f + .012, 2.00, C1 + .20), 'timber', turn=Matrix.Rotation(-.03, 3, 'X'), rough=.010)
    for z in (C0 - .075, C1 + .075): nail((f + .015, 1.93, z), (1, 0, 0), .012)
    ground('Recess', -8.62, -7.97, 3.42, 5.85, 'dirt', 5, 16, .016, .012)                                  # the room's floor ends before the rock does: here one sees it
    for k in range(9): chunk('Fallen', (q.uniform(-8.30, -8.04), .012, q.choice((q.uniform(3.62, 3.90), q.uniform(4.62, 5.2)))), q.uniform(.02, .055), 'rock', q.random(), .7, 9)
LEFT_, RIGHT_ = [(-8.40, C0), (-9.60, C0), (-9.60, B0), (-10.62, B0)], [(-8.40, C1), (-9.00, C1), (-9.00, B1), (-10.62, B1)]      # the clear way's two sides, as G's solids have them
def on_line(line, s_):
    for a, b in zip(line, line[1:]):
        l = math.dist(a, b)
        if s_ <= l + 1e-6: return Vector((a[0] + (b[0] - a[0]) * s_ / l, a[1] + (b[1] - a[1]) * s_ / l))
        s_ -= l
    return Vector(line[-1])
def passage():
    """A crooked cleft with one bend to the right: the rock leans about outside the clear way, never into it."""
    poly = outline(); fine_ = []
    for a, b in zip(poly, poly[1:]): n = max(1, round(math.dist(a, b) / .19)); fine_ += [(a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(n)]
    fine_.append(poly[-1]); rows = []; long_ = sum(math.dist(a, b) for a, b in zip(LEFT_, LEFT_[1:])); m_ = 18
    for i in range(m_ + 1):
        t = i / m_; l, r = on_line(LEFT_, long_ * t), on_line(RIGHT_, long_ * t); u = (r - l).normalized(); row = []
        for z, y in fine_:
            if i == 0:                                                                       # begins just behind the rock's face and a little wider than the hole in it, so that no light comes between
                o = Vector((z - CM, y - .95)).normalized() * .035; hit_ = ROCKFACE.ray_cast(P((-7.0, max(.02, y + o.y), z + o.x)), Vector((-1, 0, 0)))[0]; row.append(((hit_.x if hit_ else -8.42) - .012, y + o.y, z + o.x)); continue
            f = (z - C0) / (C1 - C0); c = l.lerp(r, f); out = -1 if f < .5 else 1; high = max(0, (y - 1.62) / .3); p = Vector((c.x, c.y, y)); d = (.02 + .13 * (noise.noise(p * 1.7) * .5 + .5) + .05 * abs(noise.noise(p * 5.3))) if i else 0; c = c + u * out * d * (1 - .7 * min(1, high)); row.append((c.x, y + d * min(1, high) * .8, c.y))
        rows.append(row)
    inwards(earthen(rows, 'Cleft', 'rock'), (-9.3, .9, 4.6)); q = random.Random(18); bm = bmesh.new(); left, right = [[on_line(L_, long_ * i / 16) for i in range(17)] for L_ in (LEFT_, RIGHT_)]; g = []
    for l, r in zip([Vector((-8.0, C0))] + left, [Vector((-8.0, C1))] + right): g.append([bm.verts.new(P((c.x, .010 - .024 * (noise.noise(Vector((c.x * 2.2, c.y * 2.2, 1))) * .5 + .5), c.y))) for c in [l.lerp(r, -.32 + 1.64 * k / 7) for k in range(8)]])
    for a, b in zip(g, g[1:]):
        for k in range(7): bm.faces.new((a[k], b[k], b[k + 1], a[k + 1]))
    facing(finish(bm, 'Way', 'dirt', True, 2), (0, 1, 0))
    for k in range(30): t = q.random(); l, r = on_line(LEFT_, long_ * t), on_line(RIGHT_, long_ * t); c = l.lerp(r, q.choice((q.uniform(-.06, .06), q.uniform(.94, 1.06)))); chunk('Pebble', (c.x, .010, c.y), q.uniform(.014, .055), 'rock', q.random(), .75, 9)
    x = -8.86; block('Wedged', (x - .055, 1.84, C0 - .20), (x + .055, 1.94, C1 + .20), 'timber', turn=Matrix.Rotation(.05, 3, 'X'), rough=.008); block('Stay', (x - .045, 0, C0 - .115), (x + .045, 1.86, C0 - .025), 'timber', turn=Matrix.Rotation(.02, 3, 'X'), rough=.008)
    for z in (B0 - .07, B1 + .07): block('Stay', (-10.16, 0, z - .045), (-10.07, 1.84, z + .045), 'timber', rough=.008)
    block('Wedged', (-10.18, 1.82, B0 - .20), (-10.05, 1.93, B1 + .20), 'pale', rough=.008)


# ---- the forgotten cellar and its hatch
def vault(t):
    """Half round over the side walls: t -1..1 -> (z, y)."""
    c = CELLAR; zm, w = (c['z0'] + c['z1']) / 2, (c['z1'] - c['z0']) / 2; a = t * math.pi / 2; return zm + math.sin(a) * w, c['spring'] + math.cos(a) * (c['top'] - c['spring'])
def cellar():
    c, h = CELLAR, HATCH_; q = random.Random(27); xs = sorted({round(c['x0'] + (c['x1'] - c['x0']) * i / 12, 3) for i in range(13)} | {h['x0'], h['x1']}); xs = [x for x in xs if min([abs(x - e) for e in (h['x0'], h['x1'])]) > .08 or x in (h['x0'], h['x1'])]
    zm = (c['z0'] + c['z1']) / 2; inv = lambda z: math.asin((z - zm) / ((c['z1'] - c['z0']) / 2)) / (math.pi / 2); ts = sorted({-1 + i / 8 for i in range(17)} | {inv(h['z0']), inv(h['z1'])}); ts = [t for t in ts if min(abs(t - inv(e)) for e in (h['z0'], h['z1'])) > .05 or t in (inv(h['z0']), inv(h['z1']))]
    arc_ = [0.]
    for a, b in zip(ts, ts[1:]): arc_.append(arc_[-1] + math.dist(vault(a), vault(b)))
    rows, uvs = [], []
    reach = lambda x: x + (.05 if x == xs[-1] else -.05 if x == xs[0] else 0)
    for x in xs: rows.append([(reach(x), vault(t)[1] + .014 * noise.noise(Vector((x * 2, t * 5, 0))), vault(t)[0]) for t in ts]); uvs.append([(x, a) for a in arc_])
    ob = laid('Vault', rows, uvs, 'brick', (0, -1, 0)); bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if h['x0'] < f.calc_center_median().x < h['x1'] and h['z0'] < f.calc_center_median().y < h['z1']], context='FACES'); bm.to_mesh(ob.data); bm.free()
    ys = [-.04, .3, .62, .94, c['spring']]
    for z, way in ((c['z0'], (0, 0, 1)), (c['z1'], (0, 0, -1))): laid('Wall', [[(reach(x), y, z + (.010 * noise.noise(Vector((x * 2, y * 2, z))) if 0 < i < 4 else 0)) for i, y in enumerate(ys)] for x in xs], [[(x, y) for y in ys] for x in xs], 'brick', way)
    def gable(x, way, hole):
        """An end wall under the vault; the near one has the cleft broken through it."""
        lines = [t for t in ts]; col = []; uv_ = []
        for t in lines: z, y1 = vault(t); col.append([(x + (.012 * noise.noise(Vector((z * 2, k, x))) if 0 < k < 6 else 0), -.04 + (y1 + .04) * k / 6, z) for k in range(7)]); uv_.append([(z, p[1]) for p in col[-1]])
        ob = laid('Gable', col, uv_, 'brick', way)
        if hole:
            bm = bmesh.new(); bm.from_mesh(ob.data); poly = [(B0 - .10, -.2), (B0 - .13, .8), (B0 - .06, 1.40), (B0 + .06, 1.66), (BM + .04, 1.69), (B1 - .06, 1.56), (B1 + .03, 1.33), (B1 + .10, .8), (B1 + .07, -.2)]
            for (a, b), (e, d) in zip(poly, poly[1:] + poly[:1]): bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, a, b), plane_no=Vector((0, d - b, -(e - a))).normalized(), dist=1e-5)
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if within((f.calc_center_median().y, f.calc_center_median().z), poly)], context='FACES'); bm.to_mesh(ob.data); bm.free()
            for (a, b), (e, d) in zip(poly[1:], poly[2:]):                                             # broken bricks round the breach
                n = max(1, round(math.dist((a, b), (e, d)) / .17))
                for k in range(n): t = (k + .5) / n; boulder('Broken', (x - .02, b + (d - b) * t - .055, a + (e - a) * t - .085), (x + .16, b + (d - b) * t + .055, a + (e - a) * t + .085), 'brickstone', q.uniform(1, 9), 1, .015, .012)
    gable(c['x1'], (-1, 0, 0), True); gable(c['x0'], (1, 0, 0), False); ground('CellarFloor', c['x1'] + .05, c['x0'] - .05, c['z0'] - .05, c['z1'] + .05, 'dirt', 20, 18, .022, .008)
    # the shaft up to the hatch, and the steps under it
    for z, way in ((h['z0'], (0, 0, 1)), (h['z1'], (0, 0, -1))): y0 = vault(inv(z))[1] - .02; laid('Shaft', [[(x, y, z) for y in (y0, (y0 + h['y']) / 2, h['y'] + .02)] for x in (h['x0'], h['x1'])], [[(x, y) for y in (y0, (y0 + h['y']) / 2, h['y'] + .02)] for x in (h['x0'], h['x1'])], 'brick', way)
    for x, way in ((h['x0'], (1, 0, 0)), (h['x1'], (-1, 0, 0))): zz = [h['z0'] + (h['z1'] - h['z0']) * k / 6 for k in range(7)]; laid('Shaft', [[(x, vault(inv(z))[1] - .02, z), (x, h['y'] + .02, z)] for z in zz], [[(z, vault(inv(z))[1]), (z, h['y'])] for z in zz], 'brick', way)
    for i in range(4):                                                                             # steep, more ladder than stairs, and not further in than x -12.9
        x, y = -12.92 - i * .165, .225 * (i + 1); block('Tread', (x - .19, y - .042, 3.74), (x, y, 4.76), 'pale' if i in (1, 3) else 'timber', rough=.005); block('Riser', (x - .185, y - .225, 3.80), (x - .160, y - .040, 4.70), 'timber', rough=.004)
    for z in (3.72, 4.78): board('String', (-12.90, .05, z), (-13.54, .96, z), .20, .045, 'timber', (0, 0, 1) if False else (.8, 1, 0))
    for z in (h['z0'] + .03, h['z1'] - .03): block('Curb', (h['x0'], h['y'] - .10, z - .04), (h['x1'], h['y'] - .004, z + .04), 'timber', rough=.006)
    goods(q); lo, hi = P((-13.95, -.12, 2.45)), P((-8.46, 2.62, 6.05)); bm = bmesh.new(); v = [bm.verts.new((x, y, z)) for x in (lo.x, hi.x) for y in (lo.y, hi.y) for z in (lo.z, hi.z)]     # night behind every joint: a dark box round it all that looks inwards
    for f in ((0, 1, 3, 2), (1, 5, 7, 3), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4)): bm.faces.new([v[i] for i in f])
    ob = finish(bm, 'Night_', 'hollow'); inwards(ob, (-11.2, 1.2, 4.3)); ob['fine'] = .02
M['brickstone'] = old_stone('BrickStone', (.115, .055, .036), (.215, .105, .066), (.30, .165, .11))
def goods(q):
    """What was put away here and forgotten: jars, a barrel, turnips, a box of old baubles, skis."""
    c = CELLAR; z = c['z1'] - .15
    for y in (.62, 1.06):
        block('Rack', (-12.05, y - .030, z - .13), (-10.95, y, z + .14), 'timber' if y < 1 else 'pale', rough=.004)
        for x in (-11.95, -11.05): block('Bracket', (x - .02, y - .20, z + .08), (x + .02, y - .03, z + .14), 'timber', rough=.003); board('Bracket', (x, y - .19, z + .10), (x, y - .035, z - .09), .035, .025, 'timber', (1, 0, 0))
    for y, xs_ in ((.62, (-11.90, -11.72, -11.51, -11.33, -11.12)), (1.06, (-11.86, -11.63, -11.24, -11.07))):
        for i, x in enumerate(xs_):
            if y > 1 and i == 1: continue
            jar(x, y, z - .01 + q.uniform(-.02, .02), q.uniform(.92, 1.12), ('jam_red', 'jam_green', 'jam_gold', 'jam_red', 'jam_gold')[(i + (y > 1) * 2) % 5])
    bx_, bz_ = -11.05, c['z0'] + .42
    for y0, y1, r0, r1 in ((0, .24, .22, .265), (.24, .46, .265, .265), (.46, .70, .265, .22)): rod('Cask', (bx_, y0, bz_), (bx_, y1, bz_), r0, 'timber', 16, r1)
    for y, r in ((.08, .240), (.24, .268), (.46, .268), (.62, .240)): ring('Cask', (bx_, y, bz_), r, .011, 'rust')
    rod('Lid', (bx_, .69, bz_), (bx_, .706, bz_), .205, 'pale', 16)
    rod('Stub', (bx_ - .05, .706, bz_ + .06), (bx_ - .05, .765, bz_ + .06), .019, 'wax', 10, .017); chunk('Wax', (bx_ - .05, .708, bz_ + .06), .036, 'wax', 5, .35, 11)
    x0, z0 = -11.95, c['z0'] + .30; block('Box', (x0 - .27, .012, z0 - .20), (x0 + .27, .25, z0 + .20), 'hollow', 0)                       # the box of baubles
    for s in (-1, 1): block('Box', (x0 - .30, 0, z0 + s * .205 - .014), (x0 + .30, .30, z0 + s * .205 + .014), 'pale', rough=.004); block('Box', (x0 + s * .286 - .014, 0, z0 - .20), (x0 + s * .286 + .014, .29, z0 + .20), 'timber', rough=.004)
    for k, (a, b, r, m) in enumerate(((-.16, -.07, .075, 'glass_red'), (.02, -.09, .070, 'glass_gold'), (.17, -.05, .078, 'glass_green'), (-.08, .08, .080, 'glass_gold'), (.10, .08, .076, 'glass_red'), (-.21, .09, .060, 'glass_green'))): bead((x0 + a, .262 + .012 * (k % 3), z0 + b), r, m, 1., 1); rod('Cap', (x0 + a, .262 + .012 * (k % 3) + r * .94, z0 + b), (x0 + a + .004, .262 + .012 * (k % 3) + r * 1.16, z0 + b), .014, 'brass', 8)
    sx0, sz0 = -10.90, 3.86; skin('Sack', [[(sx0 + math.cos(t) * r * (1 + .10 * noise.noise(Vector((math.cos(t) * 2, math.sin(t) * 2, y * 5)))), y, sz0 + math.sin(t) * r * (1 + .10 * noise.noise(Vector((math.cos(t) * 2, math.sin(t) * 2, y * 5))))) for t in [math.tau * i / 16 for i in range(16)]] for y, r in ((0, .15), (.06, .20), (.20, .205), (.32, .17), (.38, .175), (.41, .195), (.375, .165))], 'sacking', True, False, (0, 1, 0))
    for k in range(11): a = q.uniform(0, math.tau); r = q.uniform(0, .13); chunk('Turnip', (sx0 + math.cos(a) * r, .355 + .045 * (k > 6), sz0 + math.sin(a) * r), q.uniform(.050, .066), 'turnip', q.random(), .85, 14)
    for s, lean in ((0, .10), (.12, .14)): board('Ski', (-12.62 + s, .02, c['z0'] + .30), (-12.60 + s, 1.62, c['z0'] + .30 - lean * 1.9), .075, .016, 'pale' if s else 'timber', (0, .1, 1)); board('Ski', (-12.60 + s, 1.61, c['z0'] + .30 - lean * 1.9), (-12.59 + s, 1.76, c['z0'] + .34 - lean * 1.5), .070, .014, 'pale' if s else 'timber', (0, .5, 1))
    at = lambda a, b: (CELLAR['x0'] + .018, 1.18 + b, 3.27 - a); side = (1, 0, 0)       # his crown and "up", beside the steps
    chalk([at(*v) for v in ((-.12, 0), (-.13, .12), (-.066, .06), (-.03, .145), (.005, .06), (.05, .135), (.066, 0), (-.12, 0))], side, .0065); chalk([at(-.03, .22), at(-.03, .44)], side, .008); chalk([at(-.10, .355), at(-.03, .45), at(.04, .355)], side, .008)
def jar(x, y, z, k, fill):
    r = .062 * k; h = .165 * k; prof = ((.82, 0), (1., .10), (1., .72), (.90, .84), (.70, .90)); skin('Jar', [[(x + math.cos(t) * r * a, y + h * b, z + math.sin(t) * r * a) for t in [math.tau * i / 12 for i in range(12)]] for a, b in prof], fill, True, True)
    skin('Cloth', [[(x + math.cos(t) * r * a * (1 + .07 * (i % 2) * (a > .8)), y + h * b, z + math.sin(t) * r * a * (1 + .07 * (i % 2) * (a > .8))) for i, t in enumerate([math.tau * i / 12 for i in range(12)])] for a, b in ((1.02, .80), (.80, .90), (.78, 1.0), (.02, 1.03))], 'cloth' if fill != 'jam_red' else 'sack', True, False, (0, 1, 0)); ring('Twine', (x, y + h * .885, z), r * .80, .0045 * k, 'sack', n=20)
for n_, c_ in (('jam_red', (.30, .018, .022)), ('jam_green', (.13, .19, .035)), ('jam_gold', (.62, .30, .035))): M[n_] = Mat(n_).done(c_, .16, 0, None, coat=.8)
for n_, c_ in (('glass_red', (.50, .018, .022)), ('glass_gold', (.80, .46, .10)), ('glass_green', (.03, .24, .10))): M[n_] = Mat(n_).done(c_, .20, .35, None, coat=.8)
m = Mat('Turnip'); M['turnip'] = m.done(m.ramp(m.noise(4, 5), [(.35, (.34, .24, .13)), (.65, (.58, .47, .30))]), .8)
def leaf(s):
    """One of the two leaves over the steps, as one sees it from below: planks, two battens, a ring; light falls through the joint in the middle."""
    h = HATCH_; zm = (h['z0'] + h['z1']) / 2; a, b = (h['z0'], zm - .010) if s < 0 else (zm + .010, h['z1']); q = random.Random(7 + s); y = h['y']; w = (b - a) / 3
    for i in range(3): block('Leaf', (h['x0'] + .004, y, a + i * w + .003), (h['x1'] - .004, y + .034, a + (i + 1) * w - .003), 'pale' if i == 1 else 'timber', rough=.003)
    for x in (h['x0'] + .20, h['x1'] - .20): block('LeafBar', (x - .045, y - .030, a + .02), (x + .045, y, b - .02), 'timber', rough=.003); [nail((x, y - .032, a + (i + .5) * w), (0, -1, 0), .011) for i in range(3)]
    rod('LeafPull', (h['x0'] + .60, y - .004, zm + s * .09), (h['x0'] + .60, y - .030, zm + s * .09), .010, 'iron', 6); ring('LeafPull', (h['x0'] + .60, y - .062, zm + s * .09), .034, .007, 'iron', (0, 0, 1), 18)
def way_flame(): x, z = -11.10, CELLAR['z0'] + .48; rod('WayFlame', (x, .770, z), (x, .812, z), .0082, 'flame', 8, .001)


# ---- the ride: what hides him in today's cart, the truck under the hopper made hollow, the dark way under the hill
RAIL_, WR = .30, .135                                                                               # the guard's track: half its gauge; the wheel
def heaped(name, places, r, seed, mat='lumpdull'):
    q = random.Random(seed)
    for x, y, z in places: chunk(name, (x + q.uniform(-.015, .015), y + q.uniform(-.012, .012), z + q.uniform(-.015, .015)), r * q.uniform(.88, 1.14), mat, q.random(), .88, 18)
m = Mat('LumpDull'); cell_ = m.cells(7.); fine_c = m.noise(16, 6, .65); M['lumpdull'] = m.done(m.ramp(cell_, [(.15, (.008, .009, .011)), (.6, (.017, .018, .023)), (.95, (.038, .041, .052))]), .62, 0, fine_c, .35, .015)      # no mirror in it: a bake keeps a glint for ever
COVER = (((-.41, .860, -.19), (-.43, .865, .06), (-.38, .860, .24), (-.21, .855, -.27), (-.19, .870, .27), (-.27, .965, .00), (-.05, .850, -.30)),
         ((-.10, .955, -.13), (-.09, .965, .14), (.05, .855, .30), (.14, .850, -.30), (-.02, 1.030, .00), (-.27, 1.015, .15), (.10, .950, .20)),
         ((.12, 1.000, -.06), (.27, .855, .28), (.32, .850, -.28), (.24, .965, .12), (.23, .960, -.19), (-.14, 1.050, -.06)),
         ((.45, .855, .22), (.46, .850, -.24), (.34, .975, -.03), (.38, .940, .20), (.10, 1.060, .10), (.215, 1.050, -.01)))      # from the feet (-x) to the head; between the last ones a dark slit to look out of
def cover(k): heaped('Cover', COVER[k] + (((-.30, .872, -.10), (-.10, .868, .10)), ((.10, .872, -.12), (.02, .875, .05)), ((.24, .880, -.02), (.12, .872, .16)), ((.33, .868, .12), (.40, .872, -.12)))[k], (.140, .134, .128, .112)[k], 70 + k); q = random.Random(90 + k); [chunk('Bit', (x + q.uniform(-.09, .09), y + .075, z + q.uniform(-.07, .07)), q.uniform(.022, .042), 'coal', q.random(), .8, 9) for x, y, z in COVER[k][:4]]
def pillow():
    """Old sacking for whoever lies down in the tub: the only thing about the cart that is new that day."""
    q = random.Random(6); rows = []; n = 20
    for y, k in ((.328, .80), (.338, 1.00), (.368, 1.06), (.398, .97), (.414, .66), (.412, .04)):
        row = []
        for i in range(n): t = math.tau * i / n; c, s_ = math.cos(t), math.sin(t); e = .5; x = math.copysign(abs(c) ** e, c) * .130 * k; z = math.copysign(abs(s_) ** e, s_) * .205 * k; ear = max(0, abs(c * s_) * 2 - .72) * .10 * (y < .41); w = noise.noise(Vector((x * 11, z * 11, y * 14))); row.append((.29 + x * (1 + ear) + w * .012, y + w * .018 * (y > .335) - .010 * math.exp(-(z / .05) ** 2) * (y > .39), z * (1 + ear) + w * .014))
        rows.append(row)
    skin('Pillow', rows, 'sacking', True, False, (0, 1, 0)); bm = bmesh.new(); g = [[bm.verts.new(P((-.43 + .60 * i / 9, .3305 + .008 * abs(noise.noise(Vector((i * .7, j * .9, 2)))), (-.235 + .47 * j / 6) * (1 + .03 * noise.noise(Vector((i, j, 5))))))) for j in range(7)] for i in range(10)]
    for i in range(9):
        for j in range(6): bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
    facing(finish(bm, 'Bedding', 'sacking', True, 2), (0, 1, 0))
    for s_ in (-1, 1): board('Stripe', (.29 + s_ * .045, .4185, -.115), (.29 + s_ * .045, .4185, .115), .014, .008, 'cloth', (1, 0, 0))
m = Mat('Sacking'); f_ = m.noise(120, 3); w_ = m.node('ShaderNodeTexWave', Vector=m.at(), Scale=42., Distortion=1.2); M['sacking'] = m.done(m.mix(m.ramp(m.noise(7, 6), [(.34, (.13, .10, .065)), (.66, (.33, .26, .165))]), m.ramp(w_.outputs[0], [(.3, (.80,) * 3), (.7, (1.12,) * 3)]), .8, 'MULTIPLY'), .97, 0, f_, .5, .004)
def truck():
    """Riveted iron, hollow, a boarded floor; long side along x, the floor of the passage under its middle is the pivot."""
    (l0, w0, y0), (l1, w1, y1) = (.50, .315, .315), (.62, .400, .880); q = random.Random(15); d = .014; mat = 'ironpaint'
    outer = [[(sx_ * l, y, sz_ * w) for sx_, sz_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for l, w, y in ((l0, w0, y0), ((l0 + l1) / 2, (w0 + w1) / 2, (y0 + y1) / 2), (l1, w1, y1))]
    inner = [[(sx_ * (l - d), y, sz_ * (w - d)) for sx_, sz_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for l, w, y in ((l1, w1, y1), ((l0 + l1) / 2, (w0 + w1) / 2, (y0 + y1) / 2), (l0, w0, y0 + .015))]
    skin('Shell', outer + inner, [mat, mat, 'rust', 'rust', 'rust'], True, True); [block('Board', (-l0 + .02, y0 + .012, z - .070), (l0 - .02, y0 + .030, z + .070), 'timber' if i % 2 else 'pale', rough=.003) for i, z in enumerate((-.216, -.072, .072, .216))]
    lean = lambda t: (l0 + (l1 - l0) * t, w0 + (w1 - w0) * t, y0 + (y1 - y0) * t)
    for s_ in (-1, 1):
        for x in (-.34, 0, .34): (la, wa, ya), (lb, wb, yb) = lean(.02), lean(.95); board('Rib', (x * la / l1, ya, s_ * (wa + .010)), (x, yb, s_ * (wb + .010)), .052, .016, 'rust', (1, 0, 0)); [rod('Rivet', (x * lean(t)[0] / l1 * (1 if t > .5 else 1), lean(t)[2], s_ * (lean(t)[1] + .016)), (x * lean(t)[0] / l1, lean(t)[2], s_ * (lean(t)[1] + .027)), .012, 'iron', 6, .007) for t in (.18, .50, .82)]
        board('Rim', (-l1 - .010, y1 + .002, s_ * w1), (l1 + .010, y1 + .002, s_ * w1), .046, .016, 'iron', (0, 0, 1)); board('Rim', (s_ * l1, y1 + .002, -w1 - .010), (s_ * l1, y1 + .002, w1 + .010), .046, .016, 'iron', (1, 0, 0))
        block('Sole', (-.60, .210, s_ * .215 - .040), (.60, .318, s_ * .215 + .040), 'timber', rough=.004); [block('AxleBox', (a - .055, .165, s_ * .215 - .046), (a + .055, .255, s_ * .215 + .046), 'iron', .006) for a in (-.32, .32)]
        block('Beam', (s_ * .60 - .030, .205, -.280), (s_ * .60 + .030, .322, .280), 'timber', rough=.004); [rod('Buffer', (s_ * .625, .262, z), (s_ * .690, .262, z), .030, 'iron', 10) for z in (-.17, .17)]; [rod('Buffer', (s_ * .688, .262, z), (s_ * .702, .262, z), .050, 'rust', 14) for z in (-.17, .17)]; ring('Hook', (s_ * .645, .250, 0), .030, .0095, 'steel', (0, 0, 1), 16)
    for a in (-.32, .32): rod('Axle', (a, .220, -.330), (a, .220, .330), .021, 'steel', 8)
    z = -(w0 + w1) / 2 - .012; lay = lambda u, v: (u, .600 + v, -(w0 + (w1 - w0) * (.600 + v - y0) / (y1 - y0)) - .0055); side = (0, -.15, -1)                         # his mark, small, low, where a guard sees dirt
    for s_ in (-1, 1):
        lay = lambda u, v: (s_ * u, .575 + v, s_ * (w0 + (w1 - w0) * (.575 + v - y0) / (y1 - y0) + .0045)); side = (0, -.15, s_); chalk([lay(*v) for v in ((.090, 0), (.082, .085), (.120, .042), (.142, .100), (.166, .042), (.202, .090), (.206, 0), (.090, 0))], side, .0062)
m = Mat('IronPaint'); n_ = m.noise(4.5, 8, .72); f_ = m.noise(36, 5); M['ironpaint'] = m.done(m.mix(m.mix((.048, .085, .072), (.20, .080, .030), m.ramp(n_, [(.50, (0,) * 3), (.64, (1,) * 3)])), m.ramp(f_, [(.35, (.75,) * 3), (.66, (1.25,) * 3)]), .8, 'MULTIPLY'), .62, .25, f_, .25, .004)
def truck_wheel():
    rod('Wheel', (0, 0, -.015), (0, 0, .015), .108, 'rust', 20); ring('Wheel', (0, 0, 0), WR - .017, .018, 'iron', (0, 0, 1), 36); rod('Hub', (0, 0, -.032), (0, 0, .032), .036, 'iron', 12)      # both faces alike: it stands on either side
    for i in range(6): a = math.tau * i / 6; [rod('Hole', (math.cos(a) * .068, math.sin(a) * .068, e * .0135), (math.cos(a) * .068, math.sin(a) * .068, e * .0165), .021, 'hollow', 9) for e in (-1, 1)]
def load(): heaped('Load', [(x, y - .012, z) for x, y, z in ((-.47, .930, -.20), (-.48, .935, .10), (-.42, .930, .29), (-.24, .925, -.30), (-.22, .935, .31), (-.28, 1.045, -.05), (-.30, 1.050, .17), (-.06, .920, -.33), (-.08, 1.035, -.17), (-.05, 1.045, .16), (.05, .930, .34), (-.10, 1.130, .02), (.12, .920, -.33), (.12, 1.080, -.03), (.14, 1.030, .22), (.30, .930, .32), (.32, .925, -.31), (.27, 1.035, -.19), (.30, 1.060, .10), (.50, .930, .25), (.51, .925, -.24), (.41, 1.030, .20), (.40, 1.050, -.08), (.14, 1.140, .09))], .140, 81); q = random.Random(82); [chunk('Bit', (q.uniform(-.5, .5), q.uniform(1.02, 1.10), q.uniform(-.25, .25)), q.uniform(.022, .045), 'coal', q.random(), .8, 9) for _ in range(14)]
TL, TW, TH = 6., .86, 1.92                                                                          # one length of the tunnel, half its width, its height
def round_way(x, n=17):
    """The bore's outline at x: the same at both ends, so that the lengths join."""
    pts = [(-TW, -.05), (-TW, .45), (-TW, .90)] + [(-TW * math.cos(math.pi * i / 10), 1.20 + (TH - 1.20) * math.sin(math.pi * i / 10)) for i in range(11)] + [(TW, .90), (TW, .45), (TW, -.05)]; out = []
    for z, y in pts:
        def push(u): p = Vector((u, z, y)); return .02 + .13 * (noise.noise(p * 1.4) * .5 + .5) + .06 * abs(noise.noise(p * 4.6))
        t = x / TL; w = min(1, max(0, (t - .75) / .25)); w = w * w * (3 - 2 * w); d = push(x) * (1 - w) + push(x - TL) * w; o = Vector((z, max(0, y - .9))).normalized(); out.append((z + o.x * d, y + o.y * d if y > 0 else y))
    return out
def ride_tunnel():
    q = random.Random(91); rows = [[(x, y, z) for z, y in round_way(x)] for x in [TL * i / 26 for i in range(27)]]; inwards(earthen(rows, 'Bore', 'rock'), (3, .9, 0)); bm = bmesh.new(); g = []
    for i in range(25): x = TL * i / 24; g.append([bm.verts.new(P((x, .004 - .022 * (noise.noise(Vector((math.cos(math.tau * x / TL) * 2, math.sin(math.tau * x / TL) * 2, j * .5))) * .5 + .5), -1.02 + 2.04 * j / 7))) for j in range(8)])
    for a, b in zip(g, g[1:]):
        for j in range(7): bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))
    facing(finish(bm, 'Bed', 'dirt', True, 2), (0, 1, 0))
    for s_ in (-1, 1): z = s_ * RAIL_; skin('Track', [[(TL * i / 15, y, z + w) for y, w in ((.030, -.030), (.030, .030), (.085, .022), (.085, -.022))] for i in range(16)], 'rust', True, False)      # an edge each .4 m: the game bends the piece along its line
    for i in range(10): x = .30 + i * .60; block('Sleeper', (x - .085, 0, -.48), (x + .085, .045, .48), 'timber', rough=.008)
    for k, x in enumerate((1., 3., 5.)):
        for s_ in (-1, 1): block('Post', (x - .07, -.03, s_ * .80 - .07), (x + .07, 1.62, s_ * .80 + .07), 'timber', turn=Matrix.Rotation(-.035 * s_, 3, 'X'), rough=.010); board('Knee', (x, 1.30, s_ * .74), (x, 1.62, s_ * .46), .080, .070, 'timber', (1, 0, 0))
        block('Cap', (x - .085, 1.60, -.98), (x + .085, 1.75, .98), 'pale' if k == 1 else 'timber', rough=.012)
    for k in range(9): x = q.uniform(.2, 5.8); s_ = q.choice((-1, 1)); chunk('Rubble', (x, .015, s_ * q.uniform(.66, .84)), q.uniform(.03, .085), 'lump' if q.random() < .5 else 'rock', q.random(), .8, 10)
    lamp_shape(3., 1.60, -.40, .95); chalk([(3. - .071, 1.10 + v, -.80 - u) for u, v in ((-.035, 0), (-.040, .045), (-.018, .020), (-.005, .055), (.010, .020), (.030, .050), (.032, 0), (-.035, 0))], (-1, 0, 0), .0034)
def ride_flaps():
    """The end of the dark: a wall of boards in the bore, two flaps in it, cold light in every joint."""
    rows = round_way(0.); mid = (0, .9); q = random.Random(44); block('Behind', (.085, -.05, -1.15), (.095, 2.15, 1.15), 'coldlight', 0)
    for i in range(8):                                                                             # the wall round the opening of 1.5 by 1.6
        z = -1.12 + i * .28; low = 1.62 if -.76 < z + .14 < .76 else -.03; block('Wall', (.0, low, z + .004), (.045, 2.12, z + .276), 'pale' if i in (2, 5) else 'timber', rough=.006)
    for s_ in (-1, 1):
        block('Jamb', (-.05, -.03, s_ * .80 - .05), (.05, 1.68, s_ * .80 + .05), 'timber', rough=.008)
        for i in range(3): a, b = s_ * (.012 + i * .245), s_ * (.012 + (i + 1) * .245 - .006); block('Flap', (.0, .13, min(a, b)), (.036, 1.60, max(a, b)), 'pale' if i == 1 else 'timber', turn=Matrix.Rotation(s_ * q.uniform(-.004, .006), 3, 'X'), rough=.004)
        for y in (.40, 1.32): block('FlapBar', (-.028, y - .050, min(s_ * .03, s_ * .74)), (.0, y + .050, max(s_ * .03, s_ * .74)), 'timber', rough=.004); [nail((-.031, y, s_ * z), (-1, 0, 0), .012) for z in (.13, .38, .62)]
    block('Head', (-.06, 1.60, -.95), (.055, 1.74, .95), 'timber', rough=.010)
M['coldlight'] = light('ColdLight', (.30, .54, 1.), .95)



rails()                                                                                             # they throw their shade, but belong to another file
part('Way.shelf', 'WayShelf', shelf, HINGE_, fine=1.); golden(); part('Way.latch', 'WayThings', hook, HOOK)
part('Way.back', 'WayShelf', back, HINGE_, fine=.55)
part('Way.mouth', 'WayRoom', mouth, (0, 0, 0)); part('Way.passage', 'WayRoom', passage, (0, 0, 0), fine=.9); part('Way.cellar', 'WayRoom', cellar, (0, 0, 0))
for k_ in range(3): part(f'Way.board{k_}', 'WayThings', lambda: plank(k_), (BX, BOARDS[k_][0], CM), fine=1.2)
part('Way.nail', 'WayThings', bent_nail, away=(0, 0, 0), fine=3.)
for s_, n_ in ((-1, 'L'), (1, 'R')): part('Way.hatch.' + n_, 'WayRoom', lambda: leaf(s_), (HATCH_['x0'] + .60, HATCH_['y'] + .034, HATCH_['z0'] if s_ < 0 else HATCH_['z1']))
part('Ride.sack', 'RideThings', pillow, away=(0, 0, 0), fine=1.); [part(f'Ride.cover{k_ + 1}', 'RideThings', lambda: cover(k_), away=(0, 0, 3 + k_ * 0), fine=.9) for k_ in range(4)]
part('Ride.truck', 'RideThings', truck, away=(3, 0, 0), fine=1.1); PARTS['Ride.truck']['put'] = P((2.70, 0, -5.05)); part('Ride.load', 'RideThings', load, away=(3, 0, 3), fine=.9); PARTS['Ride.load']['put'] = P((2.70, 0, -5.05)); part('Ride.wheel', 'RideThings', truck_wheel, away=(6, 0, 0), fine=1.1)
part('Ride.tunnel', 'RideTunnel', ride_tunnel, away=(0, 0, 12)); part('Ride.flaps', 'RideTunnel', ride_flaps, away=(12, 0, 12))
def there(node, at, colour, power, size): c = PARTS[node]['pivot'] + P(at); return lamp('POINT', (c.x, c.z, c.y), colour, power, size)
DARK = [there('Ride.tunnel', (3 + k_ * TL, 1.42, -.36), (1., .58, .25), 44, .06) for k_ in (-1, 0, 1)] + [there('Ride.flaps', (-.55, 1.0, 0), (.42, .60, 1.), 3.2, .30), there('Ride.flaps', (-3., 1.42, -.36), (1., .58, .25), 20, .06)]
SIZES = dict(WayShelf=2048, WayRoom=2048, WayThings=512, RideThings=1024, RideTunnel=1024)
lamp('POINT', (-11.10, 1.04, CELLAR['z0'] + .52), (1., .60, .26), 10., .05)                               # the stub on the barrel
zm_ = (HATCH_['z0'] + HATCH_['z1']) / 2; lamp('AREA', (HATCH_['x0'] + .6, HATCH_['y'] - .06, zm_), (.42, .64, 1.), 11, .5, (HATCH_['x0'] + .6, 0, zm_)); block('Night', (HATCH_['x0'], HATCH_['y'] + .06, zm_ - .05), (HATCH_['x1'], HATCH_['y'] + .07, zm_ + .05), 'coldlight', 0)
lamp('POINT', (-9.35, 1.35, 4.75), (1., .62, .32), 2.4, .15); lamp('POINT', (-8.03, 1.95, 4.05), (1., .66, .38), 4.5, .12); BACKLIGHT = [lamp('AREA', (-9.4, 1.7, 3.2), (1., .74, .50), 13, 1.2, (-7.96, 1.2, 4.75)), lamp('POINT', (-9.0, .8, 5.6), (.80, .70, .62), 3.5, .5)]
INSIDE = ('Way.shelf', 'Way.point', 'Way.latch', 'Way.back', 'Way.mouth', 'Way.passage', 'Way.cellar', 'Way.hatch.L', 'Way.hatch.R')
def BEFORE(sheet_, final):
    """Room: as it is with the shelf shut and no boards. Shelf: its front as today, its back in a light that is only there for it (the rock is away)."""
    for l in BACKLIGHT: l.hide_render = sheet_ != 'WayShelf'
    if sheet_ == 'RideThings': alone([n for n, p in PARTS.items() if p['sheet'] == sheet_]); return
    if sheet_ == 'RideTunnel': alone_dark(); return
    away = sheet_ == 'WayShelf'; swung = ('Way.shelf', 'Way.point', 'Way.latch', 'Way.back') if sheet_ in ('WayRoom', 'WayThings') else ()            # what lies behind it is lit as when it stands open; today's Rock beside it has no shade of the shelf either
    for n, p in PARTS.items():
        for o in p['obs']: o.hide_render = n in swung and p['sheet'] != sheet_ or not (n in INSIDE and not (away and n in ('Way.mouth', 'Way.passage', 'Way.cellar')) or sheet_ == 'WayThings' and n.startswith('Way.board'))
    for o in final: o.hide_render = o.name in swung or not (o.name in INSIDE and not (away and o.name in ('Way.mouth', 'Way.passage', 'Way.cellar')))
    bpy.data.objects['Left'].hide_render = away
    if sheet_ == 'WayThings': alone_things()
def alone_dark():
    for o in bpy.data.objects:
        if o.type == 'LIGHT': o.hide_render = o not in DARK
        elif o.type == 'MESH': o.hide_render = o.get('part') not in ('Ride.tunnel', 'Ride.flaps')
    world((.30, .36, .50), .03)
def alone_things():
    for o in PARTS['Way.nail']['obs']: o.hide_render = False
    own_light()
def GLOWING():
    if any(o.name == 'Way.back' for o in final): a, b = [next(o for o in final if o.name == n) for n in ('Way.shelf', 'Way.back')]; pick_only([b, a]); bpy.context.view_layer.objects.active = a; bpy.ops.object.join(); final.remove(b)
    if 'WayRoom' not in arg('--only', 'WayRoom'): return []
    before = set(bpy.data.objects); way_flame(); o = [o for o in bpy.data.objects if o not in before][0]; o.name = o.data.name = 'Way.flame'; o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    m = bpy.data.materials.new('Glow.flame'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (1., .62, .22, 1); o.data.materials.clear(); o.data.materials.append(m)
    zm = (HATCH_['z0'] + HATCH_['z1']) / 2; y = HATCH_['y'] + .038; j = skin('Joint', [[(HATCH_['x0'], y, zm - .035), (HATCH_['x1'], y, zm - .035)], [(HATCH_['x0'], y, zm + .035), (HATCH_['x1'], y, zm + .035)]], 'coldlight', False, False, (0, -1, 0)); j.name = j.data.name = 'Way.joint'; m = bpy.data.materials.new('Glow.night'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.34, .58, 1., 1); j.data.materials.clear(); j.data.materials.append(m); return [o, j]


if '--show' in argv:                                                                                # put together as it stands at one moment: --swing DEGREES, --nailed N boards still up
    way_flame(); swing_ = float(arg('--swing', '0')); up_ = int(arg('--nailed', '3'))
    for l in BACKLIGHT: l.hide_render = True
    v = P(HINGE_); m_ = Matrix.Translation(v) @ Matrix.Rotation(math.radians(swing_), 4, 'Z') @ Matrix.Translation(-v)
    for n in ('Way.shelf', 'Way.point', 'Way.latch', 'Way.back'):
        for o in PARTS[n]['obs']: o.matrix_world = m_ @ o.matrix_world
    for k in range(3):
        for o in PARTS[f'Way.board{k}']['obs']: o.hide_render = k >= up_
        for s in (-1, 1):
            if k < up_:
                for o in PARTS['Way.nail']['obs']: c = o.copy(); scene.collection.objects.link(c); c.matrix_world = Matrix.Translation(P((BX - .055, BOARDS[k][0] - s * BOARDS[k][1] * .32, CM + s * .32)) - PARTS['Way.nail']['pivot']) @ o.matrix_world
RIDE_VIEWS = any(n.startswith('ride') for n in arg('--show', '').split(','))
if '--show' in argv and RIDE_VIEWS:                                                                 # today's cart with the sack, then with all the coal; the truck, empty and loaded; the dark way (a run of its own: other lights are out)
    part('Look.tub', 'None', tub, away=(0, 0, -6)); part('Look.frame', 'None', frame, away=(0, 0, -6)); r_ = AWAY + P((0, 0, -20)); dark_ = 'ridedark' in arg('--show') or 'rideflaps' in arg('--show')
    def put_(n, x, y=0., z=0.):
        for o in PARTS[n]['obs']: c = o.copy(); scene.collection.objects.link(c); c.hide_render = False; c.matrix_world = Matrix.Translation(r_ + P((x, y, z)) - PARTS[n]['pivot']) @ o.matrix_world
    if dark_:
        alone_dark(); base_ = AWAY + P((40, 0, 12)); [[(lambda c: (scene.collection.objects.link(c), setattr(c, 'matrix_world', Matrix.Translation(P((TL * k_, 0, 0))) @ o.matrix_world)))(o.copy()) for o in PARTS['Ride.tunnel']['obs']] for k_ in (-1, 1)]
        for o in PARTS['Ride.flaps']['obs']: o.matrix_world = Matrix.Translation(P((0, 0, 0))) @ o.matrix_world
    else:
        for x, full in ((-2.4, 0), (-.9, 1)): put_('Look.tub', x); put_('Look.frame', x); put_('Ride.sack', x); [put_(f'Ride.cover{k_ + 1}', x) for k_ in range(4 * full)]
        for x, full in ((.75, 0), (2.4, 1)): put_('Ride.truck', x); [put_('Ride.wheel', x + a, .22, b) for a in (-.32, .32) for b in (-.30, .30)]; [put_('Ride.load', x) for _ in range(full)]
        for o in bpy.data.objects: o.hide_render = o.hide_render or o.type == 'LIGHT'
        world((.55, .47, .39), .52); own_light(); scene.view_settings.exposure = .3
r_ = AWAY + P((0, 0, -20)); t_ = AWAY + P((0, 0, 12))
VIEWS = dict(ride=((r_.x, 1.9, r_.y - 3.6), (r_.x, .55, r_.y), 34), rideabove=((r_.x - 1.6, 2.1, r_.y - .9), (r_.x - 1.55, .6, r_.y), 26), ridedark=((t_.x + .1, 1.05, t_.y), (t_.x + 5., .95, t_.y), 16), rideflaps=((t_.x + 12 - 1.9, 1.05, t_.y + .1), (t_.x + 12, .95, t_.y), 18), shut=((-5.5, 1.55, 4.0), (-7.95, 1.25, 4.75), 26), ajar=((-6.55, 1.45, 3.05), (-8.2, .95, 4.35), 22), gap=((-7.72, 1.25, 3.55), (-8.5, .75, 4.35), 18), cleft=((-8.12, 1.40, CM - .05), (-9.6, 1.10, CM + .12), 15), bend=((-9.15, 1.40, 4.35), (-10.4, 1.15, 5.05), 14), cellar=((-10.72, 1.45, BM), (-13.2, 1.00, 3.95), 15), cellarback=((-12.7, 1.60, 4.0), (-10.8, .75, 4.35), 15), hatch=((-11.9, 1.2, 4.25), (-13.1, 2.25, 4.25), 18), shelffar=((-2.8, 1.6, 1.0), (-7.9, 1.2, 4.6), 24))
