"""Rebuild the winter stall detail pass from the 2.30.2 GLBs (8deabac4).

Includes shelf stock and the swinging cookie garland. Coordinates below are glTF metres, with
positive Z pointing out of the shop. Requires NumPy, Pillow and C++17. From the repo root:

    original=$(mktemp -d)
    for model in MarketStall MarketStallProps; do
        git show "8deabac4:Mod/Grounds/$model.glb" > "$original/$model.glb"
    done
    python3 Authoring/polish_stall.py --source "$original"

The two source hashes protect the vertex offsets used below. Running without
--source is only for an in-place first pass on the original assets.
"""
import argparse
import hashlib
import json
import struct
from math import cos, sin, tau
from pathlib import Path

import numpy as np

if __package__:
    from . import stall_goods
    from .surface_overlap import trim_gltf
else:
    import stall_goods
    from surface_overlap import trim_gltf

GROUNDS = Path(__file__).resolve().parents[1] / 'Mod/Grounds'
SOURCE = {
    'MarketStall': 'cb60088fd9638afadca10a50c2a1d5b3bea4bef41157a23214a9fde9adc3c6e0',
    'MarketStallProps': '94cfc69ad20cda1ea1321cbfc24e9dea2935703a56c2f1ab4f43bf6355e1e3c0',
}


def unit(v):
    return v / np.linalg.norm(v, axis=-1, keepdims=True)


def sack(pos, normal, uv, faces):
    # Replace the burlap icosahedron beside the buns with a flat-bottomed
    # sack. Each course reuses the original burlap or red ribbon UV islands.
    # Height, radius, depth of pleats. Leave clearance below the .985 m shelf.
    profile = [(.570, .109, 0), (.607, .139, .02), (.724, .135, .03),
               (.795, .114, .07), (.852, .049, .16), (.860, .046, 0),
               (.883, .046, 0), (.926, .083, .23), (.908, .041, .15)]
    slices = 12
    angle = np.arange(slices)*tau/slices
    layers = []
    for h, radius, pleat in profile:
        r = radius * (1 + pleat*np.cos(6*angle))
        y = h + pleat*.05*np.sin(3*angle + .7)
        layers.append(np.column_stack((.70 + r*np.cos(angle), y, -1.04 + .84*r*np.sin(angle))))
    triangles, tex = [], []
    burlap = uv[25528:25588].reshape(-1, 3, 2)
    ribbon = uv[25042:25102].reshape(-1, 3, 2)
    for i in range(slices):
        j = (i+1) % slices
        triangles.append([[.70, .57, -1.04], layers[0][i], layers[0][j]])
        tex.append(burlap[i])
        for k, (lo, hi) in enumerate(zip(layers, layers[1:])):
            triangles.extend([[lo[i], hi[i], lo[j]], [lo[j], hi[i], hi[j]]])
            cloth = ribbon if k == 5 else burlap
            tex.extend([cloth[(i+k)%len(cloth)], cloth[(i+k+1)%len(cloth)]])
        triangles.append([[.70, .89, -1.04], layers[-1][j], layers[-1][i]])
        tex.append(burlap[i])
    points = np.asarray(triangles, dtype='<f4')
    a, b, c = points.transpose(1, 0, 2)
    normals = unit(np.cross(b-a, c-a)).repeat(3, axis=0)
    old = (faces[:, 0] >= 25528) & (faces[:, 0] < 25588)
    assert np.array_equal(faces[old].ravel(), np.arange(25528, 25588))
    indices = np.r_[25528:25588, len(pos):len(pos)+len(normals)-60].reshape(-1, 3)
    faces[old] = indices[:20]
    def replace(array, extra):
        array[25528:25588] = extra[:60]
        return np.vstack((array, extra[60:]))
    return (replace(pos, points.reshape(-1, 3)), replace(normal, normals),
            replace(uv, np.vstack(tex)), np.vstack((faces, indices[20:].astype('<u2'))))


