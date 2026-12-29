"""Run by dig.py --dig yard: where the two new ways come out, into Map/PrisonYard.glb. Names, sizes and places are G's (parts.md in the notes of this work).
Cellar.*: a slanting cellar door at the glass wall of the hall, 1.5 along z, 1.4 along x, .55 high at the back (-x), .12 in front.
Siding.*: a timber mouth in a bank of snow, two flaps, five metres of rail with a buffer, the heap behind it; rails run to +z.
Like the drift: the sheets hold no light, only paint and the shade of hollows, for ordinary lit materials. YardSnow is snow alone (same white as Drift),
YardWood is wood, iron, brick and coal. Pivot: the ground in the middle of the door, the ground in the middle of the mouth."""
import ast
def borrow(file, *names):
    """Single functions out of a script that would build its own parts if it were run."""
    for n in ast.parse((ROOT / 'Authoring/prison' / file).read_text()).body:
        if isinstance(n, ast.FunctionDef) and n.name in names: exec(compile(ast.Module([n], []), file, 'exec'), globals())
borrow('escape.py', 'boulder', 'facing', 'chalk', 'nail', 'old_stone'); borrow('drift.py', 'lumped'); borrow('ways.py', 'truck', 'truck_wheel', 'heaped')
soft = lambda t: max(0., min(1., t)) ** 2 * (3 - 2 * max(0., min(1., t))); RAIL_, WR = .30, .135
m = Mat('YardSnow'); n = m.noise(1.6, 7, .6); f = m.noise(26, 6, .7); g = m.noise(120, 3); c = m.mix(m.ramp(n, [(.34, (.70, .76, .86)), (.64, (.90, .93, .98))]), m.ramp(f, [(.35, (.90,) * 3), (.68, (1.05,) * 3)]), .8, 'MULTIPLY'); M['yardsnow'] = m.done(m.mix(c, m.ramp(g, [(.62, (1, 1, 1)), (.72, (1.12, 1.12, 1.12))]), .8, 'MULTIPLY'), .9, 0, m.mix(f, n, .35), .6, .02)
m = Mat('SootySnow'); n = m.noise(2.6, 7, .7); M['sootsnow'] = m.done(m.mix(m.ramp(m.noise(20, 6), [(.35, (.66, .72, .82)), (.65, (.86, .90, .96))]), (.10, .105, .12), m.ramp(n, [(.52, (0,) * 3), (.70, (.75,) * 3)])), .9, 0, m.noise(26, 6), .6, .02)
M['nailhead'] = iron('NailHead', (.24, .24, .25), (.26, .11, .05), .05); M['chalkline'] = Mat('ChalkLine').done((.70, .69, .65), .95); M['hollow'] = flat('Hollow', (.004, .004, .004), 1.); M['old'] = old_stone('OldStone', (.16, .155, .16), (.27, .255, .24), (.38, .355, .32))
m = Mat('LumpDull'); cell_ = m.cells(7.); M['lumpdull'] = m.done(m.ramp(cell_, [(.15, (.020, .021, .026)), (.6, (.040, .043, .052)), (.95, (.080, .085, .10))]), .7, 0, m.noise(16, 6, .65), .35, .015)
m = Mat('IronPaint'); n_ = m.noise(4.5, 8, .72); f_ = m.noise(36, 5); M['ironpaint'] = m.done(m.mix(m.mix((.055, .105, .088), (.24, .095, .036), m.ramp(n_, [(.50, (0,) * 3), (.64, (1,) * 3)])), m.ramp(f_, [(.35, (.75,) * 3), (.66, (1.25,) * 3)]), .8, 'MULTIPLY'), .7, 0, f_, .25, .004)
def weathered(name, a, b, c):
    """Boards that have stood outside: greyer than in the mine, still warm enough to be wood."""
    for i in range(3): WOOD[name + 'xyz'[i]] = timber('Weathered' + name, a, b, c, i)
weathered('timber', (.105, .070, .046), (.215, .148, .096), (.33, .245, .165)); weathered('pale', (.17, .125, .085), (.31, .235, .160), (.45, .36, .25))


