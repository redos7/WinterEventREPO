"""Run by dig.py --dig escape: the way out, into Map/PrisonEscape.glb. Names, pivots and sizes are D's (parts.md in the notes of this work).
EscapeRoom: Escape.rim, Escape.tunnel. EscapeDen: Escape.den, Escape.roof. EscapeStone: Escape.stone. EscapeBoard: Escape.board, Escape.heap.
EscapeThings: Prop.Trowel, Prop.Scoop. A light by itself: Escape.flame. Escape.earth is a square that only carries the picture of earth.py.
The tunnel is baked as it is with the stone out and the snow above it whole; stone and board each as they are when they stand there."""
import subprocess
Y0, Z0, Z1 = .72, -1.15, -.35; ZM = -.75                       # the clear opening
STONE = (-7.95, .36, ZM); BOARD = (-7.86, .38, ZM); HEAP = (-7.45, 0, ZM); ROOF = (-13.1, 1.40, ZM)
if not (KEEP / 'EscapeEarth.png').exists(): subprocess.run([sys.executable if 'python' in pathlib.Path(sys.executable).name else str(next(pathlib.Path(sys.prefix).glob('bin/python3*'))), str(ROOT / 'Authoring/prison/earth.py'), str(KEEP / 'EscapeEarth.png')], check=True)
EARTH = bpy.data.images.load(str(KEEP / 'EscapeEarth.png'))


def earth(name, lift=1., snowy=None):
    """The picture laid on from all sides; `snowy(m)`: how much packed snow there is instead, 0..1."""
    m = Mat(name); t = m.nt.nodes.new('ShaderNodeTexImage'); t.image = EARTH; t.projection = 'BOX'; t.projection_blend = .3; m.nt.links.new(m.at((1 / 1.1,) * 3), t.inputs['Vector'])
    c = m.mix(t.outputs[0], m.ramp(m.noise(.9, 5), [(.35, (.62 * lift, .60 * lift, .58 * lift)), (.66, (1.22 * lift, 1.18 * lift, 1.12 * lift))]), 1., 'MULTIPLY'); h = t.outputs[0]; grey = m.node('ShaderNodeRGBToBW', Color=h).outputs[0]
    if snowy: n = m.noise(4., 7, .65); f = m.noise(38, 5); snow_ = m.mix(m.ramp(n, [(.34, (.33, .42, .56)), (.66, (.62, .70, .82))]), m.ramp(f, [(.35, (.82,) * 3), (.65, (1.1,) * 3)]), .8, 'MULTIPLY'); c = m.mix(c, snow_, snowy(m))
    return m.done(c, .95, 0, grey, .55, .02)
def height_and_way(m):
    """Earth below, snow above; the further out, the lower the snow begins."""
    p = m.node('ShaderNodeSeparateXYZ', Vector=m.node('ShaderNodeNewGeometry').outputs['Position']); up = m.node('ShaderNodeMapRange', Value=p.outputs[2], From_Min=0., From_Max=1.4).outputs[0]; out = m.node('ShaderNodeMapRange', Value=p.outputs[0], From_Min=-11.2, From_Max=-14.6).outputs[0]
    a = m.node('ShaderNodeMath', Value=up); a.operation = 'MULTIPLY_ADD'; m.nt.links.new(up, a.inputs[0]); a.inputs[1].default_value = .95; m.nt.links.new(out, a.inputs[2]); b = m.node('ShaderNodeMath'); b.operation = 'MULTIPLY_ADD'; m.nt.links.new(m.noise(2.6, 7, .7), b.inputs[0]); b.inputs[1].default_value = 1.1; m.nt.links.new(a.outputs[0], b.inputs[2])
    return m.ramp(b.outputs[0], [(.36 * 1, (0,) * 3), (1., (0,) * 3)]) if False else m.node('ShaderNodeMapRange', Value=b.outputs[0], From_Min=1.02, From_Max=1.22).outputs[0]
