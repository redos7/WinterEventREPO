"""Run by dig.py --dig duo: the piece only two can bring down, the five big finds behind it, slate and chalk, into Map/PrisonDuo.glb. Names,
pivots and sizes are H's (progress.md and parts.md in the notes of this work).
DuoSlate: Slate, DuoNiche: Wedge.niche (lit where they stand). DuoBlock: Wedge.block, Wedge.block.0-4 (the same body in five). DuoBig: Big.*.
DuoThings: Prop.Wedge, Prop.Chalk, Prop.Rag, Big.Plate. A light by itself: Wedge.joint (paint Glow.joint).
The horse without its runners and the skating pair are Meshy's (sources/big, tasks.json beside them); all else is made here."""
import ast
def borrow(file, *names):
    """Single functions out of a script that would build its own parts if it were run."""
    for n in ast.parse((ROOT / 'Authoring/prison' / file).read_text()).body:
        if isinstance(n, ast.FunctionDef) and n.name in names: exec(compile(ast.Module([n], []), file, 'exec'), globals())
borrow('escape.py', 'boulder', 'facing', 'chalk', 'nail'); metals()
SLATE_ = (-5.00, 0, 1.40); PLACE = (2.85, 1.25, 6.40); BLOCK_ = (0, 1.25, 6.40); BW, BH, BF, BB = 1.10, 1.15, -.10, .40
M['nailhead'] = iron('NailHead', (.20, .20, .21), (.24, .10, .04), .05); M['chalkline'] = Mat('ChalkLine').done((.56, .55, .50), .95); M['hollow'] = flat('Hollow', (.006, .005, .005), 1.)


# ---- slate, chalk, rag
def wiped():
    """Slate that has been written on and wiped for years: calm, darker at the rim, faint cloudy strokes."""
    m = Mat('Wiped'); a = m.noise(1.3, 5, .6); s_ = m.noise(5., 7, .65, (1., .30, 2.2)); c = m.mix(m.ramp(a, [(.34, (.058, .080, .070)), (.66, (.082, .108, .095))]), (.17, .195, .18), m.ramp(s_, [(.50, (0,) * 3), (.80, (.40,) * 3)])); return m.done(c, .82, 0, m.noise(60, 4), .12, .002)
M['wiped'] = wiped()
def slate_():
    """A school slate on a frame with two feet, free in the room, turned to the bars: its writing side looks to (.707, 0, -.707). Built looking to -x about
    the pivot, x .05 in front of it, then turned; so the node itself stands straight in the file."""
    old = set(bpy.data.objects); x, z0, z1, y0, y1 = -.050, -.85, .85, .975, 2.025; q = random.Random(3)
    block('Field', (x, y0 - .015, z0 - .015), (x + .022, y1 + .015, z1 + .015), 'wiped', 0)['fine'] = 1.45
    for lo, hi in ((y1, y1 + .082), (y0 - .082, y0)): block('Frame', (x - .018, lo, z0 - .01), (x + .062, hi, z1 + .01), 'timber', rough=.0025)
    for s_ in (-1, 1):
        a, b = sorted((s_ * .85, s_ * .926)); block('Stile', (x - .024, .05, a), (x + .070, y1 + .088, b), 'pale', rough=.0025)
        block('Foot', (-.295, 0, s_ * .888 - .045), (.295, .072, s_ * .888 + .045), 'timber', rough=.005); [board('Stay', (e * .235, .068, s_ * .888), (e * .030 - .015, .52, s_ * .888), .055, .045, 'timber', (0, 0, 1)) for e in (-1, 1)]
        for y in (y0 - .042, y1 + .042): [rod('Peg', (f_, y, s_ * .888), (f_ + e * .011, y, s_ * .888), .015, 'brass', 8, .011) for f_, e in ((x - .023, -1), (x + .069, 1))]
    block('Rung', (-.012, .235, -.86), (.032, .305, .86), 'timber', rough=.004)
    for i in range(6): h = (y1 - y0 + .03) / 6; block('Behind', (x + .024, y0 - .015 + i * h + .003, z0 - .01), (x + .044, y0 - .015 + (i + 1) * h - .003, z1 + .01), 'pale' if i in (1, 4) else 'timber', rough=.003)
    for a in (-.46, .46): block('Batten', (x + .044, y0 + .02, a - .045), (x + .066, y1 - .02, a + .045), 'timber', rough=.003); [nail((x + .067, y, a), (1, 0, 0), .010) for y in (1.10, 1.32, 1.68, 1.90)]
    yl = .930; block('Ledge', (x - .100, yl - .024, z0 + .005), (x - .010, yl, z1 - .005), 'timber', rough=.0025)['fine'] = 1.2; block('Lip', (x - .110, yl - .030, z0 - .005), (x - .097, yl + .012, z1 + .005), 'pale', rough=.002)
    for a in (z0 + .20, 0, z1 - .20): board('Bracket', (x - .085, yl - .026, a), (x - .012, yl - .140, a), .036, .026, 'timber', (0, 0, 1))
    for k in range(26): a = q.uniform(z0 + .05, z1 - .05); chunk('Dust', (x - q.uniform(.025, .085), yl + .001, a), q.uniform(.0025, .0065), 'white', q.random(), .6, 7)
    f = x - .0205; at = lambda u, v: (f, y1 + .016 + v, -u); chalk([at(*v) for v in ((-.040, 0), (-.046, .044), (-.022, .020), (-.008, .052), (.008, .020), (.030, .048), (.036, 0), (-.040, 0))], (-1, 0, 0), .0032)
    turn = Matrix.Translation(P(SLATE_)) @ Matrix.Rotation(math.radians(135), 4, 'Z')
    for o in bpy.data.objects:
        if o not in old: o.data.transform(turn @ o.matrix_world); o.matrix_world = Matrix.Identity(4)
def chalk_piece():
    n = 10; rows = [[(math.cos(math.tau * i / n) * r, math.sin(math.tau * i / n) * r + dy, z) for i in range(n)] for z, r, dy in ((-.050, .0092, 0), (-.0485, .0108, 0), (.030, .0110, 0), (.041, .0098, -.0006), (.0475, .0066, -.0018), (.0500, .0022, -.0030))]
    ob = skin('Chalk', rows, 'chalkwhite', True, True); [setattr(v, 'co', v.co + noise.noise_vector(v.co * 160) * .0005) for v in ob.data.vertices]
m = Mat('ChalkWhite'); M['chalkwhite'] = m.done(m.ramp(m.noise(70, 5), [(.35, (.66, .66, .64)), (.62, (.90, .90, .88))]), .98)
def rag_():
    """A wet cloth folded twice; its wiping side looks to +z."""
    q = random.Random(5); rows = []; n = 22
    for k, (z, s_) in enumerate(((.0235, .05), (.0250, .60), (.0235, .93), (.0150, 1.), (.0060, .955), (.0020, 1.005), (-.0050, .96), (-.0110, 1.), (-.0190, .93), (-.0245, .62), (-.0230, .05))):
        row = []
        for i in range(n): t = math.tau * i / n; c, s = math.cos(t), math.sin(t); e = .42; x = math.copysign(abs(c) ** e, c) * .088 * s_; y = math.copysign(abs(s) ** e, s) * .058 * s_; p = Vector((x, y, z)); w = noise.noise(p * 34 + Vector((0, 0, k * .7))); row.append((x + w * .004, y + noise.noise(p * 30 + Vector((5, 0, 0))) * .004, z + w * (.0035 if z < .015 else .0012)))
        rows.append(row)
    skin('Rag', rows, 'ragcloth', True, True)
