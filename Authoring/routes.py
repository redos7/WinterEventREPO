"""Winterglass maintenance routes. All positions are in the station's map frame."""
from math import pi, tau, cos, sin, dist, ceil
from places import Place, Shape, Frame, add, sub, mul, norm, cross, draw_parts
from owlpost import lantern, light, turned, oval, blend, letter, DARK, WOOD, PINE, GOLD, SNOW, LIT, RED, INK, PAPER
from passage import STAIRS, HALF

STONE, COPPER, BRICK = 'Tunnel slate', 'Warm copper', 'Stove brick'
FLOOR = -3.65
UP = (0, 1, 0)


class WorldFrame(Frame):
    def p(self, v):
        return list(v)


def route(key, title):
    p = Place(key, title, (0, 0), 0)
    p.F = WorldFrame((0, 0), 0)
    p.lamps, p.faces = [], []
    p.route = dict(lamps=p.lamps)
    return p


def block(p, name, m, pos, dims):
    p.shape.box(m, p.F, pos, dims)
    p.solid(name, pos, dims)


def slab(p, a, b, width, depth):
    """Continuous tread and closed sides on both physics engines."""
    side = mul(norm(cross(sub(b,a), UP)), width/2)
    v = [sub(a,side),add(a,side),add(b,side),sub(b,side)]
    v += [sub(o,(0,depth,0)) for o in v]
    for i,j,k,l in [(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)]:
        p.faces.extend([(v[i],v[j],v[k]),(v[i],v[k],v[l])])


def service_stair(p, entrance, direction):
    x,z = entrance
    dx,dz = direction
    s,f = p.shape,p.F
    def at(d, h=0, side=0):
        return (x+d*dx-side*dz, -.31+(FLOOR+.31)*min(1,d/8.4)+h, z+d*dz+side*dx)
    def size(length, h, width):
        return (length,h,width) if dx else (width,h,length)
    slab(p, at(0), at(8.4), HALF*2, .22)
    for i in range(24):
        d = .175+.35*i
        s.box(WOOD if i%3 else DARK,f,at(d,-.08),size(.351,.19,2.16))
        s.box(GOLD if i%4==0 else 'OakLight',f,at(d+.146,.014),size(.047,.02,2.12))
    # A low snow-covered wedge over each stairway. Past the lip, leave a full
    # standing height even beneath the bottom face of the original snowfield.
    for k in (-1,1):
        t = 1.19*k
        for a,b in ((0,6.9),(6.9,8.4)):
            slab(p, at(a,2.45,t), at(b,2.45,t), .23, 2.7)
            s.plank(STONE,f,at(a,1.13,t),at(b,1.13,t),.22,2.42)
        for i in range(18):
            d=.185+i*.37
            h=2.35-d*.39762
            if h>0:
                s.box(WOOD if i%3 else DARK,f,at(d,2.35-h/2,k*1.317),size(.36,h,.065))
        s.log(COPPER,f,at(.15,.86,k*.923),at(8.38,.86,k*.923),.043,8,GOLD)
        for d in (.16,2.18,4.22,6.26,8.32):
            s.box(DARK,f,at(d,1.16,k*1.031),size(.164,2.46,.144))
            s.plank(WOOD,f,at(d,1.73,k),at(d,2.31,k*.47),.144,.14)
            s.box(GOLD,f,at(d,.86,k*.96),size(.08,.11,.156))
        s.box(DARK,f,at(.02,1.17,k*1.17),size(.32,2.6,.31))
        for h in (.19,.51,1.94,2.24):
            s.box(INK,f,at(.02,h,k*1.17),size(.36,.102,.34))
        lantern(p,at(-.315,1.61,k*1.17))
        for i in range(5):
            oval(s,f,'Ice blue',at(.14+i*.756,-.02+i*.287,k*1.586),(.493,.277,.36),sides=7)
    slab(p, at(0,2.68),at(6.9,2.68),2.76,.32)
    s.plank(PINE,f,at(-.32,2.47),at(7.12,2.47),2.83,.21)
    s.plank(SNOW,f,at(-.33,2.621),at(7.12,2.621),2.98,.104)
    s.box(WOOD,f,at(-.09,2.425),size(.35,.32,2.86))
    s.box(SNOW,f,at(-.14,2.67),size(.47,.17,3.01))
    for i in range(13):
        h=.118+.19*(.5+.5*cos(i*2.43))
        turned(s,f,at(-.35,2.639,(i-6)*.228),[(-h,0,0,0,0),(0,.05,.05,0,0)],5,'Icicle')
    for d in (.16,2.18,4.22,6.26,8.32):
        s.box(DARK,f,at(d,2.32),size(.18,.17,2.1))
    # Deep end under the plain, with an opaque ceiling closing the wedge.
    s.plank(STONE,f,at(6.81,2.49),at(8.55,2.49),2.6,.24)
    # Brass step lights are still visible at grazing angles down the tunnel.
    for i in range(6):
        for k in (-1,1):
            s.box(LIT,f,at(i*1.4+.52,.028,.805*k),size(.075,.022,.13))
    for d in (3.24,7.25):
        lantern(p,at(d,1.68,.871))
        light(p,at(d,1.59,.55),1.19,3.7)
    light(p,at(-.5,1.61),1.6,4.1)
    # Pressure wheel on the lintel, repeated on the boiler.
    # Inlaid arrows on each side of the pressure wheel point below the snow.
    for k in (-1,1):
        for h in (2.249,2.507):
            s.box(GOLD,f,at(-.346,h,k*.866),size(.041,.024,1.146))
        for j in range(3):
            for side in (-1,1):
                u=k*(.491+j*.324)
                s.log(LIT,f,at(-.369,2.432,u+.088*side),at(-.369,2.345,u),.016,5,LIT)
        for d in (.175,2.195,4.235,6.273):
            s.box(GOLD,f,at(d,1.39,k*.958),size(.127,.224,.054))
            s.box(LIT,f,at(d,1.39,k*.92),size(.069,.149,.029))
    from winter_details import egg,swag
    swag(s,f,at(-.44,2.507,-1.41),at(-.44,2.507,-.277),.137,.66,10)
    swag(s,f,at(-.44,2.507,.277),at(-.44,2.507,1.41),.137,.66,10)
    for k in (-1,1):
        for j in range(6):
            u=(j+.5)*1.46/6*k
            egg(s,f,SNOW,at(-.432,2.645,u),size(.129,.075+.036*sin(1.77*j),.189),n=8,h=4)
    wheel(s,f,at(-.465,2.366),.218,(-dx,0,-dz),RED)


