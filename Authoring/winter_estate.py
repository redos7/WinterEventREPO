"""The south wing, snowy courtyard and distant landscape. Coordinates are metres, Z up."""
from math import cos, sin, pi
import random


def build_estate(k):
    rng = random.Random(192412)
    for name, color, glow in [
        ('Fresh snow','aabbcf',.060), ('Ice blue','788da9',.012), ('Blue spruce','244451',0),
        ('Frost tips','9cadc1',.015), ('Hearth brick','80504c',0), ('Plaster','ab8880',0),
        ('Charred firewood','292522',0), ('Petrol','31565c',0), ('Lit pane','dea175',.40), ('Pearl','fff0c9',1.25),
        ('Moon shadow','dfd8bf',1.0), ('Apron stone','73808d',0), ('Purple dusk','494364',.52),
        ('Blue dusk','263855',.60), ('Polar night','101b34',.8), ('Mountain','39465d',.018),
        ('Frost ridge','62738c',.032), ('Aurora','74959f',1.2), ('Frost star','bfcee0',1.02)
    ]:
        k.paint(name,color,0,glow)
    floors=[]
    def slab(p,name,c,size,material):
        k.block(p,c,size,material)
        k.solid(name,c,size)
        floors.append([c[0]-size[0]/2,c[1]-size[1]/2,c[0]+size[0]/2,c[1]+size[1]/2])
    def object_box(p,name,center,size,material):
        k.block(p,center,size,material,bevel=.035)
        k.solid(name,center,size)
    def wall(p,x1,y1,x2,y2,material,window=False):
        dx,dy=abs(x2-x1),abs(y2-y1)
        x,y=(x1+x2)/2,(y1+y2)/2
        if window:
            pane=window if isinstance(window,str) else 'WindowGlass'
            levels=[(.49,.98,material),(1.74,1.52,pane),(2.98,.96,material)]
        else:
            levels=[(1.73,3.46,material)]
        for z,h,mat in levels:
            k.block(p,(x,y,z),(dx+.16,dy+.16,h),mat)
        k.solid('Timber partition',(x,y,1.73),(dx+.16,dy+.16,3.46))
        for z in (.17,1,2.53,3.38):
            k.block(p,(x,y,z),(dx+.21,dy+.21,.075),'Chestnut')
        if window:
            # Real sightlines between the oak stiles; catch warm and cool light on the leadwork.
            for hh in (1.24,2.12):
                k.block(p,(x,y,hh),(dx+.105,dy+.105,.040),'Bronze')
            for j in range(1,max(2,round((dx+dy)/.56))):
                t=j/max(2,round((dx+dy)/.56))
                k.block(p,(x1+(x2-x1)*t,y1+(y2-y1)*t,1.76),(.034,.040,1.44),'Bronze')
        count=max(1,round((dx+dy)/1.55))
        for i in range(count+1):
            t=i/count
            k.block(p,(x1+(x2-x1)*t,y1+(y2-y1)*t,1.72),(.19,.20,3.44),'Oak')
    def opening(p,x,y,side,span=2.8):
        for sign in (-1,1):
            a=x+(span/2*sign if not side else 0)
            b=y+(span/2*sign if side else 0)
            k.block(p,(a,b,1.65),(.25,.25,3.3),'OakLight',bevel=.025)
            k.block(p,(a,b,.25),(.31,.31,.5),'Chestnut')
        k.block(p,(x,y,3.04),(.28 if side else span+.32,span+.32 if side else .28,.32),'OakLight')
        k.solid('Door lintel',(x,y,3.16),(.28 if side else span+.32,span+.32 if side else .28,.52))
    def rug(p,x,y,w,d):
        for z,dw,dd,mat in [(.011,0,0,'Wine'),(.018,.16,.16,'Brass'),(.025,.22,.22,'Cranberry')]:
            k.block(p,(x,y,z),(w-dw,d-dd,.008),mat)
        for sign in [-1,1]:
            for i in range(12):
                k.block(p,(x+(i-5.5)*(w-.2)/12,y+sign*(d/2+.045),.02),(.064,.11,.02),'Bronze')
    def roof(p,x,w):
        # Two shallow pitched roof planes with a snowy overhang and exposed rafters.
        def z(y):return 3.52+max(0,(3.75-abs(y+10.75))*.34)
        for a,b in [(-14.52,-10.75),(-10.75,-6.98)]:
            rings=[[(x-w/2,a,z(a)+h),(x+w/2,a,z(a)+h),(x+w/2,b,z(b)+h),(x-w/2,b,z(b)+h)] for h in (0,.15)]
            k.layers(p,rings,'Fresh snow')
            soffit=[(vx,vy,vz-.027) for vx,vy,vz in rings[0]]
            p.shape(soffit,[(3,2,1,0),(0,1,2,3)],'Oak')
        for end in [-1,1]:
            xx=x+end*(w*.5-.12)
            gable=[(xx,-14,3.44),(xx,-7.50,3.44),(xx,-10.75,4.78)]
            p.shape(gable,[(0,1,2),(2,1,0)],'Chestnut')
        for xx in (x-w*.40,x,x+w*.40):
            for a,b in [(-14.38,-10.75),(-10.75,-7.14)]:
                k.beam(p,(xx,a,z(a)-.12),(xx,b,z(b)-.12),.12,'OakLight',6)
        k.solid('Room roof',(x,-10.75,4.06),(w,6.55,.14))
    p=k.Part('15 | South wing architecture')
    for x,w,mat in [(-9,8,'Petrol'),(0,10,'Plaster'),(9,8,'Chestnut')]:
        slab(p,'Wing floor',(x,-10.75,-.12),(w,6.5,.24),'Oak')
        for i in range(16):
            yy=-14+(i+.5)*6.5/16
            k.block(p,(x,yy,.001),(w-.02,.393,.012),rng.choice(['Oak','Oak','OakLight','Chestnut']))
        roof(p,x,w+.22)
        for lo,hi in [(x-w/2,x-1.5),(x+1.5,x+w/2)]:
            wall(p,lo,-14,hi,-14,mat,True)
        opening(p,x,-14,False,3)
        # Side rooms each have a second door into the foyer.
        if x:
            wall(p,x-w/2,-7.51,x+w/2,-7.51,mat)
        else:
            wall(p,-5,-7.51,-1.4,-7.51,mat)
            wall(p,1.4,-7.51,5,-7.51,mat)
    for x in [-13,13]:
        wall(p,x,-14,x,-12.12,'Plaster',True)
        wall(p,x,-9.38,x,-7.51,'Plaster',True)
        opening(p,x,-10.75,True,2.74)
    for x in [-5,5]:
        wall(p,x,-14,x,-12.15,'Plaster')
        wall(p,x,-9.35,x,-7.51,'Plaster')
        opening(p,x,-10.75,True)
    # Eave swags and hanging tradesigns distinguish the three open doorways from the garden.
    for xx in [-9,0,9]:
        # Projecting cross gables give each room its own snowy roofline at street level.
        span=2.03 if xx else 2.45
        ridge=4.97 if xx else 5.42
        gable=[(xx-span,-14.87,3.40),(xx+span,-14.87,3.40),(xx,-14.87,ridge)]
        p.shape(gable,[(0,1,2),(2,1,0)],'Petrol' if xx<0 else 'Walnut')
        for sd in [-1,1]:
            tip=(xx+span*sd,-14.89,3.4)
            k.beam(p,tip,(xx,-14.89,ridge),.095,'OakLight',6)
            # Meet the main roof along a valley. A rectangular gable ran its low
            # snowy eaves all the way through the interior to the ridge.
            edge = xx+sd*(span+.16)
            rings = [[(edge,-15,3.38+h), (edge,-14.90,3.38+h),
                      (xx,-10.75,4.79+h), (xx,-15,ridge+.06+h)] for h in (0,.13)]
            k.layers(p,rings,'Fresh snow')
            for j in [1,2]:
                off=span*j/3
                k.block(p,(xx+sd*off,-14.91,(3.4+ridge-(ridge-3.4)*j/3)/2),(.08,.09,(ridge-3.4)*(1-j/3)),'OakLight')
            k.beam(p,(xx+sd*1.48,-14.14,2.65),(xx+sd*1.48,-14.88,3.36),.085,'Oak',6)
        k.beam(p,(xx-span,-14.92,3.4),(xx+span,-14.92,3.4),.095,'OakLight',6)
        k.star(p,(xx,-14.96,3.78),.24,'Brass',6)
        for side in [-1,1]:
            k.garland(p,(xx+side*1.48,-14.26,3.21),(xx+side*3.77,-14.26,3.24),.29,.14)
        for side in [-1,1]:
            k.beam(p,(xx+side*.52,-14.46,3.38),(xx+side*.52,-14.46,3.06),.024,'Bronze')
        k.block(p,(xx,-14.47,2.84),(1.38,.15,.58),'Chestnut',bevel=.065)
        k.block(p,(xx,-14.56,2.84),(1.24,.045,.47),'Petrol',bevel=.055)
        if xx==0:
            k.star(p,(xx,-14.61,2.84),.19,'Star',8)
        elif xx<0:
            k.block(p,(xx,-14.61,2.81),(.45,.065,.24),'Ivory')
            k.block(p,(xx,-14.65,2.81),(.052,.023,.26),'Cranberry')
            k.bow(p,(xx,-14.65,2.96),.24)
        else:
            k.lathe(p,(xx,-14.64,2.75),[(0,.18),(.045,.18),(.09,.125),(.22,.052)],'Brass',10)
            k.jewel(p,(xx,-14.65,2.72),.045,'Star')
    k.block(p,(11.15,-8.12,4.46),(.90,.70,2.68),'Hearth brick',bevel=.055)
    for z in (4.67,5.14,5.63):
        k.block(p,(11.15,-8.12,z),(.96,.74,.10),'Chestnut')
    k.block(p,(11.15,-8.12,5.83),(1.13,.92,.18),'Fresh snow',bevel=.04)
    # Foyer coat pegs, runner, round brass mirror and marked return door.
    rug(p,0,-10.68,2.5,5.8)
    k.block(p,(-3.45,-7.75,1.75),(2.30,.18,.19),'OakLight')
    for i in range(4):
        xx=-4.26+i*.52
        k.beam(p,(xx,-7.81,1.76),(xx,-8.02,1.85),.036,'Brass')
        if i%2==0:k.lathe(p,(xx,-7.98,.75),[(0,.21),(.16,.24),(.84,.12),(1,.06)],'Wine',7)
    k.block(p,(3.5,-7.69,1.32),(1.68,.16,2.64),'Chestnut',bevel=.06)
    k.block(p,(3.5,-7.79,1.6),(1.24,.06,1.45),'Petrol',bevel=.04)
    k.star(p,(3.5,-7.84,1.84),.25,'Brass',4)
    k.jewel(p,(4.08,-7.86,1),.07,'Brass')
    p.finish()
    p=k.Part('16 | Ribbon workshop')
    rug(p,-9,-10.95,4.2,2.35)
    object_box(p,'Wrapping bench',(-9,-8.53,.53),(3.85,1.24,1.06),'Petrol')
    k.block(p,(-9,-8.53,1.09),(4.04,1.4,.13),'OakLight',bevel=.05)
    for xx in [-10.35,-9.55,-8.72,-7.85]:
        k.block(p,(xx,-9.18,.65),(.62,.08,.33),'Oak')
        k.block(p,(xx,-9.24,.69),(.19,.06,.04),'Brass')
    for i in range(5):
        x=-10.45+i*.57
        k.beam(p,(x,-8.17,1.3),(x+.4,-8.17,1.3),.145,['Wine','Ivory','Emerald','Berry','Honey'][i],10)
        k.beam(p,(x-.008,-8.17,1.3),(x+.014,-8.17,1.3),.158,'Bronze',10)
    k.block(p,(-9,-8.81,1.18),(1.05,.50,.04),'Ivory',.09)
    k.star(p,(-9,-8.82,1.59),.41,'Brass',5)
    for i in range(3):
        xx=-12.35
        yy=-8.35-i*.45;hh=.38+i*.15
        object_box(p,'Gift stock',(xx,yy,hh/2),(.76,.63,hh),['Ruby','Emerald','Ivory'][i])
        k.block(p,(xx,yy,hh/2),(.13,.65,hh+.015),'Brass')
        k.bow(p,(xx,yy,hh+.04),.37)
    k.garland(p,(-10.95,-7.80,3.10),(-7.12,-7.80,3.10),.24)
    k.light('Workshop pendant',(-9,-9.4,2.92),113,(1,.70,.41),.5,6)
    p.finish()
    p=k.Part('17 | Carillon hearth lounge')
    rug(p,9,-10.95,4.4,2.3)
    object_box(p,'Stone hearth',(11.15,-8.3,.17),(2.15,1.42,.34),'TileB')
    k.artwork('hearth','Midwinter-Hearth.glb','Carillon carved fireplace',(11.15,-8.23,.32))
    k.block(p,(11.15,-7.98,2.79),(1.1,.64,1.24),'Hearth brick',bevel=.045)
    k.solid('Chimney',(11.15,-8.20,1.2),(2.05,.95,2.10))
    for i in range(3):
        k.beam(p,(10.81,-8.73+i*.07,.385),(11.45,-8.7+i*.06,.405),.063,'Charred firewood',7)
    k.practical.fire(k,p,(11.15,-8.70,.44),'Hearth',.34)
    k.light('Hearth fire',(11.05,-9.24,1.06),99,(1,.44,.19),.3,4.8)
    k.light('Stone mantel bounce',(10.54,-10.42,2.29),49,(1,.74,.53),.5,3.2)
    # Brass bells hang in graduated sizes with a visible clapper beneath each.
    for x in [6.13,9.25]:
        k.block(p,(x,-8.38,1.13),(.17,.3,2.26),'Chestnut')
    k.block(p,(7.69,-8.38,2.29),(3.35,.27,.19),'OakLight',bevel=.035)
    for i in range(3):
        xx=6.75+i*.92;r=.36-i*.037
        k.beam(p,(xx,-8.38,2.28),(xx,-8.38,2.05),.024,'Iron')
        k.lathe(p,(xx,-8.38,1.35+.095*i),[(0,r),(.095,r*1.03),(.17,r*.75),(.42,r*.48),(.55,r*.13)],'Brass',14)
        k.jewel(p,(xx,-8.38,1.32+.095*i),.083,'Bronze')
    for yy in [-12.79]:
        object_box(p,'Lounge bench',(12.11,yy,.32),(.82,1.52,.64),'Wine')
        k.block(p,(12.49,yy,.7),(.18,1.55,.73),'Cranberry',bevel=.05)
    k.light('Bell room lamp',(8.4,-10.55,2.9),104,(1,.64,.36),.55,6.1)
    k.light('Cloakroom lamp',(0,-10.66,2.85),93,(1,.65,.40),.55,6)
    p.finish()
    p=k.Part('18 | Snow court and lantern walks')
    slab(p,'Courtyard floor',(0,-20.75,-.17),(27,13.5,.34),'Fresh snow')
    for row in range(16):
        yy=-14.4-row*.79
        for lane in (-9,0,9):
            for i in (-1,0,1):
                k.block(p,(lane+i*.59+.07*(row%2),yy,.014),(.57,.74,.026),'Apron stone',rng.uniform(-.03,.03),.014)
    for x in range(-8,9):
        for y in [-20.3,-21.02]:
            k.block(p,(x,y,.033),(.95,.68,.021),'Apron stone',bevel=.02)
    # A continuous low fence keeps players on the snow and frames sight lines.
    def rail(x1,y1,x2,y2):
        length=((x2-x1)**2+(y2-y1)**2)**.5
        pieces=round(length/2.35)
        for j in range(pieces+1):
            t=j/pieces;xx=x1+(x2-x1)*t;yy=y1+(y2-y1)*t
            k.block(p,(xx,yy,.55),(.19,.19,1.1),'Chestnut',bevel=.025)
            k.lathe(p,(xx,yy,1.10),[(0,.17),(.15,.025)],'Fresh snow',4,pi/4)
        for z in (.35,.76):
            k.beam(p,(x1,y1,z),(x2,y2,z),.071,'Oak',4)
        k.solid('Garden rail',((x1+x2)/2,(y1+y2)/2,.66),(abs(x2-x1)+.16,abs(y2-y1)+.16,1.32))
    for a,b in [(-13.35,-10.55),(-7.45,7.45),(10.55,13.35)]:rail(a,-27.34,b,-27.34)
    rail(-13.35,-27.34,-13.35,-14)
    rail(13.35,-27.34,13.35,-22.1)
    rail(13.35,-18.5,13.35,-14)
    for x,y in [(-4,-15.5),(4,-15.5),(-7,-21.5),(7,-21.5),(-3.6,-25.9),(3.6,-25.9)]:
        k.lathe(p,(x,y,0),[(0,.28),(.12,.27),(.22,.15),(.35,.095),(2.13,.069),(2.17,.23)],'Iron',8)
        k.lathe(p,(x,y,2.15),[(0,.17),(.40,.235)],'Lit pane',6)
        for i in range(6):
            a=i*pi/3
            k.beam(p,(x+cos(a)*.172,y+sin(a)*.172,2.15),(x+cos(a)*.236,y+sin(a)*.236,2.55),.018,'Ink')
        k.lathe(p,(x,y,2.53),[(0,.28),(.09,.27),(.24,.065),(.34,.025)],'Iron',6)
        k.solid('Lantern post',(x,y,1.13),(.27,.27,2.26))
        k.light('Garden lantern '+str((x,y)),(x,y,2.37),39,(1,.6,.30),.24,4.1)
    # A sheltered fire circle in the west and a parcel sleigh in the east give the
    # crossing paths two distinct destinations. Their footprints stay off the paths.
    fx,fy=-4.9,-18.3
    k.lathe(p,(fx,fy,0),[(0,.96),(.17,.99),(.29,.87)],'TileC',12)
    k.lathe(p,(fx,fy,.28),[(0,.71),(.04,.69)],'Ink',12)
    for i in range(10):
        a=2*pi*i/10
        k.block(p,(fx+.85*cos(a),fy+.85*sin(a),.31),(.36,.21,.20),'Apron stone',a+pi/2,.045)
    for i in range(7):
        a=i*2*pi/7
        k.beam(p,(fx+.55*cos(a),fy+.55*sin(a),.31),(fx-.26*cos(a),fy-.26*sin(a),.49),.10,'Charred firewood',7)
    k.practical.fire(k,p,(fx,fy,.47),'Brazier',.38)
    k.solid('Fire bowl',(fx,fy,.25),(1.65,1.65,.5))
    k.light('Courtyard fire',(fx,fy,1.05),113,(1,.39,.16),.42,5.9)
    for direction in (-1,1):
        yy=fy+direction*1.38
        k.beam(p,(fx-.73,yy,.33),(fx+.73,yy,.33),.22,'OakLight',8)
        for xx in (fx-.48,fx+.48):
            k.beam(p,(xx,yy-.26,.13),(xx,yy+.26,.13),.12,'Chestnut',7)
        k.solid('Fireside log',(fx,yy,.27),(1.52,.44,.54))
    sx,sy=4.78,-18.24
    from meshio_cabaret import import_feature
    sleigh=k.Part('Tripo parcel sleigh')
    k.paint('Tripo painted sleigh','ffffff',.14)
    import_feature(k.ROOT/'Tripo/Winterglass-Sleigh.glb',sleigh,'sleigh')
    k.prototype(sleigh);k.instances.append((sleigh.name,sleigh.name,(sx,sy,.01),0))
    k.solid('Sleigh',(sx,sy,.6),(2.72,1.34,1.20))
    # Toasting prop stays hidden until someone at this client holds a marshmallow over the fire.
    cooking=k.Part('Toasting fork')
    k.beam(cooking,(fx+1.38,fy-.32,.80),(fx+.24,fy,.97),.026,'OakLight',7)
    k.block(cooking,(fx+.24,fy,.98),(.17,.16,.16),'Ivory',bevel=.043)
    cooking.finish()
    # A string of small festoon lanterns marks each side walk without cutting across the view of the moon.
    for side in [-1,1]:
        pts=[]
        for j in range(19):
            t=j/18
            pts.append((side*(4+3*t),-15.5-6*t,2.82-.33*sin(pi*t)))
        k.curve(p,pts,.016,'Iron',5)
        for x,y,z in pts[2:-1:2]:
            k.beam(p,(x,y,z),(x,y,z-.08),.024,'Bronze',5)
            k.jewel(p,(x,y,z-.125),.065,'Star',(.82,.82,1.1),7)
    # Tall freestanding armillary beacon, stepped plinth and an open star cage.
    bx,by=0,-23.3
    for z,r,h,mat in [(0,1.12,.18,'TileB'),(.18,.83,.22,'Ice blue'),(.40,.50,.76,'Petrol'),(1.16,.63,.13,'Brass')]:
        k.lathe(p,(bx,by,z),[(0,r),(h*.78,r),(h,r*.91)],mat,8,pi/8)
    for tilt in (-.53,.53):
        points=[(bx+.67*cos(i*pi/16),by+tilt*sin(i*pi/16),2.08+.89*sin(i*pi/16)) for i in range(33)]
        k.curve(p,points,.04,'Brass')
    k.star(p,(bx,by,2.09),.45,'Brass',8)
    k.solid('Star beacon',(bx,by,.85),(1.43,1.43,1.7))
    p.finish()
    # Separate meshes make the lit state visible on every client.
    for i,(x,y,z) in enumerate([(-9,-8.86,1.58),(7.68,-8.48,2.57),(bx,by+.01,2.09)]):
        p=k.Part('Festival light '+str(i))
        k.star(p,(x,y-.045,z),[.33,.24,.51][i],'Star',8)
        if i==2:
            for j in range(28):
                a=j*2*pi/14;rr=.93 if j<14 else .78
                k.jewel(p,(x+rr*cos(a),y+rr*sin(a),1.7+.82*(j%7)/7),.052,'Pearl',n=5)
        p.finish()
    k.light('Festival beacon glow',(bx,by,2.9),125,(1,.71,.36),.55,7)
    from midnight_post import build_midnight_post
    mystery=build_midnight_post(k,slab,wall,rug,object_box)
    from winterglass import build_line
    railway=build_line(k,slab,wall,opening,rug,object_box)
    from express_yard import build_express
    build_express(k,slab)
    import scenic_line
    line=scenic_line.build(k)
    from night_sky import MOON_BEARING,MOON_ELEVATION
    direction=(cos(MOON_BEARING)*cos(MOON_ELEVATION),sin(MOON_BEARING)*cos(MOON_ELEVATION),sin(MOON_ELEVATION))
    # Aim the same moon through the hall glazing and onto three outdoor walking surfaces.
    for i,(x,y,z,d,r,power) in enumerate([(2,-24,.06,14,23,92),(15,-15,.10,11,19,55),(29,-43,.08,10,20,68),(3,-1,.10,8,13,29)]):
        pos=tuple(c+d*v for c,v in zip((x,y,z),direction))
        k.light('Moon shaft '+str(i),pos,power,(.54,.68,.94),.36,r)
    winter_landscape(k,rng)
    scenic_line.scenery(k)
    import starfall_route
    starfall_route.build(k)
    return dict(**mystery,**railway,**line,walkFloors=[[-7.5,-7.5,7.5,7.5]]+floors,
                festivalStations=[[-9,1.25,-9.18],[7.68,1.5,-8.68],[0,1.45,-23.3]],
                firepit=[fx,.86,fy], accessibleBounds=[-46,-70,49,33])


