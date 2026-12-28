"""The heart of the mountain (run inside room.py by dig_wall.py and dig.py): a glow in the wall that grows clearer with each depth, at the golden
one a gate of two wings with a hollow and a cut heart behind it; and the tally on the post that counts the way to it."""
HEART = (0., 2.85, 6.40); HINGE, SILL = 1.30, 6.60


def outline(n=36, k=1.):
    """The heart, map x and y, from its cleft round by the right and the tip."""
    out = []
    for i in range(n): t = math.tau * i / n; out.append(Vector((1.30 * math.sin(t) ** 3 * k, 2.85 + ((2.95 - 2.85) + .078 * (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))) * k)))
    return out
def half_line(side, k=1., n=19):
    """One half of it in order, from the cleft to the tip, both of them included."""
    return [Vector((side * abs(p.x), p.y)) for p in outline(2 * (n - 1), k)[:n]]
def in_heart(p, k=1.): return within((p.x, p.y), [tuple(v) for v in outline(48, k)])
def heart_field(m, soft):
    """One inside the heart, nought outside, with `soft` metres between: two circles and a wedge, by the place on the map."""
    s = m.nt.nodes.new('ShaderNodeSeparateXYZ'); m.nt.links.new(m.node('ShaderNodeNewGeometry').outputs['Position'], s.inputs[0]); x, y = sums(m, 'ABSOLUTE', s.outputs[0], 0.), s.outputs[2]
    a, b = sums(m, 'SUBTRACT', x, .62), sums(m, 'SUBTRACT', y, 3.27); lobe = sums(m, 'SUBTRACT', sums(m, 'SQRT', sums(m, 'ADD', sums(m, 'MULTIPLY', a, a), sums(m, 'MULTIPLY', b, b)), 0.), .63)
    wedge = sums(m, 'MULTIPLY', sums(m, 'SUBTRACT', sums(m, 'ADD', sums(m, 'DIVIDE', x, 1.24), sums(m, 'DIVIDE', sums(m, 'SUBTRACT', 3.17, y), 1.55)), 1.), .82); wedge = sums(m, 'MAXIMUM', wedge, sums(m, 'SUBTRACT', y, 3.42)); far = sums(m, 'MINIMUM', lobe, wedge)
    return m.node('ShaderNodeMapRange', Value=far, From_Min=-soft, From_Max=soft, To_Min=1., To_Max=0.).outputs[0]
def seen_through(name, soft, front, power, inner, outer):
    """The stone `name` once more, with the heart shining through: `front` is how much of it comes through the stone's own face, the rest through the joints."""
    src = M[name]; m = Mat.__new__(Mat); m.m = src.copy(); m.nt = m.m.node_tree; m.b = next(n for n in m.nt.nodes if n.type == 'BSDF_PRINCIPLED'); field = heart_field(m, soft)
    joint = sums(m, 'POWER', sums(m, 'MAXIMUM', attribute(m, 'rim'), attribute(m, 'back')), 2.2); share = sums(m, 'ADD', front, sums(m, 'MULTIPLY', joint, 1. - front)); beat = sums(m, 'MULTIPLY', sums(m, 'MULTIPLY', field, share), power)
    old_c, old_s = m.b.inputs['Emission Color'], m.b.inputs['Emission Strength']; c0 = old_c.links[0].from_socket if old_c.links else tuple(old_c.default_value)[:3]; s0 = old_s.links[0].from_socket if old_s.links else (old_s.default_value if old_c.links or max(c0) < 1 else 0.)
    hue = m.mix(outer, inner, field); total = sums(m, 'ADD', s0, beat); m.nt.links.new(m.mix(c0 if hasattr(c0, 'node') else tuple(c0), hue, sums(m, 'DIVIDE', beat, sums(m, 'MAXIMUM', total, 1e-4))), old_c); m.nt.links.new(total, old_s); M[name + '_heart'] = m.m; return m.m
