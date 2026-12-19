"""Bake the stage's matching PA, lights and gilt fittings. Requires NumPy and Pillow.

Dimensions in the hall's local metres (+Y up, +Z upstage). Each piece has one
material and all the pieces sample the same page. The ten cabinets instance one
mesh. No change to the venue GLB, physics, lights or audio channel positions.
"""
import io
import json
import struct
from math import cos, sin, pi, tau
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from hall_finishes import grain, grid, lozenge, star

OUT = Path(__file__).resolve().parents[1] / 'Mod/StageProps/CabaretPA.glb'
W, H = 1536, 1024
tiles = {}
page = Image.new('RGB', (W, H), '#191520')


def tile(name, x, y, img):
    w, h = img.size
    page.paste(img, (x, y))
    tiles[name] = (x + 3, y + 3, w - 6, h - 6)


def shade(img, weight):
    return Image.fromarray(np.clip(np.array(img)*weight[..., None], 0, 255).astype('uint8'))


def atlas():
    gold, pale, dark = '#cd873d', '#ffdf8c', '#793518'
    x, y = grid(320, 960)
    timber = 1 + grain(y.T, x.T*6).T
    tile('walnut', 0, 0, shade(Image.new('RGB', (320, 960), '#723931'), timber))
    panel = Image.new('RGB', (320, 960), '#67372b')
    d = ImageDraw.Draw(panel)
    for i, col in [(19, dark), (23, gold), (27, '#1c2828'), (34, '#d89050'), (38, '#133232')]:
        d.rounded_rectangle((i, i, 319-i, 959-i), 22, fill=col)
    for a in range(-3, 6):
        for b in range(3, 22):
            u, v = 160+a*64+(b%2)*32, b*48
            if 57 < u < 263:
                lozenge(d, u, v, 18, 30, '#224444')
                lozenge(d, u, v, 16, 27, '#183334')
    for sign in (-1, 1):
        def point(a, b):
            return 160+a, 480+sign*b
        for i in range(-4, 5):
            d.line([point(i*5, 74), point(i*24, 330-abs(i)*13)], gold, 3)
            lozenge(d, *point(i*24, 338-abs(i)*13), 6, 14, pale)
        for k in range(3):
            d.line([point(-104, 315+k*15), point(0, 390+k*15), point(104, 315+k*15)], gold, 5)
    for r, col in [(108, dark), (103, pale), (98, gold), (92, '#231628'), (82, '#18605a')]:
        lozenge(d, 160, 480, r, r*1.40, col)
    star(d, 160, 480, 76, pale, gold, 1.35)
    tile('panel', 320, 0, shade(panel, timber*.68+.32))

    # Basket-weave cloth under the horns, and lathed paper cones.
    x, y = grid(512, 512)
    f = ((x+y)*tau*41)
    g = ((x-y)*tau*41)
    weave = .85+.19*np.cos(f)+.18*np.cos(g)+.11*np.cos(.5*f)*np.sin(g)
    tile('cloth', 640, 0, shade(Image.new('RGB', (512, 512), '#263132'), weave))
    x, y = grid(384, 384)
    r = np.hypot(x-.5, y-.5)*2
    a = np.arctan2(y-.5, x-.5)
    weight = (.78+.36*np.cos(a+1.23)+.09*np.sin(r*tau*26)+.037*np.sin(a*64))*(1.34-.68*r)
    tile('cone', 1152, 0, shade(Image.new('RGB', (384, 384), '#46404a'), weight))
    # Fluted, prismatic reflector glass.
    glow = .34+.84*np.maximum(0, 1-r**2)+.13*np.cos(32*a)+.05*np.sin(65*r)
    data = np.clip(glow[..., None]*[243, 144, 44]+(np.maximum(0, 1-r*1.8)**2)[..., None]*[95, 145, 197], 0, 255)
    tile('lens', 1152, 384, Image.fromarray(data.astype('uint8')))
    grille = Image.new('RGB', (512, 384), '#0f2021')
    d = ImageDraw.Draw(grille)
    for i in range(19):
        for j in range(17):
            cx, cy = i*30+(j%2)*15, j*24
            lozenge(d, cx, cy, 12, 21, '#745136')
            lozenge(d, cx, cy, 10, 18, '#261f21')
    tile('lattice', 1024, 512, grille.resize((128, 256)))
    # Directional highlights on the turned bezels, strongest at the rolled edge.
    weight = .77+.20*np.cos(2*a+.8)+.10*np.cos(5*a)+.38*np.exp(-((r-.92)/.028)**2)
    tile('bezel', 640, 512, shade(Image.new('RGB', (384, 384), '#f1b75f'), weight))
    # Wide colour chips leave room for minification on small details.
    for i, (name, col) in enumerate([
        ('gold', '#e4a24f'), ('light', '#ffe099'), ('edge', '#9d5326'),
        ('brass', '#bd7839'), ('black', '#17161f'), ('shadow', '#271826'),
        ('green', '#124342'), ('jade', '#26857b'), ('wine', '#942334'),
        ('ivory', '#ffebb3'), ('iron', '#3b3740'), ('slate', '#263740'),
        ('glint', '#fff8ce'), ('red', '#e6493b'), ('blue', '#183048'),
    ]):
        if i < 5:
            tile(name, i*126, 960, Image.new('RGB', (126, 64), col))
        elif i < 12:
            tile(name, i*128, 896, Image.new('RGB', (128, 128), col))
        else:
            tile(name, 1152+(i-12)*128, 768, Image.new('RGB', (128, 128), col))


