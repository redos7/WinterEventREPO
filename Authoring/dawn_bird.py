"""The bird of the first sunrise. Run with Python 3, numpy and Pillow.

All feather barbs, eyespots, gold leaf and the fitted panels of the egg share
one texture sheet. Positions and bone pivots are in metres from the breast,
facing -Z. The same skin is animated by Mod/DawnBird.cs in every session.
"""
import math
import struct
from pathlib import Path
from io import BytesIO
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
W, H = 256, 512
GOLD, IVORY, WINE, TURQUOISE, NAVY = 'ffc558', 'fff3bc', '6a1539', '37eddb', '181334'
EMBER, ROSE, HONEY, PEACOCK, EYE, SHELL, DOWN, PLAIN = range(8)


def rgb(code):
    return np.array(list(bytes.fromhex(code)), dtype=float)


def mix(a, b, t):
    return (1 - t) * a + t * b


def atlas():
    """u is across a feather, v follows its stem. Rings surround a teardrop pupil."""
    y, x = np.mgrid[0:H, 0:W]
    x = ((x - 6) / (W - 13) * 2 - 1).clip(-1, 1)
    y = ((y - 6) / (H - 13)).clip(0, 1)
    r = np.abs(x)
    grain = np.random.default_rng(52).normal(0, 1, x.shape)
    barb = y - .113*r + .027*r*r - .006*np.sin(7*r + 26*y)
    out = np.ones((H * 2, W * 4, 3), np.uint8) * 255
    palettes = [
        ['4f163e', 'a22039', 'f74e26', 'ff9836', 'ffdf6a', 'fff4c1'],
        ['2e1037', '651235', 'bd1735', 'e73345', 'ff8e40', 'ffe697'],
        ['ac2332', 'f0611e', 'ff9d2e', 'ffce48', 'ffe488', 'fff8ca'],
        ['281033', '422056', '213c65', '008d9c', '4be1cb', 'f6ff9a'],
        ['420e41', '8f173e', 'd12e2f', 'e53927', 'fa7d36', 'ffec82'],
        ['320e39', '93203c', 'e44721', 'f27923', 'ffcc58', 'fffed7'],
        ['6b1033', 'c52f2a', 'f25f1d', 'ffa629', 'ffde60', 'fffac9'],
    ]
    for kind, colours in enumerate(palettes):
        c = np.array([rgb(b) for b in colours])
        base = (.04 + .92*y + .065*np.cos(5.4*x + 2.0*y) - .09*r + .08*np.sin(8*y - 3*r)).clip(0, 1)
        sheet = np.stack([np.interp(base, np.linspace(0, 1, len(c)), ch) for ch in c.T], axis=-1)

        def paint(colour, amount):
            nonlocal sheet
            sheet = mix(sheet, rgb(colour), np.clip(amount, 0, 1)[..., None])

        def line(d, a):
            return np.clip(1.5 - np.abs(d) / a, 0, 1)

        # Slanting silk grain, gilded outer margin, shaft and a fine shadow.
        sheet *= (1 + .046*np.sin(572*barb) + .053*np.cos(252*barb) + .022*grain)[..., None]
        paint(WINE, line(r - .84, .055)*.52)
        paint(GOLD, np.clip((r - .92)*25, 0, 1)*.9)
        paint(IVORY, line(r - .953, .022)*.7)
        paint(WINE, line(x - .035, .078)*(1 - .65*y))
        paint(GOLD, line(x, .046)*(1 - .45*y))
        paint(IVORY, line(x + .014, .019)*(1 - .65*y))
        if kind in (EYE, SHELL, PEACOCK):
            # Two engraved gold filaments join at the stem, then curl round the jewel.
            a, b = (.66, .25) if kind == SHELL else (.735, .165)
            v = (y - a)/b
            pupil = np.hypot((x + .05*v) / (.61 - .08*v), v)
            for radius, colour in [(1.22, WINE), (1.14, GOLD), (1.045, IVORY), (.965, WINE),
                                   (.9, NAVY), (.79, '0e6c82'), (.69, TURQUOISE), (.54, '239aa9'),
                                   (.43, '1a2451'), (.35, NAVY)]:
                paint(colour, np.clip((radius - pupil)*70, 0, 1))
            paint('fffcce', line(np.hypot(x + .12, (v - .2)*.7), .078))
            for i in range(3):
                veil = r - (.28 + .08*i) * (1 - np.cos((y - .045*i)*9))
                paint(GOLD, line(veil, .017) * (y < .47) * (y > .055))
            paint('ffffcd', line(np.hypot(r - .69, (y - .51)*2.4), .032))
        else:
            # A row of fine gold chevrons, visible only near the stage.
            for i in range(4):
                paint(IVORY, line(barb - (.57 + .083*i), .004)*.65*(r < .82))
        a, b = (kind % 4)*W, (kind//4)*H
        out[b:b+H, a:a+W] = np.uint8(np.clip(sheet, 0, 255))
    data = BytesIO()
    Image.fromarray(out[::-1]).save(data, format='PNG')
    return data.getvalue()


def texture(kind=PLAIN, x=0., t=.5):
    return ((kind % 4 + (6.5 + .5*(x+1)*(W-13))/W)/4,
            (kind//4 + (6.5 + t*(H-13))/H)/2)


def unit(a):
    return a / np.linalg.norm(a)


def bezier(p, t):
    return p[0]*(1-t)**3 + p[1]*3*t*(1-t)**2 + p[2]*3*t*t*(1-t) + p[3]*t**3


def blend(first, second, t):
    a = np.clip(t, 0., 1.)
    return first, second, round(255 * a * a * (3 - 2*a))


class Silk:
    def __init__(self):
        self.joints = []
        self.v = []
        self.faces = []

    def bone(self, name, parent=-1, pos=(0, 0, 0)):
        self.joints.append((name, parent, pos))
        return len(self.joints)-1

    def grid(self, width, height, point):
        n = len(self.v)
        for j in range(height + 1):
            for i in range(width + 1):
                p, uv, c, weight = point(i/width, j/height)
                if isinstance(weight, int):
                    weight = (weight, weight, 0)
                self.v.append((*p, *uv, *np.clip(c, 0, 255).astype(int), 255, *weight))
                k = n + j*(width+1) + i
                if i < width and j < height:
                    self.faces.extend([k, k+1, k+width+1, k+1, k+width+2, k+width+1])

    def plume(self, kind, points, w, bone, face=(0, 0, -1), steps=12, glow=1., curl=0):
        p = np.array(points)
        def point(u, t):
            centre = bezier(p, t)
            stem = unit(bezier(p, t+.001) - bezier(p, t-.001))
            front = face(t) if callable(face) else face
            side = unit(np.cross(front, stem))
            normal = np.cross(stem, side)
            x = 2*u - 1
            # Raised central ridge, swept vanes and sparingly notched outer edge.
            width = w * (.044 + .956*math.sin(math.pi*t)**.65 * (.72 + .50*t))
            width *= 1 - (.18 if steps >= 14 and int(round(t*steps)) in (5, 10) and x > .99 else 0)
            pos = centre + width*(side*x + normal*(.24*(1-abs(x)) + curl*x*x) + stem*.39*abs(x))
            rgba = np.array([1., 1., 1.]) * glow * (1-.21*abs(x)+.05*x) * 255.
            return pos, texture(kind, x, t), rgba, bone(t) if callable(bone) else bone
        self.grid(6 if steps >= 10 else 4, steps, point)

    def form(self, bone, rings, colours, around=16, axis='y'):
        """Contour loft along y or z: centre and two radii of successive rings."""
        def point(u, t):
            k = round(t*(len(rings)-1))
            x, y, z, a, b = rings[k]
            s, c = math.sin(u*math.tau), math.cos(u*math.tau)
            pos = (x+a*s, y, z-b*c) if axis == 'y' else (x+a*s, y+b*c, z)
            col = rgb(colours[k])*(.82 + .16*c - .11*s + .10*math.sin(4*u*math.pi))
            return pos, texture(), col, bone(t) if callable(bone) else bone
        self.grid(around, len(rings)-1, point)

    def gem(self, bone, pos, size, colour, steps=12):
        def point(u, t):
            phi, theta = math.tau*u, math.pi*(t-.5)
            n = np.array([math.cos(phi)*math.cos(theta), math.sin(theta), math.sin(phi)*math.cos(theta)])
            d = max(0, n @ [-.36, .55, -.74])
            c = rgb(colour)*(.57 + .44*d) + rgb(IVORY)*.7*d**10
            return pos + n*size, texture(), c, bone
        self.grid(steps, steps//2, point)

    def save(self, stream):
        assert len(self.v) < 65536
        stream.write(struct.pack('<III', len(self.v), len(self.faces), len(self.joints)))
        for name, parent, pos in self.joints:
            stream.write(struct.pack('<B', len(name)) + name.encode('ascii') + struct.pack('<i3f', parent, *pos))
        for v in self.v:
            stream.write(struct.pack('<3f2f4B3B', *v))
        stream.write(np.asarray(self.faces, '<u2').tobytes())
        print(len(self.v), 'vertices,', len(self.faces)//3, 'triangles,', len(self.joints), 'bones')


def body(b):
    root = b.bone('Breast')
    neck = b.bone('Throat', root, (0, .36, -.39))
    head = b.bone('Head', neck, (0, 1, -.76))
    crown = b.bone('Crown', head, (0, 1.55, -.76))
    bill = b.bone('Bill', head, (0, 1.12, -1.18))
    b.form(lambda t: blend(root, neck, (t-.58)*3.), [
        (0, -1.04, .47, .015, .04), (0, -.95, .43, .32, .54), (0, -.74, .3, .58, .75),
        (0, -.38, .14, .75, .89), (0, .01, .02, .8, .89), (0, .33, -.12, .71, .79),
        (0, .61, -.3, .52, .67), (0, .84, -.57, .41, .5), (0, 1.09, -.74, .35, .38),
        (0, 1.22, -.79, .04, .07)],
        [WINE, '8c1738', 'b22436', 'ce2931', 'f14d26', 'ff7b27', 'ffbe40', 'ffb726', 'd73324', WINE], 24)
    b.form(head, [
        (0, .88, -.88, .08, .13), (0, .98, -.88, .36, .43), (0, 1.19, -.85, .49, .55),
        (0, 1.4, -.82, .5, .54), (0, 1.6, -.75, .38, .42), (0, 1.71, -.71, .22, .27),
        (0, 1.75, -.67, .02, .02)], ['b01d33', GOLD, 'ff8c18', 'ffc44a', 'f55622', 'c71d2d', WINE], 24)
    # The breast is a double fan of scalloped folds, with a blue-green sun at its centre.
    for layer in range(4):
        h = -.02 + layer*.28
        count = 9 - layer
        for k in range(count):
            q = k/(count-1)*2 - 1
            start = np.array([q*.49, h+.25, -.58 - h*.27 + .34*q*q])
            end = np.array([q*(.84-.09*layer), h-1.02+.5*q*q, -.32-.23*layer + .47*q*q])
            bow = np.array([.07*q, -.12, -.53 + .16*q*q])
            b.plume([ROSE, EMBER, HONEY, DOWN][layer], [start, mix(start, end, .34)+bow,
                    mix(start, end, .7)+bow, end], .186, root if layer < 3 else neck, steps=8)
    for i in range(-3, 4):
        side = i/3.
        b.plume(HONEY if i % 2 else DOWN, [(.408*side, 1.046, -1.158 + .292*side**2),
                 (.439*side, .76, -1.369+.27*side**2), (.489*side, .582, -1.35+.18*side**2),
                 (.533*side, .357+.22*side**2, -1.269+.11*side**2)], .139, neck, steps=8)
    b.gem(root, (0, -.02, -1.187), (.211, .299, .128), WINE)
    b.gem(root, (0, -.02, -1.266), (.18, .251, .08), GOLD)
    b.gem(root, (0, -.02, -1.307), (.136, .202, .068), '00aeac', 16)
    # Curved two-part bill.
    b.form(head, [(0, 1.20, -1.24, .156, .108), (0, 1.22, -1.41, .183, .133),
                  (0, 1.18, -1.59, .126, .099), (0, 1.11, -1.735, .07, .069),
                  (0, 1.005, -1.778, .008, .015)], ['af3422', GOLD, IVORY, GOLD, 'b24924'], axis='z')
    b.form(bill, [(0, 1.095, -1.25, .133, .108), (0, 1.066, -1.43, .148, .063),
                  (0, 1.046, -1.56, .114, .056), (0, 1.03, -1.721, .009, .016)],
           ['8c172c', 'ad471d', 'ec8c2b', 'ffdf86'], axis='z')
    for s in (-1, 1):
        eye = b.bone('Eye' + str(s), head, (.27*s, 1.316, -1.325))
        for j in range(5):
            # Streamers behind the ear, fanning away from a dark eye patch.
            h = 1.49 - j*.12
            b.plume([HONEY, ROSE, HONEY, EMBER, PEACOCK][j],
                    [(.3*s, h, -1.18), (.58*s, h, -1), (.73*s, h+.26-.16*j, -.68),
                     ((.89 + .065*math.cos(j))*s, h+.6-.235*j, -.32 + j*.08)], .145, head, steps=8)
        b.gem(eye, (.29*s, 1.308, -1.246), (.166, .157, .106), NAVY, 16)
        b.gem(eye, (.273*s, 1.306, -1.31), (.122, .121, .068), TURQUOISE, 16)
        b.gem(eye, (.255*s, 1.312, -1.346), (.078, .096, .05), '0a0a20')
        b.gem(eye, (.255*s-.022, 1.353, -1.394), (.03, .035, .023), 'fffedf', 8)
        b.plume(HONEY, [(.113*s, 1.314, -1.395), (.25*s, 1.571, -1.458), (.452*s, 1.44, -1.282),
                        (.713*s, 1.7, -.85)], .087, head)
        b.plume(ROSE, [(.105*s, 1.415, -1.366), (.215*s, 1.589, -1.387), (.53*s, 1.532, -1.26),
                       (.683*s, 1.895, -.606)], .066, head)
        for i in range(3):
            b.plume([DOWN, PEACOCK, HONEY][i], [(.384*s, 1.037, -.86), (.43*s, 1, -.54),
                      ((.66 + .081*i)*s, .657-.09*i, -.32), ((.74+.21*i)*s, .26-.11*i, -.14)], .152, neck, steps=8)
        for toe in (-1, 0, 1):
            # The talons draw up under the trailing breast on take-off.
            x = .342*s
            w = x+.133*toe
            b.form(root, [(x, -.81, .14, .106, .095), (x, -1.11, .076, .07, .073),
                          (w, -1.207, -.055, .046, .123), (w, -1.32, -.166, .012, .052),
                          (w, -1.353, -.109, .004, .006)], ['b33528', 'df7b26', GOLD, IVORY, 'cc5825'], 8)
    # An uneven crown. Ends of the narrow plumes lag behind the nod of the head.
    for i in range(-3, 4):
        a = i/3
        h = 3.021 - abs(a)*.955
        b.plume([EYE, HONEY, PEACOCK, EMBER][abs(i)], [(a*.11, 1.538, -.88), (a*.23, 1.958, -.621),
                  (a*.775, 2.237, -.336), (.95*a, h, -.22+.484*abs(a))], .157 if i == 0 else .112, crown)
    b.gem(head, (0, 1.503, -1.25), (.112, .162, .137), GOLD)
    b.gem(head, (0, 1.503, -1.328), (.071, .125, .084), TURQUOISE)


def wing(b, s):
    arm = b.bone('Arm' + str(s), 0, (.47*s, .25, 0))
    wrist = b.bone('Wrist' + str(s), arm, (3.08*s, 1.22, -.14))
    outer = b.bone('Tip' + str(s), wrist, (5.69*s, .95, .06))

    def feather(kind, x1, y1, z1, x2, y2, z2, w, bow, tip, lift, steps=16):
        p0 = np.array([x1*s, y1, z1])
        p3 = np.array([x2*s, y2, z2])
        arc = np.array([0., bow, lift])
        p = [p0, mix(p0, p3, .36)+arc, mix(p0, p3, .83)+np.array([.04*s, tip, .54*lift]), p3]
        def bind(t):
            x = bezier(p, t)[0]*s
            if x < 4.42:
                return blend(arm, wrist, (x-2.44)/1.33)
            return blend(wrist, outer, (x-4.85)/1.77)
        b.plume(kind, p, w, bind, steps=steps, curl=-.08*s)

    # Long, separated primaries. The exposed tips curve up into the wind.
    for i in range(14):
        a = i/13
        x = 1.52 + 6.97*math.sin(a*1.63)
        y = -1.85 + 4.97*a**2 + .145*math.cos(i*math.pi)
        feather(EMBER if i % 4 != 1 else ROSE, .562 + 2.63*a, .191+.986*a, .063-.18*a,
                x, y, 1.83-1.55*a, .494-.085*a, .12+.31*a, -.06-.92*a**3, .44, 20)
    # A second mantle, its eyes in an arc. Visible underneath when gliding.
    for i in range(12):
        a = i/11
        feather(EYE if i % 2 == 1 else ROSE, .54 + 2.61*a, .27 + a*1.025, -.17 - .13*a,
                1.06 + 5.83*math.sin(a*1.48), -1.19 + 3.73*a**1.58, .567-.738*a,
                .415-.061*a, .11+.16*a, -.47*a**2, .12)
    for i in range(11):
        a = i/10
        feather(HONEY if i % 2 == 0 else EMBER, .44 + 2.91*a, .39 + a, -.35-.03*a,
                1.07 + 4.977*math.sin(a*1.42), -.759 + 3.28*a**1.49, -.2-.117*a,
                .359-.108*a, .23, -.21*a, -.048, 12)
    for i in range(11):
        a = i/10
        feather(PEACOCK if i % 3 == 0 else ROSE, .452+2.67*a, .456 + a, -.393,
                .99 + 4.2*math.sin(a*1.46), -.378 + 2.72*a**1.28, -.585+.18*a,
                .307-.069*a, .24, -.108*a, -.184, 12)
    for i in range(10):
        a = i/9
        feather(HONEY, .44+2.77*a, .46+1.01*a, -.448,
                .86 + 3.21*math.sin(a*1.51), .049+1.862*a**1.25, -.741+.237*a,
                .253-.052*a, .449, .02, -.273, 8)
    # The sloping leading edge.
    feather(HONEY, .538, .395, -.601, 3.95, 1.875, -.66, .142, .28, .39, -.203)
    feather(ROSE, .469, .48, -.61, 4.18, 2.06, -.578, .123, .37, .37, -.226)
    feather(EMBER, .514, .512, -.562, 3.72, 2.05, -.42, .102, .406, .44, -.223)


def train(b):
    for i in range(-5, 6):
        a = i/5
        d = abs(a)
        p = [np.array(v) for v in [
            (.126*a, -.685, .74), (a*2.82, -1.294, 1.56),
            (a*3.26, -3.958, 2.1 + 1.6*d),
            (a*5.81, -4.082+2.265*d**1.5, 1.934+1.682*(1-d))]]
        j = b.bone('Train' + str(i), 0, p[0])
        k = b.bone('Tassel' + str(i), j, bezier(p, .58))
        def pivot(t):
            return blend(j, k, (t-.38)*2.25)
        hue = [EYE, HONEY, PEACOCK, EMBER, EYE, HONEY][abs(i)]
        b.plume(hue, p, .471-.11*d, pivot, steps=24)


def egg(b):
    # Ten gold-edged petals close around a slender flame, tip to tip.
    def point(u, t):
        x = 2*u-1
        angle = (.36*x + .44*t)
        radius = .058 + 1.078*math.sin(math.pi*t)**.852*(1.174-.34*t) + .046*(1-abs(x))
        p = math.sin(angle)*radius, .086 + 2.91*t, -math.cos(angle)*radius
        col = np.full(3, 255*(.934+.066*math.cos(4*x))*(.75+.25*t))
        return p, texture(SHELL, x, t), col, 0
    b.grid(14, 26, point)


if __name__ == '__main__':
    with (ROOT / 'Mod/Places/dawn-bird.bin').open('wb') as f:
        pic = atlas()
        f.write(b'SUN2' + struct.pack('<I', len(pic)) + pic)
        figure = Silk()
        body(figure)
        wing(figure, -1)
        wing(figure, 1)
        train(figure)
        figure.save(f)
        shell = Silk()
        egg(shell)
        shell.save(f)
        # One draw for all the loose feathers. Each joint is animated in
        # the nest frame, independent of the bird once the plume comes free.
        loose = Silk()
        for i in range(16):
            k = loose.bone('Quill' + str(i))
            loose.plume([EYE, HONEY, EMBER, HONEY][i % 4],
                        [(0, -.47, 0), (-.081, -.24, .08), (.085, .186, .042),
                         (.085, .47, -.11)], .116, k, steps=10)
        loose.save(f)
        print(f.tell(), 'bytes')
