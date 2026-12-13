"""Blender 5.x, run in background mode from any directory.

Keep the original Meshy atlas and UVs. Export two lightweight geometry overrides.
Blender +Y becomes Unity +Z through StaticGltf. All cuts are in metres.
"""
import json
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

BASE = Path(__file__).resolve().parents[2] / 'Mod' / 'Grounds'
OUT = BASE / 'RouteFigures.glb'


def largest_shell(bm):
    # Drop tiny islands left when cutting away the old legs.
    unseen = set(bm.verts)
    groups = []
    while unseen:
        queue = [unseen.pop()]
        for vertex in queue:
            for edge in vertex.link_edges:
                other = edge.other_vert(vertex)
                if other in unseen:
                    unseen.remove(other)
                    queue.append(other)
        groups.append(queue)
    keep = set(max(groups, key=len))
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v not in keep], context='VERTS')


def repair(obj):
    fox = obj.name == 'route_fox'
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.00001)
    if fox:
        # Clear the fused lower legs and the brush, retaining ears, muzzle and ruff.
        for axis, depth in [((0, 0, 1), .202), ((0, 1, 0), -.205)]:
            bmesh.ops.bisect_plane(bm, geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
                                   plane_co=Vector(axis)*depth, plane_no=axis, clear_inner=True)
        largest_shell(bm)
    uv = bm.loops.layers.uv.active
    # Paint the underside with a swatch from the same subject, never interpolate
    # across atlas islands. Use the opposite side of the garment for the lining.
    sample = Vector((.06, .024, .282) if fox else (-.173, -.06, .65))
    panel = min(bm.faces, key=lambda f: (f.calc_center_median()-sample).length)
    swatch = sum((loop[uv].uv for loop in panel.loops), Vector((0, 0))) / len(panel.loops)
    edges = [e for e in bm.edges if e.is_boundary]
    before = len(edges)
    patches = bmesh.ops.holes_fill(bm, edges=edges)['faces'] if fox else []
    # A few seams share vertices. Walk a single directed loop at a time at
    # these junctions, capping the shortest cycle first.
    while True:
        border = [e for e in bm.edges if e.is_boundary]
        if not border:
            break
        path = [border[0].link_loops[0].vert]
        while True:
            edge = next(e for e in border if e.link_loops[0].vert == path[-1])
            border.remove(edge)
            vertex = edge.other_vert(path[-1])
            if vertex in path:
                ring = path[path.index(vertex):]
                centre = bm.verts.new(sum((v.co for v in ring), Vector()) / len(ring))
                for a, b in zip(ring, ring[1:] + ring[:1]):
                    patches.append(bm.faces.new((b, a, centre)))
                break
            path.append(vertex)
    for face in patches:
        face.smooth = True
        for loop in face.loops:
            loop[uv].uv = swatch
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    remaining = [e for e in bm.edges if e.is_boundary]
    print(obj.name, 'vertices', len(bm.verts), 'faces', len(bm.faces),
          'open edges', before, '->', len(remaining), flush=True)
    assert not remaining and len(bm.faces) > 450
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.materials.clear()
    obj.data.update()


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(BASE/'RouteModels.glb'))
for obj in list(bpy.context.scene.objects):
    if obj.name in ('route_villager','route_fox'):
        repair(obj)
    else:
        bpy.data.objects.remove(obj, do_unlink=True)
bpy.ops.export_scene.gltf(filepath=str(OUT), export_format='GLB', export_materials='NONE',
                          export_texcoords=True, export_normals=True, export_yup=True)
data = OUT.read_bytes()
doc = json.loads(data[20:20+int.from_bytes(data[12:16], 'little')])
assert len(doc['meshes']) == 2 and 'images' not in doc
for mesh in doc['meshes']:
    prim, = mesh['primitives']
    assert {'POSITION','NORMAL','TEXCOORD_0'} <= prim['attributes'].keys()