# ---- the cellar door
CX0, CX1, CZ, CB, CF = -.56, .66, .75, .55, .12; SLOPE = Vector((1.40, CF - CB)).normalized(); LONG_ = (CX1 - CX0) / SLOPE.x; LOW_ = -.30       # the slope runs from x -.70 to .70; the glass wall stands at x -.73, nothing of it may reach further back
top_of = lambda x: CB + (CF - CB) * (x + .70) / 1.40; HX = (CX0 + CX1) / 2
def cellar_frame():
    q = random.Random(14)
    for s in (-1, 1):                                                                         # two cheeks of old stone under a slanting beam
        for i in range(4):
            x0, x1 = -.70 + i * .345, -.70 + (i + 1) * .345 - .010; y1 = top_of(min(CX1, (x0 + x1) / 2)) - .055; n_rows = max(1, round((y1 + .05) / .22)); ys = [LOW_] + [-.05 + (y1 + .05) * k / n_rows for k in range(n_rows + 1)]
            for y0, y2 in zip(ys, ys[1:]): boulder('Cheek', (x0 + q.uniform(0, .01), y0, s * (CZ + .015) + (0 if s > 0 else -.19)), (x1, y2 - .010, s * (CZ + .015) + (.19 if s > 0 else 0)), 'old', q.uniform(1, 9), 2, .035, .012)
        a, b = (-.70, CB + .035), (CX1 + .12, top_of(CX1 + .12) + .035); board('Curb', (a[0], a[1], s * (CZ + .085)), (b[0], b[1], s * (CZ + .085)), .19, .085, 'timber', (0, 0, 1))
    boulder('BackWall', (-.71, LOW_, -CZ - .10), (CX0 - .015, CB - .02, CZ + .10), 'old', 3.3, 4, .04, .014); block('BackBeam', (-.71, CB - .06, -CZ - .19), (CX0 + .005, CB + .075, CZ + .19), 'timber', rough=.004)
    boulder('Doorstep', (CX1 + .005, LOW_, -CZ - .12), (CX1 + .20, top_of(CX1) - .055, CZ + .12), 'old', 7.7, 4, .04, .012); block('Sill', (CX1 - .005, top_of(CX1) - .075, -CZ - .10), (CX1 + .10, top_of(CX1) + .010, CZ + .10), 'pale', rough=.005)
    for s in (-1, 1):
        for x in (HX - .40, HX + .40): y = top_of(x); board('Pin', (x - .06, top_of(x - .06) + .060, s * (CZ + .030)), (x + .06, top_of(x + .06) + .060, s * (CZ + .030)), .045, .030, 'iron', (0, 0, 1))
def cellar_leaf(s):
    """About the middle of its hinge, whose line runs down the slope; shut. s -1: the leaf at -z."""
    up = Vector((-SLOPE.y, SLOPE.x)); at = lambda u, v, h: (SLOPE.x * u + up.x * h, SLOPE.y * u + up.y * h, -s * v); q = random.Random(20 + s); w = (CZ - .012) / 3        # u down the slope, v from the hinge to the middle, h out of the plane
    for i in range(3): board('Leaf', at(-LONG_ / 2 + .012, (i + .5) * w, .022), at(LONG_ / 2 - .012, (i + .5) * w, .022), w - .007, .034, 'pale' if i == 1 else 'timber', (0, 0, 1))
    for u in (-.45, .45): board('LeafBar', at(u, .03, -.012), at(u, CZ - .03, -.012), .095, .030, 'timber', (SLOPE.x, SLOPE.y, 0)); board('Strap', at(u * .93, .0, .043), at(u * .93, CZ * .72, .043), .050, .009, 'rust', (SLOPE.x, SLOPE.y, 0)); [rod('Bolt', at(u * .93, v, .046), at(u * .93, v, .057), .013, 'iron', 6, .009) for v in (.10, .28, .46)]
    c = at(.10, CZ - .115, .062); ring('Pull', c, .048, .0085, 'iron', (up.x, up.y, 0), 22); rod('Staple', at(.10 - .046, CZ - .115, .040), at(.10 - .046, CZ - .115, .066), .011, 'iron', 6)
