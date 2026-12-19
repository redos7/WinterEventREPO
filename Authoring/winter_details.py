"""Hand-built fittings for the Winterglass route, in the original local frames."""
from math import cos,sin,tau,pi
from places import Shape, add, mul, sub, norm, cross
from village_toys import egg, tube
from owlpost import DARK, GOLD, PINE, PAPER, RED, INK, LIT, SNOW, turned
from stargate import NAVY,PEARL

GILT='Gilt'
COPPER='Warm copper'
CLOTH='Wool'
SILVER='Frosted silver'

def bead(s,f,m,p,r,n=8):
    egg(s,f,m,p,(r,)*3,n=n,h=5)

def loop(s,f,m,p,r,w,axis=1,steps=30):
    def at(a):
        q=list(p)
        q[(axis+1)%3]+=r*cos(a)
        q[(axis+2)%3]+=r*sin(a)
        return q
    tube(s,f,m,[at(tau*j/steps) for j in range(steps)],w,6,True)

def bow(s,f,p,r):
    for k in (-1,1):
        egg(s,f,'Ribbon',add(p,(k*.59*r,.23*r,0)),(.71*r,.374*r,.321*r),k*26,n=9,h=5)
        egg(s,f,RED,add(p,(k*.295*r,-.37*r,0)),(.22*r,.613*r,.124*r),k*23,n=8,h=5)
    bead(s,f,GILT,p,.344*r)

def swag(s,f,a,b,drop,scale=1,steps=18):
    for i in range(steps+1):
        t=i/steps
        p=add(add(a,mul(sub(b,a),t)),(0,-drop*sin(pi*t),0))
        egg(s,f,'Evergreen' if i%2 else 'Fir tip',p,(.138*scale,.063*scale,.091*scale),(-1)**i*21,n=7,h=4)
        if i%2==0:
            bead(s,f,LIT if i%4 else 'Cranberry',add(p,(0,-.072*scale,0)),.052*scale,7)

def post_owl(p,at):
    """Soft breast bars, flight feathers, a satchel and a rotating facial disc."""
    s,f=p.shape,p.F
    def q(x,y,z):return add(at,(x,y,z))
    egg(s,f,'Tanned leather',q(0,.049,0),(.281,.083,.195),n=19,h=9)
    egg(s,f,'Hemp',q(0,.078,0),(.266,.059,.197),n=18)
    p.perch=q(0,.582,-.029)
    # The base remains on the counter. Everything above it moves with the keeper.
    from routes import WorldFrame
    s=p.body=Shape()
    f=WorldFrame((0,0),0)
    at=(0,0,0)
    egg(s,f,'Down',q(0,.336,.018),(.204,.24,.166),n=22,h=13)
    egg(s,f,'Snow face',q(0,.326,-.044),(.173,.208,.141),n=20,h=12)
    for k in (-1,1):
        for j in (-1,0,1):
            egg(s,f,GOLD,q(.078*k+.03*j,.139,-.096),(.016,.023,.069),yaw=j*11,n=9,h=6)
        egg(s,f,'Quill',q(.173*k,.335,.047),(.063,.189,.139),-8*k,n=16,h=10)
        for j in range(5):
            egg(s,f,'Down' if j%2 else 'Quill',q(k*(.187+.009*cos(j)),.277+.024*j,.108-.044*j),
                (.051,.117,.049),-9*k,n=10)
            egg(s,f,'Snow face',q(k*.221,.219+.021*j,.11-.044*j),(.023,.044,.031),-9*k,n=9,h=5)
        for j in range(3):
            for d in (-1,1):
                egg(s,f,'Quill',q(k*(.045+.024*j)+.013*d,.222+.065*j,-.148-.011*j),
                    (.021,.009,.011),24*d,n=8,h=4)
    # A curved strap rests on the chest instead of passing through it.
    tube(s,f,PINE,[q(-.16+.32*j/12,.433-.216*j/12,-.079-.109*sin(pi*j/12)) for j in range(13)],.024,8)
    for z,m,r in [(-.211,GILT,.046),(-.218,'Cranberry',.035)]:
        s.log(m,f,q(-.006,.326,z+.015),q(-.006,.326,z),r,18,m)
    bead(s,f,'Gilt',q(-.006,.326,-.22),.012)
    egg(s,f,'Tanned leather',q(.169,.229,-.114),(.078,.071,.046),-15)
    egg(s,f,'Chestnut',q(.171,.252,-.143),(.079,.039,.024),-15)
    bead(s,f,GOLD,q(.17,.236,-.168),.014)
    s=p.head=Shape()
    egg(s,f,'Down',(0,.002,.018),(.235,.207,.196),n=24,h=16)
    for k in (-1,1):
        egg(s,f,'Quill',(.095*k,.002,-.115),(.14,.151,.079),-14*k,n=18,h=10)
        egg(s,f,'Snow face',(.092*k,-.006,-.142),(.132,.141,.077),-14*k,n=20,h=13)
        for j in range(4):
            egg(s,f,'Snow face',(k*(.127+.019*j),-.079+.032*j,-.161),(.029,.048,.021),-32*k,n=8,h=5)
        for m,r,t,z in [('Quill',.076,.027,-.201),('Gilt',.066,.026,-.21),('Owl pupil',.052,.023,-.221)]:
            egg(s,f,m,(.092*k,.009,z),(r,r*1.05,t),n=18,h=10)
        for x,y,r in [(-.018,.032,.013),(.019,-.008,.0055)]:
            bead(s,f,PEARL,(k*.092+x,y,-.243),r)
        egg(s,f,'Peach',(k*.14,-.066,-.201),(.029,.013,.007),k*10,n=9,h=5)
        egg(s,f,'Snow face',(.102*k,.091,-.178),(.114,.037,.029),k*13,n=15)
        for j in range(3):
            egg(s,f,'Down' if j%2 else 'Quill',(k*(.169-.029*j),.143,.003+.025*j),
                (.041,.086-.01*j,.044),-k*(32-6*j))
    turned(s,f,(0,-.037,-.19),[(-.054,0,0,0,-.04),(.001,.031,.049,0,-.012),
           (.029,.036,.036,0,0),(.047,0,0,0,.003)],14,GOLD)

