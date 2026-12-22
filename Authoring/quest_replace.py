"""2.25: two rooms in place of four (exec'd by quest_wing.py, in its namespace).

«Почтовая суматоха» (mailrush) takes the mail room's and the clock workshop's row (x 177..203, the two old slots and the
gap between them knocked into one hall); «Живые весы» (scales) takes the scale room's and the counterweight's column
(z -47..-29, between the two old slots). The old rooms' shells and dressing are still in Map/QuestWing.glb; the client
hides them by name (wing.json `retired`, worked out below from the model file itself). These halls are drawn from
Map/QuestWing3.glb (Authoring/quest_replace_art.py), which reads Authoring/quest/replace_layout.json written here.

Every collision box of both halls is made here (no `shell()`: quest_blender.py must not bake these halls into
QuestWing.glb if it is ever rebuilt).
"""
import struct as _struct

replace_layout = dict(rooms={}, boxes=[], features=[])


def rbox(room_id, name, center, size, material, visible=True):
    """A collision box; drawn by the art script with `material` unless invisible."""
    box(center, size)
    if visible:
        replace_layout['boxes'].append(dict(room=room_id, name=name, center=[round(v, 3) for v in center],
                                            size=[round(v, 3) for v in size], material=material))


def feature(room_id, kind, at, **extra):
    replace_layout['features'].append(dict(room=room_id, kind=kind, at=[round(v, 3) for v in at], **extra))


def hall(room_id, c, w, h, d, floor, wall, openings=()):
    """Floor, ceiling and four walls; `openings` are holes in a wall: (side, a0, a1, y0, y1) with side n/s/e/w and
    a0..a1 along the wall in map coordinates."""
    cx, _, cz = c
    replace_layout['rooms'][room_id] = dict(center=c, size=[w, h, d], floor=floor, wall=wall)
    CEILING[room_id] = h
    rbox(room_id, 'floor', [cx, -0.2, cz], [w + 2 * WALL, 0.4, d + 2 * WALL], floor, visible=False)
    rbox(room_id, 'ceiling', [cx, h + 0.2, cz], [w + 2 * WALL, 0.4, d + 2 * WALL], 'ceiling', visible=False)
    sides = dict(w=(cx - w / 2 - WALL / 2, 'x'), e=(cx + w / 2 + WALL / 2, 'x'), s=(cz - d / 2 - WALL / 2, 'z'), n=(cz + d / 2 + WALL / 2, 'z'))
    for side, (at, axis) in sides.items():
        # Along the wall: z for the east and west walls, x for the north and south ones.
        lo, hi = (cz - d / 2 - WALL, cz + d / 2 + WALL) if axis == 'x' else (cx - w / 2 - WALL, cx + w / 2 + WALL)
        holes = sorted([o for o in openings if o[0] == side], key=lambda o: o[1])
        pieces, start = [], lo
        for _, a0, a1, y0, y1 in holes:
            pieces.append((start, a0, 0, h))
            pieces.append((a0, a1, 0, y0))
            pieces.append((a0, a1, y1, h))
            start = a1
        pieces.append((start, hi, 0, h))
        for a0, a1, y0, y1 in pieces:
            if a1 - a0 < 0.01 or y1 - y0 < 0.01:
                continue
            mid, span = (a0 + a1) / 2, a1 - a0
            centre = [at, (y0 + y1) / 2, mid] if axis == 'x' else [mid, (y0 + y1) / 2, at]
            size = [WALL, y1 - y0, span] if axis == 'x' else [span, y1 - y0, WALL]
            rbox(room_id, 'wall_' + side, centre, size, wall, visible=False)
    replace_layout['rooms'][room_id]['openings'] = [list(o) for o in openings]


