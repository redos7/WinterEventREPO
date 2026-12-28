"""What the wall gives (run inside room.py by dig.py --dig mine): the lumps and chips of each depth, shining coal, crystals, and the finds and
crowns whose raw models are Meshy's (sources/finds, tasks.json beside them); four crowns, key, spoon, sprats and the skate's blade
are made here, their Meshy takes did not read. Built at their real size, written so that each fills a ball of
radius 1 about its pivot; looks along -z."""
FINDS = ROOT / 'Authoring/prison/sources/finds'; REAL = .14
MADE_BY_MESHY = dict(Amber=0, Bauble=0, Soldier=0, Bell=0, Mitten=0, Gingerbread=0, Horseshoe=0, Skate=0, Star=0, CrownForks=0, Crown5=0)      # degrees to turn


def fitted(obs, r, turn=0.):
    """Into a ball of radius r about the origin, by the middle of its box."""
    bpy.context.view_layer.update(); pts = [o.matrix_world @ v.co for o in obs for v in o.data.vertices]; lo, hi = [Vector([f(p[i] for p in pts) for i in range(3)]) for f in (min, max)]; c = (lo + hi) / 2; k = r / max((p - c).length for p in pts)
    m = Matrix.Rotation(math.radians(turn), 4, 'Z') @ Matrix.Scale(k, 4) @ Matrix.Translation(-c)
    for o in obs: w = m @ o.matrix_world; o.parent = None; o.data = o.data.copy(); o.data.transform(w); o.matrix_world = Matrix.Identity(4)
def stood(obs, x=0., y=0., z=0.):
    """Turned where it is, in degrees: x tips its top towards the room, z rolls it to the side, y turns it about."""
    m = Matrix.Rotation(math.radians(y), 4, 'Z') @ Matrix.Rotation(math.radians(x), 4, 'X') @ Matrix.Rotation(math.radians(z), 4, 'Y')
    for o in obs: o.data.transform(m @ o.matrix_world); o.matrix_world = Matrix.Identity(4)
def raw_model(name, turn):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=str(FINDS / (name + '.glb'))); new = [o for o in bpy.data.objects if o not in before]; obs = [o for o in new if o.type == 'MESH']; fitted(obs, REAL, turn)
    for o in new:
        if o not in obs: bpy.data.objects.remove(o, do_unlink=True)
    for o in obs:
        o.data.uv_layers.active.name = 'Source'; o.rotation_mode = 'QUATERNION'
        for slot in o.material_slots:
            nt = slot.material.node_tree
            for n in [n for n in nt.nodes if n.type == 'TEX_IMAGE']: u = nt.nodes.new('ShaderNodeUVMap'); u.uv_map = 'Source'; nt.links.new(u.outputs[0], n.inputs['Vector'])
            for n in [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED']:
                for link in list(n.inputs['Metallic'].links): half = nt.nodes.new('ShaderNodeMath'); half.operation = 'MULTIPLY'; half.inputs[1].default_value = .55; nt.links.new(link.from_socket, half.inputs[0]); nt.links.new(half.outputs[0], n.inputs['Metallic'])
def two_sided(obs):
    for o in obs:
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); open_, done = [], set()
        for f in bm.faces:
            if f in done: continue
            island, todo = [], [f]; done.add(f)
            while todo:
                g = todo.pop(); island.append(g)
                for e in g.edges:
                    for h in e.link_faces:
                        if h not in done: done.add(h); todo.append(h)
            if any(len(e.link_faces) == 1 for g in island for e in g.edges): open_ += island
        if open_:
            new = [g for g in bmesh.ops.duplicate(bm, geom=open_)['geom'] if isinstance(g, bmesh.types.BMFace)]; bmesh.ops.reverse_faces(bm, faces=new); bm.normal_update()
            for v in {v for g in new for v in g.verts}: v.co += v.normal * .0007
        bm.to_mesh(o.data); bm.free(); o.data.shade_smooth(); o.data.set_sharp_from_angle(angle=.9)