M['earth'] = earth('Earth'); M['earthdark'] = earth('EarthDark', .62); M['earthsnow'] = earth('EarthSnow', 1., height_and_way); M['root'] = timber('Root', (.055, .032, .018), (.12, .075, .042), (.20, .13, .075)); M['mortar'] = flat('Mortar', (.030, .027, .025), 1.)
M['chalkline'] = Mat('ChalkLine').done((.56, .55, .50), .95); M['scratch'] = flat('Scratched', (.10, .16, .27), 1.); M['twine'] = timber('Twine', (.24, .17, .09), (.42, .32, .18), (.58, .46, .28)); M['nailhead'] = iron('NailHead', (.20, .20, .21), (.24, .10, .04), .05)
def old_stone(name, a, b, c, spots=.5):
    """Dressed stones, older and paler than the rock round them."""
    m = Mat(name); n = m.noise(1.6, 9, .7); f = m.noise(17, 8, .72); k = m.mix(m.ramp(n, [(.32, a), (.52, b), (.72, c)]), m.ramp(f, [(.34, (.55,) * 3), (.68, (1.35,) * 3)]), .85, 'MULTIPLY'); worn = m.node('ShaderNodeNewGeometry').outputs['Pointiness']
    k = m.mix(k, m.ramp(worn, [(.43, (.40, .39, .40)), (.50, (1, 1, 1)), (.57, (1.5, 1.45, 1.36))]), .9, 'MULTIPLY'); return m.done(k, .9, 0, f, .7, .02)
M['old'] = old_stone('OldStone', (.080, .078, .080), (.150, .140, .134), (.245, .225, .200)); M['loose'] = old_stone('LooseStone', (.100, .092, .084), (.185, .165, .145), (.29, .26, .22))


def boulder(name, lo, hi, mat, seed, cuts=3, round__=.10, rough=.016):
    """A stone cut by hand: a box with worn corners and faces that are not quite flat; it never grows out of its box."""
    a, b = P(lo), P(hi); c, s_ = (a + b) / 2, (b - a) / 2; bm = bmesh.new(); bmesh.ops.create_cube(bm, size=2.); bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=cuts, use_grid_fill=True); least = min(s_); off = Vector((seed * 7.3, seed * 3.1, seed * 5.7))
    for v in bm.verts:
        p = Vector([v.co[i] * s_[i] for i in range(3)]); r = min(round__, least * .8); core = Vector([max(-(s_[i] - r), min(s_[i] - r, p[i])) for i in range(3)]); d = p - core
        if d.length > 1e-6: p = core + d.normalized() * min(r, d.length)
        n = p.normalized(); p -= n * abs(noise.noise((p + off) * 4.2)) * rough * 1.6 + n * (noise.noise((p + off) * 11) * .5 + .5) * rough * .6; v.co = c + p
    ob = finish(bm, name, mat, True, .42); return ob
def ground(name, x0, x1, z0, z1, mat, nx, nz, dip=.02, lift=0.):
    bm = bmesh.new(); g = [[bm.verts.new(P((x0 + (x1 - x0) * i / nx, lift - dip * (noise.noise(Vector((i * .55, j * .55, x0))) * .5 + .5), z0 + (z1 - z0) * j / nz))) for j in range(nz + 1)] for i in range(nx + 1)]
    for i in range(nx):
        for j in range(nz): bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
    return facing(finish(bm, name, mat, True, 2), (0, 1, 0))
def facing(ob, way):
    if sum((p.normal * p.area for p in ob.data.polygons), Vector()).dot(P(way)) < 0: ob.data.flip_normals()
    return ob
def chalk(points, side, w=.0035, mat='chalkline'):
    q = random.Random(str(points[0])); n = Vector(side)
    for a, b in zip(points, points[1:]):
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = d.cross(n) * w * q.uniform(.8, 1.15); a -= d * w * .3; b += d * w * .3; lift = n * .0022; skin('Chalked', [[tuple(a - u + lift), tuple(b - u + lift)], [tuple(a + u + lift), tuple(b + u * q.uniform(.7, 1.1) + lift)]], mat, False, False, side)
def nail(at, way, r=.010): a = Vector(at); w = Vector(way); rod('Nail', tuple(a - w * .004), tuple(a + w * .004), r, 'nailhead', 7, r * .75)


def cut_wall():
    """The game drops the same triangles from node Rock."""
    ob = bpy.data.objects['Left']; bm = bmesh.new(); bm.from_mesh(ob.data); gone = []
    for f in bm.faces:
        v = [x.co for x in f.verts]; lo, hi = [Vector([fn(p[i] for p in v) for i in range(3)]) for fn in (min, max)]
        if hi.y > -1.20 and lo.y < -.30 and lo.z < .78 and hi.z > .06 and hi.x < -7.6: gone.append(f)
    bmesh.ops.delete(bm, geom=gone, context='FACES'); bm.to_mesh(ob.data); bm.free(); print('CUT', len(gone))
