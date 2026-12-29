"""Run by dig.py --dig life: what the visits, the parcels and the dice need, into Map/PrisonLife.glb.
Lit where they stand (sheet LifeRoom): DiceBox, HatchShelf, VisitDoor.frame, VisitDoor.leaf (hinge), VisitDoor.back (what one sees through it), TreatTin.
In a light of their own (sheet LifeThings): Prop.Die, Prop.DieKing (edge 1), Prop.DiceCup, Prop.Treat, Prop.Treat1, Prop.Treat2 (radius 1).
A light by itself: DiceFlame. Names, pivots and sizes are C's, see parts.md in the notes of this work."""
BOX = (4.78, 0, .10); HATCH = (hat[0], .975, bz); DOOR = (5.40, 0, -6.90); HINGE = (4.925, 0, -6.86); TIN = (4.20, .95, -6.72); DIE = .070
m = Mat('Felt'); f_ = m.noise(70, 5); w_ = m.noise(3.2, 5); M['felt'] = m.done(m.mix(m.ramp(w_, [(.35, (.028, .085, .050)), (.66, (.060, .150, .085))]), m.ramp(f_, [(.35, (.7,) * 3), (.7, (1.25,) * 3)]), .8, 'MULTIPLY'), .98, 0, f_, .5, .004)
m = Mat('Leather'); n_ = m.noise(26, 6); M['leather'] = m.done(m.mix(m.ramp(m.noise(5, 5), [(.35, (.085, .034, .014)), (.66, (.24, .105, .044))]), m.ramp(n_, [(.35, (.65,) * 3), (.7, (1.25,) * 3)]), .8, 'MULTIPLY'), .55, 0, n_, .4, .004, .15)
m = Mat('Bone'); n_ = m.noise(14, 6); edge = m.node('ShaderNodeNewGeometry').outputs['Pointiness']; M['bone'] = m.done(m.mix(m.ramp(n_, [(.32, (.66, .55, .37)), (.60, (.88, .80, .62))]), m.ramp(edge, [(.46, (.55, .50, .42)), (.51, (1, 1, 1))]), .55, 'MULTIPLY'), .42, 0, n_, .10, .002, .25)
M['patch'] = Mat('PatchCloth').done((.105, .040, .026), .98); M['pip'] = flat('Pip', (.020, .013, .010), .75); M['pip_red'] = flat('PipRed', (.62, .035, .020), .5); M['hollow'] = flat('Hollow', (.006, .005, .005), 1.); M['thread'] = flat('Thread', (.62, .50, .30), .9); M['chalkline'] = Mat('ChalkLine').done((.56, .55, .50), .95); M['bow'] = flat('Bow', (.50, .020, .028), .7); M['berry'] = flat('Berry', (.60, .015, .02), .3)


def nail(at, way, r=.007): a = Vector(at); w = Vector(way); rod('Nail', tuple(a - w * .004), tuple(a + w * .003), r, 'iron', 6, r * .7)
def chalk(points, side, w=.0055):
    w *= .62
    """A line drawn by hand on a board that looks to `side`: short flat strokes, a little uneven."""
    q = random.Random(str(points[0])); n = Vector(side)
    for a, b in zip(points, points[1:]):
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = d.cross(n) * w * q.uniform(.8, 1.15); a -= d * w * .3; b += d * w * .3; lift = n * .0022
        skin('Chalked', [[tuple(a - u + lift), tuple(b - u + lift)], [tuple(a + u + lift), tuple(b + u * q.uniform(.7, 1.1) + lift)]], 'chalkline', False, False, side)


