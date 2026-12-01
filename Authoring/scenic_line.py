"""Closed, graded railway. The rendered rails, walkable road and runtime share this centreline."""
import math
from bisect import bisect_right
from random import Random

# X, northing, height. Both platforms lie on tangent track.
KNOTS=[(29.65,-22.4,0),(29.65,-34,0),(29.65,-48,0),(29.65,-55,.12),
       (15,-63,.55),(-5,-62,1.1),(-16,-56,1.8),(-26,-55,2.4),(-36,-47,3.1),
       (-39,-32,4.1),(-34,-18,4.8),(-35,-3,4.4),(-28,10,3.5),(-17,18,2.8),
       (-6,18,2.3),(7,25,2.6),(20,23,2.3),(38,13,1.7),(42,3,1.15),
       (39,-4,.72),(34,-6,.33),(29.65,-9,.09),(29.65,-15.2,0)]
def sample():
    pts=[];stops=[]
    for i,b in enumerate(KNOTS):
        a,c,d=[KNOTS[(i+j)%len(KNOTS)] for j in (-1,1,2)]
        if i in (0,2):stops.append(len(pts))
        for j in range(16):
            t=j/16
            pts.append(tuple(.5*(2*B+(-A+C)*t+(2*A-5*B+4*C-D)*t*t+(-A+3*B-3*C+D)*t**3) for A,B,C,D in zip(a,b,c,d)))
    return pts,stops
POINTS,STOPS=sample()
def near(x,y):
    return min(math.hypot(x-a,y-b) for a,b,_ in POINTS)
def build(k):
    p=k.Part('Frostline rails and sleepers');ground=k.Part('Frostline road deck')
    pier=k.Part('Trestle towers and windbreaks')
    pts=POINTS;N=len(pts)
    def frame(i):
        x,y,z=pts[i%N];a,b=pts[(i-1)%N],pts[(i+1)%N]
        dx,dy=b[0]-a[0],b[1]-a[1];mag=math.hypot(dx,dy)
        return x,y,z,-dy/mag,dx/mag
    def at(i,off,h):
        x,y,z,nx,ny=frame(i);return (x+nx*off,y+ny*off,z+h)
    def ribbon(part,l,r,h,mat):
        for i in range(N):
            part.shape([at(i,l,h),at(i+1,l,h),at(i+1,r,h),at(i,r,h)],[(0,1,2,3)],mat)
    # The station slab lies at zero. The road sits above it with a 13 mm separation.
    k.paint('Frosted ballast','78879a',.07,.13)
    k.paint('Slate walkway','767981',.04,.11)
    ribbon(ground,-2.75,-1.03,.013,'Slate walkway');ribbon(ground,-1.03,1.15,.013,'Frosted ballast')
    ribbon(ground,1.15,1.56,.013,'Fresh snow')
    for side in (-.59,.59):
        for off1,h1,off2,h2,mat in [(-.047,.076,-.036,.171,'Iron'),(-.036,.171,.036,.171,'Bronze'),(.036,.171,.047,.076,'Iron')]:
            for i in range(N):
                p.shape([at(i,side+off1,h1),at(i+1,side+off1,h1),at(i+1,side+off2,h2),at(i,side+off2,h2)],[(0,1,2,3)],mat)
    lengths=[0]
    for i in range(N):lengths.append(lengths[-1]+math.dist(pts[i],pts[(i+1)%N]))
    def marker(s):
        i=bisect_right(lengths,s)-1;t=(s-lengths[i])/(lengths[i+1]-lengths[i]);return i,t
    for j in range(round(lengths[-1]/.65)):
        i,t=marker(j*lengths[-1]/round(lengths[-1]/.65))
        a,b=pts[i],pts[(i+1)%N];x,y,z=[v+(w-v)*t for v,w in zip(a,b)]
        heading=math.atan2(b[1]-a[1],b[0]-a[0])+math.pi/2
        k.block(p,(x,y,z+.046),(1.90,.16,.057),'Chestnut',heading)
    # Retaining walls, cross-braced trestles and snow shoulders follow the grade.
    for i in range(N):
        for side in (-2.75,1.56):
            top=at(i,side,.012);end=at(i+1,side,.012)
            low=-.30 if 7*16<=i<13*16 else min(-.25,top[2]-.18)
            if 7*16<=i<13*16:low=top[2]-.28
            pier.shape([top,end,(end[0],end[1],low),(top[0],top[1],low)],[(0,1,2,3)],'Oak' if 7*16<=i<13*16 else 'Mountain')
        if i%5==0 and 7*16<=i<13*16:
            for side in (-2.54,1.39):
                a=at(i,side,-.21);b=at(i+5,side,-.21)
                k.beam(pier,(a[0],a[1],-.26),a,.14,'Walnut',7)
                k.beam(pier,(a[0],a[1],.11),b,.090,'OakLight',6)
                k.beam(pier,a,(b[0],b[1],.11),.071,'Oak',6)
        if i%4==0 and pts[i][2]>1.2:
            a=at(i,-2.70,0);b=at(i+4,-2.70,0)
            k.beam(pier,a,(a[0],a[1],a[2]+.87),.061,'Chestnut',6)
            k.beam(pier,(a[0],a[1],a[2]+.83),(b[0],b[1],b[2]+.83),.045,'Bronze',6)
            dx,dy=b[0]-a[0],b[1]-a[1]
            k.solid('Trestle handrail',((a[0]+b[0])/2,(a[1]+b[1])/2,(a[2]+b[2])/2+.44),
                    (math.hypot(dx,dy),.10,.85),math.atan2(dy,dx))
    ground.finish();p.finish();pier.finish()
    return {'expressPath':[[x,z,y] for x,y,z in pts], 'expressSouthIndex':STOPS[1]}

