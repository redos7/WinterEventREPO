"""Build the wearable GLBs with Blender. Pass character names after -- to export a subset."""
import json
from math import cos, radians, sin
import struct
import sys
import zlib
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from mens import build_bram, build_kaspar
from womens import build_lucia, build_sylvie
from footwear import build_footwear
from winter_men import build_finn, build_otto
from winter_women import build_alba, build_lumi
from father_christmas import build_noel
from snow_maiden import build_yelena
from staff import BUILDERS as STAGE_BUILDERS
from staff_bartender import BUILDERS as BAR_BUILDERS

STAFF_BUILDERS = {**STAGE_BUILDERS, **BAR_BUILDERS}
from guest_cozy import build_mochi, build_cocoa
from guest_spruce import build_spruce
from guest_woodland import build_gingersnap, build_bandit
from ladies_cozy import build_pippa, build_marta
from ladies_frost import build_odette, build_vesper
from ladies_carousel import build_belle
from social_cozy import kitty, pixie
from social_glam import ruby, cleo
from social_nyx import nyx
from newyear_wild import penny, runa
from newyear_table import clementine, bijou, dasha
from grinch import grinch

OUTPUT = HERE.parents[1] / 'Players' / 'Christmas'
FLOOR = -.68642
# Rest-pose positions in Blender axes, relative to the native avatar origin.
# The head cosmetic pivot is at the rear jaw hinge.
ANCHORS = {
    'Head': (0, .25404, .66808),
    'Body': (0, 0, .19000),
    'Waist': (0, 0, -.10200),
    'LegLeft': (.1292435, 0, -.137741),
    'LegRight': (-.1292435, 0, -.137741),
    'ArmLeft': (.262641, 0, .44477),
    'ArmRight': (-.262641, 0, .44477),
}
PARENTS = {'Head': 'Head Top', 'Body': 'Body Top', 'Waist': 'Body Bottom', 'LegLeft': 'Leg Left', 'LegRight': 'Leg Right',
           'ArmLeft': 'Arm Left', 'ArmRight': 'Arm Right'}
# Arm sockets point along local X. The live avatar supplies these rotations.
# Only the standalone GLB needs the lowered rest pose (glTF Z, before X reflection).
ARM_REST = {'ArmLeft': radians(-75), 'ArmRight': radians(75)}
ORIGINAL_BUILDERS = {'Kaspar': build_kaspar, 'Bram': build_bram, 'Lucia': build_lucia, 'Sylvie': build_sylvie}
GUEST_BUILDERS = {'Mochi': build_mochi, 'GingerSnap': build_gingersnap, 'Spruce': build_spruce,
                  'Cocoa': build_cocoa, 'Bandit': build_bandit,
                  'Pippa': build_pippa, 'Odette': build_odette, 'Marta': build_marta,
                  'Vesper': build_vesper, 'Belle': build_belle,
                  'Kitty': kitty, 'Pixie': pixie, 'Ruby': ruby, 'Cleo': cleo, 'Nyx': nyx,
                  'Penny': penny, 'Runa': runa, 'Clementine': clementine, 'Bijou': bijou, 'Dasha': dasha,
                  'Grinch': grinch}
BUILDERS = {**ORIGINAL_BUILDERS, 'Otto': build_otto, 'Finn': build_finn, 'Lumi': build_lumi,
            'Alba': build_alba, 'Noel': build_noel, 'Yelena': build_yelena, **STAFF_BUILDERS, **GUEST_BUILDERS}


def fitting(socket):
    if socket not in ('Head', 'Body'):
        return Matrix.Identity(4)
    # Set the millinery band into the curved enamel dome, clear of the eyes.
    if socket == 'Head':
        origin, scale = (0, 0, .933), (.457, .550, .54)
    else:
        origin, scale = (0, 0, .180), (.632, .790, .652)
    return Matrix.Translation(Vector(origin) - Vector(ANCHORS[socket])) @ Matrix.Diagonal((*scale, 1))


def gltf(v):
    return (v[0], v[2], -v[1])


def png(pixels):
    """One constant texel per material, sampled at its center without mipmaps."""
    def chunk(tag, data):
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data))
    rgb = bytes(c for pixel in pixels for c in pixel)
    return (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', len(pixels), 1, 8, 2, 0, 0, 0))
            + chunk(b'IDAT', zlib.compress(b'\x00' + rgb)) + chunk(b'IEND', b''))