def wheel(s, f, pos, r, normal, rim):
    from winter_details import valve
    valve(s,f,pos,r,normal,rim)


def corridor(p, mouth, direction):
    s,f = p.shape,p.F
    dx,dz = direction
    x,z = mouth
    length = 6.5 if dx else 6.9
    def at(d,h,side=0):
        return (x+d*dx-side*dz,FLOOR+h,z+d*dz+side*dx)
    def size(l,h,w):
        return (l,h,w) if dx else (w,h,l)
    block(p,'passage',STONE,at(length/2,-.115),size(length,.23,2.62))
    block(p,'vault',STONE,at(length/2,2.65),size(length,.26,2.62))
    for k in (-1,1):
        # The middle panel on the inward side opens into the crossing.
        # End the pipes at the jambs as well as cutting the collision wall.
        portal = k == (1 if dz else -1)
        spans = [(0,2*length/5),(3*length/5,length)] if portal else [(0,length)]
        for a,b in spans:
            block(p,'wall',STONE,at((a+b)/2,1.25,k*1.19),size(b-a,2.6,.22))
            for h,r in ((.32,.091),(.61,.052)):
                s.log(COPPER,f,at(a if a else -.15,h,.894*k),at(b if b<length else b+.18,h,.894*k),r,9,GOLD)
        if portal:
            from undertide import doorway
            doorway(p,at(length/2,1.26,k*1.19),length/5,90 if dz else 0)
        for i in range(6):
            d=length*i/5
            s.box(INK,f,at(d,1.24,1.012*k),size(.119,2.51,.136))
            s.plank(INK,f,at(d,1.68,k),at(d,2.46,k*.456),.12,.14)
            for h in (.32,.61):
                s.log(GOLD,f,at(d-.043,h,.894*k),at(d+.043,h,.894*k),.123 if h<.4 else .084,10,INK)
    for i in range(6):
        s.box(INK,f,at(i*length/5,2.42),size(.124,.164,1.08))
    for k in (-1,1):
        for i in range(5):
            if i==2 and k==(1 if dz else -1): continue
            d=length*(i+.5)/5
            s.box('Slate tile',f,at(d,1.34,1.066*k),size(length/5-.15,1.071,.053))
            s.box(PINE,f,at(d,1.33,1.03*k),size(length/5-.23,.922,.045))
            s.box(GOLD,f,at(d,.824,1.018*k),size(length/5-.13,.044,.073))
        for i in range(6):
            d=length*i/5
            s.box(GOLD,f,at(d,1.382,.937*k),size(.145,.122,.075))
            s.box(LIT if (i+k)%2 else 'Icicle',f,at(d,1.382,.896*k),size(.098,.067,.01))
    for i in range(19):
        s.box('Post green' if i%5==0 else DARK,f,at((i+.5)*length/19,.002),size(length/19-.016,.038,1.54))
    for i in range(3):
        d=(i+.5)*length/3
        s.box(INK,f,at(d,2.383),size(.339,.137,.511))
        s.box(LIT,f,at(d,2.306),size(.273,.072,.442))
        for u in (-.115,0,.115):
            s.box(GOLD,f,at(d,2.26,u),size(.331,.045,.031))
    from winter_details import cylinder,bead
    for k in (-1,1):
        for i in range(5):
            if i==2 and k==(1 if dz else -1): continue
            d=length*(i+.5)/5
            # Brass rails and a repeated pressure seal on the pump gallery panels.
            for h in (.92,1.741):
                s.box(GOLD,f,at(d,h,k*.992),size(length/5-.192,.019,.028))
            axis=(dz*k,0,-dx*k)
            for v,r,m in [(.989,.213,INK),(.972,.197,GOLD),(.954,.167,'Night pine')]:
                cylinder(s,f,at(d,1.34,k*v),axis,r,.021,m,n=18)
            for j in range(6):
                t=tau*j/6
                s.log('Gilt' if j%2 else GOLD,f,at(d,1.34,.933*k),
                      at(d+.137*cos(t),1.34+.137*sin(t),.933*k),.008,5,GOLD)
            bead(s,f,LIT,at(d,1.34,k*.925),.041,7)
    for d,k in [(1.96,1),(length-.67,-1)]:
        lantern(p,at(d,1.68,k*.869))
        light(p,at(d,1.65,k*.54),1.34,3.88)


