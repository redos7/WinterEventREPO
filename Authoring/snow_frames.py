"""Thin, rounded snow on the exposed woodwork of the conservatory and the observatory."""
from math import cos, hypot, pi, sin, sqrt


# midwinter_rooms.observatory. The west side opens into the wing.
DOME = [(13, -12.12), (14.55, -14), (18.76, -14), (21, -12.40),
        (21, -9.12), (19.32, -7.50), (14.63, -7.50), (13, -9.38)]


def annex(top, verts, faces):
    """A shallow bank with a rounded lip, fitted to the rectangular stairwell roof."""
    def profile(lo, hi):
        # Concentrate the detail at the overhang, not across the flat middle.
        edge = [(-.074, -.047), (-.052, .033), (.024, .09), (.13, .114)]
        return ([(lo+d, h) for d, h in edge] +
                [(lo+(hi-lo)*i/14, .122) for i in range(1, 14)] +
                [(hi-d, h) for d, h in reversed(edge)])

    if not top:
        return 0
    x, y, z = zip(*(p for t in top for p in t))
    xs, zs = profile(min(x), max(x)), profile(min(z), max(z))
    base = len(faces)
    for j, (b, height) in enumerate(zs):
        for i, (a, depth) in enumerate(xs):
            h = min(depth, height) * (1 + .11*sin(3*a+2*b) + .052*cos(5*b))
            k = len(verts)
            verts.append([round(a, 3), round(max(y)+h, 3), round(b, 3)])
            if i and j:
                l = k-len(xs)
                faces.extend(([l-1, k-1, k], [l-1, k, l]))
    return len(faces)-base


def frames(estate, verts, faces):
    """Sweep the snow along the ribs. A height grid turns the narrow diagonal
    members into saw teeth, and the exported glass is absent in the game."""
    def ridge(path, radius, depth, flat=False):
        # The outside edges and ends of the snow disappear into the supporting
        # wood. Follow the frame's tangent, including on the curved shoulders.
        dx = path[-1][0] - path[0][0]
        dz = path[-1][2] - path[0][2]
        length = hypot(dx, dz)
        dx, dz = dx / length, dz / length
        last = len(path) - 1
        for i, (x, y, z) in enumerate(path):
            a, b = path[max(0, i-1)], path[min(last, i+1)]
            run, rise = hypot(b[0]-a[0], b[2]-a[2]), b[1]-a[1]
            step = hypot(run, rise)
            height = depth*(.92 + .11*sin(2.1*x+z) + .09*cos(4.3*z-.8*x))
            # Snow thins on steep shoulders. Preserve an upward-facing
            # surface even where the first dome segment is nearly vertical.
            height *= min(1, 1.55*run/step)
            if i in (0, last):
                height = -.22*radius
            row = len(verts)
            for j in range(-2, 3):
                side = j*radius*(.52 if flat else .445)
                base = (1, 1, .87) if flat else (1, .90, .26)
                up = radius*base[abs(j)] + height*(1 - .25*j*j)
                verts.append([round(x - dz*side - dx*up*rise/step, 3),
                              round(y + up*run/step, 3),
                              round(z + dx*side - dz*up*rise/step, 3)])
            if i:
                for k in range(row, row+4):
                    faces.extend(([k-5, k-4, k], [k-4, k+1, k]))

    def rail(a, b, radius, depth, flat=False):
        n = max(4, round(hypot(b[0]-a[0], b[2]-a[2])/.26))
        along = [0, .24/n] + [i/n for i in range(1, n)] + [1-.24/n, 1]
        ridge([tuple(u+(v-u)*t for u, v in zip(a, b)) for t in along], radius, depth, flat)

    # build_hall.py uses sixteen straight segments per arch. Keep their
    # vertices even at the broad crown so the snow never spans an air gap.
    if '03 | Arched ribs and brass footings' in estate:
        for z in (-7.34, -3.66, 0, 3.66, 7.34):
            ridge([(7.34*cos(i*pi/16), 4+2.85*sin(i*pi/16), z) for i in range(17)], .15, .078)
        for x in (-6.65, -4.2, 0, 4.2, 6.65):
            y = 4.03 + 2.85*sqrt(1-(x/7.46)**2)
            rail((x, y, -7.45), (x, y, 7.45), .07, .036)
        for x in (-7.43, 7.43):
            rail((x, 4.04, -7.30), (x, 4.04, 7.30), .11, .067, True)
        rail((-7.47, 4.075, 7.42), (7.47, 4.075, 7.42), .115, .065, True)

    # midwinter_rooms.observatory: eight meridians, two narrow hoops
    # and seven lengths of the oak eave, open to the wing on the west.
    if '22 | Octagonal observing chamber' in estate:
        def dome(i, j):
            x, z = DOME[i % 8]
            angle = j*pi/18
            return 17 + (x-17)*cos(angle), 3.25 + 2.32*sin(angle), -10.75 + (z+10.75)*cos(angle)
        for i in range(8):
            ridge([dome(i,j) for j in range(10)], .077, .051)
            if i != 7:
                rail(dome(i,0), dome(i+1,0), .094, .052)
            for j in (3, 6):
                rail(dome(i,j), dome(i+1,j), .034, .024)