m = Mat('RagCloth'); xyz = m.node('ShaderNodeSeparateXYZ', Vector=m.at()); w_ = m.node('ShaderNodeTexWave', Vector=m.at((1, 0, 0)), Scale=11., Distortion=.6); t_ = m.noise(180, 3); base_ = m.mix(m.ramp(m.noise(14, 5), [(.35, (.20, .19, .165)), (.65, (.36, .34, .30))]), (.34, .040, .035), m.ramp(w_.outputs[0], [(.86, (0,) * 3), (.92, (.9,) * 3)])); M['ragcloth'] = m.done(m.mix(base_, m.ramp(t_, [(.35, (.72,) * 3), (.65, (1.15,) * 3)]), .8, 'MULTIPLY'), .42, 0, t_, .35, .002, .25)


# ---- the block, its pieces, the hollow, the wedge
class OwnMat(Mat):
    """A paint that lies on the thing itself (layer 'local', metres about the block's pivot), wherever it is baked: whole and pieces show the same stone."""
    def at(self, scale=(1, 1, 1)): n = self.nt.nodes.new('ShaderNodeAttribute'); n.attribute_name = 'local'; return self.node('ShaderNodeMapping', Vector=n.outputs['Vector'], Scale=scale).outputs[0]
def hardest():
    """Darker and harder than any wall here: blue-black, frost along every edge."""
    m = OwnMat('Hardest'); a = m.noise(2.2, 7, .6); f = m.noise(20, 7, .7); xyz = m.node('ShaderNodeSeparateXYZ', Vector=m.at()); c0 = Vector((0, (BF + BB) / 2, 0)); near = []
    def op(kind, *v):
        n = m.node('ShaderNodeMath'); n.operation = kind
        for i, x in enumerate(v): m.nt.links.new(x, n.inputs[i]) if hasattr(x, 'node') else setattr(n.inputs[i], 'default_value', x)
        return n.outputs[0]
    for i, half in enumerate((BW / 2, (BB - BF) / 2, BH / 2)): near.append(op('SUBTRACT', half - .012, op('ABSOLUTE', op('SUBTRACT', xyz.outputs[i], c0[i]))))           # how far from each pair of faces
    second = op('MAXIMUM', op('MINIMUM', near[0], near[1]), op('MINIMUM', op('MAXIMUM', near[0], near[1]), near[2])); rim_ = op('ADD', second, op('MULTIPLY', op('SUBTRACT', m.noise(11, 8, .8), .5), .11)); c = m.mix(m.ramp(a, [(.34, (.012, .014, .020)), (.66, (.036, .042, .056))]), m.ramp(f, [(.35, (.7,) * 3), (.66, (1.4,) * 3)]), .7, 'MULTIPLY')
    edge = m.node('ShaderNodeMapRange', Value=rim_, From_Min=.115, From_Max=.035).outputs[0]; k = m.node('ShaderNodeMath', Value=edge); k.operation = 'MULTIPLY'; m.nt.links.new(edge, k.inputs[0]); m.nt.links.new(m.ramp(m.noise(30, 6, .8), [(.34, (.35,) * 3), (.60, (1,) * 3)]), k.inputs[1])
    return m.done(m.mix(c, (.30, .41, .58), k.outputs[0]), m.ramp(f, [(.35, (.30,) * 3), (.7, (.65,) * 3)]), .05, f, .35, .012, .25)
M['hardest'] = hardest(); m = OwnMat('Broken'); n_ = m.noise(13, 8, .72); M['broken'] = m.done(m.ramp(n_, [(.34, (.010, .012, .017)), (.56, (.028, .032, .043)), (.74, (.070, .080, .105))]), .55, 0, n_, .7, .02)
def body():
    """One block of map metres about the pivot: broad faces, worn corners; the same body for the whole and for the pieces."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=2.); bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=8, use_grid_fill=True); hx_, hy_, hz_ = BW / 2, (BB - BF) / 2, BH / 2; mid = Vector((0, (BF + BB) / 2, 0))
    chips = [Vector((-.55, -.25, .57)), Vector((.55, -.25, -.20)), Vector((.20, -.25, .575)), Vector((-.55, -.25, -.45))]
    for v in bm.verts:
        s_ = Vector((hx_, hy_, hz_)); p = Vector([v.co[i] * s_[i] for i in range(3)]); r = .030; core = Vector([max(-(s_[i] - r), min(s_[i] - r, p[i])) for i in range(3)]); d = p - core
        if d.length > 1e-6: p = core + d.normalized() * min(r, d.length)
        facet = noise.voronoi(Vector((p.x, p.z, p.y * .6)) * 2.1 + Vector((3.1, 1.7, 0)))[1][0]; lean = noise.noise_vector(facet * 5.1); p -= p.normalized() * (.010 + .075 * abs(lean.dot((p * 2.1 - facet) * .8)) + .012 * abs(noise.noise(p * 7)))
        for c in chips: k = max(0, 1 - (p - c).length / .20); p -= c.normalized() * k * .085
        v.co = p + mid
    return bm
def bodied(bm, name, mats):
    me = bpy.data.meshes.new(name); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob); local = me.attributes.new('local', 'FLOAT_VECTOR', 'POINT'); local.data.foreach_set('vector', [c for v in me.vertices for c in v.co])
    for k in mats: me.materials.append(M[k])
    me.shade_smooth(); me.set_sharp_from_angle(angle=.45); return ob
def placed(ob, at): ob.data.transform(Matrix.Translation(P(at))); return ob
SEEDS = [Vector(v) for v in ((-.30, .13, .27), (.26, .17, .31), (.02, .12, -.05), (-.31, .16, -.33), (.33, .14, -.27))]
def piece(k):
    """The part of the body nearer to its seed than to the others; every broken side is the neighbour's, turned round."""
    bm = body(); s_ = SEEDS[k]; edge_verts = {}
    for j, o in enumerate(SEEDS):
        if j == k: continue
        n = (o - s_).normalized(); c = (o + s_) / 2; out = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=c, plane_no=n, clear_outer=True, dist=1e-6); rim = [e for e in out['geom_cut'] if isinstance(e, bmesh.types.BMEdge) and len(e.link_faces) == 1]
        if len(rim) < 3: continue
        loop, left = [rim[0].verts[0], rim[0].verts[1]], set(rim[1:])                           # the cut's rim in order
        while left:
            nxt = next((e for e in left if loop[-1] in e.verts), None)
            if not nxt: break
            left.discard(nxt); w = nxt.other_vert(loop[-1])
            if w is loop[0]: break
            loop.append(w)
        u = n.orthogonal().normalized(); w = n.cross(u); two = [Vector(((v.co - c).dot(u), (v.co - c).dot(w))) for v in loop]; poly = [tuple(p) for p in two]; pts = list(two); lo = Vector((min(p.x for p in two), min(p.y for p in two))); hi = Vector((max(p.x for p in two), max(p.y for p in two))); g = .085; qx = lo.x + g / 2
        while qx < hi.x:
            qy = lo.y + g / 2
            while qy < hi.y:
                p = Vector((qx, qy))
                if within(p, poly) and min((p - t).length for t in two) > g * .55: pts.append(p)
                qy += g
            qx += g
        co, _, tris, orig, *_ = delaunay_2d_cdt(pts, [(i, (i + 1) % len(two)) for i in range(len(two))], [], 1, 1e-6); sign = 1 if k < j else -1; vs = []
        for i, p in enumerate(co):
            src = [a for a in orig[i] if a < len(two)]
            if src: vs.append(loop[src[0]]); continue
            at = c + u * p.x + w * p.y; near = min((p - t).length for t in two); r = min(1, near / .10) * (.034 * noise.noise(at * 5.3) + .020 * noise.noise(at * 13)); vs.append(bm.verts.new(at + n * sign * r))
        for t in tris:
            if len({vs[i] for i in t}) == 3:
                try: f = bm.faces.new([vs[i] for i in t]); f.material_index = 1; f.smooth = False
                except ValueError: pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); return bm
