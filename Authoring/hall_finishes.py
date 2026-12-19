"""Bake the hall's surface finishes from the static cabaret map. Requires Pillow and NumPy."""
from math import cos, sin, pi, tau
from pathlib import Path
from random import Random

import numpy as np
from PIL import Image, ImageDraw
from meshio_cabaret import accessor, read_glb

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Mod/FestiveSurfaces'


def save(name, pixels):
    image = Image.fromarray(np.clip(pixels, 0, 255).astype('uint8'))
    image.save(OUT / f'hall_{name}.png', optimize=True)


def grid(w, h):
    y, x = np.mgrid[:h, :w].astype('f')
    return (x + .5) / w, (y + .5) / h


def noise(x, scale_x, scale_y, seed):
    """Low-frequency variation without changing the scale of the surface details."""
    field = np.random.default_rng(seed).normal(size=(scale_y, scale_x)).astype('f')
    return np.asarray(Image.fromarray(field).resize(x.shape[::-1], Image.Resampling.BICUBIC))


def star(d, x, y, r, light, shade, aspect=1):
    # Eight points with a folded gold leaf on one side of each ray.
    def point(a, length):
        return x + cos(a) * length, y + aspect * sin(a) * length
    for i in range(8):
        a = i * pi / 4
        tip = point(a, r * (.62 if i % 2 else 1))
        for sign, fill in ((1, light), (-1, shade)):
            d.polygon([(x, y), tip, point(a + sign*pi/8, .24*r)], fill)


def lozenge(d, x, y, w, h, colour):
    d.polygon([(x-w, y), (x, y-h), (x+w, y), (x, y+h)], colour)


def velvet():
    w, h = 1536, 800
    x, y = grid(w, h)
    img = Image.new('RGB', (w, h), '#a21b38')
    d = ImageDraw.Draw(img)
    # Tone-on-tone lattice, then two embroidered hems.
    for i in range(-1, 11):
        for j in range(7):
            a, b = i*153.6 + 76.8*(j % 2), j*144
            lozenge(d, a, b, 76, 140, '#ad223b')
            lozenge(d, a, b, 67, 130, '#a11a34')
            star(d, a, b, 29, '#b52c41', '#a8213c', 1.5)
    for row, width, c in [(751, 48, '#69142d'), (724, 4, '#ecac51'),
                          (733, 2, '#f6cb7e'), (773, 5, '#d58b40'), (784, 2, '#e7ab51')]:
        d.line((0, row, w, row), c, width)
    for i in range(40):
        a = (i+.5)*w/40
        lozenge(d, a, 752, 18, 14, '#bd6035')
        lozenge(d, a, 752, 10, 9, '#fad482')

    # The centre seam parts at the microphone. The garlands turn up at both
    # ends of each half so the two panels still read separately when open.
    rng = Random(869)
    for sign in (-1, 1):
        def u(t):
            return w/2 + sign*t
        for rise, sag, width in [(45, 135, 2), (70, 157, 4), (82, 157, 1)]:
            d.line([(u(i), rise + sag*sin(pi*i/680)) for i in range(681)], '#ffbd65', width)
        for i in range(0, 681, 17):
            v = 70 + 157*sin(pi*i/680)
            lozenge(d, u(i), v, 4, 5, '#ffedac')
        for i, drop, size in [(68, 102, 18), (136, 64, 9), (204, 100, 15), (272, 126, 11),
                              (340, 170, 39), (408, 126, 11), (476, 100, 15), (544, 64, 9)]:
            v = 70 + 157*sin(pi*i/680)
            d.line((u(i), v, u(i), v+drop), '#d8914c', 2)
            lozenge(d, u(i), v+drop*.53, 5, 12, '#ffe199')
            lozenge(d, u(i), v+drop, size*1.2, size*1.67, '#dc8e3d')
            lozenge(d, u(i), v+drop, size*1.08, size*1.51, '#7d1630')
            star(d, u(i), v+drop, size, '#fff1ae', '#ffa547', 1.36)
        for i in range(74):
            a, b = rng.uniform(36, 578), rng.uniform(290, 696)
            if abs(a-340) < 60 and b < 476 or a < 155 and b < 410:
                continue
            r = rng.choice([2, 3, 4, 6, 9])
            lozenge(d, u(a), b, r*.68, r, '#f1a362')
    for radius, colour in [(108, '#f7af50'), (103, '#801831'), (88, '#d88037'), (84, '#8c1830')]:
        lozenge(d, 768, 245, radius, radius*1.38, colour)
    star(d, 768, 245, 79, '#fff0b4', '#f6a339', 1.35)
    # Follow the twenty physical pleats, shading the troughs, hem and head.
    folds = .84 + .18*np.cos(tau*20*x)
    wash = np.exp(-((np.abs(x-.5)-.29)/.145)**2 - ((y-.91)/.59)**2)
    weight = folds*(.75 + .55*wash - .28*np.exp(-((y-.04)/.14)**2))
    weight += .022*noise(x, w, 46, 1) + .015*np.sin(x*w*2.4)
    save('velvet', np.asarray(img)*weight[..., None])


