"""Ground, solids and points of the still water's far side, in its own upright metres (Server/src/still_water.rs)."""
import json, math
from pathlib import Path
root = Path(__file__).resolve().parents[1]
ice = json.load(open(root / 'Server/data/cabaret.json'))['ice'][0]['outline']
# Own (x, h, z) stands at map (2 + x, WATER - h, -49.8 - z).
shore = [(x - 2, -(z + 49.8)) for x, z in ice]
shore.sort(key=lambda p: math.atan2(p[1], p[0]))
def height(d, a, r):
    if d <= 0: return max(-.09, .5 * d - .02)
    bank = .36 * (1 - math.exp(-1.5 * d))
    roll = .10 * math.sin(3 * a + .7) + .07 * math.sin(5 * a - 1.1 + .3 * r)
    return bank + roll * min(1, d / 3.5) - .02 * math.exp(-4 * d)
RINGS = [-.8, -.35, 0, .3, .7, 1.2, 1.9, 2.8, 4, 5.5, 7.2, 9, 11, 13.5]
points, faces = [], []
n = len(shore)
for d in RINGS:
    for x, z in shore:
        r = math.hypot(x, z); a = math.atan2(z, x); k = (r + d) / r
        points.append([round(x * k, 3), round(height(d, a, r + d), 3), round(z * k, 3)])
for j in range(len(RINGS) - 1):
    for i in range(n):
        a, b = j * n + i, j * n + (i + 1) % n
        faces += [[a, b, a + n], [b, b + n, a + n]]  # the world's contacts are one-sided
def ground(x, z):
    best = None
    for a, b, c in faces:
        (ax, ay, az), (bx, by, bz), (cx, cy, cz) = points[a], points[b], points[c]
        den = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
        if abs(den) < 1e-9: continue
        u = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / den
        v = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / den
        if u >= -1e-6 and v >= -1e-6 and u + v <= 1 + 1e-6: best = u * ay + v * by + (1 - u - v) * cy
    return best or 0
solids = [[0, -.045, 0, 19, .09, 13, 0, 0]]                   # the water carries whoever comes
solids += [[0, .25, 4.55, 1.5, .16, 5.3, 0, 0]]               # the jetty, to the rim of the deep
solids += [[0, 2, -11.4, 8.2, 5, 6.2, 0, 0], [0, 2, -18.3, 26.2, 5, 8.1, 0, 0]]  # the station
RX, RZ, SIDES = 16.4, 14.6, 32
for i in range(SIDES):                                        # the hedge all round
    a, b = 2 * math.pi * i / SIDES, 2 * math.pi * (i + 1) / SIDES
    p, q = (RX * math.cos(a), RZ * math.sin(a)), (RX * math.cos(b), RZ * math.sin(b))
    if max(p[1], q[1]) < -13.9: continue
    solids.append([round((p[0] + q[0]) / 2, 3), 2.5, round((p[1] + q[1]) / 2, 3), round(math.dist(p, q) + .3, 3), 6, .5,
                   round(math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0])), 2), 0])
solids += [[0, 2.5, -14.2, 34, 6, .3, 0, 0]]
# The glasshouse in the corner. There the estate has a cellar at the same height, and which way up a guest stands is
# told by the place alone (Mod/StillWater.cs, Below).
solids += [[-14.2, 2, -11.4, 7, 5, 6.4, 0, 0]]
trees = [[-11.6, 7.4, 1.15], [11.9, 6.1, 1.0], [-13.0, -3.4, .9], [13.4, -5.2, .95], [6.8, 11.2, .85], [-4.9, 12.0, .8]]
lamps = [[8.49, -2.95], [1.5, -5.9], [-8.49, -2.95], [-8.49, 2.95], [8.49, 2.95]]
benches = [[-4, -5.9, 0], [5.6, -6.0, 0], [-7.4, 8.4, 140]]
tables = [[-6.6, -11.4], [6.8, -11.2], [-8.6, -9.0], [10.6, -9.6]]
for x, z, s in trees: solids.append([x, 1.4, z, .5 * s, 3.2, .5 * s, 0, 0])
for x, z in lamps: solids.append([x, 1.3, z, .22, 2.6, .22, 0, 0])
for x, z, yaw in benches: solids.append([x, round(ground(x, z) + .22, 3), z, 1.6, .5, .5, yaw, 0])
for x, z in tables: solids.append([x, round(ground(x, z) + .38, 3), z, .8, .8, .8, 0, 0])
lanterns = [[round(5.35 * math.sin(2 * math.pi * k / 7 + .22), 3), round(3.1 * math.cos(2 * math.pi * k / 7 + .22), 3)] for k in range(7)]
# The estate's ice is 11 cm behind the water, and what lies loose on it meets everything there is: nothing here may
# reach through.
for s in solids:
    low, high = s[1] - s[4] / 2, s[1] + s[4] / 2
    if low < -.09: s[1], s[4] = round((high - .09) / 2, 4), round(high + .09, 4)
plan = dict(solids=solids, points=points, faces=faces, lanterns=lanterns, trees=trees, lamps=lamps, benches=benches, tables=tables,
            jetty=[0, .33, 4.55, 1.5, 5.3], hedge=[RX, RZ])
out = root / 'Server/data/still_water.json'
out.write_text(json.dumps(plan, separators=(',', ':')) + '\n')
print(len(points), 'points', len(faces), 'faces', len(solids), 'solids', out.stat().st_size, 'bytes; lanterns', lanterns, 'gap', min(math.hypot(x,z) for x,z in lanterns))