def dice_box():
    q = random.Random(61); cx_, _, cz_ = BOX; hx_, hz_ = .30, .42; top = .62
    for i in range(4):                                                                       # four boards a side, none like the next, dark behind the joints
        lo, hi = .035 + i * .141, .035 + i * .141 + .130
        for s in (-1, 1):
            j = q.uniform(-.004, .004); block('Side', (cx_ + s * (hx_ - .012) - .011, lo, cz_ - hz_ + .01), (cx_ + s * (hx_ - .012) + .011, hi, cz_ + hz_ - .01), 'pale' if (i + s) % 3 == 0 else 'timber', turn=Matrix.Rotation(q.uniform(-.008, .008), 3, 'X'), rough=.004)
            block('Side', (cx_ - hx_ + .01, lo, cz_ + s * (hz_ - .012) - .011 + j), (cx_ + hx_ - .01, hi, cz_ + s * (hz_ - .012) + .011 + j), 'pale' if (i + s) % 4 == 1 else 'timber', turn=Matrix.Rotation(q.uniform(-.010, .010), 3, 'Y'), rough=.004)
    block('Inside', (cx_ - hx_ + .03, .03, cz_ - hz_ + .03), (cx_ + hx_ - .03, top - .03, cz_ + hz_ - .03), 'hollow', 0)
    for sx_ in (-1, 1):
        for sz_ in (-1, 1):
            block('Corner', (cx_ + sx_ * (hx_ - .012) - .022, 0, cz_ + sz_ * (hz_ - .012) - .022), (cx_ + sx_ * (hx_ - .012) + .022, top - .012, cz_ + sz_ * (hz_ - .012) + .022), 'timber', rough=.004)
            for y in (.10, .24, .38, .52): nail((cx_ + sx_ * (hx_ + .011), y, cz_ + sz_ * (hz_ - .012)), (sx_, 0, 0))
    block('Table', (cx_ - .285, top - .030, cz_ - .405), (cx_ + .285, top - .006, cz_ + .405), 'timber', .003)
    # the cloth: a worn green blanket, a little wavy, one corner patched
    bm = bmesh.new(); nx_, nz_ = 12, 18; g = [[bm.verts.new(P((cx_ + (i / nx_ - .5) * .57, top + .0018 * noise.noise(Vector((i * .6, j * .6, 1))), cz_ + (j / nz_ - .5) * .81))) for j in range(nz_ + 1)] for i in range(nx_ + 1)]
    for i in range(nx_):
        for j in range(nz_): bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
    ob = finish(bm, 'Cloth', 'felt', True)
    if sum((p.normal for p in ob.data.polygons), Vector()).z < 0: ob.data.flip_normals()
    ob['fine'] = 1.5
    pat = block('Patch', (cx_ + .10, top, cz_ + .22), (cx_ + .21, top + .0032, cz_ + .34), 'patch', 0, turn=Matrix.Rotation(.16, 3, 'Z')); pat['fine'] = 1.4
    for k in range(16):
        s_, t = k // 4, (k % 4 + .5) / 4 - .5; dx_, dz_ = ((t * .11, -.06), (.055, t * .12), (t * .11, .06), (-.055, t * .12))[s_]; c, s = math.cos(-.16), math.sin(-.16); a = (cx_ + .155 + dx_ * c - dz_ * s, top + .0042, cz_ + .28 + dx_ * s + dz_ * c); w = (0, .006) if s_ % 2 == 0 else (.006, 0); rod('Stitch', (a[0] - w[0], a[1], a[2] - w[1]), (a[0] + w[0], a[1], a[2] + w[1]), .0013, 'thread', 4)
    for s in (-1, 1):                                                                        # the rim that keeps the dice in: .03 wide, .04 high
        block('Rim', (cx_ + s * .295 - .015, top - .035, cz_ - .43), (cx_ + s * .295 + .015, top + .040, cz_ + .43), 'pale', rough=.0025)['fine'] = 1.4
        block('Rim', (cx_ - .281, top - .035, cz_ + s * .415 - .015), (cx_ + .281, top + .038, cz_ + s * .415 + .015), 'pale', rough=.0025)['fine'] = 1.4
        for t in (-.415, .415): nail((cx_ + s * .295, top + .0415, cz_ + t), (0, 1, 0), .007)
    # what he has won so far, and how the evening stands, in chalk, towards the room
    f = cx_ - hx_ - .0015; z0, y0 = cz_ + .30, .360; at = lambda a, b: (f, y0 + b, z0 - a)         # a: to the right as one looks at it from the room
    chalk([at(*v) for v in ((0, 0), (.004, .062), (.022, .030), (.036, .070), (.050, .030), (.068, .062), (.072, 0), (0, 0))], (-1, 0, 0), .0045)
    for k in range(7): a = .105 + k * .026 + .014 * (k > 4); chalk([at(a, .002 + .004 * (k % 2)), at(a + .005, .062)], (-1, 0, 0), .0045) if k != 4 else chalk([at(.094, .010), at(.206, .054)], (-1, 0, 0), .0045)
    y0 = .215; ring_ = [(.036 + .036 * math.cos(t), .034 + .036 * math.sin(t)) for t in [math.tau * i / 14 for i in range(15)]]; chalk([at(*v) for v in ring_], (-1, 0, 0), .0045); chalk([at(.003, .024), at(.069, .024)], (-1, 0, 0), .004)
    for e in (.022, .050): chalk([at(e - .005, .044), at(e + .005, .048)], (-1, 0, 0), .006)
    chalk([at(.107, .002), at(.111, .062)], (-1, 0, 0), .0045); chalk([at(.135, .004), at(.138, .060)], (-1, 0, 0), .0045)
    for k in range(6): chunk('Won', (cx_ - .12 + q.uniform(-.13, .13), .040 + .050 * (k > 4), cz_ - .52 + q.uniform(-.05, .05)), q.uniform(.045, .070), 'lump', q.random(), .9, 11)
    # a stub of candle on a bracket at the end, out of the way of the dice
    x, z = CANDLE; block('Bracket', (x - .055, top - .012, cz_ - .43 - .105), (x + .055, top + .008, cz_ - .42), 'timber', rough=.002); board('Strut', (x, .50, cz_ - .425), (x, top - .012, cz_ - .505), .030, .022, 'timber', (0, .7, -.7))
    y = top + .008; rod('Saucer', (x, y, z), (x, y + .006, z), .036, 'brass', 14, .043); chunk('Wax', (x, y + .008, z), .028, 'wax', 5, .35, 12); rod('Stub', (x, y + .006, z), (x, y + .062, z), .017, 'wax', 10, .015); chunk('Drip', (x + .010, y + .040, z - .010), .011, 'wax', 8, 1.6, 9)
CANDLE = (4.985, .10 - .485)
def dice_flame(): x, z = CANDLE; rod('DiceFlame', (x, .698, z), (x, .742, z), .0085, 'flame', 8, .001)
lamp('POINT', (CANDLE[0], .79, CANDLE[1]), (1., .60, .26), 5.5, .03)


