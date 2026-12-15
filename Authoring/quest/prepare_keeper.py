"""Blender -b --factory-startup --python-exit-code 1 -P Authoring/quest/prepare_keeper.py

Bake the GLB's idle into a small skinned mesh and sampled joint transforms.
The player needs no glTF importer, animation controller or writable asset path.
"""
import math
from pathlib import Path
import struct
import subprocess

import bpy
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
SOURCE = Path(__file__).resolve().parent / "sources" / "Stationmaster.glb"
OUT = ROOT / "Mod" / "Quest" / "stationmaster.bin"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(SOURCE))
scene = bpy.context.scene
rig, = [o for o in scene.objects if o.type == "ARMATURE"]
model, = [o for o in scene.objects if o.type == "MESH" and o.find_armature() == rig]
assert model.find_armature() == rig
mesh = model.data
mesh.calc_loop_triangles()
material, = mesh.materials
color = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs['Base Color']
image = color.links[0].from_node.image
jpeg = subprocess.check_output(["ffmpeg", "-v", "error", "-i", "-", "-vf", "scale=512:512",
                                "-q:v", "2", "-frames:v", "1", "-f", "mjpeg", "-"],
                               input=image.packed_file.data)

# Map Blender's front (-Y) onto the board's outward direction (-Z).
basis = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
start, end = rig.animation_data.action.frame_range
duration = (end - start) * scene.render.fps_base / scene.render.fps
samples = math.ceil(duration * 24)
scene.frame_set(int(start), subframe=start % 1)
evaluated = model.evaluated_get(bpy.context.evaluated_depsgraph_get())
posed = [basis @ evaluated.matrix_world @ v.co for v in evaluated.data.vertices]
lo, hi = [Vector(f(p[i] for p in posed) for i in range(3)) for f in (min, max)]
origin = (lo + hi) * .5
origin.y = lo.y
space = Matrix.Scale(1 / (hi.y - lo.y), 4) @ Matrix.Translation(-origin) @ basis
rest = space @ model.matrix_world
normal = rest.to_3x3().inverted().transposed()
# The source retains the complete Tripo skeleton. A finger, for example,
# follows its forearm rigidly in this idle. Merge its weight into that
# forearm so the player updates only seven transforms per frame.
bones = ["Hips", "Spine", "Head", "Left_UpperArm", "Left_LowerArm",
         "Right_UpperArm", "Right_LowerArm"]
joints = {}
for group in model.vertex_groups:
    bone = rig.data.bones[group.name]
    while bone.name not in bones:
        bone = bone.parent
    joints[group.index] = bones.index(bone.name)
assert 1 <= len(bones) <= 255 and samples > 1
weights = []
for v in mesh.vertices:
    by_joint = {}
    for g in v.groups:
        if g.weight > 0:
            joint = joints[g.group]
            by_joint[joint] = by_joint.get(joint, 0) + g.weight
    influences = sorted(((w, j) for j, w in by_joint.items()), reverse=True)
    assert 1 <= len(influences) <= 4
    influences += [(0, 0)] * (4 - len(influences))
    total = sum(w for w, j in influences)
    weights.append(struct.pack("<4B4f", *(j for w, j in influences), *(w / total for w, j in influences)))

corners = {}
indices = []
uvs = mesh.uv_layers.active.data
for triangle in mesh.loop_triangles:
    # Reflection exchanges the winding. Split only at normal or texture seams.
    for k in reversed(triangle.loops):
        i = mesh.loops[k].vertex_index
        key = (i, tuple(uvs[k].uv), tuple(mesh.corner_normals[k].vector))
        indices.append(corners.setdefault(key, len(corners)))
assert len(corners) < 65536
output = bytearray(struct.pack("<4s5If", b"QSK1", len(jpeg), len(corners), len(indices),
                               len(bones), samples, duration))
output.extend(jpeg)
for i, uv, n in corners:
    output.extend(struct.pack("<8f", *(rest @ mesh.vertices[i].co), *(normal @ Vector(n)).normalized(), *uv))
    output.extend(weights[i])
output.extend(struct.pack("<%dH" % len(indices), *indices))

# Bake parent motion and inverse bind into one rigid transform per bone in
# normalized mesh space. Unity can then blend adjacent poses with identity binds.
bind = [(space @ rig.matrix_world @ rig.data.bones[name].matrix_local).inverted() for name in bones]
for frame in range(samples):
    t = start + (end - start) * frame / samples
    scene.frame_set(math.floor(t), subframe=t % 1)
    for bone in rig.pose.bones:
        if bone.name not in bones:
            # Refuse to drop motion if a future clip drives another bone.
            local = bone.matrix_basis
            assert all(abs(local[i][j] - (i == j)) < .0001
                       for i in range(4) for j in range(4)), bone.name
    for name, inverse in zip(bones, bind):
        motion = space @ rig.matrix_world @ rig.pose.bones[name].matrix @ inverse
        p, q, scale = motion.decompose()
        assert (scale - Vector((1, 1, 1))).length < .002, scale
        output.extend(struct.pack("<7f", *p, q.x, q.y, q.z, q.w))
OUT.write_bytes(output)
print(len(corners), "vertices,", len(indices) // 3, "triangles,", len(bones), "joints,",
      samples, "poses in", duration, "s,", len(output), "bytes")
