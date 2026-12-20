"""The library in the door. Coordinates are local to the open threshold."""
from math import cos, sin, pi, tau
from places import Frame, Shape, add, draw_parts
from owlpost import GOLD, DARK, PINE, SNOW, LIT, PAPER
from winter_details import cylinder, egg, loop, tube, bow, swag

GILT, NIGHT, TEAL = 'Gilt', 'Night enamel', 'Night pine'
GLASS, MOON, SKY = 'Mint glass', 'Moon enamel', 'Cave sky'
UP = (0, 1, 0)
HALF_WIDTH, DEPTH = 3.75, 7.9


class Panel(Frame):
    """A wall's own frame, its local +z pointing into the room."""
    def p(self, v):
        return add((self.at[0], 0, self.at[1]), self.d(v))


LOCAL = Panel((0, 0), 0)


def star(s, f, centre, r, m=MOON):
    def tip(i):
        a = i*tau/8
        d = r if not i%2 else r*.26
        return f.p(add(centre, (.72*d*sin(a), d*cos(a), 0)))
    for k in (-1, 1):
        peak = f.p(add(centre, (0, 0, k*r*.21)))
        for i in range(8):
            s.tri(m if i%2 else GILT, peak, tip(i+k), tip(i), (.5, 1), (0, 0), (1, 0))


def crescent(s, centre, r, steps, face=MOON):
    """Two arcs with shared tips, rolled gold rims and two luminous faces."""
    def edge(i, inner, side):
        t = pi+(pi/2 if inner else 2*pi/3)*(2*i/steps-1)
        radius = (3**.5/2) if inner else 1
        x = radius*cos(t)+(.5 if inner else 0)
        y = radius*sin(t)
        return add(centre, ((.91*x-.414*y)*r, (.414*x+.91*y)*r, side*.074*r))
    for i in range(steps):
        for side in (-1, 1):
            q = [edge(i,True,side),edge(i,False,side),edge(i+1,False,side),edge(i+1,True,side)]
            if i == 0: q.pop(0)
            if i+1 == steps: q.pop()
            if side < 0: q.reverse()
            if len(q)==4: s.quad(face,*q)
            else: s.tri(face,*q,(0,0),(1,0),(0,1))
        for inner in (False, True):
            a,b = (i+1,i) if inner else (i,i+1)
            s.quad(GOLD,edge(a,inner,1),edge(a,inner,-1),edge(b,inner,-1),edge(b,inner,1))
    for side in (-1, 1):
        for inner in (False, True):
            tube(s,LOCAL,GILT,[edge(i,inner,side) for i in range(steps+1)],.029*r,5)


