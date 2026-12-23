"""Penny carrying the letters to Santa and Runa, the fox who sweeps up the northern lights."""
from math import cos, pi, sin, tau

import bpy
from mathutils import Matrix, Vector

from footwear import SOLE, cuff, upper, welt
from ladies_cozy import bow
from mens import Atelier, arc_points, moving_detail
from social_cozy import heart
from staff_dj import diffuser
from winter_men import finished_box, paints


def lerp_rows(rows, t):
    """Sample a table of (t, values...) rows."""
    for low, high in zip(rows, rows[1:]):
        if t <= high[0]:
            k = max(0, (t-low[0])/(high[0]-low[0]))
            return tuple(a+(b-a)*k for a, b in zip(low[1:], high[1:]))
    return rows[-1][1:]


def rounded(points, passes=2):
    for _ in range(passes):
        points = [points[0]]+[tuple((1-t)*a+t*b for a, b in zip(u, v))
                  for u, v in zip(points, points[1:]) for t in (.25, .75)]+[points[-1]]
    return points


def blade(w, label, path, wide, mat, axis=(1,0,0), sides=14, ridge=None, fur=0):
    """Sweep an oval along a path. `wide` rows are (t, half width along axis, half depth)."""
    pts = [Vector(p) for p in path]
    rings = []
    for i, p in enumerate(pts):
        along = (pts[min(i+1, len(pts)-1)]-pts[max(i-1, 0)]).normalized()
        across = Vector(axis)
        across = (across-across.dot(along)*along).normalized()
        up = along.cross(across)
        t = i/(len(pts)-1)
        a, b = lerp_rows(wide, t)
        ring = []
        for j in range(sides):
            k = ridge(t, j/sides) if ridge else 1
            ring.append(p+k*(a*cos(tau*j/sides)*across+b*sin(tau*j/sides)*up))
        rings.append(ring)
    return w.rings(label, comb(rings, fur) if fur else rings, mat)


def band(w, label, path, across, half, thick, mat):
    """A folded strap with bevelled edges. `across` and `half` may vary along the path."""
    pts = [Vector(p) for p in path]
    rings = []
    for i, p in enumerate(pts):
        t = i/(len(pts)-1)
        along = (pts[min(i+1, len(pts)-1)]-pts[max(i-1, 0)]).normalized()
        a = Vector(across(t) if callable(across) else across)
        a = (a-a.dot(along)*along).normalized()
        n = along.cross(a)
        h = half(t) if callable(half) else half
        rings.append([p+a*h*u+n*thick*v for u, v in
                      ((1,-.35),(1,.35),(.86,1),(-.86,1),(-1,.35),(-1,-.35),(-.86,-1),(.86,-1))])
    return w.rings(label, rings, mat)


def sheet(w, label, columns, rows, surface, mat):
    """Cloth lying on a surface; u runs to the wearer's left and v upwards."""
    verts = [surface(i/columns, j/rows) for j in range(rows+1) for i in range(columns+1)]
    n = columns+1
    return w.mesh(label, verts, [(j*n+i, j*n+i+1, j*n+n+i+1, j*n+n+i)
                  for j in range(rows) for i in range(columns)], mat, True)


def comb(rings, reach, period=4):
    """Slide points of a sweep along it so that every ring becomes a row of fur points."""
    result = []
    for i in range(len(rings)):
        row = []
        for j, p in enumerate(rings[i]):
            k = min(len(rings)-1, max(0, i+reach*(abs(j % period-period/2)/(period/2)-.5)*min(1, i/3, (len(rings)-1-i)/3)))
            low = min(len(rings)-2, int(k))
            row.append(rings[low][j].lerp(rings[low+1][j], k-low))
        result.append(row)
    return result


def cowl(w, label, rows, mat, count=44):
    """A fur shell around the back of the head, open at the eyes. Rows: z, rx, ry, opening, thickness."""
    rings = []
    for z, rx, ry, edge, thick in rows:
        arc = [edge+(tau-2*edge)*i/count for i in range(count+1)]
        rings.append([(rx*sin(a), -ry*cos(a), z) for a in arc] +
                     [((rx-thick)*sin(a), -(ry-thick)*cos(a), z) for a in reversed(arc)])
    return w.rings(label, rings, mat)


