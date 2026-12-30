"""Run in Blender 5 (blender -b --factory-startup -P Authoring/firebird_portrait.py)
to photograph firebird_suit for the 128 px wardrobe tile. Optional -- <folder>
adds full-length turnarounds, a lift and the sleeping dress form. The ivory display head is only in the portrait.
"""
import sys
from pathlib import Path
from math import cos, sin, pi

import bpy
from mathutils import Matrix, Vector
import numpy as np

sys.path.insert(0, str(Path(__file__).parent.resolve()))
import firebird_suit as suit

suit.generate()
suit.socket = 'Face'
suit.lathe([(1.328, .215), (1.334, .25), (1.465, .253), (1.51, .241), (1.62, .19), (1.72, .02)], 'e2e5eb', segments=50)
suit.lathe([(1.252,.199),(1.275,.24),(1.309,.25),(1.321,.247)], 'edeef4', segments=50)
suit.lathe([(1.307,.231),(1.35,.231)], '36203c', segments=44)


def bead(center, radius, col, mat='silk'):
    suit.lathe([(radius*sin(a), radius*cos(a)) for a in np.linspace(-1.566, 1.566, 24)], col, mat, center, 38)


for side, _ in suit.SIDES:
    p = np.array((side*.1215,1.473,.166))
    bead(p, .116, '644f74')
    bead(p+[0,.001,.008], .112, 'fbfaff')
    bead(p+[-.016*side-.007,-.004,.111], .038, '080b18')
    bead(p+[-.016*side+.005,.01,.144], .008,'fcfbe9','flame')

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 18
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 4
scene.cycles.transparent_max_bounces = 1
scene.view_settings.view_transform = 'Standard'
scene.render.resolution_percentage = 100
scene.render.image_settings.color_mode = 'RGB'
scene.render.image_settings.file_format = 'PNG'
scene.render.film_transparent = False

world = scene.world = bpy.data.worlds.new('Cabaret')
world.use_nodes = True
tree = world.node_tree
path = tree.nodes.new('ShaderNodeLightPath')
select = tree.nodes.new('ShaderNodeMixRGB')
select.inputs[1].default_value = (.29,.33,.4,1)
select.inputs[2].default_value = (.01445,.0213,.02624,1)
tree.links.new(path.outputs['Is Camera Ray'], select.inputs[0])
tree.links.new(select.outputs[0], tree.nodes.get('Background').inputs['Color'])

poses = []
for mat, group in [(m,g) for m in suit.SURF for g in ('Face','Stand','Suit')]:
    points, colours, tris, hinges = [], [], [], []
    count = 0
    for name,lod,p,n,c,material,cloth,w,uv,t in suit.chunks:
        if material != mat or lod or (name if name in ('Face','Stand') else 'Suit') != group:
            continue
        if name.startswith('Wing'):
            hinges.append((slice(count, count+len(p)), p, suit.REST[name][0]))
        points.extend(p * (1,1,-1))
        col = (c[:,:3] / 255)**2.2 * (c[:,3:] / 255)
        colours.extend(np.c_[col, np.ones(len(col))])
        tris.extend(t[:,::-1] + count)
        count += len(p)
    if not points:
        continue
    mesh = bpy.data.meshes.new(mat)
    mesh.from_pydata(points, [], tris)
    mesh.update()
    mesh.polygons.foreach_set('use_smooth', np.ones(len(tris), dtype=np.bool_))
    ink = mesh.color_attributes.new('silk', 'FLOAT_COLOR', 'POINT')
    ink.data.foreach_set('color', np.array(colours, dtype=np.float32).ravel())
    obj = bpy.data.objects.new(mat, mesh)
    scene.collection.objects.link(obj)
    poses.append((group, obj, np.array(points), hinges))
    paint = bpy.data.materials.new(mat)
    mesh.materials.append(paint)
    paint.use_nodes = True
    shader = paint.node_tree.nodes.get('Principled BSDF')
    vertex = paint.node_tree.nodes.new('ShaderNodeVertexColor')
    vertex.layer_name = 'silk'
    for port in ('Base Color', 'Emission Color'):
        paint.node_tree.links.new(vertex.outputs[0], shader.inputs[port])
    shader.inputs['Metallic'].default_value = .88 if mat in ('gold', 'scroll') else .18
    shader.inputs['Roughness'].default_value = .15 if mat == 'gem' else .27 if mat in ('gold', 'scroll') else .44
    shader.inputs['Emission Strength'].default_value = {'flame':2.1, 'petal':.22, 'gem':.48}.get(mat,.11)
    if mat == 'velvet':
        shader.inputs['Sheen Weight'].default_value = .25

for pos, size, strength, col in [
    ((2.5,4,-2.5),2,230,(1,.87,.75)), ((-2.9,2.1,-1.5),1.5,105,(.49,.74,1)),
    ((-.3,3.3,2),1.5,280,(1,.59,.24)), ((0,-.8,-2),1.8,48,(.68,.7,1)),
]:
    bpy.ops.object.light_add(type='AREA', location=pos)
    lamp = bpy.context.object
    lamp.rotation_euler = (Vector((0,1,0)) - lamp.location).to_track_quat('-Z','Y').to_euler()
    lamp.data.energy, lamp.data.color, lamp.data.size = .62*strength, col, size

bpy.ops.object.camera_add()
camera = scene.camera = bpy.context.object
camera.data.type = 'ORTHO'


def render(where, h, width, tilt, resolution, lift=0, display=False):
    for group, obj, points, hinges in poses:
        obj.hide_render = group == ('Face' if display else 'Stand')
        obj.location.y = .10 if display and group == 'Suit' else 0
        # KinDrive applies roll, pitch and sweep in the chest frame.
        for where_, p, pos in hinges:
            side = np.sign(pos[0])
            q = (p-pos) @ suit.rot(side*(5 + lift*42)).T
            a = (.31-.28*lift)*side
            b = .07-.16*lift
            q = q @ np.array([[1,0,0],[0,cos(b),sin(b)],[0,-sin(b),cos(b)]])
            q = q @ np.array([[cos(a),0,-sin(a)], [0,1,0], [sin(a),0,cos(a)]]) + pos
            points[where_] = q*(1,1,-1)
        if hinges:
            obj.data.vertices.foreach_set('co', np.float32(points).ravel())
            obj.data.update()
    center = Vector((0,h,0))
    camera.location = center + Vector((sin(tilt)*6,.38,-cos(tilt)*6))
    back = (camera.location-center).normalized()
    right = Vector((0,1,0)).cross(back).normalized()
    camera.rotation_euler = Matrix([right, back.cross(right), back]).transposed().to_euler()
    camera.data.ortho_scale = width
    scene.render.resolution_x = scene.render.resolution_y = resolution
    scene.render.filepath = str(where)
    bpy.ops.render.render(write_still=True)


render(suit.OUT/'portrait5.png', 1.52, 1.47, .215, 128)
if '--' in sys.argv:
    root = Path(sys.argv[sys.argv.index('--')+1])
    for name, tilt in [('front',0), ('back',pi), ('side',1.3)]:
        render(root / ('firebird-'+name+'.png'), 1.09, 2.35, tilt, 750)
    render(root/'firebird-lift.png', 1.09, 2.35, -.50, 750, lift=1.)
    render(root/'firebird-turn.png', 1.09, 2.35, 2.57, 750, lift=.7)
    render(root/'firebird-display.png', 1.17, 2.49, 0, 750, lift=.68, display=True)
