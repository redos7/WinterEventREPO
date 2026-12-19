"""Check the shipped shop and winter route meshes for coplanar overlap.

Use projected double area / longest axis span to ignore shared-edge noise from
32-bit packing. Treat moving parts separately, except for the fixed shop stock
which shares a coordinate system with the stall. Run after both lighting bakes.
"""
import gzip
import json
from pathlib import Path
import struct

import numpy as np

from meshio_cabaret import read_glb, accessor
from surface_overlap import orient, resolve

ROOT = Path(__file__).resolve().parents[1] / 'Mod'
LIMIT = .00005  # metres


def width(tri, tool):
    normal = np.cross(tri[1]-tri[0], tri[2]-tri[0])
    axis = np.argmax(abs(normal))
    a, b = (axis+1) % 3, (axis+2) % 3
    if normal[axis] < 0:
        a, b = b, a
    cutters = [(q[a], q[b]) for q in tool]
    poly = [(q[a], q[b]) for q in tri]
    for u, v in zip(cutters, cutters[1:]+cutters[:1]):
        spans = [orient(u, v, q) for q in poly]
        inside = []
        for i, p in enumerate(poly):
            x, y = spans[i-1], spans[i]
            if x*y < 0:
                inside.append(tuple(q+(r-q)*x/(x-y) for q, r in zip(poly[i-1], p)))
            if y >= 0:
                inside.append(p)
        poly = inside
        if len(poly) < 3:
            return 0.
    area = sum(abs(orient(poly[0], poly[j-1], poly[j])) for j in range(2, len(poly)))
    return area/max(np.ptp(poly, axis=0).max(), 1.e-15)


def check(name, triangles, split=None):
    points = triangles.astype(float)
    pairs = resolve(points, report=True)
    overlaps = [(width(points[i], points[j]), i, j) for i, j in pairs
                if split is None or (i < split) != (j < split)]
    found = [entry for entry in overlaps if entry[0] > LIMIT]
    if found:
        largest, i, j = max(found)
        print(f'{name} has {len(found)} overlaps, largest {largest*1000:.4f} mm on faces {i}, {j}')
    return len(found)


def shop():
    for name in ('MarketStall', 'MarketStallProps'):
        doc, data = read_glb(ROOT / 'Grounds' / (name+'.glb'))
        for mesh in doc['meshes']:
            parts = []
            for primitive in mesh['primitives']:
                pos = np.array(accessor(doc, data, primitive['attributes']['POSITION']))
                faces = np.array(accessor(doc, data, primitive['indices'])).reshape(-1, 3)
                parts.append(pos[faces])
            yield mesh['name'], np.concatenate(parts)


def inline_sites():
    layout = json.loads((ROOT / 'Places' / 'places.json').read_text())
    for site in layout['places']:
        if isinstance(site['parts'], list):
            yield site['id'], np.concatenate([np.array(p['vertices'])[np.asarray(p['triangles'])]
                                              for p in site['parts']])


def packed(name):
    with gzip.open(ROOT / 'Places' / (name+'.bin'), 'rb') as f:
        def size():
            return struct.unpack('<I', f.read(4))[0]

        for _ in range(size()):
            f.read(size())  # texture
            for _ in range(size()):
                key = f.read(f.read(1)[0]).decode()
                vertices = np.frombuffer(f.read(20*size()), '<f4').reshape(-1, 3, 5)
                yield key, vertices[:, :, :3]
        assert not f.read(1), name


if __name__ == '__main__':
    stall = dict(shop())
    fixed = [stall['MarketStall'], stall['StallProps']]
    failures = check('shop fittings', np.concatenate(fixed), len(fixed[0]))
    meshes = [*stall.items(), *inline_sites(), *packed('winterplaces'), *packed('songbird')]
    failures += sum(check(name, triangles) for name, triangles in meshes)
    count = sum(len(triangles) for _, triangles in meshes)
    print(f'{len(meshes)} meshes, {count} triangles, {failures} overlaps above {1000*LIMIT:g} mm')
    if failures:
        raise SystemExit(1)