def cabin(pos, normal, uv, faces):
    # Close the 8 mm gaps between the rough-sawn boards. Keep the boards'
    # stagger and the shading at the seams in the existing bake.
    for start, count, axis in ((4884, 20, 2), (5364, 17, 0)):
        boards = pos[start:start + count * 24].reshape(count, 24, 3)
        across = boards[:, :, axis]
        across += np.sign(across - across.mean(1, keepdims=True)) * .004

    # Lift the roof snow over the crossed bargeboards. The first course
    # slopes down from a soft shoulder, catching moonlight above the lip.
    roof = pos[9302:11738]
    x, y, z = roof.T
    a = abs(x)
    end = abs(z + .44)
    rim = end > 1.16
    crest = 3.355 - .505 * a
    wave = .018 * np.sin(8*x + z) + .012 * np.sin(19*x - z)
    upper = y > 3.225 - .8/1.68 * np.minimum(a, 1.68)
    top = crest + .097 + wave
    lower = crest + .003 + wave - .045 * np.maximum(0, np.cos(13*x + 2*z))**3
    y[rim] = np.where(upper, top, lower)[rim]
    z[rim] += np.sign(z[rim] + .44) * (.099 + .45*wave[rim] - .087*upper[rim])
    shoulder = (end > 1.03) & ~rim
    y[shoulder] = (crest + .089 + .6*wave)[shoulder]
    x[rim | shoulder] *= 1.018

    # Curl the two gable lips back into the timber. Reuse the end caps'
    # snow UVs and winding. Taper the ends into the outside corners.
    cap = slice(11506, 11738)
    assert np.all(abs(normal[cap, 2]) > .99)
    fold = pos[cap].copy()
    high = upper[-len(fold):]
    fold[high, 1] = lower[-len(fold):][high]
    fold[high, 2] += np.sign(fold[high, 2] + .44)*.087
    fold[~high, 0] *= .976
    fold[~high, 1] = 3.28 - .505*abs(fold[~high, 0])
    fold[~high, 2] = -.44 + np.sign(fold[~high, 2] + .44)*1.155
    cap_faces = faces[(faces[:, 0] >= cap.start) & (faces[:, 0] < cap.stop)]
    fold_faces = cap_faces - cap.start
    a, b, c = fold[fold_faces].transpose(1, 0, 2)
    fold_normals = np.zeros_like(fold)
    np.add.at(fold_normals, fold_faces, np.cross(b-a, c-a)[:, None, :])

    # Break the straight rectangular drift on the awning into windblown
    # lobes. Carry its height above the sagging canvas through the warp.
    x, y, z = pos[11738:12206].T
    def canvas(v):
        return 2.28 - .27*v - .045*np.sin(np.pi*v)*(.6 + .4*np.cos(np.pi*x/3.16))
    v = (z - .51) / 1.25
    lift = y - canvas(v)
    v = .06 + (v - .06) * (.90 + .20*np.cos(4*x + .8) + .12*np.sin(10*x) + .05*np.cos(17*x))
    z[:] = .51 + 1.25*v
    y[:] = canvas(v) + np.where(lift > 0, 2.2*lift, lift)

    # Average the split UV seams across the crown and leading edge.
    snow = slice(9302, 12206)
    tri = faces[(faces[:, 0] >= snow.start) & (faces[:, 0] < snow.stop)]
    assert np.all((tri >= snow.start) & (tri < snow.stop))
    _, groups = np.unique(pos[snow].round(5), axis=0, return_inverse=True)
    sums = np.zeros((groups.max() + 1, 3))
    a, b, c = pos[tri].transpose(1, 0, 2)
    np.add.at(sums, groups[tri - snow.start], np.cross(b - a, c - a)[:, None, :])
    normal[snow] = unit(sums[groups])
    return sack(np.vstack((pos, fold)), np.vstack((normal, unit(fold_normals))),
                np.vstack((uv, uv[cap])), np.vstack((faces, fold_faces + len(pos))))


