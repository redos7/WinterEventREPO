"""Geometry lint of the quest wing as exported: python3 Authoring/quest_lint.py

Reads Map/QuestWing*.glb (what the client draws), Authoring/quest/layout.json
and Server/data/quest.json (what the server collides and judges) and reports
models that stick through walls, float, run into each other, cover a board, a
button or a spawn point, are drawn where nothing collides (or the reverse),
and how full each room is.
"""
import json, math, pathlib, struct, sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
layout = json.loads((ROOT / 'Authoring/quest/layout.json').read_text())
quest = json.loads((ROOT / 'Server/data/quest.json').read_text())
detail = json.loads((ROOT / 'Mod/Venue/rooms.json').read_text())
fits = detail['fit']
shells = {s['room']: s for s in layout['shells']}
shells.update(json.loads((ROOT/'Authoring/quest/replace_layout.json').read_text())['rooms'])
retired = set(json.loads((ROOT/'Mod/Quest/wing.json').read_text())['retired'])


def rotate(q, v):
    x, y, z, w = q
    ux, uy, uz = y * v[2] - z * v[1], z * v[0] - x * v[2], x * v[1] - y * v[0]
    uux, uuy, uuz = y * uz - z * uy, z * ux - x * uz, x * uy - y * ux
    return [v[0] + 2 * (w * ux + uux), v[1] + 2 * (w * uy + uuy), v[2] + 2 * (w * uz + uuz)]


def nodes(path):
    f = path.open('rb'); f.read(12); n = struct.unpack('<I', f.read(4))[0]; f.read(4)
    d = json.loads(f.read(n))
    for node in d['nodes']:
        if 'mesh' not in node:
            continue
        if path.name == 'QuestWing.glb' and node['name'] in retired:
            continue
        mesh = d['meshes'][node['mesh']]
        fit = fits.get(node.get('name'), [0, 0, 0, 1, 1, 1])
        lo = [math.inf] * 3; hi = [-math.inf] * 3
        for prim in mesh['primitives']:
            a = d['accessors'][prim['attributes']['POSITION']]
            t, r, s = node.get('translation', [0, 0, 0]), node.get('rotation', [0, 0, 0, 1]), node.get('scale', [1, 1, 1])
            s = [v * k for v, k in zip(s, fit[3:])]
            for cx in (a['min'][0], a['max'][0]):
                for cy in (a['min'][1], a['max'][1]):
                    for cz in (a['min'][2], a['max'][2]):
                        p = rotate(r, [cx * s[0], cy * s[1], cz * s[2]])
                        p = [p[0] + t[0], p[1] + t[1], -(p[2] + t[2])]  # the game mirrors z
                        lo = [min(lo[i], p[i]) for i in range(3)]; hi = [max(hi[i], p[i]) for i in range(3)]
        yield node.get('name', ''), mesh['name'], [lo[i]+fit[i] for i in range(3)], [hi[i]+fit[i] for i in range(3)], s


def room_of(lo, hi):
    c = [(lo[i] + hi[i]) / 2 for i in range(3)]
    for name, s in shells.items():
        if abs(c[0] - s['center'][0]) <= s['size'][0] / 2 + 0.5 and abs(c[2] - s['center'][2]) <= s['size'][2] / 2 + 0.5:
            return name
    return None


items = []
if '--layout' in sys.argv:
    # Before any baking: the same checks on what quest_wing.py has just laid out.
    sizes = json.loads((ROOT / 'Authoring/quest/assets.json').read_text())
    for d in layout['dressing']:
        m = sizes[d['asset']]
        k = d['height'] / m['height'] if d.get('height') else d['width'] / max(m['width'], m['depth'])
        w, h, depth = m['width'] * k, m['height'] * k, m['depth'] * k
        turn = round(abs(d['yaw'])) % 180
        if turn == 90:
            w, depth = depth, w
        elif turn:
            w = depth = (w * w + depth * depth) ** 0.5 * 0.8
        x, y, z = d['position']
        if d.get('hang'):
            y -= h
        items.append(dict(asset=d['asset'], lo=[x - w / 2, y, z - depth / 2], hi=[x + w / 2, y + h, z + depth / 2], scale=[k] * 3, room=d['room'], file='layout'))
