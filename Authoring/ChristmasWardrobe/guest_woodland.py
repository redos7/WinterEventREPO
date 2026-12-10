"""Two Christmas visitors, a walking village and the little thief who raided its tree."""
from math import cos, pi, sin, tau

from footwear import SOLE, cuff, upper, welt
from mens import Atelier, arc_points, moving_detail
from staff_dj_duo import plaque
from staff_operators import glowing
from winter_men import disk_xz, finished_box, paints, ring_xz


def boots(w, sole, leather, trim, accent, candy):
    for w.socket in ('LegLeft', 'LegRight'):
        side = 1 if w.socket == 'LegLeft' else -1
        welt(w, 'rolled sole', .076, .161, .065, SOLE, sole, .021)
        upper(w, 'button boot', [(-.53,.075,.159,.064,.004),(-.506,.074,.155,.059,.01),
              (-.487,.063,.128,.056),(-.458,.049,.069,.052),(-.401,.054,.055,.055),
              (-.33,.066,.066,.066)], leather)
        cuff(w, 'turned cuff', -.38, .056, .068, trim, .008)
        if candy:
            cuff(w, 'mint stripe', -.363, .013, .072, accent, .008)
            for z in (-.436, -.404):
                w.orb('sugar button', (0,-.056,z), (.011,.009,.011), trim, 8)
        else:
            for i in range(3):
                w.cord('cross laces', [(s*.036,-.071+.005*i,-.459+.024*i+s*.008*(-1)**i)
                                       for s in (-1,1)], .005, accent, 6)
            w.orb('snap', (.071*side,0,-.352), (.01,.015,.015), accent, 8)


def peppermint(w, x, y, z, size, p):
    # Six curved ribbons share a single pivot. The candy's gloss stays on its rim.
    disk_xz(w, 'sugar disc', (x,y,z), [(0,size),(.023,size)], p['icing'], segments=36)
    ring_xz(w, 'mint rim', (x,y-.023,z), size, .009, p['mint'], sides=6)
    pieces = []
    for i in range(6):
        verts = []
        for j in range(7):
            r = .006+(size-.012)*j/6
            a = i*tau/6+.83*j/6
            verts.extend([(x+r*cos(t), y-.025, z+r*sin(t)) for t in (a,a+.48)])
        pieces.append(w.mesh('peppermint spiral', verts,
                      [(k,k+2,k+3,k+1) for k in range(0,12,2)], p['berry']))
    moving_detail(pieces, 'Rotor', (x,y,z), 'Peppermint', motionAxis=(0,-1,0))


def cottage(w,p):
    w.lathe('cookie plate', [(-.01,.476,.406),(.018,.527,.437),(.07,.523,.434),
            (.093,.507,.424)], p['crust'])
    w.lathe('snow bank', [(.043,.524,.436),(.063,.539,.452),(.109,.524,.44),
            (.131,.44,.364)], p['icing'], lambda x,y,z,a:(x,y,z+.012*cos(12*a)), count=72)
    gable = [(-.36,.103),(.36,.103),(.36,.368),(0,.61),(-.36,.368)]
    w.rings('biscuit gables', [[(x,y,z) for x,z in gable] for y in (.295,-.295)],
            p['biscuit'], smooth=False)
    for s in (-1,1):
        roof = [(s*x,z) for x,z in ((0,.585),(.437,.296),(.457,.36),(0,.667))]
        w.rings('chocolate roof', [[(x,y,z) for x,z in roof[::s]] for y in (.35,-.35)],
                p['crust'], smooth=False)
        for y in (-.349,.349):
            w.cord('royal icing', [(0,y,.657),(s*.455,y,.348)], .032, p['icing'])
            w.cord('corner bead', [(s*.36,y*.85,.11),(s*.36,y*.85,.364)], .018,p['icing'])
        for i in range(9):
            y = (i-4)*.079
            w.cord('snow tile', [(0,y,.661),(s*.218,y,.519),(s*.444,y,.365)],
                   .049, p['icing'], 8)
            if i%2 == 0:
                x = .196 if i%4 == 0 else .338
                w.orb('gumdrop', (s*x,y,.709-.66*x), (.039,.04,.042),
                      p['berry'] if i%4 == 0 else p['mint'], 10)
        for j in (-1,1):
            x,y = j*.225,s*.298
            finished_box(w,'window bread',(.163,.03,.166),(x,y,.229),.014,p['crust'])
            finished_box(w,'honey window',(.132,.019,.13),(x,y+s*.018,.229),.009,p['light'])
            for dx,dz in ((.014,.138),(.14,.015)):
                finished_box(w,'mullion',(dx,.012,dz),(x,y+s*.031,.229),.003,p['crust'])
            w.cord('iced lintel',[(x-.08,y+s*.019,.307),(x,y+s*.019,.316),
                   (x+.08,y+s*.019,.307)],.015,p['icing'],6)
        outline = [(-.069,0),(.069,0)]+[(.069*cos(k*pi/10),.113+.065*sin(k*pi/10)) for k in range(11)]
        plaque(w,'mint door',outline,(0,s*.295,.112),.029,p['mint'],s)
        w.orb('brass knob',(.038,s*.326,.191),(.012,.013,.012),p['lemon'],8)
        for j in range(3):
            w.orb('chocolate chip', (s*.365,-.16+.16*j,.218),(.018,.043,.043),p['berry'],10)
    peppermint(w, 0,-.298,.438,.11,p)
    disk_xz(w,'attic light',(0,.295,.444),[(0,.087),(.015,.087)],p['light'],direction=1)
    ring_xz(w,'attic icing',(0,.31,.444),.088,.014,p['icing'])
    finished_box(w,'chimney',(.127,.133,.22),(.247,.13,.575),.015,p['berry'])
    finished_box(w,'snow cap',(.161,.162,.048),(.247,.13,.695),.015,p['icing'])
    finished_box(w,'flue',(.094,.092,.01),(.247,.13,.72),.004,p['crust'])