def boiler():
    p=route('boiler','Старая котельная')
    for (x,z),(dx,dz) in STAIRS:
        service_stair(p,(x,z),(dx,dz))
        corridor(p,(x+dx*8.4,z+dz*8.4),(dx,dz))
    block(p,'tiles',STONE,(-5.8,FLOOR-.12,-24.4),(6.4,.24,6))
    block(p,'vault',STONE,(-5.8,-.98,-24.4),(6.6,.24,6.2))
    for x,z,w,d in [(-9.1,-26.39,.2,2.02),(-9.1,-22.31,.2,1.82),(-2.5,-26.01,.2,3.18),
                    (-2.5,-21.87,.2,1.34),
                    (-5.8,-21.3,6.4,.2),(-7.92,-27.5,2.16,.2),(-3.64,-27.5,2.08,.2)]:
        block(p,'brickwork',BRICK,(x,-2.35,z),(w,2.7,d))
    from moon_vault import mechanism, vault
    engine_room(p)
    mechanism(p, wheel, BRICK, STONE)
    vault(p,block,STONE,COPPER)
    from undertide import crossing
    crossing(p,block,slab)
    p.mesh('stairs',p.faces)
    return p


def boardwalk(p,a,b,width,rails=False,steps=False):
    s,f=p.shape,p.F
    slab(p,a,b,width,.162)
    side=norm(cross(sub(b,a),UP))
    def at(t,h=0,u=0):
        return add(add(blend(a,b,t),mul(side,u)),(0,h,0))
    n=ceil(dist(a,b)/.328)
    for i in range(n):
        m=WOOD if i%4 else 'Chestnut'
        if steps:
            s.box(m,f,at((i+.5)/n,-.064),(width,.146,(b[2]-a[2])/n))
            s.box(GOLD,f,at((i+.12)/n,.012),(width,.021,.042))
        else:
            s.plank(m,f,at((i+.018)/n,-.047),at((i+.982)/n,-.047),width,.112)
    for k in (-1,1):
        u=k*(width/2-.046)
        s.plank(INK,f,at(0,-.137,u),at(1,-.137,u),.115,.2)
        if not steps:
            s.plank(DARK,f,at(0,.003,u),at(1,.003,u),.094,.032)
            s.plank(GOLD,f,at(0,.021,u),at(1,.021,u),.019,.009)
        if not rails: continue
        slab(p,at(0,.94,u),at(1,.94,u),.085,1.01)
        for h in (.48,.92):
            s.log(GOLD if h<.6 else RED,f,at(0,h,u),at(1,h,u),.034 if h<.6 else .052,8,INK)
        count=ceil(dist(a,b)/1.66)
        from winter_details import rooftop_trim
        rooftop_trim(s,f,at,u,count)
        for i in range(count+1):
            t=i/count
            s.box(INK,f,at(t,.395,u),(.102,1.19,.102))
            for y in (.163,.32): s.box(PAPER,f,at(t,y,u),(.112,.081,.112))
            if i<count:
                top=at((i+.5)/count,.945,u)
                s.plank('Down',f,at(t+.021/count,.961,u),at((i+.979)/count,.961,u),.093,.034)
                for j in (-1,1):
                    s.log(GOLD,f,at((i+.5)/count,.492,u),at((i+.5+.266*j)/count,.913,u),.014,5,GOLD)
                s.log(GOLD,f,top,add(top,(0,-.112,0)),.012,5,GOLD)
                oval(s,f,LIT,add(top,(0,-.171,0)),(.041,.078,.041),sides=6)
            if i in (0,count):lantern(p,at(t,1.159,u))
            else: s.box(SNOW,f,at(t,1,u),(.128,.059,.127))
            if steps and i>0:
                x,y,z=at(t,-.14,u)
                block(p,'stair pier',PINE,(x,(y-.31)/2,z),(.148,y+.31,.148))
                s.plank(INK,f,at((i-1)/count,-.22,u),(x,-.21,z),.092,.088)