def wreaths(pos, normal, uv, faces):
    # The two old wreaths had solid triangulated backs across their holes.
    # Keep their exact triangle ranges so shelf and samovar offsets stay valid.
    first, last = 1394, 5812
    old = faces[800:2598]
    assert old.min() == first and old.max() == last - 1
    verts, norms, coords, tris = [], [], [], []
    # Fir, shaded needles, lit tips and cranberry silk. Swatches are in
    # eight-pixel cells of the shipped props atlas and share its finishes.
    fir, pine, tip, red = (210, 146), (223, 138), (223, 147), (226, 117)

    def facet(a, b, c, outward, swatch):
        n = unit(np.cross(b-a, c-a))
        if n @ outward < 0:
            b, c, n = c, b, -n
        i = first + len(verts)
        verts.extend((a, b, c))
        norms.extend((n, n, n))
        coords.extend((np.array(swatch) + [[.1, .1], [.9, .1], [.5, .9]]) / 256)
        tris.append((i, i+1, i+2))

    for front, centre in ((1, [0, .416, 1.551]), (-1, [0, 1.667, -1.459])):
        out = np.array([0, 0, front])
        # 29 overlapping sprays around a hexagonal core. The rear wreath
        # sits over the window muntins with the illuminated panes visible.
        def section(i):
            a = tau * i / 29
            r = np.array([cos(a), sin(a), 0])
            t = np.array([-sin(a), cos(a), 0])
            return centre + .153*r, r, t

        base = first + len(verts)
        for i in range(29):
            p, r, t = section(i)
            for j in range(6):
                b = tau * j / 6
                verts.append(p + .044*cos(b)*r + .054*sin(b)*out)
                norms.append(unit(.054*cos(b)*r + .044*sin(b)*out))
                coords.append((np.array(fir) + [.2 + .5*(i%2), .2 + .5*(j%2)]) / 256)
                k = base + i*6
                h = base + ((i+1)%29)*6
                q = (j+1)%6
                right = [(k+j, h+j, h+q), (k+j, h+q, k+q)]
                tris.extend(right if front > 0 else [face[::-1] for face in right])
        for i in range(29):
            p, r, t = section(i)
            for side in (-1, 1):
                branch = t*.052 + r*side*(.031 + .009*sin(i*4))
                across = unit(np.cross(branch, out))*.023
                mid = p + r*side*.025 + out*.032
                ring = [mid-branch, mid+across, mid+branch, mid-across]
                for j, a in enumerate(ring):
                    b = ring[(j+1)%4]
                    facet(a, b, mid + out*.029, out, tip if (i+j+side)%5 == 0 else pine)
                    facet(a, b, mid - out*.025, -out, fir)
            # A folded tip embedded in each spray, with occasional berries.
            knot = p + .043*out
            edge = [knot - .016*r - .014*t, knot + .016*r - .014*t, knot + .039*t]
            for j, a in enumerate(edge):
                facet(a, edge[(j+1)%3], knot + .024*out, out, red if i%3 == 0 else pine)

    assert len(tris) == len(old)
    tail = faces[2598:]
    assert tail.min() >= last and faces[:800].max() < first
    faces[800:2598] = tris
    tail[:] = tail.astype(int) + len(verts) - (last - first)

    def insert(array, values):
        return np.concatenate((array[:first], values, array[last:])).astype(array.dtype)
    return insert(pos, verts), insert(normal, norms), insert(uv, coords), faces


