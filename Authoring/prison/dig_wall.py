"""The four walls of the digging (run inside room.py by dig.py --dig deep): coal, coal with crystals, blue ice with a garland frozen in,
the warm golden heart. The wall is cut into pieces that fit each other. In the middle of each place stands one big quiet block, Seam<i>.0,
whole all round, with an open joint about it; next to it .1, the broken rest .2, the back of the hollow .back, and what shines .glow. Depths d0-d3, a sheet of its own for each."""
TOP = 4.95; NEAR = 6.27                                       # how high the pieces reach, and where the foremost stand
KIND = [dict(cell=.31, gap=.014, mat='dcoal', up=TOP), dict(cell=.33, gap=.014, mat='dcoal1', up=TOP), dict(cell=.44, gap=.010, mat='dice', up=TOP), dict(cell=.35, gap=.014, mat='dgold', up=TOP)]
JOINT = (.030, .030, .024, .040)                              # the open joint round the blocks
HUES = dict(rose=(1., .20, .52), sea=(.16, .62, 1.), mint=(.16, 1., .50)); FACE_HUE = ('rose', 'mint', 'rose', 'sea', 'mint', 'rose', 'sea', 'rose')
BULBS = ((1., .16, .07), (.12, 1., .22), (1., .60, .12), (.20, .46, 1.))


def attribute(m, name, out='Fac'): n = m.nt.nodes.new('ShaderNodeAttribute'); n.attribute_name = name; return n.outputs[out]
def sums(m, op, a, b, c=0.):
    n = m.nt.nodes.new('ShaderNodeMath'); n.operation = op
    for s, v in zip(n.inputs, (a, b, c)):
        if hasattr(v, 'node'): m.nt.links.new(v, s)
        else: s.default_value = v
    return n.outputs[0]
def shining(m, colour, power, spill=1.):
    """Light of its own; what falls on the things round it may be stronger than what the eye sees."""
    for key, v in (('Emission Color', colour), ('Emission Strength', sums(m, 'MULTIPLY', power, sums(m, 'ADD', 1., sums(m, 'MULTIPLY', m.node('ShaderNodeLightPath').outputs['Is Diffuse Ray'], spill - 1.))))):
        if hasattr(v, 'node'): m.nt.links.new(v, m.b.inputs[key])
        else: m.b.inputs[key].default_value = (*v, 1) if isinstance(v, tuple) else v
    return m.m
