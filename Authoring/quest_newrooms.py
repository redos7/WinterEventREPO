# 2.25: three rooms added east of the first four columns (x 244..290). Read by quest_wing.py, in its namespace,
# after the 21 rooms and the wardrobe's photograph, so every older room and room prop keeps its index.
#
# 22. Safe ("Сейф"): one player alone at the safe in the vault, the rest in the archive behind a solid wall with
# the manual on its walls and the gauge on the wall they share. Nobody sees both; they talk (the same room: they
# hear each other). Server: Server/src/quest_safe.rs; client: Mod/QuestSafe.cs.
# 2.25 second pass (newrooms-b): the rooms' look is built by Authoring/quest_newrooms_art.py inside the Blender bake
# (strongroom, records room, courtyard under a glass roof, curling hall). Furniture whose model it replaces stays here as
# a ghost: the same collision box, no model (the server's colliders do not change). Lamps hang no 6k-triangle pendant;
# `glow` lights only light the bake (the client makes no real-time light for them).
def ghost(asset, room, position, yaw=0.0, height=None, width=None, solid=None):
    place(asset, room, position, yaw, height=height, width=width, solid=solid)
    dressing.pop()


def glow(room, position, power, color):
    lights.append(dict(room=room, position=position, power=power, color=color, bake=True))


import math
c = [250, 0, -25]; W, H, D = 12, 4, 8
shell('safe', c, W, H, D, dict(floor='planks_dark', wall='panel_green', trim='brass'))
WALL_X = c[0] - 1.0  # the wall between the vault (west) and the archive (east)
solid('vault_wall', [WALL_X, H / 2, c[2]], [0.3, H, D], 'panel_oak', 'safe')
x0 = c[0] - W / 2
# The safe: a steel cabinet against the vault's west wall, its door facing east. Its parts are drawn by the client.
solid('safe_body', [x0 + 0.35, 0.95, c[2]], [0.7, 1.9, 2.4], 'trim_iron', 'safe')
FACE = x0 + 0.72
def on_face(dz, y):
    return [FACE, y, c[2] + dz]
safe_buttons = ([on_face(-0.92 + 0.18 * i, 1.5) for i in range(5)]           # 0-4 wires
                + [on_face(0.22 + 0.22 * i, 1.5) for i in range(4)]          # 5-8 lamps
                + [on_face(-0.88 + 0.25 * i, 0.98) for i in range(4)]        # 9-12 symbol keys
                + [on_face(0.22 + 0.22 * i, 0.98) for i in range(3)]         # 13-15 levers
                + [on_face(0.9, 0.98)]                                       # 16 the levers' handle
                + [on_face(0.32, 0.5), on_face(-0.32, 0.5), on_face(0.0, 0.5)])  # 17 wheel right, 18 left, 19 the bolt
# The archive's pages: two on each long wall, one at the far end; the gauge on the shared wall, facing the archive.
safe_pages = [[c[0] + 1.0, 1.55, c[2] + D / 2 - 0.08, 180], [c[0] + 4.0, 1.55, c[2] + D / 2 - 0.08, 180],
              [c[0] + 1.0, 1.55, c[2] - D / 2 + 0.08, 0], [c[0] + 4.0, 1.55, c[2] - D / 2 + 0.08, 0],
              [c[0] + W / 2 - 0.08, 1.55, c[2] - 2.0, -90]]
# (Their frames and picture lamps are the art script's.)
for x, y, z, yaw in safe_pages:
    glow('safe', [x + 0.45 * math.sin(math.radians(yaw)), 2.55, z + 0.45 * math.cos(math.radians(yaw))], 0.18, (1.0, 0.8, 0.55))
