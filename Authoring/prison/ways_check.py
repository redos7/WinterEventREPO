"""The baked files of the two new ways, the block for two, its finds and the slate inside the baked mine, as the game draws them: only their own
pictures, one side of each face: Blender -b --factory-startup -P Authoring/prison/ways_check.py -- OUTDIR --shots a,b [--swing 20] [--nailed 3]
[--block shut|out|pieces|broken] [--percent 50] [--tag T]   What the views need is put where the game puts it (parts.md in the notes of this work)."""
import bmesh, bpy, math, pathlib, sys
from mathutils import Euler, Matrix, Vector
argv = sys.argv[sys.argv.index('--') + 1:]; arg = lambda n, d=None: argv[argv.index(n) + 1] if n in argv else d
ROOT = pathlib.Path(__file__).resolve().parents[2]; P = lambda p: Vector((p[0], p[2], p[1])); shots = arg('--shots').split(',')
bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene
if '--yard' in argv:                                                                                # the two places outside at night: ordinary lit materials, snow tinted as the estate's
    bpy.ops.import_scene.gltf(filepath=str(ROOT / 'Map/PrisonYard.glb')); O = {o.name: o for o in bpy.data.objects}; SNOW = (.37, .47, .70)
    for m in bpy.data.materials:
        b = m.node_tree.nodes.get('Principled BSDF') if m.use_nodes else None
        if not b: continue
        m.use_backface_culling = True; b.inputs['Roughness'].default_value = .85
        if 'Snow' in m.name: l = b.inputs['Base Color'].links[0]; n = m.node_tree.nodes.new('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = 'MULTIPLY'; n.inputs[0].default_value = 1; n.inputs[7].default_value = (*[1.45 * c for c in SNOW], 1); src = l.from_socket; m.node_tree.links.new(src, n.inputs[6]); m.node_tree.links.new(n.outputs[2], b.inputs['Base Color'])
    for n, o in O.items():
        o.rotation_mode = 'QUATERNION'
        if n.startswith('Siding'): o.matrix_world = Matrix.Translation((10, 0, 0)) @ o.matrix_world
    def turned(n, axis, a): c = O[n].matrix_world.translation.copy(); O[n].matrix_world = Matrix.Translation(c) @ Matrix.Rotation(math.radians(a), 4, axis) @ Matrix.Translation(-c) @ O[n].matrix_world
    if '--opened' in argv: ax = P((.956, -.294, 0)); turned('Cellar.leaf.L', ax, -165); turned('Cellar.leaf.R', ax, 165); O['Cellar.snow'].hide_render = True; turned('Siding.flap.L', 'Z', 100); turned('Siding.flap.R', 'Z', -100)
    k = Matrix.Translation(P((10, .04, 3.6 if '--opened' in argv else 2.2))) @ Matrix.Rotation(math.radians(90), 4, 'Z'); O['Siding.truck'].matrix_world = k; O['Siding.wheel'].hide_render = True
    for a in (-.32, .32):
        for b_ in (-.30, .30): c = O['Siding.wheel'].copy(); s.collection.objects.link(c); c.hide_render = False; c.matrix_world = k @ Matrix.Translation(P((a, .22, b_)))
    g = bpy.data.materials.new('Plain'); g.use_nodes = True; g.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*SNOW, 1); g.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = .9; bpy.ops.mesh.primitive_plane_add(size=90, location=(5, 0, 0)); bpy.context.object.data.materials.append(g)
    s.world = bpy.data.worlds.new('W'); s.world.use_nodes = True; s.world.node_tree.nodes['Background'].inputs[0].default_value = (.10, .15, .28, 1); s.world.node_tree.nodes['Background'].inputs[1].default_value = .8
    d = bpy.data.lights.new('Moon', 'SUN'); d.color = (.62, .76, 1.); d.energy = 1.7; o = bpy.data.objects.new('Moon', d); s.collection.objects.link(o); o.rotation_euler = Vector((-.45, .55, -.62)).to_track_quat('-Z', 'Y').to_euler()
    for x, z, h, e in ((3.2, 3.4, 2.8, 240), (13.6, 4.4, 2.8, 240), (10.63, .34, 1.30, 9)): d = bpy.data.lights.new('Lamp', 'POINT'); d.color = (1., .62, .30); d.energy = e; o = bpy.data.objects.new('Lamp', d); s.collection.objects.link(o); o.location = (x, z, h)
    s.render.engine = 'BLENDER_EEVEE'; s.view_settings.view_transform = 'Standard'; s.view_settings.exposure = .5; s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = 1920, 1080, int(arg('--percent', '50')); cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); s.collection.objects.link(cam); s.camera = cam
    V = dict(cellardoor=((3.4, 1.5, -2.2), (.05, .15, 0), 30), cellarabove=((2.0, 2.1, .5), (0, .1, 0), 26), siding=((14.4, 1.65, 6.4), (10, .75, 1.6), 24), sidingfront=((10.6, 1.5, 5.0), (10, 1.05, 0), 26), sidingfar=((16.5, 1.7, 12.5), (10, .8, 2.5), 34), sidingheap=((8.2, 1.7, 9.4), (10, .4, 5.2), 26), sidingback=((14.5, 1.8, -5.5), (10, .8, -1), 28))
    for name in shots: at, to, lens = V[name]; cam.location = P(at); cam.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; s.render.filepath = str(pathlib.Path(argv[0]) / (name + arg('--tag', '') + '.png')); bpy.ops.render.render(write_still=True); print('SHOW', name, flush=True)
    sys.exit()
