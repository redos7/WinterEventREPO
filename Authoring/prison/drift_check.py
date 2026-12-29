"""The baked snowdrift on a plain of the Grounds' snow, by moon and one lantern: Blender -b --factory-startup -P Authoring/prison/drift_check.py -- OUTDIR [--open]
Only a likeness of the yard at night: its colours are NightLevels', its lamps are not where the game has them."""
import bpy, math, pathlib, sys
from mathutils import Euler, Matrix, Vector
argv = sys.argv[sys.argv.index('--') + 1:]; ROOT = pathlib.Path(__file__).resolve().parents[2]; P = lambda p: Vector((p[0], p[2], p[1])); SNOW = (.30, .38, .50)
bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; bpy.ops.import_scene.gltf(filepath=str(ROOT / 'Map/PrisonDrift.glb')); O = {o.name: o for o in bpy.data.objects}
for m in bpy.data.materials:
    b = m.node_tree.nodes.get('Principled BSDF')
    if b and b.inputs['Base Color'].links: t = b.inputs['Base Color'].links[0].from_socket; x = m.node_tree.nodes.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; x.inputs[7].default_value = (*SNOW, 1); m.node_tree.links.new(t, x.inputs[6]); m.node_tree.links.new(x.outputs[2], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .96; m.use_backface_culling = True
for o in O.values(): o.hide_render = True
def show(n, at, turn=(0, 0, 0)): c = O[n].copy(); s.collection.objects.link(c); c.hide_render = False; c.matrix_world = Matrix.Translation(P(at)) @ Euler(turn).to_matrix().to_4x4()
show('Drift.open' if '--open' in argv else 'Drift.whole', (0, 0, 0))
if '--open' in argv: [show(f'Drift.chunk{k % 4}', (math.cos(a) * r, (.05, .08, .10, .13)[k % 4], math.sin(a) * r), (a, k, a * 2)) for k, (a, r) in enumerate(((.3, 2.4), (1.1, 2.9), (2.2, 2.6), (3.0, 3.3), (4.1, 2.5), (5.2, 3.1), (5.9, 2.7)))]
bpy.ops.mesh.primitive_grid_add(x_subdivisions=80, y_subdivisions=80, size=60); g = bpy.context.object; m = bpy.data.materials.new('Plain'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*SNOW, 1); m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = .96; g.data.materials.append(m)
s.world = bpy.data.worlds.new('W'); s.world.use_nodes = True; s.world.node_tree.nodes['Background'].inputs[0].default_value = (.055, .085, .16, 1); s.world.node_tree.nodes['Background'].inputs[1].default_value = 1.
def light(kind, at, colour, power, to=(0, 0, 0)): d = bpy.data.lights.new('L', kind); d.color, d.energy = colour, power; o = bpy.data.objects.new('L', d); s.collection.objects.link(o); o.location = P(at); o.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler(); return d
light('SUN', (-6, 7, -4), (.62, .76, 1.), 1.5).angle = .02; light('POINT', (4.6, 2.6, 3.4), (1., .62, .30), 230)
s.render.engine = 'CYCLES'; s.cycles.samples = 48; s.cycles.use_denoising = True; s.view_settings.view_transform = 'Standard'; s.view_settings.exposure = .5; s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = 1920, 1080, 45; cam = bpy.data.objects.new('C', bpy.data.cameras.new('C')); s.collection.objects.link(cam); s.camera = cam
for n, at, to, lens in (('near', (1.4, 1.6, -4.4), (0, .30, 0), 24), ('far', (4.0, 1.6, -10.5), (0, .6, 0), 24)): cam.location = P(at); cam.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; s.render.filepath = str(pathlib.Path(argv[0]) / (n + ('-open' if '--open' in argv else '') + '.png')); bpy.ops.render.render(write_still=True)