def hatch_shelf():
    q = random.Random(17); hx_ = HATCH[0]; top = .979
    for i in range(3): x = hx_ - .285 + i * .19; block('Shelf', (x + .002, top - .030, bz - .354 + q.uniform(-.006, .006)), (x + .188, top + q.uniform(-.0015, .0015), bz + .354 + q.uniform(-.006, .006)), 'pale' if i == 1 else 'timber', rough=.003)['fine'] = 1.5
    for s in (-1, 1): block('Lip', (hx_ + s * .279 - .009, top - .002, bz - .345), (hx_ + s * .279 + .009, top + .022, bz + .345), 'timber', rough=.002)
    for z in (-.315, .315): block('Under', (hx_ - .27, top - .062, bz + z - .020), (hx_ + .27, top - .030, bz + z + .020), 'timber', rough=.003)
    for s in (-1, 1):
        for e in (-.315, .315): rod('Strut', (hx_ + s * .21, top - .06, bz + e), (hx_ + s * .21, .72, bz + (.028 if e > 0 else -.028)), .010, 'iron', 6)
        for z in (-.315, .315): nail((hx_ + s * .19, top + .001, bz + z), (0, 1, 0), .008); nail((hx_, top + .001, bz + z), (0, 1, 0), .008)
    for a, b, r in ((-.13, -.20, .043), (-.10, -.15, .043), (.12, .17, .044), (.04, -.24, .042)):                              # where wet mugs have stood
        rows = [[(hx_ + a + rr * math.cos(t), top + .0026, bz + b + rr * math.sin(t)) for t in [math.tau * i / 20 for i in range(20)]] for rr in (r, r - .005)]; skin('Stain', rows, 'stain', True, False, (0, 1, 0))
    z = bz - .338; block('Sign', (hx_ - .150, .705, z - .020), (hx_ + .150, .895, z), 'slate', .004)['fine'] = 1.6                 # a slate that says it without a word: a steaming mug
    for s in (-1, 1): rod('String', (hx_ + s * .12, .89, z - .010), (hx_ + s * .12, .945, z - .004), .003, 'thread', 5)
    at = lambda a, b: (hx_ - a, .725 + b, z - .020); side = (0, 0, -1); w = .0042
    chalk([at(-.045, .085), at(-.038, .008), at(.034, .008), at(.041, .085), at(-.045, .085)], side, w); chalk([at(.041, .070), at(.066, .066), at(.068, .036), at(.038, .028)], side, w)
    for a in (-.024, .0, .024): chalk([at(a, .100), at(a + .008, .112), at(a - .004, .126), at(a + .005, .142)], side, w * .8)
M['stain'] = flat('Stain', (.045, .026, .015), .6)


# ---- the door the guests come and go by
W0, H0 = .95, 2.05
def door_frame():
    q = random.Random(23); x0, x1 = DOOR[0] - W0 / 2, DOOR[0] + W0 / 2; f = -6.825
    for x, s in ((x0, -1), (x1, 1)): block('Jamb', (min(x, x + s * .15), 0, -Z - .30), (max(x, x + s * .15), H0 + .02, f), 'timber', rough=.010)
    block('Lintel', (x0 - .23, H0, -Z - .30), (x1 + .23, H0 + .18, f + .025), 'timber', rough=.012); block('Step', (x0 - .16, -.02, -Z - .30), (x1 + .16, .032, f + .10), 'rock', rough=.010)
    for s, x in ((-1, x0 - .075), (1, x1 + .075)):
        for y in (.35, 1.75): block('Clamp', (x - .080, y - .028, f - .007), (x + .080, y + .028, f + .009), 'rust', .003); [nail((x + e, y, f + .011), (0, 0, 1), .008) for e in (-.05, .05)]
        nail((x, H0 + .09, f + .027), (0, 0, 1), .012)
    for k in range(9): s = -1 if k % 2 else 1; y = .12 + (k // 2) * .47; chunk('Packing', (DOOR[0] + s * (W0 / 2 + .20), y, -Z - .10), q.uniform(.12, .17), 'rock', q.random(), 1.1, 13)
    for k in range(6): chunk('Packing', (x0 - .06 + k * .215, H0 + .23, -Z - .10), q.uniform(.09, .14), 'rock', q.random(), .8, 12)
    # snow that came in with the last guest
    for (x, z, r, h) in ((x0 + .10, f + .07, .16, .048), (x0 + .28, f + .10, .10, .028), (x1 - .13, f + .08, .13, .040), (x1 - .34, f + .11, .06, .018)):
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=1.)
        for v in bm.verts: k_ = 1 + .18 * noise.noise(v.co * 1.7 + Vector((x * 9, 0, 0))); v.co = P((x + v.co.x * r * k_, .031 + max(-.01, v.co.z * h * k_), z + v.co.y * r * .55 * k_))
        finish(bm, 'Snowed', 'snow', True, 2)