def lanterns(cab, verts, faces):
    first = len(faces)
    lamps = [c['center'][::2] for c in cab['colliders'] if c['name']=='Lantern post']
    # Six iron hoods. Bury both edges in the hood with the finial and
    # overhead string exposed. Each ring follows the six facets of the iron.
    for x,z in lamps:
        for row,(r,y) in enumerate(((.278,2.563),(.307,2.622),(.25,2.684),(.113,2.78),(.036,2.82),(.018,2.788))):
            base = len(verts)
            for i in range(6):
                a = pi*i/3
                h = y + .012*sin(2*a+x) + .006*cos(a+z)
                verts.append([round(x+r*cos(a),4),round(h,4),round(z+r*sin(a),4)])
                if row:
                    p,q = base+i,base+(i+1)%6
                    faces.extend(([p-6,p,q],[q,q-6,p-6]))

    return len(faces)-first


def courtyard(cab, field):
    """Crossing paths in the snow slab. Fold the edges into the walkable
    drift mesh so that prints land on the surface even over the paving."""
    from snow_caps import smooth_normals
    verts,faces = [],[]
    lamps = [c['center'][::2] for c in cab['colliders'] if c['name']=='Lantern post']

    def ease(t):
        t = min(1., max(0., t))
        return t*t*(3-2*t)

    def skin(x,z):
        # Three north-south paths and the paired crosswalk (winter_estate).
        # Use the union so the crossings are swept clear all the way across.
        d = min(max(min(abs(x-lane) for lane in (-8.965,.035,9.035))-.89,abs(z+20.325)-6.30),
                max(abs(x)-8.48,abs(z+20.66)-.70))
        shift = .10*sin(3*x+2*z)+.06*cos(5*z-2*x)+.047*sin(6*x-4*z)
        t = d + shift
        w = .5+.25*sin(1.44*x-.88*z)+.25*sin(1.56*z+.78*x)
        bank = (.062+.052*w)*ease((t+.26+.18*w)/.44)*ease((.61+.25*w-t)/.62)
        # Little pockets at the lamp feet, fading at the threshold,
        # the fire and the sleigh runners.
        foot = min(hypot(x-u,z-v) for u,v in lamps)
        bank = max(bank, .092*ease((.89+.7*shift-foot)/.65))
        # Gifts, three loose snowballs, the crate and the keg settle
        # together here. Leave their whole footprint level at floor height.
        bank *= ease(max(abs(x+9.25)-2.28,abs(z+21.46)-1.75)/.6)
        bank *= ease((hypot(x+4.9,z+18.3)-2.15)/.6)
        bank *= ease(max(abs(x-4.78)-1.61,abs(z+18.24)-1.14)/.45)
        return bank*ease((-14.25-z)/.86)*ease((z+26.94)/.64)-.012

    ids = {}
    def point(p):
        if p not in ids:
            ids[p] = len(verts)
            verts.append(list(p))
        return ids[p]

    previous = []
    for j in range(88):
        z = round(-27.125+j*.15,3)
        row = []
        for i in range(151):
            x = round(-11.25+i*.15,3)
            row.append((x,round(skin(x,z),4),z))
            if not i or not j:continue
            corners = previous[i-1],row[i-1],row[i],previous[i]
            if max(p[1] for p in corners)<=0:continue
            a,b,c,d = map(point,corners)
            if (i+j)%2:faces.extend(([a,b,c],[a,c,d]))
            else:faces.extend(([a,b,d],[b,c,d]))
        previous = row
    offset = len(field['vertices'])
    field['vertices'].extend(verts)
    field['triangles'].extend([[offset+a,offset+b,offset+c] for a,b,c in faces])
    # At the edges the normals should match the slab's flat snow.
    for (x,y,z),normal in zip(verts, smooth_normals(verts,faces)):
        field['normals'].append([0,1,0] if y<.008 else normal)
