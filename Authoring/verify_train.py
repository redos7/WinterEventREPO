"""Sweep the Noël Express around the shipped Frostline track, without an Editor."""
import json
import re
from bisect import bisect_right
from math import ceil, cos, dist, hypot, radians, sin
from pathlib import Path

from meshio_cabaret import Vector, accessor, read_glb
from scenic_line import POINTS, STOPS

ROOT = Path(__file__).resolve().parents[1]


def dimension(script, name):
    source = (ROOT / 'Mod' / (script + '.cs')).read_text()
    value = re.search(r'\b' + name + r'\s*=\s*([\d.]+)f\b', source)
    assert value, (script, name)
    return float(value[1])


def unity(point):
    x, y, z = point
    return Vector((x, y, -z))


def rail_heads(doc, data, node, path):
    """The two bronze strips each contain one triangulated quad per path segment."""
    assert node['translation'] == [0, 0, 0] and node['rotation'] == [0, 0, 0, 1]
    parts = doc['meshes'][node['mesh']]['primitives']
    head, = [p for p in parts if doc['materials'][p['material']]['name'] == 'Bronze']
    vertices = [unity(p) for p in accessor(doc, data, head['attributes']['POSITION'])]
    ids = [i for i, in accessor(doc, data, head['indices'])]
    n = len(path)
    assert len(ids) == 12 * n
    for side in range(2):
        strip = []
        for i in range(n):
            k = (side * n + i) * 6
            a, b, c, aa, cc, d = [vertices[j] for j in ids[k:k+6]]
            assert a == aa and c == cc and abs(dist(a, d) - .072) < .0001
            strip.append(((a + d) * .5, (b + c) * .5))
        for i, (start, end) in enumerate(strip):
            assert dist(end, strip[(i+1) % n][0]) < .0001, ('rail gap', side, i)
            assert abs(start.y - path[i].y - .171) < .0001, ('rail height', side, i)
        yield strip


def wheel_error(wheel, strip, i):
    # The perpendicular can land on the next rail segment at a joint.
    def distance(a, b):
        axis = b - a
        t = min(1, max(0, (wheel-a).dot(axis) / axis.dot(axis)))
        return dist(wheel, a.lerp(b, t))
    return min(distance(*strip[j % len(strip)]) for j in (i-1, i, i+1))


def gap(at, right, width, length, box):
    """Horizontal separating-axis clearance. All dimensions are half extents."""
    (x, _, z), (w, _, d), (c, s), _ = box
    dx, dz = x - at.x, z - at.z
    u, v = right
    along, across = abs(u*c + v*s), abs(u*s - v*c)
    return max(abs(dx*u + dz*v) - width - w*along - d*across,
               abs(dz*u - dx*v) - length - w*across - d*along,
               abs(dx*c + dz*s) - w - width*along - length*across,
               abs(dz*c - dx*s) - d - width*across - length*along)


