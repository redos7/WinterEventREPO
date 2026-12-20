"""Furnishings made in the same metre scale and local frame as the moon door."""
from math import cos, sin, pi, tau
from places import Shape, add, mul, norm
from owlpost import turned
from winter_details import cylinder, egg, loop, tube, bow
from pocket_room import Panel, LOCAL, UP, DARK, GOLD, TEAL, GILT, NIGHT, MOON, GLASS, LIT, star


def lathe(s,f,at,profile,material,n=16):
    turned(s,f,at,[(y,r,r,0,0) for y,r in profile],n,material)


def cushion(s,f,at,size,material):
    """Plump square cushion, with a piped seam around its top edge."""
    x,y,z=size
    def arc(i):
        def corner(t): return (1 if t>0 else -1)*abs(t)**.42
        a=tau*i/16
        return corner(cos(a)),corner(sin(a))
    def ring(v,k):
        return [add(at,(x*u*k,y*v,z*w*k)) for u,w in map(arc,range(16))]
    profile=[(-1,.73),(-.7,.95),(0,1),(.66,.95),(.93,.80),(1,.46)]
    rings=[ring(*pair) for pair in profile]
    for a,b in zip(rings,rings[1:]):
        for i in range(16):
            s.quad(material,*[f.p(v) for v in (a[i-1],b[i-1],b[i],a[i])])
    for r,k in ((rings[-1],-1),(rings[0],1)):
        for i in range(16):
            s.tri(material,f.p(add(at,(0,-k*y,0))),f.p(r[i]),f.p(r[(i+k)%16]),(0,0),(1,0),(0,1))
    tube(s,f,'Honey silk',rings[3],.009,5,True)