def unit(v):
    return v / np.linalg.norm(v)


def vec(x, y, z):
    return np.array((x, y, z), dtype=float)


X, Y, Z = np.eye(3)


class Mesh:
    def __init__(self, name):
        self.name = name
        self.points, self.normals, self.uv, self.faces = [], [], [], []
        self.rot, self.at = np.eye(3), np.zeros(3)

    def place(self, xyz=(0, 0, 0), yaw=0):
        c, s = cos(yaw), sin(yaw)
        self.rot = np.array(((c, 0, s), (0, 1, 0), (-s, 0, c)))
        self.at = np.array(xyz)

    def face(self, pts, tile, normal=None, uv=None):
        pts = np.array(pts)
        n = unit(np.cross(pts[1]-pts[0], pts[2]-pts[0]))
        assert np.all(np.isfinite(n)), (self.name, pts)
        rev = normal is not None and np.dot(n, normal) < 0
        if rev:
            n = -n
        a, b, w, h = tiles[tile]
        i = len(self.points)
        self.points.extend(pts @ self.rot.T + self.at)
        self.normals.extend([self.rot @ n]*len(pts))
        for u, v in (uv if uv is not None else [(0.5, 0.5)]*len(pts)):
            self.uv.append(((a+u*w)/W, (b+v*h)/H))
        for k in range(1, len(pts)-1):
            self.faces.append((i, i+k+1, i+k) if rev else (i, i+k, i+k+1))

    def box(self, centre, size, col, side=None, front=None):
        c = np.array(centre)
        half = np.array(size)/2
        for n, u, v, which in [(Z, X, Y, 2), (X, Z, Y, 0), (Y, X, Z, 1)]:
            for sign in (-1, 1):
                mat = side if side and which == 0 else front if front and which == 2 and sign < 0 else col
                self.face([c+half*(n*sign+u*i+v*j) for i, j in [(-1, 1), (1, 1), (1, -1), (-1, -1)]],
                          mat, n*sign, [(0, 0), (1, 0), (1, 1), (0, 1)])

    def rod(self, start, end, radius, col, count=6, end_radius=None):
        a, b = np.array(start), np.array(end)
        axis = unit(b-a)
        u = unit(np.cross(axis, Z if abs(axis[2]) < .92 else Y))
        v = np.cross(axis, u)
        for i in range(count):
            t, s = tau*i/count, tau*(i+1)/count
            d, e = u*cos(t)+v*sin(t), u*cos(s)+v*sin(s)
            r = radius if end_radius is None else end_radius
            self.face([a+radius*d, a+radius*e, b+r*e, b+r*d], col, d+e)

    def ring(self, xyz, profile, count=32, up=False):
        # Profile ordered from outside to centre. Depth increases toward the listener.
        centre = np.array(xyz)
        v, axis = (Z, Y) if up else (Y, -Z)
        def point(i):
            t = tau*i/count
            return X*cos(t)+v*sin(t)
        for (r0, z0, _), (r1, z1, mat) in zip(profile, profile[1:]):
            for i in range(count):
                a, b = point(i), point(i+1)
                p = [centre+r0*a+axis*z0, centre+r0*b+axis*z0, centre+r1*b+axis*z1]
                if r1 > 0:
                    p.append(centre+r1*a+axis*z1)
                n = (r0-r1)*axis + (z1-z0)*(a+b)/2
                uv = None
                if mat in ('cone', 'lens', 'cloth', 'lattice', 'bezel'):
                    scale = profile[0][0]*2
                    uv = [(.5+np.dot(q-centre, X)/scale, .5-np.dot(q-centre, v)/scale) for q in p]
                self.face(p, mat, n, uv)

    def jewel(self, centre, radius, depth, points=8, light='light', dim='brass', aspect=1):
        p = np.array(centre)
        def ray(i):
            scale = 1 if i%4 == 0 else .70 if i%2 == 0 else .35
            a = pi*i/points
            return p + radius*scale*vec(cos(a), sin(a)*aspect, 0)
        for i in range(points*2):
            self.face([p-Z*depth, ray(i), ray(i+1)], light if i%2 else dim, -Z)

    def frame(self, x, y, z, w, h, line, col, depth=.008):
        for side in (-1, 1):
            self.box((x+side*(w-line)/2, y, z), (line, h, depth), col)
            self.box((x, y+side*(h-line)/2, z), (w-2*line, line, depth), col)


