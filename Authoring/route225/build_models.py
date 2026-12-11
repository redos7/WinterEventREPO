"""The train route's runtime models (2.25 route): eight Meshy models, decimated and baked into one shared atlas.

    blender -b --python Authoring/route225/build_models.py -- --meshy DIR [--meshy DIR2 ...] [--out Mod/Grounds]
        [--sheet FILE.jpg] [--loco-side FILE.jpg] [--samples 8]

Each DIR (--meshy is repeatable) holds Meshy GLBs and a manifest.json with their prompts; a source is looked up as
<name>.glb in the dirs in order (locomotive, log_house, chapel, bell_target, mail_bag, villager, fox, sleigh). Meshy's
files are not shipped. Every model is joined into one mesh, welded, turned so its front faces +Z in Unity (Blender +Y),
scaled to its real size, decimated (collapse) to its triangle budget, unwrapped into its own cell of one 2048 atlas and
its base colour baked from the full-detail original (Cycles DIFFUSE colour, selected-to-active).

Nodes of RouteModels.glb (one mesh each, all one material, node at the origin, mesh in Unity measure about its pivot;
read with KitNodes.Mesh(source, name)):
  route_loco        replaces the "Excursion engine" body: base centre at rail top, chimney end toward +Z
                    (NB the existing engine's chimney end is its local -Z: yaw it 180 degrees to drop it in its place)
  route_house       log house, door toward +Z, base centre
  route_chapel      wooden chapel, front door toward +Z, base centre, ~8 m to the cross top
  route_bell_board  painted round target on a post, pivot at the centre of the target face, face toward +Z
  route_mail_bag    post bag, pivot at its centre, hook ring up
  route_villager    village woman, 1.70 m, feet centre, faces +Z; her own RIGHT arm (Unity +X: KitNodes/StaticGltf
                    keep Blender X as Unity X, and a +Z-facing figure's right is +X) is deleted from the shoulder down,
                    the hole left open; fit.route_villager.right_shoulder_unity is where a waving arm attaches
  route_fox         running fox, 0.95 m nose to tail tip, ground under its body centre, nose toward +Z
  route_sleigh      horse + sleigh, 4.3 m long, ground centre, horse toward +Z; fit.route_sleigh.seat_top_unity
  (route_loco has its own wheels and their rods deleted: the game draws animated ones)
"""
import bpy, bmesh, json, hashlib, math, pathlib, struct, sys
import numpy as np
from mathutils import Vector, Matrix

ROOT = pathlib.Path(__file__).resolve().parents[2]
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def opt(name, default): return ARGS[ARGS.index(name) + 1] if name in ARGS else default
def opts(name): return [ARGS[i + 1] for i, a in enumerate(ARGS[:-1]) if a == name]
MESHY_DIRS = [pathlib.Path(p) for p in (opts('--meshy') or ['/Users/server/dpw-033-notes/meshy/' + d for d in ('route225b', 'route225b2', 'route225b3')])]
LOCO_SIDE = opt('--loco-side', '')
def source_path(src):
    for d in MESHY_DIRS:
        if (d / (src + '.glb')).exists(): return d / (src + '.glb')
    raise FileNotFoundError(src + '.glb not in ' + ', '.join(map(str, MESHY_DIRS)))
OUT = pathlib.Path(opt('--out', str(ROOT / 'Mod/Grounds')))
SHEET = opt('--sheet', '')
SAMPLES = int(opt('--samples', '8'))
ATLAS = 2048
TMP = pathlib.Path('/tmp/route225b-build'); TMP.mkdir(exist_ok=True)
def unity(v): return [round(float(v[0]), 4), round(float(v[2]), 4), round(float(v[1]), 4)]   # Blender -> Unity (KitNodes)

# The existing engine ("Excursion engine", Authoring/starfall_express.py build(): Tripo/Starfall-Locomotive.glb imported
# by meshio_cabaret.import_feature kind 'express' = scaled to 5.55 m over its longest side, base at 0, cut below 0.925 and
# lifted 0.022, its root at z0 = 0.174 = rail top (driving wheels r 0.441 centred at z0 + 0.441)). Its Tripo bounds
# 1.0 x 0.341 x 0.581 give 5.55 long, 1.895 over everything wide, 3.224 + 0.022 = 3.246 from rail top to the chimney top;
# chimney exhaust in Mod/TrainVisuals.cs at (0, 3.39, -1.29), colliders in Mod/ExcursionTrain.cs (body 1.40 x 1.68 x 4.97
# at (0, 1.08, -0.24), cab 1.43 x 1.03 x 1.50 at (0, 2.12, 1.59)). The new engine is fitted uniformly into that box.
ENGINE_BOX = dict(length=5.55, width=1.895, height=3.246)