def rooftops():
    p=route('rooftops','Крыши Винтергласса')
    snow=[]
    # As in winterglass.py. Close the gables and the underside too. A box at
    # ridge height used to leave players suspended a metre above the eaves.
    for x,w,z,d,h in [(-9,8,-31.5,4.12,4.54),(9,8,-31.5,4.12,4.54),
                      (0,10,-31.5,4.12,5.49),(0,8,-38.5,3.04,4.29)]:
        for k in (-1,1):
            a,b=(x-w/2,h,z),(x+w/2,h,z)
            c,e=(x+w/2,3.61,z+k*d),(x-w/2,3.61,z+k*d)
            if k>0:a,b,c,e=b,a,e,c
            snow.extend([(a,b,c),(a,c,e)])
            u=x+k*w/2
            v=[(u,3.47,z-k*d),(u,h,z),(u,3.47,z+k*d)]
            p.faces.append(v)
        q=[(x-w/2,3.47,z-d),(x+w/2,3.47,z-d),(x+w/2,3.47,z+d),(x-w/2,3.47,z+d)]
        p.faces.extend([(q[0],q[1],q[2]),(q[0],q[2],q[3])])
    # A single clock block at the height of the rear escapement. The underside
    # stays clear of the platform, and the top meets the cornice at 7.365 m.
    p.solid('clock',(0,5.7725,-28.4),(3.0,3.185,2.1))
    boardwalk(p,(9.6,-.31,-44.99),(9.6,3.625,-35.62),1.74,True,True)
    for k in (-1,1):
        boardwalk(p,(k*7.6,4.55,-31.5),(k*4.96,5.52,-31.5),1.72,True)
    boardwalk(p,(-4.96,5.52,-31.5),(4.96,5.52,-31.5),1.72)
    boardwalk(p,(1.83,5.52,-32.36),(1.83,4.36,-38.5),1.56,True)
    boardwalk(p,(-3.23,4.38,-39.01),(2.94,4.38,-39.01),2.4)
    boardwalk(p,(-12.67,4.595,-31.5),(-7.6,4.595,-31.5),3.13)
    # Trestles meet the actual pitch of the roof at both ends of each beam.
    for k in (-1,1):
        for i in range(3):
            x=k*(5.19+i*.977)
            y=5.52-(abs(x)-4.96)*.97/2.64
            for side in (-1,1):
                bottom=4.34
                p.shape.box(PINE,p.F,(x,(bottom+y-.136)*.5,-31.5+side*.746),(.143,y-.136-bottom,.164))
    for i in range(5):
        z=-33.21-i*1.116
        y=5.52+(z+32.36)*1.16/6.14
        base=max(5.49-abs(z+31.5)*1.88/4.12,4.29-abs(z+38.5)*.68/3.04)
        for side in (-1,1):
            x=1.83+.649*side
            p.shape.box(PINE,p.F,(x,(base+y-.145)*.5,z),(.131,y-.096-base,.14))
            if i in (1,2):
                p.shape.plank(INK,p.F,(x,base,z),(x,y-.155,z-.591),.095,.089)
    for x,z,w in [(-10.15,-31.5,5.04),(-.16,-39.01,6.11)]:
        for k in (-1,1):
            zs=z+k*(1.455 if x<-5 else 1.12)
            deck=4.59 if x<-5 else 4.36
            bottom=(4.54-abs(zs+31.5)*.93/4.12) if x<-5 else (4.29-abs(zs+38.5)*.68/3.04)
            if deck-bottom>.18:
                p.shape.box(DARK,p.F,(x,(bottom+deck-.113)/2,zs),(w,deck-bottom-.081,.138))
    # Only the upper slopes wear the station's snow. The boardwalk and the
    # stairs cross right over the ridge and must still support wooden footsteps.
    p.mesh('roof',p.faces)
    p.mesh('snow',snow,snow=True)
    sky_watch(p)
    from winter_details import rooftop_fittings
    rooftop_fittings(p.shape,p.F)
    return p


