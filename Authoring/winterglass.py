"""Winterglass terminus. The two garden entrances form a loop around an illuminated model railway."""
import math
from random import Random
from meshio_cabaret import import_feature

# Single-line enamel lettering uses local X/Z coordinates and stays legible at game resolution.
STROKES={
'A':'00 14 20/01 21','B':'00 04 14 23 12 02/12 21 10 00','C':'24 14 04 00 10 20',
'D':'00 04 14 23 21 10 00','E':'20 00 04 24/02 12','F':'00 04 24/02 12',
'G':'24 04 00 20 22 12','H':'00 04/02 22/20 24','I':'04 24/14 10/00 20',
'J':'04 24 21 10 00','K':'00 04/24 02 20','L':'04 00 20','M':'00 04 12 24 20',
'N':'00 04 20 24','O':'10 00 04 24 20 10','P':'00 04 14 23 22 02','Q':'00 04 24 20 00/11 20',
'R':'00 04 14 23 22 02/12 20','S':'24 04 02 22 20 00','T':'04 24/14 10',
'U':'04 01 10 21 24','V':'04 10 24','W':'04 00 12 20 24','X':'04 20/00 24',
'Y':'04 12 24/12 10','Z':'04 24 00 20','0':'00 04 24 20 00','3':'04 24 22 12/22 20 00'}

def sign(k,p,label,x,y,z,unit,front=1):
    span=(len(label)*3.3-1.3)*unit
    k.block(p,(x,y,z+2*unit),(span+.32,.12,4*unit+.20),'Petrol',bevel=.04)
    for i,ch in enumerate(label):
        if ch==' ':continue
        for stroke in STROKES[ch].split('/'):
            points=[(x+front*(span*.5-(i*3.3+int(pt[0]))*unit),y+front*.073,z+int(pt[1])*unit) for pt in stroke.split()]
            k.curve(p,points,unit*.18,'Ivory',5)

