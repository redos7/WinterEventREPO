"""The market stall's goods and dressing (2.25, pass 2): generated models, decimated and baked into one shared atlas.

    blender -b --python Authoring/stall225/build_props.py -- --meshy DIR [--meshy DIR ...] [--out Mod/Grounds] [--previews DIR] [--stall GLB]

Each source is a Meshy text-to-3D model (prompts and task state in Authoring/stall225/props-sources.json; Meshy's GLBs
are not shipped). Every model is set upright with its front to -Y (the stall's front), scaled to its real height,
decimated to its triangle budget and given a place in one 2048 atlas; its colour (and its metal/roughness) is baked
from the full-detail original onto the light one (selected-to-active), with ambient occlusion over it. Repeated
goods are copies of one light mesh and share its part of the atlas.

Nodes of MarketStallProps.glb (all one material, in the stall's own measure, so the file is put on the stall's model with
no transform):
  StallProps        what stands still: counter goods, the samovar, shelves' other goods, wreaths, the cat's crate etc.
  shelf_kind_0..3   the shelves' stock of each festive kind (popper, sparkler, confetti, marshmallow): hidden when sold out
  prop_lantern      the kerosene lantern hung inside, its pivot at its hook (it swings)
  hang_mugs         enamel mugs on hooks under the front plate, pivot at the hooks (they sway)
  hang_cord         gingerbread, dried orange slices and cinnamon on a cord under the canopy beam (it sways)
  prop_cat          the cat asleep on the crate (it breathes, looks up)
  phys_bell, phys_mug, phys_cocoa, phys_log   server props (Server/data/props.json kinds stall_*): centred on their
                    collision shape, drawn by NativeProps where the server says they are
Markers (empties with extras): lantern2_light, samovar_lid, tag_0..3 (price tags: at, normal, size), slate_face.
"""
import bpy, json, hashlib, math, pathlib, random, struct, sys
import numpy as np
from mathutils import Vector, Matrix, Euler

ROOT = pathlib.Path(__file__).resolve().parents[2]
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def opt(name, default): return ARGS[ARGS.index(name) + 1] if name in ARGS else default
MESHY = [pathlib.Path(ARGS[i + 1]) for i, a in enumerate(ARGS) if a == '--meshy']
OUT = pathlib.Path(opt('--out', str(ROOT / 'Mod/Grounds')))
PREVIEWS = opt('--previews', '')
STALL = opt('--stall', '')
ATLAS = int(opt('--atlas', '2048')); FINISH = 512; SAMPLES = int(opt('--samples', '16'))
TMP = pathlib.Path('/tmp/stall225b'); TMP.mkdir(exist_ok=True)
rng = random.Random(2252)
def unity(v): return [round(float(v[0]), 4), round(float(v[2]), 4), round(float(v[1]), 4)]   # as build_stall.py (KitNodes)

