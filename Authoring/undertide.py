"""Walk-through wall paintings, the hanging crossing and the upside-down parlour."""
from math import sin, cos, tau, ceil
from places import Shape, add, draw_parts, r3
from owlpost import GOLD, INK, DARK, LIT, RED, PINE, SNOW, light, lantern, turned
from winter_details import loop, swag, cylinder, bead, bow, tube
from tide_clock import tide_clock, star

X, Y, Z = -12.25, -3.65, -30.85
CLOCK = -35.05
SKY, MINT, GILT = 'Cave sky', 'Mint glass', 'Gilt'


def comets(p):
    # Two short tails in the dial plane. The runtime draws the same orbit
    # at each threshold and stretches it to follow the opening in the paint.
    q=Shape()
    for k in (-1,1):
        for i in range(17):
            a=i*.073
            radius=.043*(1-i/19)
            bead(q,p.F,MINT if i%4 else 'Moon enamel',(k*cos(a),k*sin(a),0),radius,5)
    p.route['comets']=draw_parts(q)


def doorway(p, centre, width, yaw, clock=False):
    """The two halves of a painted wall part around a slit of real scenery.
    Both faces are decorated, so the way home is legible from the other side.
    """
    x,y,z=centre
    def at(u,v,w):
        return (x+w,y+v,z-u) if yaw else (x+u,y+v,z+w)
    def dims(w,h,d):
        return (d,h,w) if yaw else (w,h,d)
    s,f=p.shape,p.F
    half=width/2
    panels=[]
    for k in (-1,1):
        s.box(INK,f,at(k*(half+.041),0,0),dims(.105,2.53,.32))
        for side in (-1,1):
            s.box(GOLD,f,at(k*half,0,side*.162),dims(.042,2.48,.054))
            s.box(MINT,f,at(k*(half-.026),0,side*.164),dims(.013,2.41,.029))
            for j in range(9):
                d=1.1-j*.275
                s.box(GILT if j%2 else MINT,f,at(k*(half+.049),d,side*.172),dims(.041,.043,.032))
        # Local X runs from the centre seam to the jamb. Keep the pivot
        # at the jamb so scaling exposes the actual room behind the picture.
        q=Shape()
        q.box('Starlit' if clock else 'Night pine',f,(-k*half/2,0,0),(half,2.52,.071))
        for face in (-1,1):
            def mark(u,v,w=.048):
                return ((u-half)*k,v,w*face)
            for d in (.008,half-.057):
                q.box(MINT if d<.02 else GOLD,f,mark(d,0),(.016,2.49,.019))
            if clock:
                for j in range(30):
                    a=tau*(j+.5)/60
                    def tick(r):
                        return mark(sin(a)*r*.88,cos(a)*r*1.22)
                    q.log(GILT if j%5 else MINT,f,tick(.932),tick(.765 if j%5==0 else .873),.014,5,LIT)
                q.log(GOLD,f,mark(.018,0),mark(.46,.557 if k>0 else .302),.028,7,GILT)
            else:
                q.box(GOLD,f,mark(half*.5,0,.037),(half-.03,1.11,.022))
                q.box(PINE,f,mark(half*.5,0,.053),(half-.074,1.049,.017))
                for h in (-.86,.86):
                    for i in range(3):
                        q.log(GOLD,f,mark(.046,h+.055*i),mark(half-.066,h+.055*i),.014,6,GOLD)
            for j in range(12):
                def arc(i,r):
                    a=tau*i/24
                    return mark(r*sin(a),r*cos(a),.077)
                q.log(GILT,f,arc(j,.345),arc(j+1,.345),.015,5,GOLD)
                if j%2==1:
                    q.log(MINT,f,arc(j,.069),arc(j,.272),.014,5,MINT)
            q.box(MINT,f,mark(.009,0,.083),(.018,2.49,.022))
        panels.append(draw_parts(q))
    for h in (-1.237,1.237):
        s.box(GOLD,f,at(0,h,0),dims(width,.06,.338))
    p.route.setdefault('thresholds',[]).append(dict(at=r3(centre),yaw=yaw,width=width,clock=clock,panels=panels))


