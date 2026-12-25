"""Blender -b --factory-startup --python-exit-code 1 -P Authoring/prison/export_characters.py: Mod/Prison/guard.bin and mouse.bin.

PRC1, little endian: magic, jpeg bytes, vertices, indices, bones; the jpeg; bones (name length, name, parent or -1, xyz of the joint
from the feet); vertices (xyz, normal as 4 signed bytes, uv, 4 joints, 4 weights as bytes); indices as ushort. Metres, Unity's axes, facing +z,
every joint unturned at rest."""
import bpy, pathlib, struct, subprocess, sys
import numpy as np
from mathutils import Vector
HERE = pathlib.Path(__file__).resolve().parent; sys.path.insert(0, str(HERE)); import characters as ch
OUT = HERE.parents[1] / 'Mod/Prison'; OUT.mkdir(parents=True, exist_ok=True)
unity = lambda v, k: (-v[0] * k, v[2] * k, -v[1] * k)


def write(name, scale, bones, faces, image, size, dark_uv):
    """faces: [((position, normal, uv, [(joint, weight)]) x3)] in the model's units with the feet at zero."""
    jpeg = subprocess.run(['/opt/homebrew/bin/ffmpeg', '-v', 'error', '-i', '-', '-vf', f'scale={size}:{size}:flags=lanczos', '-q:v', '3', '-frames:v', '1', '-f', 'mjpeg', '-'], input=image, stdout=subprocess.PIPE, check=True).stdout
    seen, index = {}, []
    for tri in faces:
        for p, n, uv, joints in reversed(tri):
            joints = sorted(joints, key=lambda j: -j[1])[:4]; total = sum(w for _, w in joints); w8 = [round(w / total * 255) for _, w in joints]; w8[0] += 255 - sum(w8)
            ids = [j for j, _ in joints] + [0] * (4 - len(joints)); w8 += [0] * (4 - len(w8)); n = Vector(unity(n, 1)).normalized()
            key = struct.pack('<3f4b2f4B4B', *unity(p, scale), *(round(c * 127) for c in n), 0, *(uv or dark_uv), *ids, *w8); index.append(seen.setdefault(key, len(seen)))
    assert len(seen) < 65536
    out = bytearray(struct.pack('<4s4I', b'PRC1', len(jpeg), len(seen), len(index), len(bones)) + jpeg); names = [b[0] for b in bones]
    for bone, parent, at in bones: out += struct.pack('<B', len(bone)) + bone.encode() + struct.pack('<i3f', names.index(parent) if parent else -1, *unity(at, scale))
    out += b''.join(seen) + struct.pack(f'<{len(index)}H', *index); (OUT / (name + '.bin')).write_bytes(out)
    top = max(struct.unpack_from('<3f', k)[1] for k in seen); print('WROTE', name, len(seen), 'vertices', len(index) // 3, 'triangles', len(bones), 'bones', round(len(out) / 1048576, 2), 'MB, height', round(top, 3))


def picture(material):
    i = next(n for n in material.node_tree.nodes if n.type == 'TEX_IMAGE').image; px = np.empty(i.size[0] * i.size[1] * 4, np.float32); i.pixels.foreach_get(px)
    px = px.reshape(i.size[1], i.size[0], 4)[::16, ::16, :3].sum(2); y, x = np.unravel_index(px.argmin(), px.shape); return bytes(i.packed_file.data), ((x * 16 + 8) / i.size[0], (y * 16 + 8) / i.size[1])


def corners(me, move, joints, plain):
    me.calc_loop_triangles(); uv = me.uv_layers.active.data
    for t in me.loop_triangles:
        yield [(me.vertices[me.loops[l].vertex_index].co + move, me.corner_normals[l].vector.copy(), None if t.material_index == plain else tuple(uv[l].uv), joints(me.loops[l].vertex_index)) for l in t.loops]


bpy.ops.wm.read_factory_settings(use_empty=True)
g = ch.guard(); names = list(ch.GUARD); up = Vector((0, 0, .5)); faces = []; data = None
for i, name in enumerate(names):
    part = next((c for c in g[name].children if c.type == 'MESH'), None)
    if part is None: continue
    data = data or picture(part.data.materials[0]); faces += corners(part.data, Vector(ch.GUARD[name][1]) + up, lambda _, i=i: [(i, 1.)], len(part.data.materials) - 1)
write('guard', ch.GUARD_HEIGHT, [(n, p, Vector(at) + up) for n, (p, at) in ch.GUARD.items()], faces, data[0], 2048, data[1])

bpy.ops.wm.read_factory_settings(use_empty=True)
base, rig, skin = ch.mouse(); names = list(ch.MOUSE); foot = Vector((.053, .03, .5)); group = {v.index: names.index(v.name) for v in skin.vertex_groups if v.name in names}
weights = [[(group[w.group], w.weight) for w in v.groups if w.group in group and w.weight > .004] or [(0, 1.)] for v in skin.data.vertices]
data = picture(skin.data.materials[0])
write('mouse', ch.MOUSE_HEIGHT, [(n, p, Vector(a) + foot) for n, (p, a, b) in ch.MOUSE.items()], list(corners(skin.data, foot, lambda v: weights[v], -1)), data[0], 1024, data[1])