else:
    for path in sorted((ROOT / 'Map').glob('QuestWing*.glb')):
        for name, mesh, lo, hi, scale in nodes(path):
            if mesh.startswith('Asset.') and not name.startswith('Prop.'):
                items.append(dict(asset=mesh[6:].split('.')[0], lo=lo, hi=hi, scale=scale, room=room_of(lo, hi), file=path.name))

WALL_HUNG = {'speaking_horn', 'sled', 'notice_board', 'gilded_frame', 'wall_gauge', 'clock_face', 'pendant_lamp', 'persian_rug', 'landscape_painting', 'railway_map', 'tool_rack', 'step_ladder', 'brass_gear'}
LEAFY = {'potted_palm'}  # collides with its pot; the fronds are air
PICTURES = {'landscape_painting', 'gilded_frame', 'railway_map', 'notice_board', 'clock_face', 'fish_board'}
problems = []
def say(room, text):
    problems.append((room or '?', text))

by_room = {}
for it in items:
    by_room.setdefault(it['room'], []).append(it)

colliders = quest['colliders']
PROP_BASE = min((i for r in quest['rooms'] for i in r.get('props', [])), default=0)
def collider_boxes(room):
    s = shells[room]
    out = []
    for c in colliders:
        if abs(c['center'][0] - s['center'][0]) < s['size'][0] / 2 - 0.05 and abs(c['center'][2] - s['center'][2]) < s['size'][2] / 2 - 0.05 and 0 < c['center'][1] < s['size'][1]:
            w, h, d = c['size']
            if round(abs(c.get('yaw', 0))) % 180 == 90:
                w, d = d, w
            out.append(([c['center'][0] - w / 2, c['center'][1] - h / 2, c['center'][2] - d / 2], [c['center'][0] + w / 2, c['center'][1] + h / 2, c['center'][2] + d / 2]))
    return out

def overlap(a_lo, a_hi, b_lo, b_hi):
    return [min(a_hi[i], b_hi[i]) - max(a_lo[i], b_lo[i]) for i in range(3)]