def postal_trim(s,f,pt):
    # Two rows of warm lights, cedar swags and rolled snow at the gable.
    for k in (-1,1):
        swag(s,f,pt(.77*k,2.534,-.209),pt(2.24*k,2.532,-.21),.241,.81,12)
        for i in range(14):
            x=(i+.4)*.187
            h=4.486-.691*x
            egg(s,f,SNOW,pt(x*k,h,-.524),(.197,.108+.023*sin(1.9*i),.159),-35*k,n=9,h=5)
            if i%2:bead(s,f,LIT,pt(x*k,h-.282,-.569),.051)
        for i in range(7):
            x=1.38*k+(i-3)*.145
            egg(s,f,'Evergreen',pt(x,.896,-.238),(.142,.081,.095),24*(-1)**i,n=8,h=4)
            if i%2:bead(s,f,'Cranberry',pt(x,.901,-.317),.044)
        for i in range(3):
            x=k*1.38+(i-1)*.162
            h=.916+.052*(i%2)
            s.log('Cream',f,pt(x,.85,-.161),pt(x,h+.106,-.161),.034,8,PAPER)
            egg(s,f,LIT,pt(x,h+.156,-.161),(.023,.05,.024),n=7,h=4)
        # Parcel ties and tiny brass drawer studs.
        for u in (.72,1.69):
            for h in (.242,.591):
                bead(s,f,GILT,pt(k*u,h,2.468),.024)
        swag(s,f,pt(.453*k,2.254,3.036),pt(1.804*k,2.266,3.036),.079,.649,13)
        bow(s,f,pt(1.138*k,2.209,2.964),.126)
        for row in range(3):
            for j in range(3):
                x=k*(.648+.46*j)
                y=1.01+row*.399
                if not (k==1 and row==1) and (row*3+j+k)%3 and (row+j+k)%4==0:
                    s.box('Tanned leather',f,pt(x,y+.092,3.183),(.32,.19,.26))
                    s.box('Cream',f,pt(x,y+.092,3.183),(.027,.204,.271))
                    s.box('Cream',f,pt(x,y+.092,3.183),(.331,.021,.273))
                    bead(s,f,RED,pt(x,y+.096,3.039),.028)
    for d in (.344,.401):loop(s,f,GILT,pt(0,2.54,3.277),d,.009,2,44)
    for i in range(48):
        a=tau*i/48
        if i%4:bead(s,f,'Cocoa',pt(.327*sin(a),2.54+.327*cos(a),3.278),.008,6)
    bow(s,f,pt(-1.191,1.166,2.787),.067)
    bow(s,f,pt(-1.979,1.14,2.418),.067)
    loop(s,f,GILT,pt(-.553,1.009,2.67),.067,.01,1,16)
    for j in range(7):
        egg(s,f,'Glaze',pt(-.596-.021*j,1.136+.04*j,2.63),(.039,.012,.009),-32,n=7,h=4)
    for i in range(2):
        s.box('Night steel',f,pt(1.647,.235+i*.757,.801),(.679,.056,.651))
        s.box('Copper',f,pt(1.647,.217+i*.757,.801),(.679,.016,.654))
    for d in (-1,1):
        for j in range(4):
            bead(s,f,GILT,pt(1.306,.31+j*.173,.801+.25*d),.024)
    # Piped kettle lid and wrapped bail, then the stitched mittens by the stove.
    for h,r in [(1.146,.156),(1.303,.119),(1.326,.127)]:
        loop(s,f,COPPER,pt(1.51,h,.65),r,.009,1,20)
    bead(s,f,'Tanned leather',pt(1.51,1.36,.65),.038)
    tube(s,f,'Tanned leather',[pt(1.51,1.23+.274*sin(a),.65+.145*cos(a))
                                for a in [pi*j/24 for j in range(9,16)]],.025,7)
    for h in (1.24,2.345):
        loop(s,f,GOLD,pt(1.755,h,.871),.178,.018,1,22)
    for k in (-1,1):
        z=1.953+.287*k
        m=RED if k<0 else PINE
        loop(s,f,GOLD,pt(1.813,1.519,z),.034,.007,0,12)
        egg(s,f,m,pt(1.86,1.415,z),(.051,.124,.099),n=12,h=7)
        egg(s,f,m,pt(1.855,1.35,z+.091*k),(.042,.084,.044),n=9,h=6)
        egg(s,f,'Glaze',pt(1.858,1.112,z),(.059,.049,.103),n=11,h=6)
        for j in range(6):
            t=tau*j/6
            s.log(PAPER,f,pt(1.807,1.396,z),pt(1.812,1.396+.061*cos(t),z+.056*sin(t)),.006,5,PAPER)
        for y in (1.222,1.254):
            s.box(GILT,f,pt(1.821,y,z),(.012,.018,.147))
    for i in range(6):
        z=1.537+i%3*.21+(i//3)*.104
        loop(s,f,'Chestnut',pt(1.553+.038*sin(i%3+i//3),.273+.181*(i//3),z),.064,.006,0,12)


def cylinder(s,f,p,axis,r,length,m,cap=None,n=24):
    s.log(m,f,add(p,mul(axis,-length/2)),add(p,mul(axis,length/2)),r,n,cap or m)

def valve(s,f,p,r,normal,rim):
    # A turned hand wheel with worn gold finger grips, lug nuts and fluted boss.
    u=cross((0,1,0),normal)
    def at(t,radius,offset=0):
        return add(p,add(add(mul(u,r*radius*cos(t)),(0,r*radius*sin(t),0)),mul(normal,offset*r)))
    tube(s,f,rim,[at(tau*i/48,1) for i in range(48)],r*.105,9,True)
    tube(s,f,'Gilt',[at(tau*i/40,.906) for i in range(40)],r*.024,6,True)
    for i in range(5):
        t=tau*i/5
        s.log(rim,f,at(t,.12),at(t,.97),.076*r,9,rim)
        for h in (.33,.736):
            s.log(GILT,f,at(t,h),at(t,h+.102),r*.094,9,GOLD)
        bead(s,f,GOLD,at(t,.999,.076),.087*r)
        cylinder(s,f,at(t,.982,.161),normal,.046*r,r*.043,INK,n=6)
    for z,w,h,m,n in [(-.22,.211,.58,INK,14),(.084,.292,.144,GOLD,20),
                      (.173,.212,.071,INK,18),(.235,.143,.101,GILT,6)]:
        cylinder(s,f,at(0,0,z),normal,w*r,h*r,m,n=n)

def furnace(s,f,a):
    for k in (-1,1):
        x=k*1.094
        for h in (.431,.953,1.539):
            cylinder(s,f,a(h,x,0),(0,1,0),.129,.064,'Night steel',n=14)
            for d in (-1,1):cylinder(s,f,a(h+.036*d,x,0),(0,1,0),.132,.016,GILT,n=14)
        tube(s,f,COPPER,[a(1.858,.63*k,-.208),a(2.14,.63*k,-.208),
             a(2.234,.727*k,-.208),a(2.234,1.438*k,-.208),a(2.169,1.557*k,-.208),a(2.169,1.557*k,.74)],.063,10)
        for d in (0,.341,.69):
            cylinder(s,f,a(2.169,k*1.557,d),(0,0,1),.086,.054,GOLD,n=10)
        # A lamp at the foot of each water sight glass.
        bead(s,f,'Mint glass',a(1.099,k*.51,-.755),.036)
    for h,r in [(.534,.388),(1.43,.345)]:
        loop(s,f,GILT,a(h,0,-.879),r,.014,2,40)
        for j in range(12):
            t=tau*j/12
            bead(s,f,'Night steel',a(h+r*sin(t),r*cos(t),-.896),.018)
    for i in range(-24,25):
        if i%4:
            t=i*pi/32
            s.log('Cocoa',f,a(1.43+.241*cos(t),.241*sin(t),-.894),
                a(1.43+.26*cos(t),.26*sin(t),-.894),.0045,5,'Cocoa')
    for i in range(8):
        t=(i-4)*.18
        s.log('Ruby' if i>4 else PINE,f,a(1.43-.146*cos(t),.146*sin(t),-.892),
                a(1.43-.156*cos(t),.156*sin(t),-.892),.011,6,GOLD)
    # A service chest, a wrench and an oil can beside the shift log.
    tube(s,f,'Tanned leather',[(x,y,-21.931) for x,y in
        [(-8.028,-2.454),(-8.028,-2.386),(-8,-2.362),(-7.8,-2.362),(-7.772,-2.386),(-7.772,-2.454)]],.019,8)
    for k in (-1,1):
        s.box('Night steel',f,(-7.9+.227*k,-2.597,-21.94),(.044,.312,.335))
        for h in (-2.693,-2.572):bead(s,f,GILT,(-7.9+.227*k,h,-22.113),.013)
    loop(s,f,SILVER,(-7.647,-2.724,-22.242),.043,.012,1,14)
    s.plank(SILVER,f,(-7.641,-2.723,-22.242),(-7.423,-2.723,-22.286),.039,.017)
    for k in (-1,1):s.plank(SILVER,f,(-7.445,-2.723,-22.282),(-7.373,-2.723,-22.287+k*.043),.025,.014)
    turned(s,f,(-7.383,-2.747,-21.734),[(0,.081,.081,0,0),(.124,.071,.071,0,0),
        (.185,.022,.022,0,0),(.267,.009,.009,.061,0)],12,lambda i,j: PINE if j==0 else GOLD)
    for y in (-2.719,-2.65):loop(s,f,GOLD,(-7.383,y,-21.734),.079,.009,1,16)

def tea(s,f):
    for k in (-1,1):
        x=-10.43+k*.697
        for h in (4.748,5.12):
            bead(s,f,GILT,(x,h,-30.867),.021)
        loop(s,f,GOLD,(x,4.952,-30.874),.076,.014,2,16)
    s.box('Tanned leather',f,(-10.43,4.963,-30.842),(.991,.29,.022))
    for h in (4.816,5.111):s.box(GOLD,f,(-10.43,h,-30.861),(1.005,.016,.016))
    swag(s,f,(-11.035,5.225,-30.887),(-9.826,5.225,-30.887),.115,.65,12)
    bow(s,f,(-10.43,5.097,-30.954),.096)
    # Scalloped saucers, lemon slices and a ribbed copper thermos.
    for x in (-10.91,-10.655):
        cylinder(s,f,(x,5.268,-30.527),(0,1,0),.103,.015,'Glaze')
        for y,r in [(5.275,.101),(5.301,.068),(5.386,.076)]:loop(s,f,GOLD,(x,y,-30.527),r,.0055,1,18)
        cylinder(s,f,(x,5.393,-30.527),(0,1,0),.065,.006,'Cocoa')
        cylinder(s,f,(x+.021,5.4,-30.526),(0,1,0),.037,.008,'Brioche',PAPER,n=14)
        bead(s,f,'Glaze',(x,5.342,-30.597),.018)
    for y,r,h,m in [(5.294,.101,.064,GOLD),(5.434,.093,.261,'Night pine'),(5.56,.098,.02,GILT),
                     (5.599,.071,.066,GOLD),(5.665,.086,.079,'Ruby')]:
        cylinder(s,f,(-11.018,y,-30.219),(0,1,0),r,h,m)
    for i in range(3):
        x=-10.689+i*.109
        cylinder(s,f,(x,5.285,-30.178),(0,1,0),.061,.041,'Brioche',n=14)
        loop(s,f,'Glaze',(x,5.307,-30.178),.039,.006,1,12)
        bead(s,f,'Cranberry',(x,5.308,-30.178),.017)
    swag(s,f,(-11.384,6.754,-31.434),(-12.5,6.754,-31.434),.123,.676,10)

def clock_case(s,f,gear):
    loop(gear,f,GILT,(0,0,-.037),.426,.014,2,42)
    for j in range(6):
        a=tau*j/6
        cylinder(gear,f,(.427*cos(a),.427*sin(a),-.055),(0,0,1),.028,.039,INK,GILT,8)
        tube(gear,f,GOLD,[(r*cos(a+d),r*sin(a+d),-.027) for r,d in
             [(.139,.08),(.24,.092),(.333,.154),(.401,.303)]],.012,6)
    loop(gear,f,COPPER,(0,0,-.011),.281,.011,2,35)
    for k in (-1,1):
        for j in range(6):
            x=k*(.1+j*.202)
            egg(s,f,SNOW,(x,6.936,-30.021),(.177,.076+.047*sin(j*2.31),.086),n=9,h=4)
            if j%2:
                turned(s,f,(x,6.933,-30.071),[(-.158-.076*cos(j),0,0,0,0),(0,.038,.038,0,0)],6,'Icicle')
        swag(s,f,(k*.12,6.852,-29.976),(k*1.098,6.85,-29.976),.079,.596,9)
        for d in (-1,1):
            cylinder(s,f,(k*.879,6.308+.217*d,-29.845),(0,0,1),.043,.05,GOLD,PEARL,9)
    for i in range(3):
        x=i*.294-.294
        s.box(GOLD,f,(x,5.289,-29.864),(.023,.367,.028))
        cylinder(s,f,(x,5.277,-29.9),(0,0,1),.086,.061,GOLD,'Tanned leather')
        bead(s,f,GILT,(x,5.277,-29.936),.034)

def optics(s,f,lens,right,up,axis):
    # Knurled eyecup, nested glass, longitudinal brass strips and focus dial.
    for d,w,r,m in [(-.793,.021,.12,'Night steel'),(-.804,.013,.114,GOLD),(-.814,.015,.099,NAVY),
                    (-.824,.012,.079,'Glacier'),(-.831,.011,.066,'Grotto ice deep'),
                    (.91,.033,.248,'Night steel'),(1.079,.029,.246,'Night steel'),(1.14,.025,.186,'Glacier')]:
        cylinder(s,f,lens(d),axis,r,w,m,n=36)
    for d in (-.202,.31,.79):
        r=.146 if d<.32 else .185
        for j in range(12):
            q=add(mul(up,r*cos(tau*j/12)),mul(right,r*sin(tau*j/12)))
            bead(s,f,GILT,add(lens(d),q),.017,6)
            if d<0 and j%2==0:
                s.log(GILT,f,add(lens(d),q),add(lens(.309),q),.009,6,GOLD)
    for x,r,w,m in [(0,.031,.556,GOLD),(.246,.084,.033,INK),(.271,.068,.028,GILT),(.297,.041,.035,RED)]:
        cylinder(s,f,add(lens(-.098),mul(right,x)),right,r,w,m,n=20)
    for i in range(14):
        a=tau*i/14
        bead(s,f,GOLD,add(lens(-.098+.082*cos(a)),add(mul(right,.246),mul(up,.082*sin(a)))),.012,6)
    for k in (-1,1):
        bead(s,f,PEARL,add(lens(-.837),add(mul(right,.022*k),mul(up,.027*k))),.011 if k==1 else .006)
    for d in (.39,.539,.704):
        cylinder(s,f,lens(d),axis,.185,.009,GILT,n=28)


def rooftop_fittings(s,f):
    """The glass clock chamber and a compass rose inlaid in the telescope deck."""
    for side in (-1,1):
        # Cover the blank sides of the station tower without obscuring either face.
        s.box('Night pine',f,(1.358*side,5.92,-28.43),(.054,1.99,1.99))
        for z in (-29.36,-27.49):
            s.box('Walnut',f,(1.39*side,5.92,z),(.132,1.97,.141))
            for y in (5.29,6.65):
                s.box(GOLD,f,(1.39*side,y,z),(.151,.062,.152))
        for y in (5.47,6.7):
            s.box('Chestnut',f,(1.411*side,y,-28.43),(.117,.145,1.94))
            s.box(GOLD,f,(1.474*side,y,-28.43),(.019,.033,1.96))
        for i in range(3):
            z=-28.43+.503*(i-1)
            s.box(INK,f,(1.411*side,6.085,z),(.063,1.06,.469))
            s.box('Window glass',f,(1.45*side,6.085,z),(.019,.935,.353))
            for y in (5.899,6.28):
                s.box(GOLD,f,(1.475*side,y,z),(.029,.032,.402))
            s.box(DARK,f,(1.475*side,6.08,z),(.034,.964,.027))
            for j in range(2):
                egg(s,f,SNOW,(1.457*side,6.864,z+.226*(j-.5)),(.094,.079+.026*sin(i+j),.21),n=8,h=4)
        # Tall inlaid door panels and brass diamond studs below the chart.
        x=.236+side*.277
        for k in (-1,1):
            s.box(GOLD,f,(x+.195*k,4.84,-39.336),(.012,.59,.014))
            s.box(GOLD,f,(x,4.84+k*.287,-39.336),(.389,.012,.014))
            s.box(GILT,f,(.236+k*.548,5.342,-39.717),(.012,.008,.579))
        loop(s,f,GOLD,(x,4.84,-39.327),.111,.009,2,24)
        for j in range(8):
            a=tau*j/8
            r=.156 if j%2==0 else .091
            s.plank(GILT,f,(x,4.84,-39.323),(x+r*cos(a),4.84+r*sin(a),-39.323),.021,.018,(0,0,1))
        bead(s,f,'Polar blue',(x,4.84,-39.308),.037)
        s.box(GOLD,f,(.236,5.342,-39.717+.279*side),(1.108,.008,.012))
        for j in range(13):
            s.box(GILT,f,(-.261+.081*j,5.342,-39.717+.252*side),(.009,.009,.035 if j%3 else .068))
    x,z=-1.43,-39.542
    cylinder(s,f,(x,4.397,z),(0,1,0),.648,.015,NAVY,'Starlit',48)
    for r in (.276,.538,.634):
        loop(s,f,GOLD,(x,4.405,z),r,.009,1,48)
    for i in range(32):
        a=i*tau/32
        def tick(r):return (x+r*cos(a),4.409,z+r*sin(a))
        s.plank(GILT,f,tick(.562),tick(.616),.027 if i%4==0 else .012,.009)
        if i%4==0:
            tip=tick(.517 if i%8==0 else .37)
            for k in (-1,1):
                q=tick(.118)
                s.plank('Soft gold' if k==1 else COPPER,f,
                        add(q,(-k*.037*sin(a),0,k*.037*cos(a))),tip,.035,.008)
    # Windblown rests along the lee edges leave the main approach clear.
    for x0,z0,h,n in [(-3.12,-40.141,4.388,16),(-12.53,-30.014,4.606,10)]:
        for j in range(n):
            r=.133+.068*sin(j*2.75)
            egg(s,f,SNOW,(x0+.377*j,h,z0),(.294,r*.61,.11+r*.31),n=8,h=4)


def rooftop_trim(s,f,at,u,count):
    # Greenery tied on the outside of the rail so it cannot catch the camera.
    u+=.052 if u>0 else -.052
    for i in range(count):
        a=at(i/count,.824,u)
        b=at((i+1)/count,.824,u)
        swag(s,f,a,b,.164,.74,10)
    for i in range(count+1):
        bead(s,f,RED,at(i/count,.823,u),.062)
        s.box(GOLD,f,at(i/count,.89,u),(.131,.045,.132))