def reading_nook(s,lamps):
    f=Panel((2.92,4.01),90)
    cloth='Peacock velvet'
    # Carved feet and seat rail. The curved back cradles a quilted cushion.
    for side in (-1,1):
        for d in (-.29,.28):
            lathe(s,f,(side*.432,.015,d),[(0,.039),(.033,.056),(.1,.037),(.18,.064),(.216,.061)],DARK,8)
            cylinder(s,f,(side*.432,.06,d),UP,.052,.026,GOLD,n=8)
    s.box(DARK,f,(0,.238,0),(1.036,.144,.79))
    s.box(GOLD,f,(0,.26,.397),(.99,.018,.016))
    cushion(s,f,(0,.388,.074),(.49,.123,.40),cloth)
    def back(u,v):
        return (.57*u,.256+v*(1.049+.225*cos(1.8*u)), -.362+.151*u*u-.086*v)
    def front(u,v):
        return add(back(u,v),(0,0,.127+.021*sin(4*pi*v)*cos(3*pi*u)))
    for i in range(16):
        a,b=i/8-1,(i+1)/8-1
        for j in range(12):
            c,d=j/12,(j+1)/12
            s.quad(cloth,*[f.p(p) for p in (front(a,c),front(b,c),front(b,d),front(a,d))])
        s.quad(DARK,*[f.p(p) for p in (back(b,0),back(a,0),back(a,1),back(b,1))])
        s.quad(cloth,*[f.p(p) for p in (front(a,1),front(b,1),back(b,1),back(a,1))])
    tube(s,f,GOLD,[add(front(i/8-1,1),(0,.007,-.045)) for i in range(17)],.044,8)
    tube(s,f,'Honey silk',[front(i/8-1,.973) for i in range(17)],.012,5)
    for row in range(3):
        for col in range(5-row%2):
            u=(col-2+.5*(row%2))*.356
            egg(s,f,GILT,front(u,.428+row*.176),(.022,.022,.019),n=7,h=4)
    for k in (-1,1):
        s.quad(cloth,*[f.p(p) for p in (back(k,0),front(k,0),front(k,1),back(k,1))])
        egg(s,f,cloth,(.507*k,1.01,-.095),(.102,.359,.183),-3*k,n=14,h=9)
        s.box(cloth,f,(.5*k,.445,.068),(.165,.442,.68))
        egg(s,f,cloth,(.508*k,.665,.067),(.124,.107,.427),n=16,h=8)
        cylinder(s,f,(.507*k,.637,.41),(0,0,1),.113,.141,cloth,GOLD,14)
        egg(s,f,cloth,(.507*k,.638,.486),(.092,.092,.029))
        for y in (.373,.46,.547):
            egg(s,f,GOLD,(.503*k,y,.42),(.017,.017,.019),n=6,h=4)
    # A textured red throw spilling over the left arm, with woven bands and tassels.
    path=[(-.241,.513),(-.344,.524),(-.375,.706),(-.423,.772),(-.513,.795),
          (-.591,.765),(-.651,.681),(-.648,.423),(-.645,.398),(-.661,.344),
          (-.665,.322),(-.669,.222)]
    def throw(i,j):
        x,y=path[i]
        return f.p((x+.012*sin(j*1.91),y+.011*cos(j*2.1),-.044+j*.041))
    for i in range(1,len(path)):
        for j in range(10):
            q=[throw(i-1,j),throw(i-1,j+1),throw(i,j+1),throw(i,j)]
            s.quad('Honey silk' if i in (8,10) or j==1 else 'Wine velvet',*q[::-1])
    for j in range(11):
        p=throw(-1,j)
        s.log('Cream',LOCAL,p,add(p,(.01,-.065-.012*sin(j),.003)),.01,5,'Cream')
    egg(s,f,'Marigold',(.081,.726,-.014),(.297,.246,.12),-13,n=16,h=10)
    star(s,f,(.089,.741,.107),.149,'Cream')

    # Warm pleated lamp with brass pull chain, to the right of the chair.
    p=(3.135,.015,4.77)
    lathe(s,LOCAL,p,[(0,.186),(.04,.207),(.084,.11),(.115,.091),(.185,.025),(1.467,.023),
                     (1.592,.089),(1.681,.027),(2.111,.022),(2.16,0)],GOLD)
    lathe(s,LOCAL,p,[(1.485,.303),(1.514,.30),(1.92,.168),(1.941,.161)],
          lambda i,j:GOLD if j!=1 else ('Opaline' if i%2 else 'Honey glass'),32)
    for h,r in ((1.486,.304),(1.936,.162)):
        loop(s,LOCAL,GILT,add(p,(0,h,0)),r,.011)
    s.log(GOLD,LOCAL,add(p,(0,1.61,-.184)),add(p,(0,1.283,-.184)),.006,5,GOLD)
    egg(s,LOCAL,'Ruby',add(p,(0,1.27,-.184)),(.022,.039,.022))
    lamps.append((2.99,1.47,4.706,1,.58,.23,1.43,2.45))

    # A pedestal table with cocoa, a peppermint stick and a pair of pocket editions.
    f=Panel((2.568,3.073),74)
    lathe(s,f,(0,.015,0),[(0,.212),(.046,.223),(.097,.091),(.13,.112),(.19,.063),
                           (.457,.045),(.521,.132),(.581,.296),(.635,.306),(.635,0)],DARK,20)
    for y,r in ((.107,.132),(.229,.069),(.608,.304)):
        cylinder(s,f,(0,y,0),UP,r,.023,GOLD,n=20)
    for i,m in enumerate(('Plum',TEAL)):
        y=.651+.062*i
        s.box(m,f,(-.107,y+.03,-.017),(.193,.059,.276),turn=i*9)
        s.box('Vellum',f,(-.107,y+.03,-.017),(.197,.039,.267),turn=i*9)
        cover=Panel(f.p((-.107,0,-.017))[::2],74-i*9)
        s.box(m,cover,(.091,y+.03,0),(.022,.058,.276))
        for z in (-.114,-.085,.085,.114):
            s.box(GOLD,cover,(.093,y+.03,z),(.021,.061,.008))
        for k in (-1,1):
            s.box(GOLD,cover,(k*.073,y+.060,0),(.005,.002,.242))
            s.box(GOLD,cover,(0,y+.060,k*.12),(.146,.002,.005))
        for width,angle,ink,h in [(.068,45,GILT,.061),(.055,45,m,.063),(.023,0,GOLD,.065)]:
            s.box(ink,cover,(0,y+h,0),(width,.002,width),turn=angle)
    lathe(s,f,(.117,.65,.056),[(0,.092),(.024,.114),(.025,.064),(.061,.06),(.145,.078),
                                (.158,.079),(.158,.068),(.13,.067),(.13,0)],
          lambda i,j:['Glaze','Glaze',GOLD,'Cranberry',GILT,'Glaze','Glaze','Cocoa'][j])
    for y,r in ((.724,.063),(.780,.075)):
        loop(s,f,GILT,(.117,y,.056),r,.003,steps=16)
    for i in range(12):
        a=i*tau/12
        s.box('Glaze',f,(.117+.069*sin(a),.752,.056+.069*cos(a)),(.016,.016,.003),
              turn=((.707*cos(a),.707,-.707*sin(a)),(-.707*cos(a),.707,.707*sin(a)),(sin(a),0,cos(a))))
    tube(s,f,'Glaze',[(.186+.062*sin(i*pi/10),.744+.047*cos(i*pi/10),.056)
                      for i in range(11)],.013,6)
    for j in range(7):
        cylinder(s,f,(.103-.006*j,.792+.019*j,.027),(-.30,.954,0),.009,.02,
                 'Cream' if j%2 else 'Cranberry',n=7)
    for i in range(3):
        egg(s,f,'Glaze',(.125+.026*cos(i*2.1),.786,.07+.026*sin(i*2.1)),(.017,.014,.016),n=7,h=5)


