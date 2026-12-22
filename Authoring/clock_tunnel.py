"""Contact plates of the hour wheel. Coordinates relative to the well lip.
Shared by the mesh builder, Unity collision and the authoritative host."""
import json
import math
from pathlib import Path

plates = []


def box(x, y, z, w, h, d, pitch=0):
    plates.append([round(v, 5) for v in (4.5+x, y-22, z, w, h, d, 0, pitch)])


def landing(bottom, z0, z1, half):
    sign = 1 if bottom else -1
    pitch = 0 if bottom else 180
    box(0, -sign*5.1, (z0+z1)/2, half*2, .2, z1-z0, pitch)
    for x in (-half, half):
        box(x, -sign*3.25, (z0+z1)/2, .08, 3.6, z1-z0, pitch)


def end(bottom, z, left, right):
    box((left+right)/2, -3.25 if bottom else 3.25, z,
        right-left, 3.6, .08, 0 if bottom else 180)


def bend(x, z, sign, half):
    step = math.pi / 48
    for i in range(48):
        a = (i+.5)*step
        radius = 5*math.cos(step/2)
        for dx in (0, -half, half):
            r = radius + (.1 if not dx else -1.75)
            box(x+dx, -r*math.cos(a), z+sign*r*math.sin(a),
                2*half if not dx else .08, .2 if not dx else 3.6,
                10*math.sin(step/2)+.008, -sign*math.degrees(a))


end(True, 16.5, -2.42, -1.3)
end(True, 16.5, 1.3, 2.42)
landing(True, 16.5, 40, 1.3)
for lower in (True, False):
    landing(lower, 40, 47, 5.1)
    end(lower, 47, -5.1, -1.55)
    end(lower, 47, 1.55, 5.1)
    if not lower:
        landing(lower, 47, 93, 1.55)
# The run below, with a gap in its right-hand rail: a gate stands in it (workshop.py).
GATE = (54.8, 56.8)
box(0, -5.1, 70, 3.1, .2, 46)
box(-1.55, -3.25, 70, .08, 3.6, 46)
for z0, z1 in ((47, GATE[0]), (GATE[1], 93)):
    box(1.55, -3.25, (z0+z1)/2, .08, 3.6, z1-z0)

end(True, 40, -2.5, -1.3)
end(True, 40, 1.3, 2.5)
end(False, 40, -2.5, 2.5)
bend(0, 93, 1, 1.55)
for lane in (-3.8, 3.8):
    bend(lane, 40, -1, 1.3)

target = Path(__file__).resolve().parents[1] / 'Server/data/clock_tunnel.json'
target.write_text('[\n' + ',\n'.join(map(json.dumps, plates)) + '\n]\n')