def rims(m, radius=.011):
    """One on the edges of a stone, nought on its planes: how far a rounded normal turns from the true one."""
    b = m.nt.nodes.new('ShaderNodeBevel'); b.samples = 6; b.inputs['Radius'].default_value = radius; dot = m.nt.nodes.new('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'
    m.nt.links.new(b.outputs[0], dot.inputs[0]); m.nt.links.new(m.node('ShaderNodeNewGeometry').outputs['True Normal'], dot.inputs[1]); return m.ramp(dot.outputs['Value'], [(.80, (1.,) * 3), (.985, (0.,) * 3)])
def quiet_coal(name, dark, light_, rim, fleck=None, deep=False):
    m = Mat(name); n = m.noise(2.2, 4, .5); fine = m.noise(22, 6, .65); c = m.ramp(n, [(.32, dark), (.68, light_)])
    if fleck: c = m.mix(c, fleck, m.ramp(m.node('ShaderNodeTexVoronoi', Vector=m.at(), Scale=52.).outputs['Color'], [(.93, (0,) * 3), (.98, (.6,) * 3)]))
    e = rims(m, .011 if not deep else .02); c = m.mix(c, rim, e)
    if deep: c = m.mix(c, (.10,) * 3, m.ramp(attribute(m, 'heat'), [(.10, (0,) * 3), (.75, (1.,) * 3)]), 'MULTIPLY')                    # blacker towards the bottom of the hollow
    m.done(c, m.mix((.62,) * 3, (.34,) * 3, e), 0, fine, .22, .010); m.b.inputs['Specular IOR Level'].default_value = .30; return m.m
def deep_materials():
    M['dcoal'] = quiet_coal('DigCoal', (.010, .0105, .013), (.021, .022, .026), (.30, .265, .235)); M['dbowl'] = quiet_coal('DigBowl', (.007, .007, .009), (.020, .020, .024), (.15, .135, .12), None, True)
    M['dcoal1'] = quiet_coal('DigCoal1', (.013, .011, .021), (.027, .023, .042), (.23, .20, .30), (.34, .28, .55))
    for name, hue in HUES.items():
        m = Mat('Crystal' + name); heat = attribute(m, 'heat'); n = m.noise(9, 3); m.done(tuple(.10 + .55 * h for h in hue), .16, 0, None, coat=.7)
        glow = m.mix(tuple(h * .55 for h in hue), tuple(.35 + .65 * h for h in hue), heat); M['crystal_' + name] = shining(m, glow, sums(m, 'ADD', sums(m, 'MULTIPLY', heat, .62), sums(m, 'MULTIPLY', n, .38)), 3.2)
    m = Mat('DigIce'); n = m.noise(1.7, 5, .6); fine = m.noise(7, 8, .7, (1, 1, .5)); crackle_ = m.node('ShaderNodeTexVoronoi', Vector=m.at(), Scale=1.15); crackle_.feature = 'DISTANCE_TO_EDGE'; warp = m.nt.nodes.new('ShaderNodeVectorMath'); warp.operation = 'ADD'; m.nt.links.new(m.at(), warp.inputs[0]); m.nt.links.new(m.mix((.5, .5, .5), m.node('ShaderNodeTexNoise', Vector=m.at(), Scale=2.2, Detail=3.).outputs['Color'], .30), warp.inputs[1]); m.nt.links.new(warp.outputs[0], crackle_.inputs['Vector']); rim = attribute(m, 'rim')
    c = m.ramp(n, [(.32, (.020, .080, .18)), (.5, (.055, .20, .38)), (.70, (.20, .45, .66))]); c = m.mix(c, (.80, .92, 1.), m.ramp(crackle_.outputs[0], [(.0, (.50,) * 3), (.012, (.12,) * 3), (.05, (0,) * 3)])); c = m.mix(c, (.72, .86, .96), m.ramp(fine, [(.62, (0,) * 3), (.82, (.34,) * 3)])); c = m.mix(c, (.42, .74, .92), sums(m, 'MULTIPLY', sums(m, 'POWER', rim, 1.5), .50))
    m.done(c, .60, 0, fine, .12, .02, 0.); m.b.inputs['Specular IOR Level'].default_value = .25; at = m.node('ShaderNodeNewGeometry').outputs['Position']; far = m.nt.nodes.new('ShaderNodeVectorMath'); far.operation = 'DISTANCE'; m.nt.links.new(at, far.inputs[0]); m.nt.links.new(attribute(m, 'bulb', 'Vector'), far.inputs[1]); far = far.outputs['Value']
    core = sums(m, 'MULTIPLY', sums(m, 'EXPONENT', sums(m, 'MULTIPLY', sums(m, 'POWER', sums(m, 'DIVIDE', far, .052), 4.), -1.), 0), 1.55); halo = sums(m, 'MULTIPLY', sums(m, 'EXPONENT', sums(m, 'DIVIDE', far, -.085), 0), 1.15); lit = attribute(m, 'heat')
    hue = attribute(m, 'hue', 'Color'); white = m.mix(hue, (1., .93, .80), sums(m, 'MULTIPLY', core, .42)); own = m.mix((.045, .26, .52), white, lit); M['dice'] = shining(m, own, sums(m, 'ADD', sums(m, 'MULTIPLY', sums(m, 'SUBTRACT', 1., lit), sums(m, 'ADD', .05, sums(m, 'MULTIPLY', sums(m, 'POWER', rim, 1.6), .09))), sums(m, 'MULTIPLY', lit, sums(m, 'ADD', sums(m, 'ADD', core, halo), .05))), 5.)
    m = Mat('DigGold'); n = m.noise(2.6, 8, .7); fine = m.noise(15, 6, .7); heat = attribute(m, 'heat'); c = m.ramp(n, [(.30, (.17, .062, .013)), (.46, (.42, .185, .036)), (.60, (.86, .47, .11)), (.74, (1., .74, .30))]); c = m.mix(c, m.ramp(fine, [(.35, (.60, .55, .50)), (.65, (1.3, 1.25, 1.15))]), .8, 'MULTIPLY')
    m.done(c, m.ramp(n, [(.3, (.62,) * 3), (.7, (.50,) * 3)]), .50, fine, .30, .02, 0.); m.b.inputs['Specular IOR Level'].default_value = .25; M['dgold'] = shining(m, (1., .42, .07), sums(m, 'ADD', .02, sums(m, 'MULTIPLY', sums(m, 'POWER', heat, 1.8), 1.15)), 2.)
    m = Mat('DigHeart'); n = m.noise(3.4, 5, .6); m.done((.6, .3, .06), .5); M['dheart'] = shining(m, m.ramp(n, [(.34, (.75, .13, .012)), (.52, (1., .38, .05)), (.72, (1., .56, .12))]), m.ramp(n, [(.34, (.16,) * 3), (.55, (.60,) * 3), (.74, (.92,) * 3)]), 3.)

    m = Mat('DigEmber'); n = m.noise(6., 5, .6); c = m.ramp(n, [(.30, (.20, .062, .010)), (.70, (.50, .20, .034))]); m.done(c, .60, 0, m.noise(15, 6, .7), .12, .01); m.b.inputs['Specular IOR Level'].default_value = .2; g = m.node('ShaderNodeNewGeometry'); far = m.nt.nodes.new('ShaderNodeVectorMath'); far.operation = 'DISTANCE'
    m.nt.links.new(g.outputs['Position'], far.inputs[0]); m.nt.links.new(attribute(m, 'bulb', 'Vector'), far.inputs[1]); far = far.outputs['Value']; turn = m.nt.nodes.new('ShaderNodeVectorMath'); turn.operation = 'DOT_PRODUCT'; m.nt.links.new(g.outputs['True Normal'], turn.inputs[0]); turn.inputs[1].default_value = (-.62, -.42, .66)
    plane = m.node('ShaderNodeMapRange', Value=turn.outputs['Value'], From_Min=.05, From_Max=.86, To_Min=.12, To_Max=1.45).outputs[0]                    # every facet at its own strength, so that its edges stay sharp
    halo = sums(m, 'EXPONENT', sums(m, 'DIVIDE', far, -.085), 0); own = sums(m, 'MULTIPLY', sums(m, 'MULTIPLY', halo, plane), sums(m, 'MULTIPLY', attribute(m, 'heat'), 1.75)); M['dember'] = shining(m, m.mix((1., .20, .008), (1., .60, .12), halo), sums(m, 'ADD', own, .04), 2.)


# ---- pieces that fit
def clipped(poly, p, n):
    """The part of a polygon on the near side of a line through p, n looking outwards."""
    out = []
    for a, b in zip(poly, poly[1:] + poly[:1]):
        da, db = (a - p).dot(n), (b - p).dot(n)
        if da <= 0: out.append(a)
        if (da < 0) != (db < 0) and abs(da - db) > 1e-9: out.append(a.lerp(b, da / (da - db)))
    return out
def cut_up(sites, k):
    gap, up = k['gap'], k['up']
    out = []
    for i, (s, *_) in enumerate(sites):
        poly = [Vector(v) for v in ((-8.05, -.04), (8.05, -.04), (8.05, up), (-8.05, up))]
        for j, (t, *_) in enumerate(sites):
            d = t - s
            if j == i or d.length > 2.6: continue
            pair = {sites[i][1], sites[j][1]}; d_ = d.normalized()
            if 0 in pair and len(pair) == 2 and sites[i][2] == sites[j][2]:                                 # beside a block: its own outline, not half way
                heart, other = (s, t) if sites[i][1] == 0 else (t, s); w = (other - heart).normalized(); wide = 1 / math.hypot(w.x / .405, w.y / .455) * (1.02 + .26 * noise.noise(Vector((other.x * 3.1, other.y * 3.1, 1. + KIND.index(k))))); edge = heart + w * (wide + (-1 if sites[i][1] == 0 else 1) * JOINT[KIND.index(k)] / 2)
                poly = clipped(poly, edge, w if sites[i][1] == 0 else -w)
            else: poly = clipped(poly, s + d / 2 - d_ * (.034 if 3 in pair and (len(pair) == 2 or s.x * t.x < 0) else gap) / 2, d_)
            if len(poly) < 3: break
        out.append(poly)
    return out
def scattered(q, k, seed_gap, gate=()):
    """Middle of each piece: one block at each place, a ring round it, and the rest as it comes."""
    sites = []
    for i, f in enumerate(L['faces']):
        x, y, _ = f['at']; a0 = q.uniform(-.3, .3) + (math.pi / 2 if i % 2 else -math.pi / 2)
        sites.append((Vector((x + q.uniform(-.015, .015), y + q.uniform(-.015, .015))), 0, i)); n = 7
        for j in range(n): a = a0 + math.tau * (j + .5 + q.uniform(-.24, .24)) / n; w = Vector((math.cos(a), math.sin(a))); wide = 1 / math.hypot(w.x / .405, w.y / .455); sites.append((sites[-1 - j][0] + w * (wide + q.uniform(.15, .24)), 1, i))
    sites += [(p, 3 if inside else 2, 3 if p.x < 0 else 4) for p, inside in gate]
    for _ in range(9000):
        p = Vector((q.uniform(-7.95, 7.95), q.uniform(.06, k['up'] - .1))); far = k['cell'] * (1. if p.y < 2.35 else 1.35 if p.y < 3.1 else 1.9)
        if gate and in_heart(p, 1.05): continue
        if all((p - s).length > (far * .92 if kind else .72) for s, kind, _ in sites): sites.append((p, 2, min(range(8), key=lambda i: abs(L['faces'][i]['at'][0] - p.x))))
    return sites
def hull(name, pts, mat, heat=None, smooth=0., keep_back=False, extra=None):
    """The skin over points (map x, y, z); `heat` goes with each point."""
    bm = bmesh.new(); h = bm.verts.layers.float.new('heat'); e = bm.verts.layers.float.new('rim'); far = max(p[2] for p in pts)
    for i, p in enumerate(pts): v = bm.verts.new(P(p[:3])); v[h] = heat[i] if heat else 0.; v[e] = p[3] if len(p) > 3 else 0.
    out = bmesh.ops.convex_hull(bm, input=bm.verts); bmesh.ops.delete(bm, geom=[g for g in out['geom_interior'] if isinstance(g, bmesh.types.BMVert)], context='VERTS'); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if not keep_back: bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.y > far - .004 for v in f.verts)], context='FACES')
    for v in [v for v in bm.verts if not v.link_faces]: bm.verts.remove(v)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob); me.materials.append(M[mat])
    if extra:
        for key, value, kind in extra: a = me.attributes.new(key, kind, 'FACE'); a.data.foreach_set('color' if 'COLOR' in kind else 'vector', list(value) * len(me.polygons))
    if smooth: me.shade_smooth(); me.set_sharp_from_angle(angle=smooth)
    return ob
