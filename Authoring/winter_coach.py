"""Build the flying New Year sleigh as an indexed GLB. No Blender or pip packages.

Coordinates are the estate's metres, right/up/forward, with the trace hooks
at the front and the runners at y=0. Each finish uses one row of a colour
atlas. UVs carry painted highlights and the shadow under the raised mouldings.
"""
import array
import json
import struct
import sys
import zlib
from math import cos, sin, pi, tau, sqrt, exp, copysign
from pathlib import Path


class V(tuple):
    def __new__(cls, x, y, z):
        return tuple.__new__(cls, (x, y, z))

    def __add__(a, b):
        return V(a[0]+b[0], a[1]+b[1], a[2]+b[2])

    def __sub__(a, b):
        return V(a[0]-b[0], a[1]-b[1], a[2]-b[2])

    def __mul__(a, n):
        return V(a[0]*n, a[1]*n, a[2]*n)

    __rmul__ = __mul__

    def dot(a, b):
        return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]

    def cross(a, b):
        return V(a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])

    def unit(a):
        return a*(1/max(1e-10, sqrt(a.dot(a))))


X, Y, Z = V(1, 0, 0), V(0, 1, 0), V(0, 0, 1)
O = V(0, 0, 0)
# Midtone between the two stops is the body colour. Last stop catches light.
DYES = {
    'wine': ('260a20', '8b0d22', 'e63230'),
    'red': ('650822', 'cf1827', 'ff6353'),
    'leather': ('260d1a', '580d23', '9d2332'),
    'felt': ('633421', 'b96832', 'ffd78b'),
    'wood': ('170f1b', '59211b', '974027'),
    'brass': ('773010', 'ed9740', 'ffec96'),
    'gilt': ('a35b21', 'ffcf63', 'fff8d4'),
    'spruce': ('021b28', '07514e', '20a680'),
    'pine': ('04202c', '146158', '73c785'),
    'pearl': ('9eafb9', 'efe3c2', 'ffffee'),
    'blue': ('131938', '294380', '6f9cee'),
    'berry': ('650822', 'ed2831', 'ff7764'),
    'lamp': ('ff8137', 'ffca54', 'fffad6'),
    'glass': ('0c3152', '0c9794', 'a5fff5'),
    'iron': ('100e28', '211b32', '403050'),
}
ROWS = list(DYES)


def atlas():
    """Tiny, embedded sRGB gradient strips with padded edges."""
    def chunk(tag, payload):
        return struct.pack('>I', len(payload))+tag+payload+struct.pack('>I', zlib.crc32(tag+payload))

    pixels = bytearray()
    for stops in DYES.values():
        row = bytearray([0])
        for i in range(128):
            t = i/127*2
            a = min(1, int(t))
            for l, r in zip(bytes.fromhex(stops[a]), bytes.fromhex(stops[a+1])):
                row.append(round(l+(r-l)*(t-a)))
        pixels.extend(row*16)
    return (b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR', struct.pack('>2I5B', 128, 16*len(DYES), 8, 2, 0, 0, 0))
            +chunk(b'IDAT', zlib.compress(pixels, 9))+chunk(b'IEND', b''))