def gallery(p,block):
    s,f=p.shape,p.F
    # Match the outside faces of both service tunnels. The missing corner
    # leaves the old boiler room, including its brick returns, undisturbed.
    def screen(x0,z0,x1,z1):
        s.box(SKY,f,((x0+x1)/2,-5.42,(z0+z1)/2),(abs(x1-x0) or .12,8.76,abs(z1-z0) or .12))
    for x0,x1 in [(-17.86,X-.65),(X+.65,-9.49)]:
        screen(x0,-25.66,x1,-25.66)
    screen(-9.55,-25.6,-9.55,-27.92)
    screen(-9.55,-27.86,-7.06,-27.86)
    for z0,z1 in [(-27.86,Z+.69),(Z-.69,CLOCK)]:
        screen(-7.12,z0,-7.12,z1)
    for z0,z1 in [(-25.6,Z+1.2),(Z-1.2,CLOCK)]:
        screen(-17.86,z0,-17.86,z1)
    # The clock appears to hang in the open sky. Its surrounds are
    # continuous with the aurora well on both sides of the dial.
    for x0,x1 in [(-17.94,X-.9),(X+.9,-7.06)]:
        screen(x0,CLOCK,x1,CLOCK)
    s.box(SKY,f,(X,-6.65,CLOCK),(1.8,6,.12))
    s.box(SKY,f,(X,-6.65,-25.66),(1.3,6,.12))
    s.box(SKY,f,(-7.12,-6.65,Z),(.12,6,1.38))
    s.box(SKY,f,(-17.86,-6.65,Z),(.12,6,2.4))
    s.box('Starlit',f,(-12.49,-9.57,-30.32),(10.98,.17,9.59))
    block(p,'aurora canopy','Starlit',(-12.49,-1.045,-30.32),(10.98,.17,9.59))
    # Only the bridges have floors. Continuous harp strings guard each
    # exposed edge, including against jumps or a tumble near the corners.
    block(p,'meridian',DARK,(X,Y-.11,(-25.61+CLOCK)/2),(2.4,.22,-25.61-CLOCK))
    for a,b in [(-17.8,X-1.2),(X+1.2,-7.07)]:
        block(p,'latitude',DARK,((a+b)/2,Y-.11,Z),(b-a,.22,2.4))
    for x,z,u in [(X,-25.65,.65),(-7.11,Z,.69),(X,CLOCK,.9)]:
        for k in (-1,1):
            shift=k*(u+1.2)/2
            pos=(x,Y+1.26,z+shift) if z==Z else (x+shift,Y+1.26,z)
            size=(.22,2.52,1.2-u) if z==Z else (1.2-u,2.52,.2)
            block(p,'gate return','Night enamel',pos,size)
    for k in (-1,1):
        end_x=-7.07 if k>0 else -17.8
        end_z=-25.61 if k>0 else CLOCK
        for axis,end in [(0,end_x),(2,end_z)]:
            start=(X if axis==0 else Z)+k*1.2
            def point(t,h,u=0):
                d=start+(end-start)*t
                return (d,Y+h,Z+u) if axis==0 else (X+u,Y+h,d)
            def size(l,h,w):
                return (l,h,w) if axis==0 else (w,h,l)
            length=abs(end-start)
            n=ceil(length/.265)
            for i in range(n):
                s.box('Chestnut' if i%3 else 'Oak',f,point((i+.5)/n,.002),size(length/n-.012,.028,2.35))
            for side in (-1,1):
                u=side*1.155
                p.solid('harp rail',point(.5,1.23,u),size(length,2.57,.091))
                for h,w,m in [(.05,.095,INK),(.24,.017,GOLD),(.875,.047,GOLD),(.91,.021,MINT),(2.42,.061,INK)]:
                    s.box(m,f,point(.5,h,u),size(length,w,.092))
                count=ceil(length/.45)
                for j in range(count+1):
                    t=j/count
                    rad=.042 if j in (0,count) else .009
                    s.log(GOLD,f,point(t,0,u),point(t,2.41,u),rad,5,GOLD)
                    bead(s,f,LIT,point(t,1.97+.24*cos(t*tau),u),.047,5)
                s.box(GILT,f,point(.5,.017,side*.78),size(length,.012,.025))
        lantern(p,(X+1.157*k,Y+1.38,Z+1.157))
        lantern(p,(X+1.157*k,Y+1.38,Z-1.157))
    # Brass compass inlaid exactly at the four-way junction.
    for r in (.41,.975,1.055):
        loop(s,f,GOLD,(X,Y+.014,Z),r,.016,steps=36)
    for i in range(16):
        a=tau*i/16
        def dial(r,angle=a):
            return (X+r*sin(angle),Y+.019,Z+r*cos(angle))
        for k in (-1,1):
            s.plank(MINT if i%4==0 else GILT,f,dial(.38,a+k*.16),dial(.93 if i%2==0 else .65),.028,.013)
    light(p,(X,-1.88,Z),1.93,4.58)
    for x,z in [(X,-26.5),(-8.2,Z),(X,-34.23)]:
        light(p,(x,-2,z),1.82,3.72)
        p.lamps[-1]['colour']=[.22,.74,1]
    doorway(p,(X,Y+1.26,CLOCK),1.8,0,True)