def piece(q, d, poly, front, back, home, keep_back=False, extra=None, hot=0., mat=None):
    c = sum(poly, Vector((0, 0))) / len(poly); size = min((p - c).length for p in poly); tilt = Vector((q.uniform(-.16, .16), q.uniform(-.13, .17))); pts, heat = [], []
    def add(p, z, h, rim=0.): pts.append((p.x, p.y, z, rim)); heat.append(h)
    warm = lambda p: max(math.exp(-((math.hypot(p.x - home[0], p.y - home[1]) - .44) / .10) ** 2), max(0, min(1, (noise.noise(Vector((p.x * .9, p.y * .9, 3.7))) - .16) * 6)), math.exp(-(min((p - o).length for o in EDGE) / .085) ** 2) if d == 3 and abs(p.x) < 1.6 and 1.4 < p.y < 4.1 else 0., math.exp(-(p.x / .05) ** 2) if d == 3 and in_heart(p) else 0.)      # where the heart shines through
    for p in poly: add(p, back, warm(p) if d == 3 else hot, 1.)
    if keep_back:
        for p in poly: add(c + (p - c) * .995, front + q.uniform(.085, .15), warm(p) * .5 if d == 3 else hot, .8)
        a = q.uniform(-.5, .5) + (0 if q.random() < .5 else math.pi / 2); across = Vector((-math.sin(a), math.cos(a))); off = q.uniform(-.07, .07); one_, two = q.uniform(.03, .07), q.uniform(.13, .22)       # a ridge, and a plane falling away on either side
        level = lambda e: front + (lambda t: one_ * t if t > 0 else -two * t)((e - c).dot(across) - off)
        for p in poly:
            e = c + (p - c) * q.uniform(.62, .90); add(e, level(e), hot)
        for w in (1, -1): e = c + across * off + Vector((math.cos(a), math.sin(a))) * w * q.uniform(.24, .30); add(e, level(e), hot)
        return hull('Block', pts, KIND[d]['mat'], heat, 0., keep_back, extra)
    lip = (.055, .13) if d != 2 else (.030, .075)
    for p in poly: add(c + (p - c) * (.995), front + q.uniform(*lip) + max(0, tilt.dot(p - c)), warm(p) * .5 if d == 3 else hot, .8)
    for _ in range(q.randint(5, 8) if d != 2 else q.randint(3, 4)):
        a = q.uniform(0, math.tau); r = q.uniform(.25, .80) if d != 2 else q.uniform(.55, .86); w = Vector((math.cos(a), math.sin(a))); reach = min([((p2 - p1).normalized().cross(c - p1)) / ((p2 - p1).normalized().cross(-w)) for p1, p2 in zip(poly, poly[1:] + poly[:1]) if abs((p2 - p1).normalized().cross(w)) > 1e-6 and ((p2 - p1).normalized().cross(c - p1)) / ((p2 - p1).normalized().cross(-w)) > 0] or [size])
        e = c + w * reach * r; add(e, front + tilt.dot(e - c) + (q.uniform(0, .05) if d != 2 else q.uniform(0, .012)), hot)
    return hull('Piece', pts, mat or KIND[d]['mat'], heat, 0., keep_back, extra)
