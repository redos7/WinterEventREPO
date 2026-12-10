"""2.25: the look of «Почтовая суматоха» and «Живые весы» -> Map/QuestWing3.glb.

    /Applications/Blender.app/Contents/MacOS/Blender -b -P Authoring/quest_replace_art.py -- [--samples 96] [--size 2048] [--preview DIR]

Reads Authoring/quest/replace_layout.json (written by quest_replace.py through quest_wing.py) and borrows the wing's
Blender kit (scene, procedural materials, `block`, `bake`) from quest_blender.py without running its build. Each hall
is two baked parts, each with its own 2048 atlas: the shell (floor, walls, ceiling, mouldings) and the fittings (gallery,
stairs, belt, desk, pigeonholes, the wagon's inside, the balance's column, wells and gate frame, sacks, frames, lamps).
Everything is static and lit by the halls' own lamps in the bake; what moves (the beam, the pans' decks, the chains,
the needle, the station clock, the wagon's door, the basket, the gate's bars) is drawn by the client.
Materials here keep metallic low: a metal surface bakes black under a dark sky (the known trap), so brass and iron are
painted as warm and cold dielectrics with a sheen of roughness.
"""
import bpy, bmesh, json, math, pathlib, sys
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[1]
_src = (ROOT / 'Authoring/quest_blender.py').read_text()
# The kit: everything before the build, and the bake function.
_kit = _src[:_src.index('# -------------------------------------------------------------------- build')]
_bake = _src[_src.index('def bake(name, room):'):_src.index('exported = []')]
sys.argv = [a for a in sys.argv if a not in ('--out',)]
exec(compile(_kit, 'quest_blender.py', 'exec'))
exec(compile(_bake, 'quest_blender.py', 'exec'))
OUT = arg('--out3', 'Map/QuestWing3.glb')
layout3 = json.loads((ROOT / 'Authoring/quest/replace_layout.json').read_text())
wing = json.loads((ROOT / 'Mod/Quest/wing.json').read_text())


def _glow(color, strength, base=None, rough=0.45):
    def build(nt, bsdf):
        bsdf.inputs['Base Color'].default_value = (*(base or color), 1)
        bsdf.inputs['Emission Color'].default_value = (*color, 1)
        bsdf.inputs['Emission Strength'].default_value = strength
        bsdf.inputs['Roughness'].default_value = rough
    return build


