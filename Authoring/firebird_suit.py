"""Build the Firebird mantle and its fitting-room portrait with Python 3 + numpy.

Positions in metres in the upright guest's frame (forward +Z). The six real
sockets and two wing hinges are packed in the same SUIT v2 stream read by
FineryModel. The tail uses the normal Kin cloth solver, including floor and seat.
"""
import json
from math import cos, sin, pi, tau
from pathlib import Path
import struct
import zlib

import numpy as np

OUT = Path(__file__).resolve().parents[1] / 'Mod' / 'Finery'
WORDS = {
    'name': ('Жар-птица', 'Firebird'),
    'role': ('Хранительница рассвета', 'Keeper of the dawn'),
    'card': ('Жар-птица', 'Firebird'),
    'take': ('Надеть перья Жар-птицы', 'Wear the Firebird’s feathers'),
    'plate': ('На рассвете Жар-птица оставила здесь свои перья. Теперь они согревают того, кто её разбудил.',
              'The Firebird left her feathers here at dawn. Now they warm the guest who woke her.'),
    'other': ('У вас уже есть своё чудо. Эти перья ждут другого.',
              'You already have a wonder of your own. These feathers await another guest.'),
}
CHEST, HEAD = 'Body Top', 'Head Top'
REST = {CHEST: ((0, .876, 0), 0), HEAD: ((0, 1.35408, -.25404), 0)}
SIDES = [(-1, 'Left'), (1, 'Right')]
for side, name in SIDES:
    REST['Arm ' + name] = ((side * .26264, 1.13077, 0), -side * 75)
    REST['Leg ' + name] = ((side * .12924, .54826, 0), 0)
    REST['Wing ' + name] = ((side * .205, 1.108, -.238), 0)

# FineryKin shader parameters. Vertex colour is sRGB, the fourth channel shades
# seams and the roots of the vanes below the next layer of plumage.
SURF = dict(velvet=(0, .26, 2, 1), petal=(0, .36, 7, 1), gold=(1, .73, 0, 0),
            scroll=(1, .66, 1, 0), gem=(0, .88, 8, 1), flame=(0, .36, 9, 1), silk=(0, .48, 0, 1))
GOLD, LIGHT, FIRE = 'ffbf4a', 'fff1a3', 'ff7b23'
WINE, TEAL, DARK, RED = '761539', '09909d', '1b143a', 'db202e'
RUBY = ['520d33', 'ac1431', 'ec2821', 'ff6321', 'ffc347']
HONEY = ['a32133', 'ea4a18', 'ff9327', 'ffbf47', 'fff3af']
EMBER = ['651334', 'b11c36', 'f64423', 'ffa12a', 'ffe291']
BLUE = ['221334', '283363', '047895', '28c6c3', 'e1ffb6']
UP, FRONT = np.array((0, 1., 0)), np.array((0, 0, 1.))


def rgb(code):
    return np.frombuffer(bytes.fromhex(code), np.uint8).astype(float)


def unit(v):
    return np.asarray(v) / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-10)


def rot(angle):
    q = angle * pi / 180
    return np.array([[cos(q), -sin(q), 0], [sin(q), cos(q), 0], [0, 0, 1.]])