# node: (source, triangle budget, yaw degrees about Blender Z (front to +Y), atlas cell (x, y, size) in px)
MODELS = {
    'route_loco':       ('locomotive', 7000, -90, (0, 1024, 1024)),
    'route_house':      ('log_house', 1800, 180, (1024, 1024, 1024)),
    'route_chapel':     ('chapel', 2500, 180, (0, 0, 1024)),
    'route_bell_board': ('bell_target', 1200, 180, (1024, 512, 512)),
    'route_mail_bag':   ('mail_bag', 700, 180, (1536, 768, 256)),
    'route_villager':   ('villager', 1500, 180, (1024, 0, 512)),
    'route_fox':        ('fox', 1000, 180, (1792, 768, 256)),
    'route_sleigh':     ('sleigh', 3500, -90, (1536, 0, 512)),
}
VILLAGER_ARM_SIDE = +1   # Blender/Unity +X = the figure's own right (she faces +Z)
FIT = {}

def tris(ob): return sum(len(p.vertices) - 2 for p in ob.data.polygons)
def verts(ob): return np.array([v.co[:] for v in ob.data.vertices])
def select(*obs, active=None):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = active or obs[0]

def boundary_edges(ob):
    bm = bmesh.new(); bm.from_mesh(ob.data); n = sum(1 for e in bm.edges if e.is_boundary); bm.free(); return n

