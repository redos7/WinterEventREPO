"""The prison mine, described once: python3 Authoring/prison/plan.py

Writes Server/data/prison.json (walls and places, read by the server and packed into the mod) and Authoring/prison/layout.json
(the same and what only Blender needs). Metres, relative to AT, +y up. The coal face is at +z, the guard's passage at -z.
"""
import json, math, pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
AT, HALF, HEIGHT = [278., 0., 12.], [8., 7.], 5.
FACE_Z, BARS_Z, CELL_X = 6.4, -4.2, 5.2
DOOR = dict(x=-2.4, width=1.3)
NICHE = dict(low=0.85, high=2.75, z=[-1.6, 1.6])

solids = []
def box(lo, hi):
    solids.append([round((a + b) / 2, 3) for a, b in zip(lo, hi)] + [round(b - a, 3) for a, b in zip(lo, hi)])

X, Z = HALF
box([-X - .5, -.5, -Z - .5], [X + .5, 0, Z + .5])
box([-X - .5, HEIGHT, -Z - .5], [X + .5, HEIGHT + .5, Z + .5])
box([-X - .5, 0, -Z - .5], [-X, HEIGHT, Z + .5])
box([X, 0, -Z - .5], [X + .5, HEIGHT, Z + .5])
box([-X, 0, -Z - .5], [X, HEIGHT, -Z])
box([-X, 0, FACE_Z], [X, HEIGHT, Z + .5])
# The bars, whole (the door in them opens for the eye only: nobody walks through it).
box([-X, 0, BARS_Z - .06], [X, HEIGHT, BARS_Z + .06])
# The Mouse King's niche and the rock round it.
box([CELL_X, 0, BARS_Z], [X, HEIGHT, 3.4])
BUNK = dict(lo=[-7.95, 0, -3.7], hi=[-6.95, .5, -1.7])
box(BUNK['lo'], BUNK['hi'])
box([-7.95, 1.45, -3.7], [-6.95, 1.6, -1.7])
HOPPER = dict(at=[2.7, 0, -3.25], size=[1.5, 1.05, 1.5])
hx, _, hz = HOPPER['at']; w, h, d = HOPPER['size']; t = .12
for lo, hi in [([-w/2, 0, -d/2], [-w/2 + t, h, d/2]), ([w/2 - t, 0, -d/2], [w/2, h, d/2]),
               ([-w/2, 0, d/2 - t], [w/2, h, d/2]), ([-w/2, 0, -d/2], [w/2, h, -d/2 + t]), ([-w/2, 0, -d/2], [w/2, .3, d/2])]:
    box([hx + lo[0], lo[1], hz + lo[2]], [hx + hi[0], hi[1], hz + hi[2]])
CRATES = [[[7.0, 0, 3.5], [7.8, .75, 4.3]], [[7.05, .75, 3.55], [7.6, 1.25, 4.1]]]
BARREL = dict(at=[6.35, 0, 3.95], r=.31, h=.86)
for c in CRATES: box(*c)
box([BARREL['at'][0] - .29, 0, BARREL['at'][2] - .29], [BARREL['at'][0] + .29, BARREL['h'], BARREL['at'][2] + .29])
# The guard's passage: a visiting host walks there.
box([-7.55, 0, -6.55], [-6.65, 1.1, -5.65])
box([2.05, 0, -5.45], [3.35, 1.0, -4.65])
POSTS = [-5.7, -1.9, 1.9, 5.7]
for x in POSTS:
    box([x - .14, 0, FACE_Z - .5], [x + .14, HEIGHT, FACE_Z - .22])

faces = [dict(at=[round(-6.65 + 1.9 * i, 3), 1.25, FACE_Z], yaw=0) for i in range(8)]
spawns = [[round(-5.6 + 1.5 * (i % 6), 3), 0, [-.4, 1.4][i // 6]] for i in range(12)]
plan = dict(
    at=AT, half=HALF, height=HEIGHT, solids=solids, spawns=spawns, faces=faces,
    rack=[-7.75, 1.3, 2.6], pipes=[[CELL_X - .12, 1.35, z] for z in (2.2, 2.6, 3.0)],
    hopper=HOPPER, lever=[3.85, 1.0, -3.3], hatch=[.4, 1.15, BARS_Z], tally=[-X, 1.5, .4],
    door=[DOOR['x'], 0, BARS_Z], shaft=[-1.4, HEIGHT, 1.2], lantern=[1.7, 3.3, 2.0],
    guard=dict(route=[[-5.2, -6.0], [3.2, -6.0]], stove=[-6.1, -5.9], hatch=[.4, -5.0], door=[DOOR['x'], -5.1]),
    mouse=[6.2, NICHE['low'], .1], look=[[-.6, 0, -5.4], [-1.6, 0, -5.6], [.6, 0, -5.6], [1.4, 0, -5.4], [-3.4, 0, -5.7], [4.6, 0, -5.8]])
art = dict(plan, bars_z=BARS_Z, face_z=FACE_Z, cell_x=CELL_X, door_width=DOOR['width'], niche=NICHE, bunk=BUNK, posts=POSTS, crates=CRATES, barrel=BARREL,
           stove=[-7.1, 0, -6.1], cart=[2.7, 0, -5.05], tunnel=[X, 0, -5.05], candle=[7.1, NICHE['low'], -.9])


def inside(p, margin=.4):
    return abs(p[0]) <= X - margin and BARS_Z + margin <= p[2] <= FACE_Z - margin


def covered(p, r=.35, h=1.5):
    return any(all(abs(p[i] + (h / 2 if i == 1 else 0) - s[i]) < s[i + 3] / 2 + (h / 2 if i == 1 else r) - 1e-3 for i in range(3)) for s in solids[1:])


for i, p in enumerate(spawns):
    assert inside(p) and not covered(p), ('spawn', i, p)
    assert all(math.dist(p, q) >= .9 for q in spawns[:i]), ('spawns too close', i)
for f in faces:
    stand = [f['at'][0], 0, FACE_Z - 1.2]
    assert inside(stand) and not covered(stand), ('no footing before', f)
for name, p, reach in [('rack', plan['rack'], [1, 0]), ('lever', plan['lever'], [0, 1]), ('hatch', plan['hatch'], [0, 1]), ('tally', plan['tally'], [1, 0])]:
    stand = [p[0] + reach[0] * .9, 0, p[2] + reach[1] * .9]
    assert inside(stand) and not covered(stand), ('no footing at', name)
for p in plan['pipes']:
    stand = [p[0] - .9, 0, p[2]]
    assert inside(stand) and not covered(stand), 'no footing at the pipes'

(ROOT / 'Server/data/prison.json').write_text(json.dumps(plan, separators=(',', ':')) + '\n')
(ROOT / 'Authoring/prison/layout.json').write_text(json.dumps(art, indent=1) + '\n')
for p in plan['look']:
    assert -Z + .4 < p[2] < BARS_Z - .4 and not covered(p), ('nowhere to look in from', p)
print(len(solids), 'solids,', len(faces), 'places to dig,', len(spawns), 'spawns')
