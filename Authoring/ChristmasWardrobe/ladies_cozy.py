"""Pippa on the ice and Marta at the Christmas cookie exchange."""
from math import cos, pi, sin, tau

from footwear import SOLE, cuff, upper, welt
from guest_cozy import snowflake
from mens import Atelier, arc_points, moving_detail
from staff_dj import diffuser
from winter_men import disk_xz, finished_box, holly_spray, paints, ring_xz


def bow(w, center, radius, fabric, trim, facing=-1):
    """Fold the two loops towards the camera and turn their edges back into the knot."""
    x,y,z = center
    for s in (-1,1):
        def loop(t):
            a = t*tau
            u = .5-.5*cos(a)
            return (x+s*radius*u, y+facing*radius*.185*sin(a),
                    z+radius*(.175*u+(.145+.26*u)*sin(a)))
        w.cord('folded velvet loop',arc_points(21,loop),lambda t:radius*(.11+.089*sin(pi*t)),fabric,9)
        w.cord('silk binding',[(u,v+facing*radius*.127,h+.018*radius)
               for u,v,h in arc_points(21,loop)],radius*.029,trim,5)
    w.orb('wrapped knot',center,(radius*.268,radius*.248,radius*.273),fabric,12)
    w.orb('knot jewel',(x,y+facing*radius*.247,z),(radius*.121,radius*.073,radius*.128),trim,10)


def bunny_ear(w,p,index):
    # Cross sections turn along the centre line, all the way around the flop.
    if index==0:
        path=[(-.205,.319,.074),(-.242,.411,.089),(-.285,.548,.115),
              (-.32,.706,.128),(-.331,.825,.112),(-.322,.904,.08),
              (-.307,.945,.042),(-.294,.954,.011)]
    else:
        path=[(.205,.319,.074),(.233,.416,.092),(.262,.526,.111),
              (.316,.619,.112),(.4,.684,.099),(.492,.675,.085),
              (.557,.615,.083),(.597,.539,.094),(.618,.461,.084),
              (.614,.412,.054),(.609,.39,.013)]
    # Smooth the turn over the floppy ear while keeping the sewn end points.
    for _ in range(2):
        path=[path[0]]+[tuple((1-t)*u+t*v for u,v in zip(left,right))
             for left,right in zip(path,path[1:]) for t in (.25,.75)]+[path[-1]]
    count=20
    rings=[]
    for i,(x,z,r) in enumerate(path):
        u,v,_=path[max(0,i-1)]
        a,b,_=path[min(len(path)-1,i+1)]
        length=((b-v)**2+(a-u)**2)**.5
        row=[]
        for j in range(count):
            angle=tau*j/count
            spread=r*sin(angle)
            row.append((x+spread*(b-v)/length, .024-.69*r*cos(angle)-.061*index*i/len(path),
                        z-spread*(a-u)/length))
        rings.append(row)
    ear=w.rings('stuffed ear',rings,p['fur'])
    ear.data.materials.append(p['lilac'])
    for k,poly in enumerate(ear.data.polygons[:count*(len(path)-1)]):
        i,j=divmod(k,count)
        if 1<=i<len(path)-2 and min(j+.5,count-j-.5)<(2 if i in (1,len(path)-3) else 3):
            poly.material_index=1
    details=[ear]
    for j in (3,-3):
        details.append(w.cord('ear seam',[row[j] for row in rings[2:-1]],.005,p['blush'],5))
    moving_detail(details,'BunnyEar',(path[0][0],.024,path[0][1]),
                  'EarFolded' if index else 'EarUpright',motionAxis=(0,-1,0),candleIndex=index)


