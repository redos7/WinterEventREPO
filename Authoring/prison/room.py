"""The prison mine in Blender: Blender -b --factory-startup -P Authoring/prison/room.py -- [--look DIR [--shots a,b] [--percent 50]] [--bake]

Reads Authoring/prison/layout.json. --look renders pictures, --bake writes Map/Prison.glb. Blender axes: X = map x, Y = map z,
Z = map y; everything is relative to the mine's centre. --low builds the lighter meshes the bake uses.
--dig mine|deep builds the cart, rails, shelf and finds or the four walls into this room (dig.py) and bakes them into files of their own.
"""
import bmesh, bpy, json, math, pathlib, random, sys
from mathutils import Matrix, Vector, noise
from mathutils.geometry import delaunay_2d_cdt, intersect_point_tri_2d

ROOT = pathlib.Path(__file__).resolve().parents[2]
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def arg(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default
L = json.loads((ROOT / 'Authoring/prison/layout.json').read_text())
X, Z = L['half']; H = L['height']
rnd = random.Random(7)
LOW = '--bake' in argv or '--low' in argv or '--dig' in argv

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.use_denoising = True
scene.view_settings.view_transform = 'Standard'
prefs = bpy.context.preferences.addons['cycles'].preferences
try:
    prefs.compute_device_type = 'METAL'; prefs.get_devices()
    for d in prefs.devices: d.use = True
    scene.cycles.device = 'GPU'
except Exception as e:
    print('GPU unavailable:', e)
scene.world = bpy.data.worlds.new('Dark'); scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs[0].default_value = (.030, .044, .075, 1)


def P(p): return Vector((p[0], p[2], p[1]))


# ---- materials
class Mat:
    def __init__(self, name):
        self.m = bpy.data.materials.new(name); self.m.use_nodes = True
        self.nt = self.m.node_tree; self.b = self.nt.nodes['Principled BSDF']
    def node(self, kind, **inputs):
        n = self.nt.nodes.new(kind)
        for k, v in inputs.items():
            s = n.inputs[k.replace('_', ' ')]
            if hasattr(v, 'node'): self.nt.links.new(v, s)
            else: s.default_value = v
        return n
    def at(self, scale=(1, 1, 1)):
        return self.node('ShaderNodeMapping', Vector=self.node('ShaderNodeTexCoord').outputs['Object'], Scale=scale).outputs[0]
    def noise(self, scale, detail=6., rough=.6, stretch=(1, 1, 1)):
        return self.node('ShaderNodeTexNoise', Vector=self.at(stretch), Scale=scale, Detail=detail, Roughness=rough).outputs[0]
    def cells(self, scale, out='Color'):
        return self.node('ShaderNodeTexVoronoi', Vector=self.at(), Scale=scale).outputs[out]
    def ramp(self, fac, stops):
        r = self.nt.nodes.new('ShaderNodeValToRGB'); self.nt.links.new(fac, r.inputs[0]); el = r.color_ramp.elements
        el[0].position, el[0].color = stops[0][0], (*stops[0][1], 1); el[1].position, el[1].color = stops[-1][0], (*stops[-1][1], 1)
        for p, c in stops[1:-1]: el.new(p).color = (*c, 1)
        return r.outputs[0]
    def mix(self, a, b, fac, mode='MIX'):
        n = self.nt.nodes.new('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = mode
        for s, v in ((n.inputs[6], a), (n.inputs[7], b), (n.inputs[0], fac)):
            if hasattr(v, 'node'): self.nt.links.new(v, s)
            else: s.default_value = (*v, 1) if isinstance(v, tuple) else v
        return n.outputs[2]
    def done(self, colour, rough=.7, metal=0., height=None, strength=.4, distance=.03, coat=0.):
        for k, v in (('Base Color', colour), ('Roughness', rough), ('Metallic', metal), ('Coat Weight', coat)):
            if hasattr(v, 'node'): self.nt.links.new(v, self.b.inputs[k])
            else: self.b.inputs[k].default_value = (*v, 1) if isinstance(v, tuple) else v
        if height is not None:
            self.nt.links.new(self.node('ShaderNodeBump', Height=height, Strength=strength, Distance=distance).outputs[0], self.b.inputs['Normal'])
        return self.m
    def glow(self, colour, power):
        self.b.inputs['Emission Color'].default_value = (*colour, 1); self.b.inputs['Emission Strength'].default_value = power
        return self.m


def rock():
    m = Mat('Rock'); n = m.noise(.9, 9, .65); layer = m.noise(.8, 6, .7, (.8, .8, 1.7)); fine = m.noise(9, 9, .75)
    c = m.ramp(n, [(.3, (.10, .10, .112)), (.52, (.21, .20, .20)), (.75, (.34, .315, .285))])
    c = m.mix(c, m.ramp(layer, [(.36, (.50, .53, .60)), (.62, (1.2, 1.12, 1.04))]), .8, 'MULTIPLY')
    c = m.mix(c, m.ramp(m.noise(2.1, 4), [(.52, (1, 1, 1)), (.72, (.45, .46, .50))]), .8, 'MULTIPLY')
    c = m.mix(c, m.ramp(fine, [(.35, (.42, .42, .45)), (.68, (1.5, 1.46, 1.40))]), .85, 'MULTIPLY'); worn = m.node('ShaderNodeNewGeometry').outputs['Pointiness']
    c = m.mix(c, m.ramp(worn, [(.44, (.35, .35, .38)), (.50, (1, 1, 1)), (.56, (1.7, 1.65, 1.55))]), .9, 'MULTIPLY')
    return m.done(c, .86, 0, m.mix(fine, m.noise(34, 6, .8), .4), .9, .06)
def coal(name='Coal', lift=1.35):
    m = Mat(name); cell = m.cells(7.); fine = m.noise(16, 6, .65)
    c = m.ramp(cell, [(.15, (.010 * lift, .011 * lift, .014 * lift)), (.6, (.022 * lift, .024 * lift, .031 * lift)), (.95, (.05 * lift, .055 * lift, .072 * lift))])
    return m.done(c, m.ramp(cell, [(.2, (.16,) * 3), (.7, (.42,) * 3)]), .12, fine, .35, .015, .5)
def dirt():
    m = Mat('Floor'); n = m.noise(.8, 8, .7); fine = m.noise(24, 7, .75)
    c = m.ramp(n, [(.32, (.055, .054, .060)), (.5, (.125, .113, .104)), (.72, (.23, .195, .162))])
    xyz = m.node('ShaderNodeSeparateXYZ', Vector=m.at()); near = m.node('ShaderNodeMapRange', Value=xyz.outputs[1], From_Min=1.5, From_Max=6.6)
    soot = m.mix(near.outputs[0], (0, 0, 0), m.ramp(m.noise(1.6, 8, .75), [(.42, (0,) * 3), (.58, (1,) * 3)])); c = m.mix(c, (.028, .028, .033), soot)
    return m.done(m.mix(c, m.ramp(fine, [(.4, (.55,) * 3), (.68, (1.35,) * 3)]), .8, 'MULTIPLY'), .93, 0, fine, .8, .04)
def timber(name, a, b, c, axis=2):
    m = Mat(name + 'XYZ'[axis]); g = m.noise(4., 9, .7, tuple(.55 if i == axis else 9 for i in range(3))); wear = m.noise(2.2, 5)
    col = m.mix(m.ramp(g, [(.3, a), (.52, b), (.74, c)]), m.ramp(wear, [(.4, (.55, .53, .5)), (.65, (1.1, 1.08, 1.05))]), .8, 'MULTIPLY')
    return m.done(col, .8, 0, g, .5, .02)
def iron(name, dark, rust, amount):
    m = Mat(name); n = m.noise(5, 8, .7); f = m.noise(40, 4)
    return m.done(m.mix(dark, rust, m.ramp(n, [(.5 - amount, (0,) * 3), (.72 - amount * .5, (1,) * 3)])), m.ramp(n, [(.4, (.42,) * 3), (.65, (.85,) * 3)]), .75, f, .25, .006)
def grained(key, *colours):
    for i in range(3): WOOD[key + 'xyz'[i]] = timber(key, *colours, i)
    return WOOD[key + 'z']
WOOD = {}
def snow():
    m = Mat('Snow'); n = m.noise(5, 6); f = m.noise(60, 4)
    return m.done(m.ramp(n, [(.35, (.36, .42, .52)), (.65, (.55, .61, .70))]), .75, 0, f, .5, .02)
def ice():
    m = Mat('Ice'); m.done((.62, .76, .92), .12, 0, None, coat=.6); return m.glow((.35, .5, .8), .12)
def slate():
    m = Mat('Slate'); n = m.noise(2.4, 8, .7, (1, 1, 2.2)); return m.done(m.ramp(n, [(.35, (.028, .032, .038)), (.68, (.062, .068, .078))]), .75, 0, m.noise(30, 5), .3, .01)
def flat(name, c, rough=.7, metal=0.): return Mat(name).done(c, rough, metal)
def light(name, c, power): m = Mat(name); m.done(c, .5); return m.glow(c, power)

M = dict(rock=rock(), coal=coal('Coal', .8), lump=coal('Lump', 1.15), slate=slate(), dirt=dirt(),
         timber=grained('timber', (.075, .044, .024), (.19, .115, .062), (.34, .22, .125)), pale=grained('pale', (.13, .085, .045), (.27, .18, .10), (.42, .30, .18)),
         iron=iron('Iron', (.12, .125, .14), (.26, .10, .04), .06), rust=iron('Rust', (.09, .07, .06), (.27, .095, .032), .2),
         steel=flat('Steel', (.42, .44, .48), .28, .95), brass=flat('Brass', (.62, .40, .13), .3, .95), snow=snow(),
         straw=timber('Straw', (.34, .23, .07), (.55, .40, .14), (.72, .56, .24)), cloth=Mat('Blanket').done((.20, .035, .035), .95),
         sack=flat('Sack', (.30, .235, .15), .95), white=flat('Chalk', (.78, .77, .72), .9), gold=flat('Gold', (1., .63, .16), .22, 1.),
         cheese=flat('Cheese', (.85, .55, .10), .6), ember=light('Ember', (1., .27, .04), 14.), flame=light('Flame', (1., .62, .22), 40.), spark=light('Spark', (1., .50, .13), 11.),
         glass=light('LampGlass', (1., .60, .24), 9.), ice=ice(), fir=flat('Fir', (.06, .19, .085), .8), steel2=iron('Tin', (.30, .31, .33), (.24, .13, .07), .0),
         red=light('BulbRed', (1., .10, .05), 5.), green=light('BulbGreen', (.10, 1., .20), 2.5), gold2=light('BulbGold', (1., .62, .16), 5.), blue=light('BulbBlue', (.15, .40, 1.), 5.),
         sky=light('Moonlit', (.45, .62, 1.), 3.2), wax=flat('Wax', (.80, .74, .60), .5))


# ---- shapes
def along(mat, size):
    return WOOD[mat + 'xyz'[max(range(3), key=lambda i: abs(size[i]))]] if mat in ('timber', 'pale') else mat
def finish(bm, name, mat, smooth=False, angle=.6):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob); me.materials.append(M[mat] if isinstance(mat, str) else mat)
    if smooth:
        me.shade_smooth(); me.set_sharp_from_angle(angle=angle)
    return ob
def block(name, lo, hi, mat, bevel=.012, turn=None, rough=0.):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.)
    a, b = P(lo), P(hi); c = (a + b) / 2; s = b - a
    for v in bm.verts: v.co = Vector([v.co[i] * s[i] for i in range(3)])
    if rough:
        bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=(2 if max(abs(q) for q in s) > .9 else 1) if LOW else 5, use_grid_fill=True)
        for v in bm.verts: v.co += noise.noise_vector((v.co + c) * 2.3) * rough
    elif bevel: bmesh.ops.bevel(bm, geom=bm.edges, offset=min(bevel, min(abs(q) for q in s) * .3), segments=1 if LOW else 2, affect='EDGES')
    for v in bm.verts: v.co = (turn @ v.co if turn else v.co) + c
    return finish(bm, name, along(mat, turn @ s if turn else s), True)