def middle(bm): lo, hi = [Vector([fn(v.co[i] for v in bm.verts) for i in range(3)]) for fn in (min, max)]; return (lo + hi) / 2
def niche():
    """The hollow behind: dark at its mouth, a golden pocket within, a flat stone for the find to stand on."""
    q = random.Random(77); n = 28; x0, y0, z0 = PLACE; rows = []; ask = ((-.02, 1.34, .10), (-.075, 1.13, .11), (.02, .99, .05), (.18, .95, .05), (.42, .92, .06), (.68, .82, .06), (.86, .56, .04), (.95, .04, .0))
    for d, k, rough_ in ask:
        row = []
        for i in range(n): t = math.tau * i / n; c, s = math.cos(t), math.sin(t); e = .55; x = math.copysign(abs(c) ** e, c) * .50 * k; y = math.copysign(abs(s) ** e, s) * .525 * k; p = Vector((x * 3, y * 3, d * 3)); g = 1 + rough_ * 2.4 * noise.noise(p * 1.9); y = max(y * g, -.525) if d > .1 else y * g; row.append((x0 + x * g, y0 + y, z0 + d + (.03 * noise.noise(p * 2) if .1 < d < .9 else 0)))
        rows.append(row)
    skin('Pocket', rows, ['coalrim', 'coalrim', 'goldrock', 'goldrock', 'goldrock', 'goldrock', 'goldrock'], True, False, (0, 0, -1)).data.shade_flat()
    for k in range(26): t = math.tau * k / 26 + q.uniform(-.08, .08); r_ = q.uniform(1.04, 1.22); chunk('Rim', (x0 + math.cos(t) * .56 * r_, y0 + math.sin(t) * .575 * r_, z0 - q.uniform(.02, .08)), q.uniform(.07, .125), 'coalrim', q.random(), .9, 11)
    boulder('Stand', (x0 - .30, y0 - .56, z0 + .30), (x0 + .30, y0 - .435, z0 + .80), 'goldrock', 4.4, 3, .04, .012)
    for k in range(15): a = q.uniform(-.44, .44); chunk('Nugget', (x0 + a, y0 - .515, z0 + q.uniform(.10, .80)), q.uniform(.025, .065), 'goldrock' if q.random() < .7 else 'gold', q.random(), .8, 10)
    for k in range(9): t = q.uniform(.2, math.pi - .2); chunk('Vein', (x0 + math.cos(t) * .40, y0 + math.sin(t) * .40, z0 + q.uniform(.55, .78)), q.uniform(.03, .06), 'gold', q.random(), .8, 9)
m = Mat('CoalRim'); M['coalrim'] = m.done(m.ramp(m.cells(7.), [(.15, (.010, .010, .013)), (.6, (.022, .023, .029)), (.95, (.046, .048, .058))]), .60, 0, m.noise(16, 6, .65), .35, .015); m = Mat('GoldRock'); n_ = m.noise(5, 8, .7); M['goldrock'] = m.done(m.mix(m.ramp(n_, [(.36, (.16, .092, .036)), (.62, (.46, .28, .095))]), (1., .66, .20), m.ramp(m.noise(8, 6, .8), [(.60, (0,) * 3), (.70, (.85,) * 3)])), .62, 0, n_, .7, .03); m.b.inputs['Emission Color'].default_value = (1., .56, .16, 1); m.b.inputs['Emission Strength'].default_value = .10
def wedge():
    """Point to +z: a broad edge in front, a head beaten to a mushroom behind. The pivot is the head's middle."""
    def sec(z, a, b, r=.25): return [(sx_ * a * kx, sy_ * b * ky, z) for sx_, sy_, order in ((1, 1, 0), (-1, 1, 1), (-1, -1, 0), (1, -1, 1)) for kx, ky in (((1, 1 - r), (1 - r, 1)) if order == 0 else ((1 - r, 1), (1, 1 - r)))]
    q = random.Random(2); body_ = skin('Wedge', [sec(z, a, b) for z, a, b in ((.018, .0325, .0325), (.050, .0330, .0325), (.150, .0340, .0250), (.262, .0350, .0100), (.318, .0350, .0026))], 'wedgeiron', True, True); head = [sec(z, a, b, .3) for z, a, b in ((-.022, .0230, .0230), (-.0205, .0370, .0365), (-.0120, .0425, .0420), (.0020, .0400, .0395), (.0200, .0328, .0328))]
    head = [[(x + q.uniform(-1, 1) * .0022 * (0 < i < 4), y + q.uniform(-1, 1) * .0022 * (0 < i < 4), z + q.uniform(-1, 1) * .0012) for x, y, z in r] for i, r in enumerate(head)]; skin('Head', head, 'beaten', True, True)
    ring('Eye', (0, 0, .034), .043, .0085, 'iron', (0, 0, 1), 26); board('Shank', (-.040, -.002, .034), (-.150, -.012, .030), .026, .013, 'iron', (0, 1, 0))      # the holder's handle: he stands to the left of the striker
    rod('Handle', (-.125, -.010, .031), (-.450, -.036, .020), .0135, 'pale', 12, .0165); ring('Ferrule', (-.137, -.011, .0305), .0125, .0055, 'brassy', (1, .08, .03), 18); bead((-.452, -.036, .020), .0180, 'pale', fine=1)
    for i in range(7): x = -.300 - i * .0155; ring('Bound', (x, -.024 - i * .00125, .0252 - i * .0005), .0148, .0042, 'sack', (1, .08 + .05 * (-1) ** i, .03), 18)
    for z in (.072, .086): skin('Band', [sec(z + e, .0342 - .0004 * (z > .08), .0318 - .0012 * (z > .08), .25) for e in (0, .009)], 'candy_red', True, True)
m = Mat('WedgeIron'); n_ = m.noise(26, 7, .7); worn = m.node('ShaderNodeNewGeometry').outputs['Pointiness']; M['wedgeiron'] = m.done(m.mix(m.mix((.16, .165, .18), (.23, .105, .050), m.ramp(n_, [(.48, (0,) * 3), (.70, (.8,) * 3)])), (.72, .75, .80), m.ramp(worn, [(.515, (0,) * 3), (.57, (.9,) * 3)])), .42, .35, n_, .2, .002); M['beaten'] = Mat('Beaten').done((.62, .65, .70), .34, .45)


# ---- the five big finds, real size, front to -z
def lathe(name, prof, mats, n=28, at=(0, 0, 0), axis='y'):
    turn = dict(y=lambda a, b, r: (r * math.sin(a), b, -r * math.cos(a)), x=lambda a, b, r: (b, r * math.sin(a), -r * math.cos(a)), z=lambda a, b, r: (r * math.sin(a), r * math.cos(a), b))[axis]
    return skin(name, [[tuple(Vector(turn(math.tau * i / n, y, max(r, .0004))) + Vector(at)) for i in range(n)] for r, y in prof], mats, True, False)
