"""The Archive of Lost Tides below the spiral of the Moon Door."""
from math import cos, pi, sin, tau
from places import Shape, add
from owlpost import turned
from pocket_room import Panel, LOCAL, UP, DARK, GOLD, TEAL, GILT, NIGHT, MOON, GLASS, LIT, star
from moon_furnishings import lathe
from winter_details import cylinder, egg, loop, tube

VELLUM, BRASS = 'Vellum', 'Orbit brass'


def band(s,f,m,x,y,z,w,h):
    """A single engraved face against a panel or binding."""
    s.quad(m,*[f.p((x+u*w,y+v*h,z)) for u,v in ((-.5,-.5),(.5,-.5),(.5,.5),(-.5,.5))])


def keeper(s,f):
    """A small, eight-armed archivist engrossed in his pocket edition."""
    mantle = 'Cranberry'
    egg(s,f,mantle,(0,.367,-.029),(.249,.306,.208),n=26,h=16)
    for k in (-1,1):
        # One pair holds the book. Two arms coil upward, the rest fan out.
        for j in range(4):
            def arm(i):
                t = i/10
                if j==0:
                    a = 4.6*t
                    return (k*(.159+.28*t+.186*sin(a)),.093+.169*(1-cos(a)),.038+.037*sin(a))
                if j==1:
                    return (k*(.152+.064*sin(t*pi)),.198-.072*sin(t*pi),.279*t)
                a = (j-2)*pi/2+2.118*t
                return (k*(.082+.214*t+.158*sin(1.64*t)),.131-.051*t,-.107+.16*cos(a))
            count=19 if j==0 else 10
            tube(s,f,mantle,[arm(10*i/count) for i in range(count+1)],
                 [.083-.064*(i/count)**1.6 for i in range(count+1)],9 if not j else 7)
            if j==0:
                for i in range(2,10):
                    p=add(arm(i),(0,0,.082-.061*(i/10)**1.6))
                    r=.025-i*.0014
                    egg(s,f,'Peach',p,(r,r,.009),n=7,h=3)
                    egg(s,f,'Ribbon',add(p,(0,0,.009)),(r*.54,r*.54,.003),n=6,h=3)
        # Enamel brows, irises and two tiny catchlights under a monocle.
        for m,z,r,d in [('Ivory',.158,.075,.036),('Patina',.188,.058,.025),('Owl pupil',.198,.046,.026)]:
            egg(s,f,m,(k*.106,.398,z),(r,1.14*r,d),n=16,h=8)
        for x,y,r in [(-.016,.417,.013),(.017,.383,.006)]:
            egg(s,f,MOON,(k*.106+x,y,.222),(r,r,.005),n=7,h=4)
        egg(s,f,'Peach',(k*.163,.324,.141),(.034,.017,.015),n=10,h=4)
        for j in range(3):
            egg(s,f,'Peach',(k*(.047+.036*j),.538-.015*j,.136-.013*j),(.012,.009,.007),n=6,h=3)
        # Gilt corners and a double-rule frame on the two leaves of his atlas.
        cover=f.child(k*.114,.158,.265,k*18)
        s.box('Peacock velvet',cover,(0,0,0),(.241,.234,.062))
        s.box(VELLUM,cover,(0,.116,0),(.223,.013,.045))
        for side in (-1,1):
            band(s,cover,GILT,0,side*.095,.033,.202,.006)
            band(s,cover,BRASS,side*.098,0,.033,.006,.184)
            for sign in (-1,1):
                x,y=side*.115,sign*.113
                q=[cover.p(p) for p in [(x,y,.035),(.65*x,y,.035),(x,.65*y,.035)]]
                s.tri(GILT,*(q if side==sign else q[::-1]),(0,0),(1,0),(0,1))
        loop(s,cover,GOLD,(0,0,.035),.065,.004,2,18)
        star(s,cover,(0,0,.037),.056,GLASS)
    cylinder(s,f,(0,.158,.237),UP,.024,.241,DARK,GILT,10)
    for y in (.067,.089,.23,.252):
        cylinder(s,f,(0,y,.237),UP,.026,.009,GILT,n=9)
    loop(s,f,GOLD,(.106,.39,.236),.093,.011,2,22)
    for a,b in [(1.24,1.95),(.28,.65),(4.29,4.83)]:
        tube(s,f,'Crystal glass',[(.106+.079*cos(t),.39+.079*sin(t),.24)
             for t in [a+(b-a)*i/6 for i in range(7)]],.004,5)
    tube(s,f,GILT,[(.196,.39,.234),(.238,.286,.179),(.272,.239,.069),(.226,.275,.019)],.007,5)
    # Mortarboard, gilt button and tassel.
    cylinder(s,f,(0,.62,-.029),UP,.174,.094,NIGHT,n=16)
    cylinder(s,f,(0,.58,-.029),UP,.181,.022,'Wine velvet',n=22)
    loop(s,f,GILT,(0,.592,-.029),.18,.007,steps=22)
    star(s,f,(0,.617,.151),.042,GLASS)
    s.box(NIGHT,f,(0,.687,-.029),(.438,.046,.434),turn=23)
    s.box(GOLD,f,(0,.681,-.029),(.442,.009,.438),turn=23)
    egg(s,f,GILT,(0,.719,-.029),(.036,.024,.036),n=10,h=4)
    tube(s,f,GOLD,[(0,.719,-.029),(.288,.716,.087),(.296,.591,.092)],.011,6)
    lathe(s,f,(.296,.519,.092),[(0,.029),(.068,.009),(.083,.021),(.093,0)],GILT,9)


