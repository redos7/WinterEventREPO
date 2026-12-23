"""Clementine from the New Year fruit bowl, Bijou off the tree and Dasha with her two smaller selves."""
from math import cos, pi, sin, sqrt, tau

import bpy
from mathutils import Vector

from footwear import SOLE, cuff, upper, welt
from ladies_cozy import bow
from mens import Atelier, arc_points, moving_detail
from newyear_wild import band, blade, cowl, lerp_rows, rounded, sheet
from staff_dj import diffuser
from staff_dj_duo import plaque
from winter_men import paints, ring_xz

# The head fitting is narrower than it is tall. Round things there need this much more width.
ROUND = 1.18


def leaf(w, root, tip, half, bend, mats, axis):
    """A glossy leaf with a raised midrib, arched by `bend` at its middle."""
    a, b, k = Vector(root), Vector(tip), Vector(bend)
    path = [a.lerp(b, i/6)+k*sin(pi*i/6) for i in range(7)]
    blade_ = blade(w, 'glossy leaf', path, [(0,.01,.008),(.12,half*.55,.011),(.42,half,.012),(.75,half*.62,.01),(1,.004,.003)],
                   mats[0], axis, 8)
    along = (b-a).normalized()
    across = Vector(axis)
    up = along.cross((across-across.dot(along)*along).normalized())
    ribs = [w.cord('leaf midrib', [v+up*side*.011 for v in path[:-1]], lambda t: .009-.006*t, mats[1], 4) for side in (-1,1)]
    return [blade_, *ribs]


def blossom(w, center, normal, r, petal, heart, count=5):
    """Cupped petals around a bright eye, facing along `normal`."""
    n = Vector(normal).normalized()
    c = Vector(center)
    side = Vector((0,0,1)).cross(n)
    side = side.normalized() if side.length > .1 else Vector((1,0,0))
    rise = n.cross(side)
    made = []
    for i in range(count):
        a = tau*i/count
        d = rise*cos(a)+side*sin(a)
        made.append(blade(w, 'petal', [c+d*r*.1, c+d*r*.55+n*r*.12, c+d*r+n*r*.26],
                    [(0,r*.16,r*.1),(.5,r*.37,r*.12),(1,r*.17,r*.05)], petal, side*cos(a)-rise*sin(a), 6))
    made.append(w.orb('blossom eye', c+n*r*.2, (r*.24,)*3, heart, 8))
    return made


def fruit(w, center, r, p):
    """A whole mandarin with its button of leaves."""
    x, y, z = center
    made = [w.lathe('mandarin', [(z+r*h, r*k, r*k) for h, k in ((-.82,.12),(-.8,.42),(-.6,.79),(-.22,1),(.2,1),(.58,.8),(.76,.45),(.7,.12))],
                    p['peel'], lambda u, v, h, a: (x+u, y+v, h), 18)]
    for i in range(5):
        a = tau*i/5+.3
        made.append(blade(w, 'button leaf', [(x,y,z+r*.7),(x+r*.3*sin(a),y-r*.3*cos(a),z+r*.8),(x+r*.55*sin(a),y-r*.55*cos(a),z+r*.72)],
                          [(0,r*.1,r*.05),(.5,r*.16,r*.05),(1,.003,.003)], p['leaf'], (cos(a),sin(a),0), 7))
    return made


def slice_bonnet(w, p):
    cx, cy, cz = 0, -.12, .335
    R, X = .455, ROUND
    def disc(rows, mat, label, count=72):
        # Rows run from front to back: depth and radius.
        w.rings(label, [[(cx-X*r*sin(tau*i/count), cy+d, cz+r*cos(tau*i/count)) for i in range(count)] for d, r in reversed(rows)], mat)
    peel = [(-.03,R-.045),(-.04,R-.02),(-.026,R+.004),(.03,R+.02),(.13,R+.01),(.25,R-.05),(.37,R-.155),(.45,R-.275),(.49,R-.39),(.495,.02)]
    disc(peel, p['peel'], 'mandarin peel')
    disc([(-.034,.02),(-.034,R-.04),(0,R-.03)], p['pith'], 'white pith')
    segments = 10
    for i in range(segments):
        a = tau*(i+.5)/segments
        half = pi/segments
        outline = [(.075,0),(.15,-half*.62),(.28,-half*.79),(.355,-half*.78),(.388,-half*.58),(.399,-half*.2),
                   (.399,half*.2),(.388,half*.58),(.355,half*.78),(.28,half*.79),(.15,half*.62)]
        pts = [(X*r*sin(a+d), r*cos(a+d)) for r, d in outline]
        mx, mz = X*.27*sin(a), .27*cos(a)
        plaque(w, 'juicy segment', [(u-mx, v-mz) for u, v in pts], (cx+mx, cy-.034, cz+mz), .026, p['juice'])
        for k in (-.42,0,.42):
            w.cord('juice cell', [(cx+X*r*sin(a+k*half*f), cy-.061, cz+r*cos(a+k*half*f)) for r, f in ((.16,.6),(.25,.95),(.34,1.05))],
                   lambda t: .003+.007*sin(pi*t), p['gleam'], 5)
    for i in range(84):
        t = (i+.5)/84
        d, r = .06+.42*t**.8, 0
        r = lerp_rows(peel, d)[0]
        a = tau*i*.38197
        w.orb('peel pore', (cx+X*r*sin(a), cy+d, cz+r*cos(a)), (.011,.009,.009), p['zest'], 5)
    for i in range(6):
        a = tau*i/6
        blade(w, 'calyx', [(0,cy+.485,cz),(.07*sin(a),cy+.507,cz+.06*cos(a)),(.13*sin(a),cy+.485,cz+.11*cos(a))],
              [(0,.03,.012),(.5,.034,.012),(1,.004,.003)], p['leaf'], (cos(a),0,-sin(a)), 7)
    w.orb('calyx button', (0,cy+.51,cz), (.04,.02,.034), p['vein'], 9)
    root = (.03,.02,.77)
    sprig = [w.cord('twig', rounded([root,(.035,.01,.83),(.065,0,.885)]), .018, p['twig'], 8)]
    for tip, half, bend, axis in (((-.33,-.04,.93),.098,(-.0,-.02,.075),(0,1,.1)), ((.4,-.02,.88),.108,(0,-.02,.085),(0,1,-.1)),
                                  ((.12,.23,.97),.08,(0,0,.05),(1,0,0))):
        sprig += leaf(w, (.04,.01,.83), tip, half, bend, (p['leaf'],p['vein']), axis)
    sprig += blossom(w, (.03,-.045,.86), (0,-1,.35), .085, p['petal'], p['star'])
    moving_detail(sprig, 'plume', root, 'LeafSprig')


