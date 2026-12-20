"""The astronomer's writing desk and raised atlas in the Moon Door library."""
from math import sin, cos, pi, tau
from places import Shape, add
from routes import WorldFrame
from owlpost import DARK, GOLD, LIT, PAPER, turned
from winter_details import egg, tube, cylinder, loop

F = WorldFrame((0,0), 0)
GILT, MINT, NAVY = 'Gilt', 'Mint glass', 'Night enamel'
UP = (0,1,0)
TOP = .866


def lathe(s, base, profile, sides=12):
    turned(s,F,base,[(h,r,r,0,0) for h,r,m in profile],sides,lambda i,j: profile[j][2])


def joinery(s):
    # Carved collars, tapered stems and little brass shoes on the four legs.
    for side in (-1,1):
        for z in (6.023,6.617):
            lathe(s,(1.058*side,0,z),[
                (.016,0,GOLD),(.016,.076,GOLD),(.058,.084,DARK),(.096,.063,GOLD),
                (.118,.068,'Chestnut'),(.177,.042,DARK),(.356,.061,GOLD),(.38,.082,DARK),
                (.423,.064,'Chestnut'),(.486,.119,DARK),(.547,.104,GOLD),(.572,.117,DARK),
                (.612,.108,None)])
        s.box(DARK,F,(1.058*side,.157,6.32),(.069,.069,.601))
        s.box(GOLD,F,(1.058*side,.166,6.32),(.072,.011,.492))
    s.box(DARK,F,(0,.687,6.32),(2.401,.202,.721))
    for x in (-.785,0,.785):
        s.box('Chestnut',F,(x,.683,5.953),(.763,.18,.049))
        s.box(GOLD,F,(x,.683,5.926),(.724,.149,.014))
        s.box(DARK,F,(x,.683,5.917),(.701,.128,.012))
        for k in (-1,1):
            u = x+k*.115
            cylinder(s,F,(u,.699,5.902),(0,0,1),.031,.054,GILT,n=9)
            for t in (-1,1):
                s.log(GOLD,F,(x+k*.194,.681,5.906),(x+k*.306,.681+t*.042,5.906),.008,5,GOLD)
        tube(s,F,GILT,[(x+.115*cos(i*pi/10),.693-.063*sin(i*pi/10),5.868) for i in range(11)],.012,6)
    # Successive chamfered profiles form the roll and gilded lip of the top.
    def outline(y,w,d):
        return [(x,y,6.32+z) for x,z in [(-w+.087,-d),(-w,-d+.087),(-w,d-.087),
                (-w+.087,d),(w-.087,d),(w,d-.087),(w,-d+.087),(w-.087,-d)]]
    rim = outline(.78,1.218,.381)
    for i in range(8):
        s.tri(DARK,(0,.78,6.32),rim[i],rim[i-1],(0,0),(1,0),(.5,1))
    for h,w,d,m in [(.811,1.262,.426,'Chestnut'),(.838,1.277,.446,GOLD),(TOP,1.251,.424,DARK),
                    (TOP,1.186,.359,'Chestnut'),(TOP,1.174,.347,GILT)]:
        lip = outline(h,w,d)
        for i in range(8):
            s.quad(m,rim[i-1],rim[i],lip[i],lip[i-1])
        rim = lip
    for i in range(8):
        s.tri('Forest cloth',(0,TOP,6.32),rim[i-1],rim[i],(0,0),(1,0),(.5,1))