def _night(nt, bsdf):
    v = coords(nt)
    stars = ramp(nt, noise(nt, v, 95.0, 1.0, 0.3), [(0.0, (0, 0, 0)), (0.73, (0, 0, 0)), (0.76, (1, 1, 1))])
    haze = ramp(nt, noise(nt, v, 0.35, 3.0, 0.5), [(0.3, (0.006, 0.012, 0.035)), (0.7, (0.02, 0.04, 0.09))])
    nt.links.new(mix(nt, haze, stars, 0.85, 'ADD'), bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = 1.6
    bsdf.inputs['Base Color'].default_value = (0.01, 0.015, 0.03, 1)


MATERIALS.update({
    'belt': paint((0.06, 0.055, 0.05), 0.85, 0.0, 0.25),
    'oak': wood(OAK, (0.2, 1.4), 0.45),
    'oak_desk': wood(OAK, (0.12, 1.1), 0.35),
    'pigeon_oak': wood(PINE, (0.25, 1.2), 0.5),
    'rail': wood(DARK, (0.4, 3.0), 0.4),
    'oak_stair': wood(DARK, (0.25, 1.4), 0.5),
    'wagon_floor': wood(DARK, (0.12, 2.2), 0.6),
    'wagon_green': paint((0.05, 0.13, 0.08), 0.55, 0.0, 0.15),
    'cast_iron': paint((0.07, 0.07, 0.075), 0.6, 0.15, 0.25),
    'iron_bolt': paint((0.12, 0.12, 0.12), 0.45, 0.2, 0.2),
    'brass_lo': paint((0.62, 0.44, 0.16), 0.32, 0.25, 0.15),
    'canvas': paint((0.52, 0.46, 0.34), 0.95, 0.0, 0.2),
    'canvas_dark': paint((0.32, 0.28, 0.2), 0.95, 0.0, 0.2),
    'paper': paint((0.84, 0.8, 0.68), 0.9, 0.0, 0.1),
    'red_paint': paint((0.42, 0.05, 0.04), 0.5, 0.0, 0.15),
    'blue_paint': paint((0.06, 0.12, 0.38), 0.5, 0.0, 0.15),
    'green_paint': paint((0.06, 0.3, 0.12), 0.5, 0.0, 0.15),
    'gold_paint': paint((0.62, 0.45, 0.08), 0.45, 0.0, 0.15),
    'glow_warm': _glow((1.0, 0.72, 0.4), 9.0),
    'glow_lamp': _glow((1.0, 0.8, 0.5), 14.0),
    'night': _night,
    'ice_floor': paint((0.16, 0.16, 0.17), 0.7, 0.0, 0.1),
})
DISTRICT = ['red_paint', 'blue_paint', 'green_paint', 'gold_paint']


def bx(parts, material, c, s, bevel=0.0, name='art'):
    """A box by map centre and size."""
    c, s = Vector(c), Vector(s)
    lo, hi = P(c - s / 2), P(c + s / 2)
    return block(name, (min(lo.x, hi.x), min(lo.y, hi.y), min(lo.z, hi.z)), (max(lo.x, hi.x), max(lo.y, hi.y), max(lo.z, hi.z)), material, parts, bevel=bevel)


def cyl(parts, material, c, r, h, axis='y', seg=12, name='art'):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=h)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.location = P(c)
    ob.rotation_euler = {'y': (0, 0, 0), 'x': (0, math.pi / 2, 0), 'z': (math.pi / 2, 0, 0)}[axis]
    me.materials.append(mat(material))
    bpy.context.view_layer.update()
    ob.data.transform(ob.matrix_world)
    ob.matrix_world = ob.matrix_world.Identity(4)
    parts.append(ob)
    return ob


def ball(parts, material, c, r, scale=(1, 1, 1), name='art'):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=7, radius=r)
    for v in bm.verts:
        v.co = Vector((v.co.x * scale[0], v.co.y * scale[2], v.co.z * scale[1]))
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    me.materials.append(mat(material))
    ob.location = P(c)
    bpy.context.view_layer.update()
    ob.data.transform(ob.matrix_world)
    ob.matrix_world = ob.matrix_world.Identity(4)
    parts.append(ob)
    return ob


