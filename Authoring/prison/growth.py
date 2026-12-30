"""Run by dig.py --dig growth: what one grows into in the mine, into Map/PrisonGrowth.glb.
GrowthCharms: Prop.Charm.magnet/fox/fork/spark/ring/icicle/tail, each in a ball of radius 1 about its pivot, its top at the cord, looking along -z
    (bell, mittens and star are the mine's own finds: Bell, Mitten, Star).
GrowthThings: Prop.Pick4 (the pick of the mountain's heart, handle and points as the others), Prop.Lamp (looks along +z, pivot its back on the cap),
    Prop.Cracker (pivot its middle), Canary.cage/bird/head, Grown.bell/bell.arm/can/rim/lantern (about the cart's pivot, bell about its pin).
GrowthBench: Bench, lit where it stands: hooks towards the coal (+z), its back to the room."""
include('dig_wall.py'); metals(); include('dig_picks.py')
BENCH_AT = (-5.6, 0, 2.6)


def egg(c, r, seed, n=26, mat='foxwood', rough=.05):
    """A body cut out of wood with a knife: the hull of points round about an egg."""
    q = random.Random(seed); pts = []
    for i in range(n):
        y = 1 - 2 * (i + .5) / n; a = i * 2.39996 + q.uniform(-.25, .25); k = math.sqrt(max(0, 1 - y * y)); s = 1 + q.uniform(-rough, rough); pts.append((c[0] + r[0] * k * math.cos(a) * s, c[1] + r[1] * y * s, c[2] + r[2] * k * math.sin(a) * s))
    return hull('Carved', pts, mat, None, 0., True)
def horn(name, path, radii, mats, n=10):
    """A tube whose thickness goes with the way."""
    rows = []; path = [Vector(p) for p in path]
    for i, (p, k) in enumerate(zip(path, radii)):
        d = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized(); u = d.cross(Vector((0, 0, 1))); u = u.normalized() if u.length > .2 else d.cross(Vector((1, 0, 0))).normalized(); v = d.cross(u)
        rows.append([tuple(p + (u * math.cos(math.tau * j / n) + v * math.sin(math.tau * j / n)) * k) for j in range(n)])
    return skin(name, rows, mats, True, True)
def bar(name, path, w, d, mats):
    """A flat bar bent in the x-y plane: so wide across the way, so deep along z, its edges broken a little."""
    rows = []; path = [Vector((*p, 0)) for p in path]; e = .28 * min(w, d)
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized(); u = Vector((-t.y, t.x, 0)); z = Vector((0, 0, 1))
        rows.append([tuple(p + u * a + z * b) for a, b in ((w - e, d), (w, d - e), (w, e - d), (w - e, -d), (e - w, -d), (-w, e - d), (-w, d - e), (e - w, d))])
    return skin(name, rows, mats, True, True)
arc = lambda cx, cy, r, a0, a1, n: [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / (n - 1))), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / (n - 1)))) for i in range(n)]
def eye_screw(y, mat='old_steel'): rod('Screw', (0, y - .030, 0), (0, y, 0), .0045, mat, 8); ring('Eye', (0, y + .010, 0), .0105, .0036, mat, (0, 0, 1), 16)