def verify_train():
    doc, data = read_glb(ROOT / 'Map/StarlightCabaret.glb')
    nodes = {n['name']: n for n in doc['nodes']}
    scene = doc['scenes'][0]['extras']
    world = json.loads((ROOT / 'Server/data/cabaret.json').read_text())
    assert scene['expressPath'] == world['express_path'] == [[x, h, z] for x, z, h in POINTS]
    assert STOPS == [0, scene['expressSouthIndex']] == [0, world['express_south_index']]
    path = [Vector(p) for p in scene['expressPath']]
    along = [0.]
    for a, b in zip(path, path[1:] + path[:1]):
        assert 0 < dist(a, b) < 2
        along.append(along[-1] + dist(a, b))

    def at(s):
        s %= along[-1]
        i = min(len(path)-1, bisect_right(along, s)-1)
        return path[i].lerp(path[(i+1) % len(path)], (s-along[i]) / (along[i+1]-along[i]))

    def frame(s, half=.55):
        back, front = at(s-half), at(s+half)
        dx, _, dz = back - front
        span = hypot(dx, dz)
        return (back + front) * .5, (dz/span, -dx/span)

    axle = dimension('ScenicTrack', 'CoachAxle')
    lead = dimension('ExcursionTrain', 'Wheelbase')
    rust = (ROOT / 'Server/src/activities.rs').read_text()
    for name, value in [('HALF_BASE', axle), ('CAR_SPACING', dimension('ExcursionTrain', 'CarSpacing'))]:
        server = re.search(r'\b' + name + r'\s*:\s*f32\s*=\s*([\d.]+)', rust)
        assert server and float(server[1]) == value, ('client/server mismatch', name)
    # One stop since 2.34.42: STOPS[1] only marks where the bend begins. The GLB still has the old halt's post.
    for stop, name in ((STOPS[0], 'NOEL EXPRESS'),):
        s = along[stop] - lead
        mid, right = frame(s, axle)
        button = unity(nodes['Express platform button ' + name]['translation'])
        assert dist(right, (1, 0)) < .001 and abs(at(s).y) < .01, name
        assert dist((mid.x - 3.23, at(s).y + 1.14, mid.z), button) < .01, name
        bases = [Vector(b['center']) + Vector((0, b['size'][1]/2, 0))
                 for b in world['colliders'] if b['name'] == 'Call pedestal']
        assert any(dist(button, base) < .001 for base in bases), name
    assert sum(b['name'] == 'Call pedestal' for b in world['colliders']) == 1, 'the old halt still has its post'
    assert not any(b['name'].startswith('Fixture') and 'canopy' in b['name'] and b['center'][2] < -36 for b in world['colliders']), 'the old halt still has its canopy'
    print(f'{len(path)} points, {along[-1]:.3f} m. The boarding platform and its call button aligned.')

    def vertices(node):
        parts = doc['meshes'][node['mesh']]['primitives']
        for index in {part['attributes']['POSITION'] for part in parts}:
            yield from accessor(doc, data, index)

    def extents(name):
        return Vector(max(map(abs, axis)) for axis in zip(*vertices(nodes[name])))

    # Fit a sphere about each actual pivot so the test covers every swing angle.
    bells = []
    scale = dimension('TrainVisuals', 'BellScale')
    for name, node in nodes.items():
        if name.startswith('Crossing bell '):
            radius = max(hypot(*p) for p in vertices(node))
            bells.append((unity(node['translation']), radius * scale))
    assert len(bells) == 3
    roof = dimension('TrainDress', 'Crown') + .05 + .11 + .035/2  # skin and deepest snow
    overhang = dimension('TrainDress', 'HalfLength') + .03
    width = dimension('TrainDress', 'HalfWidth') + .045
    coach_at = unity(nodes['Excursion carriage']['translation'])
    wheels = [unity(nodes[f'Coach wheel {i}']['translation']) for i in range(4)]
    offsets = sorted({round(wheel.x - coach_at.x, 4) for wheel in wheels})
    assert len(offsets) == 2 and all(abs(abs(wheel.z - coach_at.z) - axle) < .001 for wheel in wheels)
    radius = extents('Coach wheel 0').y
    assert all(abs(wheel.y - radius - .171) < .001 for wheel in wheels)
    body = extents('Excursion carriage')
    carriage = (max(width, body.x), max(overhang, body.z))
    boiler = extents('Excursion engine')[::2]
    chassis = extents('Express fitted chassis')[::2]
    rails = list(rail_heads(doc, data, nodes['Frostline rails and sleepers'], path))
    boxes = []
    for b in world['colliders']:
        yaw = radians(b['yaw'])
        boxes.append((Vector(b['center']), Vector(b['size']) * .5, (cos(yaw), -sin(yaw)), b['name']))

    # A lap of one coach covers every carriage. Sample all knots and at most 5 cm apart.
    rail_error, clearance = 0., float('inf')
    overhead = [[float('inf')] * len(bells) for _ in range(2)]
    for i, start in enumerate(path):
        span = along[i+1] - along[i]
        steps = ceil(span / .05)
        nearby = [b for b in boxes if dist(start[::2], b[0][::2]) <= hypot(*b[1][::2]) + span + 5]
        for j in range(steps):
            s = along[i] + j * span / steps
            point = at(s)
            _, right = frame(s)
            mid, coach = frame(s, axle)
            # Each axle follows the rail at its own distance along the line.
            for offset, strip in zip(offsets, rails):
                wheel = point + Vector((right[0] * offset, .171, right[1] * offset))
                rail_error = max(rail_error, wheel_error(wheel, strip, i))
            for k, (pivot, radius) in enumerate(bells):
                dx, _, dz = pivot - mid
                u, v = coach
                if abs(u*dx + v*dz) > width+radius:
                    continue
                # Transform the pivot into the level server deck and the pitched
                # hosted deck. A pitched roof also shifts along the line.
                chord = at(s-axle) - at(s+axle)
                dy, lengthwise = pivot.y - point.y, u*dz - v*dx
                run = hypot(chord.x, chord.z)
                scale = hypot(run, chord.y)
                for gaps, (c, sn) in zip(overhead, [(1., 0.), (run/scale, chord.y/scale)]):
                    if abs(lengthwise*c + dy*sn) <= overhang+radius:
                        gaps[k] = min(gaps[k], dy*c - lengthwise*sn - radius - roof)
            # Bound the wider boiler and longer chassis separately near the line lanterns.
            for box in nearby:
                center, half, _, name = box
                if center.y + half.y <= point.y + .15 or center.y - half.y >= point.y + roof:
                    continue
                space = min(gap(point, right, *boiler, box), gap(point, right, *chassis, box),
                            gap(mid, coach, *carriage, box))
                assert space > 0, (name, center, s, space)
                clearance = min(clearance, space)
    assert rail_error < .01, ('wheel centre off rail', rail_error)
    assert all(.02 < h < float('inf') for row in overhead for h in row), ('bell clearance', overhead)
    print(f'Max coach wheel error {rail_error*1000:.1f} mm, minimum box clearance {clearance:.3f} m, '
          f'minimum bell clearance {min(overhead[0]):.3f} m on the server and {min(overhead[1]):.3f} m hosted.')


if __name__ == '__main__':
    verify_train()
