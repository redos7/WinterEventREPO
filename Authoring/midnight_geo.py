"""Painter's tools for the little winter city. Dawn's 24-byte vertex layout.
The shader reads warm enamel as c² × 2. The sky and sparks use direct RGB.
"""
from math import sin, cos, tau, sqrt
import struct, gzip
from functools import lru_cache

class V(tuple):
    def __new__(cls, x=0., y=0., z=0.):
        return super().__new__(cls, (x,y,z))
    def __add__(a,b): return V(a[0]+b[0],a[1]+b[1],a[2]+b[2])
    def __sub__(a,b): return V(a[0]-b[0],a[1]-b[1],a[2]-b[2])
    def __neg__(a): return V(-a[0],-a[1],-a[2])
    def __mul__(a,k): return V(a[0]*k,a[1]*k,a[2]*k)
    __rmul__=__mul__
    def dot(a,b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
    def cross(a,b): return V(a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
    def unit(a): return a*(1/max(1e-8,sqrt(a.dot(a))))

O,X,Y,Z=V(),V(1,0,0),V(0,1,0),V(0,0,1)
def ray(a): return V(sin(a),0,cos(a))
def mix(a,b,t): return a+(b-a)*t
def rgb(code): return V(*(int(code[i:i+2],16)/255 for i in (0,2,4)))
def byte(f): return max(0,min(255,round(255*f)))
def snorm(f): return max(-127,min(127,round(127*f)))

# The same enamel palette is shared by the clock face and the architecture.
# Register its base pigments once. Objects that borrow a pigment can override
# its finish, e.g. an amber lamp instead of an amber-gold piece of filigree.
STONE,BRASS,ENAMEL,SNOW,ROOF,FIR,CLOTH,GLASS,WINDOW=range(9)
finishes={}
def finish(kind,*colours):
    for colour in colours: finishes[colour]=kind
def material(c,k=None): return finishes.get(c,STONE) if k is None else k

pieces={}
blurs=[]
sun=V(-.52,.75,-.41)
def piece(name):
    global vertices, indices, cache, land, sheet_view
    vertices,indices,cache=bytearray(),bytearray(),{}
    pieces[name]=vertices,indices
    land=name[0] not in '*@'
    sheet_view={'The enamel dial':Y,'Minute':-Z,'Hour':-Z}.get(name)

# Night key on the snow from the left. The lit side of the buildings faces
# the revellers on the dial, with cool reflected light under the eaves.
@lru_cache(8192)
def paint(c,land):
    return tuple(byte(sqrt(max(0,.42*f))) if land else byte(f) for f in c)
pack=struct.Struct('<fffbbbB4BHBB').pack
triangle=struct.Struct('<III').pack
def vert(p,c,n=Y,g=0,k=None,size=0):
    k=material(c,k)
    raw=pack(*p,snorm(n[0]),snorm(n[1]),snorm(n[2]),k,*paint(c,land),byte(g),round(size*1000),0,0)
    i=cache.get(raw)
    if i is None:
        i=cache[raw]=len(cache)
        vertices.extend(raw)
    return i
def tri(i,j,k):
    if i!=j and j!=k and k!=i: indices.extend(triangle(i,j,k))
def bridge(a,b):
    for j in range(len(a)):
        tri(a[j-1],a[j],b[j])
        tri(a[j-1],b[j],b[j-1])
def face(a,b,c,d,tint,g=0,k=None,shade=False,out=None):
    n=(b-a).cross(c-a).unit()
    # Sheet details are viewed from the dial. Solid boxes always carry
    # explicit outward normals, independently of the handedness of u,v.
    if out is None: out=sheet_view or (Y if abs(n[1])>.68 else V(-a[0],0,-a[2]))
    if n.dot(out)<0: n=-n
    k=material(tint,k)
    if shade: tint=tint*(.82+.21*max(0,n.dot(sun)))
    i,j,l=vert(a,tint,n,g,k),vert(b,tint,n,g,k),vert(c,tint,n,g,k)
    tri(i,j,l)
    if d is not None:
        other=(c-a).cross(d-a).unit()
        if abs(other.dot(n))>.9999:
            tri(i,l,vert(d,tint,n,g,k))
        else:
            face(a,c,d,None,tint,g,k,out=out)
def rect(p,u,v,w,h,c,g=0,k=None,shade=False,out=None):
    a,b=u*(w*.5),v*(h*.5)
    face(p-a-b,p+a-b,p+a+b,p-a+b,c,g,k,shade,out)
def block(p,w,h,d,c,u=X,v=Z,g=0,k=None):
    for normal,a,b,x,y,z in [(u,Y,v,w,h,d),(v,u,Y,d,w,h),(Y,v,u,h,d,w)]:
        for side in (-1,1):
            rect(p+normal*(x*.5*side),a,b*side,y,z,c,g,k,not g,normal*side)
def profile(p,rows,n=16,g=0,rot=0,u=X,v=Z,up=Y,k=None,sphere=False):
    # Revolved strips. Keep tangent continuity across a gentle turn, split
    # on steps and where a brass bezel meets a different finish. Neither
    # the normal nor the material ID should bleed onto the next surface.
    rays=[u*sin(i*tau/n+rot)+v*cos(i*tau/n+rot) for i in range(n)]
    slopes=[V(b[0]-a[0],a[1]-b[1]).unit() for a,b in zip(rows,rows[1:])]
    kinds=[material(row[2],k[i] if isinstance(k,tuple) else k) for i,row in enumerate(rows[1:])]
    def ring(i,section):
        h,r,c=rows[i]
        kind=kinds[section]
        if r==0:
            return [vert(p+up*h,c,up if i else -up,g,kind)]*n
        normal=slopes[section]
        if 0<i<len(rows)-1 and kinds[i-1]==kinds[i] and slopes[i-1].dot(slopes[i])>.59:
            normal=(slopes[i-1]+slopes[i]).unit()
        row=[]
        for q in rays:
            norm=(q*r+up*h).unit() if sphere else q*normal[0]+up*normal[1]
            value=.85+.16*max(0,norm.dot(sun))
            row.append(vert(p+up*h+q*r,c*(value+(1-value)*g),norm,g,kind))
        return row
    for j in range(len(rows)-1): bridge(ring(j,j),ring(j+1,j))
def gem(p,r,c,g=0,n=7,h=None,k=GLASS):
    h=h or r
    profile(p,[(-h,0,c*.57),(-h*.55,.84*r,c*.84),(.28*h,.96*r,c),(.81*h,r*.59,c*1.17),(h,0,c*1.27)],
            n,g,k=k,sphere=True)
def tube(points,r,c,n=5,g=0,k=None):
    # Parallel transport the section; close circular rails on the first ring.
    prev=None
    loop=(points[-1]-points[0]).dot(points[-1]-points[0])<1e-9
    k=material(c,k)
    for i,p in enumerate(points):
        if loop and i==len(points)-1:
            bridge(prev,first)
            break
        left=points[-2] if loop and not i else points[max(i-1,0)]
        tangent=(points[min(i+1,len(points)-1)]-left).unit()
        if not prev or abs(axis.dot(tangent))>.995: axis=Z if abs(tangent[2])<.90 else X
        d=tangent.cross(axis).unit()
        axis=d.cross(tangent)
        row=[]
        for j in range(n):
            a=j*tau/n
            q=axis*cos(a)+d*sin(a)
            row.append(vert(p+q*r,c*(1 if g else .85+.16*max(0,sun.dot(q))),q,g,k))
        if prev: bridge(prev,row)
        else: first=row
        prev=row
def line(a,b,r,c,n=5,g=0,k=None): tube((a,b),r,c,n,g,k)
def plane(p,r,c,n=60,g=0,u=X,v=Z,k=None):
    # Normal points up on the dial and toward -Z on the tower.
    normal=v.cross(u)
    m=vert(p,c,normal,g,k)
    ring=[vert(p+(u*sin(i*tau/n)+v*cos(i*tau/n))*r,c,normal,g,k) for i in range(n)]
    for i in range(n): tri(m,ring[i-1],ring[i])
def band(p,outer,width,c,n=80,g=0,u=X,v=Z,inside=None,k=None,bevel=0,ao=None,slices=1):
    normal=v.cross(u)
    kind=material(c,k)
    # Raised rubbed edges on metal inlay. Four rings, with a quiet flat
    # middle carrying the same finish as both highlight catches.
    rings=[(i/slices,0,0) for i in range(slices+1)]
    if bevel:
        t=min(.285,bevel*2.42/width)
        rings=[(0,0,.45),(t,bevel,.035),(1-t,bevel,-.035),(1,0,-.45)]
    prev=None
    for t,h,tilt in rings:
        row=[]
        r=outer-width*t
        pigment=mix(c,inside,t) if inside else c
        for i in range(n):
            a=i*tau/n
            d=u*sin(a)+v*cos(a)
            value=ao(d*r,a,r) if ao else 1
            row.append(vert(p+d*r+normal*h,pigment*value,(normal+d*tilt).unit(),g,kind))
        if prev: bridge(prev,row)
        prev=row
def shine(p,size,c,flare=.0): blurs.append((p,size,c,flare))
def lights(name):
    piece('*'+name)
    for p,r,c,f in blurs:
        i,j,k,l=[vert(p,c,Y,f,s,r) for s in range(4)]
        tri(i,j,k);tri(i,k,l)
    blurs.clear()
def write(file):
    nv=nt=0
    with file.open('wb') as stream, gzip.GzipFile(fileobj=stream,mode='wb',compresslevel=6,mtime=0) as buf:
        buf.write(struct.pack('<I',len(pieces)))
        for name,(v,t) in pieces.items():
            n=name.encode()
            buf.write(struct.pack('<III',len(n),len(v)//24,len(t)//4)+n+v+t)
            nv+=len(v)//24
            nt+=len(t)//12
            print(name,len(v)//24,len(t)//12)
    print(f'{nv} vertices, {nt} triangles, {file.stat().st_size/1048576:.2f} MiB')