# name: (source file, height m, triangle budget, quarter-turn fix about z in degrees, centre (True = origin at the middle))
SOURCES = {
    'samovar':   ('samovar_teapot.glb', .50, 1100, 0),
    'bell':      ('hand_bell2.glb', .15, 700, 0),
    'cashbox':   ('cash_box.glb', .17, 800, 0),
    'jar':       ('marshmallow_jar.glb', .20, 420, 0),
    'cocoa':     ('cocoa_tin.glb', .15, 320, 0),
    'mug':       ('enamel_mug.glb', .095, 340, 0),
    'popper':    ('party_popper.glb', .17, 200, 0),
    'sparkler':  ('sparkler_bundle.glb', .33, 320, 0),
    'confetti':  ('confetti_bag.glb', .19, 300, 0),
    'canes':     ('candy_cane_jar.glb', .27, 480, 0),
    'buns':      ('bun_tray2.glb', .11, 650, 0),
    'wreath':    ('wreath2.glb', .46, 900, 0),
    'cat':       ('sleeping_cat.glb', .22, 1000, 0),
    'radio':     ('tube_radio.glb', .25, 600, 0),
    'ginger':    ('gingerbread.glb', .11, 110, 0),
    'lantern':   ('storm_lantern.glb', .34, 800, 0),
    'woodpile':  ('firewood_stack.glb', .75, 800, 90),
}
TOP = .75
SHELF = [1.015, 1.415, 1.815]; SY = 1.09
# (source, group, x, y, z(bottom), yaw deg, scale)
PLACES = []
def put(src, group, x, y, z, yaw=0., k=1.): PLACES.append((src, group, x, y, z, yaw, k))
# the counter, the seller's side (the front half is where cups are served and stays clear)
put('samovar', 'StallProps', -.98, -.80, TOP, -8)
put('cashbox', 'StallProps', -.40, -.72, TOP, -12)
put('canes', 'StallProps', -.10, -.66, TOP, 20)
# the counter's front panel and the back wall (outside)
put('wreath', 'StallProps', 0, -1.585, .20, 0, .95)
put('wreath', 'StallProps', 0, 1.425, 1.47, 180)
# top shelf: cocoa tins, the radio, mugs
for i, x in enumerate((-1.20, -1.04, -.88, -.72)): put('cocoa', 'StallProps', x, SY + rng.uniform(-.02, .02), SHELF[2], rng.uniform(-25, 25))
put('cocoa', 'StallProps', -1.12, SY + .02, SHELF[2] + .15, 10)
put('radio', 'StallProps', -.18, SY + .01, SHELF[2], 6)
for x in (.38, .52, .66): put('mug', 'StallProps', x, SY, SHELF[2], rng.uniform(-60, 60))
put('mug', 'StallProps', .45, SY, SHELF[2] + .095, 30); put('mug', 'StallProps', .59, SY, SHELF[2] + .095, -40)
put('jar', 'StallProps', .95, SY, SHELF[2], 15); put('canes', 'StallProps', 1.18, SY, SHELF[2], -10, .85)
# middle shelf: marshmallow jars (kind 3), confetti bags (kind 2), gingerbread on a plate in between
for x in (-1.16, -.92, -.68): put('jar', 'shelf_kind_3', x, SY, SHELF[1], rng.uniform(-30, 30))
for x in (.30, .50, .70, .90, 1.10): put('confetti', 'shelf_kind_2', x, SY + rng.uniform(-.03, .02), SHELF[1], rng.uniform(-20, 20))
# bottom shelf: poppers (kind 0), sparkler bundles (kind 1)
for i, x in enumerate(np.linspace(-1.18, -.56, 6)): put('popper', 'shelf_kind_0', float(x), SY + (.035 if i % 2 else -.035), SHELF[0], rng.uniform(-40, 40))
for x in (.40, .62, .84, 1.06): put('sparkler', 'shelf_kind_1', x, SY, SHELF[0], rng.uniform(-30, 30))
# the bench under the shelves: the buns
put('buns', 'StallProps', -.70, 1.02, .57, 4)
# outside: the cat on the low crate, the woodpile on the right
put('cat', 'prop_cat', -1.90, -.88, .38, 160)
put('woodpile', 'StallProps', 1.90, .55, 0, 0)
# hanging: the lantern inside, mugs under the front plate
put('lantern', 'prop_lantern', .25, .45, 1.72, 15)
for x in (-.95, -.75, .75, .95): put('mug', 'hang_mugs', x, -.36, 2.06, 90 + rng.uniform(-15, 15))
# the server's props (centred)
PHYS = {'phys_bell': 'bell', 'phys_mug': 'mug', 'phys_cocoa': 'cocoa', 'phys_log': None}
CORD_Y, CORD_Z = -1.41, 1.86

# ---------------------------------------------------------------------------------------------------- helpers
def find(name):
    for d in MESHY:   # pass every folder that holds a source (the lantern and woodpile come from older batches)
        if (d / name).exists(): return d / name
    raise SystemExit('missing source ' + name)

def tris(ob): return sum(len(p.vertices) - 2 for p in ob.data.polygons)

