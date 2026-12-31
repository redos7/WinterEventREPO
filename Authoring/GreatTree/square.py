#!/usr/bin/env python3
"""The great tree's square: level ground of EDGE + CLEAR metres round it. square.py is called by solid.py.

The grounds' snow (drifts and the foot of the railway's bank) is one mesh for the world (Server/data/cabaret.json) and the mod (Mod/Grounds/terrain.json), triangle by triangle.
Neither file is changed. Worked out here is what World::lay_great_tree and GreatTree.Clear do to it in memory: which triangles go, and which pieces of those on the rim stay.
Under the snow lies the plain; where the bank stood higher than a step a wall of timber holds it."""
import json, math
PLAIN = -.31
# The railway's side, in degrees from east to north: there the bank is held by a wall. Everywhere else a drift runs out softly over SOFT metres behind the rim.
BANK, SOFT = (184, 314), 1.8
def soft(p, at, radius):
    a = math.degrees(math.atan2(p[2] - at[2], p[0] - at[0])) % 360; side = min(1, max(0, max(BANK[0] - a, a - BANK[1]) / 7)); k = min(1, max(0, (math.hypot(p[0] - at[0], p[2] - at[2]) - radius) / SOFT)); k = 1 - side * (1 - k * k * (3 - 2 * k))
    return (p[0], PLAIN + (p[1] - PLAIN) * k if p[1] > PLAIN else p[1], p[2])

def split(tri, keep, least=.30):
    """Pieces of a triangle that lie outside the round, small enough to follow it."""
    out = [keep(p) for p in tri]
    if all(out): return [tri]
    longest = max(math.dist(tri[k], tri[(k + 1) % 3]) for k in range(3))
    if longest <= least: return [tri] if sum(out) >= 2 else []
    m = [tuple((tri[k][q] + tri[(k + 1) % 3][q]) / 2 for q in range(3)) for k in range(3)]
    return [t for part in ((tri[0], m[0], m[2]), (m[0], tri[1], m[1]), (m[2], m[1], tri[2]), (m[0], m[1], m[2])) for t in split(part, keep, least)]

def carve(at, radius, root):
    world = {m["name"]: m for m in json.loads((root / "Server/data/cabaret.json").read_text())["meshes"]}; cuts, height = [], {}
    for part in json.loads((root / "Mod/Grounds/terrain.json").read_text())["parts"]:
        name = part.get("name")
        if name not in ("Grounds drifts", "Grounds embankment"): continue
        V, T = [tuple(v) for v in part["vertices"]], part["triangles"]; W = world[name]
        assert len(W["vertices"]) == len(V) and len(W["triangles"]) == len(T) and all(tuple(a) == tuple(b) for a, b in zip(W["triangles"], T)), "world and mod hold different snow: " + name
        far = lambda p: math.hypot(p[0] - at[0], p[2] - at[2]); keep = lambda p: far(p) >= radius; gone, points, faces, known = [], [], [], {}
        for i, t in enumerate(T):
            tri = [V[k] for k in t]
            if min(far(p) for p in tri) > radius + 4: continue
            pieces = split(tri, keep); sunk = [tuple(soft(p, at, radius) for p in piece) for piece in pieces]
            if len(pieces) == 1 and pieces[0] is tri and all(abs(a[1] - b[1]) < .004 for a, b in zip(sunk[0], tri)): continue
            pieces = sunk
            gone.append(i)
            for piece in pieces:
                face = []
                for p in piece:
                    q = tuple(round(v, 3) for v in p)
                    if q not in known: known[q] = len(points); points.append(q)
                    face.append(known[q])
                if len(set(face)) == 3: faces.append(face)
        # How high it stands just behind the rim, every five degrees.
        for i, t in enumerate(T):
            tri = [V[k] for k in t]; d = [far(p) for p in tri]
            if min(d) > radius + 1.2 or max(d) < radius - .1: continue
            n = max(1, int(max(math.dist(tri[k], tri[(k + 1) % 3]) for k in range(3)) / .2))
            for a in range(n + 1):
                for b in range(n + 1 - a):
                    u, v = a / n, b / n; p = [tri[0][q] * (1 - u - v) + tri[1][q] * u + tri[2][q] * v for q in range(3)]; r = far(p)
                    if radius - .05 <= r <= radius + .55: p = soft(p, at, radius); k = int(math.degrees(math.atan2(p[2] - at[2], p[0] - at[0])) % 360 // 5); height[k] = max(height.get(k, 0), p[1] - PLAIN)
        cuts.append(dict(part=name, gone=gone, vertices=points, triangles=faces))
    return cuts, [round(height.get(k, 0), 2) for k in range(72)]