def atlas(s):
    # Along the reading slope, normal to the paper, and across the spine.
    along, normal = (0,.6,.8),(0,.8,-.6)
    def book(x,v,h=0):
        return x,.904+.6*v+.8*h,6.047+.8*v-.6*h
    def page(x,v,lift=0):
        # A steep crease in the middle, then a gently arched block of leaves.
        return book(x,v,.091-.054*(1-abs(x)/.543)**7+.017*sin(pi*abs(x)/.543)+lift)
    for k in (-1,1):
        s.plank(DARK,F,(k*.352,TOP,6.526),book(k*.352,.592,-.025),.076,.087,up=(0,0,1))
    for h,w,d,m in [(-.026,1.146,.716,'Wine velvet'),(-.004,1.131,.702,GOLD)]:
        s.box(m,F,book(0,.349,h),(w,.023,d),turn=((1,0,0),normal,along))
    widths = (0,.026,.072,.134,.24,.356,.469,.543)
    for k in (-1,1):
        for i in range(len(widths)-1):
            a,b = sorted((k*widths[i],k*widths[i+1]))
            s.quad(PAPER,page(a,.019),page(a,.681),page(b,.681),page(b,.019))
            for end in (-1,1):
                v = .35+end*.331
                x,u = (a,b) if end==1 else (b,a)
                s.quad('Cream',book(x,v),book(u,v),page(u,v),page(x,v))
                for d in (.023,.052):
                    s.quad('Soft gold',book(x,v+end*.002,d),book(u,v+end*.002,d),
                           book(u,v+end*.002,d+.005),book(x,v+end*.002,d+.005))
            # The dark blue printed fields follow the curvature of the pages.
            if i>0:
                a,b = max(-.513,a),min(.513,b)
                s.quad('Uranography',page(a,.061,.002),page(a,.639,.002),page(b,.639,.002),page(b,.061,.002))
        x = k*.543
        a,b = (.019,.681) if k<0 else (.681,.019)
        s.quad(PAPER,book(x,a),book(x,b),page(x,b),page(x,a))
        for v in (.081,.619):
            tube(s,F,GILT,[page(k*u,v,.006) for u in (.057,.106,.21,.358,.492)],.006,5)
            for x in (.065,.489):
                cylinder(s,F,page(k*x,v,.008),normal,.019,.013,GOLD,MINT,8)
        for x in (.064,.489):
            s.log(GILT,F,page(k*x,.081,.006),page(k*x,.619,.006),.006,5,GILT)
        for side in (-1,1):
            v=.35+side*.239
            for j in range(4):
                u=.143+j*.087
                a=page(k*u,v,.007)
                s.log('Soft gold',F,a,page(k*(u+.061),v,.007),.0035,4,GILT)
                egg(s,F,GILT,page(k*(u-.013),v,.008),(.006,)*3,n=5,h=3)
    # Seven jewel studs mark the Plough. A second chart lifts off the right leaf.
    plough = [(-.443,.526),(-.367,.503),(-.312,.435),(-.251,.402),
              (-.12,.427),(-.14,.289),(-.255,.288)]
    for i,(x,y) in enumerate(plough):
        if i:
            s.log(GILT,F,page(*plough[i-1],.017),page(x,y,.017),.006,5,GILT)
        egg(s,F,MINT if i%2 else LIT,page(x,y,.022),(.021,)*3,n=8,h=4)
    s.log(GILT,F,page(*plough[-1],.017),page(*plough[3],.017),.006,5,GILT)
    for i in range(14):
        x,y = -.273+.154*sin(i*3.54),.344+.215*cos(i*5.3)
        cylinder(s,F,page(x,y,.008),normal,.007+.003*(i%2),.007,'Moon enamel',n=6)
    sun = page(.271,.351,.145)
    s.log(GOLD,F,page(.271,.351),sun,.013,8,GOLD)
    egg(s,F,LIT,sun,(.059,)*3,n=13,h=8)
    for i,r in enumerate((.105,.178)):
        def orbit(t):
            return add(sun,(r*cos(t),r*sin(t)*(.9-.6*i),r*sin(t)*(.436+.518*i)))
        tube(s,F,GILT,[orbit(j*tau/32) for j in range(32)],.006,5,True)
    # A pair of silk markers drape over the edge at different lengths.
    for x,y,m in [(-.133,.746,'Ribbon'),(-.066,.783,'Post blue')]:
        path = [page(x,.027,-.011),(x,.892,5.901),(x,.841,5.863),(x,y,5.862)]
        for a,b in zip(path,path[1:]):
            s.plank(m,F,a,b,.051,.009,up=(0,1,-1))
        s.box(GILT,F,(x,y+.011,5.858),(.054,.017,.006))


def bankers_lamp(s, lamps):
    x,z = .884,6.433
    lathe(s,(x,TOP,z),[
        (0,.167,NAVY),(.028,.167,GOLD),(.047,.156,'Patina'),(.078,.094,GOLD),
        (.086,.095,GOLD),(.113,.046,NAVY),(.154,.037,GOLD),(.163,.052,GOLD),
        (.187,.052,GOLD),(.198,.024,GOLD),(.31,.019,GOLD),(.345,.047,'Patina'),
        (.365,.043,GOLD),(.396,0,None)],16)
    # Green glass barrel, lit underneath, caught between brass pivots.
    def arc(k,t):
        return x+k*.22,1.382+.132*cos(t),z+.158*sin(t)
    for i in range(16):
        a,b = (i-8)*pi/16,(i-7)*pi/16
        s.quad('Spring enamel',arc(-1,a),arc(-1,b),arc(1,b),arc(1,a))
        for k in (-1,1):
            u,v = (a,b) if k>0 else (b,a)
            s.tri('Fir tip',(x+k*.22,1.382,z),arc(k,u),arc(k,v),(0,0),(1,0),(1,1))
    s.quad(LIT,arc(-1,-pi/2),arc(1,-pi/2),arc(1,pi/2),arc(-1,pi/2))
    cylinder(s,F,(x,1.38,z-.022),(1,0,0),.055,.323,LIT,n=10)
    for k in (-1,1):
        tube(s,F,GOLD,[arc(k,i*pi/16) for i in range(-8,9)],.012,6)
        s.log(GILT,F,arc(-1,k*pi/2),arc(1,k*pi/2),.014,7,GILT)
        tube(s,F,GOLD,[(x,1.188,z),(x+k*.11,1.184,z),(x+k*.216,1.224,z),
                         (x+k*.259,1.313,z),(x+k*.259,1.432,z)],.019,8)
        cylinder(s,F,(x+k*.246,1.432,z),(1,0,0),.039,.087,GOLD,GILT,10)
    s.log(GOLD,F,(x+.186,1.391,z-.092),(x+.186,1.161,z-.092),.006,5,GOLD)
    egg(s,F,GILT,(x+.186,1.143,z-.092),(.019,.032,.019),n=7,h=4)
    lamps.append((x-.11,1.295,z-.177,1,.565,.206,1.71,1.71))