def import_source(key):
    fname, height, budget, turn = SOURCES[key]
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=str(find(fname)))
    new = [o for o in bpy.context.scene.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    for o in meshes:
        mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1: bpy.ops.object.join()
    hi = bpy.context.view_layer.objects.active
    for o in new:
        if o != hi and o.name in bpy.data.objects: bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    hi.data.transform(Matrix.Rotation(math.radians(turn), 4, 'Z'))
    co = np.array([v.co[:] for v in hi.data.vertices]); lo, hi_ = co.min(0), co.max(0)
    k = height / (hi_[2] - lo[2])
    hi.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation(Vector((-(lo[0] + hi_[0]) / 2, -(lo[1] + hi_[1]) / 2, -lo[2]))))
    hi.name = 'hi_' + key; hi['budget'] = budget
    for m in hi.data.materials:
        b = m.node_tree.nodes.get('Principled BSDF')
        # (Meshy's own normal maps are not carried: the stall has none, and a light mesh with the original's normals reads soft.)
    return hi

def decimated(hi, key):
    lo = hi.copy(); lo.data = hi.data.copy(); lo.name = 'lo_' + key; bpy.context.scene.collection.objects.link(lo)
    n = tris(hi); budget = hi['budget']
    if n > budget:
        mod = lo.modifiers.new('dec', 'DECIMATE'); mod.decimate_type = 'COLLAPSE'; mod.ratio = budget / n; mod.use_collapse_triangulate = True
        bpy.ops.object.select_all(action='DESELECT'); lo.select_set(True); bpy.context.view_layer.objects.active = lo
        bpy.ops.object.modifier_apply(modifier='dec')
    # (the glTF import's custom normals no longer fit the light mesh: smooth by angle instead)
    bpy.ops.object.select_all(action='DESELECT'); lo.select_set(True); bpy.context.view_layer.objects.active = lo
    try: bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception: pass
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    return lo