def ball(q, n, r, flat=.92): return [tuple(c * r * q.uniform(.80, 1.06) for c in Vector((q.gauss(0, 1), q.gauss(0, 1) * flat, q.gauss(0, 1))).normalized()) for _ in range(n)]
def lump(d, k):
    q = random.Random(900 + 10 * d + k); r = .165; n = (30, 24, 15, 24)[d]; pts = ball(q, n, r); extra = None
    if d == 2:
        way = Vector((q.uniform(-.5, .5), q.uniform(-.2, .8), -1.)).normalized() * r * .62; hue = BULBS[(k * 2 + 1) % 4]; extra = [('bulb', P(way) + SPOT, 'FLOAT_VECTOR'), ('hue', (*hue, 1.), 'FLOAT_COLOR')]
        return hull('Lump', [(*p, .55) for p in pts], 'dice', [1.] * n, 0., True, extra)
    hull('Lump', pts, ('dcoal', 'dcoal1', '', 'dgold')[d], [max(0, 1.1 * noise.noise(Vector(p) * 9 + Vector((k * 3, 0, 0))) + .15) if d == 3 else 0. for p in pts], 0., True)
    if d == 1:
        for _ in range(2): v = Vector((q.gauss(0, 1), abs(q.gauss(0, 1)), q.gauss(0, 1))).normalized(); [crystal(q, tuple(v * r * .72), tuple(v + Vector((q.uniform(-.7, .7), q.uniform(-.7, .7), q.uniform(-.7, .7))) * (j > 0)), r * (.62 - .16 * j), r * .12, 'crystal_' + ('rose', 'mint', 'sea')[k]) for j in range(3)]
def chip(d): q = random.Random(950 + d); r = .05; hull('Chip', [(*p, .5) for p in ball(q, 7, r)], ('dcoal', 'dcoal1', 'dice', 'dgold')[d], [(0., 0., 0., .5)[d]] * 7, 0., True, [('bulb', Vector((0, 0, 9)), 'FLOAT_VECTOR'), ('hue', (.2, .5, 1., 1.), 'FLOAT_COLOR')])
def shining_coal():
    q = random.Random(77); m = Mat('Jet'); facet = m.node('ShaderNodeTexVoronoi', Vector=m.at(), Scale=16.).outputs['Color']; c = m.ramp(facet, [(.2, (.020, .022, .034)), (.55, (.06, .07, .12)), (.8, (.20, .24, .42)), (.95, (.78, .86, 1.))])
    M['jet'] = m.done(c, .13, .55, None, coat=1.); hull('Jet', [(p[0], p[1] * .86, p[2]) for p in ball(q, 15, .135, .85)], 'jet', None, 0., True)
    for a, l in ((.3, .5), (2.4, .7), (4.4, .45)): v = Vector((math.cos(a), .35, math.sin(a))); chunk('Jet', tuple(v * .105 + Vector((0, -.05, 0))), .048 * (.7 + l), 'jet', l, .9, 9)
def crystals(hue, seed):
    q = random.Random(seed); chunk('Foot', (0, -.075, 0), .088, 'dcoal1', q.random(), .55, 14)
    for j in range(7): a = math.tau * j / 6 + q.uniform(-.2, .2); lean = 0 if j == 0 else q.uniform(.35, .75); l = .205 if j == 0 else q.uniform(.10, .165); crystal(q, (math.cos(a) * lean * .05, -.055, math.sin(a) * lean * .05), (math.cos(a) * lean, 1., math.sin(a) * lean), l, l * (.155 if j == 0 else .18), 'crystal_' + hue)


def crown_paints():
    m = Mat('TinPlate'); y = m.node('ShaderNodeSeparateXYZ', Vector=m.node('ShaderNodeNewGeometry').outputs['Normal']); n = m.noise(30, 4); M['tin'] = m.done(m.ramp(n, [(.35, (.42, .33, .20)), (.5, (.78, .66, .42)), (.68, (.95, .86, .66))]), .34, .6)
    M['blue_tin'] = Mat('BlueTin').done((.045, .17, .36), .35, .35); M['copper'] = Mat('Copper').done((.72, .30, .14), .32, .7); M['old_brass'] = Mat('OldBrass').done((.80, .55, .18), .32, .7); M['old_steel'] = Mat('OldSteel').done((.52, .55, .60), .32, .7)
    m = Mat('Ginger'); M['ginger'] = m.done(m.ramp(m.noise(40, 5), [(.35, (.20, .085, .025)), (.65, (.38, .17, .055))]), .85); M['icing'] = flat('Icing', (.90, .88, .84), .45); M['candy_red'] = flat('CandyRed', (.72, .025, .03), .25); M['ink'] = flat('Ink', (.012, .012, .016), .5)
    M['velvet'] = flat('Velvet', (.42, .012, .025), .95); M['royal'] = Mat('Royal').done((1., .66, .19), .26, .75); M['cheddar'] = flat('Cheddar', (.98, .62, .08), .45); M['cheese_hole'] = flat('CheeseHole', (.62, .30, .02), .8); M['ruby'] = light('Ruby', (.80, .02, .05), .25); M['emerald'] = light('Emerald', (.02, .55, .16), .22); M['sapphire'] = light('Sapphire', (.04, .16, .80), .25)
