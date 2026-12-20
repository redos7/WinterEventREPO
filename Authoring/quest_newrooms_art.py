# 2.25 second pass: the look of the three new rooms, built inside the quest wing's Blender bake.
#
# Run by quest_blender.py (exec, in its namespace) after the shells, solids and dressing of a build that has these
# rooms. Everything here is visual only — the collision boxes stay quest_newrooms.py's (where a model was replaced
# its box remains as a ghost there). What is added to a room's `parts` is baked with the room's light into its one
# atlas and drawn as one mesh; what is added to its `dressing` is a generated model lit in real time.
#
#   Сейф     a strongroom (riveted steel, a wall of brass deposit boxes, a deed-box stack under a banker's lamp,
#            a strongbox, a riveted surround round the safe) and a cramped records room (green enamel, built-in card
#            drawers, framed manual pages under picture lamps, a clerk's desk with pigeonholes, a card-index tower,
#            a library ladder, the speaking tube through the wall, the gauge's pipe).
#   Снеговик a courtyard at night under a glass roof (iron glazing bars, stars, snow along the glass), brick house
#            walls with a lit window, a picket fence, drifts, a street clock, a fir in a planter, a sled, wall
#            lanterns, a balustraded gallery, the blueprint board and the snowman's wardrobe rack.
#   Кёрлинг  a rink hall: white dasher boards with a red cap, bunting and string lights across, a festive banner,
#            the scoreboard's frame, a broom rack.
# Coordinates below are map metres (x, y up, z) and repeat quest_newrooms.py's numbers.
import math as _m