for f in ('Prison.glb', 'PrisonMine.glb', 'PrisonWays.glb', 'PrisonDuo.glb'):
    if (ROOT / 'Map' / f).exists(): bpy.ops.import_scene.gltf(filepath=str(ROOT / 'Map' / f))
GLOW = {'Glow.flame': (1.35, .92, .42), 'Glow.joint': (1.4, .95, .45), 'Glow.night': (.45, .75, 1.3)}
for m in bpy.data.materials:
    b = m.node_tree.nodes.get('Principled BSDF') if m.use_nodes else None
    if not b: continue
    m.use_backface_culling = True; c = b.inputs['Base Color']; e = m.node_tree.nodes.new('ShaderNodeEmission'); o = next(n for n in m.node_tree.nodes if n.type == 'OUTPUT_MATERIAL')
    if c.links: m.node_tree.links.new(c.links[0].from_socket, e.inputs[0])
    else: e.inputs[0].default_value = (*GLOW.get(m.name, tuple(c.default_value)[:3]), 1)
    m.node_tree.links.new(e.outputs[0], o.inputs[0])
O = {o.name: o for o in bpy.data.objects}; W = 'Way.shelf' in O; D = 'Big.Box' in O
for n, o in O.items():
    o.rotation_mode = 'XYZ'
    if n.startswith(('Prop.', 'Crack', 'Pile', 'Tip.arms', 'Tip.stand', 'Heart.cave', 'Heart.core', 'Notch', 'Ride.', 'Wedge.', 'Big.')) or n.startswith('Seam') and n.count('.') == 1: o.hide_render = True
def show(name, at, m=Matrix.Identity(4), k=1.):
    c = O[name].copy(); s.collection.objects.link(c); c.hide_render = False; c.parent = None; c.matrix_world = Matrix.Translation(P(at)) @ m @ Matrix.Scale(k, 4); return c