def shell(room_id, shell_parts):
    r = layout3['rooms'][room_id]
    c, (w, h, d) = r['center'], r['size']
    x0, x1, z0, z1 = c[0] - w / 2, c[0] + w / 2, c[2] - d / 2, c[2] + d / 2
    T = 0.05
    bx(shell_parts, r['floor'], [c[0], -T / 2, c[2]], [w, T, d], name='floor')
    bx(shell_parts, 'plaster', [c[0], h + T / 2, c[2]], [w, T, d], name='ceiling')
    # Walls cut round their openings (north side only in these halls).
    for side, at, along in (('w', x0 - T / 2, 'z'), ('e', x1 + T / 2, 'z'), ('s', z0 - T / 2, 'x'), ('n', z1 + T / 2, 'x')):
        lo, hi = (z0, z1) if along == 'z' else (x0, x1)
        holes = sorted([o for o in r['openings'] if o[0] == side], key=lambda o: o[1])
        spans, start = [], lo
        for _, a0, a1, y0, y1 in holes:
            spans += [(start, a0, 0, h), (a0, a1, 0, y0), (a0, a1, y1, h)]
            start = a1
        spans.append((start, hi, 0, h))
        for a0, a1, y0, y1 in spans:
            if a1 - a0 < 0.01 or y1 - y0 < 0.01:
                continue
            lower = 'panel_oak' if r['wall'] == 'panel_blue' else r['wall']
            for (b0, b1, material) in ((y0, min(y1, 1.1), lower), (max(y0, 1.1), y1, r['wall'])):
                if b1 - b0 < 0.01:
                    continue
                cc = [at, (b0 + b1) / 2, (a0 + a1) / 2] if along == 'z' else [(a0 + a1) / 2, (b0 + b1) / 2, at]
                ss = [T, b1 - b0, a1 - a0] if along == 'z' else [a1 - a0, b1 - b0, T]
                bx(shell_parts, material, cc, ss, name='wall')
    # Skirting, dado rail and cornice; pilasters every ~3 m; beams across.
    for y, hh, depth in ((0.07, 0.14, 0.035), (1.1, 0.07, 0.045), (h - 0.08, 0.16, 0.09)):
        bx(shell_parts, 'trim_oak', [x0 + depth / 2, y, c[2]], [depth, hh, d], 0.008, 'rail')
        bx(shell_parts, 'trim_oak', [x1 - depth / 2, y, c[2]], [depth, hh, d], 0.008, 'rail')
        bx(shell_parts, 'trim_oak', [c[0], y, z0 + depth / 2], [w, hh, depth], 0.008, 'rail')
        bx(shell_parts, 'trim_oak', [c[0], y, z1 - depth / 2], [w, hh, depth], 0.008, 'rail')
    for i in range(1, max(2, round(w / 3.2))):
        x = x0 + w * i / max(2, round(w / 3.2))
        bx(shell_parts, 'oak_beam', [x, h - 0.15, c[2]], [0.2, 0.3, d], 0.01, 'beam')
    return shell_parts


def lamp_fitting(parts, at, top):
    """A pendant: a rod from the ceiling, a brass collar and a lit shade."""
    x, y, z = at
    cyl(parts, 'cast_iron', [x, (y + top) / 2 + 0.2, z], 0.015, top - y - 0.4)
    cyl(parts, 'brass_lo', [x, y + 0.25, z], 0.06, 0.12)
    cyl(parts, 'glow_lamp', [x, y + 0.08, z], 0.22, 0.18, seg=16)


def add_lamp(room, pos, power, color):
    data = bpy.data.lights.new('lamp', 'POINT')
    data.energy = 200 * power
    data.color = color
    data.shadow_soft_size = 0.25
    ob = bpy.data.objects.new('lamp', data)
    ob.location = P(pos)
    scene.collection.objects.link(ob)