def build_gingersnap():
    w = Atelier('GingerSnap')
    p = paints(w.name, {
        'biscuit':('c37839',.02,.73), 'crust':('703628',.03,.66), 'icing':('fff1db',.03,.5),
        'berry':('d72248',.09,.32), 'mint':('21bdad',.12,.32), 'lemon':('ffb839',.25,.37),
        'velvet':('95153e',.05,.73), 'night':('113853',.05,.72)})
    p['light'] = glowing('GingerSnap / candlelit sugar', 'ffad3e', 1.2)
    cottage(w,p)
    w.socket = 'Body'
    w.lathe('cranberry jacket',[(-.025,.473,.382),(.04,.483,.392),(.18,.488,.395),
            (.38,.518,.42),(.45,.493,.399),(.48,.456,.357)],p['velvet'])
    w.lathe('vanilla collar',[(.393,.525,.428),(.457,.526,.434),(.507,.49,.394),
            (.525,.465,.372)],p['icing'],lambda x,y,z,a:(x,y,z-.025*cos(10*a)),count=80)
    for j in range(2):
        w.cord('icing garland',arc_points(101,lambda t:(.492*sin(t*tau),-.401*cos(t*tau),
               .068+j*.042+.023*cos(12*t*tau))),.011,p['icing'],6)
    for i in range(12):
        a = i*tau/12
        w.orb('jelly jewel',(.49*sin(a),-.4*cos(a),.164),(.023,.023,.023),
              p['mint'] if i%2 else p['lemon'],8)
    for s in (-1,1):
        plaque(w,'bow loop',[(s*x,z) for x,z in ((0,-.035),(.155,-.09),(.165,.09),(0,.035))],
               (0,-.41,.347),.055,p['mint'])
        w.cord('bow fold',[(s*.043,-.468,.347),(s*.105,-.469,.363)],.006,p['icing'],5)
    w.orb('bow button',(0,-.469,.347),(.054,.039,.057),p['lemon'],12)
    w.orb('placket sweet',(0,-.41,.234),(.034,.026,.035),p['light'],10)
    for j in range(-3,4):
        a = pi+j*.29
        w.orb('back candy',(.509*sin(a),-.416*cos(a),.289+.046*cos(j*pi)),
              (.036,.036,.036),p['mint'] if j%2 else p['lemon'],10)
    # Eight tiny houses wrap the flared hem. Each window is a separate lit inset.
    w.socket = 'Waist'
    w.lathe('midnight skirt',[(-.035,.376,.376),(.007,.372,.372),(.167,.334,.334),
            (.262,.31,.31)],p['night'],count=64)
    w.lathe('snowdrifts',[(-.039,.379,.379),(-.017,.381,.381),(.025,.372,.372)],
            p['icing'],lambda x,y,z,a:(x,y,z+.009*sin(8*a)),count=64)
    w.lathe('mint sash',[(.181,.335,.335),(.205,.334,.334),(.248,.324,.324)],p['mint'])
    for i in range(8):
        a = i*tau/8
        def street(u,z,d=0):
            r = .382-.227*z+d
            return r*sin(a+u),-r*cos(a+u),z
        w.mesh('village house',[street(u,z) for u,z in
               ((-.18,.017),(.18,.017),(.18,.101),(0,.151),(-.18,.101))],
               [(0,1,2,3,4)],p['berry'] if i%2 else p['biscuit'])
        w.cord('snowy roof',[street(u,z,.003) for u,z in ((-.21,.094),(0,.151),(.21,.094))],
               .009,p['icing'],6)
        for s in (-1,1):
            w.mesh('street window',[street(s*.078+u,z,.004) for u,z in
                   ((-.04,.05),(.04,.05),(.04,.083),(-.04,.083))],[(0,1,2,3)],p['light'])
        w.orb('snowflake',street(.392,.122),(.012,.012,.012),p['icing'],7)
    boots(w,p['crust'],p['berry'],p['icing'],p['mint'],True)


