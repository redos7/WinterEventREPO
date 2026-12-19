"""Stock for polish_stall.py. Dimensions in mm, front toward +Z in glTF.

Keep each group of goods on its own stock switch. The swatches identify materials
for the object-space bake in stall_atlas.py.
"""
from math import cos, sin, tau

import numpy as np

INK = {
    'red': (243, 109), 'wine': (216, 191), 'brass': (224, 252),
    'gold': (51, 63), 'cream': (228, 238), 'white': (15, 208),
    'pine': (205, 162), 'green': (222, 138), 'ink': (65, 92),
    'cocoa': (127, 148), 'crust': (132, 179), 'biscuit': (128, 120),
    'honey': (227, 33), 'coffee': (250, 63), 'silver': (27, 86),
    'pearl': (229, 181), 'leaf': (231, 106),
}


def yaw(degrees):
    a = degrees * tau / 360
    return np.array([[cos(a), 0, sin(a)], [0, 1, 0], [-sin(a), 0, cos(a)]])


class Goods:
    def __init__(self):
        self.faces, self.inks = [], []
        self.place(0, 0, 0)

    def place(self, x, y, z, turn=0, size=1):
        self.base = np.array([x, y, z])
        self.axes = yaw(turn) * size

    def fan(self, ink, corners):
        points = np.asarray(corners) @ self.axes.T + self.base
        for i in range(1, len(points) - 1):
            self.faces.append(points[[0, i, i+1]])
            self.inks.append(INK[ink])

    def mesh(self):
        # Share corners only within a flat face of a single colour.
        xyz = np.array(self.faces).round(4) * .001
        a, b, c = xyz.transpose(1, 0, 2)
        n = np.cross(b-a, c-a)
        assert (np.linalg.norm(n, axis=1) > 1e-11).all()
        n /= np.linalg.norm(n, axis=1, keepdims=True)
        uv = (np.array(self.inks) + .5) / 256
        values = np.column_stack((xyz.reshape(-1, 3), n.round(6).repeat(3, 0), uv.repeat(3, 0)))
        v, idx = np.unique(values.astype('<f4'), axis=0, return_inverse=True)
        assert len(v) < 65536
        return v[:, :3], v[:, 3:6], v[:, 6:], idx.reshape(-1, 3).astype('<u2')

    def loft(self, bands, levels, bottom=True, top=True):
        assert len(bands) == len(levels)-1
        for ink, lo, hi in zip(bands, levels, levels[1:]):
            for i in range(len(lo)):
                self.fan(ink if isinstance(ink, str) else ink[i % len(ink)],
                         [lo[i-1], lo[i], hi[i], hi[i-1]])
        if bottom:
            self.fan(bands[0], levels[0][::-1])
        if top:
            self.fan(bands[-1], levels[-1])

    def turned(self, x, y, z, profile, bands, sides=10, depth=1):
        theta = (np.arange(sides) + .5) * tau / sides
        levels = [[[x + r*sin(a), y+h, z + depth*r*cos(a)] for a in theta]
                  for h, r in profile]
        self.loft(bands, levels)

    def box(self, ink, x, y, z, w, h, d):
        self.loft([ink], [[(x+i*w/2, y+k*h/2, z+j*d/2)
                           for i, j in [(-1, 1), (1, 1), (1, -1), (-1, -1)]] for k in [-1, 1]])

    def rod(self, ink, start, end, radius, sides=5, cap=True, bottom=False):
        a, b = np.array(start), np.array(end)
        axis = (b-a)/np.linalg.norm(b-a)
        u = np.cross(axis, [0, 0, 1] if abs(axis[2]) < .9 else [0, 1, 0])
        u /= np.linalg.norm(u)
        v = np.cross(axis, u)
        ring = np.array([radius*(cos(t)*u + sin(t)*v) for t in np.arange(sides)*tau/sides])
        self.loft([ink], [ring+a, ring+b], bottom, cap)

    def star(self, ink, x, y, z, radius, points=5, inset=.48, angle=0):
        edge = []
        for i in range(2*points):
            a = angle + i*tau/(2*points)
            r = radius*(inset if i % 2 else 1)
            edge.append([x-r*sin(a), y+r*cos(a), z])
        for i, p in enumerate(edge):
            self.fan(ink, [[x, y, z+radius*.19], edge[i-1], p])

    def bow(self, ink, x, y, z, w):
        def point(i, j, k):
            return [x+i*w, y+j*w, z+k*w]
        for s in (-1, 1):
            knot = point(0, 0, .07)
            loop = [point(.46*s, -.10, .01), point(.55*s, .065, .08),
                    point(.47*s, .25, 0), point(.24*s, .18, -.045)]
            if s < 0:
                loop.reverse()
            for i in range(3):
                self.fan(ink, [knot, loop[i], loop[i+1]])
            tail = [knot, point(.09*s, -.37, .04), point(.16*s, -.29, .045),
                    point(.27*s, -.37, 0), point(.17*s, -.05, .02)]
            self.fan(ink, tail if s > 0 else [tail[0], *tail[:0:-1]])
        self.box('gold', x, y, z+.067*w, .17*w, .16*w, .115*w)