def floating_isles(p):
    """Clockwork islands, with stars at different depths for walking parallax."""
    s,f=p.shape,p.F
    for i,(x,z,y) in enumerate([(-15.55,-27.56,-5.6),(-9.32,-28.89,-6.79),
                                (-9.17,-33.38,-5.43),(-15.82,-33.42,-6.12)]):
        def at(u,h,v):
            return x+u,y+h,z+v
        turned(s,f,(x,y,z),[(-1.71,0,0,.16,0),(-.27,1.18,.92,0,0),(-.09,1.21,1.05,0,0),
                             (.03,1.19,1,0,0),(.125,.92,.76,0,0),(.13,0,0,0,0)],9,
               lambda j,t: SNOW if t>1 else ('Grotto ice' if j%2 else 'Glacier'))
        colour=['Rose siding','Blue siding','Spruce siding','Plum'][i]
        s.box(colour,f,at(0,.51,0),(1.07,.8,.88))
        for k in (-1,1):
            s.plank(SNOW,f,at(0,1.35,0),at(k*.68,.827,0),1.18,.113)
            s.box('Cream trim',f,at(.50*k,.55,0),(.065,.83,.92))
            for face in (-1,1):
                s.box(LIT,f,at(.27*k,.55,.452*face),(.244,.314,.035))
                s.box(DARK,f,at(.27*k,.55,.476*face),(.028,.322,.024))
                s.box(DARK,f,at(.27*k,.55,.476*face),(.254,.022,.024))
                s.box(LIT,f,at(.54*face,.55,.214*k),(.031,.273,.2))
                s.plank(colour,f,at(0,1.309,.429*face),at(k*.522,.878,.429*face),.028,.07)
        # Solid gables and a snow-capped flue.
        for face in (-1,1):
            s.tri(colour,at(-.545*face,.878,.44*face),at(.545*face,.878,.44*face),
                  at(0,1.329,.44*face),(0,0),(1,0),(.5,1))
        s.box('Stove brick',f,at(.283,1.231,.21),(.155,.445,.184),top=SNOW)
        for k in (-1,1):
            for j in range(3):
                turned(s,f,at(k*.767,.116+.206*j,-.299*k),[(0,0,0,0,0),(.03,.32-j*.046,.32-j*.046,0,0),
                        (.158,.238-j*.045,.238-j*.045,0,0),(.46,0,0,0,0)],7,
                       lambda a,b: 'Fir tip' if b<2 else SNOW)
        light(p,at(0,1.32,.77),1.24,2.34)
    for i in range(58):
        x,y,z=X+4.52*cos(2.341*i),-5.78-2.931*cos(3.827*i),Z+3.76*sin(2.341*i)
        if y < Y-.36 or (abs(x-X)>1.42 and abs(z-Z)>1.42):
            star(s,(x,y,z),.048+.112*cos(.712*i)**4,2.34*i)