yaw = lambda a: Matrix.Rotation(math.radians(a), 4, 'Z')
if W:
    O['Shelf'].hide_render = O['Cart'].hide_render = True; me = O['Rock'].data; mw = O['Rock'].matrix_world; bm = bmesh.new(); bm.from_mesh(me); gone = []                 # as the game cuts the wall
    for f in bm.faces:
        v = [mw @ x.co for x in f.verts]; lo, hi = [Vector([fn(p[i] for p in v) for i in range(3)]) for fn in (min, max)]
        if hi.y > 3.95 and lo.y < 4.55 and lo.z < 1.80 and hi.z > .06 and hi.x < -8.0: gone.append(f)
    print('CUT', len(gone)); bmesh.ops.delete(bm, geom=gone, context='FACES'); bm.to_mesh(me); bm.free(); v = Matrix.Translation(P((-7.95, 0, 5.68))); swing = v @ yaw(float(arg('--swing', '0'))) @ v.inverted()
    finds = ('Coalshine Amber CrystalRose CrystalIce CrystalGreen Bauble', 'Soldier Bell Mitten Gingerbread Horseshoe', 'Skate Spoon Sprats Key Star', 'Crown1 Crown2 Crown3 Crown4 Crown5 Crown6')
    for y, row in zip((.75, 1.20, 1.65, 2.10), finds):
        row = row.split()
        for i, n in enumerate(row): o = O['Prop.' + n]; k = .13; low = min(c.co.z for c in o.data.vertices) * k; c = show('Prop.' + n, (-7.82, y - low, 3.85 + 1.80 * (i + .5) / len(row)), yaw(90), k); c.matrix_world = swing @ c.matrix_world
    for n in ('Way.shelf', 'Way.point', 'Way.latch'): O[n].matrix_world = swing @ O[n].matrix_world
    O['Way.nail'].hide_render = True
    for k, (y, a) in enumerate(((.30, .035), (.72, -.05), (1.14, .025))):
        up = k < int(arg('--nailed', '3')); O[f'Way.board{k}'].hide_render = not up
        for e in (-1, 1) if up else (): show('Way.nail', (-8.239, y - e * a * .32, 4.25 + e * .32))
    show('Ride.truck', (2.70, 0, -5.05)); [show('Ride.wheel', (2.70 + a, .22, -5.05 + b)) for a in (-.32, .32) for b in (-.30, .30)]
    for x, full in ((-3.4, 0), (-1.2, 1)):                                                      # today's cart at the coal, empty with the sack and full with somebody under it
        show('Cart2.frame', (x, 0, 5.30)); show('Cart2.tub', (x, 0, 5.30)); [show('Cart2.wheel', (x + a, .20, 5.30 + b)) for a in (-.3, .3) for b in (-.26, .26)]; show('Ride.sack', (x, 0, 5.30)); [show(f'Ride.cover{k + 1}', (x, 0, 5.30)) for k in range(4 * full)]
    [show('Ride.tunnel', (20 + 6 * k, 0, 0)) for k in range(3)]; show('Ride.flaps', (38, 0, 0)); show('Ride.truck', (31.6, 0, 0)); show('Ride.load', (31.6, 0, 0)); [show('Ride.wheel', (31.6 + a, .22, b)) for a in (-.32, .32) for b in (-.30, .30)]
if D:
    x, how = 2.85, arg('--block', 'out')
    if how != 'shut':
        for n in ('Seam5.0.d0', 'Seam5.back.d0'): O[n].hide_render = True
    if how == 'out': show('Wedge.block', (x, 1.25, 6.40 - .16)); show('Wedge.joint', (x, 1.25, 6.40)); show('Prop.Wedge', (x - .57, 1.25, 5.90))
    if how == 'pieces': show('Wedge.joint', (x, 1.25, 6.40)); [show(f'Wedge.block.{k}', (x + O[f'Wedge.block.{k}'].location.x, O[f'Wedge.block.{k}'].location.z, O[f'Wedge.block.{k}'].location.y - .16)) for k in range(5)]      # the five put together again
    if how == 'broken':
        show('Wedge.niche', (x, 1.25, 6.40)); q = ((-.62, .30, -1.05, 20), (.66, .27, -.90, -35), (.05, .25, -1.45, 60), (-.55, .24, -.55, -12), (.60, .23, -.45, 28))
        for k, (a, h, z, t) in enumerate(q): show(f'Wedge.block.{k}', (x + a, h, 6.40 + z), Matrix.Rotation(math.radians(70 + 9 * k), 4, 'X') @ yaw(t))
        show('Big.Box', (x, 1.25 - .435, 6.40 + .52))
    show('Big.Box', (7.33, 1.25, 3.83)); show('Big.Box.drum', (7.33, 1.35, 3.744)); show('Big.Box.lid', (7.33, 1.487, 3.988), Matrix.Rotation(math.radians(-105), 4, 'X')); show('Big.Box.crank', (7.556, 1.35, 3.744)); show('Big.Box.pair', (7.33, 1.3875, 3.892), yaw(25))
    show('Big.Star.chain', (-5.70, 4.57, 1.90)); show('Big.Star', (-5.70, 3.55, 1.90), yaw(20)); show('Big.Star.glass', (-5.70, 3.55, 1.90), yaw(20)); show('Big.Horn', (6.35, .86, 3.95)); show('Big.Horn.plate', (6.35, 1.043, 3.94)); show('Big.Horn.crank', (6.572, .955, 3.97)); show('Big.Horse', (-7.62, 0, 1.15))
    show('Big.Bell.frame', (-1.90, 1.95, 5.90)); show('Big.Bell', (-1.90, 1.985, 5.645)); show('Big.Bell.clapper', (-1.90, 1.985, 5.645)); led = lambda u: (-4.70 + .7071 * (.10 + u), 0, -.60 - .7071 * (.10 - u)); show('Prop.Rag', (led(.62)[0], .930 + .025, led(.62)[2]), yaw(-45) @ Matrix.Rotation(math.radians(90), 4, 'X'))      # the ledge, u metres to the right of its middle as one stands before it
    for i in range(3): show('Prop.Chalk', (led(-.62 + .16 * i)[0], .941, led(-.62 + .16 * i)[2]), yaw(-45 + 6 * i))
    for i, n in enumerate(('Prop.Wedge', 'Prop.Chalk', 'Prop.Rag', 'Big.Plate')): show(n, (-.55 + .42 * i, 30, 0), yaw(50 if i < 3 else 0) @ Matrix.Rotation(math.radians(-20), 4, 'X'))