NEW_ROOMS = ('safe', 'snowman', 'curling')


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
    col = mix(nt, haze, stars, 0.85, 'ADD')
    nt.links.new(col, bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = 1.6
    bsdf.inputs['Base Color'].default_value = (0.01, 0.015, 0.03, 1)
    bsdf.inputs['Roughness'].default_value = 0.08


MATERIALS.update({
    'vault_tiles': checker((0.3, 0.27, 0.2), (0.018, 0.05, 0.032), 0.5, 0.22),
    'steel_plate': paint((0.19, 0.2, 0.21), 0.42, 0.85, 0.2),
    'enamel_green': paint((0.025, 0.14, 0.085), 0.22, 0.0, 0.06),
    'brass_dark': paint((0.5, 0.35, 0.13), 0.35, 1.0, 0.18),
    'japanned': paint((0.03, 0.028, 0.03), 0.3, 0.3, 0.12),
    'paper_cream': paint((0.82, 0.77, 0.62), 0.9, 0.0, 0.1),
    'ledger_red': paint((0.35, 0.05, 0.04), 0.6), 'ledger_green': paint((0.05, 0.22, 0.1), 0.6),
    'ledger_blue': paint((0.05, 0.1, 0.3), 0.6),
    'glow_green': _glow((0.2, 0.9, 0.4), 1.2, (0.02, 0.3, 0.12), 0.15),
    'glow_warm': _glow((1.0, 0.72, 0.4), 9.0),
    'glow_tube': _glow((1.0, 0.86, 0.62), 14.0),
    'glow_window': _glow((1.0, 0.66, 0.3), 4.5, (0.9, 0.6, 0.3)),
    'glow_clock': _glow((1.0, 0.93, 0.78), 2.2, (0.9, 0.88, 0.8)),
    'night_glass': _night,
    'boards_white': paint((0.84, 0.85, 0.86), 0.35, 0.0, 0.05),
    'rink_red': paint((0.62, 0.06, 0.05), 0.4), 'rink_blue': paint((0.06, 0.16, 0.52), 0.4),
    'flag_red': paint((0.7, 0.06, 0.05), 0.7), 'flag_white': paint((0.85, 0.85, 0.82), 0.7),
    'flag_green': paint((0.05, 0.4, 0.15), 0.7), 'flag_gold': paint((0.85, 0.6, 0.12), 0.6),
    'bulb_warm': _glow((1.0, 0.8, 0.5), 12.0), 'bulb_red': _glow((1.0, 0.15, 0.08), 10.0),
    'bulb_green': _glow((0.2, 1.0, 0.3), 10.0), 'bulb_gold': _glow((1.0, 0.72, 0.18), 10.0),
    'bulb_blue': _glow((0.3, 0.5, 1.0), 10.0),
    'blueprint': paint((0.03, 0.08, 0.22), 0.8), 'fir_green': paint((0.03, 0.13, 0.06), 0.85, 0.0, 0.2),
    'wire_black': paint((0.02, 0.02, 0.02), 0.6),
    'banner_red': paint((0.45, 0.04, 0.05), 0.75, 0.0, 0.1),
})


# ------------------------------------------------------------------ helpers (map coordinates)
def bx(parts, material, c, s, bevel=0.0, name='art'):
    """A box by centre and size in map coordinates (x, y up, z)."""
    lo = (c[0] - s[0] / 2, c[2] - s[2] / 2, c[1] - s[1] / 2)
    hi = (c[0] + s[0] / 2, c[2] + s[2] / 2, c[1] + s[1] / 2)
    return block(name, lo, hi, material, parts, bevel=bevel)


def _object(name, bm, material, parts):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    me.materials.append(mat(material))
    parts.append(ob)
    return ob


def cyl(parts, material, c, r, h, axis='y', seg=12, r2=None, name='art'):
    """A cylinder (or cone with r2) centred at c along a map axis."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
    if axis == 'x':
        bmesh.ops.rotate(bm, verts=bm.verts, matrix=__import__('mathutils').Matrix.Rotation(_m.pi / 2, 3, 'Y'))
    elif axis == 'z':
        bmesh.ops.rotate(bm, verts=bm.verts, matrix=__import__('mathutils').Matrix.Rotation(_m.pi / 2, 3, 'X'))
    bmesh.ops.translate(bm, verts=bm.verts, vec=P(c))
    return _object(name, bm, material, parts)


def ball(parts, material, c, r, scale=(1, 1, 1), seg=10, name='art'):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(4, seg // 2), radius=r)
    for v in bm.verts:
        v.co = Vector((v.co.x * scale[0], v.co.y * scale[2], v.co.z * scale[1]))
    bmesh.ops.translate(bm, verts=bm.verts, vec=P(c))
    return _object(name, bm, material, parts)


def tri(parts, material, a, b, c, name='flag'):
    bm = bmesh.new()
    vs = [bm.verts.new(P(p)) for p in (a, b, c)]
    bm.faces.new(vs)
    bm.faces.new(list(reversed([bm.verts.new(P(p)) for p in (a, b, c)])))
    return _object(name, bm, material, parts)


def bar(parts, material, a, b, r, seg=6, name='art'):
    """A round bar from map point a to map point b."""
    A, B = P(a), P(b)
    d = B - A
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d.length)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bmesh.ops.rotate(bm, verts=bm.verts, matrix=q.to_matrix())
    bmesh.ops.translate(bm, verts=bm.verts, vec=(A + B) / 2)
    return _object(name, bm, material, parts)


def model(room, name, at, yaw, height, decimate=None, tint=None):
    """A generated model placed like dress() does, optionally decimated (to keep the room's triangle budget)."""
    src = asset(name)
    if src is None:
        return None
    data = src.data
    if decimate:
        key = name + '@' + str(decimate)
        if key not in cache:
            tmp = bpy.data.objects.new('dec', src.data.copy())
            scene.collection.objects.link(tmp)
            mod = tmp.modifiers.new('d', 'DECIMATE')
            mod.ratio = decimate
            bpy.context.view_layer.objects.active = tmp
            for o in bpy.context.view_layer.objects:
                o.select_set(False)
            tmp.select_set(True)
            bpy.ops.object.modifier_apply(modifier='d')
            cache[key] = tmp.data
            bpy.data.objects.remove(tmp, do_unlink=True)
        data = cache[key]
    ob = bpy.data.objects.new(name, data)
    scene.collection.objects.link(ob)
    w, depth, h = src['asset_size']
    k = height / h
    ob.scale = (k, k, k)
    ob.rotation_euler = (0, 0, _m.radians(180 - yaw))
    ob.location = P(at)
    ob['room'] = room
    rooms[room]['dressing'].append(ob)
    return ob


def drop(room, *names):
    """Take a shell's own parts (ceiling, beams, a solid drawn plain) out of the bake."""
    keep = []
    for p in rooms[room]['parts']:
        if p.name.split('.')[0] in names:
            bpy.data.objects.remove(p, do_unlink=True)
        else:
            keep.append(p)
    rooms[room]['parts'][:] = keep  # in place: callers hold the list


def lamp_fitting(parts, at, drop_to, shade='glow_warm'):
    """A ceiling fitting: rod, brass cap, a glowing glass globe (cheap: ~120 triangles)."""
    x, y, z = at
    bar(parts, 'trim_iron', (x, y, z), (x, drop_to + 0.12, z), 0.012)
    cyl(parts, 'brass', (x, drop_to + 0.1, z), 0.09, 0.05, seg=10, r2=0.03)
    ball(parts, shade, (x, drop_to, z), 0.1, seg=8)


# ------------------------------------------------------------------ Сейф
def art_safe(P_):
    parts = rooms['safe']['parts']
    c = [250, 0, -25]; W, H, D = 12, 4, 8
    x0, x1, z0, z1 = c[0] - W / 2, c[0] + W / 2, c[2] - D / 2, c[2] + D / 2
    wall = c[0] - 1.0 - 0.15           # the partition's vault face
    arc = c[0] - 1.0 + 0.15            # its archive face
    # --- the strongroom
    bx(parts, 'vault_tiles', [(x0 + wall) / 2, 0.003, c[2]], [wall - x0, 0.006, D])
    # Riveted steel plating on the west wall and the partition, in panels with seams.
    for face_x, sgn in ((x0 + 0.012, 1), (wall - 0.012, -1)):
        for i in range(6):
            za, zb = z0 + i * D / 6 + 0.006, z0 + (i + 1) * D / 6 - 0.006
            for ya, yb in ((0.15, 1.2), (1.22, 2.6), (2.62, H - 0.17)):
                bx(parts, 'steel_plate', [face_x, (ya + yb) / 2, (za + zb) / 2], [0.024, yb - ya, zb - za])
                for yy in (ya + 0.06, yb - 0.06):
                    for k in range(5):
                        bx(parts, 'trim_iron', [face_x + sgn * 0.015, yy, za + 0.08 + k * (zb - za - 0.16) / 4], [0.012, 0.03, 0.03])
    # The safe's riveted surround: two pillars and a lintel of black iron, brass bands.
    sz0, sz1 = c[2] - 1.2, c[2] + 1.2
    for zz in (sz0 - 0.12, sz1 + 0.12):
        bx(parts, 'trim_iron', [x0 + 0.42, 1.05, zz], [0.84, 2.1, 0.24], bevel=0.02)
        for yy in (0.3, 1.0, 1.7):
            bx(parts, 'brass', [x0 + 0.845, yy, zz], [0.012, 0.05, 0.25])
    bx(parts, 'trim_iron', [x0 + 0.42, 2.2, c[2]], [0.84, 0.22, 2.64], bevel=0.02)
    bx(parts, 'brass', [x0 + 0.845, 2.2, c[2]], [0.012, 0.06, 2.4])
    # A wall of deposit boxes on the north wall (built in: their doors stand 5 cm proud), brass doors with
    # number plates and keyholes; in front of the old shelf's box, a deposit cabinet as deep as that box.
    def boxes(face_z, sgn, xa, xb, ya, yb, cols, rows):
        bx(parts, 'japanned', [(xa + xb) / 2, (ya + yb) / 2, face_z + sgn * 0.01], [xb - xa + 0.04, yb - ya + 0.04, 0.02])
        w, h = (xb - xa) / cols, (yb - ya) / rows
        for i in range(cols):
            for j in range(rows):
                cx, cy = xa + (i + 0.5) * w, ya + (j + 0.5) * h
                bx(parts, 'steel_plate' if (i * 7 + j * 3) % 5 else 'brass_dark', [cx, cy, face_z + sgn * 0.035], [w - 0.025, h - 0.025, 0.03])
                bx(parts, 'brass', [cx, cy + h * 0.18, face_z + sgn * 0.052], [w * 0.35, h * 0.14, 0.004])
                bx(parts, 'japanned', [cx + w * 0.3, cy - h * 0.1, face_z + sgn * 0.052], [0.018, 0.03, 0.004])
    boxes(z1, -1, x0 + 0.1, x0 + 1.05, 0.12, 2.9, 4, 11)
    boxes(z1, -1, x0 + 2.95, wall - 0.15, 0.12, 2.9, 7, 11)
    boxes(z0, 1, x0 + 0.1, wall - 0.15, 1.3, 2.9, 15, 6)
    # The deposit cabinet (the ghost shelf's box: x 245.15..246.85, z -21.55..-21.15, 2.2 high).
    bx(parts, 'enamel_green', [x0 + 2.0, 1.1, z1 - 0.3], [1.68, 2.2, 0.5], bevel=0.015)
    bx(parts, 'brass', [x0 + 2.0, 2.22, z1 - 0.3], [1.74, 0.05, 0.56])
    for i in range(5):
        for j in range(7):
            cx, cy = x0 + 2.0 - 0.66 + i * 0.33, 0.28 + j * 0.28
            bx(parts, 'brass_dark', [cx, cy, z1 - 0.56], [0.29, 0.24, 0.025])
            bx(parts, 'japanned', [cx, cy + 0.05, z1 - 0.575], [0.1, 0.035, 0.004])
            cyl(parts, 'brass', [cx + 0.1, cy - 0.04, z1 - 0.58], 0.012, 0.02, axis='z', seg=6)
    # The deed-box stack under the banker's lamp (the ghost trunk stack: 1.34 x 1.15, 1.2 high).
    sx, sz = x0 + 1.4, z0 + 0.5
    for k, (w, h, d, dx) in enumerate(((1.3, 0.42, 1.1, 0.0), (1.18, 0.4, 0.98, 0.04), (1.0, 0.36, 0.86, -0.05))):
        y = sum(t[1] for t in ((1.3, 0.42), (1.18, 0.4), (1.0, 0.36))[:k])
        bx(parts, 'japanned', [sx + dx, y + h / 2, sz], [w, h - 0.01, d], bevel=0.012)
        bx(parts, 'brass', [sx + dx, y + h * 0.62, sz + d / 2 + 0.004], [w * 0.5, 0.035, 0.006])
        bx(parts, 'paper_cream', [sx + dx - w * 0.3, y + h * 0.4, sz + d / 2 + 0.004], [0.16, 0.08, 0.004])
        cyl(parts, 'brass', [sx + dx + w / 2 + 0.01, y + h * 0.6, sz], 0.012, 0.18, axis='z', seg=6)
    # The banker's lamp: brass foot and stem, an emerald shade over a lit bulb.
    ly = 1.18
    cyl(parts, 'brass', [sx + 0.1, ly + 0.015, sz + 0.15], 0.09, 0.03, seg=12)
    bar(parts, 'brass', [sx + 0.1, ly, sz + 0.15], [sx + 0.1, ly + 0.36, sz + 0.15], 0.012)
    bar(parts, 'brass', [sx + 0.1, ly + 0.36, sz + 0.15], [sx + 0.1, ly + 0.36, sz + 0.27], 0.01)
    bx(parts, 'glow_green', [sx + 0.1, ly + 0.36, sz + 0.27], [0.4, 0.08, 0.17], bevel=0.02)
    bx(parts, 'glow_warm', [sx + 0.1, ly + 0.31, sz + 0.27], [0.3, 0.02, 0.09])
    # Papers fanned under the lamp.
    for k in range(4):
        bx(parts, 'paper_cream', [sx - 0.25 + k * 0.08, ly + 0.002 + k * 0.002, sz + 0.2 - k * 0.04], [0.22, 0.003, 0.3])
    # The strongbox where the crate stood (0.7 x 0.7): iron, banded, a brass lock plate.
    bxx, bzz = x0 + 3.9, z0 + 0.55
    bx(parts, 'steel_plate', [bxx, 0.3, bzz], [0.62, 0.6, 0.56], bevel=0.02)
    for dx in (-0.22, 0.0, 0.22):
        bx(parts, 'trim_iron', [bxx + dx, 0.3, bzz], [0.05, 0.62, 0.58])
    bx(parts, 'brass', [bxx, 0.42, bzz + 0.285], [0.12, 0.16, 0.012])
    # The vault's ceiling: iron girders with rivets instead of oak.
    drop('safe', 'beam')
    for i in range(4):
        zz = z0 + D * (i + 0.5) / 4
        bx(parts, 'trim_iron', [(x0 + x1) / 2, H - 0.06, zz], [W, 0.12, 0.2])
        bx(parts, 'trim_iron', [(x0 + x1) / 2, H - 0.18, zz], [W, 0.04, 0.32])
    # Ceiling fittings over the safe (the real-time lamp) and the archive's two.
    lamp_fitting(parts, [x0 + 1.9, H, c[2]], 3.3)
    lamp_fitting(parts, [c[0] + 1.6, H, c[2]], 3.3)
    lamp_fitting(parts, [c[0] + 4.4, H, c[2]], 3.3)
    # --- the speaking tube: a brass pipe through the partition, a horn on each side at head height.
    ty, tz = 2.05, c[2] - 2.3
    bar(parts, 'brass', [wall - 0.12, ty, tz], [arc + 0.12, ty, tz], 0.045, seg=10)
    for xx in (wall - 0.03, arc + 0.03):
        cyl(parts, 'brass_dark', [xx, ty, tz], 0.08, 0.03, axis='x', seg=12)
    bar(parts, 'brass', [arc + 0.05, ty, tz], [arc + 0.05, H - 0.05, tz], 0.03, seg=8)
    bar(parts, 'brass', [arc + 0.05, H - 0.05, tz], [x1 - 0.1, H - 0.05, tz], 0.03, seg=8)
    if model('safe', 'speaking_horn', [arc + 0.02, ty - 0.25, tz], -90, 0.55) is None:
        cyl(parts, 'brass', [arc + 0.2, ty, tz], 0.04, 0.3, axis='x', r2=0.16, seg=14)
    if model('safe', 'speaking_horn', [wall - 0.02, ty - 0.25, tz], 90, 0.55) is None:
        cyl(parts, 'brass', [wall - 0.2, ty, tz], 0.16, 0.3, axis='x', r2=0.04, seg=14)
    # --- the records room
    bx(parts, 'damask_red', [c[0] + 2.9, 0.004, c[2]], [5.2, 0.006, 1.3])
    # Built-in card drawers along the lower walls (fronts 4 cm proud), under the framed pages.
    def drawers(face_z, sgn, xa, xb):
        bx(parts, 'trim_oak', [(xa + xb) / 2, 0.66, face_z + sgn * 0.03], [xb - xa + 0.06, 0.05, 0.06])
        n = int((xb - xa) / 0.36)
        w = (xb - xa) / n
        for i in range(n):
            for j in range(2):
                cx, cy = xa + (i + 0.5) * w, 0.24 + j * 0.27
                bx(parts, 'cabinet', [cx, cy, face_z + sgn * 0.02], [w - 0.02, 0.23, 0.04])
                bx(parts, 'paper_cream', [cx, cy + 0.05, face_z + sgn * 0.042], [0.09, 0.05, 0.003])
                bx(parts, 'brass', [cx, cy - 0.04, face_z + sgn * 0.048], [0.07, 0.018, 0.016])
    drawers(z1, -1, arc + 0.25, x1 - 0.2)
    drawers(z0, 1, arc + 0.25, x1 - 0.2)
    # The manual's frames: dark oak round where the cream sheets hang; a brass picture lamp over each.
    pages = [[c[0] + 1.0, 1.55, z1 - 0.08, 180], [c[0] + 4.0, 1.55, z1 - 0.08, 180],
             [c[0] + 1.0, 1.55, z0 + 0.08, 0], [c[0] + 4.0, 1.55, z0 + 0.08, 0], [x1 - 0.08, 1.55, c[2] - 2.0, -90]]
    for x, y, z, yaw in pages:
        n = Vector((_m.sin(_m.radians(yaw)), 0, _m.cos(_m.radians(yaw))))
        t = Vector((n.z, 0, -n.x))  # along the wall
        base = Vector((x, y, z)) - n * 0.065
        def at(u, v, out):
            p = base + t * u + n * out
            return [p.x, y + v, p.z]
        def wbox(u, v, out, su, sv, so, m):
            size = [abs(t.x) * su + abs(n.x) * so, sv, abs(t.z) * su + abs(n.z) * so]
            bx(parts, m, at(u, v, out), size)
        wbox(0, 0, 0.012, 1.8, 1.46, 0.024, 'japanned')
        for u, v, su, sv in ((0, 0.74, 1.96, 0.09), (0, -0.74, 1.96, 0.09), (-0.93, 0, 0.09, 1.56), (0.93, 0, 0.09, 1.56)):
            wbox(u, v, 0.03, su, sv, 0.05, 'trim_oak')
        # The picture lamp: arm and a glowing tube under a brass hood.
        bar(parts, 'brass', at(-0.25, 0.8, 0.0), at(-0.25, 0.9, 0.22), 0.01)
        bar(parts, 'brass', at(0.25, 0.8, 0.0), at(0.25, 0.9, 0.22), 0.01)
        wbox(0, 0.92, 0.24, 0.8, 0.05, 0.09, 'brass')
        wbox(0, 0.88, 0.25, 0.7, 0.02, 0.04, 'glow_tube')
    # The clerk's desk where the telegraph desk stood (2.0 x 1.0, the box 1.3 high): pedestals, top, pigeonholes.
    dx, dz = c[0] + 2.6, c[2] + 0.2
    for side in (-0.72, 0.72):
        bx(parts, 'cabinet', [dx + side, 0.38, dz], [0.52, 0.76, 0.92], bevel=0.01)
        for j in range(3):
            bx(parts, 'drawer', [dx + side, 0.15 + j * 0.24, dz + 0.465], [0.46, 0.2, 0.02])
            bx(parts, 'brass', [dx + side, 0.15 + j * 0.24, dz + 0.48], [0.08, 0.02, 0.012])
    bx(parts, 'trim_oak', [dx, 0.78, dz], [2.0, 0.05, 1.0], bevel=0.008)
    bx(parts, 'ledger_green', [dx + 0.1, 0.806, dz + 0.1], [1.2, 0.004, 0.6])
    bx(parts, 'cabinet', [dx, 1.05, dz - 0.38], [1.96, 0.5, 0.24])
    for i in range(8):
        for j in range(2):
            bx(parts, 'japanned', [dx - 0.86 + i * 0.245, 0.93 + j * 0.24, dz - 0.255], [0.2, 0.19, 0.01])
            if (i + j) % 3:
                bx(parts, 'paper_cream', [dx - 0.86 + i * 0.245, 0.9 + j * 0.24, dz - 0.27], [0.16, 0.12, 0.02])
    # Ledgers open and closed on the desk, the clerk's green lamp.
    bx(parts, 'paper_cream', [dx - 0.3, 0.82, dz + 0.15], [0.5, 0.02, 0.34])
    bx(parts, 'ledger_red', [dx + 0.45, 0.83, dz + 0.2], [0.3, 0.05, 0.4])
    bx(parts, 'ledger_blue', [dx + 0.47, 0.875, dz + 0.18], [0.28, 0.04, 0.38])
    cyl(parts, 'brass', [dx, 0.82, dz + 0.25], 0.07, 0.025, seg=10)
    bar(parts, 'brass', [dx, 0.8, dz + 0.25], [dx, 1.12, dz + 0.25], 0.01)
    bx(parts, 'glow_green', [dx, 1.12, dz + 0.32], [0.34, 0.07, 0.15], bevel=0.02)
    # The card-index tower where the bookshelf stood (0.6 x 1.6, 2.6 high) and a library ladder by it.
    tx, tz = x1 - 0.35, c[2] + 2.3
    bx(parts, 'cabinet', [tx, 1.3, tz], [0.56, 2.6, 1.56], bevel=0.015)
    bx(parts, 'trim_oak', [tx, 2.62, tz], [0.64, 0.06, 1.64])
    for i in range(5):
        for j in range(12):
            cz, cy = tz - 0.62 + i * 0.31, 0.18 + j * 0.2
            bx(parts, 'drawer', [tx - 0.285, cy, cz], [0.02, 0.17, 0.27])
            bx(parts, 'paper_cream', [tx - 0.297, cy + 0.035, cz], [0.003, 0.04, 0.08])
            bx(parts, 'brass', [tx - 0.3, cy - 0.04, cz], [0.012, 0.015, 0.06])
    lx = x1 - 0.06
    for zz in (c[2] - 0.55, c[2] - 0.05):
        bar(parts, 'trim_oak', [lx, 0.0, zz], [lx, 3.3, zz], 0.022, seg=6)
    for k in range(11):
        bar(parts, 'trim_oak', [lx, 0.25 + k * 0.29, c[2] - 0.55], [lx, 0.25 + k * 0.29, c[2] - 0.05], 0.014, seg=6)
    bar(parts, 'brass', [x1 - 0.03, 3.35, c[2] - 1.6], [x1 - 0.03, 3.35, z1 - 0.05], 0.015, seg=6)
    # The gauge's pipe: from the instrument down and into the partition, with a valve wheel.
    gy, gz = 1.2, c[2]
    bar(parts, 'brass', [arc + 0.08, gy + 0.05, gz], [arc + 0.08, 0.5, gz], 0.025, seg=8)
    bar(parts, 'brass', [arc + 0.08, 0.5, gz], [arc - 0.01, 0.5, gz], 0.025, seg=8)
    cyl(parts, 'rink_red', [arc + 0.13, 0.75, gz], 0.06, 0.015, axis='x', seg=10)


# ------------------------------------------------------------------ Снеговик
def fence_drift(parts, at, radius, height, inward):
    """Keep the pile against the fence. The playable yard has a flat snow collider."""
    drift = ball(parts, 'snow', at, radius, (1.0, height, 0.55), seg=10)
    mesh = bmesh.new()
    mesh.from_mesh(drift.data)
    # Preserve the profile at the posts (13 cm from the wall). Taper to
    # a dusting below the 8 mm prints inside the player's 20 cm clearance.
    direction = P(inward)
    start = P(at) + direction * (0.135 - 0.05)
    taper = 0.06
    for offset in (0, taper):
        bmesh.ops.bisect_plane(mesh, geom=[*mesh.verts, *mesh.edges, *mesh.faces],
                               plane_co=start + direction * offset, plane_no=direction, dist=1e-6)
    for v in mesh.verts:
        weight = min(1, max(0, (v.co - start).dot(direction) / taper))
        v.co.z *= 1 - 0.986 * weight
    mesh.normal_update()
    mesh.to_mesh(drift.data)
    mesh.free()


def art_snowman():
    parts = rooms['snowman']['parts']
    c = [250, 0, 4]; W, H, D = 12, 5, 12
    x0, x1, z0, z1 = c[0] - W / 2, c[0] + W / 2, c[2] - D / 2, c[2] + D / 2
    G = 2.2
    # The glass roof: the plaster ceiling and its beams go; a night sky above iron glazing bars, snow along the glass.
    drop('snowman', 'ceiling', 'beam', 'gallery_rail')
    bx(parts, 'night_glass', [c[0], H + 0.02, c[2]], [W, 0.04, D])
    for i in range(1, 8):
        bx(parts, 'trim_iron', [x0 + i * W / 8, H - 0.04, c[2]], [0.05, 0.08, D])
    for j in range(1, 6):
        bx(parts, 'trim_iron', [c[0], H - 0.04, z0 + j * D / 6], [W, 0.08, 0.05])
    for k in range(3):
        zz = z0 + (k + 0.5) * D / 3
        bx(parts, 'trim_iron', [c[0], H - 0.2, zz], [W, 0.16, 0.14])
        for i in range(9):
            bar(parts, 'trim_iron', [x0 + i * W / 8, H - 0.28, zz], [x0 + i * W / 8, H - 0.05, zz + (0.6 if i % 2 else -0.6)], 0.018)
    for zz, s in ((z0 + 0.25, 0.5), (z1 - 0.25, 0.5)):
        bx(parts, 'snow', [c[0], H - 0.02, zz], [W, 0.05, s])
    for xx in (x0 + 0.25, x1 - 0.25):
        bx(parts, 'snow', [xx, H - 0.02, c[2]], [0.5, 0.05, D])
    for i in range(14):
        ball(parts, 'snow', [x0 + 0.4 + i * 0.85, H - 0.06, z0 + 0.5 + (i % 3) * 0.2], 0.35, (1.2, 0.18, 0.8), seg=8)
        ball(parts, 'snow', [x0 + 0.4 + i * 0.85, H - 0.06, z1 - 0.5 - (i % 2) * 0.25], 0.35, (1.2, 0.18, 0.8), seg=8)
    # The house window in the north wall (what «к окну» means): a lit sash window, shutters, snow on the sill.
    wx, wy = c[0], 1.6
    bx(parts, 'glow_window', [wx, wy, z1 - 0.01], [1.5, 1.3, 0.02])
    for u in (-0.375, 0.0, 0.375):
        bx(parts, 'trim_oak', [wx + u, wy, z1 - 0.03], [0.05, 1.3, 0.04])
    bx(parts, 'trim_oak', [wx, wy, z1 - 0.03], [1.5, 0.05, 0.04])
    for u, v, su, sv in ((0, 0.69, 1.7, 0.1), (0, -0.69, 1.7, 0.1), (-0.8, 0, 0.1, 1.48), (0.8, 0, 0.1, 1.48)):
        bx(parts, 'trim_oak', [wx + u, wy + v, z1 - 0.05], [su, sv, 0.1])
    bx(parts, 'trim_oak', [wx, wy - 0.77, z1 - 0.12], [1.9, 0.06, 0.24])
    ball(parts, 'snow', [wx, wy - 0.73, z1 - 0.12], 0.9, (1.0, 0.06, 0.13), seg=10)
    for side in (-1.25, 1.25):
        bx(parts, 'rink_blue', [wx + side, wy, z1 - 0.04], [0.6, 1.45, 0.04])
        for v in (-0.4, 0.0, 0.4):
            bx(parts, 'trim_oak', [wx + side, wy + v, z1 - 0.065], [0.5, 0.04, 0.01])
    # Dark upstairs windows along the courtyard's walls, a few lit (other people's evenings).
    for (xx, zz, axis), lit in zip(((c[0] - 3.5, z1, 'z'), (c[0] + 3.5, z1, 'z'), (x0, c[2] + 4.0, 'x'), (x0, c[2] - 0.5, 'x'),
                                    (x1, c[2] + 3.5, 'x'), (x1, c[2] - 0.5, 'x')), (True, False, False, True, True, False)):
        size = [1.0, 1.2, 0.02] if axis == 'z' else [0.02, 1.2, 1.0]
        at = [xx + (0.01 if xx == x0 else -0.01 if xx == x1 else 0), 3.75, zz - (0.01 if axis == 'z' else 0)]
        bx(parts, 'glow_window' if lit else 'blueprint', at, size)
        frame = [1.16, 1.36, 0.06] if axis == 'z' else [0.06, 1.36, 1.16]
        at2 = [at[0] + (0.02 if xx == x0 else -0.02 if xx == x1 else 0), 3.75, at[2] - (0.02 if axis == 'z' else 0)]
        bx(parts, 'trim_oak', [at2[0], 3.75 - 0.66, at2[2]], [frame[0], 0.06, frame[2]])
        bx(parts, 'snow', [at2[0], 3.75 - 0.62, at2[2]], [frame[0] * 0.98, 0.03, frame[2] * 0.98])
    # A picket fence along the yard's walls (in the snow), with snow on its rails.
    def fence(axis, fixed, a, b):
        n = int((b - a) / 0.17)
        for i in range(n):
            u = a + (i + 0.5) * (b - a) / n
            at = [fixed, 0.5, u] if axis == 'x' else [u, 0.5, fixed]
            bx(parts, 'planks_light', at, [0.02, 1.0, 0.09] if axis == 'x' else [0.09, 1.0, 0.02])
        for y in (0.3, 0.8):
            at = [fixed + (0.015 if fixed < c[0] else -0.015), y, (a + b) / 2] if axis == 'x' else [(a + b) / 2, y, fixed - 0.015]
            bx(parts, 'planks_light', at, [0.025, 0.07, b - a] if axis == 'x' else [b - a, 0.07, 0.025])
            bx(parts, 'snow', [at[0], y + 0.05, at[2]], [0.03, 0.03, b - a] if axis == 'x' else [b - a, 0.03, 0.03])
    fence('x', x0 + 0.03, z0 + 2.4, c[2] + 0.8)
    fence('x', x0 + 0.03, c[2] + 2.4, z1 - 0.05)
    fence('x', x1 - 0.03, z0 + 3.2, c[2] + 1.0)
    fence('x', x1 - 0.03, c[2] + 2.2, z1 - 0.05)
    fence('z', z1 - 0.03, x0 + 0.05, c[0] - 1.0)
    fence('z', z1 - 0.03, c[0] + 1.0, x1 - 0.05)
    # Drifts heaped against the walls.
    import random
    rnd = random.Random(225)
    for i in range(22):
        side = i % 4
        if side == 0:
            at = [x0 + 0.05, 0, rnd.uniform(z0 + 2.6, z1 - 0.3)]
        elif side == 1:
            at = [x1 - 0.05, 0, rnd.uniform(z0 + 3.2, z1 - 0.3)]
        else:
            at = [rnd.uniform(x0 + 0.3, x1 - 0.3), 0, z1 - 0.05]
            if abs(at[0] - c[0]) < 1.1:
                continue
        inward = (1, 0, 0) if side == 0 else (-1, 0, 0) if side == 1 else (0, 0, -1)
        fence_drift(parts, at, rnd.uniform(0.45, 0.8), rnd.uniform(0.35, 0.55), inward)
    # The street clock (what «к часам» means) where the grandfather clock stood: post, a lit double dial.
    kx, kz = x0 + 0.3, c[2] + 1.6
    cyl(parts, 'trim_iron', [kx, 0.12, kz], 0.16, 0.24, seg=10)
    cyl(parts, 'trim_iron', [kx, 1.05, kz], 0.06, 1.8, seg=10)
    bx(parts, 'trim_iron', [kx, 2.1, kz], [0.22, 0.5, 0.5], bevel=0.02)
    bx(parts, 'glow_clock', [kx + 0.115, 2.1, kz], [0.01, 0.38, 0.38])
    for k in range(12):
        a = k * _m.pi / 6
        bx(parts, 'japanned', [kx + 0.122, 2.1 + 0.15 * _m.cos(a), kz + 0.15 * _m.sin(a)], [0.004, 0.035 if k % 3 == 0 else 0.02, 0.012])
    bx(parts, 'japanned', [kx + 0.124, 2.14, kz], [0.004, 0.1, 0.015])
    bx(parts, 'japanned', [kx + 0.124, 2.1, kz + 0.05], [0.004, 0.012, 0.11])
    cyl(parts, 'trim_iron', [kx, 2.4, kz], 0.09, 0.12, seg=8, r2=0.02)
    ball(parts, 'snow', [kx, 2.36, kz], 0.26, (1.0, 0.15, 1.0), seg=8)
    # A fir in a planter where the crate pile stood (its box: 1.15 x 1.07, 0.9 high).
    fx, fz = x0 + 0.7, c[2] + 3.9
    bx(parts, 'planks_light', [fx, 0.42, fz], [1.08, 0.84, 1.0], bevel=0.02)
    for yy in (0.1, 0.75):
        bx(parts, 'trim_iron', [fx, yy, fz], [1.1, 0.05, 1.02])
    ball(parts, 'snow', [fx, 0.84, fz], 0.5, (1.0, 0.12, 0.95), seg=10)
    if model('snowman', 'fir_decorated', [fx, 0.85, fz], 0, 2.9, decimate=0.2) is None:
        for k in range(4):
            cyl(parts, 'fir_green', [fx, 1.3 + k * 0.5, fz], 0.7 - k * 0.15, 0.7, r2=0.1, seg=10)
    # A sled stood on its end against the north wall.
    sled = model('snowman', 'sled', [x1 - 2.4, 0, z1 - 0.28], 180, 0.48)
    if sled is not None:
        sled.rotation_euler = (_m.radians(-72), 0, 0)
        sled.location.z += 0.62
    # Wall lanterns (the two warm lamps): bracket, iron cage, glowing glass.
    for lx, lz, out in ((x0 + 0.02, c[2] + D / 2 - 2.6, 1), (x1 - 0.02, c[2] + D / 2 - 1.8, -1)):
        bar(parts, 'trim_iron', [lx, 2.6, lz], [lx + out * 0.32, 2.6, lz], 0.015)
        bx(parts, 'glow_warm', [lx + out * 0.32, 2.3, lz], [0.14, 0.24, 0.14])
        for du, dv in ((-1, -1), (-1, 1), (1, -1), (1, 1)):
            bx(parts, 'trim_iron', [lx + out * 0.32 + du * 0.075, 2.3, lz + dv * 0.075], [0.02, 0.28, 0.02])
        cyl(parts, 'trim_iron', [lx + out * 0.32, 2.48, lz], 0.11, 0.1, seg=8, r2=0.02)
        bx(parts, 'trim_iron', [lx + out * 0.32, 2.16, lz], [0.17, 0.03, 0.17])
    # The gallery: a fascia, turned balusters under a handrail (inside the rail's collision box), brackets.
    bx(parts, 'trim_oak', [c[0], G - 0.16, z0 + 2.21], [W, 0.32, 0.03])
    rail_x0, rail_x1 = x0, x0 + W - 1.6
    bx(parts, 'trim_oak', [(rail_x0 + rail_x1) / 2, G + 0.88, z0 + 2.17], [rail_x1 - rail_x0, 0.06, 0.09], bevel=0.01)
    bx(parts, 'trim_oak', [(rail_x0 + rail_x1) / 2, G + 0.05, z0 + 2.17], [rail_x1 - rail_x0, 0.06, 0.07])
    n = int((rail_x1 - rail_x0) / 0.22)
    for i in range(n + 1):
        xx = rail_x0 + 0.04 + i * (rail_x1 - rail_x0 - 0.08) / n
        cyl(parts, 'trim_oak', [xx, G + 0.47, z0 + 2.17], 0.022, 0.78, seg=6)
    for i in range(4):
        xx = rail_x0 + 0.05 + i * (rail_x1 - rail_x0 - 0.1) / 3
        bx(parts, 'trim_oak', [xx, G + 0.5, z0 + 2.17], [0.1, 1.0, 0.1])
        ball(parts, 'snow', [xx, G + 0.93, z0 + 2.17], 0.07, (1.0, 0.5, 1.0), seg=6)
    for i in range(6):
        xx = x0 + 0.6 + i * (W - 1.2) / 5
        bar(parts, 'trim_oak', [xx, G - 0.3, z0 + 0.03], [xx, G - 0.95, z0 + 0.03], 0.04)
        bar(parts, 'trim_oak', [xx, G - 0.95, z0 + 0.03], [xx, G - 0.3, z0 + 1.2], 0.035)
    # The blueprint board on the gallery's back wall, round the client's sheet (boardAt = 247.6, 3.15, -1.9).
    px, py = c[0] - 2.4, G + 0.95
    bx(parts, 'blueprint', [px, py, z0 + 0.025], [2.5, 1.66, 0.03])
    for u, v, su, sv in ((0, 0.86, 2.66, 0.08), (0, -0.86, 2.66, 0.08), (-1.29, 0, 0.08, 1.8), (1.29, 0, 0.08, 1.8)):
        bx(parts, 'trim_oak', [px + u, py + v, z0 + 0.05], [su, sv, 0.06])
    bx(parts, 'trim_oak', [px, py - 0.95, z0 + 0.1], [2.4, 0.04, 0.12])
    for k in range(5):
        cyl(parts, 'paper_cream', [px - 0.8 + k * 0.12, py - 0.92, z0 + 0.1], 0.012, 0.09, axis='x', seg=6)
    lamp_fitting(parts, [px, H, z0 + 0.6], G + 1.9, 'glow_warm')
    # The snowman's wardrobe: a rack under the hat shelf — backboard, pegs, a spare scarf and mittens hung up.
    rz = c[2] - 1.6
    bx(parts, 'planks_light', [x0 + 0.02, 1.7, rz], [0.03, 1.8, 1.5])
    bx(parts, 'trim_oak', [x0 + 0.04, 2.6, rz], [0.05, 0.1, 1.6])
    for k in range(5):
        zz = rz - 0.6 + k * 0.3
        bar(parts, 'trim_oak', [x0 + 0.04, 1.8, zz], [x0 + 0.2, 1.84, zz], 0.018)
    bx(parts, 'flag_red', [x0 + 0.12, 1.5, rz - 0.3], [0.03, 0.62, 0.14])
    bx(parts, 'flag_white', [x0 + 0.13, 1.35, rz - 0.3], [0.035, 0.05, 0.15])
    for zz, m in ((rz + 0.3, 'flag_green'), (rz + 0.42, 'flag_green')):
        bx(parts, m, [x0 + 0.12, 1.66, zz], [0.06, 0.18, 0.1])
    bx(parts, 'trim_iron', [x0 + 0.13, 2.47, rz - 0.4], [0.18, 0.03, 0.03])
    bx(parts, 'trim_iron', [x0 + 0.13, 2.47, rz + 0.4], [0.18, 0.03, 0.03])
    # The gallery's crates (steps) dusted with snow.
    for dz, h in ((2.9, 0.7), (2.2, 1.4)):
        bx(parts, 'snow', [x0 + W - 0.7, h + 0.012, z0 + dz], [1.18, 0.025, 0.68])


# ------------------------------------------------------------------ Кёрлинг
def art_curling():
    parts = rooms['curling']['parts']
    c = [272, 0, -40]; W, H, D = 6, 4.5, 28
    x0, x1, z0, z1 = c[0] - W / 2, c[0] + W / 2, c[2] - D / 2, c[2] + D / 2
    # Dasher boards round the rink: white, a red cap, a kick strip; coloured panels on the long sides.
    BH = 1.05
    for xx, sgn in ((x0 + 0.02, 1), (x1 - 0.02, -1)):
        bx(parts, 'boards_white', [xx, BH / 2, c[2]], [0.04, BH, D])
        bx(parts, 'rink_red', [xx + sgn * 0.03, BH + 0.02, c[2]], [0.1, 0.05, D])
        bx(parts, 'rink_blue', [xx + sgn * 0.025, 0.07, c[2]], [0.012, 0.14, D])
        for k in range(9):
            zz = z0 + 6.4 + k * 2.5
            bx(parts, ('flag_gold', 'rink_blue', 'flag_green')[k % 3], [xx + sgn * 0.024, 0.6, zz], [0.008, 0.42, 1.6])
            bx(parts, 'flag_white', [xx + sgn * 0.026, 0.6, zz], [0.006, 0.08, 1.2])
    for zz, sgn in ((z1 - 0.02, -1),):
        bx(parts, 'boards_white', [c[0], BH / 2, zz], [W, BH, 0.04])
        bx(parts, 'rink_red', [c[0], BH + 0.02, zz + sgn * 0.03], [W, 0.05, 0.1])
    # Tall windows along both long walls over the boards: the winter night outside (stars), iron mullions, snow on the sills.
    for xx, sgn in ((x0 + 0.01, 1), (x1 - 0.01, -1)):
        for k in range(9):
            zz = z0 + 3.2 + k * 2.8
            if xx == x0 and abs(zz - (c[2] + 4.0)) < 1.6:
                continue  # the scoreboard hangs here
            bx(parts, 'night_glass', [xx, 2.6, zz], [0.02, 1.7, 1.5])
            for dz in (-0.25, 0.25):
                bx(parts, 'trim_iron', [xx + sgn * 0.02, 2.6, zz + dz], [0.03, 1.7, 0.035])
            bx(parts, 'trim_iron', [xx + sgn * 0.02, 2.9, zz], [0.03, 0.035, 1.5])
            for u, v, su, sv in ((0, 0.9, 1.7, 0.1), (0, -0.9, 1.7, 0.1)):
                bx(parts, 'trim_oak', [xx + sgn * 0.04, 2.6 + v, zz + u], [0.07, sv, su])
            for u in (-0.8, 0.8):
                bx(parts, 'trim_oak', [xx + sgn * 0.04, 2.6, zz + u], [0.07, 1.9, 0.1])
            bx(parts, 'snow', [xx + sgn * 0.05, 1.78, zz], [0.06, 0.05, 1.5])
            ball(parts, 'snow', [xx + sgn * 0.02, 1.76, zz + 0.4], 0.35, (0.2, 0.12, 1.0), seg=8)
    # A festive banner across the far wall over the board, gold-edged.
    bx(parts, 'banner_red', [c[0], H - 0.55, z1 - 0.03], [4.8, 0.55, 0.02])
    for v in (-0.28, 0.28):
        bx(parts, 'flag_gold', [c[0], H - 0.55 + v, z1 - 0.04], [4.9, 0.04, 0.02])
    for k in range(9):
        tri(parts, ('flag_red', 'flag_gold')[k % 2], [c[0] - 2.4 + k * 0.6, H - 0.83, z1 - 0.045],
            [c[0] - 2.1 + k * 0.6, H - 0.83, z1 - 0.045], [c[0] - 2.25 + k * 0.6, H - 1.05, z1 - 0.045])
    # Bunting across the hall, sagging between the walls.
    def sag(a, b, s, t):
        return [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t - s * 4 * t * (1 - t), a[2] + (b[2] - a[2]) * t]
    colours = ('flag_red', 'flag_white', 'flag_green', 'flag_gold', 'rink_blue')
    for k, zz in enumerate((z0 + 3.5, z0 + 9.0, z0 + 14.5, z0 + 20.0, z0 + 25.5)):
        a, b = [x0 + 0.05, H - 0.35, zz], [x1 - 0.05, H - 0.35, zz + 0.6]
        pts = [sag(a, b, 0.45, i / 16) for i in range(17)]
        for i in range(16):
            bar(parts, 'wire_black', pts[i], pts[i + 1], 0.006, seg=4)
        for i in range(1, 16, 1):
            p, q = pts[i], sag(a, b, 0.45, (i + 0.55) / 16)
            mid = [(p[0] + q[0]) / 2, (p[1] + q[1]) / 2 - 0.26, (p[2] + q[2]) / 2]
            tri(parts, colours[(i + k) % 5], p, q, mid)
    # String lights: along both long walls under the cornice, and zig-zag over the sheet; bulbs of four colours.
    bulbs = ('bulb_warm', 'bulb_red', 'bulb_green', 'bulb_gold', 'bulb_warm', 'bulb_blue')
    def strand(a, b, s, n, k0=0):
        pts = [sag(a, b, s, i / n) for i in range(n + 1)]
        for i in range(n):
            bar(parts, 'wire_black', pts[i], pts[i + 1], 0.005, seg=4)
            if i:
                p = pts[i]
                bx(parts, bulbs[(i + k0) % len(bulbs)], [p[0], p[1] - 0.04, p[2]], [0.035, 0.06, 0.035])
    for xx in (x0 + 0.12, x1 - 0.12):
        for k in range(7):
            za, zb = z0 + k * 4, z0 + (k + 1) * 4
            strand([xx, H - 0.25, za], [xx, H - 0.25, zb], 0.35, 12, k)
    for k in range(10):
        za = z0 + 1.5 + k * 2.6
        xa, xb = (x0 + 0.15, x1 - 0.15) if k % 2 == 0 else (x1 - 0.15, x0 + 0.15)
        strand([xa, H - 0.3, za], [xb, H - 0.3, za + 2.6], 0.3, 14, k)
    # The scoreboard's frame on the west wall by the house (the client turns its numbers): red and blue halves.
    sz, sy = c[2] + 4.0, 2.55
    bx(parts, 'trim_oak', [x0 + 0.04, sy, sz], [0.06, 1.5, 2.3], bevel=0.01)
    bx(parts, 'japanned', [x0 + 0.08, sy, sz], [0.02, 1.36, 2.16])
    bx(parts, 'rink_red', [x0 + 0.095, sy + 0.5, sz - 0.54], [0.01, 0.26, 1.0])
    bx(parts, 'rink_blue', [x0 + 0.095, sy + 0.5, sz + 0.54], [0.01, 0.26, 1.0])
    for zz in (sz - 0.54, sz + 0.54):
        for dz in (-0.2, 0.2):
            bx(parts, 'trim_iron', [x0 + 0.1, sy - 0.12, zz + dz], [0.02, 0.62, 0.36])
            bar(parts, 'brass', [x0 + 0.12, sy + 0.15, zz + dz - 0.16], [x0 + 0.12, sy + 0.15, zz + dz + 0.16], 0.008, seg=4)
    bx(parts, 'trim_iron', [x0 + 0.1, sy - 0.58, sz], [0.02, 0.16, 1.6])
    # The broom rack by the deck: a rail and pegs; four brooms leaning in it.
    rz0 = z0 + 4.9
    bx(parts, 'trim_oak', [x0 + 0.05, 1.5, rz0 + 0.55], [0.06, 0.08, 1.3])
    bx(parts, 'trim_oak', [x0 + 0.05, 0.25, rz0 + 0.55], [0.08, 0.05, 1.3])
    for k in range(4):
        zz = rz0 + 0.1 + k * 0.3
        bar(parts, 'trim_oak', [x0 + 0.12, 0.08, zz], [x0 + 0.08, 1.6, zz + 0.03], 0.014)
        bx(parts, ('flag_red', 'rink_blue')[k % 2], [x0 + 0.14, 0.1, zz], [0.08, 0.05, 0.26])
        bx(parts, 'japanned', [x0 + 0.14, 0.06, zz], [0.06, 0.03, 0.24])
    # Ceiling fittings for the three real lamps.
    for zz in (z0 + 4, z0 + 13, z0 + 22):
        lamp_fitting(parts, [c[0], H, zz], H - 0.6)


def slim(room, most=3600):
    """Reused furniture models come at 6-8k triangles; in these rooms they are decimated to about `most`."""
    done = {}
    for ob in rooms[room]['dressing']:
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        if tris <= most * 1.2:
            continue
        key = ob.data.name
        if key not in done:
            tmp = bpy.data.objects.new('slim', ob.data.copy())
            scene.collection.objects.link(tmp)
            mod = tmp.modifiers.new('d', 'DECIMATE')
            mod.ratio = most / tris
            for o in bpy.context.view_layer.objects:
                o.select_set(False)
            bpy.context.view_layer.objects.active = tmp
            tmp.select_set(True)
            bpy.ops.object.modifier_apply(modifier='d')
            done[key] = tmp.data
            bpy.data.objects.remove(tmp, do_unlink=True)
        ob.data = done[key]


if 'safe' in rooms:
    art_safe(None)
if 'snowman' in rooms:
    art_snowman()
if 'curling' in rooms:
    art_curling()
for r in NEW_ROOMS:
    if r in rooms:
        slim(r)
print('NEWROOMS ART', {r: (len(rooms[r]['parts']), len(rooms[r]['dressing'])) for r in NEW_ROOMS if r in rooms})