def skin(name, rows, mats, closed=True, caps=False, face=None):
    """A surface over rows of points (map x, y, z); `mats` a name, or one for each row of faces; `face`: where an open one looks."""
    names = [mats] if isinstance(mats, str) else list(dict.fromkeys(mats)); bm = bmesh.new(); vs = [[bm.verts.new(P(p)) for p in row] for row in rows]; n = len(rows[0])
    for i, (a, b) in enumerate(zip(vs, vs[1:])):
        for j in range(n if closed else n - 1): f = bm.faces.new((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j])); f.material_index = 0 if isinstance(mats, str) else names.index(mats[i])
    if caps: bm.faces.new(vs[0]); bm.faces.new(vs[-1][::-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if face and sum((f.normal * f.calc_area() for f in bm.faces), Vector()).dot(P(face)) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob)
    for k in names: me.materials.append(M[k])
    me.shade_smooth(); me.set_sharp_from_angle(angle=.7); return ob
def tube(name, path, r, mats, n=8, ends=None):
    rows = []; path = [Vector(p) for p in path]; side = Vector((0, 0, 1))
    for i, p in enumerate(path):
        d = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized(); u = d.cross(side); u = u.normalized() if u.length > .2 else d.cross(Vector((1, 0, 0))).normalized(); v = d.cross(u); k = r * (ends if ends and i in (0, len(path) - 1) else 1.)
        rows.append([tuple(p + u * math.cos(math.tau * j / n) * k + v * math.sin(math.tau * j / n) * k) for j in range(n)])
    return skin(name, rows, mats, True, True)
round_ = lambda r, y, n, a0=0.: [(r * math.sin(math.tau * i / n + a0), y, -r * math.cos(math.tau * i / n + a0)) for i in range(n)]
def band(r, lo, hi, thick, mat, n=24, flare=0.): return skin('Band', [round_(r + thick, lo, n), round_(r + thick + flare, hi, n), round_(r + flare, hi, n), round_(r, lo, n), round_(r + thick, lo, n)], mat)
def bead(at, r, mat, flat_=1., fine=0): bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2 if r > .02 or fine else 1, radius=r, matrix=Matrix.Translation(P(at)) @ Matrix.Diagonal((1, 1, flat_, 1))); return finish(bm, 'Bead', mat, True)
def crown_tin():
    n = 28; q = random.Random(3); high = [(.052, .118, .074, .110)[i % 4] if i % 2 else .050 for i in range(n)]; high = [.050 if i % 4 == 0 else .076 if i % 2 else .122 + q.uniform(-.010, .010) for i in range(n)]
    def wave(r, dy): return [((r + max(0, high[i] - .070) * .42) * math.sin(math.tau * i / n), high[i] + dy, -(r + max(0, high[i] - .070) * .42) * math.cos(math.tau * i / n)) for i in range(n)]
    skin('Tin', [round_(.088, 0, n), round_(.0895, .006, n), round_(.0895, .010, n), round_(.0895, .038, n), round_(.0895, .042, n), wave(.0895, 0), wave(.0862, 0), round_(.0862, .0, n), round_(.088, 0, n)], ['tin', 'tin', 'blue_tin', 'tin', 'tin', 'old_steel', 'old_steel', 'tin'])
    tube('Roll', [(-.050, .010, .100), (0, .010, .113), (.050, .010, .100)], .012, 'tin', 8); fish = [(-.034, 0), (-.020, .011), (0, .014), (.020, .008), (.030, .002), (.044, .013), (.044, -.013), (.030, -.002), (.020, -.008), (0, -.013), (-.020, -.010)]
    skin('Fish', [[(x, .025 + y, -.0995 + x * x * 5.4 + (.0 if e else .012)) for x, y in fish] for e in (0, 1)], 'old_brass', True, True); bead((-.022, .028, -.0975), .0032, 'ink')