# ------------------------------------------------------------------------- the mail hall
def art_mail(fit):
    r = layout3['rooms']['mailrush']
    c, (w, h, d) = r['center'], r['size']
    x0, x1, z0, z1 = c[0] - w / 2, c[0] + w / 2, c[2] - d / 2, c[2] + d / 2
    F = {f['kind']: f for f in layout3['features'] if f['room'] == 'mailrush'}
    holes = [f for f in layout3['features'] if f['room'] == 'mailrush' and f['kind'] == 'pigeonhole']
    # The belt: rollers under its top, legs, a canvas skirt.
    for b in layout3['boxes']:
        if b['room'] == 'mailrush' and b['name'] == 'belt':
            bc, bs = b['center'], b['size']
            for k in range(int(bs[0] / 0.3)):
                cyl(fit, 'cast_iron', [bc[0] - bs[0] / 2 + 0.15 + k * 0.3, bs[1] - 0.04, bc[2]], 0.04, bs[2] - 0.04, axis='z', seg=8)
            for dx in (-bs[0] / 2 + 0.2, bs[0] / 2 - 0.2):
                for dz in (-0.4, 0.4):
                    bx(fit, 'cast_iron', [bc[0] + dx, bs[1] / 2, bc[2] + dz], [0.08, bs[1], 0.08])
    # The chute: a brass tube from the ceiling with a flared mouth, and a sign plate.
    ch = F['chute']['at']
    bottom = F['chute']['bottom']
    cyl(fit, 'brass_lo', [ch[0], (h + bottom) / 2 + 0.1, ch[2]], 0.28, h - bottom, seg=16)
    cyl(fit, 'brass_lo', [ch[0], bottom + 0.05, ch[2]], 0.4, 0.12, seg=16)
    for k in range(4):
        cyl(fit, 'cast_iron', [ch[0], bottom + 0.6 + k * 0.8, ch[2]], 0.3, 0.05, seg=16)
    # The reading lamp over the belt: a long green-shaded lamp on chains.
    rl = F['reading_lamp']['at']
    bx(fit, 'green_paint', [rl[0], rl[1] + 0.12, rl[2]], [2.6, 0.12, 0.5], 0.02)
    bx(fit, 'glow_lamp', [rl[0], rl[1] + 0.04, rl[2]], [2.4, 0.04, 0.35])
    for dx in (-1.1, 1.1):
        cyl(fit, 'cast_iron', [rl[0] + dx, (rl[1] + h) / 2 + 0.1, rl[2]], 0.012, h - rl[1] - 0.2)
    # The return bin's sign post and the desk: drawers, a stamp rack, an ink pad, a brass scale plate.
    dk = F['desk']['at']
    for dx in (-1.1, 1.1):
        bx(fit, 'oak', [dk[0] + dx, 0.45, dk[2] + 0.52], [0.5, 0.75, 0.04], 0.01)
        cyl(fit, 'brass_lo', [dk[0] + dx, 0.5, dk[2] + 0.56], 0.025, 0.05, axis='z', seg=8)
    bx(fit, 'brass_lo', [dk[0] - 0.55, dk[1] + 0.005, dk[2] - 0.05], [0.8, 0.02, 0.8])
    bx(fit, 'oak', [dk[0] + 0.75, dk[1] + 0.18, dk[2] - 0.42], [0.9, 0.36, 0.12], 0.01)
    for k in range(5):
        cyl(fit, 'cast_iron', [dk[0] + 0.4 + k * 0.17, dk[1] + 0.42, dk[2] - 0.42], 0.025, 0.12, seg=8)
    bx(fit, 'red_paint', [dk[0] + 1.15, dk[1] + 0.01, dk[2] + 0.1], [0.22, 0.02, 0.14])
    # The notice board behind the desk.
    bx(fit, 'cast_iron', [dk[0], 1.95, z0 + 0.03], [2.3, 1.45, 0.04])
    bx(fit, 'trim_oak', [dk[0], 1.95, z0 + 0.05], [2.4, 1.55, 0.02])
    # The gallery: posts under the deck, a fascia, a lamp over each pigeonhole; brass district plates.
    gx = min(hl['at'][0] for hl in holes) - 0.5
    for z in [z0 + 0.3 + k * (d - 0.6) / 5 for k in range(6)]:
        bx(fit, 'cast_iron', [gx + 0.15, 1.2, z], [0.14, 2.4, 0.14], 0.01)
    bx(fit, 'trim_oak', [gx + 0.04, 2.38, c[2]], [0.08, 0.24, d])
    for k, hl in enumerate(holes):
        a = hl['at']
        bx(fit, DISTRICT[k], [a[0] + 0.45, a[1] + 1.05, a[2]], [0.04, 0.3, 1.1])
        bx(fit, DISTRICT[k], [a[0] - 0.43, a[1] - 0.35, a[2]], [0.03, 0.3, 1.0])
        lamp_fitting(fit, [a[0] + 0.3, a[1] + 2.1, a[2]], h)
    # Sorting frames on the west wall: shelves of pigeonholes with letters in them.
    for k in range(3):
        fx = x0 + 0.25
        fz = c[2] + 2.2 + k * 0.0
        for row in range(5):
            bx(fit, 'pigeon_oak', [fx, 0.9 + row * 0.38, z1 - 2.6 - k * 1.6], [0.5, 0.03, 1.5])
        for col in range(6):
            bx(fit, 'pigeon_oak', [fx, 1.66, z1 - 3.32 - k * 1.6 + col * 0.29], [0.5, 1.55, 0.03])
        for row in range(4):
            for col in range(5):
                if (row * 7 + col * 3 + k) % 3:
                    bx(fit, 'paper', [fx + 0.05, 1.0 + row * 0.38, z1 - 3.18 - k * 1.6 + col * 0.29], [0.3, 0.12, 0.2])
    # Canvas sacks along the walls; a hand trolley of parcels.
    for k, (sx, sz) in enumerate(((x0 + 1.0, z0 + 1.0), (x0 + 1.7, z0 + 0.8), (x0 + 1.3, z0 + 1.6), (c[0] + 3.0, z1 - 0.7), (c[0] + 3.8, z1 - 0.6), (x1 - 4.6, z0 + 0.7))):
        ball(fit, 'canvas' if k % 2 else 'canvas_dark', [sx, 0.32, sz], 0.38, (1.0, 0.85, 0.9))
        cyl(fit, 'canvas_dark', [sx, 0.68, sz], 0.1, 0.12, seg=8)
    for k in range(5):
        bx(fit, 'paper' if k % 2 else 'canvas', [c[0] - 2.2 + (k % 2) * 0.4, 0.2 + k * 0.22, z1 - 0.8], [0.42, 0.2, 0.34], 0.01)
    # The mail wagon's inside, seen through its door: planked walls, a lantern, pigeonholes, a window on the night.
    wg = F['wagon']
    a, ww, hh, dd = wg['at'], wg['width'], wg['height'], wg['depth']
    back = a[2] + dd
    bx(fit, 'wagon_green', [a[0], a[1] + hh / 2 + 0.3, back - 0.05], [ww + 1.6, hh + 0.6, 0.05])
    for sx in (-1, 1):
        bx(fit, 'wagon_green', [a[0] + sx * (ww / 2 + 0.75), a[1] + hh / 2 + 0.3, (a[2] + back) / 2], [0.05, hh + 0.6, dd])
    bx(fit, 'wagon_green', [a[0], a[1] + hh + 0.6, (a[2] + back) / 2], [ww + 1.6, 0.05, dd])
    bx(fit, 'wagon_floor', [a[0], a[1] - 0.02, (a[2] + back) / 2], [ww + 1.6, 0.04, dd])
    bx(fit, 'night', [a[0] + 1.2, a[1] + 1.2, back - 0.08], [0.9, 0.6, 0.02])
    bx(fit, 'trim_oak', [a[0] + 1.2, a[1] + 1.2, back - 0.09], [1.0, 0.7, 0.01])
    for row in range(3):
        bx(fit, 'pigeon_oak', [a[0] - 1.0, a[1] + 0.8 + row * 0.4, back - 0.25], [1.4, 0.03, 0.4])
    for sx in (-1, 1):
        bx(fit, 'brass_lo', [a[0] + sx * ww / 2, a[1] + hh / 2, a[2] - 0.08], [0.08, hh, 0.08])
    bx(fit, 'brass_lo', [a[0], a[1] + hh + 0.04, a[2] - 0.08], [ww + 0.16, 0.08, 0.08])
    bx(fit, 'cast_iron', [a[0], a[1] - 0.05, a[2] - 0.1], [ww + 0.2, 0.1, 0.25])
    lamp_fitting(fit, [a[0] - 0.4, a[1] + hh - 0.1, (a[2] + back) / 2], a[1] + hh + 0.6)
    add_lamp('mailrush', [a[0], a[1] + hh - 0.3, (a[2] + back) / 2], 0.5, (1.0, 0.75, 0.45))
    # Pendants where the hall's lamps hang.
    for l in wing['lights']:
        p = l['position']
        if x0 < p[0] < x1 and z0 < p[2] < z1 and abs(p[0] - rl[0]) > 0.5:
            lamp_fitting(fit, p, h)


