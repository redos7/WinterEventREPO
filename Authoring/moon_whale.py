"""The navigator above the Moon Door. +Z is noseward and +Y is dorsal."""
from math import cos, sin, tau, pi
from places import Shape, add, sub, mul, norm, cross, dot, r3
from routes import WorldFrame
from winter_details import egg, tube

F = WorldFrame((0,0),0)
MIDNIGHT, TEAL, BLUE = 'Midnight','Patina','Grotto ice deep'
PEARL, GOLD, GLOW, MINT = 'Snow face','Gilt','Star glass','Mint glass'


def loft(s, rings, paint, flip=False):
    """Loft closed sections, averaging area normals across adjacent colour fields.
    Collapse the nose and tips to single vertices before making the triangles.
    """
    normals, faces = {}, []
    def vertex(p):
        key = tuple(r3(p))
        if key not in normals:
            normals[key] = (0,0,0)
        return key
    rows = [[vertex(p) for p in ring] for ring in rings]
    for j,(a,b) in enumerate(zip(rows,rows[1:])):
        for i in range(len(a)):
            quad = [a[i-1],a[i],b[i],b[i-1]]
            if flip: quad.reverse()
            for k in (1,2):
                tri = quad[0],quad[k],quad[k+1]
                if len(set(tri))<3: continue
                n = cross(sub(tri[1],tri[0]),sub(tri[2],tri[0]))
                for v in tri:
                    normals[v] = add(normals[v],n)
                faces.append((paint(j,(i-1)%len(a)),tri,n))
    indices = {}
    for m,tri,n in faces:
        part = s.part(m)
        face = []
        for v in tri:
            # Split the knife edges where a shared normal would turn inwards.
            sharp = dot(normals[v],n)<=0
            key = (m,v,tri if sharp else None)
            if key not in indices:
                indices[key] = len(part['v'])
                part['v'].append(list(v))
                part['n'].append(r3(norm(n if sharp else normals[v])))
                part['uv'].append([0,0])
            face.append(indices[key])
        part['t'].append(face)


# z, centreline, half beam, belly depth, back height, angle of the lower lip.
# The broad flat rostrum rises above the pleats. The tail stock narrows on both axes.
SECTIONS = [
    (-2.68,.112,0,0,0,.52),(-2.55,.112,.167,.086,.106,.51),
    (-2.36,.114,.196,.119,.146,.49),(-2.13,.104,.191,.15,.182,.43),
    (-1.85,.082,.223,.178,.212,.37),(-1.56,.051,.273,.224,.291,.35),
    (-1.29,.024,.336,.281,.384,.41),(-1.02,.002,.397,.358,.431,.48),
    (-.74,-.011,.471,.431,.482,.57),(-.42,-.024,.548,.513,.538,.64),
    (-.13,-.035,.606,.593,.596,.71),(.17,-.036,.665,.667,.656,.78),
    (.46,-.031,.718,.721,.705,.86),(.74,-.019,.764,.759,.748,.911),
    (1.02,-.008,.801,.772,.755,.941),(1.29,.006,.824,.766,.736,.965),
    (1.55,.011,.831,.738,.696,1.016),(1.81,.015,.822,.689,.633,1.095),
    (2.03,.021,.797,.614,.568,1.137),(2.24,.029,.762,.541,.504,1.148),
    (2.45,.034,.715,.468,.428,1.158),(2.63,.041,.66,.394,.364,1.175),
    (2.79,.055,.586,.323,.298,1.196),(2.93,.073,.495,.257,.239,1.236),
    (3.05,.093,.397,.198,.192,1.291),(3.15,.105,.289,.141,.146,1.367),
    (3.218,.117,.167,.087,.087,1.469),(3.25,.122,0,0,0,1.54)]