def turned(before, angle, center):
    """Swing everything made since `before` around the hips."""
    x, y, z = center
    made = set(bpy.context.scene.objects)-before
    for obj in made:
        obj.data.transform(Matrix.Translation((x, y, z)) @ Matrix.Rotation(angle, 4, 'Z'))
    return made


def envelope(w, center, span, tilt, p, seal):
    """A sealed letter facing the front, leaning by `tilt` radians."""
    before = set(bpy.context.scene.objects)
    a, h = span
    finished_box(w, 'letter', (a, .022, h), (0,0,0), .006, p['paper'])
    for s in (-1, 1):
        w.cord('envelope fold', [(s*a*.46,-.013,h*.44),(0,-.016,-h*.06)], .005, p['ink'], 5)
        for k in range(3):
            w.cord('airmail edge', [(s*a*.46,-.013,-h*(.40-.24*k)),(s*a*.46,-.013,-h*(.28-.24*k))],
                   .008, p['red'] if k % 2 else p['blue'], 5)
    heart(w, (0,-.017,-h*.02), h*.17, seal)
    for obj in set(bpy.context.scene.objects)-before:
        obj.data.transform(Matrix.Translation(center) @ Matrix.Rotation(tilt, 4, 'Y'))


def penny_head(w, p):
    w.lathe('penguin crown', [(-.032,.527,.447),(.05,.567,.478),(.16,.552,.463),(.27,.483,.405),
            (.36,.36,.305),(.42,.2,.17),(.437,.03,.026)], p['navy'], count=48)
    cowl(w, 'penguin nape', [(-.475,.566,.476,1.62,.03),(-.44,.598,.503,1.5,.05),(-.33,.612,.515,1.36,.06),
         (-.2,.606,.51,1.28,.06),(-.08,.588,.496,1.2,.05),(.06,.572,.482,1.05,.05),(.15,.53,.446,.9,.03)], p['navy'])
    for s in (-1, 1):
        def ear(grow, lift):
            def at(u, v):
                a = s*(1.63+(.02-.13*v))+(u-.5)*2*grow*(.31*sin(pi*(.04+.96*v)**.62)**.85+.012)
                z = -.4-.02*grow+(.35+.04*grow)*v
                return (.612+lift)*sin(a), -(.515+lift)*cos(a), z
            return at
        sheet(w, 'golden ear patch', 14, 18, ear(1,.012), p['gold'])
        sheet(w, 'apricot ear patch', 12, 16, ear(.52,.021), p['orange'])
        w.orb('white cheek', (s*.255,-.388,-.455), (.2,.093,.052), p['snow'], 16)
        w.orb('blush', (s*.375,-.405,-.437), (.07,.036,.034), p['rose'], 12)
    blade(w, 'upper bill', rounded([(0,-.41,-.352),(0,-.53,-.348),(0,-.65,-.366),(0,-.735,-.41),(0,-.75,-.436)]),
          [(0,.135,.066),(.35,.115,.06),(.7,.071,.042),(.93,.032,.022),(1,.008,.006)], p['orange'])
    blade(w, 'lower bill', rounded([(0,-.42,-.426),(0,-.55,-.432),(0,-.665,-.44)]),
          [(0,.1,.035),(.6,.07,.026),(1,.012,.008)], p['ember'])
    for s in (-1, 1):
        w.orb('nostril', (s*.04,-.61,-.316), (.014,.02,.009), p['ink'], 8)

    # Cap worn at a jaunty tilt. Every row shares one leaning plane.
    def lean(x, y, z, a):
        return x+.045, y+.018, z+.19*x-.05*y
    def brim(x, y, z, a):
        reach = max(0, cos(a))**1.5
        return lean(x, y-.15*reach, z-.055*reach, a)
    w.lathe('cap band', [(.262,.412,.352),(.275,.431,.368),(.385,.425,.363),(.4,.41,.35)], p['ink'], lean, 44)
    w.lathe('scarlet crown', [(.385,.42,.36),(.425,.476,.406),(.482,.522,.443),(.525,.512,.434),
            (.548,.45,.38),(.558,.25,.212),(.56,.02,.017)], p['red'], lean, 48)
    w.lathe('gold welt', [(.388,.432,.369),(.398,.442,.377),(.411,.44,.375),(.418,.43,.366)], p['brass'], lean, 44)
    w.lathe('patent peak', [(.262,.43,.368),(.272,.446,.381),(.296,.444,.379),(.306,.424,.361)], p['ink'], brim, 44)
    w.cord('peak braid', arc_points(21, lambda t: brim(.449*sin(1.9*t-.95), -.383*cos(1.9*t-.95), .298, 1.9*t-.95)),
           .009, p['brass'], 6)
    for s in (-1, 1):
        a = s*1.12
        w.orb('chin strap button', lean(.442*sin(a), -.378*cos(a), .335, a), (.026,.024,.026), p['brass'], 10)
    x, y, z = lean(0, -.437, .447, 0)
    envelope(w, (x, y-.017, z), (.27,.185), -.18, p, p['seal'])
    for s in (-1, 1):
        for k in range(3):
            w.cord('winged post', [(x+s*.14, y-.006, z+s*.02+.03-.028*k),
                   (x+s*(.245-.022*k), y+.024, z+s*.037+.062-.035*k)], lambda t: .015-.011*t, p['brass'], 6)


