"""Find and trim positive-area coplanar overlaps before lightmapping.

Keep the smaller surface (typically an applied decoration) intact. Remove its
footprint from the larger surface, interpolating attributes along clipped edges.
No changes to colliders, animation pivots, depth testing or camera planes.
"""
from collections import defaultdict
import numpy as np


def orient(a, b, c):
    return (b[0]-a[0])*(c[1]-a[1]) - (b[1]-a[1])*(c[0]-a[0])


def cut(poly, tool):
    """Return the convex fragments outside a counterclockwise triangle."""
    remaining = poly
    outside = []
    for a, b in zip(tool, tool[1:] + tool[:1]):
        ds = [orient(a, b, p) for p in remaining]
        if max(ds) <= 1.e-10:
            return [poly]
        if min(ds) >= -1.e-10:
            continue
        inner, outer = [], []
        for j, p in enumerate(remaining):
            prev = remaining[j-1]
            u, v = ds[j-1], ds[j]
            if u*v < 0:
                hit = tuple(x+(y-x)*u/(u-v) for x, y in zip(prev, p))
                inner.append(hit)
                outer.append(hit)
            if v >= 0:
                inner.append(p)
            if v <= 0:
                outer.append(p)
        outside.append(outer)
        remaining = inner
    return outside


def resolve(pn, group=None, label='', report=False):
    """Input n × 3 × channels with xyz first. Return geometry and source face ids."""
    xyz = np.asarray(pn[:, :, :3], dtype=float)
    a, b, c = xyz.transpose(1, 0, 2)
    n = np.cross(b-a, c-a)
    area = np.linalg.norm(n, axis=1)
    n /= np.maximum(area, 1.e-20)[:, None]
    # Opposing faces and independently moving parts never occlude one another here.
    if group is None:
        group = np.zeros(len(a))
    key = np.column_stack((group, n*10000, np.sum(a*n, axis=1)*10000)).round().astype('i4')
    planes = defaultdict(list)
    for i, k in enumerate(key.view('V20').ravel().tolist()):
        if area[i] > 1.e-9:
            planes[k].append(i)
    lo, hi = xyz.min(1), xyz.max(1)
    changes = {}
    conflicts = []
    for ids in planes.values():
        if len(ids) < 2:
            continue
        axis = int(np.argmax(abs(n[ids[0]])))
        u, v = (axis+1)%3, (axis+2)%3
        if n[ids[0], axis] < 0:
            u, v = v, u
        if np.ptp(a[ids, u]) < np.ptp(a[ids, v]):
            sweep, other = v, u
        else:
            sweep, other = u, v
        active = []
        cutters = defaultdict(list)
        for i in sorted(ids, key=lambda i: lo[i, sweep]):
            active = [j for j in active if hi[j, sweep] > lo[i, sweep]+1.e-7]
            for j in active:
                if hi[j, other] <= lo[i, other]+1.e-7 or hi[i, other] <= lo[j, other]+1.e-7:
                    continue
                big, small = (i, j) if (area[i], i) > (area[j], j) else (j, i)
                cutters[big].append(small)
            active.append(i)
        for i, others in cutters.items():
            poly = [(float(p[u]), float(p[v]), *map(float, p)) for p in pn[i]]
            pieces = [poly]
            for j in others:
                if abs(np.dot(a[j]-a[i], n[i])) > 1.e-5:
                    continue
                tool = [(p[u], p[v]) for p in xyz[j]]
                parts = [piece for rest in pieces for piece in cut(rest, tool)]
                if len(parts) != len(pieces) or any(r is not q for r, q in zip(parts, pieces)):
                    conflicts.append((i, j))
                pieces = parts
                if not pieces:
                    break
            if len(pieces) == 1 and pieces[0] is poly:
                continue
            changes[i] = [[q[0][2:], q[k-1][2:], q[k][2:]] for q in pieces
                          for k in range(2, len(q)) if orient(q[0], q[k-1], q[k]) > 2.e-9]
    if report:
        return conflicts
    order = np.arange(len(xyz))
    if not changes:
        return pn, order
    # Leave untouched adjacent quads together for atlas packing.
    keep = np.ones(len(xyz), dtype=bool)
    keep[list(changes)] = False
    faces = [t for fragments in changes.values() for t in fragments]
    print(label, len(changes), 'overlapping faces trimmed to', len(faces), 'fragments')
    if not faces:
        return pn[keep], order[keep]
    indices = np.array([i for i, fragments in changes.items() for _ in fragments])
    fragments = np.array(faces, dtype=pn.dtype)
    a, b, c = fragments[:, :, :3].astype(float).transpose(1, 0, 2)
    valid = (np.cross(b-a, c-a)*n[indices]).sum(1) > 1.e-9
    return np.concatenate([pn[keep], fragments[valid]]), np.r_[order[keep], indices[valid]]

def trim_parts(parts, name, inline=False):
    """Resolve across materials, without combining independently animated pieces."""
    channels = ('vertices', 'normals', 'uv') if inline else ('vertices', 'normals')
    arrays = [np.column_stack([p[k] for k in channels])[np.asarray(p['triangles'])] for p in parts]
    source = np.concatenate(arrays).astype('<f4')
    clipped, indices = resolve(source, label=name)
    if clipped is source:
        return
    first = 0
    for p, tri in zip(parts, arrays):
        last = first + len(tri)
        rows = clipped[(indices >= first) & (indices < last)].reshape(-1, source.shape[-1])
        if inline:
            # The older sites use tiling materials and retain their own UVs.
            vertices, ids = np.unique(rows.astype(float).round(7), axis=0, return_inverse=True)
            p.update(vertices=vertices[:, :3].tolist(), normals=vertices[:, 3:6].tolist(),
                     uv=vertices[:, 6:].tolist(), triangles=ids.reshape(-1, 3).tolist())
        else:
            # The lightmapper will build the new UV islands.
            p.update(vertices=rows[:, :3], normals=rows[:, 3:], uv=None,
                     triangles=np.arange(len(rows)).reshape(-1, 3))
        first = last
    parts[:] = [p for p in parts if len(p['triangles'])]


def trim_gltf(geometry, name):
    pos, normal, uv, faces = geometry
    source = np.column_stack((pos, normal, uv))[faces]
    clipped, _ = resolve(source, label=name)
    if clipped is source:
        return geometry
    vertices, indices = np.unique(clipped.reshape(-1, 8), axis=0, return_inverse=True)
    assert len(vertices) < 65536
    vertices[:, 3:6] /= np.linalg.norm(vertices[:, 3:6], axis=1, keepdims=True)
    return vertices[:, :3], vertices[:, 3:6], vertices[:, 6:], indices.reshape(-1, 3).astype('<u2')
