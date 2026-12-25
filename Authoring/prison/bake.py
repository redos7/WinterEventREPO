"""Run by room.py --bake [--size 4096] [--samples 256] [--keep DIR] [--out Map/Prison.glb]: light and colour into three sheets,
moving parts as nodes of their own, and the GLB for the game. Nodes: Rock, Rest, Snow, Glow.*, Crack<place>.<stage>, Seam<place>.<ring>,
Door, Lantern, LeverArm, Cart, Flap0/1, Pile0-5, Prop.*."""
import numpy as np
from mathutils.bvhtree import BVHTree

SIZE, SPP = int(arg('--size', '4096')), int(arg('--samples', '256'))
KEEP = pathlib.Path(arg('--keep', str(ROOT / 'Authoring/prison/baked'))); KEEP.mkdir(parents=True, exist_ok=True)
GAIN = 1.52


# ---- cracks: thin ribbons laid on the coal of each place, four stages from the middle outwards
def cracks():
    deps = bpy.context.evaluated_depsgraph_get()
    for i, f in enumerate(L['faces']):
        x, y, z = f['at']; bm = bmesh.new()
        for o in bpy.data.objects:
            if o.type == 'MESH' and (o.name.startswith(f'Seam{i}_') or o.name == 'Face'): bm.from_mesh(o.data)
        tree = BVHTree.FromBMesh(bm); bm.free(); q = random.Random(100 + i); ends = [((0., 0.), q.uniform(0, math.tau)) for _ in range(3)]
        for stage in range(1, 5):
            bm = bmesh.new(); grown = []
            for (a, b), way in ends + ([(ends[q.randrange(len(ends))][0], q.uniform(0, math.tau))] if stage > 1 else []):
                path = [(a, b)]; n = q.randint(8, 13)
                for k in range(n):
                    way += q.gauss(0, .55) * (1 if k % 3 == 0 else .2); a, b = a + math.cos(way) * .027, b + math.sin(way) * .027; path.append((a, b))
                hits = [tree.ray_cast(Vector((x + a, z - 1.4, y + b)), Vector((0, 1, 0))) for a, b in path]; last = None
                for k, (h, nrm, *_) in enumerate(hits):
                    if h is None: last = None; continue
                    d = Vector((path[min(k + 1, n)][0] - path[max(k - 1, 0)][0], 0, path[min(k + 1, n)][1] - path[max(k - 1, 0)][1])).normalized()
                    w = (.0085 - .0012 * stage) * (1 - .8 * k / n); side = Vector((-d.z, 0, d.x)) * w; at = h - Vector((0, .007, 0))
                    now = (bm.verts.new(at - side), bm.verts.new(at + side))
                    if last and (last[2] - h).length < .11: bm.faces.new((last[0], last[1], now[1], now[0]))
                    last = (*now, h)
                grown.append((path[-1], way))
                if q.random() < .6: grown.append((path[n // 2], way + q.choice((-1, 1)) * q.uniform(.6, 1.2)))
            q.shuffle(grown); ends = grown[:3 + stage // 2]
            for v in [v for v in bm.verts if not v.link_faces]: bm.verts.remove(v)
            me = finish(bm, f'Crack{i}_{stage}', 'crack').data; bm = bmesh.new(); bm.from_mesh(me)
            for face in bm.faces:
                if face.normal.y > 0: face.normal_flip()
            bm.to_mesh(me); bm.free()
M['crack'] = flat('Crack', (.30, .36, .45), 1.)
cracks()


# ---- the things that are thrown, held or handed over: lit by a light of their own, far away
AT = Vector((0, -60, 0))
def prop(name, at, make):
    before = set(bpy.data.objects); make(); new = [o for o in bpy.data.objects if o not in before]
    for o in new: o['prop'] = name; o.matrix_world = Matrix.Translation(AT + Vector(at)) @ o.matrix_world
    PIVOT['Prop.' + name] = AT + Vector(at)
PIVOT = {}
def nut():
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.)
    for v in bm.verts:
        p = v.co.copy(); seam = math.exp(-(p.x / .10) ** 2); v.co = Vector((p.x * .86, p.y * .90, p.z * (1.06 + .10 * max(0, p.z) ** 6))) * (1 + .10 * seam + .07 * noise.noise(p * 2.6) + .035 * noise.noise(p * 6))
    finish(bm, 'NutShell', 'gold', True, 2)
def mug():
    rod('MugBody', (0, -.055, 0), (0, .055, 0), .043, 'steel2', 16); ring('MugBody', (0, .055, 0), .043, .004, 'iron', n=20); ring('MugBody', (.055, 0, 0), .030, .006, 'steel2', (0, 0, 1), 16)
for k in range(3): prop(f'Lump{k}', (k * 3, 0, 0), lambda: chunk('LumpRock', (0, 0, 0), 1., 'lump', 40 + k, .9, 26))
prop('Nut', (9, 0, 0), nut); prop('Pick', (12, 0, 0), lambda: pick('HandPick', (0, 0, 0), 0., 1.25)); prop('Mug', (13, 0, 0), mug); prop('Lamp', (14.5, 0, 0), lambda: lamp_shape(0, 0, 0, 1.15))
for o in ((-3, -7, 6), (14, -8, 7), (6, 7, 5), (6, -5, -6)):
    d = bpy.data.lights.new('PropLight', 'AREA'); d.size = 5; d.energy = 900; e = bpy.data.objects.new('PropLight', d); scene.collection.objects.link(e); e.location = AT + Vector(o); e.rotation_euler = (Vector((6, 0, 0)) - Vector(o)).to_track_quat('-Z', 'Y').to_euler()


# ---- which sheet, how fine, and which node each object ends up in
GLOW = dict(LanternGlass='lantern', WallGlass='wall', Flame='flame', Ember='ember', Sky='sky', Icicle='ice', Bulbred='red', Bulbgreen='green', Bulbgold2='gold', Bulbblue='blue', Hay='hay')
ROCK = dict(Floor=1.15, Ceiling=.55, Left=1, Right=1, Back=.6, Shaft=.45, CellFront=1.1, CellSide=.9, NicheFloor=.8, NicheBack=.8, NicheTop=.6, NicheA=.7, NicheB=.7, Arch=1.1, Sill=1.2, Portal=.7, Stone=.7, Drift=1.1)
FINE = dict(Face=.75, Spill=.5, Crumb=.4, Heap=.7, Fir=.5, Wire=.6, Track=.6, Sleeper=.6, Lagging=.6, Beam=.75, Bar=.8, CellBar=1., Keys=1.6, Slate=1.5, Tally=1.5, Chain=.8, Pile=.8, Grate=.5, Flap=.6, Bolt=.6, Candle=1.5, Cheese=2.)
w0 = L['hopper']['size'][0]
PIVOTS = dict(Door=(dx - dw / 2, 0, bz), Lantern=(ax, H - .1, az), LeverArm=(lx, .45, lz), Cart=(cx, 0, cz), Flap0=(hx - w0 / 2 + .06, .29, hz), Flap1=(hx + w0 / 2 - .06, .29, hz))
# The coal in the hopper comes and goes: baked beside the props, or its shadow would stay in the empty hopper.
PILES = AT + Vector((-8, 0, 0)) - P((hx, 0, hz))
def base(o): return o.name.split('.')[0]
def sort(o):
    b = base(o)
    if 'prop' in o: return 'Props', 1., 'Prop.' + o['prop']
    if b.startswith('Crack'): return None, 1, b.replace('_', '.')
    if b in GLOW: return None, 1, 'Glow.' + GLOW[b]
    if b.startswith('Pile'): return 'Props', .5, b
    if b in ('Dark',): return None, 1, 'Dark'
    if b in ROCK: return 'Rock', ROCK[b], 'Snow' if b == 'Drift' else 'Rock'
    if b.startswith('Seam'): return 'Rest', 1.1, b.replace('_', '.')
    node = b if b.startswith('Flap') or b in ('Door', 'LeverArm', 'Cart') else 'Lantern' if b in ('Lantern', 'Chain') else 'Rest'
    return 'Rest', FINE.get(b.rstrip('0123456789'), 1.), node

sheets, loose, nodes = {}, {}, ['']
deps = bpy.context.evaluated_depsgraph_get()
for o in [o for o in bpy.data.objects if o.type == 'MESH' and not o.hide_render]:
    sheet_, fine, node = sort(o)
    me = bpy.data.meshes.new_from_object(o.evaluated_get(deps)); me.transform(o.matrix_world)
    if base(o).startswith('Pile'): me.transform(Matrix.Translation(PILES))
    n = bpy.data.objects.new('Bake', me); scene.collection.objects.link(n)
    for attr, value, kind in (('fine', fine, 'FLOAT'), ('node', nodes.index(node) if node in nodes else (nodes.append(node), len(nodes) - 1)[1], 'INT')):
        a_ = me.attributes.new(attr, kind, 'FACE'); a_.data.foreach_set('value', [value] * len(me.polygons))
    (sheets if sheet_ else loose).setdefault(sheet_ or node, []).append(n); bpy.data.objects.remove(o, do_unlink=True)

def join(obs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    if len(obs) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active; ob.name = ob.data.name = name; return ob
joined = {k: join(v, 'Sheet.' + k) for k, v in sheets.items()}; loose = {k: join(v, k) for k, v in loose.items()}
for o in loose.values():
    if o.name.startswith('Glow') or o.name == 'Dark': o.visible_shadow = False
    if o.name.startswith('Crack'): o.hide_render = True


def unwrap(ob, size):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0., area_weight=0., correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
    uv = ob.data.uv_layers.active.data; co = np.empty(len(uv) * 2, np.float32); uv.foreach_get('uv', co)
    fine = np.empty(len(ob.data.polygons), np.float32); ob.data.attributes['fine'].data.foreach_get('value', fine)
    loops = np.empty(len(ob.data.polygons), np.int32); ob.data.polygons.foreach_get('loop_total', loops)
    co = co.reshape(-1, 2) * np.repeat(fine, loops)[:, None]; uv.foreach_set('uv', co.ravel())
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method='ADD', margin=1.5 / size, shape_method='AABB'); bpy.ops.object.mode_set(mode='OBJECT')


def developed(image, name, size):
    """The raw light as the picture the game shows: bright parts bent down softly instead of cut off."""
    px = np.empty(size * size * 4, np.float32); image.pixels.foreach_get(px); px = px.reshape(size, size, 4)
    c = np.maximum(px[..., :3], 0) * GAIN; knee = .55; x = np.maximum(c - knee, 0) / (1 - knee)
    c = np.where(c > knee, knee + (1 - knee) * x / (1 + x), c)
    s = np.where(c <= .0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-8), 1 / 2.4) - .055)
    out = bpy.data.images.new('Prison' + name, size, size, alpha=False); out.colorspace_settings.name = 'sRGB'
    px[..., :3] = s; px[..., 3] = 1; out.pixels.foreach_set(px.astype(np.float32).ravel()); out.filepath_raw = str(KEEP / (name + '.png')); out.file_format = 'PNG'; out.save(); return out


scene.cycles.samples = SPP; scene.cycles.use_adaptive_sampling = False; scene.cycles.max_bounces = 6; scene.cycles.use_denoising = True
scene.render.bake.margin = 8; scene.render.bake.margin_type = 'EXTEND'; scene.cycles.sample_clamp_indirect = 4.
made = []
for name, ob in joined.items():
    size = 1024 if name == 'Props' else SIZE; unwrap(ob, size)
    image = bpy.data.images.new('Raw' + name, size, size, alpha=False, float_buffer=True); image.colorspace_settings.name = 'Non-Color'
    for slot in ob.material_slots:
        nt = slot.material.node_tree; t = nt.nodes.get('BakeTarget') or nt.nodes.new('ShaderNodeTexImage'); t.name = 'BakeTarget'; t.image = image; nt.nodes.active = t
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.bake(type='COMBINED'); picture = developed(image, name, size); print('BAKED', name, size, flush=True)
    m = bpy.data.materials.new('Prison' + name); m.use_nodes = True; t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = picture; m.node_tree.links.new(t.outputs[0], m.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
    made.append((ob, m))


# ---- apart again, each with its own origin
def place(name, me):
    at = PIVOT.get(name) or (P(PIVOTS[name]) if name in PIVOTS else None)
    if name.startswith('Seam'): f = L['faces'][int(name[4])]['at']; at = P(f)
    if name.startswith('Pile'): me.transform(Matrix.Translation(-PILES))
    o = bpy.data.objects.new(name, me); me.name = name; scene.collection.objects.link(o)
    if at is not None: me.transform(Matrix.Translation(-at)); o.location = at if not name.startswith('Prop') else Vector((0, 0, 0))
    return o
final = []
for ob, m in made:
    whole = bmesh.new(); whole.from_mesh(ob.data); layer = whole.faces.layers.int['node']
    for i in sorted({f[layer] for f in whole.faces}):
        bm = whole.copy(); l = bm.faces.layers.int['node']; bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[l] != i], context='FACES')
        me = bpy.data.meshes.new(nodes[i]); bm.to_mesh(me); bm.free(); me.materials.clear(); me.materials.append(m)
        me.polygons.foreach_set('material_index', [0] * len(me.polygons)); final.append(place(nodes[i], me))
    whole.free(); bpy.data.objects.remove(ob, do_unlink=True)
