"""Kitty the calico caroller and Pixie with her two-sided Christmas marquee."""
from math import cos, pi, sin, tau

import bpy

from footwear import SOLE, cuff, upper, welt
from ladies_cozy import bow
from mens import Atelier, arc_points, moving_detail
from staff_dj import diffuser
from staff_dj_duo import plaque
from winter_men import finished_box, paints


def paw(w,center,r,material,side=-1):
    x,y,z=center
    w.orb('paw cushion',(x,y,z-.19*r),(.6*r,.24*r,.46*r),material,12)
    for j in (-1.5,-.5,.5,1.5):
        w.orb('toe bean',(x+.436*j*r,y+.05*side*r,z+(.73-.188*abs(j))*r),
              (.179*r,.165*r,.244*r),material,9)


def calico(w,p):
    # A pair of tall cupped ears, one ginger and one black like the patches
    # on the back of the hood. The native pupils provide the expression.
    w.lathe('calico hood',[(-.026,.485,.412),(.033,.528,.446),(.133,.514,.433),
            (.242,.438,.372),(.309,.315,.272),(.354,.152,.145),(.359,.028,.023)],
            p['snow'],count=48)
    for s,outer in ((-1,p['ginger']),(1,p['charcoal'])):
        def patch(i,t):
            a=s*(.58+1.79*t)
            z,rx,ry=((.018,.536,.451),(.122,.523,.443),(.237,.447,.382),(.307,.323,.28))[i]
            return rx*sin(a),-ry*cos(a),z
        spots=[[patch(i,.5+(j/18-.5)*k) for j in range(19)]
               for i,k in enumerate((.71,1,.95,.65))]
        w.mesh('calico patch',[v for row in spots for v in row],
               [(k,k+1,k+20,k+19)[::s] for k in range(57) if k%19!=18],outer,True)
        w.rings('pointed ear',[[(s*x+rx*sin(j*tau/24),y-ry*cos(j*tau/24),z)
                for j in range(24)] for x,y,z,rx,ry in
                ((.326,.018,.083,.216,.161),(.373,.01,.199,.222,.171),
                 (.422,.003,.341,.179,.138),(.494,-.015,.492,.107,.082),
                 (.551,-.034,.599,.047,.038),(.563,-.037,.627,.013,.011))],outer)
        lining=[[(s*(x+r*t),y+.041*t*t,z) for t in (-1,-.53,0,.53,1)]
                for x,y,z,r in ((.363,-.18,.183,.123),(.41,-.171,.29,.13),
                                (.483,-.143,.426,.078),(.542,-.113,.559,.008))]
        w.mesh('rose ear lining',[v for row in lining for v in row],
               [(k,k+1,k+6,k+5)[::s] for k in range(15) if k%5!=4],p['rose'],True)
        for i in range(3):
            w.cord('ear fluff',[(s*(.23+.073*i),-.189,.152),(s*(.288+.065*i),-.193,.275-.023*i)],
                   lambda t:.046-.044*t,p['snow'],8)
        # The cheek pads run just beneath the eye rims. The whiskers sweep
        # wider than the dome, allowing the face to read in silhouette.
        w.orb('muzzle',(s*.081,-.461,-.42),(.118,.051,.054),p['snow'],14)
        w.orb('cheek',(s*.402,-.345,-.388),(.114,.05,.073),p['snow'],14)
        w.orb('blush',(s*.405,-.389,-.386),(.068,.021,.031),p['rose'],10)
        for j in (-1,0,1):
            w.cord('whisker',[(s*.388,-.408,-.398+j*.021),(s*.581,-.396,-.393+j*.056),
                   (s*(.812-.036*abs(j)),-.357,-.389+j*.109)],
                   lambda t:.011-.005*t,p['charcoal'],7)
        w.cord('smile',[(0,-.518,-.413),(s*.023,-.518,-.441),
               (s*.064,-.515,-.448),(s*.092,-.51,-.432)],.007,p['charcoal'],6)
    plaque(w,'kitten nose',[(-.053,.014),(-.038,.031),(.038,.031),(.053,.014),
           (.012,-.029),(-.012,-.029)],(0,-.497,-.389),.037,p['rose'])
    w.orb('nose highlight',(-.014,-.536,-.38),(.012,.005,.006),p['snow'],8)
    # The small folded stocking cap nests between the two ears.
    w.lathe('stocking cap',[(.261,.281,.251),(.373,.246,.228),(.459,.188,.169),
            (.539,.111,.103),(.567,.062,.062),(.561,.02,.021)],p['red'],
            lambda x,y,z,a:(x-.263*((z-.261)/.306)**2,y+.083,z+.13*x))
    w.lathe('fleece brim',[(.236,.294,.277),(.256,.321,.302),(.333,.308,.287),
            (.356,.277,.252)],p['snow'],lambda x,y,z,a:(x,y+.061,z+.13*x+.011*cos(16*a)),count=64)
    w.orb('pom',(-.269,.065,.544),(.088,.086,.089),p['snow'],14)
    w.star('cap star',0,-.404,.249,.066,.029,5,p['lamp'])