s.render.engine = 'BLENDER_EEVEE'; s.view_settings.view_transform = 'Standard'; s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = 1920, 1080, int(arg('--percent', '50'))
SHOTS = dict(shut=((-5.5, 1.55, 4.0), (-7.95, 1.25, 4.75), 26), shelffar=((-2.8, 1.6, 1.0), (-7.9, 1.2, 4.6), 24), ajar=((-6.55, 1.45, 3.05), (-8.2, .95, 4.35), 22), gap=((-7.72, 1.25, 3.55), (-8.4, .75, 4.35), 18), cleft=((-8.05, 1.40, 4.20), (-9.6, 1.10, 4.37), 15), bend=((-9.15, 1.40, 4.35), (-10.4, 1.15, 5.05), 14), cellar=((-10.72, 1.45, 4.95), (-13.2, 1.00, 3.95), 15), cellarback=((-12.7, 1.60, 4.0), (-10.8, .75, 4.35), 15), hatch=((-11.9, 1.2, 4.25), (-13.1, 2.25, 4.25), 18), lookback=((-10.2, 1.3, 4.95), (-8.0, .9, 4.2), 15),
             truck=((1.2, 1.7, -6.3), (2.7, .55, -5.05), 26), carts=((-2.3, 1.75, 3.2), (-2.3, .65, 5.30), 24), coalcart=((-.35, 1.65, 4.1), (-1.2, .8, 5.30), 28), dark=((20.2, 1.15, 0), (26, .95, 0), 16), darkend=((33.6, 1.2, .1), (38, .95, 0), 18), slate=((-3.0, 1.55, -2.6), (-4.70, 1.25, -.60), 26), slatebars=((-1.2, 1.55, -5.4), (-4.70, 1.35, -.60), 34), slateback=((-6.5, 1.5, 1.3), (-4.70, 1.10, -.60), 24), slatenear=((-4.05, 1.55, -1.25), (-4.70, 1.30, -.60), 20), block=((2.2, 1.5, 3.6), (2.85, 1.15, 6.4), 26), blockside=((4.3, 1.5, 4.6), (2.85, 1.2, 6.3), 26), blocknear=((2.55, 1.45, 4.9), (2.80, 1.30, 6.3), 26), blockfar=((-1.2, 1.6, .2), (2.6, 1.25, 6.4), 30), corner=((4.7, 1.65, 4.9), (6.9, 1.15, 3.9), 24), pair=((7.33, 1.72, 3.35), (7.33, 1.42, 3.89), 40), wedge=((-.55, 30.35, -.75), (-.65, 30, 0), 36), box=((7.1, 1.75, 2.9), (7.33, 1.42, 3.83), 34), horn=((6.0, 1.55, 2.6), (6.35, 1.20, 3.95), 34), star=((-4.0, 1.6, .2), (-5.7, 3.2, 1.9), 28), horse=((-6.0, 1.3, .2), (-7.6, .45, 1.15), 26), bell=((-1.1, 1.6, 4.4), (-1.9, 1.80, 5.7), 32), room=((4.4, 1.75, -3.4), (-4.0, 1.4, 4.6), 18), things=((0, 30.55, -1.5), (0, 30, 0), 44))
s.world = bpy.data.worlds.new('W'); s.world.color = (.35, .33, .30) if 'things' in shots else (1, 0, 1)             # magenta: a hole would show
cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); s.collection.objects.link(cam); s.camera = cam; cam.data.clip_start = .03; cam.data.clip_end = 80
for name in shots: at, to, lens = SHOTS[name]; cam.location = P(at); cam.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; s.render.filepath = str(pathlib.Path(argv[0]) / (name + arg('--tag', '') + '.png')); bpy.ops.render.render(write_still=True); print('SHOW', name, flush=True)