def rim():
    q = random.Random(88); f, back = -7.915, -8.60; joint = .012                              # front of the stones; the loose one has a dark joint all round
    for lo, hi in (((back, -.05, -1.41), (-7.985, .80, Z0 - .05)), ((back, -.05, Z1 + .05), (-7.985, .80, -.09)), ((back, Y0 + .05, -1.41), (-7.985, .95, -.09))): block('Mortar', lo, hi, 'mortar', 0)
    def ringed(name, y0, y1, z0, z1, seed, turn=0., out=0.):
        ob = boulder(name, (back + .04, y0, z0), (f - out, y1, z1), 'old', seed, 3, .055, .015); c = P((0, (y0 + y1) / 2, (z0 + z1) / 2)); m_ = Matrix.Translation(c) @ Matrix.Rotation(turn, 4, 'X') @ Matrix.Translation(-c); ob.data.transform(m_)
    a, b = Z0 - .005 - joint, Z1 + .005 + joint                                                    # no two alike, like a hole somebody filled with what lay about
    for i, (y0, y1, w, t, o) in enumerate(((-.05, .335, .25, .03, .0), (.345, .505, .215, -.05, .030), (.512, .775, .27, .02, .012))): ringed('Ring', y0, y1, a - w, a, 11 + i, t, o)
    for i, (y0, y1, w, t, o) in enumerate(((-.05, .19, .235, -.04, .026), (.20, .475, .265, .03, .004), (.485, .640, .21, .06, .034), (.648, .80, .25, -.03, .016))): ringed('Ring', y0, y1, b, b + w, 21 + i, t, o)
    top_ = Y0 + .004 + joint
    for i, (z0, z1, h, t, o) in enumerate(((-1.44, -1.13, .20, .05, .022), (-1.12, -.62, .245, -.018, .0), (-.61, -.40, .175, .06, .034), (-.39, -.06, .225, -.045, .012))): ringed('Lintel', top_ + (.012 if i % 2 == 0 else 0), top_ + h, z0, z1, 31 + i, t, o)
    for i, (y, z, r) in enumerate(((.985, -.52, .075), (.93, -1.44, .070), (.52, -.045, .060), (.33, -1.44, .055), (.94, -.10, .06), (.13, -.06, .06))): chunk('Wedge', (-8.02, y, z), r, 'old', .1 + i * .13, .8, 14)
    # behind the joint: what carries the loose stone, and the rough sides of the hole
    for x0, x1, k in ((-8.34, -8.085, 0), (-8.61, -8.345, 1)):
        boulder('Side', (x0, -.03, Z0 - .16), (x1, .40, Z0 + .008), 'old', 50 + k, 3, .035, .012); boulder('Side', (x0, .405, Z0 - .16), (x1, .77, Z0 + .008), 'old', 52 + k, 3, .035, .012)
        boulder('Side', (x0, -.03, Z1 - .008), (x1, .33, Z1 + .16), 'old', 54 + k, 3, .035, .012); boulder('Side', (x0, .335, Z1 - .008), (x1, .77, Z1 + .16), 'old', 56 + k, 3, .035, .012); boulder('Side', (x0, Y0 - .006, -1.22), (x1, Y0 + .17, -.28), 'old', 58 + k, 3, .035, .012)
    ground('Sill', -8.64, -7.86, -1.20, -.30, 'earthdark', 7, 8, .012, .012)
    for k in range(11): x, z = q.uniform(-7.90, -7.72), q.uniform(-1.45, -.05); chunk('Crumbled', (x, .012, z), q.uniform(.012, .034), 'old', q.random(), .7, 9)
def stone(): boulder('Loose', (-8.075, -.012, ZM - .424), (-7.835, .742, ZM + .424), 'loose', 5.3, 6, .050, .015)


def earthen(sections, name, mat):
    """A skin through closed or open rows of map points; it looks inwards, to the middle of its first row."""
    bm = bmesh.new(); vs = [[bm.verts.new(P(p)) for p in row] for row in sections]
    for a, b in zip(vs, vs[1:]):
        for i in range(len(a) - 1): bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    return finish(bm, name, mat, True, .75)
def inwards(ob, middle):
    c = P(middle)
    if sum((p.center - c).dot(p.normal) * p.area for p in ob.data.polygons) > 0: ob.data.flip_normals()
    return ob
