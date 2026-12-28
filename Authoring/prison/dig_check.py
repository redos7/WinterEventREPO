"""The baked mine with the things of the digging in it, as the game draws them (light only in the pictures):
Blender -b --factory-startup -P Authoring/prison/dig_check.py -- OUTDIR [--depth 0-3 | --today] [--out 3,5] [--cart X,Z,DEGREES] [--tilt 125] [--hoist LIFT] [--load 9] [--found] [--shots a,b] [--percent 50]
--out: places whose middle piece has come down."""
import bpy, importlib.util, json, math, pathlib, random, sys
from mathutils import Matrix, Vector
argv = sys.argv[sys.argv.index('--') + 1:]; arg = lambda n, d=None: argv[argv.index(n) + 1] if n in argv else d
ROOT = pathlib.Path(__file__).resolve().parents[2]; P = lambda p: Vector((p[0], p[2], p[1])); D = int(arg('--depth', '0')); TIP = (2.70, 1.12, -2.42)
bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene
def load(name):
    if (ROOT / 'Map' / name).exists(): bpy.ops.import_scene.gltf(filepath=str(ROOT / 'Map' / name))
load('Prison.glb'); load('PrisonMine.glb'); load('PrisonDeep.glb')
for m in bpy.data.materials:
    b = m.node_tree.nodes.get('Principled BSDF')
    if not b: continue
    c = b.inputs['Base Color']; e = m.node_tree.nodes.new('ShaderNodeEmission'); o = next(n for n in m.node_tree.nodes if n.type == 'OUTPUT_MATERIAL')
    if c.links: m.node_tree.links.new(c.links[0].from_socket, e.inputs[0])
    else: e.inputs[0].default_value = c.default_value
    m.node_tree.links.new(e.outputs[0], o.inputs[0])
O = {o.name: o for o in bpy.data.objects}; out = [int(v) for v in arg('--out', '').split(',') if v]; today = '--today' in argv or not any(n.endswith('.d%d' % D) and n.startswith('Seam') for n in O)
for n, o in O.items():
    o.rotation_mode = 'XYZ'
    if n.startswith('Heart') and (today or not n.endswith('.d%d' % D)) or n.startswith(('Heart.cave', 'Heart.core')) and '--gate' not in argv or n.startswith('Notch.') and n != 'Notch.board' and (n[6:] == 'heart' and D < 3 or n[6:].isdigit() and int(n[6:]) >= D): o.hide_render = True
    if n.startswith(('Prop.', 'Crack', 'Pile', 'Cart2.', 'Tip.arms', 'Tip.cradle')) or n.startswith('Seam') and (n.count('.') == 1) != today or n.startswith('Seam') and not today and (not n.endswith('.d%d' % D) or n.split('.')[1] == '0' and int(n[4]) in out): o.hide_render = True
if '--gate' in argv:                                               # the wings open, today's coal sheet taken away as the game does it
    import bmesh
    for n, k in (('Heart.door.L.d3', 1), ('Heart.door.R.d3', -1)): O[n].rotation_euler = (0, 0, math.radians(k * float(arg('--gate'))))
    me = O['Rest'].data; bm = bmesh.new(); bm.from_mesh(me); m_ = O['Rest'].matrix_world; bmesh.ops.delete(bm, geom=[f for f in bm.faces if all((m_ @ v.co).y > 6.45 for v in f.verts) and any((m_ @ v.co).z > .40 for v in f.verts) and all((m_ @ v.co).z < 4.90 and abs((m_ @ v.co).x) < 7.95 for v in f.verts)], context='FACES'); bm.to_mesh(me); bm.free()