def penny_body(w, p):
    rows = [(-.03,.497,.411),(.06,.531,.439),(.2,.54,.446),(.33,.516,.427),(.43,.462,.383),(.49,.41,.338)]
    w.lathe('penguin coat', rows, p['navy'], count=48)
    def skin(a, z, lift):
        rx, ry = lerp_rows(rows, z)
        return (rx+lift)*sin(a), -(ry+lift)*cos(a), z
    def shirt(u, v):
        z = -.028+.462*v
        half = .86*(1-max(0,v-.45)**2*1.6)
        return skin((2*u-1)*half, z, .012)
    sheet(w, 'snowy shirt front', 24, 12, shirt, p['snow'])
    for s in (-1, 1):
        w.cord('shirt piping', [shirt((s+1)/2, i/14) for i in range(15)], .011, p['ice'], 6)
    for i in range(2):
        w.orb('post horn button', skin(0, .06+.105*i, .02), (.027,.018,.027), p['brass'], 12)
    def scarf(x, y, z, a):
        return x*(1+.012*cos(22*a)), y*(1+.012*cos(22*a)), z+.02*sin(a+.5)
    w.lathe('knitted scarf', [(.36,.505,.424),(.385,.558,.468),(.44,.573,.48),(.495,.546,.457),(.53,.468,.39)],
            p['red'], scarf, 88)
    w.lathe('cream scarf stripe', [(.418,.573,.481),(.427,.581,.487),(.455,.579,.485),(.464,.569,.477)],
            p['paper'], scarf, 88)
    tail = [skin(-.47-.05*t, .405-.33*t, .05-.022*t) for t in (0,.2,.45,.7,1)]
    side = (cos(.5), -sin(.5), 0)
    band(w, 'scarf end', tail, side, .078, .02, p['red'])
    for z in (.66, .8):
        q = [skin(-.47-.05*t, .405-.33*t, .054-.022*t) for t in (z, z+.08)]
        band(w, 'scarf end stripe', q, side, .083, .024, p['paper'])
    for k in range(6):
        d = (k-2.5)*.027
        x, y, z = tail[-1]
        w.cord('scarf fringe', [(x+d*.88, y+d*.48*-1, z+.005), (x+d*.92, y-d*.48, z-.062)], .011, p['red'], 6)
    def strap(t):
        if t < .5:
            k = t*2
            return skin(.8-1.95*k, -.028+.44*k, .03)
        k = t*2-1
        return skin(-1.15-(tau-1.95)*k, .412-.44*k**1.2, .03)
    band(w, 'mailbag strap', arc_points(49, strap), (0,0,1), .032, .013, p['leather'])

    y = .53
    finished_box(w, 'kraft parcel', (.5,.2,.335), (0,y,.205), .022, p['kraft'])
    for span, at in (((.075,.212,.347),(-.09,y,.205)), ((.512,.212,.065),(0,y,.235))):
        finished_box(w, 'parcel ribbon', span, at, .012, p['red'])
    bow(w, (-.09,y+.115,.235), .115, p['red'], p['brass'], 1)
    finished_box(w, 'postage stamp', (.115,.014,.1), (.155,y+.105,.315), .006, p['paper'])
    w.rings('snowy stamp', [[(.155+.042*sin(tau*i/16)*k, y+.105+d, .315+.036*cos(tau*i/16)*k) for i in range(16)]
            for d, k in ((0,1),(.013,1),(.016,.8))], p['lamp'])
    for k in range(3):
        w.cord('postmark', arc_points(13, lambda t: (.07-.15*t+.31*0, y+.103, .118+.026*k+.009*sin(3*tau*t))), .006, p['ink'], 5)
    for s in (-1, 1):
        shoulder = (s*.43,.225,.395)
        fin = blade(w, 'flipper', rounded([shoulder,(s*.575,.262,.29),(s*.69,.29,.1),(s*.755,.3,-.1),(s*.79,.3,-.21)]),
              [(0,.09,.05),(.2,.135,.056),(.55,.14,.043),(.85,.085,.028),(1,.012,.008)], p['navy'], (0,1,0))
        inner = blade(w, 'flipper lining', rounded([(s*.545,.262,.26),(s*.655,.29,.08),(s*.725,.3,-.1)]),
              [(0,.03,.03),(.3,.103,.035),(.7,.09,.03),(1,.02,.012)], p['ice'], (0,1,0))
        moving_detail([fin, inner], 'flipper', shoulder, 'Flipper'+str(s), motionAxis=(0,s,0), candleIndex=int(s > 0))