report = []
for room, s in shells.items():
    here = by_room.get(room, [])
    c, (w, h, d) = s['center'], s['size']
    solids = [x for x in layout['solids'] if x['room'] == room]
    solid_boxes = [([x['center'][i] - x['size'][i] / 2 for i in range(3)], [x['center'][i] + x['size'][i] / 2 for i in range(3)]) for x in solids]
    boxes = collider_boxes(room)
    footprint = 0.0
    for it in here:
        lo, hi, a = it['lo'], it['hi'], it['asset']
        size = [hi[i] - lo[i] for i in range(3)]
        # through a wall, the floor or the ceiling
        out = max(c[0] - w / 2 - lo[0], hi[0] - (c[0] + w / 2), c[2] - d / 2 - lo[2], hi[2] - (c[2] + d / 2))
        if out > (0.45 if a in LEAFY else 0.04):
            say(room, f'{a} goes {out:.2f} m through a wall')
        if lo[1] < -0.04 and a != 'persian_rug':
            say(room, f'{a} sinks {-lo[1]:.2f} m into the floor')
        if hi[1] > h + 0.04:
            say(room, f'{a} goes {hi[1] - h:.2f} m through the ceiling')
        # floating: not on the floor, not on a wall, not hanging, not resting on anything
        if a not in WALL_HUNG and lo[1] > 0.06:
            rests = False
            for b_lo, b_hi in solid_boxes + boxes + [(o['lo'], o['hi']) for o in here if o is not it]:
                o = overlap(lo, hi, b_lo, b_hi)
                if o[0] > 0.02 and o[2] > 0.02 and abs(lo[1] - b_hi[1]) < 0.08:
                    rests = True
            if not rests:
                say(room, f'{a} floats {lo[1]:.2f} m above the floor with nothing under it at ({lo[0]:.1f}, {lo[2]:.1f})')
        if a in WALL_HUNG and a not in ('pendant_lamp', 'persian_rug'):
            gap = min(lo[0] - (c[0] - w / 2), (c[0] + w / 2) - hi[0], lo[2] - (c[2] - d / 2), (c[2] + d / 2) - hi[2])
            # The speaking tube and gauge are mounted on the interior vault wall.
            for bottom, top in solid_boxes:
                if top[1]-bottom[1] >= h-.01 and min(overlap(lo,hi,bottom,top)[1:]) > 0:
                    gap = min(gap, max(lo[0]-top[0], bottom[0]-hi[0]))
            # A mounting block can bridge the gap from a side wall across a pilaster.
            for part in detail['rooms'].get(room, []):
                if len(part) != 7 or gap <= .12:
                    continue
                _, x, y, z, width, height, depth = part
                if abs(x-c[0])+width/2 < w/2-.002:
                    continue
                if min(hi[1], y+height/2) > max(lo[1], y-height/2) and min(hi[2], z+depth/2) > max(lo[2], z-depth/2):
                    gap = min(gap, max(lo[0]-x-width/2, x-width/2-hi[0]))
            if gap > 0.12:
                say(room, f'{a} hangs {gap:.2f} m off any wall')
        if a not in WALL_HUNG:
            footprint += size[0] * size[2]
            # drawn where nothing collides
            if size[1] > 0.5 and size[0] * size[2] > 0.15 and a not in LEAFY:
                covered = 0.0
                for b_lo, b_hi in boxes:
                    o = overlap(lo, hi, b_lo, b_hi)
                    if o[0] > 0 and o[2] > 0 and o[1] > 0:
                        covered = max(covered, o[0] * o[2] / (size[0] * size[2]))
                if covered < 0.35:
                    say(room, f'{a} at ({(lo[0] + hi[0]) / 2:.1f}, {(lo[2] + hi[2]) / 2:.1f}) is {size[0]:.1f}x{size[1]:.1f}x{size[2]:.1f} m but only {covered * 100:.0f}% of it collides (players walk through it)')
    # models run into each other
    for i, a in enumerate(here):
        for b in here[i + 1:]:
            if a['asset'] in WALL_HUNG or b['asset'] in WALL_HUNG:
                continue
            o = overlap(a['lo'], a['hi'], b['lo'], b['hi'])
            if min(o) > 0.12:
                small = min((a['hi'][0] - a['lo'][0]) * (a['hi'][2] - a['lo'][2]), (b['hi'][0] - b['lo'][0]) * (b['hi'][2] - b['lo'][2]))
                if o[0] * o[2] > 0.25 * small:
                    say(room, f"{a['asset']} and {b['asset']} run into each other ({o[0]:.2f}x{o[1]:.2f}x{o[2]:.2f} m shared) at ({max(a['lo'][0], b['lo'][0]):.1f}, {max(a['lo'][2], b['lo'][2]):.1f})")
    # spawn points, buttons and the board must be clear
    q = next((r for r in quest['rooms'] if r['id'] == room), None)
    if q:
        for sp in q['spawns']:
            for it in here:
                if it['asset'] in WALL_HUNG:
                    continue
                if it['lo'][0] - 0.3 < sp[0] < it['hi'][0] + 0.3 and it['lo'][2] - 0.3 < sp[2] < it['hi'][2] + 0.3 and it['lo'][1] < sp[1] + 0.85 and it['hi'][1] > sp[1] - 0.85:
                    say(room, f"a team member is set down inside {it['asset']} at ({sp[0]:.1f}, {sp[2]:.1f})")
        bx, by, bz, yaw = q['board']
        nx, nz = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))
        for it in here:
            if it['asset'] in ('notice_board', 'pendant_lamp', 'persian_rug'):
                continue
            # anything within 1.2 m in front of the board that stands higher than its lower edge hides it
            cx, cz = (it['lo'][0] + it['hi'][0]) / 2, (it['lo'][2] + it['hi'][2]) / 2
            ahead = (cx - bx) * nx + (cz - bz) * nz
            side = abs((cx - bx) * nz - (cz - bz) * nx) - max(it['hi'][0] - it['lo'][0], it['hi'][2] - it['lo'][2]) / 2
            if 0 < ahead < 1.2 and side < 0.9 and it['hi'][1] > by - 0.45:
                say(room, f"{it['asset']} stands in front of the board ({ahead:.1f} m ahead, top at {it['hi'][1]:.1f} m)")
    if q:
        props = json.loads((ROOT / 'Server/data/quest_props.json').read_text())
        for index in q.get('props', []):
            pr = props[index - PROP_BASE]
            px, py, pz = pr['position']
            r = max(pr['shape'].get('size', [0.4, 0.4, 0.4])[0], pr['shape'].get('size', [0.4, 0.4, 0.4])[2]) / 2 if pr['shape']['type'] == 'box' else pr['shape'].get('radius', 0.2)
            # Use the actual vertical half extent. A scarf lying flush on a
            # bench used to be treated as a solid sixty centimetres tall.
            shape = pr['shape']
            half = shape['size'][1]/2 if shape['type']=='box' else shape.get('half_height', shape.get('radius', .3))
            for it in here:
                if it['asset'] in WALL_HUNG | LEAFY:
                    continue
                if it['lo'][0] - r < px < it['hi'][0] + r and it['lo'][2] - r < pz < it['hi'][2] + r and it['lo'][1] < py + half - .005 and it['hi'][1] > py - half + .005:
                    say(room, f"{pr['kind']} starts inside {it['asset']} at ({px:.1f}, {pz:.1f})")
        points = []
        pz_ = q['puzzle']
        for key in ('buttons', 'valves', 'drawers', 'mirrors', 'bells', 'tiles'):
            points += pz_.get(key, [])
        for key in ('button', 'lever'):
            if key in pz_:
                points.append(pz_[key])
        for pt in points:
            for it in here:
                if it['asset'] in WALL_HUNG | {'button_pedestal', 'valve_stand', 'mirror_stand', 'bell_frame', 'gilded_frame', 'wine_rack', 'oak_keg', 'lever_stand'}:
                    continue
                if it['lo'][0] - 0.25 < pt[0] < it['hi'][0] + 0.25 and it['lo'][2] - 0.25 < pt[2] < it['hi'][2] + 0.25 and it['lo'][1] < pt[1] < it['hi'][1] + 0.2:
                    say(room, f"{it['asset']} covers something to press at ({pt[0]:.1f}, {pt[1]:.1f}, {pt[2]:.1f})")
        for zone in pz_.get('bins', []) + pz_.get('plates', []) + pz_.get('targets', []) + ([pz_['zone']] if 'zone' in pz_ else []):
            for it in here:
                if it['asset'] in WALL_HUNG | LEAFY | {'mail_bin', 'persian_rug'}:
                    continue
                o = overlap(it['lo'], it['hi'], zone['min'], [zone['max'][0], max(zone['max'][1], 0.5), zone['max'][2]])
                if o[0] > 0.05 and o[2] > 0.05 and it['lo'][1] < zone['max'][1]:
                    say(room, f"{it['asset']} stands {o[0]:.2f}x{o[2]:.2f} m inside a zone the puzzle judges at ({zone['min'][0]:.1f}, {zone['min'][2]:.1f})")
    # pictures: nothing stands before them, nothing hangs across them, no pilaster runs through them
    x0, x1, z0, z1 = c[0] - w / 2, c[0] + w / 2, c[2] - d / 2, c[2] + d / 2
    board = next((b['board'] for b in layout['boards'] if b['room'] == room), None)
    for it in here:
        if it['asset'] not in PICTURES:
            continue
        lo, hi = it['lo'], it['hi']
        gaps = {'west': lo[0] - x0, 'east': x1 - hi[0], 'south': lo[2] - z0, 'north': z1 - hi[2]}
        wall = min(gaps, key=gaps.get)
        along = 2 if wall in ('west', 'east') else 0          # the axis the picture is wide in
        across = 0 if along == 2 else 2
        area = max(0.01, (hi[along] - lo[along]) * (hi[1] - lo[1]))
        where = f"{it['asset']} on the {wall} wall at ({(lo[0] + hi[0]) / 2:.1f}, {(lo[1] + hi[1]) / 2:.1f}, {(lo[2] + hi[2]) / 2:.1f})"
        # the space a viewer looks through: from the picture a metre and a half into the room
        v_lo, v_hi = list(lo), list(hi)
        if wall in ('west', 'south'):
            v_hi[across] = lo[across] + 1.5 + (hi[across] - lo[across])
        else:
            v_lo[across] = hi[across] - 1.5 - (hi[across] - lo[across])
        for other in here:
            if other is it or other['asset'] in ('persian_rug',):
                continue
            o = overlap(v_lo, v_hi, other['lo'], other['hi'])
            if min(o) <= 0.02:
                continue
            hidden = o[along] * o[1] / area
            touching = min(overlap(lo, hi, other['lo'], other['hi'])) > 0.01
            if hidden > 0.03 or touching:
                say(room, f"{where}: {other['asset']} {'runs into it and ' if touching else ''}hides {hidden * 100:.0f}% of it (top at {other['hi'][1]:.2f} m, picture from {lo[1]:.2f} to {hi[1]:.2f})")
        for b_lo, b_hi in solid_boxes:
            o = overlap(v_lo, v_hi, b_lo, b_hi)
            if min(o) > 0.02 and o[along] * o[1] / area > 0.03:
                say(room, f"{where}: a wall or pane of the room stands before {o[along] * o[1] / area * 100:.0f}% of it")
        # what the room's own shell puts on that wall (Authoring/quest_blender.py): pilasters, the dado rail, the beams
        if wall in ('west', 'east') and '--pilasters' in sys.argv:
            # (The builder leaves out a pilaster where a picture hangs since 2.16; --pilasters shows which those are.)
            n = max(1, round(d / 2.8))
            for i in range(1, n):
                pz = z0 + d * i / n
                if lo[2] - 0.09 < pz < hi[2] + 0.09:
                    say(room, f"{where}: a pilaster of the wall would run through it at z {pz:.2f} (the picture spans {lo[2]:.2f} to {hi[2]:.2f})")
        if min(lo[0] - x0, x1 - hi[0]) < 0.16 and min(lo[2] - z0, z1 - hi[2]) < 0.16:
            say(room, f"{where}: it runs into the corner pilaster")
        if hi[1] > h - 0.22:
            say(room, f"{where}: its top ({hi[1]:.2f} m) is among the ceiling beams ({h - 0.22:.2f} m)")
        if board and it['asset'] != 'notice_board':
            bx, by, bz, _ = board
            if abs((lo[along] + hi[along]) / 2 - (bz if along == 2 else bx)) < (hi[along] - lo[along]) / 2 + 1.15 and abs((lo[across] + hi[across]) / 2 - (bx if along == 2 else bz)) < 0.6 and lo[1] < by + 0.65 and hi[1] > by - 0.65:
                say(room, f"{where}: the room's own board (at {bx:.1f}, {by:.1f}, {bz:.1f}) is drawn across it")
    lamps = [l for l in layout['lights'] if l['room'] == room]
    report.append((room, w * d, len(here), len([i for i in here if i['asset'] not in WALL_HUNG]), footprint / (w * d) * 100, len(lamps), len({i['asset'] for i in here})))