def driver(m, y, z, r, small=False):
    # Turned stepped brass lip, rubber surround, recessed paper cone, centre dome.
    def spin(rows, steps):
        m.ring((0, y, z), [(a*r, b*r, c) for a, b, c in rows], steps)
    n = 24 if small else 36
    spin([(1, 0, None), (.982, .068, 'edge'), (.951, .084, 'light'),
          (.89, .084, 'bezel'), (.87, .048, 'edge'), (.85, .044, 'black'),
          (.812, .066, 'iron'), (.796, .066, 'slate'), (.753, .039, 'black'),
          (.74, .028, 'iron'), (.32, .012, 'cone'), (.295, .026, 'edge'),
          (.264, .029, 'gold'), (.237, .056, 'brass'), (.15, .09, 'bezel'),
          (0, .10, 'gold')], n)
    for i in range(6 if small else 8):
        a = (i+.5)*tau/(6 if small else 8)
        m.ring((.923*r*cos(a), y+.923*r*sin(a), z-.085*r), [(.025*r, 0, None), (0, 0, 'shadow')], 6)
    if not small:
        m.jewel((0, y, z-.101*r), r*.162, .003, light='brass', dim='edge')


def speaker(sub=False):
    m = Mesh('Subwoofer' if sub else 'Speaker')
    w, h, d, z = (.56, .52, .50, .02) if sub else (.464, 1.45, .462, 0)
    front = z-d/2+.031
    # The original footprint includes the front trim and the four short feet.
    m.box((0, (h+.032)/2, z+.016), (w-.012, h-.048, d-.034), 'walnut', 'walnut' if sub else 'panel', 'cloth')
    for sign in (-1, 1):
        for back in (-1, 1):
            m.box((sign*(w*.5-.048), .016, z+back*(d*.5-.066)), (.061, .032, .06), 'black')
        for a, b in ((.034, 1), (h-.013, -1)):
            m.box((0, a, z+.014), (w, .026, d-.032), 'shadow')
            m.box((0, a+b*.017, z+.014), (w, .009, d-.034), 'gold')
        m.box((sign*(w*.5-.021), h/2+.009, front-.002), (.035, h-.08, .03), 'green')
        m.box((sign*(w*.5-.023), h/2+.009, front-.019), (.009, h-.09, .006), 'gold')
        for y in (.085, h-.065):
            m.ring((sign*(w*.5-.023), y, front-.022), [(.012, 0, None), (.008, .005, 'light'), (0, .006, 'edge')], 8)
    m.frame(0, h/2+.008, front-.005, w-.075, h-.10, .008, 'brass')
    if sub:
        driver(m, .268, front-.002, .199)
        for side in (-1, 1):
            for a in (.109, .425):
                m.jewel((side*.185, a, front-.011), .032, .009)
    else:
        driver(m, .404, front-.002, .168)
        driver(m, .811, front-.002, .168)
        driver(m, 1.196, front-.002, .101, True)
        # Horizontal port, fluted brass grille and the badge below the horn.
        m.box((0, .151, front-.004), (.322, .115, .009), 'black', front='lattice')
        m.frame(0, .151, front-.010, .335, .119, .008, 'edge')
        for i in range(-4, 5):
            m.box((.033*i, .151, front-.012), (.008, .087, .008), 'brass')
        for sign in (-1, 1):
            for i in range(3):
                x = sign*(.121+i*.019)
                m.box((x, 1.196, front-.008), (.008, .104+.046*i, .012), 'gold')
            for y in (.613, 1.039, 1.343):
                m.rod((sign*.038, y, front-.008), (sign*.137, y, front-.008), .0035, 'gold', 5)
        for y in (.613, 1.343):
            m.jewel((0, y, front-.012), .028, .008)
        m.jewel((0, 1.039, front-.012), .046, .012)
        # Recessed rear connector plate, visible from the stage.
        m.box((0, .32, .230), (.191, .216, .002), 'shadow')
        m.frame(0, .32, .231, .194, .213, .008, 'brass', .003)
        for i in range(5):
            m.box((0, 1.14+i*.028, .230), (.24, .014, .003), 'black')
        for i in (-1, 1):
            m.rod((i*.042, .316, .231), (i*.042, .316, .242), .021, 'brass', 12)
            m.box((i*.042, .316, .244), (.041, .041, .005), 'red' if i > 0 else 'iron')
    return m


