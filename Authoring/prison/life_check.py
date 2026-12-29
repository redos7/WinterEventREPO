"""The baked files of the visits, the dice and the way out inside the baked mine, as the game draws them: only their own pictures, one side of
each face: Blender -b --factory-startup -P Authoring/prison/life_check.py -- OUTDIR --shots a,b [--open DEGREES] [--percent 50] [--hole 0-3] [--board] [--noroof]"""
import bmesh, bpy, math, pathlib, sys
from mathutils import Euler, Matrix, Vector
argv = sys.argv[sys.argv.index('--') + 1:]; arg = lambda n, d=None: argv[argv.index(n) + 1] if n in argv else d
ROOT = pathlib.Path(__file__).resolve().parents[2]; P = lambda p: Vector((p[0], p[2], p[1]))
bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene
for f in ('Prison.glb', 'PrisonMine.glb', 'PrisonLife.glb', 'PrisonEscape.glb'):
    if (ROOT / 'Map' / f).exists(): bpy.ops.import_scene.gltf(filepath=str(ROOT / 'Map' / f))
GLOW = {'Glow.flame': (1.35, .92, .42)}
for m in bpy.data.materials:
    b = m.node_tree.nodes.get('Principled BSDF') if m.use_nodes else None
    if not b: continue
    m.use_backface_culling = True; c = b.inputs['Base Color']; e = m.node_tree.nodes.new('ShaderNodeEmission'); o = next(n for n in m.node_tree.nodes if n.type == 'OUTPUT_MATERIAL')
    if c.links: m.node_tree.links.new(c.links[0].from_socket, e.inputs[0])
    else: e.inputs[0].default_value = (*GLOW[m.name], 1) if m.name in GLOW else c.default_value
    m.node_tree.links.new(e.outputs[0], o.inputs[0])
O = {o.name: o for o in bpy.data.objects}
for n, o in O.items():
    o.rotation_mode = 'XYZ'
    if n.startswith(('Prop.', 'Crack', 'Pile', 'Cart', 'Tip.arms', 'Tip.stand', 'Heart.cave', 'Heart.core', 'Notch')) or n.startswith('Seam') and n.count('.') == 1: o.hide_render = True
def show(name, at, turn=(0, 0, 0), k=1.): c = O[name].copy(); s.collection.objects.link(c); c.hide_render = False; c.parent = None; c.matrix_world = Matrix.Translation(P(at)) @ Euler(turn).to_matrix().to_4x4() @ Matrix.Scale(k, 4); return c
if 'VisitDoor.leaf' in O:
    O['VisitDoor.leaf'].rotation_euler = (0, 0, math.radians(float(arg('--open', '0'))))
    show('Prop.Die', (4.70, .6635, .16), (0, 0, .5), .085); show('Prop.DieKing', (4.84, .6635, -.02), (math.pi / 2, 0, 1.2), .085); show('Prop.DiceCup', (4.62, .622, .34), (0, 0, 2.2)); show('Prop.Mug', (.36, .979 + .055, -4.10), (0, 0, 2.4)); show('Prop.Treat', (.52, .979 + .135, -4.02), (.0, 0, math.pi + .2), .13)
    for i, (n, k) in enumerate((('Prop.Die', .085), ('Prop.DieKing', .085), ('Prop.DiceCup', 1.), ('Prop.Treat', .13), ('Prop.Treat1', .13), ('Prop.Treat2', .13), ('Prop.Trowel', 1.), ('Prop.Scoop', 1.))):
        if n in O: show(n, (-.75 + i * .25, 30.0 - (.07 if 'Cup' in n else 0), 0), (.35 if 'Treat' not in n else 0, 0, .5 if 'Die' in n else 0), k)
        if n == 'Prop.Scoop' and n in O: show('Prop.Trowel', (-.75 + i * .25, 30., 0), (.35, 0, 0))
if 'Escape.rim' in O:
    import json
    me = O['Rock'].data; mw = O['Rock'].matrix_world; bm = bmesh.new(); bm.from_mesh(me); gone = []                     # as the game cuts the wall
    for f in bm.faces:
        v = [mw @ x.co for x in f.verts]; lo, hi = [Vector([fn(p[i] for p in v) for i in range(3)]) for fn in (min, max)]
        if hi.y > -1.20 and lo.y < -.30 and lo.z < .78 and hi.z > .06 and hi.x < -7.6: gone.append(f)
    print('CUT', len(gone)); bmesh.ops.delete(bm, geom=gone, context='FACES'); bm.to_mesh(me); bm.free(); hole = int(arg('--hole', '0')); O['Escape.heap'].hide_render = hole == 0; O['Escape.board'].hide_render = '--board' not in argv; O['Escape.roof'].hide_render = '--noroof' in argv
    if 'Escape.earth' in O: O['Escape.earth'].hide_render = True
    if hole: O['Escape.stone'].matrix_world = Matrix.Translation(P((-7.62, .13, .30))) @ Euler((0, math.radians(82), math.radians(12))).to_matrix().to_4x4()
s.render.engine = 'BLENDER_EEVEE'; s.view_settings.view_transform = 'Standard'; s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = 1920, 1080, int(arg('--percent', '50'))
SHOTS = dict(dice=((3.25, 1.50, -.35), (4.9, .62, .12), 30), dicetop=((4.02, 1.45, .0), (4.80, .62, .10), 30), far=((.2, 1.6, 1.6), (4.8, .9, .1), 24), hatchin=((.75, 1.45, -3.0), (.40, 1.0, -4.2), 30), hatchout=((.10, 1.45, -5.5), (.42, .95, -4.2), 30), door=((4.6, 1.50, -4.5), (5.0, 1.15, -7.), 20), doornear=((4.9, 1.5, -5.6), (4.85, 1.22, -7.), 26), bars=((-1.0, 1.6, -2.4), (4.6, 1.2, -6.8), 24), props=((.15, 30.34, -2.0), (.15, 29.98, 0), 40),
             hole=((-5.7, 1.45, -.2), (-8., .40, -.72), 24), holenear=((-6.7, .75, -.75), (-8.3, .35, -.75), 22), holefar=((-2.6, 1.6, -5.6), (-8., .5, -.6), 24), crawl=((-8.75, .50, -.75), (-12.5, .52, -.75), 16), back=((-11.3, .55, -.75), (-8.2, .40, -.75), 16), den=((-11.9, .85, .35), (-14.2, .80, -1.6), 14), denup=((-13.9, .55, -1.9), (-12.4, 1.2, .3), 14))
s.world = bpy.data.worlds.new('W'); s.world.color = (.35, .33, .30) if 'props' in arg('--shots', '') else (1, 0, 1)
cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); s.collection.objects.link(cam); s.camera = cam; cam.data.clip_start = .03; cam.data.clip_end = 60
for name in arg('--shots').split(','):
    at, to, lens = SHOTS[name]; cam.location = P(at); cam.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; s.render.filepath = str(pathlib.Path(argv[0]) / (name + arg('--tag', '') + '.png')); bpy.ops.render.render(write_still=True)