def runner():
    # Seven full repeats from the entrance to the first step.
    w, h = 512, 800
    x, y = grid(w, h)
    img = Image.new('RGB', (w, h), '#8a1330')
    d = ImageDraw.Draw(img)
    for a in (0, w):
        for width, colour in [(178, '#e2a044'), (169, '#490f26'), (96, '#d99342'),
                              (81, '#63112c'), (38, '#d59753'), (26, '#4c1321')]:
            d.line((a, 0, a, h), colour, width)
        b = 65 if a == 0 else w-65
        for i in range(25):
            lozenge(d, b, i*32+16, 10, 14, '#e9ac58')
    for b in (0, 400, 800):
        for r, c in [(164, '#b34e3d'), (156, '#62112a'), (145, '#bc6c43'),
                     (141, '#73112c'), (105, '#921534')]:
            lozenge(d, 256, b, r, r*1.14, c)
        if b == 400:
            for radius, c in [(85, '#580e23'), (78, '#ce8e49'), (73, '#74152d')]:
                d.ellipse((256-radius, b-radius, 256+radius, b+radius), c)
            star(d, 256, b, 96, '#f5c26f', '#bd7643', 1.26)
            lozenge(d, 256, b, 14, 20, '#74152d')
        else:
            star(d, 256, b, 75, '#bd4536', '#ac313a', 1.46)
    for a in (133, 379):
        for b in (200, 600):
            star(d, a, b, 29, '#e2a656', '#bd6242', 1.6)
    grain = 1 + .043*np.sin(2.4*w*x)*np.cos(pi*h*y/2) + .04*noise(x, w, h, 3)
    save('runner', np.asarray(img)*grain[..., None])


def grain(x, y):
    # Quarter-sawn walnut with long alternating bands of heartwood.
    t = y + .24*np.cos(3*x+1) + .12*np.sin(7*x+y) + .22*noise(x, 6, 19, 42)
    return .08*np.sin(t*4) + .035*np.sin(t*19) + .046*noise(x, 16, 220, 43)


def table():
    size = 768
    x, y = grid(size, size)
    x, y = 2*x-1, 2*y-1
    r, a = np.hypot(x, y), np.arctan2(y, x)
    # Bookmatched veneer and a pair of brass bands, inside the bevel.
    sector = abs((a + pi/12) % (pi/6) - pi/12)
    wood = grain(r, 25*r*np.sin(sector+.55))
    rgb = np.full((size, size, 3), (121, 59, 34), dtype="uint8")
    for radius, colour in [(.96, (75, 32, 23)), (.928, (229, 159, 73)), (.905, (31, 66, 60)),
                           (.832, (216, 143, 57)), (.822, (88, 40, 23)), (.81, (218, 135, 54)),
                           (.803, (123, 63, 35)), (.43, (229, 153, 65)), (.418, (85, 35, 22)),
                           (.398, (174, 100, 48)), (.38, (45, 74, 59)), (.286, (222, 148, 65)),
                           (.266, (80, 44, 30))]:
        rgb[r < radius] = colour
    img = Image.fromarray(rgb)
    d = ImageDraw.Draw(img)
    c = size/2
    for i in range(48):
        u = tau*i/48
        star(d, c+c*.868*cos(u), c+c*.868*sin(u), 15 if i%4 == 0 else 5, '#ffe3a0', '#d28a43')
    star(d, c, c, c*.482, '#f3c279', '#af6032')
    star(d, c, c, c*.394, '#944724', '#733620')
    # Ground the chamberstick in its marquetry socket.
    light = 1 + wood*.86 - .42*np.exp(-(r/.26)**4)
    save('table', np.asarray(img)*light[..., None])