def cat_tail(w,p):
    pivot=(0,.292,.137)
    path=[pivot,(.021,.388,.092),(.132,.45,.043),(.296,.471,.03),(.404,.46,.094),
          (.455,.45,.219),(.454,.453,.345),(.406,.458,.448),(.331,.469,.496),
          (.259,.474,.487),(.216,.478,.44),(.211,.481,.393)]
    for _ in range(2):
        path=[path[0]]+[tuple((1-t)*a+t*b for a,b in zip(u,v))
             for u,v in zip(path,path[1:]) for t in (.25,.75)]+[path[-1]]
    tail=w.cord('curled calico brush',path,lambda t:.045+.028*sin(pi*t)-.04*t**16,
                p['ginger'],14)
    tail.data.materials.append(p['charcoal'])
    tail.data.materials.append(p['snow'])
    for k,poly in enumerate(tail.data.polygons):
        t=k//14/(len(path)-1)
        poly.material_index=2 if t>.763 else int(.25<t<.35 or .54<t<.63)
    pin=path[32]
    band=w.cord('tail ribbon',path[30:35],.073,p['red'],14)
    x,y,z=pin
    charm=w.orb('tail bell',(x,y+.068,z),(.029,.028,.03),p['lamp'],10)
    moving_detail([tail,band,charm],'CatTail',pivot,'CurledTail',motionAxis=(0,0,1))


def kitty():
    w=Atelier('Kitty')
    p=paints(w.name,{'snow':('fff1db',.02,.71),'ginger':('e38b37',.04,.67),
        'charcoal':('302539',.07,.56),'rose':('ef7390',.08,.38),'pine':('12554e',.05,.66),
        'red':('cc203a',.06,.58),'gold':('ffa82e',.65,.26),'mint':('83d6b5',.05,.53)})
    p['lamp']=diffuser('Kitty / golden chime','ffcf61',1.1)
    calico(w,p)
    w.socket='Body'
    w.lathe('pine cardigan',[(-.024,.478,.384),(.024,.492,.399),(.179,.495,.405),
            (.36,.518,.422),(.441,.506,.404),(.493,.463,.365)],p['pine'])
    w.lathe('red velvet collar',[(.354,.521,.429),(.39,.542,.443),(.489,.506,.421),
            (.529,.468,.382)],p['red'],lambda x,y,z,a:(x,y,z+.017*sin(a)))
    for z,r in ((.365,.541),(.476,.526)):
        w.lathe('braid',[(z,r,.833*r),(z+.012,r-.002,.831*r)],p['gold'],
                lambda x,y,z,a:(x,y,z+.017*sin(a)))
    w.orb('brass jingle bell',(0,-.48,.299),(.129,.101,.125),p['gold'],20)
    w.cord('bow of bell',[(0,-.463,.383),(0,-.47,.441),(0,-.433,.459),
           (0,-.411,.418)],.017,p['lamp'],8)
    w.cord('bell slit',[(-.071,-.562,.286),(0,-.581,.27),(.071,-.562,.286)],.009,p['charcoal'],7)
    for s in (-1,1):
        w.orb('sound hole',(s*.067,-.563,.283),(.017,.008,.017),p['charcoal'],9)
        w.cord('mitten pocket',[(s*.153,-.399,.159),(s*.203,-.385,.07),
               (s*.304,-.343,.062),(s*.37,-.283,.141)],.012,p['mint'],6)
        paw(w,(s*.268,-.366,.156),.086,p['snow'])
    w.star('bell sparkle',-.045,-.589,.337,.029,.01,4,p['lamp'])
    paw(w,(0,.431,.193),.161,p['lamp'],1)
    for s in (-1,1):
        w.star('back glint',s*.244,.385,.244,.055,.021,4,p['mint'])
    w.socket='Waist'
    w.lathe('knitted flared hem',[(-.036,.363,.36),(.024,.356,.351),(.15,.329,.329),
            (.256,.313,.313),(.274,.309,.309)],p['pine'])
    for z,r,mat in ((-.034,.366,p['snow']),(.121,.343,p['mint']),(.19,.333,p['red'])):
        w.lathe('contrast hem',[(z,r,r),(z+.028,r-.004,r-.004)],mat)
    for i in range(18):
        a=tau*i/18
        w.cord('fair isle',[(r*sin(a+d),-r*cos(a+d),z) for d,r,z in
               ((-.138,.363,.014),(0,.348,.101),(.138,.363,.014))],.008,p['snow'],5)
        w.orb('tree star',(.356*sin(a),-.356*cos(a),.043),(.011,.011,.011),p['lamp'],7)
    cat_tail(w,p)
    for s,w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w,'grip sole',.078,.162,.064,SOLE,p['charcoal'],.021)
        upper(w,'snow boot',[(-.532,.076,.159,.062,.006),(-.501,.071,.15,.06,.01),
              (-.47,.055,.081,.053),(-.431,.051,.058,.052),(-.329,.066,.068,.066)],p['red'])
        cuff(w,'fur trim',-.38,.066,.073,p['snow'],.008)
        cuff(w,'green ankle band',-.441,.027,.057,p['pine'])
        paw(w,(0,-.066,-.415),.03,p['gold'])
        w.orb('pom',(s*.073,-.019,-.356),(.022,.022,.024),p['snow'],10)