def paints():
    def wood_(name, a, b, c): m = Mat(name); n = m.noise(14, 6, .6, (1., 1., 3.)); return m.done(m.ramp(n, [(.30, a), (.52, b), (.74, c)]), .55, 0, m.noise(60, 3), .25, .002)
    M['foxwood'] = wood_('FoxWood', (.40, .10, .015), (.66, .20, .035), (.86, .36, .09)); M['foxcream'] = wood_('FoxCream', (.62, .48, .30), (.80, .68, .50), (.92, .84, .70)); M['foxdark'] = flat('FoxDark', (.035, .018, .014), .6)
    m = Mat('MagnetRed'); M['magnet_red'] = m.done(m.ramp(m.noise(22, 6, .7), [(.30, (.30, .10, .06)), (.40, (.66, .018, .014)), (.75, (.82, .035, .022))]), .38, .1, m.noise(50, 3), .15, .002, .4)
    m = Mat('ForkSteel'); M['fork_steel'] = m.done(m.ramp(m.noise(8, 3), [(.3, (.36, .48, .72)), (.6, (.62, .72, .90)), (.8, (.78, .84, .95))]), .20, .5, None, coat=.6)
    m = Mat('Forged'); M['forged'] = m.done(m.ramp(m.noise(16, 6, .7), [(.32, (.10, .055, .035)), (.46, (.17, .175, .20)), (.74, (.34, .35, .40))]), .46, .5, m.node('ShaderNodeTexVoronoi', Vector=m.at(), Scale=34.).outputs['Distance'], .55, .006)
    m = Mat('Flint'); M['flint'] = m.done(m.ramp(m.noise(9, 7, .65), [(.30, (.030, .034, .045)), (.52, (.085, .095, .125)), (.70, (.20, .20, .22))]), .16, .05, m.noise(26, 3), .3, .004, .8); M['rind'] = wood_('Rind', (.42, .36, .27), (.60, .54, .43), (.74, .69, .58))
    m = Mat('Icy'); m.done(m.ramp(m.noise(11, 5), [(.30, (.18, .46, .78)), (.55, (.42, .74, .95)), (.78, (.82, .95, 1.))]), .10, .05, m.noise(24, 3), .25, .004, 1.); M['icy'] = m.glow((.20, .52, .92), .28); M['snowy'] = flat('Snowy', (.86, .91, .97), .8)
    m = Mat('MouseTail'); M['mouse_tail'] = m.done(m.ramp(m.noise(30, 5), [(.28, (.36, .27, .27)), (.52, (.50, .37, .36)), (.76, (.62, .47, .45))]), .62)
    M['ribbon'] = flat('Ribbon', (.62, .016, .030), .55); M['paper_red'] = wood_('PaperRed', (.46, .012, .012), (.66, .028, .022), (.78, .07, .045)); M['paper_gold'] = Mat('PaperGold').done((1., .66, .20), .34, .5); M['twine'] = flat('Twine', (.50, .38, .22), .9)
    M['leather'] = flat('Leather', (.10, .042, .018), .85); M['cord'] = flat('Cord', (.060, .030, .034), .9); M['heartwood'] = wood_('HeartWood', (.040, .018, .013), (.100, .042, .028), (.180, .080, .050)); M['black_iron'] = iron('BlackIron', (.105, .102, .112), (.22, .075, .035), .05)
    M['ember'] = light('Ember', (1., .22, .07), 2.6); M['ember_deep'] = light('EmberDeep', (.95, .13, .03), 1.0); M['flame_glass'] = light('FlameGlass', (1., .72, .34), 1.2); M['mirror'] = Mat('Mirror').done((.92, .90, .84), .14, .6)
    M['canary'] = wood_('CanaryYellow', (.86, .52, .02), (.98, .74, .06), (1., .88, .30)); M['canary_wing'] = flat('CanaryWing', (.62, .42, .05), .8); M['beak'] = flat('Beak', (.95, .34, .07), .5); M['wire'] = Mat('Wire').done((.72, .52, .20), .35, .5)


# ---- the charms
def magnet():
    """A horseshoe magnet, red and worn, its two ends bright steel, seven nail holes as a real shoe has them."""
    way = [(-.060, -.132), (-.066, -.098)] + [(-.069, -.090), (-.078, -.030)] + arc(0, .012, .080, 178, 2, 13) + [(.078, -.030), (.069, -.090), (.066, -.098), (.060, -.132)]
    bar('Shoe', way, .0245, .0215, ['bright_steel'] * 2 + ['magnet_red'] * 16 + ['bright_steel'] * 2)
    for s in (-1, 1):
        for x, y in ((.0775, -.052), (.0790, -.012), (.0690, .044)): rod('Nail hole', (s * x, y, -.0205), (s * x, y, -.0222), .0068, 'ink', 8)
    rod('Nail hole', (0, .092, -.0205), (0, .092, -.0222), .0068, 'ink', 8); ring('Loop', (0, .122, 0), .013, .0042, 'old_steel', (0, 0, 1), 16)