GLOWS = dict(lantern=(1., .60, .24), wall=(1., .60, .24), flame=(1., .62, .22), ember=(1., .27, .04), sky=(.45, .62, 1.), ice=(.55, .72, .95), red=(1., .10, .05), green=(.10, 1., .20), gold=(1., .62, .16), blue=(.15, .40, 1.), hay=(.34, .24, .08))
for name, o in loose.items():
    colour = GLOWS.get(name[5:], (.30, .36, .45) if name.startswith('Crack') else (.002, .002, .003)); m = bpy.data.materials.new(name if not name.startswith('Crack') else 'Crack'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*colour, 1)
    o.data.materials.clear(); o.data.materials.append(m); o.data.polygons.foreach_set('material_index', [0] * len(o.data.polygons)); final.append(o)
for o in final:
    for a_ in [a.name for a in o.data.attributes if a.name in ('fine', 'node')]: o.data.attributes.remove(o.data.attributes[a_])
bpy.ops.object.select_all(action='DESELECT')
for o in final: o.select_set(True)
target = ROOT / arg('--out', 'Map/Prison.glb')
bpy.ops.export_scene.gltf(filepath=str(target), export_format='GLB', use_selection=True, export_yup=True, export_apply=False, export_image_format='JPEG', export_jpeg_quality=int(arg('--jpeg', '86')),
                          export_texcoords=True, export_normals=True, export_materials='EXPORT', export_cameras=False, export_lights=False, export_extras=False)
print('EXPORTED', target, round(target.stat().st_size / 1048576, 2), 'MB', len(final), 'nodes', sum(len(p.vertices) - 2 for o in final for p in o.data.polygons), 'triangles', flush=True)