def doorframe():
    s,f = Shape(),LOCAL
    for k in (-1,1):
        x = 1.11*k
        s.box(TEAL,f,(x,1.33,0),(.32,2.66,.30))
        # Inside rails meet the aperture exactly on all three edges.
        s.box(GLASS,f,(k*.964,1.3,0),(.028,2.6,.324))
        for h,width,height,m in [(.115,.349,.23,NIGHT),(.249,.36,.045,GOLD),
                                 (.302,.332,.061,'Patina'),(2.463,.34,.069,GOLD),
                                 (2.55,.36,.105,NIGHT),(2.622,.363,.043,GILT)]:
            s.box(m,f,(1.135*k,h,0),(width,height,.369))
        for side in (-1,1):
            d = side*.159
            s.box(NIGHT,f,(x,1.38,d),(.186,2.076,.036))
            for j in (-1,1):
                s.box(GOLD,f,(x+j*.107,1.38,d),(.024,2.097,.057))
                for h in (.608,1.378,2.146):
                    for slope in (-1,1):
                        s.log(GOLD,f,(x,h+.248*slope,.187*side),(x+.084*j,h,.187*side),.012,5,GOLD)
            for h in (.608,1.378,2.146):
                star(s,f,(x,h,.19*side),.082,GLASS)
        # A slender luminous glass core is visible when circling the frame.
        cylinder(s,f,(k*1.282,1.39,0),UP,.039,2.11,GLASS,n=8)
        for h in (.43,1.39,2.331):
            cylinder(s,f,(k*1.282,h,0),UP,.064,.091,GOLD,n=8)
        cylinder(s,f,(x,3.025,0),UP,.075,.21,GOLD,n=8)
        egg(s,f,GLASS,(x,3.16,0),(.081,.126,.081),n=8,h=4)
    for h,width,height,depth,m in [(2.615,1.901,.03,.324,GLASS),(2.759,2.586,.255,.31,TEAL),
                                   (2.896,2.687,.041,.38,GOLD),(2.948,2.726,.067,.436,NIGHT)]:
        s.box(m,f,(0,h,0),(width,height,depth))
    for side in (-1,1):
        z = .163*side
        for h in (2.66,2.847):
            s.box(GOLD,f,(0,h,z),(2.538,.019,.019))
        for k in (-1,1):
            for i in range(6):
                star(s,f,(k*(.344+i*.164),2.757,z),.052 if i%2 else .079)
    cylinder(s,f,(0,2.900,0),(0,0,1),.276,.412,GOLD,NIGHT,28)
    for side in (-1,1):
        loop(s,f,GILT,(0,2.900,.207*side),.244,.013,axis=2,steps=24)
        crescent(s,(0,2.900,.218*side),.183,14)
        star(s,f,(.097,2.942,.224*side),.073,GLASS)
    for i in range(10):
        egg(s,f,SNOW,((i-4.5)*.264,2.981,0),(.179,.063+.017*cos(i*2.4),.218),n=8,h=4)
    # Snow settles at the feet. The two little lanterns, brackets and
    # winter greens travel with the frame, visible even from the rear.
    for k in (-1,1):
        for z,d in [(-.126,.167),(.146,.106)]:
            egg(s,f,SNOW,(1.148*k,.004,z),(.276,.092,d),n=12,h=5)
        for side in (-1,1):
            swag(s,f,(.251*k,2.97,.223*side),(k*1.26,2.979,.223*side),.163,.69,9)
            bow(s,f,(k*1.179,2.914,.278*side),.114)
        tube(s,f,GOLD,[(k*1.26,2.78,0),(k*1.53,2.78,0),(k*1.584,2.72,0),
                       (k*1.584,2.635,0)],.024,7)
        for y,r,h,m in [(2.298,.112,.042,GOLD),(2.432,.092,.228,'Window glass'),
                        (2.56,.115,.035,GOLD),(2.607,.074,.057,NIGHT)]:
            cylinder(s,f,(k*1.584,y,0),UP,r,h,m,n=8)
        for i in range(4):
            a=i*pi/2+pi/4
            cylinder(s,f,(k*1.584+.094*cos(a),2.43,.094*sin(a)),UP,.011,.244,DARK,n=5)
        egg(s,f,SNOW,(k*1.576,2.59,0),(.134,.047,.125),n=9,h=4)
        star(s,f,(k*1.584,2.222,0),.097,LIT)
    return s