def painted_wood(name, c, worn_=(.30, .19, .10)):
    """Paint over old wood, rubbed through at the edges."""
    m = Mat(name); n = m.noise(9, 7, .7); g = m.noise(3.2, 8, .7, (.4, 6, 6)); k = m.mix(c, tuple(v * .62 for v in c), m.ramp(n, [(.36, (0,) * 3), (.68, (1,) * 3)])); e = m.ramp(m.noise(15, 8, .75), [(.645, (0,) * 3), (.675, (1,) * 3)]); return m.done(m.mix(k, worn_, e), .55, 0, g, .12, .004, .15)
for n_, c_ in (('p_red', (.42, .030, .026)), ('p_blue', (.035, .085, .21)), ('p_green', (.030, .13, .070)), ('p_cream', (.70, .62, .46)), ('p_dark', (.055, .030, .018))): M[n_] = painted_wood(n_, c_)
m = Mat('Brassy'); n_ = m.noise(13, 6, .65); p_ = m.node('ShaderNodeNewGeometry').outputs['Pointiness']; M['brassy'] = m.done(m.mix(m.mix((.42, .255, .070), (.95, .66, .22), m.ramp(n_, [(.34, (0,) * 3), (.62, (1,) * 3)])), m.ramp(p_, [(.44, (.42,) * 3), (.50, (1,) * 3), (.56, (1.35,) * 3)]), .85, 'MULTIPLY'), .30, .45, n_, .06, .003); M['icy'] = Mat('Icy').done((.50, .68, .86), .10, 0, None, coat=.8)
def star5(name, at, r, mat, thick=.004, k=.42, turn=0.): x, y, z = at; pts = [(x + math.sin(math.tau * i / 10 + turn) * (r if i % 2 == 0 else r * k), y + math.cos(math.tau * i / 10 + turn) * (r if i % 2 == 0 else r * k)) for i in range(10)]; return skin(name, [[(a, b, z + e) for a, b in pts] for e in (0, thick)], mat, True, True)
def flake(at, r, mat='p_cream', w=.0045):
    x, y, z = at
    for i in range(3): a = math.pi * i / 3 + math.pi / 6; d = Vector((math.cos(a), math.sin(a), 0)); board('Flake', tuple(Vector(at) - d * r), tuple(Vector(at) + d * r), w, .003, mat, (-d.y, d.x, 0)); [board('Flake', tuple(Vector(at) + d * s * r * .55), tuple(Vector(at) + d * s * r * .55 + Vector((math.cos(a + e) * s, math.sin(a + e) * s, 0)) * r * .33), w * .8, .003, mat, (-math.sin(a + e), math.cos(a + e), 0)) for s in (-1, 1) for e in (.9, -.9)]


# music box: .46 wide, .34 deep; the drum shows through a window in front, the pair skates on the ice behind it
BX_, BZ_, BH_ = .215, .155, .235
def box_():
    y0 = .030
    for sx_ in (-1, 1):
        for sz_ in (-1, 1): lathe('Foot', ((.004, 0), (.024, .002), (.029, .014), (.022, .026), (.018, .034)), 'brassy', 12, (sx_ * (BX_ - .020), 0, sz_ * (BZ_ - .020)))
        block('Side', (sx_ * BX_ - .008, y0, -BZ_), (sx_ * BX_ + .008, BH_, BZ_), 'p_red', .003); block('Trim', (sx_ * BX_ - .013, y0, -BZ_ - .013), (sx_ * BX_ + .013, y0 + .024, BZ_ + .013), 'brassy', .003)
    block('Behind', (-BX_, y0, BZ_ - .008), (BX_, BH_, BZ_ + .008), 'p_red', .003); block('Floor_', (-BX_, y0, -BZ_), (BX_, y0 + .016, BZ_), 'p_dark', .002)
    wx, wy0, wy1 = .150, .085, .190                                                             # the window
    for lo, hi in (((-BX_, y0), (BX_, wy0)), ((-BX_, wy1), (BX_, BH_)), ((-BX_, wy0), (-wx, wy1)), ((wx, wy0), (BX_, wy1))): block('Front', (lo[0], lo[1], -BZ_ - .008), (hi[0], hi[1], -BZ_ + .008), 'p_red', .002)
    for lo, hi in (((-wx - .010, wy0 - .010), (wx + .010, wy0 + .002)), ((-wx - .010, wy1 - .002), (wx + .010, wy1 + .010)), ((-wx - .010, wy0), (-wx + .002, wy1)), ((wx - .002, wy0), (wx + .010, wy1))): block('Window', (lo[0], lo[1], -BZ_ - .015), (hi[0], hi[1], -BZ_ - .004), 'brassy', .002)
    block('Trim', (-BX_ - .013, y0, -BZ_ - .013), (BX_ + .013, y0 + .024, -BZ_ + .004), 'brassy', .003); [block('Edge', (sx_ * BX_ - .012, y0 + .02, -BZ_ - .012), (sx_ * BX_ + .012, BH_, -BZ_ + .012), 'brassy', .003) for sx_ in (-1, 1)]
    for s in (-1, 1): flake((s * .183, .137, -BZ_ - .010), .022)
    for x in (-.10, -.05, 0, .05, .10): bead((x, .064 + .012, -BZ_ - .010), .0052, 'brassy')
    block('Deck', (-BX_ + .006, .118, -.030), (BX_ - .006, .128, BZ_ - .006), 'p_blue', .002); lathe('Pond', ((.118, .128), (.118, .136), (.112, .1375), (.001, .1375)), ['brassy', 'brassy', 'icy'], 30, (0, 0, .062)); block('Comb', (-.128, .128, -.034), (.128, .134, -.018), 'bright_steel', .001)
    for i in range(22): x = -.122 + i * .0116; block('Tooth', (x - .0042, .1290, -.052), (x + .0042, .1325, -.032), 'bright_steel', 0)
    for s in (-1, 1): block('Bearing', (s * .143 - .006, .046, -.108), (s * .143 + .006, .150, -.064), 'brassy', .003)
    q = random.Random(4)
    for k in range(18): a, r_ = q.uniform(0, math.tau), q.uniform(.10, .16); x, z = math.cos(a) * r_ * 1.15, .062 + math.sin(a) * r_ * .5; chunk('Drifted', (max(-.19, min(.19, x)), .131, max(-.015, min(.138, z))), q.uniform(.008, .020), 'snow', q.random(), .55, 9)
def drum_():
    """Axis x about its pivot, .26 long: brass with rows of pins that one can count from two metres."""
    lathe('Drum', ((.010, -.136), (.043, -.134), (.046, -.130), (.0405, -.124), (.0405, .124), (.046, .130), (.043, .134), (.010, .136)), 'brassy', 26, axis='x'); rod('Axle', (-.150, 0, 0), (.150, 0, 0), .0075, 'bright_steel', 8); q = random.Random(12)
    for i in range(11):
        for j in range(12):
            if q.random() < .40: a = math.tau * (j + .5 * (i % 2)) / 12; x = -.110 + i * .022; d = Vector((0, math.sin(a), -math.cos(a))); rod('Pin', tuple(Vector((x, 0, 0)) + d * .039), tuple(Vector((x, 0, 0)) + d * .0495), .0044, 'bright_steel', 5, .0032)