SHIFT = ('Варя,\n\nВ полночь из трубы снова послышались три удара. Я поднялся по красным перилам за ледником. '
         'За часами никого. А на крыше у трубы стоят две кружки.\n\nКузьма')
REPLY = ('Кузьма,\n\nПо звуку ты почти угадал. Попробуй постучать по этой трубе. Внизу слышно даже ложечку! '
         'Я у подзорной трубы над катком. Чай ещё горячий.\n\nВаря')


def engine_room(p):
    s,f=p.shape,p.F
    # Cross vault, keystones, and a checkerboard floor worn away around the seams.
    for i in range(10):
        for j in range(10):
            s.box(STONE if (i+j)%2 else 'Slate tile',f,(-8.68+i*.64,-3.65,-27.1+j*.6),(.63,.018,.59))
    for x in (-8.74,-6.77,-4.81,-2.87):
        s.box(INK,f,(x,-1.178,-24.4),(.157,.18,6))
        for k in (-1,1):
            s.plank(INK,f,(x,-1.19,-24.4+k*2.22),(x,-1.98,-24.4+k*2.94),.136,.14)
    for i in range(9):
        y=-3.512+i*.271
        s.box(STONE,f,(-5.8,y,-21.404),(6.4,.022,.018))
        for center,width in [(-25.91,2.98),(-21.97,1.14)]:
            s.box(STONE,f,(-2.604,y,center),(.018,.022,width))
        for j in range(8):
            offset=j*.76+i%2*.38
            s.box(STONE,f,(-8.8+offset,y+.13,-21.404),(.016,.27,.016))
            if abs(-27.23+offset+23.48)>.95:s.box(STONE,f,(-2.604,y+.13,-27.23+offset),(.016,.27,.016))
    x,z=-4.58,-22.68
    def a(h,dx=0,dz=0):return (x+dx,FLOOR+h,z+dz)
    def pipe(points,r=.095):
        for start,end in zip(points,points[1:]):s.log(COPPER,f,start,end,r,10,COPPER)
        for point in points[1:-1]:oval(s,f,GOLD,point,(r*1.22,)*3,sides=8)
    p.solid('furnace',a(1.13,0,-.06),(1.63,2.29,1.77))
    turned(s,f,a(0),[(h,r,r,0,0) for h,r in [(0,.88),(.21,.88),(.27,.79),(1.86,.79),
           (1.94,.77),(2.06,.61),(2.11,.31),(2.11,0)]],20,lambda i,j: INK if j<2 else PINE)
    for h in (.21,.92,1.88):
        s.log(COPPER,f,a(h-.055),a(h+.055),.827,20,GOLD)
        for i in range(14):
            t=tau*i/14
            oval(s,f,GOLD,a(h,.828*cos(t),.828*sin(t)),(.031,)*3,sides=5)
    # Riveted seams and two inset water glasses with graduated brass scales.
    for k in (-1,1):
        for j in range(3):
            u=k*(.647+.055*j)
            d=-(.8**2-u*u)**.5
            s.log(COPPER,f,a(.267,u,d),a(1.829,u,d),.017,6,COPPER)
        u=k*.51
        s.log(INK,f,a(1.072,u,-.622),a(1.741,u,-.622),.076,10,GOLD)
        s.log('Polar blue',f,a(1.099,u,-.699),a(1.515,u,-.699),.029,8,'Icicle')
        for h in (1.082,1.731):
            s.log(GOLD,f,a(h-.041,u,-.629),a(h+.041,u,-.629),.105,10,GOLD)
        for j in range(7):
            s.box(PAPER,f,a(1.18+j*.074,u+k*.059,-.702),(.051 if j%3==0 else .023,.012,.014))
    pipe([a(2),a(2.26),a(2.26,0,1.33)],.202)
    for k in (-1,1):
        pipe([a(1.5,.63*k),a(1.5,1.094*k),a(.35,1.094*k),a(.35,1.094*k,1.33)])
        pipe([a(1.23,1.094*k),a(1.23,1.094*k,-.4)],.065)
    # Cast iron fire door and the gauge. The needle's local origin is its spindle.
    for m,d,r in [(INK,-.807,.392),(GOLD,-.86,.355),('Coals',-.883,.3)]:
        s.log(m,f,a(.536,0,-.63),a(.536,0,d),r,32,m)
    for i in range(-2,3):
        s.box(INK,f,a(.54,i*.1,-.9),(.039,.606-.06*abs(i),.05))
    for m,d,r in [(INK,-.83,.367),(GOLD,-.87,.326),(PAPER,-.884,.28)]:
        s.log(m,f,a(1.43,0,-.63),a(1.43,0,d),r,24,m)
    for i in range(-6,7):
        t=i*pi/8
        s.plank(RED if i<-3 else INK,f,a(1.43+.21*cos(t),.21*sin(t),-.894),
                a(1.43+.264*cos(t),.264*sin(t),-.894),.013,.026,up=(0,0,1))
    needle=Shape()
    needle.box(RED,f,(0,.101,0),(.026,.261,.021))
    needle.log(INK,f,(0,0,.015),(0,0,-.026),.044,10,INK)
    p.route.update(pivot=a(1.43,0,-.916),moving=draw_parts(needle),cue='places-valve')
    p.smoke.append(dict(at=a(1.56,-1.094,-.05),rate=2.1,height=.81))
    light(p,a(.56,0,-1.21),2,3.2)
    p.lamps[-1]['colour']=[1,.309,.072]
    light(p,a(1.88,0,-1.92),1.24,4.1)
    p.sounds.append(dict(at=a(.51,0,-.66),clip='fire',near=1.3,far=8,level=.29))
    from winter_details import furnace
    furnace(s,f,a)
    # Work bench, a stack of birch, enamel toolbox and the shift log.
    block(p,'workbench',DARK,(-7.44,-2.82,-21.92),(2.51,.14,.907))
    for x1 in (-8.44,-6.44):
        for z1 in (-21.66,-22.22):
            block(p,'leg',WOOD,(x1,-3.25,z1),(.129,.8,.129))
    for i in range(4):
        for j in range(3):
            x1=-8.3+.197*i+.042*(j%2)
            s.log('Bark',f,(x1,-3.53+.179*j,-21.59),(x1,-3.53+.179*j,-22.37+.038*sin(i+j)),.104,7)
    s.box(RED,f,(-7.9,-2.6,-21.94),(.59,.3,.32))
    s.box(INK,f,(-7.9,-2.51,-21.94),(.61,.042,.34))
    s.box(GOLD,f,(-7.9,-2.546,-22.11),(.079,.098,.037))
    letter(p,(-7.17,-2.747,-22.11),SHIFT)
    lantern(p,(-6.51,-2.573,-22.03))
    light(p,(-6.64,-2.21,-22.51),1.63,3.7)
    # A burst water line froze into a pocket of blue ice opposite the furnace.
    pipe([(-2.6,-1.69,-25.77),(-3.32,-1.69,-25.77),(-3.32,-1.92,-25.77)],.125)
    for i in range(9):
        size=.147+.112*(1+cos(i*2.24))
        height=.31+.6*(1+sin(i*2.61))
        turned(s,f,(-3.09-.31*cos(i),-3.66,-26.84+.26*i),
               [(0,size,size,0,0),(height*.78,.66*size,.62*size,-.143,0),(height,0,0,-.2,.037)],6,
               lambda l,j:'Icicle' if j else ('Grotto ice' if l%2 else 'Grotto ice deep'))
    for i in range(5):
        turned(s,f,(-3.36+.08*cos(i),-1.876,-25.85+i*.042),
               [(-.59-.24*cos(i*1.73),0,0,0,0),(0,.044,.044,0,0)],5,'Icicle')
    p.solid('ice',(-3.19,-3.06,-25.84),(1.016,1.18,2.35))
    light(p,(-3.95,-2.33,-25.8),1.76,4.12)
    p.lamps[-1]['colour']=[.14,.59,1]