def rod(name, a, b, r, mat, n=12, r2=None):
    a, b = P(a), P(b); bm = bmesh.new()
    if LOW: n = min(n, 3 if name == 'Hay' else 7 if r < .03 else 10 if r < .1 else 16)
    bmesh.ops.create_cone(bm, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=(b - a).length)
    m = Matrix.Translation((a + b) / 2) @ (b - a).to_track_quat('Z', 'Y').to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts); return finish(bm, name, along(mat, b - a), True)
def ring(name, at, R, r, mat, axis=(0, 1, 0), n=28):
    w = 8
    if LOW: n, w = max(7, n // 2), 4 if r < .02 else 6
    at, axis = P(at), P(axis).normalized(); q = axis.to_track_quat('Z', 'Y'); bm = bmesh.new(); rows = []
    for i in range(n):
        u = math.tau * i / n
        rows.append([bm.verts.new(at + q @ Vector(((R + r * math.cos(v)) * math.cos(u), (R + r * math.cos(v)) * math.sin(u), r * math.sin(v)))) for v in [math.tau * j / w for j in range(w)]])
    for i in range(n):
        for j in range(w): bm.faces.new((rows[i][j], rows[(i + 1) % n][j], rows[(i + 1) % n][(j + 1) % w], rows[i][(j + 1) % w]))
    return finish(bm, name, mat, True)
def chunk(name, at, r, mat, seed, squash=1., facets=16):
    q = random.Random(seed); bm = bmesh.new()
    if LOW and r < .11: facets = 8
    for _ in range(facets):
        v = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(0, 1))).normalized() * r * q.uniform(.78, 1.08); v.z *= squash
        bm.verts.new(v + P(at))
    out = bmesh.ops.convex_hull(bm, input=bm.verts)
    bmesh.ops.delete(bm, geom=[g for g in out['geom_interior'] if isinstance(g, bmesh.types.BMVert)], context='VERTS')
    if not LOW: bmesh.ops.bevel(bm, geom=bm.edges, offset=r * .035, segments=1, affect='EDGES')
    return finish(bm, name, mat)