def lid_():
    """About the hinge, shut: it runs to -z. Inside, seen when it stands open: a night with stars and a moon."""
    d = 2 * BZ_ + .012; block('Lid', (-BX_ - .012, 0, -d), (BX_ + .012, .012, .008), 'p_red', .003); [block('LidSide', (s * (BX_ + .004) - .008, -.0, -d), (s * (BX_ + .004) + .008, .036, .008), 'p_red', .003) for s in (-1, 1)]; block('LidSide', (-BX_ - .012, 0, -d), (BX_ + .012, .036, -d + .014), 'p_red', .003); block('LidSide', (-BX_ - .012, 0, -.006), (BX_ + .012, .036, .008), 'p_red', .003); block('LidTop', (-BX_ - .012, .030, -d), (BX_ + .012, .044, .008), 'p_red', .004)
    block('Sky_', (-BX_ + .002, -.0035, -d + .012), (BX_ - .002, .001, -.004), 'p_blue', .001); q = random.Random(3); up = lambda x, z: (x, -.0045, z)
    for k in range(15): x, z, r = q.uniform(-.185, .185), q.uniform(-d + .04, -.03), q.uniform(.006, .013); pts = [(x + math.sin(math.tau * i / 10) * r * (1 if i % 2 == 0 else .42), z + math.cos(math.tau * i / 10) * r * (1 if i % 2 == 0 else .42)) for i in range(10)]; skin('Star', [[(a, -.0055, b) for a, b in pts], [(a, -.0030, b) for a, b in pts]], 'p_cream', True, True)
    outer_, inner_ = [[(cx_ + math.cos(t) * r_, -.105 + math.sin(t) * r_) for t in [math.pi * (a0 + (a1 - a0) * i / 14) for i in range(15)]] for cx_, r_, a0, a1 in ((.105, .042, .30, 1.70), (.1275, .0335, .42, 1.58))]      # a crescent as a strip between two arcs
    skin('Moon', [[(a, -.0055, b) for a, b in outer_], [(a, -.0055, b) for a, b in inner_]], 'brassy', False, False, (0, -1, 0))
    for s in (-1, 1): [block('Corner', (s * BX_ - .020 + s * .004, -.001, z - .020), (s * BX_ + .020 - s * .004, .046, z + .020), 'brassy', .004) for z in (-d + .014, -.008)]
    skin('Star', [[(math.sin(math.tau * i / 10) * (.060 if i % 2 == 0 else .026), y, -d / 2 + math.cos(math.tau * i / 10) * (.060 if i % 2 == 0 else .026)) for i in range(10)] for y in (.043, .049)], 'brassy', True, True)
def crank_(l=.062, reach=.030):
    """About its axle, which runs along x to the outside."""
    rod('Crank', (-.012, 0, 0), (reach, 0, 0), .0085, 'bright_steel', 8); rod('Boss', (-.004, 0, 0), (.004, 0, 0), .018, 'brassy', 14); board('Crank', (reach - .004, .004, 0), (reach - .004, -l, 0), .015, .008, 'bright_steel', (0, 0, 1)); rod('Grip', (reach - .002, -l, 0), (reach + .040, -l, 0), .0095, 'p_dark', 10, .0125); bead((reach + .042, -l, 0), .0125, 'p_dark')


# star lantern: .55 across, hangs from its hook; the panes are a node of their own, painted as if a candle burned behind them
SR, SK, SD, SY = .275, .46, .105, -.375
def star_points(k=1.): return [Vector((math.sin(math.tau * i / 10) * (SR if i % 2 == 0 else SR * SK) * k, SY + math.cos(math.tau * i / 10) * (SR if i % 2 == 0 else SR * SK) * k, 0)) for i in range(10)]
def star_frame():
    pts = star_points(); c = [Vector((0, SY, s * SD)) for s in (-1, 1)]
    for a, b in zip(pts, pts[1:] + pts[:1]): rod('Came', tuple(a), tuple(b), .0085, 'brassy', 7)
    for i, p in enumerate(pts):
        for m_ in c: rod('Came', tuple(p), tuple(m_), .0068 if i % 2 == 0 else .0052, 'brassy', 6)
        if i % 2 == 0: bead(tuple(p * 1.0 + (p - Vector((0, SY, 0))).normalized() * .006), .017, 'brassy')
    for m_, s in zip(c, (-1, 1)): lathe('Boss', ((.001, s * .022), (.014, s * .018), (.030, s * .004), (.032, -s * .004), (.020, -s * .010)), 'brassy', 16, tuple(m_), 'z'); star5('Set', (0, SY, m_.z + (.016 if s > 0 else -.020)), .020, 'candy_red')
    rod('Neck', (0, SY + SR - .010, 0), (0, -.052, 0), .0065, 'iron', 8); lathe('Cap', ((.004, .060), (.020, .052), (.034, .020), (.038, .004), (.034, 0)), 'brassy', 16, (0, SY + SR - .004, 0)); ring('Hook', (0, -.028, 0), .024, .0062, 'iron', (0, 0, 1), 22)
    for s in (-1, 1): tube('Ribbon', [(0, -.070, -.010), (s * .040, -.052, -.020), (s * .070, -.066, -.016), (s * .050, -.086, -.012), (0, -.072, -.010)], .0085, 'candy_red', 6, .5); board('Tail', (s * .004, -.074, -.014), (s * .034, -.150, -.020), .020, .003, 'candy_red', (1, 0, 0))
def star_glass():
    pts = star_points(.985)
    for s in (-1, 1):
        for i in range(10): a, b = pts[i], pts[(i + 1) % 10]; skin('Pane', [[tuple(a), tuple(b)], [(0, SY, s * SD * .97)] * 2] if False else [[tuple(a), tuple(b)], [tuple(a.lerp(Vector((0, SY, s * SD * .97)), .5)), tuple(b.lerp(Vector((0, SY, s * SD * .97)), .5))], [tuple(a.lerp(Vector((0, SY, s * SD * .97)), .97)), tuple(b.lerp(Vector((0, SY, s * SD * .97)), .97))]], 'pane_gold' if i % 2 else 'pane_red', False, False, (0, 0, s))
def pane(name, near, far):
    m = Mat(name); m.done((.02, .012, .006), .3, 0, None, coat=.3); d = m.node('ShaderNodeVectorMath'); d.operation = 'DISTANCE'; m.nt.links.new(m.node('ShaderNodeNewGeometry').outputs['Position'], d.inputs[0]); d.inputs[1].default_value = (0, 0, 0); m.centre = d.inputs[1]
    f = m.node('ShaderNodeMapRange', Value=d.outputs['Value'], From_Min=.03, From_Max=.27).outputs[0]; g = m.mix(m.mix(near, far, f), m.ramp(m.noise(16, 5, .6), [(.34, (.72,) * 3), (.64, (1.15,) * 3)]), .7, 'MULTIPLY'); m.nt.links.new(g, m.b.inputs['Emission Color']); m.b.inputs['Emission Strength'].default_value = 1.; return m
PANES = [pane('PaneGold', (1.25, .78, .30), (.62, .25, .045)), pane('PaneRed', (1.2, .42, .16), (.42, .035, .020))]; M['pane_gold'], M['pane_red'] = [p.m for p in PANES]
def star_chain():
    """From the beam down to the hook, a metre of it; pivot at the beam."""
    block('Plate', (-.050, -.012, -.035), (.050, .012, .035), 'rust', .003); rod('Eye', (0, -.01, 0), (0, -.035, 0), .009, 'iron', 8); n = 17
    for i in range(n): ring('Link', (0, -.048 - i * (1.02 - .066) / (n - 1), 0), .0265, .0066, 'iron', (1, 0, 0) if i % 2 else (0, 0, 1), 18)