def bookcase(s, f, x, seed):
    covers = ['Wine velvet','Post green','Midnight','Plum','Cranberry','Post blue','Tanned leather']
    for i in range(7):
        y = .219+i*.468
        s.box(DARK,f,(x,y,.094),(2.108,.069,.188))
        s.box(GOLD,f,(x,y+.012,.185),(2.112,.016,.019))
        if i==6: break
        count = 11+(seed+2*i)%4
        width = 1.977/count
        for j in range(count):
            # Varying headcaps, gilt spine bands and small stacks of folios.
            n = i*19+j+seed*7
            u = x+width*(j-(count-1)*.5)
            h = .319+.061*cos(n*2.74)
            d = .148+.016*sin(5.2*n)
            if i%3==seed%3 and j<3:
                if j==1:
                    for k in range(4):
                        v = y+.078+k*.083
                        s.box(covers[(n+k)%7],f,(u,v,d/2),(width*2.91,.081,d))
                        s.box(PAPER,f,(u,v,d),(width*2.75,.055,.009))
                continue
            # Bindings with rounded shoulders, a recessed page block,
            # paired raised bands and a contrasting title panel.
            cover=covers[(n*3+i)%7]
            w=width*.5-.006
            base=y+.035
            s.box(cover,f,(u,base+h*.5,d/2),(2*w,h,d),skip=('-z','-y','+z','+y'))
            def spine(a,v,lift=0):
                return f.p((u+w*a,base+v,d+.017*(1-a*a)+lift))
            for a,b in ((-1,-.68),(-.68,.68),(.68,1)):
                s.quad(cover,spine(a,0),spine(b,0),spine(b,h),spine(a,h))
            s.quad(cover,spine(-1,h),f.p((u-w,base+h,0)),f.p((u+w,base+h,0)),spine(1,h))
            s.quad(cover,spine(-1,h),spine(-.68,h),spine(.68,h),spine(1,h))
            s.quad(PAPER,*[f.p((u+a*w,base+h+.002,z)) for a,z in
                           ((-.85,d-.007),(-.85,.012),(.85,.012),(.85,d-.007))])
            def strip(mat,half,v,size,depth):
                s.quad(mat,spine(-half,v,depth),spine(half,v,depth),
                       spine(half,v+size,depth),spine(-half,v+size,depth))
            for v in (.028,h-.041):
                strip(GILT if n%3 else 'Honey silk',.85,v,.012,.009)
            if n%4!=0:
                strip(NIGHT if n%3 else DARK,.61,h*.41,.081,.005)
                for k in range(2+n%2):
                    strip('Soft gold',.26 if k==1 else .39,h*.41+.017+k*.021,.009,.009)
            else: star(s,f,(u,base+.5*h,d+.022),.047,GILT)
    for side in (-1,1):
        u = x+side*1.044
        s.box('Chestnut',f,(u,1.6,.098),(.105,3.055,.196))
        s.box(GOLD,f,(u,1.64,.196),(.035,2.936,.016))
        for v in (.16,3.051):
            s.box(GOLD,f,(u,v,.104),(.146,.107,.205))
        # The bronze pilasters have a lozenge at each shelf joint.
        for j in range(1,6):
            v=.219+j*.468
            s.box('Orbit brass',f,(u,v,.207),(.08,.087,.024),turn=((.707,.707,0),(-.707,.707,0),(0,0,1)))
            s.box(TEAL,f,(u,v,.222),(.038,.038,.011))


def window(s, f, x, h, r):
    """Arched panes over a little winter landscape in layers of coloured glass."""
    def p(u,v,d):
        return f.p((x+r*u,v,d))
    def triangle(m,a,b,c):
        s.tri(m,a,b,c,(0,0),(1,0),(.5,1))
    def arc(t,scale=1,depth=.022):
        return p(cos(t)*scale,h+sin(t)*r*scale,depth)
    bottom = .396
    s.quad(SKY,p(-1,bottom,.022),p(1,bottom,.022),p(1,h,.022),p(-1,h,.022))
    for i in range(16):
        triangle(SKY,p(0,h,.022),arc(i*pi/16),arc((i+1)*pi/16))
    for col,size,d,w in [(DARK,1.025,.076,.073),(GOLD,1,.087,.027),(GLASS,.947,.089,.013)]:
        path = [p(size,bottom,d)]+[arc(i*pi/16,size,d) for i in range(17)]+[p(-size,bottom,d)]
        tube(s,LOCAL,col,path,w,6)
    for k,m in enumerate(('Grotto ice deep','Frost flagstone','Moon snow')):
        def peak(i):
            return h-(h-bottom)*(.51+.132*k+.076*sin(i*1.69+k)+.072*cos(i*2.85-k))
        d = .029+k*.01
        for i in range(12):
            u,v = i/6-1,(i+1)/6-1
            s.quad(m,p(u,bottom,d),p(v,bottom,d),p(v,peak(i+1),d),p(u,peak(i),d))
    for j in range(7):
        a = -.731+.246*j
        base = bottom+.092+.048*sin(j)
        for tier in range(3):
            y = base+tier*.209
            w = .167-tier*.033
            for m,v in [('Evergreen',0),('Moon snow',.086)]:
                d = .055+.003*tier+.0035*j+.02*v
                triangle(m,p(a-w,y+v,d),p(a+w,y+v,d),p(a,y+v+.332+.158*sin(3.84*j),d))
    # A tiny village on the snowy ridgeline, under the aurora. These
    # panes are cut from the same leaded glass as the mountains.
    for j,(u,v) in enumerate(((-.57,.298),(-.35,.317),(.275,.294),(.524,.358),(.711,.298))):
        y=bottom+(h-bottom)*v
        w=.078+.015*(j%3)
        def house(x0,y0,z=.09):return p(u+x0*w,y+y0*w*r,z)
        s.quad('Midnight',house(-1,-.58),house(1,-.58),house(1,.46),house(-1,.46))
        triangle('Post blue',house(-1,.46),house(1,.46),house(0,1.41))
        for side in (-1,1):
            s.log('Moon snow',LOCAL,house(0,1.42,.094),house(side*1.22,.33,.094),.013*r,5,'Moon snow')
            a=side*.48
            s.quad(LIT,house(a-.17,-.24,.093),house(a+.17,-.24,.093),
                   house(a+.17,.18,.093),house(a-.17,.18,.093))
    for i in range(13):
        star(s,f,(x+.716*r*sin(4.127*i),h+.357*r*cos(i*2.139),.064),.028+.033*sin(i)**2)
    # Radial upper fanlight. Divide the lower scene in three.
    for k in (-1,1):
        s.log(GOLD,LOCAL,p(k*.503,bottom,.101),p(k*.503,h,.101),.021,6,GOLD)
        for a in (pi/6,pi/3):
            s.log(GOLD,LOCAL,p(0,h,.104),arc(a if k>0 else pi-a,1,.104),.018,5,GOLD)
    s.log(GOLD,LOCAL,p(-1,h,.108),p(1,h,.108),.022,6,GOLD)
    s.box(DARK,f,(x,bottom-.025,.094),(2*r+.215,.128,.188))
    s.box(GOLD,f,(x,bottom+.033,.098),(2*r+.229,.024,.196))
    # A scalloped fanlight. Keep its coloured border behind the radial leading.
    def point(a,q):return arc(a,q,.075)
    for i in range(24):
        a,b=i*pi/24,(i+1)*pi/24
        s.quad('Post blue' if i%2 else 'Patina',point(a,.935),point(b,.935),point(b,.831),point(a,.831))
        triangle('Honey silk' if i%4==1 else GILT,point(a,.935),point(b,.935),point((a+b)/2,.863))
    for radius in (.826,.335):
        tube(s,LOCAL,GOLD,[arc(i*pi/32,radius,.092) for i in range(33)],.012*r,5)
    for j in range(6):
        tube(s,LOCAL,GILT,[arc((j+i/8)*pi/6,.827-.147*sin(i*pi/8),.092)
                           for i in range(9)],.009*r,4)
        star(s,f,(x+.78*r*cos((j+.5)*pi/6),h+.78*r*sin((j+.5)*pi/6),.106),.038*r,MOON)
    loop(s,f,GOLD,(x,h,.12),.202*r,.017,axis=2,steps=24)
    star(s,f,(x,h,.151),.217*r,GLASS)


