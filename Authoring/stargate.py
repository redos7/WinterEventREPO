"""An eight-stop orrery and the miniature night railway behind its star door."""
from math import cos, sin, tau
from places import Shape, draw_parts
from owlpost import oval, turned, lantern, light, letter, GOLD, DARK, INK, PINE, LIT, RED

ICE,EMBER,PEARL='Polar blue','Planet vermilion','Moon enamel'
NAVY='Night enamel'
SNOW='Snow face'  # Painted porcelain keeps its colour under the vault lights.
LETTER=('Кузьма,\n\nПомнишь наш первый поезд из спичечных коробков? '
        'Теперь он обходит весь город за двенадцать секунд. Я зажгла в нашем доме свет. '
        'Когда поезд скрывается за ёлкой, в окошке виден твой маленький месяц.\n\nВаря')


def ring(s,f,centre,r,m,width,steps=48,flat=False):
    x,y,z=centre
    def point(i):
        a=tau*i/steps
        return (x+r*sin(a),y,z+r*cos(a)) if flat else (x+r*sin(a),y+r*cos(a),z)
    for i in range(steps):
        s.log(m,f,point(i),point(i+1),width,5,m)


def observatory(p,block,centre):
    # Faces the entrance. Local x points to the viewer's right, y up.
    # Both optics and the brass model use these tracks, bodies and phases.
    f=p.F
    lock=dict(centre=centre,wall=[4.44,-2.38,-20.78],size=[2,2.58,.18],travel=2.71,
              start=[0,2,5],target=[2,5,7])
    p.route['lock']['stars']=lock
    # An enamel dial masks the reading desk. The brass rim is deep enough
    # to read from the sides as the player walks round the mechanism.
    x,y,z=centre
    s=p.shape
    for m,r,start,end in [(INK,1.121,.102,.188),(GOLD,1.106,.076,.121),
                          (NAVY,1.081,.052,.074),('Starlit',1.033,.019,.055)]:
        s.log(m,f,(x+start,y,z),(x+end,y,z),r,56,m)
    for i in range(64):
        a=tau*i/64
        def index(r):return (x+.014,y+r*cos(a),z-r*sin(a))
        if i%8: s.log(GOLD,f,index(1.008),index(.957 if i%4==0 else .982),.006,4,GOLD)
    from celestial_details import egg, sun, observatory_trim
    hoops=Shape()
    planets=[]
    for n,(r,radius,paint) in enumerate([(.34,.077,ICE),(.604,.088,EMBER),(.88,.112,PEARL)]):
        ring(hoops,f,(0,0,0),r,'Orbit brass',.009)
        for i in range(8):
            a=i*tau/8
            oval(hoops,f,LIT if n==2 else GOLD,(r*sin(a),r*cos(a),0),(.022,.022,.022),sides=6)
        orb=Shape()
        egg(orb,f,paint if n!=2 else 'Glaze',(0,r,-.039),(radius,)*3,n=23,h=13)
        if n==1:
            for i in range(28):
                def point(j):
                    a=tau*j/28
                    return (.156*cos(a),r+.045*cos(a)+.029*sin(a),-.04+.134*sin(a))
                orb.log(LIT,f,point(i),point(i+1),.012,5,GOLD)
        if n==2:
            for x,y,b in [(-.039,.038,.03),(.039,.016,.017),(-.013,-.042,.024)]:
                egg(orb,f,'Moon shadow',(x,r+y,-.139),(b,b,.016),n=10,h=6)
        if n==0:
            for h in (-.025,.018):
                ring(orb,f,(0,r+h,-.039),.074,'Icicle',.006,18,True)
        planets.append(draw_parts(orb))
    # Four cardinal points and a double chevron marking the top.
    for i in range(8):
        a=tau*i/8
        def tick(t,w): return (t*sin(a)+w*cos(a),t*cos(a)-w*sin(a),0)
        for k in (-1,1):
            hoops.log(GOLD,f,tick(.939,.043*k),tick(1.015,0),.012,5,GOLD)
            if i==0:hoops.log(LIT,f,tick(1.006,.051*k),tick(1.082,0),.013,5,LIT)
    beacon=Shape()
    sun(beacon,f,(0,0,0),.139)
    # Glazed panel drops entirely below the floor. Its glyph repeats the
    # eight spokes on the brass model.
    door=Shape()
    door.box('Starlit',f,(0,0,0),(2,2.58,.18))
    for k in (-1,1):
        door.box(GOLD,f,(k*.929,0,-.098),(.033,2.536,.03))
        door.box(GOLD,f,(0,k*1.182,-.098),(1.86,.033,.03))
    for r in (.345,.667,.71):ring(door,f,(0,0,-.106),r,GOLD,.012)
    for i in range(8):
        a=i*tau/8
        def polar(angle,r):return (sin(angle)*r,cos(angle)*r,-.123)
        for k in (-1,1):
            door.log(ICE,f,polar(a,.61 if i%2==0 else .468),polar(a+.3927*k,.167),.017,5,ICE)
        oval(door,f,LIT,polar(a,.69),(.035,)*3,sides=6)
    oval(door,f,LIT,(0,0,-.11),(.097,)*3)
    observatory_trim(s,f,hoops,door,centre)
    p.route.update(beacon=draw_parts(beacon),hoops=draw_parts(hoops),planets=planets,starPanel=draw_parts(door))
    railway(p,block)