def clipper(s,f):
    """An illustrated sea chart unfolds into a little two-masted schooner."""
    s.box('Ribbon',f,(0,.026,0),(1.426,.052,.618))
    for k in (-1,1):
        for i in range(10):
            def page(j,z):
                t = j/10
                return f.p((.694*k*t,.073+.056*sin(pi*t),z))
            a,b = (i,i+1) if k>0 else (i+1,i)
            s.quad(VELLUM,page(a,-.29),page(a,.29),page(b,.29),page(b,-.29))
            s.quad('Cream',f.p((.0694*k*a,.051,.29)),f.p((.0694*k*b,.051,.29)),
                   page(b,.29),page(a,.29))
        for j in range(11):
            x = -.541+j*.108
            for m,y,z,r in [('Grotto ice',.158,.201,.081),('Crystal glass',.213,.191,.029)]:
                egg(s,f,m,(x,y+.033*sin(j*1.631),k*z),(.099,r,.053),-17,n=6,h=3)
    # Tapered strakes sweep up at the bow. The gunwale follows this curve
    # so the lantern ports sit flush with the hull all the way to the stern.
    def hull(t,y,side):
        return (.582*t*(.75+.25*y),.127+.256*y+(.041+.048*t)*t**4,
                side*(.099+.065*y)*(1-.96*t**4))
    for i in range(16):
        a,b=i/8-1,(i+1)/8-1
        for side in (-1,1):
            for m,u,v in [(DARK,0,.29),('Chestnut',.29,.424),(GOLD,.424,.488),
                          (NIGHT,.488,.85),('Wine velvet',.85,.939),(GILT,.939,1)]:
                q=[f.p(hull(t,y,side)) for t,y in [(a,u),(b,u),(b,v),(a,v)]]
                s.quad(m,*(q if side>0 else q[::-1]))
        s.quad('OakLight',*[f.p(hull(t,1,k)) for t,k in [(a,-1),(a,1),(b,1),(b,-1)]])
    for i in range(8):
        p=hull((i-3.5)*.195,.666,1)
        cylinder(s,f,p,(0,0,1),.035,.026,GOLD,BRASS,10)
        cylinder(s,f,add(p,(0,0,.014)),(0,0,1),.021,.007,NIGHT,LIT,9)
    for side in (-1,1):
        tube(s,f,GOLD,[add(hull(j/8,1,side),(0,.046,0)) for j in range(-8,9)],.008,5)
        for j in range(-8,9,2):
            p=hull(j/8,1,side)
            s.log(GILT,f,p,add(p,(0,.046,0)),.008,5,GILT)
    s.log(GOLD,f,(.462,.37,0),(.705,.491,0),.017,6,GOLD)
    for x,top in [(-.252,.921),(.178,1.109)]:
        s.log(DARK,f,(x,.377,0),(x,top,0),.014,8,GOLD)
        egg(s,f,GILT,(x,top,0),(.023,)*3,n=8,h=4)
        # Running stays on either side of the two billowing sails.
        for k in (-1,1):
            tube(s,f,'Hemp',[hull((x+k*.27)/.582,1,1),(x+.216*k,.595,.146),
                              (x+.18*k,top-.089,.062),(x,top-.051,0)],.005,5)
        for i in range(2):
            w = .203-.038*i
            low = .407+(top-.494)*i/2
            h = (top-.494)/2-.014
            def sail(j,t):
                return (x+w*(j/4-1)*(1-.195*t),low+h*t-.029*sin(pi*j/8)*(1-t),.029+.084*sin(j*pi/8))
            for j in range(8):
                q = [f.p(sail(u,v)) for u,v in ((j,0),(j+1,0),(j+1,1),(j,1))]
                s.quad('Wine velvet' if j in (0,7) else 'Ivory',*q)
                s.quad(VELLUM,*reversed(q))
            for t in (.048,.90):
                tube(s,f,BRASS,[add(sail(j,t),(0,0,.005)) for j in range(9)],.006,4)
            s.log(GOLD,f,(x-w,low+h,.019),(x+w,low+h,.019),.011,6,GOLD)
            r=.067 if i==0 else .055
            cylinder(s,f,(x,low+h*.46,.113),(0,0,1),r,.012,GOLD,'Midnight',14)
            star(s,f,(x,low+h*.46,.126),r*.87,'Ruby')
        s.tri('Ruby',f.p((x,top,0)),f.p((x-.19,top-.015,0)),f.p((x,top-.063,0)),
              (0,1),(0,.5),(1,0))
    tube(s,f,GOLD,[(-.556,.416,0),(-.252,.919,0),(-.039,.969,0),(.178,1.08,0),(.705,.491,0)],.007,6)
    s.tri('Honey silk',f.p((.425,.453,0)),f.p((.641,.491,0)),f.p((.425,.791,0)),(0,0),(1,0),(1,1))