def lamp(m, x, y, z, r, n=20):
    m.ring((x, y, z), [(r, 0, None), (.94*r, .006, 'edge'), (.84*r, .007, 'light'),
                       (.77*r, .002, 'shadow'), (.53*r, .008, 'lens'), (0, .010, 'lens')], n)


def lights():
    # The original rig still positions and drives the light, beam and pool.
    m = Mesh('Stage lamps')
    for i in range(-4, 5):
        x = int(np.sign(i))*(0, .66, 1.32, 2.4, 3.2)[abs(i)]
        edge = 3.56+.035*x*x if abs(x) < 2 else 3.70+.39*(abs(x)-2) if abs(x) < 3 else 4.09+.32*(abs(x)-3)
        m.place((x, .47, edge+.12), np.arctan(.07*x))
        m.box((0, .014, 0), (.27, .026, .118), 'edge')
        m.box((0, .063, 0), (.254, .082, .104), 'green', front='black')
        m.frame(0, .064, -.054, .256, .084, .007, 'gold')
        m.box((0, .107, 0), (.259, .01, .115), 'brass')
        for j in range(-1, 2):
            lamp(m, j*.076, .063, -.054, .034, 12)
    for side in (-1, 1):
        m.place((4.26*side, 2.12, 4.15))
        m.box((0, -.164, .024), (.348, .026, .168), 'green')
        m.box((0, -.153, .02), (.37, .013, .169), 'gold')
        m.box((0, -.138, .02), (.30, .027, .115), 'black')
        m.box((0, 0, 0), (.523, .24, .14), 'green', front='lattice')
        m.frame(0, 0, -.070, .532, .249, .012, 'gold')
        m.frame(0, 0, .070, .532, .249, .012, 'brass')
        for sign in (-1, 1):
            lamp(m, sign*.13, 0, -.071, .105)
            for j in range(4):
                m.box((sign*.264, (j-1.5)*.041, 0), (.009, .012, .105), 'gold')
            m.box((0, sign*.127, 0), (.53, .014, .154), 'edge')
        m.jewel((0, 0, -.078), .028, .006, aspect=2)
    return m