def srgb(c):
    v = 12.92 * c if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055
    return round(255 * max(0, min(1, v)))


def export(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    BUILDERS[name]()
    if name in ORIGINAL_BUILDERS:
        build_footwear(name.lower())
    deps = bpy.context.evaluated_depsgraph_get()
    meshes = sorted((o for o in bpy.context.scene.objects if o.type == 'MESH'), key=lambda o: o.name)
    required = set(ANCHORS) if name == 'Grinch' or name in BAR_BUILDERS else set(ANCHORS) - ARM_REST.keys()
    assert {o['socket'] for o in meshes} == required, name
    palette = sorted({s.material for o in meshes for s in o.material_slots}, key=lambda m: m.name)
    paint_index = {m.name: i for i, m in enumerate(palette)}
    swatches, metal_rough, lights = [], [], []
    opacities = [1.0]
    surface_slots = []
    for material in palette:
        shader = material.node_tree.nodes.get('Principled BSDF').inputs
        opacity = round(shader['Alpha'].default_value, 4)
        if opacity not in opacities:
            opacities.append(opacity)
        surface_slots.append(opacities.index(opacity))
        swatches.append(tuple(srgb(c) for c in shader['Base Color'].default_value[:3]))
        metal_rough.append((255, round(255 * shader['Roughness'].default_value),
                           round(255 * shader['Metallic'].default_value)))
        strength = shader['Emission Strength'].default_value
        lights.append(tuple(srgb(c * strength) for c in shader['Emission Color'].default_value[:3]))

    blob = bytearray()
    views, accessors, parts, nodes = [], [], [], []
    def store(data, target=None):
        blob.extend(bytes(-len(blob) % 4))
        view = {'buffer': 0, 'byteOffset': len(blob), 'byteLength': len(data)}
        if target:
            view['target'] = target
        views.append(view)
        blob.extend(data)
        return len(views) - 1

    def accessor(rows, fmt, kind, component, target, limits=False):
        pack = struct.Struct('<' + fmt).pack
        idx = store(b''.join(pack(*r) for r in rows), target)
        entry = dict(bufferView=idx, componentType=component, count=len(rows), type=kind)
        if limits:
            entry.update(min=list(map(min, zip(*rows))), max=list(map(max, zip(*rows))))
        accessors.append(entry)
        return len(accessors) - 1

    # A named detail shares its socket's fitting but has its own attachment point.
    # Keep each socket's static mesh first for previews and existing consumers.
    groups = {}
    for socket in ANCHORS:
        groups[socket, ''] = []
        for obj in (o for o in meshes if o['socket'] == socket):
            group = obj.get('motionGroup', obj.get('motion', ''))
            groups.setdefault((socket, group), []).append(obj)

    for (socket, group), objects in groups.items():
        if not objects:
            continue
        node_name = f'{socket}.{group}' if group else socket
        fit = fitting(socket)
        pivot = Vector((0., 0., 0.))
        extras = {'cosmeticParent': 'Cosmetic Parent - ' + PARENTS[socket]}
        if group:
            first = objects[0]
            assert all(o['motion'] == first['motion'] and tuple(o['motionPivot']) == tuple(first['motionPivot'])
                       for o in objects), f'Inconsistent motion for {node_name}'
            pivot = fit @ Vector(first['motionPivot'])
            extras.update(motion=first['motion'], pivot=gltf(pivot))
            if 'motionAxis' in first:
                axis = fit.to_3x3() @ Vector(first['motionAxis'])
                extras['axis'] = gltf(axis.normalized())
            if 'candleIndex' in first:
                extras['candleIndex'] = first['candleIndex']
        positions, normals, uvs, indices, seen = [], [], [], {}, {}
        for obj in objects:
            evaluated = obj.evaluated_get(deps)
            mesh = evaluated.to_mesh()
            mesh.calc_loop_triangles()
            xf = fit @ evaluated.matrix_world
            xn = xf.to_3x3().inverted().transposed()
            coords = [gltf((xf @ v.co) - pivot) for v in mesh.vertices]
            local_materials = [paint_index[slot.material.name] for slot in evaluated.material_slots]
            if (name in STAFF_BUILDERS or name in GUEST_BUILDERS or obj.get('illuminated')) and any(any(lights[k]) for k in local_materials):
                extras['illuminated'] = True
            for tri in mesh.loop_triangles:
                if tri.area <= 1e-12:
                    continue
                paint = local_materials[tri.material_index]
                faces = indices.setdefault(surface_slots[paint], [])
                for loop_id in tri.loops:
                    p = coords[mesh.loops[loop_id].vertex_index]
                    n = gltf((xn @ mesh.corner_normals[loop_id].vector).normalized())
                    key = (p, n, paint)
                    if key not in seen:
                        seen[key] = len(positions)
                        positions.append(p)
                        normals.append(n)
                        uvs.append(((paint + .5) / len(palette), .5))
                    faces.append((seen[key],))
            evaluated.to_mesh_clear()
        assert 0 < len(positions) <= 65536
        attrs = {'POSITION': accessor(positions, 'fff', 'VEC3', 5126, 34962, True),
                 'NORMAL': accessor(normals, 'fff', 'VEC3', 5126, 34962),
                 'TEXCOORD_0': accessor(uvs, 'ff', 'VEC2', 5126, 34962)}
        primitives = [dict(attributes=attrs, indices=accessor(faces, 'H', 'SCALAR', 5123, 34963),
                           material=slot) for slot, faces in sorted(indices.items())]
        parts.append(dict(name=f'{name} • {node_name}', primitives=primitives))
        ax, ay, az = ANCHORS[socket]
        node = dict(name=node_name, mesh=len(parts) - 1,
                    translation=gltf((ax + pivot.x, ay + pivot.y, az - FLOOR + pivot.z)), extras=extras)
        if socket in ARM_REST:
            angle = ARM_REST[socket]
            root = Vector(gltf((ax, ay, az - FLOOR)))
            node['translation'] = tuple(root + Matrix.Rotation(angle, 3, 'Z') @ Vector(gltf(pivot)))
            node['rotation'] = (0, 0, sin(angle/2), cos(angle/2))
        nodes.append(node)

    pbr = dict(baseColorTexture={'index': 0}, metallicRoughnessTexture={'index': 1},
               metallicFactor=1, roughnessFactor=1)
    mat = dict(name=name + ' • costume finishes', pbrMetallicRoughness=pbr, doubleSided=True)
    beat_channels = [m.get('beatChannel', -1) for m in palette]
    if any(c >= 0 for c in beat_channels):
        mat['extras'] = {'beatChannels': beat_channels}
    channels = [('Base color', swatches), ('Metallic roughness', metal_rough)]
    if any(any(p) for p in lights):
        mat.update(emissiveFactor=[1, 1, 1], emissiveTexture={'index': len(channels)})
        channels.append(('Candle glow', lights))
    materials = [mat]
    for opacity in opacities[1:]:
        materials.append(dict(mat, name=name+' • sheer finish', alphaMode='BLEND',
                              pbrMetallicRoughness=dict(pbr, baseColorFactor=[1,1,1,opacity])))
    images = [dict(name=label, bufferView=store(png(px)), mimeType='image/png') for label, px in channels]
    doc = dict(asset={'version': '2.0', 'generator': 'Starlight Cabaret / Christmas Wardrobe'},
               scene=0, scenes=[dict(name=name, nodes=list(range(len(nodes))))], meshes=parts, nodes=nodes,
               accessors=accessors, buffers=[{'byteLength': len(blob)}], bufferViews=views,
               materials=materials, images=images, textures=[dict(source=i, sampler=0) for i in range(len(images))],
               samplers=[dict(magFilter=9728, minFilter=9728, wrapS=33071, wrapT=33071)])
    metadata = json.dumps(doc, separators=(',', ':')).encode()
    metadata += b' ' * (-len(metadata) % 4)
    blob.extend(bytes(-len(blob) % 4))
    target = OUTPUT / (name + '.glb')
    target.write_bytes(b'glTF' + struct.pack('<III4s', 2, 28 + len(metadata) + len(blob), len(metadata), b'JSON')
                       + metadata + struct.pack('<I4s', len(blob), b'BIN\0') + blob)
    print(f'{target.name}: {sum(a["count"] for a in accessors if a["type"] == "SCALAR") // 3:,} triangles, '
          f'{len(palette)} finishes, {len(parts)} independently animated pieces')


if __name__ == '__main__':
    OUTPUT.mkdir(parents=True, exist_ok=True)
    selected = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    unknown = set(selected).difference(BUILDERS)
    if unknown:
        raise ValueError(f'Unknown wardrobe models: {", ".join(sorted(unknown))}')
    for costume in selected or BUILDERS:
        export(costume)
