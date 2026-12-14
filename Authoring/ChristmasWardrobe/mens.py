"""Kaspar and Bram. Each fitting is built in the local space of its own socket."""
import math

import bpy
from mathutils import Vector

PI = math.pi
TAU = 2 * PI


def finish(name, rgb, metallic, roughness):
    material = bpy.data.materials.get(name)
    if material:
        return material
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    color = tuple(((int(rgb[i:i + 2], 16) / 255 + .055) / 1.055) ** 2.4
                  for i in (0, 2, 4)) + (1,)
    shader = material.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = color
    shader.inputs['Metallic'].default_value = metallic
    shader.inputs['Roughness'].default_value = roughness
    material.diffuse_color = color
    return material


def moving_detail(objects, motion, pivot, group=None, **extra):
    """Export these surfaces together, rotating about a point in authoring space."""
    for obj in objects:
        obj['motion'] = motion
        obj['motionGroup'] = group or motion
        obj['motionPivot'] = tuple(pivot)
        for label, value in extra.items():
            obj[label] = value


class Atelier:
    def __init__(self, name):
        self.name = name
        self.socket = 'Head'

    def mesh(self, label, vertices, faces, material, smooth=False):
        name = f'{self.name} | {label}'
        data = bpy.data.meshes.new(name)
        data.from_pydata(vertices, [], faces)
        data.update()
        obj = bpy.data.objects.new(name, data)
        bpy.context.collection.objects.link(obj)
        obj['socket'] = self.socket
        data.materials.append(material)
        if smooth:
            for poly in data.polygons:
                poly.use_smooth = len(poly.vertices) <= 4
        return obj

    def rings(self, label, rings, material, cap=True, smooth=True):
        count = len(rings[0])
        faces = []
        for i in range(len(rings) - 1):
            for j in range(count):
                a = i * count + j
                b = i * count + (j + 1) % count
                faces.append((a, b, b + count, a + count))
        if cap:
            faces += [tuple(reversed(range(count))),
                      tuple(range(count * (len(rings) - 1), count * len(rings)))]
        return self.mesh(label, [v for ring in rings for v in ring], faces, material, smooth)

    def lathe(self, label, profile, material, warp=None, count=36):
        rings = []
        for z, rx, ry in profile:
            rim = []
            for i in range(count):
                angle = TAU * i / count
                x, y = rx * math.sin(angle), -ry * math.cos(angle)
                rim.append(warp(x, y, z, angle) if warp else (x, y, z))
            rings.append(rim)
        return self.rings(label, rings, material)

    def orb(self, label, point, radii, material, sections=14):
        # Single pole vertices keep the ornament tips clean in the game mesh.
        vertices = [(point[0], point[1], point[2] - radii[2])]
        n = max(4, sections // 2)
        for ring in range(1, n):
            phi = -PI / 2 + PI * ring / n
            for i in range(sections):
                theta = TAU * i / sections
                vertices.append((point[0] + radii[0] * math.cos(phi) * math.sin(theta),
                                 point[1] - radii[1] * math.cos(phi) * math.cos(theta),
                                 point[2] + radii[2] * math.sin(phi)))
        vertices.append((point[0], point[1], point[2] + radii[2]))
        faces = []
        for i in range(sections):
            j = (i + 1) % sections
            faces.extend([(0, j + 1, i + 1),
                          (len(vertices) - 1, 1 + (n - 2) * sections + i,
                           1 + (n - 2) * sections + j)])
            for ring in range(n - 2):
                a, b = 1 + ring * sections + i, 1 + ring * sections + j
                faces.append((a, b, b + sections, a + sections))
        return self.mesh(label, vertices, faces, material, True)

    def cord(self, label, points, radius, material, sides=8):
        pts = [Vector(p) for p in points]
        rings = []
        previous = None
        for i, p in enumerate(pts):
            tangent = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            if previous is None:
                previous = tangent.cross(Vector((1, 0, 0)))
                if previous.length_squared < .01:
                    previous = tangent.cross(Vector((0, 1, 0)))
            across = (previous - previous.dot(tangent) * tangent).normalized()
            up = tangent.cross(across)
            r = radius(i / (len(pts) - 1)) if callable(radius) else radius
            rings.append([p + r * (across * math.cos(TAU * j / sides) +
                                   up * math.sin(TAU * j / sides)) for j in range(sides)])
            previous = across
        return self.rings(label, rings, material)

    def relief(self, label, outline, material, center, back_depth=.015):
        # Polygon expressed in the XZ face plane, with a crest vertex at center.
        # The contours used here are star-shaped about their crest.
        yc = center[1]
        rim = [(x, yc + .014, z) for x, z in outline]
        pts = [center] + rim + [(x, y + back_depth, z) for x, y, z in rim]
        n = len(rim)
        faces = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
        faces += [(1 + i, 1 + n + i, 1 + n + (i + 1) % n, 1 + (i + 1) % n) for i in range(n)]
        faces.append(tuple(reversed(range(n + 1, 2 * n + 1))))
        return self.mesh(label, pts, faces, material)

    def star(self, label, x, y, z, outer, inner, points, material, aspect=1):
        contour = []
        for i in range(2 * points):
            a = PI / 2 + PI * i / points
            r = inner if i % 2 else outer
            contour.append((x + r * math.cos(a) * aspect, z + r * math.sin(a)))
        return self.relief(label, contour, material, (x, y, z))


def arc_points(count, fn):
    return [fn(i / (count - 1)) for i in range(count)]


def front(x, rx, depth, clearance=0):
    return -depth * math.sqrt(max(0, 1 - (x / rx) ** 2)) - clearance


def fabric_panel(w, label, material, radius, start, end, low_edge, high_edge, count=32):
    # Two open edges let the contrasting cloth beneath show through the cutaway.
    verts = []
    for i in range(count + 1):
        t = i / count
        a = start + (end - start) * t
        for z in (low_edge(t), high_edge(t)):
            verts.append((radius * math.sin(a), -radius * math.cos(a), z))
    return w.mesh(label, verts,
                  [(2*i, 2*i+2, 2*i+3, 2*i+1) for i in range(count)], material, True)


def cylinder_point(a, z, radius):
    return radius * math.sin(a), -radius * math.cos(a), z


def build_kaspar():
    w = Atelier('Kaspar')
    scarlet = finish('Kaspar / cinnabar broadcloth', 'c22c3b', .04, .69)
    wine = finish('Kaspar / claret shadow', '66192c', .12, .48)
    teal = finish('Kaspar / midnight lacquer', '1b4851', .18, .36)
    gold = finish('Kaspar / satin brass', 'f3bd5a', .30, .38)
    ivory = finish('Wardrobe / warm ivory', 'f6e3bb', .02, .66)
    black = finish('Kaspar / patent leather', '251f2b', .28, .30)

    # A flared toy-soldier shako, stamped brass star and two-tone cockade.
    w.lathe('lacquered shako', [(0, .467, .385), (.036, .478, .399),
            (.13, .46, .392), (.36, .471, .393), (.418, .484, .399),
            (.437, .475, .392), (.448, .438, .355)], teal)
    w.lathe('top binding', [(.389, .478, .398), (.395, .486, .404),
            (.411, .488, .405), (.418, .484, .401)], gold)
    w.lathe('claret hatband', [(.048, .475, .402), (.06, .483, .409),
            (.112, .471, .402), (.123, .467, .398)], wine)
    w.lathe('hatband braid', [(.114, .47, .403), (.122, .471, .403),
            (.131, .467, .400)], gold)

    def visor(x, y, z, a):
        reach = max(0, math.cos(a)) ** 1.6
        return (x, y - .104 * reach, z - .045 * reach)

    w.lathe('patent peak', [(-.003, .484, .406), (.008, .503, .421),
            (.032, .501, .421), (.044, .479, .401)], black, visor)
    for s in (-1, 1):
        def braid(t):
            x = s * (.048 + .36 * t)
            z = .160 - .062 * math.sin(PI * t) + .022 * t
            return x, front(x, .469, .404, .012), z
        w.cord('suspended peak chain', arc_points(15, braid), .011, gold)
        w.orb('chain rosette', braid(1), (.029, .026, .029), gold)
    w.star('eight point sun badge', 0, -.432, .255, .111, .049, 8, gold)
    w.orb('ivory enamel roundel', (0, -.442, .255), (.040, .017, .04), ivory)

    # The plume sweeps outward and curls back, with sculpted diagonal vanes.
    def feather(t):
        return Vector((-.335 - .17 * math.sin(PI * t * .85) - .02 * t,
                       -.19 + .08 * t, .355 + .384 * t))
    def vane_width(t):
        return .071 * max(0, math.sin(PI * t)) ** .65
    plume = []
    for side, cloth in ((1, scarlet), (-1, wine)):
        verts = []
        faces = []
        for i in range(19):
            t = i / 18
            c = feather(t)
            width = max(.001, vane_width(t))
            outer = c + Vector((side * width, .011, -.032 * math.sin(PI * t)))
            verts.extend([c + Vector((0, -.014, 0)), outer, c + Vector((0, .025, 0))])
            if i:
                k = i * 3
                for a in range(3):
                    b = (a + 1) % 3
                    corners = [k - 3 + a, k - 3 + b, k + b, k + a]
                    faces.append(corners if side == 1 else corners[::-1])
        plume.append(w.mesh('cochineal feather vane', verts, faces, cloth, True))
    # Narrow, overlapping barbs grow towards the tip. Each has two differently
    # sloped faces so highlights travel down the edge as the wearer turns.
    silk = finish('Kaspar / translucent carmine barbs', 'dc604e', .05, .29)
    silk.node_tree.nodes['Principled BSDF'].inputs['Alpha'].default_value = .63
    for side in (-1, 1):
        verts, faces = [], []
        for i in range(19):
            t = .065 + i*.044 + (side+1)*.005
            rise = .092 + .015 * math.sin(i*2.2)
            def vane_point(h, span, depth):
                return feather(h) + Vector((side*vane_width(h)*span, depth,
                                            -.032*math.sin(PI*h)*span))
            base = len(verts)
            verts.extend((vane_point(t, .89, .007),
                          vane_point(t+.035, .92, .009),
                          vane_point(t+rise, 1.18+.065*math.sin(i), .014),
                          vane_point(t+.041, 1.06, .006),
                          vane_point(t+.041, 1.06, .014)))
            for face in ((0,3,1),(1,3,2),(2,3,0),(0,1,4),(1,2,4),(2,0,4)):
                faces.append(tuple(base+k for k in (face if side == 1 else face[::-1])))
        plume.append(w.mesh('silk feather fringe', verts, faces, silk, True))
    for t in (.31, .45, .59, .73):
        start = feather(t)
        end = feather(t + .075)
        end.x += .76 * vane_width(t + .075)
        plume.append(w.cord('feather quill stitch', [start + Vector((0, -.016, 0)), end], .0045, ivory, 5))
    plume.append(w.cord('gold plume quill', [feather(i / 15) + Vector((0, -.019, 0))
                                            for i in range(15)], lambda t: .009 - .006 * t, gold, 6))
    collar = feather(.055)
    w.orb('plume collar', collar, (.064, .064, .053), gold)
    moving_detail(plume, 'plume', collar, 'Plume')

    w.socket = 'Body'
    # Front hem ends at the belt, bifurcated swallowtails hang over the back.
    def hem(x, y, z, a):
        tail = max(0, -math.cos(a)) * (.38 + .62 * abs(math.sin(a * 2)))
        return (x, y, z - max(0, (0.09 - z) / .11) * .18 * tail)
    w.lathe('scarlet swallowtail tunic', [(-.026, .466, .371), (-.015, .478, .384),
            (.058, .464, .367), (.14, .474, .382), (.37, .506, .409),
            (.465, .501, .401), (.516, .458, .363)], scarlet, hem)
    w.lathe('peacock stand collar', [(.447, .498, .401), (.457, .508, .409),
            (.483, .493, .394), (.517, .456, .365), (.532, .440, .350)], teal)
    w.lathe('collar upper braid', [(.516, .453, .362), (.520, .455, .365),
            (.529, .448, .359), (.535, .440, .352)], gold)
    w.lathe('leather waistbelt', [(.036, .469, .374), (.042, .477, .383),
            (.098, .479, .383), (.108, .473, .378)], black)
    w.orb('waist buckle', (0, -.385, .073), (.065, .019, .048), gold)
    w.star('buckle star', 0, -.410, .073, .026, .012, 4, teal)
    # A claret inset widens towards the shoulders. Follow the tunic profile
    # so the gold edging stays behind the three raised rows of braid.
    def placket(side, t):
        z = .105 + .348*t
        u = max(0, min(1, (z-.14)/.23))
        x = side * (.183+.134*t)
        return x, front(x, .474+.032*u, .382+.027*u, .006), z
    panel = [placket(i/8, j/12) for j in range(13) for i in range(-8,9)]
    w.mesh('claret parade bib', panel,
           [(k,k+1,k+18,k+17) for k in range(12*17) if k%17 != 16], wine, True)
    for s in (-1,1):
        w.cord('braid around bib', arc_points(13, lambda t: placket(s,t)), .007, gold, 6)
    for level, spread in ((.184, .216), (.277, .244), (.369, .269)):
        for s in (-1, 1):
            def frog(t):
                x = s * (.028 + (spread - .028) * t)
                z = level - .028 * math.sin(PI * t) + .012 * t
                return x, front(x, .506, .39 + (z - .17) * .087, .017), z
            w.cord('braided hussar frog', arc_points(12, frog), .015, gold)
            x, y, z = frog(1)
            w.orb('frogging stud', (x, y - .005, z), (.028, .017, .028), gold)
            w.orb('chest pearl', frog(0), (.015, .010, .015), ivory, 10)
    for s in (-1, 1):
        w.orb('gilt epaulette edge', (s * .432, 0, .463), (.121, .153, .038), gold)
        w.orb('epaulette facing', (s * .434, -.003, .480), (.102, .132, .031), teal)
        for i in range(6):
            a = i * PI / 5
            x = s * (.437 + .102 * math.sin(a))
            y = -.122 * math.cos(a)
            w.cord('epaulette fringe', [(x, y, .45), (x + .012 * s, y, .401)],
                   lambda t: .012 - .004 * t, gold, 6)
    # Clockwork winding key on the reverse reads as a toy detail in profile.
    w.orb('clockwork key escutcheon', (0, .390, .29), (.111, .037, .109), teal)
    w.cord('escutcheon bezel', arc_points(33, lambda t: (
        .096*math.cos(TAU*t), .409, .29+.094*math.sin(TAU*t))), .009, gold, 6)
    w.cord('clockwork key shaft', [(0, .404, .29), (0, .504, .29)], .031, gold)
    for s in (-1, 1):
        w.cord('turned bow of key', arc_points(25, lambda t: (
            s * (.090 - .090 * math.cos(TAU * t)), .506,
            .29 + .061 * math.sin(TAU * t))), .017, gold)

    w.socket = 'Waist'
    w.lathe('midnight breeches', [(.008, .297, .297), (.014, .302, .302),
            (.039, .306, .306), (.15, .307, .307), (.25, .304, .304),
            (.270, .307, .307), (.286, .306, .306)], teal, count=48)
    for s in (-1, 1):
        # Two swallowtails wrap forward at the hip and split to a peaked notch at the back.
        lo, hi = (.91, PI - .035) if s == 1 else (-PI + .035, -.91)
        def tail_hem(t):
            u = t if s == 1 else 1 - t
            return .244 - .198 * math.sin(.52 * PI * u) + .088 * max(0, (u - .81) / .19)
        fabric_panel(w, 'regimental coat tail', scarlet, .314, lo, hi, tail_hem,
                     lambda t: .267, 28)
        w.cord('gilt swallowtail binding', arc_points(25, lambda t:
               cylinder_point(lo + (hi-lo)*t, tail_hem(t)+.008, .316)), .0045, gold, 6)
        a = s * .77
        fabric_panel(w, 'trouser lampasse', wine, .310, a-.055, a+.055,
                     lambda t: .025, lambda t: .263, 4)
        w.cord('narrow gold soutache', [cylinder_point(a, z, .312) for z in (.026, .117, .22, .263)],
               .0036, gold, 6)
        # A short slash pocket is stitched into the dress trousers.
        w.cord('welt pocket', arc_points(8, lambda t:
                cylinder_point(s*(.37 + .25*t), .163 + .051*t, .310)), .006, gold, 6)
        w.orb('peaked tail button', cylinder_point(s*2.78, .22, .317),
              (.010, .011, .010), gold, 10)


def build_bram():
    w = Atelier('Bram')
    cream = finish('Bram / vanilla cotton', 'f3dec0', .0, .78)
    biscuit = finish('Bram / baked gingerbread', 'b26339', .015, .78)
    fir = finish('Bram / holly twill', '28584d', .015, .74)
    mulberry = finish('Bram / cranberry tape', '953041', .025, .58)
    gold = finish('Wardrobe / satin old gold', 'dfaa51', .64, .34)
    leaf = finish('Bram / holly leaf enamel', '42765a', .14, .46)

    # Gathered cotton crown has a folded, forward-leaning cap and scrolled pleats.
    def gather(x, y, z, a):
        t = min(1, max(0, (z - .085) / .48))
        amp = (.028 + .031 * math.sin(PI * t)) * min(1, max(0, (z - .13) / .09))
        pleat = 1 + amp * math.cos(12 * a + .62 * math.sin(PI * t) + .17 * math.sin(3 * a))
        shift = .134 * t ** 1.3
        return (x * pleat + shift, y * pleat + .025 * t,
                z + .05 * t * math.sin(a - .7) * min(1, (abs(x) + abs(y)) / .18))
    w.lathe('twelve pleat patisserie toque', [(.072, .446, .373),
            (.110, .463, .382), (.166, .467, .382), (.232, .506, .417),
            (.294, .535, .439), (.355, .537, .445), (.412, .505, .417),
            (.467, .422, .349), (.497, .298, .245), (.506, .172, .142),
            (.50, .072, .059)], cream, gather, 72)
    w.lathe('linen toque band', [(-.008, .465, .390), (.009, .480, .401),
            (.119, .466, .389), (.136, .458, .382)], cream)
    w.lathe('cranberry ribbon', [(.029, .478, .402), (.036, .482, .405),
            (.077, .476, .402), (.081, .469, .394)], mulberry)
    w.lathe('toque top welting', [(.121, .470, .393), (.128, .471, .394),
            (.138, .462, .387)], biscuit)

    def holly(s):
        # Serrated holly leaves sweep up beside the iced biscuit rosette.
        bx, by, bz = -.25, -.365, .12
        tip = Vector((s * .118, 0, .120 if s == -1 else .15))
        perp = Vector((tip.z, 0, -tip.x)).normalized()
        coords = [(0, 0), (.20, -.018), (.31, -.040), (.43, -.018), (.57, -.037),
                  (.66, -.014), (.79, -.022), (1, 0), (.77, .019), (.64, .012),
                  (.53, .039), (.42, .018), (.28, .034), (.19, .016)]
        outline = []
        for t, off in coords:
            p = Vector((bx, by, bz)) + t * tip + off * perp
            outline.append((p.x, p.z))
        # Reverse here to face -Y; local along/perpendicular axes form a left-handed pair.
        w.relief('holly leaf', outline[::-1], leaf,
                 (bx + .45 * tip.x, by - .012, bz + .45 * tip.z))
        w.cord('holly vein', [(bx, by - .014, bz),
                              (bx + .83 * tip.x, by - .012, bz + .83 * tip.z)], .005, gold, 6)
    holly(-1)
    holly(1)
    w.star('gingerbread rosette', -.25, -.407, .114, .093, .06, 6, biscuit)
    w.star('royal icing rosette', -.25, -.425, .114, .063, .03, 6, cream)
    w.orb('candied cherry', (-.25, -.438, .115), (.027, .018, .027), mulberry)

    w.socket = 'Body'
    w.lathe('evergreen baker jacket', [(-.028, .464, .374), (-.017, .478, .384),
            (.065, .464, .370), (.164, .478, .381), (.387, .505, .408),
            (.464, .499, .400), (.517, .446, .357)], fir)
    w.lathe('cranberry neckerchief', [(.449, .485, .390), (.456, .506, .403),
            (.480, .501, .401), (.51, .471, .374), (.532, .430, .346)], mulberry)
    for s in (-1, 1):
        pts = [(s * .08, -.379, .484), (.013 * s, -.405, .446),
               (s * .067, -.414, .363), (s * .126, -.404, .390)]
        w.mesh('kerchief end', pts, [(3, 2, 1, 0)] if s == 1 else [(0, 1, 2, 3)], mulberry)
    w.orb('kerchief knot', (0, -.398, .45), (.054, .030, .042), mulberry)

    # Apron is cut to a shaped bib and a scalloped half skirt, following the jacket.
    def apron_point(a, z, lift=.0):
        depth = .376 + .032 * min(1, max(0, (z - .04) / .34))
        rx = .477 + .029 * min(1, max(0, (z - .04) / .34))
        return ((rx + .014 + lift) * math.sin(a), -(depth + .014 + lift) * math.cos(a), z)
    widths = [1.83, 1.83, 1.73, 1.63, 1.50, 1.32, 1.06, .85, .70, .57, .51, .53]
    heights = [-.012, -.005, .02, .077, .125, .143, .15, .159, .176, .210, .287, .384]
    verts = []
    faces = []
    for row, (width, height) in enumerate(zip(widths, heights)):
        for i in range(33):
            t = (i - 16) / 16
            z = height
            if row < 2:
                z += .005 * math.cos(PI * t * 4) + .008 * t * t
            if row == len(heights) - 1:
                z -= .025 * (1 - t * t)
            verts.append(apron_point(t * width, z, .0025 * math.cos(PI * t * 4)))
            if row and i:
                j = len(verts) - 1
                faces.append((j - 34, j - 33, j, j - 1))
    w.mesh('shaped flour sack apron', verts, faces, cream, True)
    for s in (-1, 1):
        def strap(t):
            a = s * (.49 + .22 * t)
            z = .37 + .104 * t
            return apron_point(a, z, .001 + .010 * t)
        seam = arc_points(10, strap)
        binding = []
        for x, y, z in seam:
            binding.extend([(x - .018, y - s * .008, z), (x + .018, y + s * .008, z)])
        w.mesh('flat apron braces', binding,
               [(2*i, 2*i+1, 2*i+3, 2*i+2) for i in range(len(seam)-1)], cream, True)
        x, y, z = strap(.05)
        w.orb('brass brace rivet', (x, y - .010, z), (.016, .011, .016), gold)
    w.lathe('apron sash', [(.080, .490, .392), (.087, .503, .405),
            (.130, .505, .407), (.138, .495, .397)], mulberry)

    # A tiny gingerbread man sits in the front pocket with three piped sugar buttons.
    x0, y0, z0 = 0, -.432, .214
    polygon = [(-.048, .058), (-.089, .080), (-.102, .067), (-.105, .046),
               (-.068, .004), (-.054, -.003), (-.060, -.063), (-.046, -.078),
               (-.030, -.077), (0, -.045), (.028, -.077), (.048, -.078),
               (.060, -.061), (.054, -.003), (.069, .004), (.104, .046),
               (.101, .066), (.088, .078), (.046, .058), (.031, .046), (-.031, .046)]
    # Body is a planar cut cookie, slightly raised in the centre; the head overlaps its neck.
    w.relief('spice biscuit body', [(x0 + x, z0 + z) for x, z in polygon],
             biscuit, (x0, y0 - .006, z0 + .014))
    w.orb('spice biscuit face', (x0, y0, z0 + .083), (.058, .021, .059), biscuit, 18)
    for s in (-1, 1):
        w.orb('icing eye', (x0 + s * .021, y0 - .019, z0 + .092), (.010, .006, .011), cream, 8)
        w.cord('piped sugar cuff', [(s*.064,y0-.002,z0+.065),
                                   (s*.083,y0-.002,z0+.034)], .007, cream, 6)
    w.cord('icing smile', arc_points(7, lambda t: (x0 + (t - .5) * .043,
           y0 - .019, z0 + .075 - .009 * math.sin(PI * t))), .004, cream, 5)
    for z in (.023, -.004, -.031):
        w.orb('currant button', (x0, y0 - .012, z0 + z), (.012, .007, .012), mulberry, 8)
    for s in (-1,1):
        w.cord('embroidered bib edge', arc_points(13, lambda t:
               apron_point(s*(.47-.04*math.sin(PI*t)), .184+.183*t, .006)), .006, mulberry, 6)
    # Accessible reverse side has a little turned beech rolling pin tucked into belt loops.
    barrel_profile = [(-.267, .017), (-.257, .026), (-.217, .025),
                      (-.200, .015), (-.183, .018), (-.181, .044), (-.162, .054),
                      (.162, .054), (.181, .044), (.183, .018),
                      (.200, .015), (.217, .025), (.257, .026), (.267, .017)]
    def pin(x, y, z, a):
        return (z, .427 + x, .210 + y + .21 * z)
    w.lathe('turned beech rolling pin', [(u, r, r) for u, r in barrel_profile],
            biscuit, pin, 20)
    for x in (-.112, .113):
        w.cord('rolling pin strap', arc_points(12, lambda t: (
            x, .39 + .10 * math.sin(PI * t), .118 + .17 * t + .21 * x)), .017, cream, 8)

    w.socket = 'Waist'
    w.lathe('oven-green slacks', [(.008, .299, .299), (.018, .305, .305),
            (.12, .307, .307), (.24, .304, .304), (.270, .307, .307), (.286, .306, .306)], fir, count=48)
    # Calf-length linen apron wraps round two hips and leaves the green back open.
    def hem(t):
        u = 2*t-1
        return .026 + .087 * abs(u)**3 + .005 * math.cos(4*PI*u)
    # The jacket ends at waist-local .284. Tuck the apron under the sash
    # across both sockets so the slacks never show between the two panels.
    fabric_panel(w, 'apron skirt', cream, .315, -1.92, 1.92, hem, lambda t:.302, 48)
    for h in (.010, .025):
        w.cord('woven bistro stripe', arc_points(54, lambda t:
               cylinder_point((2*t-1)*1.92, hem(t)+h, .316)), .0039, mulberry, 6)
    # Scalloped icing and little berry clusters repeat the toque's holly motif.
    for i in range(13):
        def scallop(t):
            u = (i+t)/13
            return cylinder_point((2*u-1)*1.92, hem(u)+.046+.013*math.cos(TAU*t), .318)
        w.cord('icing scallop', arc_points(9, scallop), .004, mulberry, 5)
    for s in (-1,1):
        for a,z in ((.86,.196),(.93,.200),(.89,.177)):
            w.orb('cranberry embroidery', cylinder_point(s*a,z,.320), (.013,)*3, mulberry, 8)
        for direction in (-1,1):
            w.cord('holly stitch',arc_points(6,lambda t:
                   cylinder_point(s*(.89+direction*(.052+.14*t)),.208+.033*t,.321)),
                   lambda t:.003+.012*math.sin(PI*t), leaf, 6)

    # Crescent pocket with a turned-back lip and a baked star peeking over it.
    x, y, z = .047, -.312, .172
    w.star('spiced shortbread', x, y-.010, z, .045, .025, 5, biscuit)
    w.star('sugar piping', x, y-.023, z, .030, .013, 5, cream)
    def pocket_low(t):
        return .096 + .039 * (2*t-1)**2
    fabric_panel(w, 'cranberry apron pocket', mulberry, .324, -.31, .59, pocket_low,
                 lambda t:.170 + .007*(2*t-1), 18)
    w.cord('pocket piping', arc_points(19, lambda t:
           cylinder_point(-.31+.90*t, .17+.007*(2*t-1), .326)), .0048, gold, 6)
    for a in (-.28, .56):
        w.orb('pocket rivet', cylinder_point(a, .152, .326), (.007, .005, .007), gold, 8)

    # Back ties attach immediately below the belt, framing the beech rolling pin above.
    fabric_panel(w, 'apron ties at waist', mulberry, .313, 1.88, TAU-1.88,
                 lambda t:.219, lambda t:.253, 28)
    for s in (-1, 1):
        start, end = (2.71, PI) if s == 1 else (PI, TAU-2.71)
        def tail_base(t):
            q = t if s == 1 else 1-t
            return .083 + .091*q
        tie = fabric_panel(w, 'folded trailing apron tie', mulberry, .319, start,end,
                           tail_base, lambda t:tail_base(t)+.043, 12)
        moving_detail([tie], 'ribbon', (0,.319,.210), f'BowTail{s}', candleIndex=int(s>0))
        w.cord('loop of apron bow', arc_points(18, lambda t: (
            s*.077*math.sin(PI*t), .316+.016*math.sin(PI*t),
            .23+.033*math.sin(TAU*t))), .013, mulberry, 8)
    w.orb('central apron knot', (0,.325,.23), (.025, .017, .024), mulberry)