def sky_watch(p):
    # The clock's inspection hatch opens on the back face of the tower.
    s,f=p.shape,p.F
    block(p,'clock case',DARK,(0,5.8,-29.59),(2.37,2.18,.26))
    s.box(PINE,f,(0,5.8,-29.758),(2.15,1.95,.105))
    for y in (4.8,6.83):
        s.box(GOLD,f,(0,y,-29.8),(2.41,.063,.092))
    for k in (-1,1):
        s.box(GOLD,f,(k*1.045,5.81,-29.8),(.072,2.11,.11))
        lantern(p,(k*1.053,6.46,-29.973))
    s.box(SNOW,f,(0,6.922,-29.72),(2.51,.13,.584))
    s.log(INK,f,(0,6.085,-29.78),(0,6.085,-29.844),.692,28,INK)
    for i in range(12):
        t=tau*i/12
        s.box(LIT,f,(.618*cos(t),6.085+.618*sin(t),-29.853),(.056,.056,.038))
    # Brass minute scale on a blue enamel bezel around the moving escapement.
    for i in range(60):
        def mark(r,n=i):return (r*cos(n*tau/60),6.085+r*sin(n*tau/60),-29.859)
        s.log(GOLD,f,mark(.699),mark(.699,i+1),.019,5,GOLD)
        if i%5:s.log(GOLD,f,mark(.647),mark(.677),.009,4,GOLD)
    gear=Shape()
    for i in range(24):
        def point(j,r):return (r*cos(j*tau/24),r*sin(j*tau/24),0)
        gear.plank(GOLD,f,point(i,.423),point(i+1,.423),.082,.083,(0,0,1))
        gear.plank(COPPER,f,point(i,.44),point(i,.509),.054,.084,(0,0,1))
        if i%4==0:gear.plank(GOLD,f,point(i,.045),point(i,.41),.051,.06,(0,0,1))
    gear.log(COPPER,f,(0,0,-.069),(0,0,.041),.136,12,LIT)
    from winter_details import clock_case
    clock_case(s,f,gear)
    p.route.update(pivot=(0,6.085,-29.932),moving=draw_parts(gear),cue='places-midnight')
    for k in (-1,1):
        wheel(s,f,(k*.709,5.679,-29.915),.259,(0,0,-1),GOLD)
    light(p,(0,6.34,-30.566),1.3,3.66)
    light(p,(9.6,1.19,-44.61),1.67,4.33)
    light(p,(9.6,4.48,-35.8),1.36,4)
    chimney(p)
    telescope(p)