class Model:
    def __init__(self):
        self.pos, self.norm, self.uv = [], [], []
        self.groups = [[], [], []]

    def vertex(self, p, n, paint, value):
        self.pos.append((p[0], p[1], -p[2]))
        self.norm.append((n[0], n[1], -n[2]))
        self.uv.append((max(.01, min(.99, value)), (ROWS.index(paint)+.5)/len(ROWS)))
        return len(self.pos)-1

    def tri(self, paint, a, b, c):
        group = 2 if paint == 'lamp' else 1 if paint in ('brass', 'gilt') else 0
        self.groups[group].extend((a, c, b))

    def grid(self, paint, rows, around, point, light, flip=False, loop=False):
        """Shared smooth normals across each ring, with separate rims for hard edges."""
        first = len(self.pos)
        stride = around if loop else around+1
        points = [[point(i/rows, j/around) for j in range(stride)] for i in range(rows+1)]
        for i, ring in enumerate(points):
            for j, p in enumerate(ring):
                du = points[min(rows, i+1)][j]-points[max(i-1, 0)][j]
                dv = ring[(j+1)%stride if loop else min(j+1, around)]-ring[j-1 if loop else max(0, j-1)]
                n = (du.cross(dv) if flip else dv.cross(du)).unit()
                idx = self.vertex(p, n, paint, light(i/rows, j/around, n))
                if i and (loop or j):
                    a = idx-1 if j else idx+stride-1
                    b, c = (idx, a) if flip else (a, idx)
                    self.tri(paint, b-stride, c-stride, b)
                    self.tri(paint, b, c-stride, c)
        return first

    def write(self, path):
        doc = dict(asset=dict(version='2.0', generator='Starlight Cabaret'), scene=0,
                   scenes=[dict(nodes=[0])], nodes=[dict(mesh=0, name='Midwinter coach')],
                   bufferViews=[], accessors=[], meshes=[], materials=[])
        data = bytearray()

        def put(payload):
            data.extend(bytes(-len(data) % 4))
            doc['bufferViews'].append(dict(buffer=0, byteOffset=len(data), byteLength=len(payload)))
            data.extend(payload)
            return len(doc['bufferViews'])-1

        def accessor(items, kind, code='f'):
            values = array.array(code, items if kind == 'SCALAR' else (v for row in items for v in row))
            if sys.byteorder == 'big':
                values.byteswap()
            desc = dict(bufferView=put(values.tobytes()), count=len(items), type=kind,
                        componentType={'f': 5126, 'I': 5125, 'H': 5123}[code])
            if items is self.pos:
                desc.update(min=list(map(min, zip(*items))), max=list(map(max, zip(*items))))
            doc['accessors'].append(desc)
            return len(doc['accessors'])-1

        attributes = dict(POSITION=accessor(self.pos, 'VEC3'), NORMAL=accessor(self.norm, 'VEC3'),
                          TEXCOORD_0=accessor(self.uv, 'VEC2'))
        doc['images'] = [dict(bufferView=put(atlas()), mimeType='image/png')]
        doc['textures'] = [dict(source=0)]
        primitives = []
        for i, label in enumerate(['Lacquer and fabric', 'Chased brass', 'Candle glass']):
            desc = dict(name=label, pbrMetallicRoughness=dict(baseColorTexture=dict(index=0),
                        metallicFactor=[0, .43, 0][i], roughnessFactor=[.56, .29, .38][i]))
            if i == 2:
                desc.update(emissiveTexture=dict(index=0), emissiveFactor=[1, 1, 1])
            doc['materials'].append(desc)
            indices = accessor(self.groups[i], 'SCALAR', 'H' if len(self.pos)<65536 else 'I')
            primitives.append(dict(attributes=attributes, indices=indices, material=i))
        doc['meshes'].append(dict(name='Midwinter coach', primitives=primitives))
        doc['buffers'] = [dict(byteLength=len(data))]
        data.extend(bytes(-len(data) % 4))
        header = json.dumps(doc, separators=(',', ':')).encode()
        header += b' '*(-len(header) % 4)
        path.write_bytes(struct.pack('<4s3I4s', b'glTF', 2, 28+len(header)+len(data), len(header), b'JSON')
                         +header+struct.pack('<I4s', len(data), b'BIN\0')+data)
        print(path.name, len(self.pos), 'vertices,', sum(map(len, self.groups))//3, 'triangles')


def blend(a, b, t):
    return a*(1-t)+b*t


def cubic(a, b, c, d, n=14):
    return [a*(1-t)**3+b*(3*t*(1-t)**2)+c*(3*t*t*(1-t))+d*t**3 for t in (i/n for i in range(n+1))]


def tube(m, paint, path, size, ref=X, count=7, aspect=1, value=.56, loop=False):
    """Sweep a rounded bead or flattened metal strap along a guide curve."""
    sections = []
    for i, p in enumerate(path):
        before = path[-2 if loop else 0] if i==0 else path[i-1]
        after = path[1 if loop else -1] if i+1==len(path) else path[i+1]
        axis = (after-before).unit()
        v = axis.cross(ref).unit()
        u = v.cross(axis)
        w = size(i/(len(path)-1)) if callable(size) else size
        sections.append((p, u*w, v*(w*aspect)))

    def at(t, a):
        p, u, v = sections[round(t*(len(path)-1))]
        return p+u*cos(a*tau)+v*sin(a*tau)

    def shine(t, a, n):
        return value+.156*n[1]+.12*cos(tau*(a+.1))+.067*sin(2*tau*a)

    k = m.grid(paint, len(path)-1, count, at, shine, loop=True)
    if not loop:
        end = k+(len(path)-1)*count
        for j in range(1, count-1):
            m.tri(paint, k, k+j+1, k+j)
            m.tri(paint, end, end+j, end+j+1)


def oval(m, paint, centre, width, height, depth, n=8):
    def point(t, f):
        a = (t-.5)*(pi-.023)
        return centre+V(width*cos(a)*cos(tau*f), height*sin(a), -depth*cos(a)*sin(tau*f))
    m.grid(paint, n//2, n, point, lambda t, f, normal: .48+.29*normal[1]+.12*cos(tau*f), loop=True)


def corner(m, paint, centre, size, bevel, turn=0):
    # Chamfered wrapping and timber. Surface coordinates run around Y.
    x, y, z = size*.5
    right, front = V(cos(turn), 0, -sin(turn)), V(sin(turn), 0, cos(turn))
    shape = [(x, z-bevel), (x,-z+bevel), (x-bevel,-z), (-x+bevel,-z),
             (-x,-z+bevel), (-x,z-bevel), (-x+bevel,z), (x-bevel,z)]
    rings = [(-y,bevel), (-y+bevel,0), (y-bevel,0), (y,bevel)]
    points = [[centre+Y*h+right*(a-copysign(cut,a))+front*(b-copysign(cut,b)) for a,b in shape] for h,cut in rings]
    for i in range(3):
        for j in range(8):
            a,b,c,d = points[i][j-1],points[i][j],points[i+1][j],points[i+1][j-1]
            normal = (b-a).cross(d-a).unit()
            k = len(m.pos)
            for p in (a,b,c,d):
                m.vertex(p,normal,paint,.34+.13*i+.18*normal[1]+.12*(p[1]-centre[1])/y)
            m.tri(paint,k,k+1,k+2)
            m.tri(paint,k,k+2,k+3)
    for i in (0,3):
        ring = points[i] if i else points[i][::-1]
        k = len(m.pos)
        for p in ring:
            m.vertex(p,Y*(1 if i else -1),paint,.74 if i else .27)
        for j in range(1,7):
            m.tri(paint,k,k+j,k+j+1)


# The four corners of the tub flow into the high back and rolled prow. The
# sides and the ornament paths share this surface, including under the belly.
def hull(a, t, offset=0):
    x, z = cos(a), -sin(a)
    length = (x**6+z**6)**(1/6)
    x, z = x/length, z/length
    crest = .865+.72*max(0,-z)**3.5+.38*max(0,z)**5
    crest += (.106 if z<0 else .075)*z**6*(1-x**2)
    y = blend(.343+.087*z**4, crest, t)
    flare = .079*sin(pi*t)+.11*t*t
    return V((.475+flare+offset)*x, y, -1.07+(.926+2.29*flare+offset)*z)


def circle(n):
    return [tau*i/n for i in range(n+1)]


def rosette(m, centre, u, v, radius, tips=8):
    """Faceted polar star and an enamel boss."""
    normal = u.cross(v).unit()
    for layer, paint in enumerate(['brass','gilt']):
        def edge(i):
            a = tau*i/(tips*2)
            r = (.34 if i%2 else .7 if i%4 else 1)*radius*(1-.19*layer)
            return centre+(u*cos(a)+v*sin(a))*r+normal*(.009*layer)
        for j in range(2*tips):
            a, b, c = edge(j), edge(j+1), centre+normal*(.031+.013*layer)
            n = (b-a).cross(c-a).unit()
            k = len(m.pos)
            for p, value in [(a,.4), (b,.62), (c,.93 if j%2 else .57)]:
                m.vertex(p,n,paint,value)
            m.tri(paint,k,k+1,k+2)
    oval(m,'glass',centre+normal*.039,radius*.17,radius*.17,radius*.17)


def shell(m):
    def ribs(t, f, normal):
        return .32+.23*t+.17*sin(t*pi)+.06*cos(f*tau*16)-.19*exp(-((t-.87)/.11)**2)
    m.grid('red',14,112,lambda t,f:hull(tau*f,t),ribs,loop=True)
    m.grid('leather',8,96,lambda t,f:hull(tau*f,t,-.064),
           lambda t,f,n:.31+.42*t+.14*sin(f*tau*26),flip=True,loop=True)
    for h, paint, w, inset in [(1,'brass',.054,-.03), (1,'gilt',.019,.016), (.91,'wine',.033,.0),
                               (.86,'gilt',.012,.009), (.115,'gilt',.013,.008), (0,'wood',.053,-.027),
                               (.028,'brass',.026,.008)]:
        tube(m,paint,[hull(a,h,inset) for a in circle(96)],w,Y,8,loop=True)
    # Curved cushion roll behind the parcels.
    tube(m,'leather',[hull(.95+i*.039, .91,-.108) for i in range(33)],.082,Y,12,1.03)
    for side in (-1,1):
        def panel(z,h,d=.021):
            a = -z if side==1 else pi+z
            return hull(a,h,d)
        rosette(m,panel(-.13,.48),Z*(-side),Y,.196)
        # Raised acanthus, curling back on itself like the runners.
        for direction in (-1,1):
            def face(x,y):
                return panel(-.13+direction*x,y,.014)
            # Project the cubic in panel coordinates so the metalwork follows the lacquer.
            def q(x,y):
                return V(x,y,0)
            path = cubic(q(.135,.47),q(.34,.88),q(.53,.09),q(.778,.54))
            path += cubic(path[-1],q(.898,.87),q(.658,.829),q(.687,.58))[1:]
            path += cubic(path[-1],q(.709,.461),q(.803,.498),q(.76,.621),7)[1:]
            for tier in (0,1):
                pts = [face(p[0],p[1])+X*(tier*side*.016) for p in path]
                tube(m,'gilt' if tier else 'wine',pts,.012 if tier else .024,X,6)
            for j in range(6):
                p = path[j*2+1]
                sign = -1 if j%2 else 1
                t = p[0]+.074
                leaf = cubic(face(p[0],p[1]),face(t,p[1]+.069*sign),
                             face(t,p[1]+.157*sign),face(t-.067,p[1]+.188*sign),6)
                tube(m,'brass',leaf,lambda f:.002+.011*sin(pi*f),X,5,2.03)
            for h in (.239,.717):
                oval(m,'gilt',face(.565,h),.019,.02,.019)
        for j in range(17):
            p=panel(-.87+.109*j,.927,.033)
            oval(m,'gilt',p,.015,.017,.015,6)
        # Wide rolled crown, visible from behind as the sleigh passes.
        back=pi/2*side
        centre=hull(back,.52,.044)
        rosette(m,centre,X*(-side),Y,.265)
        for sign in (-1,1):
            path=[hull(back+sign*(.186+i*.022),.45+.17*sin(i*.245),.021) for i in range(23)]
            tube(m,'gilt',path,.014,Z,6)
            oval(m,'brass',path[-1],.029,.037,.023)

    # Seal floor and inlay a compass on the underside, the view from the ground.
    m.grid('wood',3,96,lambda t,a:blend(V(0,.37,-1.07),hull(a*tau,0),.01+.99*t),
           lambda t,f,n:.31+.21*t,loop=True)
    for i in range(7):
        corner(m,'wood',V((i-3)*.131,.348,-1.07),V(.13,.075,1.79-.008*i*(i-6)),.011)
    rosette(m,V(0,.306,-1.07),X,Z,.32)
    for r in (.328,.365):
        tube(m,'brass',[V(r*cos(a),.309,-1.07+r*sin(a)) for a in circle(40)],.012,Y,6,loop=True)
    for side in (-1,1):
        tube(m,'gilt',[V(side*.413,.31,-1.88),V(side*.413,.31,-.26)],.015,Y)


def chassis(m):
    for z in (-1.695,-.48):
        tube(m,'wood',[V(-.53,.282,z),V(.53,.282,z)],.049,Y,8,1.2)
        for sign in (-1,1):
            oval(m,'brass',V(sign*.529,.282,z),.045,.055,.055)
    for side in (-1,1):
        def p(z,y):
            return V(.5*side,y,z)
        # Broad runners lined in brass, with a tall S scroll on the toe.
        rail = cubic(p(-2.45,.267),p(-2.31,.021),p(-1.99,0),p(-1.68,0))
        rail += [p(-.265,0)]
        rail += cubic(rail[-1],p(.29,0),p(.54,.15),p(.568,.452))[1:]
        rail += cubic(rail[-1],p(.596,.792),p(.217,.824),p(.226,.568))[1:]
        rail += cubic(rail[-1],p(.239,.393),p(.486,.426),p(.404,.568),10)[1:]
        tube(m,'brass',rail,lambda f:.049-.022*f**4,X,9,1.06)
        tube(m,'gilt',[v+X*side*.041 for v in rail],.012,X,5)
        oval(m,'gilt',rail[-1],.052,.052,.052)
        oval(m,'brass',rail[0],.055,.068,.063)
        for z in (-1.695,-.48):
            for d in (-1,1):
                brace=cubic(p(z,.008),p(z,.22),p(z+.17*d,.281),p(z+.239*d,.27),9)
                brace+=cubic(brace[-1],p(z+.36*d,.24),p(z+.31*d,.085),p(z+.208*d,.159),9)[1:]
                tube(m,'brass',brace,lambda t:.036-.02*t,X,7)
                oval(m,'gilt',brace[-1],.03,.03,.03)
            tube(m,'wood',[p(z,0),p(z,.329)],.047,X,8,1.18)
            for h in (.069,.245):
                tube(m,'gilt',[p(z,h-.017),p(z,h+.017)],.054,X,8,1.13)
        tube(m,'brass',cubic(p(.563,.49),p(.66,.887),p(.16,.753),p(.047,.991)),.026)
        hinge=hull(.92 if side==1 else pi-.92,.33,.017)
        tube(m,'brass',cubic(rail[0],p(-2.53,.493),p(-2.29,.44),hinge),.028)
        oval(m,'gilt',hinge,.052,.052,.052)
        # Rolled end of the seat and the gilded ear around each lamp mount.
        for a in (.812,-.82):
            angle=a if side==1 else pi-a
            cap=hull(angle,.997)
            oval(m,'brass',cap,.072,.079,.079)
            oval(m,'gilt',cap+X*(.059*side),.033,.051,.051)
            oval(m,'glass',cap+X*(.081*side),.02,.03,.03)


def bow(m, p, right, front, width, colour):
    def q(x,y,z=0):
        return p+(right*x+Y*y+front*z)*width
    for side in (-1,1):
        arch = cubic(p,q(.32*side,.67),q(1.1*side,.71,.1),q(.93*side,.28,.12),9)
        arch += cubic(arch[-1],q(.82*side,-.05),q(.24*side,.08),p,9)[1:]
        tube(m,colour,arch,.227*width,front,6,.25)
        tube(m,colour,cubic(p,q(.54*side,.31,.15),q(.65*side,.02,.9),
                            q(.91*side,.04,1.07),7),.151*width,right,6,.2)
    oval(m,colour,p+Y*(width*.15),width*.21,width*.215,width*.26)


def gift(m, centre, size, paper, ribbon, yaw, tied=True):
    right, front = V(cos(yaw),0,-sin(yaw)), V(sin(yaw),0,cos(yaw))
    w,h,d = size
    top = centre+Y*(h*.5)
    corner(m,paper,centre,size,.018,yaw)
    corner(m,paper,top-Y*.037,V(w+.02,.083,d+.02),.011,yaw)
    for across,along,length in ((right,front,d), (front,right,w)):
        strip = [top+along*(side*(length*.5+.013))+Y*drop
                 for side,drop in [(-1,-h),(-1,-.013),(-1,.01),(1,.01),(1,-.013),(1,-h)]]
        tube(m,ribbon,strip,.041,across,6,.091)
        for side in (-1,1):
            for i in (-1,1):
                p=centre+along*(length*.5+.003)*side+across*.125*i
                oval(m,'gilt',p+Y*(h*.17),.014,.021,.014,6)
    if tied:
        bow(m,top+Y*.021,right,front,min(w,d)*.447,ribbon)


def teddy(m):
    # A felt bear peeks over the green parcel. It faces the path on the
    # approach, with one paw hooked over the lid and the other raised.
    p=V(.311,1.643,-.92)
    oval(m,'felt',p-Y*.171,.13,.148,.155,12)
    oval(m,'felt',p,.156,.154,.177,16)
    for side in (-1,1):
        ear=p+V(-.022,.121,.137*side)
        oval(m,'felt',ear,.053,.068,.071,10)
        oval(m,'leather',ear+X*.039,.018,.042,.042,10)
        eye=p+V(.139,.017,.067*side)
        oval(m,'iron',eye,.02,.021,.019,10)
        oval(m,'pearl',eye+V(.015,.009,.004),.005,.005,.005)
        foot=p+V(.128,-.226,.133*side)
        oval(m,'felt',foot,.084,.069,.065)
        oval(m,'pearl',foot+X*.068,.024,.047,.047)
        paw=p+V(.072,-.125+.084*side,.204*side)
        tube(m,'felt',[p+V(0,-.16,.074*side),paw],.055,X)
        oval(m,'felt',paw,.06,.064,.058,10)
        oval(m,'pearl',paw+X*.048,.02,.034,.034)
    oval(m,'pearl',p+V(.139,-.047,0),.066,.064,.084,12)
    oval(m,'iron',p+V(.198,-.029,0),.022,.022,.033,10)
    tube(m,'red',[p+V(.128*cos(a),-.117,.137*sin(a)) for a in circle(22)],.026,Y,7,loop=True)
    bow(m,p+V(.136,-.135,0),Z,X,.083,'red')


def sack(m):
    def surface(t,a):
        a*=tau
        waist=exp(-((t-.823)/.097)**2)
        r=.38+.102*sin(pi*(t+.05))-.13*t-.234*waist
        r*=1+.075*sin(7*a+4*t)+.065*sin(11*a-t*3)*t+.048*cos(5*a)
        return V(-.025+r*cos(a)-.039*t,.614+1.32*t+.065*t**4*sin(5*a),-1.628-r*sin(a)+.097*t)
    m.grid('red',29,48,surface,lambda t,f,n:.29+.33*t+.095*sin(tau*f*7+4*t)+.14*n[1],loop=True)
    m.grid('wine',6,46,lambda t,f:surface(.834+.166*t,f),lambda t,f,n:.39*t,flip=True,loop=True)
    tube(m,'wine',[surface(1,i/48) for i in range(49)],.027,Y,7,loop=True)
    for j in range(2):
        tube(m,'gilt',[V(-.059+.123*cos(a),1.661+j*.034+.011*sin(2*a),-1.548-.123*sin(a))
                       for a in circle(24)],.023,Y,6,loop=True)
    for side in (-1,1):
        tassel=cubic(V(.05,1.68,-1.55),V(.287,1.74,-1.54),
                     V(.349,1.623,-1.51),V(.38,1.457,-1.55+.103*side))
        tube(m,'gilt',tassel,.014,Z,6)
        oval(m,'brass',tassel[-1],.034,.047,.034)
        tube(m,'gilt',[tassel[-1],tassel[-1]-Y*(.132+.03*side)],lambda t:.023+.031*t)


def cane(m, root, side, height):
    # Two intertwined stripes follow the bend of the peppermint hook.
    def centre(t):
        if t<.62:
            return root+V(side*.236,.77,0)*(t*height/.62)
        a=pi*(t-.62)/.38
        return root+V(side*(.236+.135*(1-cos(a))),.77+.135*sin(a),.053*(1-cos(a)))*height
    for i,paint in enumerate(('red','pearl')):
        def point(t, f):
            v=(centre(t+.001)-centre(t-.001)).unit()
            u=v.cross(Z).unit()
            a=pi*(i+f+17*t)
            return centre(t)+(.039*height)*(u*cos(a)+v.cross(u)*sin(a))
        m.grid(paint,72,6,point,lambda t,f,n:.66+.19*n[1]-.13*cos(t*pi*4))
    oval(m,'pearl',centre(1),.038*height,.039*height,.038*height)


def lantern(m,p):
    for y, radius, size, paint in [(.03,.083,.063,'brass'),(.075,.103,.024,'gilt'),
                                   (.181,.083,.184,'lamp'),(.288,.112,.036,'brass')]:
        tube(m,paint,[p+Y*(y-size/2),p+Y*(y+size/2)],radius,X,8)
    for a in circle(8)[:-1]:
        axis=X*cos(a)+Z*sin(a)
        tube(m,'iron',[p+axis*.081+Y*.082,p+axis*.09+Y*.286],.009,Y+X,5)
    tube(m,'brass',[p+Y*.304,p+Y*.392],lambda t:.111-.094*t,X,8)
    oval(m,'gilt',p+Y*.402,.029,.038,.029)


def festoons(m):
    for side in (-1,1):
        # Fir and berries tucked into the high corners of the seat.
        for j in range(8):
            a=1.58+side*(.12+.093*j)
            p=hull(a,.95,.059)+Y*(.065-.084*sin(j*.43))
            v=(hull(a+.04*side,1)-hull(a,1)).unit()
            tube(m,'spruce',[p-v*.085,p+v*.086],.035,Y,6)
            for k in (-1,1):
                tip=p+v*.15+Y*(k*.067)+X*side*.035-Z*.067
                tube(m,'pine' if j%3 else 'spruce',[p-v*.024,p+v*.065,tip],
                     lambda t:.006+.045*sin(pi*t),Y,5,.57)
            if j%2:
                oval(m,'berry',p+Y*.017-Z*.061+X*(side*.034),.036,.036,.036)
            if j%3==1:
                oval(m,'lamp',p+Y*.051-Z*.037,.022,.021,.022)
        lantern(m,V(.508*side,1.19,.018))


def build():
    m=Model()
    shell(m)
    chassis(m)
    sack(m)
    gift(m,V(.277,.916,-.937),V(.446,.937,.547),'spruce','gilt',-.097,False)
    teddy(m)
    gift(m,V(-.246,.788,-.935),V(.465,.78,.52),'blue','pearl',.108)
    gift(m,V(-.248,1.372,-.94),V(.358,.325,.34),'red','gilt',-.25)
    gift(m,V(-.071,.875,-.398),V(.663,.903,.427),'spruce','pearl',.026)
    gift(m,V(.019,1.492,-.411),V(.477,.292,.361),'wine','gilt',-.202)
    cane(m,V(.105,1.126,-1.314),1,1.05)
    cane(m,V(-.162,1.062,-1.216),-1,1.16)
    festoons(m)
    return m


if __name__=='__main__':
    build().write(Path(__file__).resolve().parents[1]/'Mod/Grounds/MidwinterCoach.glb')