def cellar_mouth():
    """Down into the dark. The ground of the estate lies just under it, so the hole is only a hand deep: two treads, then black that follows the slope."""
    zf = CZ - .02; deep = .115; under = lambda x, d: top_of(x) - d
    for s in (-1, 1): skin('Side', [[(CX0 + .005, under(CX0, deep), s * zf), (CX1 - .005, under(CX1, deep), s * zf)], [(CX0 + .005, under(CX0, .02), s * zf), (CX1 - .005, under(CX1, .02), s * zf)]], 'brickdark', False, False, (0, 0, -s))
    skin('Side', [[(CX0 + .008, under(CX0, deep), -zf), (CX0 + .008, under(CX0, deep), zf)], [(CX0 + .008, under(CX0, .02), -zf), (CX0 + .008, under(CX0, .02), zf)]], 'brickdark', False, False, (1, 0, 0)); skin('Deep', [[(CX0, under(CX0, deep), -zf), (CX1, under(CX1, deep), -zf)], [(CX0, under(CX0, deep), zf), (CX1, under(CX1, deep), zf)]], 'hollow', False, False, (0, 1, 0))
    for i, d in enumerate((.050, .088)): x = CX1 - .012 - i * .190; board('Tread', (x - .075, under(x - .075, d), -zf + .006), (x - .075, under(x - .075, d), zf - .006), .150, .018, ('treada', 'treadb')[i], (SLOPE.x, SLOPE.y, 0))
M['brickdark'] = flat('BrickDark', (.055, .036, .030), 1.); M['treada'] = flat('TreadA', (.115, .082, .056), .9); M['treadb'] = flat('TreadB', (.052, .040, .031), .95); M['treadc'] = flat('TreadC', (.018, .015, .013), 1.)
def blanket(name, height, x0, x1, z0, z1, nx, nz, mat='yardsnow', keep=None, under=None):
    """A cloth of snow over map x, z; what `height` gives as None is left out; `under`: how thick it is at its open edges."""
    bm = bmesh.new(); g = [[None] * (nz + 1) for _ in range(nx + 1)]
    for i in range(nx + 1):
        for j in range(nz + 1): x, z = x0 + (x1 - x0) * i / nx, z0 + (z1 - z0) * j / nz; y = height(x, z); g[i][j] = bm.verts.new(P((x, y, z))) if y is not None else None
    for i in range(nx):
        for j in range(nz):
            f = (g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1])
            if all(f) and (not keep or keep(x0 + (x1 - x0) * (i + .5) / nx, z0 + (z1 - z0) * (j + .5) / nz)): bm.faces.new(f)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); return facing(finish(bm, name, mat, True, 1.1), (0, 1, 0))
def cellar_snow():
    """What lies on the two leaves and flies off: thick in the middle, rolled over at its edges. The leaves are 6 cm thick with their straps."""
    def h(x, z):
        e = min((x - CX0 + .02) / .20, (CX1 + .06 - x) / .22, (CZ + .02 - abs(z)) / .20); t = soft(e); p = Vector((x, z, 0)); return top_of(x) + .020 + (.155 + .050 * noise.noise(p * 2.2) + .018 * noise.noise(p * 6)) * t ** .6
    blanket('Snowed', h, CX0 - .02, CX1 + .06, -CZ - .02, CZ + .02, 18, 20)
def cellar_drift():
    """Snow blown against the frame; it stays when the leaves open."""
    def h(x, z):
        d = max(x - CX1 - .16, abs(z) - CZ - .185, 0); inside = d <= 0; p = Vector((x, z, 3)); lee = .5 + .5 * soft((z + 1.2) / 2.4); high = min(top_of(max(-.70, min(CX1, x))) - .19, .16 + .20 * lee); y = high * soft((1.0 - d) / .95) + (.030 * noise.noise(p * 2.1) + .012 * noise.noise(p * 6)) * soft((1.05 - d) / .3); return None if inside else y - .07 * soft((d - .80) / .25)
    blanket('Blown', h, -.71, CX1 + 1.25, -CZ - 1.20, CZ + 1.20, 30, 38); q = random.Random(5)
    for k in range(10): x, z = q.uniform(CX1 + .22, CX1 + .85), q.uniform(-1.2, 1.2); lumped('Lump', (x, .10, z), q.uniform(.03, .075), q.random(), 'yardsnow', .7)


