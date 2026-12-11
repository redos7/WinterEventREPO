"""The quest wing, described once.

Writes what the server needs (collision boxes, rooms, zones, buttons, room
props) and what the Blender build needs (shells, solids, dressing, lights):

    python3 Authoring/quest_wing.py
      -> Server/data/quest.json, Server/data/quest_props.json
      -> Authoring/quest/layout.json, Mod/Quest/wing.json
    python3 Server/export_map.py . --props-only      (merges both into cabaret.json)
    blender -b -P Authoring/quest_blender.py         (builds Map/QuestWing.glb)

Coordinates are map-local metres like the rest of the map; +y is up. The wing
sits far east of the estate (the estate ends at x = 49) and nothing connects
them: rooms are sealed boxes that players are teleported into.
"""
import json, pathlib

ROOT = pathlib.Path(__file__).resolve().parents[1]
WALL = 0.3
BOUNDS = [150, -85, 290, 25]  # 2.25: x to 290 for the rooms of quest_newrooms.py
colliders, rooms, props, shells, solids, dressing, lights = [], [], [], [], [], [], []


dims = []


def box(center, size, yaw=0.0):
    colliders.append(dict(center=[round(v, 3) for v in center], size=[round(v, 3) for v in size], yaw=yaw))


def solid(name, center, size, material, room):
    """A visible block that is also a collision box."""
    box(center, size)
    solids.append(dict(name=name, room=room, center=center, size=size, material=material))


def shell(room, c, w, h, d, style, floor=True):
    cx, _, cz = c
    if floor:
        box([cx, -0.2, cz], [w + 2 * WALL, 0.4, d + 2 * WALL])
    box([cx, h + 0.2, cz], [w + 2 * WALL, 0.4, d + 2 * WALL])
    box([cx - w / 2 - WALL / 2, h / 2, cz], [WALL, h, d + 2 * WALL])
    box([cx + w / 2 + WALL / 2, h / 2, cz], [WALL, h, d + 2 * WALL])
    box([cx, h / 2, cz - d / 2 - WALL / 2], [w + 2 * WALL, h, WALL])
    box([cx, h / 2, cz + d / 2 + WALL / 2], [w + 2 * WALL, h, WALL])
    shells.append(dict(room=room, center=[cx, 0, cz], size=[w, h, d], has_floor=floor, **style))
    CEILING[room] = h


def prop(kind, shape, mass, position, **extra):
    props.append(dict(kind=kind, shape=shape, mass=mass, position=[round(v, 3) for v in position], **extra))
    return len(props) - 1


CEILING = {}


SIZES = json.loads((ROOT / 'Authoring/quest/assets.json').read_text())  # written by quest_assets.py


def extent(asset, height=None, width=None):
    """Width, height and depth of a model as placed (quest_blender.py scales it the same way)."""
    m = SIZES[asset]
    k = height / m['height'] if height else width / max(m['width'], m['depth'])
    return m['width'] * k, m['height'] * k, m['depth'] * k


def place(asset, room, position, yaw=0.0, height=None, width=None, solid=None, hang=False):
    """Dressing: a generated model standing at `position` (or hanging from it), scaled to a
    height or width. `solid=True` makes it a collision box as large as the model stands;
    `solid=(w, d[, h])` gives the footprint by hand (a plant collides with its pot, not its leaves)."""
    dressing.append(dict(asset=asset, room=room, position=position, yaw=yaw, height=height, width=width, hang=hang))
    mw, mh, md = extent(asset, height, width)
    if not hang and position[1] + mh > CEILING[room] + 0.01:
        raise SystemExit(f'{asset} in {room} is {position[1] + mh:.2f} m tall under a {CEILING[room]} m ceiling')
    if solid is True:
        # A little inside the silhouette: nobody should stop against air.
        solid = (max(mw * 0.9, 0.3), max(md * 0.9, 0.3), mh)
        if round(abs(yaw)) % 90:
            solid = ((solid[0] + solid[1]) / 2,) * 2 + (mh,)
    if solid:
        w, d = (solid[1], solid[0]) if round(abs(yaw)) % 180 == 90 else (solid[0], solid[1])
        h = solid[2] if len(solid) > 2 else height
        box([position[0], position[1] + h / 2, position[2]], [w, h, d])


def lamp(room, position, power=1.0, color=(1.0, 0.78, 0.52), fitting=True):
    lights.append(dict(room=room, position=position, power=power, color=color))
    if fitting:
        top = CEILING[room]
        place('pendant_lamp', room, [position[0], top, position[2]], 0, height=top - position[1] + 0.22, hang=True)


# Rooms built around two roles (reader and presser, guide and walker, more valves than hands).
MIN_TEAM = {'telegraph': 2, 'floor': 2, 'boiler': 2, 'plates': 2, 'library': 2, 'photolab': 2}


def room(id, title, c, size, board, spawns, limit, hint_after, hint, puzzle, room_props=()):
    rooms.append(dict(id=id, title=title, center=c, size=size, board=board, spawns=spawns, limit=limit,
                      hint_after=hint_after, hint=hint, props=list(room_props), puzzle=puzzle, min=MIN_TEAM.get(id, 1)))


def row(cx, z, n=4, step=1.5, y=0.9):
    return [[cx - step * (n - 1) / 2 + step * i, y, z] for i in range(n)]


def zone(cx, cz, w, d, y0, y1):
    return dict(min=[cx - w / 2, y0, cz - d / 2], max=[cx + w / 2, y1, cz + d / 2])


# 1. Wardrobe -------------------------------------------------------------
c = [160, 0, -25]; W, H, D = 8, 4, 8
shell('wardrobe', c, W, H, D, dict(floor='parquet', wall='damask_red', trim='oak'))
place('armoire', 'wardrobe', [c[0] - 2.7, 0, c[2] + 3.55], 180, height=2.5, solid=(1.5, 0.8))
place('armoire', 'wardrobe', [c[0] + 2.7, 0, c[2] + 3.55], 180, height=2.5, solid=(1.5, 0.8))
place('persian_rug', 'wardrobe', [c[0], 0.005, c[2]], 0, width=4.6)
place('coat_rack', 'wardrobe', [c[0] - 3.45, 0, c[2] - 3.5], 0, height=1.9, solid=(0.6, 0.6))
place('grandfather_clock', 'wardrobe', [c[0] + 3.65, 0, c[2] + 0.4], -90, height=2.3, solid=(0.7, 0.5))
place('steamer_trunk_stack', 'wardrobe', [c[0] + 3.25, 0, c[2] - 3.3], -90, height=1.1, solid=True)
place('mirror_stand', 'wardrobe', [c[0] - 3.6, 0, c[2] + 1.3], 90, height=1.9, solid=True)
place('leather_armchair', 'wardrobe', [c[0] - 3.3, 0, c[2] - 1.3], 90, height=1.15, solid=True)
place('side_table_vase', 'wardrobe', [c[0] - 3.5, 0, c[2] - 0.1], 0, height=0.95, solid=True)
place('coat_rack', 'wardrobe', [c[0] + 3.55, 0, c[2] + 2.5], -90, height=1.9, solid=(0.6, 0.6))
place('candelabra_stand', 'wardrobe', [c[0] + 3.6, 0, c[2] - 1.6], 0, height=1.7, solid=True)
# (Clear of the coat rack in the corner: a picture is hung where it can be seen whole.)
place('landscape_painting', 'wardrobe', [c[0] - 3.93, 1.75, c[2] - 2.25], 90, width=1.5)
place('railway_map', 'wardrobe', [c[0] + 3.93, 1.75, c[2] - 3.0], -90, width=1.3)
place('notice_board', 'wardrobe', [c[0], 1.35, c[2] + 3.93], 180, width=2.4)
for x in (-2.5, 2.5):
    lamp('wardrobe', [c[0] + x, 3.3, c[2]], 1.0)