def scenery(k):
    from meshio_cabaret import import_feature,simplify_painted
    rng=Random(37203)
    for kind in ('cedar','birch'):
        name='Frostline '+kind
        p=k.Part(name)
        k.paint('Tripo painted '+kind,'ffffff',.025)
        import_feature(k.ROOT/'Tripo'/('Frostline-'+kind.title()+'.glb'),p,kind)
        simplify_painted(p,.16 if kind=='cedar' else .11)
        k.prototype(p)
        groups=[(-47,-36),(-29,-63),(38,-55),(34,26)] if kind=='cedar' else [(-45,-13),(-20,27),(5,32),(50,7)]
        for g,(gx,gy) in enumerate(groups):
            planted=[]
            for _ in range(80):
                x,y=gx+rng.uniform(-6,6),gy+rng.uniform(-6,6)
                if near(x,y)<5.2 or any(math.hypot(x-a,y-b)<3.6 for a,b in planted):continue
                k.instances.append((f'{name} grove {g}-{len(planted)}',name,(x,y,-.29),rng.random()*6.28));planted.append((x,y))
                if len(planted)==5:break
    p=k.Part('Glasswater creek and moraine')
    k.paint('Deep glacial ice','406477',.24,.09)
    k.paint('Vein of ice','a3c6d0',.12,.22)
    # Snow cuttings frame the southern approach. The downhill bank breaks into rock shelves.
    for i in range(62,110):
        x,y,z=POINTS[i];u,v,h=POINTS[i+1]
        a,b=POINTS[i-1],POINTS[(i+2)%len(POINTS)]
        def shoulder(x,y,z,dx,dy,j,dist):
            length=math.hypot(dx,dy)
            return (x-dy*dist/length,y+dx*dist/length,z)
        for near_dist,far_dist,up1,up2,mat in [(1.65,4.2,-.3,1.0,'Fresh snow'),(4.2,6.8,1.0,-.28,'Frost tips')]:
            pts=[]
            for j,off,hill in [(i,near_dist,up1),(i+1,near_dist,up1),(i+1,far_dist,up2),(i,far_dist,up2)]:
                xx,yy,zz=POINTS[j];prev=POINTS[j-1];nxt=POINTS[j+1]
                profile=math.sin(math.pi*(j-62)/48)**1.2
                top=-.28+profile*(zz+1.4+.63*math.sin(j*.27)) if hill>0 else hill
                pts.append(shoulder(xx,yy,top,nxt[0]-prev[0],nxt[1]-prev[1],j,off))
            p.shape(pts,[(0,1,2),(0,2,3)],mat)
    for x1,y1,x2,y2 in [(-55,-74,54,-53),(-55,7.6,54,40),(-55,-53,-25,7.6),(33.55,-53,54,7.6)]:
        k.solid('Outer snowfield',((x1+x2)/2,(y1+y2)/2,-.53),(x2-x1,y2-y1,.44))
    prev=None
    for i in range(50):
        x=-65+i*.99;y=-29+3.4*math.sin(i*.13)+.035*i
        width=1.45+.65*(1+math.sin(i*.19))
        row=[(x,y-width,-.225),(x,y+width,-.225)]
        if prev:p.shape([prev[0],row[0],row[1],prev[1]],[(0,1,2,3)],'Deep glacial ice')
        prev=row
        if i%3==0:
            k.curve(p,[(x-.36,y-.83,-.208),(x,y-.21,-.208),(x-.19,y+.31,-.208),(x+.21,y+.7,-.208)],.018,'Vein of ice',4)
    for cx,cy in [(-48,-42),(-53,-35),(-30,-70),(15,36),(46,16),(-18,35)]:
        for _ in range(5):
            x,y=cx+rng.uniform(-2.5,2.5),cy+rng.uniform(-2,2);w=rng.uniform(1.1,3.0);h=rng.uniform(.9,3.4)
            if near(x,y)<w+3:continue
            ring=[(x+w*math.cos(j*math.pi/4),y+w*.73*math.sin(j*math.pi/4),-.32) for j in range(8)]
            rim=[(x+(a-x)*.65+.21,y+(b-y)*.7,h*(.66+.16*math.sin(j+cx))) for j,(a,b,_) in enumerate(ring)]
            k.layers(p,[ring,rim],'Mountain')
            k.layers(p,[[(a,b,c+.025) for a,b,c in rim],[(x+(a-x)*.39,y+(b-y)*.39,h+.09*math.sin(j)) for j,(a,b,_) in enumerate(rim)]],'Fresh snow')
    for i in (36,61,88,119,145,171,199,225,260,285,305,331):
        x,y,z=POINTS[i];a,b,_=POINTS[i+1];length=math.hypot(a-x,b-y)
        x,y=x+2.57*(b-y)/length,y-2.57*(a-x)/length
        k.beam(p,(x,y,z+.02),(x,y,z+1.12),.065,'Petrol',7)
        k.jewel(p,(x,y,z+1.19),.088,'Filament honey',(1,1,1.36),7)
        if i not in (36,61):k.light('Frostline marker '+str(i),(x,y,z+1.32),65,(1,.72,.48),.22,6.2)
    for i,(x,y,z) in enumerate([(-42,-33,3.15),(-30,-55,2.28),(-20,23,2.35),(4,31,2.27),(40,14,1.85)]):
        k.light('Blue snow return '+str(i),(x,y,z),78,(.42,.64,.91),.6,8.6)
    p.finish()
