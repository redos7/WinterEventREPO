"""Christmas vestments for Lucía and Sylvie. +Z is up and -Y is forward."""
from math import cos, sin, pi, tau
import bpy
from mathutils import Vector
from mens import moving_detail


# Values are paint swatches in sRGB. A metallic mounting is slightly rougher
# than a cut stone so that the two still separate under the same stage light.
PALETTE = {
    'Spruce': ('204e42', .05, .49), 'Laurel': ('3b7660', .07, .48),
    'Mistletoe': ('77a78b', .09, .45), 'Holly berry': ('af2943', .12, .27),
    'Old gold': ('bf873c', .64, .35), 'Champagne': ('ecc77c', .58, .28),
    'Parchment': ('eee0bb', .04, .70), 'Warm wax': ('ffe9a7', .01, .44),
    'Soft wax': ('fce0a1', .01, .37), 'Wax lip': ('ffcf82', .01, .31),
    'Melt pool': ('efac59', .0, .19), 'Set beeswax': ('f8dea8', .01, .40),
    'Cotton wick': ('422722', .0, .87),
    'Flame': ('ffac42', .0, .37), 'Candleheart': ('fff2ae', .0, .32),
    'Midnight': ('192d54', .04, .70), 'Lapis': ('304d79', .09, .58),
    'Linen': ('fff2d8', .01, .72), 'Cornflower': ('93c5cb', .13, .43),
    'Mulberry': ('562141', .05, .57), 'Damson': ('772953', .06, .52),
    'Rose satin': ('b44774', .13, .44), 'Peony': ('df7693', .15, .42),
    'Marzipan': ('f5b8bc', .12, .40), 'Rose gold': ('d9a16e', .63, .31),
    'Rose quartz': ('f38aa8', .20, .23), 'Garnet': ('a3265a', .24, .22),
    'Pearl': ('ffdfce', .21, .24),
}
UP = Vector((0, 0, 1))