# gramophone: box .44 by .40, the horn's mouth to .75 and towards us
def horn_():
    w, d, h = .22, .20, .165
    block('Case', (-w, .022, -d), (w, h, d), 'p_dark', .006)['fine'] = 1.1; block('Foot', (-w - .012, 0, -d - .012), (w + .012, .034, d + .012), 'timber', .004); block('Top', (-w - .010, h - .004, -d - .010), (w + .010, h + .018, d + .010), 'timber', .004)
    for s in (-1, 1): block('Corner', (s * w - .010, .03, -d - .006), (s * w + .010, h, -d + .012), 'brassy', .002)
    star5('Badge', (0, .096, -d - .0075), .040, 'brassy', .006); [flake((s * .125, .096, -d - .004), .026) for s in (-1, 1)]
    path = [(.075, .215, .150), (.085, .300, .172), (.080, .385, .160), (.055, .450, .110), (.022, .492, .035), (0, .520, -.040)]; radii = (.017, .021, .027, .036, .049, .070)              # the neck comes up behind and bends over the plate
    rows = []; P_ = [Vector(p) for p in path]
    for i, p in enumerate(P_): dr = (P_[min(i + 1, len(P_) - 1)] - P_[max(0, i - 1)]).normalized(); u = dr.cross(Vector((1, 0, 0))).normalized(); v = u.cross(dr).normalized(); rows.append([tuple(p + u * math.cos(math.tau * j / 32) * radii[i] + v * math.sin(math.tau * j / 32) * radii[i]) for j in range(32)])
    dr = (P_[-1] - P_[-2]).normalized(); dr = (dr + Vector((0, .02, -.45))).normalized(); u = dr.cross(Vector((1, 0, 0))).normalized(); v = u.cross(dr).normalized(); bell = []
    for a, r in ((.050, .092), (.100, .130), (.140, .182), (.165, .236), (.170, .262)): f = (r - .07) / .19; bell.append([tuple(P_[-1] + dr * (a - .016 * f * (1 - math.cos(8 * math.tau * j / 32)) * .5) + (u * math.cos(math.tau * j / 32) + v * math.sin(math.tau * j / 32)) * r * (1 + .050 * f * math.cos(8 * math.tau * j / 32))) for j in range(32)])
    out = rows + bell; skin('HornOut', out, 'brassy', True, False, None); ob = bpy.data.objects[-1] if False else None
    axis_ = [sum((Vector(p) for p in r), Vector()) / 32 for r in out]; inner = [[tuple(Vector(p) + (c - Vector(p)).normalized() * .004) for p in r] for r, c in zip(out[4:], axis_[4:])]; ins = skin('HornIn', inner, 'p_red', True, False, (0, 0, -1)); me = ins.data
    if sum((Vector(axis_[-1][i] for i in (0, 2, 1)) - pl.center).dot(pl.normal) * pl.area for pl in me.polygons) < 0: me.flip_normals()
    tube('Rim', bell[-1] + bell[-1][:1], .0062, 'brassy', 6); lathe('Socket', ((.034, 0), (.034, .012), (.024, .020), (.022, .055), (.028, .060), (.020, .066)), 'brassy', 16, (.075, h + .016, .150))
    rod('Arm', (.075, .238, .140), (.040, .222, .035), .0095, 'brassy', 8, .008); lathe('Needle', ((.001, -.012), (.026, -.010), (.028, .010), (.001, .013)), 'bright_steel', 16, (.038, .222, .022), 'x')
def plate_(): lathe('Plate', ((.001, 0), (.135, 0), (.140, .006), (.135, .012), (.050, .0135), (.048, .015), (.001, .015)), ['brassy', 'brassy', 'brassy', 'record', 'p_red', 'p_red'], 34); rod('Spindle', (0, .012, 0), (0, .028, 0), .0050, 'bright_steel', 8); star5_flat((.026, .0155, 0), .012)
def star5_flat(at, r): x, y, z = at; skin('Mark', [[(x + math.sin(math.tau * i / 10) * (r if i % 2 == 0 else r * .42), y + e, z + math.cos(math.tau * i / 10) * (r if i % 2 == 0 else r * .42)) for i in range(10)] for e in (-.002, .0012)], 'p_cream', True, True)
m = Mat('Record'); far_ = m.node('ShaderNodeTexWave', Vector=m.at(), Scale=26., Distortion=0.); far_.wave_type = 'RINGS'; far_.rings_direction = 'Z'; M['record'] = m.done(m.ramp(far_.outputs[0], [(.3, (.012, .012, .014)), (.8, (.050, .050, .056))]), .28, 0, None, coat=.5)


# rocking horse: Meshy's horse on runners that are true arcs of radius 1.10 about y 1.10, so it rolls without sliding
RUN = 1.10
def meshy(name, turn, high, at, drop=0):
    """One of Meshy's models at its real height, its foot at `at`. `drop`: loose pieces of fewer faces that lie in its lowest quarter go (wheels nobody asked for)."""
    global FINDS
    keep = FINDS; FINDS = ROOT / 'Authoring/prison/sources/big'; old = set(bpy.data.objects); raw_model(name, turn); FINDS = keep; obs = [o for o in bpy.data.objects if o not in old]
    for o in obs if drop else ():
        me = o.data; zs = [v.co.z for v in me.vertices]; low = min(zs) + .27 * (max(zs) - min(zs)); up = {}; key = [tuple(round(c, 4) for c in v.co) for v in me.vertices]
        def root(k):
            while up.setdefault(k, k) != k: k = up[k]
            return k
        for f in me.polygons: [up.__setitem__(root(key[v]), root(key[f.vertices[0]])) for v in f.vertices[1:]]
        count, top_z = {}, {}
        for f in me.polygons: r = root(key[f.vertices[0]]); count[r] = count.get(r, 0) + 1; top_z[r] = max(top_z.get(r, -9), max(me.vertices[v].co.z for v in f.vertices))
        bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); gone = [bm.faces[f.index] for f in me.polygons if count[root(key[f.vertices[0]])] < drop and top_z[root(key[f.vertices[0]])] < low]; print('DROPPED', len(gone), 'faces of', name); bmesh.ops.delete(bm, geom=gone, context='FACES'); bm.to_mesh(me); bm.free()
    pts = [v.co for o in obs for v in o.data.vertices]; lo, hi = [Vector([f(p[i] for p in pts) for i in range(3)]) for f in (min, max)]; k = high / (hi.z - lo.z); m_ = Matrix.Translation(P(at)) @ Matrix.Scale(k, 4) @ Matrix.Translation(-Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z)))
    for o in obs: o.data.transform(m_)
    return obs