def sheet(name, origin, u, v, nu, nv, mat, push, hole=None):
    """A wall of rock: a grid pushed outward (never into the room) by `push(point) -> metres`."""
    if LOW and nu > 20: nu, nv = nu * 2 // 3, nv * 2 // 3
    o, u, v = P(origin), P(u), P(v); out = u.cross(v).normalized(); bm = bmesh.new()
    if out.dot(o + (u + v) / 2 - Vector((0, 0, H / 2))) < 0: out = -out
    g = [[None] * (nv + 1) for _ in range(nu + 1)]
    for i in range(nu + 1):
        for j in range(nv + 1):
            p = o + u * (i / nu) + v * (j / nv); g[i][j] = bm.verts.new(p + out * push(p, i in (0, nu) or j in (0, nv)))
    for i in range(nu):
        for j in range(nv):
            c = o + u * ((i + .5) / nu) + v * ((j + .5) / nv)
            if not (hole and hole(c)): bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
    return finish(bm, name, mat, mat != 'coal', .42)


def crag(size, depth, tilt=.55):
    """Hewn rock: each Voronoi cell is a flat face with its own tilt."""
    def push(p, edge):
        q = p * size + noise.noise_vector(p * size * .8) * .35; near = noise.voronoi(q)[1][0]
        face = noise.noise(near * 3.1) * .5 + .5; lean = (q - near).dot(noise.noise_vector(near * 7.3)) * tilt
        return depth * max(0, .25 + .45 * face + lean + .07 * noise.noise(p * 5))
    return push


def within(p, poly):
    odd = False
    for (ax, ay), (bx, by) in zip(poly, poly[1:] + poly[:1]):
        if (ay > p[1]) != (by > p[1]) and p[0] < (bx - ax) * (p[1] - ay) / (by - ay) + ax: odd = not odd
    return odd
def hewn(name, origin, u, v, depth, cell=.75, gap=None, cuts=3, mat='rock', angle=.30):
    """Rock cut by hand: large flat faces over scattered points, pushed out of the room; `gap` is an opening, in metres along u and v."""
    o, u, v = P(origin), P(u), P(v); lu, lv = u.length, v.length; u, v = u / lu, v / lv; out = u.cross(v)
    if out.dot(o + u * lu / 2 + v * lv / 2 - Vector((0, 0, H / 2))) < 0: out = -out
    q = random.Random(name); gap = gap or []; pts = [Vector(g) for g in gap]; edges = [(i, (i + 1) % len(gap)) for i in range(len(gap))]; nu, nv = max(1, round(lu / cell)), max(1, round(lv / cell))
    for i in range(nu + 1):
        for j in range(nv + 1):
            a = i / nu * lu + (q.uniform(-.38, .38) * cell if 0 < i < nu else 0); b = j / nv * lv + (q.uniform(-.38, .38) * cell if 0 < j < nv else 0)
            if not gap or not (within((a, b), gap) or min((Vector((a, b)) - Vector(g)).length for g in gap) < .34 * cell): pts.append(Vector((a, b)))
    co, _, tris, *_ = delaunay_2d_cdt(pts, edges, [], 0, 1e-5); bm = bmesh.new(); vs = []
    for i, c in enumerate(co): vs.append(bm.verts.new(o + u * c.x + v * c.y + out * (depth * (.12 if i < len(gap) else q.uniform(.05, 1)))))
    for t in tris:
        c = sum((co[i] for i in t), Vector((0, 0))) / 3
        if not (gap and within(c, gap)): bm.faces.new([vs[i] for i in t])
    if cuts: bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=(1 if name in ('Ceiling', 'Back') or name.startswith('Niche') else 2) if LOW else cuts, use_grid_fill=True)
    for w in bm.verts: w.co += out * (.045 * noise.noise(w.co * 2.1) + .03 * noise.noise(w.co * 6.3))
    return finish(bm, name, mat, True, angle)
arc = lambda c, h, R, n=20, a0=0., a1=math.tau: [(c + math.cos(a0 + (a1 - a0) * i / n) * R, h + math.sin(a0 + (a1 - a0) * i / n) * R) for i in range(n + (a1 - a0 < 6))]

# ---- the mine
sx, _, sz = L['shaft']; hole = lambda c: math.hypot(c.x - sx, c.y - sz) < .95
sheet('Floor', (-X - .4, 0, -Z - .4), (2 * X + .8, 0, 0), (0, 0, 2 * Z + .8), 100, 90, 'dirt', lambda p, e: .035 * (noise.noise(p * 1.4) * .5 + .5) + .012 * noise.noise(p * 7))
hewn('Ceiling', (-X - .9, H, -Z - .9), (2 * X + 1.8, 0, 0), (0, 0, 2 * Z + 1.8), .7, .8, arc(sx + X + .9, sz + Z + .9, .98))
hewn('Left', (-X, -.1, -Z - .4), (0, 0, 2 * Z + .8), (0, H + 1, 0), .5, .75)
ty0 = L['tunnel'][2]; hewn('Right', (X, -.1, -Z - .4), (0, 0, 2 * Z + .8), (0, H + 1, 0), .5, .75, [(ty0 + Z + 1.22, .02)] + arc(ty0 + Z + .4, .85, .82, 12, 0, math.pi) + [(ty0 + Z - .42, .02)])
hewn('Back', (-X - .6, -.1, -Z), (2 * X + 1.2, 0, 0), (0, H + 1, 0), .45, .75)
hewn('Face', (-X - .4, -.1, L['face_z'] + .22), (2 * X + .8, 0, 0), (0, H + 1, 0), .34, .27, None, 0, 'coal', .02)
# The coal face itself: broad slabs of coal between the props, broken up round each place to dig.
for i, f in enumerate(L['faces']):
    x, y, z = f['at']
    for k in range(44):
        a, d = rnd.uniform(0, math.tau), rnd.uniform(0, 1) ** .6; r = rnd.uniform(.10, .30) * (1.15 - .45 * d)
        chunk(f'Seam{i}_{0 if d < .42 else 1 if d < .7 else 2}', (x + math.cos(a) * d * .86, max(.05, y + math.sin(a) * d * 1.15), z + .30 - (1 - d) * .20 + rnd.uniform(-.04, .06)), r, 'lump' if d < .5 else 'coal', rnd.random())