def crystal(q, at, way, length, r, mat):
    at, way = P(at), P(way).normalized(); turn = way.to_track_quat('Z', 'Y'); bm = bmesh.new(); h = bm.verts.layers.float.new('heat'); rows = []; spin = q.uniform(0, 1)
    for t, k, e in ((-.12, .82, .0), (.70 + q.uniform(-.06, .06), 1., .75)):
        rows.append([bm.verts.new(at + turn @ Vector((math.cos(math.tau * (j + spin) / 6) * r * k * (1 + .12 * (j % 2)), math.sin(math.tau * (j + spin) / 6) * r * k, length * t * (1 + .06 * (j % 3))))) for j in range(6)])
        for v in rows[-1]: v[h] = e
    tip = bm.verts.new(at + turn @ Vector((r * q.uniform(-.3, .3), r * q.uniform(-.3, .3), length))); tip[h] = 1.
    for j in range(6): bm.faces.new((rows[0][j], rows[0][(j + 1) % 6], rows[1][(j + 1) % 6], rows[1][j])); bm.faces.new((rows[1][j], rows[1][(j + 1) % 6], tip))
    return finish(bm, 'Crystal', mat)
def cluster(q, x, y, z, big, n, mat, up=.25):
    for j in range(n):
        a = math.tau * (j + q.uniform(-.3, .3)) / max(1, n - 1); lean = q.uniform(.55, .80) if j == 0 else q.uniform(.75, 1.30); k = 1. if j == 0 else q.uniform(.45, .8)
        way = (math.cos(a) * lean, math.sin(a) * lean + up, -1.); crystal(q, (x + math.cos(a) * lean * big * .16, y + math.sin(a) * lean * big * .16, z), way, big * k, big * k * q.uniform(.15, .20), mat)