def fox():
    """A sitting fox somebody has carved out of a piece of firewood, all nose."""
    egg((0, -.078, .014), (.055, .066, .050), 1, 30); egg((0, -.062, -.026), (.030, .048, .027), 2, 18, 'foxcream')
    for s in (-1, 1): egg((s * .041, -.108, -.002), (.025, .032, .042), 3 + s, 18); egg((s * .019, -.129, -.046), (.0135, .012, .022), 7 + s, 14, 'foxdark')
    egg((0, .030, -.012), (.060, .046, .046), 11, 30)
    for s in (-1, 1): egg((s * .032, .013, -.036), (.026, .021, .020), 13 + s, 16, 'foxcream')
    hull('Snout', [(s * x, y, z) for s in (-1, 1) for x, y, z in ((.026, .040, -.040), (.029, .012, -.040), (.0095, .024, -.112), (.0110, .010, -.110))], 'foxwood', None, 0., True)
    hull('Chin', [(s * x, y, z) for s in (-1, 1) for x, y, z in ((.024, .012, -.040), (.018, -.004, -.044), (.0085, .010, -.104), (.0060, .002, -.096))], 'foxcream', None, 0., True); bead((0, .021, -.115), .0125, 'ink', .85, 1)
    for s in (-1, 1):
        bead((s * .027, .043, -.052), .0080, 'ink', 1, 1); bead((s * .0295, .0455, -.0585), .0022, 'icing')
        hull('Ear', [(s * x, y, z) for x, y, z in ((.014, .062, -.004), (.060, .050, -.004), (.036, .060, .020), (.050, .112, .006), (.040, .106, .002))], 'foxwood', None, 0., True); hull('Ear tip', [(s * x, y, z) for x, y, z in ((.041, .101, -.0015), (.0530, .097, -.0005), (.046, .100, .012), (.0515, .128, .006))], 'foxdark', None, 0., True)
        hull('Ear in', [(s * x, y, z) for x, y, z in ((.024, .064, -.0065), (.050, .057, -.0065), (.044, .092, -.0025), (.038, .066, .004))], 'foxcream', None, 0., True)
    horn('Tail', [(.030, -.112, .050), (.062, -.118, .046), (.088, -.112, .018), (.090, -.106, -.020), (.070, -.104, -.050), (.044, -.106, -.066)], [.012, .021, .027, .027, .019, .003], ['foxwood'] * 3 + ['foxcream'] * 2, 7).data.shade_flat(); eye_screw(.094)
def fork():
    """A tuning fork of blued steel, prongs down, a brass ball at the top."""
    way = [(-.036, -.140), (-.036, -.090), (-.036, -.030)] + arc(0, -.020, .036, 180, 0, 11) + [(.036, -.030), (.036, -.090), (.036, -.140)]; bar('Fork', way, .0125, .0140, 'fork_steel')
    rod('Stem', (0, .012, 0), (0, .100, 0), .0105, 'fork_steel', 12, .0085); ring('Collar', (0, .022, 0), .0125, .0050, 'bright_brass', (0, 1, 0), 18); bead((0, .112, 0), .0185, 'bright_brass', 1, 1)
    for x in (-1, 1): rod('Mark', (x * .036, -.112, -.0138), (x * .036, -.112, -.0150), .0050, 'bright_brass', 8)
def spark():
    """A flint with its chalky rind and a curled fire steel, on one leather strap."""
    q = random.Random(21); hull('Flint', [(x - .034, y - .030, z + .014) for x, y, z in ball(q, 17, .080, .55)], 'flint', None, 0., True); hull('Rind', [(x - .066, y - .058, z + .020) for x, y, z in ball(random.Random(22), 12, .042, .6)], 'rind', None, 0., True)
    way = arc(.030, .052, .015, 350, 120, 7) + [(.012, .034), (.030, .002)] + [(.052, -.040), (.052, -.078)] + [(.030, -.118), (.010, -.132)] + arc(.004, -.112, .018, 268, 80, 7)
    steel = bar('Fire steel', way, .0115, .0100, 'old_steel'); steel.location = P((.034, 0, -.038)); plate('Struck', [(.082, -.092), (.0985, -.088), (.0985, -.028), (.084, -.024)], -.0492, -.0470, 'bright_steel')
    for x0, x1, y1 in ((-.020, 0, .020), (.050, 0, .058)): horn('Strap', [(x0, y1, -.030 if x0 > 0 else .004), (x0 * .5, .092, -.012), (0, .122, 0)], [.0075, .0070, .0070], 'leather', 6)
    ring('Strap', (0, .124, 0), .011, .0050, 'leather', (0, 0, 1), 14)
def iron_ring():
    """Heavy: a forged ring as thick as a thumb, a strap round it where it hangs."""
    ring('Ring', (0, -.030, 0), .078, .0300, 'forged', (0, 0, 1), 40)
    for j in range(4): ring('Strap', (-.0165 + j * .011, .048, 0), .0325, .0062, 'leather', (1, 0, 0), 20)
    ring('Loop', (0, .096, 0), .0135, .0060, 'leather', (0, 0, 1), 16)
def icicle():
    """Three icicles grown together under a cap of snow."""
    q = random.Random(31)
    for x, z, l, r in ((0, -.004, .235, .034), (-.036, .010, .150, .023), (.034, .012, .118, .021)):
        n = 9; pts = [(x + .004 * math.sin(j * 1.7 + x * 90), .090 - l * j / (n - 1), z) for j in range(n)]; horn('Icicle', pts, [r * (1 - j / (n - 1)) ** .82 * (1 + (.10 if j % 2 else -.05)) + .0006 for j in range(n)], 'icy', 9)
    hull('Snow', [(x, y * .42 + .094, z * .8) for x, y, z in ball(q, 24, .062)], 'snowy', None, 0., True); ring('Loop', (0, .128, 0), .0115, .0040, 'old_steel', (0, 0, 1), 16)