for k in range(130):
    x = rnd.uniform(-7.8, 7.8); z = L['face_z'] - abs(rnd.gauss(0, .33)); chunk('Spill', (x, .015, z), rnd.uniform(.025, .10), 'coal', rnd.random(), .8, 11)
for k in range(150):
    x, z = rnd.uniform(-7.7, 5.0), rnd.uniform(-4, 6.2); chunk('Crumb', (x, .008, z), rnd.uniform(.01, .032), 'coal', rnd.random(), .8, 9)
# Timber: posts against the face, beams down the room, lagging boards over them.
for x in L['posts']:
    z = L['face_z'] - .36
    for zz in (z, 1.7, L['bars_z'] + .25):
        if zz == z: block('Post', (x - .13, 0, zz - .13), (x + .13, H - .35, zz + .13), 'timber', rough=.018)
    block('Beam', (x - .15, H - .42, -Z + .1), (x + .15, H - .10, L['face_z'] + .2), 'timber', rough=.022)
    q = Matrix.Rotation(math.radians(45), 3, 'X'); block('Brace', (x - .07, H - 1.15, z - .85), (x + .07, H - .98, z + .15), 'timber', turn=q.inverted())
for z in [-6.2, -4.6, -2.9, -1.3, 3.2, 4.7, 5.9]:
    a = rnd.uniform(-7.9, -6.5); b = rnd.uniform(6.2, 7.9); block('Lagging', (a, H - .13, z - .11), (b, H - .07, z + .11), 'pale' if rnd.random() < .3 else 'timber', rough=.012)
# The bars, their rails, the door in them and the hatch.
bz = L['bars_z']; dx, dw = L['door'][0], L['door_width']; hat = L['hatch']
for y in (.10, 2.35, H - .55):
    for a, b in ((-X, dx - dw / 2), (dx + dw / 2, X)) if y < 3 else ((-X, X),):
        block('Rail', (a, y - .045, bz - .03), (b, y + .045, bz + .03), 'iron', .008)
x = -X + .12
while x < X:
    if not (abs(x - dx) < dw / 2 + .03):
        gap = abs(x - hat[0]) < .27
        for lo, hi in (((0, .95), (1.38, H)) if gap else ((0, H),)): rod('Bar', (x, lo, bz), (x, hi, bz), .021, 'iron', 10)
    else: rod('Bar', (x, 2.35, bz), (x, H, bz), .021, 'iron', 10)
    x += .155
for y in (.95, 1.38): block('Hatch', (hat[0] - .32, y - .025, bz - .13), (hat[0] + .32, y + .025, bz + .13), 'rust', .006)
for s in (-1, 1): block('Hatch', (hat[0] + s * .32 - .02, .93, bz - .13), (hat[0] + s * .32 + .02, 1.40, bz + .13), 'rust', .006); block('Jamb', (dx + s * (dw / 2 + .05) - .05, 0, bz - .07), (dx + s * (dw / 2 + .05) + .05, 2.42, bz + .07), 'iron', .01)
door = [block('Door', (dx - dw / 2 + .02, y - .05, bz - .025), (dx + dw / 2 - .02, y + .05, bz + .025), 'rust', .008) for y in (.12, 1.15, 2.22)]
door += [rod('Door', (dx - dw / 2 + .08 + i * .162, .1, bz), (dx - dw / 2 + .08 + i * .162, 2.24, bz), .024, 'iron', 10) for i in range(8)]
door += [block('Door', (dx + dw / 2 - .30, 1.0, bz - .07), (dx + dw / 2 - .04, 1.32, bz + .07), 'rust', .012), rod('Door', (dx + dw / 2 - .17, 1.18, bz + .07), (dx + dw / 2 - .17, 1.18, bz + .09), .032, 'brass')]
# The shaft: a ring of masonry, a grate, the night above and the snow that has come down it.
rows = 7
for j in range(rows):
    for i in range(14):
        a = math.tau * (i + .5 * (j % 2)) / 14; c = Vector((sx + math.cos(a) * 1.06, sz + math.sin(a) * 1.06, H + .02 + j * .30)); q = Matrix.Rotation(a, 3, 'Z')
        block('Shaft', (c.x - .13, c.z - .14, c.y - .225), (c.x + .13, c.z + .14, c.y + .225), 'rock', turn=q, rough=.012)
for i in range(-4, 5):
    w = math.sqrt(max(0, .95 ** 2 - (i * .21) ** 2)); rod('Grate', (sx + i * .21, H + .55, sz - w), (sx + i * .21, H + .55, sz + w), .024, 'iron', 8)
    if i % 2 == 0: rod('Grate', (sx - w, H + .58, sz + i * .21), (sx + w, H + .58, sz + i * .21), .018, 'iron', 8)
ring('Grate', (sx, H + .55, sz), .97, .04, 'rust')
sky = sheet('Sky', (sx - 1.4, H + 2.3, sz - 1.4), (2.8, 0, 0), (0, 0, 2.8), 1, 1, 'sky', lambda p, e: 0)
bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=30 if LOW else 64, y_segments=30 if LOW else 64, size=1.7)
for v in list(bm.verts):
    p = v.co.copy(); d = p.length / (1.12 + .30 * noise.noise(p * 1.3) + .08 * noise.noise(p * 5)); v.co = P((sx + p.x, .19 * (1 - d * d) + .035 * noise.noise(p * 2.2) + .012 * noise.noise(p * 9), sz + p.y))
bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, -.045), plane_no=(0, 0, -1), clear_outer=True)
finish(bm, 'Drift', 'snow', True, 2)
# Bunks, blankets and the tally on the wall.
lo, hi = L['bunk']['lo'], L['bunk']['hi']
for y in (.42, 1.52):
    block('Bunk', (lo[0], y - .05, lo[2]), (hi[0], y + .03, hi[2]), 'timber', rough=.008); block('Straw', (lo[0] + .06, y + .03, lo[2] + .06), (hi[0] - .06, y + .13, hi[2] - .06), 'straw', rough=.03)
    block('Blanket', (lo[0] + .05, y + .11, lo[2] + .7), (hi[0] + .02, y + .19, hi[2] - .08), 'cloth', rough=.035); block('Pillow', (lo[0] + .15, y + .12, lo[2] + .12), (hi[0] - .15, y + .24, lo[2] + .5), 'sack', rough=.03)
for z in (lo[2] + .05, hi[2] - .05):
    for xx in (lo[0] + .05, hi[0] - .05): block('Bunk', (xx - .05, 0, z - .05), (xx + .05, 2.1, z + .05), 'timber', rough=.008)