def build(name, source):
    raw = (source / (name + '.glb')).read_bytes()
    if hashlib.sha256(raw).hexdigest() != SOURCE[name]:
        raise ValueError(f'Expected original {name}.glb from 8deabac4')
    length, = struct.unpack_from('<I', raw, 12)
    doc = json.loads(raw[20:20+length])
    chunks = []
    for view in doc['bufferViews']:
        start = 28 + length + view.get('byteOffset', 0)
        chunks.append(raw[start:start+view['byteLength']])
    body = name == 'MarketStall'
    meta = GROUNDS / (name + '.json')
    info = json.loads(meta.read_text())
    if not body:
        from stall_atlas import paint
        stock = paint(doc, chunks)
        info.update(texture_size=[4096, 2048], finish_map_size=[1024, 512],
                    atlas='Authoring/stall_atlas.py')
    for mesh in doc['meshes']:
        part = mesh['name']
        if body and part != 'MarketStall':
            continue
        prim, = mesh['primitives']
        ids = [prim['attributes'][k] for k in ('POSITION', 'NORMAL', 'TEXCOORD_0')] + [prim['indices']]
        access = [doc['accessors'][i] for i in ids]
        arrays = [np.frombuffer(chunks[a['bufferView']], dtype).reshape(-1, width).copy()
                  for a, dtype, width in zip(access, ('<f4', '<f4', '<f4', '<u2'), (3, 3, 2, 3))]
        if body:
            geometry = cabin(*arrays)
        elif part == 'StallProps':
            xyz, normals, uv, triangles = wreaths(*arrays)
            uv[:, 0] *= .5
            geometry = stall_goods.restock(xyz, normals, uv, triangles, stock[part])
        elif part in stock:
            geometry = stock[part]
        else:
            # The original sculpted props occupy the left half of the atlas.
            arrays[2][:, 0] *= .5
            chunks[access[2]['bufferView']] = arrays[2].tobytes()
            continue
        pos, norm, uv, faces = trim_gltf(geometry, part)
        if not body:
            info['triangles'][part] = len(faces)
        assert len(pos) == len(norm) == len(uv) and faces.max() < len(pos)
        assert np.allclose(np.linalg.norm(norm, axis=1), 1, atol=.001)
        assert np.isfinite(pos).all() and uv.min() >= 0 and uv.max() <= 1
        a, b, c = pos[faces].transpose(1, 0, 2)
        assert (np.sum(np.cross(b-a, c-a) * norm[faces].mean(1), axis=1) > 0).all()
        for a, arr in zip(access, (pos, norm, uv, faces)):
            if 'min' in a:
                a.update(min=arr.min(0).tolist(), max=arr.max(0).tolist())
            a['count'] = arr.size if a['type'] == 'SCALAR' else len(arr)
            chunks[a['bufferView']] = arr.tobytes()
    binary = bytearray()
    for view, blob in zip(doc['bufferViews'], chunks):
        view.update(byteOffset=len(binary), byteLength=len(blob))
        binary.extend(blob)
        binary.extend(bytes(-len(binary) % 4))
    doc['buffers'][0]['byteLength'] = len(binary)
    header = json.dumps(doc, separators=(',', ':')).encode()
    header += b' ' * (-len(header) % 4)
    raw = struct.pack('<4s4I', b'glTF', 2, 28+len(header)+len(binary), len(header), 0x4e4f534a)
    raw += header + struct.pack('<2I', len(binary), 0x004e4942) + binary
    info.update(runtime_sha256=hashlib.sha256(raw).hexdigest(), bytes=len(raw),
                polish='Authoring/polish_stall.py')
    if body:
        info['body_triangles'] = len(faces)
        info['size'] = np.ptp(pos.astype(float), axis=0).round(3).tolist()
        info['height'] = info['size'][1]
    else:
        info['stock'] = 'Authoring/stall_goods.py'
    info['runtime_triangles'] = sum(doc['accessors'][p['indices']]['count']//3
                                    for m in doc['meshes'] for p in m['primitives'])
    return raw, json.dumps(info, indent=2) + '\n'


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, default=GROUNDS)
    args = parser.parse_args()
    models = {name: build(name, args.source) for name in SOURCE}
    for name, (glb, meta) in models.items():
        (GROUNDS / (name + '.glb')).write_bytes(glb)
        (GROUNDS / (name + '.json')).write_text(meta)