def deck():
    w, h = 1536, 896
    u, v = grid(w, h)
    x, z = (u-.5)*8, 7.4-4.5*v
    plank = (x/.49) % 1
    # The planks run into the stage. Run the noise along the planks, too.
    shade = 1 + grain(z.T, x.T*8).T + .055*np.sin(np.floor(x/.49)*7.7)
    shade -= .29*np.exp(-(np.minimum(plank, 1-plank)/.017)**2)
    shade -= .27*np.clip((z-6)/.94, 0, 1)
    rgb = shade[..., None]*np.array([134, 75, 44])
    # Follow each of the three actual polygonal noses, including the straight ends.
    for width, front in [(3.92, 4.02), (3.76, 4.32), (3.58, 4.61)]:
        angles = np.linspace(0, pi, 19)
        lip = np.interp(-x, width*np.cos(angles)[::-1], front-1.05*np.sin(angles)[::-1])
        edge = np.minimum(z-lip, width-abs(x))
        for offset, thickness, tint in [(.041, .035, [77, 32, 20]), (.04, .012, [218, 143, 68]),
                                        (.086, .005, [185, 103, 47])]:
            rgb[abs(edge-offset) < thickness] = tint
    # An eight-point marquetry compass under the microphone. Leave the
    # socket and its cable on dark wood. This stays part of the deck texture.
    image = Image.fromarray(np.clip(rgb, 0, 255).astype('uint8'))
    d = ImageDraw.Draw(image)
    cx, cy = w/2, (7.4-4.95)*h/4.5
    def point(a, r):
        return cx+.89*r*cos(a)*w/8, cy+.89*r*sin(a)*h/4.5
    def disk(r, colour):
        d.ellipse([point(pi, r)[0], point(-pi/2, r)[1],
                   point(0, r)[0], point(pi/2, r)[1]], colour)
    for r, col in [(1.12, '#482320'), (1.104, '#dc9b4b'), (1.088, '#542521'),
                   (1.045, '#bb7e39'), (1.022, '#243030'), (.920, '#bb803e'),
                   (.906, '#572922'), (.885, '#7c3925')]:
        disk(r, col)
    for i in range(16):
        a = tau*i/16
        d.polygon([(cx, cy), point(a, .883), point(a+pi/16, .883), point(a+pi/8, .883)],
                  '#472527' if i%2 else '#602c23')
    for i in range(32):
        a = tau*i/32
        d.polygon([point(a, .934), point(a+.066, .971), point(a, 1.006), point(a-.066, .971)],
                  '#e1ad54' if i%2==0 else '#8c5031')
        if i%2:
            d.line([point(a, .26), point(a, .857)], '#bb7634', 3)
            lozenge(d, *point(a, .855), 4, 5, '#ffc867')
    for i in range(8):
        a = tau*i/8
        for sign, col in [(-1, '#df9c4c'), (1, '#8f4c26')]:
            d.polygon([point(a, 0), point(a, .871 if i%2==0 else .714),
                       point(a+sign*pi/8, .366)], col)
    for r, col in [(.255, '#372223'), (.245, '#de9947'), (.227, '#183031'), (.192, '#361f20')]:
        disk(r, col)
    # Restrained shading against the booth and the shadows under the footlights.
    weight = 1+.45*(shade-1)
    for i in range(-4, 5):
        a = (0, .66, 1.32, 2.4, 3.2)[abs(i)]
        b = 3.56+.035*a*a if a < 2 else 3.70+.39*(a-2) if a < 3 else 4.09+.32*(a-3)
        weight -= .58*np.exp(-(((x-np.sign(i)*a)/.19)**2+((z-b-.12)/.105)**2))
    for a in (-1.6, 1.6):
        weight -= .49*np.exp(-(((x-a)/.122)**2+((z-3.95)/.123)**2))
    rgb = np.asarray(image)*weight[..., None]
    # Dedicated strip below the step UVs for the three vertical faces.
    band = np.zeros((64, w, 3))
    band[:] = [85, 38, 26]
    band[7:11] = [228, 151, 63]
    band[16:18] = [183, 112, 49]
    band[20:55] = [43, 48, 44]
    band[55:58] = [150, 86, 37]
    face = Image.fromarray(band.astype('uint8'))
    d = ImageDraw.Draw(face)
    for i in range(33):
        a = w*i/32
        d.line((a-24, 39, a+24, 39), '#b07b41', 2)
        lozenge(d, a, 39, 18, 14, '#d28b43')
        lozenge(d, a, 39, 13, 10, '#253030')
        lozenge(d, a, 39, 5, 6, '#f3c66e')
    save('deck', np.vstack((rgb, np.asarray(face))))