tx, ty, tz = L['tally']; block('Slate', (tx + .02, ty - .5, tz - .75), (tx + .10, ty + .5, tz + .75), 'slate', .02)
for n in range(3):
    for i in range(5):
        a, b = ((0, .24), (0, 0)) if i < 4 else ((-.03, .20), (.03, 0)); z0 = tz - .55 + n * .40 + i * .055
        rod('Tally', (tx + .105, ty + .05 + a[1], z0 if i < 4 else tz - .59 + n * .40), (tx + .105, ty + .05, z0 if i < 4 else tz - .32 + n * .40), .007, 'white', 6)
for lo, hi in L['crates']:
    block('Crate', lo, hi, 'pale', rough=.004)
    for y in (lo[1] + .04, hi[1] - .04): block('Crate', (lo[0] - .014, y - .04, lo[2] - .014), (hi[0] + .014, y + .04, hi[2] + .014), 'timber', .004)
    for xx in (lo[0], hi[0]):
        for zz in (lo[2], hi[2]): block('Crate', (xx - .045, lo[1], zz - .045), (xx + .045, hi[1], zz + .045), 'timber', .004)
b = L['barrel']; bx0, _, bz0 = b['at']
for y0, y1, r0, r1 in ((0, .30, .26, .31), (.30, .56, .31, .31), (.56, b['h'], .31, .26)): rod('Barrel', (bx0, y0, bz0), (bx0, y1, bz0), r0, 'timber', 22, r1)
for y, r0 in ((.10, .283), (.30, .314), (.56, .314), (.76, .284)): ring('Barrel', (bx0, y, bz0), r0, .012, 'rust')
for i in range(3): block('Spare', (5.65 + i * .16, 0, 3.52), (5.78 + i * .16, 2.3 + .2 * (i % 2), 3.64), 'timber', turn=Matrix.Rotation(math.radians(-7), 3, 'X'), rough=.01)
for i in range(13):
    x = -5.6 + i * .30; block('Plank', (x - .13, 0, 4.15 + rnd.uniform(-.05, .05)), (x + .13, .028 + rnd.uniform(0, .012), 5.35 + rnd.uniform(-.06, .06)), 'pale' if rnd.random() < .5 else 'timber', turn=Matrix.Rotation(rnd.uniform(-.05, .05), 3, 'Z'), rough=.004)
for hx0, n in ((-1.9, 46), (1.9, 60), (5.7, 40), (-5.7, 36), (7.6, 40), (-7.7, 30)):
    for k in range(n): d = abs(rnd.gauss(0, .30)); a = rnd.uniform(0, math.tau); chunk('Heap', (hx0 + math.cos(a) * d * 1.3, max(.02, .26 - d * .5), L['face_z'] - .12 - abs(math.sin(a)) * d * .8), rnd.uniform(.05, .13), 'lump' if rnd.random() < .5 else 'coal', rnd.random(), .85, 12)
# The rack with its picks.
rx, ry, rz = L['rack']
for y in (ry - .45, ry + .42): block('Rack', (-X + .02, y - .07, rz - 1.0), (-X + .17, y + .07, rz + 1.0), 'timber', rough=.008)
def pick(name, at, lean=0., big=1.):
    x, y, z = at; q = Matrix.Rotation(lean, 4, 'X'); parts = [rod(name, (0, -.48, 0), (0, .44, 0), .019, 'pale', 10, .023)]
    for s in (-1, 1):
        a = (0, .42, 0); b = (0, .395, s * .17); c = (0, .30, s * .335); parts += [rod(name, a, b, .030 * big, 'steel', 8, .027 * big), rod(name, b, c, .027 * big, 'steel', 8, .004)]
    parts.append(block(name, (-.034, .37, -.045), (.034, .47, .045), 'iron', .008))
    for p in parts: p.matrix_world = Matrix.Translation(P(at)) @ q
    return parts
def lamp_shape(x, y, z, k=1.):
    ring('HandLamp', (x, y - .03 * k, z), .05 * k, .007 * k, 'iron', (1, 0, 0))
    for d0, d1, r0, r1 in ((.08, .11, .075, .03), (.31, .34, .085, .085)): rod('HandLamp', (x, y - d1 * k, z), (x, y - d0 * k, z), r0 * k, 'brass', 14, r1 * k)
    rod('LanternGlass2', (x, y - .31 * k, z), (x, y - .11 * k, z), .055 * k, 'glass', 14)
    for i in range(4): a = math.tau * i / 4 + .4; rod('HandLamp', (x + math.cos(a) * .072 * k, y - .32 * k, z + math.sin(a) * .072 * k), (x + math.cos(a) * .066 * k, y - .10 * k, z + math.sin(a) * .066 * k), .006 * k, 'brass', 6)
for i in range(3): pick('Pick', (rx + .10, ry, rz - .74 + i * .74), .10 * (i - 1), 1.3)
# Hopper, its lever, the chute through the bars, rails and the cart below it.
hx, _, hz = L['hopper']['at']; w, h, d = L['hopper']['size']
for lo, hi in (((-w / 2, 0, -d / 2), (-w / 2 + .06, h, d / 2)), ((w / 2 - .06, 0, -d / 2), (w / 2, h, d / 2)), ((-w / 2, 0, d / 2 - .06), (w / 2, h, d / 2)), ((-w / 2, 0, -d / 2), (w / 2, h, -d / 2 + .06))):
    block('Hopper', (hx + lo[0], lo[1] + .04, hz + lo[2]), (hx + hi[0], hi[1], hz + hi[2]), 'timber', rough=.008)
for y in (.16, h - .10):
    for s in (-1, 1):
        block('Band', (hx + s * (w / 2 + .004) - .008, y - .045, hz - d / 2 - .012), (hx + s * (w / 2 + .004) + .008, y + .045, hz + d / 2 + .012), 'rust', .003)
        block('Band', (hx - w / 2 - .012, y - .045, hz + s * (d / 2 + .004) - .008), (hx + w / 2 + .012, y + .045, hz + s * (d / 2 + .004) + .008), 'rust', .003)