def hourglass(s,f):
    for k in (-1,1):
        for h,r,d,m in [(.641,.304,.063,DARK),(.601,.315,.028,GILT),(.561,.266,.058,TEAL)]:
            cylinder(s,f,(0,.676+k*h,0),UP,r,d,m,n=24)
        cylinder(s,f,(k*.353,.676,0),UP,.024,1.148,GOLD,n=9)
        for y in (.13,.223,1.14,1.222):
            cylinder(s,f,(k*.353,y,0),UP,.052,.053,GILT,n=10)
        for y in (.149,1.19):
            s.log(BRASS,f,(k*.179,y,0),(k*.38,y,0),.036,8,GOLD)
        # The gilt bead and two cool glints trace the rolled lip of the glass.
        for a,b in [(.46,1.42),(1.83,2.1)]:
            tube(s,f,'Crystal glass',[(.25*cos(t),.676+k*.432,.25*sin(t))
                 for t in [a+(b-a)*i/10 for i in range(11)]],.006,4)
        loop(s,f,GOLD,(0,.676+k*.509,0),.241,.012,steps=24)
        for y in (.309,1.044):
            lathe(s,f,(k*.353,y,0),[(-.063,.024),(-.041,.042),(0,.033),(.041,.042),(.063,.024)],BRASS,8)
        egg(s,f,'Patina',(k*.353,.676,0),(.045,.135,.045),n=10,h=6)
        star(s,f,(k*.353,.676,.043),.057,GILT)
        # Etched ribs leave the stream of starlight visible through the vessel.
        for j in range(8):
            a = tau*j/8
            tube(s,f,'Crystal glass',[(r*cos(a),.676+k*y,r*sin(a)) for r,y in
                 [(.041,0),(.058,.084),(.182,.204),(.236,.351),(.245,.433),(.226,.542)]],.009,5)
    lathe(s,f,(0,.115,0),[(0,.207),(.085,.218),(.132,.176),(.196,0)],'Honey silk',18)
    lathe(s,f,(0,.676,0),[(.012,.019),(.102,.061),(.253,.18),(.309,.198),(.298,0)],LIT,18)
    cylinder(s,f,(0,.67,0),UP,.048,.039,GILT,n=12)
    for j in range(18):
        r = .018+.016*cos(j)
        egg(s,f,LIT if j%3 else MOON,(r*cos(6*j),.318+.021*j,r*sin(6*j)),(.01,.017,.01),n=5,h=3)
    for k in (-1,1):
        for j in range(4):
            star(s,f,(k*(.539+.081*sin(j*1.986)),.282+j*.234,.144),.064+.023*sin(j),MOON)


