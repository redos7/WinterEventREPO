#!/usr/bin/env python3
"""The great tree's plan: where it stands and what of it is solid. solid.py -> Server/data/great_tree.json (the mod embeds the same file).

Boxes are in the tree's own metres, the ground under it is y = 0, `at` is its foot in the estate's (Server/data/cabaret.json counts so).
The large presents are here as well, so that what is drawn (Mod/GreatTreeStand.cs) and what one stands on is one list."""
import json, math, pathlib, random
# A square of its own, west of the pond (RED, 30 Dec: free ground all round, not seen from the hall).
AT = [-18.0, -0.31, -44.5]
# RED, 30 Dec 21:28: room round it. EDGE is the outermost of everything that stands on the ground; from there to the rim are CLEAR metres of level snow with nothing in it.
# Two steps run all the way round, so that nothing juts out and one comes up from every side. The boughs (WIDE) may stand over the edge.
WIDE, EDGE, CLEAR = 6.2, 4.4, 4.0
HIGH, STEP, RAIL_TALL, GATES = .42, .25, .62, 4
RADIUS = EDGE - 2 * STEP
RAIL, POSTS, BASKETS = round(RADIUS - .16, 3), 4 * round(RADIUS * 2 * math.pi / 1.32 / 4), round(RADIUS - .78, 3)
# Where things stand on the stage, in degrees from east to north; the four gates (0, 90, 180, 270) stay free. HOIST: the basket's landing, on the side of the pond.
SLOTS, HOIST, CRANK_SLOT = [112.5, 135, 157.5, 202.5, 225, 247.5, 337.5], 45, 72
rng = random.Random(2027); boxes = []
def box(name, x, y, z, sx, sy, sz, yaw=0): boxes.append(dict(name="Great tree " + name, center=[round(v, 4) for v in (x, y, z)], size=[round(v, 4) for v in (sx, sy, sz)], yaw=round(yaw, 3)))
def polar(r, degrees): a = math.radians(degrees); return r * math.cos(a), r * math.sin(a)
def gate(a): q = (a / (math.pi / 2) + .5) % 1 - .5; return abs(q) * (math.pi / 2) * RAIL < .82 or abs(a - math.radians(HOIST)) * RAIL < .80
# Stage and steps: twelve boards across the middle, turned against each other, are a round of twenty-four sides.
def disc(name, r, top):
    for k in range(12): box(name, 0, top / 2, 0, 2 * r * math.sin(math.pi / 24), top, 2 * r * math.cos(math.pi / 24), k * 15)
disc("stage", RADIUS, HIGH); disc("step", RADIUS + STEP, .28); disc("step", EDGE, .14)
box("trunk", 0, HIGH + 7.6, 0, .46, 15.2, .46)
for k in range(POSTS):
    a, b = (k + .5) * 2 * math.pi / POSTS, (k + 1.5) * 2 * math.pi / POSTS
    if gate(a) or gate(b) or gate((a + b) / 2): continue
    m = (a + b) / 2; r = RAIL * math.cos(math.pi / POSTS)
    box("rail", math.cos(m) * r, HIGH + RAIL_TALL / 2, math.sin(m) * r, 2 * RAIL * math.sin(math.pi / POSTS) + .06, RAIL_TALL, .07, 90 - math.degrees(m))