# The costumes and the face are a group photograph on the notice board, torn in two (2.18.3): one half hangs in the
# frame, the other is hidden in one of these places and is put up beside it (the prop is made at the end of the file).
# Each place: where it is searched, where the half lies once found, what the prompt says, and how hard it is to
# think of (0 the trunk and the coats, 1 anywhere else, 2 behind or on top of something).
WARDROBE_SPOTS = [
    # (Where the half is put down when found: the first of these that nobody stands on, every one clear of the furniture.)
    ([c[0] + 3.25, 1.0, c[2] - 3.3], [[c[0] + 3.25, 1.16, c[2] - 3.3], [c[0] + 2.1, 0.06, c[2] - 3.3]], 'Открыть сундук', 0),
    ([c[0] - 3.4, 1.3, c[2] - 3.4], [[c[0] - 2.65, 0.06, c[2] - 3.45], [c[0] - 3.4, 0.06, c[2] - 2.6]], 'Обыскать пальто на вешалке', 0),
    ([c[0] - 2.9, 0.4, c[2] - 1.3], [[c[0] - 2.25, 0.06, c[2] - 1.3], [c[0] - 3.3, 0.06, c[2] - 2.25]], 'Заглянуть под кресло', 0),
    ([c[0] - 2.7, 1.2, c[2] + 3.1], [[c[0] - 2.7, 0.06, c[2] + 2.6], [c[0] - 1.6, 0.06, c[2] + 2.3]], 'Открыть левый шкаф', 1),
    ([c[0] + 2.7, 1.2, c[2] + 3.1], [[c[0] + 2.7, 0.06, c[2] + 2.6], [c[0] + 1.6, 0.06, c[2] + 2.3]], 'Открыть правый шкаф', 1),
    ([c[0] + 3.35, 1.0, c[2] + 0.4], [[c[0] + 2.9, 0.06, c[2] + 0.4], [c[0] + 2.9, 0.06, c[2] + 1.4]], 'Открыть дверцу часов', 1),
    ([c[0] - 3.15, 0.7, c[2] - 0.1], [[c[0] - 2.65, 0.06, c[2] - 0.1], [c[0] - 2.6, 0.06, c[2] + 0.8]], 'Выдвинуть ящик столика', 1),
    ([c[0] + 2.2, 0.1, c[2] - 1.6], [[c[0] + 2.0, 0.08, c[2] - 1.4], [c[0] + 1.0, 0.08, c[2] - 1.4]], 'Приподнять край ковра', 1),
    ([c[0] - 3.8, 2.2, c[2] - 2.25], [[c[0] - 3.55, 0.06, c[2] - 2.3], [c[0] - 2.7, 0.06, c[2] - 2.4]], 'Заглянуть за картину', 2),
    ([c[0] - 3.3, 1.0, c[2] + 1.3], [[c[0] - 2.9, 0.06, c[2] + 1.3], [c[0] - 2.8, 0.06, c[2] + 2.1]], 'Заглянуть за зеркало', 2),
    # (Over the front edge of the wardrobe's top, or of the clock's: found there, it tips off and falls to the floor.)
    ([c[0] + 2.7, 2.5, c[2] + 3.5], [[c[0] + 2.7, 2.58, c[2] + 3.05], [c[0] + 2.7, 0.06, c[2] + 2.55]], 'Пошарить на шкафу', 2),
    ([c[0] + 3.6, 2.3, c[2] + 0.4], [[c[0] + 3.3, 2.4, c[2] + 0.4], [c[0] + 2.9, 0.06, c[2] + 0.4]], 'Пошарить на часах', 2),
]
room('wardrobe', 'Гардеробная', c, [W, H, D], [c[0], 2.05, c[2] + 3.9, 180], row(c[0], c[2] - 2.5), 360, 180,
     'Снимок на доске порван: найдите в комнате вторую половину и поднесите к раме. Потом наденьте костюмы со снимка (Esc → Skins), каждый свой, и сделайте такое же лицо.',
     dict(type='wardrobe', photo=dict(frame=[c[0], 1.95, c[2] + 3.9], yaw=180,
                                      spots=[dict(at=a, reveal=r, name=n, level=l) for a, r, n, l in WARDROBE_SPOTS])))

# 2. Telegraph ------------------------------------------------------------
c = [180, 0, -25]; W, H, D = 10, 4, 8
shell('telegraph', c, W, H, D, dict(floor='planks_dark', wall='panel_green', trim='brass'))
solid('glass', [c[0], H / 2, c[2]], [0.12, H, D], 'glass', 'telegraph')
buttons = []
for i in range(6):
    z = c[2] - 2.5 + i * 1.0
    box([c[0] + 4.55, 0.45, z], [0.45, 0.9, 0.45])
    place('button_pedestal', 'telegraph', [c[0] + 4.55, 0, z], -90, height=1.0)
    buttons.append([c[0] + 4.5, 1.0, z])
place('telegraph_desk', 'telegraph', [c[0] - 4.25, 0, c[2] + 2.5], 90, height=1.3, solid=(2.0, 1.0))
place('mail_sacks', 'telegraph', [c[0] - 4.3, 0, c[2] - 3.0], 90, height=0.8, solid=True)
place('railway_map', 'telegraph', [c[0] - 2.4, 1.7, c[2] + 3.93], 180, width=1.9)
place('wooden_bench', 'telegraph', [c[0] - 2.2, 0, c[2] - 3.6], 0, height=0.95, solid=True)
place('candelabra_stand', 'telegraph', [c[0] - 0.55, 0, c[2] + 3.5], 0, height=1.7, solid=True)
place('hand_truck', 'telegraph', [c[0] - 0.75, 0, c[2] - 3.2], 90, height=1.0, solid=True)
place('landscape_painting', 'telegraph', [c[0] + 2.3, 1.75, c[2] - 3.93], 0, width=1.8)
place('side_table_vase', 'telegraph', [c[0] + 0.7, 0, c[2] - 3.5], 0, height=0.95, solid=True)
place('leather_armchair', 'telegraph', [c[0] + 2.9, 0, c[2] + 3.4], 180, height=1.15, solid=True)
place('grandfather_clock', 'telegraph', [c[0] + 1.2, 0, c[2] + 3.7], 180, height=2.3, solid=(0.7, 0.5))
place('notice_board', 'telegraph', [c[0] - 4.93, 1.35, c[2] - 0.6], 90, width=2.4)
lamp('telegraph', [c[0] - 2.6, 3.3, c[2]], 1.0); lamp('telegraph', [c[0] + 2.6, 3.3, c[2]], 1.0)
room('telegraph', 'Телеграф', c, [W, H, D], [c[0] - 4.9, 2.05, c[2] - 0.6, 90],
     [[c[0] - 2.5, 0.9, c[2] - 1], [c[0] + 2.5, 0.9, c[2] - 1], [c[0] - 2.5, 0.9, c[2] + 1], [c[0] + 2.5, 0.9, c[2] + 1]], 300, 150,
     'Шифр видно только с одной стороны стекла. Диктуйте номера по порядку — кнопки нажимает другая сторона.',
     dict(type='sequence', buttons=buttons, length=6))

# 3. Scale ----------------------------------------------------------------
c = [200, 0, -25]; W, H, D = 8, 4, 8
shell('scale', c, W, H, D, dict(floor='stone', wall='brick_white', trim='iron'))
solid('platform', [c[0], 0.075, c[2] + 2.0], [1.6, 0.15, 1.6], 'brass', 'scale')
place('platform_scale', 'scale', [c[0], 0, c[2] + 3.3], 180, height=2.0, solid=True)
place('crate_pile', 'scale', [c[0] + 3.1, 0, c[2] + 3.1], 180, height=1.15, solid=True)
place('hand_truck', 'scale', [c[0] + 3.5, 0, c[2] + 1.3], -90, height=1.0, solid=True)
place('oak_keg', 'scale', [c[0] - 3.45, 0, c[2] + 3.4], 0, height=0.9, solid=(0.6, 0.6))
place('oak_keg', 'scale', [c[0] - 2.65, 0, c[2] + 3.45], 0, height=0.8, solid=(0.55, 0.55))
place('wall_gauge', 'scale', [c[0] - 3.93, 2.0, c[2] - 2.2], 90, width=0.7)
place('tool_rack', 'scale', [c[0] + 3.93, 1.5, c[2] - 2.6], -90, width=1.5)
place('notice_board', 'scale', [c[0] + 2.4, 1.35, c[2] + 3.93], 180, width=2.2)
place('storage_shelf', 'scale', [c[0] - 3.6, 0, c[2] + 1.6], 90, height=2.4, solid=(1.9, 0.7))
for i, (dx, dz, k) in enumerate(((-3.4, -0.6, 0.85), (-2.9, -0.2, 0.7), (-3.5, 0.1, 0.95))):
    place('flour_sack', 'scale', [c[0] + dx, 0, c[2] + dz], 30 * i, height=k, solid=(0.5, 0.5))
place('steamer_trunk_stack', 'scale', [c[0] + 3.3, 0, c[2] - 0.6], -90, height=1.0, solid=True)
lamp('scale', [c[0], 3.3, c[2] + 1.5], 1.1); lamp('scale', [c[0], 3.3, c[2] - 2.0], 0.8)
weights = []
for i, mass in enumerate([0.5, 0.8, 1.1, 1.4, 1.7, 2.3]):
    r = 0.07 + 0.035 * mass
    weights.append(prop('weight', dict(type='cylinder', half_height=round(r * 1.1, 3), radius=round(r, 3)), mass,
                        [c[0] - 2.5 + i * 1.0, r * 1.1, c[2] - 3.0]))
room('scale', 'Весы', c, [W, H, D], [c[0] + 2.4, 2.05, c[2] + 3.9, 180], row(c[0], c[2] - 1.2), 300, 150,
     'На доске — нужный вес. Гири разные: на каждой выбита масса. Ставьте на платформу и не держите в руках.',
     dict(type='scale', zone=zone(c[0], c[2] + 2.0, 1.6, 1.6, 0.1, 1.6), kind='weight', picks=3), weights)

# 4. Chest ----------------------------------------------------------------
c = [220, 0, -25]; W, H, D = 6, 4, 16
shell('chest', c, W, H, D, dict(floor='flagstone', wall='stone_dark', trim='oak'))
for z in (-2.5, 2.5):
    solid('barrier', [c[0], 0.25, c[2] + z], [W, 0.5, 0.4], 'oak_beam', 'chest')
