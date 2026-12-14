"""Blender background review of the embedded room adjustments and original meshes.
Run with -- output-directory [--full] [--before] [--estate]. No project files are saved.
These are offline checks. Dynamic quest props, text, and gameplay effects need the client.
"""
import bpy
import sys
import math
import json
from pathlib import Path
from mathutils import Vector

args = sys.argv[sys.argv.index('--')+1:]
out = Path(args[0])
out.mkdir(parents=True, exist_ok=True)
root = Path(__file__).resolve().parents[1]
estate = '--estate' in args
bpy.ops.wm.read_factory_settings(use_empty=True)
s = bpy.context.scene
s.render.engine = 'CYCLES'
s.cycles.samples = 5
s.cycles.max_bounces = 2
s.cycles.use_denoising = True
s.world = bpy.data.worlds.new('ambient')
s.world.color = (.19, .21, .26)
s.render.resolution_x = 800
s.render.resolution_y = 500
s.render.resolution_percentage = 100
s.view_settings.view_transform = 'Standard'
models = ['StarlightCabaret.glb'] if estate else ['QuestWing.glb', 'QuestWing2.glb', 'QuestWing3.glb']
for model in models:
    bpy.ops.import_scene.gltf(filepath=str(root/'Map'/model))
    if model == 'QuestWing.glb':
        # Remove retired names before importing the replacement rooms. Blender
        # otherwise numbers the new gauge after the old scale room's gauge.
        for name in json.loads((root/'Mod/Quest/wing.json').read_text())['retired']:
            ob = s.objects.get(name)
            if ob:
                bpy.data.objects.remove(ob, do_unlink=True)
for ob in s.objects:
    if ob.name.startswith(('Prop.', 'Walk ramp ', 'persian_rug.001')):
        ob.hide_render = True
    if ob.type == 'LIGHT':
        # Undo the glTF candela conversion for the offline watt-based review.
        # The in-game local lights do not cast shadows through the shades.
        ob.data.energy *= 110
        ob.data.use_shadow = False
        ob.data.shadow_soft_size = .42
for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    nt = mat.node_tree
    bs = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if not bs:
        continue
    if mat.name in ('Glass', 'WindowGlass'):
        bs.inputs['Alpha'].default_value = 0 if estate else (.13 if '--before' in args else .075)
    if estate or not bs.inputs['Base Color'].links:
        continue
    bs.inputs['Roughness'].default_value = .75
    nt.links.new(bs.inputs['Base Color'].links[0].from_socket, bs.inputs['Emission Color'])
    bs.inputs['Emission Strength'].default_value = .92 if mat.name.startswith('Baked') else .23
if not estate:
    for light in json.loads((root/'Mod/Quest/wing.json').read_text())['lights']:
        data = bpy.data.lights.new('lamp', 'POINT')
        data.energy = 130*light['power']
        data.color = light['color']
        data.shadow_soft_size = .35
        ob = bpy.data.objects.new('lamp', data)
        s.collection.objects.link(ob)
        x, y, z = light['position']
        ob.location = x, z, y


def point(p):
    return Vector((p[0], p[2], p[1]))