def penny_waist(w, p):
    def pleat(x, y, z, a):
        k = max(0, 1-z/.24)
        r = 1+.052*k*(1 if cos(20*a) > 0 else -.35)
        return x*r, y*r, z
    w.lathe('pleated post skirt', [(-.075,.425,.425),(-.02,.41,.41),(.07,.383,.383),(.17,.351,.351),
            (.262,.322,.322)], p['blue'], pleat, 120)
    for z, r, mat in ((-.064,.428,'paper'), (-.028,.418,'red')):
        w.lathe('skirt braid', [(z,r-.002,r-.002),(z+.003,r+.004,r+.004),(z+.017,r,r),(z+.02,r-.006,r-.006)], p[mat], pleat, 120)
    w.lathe('leather belt', [(.196,.35,.35),(.203,.36,.36),(.25,.349,.349),(.257,.336,.336)], p['leather'], count=44)
    finished_box(w, 'belt buckle', (.1,.03,.075), (0,-.357,.226), .008, p['brass'])
    finished_box(w, 'buckle inlay', (.062,.034,.04), (0,-.358,.226), .006, p['ink'])
    blade(w, 'penguin tail', rounded([(0,.33,.1),(0,.45,.03),(0,.565,-.055),(0,.6,-.1)]),
          [(0,.13,.06),(.5,.12,.04),(1,.018,.01)], p['navy'])
    for s in (-1, 1):
        w.cord('postal piping', [(s*r*sin(a), -r*cos(a), z) for a, r, z in ((.2,.368,.19),(.24,.401,.07),(.29,.443,-.03))],
               .008, p['brass'], 6)

    before = set(bpy.context.scene.objects)
    finished_box(w, 'mailbag', (.31,.14,.225), (0,0,0), .035, p['leather'])
    finished_box(w, 'mailbag gusset', (.326,.1,.2), (0,0,-.004), .03, p['strap'])
    for x, h, tilt, seal in ((-.085,.155,-.16,'seal'), (.075,.17,.12,'seal'), (0,.14,.0,'lamp')):
        envelope(w, (x, .0+.024*(tilt < 0)-.02*(tilt > 0), h), (.19,.155), tilt, p, p[seal])
    def flap(u, v):
        return (u-.5)*.315, -.079-.012*sin(pi*v), .1-.13*(1-v)*(.62+.38*sin(pi*u)**.6)
    sheet(w, 'mailbag flap', 10, 6, flap, p['strap'])
    sheet(w, 'mailbag flap lining', 10, 6, lambda u, v: flap(1-u, v), p['leather'])
    w.cord('flap piping', arc_points(17, lambda t: ((t-.5)*.31, -.083, .1-.13*(.62+.38*sin(pi*t)**.6))), .008, p['brass'], 6)
    heart(w, (0,-.085,-.036), .04, p['lamp'])
    for s in (-1, 1):
        w.orb('strap ring', (s*.158,0,.085), (.02,.032,.032), p['brass'], 10)
    turned(before, .72, (.295,-.345,.045))
    before = set(bpy.context.scene.objects)
    w.cord('parcel string', [(0,0,0),(0,-.006,-.05)], .006, p['paper'], 6)
    finished_box(w, 'little parcel', (.098,.07,.082), (0,-.006,-.09), .01, p['red'])
    finished_box(w, 'little ribbon', (.022,.075,.087), (0,-.006,-.09), .005, p['lamp'])
    finished_box(w, 'little ribbon', (.103,.075,.02), (0,-.006,-.09), .005, p['lamp'])
    charm = turned(before, .72, (.262,-.453,-.012))
    moving_detail(charm, 'BagCharm', (.262,-.453,-.012), 'LittleParcel', motionAxis=(sin(.72),-cos(.72),0))