def stand():
    m = Mesh('Microphone stand')
    m.ring((0, 0, 0), [(.16, 0, None), (.16, .012, 'black'), (.157, .022, 'gold'),
                       (.148, .026, 'brass'), (.142, .028, 'light'), (.135, .034, 'green'),
                       (.119, .04, 'green'), (.115, .042, 'gold'), (.067, .044, 'green'),
                       (.055, .049, 'brass'), (.048, .058, 'gold'), (.039, .077, 'green'),
                       (.031, .087, 'light'), (.028, .112, 'edge'), (0, .113, 'gold')], 32, True)
    m.rod(Y*.091, Y*1.20, .013, 'green', 12)
    for start, stop, r, col in [(.105, .14, .023, 'brass'), (.14, .15, .024, 'light'),
                                (.15, .69, .017, 'gold'), (.69, .75, .022, 'black'),
                                (.69, .7, .023, 'light'), (.74, .75, .023, 'gold'),
                                (1.154, 1.192, .018, 'gold'), (1.19, 1.21, .022, 'edge')]:
        m.rod(Y*start, Y*stop, r, col, 12)
    return m


def arch():
    m = Mesh('Proscenium trim')
    # Mirror the fluted columns, ribbons and tassels. The screen is 6.6 m
    # across. Keep all new hanging details beyond its sides and above the cloth.
    for s in (-1, 1):
        x = s*3.90
        for y in (.78, 4.22):
            m.box((x, y, 6.38), (.43, .23, .067), 'green')
            m.frame(x, y, 6.342, .432, .235, .015, 'gold')
            m.jewel((x, y, 6.334), .098, .026)
            for j in (-1, 1):
                m.jewel((x+j*.145, y, 6.334), .029, .014)
        for y in (.46, .627, 4.34, 4.5):
            m.box((x, y, 6.368), (.55 if y in (.46, 4.5) else .48, .028, .027), 'gold')
        for j in range(-1, 2):
            m.rod((x+j*.115, .89, 6.40), (x+j*.115, 4.1, 6.40), .012, 'gold', 6)
        # The heavy drapes gather under a star brooch and a doubled gold cord.
        x = s*3.48
        m.ring((x, 2.08, 6.53), [(.135, 0, None), (.127, .018, 'gold'),
               (.120, .025, 'light'), (.105, .019, 'brass'), (0, .02, 'green')], 24)
        m.jewel((x, 2.08, 6.503), .105, .025)
        for j in (0, 1):
            a = x+s*(.04+.086*j)
            b = 1.75-.117*j
            m.rod((x, 2.04, 6.51), (a, b, 6.45), .009, 'light')
            m.rod((a, b+.035, 6.45), (a, b-.045, 6.45), .034, 'brass', 10)
            m.rod((a, b-.03, 6.45), (a, b-.17, 6.45), .026, 'gold', 12, .062)
            m.rod((a, b-.135, 6.45), (a, b-.153, 6.45), .061, 'edge', 12)
    # A narrow enamelled fan set inside the existing open arch.
    for i in range(48):
        def band(a, outer):
            w, h = (3.94, 1.188) if outer else (3.72, .96)
            return (w*cos(a), 4.47+h*sin(a), 6.51)
        a, b = i*pi/48, (i+1)*pi/48
        p, q = band(a, True), band(b, True)
        r, u = band(a, False), band(b, False)
        m.face([p, q, u, r], 'green' if i%2 else 'slate', -Z)
        m.rod(r, u, .016, 'gold')
        if i%2 == 0:
            x, y, z = band(a, False)
            m.jewel((x, y+.098, z-.045), .045, .014)
    # Fine filigree above each scallop, following the stationary red swags.
    for c in range(3):
        prev = None
        for i in range(33):
            t = i/32
            x = -3.65+(c+t)*2.43
            y = 4.32-.42*sin(t*pi)
            p = (x, y+.046, 6.54)
            if prev:
                m.rod(prev, p, .011, 'gold', 5)
            if i%4 == 2:
                m.jewel((x, y-.022, 6.525), .042, .012, aspect=1.15)
            prev = p
    # A dark mounting and sunburst bezel behind the original dimmable star.
    m.ring((0, 4.52, 6.52), [(.416, 0, None), (.402, .045, 'light'),
           (.388, .052, 'brass'), (.377, .059, 'gold'), (.368, .052, 'edge'),
           (.347, .046, 'green'), (0, .05, 'blue')], 48)
    for i in range(16):
        a = (i+.5)*tau/16
        m.jewel((.326*cos(a), 4.52+.326*sin(a), 6.455), .022, .009)
    # Brass sockets for the 23 existing bulbs in the lower curved riser.
    for i in range(1, 24):
        a = pi+i*pi/24
        x, z = 3.93*cos(a), 4.006+1.055*sin(a)
        m.place((x, .088, z+.011), np.arctan2(-1.055*cos(a), -3.93*sin(a)))
        m.ring((0, 0, 0), [(.052, 0, None), (.045, .009, 'gold'),
               (.039, .012, 'light'), (.032, .010, 'edge')], 12)
    return m


