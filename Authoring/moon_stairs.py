"""The stair art and private client/server solids use the same helix."""
import json
from math import sin, cos, tan, atan, degrees, tau, pi, sqrt
from pathlib import Path

INNER, OUTER, AXIS_Z = .55, 1.51, 3.8
TRACK = (INNER+OUTER)/2
TURN, TURNS = 3.24, 2
FLOOR, CEILING = -TURN*TURNS, -2.52
LANDING = 11*pi/8
DATA = Path(__file__).resolve().parents[1]/'Server/data/library_stairs.json'


def polar(a,r,h):
    return -r*cos(a), h, AXIS_Z+r*sin(a)


def spiral_plates(box,edge,near,far):
    # Cover the surrounding room with thin boards, cutting out the well
    # to within a few centimetres of its rail.
    def floor(x1,x2,z1,z2):
        box(((x1+x2)/2,-.06,(z1+z2)/2), (x2-x1,.12,z2-z1))
    floor(-edge,edge,near,AXIS_Z-OUTER)
    floor(-edge,edge,AXIS_Z+OUTER,far)
    for i in range(32):
        u,v=OUTER*(i/16-1),OUTER*((i+1)/16-1)
        r=sqrt(OUTER**2-((u+v)/2)**2)
        floor(-edge,-r,AXIS_Z+u,AXIS_Z+v)
        floor(r,edge,AXIS_Z+u,AXIS_Z+v)
        if v<=0:
            floor(-r,min(r,-v/tan(LANDING)),AXIS_Z+u,AXIS_Z+v)

    # A continuous load-bearing ramp underneath the individual visible
    # treads. Neighbouring plates meet on the centre line and overlap at
    # the outside edge, so a capsule can climb without a step-up impulse.
    n=36
    da=tau/n
    pitch=atan(TURN/n/(2*TRACK*tan(da/2)))
    for i in range(n*TURNS):
        a=(i+.5)*da
        h=-(i+.5)*TURN/n
        box(polar(a,TRACK,h-.06/cos(pitch)),
            (OUTER-INNER+.035,.12,(2*OUTER*tan(da/2)+.01)/cos(pitch)),a,pitch)
        # Continue the outer rail under the glass, opening onto the archive
        # tangentially at the last tread. Close off the low space beneath it.
        top=h+2.32
        bottom=FLOOR if h<FLOOR+2.15 else h-.16
        box(polar(a,OUTER,(top+bottom)/2),(.052,top-bottom,2*OUTER*tan(da/2)+.012),a)
    for i in range(32):
        a=(i+.5)*tau/32
        box(polar(a,INNER,(2.62+FLOOR)/2),(.045,2.62-FLOOR,2*INNER*tan(pi/32)+.01),a)
        if a<LANDING:
            box(polar(a,OUTER,.1),(.048,5,2*OUTER*tan(pi/32)+.008),a)
    box(polar(LANDING,TRACK,1.30),(OUTER-INNER,2.6,.052),LANDING)


def solids(furniture,village):
    boxes=[]
    def box(p,size,yaw=0,pitch=0):
        boxes.append([round(v,6) for v in (*p,*size,degrees(yaw),degrees(pitch))])

    from moon_descent import DEPTH, SCALE, WELL_Z, layout
    spiral_plates(box,3.75,-.25,7.9)

    # Use the same geometry, scaled uniformly, at the archive opening.
    def lower(p,size,yaw=0,pitch=0):
        x,y,z=p
        box((x*SCALE,FLOOR+y*SCALE,WELL_Z+(z-AXIS_Z)*SCALE),
            tuple(v*SCALE for v in size),yaw,pitch)
    spiral_plates(lower,6/SCALE,AXIS_Z+(AXIS_Z-WELL_Z-6)/SCALE,AXIS_Z+(AXIS_Z-WELL_Z+6)/SCALE)
    for (x,y,z),size,yaw,pitch in layout()[0]:
        box((x,FLOOR+y,WELL_Z+z),size,yaw,pitch)
    for (x,y,z),size,yaw,pitch in village:
        box((x,FLOOR+y-DEPTH,WELL_Z+z),size,yaw,pitch)
    for k in (-1,1):
        box((6.1*k,FLOOR+2,AXIS_Z),(.2,4,12.4))
        box((0,FLOOR+2,AXIS_Z+6.1*k),(12,4,.2))
    # Under the circular cornice, preserve clearance over the spiral.
    for i in range(32):
        a=(i+.5)*tau/32
        box(polar(a,5.1,CEILING+.08),(7.12,.16,2*8.7*tan(pi/32)),a)
    for x,y,z,w,h,d in furniture:
        box((x,FLOOR+y,AXIS_Z+z),(w,h,d))
    return boxes