def bunny(w,p):
    w.lathe('raspberry cap lining',[(-.012,.482,.41),(.012,.506,.427),(.081,.513,.429)],p['berry'])
    w.lathe('plush snow bunny',[(.014,.495,.423),(.049,.556,.467),(.142,.584,.487),
            (.225,.559,.473),(.332,.47,.415),(.411,.334,.32),(.455,.195,.166),
            (.462,.04,.035)],p['fur'],count=48)
    for i,s in enumerate((-1,1)):
        bunny_ear(w,p,i)
        w.orb('polished bead',(s*.201,-.439,.219),(.053,.034,.065),p['plum'],16)
        w.orb('reflected star',(s*.201-.013,-.471,.24),(.015,.006,.016),p['glow'],8)
        w.orb('blush cheek',(s*.318,-.404,.134),(.079,.022,.037),p['blush'],12)
        for j in (-1,1):
            w.cord('whisker',[(s*.281,-.432,.131+j*.012),(s*.386,-.403,.13+j*.031)],
                   .005,p['berry'],5)
        w.cord('embroidered smile',[(0,-.494,.165),(s*.012,-.496,.125),
               (s*.041,-.496,.111),(s*.066,-.49,.116),(s*.08,-.485,.135)],.007,p['plum'],6)
    w.orb('little pink nose',(0,-.493,.173),(.044,.023,.029),p['berry'],12)
    bow(w,(.334,-.274,.389),.148,p['berry'],p['glow'])
    # A tiny embroidered winter landscape sits between the ears on the reverse.
    snowflake(w,0,.492,.186,.135,p['lilac'])
    for s in (-1,1):
        w.star('snow dust',s*.185,.469,.187,.048,.017,4,p['glow'])


def skating_skirt(w,p):
    w.socket='Waist'
    def flutter(x,y,z,a):
        t=max(0,(.18-z)/.24)
        ripple=1+t*.045*cos(12*a)
        return x*ripple,y*ripple,z+t*(.014*cos(12*a)+.035*cos(a)-.018)
    w.lathe('fluted petticoat',[(-.085,.376,.378),(-.068,.379,.38),(.038,.354,.353),
            (.191,.319,.319),(.272,.31,.31)],p['lilac'],flutter,count=96)
    w.lathe('bias cut skirt',[(-.046,.391,.393),(.035,.367,.369),(.146,.336,.334),
            (.221,.319,.319)],p['berry'],flutter,count=96)
    for z,r,m in ((-.048,.395,p['fur']),(-.018,.386,p['blush'])):
        w.lathe('satin hem',[(z,r,r+.002),(z+.013,r-.004,r-.002)],m,flutter,count=96)
    w.lathe('wrap sash',[(.153,.34,.34),(.172,.344,.344),(.244,.326,.326),
            (.26,.314,.314)],p['blush'],lambda x,y,z,a:(x,y,z+.015*sin(a)))
    for i in range(12):
        a=tau*i/12
        def petal(v,h):
            r=.382-.284*h
            return flutter(r*sin(a+v),-r*cos(a+v),h,a+v)
        w.cord('frost embroidery',[petal(v,z) for v,z in
               ((-.145,.043),(0,.112),(.145,.043))],.006,p['blush'],5)
        w.orb('skirt crystal',petal(0,.045),(.013,.013,.014),p['glow'],8)
    # Slender strands of seed pearls meet the velvet bow at one hip.
    for k in range(-9,10):
        a=k*.145
        z=.196+.016*sin(a)-.017*cos(4*a)
        w.orb('seed pearl',(.346*sin(a),-.346*cos(a),z),(.01,)*3,p['pearl'],8)
    bow(w,(-.156,-.317,.194),.083,p['berry'],p['glow'])
    # The tail has one continuous core with a halo of short curls.
    w.orb('powder puff',(0,.398,.144),(.118,.105,.114),p['fur'],16)
    for j in range(11):
        a=tau*j/11
        w.orb('tail curl',(.085*sin(a),.416,.144+.081*cos(a)),(.046,.053,.046),p['fur'],9)
    bow(w,(0,.398,.235),.132,p['berry'],p['glow'],1)


