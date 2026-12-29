"""Run by dig.py --dig drift: the snowdrift in the courtyard, into Map/PrisonDrift.glb: Drift.whole, Drift.open, Drift.chunk0-3.
Its sheet holds no light of the mine: the snow is nearly white and only darker where the sky does not reach, so that the game's own moon and
lamps light it as they do the Grounds. Pivot of the two drifts: the ground under the middle. The cap follows a ball of radius 1.9 sunk by 0.9."""
import subprocess
if not (KEEP / 'EscapeEarth.png').exists(): subprocess.run([str(next(pathlib.Path(sys.prefix).glob('bin/python3*'))), str(ROOT / 'Authoring/prison/earth.py'), str(KEEP / 'EscapeEarth.png')], check=True)
m = Mat('YardSnow'); n = m.noise(1.6, 7, .6); f = m.noise(26, 6, .7); g = m.noise(120, 3); c = m.mix(m.ramp(n, [(.34, (.70, .76, .86)), (.64, (.90, .93, .98))]), m.ramp(f, [(.35, (.90,) * 3), (.68, (1.05,) * 3)]), .8, 'MULTIPLY'); M['yardsnow'] = m.done(m.mix(c, m.ramp(g, [(.62, (1, 1, 1)), (.72, (1.12, 1.12, 1.12))]), .8, 'MULTIPLY'), .9, 0, m.mix(f, n, .35), .6, .02)
def soiled():
    """Snow with thrown-up earth in it: the nearer the mouth, the more."""
    m = Mat('Soiled'); t = m.nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(str(KEEP / 'EscapeEarth.png')); t.projection = 'BOX'; t.projection_blend = .3; m.nt.links.new(m.at((1 / .8,) * 3), t.inputs['Vector']); e = m.mix(t.outputs[0], (1.25, 1.2, 1.15), 1., 'MULTIPLY')
    n = m.noise(1.6, 7, .6); f = m.noise(26, 6, .7); s_ = m.mix(m.ramp(n, [(.34, (.70, .76, .86)), (.64, (.90, .93, .98))]), m.ramp(f, [(.35, (.90,) * 3), (.68, (1.05,) * 3)]), .8, 'MULTIPLY')
    p = m.node('ShaderNodeSeparateXYZ', Vector=m.at()); r = m.node('ShaderNodeVectorMath'); r.operation = 'LENGTH'; flat_ = m.node('ShaderNodeMapping', Vector=m.at(), Scale=(1, 1, .4)); m.nt.links.new(flat_.outputs[0], r.inputs[0]); a = m.node('ShaderNodeMath'); a.operation = 'MULTIPLY_ADD'; m.nt.links.new(m.noise(3.4, 8, .75), a.inputs[0]); a.inputs[1].default_value = 1.15; m.nt.links.new(r.outputs['Value'], a.inputs[2])
    much = m.node('ShaderNodeMapRange', Value=a.outputs[0], From_Min=1.36, From_Max=1.10).outputs[0]; c = m.mix(s_, e, much); deep = m.node('ShaderNodeMapRange', Value=r.outputs['Value'], From_Min=.44, From_Max=.20).outputs[0]; return m.done(m.mix(c, (.006, .005, .005), deep), .92, 0, m.mix(f, n, .35), .7, .03)
M['soiled'] = soiled()


def polar(name, rings, seg, height, mat, lift=0.):
    """A round piece of ground: `height(x, z, r, a)` over rings of points."""
    bm = bmesh.new(); rows = []; mid = bm.verts.new((0, 0, height(0, 0, 0, 0)))
    for r in rings: rows.append([bm.verts.new((math.cos(a) * r, math.sin(a) * r, height(math.cos(a) * r, math.sin(a) * r, r, a))) for a in [math.tau * i / seg for i in range(seg)]])
    for i in range(seg): bm.faces.new((mid, rows[0][i], rows[0][(i + 1) % seg]))
    for a, b in zip(rows, rows[1:]):
        for i in range(seg): bm.faces.new((a[i], b[i], b[(i + 1) % seg], a[(i + 1) % seg]))
    ob = finish(bm, name, mat, True, 1.1)
    if sum((p.normal for p in ob.data.polygons), Vector()).z < 0: ob.data.flip_normals()
    return ob