def patch(z, mat, half=0, k=1., flip=False):
    """A flat heart, or half of one, looking into the room."""
    pts = half_line(half, k) if half else outline(36, k); bm = bmesh.new(); r_, b_ = bm.verts.layers.float.new('rim'), bm.verts.layers.float.new('back'); vs = [bm.verts.new(P((p.x, p.y, z))) for p in pts]
    for v in vs: v[r_] = v[b_] = 1.
    bm.faces.new(vs); bmesh.ops.triangulate(bm, faces=bm.faces); me = bpy.data.meshes.new('Patch'); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new('Patch', me); scene.collection.objects.link(ob); me.materials.append(M[mat])
    if (sum(p.normal.y * p.area for p in me.polygons) > 0) != flip: me.flip_normals()
    return ob
def gate_sites(q):
    """Stones of the gate, the right wing and its likeness on the left; and pairs along the edge, so that the joints run along the heart."""
    out = []; line = outline(200); at = 0.; pts = []
    for a, b in zip(line, line[1:101]):                                                                  # the right side, from the cleft to the tip, a pair every 26 cm
        l = (b - a).length
        while at < l: pts.append((a.lerp(b, at / l), (b - a).normalized())); at += .26
        at -= l
    for p, w in pts:
        n = Vector((w.y, -w.x)); n = n if in_heart(p - n * .05) else -n
        if p.x > .10: out += [(p - n * .115, True), (p + n * .115, False)]
    inner = [p for p, inside in out if inside]
    y = 1.86
    while y < 3.40: p = Vector((.125, y)); (inner.append(p), out.append((p, True))) if in_heart(p, .93) and all((p - o).length > .17 for o in inner) else None; y += .27
    for _ in range(3000):
        p = Vector((q.uniform(.16, 1.25), q.uniform(1.7, 3.85)))
        if in_heart(p, .86) and all((p - o).length > .30 for o in inner): inner.append(p); out.append((p, True))
    return out + [(Vector((-p.x, p.y)), inside) for p, inside in out]


def cave():
    """The golden hollow: rough rings of the heart going in, narrowing late, so that the wings have room."""
    q = random.Random(88); n = 26; rows = []
    for z, k in ((6.50, 1.035), (6.78, 1.06), (7.15, 1.10), (7.55, 1.08), (7.95, 1.02), (8.30, .84), (8.56, .52), (8.68, .20)):
        rows.append([(p.x * (1 + q.uniform(-.035, .05)), 2.85 + (p.y - 2.85) * (1 + q.uniform(-.035, .05)), z + (q.uniform(-.07, .07) if z > 6.6 else 0)) for p in outline(n, k)])
    ob = skin('Cave', rows, 'dcave', face=None); me = ob.data; me.shade_flat(); inward = sum((Vector((0, p.center.y, 2.85)) - p.center).dot(p.normal) * p.area for p in me.polygons)
    if inward < 0: me.flip_normals()
    bm = bmesh.new(); vs = [bm.verts.new(P(p)) for p in rows[-1]]; bm.faces.new(vs); end = finish(bm, 'Cave', 'dcave')
    if sum(p.normal.y * p.area for p in end.data.polygons) > 0: end.data.flip_normals()
    for _ in range(16):                                                                               # golden crystals along its walls
        i, j = q.randrange(n), q.randint(1, 5); a = Vector(rows[j][i]); way = Vector((-a.x, 2.85 - a.y, -.5)).normalized(); crystal(q, tuple(a - way * .05), tuple(way + Vector((q.uniform(-.3, .3), q.uniform(-.3, .3), q.uniform(-.4, .1)))), q.uniform(.22, .46), q.uniform(.035, .06), 'dspark')
def core():
    """The heart itself, cut like a stone: a table in front and behind, facets between, lit from its middle."""
    n = 24; k = .46; ring_ = lambda f, z, turn=0.: [(p.x * f, 2.85 + (p.y - 2.85) * f, 7.95 + z) for p in outline(n, k)]
    ob = skin('Core', [ring_(.52, -.235), ring_(.86, -.150), ring_(1., -.02), ring_(1., .02), ring_(.86, .150), ring_(.52, .235)], 'dcore', True, True); ob.data.shade_flat()
def wings(q, sheet_):
    """A golden back for each wing: seen when they stand open."""
    for s, name in ((-1, 'Heart.door.L.d3'), (1, 'Heart.door.R.d3')): part(name, sheet_, lambda: [patch(6.605, 'dheart', s, .99), patch(6.625, 'dgold', s, .99, True)], (s * HINGE, 2.85, SILL), fine=.6)