def tail_line(n=46):
    """One loose S hanging down, thinner all the way to a point; the last bit turns up a little."""
    for j in range(n):
        t = j / (n - 1); yield (.034 * math.sin(math.tau * .92 * t) * (.35 + .75 * t), .118 - .262 * t + .030 * max(0, t - .86) ** 1.2, .012 * math.sin(math.tau * .7 * t)), .0086 * (1 - t) ** .80 + .0009
def tail():
    """The end of a mouse's tail on its ribbon: long, thin, grey-pink. (Whose? One does not ask.)"""
    line = list(tail_line()); horn('Tail', [p for p, _ in line], [r for _, r in line], 'mouse_tail', 10); (x, y, z), r = line[5]
    rod('Knot', (x, y - .006, z), (x, y + .006, z), r + .0035, 'ribbon', 12)
    for s in (-1, 1): plate('Bow', [(x, y + .002), (x + s * .026, y + .017), (x + s * .030, y - .009)], z - .0165, z - .0115, 'ribbon'); plate('Bow', [(x + s * .001, y), (x + s * .008, y - .002), (x + s * .019, y - .030), (x + s * .010, y - .033)], z - .0160, z - .0125, 'ribbon')
    bead((x, y + .003, z - .0155), .0058, 'ribbon'); ring('Loop', (line[0][0][0], line[0][0][1] + .010, line[0][0][2]), .0100, .0034, 'old_steel', (0, 0, 1), 16)


# ---- the pick of the mountain's heart
def pick_heart():
    """Dark wood and black iron, and in the middle a small heart that beats behind a grate; fire in the seams of the iron."""
    handle('heartwood', 'cord', 'black_iron', 'black_iron'); high = .054
    for s in (-1, 1):
        # Each side is a window: a frame, three thin bars, and the heart right behind them.
        for lo, hi in (((.366, -.050), (.382, .050)), ((.458, -.050), (.474, .050)), ((.380, -.050), (.460, -.036)), ((.380, .036), (.460, .050))): block('Cheek', (s * .038 - .006, lo[0], lo[1]), (s * .038 + .006, hi[0], hi[1]), 'black_iron', .003)
        block('End', (-.040, .420 + s * high - .008, -.054), (.040, .420 + s * high + .008, .054), 'black_iron', .004)
        for z in (-.019, 0, .019): rod('Grate', (s * .041, .378, z), (s * .041, .462, z), .0026, 'old_brass', 8)
        horn_of('Head', s, [(.048, .038, .031), (.100, .040, .031), (.150, .031, .026), (.200, .030, .023), (.250, .020, .016), (.295, .011, .009), (.335, .0015, .0015)], 'black_iron', 6).data.shade_flat()
        horn_of('Seam', s, [(.052, .0055, .0322), (.110, .0048, .0312), (.165, .0040, .0258), (.225, .0030, .0205), (.285, .0018, .0112)], 'ember_deep', 4)
    heart = [(0, .024 * math.sin(t) ** 3, .0016 * (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))) for t in [math.tau * j / 20 for j in range(20)]]
    skin('Heart', [[(x, .420 + y * k, z * k) for _, z, y in heart] for x, k in ((-.0335, .35), (-.0300, .85), (-.0200, 1.12), (.0200, 1.12), (.0300, .85), (.0335, .35))], 'ember', True, True)
    q = random.Random(9)
    for a in range(3): t = math.tau * a / 3 + .3; crystal(q, (math.cos(t) * .012, .474, math.sin(t) * .012), (math.cos(t) * .4, 1., math.sin(t) * .4), .046 if a else .066, .0105, 'ember_deep')


