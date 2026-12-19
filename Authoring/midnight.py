"""Midnight special. Scene coordinates are relative to Moon Halt in the estate."""
from math import cos, sin, pi, tau
from places import Shape, draw_parts
from owlpost import GOLD, INK, DARK, PINE, LIT, RED, PAPER, turned, oval
from stargate import NAVY, ICE, PEARL

SNOW='Moon snow'
FROST='Moonlit ice'
GLASS='Crystal glass'
VELVET='Wine velvet'
STAR='Star glass'



def night_train(p,data):
    layout=dict(punch=[-2.83,-2.535,-15.949],clock=data['clockAt'],platform=[-1.3,-2.8,-14.52],
                dock=[-1.3,-2.76,-11.86],straight=20.,radius=9.,spacing=.61,boarding=6.,duration=24.,approach=5.)
    p.route['lock']['stars']['line']['ride']=layout
    f=p.F
    s=p.shape
    # Press bed, visible counterweights and gilded registration pins.
    for k in (-1,1):
        s.box(GOLD,f,(-2.949,-2.481,-15.949+k*.102),(.028,.218,.023))
        s.box(INK,f,(-2.94,-2.369,-15.949+k*.102),(.042,.03,.043))
    hour=Shape()
    hour.log(GOLD,f,(.024,-.041,0),(.024,.258,0),.027,7,GOLD)
    oval(hour,f,LIT,(.024,.227,0),(.021,.057,.047),sides=6)
    seal=Shape()
    seal.log(RED,f,(.082,.007,0),(.082,.016,0),.052,12,GOLD)
    seal.log(INK,f,(.082,.016,0),(.082,.019,0),.028,9,INK)
    # Roll-down platform blind conceals the line until both tickets are punched.
    blind=Shape()
    blind.box(NAVY,f,(0,0,0),(3,2.54,.136))
    for i in range(13):
        h=(i-6)*.19
        blind.box('Post blue',f,(0,h,-.072),(2.96,.172,.028))
        blind.box(GOLD,f,(0,h-.083,-.091),(2.967,.009,.015))
    blind.log(GOLD,f,(0,.092,-.087),(0,.092,-.117),.718,36,NAVY)
    for i in range(12):
        a=i*tau/12
        oval(blind,f,LIT,(.616*sin(a),.092+.616*cos(a),-.122),(.039,)*3,sides=6)
    blind.log(PEARL,f,(0,.092,-.115),(0,.092,-.138),.446,26,PEARL)
    blind.log(NAVY,f,(.174,.192,-.136),(.174,.192,-.155),.388,26,NAVY)
    for k in (-1,1):
        for i in range(4):
            blind.box(GOLD,f,(k*(.796+i*.16),.092,-.104),(.087,.134,.027))
        x=-1.3+1.498*k
        s.box(INK,f,(x,-2.379,-13.619),(.136,2.508,.194))
        s.box(GOLD,f,(x,-2.379,-13.731),(.053,2.514,.034))
        s.box(LIT,f,(x,-2.125,-13.761),(.079,.469,.038))
    s.box(DARK,f,(-1.3,-1.176,-13.68),(3.141,.191,.227))
    s.box(GOLD,f,(-1.3,-1.279,-13.68),(3.131,.032,.219))
    s.box(INK,f,(-1.3,-3.479,-13.662),(3,.344,.197))
    for i in range(13):
        s.box(GOLD,f,(-2.705+i*.234,-3.293,-13.665),(.134,.034,.203))
    # Twin floor lights guide a visitor to the gate on the right.
    for k in (-1,1):
        for i in range(4):
            d=-15.723+i*.487
            s.log(LIT,f,(-1.30,-3.61,d),(-1.30+k*.123,-3.61,d-.09),.015,5,LIT)
    rod=Shape()
    for k in (-1,1):
        rod.box(GOLD,f,(0,0,.942*k),(2.524,.061,.044))
        for x in (-1.232,-.694,.694,1.232):
            rod.log(INK,f,(x,0,.942*k),(x,0,.982*k),.064,8,GOLD)
    data['night']=dict(rod=draw_parts(rod),hour=draw_parts(hour),seal=draw_parts(seal),blind=draw_parts(blind),
        engine=locomotive(f),coach=carriage(f),route=cavern(f,layout))


    from snow_village import stop
    stop(p,data,layout)