def penny():
    w = Atelier('Penny')
    p = paints(w.name, {'navy':('1f2f57',.1,.46), 'snow':('fbf8ef',.02,.66), 'ice':('b8d3e6',.05,.55),
        'gold':('ffc53d',.05,.5), 'orange':('ff8a26',.05,.45), 'ember':('d95f1c',.05,.5),
        'rose':('ff94a0',.02,.7), 'red':('d8263b',.05,.6), 'blue':('2f66c8',.05,.6),
        'ink':('1b1c2c',.2,.3), 'brass':('f2bd55',.42,.28), 'paper':('fff0cf',.02,.7),
        'leather':('8a4b2a',.06,.48), 'strap':('a8623a',.06,.5), 'kraft':('c9955c',.01,.78)})
    p['seal'] = diffuser('Penny / wax seal','ff5470',1.05)
    p['lamp'] = diffuser('Penny / lamplit star','ffd676',1.05)
    penny_head(w, p)
    w.socket = 'Body'
    penny_body(w, p)
    w.socket = 'Waist'
    penny_waist(w, p)
    for s, w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w, 'webbed sole', .088, .165, .062, SOLE, p['ember'], .012)
        upper(w, 'webbed galosh', [(-.538,.086,.162,.06,.005),(-.515,.08,.145,.058,.006),(-.49,.06,.098,.054,.004),
              (-.45,.05,.058,.05),(-.385,.056,.057,.056)], p['orange'])
        for k in (-1, 0, 1):
            blade(w, 'webbed toe', [(k*.026,-.05,-.505),(k*.058,-.128,-.518),(k*.078,-.193-.018*(k==0),-.532),
                  (k*.081,-.212-.018*(k==0),-.537)], [(0,.02,.018),(.55,.031,.021),(.85,.026,.015),(1,.006,.004)],
                  p['orange'], sides=10)
        cuff(w, 'ribbed sock', -.41, .092, .059, p['navy'], .002)
        cuff(w, 'red sock stripe', -.362, .014, .069, p['red'], .002)
        cuff(w, 'cream sock top', -.33, .026, .072, p['paper'], .002)
        w.star('galosh star', s*.0, -.064, -.42, .026, .011, 5, p['lamp'])