for a in SLOTS: x, z = polar(BASKETS, a); box("basket", x, HIGH + .15, z, .42, .30, .42, -a)
LEVER = [round(RADIUS * .369, 3), round(-RADIUS * .726, 3)]; CRANK = [round(v, 3) for v in polar(RADIUS - .95, CRANK_SLOT)]
# The same in the basket's own frame, which has the way out along -x (Mod/GreatTreeHoist.cs).
off = math.radians(CRANK_SLOT - HOIST); OWN = [round(-(RADIUS - .95) * math.cos(off), 3), round(-(RADIUS - .95) * math.sin(off), 3)]
box("lever", LEVER[0], HIGH + .40, LEVER[1], .44, .80, .34); box("drum", CRANK[0], HIGH + .5, CRANK[1], .34, 1.0, .74, 180 - HOIST)
# Low lantern posts on the open part of the rim, and lights in the snow by pairs along the ways to the pond's ring and to the south door (estate metres; 1.9 m of way between them).
POSTS_AT = [22.5, 52, 82, 112, 142, 168, 330]
for a in POSTS_AT: x, z = polar(EDGE + CLEAR + .22, a); box("rim lantern", x, .5, z, .2, 1.0, .2, -a)
def way(*line):
    out = []
    for (ax, az), (bx, bz) in zip(line, line[1:]):
        L = math.hypot(bx - ax, bz - az); n = max(1, round(L / 1.7)); nx, nz = -(bz - az) / L * .95, (bx - ax) / L * .95
        for k in range(n): t = (k + .5) / n; out += [[round(ax + (bx - ax) * t + s * nx - AT[0], 2), round(az + (bz - az) * t + s * nz - AT[2], 2)] for s in (1, -1)]
    return out
POST = [-6.9, -44.7]                                                             # its signpost, where the ways part
x, z = POST[0] - AT[0], POST[1] - AT[2]; box("signpost", x, 1.4, z, .24, 2.8, .24)
LIGHTS = way((-9.5, -45.9), (-7.2, -46.6)) + way((-9.6, -43.2), (-6.6, -43.0), (-1.6, -42.9))
# Presents: [x, y of its middle over the stage, z, half sizes, yaw, paper, seed]; the eight large ones are solid, two small ones lean at each.
presents = []
for k in range(8):
    a = (k + .5) * math.pi / 4; r = RADIUS * .386 + .22 * rng.random(); h = [.30 + .16 * rng.random(), .21 + .06 * rng.random(), .27 + .12 * rng.random()]; yaw = 90 - math.degrees(a) + 24 * (rng.random() - .5)
    presents.append([math.cos(a) * r, h[1], math.sin(a) * r, *h, yaw, k % 5, k]); box("present", math.cos(a) * r, HIGH + h[1], math.sin(a) * r, 2 * h[0], 2 * h[1], 2 * h[2], yaw)
    for q in range(2):
        b, f = a + (.24 if q == 0 else -.22), r + (-.52 if q == 0 else .44) * (1 if k % 2 == 0 else -1); h2 = [.10 + .09 * rng.random(), .08 + .09 * rng.random(), .10 + .08 * rng.random()]
        presents.append([math.cos(b) * f, h2[1], math.sin(b) * f, *h2, 360 * rng.random(), (k + q + 2) % 5, 20 + k * 2 + q])
# What stood on the square goes behind its rim: [name of its box in the world, from x, z, to x, z, turned by]. World and mod move it alike, and only when the world
# has the tree: spruces of the map and the grounds, a bench with its two seats and the lamp beside it. "Tree gap" closes the way between two trunks that stand there no longer.
MOVED = [["Tree trunk", -15.95, -42.5, -31.0, -44.9, 0], ["Tree trunk", -16.5, -44.75, -10.3, -51.6, 0], ["Tree trunk", -20.8, -41.9, -28.2, -41.4, 0], ["Tree trunk", -17.63, -39.93, -19.2, -34.9, 0],
         ["Tree trunk", -21.58, -39.38, -24.9, -37.8, 0], ["Tree trunk", -15.76, -38.37, -27.8, -39.8, 0], ["Tree trunk", -16.02, -37.69, -18.2, -32.9, 0], ["Tree trunk", -24.37, -39.17, -26.2, -39.0, 0], ["Tree trunk", -15.67, -36.3, -19.5, -33.5, 0],
         ["Grounds spruce", -19.0, -46.25, -29.9, -40.3, 0], ["Grounds spruce", -26.5, -43.5, -28.2, -44.6, 0], ["Grounds Bench", -23.0, -46.0, -26.55, -42.2, 105], ["Grounds lamp post", -21.3, -46.4, -26.0, -40.8, 0]]