def cylinder_log(key='log'):
    """A split birch/pine log (the server's phys_log: cylinder r .055, 0.40 long, along Y) with bark and two end faces."""
    me = bpy.data.meshes.new('lo_log'); seg = 10; r = .055; h = .40
    verts = []; faces = []
    for ring in range(5):
        y = -h / 2 + h * ring / 4
        for s in range(seg):
            a = 2 * math.pi * s / seg; rr = r * (1 + rng.uniform(-.07, .07))
            verts.append((rr * math.cos(a), y, rr * math.sin(a)))
    for ring in range(4):
        for s in range(seg):
            a, b = ring * seg + s, ring * seg + (s + 1) % seg
            faces.append((a, b, b + seg, a + seg))
    c0 = len(verts); verts.append((0, -h / 2, 0)); c1 = len(verts); verts.append((0, h / 2, 0))
    for s in range(seg):
        faces.append((c0, (s + 1) % seg, s)); faces.append((c1, 4 * seg + s, 4 * seg + (s + 1) % seg))
    me.from_pydata(verts, [], faces); ob = bpy.data.objects.new('lo_log', me); bpy.context.scene.collection.objects.link(ob)
    m = bpy.data.materials.new('log bark'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']
    geo = nt.nodes.new('ShaderNodeNewGeometry'); sep = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(geo.outputs['Normal'], sep.inputs[0])
    ab = nt.nodes.new('ShaderNodeMath'); ab.operation = 'ABSOLUTE'; nt.links.new(sep.outputs[1], ab.inputs[0])
    nz = nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 60; nz.inputs['Detail'].default_value = 6
    ramp = nt.nodes.new('ShaderNodeValToRGB'); e = ramp.color_ramp.elements; e[0].color = (.10, .07, .045, 1); e[1].color = (.30, .22, .14, 1)
    nt.links.new(nz.outputs['Fac'], ramp.inputs['Fac'])
    endc = nt.nodes.new('ShaderNodeTexWave'); endc.wave_type = 'RINGS'; endc.inputs['Scale'].default_value = 14; endc.inputs['Distortion'].default_value = 3
    r2 = nt.nodes.new('ShaderNodeValToRGB'); e2 = r2.color_ramp.elements; e2[0].color = (.55, .40, .24, 1); e2[1].color = (.72, .56, .36, 1)
    nt.links.new(endc.outputs['Fac'], r2.inputs['Fac'])
    mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'
    gt = nt.nodes.new('ShaderNodeMath'); gt.operation = 'GREATER_THAN'; gt.inputs[1].default_value = .7; nt.links.new(ab.outputs[0], gt.inputs[0])
    nt.links.new(gt.outputs[0], mix.inputs['Factor']); nt.links.new(ramp.outputs['Color'], mix.inputs['A']); nt.links.new(r2.outputs['Color'], mix.inputs['B'])
    nt.links.new(mix.outputs['Result'], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .9
    me.materials.append(m)
    for p in me.polygons: p.use_smooth = len(p.vertices) == 4
    return ob

def finish_emission(ob):
    """Every material of the original sends (metal, roughness, 0) as emission, for the EMIT bake."""
    for m in ob.data.materials:
        nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
        if not b: continue
        cc = nt.nodes.new('ShaderNodeCombineColor')
        for i, inp in ((0, 'Metallic'), (1, 'Roughness')):
            s = b.inputs[inp]
            if s.is_linked: nt.links.new(s.links[0].from_socket, cc.inputs[i])
            else: cc.inputs[i].default_value = s.default_value
        nt.links.new(cc.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 0
        m['cc'] = cc.name

def set_emission(ob, level):
    for m in ob.data.materials:
        b = m.node_tree.nodes.get('Principled BSDF')
        if b: b.inputs['Emission Strength'].default_value = level

def bake_target(ob, img):
    m = bpy.data.materials.get('props bake') or bpy.data.materials.new('props bake')
    m.use_nodes = True; nt = m.node_tree
    n = nt.nodes.get('target') or nt.nodes.new('ShaderNodeTexImage'); n.name = 'target'; n.image = img; nt.nodes.active = n
    ob.data.materials.clear(); ob.data.materials.append(m)

# ---------------------------------------------------------------------------------------------------- main
def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = SAMPLES
    sc.world = bpy.data.worlds.new('w'); sc.world.light_settings.distance = .12
    his, los = {}, {}
    for i, key in enumerate(SOURCES):
        hi = import_source(key); lo = decimated(hi, key)
        off = Vector(((i % 6) * 2.5, (i // 6) * 2.5, 0))
        hi.location = off; lo.location = off; his[key] = hi; los[key] = lo
        print('PROP', key, tris(hi), '->', tris(lo), flush=True)
    log = cylinder_log(); log.location = Vector((0, -3, .1)); los['log'] = log; his['log'] = None
    # one atlas UV for all the light meshes, islands scaled by their surface (a mug as dense as the samovar)
    bpy.ops.object.select_all(action='DESELECT')
    for lo in los.values():
        lo.data.uv_layers.new(name='atlas'); lo.data.uv_layers.active = lo.data.uv_layers['atlas']; lo.select_set(True)
    bpy.context.view_layer.objects.active = los['samovar']
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=.003, area_weight=0., correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(margin=.003, rotate=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    col = bpy.data.images.new('props albedo', ATLAS, ATLAS, alpha=False); fin = bpy.data.images.new('props finish', ATLAS, ATLAS, alpha=False); fin.colorspace_settings.name = 'Non-Color'
    ao = bpy.data.images.new('props ao', ATLAS, ATLAS, alpha=False); ao.colorspace_settings.name = 'Non-Color'
    for hi in his.values():
        if hi: finish_emission(hi)
    bk = sc.render.bake; bk.margin = 4; bk.use_clear = False; bk.target = 'IMAGE_TEXTURES'
    def bake_each(img, kind, emit=None):
        for key, lo in los.items():
            hi = his[key]; bake_target(lo, img)
            bpy.ops.object.select_all(action='DESELECT')
            if hi is None:
                # (the log keeps its own material for the colour: bake it from itself)
                lo.data.materials.clear(); lo.data.materials.append(bpy.data.materials['log bark'])
                nt = bpy.data.materials['log bark'].node_tree; n = nt.nodes.get('target') or nt.nodes.new('ShaderNodeTexImage'); n.name = 'target'; n.image = img; nt.nodes.active = n
                lo.select_set(True); bpy.context.view_layer.objects.active = lo
                if kind == 'EMIT':
                    b = nt.nodes['Principled BSDF']; b.inputs['Emission Color'].default_value = (0, .9, 0, 1); b.inputs['Emission Strength'].default_value = 1
                    bpy.ops.object.bake(type='EMIT'); b.inputs['Emission Strength'].default_value = 0
                else: bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'})
                continue
            if emit is not None: set_emission(hi, emit)
            hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active = lo
            size = max(hi.dimensions)
            bk.use_selected_to_active = True; bk.cage_extrusion = .012 * size; bk.max_ray_distance = .05 * size
            if kind == 'EMIT': bpy.ops.object.bake(type='EMIT', use_selected_to_active=True)
            else: bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, use_selected_to_active=True)
            bk.use_selected_to_active = False
            if emit is not None: set_emission(hi, 0)
    bake_each(col, 'DIFFUSE'); bake_each(fin, 'EMIT', 1.)
    for hi in his.values():
        if hi: hi.hide_render = True
    bpy.ops.object.select_all(action='DESELECT')
    for lo in los.values(): bake_target(lo, ao); lo.select_set(True)
    bpy.context.view_layer.objects.active = los['samovar']
    bpy.ops.object.bake(type='AO')
    A = np.array(col.pixels[:]).reshape(ATLAS, ATLAS, 4)[..., :3]; O = np.array(ao.pixels[:]).reshape(ATLAS, ATLAS, 4)[..., 0]
    F = np.array(fin.pixels[:]).reshape(ATLAS, ATLAS, 4)
    # warm, matte and a little low-fi: a touch less saturated, occlusion in the creases
    grey = A.mean(axis=2, keepdims=True); A = grey + (A - grey) * .92
    out = np.clip(A * 1.08 * (.60 + .40 * np.clip(O, 0, 1) ** .8)[..., None], 0, 1)
    img = bpy.data.images.new('Stall props', ATLAS, ATLAS, alpha=False)
    img.pixels.foreach_set(np.concatenate([out, np.ones((ATLAS, ATLAS, 1))], axis=2).astype(np.float32).ravel())
    img.file_format = 'JPEG'; img.filepath_raw = str(TMP / 'props-atlas.jpg'); sc.render.image_settings.quality = 86; img.save()
    metal = np.clip(F[..., 0], 0, 1); rough = np.clip(np.maximum(F[..., 1], .5), 0, 1)
    metal = np.where(metal > .5, .85, metal * .3)
    k = ATLAS // FINISH; small = lambda a: a.reshape(FINISH, k, FINISH, k).mean(axis=(1, 3))
    m_, s_ = small(metal), 1 - small(rough)
    packed = np.stack([m_, 1 - s_, m_, s_], axis=2)
    fimg = bpy.data.images.new('Stall props finishes (linear)', FINISH, FINISH, alpha=True); fimg.colorspace_settings.name = 'Non-Color'
    fimg.pixels.foreach_set(packed.astype(np.float32).ravel()); fimg.file_format = 'PNG'; fimg.filepath_raw = str(TMP / 'props-finish.png'); fimg.save()
    final = bpy.data.materials.new('Stall props'); final.use_nodes = True; nt = final.node_tree; b = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(str(TMP / 'props-atlas.jpg')); nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = 1; b.inputs['Metallic'].default_value = 0
    for key, lo in los.items():
        lo.data.materials.clear(); lo.data.materials.append(final)
        for name in [u.name for u in lo.data.uv_layers if u.name != 'atlas']: lo.data.uv_layers.remove(lo.data.uv_layers[name])
        lo.data.uv_layers['atlas'].active_render = True
        for a in [a.name for a in lo.data.attributes if a.domain == 'CORNER' and a.data_type in ('BYTE_COLOR', 'FLOAT_COLOR')]: lo.data.attributes.remove(lo.data.attributes[a])
        lo.location = (0, 0, 0)
    for hi in his.values():
        if hi: bpy.data.objects.remove(hi, do_unlink=True)
    groups = {}
    def place(key, at, yaw, k, group):
        src = los[key]; ob = src.copy(); ob.data = src.data.copy(); bpy.context.scene.collection.objects.link(ob)
        ob.data.transform(Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Scale(k, 4))
        groups.setdefault(group, []).append(ob)
    for src, group, x, y, z, yaw, k in PLACES: place(src, (x, y, z), yaw, k, group)
    # the cord under the canopy beam: gingerbread men and dried orange slices / cinnamon in turn, in a gentle swag
    for i in range(11):
        t = i / 10; x = -1.20 + 2.40 * t; z = CORD_Z - .10 * math.sin(math.pi * t)
        place('ginger' if i % 2 == 0 else 'ginger', (x, CORD_Y, z - .12), rng.uniform(-12, 12) + (0 if i % 2 == 0 else 180), 1 if i % 2 == 0 else .8, 'hang_cord')
    # the hanging objects' cord itself and the hooks (thin, procedural, in a corner of the atlas that is plain twine)
    markers = []
    def marker(name, at, **extras):
        e = bpy.data.objects.new(name, None); e.location = Vector(at); sc.collection.objects.link(e); e['at'] = unity(at)
        for k_, v in extras.items(): e[k_] = v
        markers.append(e); return e
    lan = [p for p in PLACES if p[0] == 'lantern'][0]
    marker('lantern2_light', (lan[2], lan[3], lan[4] + .12))
    sam = [p for p in PLACES if p[0] == 'samovar'][0]
    marker('samovar_lid', (sam[2], sam[3], sam[4] + .50))
    marker('samovar_steam', (sam[2], sam[3], sam[4] + .56))
    cat = [p for p in PLACES if p[0] == 'cat'][0]
    marker('cat_head', (cat[2] + .05, cat[3] - .06, cat[4] + .16))
    # price tags: one per festive kind, on the shelf edge under its goods (lettering by MarketStallLife, separate TMP objects)
    for kind, (x, z) in enumerate(((-.87, SHELF[0]), (.73, SHELF[0]), (.70, SHELF[1]), (-.92, SHELF[1]))):
        marker('tag_%d' % kind, (x, SY - .135, z - .030), normal=unity((0, -1, 0)), size=[.10, .045])
    marker('slate_face', (.12, -.60, TOP + .085), normal=unity((0, -.94, .34)), size=[.17, .12])
    objs = []
    for group, obs in groups.items():
        bpy.ops.object.select_all(action='DESELECT')
        for o in obs: o.select_set(True)
        bpy.context.view_layer.objects.active = obs[0]
        if len(obs) > 1: bpy.ops.object.join()
        ob = bpy.context.view_layer.objects.active; ob.name = ob.data.name = group; objs.append(ob)
    pivots = {'prop_lantern': (lan[2], lan[3], lan[4] + .40), 'hang_mugs': (0, -.36, 2.16), 'hang_cord': (0, CORD_Y, CORD_Z),
              'prop_cat': (cat[2], cat[3], cat[4])}
    for ob in objs:
        if ob.name in pivots:
            at = Vector(pivots[ob.name]); ob.data.transform(Matrix.Translation(-at)); ob.location = at
    # the server's props: centred on their shapes (cylinders standing on Y in Unity: Blender Z)
    for name, key in PHYS.items():
        src = los['log'] if key is None else los[key]
        ob = src.copy(); ob.data = src.data.copy(); sc.collection.objects.link(ob)
        if key is None: ob.data.transform(Matrix.Rotation(math.radians(-90), 4, 'X'))   # along Unity Y like the cylinder
        co = np.array([v.co[:] for v in ob.data.vertices]); c = (co.min(0) + co.max(0)) / 2
        ob.data.transform(Matrix.Translation(Vector((-c[0], -c[1], -c[2])))); ob.name = ob.data.name = name; ob.location = (0, 0, 0); objs.append(ob)
        print('PHYS', name, [round(float(v), 3) for v in (co.max(0) - co.min(0))], flush=True)
    for lo in los.values(): bpy.data.objects.remove(lo, do_unlink=True)
    order = ['StallProps'] + [o.name for o in objs if o.name != 'StallProps']
    objs.sort(key=lambda o: order.index(o.name))
    counts = {o.name: tris(o) for o in objs}; print('TRIS', json.dumps(counts), sum(counts.values()), flush=True)
    path = OUT / 'MarketStallProps.glb'
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs + markers: o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(path), export_format='GLB', use_selection=True, export_yup=True, export_apply=True,
                              export_image_format='JPEG', export_jpeg_quality=86, export_texcoords=True, export_normals=True,
                              export_materials='EXPORT', export_cameras=False, export_lights=False, export_extras=True,
                              export_animations=False, export_tangents=False)
    data = finish_glb(path, TMP / 'props-finish.png')
    jl = struct.unpack_from('<I', data, 12)[0]; doc = json.loads(data[20:20 + jl])
    names = [m['name'] for m in doc['meshes']]
    assert 'StallProps' in names and len(names) == 13, names
    assert len(doc['materials']) == 1 and len(doc['images']) == 2, (len(doc['materials']), len(doc['images']))
    record = dict(source='Meshy text-to-3D models (Authoring/stall225/props-sources.json), decimated and baked by Authoring/stall225/build_props.py',
                  meshes=names, triangles=counts, runtime_triangles=sum(counts.values()), texture_size=[ATLAS, ATLAS], finish_map_size=[FINISH, FINISH],
                  runtime_sha256=hashlib.sha256(data).hexdigest(), bytes=len(data))
    path.with_suffix('.json').write_text(json.dumps(record, indent=2) + '\n')
    print('EXPORTED', json.dumps(record), flush=True)
    if PREVIEWS: previews(objs)

def finish_glb(path, finish_png):
    data = path.read_bytes(); jl = struct.unpack_from('<I', data, 12)[0]; doc = json.loads(data[20:20 + jl])
    bin_off = 20 + jl; bl = struct.unpack_from('<I', data, bin_off)[0]; blob = bytearray(data[bin_off + 8: bin_off + 8 + bl])
    png = pathlib.Path(finish_png).read_bytes()
    while len(blob) % 4: blob.append(0)
    doc['bufferViews'].append(dict(buffer=0, byteOffset=len(blob), byteLength=len(png))); blob += png
    while len(blob) % 4: blob.append(0)
    doc['buffers'][0]['byteLength'] = len(blob)
    doc['images'].append(dict(bufferView=len(doc['bufferViews']) - 1, mimeType='image/png', name='Stall props finishes (linear)'))
    doc.setdefault('samplers', []).append(dict(magFilter=9729, minFilter=9987, wrapS=33071, wrapT=33071))
    doc['textures'].append(dict(source=len(doc['images']) - 1, sampler=len(doc['samplers']) - 1))
    mat = doc['materials'][0]
    pbr = mat.setdefault('pbrMetallicRoughness', {}); pbr['metallicRoughnessTexture'] = dict(index=len(doc['textures']) - 1); pbr['metallicFactor'] = 1; pbr['roughnessFactor'] = 1
    js = json.dumps(doc, separators=(',', ':')).encode()
    while len(js) % 4: js += b' '
    out = struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(blob)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(blob), 0x004E4942) + bytes(blob)
    path.write_bytes(out); return out

def previews(objs):
    import os
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x, sc.render.resolution_y = 800, 560
    if STALL:
        before = set(sc.objects); bpy.ops.import_scene.gltf(filepath=STALL)
        for o in sc.objects:
            if o not in before and o.type == 'MESH' and o.name != 'MarketStall': o.hide_render = True
    for o in objs:
        if o.name.startswith('phys_'): o.hide_render = True
    w = sc.world; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.05, .06, .09, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 1.2
    sun = bpy.data.lights.new('sun', 'SUN'); sun.energy = 1.2; so = bpy.data.objects.new('sun', sun); so.rotation_euler = (math.radians(55), 0, math.radians(20)); sc.collection.objects.link(so)
    for at, e in (((0, -.3, 2.1), 40), ((-1.2, -1.5, 1.5), 30)):
        pl = bpy.data.lights.new('lamp', 'POINT'); pl.energy = e; pl.color = (1, .72, .45); po = bpy.data.objects.new('lamp', pl); po.location = at; sc.collection.objects.link(po)
    cam = bpy.data.cameras.new('c'); cam.lens = 30; co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
    for name, at, look in (('counter', (.1, 2.6, 1.45), (0, -.2, 1.1)), ('left', (-1.0, 2.3, 1.4), (-.6, -.5, 1.0)), ('right', (1.1, 2.3, 1.4), (.7, -.5, 1.1)), ('far', (1.5, 6.5, 1.6), (0, 0, 1.3))):
        co.location = Vector((at[0], -at[1], at[2])); d = Vector((look[0], -look[1], look[2])) - co.location; co.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(PREVIEWS, 'props-' + name + '.png'); bpy.ops.render.render(write_still=True)

main()
