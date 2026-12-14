"""Replace just the named stock in the refitted stall. Input is the c11916b Grounds folder."""
import hashlib
import io
import json
from pathlib import Path
import struct
import sys

import numpy as np
from PIL import Image


TILES = {'samovar': (0, 768), 'canes': (768, 704), 'mug': (1472, 512)}
SOURCE = 'b4db7b5fa93597b44006a7b44f6e7ec0b22c06fcb56479e9d28740c6a7b3f867'
DTYPE = {5123: '<u2', 5126: '<f4'}


def rotation(angle, axis=1):
    a = np.radians(angle)
    c, s = np.cos(a), np.sin(a)
    r = np.eye(3)
    i, j = (axis + 1) % 3, (axis + 2) % 3
    r[i, i] = r[j, j] = c
    r[i, j], r[j, i] = -s, s
    return r


def combine(pieces):
    verts, faces = [], []
    offset = 0
    for v, f in pieces:
        verts.append(v)
        faces.append(f.astype(int) + offset)
        offset += len(v)
    return np.vstack(verts), np.vstack(faces)


def part(v, f):
    used, index = np.unique(f, return_inverse=True)
    return v[used].copy(), index.reshape(-1, 3)


def hook(x):
    # Brass J-hook under the lintel, passing through the handle of a tilted mug.
    path = np.array([[-.020, .118], [-.020, -.026], [-.015, -.035],
                     [-.005, -.039], [.007, -.039], [.016, -.033], [.019, -.020]])
    vertices, faces = [], []
    for i, (z, y) in enumerate(path):
        dz, dy = path[min(i+1, len(path)-1)] - path[max(0, i-1)]
        mag = np.hypot(dz, dy)
        for j in range(8):
            a = j * np.pi / 4
            n = np.array([np.cos(a), np.sin(a)*dz/mag, -np.sin(a)*dy/mag])
            vertices.append([*([x, y, z]+.004*n), *n, .875, .985])
            if i:
                k, l = i*8+j, i*8+(j+1)%8
                faces.extend([[k-8, l, k], [k-8, l-8, l]])
    return np.array(vertices), np.array(faces)


def rod(start, end, radius, sides=6, uv=(.875, .985), cap=False):
    """Small pieces use the solid colour swatches below the mug UVs."""
    axis = np.subtract(end, start)
    axis /= np.linalg.norm(axis)
    u = np.cross(axis, [0, 0, 1])
    u /= np.linalg.norm(u)
    w = np.cross(axis, u)
    vertices, faces = [], []
    for i in range(sides):
        a = i * 2 * np.pi / sides
        n = np.cos(a) * u + np.sin(a) * w
        for point in [start, end]:
            vertices.append([*(point+radius*n), *n, *uv])
        j, k = i*2, (i+1)%sides*2
        faces += [[j, k, k+1], [j, k+1, j+1]]
    if cap:
        for i in range(sides):
            vertices.append([*vertices[2*i+1][:3], *axis, *uv])
        j = sides*2
        faces.extend([j, j+i, j+i+1] for i in range(1, sides-1))
    return np.array(vertices), np.array(faces)


def string_cookies(v, f):
    # Join the existing swinging biscuits to the underside of the awning beam.
    parts = [(v, f)]
    prev = [-1.28, .014, .044]
    for i in range(11):
        x = -1.20 + .24*i
        top = [x, -.10*np.sin(i*np.pi/10), 0.]
        head = v[f[110*i:110*(i+1)].ravel(), :3]
        parts.append(rod(prev, top, .0036))
        parts.append(rod(top, [x, head[:, 1].max()-.014, 0.], .0027))
        prev = top
    parts.append(rod(prev, [1.28, .014, .044], .0036))
    return combine(parts)


def model(bake, key, at, height, yaw=0, tilt=0):
    with np.load(bake / (key + '.npz')) as src:
        v, f = src['vertices'], src['faces']
    # Use the vessel axis, not the envelope including handle or tap.
    x, z = {'mug': (-.23, 0), 'samovar': (0, -.20), 'canes': (-.03, .055)}[key]
    p = v[:, :3]
    p -= [x, p[:, 1].min(), z]
    p *= height / np.ptp(p[:, 1])
    rot = rotation(yaw) @ rotation(tilt, 2)
    p[:] = p @ rot.T + at
    v[:, 3:6] = v[:, 3:6] @ rot.T
    top, h = TILES[key]
    v[:, 6:] = (v[:, 6:] * [512, h] + [1536, top]) / 2048
    return v, f