def bowl(q, d, i, mat):
    """What is behind the middle piece once it has come out."""
    x, y, _ = L['faces'][i]['at']; pts = [Vector((math.cos(math.tau * j / 14) * .56, math.sin(math.tau * j / 14) * .60)) for j in range(14)]
    for _ in range(300):
        p = Vector((q.uniform(-.54, .54), q.uniform(-.58, .58)))
        if (p.x / .52) ** 2 + (p.y / .56) ** 2 < 1 and all((p - o).length >.135 for o in pts): pts.append(p)
    co, _, tris, *_ = delaunay_2d_cdt(pts, [], [], 0, 1e-5); bm = bmesh.new(); h = bm.verts.layers.float.new('heat'); vs = []
    for p in co: r = min(1, math.hypot(p.x / .56, p.y / .60)); vs.append(bm.verts.new(P((x + p.x, y + p.y, 6.605 - .085 * r ** 3 - q.uniform(0, .085) * (1 - .6 * r))))); vs[-1][h] = 1 - r
    for t in tris: bm.faces.new([vs[j] for j in t])
    ob = finish(bm, 'Bowl', mat, d == 3, .9)
    if sum(p.normal.y * p.area for p in ob.data.polygons) > 0: ob.data.flip_normals()
    return ob


def embers(q, i):
    """The back of the hollow at the heart: a dozen small stones that fit each other, the middle one brightest."""
    x, y, _ = L['faces'][i]['at']; rim = [Vector((math.cos(math.tau * j / 16) * .56, math.sin(math.tau * j / 16) * .60)) for j in range(16)]; sites = [Vector((q.uniform(-.05, .05), q.uniform(-.05, .05)))]
    for _ in range(4000):
        p = Vector((q.uniform(-.52, .52), q.uniform(-.56, .56)))
        if (p.x / .50) ** 2 + (p.y / .54) ** 2 < 1 and all((p - o).length > .235 for o in sites): sites.append(p)
    for j, s_ in enumerate(sites):
        poly = list(rim)
        for o in sites:
            if o is not s_ and len(poly) > 2: d_ = (o - s_).normalized(); poly = clipped(poly, s_.lerp(o, .5) - d_ * .009, d_)
        if len(poly) < 3: continue
        c = sum(poly, Vector((0, 0))) / len(poly); far = min(1., math.hypot(c.x / .56, c.y / .60)); front = 6.508 - .018 * far + q.uniform(-.008, .008); a0 = q.uniform(0, math.tau); at = lambda p, z: (x + p.x, y + p.y, z, 0.)
        pts = [at(p, 6.562) for p in poly] + [at(c + (p - c) * .985, front + q.uniform(.022, .046)) for p in poly] + [at(c + Vector((math.cos(a0 + math.tau * e / 4), math.sin(a0 + math.tau * e / 4))) * min((p - c).length for p in poly) * q.uniform(.30, .74), front + (0 if e else -.016) + q.uniform(-.004, .010)) for e in range(4)]
        hull('HeartStone', pts, 'dember', [1.] * len(pts), 0., False, [('bulb', P((x + c.x, y + c.y, front + .030)), 'FLOAT_VECTOR'), ('hue', (1., .6, .2, 1.), 'FLOAT_COLOR')])
        for o in bpy.data.objects:                                                                    # how strongly it shines: less towards the edge of the hollow
            if o.name.startswith('HeartStone') and 'set' not in o: h = o.data.attributes['heat']; h.data.foreach_set('value', [1.12 - .50 * far + q.uniform(-.10, .10)] * len(o.data.vertices)); o['set'] = 1