def telescope(s,lamps):
    # The western floor follows the snow bank. Each foot meets its own plank.
    top=(-2.901,1.029,3.55)
    for i in range(3):
        a=i*tau/3+.2
        x,z=top[0]+.535*cos(a),top[2]+.535*sin(a)
        foot=(x,.014+.063*(-x-7*6/22),z)
        axis=norm([b-a for a,b in zip(foot,top)])
        s.log(DARK,LOCAL,foot,top,.048,8,DARK)
        for d in (.056,.314,.849):
            cylinder(s,LOCAL,add(foot,mul(axis,d)),axis,.059,.045,GILT,n=8)
        s.log(GOLD,LOCAL,add(foot,mul(axis,.303)),(-2.901,.509,3.55),.013,6,GOLD)
    cylinder(s,LOCAL,top,UP,.148,.091,GOLD,n=16)
    cylinder(s,LOCAL,add(top,(0,.094,0)),UP,.066,.164,TEAL,n=12)
    centre=add(top,(0,.249,0))
    axis=norm((-.81,.55,.414))
    def part(t,r,d,m,cap=None):
        cylinder(s,LOCAL,add(centre,mul(axis,t)),axis,r,d,m,cap,20)
    for k in (-1,1):
        edge=add(centre,(k*.074,0,k*.151))
        s.log(GOLD,LOCAL,add(top,(.05*k,0,.096*k)),edge,.035,9,GOLD)
        cylinder(s,LOCAL,edge,(.45,0,.893),.08,.043,GILT,NIGHT,14)
    # Stepped brass drawtube, enamel barrel, objective and finder.
    for row in [(-.604,.055,.178,GOLD),(-.711,.079,.064,NIGHT),(-.399,.085,.286,'Orbit brass'),
                (-.267,.114,.106,GOLD),(.091,.143,.668,TEAL),(.452,.176,.148,GOLD),
                (.54,.169,.048,NIGHT,'Grotto ice deep'),(.567,.131,.012,'Polar blue'),
                (-.751,.057,.021,'Orbit brass','Crystal glass')]:
        part(*row)
    for d in (-.187,-.155,.027,.291,.339):
        part(d,.153,.026 if d!=.027 else .067,GILT)
    for d in (-.52,-.435,-.35):
        part(d,.092,.021,DARK)
    finder=add(centre,(.075,.203,0))
    s.log(GOLD,LOCAL,centre,finder,.024,8,GOLD)
    cylinder(s,LOCAL,finder,axis,.038,.412,GOLD,GLASS,12)
    # Chart chest, leather straps, rolled vellum and the navigator's compass.
    f=Panel((-2.91,4.486),-90)
    s.box(DARK,f,(0,.289,0),(.81,.386,.77))
    s.box('Tanned leather',f,(0,.503,0),(.828,.105,.791))
    for k in (-1,1):
        for x in (-.276,.276):
            h=.014+.063*(2.91-.263*k-7*6/22)
            cylinder(s,f,(x,(h+.127)/2,.263*k),UP,.058,.127-h,GOLD,n=8)
        s.box(NIGHT,f,(k*.276,.321,0),(.074,.49,.798))
        s.box(GOLD,f,(k*.276,.43,.401),(.098,.111,.025))
        s.box(NIGHT,f,(k*.276,.438,.418),(.064,.069,.009))
    s.box(GOLD,f,(0,.391,.405),(.124,.138,.037))
    for j in range(3):
        p=(.04,.607+(.079 if j==2 else 0),-.245+.112*j if j<2 else -.189)
        cylinder(s,f,p,(1,0,0),.051,.57+.056*j,'Vellum','Cream',12)
        for k in (-1,1):
            cylinder(s,f,add(p,(k*.145,0,0)),(1,0,0),.055,.035,'Ribbon',n=10)
    cylinder(s,f,(-.112,.597,.145),UP,.14,.075,GOLD,NIGHT,20)
    loop(s,f,GILT,(-.112,.635,.145),.134,.008)
    for k in (-1,1):
        for j in (-1,1):
            q=[f.p((-.112,.641,.145)),f.p((-.112+j*.031,.641,.145)),f.p((-.112,.641,.145+k*.115))]
            s.tri('Ruby' if k>0 else 'Cream',*(q if j*k<0 else q[::-1]),(0,0),(1,0),(0,1))
    lamps.append((-2.44,1.71,3.34,.43,.72,1,1.06,2.33))