def train(f,engine):
    s=Shape()
    s.box(INK,f,(0,.086,0),(.248,.063,.571))
    for side in (-1,1):
        for z in (-.18,0,.18):
            s.log(RED,f,(side*.073,.067,z),(side*.141,.067,z),.069,10,GOLD)
        s.box(GOLD,f,(side*.143,.069,0),(.011,.018,.392))
    if engine:
        s.log(PINE,f,(0,.224,-.054),(0,.224,.253),.122,12,INK)
        for z in (.017,.178,.25):s.log(GOLD,f,(0,.224,z),(0,.224,z+.026),.128,12,GOLD)
        s.log(LIT,f,(0,.228,.275),(0,.228,.292),.058,10,LIT)
        s.box(RED,f,(0,.241,-.169),(.241,.27,.2))
        for side in (-1,1):
            s.box(LIT,f,(side*.124,.292,-.17),(.012,.093,.104))
        s.box(INK,f,(0,.391,-.17),(.31,.052,.254))
        s.log(INK,f,(0,.309,.133),(0,.46,.133),.048,8,GOLD)
        s.log(GOLD,f,(0,.432,.133),(0,.473,.133),.067,8,INK)
        oval(s,f,GOLD,(0,.35,-.005),(.043,.052,.044))
    else:
        s.box(RED,f,(0,.214,0),(.241,.218,.518))
        for k in (-1,1):
            for i in range(4):s.box(LIT,f,(k*.122,.245,-.184+i*.123),(.012,.086,.079))
            s.box(GOLD,f,(k*.123,.159,0),(.014,.026,.499))
        s.box(PINE,f,(0,.335,0),(.287,.07,.561),top=SNOW)
    from celestial_details import miniature_train
    miniature_train(s,f,engine)
    return draw_parts(s)