def gramophone(s,f):
    for y,w,h,d,m in [(.048,.921,.089,.582,DARK),(.104,.89,.032,.55,GOLD),
                      (.195,.846,.152,.519,'Chestnut'),(.278,.895,.046,.568,GOLD),
                      (.329,.932,.061,.588,NIGHT)]:
        s.box(m,f,(0,y,0),(w,h,d))
    for k in (-1,1):
        s.box(TEAL,f,(k*.202,.188,.263),(.357,.113,.018))
        star(s,f,(k*.203,.187,.28),.054)
        for j in (-1,1):
            s.box(GILT,f,(k*.203+j*.114,.189,.277),(.046,.019,.021))
    for y,r,h,m in [(.381,.244,.033,GOLD),(.403,.229,.018,'Owl pupil'),(.415,.076,.008,'Ruby'),
                    (.426,.014,.034,GILT)]:
        cylinder(s,f,(-.073,y,.012),UP,r,h,m,n=20)
    tube(s,f,GOLD,[(.298,.362,-.099),(.294,.508,-.097),(.224,.533,-.063),
                   (.085,.471,.09),(.079,.411,.094)],.019,6)
    tube(s,f,BRASS,[(-.413,.157,0),(-.533,.157,0),(-.544,.348,0),(-.673,.348,0)],.017,6)
    cylinder(s,f,(-.635,.347,0),(1,0,0),.037,.135,DARK,GOLD,n=10)
    # A swan neck becomes the bell of a trumpet. The scalloped edge faces
    # the visitor, with a dark well behind its hand-beaten copper petals.
    tube(s,f,GOLD,[(.281,.327,-.199),(.291,.613,-.207),(.224,.792,-.195),(.117,.846,-.181)],.058,9)
    def bell(i,j,skin=0):
        a = i*tau/32
        r,d = [(.056,0),(.085,.123),(.151,.239),(.256,.347),(.431,.445)][j]
        r = (r+skin)*(1+.089*cos(8*a))
        return (.121-.797*d+.604*r*cos(a), .844+.16*d+r*sin(a),-.189+.604*d+.797*r*cos(a))
    for i in range(32):
        for j in range(4):
            for u,v,q,m in [(i+1,i,.009,GOLD),(i,i+1,0,'Warm copper' if i%4<2 else BRASS)]:
                s.quad(m,*[f.p(bell(b,c,q)) for b,c in ((u,j),(v,j),(v,j+1),(u,j+1))])
    tube(s,f,GILT,[bell(i,4) for i in range(32)],.013,5,True)
    for i in range(0,32,4):
        tube(s,f,'Honey silk',[bell(i,j,-.006) for j in range(1,5)],[.004,.006,.009,.006],5)
        p=bell(i+2,4,-.011)
        egg(s,f,'Ruby',p,(.019,)*3,n=7,h=4)
    for r in (.129,.179,.208):
        loop(s,f,'Night steel',(-.073,.413,.012),r,.0025,steps=22)


class Bay(Panel):
    """Local +z comes out of a cabinet. Allow one frame to be set on another."""
    def __init__(self,origin,angle):
        super().__init__((origin[0],origin[2]),angle)
        self.origin = origin
        self.angle = angle

    def p(self,v):
        return add(self.origin,self.d(v))

    def child(self,x,y,z,angle=0):
        return Bay(self.p((x,y,z)),self.angle+angle)

    def footprint(self,boxes,centre,size):
        boxes.append([round(v,4) for v in self.p(centre)]+[round(abs(v),4) for v in self.d(size)])


