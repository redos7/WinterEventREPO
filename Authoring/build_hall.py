"""Build the metre-scale Starlight Cabaret source, glTF and R.E.P.O. payload with Python 3."""
import math, random, sys, os, struct, json, gzip
from collections import defaultdict
from pathlib import Path
from meshio_cabaret import Vector, write_map, import_feature, simplify_painted
from math import sin, cos, pi, radians
from surface_cleanup import trim_painted_faces
ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT/'Map'
OUT.mkdir(exist_ok=True)
random.seed(2312)
materials={};parts=[];instances=[]
def paint(name, hexcode, metal=0, glow=0):
    materials[name]=(hexcode,metal,glow)
    return name
for name,h,m,g in [
 ('Oak','754833',0,0),('OakLight','875d47',0,0),('Chestnut','4f322b',0,0),('Walnut','412831',0,0),('AmberGlass','e78a3c',.08,.85),('Bronze','ab794a',.44,0),('Brass','e2ae59',.5,0),('Ink','222731',.25,0),('Iron','424652',.5,0),('Wine','672137',0,0),('Cranberry','923147',0,0),('Rose','e37e85',0,0),('Ivory','f2d4aa',0,0),('Leaf','315844',0,0),('Fir','183c35',0,0),('PineTips','668266',0,0),('WindowGlass','829bb4',.08,0),('NightFir','1b3447',0,.15),('Snow','6c809f',0,.15),('Midnight','182b45',0,.18),('Star','feb85c',0,2.2),('Flame','ffae52',0,4),('Berry','c64d49',.15,0),('TileA','594d50',0,0),('TileB','665858',0,0),('TileC','50464b',0,0),('Grout','383136',0,0),('Coffee','583330',0,0),('Ruby','902d39',0,0),('Emerald','25564d',.1,0),('Honey','d68240',.15,0)]:paint(name,h,m,g)
import practical_lights as practical
practical.materials(sys.modules[__name__])
# Each logical prop owns a compact multi-material mesh; primitives append directly without thousands of scene objects.
class Part:
    def __init__(self,name):
        self.name=name;self.v=[];self.f=[];self.mi=[];self.mats=[]
    def shape(self,vs,fs,mat):
        start=len(self.v);self.v.extend(vs)
        if mat not in self.mats:self.mats.append(mat)
        idx=self.mats.index(mat)
        for face in fs:self.f.append(tuple(start+j for j in face));self.mi.append(idx)
    def finish(self):
        parts.append(self);instances.append((self.name,self.name,(0,0,0),0));return self
def layers(p, rings, mat):
    n=len(rings[0]);vs=[v for r in rings for v in r]
    faces=[tuple(reversed(range(n)))]
    for k in range(len(rings)-1):
        for i in range(n):
            j=(i+1)%n;a=k*n;faces.append((a+i,a+j,a+n+j,a+n+i))
    faces.append(tuple(range(len(vs)-n,len(vs))));p.shape(vs,faces,mat)
def block(p,c,size,mat,ang=0,bevel=0):
    x,y,z=c;w,d,h=size;w/=2;d/=2;h/=2;b=min(bevel,w*.7,d*.7,h*.7)
    def outline(W,D,Z):
        pts=[(-W,-D),(W,-D),(W,D),(-W,D)] if not b else [(-W+b,-D),(W-b,-D),(W,-D+b),(W,D-b),(W-b,D),(-W+b,D),(-W,D-b),(-W,-D+b)]
        return [(x+u*cos(ang)-v*sin(ang),y+u*sin(ang)+v*cos(ang),z+Z) for u,v in pts]
    rings=[outline(w,d,-h),outline(w,d,h)] if not b else [outline(w-b*.5,d-b*.5,-h),outline(w,d,-h+b),outline(w,d,h-b),outline(w-b*.5,d-b*.5,h)]
    layers(p,rings,mat)
def lathe(p,c,profile,mat,n=12,phase=0):
    x,y,z=c
    layers(p,[[(x+radius*cos(phase+2*pi*i/n),y+radius*sin(phase+2*pi*i/n),z+height) for i in range(n)] for height,radius in profile],mat)
