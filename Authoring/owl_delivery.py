"""Pigeonholes, seals, flight plumage and the village's secret star lantern."""
from math import cos, sin, tau
from places import Shape, draw_parts, add
from routes import WorldFrame
from owlpost import DARK, PINE, INK, GOLD, RED, LIT, SNOW
from winter_details import egg, tube, bead, loop, GILT, cylinder
from stargate import PEARL, NAVY

COLOURS = ['Wine velvet', 'Post blue', 'Post green']
FRAME = WorldFrame((0, 0), 0)


def emblem(s, f, centre, kind, scale):
    # Symbols match the bakery, clockmaker and post office signs in Songbird Square.
    def at(u, v, d=0):
        return add(centre, (scale*u, scale*v, -scale*d))
    def disc(m, r, d):
        cylinder(s, f, at(0, 0, d), (0, 0, -1), scale*r, .013*scale, m, n=24)
    disc(GILT, .112, 0)
    disc(COLOURS[kind], .098, .009)
    if kind == 0:
        egg(s, f, 'Brioche', at(0, 0, .022), (.084*scale, .043*scale, .027*scale), 24)
        for k in (-1, 0, 1):
            egg(s, f, 'Glaze', at(.032*k, .014*k, .047),
                (.006*scale, .019*scale, .005*scale), -12, n=7, h=4)
    elif kind == 1:
        disc('Cream', .076, .018)
        for i in range(12):
            a = tau*i/12
            bead(s, f, GOLD, at(.062*sin(a), .062*cos(a), .029), .005*scale, 6)
        for k in (-1, 1):
            s.log(NAVY, f, at(0, 0, .034), at(.038*k, .034+.012*k, .034), .007*scale, 6, NAVY)
        bead(s, f, RED, at(0, 0, .039), .009*scale, 6)
    else:
        s.box('Cream', f, at(0, 0, .022), (.134*scale, .087*scale, .012*scale))
        for k in (-1, 1):
            s.log(GOLD, f, at(.061*k, .038, .033), at(0, -.012, .033), .005*scale, 6, GOLD)
        bead(s, f, RED, at(0, -.012, .037), .018*scale)


def letter(kind):
    s, f = Shape(), FRAME
    s.box('Cream', f, (0, 0, 0), (.332, .219, .028))
    for k in (-1, 1):
        s.box(COLOURS[kind], f, (0, k*.096, -.016), (.332, .012, .006))
        s.plank('Tanned leather', f, (.159*k, .099, -.019), (0, -.026, -.019), .008, .005, (0, 0, 1))
        s.box(GILT, f, (k*.126, -.068, -.016), (.044, .008, .005))
    emblem(s, f, (0, -.005, -.031), kind, .64)
    return draw_parts(s)


def wing(k):
    s, f = Shape(), FRAME
    egg(s, f, 'Quill', (.171*k, 0, .018), (.21, .055, .161), n=16)
    for i in range(8):
        x = (.348-.019*i)*k
        z = -.093+i*.051
        egg(s, f, 'Down' if i%2 else 'Quill', (x, -.008, z),
            (.309-.012*i, .022, .053), -3*k, -k*(i*5-5), n=11, h=5)
        egg(s, f, 'Snow face', (.586*k-.042*k*i, -.025, -.112+i*.067),
            (.056, .014, .032), -3*k, -k*(i*5-5), n=9, h=4)
        egg(s, f, 'Snow face' if i%2 else 'Down', (.205*k, .033, z*.79),
            (.152, .024, .047), 3*k, -k*i*5, n=10, h=5)
    return draw_parts(s)


def village_box():
    s, f = Shape(), FRAME
    # This brass and walnut box clamps around the existing platform rail.
    s.box(DARK, f, (0, -.34, .09), (.23, .946, .17))
    s.box(PINE, f, (0, -.009, 0), (.734, .462, .385))
    for k in (-1, 1):
        s.box(GOLD, f, (0, .201*k, -.007), (.78, .041, .423))
        s.box('Chestnut', f, (k*.318, 0, -.005), (.062, .39, .411))
        for v in (-.126, .126):
            bead(s, f, GILT, (k*.319, v, -.22), .021)
    s.box(INK, f, (0, .08, -.209), (.434, .062, .042))
    s.box(GOLD, f, (0, .116, -.232), (.449, .018, .031))
    emblem(s, f, (0, -.062, -.223), 2, .955)
    lid = Shape()
    lid.box('Wine velvet', f, (0, .054, -.205), (.79, .106, .434))
    lid.box(GILT, f, (0, .027, -.221), (.809, .022, .428))
    for j in range(8):
        egg(lid, f, SNOW, ((j-3.5)*.098, .115, -.216), (.117, .058+.019*cos(j), .224), n=9, h=4)
    return draw_parts(s), draw_parts(lid)


def constellation():
    # The envelope markings become a winged constellation when the lid flips up.
    s, f = Shape(), FRAME
    for k in (-1, 1):
        path = [(0, -.48), (.271, -.244), (.505, -.128), (.764, .052),
                (1.11, .507), (.685, .369), (.336, .081), (.29, .429), (0, .278)]
        chain = [(x*k, y, -.108*sin(i*.647)) for i, (x, y) in enumerate(path)]
        tube(s, f, 'Mint glass', chain, .013, 6)
        for i, p in enumerate(chain):
            if k == 1 and i in (0, len(chain)-1):
                continue
            bead(s, f, PEARL if i%2 else LIT, p, .052 if i in (0, 4, 7) else .033)
        for j in range(3):
            s.log(GILT, f, chain[j+2], (.318*k, -.192+j*.104, -.105), .012, 6, GILT)
        loop(s, f, GILT, (.137*k, .088, -.127), .108, .018, 2, 20)
        bead(s, f, LIT, (.137*k, .088, -.134), .047)
        s.log(GILT, f, (.061*k, -.017, -.156), (0, -.116, -.177), .019, 6, GILT)
    loop(s, f, 'Orbit brass', (0, 0, .064), .633, .011, 2, 56)
    for i in range(24):
        a = i*tau/24
        bead(s, f, 'Mint glass' if i%2 else PEARL, (.637*cos(a), .637*sin(a), .064), .021, 6)
    return draw_parts(s)


def build(p, pt):
    s, f = p.shape, p.F
    slots, letters = [], []
    for i in range(3):
        x = .648+i*.46
        # Brass-rimmed slot and matching crest. All three remain visible with a letter lifted.
        s.box(COLOURS[i], f, pt(x, 1.579, 3.097), (.402, .343, .064))
        s.box(GOLD, f, pt(x, 1.476, 3.055), (.39, .083, .038))
        s.box(INK, f, pt(x, 1.477, 3.03), (.358, .054, .021))
        emblem(s, f, pt(x, 1.641, 3.036), i, .96)
        s.box(DARK, f, pt(x, .974, 2.567), (.389, .069, .207))
        s.box(GOLD, f, pt(x, 1.006, 2.478), (.382, .044, .024))
        s.box(PINE, f, pt(x, 1.065, 2.61), (.279, .166, .062))
        slots.append(f.p(pt(x, 1.574, 3.013)))
        letters.append(f.p(pt(x, 1.123, 2.551)))
    box, lid = village_box()
    return dict(slots=slots, letters=letters, box=box, lid=lid, stars=constellation(),
                envelopes=[letter(i) for i in range(3)], wings=[wing(k) for k in (-1,1)],
                body=draw_parts(p.body), boxAt=[1.435,-2.463,4.195])