# ------------------------------------------------------------------------- the scales hall
def art_scales(fit):
    r = layout3['rooms']['scales']
    c, (w, h, d) = r['center'], r['size']
    x0, x1, z0, z1 = c[0] - w / 2, c[0] + w / 2, c[2] - d / 2, c[2] + d / 2
    F = {f['kind']: f for f in layout3['features'] if f['room'] == 'scales'}
    bal = F['balance']
    pv, arm, pan = bal['at'], bal['arm'], bal['pan']
    # The column: a fluted cast-iron pillar on a stepped stone plinth, a bracket head.
    bx(fit, 'stone_carved', [pv[0], 0.15, pv[2]], [1.6, 0.3, 1.6], 0.02)
    bx(fit, 'stone_carved', [pv[0], 0.4, pv[2]], [1.2, 0.2, 1.2], 0.02)
    for k in range(8):
        a = k * math.pi / 4
        cyl(fit, 'cast_iron', [pv[0] + 0.3 * math.cos(a), 3.1, pv[2] + 0.3 * math.sin(a)], 0.07, 5.4, seg=8)
    bx(fit, 'cast_iron', [pv[0], pv[1] - 0.45, pv[2]], [0.9, 0.3, 0.9], 0.03)
    bx(fit, 'brass_lo', [pv[0], pv[1] - 0.25, pv[2]], [0.5, 0.1, 0.5], 0.02)
    # Wells round the pans: iron frames flush with the floor, dark pits, brass corner caps; a scale painted on the floor.
    for sx in (-1, 1):
        px = pv[0] + sx * arm
        for dx, dz, sw, sd in ((0, pan / 2 + 0.1, pan + 0.4, 0.2), (0, -pan / 2 - 0.1, pan + 0.4, 0.2), (pan / 2 + 0.1, 0, 0.2, pan), (-pan / 2 - 0.1, 0, 0.2, pan)):
            bx(fit, 'cast_iron', [px + dx, 0.015, pv[2] + dz], [sw, 0.03, sd])
        for dx in (-1, 1):
            for dz in (-1, 1):
                bx(fit, 'brass_lo', [px + dx * (pan / 2 + 0.1), 0.04, pv[2] + dz * (pan / 2 + 0.1)], [0.2, 0.05, 0.2], 0.01)
        # Hazard chevrons on the floor round the well (yellow-black).
        for k in range(8):
            bx(fit, 'gold_paint' if k % 2 else 'cast_iron', [px - pan / 2 + 0.2 + k * (pan - 0.4) / 7, 0.006, pv[2] + pan / 2 + 0.35], [0.32, 0.01, 0.12])
    # The gallery: posts, fascia, the rail's balusters (the rail box itself is drawn as a solid oak rail).
    for b in layout3['boxes']:
        if b['room'] == 'scales' and b['name'] in ('gallery', 'rail'):
            bc, bs = b['center'], b['size']
            if b['name'] == 'gallery':
                for k in range(7):
                    bx(fit, 'cast_iron', [x0 + 1.5 + k * (w - 3) / 6, bc[1] / 2, bc[2] + bs[2] / 2 - 0.15], [0.16, bc[1], 0.16], 0.01)
    # Weights rack by the north wall, the basket's pulley gallows, the gate's stone frame.
    gate = F['gate']['at']
    for sx in (-1, 1):
        bx(fit, 'stone_carved', [gate[0] - 3.5 + sx * 1.75, 1.8, z1 - 0.25], [0.5, 3.6, 0.5], 0.03)
    bx(fit, 'stone_carved', [gate[0] - 3.5, 3.75, z1 - 0.25], [4.0, 0.4, 0.5], 0.03)
    bx(fit, 'night', [gate[0] - 3.5, 1.6, z1 - 0.03], [3.0, 3.2, 0.02])
    bx(fit, 'cast_iron', [pv[0] + 3.2, 6.6, z1 - 0.6], [0.2, 0.2, 1.2])
    cyl(fit, 'brass_lo', [pv[0] + 3.2, 6.45, z1 - 0.9], 0.18, 0.1, axis='x', seg=14)
    for k in range(6):
        bx(fit, 'oak', [pv[0] - 6.5 + k * 0.8, 0.55, z1 - 0.35], [0.6, 0.06, 0.45])
    bx(fit, 'oak', [pv[0] - 4.5, 0.28, z1 - 0.35], [4.9, 0.05, 0.5])
    # Mail sacks heaped in a corner (the cargo comes from here), a hand truck, a chalk board.
    for k, (sx, sz) in enumerate(((x1 - 1.0, z0 + 3.2), (x1 - 1.7, z0 + 3.0), (x1 - 1.3, z0 + 3.8), (x1 - 0.9, z0 + 4.4))):
        ball(fit, 'canvas' if k % 2 else 'canvas_dark', [sx, 0.34, sz], 0.4, (1.0, 0.85, 0.9))
    bx(fit, 'cast_iron', [x1 - 0.05, 1.8, c[2] + 2.0], [0.04, 1.3, 2.4])
    # Pendants where the hall's lamps hang; a tall lamp standard on the gallery by the gauge.
    for l in wing['lights']:
        p = l['position']
        if x0 < p[0] < x1 and z0 < p[2] < z1:
            lamp_fitting(fit, p, h)
    gg = F['gauge']['at']
    cyl(fit, 'cast_iron', [gg[0] + 1.3, 3.0 + 1.0, gg[2] + 0.3], 0.04, 2.0, seg=8)
    cyl(fit, 'glow_lamp', [gg[0] + 1.3, 5.05, gg[2] + 0.3], 0.16, 0.18, seg=12)


