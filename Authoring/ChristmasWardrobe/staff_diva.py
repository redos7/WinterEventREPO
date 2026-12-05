"""A midnight-blue jazz singer with a champagne wave and a sunburst mantle."""
from math import cos, pi, sin, tau

from mens import arc_points, finish, moving_detail
from staff_hosts import chest, enamel, panel
from winter_men import finished_box


def dress(w, name, p):
    gold, satin = p['metal'], p['cloth']
    blonde = finish('Diva / spun champagne', 'e9b678', .09, .48)
    silk = finish('Diva / silk highlights', 'ffe1ac', .08, .48)
    honey = finish('Diva / amber lowlights', 'ad673c', .07, .54)
    white = finish('Diva / ermine', 'fff6e7', .01, .91)
    night = finish('Diva / navy velvet', '0c162c', .04, .72)
    lapis = finish('Diva / sapphire taffeta', '315688', .19, .36)
    glass = enamel(w,'blue topaz','79deff',.92)
    lamp = enamel(w,'champagne crystal','ffcd74',.94)

    w.socket = 'Body'
    # The stole curves behind the neck, then splits into two tapered ends.
    def boa(t):
        a = (t-.5)*4.99
        return .519*sin(a), .421*cos(a), .472-.152*(abs(a)/2.495)**5
    w.cord('ermine stole',arc_points(49,boa),lambda t:.077+.012*cos(34*pi*t),white,10)
    for side in (-1,1):
        tip = [(side*x,y,z) for x,y,z in
               [(.395,-.284,.409),(.332,-.344,.335),(.314,-.363,.234),
                (.335,-.334,.148),(.363,-.301,.113)]]
        w.cord('ermine tip',tip,lambda t:.086-.079*t**2,white,10)
        # Gold soutache frames the miniature stage microphone.
        for j in range(2):
            path=[(.027,.047),(.195,.174),(.195,.306),(.235,.398),(.325,.473)]
            w.cord('satin soutache',[chest(side*(x+.034*j),z,.023) for x,z in path],
                   .009 if not j else .005,gold,6)
    panel(w,'velvet bib',[(.052,-.018,.018),(.163,-.181,.181),
                           (.312,-.181,.181),(.507,-.267,.267)],night,.014)
    w.cord('gold neckline',arc_points(19,lambda t:chest(.513*(t-.5),.454+.043*(2*t-1)**2,.031)),.009,gold,6)
    for j in range(-3,4):
        x=.064*j
        w.orb('neckline pearl',chest(x,.454+.043*(x/.256)**2,.039),(.013,.011,.013),white,8)
    # An actual grille wrapped round the capsule, with a centre spine and fork.
    def capsule(a,z,r):
        return .1*r*sin(a),-.474-.06*r*cos(a),z
    sections=[(.193,.58),(.207,.87),(.238,1),(.339,1),(.375,.88),(.396,.58),(.4,.28)]
    w.rings('vocal microphone',[[capsule(i*tau/20,z,r) for i in range(20)]
                               for z,r in sections],gold)
    for j in range(5):
        z=.233+j*.031
        w.cord('horizontal grille',arc_points(13,lambda t:capsule(2.55*(t-.5),z,1.025)),
               .009,night,6)
    w.cord('chrome spine',[(0,-.537,.217),(0,-.546,.316),(0,-.537,.369)],.009,p['trim'],6)
    w.cord('microphone yoke',arc_points(17,lambda t:(.131*cos(pi*t),-.473,.272-.129*sin(pi*t))),
           .015,gold,7)
    for side in (-1,1):
        w.orb('yoke pivot',(side*.127,-.474,.27),(.025,.025,.026),lamp,8)
    finished_box(w,'mic foot',(.039,.033,.08),(0,-.473,.115),.007,gold)
    w.orb('switch',(0,-.498,.101),(.025,.012,.025),glass,8)

    # A stepped Art Deco sunburst fitted to the convex back, edged with crystals.
    def back(a,z,lift=0):
        r = .501+.062*z+lift
        return r*sin(a),.819*r*cos(a),z
    for j in range(-4,5):
        a=j*.201
        top=.407-.044*abs(j)
        def spoke(d,t):
            return back((a+d)*(.16+.84*t),.075+(top-.075)*t,.014)
        points=[spoke(d,t) for t in (0,.42,.79,1) for d in (-.091,0,.091)]
        w.mesh('sunburst pleat',points,[(k,k+1,k+4,k+3) for k in range(9) if k%3!=2],
               lapis if j%2 else night)
        path=[spoke(d,t) for d,t in [(-.092,0),(-.092,.55),(-.092,1),(0,1.053),
                                     (.092,1),(.092,.55),(.092,0)]]
        w.cord('gilt fan rib',path,.007,gold,5)
        w.orb('fan crystal',spoke(0,.88),(.014,.014,.018),lamp if j%2 else glass,8)
    for j in range(2):
        w.cord('draped back chain',arc_points(29,lambda t:back(2.37*(t-.5),
               .049+.042*j+.29*abs(t*2-1)**2,.034)),.009,gold,6)
    w.orb('sunburst clasp',(0,.458,.096),(.078,.026,.064),gold,12)
    w.orb('sunburst sapphire',(0,.482,.096),(.057,.019,.045),glass,10)

    w.socket = 'Head'
    # Raised side part, soft Marcel waves and an asymmetric rolled chignon.
    w.lathe('champagne crown',[(.005,.507,.434),(.116,.50,.436),(.23,.425,.375),
            (.314,.295,.275),(.355,.136,.129),(.357,.02,.019)],blonde)
    for j in range(3):
        lock=[(x-.019*j,y+.053*j,z+.069*j) for x,y,z in
              [(-.462,-.186,-.064),(-.441,-.286,.049),(-.341,-.377,.126),
               (-.189,-.427,.119),(-.034,-.443,.074),(.119,-.43,.087),
               (.258,-.398,.166),(.291,-.32,.242),(.24,-.234,.297),
               (.141,-.161,.295),(.085,-.095,.228),(.029,-.041,.181)]]
        w.cord('sculpted wave',lock,lambda t:.021+.072*sin(pi*t)**.7,blonde if j!=1 else silk,10)
        w.cord('wave glint',[(x,y-.086,z+.013) for x,y,z in lock[2:8]],lambda t:.003+.007*sin(pi*t),
               silk if j!=1 else blonde,6)
    for side in (-1,1):
        # A short bob clears the neck gauge and stops behind the eyeballs.
        for j in range(5):
            def curl(t):
                a=.825+j*.338+.164*sin(1.55*pi*t)
                r=.218+.374*sin(1.72*t)
                return side*r*sin(a),.842*r*cos(a),.302-.578*t+.044*cos(t*tau)
            w.cord('rolled bob',arc_points(11,curl),lambda t:.083+.024*sin(pi*t),
                   blonde if j!=2 else silk,8)
    # Successive rolls in the nape turn under the hairpiece, above the readout.
    for j in range(3):
        r=.448+.047*j
        w.cord('folded chignon',arc_points(23,lambda t:(r*sin(2.12*(t-.5)),
               .851*r*cos(2.12*(t-.5)),.178-.124*j-.102*sin(pi*t))),
               .092,blonde if j!=1 else silk,9)
    w.orb('side bun',(-.286,.252,.214),(.264,.245,.23),blonde,18)
    for j in range(3):
        def twist(t):
            a=t*1.61*pi+.52*j
            r=.22-.042*j
            return -.286+r*cos(a),.397+.042*j,.214+r*sin(a)
        w.cord('pinned roll',arc_points(19,twist),.033,silk if j%2 else honey,7)
    for j in range(3):
        w.cord('hair slide',[(.292+j*.044,-.427+j*.038,.102-j*.03),
                             (.402+j*.041,-.347+j*.05,.224-j*.03)],.013,gold,6)
    w.star('diamond comb',.393,-.396,.128,.089,.035,4,gold)
    w.orb('comb gem',(.393,-.416,.128),(.031,.015,.044),glass,8)
    for side in (-1,1):
        pivot=(side*.597,-.173,-.269)
        w.orb('ear stud',pivot,(.049,.038,.047),gold,10)
        w.orb('ear diamond',(pivot[0],-.201,pivot[2]),(.026,.019,.028),lamp,8)
        x=pivot[0]
        drops=[w.cord('pendant frame',[(x,-.183,-.287),(x+.061,-.183,-.398),
                     (x,-.183,-.516),(x-.061,-.183,-.398),(x,-.183,-.287)],.011,gold,6),
               w.rings('cut topaz',[[(x+r*sin(i*tau/6),-.19+r*.64*cos(i*tau/6),z) for i in range(6)]
                       for z,r in [(-.475,.002),(-.404,.038),(-.324,.003)]],glass,smooth=False),
               w.orb('ear pearl',(x,-.183,-.535),(.023,.021,.035),white,8)]
        moving_detail(drops,'Pendant',pivot,'Chandelier '+str(side))