def poppers(g):
    # Preserve the six 199-face sleeves followed by six 58-face sockets.
    # The placement verifier measures these independently.
    for i in range(6):
        g.place(-1180 + 124*i, 1015, -1090, (i % 3-1)*9)
        stripe = 'red' if i % 2 == 0 else 'green'
        levels = []
        for j in range(7):
            h = [37, 48, 77, 106, 135, 164, 176][j]
            r = [50, 50, 41, 32, 23, 14, 13][j]
            levels.append([(r*sin(a), h, r*cos(a)) for a in np.arange(12)*tau/12 + .39*j])
        g.loft(['gold', *[(stripe, stripe, stripe, 'cream')]*4, 'brass'], levels, False, False)
        for j, p in enumerate(levels[-1]):
            g.fan('gold', [[0, 176, 0], levels[-1][j-1], p])
        cord = [(0, 175, 0), (2, 191, 0), (14, 200, 0), (22, 197, 0), (25, 187, 0)]
        for j in range(4):
            g.rod('wine', cord[j], cord[j+1], 3.2, cap=(j == 3))
    assert len(g.faces) == 6*199
    for i in range(6):
        g.place(-1180 + 124*i, 1015, -1090)
        rings = [[(r*sin(a), h, r*cos(a)) for a in np.arange(12)*tau/12]
                 for h, r in [(0, 54), (30, 57), (39, 57)]]
        g.loft(['wine', 'brass'], rings, False)
    for i in range(6):
        g.place(-1180 + 124*i, 1015, -1090)
        g.turned(0, 3, 0, [(0, 55), (6, 56)], ['gold'], 12)
        g.star('cream', 0, 20, 56, 9, 4)
        g.turned(25, 183, 0, [(0, 3), (4, 6), (9, 2)], ['gold', 'red'], 6)


def sparklers(g):
    for i in range(4):
        g.place(400 + 220*i, 1015, -1090, (i-1.5)*5)
        # A footed paper sleeve supports each fan of five wires.
        g.turned(0, 0, 0, [(0, 43), (10, 46), (21, 40), (113, 53), (125, 54), (130, 48)],
                 ['brass', 'wine', 'green', 'gold', 'ink'], 8)
        for k in range(-2, 3):
            top = 324 - abs(k)*15 + 6*sin(k*4+i)
            g.rod('silver', (k*12, 122, 0), (k*19, 195, 0), 3.2, 4, False)
            g.rod('honey' if k % 2 else 'silver', (k*18.5, 187, 0),
                  (k*29, top, 0), 6.3, 5)
            g.star('cream', k*29, top-6, 6, 15 if k == 0 else 11, 4, .32)
        g.bow('red', 0, 112, 51, 84)
        g.star('gold', 0, 51, 45, 21, 4)
        for x in (-27, 27):
            g.star('cream', x, 66, 38, 8, 4)
        g.turned(0, 77, 0, [(0, 50), (6, 51)], ['brass'], 12)


def confetti(g):
    for i in range(5):
        g.place(300 + i*200, 1415, -1090 + 10*sin(i*7), 7*sin(3.8*i))
        # Pinch both gussets under a creased, folded paper seal.
        panels = []
        for h, w, d in [(0, 58, 36), (16, 68, 43), (38, 70, 44), (148, 65, 36),
                        (166, 64, 20), (184, 68, 7), (205, 70, 10)]:
            panels.append([(w*u, h, d*v) for u, v in
                           [(-.82, 1), (.82, 1), (1, 0), (.82, -1), (-.82, -1), (-1, 0)]])
        g.loft(['pine', 'brass', 'green', 'green', 'brass', 'pine'], panels)
        g.box('gold', 0, 183, 12, 143, 10, 10)
        g.star('cream', 0, 96, 43, 42, 6, .33, i*.35)
        g.star('gold', 0, 96, 51, 17, 6)
        for x, h in [(-40, 129), (43, 68), (-45, 63), (40, 137)]:
            g.star('honey', x, h, 43, 7, 4)
        g.rod('wine', (0, 171, 5), (0, 171, 23), 16, 10)
        g.star('gold', 0, 171, 24, 11)
        for x in range(-50, 51, 10):
            g.box('gold', x, 29, 45, 6, 3, 2)
        for x in (-52, 52):
            g.rod('cream', (x, 39, 44), (x, 145, 36), 1.8, 4)