def import_source(node):
    src, budget, yaw, cell = MODELS[node]
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=str(source_path(src)))
    new = [o for o in bpy.context.scene.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    for o in meshes:
        mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    select(*meshes)
    if len(meshes) > 1: bpy.ops.object.join()
    hi = bpy.context.view_layer.objects.active
    for o in new:
        if o != hi and o.name in bpy.data.objects: bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    hi.data.transform(Matrix.Rotation(math.radians(yaw), 4, 'Z'))
    co = verts(hi); lo, up = co.min(0), co.max(0); dim = up - lo
    # weld the seams Meshy splits (the bake does not need its UVs; a closed mesh decimates cleanly)
    bm = bmesh.new(); bm.from_mesh(hi.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4 * float(max(dim))); bm.to_mesh(hi.data); bm.free()
    # size and pivot (Blender: Z up, front +Y)
    if node == 'route_loco':
        k = min(ENGINE_BOX['length'] / dim[1], ENGINE_BOX['width'] / dim[0], ENGINE_BOX['height'] / dim[2])
        pivot = Vector(((lo[0] + up[0]) / 2, (lo[1] + up[1]) / 2, lo[2]))
        FIT['route_loco'] = dict(engine_box_m=ENGINE_BOX, scale=round(k, 4), fitted_m=dict(length=round(dim[1] * k, 3), width=round(dim[0] * k, 3), height=round(dim[2] * k, 3)),
                                 pivot='base centre at rail top (y=0), as the Excursion engine root', front='+Z (existing engine: -Z, yaw 180 to replace)')
    elif node == 'route_house':
        k = math.sqrt(5.0 / dim[0] * 4.2 / dim[1]); pivot = Vector(((lo[0] + up[0]) / 2, (lo[1] + up[1]) / 2, lo[2]))
    elif node == 'route_chapel':
        k = 8.0 / dim[2]; pivot = Vector(((lo[0] + up[0]) / 2, (lo[1] + up[1]) / 2, lo[2]))
    elif node == 'route_mail_bag':
        k = .52 / dim[2]; pivot = Vector((lo + up) / 2)
    elif node == 'route_villager':   # feet centre: the middle of the soles' footprint
        k = 1.70 / dim[2]; feet = co[co[:, 2] < lo[2] + .06 * dim[2]]
        pivot = Vector(((feet[:, 0].min() + feet[:, 0].max()) / 2, (feet[:, 1].min() + feet[:, 1].max()) / 2, lo[2]))
    elif node == 'route_fox':   # body centre: area-weighted surface centroid (the long tail pulls the box centre back)
        k = .95 / dim[1]; me = hi.data
        ar = np.array([p.area for p in me.polygons]); ce = np.array([p.center[:] for p in me.polygons])
        cx, cy = (ce[:, :2] * ar[:, None]).sum(0) / ar.sum(); pivot = Vector((cx, cy, lo[2]))
        FIT['route_fox'] = dict(scale=round(k, 4), length_m=.95, pivot='ground (lowest paw) under the area-weighted body centre', front='nose +Z')
    elif node == 'route_sleigh':
        k = 4.3 / dim[1]; pivot = Vector(((lo[0] + up[0]) / 2, (lo[1] + up[1]) / 2, lo[2]))
    else:   # the bell board: find the round target above the post by the width of horizontal slices
        zs = np.linspace(lo[2], up[2], 81); width = []
        for a, b in zip(zs[:-1], zs[1:]):
            s = co[(co[:, 2] >= a) & (co[:, 2] < b)]
            width.append((s[:, 0].max() - s[:, 0].min()) if len(s) else 0)
        # (the post is long faces: most of its slices hold no vertex; its foot gives its width)
        width = np.array(width); post = width[0]; start = int(np.argmax(width > 3 * post))
        step = zs[1] - zs[0]; rows = np.arange(start, min(len(width), start + int(np.ceil(1.1 * width.max() / step))))
        dia = float(width[rows].max()); band = rows[width[rows] >= .95 * dia]
        zc = float((zs[band.min()] + zs[band.max() + 1]) / 2)   # the disc's widest band, about its centre
        s = co[(co[:, 2] >= zs[band.min()]) & (co[:, 2] < zs[band.max() + 1])]; xc = float((s[:, 0].max() + s[:, 0].min()) / 2)
        # the painted face (front, +Y after the turn): its lower half, inside the rim (the wreath on top stands proud of it)
        r2 = (co[:, 0] - xc) ** 2 + (co[:, 2] - zc) ** 2
        near = co[(r2 < (.75 * dia / 2) ** 2) & (co[:, 2] < zc)]
        if len(near) < 4: near = co[(r2 < (.95 * dia / 2) ** 2) & (co[:, 2] < zc)]
        yf = float(np.median(np.sort(near[:, 1])[-max(3, len(near) // 5):]))
        k = .84 / dia; pivot = Vector((xc, yf, zc))
        FIT['route_bell_board'] = dict(disc_diameter_source=round(dia, 4), scale=round(k, 4), disc_diameter_m=.84,
                                       pivot='centre of the painted target face (front surface), face toward +Z')
    hi.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation(-pivot))
    if node == 'route_loco': strip_wheels(hi)
    if node == 'route_villager': cut_right_arm(hi, k)
    if node == 'route_sleigh': find_seat(hi, k)
    for m in hi.data.materials:   # the bake reads base colour only: metal would darken the diffuse colour pass
        b = m.node_tree.nodes.get('Principled BSDF')
        if b:
            for l in list(b.inputs['Metallic'].links): m.node_tree.links.remove(l)
            b.inputs['Metallic'].default_value = 0
    hi.name = 'hi_' + node
    return hi

def components(bm):
    seen, out = set(), []
    for f in bm.faces:
        if f.index in seen: continue
        st, cc = [f], []; seen.add(f.index)
        while st:
            g = st.pop(); cc.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen: seen.add(h.index); st.append(h)
        out.append(cc)
    return out

def strip_wheels(hi):
    """The Meshy engine's wheels, cranks and rods are islands of their own (after the weld): thin in x, off the centre
    line, wholly below 0.85 m over the rail and between the buffer beams. The frame, cylinders, buffers and plough are
    wider in x or sit at the ends, so they stay."""
    bm = bmesh.new(); bm.from_mesh(hi.data); bm.faces.ensure_lookup_table(); gone, kept_low = [], 0
    for cc in components(bm):
        a = np.array([v.co[:] for g in cc for v in g.verts]); mn, mx = a.min(0), a.max(0)
        wheel = mx[2] <= .85 and abs((mn[1] + mx[1]) / 2) < 2.25 and mx[0] - mn[0] <= .25 and min(abs(mn[0]), abs(mx[0])) >= .15 and mn[0] * mx[0] > 0
        if wheel: gone += cc
        elif mx[2] <= .85: kept_low += 1
    n = len(gone); bmesh.ops.delete(bm, geom=gone, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    # Meshy painted the wheels onto the frame plates behind them too: bake those side faces a flat frame black instead
    dark = bpy.data.materials.new('frame_black'); dark.use_nodes = True
    dark.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.02, .02, .022, 1)
    hi.data.materials.append(dark); di = len(hi.data.materials) - 1; painted = 0
    for f in bm.faces:
        c = f.calc_center_median()
        if c.z < .80 and abs(c.y) < 2.25 and abs(c.x) > .15 and abs(f.normal.x) > .5: f.material_index = di; painted += 1
    bm.to_mesh(hi.data); bm.free(); hi.data.update()
    FIT['route_loco']['frame_sides_flat_black_faces'] = painted
    FIT['route_loco']['wheels_removed'] = dict(faces=n, rule='islands wholly below 0.85 m over the rail, |z| < 2.25 m from the middle, <= 0.25 m thick in x, wholly on one side 0.15 m+ off the centre line',
                                               low_islands_kept=kept_low)
    print('WHEELS removed faces', n, 'low islands kept', kept_low, flush=True)

def cut_right_arm(hi, k):
    """Delete her own right arm (+X) from the shoulder down. Slices show the sleeve hanging free of the coat at
    1.04..1.21 m and the hand at 0.70..0.845 m (own islands in those bands); the cuff (0.845..1.04) and the shoulder
    (1.21..1.42) touch the coat, so there an x limit just outside the coat's side parts them."""
    s = VILLAGER_ARM_SIDE; bm = bmesh.new(); bm.from_mesh(hi.data); bm.faces.ensure_lookup_table()
    def x(f): return s * f.calc_center_median().x
    def z(f): return f.calc_center_median().z
    arm = set()
    for z0, z1, xmin in ((.70, .845, .15), (1.05, 1.20, .10)):   # bands where the arm is its own island (faces wholly inside)
        band = [f for f in bm.faces if all(z0 <= v.co.z < z1 for v in f.verts)]; inb = set(band); seen = set()
        for f in band:
            if f in seen: continue
            st, cc = [f], []; seen.add(f)
            while st:
                g = st.pop(); cc.append(g)
                for e in g.edges:
                    for h in e.link_faces:
                        if h in inb and h not in seen: seen.add(h); st.append(h)
            if np.mean([x(g) for g in cc]) > xmin and min(x(g) for g in cc) > .05: arm.update(cc)
    for f in bm.faces:   # where the arm touches the coat (and band-edge faces): outside the coat's side
        zz, xx = z(f), x(f)
        if .70 <= zz < .845 and xx > .184: arm.add(f)                                      # hand (coat side <= 0.183)
        if .845 <= zz < 1.04 and xx > .178 - (zz - .845) / (1.04 - .845) * .03: arm.add(f)   # cuff
        if 1.04 <= zz < 1.21 and xx > .145: arm.add(f)                                     # sleeve (chest side <= 0.141)
        if 1.21 <= zz < 1.42 and xx > .128: arm.add(f)                                     # shoulder cap
    bmesh.ops.delete(bm, geom=list(arm), context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.verts.ensure_lookup_table()
    left = np.array([v.co[:] for v in bm.verts])
    for z0 in np.arange(.70, 1.40, .05):
        sl = left[(left[:, 2] >= z0) & (left[:, 2] < z0 + .05)]
        if len(sl): print('ARM check z %.2f widest kept x: cut side %.3f, other side %.3f' % (z0, (s * sl[:, 0]).max(), (-s * sl[:, 0]).max()), flush=True)
    rim = np.array([v.co[:] for v in bm.verts if v.is_boundary and v.co.z > 1.15])   # the shoulder opening
    bm.to_mesh(hi.data); bm.free(); hi.data.update()
    p = rim.mean(0)
    FIT['route_villager'] = dict(scale=round(k, 4), height_m=1.70, pivot='feet centre, soles at y=0', front='+Z',
                                 right_arm_removed=dict(side='+X (her own right)', faces=len(arm), rim_vertices=len(rim)),
                                 right_shoulder_unity=unity(p),
                                 right_shoulder_note='centre of the open shoulder rim; attach the waving arm here')
    print('ARM removed faces', len(arm), 'shoulder', unity(p), flush=True)

def find_seat(hi, k):
    """Seat top: in the sleigh half (behind the horse, z < 0), the up-facing surface between 0.4 and 1.6 m that holds
    the most area per 5 cm of height (the blanket on the seat); its area-weighted centre."""
    me = hi.data; ce = np.array([p.center[:] for p in me.polygons]); nz = np.array([p.normal.z for p in me.polygons]); ar = np.array([p.area for p in me.polygons])
    sel = (ce[:, 1] < 0) & (nz > .75) & (ce[:, 2] > .4) & (ce[:, 2] < 1.6)
    bins = np.arange(.4, 1.65, .05); h, _ = np.histogram(ce[sel, 2], bins=bins, weights=ar[sel]); i = int(np.argmax(h))
    s = sel & (ce[:, 2] >= bins[max(0, i - 1)]) & (ce[:, 2] < bins[min(len(bins) - 1, i + 2)])
    p = (ce[s] * ar[s, None]).sum(0) / ar[s].sum()
    top = sorted(zip(h, bins[:-1]), reverse=True)[:3]
    FIT['route_sleigh'] = dict(scale=round(k, 4), length_m=4.3, pivot='ground centre (runners/hooves at y=0)', front='horse +Z',
                               seat_top_unity=unity(p), seat_note='top of the seat (blanket) where a driver sits, area-weighted centre')
    print('SEAT', unity(p), 'bins', [(round(float(b), 2), round(float(a), 3)) for a, b in top], flush=True)

def decimated(hi, node):
    budget = MODELS[node][1]
    lo = hi.copy(); lo.data = hi.data.copy(); lo.name = node; lo.data.name = node; bpy.context.scene.collection.objects.link(lo)
    n = tris(hi)
    select(lo)
    if n > budget:
        for attempt in range(6):   # the ratio counts quads/ngons as Blender sees them: trim until under budget
            mod = lo.modifiers.new('dec', 'DECIMATE'); mod.decimate_type = 'COLLAPSE'; mod.use_collapse_triangulate = True
            mod.ratio = min(1., budget / tris(lo) * (.995 - .01 * attempt)); bpy.ops.object.modifier_apply(modifier='dec')
            if tris(lo) <= budget: break
    try: bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception: pass
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    return lo

def unwrap(lo):
    """Its own UVs in 0..1 with a border, scaled later into its atlas cell."""
    for name in [u.name for u in lo.data.uv_layers]: lo.data.uv_layers.remove(lo.data.uv_layers[name])
    lo.data.uv_layers.new(name='atlas')
    select(lo); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=.004, area_weight=0., correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(margin=.004, rotate=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    uv = lo.data.uv_layers['atlas'].data; a = np.zeros(len(uv) * 2); uv.foreach_get('uv', a)
    a = .5 + (a - .5) * (1 - 2 * .012)   # keep every island off the cell's edge
    uv.foreach_set('uv', a)

def bake_cell(hi, lo, size):
    img = bpy.data.images.new('cell_' + lo.name, size, size, alpha=False); img.generated_color = (.5, .5, .5, 1)
    m = bpy.data.materials.new('bake_' + lo.name); m.use_nodes = True
    n = m.node_tree.nodes.new('ShaderNodeTexImage'); n.image = img; m.node_tree.nodes.active = n
    lo.data.materials.clear(); lo.data.materials.append(m)
    select(hi, lo, active=lo)
    bk = bpy.context.scene.render.bake; s = max(hi.dimensions)
    bk.use_selected_to_active = True; bk.cage_extrusion = .01 * s; bk.max_ray_distance = .04 * s; bk.margin = 8; bk.use_clear = True
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, use_selected_to_active=True)
    return np.array(img.pixels[:]).reshape(size, size, 4)[..., :3]

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = SAMPLES
    manifest = {}
    for d in reversed(MESHY_DIRS):   # earlier dirs win, as in source_path
        if (d / 'manifest.json').exists(): manifest.update({m['name']: m for m in json.loads((d / 'manifest.json').read_text())})
    atlas = np.full((ATLAS, ATLAS, 3), .5)   # pixel rows from the bottom (Blender image order)
    objs, report = [], {}
    for node, (src, budget, yaw, (cx, cy, size)) in MODELS.items():
        hi = import_source(node); lo = decimated(hi, node)
        holes = (boundary_edges(hi), boundary_edges(lo))
        unwrap(lo); atlas[cy:cy + size, cx:cx + size] = bake_cell(hi, lo, size)
        uv = lo.data.uv_layers['atlas'].data; a = np.zeros(len(uv) * 2); uv.foreach_get('uv', a); a = a.reshape(-1, 2)
        a = (a * size + (cx, cy)) / ATLAS; uv.foreach_set('uv', a.ravel())
        report[node] = dict(source=src, source_triangles=tris(hi), triangles=tris(lo), boundary_edges_before_after=list(holes))
        print('MODEL', node, json.dumps(report[node]), flush=True)
        bpy.data.objects.remove(hi, do_unlink=True); objs.append(lo)
    img = bpy.data.images.new('Route models', ATLAS, ATLAS, alpha=False)
    img.pixels.foreach_set(np.concatenate([np.clip(atlas, 0, 1), np.ones((ATLAS, ATLAS, 1))], axis=2).astype(np.float32).ravel())
    img.file_format = 'JPEG'; img.filepath_raw = str(TMP / 'route-atlas.jpg'); sc.render.image_settings.quality = 85; img.save()
    final = bpy.data.materials.new('Route models'); final.use_nodes = True; nt = final.node_tree; b = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(str(TMP / 'route-atlas.jpg')); nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = .85; b.inputs['Metallic'].default_value = 0
    bounds = {}
    for lo in objs:
        lo.data.materials.clear(); lo.data.materials.append(final); lo.location = (0, 0, 0)
        for a in [a.name for a in lo.data.attributes if a.domain == 'CORNER' and a.data_type in ('BYTE_COLOR', 'FLOAT_COLOR')]: lo.data.attributes.remove(lo.data.attributes[a])
        co = verts(lo); mn, mx = unity(co.min(0)), unity(co.max(0))
        bounds[lo.name] = dict(min=[min(a, b) for a, b in zip(mn, mx)], max=[max(a, b) for a, b in zip(mn, mx)])
    OUT.mkdir(parents=True, exist_ok=True); path = OUT / 'RouteModels.glb'
    select(*objs)
    bpy.ops.export_scene.gltf(filepath=str(path), export_format='GLB', use_selection=True, export_yup=True, export_apply=True,
                              export_image_format='JPEG', export_jpeg_quality=85, export_texcoords=True, export_normals=True,
                              export_materials='EXPORT', export_cameras=False, export_lights=False, export_extras=False,
                              export_animations=False, export_tangents=False)
    data = path.read_bytes(); jl = struct.unpack_from('<I', data, 12)[0]; doc = json.loads(data[20:20 + jl])
    names = sorted(n['name'] for n in doc['nodes'] if 'mesh' in n)
    assert names == sorted(MODELS), names
    assert len(doc['materials']) == 1 and len(doc['images']) == 1 and all(len(m['primitives']) == 1 for m in doc['meshes'])
    # what Unity draws: the GLB's own index counts (the exporter drops degenerate triangles left by the collapse)
    for nd in doc['nodes']:
        if 'mesh' in nd: report[nd['name']]['triangles'] = doc['accessors'][doc['meshes'][nd['mesh']]['primitives'][0]['indices']]['count'] // 3
    record = dict(source='Meshy text-to-3D (PBR, 2k), decimated and baked by Authoring/route225/build_models.py',
                  prompts={node: manifest[MODELS[node][0]]['prompt'] for node in MODELS},
                  source_files={n: source_path(MODELS[n][0]).parent.name + '/' + MODELS[n][0] + '.glb' for n in MODELS},
                  meshes=list(MODELS), triangles={n: report[n]['triangles'] for n in MODELS}, runtime_triangles=sum(report[n]['triangles'] for n in MODELS),
                  budgets={n: MODELS[n][1] for n in MODELS}, source_triangles={n: report[n]['source_triangles'] for n in MODELS},
                  boundary_edges_before_after={n: report[n]['boundary_edges_before_after'] for n in MODELS},
                  texture_size=[ATLAS, ATLAS], texture_format='image/jpeg q85', atlas_cells_px={n: MODELS[n][3] for n in MODELS},
                  bounds_unity=bounds, fit=FIT, measure='Unity: metres, Y up, front +Z; node at origin, mesh about its pivot',
                  bytes=len(data), runtime_sha256=hashlib.sha256(data).hexdigest())
    path.with_suffix('.json').write_text(json.dumps(record, indent=2, ensure_ascii=False) + '\n')
    print('EXPORTED', path, len(data), record['triangles'], flush=True)
    verify(path, record)

def verify(path, record):
    """Re-import the GLB: names, triangle counts, bounds; then the contact sheet."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(path))
    sc = bpy.context.scene; obs = {o.name: o for o in sc.objects if o.type == 'MESH'}
    assert sorted(obs) == sorted(MODELS), sorted(obs)
    for n, o in obs.items():
        co = np.array([(o.matrix_world @ v.co)[:] for v in o.data.vertices]); mn, mx = unity(co.min(0)), unity(co.max(0))
        b = record['bounds_unity'][n]
        ok = all(abs(min(p, q) - r) < 2e-3 for p, q, r in zip(mn, mx, b['min'])) and all(abs(max(p, q) - r) < 2e-3 for p, q, r in zip(mn, mx, b['max']))
        print('VERIFY', n, tris(o), record['triangles'][n], 'bounds ok' if ok else 'BOUNDS DIFFER %s %s' % (mn, mx), flush=True)
        assert tris(o) <= record['triangles'][n] and ok   # (the importer may drop a few more degenerate faces)
    if not SHEET and not LOCO_SIDE: return
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    sc.world = bpy.data.worlds.new('w'); sc.world.color = (.42, .42, .42)
    T = 400; sc.render.resolution_x = sc.render.resolution_y = T
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 50
    if LOCO_SIDE:   # orthographic, from the engine's +X side, rail top at the bottom edge's line
        for k, o in obs.items(): o.hide_render = k != 'route_loco'
        cam.data.type = 'ORTHO'; cam.data.ortho_scale = 6.0; sc.render.resolution_x, sc.render.resolution_y = 1200, 640
        cam.location = (12, 0, 1.4); cam.rotation_euler = Vector((-1, 0, 0)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.image_settings.file_format = 'JPEG'; sc.render.image_settings.quality = 88
        pathlib.Path(LOCO_SIDE).parent.mkdir(parents=True, exist_ok=True); sc.render.filepath = LOCO_SIDE; bpy.ops.render.render(write_still=True)
        sc.render.image_settings.file_format = 'PNG'; cam.data.type = 'PERSP'; sc.render.resolution_x = sc.render.resolution_y = T
        print('LOCO_SIDE', LOCO_SIDE, flush=True)
    if not SHEET: return
    tiles = []
    for n in MODELS:
        for k, o in obs.items(): o.hide_render = k != n
        o = obs[n]; co = np.array([(o.matrix_world @ v.co)[:] for v in o.data.vertices]); c = Vector((co.min(0) + co.max(0)) / 2)
        r = float(np.linalg.norm(co.max(0) - co.min(0))) / 2
        d = Vector((.75, 1, .55)).normalized()   # 3/4 front view (front = Blender +Y)
        cam.location = c + d * r * 2.9; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = str(TMP / ('sheet_' + n + '.png')); bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(sc.render.filepath); tiles.append(np.array(im.pixels[:]).reshape(T, T, 4))
    while len(tiles) % 4: tiles.append(np.full((T, T, 4), .42))
    rows = [np.concatenate(tiles[i:i + 4], axis=1) for i in range(0, len(tiles), 4)]
    row = np.concatenate(rows[::-1], axis=0)   # first row on top (pixel rows run from the bottom)
    img = bpy.data.images.new('sheet', row.shape[1], row.shape[0], alpha=False)
    img.pixels.foreach_set(row.astype(np.float32).ravel()); img.file_format = 'JPEG'
    pathlib.Path(SHEET).parent.mkdir(parents=True, exist_ok=True); img.filepath_raw = SHEET; sc.render.image_settings.quality = 88; img.save()
    print('SHEET', SHEET, flush=True)

main()