def material(key):
    name = 'Wardrobe • ' + key
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    paint, metallic, roughness = PALETTE[key]
    srgb = [int(paint[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    linear = [c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in srgb]
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*linear, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = (*linear, 1)
    shader.inputs['Roughness'].default_value = roughness
    shader.inputs['Metallic'].default_value = metallic
    if key in ('Flame', 'Candleheart'):
        shader.inputs['Emission Color'].default_value = (*linear, 1)
        shader.inputs['Emission Strength'].default_value = .8 if key == 'Flame' else 1.2
    elif key in ('Soft wax', 'Wax lip', 'Melt pool'):
        shader.inputs['Emission Color'].default_value = (1, .31, .048, 1)
        shader.inputs['Emission Strength'].default_value = {
            'Soft wax': .09, 'Wax lip': .29, 'Melt pool': .52}[key]
    return mat


def radial(angle):
    return Vector((sin(angle), -cos(angle), 0))


def elliptical(rx, ry, angle, z):
    return Vector((rx * sin(angle), -ry * cos(angle), z))


class Meshwork:
    def __init__(self):
        self.vertices, self.polys, self.styles, self.smooth = [], [], [], []

    def vertex(self, co):
        self.vertices.append(tuple(co))
        return len(self.vertices) - 1

    def face(self, indices, style, smooth=False):
        self.polys.append(indices)
        self.styles.append(style)
        self.smooth.append(smooth)

    def done(self, name, socket):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.vertices, [], self.polys)
        mesh.update()
        styles = list(dict.fromkeys(self.styles))
        for style in styles:
            mesh.materials.append(material(style))
        for poly, style, smooth in zip(mesh.polygons, self.styles, self.smooth):
            poly.material_index = styles.index(style)
            poly.use_smooth = smooth
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        obj['socket'] = socket
        return obj

    def rings(self, rows, styles, smooth=True, caps=False):
        ids = [[self.vertex(point) for point in ring] for ring in rows]
        sides = len(ids[0])
        for j, (lower, upper) in enumerate(zip(ids, ids[1:])):
            for i in range(sides):
                k = (i + 1) % sides
                mat = styles(i, j) if callable(styles) else styles
                self.face((lower[i], lower[k], upper[k], upper[i]), mat, smooth)
        if caps:
            for ring, j, reverse in ((ids[0], 0, True), (ids[-1], len(ids)-2, False)):
                mat = styles(0, j) if callable(styles) else styles
                self.face(tuple(reversed(ring)) if reverse else tuple(ring), mat)

    def profile(self, rows, style, origin=(0, 0, 0), sides=32, smooth=True):
        center = Vector(origin)
        self.rings([[center + elliptical(rx, ry, t * tau / sides, z) for t in range(sides)]
                    for rx, ry, z in rows], style, smooth, True)

    def circlet(self, contour, style):
        rings = [[elliptical(rx, ry, i*tau/48, z) for i in range(48)] for rx, ry, z in contour]
        self.rings(rings + [rings[0]], style, True)

    def tube(self, pts, radii, style, sides=6, closed=False, smooth=True):
        pts = list(map(Vector, pts))
        radii = [radii] * len(pts) if isinstance(radii, (float, int)) else radii
        rings = []
        for i, point in enumerate(pts):
            a = pts[(i - 1) % len(pts)] if closed or i else point
            b = pts[(i + 1) % len(pts)] if closed or i < len(pts) - 1 else point
            tangent = (b-a).normalized()
            if i == 0:
                guide = Vector((1, 0, 0)) if abs(tangent.z) > .85 else UP
            else:
                guide = normal
            normal = (guide - tangent * tangent.dot(guide)).normalized()
            if normal.length < .01:
                guide = Vector((0, 1, 0)) if abs(tangent.y) < .85 else UP
                normal = (guide - tangent * tangent.dot(guide)).normalized()
            binormal = tangent.cross(normal)
            rings.append([point + radii[i] * (normal*cos(k*tau/sides) + binormal*sin(k*tau/sides))
                          for k in range(sides)])
        if closed:
            rings.append(rings[0])
        self.rings(rings, style, smooth, not closed)

    def bead(self, center, scales, style, sides=10):
        center = Vector(center)
        sx, sy, sz = scales
        self.rings([[center + Vector((sx*sin(t*tau/sides)*cos(lat), -sy*cos(t*tau/sides)*cos(lat),
                                      sz*sin(lat))) for t in range(sides)]
                    for lat in (-1.52, -1.05, -.52, 0, .52, 1.05, 1.52)], style, True, True)

    def band(self, rx, ry, z, radius, style, wave=lambda a: 0):
        self.tube([elliptical(rx, ry, a*tau/48, z+wave(a*tau/48)) for a in range(48)],
                  radius, style, 6, True)


def spangle(mesh, center, angle, width, height, style, points=4):
    """Ridged stamped star, framed by a bevel on every ray."""
    center = Vector(center)
    normal = radial(angle)
    side = Vector((cos(angle), sin(angle), 0))
    edge = []
    for i in range(points * 2):
        a = i*pi/points
        length = 1 if i % 2 == 0 else .30
        edge.append(mesh.vertex(center+side*(width*sin(a)*length)+UP*(height*cos(a)*length)))
    front = mesh.vertex(center+normal*.016)
    back = mesh.vertex(center-normal*.009)
    for i, j in zip(range(len(edge)), list(range(1, len(edge)))+[0]):
        mesh.face((front, edge[j], edge[i]), style)
        mesh.face((back, edge[i], edge[j]), style)


def leaf(mesh, start, end, lateral, width, rise, style, vein=None):
    start, end, lateral = Vector(start), Vector(end), Vector(lateral).normalized()
    ridge = start.lerp(end, .46) + UP*rise
    a, b = mesh.vertex(start), mesh.vertex(end)
    left = mesh.vertex(start.lerp(end, .45) + lateral*width + UP*rise*.25)
    right = mesh.vertex(start.lerp(end, .45) - lateral*width + UP*rise*.25)
    top, base = mesh.vertex(ridge), mesh.vertex(start.lerp(end, .5)-UP*.012)
    # Orient the crown of the leaf upwards, including the mirrored half.
    if (end-start).cross(lateral).z < 0:
        left, right = right, left
    for f in ((a,top,left),(left,top,b),(b,top,right),(right,top,a),
              (left,base,a),(b,base,left),(right,base,b),(a,base,right)):
        mesh.face(f, style)
    if vein:
        mesh.tube([start, ridge+UP*.001, end], [.003, .0045, .0015], vein, 4)


def gem(mesh, center, angle, width, height, depth, style):
    normal = radial(angle)
    side = Vector((cos(angle), sin(angle), 0))
    center = Vector(center)
    outline = [(0,-1),(.64,-.43),(1,.18),(.62,.60),(0,1),(-.62,.60),(-1,.18),(-.64,-.43)]
    edge = [mesh.vertex(center + side*x*width + UP*y*height) for x,y in outline]
    table = [mesh.vertex(center + side*x*width*.54 + UP*y*height*.60 + normal*depth)
             for x,y in outline]
    back = mesh.vertex(center-normal*.016)
    mesh.face(tuple(table), style)
    for i in range(8):
        j=(i+1)%8
        mesh.face((edge[i], edge[j], table[j]), style)
        mesh.face((edge[i], table[j], table[i]), style)
        mesh.face((back, edge[j], edge[i]), style)


def crown_lucia():
    m = Meshwork()
    m.circlet([(.467,.390,-.041),(.490,.412,-.027),(.492,.412,.041),(.478,.400,.065),
               (.417,.344,.065),(.383,.313,.044),(.390,.320,-.020)], 'Spruce')
    m.band(.485,.405,.005,.017,'Old gold')
    # Overlapping branches follow the circlet, with the upper rank pointing inward.
    for i in range(20):
        a = i*tau/20
        direction = radial(a)
        tangent = Vector((cos(a),sin(a),0))
        for rank in range(2):
            root = elliptical(.478,.399,a,.015+rank*.025)
            outward = (.068 if rank == 0 else -.02) * direction
            tip = root + tangent*(.182 if rank == 0 else .164) + outward + UP*(.040+rank*.037)
            leaf(m, root, tip, direction, .054-rank*.008,.027,
                 ('Laurel','Spruce','Mistletoe')[(i+rank)%3])
        if i % 4 == 2:
            base = elliptical(.498,.418,a,.060)
            for off,h in ((-.028,0),(.018,.018),(.024,-.015)):
                m.bead(base+tangent*off+direction*.012+UP*h,(.028,.026,.029),'Holly berry',8)
    for i, angle in enumerate((0, tau/5, 2*tau/5, 3*tau/5, 4*tau/5)):
        root = elliptical(.415,.342,angle,.055)
        height = (.29,.225,.255,.255,.225)[i]
        rad = .044
        m.profile([(.053,.053,-.019),(.061,.061,0),(.073,.073,.015),(.075,.075,.025),
                   (.050,.050,.030)], 'Old gold', root, 14)
        # A shallow bowl of liquid wax inside an uneven, warm rim. The soot-dark
        # tip meets the animated flame at its original pivot.
        rows = []
        for radius, level, uneven in ((.96,.017,0), (1,.04,0), (.99,height-.058,0),
                                     (1,height-.028,.35), (1.04,height-.014,1),
                                     (.86,height-.013,1), (.62,height-.023,.35),
                                     (.10,height-.025,0)):
            ring = []
            for k in range(18):
                a = tau*k/18
                scallop = .006*sin(3*a+i) + .0035*cos(5*a-i)
                ring.append(root + elliptical(rad*radius,rad*radius,a,level+uneven*scallop))
            rows.append(ring)
        bands = ('Warm wax','Warm wax','Soft wax','Wax lip','Wax lip','Melt pool','Melt pool')
        m.rings(rows, lambda side,band: bands[band], True, True)
        m.tube([root+UP*(height-.027), root+UP*(height-.008),
                root+UP*height+radial(i)*.002], [.0045,.004,.0025], 'Cotton wick', 7)
        for j in range(3):
            a = j*2.07 + i*.8
            length = (.050,.095,.032)[(j+i)%3] * (.86+.25*sin(2*i+j))
            points = []
            for t in (0,.10,.31,.72,1):
                r = radial(a + .20*sin(i+j+.5)*(1-t)**2)
                points.append(root + r*rad*.98 + UP*(height-.018-length*(1-t)))
            m.tube(points, [.0015,.009,.006,.0075,.012], 'Set beeswax', 8)
        # Leaning silhouettes and nested teardrops keep the five flames individually readable.
        flame = Meshwork()
        lean = Vector((.017*sin(i+1),.012,0))
        for size, tall, material_key, offset in ((.034,.113,'Flame',Vector((0,0,0))),
                                                  (.018,.071,'Candleheart',Vector((0,-.020,0)))):
            shape = [(0,.20),(.17,.81),(.37,1),(.65,.58),(1,.035)]
            flame.rings([[root + UP*(height+t*tall) + offset + lean*t*t +
                      elliptical(size*k,size*.72*k,j*tau/9,0) for j in range(9)] for t,k in shape],
                    material_key, True, True)
        tongue = flame.done(f'Lucía · Candle {i+1}', 'Head')
        tongue['motion'] = 'candle'
        tongue['motionGroup'] = f'Candle {i+1}'
        tongue['motionPivot'] = tuple(root + UP*height)
        tongue['candleIndex'] = i
    spangle(m,(0,-.447,.041),0,.084,.090,'Champagne',8)
    m.bead((0,-.463,.041),(.023,.014,.023),'Cornflower')
    return m.done('Lucía · Candlemas wreath','Head')


def robe_lucia():
    m=Meshwork()
    # Eight gored folds expand toward the uneven hem of the choir cape.
    angles = [k*tau/64 for k in range(64)]
    def robe_point(a, rx, ry, z, wave):
        fold = wave*(.3+.7*cos(8*a))
        return elliptical(rx+fold, ry+fold, a, z+wave*.45*cos(8*a))
    profile = [(.497,.391,-.039,.018),(.526,.421,-.022,.023),(.526,.424,.002,.022),
               (.50,.408,.115,.014),(.47,.387,.255,.007),(.478,.390,.390,.004),(.461,.372,.50,0)]
    m.rings([[robe_point(a,rx,ry,z,w) for a in angles] for rx,ry,z,w in profile],
            lambda i,j: 'Old gold' if j==1 else ('Lapis' if (i//4)%4==1 else 'Midnight'), True)
    # Scalloped ivory yoke is separately cut, its bottom rolled over the blue cloth.
    def collar(a, t):
        z = .538*(1-t) + (.248-.028*cos(8*a)-.036*cos(a)**4)*t
        drape = .006*t*cos(8*a)
        return elliptical(.474+.046*sin(t*pi/2)+drape, .386+.045*sin(t*pi/2)+drape, a, z)
    steps=[1,.97,.88,.72,.40,0]
    m.rings([[collar(a,t) for a in angles] for t in steps],
            lambda i,j: 'Champagne' if j==1 else ('Parchment' if (i//4)%4==2 else 'Linen'), True)
    m.tube([collar(a,0) for a in angles],.013,'Old gold',6,True)
    # Two embroidered sapphire stolæ lie on top of the yoke and follow its curved surface.
    for sign in (-1,1):
        rows = []
        for t in (1,.88,.66,.4,0):
            row = []
            for k in range(5):
                a=sign*.46 + (k-2)*.062
                row.append(collar(a,t)+radial(a)*.009)
            rows.append([m.vertex(p) for p in row])
        for j in range(len(rows)-1):
            for i in range(4):
                m.face((rows[j][i],rows[j][i+1],rows[j+1][i+1],rows[j+1][i]),
                       'Champagne' if i in (0,3) else 'Lapis',True)
        a=sign*.46
        spangle(m,collar(a,.77)+radial(a)*.020,a,.026,.033,'Champagne')
    for a in (0, pi):
        center=collar(a,.50)+radial(a)*.018
        spangle(m,center,a,.072,.077,'Old gold',8)
        gem(m,center+radial(a)*.017,a,.018,.027,.009,'Cornflower')
    return m.done('Lucía · Starfall choir mantle','Body')


def build_lucia():
    return crown_lucia(), robe_lucia(), chapel_skirt()


def silk_ribbon(m, path, widths, width_axis, color):
    """Cut ribbon with a raised satin ridge; a narrow turned hem catches light."""
    sections=[]
    for i,p in enumerate(path):
        side = Vector(width_axis[i]).normalized()
        p = Vector(p)
        axis = (Vector(path[min(i+1,len(path)-1)])-Vector(path[max(i-1,0)])).normalized()
        normal = axis.cross(side).normalized()
        w = widths[i]
        sections.append([p-side*w,p+normal*w*.17,p+side*w,p-normal*w*.11])
    m.rings(sections,color,True,True)
    m.tube([ring[0] for ring in sections],.0032,'Rose gold',4)


def crown_sylvie():
    m=Meshwork()
    m.circlet([(.457,.378,-.043),(.478,.402,-.036),(.482,.405,-.012),(.483,.406,.034),
               (.471,.392,.059),(.439,.363,.064),(.431,.356,.046),(.434,.361,-.026)], 'Damson')
    m.band(.476,.398,-.025,.011,'Rose gold')
    m.band(.477,.400,.045,.012,'Rose gold')
    # Five progressively taller marquise settings follow the curve of the forehead.
    for k in range(-2,3):
        a=k*.345
        h=(.115,.165,.231)[2-abs(k)]
        w=(.043,.053,.071)[2-abs(k)]
        center=elliptical(.484,.409,a,.052+h*.52)
        normal=radial(a)
        tangent=Vector((cos(a),sin(a),0))
        # Swept prongs mount every jewel and form a second open arch around it.
        for sign in (-1,1):
            path=[]
            for t in (0,.15,.33,.50,.68,.86,1):
                breadth = (.33+sin(t*pi)*.88)*(1-t**7)
                x = sign*w*1.32*breadth
                p = center+tangent*x+UP*((t-.5)*h*1.18) + normal*(.008 + .024*sin(t*pi))
                path.append(p)
            m.tube(path,[.010,.012,.013,.011,.009,.007,.004],'Rose gold',6)
        gem(m,center+normal*.018,a,w,h*.50,.024,'Rose gold')
        gem(m,center+normal*.031,a,w*.78,h*.41,.025,
            'Rose quartz' if k%2==0 else 'Garnet')
        m.bead(center+normal*.009+UP*h*.64,(.014,.014,.016),'Pearl',8)
    for i in range(-3,3):
        a=(i+.5)*.345
        m.bead(elliptical(.486,.412,a,.044),(.019,.019,.019),'Pearl',8)
    # A dancer's bow finishes the back, with a soft fold and wire-thin edging.
    for sign in (-1,1):
        curve=[(0,.406,.049),(.073,.431,.103),(.191,.440,.151),(.239,.434,.119),
               (.214,.442,.066),(.115,.446,.053),(.022,.424,.055)]
        path=[(sign*x,y,z) for x,y,z in curve]
        silk_ribbon(m,path,[.014,.036,.047,.049,.040,.030,.015],[(.12,0,1)]*len(path),'Peony')
        tail=[(sign*.013,.423,.044),(sign*.053,.448,.008),(sign*.116,.462,-.036),
              (sign*.135,.434,-.072),(sign*.171,.403,-.106)]
        ribbon=Meshwork()
        silk_ribbon(ribbon,tail,[.016,.032,.041,.040,.029],[(1,.20,-.18)]*len(tail),'Rose satin')
        tip=ribbon.done(f'Sylvie · satin ribbon {sign}','Head')
        moving_detail([tip], 'ribbon', tail[0], f'BowTail{sign}', candleIndex=int(sign>0))
    m.bead((0,.440,.060),(.048,.030,.037),'Marzipan')
    return m.done('Sylvie · Sugar-plum diadem','Head')


def flower(m, center, angle, radius, petal_color):
    center=Vector(center); normal=radial(angle)
    side=Vector((cos(angle),sin(angle),0))
    for i in range(5):
        a=tau*i/5
        direction=side*sin(a)+UP*cos(a)
        across=side*cos(a)-UP*sin(a)
        base=center+normal*.006
        rim=[base,center+direction*radius*.42+across*radius*.27,
             center+direction*radius*.82+across*radius*.25+normal*.008,
             center+direction*radius+normal*.010,
             center+direction*radius*.82-across*radius*.25+normal*.008,
             center+direction*radius*.42-across*radius*.27]
        ridge=m.vertex(center+direction*radius*.60+normal*.026)
        edge=[m.vertex(pt) for pt in rim]
        for j in range(len(edge)):
            m.face((ridge,edge[j],edge[(j+1)%len(edge)]),petal_color)
    m.bead(center+normal*.029,(radius*.18,radius*.17,radius*.18),'Champagne',8)


def dress_sylvie():
    m=Meshwork()
    angles=[k*tau/64 for k in range(64)]
    # The underskirt is pleated damson taffeta. The lining closes the silhouette
    # when the player sees it from below while the semibot crouches or tumbles.
    hem=lambda a: .016*cos(12*a)
    def underskirt(a,row):
        rx,ry,z,spread,scallop=row
        gathered=spread*cos(12*a)
        return elliptical(rx+gathered,ry+gathered,a,z+scallop*hem(a))
    rows=[(.461,.377,.105,0,0),(.516,.425,.032,.010,.5),
          (.587,.481,-.030,.014,.8),(.588,.482,-.013,.014,.8),
          (.557,.458,.043,.014,.6),(.514,.419,.108,.010,.35),(.456,.368,.160,.003,0)]
    m.rings([[underskirt(a,row) for a in angles] for row in rows],
            lambda i,j: 'Marzipan' if j==2 else ('Mulberry' if j<2 else 'Peony'),True)
    # Individually sculpted petals: a quilted central ridge, turned edge and
    # triangular taper. The alternating layers give depth from every azimuth.
    for tier in range(2):
        count = 12 if tier == 0 else 10
        for i in range(count):
            angle=(i+.5*tier)*tau/count
            style = ('Rose satin','Peony')[i%2] if tier==0 else ('Rose satin','Damson')[i%2]
            def petal(t,v):
                widths=(.40,.68,.84,.86,.70,.38,.028)
                w=widths[t]
                s=t/(len(widths)-1)
                az=angle+v*w*pi/count
                anchor=.452
                rx=anchor + ((.160 if tier==0 else .137) * sin(s*pi*.50)) + .005*tier
                ry=.364 + ((.143 if tier==0 else .120) * sin(s*pi*.50)) + .005*tier
                ridge=(1-abs(v))*.023*sin(s*pi)
                z=.139+.051*tier-(.166 if tier==0 else .136)*s
                z+=.026*(1-v*v)*sin(s*pi)-.015*(abs(v)**2)*sin(s*pi)
                return elliptical(rx+ridge, ry+ridge, az, z)
            strips=[[m.vertex(petal(t,v)) for v in (-1,-.50,0,.50,1)] for t in range(7)]
            for t in range(6):
                for v in range(4):
                    m.face((strips[t][v],strips[t+1][v],strips[t+1][v+1],strips[t][v+1]),style,True)
            # A pale slip, revealed at the turn of each petal, and a stitched vein.
            edge=[petal(t,-1) for t in range(7)]+[petal(t,1) for t in reversed(range(7))]
            m.tube(edge,.0055,'Marzipan' if tier==0 else 'Peony',5,True)
            if tier:
                m.tube([petal(t,0)+UP*.002 for t in range(1,7)],
                       [.0055,.005,.004,.0035,.0024,.0015],'Rose gold',4)
    # A boned velvet bodice flares into the shoulders. The neckline forms a
    # shallow petal dip under the throat, repeating the skirt motif.
    def bodice(a,t):
        rx=.464+.038*t-.015*sin(pi*t)
        ry=.374+.038*t-.012*sin(pi*t)
        z=.137 + (.40-.061*cos(a)**6)*t
        return elliptical(rx,ry,a,z)
    m.rings([[bodice(a,t) for a in angles] for t in (0,.2,.55,.87,1)],
            lambda i,j:'Damson' if ((i+4)//8)%2==0 else 'Mulberry',True)
    m.tube([bodice(a,1) for a in angles],.012,'Rose gold',6,True)
    for a in (-.93,-.47,.47,.93,pi-.64,pi+.64):
        m.tube([bodice(a,t)+radial(a)*.003 for t in (.03,.35,.70,.99)],
               [.008,.007,.005,.0035],'Rose satin',5)
    m.profile([(.465,.376,.122),(.475,.387,.133),(.476,.387,.170),(.468,.379,.181)],'Peony')
    for a in (0,pi):
        flower(m,bodice(a,.09)+radial(a)*.028,a,.068,'Marzipan')
        for j in range(2):
            for sign in (-1,1):
                pts=[]
                for t in (0,.5,1):
                    x=sign*.20*(1-2*t)
                    aa=a+x
                    pts.append(bodice(aa,.23+j*.26+t*.24)+radial(aa)*(.008+.006*(1-abs(2*t-1))))
                m.tube(pts,.0075,'Rose gold',5)
    return m.done('Sylvie · Petal tutu and dance bodice','Body')


def build_sylvie():
    return crown_sylvie(), dress_sylvie(), ballet_skirt()


def chapel_skirt():
    """Separate lower-hull vestment. Coordinates are metres at Body Bottom."""
    m=Meshwork()
    angles=[i*tau/96 for i in range(96)]
    def silk(a,t):
        # Travel from the open waist to the hem. A longer rear fall and slightly
        # heavier lower pleats give the robe weight without covering the feet.
        folds=(.003+.009*t)*(.5+.5*cos(12*a))
        flare=.041*t**1.2
        r=.306+folds+flare
        z=.272-(.281+.035*(1-cos(a))+.007*cos(6*a))*t
        return elliptical(r,r+.010*t,a,z)
    ts=(1,.976,.956,.934,.913,.84,.55,.17,.06,0)
    m.rings([[silk(a,t) for a in angles] for t in ts],
            lambda i,j: 'Champagne' if j in (0,3) else 'Lapis' if j in (1,2) or (i//4)%4==0 else 'Midnight',
            True)
    m.tube([silk(a,0) for a in angles],.0045,'Lapis',5,True)
    m.tube([silk(a,1) for a in angles],.005,'Old gold',5,True)
    for i in range(12):
        a=tau*i/12
        n=radial(a)
        mid = silk(a,.79)+n*.003
        spangle(m,mid,a,.014 if i%2 else .023,.019 if i%2 else .029,'Champagne',4)
        if i%2==0:
            for side in (-1,1):
                a2=a+side*.10
                m.bead(silk(a2,.80)+radial(a2)*.003,(.004,.004,.004),'Cornflower',7)
    # Two narrow choir ribbons descend the back of the robe. They are sewn to
    # this hull so the tails cannot be stranded when the avatar crouches.
    for sign in (-1,1):
        strips=[]
        for t in (.94,.83,.60,.40,.18,0):
            row=[]
            for delta in (-.045,-.032,.032,.045):
                a=pi+sign*(.11+.10*t)+delta
                p=silk(a,t)+radial(a)*.008
                row.append(m.vertex(p))
            strips.append(row)
        for j in range(len(strips)-1):
            for k in range(3):
                m.face((strips[j][k],strips[j][k+1],strips[j+1][k+1],strips[j+1][k]),
                       'Champagne' if k!=1 else 'Lapis',True)
    return m.done('Lucía · Processional hem','Waist')


def ballet_skirt():
    """Petalled bell skirt on the independently animated Body Bottom."""
    m=Meshwork()
    angles=[i*tau/96 for i in range(96)]
    def silk(a,t):
        pleat=(.003+.009*t)*(.5+.5*cos(16*a))
        flare=.133*t**1.8
        r=.305+pleat+flare
        # The opening closes just above the leg pivot. The flared edge passes
        # below the tips of the stock arms at the sides in the neutral stance.
        return elliptical(r,r+.008*t,a,.272-.322*t+.005*t*cos(16*a))
    rows=[.965,1,.987,.953,.89,.66,.34,.11,0]
    m.rings([[silk(a,t)-radial(a)*(.022 if j==0 else 0) for a in angles]
             for j,t in enumerate(rows)],
            lambda i,j: 'Marzipan' if j==1 else ('Rose satin' if j==3 else
                                                   'Damson' if (i//3)%2 else 'Mulberry'),True)
    def petal(a,t,v):
        widths=(.58,.80,.97,.99,.90,.73,.49,.05)
        s=t/7
        az=a+v*widths[t]*pi/9
        # A sculpted centre crease lifts the two broad panels off the lining.
        p=silk(az,s*.95)+radial(az)*(.009+.021*(1-v*v)*sin(s*pi))
        p.z += .012*(1-v*v)*sin(s*pi)+.020*v*v*sin(s*pi)
        return p
    for i in range(9):
        a=tau*i/9
        strips=[[m.vertex(petal(a,t,v)) for v in (-1,-.5,0,.5,1)] for t in range(8)]
        for t in range(7):
            for v in range(4):
                m.face((strips[t][v],strips[t+1][v],strips[t+1][v+1],strips[t][v+1]),
                       ('Peony' if i%3 else 'Rose satin'),True)
        edge=[petal(a,t,-1) for t in range(8)]+[petal(a,t,1) for t in reversed(range(8))]
        m.tube(edge,.0038,'Marzipan',5,True)
        p=petal(a,5,0)+radial(a)*.003
        spangle(m,p,a,.012,.017,'Pearl',4)
        # Short sprays of couching follow the radial flare toward each gem.
        for sign in (-1,1):
            m.tube([petal(a,2,sign*.67)+radial(a)*.003,
                    petal(a,3,sign*.45)+radial(a)*.003,
                    petal(a,4,sign*.20)+radial(a)*.003,p],
                   [.0032,.0026,.0022,.0015],'Rose gold',4)
    return m.done('Sylvie · Sugar blossom bell skirt','Waist')