def marshmallows(g, x, y, turn=0):
    g.place(x, y, -1090, turn)
    # Low enamel canisters with the sweets visible above the rolled rim.
    g.turned(0, 0, 0, [(0, 66), (10, 78), (24, 78), (30, 76), (125, 76),
                        (131, 82), (145, 82), (150, 75)],
             ['wine', 'brass', 'cream', 'red', 'wine', 'gold', 'cream'], 18)
    for j in range(6):
        angle = tau*j/6
        g.turned(48*sin(angle), 145, 48*cos(angle),
                 [(0, 20), (6, 23), (41+7*cos(2*angle), 23), (46+7*cos(2*angle), 18)],
                 ['pearl', 'white' if j % 2 else 'cream', 'white'], 10)
        if j == 0:
            for x in (-8, 8):
                g.rod('coffee', (x, 176, 68), (x, 176, 71), 2.6)
                g.rod('red', (x*1.42, 168, 66), (x*1.42, 169, 69), 2.3)
                g.rod('cocoa', (0, 165, 71), (x*.56, 168, 71), 1.1, 4)
    for x in (-48, 48):
        g.star('cream', x, 107, 60, 8, 4)
    g.turned(0, 148, 0, [(0, 25), (61, 25), (67, 19)], ['cream', 'white'], 8)
    g.star('cream', 0, 79, 75, 43, 6, .35)
    g.star('gold', 0, 79, 84, 17, 6)
    for s in (-1, 1):
        g.star('honey', s*46, 78, 61, 11, 4)


def shelves(name):
    g = Goods()
    if name == 'shelf_kind_3':
        for i in range(3):
            marshmallows(g, -1160+i*240, 1415, (i-1)*9)
    else:
        {'shelf_kind_0': poppers, 'shelf_kind_1': sparklers, 'shelf_kind_2': confetti}[name](g)
    points, normals, uv, faces = g.mesh()
    floor = 1.415 if name in ('shelf_kind_2', 'shelf_kind_3') else 1.015
    assert np.isclose(points[:, 1].min(), floor) and points[:, 1].max() < floor+.37
    assert points[:, 2].min() > -1.22 and points[:, 2].max() < -.96
    return points, normals, uv, faces


def till(g):
    """Brass-bound till, with the papers and coin stacks tucked behind the price slate."""
    g.place(-400, 750, 720, -9)
    g.box('pine', 0, 9, 0, 213, 18, 157)
    for s in (-1, 1):
        g.box('green', s*100, 45, 0, 13, 67, 156)
        g.box('green', 0, 45, s*72, 188, 67, 12)
        g.box('brass', 0, 79, s*72, 213, 6, 13)
        g.box('brass', s*100, 79, 0, 13, 6, 136)
        for z in (-72, 72):
            g.box('brass', s*100, 42, z, 16, 73, 16)
    g.box('wine', 0, 50, 0, 189, 62, 134)
    for s in (-1, 1):
        g.star('brass', 60*s, 48, 79, 14, 4)
    g.box('brass', 0, 59, 80, 35, 44, 8)
    g.rod('ink', (0, 58, 83), (0, 58, 86), 5, 7)
    g.box('green', 0, 144, -73, 213, 132, 16)
    g.box('pine', 0, 145, -64, 192, 111, 5)
    for s in (-1, 1):
        g.box('brass', s*100, 144, -73, 14, 132, 18)
        g.box('brass', 0, 145+s*59, -71, 199, 12, 22)
        g.star('gold', 58*s, 150, -60, 11, 4)
    g.star('gold', 0, 149, -60, 40, 8, .33)
    g.rod('red', (0, 149, -56), (0, 149, -47), 11, 8)
    for x, z, count in [(-61, 22, 4), (-10, 24, 2), (-40, -27, 3)]:
        for i in range(count):
            g.turned(x, 80+9*i, z, [(0, 19), (7, 20), (9, 17)], ['brass', 'gold'], 12)
        g.turned(x, 80+count*9, z, [(0, 15), (1, 14)], ['honey'], 12)
        for j in range(5):
            a = j*tau/5
            g.fan('cream', [(x, 82+count*9, z), (x+11*sin(a), 82+count*9, z+11*cos(a)),
                            (x+4*sin(a+.73), 82+count*9, z+4*cos(a+.73))])
    for i in range(3):
        g.box('cream' if i != 1 else 'honey', 54, 85+i*11, -11*i, 69, 10, 80)
    g.box('wine', 54, 113, -22, 15, 4, 81)
    g.box('wine', 54, 113, -22, 70, 4, 12)
    g.turned(54, 115, -22, [(0, 12), (3, 10)], ['gold'], 10)
    for x in (-86, 86):
        for y in (101, 189):
            g.rod('gold', (x, y, -62), (x, y, -56), 4, 6)