def chassis(s,f,length):
    # The passenger's capsule centre is local zero, the deck is 85 cm lower.
    s.box(INK,f,(0,-1.011,0),(length,.23,1.734))
    s.box(DARK,f,(0,-.881,0),(length,.084,1.82))
    for k in (-1,1):
        s.box(GOLD,f,(0,-.935,.923*k),(length,.066,.062))
        for x in (-1.232,-.694,.694,1.232):
            s.log(RED,f,(x,-1.127,.52*k),(x,-1.127,.873*k),.264,14,RED)
            s.log(GOLD,f,(x,-1.127,.879*k),(x,-1.127,.909*k),.139,12,INK)
        for j in range(10):
            x=(j-4.5)*.344
            s.log(GOLD,f,(x,-1.041,.86*k),(x,-1.041,.899*k),.031,6,GOLD)
        s.box(INK,f,(length*.5*k,-1.009,0),(.322,.096,.254))


def locomotive(f):
    s=Shape()
    chassis(s,f,3.84)
    s.log(PINE,f,(-.786,-.209,0),(1.614,-.209,0),.618,24,INK)
    for a in (-.478,.055,.59,1.23,1.589):
        s.log(GOLD,f,(a,-.209,0),(a+.063,-.209,0),.637,24,GOLD)
    s.log(INK,f,(1.645,-.209,0),(1.695,-.209,0),.513,24,INK)
    s.log(GOLD,f,(1.69,-.209,0),(1.731,-.209,0),.397,24,GOLD)
    s.log(LIT,f,(1.73,-.209,0),(1.755,-.209,0),.318,20,LIT)
    for i in range(11):
        z=.151*(i-5)
        s.plank(RED,f,(1.784,-.822,z),(2.127,-1.273,z),.109,.085)
    for h,r,top,m in [(.27,.191,.733,INK),(.68,.248,.819,GOLD),(.77,.294,.99,INK),(.986,.34,1.072,GOLD)]:
        s.log(m,f,(1.067,h,0),(1.067,top,0),r,14,INK)
    oval(s,f,GOLD,(-.041,.415,0),(.219,.235,.219))
    s.box(RED,f,(-1.223,-.059,0),(1.227,1.481,1.63))
    for k in (-1,1):
        s.box(LIT,f,(-1.247,.382,k*.822),(.816,.46,.025))
        for x in (-1.689,-1.244,-.799):
            s.box(GOLD,f,(x,.39,k*.851),(.056,.596,.045))
        s.box(GOLD,f,(-1.224,-.201,k*.825),(1.24,.047,.043))
        s.box(LIT,f,(-1.851,.437,k*.396),(.024,.373,.502))
        # Crescent medallion in relief, carriage number studs and footplate.
        s.log(GOLD,f,(-1.231,-.489,.828*k),(-1.231,-.489,.851*k),.247,20,NAVY)
        s.log(PEARL,f,(-1.231,-.489,.851*k),(-1.231,-.489,.86*k),.189,18,PEARL)
        s.log(NAVY,f,(-1.17,-.442,.861*k),(-1.17,-.442,.872*k),.168,18,NAVY)
        for a in (-1.645,-.83):
            for j in range(3):s.box(GOLD,f,(a,-.381-.116*j,.837*k),(.086,.056,.028))
        for a in (-.49,.08,.61,1.24):
            s.log(GOLD,f,(a,-.22,.61*k),(a,-.22,.693*k),.058,8,INK)
        s.log(GOLD,f,(-.54,.162,.63*k),(1.478,.162,.63*k),.022,6,GOLD)
        s.log(GOLD,f,(-.7,-.585,.71*k),(1.53,-.585,.71*k),.043,8,GOLD)
    s.box(NAVY,f,(-1.22,.891,0),(1.528,.154,1.928),top=SNOW)
    for x in (-1.723,-.697):
        for k in (-1,1):s.box(GOLD,f,(x,.731,k*.746),(.079,.262,.078))
    return draw_parts(s)