# 6+7. «Почтовая суматоха»: the night mail goes out before the express leaves ----------------------------------------
c = [190, 0, -2]; W, H, D = 26, 6, 14
X0, X1, Z0, Z1 = c[0] - W / 2, c[0] + W / 2, c[2] - D / 2, c[2] + D / 2   # 177..203, -9..5
DOOR = (190.6, 194.4)          # the mail wagon's door in the north wall, its sill at the wagon's floor
SILL, LINTEL = 1.0, 2.8
hall('mailrush', c, W, H, D, 'tiles_check', 'panel_blue', openings=[('n', DOOR[0], DOOR[1], SILL, LINTEL)])
# The wagon outside the door: a closed van with its floor at the sill (the night shows through the door).
WZ = (Z1 + WALL, Z1 + WALL + 2.6)
rbox('mailrush', 'wagon_floor', [sum(DOOR) / 2, SILL / 2, sum(WZ) / 2], [DOOR[1] - DOOR[0] + 1.6, SILL, WZ[1] - WZ[0]], 'wagon_floor')
rbox('mailrush', 'wagon_roof', [sum(DOOR) / 2, LINTEL + 0.6, sum(WZ) / 2], [DOOR[1] - DOOR[0] + 1.6, 0.3, WZ[1] - WZ[0]], 'wagon_body', visible=False)
rbox('mailrush', 'wagon_back', [sum(DOOR) / 2, (SILL + LINTEL + 0.6) / 2, WZ[1] + 0.1], [DOOR[1] - DOOR[0] + 1.6, LINTEL + 0.6 - SILL, 0.2], 'wagon_body', visible=False)
for x in (DOOR[0] - 0.9, DOOR[1] + 0.9):
    rbox('mailrush', 'wagon_end', [x, (SILL + LINTEL + 0.6) / 2, sum(WZ) / 2], [0.2, LINTEL + 0.6 - SILL, WZ[1] - WZ[0]], 'wagon_body', visible=False)
wagon = zone(sum(DOOR) / 2, (WZ[0] + WZ[1]) / 2 + 0.1, DOOR[1] - DOOR[0] - 0.2, WZ[1] - WZ[0] - 0.2, SILL, LINTEL)
feature('mailrush', 'wagon', [sum(DOOR) / 2, SILL, Z1], width=DOOR[1] - DOOR[0], height=LINTEL - SILL, depth=WZ[1] - Z1)

# The chute drops onto a belt under the only bright lamp in the hall; the tags are read there and nowhere else.
BELT = (179.0, 184.0, -2.0)
BELT_TOP = 0.9
rbox('mailrush', 'belt', [(BELT[0] + BELT[1]) / 2, BELT_TOP / 2, BELT[2]], [BELT[1] - BELT[0], BELT_TOP, 1.0], 'belt')
for dz in (-0.53, 0.53):
    rbox('mailrush', 'belt_lip', [(BELT[0] + BELT[1]) / 2, BELT_TOP + 0.06, BELT[2] + dz], [BELT[1] - BELT[0], 0.12, 0.06], 'brass')
belt = zone((BELT[0] + BELT[1]) / 2, BELT[2], BELT[1] - BELT[0], 1.0, BELT_TOP - 0.05, BELT_TOP + 0.8)
lamp_zone = zone((BELT[0] + BELT[1]) / 2 + 0.3, BELT[2], BELT[1] - BELT[0] + 1.4, 2.4, BELT_TOP - 0.1, BELT_TOP + 1.2)
chute = [BELT[0] + 0.5, 2.2, BELT[2]]
feature('mailrush', 'chute', [chute[0], H, chute[2]], bottom=chute[1] + 0.2)
# What runs off the end of the belt falls into the return bin and comes down the chute again.
RB = (BELT[1] + 0.1, BELT[1] + 1.3)
for x0, x1, z0, z1 in ((RB[0], RB[0] + 0.06, -2.6, -1.4), (RB[1] - 0.06, RB[1], -2.6, -1.4), (RB[0], RB[1], -2.66, -2.6), (RB[0], RB[1], -1.4, -1.34)):
    rbox('mailrush', 'return_bin', [(x0 + x1) / 2, 0.4, (z0 + z1) / 2], [x1 - x0, 0.8, z1 - z0], 'oak')
overflow = zone((RB[0] + RB[1]) / 2, -2.0, RB[1] - RB[0] - 0.12, 1.08, 0.0, 0.85)
feature('mailrush', 'return_bin', [(RB[0] + RB[1]) / 2, 0, -2.0])
feature('mailrush', 'reading_lamp', [(BELT[0] + BELT[1]) / 2, 3.1, BELT[2]])
lights.append(dict(room='mailrush', position=[(BELT[0] + BELT[1]) / 2, 3.0, BELT[2]], power=1.4, color=(1.0, 0.82, 0.55)))