safe_gauge = [WALL_X + 0.17, 1.65, c[2], 90]
place('wall_gauge', 'safe', [WALL_X + 0.17, 1.2, c[2] + 0.0], 90, height=0.9)
# The vault: bare, a shelf of deed boxes, a crate, one lamp over the safe.
# (Now a deposit-box cabinet, a strongbox and a stack of deed boxes with the banker's lamp on top.)
ghost('storage_shelf', 'safe', [x0 + 2.0, 0, c[2] + D / 2 - 0.35], 180, height=2.2, solid=True)
ghost('wooden_crate', 'safe', [x0 + 3.9, 0, c[2] - D / 2 + 0.55], 15, height=0.7, solid=(0.7, 0.7))
ghost('steamer_trunk_stack', 'safe', [x0 + 1.4, 0, c[2] - D / 2 + 0.5], 0, height=1.2, solid=True)
lamp('safe', [x0 + 1.9, 3.3, c[2]], 0.75, (1.0, 0.86, 0.66), fitting=False)
lamp('safe', [x0 + 1.4, 1.55, c[2] - D / 2 + 0.75], 0.32, (1.0, 0.78, 0.45), fitting=False)  # the banker's lamp
glow('safe', [x0 + 2.4, 3.6, c[2] + 2.6], 0.25, (0.75, 0.85, 1.0)); glow('safe', [x0 + 2.4, 3.6, c[2] - 2.6], 0.25, (0.75, 0.85, 1.0))
# The archive: a desk, shelves along the end wall, a chair.
# (A clerk's desk with pigeonholes and a card-index cabinet.)
ghost('telegraph_desk', 'safe', [c[0] + 2.6, 0, c[2] + 0.2], 0, height=1.3, solid=(2.0, 1.0))
ghost('bookshelf', 'safe', [c[0] + W / 2 - 0.35, 0, c[2] + 2.3], -90, height=2.6, solid=(1.6, 0.6))
place('leather_armchair', 'safe', [c[0] + 4.6, 0, c[2] + 0.4], -90, height=1.15, solid=True)
lamp('safe', [c[0] + 1.6, 3.3, c[2]], 0.8, fitting=False); lamp('safe', [c[0] + 4.4, 3.3, c[2]], 0.7, fitting=False)
glow('safe', [c[0] + 2.6, 1.25, c[2] + 0.45], 0.2, (1.0, 0.8, 0.5))  # the clerk's lamp
room('safe', 'Сейф', c, [W, H, D], [c[0] + W / 2 - 0.1, 2.25, c[2] + 1.4, -90],
     [[x0 + 2.6, 0.9, c[2]], [c[0] + 1.2, 0.9, c[2] - 1.6], [c[0] + 1.2, 0.9, c[2] + 1.6], [c[0] + 3.4, 0.9, c[2] - 2.0]], 160, 100,
     'Тот, кто у сейфа, описывает, что видит: провода, лампы, знаки, номер. Архив читает правила со стен и говорит, что делать.',
     dict(type='safe', buttons=safe_buttons, vault=zone((x0 + WALL_X) / 2, c[2], WALL_X - x0 - 0.2, D, 0.0, H),
          pages=safe_pages, gauge=safe_gauge))
MIN_TEAM['safe'] = 2
rooms[-1]['min'] = 2

# 23. Snowman ("Снеговик"): a snow yard under a roof. Build the snowman on the blueprint out of the yard's snow: pack
# snowballs, roll them to size, lift them onto each other, dress it, turn it the right way. The blueprint hangs over
# the gallery (on hard it is read only from there). Server: Server/src/quest_snowman.rs; client: Mod/QuestSnowman.cs.
c = [250, 0, 4]; W, H, D = 12, 5, 12
shell('snowman', c, W, H, D, dict(floor='snow', wall='brick_red', trim='oak'))
x0, z0 = c[0] - W / 2, c[2] - D / 2
GALLERY = 2.2
solid('gallery', [c[0], GALLERY - 0.1, z0 + 1.1], [W, 0.2, 2.2], 'oak_beam', 'snowman')
solid('gallery_rail', [c[0] - 0.8, GALLERY + 0.45, z0 + 2.17], [W - 1.6, 0.9, 0.06], 'oak_beam', 'snowman')
# Steps back up to the gallery at its east end: three crates.
for k, (dz, h) in enumerate(((2.9, 0.7), (2.2, 1.4))):
    solid('gallery_step', [x0 + W - 0.7, h / 2, z0 + dz], [1.2, h, 0.7], 'cabinet', 'snowman')