# ---- the siding
WOODS = ('gable_a', 'gable_b'); M['gable_a'], M['gable_b'] = WOOD['timberz'], WOOD['palez']
def siding_shed():
    q = random.Random(50); w, h = .75, 1.60
    for s in (-1, 1):
        block('Post', (s * (w + .09) - .08, -.12, -.09), (s * (w + .09) + .08, h + .10, .09), 'timber', rough=.010); board('Brace', (s * (w + .08), h - .42, .04), (s * (w - .30), h + .02, .04), .080, .070, 'timber', (0, 0, 1)); block('Strap', (s * (w + .09) - .088, .30, -.098), (s * (w + .09) + .088, .37, .098), 'rust', .004)
        for k in range(5): block('Wall', (s * (w + .06) - .020, .0 + k * .33, -1.65), (s * (w + .06) + .020, .315 + k * .33, -.08), 'pale' if (k + s) % 3 == 0 else 'timber', rough=.005)
    block('Lintel', (-w - .32, h, -.11), (w + .32, h + .19, .11), 'timber', rough=.012); skin('Dark', [[(-w - .06, -.02, -1.60), (w + .06, -.02, -1.60)], [(-w - .06, h + .05, -1.60), (w + .06, h + .05, -1.60)]], 'hollow', False, False, (0, 0, 1)); skin('Dark', [[(-w - .06, h + .03, -1.62), (w + .06, h + .03, -1.62)], [(-w - .06, h + .03, -.08), (w + .06, h + .03, -.08)]], 'hollow', False, False, (0, -1, 0)); skin('Dark', [[(-w - .06, .012, -1.62), (w + .06, .012, -1.62)], [(-w - .06, .012, -.02), (w + .06, .012, -.02)]], 'treadc', False, False, (0, 1, 0))
    ridge, eave = h + .82, h + .12                                                          # a little gable, boarded, with a roof that stands out
    for i in range(8):                                                                       # each board sawn off along the roof
        x0, x1 = -1.12 + i * .28, -1.12 + (i + 1) * .28 - .007; low = h + .17; roof_ = lambda x: ridge - abs(x) * .74 / 1.32 - .012; pts = [(x0, low), (x1, low), (x1, max(low + .01, roof_(x1)))] + ([(0, roof_(0))] if x0 < 0 < x1 else []) + [(x0, max(low + .01, roof_(x0)))]; skin('Gable', [[(x, y, z) for x, y in pts] for z in (-.045, -.008)], WOODS[i % 4 == 1], True, True)
    for s in (-1, 1):
        for k in range(4): t0, t1 = k / 4, (k + 1) / 4; a, b = (s * 1.32 * t0, ridge + .03 - .74 * t0), (s * 1.32 * t1, ridge + .03 - .74 * t1); mx_, my_ = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2 + .020 * (k % 2); board('Roof', (mx_, my_, -.62), (mx_, my_, .30), math.dist(a, b) + .030, .032, 'timber' if k % 3 else 'pale', (b[0] - a[0], b[1] - a[1], 0))
    x, y = 0, h + .43; rod('Sign', (x, y, -.004), (x, y, .034), .185, 'pale', 26); ring('Sign', (x, y, .034), .182, .014, 'rust', (0, 0, 1), 34)                # a round board: a lump of coal and a crown over it
    chunk('SignCoal', (x, y - .035, .045), .085, 'lumpdull', 4, .9, 12); chalk([(x + a, y + .055 + b, .037) for a, b in ((-.062, 0), (-.070, .070), (-.034, .032), (-.010, .084), (.014, .032), (.048, .074), (.056, 0), (-.062, 0))], (0, 0, 1), .0060)
    lamp_shape(w - .12, h - .02, .22, 1.1); rod('LampArm', (w - .12, h + .03, .08), (w - .12, h + .03, .26), .012, 'iron', 6)
def siding_flap(s):
    """About its hinge at the post (middle of its height is y .86); shut. s -1: the one at -x."""
    q = random.Random(60 + s); w = .742; out = lambda a: -s * a
    for i in range(3): a, b = sorted((out(.004 + i * w / 3), out((i + 1) * w / 3 - .004))); block('Flap', (a, .14 - .86, -.018), (b, 1.585 - .86, .018), 'pale' if i == 1 else 'timber', turn=None, rough=.004)
    for y in (.42, 1.30): a, b = sorted((out(.02), out(w - .03))); block('Bar', (a, y - .86 - .050, .018), (b, y - .86 + .050, .046), 'timber', rough=.004); [nail((out(v), y - .86, .049), (0, 0, 1), .013) for v in (.12, .37, .62)]; a, b = sorted((out(-.01), out(.34))); block('Hinge', (a, y - .86 - .024, .046), (b, y - .86 + .024, .055), 'rust', .003)
    board('Slash', (out(.06), .50 - .86, .030), (out(w - .07), 1.22 - .86, .030), .080, .022, 'timber', (0, 1, 0))