def write_glb(meshes):
    data = bytearray()
    doc = dict(asset=dict(version='2.0', generator='Starlight Cabaret stage_finishes.py'),
               buffers=[], bufferViews=[], accessors=[], nodes=[], meshes=[],
               materials=[dict(name='Cabaret enamel', pbrMetallicRoughness=dict(
                   baseColorTexture=dict(index=0), metallicFactor=.19, roughnessFactor=.59))],
               textures=[dict(source=0)], scene=0, scenes=[dict(nodes=list(range(len(meshes))))])

    def view(blob):
        doc['bufferViews'].append(dict(buffer=0, byteOffset=len(data), byteLength=len(blob)))
        data.extend(blob)
        data.extend(bytes(-len(data) % 4))
        return len(doc['bufferViews'])-1

    def accessor(values, kind, index=False):
        values = np.asarray(values, dtype='<u2' if index else '<f4')
        assert np.all(np.isfinite(values))
        info = dict(bufferView=view(values.tobytes()), componentType=5123 if index else 5126,
                    type=kind, count=len(values))
        if kind == 'VEC3':
            info.update(min=values.min(axis=0).tolist(), max=values.max(axis=0).tolist())
        doc['accessors'].append(info)
        return len(doc['accessors'])-1

    buf = io.BytesIO()
    page.save(buf, format='PNG', optimize=True)
    doc['images'] = [dict(mimeType='image/png', bufferView=view(buf.getvalue()))]
    for i, m in enumerate(meshes):
        assert len(m.points) < 65536
        points, normals, faces = np.array(m.points), np.array(m.normals), np.array(m.faces)
        tri = points[faces]
        cross = np.cross(tri[:, 1]-tri[:, 0], tri[:, 2]-tri[:, 0])
        assert np.all((cross*normals[faces[:, 0]]).sum(axis=1) > 1e-10), m.name
        attr = dict(POSITION=accessor(points*[1, 1, -1], 'VEC3'),
                    NORMAL=accessor(normals*[1, 1, -1], 'VEC3'),
                    TEXCOORD_0=accessor(m.uv, 'VEC2'))
        prim = dict(attributes=attr, material=0, indices=accessor(faces[:, ::-1].flatten(), 'SCALAR', True))
        doc['meshes'].append(dict(name=m.name, primitives=[prim]))
        doc['nodes'].append(dict(name=m.name, mesh=i))
        print(m.name, len(m.faces), 'triangles', points.min(axis=0).round(3), points.max(axis=0).round(3))
    doc['buffers'].append(dict(byteLength=len(data)))
    js = json.dumps(doc, separators=(',', ':')).encode()
    js += b' '*(-len(js) % 4)
    OUT.write_bytes(struct.pack('<4sIIII', b'glTF', 2, 28+len(js)+len(data), len(js), 0x4e4f534a)
                    + js + struct.pack('<II', len(data), 0x4e4942) + data)


if __name__ == '__main__':
    atlas()
    write_glb([speaker(), speaker(True), lights(), stand(), arch()])