def clementine_head(w, p):
    w.lathe('pith cap', [(-.032,.508,.43),(.02,.522,.441),(.1,.482,.405),(.18,.36,.3),(.225,.18,.15),(.235,.02,.018)], p['pith'], count=44)
    w.lathe('leaf green band', [(-.034,.52,.44),(-.026,.537,.455),(.028,.533,.452),(.038,.516,.437)], p['leaf'], count=44)
    slice_bonnet(w, p)
    for k in range(-4, 5):
        a = k*.34
        x, y = .545*sin(a), -.462*cos(a)
        if k % 2:
            z = .03
            for s in (-1, 1):
                leaf(w, (x,y,z), (x+s*.115*cos(a),y+s*.095*sin(a)-.03,z+.052), .042, (0,-.012,.012), (p['leaf'],p['vein']), (0,0,1))
        else:
            blossom(w, (x,y-.004,.032), (sin(a),-cos(a),.15), .088 if k else .11, p['petal'], p['star'])
    for s in (-1, 1):
        w.orb('sunny cheek', (s*.4,-.392,-.44), (.092,.05,.045), p['blush'], 12)


def clementine_body(w, p):
    rows = [(-.03,.472,.386),(.06,.496,.405),(.2,.511,.42),(.34,.5,.41),(.44,.452,.37),(.49,.41,.335)]
    def lobes(x, y, z, a):
        k = .955+.05*abs(cos(6*a))**.55
        return x*k, y*k, z
    w.lathe('segmented bodice', rows, p['flesh'], lobes, 120)
    for i in range(12):
        a = tau*(i+.5)/12
        w.cord('pith seam', [((rx*.957+.004)*sin(a), -(ry*.957+.004)*cos(a), z) for z, rx, ry in rows[:-1]], .01, p['pith'], 6)
    w.lathe('blossom hem', [(-.034,.48,.394),(-.028,.497,.408),(.012,.501,.411),(.018,.487,.4)], p['petal'], count=48)
    for layer, (count, reach, z, drop) in enumerate(((11,.27,.45,.135),(11,.2,.485,.06))):
        for i in range(count):
            a = tau*(i+.5*layer)/count
            d = Vector((sin(a), -.83*cos(a), 0))
            leaf(w, d*.4+Vector((0,0,z)), d*(.4+reach)+Vector((0,0,z-drop)), .098-.016*layer, (0,0,.045),
                 (p['moss'] if layer else p['leaf'], p['vein']), (cos(a),sin(a),0))
    w.lathe('collar stem', [(.45,.43,.355),(.48,.452,.373),(.525,.448,.37),(.545,.42,.347)], p['moss'], count=40)
    blossom(w, (0,-.487,.372), (0,-1,.1), .115, p['petal'], p['star'], 6)
    a = -.62
    c = Vector((.505*sin(a), -.416*cos(a), .165))
    n = Vector((sin(a), -cos(a), 0))
    side = Vector((cos(a), sin(a), 0))
    for r, lift, mat in ((.088,.026,'sky'), (.07,.03,'petal'), (.062,.034,'sky')):
        w.rings('fruit sticker', [[c+n*h-side*r*k*sin(tau*i/28)+Vector((0,0,.76*r*k*cos(tau*i/28))) for i in range(28)]
                for h, k in ((0,1),(lift,1),(lift+.002,.96))], p[mat])
    star = [c+n*.038+side*(.042 if i % 2 == 0 else .018)*sin(pi*i/5)+Vector((0,0,(.038 if i % 2 == 0 else .016)*cos(pi*i/5))) for i in range(10)]
    w.mesh('sticker star', [c+n*.043, *star], [(0,1+(i+1)%10,1+i) for i in range(10)], p['star'])

    pivot = (0,.405,.455)
    before = set(bpy.context.scene.objects)
    cx, cy, cz = 0, .575, .165
    for x, y, z, r in ((-.115,.565,.075,.118),(.115,.575,.08,.12),(0,.6,.215,.115),(.02,.53,.0,.09),(-.02,.51,.18,.095)):
        fruit(w, (x,y,z), r, p)
    def net(a, t):
        z = -.055+.43*t
        r = lerp_rows([(0,.06),(.1,.175),(.3,.262),(.52,.255),(.72,.165),(.88,.05),(1,.038)], t)[0]
        return cx+r*sin(a), cy-.075*max(0,t-.72)/.28-.79*r*cos(a), z
    for k in range(11):
        for s in (-1, 1):
            w.cord('red string net', [net(tau*k/11+s*1.45*t/22*1.3, t/22) for t in range(23)], .0085, p['string'], 5)
    w.cord('drawn neck', [net(tau*i/20,.9) for i in range(21)], .017, p['string'], 6)
    for s in (-1, 1):
        w.cord('string handle', rounded([net(0,.92),(s*.07,.49,.42),(s*.045,.43,.475),(0,.405,.47)]), .014, p['string'], 7)
    plaque(w, 'fruit seller tag', [(-.055,-.04),(.055,-.04),(.055,.03),(.03,.045),(-.03,.045),(-.055,.03)], (.0,.6,.33), .012, p['petal'], 1)
    w.star('tag star', 0, .601, .33, .026, .011, 5, p['star'])
    moving_detail(set(bpy.context.scene.objects)-before, 'BagCharm', pivot, 'StringBag', motionAxis=(0,-1,0))
    for s in (-1, 1):
        band(w, 'bag strap', arc_points(17, lambda t: (s*(.03+.33*t), .39-.02*t-.75*max(0,t-.5)**1.5, .46+.045*sin(pi*t))), (0,.4,1), .02, .01, p['string'])