def heart(w,center,r,mat,facing=-1):
    outline=[(0,-.97),(.81,-.19),(.98,.24),(.89,.59),(.58,.8),(.27,.78),
             (0,.54),(-.27,.78),(-.58,.8),(-.89,.59),(-.98,.24),(-.81,-.19)]
    return plaque(w,'candy heart',[(u*r,v*r) for u,v in outline],center,r*.29,mat,facing)


def marquee(w,p):
    # Explicit block capitals stay legible in both views, with no font dependency.
    glyphs={
        'P':('11110','11001','11001','11110','11000','11000','11000'),
        'I':('11111','00100','00100','00100','00100','00100','11111'),
        'C':('01111','11000','11000','11000','11000','11000','01111'),
        'K':('11001','11011','11110','11100','11110','11011','11001'),
        'M':('10001','11011','11111','10101','10001','10001','10001'),
        'E':('11111','11000','11000','11110','11000','11000','11111')}
    pivot=(0,0,.264)
    before=set(bpy.context.scene.objects)
    w.cord('spring',arc_points(77,lambda t:(.085*sin(4*tau*t),-.083*cos(4*tau*t),
           .263+.248*t)),.017,p['silver'],8)
    finished_box(w,'marquee', (1.296,.117,.354),(0,0,.652),.053,p['pink'])
    for side in (-1,1):
        finished_box(w,'marquee inlay',(1.24,.018,.303),(0,side*.059,.652),.016,p['ink'])
        verts,faces=[],[]
        for i,char in enumerate('PICKME'):
            for j,row in enumerate(glyphs[char]):
                for k,bit in enumerate(row):
                    if bit=='0':
                        continue
                    x=-side*(6*i+k+(2 if i>=4 else 0)-18)*.031
                    z=.652+(3-j)*.027
                    start=len(verts)
                    verts.extend([(x+u,side*.07,z+v) for u,v in
                                  ((-.0155,-.0135),(.0155,-.0135),(.0155,.0135),(-.0155,.0135))])
                    faces.append(tuple(range(start,start+4))[::-side])
        w.mesh('PICK ME',verts,faces,p['neon'])
        for k in range(13):
            for s in (-1,1):
                w.orb('bulb',((k-6)*.095,side*.069,.652+s*.14),(.013,.011,.011),
                      p['bulb'] if k%2 else p['neon'],7)
    for s in (-1,1):
        w.star('marquee glint',s*.635,-.082,.797,.062,.024,4,p['bulb'])
    moving_detail(set(bpy.context.scene.objects)-before,'PickMe',pivot,'Marquee',motionAxis=(0,-1,0))