def fox_ear(w, p, s):
    root = (s*.3,.03,.235)
    path = rounded([root,(s*.345,.025,.4),(s*.41,.005,.6),(s*.475,-.022,.79),(s*.5,-.034,.87)])
    rows = [(0,.2,.13),(.2,.215,.125),(.5,.155,.085),(.8,.073,.042),(1,.006,.004)]
    ear = blade(w, 'fox ear', path, rows, p['coat'], (1,0,-.3*s), 20, fur=1.6)
    ear.data.materials.append(p['frost'])
    for k, poly in enumerate(ear.data.polygons):
        if k//20/(len(path)-1) > .74:
            poly.material_index = 1
    parts = [ear]
    for scale, lift, mat in ((.74,.62,'indigo'), (.55,.8,'violet'), (.33,.96,'mint')):
        inner = [(x, y-lift*lerp_rows(rows, i/(len(path)-1))[1], z) for i, (x,y,z) in enumerate(path)]
        inner = inner[2:-2]
        parts.append(blade(w, 'aurora ear lining', inner, [(0,.13*scale,.012),(.25,.21*scale,.022),(.6,.13*scale,.016),(1,.012,.006)],
                           p[mat], (1,0,-.3*s), 12))
    for k in range(3):
        parts.append(w.cord('ear fluff', [(s*(.2+.07*k),-.1,.27),(s*(.255+.06*k),-.138,.37-.012*k),(s*(.3+.05*k),-.125,.46-.03*k)],
                            lambda t: .037-.034*t, p['frost'], 8))
    moving_detail(parts, 'BunnyEar', root, 'FoxEar'+str(s), motionAxis=(0,-1,0), candleIndex=int(s > 0))


def runa_head(w, p):
    w.lathe('fox hood', [(-.03,.53,.449),(.04,.565,.477),(.14,.548,.462),(.24,.463,.39),(.31,.33,.28),
            (.35,.16,.14),(.357,.02,.018)], p['coat'], count=48)
    cowl(w, 'fox nape', [(-.475,.575,.485,1.7,.03),(-.4,.617,.52,1.52,.06),(-.25,.622,.525,1.38,.06),
         (-.1,.597,.503,1.24,.05),(.03,.56,.472,1.12,.03)], p['coat'])
    for s in (-1, 1):
        fox_ear(w, p, s)
        for k, (x, z, y) in enumerate(((.73,-.29,-.13),(.76,-.42,-.16),(.66,-.53,-.24))):
            blade(w, 'cheek ruff', rounded([(s*.42,-.35,-.42),(s*.56,-.3,-.37-.045*k),(s*x,y,z)]),
                  [(0,.085,.05),(.4,.105,.055),(1,.006,.004)], p['snow'] if k else p['frost'], (0,0,1), 12)
        w.orb('muzzle cheek', (s*.12,-.425,-.443), (.155,.085,.052), p['snow'], 14)
        for k in (-1, 1):
            w.cord('whisker', [(s*.16,-.5,-.43+.01*k),(s*.3,-.52,-.425+.03*k),(s*.44,-.49,-.42+.055*k)],
                   lambda t: .008-.005*t, p['ink'], 6)
    blade(w, 'fox muzzle', rounded([(0,-.41,-.39),(0,-.54,-.4),(0,-.655,-.413)]),
          [(0,.15,.075),(.5,.1,.058),(1,.04,.032)], p['snow'])
    w.orb('fox nose', (0,-.683,-.39), (.05,.036,.036), p['ink'], 14)
    w.orb('nose light', (-.014,-.713,-.375), (.012,.007,.008), p['snow'], 8)
    blade(w, 'silver blaze', rounded([(0,-.45,-.025),(0,-.488,.07),(0,-.462,.2),(0,-.35,.3)]),
          [(0,.016,.01),(.35,.075,.02),(.75,.05,.018),(1,.01,.008)], p['frost'])
    moon = []
    for i in range(25):
        a = pi*.18+tau*.82*i/24
        moon.append((.096*sin(a)*1.13, -.497, .108-.096*cos(a)))
    w.cord('crescent moon', moon, lambda t: .006+.022*sin(pi*t), p['mint'], 8)
    w.star('pole star', 0, -.51, .128, .05, .02, 4, p['star'], 1.13)
    for s in (-1, 1):
        def chain(t):
            a = s*(.2+1.15*t)
            return .578*sin(a), -.489*cos(a), .12-.07*sin(pi*t)+.02*t
        w.cord('silver chain', arc_points(17, chain), .008, p['silver'], 6)
        for t in (.3,.62,.95):
            x, y, z = chain(t)
            w.star('chain star', x, y-.012, z-.026, .031, .012, 4, p['star'], 1.13)