def siding_rails():
    """Rail top .125, sleepers .075: they stand clear of 6 cm of snow. Truck: its pivot at y .04. The buffer at z 4.6."""
    q = random.Random(70); [block('Rail', (s * RAIL_ - .028, .070, -1.6), (s * RAIL_ + .028, .125, 4.66), 'rust', .006) for s in (-1, 1)]; z = -1.4
    while z < 4.6: block('Sleeper', (-.50 + q.uniform(-.04, .03), -.05, z - .09), (.50 + q.uniform(-.03, .04), .075, z + .09), 'timber' if q.random() < .7 else 'pale', turn=Matrix.Rotation(q.uniform(-.04, .04), 3, 'Z'), rough=.008); z += .60
    for s in (-1, 1): block('Stop', (s * .33 - .075, -.10, 4.62), (s * .33 + .075, .60, 4.78), 'timber', rough=.010); board('StopStay', (s * .33, .46, 4.76), (s * .33, .02, 5.12), .10, .085, 'timber', (1, 0, 0)); rod('Pad', (s * .17, .300, 4.555), (s * .17, .300, 4.62), .070, 'sack', 14, .060); rod('Pad', (s * .17, .300, 4.60), (s * .17, .300, 4.625), .080, 'rust', 14)
    block('StopBeam', (-.56, .20, 4.60), (.56, .40, 4.70), 'timber', rough=.010); [block('Warn', (x - .055, .205, 4.592), (x + .055, .395, 4.602), 'candy_red' if i % 2 == 0 else 'icing', .001) for i, x in ((0, -.48), (1, -.365), (0, -.25), (0, .25), (1, .365), (0, .48))]
def bank_height(x, z):
    """Snow over the shed's back, 3.5 wide, to 2.9 behind the mouth; at its edge it lies on the ground."""
    a, b = min(1, abs(x) / 1.74), min(1, max(0, -z / 2.90)); p = Vector((x, z, 0)); r = (a ** 2.7 + max(0, (b - .12) / .88) ** 2.7) ** (1 / 2.7); k = max(0, 1 - r ** 2.8) ** .58; y = -.07 + (2.30 + .36 * soft((-z - .30) / .55)) * k + (.110 * noise.noise(p * 1.4) + .040 * noise.noise(p * 4.2)) * min(1, k * 2.2)
    return min(y, 2.47 - .5606 * abs(x)) if z > -.56 else y                                  # under the little roof it stays under it, behind it it closes over its edge
def siding_bank():
    nx, nz = 24, 20; xs = [1.74 * math.sin(math.pi / 2 * (-1 + 2 * i / nx)) for i in range(nx + 1)]; zs = [-.06 - 2.84 * math.sin(math.pi / 2 * j / nz) for j in range(nz + 1)]; rows = [[(x, bank_height(x, z), z) for z in zs] for x in xs]; bm = bmesh.new(); g = [[bm.verts.new(P(p)) for p in r] for r in rows]
    for i in range(nx):
        for j in range(nz): bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
    facing(finish(bm, 'Bank', 'yardsnow', True, 1.1), (0, 1, 0)); q = random.Random(71)
    for s in (-1, 1):                                                                         # its front, left and right of the timber: slumped, wider at the foot
        bm = bmesh.new(); rows = []; us = [i / 7 for i in range(8)]
        for j in range(10):
            t = j / 9; row = []
            for u in us: x = s * (.875 + .865 * math.sin(math.pi / 2 * u)); top_ = max(-.06, bank_height(x, -.06)); p = Vector((x * 1.3, t * 2.2, 7)); y = -.07 + (top_ + .07) * t; out = (.62 * (1 - t) ** 1.7 + .10 * math.sin(math.pi * t)) * (1 - .55 * u ** 2) * min(1, top_ + .35); row.append(bm.verts.new(P((x + s * .10 * (1 - t) * u, y, -.06 + out + (.13 * noise.noise(p * 1.7) + .05 * noise.noise(p * 4)) * math.sin(math.pi * min(1, t * 1.02)) * (.35 if u == 0 else 1)))))
            rows.append(row)
        for a, b in zip(rows, rows[1:]):
            for i in range(7): bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
        facing(finish(bm, 'BankFront', 'yardsnow', True, 1.1), (0, .3, 1))
    ridge = 1.60 + .82; rows = []
    for i in range(17):                                                                       # snow on the little roof, one piece over the ridge, rolled over at the eaves
        u = -1 + i / 8; t = abs(u); x = 1.38 * u; y = ridge + .085 - .74 * 1.38 / 1.32 * t + .030 * math.exp(-(t / .12) ** 2); k = .150 * (1 - .20 * t) * (1 if t < .99 else .12); rows.append([(x, y - .045 * (e == 0) + k * e + .022 * noise.noise(Vector((x * 3, j, 2))) * (e > .5), -.68 + 1.05 * j / 8) for j, e in enumerate((0, .72, 1, 1.06, 1, 1.05, 1, .74, 0))])
    skin('RoofSnow', rows, 'yardsnow', False, False, (0, 1, 0))
    for k in range(11): lumped('Lump', (q.choice((-1, 1)) * q.uniform(1.05, 1.7), .02, q.uniform(.45, 1.0)), q.uniform(.04, .11), q.random(), 'yardsnow', .7)