def cog(at, r, turn, mat, yaw):
    """A gear wheel standing up, its face to the outside."""
    c = Vector(at); u = Vector((math.cos(yaw), 0, math.sin(yaw))); w = Vector((math.sin(yaw), 0, -math.cos(yaw))); teeth = 8; ring_ = []
    for i in range(teeth):
        for t, k in ((-.30, .80), (-.18, 1.), (.18, 1.), (.30, .80)): a = math.tau * (i + t) / teeth + turn; ring_.append((math.cos(a) * r * k, math.sin(a) * r * k))
    at_ = lambda x, y, z: tuple(c + u * x + Vector((0, y, 0)) + w * z); skin('Cog', [[at_(x, y, z) for x, y in ring_] for z in (-.0055, .0055)], mat, True, True)
    a, b = c + w * .004, c + w * .0115; rod('Hub', tuple(a), tuple(b), r * .30, 'ink' if mat == 'old_brass' else 'old_brass', 10, r * .24)
    for i in range(4): a = math.tau * i / 4 + turn; h = c + u * math.cos(a) * r * .54 + Vector((0, math.sin(a) * r * .54, 0)); rod('Hole', tuple(h + w * .0050), tuple(h + w * .0064), r * .135, 'ink', 8)
def crown_clock():
    band(.082, 0, .034, .009, 'old_brass', 24); ring('Rim', (0, .034, 0), .0865, .0055, 'copper', n=40); ring('Rim', (0, .002, 0), .0865, .0050, 'copper', n=40)
    for i in range(6): a = math.tau * (i + .5) / 6; r_ = (.037, .031)[i % 2]; cog((math.sin(a) * .088, .040 + r_ * .92, -math.cos(a) * .088), r_, i * .3, ('old_brass', 'copper', 'old_steel')[i % 3], a)
    rod('Face', (0, .033, -.086), (0, .033, -.104), .036, 'old_brass', 24); rod('Dial', (0, .033, -.103), (0, .033, -.1055), .030, 'icing', 24)
    for a, l, w in ((.52, .023, .0032), (-1.05, .016, .0042)): board('Hand', (0, .033, -.1068), (math.sin(a) * l, .033 + math.cos(a) * l, -.1068), w, .0016, 'ink', (math.cos(a), -math.sin(a), 0))
    for i in range(4): a = math.tau * i / 4; rod('Hour', (math.sin(a) * .0255, .033 + math.cos(a) * .0255, -.1050), (math.sin(a) * .0255, .033 + math.cos(a) * .0255, -.1062), .0036, 'ink', 6)
def crown_candy():
    q = random.Random(8); n = 26; skin('Cake', [round_(.080, 0, n), round_(.100, .004, n), round_(.104, .020, n), round_(.099, .036, n), round_(.078, .036, n), round_(.074, .018, n), round_(.080, 0, n)], 'ginger')
    skin('Icing', [[(k * math.sin(math.tau * i / n), y - (.012 * (i % 3 == 0) + .004 * (i % 2)) * low, -k * math.cos(math.tau * i / n)) for i in range(n)] for k, y, low in ((.1050, .026, 1), (.1015, .0385, 0), (.0760, .0385, 0), (.0755, .030, 0))], 'icing', face=(0, 1, 0))
    for i in range(6):
        a = math.tau * i / 6 + .52; o = Vector((math.sin(a), 0, -math.cos(a))); b = o * .089; h = .112 + .012 * (i % 2); pts = [b + Vector((0, .024 + (h - .024) * t / 5, 0)) for t in range(6)]; R_ = .021
        pts += [b + o * R_ * (1 - math.cos(t)) + Vector((0, h + R_ * math.sin(t), 0)) for t in [math.radians(30 * j) for j in range(1, 7)]]; tube('Cane', [tuple(p) for p in pts], .0105, ['candy_red' if j % 2 else 'icing' for j in range(len(pts) - 1)], 6)
        g = a + math.pi / 6; bead((math.sin(g) * .1035, .017, -math.cos(g) * .1035), .0085, ('emerald', 'candy_red')[i % 2], .9)