def floor():
    doc, data = read_glb(ROOT/'Map/StarlightCabaret.glb')
    nodes = doc['nodes']
    chairs = [n for n in nodes if n['name'].startswith('Seat ')]
    tables = [n for n in nodes if n['name'].startswith('Table ') and 'mesh' in n]
    assert len(chairs) == 30 and len(tables) == 12
    chair = doc['meshes'][chairs[0]['mesh']]['primitives'][0]
    vertices = np.array(accessor(doc, data, chair['attributes']['POSITION']))
    feet = vertices[vertices[:, 1] < .025][:, [0, 2]]
    pads = [feet[(feet[:, 0]*sx > 0) & (feet[:, 1]*sz > 0)].mean(axis=0)
            for sx in (-1, 1) for sz in (-1, 1)]
    size = 1024
    u, v = grid(size, size)
    x, z = (u-.5)*15, (.5-v)*15
    shade = 1 + .046*noise(x, 60, 64, 41) + .026*noise(x, 342, 331, 47)
    shade -= .42*np.exp(-((np.maximum(abs(x), abs(z))-7.35)/.36)**2)
    # Soft contact on the stone only. Read the actual shared mesh and transforms
    # so the baked shadows turn with the chairs, including their offset feet.
    def contact(a, b, radius, density, power=1):
        def span(center):
            lo = (center - 2*radius)/15 + .5
            hi = (center + 2*radius)/15 + .5
            return slice(max(0, int(lo*size)), int(hi*size))
        s = span(-b), span(a)
        f = ((x[s]-a)**2 + (z[s]-b)**2) / radius**2
        shade[s] *= 1 - density*np.exp(-f**power)
    for seat in chairs:
        a, _, b = seat['translation']
        _, q, _, w = seat['rotation']
        contact(a, -b, .41, .49)
        for dx, dz in pads:
            contact(a+(1-2*q*q)*dx+2*w*q*dz, -b+2*w*q*dx-(1-2*q*q)*dz, .062, .66)
    for table_node in tables:
        a, _, b = table_node['translation']
        contact(a, -b, .84, .42)
        contact(a, -b, .47, .76, 4)
    contact(5.25, 5.65, 1.42, .7)
    # Ground stacks on either side of the stage, aligned to StagePA.Hall.
    for a in (-4.26, 4.26):
        contact(a, 4.24, .52, .51)
        for sx in (-1, 1):
            for sz in (-1, 1):
                contact(a+sx*.232, 4.24+sz*.184, .073, .78)
    save('stone', shade*214)


def window_trim():
    # Narrow repeating velvet with the same gold hem as the moving drape.
    w, h = 128, 1024
    x, y = grid(w, h)
    img = Image.new('RGB', (w, h), '#8b1930')
    d = ImageDraw.Draw(img)
    for b in range(0, h+1, 128):
        lozenge(d, 64, b, 60, 98, '#9c253a')
        lozenge(d, 64, b, 52, 90, '#84162c')
        star(d, 64, b, 26, '#ae3041', '#982034', 1.4)
    for b in (47, 977):
        for width, colour in [(48, '#461326'), (38, '#df9953'), (31, '#76162a')]:
            d.line((0, b, w, b), colour, width)
        for a in range(16, w, 32):
            lozenge(d, a, b, 12, 10, '#e9ac57')
    weight = .83 + .18*np.cos(x*tau*3) - .22*np.exp(-((y-.56)/.10)**2)
    save('drape', np.asarray(img)*weight[..., None])

    # Raised walnut panels under the sill. Quarter-round fillet, recessed field.
    w, h = 384, 256
    x, y = grid(w, h)
    img = Image.new('RGB', (w, h), '#46252a')
    d = ImageDraw.Draw(img)
    for inset, colour in [(24, '#9f5a30'), (28, '#291b21'), (37, '#633526'), (42, '#482124')]:
        d.rounded_rectangle((inset, inset, w-inset, h-inset), 14, colour)
    for b in (14, 239):
        d.line((0, b, w, b), '#c78c4c', 4)
    for c, r in [('#a86136', 60), ('#301c21', 51)]:
        lozenge(d, 192, 128, r, r*.74, c)
    star(d, 192, 128, 34, '#c18448', '#8d4b28')
    save('walnut', np.asarray(img)*(1 + grain(x, y*7))[..., None])