def backing(i, mat, open_, gate=False):
    """Behind the joints, in front of today's coal: nothing of it may show between the stones. It looks into the room; `open_` leaves the hollow free."""
    a, b = L['faces'][i]['at'][0] - .95, L['faces'][i]['at'][0] + .95; a, b = a - (.45 if i == 0 else 0), b + (.45 if i == 7 else 0); x, y, _ = L['faces'][i]['at']; ell = [Vector((x + math.cos(math.tau * j / 16) * .50, y + math.sin(math.tau * j / 16) * .54)) for j in range(16)] if open_ else []
    pts = list(ell) + [Vector((a + (b - a) * u / 3, TOP * v / 6)) for u in range(4) for v in range(7) if not open_ or ((a + (b - a) * u / 3 - x) / .56) ** 2 + ((TOP * v / 6 - y) / .60) ** 2 > 1]
    edges = [(j, (j + 1) % 16) for j in range(16)] if open_ else []
    if gate: half = half_line(1 if x > 0 else -1, 1.01); pts = [p for p in pts if not in_heart(p, 1.04)]; edges = [(len(pts) + j, len(pts) + j + 1) for j in range(len(half) - 1)]; pts += half
    co, _, tris, *_ = delaunay_2d_cdt(pts, edges, [], 0, 1e-5); bm = bmesh.new(); bm.verts.layers.float.new('heat'); vs = [bm.verts.new(P((p.x, p.y, 6.572))) for p in co]
    for t in tris:
        c = sum((co[j] for j in t), Vector((0, 0))) / 3
        if gate and in_heart(c, 1.005): continue
        if not open_ or ((c.x - x) / .50) ** 2 + ((c.y - y) / .54) ** 2 > .93: bm.faces.new([vs[j] for j in t])
    me = bpy.data.meshes.new('Backing'); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new('Backing', me); scene.collection.objects.link(ob); me.materials.append(M[mat])
    if sum(p.normal.y * p.area for p in me.polygons) > 0: me.flip_normals()
    return ob