def show(name, m): c = O[name].copy(); s.collection.objects.link(c); c.hide_render = False; c.parent = None; c.matrix_world = m; return c
HOIST = arg('--hoist'); LIFT = (2.70, .80, -2.48)
def cart(at, tilt=0.):
    base = Matrix.Translation(P(at)) @ Matrix.Rotation(math.radians(at[3] if len(at) > 3 else 0), 4, 'Z'); swing = Matrix.Translation(P(TIP)) @ Matrix.Rotation(math.radians(tilt), 4, 'X') @ Matrix.Translation(-P(TIP))
    if HOIST: swing = Matrix.Translation(P(LIFT) + Vector((0, 0, float(HOIST)))) @ Matrix.Rotation(math.radians(tilt), 4, 'X') @ Matrix.Translation(-P(LIFT))
    show('Cart2.frame', base); show('Cart2.tub', swing @ base); [show('Cart2.wheel', base @ Matrix.Translation(P((a, .20, z)))) for a in (-.3, .3) for z in (-.26, .26)]; q = random.Random(4)
    for i in range(int(arg('--load', '9'))):
        k = f'Prop.Lump{i % 3}' + (f'.d{D}' if f'Prop.Lump0.d{D}' in O else ''); show(k, swing @ base @ Matrix.Translation(P((-.36 + .36 * (i % 3) + q.uniform(-.05, .05), .56 + .12 * (i // 6), -.14 + .28 * (i // 3 % 2) + q.uniform(-.04, .04)))) @ Matrix.Rotation(q.uniform(0, 6), 4, 'Z') @ Matrix.Rotation(q.uniform(0, 6), 4, 'X') @ Matrix.Scale(.165, 4))
CHAIN = bpy.data.materials.new('Chain'); CHAIN.use_nodes = True; b = CHAIN.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (0, 0, 0, 1); b.inputs['Emission Color'].default_value = (.16, .13, .10, 1); b.inputs['Emission Strength'].default_value = 1.
if 'Cart2.tub' in O:
    tilt = float(arg('--tilt', '0')); x, z, a = [float(v) for v in arg('--cart', '-1.6,5.30,0').split(',')]; cart((x, 0, z, a), tilt); 
    if HOIST:
        up = P(LIFT) + Vector((0, 0, float(HOIST))); show('Tip.cradle', Matrix.Translation(up) @ Matrix.Rotation(math.radians(tilt), 4, 'X')); O['Tip.stand'].hide_render = True
        for e in (-.54, .54):                                    # the chains as the game will draw them
            n = 40
            for i in range(n):
                a = P((LIFT[0] + e, up.z + (3.19 - up.z) * (i + .5) / n, -2.488)); bpy.ops.mesh.primitive_torus_add(location=a, major_radius=.020, minor_radius=.005, major_segments=10, minor_segments=5, rotation=(math.pi / 2, 0, math.pi / 2 * (i % 2))); c = bpy.context.object; c.scale = (1, 1.0, 1); c.data.materials.append(CHAIN)
    else: show('Tip.arms', Matrix.Translation(P(TIP)) @ Matrix.Rotation(math.radians(tilt), 4, 'X'))
    for n in ('Tip.tower', 'Tip.wheel'):
        if n in O and not HOIST: O[n].hide_render = True
FOUND = ['Coalshine', 'Amber', 'CrystalRose', 'CrystalIce', 'CrystalGreen', 'Bauble', 'Soldier', 'Bell', 'Mitten', 'Gingerbread', 'Horseshoe', 'Skate', 'Spoon', 'Sprats', 'Key', 'Star', 'Crown1', 'Crown2', 'Crown3', 'Crown4', 'Crown5', 'Crown6']
if '--found' in argv and 'Shelf' in O:
    rows = [(.75, 6), (1.20, 5), (1.65, 5), (2.10, 6)]; k = 0
    for y, n in rows:
        for i in range(n):
            name = 'Prop.' + FOUND[k]; k += 1
            if name in O: low = min(v.co.z for v in O[name].data.vertices); show(name, Matrix.Translation(P((-7.95 + .13, y - low * .13, 3.80 + .05 + 1.80 * (i + .5) / n))) @ Matrix.Rotation(math.radians(90), 4, 'Z') @ Matrix.Scale(.13, 4))
s.render.engine = 'BLENDER_EEVEE'; s.view_settings.view_transform = 'Standard'; s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = 1920, 1080, int(arg('--percent', '50'))
SHOTS = dict(room=((-6.2, 2.0, -3.4), (2.0, 1.5, 3.0), 18), wall=((-.95, 1.5, 3.4), (-.95, 1.35, 6.4), 20), near=((-1.35, 1.6, 4.95), (-.85, 1.3, 6.4), 20), face=((-2.85, 1.6, 5.0), (-2.85, 1.25, 6.4), 22), rails=((-3.6, 1.7, 2.4), (3.2, .3, 4.6), 20), tip=((.9, 1.7, -.4), (2.75, .9, -2.5), 22),
             shelf=((-6.0, 1.62, 4.55), (-7.95, 1.38, 4.75), 24), mouse=((3.0, 1.9, 5.6), (4.3, .6, 1.0), 20), push=((-3.9, 1.6, 5.15), (.5, .7, 5.35), 20), crowns=((-6.75, 2.28, 4.75), (-7.95, 2.19, 4.75), 22), things=((-6.45, 1.36, 4.75), (-7.95, 1.30, 4.75), 24), behind=((2.70, 1.6, -.25), (2.70, 1.55, -2.5), 20), hoist=((.6, 1.7, .1), (2.75, 1.55, -2.6), 20), heart=((0, 1.75, .6), (0, 2.45, 6.4), 21), gate=((-.5, 1.65, 3.2), (0, 2.8, 6.6), 22), tally=((1.35, 1.62, 4.75), (1.88, 1.76, 5.9), 30), load=((-1.6, 1.55, 4.35), (-1.6, .7, 5.35), 24))
s.world = bpy.data.worlds.new('W'); cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); s.collection.objects.link(cam); s.camera = cam; cam.data.clip_start = .03; cam.data.clip_end = 60
for name in arg('--shots', 'wall').split(','):
    at, to, lens = SHOTS[name]; cam.location = P(at); cam.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; s.render.filepath = str(pathlib.Path(argv[0]) / (name + arg('--tag', '') + '.png')); bpy.ops.render.render(write_still=True)