def chimney(p):
    s,f=p.shape,p.F
    block(p,'chimney',BRICK,(-11.97,5.418,-30.89),(1.05,2.81,1.05))
    for j in range(9):
        s.box(STONE,f,(-11.97,4.779+j*.238,-30.89),(1.065,.021,1.065))
        for i in range(2):
            d=(i-.73+.5*(j%2))*.516
            s.box(STONE,f,(-11.44,4.892+j*.238,-30.89+d),(.012,.232,.024))
            s.box(STONE,f,(-11.97+d,4.892+j*.238,-31.421),(.024,.232,.012))
    for h,m in [(6.73,STONE),(6.88,SNOW)]:s.box(m,f,(-11.97,h,-30.89),(1.339,.146,1.339))
    for x in (-12.226,-11.71):
        turned(s,f,(x,6.92,-30.89),[(0,.206,.206,0,0),(.47,.155,.155,0,0),(.5,.198,.198,0,0),
               (.61,.199,.199,0,0),(.61,.104,.104,0,0),(.54,0,0,0,0)],10,lambda i,j:INK if j==4 else COPPER)
    p.smoke.append(dict(at=[-12.23,7.52,-30.89],rate=2.53,height=3.14))
    # Repairman's stove pipe. The knock comes up here from below.
    s.log(COPPER,f,(-11.376,4.564,-31.3),(-11.376,6.11,-31.3),.118,10,GOLD)
    wheel(s,f,(-11.19,5.65,-31.3),.195,(1,0,0),RED)
    block(p,'tea chest',WOOD,(-10.43,4.926,-30.45),(1.55,.652,.766))
    for y in (4.68,5.22):
        s.box('OakLight',f,(-10.43,y,-30.45),(1.618,.078,.81))
    for x in (-11.074,-9.786):
        s.box(GOLD,f,(x,4.93,-30.45),(.074,.668,.799))
    for x,m in [(-10.91,RED),(-10.655,'Post blue')]:
        turned(s,f,(x,5.266,-30.527),[(0,.063,.063,0,0),(.137,.076,.076,0,0),(.148,.079,.079,0,0),
            (.148,.067,.067,0,0),(.124,.065,.065,0,0),(.12,0,0,0,0)],20,
            lambda i,j:m if j==0 else DARK if j==4 else PAPER)
        for i in range(7):
            def handle(j):return (x+.067+.048*sin(j*pi/7),5.34+.046*cos(j*pi/7),-30.527)
            s.log(m,f,handle(i),handle(i+1),.012,5,m)
    letter(p,(-10.252,5.267,-30.616),REPLY)
    lantern(p,(-9.9,5.443,-30.613))
    light(p,(-10.2,5.855,-30.95),1.77,4.8)
    p.sounds.append(dict(at=[-11.32,5.84,-31.64],clip='places-wind-boards',near=1.1,far=6,level=.18))
    from winter_details import tea,egg
    tea(s,f)
    # Socks pinned to a slack line and little globe lights.
    block(p,'line post',DARK,(-8.058,5.389,-30.13),(.108,2.79,.108))
    def line(t):return (-11.45+3.392*t,6.725-.24*sin(pi*t),-30.49+.36*t)
    for i in range(16):
        s.log('Hemp',f,line(i/16),line((i+1)/16),.013,5,'Hemp')
        if i%4==0 or i==15:oval(s,f,LIT,line(i/16),(.056,.081,.056),sides=6)
    from owl_clockwork import chime
    chime(p,line(.458))
    from aurora_bells import make as add_bells
    add_bells(p,line(.458))
    for i,t in enumerate((.185,.311,.654,.777)):
        x,y,z=line(t)
        m=RED if i<2 else 'Post blue'
        s.box(m,f,(x,y-.247,z),(.224,.476,.05))
        s.box(PAPER,f,(x,y-.063,z),(.246,.107,.059))
        s.box(GOLD,f,(x,y,z),(.046,.115,.069))
        s.box(PAPER,f,(x,y-.32,z),(.231,.032,.055))
        egg(s,f,m,(x+.061,y-.47,z),(.18,.097,.042))
        for j in (-1,0,1):
            s.box('Cream',f,(x+j*.047,y-.217,z-.029),(.041,.046,.012),turn=0)
            egg(s,f,'Gilt',(x+j*.047,y-.216,z-.041),(.013,.029,.008),n=7,h=4)
        egg(s,f,PAPER,(x+.211,y-.462,z),(.086,.087,.047))