GONE = [["Tree gap", -15.89, -38.03]]
estate = json.loads((pathlib.Path(__file__).resolve().parents[2] / "Server/data/cabaret.json").read_text())["colliders"]; there = []
for c in estate:
    m = [t for t in MOVED if t[0] == c["name"] and math.hypot(c["center"][0] - t[1], c["center"][2] - t[2]) < .06]; g = [t for t in GONE if t[0] == c["name"] and math.hypot(c["center"][0] - t[1], c["center"][2] - t[2]) < .06]
    for t in m + g: t.append("found")
    if g or c["size"][0] > 9 or c["center"][1] + c["size"][1] / 2 < .02: continue
    x, z = (m[0][3], m[0][4]) if m else (c["center"][0], c["center"][2]); yaw = math.radians(c["yaw"] + (m[0][5] if m else 0)); dx, dz = AT[0] - x, AT[2] - z
    # How near the box itself comes to the middle of the square, long side or short.
    gap = math.hypot(max(0, abs(dx * math.cos(yaw) - dz * math.sin(yaw)) - c["size"][0] / 2), max(0, abs(dx * math.sin(yaw) + dz * math.cos(yaw)) - c["size"][2] / 2)); there.append((c["name"], x, z, gap, bool(m), c["center"][1] - c["size"][1] / 2))
for t in MOVED + GONE: assert t.pop() == "found", t
for name, x, z, r, m, low in there:
    clear = r - (1.0 if "trunk" in name or "spruce" in name else 0) - EDGE          # (a spruce's boughs stand a metre out from its trunk)
    if low < 2 and clear < CLEAR + 2.2: print("  %s%s at (%.1f, %.1f): %.1f m from the edge of the stage" % ("" if clear >= CLEAR - .15 else "WITHIN THE RING: ", name, x, z, clear)); assert clear > CLEAR - .15, (name, x, z)
    if m: near = min(math.hypot(x - u, z - v) for n, u, v, _, _, l in there if (n, u, v) != (name, x, z) and l < 2); assert near > .85, ("no room for", name, x, z, near)
# Level ground: the snow within the ring goes, and where the railway's bank stood there a wall of timber holds it (square.py).
import sys; sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent)); import square
CUT, HEIGHTS = square.carve(AT, EDGE + CLEAR, pathlib.Path(__file__).resolve().parents[2]); WALL = []
for k in range(72):
    h = max(HEIGHTS[k], HEIGHTS[(k - 1) % 72] * .75, HEIGHTS[(k + 1) % 72] * .75)
    if h > .26 and square.BANK[0] - 2 <= k * 5 <= square.BANK[1]: a = math.radians(k * 5 + 2.5); top = round(min(2.8 if 210 <= k * 5 < 305 else 3.0, h + .22), 2); r = EDGE + CLEAR + .115; WALL.append([k, top]); box("wall", math.cos(a) * r, top / 2, math.sin(a) * r, 2 * r * math.tan(math.radians(2.5)) + .02, top, .20, 90 - (k * 5 + 2.5))
print("cut:", [(c["part"], len(c["gone"]), "gone,", len(c["triangles"]), "in") for c in CUT], "wall over", len(WALL) * 5, "degrees, highest", max([w[1] for w in WALL] or [0]), "from", [w[0] * 5 for w in WALL][:1], "to", [w[0] * 5 + 5 for w in WALL][-1:])
out = pathlib.Path(__file__).resolve().parents[2] / "Server/data/great_tree.json"
out.write_text(json.dumps(dict(schema=1, at=AT, stage=HIGH, wide=WIDE, radius=RADIUS, rail=RAIL, posts=POSTS, baskets=BASKETS, lever=LEVER, crank=CRANK, own=OWN, slots=SLOTS, edge=EDGE, step=STEP, clear=CLEAR, hoist=HOIST, moved=MOVED, gone=GONE, cut=CUT, wall=WALL, post=POST, rim=POSTS_AT, lights=LIGHTS, colliders=boxes, presents=[[round(v, 4) if isinstance(v, float) else v for v in p] for p in presents]), separators=(",", ":")) + "\n")
print(out.name, len(boxes), "boxes,", len(presents), "presents,", out.stat().st_size, "bytes")