# The stamp desk on the south wall: a weighing pad that is also the stamp's anvil, the hour dial (back, on) and the
# stamp. The night's orders are pinned behind it, readable at the desk only.
DESK = (187.5, -7.9)
rbox('mailrush', 'desk', [DESK[0], 0.475, DESK[1]], [2.8, 0.95, 1.0], 'oak_desk')
pad = zone(DESK[0] - 0.55, DESK[1] - 0.05, 0.8, 0.8, 0.93, 1.7)
desk_buttons = [[DESK[0] + 0.55, 1.02, DESK[1] + 0.3], [DESK[0] + 0.95, 1.02, DESK[1] + 0.3], [DESK[0] + 0.75, 1.02, DESK[1] - 0.15]]
notice = [DESK[0], 1.95, Z0 + 0.06, 0]
feature('mailrush', 'desk', [DESK[0], 0.95, DESK[1]])
lights.append(dict(room='mailrush', position=[DESK[0], 2.6, DESK[1] + 0.4], power=0.6, color=(1.0, 0.8, 0.55)))

# The gallery along the east wall: four district pigeonholes on its edge, open to the hall, a rail between them.
GX = 199.0
G_TOP = 2.6
rbox('mailrush', 'gallery', [(GX + X1) / 2, G_TOP - 0.15, c[2]], [X1 - GX, 0.3, D], 'oak_beam')
BOX_Z = [-6.6, -3.2, 0.2, 3.6]
boxes = []
for z in BOX_Z:
    # A pigeonhole: a low lip toward the hall, a high back, two sides; open at the top.
    rbox('mailrush', 'hole_lip', [GX + 0.06, G_TOP + 0.15, z], [0.12, 0.3, 1.2], 'brass')
    rbox('mailrush', 'hole_back', [GX + 0.95, G_TOP + 0.6, z], [0.1, 1.2, 1.2], 'pigeon_oak')
    for dz in (-0.62, 0.62):
        rbox('mailrush', 'hole_side', [GX + 0.5, G_TOP + 0.45, z + dz], [1.0, 0.9, 0.06], 'pigeon_oak')
    boxes.append(zone(GX + 0.5, z, 0.8, 1.14, G_TOP - 0.05, G_TOP + 1.0))
    feature('mailrush', 'pigeonhole', [GX + 0.5, G_TOP, z])
# The rail between and beyond the pigeonholes.
# (Open where the stairs come up, along the south wall.)
edges = [Z0 + 1.45] + [e for z in BOX_Z for e in (z - 0.65, z + 0.65)] + [Z1]
for z0, z1 in zip(edges[0::2], edges[1::2]):
    if z1 - z0 > 0.05:
        rbox('mailrush', 'rail', [GX + 0.05, G_TOP + 0.5, (z0 + z1) / 2], [0.1, 1.0, z1 - z0], 'rail')
gallery_m = zone((GX + X1) / 2, c[2], X1 - GX, D, G_TOP - 0.1, G_TOP + 2.2)
# Stairs up along the south wall, from x 192.5 to the gallery.
STEPS, RUN = 22, 0.3
RISE = G_TOP / STEPS   # a step a walking robot takes without a hop (the capsule rides over ~0.12 m)
for i in range(STEPS):
    x0 = GX - STEPS * RUN + i * RUN
    rbox('mailrush', 'stair', [(x0 + GX) / 2, RISE * (i + 1) / 2, Z0 + 0.7], [GX - x0, RISE * (i + 1), 1.4], 'oak_stair')
# The station clock hangs from the ceiling facing the gallery: from the belt and the desk one sees its back.
clock = [193.6, 4.3, c[2], 90]
feature('mailrush', 'clock', clock[:3], yaw=clock[3])
lights.append(dict(room='mailrush', position=[195.0, 4.6, c[2] - 3.0], power=0.55, color=(0.75, 0.82, 1.0)))
lights.append(dict(room='mailrush', position=[201.0, 4.4, c[2] + 1.0], power=0.7, color=(1.0, 0.78, 0.52)))

# The gallery columns, sorting shelves and stacks are part of the baked
# room in quest_replace_art.py. Keep the delivery opening clear above its sill.
for k in range(6):
    box([GX + .15, 1.2, Z0 + .3 + k*(D-.6)/5], [.14, 2.4, .14])
for k in range(3):
    box([X0+.25, 1.66, Z1-2.6-k*1.6], [.5, 1.55, 1.5])
for x, z in ((X0+1, Z0+1), (X0+1.7, Z0+.8), (X0+1.3, Z0+1.6),
             (c[0]+3, Z1-.7), (c[0]+3.8, Z1-.6), (X1-4.6, Z0+.7)):
    box([x, .32, z], [.59, .64, .55])