def clementine_waist(w, p):
    def plump(x, y, z, a):
        k = .93+.085*abs(cos(5*a))**.5
        return x*k, y*k, z
    w.lathe('glowing segments', [(-.115,.27,.27),(-.112,.33,.33),(-.075,.392,.392),(.0,.419,.419),(.09,.402,.402),(.18,.355,.355),(.25,.318,.318)],
            p['juice'], plump, 120)
    count = 8
    rows = [(0,.332,.262),(.16,.366,.2),(.36,.415,.122),(.56,.452,.05),(.74,.485,.0),(.88,.528,-.02),(1,.575,-.006)]
    for i in range(count):
        middle = tau*(i+.5)/count
        def lay(u, v, inner):
            r, z = lerp_rows(rows, v)
            half = pi/count*lerp_rows([(0,1.02),(.2,.98),(.45,.86),(.7,.62),(.88,.31),(1,.03)], v)[0]
            a = middle+(2*u-1)*half
            # The lining moves from behind the peel to beneath it as the tip curls up.
            r += .012*cos((2*u-1)*pi/2)+(.024*v*v-.017 if inner else 0)
            return r*sin(a), -r*cos(a), z-(.014*v if inner else 0)
        columns, steps = 8, 14
        outer = [lay(c/columns, q/steps, False) for q in range(steps+1) for c in range(columns+1)]
        inner = [lay(c/columns, q/steps, True) for q in range(steps+1) for c in range(columns+1)]
        n, m = columns+1, len(outer)
        # v grows downwards here, hence the reversed winding.
        faces = [(q*n+c, (q+1)*n+c, (q+1)*n+c+1, q*n+c+1) for q in range(steps) for c in range(columns)]
        faces += [tuple(m+k for k in reversed(f)) for f in list(faces)]
        rim = [c for c in range(n)]+[q*n+columns for q in range(1,steps+1)]+[steps*n+c for c in range(columns-1,-1,-1)]+[q*n for q in range(steps-1,0,-1)]
        faces += [(rim[k], rim[(k+1)%len(rim)], m+rim[(k+1)%len(rim)], m+rim[k]) for k in range(len(rim))]
        petal = w.mesh('curled peel', outer+inner, faces, p['peel'], True)
        petal.data.materials.append(p['pith'])
        for k, poly in enumerate(petal.data.polygons):
            poly.material_index = int(k >= steps*columns)
        for k in range(7):
            x, y, z = lay(.28+.44*((k*.618) % 1), .1+.11*k, False)
            w.orb('skirt pore', (x,y,z), (.009,.009,.008), p['zest'], 5)
    w.lathe('leaf sash', [(.214,.338,.338),(.222,.352,.352),(.262,.341,.341),(.272,.324,.324)], p['leaf'], count=44)
    for i in range(16):
        a = tau*i/16
        blossom(w, (.352*sin(a),-.352*cos(a),.243), (sin(a),-cos(a),.1), .036, p['petal'], p['star']) if i % 2 == 0 else \
            w.orb('sash bud', (.352*sin(a),-.352*cos(a),.243), (.014,.014,.014), p['vein'], 7)


def clementine():
    w = Atelier('Clementine')
    p = paints(w.name, {'peel':('ff8412',.04,.48), 'zest':('e2650a',.04,.55), 'flesh':('ffa737',.03,.5),
        'pith':('fff0d2',.02,.7), 'petal':('fffaf0',.02,.6), 'leaf':('1f7a3d',.06,.42), 'moss':('57a743',.05,.5),
        'vein':('a5d76a',.04,.5), 'twig':('6b4a2c',.02,.7), 'string':('d9203c',.05,.55), 'sky':('2459c4',.08,.35),
        'blush':('ff9c7a',.02,.7)})
    p['juice'] = diffuser('Clementine / lit juice','ff9a2b',.72)
    p['gleam'] = diffuser('Clementine / bright cells','ffd27a',.95)
    p['star'] = diffuser('Clementine / pollen gold','ffdf5e',1.05)
    clementine_head(w, p)
    w.socket = 'Body'
    clementine_body(w, p)
    w.socket = 'Waist'
    clementine_waist(w, p)
    for s, w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w, 'orange sole', .076, .158, .063, SOLE, p['peel'], .018)
        upper(w, 'pith boot', [(-.533,.074,.154,.061,.006),(-.508,.071,.147,.059,.009),(-.478,.055,.088,.054,.004),
              (-.435,.05,.056,.051),(-.33,.065,.067,.065)], p['petal'])
        upper(w, 'peel toe cap', [(-.531,.0755,.1565,.02,.006),(-.508,.0725,.1495,.015,.009),(-.489,.06,.117,.01,.006)], p['peel'])
        cuff(w, 'leaf cuff', -.352, .03, .069, p['leaf'], .004)
        for i in range(7):
            a = tau*i/7
            leaf(w, (.068*sin(a),-.068*cos(a),-.335), (.108*sin(a),-.108*cos(a),-.402), .024, (.012*sin(a),-.012*cos(a),.006),
                 (p['leaf'],p['vein']), (cos(a),sin(a),0))
        for i in range(3):
            w.cord('leafy lacing', [(q*.036,-.058-.006*i*0,-.45+.022*i+q*.007*(-1)**i) for q in (-1,1)], .005, p['moss'], 5)
        blossom(w, (0,-.082,-.345), (0,-1,.2), .032, p['petal'], p['star'])


def star_dish(w, angle, center_z, R, r, depth, p):
    """The silvered starburst pressed into an antique bauble."""
    n = Vector((sin(angle), -cos(angle), 0))
    side = Vector((cos(angle), sin(angle), 0))
    up = Vector((0,0,1))
    c = Vector((0,0,center_z))
    face = sqrt(R*R-r*r)
    def at(rho, a, lift=0):
        return c+n*(face-depth*(1-rho/r)+lift)+rho*(side*sin(a)+up*cos(a))
    w.cord('gold bezel', [at(r*1.01, tau*i/48, .006) for i in range(49)], .0125, p['gold'], 8)
    w.cord('pearl bezel', [at(r*.9, tau*i/48, .004) for i in range(49)], .005, p['mica'], 5)
    rays = 16
    for i in range(rays):
        a = tau*i/rays
        long = i % 2 == 0
        reach = r*(.86 if long else .6)
        mat = p['lamp'] if long else p['aqua']
        half = .15 if long else .13
        verts = [at(.018,a,.003), at(reach*.42,a-half*1.25,.004), at(reach,a,.004), at(reach*.42,a+half*1.25,.004), at(reach*.42,a,.019)]
        w.mesh('starburst ray', verts, [(0,4,1),(1,4,2),(2,4,3),(3,4,0)], mat)
        if not long:
            x = at(r*.77, a, .004)
            w.orb('starburst bead', x, (.0095,)*3, p['gold'], 7)
    w.orb('starburst heart', at(0,0,.014), (.026,)*3, p['rose'], 12)


