"""Exterior of the suspended staircase, in metres below the archive."""
from math import cos, pi, sin, tan, tau
from places import Shape, add, mul, sub, norm, cross
from winter_details import egg, tube
from pocket_room import LOCAL, LIT, MOON, GLASS


GOLD, BRASS, INK = 'Gilt', 'Post brass', 'Night enamel'
MINT, PEARL, AMBER = 'Mint glass', 'Moon enamel', 'Star glass'
BLUE, JADE = 'Polar blue', 'Forest cloth'
# The far bookcases break into open bays as the sky turns over.
LEVELS = ((2.4,18.6),(9.5,19.4),(17.4,20.2),(25.3,20.7),(34,21.1),(42.7,21.5))
BAYS = 18


def polar(a, r, depth):
    return r*sin(a), -depth, r*cos(a)


def triangle(s, m, a, b, c):
    s.tri(m, a, b, c, (0, 0), (1, 0), (0, 1))


def glint(s, p, r, m, phase=0):
    """Four cut points and a raised facet, seen from above."""
    def tip(i):
        return add(p, polar(i*pi/4 + phase, r*(.24 if i % 2 else 1), 0))
    for i in range(8):
        triangle(s, m, add(p, (0, r*.19, 0)), tip(i), tip(i+1))


def gallery(s, level, bay):
    """Gilded lancets hang point down. Every third bay opens onto the stars."""
    (d, r), (end, far) = LEVELS[level:level+2]
    a = bay*tau/BAYS
    def at(u, v, relief=0):
        # Keep the mitre on the same ray even on projecting mouldings.
        face = r+(far-r)*v-relief
        x = u*face*tan(pi/BAYS)
        return add(polar(a, face, d+v*(end-d)), (x*cos(a), 0, -x*sin(a)))

    def panel(m, x0, y0, x1, y1, z):
        s.quad(m, at(x0,y0,z), at(x1,y0,z), at(x1,y1,z), at(x0,y1,z))

    window = (bay + level) % 3 == 1
    panel(INK, -1, .004, 1, .083, .097)
    panel(GOLD, -1, .047, 1, .066, .103)
    s.quad('Patina', at(-1,.004), at(1,.004), at(1,.004,.097), at(-1,.004,.097))
    if not window:
        panel('Walnut', -.825, .084, .825, .619, .014)
        colours = ('Cranberry', JADE, 'Midnight', 'Tanned leather', 'Plum', 'Post blue', 'Wine velvet')
        for row in range(2):
            y = .091 + row*.264
            panel(BRASS, -.827, y, .827, y+.022, .081)
            s.quad('Chestnut', at(-.827,y,.014), at(.827,y,.014), at(.827,y,.081), at(-.827,y,.081))
            count = (9 if level == 0 else 7) - (level > 2)
            for i in range(count):
                seed = 157*level + 29*bay + 11*row + i
                x = -.79 + 1.58*(i+.5)/count
                w = .73/count
                h = .195 + .03*cos(seed*3.88)
                z = .048 + .016*sin(seed*1.72)
                panel(colours[(seed*3) % len(colours)], x-w, y+.024, x+w, y+h, z)
                panel(GOLD, x-w, y+h-.037, x+w, y+h-.022, z+.004)
                if seed%3:
                    # Recessed gilt title plates and a second raised band.
                    panel(INK if seed%2 else BRASS, x-w*.76,y+.059,x+w*.76,y+.113,z+.005)
                    panel('Honey silk', x-w*.51,y+.081,x+w*.51,y+.091,z+.009)
                    panel(BRASS, x-w,y+.033,x+w,y+.042,z+.004)
                if level < 3:
                    # Page blocks exposed along the upper edge of the spine.
                    s.quad('Cream', at(x-w,y+.024,.014), at(x+w,y+.024,.014),
                           at(x+w,y+.024,z), at(x-w,y+.024,z))
        panel(GOLD, -.82, .589, .82, .615, .074)
    else:
        for k in (-1, 1):
            panel('Patina', .37*k-.026, .082, .37*k+.026, .681, .056)
        panel(GOLD, -.82, .342, .82, .355, .055)
        panel(MINT, -.01, .08, .01, .36, .068)
        # Faceted tracery around the central star.
        for i in range(16):
            def glass(j, w):
                t = tau*j/16
                return at(w*.738*sin(t), .455-w*.299*cos(t), .072)
            s.quad(BRASS, glass(i,.937), glass(i,1), glass(i+1,1), glass(i+1,.937))
        for i in range(8):
            def tip(j):
                q = .635 if j % 2 == 0 else .142
                return at(q*sin(j*pi/4), .455 - q*.438*cos(j*pi/4), .084)
            triangle(s, MINT if i % 2 else BLUE, at(0,.455,.18), tip(i), tip(i+1))

    for side in (-1, 1):
        panel(INK, side*.915-.08, .081, side*.915+.08, .567, .094)
        panel(GOLD, side*.915-.024, .084, side*.915+.024, .568, .101)
        panel(BRASS, side*.892-.094, .519, side*.892+.094, .565, .111)
        # Half of a pointed arch. Its outer edge shares the last pier capital.
        def arc(i, scale, z):
            t = pi*i/10
            return at(side*.89*scale*cos(t), .566+scale*(.23*sin(t)+.096*(1-cos(t))), z)
        for i in range(5):
            u, v = (i, i+1) if side == 1 else (i+1, i)
            for m, inner, outer, z in [(GOLD, .883, .945, .104), (INK, .945, 1.06, .104),
                                       (MINT if window else BRASS, 1.06, 1.097, .104)]:
                s.quad(m, arc(u,outer,z), arc(v,outer,z), arc(v,inner,z), arc(u,inner,z))
    # A drop of light at the apex, hanging clear of the pier below.
    s.quad(AMBER if not window else MINT, at(0,.864,.119), at(.076,.923,.119),
           at(0,.986,.119), at(-.076,.923,.119))