def build_line(k,slab,wall,opening,rug,furniture):
    rng=Random(1912)
    k.paint('Station night glass','2f4264',.10,.22)
    k.paint('Glacier glass','668baa',.12,.24)
    def move(p,pos):
        k.prototype(p);k.instances.append((p.name,p.name,pos,0))
    def disc(p,x,y,z,r,depth,mat):
        k.beam(p,(x,y-depth/2,z),(x,y+depth/2,z),r,mat,32)
    # Entrances at both ends of the courtyard; the central platform and both side rooms join up.
    p=k.Part('31 | Winterglass station walls')
    for x,w,material in [(-9,8,'Petrol'),(0,10,'Chestnut'),(9,8,'Ice blue')]:
        slab(p,'Wing floor',(x,-31.5,-.12),(w,8,.24),'TileB')
        for i in range(int(w)):
            for j in range(8):
                k.block(p,(x-w/2+i+.5,-35+j,.004),(.98,.98,.018),
                        ('TileC' if (i+j)%2 else 'TileB') if x<=0 else ('Ice blue' if (i+j)%2 else 'Fresh snow'))
        if x:
            for a,b in [(x-w/2,x-1.48),(x+1.48,x+w/2)]:wall(p,a,-27.5,b,-27.5,material,'Glacier glass' if x>0 else True)
            opening(p,x,-27.5,False,2.96)
            wall(p,x-w/2,-35.5,x+w/2,-35.5,material)
        else:
            wall(p,-5,-27.5,5,-27.5,material,'Station night glass')
            for a,b in [(-5,-1.35),(1.35,5)]:wall(p,a,-35.5,b,-35.5,material)
            opening(p,0,-35.5,False,2.7)
    for x in [-5,5]:
        for a,b in [(-35.5,-33.0),(-30.0,-27.5)]:wall(p,x,a,x,b,'Petrol')
        opening(p,x,-31.5,True,3)
    for x in [-13,13]:wall(p,x,-35.5,x,-27.5,'Chestnut',True)
    slab(p,'Wing floor',(0,-38.5,-.12),(8,6,.24),'Midnight')
    for x in [-4,4]:wall(p,x,-41.5,x,-35.5,'Midnight')
    wall(p,-4,-41.5,4,-41.5,'Midnight')
    p.finish()
    p=k.Part('32 | Station canopy and clock tower')
    for x,w,h in [(-9,8,4.40),(0,10,5.35),(9,8,4.40),(0,8,4.15)]:
        y=-38.5 if h==4.15 else -31.5
        half=3.04 if h==4.15 else 4.12
        for s in [-1,1]:
            corners=[(x-w/2,y+s*half,3.47),(x+w/2,y+s*half,3.47),(x+w/2,y,h),(x-w/2,y,h)]
            k.layers(p,[corners,[(a,b,c+.14) for a,b,c in corners]],'Fresh snow')
            p.shape([(a,b,c-.045) for a,b,c in corners],[(0,1,2,3),(3,2,1,0)],'Oak')
            for bx in [x-w*.44,x,x+w*.44]:k.beam(p,(bx,y+s*half,3.39),(bx,y,h-.09),.096,'OakLight',7)
        for xx in [x-w/2,x+w/2]:
            p.shape([(xx,y-half,3.45),(xx,y+half,3.45),(xx,y,h)],[(0,1,2),(2,1,0)],'Chestnut')
        k.solid('Canopy overhead',(x,y,h+.08),(w,half*2,.14))
    k.block(p,(0,-28.4,5.55),(2.7,2.1,2.74),'Petrol',bevel=.09)
    for x in [-1.22,1.22]:k.block(p,(x,-27.31,5.46),(.17,.16,2.9),'OakLight')
    disc(p,0,-27.28,5.83,.94,.19,'Brass');disc(p,0,-27.13,5.83,.805,.12,'Ivory')
    for i in range(12):
        a=i*math.pi/6
        k.beam(p,(.65*math.sin(a),-27.048,5.83+.65*math.cos(a)),(.75*math.sin(a),-27.048,5.83+.75*math.cos(a)),.024,'Ink')
    for xx,zz in [(-.41,.30),(.17,.58)]:k.beam(p,(0,-27.03,5.83),(xx,-27.03,5.83+zz),.038,'Ink')
    k.lathe(p,(0,-28.4,6.89),[(0,2.06),(.11,2.04),(1.43,.09)],'Fresh snow',4,math.pi/4)
    k.lathe(p,(0,-28.4,8.28),[(0,.07),(.39,.045)],'Brass');k.star(p,(0,-28.4,8.79),.20,'Star',6)
    sign(k,p,'WINTERGLASS',0,-27.31,2.64,.155)
    for x,label in [(-9,'TICKETS'),(9,'ICEHOUSE')]:
        sign(k,p,label,x,-27.27,2.55,.103)
        for side in [-1,1]:
            k.garland(p,(x+side*1.56,-27.25,3.42),(x+side*3.75,-27.25,3.46),.32,.14)
    k.light('Clock lantern',(0,-26.19,5.9),88,(1,.71,.36),.5,6)
    p.finish()

    p=k.Part('33 | Ticket parlour')
    rug(p,-8.8,-31.5,3.5,3.8)
    furniture(p,'Ticket counter',(-10.15,-34.48,.57),(4.45,1.18,1.14),'Petrol')
    k.block(p,(-10.15,-34.48,1.18),(4.6,1.32,.12),'OakLight',bevel=.065)
    for i in range(5):
        xx=-11.91+i*.86;k.block(p,(xx,-33.85,.60),(.71,.07,.77),'Chestnut',bevel=.036)
        for j in range(2):k.block(p,(xx-.17+.34*j,-33.8,.62),(.029,.035,.59),'Bronze')
    for x in [-11.93,-11.55,-11.17]:
        k.block(p,(x,-34.33,1.26),(.31,.51,.035),'Ivory',.09)
        k.block(p,(x,-34.32,1.285),(.24,.035,.012),'Ruby',.09)
    # The open ink pad and perforated tickets make the little machine readable at arm's length.
    k.block(p,(-8.38,-34.31,1.286),(.38,.28,.075),'Brass',bevel=.025)
    k.block(p,(-8.38,-34.31,1.327),(.34,.24,.025),'Wine',bevel=.015)
    for i in range(3):
        x=-10.28+i*.18;y=-34.18-i*.07
        k.block(p,(x,y,1.273+i*.008),(.32,.17,.018),'Honey',-.2*i,.016)
        k.block(p,(x-.065,y,1.286+i*.008),(.07,.09,.009),'Ruby',-.2*i)
    for x in [-11.9,-10.46,-9.03]:
        k.block(p,(x,-35.22,2.05),(1.19,.16,1.57),'OakLight',bevel=.04)
        k.block(p,(x,-35.11,2.05),(1.03,.08,1.38),'Petrol')
        for j in range(5):
            k.block(p,(x-.13,-35.05,2.55-j*.24),(.48,.04,.044),'Ivory')
            k.block(p,(x+.32,-35.05,2.55-j*.24),(.13,.04,.044),'Brass')
    sign(k,p,'TICKETS',-10.45,-35.12,2.99,.097)
    for j in range(2):
        xx=-12.25;yy=-30.0-j*1.43
        furniture(p,'Waiting bench',(xx,yy,.33),(.80,1.32,.66),'Cranberry')
        k.block(p,(xx-.36,yy,.73),(.12,1.32,.69),'Walnut',bevel=.04)
    # The angled return of the glazed ticket booth separates the clerk's lane
    # from the public hall. The low window remains open at the working press.
    return_pts=[(-12.37,-33.77),(-10.81,-33.77),(-10.36,-34.06)]
    for aa,bb in zip(return_pts,return_pts[1:]):
        for z in [1.28,2.45]:k.beam(p,(*aa,z),(*bb,z),.046,'Bronze',8)
        k.beam(p,(*aa,1.28),(*aa,2.46),.048,'OakLight',7)
        for j in range(1,8):
            t=j/8;x=aa[0]+(bb[0]-aa[0])*t;y=aa[1]+(bb[1]-aa[1])*t
            k.beam(p,(x,y,1.3),(x,y,2.43),.014,'Bronze',5)
    queue=[(-10.90,-32.80),(-10.83,-31.82),(-10.18,-30.87),(-9.48,-30.51)]
    for x,y in queue:
        k.lathe(p,(x,y,.012),[(0,.18),(.075,.16),(.15,.059),(.88,.042),(.94,.075)],'Bronze',10)
        k.jewel(p,(x,y,1.01),.079,'Brass',n=8)
        k.solid('Queue post',(x,y,.47),(.18,.18,.94))
    for (x,y),(xx,yy) in zip(queue,queue[1:]):
        k.curve(p,[(x,y,.91),((x+xx)/2,(y+yy)/2,.76),(xx,yy,.91)],.035,'Wine',8)
        span=math.hypot(xx-x,yy-y)
        k.solid('Velvet queue rope',((x+xx)/2,(y+yy)/2,.80),(span,.08,.18),math.atan2(yy-y,xx-x))
    k.light('Ticket office pendant',(-10,-32.9,2.72),123,(1,.65,.34),.6,6)
    p.finish()
    press=k.Part('Winterglass ticket press')
    k.paint('Tripo painted press','ffffff',.22)
    import_feature(k.ROOT/'Tripo/Winterglass-Press.glb',press,'press')
    move(press,(-9.25,-34.30,1.25))

    p=k.Part('34 | Last train platform')
    # Raised exhibition railway runs clear of players along the front wall.
    furniture(p,'Model railway bed',(0,-28.72,.49),(8.45,1.70,.98),'Walnut')
    k.block(p,(0,-28.72,.99),(8.5,1.78,.12),'Fresh snow',bevel=.06)
    for j in range(36):k.block(p,(-4.05+j*.23,-28.75,1.065),(.11,.66,.07),'Chestnut')
    for y in [-28.97,-28.53]:k.block(p,(0,y,1.12),(8.28,.047,.07),'Iron')
    for x in [-3.75,3.75]:
        for y in [-29.27,-28.13]:k.block(p,(x,y,1.48),(.70,.22,.86),'TileB',bevel=.045)
        k.block(p,(x,-28.70,2.04),(.82,1.4,.26),'Fresh snow',bevel=.075)
    # A night-sky diorama backs the model railway, with mountains cut from enamelled sheet.
    for i in range(10):
        xx=-4.15+i*.92;zz=1.51+.62*abs(math.sin(i*1.26))
        verts=[(xx-.77,-27.66,1.03),(xx+.69,-27.66,1.03),(xx,-27.66,zz)]
        p.shape(verts,[(0,1,2),(2,1,0)],'Mountain')
        p.shape([(xx-.18,-27.68,zz-.18),(xx+.17,-27.68,zz-.18),(xx,-27.68,zz)],
                [(0,1,2),(2,1,0)],'Frost tips')
        k.star(p,(xx+.26,-27.68,2.04+.22*abs(math.cos(i*1.57))),.036+.016*(i%2),'Pearl',4)
    for i in range(9):
        x=-3.6+i*.88
        k.lathe(p,(x,-28.02,1.04),[(0,.23),(.51,.02)],'Blue spruce',7)
    # Bell and conductor's desk are south of the track with a distinct pull handle.
    furniture(p,'Dispatch pedestal',(3.45,-31.10,.49),(1.05,.86,.98),'Petrol')
    k.block(p,(3.45,-31.1,1.02),(1.18,.95,.13),'OakLight',bevel=.045)
    k.lathe(p,(3.45,-31.1,1.09),[(0,.22),(.07,.24),(.19,.21),(.28,.10)],'Brass',16)
    k.lathe(p,(3.45,-31.1,1.36),[(0,.04),(.13,.045),(.16,.09)],'Bronze')
    sign(k,p,'PLATFORM 03',0,-27.72,2.39,.115,front=-1)
    k.light('Platform apron',(0,-30.1,2.98),145,(1,.63,.28),.6,7.2)
    for x in [-3.3,3.3]:k.light('Station side '+str(x),(x,-32.7,2.86),59,(1,.67,.39),.45,4.8)
    p.finish()
    train=k.Part('Winterglass locomotive');k.paint('Tripo painted locomotive','ffffff',.19)
    import_feature(k.ROOT/'Tripo/Winterglass-Locomotive.glb',train,'locomotive')
    k.prototype(train)
    k.instances.append((train.name,train.name,(-2.85,-28.75,1.16),math.pi))

    p=k.Part('35 | Moonlight icehouse')
    from midwinter_rooms import ice_gallery
    ice_gallery(k,p)
    # Distinct hexagonal crystal clusters surround a working optical bench.
    for x,y in [(12.10,-34.62),(6.12,-34.64),(12.23,-28.50),(6.05,-28.39)]:
        for j in range(7):
            a=j*2.40;r=.15+.15*(j%3);h=rng.uniform(.48,1.95)
            base=(x+r*math.cos(a),y+r*math.sin(a),.02)
            tip=(base[0]+.28*math.cos(a),base[1]+.22*math.sin(a),h)
            k.beam(p,base,tip,.12+j%3*.044,['Ice blue','Frost tips','Aurora'][j%3],5,.09)
            k.beam(p,tip,(tip[0]+.06*math.cos(a),tip[1]+.04*math.sin(a),tip[2]+.26),.09,'Frost star',5,.008)
        k.solid('Crystal bed',(x,y,.46),(.98,.87,.92))
    mirrors=[(8,-32.8),(8,-29.5),(11,-29.5)]
    start=(5.46,-32.8);end=(11,-34.08)
    for i,(x,y) in enumerate([start]+mirrors+[end]):
        k.lathe(p,(x,y,0),[(0,.44),(.08,.48),(.19,.38),(.73,.21),(.86,.28),(.95,.32)],'Petrol',8)
        k.lathe(p,(x,y,.84),[(0,.31),(.07,.34)],'Brass',12)
        k.solid('Optical plinth',(x,y,.51),(.62,.62,1.02))
        if i in [0,4]:
            k.jewel(p,(x,y,1.23),.23,'Pearl' if i==0 else 'Honey',(1,1,1.28),8)
            continue
        m=k.Part('Prism mirror '+str(i))
        k.block(m,(0,0,.02),(.78,.12,.49),'Brass',bevel=.045)
        k.block(m,(0,0,.022),(.68,.14,.39),'Ice blue',bevel=.038)
        for xx in [-.34,.34]:k.jewel(m,(xx,0,.06),.077,'Bronze')
        move(m,(x,y,1.23))
    for i,(x,y) in enumerate([start]+mirrors):
        ray=k.Part('Moonbeam '+str(i));k.beam(ray,(0,0,0),(1,0,0),.023,'Frost star',7)
        move(ray,(x,y,1.23))
    for x,y in mirrors:k.light('Ice well '+str((x,y)),(x,y,2.7),33,(.42,.70,1),.30,3.65)
    k.light('Glacial vault',(10.1,-32.1,3.12),60,(.39,.65,1),.7,6)
    p.finish()

    screen=k.Part('Lost luggage screen')
    k.block(screen,(0,0,1.38),(2.74,.34,2.76),'Petrol',bevel=.04)
    for tier in range(3):
        for j in range(3):
            x=(j-1)*.86;z=.46+tier*.86
            k.block(screen,(x,.24,z),(.78,.32,.57),['Chestnut','Wine','Emerald'][(j+tier)%3],bevel=.07)
            for dx in [-.23,.23]:k.block(screen,(x+dx,.25,z),(.045,.35,.59),'Bronze')
            k.curve(screen,[(x-.12,.37,z+.30),(x-.12,.37,z+.38),(x+.12,.37,z+.38),(x+.12,.37,z+.30)],.018,'Brass')
    move(screen,(0,-35.49,0))
    p=k.Part('36 | Snowglobe keeper room')
    rug(p,0,-38.7,5.24,4.25)
    k.garland(p,(-3.71,-41.27,3.22),(3.71,-41.27,3.22),.46,.15)
    for i in range(34):
        k.star(p,(rng.uniform(-3.75,3.75),-41.28,rng.uniform(.94,3.28)),rng.uniform(.034,.093),'Frost star',5)
    # A tiny hand-built copy of the cabaret, where the lamplighter waited for the train.
    k.lathe(p,(0,-38.99,0),[(0,.95),(.17,1.02),(.27,.79),(.92,.67),(1.07,1.03),(1.19,1.09)],'Walnut',16)
    k.solid('Snowglobe pedestal',(0,-38.99,.64),(1.76,1.76,1.28))
    for z in [.19,1.12]:k.lathe(p,(0,-38.99,z),[(0,1.025),(.035,1.032)],'Brass',24)
    # A bell jar with a seated rim; narrow glass reflections outline it against the dark walls.
    globe_profile=[(0,1.025),(.17,1.047),(.53,1.008),(.84,.847),(1.09,.596),(1.24,.29),(1.29,.08)]
    k.lathe(p,(0,-38.99,1.19),globe_profile,'WindowGlass',32)
    for a in [-.55,2.53]:
        arc=[(r*math.cos(a),-38.99+r*math.sin(a),1.19+z) for z,r in globe_profile[1:-1]]
        k.curve(p,arc,.011,'Frost tips',5)
    k.lathe(p,(0,-38.99,2.47),[(0,.132),(.055,.10),(.13,.04)],'Brass',12)
    k.lathe(p,(0,-38.99,1.185),[(0,1.056),(.044,1.048)],'Bronze',32)
    k.beam(p,(0,-38.05,.61),(0,-37.82,.61),.053,'Brass',8)
    for xx in [-.105,.105]:
        arc=[(xx+.11*math.cos(j*math.pi/6),-37.81,.61+.074*math.sin(j*math.pi/6)) for j in range(13)]
        k.curve(p,arc,.027,'Brass',6)
    village=k.Part('Keepsake village')
    k.lathe(village,(0,0,0),[(0,.94),(.065,.96),(.13,.89)],'Fresh snow',28)
    for x,y,w,d,h,mat in [(-.21,.12,.58,.36,.34,'Petrol'),(.34,.14,.28,.25,.22,'Ruby'),(.04,-.35,.35,.22,.18,'Walnut')]:
        k.block(village,(x,y,.13+h/2),(w,d,h),mat)
        for side in [-1,1]:
            corners=[(x-w*.57,y+side*d*.58,h+.14),(x+w*.57,y+side*d*.58,h+.14),(x+w*.57,y,h+.30),(x-w*.57,y,h+.30)]
            k.layers(village,[corners,[(a,b,c+.035) for a,b,c in corners]],'Fresh snow')
        for j in [-1,1]:k.block(village,(x+j*w*.26,y-d*.51,.13+h*.55),(.055,.013,.083),'Lit pane')
    for i in range(8):
        a=i*.76;x=.71*math.cos(a);y=.69*math.sin(a)
        k.lathe(village,(x,y,.08),[(0,.12),(.20,.045),(.27,.069),(.43,.006)],'Blue spruce',7)
    for x in [-.12,.12]:
        k.jewel(village,(x,.43,.25),.05,'Star',(1,1,1.50),6)
        k.beam(village,(x,.43,.14),(x,.43,.23),.017,'Brass',5)
    move(village,(0,-38.99,1.20))
    k.light('Keepsake glow',(0,-38.2,2.80),101,(1,.67,.37),.44,5)
    k.light('Keeper blue',(-2.77,-40.42,2.73),52,(.34,.56,1),.5,4.42)
    p.finish()
    return dict(railStations=[[-9.25,1.45,-33.75]]+[[x,1.2,y] for x,y in mirrors]+[[3.45,1.18,-31.1],[0,1.43,-38.99]])