# ---- lamp, firecracker, canary, what the cart grows
def lamp_():
    """A miner's lamp for the cap: brass pot, water screw on top, a bright dish round the flame. Looks along +z, the back at z 0."""
    rod('Pot', (0, -.052, .034), (0, .020, .034), .0310, 'old_brass', 18, .0290); rod('Lid', (0, .020, .034), (0, .034, .034), .0290, 'bright_brass', 18, .0160); rod('Screw', (0, .034, .034), (0, .050, .034), .0070, 'bright_brass', 10); rod('Grip', (-.013, .050, .034), (.013, .050, .034), .0042, 'bright_brass', 8)
    for y in (-.040, .008): ring('Band', (0, y, .034), .0300, .0030, 'copper', (0, 1, 0), 24)
    rod('Neck', (0, -.010, .060), (0, -.010, .078), .0110, 'old_brass', 12); disc = lambda r, z: [(r * math.sin(math.tau * i / 26), -.010 + r * math.cos(math.tau * i / 26), z) for i in range(26)]
    skin('Dish', [disc(.004, .0760), disc(.026, .0780), disc(.046, .0860), disc(.058, .0980)], 'mirror', face=(0, 0, 1)); skin('Dish', [disc(.004, .0735), disc(.027, .0752), disc(.048, .0835), disc(.061, .0968)], 'old_brass', face=(0, 0, -1)); ring('Rim', (0, -.010, .0976), .0598, .0034, 'bright_brass', (0, 0, 1), 30)
    bead((0, -.010, .0860), .0090, 'flame_glass', 1, 1); block('Plate', (-.024, -.046, -.002), (.024, .014, .006), 'copper', .003); rod('Hook', (0, -.040, .004), (0, -.062, .012), .0040, 'old_steel', 8)
def cracker():
    """Red paper, two gold bands, a twisted fuse: as thick as two fingers. Pivot its middle."""
    rod('Paper', (0, -.060, 0), (0, .060, 0), .0215, 'paper_red', 18); [ring('Fold', (0, y, 0), .0190, .0042, 'paper_red', (0, 1, 0), 20) for y in (-.0585, .0585)]
    for y in (-.036, .036): rod('Band', (0, y - .0085, 0), (0, y + .0085, 0), .0224, 'paper_gold', 18)
    plate('Star', [(.0125 * (1 if i % 2 == 0 else .45) * math.sin(math.tau * i / 10), .0125 * (1 if i % 2 == 0 else .45) * math.cos(math.tau * i / 10)) for i in range(10)], -.0238, -.0205, 'paper_gold')
    horn('Fuse', [(.0022 * math.sin(j * 1.9), .058 + j * .0072, .0022 * math.cos(j * 1.9) - .0011 * j) for j in range(8)], [.0040] * 7 + [.0028], ['twine'] * 6 + ['foxdark'], 7)
def cage():
    """A brass cage with a dome, a ring to hang it by, a perch and a small seed box. Pivot as in the mod: the bird's perch is at y -.09."""
    rod('Floor', (0, -.172, 0), (0, -.150, 0), .130, 'timber', 24); ring('Rim', (0, -.150, 0), .1290, .0055, 'wire', (0, 1, 0), 36); ring('Hoop', (0, .040, 0), .1270, .0038, 'wire', (0, 1, 0), 36)
    for i in range(14):
        a = math.tau * i / 14; up = [(.127, -.150), (.127, .040), (.112, .105), (.076, .152), (.030, .176), (.004, .180)]; tube('Wire', [(r_ * math.sin(a), y, r_ * math.cos(a)) for r_, y in up], .0029, 'wire', 5)
    bead((0, .182, 0), .0120, 'bright_brass', 1, 1); ring('Ring', (0, .210, 0), .0200, .0036, 'bright_brass', (0, 0, 1), 18); rod('Perch', (-.110, -.092, 0), (.110, -.092, 0), .0058, 'pale', 8); block('Seeds', (-.118, -.150, -.030), (-.076, -.118, .030), 'pale', .003)
def bird():
    """Round as an egg, looking along +z: body, wings, tail; the head is a node of its own."""
    horn('Body', [(0, .010, -.052), (0, .004, -.034), (0, -.002, -.010), (0, .004, .016), (0, .020, .034), (0, .034, .040)], [.008, .028, .040, .039, .028, .016], 'canary', 12)
    for s in (-1, 1): hull('Wing', [(s * x, y, z) for x, y, z in ((.030, .020, .022), (.038, .000, .010), (.041, .008, -.020), (.030, -.012, -.030), (.022, .010, -.078), (.030, .024, -.020))], 'canary_wing', None, 0., True); rod('Leg', (s * .012, -.036, .006), (s * .013, -.070, .008), .0030, 'beak', 6)
    hull('Tail', [(-.012, .012, -.050), (.012, .012, -.050), (-.018, .010, -.110), (.018, .010, -.110), (-.010, .004, -.052), (.010, .004, -.052), (0, .016, -.108)], 'canary_wing', None, 0., True)
def bird_head():
    bead((0, 0, 0), .0290, 'canary', .96, 1); hull('Beak', [(-.0085, .001, .024), (.0085, .001, .024), (0, .007, .024), (0, -.007, .024), (0, -.002, .048)], 'beak', None, 0., True)
    for s in (-1, 1): bead((s * .0205, .0085, .0185), .0055, 'ink', 1, 1)
    for a in (-.35, 0, .35): horn('Crest', [(.010 * a, .024, -.002), (.024 * a, .040, -.010), (.040 * a, .046, -.022)], [.0050, .0036, .0008], 'canary', 6)