def tunnel():
    q = random.Random(19); a0, a1, top = -1.22, -.28, .95; mid = (a0 + a1) / 2; hw = (a1 - a0) / 2; rc = .20; prof = []
    prof += [(a0, y) for y in (-.02, .12, .28, .44, .60, top - rc)] + [(a0 + rc - rc * math.cos(t), top - rc + rc * math.sin(t)) for t in (.4, .8, 1.2)] + [(a0 + rc + (2 * hw - 2 * rc) * k / 4, top) for k in range(5)]
    prof += [(a1 - rc + rc * math.sin(t), top - rc + rc * math.cos(t)) for t in (.4, .8, 1.2)] + [(a1, y) for y in (top - rc, .60, .44, .28, .12, -.02)]
    rows = []; n = 24
    for i in range(n + 1):
        x = -8.585 - 3.05 * i / n; row = []
        for z, y in prof:
            o = Vector((0, y - .45, z - mid)).normalized(); p = Vector((x, z, y)); d = .010 + .060 * (noise.noise(p * 2.3) * .5 + .5) + .030 * abs(noise.noise(p * 6.1)); d *= .25 if i in (0, n) else 1; row.append((x + .02 * noise.noise(p * 3 + Vector((9, 0, 0))), y + o.y * d if y > 0 else y, z + o.z * d))
        rows.append(row)
    inwards(earthen(rows, 'Bore', 'earth'), (-10.1, .45, mid)); ground('Path', -8.55, -11.75, a0 - .08, a1 + .08, 'earthdark', 22, 9, .022, .008)
    for x, lean in ((-9.35, .02), (-10.72, -.03)):                                             # two pit props, knocked together in a hurry
        for z, s in ((a0 + .012, 1), (a1 - .012, -1)): block('Post', (x - .045, -.03, z - .045), (x + .045, .885, z + .045), 'timber', turn=Matrix.Rotation(lean * s, 3, 'Y'), rough=.007)
        block('Cap', (x - .055, .872, a0 - .09), (x + .055, .965, a1 + .09), 'pale' if lean > 0 else 'timber', rough=.008)
        for z in (a0 + .03, a1 - .03): nail((x + .056, .92, z), (1, 0, 0), .009)
    for k, (z, w) in enumerate(((-1.05, .08), (-.80, .10), (-.50, .085))): block('Lagging', (-10.80, .948, z - w), (-9.28, .972, z + w), 'pale' if k == 1 else 'timber', rough=.006)
    for k in range(17):                                                                        # roots
        x = q.uniform(-11.3, -8.8); side = q.choice((0, 0, 1, 2)); l = q.uniform(.07, .24)
        if side == 0: z = q.uniform(a0 + .12, a1 - .12); p = Vector((x, top + .04, z)); d = Vector((q.uniform(-.4, .4), -1, q.uniform(-.4, .4)))
        else: s = 1 if side == 1 else -1; p = Vector((x, q.uniform(.45, .85), a0 - .03 if s > 0 else a1 + .03)); d = Vector((q.uniform(-.8, .8), -.55, s * .75))
        path = [p]
        for i in range(4): d = (d + Vector((q.uniform(-.5, .5), q.uniform(-.55, .1), q.uniform(-.35, .35)))).normalized(); path.append(path[-1] + d * l / 4)
        for i, (a, b) in enumerate(zip(path, path[1:])): r = .0075 * (1 - i * .22) * (l / .16) ** .5; rod('Rootlet', tuple(a), tuple(b), r, 'root', 5, r * .78)
    for k in range(30): s = q.choice((-1, 1)); x = q.uniform(-11.5, -8.7); chunk('Pebble', (x, q.uniform(0, .03), (a0 + q.uniform(.0, .10)) if s < 0 else (a1 - q.uniform(.0, .10))), q.uniform(.012, .042), q.choice(('old', 'earthdark', 'earth')), q.random(), .75, 9)
    # his tin lid with a stub of candle, nailed to the first prop, and his sign above it: a crown and "this way"
    x, z = -9.29, a0 + .055; rod('Lid', (x, .500, z), (x, .506, z), .040, 'brass', 12, .044); rod('Stub', (x, .506, z), (x, .560, z), .015, 'wax', 9, .013); chunk('Wax', (x, .508, z), .024, 'wax', 5, .35, 10)
    f = -9.35 + .057; y0 = .892; at = lambda a, b: (f, y0 + b, ZM + .12 - a); side = (1, 0, 0)          # a: to the right as one crawls in
    at = lambda a, b: (f, y0 + b, ZM - .15 + a); chalk([at(*v) for v in ((0, 0), (.003, .042), (.018, .020), (.030, .050), (.042, .020), (.057, .042), (.060, 0), (0, 0))], side, .0028); chalk([at(.14, .004), at(.14, .054)], side, .0032); chalk([at(.120, .034), at(.14, .056), at(.160, .034)], side, .0032)
    chunk('Cheese', (-9.05, .014, a1 - .07), .022, 'cheddar', 4, .7, 9); chunk('Cheese', (-8.98, .008, a1 - .10), .010, 'cheddar', 6, .8, 7)
def flame(): x, z = -9.29, -1.22 + .055; rod('EscapeFlame', (x, .566, z), (x, .606, z), .0075, 'flame', 8, .001)