def crown_royal():
    band(.086, 0, .040, .007, 'royal', 30, .004); [ring('Rim', (0, y, 0), .0925 + .004 * (y > .02), .0045, 'royal', n=40) for y in (.003, .039)]
    skin('Velvet', [round_(.083, .030, 20), round_(.088, .070, 20), round_(.066, .094, 20), round_(.030, .104, 20), round_(.004, .106, 20)], 'velvet', face=(0, 1, 0)); skin('Velvet', [round_(.084, .031, 20), round_(.004, .031, 20)], 'velvet', face=(0, -1, 0))
    for i in range(5):
        a = math.tau * i / 5; o = Vector((math.sin(a), 0, -math.cos(a))); u = Vector((o.z, 0, -o.x)); f = [(-.026, .036), (-.013, .072), (0, .100), (.013, .072), (.026, .036)]; bend = 1. if i != 1 else 2.6
        skin('Point', [[tuple(o * (.096 + z + (y - .036) * .16 * bend) + u * x + Vector((0, y - (.010 if bend > 1 else 0) * (y > .08), 0))) for x, y in f] for z in (-.004, .004)], 'royal', True, True); top = o * (.096 + .064 * .16 * bend) + Vector((0, .106 - (.010 if bend > 1 else 0), 0)); bead(tuple(top), .0105, 'royal')
        g = a + math.pi / 5; bead((math.sin(a) * .097, .022, -math.cos(a) * .097), .0125, ('ruby', 'sapphire', 'emerald', 'sapphire', 'emerald')[i]); bead((math.sin(g) * .097, .022, -math.cos(g) * .097), .006, 'icing')
    w = [(-.040, -.022), (.044, -.030), (.044, .022)]; m = [(x, .108, z) for x, z in w], [(x, .150, z) for x, z in w]; cheese_ = skin('Cheese', m, 'cheddar', True, True); cheese_.data.shade_flat()
    for x, y, r_ in ((-.012, .136, .008), (.016, .124, .010), (.032, .141, .006), (.000, .118, .005)): z = -.022 - (x + .040) / .084 * .008; rod('Hole', (x, y, z + .002), (x, y, z - .0008), r_, 'cheese_hole', 10)
    for z, y, r_ in ((-.012, .134, .008), (.008, .122, .006)): rod('Hole', (.043, y, z), (.0448, y, z), r_, 'cheese_hole', 10)


def plate(name, outline, z0, z1, mat): return skin(name, [[(x, y, z) for x, y in outline] for z in (z0, z1)], mat, True, True)
def metals():
    M['bright_steel'] = Mat('BrightSteel').done((.62, .66, .74), .30, .45); M['bright_brass'] = Mat('BrightBrass').done((1., .74, .25), .32, .40); M['spoon_in'] = Mat('SpoonIn').done((.36, .38, .43), .42, .40)
    M['smoked'] = Mat('Smoked').done((.72, .38, .10), .38, .25); M['belly'] = Mat('Belly').done((.95, .82, .52), .35, .3); M['oil'] = flat('Oil', (.52, .24, .025), .3); M['rag'] = flat('Rag', (.60, .045, .04), .95)
def skate_on(obs):
    """Meshy's boot with a blade of its own: long, tall, bright, curled up in front."""
    for o in obs:
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if sum(v.co.z for v in f.verts) / len(f.verts) < SOLE], context='FACES'); bm.to_mesh(o.data); bm.free()
    y = SOLE; plate('Runner', [(-.112, y - .058), (-.100, y - .072), (.088, y - .072), (.120, y - .062), (.143, y - .038), (.152, y - .004), (.147, y + .022), (.133, y + .020), (.136, y - .002), (.126, y - .024), (.106, y - .036), (.086, y - .039), (-.106, y - .039)], -.0065, .0065, 'bright_steel')
    bead((.140, y + .028, 0), .0125, 'bright_brass', fine=1); plate('Sole', [(-.082, y - .006), (.090, y - .006), (.090, y + .004), (-.082, y + .004)], -.020, .020, 'bright_brass')
    for a in (-.052, .052): plate('Post', [(a - .017, y - .042), (a + .017, y - .042), (a + .009, y - .004), (a - .009, y - .004)], -.0055, .0055, 'bright_steel')