def vault(s, roofs):
    # The wall, roof and transverse ribs share exactly the same arch.
    spring = 3.22
    def arch(i):
        t = pi*i/24
        return HALF_WIDTH*cos(t), spring+2.28*sin(t)
    for k,roof in roofs.items():
        start = 0 if k>0 else 12
        for i in range(start,start+12):
            a,b = arch(i),arch(i+1)
            roof.quad('Starlit',(*a,0),(*a,DEPTH),(*b,DEPTH),(*b,0))
        for z in (.112,1.96,3.95,5.94,DEPTH-.112):
            for m,d,w in [(DARK,0,.091),(GOLD,-.081,.024)]:
                tube(roof,LOCAL,m,[(x*.971,y+d-.099,z)
                     for x,y in map(arch,range(start,start+13))],w,7)
        roof.log(GILT,LOCAL,(.036*k,5.456,0),(.036*k,5.456,DEPTH),.036,7,GOLD)
    for z in (0,DEPTH):
        wall = Panel((0,z),180 if z else 0)
        for i in range(24):
            s.tri(TEAL,wall.p((0,spring,0)),wall.p((*arch(i),0)),wall.p((*arch(i+1),0)),
                  (0,0),(1,0),(0,1))
        tube(s,wall,GOLD,[(x,y,.028) for x,y in map(arch,range(25))],.038,7)
        # The entrance is an actual gap in the near wall.
        strips = [(-HALF_WIDTH,HALF_WIDTH,0)] if z else [(-HALF_WIDTH,-.95,0),(-.95,.95,2.6),(.95,HALF_WIDTH,0)]
        for a,b,y in strips:
            s.quad(TEAL,*[wall.p(q) for q in [(a,y,0),(b,y,0),(b,spring,0),(a,spring,0)]])
            if y==0:
                s.box(DARK,wall,((a+b)/2,.111,.063),(b-a,.222,.126))
                s.box(GOLD,wall,((a+b)/2,.214,.071),(b-a,.031,.142))
        for k in (-1,1):
            window(s,wall,k*(2.864 if z else 2.43),2.71,.624 if z else .904)
        if z:
            window(s,wall,0,3.03,1.666)
        else:
            # The return jamb is part of the room, so it reads even when the
            # exterior freestanding frame is outside the interior camera.
            for k in (-1,1):
                s.box(NIGHT,wall,(k*1.069,1.303,.113),(.238,2.606,.226))
                s.box(GLASS,wall,(k*.972,1.304,.228),(.039,2.608,.021))
                s.box(GOLD,wall,(k*1.152,1.304,.226),(.042,2.608,.032))
                for j in range(6):
                    star(s,wall,(k*1.063,.241+j*.424,.232),.093)
            s.box(TEAL,wall,(0,2.776,.099),(2.391,.34,.198))
            s.box(GLASS,wall,(0,2.628,.211),(2.366,.056,.044))
            s.box(GOLD,wall,(0,2.907,.213),(2.373,.03,.039))
            loop(s,wall,GOLD,(0,4.087,.084),.697,.025,axis=2)
            for i in range(12):
                star(s,wall,(.69*cos(i*tau/12),4.087+.69*sin(i*tau/12),.11),.081)
            crescent(s,(0,4.087,.065),.486,20)
            star(s,wall,(.227,4.079,.113),.19,GLASS)
    for side in (-1,1):
        d=DEPTH/2
        wall = Panel((HALF_WIDTH*side,d),side*90)
        s.quad(DARK,*[wall.p(q) for q in [(-d,0,0),(d,0,0),(d,spring,0),(-d,spring,0)]])
        s.box(TEAL,wall,(0,.089,.085),(DEPTH,.178,.17))
        s.box(TEAL,wall,(0,3.153,.083),(DEPTH,.155,.166))
        s.box(GOLD,wall,(0,3.127,.17),(DEPTH,.029,.022))
        window(s,wall,0,2.126,.948)
        for k in (-1,1):
            x=2.476*k
            bookcase(s,wall,x,side+2*k)
            swag(s,wall,(x-1.05,3.177,.233),(x+1.05,3.177,.233),.271,.84,17)
            for u in (-1,1): bow(s,wall,(x+u*1.033,3.156,.263),.115)