def winter_glass():
    # A mirrored landscape across the five lights on either side of the foyer.
    # Their crossbar falls at row 333. Keep the peaks just below it.
    rng = Random(45)
    w, h = 1240, 640
    x, y = grid(w, h)
    sky = np.array([13, 24, 56]) + (y**1.5)[..., None]*[37, 132, 141]
    img = Image.fromarray(sky.astype('uint8'))
    d = ImageDraw.Draw(img)
    for i in range(11):
        a, b = i*124, 330
        d.line((372, 190, a, b), '#356389', 2)
    for r, c in [(145, '#194064'), (132, '#3f7788'), (129, '#123051'), (90, '#a87c43'),
                 (84, '#1c455d'), (70, '#fbcb76'), (62, '#ffe0a0')]:
        d.ellipse((372-r, 190-r, 372+r, 190+r), c)
    d.ellipse((342, 113, 464, 235), '#1c455d')
    star(d, 401, 167, 29, '#ffecb8', '#f6b759', 1.28)
    for i in range(144):
        a, b = rng.randrange(w), rng.randrange(320)
        if (a-372)**2+(b-190)**2 > 145**2:
            r = rng.choice([2, 2, 3, 4, 6, 12])
            star(d, a, b, r, '#fcda8d', '#8bd4de', 1.27)
    # Leave the centre light quiet behind the wall speaker.
    for a in (124, 868, 1116):
        d.line((a, 46, a, 177), '#c39958', 3)
        lozenge(d, a, 204, 46, 66, '#d2a458')
        lozenge(d, a, 204, 40, 58, '#1c455d')
        star(d, a, 204, 36, '#ffdfa1', '#b5844a', 1.41)

    for row in range(2):
        for a in range(-80, w+160, 165):
            b = rng.randrange(340, 420) + 85*row
            r = rng.randrange(172, 288)
            d.polygon([(a-r, 640), (a, b), (a+r, 640)], ['#4b8298', '#2b5676'][row])
            d.polygon([(a-64, 640), (a, b), (a+r, 640)], ['#234567', '#183953'][row])
            d.polygon([(a-r*.32, b+(640-b)*.32), (a, b), (a+r*.25, b+(640-b)*.25),
                       (a+r*.075, b+26), (a-10, b+80), (a-18, b+48)], '#91c6c9')
    for i in range(3):
        z = 484+i*46
        d.polygon([(a, z+35*sin(a/120+i*2)) for a in range(0, w+1, 20)] + [(w,h),(0,h)],
                  ['#92c6c9', '#407290', '#192e4c'][i])
    for a in (70, 158, 203, 305, 386, 748, 810, 892, 1082, 1150, 1215):
        b = rng.randrange(510, 625)
        length = rng.randrange(62, 224)
        for i in range(4):
            r = length*(.09+.033*i)
            top = b-length*(1-.20*i)
            d.polygon([(a-r, top+length*.39), (a, top), (a+r, top+length*.39),
                       (a, top+length*.31)], '#10243a')
            d.line((a-r, top+length*.39, a, top), '#89bac3', 3)
    for a in range(0, w, 248):
        d.line([(a+22, 320), (a+22, 99), (a+85, 36), (a+163, 36),
                (a+226, 99), (a+226, 320)], '#b58452', 5)
        d.line([(a+22, 350), (a+22, 554), (a+85, 617), (a+163, 617),
                (a+226, 554), (a+226, 350)], '#b58452', 5)
    for b in (20, 316, 350, 617):
        d.line((0, b, w, b), '#e7b870', 4)
    save('landscape', np.asarray(img))

    # Frost feathers along the sill, with just a narrow gilt outline overhead.
    w, h = 320, 820
    x, y = grid(w, h)
    edge = np.minimum(x, 1-x)
    ice = np.maximum(0, y-.77)*4 + .65*np.exp(-15*edge) + .38*np.exp(-13*y)
    frost = np.maximum(ice + noise(x, 60, 90, 15)*.08, 0)
    rgba = np.empty((h, w, 4), dtype='uint8')
    rgba[:, :, :3] = [135, 188, 211]
    rgba[:, :, 3] = np.clip(155*frost**2, 0, 218)
    pane = Image.fromarray(rgba)
    d = ImageDraw.Draw(pane)
    gold = (245, 185, 98, 197)
    for b, t in [(40, 1), (787, -1)]:
        d.line([(27, b+t*112), (27, b+t*64), (91, b), (229, b),
                (293, b+t*64), (293, b+t*112)], gold, 5)
        d.line((160, b, 160, b+t*95), gold, 3)
        star(d, 160, b+t*90, 26, (255, 228, 161, 220), gold, 1.4)
        for a in (27, 293):
            lozenge(d, a, b+t*124, 8, 15, gold)
    for a in (55, 256):
        b = 723
        for i in range(6):
            angle = tau*i/6+.2
            def ray(length, offset=0):
                return a+length*cos(angle)-offset*sin(angle), b+length*sin(angle)+offset*cos(angle)
            colour = (186, 230, 243, 195)
            d.line([(a, b), ray(48)], colour, 3)
            d.line([ray(38, -10), ray(26), ray(38, 10)], colour, 3)
    save('frost', np.asarray(pane))


if __name__ == '__main__':
    velvet()
    runner()
    table()
    deck()
    floor()
    window_trim()
    winter_glass()