def write_solids(furniture,village):
    DATA.write_text('[\n'+',\n'.join('  '+json.dumps(b) for b in solids(furniture,village))+'\n]\n')


def spiral(lower=False):
    from places import Shape
    from pocket_room import DARK, GOLD, GILT, GLASS, LIT, MOON, NIGHT, TEAL, LOCAL, UP
    from winter_details import loop, egg, tube, cylinder
    from random import Random
    s,lamps=Shape(),[]
    rand=Random(732)
    def bead(m,p,r):
        egg(s,LOCAL,m,p,(r,)*3,n=8,h=5)
    def arc(m,start,end,r,h,w,fall=0):
        count=max(4,round(56*(end-start)/tau))
        tube(s,LOCAL,m,[polar(start+(end-start)*i/count,r,h-fall*i/count)
                        for i in range(count+1)],w,7)
    def strip(m,a,b,r,t,y):
        s.quad(m,polar(a,r,y),polar(a,t,y),polar(b,t,y),polar(b,r,y))
    def wall(m,a,b,r,y,h,out=False):
        q=[polar(a,r,y),polar(a,r,h),polar(b,r,h),polar(b,r,y)]
        s.quad(m,*(q[::-1] if out else q))
    def ray(m,a,r,t,y,h):
        s.quad(m,polar(a,r,y),polar(a,t,y),polar(a,t,h),polar(a,r,h))

    # Spiral with visible risers. At the middle of each step the runner and
    # the top of its continuous collision ramp share the same height.
    count=24
    step=TURN/count
    for i in range(count*TURNS):
        a,b=tau*i/count,tau*(i+1)/count
        y=.016-step*(i+.5)
        runner='Peacock velvet' if lower else 'Wine velvet'
        edge='Midnight' if lower else 'Port velvet'
        for r,t,m in [(.521,.642,'Chestnut'),(.642,.671,GILT),(.671,.707,TEAL),
                      (.707,.782,edge),(.782,.793,'Honey silk'),(.793,1.267,runner),
                      (1.267,1.278,'Honey silk'),(1.278,1.352,edge),(1.352,1.388,TEAL),
                      (1.388,1.417,GILT),(1.417,1.535,'Chestnut')]:
            strip(m,a,b,r,t,y)
        # Alternating lozenges in the runner's woven borders. The dark and
        # bright halves follow the direction of the pile down each step.
        for r in (.744,1.315):
            c=(a+b)/2
            tip=polar(c+.056/r,r,y+.004)
            base=polar(c-.056/r,r,y+.004)
            for sign,m in [(-1,GOLD),(1,GILT)]:
                u,v=(base,tip) if sign==1 else (tip,base)
                s.tri(m,u,polar(c,r+sign*.024,y+.004),v,(0,0),(.5,.5),(1,0))
        strip(GOLD,a,a+.018,.56,1.503,y+.002)
        strip(NIGHT,a,b,1.535,.521,y-.174)
        for r,out in ((.521,False),(1.535,True)):
            wall(DARK,a,b,r,y-.176,y,out)
            wall(GOLD,a,b,r+(.003 if out else -.003),y-.052,y-.024,out)
        ray(DARK,a,1.535,.521,y,y+(step if i else step/2))
        ray(GOLD,a,1.535,.521,y+.012,y+.037)
        ray(DARK,b,.521,1.535,y-step-.174,y-.174)
        s.log(GOLD,LOCAL,polar(b,.532,y-.181),polar(b,1.525,y-.181),.013,6,GOLD)
        if i%3==0:
            # Inset directional chevrons on the path down.
            for k in (-1,1):
                s.plank(MOON,LOCAL,polar(a+.089,TRACK+k*.105,y+.004),
                        polar(a+.169,TRACK,y+.004),.023,.006)
        elif i%3==1:
            # A second, smaller woven point below each lit arrow.
            for k in (-1,1):
                q=[polar(a+t,TRACK+k*r,y+.005) for t,r in
                   ((.056,.086),(.116,0),(.141,0),(.086,.086))]
                s.quad('Honey silk',*(q if k<0 else q[::-1]))
        for r in (INNER,OUTER):
            h=y+.91+step/2
            if r==OUTER and i<19:continue
            s.log(GOLD,LOCAL,polar(a,r,y-.022),polar(a,r,h),.025,7,GOLD)
            if i%3==0:
                bead(GILT,polar(a,r,h-.074),.052)
                if r==INNER:bead(GLASS,polar(a,r,h+.046),.044)
    for r in (INNER,OUTER):
        for h,m,w in [(.9,'Rail brass',.043),(.844,DARK,.024),(.331,GOLD,.019)]:
            arc(m,0,tau*TURNS,r,h,w,-FLOOR)
        for y in (0,FLOOR):
            cylinder(s,LOCAL,(-r,y+.5,AXIS_Z),UP,.057,1.0,TEAL,n=10)
            bead(GOLD,(-r,y+.963,AXIS_Z),.108)
            bead(LIT,(-r,y+1.104,AXIS_Z),.084)
            lamps.append((-r,y+1.164,AXIS_Z,1,.557,.221,1.28,2.52))

    # Brass rail follows the upper cut. Only the west approach has a gap.
    for y,m,w in [(.916,'Rail brass',.042),(.854,DARK,.027),(.228,GOLD,.019)]:
        arc(m,0,LANDING,OUTER,y,w)
        s.log(m,LOCAL,polar(LANDING,OUTER,y),polar(LANDING,INNER,y),w,7,m)
    for i in range(1,23):
        r,a=OUTER,i*LANDING/22
        cylinder(s,LOCAL,polar(a,r,.461),UP,.026,.922,GOLD,n=7)
        bead(GLASS if i%4==2 else GILT,polar(a,r,.816),.049)
        if i%2==0:
            for k in (-1,1):
                for h in (.236,.828):
                    s.log(GOLD,LOCAL,polar(a,r,h),polar(a+k*.081,r,.522),.011,5,GOLD)
    for r in (.56,.88,1.2):
        cylinder(s,LOCAL,polar(LANDING,r,.466),UP,.037,.931,GOLD,n=7)
    # Fine inlays on the clear landing, with arrows at the head of the stair.
    for r in (.553,.607,.711,1.412):
        arc(GILT,LANDING,tau,r,.027,.012)
    for i in range(7):
        a=LANDING+(tau-LANDING)*i/6
        s.log(GOLD,LOCAL,polar(a,.566,.024),polar(a,1.509,.024),.012,6,GOLD)
    for i in range(3):
        for k in (-1,1):
            z=AXIS_Z-1.982+i*.174
            s.plank(GLASS,LOCAL,(-TRACK+.103*k,.033,z),(-TRACK,.033,z+.086),.024,.011)
    for r in (1.514,1.558):
        loop(s,LOCAL,GOLD,(0,-.041,AXIS_Z),r,.034,steps=96)

    # Narrow gilt stacks line the first turn. Their faces look inward.
    bindings=['Wool','Forest cloth','Midnight','Marigold','Tanned leather','Post green','Plum']
    for i in range(24):
        a,b=tau*i/24,tau*(i+1)/24
        wall(NIGHT,a,b,1.569,CEILING,.025)
        strip(DARK,a,b,1.62,1.515,-.022)
        wall(DARK,a,b,1.515,-.022,.021)
        for j in range(6):
            y=-2.482+j*.407
            wall(GOLD if j%3==0 else DARK,a,b,1.539,y,y+.047)
            for k in range(4):
                t=a+(k+.03)*(b-a)/4
                u=t+.239*(b-a)
                m=rand.choice(bindings)
                high=rand.uniform(.311,.399)
                edition=(i*3+j)%7==0
                if edition:
                    high=.379
                    m=bindings[(i+j*3)%len(bindings)]
                wall(m,t,u,1.546,y+.047,y+high)
                wall(GILT if k%2 else GOLD,t,u,1.542,y+.102,y+.119)
                if (i+j+k)%3!=0:
                    wall(GOLD,t,u,1.542,y+high-.047,y+high-.033)
                if edition or (i+j+k)%5==1:
                    mid=(t+u)*.5
                    wall(NIGHT,t+.007,u-.007,1.54,y+.162,y+.236)
                    wall('Honey silk',mid-.016,mid+.016,1.537,y+.207,y+.215)
                    wall(GILT,mid-.011,mid+.011,1.537,y+.186,y+.193)
        if i%2==0:
            cylinder(s,LOCAL,polar(a,1.518,-1.24),UP,.03,2.516,GOLD,n=7)
        if i%4==1:
            y=-.638 if i%8==1 else -1.741
            cylinder(s,LOCAL,polar(a,1.44,y),UP,.069,.278,LIT,n=8)
            for h in (-.16,.16):
                cylinder(s,LOCAL,polar(a,1.44,y+h),UP,.093,.053,GOLD,n=8)
                egg(s,LOCAL,'Patina',polar(a,1.44,y+h*1.16),(.078,.058,.078),n=8,h=4)
            # The four bent ribs make the wall lamp read as a caged lantern.
            for k in (-1,1):
                tube(s,LOCAL,GILT,[polar(a+k*da,r,y+h) for da,r,h in
                     [(0,1.362,.159),(.038,1.383,.069),(.038,1.383,-.069),(0,1.362,-.159)]],.009,5)
            lamps.append((*polar(a,1.262,y),1,.558,.234,1.34,2.613))

    # A hanging armillary in the hollow core. Closer turns of the stair
    # glide past the planets as the reader circles the glass.
    cylinder(s,LOCAL,(0,FLOOR/2,AXIS_Z),UP,.044,-FLOOR,GLASS,n=10)
    for j in range(7):
        h=-.376-j*.941
        r=.218+.117*cos(j*2.57)
        ember=j%2==0
        egg(s,LOCAL,'Planet vermilion' if ember else 'Polar blue',(0,h,AXIS_Z),(r,)*3,n=22,h=13)
        # A slanted equator and meridian clasp tie each globe to its spindle.
        if r>.2:
            tilt=.51*sin(j*1.73+.71)
            tube(s,LOCAL,GILT,[(r*cos(a)*cos(tilt),h+r*cos(a)*sin(tilt),AXIS_Z+r*sin(a))
                               for a in [i*tau/32 for i in range(32)]],.008,5,True)
        for sign in (-1,1):
            cylinder(s,LOCAL,(0,h+sign*r,AXIS_Z),UP,.063,.049,GOLD,GILT,n=9)
        for k in (-1,1):
            tube(s,LOCAL,GILT if k>0 else GOLD,
                 [polar(i*tau/48,.396,h+.167*sin(i*tau/48+j)*k) for i in range(48)],.012,6,True)
        bead(MOON,polar(j*2.55,.396,h+.167*sin(j*3.55)),.057)
        lamps.append((0,h+.324,AXIS_Z,.27,.761,1,1.64,2.69))
    # Fill the low wedge under the final flight with panelled wood.
    for i in range(32,48):
        a,b=tau*i/24,tau*(i+1)/24
        h=-(i+.5)*step-.153
        if h<FLOOR:continue
        wall(TEAL,a,b,1.494,FLOOR,h,True)
        wall(GOLD,a,b,1.496,h-.041,h,True)
        cylinder(s,LOCAL,polar(a,1.495,(FLOOR+h)/2),UP,.018,h-FLOOR,GOLD,n=6)
    if not lower:cornice(s)
    return s,lamps


def cornice(s):
    from pocket_room import GOLD, GILT, LIT, LOCAL
    from winter_details import loop, egg
    # The lower ceiling ends at a circular opening. The diagonal ribs meet
    # the corners of the room with no surface crossing the path.
    for i in range(64):
        a,b=tau*i/64,tau*(i+1)/64
        def outer(t):
            return polar(t,6/max(abs(cos(t)),abs(sin(t))),CEILING)
        s.quad('Starlit',polar(b,1.54,CEILING),outer(b),outer(a),polar(a,1.54,CEILING))
        if not i%4:
            s.log(GOLD,LOCAL,polar(a,1.595,CEILING),outer(a),.032,6,GOLD)
        if i%4==2:
            s.log(GOLD,LOCAL,polar(a,3.08,CEILING),polar(a,3.08,CEILING-.37),.013,6,GOLD)
            egg(s,LOCAL,LIT,polar(a,3.08,CEILING-.43),(.079,)*3,n=8,h=5)
    for r in (1.562,1.756,3.09,4.68):
        loop(s,LOCAL,GILT,(0,CEILING-.023,AXIS_Z),r,.049,steps=72)