def rug(s,rose):
    from moon_stairs import AXIS_Z, OUTER, polar
    # Inlaid oak around a wine-coloured carpet. Its medallion repeats the moon's orbit.
    # The snowfield rises gently under the western shelves. Follow its grade
    # with the last five planks. The runner and open threshold stay level.
    def plank(m,a,b,h):
        def edge(x,z):
            return x, h+.063*max(0,-x-7*6/22), z
        for lo,hi in ((0,AXIS_Z-1.58),(AXIS_Z+1.58,DEPTH)):
            s.quad(m,edge(a,lo),edge(a,hi),edge(b,hi),edge(b,lo))
        for l,r in ((a,min(b,-1.58)),(max(a,1.58),b)):
            if r>l:
                s.quad(m,edge(l,AXIS_Z-1.58),edge(l,AXIS_Z+1.58),
                         edge(r,AXIS_Z+1.58),edge(r,AXIS_Z-1.58))
    plank(DARK,-HALF_WIDTH,-7*6/22,.008)
    plank(DARK,-7*6/22,HALF_WIDTH,.008)
    for i in range(24):
        x=(i-11.5)*.3125
        plank('Chestnut' if i%4 else 'Oak',x-.1525,x+.1525,.015)
    def wine(a,b,c,d):
        s.quad('Astrolabe carpet',(a,.021,b),(a,.021,d),(c,.021,d),(c,.021,b))
    wine(-1.872,.1665,1.872,AXIS_Z-1.58)
    wine(-1.872,AXIS_Z+1.58,1.872,6.8335)
    wine(-1.872,AXIS_Z-1.58,-1.58,AXIS_Z+1.58)
    wine(1.58,AXIS_Z-1.58,1.872,AXIS_Z+1.58)
    # A physical cut, including the boards behind the carpet. Each eighth
    # of the outer edge runs along one side of the surrounding square.
    for i in range(96):
        a,b=i*tau/96,(i+1)*tau/96
        def edge(t):
            return polar(t,1.58/max(abs(cos(t)),abs(sin(t))),.021)
        s.quad('Astrolabe carpet',polar(a,OUTER,.021),edge(a),edge(b),polar(b,OUTER,.021))
    for k in (-1,1):
        for d,w,m in [(0,.131,TEAL),(.082,.026,GILT),(-.084,.017,GOLD)]:
            s.box(m,LOCAL,(k*(1.736+d),.019,3.5),(w,.009,6.489))
            s.box(m,LOCAL,(0,.022,3.5+k*(3.192+d)),(3.478,.009,w))
        for i in range(17):
            s.box(GILT,LOCAL,(k*1.733,.028,.61+.362*i),(.064,.008,.064),turn=45)
    loop(s,LOCAL,GOLD,(0,.036,3.8),OUTER,.032,steps=96)
    loop(s,LOCAL,GILT,(0,.029,3.8),1.553,.012,steps=96)
    for i in range(48):
        a=tau*i/48
        r=1.582 if i%4 else 1.61
        s.box(GILT if i%4 else GLASS,LOCAL,(r*sin(a),.032,3.8+r*cos(a)),
              (.023,.012,.051 if i%4 else .126),turn=i*360/48)
    # The clock in the abyss uses this wind rose as its moving dial.
    s=rose
    for r,m in [(1.386,GILT),(.673,GOLD)]:
        loop(s,LOCAL,m,(0,.027,3.8),r,.012,steps=64)
    for i in range(16):
        a = i*tau/16
        def point(t,d):
            return d*sin(t),.026,3.8+d*cos(t)
        for k in (-1,1):
            s.plank('Soft gold' if i%2 else GILT,LOCAL,point(a+.171*k,.684),
                    point(a,1.248 if i%2 else 1.019),.035,.01)
    s.box('Soft gold',LOCAL,(0,.025,3.8),(.65,.009,.65),turn=45)
    s.box(TEAL,LOCAL,(0,.032,3.8),(.483,.007,.483),turn=45)