def walls(depths):
    global EDGE
    include('dig_heart.py'); deep_materials(); heart_materials(); EDGE = outline(90)
    for o in [o for o in bpy.data.objects if o.name.startswith('Seam')]: bpy.data.objects.remove(o, do_unlink=True)
    for d in depths:
        q = random.Random(400 + d); k = KIND[d]; sites = scattered(q, k, 0, gate_sites(random.Random(33)) if d == 3 else ()); polys = cut_up(sites, k); joints = {}
        lamps = {}                                                                                       # depth 2: which pieces hold a bulb of the garland
        if d == 2:
            for i in range(8):
                own = [j for j, s in enumerate(sites) if s[2] == i and s[1] and s[0].y < 3.4 and len(polys[j]) > 2]; q.shuffle(own); put = []
                for j in own:
                    if len(put) < 4 and all((sites[j][0] - sites[o][0]).length > .62 for o in put): put.append(j); lamps[j] = BULBS[(i + len(put)) % 4]
        for j, ((s, kind, i), poly) in enumerate(zip(sites, polys)):
            if len(poly) < 3: continue
            low = max(0., (s.y - 2.2) / 2.6); front = NEAR + (0. if kind == 0 else .065 if kind == 1 else .10 if kind == 2 else .045) + q.uniform(-.015, .045) + (.12, .16, .16, .06)[d] * low; extra = None; shone = f'Seam{i}.glow.d{d}'; name = f'Seam{i}.{kind}.d{d}'; home = L['faces'][i]['at']; mat_ = None
            if d < 3 and kind == 2 and in_heart(s, 1.42): name, home, mat_ = f'Heart.far.d{d}', HEART, k['mat'] + '_heart'
            if kind == 3: name, home = ('Heart.door.L.d3' if s.x < 0 else 'Heart.door.R.d3'), (math.copysign(HINGE, s.x), 2.85, SILL)
            for p in poly: joints.setdefault((round(p.x / .05), round(p.y / .05)), (p, i, kind))
            if d == 2:
                bulb = P((s.x, s.y, front + .034)); extra = [('bulb', bulb, 'FLOAT_VECTOR'), ('hue', (*lamps.get(j, (.1, .3, .6)), 1.), 'FLOAT_COLOR')]
                if j in lamps and mat_ is None: name = shone
            fine = 1.15 if kind == 0 else 1. if s.y < 2.3 else .50
            part(name, f'Wall{d}', lambda: piece(q, d, poly, front, 6.525 if kind == 0 else 6.62, L['faces'][i]['at'], kind == 0, extra, 1. if j in lamps and mat_ is None else 0., mat_), home, fine=fine if mat_ is None and kind != 3 else .95)
        small = [v for v in joints.values() if v[2] and v[0].y < (2.6 if d < 2 else 2.2)]; q.shuffle(small)
        for p, i, kind in small[:(150, 90, 24, 80)[d]]: r = q.uniform(.045, .10); part(f'Seam{i}.2.d{d}', f'Wall{d}', lambda: chunk('Bit', (p.x, max(.04, p.y), 6.40 + q.uniform(0, .05)), r, k['mat'], q.random(), 1., 9), L['faces'][i]['at'], fine=.8)
        for i, f in enumerate(L['faces']):
            x, y, z = f['at']; at = f['at']; shone = f'Seam{i}.glow.d{d}'; sheet_ = f'Wall{d}'
            part(f'Seam{i}.back.d{d}', sheet_, lambda: bowl(q, d, i, ('dbowl', 'dcoal1', 'dice')[d]) if d < 3 else embers(random.Random(700 + i), i), at, fine=.8 if d < 3 else 1.1); part(f'Seam{i}.2.d{d}' if d < 3 else shone, sheet_, lambda: backing(i, ('dbowl', 'dcoal1', 'dice', 'dheart')[d], d < 3, d == 3 and i in (3, 4)), at, fine=.25)
            if d == 1:
                hue = FACE_HUE[i]; spots = [v for v in joints.values() if v[1] == i and v[2] == 2 and .35 < v[0].y < 2.7 and abs(v[0].x - x) < .85]; q.shuffle(spots); put = []
                for p, *_ in spots:
                    if len(put) < 3 and all((p - o).length > .7 for o in put): put.append(p); part(shone, sheet_, lambda: cluster(q, p.x, p.y, 6.47, q.uniform(.28, .38), q.randint(5, 7), 'crystal_' + (hue if len(put) < 3 else 'sea')), at)
                part(shone, sheet_, lambda: [cluster(q, x + a, y + b, 6.545, q.uniform(.17, .25), 5, 'crystal_' + hue) for a, b in ((-.17, .13), (.16, .20), (.02, -.19))], at)
                part(f'Seam{i}.0.d{d}', sheet_, lambda: cluster(q, x + q.choice((-.25, .25)), y + q.choice((-.27, .29)), 6.33, .17, 4, 'crystal_' + hue), at)
        if d < 3: part(f'Heart.far.d{d}', f'Wall{d}', lambda: patch(6.570, ('dbowl', 'dcoal1', 'dice')[d] + '_heart'), HEART, fine=.5)
        else: wings(q, 'Wall3'); part('Heart.cave.d3', 'Wall3', cave, (0, 2.85, SILL), fine=.62); part('Heart.core.d3', 'Wall3', core, (0, 2.85, 7.95), fine=.9)