def orrery(s, d, angle):
    """Enamel compass roses floating in the clear air inside the staircase."""
    r = 2.49
    def p(i, w):
        return polar(angle+i*tau/48, r*w, d)
    for i in range(48):
        for u, v, m in [(.966, .982, GOLD), (.904, .913, MINT)]:
            s.quad(m, p(i,u), p(i,v), p(i+1,v), p(i+1,u))
        if i % 6:
            triangle(s, BRASS, p(i,.923), p(i-.19,.957), p(i+.19,.957))
        else:
            # Long points alternate with glass stars around an open centre.
            s.quad(GOLD, p(i,.695), p(i-.85,.88), p(i,.902), p(i+.85,.88))
            glint(s, p(i,1.024), r*.067, AMBER if i%12 else MINT, angle)


def vortex(s):
    # Several turns of a conical whirlpool, open between its arms. The
    # broad blue edges narrow to the white star forty metres down.
    for arm in range(5):
        def at(i, width):
            f = i/44
            r = .21 + 2.45*f
            a = arm*tau/5 + 5.8*(1-f)**1.5 + width*(.94-.92*f)
            return polar(a, r, 43.5 - 10.7*f)
        for i in range(44):
            for lo, hi, m in [(0,.10,MINT), (.10,.43,BLUE), (.43,.76,'Aurora violet'), (.76,1,INK)]:
                # Keep both triangles' normals true on the curling surface.
                triangle(s, m, at(i,lo), at(i+1,lo), at(i+1,hi))
                triangle(s, m, at(i,lo), at(i+1,hi), at(i,hi))
    for i in range(32):
        def point(k):
            return polar(k*tau/32, .412 if k%2 else (.951 if k%4 else 1.75), 41.7)
        triangle(s, PEARL if i%2 else MINT, (0,-40.25,0), point(i), point(i+1))