def mobile(s,chains,roofs):
    # The moon and its chains stay inside the flight circle.
    centre = (0,3.466,3.8)
    crescent(s,centre,.981,56,'Moonstone')
    for x,y,r in [(.466,3.515,.345),(.113,3.176,.109),(.689,3.923,.096)]:
        star(s,LOCAL,(x,y,3.8),r,GLASS)
    loop(s,LOCAL,GOLD,centre,1.191,.021,axis=2,steps=72)
    loop(s,LOCAL,GILT,centre,1.119,.009,axis=2,steps=72)
    # Tiny calibrated ticks and suspended cut-glass prisms.
    for i in range(80):
        if not i%4:continue
        a=i*tau/80
        def mark(t,r):return (r*cos(t),3.466+r*sin(t),3.8)
        s.plank(GILT,LOCAL,mark(a,1.124),mark(a,1.185 if i%2==0 else 1.159),.012,.01,up=(0,0,1))
    for j in (-2,-1,0,1,2):
        x=.383*j
        y=3.466-(1.191**2-x*x)**.5
        end=y-.092-.084*abs(j)
        s.log(GOLD,LOCAL,(x,y,3.8),(x,end,3.8),.007,5,GOLD)
        egg(s,LOCAL,'Crystal glass',(x,end-.06,3.8),(.044,.091,.044),n=6,h=4)
        egg(s,LOCAL,GILT,(x,end+.009,3.8),(.025,.025,.025),n=6,h=3)
    for k in (-1,1):
        chains.log(GOLD,LOCAL,(.684*k,4.435,3.8),(.684*k,5.469,3.8),.015,6,GOLD)
    for i in range(20):
        a = i*tau/20
        star(s,LOCAL,(1.19*cos(a),3.466+1.19*sin(a),3.8),.072 if i%5 else .133)
    for k in (-1,1):
        s = roofs[k]
        for z in (1.96,3.95,5.94):
            x = 2.95*k
            s.log(GOLD,LOCAL,(x,3.266,z),(x,4.596,z),.017,6,GOLD)
            cylinder(s,LOCAL,(x,3.112,z),UP,.159,.386,'Opaline',n=12)
            for h in (2.967,3.254):loop(s,LOCAL,GILT,(x,h,z),.16,.009,steps=16)
            for h,r,d,m in [(3.37,.142,.05,TEAL),(3.407,.092,.03,GILT),(3.463,.051,.086,GOLD),
                            (2.857,.112,.055,TEAL),(2.819,.071,.029,GILT)]:
                cylinder(s,LOCAL,(x,h,z),UP,r,d,m,n=10)
            for h in (2.916,3.312):
                cylinder(s,LOCAL,(x,h,z),UP,.19,.068,GOLD,n=8)
            for j in range(4):
                cylinder(s,LOCAL,(x+.149*cos(j*pi/2),3.112,z+.149*sin(j*pi/2)),UP,.021,.392,NIGHT,n=6)
            star(s,LOCAL,(x,2.732,z),.122,LIT)