# one model, very different sizes
sizes = {}
for it in items:
    sizes.setdefault((it['file'],it['asset']), []).append(it['scale'][0])
for (source, a), v in sorted(sizes.items()):
    if max(v) / min(v) > 1.6:
        say('*', f'{a} is used at scales {min(v):.2f} to {max(v):.2f}')

if '--layout' not in sys.argv:
    # Every model the client fits onto a physics prop (the names in Mod/NativeProps.cs) has to be in the bake:
    # one left out ships that prop as a plain grey shape.
    import re
    wanted = set(re.findall(r'\{"[a-z_0-9]+",\("([a-z_]+)",', (ROOT / 'Mod/NativeProps.cs').read_text()))
    baked = {name[5:] for path in sorted((ROOT / 'Map').glob('QuestWing*.glb')) for name, *_ in nodes(path) if name.startswith('Prop.')}
    for missing in sorted(wanted - baked):
        say('*', f'prop model {missing} is not in the bake (quest_blender.py --props)')
    if not wanted:
        say('*', 'no prop models are named in Mod/NativeProps.cs: this check reads nothing')

print('room            floor m2  models  standing  floor covered  lamps  kinds')
for room, area, n, standing, cover, lamps, kinds in report:
    print(f'{room:14} {area:8.0f} {n:7} {standing:9} {cover:12.0f}% {lamps:6} {kinds:6}')
print()
for room, text in problems:
    print(f'{room:12} {text}')
print(f'\n{len(items)} placed models, {len(problems)} findings')