for s in (0, 1): block(f'Flap{s}', (hx + (s - 1) * (w / 2 - .055), .27, hz - d / 2 + .06), (hx + s * (w / 2 - .055), .31, hz + d / 2 - .06), 'iron', .004)
for i in range(30): k = i // 5; chunk(f'Pile{k}', (hx + rnd.uniform(-.5, .5), .36 + k * .085 + rnd.uniform(0, .06), hz + rnd.uniform(-.5, .5)), rnd.uniform(.12, .19), 'lump', rnd.random())
cx, _, cz = L['cart']
for s in (-1, 1): block('Chute', (hx + s * .42 - .02, .55, bz - .45), (hx + s * .42 + .02, .95, bz + .25), 'rust', .005)
block('Chute', (hx - .42, .60, bz - .45), (hx + .42, .63, bz + .25), 'rust', .005, Matrix.Rotation(math.radians(16), 3, 'X'))
for s in (-1, 1): block('Track', (-4.4, .035, cz + s * .30 - .025), (X + 1.6, .085, cz + s * .30 + .025), 'rust', .006)
xx = -4.3
while xx < X + 1.5: block('Sleeper', (xx, 0, cz - .48), (xx + .17, .045, cz + .48), 'timber', rough=.008); xx += .62
bm = bmesh.new(); vs = [bm.verts.new(P((cx + sx_ * a, y, cz + sz_ * b))) for y, a, b in ((.30, .42, .27), (.88, .62, .40)) for sx_, sz_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
bm.faces.new(vs[:4])
for i in range(4): bm.faces.new((vs[i], vs[(i + 1) % 4], vs[4 + (i + 1) % 4], vs[4 + i]))
cart = finish(bm, 'Cart', 'rust'); mod = cart.modifiers.new('Thick', 'SOLIDIFY'); mod.thickness = .03
block('Cart', (cx - .5, .22, cz - .2), (cx + .5, .31, cz + .2), 'timber', .01)
for a in (-.32, .32):
    rod('Cart', (cx + a, .20, cz - .36), (cx + a, .20, cz + .36), .022, 'iron')
    for s in (-1, 1): rod('Cart', (cx + a, .20, cz + s * .28), (cx + a, .20, cz + s * .33), .135, 'iron', 20)
for i in range(16): chunk('Cart', (cx + rnd.uniform(-.42, .42), .80 + rnd.uniform(0, .13), cz + rnd.uniform(-.22, .22)), rnd.uniform(.08, .15), 'lump', rnd.random())
lx, ly, lz = L['lever']; block('Lever', (lx - .14, 0, lz - .10), (lx + .14, .52, lz + .10), 'timber', rough=.006); rod('LeverArm', (lx, .45, lz), (lx + .06, 1.22, lz + .30), .022, 'iron'); rod('LeverArm', (lx + .055, 1.14, lz + .27), (lx + .07, 1.34, lz + .345), .036, 'cloth')
ty0 = L['tunnel'][2]
for i in range(9):
    a = math.pi * i / 8; q = Matrix.Rotation(a, 3, 'X'); block('Portal', (X - .20, .78 + math.sin(a) * .93 - .13, ty0 + math.cos(a) * .93 - .17), (X + .12, .78 + math.sin(a) * .93 + .13, ty0 + math.cos(a) * .93 + .17), 'rock', turn=q, rough=.015)
for s in (-1, 1): block('Portal', (X - .20, 0, ty0 + s * .93 - .14), (X + .12, .78, ty0 + s * .93 + .14), 'rock', rough=.02)
sheet('Dark', (X + 1.7, -.1, ty0 - 1.2), (0, 2.4, 0), (0, 0, 2.4), 1, 1, flat('Black', (.002, .002, .003), 1.), lambda p, e: 0)
# The Mouse King's niche: rock front with an opening, straw, a grate, his bed, cheese and a candle.
nx, nl, nh, (n0, n1) = L['cell_x'], L['niche']['low'], L['niche']['high'], L['niche']['z']
top_at = lambda z: nh - .55 * ((z - (n0 + n1) / 2) / ((n1 - n0) / 2)) ** 2
arch = [n0 + (n1 - n0) * i / 14 for i in range(15)]; zb = bz - .1
hewn('CellFront', (nx, -.1, zb), (0, 0, 3.4 - zb), (0, H + .9, 0), .30, .62, [(n0 - zb, nl + .1), (n1 - zb, nl + .1)] + [(z - zb, top_at(z) + .1) for z in reversed(arch)])
hewn('CellSide', (nx, -.1, 3.4), (X - nx + .4, 0, 0), (0, H + .9, 0), -.25, .62)
for i in range(11):
    t = -1 + 2 * (i + .5) / 11; z = (n0 + n1) / 2 + t * (n1 - n0) / 2; y = top_at(z); a = math.atan2(-1.1 * t, (n1 - n0) / 2); w = (n1 - n0) / 22 / max(.6, math.cos(a)) * .98
    block('Arch', (nx - .07, y - .02 - .0, z - w), (nx + .26, y + .24, z + w), 'rock', turn=Matrix.Rotation(a, 3, 'X'), rough=.016)
for s in (-1, 1):
    for i in range(5): y = nl + i * (top_at(n0) - nl + .05) / 5; h = (top_at(n0) - nl + .05) / 5 * .97; e = n1 if s > 0 else n0; w = .20 + .07 * (i % 2); block('Arch', (nx - .06, y, min(e, e + s * w)), (nx + .26, y + h, max(e, e + s * w)), 'rock', rough=.014)
block('Sill', (nx - .13, nl - .16, n0 - .32), (nx + .30, nl + .005, n1 + .32), 'rock', rough=.016)
sheet('NicheFloor', (nx, nl - .02, n0 - .2), (2.6, 0, 0), (0, 0, n1 - n0 + .4), 20, 20, 'rock', lambda p, e: .02 * noise.noise(p * 3))
hewn('NicheBack', (nx + 2.3, nl - .3, n0 - .3), (0, 0, n1 - n0 + .6), (0, nh - nl + .6, 0), .3, .6)
hewn('NicheTop', (nx, nh + .02, n0 - .3), (2.6, 0, 0), (0, 0, n1 - n0 + .6), .2, .6)
hewn('NicheA', (nx + .2, nl - .3, n0 - .05), (2.4, 0, 0), (0, nh - nl + .6, 0), .2, .6); hewn('NicheB', (nx + .2, nl - .3, n1 + .05), (2.4, 0, 0), (0, nh - nl + .6, 0), .2, .6)
for i in range(15):
    z = n0 + .10 + i * (n1 - n0 - .2) / 14; top = nh - .55 * ((z - (n0 + n1) / 2) / ((n1 - n0) / 2)) ** 2
    if abs(z - .1) > .33: rod('CellBar', (nx + .06, nl - .05, z), (nx + .06, top + .1, z), .017, 'iron', 8)
    else: rod('CellBar', (nx + .06, nl - .05, z), (nx + .02 - .10, nl + .34, z + (.13 if z > .1 else -.13)), .017, 'iron', 8); rod('CellBar', (nx - .08, nl + .34, z + (.13 if z > .1 else -.13)), (nx + .06, top + .1, z), .017, 'iron', 8)
for y in (nl + .02, nh - .62): block('CellBar', (nx + .035, y - .025, n0), (nx + .085, y + .025, n1), 'iron', .005)
for k in range(420 if LOW else 900):
    x, z, a = rnd.uniform(nx + .15, nx + 2.2), rnd.uniform(n0 + .1, n1 - .1), rnd.uniform(0, math.pi); l = rnd.uniform(.04, .13)
    rod('Hay', (x - math.cos(a) * l, nl + .01 + rnd.uniform(0, .05), z - math.sin(a) * l), (x + math.cos(a) * l, nl + .015 + rnd.uniform(0, .07), z + math.sin(a) * l), .0022, 'straw', 4)
block('Bed', (nx + 1.45, nl, .55), (nx + 2.05, nl + .13, 1.35), 'pale', .01); block('Bed', (nx + 1.48, nl + .11, .58), (nx + 2.02, nl + .20, 1.32), 'cloth', rough=.02)
bm = bmesh.new(); c = P((nx + .72, nl, -.62)); vs = [Vector(v) for v in ((0, 0, 0), (.30, .08, 0), (.24, -.12, 0), (0, 0, .15), (.30, .08, .15), (.24, -.12, .15))]; vs0 = [c + v for v in vs]; vs = [bm.verts.new(v) for v in vs0]
for f in ((0, 2, 1), (3, 4, 5), (0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)): bm.faces.new([vs[i] for i in f])
cheese = finish(bm, 'Cheese', 'cheese'); bm = bmesh.new()
for k in range(16):
    e = rnd.choice(((vs0[3], vs0[4], vs0[5]), (vs0[0], vs0[1], vs0[4]), (vs0[1], vs0[2], vs0[5]), (vs0[2], vs0[0], vs0[3]))); w = [rnd.random() for _ in e]; at = sum((q * a for q, a in zip(e, w)), Vector()) / sum(w)
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=rnd.uniform(.010, .026), matrix=Matrix.Translation(at))
holes = finish(bm, 'CheeseHoles', 'cheese'); holes.hide_render = True; mod = cheese.modifiers.new('Holes', 'BOOLEAN'); mod.operation = 'DIFFERENCE'; mod.object = holes; mod.solver = 'EXACT'
kx, ky, kz = L['candle']; rod('Candle', (kx, ky, kz), (kx, ky + .16, kz), .032, 'wax'); chunk('Candle', (kx, ky + .01, kz), .07, 'wax', 3, .35); rod('Flame', (kx, ky + .17, kz), (kx, ky + .235, kz), .012, 'flame', 10, .001)
for (x, y, z), top in zip(L['pipes'], (2.9, 3.4, 3.9)):
    rod('Pipe', (x, .35, z), (x, top, z), .058, 'rust', 16)
    for yy in (.35, top): ring('Pipe', (x, yy, z), .052, .022, 'iron')
    for yy in (.8, 2.3): block('Pipe', (x - .03, yy - .035, z - .085), (nx + .2, yy + .035, z + .085), 'iron', .006)