def cocoa(g):
    # Upright tins. A cream cup and two curls of steam replace the blurred label.
    for i, (x, y) in enumerate([(-1190, 1815), (-1016, 1815), (-842, 1815), (-668, 1815),
                                (-1103, 1961), (-929, 1961)]):
        g.place(x, y, -1090, (i%3-1)*9)
        g.turned(0, 0, 0, [(0, 74), (9, 76), (15, 72), (121, 72), (125, 77), (141, 77), (146, 74)],
                 ['brass', 'gold', 'wine' if i in (1, 3, 4) else 'pine', 'honey', 'brass', 'gold'], 16)
        for sign in (-1, 1):
            g.star('gold', sign*48, 82, 55, 10, 4)
            g.star('honey', sign*42, 53, 59, 6, 4)
        for y in (20, 114):
            g.turned(0, y, 0, [(0, 73), (3, 73)], ['gold'], 16)
        g.fan('cream', [(-21, 43, 72), (13, 43, 72), (23, 79, 72), (-31, 79, 72)])
        g.box('gold', -4, 39, 71, 56, 5, 4)
        for a, b in [((20, 73), (34, 72)), ((34, 72), (27, 57)), ((27, 57), (16, 56))]:
            g.rod('cream', (*a, 71), (*b, 71), 3, 4, False)
        for x0 in (-13, 3):
            g.fan('honey', [(x0, 86, 71), (x0+5, 86, 71), (x0+1, 97, 71), (x0-5, 97, 71)])
            g.fan('honey', [(x0-5, 97, 71), (x0+1, 97, 71), (x0+7, 112, 71)])


def radio(g):
    g.place(-180, 1815, -1090, 5)
    for s in (-1, 1):
        g.box('coffee', s*115, 9, 0, 57, 18, 115)
        g.box('brass', s*96, 227, 0, 15, 64, 20)
    g.box('coffee', 0, 255, 0, 208, 20, 22)
    g.turned(0, 15, 0, [(0, 147), (14, 164), (175, 164), (190, 145)],
             ['crust', 'biscuit', 'crust'], 12, .51)
    g.box('brass', 0, 111, 80, 273, 149, 12)
    g.box('coffee', 0, 111, 87, 261, 137, 5)
    for i in range(7):
        g.box('crust' if i % 2 else 'brass', -64, 57+i*18, 92, 108, 10, 7)
    g.box('honey', 60, 138, 92, 108, 41, 5)
    for i in range(9):
        g.box('coffee', 18+i*10, 144, 96, 3, 17 if i % 2 == 0 else 9, 2)
    g.box('red', 47, 138, 98, 6, 38, 4)
    for x in (-104, -84, -64, -44, -24):
        g.box('honey', x, 111, 90, 3, 118, 3)
    for x in (-128, 128):
        for y in (45, 176):
            g.rod('gold', (x, y, 85), (x, y, 91), 4, 7)
    for j in range(5):
        g.box('cream' if j != 1 else 'red', 17+j*21, 106, 95, 16, 9, 13)
    g.rod('silver', (-108, 178, -16), (-196, 321, -16), 4, 7)
    g.turned(-196, 314, -16, [(0, 5), (7, 9), (14, 4)], ['brass', 'gold'], 8)
    for x in (32, 87):
        g.rod('brass', (x, 81, 88), (x, 81, 111), 21, 18)
        g.rod('ink', (x, 81, 110), (x, 81, 117), 16, 16)
        g.box('cream', x, 89, 118, 4, 11, 3)