def door_leaf():
    q = random.Random(29); x0 = DOOR[0] - W0 / 2 + .010; w = (W0 - .020) / 5; zf, zb_ = -6.862, -6.900
    win = (1.44, 1.74)
    for i in range(5):
        a, b = x0 + i * w + .002, x0 + (i + 1) * w - .002; parts_ = ((.045, H0 - .012 - q.uniform(0, .006)),) if i != 2 else ((.045, win[0]), (win[1], H0 - .012))
        for lo, hi in parts_: block('Plank', (a, lo, zb_), (b, hi, zf + q.uniform(-.004, .003)), 'pale' if i in (1, 4) else 'timber', rough=.0035)
    a, b = x0 + 2 * w, x0 + 3 * w; block('Pane', (a - .01, win[0] - .01, -6.888), (b + .01, win[1] + .01, -6.882), 'pane', 0)
    for lo, hi in ((win[0] - .035, win[0] + .004), (win[1] - .004, win[1] + .035)): block('Window', (a - .035, lo, zf - .002), (b + .035, hi, zf + .018), 'timber', rough=.002)
    for x in (a - .016, b + .016): block('Window', (x - .019, win[0], zf - .002), (x + .019, win[1], zf + .018), 'timber', rough=.002)
    for x in (a + w * .34, a + w * .67): rod('Window', (x, win[0], zf - .004), (x, win[1], zf - .004), .007, 'iron', 6)
    for y in (.30, 1.14, 1.90):                                                             # straps with a forged tip
        block('Strap', (x0 + .01, y - .026, zf), (x0 + W0 * .74, y + .026, zf + .009), 'rust', .003); block('Strap', (x0 + W0 * .74 - .027, y - .027, zf - .002), (x0 + W0 * .74 + .027, y + .027, zf + .0085), 'rust', .003, turn=Matrix.Rotation(math.pi / 4, 3, 'Y'))
        for x in (.09, .30, .52, .74): nail((x0 + W0 * x - .004 * (x > .7), y, zf + .010), (0, 0, 1), .008)
        rod('Pin', (x0 - .004, y - .050, zf + .010), (x0 - .004, y + .050, zf + .010), .015, 'iron', 8)
    x = x0 + W0 * .885; block('Lock', (x - .055, .94, zf), (x + .050, 1.06, zf + .010), 'iron', .003); ring('Pull', (x - .004, .955, zf + .026), .044, .0075, 'brass', (0, .25, 1), 20); rod('Pull', (x - .004, 1.0, zf), (x - .004, 1.0, zf + .032), .011, 'brass', 8)
    c = (DOOR[0], 1.36, zf + .030)                                                             # a wreath under the window: somebody is glad to have guests
    R_ = .145; c = (DOOR[0], 1.235, zf + .034)
    ring('Wreath', c, R_, .030, 'fir', (0, 0, 1), 30)
    needles = dict(fir=[], fir2=[])
    for k in range(420): t = q.uniform(0, math.tau); u = q.uniform(-.35, math.pi + .35); p = (c[0] + math.cos(t) * R_, c[1] + math.sin(t) * R_, c[2]); l = q.uniform(.050, .080); o = (math.cos(t + .9) * .55 + math.cos(t) * math.cos(u) * .8, math.sin(t + .9) * .55 + math.sin(t) * math.cos(u) * .8, max(-.25, math.sin(u)) * .75); needles['fir2' if k % 3 == 0 else 'fir'].append((p, tuple(p[i] + o[i] * l for i in range(3))))
    for paint, rows in needles.items():                                                      # three sides each, no foot
        bm = bmesh.new()
        for a, b in rows:
            a, b = P(a), P(b); d = (b - a).normalized(); u = d.orthogonal().normalized() * .010; w_ = d.cross(u); f_ = [bm.verts.new(a + u * math.cos(t) + w_ * math.sin(t)) for t in (0, 2.09, 4.19)]; tip = bm.verts.new(b)
            for i in range(3): bm.faces.new((f_[i], f_[(i + 1) % 3], tip))
        me = bpy.data.meshes.new('Needles'); bm.normal_update(); bm.to_mesh(me); bm.free(); o_ = bpy.data.objects.new('Needles', me); scene.collection.objects.link(o_); me.materials.append(M[paint])
    for t in (.4, 1.5, 2.3, 3.5, 5.9): bead((c[0] + math.cos(t) * R_, c[1] + math.sin(t) * R_, c[2] + .046), .0145, 'berry')
    b0 = (c[0], c[1] - R_, c[2] + .052)
    for s in (-1, 1):
        tube('Bow', [(b0[0], b0[1], b0[2]), (b0[0] + s * .040, b0[1] + .030, b0[2] + .012), (b0[0] + s * .078, b0[1] + .020, b0[2] + .008), (b0[0] + s * .072, b0[1] - .016, b0[2] + .004), (b0[0], b0[1], b0[2])], .0115, 'bow', 6, .5)
        board('Tail', (b0[0] + s * .006, b0[1], b0[2]), (b0[0] + s * .046, b0[1] - .105, b0[2] - .004), .026, .004, 'bow', (0, 0, 1))
    bead(b0, .017, 'bow')
M['fir2'] = flat('Fir2', (.10, .26, .10), .8); M['pane'] = light('Pane', (1., .50, .17), .62); m_ = Mat('PaneFrost'); f_ = m_.ramp(m_.noise(9., 6, .7), [(.36, (.42, .16, .04)), (.56, (1., .50, .16)), (.72, (1., .72, .36))]); m_.done((.1, .06, .03), .4); m_.nt.links.new(f_, m_.b.inputs['Emission Color']); m_.b.inputs['Emission Strength'].default_value = .70; M['pane'] = m_.m