def bauble_gown(w, p):
    R, cz, dish, depth = .47, -.06, .19, .105
    pivot = (0,0,.245)
    before = set(bpy.context.scene.objects)
    axes = [Vector((sin(a), -cos(a), 0)) for a in (0, pi)]
    rows, columns = 36, 80
    low, high = -.29, .25
    rings, heights = [], []
    for j in range(rows+1):
        z = low+(high-low)*j/rows
        heights.append(z)
        ring = []
        for i in range(columns):
            a = tau*i/columns
            rr = sqrt(R*R-(z-cz)**2)
            v = Vector((rr*sin(a), -rr*cos(a), z-cz))
            for n in axes:
                along = v.dot(n)
                if along <= 0:
                    continue
                off = v-n*along
                if off.length < dish:
                    v = off+n*(sqrt(R*R-dish*dish)-depth*(1-off.length/dish))
            ring.append(v+Vector((0,0,cz)))
        rings.append(ring)
    globe = w.rings('blown glass gown', rings, p['berry'], cap=False)
    for mat in ('mica','aqua','silver'):
        globe.data.materials.append(p[mat])
    for k, poly in enumerate(globe.data.polygons):
        j = k//columns
        z = (heights[j]+heights[j+1])/2-cz
        c = poly.center-Vector((0,0,cz))
        inside = any(c.dot(n) > 0 and (c-n*c.dot(n)).length < dish*.985 for n in axes)
        poly.material_index = 3 if inside else 1 if .085 < abs(z) < .125 else 2 if abs(z) <= .085 else 0
    for z, r in ((.105,.008), (-.105,.008), (.15,.006), (-.15,.006)):
        for edge in ((.02,-.02) if abs(z) < .12 else (0,)):
            h = z+edge
            rr = sqrt(R*R-h*h)+.001
            def ringlet(a):
                q = Vector((rr*sin(a), -rr*cos(a), h))
                return q+Vector((0,0,cz))
            for k in range(2):
                # Stop each glitter line at the bezels.
                gap = sqrt(max(0, dish*dish-h*h))/R
                a0, a1 = k*pi+gap*1.09, (k+1)*pi-gap*1.09
                w.cord('glitter line', [ringlet(a0+(a1-a0)*i/20) for i in range(21)], r, p['gold'], 4)
    for k in range(2):
        star_dish(w, k*pi, cz, R, dish, depth, p)
    for k in range(4):
        a = (k+.5)*pi/2
        for sign in (-1, 1):
            z = .19*sign
            rr = sqrt(R*R-z*z)
            c = Vector((rr*sin(a), -rr*cos(a), z+cz))
            n = Vector((sin(a), -cos(a), sign*.4)).normalized()
            side = Vector((cos(a), sin(a), 0))
            up = n.cross(side)
            for i in range(6):
                d = side*sin(tau*i/6)+up*cos(tau*i/6)
                w.cord('frosted snowflake', [c+n*.003, c+d*.052+n*.003], lambda t: .007-.004*t, p['mica'], 5)
            w.orb('snowflake heart', c+n*.006, (.012,)*3, p['lamp'], 7)
        for i in range(-2, 3):
            q = a+i*.13
            w.orb('band jewel', ((R+.002)*sin(q), -(R+.002)*cos(q), cz+.0), (.017 if i % 2 == 0 else .011,)*3, p['rose'] if i % 2 == 0 else p['gold'], 8)
    w.lathe('gilded hem', [(-.312,.38,.38),(-.306,.402,.402),(-.288,.413,.413),(-.274,.42,.42)], p['gold'], count=64)
    def ruffle(x, y, z, a):
        k = 1+.055*cos(24*a)*(1 if z < -.32 else .25)
        return x*k, y*k, z
    w.lathe('tulle ruffle', [(-.362,.392,.392),(-.356,.4,.4),(-.312,.375,.375),(-.29,.355,.355)], p['tulle'], ruffle, 120)
    moving_detail(set(bpy.context.scene.objects)-before, 'Hoop', pivot, 'BaubleGown', motionAxis=(0,1,0), candleIndex=2)
    def crimp(x, y, z, a):
        k = 1+.028*cos(28*a)*min(1, max(0, (.262-z)/.05))
        return x*k, y*k, z-.012*abs(cos(14*a))*(z < .22)
    w.lathe('crimped waist cap', [(.2,.394,.394),(.21,.401,.401),(.236,.386,.386),(.258,.347,.347),(.276,.324,.324),(.29,.315,.315)],
            p['gold'], crimp, 112)