def parlour(p,block):
    """A parlour on the wrong side of the clock. The ceiling is its floor."""
    s,f=p.shape,p.F
    def at(x,h,z):
        return X+x,Y+h,CLOCK-z
    block(p,'looking glass','Night lake',at(0,-.12,2.98),(6.2,.24,5.96))
    block(p,'parlour ceiling','Chestnut',at(0,2.64,2.98),(6.6,.24,6.32))
    block(p,'parlour end','Night pine',at(0,1.26,6.06),(6.6,2.52,.2))
    for k in (-1,1):
        block(p,'parlour side','Night pine',at(3.2*k,1.26,2.98),(.2,2.52,5.96))
        block(p,'clock surround',DARK,at(2*k,1.26,.158),(2.2,2.52,.18))
        for h in (.125,2.31):
            s.box(GOLD,f,at(3.074*k,h,3.1),(.075,.043,5.72))
            s.box(GOLD,f,at(0,h,5.923),(6.14,.043,.088))
            s.box(GOLD,f,at(k*1.983,h,.268),(2.183,.043,.078))
        for z in (.365,1.943,3.52,5.085,5.856):
            s.box(DARK,f,at(3.06*k,1.26,z),(.168,2.51,.138))
            s.box(GOLD,f,at(2.968*k,1.26,z),(.028,2.49,.035))
            s.box(DARK,f,at(0,2.46,z),(6.21,.12,.122))
        # Frosted panes and heavy curtains framing the moonlit sky.
        for z in (1.14,2.723,4.301):
            s.box(SKY,f,at(3.073*k,1.29,z),(.072,1.77,1.24))
            for h in (.41,1.29,2.175):
                s.box(GILT,f,at(3.012*k,h,z),(.084,.044,1.34))
            s.box(GOLD,f,at(3.009*k,1.29,z),(.082,1.815,.043))
            for j in (-1,1):
                turned(s,f,at(k*2.944,.386,z+j*.607),
                       [(0,.106,.161,0,0),(.624,.052,.082,0,0),(1.818,.142,.225,0,0)],8,'Wine velvet')
                cylinder(s,f,at(k*2.944,1.016,z+j*.607),(0,1,0),.091,.072,GOLD,n=8)
        # An inverted reading bench. The low sill keeps the walk clear of
        # its frame and marks the physical edge even when looking down.
        block(p,'window sill',DARK,at(2.59*k,.176,3.46),(1.02,.352,2.65))
        s.box(GILT,f,at(2.59*k,.36,3.46),(1.046,.023,2.7))
        s.box(DARK,f,at(2.54*k,1.905,3.46),(.714,.125,2.243))
        s.box('Wine velvet',f,at(2.54*k,1.752,3.46),(.73,.19,2.254))
        s.box('Wool',f,at(2.831*k,1.394,3.46),(.159,.71,2.25))
        for j in (-1,1):
            for u in (2.257,2.827):
                cylinder(s,f,at(k*u,2.221,3.46+j*.977),(0,1,0),.054,.567,DARK,n=8)
            s.box('Plum',f,at(k*2.545,1.476,3.46+j*1.062),(.677,.389,.117))
            lantern(p,at(k*2.62,.553,3.46+j*1.079))
        for i in range(7):
            bead(s,f,GILT,at(2.74*k,1.366,2.56+i*.299),.029,6)
        light(p,at(k*1.946,1.35,3.137),1.951,3.42)
        for i in range(5):
            s.box('Gilt',f,at(k*(.449+.327*i),.011,3.035),(.013,.011,5.659))
    # An upside-down rug with a tasseled edge and parcels tied to the ceiling.
    s.box('Wool',f,at(0,2.387,4.677),(3.435,.05,2.325))
    for k in (-1,1):
        s.box(GILT,f,at(1.633*k,2.353,4.68),(.044,.016,2.142))
        s.box(GILT,f,at(0,2.353,4.68+k*1.067),(3.309,.016,.044))
        for j in range(18):
            s.box('Cream',f,at(k*1.774,2.38,3.617+j*.124),(.128,.033,.039))
        for i,m in enumerate([RED,'Patina','Blue siding']):
            x=k*(1.27 if i<2 else .81)
            z=4.07+.647*i
            h=.317+.114*i
            s.box(m,f,at(x,2.349-h/2,z),(.45,h,.461))
            for size in [(.087,h+.023,.473),(.466,h+.016,.057)]:
                s.box(GILT,f,at(x,2.348-h/2,z),size)
            bow(s,f,at(x,2.327-h,z),.116)
    # Nothing supports the fir from below. The brass floor halo and low
    # circular display mark its footprint, allowing a full walk around it.
    cylinder(s,f,at(0,.058,4.451),(0,1,0),.906,.116,'Night enamel',n=32)
    p.solid('tree plinth',at(0,1.165,4.451),(1.51,2.33,1.51))
    for r in (.676,.862):
        loop(s,f,MINT if r<.8 else GOLD,at(0,.129,4.451),r,.018,steps=32)
    from midnight import fir
    class Inverted:
        @staticmethod
        def p(v):
            return at(1.72*v[0],2.377-v[1],4.451+1.72*v[2])
    fir(s,Inverted,0,0,0,1.785)
    ribbon=[]
    for i in range(129):
        a=tau*i/32
        r=.76-.605*i/128
        point=at(r*sin(a),2.162-.0112*i,4.451+r*cos(a))
        ribbon.append(point)
        if not i%3:
            bead(s,f,[LIT,'Ruby',MINT,GILT][i%4],point,.042,6)
    tube(s,f,GOLD,ribbon,.011,5)
    star(s,at(0,.393,4.451),.211,tau/4)
    light(p,at(0,.66,3.546),1.741,3.24)
    light(p,at(0,2.048,1.22),1.389,3.31)
    for k in (-1,1):
        swag(s,f,at(.21*k,2.216,5.729),at(2.958*k,2.216,5.729),.414,.91,14)
        # The clock's two satellites hang upside down across the room.
        for z,x in [(5.914,k*1.74),(.313,k*1.969)]:
            c=at(x,1.139,z)
            for r,w,m in [(.46,.025,GOLD),(.388,.011,GILT)]:
                loop(s,f,m,c,r,w,axis=2)
            star(s,c,.31,tau/4)
            for j in range(12):
                a=tau*j/12
                bead(s,f,LIT,add(c,(.428*cos(a),.428*sin(a),0)),.021,5)


