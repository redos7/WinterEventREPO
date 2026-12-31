"""The snow tunnel against the train: every corner of its timber, iron and ice, and every box the world has of it, stands clear of
the coaches, the engine and a rider who leans 0.75 m out (Authoring/snow_tunnel.py).    python3 Authoring/verify_tunnel.py"""
import json,math,pathlib,sys
sys.path.insert(0,str(pathlib.Path(__file__).resolve().parent))
import snow_tunnel as T
from train_sweep import sweep
def places(points):
    """(s, o, h) of points near the line, by the nearest step of 4 cm along it."""
    axis=[];s=T.FROM-1.5
    while s<T.TO+1.5:axis.append((s,T.rail(s),T.way(s)));s+=.04
    for p in points:
        lo,hi=0,len(axis);best=min(range(0,hi,25),key=lambda i:math.hypot(axis[i][1][0]-p[0],axis[i][1][2]-p[2]));best=min(range(max(0,best-26),min(hi,best+27)),key=lambda i:math.hypot(axis[i][1][0]-p[0],axis[i][1][2]-p[2]))
        s,q,(tx,tz)=axis[best];yield s,(p[2]-q[2])*tx-(p[0]-q[0])*tz,p[1]-q[1]
CLIMB=.115          # how much higher the ends of a level coach ride over the climbing line
def snowroof(u):
    """The coach's snowy roof `u` metres from its middle (TrainDress: crown 3.85, eaves 3.55 at 1.02 m, and 0.18 m of skin and snow)."""
    return 4.03-.30*min(1.,max(0.,u)/1.02)**2
body,lean=sweep(T.POINTS,T.FROM-1.5,T.TO+1.5)
def check(name,points,least_side,least_top):
    side=top=9.;where=None
    for s,o,h in places(points):
        i=min(len(body)-1,max(0,round((s-T.FROM+1.5)/.1)));b=body[i][0 if o<0 else 1];l=lean[i][0 if o<0 else 1]
        if .25<h<3.0:
            gap=abs(o)-l
            if gap<side:side,where=gap,(round(s,1),round(o,2),round(h,2))
        if h>=1.2 and abs(o)<b+.12:top=min(top,h-snowroof(abs(o)-(b-1.07))-CLIMB)
        elif 3.0<=h<snowroof(1.02)+CLIMB:side=min(side,abs(o)-b)
    print('%-34s %5.2f m beside, %5.2f m over the train at the least; nearest at (s, o, h) %s'%(name,side,top,where));assert side>least_side and top>least_top,(name,side,top)
for part in T.parts:
    if part.name.startswith('Tunnel snow'):continue
    check(part.name,sorted({tuple(round(c,3) for c in p) for p in part.v}),.20,.02)
FACES=set(T.wood.t)
corners=[]
for b in T.boxes:
    a=math.radians(b['yaw']);c,s=math.cos(a),math.sin(a);x,y,z=b['center'];w,h,d=[v/2 for v in b['size']]
    for u in [k/6-1 for k in range(13)]:
        for v in (-1,1):
            for q in (-1,1):corners.append((x+u*w*c+v*d*s,y+q*h,z-u*w*s+v*d*c))
            corners.append((x+u*w*c+v*d*s,T.rail(80)[1]+1.2 if y-h<T.rail(80)[1]+1.2<y+h else y,z-u*w*s+v*d*c))
check('boxes',corners,.20,.02)
# Each face wears the strip it was given, read as Unity reads a picture (v from its lower edge): a long face with the strip of cut
# ends showed rings on the boards (the first look in the game, 30 Dec).
made=T.out(T.wood);strips={}
for i in range(0,len(T.wood.v)-3):
    if (i,i+1,i+2) not in FACES or (i,i+2,i+3) not in FACES:continue
    size=max(math.dist(T.wood.v[i+a],T.wood.v[i+b]) for a,b in ((0,1),(1,2),(2,3),(3,0)));k=int((1-sum(made['uv'][i+q][1] for q in range(4))/4)*T.ROWS)
    if size>.70:strips[k]=strips.get(k,0)+1
print('long faces by strip of the sheet:',dict(sorted(strips.items())));assert 7 not in strips and strips[0]>400,strips          # (the widest real end, a stump's under the great portal, has 0.66 m)
tree=min(math.hypot(p[0]+18,p[2]+44.5) for part in T.parts for p in part.v);print('nearest to the great tree\'s middle: %.2f m (its clear ground: 8.4 m)'%tree);assert tree>8.40
sign=min(math.hypot(p[0]-10.4,p[2]+60.3) for part in T.parts for p in part.v);print('nearest to the crossing\'s western sign: %.2f m'%sign);assert sign>4