def bijou_head(w, p):
    rows = [(-.032,.52,.44),(.03,.567,.48),(.11,.592,.5),(.2,.582,.492),(.29,.527,.446),(.37,.427,.361),(.42,.33,.279),(.435,.29,.245)]
    cloche = w.lathe('glass cloche', rows, p['berry'], count=52)
    cloche.data.materials.append(p['aqua'])
    for k, poly in enumerate(cloche.data.polygons):
        poly.material_index = int(k//52 in (1,2) and k < 52*7)
    for z, mat, r in ((.033,'gold',.011),(.285,'gold',.011),(.2,'gold',.011),(.115,'mica',.015)):
        rx, ry = lerp_rows(rows, z)
        w.cord('glitter line', [((rx+.003)*sin(tau*i/44), -(ry+.003)*cos(tau*i/44), z) for i in range(45)], r, p[mat], 4)
    for i in range(24):
        a = tau*i/24
        for z, r, mat in ((.074,.016,'mica'), (.158,.016,'gold'), (.243,.017,'lamp' if i % 2 else 'mica')):
            rx, ry = lerp_rows(rows, z)
            w.orb('sugar pearl', ((rx+.004)*sin(a+.13*(z > .1)), -(ry+.004)*cos(a+.13*(z > .1)), z), (r*1.15,r,r), p[mat], 6)
    def crimp(x, y, z, a):
        k = 1+.05*cos(18*a)*min(1, max(0, (.56-z)/.1))
        return x*k, y*k, z-.018*abs(cos(9*a))*(z < .425)
    w.lathe('bauble cap', [(.395,.352,.298),(.405,.359,.304),(.49,.34,.288),(.535,.316,.268),(.552,.265,.225),(.56,.05,.042)], p['gold'], crimp, 108)
    ring_xz(w, 'hanger loop', (0,0,.615), .088, .021, p['gold'], .86, 10)
    hook = rounded([(0,0,.68),(0,0,.74),(-.03,0,.785),(-.1,0,.84),(-.06,0,.92),(.05,0,.935),(.12,0,.89),(.125,0,.84)])
    w.cord('wire hook', hook, .019, p['silver'], 8)
    w.orb('hook tip', hook[-1], (.03,.026,.026), p['silver'], 8)
    bow(w, (0,-.315,.5), .25, p['aqua'], p['gold'])
    for s in (-1, 1):
        band(w, 'bow tail', rounded([(s*.02,-.32,.48),(s*.12,-.41,.4),(s*.17,-.485,.29),(s*.25,-.51,.17)]), (1,0,.35*s), lambda t: .035+.02*t, .008, p['aqua'])
        for k in range(5):
            root = Vector((s*.5,-.19+.05*k,.05))
            tip = Vector((s*(.7-.012*k),-.3+.12*k,.19-.055*abs(k-2)))
            w.cord('fir twig', [root, tip], .011, p['twig'], 5)
            for q in range(5):
                t = .2+.18*q
                base = root.lerp(tip, t)
                for turn in range(3):
                    d = Vector((s*.045, .05*cos(turn*tau/3+q), .055*sin(turn*tau/3+q)))
                    w.cord('fir needle', [base, base+d*(1.12-.5*t)], lambda e: .0075-.006*e, p['fir'], 4)
        w.orb('sprig light', (s*.71,-.17,.17), (.03,.026,.026), p['lamp'], 10)
        w.orb('sprig berry', (s*.61,-.29,.09), (.034,.03,.03), p['rose'], 10)
        w.orb('sprig berry', (s*.64,-.03,.07), (.034,.03,.03), p['rose'], 10)
        w.orb('rouge', (s*.4,-.4,-.44), (.085,.045,.04), p['rouge'], 12)
        pivot = (s*.572,-.07,.012)
        w.orb('ear stud', pivot, (.03,.026,.026), p['gold'], 10)
        x, y, z = s*.638, -.07, -.045
        drop = [w.cord('earring chain', [pivot,(s*.62,y,-.03),(x,y,z-.07)], .008, p['gold'], 6),
                w.lathe('earring cap', [(z-.108,.034,.029),(z-.09,.033,.028),(z-.072,.018,.015)], p['gold'], lambda u, v, h, a: (x+u, y+v, h), 12),
                w.orb('earring bauble', (x,y,z-.185), (.094,.08,.082), p['aqua' if s > 0 else 'berry'], 18),
                w.cord('earring band', [(x+.097*sin(tau*i/28), y-.083*cos(tau*i/28), z-.185) for i in range(29)], .009, p['mica'], 6),
                w.star('earring star', x, y-.088, z-.187, .042, .017, 6, p['lamp'], ROUND)]
        moving_detail(drop, 'Hoop', pivot, 'Earring'+str(s), motionAxis=(1,0,0), candleIndex=int(s > 0))


def bijou_body(w, p):
    rows = [(-.03,.476,.39),(.06,.482,.395),(.2,.496,.406),(.32,.505,.413),(.375,.5,.41)]
    w.lathe('glass bodice', rows, p['berry'], count=60)
    def skin(a, z, lift=.006):
        rx, ry = lerp_rows(rows, z)
        return (rx+lift)*sin(a), -(ry+lift)*cos(a), z
    for k, (z, mat, r) in enumerate(((.03,'gold',.009),(.08,'mica',.017),(.13,'aqua',.02),(.18,'mica',.017),(.23,'gold',.009))):
        w.cord('chevron band', [skin(tau*i/48, z+.028*abs((i % 8)/4-1)) for i in range(49)], r, p[mat], 4)
    for i in range(12):
        w.orb('chevron light', skin(tau*(i+.5)/12*1, .272, .008), (.017,.015,.017), p['lamp' if i % 2 else 'gold'], 8)
    def frill(x, y, z, a):
        k = 1+.035*cos(22*a)*(z < .43)
        return x*k, y*k, z+.02*cos(a)**2
    w.lathe('tulle neckline', [(.345,.545,.452),(.352,.556,.461),(.4,.535,.444),(.44,.505,.418),(.462,.46,.378)], p['tulle'], frill, 110)
    w.lathe('gold neckline', [(.418,.521,.432),(.425,.531,.44),(.445,.523,.433),(.452,.509,.42)], p['gold'], lambda x, y, z, a: (x, y, z+.02*cos(a)**2), 60)
    for i in range(28):
        a = tau*i/28
        w.orb('pearl necklace', (.47*sin(a), -.388*cos(a), .476+.02*cos(a)**2), (.027,.023,.025), p['mica'], 7)
    w.star('necklace star', 0, -.47, .4, .078, .034, 8, p['lamp'])
    w.orb('necklace jewel', (0,-.482,.4), (.028,.018,.028), p['rose'], 10)
    for s in (-1, 1):
        c = (s*.495,0,.375)
        w.orb('bauble sleeve', c, (.205,.2,.165), p['aqua'], 24)
        for d, mat, r in ((-.045,'mica',.012),(.045,'mica',.012),(0,'gold',.009)):
            k = sqrt(1-(d/.205)**2)*1.01
            w.cord('sleeve stripe', [(c[0]+d, .2*k*cos(tau*i/28), .375+.165*k*sin(tau*i/28)) for i in range(29)], r, p[mat], 4)
        w.lathe('sleeve cap', [(.517,.075,.07),(.524,.079,.073),(.552,.068,.063),(.56,.03,.028)], p['gold'],
                lambda x, y, z, a: (x+s*.475, y, z-.008*abs(cos(6*a))*(z < .53)), 48)
    bow(w, (0,.44,.25), .285, p['aqua'], p['gold'], 1)
    for s in (-1, 1):
        band(w, 'back streamer', rounded([(s*.03,.46,.23),(s*.09,.475,.1),(s*.12,.5,-.04)]), (1,0,.2*s), lambda t: .045+.028*t, .01, p['aqua'])


def bijou():
    w = Atelier('Bijou')
    p = paints(w.name, {'berry':('e3256d',.12,.2), 'aqua':('22c3c4',.12,.2), 'silver':('dcebf5',.22,.22),
        'mica':('fff4f0',.08,.5), 'gold':('ffc65a',.42,.25), 'tulle':('ffd3e0',.03,.62), 'twig':('5e4029',.02,.7),
        'fir':('1c7350',.05,.55), 'rouge':('ff8fac',.02,.7)})
    p['lamp'] = diffuser('Bijou / tree light','ffdf8f',1.08)
    p['rose'] = diffuser('Bijou / pink bulb','ff5f9b',.85)
    bijou_head(w, p)
    w.socket = 'Body'
    bijou_body(w, p)
    w.socket = 'Waist'
    bauble_gown(w, p)
    for s, w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w, 'mirror sole', .068, .152, .056, SOLE, p['gold'], .013)
        upper(w, 'glass slipper boot', [(-.538,.066,.149,.055,.005),(-.514,.064,.143,.054,.009),(-.487,.05,.093,.05,.004),
              (-.44,.045,.05,.046),(-.375,.053,.054,.053)], p['berry'])
        cuff(w, 'silver spat', -.452, .024, .053, p['mica'], .002)
        cuff(w, 'gold boot cap', -.392, .03, .062, p['gold'], .002)
        for i in range(12):
            a = tau*i/12
            w.orb('cap crimp', (.065*sin(a),-.065*cos(a),-.392), (.012,.012,.012), p['gold'], 6)
        cuff(w, 'tulle boot frill', -.362, .02, .066, p['tulle'], .003)
        w.orb('toe bauble', (0,-.135,-.487), (.027,.025,.025), p['aqua'], 12)
        w.star('toe star', 0, -.161, -.487, .018, .008, 6, p['lamp'])