def winter_landscape(k,rng):
    # A closed local sky and ground enclose the annex even when the host level uses a different sky.
    p=k.Part('19 | Winter horizon')
    from night_sky import build_sky
    build_sky(k)
    k.block(p,(0,-9,-.52),(175,183,.42),'Ice blue')
    from scenic_line import near
    for j in range(38):
        angle=j*2*pi/38;r=rng.uniform(65,76)+(6 if sin(angle)<-.55 else 0)
        x,y=r*cos(angle),-9+r*sin(angle);w=rng.uniform(6.1,10.8);h=rng.uniform(4.1,11.8)
        if 5<x<32 and y<-39:y-=7
        outline=[(x+w*cos(i*pi/4),y+w*sin(i*pi/4),-.5) for i in range(8)]
        peak=(x+w*.16,y,h)
        ledge=[(x+(xx-x)*.34+w*.1,y+(yy-y)*.34,h*(.57+.13*(i%3))) for i,(xx,yy,_) in enumerate(outline)]
        for i in range(8):
            j2=(i+1)%8
            p.shape([outline[i],outline[j2],ledge[j2],ledge[i],peak],[(0,1,2,3)],'Mountain')
            p.shape([ledge[i],ledge[j2],peak],[(0,1,2)],'Frost ridge')
    p.finish()
    # Three reusable conifers with irregular lobes and faceted, overhanging snow caps.
    trees=[]
    for variant,h in enumerate((3.35,4.75,6.4)):
        p=k.Part('Snow-laden spruce '+str(variant+1))
        k.lathe(p,(0,0,-.1),[(0,.15),(h*.56,.10)],'Chestnut',7)
        for tier in range(4):
            z=h*(.11+.177*tier);r=h*(.225-.038*tier);height=h*(.43-.022*tier)
            n=14;phase=.31*tier+.8*variant
            jitter=[rng.uniform(.94,1.08)*(1 if i%2 else .77) for i in range(n)]
            def ring(rr,zz,notch):
                return [(rr*r*jitter[i]*cos(phase+i*2*pi/n),rr*r*jitter[i]*sin(phase+i*2*pi/n),z+height*zz+(i%2)*notch*height) for i in range(n)]
            k.layers(p,[ring(.86,.0,.11),ring(1,.13,.105),ring(.41,.68,.04),ring(.035,1,0)],'Blue spruce' if tier%2==0 else 'Fir')
            k.layers(p,[ring(.84,.27,.11),ring(.87,.32,.09),ring(.40,.71,.035),ring(.02,1.035,0)],'Frost tips' if tier%2==0 else 'Fresh snow')
            for lobe in range(5):
                angle=phase+lobe*2*pi/5
                root=(.48*r*cos(angle),.48*r*sin(angle),z+.48*height)
                tip=(1.02*r*cos(angle+.14),1.02*r*sin(angle+.14),z+.06*height)
                k.beam(p,root,tip,.12*r,'Blue spruce',5,.025)
                cap=(root[0],root[1],root[2]+.055*r)
                end=(tip[0]*.95,tip[1]*.95,tip[2]+.066*r)
                k.beam(p,cap,end,.071*r,'Frost tips',5,.012)
        trees.append(k.prototype(p))
    def plant(x,y,variant,i):
        mesh=trees[variant]
        if i>4 and i%5==0 and near(x,y)<12:mesh='Frostline '+('cedar' if i%2 else 'birch')
        k.instances.append((f'Winter spruce {i:03}',mesh,(x,y,-.12),rng.uniform(0,2*pi)))
    sites=[(-11.6,-25.7,2),(-10.7,-24.55,0),(11.6,-25.7,2),(12,-18.02,0),(-12.04,-17.35,1)]
    for i,(x,y,v) in enumerate(sites):
        plant(x,y,v,i)
        k.solid('Garden spruce',(x,y,1),(.82,.82,2))
    for i in range(250):
        x=rng.uniform(-36,36);y=rng.uniform(-44,23)
        if near(x,y)<5.4:continue
        if -28.4<x<-19 and -17.2<y<-6.5:continue
        if 10.5<x<35 and -57<y<-13:continue
        if abs(x)<15 and -44<y<-26:continue
        if (-14.8<x<14.8 and -28.8<y<9) or (abs(x)<23 and -16<y<-5):continue
        plant(x,y,rng.randrange(3),i+5)
    # Low drifts build up against rails and across the forest, clear of walking lanes.
    p=k.Part('20 | Wind-carved snowbanks')
    for x,y in [(-12.12,-26),(12,-26.3),(-12.3,-17.8),(12,-17.8),(-4.8,-26.5),(5.55,-26.55)]:
        k.jewel(p,(x,y,-.16),1,'Fresh snow',(1.25,.72,.46),9)
    for i in range(57):
        x=rng.uniform(-33,33);y=rng.uniform(-40,20)
        if near(x,y)<5.4:continue
        if -28.4<x<-19 and -17.2<y<-6.5:continue
        if 10.5<x<35 and -57<y<-13:continue
        if abs(x)<16 and -45<y<-26:continue
        if (-14<x<14 and -28<y<9) or (abs(x)<24 and -17<y<-5):continue
        k.jewel(p,(x,y,-.29),1,'Fresh snow',(rng.uniform(1.1,3.5),rng.uniform(.85,2.5),rng.uniform(.45,.93)),8)
    p.finish()