def carriage(f):
    s=Shape()
    chassis(s,f,3.681)
    for i in range(13):
        s.box('Chestnut' if i%3 else DARK,f,(-1.656+.276*i,-.836,0),(.265,.027,1.759))
    for k in (-1,1):
        s.box(GOLD,f,(1.73*k,-.46,0),(.048,.051,1.81))
        s.box(PINE,f,(1.734*k,-.673,0),(.125,.392,1.81))
        for j in (-1,1):
            x,z=k*1.701,j*.859
            for m,a,b,r in [(PINE,-.842,1.274,.07),(GOLD,-.693,-.539,.088),
                            (GOLD,.908,1.076,.097),(GOLD,1.13,1.271,.087)]:
                s.log(m,f,(x,a,z),(x,b,z),r,8,GOLD)
            s.plank(GOLD,f,(x,.78,z),(x-.387*k,1.219,z),.063,.055,(0,0,1))
            s.box(PINE,f,(1.329*k,-.642,z),(.813,.404,.099))
            s.box(GOLD,f,(1.329*k,-.419,z),(.824,.046,.12))
            oval(s,f,LIT,(1.349*k,.986,z),(.074,.125,.074),sides=7)
        # Upholstered seats face the lake, with a brass grab rail at each end.
        x=k*.61
        s.box(DARK,f,(x,-.68,-.012),(.98,.331,.677))
        s.box(VELVET,f,(x,-.468,-.012),(1.021,.147,.732))
        s.box(VELVET,f,(x,-.109,-.436),(1.031,.902,.158))
        for j in (-1,1):
            s.box(GOLD,f,(x+.496*j,-.102,-.436),(.034,.916,.174))
        for j in range(4):
            oval(s,f,VELVET,(x+.239*(j-1.5),-.111,-.361),(.144,.426,.067),sides=7)
        for j in range(3):
            oval(s,f,GOLD,(x+.239*(j-1),-.014,-.314),(.035,.035,.022),sides=6)
        s.box(GOLD,f,(x,.334,-.464),(1.036,.032,.148))
        s.box(DARK,f,(x,-.113,-.522),(.961,.811,.052))
        s.box(PINE,f,(x,-.113,-.55),(.829,.714,.025))
        for j in range(8):
            a=j*pi/4
            h=.246 if j%2==0 else .141
            s.log(GOLD,f,(x,-.074,-.569),(x+h*sin(a),-.074+h*cos(a),-.569),.021,6,GOLD)
        oval(s,f,STAR,(x,-.074,-.594),(.063,.063,.027),sides=7)
        s.box(GOLD,f,(0,1.144,k*.949),(3.761,.069,.09))
        for j in range(13):oval(s,f,LIT,((j-6)*.271,1.063,k*.944),(.036,.061,.034),sides=6)
    s.box(PINE,f,(0,1.251,0),(3.838,.153,2.009))
    s.box(GOLD,f,(0,1.344,0),(3.876,.049,2.035))
    s.box(NAVY,f,(0,1.412,0),(3.776,.102,1.901),top=SNOW)
    return draw_parts(s)


