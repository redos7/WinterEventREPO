"""The baked mine as the game draws it (light in the picture only): Blender -b --factory-startup -P Authoring/prison/check.py -- GLB DIR [--shots a,b] [--percent 60]"""
import bpy, json, math, pathlib, sys
from mathutils import Vector
argv = sys.argv[sys.argv.index('--') + 1:]; arg = lambda n, d: argv[argv.index(n) + 1] if n in argv else d
P = lambda p: Vector((p[0], p[2], p[1]))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=argv[0]); s = bpy.context.scene
for m in bpy.data.materials:
    if not m.use_nodes: continue
    b = m.node_tree.nodes.get('Principled BSDF'); c = b.inputs['Base Color']; e = m.node_tree.nodes.new('ShaderNodeEmission'); o = next(n for n in m.node_tree.nodes if n.type == 'OUTPUT_MATERIAL')
    if c.links: m.node_tree.links.new(c.links[0].from_socket, e.inputs[0])
    else: e.inputs[0].default_value = c.default_value
    m.node_tree.links.new(e.outputs[0], o.inputs[0])
stage = int(arg('--crack', '2'))
for o in bpy.data.objects:
    if o.name.startswith('Crack'): o.hide_render = int(o.name.split('.')[1]) > stage
    if o.name.startswith('Prop.'): o.location = {'Lump0': (-1, 2, .3), 'Lump1': (0, 2, .3), 'Lump2': (1, 2, .3), 'Nut': (-.6, 1.6, .2), 'Pick': (.4, 1.6, .6), 'Mug': (0, 1.4, .3), 'Lamp': (-.25, 1.4, .45)}[o.name[5:]]; o.scale = (.18,) * 3 if o.name[5:8] in ('Lum', 'Nut') else (1,) * 3
s.render.engine = 'BLENDER_EEVEE'; s.view_settings.view_transform = 'Standard'; s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = 1920, 1080, int(arg('--percent', '60'))
SHOTS = dict(room=((-6.2, 2.0, -3.4), (2.0, 1.5, 3.0), 18), hall=((4.4, 1.75, 5.2), (-2.6, 1.45, -4.6), 19), face=((-.95, 1.5, 4.4), (-.95, 1.25, 6.4), 24), cell=((4.0, 1.50, .42), (5.7, 1.24, .02), 26),
             props=((0, 1.0, .6), (0, .3, 1.8), 30), hopper=((1.2, 1.9, -1.2), (2.7, .6, -3.3), 24), guard=((-5.4, 1.7, -4.9), (-2, 1.2, -6.4), 18), bunk=((-4.6, 1.7, .6), (-7.6, 1.1, .2), 22), up=((-2.6, 1.6, -.8), (-1.2, 5, 1.6), 18))
cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); s.collection.objects.link(cam); s.camera = cam; cam.data.clip_start = .03; cam.data.clip_end = 60
for name in arg('--shots', ','.join(SHOTS)).split(','):
    at, to, lens = SHOTS[name]; cam.location = P(at); cam.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
    s.render.filepath = str(pathlib.Path(argv[1]) / (name + '.png')); bpy.ops.render.render(write_still=True)