def covered(me, size):
    """Which points of the sheet belong to a stone of this mesh."""
    me.calc_loop_triangles(); n = len(me.loop_triangles); t = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get('loops', t); uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers['Sheet'].data.foreach_get('uv', uv); T = uv.reshape(-1, 2)[t].reshape(-1, 3, 2) * size; out = np.zeros((size, size), bool)
    for a, b, c in T:
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int); x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int); x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, size - 1), min(y1, size - 1); X, Y = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5); d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        u = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; v = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; e = .7 / max(abs(d) ** .5, 1.); out[y0:y1 + 1, x0:x1 + 1] |= (u > -e) & (v > -e) & (u + v < 1 + e)
    return out


def bake_walls():
    """Two jobs a depth: the wall with its middle pieces out, so that the hollow has light; then the middle pieces drawn forward a hand."""
    final = []; deepest = sorted({p['sheet'] for p in PARTS.values() if p['sheet'].startswith('Wall')})
    for name in deepest:
        mine = [n for n, p in PARTS.items() if p['sheet'] == name]
        for n, p in PARTS.items():
            for o in p['obs']: o.hide_render = n not in mine and p['sheet'].startswith('Wall')
        obs = [o for n in mine for o in PARTS[n]['obs']]
        for o in obs: o.hide_render = False
        ob = one(obs, 'Sheet' + name); [PARTS[n].update(obs=[]) for n in mine]; unwrap(ob, SIZE); image = raw(name, SIZE); names = list(PARTS); layer = np.empty(len(ob.data.polygons), np.int32); ob.data.attributes['node'].data.foreach_get('value', layer)
        middle = {i for i, n in enumerate(names) if n.startswith('Seam') and n.split('.')[1] == '0'}; halves = []
        for keep in (False, True):
            c = ob.copy(); c.data = ob.data.copy(); scene.collection.objects.link(c); bm = bmesh.new(); bm.from_mesh(c.data); l = bm.faces.layers.int['node']; bmesh.ops.delete(bm, geom=[f for f in bm.faces if (f[l] in middle) != keep], context='FACES'); bm.to_mesh(c.data); bm.free(); halves.append(c)
        ob.hide_render = True; halves[1].hide_render = True; cook(halves[0], image); halves[1].hide_render = False; halves[1].location.y -= .10; second = raw(name + 'B', SIZE); cook(halves[1], second)
        # each job may paint its margin only where the other has no stone: the second used to run over its neighbours
        first, own = [covered(h.data, SIZE) for h in halves]; px, more = pixels(image), pixels(second); near = own.copy()
        for _ in range(3): near[1:] |= near[:-1]; near[:-1] |= near[1:]; near[:, 1:] |= near[:, :-1]; near[:, :-1] |= near[:, 1:]
        near = own | near & ~first; px[near] = more[near]
        for h in halves: bpy.data.objects.remove(h, do_unlink=True)
        final += apart(ob, painted(name, developed(px, name))); print('BAKED', name, SIZE, flush=True)
        for o in final: o.hide_render = True
    return final
