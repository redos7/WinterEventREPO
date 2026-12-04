"""The market stall and the DJ booth (2.17), kitbashed from generated parts (Blender, headless).

    Blender -b --python Authoring/kit217/build.py -- [--kit DIR] [--previews DIR] [--only stall|booth|speaker] [--no-previews]

DIR holds the Meshy parts (kit217/*.glb, kit217b/*.glb); they are not kept in the repository. Writes
Mod/Grounds/MarketStall.glb, Mod/StageProps/DjBooth.glb and Mod/StageProps/Speaker.glb (+ .json records).

Each assembly has one 2048 px colour atlas: every part's own colour map is shrunk into a cell of it (its UVs
moved into the cell), and the procedural bits (snow, icicles, covers, meters) take flat swatches from one more
cell. Mesh 0 is the still body (the loaders that came before read only that one; the exporter orders
nodes by name, so the moving parts are named to sort after it); the parts that move are meshes
of their own, each about its own pivot, and node extras say where the pivots and the points of interest are,
already in Unity's measure (Unity = Blender x, z, y; the front of everything is Blender -Y, Unity -Z).
"""
import bpy, bmesh, json, hashlib, math, os, pathlib, random, sys
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

ROOT = pathlib.Path(__file__).resolve().parents[2]
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def opt(name, default): return ARGS[ARGS.index(name) + 1] if name in ARGS else default
# The raw models and the preview renders live outside the repository (the models are not ours to publish).
KIT = pathlib.Path(opt('--kit', os.environ.get('RED_KIT_DIR', 'kit217-models')))
PREVIEWS = pathlib.Path(opt('--previews', os.environ.get('RED_KIT_PREVIEWS', 'kit217-previews')))
ONLY = opt('--only', 'all')
ATLAS, CELL, PAD = 2048, 512, 6
rng = random.Random(217)


def unity(v):
    """Blender (x, y, z) -> Unity (x, y, z) as the mod's glTF reader lands it."""
    return [round(v[0], 4), round(v[2], 4), round(v[1], 4)]


def tris(ob): return sum(len(p.vertices) - 2 for p in ob.data.polygons)


class Part:
    """A generated part: one mesh object at the origin, its colour map, and the matrix from the part's own
    (normalised, as generated) measure to where it stands now, so points picked on the source can be followed."""
    def __init__(self, ob, image, source):
        self.ob, self.image, self.source, self.M = ob, image, source, Matrix.Identity(4)

    def apply(self, m):
        self.ob.data.transform(m); self.M = m @ self.M; return self

    def bounds(self):
        co = np.array([v.co[:] for v in self.ob.data.vertices]); return co.min(0), co.max(0)

    def fit(self, w=None, d=None, h=None):
        """Scale to a width, depth and height (any left out follow the mean of the others), the middle on
        x = y = 0, the foot on z = 0."""
        lo, hi = self.bounds(); size = hi - lo; want = (w, d, h)
        given = [want[i] / size[i] for i in range(3) if want[i]]
        k = [want[i] / size[i] if want[i] else sum(given) / len(given) for i in range(3)]
        m = Matrix.Diagonal((k[0], k[1], k[2], 1)) @ Matrix.Translation(Vector((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
        return self.apply(m)

    def place(self, at, turn=0):
        return self.apply(Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(turn), 4, 'Z'))

    def point(self, p): return self.M @ Vector(p)

    def copy(self):
        ob = self.ob.copy(); ob.data = self.ob.data.copy(); bpy.context.scene.collection.objects.link(ob)
        p = Part(ob, self.image, self.source); p.M = self.M.copy(); return p


def load(rel, budget, keep=None):
    """Import a generated part, join it into one object, drop faces 'keep' rejects (by face centre, in the
    part's own measure), and bring it under its triangle budget."""
    path = KIT / rel; before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(path))
    new = [o for o in bpy.data.objects if o not in before]; meshes = [o for o in new if o.type == 'MESH']
    for o in meshes:
        world = o.matrix_world.copy(); o.parent = None; o.matrix_world = world
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    for o in new:
        if o != ob and o.name in bpy.data.objects: bpy.data.objects.remove(o, do_unlink=True)
    mat = ob.data.materials[0]; image = None
    bsdf = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    for link in bsdf.inputs['Base Color'].links:
        node = link.from_node
        while node.type != 'TEX_IMAGE' and node.inputs and node.inputs[0].links: node = node.inputs[0].links[0].from_node
        if node.type == 'TEX_IMAGE': image = node.image
    if keep:
        bm = bmesh.new(); bm.from_mesh(ob.data)
        gone = [f for f in bm.faces if not keep(f.calc_center_median())]
        bmesh.ops.delete(bm, geom=gone, context='FACES'); bm.to_mesh(ob.data); bm.free()
    # The importer splits every vertex at a seam; a collapse over such a mesh tears it to pieces (a whole
    # hut kept only its roof), so the seams are welded first (the UVs stay per corner) and its own normals dropped.
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(ob.data); bm.free()
    bpy.context.view_layer.objects.active = ob; ob.select_set(True); bpy.ops.mesh.customdata_custom_splitnormals_clear()
    source = tris(ob)
    if source > budget:
        m = ob.modifiers.new('Budget', 'DECIMATE'); m.ratio = budget / source
        bpy.context.view_layer.objects.active = ob; bpy.ops.object.modifier_apply(modifier=m.name)
    print('PART', rel, source, '->', tris(ob), flush=True)
    return Part(ob, image, path)


def split(part, take, name):
    """Take the faces 'take' accepts (by face centre, in the part's current measure) out into an object of their own."""
    ob = part.ob
    other = ob.copy(); other.data = ob.data.copy(); other.name = other.data.name = name; bpy.context.scene.collection.objects.link(other)
    for target, drop in ((ob, take), (other, lambda c: not take(c))):
        bm = bmesh.new(); bm.from_mesh(target.data)
        gone = [f for f in bm.faces if drop(f.calc_center_median())]; bmesh.ops.delete(bm, geom=gone, context='FACES'); bm.to_mesh(target.data); bm.free()
    p = Part(other, part.image, part.source); p.M = part.M.copy(); return p


# ---- procedural bits: flat swatches and a snow cell
class Swatches:
    def __init__(self): self.colours = {}
    def uv(self, colour):
        if colour not in self.colours: self.colours[colour] = len(self.colours)
        i = self.colours[colour]; return ((i % 8) + .5) / 8, ((i // 8) + .5) / 8


def mesh(name, verts, faces, uvs):
    """faces: lists of vertex indices; uvs: per face, a (u, v) per corner, already in the atlas."""
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in verts], [], [tuple(f) for f in faces]); me.update()
    layer = me.uv_layers.new(name='UVMap')
    for f, uv in zip(me.polygons, uvs):
        for corner in range(f.loop_total): layer.data[f.loop_start + corner].uv = uv[corner]
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); return ob