def nesting_doll(w, base, height, p, dress, scarf):
    """One lacquered Dasha standing on `base`. Returns nothing; collect the objects around the call."""
    x, y, z0 = base
    H, X, Y = height, height*ROUND, height*.98
    profile = [(0,.255),(.02,.285),(.12,.338),(.29,.356),(.44,.322),(.55,.258),(.61,.238),(.69,.252),(.79,.257),(.89,.21),(.96,.115),(1,.02)]
    def body(rows, mat, label):
        w.lathe(label, [(z0+H*h, X*r, Y*r) for h, r in rows], mat, lambda u, v, h, a: (x+u, y+v, h), 32)
    body([r for r in profile if r[0] <= .56], dress, 'lacquer doll')
    body([(.53,.262)]+[r for r in profile if r[0] >= .55], scarf, 'doll kerchief')
    body([(0,.262),(.015,.294),(.045,.31),(.06,.3)], p['black'], 'doll foot')
    body([(.405,.334),(.41,.34),(.428,.335),(.433,.326)], p['gold'], 'doll seam')
    w.orb('doll face', (x,y-Y*.125,z0+H*.735), (X*.172,Y*.15,H*.158), p['face'], 18)
    for s in (-1, 1):
        w.cord('doll hair', [(x,y-Y*.262,z0+H*.86),(x+s*X*.075,y-Y*.262,z0+H*.845),(x+s*X*.14,y-Y*.215,z0+H*.77)],
               lambda t: H*(.034-.016*t), p['hair'], 7)
        w.orb('doll eye', (x+s*X*.062,y-Y*.266,z0+H*.742), (X*.021,Y*.014,H*.026), p['black'], 8)
        w.orb('doll cheek', (x+s*X*.095,y-Y*.245,z0+H*.69), (X*.03,Y*.016,H*.025), p['rose'], 8)
        blade(w, 'kerchief tie', [(x,y-Y*.25,z0+H*.555),(x+s*X*.075,y-Y*.285,z0+H*.53),(x+s*X*.13,y-Y*.29,z0+H*.465)],
              [(0,H*.02,H*.012),(.6,H*.04,H*.014),(1,H*.012,H*.006)], scarf, (0,0,1), 8)
    w.orb('doll smile', (x,y-Y*.272,z0+H*.665), (X*.026,Y*.012,H*.012), p['lips'], 8)
    w.orb('kerchief knot', (x,y-Y*.262,z0+H*.56), (X*.032,Y*.026,H*.03), scarf, 8)
    blossom(w, (x,y-Y*.352,z0+H*.26), (0,-1,.05), H*.12, p['petal'], p['lamp'], 6)
    for s in (-1, 1):
        a = s*.5
        blade(w, 'doll leaf', [(x+X*.35*sin(a*k),y-Y*.352*cos(a*k),z0+H*h) for k, h in ((.45,.2),(.9,.15),(1.3,.19))],
              [(0,H*.01,H*.006),(.5,H*.035,H*.01),(1,.003,.003)], p['gold'], (0,0,1), 7)


def khokhloma(w, p, skin, z, height, count, phase=0, berries=True):
    """A running gold scroll with leaves and lit berries on black lacquer."""
    def wave(a):
        return z+height*.24*sin(count*a+phase)
    steps = count*12
    w.cord('gold scroll', [skin(tau*i/steps, wave(tau*i/steps), .008) for i in range(steps+1)], .0065, p['gold'], 5)
    for i in range(count*2):
        a = (pi*(i+.5)-phase)/count
        s = 1 if i % 2 == 0 else -1
        for d in (-1, 1):
            blade(w, 'gold leaf', [skin(a, wave(a), .009), skin(a+d*.3/count*2, z-s*height*.12, .012), skin(a+d*.62/count*2, z-s*height*.3, .009)],
                  [(0,.004,.003),(.5,.016,.006),(1,.002,.002)], p['gold'] if d < 0 else p['leaf'], (0,0,1), 7)
        if berries:
            w.orb('red berry', skin(a, z-s*height*.27, .008), (.02,.018,.02), p['lamp'] if i % 4 == 0 else p['petal'], 9)