def tall_clock(s,lamps):
    """A moon-phase clock with a recessed pendulum and separately driven hands."""
    f=Panel((2.74,7.39),0)
    for h,w,d,t,m in [(.148,.897,.533,.267,DARK),(.061,.923,.563,.054,GOLD),
                      (.296,.843,.484,.05,GILT),(.854,.607,.351,1.124,'Chestnut'),
                      (1.412,.836,.511,.099,DARK),(1.467,.889,.555,.041,GOLD),
                      (1.889,.832,.481,.818,DARK),(2.329,.905,.534,.074,GOLD)]:
        s.box(m,f,(0,h,0),(w,t,d))
    s.box(NIGHT,f,(0,.856,-.18),(.56,1.045,.024))
    for k in (-1,1):
        x=.323*k
        lathe(s,f,(x,.314,-.154),[(0,.087),(.105,.067),(.114,.082),(.233,.056),
                                  (.88,.056),(.92,.084),(.998,.066),(1.085,.082)],DARK,10)
        for h in (.417,1.246):
            cylinder(s,f,(x,h,-.154),UP,.083,.047,GILT,n=10)
        for h in (1.55,2.232):
            star(s,f,(.343*k,h,-.256),.075,GILT)
    # The dial is oriented toward the entrance, with a scalloped arched hood.
    for y,z,r,m in [(2.29,0,.271,'Chestnut'),(2.29,-.126,.222,GOLD),
                    (2.29,-.152,.188,NIGHT),(1.89,-.239,.403,GOLD),
                    (1.89,-.264,.362,NIGHT),(1.89,-.285,.326,'Dial ivory')]:
        cylinder(s,f,(0,y,z),(0,0,1),r,.048 if z else .474,m,n=32)
    for z,r,m in [(-.246,.201,NIGHT),(-.262,.161,GOLD)]:
        cylinder(s,f,(0,2.333,z),(0,0,1),r,.019,m,n=22)
    star(s,f,(0,2.431,-.286),.078,MOON)
    for k in (-1,1):
        lathe(s,f,(k*.363,2.36,0),[(0,.061),(.072,.04),(.124,.059),(.221,0)],GOLD,9)
    for i in range(24):
        a=i*tau/24
        u,v=sin(a),cos(a)
        r=.29 if i%2==0 else .303
        s.log(NIGHT,f,(u*r,v*r+1.89,-.314),(u*.266,v*.266+1.89,-.314),
              .013 if i%2==0 else .006,6,NIGHT)
        if i%6==0: star(s,f,(.226*u,1.89+.226*v,-.315),.045,'Ruby')
    loop(s,f,GOLD,(0,1.89,-.313),.201,.007,axis=2)
    lamps.append((2.54,1.92,6.648,1,.647,.317,.86,1.94))
    moving={}
    for hand,r in [('hour',.166),('minute',.253)]:
        part=Shape()
        part.log(NIGHT,LOCAL,(0,-.047,0),(0,r,0),.015 if hand=='hour' else .01,7,NIGHT)
        egg(part,LOCAL,GOLD,(0,r*.751,-.004),(.023,.057,.014),n=8,h=5)
        moving[hand]=part
    cylinder(moving['minute'],LOCAL,(0,0,-.012),(0,0,1),.035,.038,GOLD,'Cranberry',14)
    bob=Shape()
    bob.log(GILT,LOCAL,(0,0,0),(0,-.753,0),.019,8,GILT)
    for z,r,m in ((0,.151,GOLD),(-.017,.124,GILT),(-.034,.096,TEAL)):
        cylinder(bob,LOCAL,(0,-.753,z),(0,0,1),r,.026,m,n=22)
    star(bob,LOCAL,(0,-.753,-.052),.08,MOON)
    moving['pendulum']=bob
    return moving