def books(s,f,seed):
    """Two metre stacks, alternating cloth-bound volumes and tied manuscripts."""
    covers = ['Peacock velvet','Wool','Post green','Plum','Marigold','Post blue','Wine velvet','Midnight']
    for j in range(7):
        y = .278+.403*j
        s.box(DARK,f,(0,y,.123),(2.048,.057,.245))
        s.box(GOLD,f,(0,y+.006,.249),(2.011,.016,.016))
        if j==6: break
        count = 10+(j+seed)%4
        width = 1.954/count
        for i in range(count):
            x = width*(i+.5-count/2)
            n = (i*7+j*5+seed*3)
            h = .277+.046*sin(n*1.517)
            d = .201+.024*cos(3.42*n)
            if (j+seed)%4==1 and i<3:
                if i==1:
                    for k in range(3):
                        v = y+.079+.097*k
                        s.box(covers[(n+k)%8],f,(x,v,.1),(width*2.83,.091,.20))
                        s.box(VELLUM,f,(x,v,.2),(width*2.68,.061,.011))
                        s.box('Ribbon',f,(x+.057,v,.208),(.041,.094,.009))
                continue
            # Occasional matched runs of an edition interrupt the mixed bindings.
            series=(j+seed)%3==0 and 4<=i<=6
            if series:
                h,d=.316,.205
            cover=covers[(seed+j*3)%8 if series else n%8]
            s.box(cover,f,(x,y+.03+h*.5,.5*d),(width-.012,h,d),skip=('-y','-z'))
            for v in (y+.066,y+h-.024):
                s.quad('Honey silk' if i%3 else GOLD,*[f.p((x+u*width,v+t,d+.004))
                       for u,t in [(-.427,0),(.427,0),(.427,.017),(-.427,.017)]])
            if series or n%5==0:
                c=y+.033+h*.5
                band(s,f,NIGHT,x,c,d+.003,.74*width,.075)
                for k in (-1,1):
                    band(s,f,GILT,x,c+k*.018,d+.006,(.49 if k>0 else .32)*width,.009)
                if series:
                    for jx in range(i-3):
                        band(s,f,GILT,x+.018*(jx-(i-4)/2),c-.054,d+.005,.008,.017)
            elif n%4==1:
                # Flush, single-sided four-point leaf stamp.
                c=y+.031+h*.5
                for k in (-1,1):
                    for t in (-1,1):
                        q=[f.p((x+u*width,c+v,d+.004)) for u,v in
                            [(0,0),(.31*k,0),(.067*k,.010*t),(0,.054*t)]]
                        s.quad(BRASS if k*t>0 else GILT,q[0],*(q[1:] if k*t>0 else q[:0:-1]))
    for k in (-1,1):
        s.box('Chestnut',f,(k*1.025,1.51,.127),(.079,2.602,.254))
        s.box(GILT,f,(k*1.025,1.51,.258),(.021,2.464,.014))


def case_end(s,f,accent):
    s.box(NIGHT,f,(0,1.49,.024),(.581,2.697,.041))
    s.box(TEAL,f,(0,1.519,.051),(.43,2.541,.023))
    for k in (-1,1):
        s.box(BRASS,f,(.211*k,1.467,.063),(.042,2.538,.029))
    for y in (.247,2.721):
        s.box(GOLD,f,(0,y,.063),(.552,.047,.056))
    for j in range(3):
        y = .673+j*.771
        for k in (-1,1):
            for t in (-1,1):
                s.log(GOLD,f,(.167*k,y,.081),(0,y+t*.336,.081),.014,5,GILT)
        star(s,f,(0,y,.081),.126,accent)
    # Warm sconces repeat the same diamond silhouette as the cases.
    for y,r,h,m in [(1.213,.105,.046,GOLD),(1.428,.086,.362,'Window glass'),(1.636,.113,.061,GOLD)]:
        cylinder(s,f,(0,y,.146),UP,r,h,m,n=8)
    for k in (-1,1):
        cylinder(s,f,(.067*k,1.411,.219),UP,.009,.36,NIGHT,n=5)


def arch(s,f,accent,bay):
    for k in (-1,1):
        # Gold-trimmed finials meet the barrel arch high above a full-height opening.
        for y,w,h,m in [(.137,.637,.246,NIGHT),(2.77,.652,.106,GOLD),(2.873,.703,.114,DARK),
                        (2.953,.724,.047,GILT),(3.269,.433,.591,TEAL),(3.621,.604,.136,GOLD)]:
            s.box(m,f,(k*bay,y,1.245),(w,h,2.343))
    def arc(i):
        a = i*pi/24
        return ((bay-.318)*cos(a),2.386+1.239*sin(a),2.355)
    for i in range(24):
        a,b = arc(i),arc(i+1)
        s.quad(TEAL,*[f.p(p) for p in (b,a,(a[0],3.96,a[2]),(b[0],3.96,b[2]))])
    for z in (.456,2.334):
        tube(s,f,BRASS,[(x,y,z) for x,y,d in map(arc,range(25))],.078,7)
        tube(s,f,accent,[(x,y-.061,z+.048) for x,y,d in map(arc,range(25))],.017,5)
    for i in range(1,12):
        x,y,z = arc(i*2)
        star(s,f,(x,y+.139,z+.027),.081,accent)