def quill(s):
    x,z = .758,6.051
    lathe(s,(x,TOP,z),[
        (0,.097,GOLD),(.018,.097,'Moon shadow'),(.053,.105,'Moon shadow'),
        (.119,.095,GOLD),(.141,.056,NAVY),(.169,.056,GOLD),(.176,.072,GOLD),
        (.19,.072,GOLD),(.19,.044,'Owl pupil'),(.181,0,None)],12)
    loop(s,F,GOLD,(x,TOP+.038,z),.104,.006,steps=12)
    # A bowed shaft with separate notches cut into each side of the vane.
    def point(t,d=0):
        return x+.232*t+.116*t*t-.75*d,1.037+.517*t+.599*d,z-.024*t+.368*abs(d)
    tube(s,F,GILT,[point(i/14) for i in range(15)],.009,6)
    for k in (-1,1):
        for i in range(12):
            def fringe(j,notch):
                t = (j+4)/16
                width = sin(j*pi/12)*(.075 if k<0 else .061)
                return point(t+.042*sin(j*pi/12),k*width*notch)
            a,b = point((i+4)/16),point((i+5)/16)
            u,v = fringe(i,1),fringe(i+1,.46 if i in (3,6,7) else .93)
            fold = [a,u,v,b]
            if i==0: fold.pop(0)
            if i==11: fold.pop()
            for _ in range(2):
                m = 'Moon snow' if k>0 else 'Ivory'
                if len(fold)==4: s.quad(m,*fold)
                else: s.tri(m,*fold,(0,0),(1,0),(1,1))
                fold.reverse()


def volumes(s):
    # Bookcloth, rounded spines and raised bands follow each volume's skew.
    y = TOP
    for w,d,h,angle,m in [(.506,.438,.106,9,'Ribbon'),(.465,.417,.081,-6,'Plum'),
                      (.512,.39,.099,4,'Post green')]:
        a = angle*pi/180
        def at(u,v,q):
            return -.913+u*cos(a)+q*sin(a),y+v,6.327+q*cos(a)-u*sin(a)
        for v in (.008,h-.008):
            s.box(m,F,at(0,v,0),(w,.016,d),turn=angle)
        s.box(PAPER,F,at(0,h/2,0),(w-.026,h-.026,d-.025),turn=angle)
        s.log(m,F,at(-w/2,h/2,-d/2),at(w/2,h/2,-d/2),h/2,10,m)
        for k in (-1,1):
            for band in (.327,.411):
                u = k*band*w
                s.log(GILT,F,at(u-.006,h/2,-d/2),at(u+.006,h/2,-d/2),.536*h,10,GILT)
        y += h
    # Foil embossing under the reader's spectacles.
    for k in (-1,1):
        for j in (-1,1):
            p=at(.229*k,.003,.169*j)
            for q in [at(.164*k,.003,.169*j),at(.229*k,.003,.115*j)]:
                s.log(GILT,F,p,q,.005,5,GILT)
        s.log(GOLD,F,at(.217*k,.003,.163),at(.217*k,.003,-.163),.003,5,GILT)
    # The reader's round spectacles rest open across the last volume.
    for k in (-1,1):
        loop(s,F,GOLD,(-.913+.082*k,y+.014,6.287),.067,.007,steps=22)
        tube(s,F,GOLD,[(-.913+.149*k,y+.014,6.286),(-.913+.178*k,y+.016,6.311),
                       (-.913+.131*k,y+.011,6.458),(-.913+.095*k,y+.012,6.469)],.006,5)
    s.log(GILT,F,(-.932,y+.014,6.287),(-.894,y+.014,6.287),.007,5,GILT)


def desk(s, lamps):
    joinery(s)
    atlas(s)
    bankers_lamp(s, lamps)
    quill(s)
    volumes(s)


def planets():
    # Each planet starts on its ring's positive x axis. The two pivots
    # coincide with the sun, so spinning the tilted rings gives true orbits.
    red,blue=Shape(),Shape()
    egg(red,F,'Planet vermilion',(.105,0,0),(.026,)*3,n=12,h=8)
    egg(blue,F,'Polar blue',(.178,0,0),(.035,)*3,n=12,h=8)
    return dict(vermilion=red,azure=blue)