def cavern(f,layout):
    s=Shape()
    x,y,z=layout['dock']
    r,l=layout['radius'],layout['straight']
    half=l+r*pi
    def rail(d,u=0,h=-1.394):
        a=(d+l/2)%(2*half)
        k=1 if a<half else -1
        a%=half
        t=max(0,a-l)/r
        return x+k*(min(a,l)-l/2+(r-u)*sin(t)),y+h,z+r-k*(r-u)*cos(t)
    # Trestle crosses a shallow mirror of ice. Warm lamps, silver rails.
    for j in range(104):
        a,b=2*half*j/104,2*half*(j+1)/104
        for k in (-1,1):
            u=.656*k
            s.plank('Orbit brass',f,rail(a,u),rail(b,u),.078,.082)
            if j%4==0:
                s.log(INK,f,rail(a,u,-1.55),rail(a,u,-5.45),.168,7,INK)
        s.plank(DARK,f,rail(a,0,-1.698),rail(b,0,-1.698),1.866,.261)
        for d in (a,(a+b)/2):
            s.plank('Chestnut',f,rail(d,-1.044,-1.508),rail(d,1.044,-1.508),.164,.143)
        if 3<j<101 and j%5==0:
            for k in (-1,1):
                def mast(h):return rail(a,k*1.516,h-(1.094 if k>0 else .325))
                s.log(GOLD,f,rail(a,k*1.516,-1.743),mast(.243),.044,7,INK)
                s.box(LIT,f,mast(.446),(.123,.354,.123))
                s.box(INK,f,mast(.708),(.231,.115,.231))
                s.log(GOLD,f,mast(.71),mast(.871),.046,6,GOLD)
    s.box('Night lake',f,(x,-8.309,z+r),(49,.24,20.96))
    s.box('Cave sky',f,(x,-.885,z+r),(49,.183,20.96))
    for k in (-1,1):
        s.box('Cave sky',f,(x+24.34*k,-4.511,z+r),(.15,7.744,20.98))
    s.box('Cave sky',f,(x,-4.511,z+r+10.394),(49,7.744,.138))
    for k in (-1,1):
        s.box('Cave sky',f,(x+k*12.91,-4.511,z-1.459),(22.86,7.744,.138))
    s.box(INK,f,(x,-5.933,z-1.459),(3,4.92,.142))
    s.box(INK,f,(x,-1.06,z-1.459),(3,.374,.142))
    # A distant band of frosted constellations beyond the track.
    for j in range(216):
        a=tau*j/216
        tx,tz=cos(a),sin(a)
        scale=min(24.09/max(.001,abs(tx)),10.21/max(.001,abs(tz)))
        px,pz=x+scale*tx,z+r+scale*tz
        py=-1.18-2.89*(.5+.5*cos(j*2.23))
        size=.023+.018*(1+sin(j*3.72))
        if abs(px-x)<1.55 and pz<z:continue
        if j%9==0:
            s.box(STAR,f,(px,py,pz),(.037,.325,.037))
            s.box(GLASS,f,(px,py,pz),(.199,.042,.041) if abs(tx)<.919 else (.041,.042,.199))
        else:
            s.box(GLASS if j%4 else STAR,f,(px,py,pz),(size,size,size))
    # Scattered enamel stars and blue-green bands in the ice roof.
    for i in range(142):
        a,b=22.8*sin(i*3.299),10.21*cos(i*2.38)
        oval(s,f,LIT if i%7==0 else PEARL,(x+a,-1.043,z+r+b),(.036,.015,.036),sides=5)
    for i in range(79):
        k=-1 if i%2 else 1
        u=x+22.77*sin(i*1.633)
        v=z+r+10.212*k
        if k<0 and abs(x-u)<1.64: continue
        rock(s,f,u,-8.209,v,1.98+3.43*(.5+.5*sin(3.03*i)),.45)
    for i in range(36):
        k=-1 if i%2 else 1
        u=x+k*(12.27+2.38*sin(1.857*i))
        v=z+r+4.328*cos(i*1.366)
        rock(s,f,u,-8.21,v,3.081+3.906*(.5+.5*cos(.831*i)),.679)
    for i in range(46):
        a=i*tau/46
        oval(s,f,ICE if i%3 else LIT,(x+10.94*sin(a),-7.982,z+r+5.128*cos(a)),(.086,.271,.077),sides=5)
    return draw_parts(s)


def rock(s,f,x,y,z,h,r):
    turned(s,f,(x,y,z),[(0,r,r,0,0),(.764*h,.671*r,.691*r,.217,0),
           (h,0,0,.382,.037)],5,lambda j,k:([GLASS,'Aurora blue',FROST,'Aurora violet',FROST][j%5] if k else
           [NAVY,'Post blue','Grotto ice','Cave sky','Grotto ice deep'][j%5]))


def fir(s,f,x,y,z,h):
    """Deeply scalloped boughs. Offset snow caps leave the green tips visible."""
    s.log('Chestnut',f,(x,y,z),(x,y+.42*h,z),.076,8,'Chestnut')
    for j in range(5):
        r=h*(.244-.032*j)
        angle=j*.576+x+z
        teeth=9-j
        def point(i,ratio,dy,sag):
            a=angle+i*pi/teeth
            lobe=(1-.17*(i%2))*(1+.075*cos(3*a))
            u=r*ratio*lobe
            return (x+u*cos(a),y+h*(.116+j*.167+dy+sag*(i%2)+.013*sin(a*2)),z+u*sin(a))
        rings=[(.44,.022,.012),(1,0,.046),(.831,.079,.045),(.944,.061,.049),
               (.769,.122,.046),(.406,.208,.024),(.082,.298,0)]
        for k,(a,b) in enumerate(zip(rings,rings[1:])):
            for i in range(teeth*2):
                m=('Evergreen' if k==0 else 'Fir tip' if k==1 else SNOW)
                s.quad(m,*(f.p(point(u,*v)) for u,v in [(i,a),(i,b),(i+1,b),(i+1,a)]))
        for i in range(0,teeth,2):
            pos=point(2*i,.917,.028,0)
            scale=min(1,h*.615) if h<1.11 else 1
            oval(s,f,'Cranberry' if (j+i//2)%3==0 else LIT,pos,(.04*scale,.048*scale,.04*scale),sides=5)