def den():
    q = random.Random(27); x0, x1, z0, z1 = -14.6, -11.6, -2.15, .65; rc = .55; plan = []       # the chamber under the snow: rounded walls, earth below, snow above
    for cx_, cz_, a in ((x1 - rc, z1 - rc, 0), (x0 + rc, z1 - rc, 90), (x0 + rc, z0 + rc, 180), (x1 - rc, z0 + rc, 270)): plan += [(cx_ + rc * math.cos(math.radians(a + t)), cz_ + rc * math.sin(math.radians(a + t))) for t in (0, 22, 45, 68, 90)]
    fine_ = []
    for a, b in zip(plan, plan[1:] + plan[:1]): n = max(1, round(math.dist(a, b) / .235)); fine_ += [(a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(n)]
    mx, mz = (x0 + x1) / 2, (z0 + z1) / 2; ys = (-.03, .16, .36, .56, .76, .96, 1.14, 1.32, 1.50); bm = bmesh.new(); vs = []
    for x, z in fine_:
        o = Vector((x - mx, z - mz)).normalized(); col = []
        for y in ys: p = Vector((x, z, y)); d = .012 + .075 * (noise.noise(p * 1.9) * .5 + .5) + .035 * abs(noise.noise(p * 5.3)) - .055 * max(0, (y - 1.0) / .5) ** 2; col.append(bm.verts.new(P((x + o.x * d, y, z + o.y * d))))
        vs.append(col)
    for a, b in zip(vs, vs[1:] + vs[:1]):
        for j in range(len(ys) - 1):
            c = sum((v.co for v in (a[j], b[j], b[j + 1], a[j + 1])), Vector()) / 4
            if not (c.x > x1 - .12 and -1.26 < c.y < -.24 and c.z < .98): bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))
    inwards(finish(bm, 'DenWall', 'earthsnow', True, .75), (mx, .7, mz)); ground('DenFloor', x1 + .16, x0 - .10, z0 - .10, z1 + .10, 'earthsnow', 16, 15, .022, .008)
    for z, s in ((-1.245, 1), (-.255, -1)): block('Post', (x1 - .07, -.03, z - .055), (x1 + .05, .93, z + .055), 'timber', rough=.008)
    block('Cap', (x1 - .08, .915, -1.42), (x1 + .06, 1.03, -.08), 'timber', rough=.010)
    for z, y0, y1 in ((-1.38, 0, .92), (-.12, 0, .92)): boulder('Fill', (x1 - .03, -.03, z - .12), (x1 + .16, y1, z + .12), 'earthsnow', z, 4, .06, .03)
    boulder('Fill', (x1 - .02, .99, -1.48), (x1 + .18, 1.24, -.02), 'earthsnow', 3.3, 4, .06, .03)
    for k in range(34): a = q.uniform(0, math.tau); r = q.uniform(.86, .97); x, z = mx + (x1 - mx) * r * max(-1, min(1, 1.25 * math.cos(a))), mz + (z1 - mz) * r * max(-1, min(1, 1.25 * math.sin(a))); chunk('Lump', (x, .01, z), q.uniform(.022, .085), 'snowlump' if q.random() < .7 else 'earth', q.random(), .7, 11) if not (x > x1 - .25 and -1.3 < z < -.2) else None
    for k in range(9): z = q.uniform(z0 + .3, z1 - .3); x = q.uniform(x0 + .3, x1 - .4); s = q.choice((0, 1)); p = (x, 1.42, z0 + .01) if s else (x, 1.42, z1 - .01); l = q.uniform(.06, .17); rod('Drop', p, (p[0], p[1] - l, p[2]), .014, 'ice', 6, .001)
    f = x0 + .000; at = lambda a, b: (f + .012, .62 + b, ZM + .05 + a); side = (1, 0, 0); c_ = 'scratch'        # scratched into the snow at the far end: up!
    wall = bpy.data.objects['DenWall']; bpy.context.view_layer.update()
    def on(a, b): hit = wall.ray_cast(P((-13.2, .55 + b, ZM + a)), Vector((-1, 0, 0))); return (hit[1].x, .55 + b, ZM + a) if hit[0] else (x0, .55 + b, ZM + a)
    chalk([on(0, b) for b in (0, .08, .16, .24, .32, .38)], side, .011, c_); chalk([on(-.13, .25), on(-.06, .33), on(0, .395), on(.06, .33), on(.13, .25)], side, .011, c_); chalk([on(*v) for v in ((.26, .02), (.265, .13), (.30, .07), (.335, .15), (.37, .07), (.405, .13), (.41, .02), (.26, .02))], side, .007, c_)