def heap_height(x, z):
    r = math.hypot(x / 1.30, (z - 6.45) / 1.20); p = Vector((x, z, 0)); return -.06 + .92 * max(0, 1 - r ** 1.7) ** .85 * (1 + .16 * noise.noise(p * 1.6)) + .05 * noise.noise(p * 3.6) * (r < .95)
def siding_heap():
    """Soft: old snow with coal in it. Coal lumps are a node of their own (Siding.coal), so that the snow keeps the yard's white."""
    blanket('Heap', heap_height, -1.36, 1.36, 5.22, 7.70, 26, 24, 'sootsnow', keep=lambda x, z: math.hypot(x / 1.30, (z - 6.45) / 1.20) < 1.04)
def siding_coal():
    q = random.Random(72)
    for k in range(84): a, r = q.uniform(0, math.tau), q.uniform(0, 1) ** .55; x, z = math.cos(a) * r * 1.18, 6.45 + math.sin(a) * r * 1.08; s_ = q.uniform(.060, .165) * (1.1 - .35 * r); chunk('Coal', (x, heap_height(x, z) + s_ * .22, z), s_, 'lumpdull', q.random(), .85, 13)
    for k in range(26): x, z = q.uniform(-.85, .85), q.uniform(1.0, 5.1); chunk('Spilt', (x, .075, z), q.uniform(.018, .05), 'lumpdull', q.random(), .8, 9)


y_ = lambda n_, sheet_, make, i, fine=1.: part(n_, sheet_, make, away=(i, 0, 0), fine=fine)
y_('Cellar.frame', 'YardWood', cellar_frame, 0); y_('Cellar.mouth', 'YardWood', cellar_mouth, 0); y_('Cellar.snow', 'YardSnow', cellar_snow, 0); y_('Cellar.drift', 'YardSnow', cellar_drift, 0)
HING = lambda s: Vector((HX, top_of(HX), s * CZ))
for s_, n_ in ((-1, 'L'), (1, 'R')): h_ = HING(s_); part('Cellar.leaf.' + n_, 'YardWood', lambda: cellar_leaf(s_), away=(32, .9, s_ * 3), fine=1.1); PARTS['Cellar.leaf.' + n_]['put'] = P(tuple(h_))
for n_, sheet_, mk in (('Siding.shed', 'YardWood', siding_shed), ('Siding.rails', 'YardWood', siding_rails), ('Siding.coal', 'YardWood', siding_coal), ('Siding.bank', 'YardSnow', siding_bank), ('Siding.heap', 'YardSnow', siding_heap)): y_(n_, sheet_, mk, 12, .9)
for s_, n_ in ((-1, 'L'), (1, 'R')): part('Siding.flap.' + n_, 'YardWood', lambda: siding_flap(s_), away=(36, .9, s_ * 3), fine=1.); PARTS['Siding.flap.' + n_]['put'] = P((s_ * .75, .86, 0))
part('Siding.truck', 'YardWood', truck, away=(22, 0, 0), fine=1.); part('Siding.wheel', 'YardWood', truck_wheel, away=(26, 0, 0))
SIZES = dict(YardWood=2048, YardSnow=1024)
def pale_sky():
    """The same pale sky from everywhere: what is painted is the thing itself and the shade in its hollows."""
    for o in bpy.data.objects:
        if o.type == 'LIGHT' or o.type == 'MESH' and 'part' not in o: o.hide_render = True
    world((.94, .97, 1.), .66); bpy.ops.mesh.primitive_plane_add(size=80, location=AWAY + Vector((10, 0, -.004))); bpy.context.object.data.materials.append(M['yardsnow']); bpy.context.object.name = 'YardGround'