box([c[0]-2, .59, Z1-.8], [.82, 1.18, .34])

# The mail: parcels wait on the roof (out of sight, nowhere to fall) until the chute lets them down one by one.
MAIL = [('mail_letters', dict(type='box', size=[0.34, 0.12, 0.24]), 0.4, 7),
        ('mail_box', dict(type='box', size=[0.42, 0.3, 0.32]), 0.9, 5),
        ('mail_fragile', dict(type='box', size=[0.36, 0.36, 0.36]), 0.7, 2),
        ('mail_round', dict(type='sphere', radius=0.2), 0.6, 2),
        ('mail_sack', dict(type='box', size=[0.62, 0.48, 0.46]), 5.2, 2)]
mail_props, n = [], 0
for kind, shape, mass, count in MAIL:
    for _ in range(count):
        half = shape['size'][1] / 2 if shape['type'] == 'box' else shape['radius']
        mail_props.append(prop(kind, shape, mass, [X0 + 1.5 + (n % 8) * 1.4, H + 0.4 + half + 0.01, Z0 + 2.0 + (n // 8) * 2.5],
                               friction=0.7, restitution=0.05))
        n += 1
room('mailrush', 'Почтовая суматоха', c, [W, H, D], [X0 + 0.08, 2.6, c[2] + 3.0, 90],
     [[181.5, 0.9, -3.4], [201.4, G_TOP + 0.9, -1.4], [DESK[0], 0.9, DESK[1] + 1.3], [194.0, 0.9, 2.0]], 220, 90,
     'Бирки видны только под лампой у ленты — читайте вслух. Ячейки районов на галерее, транзит и мешки — в вагон. '
     'Заказное сначала штампуют на столе (час — по вокзальным часам). Хрупкое не бросать.',
     dict(type='mailrush', chute=chute, belt=belt, lamp=lamp_zone, overflow=overflow, boxes=boxes, wagon=wagon, pad=pad,
          buttons=desk_buttons, gallery=gallery_m, clock=clock, notice=notice), mail_props)

# 3+15. «Живые весы»: the team and the weights are what the balance weighs ------------------------------------------
c = [200, 0, -38]; W, H, D = 20, 8, 18
X0, X1, Z0, Z1 = c[0] - W / 2, c[0] + W / 2, c[2] - D / 2, c[2] + D / 2   # 190..210, -47..-29
hall('scales', c, W, H, D, 'flagstone', 'brick_white')
PIVOT = [c[0], 6.2, -36.5]
ARM = 5.0
PAN = 3.0
REST = 0.35          # pan top at level; the beam moves it up to 0.3 either way
rbox('scales', 'column', [PIVOT[0], 3.1, PIVOT[2]], [0.7, 6.2, 0.7], 'cast_iron')
feature('scales', 'balance', PIVOT, arm=ARM, pan=PAN, rest=REST)
pans = [[PIVOT[0] - ARM, REST, PIVOT[2]], [PIVOT[0] + ARM, REST, PIVOT[2]]]
# The reader's gallery on the south wall: the gauge stands on its rail, its face to the gallery.
G_TOP, GZ = 3.0, -44.5
rbox('scales', 'gallery', [c[0], G_TOP - 0.15, (Z0 + GZ) / 2], [W, 0.3, GZ - Z0], 'oak_beam')
rbox('scales', 'rail', [c[0] + 0.7, G_TOP + 0.5, GZ - 0.05], [W - 1.4, 1.0, 0.1], 'rail')
gauge = [c[0], G_TOP + 1.25, GZ - 0.25, 180]
feature('scales', 'gauge', gauge[:3], yaw=gauge[3])
gallery_s = zone(c[0], (Z0 + GZ) / 2, W, GZ - Z0, G_TOP - 0.1, G_TOP + 2.4)
# Stairs along the west wall, from z -34.3 up to the gallery.
STEPS, RUN = 25, 0.3
RISE = G_TOP / STEPS
for i in range(STEPS):
    z1 = GZ + STEPS * RUN - i * RUN
    rbox('scales', 'stair', [X0 + 0.7, RISE * (i + 1) / 2, (z1 + GZ) / 2], [1.4, RISE * (i + 1), z1 - GZ], 'oak_stair')
# The goal sign over the north wall, and the portcullis the last stage lifts.
feature('scales', 'gate', [c[0], 0, Z1 - 0.1], width=3.0, height=3.2)
lights.append(dict(room='scales', position=[c[0], 6.8, PIVOT[2] + 2.0], power=1.2, color=(1.0, 0.8, 0.55)))
lights.append(dict(room='scales', position=[c[0], G_TOP + 2.2, GZ - 1.2], power=0.6, color=(1.0, 0.82, 0.58)))
lights.append(dict(room='scales', position=[c[0] - 6.0, 4.2, -31.0], power=0.5, color=(0.8, 0.85, 1.0)))
# Only the solid parts of the gallery and gate frame. The pans and the
# animated gate must keep their full travel.
for k in range(7):
    box([X0+1.5+k*(W-3)/6, (G_TOP-.15)/2, GZ-.15], [.16, G_TOP-.15, .16])
for dx in (-1.75, 1.75):
    box([c[0]-3.5+dx, 1.8, Z1-.25], [.5, 3.6, .5])
for dx, dz in ((1, 3.2), (1.7, 3), (1.3, 3.8), (.9, 4.4)):
    box([X1-dx, .34, Z0+dz], [.62, .68, .56])
box([PIVOT[0], .15, PIVOT[2]], [1.6, .3, 1.6])
box([PIVOT[0], .4, PIVOT[2]], [1.2, .2, 1.2])
# Rack position and span after RoomDetail.FitRack moves the baked plinth.
box([192.35, .29, Z1-.35], [3.82, .58, .5])

# The pans are the room's first two props: blocks rising out of their wells, moved by the server (kinematic). The
# weights are cast-iron blocks of one size; what each weighs is marked on it (hard: drawn and hidden).
scale_props = [prop('scale_pan', dict(type='box', size=[PAN, 0.9, PAN]), 200.0, [p[0], REST - 0.45, p[2]], pushable=False, friction=0.9, restitution=0.0)
               for p in pans]
WEIGHTS = [10, 10, 20, 20, 30, 50]
for i, kg in enumerate(WEIGHTS):
    scale_props.append(prop('scale_weight', dict(type='box', size=[0.34, 0.3, 0.34]), round(0.5 + kg * 0.04, 2),
                            [c[0] - 5.0 + i * 2.0, 0.15, Z1 - 1.0], friction=0.8, restitution=0.02))
room('scales', 'Живые весы', c, [W, H, D], [c[0] - 4.0, 4.2, Z1 - 0.08, 180],
     [[c[0], G_TOP + 0.9, Z0 + 1.2], [c[0] - 3.0, 0.9, -31.6], [c[0] + 3.0, 0.9, -31.6], [c[0], 0.9, -31.2]], 270, 80,
     'Робот весит 60 кг. Встаньте на чаши сами и поставьте гири так, чтобы стрелка встала на отметку. '
     'Стрелку видно только с галереи: читающий говорит «легче», «тяжелее», «замри».',
     dict(type='scales', pans=pans, size=PAN, gallery=gallery_s, gauge=gauge, pivot=PIVOT, weights=WEIGHTS), scale_props)

# The old rooms' pieces in Map/QuestWing.glb, hidden by the client: their shells and whatever stands inside them.
_RETIRED = {'mail': (175, -4, 185, 4), 'workshop': (196, -4, 204, 4), 'scale': (196, -29, 204, -21), 'plates': (195, -56, 205, -48)}
retired = []
_glb = ROOT / 'Map/QuestWing.glb'
if _glb.exists():
    with open(_glb, 'rb') as _f:
        _f.read(12)
        _len, _ = _struct.unpack('<II', _f.read(8))
        _doc = json.loads(_f.read(_len))
    for _node in _doc['nodes']:
        _name = _node.get('name', '')
        _t = _node.get('translation')  # (the model's z is the map's mirrored: StaticGltf flips it back)
        if _name in ('Room.' + r for r in _RETIRED):
            retired.append(_name)
        elif _t and not _name.startswith('Prop.') and any(x0 - 0.05 <= _t[0] <= x1 + 0.05 and z0 - 0.05 <= -_t[2] <= z1 + 0.05 for x0, z0, x1, z1 in _RETIRED.values()):
            retired.append(_name)
(ROOT / 'Authoring/quest').mkdir(exist_ok=True)
(ROOT / 'Authoring/quest/replace_layout.json').write_text(json.dumps(replace_layout, ensure_ascii=False, indent=1) + '\n')