def raccoon(w,p):
    w.lathe('raccoon hood', [(-.008,.486,.41),(.043,.54,.439),(.166,.52,.43),
            (.271,.45,.377),(.336,.346,.283),(.39,.205,.16),(.402,.055,.05)],p['ash'])
    # The burglar's mask is on the hood, leaving the actual robot's eyes clear.
    for s in (-1,1):
        ear = [(s*x,z) for x,z in ((-.155,-.07),(-.096,.103),(.062,.226),(.117,.201),
                                   (.147,.091),(.123,-.046),(.014,-.108))]
        for r,y,mat in ((1,.006,p['ash']),(.8,-.09,p['ink']),(.54,-.114,p['pink'])):
            plaque(w,'tufted ear',[(u*r,v*r) for u,v in ear],(s*.348,y,.301),
                   .119 if r==1 else .033,mat)
        for j in range(2):
            w.cord('cheek tufts',[(s*.373,-.129,.157-j*.08),(s*.494,-.134,.104-j*.083),
                   (s*(.624-.037*j),-.132,.112-j*.124)],lambda t:.104-.101*t,
                   p['ash'] if j==0 else p['cream'],9)
        w.orb('cream eyebrow',(s*.218,-.321,.203),(.237,.085,.116),p['cream'],16)
        w.orb('mask',(s*.207,-.375,.142),(.227,.085,.116),p['ink'],18)
        w.orb('amber iris',(s*.192,-.458,.156),(.054,.023,.058),p['gold'],14)
        w.orb('black bead',(s*.184,-.475,.155),(.034,.016,.045),p['black'],12)
        w.orb('catchlight',(s*.184-.013,-.49,.174),(.012,.006,.013),p['cream'],8)
        w.cord('arched brow',[(s*.121,-.409,.232),(s*.194,-.394,.251+.019*s),
               (s*.263,-.376,.255+.019*s)],.017,p['ink'],8)
        w.orb('muzzle',(s*.058,-.432,.074),(.105,.077,.073),p['cream'],14)
        for i in range(3):
            w.orb('freckle',(s*(.082+.023*(i%2)),-.505,.057+.016*i),(.006,.005,.006),p['ink'],6)
    w.orb('velvet nose',(0,-.51,.124),(.081,.044,.055),p['black'],16)
    w.orb('nose glint',(-.026,-.55,.142),(.021,.005,.009),p['ash'],8)
    # Crooked Santa cap squeezed between the two ears.
    w.lathe('tiny stocking cap',[(.31,.26,.225),(.402,.226,.203),(.512,.175,.158),
            (.586,.119,.11),(.601,.088,.079),(.565,.044,.038)],p['red'],
            lambda x,y,z,a:(x+.27*((z-.31)/.29)**2+(.079 if z==.565 else 0),y+.068,z))
    w.lathe('hat fur',[(.308,.259,.226),(.33,.284,.244),(.391,.264,.235),
            (.41,.245,.218)],p['cream'],lambda x,y,z,a:(x+.025,y+.068,z+.011*cos(12*a)),count=48)
    w.orb('pom',(.319,.069,.542),(.086,.085,.085),p['cream'],12)
    hinge = (-.554,-.141,.047)
    w.orb('ear stud',hinge,(.029,.029,.027),p['gold'],10)
    drop = [w.cord('hook',[hinge,(-.592,-.152,.004),(-.607,-.15,-.081)],.009,p['gold'],6),
            w.orb('bauble cap',(-.607,-.15,-.081),(.026,.026,.021),p['gold'],10),
            w.orb('stolen bauble',(-.607,-.15,-.153),(.069,.069,.076),p['red'],14),
            w.star('bauble star',-.607,-.23,-.149,.044,.016,5,p['lights'][0])]
    moving_detail(drop,'Pendant',hinge,'TreeBauble')