# ------------------------------------------------------------------------- build, bake, export
exported = []
for room_id, art in (('mailrush', art_mail), ('scales', art_scales)):
    shell_parts, fit = [], []
    shell(room_id, shell_parts)
    for b in layout3['boxes']:
        if b['room'] == room_id:
            bx(fit, b['material'], b['center'], b['size'], 0.0 if min(b['size']) < 0.06 else 0.015, b['name'])
    art(fit)
    for l in wing['lights']:
        p = l['position']
        r = layout3['rooms'][room_id]
        if abs(p[0] - r['center'][0]) < r['size'][0] / 2 and abs(p[2] - r['center'][2]) < r['size'][2] / 2:
            add_lamp(room_id, p, l['power'], l['color'])
    bpy.context.view_layer.update()
    if PREVIEW:
        continue
    exported.append(bake(room_id, dict(parts=shell_parts)))
    exported.append(bake(room_id + '_fit', dict(parts=fit)))

if PREVIEW:
    out = pathlib.Path(PREVIEW)
    out.mkdir(parents=True, exist_ok=True)
    scene.render.resolution_x, scene.render.resolution_y = 960, 540
    scene.cycles.samples = min(SAMPLES, 48)
    shots = [('mail-a', (178.5, 1.7, -8.0), (192, 1.6, 2)), ('mail-b', (202.0, 4.0, 4.0), (183, 1.0, -3)),
             ('scales-a', (191.0, 2.0, -30.0), (203, 2.5, -40)), ('scales-b', (200.0, 4.6, -46.0), (200, 1.5, -33))]
    for name, at, look in shots:
        cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
        cam.data.lens = 16
        scene.collection.objects.link(cam)
        cam.location = P(at)
        cam.rotation_euler = (P(look) - P(at)).to_track_quat('-Z', 'Y').to_euler()
        scene.camera = cam
        scene.render.filepath = str(out / (name + '.png'))
        bpy.ops.render.render(write_still=True)
    raise SystemExit

for l in list(bpy.data.objects):
    if l.type in ('LIGHT', 'CAMERA'):
        bpy.data.objects.remove(l, do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
for o in exported:
    o.select_set(True)
target = ROOT / OUT
bpy.ops.export_scene.gltf(filepath=str(target), export_format='GLB', use_selection=True, export_yup=True, export_apply=False,
                          export_image_format='JPEG', export_jpeg_quality=84, export_texcoords=True, export_normals=True,
                          export_materials='EXPORT', export_cameras=False, export_lights=False, export_extras=True)
print('EXPORTED', target, round(target.stat().st_size / 1048576, 1), 'MB,', len(exported), 'objects')