def build_pippa():
    w=Atelier('Pippa')
    p=paints(w.name,{'fur':('fff9f1',.02,.73),'berry':('bf225e',.07,.48),
        'blush':('ff9fbf',.04,.59),'lilac':('bda1ef',.04,.58),'plum':('351938',.1,.29),
        'pearl':('ffded9',.22,.24),'blade':('b4d7ef',.72,.24)})
    p['glow']=diffuser('Pippa / opal snow','eedaff',1.11)
    bunny(w,p)
    w.socket='Body'
    w.lathe('skater bodice',[(-.025,.477,.389),(.02,.489,.397),(.13,.485,.392),
            (.305,.508,.414),(.396,.518,.423),(.466,.495,.402),(.506,.467,.373)],p['blush'])
    def collar(x,y,z,a):
        return x,y,z-.04*cos(a)**4+.016*cos(10*a)
    w.lathe('scalloped capelet',[(.356,.526,.428),(.41,.54,.442),(.478,.524,.426),
            (.536,.474,.388)],p['berry'],collar,count=72)
    w.cord('pearl edging',arc_points(81,lambda t:collar(.53*sin(t*tau),-.435*cos(t*tau),
           .356,t*tau)),.012,p['pearl'],6)
    for s in (-1,1):
        w.cord('bodice seam',[(s*.29,-.357,.358),(s*.242,-.362,.232),(s*.171,-.378,.014)],
               .015,p['berry'],7)
        w.cord('bonnet tie',[(0,-.458,.424),(s*.064,-.468,.371),(s*.111,-.448,.303+.02*s)],
               .011,p['fur'],6)
        w.orb('pearl pompom',(s*.111,-.45,.283+.02*s),(.049,.044,.051),p['pearl'],12)
        w.orb('pom glint',(s*.111-.015,-.488,.3+.02*s),(.012,.007,.012),p['glow'],8)
        snowflake(w,0,s*.424,.151,.105,p['glow'])
    for k in range(3):
        for s in (-1,1):
            w.cord('corset ribbon',[(s*.169,.391,.014+.084*k),(0,.421,.056+.084*k),
                    (-s*.169,.398,.098+.084*k)],.011,p['berry'],6)
    skating_skirt(w,p)
    for s,w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w,'rose welt',.075,.16,.063,SOLE+.025,p['berry'],.018)
        upper(w,'figure skate',[(-.509,.074,.158,.063,.008),(-.488,.071,.141,.06,.008),
              (-.464,.056,.094,.054),(-.429,.049,.054,.051),(-.323,.064,.067,.066)],p['fur'])
        cuff(w,'rolled lilac cuff',-.359,.056,.069,p['lilac'],.006)
        for j in range(3):
            w.cord('pink laces',[(t*.038,-.064-.014*(j==0),-.455+.034*j+t*.009*(-1)**j)
                   for t in (-1,1)],.005,p['berry'],6)
        for y in (-.082,.022):
            finished_box(w,'blade pillar',(.023,.031,.035),(0,y,SOLE+.024),.004,p['blade'])
        w.cord('rocker blade',[(0,.052,SOLE+.006),(0,-.114,SOLE+.006),
               (0,-.142,SOLE+.016),(0,-.154,SOLE+.04)],.007,p['blade'],7)
        w.orb('pearl stud',(s*.076,0,-.332),(.012,.016,.016),p['pearl'],9)


def marta_hair(w,p):
    silver,light,brass=p['silver'],p['shine'],p['gold']
    w.lathe('swept silver hair',[(.002,.492,.416),(.065,.522,.441),(.182,.487,.41),
            (.262,.411,.354),(.334,.31,.259),(.38,.165,.155),(.392,.034,.034)],silver)
    # The side curls stop at the lower rims. The back stops above the battery.
    for i in range(11):
        a=pi+(i-5)*.286
        w.cord('rolled nape',[(r*sin(a+twist),-r*.854*cos(a+twist),z) for r,twist,z in
               ((.264,.12,.296),(.438,.074,.19),(.501,0,.038),(.533,-.034,-.101),
                (.514,-.076,-.169))],lambda t:.043+.052*sin(pi*t),light if i%3==1 else silver,9)
    for s in (-1,1):
        for j in range(3):
            def fringe(t):
                a=s*(.024+1.54*t)
                r=.492+.034*sin(pi*t)-.049*j
                return r*sin(a),-.859*r*cos(a),.063+.092*sin(pi*t)+.059*j-.081*t
            w.cord('marcel wave',arc_points(16,fringe),lambda t:.048+.04*sin(pi*t),
                   light if j==1 else silver,10)
        def ringlet(t):
            a=3.6*pi*t
            return s*(.545+.066*cos(a)),-.114+.063*sin(a),.099-.409*t
        w.cord('corkscrew curl',arc_points(35,ringlet),lambda t:.066-.033*t,light,8)
        w.orb('pinned curl',(s*.611,-.114,.099),(.065,.065,.064),light,12)
        w.orb('ear pearl',(s*.552,-.15,-.336),(.04,.041,.046),p['glow'],10)
    # Rope coils and a velvet ribbon surround the high chignon.
    w.orb('chignon',(0,.125,.47),(.288,.256,.232),silver,22)
    for j in range(3):
        def coil(t):
            a=t*tau+j*.89
            z=.386+.085*j+.045*cos(a+.65)
            r=.28*(1-((z-.47)/.254)**2)**.5
            return r*sin(a),.125-.9*r*cos(a),z
        w.cord('braided bun',arc_points(33,coil),.035,light if j!=1 else silver,8)
    w.lathe('velvet bun ribbon',[(.332,.289,.282),(.351,.313,.289),(.407,.305,.278)],
            p['red'],lambda x,y,z,a:(x,y+.122,z+.021*sin(a)))
    bow(w,(0,.412,.368),.184,p['red'],p['glow'],1)
    holly_spray(w,(-.203,-.266,.306),-1,p)
    w.orb('holly light',(-.195,-.307,.339),(.019,.018,.022),p['glow'],9)

    # Native eye centres are 121 mm off-axis at 787 mm above the rig origin.
    # Compensate the unequal head scales so the gold wire reads as a circle.
    for s in (-1,1):
        x,z=s*.265,-.271
        ring_xz(w,'round wire spectacles',(x,-.517,z),.241,.0125,brass,flatten=.846,sides=7)
        w.cord('curved temple',[(s*.502,-.518,z+.019),(s*.55,-.454,z+.042),
               (s*.571,-.311,z+.097),(s*.573,-.116,z+.127),(s*.548,.042,z+.088)],.012,brass,7)
        w.orb('hinge',(s*.502,-.517,z+.02),(.024,.019,.023),brass,10)
        w.cord('rim glint',arc_points(7,lambda t:(x+.242*cos(.72+.49*t),
               -.528,z+.204*sin(.72+.49*t))),.005,p['glow'],5)
    w.cord('spectacle bridge',[(-.042,-.518,-.198),(-.02,-.536,-.183),
           (0,-.541,-.18),(.02,-.536,-.183),(.042,-.518,-.198)],.013,brass,8)