def drapery(s):
    """Deep pleats swept back with tasseled gold ties either side of the study."""
    for k in (-1,1):
        def point(i,j):
            v=j/16
            tuck=sin(pi*(v**.73))
            span=.304+.142*v-.222*tuck
            x=k*(1.931+.236*tuck+span*(i/8-1))
            return (x,.144+v*3.682+.041*cos(i*1.67),7.643-.091*tuck+.053*cos(i*1.58))
        for i in range(16):
            for j in range(16):
                vs=[point(i,j),point(i,j+1),point(i+1,j+1),point(i+1,j)]
                s.quad('Gilt' if i==0 else 'Port velvet',*(vs if k>0 else vs[::-1]))
        for j in (0,1,16):
            tube(s,LOCAL,'Honey silk',[point(i,j) for i in range(17)],.015,6)
        pos=(k*2.159,1.643,7.492)
        for h in (.024,.059):
            tube(s,LOCAL,GILT,[(k*2.159+.162*cos(a*pi/12),1.643+h+.035*cos(a*pi/12),
                                7.567-.11*sin(a*pi/12)) for a in range(13)],.026,6)
        lathe(s,LOCAL,pos,[(-.317,.055),(-.143,.024),(-.091,.041),(-.058,.023),(.052,.014)],GILT,9)
    s.log(GOLD,LOCAL,(-2.54,3.865,7.634),(2.54,3.865,7.634),.033,10,GOLD)
    for k in (-1,1):
        s.log(GOLD,LOCAL,(k*2.52,3.864,7.64),(k*2.52,3.864,7.9),.033,9,GOLD)
        egg(s,LOCAL,GOLD,(k*2.552,3.865,7.634),(.076,.074,.074),n=8,h=5)
    # Fine catenaries come down from the arch in front of the glass.
    for k in (-1,1):
        def at(i):
            return (k*2.36*i/18,4.69-.844*i/18-.548*sin(pi*i/18),7.478)
        tube(s,LOCAL,GOLD,[at(i) for i in range(19)],.011,5)
        for i in range(1,19):
            egg(s,LOCAL,MOON if i%2 else LIT,at(i),(.031,.039,.031),n=6,h=4)
            if i%5==0:
                p=at(i)
                q=add(p,(0,-.179,0))
                s.log(GOLD,LOCAL,p,q,.006,5,GOLD)
                star(s,LOCAL,q,.12,LIT)
        bow(s,LOCAL,at(18),.14)
    s.log(GOLD,LOCAL,(0,4.69,7.478),(0,5.38,7.345),.011,6,GOLD)
    star(s,LOCAL,(0,4.69,7.478),.163,GLASS)


def sill_lights(s,lamps):
    # Small brass lights on the two windowsills facing the exit.
    for k in (-1,1):
        for i,h in enumerate((.216,.371,.278)):
            x=k*(2.39+.182*i)
            p=(x,.441,.118)
            lathe(s,LOCAL,p,[(0,.065),(.024,.074),(.052,.035),(.069,.07),
                             (.082,.066),(.082,0)],GOLD,10)
            cylinder(s,LOCAL,add(p,(0,.08+h/2,0)),UP,.043,h,'Ivory',n=10)
            lathe(s,LOCAL,add(p,(0,.08+h,0)),[(0,0),(.028,.029),(.069,.017),(.124,0)],LIT,7)
        lamps.append((2.564*k,.831,.304,1,.467,.149,1.31,1.641))
        for j in range(6):
            p=(k*(1.914+.088*j),.496,.101)
            egg(s,LOCAL,'Evergreen' if j%2 else 'Fir tip',p,(.092,.047,.058),(-1)**j*22,n=7,h=4)
            if j%2==0: egg(s,LOCAL,'Ruby',add(p,(.017,.044,.048)),(.043,)*3,n=7,h=4)
