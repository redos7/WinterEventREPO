"""Finish the kit217 carriage lantern after kit217/build.py and before stall_finishes.py.

Pass the freshly exported MarketStall.glb and an output path. Only NumPy is required.
The face selection is for the shipped, decimated kit mesh. Refuse other topology so
a revised kit cannot accidentally lose faces from the woodwork or tracery.
"""
import argparse
import hashlib
import json
import struct
from pathlib import Path

import numpy as np


def finish(source, output):
    data = source.read_bytes()
    n = struct.unpack_from('<I', data, 12)[0]
    doc = json.loads(data[20:20+n])
    if any(m['name'] == 'stall_glass' for m in doc['meshes']):
        if output != source:
            output.write_bytes(data)
        return
    buf = bytearray(data[28+n:][:doc['buffers'][0]['byteLength']])
    def values(i):
        a = doc['accessors'][i]
        v = doc['bufferViews'][a['bufferView']]
        dtype = {5123: '<u2', 5125: '<u4', 5126: '<f4'}[a['componentType']]
        k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]
        w = np.dtype(dtype).itemsize
        return np.ndarray((a['count'], k), dtype=dtype, buffer=buf,
                          offset=v.get('byteOffset', 0)+a.get('byteOffset', 0),
                          strides=(v.get('byteStride', k*w), w)).copy()

    body = doc['meshes'][0]['primitives'][0]
    if 'metallicRoughnessTexture' in doc['materials'][body['material']]['pbrMetallicRoughness']:
        raise ValueError('Apply the lantern to the original kit export, before the finish map.')
    triangles = values(body['indices']).reshape(-1, 3)
    if hashlib.sha256(triangles.tobytes()).hexdigest() != '933f19e2236d2d23b9100f6babd9f5807515fff1d0ea46b1986531a6c5fb50f7':
        raise ValueError('Changed stall topology. Re-select the panes and the static candle flame.')
    # Selected on the six-sided cage in the exported mesh. Preserve the candle,
    # wick, pierced brass surrounds, cap and suspension links.
    panes = [18402, 18433, 18510, 18524, 18986, 19015, 19136, 19145, 19146,
             19343, 19344, 19345, 19346, 19348, 19350, 19351, 19384]
    painted_flame = [18301, 18494, 18495, 18533, 18749, 18962, 19016, 19139, 19209, 19258]
    keep = np.delete(triangles, panes + painted_flame, axis=0).ravel()
    a = doc['accessors'][body['indices']]
    view = doc['bufferViews'][a['bufferView']]
    start = view.get('byteOffset', 0)+a.get('byteOffset', 0)
    buf[start:start+keep.nbytes] = keep.tobytes()
    a.update(count=len(keep), min=[int(keep.min())], max=[int(keep.max())])

    def add(values, kind):
        index = kind == 'SCALAR'
        rows = np.asarray(values, dtype='<u2' if index else '<f4').reshape(-1, {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[kind])
        buf.extend(bytes((-len(buf)) % 4))
        vi = len(doc['bufferViews'])
        doc['bufferViews'].append(dict(buffer=0, byteOffset=len(buf), byteLength=rows.nbytes, target=34963 if index else 34962))
        buf.extend(rows.tobytes())
        doc['accessors'].append(dict(bufferView=vi, componentType=5123 if index else 5126,
                                     count=len(rows), type=kind, min=rows.min(0).tolist(), max=rows.max(0).tolist()))
        return len(doc['accessors'])-1

    def mesh(name, faces, mat):
        points, normals, uvs = [], [], []
        for triangle in faces:
            co = np.array([p for p, uv in triangle])
            norm = np.cross(co[1]-co[0], co[2]-co[0])
            norm /= np.linalg.norm(norm)
            points.extend(co)
            normals.extend([norm]*3)
            uvs.extend(uv for p, uv in triangle)
        return dict(name=name, primitives=[dict(material=mat, attributes={
            'POSITION': add(points, 'VEC3'), 'NORMAL': add(normals, 'VEC3'), 'TEXCOORD_0': add(uvs, 'VEC2')},
            indices=add(np.arange(len(points)), 'SCALAR'))])

    def rings(profile, sides):
        # Profile entries are (height, radius, lateral offset), in GLB-local Y-up.
        loops, faces = [], []
        for h, radius, x in profile:
            loops.append([([x+radius*np.cos(k*2*np.pi/sides), h, radius*np.sin(k*2*np.pi/sides)],
                           [k/sides, 1-h/profile[-1][0]]) for k in range(sides)])
        for j, (lo, hi) in enumerate(zip(loops, loops[1:])):
            for k in range(sides):
                nx = (k+1) % sides
                if profile[j][1] > 0:
                    faces.append([lo[k], hi[k], lo[nx]])
                if profile[j+1][1] > 0:
                    faces.append([hi[k], hi[nx], lo[nx]])
        return faces

    def material(name, colour, rough, **extra):
        doc['materials'].append(dict(name=name, pbrMetallicRoughness=dict(
            baseColorFactor=colour, metallicFactor=0, roughnessFactor=rough), **extra))
        return len(doc['materials'])-1

    nodes = {m['name']: m for m in doc['nodes']}
    flame = nodes['stall_flame']
    flame['translation'] = [1.297, 1.460, 1.282]
    flame['extras']['pivot'] = [1.297, 1.460, -1.282]
    # Give the thin wick a true tapered flame with a leaning tip and a broad bright belly.
    fire = [(0, 0, 0), (.008, .008, 0), (.025, .016, -.0025), (.043, .014, -.001),
            (.059, .008, .0025), (.073, .0035, .0055), (.081, 0, .007)]
    mat = material('Candle flame', [1, .62, .21, 1], 1, emissiveFactor=[1, .57, .18])
    doc['meshes'][flame['mesh']] = mesh('stall_flame', rings(fire, 8), mat)
    lamp = nodes['lantern_light']
    lamp['translation'] = [1.297, 1.505, 1.282]
    lamp['extras']['at'] = [1.297, 1.505, -1.282]
    # Seat all six clear panes just inside the original filigree with an open top and bottom.
    mat = material('Lantern glass', [.77, .86, .88, .12], .24, alphaMode='BLEND')
    glass_mesh = len(doc['meshes'])
    doc['meshes'].append(mesh('stall_glass', rings([(0, .080, 0), (.212, .084, 0)], 6), mat))
    glass = dict(name='stall_glass', mesh=glass_mesh, translation=[1.30, 1.349, 1.28],
                 extras={'pivot': [1.30, 1.349, -1.28]})
    doc['scenes'][doc.get('scene', 0)]['nodes'].append(len(doc['nodes']))
    doc['nodes'].append(glass)
    doc['buffers'][0]['byteLength'] = len(buf)
    js = json.dumps(doc, separators=(',', ':')).encode()
    js += b' '*((-len(js)) % 4)
    buf.extend(bytes((-len(buf)) % 4))
    output.write_bytes(struct.pack('<4s4I', b'glTF', 2, 28+len(js)+len(buf), len(js), 0x4E4F534A)
                       + js + struct.pack('<II', len(buf), 0x004E4942) + buf)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    finish(args.source, args.output)