def cart_bell():
    rows = [(.052, -.092), (.047, -.084), (.036, -.060), (.031, -.034), (.022, -.014), (.004, -.008)]; skin('Bell', [round_(r, y, 24) for r, y in rows], 'bright_brass', face=(0, 0, 1)); skin('Bell', [round_(r - .0035, y, 24) for r, y in rows[:-1]], 'old_brass', face=(0, -1, 0))
    ring('Lip', (0, -.091, 0), .0505, .0038, 'bright_brass', (0, 1, 0), 28); rod('Pin', (0, -.010, 0), (0, .006, 0), .0065, 'old_steel', 8); rod('Clapper', (0, -.030, 0), (0, -.092, 0), .0035, 'old_steel', 6); bead((0, -.096, 0), .0105, 'old_steel', 1, 1)
def bell_arm(): rod('Arm', (.52, .712, .24), (.625, .712, .24), .0095, 'forged', 8); block('Foot', (.505, .672, .210), (.522, .752, .270), 'forged', .003); rod('Bolt', (.522, .735, .24), (.530, .735, .24), .008, 'old_steel', 6)
def can():
    rod('Can', (-.60, .395, .20), (-.60, .480, .20), .0430, 'old_steel', 18, .0400); rod('Shoulder', (-.60, .480, .20), (-.60, .512, .20), .0400, 'old_steel', 18, .0120); horn('Spout', [(-.60, .505, .20), (-.606, .540, .190), (-.622, .566, .160), (-.640, .572, .120)], [.0110, .0090, .0060, .0035], 'old_steel', 8)
    tube('Handle', [(-.600, .490, .240), (-.602, .478, .272), (-.602, .430, .276), (-.600, .408, .243)], .0055, 'old_steel', 7); ring('Label', (-.60, .436, .20), .0415, .0042, 'candy_red', (0, 1, 0), 20); rod('Hook', (-.552, .540, .20), (-.598, .520, .20), .0050, 'forged', 6)
def rim():
    """One board higher all round, held by iron straps that go down over the old ones. Straight up from the cart's edge."""
    q = random.Random(5)
    for s in (-1, 1): block('Board', (-.575, .802, s * .362 - .016), (.560, .930, s * .362 + .016), 'pale', .004, rough=.0022)
    block('Board', (-.581, .802, -.345), (-.549, .926, .345), 'pale', .004, rough=.0022)                      # the front stays open: one looks out there
    for x in (-.36, .36):
        for s in (-1, 1): block('Strap', (x - .020, .700, s * .384 - .005), (x + .020, .922, s * .384 + .005), 'forged', .002); [rod('Bolt', (x, y, s * .388), (x, y, s * .397), .0090, 'old_steel', 6) for y in (.735, .840, .895)]
    for sx in (-1, 1):
        for s in (-1, 1): block('Corner', (sx * .566 - .013, .797, s * .366 - .016), (sx * .566 + .013, .936, s * .366 + .016), 'forged', .003)
def cart_lantern():
    x, z = .625, -.22; block('Foot', (x - .046, .548, z - .046), (x + .046, .562, z + .046), 'forged', .003); block('Glass', (x - .034, .562, z - .034), (x + .034, .676, z + .034), 'flame_glass', .004)
    for a in (-1, 1):
        for b in (-1, 1): block('Post', (x + a * .040 - .005, .558, z + b * .040 - .005), (x + a * .040 + .005, .682, z + b * .040 + .005), 'forged', .001)
    rod('Roof', (x, .680, z), (x, .716, z), .064, 'forged', 4, .018); rod('Chimney', (x, .714, z), (x, .732, z), .013, 'forged', 8); ring('Handle', (x, .744, z), .020, .0040, 'forged', (0, 0, 1), 18); rod('Arm', (.52, .700, z), (.580, .700, z), .0090, 'forged', 8)