HORSE = dict(file='HorseC', turn=0, high=.735, foot=.108)
def horse_():
    meshy(HORSE['file'], HORSE['turn'], HORSE['high'], (0, HORSE['foot'], HORSE.get('dz', 0)), 300)
    for s in (-1, 1):
        x = s * .125; rows = []; n = 16
        for i in range(n + 1): a = -.420 + .840 * i / n; tip = max(0, abs(a) - .36) * 1.6; r0, r1 = RUN - tip * .55, RUN - .052 - tip * .60; w = .017; sn, cs = math.sin(a), math.cos(a); rows.append([(x - w, RUN - r0 * cs, r0 * sn), (x + w, RUN - r0 * cs, r0 * sn), (x + w, RUN - r1 * cs, r1 * sn), (x - w, RUN - r1 * cs, r1 * sn)])
        skin('Runner', rows, 'p_red', True, True)
        for e in (-1, 1): a = .420 * e; bead((x, RUN - (RUN - .058) * math.cos(a), (RUN - .058) * math.sin(a)), .030, 'brassy', fine=1)
        for a in (-.30, -.15, 0, .15, .30): r_ = RUN - .026; star5_side(x + s * .0172, RUN - r_ * math.cos(a), r_ * math.sin(a), .015, s)
    for z in (-.235, .235): block('Cross', (-.150, .098 + .026 * (abs(z) - .235), z - .032), (.150, .124 + .026 * (abs(z) - .235), z + .032), 'timber', rough=.002)
def star5_side(x, y, z, r, s): skin('Stud', [[(x + s * e, y + math.cos(math.tau * i / 10) * (r if i % 2 == 0 else r * .42), z + math.sin(math.tau * i / 10) * (r if i % 2 == 0 else r * .42)) for i in range(10)] for e in (0, .003)], 'p_cream', True, True)


# ship's bell on a bracket at the post: the bracket's pivot is the post, the bell's its axis
BELL_AT = (0, .035, -.255)
def bell_frame():
    block('Back', (-.055, -.190, -.022), (.055, .145, .004), 'timber', rough=.003); [nail((e * .034, y, -.024), (0, 0, -1), .010) for e in (-1, 1) for y in (-.160, .115)]
    x, y, z = BELL_AT
    for s in (-1, 1): tube('Scroll', [(s * .030, -.140, -.020), (s * .075, -.090, -.075), (s * .112, -.020, -.150), (s * .118, .030, -.225), (s * .118, .045, z)], .0125, 'iron', 8); rod('Eye', (s * .132, y, z), (s * .102, y, z), .026, 'brassy', 14)
    tube('Arm', [(0, .118, -.018), (0, .150, -.090), (0, .152, -.170), (0, .128, -.235)], .0120, 'iron', 8); bead((0, .122, -.248), .021, 'brassy', fine=1); board('Tie', (-.112, .052, -.160), (.112, .052, -.160), .022, .010, 'iron')
def ship_bell():
    """About its axis; hollow, so that the clapper shows from below."""
    prof = ((.001, -.030), (.034, -.032), (.052, -.044), (.064, -.070), (.074, -.120), (.086, -.180), (.104, -.228), (.132, -.262), (.150, -.280), (.150, -.290), (.140, -.292), (.118, -.262), (.094, -.222), (.076, -.176), (.064, -.120), (.052, -.074), (.001, -.052)); lathe('Bell', prof, 'brassy', 32)
    for y, r in ((-.128, .0785), (-.140, .0805), (-.246, .1205)): ring('Line', (0, y, 0), r, .0038, 'brassy', n=48)
    rod('Axle', (-.128, 0, 0), (.128, 0, 0), .0100, 'bright_steel', 10); block('Yoke', (-.030, -.036, -.016), (.030, .014, .016), 'brassy', .006); star5('Set', (0, -.186, -.0945), .026, 'candy_red', .008)
def clapper_():
    rod('Clapper', (0, -.040, 0), (0, -.262, 0), .0070, 'iron', 8); lathe('Knob', ((.001, -.250), (.018, -.256), (.027, -.274), (.022, -.292), (.001, -.300)), 'iron', 16); tube('Rope', [(0, -.300, 0), (.004, -.345, .003), (-.003, -.400, -.002), (0, -.440, 0)], .0085, 'sack', 7); bead((0, -.424, 0), .021, 'sack', fine=1); bead((0, -.300, 0), .0125, 'sack')
    for i in range(6): a = math.tau * i / 6; rod('Tassel', (math.cos(a) * .006, -.438, math.sin(a) * .006), (math.cos(a) * .017, -.488, math.sin(a) * .017), .0045, 'candy_red', 5, .0055)
def plate_name(): block('Plate', (-.150, -.035, -.004), (.150, .035, .004), 'brassy', .003); [rod('Screw', (s * .136, 0, -.004), (s * .136, 0, -.0085), .0075, 'iron', 8) for s in (-1, 1)]