def key():
    heart = [(.074 * math.sin(t) ** 3, .062 + .0046 * (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)), 0) for t in [math.pi + math.tau * j / 22 for j in range(23)]]
    tube('Bow', heart, .0135, 'bright_brass', 8); bead((0, .064, 0), .015, 'ruby', fine=1); rod('Shaft', (0, -.150, 0), (0, -.008, 0), .0125, 'bright_brass', 12)
    for y, r_ in ((-.010, .022), (-.026, .018), (-.074, .018)): ring('Collar', (0, y, 0), r_ * .62, r_ * .42, 'bright_brass', (0, 1, 0), 20)
    for y0, y1, x1 in ((-.146, -.122, .062), (-.112, -.088, .050)): plate('Tooth', [(.006, y0), (x1, y0), (x1, y1), (.006, y1)], -.0085, .0085, 'bright_brass')
    plate('Tooth', [(.006, -.124), (.026, -.124), (.026, -.110), (.006, -.110)], -.0085, .0085, 'bright_brass')
def spoon():
    n = 22; edge = lambda t: (.047 * math.sin(t) * (1 + .10 * math.cos(t)), .080 + .062 * -math.cos(t) - .016 * max(0, -math.cos(t)) ** 6 * (1 + .6 * math.sin(t)))              # worn flat and askew at the tip by two hundred years of digging
    row = lambda k, z: [(edge(math.tau * j / n)[0] * k, .080 + (edge(math.tau * j / n)[1] - .080) * k, z) for j in range(n)]
    skin('Bowl', [row(.96, -.002), row(.80, .012), row(.52, .021), row(.20, .025), row(.02, .0255)], 'spoon_in', face=(0, 0, -1)); skin('Bowl', [row(1.02, -.002), row(.86, .017), row(.55, .027), row(.02, .031)], 'bright_steel', face=(0, 0, 1))
    tube('Lip', row(1., -.002) + row(1., -.002)[:1], .0058, 'bright_steel', 7)
    plate('Handle', [(-.0085, .028), (-.0075, -.060), (-.0125, -.118), (-.0195, -.146), (-.012, -.160), (.012, -.160), (.0195, -.146), (.0125, -.118), (.0075, -.060), (.0085, .028)], -.0055, .0065, 'bright_steel')
    for j in range(5): ring('Rag', (0, -.090 + j * .0145, 0), .0095, .0088, 'rag', (.12 * (-1) ** j, 1, .1), 16)
    plate('Rag', [(.006, -.040), (.030, -.058), (.040, -.088), (.027, -.092), (.018, -.066), (.004, -.056)], -.016, -.0125, 'rag')
def sprats():
    n = 30; oval = lambda a, b, y: [(a * abs(math.cos(t)) ** .72 * (1 if math.cos(t) > 0 else -1), y, b * abs(math.sin(t)) ** .72 * (1 if math.sin(t) > 0 else -1)) for t in [math.tau * j / n for j in range(n)]]
    skin('Can', [oval(.112, .070, 0), oval(.118, .076, .004), oval(.118, .076, .010), oval(.118, .076, .034), oval(.118, .076, .041), oval(.124, .082, .044), oval(.124, .082, .050), oval(.112, .070, .050), oval(.110, .068, .030)], ['old_brass', 'old_brass', 'blue_tin', 'old_brass', 'bright_brass', 'bright_brass', 'bright_brass', 'old_brass'])
    skin('Bottom', [oval(.112, .070, 0), oval(.01, .006, 0)], 'old_brass', face=(0, -1, 0)); skin('Oil', [oval(.111, .069, .031), oval(.01, .006, .031)], 'oil', face=(0, 1, 0))
    for k in range(4):                                                                                    # four of them, head by tail
        z = -.048 + k * .032; way = 1 if k % 2 else -1; body = ((-.092, .0035), (-.082, .010), (-.060, .0155), (-.020, .0170), (.020, .0145), (.050, .0085), (.066, .0040)); rows = [[(way * x, .039 + r_ * 1.02 * math.cos(math.tau * j / 9), z + r_ * .98 * math.sin(math.tau * j / 9)) for j in range(9)] for x, r_ in body]
        skin('Fish', rows, ['belly', 'smoked', 'smoked', 'smoked', 'smoked', 'smoked'], True, True); skin('Tail', [[(way * .064, .043, z), (way * .092, .043, z - .014), (way * .084, .043, z), (way * .092, .043, z + .014)], [(way * .064, .0385, z), (way * .092, .0385, z - .014), (way * .084, .0385, z), (way * .092, .0385, z + .014)]], 'smoked', True, True)
        skin('Stripe', [[(way * x, .039 + r_ * 1.07 * math.cos(a), z + r_ * 1.07 * math.sin(a)) for x, r_ in body[1:6]] for a in (-.30, .30)], 'belly', False, face=(0, 1, 0)); bead((way * -.077, .0515, z - .004), .0050, 'icing'); bead((way * -.0785, .0555, z - .004), .0028, 'ink')
    lid = [(.050 + .004, .078), (.090, .094), (.126, .097), (.140, .088), (.139, .076), (.128, .071), (.119, .077)]                      # the lid, up from the far edge and rolled in towards us
    skin('Lid', [[(x, y, z) for y, z in lid] for x in (-.088, -.070, .070, .088)], 'bright_brass', False, face=(0, 0, -1)); skin('Lid', [[(x, y - .0025, z + .003) for y, z in lid[:4]] for x in (.088, .070, -.070, -.088)], 'old_brass', False, face=(0, 0, 1))
    rod('Pin', (-.112, .129, .083), (.112, .129, .083), .0055, 'bright_steel', 8); ring('Pin', (.126, .129, .083), .013, .004, 'bright_steel', (0, 0, 1), 16)


