"""Blender 5.2 in background mode. Arguments after -- are the source and output folders."""
from pathlib import Path
import math
import sys

import bpy
import numpy as np


def bake(name, budget, src, dest):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 1
    bpy.ops.import_scene.gltf(filepath=str(src / (name + '.glb')))
    hi, = [o for o in scene.objects if o.type == 'MESH']
    lo = hi.copy()
    lo.data = hi.data.copy()
    scene.collection.objects.link(lo)
    bpy.ops.object.select_all(action='DESELECT')
    lo.select_set(True)
    bpy.context.view_layer.objects.active = lo
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=.00005)
    bpy.ops.object.mode_set(mode='OBJECT')
    dec = lo.modifiers.new('Reduce', 'DECIMATE')
    dec.ratio = budget / len(lo.data.polygons)
    dec.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=dec.name)
    mesh = lo.data
    print(name, len(hi.data.polygons), '->', len(mesh.polygons), flush=True)
    assert len(mesh.polygons) <= budget + 2
    if mesh.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(47))
    while mesh.uv_layers:
        mesh.uv_layers.remove(mesh.uv_layers[0])
    mesh.uv_layers.new(name='Bake')
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(65), island_margin=.002)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=.0065, rotate=True, shape_method='CONVEX')
    bpy.ops.object.mode_set(mode='OBJECT')

    # Project unlit paint and linear metallic/roughness onto the same low-poly UVs.
    target = bpy.data.materials.new('Target')
    target.use_nodes = True
    mesh.materials.clear()
    mesh.materials.append(target)
    nodes = target.node_tree.nodes
    tex = nodes.new('ShaderNodeTexImage')
    nodes.active = tex
    hi.select_set(True)
    shader = hi.data.materials[0].node_tree
    bsdf = next(n for n in shader.nodes if n.type == 'BSDF_PRINCIPLED')
    out = next(n for n in shader.nodes if n.type == 'OUTPUT_MATERIAL')
    packed = shader.nodes.new('ShaderNodeCombineColor')
    for i, key in enumerate(['Metallic', 'Roughness']):
        socket = bsdf.inputs[key]
        if socket.is_linked:
            shader.links.new(socket.links[0].from_socket, packed.inputs[i])
        else:
            packed.inputs[i].default_value = socket.default_value
    emit = shader.nodes.new('ShaderNodeEmission')
    shader.links.new(emit.outputs[0], out.inputs['Surface'])
    for channel, source in [('paint', bsdf.inputs['Base Color'].links[0].from_socket),
                            ('finish', packed.outputs[0])]:
        shader.links.new(source, emit.inputs[0])
        img = bpy.data.images.new(channel, width=1024, height=1024, alpha=False)
        if channel == 'finish':
            img.colorspace_settings.name = 'Non-Color'
        tex.image = img
        bpy.ops.object.bake(type='EMIT', use_selected_to_active=True, cage_extrusion=.022,
                            max_ray_distance=.10, margin=6, margin_type='EXTEND')
        img.file_format = 'PNG'
        img.filepath_raw = str(dest / (name + '-' + channel + '.png'))
        img.save()

    # Preserve seams, split normals and glTF's Y-up, top-left convention.
    mesh.calc_loop_triangles()
    def gltf(v):
        return v.x, v.z, -v.y
    corners = []
    for tri in mesh.loop_triangles:
        for i in tri.loops:
            co = mesh.vertices[mesh.loops[i].vertex_index].co
            uv = mesh.uv_layers.active.data[i].uv
            corners.append((*gltf(co), *gltf(mesh.corner_normals[i].vector), uv.x, 1-uv.y))
    vertices, indices = np.unique(np.array(corners, dtype='<f4'), axis=0, return_inverse=True)
    np.savez(dest / (name + '.npz'), vertices=vertices, faces=indices.reshape(-1, 3))


if __name__ == '__main__':
    source, output = map(Path, sys.argv[sys.argv.index('--') + 1:])
    output.mkdir(parents=True, exist_ok=True)
    for key, faces in [('samovar', 2200), ('canes', 1450), ('mug', 480)]:
        bake(key, faces, source, output)