def railway(p,block):
    s,f=p.shape,p.F
    # A short throat separates the hidden station from the planet room.
    from celestial_details import tiny_house,rail_trim,egg
    from midnight import fir
    x,z=4.44,-16.52
    for label,at,size in [
        ('sill',(x,-3.766,-20.18),(2,.232,1.4)),
        ('lintel',(x,-.97,-20.18),(2,.26,1.4)),
        ('railway floor',(x,-3.77,z),(6.36,.24,5.92)),
        ('railway vault',(x,-.955,z),(6.68,.29,6.32)),
        ('railway end',(x,-2.38,-13.46),(6.76,2.58,.2))]:
        block(p,label,'Starlit' if label in ('railway end','railway vault') else NAVY,at,size)
    for k in (-1,1):
        block(p,'throat',PINE,(x+k*1.1,-2.38,-20.08),(.2,2.58,1.2))
        block(p,'return',DARK,(x+k*2.14,-2.38,-19.58),(2.28,2.58,.2))
        if k>0:
            block(p,'railway wall',PINE,(x+k*3.28,-2.38,z),(.2,2.58,5.92))
        else:
            for side in (-1,1):
                block(p,'railway wall',PINE,(1.16,-2.38,z+side*2.04),(.2,2.58,1.84))
        for d in (-21,-19.395):
            s.box(GOLD,f,(x+k*1.035,-2.37,d),(.133,2.6,.146))
            lantern(p,(x+k*1.134,-2.081,d+(.15 if d>-20 else -.15)))
        for i in range(5):
            if k<0 and i==2:continue
            zz=z-2.59+i*1.279
            s.box(DARK,f,(x+k*3.106,-2.39,zz),(.164,2.53,.159))
            s.plank(GOLD,f,(x+k*3.013,-1.848,zz),(x+k*2.333,-1.175,zz),.086,.065)
            s.box(DARK,f,(x,-1.172,zz),(6.3,.15,.14))
            if i%2==0: lantern(p,(x+k*2.94,-2.095,zz))
        for h in (-1.431,-3.294):
            if k<0:
                for side in (-1,1):
                    s.box(GOLD,f,(x+k*3.161,h,z+side*2.04),(.046,.067,1.79))
            else:s.box(GOLD,f,(x+k*3.161,h,z),(.046,.067,5.82))
        for i in range(4):
            if k<0 and i in (1,2):continue
            d=z-1.926+i*1.279
            s.box(NAVY,f,(x+k*3.151,-2.343,d),(.063,1.523,.852))
            for offset in (-.41,.41):
                s.box(GOLD,f,(x+k*3.107,-2.343,d+offset),(.03,1.52,.031))
            for j in range(11):
                oval(s,f,LIT,(x+k*3.113,-2.242+.497*cos(j*1.191+i),d+.329*sin(j*3.67)),(.014,.023,.019),sides=5)
        light(p,(x+k*1.93,-1.93,z-.98),1.81,3.97)
        p.lamps[-1]['colour']=[.49,.74,1]
    for i in range(22):
        s.box(DARK if i%3==0 else 'Chestnut',f,(x,-3.647,z-2.96+(i+.5)*5.92/22),(6.36,.019,5.92/22-.011))
    # Finely stepped perimeter colliders leave walkable aisles on all four sides.
    for width,depth in [(3.28,1.72),(2.75,2.75),(1.72,3.28)]:
        p.solid('railway table',(x,-3.155,z),(width,.99,depth))
    for h,r,m in [(0,1.52,INK),(.119,1.56,GOLD),(.165,1.525,PINE),(.639,1.61,GOLD),(.689,1.669,DARK),(.736,1.646,'Down')]:
        s.log(m,f,(x,-3.65+h,z),(x,-3.65+h+(.49 if h==.165 else .129 if h==0 else .061),z),r,44,m)
    y=-2.835
    for r in (1.277,1.463):ring(s,f,(x,y+.02,z),r,GOLD,.016,76,True)
    for i in range(58):
        a=tau*i/58
        s.box(DARK,f,(x+1.37*sin(a),y,z+1.37*cos(a)),(.072,.042,.322),turn=360*i/58)
    # A painted golden frieze on the skirt, with a stud in every lozenge.
    for i in range(26):
        a=tau*i/26
        def band(u,h):return (x+1.528*sin(a+u),-3.248+h,z+1.528*cos(a+u))
        for k in (-1,1):
            for j in (-1,1):s.log(GOLD,f,band(0,k*.139),band(j*.104,0),.011,4,GOLD)
        oval(s,f,ICE if i%2 else LIT,band(0,0),(.033,.04,.033),sides=6)
    # The little village has snowy gables, amber windows and a paper moon.
    for dx,dz,w,h,m in [(-.52,-.29,.449,.47,RED),(.27,-.231,.549,.363,PINE),(-.087,.328,.522,.738,'Post blue')]:
        a,b=x+dx,z+dz
        tiny_house(s,f,a,y,b,w,h)
        s.box({'Sealing wax':'Rose siding',PINE:'Spruce siding','Post blue':'Blue siding'}[m],f,(a,y+h/2,b),(w,h,.449))
        for k in (-1,1):
            s.plank(SNOW,f,(a,y+h+.204,b),(a+w*.626*k,y+h-.013,b),.591,.074)
            for j in range(2):
                s.box(LIT,f,(a+k*.121,y+h*.624,b+(.227 if j else -.227)),(.101,.143,.019))
                s.box(GOLD,f,(a+k*.121,y+h*.624,b+(.241 if j else -.241)),(.018,.143,.012))
            s.box(LIT,f,(a+k*(w*.5+.009),y+h*.6,b),(.02,.127,.103))
        # Gilt lintels, roof edges and a tiny crescent in the station attic.
        for k in (-1,1):
            s.box(GOLD,f,(a+k*(w*.5-.009),y+h*.5,b),(.024,h,.466))
            s.box(GOLD,f,(a,y+h-.046,b+.23*k),(w,.033,.023))
            s.box(INK,f,(a,y+h*.624,b+.249*k),(.351,.011,.009))
        if h>.7:
            oval(s,f,LIT,(a,y+h+.065,b-.232),(.068,.068,.014))
            oval(s,f,NAVY,(a+.028,y+h+.076,b-.242),(.053,.055,.014))
        s.box(DARK,f,(a,y+.108,b-.229),(.089,.224,.034))
        s.box(DARK,f,(a-.107,y+h+.162,b+.122),(.088,.307,.084),top=SNOW)
        for j in range(2):
            s.box(m,f,(a,y+h+.043+j*.081,b),(w*(.68-.4*j),.083,.441))
    for i,(a,b) in enumerate([(-.94,.07),(-.6,.549),(.592,.531),(.901,.03),(.198,-.816),(-.79,-.49),(-.307,.855)]):
        height=.46+.419*(.5+.5*sin(i*3.85))
        fir(s,f,x+a,y-.028,z+b,height)
        egg(s,f,LIT,(x+a,y+height-.039,z+b),(.026,.046,.026),n=7,h=4)
    rail_trim(s,f,x,y,z)
    for i in range(18):
        a=i*tau/18
        width=.087 if i%3 else .149
        h=.145+.18*(1+sin(a*3))
        ox,oz=x+2.174*sin(a),z+2.174*cos(a)
        s.log(GOLD,f,(ox,-1.1,oz),(ox,-1.1-h,oz),.008,5,GOLD)
        oval(s,f,LIT,(ox,-1.1-h,oz),(width*.45,width*.687,width*.45),sides=6)
    # Snowbanks hug the houses. A run of stepping stones leads to the platform.
    for i in range(11):
        a=i*tau/11
        egg(s,f,'Fresh snow',(x+1.023*sin(a),y-.023,z+1.023*cos(a)),(.172,.092+.051*cos(a*3),.179),n=11,h=6)
    for i in range(6):
        s.box('Slate tile',f,(x-.511+.254*i/6,y-.002,z-.595-.091*i),(.106,.025,.066),turn=-17)
    # The back scene, a clock dial over a snowy horizon.
    ring(s,f,(x,-2.07,-13.592),.806,GOLD,.024)
    for i in range(12):
        a=tau*i/12
        oval(s,f,LIT,(x+.69*sin(a),-2.07+.69*cos(a),-13.638),(.043,.052,.034))
    oval(s,f,'Moon enamel',(x,-2.07,-13.625),(.469,.469,.067),sides=15)
    oval(s,f,NAVY,(x+.178,-1.998,-13.693),(.411,.411,.056),sides=14)
    for k in (-1,1):
        for i in range(13):
            dx=k*(.988+i*.162)
            oval(s,f,LIT,(x+dx,-1.93+.561*sin(i*8.1+k),-13.61),(.023,.023,.02),sides=5)
    light(p,(x,-1.712,z-.742),1.87,3.171)
    light(p,(x,-1.793,-19.74),1.262,3.397)
    block(p,'letter shelf',DARK,(x+2.779,-3.22,z),(.69,.86,1.612))
    letter(p,(x+2.673,-2.786,z),LETTER)
    p.notes[-1]['along']=[1,0,0]
    lantern(p,(x+2.839,-2.61,z+.51))
    from moon_line import moon_line
    moon_line(p,block,x,y,z)
    p.route.update(railCentre=[x,y+.041,z],engine=train(f,True),coach=train(f,False))