M['star_'] = light('StarDot', (.85, .92, 1.), 3.)
def stairs_picture():
    """What lies behind the open door, seen from the passage: worn steps up to a snowy night. A picture on a board: there is only rock behind the wall."""
    base = AWAY + P((20, 0, 0)); before = set(bpy.data.objects); q = random.Random(5)
    rise, run, n_ = .155, .31, 9
    for i in range(n_): block('Stair', (-.80, -.3, -.40 - i * run), (.80, .035 + i * rise, -.06 - i * run), 'rock', rough=.012)
    for s in (-1, 1):
        for j in range(9):
            for k in range(6): z = -3.1 + k * .60 - (j % 2) * .28; block('StairWall', (s * .64 + min(0, s * .4), -.1 + j * .40, z), (s * .64 + max(0, s * .4), .29 + j * .40, z + .585), 'rock', rough=.026)
    for z, y in ((-.55, 2.42), (-1.65, 2.95), (-2.75, 3.45)):
        block('Prop', (-.70, y, z - .08), (.70, y + .15, z + .08), 'timber', rough=.012); [block('Prop', (s * .60 - .05, .2, z - .06), (s * .60 + .05, y, z + .06), 'timber', rough=.010) for s in (-1, 1)]
    for i in range(9): z = -.1 - i * .34; block('Roof', (-.72, 2.42 + i * .165, z - .34), (.72, 2.47 + i * .165, z), 'pale' if i % 3 else 'timber', rough=.008)
    for i in range(2, n_ + 1):                                                               # snow blown in from above, thicker towards the top
        for s in (-1, 1): bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=8, radius=1.); w_ = .10 + .055 * i; [setattr(v, 'co', P((s * (.66 - w_ * .5) + v.co.x * w_, .038 + min(i, n_ - 1) * rise + max(-.01, v.co.z * .016 * i), -.24 - i * run + v.co.y * .20))) for v in bm.verts]; finish(bm, 'StairSnow', 'snow', True, 2)
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=1.); [setattr(v, 'co', P((v.co.x * 2.4, 1.18 + v.co.z * .42 + .05 * noise.noise(v.co * 3), -4.1 + v.co.y * 1.0))) for v in bm.verts]; finish(bm, 'Bank', 'snow', True, 2)
    for x, z, h in ((-.45, -5.6, 2.0), (.52, -6.4, 2.7), (.05, -7.4, 1.6)):                       # firs against the night
        for t in range(5): r_ = .62 * h / 2 * (1 - t * .18); rod('Fir', (x, 1.3 + h * t * .17, z), (x, 1.3 + h * (t * .17 + .32), z), r_, 'fir', 12, .02); rod('FirSnow', (x, 1.33 + h * (t * .17 + .07), z), (x, 1.33 + h * (t * .17 + .32), z), r_ * .74, 'snow', 12, .015)
    m = Mat('NightAir'); y_ = m.node('ShaderNodeSeparateXYZ', Vector=m.node('ShaderNodeNewGeometry').outputs['Position']); c = m.ramp(m.node('ShaderNodeMapRange', Value=y_.outputs[2], From_Min=1.4, From_Max=4.6).outputs[0], [(0., (.16, .30, .55)), (1., (.030, .070, .19))]); m.done((0, 0, 0), 1.); m.nt.links.new(c, m.b.inputs['Emission Color']); m.b.inputs['Emission Strength'].default_value = 1.; M['nightair'] = m.m
    block('NightSky', (-6, 0, -9.2), (6, 9, -9.1), 'nightair', 0)
    for k in range(26): bead((q.uniform(-1.2, 1.2), q.uniform(2.1, 3.7), -9.0), q.uniform(.012, .028), 'star_')
    for k in range(70): bead((q.uniform(-.6, .6), q.uniform(1., 2.9), q.uniform(-4., -1.2)), q.uniform(.006, .012), 'snow')
    lamp_shape(-.40, 2.30, -.80, 1.25); new = [o for o in bpy.data.objects if o not in before]; [setattr(o, 'visible_shadow', False) for o in new if o.name.startswith('LanternGlass2')]
    for o in new: o.matrix_world = Matrix.Translation(base) @ o.matrix_world
    def there(kind, at, colour, power, size): d = bpy.data.lights.new('Stair', kind); d.color = colour; d.energy = power; d.shadow_soft_size = size; o = bpy.data.objects.new('Stair', d); scene.collection.objects.link(o); o.location = base + P(at); return o
    lights = [there('POINT', (-.40, 2.04, -.80), (1., .60, .28), 42, .05), there('POINT', (.5, 4.6, -4.6), (.50, .68, 1.), 330, .5), there('POINT', (.3, 1.5, .9), (1., .62, .32), 22, .2)]
    hidden = [(o, o.hide_render) for o in bpy.data.objects if o not in new and o not in lights]; [setattr(o, 'hide_render', True) for o, _ in hidden]
    cam = bpy.data.objects.new('StairEye', bpy.data.cameras.new('StairEye')); scene.collection.objects.link(cam); eye = (0, 1.45, 2.1); cam.location = base + P(eye); cam.rotation_euler = (math.radians(90), 0, 0); cam.rotation_euler = P((0, 0, -1)).to_track_quat('-Z', 'Y').to_euler()
    r = scene.render; k = 512; r.resolution_x, r.resolution_y, r.resolution_percentage = k, int(k * H0 / W0), 100; cam.data.sensor_fit = 'HORIZONTAL'; cam.data.angle = 2 * math.atan(W0 / 2 / eye[2]); cam.data.shift_y = (H0 / 2 - eye[1]) / W0
    keep = scene.camera, scene.cycles.samples, scene.view_settings.exposure; scene.camera = cam; scene.cycles.samples = 96; scene.view_settings.exposure = .35; r.filepath = str(KEEP / 'stairs.png'); bpy.ops.render.render(write_still=True)
    scene.camera, scene.cycles.samples, scene.view_settings.exposure = keep
    for o in new + lights + [cam]: bpy.data.objects.remove(o, do_unlink=True)
    for o, h in hidden: o.hide_render = h
def door_back():
    m = Mat('Stairs'); t = m.nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(str(KEEP / 'stairs.png')); u = m.nt.nodes.new('ShaderNodeUVMap'); u.uv_map = 'Source'; m.nt.links.new(u.outputs[0], t.inputs['Vector'])
    m.done((0, 0, 0), 1.); m.nt.links.new(t.outputs[0], m.b.inputs['Emission Color']); m.b.inputs['Emission Strength'].default_value = .62; m.b.inputs['Specular IOR Level'].default_value = 0; M['stairs'] = m.m
    x0, x1, z = DOOR[0] - W0 / 2, DOOR[0] + W0 / 2, -6.965; me = bpy.data.meshes.new('Beyond'); me.from_pydata([P(v) for v in ((x0, .03, z), (x1, .03, z), (x1, H0 + .01, z), (x0, H0 + .01, z))], [], [(0, 1, 2, 3)]); ob = bpy.data.objects.new('Beyond', me); scene.collection.objects.link(ob); me.materials.append(M['stairs'])
    uv = me.uv_layers.new(name='Source')
    for l, c in zip(me.loops, ((0, 0), (1, 0), (1, 1), (0, 1))): uv.data[l.index].uv = c
    me.update()
    if me.polygons[0].normal.dot(P((0, 0, 1))) < 0: me.flip_normals()