def packed():
    """Snow with the night behind it: thin places let the blue through."""
    m = Mat('Packed'); n = m.noise(2.2, 7, .65); f = m.noise(30, 5); c = m.mix(m.ramp(n, [(.34, (.34, .44, .60)), (.66, (.62, .72, .86))]), m.ramp(f, [(.35, (.8,) * 3), (.65, (1.1,) * 3)]), .8, 'MULTIPLY'); m.done(c, .9, 0, m.mix(n, f, .3), .8, .05)
    p = m.node('ShaderNodeSeparateXYZ', Vector=m.node('ShaderNodeNewGeometry').outputs['Position']); far = m.node('ShaderNodeVectorMath'); far.operation = 'DISTANCE'; m.nt.links.new(m.node('ShaderNodeNewGeometry').outputs['Position'], far.inputs[0]); far.inputs[1].default_value = P((ROOF[0] - .1, 1.45, ROOF[2]))
    near = m.node('ShaderNodeMapRange', Value=far.outputs['Value'], From_Min=1.55, From_Max=.10).outputs[0]; thin = m.mix(m.ramp(m.noise(1.7, 6, .7), [(.38, (.10, .10, .10)), (.64, (1, 1, 1))]), (1., 1., 1.), .15); g = m.mix((0., 0., 0.), m.mix((.10, .24, .62), (.34, .60, 1.), near), near); m.nt.links.new(m.mix(g, thin, .85, 'MULTIPLY'), m.b.inputs['Emission Color']); m.b.inputs['Emission Strength'].default_value = 1.15; return m.m
M['packed'] = packed(); m = Mat('SnowLump'); n = m.noise(5, 6); M['snowlump'] = m.done(m.ramp(n, [(.35, (.40, .48, .60)), (.65, (.66, .73, .84))]), .8, 0, m.noise(40, 4), .5, .01)
def roof():
    bm = bmesh.new(); n, w = 22, 20; g = []
    for i in range(n + 1):
        row = []
        for j in range(w + 1): x, z = -14.78 + 3.36 * i / n, -2.33 + 3.16 * j / w; d = max(abs(x + 13.1) / 1.6, abs(z - ZM) / 1.5); p = Vector((x, z, 0)); lump_ = .050 * noise.noise(p * 2.1) + .028 * noise.noise(p * 5.2); row.append(bm.verts.new(P((x, min(1.52, 1.485 - .070 * d ** 3 + lump_), z))))
        g.append(row)
    for i in range(n):
        for j in range(w): bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
    facing(finish(bm, 'Ceiling_', 'packed', True, .8), (0, -1, 0))


def board_():
    q = random.Random(4); x0, x1 = -7.888, -7.834
    for k, (y, h, a, z) in enumerate(((.125, .235, .035, .0), (.385, .250, -.045, .015), (.655, .225, .060, -.012))):
        t = Matrix.Rotation(a, 3, 'X'); block('Plank', (x0 + .006 * (k == 1), y - h / 2, ZM - .52 + z), (x1 + .006 * (k == 1), y + h / 2, ZM + .52 + z), ('timber', 'pale', 'timber')[k], turn=t, rough=.006)['fine'] = 1.2
        for s in (-1, 1):
            for e in (-.05, .06): nail((x1 + .004 + .006 * (k == 1), y + e - s * a * .46, ZM + s * .46 + z), (1, 0, 0), .011)
    q_ = x1 + .0095; at = lambda a, b: (q_, .385 + b + .045 * -a, ZM + a)                              # the guard's opinion, in chalk: two eyes, a stern moustache
    side = (1, 0, 0)
    for s in (-1, 1): chalk([at(s * .035, .070), at(s * .105, .092)], side, .0050); chalk([at(s * .062, .040), at(s * .072, .040)], side, .0085); chalk([at(s * .006, -.010), at(s * .050, -.030), at(s * .100, -.018), at(s * .140, .018)], side, .0095)
    chalk([at(-.045, -.078), at(.045, -.078)], side, .0045)