def loot(w,p):
    # The two presents ride above the tail, each with a cross of foil and folded loops.
    for x,y,z,width,hue,ribbon in ((-.095,.461,.208,.336,p['red'],p['gold']),
                                  (.152,.453,.326,.216,p['mint'],p['cream'])):
        h = .94*width
        d = .67*width
        finished_box(w,'parcel',(width,d,h),(x,y,z),.019,hue)
        finished_box(w,'lid',(width+.014,d+.014,.054),(x,y,z+h/2-.025),.011,hue)
        finished_box(w,'ribbon',(.053,d+.021,h+.013),(x,y,z),.006,ribbon)
        finished_box(w,'cross ribbon',(width+.022,.045,h+.014),(x,y,z),.005,ribbon)
        for s in (-1,1):
            w.cord('gift bow',arc_points(17,lambda t:(x+s*width*.152*(1-cos(t*tau)),y,
                   z+h/2+width*(.109*(1-cos(t*tau))+.097*sin(t*tau))+.02)),
                   .015,ribbon,6)
    # A loose strand winds across the coat, around the hips and over the haul.
    def strand(t):
        a = tau*t
        rear = max(0,-cos(a))
        return .533*sin(a),-.43*cos(a)+.219*min(1,1.6*rear**2),.274-.122*cos(2*a)+.069*sin(a)
    w.cord('fairy light lead',arc_points(73,strand),.012,p['ink'],6)
    for i in range(20):
        x,y,z = strand((i+.5)/20)
        w.orb('socket',(x,y,z-.011),(.019,.019,.024),p['gold'],8)
        w.orb('fairy light',(x,y,z-.05),(.028,.028,.039),p['lights'][i%4],10)


def build_bandit():
    w = Atelier('Bandit')
    p = paints(w.name,{
        'ash':('808598',.03,.8), 'ink':('26223a',.05,.62), 'black':('12101e',.17,.28),
        'cream':('fff1d8',.03,.75), 'pink':('ed918d',.05,.67), 'red':('df243f',.08,.4),
        'teal':('086565',.02,.74), 'mint':('30beb1',.13,.35), 'gold':('ffc14f',.48,.3)})
    p['lights'] = [glowing('Bandit / '+color,color,1.15)
                   for color in ('ffcd49','ff366a','57fff1','b889ff')]
    raccoon(w,p)
    w.socket = 'Body'
    w.lathe('burglar jumper',[(-.026,.475,.383),(.008,.485,.393),(.155,.486,.392),
            (.368,.514,.415),(.46,.49,.398),(.488,.465,.366)],p['teal'])
    for i in range(4):
        h = i*.098
        r = max(0,i-1)*.012
        w.lathe('jumper stripe',[(h,.49+r,.398+r),(h+.042,.494+r,.402+r)],p['mint'])
    w.lathe('scarf',[(.379,.52,.425),(.409,.538,.44),(.488,.529,.431),(.529,.482,.397)],
            p['red'],lambda x,y,z,a:(x,y,z+.025*sin(a)))
    for s in (-1,1):
        w.cord('sack strap',[(s*.305,-.346,.447),(s*.281,-.352,.358),
               (s*.252,-.354,.215),(s*.275,-.327,.022)],.031,p['ink'],7)
        finished_box(w,'buckle',(.094,.033,.068),(s*.28,-.37,.34),.012,p['gold'])
    w.orb('jingle bell',(0,-.452,.334),(.088,.062,.087),p['gold'],16)
    w.cord('bell slit',[(-.047,-.502,.33),(0,-.515,.316),(.047,-.502,.33)],.007,p['ink'],6)
    for s in (-1,1):
        w.orb('bell hole',(s*.046,-.505,.33),(.013,.007,.013),p['ink'],8)
    loot(w,p)
    w.socket = 'Waist'
    w.lathe('midnight trousers',[(.003,.304,.304),(.029,.314,.314),(.14,.319,.319),
            (.222,.314,.314),(.274,.306,.306)],p['ink'])
    w.lathe('red belt',[(.158,.32,.32),(.164,.328,.328),(.232,.326,.326),(.24,.317,.317)],p['red'])
    finished_box(w,'belt clasp',(.118,.024,.081),(0,-.33,.197),.01,p['gold'])
    finished_box(w,'buckle centre',(.083,.019,.049),(0,-.343,.197),.007,p['ink'])
    for s in (-1,1):
        w.cord('pocket piping',[(s*.13,-.293,.149),(s*.164,-.277,.092),
               (s*.232,-.221,.058)],.009,p['ash'],6)
    # A single continuous tapered brush gives the rings smooth boundaries during motion.
    path = arc_points(29,lambda t:(.392*sin(t*pi*.69),.286+.159*sin(t*pi*.75),
                                  .137-.119*sin(t*pi*1.3)+.164*t*t))
    tail = w.cord('ringed tail',path,lambda t:.039+.06*sin(t*pi)**.7-.036*t**8,p['ink'],12)
    tail.data.materials.append(p['ash'])
    for i,face in enumerate(tail.data.polygons[:28*12]):
        face.material_index = (i//48)%2
    moving_detail([tail],'Plume',path[0],'RingTail')
    boots(w,p['black'],p['ink'],p['red'],p['gold'],False)