bpy.data.objects['Slate'].name = 'TallySlate'                                                       # or the new node would be called Slate.001
part('Slate', 'DuoSlate', slate_, SLATE_)
part('Wedge.niche', 'DuoNiche', niche, PLACE); PARTS['Wedge.niche']['put'] = P(BLOCK_)
def free(name, make, slot, c): part(name, 'DuoBlock', make, away=(slot * 3 - 6, 0, 24)); PARTS[name]['pivot'] = PARTS[name]['pivot'] + P(c); PARTS[name]['put'] = P(tuple(a + b for a, b in zip(BLOCK_, c)))      # each by itself: at one place they would shade each other black
free('Wedge.block', lambda: bodied(body(), 'Block', ['hardest', 'broken']), 0, (0, 0, 0))
for k_ in range(5): bm_ = piece(k_); c_ = middle(bm_); free(f'Wedge.block.{k_}', lambda: bodied(bm_, 'Piece', ['hardest', 'broken']), k_ + 1, (c_.x, c_.z, c_.y))
BIG = {}                                                                                            # node: where it stands in its whole, for pictures and for parts.md
def big(name, make, at, whole, fine=1., sheet_='DuoBig'): k = len(BIG); part(name, sheet_, make, away=((k % 6) * 1.6 - 4, 0, (k // 6) * 1.8), fine=fine); BIG[name] = (whole, at); PARTS[name]['put'] = P(at)                    # in the file each part stands where it belongs in its whole
big('Big.Box', box_, (0, 0, 0), 0, 1.2); big('Big.Box.drum', drum_, (0, .100, -.086), 0, 1.3); big('Big.Box.lid', lid_, (0, .237, .158), 0, 1.1); big('Big.Box.crank', crank_, (.226, .100, -.086), 0, 1.2)
if (ROOT / 'Authoring/prison/sources/big/Skaters.glb').exists(): big('Big.Box.pair', lambda: meshy('Skaters', PAIR_TURN if 'PAIR_TURN' in globals() else 0, .118, (0, 0, 0)), (0, .1375, .062), 0, 2.)
big('Big.Star', star_frame, (0, 0, 0), 1); big('Big.Star.glass', star_glass, (0, 0, 0), 1, .8); big('Big.Star.chain', star_chain, (0, 1.02, 0), 1, .7)
big('Big.Horn', horn_, (0, 0, 0), 2); big('Big.Horn.plate', plate_, (0, .183, -.010), 2); big('Big.Horn.crank', lambda: crank_(.075, .034), (.222, .095, .02), 2)
if (ROOT / f'Authoring/prison/sources/big/{HORSE["file"]}.glb').exists(): big('Big.Horse', horse_, (0, 0, 0), 3, 1.)
big('Big.Bell.frame', bell_frame, (0, 0, 0), 4); big('Big.Bell', ship_bell, BELL_AT, 4); big('Big.Bell.clapper', clapper_, BELL_AT, 4)
for i_, (n_, mk, f_) in enumerate((('Prop.Wedge', wedge, 1.4), ('Prop.Chalk', chalk_piece, 2.2), ('Prop.Rag', rag_, 1.5), ('Big.Plate', plate_name, 1.))): part(n_, 'DuoThings', mk, away=(i_ * .8, 0, 6), fine=f_)
for p_ in PANES: p_.centre.default_value = PARTS['Big.Star.glass']['pivot'] + P((0, SY, 0))
SIZES = dict(DuoSlate=1024, DuoNiche=1024, DuoBlock=2048, DuoBig=2048, DuoThings=512); NICHE_LAMP = [lamp('POINT', (PLACE[0] - .16, PLACE[1] + .26, PLACE[2] + .40), (1., .66, .26), 30, .10), lamp('POINT', (PLACE[0] + .20, PLACE[1] - .20, PLACE[2] + .30), (1., .62, .22), 12, .10)]
for i_ in (int(PLACE[0] > -5.7) + int(PLACE[0] > -3.8) + int(PLACE[0] > -1.9) + int(PLACE[0] > 0) + int(PLACE[0] > 1.9) + int(PLACE[0] > 3.8) + int(PLACE[0] > 5.7),): SEAMS = [o for o in bpy.data.objects if o.name.startswith(f'Seam{i_}_')]
def BEFORE(sheet_, final):
    """The slate as it stands, the hollow in its wall, all else in a light of its own."""
    for o in SEAMS: o.hide_render = sheet_ == 'DuoNiche'
    for l in NICHE_LAMP: l.hide_render = sheet_ != 'DuoNiche'
    for n, p in PARTS.items():
        for o in p['obs']: o.hide_render = p['sheet'] != sheet_
    for o in final: o.hide_render = True
    if sheet_ in ('DuoBig', 'DuoThings', 'DuoBlock'): alone([n for n, p in PARTS.items() if p['sheet'] == sheet_])
def joint_():
    """A thin uneven ring of light round the block, at the wall's front."""
    n = 40; x0, y0, z0 = BLOCK_; q = random.Random(9); rows = []
    for k in (0, 1):
        row = []
        for i in range(n): t = math.tau * i / n; c, s = math.cos(t), math.sin(t); e = .30; g = (BW / 2 - .010, BH / 2 - .010) if k == 0 else (BW / 2 + .016 + .012 * noise.noise(Vector((c * 3, s * 3, 1))), BH / 2 + .016 + .012 * noise.noise(Vector((c * 3, s * 3, 4)))); row.append((x0 + math.copysign(abs(c) ** e, c) * g[0], y0 + math.copysign(abs(s) ** e, s) * g[1], z0 - .150))
        rows.append(row)
    skin('Joint', rows, 'flame', True, False, (0, 0, -1))
def GLOWING():
    before = set(bpy.data.objects); joint_(); o = [o for o in bpy.data.objects if o not in before][0]; o.name = o.data.name = 'Wedge.joint'; o.data.transform(o.matrix_world); o.matrix_world = Matrix.Translation(P(BLOCK_)); o.data.transform(Matrix.Translation(-P(BLOCK_)))
    m = bpy.data.materials.new('Glow.joint'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (1., .70, .30, 1); o.data.materials.clear(); o.data.materials.append(m); return [o]


# ---- pictures: --out DIST pushes the block out, --broken shows the pieces apart and the hollow behind them, --openlid DEGREES
C_ = AWAY + P((0, 0, 40))
if '--show' in argv:
    names_ = arg('--show').split(','); out_ = float(arg('--out', '.16')); broken_ = '--broken' in argv
    for o in SEAMS: o.hide_render = True
    for n, p in PARTS.items():
        if n.startswith('Wedge.'):
            hide = n == 'Wedge.block' if broken_ else n.startswith('Wedge.block.')
            if n != 'Wedge.niche': [setattr(o, 'matrix_world', Matrix.Translation(P(PLACE) - P(BLOCK_) + PARTS[n]['put'] - PARTS[n]['pivot']) @ o.matrix_world) for o in p['obs']]
            for o in p['obs']:
                o.hide_render = hide
                if not hide and n != 'Wedge.niche': k_ = int(n[-1]) if n[-1].isdigit() else 0; away_ = P((0, 0, -out_)) if not broken_ else P(((-.75, .85, .1, -.55, .6)[k_], (-.72, -.66, -.80, -.45, -.50)[k_], (-.75, -.85, -1.15, -.60, -.70)[k_])); o.matrix_world = Matrix.Translation(away_) @ o.matrix_world
    for l in NICHE_LAMP: l.hide_render = not broken_
    if not broken_: before = set(bpy.data.objects); joint_(); [o.data.transform(Matrix.Translation(P(PLACE) - P(BLOCK_))) for o in bpy.data.objects if o not in before]
    lid_open = float(arg('--openlid', '105'))
    for n, (whole, at_) in BIG.items():                                                             # the five side by side as wholes
        turn = Matrix.Rotation(math.radians(-lid_open), 4, 'X') if n == 'Big.Box.lid' else Matrix.Identity(4); base = ((-1.75, .30, 0), (-.95, 1.02, 0), (-.18, 0, 0), (.72, 0, .05), (1.62, .85, .25))[whole]; yaw = Matrix.Rotation(math.radians(-68 if whole == 3 else 14 if whole in (0, 2) else 0), 4, 'Z')
        for o in PARTS[n]['obs']: c = o.copy(); scene.collection.objects.link(c); c.matrix_world = Matrix.Translation(C_ + P(base)) @ yaw @ Matrix.Translation(P(at_)) @ turn @ Matrix.Translation(-PARTS[n]['pivot']) @ o.matrix_world
    for k, n in enumerate(('Prop.Wedge', 'Prop.Chalk', 'Prop.Rag', 'Big.Plate')):
        for o in PARTS[n]['obs']: c = o.copy(); scene.collection.objects.link(c); c.matrix_world = Matrix.Translation(C_ + P(((k - 1.5) * .34, 5., 0))) @ Matrix.Rotation(math.radians(55 if k < 3 else 0), 4, 'Z') @ Matrix.Rotation(math.radians(-20), 4, 'X') @ Matrix.Translation(-PARTS[n]['pivot']) @ o.matrix_world
    if any(n in names_ for n in ('five', 'fivenear', 'things')):
        for p_ in PANES: p_.centre.default_value = C_ + P((-.95, 1.02 + SY, 0))
        for o in bpy.data.objects: o.hide_render = o.hide_render or o.type == 'LIGHT'
        world((.55, .47, .39), .52); own_light(); scene.view_settings.exposure = .3
c_ = C_; VIEWS = dict(slate=((-3.6, 1.55, -.3), (-5.0, 1.30, 1.40), 24), slatebars=((-.6, 1.55, -5.4), (-5.0, 1.35, 1.40), 34), slateback=((-6.9, 1.5, 3.2), (-5.0, 1.10, 1.40), 24), block=((1.9, 1.5, 3.7), (2.85, 1.25, 6.4), 28), five=((c_.x, 1.35, c_.y - 3.9), (c_.x, .62, c_.y), 34), fivebox=((c_.x - 1.75, .95, c_.y - 1.05), (c_.x - 1.75, .45, c_.y), 36), fivehorn=((c_.x - .10, .80, c_.y - 1.5), (c_.x - .18, .38, c_.y), 36), fivehorse=((c_.x + .5, .85, c_.y - 1.9), (c_.x + .72, .45, c_.y), 36), fivebell=((c_.x + 1.5, .62, c_.y - 1.2), (c_.x + 1.62, .76, c_.y), 36), fivestar=((c_.x - .95, .75, c_.y - 1.6), (c_.x - .95, .72, c_.y), 36), things=((c_.x - .10, 5.55, c_.y - 2.1), (c_.x - .10, 5.0, c_.y), 44))