def porthole(s,f,theme,accent):
    """A round brass pressure window set into the back of each aisle."""
    centre = (0,2.427,.01)
    cylinder(s,f,centre,(0,0,1),1.237,.02,BRASS,'Cave sky',40)
    loop(s,f,GOLD,(0,2.427,.046),1.187,.043,2,40)
    loop(s,f,accent,(0,2.427,.047),1.113,.011,2,40)
    for i in range(24):
        a = tau*i/24
        x,y = 1.188*cos(a),2.427+1.188*sin(a)
        cylinder(s,f,(x,y,.087),(0,0,1),.031,.019,GILT,n=6)
    # Offset crescent glints suggest the inner curve of a thick glazed lens.
    for start,end,r in [(.346,1.319,1.047),(.672,.928,1.012),(3.31,3.906,1.044)]:
        for i in range(12):
            def shine(j,span):
                a=start+(end-start)*j/12
                d=r+span*(.001+.024*sin(j*pi/12))
                return f.p((d*cos(a),2.427+d*sin(a),.036))
            s.quad('Crystal glass',shine(i,0),shine(i,1),shine(i+1,1),shine(i+1,0))
    for i in range(14):
        a = i*2.39996
        r = .42+.613*sin(i*4.17)**2
        star(s,f,(r*cos(a),2.427+r*sin(a),.031),.016+.032*sin(i)**4,MOON)
    if theme%2:
        # Jellyfish with glowing bells and long, undulating tendrils.
        for k in (-1,1):
            x,y = k*.426,2.837+.197*k
            turned(s,f,(x,y,.071),[(.027,.239,.036,0,0),(.193,.157,.024,.024,0),
                   (.238,0,0,.033,0)],14,lambda j,t:'Crystal glass' if j%2 else accent)
            for j in range(5):
                tube(s,f,GLASS if j%2 else 'Aurora violet',
                     [(x+.089*(j-2)+.046*sin(i+j),y+.027-i*(.064+.013*cos(j)),.069)
                      for i in range(10)],.013,4)
    else:
        for j in range(7):
            x = -.773+.246*j
            y = 2.507+.413*sin(j*1.314+theme)
            r = .094+.034*cos(2.78*j)
            m = ('Celestial','Ruby','Aurora blue')[j%3]
            egg(s,f,m,(x,y,.058),(r,.489*r,.025),n=8,h=4)
            s.tri(m,f.p((x-.79*r,y,.06)),f.p((x-1.48*r,y+.52*r,.06)),
                  f.p((x-1.48*r,y-.52*r,.06)),(0,0),(1,0),(1,1))
            egg(s,f,MOON,(x+.43*r,y+.072*r,.083),(.011,)*3,n=5,h=3)


def dais(s,f,boxes,accent):
    # Drawers for the accession cards sit immediately below the exhibited story.
    for y,w,h,d,m in [(.084,1.912,.168,.682,NIGHT),(.181,1.871,.049,.647,GOLD),
                      (.479,1.812,.555,.609,DARK),(.776,1.894,.045,.667,GOLD),
                      (.825,1.957,.056,.684,TEAL)]:
        s.box(m,f,(0,y,.35),(w,h,d))
    for x in (-.576,0,.576):
        for y in (.346,.609):
            s.box('Chestnut',f,(x,y,.651),(.553,.241,.036))
            s.box(BRASS,f,(x,y,.67),(.182,.086,.015))
            s.box(VELLUM,f,(x,y,.679),(.133,.056,.007))
            s.box(GILT,f,(x,y-.069,.682),(.088,.027,.022))
            for sign in (-1,1):
                band(s,f,GOLD,x,y+sign*.094,.671,.504,.008)
                band(s,f,GOLD,x+sign*.248,y,.671,.008,.18)
                band(s,f,DARK,x,y+sign*.009,.685,.095 if sign>0 else .064,.007)
    for k in (-1,1):
        s.box(accent,f,(k*.871,.473,.666),(.018,.49,.014))
    f.footprint(boxes,(0,.426,.35),(1.957,.852,.7))