def runa_body(w, p):
    rows = [(-.03,.49,.405),(.08,.508,.42),(.24,.51,.422),(.38,.505,.417),(.46,.465,.383),(.49,.42,.345)]
    w.lathe('night coat', rows, p['night'], count=52)
    # Rays hang from a wandering upper edge, banded green to violet as they climb.
    def curtain(u, v):
        a = tau*u
        fold = .5+.5*cos(26*a+2*sin(3*a))
        z = .055+.05*sin(3*a+.6)+.022*sin(7*a)+v*(.19+.035*sin(5*a)+.028*fold)
        rx, ry = lerp_rows(rows, z)
        lift = .012+.016*fold
        return (rx+lift)*sin(a), -(ry+lift)*cos(a), z
    aurora = sheet(w, 'aurora curtain', 156, 4, curtain, p['mint'])
    for mat in ('teal','violet','indigo'):
        aurora.data.materials.append(p[mat])
    for k, poly in enumerate(aurora.data.polygons):
        poly.material_index = k//156
    w.cord('curtain hem', [curtain(i/156, 0) for i in range(157)], .009, p['star'], 6)
    for i in range(22):
        a = tau*(i*.381)
        z = .33+.045*sin(i*2.4)
        rx, ry = lerp_rows(rows, z)
        w.orb('snow star', ((rx+.004)*sin(a), -(ry+.004)*cos(a), z), (.012,.01,.012), p['star'] if i % 3 == 0 else p['silver'], 7)
    for layer, (count, z, out, drop, mat) in enumerate(((26,.415,.175,.125,'coat'), (24,.45,.14,.075,'frost'), (20,.485,.09,.03,'snow'))):
        for i in range(count):
            a = tau*(i+.5*layer)/count
            d = Vector((sin(a), -.84*cos(a), 0))
            k = 1+.14*sin(i*2.7)
            blade(w, 'fur ruff', [d*(.42)+Vector((0,0,z)), d*(.42+out*.62)+Vector((0,0,z+.018)),
                  d*(.42+out*k)+Vector((0,0,z-drop*k))], [(0,.06,.042),(.5,.062,.036),(1,.005,.004)],
                  p[mat], (cos(a), sin(a), 0), 8)
    w.orb('moonstone setting', (0,-.475,.375), (.068,.04,.075), p['silver'], 14)
    w.orb('moonstone', (0,-.5,.375), (.049,.035,.056), p['mint'], 14)


def runa_tail(w, p):
    root = (0,.29,.13)
    path = rounded([root,(.05,.42,.045),(.19,.55,.0),(.38,.62,.07),(.51,.635,.26),(.555,.62,.5),
                    (.54,.6,.74),(.475,.585,.95),(.38,.575,1.1),(.31,.57,1.17)], 2)
    def tuft(t, u):
        return 1+.1*abs(sin(5*pi*u+9*t))*sin(pi*min(1,t*1.2))
    tail = blade(w, 'aurora tail', path, [(0,.05,.05),(.12,.085,.08),(.35,.16,.15),(.6,.205,.185),(.78,.18,.165),
                 (.92,.095,.085),(1,.006,.005)], p['coat'], (0,1,0), 20, tuft, 3.4)
    bands = ('indigo','violet','teal','mint','snow')
    for mat in bands:
        tail.data.materials.append(p[mat])
    for k, poly in enumerate(tail.data.polygons):
        t = k//20/(len(path)-1)
        poly.material_index = sum(t > edge for edge in (.33,.45,.57,.71,.86))
    parts = [tail]
    for j in range(5):
        def ray(t):
            q = .4+.42*t
            x, y, z = lerp_rows([(i/(len(path)-1), *c) for i, c in enumerate(path)], q)
            r = lerp_rows([(.35,.16),(.6,.205),(.78,.18),(.92,.095)], q)[0]*1.03
            a = tau*j/5+1.1*t
            return x+r*cos(a)*.92, y+r*sin(a)*.92, z+.05*sin(a)
        parts.append(w.cord('streaming light', arc_points(19, ray), lambda t: .004+.013*sin(pi*t), p['star'], 6))
    moving_detail(parts, 'CatTail', root, 'AuroraTail', motionAxis=(0,0,1))