def flock():
    """Origami cranes face the direction of flight on one turning ring."""
    s = Shape()
    for j in range(9):
        a = j*tau/9
        r = 1.931+.134*cos(5*a)
        h = .319*sin(2*a)
        def at(u,v,w=0):
            return (r+w)*cos(a)+u*sin(a), h+v, (r+w)*sin(a)-u*cos(a)
        def fold(m,a,b,c):
            for u,v in ((a,b),(b,a)):
                s.tri(m,u,v,c,(0,0),(1,0),(0,1))
        nose,tail = at(.155,.018),at(-.153,.018)
        for k in (-1,1):
            shoulder = at(.012,.043,.114*k)
            heel = at(-.132,.028,.091*k)
            tip = at(-.265,.231+.116*sin(4*a),.423*k)
            elbow = at(.039,.124,.258*k)
            fold(PAPER,nose,shoulder,at(0,-.128))
            fold('Cream',shoulder,tail,at(0,-.128))
            fold('Ivory',nose,shoulder,elbow)
            fold('Snow face',shoulder,elbow,tip)
            fold('Ivory',tip,heel,shoulder)
            fold('Gilt',tail,at(-.394,.208),heel)
            fold('Cream',tail,heel,shoulder)
            nape = at(.264,.264,.021*k)
            fold('Snow face',at(.059,.026),nose,nape)
            fold('Ruby',at(.207,.25),nape,at(.373,.198))
        for i in range(3):
            star(s,LOCAL,at(-.42-i*.109,-.022+.051*cos(i+j),.047*sin(i)),.049-i*.01,GLASS)
    return s


def pocket_room():
    from moon_desk import desk, planets
    from moon_furnishings import drapery, reading_nook, tall_clock, telescope, sill_lights
    from moon_tree import tree
    room = Shape()
    lights=[]
    desk(room,lights)
    # Position the whole writing set and its lamp together at the back window.
    for part in room.parts.values():
        for v in part['v']: v[2]+=DEPTH-7
    lamps=[(x,y,z+DEPTH-7,*light) for x,y,z,*light in lights]
    roofs={1:Shape(),-1:Shape()}
    luna,chains,rose=Shape(),Shape(),Shape()
    walls = Shape()
    vault(walls,roofs)
    rug(walls,rose)
    mobile(luna,chains,roofs)
    reading_nook(room,lamps)
    telescope(room,lamps)
    tree(room,lamps)
    drapery(walls)
    sill_lights(room,lamps)
    movement=tall_clock(room,lamps)
    movement.update(planets())
    movement.update(roofEast=roofs[1],roofWest=roofs[-1],luna=luna,chains=chains,rose=rose)
    # Atlas lights in threshold coordinates, independent of exterior daylight.
    lamps += [(0,3.16,3.57,1,.694,.31,3.75,4.85),(0,2.17,7.43,.25,.66,1,3.18,4.31),
              (0,1.45,1.27,1,.57,.243,1.18,3.83),(0,4.31,1.94,.25,.677,1,1.58,3.89)]
    for k in (-1,1):
        for z in (1.96,5.94):
            lamps.append((2.66*k,2.538,z,1,.521,.226,2.48,3.27))
        lamps.append((3.262*k,2.31,3.95,.195,.56,1,1.46,3.11))
        lamps.append((1.456*k,2.309,-.411,1,.546,.215,1.62,2.83))
        lamps.append((1.349*k,.894,-.607,.21,.75,.97,.72,2.48))
    return dict(frame=draw_parts(doorframe()),library=draw_parts(walls),study=draw_parts(room),
                birds=draw_parts(flock()),pivot=[0,3.1,3.8],
                **{name:draw_parts(part) for name,part in movement.items()}), lamps