# Where the snowman is built: a ring marked on the snow in the middle of the yard.
SNOW_BUILD = [c[0], c[2] + 1.6]
# What the snowman must look toward: the window (north), the stove (east), the clock (west), the gallery (south).
snow_faces = [[c[0], 1.6, c[2] + D / 2 - 0.1], [x0 + W - 0.4, 0.8, c[2] + 1.6], [x0 + 0.3, 1.2, c[2] + 1.6], [c[0], 1.6, z0 + 1.0]]
# (The window is a lit house window in the courtyard's north wall, the clock a street clock on its post: the art script's.)
place('kitchen_stove', 'snowman', [x0 + W - 0.45, 0, c[2] + 1.6], -90, height=1.4, solid=True)
ghost('grandfather_clock', 'snowman', [x0 + 0.3, 0, c[2] + 1.6], 90, height=2.3, solid=(0.7, 0.5))
# The dressing to be found: the hat on a high shelf (knock it down or climb), the carrot on a barrel, the scarf on a bench,
# the coal on the coal bin, the broom by the stove.
solid('hat_shelf', [x0 + 0.3, 2.55, c[2] - 1.6], [0.6, 0.08, 1.2], 'oak_beam', 'snowman')
place('open_barrel', 'snowman', [x0 + W - 0.6, 0, c[2] + D / 2 - 0.7], 0, height=0.95, solid=(0.6, 0.6))
place('wooden_bench', 'snowman', [x0 + 1.4, 0, c[2] + D / 2 - 0.45], 180, height=0.55, solid=True)
place('coal_bin', 'snowman', [x0 + 0.6, 0, z0 + 3.0], 90, height=0.9, solid=True)
# (A fir in a planter box where the crates stood; the blueprint board is the art script's.)
ghost('crate_pile', 'snowman', [x0 + 0.7, 0, c[2] + 3.9], 90, height=0.9, solid=True)
# Moonlight through the glass roof, cold; lanterns on the walls, warm.
lamp('snowman', [c[0] - 2.5, 4.4, c[2] + 1.0], 0.75, (0.62, 0.74, 1.0), fitting=False); lamp('snowman', [c[0] + 2.5, 4.4, c[2] + 1.0], 0.75, (0.62, 0.74, 1.0), fitting=False)
lamp('snowman', [x0 + 0.45, 2.3, c[2] + D / 2 - 2.6], 0.55, (1.0, 0.72, 0.4), fitting=False)
lamp('snowman', [x0 + W - 0.45, 2.3, c[2] + D / 2 - 1.8], 0.5, (1.0, 0.72, 0.4), fitting=False)
glow('snowman', [c[0], 2.2, c[2] + D / 2 - 0.6], 0.45, (1.0, 0.75, 0.42))  # the house window
glow('snowman', [c[0] - 2.4, GALLERY + 1.9, z0 + 0.6], 0.2, (0.8, 0.88, 1.0))  # over the blueprint
SNOW_KINDS = ['snowman_hat', 'snowman_carrot', 'snowman_scarf', 'snowman_coal', 'snowman_broom']
snow_dress = [
    prop('snowman_hat', dict(type='cylinder', half_height=0.11, radius=0.15), 0.4, [x0 + 0.3, 2.705, c[2] - 1.6], friction=0.8, restitution=0.05),
    prop('snowman_carrot', dict(type='cylinder', half_height=0.12, radius=0.05), 0.25, [x0 + W - 0.6, 1.07, c[2] + D / 2 - 0.7], friction=0.8, restitution=0.05),
    prop('snowman_scarf', dict(type='box', size=[0.5, 0.06, 0.16]), 0.25, [x0 + 1.4, 0.58, c[2] + D / 2 - 0.45], friction=0.9, restitution=0.02),
    prop('snowman_coal', dict(type='box', size=[0.2, 0.09, 0.14]), 0.3, [x0 + 0.6, 0.945, z0 + 3.0], friction=0.9, restitution=0.02),
    prop('snowman_broom', dict(type='box', size=[0.9, 0.07, 0.07]), 0.5, [x0 + W - 1.3, 0.035, c[2] + 0.4], friction=0.8, restitution=0.05),
]
room('snowman', 'Снеговик', c, [W, H, D], [c[0] + 2.0, 3.9, z0 + 0.1, 0],
     [[c[0] - 2.0, 0.9, c[2] + 0.5], [c[0] - 1.0, GALLERY + 0.9, z0 + 1.0], [c[0] + 2.0, 0.9, c[2] + 0.5], [c[0], 0.9, c[2] + 3.6]], 108, 65,
     'Лепите снежок (смотрите под ноги и жмите E), катайте его по снегу — растёт. Сравнивайте с чертежом над галереей, ставьте шары друг на друга и наряжайте.',
     dict(type='snowman', build=zone(SNOW_BUILD[0], SNOW_BUILD[1], 1.8, 1.8, -0.1, 3.0), yard=zone(c[0], c[2] + 1.1, W - 0.4, D - 2.6, -0.1, 3.0),
          accessories=SNOW_KINDS, faces=snow_faces, gallery=GALLERY), snow_dress)