def heart_materials():
    seen_through('dcoal', .34, .006, .32, (1., .30, .035), (.75, .08, .006)); seen_through('dbowl', .34, .0, .40, (1., .32, .04), (.75, .08, .006)); seen_through('dcoal1', .26, .035, .95, (1., .40, .07), (.90, .14, .03)); seen_through('dice', .20, .50, .66, (1., .43, .06), (1., .26, .05))
    m = Mat('DigCave'); n = m.noise(3.2, 6, .65); c = m.ramp(n, [(.30, (.30, .12, .022)), (.55, (.75, .38, .07)), (.74, (1., .72, .25))]); g = m.node('ShaderNodeNewGeometry'); s = m.node('ShaderNodeSeparateXYZ', Vector=g.outputs['Position']); deep = m.node('ShaderNodeMapRange', Value=s.outputs[1], From_Min=6.5, From_Max=8.6, To_Min=.16, To_Max=.62).outputs[0]
    turn = m.nt.nodes.new('ShaderNodeVectorMath'); turn.operation = 'DOT_PRODUCT'; m.nt.links.new(g.outputs['True Normal'], turn.inputs[0]); turn.inputs[1].default_value = (-.42, -.62, .66); plane = m.node('ShaderNodeMapRange', Value=turn.outputs['Value'], From_Min=-.6, From_Max=.9, To_Min=.30, To_Max=1.25).outputs[0]
    m.done(c, .6, 0, m.noise(15, 6, .7), .3, .02); M['dcave'] = shining(m, m.mix((1., .26, .02), (1., .48, .09), deep), sums(m, 'MULTIPLY', deep, plane), 1.6)
    m = Mat('DigCore'); g = m.node('ShaderNodeNewGeometry'); turn = m.nt.nodes.new('ShaderNodeVectorMath'); turn.operation = 'DOT_PRODUCT'; m.nt.links.new(g.outputs['True Normal'], turn.inputs[0]); turn.inputs[1].default_value = (-.50, -.55, .67); plane = m.node('ShaderNodeMapRange', Value=turn.outputs['Value'], From_Min=-1., From_Max=1., To_Min=.16, To_Max=.80).outputs[0]
    m.done((.8, .35, .05), .4); M['dcore'] = shining(m, m.mix((1., .22, .015), (1., .56, .13), plane), plane, 2.5); M['dspark'] = light('DigSpark', (1., .62, .16), .85)


def tally():
    """On the post at x 1.9, its front: a stick with four cuts, a small heart at the top of the way."""
    x, y0, z = 1.90, 1.30, 5.875; block('Tally', (x - .085, y0, z - .012), (x + .085, y0 + .98, z + .030), 'pale', rough=.003)
    for y in (y0 + .05, y0 + .93): rod('Tally', (x, y, z - .020), (x, y, z - .008), .013, 'iron', 6)
    for k in range(4): y = y0 + .17 + k * .155; notch(x, y, z - .0145, 'ink', 1.)
    small_heart(x, y0 + .82, z - .0145, 'ink', 1.)
def notch(x, y, z, mat, k): e = .030 * k; w = .066 * k; plate('Cut', [(x - w, y - e * .35), (x - w * .3, y - e), (x + w, y - e * .15), (x + w, y + e * .55), (x + w * .1, y + e * .75), (x - w, y + e * .45)], z - .0015, z + .004, mat)
def small_heart(x, y, z, mat, k): plate('Cut', [(x + (p.x / 1.30) * .058 * k, y + (p.y - 2.85) / 1.30 * .058 * k) for p in outline(20)], z - .0015, z + .004, mat)
def tally_parts(sheet_):
    x, y0, z = 1.90, 1.30, 5.875; M['lit'] = light('Lit', (1., .44, .07), .72)
    part('Notch.board', sheet_, tally, (x, y0, z), fine=2.2)
    for k in range(4): y = y0 + .17 + k * .155; part(f'Notch.{k}', sheet_, lambda: notch(x, y, z - .0175, 'lit', .90), (x, y, z), fine=2.2)
    part('Notch.heart', sheet_, lambda: small_heart(x, y0 + .82, z - .0175, 'lit', .90), (x, y0 + .82, z), fine=2.2)