def telescope(p):
    s,f=p.shape,p.F
    x,z=-1.43,-39.64
    pivot=(x,5.554,z)
    for i in range(3):
        t=tau*i/3
        foot=(x+.53*cos(t),4.368,z+.53*sin(t))
        s.plank(WOOD,f,foot,pivot,.093,.108)
        s.log(GOLD,f,foot,blend(foot,pivot,.14),.075,8,INK)
        s.log(GOLD,f,blend(foot,pivot,.73),pivot,.078,8,INK)
    p.solid('tripod',(x,5.112,z),(.783,1.48,.669))
    oval(s,f,GOLD,pivot,(.192,.187,.168))
    def lens(d):return (x-.41*d,5.739+.294*d,z-.863*d)
    p.route['eyepiece']=lens(-.72)
    p.route['aim']=norm(sub(lens(1),lens(0)))
    for a,b,r,m in [(-.72,-.46,.07,INK),(-.57,-.15,.103,GOLD),(-.23,.33,.143,'Post blue'),
                    (.33,.82,.182,COPPER),(.82,1.11,.237,GOLD),(1.11,1.138,.208,'Grotto ice deep')]:
        s.log(m,f,lens(a),lens(b),r,32,m)
        s.log(GOLD,f,lens(a),lens(a+.041),r+.026,30,GOLD)
    # Fluted focusing collar, pivot bearings and a parallel finder tube.
    for d in (-.428,-.38,-.332,-.284,.127,.197,.66,.717):
        r=.121 if d<0 else .153 if d<.3 else .195
        s.log(INK if d<0 else GOLD,f,lens(d),lens(d+.022),r,20,GOLD)
    right=norm(cross(p.route['aim'],UP))
    up=norm(cross(right,p.route['aim']))
    offset=add(mul(right,.196),mul(up,.157))
    def finder(d):return add(lens(d),offset)
    s.log(PINE,f,finder(-.3),finder(.255),.047,12,'Grotto ice')
    for d in (-.282,.217):
        s.log(GOLD,f,lens(d),finder(d),.023,7,GOLD)
        s.log(GOLD,f,finder(d-.026),finder(d+.036),.059,12,'Grotto ice deep')
    for k in (-1,1):
        for r,start,end,m in [(.094,.115,.212,INK),(.087,.204,.242,GOLD),(.047,.241,.258,RED)]:
            s.log(m,f,add(pivot,mul(right,k*start)),add(pivot,mul(right,k*end)),r,12,m)
    s.log(INK,f,lens(-.777),lens(-.714),.115,16,INK)
    s.log('Grotto ice deep',f,lens(-.783),lens(-.777),.073,16,'Grotto ice deep')
    from winter_details import optics
    optics(s,f,lens,right,up,p.route['aim'])
    # Star chart etched in brass and linked by softly luminous beads.
    block(p,'chart stand',PINE,(.236,4.826,-39.717),(1.17,.89,.638))
    s.box(GOLD,f,(.236,5.292,-39.717),(1.24,.06,.718))
    for k in (-1,1):
        s.box(DARK,f,(.236+k*.277,4.84,-39.384),(.532,.739,.059))
        s.box('Post blue',f,(.236+k*.277,4.84,-39.351),(.454,.662,.02))
        s.log(GOLD,f,(.236+k*.086,4.9,-39.356),(.236+k*.086,4.9,-39.266),.043,9,GOLD)
    s.box('Post blue',f,(.236,5.328,-39.717),(1.19,.019,.67))
    from owl_clockwork import build
    build(p)
    lantern(p,(.665,5.521,-39.903))
    light(p,(-.25,5.98,-39.167),1.77,3.94)