def beam(p,a,b,r,mat,n=6,r2=None):
    A,B=Vector(a),Vector(b);v=(B-A).normalized();u=v.cross(Vector((0,0,1)))
    if u.length<.01:u=v.cross(Vector((0,1,0)))
    u=u.normalized();w=v.cross(u)
    layers(p,[[tuple(c+rad*(cos(i*2*pi/n)*u+sin(i*2*pi/n)*w)) for i in range(n)] for c,rad in [(A,r),(B,r if r2 is None else r2)]],mat)
def jewel(p,c,r,mat,scale=(1,1,1),n=8):
    x,y,z=c
    rings=[]
    for zz,rr in [(-.98,.1),(-.55,.83),(.13,1),(.7,.68),(.99,.07)]:
        rings.append([(x+r*rr*cos(i*2*pi/n)*scale[0],y+r*rr*sin(i*2*pi/n)*scale[1],z+r*zz*scale[2]) for i in range(n)])
    layers(p,rings,mat)
def curve(p,pts,r,mat,n=5):
    path=[Vector(v) for v in pts]
    path=[v for i,v in enumerate(path) if i==0 or (v-path[i-1]).length>.0001]
    if len(path)<2:return
    rings=[]
    for i,q in enumerate(path):
        direction=(path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
        if direction.length<.01:direction=(q-path[i-1]).normalized()
        if not rings:
            basis=direction.cross(Vector((0,0,1)))
            if basis.length<.03:basis=direction.cross(Vector((0,1,0)))
        else:basis=basis-direction*sum(a*b for a,b in zip(direction,basis))
        if basis.length<.01:basis=direction.cross(Vector((1,0,0)))
        basis=basis.normalized();normal=direction.cross(basis)
        rings.append([tuple(q+(basis*cos(j*2*pi/n)+normal*sin(j*2*pi/n))*r) for j in range(n)])
    layers(p,rings,mat)
colliders=[];lamps=[];chairs=[];tables=[];gifts=[]
def solid(name,c,size,angle=0):colliders.append((name,c,size,angle))
def light(name,c,power,color,radius,game_range):
    lamps.append((name,c,color,game_range,power))
def star(p,c,r,mat='Star',tips=8):
    x,y,z=c;vs=[(x,y-.16*r,z),(x,y+.12*r,z)]
    for i in range(tips*2):
        t=i*pi/tips;s=r if i%2==0 else r*.39;vs.append((x+sin(t)*s,y,z+cos(t)*s))
    faces=[]
    for i in range(2*tips):
        a=2+i;b=2+(i+1)%(2*tips);faces.extend([(0,b,a),(1,a,b)])
    p.shape(vs,faces,mat)
def bow(p,c,s):
    x,y,z=c
    for sign in (-1,1):
        a=(x,y,z);b=(x+sign*s*.46,y+.018,z+s*.26);d=(x+sign*s*.55,y,z-s*.10);e=(x+sign*s*.30,y-.10*s,z+s*.05)
        p.shape([a,b,d,e],[(0,1,3),(1,2,3),(2,0,3),(0,2,1)],'Cranberry')
        tail=[(x,y,z),(x+sign*.13*s,y,z),(x+sign*.35*s,y+.02,z-s*.54),(x+sign*.18*s,y-.01,z-s*.48)]
        layers(p,[tail,[(u,v+.014,w) for u,v,w in tail]],'Wine')
    jewel(p,c,s*.14,'Cranberry',(1,.8,.85))
def garland(p,a,b,sag,thick=.19):
    A,B=Vector(a),Vector(b);length=(B-A).length;count=math.ceil(length/.19)
    def pos(t):return A.lerp(B,t)+Vector((0,0,-sag*sin(pi*t)))
    for i in range(count):
        t=(i+.5)/count;q=pos(t);tangent=(pos(min(1,t+.01))-pos(max(0,t-.01))).normalized()
        for side in (-1,1):
            lateral=Vector((-tangent.y,tangent.x,0))*side
            start=q-lateral*.015;tip=q+tangent*.27+lateral*random.uniform(.11,.24)+Vector((0,0,random.uniform(-.12,.14)))
            beam(p,start,tip,thick*.66,random.choice(['Leaf','Leaf','Fir','PineTips']),4,.012)
        if i%3==0:
            loc=q+Vector((0,-.13,-.13));practical.bulb(sys.modules[__name__],p,loc,i//3,.060)
        if i%8==0:jewel(p,q+Vector((-.06,-.09,.03)),.063,'Berry')
    bow(p,pos(.5)+Vector((0,-.17,.06)),.68)
# Tiled room floor and perimeter. The only exterior opening is the entrance at y=-7.5.
p=Part('01 | Hearthstone floor')
block(p,(0,0,-.16),(15,15,.24),'Grout');solid('Floor',(0,0,-.13),(15,15,.26))
for j in range(18):
    yy=-7.5+(j+.5)*15/18
    for i in range(-1,12):
        x0=max(-7.5,-7.5+(i+.5*(j%2))*1.5);x1=min(7.5,-7.5+(i+1+.5*(j%2))*1.5)
        if x1-x0>.05:block(p,((x0+x1)/2,yy,-.035),(x1-x0-.018,15/18-.018,.07),random.choice(['TileA','TileA','TileB','TileC']),bevel=.015)
p.finish()
p=Part('02 | Conservatory timber and windows')
for s in (-1,1):
    x=s*7.43
    for z,h,w,m in [(.392,.85,.16,'Walnut'),(.874,.135,.216,'OakLight'),(2.48,.075,.195,'Bronze'),(4.06,.18,.218,'Oak')]:block(p,(x,0,z),(w,14.57+w*.28,h),m)
    solid('Side glass',(x,0,2.05),(.17,15,4.1))
    for j in range(13):
        y=-7.38+j*1.23; block(p,(x,y,2.51),(.18,.075,3.24),'Oak');block(p,(x,y,.45),(.2,.12,.86),'OakLight')
for y in (-7.42,7.42):
    for left,right in ([(-7.5,-1.30),(1.30,7.5)] if y<0 else [(-7.5,7.5)]):
        mid=(left+right)/2;w=right-left
        for z,h,d,mat in [(.39,.85,.17,'Walnut'),(.863,.14,.22,'OakLight'),(2.4,.09,.19,'Bronze'),(4.1,.18,.23,'Oak')]:block(p,(mid,y,z),(w-.06+d*.21,d,h),mat)
        solid('End glass',(mid,y,2.12),(w,.18,4.24))
        for i in range(1,math.ceil(w/1.35)):block(p,(left+w*i/math.ceil(w/1.35),y,2.50),(.085,.14,3.22),'Oak')
    for x in (-1.36,1.36) if y<0 else ():
        block(p,(x,y,1.47),(.20,.32,3.0),'OakLight',bevel=.03)
    if y<0:block(p,(0,y,3.12),(2.92,.33,.36),'OakLight',bevel=.03);solid('Arrival lintel',(0,y,4.65),(2.8,.2,3.5))
# A few diagonal reflections and ice crystals catch the winter light at the pane edges.
for side in (-1,1):
    for y in [-6.7,-4.25,-1.8,.66,3.12,5.58]:
        for j in range(4):
            t=y+j*.07;z=1.02+j*.032
            beam(p,(side*7.40,t,z),(side*7.40,t+.09+j*.035,z+.13+j*.025),.008,'Snow',4)
p.finish()
def arc(x):return 4.03+2.85*math.sqrt(max(0,1-(x/7.46)**2))
p=Part('03 | Arched ribs and brass footings')
for y in (-7.34,-3.66,0,3.66,7.34):
    for s in (-1,1):
        x=s*7.34;block(p,(x,y,2.27),(.26,.32,3.56),'OakLight',bevel=.035)
        block(p,(x,y,.286),(.38,.44,.626),'Chestnut',bevel=.035)
        for z in (.59,3.9):block(p,(x,y,z),(.37,.42,.09),'Bronze',bevel=.018)
    pts=[(7.34*cos(pi*i/16),y,4.0+2.85*sin(pi*i/16)) for i in range(17)]
    curve(p,pts,.15,'OakLight',8)
for y in (-7.30,7.30):
    for x in (-6.1,-4.4,-2.7,-1.25,0,1.25,2.7,4.4,6.1):
        beam(p,(x,y,4.06),(x,y,arc(x)),.047,'Oak',6)
for x in [-6.65,-4.2,0,4.2,6.65]:
    beam(p,(x,-7.45,arc(x)),(x,7.45,arc(x)),.07,'Bronze')
p.finish()
p=Part('13 | Clear conservatory glass')
for side in (-1,1):
    x=side*7.435
    p.shape([(x,-7.4,.9),(x,7.4,.9),(x,7.4,4.05),(x,-7.4,4.05)],[(0,1,2,3)],'WindowGlass')
# Recess the foyer panes between the wing rails (-7.405) and oak stiles (-7.35).
# HallFinishes.Glaze also seats the panes of previously exported halls here.
for y in (-7.3775,7.405):
    for a,b in ([(-7.4,-1.45),(1.45,7.4)] if y<0 else [(-7.4,7.4)]):
        p.shape([(a,y,.88),(b,y,.88),(b,y,4.05),(a,y,4.05)],[(0,1,2,3)],'WindowGlass')
for i in range(16):
    a,b=pi*i/16,pi*(i+1)/16
    p.shape([(7.41*cos(t),y,4.1+2.86*sin(t)) for t,y in [(a,-7.42),(a,7.42),(b,7.42),(b,-7.42)]],[(0,1,2,3)],'WindowGlass')
p.finish()
p=Part('14 | Window draperies')
for side in (-1,1):
    for yy in (-6.76,-2.79,1.27,5.80):
        rings=[]
        for z,spread,draw in [(.16,.69,.12),(1.35,.43,.02),(1.70,.20,0),(2.01,.23,0),(3.28,.73,.13),(3.93,.91,.22)]:
            rings.append([(side*(7.09+.135*cos(i*2*pi/16)),yy+draw+spread*.5*sin(i*2*pi/16),z) for i in range(16)])
        layers(p,rings,'Wine')
        beam(p,(side*7.08,yy-.13,1.80),(side*7.08,yy+.14,1.84),.055,'Brass',7)
        curve(p,[(side*6.97,yy,1.82),(side*6.96,yy+.08,1.63),(side*6.97,yy+.10,1.52)],.017,'Brass')
p.finish()
p=Part('05 | Evergreen swags and bows')
for y in [-6.8,-3.1,.95,4.6]:
    # swag across the arch, pitched upward into the vault
    garland(p,(-7.24,y,4.02),(0,y,6.47),.37);garland(p,(0,y,6.47),(7.24,y,4.02),.37)
    bow(p,(0,y-.07,6.44),.9)
for x in (-7.18,7.18):
    for j in range(4):garland(p,(x,-7.26+j*3.63,3.86),(x,-7.26+(j+1)*3.63,3.86),.5)
p.finish()
# Rounded apron and two shallow steps. Flat top is a fan-shaped deck.
p=Part('06 | Cabaret stage')
def stage_ring(width,front,back,z):
    return [(width*cos(pi+i*pi/18),front+1.05*sin(pi+i*pi/18),z) for i in range(19)]+[(width,back,z),(-width,back,z)]
last=None
for w,f,back,z,mat in [(3.92,4.02,7.27,.006,'Chestnut'),(3.92,4.02,7.27,.15,'Chestnut'),
                        (3.76,4.32,7.24,.15,'Oak'),(3.76,4.32,7.24,.30,'Oak'),
                        (3.58,4.61,7.21,.30,'OakLight'),(3.58,4.61,7.21,.47,'OakLight')]:
    ring=stage_ring(w,f,back,z)
    if last:
        n=len(ring)
        p.shape(last+ring,[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)],mat)
    last=ring
p.shape(last,[tuple(range(len(last)))],'OakLight')
stage=p.finish()
p=Part('07 | Scalloped velvet curtains')
def curtain(x0,x1,y,base,height,waves,mat):
    nx=waves*5;vs=[]
    for row in range(5):
        t=row/4
        for i in range(nx+1):
            u=i/nx;v=u*2*pi*waves;vs.append((x0+(x1-x0)*u,y-.12*cos(v),base+t*height+(1-t)*.075*(1-cos(v))))
    faces=[]
    for j in range(4):
        for i in range(nx):
            a=j*(nx+1)+i;faces.append((a,a+1,a+nx+2,a+nx+1))
    p.shape(vs,faces,mat)
curtain(-3.62,3.62,7.05,.47,3.80,20,'Wine')
for s in [-1,1]:
    # Side panels taper at the tie and flare to the floor.
    rings=[]
    for z,width,xc in [(.51,.9,3.38),(1.7,.42,3.47),(2.15,.38,3.48),(3.35,.92,3.22),(4.42,1.14,3.12)]:
        rings.append([(s*xc+width*.53*cos(i*2*pi/16),6.79+.18*sin(i*2*pi/16),z) for i in range(16)])
    layers(p,rings,'Cranberry');lathe(p,(s*3.47,6.79,2.02),[(0,.23),(.13,.23)],'Brass')
scallops=[]
for i in range(3):
    x0=-3.65+i*2.43
    scallops.extend((x0+j*2.43/18,6.7,4.32-.42*sin(pi*j/18)) for j in range(0 if i==0 else 1,19))
curve(p,scallops,.145,'Cranberry',8)
curve(p,[(x,y-.07,z-.103) for x,y,z in scallops],.024,'Brass')
for side in (-1,1):
    block(p,(side*3.75,6.99,2.28),(.22,.27,4.56),'Chestnut',bevel=.03)
block(p,(0,6.99,4.47),(7.74,.28,.22),'Oak',bevel=.035)
garland(p,(-3.8,6.73,4.42),(3.8,6.73,4.42),.12);star(p,(0,6.46,4.52),.48)
p.finish()
def artwork(kind,file,name,pos,angle=0):
    p=Part(name);paint('Tripo painted '+kind,'ffffff',.13 if kind in ('microphone','chandelier') else .025)
    import_feature(ROOT/'Tripo'/file,p,kind)
    if kind=='microphone':
        # Restore a 30 cm grille on a life-size floor stand. The exported shaft bridges
        # the base and yoke with long straight edges; its texture follows the mesh.
        height=1.56
        p.v=[(x*.41,y*.41,height+(z-height)*.41) if z>height*.40 else (x*.82,y*.82,z)
             for x,y,z in p.v]
    if kind=='fir':
        paint('Tripo painted fir','b9e3d2',.02)
        p.v=[(.79*x,.79*y,z) for x,y,z in p.v]
        p.source_normals=[Vector((x/.79,y/.79,z)).normalized() for x,y,z in p.source_normals]
    if kind=='carriage':
        # Match the wheel contact gauge and boarding height of the working narrow-gauge line.
        p.v=[(x,.75*y,.80*z) for x,y,z in p.v]
        p.source_normals=[Vector((x,y/.75,z/.80)).normalized() for x,y,z in p.source_normals]
    trim_painted_faces(p)
    parts.append(p);instances.append((name,name,pos,angle))
    return name
artwork('microphone','Noel-Microphone.glb','Cabaret ribbon microphone',(0,4.98,.476))
lamp=artwork('chandelier','Noel-Chandelier.glb','Cabaret chandelier',(0,0,5.48))
for y in [-3.66,3.66]:instances.append(('Chandelier bay '+str(y),lamp,(0,y,5.48),0))
for y in (-3.66,0,3.66):
    light('Chandelier warm glass '+str(y),(0,y-.14,5.46),68,(1,.62,.32),.28,4.35)
p=Part('Cabaret proscenium and shell')
for side in (-1,1):
    x=side*3.90
    block(p,(x,6.60,2.34),(.39,.32,4.55),'Emerald',bevel=.04)
    for dx in [-.115,0,.115]:beam(p,(x+dx,6.425,.52),(x+dx,6.425,4.43),.021,'Brass',8)
    for z,w in [(.48,.55),(.65,.48),(4.36,.49),(4.51,.61)]:block(p,(x,6.6,z),(w,.45,.105),'Bronze',bevel=.023)
for width,height,z in [(4.0,1.24,4.43),(3.84,1.12,4.46)]:
    curve(p,[(width*cos(i*pi/32),6.57,z+height*sin(i*pi/32)) for i in range(33)],.042,'Brass',8)
for i in range(1,16):
    angle=i*pi/16
    beam(p,(.46*cos(angle),6.59,4.49+.32*sin(angle)),(3.78*cos(angle),6.59,4.46+1.1*sin(angle)),.022,'Bronze',6)
for i in range(1,24):
    angle=i*pi/24
    jewel(p,(3.98*cos(angle),6.49,4.43+1.24*sin(angle)),.050,'Star',n=7)
for i in range(1,24):
    angle=pi+i*pi/24
    jewel(p,(3.93*cos(angle),4.006+1.055*sin(angle),.088),.034,'AmberGlass',n=6)
for i in range(-6,7):
    x=i*.49
    # Thin inlaid plank joints above the deck. Keep the solid stage collider smooth.
    p.shape([(x+o,y,.479) for o,y in [(-.005,4.76),(.005,4.76),(.005,6.56),(-.005,6.56)]],[(0,1,2,3)],'Chestnut')
p.finish()
p=Part('Cabaret woven aisle')
# Adjacent strips share only an edge. Diamond motifs replace pieces of the field.
def strip(x0,x1,y0,y1,mat):
    p.shape([(x0,y0,.012),(x1,y0,.012),(x1,y1,.012),(x0,y1,.012)],[(0,1,2,3)],mat)
for side in (-1,1):
    for a,b,mat in [(.40,.427,'Brass'),(.427,.457,'Wine'),(.457,.47,'Bronze')]:
        lo,hi=sorted((side*a,side*b));strip(lo,hi,-7.31,2.91,mat)
for j in range(14):
    y=-7.31+j*.73
    corners=[(-.4,y,.012),(.4,y,.012),(.4,y+.73,.012),(-.4,y+.73,.012)]
    diamond=[(0,y+.18,.012),(.12,y+.365,.012),(0,y+.55,.012),(-.12,y+.365,.012)]
    for i in range(4):
        h=(i+1)%4
        p.shape([corners[i],corners[h],diamond[i],diamond[(i-1)%4]],[(0,1,2,3)],'Wine')
    p.shape(diamond,[(0,1,2,3)],'Cranberry')
p.finish()
light('Show | microphone key',(.35,4.78,3.45),185,(1,.61,.34),.65,4.5)
for s in [-1,1]:light('Curtain wash '+str(s),(s*2.5,6.33,.86),27,(1,.16,.085),.32,2.7)
def prototype(p):
    parts.append(p);return p.name
for kind,cell in [('chair',.024)]:
    p=Part('Tripo '+kind)
    paint('Tripo painted '+kind,'ffffff',.12 if kind=='lantern' else .04)
    import_feature(ROOT/'Tripo'/('Winterglass-'+kind.title()+'.glb'),p,kind)
    simplify_painted(p,cell)
    prototype(p)
candle=Part('Tripo chamberstick')
paint('Tripo painted chamberstick','ffffff',.15)
import_feature(ROOT/'Tripo/Midwinter-Chamberstick.glb',candle,'chamberstick')
simplify_painted(candle,.008)
trim_painted_faces(candle)
prototype(candle)
wick_top=max(v[2] for v in candle.v)
wick=[v for v in candle.v if v[2]>wick_top-.004]
wick_x=sum(x for x,y,z in wick)/len(wick);wick_y=sum(y for x,y,z in wick)/len(wick)
p=Part('Cabaret pedestal table')
lathe(p,(0,0,0),[(0,.35),(.035,.39),(.075,.36),(.095,.21),(.15,.15),(.20,.12),(.29,.087),(.57,.084),(.62,.14),(.68,.21),(.70,.28)],'Walnut',16)
lathe(p,(0,0,0),[(.065,.368),(.081,.35)],'Bronze',16)
lathe(p,(0,0,0),[(.695,.57),(.711,.66),(.76,.677),(.787,.66)],'OakLight',24)
lathe(p,(0,0,0),[(.715,.665),(.73,.671)],'Bronze',24)
prototype(p)
p=Part('Porcelain cocoa cup')
lathe(p,(0,0,0),[(0,.054),(.018,.066),(.11,.088),(.133,.087),(.139,.082)],'Ivory')
lathe(p,(0,0,.138),[(0,.076),(.001,.076)],'Coffee')
for i in range(3):
    x,y=[(-.022,.023),(.022,.012),(.003,-.032)][i]
    block(p,(x,y,.145),(.035,.031,.022),'Ivory',.4*i,bevel=.005)
curve(p,[(.07,0,.105),(.107,0,.115),(.132,0,.10),(.135,0,.068),(.116,0,.044),(.075,0,.046)],.012,'Ivory')
lathe(p,(0,0,-.006),[(0,.115),(.006,.12)],'Bronze',14)
prototype(p)
paint('Stemware','c8c0c9',.13)
p=Part('Rose glass')
lathe(p,(0,0,0),[(0,.072),(.012,.077),(.025,.031),(.035,.014),(.12,.015),(.135,.032),(.15,.055),(.226,.09),(.235,.087)],'Stemware',16)
lathe(p,(0,0,0),[(.143,.033),(.168,.055),(.196,.069),(.198,.070)],'Ruby',16)
lathe(p,(0,0,0),[(.232,.087),(.236,.088),(.238,.085)],'Bronze',16);prototype(p)
# Four tables across each of three gently staggered rows, with a clear central aisle.
layout=[
    (-5.56,2.46,[12,171,272]),(-1.98,1.85,[151,281]),(2.07,1.99,[34,255]),(5.48,2.29,[170,286,14]),
    (-5.42,-1.08,[163,307]),(-1.95,-1.35,[115,216,301]),(2.0,-1.16,[66,240,315]),(5.55,-.98,[23,192]),
    (-5.53,-4.87,[168,274,33]),(-1.87,-4.53,[141,266]),(2.03,-4.70,[36,276]),(5.51,-4.49,[165,270,28])]
p=Part('Audience star prototype')
star(p,(0,0,0),.16,'Star',6);prototype(p)
for i,(x,y,angles) in enumerate(layout,1):
    tables.append((x,y));instances.append((f'Table {i:02}','Cabaret pedestal table',(x,y,0),0))
    instances.append((f'Lantern {i:02}','Tripo chamberstick',(x,y,.788),radians(i*29)))
    yaw=radians(i*29);wx=x+wick_x*cos(yaw)-wick_y*sin(yaw);wy=y+wick_x*sin(yaw)+wick_y*cos(yaw)
    practical.make_flame(sys.modules[__name__],f'Candle wick {i:02}',(wx,wy,1.096),.014,.064,i*.7)
    instances.append((f"Audience star {i:02}","Audience star prototype",(x,y,1.25),0))
    solid(f'Table {i:02}',(x,y,.744),(1.12,1.12,.09))
    solid('Pedestal',(x,y,.36),(.32,.32,.72))
    light(f'Table glow {i:02}',(x,y,1.15),24,(1,.53,.24),.14,2.05)
    for j,degrees in enumerate(angles):
        t=radians(degrees);px=x+1.04*cos(t);py=y+1.04*sin(t);rot=t-pi/2
        chairs.append((px,py));n=len(chairs)
        instances.append((f'Seat {n:02}','Tripo chair',(px,py,0),rot))
        solid(f'Seat {n:02}',(px,py,.25),(.51,.49,.5),rot)
        solid('Chair back',(px-.20*sin(rot),py+.20*cos(rot),.68),(.48,.105,.42),rot)
        cup='Porcelain cocoa cup' if (i+j)%2 else 'Rose glass'
        instances.append((f'Place {n:02}',cup,(x+.445*cos(t),y+.445*sin(t),.797),t))
tx,ty=5.25,5.65
artwork('fir','Starfall-Nordmann.glb','Noel decorated fir',(tx,ty,.012),.21)
practical.tree(sys.modules[__name__],parts[-1],(tx,ty,.012),.21)
solid('Fir',(tx,ty,1.02),(1.5,1.5,2.04))
p=Part('12 | Theatre practicals')
for s in (-1,1):
    pos=(s*2.7,3.66,6.40)
    beam(p,(s*2.7,3.66,arc(s*2.7)),pos,.045,'Iron',6)
    beam(p,pos,(s*2.50,3.86,6.09),.165,'Ink',8)
    beam(p,(s*2.50,3.86,6.09),(s*2.48,3.88,6.06),.122,'Star',8)
    block(p,(s*3.0,3.61,.21),(.22,.06,.065),'Brass',bevel=.012)
    block(p,(s*3.0,3.574,.22),(.13,.016,.026),'Star')
p.finish()
for i,(z,dx,dy,hue) in enumerate([(.85,-.61,-.66,(1,.45,.20)),(1.93,.27,-.61,(1,.72,.44)),(2.94,-.28,-.32,(1,.60,.31))]):
    light(f'Tree bough {i}',(tx+dx,ty+dy,z),43,hue,.26,2.85)
light('Tree gold',(tx-.48,ty-.7,2.03),64,(1,.52,.19),.43,3.3)
for j,(x,y,w,d,h,a) in enumerate([(4.06,5.10,.64,.55,.51,-.18),(4.60,4.78,.48,.42,.36,.12),(5.33,4.44,.54,.50,.52,.14),(5.98,5.01,.47,.44,.38,-.21)]):
    p=Part(f'Parcel {j+1:02}');block(p,(0,0,h/2),(w,d,h),'Ruby' if j%2==0 else 'Ivory',bevel=.023)
    ribbon='Brass' if j%2==0 else 'Cranberry'
    # Open ribbon skins: the parcel supplies the backing. The top cross is tiled.
    for side in (-1,1):
        px=side*(w/2+.006);py=side*(d/2+.006)
        face=[(px,-.037,.016),(px,.037,.016),(px,.037,h),(px,-.037,h)]
        p.shape(face,[tuple(range(4)) if side>0 else (3,2,1,0)],ribbon)
        face=[(-.037,py,.016),(.037,py,.016),(.037,py,h),(-.037,py,h)]
        p.shape(face,[tuple(range(4)) if side<0 else (3,2,1,0)],ribbon)
    for a,b,c,e in [(-w/2,w/2,-.037,.037),(-.037,.037,.037,d/2),(-.037,.037,-d/2,-.037)]:
        p.shape([(a,c,h+.006),(b,c,h+.006),(b,e,h+.006),(a,e,h+.006)],[(0,1,2,3)],ribbon)
    bow(p,(0,0,h+.05),.32);prototype(p);instances.append((p.name,p.name,(x,y,0),a));gifts.append((p.name,x,y,w,d,h,a))
# The old vestibule leads directly into the south wing and its courtyard.
from winter_estate import build_estate
from types import SimpleNamespace
estate = build_estate(SimpleNamespace(**globals()))
solid('Vault containment',(0,0,7.25),(15,15,.2))
for j,y in enumerate((-4.2,2.2)):
    light(f'East casement {j}',(6.96,y,2.85),10,(.33,.45,.73),.34,3.1)
light('House amber',(0,-2,4.35),46,(1,.61,.40),.8,5.1)
light('Entry amber',(0,-8.1,2.23),46,(1,.59,.29),.32,3.25)
assert len(tables)==12 and len(chairs)==30
for i,(x,y) in enumerate(chairs):
    for a,b in chairs[:i]:assert math.hypot(a-x,b-y)>.58
extras=dict(colliders=[dict(name=n,center=[x,z,y],size=[w,h,d],yaw=-math.degrees(a)) for n,(x,y,z),(w,d,h),a in colliders],
            stageMesh=stage.name,seats=len(chairs),tables=len(tables),gifts=[dict(name=n,size=[w,h,d]) for n,x,y,w,d,h,a in gifts],entrance=[0,.04,-7.75],exit=[3.5,1,-7.78],microphone=[0,1.98,4.95])
# Each simultaneous arrival has a distinct clear spot in the hall, starting at the door.
# Candidate order follows rows from the entrance. Clearance also covers chair backs.
arrivals=[]
for yy in (-6.84,-6.0,-3.26,-2.72,.26,.73):
    for xx in (0,-.92,.92,-1.84,1.84,-2.76,2.76,-3.68,3.68,-4.60,4.60,-5.52,5.52,-6.44,6.44):
        obstructed=False
        for _,(cx,cy,cz),(w,d,h),angle in colliders:
            if cz+h/2<.055 or cz-h/2>1.9:continue
            dx,dy=xx-cx,yy-cy
            lx=max(0,abs(cos(angle)*dx+sin(angle)*dy)-w/2)
            ly=max(0,abs(-sin(angle)*dx+cos(angle)*dy)-d/2)
            if lx*lx+ly*ly<.45**2:obstructed=True;break
        if not obstructed and all(math.hypot(xx-a,yy-b)>.85 for a,_,b in arrivals):
            arrivals.append([xx,.55,yy])
extras["arrivalSlots"]=arrivals[:len(chairs)]
assert len(extras["arrivalSlots"])==30
extras.update(estate)
from surface_cleanup import trim_architecture
for mesh in parts:
    if mesh.name.startswith(('15 |','16 |','17 |','21 |','22 |','23 |','25 |','26 |','31 |','32 |','33 |','34 |','35 |','36 |','Glasswater creek','Lantern snow shed','Blue ice arcade','Solstice bell crossing','Crossing bell ','Excursion carriage','Express coach fairy lights')):
        trim_architecture(mesh)
write_map(OUT/'StarlightCabaret.glb',parts,instances,materials,extras,lamps)