def apron(w,p):
    w.socket='Waist'
    def flare(x,y,z,a):
        t=max(0,.181-z)
        scale=1+.096*t*cos(14*a)
        return x*scale,y*scale,z-.145*t*(1-cos(a))
    w.lathe('bell skirt',[(-.087,.394,.387),(-.02,.379,.374),(.148,.338,.335),
            (.215,.32,.32),(.275,.31,.31)],p['red'],flare,84)
    w.lathe('ermine border',[(-.092,.398,.392),(-.072,.407,.396),(-.028,.389,.384),
            (-.016,.38,.375)],p['cream'],flare,84)
    w.lathe('gilt hem',[(-.002,.379,.376),(.011,.378,.374)],p['gold'],flare,84)
    def bib(t,u):
        a=(t-.5)*(1.99-.56*u)
        z=-.048+.27*u+(1-u)*(.053*(2*t-1)**4+.009*cos(10*pi*t))
        r=.405-.289*z+.004*cos(10*pi*t)
        return r*sin(a),-r*cos(a),z
    cloth=[[bib(i/40,u) for i in range(41)] for u in (0,.09,.27,.64,1)]
    w.mesh('evergreen apron',[v for row in cloth for v in row],
           [(j,j+1,j+42,j+41) for j in range(164) if j%41!=40],p['pine'],True)
    w.cord('apron lace',cloth[0],.013,p['cream'],6)
    for edge in (0,-1):
        w.cord('bound apron edge',[row[edge] for row in cloth],.009,p['cream'],6)
    for i in range(11):
        x,y,z=bib((i+.5)/11,.132)
        w.orb('icing bead',(x,y-.004,z),(.009,.009,.01),p['glow'],7)
    for s in (-1,1):
        a=s*.374
        w.cord('folklore sprig',[(r*sin(a+u*s),-r*cos(a+u*s),z) for r,u,z in
               ((.402,-.103,.026),(.39,0,.078),(.374,.153,.136))],.008,p['cream'],6)
        for j in range(3):
            u=a+s*(j-1)*.101
            r=.393-j*.012
            w.orb('embroidered berry',(r*sin(u),-r*cos(u),.066+j*.035),(.017,.017,.017),p['cherry'],8)
    w.star('apron star',0,-.407,.089,.069,.036,5,p['glow'])
    w.lathe('apron ties',[(.17,.346,.346),(.189,.349,.349),(.239,.332,.332),
            (.25,.318,.318)],p['pine'])
    bow(w,(0,.375,.209),.176,p['pine'],p['glow'],1)
    for i,s in enumerate((-1,1)):
        pivot=(s*.021,.4,.203)
        def ribbon(t,u):
            return (s*(.02+.129*t+.023*sin(pi*t)+u*.047),
                    .396+.049*t+.018*sin(t*pi),.215-.282*t-.033*t**6*abs(u)+.009*u)
        rows=[[ribbon(k/12,u) for u in (-1,0,1)] for k in range(13)]
        strip=w.mesh('fishtail ribbon',[v for row in rows for v in row],
                     [(j,j+1,j+4,j+3)[::s] for j in range(36) if j%3!=2],p['pine'],True)
        ties=[strip]+[w.cord('gold edging',[row[k] for row in rows],.005,p['gold'],5) for k in (0,2)]
        moving_detail(ties,'ApronTie',pivot,'RibbonRight' if i else 'RibbonLeft',
                      motionAxis=(0,-1,0),candleIndex=i)