def details():
    detail = json.loads((root/'Mod/Venue/rooms.json').read_text())
    if not estate:
        for name, fit in detail['fit'].items():
            ob = s.objects[name]
            ob.location += point(fit)
            ob.scale = ob.scale*point(fit[3:])
    paints = {}
    for name, (color, glow) in {**{key: (f'{rgb:06x}', glow) for key, (rgb, _, glow) in detail['finishes'].items()},
                                'gold': ('d59b53', .08), 'wood': ('633c2b', .045), 'iron': ('353440', .04),
                                'honey': ('ffc276', 1.45), 'red': ('ff5234', .95), 'ice': ('b2e6ff', 1.3), 'jade': ('aeffcc', 1.2)}.items():
        mat = paints[name] = bpy.data.materials.new(name)
        mat.use_nodes = True
        bs = mat.node_tree.nodes.get('Principled BSDF')
        rgb = [(v/255)**2.2 for v in bytes.fromhex(color)]+[1]
        bs.inputs['Base Color'].default_value = rgb
        bs.inputs['Emission Color'].default_value = rgb
        bs.inputs['Emission Strength'].default_value = glow
        bs.inputs['Metallic'].default_value = detail['finishes'].get(name, [0,.45 if name == 'gold' else .05])[1]
    for name, parts in detail['rooms'].items():
        if (name in ('ribbons','foyer','hearth','archive','conservatory','observatory','station','icehouse','keeper','tickets')) != estate:
            continue
        verts, faces, slots = [], [], []
        for p in parts:
            k = len(verts)
            start = len(faces)
            if len(p) == 13:
                count = 3 if p[7:10] == p[10:13] else 4
                verts.extend(point(p[1+i*3:]) for i in range(count))
                faces.append(tuple(range(k, k+count)))
                slots.append(list(paints).index(p[0]))
                continue
            if len(p) == 7:
                a = point(p[1:])
                ext = point(p[4:])/2
                verts.extend([a+ext*Vector((i, j, h)) for h in (-1, 1)
                             for i, j in [(-1, -1), (1, -1), (1, 1), (-1, 1)]])
                n = 4
            else:
                a, b = point(p[1:]), point(p[4:])
                axis = (b-a).normalized()
                u = axis.cross(Vector((0, 0, 1)) if abs(axis.z) < .95 else Vector((1, 0, 0))).normalized()
                v = axis.cross(u)
                n = p[9]
                for c, r in ((a, p[7]), (b, p[8])):
                    for i in range(n):
                        t = math.tau*i/n
                        verts.append(c+r*(u*math.cos(t)+v*math.sin(t)))
            faces.extend([tuple(reversed(range(k, k+n))), tuple(range(k+n, k+2*n))])
            for i in range(n):
                j = (i+1) % n
                faces.append((k+i, k+j, k+n+j, k+n+i))
            slots.extend([list(paints).index(p[0])]*(len(faces)-start))
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(verts, [], faces)
        for mat in paints.values():
            mesh.materials.append(mat)
        mesh.polygons.foreach_set('material_index', slots)
        s.collection.objects.link(bpy.data.objects.new(name, mesh))


if '--before' not in args:
    details()
cam = bpy.data.objects.new('review', bpy.data.cameras.new('view'))
s.collection.objects.link(cam)
s.camera = cam


def render(name, eye, target, lens=15):
    cam.location = eye
    cam.data.lens = lens
    cam.rotation_euler = (Vector(target)-cam.location).to_track_quat('-Z', 'Y').to_euler()
    s.render.filepath = str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)


if estate:
    for name, eye, target in [
        ('conservatory', (0, -6.1, 1.6), (0, 4.5, 3.25)), ('ribbons', (-6.1, -12.8, 1.6), (-9, -9.2, 2)),
        ('hearth', (6, -12.9, 1.6), (9.4, -9.1, 2)), ('foyer', (0, -13.65, 1.62), (0, -8, 2.18)),
        ('archive', (-13.85, -12.45, 1.65), (-17.8, -9.5, 2.05)), ('observatory', (13.56, -11, 1.6), (17, -10, 1.75)),
        ('station', (0, -34.86, 1.6), (0, -28, 2.02)), ('icehouse', (5.28, -31.4, 1.6), (10, -31.5, 1.5)),
            ('tickets', (-6, -30, 1.6), (-9.9, -33, 1.8)), ('keeper', (0, -36.23, 1.62), (0, -39, 1.82))]:
        render(name, eye, target)
else:
    for r in json.loads((root/'Server/data/quest.json').read_text())['rooms']:
        name = r['id']
        if name == 'voyage':
            continue
        x, _, z = r['center']
        w, h, d = r['size']
        bx, by, bz, yaw = r['board']
        sx = 1 if bx < x-.5 else -1
        sz = 1 if bz < z else -1
        if name in ('floor', 'library'):
            sx = 1
        if name == 'bridge':
            sz = -1
        render(name, (x+sx*(w/2-1.24), z+sz*(d/2-1.5), 1.65), (x-sx*w*.12, z-sz*d*.16, 1.75))
        if '--full' not in args:
            continue
        s.render.resolution_percentage = 50
        for idx, (a, b) in enumerate([(-1, -1), (1, 1), (1, -1), (-1, 1)]):
            render(f'{name}-corner{idx}', (x+a*(w/2-1.1), z+b*(d/2-1.2), 1.65), (x, z, 1.85), 10.4)
        for i in (-1, 0, 1):
            eye = (x+i*w*.32, z+i*d*.32, 1.5)
            if name in ('telegraph', 'photolab') and i == 0:
                eye = (x+.5, z, 1.5)
            render(f'{name}-ceiling{i}', eye, (x-i*w*.16 if i else eye[0], z-i*d*.16, h), 10.4)
        s.render.resolution_percentage = 100