def pastry_tray(g):
    g.place(-705, 570, -1040)
    g.box('crust', 0, 10, 0, 510, 20, 302)
    for s in (-1, 1):
        g.box('biscuit', 0, 40, s*145, 506, 42, 12)
        g.box('brass', 0, 63, s*145, 514, 8, 15)
        g.box('crust', 253*s, 40, 0, 12, 44, 302)
        g.box('gold', 266*s, 53, 0, 25, 15, 119)
    g.box('cream', 0, 23, 0, 492, 8, 275)
    g.box('wine', -51, 40, 154, 126, 73, 6)
    for x in (-101, -88, -14, -1):
        g.box('cream', x, 40, 158, 6, 73, 3)
    for i in range(6):
        x, z = 157*(i%3-1), (-68 if i < 3 else 68)
        g.turned(x, 27, z, [(0, 53), (14, 66), (46, 71), (64, 57), (74, 40), (78, 22)],
                 ['crust', 'biscuit', 'biscuit', 'honey', 'biscuit'], 16, .88)
        # Double stripe of sugar spiralling down the domed crust.
        spiral = []
        for k in range(19):
            r = 6+2.85*k
            a = i*1.5+k*.59
            spiral.append([(x+(r+dr)*cos(a), 110-.0048*(r+dr)**2, z+.88*(r+dr)*sin(a))
                           for dr in (-6, 6)])
        for a, b in zip(spiral, spiral[1:]):
            g.fan('white', [a[0], b[0], b[1], a[1]])
        # A sugar crown and candied cranberries on alternating rolls.
        for j in range(6):
            t=tau*j/6+i
            g.turned(x+52*sin(t),88,z+45*cos(t),[(0,10),(8,12),(13,6)],['pearl','white'],6)
        if i%2:
            for j in range(3):
                t=tau*j/3
                g.turned(x+12*sin(t),105,z+12*cos(t),[(0,7),(6,12),(13,12),(19,6)],['wine','red','red'],10)
        else:
            g.turned(x,106,z,[(0,22),(7,20),(13,9),(21,4)],['pearl','white','cream'],8)
    for x in (-195,96,194):
        g.star('cream',x,42,153,16,6)


def baking(g):
    # Mixing bowl and spoon, seated between the tray and flour sack.
    g.place(209, 570, -1040)
    g.turned(0, 0, 0, [(0, 80), (14, 80), (27, 99), (109, 144), (117, 144),
                         (127, 147), (137, 146), (137, 133), (109, 125)],
             ['pine', 'brass', 'green', 'cream', 'green', 'brass', 'cream', 'cream'], 24)
    g.turned(0, 105, 0, [(0, 127), (29, 101), (51, 61), (58, 12)],
             ['pearl', 'cream', 'white'], 18)
    g.rod('crust', (34, 114, -19), (135, 311, -15), 12, 8)
    g.rod('brass', (128, 297, -15), (134, 309, -15), 14, 8)
    for s in (-1, 1):
        g.star('honey', s*67, 72, 108, 14, 4)
    # The enamel crest follows the bowl's outward slope.
    a = -.48
    g.base += [0, 72, 124]
    g.axes = np.array([[1, 0, 0], [0, cos(a), sin(a)], [0, -sin(a), cos(a)]])
    g.star('cream', 0, 0, 0, 37, 6)
    g.star('gold', 0, 0, 7, 15, 6)
    g.place(-165, 570, -1040, -7)
    g.box('wine', 0, 11, 20, 327, 22, 242)
    for x in (-133, -110, 110, 133):
        g.box('pearl', x, 12, 20, 8, 24, 244)
    g.rod('crust', (-186, 68, 22), (186, 68, 22), 17, 10, bottom=True)
    g.rod('gold', (-109, 68, 22), (109, 68, 22), 46, 12)
    for s in (-1, 1):
        g.rod('biscuit', (s*103, 68, 22), (s*114, 68, 22), 46, 12)


def parcel(g, x, y, z, w, h, d, paper, ribbon, turn=0, stacked=False):
    g.place(x, y, z, turn)
    g.box(paper, 0, h*.5, 0, w, h, d)
    g.box('ink' if paper == 'pine' else 'cocoa', 0, h*.78, 0, w+2, h*.08, d+2)
    g.box('green' if paper == 'pine' else 'red', 0, h*.91, 0, w+6, h*.18, d+6)
    g.box(ribbon, 0, h*.5+1, 0, w*.14, h+2, d+9)
    g.box(ribbon, 0, h*.52, 0, w+9, h*.13, d+8)
    g.box(ribbon, 0, h+1, 0, w+6, 4, d*.15)
    for s in (-1, 1):
        g.star('honey', s*w*.31, h*.26, d*.5+1, min(h*.11, w*.08), 4)
    # Wax seal sits proud of the crossing ribbons.
    g.rod('brass', (0, h*.52, d*.5+4), (0, h*.52, d*.5+9), min(16, h*.136), 10)
    g.star('cream', 0, h*.52, d*.5+10, min(11, h*.096), 5)
    if stacked:
        return
    # Ribbon loops stand up off the lid and fold back through the knot.
    span = min(w*.26, h*.37)
    for side in (-1, 1):
        loop = [(0, .17), (.62, .65), (1, .69), (1.08, .43), (.82, .17), (0, .05)]
        for (a, b), (c, e) in zip(loop, loop[1:]):
            edge = [(side*q*span, h+r*span, z) for q, r, z in
                    [(a, b, -10), (a, b-.10, 10), (c, e-.10, 10), (c, e, -10)]]
            g.fan(ribbon, edge)
            g.fan(ribbon, edge[::-1])
            g.fan(ribbon, [edge[1], edge[2], np.array(edge[2])+[0, 3, 0],
                           np.array(edge[1])+[0, 3, 0]][::side])
    g.box('brass', 0, h+7, 0, 17, 13, 23)