def folio(s, angle, distance, depth, width, ink, bank):
    """An illustrated book in flight, its curling pages held open like wings."""
    def point(x, y, z):
        r = distance + width*x
        return add(polar(angle, r, depth-width*(y+bank*x)),
                   (width*z*cos(angle), 0, -width*z*sin(angle)))

    for side in (-1, 1):
        def leaf(u, v, lift=0):
            return point(side*u, .353*u + .104*sin(pi*min(u,1)) + lift, v)
        def patch(m, l, r, near, far, h=0):
            if side < 0:
                l, r = r, l
            s.quad(m, leaf(l,near,h), leaf(r,near,h), leaf(r,far,h), leaf(l,far,h))

        patch(ink, 0, 1.047, -.726, .726, -.085)
        patch(GOLD, 1.01, 1.027, -.699, .699, -.069)
        # On the upward journey the pages are seen from below. Close the
        # bindings there with a stamped leather cover and two brass corners.
        def cover(u,v,h=-.094):
            return point(side*u,.353*u+h,v)
        def stamp(m,pts):
            s.quad(m,*(pts[::-1] if side>0 else pts))
        stamp(ink,[cover(u,v,-.085) for u,v in [(0,-.726),(1.047,-.726),(1.047,.726),(0,.726)]])
        stamp(BRASS,[cover(u,v) for u,v in [(.038,-.722),(.089,-.722),(.089,.722),(.038,.722)]])
        stamp(GOLD,[cover(u,v) for u,v in [(.244,0),(.544,-.389),(.844,0),(.544,.389)]])
        for sign in (-1,1):
            q=[cover(u,sign*v) for u,v in [(.773,.726),(1.047,.454),(1.047,.726)]]
            triangle(s,BRASS,*(q if sign*side<0 else q[::-1]))
        for j in range(6):
            u, v = j/6, (j+1)/6
            patch('Ivory' if j else 'Vellum', u, v, -.665, .665)
            for k in (-1, 1):
                x, y = (u,v) if k == side else (v,u)
                s.quad('Cream trim', leaf(x,.665*k), leaf(y,.665*k),
                       leaf(y,.665*k,-.085-.104*sin(pi*y)), leaf(x,.665*k,-.085-.104*sin(pi*x)))
        z, w = (-.665,.665) if side == -1 else (.665,-.665)
        s.quad(GOLD, leaf(1,z), leaf(1,w), leaf(1,w,-.085), leaf(1,z,-.085))
        for u in (.11, .895):
            patch(BRASS, u, u+.018, -.571, .571, .012)
        for line in range(9):
            v = -.497 + line*.116
            if side == -1 and 2 < line < 8:
                continue
            # Short strokes follow the bend of the leaf without cutting it.
            for j, x in enumerate((.165, .365, .614)):
                w = .172 if j == 0 else .218 if j == 1 else .063+.131*sin(line*1.31)**2
                patch(INK if line % 4 else 'Cranberry', x, x+w, v, v+.023, .015)
        if side < 0:
            # Illuminated star chart on the facing page, set in a gold ring.
            def dial(i, r):
                a = tau*i/16
                return leaf(.5+r*cos(a),.117+r*sin(a),.031)
            for i in range(16):
                s.quad(BRASS, dial(i,.273), dial(i+1,.273), dial(i+1,.293), dial(i,.293))
                def tip(j):
                    return dial(j,.245 if j%2==0 else .074)
                triangle(s, 'Cranberry' if i%2 else INK, leaf(.5,.117,.043), tip(i+1), tip(i))
    # A loose silk bookmark and a trail of separate sparks.
    for i in range(6):
        def tail(j, sign):
            return point(.167*sin(.87*j)+sign*.044, -.064-.029*j, -.658-j*.208)
        s.quad('Ribbon', tail(i,-1), tail(i+1,-1), tail(i+1,1), tail(i,1))
    for i in range(7):
        glint(s, point(.245*sin(1.82*i), -.204-.022*i, -2.21-.234*i),
              width*(.124-.013*i), MINT if i%2 else PEARL, angle)


def vault():
    """One continuous backdrop viewed directly through the open underside."""
    s = Shape()
    top,base=-2.3,-69
    for i in range(48):
        def p(j,r,h):
            return polar((i+j)*tau/48,r,-h)
        s.quad('Cave sky',p(0,29,base),p(0,29,top),p(1,29,top),p(1,29,base))
        s.quad('Cave sky',p(1,1.406,top),p(1,29,top),p(0,29,top),p(0,1.406,top))
        triangle(s,'Cave sky',(0,base,0),p(0,29,base),p(1,29,base))
    return s