# ---- the bench
def bench():
    """A joiner's bench as it stands in every shed: thick top, cut and stained, a vice, a hammer, a coil of cord, shavings; behind it boards with three hooks
    (the hooks are the mod's, they stand where the charms hang)."""
    old = set(bpy.data.objects); q = random.Random(12)
    for i, z in enumerate((-.140, 0, .140)): block('Top', (-.505, .735, z - .0685), (.505 - q.uniform(0, .008), .800 - q.uniform(0, .002), z + .0685), 'pale', .006, rough=.0024)
    block('Apron', (-.47, .650, .168), (.47, .738, .194), 'timber', .004, rough=.002); block('Apron', (-.47, .650, -.194), (.47, .738, -.168), 'timber', .004, rough=.002)
    for x in (-.43, .43):
        for z in (-.150, .150): block('Leg', (x - .036, 0, z - .036), (x + .036, .737, z + .036), 'timber', .006, rough=.0024)
        block('Rail', (x - .020, .170, -.120), (x + .020, .230, .120), 'timber', .004)
    for z in (-.105, 0, .105): block('Shelf', (-.41, .230, z - .048), (.41, .252, z + .048), 'pale', .003, rough=.002)
    block('Box', (-.33, .252, -.10), (-.03, .400, .10), 'timber', .004, rough=.002); [rod('Stick', (-.30 + .055 * i, .33, q.uniform(-.06, .06)), (-.27 + .055 * i + q.uniform(-.03, .03), .50 + q.uniform(-.05, .05), q.uniform(-.07, .07)), .011, 'pale', 8) for i in range(4)]
    chunk('Lump', (.17, .292, .01), .055, 'lump', 4, .8); chunk('Lump', (.27, .284, -.03), .042, 'lump', 5, .8)
    # The back: posts, a beam, four boards that are not quite the same.
    for x in (-.462, .462): block('Post', (x - .034, .735, -.150), (x + .034, 1.735, -.084), 'timber', .006, rough=.0024)
    block('Beam', (-.545, 1.722, -.160), (.545, 1.806, -.070), 'timber', .008, rough=.003)
    for i in range(4): y = 1.112 + .1490 * i; block('Board', (-.432, y, -.149 + .002 * (i % 2)), (.432, y + .143, -.123 + .002 * (i % 2)), 'pale' if i % 2 else 'timber', .004, rough=.0018)
    for x in (-.462, .462):
        for y in (1.18, 1.62): rod('Peg', (x, y, -.086), (x, y, -.076), .011, 'pale', 8)
    # Vice, hammer, cord, an awl, what fell off.
    block('Vice', (-.44, .80, .02), (-.28, .872, .075), 'black_iron', .006); block('Vice', (-.44, .80, .105), (-.28, .880, .150), 'black_iron', .006); rod('Screw', (-.36, .835, .070), (-.36, .835, .235), .0125, 'old_steel', 12); rod('Bar', (-.425, .835, .222), (-.295, .835, .222), .0065, 'old_steel', 8); [bead((x, .835, .222), .0105, 'old_steel') for x in (-.425, -.295)]
    rod('Hammer', (.10, .817, .090), (.345, .817, .020), .0125, 'pale', 10, .0150); u = Vector((.245, 0, -.070)).normalized(); w = Vector((u.z, 0, -u.x)); c = Vector((.108, .822, .088)); rod('Hammer', tuple(c - w * .052), tuple(c + w * .040), .0190, 'forged', 10); rod('Hammer', tuple(c + w * .040), tuple(c + w * .078), .0170, 'forged', 6, .0040)
    for j in range(5): ring('Cord', (.385 + .002 * (j % 2), .806 + .0085 * j, -.030), .042 - .002 * (j % 2), .0052, 'twine', (.05 * (j % 3 - 1), 1, 0), 26)
    rod('Awl', (-.13, .808, -.010), (-.075, .808, .020), .0115, 'candy_red', 10, .0080); rod('Awl', (-.075, .808, .020), (-.020, .806, .050), .0030, 'bright_steel', 6, .0008)
    for i in range(12): a, r_ = q.uniform(0, 6.3), q.uniform(.008, .015); x, z = q.uniform(-.20, .30), q.uniform(-.10, .165); skin('Shaving', [[(x + (r_ + k * .0006) * math.cos(a + t * .8) + .0, .8015 + (r_ + k * .0006) * (1 + math.sin(a + t * .8)), z + s * .007) for k, t in enumerate(range(7))] for s in (-1, 1)], 'pale', False)
    for o in [o for o in bpy.data.objects if o not in old and o.type == 'MESH']: o.matrix_world = Matrix.Translation(P(BENCH_AT)) @ o.matrix_world


paints()
def since(make): old_ = set(bpy.data.objects); make(); return [o for o in bpy.data.objects if o not in old_ and o.type == 'MESH']
def hung(make, way=None):
    """Into the ball of radius REAL, its top where the cord ends (y = REAL), its weight below it."""
    obs = since(make); [stood(obs, **way) if way else None]; fitted(obs, REAL); bpy.context.view_layer.update(); top = max((o.matrix_world @ v.co).z for o in obs for v in o.data.vertices)
    for o in obs: o.data.transform(Matrix.Translation((0, 0, REAL - top)))