def cottage(g):
    """A gingerbread house on a serving board in the gap between the stock cards."""
    g.place(-184, 1415, -1090)
    g.box('pine', 0, 10, 0, 431, 20, 220)
    g.box('gold', 0, 22, 0, 434, 6, 222)
    g.box('cream', 0, 29, 0, 423, 8, 211)
    g.box('biscuit', 0, 110, 0, 286, 154, 161)
    g.fan('biscuit', [(-144, 187, 80.5), (144, 187, 80.5), (0, 305, 80.5)])
    g.fan('biscuit', [(144, 187, -80.5), (-144, 187, -80.5), (0, 305, -80.5)])
    g.box('crust', 75, 266, -45, 49, 98, 52)
    g.box('white', 75, 318, -45, 59, 14, 65)
    for s in (-1, 1):
        for h, ink, w in [(0, 'cocoa', 20), (17, 'white', 14)]:
            g.loft([ink], [[(x*s, y+dy+h, z) for z, dy in
                            [(100, -w/2), (100, w/2), (-100, w/2), (-100, -w/2)]][::-s]
                           for x, y in [(0, 301), (175, 161)]])
        for i in range(6):
            x = (13+28*i)*s
            g.rod('white', (x, 312-abs(x)*.8, 100), (x, 312-abs(x)*.8, 106), 15, 7)
        for i in range(9):
            g.box('cream' if i % 2 else 'red', 136*s, 41+i*17, 82, 16, 17, 16)
        g.box('cocoa', 83*s, 110, 83, 63, 81, 10)
        g.box('honey', 83*s, 110, 89, 49, 64, 5)
        g.box('cream', 83*s, 110, 93, 6, 70, 5)
        g.box('cream', 83*s, 110, 93, 60, 6, 5)
        g.box('white', 83*s, 69, 94, 72, 10, 10)
        g.turned(172*s, 32, 22, [(0, 34), (48, 22), (51, 28), (107, 4)],
                 ['green', 'cream', 'pine'], 7)
        g.star('gold', 172*s, 134, 26, 17)
    g.box('cream', 0, 90, 84, 80, 117, 10)
    g.box('wine', 0, 87, 91, 63, 110, 8)
    g.rod('brass', (20, 83, 94), (20, 83, 105), 7)
    g.star('cream', 0, 219, 83, 43, 6)
    g.star('red', 0, 219, 92, 20, 6)
    g.box('cream', 0, 167, 85, 258, 9, 11)
    for s in (-1, 1):
        for j in range(5):
            x = (26+27*j)*s
            g.rod(('red', 'green', 'honey')[j%3], (x, 295-abs(x)*.8, 98),
                  (x, 295-abs(x)*.8, 109), 8, 9)
        for j in range(3):
            g.rod('white', (s*(49+32*j), 46, 78), (s*(49+32*j), 46, 91), 12, 8)
    g.rod('pine', (0, 108, 94), (0, 108, 99), 18, 12)
    g.rod('red', (0, 108, 98), (0, 108, 102), 10, 8)
    g.bow('gold', 0, 96, 103, 24)