def dasha_head(w, p):
    rows = [(-.03,.538,.455),(.05,.578,.488),(.16,.566,.477),(.26,.495,.417),(.335,.37,.312),(.375,.2,.17),(.385,.02,.017)]
    def peak(x, y, z, a):
        return x, y, z+.085*max(0, cos(a))**1.5*max(0, 1-(z+.03)/.3)
    w.lathe('rose kerchief', rows, p['sun'], peak, 52)
    hood = [(-.482,.566,.478,.84,.03),(-.43,.59,.499,.98,.045),(-.35,.612,.517,1.12,.055),(-.24,.622,.526,1.19,.06),(-.12,.613,.518,1.13,.06),
            (-.02,.595,.503,.97,.05),(.06,.583,.493,.74,.045),(.13,.565,.477,.6,.03)]
    cowl(w, 'kerchief sides', hood, p['sun'])
    for s in (-1, 1):
        edge = [((rx+.004)*sin(s*a), -(ry+.004)*cos(a), z) for z, rx, ry, a, _ in hood[:-1]]
        brow = [(.585*sin(s*a), -.494*cos(a), z) for a, z in ((.42,.088),(0,.094))]
        path = rounded([*edge, *brow])
        w.cord('red kerchief border', path, .021, p['red'], 8)
        for i in range(2, len(path)-1, 3):
            q = Vector(path[i])
            out = Vector((q.x, q.y*1.2, 0)).normalized()
            w.orb('border dot', q+out*.017, (.0105,.0095,.0095), p['white'], 7)
        w.cord('painted hair', rounded([(s*.012,-.44,.062),(s*.13,-.452,.03),(s*.3,-.405,-.012),(s*.45,-.3,-.075),(s*.55,-.2,-.17)]),
               lambda t: .058-.026*t, p['hair'], 10)
        w.cord('painted hair', rounded([(s*.012,-.445,.03),(s*.12,-.45,-.008),(s*.27,-.405,-.045)]), lambda t: .036-.022*t, p['hair'], 8)
        w.orb('painted cheek', (s*.335,-.438,-.449), (.095,.042,.045), p['rose'], 14)
        w.cord('kerchief fold', [(s*.55,.1,-.44),(s*.33,.42,-.3),(s*.05,.53,-.2)], lambda t: .012+.022*sin(pi*t), p['sun'], 8)
    w.cord('rosebud lips', [(-.062,-.478,-.45),(-.027,-.494,-.44),(0,-.496,-.447),(.027,-.494,-.44),(.062,-.478,-.45)],
           lambda t: .008+.014*sin(pi*t), p['lips'], 7)
    def on(a, z, lift=.004):
        rx, ry = lerp_rows(rows, z)
        return (rx+lift)*sin(a), -(ry+lift)*cos(a), z
    for a, z, r in ((-.62,.17,.085),(.62,.17,.085),(1.75,.14,.095),(-1.75,.14,.095),(pi,.17,.105),(2.45,.23,.07),(-2.45,.23,.07)):
        c = Vector(on(a, z))
        n = Vector((sin(a), -1.1*cos(a), .45))
        blossom(w, c, n, r, p['petal'], p['lamp'], 6)
        for s in (-1, 1):
            b = a+s*r*2.1
            blade(w, 'print leaf', [on(a+s*r*1.1, z-.02), on(a+s*r*1.8, z-.045, .009), on(b+s*.04, z-.035)],
                  [(0,.01,.005),(.5,.034,.009),(1,.003,.003)], p['leaf'], (0,0,1), 8)
    for s in (-1, 1):
        for z, k in ((-.12,1.75),(-.3,2.1)):
            _, rx, ry, *_ = min(hood, key=lambda q: abs(q[0]-z))
            blossom(w, ((rx+.004)*sin(s*k), -(ry+.004)*cos(k), z), (sin(s*k), -cos(k), 0), .07, p['petal'], p['lamp'], 6)
    def corner(u, v):
        a = pi+(2*u-1)*(.015+.82*v)
        r = .642-.03*v
        return r*sin(a), -.85*r*cos(a), -.545+.45*v
    sheet(w, 'kerchief corner', 14, 8, corner, p['sun'])
    for s in (0, 1):
        w.cord('kerchief corner border', [corner(s, i/12) for i in range(13)], .019, p['red'], 7)
    w.cord('kerchief corner top', [corner(i/16, 1) for i in range(17)], .012, p['sun'], 6)
    blossom(w, corner(.5,.5), (0,1,0), .085, p['petal'], p['lamp'], 6)

    pivot = (0,.02,.345)
    before = set(bpy.context.scene.objects)
    nesting_doll(w, (0,.02,.345), .47, p, p['teal'], p['red'])
    nesting_doll(w, (0,.02,.793), .295, p, p['plum'], p['sun'])
    moving_detail(set(bpy.context.scene.objects)-before, 'PickMe', pivot, 'LittleDashas', motionAxis=(0,-1,0))