def descent(p,slab):
    """A dry dock sloping three metres down. The tread, roof and the two
    cheeks all share endpoints with the standing motor's triangle mesh.
    """
    s,f=p.shape,p.F
    def at(t,h=0,u=0):
        return -17.8-8.4*t,Y-3*t+h,Z+u
    def strip(u,w,h,d,m):
        slab(p,at(0,h,u),at(1,h,u),w,d)
        # Build the same vertical extrusion as slab, including the end faces.
        a,b,c,e=[at(t,h,u+v*w/2) for t,v in [(0,-1),(1,-1),(1,1),(0,1)]]
        top=[a,b,c,e]
        base=[add(q,(0,-d,0)) for q in top]
        s.quad(m,*top)
        s.quad(m,*reversed(base))
        for i in range(4):
            s.quad(m,top[i-1],base[i-1],base[i],top[i])
    strip(0,2.4,0,.214,DARK)
    strip(0,2.8,2.85,.2,'Night enamel')
    for i in range(8):
        s.box('Patina',f,at(i/7,2.548),(.137,.201,1.406))
        s.box(GOLD,f,at(i/7,2.448),(.145,.023,1.438))
        for k in (-1,1):
            s.box(LIT,f,at(i/7,2.425,.53*k),(.113,.047,.071))
    for k in (-1,1):
        strip(k*1.3,.2,2.65,2.79,'Post blue')
        s.log(GOLD,f,at(0,.812,k*1.036),at(1,.812,k*1.036),.042,8,GOLD)
        for i in range(8):
            t=i/7
            s.box(INK,f,at(t,1.292,k*1.152),(.116,2.684,.116))
            s.box(GOLD,f,at(t,.811,k*1.114),(.097,.075,.222))
            s.plank('Patina',f,at(t,1.926,k*1.141),at(t,2.537,k*.641),.129,.12)
            if i%2==1 and i<7:
                lantern(p,at(t,1.616,k*1.036))
        for i in range(7):
            t=(i+.5)/7
            q=at(t,1.413,k*1.167)
            for r,m in [(.357,GOLD),(.312,'Cave sky')]:
                cylinder(s,f,add(q,(0,0,-k*(.37-r))),(0,0,1),r,.039,m,n=20)
            for j in range(3):
                star(s,add(q,(.161*sin(j*2),.151*cos(j*2),-k*.088)),.056,tau/4)
    for i in range(32):
        s.plank('Chestnut' if i%4 else 'Walnut',f,at((i+.025)/32,-.018),at((i+.975)/32,-.018),2.31,.057)
        for k in (-1,1):
            s.box(MINT if i%4==0 else GOLD,f,at((i+.48)/32,.019,.87*k),(.034,.024,.169))
    for t in (.091,.441,.795):
        light(p,at(t,1.832),1.63,4.08)


def crossing(p,block,slab):
    # The large room is one draw, separate from the exterior station so
    # the client can cull it without touching a single collision object.
    station=p.shape
    p.shape=Shape()
    comets(p)
    gallery(p,block)
    floating_isles(p)
    parlour(p,block)
    descent(p,slab)
    tide_clock(p,block)
    p.route['undertide']=draw_parts(p.shape)
    p.shape=station