soft = lambda t: max(0., min(1., t)) ** 2 * (3 - 2 * max(0., min(1., t)))
LEE = 2.3                                                                                     # the wind comes from the other side: here the snow has settled behind the heap
def skirt(r, a):
    lee = max(0, math.cos(a - LEE)) ** 2; e = 2.02 + .62 * lee + .10 * math.sin(3 * a + .8) + .06 * math.sin(7 * a); return (.17 + .13 * lee) * soft((e - r) / (.75 + .35 * lee)) - .03 * soft((r - e + .12) / .14)
def ripple(x, z): p = Vector((x, z, 0)); return .026 * noise.noise(p * 1.5 + Vector((4, 0, 0))) + .010 * math.sin(9 * (x * .8 + z * .6) + 3 * noise.noise(p * 1.2)) * .6
def whole():
    def h(x, z, r, a):
        ball = math.sqrt(max(0, 1.9 ** 2 - r * r)) - .9 if r < 1.9 else -.9; s_ = skirt(r, a); k = .10; t = max(k - abs(ball - s_), 0) / k; y = max(ball, s_) + t * t * k * .25; crust = .018 * math.sin(13 * y + 2.5 * noise.noise(Vector((x, z, 3)) * 1.3)) * soft((y - .10) / .2) * soft((.95 - y) / .2); dent = -.040 * math.exp(-(((x - .55) / .34) ** 2 + ((z + .75) / .28) ** 2)); return y + ripple(x, z) * 1.25 * soft((2.6 - r) / .5) + crust + dent
    polar('Whole', [.16, .34, .52, .70, .88, 1.05, 1.21, 1.35, 1.47, 1.57, 1.66, 1.76, 1.88, 2.0, 2.14, 2.30, 2.48, 2.72], 48, h, 'yardsnow'); q = random.Random(8)
    for k in range(13): a, r = q.uniform(0, math.tau), q.uniform(1.75, 2.35); x, z = math.cos(a) * r, math.sin(a) * r; lumped('Rolled', (x, max(0, h(x, z, r, a)) + .012, z), q.uniform(.035, .085), q.random(), 'yardsnow', .7)      # lumps that rolled down
    for (x, z, n) in ((-1.28, .62, 6), (1.05, 1.02, 4)):                                       # last summer's grass, a fence board the snow has swallowed
        for _ in range(n): u, w = q.uniform(-.09, .09), q.uniform(-.09, .09); r = math.hypot(x + u, z + w); y = h(x + u, z + w, r, math.atan2(z + w, x + u)); l = q.uniform(.16, .34); t = Vector((q.uniform(-.35, .35), 1, q.uniform(-.35, .35))).normalized() * l; rod('Stalk', (x + u, y - .03, z + w), (x + u + t.x, y + t.y, z + w + t.z), .0055, 'straw', 4, .002)
    y = h(-.95, -1.05, 1.42, math.atan2(-1.05, -.95)); block('Sunk', (-1.02, y - .20, -1.08), (-.90, y + .24, -1.045), 'timber', turn=Matrix.Rotation(.33, 3, 'Y') @ Matrix.Rotation(-.18, 3, 'X'), rough=.006); lumped('OnIt', (-.985, y + .235, -1.075), .060, .77, 'yardsnow', .5)
def opened():
    q = random.Random(33)
    def h(x, z, r, a):
        p = Vector((x, z, 0)); lip = .30 + .11 * noise.noise(Vector((math.cos(a) * 1.7, math.sin(a) * 1.7, 2))) + .07 * noise.noise(Vector((math.cos(a) * 4, math.sin(a) * 4, 5))); w = 1.02 + .12 * noise.noise(Vector((math.cos(a) * 1.5, math.sin(a) * 1.5, 9)))
        if r > w: y = max(skirt(r, a), lip * (1 - soft((r - w) / .85)) ** 1.2)
        else: y = .030 + (lip - .030) * soft((r - .36) / (w - .36)) ** 1.15
        return min(.448, y + (.045 * noise.noise(p * 3.1) + .025 * noise.noise(p * 7)) * soft((r - .30) / .3) * soft((2.1 - r) / .6))
    polar('Open', [.14, .26, .36, .46, .56, .66, .77, .88, .98, 1.08, 1.19, 1.32, 1.47, 1.64, 1.82, 2.0, 2.16, 2.34, 2.54, 2.74], 48, h, 'soiled')
    for k in range(34):                                                                        # slabs of the burst crust round the edge, lumps further out
        a = q.uniform(0, math.tau); far = k > 17; r = q.uniform(1.25, 2.05) if far else q.uniform(.86, 1.14); s_ = q.uniform(.05, .11) if far else q.uniform(.08, .16); x, z = math.cos(a) * r, math.sin(a) * r; y = min(.448 - s_ * .75, h(x, z, r, a)) + s_ * .10; lumped('Slab', (x, y, z), s_, q.random(), 'yardsnow' if q.random() < .8 else 'soiled', .62)
    for k in range(16): a, r = q.uniform(0, math.tau), q.uniform(.55, 1.5); chunk('Dirt', (math.cos(a) * r, h(math.cos(a) * r, math.sin(a) * r, r, a) + .012, math.sin(a) * r), q.uniform(.018, .045), 'soiled', q.random(), .7, 9)