SOLE = -.066
SPOT = Vector((0, 0, 0))
def finds():
    global SPOT
    include('dig_wall.py'); deep_materials(); i = 0
    def put(name, sheet_, make, real, fine):
        nonlocal i; global SPOT
        away = ((i % 9) * 1.5 - 6, 0, 4 + (i // 9) * 1.5); SPOT = AWAY + P(away); i += 1; part(name, sheet_, make, away=away, fine=fine); PARTS[name]['grow'] = 1 / real
    for d in range(4):
        for k in range(3): put(f'Prop.Lump{k}.d{d}', 'Things', lambda: lump(d, k), .165, .8)
        put(f'Prop.Chip.d{d}', 'Things', lambda: chip(d), .05, .8)
    put('Prop.Coalshine', 'Finds', shining_coal, REAL, .8)
    for hue, name, seed in (('rose', 'CrystalRose', 5), ('sea', 'CrystalIce', 6), ('mint', 'CrystalGreen', 7)): put('Prop.' + name, 'Finds', lambda: (lambda b: (crystals(hue, seed), fitted([o for o in bpy.data.objects if o not in b], REAL)))(set(bpy.data.objects)), REAL, .8)
    crown_paints(); metals()
    def mine(make, then=None):
        old = set(bpy.data.objects); make(); new = [o for o in bpy.data.objects if o not in old and o.type == 'MESH']
        if then: then(new); new = [o for o in bpy.data.objects if o not in old and o.type == 'MESH']
        return new
    include('dig_picks.py'); picks(put)
    for name, make, way in (('Key', key, dict(x=-9, z=-11, y=6)), ('Spoon', spoon, dict(x=-7, z=9)), ('Sprats', sprats, dict(x=52, y=4))):
        def whole(): obs = mine(make); stood(obs, **way); fitted(obs, REAL)
        put('Prop.' + name, 'Finds', whole, REAL, 1.)
    for name, make in (('Crown1', crown_tin), ('Crown3', crown_clock), ('Crown4', crown_candy), ('Crown6', crown_royal)): put('Prop.' + name, 'Finds', lambda: (lambda b: (make(), fitted([o for o in bpy.data.objects if o not in b], REAL)))(set(bpy.data.objects)), REAL, .9)
    def dressed(name, turn):
        obs = mine(lambda: raw_model(name, turn), skate_on if name == 'Skate' else None)
        if name == 'Mitten': stood(obs, x=80, z=0, y=0)                                                  # upright on its cuff, palm and thumb to us, leaning back a little
        if name in ('Skate', 'Mitten'): fitted(obs, REAL)
        if name in ('Horseshoe', 'Crown5', 'CrownForks'): two_sided(obs)
    for name, turn in MADE_BY_MESHY.items():
        if (FINDS / (name + '.glb')).exists(): put('Prop.' + name.replace('CrownForks', 'Crown2'), 'Finds', lambda: dressed(name, turn), REAL, 1.)
        else: print('MISSING', name)
