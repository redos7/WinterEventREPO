"""The trackside where Frost Halt stood (the train has one stop since 2.34.42).

The estate's GLB still has the halt: its hash is the map's identity, so the file is not touched. The client takes the
canopy, the call post, the sign and the platform's brass edge out of what it draws (Mod/FrostTrackside.cs), and
Server/export_map.py leaves their collision out for both sides. This adds what lies there now: snow drifted over the old
paving, with a trodden strip of it, about a metre wide, left beside the rails. That strip is the way on to the signpost,
the pond side and the walk under the railway. The snow is part of `Grounds drifts`: the same triangles are drawn,
stood on and packed into snowballs. The icicles and roof snow of the canopy go too.

    python3 Authoring/trackside.py          (after snow_grounds.py, which also calls it; safe to run again)
    python3 Server/export_map.py . --props-only
"""
import json, pathlib
from math import hypot, sin

ROOT = pathlib.Path(__file__).resolve().parents[1]
CANOPY = (25.2, 28.6, -45.8, -39.6)      # x, x, z, z of the halt's roof with its icicles
NORTH, SOUTH, WEST = -34.9, -52.75, 24.75
POST = (26.3, -49.4)                     # the signpost beside the strip


def _ease(t):
    t = min(1., max(0., t))
    return t * t * (3 - 2 * t)


def _edge(z):
    """Where the snow ends and the trodden paving begins."""
    wander = .17 * sin(1.27 * z + .8) + .09 * sin(2.9 * z)
    return 25.75 + (1.42 + wander) * min(_ease((NORTH - z) / 3.6), _ease((z - SOUTH) / 2.2))


def drift(field):
    from snow_caps import smooth_normals
    if 'trackside' in field:             # laid before: take it up first
        v, t = field.pop('trackside')
        del field['vertices'][v:], field['normals'][v:], field['triangles'][t:]
    rows, across = 60, 9
    vertices, faces = [], []
    for i in range(rows + 1):
        z = SOUTH + (NORTH - SOUTH) * i / rows
        east = _edge(z)
        for k in range(across + 1):
            u = k / across
            x = WEST + (east - WEST) * u
            ends = min(1., i / 3., (rows - i) / 3.)
            lump = .105 + .030 * sin(.83 * z + 1.9 * x) + .022 * sin(2.1 * z - .7 * x) + .012 * sin(4.7 * z + 3.1 * x)
            # Rises out of the bank already there, and falls to the paving over the last half metre.
            shape = _ease(u / .35) * _ease((1 - u) * (east - WEST) / .62)
            # The post stands in a hollow the wind keeps open (its own little drift is the client's, Mod/Signposts.cs).
            shape *= _ease((hypot(x - POST[0], z - POST[1]) - .42) / .8)
            vertices.append((round(x, 5), round(-.008 + (lump + .008) * shape * ends, 5), round(z, 5)))
    n = across + 1
    for i in range(rows):
        for k in range(across):
            a, b, c, d = i * n + k, i * n + k + 1, (i + 1) * n + k + 1, (i + 1) * n + k
            faces += [[a, d, c], [a, c, b]]
    v, t = len(field['vertices']), len(field['triangles'])
    field['vertices'].extend(vertices)
    field['triangles'].extend([[v + p for p in f] for f in faces])
    field['normals'].extend(smooth_normals(vertices, faces))
    field['trackside'] = [v, t]
    assert len(field['vertices']) < 65535
    return len(faces)


def bare(parts):
    """Take the canopy's icicles and roof snow away."""
    x0, x1, z0, z1 = CANOPY
    gone = 0
    for part in parts:
        if part['name'] not in ('Grounds icicles', 'Grounds eave snow'):
            continue
        v = part['vertices']
        keep = [f for f in part['triangles'] if not all(x0 < v[i][0] < x1 and z0 < v[i][2] < z1 and v[i][1] > 1.5 for i in f)]
        gone += len(part['triangles']) - len(keep)
        used = sorted({i for f in keep for i in f})
        new = {old: i for i, old in enumerate(used)}
        part['triangles'] = [[new[i] for i in f] for f in keep]
        for key in ('vertices', 'normals'):
            if key in part:
                part[key] = [part[key][i] for i in used]
    return gone


if __name__ == '__main__':
    path = ROOT / 'Mod/Grounds/terrain.json'
    terrain = json.loads(path.read_text())
    field = next(p for p in terrain['parts'] if p['name'] == 'Grounds drifts')
    print(drift(field), 'triangles of trackside snow,', bare(terrain['parts']), 'of the canopy taken away')
    path.write_text(json.dumps(terrain, separators=(',', ':')) + '\n')