# ---- in the hand
FACES = {1: (0, 1, 0), 6: (0, -1, 0), 2: (1, 0, 0), 5: (-1, 0, 0), 3: (0, 0, 1), 4: (0, 0, -1)}                 # map axes, C's order
SPOTS = {1: ((0, 0),), 2: ((-1, -1), (1, 1)), 3: ((-1, -1), (0, 0), (1, 1)), 4: ((-1, -1), (1, 1), (-1, 1), (1, -1)), 5: ((-1, -1), (1, 1), (-1, 1), (1, -1), (0, 0)), 6: ((-1, -1), (1, 1), (-1, 1), (1, -1), (-1, 0), (1, 0))}
def die(k):
    """k 0: the prisoner's, bone with burnt pips. k 1: his own, cut from a hard yellow cheese, and the pips are its holes."""
    q = random.Random(70 + k); h = DIE / 2; bm = bmesh.new(); bmesh.ops.create_cube(bm, size=DIE); bmesh.ops.bevel(bm, geom=bm.edges, offset=.0084, segments=3, profile=.55, affect='EDGES')
    for v in bm.verts: v.co += noise.noise_vector(v.co * 40 + Vector((k * 5, 0, 0))) * (.0008 + .0006 * k)
    finish(bm, 'Die', ('bone', 'diecheese')[k], True, .9)
    for n, way in FACES.items():
        w = Vector(way); u = Vector((0, 0, 1)) if abs(w.z) < .5 else Vector((1, 0, 0)); v = w.cross(u); r = .0135 if n == 1 else .0084
        for a, b in SPOTS[n]:
            c = w * (h + .0004) + u * a * .0178 + v * b * .0178; r_ = r * (1 if not k else q.uniform(.92, 1.10)); rod('Pip', tuple(c - w * .001), tuple(c + w * .0004), r_, ('pip_red' if n == 1 else 'pip') if not k else 'dieholes', 12, r_ * .96)
            if k: rod('Pip', tuple(c + w * .0003 + u * r_ * .16 + v * r_ * .14), tuple(c + w * .0007 + u * r_ * .16 + v * r_ * .14), r_ * .72, 'dieholes2', 10)
m = Mat('DieCheese'); n_ = m.noise(20, 6); M['diecheese'] = m.done(m.ramp(n_, [(.32, (.72, .40, .05)), (.64, (.98, .66, .14))]), .5, 0, n_, .12, .002, .15); M['dieholes'] = flat('DieHoles', (.30, .115, .008), .8); M['dieholes2'] = flat('DieHoles2', (.135, .045, .004), .9)
def cup():
    """A tin beaker, .13 across, .15 high, dented by many throws, with a strip of leather to hold it by; his crown scratched into it. Pivot the middle of its bottom."""
    n = 22; out = ((.004, .000), (.052, .000), (.0565, .004), (.0575, .012), (.0605, .080), (.0630, .140), (.0650, .1465), (.0645, .1500), (.0612, .1490), (.0605, .138), (.0580, .080), (.0545, .012), (.045, .0065), (.004, .006)); q = random.Random(9)
    ob = skin('Cup', [round_(r, y, n) for r, y in out], 'cuptin')
    for v in ob.data.vertices: p = v.co; k = noise.noise(p * 26) * .0034; r = math.hypot(p.x, p.y); v.co = Vector((p.x * (1 + k / max(r, .03)), p.y * (1 + k / max(r, .03)), p.z))
    band(.0592, .040, .092, .0030, 'leather', n, .0018); band(.0570, .010, .016, .0022, 'iron', n); band(.0625, .128, .133, .0022, 'iron', n)
    for k in range(9): y = .044 + k * .0055; rod('Stitch', (-.005, y, .0655 + y * .02), (.005, y + .003, .0655 + y * .02), .0011, 'thread', 3)
    q_ = [(-.020, 0), (-.016, .022), (-.008, .010), (0, .026), (.008, .010), (.016, .022), (.020, 0)]
    for a, b in zip(q_, q_[1:] + q_[:1]): pa, pb = [(v[0], v[1] + .098, -(.0633 + v[1] * .03) + v[0] ** 2 * 8.) for v in (a, b)]; rod('Scratch', pa, pb, .0012, 'pip', 4)
m = Mat('CupTin'); n_ = m.noise(9, 6); M['cuptin'] = m.done(m.mix(m.ramp(n_, [(.35, (.34, .335, .32)), (.65, (.58, .57, .54))]), m.ramp(m.noise(34, 5), [(.42, (1, 1, 1)), (.75, (.60, .50, .42))]), .7, 'MULTIPLY'), .42, .35, n_, .12, .003)