def dasha_body(w, p):
    rows = [(-.03,.527,.436),(.06,.541,.447),(.18,.54,.446),(.3,.52,.43),(.4,.482,.398),(.47,.43,.354)]
    w.lathe('lacquered sarafan', rows, p['red'], count=56)
    def skin(a, z, lift):
        rx, ry = lerp_rows(rows, z)
        return (rx+lift)*sin(a), -(ry+lift)*cos(a), z
    def oval(u, v):
        rho, a = v, tau*u
        return skin(.66*rho*sin(a), .15+.172*rho*cos(a), .012+.01*(1-rho))
    for s in (0, pi):
        def medallion(u, v):
            x, y, z = oval(u, v)
            return (x, y, z) if s == 0 else (-x, -y, z)
        plate = sheet(w, 'lacquer medallion', 44, 4, lambda u, v: medallion(1-u, max(.001, 1-v)), p['black'])
        w.cord('medallion line', [medallion(i/60, 1) for i in range(61)], .012, p['gold'], 7)
        w.cord('medallion inner line', [medallion(i/60, .88) for i in range(61)], .004, p['gold'], 5)
        def spot(a, z, lift=.022):
            q = skin(a, z, lift)
            return Vector(q if s == 0 else (-q[0], -q[1], q[2]))
        for a, z, r, eye in ((0,.165,.1,'lamp'), (-.27,.1,.066,'lamp'), (.27,.1,.066,'lamp'), (-.21,.235,.052,'gold'), (.21,.235,.052,'gold')):
            c = spot(a, z)
            blossom(w, c, (c.x, c.y*1.3, .03), r, p['petal'] if r > .06 else p['sunpetal'], p[eye], 7 if r > .09 else 5)
        for a, z, b, q in ((-.12,.075,-.05,.018),(.12,.075,.05,.018),(-.4,.15,-.5,.19),(.4,.15,.5,.19),(-.36,.205,-.4,.255),(.36,.205,.4,.255),(-.08,.26,-.05,.302),(.08,.26,.05,.302)):
            blade(w, 'bouquet leaf', [spot(a,z,.016), spot((a+b)/2,(z+q)/2,.026), spot(b,q,.018)],
                  [(0,.012,.006),(.45,.027,.008),(1,.003,.003)], p['leaf'] if a*z < .03 else p['gold'], (cos(a),0,.2), 8)
    def shawl(u, v):
        a = tau*u
        hem = .372-.062*abs(cos(a))**3
        z = hem+(.505-hem)*v
        rx, ry = lerp_rows([(.3,.565,.468),(.36,.556,.462),(.43,.515,.427),(.505,.445,.366)], z)
        return rx*sin(a), -ry*cos(a), z
    w.rings('sun shawl', [[shawl(i/72, v) for i in range(72)] for v in (0,.12,.35,.6,.85,1)], p['sun'])
    w.cord('shawl border', [shawl(i/72, .06) for i in range(73)], .017, p['red'], 7)
    for i in range(48):
        x, y, z = shawl((i+.5)/48, 0)
        w.cord('shawl fringe', [(x,y,z+.004),(x*1.012,y*1.012,z-.03),(x*1.002,y*1.002,z-.055)], .0085, p['gold'] if i % 2 else p['sun'], 5)
    for k, a in enumerate((-1.15,1.15,2.2,-2.2)):
        c = Vector(shawl((a % tau)/tau, .5))
        blossom(w, c+Vector((sin(a),-cos(a),0))*.006, (sin(a),-cos(a),.5), .07, p['petal'], p['lamp'], 6)
    w.lathe('coral beads string', [(.485,.462,.38),(.492,.47,.387),(.505,.462,.38)], p['red'], count=40)
    for i in range(26):
        a = tau*i/26
        w.orb('coral bead', (.468*sin(a),-.386*cos(a),.502), (.033,.028,.028), p['lips'] if i % 2 else p['gold'], 9)
    # The headscarf is tied under the chin, so its ends hang with the coat.
    w.orb('chin knot', (0,-.49,.455), (.072,.055,.056), p['sun'], 14)
    for i, s in enumerate((-1, 1)):
        root = (s*.03,-.5,.45)
        path = rounded([root,(s*.095,-.517,.42),(s*.165,-.512,.33),(s*.205,-.492,.215)])
        width = lambda t: .024+.07*t**.7
        tie = band(w, 'kerchief end', path, (1,.2*s,.45*s), width, .012, p['sun'])
        trim = band(w, 'kerchief end trim', path[-4:-1], (1,.2*s,.45*s), .089, .0145, p['red'])
        x, y, z = path[len(path)//2]
        flower = blossom(w, (x,y-.012,z), (0,-1,.1), .04, p['petal'], p['lamp'])
        moving_detail([tie, trim, *flower], 'ApronTie', root, 'KerchiefEnd'+str(i), motionAxis=(0,-1,0), candleIndex=i)


def dasha_waist(w, p):
    rows = [(-.115,.335),(-.1,.365),(-.04,.408),(.04,.427),(.12,.421),(.19,.394),(.245,.356)]
    w.lathe('lacquered belly', [(z,r,r) for z, r in rows], p['red'], count=56)
    def skin(a, z, lift):
        r = lerp_rows(rows, z)[0]+lift
        return r*sin(a), -r*cos(a), z
    w.lathe('black lacquer frieze', [(z, lerp_rows(rows,z)[0]+d, lerp_rows(rows,z)[0]+d) for z, d in ((-.03,.001),(-.026,.006),(.03,.006),(.09,.006),(.136,.006),(.14,.001))], p['black'], count=56)
    for z in (-.03,.14):
        w.cord('gold frieze line', [skin(tau*i/64, z, .006) for i in range(65)], .0085, p['gold'], 6)
    khokhloma(w, p, skin, .055, .15, 7)
    w.lathe('turned foot', [(-.135,.33,.33),(-.13,.352,.352),(-.105,.372,.372),(-.088,.376,.376),(-.082,.366,.366)], p['black'], count=56)
    w.cord('foot line', [skin(tau*i/64, -.07, .004) for i in range(65)], .007, p['gold'], 6)
    w.lathe('birch join', [(.206,.386,.386),(.212,.394,.394),(.236,.381,.381),(.246,.352,.352),(.272,.33,.33)], p['birch'], count=56)
    w.cord('join shadow', [(.391*sin(tau*i/64), -.391*cos(tau*i/64), .224) for i in range(65)], .0045, p['hair'], 5)


def dasha():
    w = Atelier('Dasha')
    p = paints(w.name, {'red':('cf1f2e',.12,.27), 'sun':('ffc42e',.03,.6), 'black':('191420',.2,.2), 'gold':('f4b544',.42,.28),
        'petal':('f5404a',.06,.38), 'sunpetal':('ffd75a',.05,.45), 'leaf':('2c9a58',.06,.42), 'teal':('16808a',.12,.28),
        'plum':('8a2f8f',.12,.28), 'face':('ffe2c2',.02,.5), 'hair':('4a2618',.12,.32), 'rose':('ff8a86',.02,.6),
        'lips':('d4182c',.1,.3), 'white':('fff8ea',.02,.6), 'birch':('e6bd84',.02,.6)})
    p['lamp'] = diffuser('Dasha / lit berry','ffb443',1.05)
    dasha_head(w, p)
    w.socket = 'Body'
    dasha_body(w, p)
    w.socket = 'Waist'
    dasha_waist(w, p)
    for s, w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w, 'black galosh sole', .08, .16, .066, SOLE, p['black'], .014)
        upper(w, 'glossy galosh', [(-.537,.079,.157,.065,.005),(-.518,.079,.153,.065,.008),(-.5,.07,.13,.061,.007)], p['black'])
        upper(w, 'felt valenok', [(-.512,.07,.14,.06,.008),(-.485,.063,.108,.057,.004),(-.45,.058,.068,.057),(-.4,.062,.064,.062),
              (-.3,.073,.074,.073)], p['red'])
        cuff(w, 'sun felt top', -.322, .03, .078, p['sun'], .002)
        cuff(w, 'gold felt stripe', -.338, .009, .0755, p['gold'], .002)
        blossom(w, (0,-.075,-.415), (0,-1,.25), .036, p['petal'], p['lamp'], 6)
        for q in (-1, 1):
            blade(w, 'felt leaf', [(q*.02,-.07,-.43),(q*.042,-.063,-.442),(q*.06,-.045,-.436)], [(0,.004,.003),(.5,.012,.005),(1,.002,.002)], p['sun'], (0,0,1), 7)
