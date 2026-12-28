"""The picks one grows into (run inside room.py by dig.py --dig mine): bright steel, crystal, gold. Handle, length and pivot are those of
today's Prop.Pick (handle y -.48 to .44, the head along z), the front point stays at (0, .30, .335)."""
BEND = lambda z: .42 + .0707 * abs(z) - 1.28 * z * z                                                     # the line of the head: (0, .42), (.17, .395), (.335, .30)


def horn_of(name, s, rows, mat, sides=6, end=None):
    """One arm of a head along the bend: rows of (distance, half height, half thickness); `s` which way."""
    out = []
    for z, h, w in rows:
        slope = .0707 - 2.56 * z; n = Vector((0, 1, -slope * s)).normalized(); c = Vector((0, BEND(z), z * s))
        out.append([tuple(c + n * h * math.sin(a) + Vector((w * math.cos(a), 0, 0))) for a in [math.tau * (j + .0) / sides + math.pi / 2 for j in range(sides)]])
    return skin(name, out, mat, True, True)
def handle(wood, grip, pommel, rings):
    rod('Handle', (0, -.46, 0), (0, .44, 0), .0195, wood, 10, .0235)
    skin('Grip', [[(math.cos(math.tau * i / 8) * r_, -.405 + j * .0215, math.sin(math.tau * i / 8) * r_) for i in range(8)] for j, r_ in enumerate([.0215, .0262] * 5 + [.0215])], grip, True, True)       # cord wound round it
    for y in (-.415, -.183): rod('Grip', (0, y - .006, 0), (0, y + .006, 0), .0268, rings, 10)
    rod('Pommel', (0, -.485, 0), (0, -.455, 0), .024, pommel, 8, .021)
def collar(mat, trim, high=.050):
    block('Collar', (-.036, .420 - high, -.048), (.036, .420 + high, .048), mat, .009)
    for y in (.420 - high, .420 + high - .012): block('Collar', (-.040, y, -.052), (.040, y + .012, .052), trim, .003)
def pick_steel():
    """The same tool, made by a better smith: one long clean curve, a point in front, a chisel behind."""
    handle('timber', 'leather', 'bright_steel', 'bright_steel'); collar('dark_steel', 'bright_brass')
    horn_of('Head', 1, [(.030, .034, .027), (.100, .032, .025), (.170, .027, .021), (.235, .020, .016), (.290, .012, .010), (.335, .0015, .0015)], 'bright_steel')
    horn_of('Head', -1, [(.030, .034, .027), (.100, .031, .026), (.170, .023, .028), (.235, .015, .032), (.290, .008, .036), (.325, .0020, .040)], 'bright_steel', 6)
    for s in (-1, 1):
        rod('Rivet', (s * .034, .42, 0), (s * .044, .42, 0), .014, 'bright_brass', 8, .009); horn_of('Line', s, [(.055, .006, .0268), (.120, .005, .0255), (.185, .003, .0215 if s > 0 else .030)], 'bright_brass', 4)
def pick_crystal():
    """Two long crystals grown out of a silver claw, lit from the root."""
    q = random.Random(61); handle('timber', 'cord', 'crystal_sea', 'bright_steel'); collar('dark_steel', 'bright_steel', .044)
    for s in (-1, 1):
        ob = horn_of('Spike', s, [(.030, .033, .029), (.105, .040, .034), (.185, .034, .029), (.262, .023, .019), (.335, .0015, .0015)], 'crystal_sea', 6); ob.data.shade_flat(); glow_from(ob, lambda v: .25 + .75 * min(1, abs(v.co.y) / .30) ** 1.4)
        for e in (-1, 1): board('Claw', (e * .034, .425, s * .040), (e * .024, BEND(.125) + .004, s * .125), .026, .010, 'bright_steel', (0, 1, 0))
        for k in range(3): z = q.uniform(.05, .15); a = q.uniform(-.7, .7); crystal(q, (math.sin(a) * .018, BEND(z) + .024, s * z), (math.sin(a) * .8, 1., s * q.uniform(.3, .9)), q.uniform(.045, .075), .0095, 'crystal_' + ('rose', 'sea', 'rose')[k])
    for a in range(4): t = math.tau * a / 4 + .4; crystal(q, (math.cos(t) * .010, .462, math.sin(t) * .010), (math.cos(t) * .45, 1., math.sin(t) * .45), .075 if a else .105, .012, 'crystal_rose' if a % 2 else 'crystal_sea')
def pick_gold():
    """A king's pick: heavy gold, a small crown where the wedge would be, a ruby in the collar, the edges still hot."""
    handle('timber', 'red_cord', 'bright_gold', 'bright_gold'); collar('bright_gold', 'bright_gold', .056); bead((0, -.492, 0), .0265, 'bright_gold')
    for s in (-1, 1):
        horn_of('Head', s, [(.030, .040, .032), (.075, .046, .035), (.110, .036, .029), (.165, .039, .031), (.200, .028, .023), (.250, .026, .020), (.290, .014, .011)], 'bright_gold', 8); horn_of('Tip', s, [(.286, .0150, .0118), (.312, .0080, .0065), (.335, .0015, .0015)], 'hot', 8)
        bead((s * .040, .42, 0), .0175, 'ruby', .9); horn_of('Vein', s, [(.060, .0050, .0345), (.120, .0045, .0305), (.190, .0035, .0245), (.255, .0025, .0195)], 'hot', 4)
    for i in range(5): t = math.tau * i / 5; o = Vector((math.cos(t), 0, math.sin(t))); plate_at('Crown', Vector((0, .476, 0)) + o * .030, o, [(-.017, 0), (0, .050), (.017, 0)], .0045, 'bright_gold'); bead(tuple(Vector((0, .530, 0)) + o * .036), .0072, 'ruby' if i % 2 == 0 else 'bright_gold')
    rod('Crown', (0, .472, 0), (0, .485, 0), .037, 'bright_gold', 10)
def plate_at(name, at, out, shape_, thick, mat):
    """A small flat piece standing up at a place, its broad side to the outside."""
    u = Vector((out.z, 0, -out.x)); return skin(name, [[tuple(at + u * x + Vector((0, y, 0)) + out * (z + y * .12)) for x, y in shape_] for z in (-thick / 2, thick / 2)], mat, True, True)
def glow_from(ob, how):
    a = ob.data.attributes.get('heat') or ob.data.attributes.new('heat', 'FLOAT', 'POINT'); a.data.foreach_set('value', [how(v) for v in ob.data.vertices])


def picks(put):
    M['leather'] = flat('Leather', (.10, .042, .018), .85); M['cord'] = flat('Cord', (.045, .10, .20), .9); M['red_cord'] = flat('RedCord', (.36, .018, .022), .85); M['dark_steel'] = Mat('DarkSteel').done((.16, .17, .20), .38, .5)
    M['bright_gold'] = Mat('BrightGold').done((1., .62, .13), .28, .55); M['hot'] = light('Hot', (1., .74, .32), 1.05)
    for k, make in enumerate((pick_steel, pick_crystal, pick_gold)): put(f'Prop.Pick{k + 1}', 'Things', make, 1., 1.25)