class Shape:
    """Faces gathered with their swatch or snow-cell UVs; becomes one object."""
    def __init__(self, sw): self.sw, self.v, self.f, self.uv, self.cell = sw, [], [], [], []
    def face(self, pts, colour=None, uvs=None, cell='swatch'):
        base = len(self.v); self.v += [tuple(p) for p in pts]; self.f.append(list(range(base, base + len(pts))))
        self.uv.append(uvs if uvs else [self.sw.uv(colour)] * len(pts)); self.cell.append(cell)
    def box(self, centre, size, colour, turn=0):
        c, s = Vector(centre), Vector(size) / 2; r = Matrix.Rotation(math.radians(turn), 3, 'Z')
        P = [c + r @ Vector((sx * s.x, sy * s.y, sz * s.z)) for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
        for q in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)): self.face([P[i] for i in q], colour)
    def bar(self, a, b, width, colour):
        """A square bar from a to b, at any slant."""
        a, b = Vector(a), Vector(b); axis = (b - a).normalized()
        p1 = axis.cross(Vector((0, 0, 1))); p1 = (p1 if p1.length > 1e-4 else Vector((1, 0, 0))).normalized(); p2 = axis.cross(p1).normalized()
        if p1.cross(p2).dot(axis) < 0: p2 = -p2
        h = width / 2; P = [(a if sz < 0 else b) + p1 * sx * h + p2 * sy * h for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
        for q in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)): self.face([P[i] for i in q], colour)
    def plate(self, c, u, v, colour):
        """A flat quad about c spanning +-u and +-v; it faces u x v."""
        c, u, v = Vector(c), Vector(u), Vector(v); self.face([c - u - v, c + u - v, c + u + v, c - u + v], colour)
    def object(self, name, cells):
        uvs = []
        for uv, cell in zip(self.uv, self.cell):
            x0, y0, w, h = cells[cell]; uvs.append([((x0 + u * w) / ATLAS, (y0 + v * h) / ATLAS) for u, v in uv])
        return mesh(name, self.v, self.f, uvs)


# ---- the atlas
def pixels(image, w, h):
    img = image.copy(); img.scale(w, h); px = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(px); bpy.data.images.remove(img)
    return px.reshape(h, w, 4)


def snow_cell(size):
    """Packed snow: near white with a cold, soft mottle (so a cap is not one flat colour)."""
    r = np.random.default_rng(17); n = np.zeros((size, size), np.float32)
    for octave, amp in ((8, .5), (16, .3), (32, .2)):
        g = r.random((octave + 1, octave + 1)).astype(np.float32)
        x = np.linspace(0, octave, size, endpoint=False); i = x.astype(int); f = x - i; f = f * f * (3 - 2 * f)
        a = g[i][:, i] * (1 - f)[None, :] + g[i][:, i + 1] * f[None, :]; b = g[i + 1][:, i] * (1 - f)[None, :] + g[i + 1][:, i + 1] * f[None, :]
        n += amp * (a * (1 - f)[:, None] + b * f[:, None])
    out = np.ones((size, size, 4), np.float32)
    out[..., 0] = .84 + .08 * n; out[..., 1] = .87 + .07 * n; out[..., 2] = .93 + .05 * n
    return out