# The guard's corner: stove with its pipe, stool, keys on the wall, a crate.
ox, _, oz = L['stove']; rod('Stove', (ox, .16, oz), (ox, .98, oz), .36, 'iron', 24, .30); ring('Stove', (ox, .98, oz), .30, .03, 'rust'); ring('Stove', (ox, .20, oz), .36, .03, 'rust')
rod('Stove', (ox, .98, oz), (ox, H - .2, oz), .085, 'rust', 16)
for a in (.6, 2.2, 3.8, 5.4): rod('Stove', (ox + math.cos(a) * .27, 0, oz + math.sin(a) * .27), (ox + math.cos(a) * .24, .2, oz + math.sin(a) * .24), .025, 'iron')
block('Ember', (ox + .29, .42, oz - .13), (ox + .335, .62, oz + .13), 'ember', .01)
for i in range(4): rod('Stove', (ox + .345, .40, oz - .10 + i * .066), (ox + .345, .64, oz - .10 + i * .066), .010, 'iron', 8)
rod('Stool', (ox + 1.0, .46, oz - .35), (ox + 1.0, .51, oz - .35), .20, 'pale', 20)
for a in (.4, 2.5, 4.6): rod('Stool', (ox + 1.0 + math.cos(a) * .11, .47, oz - .35 + math.sin(a) * .11), (ox + 1.0 + math.cos(a) * .19, 0, oz - .35 + math.sin(a) * .19), .021, 'timber')
block('KeyBoard', (-4.5, 1.45, -Z + .02), (-3.5, 1.85, -Z + .08), 'pale', .01)
for i in range(4):
    x = -4.36 + i * .24; ring('Keys', (x, 1.58, -Z + .12), .06, .007, 'brass', (0, 0, 1)); rod('Keys', (x, 1.52, -Z + .12), (x, 1.36, -Z + .12), .009, 'brass', 8); block('Keys', (x, 1.36, -Z + .112), (x + .045, 1.41, -Z + .128), 'brass', .002)
# The lantern on its chain.
ax, ay, az = L['lantern']
for i in range(18): ring('Chain', (ax, H - .15 - i * .083, az), .032, .008, 'iron', (1, 0, 0) if i % 2 else (0, 0, 1), 14)
for y in (ay - .30, ay + .02): rod('Lantern', (ax, y, az), (ax, y + .035, az), .13, 'rust', 16, .11)
rod('Lantern', (ax, ay + .05, az), (ax, ay + .15, az), .11, 'rust', 16, .03); rod('LanternGlass', (ax, ay - .26, az), (ax, ay + .02, az), .085, 'glass', 16)
for i in range(6): a = math.tau * i / 6; rod('Lantern', (ax + math.cos(a) * .115, ay - .28, az + math.sin(a) * .115), (ax + math.cos(a) * .115, ay + .03, az + math.sin(a) * .115), .008, 'iron', 6)

for x in L['posts']:
    z = L['face_z'] - .36
    for y in (H - .62, 1.0): block('Strap', (x - .142, y - .045, z - .142), (x + .142, y + .045, z + .142), 'rust', .004)
    for s in (-1, 1): rod('Bolt', (x + s * .06, H - .62, z - .142), (x + s * .06, H - .62, z - .160), .017, 'iron', 6)
for i in range(26):
    a = rnd.uniform(0, math.tau); l = rnd.uniform(.10, .48); c = (sx + math.cos(a) * .95, sz + math.sin(a) * .95); rod('Icicle', (c[0], H + .06, c[1]), (c[0], H + .06 - l, c[1]), .026 * rnd.uniform(.7, 1.3), 'ice', 7, .002)
for i in range(70):
    side = rnd.random() < .5; x, z = (rnd.choice((-7.82, 5.0)) + rnd.uniform(-.1, .12), rnd.uniform(-1.4, 6)) if side else (rnd.uniform(-7.6, 7.4), -6.85 + rnd.uniform(-.05, .15)); chunk('Stone', (x, .02, z), rnd.uniform(.04, .15), 'rock', rnd.random(), .75, 12)