def furnishings():
    g = Goods()
    till(g)
    cocoa(g)
    radio(g)
    marshmallows(g, 950, 1815, -9)
    pastry_tray(g)
    baking(g)
    cottage(g)
    # Walnut nosings, edge inlay and a ledge under the chalk slate.
    g.place(0, 0, 0)
    # Rebated green boards behind the jars. Stop before the back of each
    # removable display so even an empty bay keeps its painted border.
    for i in range(23):
        x=(i-11)*114
        g.box('pine' if i%4 else 'green', x, 1355, -1247, 111, 1564, 18)
    for x in (-1292,1292):
        g.box('crust',x,1357,-1002,51,1568,73)
        g.box('gold',x,1357,-962,13,1566,9)
    for h in (1000, 1400, 1800):
        for i in range(11):
            x=(i-5)*241
            g.star('cream',x,h-4,-950,11,4)
            g.box('gold',x,h-22,-1001,59,17,96)
            g.box('crust',x,h-39,-1017,39,17,66)
        g.box('cocoa', 0, h, -956, 2636, 28, 6)
        g.box('brass', 0, h+9, -952, 2638, 6, 3)
    g.box('crust', -405, 756, 1016, 245, 12, 48)
    g.box('brass', -405, 759, 1040, 246, 6, 4)
    # Chamfered shelf lip, and a woven runner under the baker's tools.
    g.box('cocoa', 0, 546, -1040, 2620, 45, 383)
    g.box('brass', 0, 554, -847, 2617, 7, 6)
    g.box('wine', -165, 551, -839, 327, 65, 11)
    g.box('wine', -165, 578, -877, 327, 11, 87)
    for i in (-1, 0, 1):
        g.star('gold', -165+i*58, 551, -832, 21 if i == 0 else 11, 6)
    for x in (-133, -110, 110, 133):
        g.box('cream', x-165, 581, -877, 7, 11, 87)
        g.box('cream', x-165, 551, -832, 7, 65, 4)
    for i in range(19):
        g.box('honey', -310+i*16, 511, -839, 7, 16, 6)
    # Sprigs and a small clapper on the shop awning above the counter.
    for side in (-1, 1):
        for j in range(6):
            x = side*(j+1)*3160/13
            g.star('honey' if j%2 else 'wine', x, 1864, 1787, 28, 4, .38)
            for k in (-1, 1):
                g.star('gold', x+k*42, 1877, 1784, 10, 4)
        g.turned(side*1573, 1816, 1836, [(0,53), (12,53), (20,44), (57,31), (77,12)],
                 ['gold', 'brass', 'gold', 'brass'], 14)
        g.turned(side*1573, 1798, 1836, [(0,7), (10,14), (20,8)], ['gold', 'brass'], 9)
        g.rod('brass', (1573*side, 1891, 1836), (1573*side, 1976, 1836), 6)
        for j in range(4):
            x = side*(935+j*56)
            g.rod('green', (x, 2430, 462), (x+38*side, 2461, 466), 14, 6)
            g.rod('pine', (x, 2430, 462), (x+47*side, 2411, 466), 14, 6)
        g.rod('brass', (side*890, 2430, 461), (side*1155, 2430, 461), 7)
        for j in range(3):
            x = (889+j*34)*side
            g.turned(x, 2409+(j%2)*11, 475, [(0,10),(13,19),(27,17),(33,6)], ['wine','red','red'], 8)
    g.star('gold', 0, 1864, 1788, 39, 6)
    # Kitchen canisters on the lower ledge, beside the flour sack.
    for j in range(3):
        x=922+139*j
        h=124+42*j
        g.turned(x,570,-1082,[(0,48),(9,56),(h,56),(h+12,59),(h+26,54),(h+27,16),(h+42,15)],
                 ['brass',('wine','green','red')[j],'cream','gold','biscuit','brass'],16)
        g.star('cream',x,570+h*.53,-1026,31,6)
        g.star('honey',x,570+h*.53,-1020,13,6)
    # Parcels on the rear shelf and the lower deck of the walnut display.
    parcel(g, -326, 1015, -1090, 240, 157, 183, 'pine', 'gold', 4, stacked=True)
    parcel(g, -317, 1175, -1090, 168, 92, 134, 'wine', 'honey', -8)
    parcel(g, -66, 1015, -1090, 205, 193, 175, 'red', 'cream', -6)
    parcel(g, 142, 1015, -1090, 145, 126, 133, 'pine', 'gold', 4)
    # The velvet deck undulates by a few mm. Seat a shallow runner into it.
    g.place(700, 813, 1038)
    g.box('wine', 0, 5, 0, 870, 14, 144)
    g.box('brass', 0, 8, 72, 871, 7, 5)
    for dx, w, h, paper, ribbon in [(-325, 162, 92, 'pine', 'gold'), (-126, 199, 74, 'red', 'cream'),
                                    (99, 186, 99, 'pine', 'honey'), (312, 182, 78, 'wine', 'gold')]:
        parcel(g, 700+dx, 825, 1038, w, h, 116, paper, ribbon, 2 if dx < 0 else -2)
    return g.mesh()