solid('pedestal', [c[0], 0.1, c[2] + 6.5], [1.6, 0.2, 1.6], 'stone_carved', 'chest')
place('notice_board', 'chest', [c[0], 1.6, c[2] + 7.93], 180, width=2.2)
# Along the walls only: the chest is carried down the middle by the whole team.
place('oak_keg', 'chest', [c[0] - 2.55, 0, c[2] - 4.4], 0, height=1.0, solid=(0.7, 0.7))
place('oak_keg', 'chest', [c[0] - 2.6, 0, c[2] - 3.6], 0, height=0.85, solid=(0.6, 0.6))
place('wooden_crate', 'chest', [c[0] + 2.55, 0, c[2] - 4.0], 10, height=0.75, solid=(0.75, 0.75))
place('candelabra_stand', 'chest', [c[0] - 2.65, 0, c[2] + 1.2], 0, height=1.8, solid=True)
place('candelabra_stand', 'chest', [c[0] + 2.65, 0, c[2] - 1.2], 0, height=1.8, solid=True)
place('crate_pile', 'chest', [c[0] - 2.15, 0, c[2] + 4.0], 90, height=1.1, solid=True)
place('marble_bust', 'chest', [c[0] - 2.5, 0, c[2] + 7.4], 180, height=1.9, solid=True)
place('marble_bust', 'chest', [c[0] + 2.5, 0, c[2] + 7.4], 180, height=1.9, solid=True)
place('railway_map', 'chest', [c[0] - 2.93, 1.7, c[2] - 6.0], 90, width=1.6)
place('landscape_painting', 'chest', [c[0] + 2.93, 1.8, c[2] + 0.6], -90, width=1.9)
place('landscape_painting', 'chest', [c[0] - 2.93, 1.8, c[2] + 5.6], 90, width=1.6)
for z in (-5.5, 0.0, 5.5):
    lamp('chest', [c[0], 3.3, c[2] + z], 0.9)
chest = prop('chest', dict(type='box', size=[0.9, 0.5, 0.6]), 7.0, [c[0], 0.25, c[2] - 5.5])
room('chest', 'Сундук', c, [W, H, D], [c[0], 2.3, c[2] + 7.9, 180], row(c[0], c[2] - 7.0, step=1.3), 360, 180,
     'Сундук слишком тяжёл для одного: беритесь все вместе и несите через барьеры на постамент. Отпустил один — упал у всех.',
     dict(type='deliver', zone=zone(c[0], c[2] + 6.5, 1.6, 1.6, 0.15, 1.7), kind='chest', all_hands=True), [chest])

# 5. Warehouse ------------------------------------------------------------
c = [160, 0, 0]; W, H, D = 8, 6, 8
shell('warehouse', c, W, H, D, dict(floor='planks_light', wall='brick_red', trim='iron'))
place('storage_shelf', 'warehouse', [c[0] + 3.6, 0, c[2] - 1.6], -90, height=2.6, solid=(1.9, 0.7))
place('storage_shelf', 'warehouse', [c[0] + 3.6, 0, c[2] + 1.0], -90, height=2.6, solid=(1.9, 0.7))
place('mail_sacks', 'warehouse', [c[0] - 3.1, 0, c[2] + 3.4], 0, height=0.8, solid=True)
place('crate_pile', 'warehouse', [c[0] + 2.95, 0, c[2] + 3.0], 180, height=1.25, solid=True)
place('hand_truck', 'warehouse', [c[0] - 3.5, 0, c[2] + 1.7], 90, height=1.0, solid=True)
place('oak_keg', 'warehouse', [c[0] - 2.75, 0, c[2] - 3.5], 0, height=0.8, solid=(0.55, 0.55))
place('tool_rack', 'warehouse', [c[0] + 2.2, 1.5, c[2] - 3.93], 0, width=1.6)
place('railway_map', 'warehouse', [c[0] - 3.93, 3.5, c[2]], 90, width=2.0)
place('step_ladder', 'warehouse', [c[0] + 3.86, 0, c[2] - 3.2], -90, height=3.2)
place('oak_keg', 'warehouse', [c[0] - 3.5, 0, c[2] - 3.4], 0, height=0.9, solid=(0.6, 0.6))
place('notice_board', 'warehouse', [c[0] - 3.93, 1.35, c[2]], 90, width=2.2)
lamp('warehouse', [c[0], 4.6, c[2]], 1.6); lamp('warehouse', [c[0] - 2.5, 2.4, c[2] - 3.4], 0.5, fitting=False)
crates = [prop('crate', dict(type='box', size=[0.6, 0.6, 0.6]), 2.0, [c[0] - 2.4 + i * 1.2, 0.3, c[2] - 2.8]) for i in range(5)]
room('warehouse', 'Склад', c, [W, H, D], [c[0] - 3.9, 2.05, c[2], 90], row(c[0], c[2] - 1.0), 420, 210,
     'Кнопка под самым потолком. С пола не допрыгнуть — сложите из ящиков ступени.',
     # 2.25: on the front wall, over the crates' row (A218 #7: by the back wall it was pressed mid-jump off the
     # crate pile or the hand truck with no crate moved). From every piece of furniture's top it is out of reach.
     dict(type='reach', button=[c[0] - 0.6, 5.2, c[2] - 3.8]), crates)

# 6. Mail sorting ---------------------------------------------------------
c = [180, 0, 0]; W, H, D = 10, 4, 8
shell('mail', c, W, H, D, dict(floor='tiles_check', wall='panel_blue', trim='brass'))
kinds = ['parcel_red', 'parcel_green', 'parcel_blue', 'parcel_gold']
bins = []
for i, x in enumerate((-3.6, -1.2, 1.2, 3.6)):
    bins.append(zone(c[0] + x, c[2] + 2.9, 1.2, 1.2, 0.0, 1.4))
    solids.append(dict(name='bin_mat', room='mail', center=[c[0] + x, 0.01, c[2] + 2.9], size=[1.2, 0.02, 1.2], material='mat', slot=i))
    place('mail_bin', 'mail', [c[0] + x, 0, c[2] + 3.6], 180, width=1.0, solid=(1.0, 0.6, 0.8))