def compass(s,f,accent):
    """Two-tone marquetry set flush into the three unobstructed aisles."""
    def p(a,r,h):
        return f.p((-r*sin(a),h,-r*cos(a)))
    for i in range(48):
        a,b=i*tau/48,(i+1)*tau/48
        for r,t,m in [(.67,.698,BRASS),(.70,.759,TEAL),(.759,.769,GILT)]:
            s.quad(m,p(a,r,.011),p(a,t,.011),p(b,t,.011),p(b,r,.011))
        if i%2==0:
            s.quad(GILT,p(a-.012,.711,.013),p(a-.012,.751,.013),p(a+.012,.751,.013),p(a+.012,.711,.013))
    for i in range(8):
        a=i*tau/8
        for sign in (-1,1):
            q=[p(a,.067,.013),p(a,.642 if i%2==0 else .424,.013),p(a+sign*pi/8,.197,.013)]
            s.tri(GOLD if sign>0 else 'Honey silk',*(q if sign>0 else q[::-1]),(0,0),(1,0),(0,1))
        s.tri(accent,p(a,.067,.013),p(a+pi/4,.067,.013),p(a,0,.013),(0,0),(1,0),(0,1))


def hall(s):
    from moon_stairs import AXIS_Z, OUTER
    from moon_descent import WELL_Z, SCALE
    centre=WELL_Z-AXIS_Z
    r=OUTER*SCALE
    # Replace the tiles around the opening with a fitted brass collar.
    # Following the four sides explicitly keeps the corners closed.
    bounds=[(-1.5,1.5),(-1.5,5.25),(1.5,5.25),(1.5,1.5)]
    for (x,z),(u,v) in zip(bounds,bounds[1:]+bounds[:1]):
        def sector(j,rad):
            a=x+(u-x)*j/24
            b=z+(v-z)*j/24
            if rad is None:return (a,.004,b)
            scale=rad/(a*a+(b-centre)**2)**.5
            return (a*scale,.004,centre+(b-centre)*scale)
        for j in range(24):
            for m,lo,hi in ((GOLD,r-.01,r+.017),(TEAL,r+.017,r+.052),('Moon shadow',r+.052,None)):
                s.quad(m,sector(j,lo),sector(j,hi),sector(j+1,hi),sector(j+1,lo))
    for rad,m in ((r,GILT),(r+.061,GOLD)):
        loop(s,LOCAL,m,(0,.024,centre),rad,.018,steps=96)
    for i in range(16):
        for j in range(16):
            if 6<=i<10 and 10<=j<15:continue
            x,z = (i-7.5)*.75,(j-7.5)*.75
            s.quad(NIGHT,*[(x+a,0,z+b) for a,b in ((-.375,-.375),(-.375,.375),(.375,.375),(.375,-.375))])
            s.quad('Lapis' if (i+j)%2 else 'Sodalite',
                   *[(x+a,.004,z+b) for a,b in ((-.369,-.369),(-.369,.369),(.369,.369),(.369,-.369))])
            if i*j and (i+j)%2==0:
                s.quad(BRASS,*[(x-.375+a,.007,z-.375+b) for a,b in ((-.057,0),(0,.057),(.057,0),(0,-.057))])
    for radius in (1.74,1.928):
        off=.47
        tube(s,LOCAL,GOLD,[(radius*sin(off+(tau-2*off)*j/52),.016,
                            radius*cos(off+(tau-2*off)*j/52)) for j in range(53)],.011,6)
    for i in range(48):
        if i<4 or i>44:continue
        a = i*tau/48
        s.box(GILT if i%3 else GLASS,LOCAL,(1.837*sin(a),.012,1.837*cos(a)),
              (.024,.009,.138 if i%3==0 else .056),turn=i*7.5)