class Atlas:
    def __init__(self, name): self.name, self.cells = name, {}
    def claim(self, key, span=1):
        """span x span cells, the first free place row by row."""
        if key in self.cells: return self.cells[key]
        per = ATLAS // CELL; taken = set()
        for x, y, w, h in self.cells.values():
            for dx in range(w // CELL):
                for dy in range(h // CELL): taken.add((x // CELL + dx, y // CELL + dy))
        for row in range(per):
            for col in range(per - span + 1):
                if all((col + dx, row + dy) not in taken for dx in range(span) for dy in range(span)) and row + span <= per:
                    self.cells[key] = (col * CELL, row * CELL, span * CELL, span * CELL); return self.cells[key]
        raise RuntimeError('atlas full')
    def move_uvs(self, part, key):
        """The part's own 0..1 map lands in the padded inside of its cell."""
        x, y, w, h = self.cells[key]; x, y, w, h = x + PAD, y + PAD, w - 2 * PAD, h - 2 * PAD
        uv = part.ob.data.uv_layers.active.data
        a = np.empty(len(uv) * 2, np.float32); uv.foreach_get('uv', a); a = a.reshape(-1, 2)
        a[:, 0] = (x + np.clip(a[:, 0], 0, 1) * w) / ATLAS; a[:, 1] = (y + np.clip(a[:, 1], 0, 1) * h) / ATLAS
        uv.foreach_set('uv', a.ravel())
    def bake(self, sources, swatches):
        out = np.zeros((ATLAS, ATLAS, 4), np.float32); out[..., 3] = 1
        for key, image in sources.items():
            x, y, w, h = self.cells[key]
            out[y:y + h, x:x + w] = np.pad(pixels(image, w - 2 * PAD, h - 2 * PAD), ((PAD, PAD), (PAD, PAD), (0, 0)), mode='edge')
        if 'swatch' in self.cells:
            x, y, w, h = self.cells['swatch']; b = w // 8
            for colour, i in swatches.colours.items():
                cx, cy = x + (i % 8) * b, y + (i // 8) * b; out[cy:cy + b, cx:cx + b, :3] = colour
        if 'snow' in self.cells:
            x, y, w, h = self.cells['snow']; out[y:y + h, x:x + w] = snow_cell(w)
        image = bpy.data.images.new(self.name + ' atlas', ATLAS, ATLAS, alpha=False)
        image.pixels.foreach_set(out.ravel()); image.pack()
        return image


def atlas_material(name, image, rough=.62):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; bsdf = nt.nodes['Principled BSDF']
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = image; nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = rough; bsdf.inputs['Metallic'].default_value = 0; return m


def join(objects, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects: o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]; bpy.ops.object.join(); ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name; return ob


def unify(ob, material):
    ob.data.materials.clear(); ob.data.materials.append(material)
    for p in ob.data.polygons: p.material_index = 0
    while len(ob.data.uv_layers) > 1: ob.data.uv_layers.remove(ob.data.uv_layers[-1])


def pivot(ob, at):
    """Move an object's origin to 'at' (its mesh is then about the pivot) and record the pivot in Unity's measure."""
    ob.data.transform(Matrix.Translation(-Vector(at))); ob.location = Vector(at); ob['pivot'] = unity(at)


def marker(name, at, **extras):
    e = bpy.data.objects.new(name, None); e.location = Vector(at); bpy.context.scene.collection.objects.link(e)
    e['at'] = unity(at)
    for k, v in extras.items(): e[k] = v
    return e


# ---- snow on top of things
def snow_cap(target, sw, floor, step=.10, deep=.11, margin=.05):
    """A layer of snow over whatever of 'target' is seen from above (higher than 'floor'), a lip folded over its
    edges, and icicles hanging from the lip. Returns a Shape."""
    bm = bmesh.new(); bm.from_mesh(target.data); tree = BVHTree.FromBMesh(bm); bm.free()
    co = np.array([v.co[:] for v in target.data.vertices]); lo, hi = co.min(0) - margin, co.max(0) + margin
    nx, ny = int((hi[0] - lo[0]) / step) + 1, int((hi[1] - lo[1]) / step) + 1
    H = np.full((nx, ny), np.nan)
    for i in range(nx):
        for j in range(ny):
            hit = tree.ray_cast(Vector((lo[0] + i * step, lo[1] + j * step, hi[2] + 1)), Vector((0, 0, -1)))
            if hit[0] is not None and hit[0].z > floor and abs(hit[1].z) > .25: H[i, j] = hit[0].z
    ok = ~np.isnan(H)
    # Snow does not take every carved knob: the surface under it is its neighbourhood's median.
    S = H.copy()
    for i in range(nx):
        for j in range(ny):
            if ok[i, j]: S[i, j] = np.nanmedian(H[max(0, i - 1):i + 2, max(0, j - 1):j + 2])
    # How far in from the edge of the covered ground: the layer thins toward the lip.
    edge = np.zeros_like(H)
    for i in range(nx):
        for j in range(ny):
            if not ok[i, j]: continue
            d = 0
            while d < 3 and all(0 <= i + a < nx and 0 <= j + b < ny and ok[i + a, j + b] for a, b in ((d + 1, 0), (-d - 1, 0), (0, d + 1), (0, -d - 1))): d += 1
            edge[i, j] = d
    shape = Shape(sw); top = {}
    for i in range(nx):
        for j in range(ny):
            if ok[i, j]:
                t = deep * (.45 + .55 * edge[i, j] / 3) * (.8 + .4 * rng.random())
                top[i, j] = Vector((lo[0] + i * step, lo[1] + j * step, S[i, j] + t))
    uv = lambda p: ((p.x - lo[0]) / (hi[0] - lo[0]), (p.y - lo[1]) / (hi[1] - lo[1]))
    quads = []; count = {}
    for i in range(nx - 1):
        for j in range(ny - 1):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            # A quad across a step (the awning's front edge under the roof's) would be a wall of snow: not laid.
            if all(k in top for k in q) and max(top[k].z for k in q) - min(top[k].z for k in q) < .35:
                quads.append(q); pts = [top[k] for k in q]; shape.face(pts, uvs=[uv(p) for p in pts], cell='snow')
                for a, b in zip(q, q[1:] + q[:1]): count[frozenset((a, b))] = count.get(frozenset((a, b)), 0) + 1
    hangs = []
    for q in quads:
        mid = sum((top[k] for k in q), Vector()) / 4
        for a, b in zip(q, q[1:] + q[:1]):
            if count[frozenset((a, b))] != 1: continue
            pa, pb = top[a], top[b]; out = (pa + pb) / 2 - mid; out.z = 0; out.normalize()
            da, db = pa + out * .03 - Vector((0, 0, deep * 1.1)), pb + out * .03 - Vector((0, 0, deep * 1.1))
            shape.face([pb, pa, da, db], uvs=[uv(p) for p in (pb, pa, da, db)], cell='snow'); hangs.append((da, db, out))
    for da, db, out in hangs:
        for u in (.3, .8):
            if rng.random() < .5: continue
            p = da.lerp(db, u) + out * .004; length = .05 + .28 * rng.random() ** 1.7; r = .014 + .016 * rng.random(); n = 6
            ring = [p + Vector((r * math.cos(a), r * math.sin(a), 0)) for a in (k * 2 * math.pi / n for k in range(n))]
            tip = p - Vector((0, 0, length))
            for k in range(n): shape.face([ring[(k + 1) % n], ring[k], tip], (.80, .88, .95))
    return shape


def preview_scene(kind):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x, sc.render.resolution_y = 1200, 900
    try: sc.view_settings.view_transform = 'AgX'
    except Exception: pass
    w = bpy.data.worlds.new('night'); sc.world = w; w.use_nodes = True; bg = w.node_tree.nodes['Background']
    bg.inputs[0].default_value = (.10, .12, .17, 1); bg.inputs[1].default_value = .9
    def lamp(name, kind_, at, energy, colour, size=.3):
        l = bpy.data.lights.new(name, kind_); l.energy = energy; l.color = colour
        if kind_ in ('POINT', 'SPOT'): l.shadow_soft_size = size
        o = bpy.data.objects.new(name, l); o.location = at; sc.collection.objects.link(o); return o
    moon = lamp('moon', 'SUN', (0, 0, 10), 2.2, (.75, .82, 1.0)); moon.rotation_euler = (math.radians(50), 0, math.radians(-35))
    lamp('fill', 'POINT', (-4, -5, 3), 900, (1, .9, .8))
    lamp('rim', 'POINT', (4, 4, 4), 500, (.7, .8, 1))
    ground = bpy.data.meshes.new('ground'); ground.from_pydata([(-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new('ground', ground); sc.collection.objects.link(g)
    gm = bpy.data.materials.new('ground'); gm.use_nodes = True; b = gm.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (.55, .58, .64, 1) if kind == 'stall' else (.09, .05, .04, 1); b.inputs['Roughness'].default_value = .9; ground.materials.append(gm)
    cam = bpy.data.cameras.new('cam'); cam.lens = 35; co = bpy.data.objects.new('cam', cam); sc.collection.objects.link(co); sc.camera = co
    return co, lamp


def shoot(co, name, at, target):
    PREVIEWS.mkdir(parents=True, exist_ok=True)
    co.location = Vector(at); co.rotation_euler = (Vector(target) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.render.filepath = str(PREVIEWS / (name + '.png')); bpy.ops.render.render(write_still=True)


def export(objects, path, record):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects: o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(path), export_format='GLB', use_selection=True, export_yup=True, export_apply=True,
                              export_image_format='JPEG', export_jpeg_quality=88, export_texcoords=True, export_normals=True,
                              export_materials='EXPORT', export_cameras=False, export_lights=False, export_extras=True,
                              export_animations=False, export_tangents=False)
    data = path.read_bytes(); size = int.from_bytes(data[12:16], 'little'); doc = json.loads(data[20:20 + size])
    names = [m['name'] for m in doc['meshes']]
    assert names[0] == record['body'], 'mesh 0 must be the still body, got ' + str(names)
    for m in doc['meshes']: assert len(m['primitives']) == 1, m['name'] + ' has more than one primitive'
    record['meshes'] = names; record['runtime_sha256'] = hashlib.sha256(data).hexdigest(); record['bytes'] = len(data)
    path.with_suffix('.json').write_text(json.dumps(record, indent=2) + '\n'); print('EXPORTED', path, json.dumps(record), flush=True)


def size_of(ob):
    co = np.array([v.co[:] for v in ob.data.vertices]); lo, hi = co.min(0), co.max(0)
    return [round(float(hi[0] - lo[0]), 3), round(float(hi[2]), 3), round(float(hi[1] - lo[1]), 3)]


# =====================================================================================================
def stall():
    """Front -Y. The server's boxes (Server/export_map.py; there, x right and z out of the front): the hut
    x -1.5..1.5, y -0.5..1.4, 3.3 m; the counter x -1.5..1.5, y -1.54..-0.5, its top 0.75 m; cups are set on it
    at y = -1.36, x = ±0.23, ±0.69, ±1.15, and one buys from y = -2.0. Everything solid keeps inside those."""
    bpy.ops.wm.read_factory_settings(use_empty=True); sw = Swatches(); at = Atlas('Market stall'); sources = {}
    frame = load('kit217/stall_frame.glb', 6000).fit(w=3.0, d=1.9, h=3.55).place((0, .45, 0))
    counter = load('kit217b/stall_counter.glb', 2600).fit(w=1.5, d=1.0, h=.75).place((-.75, -1.04, 0))
    counters = [counter, counter.copy().place((1.5, 0, 0))]
    shelf = load('kit217/stall_shelf.glb', 3400).fit(h=1.75).place((0, 1.12, .12))
    urn = load('kit217/stall_urn.glb', 2000).fit(h=.55).place((-1.05, -.86, .75))
    # The awning without its curtain rod and the post at its end (it is held by the hut).
    awning = load('kit217/stall_awning.glb', 1800, keep=lambda c: c.z > -.22 and c.x < .40).fit(w=3.1, d=1.05, h=.62).place((0, -1.02, 1.80))
    lantern = load('kit217/stall_lantern.glb', 1200).fit(h=.46).place((1.30, -1.28, 1.33))
    # The sign stands on the awning's front slope, its foot in the snow (the cap is laid after it, up to it), so it
    # reads as the stall's crest from the path; its chains and the scroll they hung from go, and two iron rods tie
    # its back to the hut's king post behind (fixed to the awning's front edge it broke the snow and floated).
    bm = bmesh.new(); bm.from_mesh(awning.ob.data); canvas = BVHTree.FromBMesh(bm); bm.free(); SIGN_Y = -1.25
    foot = canvas.ray_cast(Vector((0, SIGN_Y, 5)), Vector((0, 0, -1)))[0].z
    sign = load('kit217/stall_signboard.glb', 1000, keep=lambda c: c.z < .07).fit(w=.96).place((0, SIGN_Y, foot - .03))
    menu = load('kit217/stall_menu.glb', 900).fit(h=1.35).place((2.05, -1.55, 0), turn=-28)
    crates = load('kit217/stall_crates.glb', 1700).fit(h=.95).place((-1.98, -.35, 0), turn=12)
    parts = [frame, *counters, shelf, urn, awning, lantern, sign, menu, crates]
    for p in parts: at.claim(p.source.stem, 2 if p.source.stem == 'stall_frame' else 1); sources[p.source.stem] = p.image
    at.claim('swatch'); at.claim('snow')
    for p in parts: at.move_uvs(p, p.source.stem)
    covers = Shape(sw); brass = (.72, .52, .20)
    # The dresser's back was generated as broken glass, and the hut is open behind it: a walnut board.
    slo, shi = shelf.bounds(); covers.box((0, shi[1] + .012, (slo[2] + shi[2]) / 2), (shi[0] - slo[0] - .04, .02, shi[2] - slo[2] - .02), (.20, .10, .055))
    # An enamel plate over the sign's glass, which was generated broken (the game letters the plate), in a brass rim.
    a, b = sign.point((-.32, -.025, -.38)), sign.point((.30, -.025, .064)); c = (a + b) / 2; pw, ph = b.x - a.x, b.z - a.z; face = min(a.y, b.y)
    covers.box((c.x, face - .010, c.z), (pw, .014, ph), (.05, .16, .14))
    for dz in (-1, 1): covers.box((c.x, face - .014, c.z + dz * (ph / 2 + .012)), (pw + .05, .018, .026), brass)
    for dx in (-1, 1): covers.box((c.x + dx * (pw / 2 + .012), face - .014, c.z), (.026, .018, ph + .05), brass)
    slo, shi = sign.bounds(); iron = (.06, .055, .05)
    bm = bmesh.new(); bm.from_mesh(frame.ob.data); hut = BVHTree.FromBMesh(bm); bm.free()
    post = hut.ray_cast(Vector((0, -3, slo[2] + .58)), Vector((0, 1, 0)))[0]
    if post is not None:
        for dx in (-1, 1):
            back = Vector((dx * .30, shi[1] - .004, post.z)); covers.bar(back, post + Vector((dx * .03, .03, 0)), .016, iron)
            covers.box(back + Vector((0, .006, 0)), (.055, .012, .055), iron)
    sign_face = marker('sign_face', (c.x, face - .02, c.z), normal=unity((0, -1, 0)), size=[round(pw - .10, 3), round(ph - .08, 3)])
    # The easel's chalk board, lettered by the game too.
    m0, m1 = menu.point((-.176, -.03, -.08)), menu.point((.176, -.03, .35))
    board = marker('menu_face', (m0 + m1) / 2, normal=unity(Matrix.Rotation(math.radians(-28), 3, 'Z') @ Vector((0, -1, 0))),
                   size=[round(.352 * 1.35 / .951 * .9, 3), round((m1.z - m0.z) * .9, 3)])
    # The lantern's flame, a mesh of its own (it flickers), and the points the game hangs a light and steam on.
    flame = Shape(sw); fc = lantern.point((0, 0, -.06)); n = 6; hot = (1.0, .80, .42)
    ring = [fc + Vector((.016 * math.cos(t), .016 * math.sin(t), 0)) for t in (k * 2 * math.pi / n for k in range(n))]
    for k in range(n):
        flame.face([ring[k], ring[(k + 1) % n], fc + Vector((0, 0, .055))], hot); flame.face([ring[(k + 1) % n], ring[k], fc - Vector((0, 0, .018))], hot)
    body = join([p.ob for p in parts], 'MarketStall')
    snow = snow_cap(body, sw, floor=1.95)
    image = at.bake(sources, sw); mat = atlas_material('Market stall', image)
    body = join([body, snow.object('Stall snow', at.cells), covers.object('Stall covers', at.cells)], 'MarketStall'); unify(body, mat)
    flame_ob = flame.object('stall_flame', at.cells); unify(flame_ob, mat); pivot(flame_ob, fc)
    steam = marker('samovar_steam', urn.point((0, 0, .44)))
    light = marker('lantern_light', fc + Vector((0, 0, .03)))
    record = dict(source='Meshy kit217/kit217b parts kitbashed by Authoring/kit217/build.py', body='MarketStall',
                  parts={p.source.stem: hashlib.sha256(p.source.read_bytes()).hexdigest()[:16] for p in parts},
                  runtime_triangles=tris(body) + tris(flame_ob), size=size_of(body), height=size_of(body)[1], texture_size=[ATLAS, ATLAS])
    export([body, flame_ob, steam, light, sign_face, board], ROOT / 'Mod/Grounds/MarketStall.glb', record)
    if '--no-previews' not in ARGS:
        co, lamp = preview_scene('stall')
        lamp('lantern', 'POINT', tuple(fc), 40, (1, .7, .4)); lamp('inside', 'POINT', (0, .3, 1.9), 120, (1, .75, .45))
        shoot(co, 'stall-front', (0, -6.2, 1.7), (0, 0, 1.4))
        shoot(co, 'stall-left', (-4.6, -4.6, 2.0), (0, -.3, 1.3))
        shoot(co, 'stall-right', (4.8, -4.2, 1.8), (0, -.3, 1.3))
        shoot(co, 'stall-buyer', (.3, -2.6, 1.45), (0, -.6, 1.0))
        shoot(co, 'stall-above', (-3.5, -4.0, 5.5), (0, 0, 2.2))
        shoot(co, 'stall-back', (3.5, 5.0, 2.4), (0, 0, 1.6))


# =====================================================================================================
def booth():
    """Front -Y, toward the hall; the DJ stands a metre behind the middle (Mod/StageProps.cs). On a walnut deck
    laid over the desk two turntables and the mixer face the DJ, with a lamp and a microphone; at the front of
    the deck a pair of meters faces the hall, their needles following the DJ's sound."""
    bpy.ops.wm.read_factory_settings(use_empty=True); sw = Swatches(); at = Atlas('DJ booth'); sources = {}
    PLINTH, DECK = .10, .90
    desk = load('kit217/dj_desk.glb', 5200).fit(w=2.0, h=1.0).place((0, 0, PLINTH))
    tt = load('kit217/dj_turntable.glb', 2600)
    # The platter (with its record) comes away from the turntable's plinth, to turn about its own axis.
    co = np.array([v.co[:] for v in tt.ob.data.vertices]); disc = co[(co[:, 2] > .06) & (co[:, 0] < .15)]
    cy = (disc[:, 1].min() + disc[:, 1].max()) / 2; R = (disc[:, 1].max() - disc[:, 1].min()) / 2; cx = disc[:, 0].min() + R
    print('PLATTER centre', cx, cy, 'radius', R, flush=True)
    platter = split(tt, lambda c: c.z > .055 and (c.x - cx) ** 2 + (c.y - cy) ** 2 < (R * 1.02) ** 2, 'platter')
    decks = [(tt, platter), (tt.copy(), platter.copy())]
    k = .42 / (co[:, 0].max() - co[:, 0].min()); lo, hi = co.min(0), co.max(0)
    norm = Matrix.Diagonal((k, k, k, 1)) @ Matrix.Translation(Vector((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
    axes = {}
    for (plinth, plat), side in zip(decks, (-1, 1)):
        m = Matrix.Translation(Vector((side * .47, .06, DECK))) @ Matrix.Rotation(math.pi, 4, 'Z') @ norm
        plinth.apply(m); plat.apply(m); axes[side] = m @ Vector((cx, cy, 0))
    mixer = load('kit217/dj_mixer.glb', 2600).fit(w=.38).place((0, .08, DECK), turn=180)
    lamp_ = load('kit217/dj_lamp.glb', 1500, keep=lambda c: c.y < .2).fit(h=.44).place((-.50, .36, DECK), turn=10)
    mic = load('kit217/dj_microphone.glb', 1400).fit(h=.34).place((.52, .36, DECK), turn=190)
    records = load('kit217b/dj_records.glb', 2400).fit(w=.52).place((1.32, -.42, 0), turn=-18)
    parts = [desk, mixer, lamp_, mic, records] + [p for pair in decks for p in pair]
    for p in parts: at.claim(p.source.stem, 2 if p.source.stem == 'dj_desk' else 1); sources[p.source.stem] = p.image
    at.claim('swatch')
    for p in parts: at.move_uvs(p, p.source.stem)
    proc = Shape(sw); walnut, brass, black, cream = (.16, .075, .04), (.72, .52, .20), (.03, .03, .03), (.93, .86, .62)
    dlo, dhi = desk.bounds()
    proc.box((0, 0, PLINTH / 2), (dhi[0] - dlo[0] + .10, dhi[1] - dlo[1] + .10, PLINTH), walnut)
    proc.box((0, 0, PLINTH - .03), (dhi[0] - dlo[0] + .13, dhi[1] - dlo[1] + .13, .025), brass)
    # The desk is a crescent with nothing to set anything on: a walnut deck with a brass edge goes over it.
    proc.box((0, .10, DECK - .02), (1.50, .70, .04), walnut)
    proc.box((0, -.255, DECK - .02), (1.36, .02, .045), brass)
    # The records' crate was lettered in nonsense on its front: a plain enamel panel in a brass rim covers it.
    t = -18; c = records.point((0, -.356, -.105)); s = .52 / .958
    proc.box(c, (.76 * s, .012, .22 * s), (.06, .15, .13), turn=t)
    for dz in (-1, 1): proc.box(records.point((0, -.362, -.105 + dz * .115)), (.78 * s, .012, .014), brass, turn=t)
    # Meters: a small cabinet on the crest of the desk's front in the desk's own dress (green enamel, brass, a
    # walnut cap), two dials toward the hall (behind the crest the hall would not see them). Each dial has an arc
    # of ticks over the needle's swing (48 degrees either side, Mod/StageProps.cs) with the loud end red, at the
    # hall's right, where the needle goes when the DJ is loud.
    bm = bmesh.new(); bm.from_mesh(desk.ob.data); tree = BVHTree.FromBMesh(bm); bm.free()
    seat = max(tree.ray_cast(Vector((x, y, 3)), Vector((0, 0, -1)))[0].z for x in (-.2, 0, .2) for y in (-.40, -.36, -.32))
    enamel, ink, red = (.05, .15, .13), (.10, .08, .07), (.70, .09, .06)
    W, D, H, y0 = .40, .085, .165, -.36; z0 = seat + .014; mc = Vector((0, y0, z0 + H / 2))
    proc.box((0, y0, seat + .007), (W + .03, D + .03, .014), brass)                       # plinth
    proc.box(mc, (W, D, H), enamel)                                                      # body
    proc.box((0, y0, z0 + H + .004), (W + .012, D + .012, .008), brass)                  # brass under the cap
    proc.box((0, y0, z0 + H + .017), (W + .03, D + .03, .018), walnut)                   # walnut cap
    for dx in (-1, 1):
        proc.box((dx * (W / 2 + .002), y0, mc.z), (.008, D + .006, H), brass)            # brass corner strips
        for dy in (-1, 1): proc.box((dx * (W / 2 - .02), y0 + dy * (D / 2 - .015), seat - .004), (.022, .022, .012), brass)  # feet
    proc.box((0, y0 + D / 2 + .002, mc.z - .004), (W - .06, .006, H - .05), walnut)       # the DJ's side: a walnut panel
    proc.box((0, y0 + D / 2 + .006, mc.z + .03), (.10, .004, .022), brass)                # with a little brass plate
    front = y0 - D / 2; needles = []
    for side, name in ((-1, 'needle_l'), (1, 'needle_r')):
        fc = Vector((side * .094, front, mc.z + .006)); fw, fh = .150, .112
        proc.plate(fc + Vector((0, -.001, 0)), (fw / 2, 0, 0), (0, 0, fh / 2), cream)
        for dz in (-1, 1): proc.box(fc + Vector((0, -.004, dz * (fh / 2 + .006))), (fw + .024, .008, .012), brass)
        for dx in (-1, 1): proc.box(fc + Vector((dx * (fw / 2 + .006), -.004, 0)), (.012, .008, fh + .024), brass)
        pv = fc + Vector((0, -.0045, -fh / 2 + .014)); R = .074; face = fc.y - .0018
        def arc(deg, r, lift=0.0):
            t = math.radians(deg); return Vector((pv.x + r * math.sin(t), face - lift, pv.z + r * math.cos(t)))
        for k in range(12):                                                              # the arc, the red end wider
            a0, a1 = -48 + 8 * k, -40 + 8 * k; hot = a0 >= 24; r0, r1 = (R, R + .009) if hot else (R, R + .0024)
            p = [arc(a0, r0), arc(a1, r0), arc(a1, r1), arc(a0, r1)]; proc.face(p, red if hot else ink)
        for k in range(13):                                                              # ticks, the long ones every 24 degrees
            deg = -48 + 8 * k; big = k % 3 == 0; t = math.radians(deg); side_ = Vector((math.cos(t), 0, -math.sin(t))) * (.0014 if big else .0009)
            a, b = arc(deg, R + (.016 if big else .010), .0002), arc(deg, R + .0024, .0002)
            proc.face([b - side_, b + side_, a + side_, a - side_], red if deg >= 24 else ink)
        proc.plate(fc + Vector((0, -.0012, -fh / 2 + .022)), (.022, 0, 0), (0, 0, .0035), ink)   # the maker's line under the arc
        n = Shape(sw); L = .082
        n.face([pv + Vector((-.0028, 0, -.004)), pv + Vector((.0028, 0, -.004)), pv + Vector((.0009, 0, L)), pv + Vector((-.0009, 0, L))], black)
        n.face([pv + Vector((-.0009, .001, L)), pv + Vector((.0009, .001, L)), pv + Vector((.0028, .001, -.004)), pv + Vector((-.0028, .001, -.004))], black)
        needles.append((n, pv, name))
        proc.box(Vector((pv.x, pv.y - .003, pv.z)), (.014, .004, .014), black)              # the pivot's cap, in front of the needle's foot
    image = at.bake(sources, sw); mat = atlas_material('DJ booth', image, .5)
    body = join([desk.ob, decks[0][0].ob, decks[1][0].ob, mixer.ob, lamp_.ob, mic.ob, records.ob, proc.object('booth covers', at.cells)], 'DjBooth'); unify(body, mat)
    moving = []
    for (plinth, plat), side, name in zip(decks, (-1, 1), ('platter_l', 'platter_r')):
        plat.ob.name = plat.ob.data.name = name; unify(plat.ob, mat); pivot(plat.ob, axes[side]); moving.append(plat.ob)
    for n, pv, name in needles:
        ob = n.object(name, at.cells); unify(ob, mat); pivot(ob, pv); moving.append(ob)
    lamp_light = marker('lamp_light', lamp_.point((0, -.30, .20)))
    record = dict(source='Meshy kit217/kit217b parts kitbashed by Authoring/kit217/build.py', body='DjBooth',
                  parts={p.source.stem: hashlib.sha256(p.source.read_bytes()).hexdigest()[:16] for p in parts},
                  runtime_triangles=tris(body) + sum(tris(o) for o in moving), size=size_of(body), height=size_of(body)[1], texture_size=[ATLAS, ATLAS])
    export([body, *moving, lamp_light], ROOT / 'Mod/StageProps/DjBooth.glb', record)
    if '--no-previews' not in ARGS:
        co, lamp = preview_scene('booth')
        lamp('key', 'POINT', (0, .75, 2.2), 150, (1, .86, .66)); lamp('wash', 'POINT', (0, -1.0, .5), 120, (1, .36, .58))
        shoot(co, 'booth-hall', (.4, -4.2, 1.3), (0, 0, .8))
        shoot(co, 'booth-left', (-3.0, -2.8, 1.9), (0, 0, .8))
        shoot(co, 'booth-dj', (.3, 1.6, 1.75), (0, -.1, .85))
        shoot(co, 'booth-above', (0, -1.2, 3.2), (0, 0, .8))
        shoot(co, 'booth-meters', (.2, -1.6, 1.45), (0, -.36, 1.15))


def speaker():
    bpy.ops.wm.read_factory_settings(use_empty=True); p = load('kit217b/dj_speaker.glb', 6000).fit(h=1.45)
    img = p.image.copy(); img.scale(1024, 1024); img.pack()
    unify(p.ob, atlas_material('Speaker', img, .5)); p.ob.name = p.ob.data.name = 'Speaker'
    record = dict(source='Meshy kit217b/dj_speaker.glb via Authoring/kit217/build.py', body='Speaker', source_sha256=hashlib.sha256(p.source.read_bytes()).hexdigest(),
                  runtime_triangles=tris(p.ob), height=1.45, size=size_of(p.ob), texture_size=[1024, 1024])
    export([p.ob], ROOT / 'Mod/StageProps/Speaker.glb', record)


if ONLY in ('all', 'stall'): stall()
if ONLY in ('all', 'booth'): booth()
if ONLY in ('all', 'speaker'): speaker()
print('KIT217 DONE', flush=True)