def heap():
    q = random.Random(12); bm = bmesh.new(); nx, nz = 18, 14; g = []
    for i in range(nx + 1):
        row = []
        for j in range(nz + 1): u, v = i / nx * 2 - 1, j / nz * 2 - 1; r = math.hypot(u, v); p = Vector((u * 2, v * 2, 5)); h = max(0, 1 - r ** 1.6 * (1 + .22 * noise.noise(p))) ** .9; row.append(bm.verts.new(P((HEAP[0] + u * .45, -.012 + .205 * h * (1 + .22 * noise.noise(p * 2.2)) + .014 * noise.noise(p * 5) * (h > .02), HEAP[2] + v * .35))))
        g.append(row)
    for i in range(nx):
        for j in range(nz):
            f = (g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1])
            if max(v.co.z for v in f) > -.008: bm.faces.new(f)
    facing(finish(bm, 'Dug', 'earth', True, .7), (0, 1, 0))
    for k in range(26): a, r = q.uniform(0, math.tau), q.uniform(.1, .98) ** .7; h = max(0, 1 - r ** 1.6); chunk('Clod', (HEAP[0] + math.cos(a) * r * .43, .19 * h + .008, HEAP[2] + math.sin(a) * r * .33), q.uniform(.014, .036), q.choice(('earth', 'earth', 'earthdark', 'old')), q.random(), .8, 9)


# ---- in the hand
def bowl(k, dy=0.):
    """The spoon's bowl as rows of points: k 1 outside, .93 inside; the rim is an egg, wider towards the handle."""
    rows = []
    for d in (0., .28, .52, .74, .90, 1.):
        row = []
        for i in range(18): t = math.tau * i / 18; c, s = math.cos(t), math.sin(t); w = .052 * (1 - .10 * c); row.append((s * w * d * k, -.030 * (1 - d ** 2.1) * k + dy + .004 * max(0, c) * d, .167 + c * .072 * d * k))
        rows.append(row)
    return rows
def trowel():
    out, in_ = bowl(1.), bowl(.94, .0022); ob = skin('Bowl', out + in_[::-1], 'spoontin'); q = random.Random(6)
    for v in ob.data.vertices: v.co += noise.noise_vector(v.co * 30) * .0011
    path = [(0, .004, .100), (0, .012, .080), (0, .013, .050), (0, .008, .020), (0, .003, -.005)]
    for a, b, wa, wb in zip(path, path[1:], (.030, .017, .013, .012), (.017, .013, .012, .012)): bar_ = [[(sx_ * w_, p[1] + sy_ * .0034, p[2]) for sx_, sy_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for p, w_ in ((a, wa), (b, wb))]; skin('Shank', bar_, 'spoontin', True, True)
    rod('Grip', (0, 0, .012), (0, 0, -.108), .0145, 'pale', 10, .0170); rod('Knob', (0, 0, -.106), (0, 0, -.120), .0185, 'pale', 10, .012)
    for z in [-.004 - i * .0062 for i in range(8)]: ring('Bound', (0, 0, z), .0152, .0034, 'twine', (0, .10 * q.uniform(-1, 1), 1), 20)
    tube('Loose', [(.014, .004, -.045), (.022, -.004, -.055), (.021, -.020, -.060), (.026, -.034, -.056)], .0024, 'twine', 5)
m = Mat('SpoonTin'); n_ = m.noise(11, 7); worn = m.node('ShaderNodeNewGeometry').outputs['Pointiness']; c_ = m.mix(m.ramp(n_, [(.34, (.30, .29, .275)), (.62, (.60, .585, .55))]), m.ramp(m.noise(42, 5), [(.45, (1, 1, 1)), (.74, (.58, .47, .37))]), .75, 'MULTIPLY'); M['spoontin'] = m.done(m.mix(c_, m.ramp(worn, [(.44, (.55,) * 3), (.50, (1,) * 3), (.55, (1.45,) * 3)]), .7, 'MULTIPLY'), .36, .4, n_, .10, .002)
def scoop():
    q = random.Random(9); rows = []
    for d in (1., .86, .62, .34, .02): rows.append([(math.sin(t) * .046 * d * (1 + .07 * noise.noise(Vector((math.cos(t) * 2, math.sin(t) * 2, d * 3)))), -.004 + .034 * (1 - d ** 2) + .005 * noise.noise(Vector((math.cos(t) * 3 * d, math.sin(t) * 3 * d, 7))), .167 + math.cos(t) * .064 * d) for t in [math.tau * i / 16 for i in range(16)]])
    skin('Mound', rows, 'handearth', True, False, (0, 1, 0))
    for k in range(12): a, r = q.uniform(0, math.tau), q.uniform(0, .85); chunk('Bit', (math.sin(a) * r * .040, .026 * (1 - r ** 2) + .002, .167 + math.cos(a) * r * .055), q.uniform(.004, .0105), q.choice(('handearth', 'handearth', 'old')), q.random(), .85, 8)
m = Mat('HandEarth'); t_ = m.nt.nodes.new('ShaderNodeTexImage'); t_.image = EARTH; t_.projection = 'BOX'; t_.projection_blend = .3; m.nt.links.new(m.at((2.6,) * 3), t_.inputs['Vector']); M['handearth'] = m.done(m.mix(t_.outputs[0], (1.35, 1.28, 1.2), 1., 'MULTIPLY'), .95, 0, m.node('ShaderNodeRGBToBW', Color=t_.outputs[0]).outputs[0], .6, .004)


cut_wall()
part('Escape.rim', 'EscapeRoom', rim, (-8, 0, ZM), fine=1.25); part('Escape.tunnel', 'EscapeRoom', tunnel, (0, 0, 0)); part('Escape.den', 'EscapeDen', den, (0, 0, 0)); part('Escape.roof', 'EscapeDen', roof, ROOF)
part('Escape.stone', 'EscapeStone', stone, STONE); part('Escape.board', 'EscapeBoard', board_, BOARD); part('Escape.heap', 'EscapeBoard', heap, HEAP, fine=.9)
part('Prop.Trowel', 'EscapeThings', trowel, away=(0, 0, 0)); part('Prop.Scoop', 'EscapeThings', scoop, away=(.6, 0, 0)); SIZES = dict(EscapeStone=512, EscapeBoard=1024, EscapeThings=512)
lamp('POINT', (-6.75, 1.55, -.55), (1., .66, .38), 30, .35)                                       # nobody hangs a lamp here: but one must see what one digs at
lamp('POINT', (-9.22, .66, -1.10), (1., .58, .25), 2.6, .02); lamp('POINT', (-13.2, 1.20, ZM), (.38, .60, 1.), 9., .5); lamp('POINT', (-14.0, 1.10, -1.5), (.34, .56, 1.), 3., .4)
STANDS = dict(EscapeRoom=('Escape.rim', 'Escape.tunnel', 'Escape.den', 'Escape.roof'), EscapeDen=('Escape.rim', 'Escape.tunnel', 'Escape.den', 'Escape.roof'), EscapeStone=('Escape.rim', 'Escape.stone'), EscapeBoard=('Escape.rim', 'Escape.heap', 'Escape.board'))
def BEFORE(sheet_, final):
    if sheet_ == 'EscapeThings': alone(['Prop.Trowel', 'Prop.Scoop']); return
    for n, p in PARTS.items():
        for o in p['obs']: o.hide_render = n not in STANDS[sheet_]
    for o in final: o.hide_render = o.name not in STANDS[sheet_]
def GLOWING():
    before = set(bpy.data.objects); flame(); o = [o for o in bpy.data.objects if o not in before][0]; o.name = o.data.name = 'Escape.flame'; o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    m = bpy.data.materials.new('Glow.flame'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (1., .62, .22, 1); o.data.materials.clear(); o.data.materials.append(m)
    me = bpy.data.meshes.new('Escape.earth'); me.from_pydata([P(v) for v in ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1))], [], [(0, 1, 2, 3)]); e = bpy.data.objects.new('Escape.earth', me); scene.collection.objects.link(e); uv = me.uv_layers.new(name='Sheet')
    for l, c in zip(me.loops, ((0, 0), (1, 0), (1, 1), (0, 1))): uv.data[l.index].uv = c
    me.materials.append(painted('EscapeEarth', EARTH)); return [o, e]