hooks = [-7.6, -5.4, -3.1, -1.7, .9, 3.4, 5.9, 7.8]; bulbs = ('red', 'green', 'gold2', 'blue')
for a, b in zip(hooks, hooks[1:]):
    n = max(4, int((b - a) / .16)); pts = [(a + (b - a) * i / n, 2.42 - .85 * (b - a) * .30 * (1 - (2 * i / n - 1) ** 2) * .55, bz - .075) for i in range(n + 1)]
    for i, (p, q) in enumerate(zip(pts, pts[1:])):
        rod('Wire', p, q, .013, 'fir', 5)
        for k in range(6 if LOW else 12): t = rnd.random(); c = [p[m] + (q[m] - p[m]) * t for m in range(3)]; u = rnd.uniform(0, math.tau); rod('Fir', c, (c[0] + rnd.uniform(-.05, .05), c[1] + math.cos(u) * .062, c[2] + math.sin(u) * .062), .008, 'fir', 3, .002)
        if i % 3 == 1: rod('Bulb' + bulbs[(i // 3) % 4], q, (q[0], q[1] - .055, q[2]), .019, bulbs[(i // 3) % 4], 8, .008)
bx, bzz = 4.72, .9; rod('Bucket', (bx, .01, bzz), (bx, .30, bzz), .125, 'steel2', 20, .165); ring('Bucket', (bx, .30, bzz), .165, .009, 'iron'); chunk('BucketCoal', (bx, .26, bzz), .13, 'lump', 5, .5)

# Open sheets of rock look into the room: a bake and the game both see one side only.
FACING = dict(Floor=(0, 1, 0), Ceiling=(0, -1, 0), Left=(1, 0, 0), Right=(-1, 0, 0), Back=(0, 0, 1), Face=(0, 0, -1), CellFront=(-1, 0, 0), CellSide=(0, 0, 1), NicheFloor=(0, 1, 0),
              NicheBack=(-1, 0, 0), NicheTop=(0, -1, 0), NicheA=(0, 0, 1), NicheB=(0, 0, -1), Drift=(0, 1, 0), Sky=(0, -1, 0), Dark=(-1, 0, 0))
for name, way in FACING.items():
    me = bpy.data.objects[name].data
    if sum((p.normal * p.area for p in me.polygons), Vector()).dot(P(way)) < 0: me.flip_normals()

# ---- light
for o in bpy.data.objects:
    if o.name.startswith(('LanternGlass', 'WallGlass', 'Flame','Ember','Sky')): o.visible_shadow = False
def lamp(kind, at, colour, power, size=.1, to=None, **more):
    d = bpy.data.lights.new('Lamp', kind); d.color = colour; d.energy = power
    if kind == 'AREA': d.size = size
    else: d.shadow_soft_size = size
    for k, v in more.items(): setattr(d, k, v)
    o = bpy.data.objects.new('Lamp', d); scene.collection.objects.link(o); o.location = P(at)
    if to: o.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler()
    return o
lamp('SPOT', (sx + .5, H + 2.1, sz - .6), (.42, .62, 1.), 4200, .30, (sx - .1, 0, sz + .1), spot_size=math.radians(46), spot_blend=.25)
lamp('POINT', (ax, ay - .12, az), (1., .60, .28), 700, .20)
lamp('POINT', (ox + .75, .55, oz + .05), (1., .36, .10), 150, .16)
lamp('POINT', (kx - .05, ky + .30, kz), (1., .60, .26), 34, .04)
lamp('AREA', (-1.5, 2.6, bz - .5), (.55, .68, 1.), 60, 4., (-1.5, 1.2, 6))
lamp('POINT', (3.0, 2.4, -6.2), (1., .58, .27), 150, .10)
rod('WallLamp', (3.0, 2.5, -Z + .05), (3.0, 2.5, -6.25), .015, 'iron'); rod('WallGlass', (3.0, 2.28, -6.2), (3.0, 2.46, -6.2), .055, 'glass', 12); rod('WallLamp', (3.0, 2.46, -6.2), (3.0, 2.54, -6.2), .08, 'rust', 14, .02)


def beam():
    """The moonbeam and falling snow as the game draws them: a soft cone and flakes, for pictures only."""
    m = bpy.data.materials.new('Beam'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); v = nt.nodes.new('ShaderNodeVolumePrincipled'); v.inputs['Color'].default_value = (.7, .82, 1, 1); v.inputs['Density'].default_value = .035; v.inputs['Anisotropy'].default_value = .35
    nt.links.new(v.outputs[0], out.inputs['Volume']); rod('Beam', (sx + .1, .02, sz - .1), (sx + .1, H + .5, sz - .1), 1.35, m, 40, .95)
    for k in range(230):
        a, r = rnd.uniform(0, math.tau), math.sqrt(rnd.random()) * 1.0; s = rnd.uniform(.004, .009); chunk('Flake', (sx + math.cos(a) * r, rnd.uniform(.2, H), sz + math.sin(a) * r), s, 'snow', rnd.random(), 1, 8)


SHOTS = dict(
    room=((-6.2, 2.0, -3.4), (2.0, 1.5, 3.0), 18), guard=((-3.3, 1.5, -1.3), (-4.55, 1.33, -5.0), 28), cell=((4.0, 1.50, .42), (5.7, 1.24, .02), 32),
    hall=((4.4, 1.75, 5.2), (-2.6, 1.45, -4.6), 19), player=((-3.35, 1.62, 4.45), (-2.75, 1.42, 6.6), 20))
if '--look' in argv:
    extra = ROOT / 'Authoring/prison/cast.py'
    if extra.exists() and '--empty' not in argv: exec(compile(extra.read_text(), str(extra), 'exec'))
    beam(); out = pathlib.Path(arg('--look')); out.mkdir(parents=True, exist_ok=True)
    r = scene.render; r.resolution_x, r.resolution_y, r.resolution_percentage = 1920, 1080, int(arg('--percent', '50')); scene.cycles.samples = int(arg('--samples', '64'))
    scene.view_settings.exposure = float(arg('--exposure', '0.6')); cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); scene.collection.objects.link(cam); scene.camera = cam
    for name in arg('--shots', ','.join(SHOTS)).split(','):
        at, to, lens = SHOTS[name]; cam.location = P(at); cam.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; cam.data.clip_start = .03
        r.filepath = str(out / (name + '.png')); bpy.ops.render.render(write_still=True); print('LOOK', name)
if '--dig' in argv:
    extra = ROOT / 'Authoring/prison/dig.py'; exec(compile(extra.read_text(), str(extra), 'exec'))
if '--bake' in argv:
    extra = ROOT / 'Authoring/prison/bake.py'; exec(compile(extra.read_text(), str(extra), 'exec'))
tris = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == 'MESH' for p in o.data.polygons)
print('MINE', len(bpy.data.objects), 'objects', tris, 'triangles')