place('notice_board', 'mail', [c[0], 1.70, c[2] + 3.93], 180, width=2.5)
place('hand_truck', 'mail', [c[0] - 4.4, 0, c[2] - 2.6], 90, height=1.0, solid=True)
place('railway_map', 'mail', [c[0] - 4.93, 1.7, c[2] + 1.3], 90, width=1.7)
place('landscape_painting', 'mail', [c[0] + 4.93, 1.8, c[2] - 0.9], -90, width=1.6)
place('wooden_bench', 'mail', [c[0] + 2.1, 0, c[2] - 3.62], 0, height=0.95, solid=True)
place('mail_sacks', 'mail', [c[0] - 4.35, 0, c[2] - 0.2], 90, height=0.8, solid=True)
place('mail_sacks', 'mail', [c[0] + 4.35, 0, c[2] + 0.8], -90, height=0.75, solid=True)
place('grandfather_clock', 'mail', [c[0] + 4.65, 0, c[2] - 2.6], -90, height=2.3, solid=(0.7, 0.5))
lamp('mail', [c[0] - 2.6, 3.3, c[2]], 1.0); lamp('mail', [c[0] + 2.6, 3.3, c[2]], 1.0)
parcels = [prop(kinds[i % 4], dict(type='box', size=[0.35, 0.35, 0.35]), 0.8,
                [c[0] - 3.15 + (i % 4) * 2.1, 0.175, c[2] - 3.1 + (i // 4) * 0.9]) for i in range(8)]
room('mail', 'Сортировка почты', c, [W, H, D], [c[0], 2.55, c[2] + 3.9, 180], row(c[0], c[2] - 1.2), 240, 120,
     'Над каждым лотком — цвет ленты. Разложите посылки по цветам и не держите их в руках.',
     dict(type='sort', bins=bins, kinds=kinds), parcels)

# 7. Clock workshop ---------------------------------------------------------
c = [200, 0, 0]; W, H, D = 8, 4, 8
shell('workshop', c, W, H, D, dict(floor='planks_dark', wall='panel_oak', trim='brass'))
gears = ['gear_1', 'gear_2', 'gear_3', 'gear_4']
axles = []
for i, x in enumerate((-2.7, -0.9, 0.9, 2.7)):
    axles.append(zone(c[0] + x, c[2] + 2.9, 1.1, 1.1, 0.0, 1.4))
    solids.append(dict(name='axle_mat', room='workshop', center=[c[0] + x, 0.01, c[2] + 2.9], size=[1.1, 0.02, 1.1], material='mat', slot=i))
place('clock_face', 'workshop', [c[0], 2.08, c[2] + 3.93], 180, width=1.6)
place('workbench', 'workshop', [c[0] + 3.45, 0, c[2] - 0.6], -90, height=1.5, solid=(2.2, 0.9))
place('grandfather_clock', 'workshop', [c[0] - 3.65, 0, c[2] + 2.6], 90, height=2.3, solid=(0.7, 0.5))
place('anvil_stump', 'workshop', [c[0] + 3.3, 0, c[2] - 3.3], -90, height=0.95, solid=True)
place('tool_rack', 'workshop', [c[0] + 3.93, 1.55, c[2] + 1.7], -90, width=1.7)
place('tool_rack', 'workshop', [c[0] - 3.93, 1.55, c[2] - 2.5], 90, width=1.5)
place('step_ladder', 'workshop', [c[0] - 3.86, 0, c[2] + 1.75], 90, height=3.0)
place('candelabra_stand', 'workshop', [c[0] - 3.55, 0, c[2] - 3.5], 0, height=1.7, solid=True)
place('wooden_crate', 'workshop', [c[0] + 3.5, 0, c[2] + 1.3], 0, height=0.6, solid=(0.6, 0.6))
place('brass_gear', 'workshop', [c[0] + 3.93, 2.3, c[2] - 1.9], -90, width=0.9)
place('brass_gear', 'workshop', [c[0] + 3.93, 2.75, c[2] - 1.1], -90, width=0.55)
place('notice_board', 'workshop', [c[0] - 3.93, 1.35, c[2]], 90, width=2.4)
lamp('workshop', [c[0], 3.3, c[2] + 1.5], 1.1); lamp('workshop', [c[0], 3.3, c[2] - 2.0], 0.8)
cogs = [prop(gears[i], dict(type='cylinder', half_height=0.06, radius=0.2 + 0.06 * i), 0.6 + 0.4 * i,
             [c[0] - 2.4 + i * 1.6, 0.06, c[2] - 3.0]) for i in range(4)]
room('workshop', 'Часовая мастерская', c, [W, H, D], [c[0] - 3.9, 2.05, c[2], 90], row(c[0], c[2] - 1.2), 300, 150,
     'На доске — какая шестерня на какую ось: от самой малой до самой большой. Положите каждую на свой круг и отпустите.',
     dict(type='sort', bins=axles, kinds=gears), cogs)

# 8. Boiler room ------------------------------------------------------------
c = [220, 0, 0]; W, H, D = 8, 4, 8
shell('boiler', c, W, H, D, dict(floor='stone', wall='brick_red', trim='iron'))
valves = []
for x, z in ((-2.8, -2.6), (2.8, -2.6), (-2.8, 2.6), (2.8, 2.6)):
    box([c[0] + x, 0.5, c[2] + z], [0.5, 1.0, 0.5])
    place('valve_stand', 'boiler', [c[0] + x, 0, c[2] + z], 0, height=1.25)
    valves.append([c[0] + x, 1.05, c[2] + z])
place('boiler_tank', 'boiler', [c[0], 0, c[2] + 3.05], 180, height=2.9, solid=(1.8, 1.6))
place('wall_gauge', 'boiler', [c[0] + 3.93, 1.9, c[2]], -90, width=0.7)
place('wall_gauge', 'boiler', [c[0] - 2.2, 2.0, c[2] + 3.93], 180, width=0.6)
place('oak_keg', 'boiler', [c[0] + 3.4, 0, c[2] + 3.3], 0, height=0.9, solid=(0.6, 0.6))
place('steam_pipes', 'boiler', [c[0] + 3.5, 0, c[2] + 0.2], -90, height=2.3, solid=True)
place('steam_pipes', 'boiler', [c[0] - 0.2, 0, c[2] - 3.55], 0, height=2.0, solid=True)
place('coal_bin', 'boiler', [c[0] - 1.75, 0, c[2] + 3.3], 180, height=0.95, solid=True)
place('coal_bin', 'boiler', [c[0] + 1.8, 0, c[2] + 3.35], 180, height=0.8, solid=True)
place('wall_gauge', 'boiler', [c[0] + 2.0, 2.0, c[2] - 3.93], 0, width=0.6)
place('tool_rack', 'boiler', [c[0] - 2.2, 1.5, c[2] - 3.93], 0, width=1.4)
place('notice_board', 'boiler', [c[0] - 3.93, 1.35, c[2]], 90, width=2.4)
lamp('boiler', [c[0], 3.3, c[2]], 1.0, (1.0, 0.62, 0.38))
room('boiler', 'Котельная', c, [W, H, D], [c[0] - 3.9, 2.05, c[2], 90], row(c[0], c[2] - 0.8), 300, 150,
     'Каждый встаёт к своему вентилю. Давление растёт само — стравливайте понемногу и держите все стрелки в зелёном одновременно.',
     dict(type='boiler', valves=valves))

# 9. Creaking floor ---------------------------------------------------------
c = [160, 0, 17]; W, H, D = 8, 5, 14
shell('floor', c, W, H, D, dict(floor='planks_light', wall='panel_green', trim='oak'))
z0 = c[2] - D / 2
solid('gallery', [c[0], 2.6, z0 + 1.1], [W, 0.2, 2.2], 'oak_beam', 'floor')
solid('gallery_glass', [c[0], 2.7 + (H - 2.7) / 2, z0 + 2.25], [W, H - 2.7, 0.1], 'glass', 'floor')
lamp('floor', [c[0], 4.1, c[2] - 1.0], 1.2); lamp('floor', [c[0], 4.1, c[2] + 4.5], 1.0); lamp('floor', [c[0], 2.2, z0 + 1.1], 0.5, fitting=False)
place('notice_board', 'floor', [c[0], 2.85, z0 + 0.07], 0, width=2.3)
# The tiles (2.18.3: seven by twelve of 0.84 m, from just past the gallery's edge to the drawing room at the far end)
# leave a metre along each wall; the candelabra stand there.
for z in (4.2, 9.4):
    place('candelabra_stand', 'floor', [c[0] - 3.62, 0, z0 + z], 0, height=1.8, solid=True)
    place('candelabra_stand', 'floor', [c[0] + 3.62, 0, z0 + z], 0, height=1.8, solid=True)
place('landscape_painting', 'floor', [c[0] - 3.93, 1.9, z0 + 6.8], 90, width=2.2)
place('landscape_painting', 'floor', [c[0] + 3.93, 1.9, z0 + 6.8], -90, width=2.2)
place('railway_map', 'floor', [c[0] + 3.93, 1.8, z0 + 11.9], -90, width=1.5)
place('persian_rug', 'floor', [c[0], 0.005, z0 + 12.3], 0, width=4.0)
place('wooden_bench', 'floor', [c[0], 0, z0 + 13.65], 180, height=0.95, solid=True)
place('leather_armchair', 'floor', [c[0] - 3.3, 0, z0 + 13.3], 180, height=1.15, solid=True)
place('side_table_vase', 'floor', [c[0] + 3.4, 0, z0 + 13.4], 0, height=0.95, solid=True)
place('coat_rack', 'floor', [c[0] + 3.55, 0, z0 + 0.6], 0, height=1.9, solid=(0.6, 0.6))
place('steamer_trunk_stack', 'floor', [c[0] - 3.3, 0, z0 + 0.8], 90, height=0.9, solid=True)
room('floor', 'Скрипучий пол', c, [W, H, D], [c[0], 3.7, z0 + 0.1, 0],
     [[c[0] - 1.0, 0.9, z0 + 1.1], [c[0] - 1.0, 3.6, z0 + 1.1], [c[0] + 1.0, 0.9, z0 + 1.1], [c[0] + 1.0, 3.6, z0 + 1.1]], 420, 210,
     'Карту безопасных плит видно только с галереи. Те, кто наверху, ведут голосом; те, кто внизу, идут по одной плите.',
     # (The first row begins 0.65 m past the gallery's edge: from its glass the deck hides the floor nearer than that.)
     dict(type='floor', origin=[c[0] - 2.94, 0, z0 + 2.85], cols=7, rows=12, tile=0.84, goal=zone(c[0], z0 + 13.44, 7.6, 1.02, 0.0, 2.2)))

# 10. Memory pantry ---------------------------------------------------------
c = [180, 0, 17]; W, H, D = 8, 4, 8
shell('memory', c, W, H, D, dict(floor='tiles_check', wall='panel_oak', trim='brass'))
drawers = [[c[0] - 2.25 + col * 1.5, 0.65 + rowi * 0.6, c[2] + 3.75] for rowi in range(4) for col in range(4)]
solid('cabinet', [c[0], 1.5, c[2] + 3.7], [6.6, 3.0, 0.6], 'cabinet', 'memory')
place('notice_board', 'memory', [c[0] - 3.93, 1.35, c[2]], 90, width=2.2)
place('persian_rug', 'memory', [c[0], 0.005, c[2] - 0.6], 90, width=4.2)
place('grandfather_clock', 'memory', [c[0] + 3.65, 0, c[2] - 2.6], -90, height=2.3, solid=(0.7, 0.5))
place('leather_armchair', 'memory', [c[0] - 3.3, 0, c[2] - 3.3], 0, height=1.15, solid=True)
place('side_table_vase', 'memory', [c[0] - 2.2, 0, c[2] - 3.5], 0, height=0.95, solid=True)
place('wooden_bench', 'memory', [c[0] + 1.4, 0, c[2] - 3.6], 0, height=0.95, solid=True)
place('candelabra_stand', 'memory', [c[0] + 3.6, 0, c[2] + 2.3], 0, height=1.7, solid=True)
place('landscape_painting', 'memory', [c[0] + 3.93, 1.8, c[2] - 0.2], -90, width=1.8)
place('railway_map', 'memory', [c[0] - 0.4, 1.7, c[2] - 3.93], 0, width=1.6)
place('marble_bust', 'memory', [c[0] - 3.55, 0, c[2] + 2.6], 90, height=1.8, solid=True)
lamp('memory', [c[0], 3.3, c[2] + 0.8], 1.2); lamp('memory', [c[0], 3.3, c[2] - 2.4], 0.7)
room('memory', 'Кладовая памяти', c, [W, H, D], [c[0] - 3.9, 2.05, c[2], 90], row(c[0], c[2] - 1.2), 300, 150,
     'Открывайте ящики по два: одинаковые остаются открытыми. Запоминайте вслух — память у команды общая.',
     dict(type='memory', drawers=drawers))

# 11. Mirror gallery --------------------------------------------------------
c = [200, 0, 17]; W, H, D = 10, 4, 10
shell('mirrors', c, W, H, D, dict(floor='marble', wall='damask_blue', trim='brass'))
path = [(-4.2, -4.2), (4.2, -4.2), (4.2, -1.4), (-4.2, -1.4), (-4.2, 1.4), (4.2, 1.4), (4.2, 4.2)]
mirrors = [[c[0] + x, 1.4, c[2] + z] for x, z in path[1:-1]]
for x, z in path[1:-1]:
    box([c[0] + x, 0.6, c[2] + z], [0.5, 1.2, 0.5])
    place('mirror_stand', 'mirrors', [c[0] + x, 0, c[2] + z], 90 if x > 0 else -90, height=1.9)
plates = [zone(c[0] - 3.0, c[2] + 1.4, 1.2, 1.2, 0.0, 2.2), zone(c[0] + 3.0, c[2] + 1.4, 1.2, 1.2, 0.0, 2.2)]
for i, x in enumerate((-3.0, 3.0)):
    solids.append(dict(name='plate', room='mirrors', center=[c[0] + x, 0.01, c[2] + 1.4], size=[1.2, 0.02, 1.2], material='brass', slot=i))
place('notice_board', 'mirrors', [c[0], 1.35, c[2] - 4.93], 0, width=2.4)
# A picture gallery: everything stands clear of the lines the beam travels.
place('persian_rug', 'mirrors', [c[0], 0.005, c[2]], 0, width=3.6)
place('wooden_bench', 'mirrors', [c[0], 0, c[2]], 0, height=0.95, solid=True)
place('marble_bust', 'mirrors', [c[0] - 2.3, 0, c[2] + 4.55], 180, height=1.9, solid=True)
place('marble_bust', 'mirrors', [c[0] + 2.3, 0, c[2] + 4.55], 180, height=1.9, solid=True)
place('landscape_painting', 'mirrors', [c[0], 1.8, c[2] + 4.93], 180, width=2.4)
place('landscape_painting', 'mirrors', [c[0] - 4.93, 1.9, c[2] + 3.0], 90, width=1.6)
place('railway_map', 'mirrors', [c[0] + 4.93, 1.9, c[2] - 2.8], -90, width=1.5)
place('candelabra_stand', 'mirrors', [c[0] - 3.6, 0, c[2] + 4.55], 0, height=1.8, solid=True)
lamp('mirrors', [c[0], 3.3, c[2] - 2.5], 0.7, (0.75, 0.82, 1.0)); lamp('mirrors', [c[0], 3.3, c[2] + 2.5], 0.7, (0.75, 0.82, 1.0))
room('mirrors', 'Зеркальная галерея', c, [W, H, D], [c[0], 2.05, c[2] - 4.9, 0], row(c[0], c[2] - 3.0), 360, 180,
     'Луч идёт от зеркала к зеркалу и гаснет на первом повёрнутом не так. Поворот одного зеркала поворачивает и следующее. Когда луч дойдёт — встаньте на обе латунные плиты.',
     dict(type='mirrors', mirrors=mirrors, plates=plates, source=[c[0] + path[0][0], 1.4, c[2] + path[0][1]], receiver=[c[0] + path[-1][0], 1.4, c[2] + path[-1][1]]))

# 12. Bridge (experimental) -------------------------------------------------
# The gap is 2.4 m; each side has a 1.1 m shelf sunk by the plank thickness, so a
# plank laid across lies flush with the floor and cannot be kicked into the pit.
c = [220, 0, 17]; W, H, D = 6, 5, 14
shell('bridge', c, W, H, D, dict(floor='flagstone', wall='stone_dark', trim='iron'), floor=False)
z0 = c[2] - D / 2
T = 0.12
near, far = z0 + 4.7, z0 + 9.3              # floor ends / resumes
gap0, gap1 = near + 1.1, far - 1.1          # the pit itself
box([c[0], -0.2, (z0 - WALL + near) / 2], [W + 2 * WALL, 0.4, near - z0 + WALL])
box([c[0], -0.2, (far + z0 + D + WALL) / 2], [W + 2 * WALL, 0.4, z0 + D + WALL - far])
box([c[0], -0.2 - T, (near + gap0) / 2], [W, 0.4, gap0 - near])
box([c[0], -0.2 - T, (gap1 + far) / 2], [W, 0.4, far - gap1])
box([c[0], -3.2, c[2]], [W + 2 * WALL, 0.4, D])
# The same two floor slabs, to be seen as well as stood on.
solids.append(dict(name='floor_part', room='bridge', center=[c[0], -0.025, (z0 + near) / 2], size=[W, 0.05, near - z0], material='flagstone'))
solids.append(dict(name='floor_part', room='bridge', center=[c[0], -0.025, (far + z0 + D) / 2], size=[W, 0.05, z0 + D - far], material='flagstone'))
solids.append(dict(name='pit', room='bridge', center=[c[0], -1.5, (gap0 + gap1) / 2], size=[W, 3.0, gap1 - gap0], material='pit',
                   shelves=[near, gap0, gap1, far], thickness=T))
planks = [prop('plank', dict(type='box', size=[0.8, T, 3.8]), 2.6, [c[0] - 1.8 + i * 1.8, T / 2, z0 + 2.3]) for i in range(3)]
place('notice_board', 'bridge', [c[0] - 2.93, 1.35, z0 + 2.3], 90, width=2.2)
place('oak_keg', 'bridge', [c[0] - 2.5, 0, z0 + 13.4], 0, height=1.0, solid=(0.7, 0.7))
place('wooden_crate', 'bridge', [c[0] + 2.5, 0, z0 + 13.4], 12, height=0.75, solid=(0.75, 0.75))
place('candelabra_stand', 'bridge', [c[0] + 2.65, 0, z0 + 9.75], 0, height=1.8, solid=True)
place('candelabra_stand', 'bridge', [c[0] - 2.65, 0, z0 + 9.75], 0, height=1.8, solid=True)
place('landscape_painting', 'bridge', [c[0], 1.9, z0 + D - 0.07], 180, width=2.2)
place('railway_map', 'bridge', [c[0] + 2.93, 1.8, z0 + 2.3], -90, width=1.6)
lamp('bridge', [c[0], 4.2, z0 + 2.3], 1.0); lamp('bridge', [c[0], 4.2, c[2]], 0.9); lamp('bridge', [c[0], 4.2, z0 + 11.6], 1.0)
room('bridge', 'Мост', c, [W, H, D], [c[0] - 2.9, 2.05, z0 + 2.3, 90], row(c[0], z0 + 1.0, step=1.3), 420, 210,
     'Доски ложатся в пазы по краям провала и держат человека. Донесите, уложите вдоль и переходите — на той стороне должны оказаться все.',
     dict(type='gather', goal=zone(c[0], z0 + 11.6, W - 0.4, 4.0, 0.0, 2.4), fall_below=-1.0), planks)


# ===================== second set: two more rows south of the first =====================

# 13. Greenhouse: a wall of pipes ---------------------------------------------
c = [160, 0, -52]; W, H, D = 10, 4.5, 8
shell('greenhouse', c, W, H, D, dict(floor='flagstone', wall='brick_white', trim='iron'))
COLS, ROWS, TILE = 6, 4, 0.6
tiles = [[c[0] - (COLS - 1) * TILE / 2 + col * TILE, 0.75 + r * TILE, c[2] + D / 2 - 0.12] for r in range(ROWS) for col in range(COLS)]
solids.append(dict(name='pipe_board', room='greenhouse', center=[c[0], 0.75 + (ROWS - 1) * TILE / 2, c[2] + D / 2 - 0.04],
                   size=[COLS * TILE + 0.5, ROWS * TILE + 0.5, 0.06], material='stone_dark'))
place('stone_fountain', 'greenhouse', [c[0] + 3.7, 0, c[2] + 2.5], -90, height=1.6, solid=(1.4, 1.4))
place('potting_bench', 'greenhouse', [c[0] - 4.45, 0, c[2] + 0.4], 90, height=1.3, solid=(1.8, 0.8))
# A fern is half again as wide as it is tall: these heights keep the fronds inside the room.
for x, z, k in ((-4.1, -3.1, 1.25), (4.1, -3.1, 1.3), (-4.15, 3.1, 1.2), (2.3, -3.3, 0.95), (-3.05, 3.4, 0.8), (-4.3, -1.3, 0.85), (4.25, 1.3, 1.0), (-2.2, -3.35, 0.8)):
    place('potted_palm', 'greenhouse', [c[0] + x, 0, c[2] + z], 40 * x, height=k, solid=(0.5, 0.5))
place('wooden_bench', 'greenhouse', [c[0] + 0.2, 0, c[2] - 3.65], 0, height=0.95, solid=True)
place('side_table_vase', 'greenhouse', [c[0] + 2.6, 0, c[2] + 3.4], 0, height=0.95, solid=True)
place('step_ladder', 'greenhouse', [c[0] - 4.86, 0, c[2] + 1.9], 90, height=3.0)
place('landscape_painting', 'greenhouse', [c[0] - 4.93, 1.9, c[2] - 2.6], 90, width=1.7)
place('notice_board', 'greenhouse', [c[0] + 4.93, 1.35, c[2] - 1.2], -90, width=2.4)
lamp('greenhouse', [c[0] - 2.5, 3.7, c[2] - 0.4], 1.0, (0.86, 1.0, 0.82)); lamp('greenhouse', [c[0] + 2.5, 3.7, c[2] - 0.4], 1.0, (0.86, 1.0, 0.82))
room('greenhouse', 'Оранжерея', c, [W, H, D], [c[0] + 4.9, 2.05, c[2] - 1.2, -90], row(c[0], c[2] - 2.2), 360, 180,
     'Нажатие поворачивает секцию трубы на четверть. Вода входит слева и должна выйти справа, к фонтану; мокрые секции светятся.',
     dict(type='pipes', tiles=tiles, cols=COLS, rows=ROWS))

# 14. Kitchen: a recipe in order ----------------------------------------------
c = [180, 0, -52]; W, H, D = 8, 4, 8
shell('kitchen', c, W, H, D, dict(floor='tiles_check', wall='brick_red', trim='oak'))
place('kitchen_stove', 'kitchen', [c[0], 0, c[2] + 3.35], 180, height=1.7, solid=(1.5, 0.9))
# Low enough to set things on without lifting them over an edge: a held prop hangs a little below the hand.
solid('counter', [c[0], 0.25, c[2] + 1.8], [1.8, 0.5, 0.9], 'cabinet', 'kitchen')
place('kitchen_table', 'kitchen', [c[0] - 3.4, 0, c[2] + 0.4], 90, height=1.0, solid=(1.8, 0.9))
place('storage_shelf', 'kitchen', [c[0] + 3.6, 0, c[2] + 1.4], -90, height=2.4, solid=(1.9, 0.7))
place('oak_keg', 'kitchen', [c[0] + 3.4, 0, c[2] + 3.3], 0, height=0.9, solid=(0.6, 0.6))
place('flour_sack', 'kitchen', [c[0] - 3.4, 0, c[2] + 3.3], 20, height=0.85, solid=(0.5, 0.5))
place('coal_bin', 'kitchen', [c[0] + 1.6, 0, c[2] + 3.4], 180, height=0.8, solid=True)
place('flour_sack', 'kitchen', [c[0] - 2.75, 0, c[2] + 3.45], -30, height=0.7, solid=(0.45, 0.45))
place('landscape_painting', 'kitchen', [c[0] - 3.93, 1.85, c[2] + 2.3], 90, width=1.4)
place('tool_rack', 'kitchen', [c[0] + 3.93, 1.5, c[2] - 1.2], -90, width=1.5)
place('wooden_crate', 'kitchen', [c[0] + 3.4, 0, c[2] - 3.3], 12, height=0.7, solid=(0.7, 0.7))
place('wooden_crate', 'kitchen', [c[0] + 3.45, 0.7, c[2] - 3.35], -20, height=0.5)
place('oak_keg', 'kitchen', [c[0] + 2.5, 0, c[2] - 3.45], 0, height=0.8, solid=(0.55, 0.55))
place('notice_board', 'kitchen', [c[0] - 3.93, 1.35, c[2] - 2.0], 90, width=2.4)
lamp('kitchen', [c[0], 3.3, c[2] + 1.0], 1.1, (1.0, 0.72, 0.45)); lamp('kitchen', [c[0], 3.3, c[2] - 2.2], 0.8)
# One player has to lift each of these: the stock hold carries about 2.6 kg at most, and comfortably half of that.
FOOD = [('food_cheese', dict(type='cylinder', half_height=0.08, radius=0.2), 0.8), ('food_bread', dict(type='box', size=[0.34, 0.16, 0.24]), 0.5),
        ('food_pumpkin', dict(type='cylinder', half_height=0.15, radius=0.2), 1.0), ('food_fish', dict(type='box', size=[0.5, 0.08, 0.22]), 0.6),
        ('food_flour', dict(type='box', size=[0.3, 0.4, 0.25]), 1.0)]
food = [prop(kind, shape, mass, [c[0] + x, (shape.get('half_height') or shape['size'][1] / 2), c[2] + z])
        for (kind, shape, mass), (x, z) in zip(FOOD, ((-2.6, -3.2), (-1.0, -3.3), (0.6, -3.2), (1.6, -3.3), (3.2, -1.2)))]
room('kitchen', 'Кухня', c, [W, H, D], [c[0] - 3.9, 2.05, c[2] - 2.0, 90], row(c[0], c[2] - 1.4), 300, 150,
     'Рецепт на доске. Кладите продукты на стол у плиты строго по порядку и отпускайте. Не тот продукт — блюдо испорчено, всё вернётся на место.',
     dict(type='order', zone=zone(c[0], c[2] + 1.8, 1.8, 0.9, 0.5, 1.5), kinds=[f[0] for f in FOOD], length=4), food)

# 15. Counterweight: people on plates ----------------------------------------
c = [200, 0, -52]; W, H, D = 10, 4, 8
shell('plates', c, W, H, D, dict(floor='marble', wall='panel_blue', trim='brass'))
pads = []
for i, x in enumerate((-3.0, 0.0, 3.0)):
    pads.append(zone(c[0] + x, c[2] - 0.6, 1.6, 1.6, 0.0, 2.2))
    solids.append(dict(name='plate', room='plates', center=[c[0] + x, 0.012, c[2] - 0.6], size=[1.6, 0.024, 1.6], material='brass', slot=i))
place('lever_stand', 'plates', [c[0], 0, c[2] + 3.3], 180, height=1.35, solid=(0.6, 0.6))
place('platform_scale', 'plates', [c[0] + 4.1, 0, c[2] + 3.2], -135, height=2.0, solid=(0.9, 0.9))
place('steamer_trunk_stack', 'plates', [c[0] - 4.2, 0, c[2] + 3.2], 90, height=1.1, solid=True)
place('steam_pipes', 'plates', [c[0] + 4.5, 0, c[2] - 0.6], -90, height=2.3, solid=True)
place('hand_truck', 'plates', [c[0] - 4.4, 0, c[2] - 3.0], 90, height=1.0, solid=True)
place('crate_pile', 'plates', [c[0] + 4.1, 0, c[2] - 3.2], 0, height=1.1, solid=True)
place('railway_map', 'plates', [c[0] - 2.5, 1.7, c[2] - 3.93], 0, width=1.7)
place('wall_gauge', 'plates', [c[0] + 2.2, 2.2, c[2] + 3.93], 180, width=0.6)
for x in (-1.1, -0.75, 0.8):
    place('brass_weight', 'plates', [c[0] + x, 0, c[2] + 3.45], 30 * x, height=0.34 + 0.1 * abs(x))
place('wall_gauge', 'plates', [c[0], 2.25, c[2] + 3.93], 180, width=0.7)
place('notice_board', 'plates', [c[0] - 4.93, 1.35, c[2] + 0.6], 90, width=2.4)
lamp('plates', [c[0] - 2.6, 3.3, c[2]], 0.9); lamp('plates', [c[0] + 2.6, 3.3, c[2]], 0.9)
room('plates', 'Противовес', c, [W, H, D], [c[0] - 4.9, 2.05, c[2] + 0.6, 90], row(c[0], c[2] - 2.8), 240, 120,
     'На доске — сколько человек должно стоять на каждой плите. Встаньте так, а тот, кто остался, тянет рычаг.',
     dict(type='plates', plates=pads, lever=[c[0], 1.0, c[2] + 3.2]))

# 16. Library: the catalogue is read from the gallery --------------------------
c = [220, 0, -52]; W, H, D = 8, 5, 12
shell('library', c, W, H, D, dict(floor='parquet', wall='damask_red', trim='oak'))
z0 = c[2] - D / 2
solid('gallery', [c[0], 2.6, z0 + 1.1], [W, 0.2, 2.2], 'oak_beam', 'library')
solid('gallery_glass', [c[0], 2.7 + (H - 2.7) / 2, z0 + 2.25], [W, H - 2.7, 0.1], 'glass', 'library')
BOOKS = ['book_red', 'book_green', 'book_blue', 'book_gold']
desks = []
for i, x in enumerate((-3.0, -1.0, 1.0, 3.0)):
    place('bookshelf', 'library', [c[0] + x, 0, c[2] + D / 2 - 0.35], 180, height=2.6, solid=(1.6, 0.6))
    solid('desk', [c[0] + x, 0.35, c[2] + D / 2 - 1.5], [1.3, 0.7, 0.8], 'cabinet', 'library')
    desks.append(zone(c[0] + x, c[2] + D / 2 - 1.5, 1.3, 0.8, 0.7, 1.7))
place('globe_stand', 'library', [c[0] + 3.3, 0, c[2] - 1.0], 0, height=1.3, solid=(0.6, 0.6))
place('telegraph_desk', 'library', [c[0] - 3.3, 0, c[2] - 0.6], 90, height=1.3, solid=(2.0, 1.0))
place('persian_rug', 'library', [c[0], 0.005, c[2] + 0.6], 90, width=4.4)
place('notice_board', 'library', [c[0], 2.85, z0 + 0.07], 0, width=2.3)
place('leather_armchair', 'library', [c[0] + 3.3, 0, c[2] + 1.2], -90, height=1.15, solid=True)
place('side_table_vase', 'library', [c[0] - 3.45, 0, c[2] + 1.6], 0, height=0.95, solid=True)
place('candelabra_stand', 'library', [c[0] - 3.6, 0, c[2] + 3.0], 0, height=1.8, solid=True)
place('step_ladder', 'library', [c[0] + 3.86, 0, c[2] + 3.2], -90, height=3.2)
place('landscape_painting', 'library', [c[0] - 3.93, 2.0, c[2] - 2.6], 90, width=1.8)
place('railway_map', 'library', [c[0] + 3.93, 2.0, c[2] - 2.8], -90, width=1.6)
lamp('library', [c[0], 4.1, c[2] - 0.5], 1.1); lamp('library', [c[0], 4.1, c[2] + 3.6], 1.0); lamp('library', [c[0], 2.2, z0 + 1.1], 0.5, fitting=False)
volumes = [prop(BOOKS[i % 4], dict(type='box', size=[0.3, 0.2, 0.24]), 1.0, [c[0] - 2.4 + (i % 4) * 1.6, 0.1, c[2] - 2.2 + (i // 4) * 1.0]) for i in range(8)]
room('library', 'Библиотека', c, [W, H, D], [c[0], 3.7, z0 + 0.1, 0],
     [[c[0] - 1.0, 0.9, z0 + 1.1], [c[0] - 1.0, 3.6, z0 + 1.1], [c[0] + 1.0, 0.9, z0 + 1.1], [c[0] + 1.0, 3.6, z0 + 1.1]], 360, 180,
     'Каталог виден только с галереи: какой цвет на какой столик. Наверху читают, внизу раскладывают книги по столикам перед шкафами.',
     dict(type='sort', bins=desks, kinds=BOOKS, secret=True), volumes)

# 17. Range: snowballs into barrels from behind the line -----------------------
c = [160, 0, -72]; W, H, D = 8, 4.5, 14
shell('range', c, W, H, D, dict(floor='planks_light', wall='panel_oak', trim='iron'))
z0 = c[2] - D / 2
LINE = z0 + 4.0
solids.append(dict(name='line', room='range', center=[c[0], 0.012, LINE], size=[W, 0.024, 0.12], material='brass'))
tubs = []
# Held at arm's length a ball reaches 3.3 m past the thrower: every tub stands further than that, so it has to fly.
for i, (x, dz) in enumerate(((-2.4, 4.3), (0.0, 5.1), (2.4, 4.3), (-1.3, 6.0), (1.3, 6.0))):
    tx, tz = c[0] + x, LINE + dz
    # An open tub: four low walls and the floor, so a ball that lands in it stays.
    for sx, sz, w, d in ((-0.42, 0, 0.06, 0.9), (0.42, 0, 0.06, 0.9), (0, -0.42, 0.78, 0.06), (0, 0.42, 0.78, 0.06)):
        solid('tub', [tx + sx, 0.3, tz + sz], [w, 0.6, d], 'cabinet' if i % 2 else 'oak_beam', 'range')
    solids.append(dict(name='tub_band', room='range', center=[tx, 0.56, tz], size=[0.94, 0.05, 0.94], material='trim_iron', hollow=0.80))
    tubs.append(zone(tx, tz, 0.78, 0.78, 0.0, 0.62))
place('archery_target', 'range', [c[0] - 2.2, 0, z0 + D - 0.6], 180, height=1.7, solid=(1.0, 0.6))
place('archery_target', 'range', [c[0] + 2.2, 0, z0 + D - 0.6], 180, height=1.7, solid=(1.0, 0.6))
place('wooden_crate', 'range', [c[0] - 3.4, 0, z0 + 0.7], 15, height=0.7, solid=(0.7, 0.7))
place('hay_bales', 'range', [c[0] - 3.45, 0, LINE + 2.4], 90, height=1.1, solid=True)
place('hay_bales', 'range', [c[0] + 3.45, 0, LINE + 3.2], -90, height=1.1, solid=True)
place('hay_bales', 'range', [c[0], 0, z0 + D - 0.75], 180, height=1.2, solid=True)
place('wooden_bench', 'range', [c[0] + 2.6, 0, z0 + 0.5], 0, height=0.95, solid=True)
place('tool_rack', 'range', [c[0] - 3.93, 1.5, z0 + 2.4], 90, width=1.5)
place('railway_map', 'range', [c[0] + 3.93, 1.7, z0 + 2.2], -90, width=1.6)
place('notice_board', 'range', [c[0], 1.5, z0 + 0.07], 0, width=2.6)
lamp('range', [c[0], 3.7, z0 + 2.2], 1.0); lamp('range', [c[0], 3.7, LINE + 3.6], 1.2); lamp('range', [c[0], 3.7, z0 + D - 2.0], 0.8)
balls = [prop('snowball', dict(type='sphere', radius=0.16), 0.4, [c[0] - 1.2 + i * 0.8, 0.16, z0 + 2.6]) for i in range(4)]
room('range', 'Тир', c, [W, H, D], [c[0], 2.2, z0 + 0.1, 0], row(c[0], z0 + 1.4), 360, 180,
     'Бросайте снежки из-за черты в бочки в том порядке, что на доске. Заступать нельзя; промахнулись — снежок вернётся.',
     dict(type='toss', targets=tubs, kind='snowball', length=4, field=zone(c[0], (LINE + 0.35 + z0 + D) / 2, W, z0 + D - LINE - 0.35, -0.5, 4.4)), balls)

# 18. Darkroom: the called sign changes -----------------------------------------
c = [180, 0, -72]; W, H, D = 10, 4, 8
shell('photolab', c, W, H, D, dict(floor='planks_dark', wall='stone_dark', trim='iron'))
solid('glass', [c[0], H / 2, c[2]], [0.12, H, D], 'glass', 'photolab')
frames = []
for x, z, yaw in ((4.93, -2.55, -90), (4.93, 0.0, -90), (4.93, 2.55, -90), (1.5, 3.93, 180), (3.1, 3.93, 180), (2.3, -3.93, 0)):
    place('gilded_frame', 'photolab', [c[0] + x, 1.15, c[2] + z], yaw, width=0.9)
    frames.append([c[0] + x * 0.985, 1.64, c[2] + z * 0.985])
solid('bench', [c[0] - 4.45, 0.45, c[2] + 2.2], [0.8, 0.9, 1.8], 'cabinet', 'photolab')
place('tray_table', 'photolab', [c[0] - 4.45, 0.9, c[2] + 2.2], 90, width=1.5)
place('photo_enlarger', 'photolab', [c[0] - 4.3, 0, c[2] - 2.6], 90, height=1.5, solid=(0.8, 0.8))
place('storage_shelf', 'photolab', [c[0] - 2.6, 0, c[2] + 3.6], 180, height=2.2, solid=(1.7, 0.6))
place('wooden_crate', 'photolab', [c[0] + 4.4, 0, c[2] - 3.4], 10, height=0.6, solid=(0.6, 0.6))
place('oak_keg', 'photolab', [c[0] + 0.7, 0, c[2] + 3.4], 0, height=0.85, solid=(0.6, 0.6))
place('side_table_vase', 'photolab', [c[0] - 0.7, 0, c[2] - 3.4], 0, height=0.9, solid=True)
place('workbench', 'photolab', [c[0] - 2.4, 0, c[2] - 3.5], 0, height=1.0, solid=(1.8, 0.8))
place('notice_board', 'photolab', [c[0] - 4.93, 1.35, c[2] - 0.4], 90, width=2.4)
lamp('photolab', [c[0] - 2.6, 3.3, c[2]], 0.8, (1.0, 0.3, 0.22)); lamp('photolab', [c[0] + 2.6, 3.3, c[2]], 0.8, (1.0, 0.3, 0.22))
room('photolab', 'Фотолаборатория', c, [W, H, D], [c[0] - 4.9, 2.05, c[2] - 0.4, 90],
     [[c[0] - 2.5, 0.9, c[2] - 1], [c[0] + 2.5, 0.9, c[2] - 1], [c[0] - 2.5, 0.9, c[2] + 1], [c[0] + 2.5, 0.9, c[2] + 1]], 300, 150,
     'На доске за стеклом горит знак и меняется каждые несколько секунд. Назовите его: по ту сторону нужно успеть нажать рамку с этим знаком. Пять подряд.',
     dict(type='relay', buttons=frames, length=5, window=7))

# 19. Dark cellar: marks seen by lantern light -----------------------------------
c = [200, 0, -72]; W, H, D = 10, 3.5, 10
shell('cellar', c, W, H, D, dict(floor='flagstone', wall='stone_dark', trim='iron'))
# The game's ambient light reaches every model alike; in a room baked dark the furniture has to be dimmed to belong to it.
dims.append(dict(min=[c[0] - W / 2, c[2] - D / 2], max=[c[0] + W / 2, c[2] + D / 2], albedo=0.36))
marks = []
for x in (-3.4, -1.1, 1.2, 3.5):
    place('wine_rack', 'cellar', [c[0] + x, 0, c[2] + D / 2 - 0.52], 180, height=1.5, solid=(1.56, 1.0))
    marks.append([c[0] + x, 1.0, c[2] + D / 2 - 1.09])
for x, z in ((-4.3, 0.6), (4.3, 1.0), (-4.3, -2.4), (4.3, -2.2)):
    place('oak_keg', 'cellar', [c[0] + x, 0, c[2] + z], 0, height=1.0, solid=(0.7, 0.7))
    marks.append([c[0] + x * 0.9, 0.85, c[2] + z])
place('wooden_crate', 'cellar', [c[0] + 2.4, 0, c[2] - 4.3], 20, height=0.7, solid=(0.7, 0.7))
place('crate_pile', 'cellar', [c[0] - 3.7, 0, c[2] - 4.1], 0, height=1.15, solid=True)
place('coal_bin', 'cellar', [c[0] + 4.2, 0, c[2] - 4.2], 0, height=0.85, solid=True)
place('oak_keg', 'cellar', [c[0] + 3.3, 0, c[2] - 4.35], 0, height=0.8, solid=(0.55, 0.55))
place('notice_board', 'cellar', [c[0], 1.35, c[2] - D / 2 + 0.07], 0, width=2.2)
lamp('cellar', [c[0], 2.5, c[2] - D / 2 + 1.2], 0.2, (1.0, 0.7, 0.4), fitting=False)
lantern = [prop('lantern', dict(type='box', size=[0.22, 0.36, 0.22]), 1.2, [c[0] - 1.6, 0.18, c[2] - 3.6])]
room('cellar', 'Тёмный погреб', c, [W, H, D], [c[0], 2.05, c[2] - D / 2 + 0.1, 0], row(c[0], c[2] - 3.4), 360, 180,
     'Фонарь один на всех. Знаки на бочках и стеллажах видны только в его свете: найдите знаки с доски и нажмите их по порядку.',
     dict(type='cellar', buttons=marks, length=4), lantern)

# 20. Belfry: the tune grows ------------------------------------------------------
c = [220, 0, -72]; W, H, D = 10, 6, 10
shell('belfry', c, W, H, D, dict(floor='stone', wall='brick_white', trim='oak'))
bells = []
# Square to the walls, and each rung from in front of it.
for x, z, yaw, nx, nz in ((-3.95, -1.0, 90, 1, 0), (-3.95, 2.0, 90, 1, 0), (0.0, 4.0, 180, 0, -1), (3.95, 2.0, -90, -1, 0), (3.95, -1.0, -90, -1, 0)):
    place('bell_frame', 'belfry', [c[0] + x, 0, c[2] + z], yaw, height=2.1, solid=True)
    bells.append([c[0] + x + nx * 0.8, 1.2, c[2] + z + nz * 0.8])
place('wooden_bench', 'belfry', [c[0] - 2.3, 0, c[2] - 4.6], 0, height=0.95, solid=True)
place('step_ladder', 'belfry', [c[0] + 2.6, 0, c[2] + 4.86], 180, height=4.2)
place('candelabra_stand', 'belfry', [c[0] - 2.6, 0, c[2] + 4.5], 0, height=1.8, solid=True)
place('wooden_crate', 'belfry', [c[0] - 4.3, 0, c[2] - 4.2], 25, height=0.7, solid=(0.7, 0.7))
place('oak_keg', 'belfry', [c[0] + 4.3, 0, c[2] - 4.2], 0, height=0.9, solid=(0.6, 0.6))
place('persian_rug', 'belfry', [c[0], 0.005, c[2] + 0.4], 0, width=4.2)
place('notice_board', 'belfry', [c[0], 1.35, c[2] - D / 2 + 0.07], 0, width=2.4)
lamp('belfry', [c[0], 5.0, c[2] + 1.5], 1.3, (0.9, 0.93, 1.0)); lamp('belfry', [c[0], 5.0, c[2] - 2.6], 0.9, (0.9, 0.93, 1.0))
room('belfry', 'Звонница', c, [W, H, D], [c[0], 2.05, c[2] - D / 2 + 0.1, 0], row(c[0], c[2] - 3.2), 420, 210,
     'Колокола играют мелодию — повторите её в том же порядке, когда они стихнут. С каждым кругом мелодия длиннее на одну ноту.',
     dict(type='simon', bells=bells, rounds=4, first=3))

# 21. The finale is not a room: the team rides the express. The board stands on the home platform.
room('voyage', 'Ночной рейс', [0, 0, -30], [4, 4, 4], [-3.2, 2.3, -28.9, 0], [[0, 0.9, 0]] * 8, 240, 60,
     'Знаки висят над путями. Вводите их на замке посреди вагона в том порядке, в каком проезжаете, — до возвращения на перрон.',
     dict(type='voyage', signs=[0.13, 0.29, 0.45, 0.62, 0.8], symbols=6))

# The wardrobe photograph's hidden half (2.18.3): a half-photograph mounted on board, held fast under the wardrobe's
# floor until it is found. Made
# last, so that every other room's props keep their numbers.
next(r for r in rooms if r['id'] == 'wardrobe')['props'].append(prop('photo_half', dict(type='box', size=[0.6, 0.05, 0.8]), 0.8, [160, -0.2, -25], friction=0.9, restitution=0.02))

# 2.25: the safe, the snowman and the curling sheet (their own file; added last, so no older index moves).
exec((ROOT / 'Authoring/quest_newrooms.py').read_text())

data = ROOT / 'Server/data'
# Where the host's hunt may hide something: places in the estate a guest can walk to. Each is a point
# about chest height; the server lets the thing fall from there onto whatever is underneath.
HUNT = [
    (-5.6, -5.6, 'Кабаре-зал'), (6.9, 3.9, 'Кабаре-зал'), (-5.4, 3.6, 'Кабаре-зал'), (5.8, -4.4, 'Кабаре-зал'),
    (3.6, -12.6, 'Вестибюль'), (-3.6, -12.8, 'Вестибюль'),
    (-8.0, -8.6, 'Мастерская лент'), (7.4, -8.8, 'Каминная'),
    (-15.2, -9.4, 'Почтовый архив'), (-15.8, -8.4, 'Почтовый архив'), (15.0, -9.0, 'Обсерватория'),
    (-9.0, -16.0, 'Двор'), (9.0, -25.5, 'Двор'), (-6.0, -19.5, 'Двор'), (4.5, -17.5, 'Двор'),
    (0.0, -32.4, 'Вокзал'), (-8.2, -30.6, 'Билетная касса'), (7.0, -29.4, 'Ледник'), (-2.6, -37.6, 'Зал снежного шара'),
    (-3.0, -54.6, 'Снежный навес'), (-26.0, -1.5, 'Ледяная аркада'), (-34.5, 4.0, 'Ледяная аркада'),
    (7.5, 18.5, 'Колокольный переезд'), (11.0, 14.0, 'За залом'),
]
OUTDOORS = {'Двор', 'Колокольный переезд', 'За залом', 'Ледяная аркада', 'Снежный навес'}  # snow banks rise above chest height
hunt = [dict(at=[x, 2.6 if area in OUTDOORS else 1.5, z], area=area) for x, z, area in HUNT]
(data / 'quest.json').write_text(json.dumps(dict(bounds=BOUNDS, colliders=colliders, rooms=rooms, hunt=hunt, **NEW_GROUNDS), ensure_ascii=False, indent=1) + '\n')
(data / 'quest_props.json').write_text(json.dumps(props, indent=1) + '\n')
out = ROOT / 'Authoring/quest'
out.mkdir(exist_ok=True)
(out / 'layout.json').write_text(json.dumps(dict(shells=shells, solids=solids, dressing=dressing, lights=lights,
                                                 boards=[dict(room=r['id'], board=r['board']) for r in rooms]), ensure_ascii=False, indent=1) + '\n')
# The client meets the same walls and gets the same lamps (embedded in the mod as QuestWing.json).
(ROOT / 'Mod/Quest').mkdir(exist_ok=True)
(ROOT / 'Mod/Quest/wing.json').write_text(json.dumps(dict(colliders=colliders, lights=lights, dim=dims, **NEW_GROUNDS), separators=(',', ':')) + '\n')
print(len(rooms), 'rooms,', len(colliders), 'collision boxes,', len(props), 'room props,', len(dressing), 'dressing placements')