for k_, (n_, mk_, way_) in enumerate((('magnet', magnet, dict(y=14)), ('fox', fox, dict(y=-28)), ('fork', fork, dict(y=20)), ('spark', spark, None), ('ring', iron_ring, dict(y=24)), ('icicle', icicle, None), ('tail', tail, None))): part('Prop.Charm.' + n_, 'GrowthCharms', lambda: hung(mk_, way_), away=(k_ * .8 - 2.4, 0, 0)); PARTS['Prop.Charm.' + n_]['grow'] = 1 / REAL
for k_, (n_, mk_, f_) in enumerate((('Prop.Pick4', pick_heart, 1.3), ('Prop.Lamp', lamp_, 1.6), ('Prop.Cracker', cracker, 1.6), ('Canary.cage', cage, .9), ('Canary.bird', bird, 1.5), ('Canary.head', bird_head, 1.8), ('Grown.bell', cart_bell, 1.3), ('Grown.bell.arm', bell_arm, .9), ('Grown.can', can, 1.1), ('Grown.rim', rim, .8), ('Grown.lantern', cart_lantern, 1.2))): part(n_, 'GrowthThings', mk_, away=((k_ % 6) * 1.8 - 4.5, 0, 6 + (k_ // 6) * 2.4), fine=f_)
part('Bench', 'GrowthBench', bench, BENCH_AT)
SIZES = dict(GrowthCharms=1024, GrowthThings=1024, GrowthBench=1024)
FILL = lamp('POINT', (-5.05, 2.05, 4.35), (1., .74, .46), 60, .35)                                    # the side with the hooks looks away from every lamp of the mine: a little light of its own
def BEFORE(sheet_, final):
    """The bench in the light of the mine where it stands, all else in a light of its own."""
    for p in PARTS.values():
        for o in p['obs']: o.hide_render = p['sheet'] != sheet_
    for o in final: o.hide_render = True
    if sheet_ != 'GrowthBench': alone([n for n, p in PARTS.items() if p['sheet'] == sheet_])


# ---- pictures: --show charms | things | benchfront | benchback
C_ = AWAY + P((0, 0, 40))
if '--show' in argv:
    names_ = arg('--show').split(',')
    def shown(n, at, size=1., yaw=0.):
        for o in PARTS[n]['obs']: c = o.copy(); scene.collection.objects.link(c); c.hide_render = False; c.matrix_world = Matrix.Translation(C_ + P(at)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Scale(size, 4) @ Matrix.Translation(-PARTS[n]['pivot']) @ o.matrix_world
    for k, n in enumerate(('magnet', 'fox', 'fork', 'spark', 'ring', 'icicle', 'tail')): shown('Prop.Charm.' + n, ((k - 3) * .30, .0, 0))
    for n, at_, s_, y_ in (('Prop.Pick4', (-1.05, 4.0, 0), 1., 78), ('Prop.Lamp', (-.45, 4.05, 0), 1.5, 205), ('Prop.Cracker', (-.12, 4.05, 0), 1.8, 0), ('Canary.cage', (.35, 4.05, 0), 1., 0), ('Canary.bird', (.80, 4.08, 0), 1.5, 215), ('Canary.head', (.83, 4.17, -.06), 1.5, 215), ('Grown.bell', (1.15, 4.20, 0), 1.5, 0)): shown(n, at_, s_, y_)
    for n in ('Grown.bell.arm', 'Grown.can', 'Grown.rim', 'Grown.lantern'): shown(n, (0, 2.0, .6), 1., 200)
    if any(n in names_ for n in ('charms', 'things', 'cartgrown', 'tail', 'heartpick')):
        for o in bpy.data.objects: o.hide_render = o.hide_render or o.type == 'LIGHT'
        world((.55, .47, .39), .52); own_light(); scene.view_settings.exposure = .3
c_ = C_; VIEWS = dict(heartpick=((c_.x - 1.05, 4.47, c_.y - .62), (c_.x - 1.05, 4.41, c_.y), 46), tail=((c_.x + .90, .02, c_.y - 1.0), (c_.x + .90, 0, c_.y), 50), charms=((c_.x, .02, c_.y - 2.3), (c_.x, 0, c_.y), 38), things=((c_.x, 4.05, c_.y - 2.6), (c_.x, 4.0, c_.y), 36), cartgrown=((c_.x - .5, 3.2, c_.y - 1.6), (c_.x, 2.75, c_.y + .6), 30), benchfront=((-5.15, 1.60, 4.45), (-5.6, 1.18, 2.6), 27), benchback=((-5.1, 1.55, .35), (-5.6, 1.15, 2.6), 27))