def lumped(name, at, r, seed, mat='yardsnow', squash=.8, fine=1):
    """A lump of packed snow: broken faces, soft edges."""
    q = random.Random(seed); bm = bmesh.new()
    for _ in range(15): v = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(0, 1))).normalized() * q.uniform(.80, 1.06); v.z *= squash; bm.verts.new(v)
    out = bmesh.ops.convex_hull(bm, input=bm.verts); bmesh.ops.delete(bm, geom=[g for g in out['geom_interior'] if isinstance(g, bmesh.types.BMVert)], context='VERTS')
    if fine > 1: bmesh.ops.bevel(bm, geom=bm.edges, offset=.13, segments=1, affect='EDGES'); [setattr(v, 'co', v.co * (1 + .07 * noise.noise(v.co * 2.6 + Vector((seed * 9, 0, 0))))) for v in bm.verts]
    k = r / max(v.co.length for v in bm.verts)
    for v in bm.verts: v.co = v.co * k + P(at)
    return finish(bm, name, mat, True, .9 if fine > 1 else .5)


for i, (n, make) in enumerate((('Drift.whole', whole), ('Drift.open', opened))): part(n, 'Drift', make, away=(i * 7., 0, 0), fine=1.)
for k, r in enumerate((.075, .105, .140, .175)): part(f'Drift.chunk{k}', 'Drift', lambda: lumped('Chunk', (0, 0, 0), r, 50 + k, 'yardsnow', (.8, .66, .85, .7)[k], 2), away=(12. + k, 0, 0), fine=1.3)
SIZES = dict(Drift=1024)
def BEFORE(sheet_, final):
    """The same pale sky from everywhere, nothing else: what is painted is the snow itself and the shade in its hollows."""
    for o in bpy.data.objects:
        if o.type == 'LIGHT' or o.type == 'MESH' and 'part' not in o: o.hide_render = True
    world((.94, .97, 1.), .66); bpy.ops.mesh.primitive_plane_add(size=30, location=AWAY + Vector((5, 0, -.004))); g_ = bpy.context.object; g_.data.materials.append(M['yardsnow'])
VIEWS = dict()
if '--show' in argv:
    c_ = AWAY
    def yard_look():
        for o in bpy.data.objects:
            if o.type == 'LIGHT' or o.type == 'MESH' and 'part' not in o: o.hide_render = True
        world((.10, .16, .30), .55); d = bpy.data.lights.new('Moon', 'SUN'); d.color = (.62, .76, 1.); d.energy = 1.1; d.angle = .03; o = bpy.data.objects.new('Moon', d); scene.collection.objects.link(o); o.rotation_euler = Vector((.55, .5, -.62)).to_track_quat('-Z', 'Y').to_euler()
        d = bpy.data.lights.new('YardLamp', 'POINT'); d.color = (1., .62, .30); d.energy = 260; d.shadow_soft_size = .1; o = bpy.data.objects.new('YardLamp', d); scene.collection.objects.link(o); o.location = c_ + Vector((3.4, 4.2, 2.8)); bpy.ops.mesh.primitive_plane_add(size=60, location=c_ + Vector((5, 0, -.004))); bpy.context.object.data.materials.append(M['yardsnow'])
    yard_look(); y_ = lambda x, h, z: (c_.x + x, h, c_.y + z)
    VIEWS = dict(whole=(y_(1.2, 1.6, -4.6), y_(0, .35, 0), 26), far=(y_(3.5, 1.6, -9.5), y_(0, .5, 0), 40), open=(y_(8.0, 1.6, -4.4), y_(7, .2, 0), 26), opentop=(y_(7.4, 1.7, -2.4), y_(7, .1, 0), 22), chunks=(y_(13.5, .8, -2.0), y_(13.5, .0, 0), 34))