def BEFORE(sheet_, final):
    """Snow lies over wood: the wood is painted without what will fly off it, or it would be black under it."""
    if 'YardGround' not in bpy.data.objects: pale_sky()
    for n, p in PARTS.items():
        for o in p['obs']: o.hide_render = n == 'Cellar.snow' and sheet_ == 'YardWood'
    for o in final: o.hide_render = False
VIEWS = dict()
if '--show' in argv:
    pale_sky(); world((.10, .16, .30), .55); gone_ = bpy.data.objects['YardGround']; gone_.location.z = AWAY.z; opened_ = '--opened' in argv
    d = bpy.data.lights.new('Moon', 'SUN'); d.color = (.62, .76, 1.); d.energy = 1.1; d.angle = .03; o = bpy.data.objects.new('Moon', d); scene.collection.objects.link(o); o.rotation_euler = Vector((-.45, .55, -.62)).to_track_quat('-Z', 'Y').to_euler()
    for x, z in ((3.2, 3.4), (15.4, 4.4)): d = bpy.data.lights.new('YardLamp', 'POINT'); d.color = (1., .62, .30); d.energy = 240; d.shadow_soft_size = .1; o = bpy.data.objects.new('YardLamp', d); scene.collection.objects.link(o); o.location = AWAY + Vector((x, z, 2.8))
    def turned(n, axis, angle): c = PARTS[n]['pivot']; [setattr(o, 'matrix_world', Matrix.Translation(c) @ Matrix.Rotation(math.radians(angle), 4, axis) @ Matrix.Translation(-c) @ o.matrix_world) for o in PARTS[n]['obs']]
    for o in PARTS['Cellar.mouth']['obs'] + PARTS['Cellar.frame']['obs']: pass
    for n, to_ in [('Cellar.leaf.' + n_, tuple(HING(s_))) for s_, n_ in ((-1, 'L'), (1, 'R'))] + [('Siding.flap.' + n_, (12 + s_ * .75, .86, 0)) for s_, n_ in ((-1, 'L'), (1, 'R'))]:
        v = AWAY + P(to_); [setattr(o, 'matrix_world', Matrix.Translation(v - PARTS[n]['pivot']) @ o.matrix_world) for o in PARTS[n]['obs']]; PARTS[n]['pivot'] = v
    if opened_:
        ax = P((SLOPE.x, SLOPE.y, 0)); turned('Cellar.leaf.L', ax, -165); turned('Cellar.leaf.R', ax, 165); [setattr(o, 'hide_render', True) for o in PARTS['Cellar.snow']['obs']]; turned('Siding.flap.L', 'Z', 100); turned('Siding.flap.R', 'Z', -100)
    k_ = Matrix.Translation(P((12 - 22, .04, 3.5 if opened_ else 2.2))) ; c_ = AWAY + P((22, 0, 0))
    for o in PARTS['Siding.truck']['obs']: o.matrix_world = k_ @ Matrix.Translation(c_) @ Matrix.Rotation(math.radians(90), 4, 'Z') @ Matrix.Translation(-c_) @ o.matrix_world
    for a in (-.32, .32):
        for b in (-.30, .30):
            for o in PARTS['Siding.wheel']['obs']: c = o.copy(); scene.collection.objects.link(c); c.matrix_world = k_ @ Matrix.Translation(c_) @ Matrix.Rotation(math.radians(90), 4, 'Z') @ Matrix.Translation(P((a, .22, b)) - PARTS['Siding.wheel']['pivot']) @ o.matrix_world
v_ = lambda x, h, z: (AWAY.x + x, h, AWAY.y + z)
VIEWS = dict(cellardoor=(v_(3.4, 1.5, -2.2), v_(.05, .15, 0), 30), cellarabove=(v_(2.0, 2.1, .5), v_(0, .1, 0), 26), siding=(v_(16.4, 1.65, 6.4), v_(12, .75, 1.6), 24), sidingfront=(v_(12.6, 1.5, 5.0), v_(12, 1.05, 0), 26), sidingfar=(v_(17.5, 1.7, 13.5), v_(12, .8, 2.5), 34), sidingheap=(v_(10.2, 1.7, 8.9), v_(12, .4, 5.6), 28))