def runa():
    w = Atelier('Runa')
    p = paints(w.name, {'coat':('2b2c47',.12,.58), 'night':('1a2148',.1,.52), 'frost':('b7c4dc',.12,.5),
        'snow':('f4f7ff',.02,.68), 'ink':('12121f',.15,.25), 'silver':('d3dcec',.35,.28)})
    p['mint'] = diffuser('Runa / green fire','5dffb0',1.05)
    p['teal'] = diffuser('Runa / sea fire','29d3d6',.9)
    p['violet'] = diffuser('Runa / violet fire','8a5cff',.85)
    p['indigo'] = diffuser('Runa / last light','4a3aa8',.5)
    p['star'] = diffuser('Runa / starlight','e4fff6',1.0)
    runa_head(w, p)
    w.socket = 'Body'
    runa_body(w, p)
    w.socket = 'Waist'
    def points(depth, count):
        def warp(x, y, z, a):
            k = max(0, 1-(z+.03)/.2)
            return x, y, z-depth*k*abs(cos(count*a/2))**1.6
        return warp
    w.lathe('silver underskirt', [(-.035,.418,.418),(.03,.404,.404),(.15,.363,.363),(.25,.325,.325)], p['frost'], points(.075,10), 120)
    w.lathe('night skirt', [(.012,.427,.427),(.07,.407,.407),(.17,.364,.364),(.262,.323,.323)], p['night'],
            lambda x, y, z, a: points(.06,10)(x, y, z, a+pi/10), 120)
    for k, (z, mat) in enumerate(((.1,'mint'), (.127,'teal'), (.152,'violet'))):
        def wave(t):
            a = tau*t
            h = z+.021*sin(6*a+.5*k)
            r = .404-.42*(h-.07)+.012
            return r*sin(a), -r*cos(a), h
        w.cord('woven aurora', arc_points(121, wave), .009, p[mat], 6)
    w.lathe('silver girdle', [(.206,.35,.35),(.215,.362,.362),(.252,.352,.352),(.262,.336,.336)], p['silver'], count=44)
    for i in range(10):
        a = tau*(i+.5)/10
        w.orb('skirt bell', (.424*sin(a), -.424*cos(a), -.055), (.019,.019,.023), p['star'], 8)
        w.orb('girdle stone', (.359*sin(a), -.359*cos(a), .233), (.02,.02,.017), p['mint'] if i % 2 else p['violet'], 8)
    runa_tail(w, p)
    for s, w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w, 'snow sole', .078, .158, .064, SOLE, p['ink'], .014)
        upper(w, 'fox paw boot', [(-.537,.076,.155,.062,.005),(-.51,.074,.147,.06,.008),(-.48,.057,.09,.055,.004),
              (-.44,.05,.056,.051),(-.35,.061,.062,.061)], p['coat'])
        for k in (-1.5,-.5,.5,1.5):
            w.orb('paw toe', (k*.034,-.143+.012*abs(k),-.507), (.021,.028,.02), p['frost'], 9)
        for i in range(12):
            a = tau*i/12
            blade(w, 'boot fur', [(.055*sin(a),-.055*cos(a),-.345),(.088*sin(a),-.088*cos(a),-.355),(.096*sin(a),-.096*cos(a),-.405)],
                  [(0,.02,.014),(.5,.021,.014),(1,.003,.003)], p['snow'] if i % 2 else p['frost'], (cos(a),sin(a),0), 7)
        cuff(w, 'aurora anklet', -.44, .014, .054, p['mint'], .002)
        cuff(w, 'aurora anklet', -.421, .01, .055, p['violet'], .002)