def chart_room(s,f,accent,season):
    # Charts set in the panelling around the turns. The luminous route of
    # each vessel ends at a different compass point.
    s.box(BRASS,f,(0,1.85,.049),(2.846,2.225,.081))
    s.box(DARK,f,(0,1.85,.081),(2.77,2.145,.057))
    s.box('Starlit',f,(0,1.85,.112),(2.62,2.001,.024))
    for k in (-1,1):
        for j in (-1,1):
            star(s,f,(1.245*k,1.85+.94*j,.127),.106,accent)
        s.box(GOLD,f,(k*1.144,1.85,.132),(.014,1.69,.014))
        s.box(GOLD,f,(0,1.85+k*.841,.132),(2.302,.014,.014))
    for i in range(12):
        def point(j,r):
            t = j*pi/6
            return f.p((.349*season+r*sin(t),1.85+r*cos(t),.14))
        s.quad(BRASS,point(i,.737),point(i+1,.737),point(i+1,.762),point(i,.762))
        for k in (-1,1):
            q = [point(i,.118),point(i+.428*k,.225),point(i,.663 if i%3==0 else .409)]
            s.tri(accent if k>0 else GOLD,*(q if k>0 else q[::-1]),(0,0),(1,0),(0,1))
    star(s,f,(.349*season,1.85,.153),.124,MOON)
    path = [(-season*(.724+.201*sin(i*2.74)),1.228+.241*i,.155) for i in range(6)]
    tube(s,f,GOLD,path,.009,4)
    for n,p in enumerate(path): star(s,f,p,.096 if n==0 else .056,GLASS)
    # Slatted wainscot wraps around to a run of glass pipes.
    for i in range(10):
        x = (i-4.5)*.311
        s.box(DARK,f,(x,.467,.047),(.301,.389,.093))
        s.box(TEAL,f,(x,.467,.096),(.217,.269,.009))
    s.box(GOLD,f,(0,.661,.055),(3.241,.051,.109))
    for j in range(2):
        tube(s,f,GOLD if j else 'Patina',[(-1.49,3.608,.085),(-1.374,3.323+.14*j,.085),
                  (1.374,3.323+.14*j,.085),(1.491,3.608,.085)],.033,6)


def pipes(s,f,accent):
    # Lit sight glasses rise to different heights like notes on a pipe organ.
    for i in range(9):
        x = (i-4)*.307
        h = 2.182+.989*cos((i-4)*.465)
        for y,r,d,m in [(.482,.106,.464,'Patina'),(.705,.119,.063,GOLD),
                        ((h+.726)/2,.073,h-.726,accent if i%2 else 'Window glass'),
                        (h,.124,.097,GOLD),((h+3.623)/2,.094,3.623-h,'Warm copper')]:
            cylinder(s,f,(x,y,.125),UP,r,d,m,n=6)
    for y in (.355,3.593):
        s.box(DARK,f,(0,y,.111),(2.978,.213,.222))
        s.box(BRASS,f,(0,y,.226),(2.928,.062,.018))
    for k in (-1,1):
        s.box(GOLD,f,(k*1.459,1.963,.09),(.067,3.201,.17))


def archive():
    s,lamps,boxes = Shape(),[],[]
    hall(s)
    for i,(origin,angle,display,accent) in enumerate([
        ((0,0,6),180,clipper,GLASS),((-6,0,0),-90,keeper,LIT),
        ((0,0,-6),0,hourglass,MOON),((6,0,0),90,gramophone,'Lantern red')]):
        f = Bay(origin,angle)
        s.quad('Night pine',*[f.p((x,y,0)) for x,y in [(-6,0),(6,0),(6,3.96),(-6,3.96)]])
        for y,h,d,m in [(.124,.247,.092,DARK),(.263,.036,.103,GOLD),(3.745,.204,.11,NIGHT),
                        (3.824,.036,.132,GOLD),(3.913,.09,.174,'Chestnut')]:
            s.box(m,f,(0,y,d/2),(12,h,d))
        bay = 2.308 if i==0 else 1.983
        arch(s,f,accent,bay)
        if i:
            compass(s,f.child(0,0,2.083),accent)
        for k in (-1,1):
            x = k*bay
            s.box(TEAL,f,(x,1.483,1.244),(.084,2.621,2.175))
            for t in (-1,1):
                books(s,f.child(x+t*.041,0,1.245,-90*t),13*i+k*3+t)
            case_end(s,f.child(x,0,2.327),accent)
            f.footprint(boxes,(x,1.484,1.242),(.64,2.968,2.347))
            lamps.append((*f.p((x,1.679,2.812)),1,.649,.329,1.63,3.421))
        chart_room(s,f.child(-4.138,0,0),accent,1 if i%2 else -1)
        pipes(s,f.child(4.138,0,0),accent)
        porthole(s,f,i,accent)
        dais(s,f,boxes,accent)
        display(s,f.child(0,.853,.381))
        lamps.append((*f.p((-.318,1.829,1.289)),1,.648,.324,1.836,3.319))
        lamps.append((*f.p((.612,2.49,1.203)),.246,.663,1,1.452,3.218))
        lamps.append((*f.p((0,2.834,3.563)),.252,.659,1,2.06,4.291))
        lamps.append((*f.p((-3.912,2.312,1.519)),1,.546,.247,2.639,4.352))
        lamps.append((*f.p((4.036,2.078,.858)),.27,.694,1,1.726,3.672))
    return s,lamps,boxes