def globe(s,depth,index):
    """An embossed atlas, a banded giant and a star atlas in a gilded cage."""
    egg(s,LOCAL,(BLUE,'Planet vermilion','Marigold')[index],(0,-depth,0),
        (1.27,1.24,1.27),n=36,h=20)
    def shell(v,relief):
        x,y,z=norm(v)
        return (x*(1.27+relief),y*(1.24+relief)-depth,z*(1.27+relief))
    if index==0:
        # Radial samples of each coastline are projected onto the globe.
        # Subdivide the slopes so a chord never cuts back through the sea.
        for j in range(7):
            a=2.39996*j
            normal=norm(polar(a,1,.53*cos(j*1.795)))
            east=norm(cross((0,1,0),normal))
            north=cross(normal,east)
            def coast(i,r,h):
                t=tau*i/20
                wave=1+.19*cos(5*t+j)+.135*sin(3*t-1.53*j)
                p=add(mul(east,.477*cos(t)),mul(north,.521*sin(t)))
                return shell(add(normal,mul(p,r*wave)),h)
            for i in range(20):
                triangle(s,'Patina',shell(normal,.046),coast(i,.51,.038),coast(i+1,.51,.038))
                s.quad('Patina',coast(i,.51,.038),coast(i,.93,.039),
                       coast(i+1,.93,.039),coast(i+1,.51,.038))
                s.quad('Honey silk',coast(i,.93,.039),coast(i,1,.024),
                       coast(i+1,1,.024),coast(i+1,.93,.039))
    # Thin spun metal instruments cross the poles of the atlas. Warm cloud
    # belts undulate across the copper world instead of latitude lines.
    for i in range(48):
        def belt(j,b):
            t=tau*j/48
            if index==1:b+=.042*sin(5*t+b)+.055*cos(2*t+3*b)
            return shell(polar(t,cos(b),-sin(b)),.072 if index==0 else .017)
        for b,w,m in [(-.651,.013,BRASS),(.651,.013,BRASS),(0,.025,GOLD)]:
            if index==1:w=.096 if b else .051
            s.quad(m,belt(i,b-w),belt(i+1,b-w),belt(i+1,b+w),belt(i,b+w))
        if index!=1:
            for j in range(3):
                def seam(k):
                    t=tau*k/48
                    return shell(polar(j*pi/3,cos(t),-sin(t)),.071)
                # A meridian runs through the poles, with constant width
                # along the tangent rather than a pinch at each end.
                u=mul((cos(j*pi/3),0,-sin(j*pi/3)),.013)
                p,q=seam(i),seam(i+1)
                s.quad(GOLD,sub(p,u),add(p,u),add(q,u),sub(q,u))
    if index==2:
        # Relief stars nest between meridians. Enamel cores pick up the
        # same mint and pearl as the large suspended lancets.
        for i in range(6):
            for k in (-1,1):
                normal=norm(polar((i+.5)*pi/3,1,k*.341))
                east=norm(cross((0,1,0),normal))
                north=cross(normal,east)
                def tip(j):
                    a=j*pi/8
                    r=.066 if j%2 else .177 if j%4 else .246
                    return shell(add(normal,add(mul(east,r*cos(a)),mul(north,r*sin(a)))),.045)
                for j in range(16):
                    triangle(s,INK if j%2 else GOLD,shell(normal,.112),tip(j),tip(j+1))
                egg(s,LOCAL,PEARL if k==1 else MINT,shell(normal,.099),(.059,)*3,n=7,h=4)
    for k in (-1,1):
        egg(s,LOCAL,PEARL,(0,k*1.242-depth,0),(.451,.147,.451),n=16,h=6)


def abyss():
    from random import Random
    s,orbit=Shape(),Shape()
    rng=Random(4734)
    lamps=[]
    for level in range(len(LEVELS)-1):
        for bay in range(BAYS):
            if (bay+2*level)%6 in (0,1,2) or level==4 and bay%2:continue
            gallery(s,level,bay)
            d,r=LEVELS[level]
            lamps.append((*polar(bay*tau/BAYS,r-2,d+3),1,.557,.248,8.71,9.2))

    for i in range(590):
        a=i*2.399963
        p=polar(a,rng.uniform(13.1,27.1),rng.uniform(3,64))
        v=norm(sub((0,-33,0),p))
        x=norm(cross((0,1,0),v))
        y=cross(v,x)
        r=rng.uniform(.069,.27)
        def tip(j):
            f=r*(.21 if j%2 else 1)
            return add(p,add(mul(x,f*.68*cos(j*pi/4)),mul(y,f*sin(j*pi/4))))
        for j in range(8):
            triangle(s,(GLASS,LIT,MOON)[i%3],add(p,mul(v,r*.27)),tip(j),tip(j+1))

    # A falling world, a whirlpool turning in the opposite direction and
    # open books which can be seen again through the stairs a storey below.
    for j,d in enumerate((12,21,31.4)):
        orrery(s,d,j)
        globe(orbit,d,j)
        for k in (-1,1):
            tube(orbit,LOCAL,GOLD,[polar(tau*i/64,1.94,d+k*1.33*sin(tau*i/64+j)) for i in range(64)],.043,7,True)
            a=j*1.349+pi*k*.5
            egg(orbit,LOCAL,PEARL,polar(a,1.94,d+k*1.33*sin(a+j)),(.21,)*3,n=12,h=8)
        lamps.extend([(2,-d+1.75,-1,1,.671,.356,8.4,6.4),
                      (-2,-d-.64,2.2,.15,.61,1,6.83,6.1)])
    for i in range(19):
        d=9.7+1.49*i
        folio(orbit,i*1.83,2.47,d,.38+.082*sin(i),('Cranberry',JADE,INK)[i%3],.3*sin(i*.51))
    for i in range(105):
        glint(orbit,polar(i*2.39996,2.11+.61*sin(i),8.16+i*.311),.079,AMBER if i%2 else PEARL)
    cone=Shape()
    vortex(cone)
    # The underside of the whirlpool faces the islands.
    for part in cone.parts.values():
        part['t'] += [t[::-1] for t in part['t']]
    return dict(abyss=s,abyssOrbit=orbit,undertow=cone,abyssSky=vault()),lamps