def hull(s):
    # Six pleats on each side of the throat, fading into the taper aft.
    rings = []
    for z,y,w,depth,height,lip in SECTIONS:
        ring = []
        for i in range(64):
            j = min(i,64-i)
            if j<=18:
                angle = j*lip/18
                crease = .038 if j%3==0 and j<18 and z>-.85 else 0
            else:
                angle = lip+.047+(pi-lip-.047)*(j-19)/13
                crease = 0
            r = 1-crease
            ring.append(((-1 if i>32 else 1)*w*sin(angle)*r,
                         y-(depth if angle<pi/2 else height)*cos(angle)*r,z))
        rings.append(ring)
    def paint(row,i):
        j = min(i,63-i)
        if j<18:
            if row<3+j//9: return 'Ice blue'
            if row<5+j//4: return 'Moon snow'
            return 'Moon snow' if j%3==0 else PEARL
        if j==18: return 'Owl pupil' if row>=17 else GOLD
        if j<21: return 'Aurora blue' if j==19 else TEAL
        if j<24: return 'Grotto ice'
        if j<27: return BLUE
        return MIDNIGHT if j<29 else 'Starlit'
    loft(s,rings,paint)
    return rings


# Each hydrofoil section gives span, elevation, leading and trailing edges in Z,
# then thickness. The fin's knuckles lead into a long swept and upturned tip.
FLIPPER = [
    (.53,-.212,1.062,.411,.119),(.755,-.266,1.122,.318,.136),
    (.917,-.331,1.097,.244,.121),(1.04,-.393,1.051,.139,.107),
    (1.168,-.454,1.009,.025,.101),(1.268,-.503,1.015,-.062,.094),
    (1.386,-.546,.921,-.144,.087),(1.519,-.576,.896,-.228,.081),
    (1.607,-.591,.809,-.307,.074),(1.736,-.593,.766,-.391,.067),
    (1.846,-.563,.629,-.481,.057),(1.971,-.524,.535,-.583,.051),
    (2.098,-.464,.317,-.692,.041),(2.217,-.392,.094,-.777,.034),
    (2.324,-.329,-.206,-.85,.026),(2.412,-.279,-.545,-.912,.017),
    (2.46,-.245,-.974,-.974,0)]
FLUKE = [
    (0,.112,-2.287,-2.722,.079),(.102,.104,-2.283,-2.881,.092),
    (.241,.098,-2.296,-2.958,.091),(.441,.083,-2.343,-2.968,.087),
    (.626,.069,-2.394,-3.016,.081),(.815,.065,-2.487,-3.017,.071),
    (.983,.089,-2.607,-3.088,.055),(1.126,.126,-2.734,-3.107,.042),
    (1.245,.176,-2.903,-3.173,.029),(1.315,.214,-3.091,-3.203,.016),
    (1.345,.249,-3.25,-3.25,0)]


def fin(s, side, profile):
    tail = profile is FLUKE
    rows = []
    for x,y,front,back,r in profile:
        def point(t):
            return (side*x,y+r*sin(t)+r*.364*cos(t),back+(front-back)*(.5+.5*cos(t)))
        rows.append([point(i*tau/16) for i in range(16)])
    def paint(j,i):
        if j>=len(profile)-3: return GOLD
        if i in (7,8): return 'Orbit brass'
        if i in (0,15): return MINT if j%3==2 else TEAL
        if i<8: return BLUE if i<5 else MIDNIGHT
        if tail: return 'Starlit' if 10<=i<=13 else 'Aurora blue'
        return PEARL if i<14 else 'Ice blue'
    loft(s,rows,paint,flip=side>0)
    return rows


def sparkle(s,p,normal,r):
    # A little four-point lantern, long axis following the direction of travel.
    n = norm(normal)
    u = norm(cross((0,0,1),n))
    v = cross(n,u)
    def ray(i):
        a = i*tau/8
        d = r if i%2==0 else .287*r
        return add(p,add(mul(u,.781*d*cos(a)),mul(v,d*sin(a))))
    for i in range(8):
        for k in (-1,1):
            tip = add(p,mul(n,k*r*.262))
            s.tri(GLOW if i%2 else GOLD,tip,ray(i),ray(i+k),(.5,1),(0,0),(1,0))