def emit(points, material, colour, facing=None, uv=None, ao=1., drape=False, extra=1.):
    """A smooth grid, with UVs so the shader can engrave, weave and light the surface."""
    p = np.array(points, dtype=float)
    rows, cols, _ = p.shape
    i = np.arange(rows * cols).reshape(rows, cols)[:-1, :-1].reshape(-1, 1)
    tri = (i + [0, 1, cols+1, 0, cols+1, cols]).reshape(-1, 3)
    p = p.reshape(-1, 3)
    a, b, c = p[tri].transpose(1, 0, 2)
    n = np.cross(b - a, c - a)
    assert np.all(np.linalg.norm(n, axis=1) > 1e-12), (socket, material)
    if facing is not None and n.sum(axis=0) @ facing < 0:
        tri, n = tri[:, ::-1], -n
    normals = np.zeros_like(p)
    for v in tri.T:
        np.add.at(normals, v, n)
    if np.allclose(p[0], p[cols-1]):
        normals[::cols] += normals[cols-1::cols]
        normals[cols-1::cols] = normals[::cols]
    normals = unit(normals)
    assert np.all(np.linalg.norm(normals, axis=1) > .9)
    color = rgb(colour) if isinstance(colour, str) else colour
    colors = np.broadcast_to(color, (rows, cols, 3)).reshape(-1, 3)
    shade = np.broadcast_to(ao, (rows, cols)).reshape(-1)
    xy = p[:, :2] if uv is None else np.array(uv).reshape(-1, 2)
    # A metre of free plumage hangs from the collar. Its ribs and inlays have
    # exactly the same weights as the surfaces beneath.
    w = np.clip((1.225 - p[:, 1]) / 1.12, 0, 1) if drape else np.zeros(len(p))
    chunks.append((socket, lod, p, normals, np.c_[colors, shade * 255], material,
                   drape, w, np.c_[xy, np.full(len(p), extra), np.zeros(len(p))], tri))