def cookies():
    """Local to the swinging cord. Alternate iced gingerbread figures and stars."""
    g = Goods()
    prev = (-1280, 14, 44)
    for i in range(11):
        x, h = -1200+i*240, -100*sin(i*tau/20)
        g.place(0, 0, 0)
        g.rod('brass', prev, (x, h, 0), 3.6, 6, False)
        g.rod('brass', (x, h, 0), (x, h-32, 0), 2.7, 6, False)
        prev = (x, h, 0)
        g.place(x, h-72, 0, 8*sin(i*5))
        if i % 2:
            edge = [(-sin(a)*r, cos(a)*r) for j, a in enumerate(np.arange(12)*tau/12)
                    for r in [28 if j % 2 else 50]]
            g.star('cream', 0, 0, 9, 41, 6, .56)
            g.star('red', 0, 0, 17, 21, 6, .56)
        else:
            edge = [(0, 30), (-12, 28), (-35, 39), (-44, 32), (-42, 22), (-19, 5),
                    (-18, -9), (-34, -38), (-27, -48), (-16, -48), (0, -27), (16, -48),
                    (27, -48), (34, -38), (18, -9), (19, 5), (42, 22), (44, 32), (35, 39), (12, 28)]
            g.rod('biscuit', (0, 39, -9), (0, 39, 10), 21, 12, bottom=True)
            for s in (-1, 1):
                g.rod('coffee', (7*s, 43, 9), (7*s, 43, 12), 2.8, 6)
                g.rod('cream', (0, 30, 11), (8*s, 34, 11), 1.8, 4)
                g.rod('white', (22*s, 32, 9), (32*s, 15, 9), 3, 4)
                g.rod('white', (10*s, -38, 9), (29*s, -29, 9), 3, 4)
            g.box('red', 0, 19, 12, 37, 9, 5)
            g.box('red', 13, 9, 13, 7, 20, 5)
            for y in (6, -9):
                g.rod('cream', (0, y, 8), (0, y, 12), 3, 6)
        for j, (a, b) in enumerate(edge):
            c, d = edge[j-1]
            g.fan('biscuit', [(0, 0, 8), (c, d, 8), (a, b, 8)])
            g.fan('crust', [(0, 0, -8), (a, b, -8), (c, d, -8)])
            g.fan('crust', [(c, d, -8), (a, b, -8), (a, b, 8), (c, d, 8)])
    g.place(0, 0, 0)
    g.rod('brass', prev, (1280, 14, 44), 3.6, 6, False)
    return g.mesh()


def restock(pos, normal, uv, faces, stock):
    # The placement checks locate the samovar and candy jar by triangle range.
    # Reuse the till and shelf ranges first, appending only the surplus faces.
    xyz, norms, tex, new = stock
    assert len(pos)+len(xyz) < 65536
    new = new + len(pos)
    assert faces[2598:5867].min() == 5048 and faces[2598:5867].max() == 11134
    faces[:800] = new[:800]
    split = 800 + (5867-2598)
    faces[2598:5867] = new[800:split]
    faces = np.vstack((faces, new[split:]))
    used, ix = np.unique(faces, return_inverse=True)
    return (np.vstack((pos, xyz))[used], np.vstack((normal, norms))[used],
            np.vstack((uv, tex))[used], ix.reshape(-1, 3).astype('<u2'))


def lantern():
    # Hook, arched handle, vented cap and amber panes all share the swing pivot.
    g = Goods()
    arch = [(-67, -198, 0), (-79, -131, 0), (-58, -87, 0), (-27, -66, 0),
            (0, -61, 0), (27, -66, 0), (58, -87, 0), (79, -131, 0), (67, -198, 0)]
    for a, b in zip(arch, arch[1:]):
        g.rod('brass', a, b, 5, 6, False)
    g.rod('brass', (0, -61, 0), (0, -125, 0), 6, 6, False)
    g.turned(0, -400, 0, [(0, 57), (9, 64), (18, 64), (33, 53), (43, 61),
                          (52, 61), (61, 48), (186, 48), (195, 68), (204, 68),
                          (239, 38), (264, 35), (268, 47), (284, 34), (289, 13)],
             ['brass', 'ink', 'wine', 'red', 'gold', 'ink', 'cream', 'brass', 'gold',
              'wine', 'ink', 'brass', 'red', 'gold'], 8)
    for angle in (np.arange(8)+.5)*tau/8:
        x, z = 49*sin(angle), 49*cos(angle)
        g.rod('brass', (x, -349, z), (x, -208, z), 4.5, 4, False)
        g.box('gold', x*.7, -149, z*.7, 6, 14, 6)
    for s in (-1, 1):
        g.rod('ink', (s*45, -198, 0), (s*72, -198, 0), 13, 8)
    g.star('brass', 0, -275, 46, 20)
    return g.mesh()