def eye(s,k):
    # Tip both eyes down and forward for the view from the reading floor.
    n = norm((k*.861,-.451,.253))
    u = norm(cross((0,1,0),n))
    v = cross(n,u)
    def at(x,y,h):
        return add((k*.793,-.168,1.748),add(mul(n,h),add(mul(u,x),mul(v,y))))
    lens = [(-.124,0,MIDNIGHT),(-.022,.167,MIDNIGHT),(.023,.173,'Owl pupil'),
            (.052,.153,GOLD),(.061,.129,'Aurora blue'),(.074,.114,MINT),
            (.078,.104,'Owl pupil'),(.099,.075,'Owl pupil'),(.113,0,None)]
    rings = [[at(r*cos(i*tau/22),r*.941*sin(i*tau/22),d) for i in range(22)] for d,r,m in lens]
    loft(s,rings,lambda j,i:lens[j][2])
    for x,y,r in [(-.037,.046,.033),(.045,-.029,.015)]:
        egg(s,F,'Moon enamel',at(x*k,y,.103),(r,)*3,n=8,h=4)
    tube(s,F,MIDNIGHT,[at(.179*cos(t),.116+.103*sin(t),-.011) for t in
                        (.125,.499,.886,1.203,1.603,1.981,2.348,2.726,3.019)],.018,6)


def markings(s,rings,k):
    # The route on the flank becomes a strand of stars under each flipper.
    def point(row,i,offset=.013):
        p = rings[row][k*i]
        n = norm((p[0],p[1]-SECTIONS[row][1],0))
        return add(p,mul(n,offset)),n
    for j,sequence in enumerate([[(3,23),(5,21),(6,23),(8,21),(9,24),(11,25),
                                 (12,23),(14,25),(15,24)],[(19,23),(20,22),(22,23),(24,23)]]):
        path = [point(row,i)[0] for row,i in sequence]
        tube(s,F,GOLD,path,.008,5)
        for index,(row,i) in enumerate(sequence):
            p,n = point(row,i)
            if index%3==1:
                sparkle(s,p,n,.086 if j==0 else .053)
            else:
                egg(s,F,MINT,p,(.027,)*3,n=7,h=4)
    for j in range(5,22):
        p,n = point(j,26+j%4,.005)
        r = .015+.009*cos(j*2.79)
        egg(s,F,GLOW if j%3 else MINT,p,(r,)*3,n=6,h=3)
    # A luminous line just outside the scalloped lower jaw.
    line = [point(j,19,.008)[0] for j in range(9,17)]
    tube(s,F,GLOW,line,.009,5)
    for j in (7,9,11,14,16):
        p,n = point(j,19,.015)
        sparkle(s,p,n,.073 if j%2==0 else .049)


def chart(s,fin_rows,indices):
    path = []
    for i,(j,t) in enumerate(indices):
        p = add(fin_rows[j][t],(0,-.014,0))
        path.append(p)
        if i%3==1:
            sparkle(s,p,(0,-1,0),.093 if i<5 else .061)
        else:
            egg(s,F,MINT if i%2 else GLOW,p,(.023,)*3,n=6,h=4)
    tube(s,F,'Orbit brass',path,.008,5)


def whale():
    s = Shape()
    rings = hull(s)
    # A small swept dorsal fin behind the arch of the back.
    rows = []
    for h,front,back,w in [(.297,-.64,-1.58,.115),(.407,-.786,-1.424,.089),
                           (.501,-.953,-1.291,.062),(.631,-1.16,-1.353,.046),
                           (.719,-1.396,-1.396,0)]:
        rows.append([(w*sin(i*tau/14),h,back+(front-back)*(.5+.5*cos(i*tau/14))) for i in range(14)])
    loft(s,rows,lambda j,i: GOLD if j==3 else MIDNIGHT)
    for k in (-1,1):
        eye(s,k)
        markings(s,rings,k)
        flipper = fin(s,k,FLIPPER)
        chart(s,flipper,[(2,12),(4,11),(5,13),(7,12),(8,10),(10,12),(12,11),(13,12)])
        tail = fin(s,k,FLUKE)
        chart(s,tail,[(1,11),(3,12),(5,11),(6,13),(7,11),(8,12)])
    return s