def pixie():
    w=Atelier('Pixie')
    p=paints(w.name,{'ink':('351339',.08,.4),'pink':('f11186',.12,.36),
        'sugar':('fff6ee',.04,.68),'berry':('90084e',.13,.43),'candy':('ff86c6',.06,.37),
        'silver':('dcb9ff',.65,.25),'gold':('ffba5b',.64,.29)})
    p['neon']=diffuser('Pixie / spotlight','fff1fa',1.2)
    p['bulb']=diffuser('Pixie / candy bulbs','ff599e',1.14)
    w.lathe('mulberry bob',[(-.015,.488,.409),(.042,.516,.435),(.13,.481,.403),
            (.215,.408,.338),(.274,.298,.253),(.312,.161,.136),(.316,.022,.021)],p['ink'])
    for s in (-1,1):
        for j in range(4):
            a=.16+.49*j
            def curl(t):
                return (s*(.464+.139*sin(pi*t)+.072*cos(a+tau*t)),.111-.098*sin(a+tau*t),
                        .169-.526*t+.041*cos(a))
            w.cord('spiral ponytail',arc_points(23,curl),lambda t:.077-.045*t*t,
                   p['berry'] if j==1 else p['ink'],10)
        for j in range(3):
            w.cord('glossy fringe',[(s*x,y+.027*j,z+.033*j) for x,y,z in
                   ((0,-.425,.106),(.121,-.432,.058),(.25,-.396,.016),
                    (.371,-.321,.031),(.473,-.186,.085))],.045,p['berry'] if j==1 else p['ink'],9)
        bow(w,(s*.482,-.165,.194),.236,p['pink'],p['sugar'])
        heart(w,(s*.482,-.22,.196),.062,p['bulb'])
        heart(w,(s*.559,-.151,-.353),.062,p['neon'])
    w.lathe('snowy hairband',[(.155,.48,.404),(.206,.451,.377),(.251,.401,.336)],
            p['sugar'],lambda x,y,z,a:(x,y,z+.014*cos(14*a)),count=70)
    w.lathe('spring socket',[(.261,.181,.151),(.334,.154,.136)],p['gold'])
    marquee(w,p)

    w.socket='Body'
    w.lathe('pink sequined bustier',[(-.027,.477,.385),(.025,.485,.398),(.18,.493,.401),
            (.363,.519,.424),(.442,.504,.409),(.511,.47,.378)],p['pink'])
    w.lathe('snow stole',[(.371,.523,.432),(.412,.551,.454),(.494,.526,.431),
            (.535,.475,.387)],p['sugar'],lambda x,y,z,a:(x,y,z-.024*cos(a)**6+.01*cos(18*a)),count=72)
    for s in (-1,1):
        heart(w,(0,s*.391,.202),.178,p['ink'],s)
        heart(w,(0,s*.441,.202),.148,p['bulb'],s)
        heart(w,(0,s*.482,.202),.111,p['berry'],s)
        heart(w,(0,s*.513,.202),.081,p['neon'],s)
        for j in range(3):
            x=.26+.067*j
            for k in (-1,1):
                w.star('sequin',k*x,s*(.376-.034*j),.111+.088*j,.036,.013,4,p['silver'])
    for sign in (-1,1):
        # Peppermint rosettes double as catches for the winter stole.
        x=sign*.304
        w.orb('sugar candy',(x,-.401,.402),(.066,.032,.064),p['sugar'],14)
        for j in range(5):
            def twist(t):
                a=tau*j/5+.89*t
                return (x+.061*t*cos(a),-.438+.016*t*t,.402+.061*t*sin(a))
            w.cord('peppermint swirl',arc_points(8,twist),lambda t:.003+.01*t,p['berry'],6)
    bow(w,(0,-.461,.409),.147,p['berry'],p['neon'])

    w.socket='Waist'
    def flounce(x,y,z,a):
        k=1+.03*cos(14*a)
        return x*k,y*k,z+.012*sin(14*a)+.024*cos(a)
    w.lathe('satin lining',[(-.079,.356,.356),(.094,.341,.341),(.257,.311,.311)],p['berry'])
    for j,mat in enumerate((p['pink'],p['candy'],p['pink'])):
        z=-.081+.082*j
        r=.399-.014*j
        w.lathe('tiered party skirt',[(z,r,r),(z+.029,r-.003,r-.003),
                (z+.094,r-.047,r-.047)],mat,flounce,count=84)
        w.lathe('tinsel hem',[(z-.004,r+.004,r+.004),(z+.009,r+.006,r+.006)],
                p['sugar'] if j!=1 else p['silver'],flounce,count=84)
    w.lathe('velvet waist',[(.16,.349,.349),(.195,.345,.345),(.254,.319,.319)],p['ink'])
    heart(w,(0,-.345,.204),.055,p['neon'])
    bow(w,(0,.362,.169),.19,p['berry'],p['neon'],1)
    for s,w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w,'platform sole',.079,.163,.067,SOLE,p['ink'],.029)
        upper(w,'glitter boot',[(-.522,.078,.161,.065,.006),(-.493,.068,.133,.059,.01),
              (-.448,.054,.071,.055),(-.395,.063,.067,.064),(-.302,.076,.079,.076)],p['pink'])
        cuff(w,'fluffy boot top',-.346,.061,.081,p['sugar'],.008)
        for j in range(2):
            cuff(w,'satin strap',-.439+.046*j,.021,.066+.005*j,p['berry'])
        heart(w,(0,-.078,-.393),.03,p['neon'])