if '--show' in argv:
    flame(); hole = int(arg('--hole', '0')); [setattr(o, 'hide_render', True) for n in (('Escape.board',) if '--board' not in argv else ()) + (('Escape.heap',) if not hole else ('Escape.stone',)) for o in PARTS[n]['obs']]
    for k, (n, at_) in enumerate((('Prop.Trowel', -.22), ('Prop.Trowel', .22), ('Prop.Scoop', .22))):
        for o in PARTS[n]['obs']: c = o.copy(); scene.collection.objects.link(c); c.matrix_world = Matrix.Translation(AWAY + P((at_, 0, 30))) @ Matrix.Rotation(.55, 4, 'Z') @ Matrix.Translation(-PARTS[n]['pivot']) @ o.matrix_world
c_ = AWAY + P((0, 0, 30)); VIEWS = dict(props=((c_.x, .42, c_.y - .62), (c_.x, .02, c_.y + .06), 40), hole=((-5.7, 1.45, -.2), (-8., .40, -.72), 24), holenear=((-6.7, .80, -.70), (-8.3, .35, -.75), 22), holefar=((-2.6, 1.6, -5.6), (-8., .5, -.6), 24), crawl=((-8.75, .50, -.75), (-12.5, .52, -.75), 16), back=((-11.3, .55, -.75), (-8.2, .40, -.75), 16), den=((-11.9, .85, .35), (-14.2, .80, -1.6), 14), denup=((-13.9, .55, -1.9), (-12.4, 1.2, .3), 14))