rooms[-1]['min'] = 2
WING_SNOW = [dict(min=[x0, z0 + 2.2], max=[x0 + W, z0 + D], top=0.0)]

# 24. Curling ("Кёрлинг"): a long sheet of ice, the house at the far end. A team plays a target score alone, or two teams
# play each other: the host starts the second team into the room while the first is warming up. Server:
# Server/src/quest_curling.rs; client: Mod/QuestCurling.cs.
c = [272, 0, -40]; W, H, D = 6, 4.5, 28
shell('curling', c, W, H, D, dict(floor='ice', wall='panel_blue', trim='oak'))
z0 = c[2] - D / 2
DRY = z0 + 5.0  # the ice begins here; before it, dry boards to push off from
solid('delivery_deck', [c[0], 0.015, (z0 + DRY) / 2], [W, 0.03, DRY - z0], 'planks_dark', 'curling')
curl_lines = dict(hog_near=z0 + 9.0, hog_far=z0 + 15.0, tee=z0 + 21.0, back=z0 + 23.0, rings=[0.6, 1.2, 1.83])
stones = []
for k, x in enumerate((-2.4, -1.9, -1.4)):
    stones.append(prop('curling_red', dict(type='cylinder', half_height=0.07, radius=0.2), 1.2, [c[0] + x, 0.10, z0 + 1.6], friction=0.3, restitution=0.4))
for k, x in enumerate((1.4, 1.9, 2.4)):
    stones.append(prop('curling_blue', dict(type='cylinder', half_height=0.07, radius=0.2), 1.2, [c[0] + x, 0.10, z0 + 1.6], friction=0.3, restitution=0.4))
for x in (-2.6, 2.6):
    stones.append(prop('curling_guard', dict(type='cylinder', half_height=0.07, radius=0.2), 1.2, [c[0] + x, 0.10, z0 + 0.5], friction=0.3, restitution=0.4))
place('wooden_bench', 'curling', [c[0] - 2.6, 0.03, z0 + 3.4], 90, height=0.55, solid=True)
place('wooden_bench', 'curling', [c[0] + 2.6, 0.03, z0 + 3.4], -90, height=0.55, solid=True)
# (Boards, bunting, string lights, the scoreboard and the broom rack are the art script's.)
for z in (z0 + 4, z0 + 13, z0 + 22):
    lamp('curling', [c[0], H - 0.6, z], 0.85, (1.0, 0.9, 0.75), fitting=False)
for z in (z0 + 8, z0 + 17, z0 + 26):
    glow('curling', [c[0], H - 0.5, z], 0.35, (1.0, 0.8, 0.55))
room('curling', 'Кёрлинг', c, [W, H, D], [c[0], 3.0, z0 + D - 0.1, 180],
     [[c[0] - 2.0, 0.9, z0 + 2.6], [c[0] - 1.2, 0.9, z0 + 2.6], [c[0] - 2.0, 0.9, z0 + 3.6], [c[0] - 1.2, 0.9, z0 + 3.6],
      [c[0] + 2.0, 0.9, z0 + 2.6], [c[0] + 1.2, 0.9, z0 + 2.6], [c[0] + 2.0, 0.9, z0 + 3.6], [c[0] + 1.2, 0.9, z0 + 3.6]], 150, 90,
     'Возьмите камень, разгонитесь по доскам и отпустите до первой красной линии. Бегите перед камнем — так он скользит дальше.',
     dict(type='curling', sheet=zone(c[0], c[2] + 2.5, W, D - 5.0, -0.2, 1.5), x=c[0], **curl_lines), stones)
rooms[-1]['min'] = 1
WING_ICE = [dict(outline=[[c[0] - W / 2, DRY], [c[0] + W / 2, DRY], [c[0] + W / 2, z0 + D], [c[0] - W / 2, z0 + D]], level=[-0.3, 0.6])]

# Ground of the new rooms that is snow or ice, for the server (quest.json) and the client (wing.json) alike.
NEW_GROUNDS = dict(snow=WING_SNOW, ice=globals().get('WING_ICE', []))