# ---- gingerbread for whoever comes with empty hands
def man(size, bites=0, at=(0, 0, 0), thick=.13):
    """A gingerbread man standing in the xy plane, `size` from middle to crown; the bites are taken out of his outline."""
    q = random.Random(41); pts = []
    def arc_(cx_, cy_, r, a0, a1, n): return [(cx_ + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy_ + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
    right = arc_(0, .62, .34, 90, -52, 9) + arc_(.70, .16, .165, 80, -88, 6) + [(.36, .00), (.30, -.22)] + arc_(.36, -.76, .185, 22, -160, 7) + [(.10, -.50)]
    out = right + [(0, -.44)] + [(-x, y) for x, y in reversed(right[1:])]; holes_ = ((.40, .92, .44), (-.76, .20, .46))[:bites]
    if bites:                                                                                # walk the outline; what lies in a bite is pushed to the bite's toothed edge
        dense = []; [dense.extend([(a[0] + (b[0] - a[0]) * t / 3, a[1] + (b[1] - a[1]) * t / 3) for t in range(3)]) for a, b in zip(out, out[1:] + out[:1])]; out = []
        for x, y in dense:
            for cx_, cy_, r in holes_:
                d = math.hypot(x - cx_, y - cy_)
                if d < r: a = math.atan2(-cy_ + .35, -cx_) if cy_ > .5 else -.05 ; b = math.atan2(y - cy_, x - cx_); m_ = 1.25 if cy_ > .5 else .37; b = a + max(-m_, min(m_, (b - a + math.pi) % math.tau - math.pi)); rr = r * (1 - .07 * abs(math.sin(b * 5.5))); x, y = cx_ + math.cos(b) * rr, cy_ + math.sin(b) * rr
            if not out or math.hypot(x - out[-1][0], y - out[-1][1]) > .02: out.append((x, y))
    k = size / .96; v3 = lambda x, y, z: (at[0] + x * k, at[1] + y * k, at[2] + z * k); t = thick
    shell = [[v3(x * s_, (y - 0) * s_, z) for x, y in out] for s_, z in ((.955, -t), (1., -t * .55), (1., t * .55), (.955, t))]
    bm = bmesh.new(); vs = [[bm.verts.new(P(p)) for p in row] for row in shell]; n = len(out)
    for a, b in zip(vs, vs[1:]):
        for j in range(n): bm.faces.new((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]))
    flat_ = [Vector(v) for v in out]; tris = delaunay_2d_cdt(flat_, [(i, (i + 1) % n) for i in range(n)], [], 0, 1e-6)
    for tri in tris[2]:
        o_ = [tris[3][i][0] if tris[3][i] else min(range(n), key=lambda j: (flat_[j] - tris[0][i]).length) for i in tri]; c = sum((flat_[i] for i in o_), Vector((0, 0))) / 3
        if within(c, out) and len(set(o_)) == 3: [bm.faces.new([row[i] for i in o_]) for row in (vs[0], vs[-1])]
    for f in bm.faces:
        c = f.calc_center_median(); x_, y_ = (c.x - at[0]) / k, (c.z - at[1]) / k; f.material_index = int(abs(f.normal.y) < .8 and any(math.hypot(x_ - a, y_ - b) < r * 1.03 for a, b, r in holes_))
    ob = finish(bm, 'Man', 'ginger', True, .7); ob.data.materials.append(M['crumb']); near = lambda x, y, m_=.0: not any(math.hypot(x - a, y - b) < r + m_ for a, b, r in holes_); z = -t - .012
    def line(points, r=.021):
        run = []
        for v in list(points) + [None]:
            if v and near(*v, .05): run.append(v3(v[0], v[1], z)); continue
            if len(run) > 1: tube('Icing', run, r * k, 'icing', 5, .5)
            run = []
    for s_ in (-1, 1):
        if near(s_ * .13, .70, .03): bead(v3(s_ * .13, .70, z), .042 * k, 'ink' if size > .05 else 'icing')
        line([(s_ * .60, .30), (s_ * .635, .24), (s_ * .60, .18), (s_ * .635, .12), (s_ * .60, .03)]); line([(s_ * .20, -.62), (s_ * .27, -.585), (s_ * .34, -.62), (s_ * .41, -.585), (s_ * .47, -.62)])
    line([(math.sin(a) * .19, .62 - math.cos(a) * .15) for a in [-1.0 + i * .4 for i in range(6)]])
    for y, c in ((.16, 'candy_red'), (-.08, 'candy_green'), (-.30, 'candy_red')):
        if near(0, y, .06): bead(v3(0, y, z), .055 * k, c)
    line([(-.24, .36), (-.12, .33), (0, .325), (.12, .33), (.24, .36)], .030)
    return ob
M['crumb'] = flat('Crumb', (.52, .29, .11), .95); M['candy_green'] = flat('CandyGreen', (.03, .30, .06), .3)
def treat_tin():
    """An old biscuit tin on a bracket: red, a snowflake on it, the lid leaning behind, three men looking out."""
    q = random.Random(13); x, y, z = TIN; w, h, d = .17, .16, .12
    block('Bracket', (x - .20, y - .030, -7.0), (x + .20, y, z + .125), 'timber', rough=.003)
    for s in (-1, 1): board('Strut', (x + s * .13, y - .26, -6.975), (x + s * .13, y - .028, z + .07), .034, .026, 'timber', (0, .7, .7)); nail((x + s * .15, y + .001, z + .09), (0, 1, 0))
    for lo, hi in (((-w, .002, d - .006), (w, h, d)), ((-w, .002, -d), (w, h, -d + .006)), ((-w, .002, -d), (-w + .006, h, d)), ((w - .006, .002, -d), (w, h, d)), ((-w, .002, -d), (w, .008, d))): block('Tin', (x + lo[0], y + lo[1], z + lo[2]), (x + hi[0], y + hi[1], z + hi[2]), 'redtin', .0015)['fine'] = 1.6
    for yy in (.006, h - .003):
        for a, b in (((-w, -d), (w, -d)), ((w, -d), (w, d)), ((w, d), (-w, d)), ((-w, d), (-w, -d))): rod('Edge', (x + a[0], y + yy, z + a[1]), (x + b[0], y + yy, z + b[1]), .0045, 'old_brass', 6)
    block('Lid', (x - w - .004, y + .02, -6.905), (x + w + .004, y + .30, -6.893), 'redtin', .003, turn=Matrix.Rotation(math.radians(7), 3, 'X'))
    c = (x, y + .078, z + d + .001)
    for k in range(6):
        a = math.tau * k / 6 + math.pi / 6; e = lambda r, o=0.: (c[0] + math.cos(a + o) * r, c[1] + math.sin(a + o) * r, c[2]); rod('Flake', c, e(.058), .0030, 'icing', 4)
        for r in (.026, .042): [rod('Flake', e(r), e(r + .016, o * (.018 / (r + .012)) * 1.6), .0024, 'icing', 4) for o in (-.45, .45)]
    for k, (a, t) in enumerate(((-.095, .10), (.0, -.05), (.098, .06))):
        before = set(bpy.data.objects); man(.082, 0, (0, 0, 0), .085); new = [o for o in bpy.data.objects if o not in before]
        for o in new: o.data.transform(Matrix.Translation(P((x + a, y + .150 + .012 * (k == 1), z - .02 + .03 * (k == 1)))) @ Matrix.Rotation(math.pi + t, 4, 'Z') @ Matrix.Rotation(-.10, 4, 'X') @ Matrix.Rotation(t * .8, 4, 'Y')); o['fine'] = 1.5
    for k in range(8): chunk('Paper', (x + q.uniform(-.13, .13), y + .118 + q.uniform(-.008, .010), z + q.uniform(-.08, .08)), q.uniform(.030, .045), 'paper', q.random(), .5, 9)
M['redtin'] = Mat('RedTin').done((.36, .020, .022), .38, .1); M['paper'] = flat('Paper', (.62, .56, .44), .9)
M['leather_dark'] = Mat('LeatherDark').done((.045, .020, .010), .6)


stairs_picture()
part('DiceBox', 'LifeRoom', dice_box, BOX); part('HatchShelf', 'LifeRoom', hatch_shelf, HATCH); part('VisitDoor.frame', 'LifeRoom', door_frame, DOOR); part('VisitDoor.leaf', 'LifeRoom', door_leaf, HINGE); part('VisitDoor.back', 'LifeRoom', door_back, DOOR, fine=1.); part('TreatTin', 'LifeRoom', treat_tin, TIN)
part('Prop.Die', 'LifeThings', lambda: die(0), away=(0, 0, 0), fine=2.); part('Prop.DieKing', 'LifeThings', lambda: die(1), away=(.5, 0, 0), fine=2.); part('Prop.DiceCup', 'LifeThings', cup, away=(1., 0, 0), fine=1.6)
for k in range(3): part('Prop.Treat' + ('', '1', '2')[k], 'LifeThings', lambda: man(.13, k), away=(1.5 + k * .5, 0, 0), fine=1.2); PARTS['Prop.Treat' + ('', '1', '2')[k]]['grow'] = 1 / .13
for n in ('Prop.Die', 'Prop.DieKing'): PARTS[n]['grow'] = 1 / DIE
def GLOWING():
    before = set(bpy.data.objects); dice_flame(); o = [o for o in bpy.data.objects if o not in before][0]; o.name = o.data.name = 'DiceFlame'; o.data.transform(Matrix.Translation(-P(BOX)) @ o.matrix_world); o.matrix_world = Matrix.Translation(P(BOX))
    m = bpy.data.materials.new('Glow.flame'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (1., .62, .22, 1); o.data.materials.clear(); o.data.materials.append(m); return [o]
if '--show' in argv:
    dice_flame()
    def dropped(name, at, turn, k=1., off=Vector()): [(lambda c: (scene.collection.objects.link(c), setattr(c, 'matrix_world', Matrix.Translation(P(at) + off) @ Matrix.Scale(k, 4) @ turn.to_matrix().to_4x4() @ Matrix.Translation(-PARTS[name]['pivot']) @ o.matrix_world)))(o.copy()) for o in PARTS[name]['obs']]
    from mathutils import Euler
    dropped('Prop.Die', (4.70, .662, .16), Euler((0, 0, .5)), .085 / .070); dropped('Prop.DieKing', (4.84, .662, -.02), Euler((math.pi / 2, 0, 1.2)), .085 / .070); dropped('Prop.DiceCup', (4.62, .622, .34), Euler((0, 0, 2.2)))
    for k in range(5): dropped(('Prop.Die', 'Prop.DieKing', 'Prop.Treat', 'Prop.Treat1', 'Prop.Treat2')[k], (.10 * (k - 2) * 2.2, 0, 30), Euler((.5, .3, .4)) if k < 2 else Euler((0, 0, 0)), 1., AWAY)
    dropped('Prop.DiceCup', (-.62, -.07, 30), Euler((.35, 0, 0)), 1., AWAY)
VIEWS = dict(dice=((3.25, 1.50, -.35), (4.9, .62, .12), 32), dicetop=((4.02, 1.45, .0), (4.80, .62, .10), 32), hatchin=((.75, 1.45, -2.9), (.40, .98, -4.2), 34), hatchout=((.15, 1.45, -5.6), (.42, .92, -4.2), 34), door=((4.7, 1.50, -4.45), (5.0, 1.10, -7.), 24), doornear=((4.9, 1.5, -5.6), (4.85, 1.22, -7.), 26), niche=((2.6, 1.6, 1.3), (5.4, 1.0, .10), 26),
             props=(tuple(AWAY[i] + (0, 30, 0)[i] for i in (0, 2, 1)), None, 40))
c_ = AWAY + P((0, 0, 30)); VIEWS['props'] = ((c_.x - .1, .32, c_.y - 1.25), (c_.x - .1, .0, c_.y), 38)