def repack(bake, source, finish):
    # Reserve a strip on the right. Keep the existing single-material renderer and map sizes.
    size = 512 if finish else 2048
    factor = 2048 // size
    old = Image.open(io.BytesIO(source)).convert('RGBA' if finish else 'RGB')
    assert old.size == (size, size)
    atlas = Image.new(old.mode, old.size)
    atlas.paste(old.resize((size*3//4, size), Image.Resampling.LANCZOS))
    for key, (y, h) in TILES.items():
        suffix = 'finish' if finish else 'paint'
        tile = Image.open(bake / f'{key}-{suffix}.png').convert('RGB')
        tile = tile.resize((512//factor, h//factor), Image.Resampling.LANCZOS)
        if finish:
            # glTF G/B and Built-in Standard R/A. Keep the dark sky out of red enamel.
            metal, rough, _ = tile.split()
            metal = metal.point(lambda x: min(x, 105 if key == 'samovar' else 30))
            rough = rough.point(lambda x: max(x, 115))
            tile = Image.merge('RGBA', (metal, rough, metal, rough.point(lambda x: 255-x)))
        atlas.paste(tile, (1536//factor, y//factor))
    atlas.paste((145, 115, 145, 140) if finish else (191, 127, 52),
                tuple(n//factor for n in (1776, 2000, 1808, 2032)))
    atlas.paste((23, 157, 23, 98) if finish else (121, 32, 31),
                tuple(n//factor for n in (1680, 2000, 1712, 2032)))
    result = io.BytesIO()
    atlas.save(result, 'PNG' if finish else 'JPEG', quality=92, optimize=True, subsampling=0)
    return result.getvalue()


def poppers(v, f):
    # The old six 32 cm long poppers lay sideways on 12.4 cm centres.
    holders = []
    for i in range(6):
        indices = np.unique(f[199*i:199*(i+1)])
        p = v[indices, :3].copy()
        p -= p.mean(0)
        axis = np.linalg.svd(p, full_matrices=False)[2][0]
        axis *= np.sign(axis[0])
        z = np.cross(axis, [0, 1, 0])
        z /= np.linalg.norm(z)
        r = rotation(i*47) @ np.array([np.cross(axis, z), axis, z])
        p = p @ r.T
        p *= .163 / np.ptp(p[:, 1])
        p -= (p.max(0) + p.min(0)) / 2
        p[:, 1] -= p[:, 1].min()
        assert np.ptp(p[:, 0]) < .12
        x = -1.18+i*.124
        v[indices, :3] = p + [x, 1.015, -1.09]
        # Recess loose paper under each cone into a lacquered holder with a gilt rim.
        holders.append(rod([x, 1.015, -1.09], [x, 1.049, -1.09], .055,
                           sides=12, uv=(.828125, .985)))
        holders.append(rod([x, 1.048, -1.09], [x, 1.054, -1.09], .057, sides=12, cap=True))
        v[indices, 3:6] = v[indices, 3:6] @ r.T
    return combine([(v, f), *holders])


def assemble(original, bake, out):
    stem = 'MarketStallProps'
    raw = (original / (stem + '.glb')).read_bytes()
    # The following triangle ranges are specific to the original Blender join order.
    assert hashlib.sha256(raw).hexdigest() == SOURCE
    meta = json.loads((original / (stem + '.json')).read_text())
    length, = struct.unpack_from('<I', raw, 12)
    doc = json.loads(raw[20:20+length])
    data = raw[28+length:]
    views = [data[b.get('byteOffset', 0):b.get('byteOffset', 0)+b['byteLength']]
             for b in doc['bufferViews']]

    def read(index):
        a = doc['accessors'][index]
        assert not a.get('byteOffset') and 'byteStride' not in doc['bufferViews'][a['bufferView']]
        return np.frombuffer(views[a['bufferView']], DTYPE[a['componentType']]).reshape(a['count'], -1)

    def write(index, array):
        a = doc['accessors'][index]
        a['count'] = len(array)
        if 'min' in a:
            a.update(min=array.min(0).tolist(), max=array.max(0).tolist())
        views[a['bufferView']] = array.astype(DTYPE[a['componentType']]).tobytes()

    def mug(at, yaw=0, tilt=0):
        return model(bake, 'mug', at, .095, yaw, tilt)

    for mesh in doc['meshes']:
        name = mesh['name']
        prim, = mesh['primitives']
        pos, normal, uv = [prim['attributes'][k] for k in ('POSITION', 'NORMAL', 'TEXCOORD_0')]
        tri = prim['indices']
        v = np.hstack([read(pos), read(normal), read(uv)])
        v[:, 6] *= .75
        f = read(tri).reshape(-1, 3)
        if name == 'StallProps':
            # Retain the cash box, wreaths, tins, radio, marshmallows, buns and logs.
            pieces = [part(v, np.vstack([f[1100:1900], f[2379:6377], f[8077:8497], f[8976:]]))]
            pieces += [model(bake, 'samovar', [-.978, .75, .782], .5, 9),
                       model(bake, 'canes', [-.096, .75, .703], .266, -8),
                       model(bake, 'canes', [1.175, 1.815, -1.09], .210, -14)]
            for x, y, yaw in [(.35, 0, 14), (.49, 0, -18), (.63, 0, 5), (.42, 1, 8), (.56, 1, 22)]:
                pieces.append(mug([x, 1.815 + .095*y, -1.09], yaw))
            v, f = combine(pieces)
        elif name == 'hang_cord':
            v, f = string_cookies(v, f)
        elif name == 'hang_mugs':
            pieces = []
            for x in [-.95, -.75, .75, .95]:
                # Rotate about the handle and let the body hang below the hook.
                pivot = rotation(58, 2) @ [.066, .061, 0]
                pieces += [hook(x), mug(np.array([x, -.039, 0])-pivot, tilt=58)]
            v, f = combine(pieces)
        elif name == 'phys_mug':
            v, f = mug([0, -.0475, 0])
            assert np.allclose([v[:, 1].min(), v[:, 1].max()], [-.0475, .0475])
        elif name == 'shelf_kind_0':
            v, f = poppers(v, f)
        assert np.isfinite(v).all() and len(v) < 65536 and 0 <= f.min() <= f.max() < len(v)
        assert v[:, 6:].min() >= 0 and v[:, 6:].max() <= 1
        assert np.allclose(np.linalg.norm(v[:, 3:6], axis=1), 1, atol=.003)
        if name in ('StallProps', 'hang_mugs', 'phys_mug', 'shelf_kind_0', 'hang_cord'):
            a, b, c = v[f, :3].transpose(1, 0, 2)
            normals = np.cross(b-a, c-a)
            assert np.all(np.linalg.norm(normals, axis=1) > 1e-11), name
            assert np.all((normals * v[f, 3:6].mean(1)).sum(1) >= 0), name
        write(pos, v[:, :3].astype('<f4'))
        write(normal, v[:, 3:6])
        write(uv, v[:, 6:])
        write(tri, f.reshape(-1, 1))
        meta['triangles'][name] = len(f)

    for image in doc['images']:
        i = image['bufferView']
        views[i] = repack(bake, views[i], image['mimeType'] == 'image/png')
    buffer = bytearray()
    for desc, chunk in zip(doc['bufferViews'], views):
        desc.update(byteOffset=len(buffer), byteLength=len(chunk))
        buffer += chunk
        buffer += bytes(-len(buffer) % 4)
    doc['buffers'][0]['byteLength'] = len(buffer)
    header = json.dumps(doc, separators=(',', ':')).encode()
    header += b' ' * (-len(header) % 4)
    result = struct.pack('<4s4I', b'glTF', 2, 28+len(header)+len(buffer), len(header), 0x4e4f534a)
    result += header + struct.pack('<2I', len(buffer), 0x004e4942) + buffer
    meta.update(source='Meshy models from Authoring/stall225 plus Meshy 7.5 samovar, candy jar and mugs from Authoring/lavka/props',
                runtime_sha256=hashlib.sha256(result).hexdigest(), bytes=len(result),
                runtime_triangles=sum(meta['triangles'].values()), refresh='Authoring/lavka/props/README.md')
    out.mkdir(parents=True, exist_ok=True)
    (out / (stem + '.glb')).write_bytes(result)
    (out / (stem + '.json')).write_text(json.dumps(meta, indent=2) + '\n')
    print(meta['runtime_triangles'], 'triangles,', len(result), 'bytes')


if __name__ == '__main__':
    assemble(*map(Path, sys.argv[1:]))