def build_marta():
    w=Atelier('Marta')
    p=paints(w.name,{'silver':('ada9ad',.1,.52),'shine':('e3e1dd',.13,.47),
        'cream':('fff1d6',.02,.69),'red':('bd1830',.06,.54),'cherry':('f63248',.08,.29),
        'pine':('0b604b',.04,.65),'gold':('eebc61',.64,.27),'dough':('c67c3f',.01,.77),
        'leaf':('177552',.05,.59),'moss':('74b54c',.06,.56),'shoe':('571f29',.18,.29)})
    p['glow']=diffuser('Marta / candle gold','ffcf78',1.08)
    marta_hair(w,p)
    w.socket='Body'
    w.lathe('scarlet dress',[(-.031,.476,.381),(.03,.49,.399),(.16,.496,.401),
            (.357,.516,.419),(.448,.497,.402),(.478,.454,.366)],p['red'])
    w.lathe('ermine stole',[(.382,.528,.437),(.413,.547,.451),(.485,.523,.43),
            (.538,.468,.379)],p['cream'],lambda x,y,z,a:(x,y,z+.011*cos(20*a)),count=80)
    for i in range(28):
        a=i*tau/28
        w.orb('fur curls',(.522*sin(a),-.43*cos(a),.414),(.052,.045,.049),p['cream'],8)
    for s in (-1,1):
        for face in (-1,1):
            w.cord('apron strap',[(s*.309,face*.358,.407),(s*.258,face*.374,.287),
                   (s*.226,face*.375,.014)],.032,p['pine'],8)
        w.orb('strap button',(s*.256,-.408,.284),(.025,.014,.025),p['gold'],10)
    w.star('collar brooch',0,-.482,.412,.066,.033,7,p['gold'])
    w.orb('brooch jewel',(0,-.489,.412),(.029,.016,.029),p['glow'],10)
    # Three iced biscuits peep over the curved top of a patch pocket.
    for j in (-1,0,1):
        x=.146*j
        y=-.441-.026*(j==0)
        z=.219+.046*(j==0)
        disk_xz(w,'ginger biscuit',(x,y+.051,z),[(0,.083),(.041,.09),(.049,.084)],p['dough'],segments=18)
        ring_xz(w,'sugar outline',(x,y,z),.07,.006,p['cream'],sides=5)
        w.star('icing star',x,y-.02,z,.047,.023,5,p['glow'] if j==0 else p['cherry'])
    finished_box(w,'patch pocket',(.491,.112,.177),(0,-.424,.083),.037,p['pine'])
    w.cord('pocket piping',[(-.229,-.48,.157),(.229,-.48,.157)],.011,p['cream'],7)
    for j in range(-4,5):
        x=j*.047
        w.cord('cross stitch',[(x-.016,-.481,.106),(x,-.484,.075),(x+.016,-.481,.106)],
               .005,p['cream'],5)
    snowflake(w,0,.433,.217,.112,p['glow'])
    apron(w,p)
    for s,w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w,'stacked heel',.073,.157,.062,SOLE,p['gold'],.016)
        upper(w,'oxblood ankle boot',[(-.535,.071,.155,.061,.006),(-.51,.07,.151,.06,.01),
              (-.48,.055,.094,.054),(-.436,.049,.056,.049),(-.323,.064,.064,.064)],p['shoe'])
        cuff(w,'fur boot top',-.362,.053,.069,p['cream'],.006)
        cuff(w,'holly strap',-.436,.036,.056,p['pine'])
        finished_box(w,'brass shoe buckle',(.047,.016,.037),(0,-.067,-.418),.006,p['gold'])
        w.orb('ruby inset',(0,-.079,-.418),(.012,.008,.012),p['cherry'],8)