def lathe(profile, colour, mat='silk', center=(0, 0, 0), segments=28, rotation=0, extra=1.):
    """A turned profile of (height, radius, [depth, forward offset])."""
    a = np.linspace(0, tau, max(9, segments // 2) + 1 if lod == 2 else segments + 1)
    p, uv = [], []
    for y, r, *rest in profile:
        d, z = rest if rest else (r, 0)
        p.append(np.array([(r*sin(t), y, d*cos(t) + z) for t in a]) @ rot(rotation).T + center)
        uv.append([(t, y) for t in a])
    emit(p, mat, colour, uv=uv, extra=extra)


def setting(center, radius, colour, mat='gold', face=FRONT, height=1, thickness=.4, segments=12):
    normal = unit(face)
    side = unit(np.cross(UP, normal))
    up = np.cross(normal, side)
    count = 7 if lod == 2 else segments
    emit([[center + normal * (radius * thickness * h) + radius * r * (side * sin(a) + height * up * cos(a))
           for a in np.linspace(0, tau, count + 1)] for r, h in [(.88, -.45), (1, .15), (.8, .66), (.02, 1)]],
         mat, colour, normal)


def chain(points, radius, colour, mat='gold', normal=FRONT):
    pts = np.array(points)
    direction = unit(np.gradient(pts, axis=0))
    cross = unit(np.cross(direction, normal))
    up = np.cross(cross, direction)
    angle = np.linspace(0, tau, 5 if lod == 2 else 7)[None, :, None]
    emit(pts[:, None] + radius * (up[:, None] * np.cos(angle) + cross[:, None] * np.sin(angle)), mat, colour)


def plume(base, tip, wide, palette=EMBER, facing=FRONT, bend=(0, 0, 0), eye=False, drape=False, fine=True, lined=False):
    """A ribbed lanceolate vane, notched edge, gold shaft, optional nested eye.
    Tilted cross sections leave air between neighbouring quills at the tips.
    """
    base, tip = np.array(base), np.array(tip)
    along = unit(tip-base)
    side = unit(np.cross(along, facing))
    n = np.cross(side, along)
    arc = np.array(bend)

    def at(t):
        return base * (1-t) + tip * t + arc * sin(pi*t)

    def point(t, v):
        taper = max(.016, sin(pi * t**1.3)**.68)
        # A slanting cut in one edge, offset by one barb on its opposite side.
        notch = int(t*rows + .02) + int(v < 0)
        tooth = .81 if notch in (5, 9, 11) and t < .87 else 1.
        return at(t) + side * (wide * taper * v * (tooth if abs(v) > .95 else 1)) + n * (wide * taper * (.24 - abs(v)*.34))

    rows = (13 if fine else 8) if lod != 2 else (7 if eye else 5)
    width = [-1, -.84, -.39, 0, .39, .84, 1] if lod != 2 and fine else [-1, 0, 1]
    ts = np.linspace(0, 1, rows + 1)
    silk = np.array([rgb(c) for c in palette])
    cols = np.array([[np.interp(t, np.linspace(0, 1, len(palette)), channel) for channel in silk.T] for t in ts])
    # Alternating shadows sweep from the shaft to each side. The quill
    # and the gilded rows below take their coordinates from the same vane.
    shade = 1 - .21 * np.abs(width)[None, :] + .082 * np.cos(33*ts[:,None] - np.abs(width)*5)
    paint = cols[:, None, :] * shade[:, :, None]
    if len(width) > 3:
        paint[:, (0, -1)] = rgb(GOLD) * (.6 + .4*ts[:, None, None])
    emit([[point(t, v) for v in width] for t in ts], 'petal', paint, n,
         [[(v, t) for v in width] for t in ts], .62 + .38 * ts[:, None], drape, 0.)
    if lod != 2 or eye:
        end = .62 if eye else .94
        emit([[point(t, v) + .0025 * n for v in (-.054, .054)] for t in np.linspace(.04, end, rows)],
             'gold', GOLD, n, drape=drape)
    if not lod and fine and wide > .072 and (eye or drape or socket.startswith('Wing')):
        # A fan of inlaid barbs below the jewel, alternating enamel and gold.
        # Taper each all the way to a point before it meets the vane edge.
        for row in range(3):
            for sign in (-1, 1):
                u = .245 + .092*row if eye else .437 + .094*row
                emit([[point(u + .16*q + dv*(1.03-q), sign*(.035 + .73*q)) + n*.0036
                       for dv in (-.016,.016)] for q in (0,.43,.94)],
                     'gold' if row != 1 else 'silk', GOLD if row != 1 else DARK, n, drape=drape)
    if not eye:
        return
    # Concentric, creased rings lie on the vane rather than floating above it.
    angles = np.linspace(0, tau, 11 if lod == 2 else 15)
    for k, (r, inner, colour, mat) in enumerate([(1, .875, GOLD, 'gold'), (.88, .75, DARK, 'silk'),
                                                   (.76, .45, '23d3c1', 'silk'), (.47, .17, '0e345a', 'silk'), (.18, .005, LIGHT, 'flame')]):
        if lod == 2 and k == 4:
            continue
        # An enamel drop with a gilded crest. Narrow it toward the tip; set
        # the spark off centre. A dark-to-light iris survives at long range.
        def ring(a, f, face):
            v = cos(a)
            x = .69*f*sin(a) * (1.0-.34*v)
            y = .695 + .173*f*v + .025*(1-f)
            return point(y, x) + face * (.003 + .013*(1-f)**2 + k*.0005)
        if k == 2:
            colour = np.array([[rgb('0b617e')*(1-h)+rgb('66fff0')*h
                                for h in .5+.46*np.cos(angles+.32)] for _ in range(2)])
        # Visible from the front under a raised wing. Both faces of the
        # lining follow the same curves as the tail, right down to the tips.
        for face in (n, -n) if lined and not lod else (n,):
            emit([[ring(a, f, face) for a in angles] for f in (r, inner)], mat, colour, face, drape=drape)


def head():
    # Open velvet hood. Keep the brows above the eye spheres and the hinged jaw clear.
    azimuths = np.linspace(-pi, pi, 73 if not lod else 39)
    def skull(a, t):
        a0 = np.interp(abs(a), (0, .21, .47, .77, 1., 1.22, 1.4, pi), (.31, .46, .55, .55, .45, -.18, -.44, -.44))
        g = a0 * (1-t) + t * 1.568
        r = .27 * cos(max(g, 0)) + (.013 * min(1, -g * 4) if g < 0 else 0)
        return r*sin(a), 1.475 + .27*sin(g), r*cos(a)
    emit([[skull(a, t) for a in azimuths] for t in np.linspace(0, 1, 12 if not lod else 6)], 'velvet', WINE)
    chain([skull(a, 0) for a in azimuths], .012, GOLD, normal=UP)
    # A small fan down the nape puts colour on the hood even from behind.
    for i in range(-2,3):
        x = i/2
        plume((x*.103, 1.692, -.117), (x*.238, 1.362+.109*x*x, -.304+.104*x*x),
              .079, [BLUE, EMBER, HONEY][abs(i)], (x*.67,.35,-1), (x*.052, 0, -.084), i==0, fine=False)
    for s, _ in SIDES:
        for i in range(3):
            plume((s*.12, 1.67, .13-i*.09), (s*(.41-i*.037), 1.955-i*.119, -.086-i*.065), .074,
                  [HONEY, RUBY, BLUE][i], (s*.37, 0, 1), (.015*s, -.046, .048), i == 1)
        for i in range(3):
            plume((s*.225, 1.598, .07-i*.06), (s*(.373-i*.034), 1.293+i*.035, -.128-i*.083),
                  .053, [HONEY, RUBY, EMBER][i], (s*.8, 0, .6), (s*.033, 0, .044), fine=False)
        setting((s*.249, 1.525, .103), .052, GOLD, face=(s*.82, 0, .58))
        setting((s*.267, 1.525, .119), .033, TEAL, 'gem', face=(s*.82, 0, .58))
        plume((0, 1.625, .227), (s*.28, 2.052, -.055), .088, RUBY, (s*.20, 0, 1), (s*.062, 0, .064))
    plume((0, 1.643, .221), (0, 2.193, -.053), .124, EMBER, FRONT, (0, .024, .084), True)
    if not lod:
        # The rising sun on the back of the crest. Fan the rays toward the tip.
        for k in range(-2,3):
            plume((0,1.711,.112), (k*.063,2.092-abs(k)*.094,.014+abs(k)*.005), .029,
                  BLUE if k%2 else HONEY, (0,-.19,-1), (k*.018,.012,-.009), fine=False)
    for s, _ in SIDES:
        plume((0, 1.625, .241), (s*.235, 1.78, .053), .046, HONEY, (s*.4, .2, 1), (s*.03, -.025, .03), fine=False)
    setting((0, 1.659, .234), .060, GOLD, height=1.43)
    setting((0, 1.659, .257), .042, TEAL, 'gem', height=1.4)
    setting((0, 1.674, .273), .013, LIGHT, 'flame')


def wing(s, side):
    anchor = np.array(REST['Wing ' + side][0])
    # The primary and secondary rows pivot as a single articulated wing.
    for i in range(8):
        t = i / 7
        plume(anchor + (s*.040, .012, -.016*i), (s*(.975-.45*t**1.4), 1.45-.91*t, -.31-.12*t), .112-.043*t,
              [HONEY, EMBER, RUBY, EMBER, RUBY, BLUE, EMBER, HONEY][i], FRONT, (s*.016, -.119+.045*t, -.026),
              i in (0, 3, 6))
    for i in range(5):
        t = i / 4
        plume(anchor + (0, 0, .027-i*.006), (s*(.68-.26*t**1.4), 1.30-.54*t, -.287-.1*t), .077,
              [RUBY, HONEY, EMBER, HONEY, RUBY][i], FRONT, (s*.016, -.067, .016), fine=False)
    for i in range(4):
        t = i / 3
        plume(anchor - (0, 0, .123), (s*(.737-.30*t), 1.276-.51*t, -.50-.077*t), .093,
              [RUBY, BLUE, RUBY, HONEY][i], -FRONT, (s*.025, .04, -.077), i in (0, 2))
    if not lod:
        # The studded chain ends at the foot of the peacock eye.
        chain([anchor+(s*.59*t, .235*t*t - .06*t, .055-.073*t) for t in np.linspace(0, .69, 10)], .011, GOLD)
        for i in range(4):
            t = .29+.12*i
            setting(anchor+(s*.59*t, .235*t*t-.06*t, .063-.073*t), .011, LIGHT, 'flame', segments=6)


def mantle():
    # A single luminous rosette catches the collar at the throat.
    lathe([(.52,.259),(.56,.296),(.64,.31),(.77,.30),(1.055,.306),(1.15,.305),(1.22,.277),(1.23,.185)], WINE, 'velvet', segments=42)
    lathe([(.56,.29),(.575,.323),(.705,.32),(.728,.297)], DARK, 'velvet', segments=36)
    lathe([(.597,.325),(.667,.325)], GOLD, 'scroll', segments=46, extra=.632)
    for y, r in ((.58,.323),(.685,.324),(1.212,.291)):
        lathe([(y-.011,r),(y,r+.009),(y+.012,r)], GOLD, 'gold', segments=44)
    for i in range(9):
        a = (i-4)*.371
        d = np.array([sin(a), 0, cos(a)])
        plume(UP*1.185 + d*.311, UP*(.70+.126*abs(sin(a))) + d*.353, .093, [RUBY, EMBER, BLUE][i%3],
              d, d*.024, i in (2, 6))
        plume(UP*1.206 + d*.298, UP*(.901+.111*abs(sin(a))) + d*.4, .093,
              HONEY if i%2 else RUBY, d, d*.042, fine=False)
    cog = np.array((0, 1.071, .414))
    for i in range(12):
        d = rot(i*30) @ UP
        plume(cog + d*.032, cog + d*(.143 if i%2 else .178), .019, HONEY, fine=False)
    setting(cog, .093, GOLD, segments=20)
    setting(cog + FRONT*.039, .074, DARK, thickness=.22)
    setting(cog + FRONT*.054, .063, 'ff8b20', 'flame', thickness=.55)
    if not lod:
        # A tiny compass set into the sun, with four points of turquoise.
        for i in range(4):
            d = rot(i*90) @ UP
            across = np.cross(FRONT, d)
            emit([[cog + FRONT*.091 + d*t + across*(v*w) for v in (-1,0,1)]
                  for t,w in [(0,.003),(.019,.010),(.043,.0005)]], 'gold', GOLD, FRONT)
            setting(cog + d*.075 + FRONT*.042, .009, TEAL, 'gem', segments=6)
        setting(cog+FRONT*.093, .013, TEAL, 'gem', segments=9)
    for i in range(-4, 5):
        a = i*.404
        d = np.array([sin(a), 0, cos(a)])
        setting(.325*d+UP*.633, .039, GOLD, face=d, height=1.26)
        setting(.341*d+UP*.633, .025, TEAL, 'gem', face=d, height=1.27)
    if not lod:
        # A scalloped panel under each sleeve fills the gap to the train
        # when the wearer reaches forward and raises the wings.
        for s,_ in SIDES:
            for i in range(3):
                a = 1.58 + .295*i
                d = np.array([s*sin(a), 0, cos(a)])
                plume(UP*1.177 + d*.302, UP*(.722+.049*i) + d*.327,
                      .083, [RUBY,BLUE,HONEY][i], d, d*.008, i == 1, fine=False)
    # Vary the length and curvature to make a teardrop train behind the ankles.
    for i in range(-4, 5):
        x = i/4
        d = unit([x, .12, -1])
        plume((x*.244, 1.172, -.315+.094*x*x), (x*.688, .078+.424*x*x+.048*(i%2), -.921+.546*x*x),
              .146-.047*abs(x), [EMBER, RUBY, BLUE, RUBY, HONEY][abs(i)], d,
              (.046*x, -.04, -.069), True, True, lined=abs(i) in (2,4))
        plume((x*.264, 1.204, -.345+.088*x*x), (x*.57, .546+.175*x*x, -.742+.196*x*x),
              .139-.044*abs(x), [HONEY, RUBY, EMBER][abs(i)%3], d, (.076*x, -.016, -.137), i%2 == 0, True)
    if not lod:
        for i in range(-3,4):
            x = i/3
            plume((x*.183, 1.196, -.36), (x*.386, .807, -.697+.09*x*x), .093, RUBY if i%2 else HONEY,
                  unit([x, .27, -1]), (0, .033, -.128), False, True, False)
        # The upper row is held by the setting sun seen from behind.
        for s,_ in SIDES:
            plume((0,1.18,-.407), (s*.284,1.032,-.59), .052, BLUE, (s*.13,.7,-1),
                  (s*.04,.04,-.081), False, True, False)
        plume((0,1.19,-.434), (0,.824,-.777), .086, HONEY, (0,.7,-1),
              (0,.017,-.078), True, True)


def leg(s):
    center = np.array([s*.12924, 0, 0])
    lathe([(0,.088,.14,.03),(.009,.095,.153,.038),(.031,.095,.153,.038),(.04,.088,.13,.023)],
          GOLD, 'gold', center, segments=18)
    lathe([(.026,.091,.145,.035),(.064,.094,.149,.033),(.113,.084,.117,.018),(.171,.081,.088,0),
           (.29,.094,.098,0),(.36,.104,.108,0),(.55,.123,.124,0),(.59,.12,.12,0)], DARK, 'velvet', center, 18)
    lathe([(.15,.091),(.17,.098),(.314,.112),(.34,.104)], RED, 'velvet', center, 18)
    for y,r in [(.158,.10),(.325,.111)]:
        lathe([(y-.016,r-.006),(y,r+.007),(y+.016,r-.002)], GOLD, 'gold', center, 18)
    plume(center + (0,.135,.10), center + (s*.013,.368,.126), .046, HONEY, eye=True, fine=False)


def arm(s):
    origin = np.array([s*.26264, 1.13077, 0])
    angle = s*14.5
    lathe([(-.538,.03),(-.529,.059),(-.46,.069),(-.405,.062),(-.324,.073)], DARK, 'silk', origin, 16, angle)
    lathe([(-.378,.064),(-.365,.097),(-.327,.105),(-.23,.083),(-.073,.106),
           (.001,.121),(.043,.109),(.079,.068),(.092,.014)], RED, 'velvet', origin, 18, angle)
    for y,r in [(-.433,.078), (-.355,.105),(-.312,.104),(-.131,.108)]:
        lathe([(y-.012,r-.006),(y,r+.006),(y+.012,r)], GOLD, 'gold', origin, 18, angle)
    for i in range(4):
        a=(i-1)*.68
        d=rot(angle) @ np.array([s*sin(a), 0, cos(a)])
        u=rot(angle) @ UP
        plume(origin+d*.104, origin-u*.239+d*.124, .044, [HONEY, RUBY, HONEY, RUBY][i], d, d*.026, fine=False)


def form():
    # Enamel plinth and a gilt wire plaque aligned with KinStand.Looked.
    lathe([(0,.451),(.01,.478),(.04,.472),(.088,.425),(.10,.37),(.10,.002)], DARK, 'velvet', segments=40)
    for y,r in [(.02,.477),(.081,.439)]:
        lathe([(y-.009,r),(y,r+.007),(y+.009,r-.002)], GOLD, 'gold', segments=40)
    for i in range(18):
        a = i*tau/18
        d = np.array([sin(a), 0, cos(a)])
        plume(d*.428 + UP*.075, d*.556 + UP*.144, .068, HONEY if i % 2 else EMBER,
              d*.37+UP, -UP*.012, fine=False)
    lathe([(.08,.038),(.61,.038),(.64,.157),(.721,.244),(1.278,.263),(1.342,.105),(1.395,.091),
           (1.433,.211),(1.55,.229),(1.66,.204),(1.727,.155),(1.791,.028)], GOLD, 'gold', segments=27)
    # Only the empty dress form wears this dark enamel sleeping mask.
    # Gold eyelids echo the curling feathers on the guest's own brow.
    lathe([(1.404,.181),(1.432,.221),(1.468,.235),(1.523,.238),(1.59,.23),
           (1.651,.217),(1.684,.192)], '231642', 'velvet', segments=30)
    for s, _ in SIDES:
        lathe([(.11,.053),(.52,.085),(.663,.114)], DARK, 'silk', (s*.129,0,0), 14)
        def lid(t, lift=0):
            a = .13 + .94*t
            return np.array((s*sin(a)*.243, 1.534 - .034*sin(t*pi) + .041*t*t + lift, .243*cos(a)))
        chain([lid(t) for t in np.linspace(0,1,12)], .009, GOLD)
        for k in range(3):
            t = .53+.12*k
            chain([lid(t), lid(t+.145, -.018-.007*k)], .0043, GOLD)
        for k in range(3):
            t = .14 + .14*k
            setting(lid(t,-.029), .006, LIGHT, 'flame', segments=6)
    setting((0,1.486,.239), .019, GOLD, height=1.86, thickness=.60, segments=6)
    chain([(0,.101,.23),(0,.495,.503),(0,.56,.565)], .016, GOLD)
    setting((0,.56,.565), .151, GOLD, height=.47, face=(0,.55,1), thickness=.09, segments=28)
    setting((0,.57,.579), .133, DARK, height=.40, face=(0,.55,1), thickness=.08, segments=28)
    setting((0,.58,.588), .022, 'ff9832', 'flame', face=(0,.55,1))


def generate():
    global chunks, socket, lod
    chunks = []
    for lod in (0, 2):
        socket = HEAD
        head()
        socket = CHEST
        mantle()
        for s, name in SIDES:
            socket = 'Wing ' + name
            wing(s, name)
            socket = 'Arm ' + name
            arm(s)
            socket = 'Leg ' + name
            leg(s)
    lod, socket = 0, 'Stand'
    form()


def pack():
    def sized(data):
        return struct.pack('<i', len(data)) + data
    words = {k: dict(ru=ru, en=en) for k, (ru, en) in WORDS.items()}
    out = bytearray(b'SUIT' + struct.pack('<i', 2))
    out += sized(json.dumps(words, ensure_ascii=False).encode())
    out += struct.pack('<i', len(REST))
    for name, (offset, angle) in REST.items():
        a = angle * pi / 360
        out += sized(name.encode()) + struct.pack('<7f', *offset, 0, 0, sin(a), cos(a))

    keys = sorted(set((s, detail) for s, detail, *_ in chunks))
    out += struct.pack('<i', len(keys))
    for name, detail in keys:
        offset, angle = REST.get(name, ((0,0,0),0))
        verts, tris, count = [], [], 0
        for s, level, p, normal, colour, mat, cloth, w, uv, t in chunks:
            if (s, level) != (name, detail):
                continue
            uv0 = np.tile(SURF[mat], (len(p), 1))
            uv1 = np.tile([0,0,0,int(cloth)], (len(p), 1))
            uv2 = np.column_stack((np.tile([0,0,1], (len(p), 1)), w))
            verts.append(((p-offset) @ rot(angle), normal @ rot(angle), colour, uv0, uv1, uv2, uv))
            tris.append(t + count)
            count += len(p)
        idx = np.concatenate(tris)
        assert count < 65536 and idx.max() < count and idx.min() >= 0
        print(name, 'LOD', detail, count, 'vertices', len(idx), 'triangles')
        out += sized(name.encode()) + struct.pack('<4i', detail, 0, count, idx.size)
        for k, col in enumerate(zip(*verts)):
            v = np.concatenate(col)
            assert np.isfinite(v).all()
            out += np.uint8(v.round().clip(0, 255)).tobytes() if k == 2 else v.astype('<f4').tobytes()
        out += idx.astype('<u2').tobytes()
    compressor = zlib.compressobj(9, zlib.DEFLATED, -15)
    (OUT / 'kin5.bin').write_bytes(compressor.compress(out) + compressor.flush())


if __name__ == '__main__':
    generate()
    pack()
