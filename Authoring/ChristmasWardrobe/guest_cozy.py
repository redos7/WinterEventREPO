"""Mochi the harp seal and Cocoa's peppermint café, fitted to the five guest sockets."""
from math import cos, pi, sin, tau

from footwear import SOLE, cuff, upper, welt
from mens import Atelier, arc_points, finish, moving_detail
from staff_dj import diffuser
from winter_men import finished_box, paints


def winter_boots(w, leather, sole, fleece, trim, pom, skates=False):
    for side, socket in ((-1, 'LegRight'), (1, 'LegLeft')):
        w.socket = socket
        bottom = SOLE + (.025 if skates else 0)
        welt(w, 'layered sole', .074, .157, .063, bottom, sole, .017)
        upper(w, 'snow boot', [(bottom+.015,.073,.155,.063,.005),
              (bottom+.031,.072,.15,.062,.01), (bottom+.053,.065,.123,.055,.006),
              (-.432,.05,.059,.05), (-.39,.057,.056,.057), (-.318,.069,.068,.069)], leather)
        cuff(w, 'folded cuff', -.377, .064, .072, fleece, .006)
        cuff(w, 'woven cuff stripe', -.351, .013, .079, trim, .006)
        if skates:
            for y in (-.078,.018):
                finished_box(w, 'blade pillar', (.024,.031,.036), (0,y,SOLE+.025), .004, sole)
            w.cord('curved runner', [(0,.051,SOLE+.005),(0,-.11,SOLE+.005),
                   (0,-.14,SOLE+.011),(0,-.154,SOLE+.026),(0,-.155,SOLE+.042)],.006,trim,6)
            w.orb('pom pom', (side*.022,-.072,-.397), (.03,.029,.03),pom,10)
        else:
            for i in range(3):
                w.cord('contrast lacing',[(s*.037,-.06,-.444+.023*i+s*.008*(-1)**i)
                       for s in (-1,1)],.006,pom,6)
            w.orb('brass tack', (side*.081,0,-.34), (.009,.013,.013),trim,8)


def build_mochi():
    w = Atelier('Mochi')
    p = paints('Mochi', {
        'seal': ('f7fbff',.02,.69), 'ice': ('b1ddea',.06,.56),
        'powder': ('a790e9',.02,.58), 'iris': ('65509e',.02,.67),
        'ink': ('24223f',.12,.25), 'rose': ('f05c8f',.03,.64),
        'blush': ('ffb3c5',.02,.72), 'mint': ('4cbcaf',.08,.33),
        'steel': ('a3dae4',.71,.22)})
    snow, ice, iris, pink = (p[k] for k in ('seal','ice','iris','rose'))
    glow = diffuser('Mochi / frozen starlight','96fff3',1.05)

    # A plush pup perched on the brow. The two paddles hinge in the seam
    # above the temples, well outside the native eyes.
    w.lathe('ribbed hat lining',[(-.019,.478,.41),(.024,.52,.44),(.083,.508,.436)],iris)
    w.lathe('harp seal',[(.014,.51,.438),(.058,.565,.474),(.151,.584,.483),
            (.242,.548,.461),(.326,.465,.418),(.408,.342,.311),(.461,.19,.178),
            (.473,.035,.034)],snow,count=44)
    for s in (-1,1):
        w.orb('glass eye',(s*.206,-.435,.229),(.054,.032,.057),p['ink'],16)
        w.orb('catchlight',(s*.206-.013,-.464,.245),(.014,.008,.014),snow,8)
        w.orb('plush cheek',(s*.287,-.414,.139),(.075,.015,.03),p['blush'],12)
        w.orb('muzzle',(s*.052,-.473,.155),(.087,.052,.056),snow)
        w.cord('muzzle stitch',[(0,-.525,.173),(s*.012,-.528,.149),
               (s*.036,-.529,.144),(s*.055,-.526,.154)],.0065,p['ink'],6)
        for i in (-1,0,1):
            w.cord('whisker',[(s*.095,-.516,.15+i*.015),(s*.169,-.503,.15+i*.031),
                   (s*.236,-.477,.15+i*.049)],.0045,iris,5)
        pivot = (s*.493,.026,.14)
        fin = w.rings('front flipper', [[(s*x, .026+r*cos(tau*j/14),z+s*h*sin(tau*j/14))
                       for j in range(14)] for x,z,r,h in [
                       (.455,.158,.1,.073),(.562,.119,.146,.081),(.693,.057,.154,.062),
                       (.79,.02,.098,.044),(.824,.012,.03,.015)]],snow)
        marks = [w.cord('flipper crease',[(s*.685,y,.118),(s*.751,y,.088),(s*.795,y,.058)],
                         .007, ice,5) for y in (-.015,.066)]
        moving_detail([fin,*marks],'flipper',pivot,'Paddle'+str(s),motionAxis=(0,s,0))
        w.cord('hind flipper',[(s*.042,.361,.129),(s*.092,.46,.181),(s*.177,.529,.288),
               (s*.196,.535,.328)],lambda t:.035+.068*sin(pi*t),ice,12)
    w.orb('button nose',(0,-.523,.189),(.046,.025,.031),p['ink'])
    # Raspberry stocking cap curves over to one side of the pup.
    def tip(x,y,z,a):
        t = (z-.392)/.26
        return x+.147+.223*t*t,y+.016,z-.15*t*t*t-.18*x
    w.lathe('elf cap',[(.403,.183,.185),(.477,.148,.14),(.559,.106,.094),
            (.61,.065,.056),(.651,.024,.02)],pink,tip)
    w.lathe('elf cap fur',[(.382,.181,.187),(.391,.209,.203),(.446,.2,.2),
            (.457,.17,.163)],p['blush'],tip)
    w.orb('elf cap pom',(.393,.016,.484),(.083,.081,.081),snow)
    w.star('hat glint',.15,-.207,.449,.054,.022,4,glow)

    w.socket = 'Body'
    for i in range(3):
        z = -.025+.151*i
        r = .483+.015*i
        w.lathe('quilted down',[(z,r,.388+.012*i),(z+.028,r+.024,.41+.012*i),
                (z+.078,r+.033,.417+.012*i),(z+.133,r+.025,.411+.012*i),
                (z+.162,r,.39+.012*i)],p['powder'])
    w.lathe('rolled scarf',[(.372,.524,.42),(.398,.557,.46),(.49,.532,.448),
            (.538,.461,.374)],pink,lambda x,y,z,a:(x,y,z+.027*sin(a)))
    w.lathe('scarf stripe',[(.424,.558,.461),(.456,.551,.46)],p['blush'],
            lambda x,y,z,a:(x,y,z+.027*sin(a)))
    w.cord('zipper',[(0,-.423,.002),(0,-.447,.35),(0,-.45,.405)],.015,snow)
    w.star('zip pull',0,-.476,.31,.074,.029,4,glow)
    for s in (-1,1):
        w.cord('pocket welt',[(s*.198,-.401,.046),(s*.283,-.368,.118),(s*.337,-.34,.19)],
               .022,iris)
        w.cord('satchel strap',[(s*.258,.349,.477),(s*.245,.406,.36),
               (s*.21,.434,.19),(s*.222,.36,.024)],.026,iris)
    # A fish-shaped crossbody bag with a split tail and contrasting scales.
    w.orb('fish purse',(-.045,.458,.224),(.247,.083,.141),p['mint'],20)
    for s in (-1,1):
        w.cord('tail lobe',[(.149,.461,.22),(.238,.46,.225+s*.053),(.314,.46,.225+s*.108)],
               lambda t:.019+.053*sin(pi*t),ice)
    w.orb('fish eye',(-.18,.527,.248),(.027,.015,.027),p['ink'],10)
    for i in range(3):
        w.cord('silver scale',arc_points(10,lambda t:(-.09+.069*i+.044*sin(pi*t),
               .54,.154+.139*t)),.009, glow if i==1 else snow,6)

    w.socket = 'Waist'
    def scallop(x,y,z,a):
        return x,y,z+max(0,.19-z)*.084*cos(12*a)
    w.lathe('skating skirt',[(-.041,.383,.38),(.017,.368,.363),(.171,.325,.325),
            (.227,.312,.312),(.265,.308,.308)],iris,scallop,72)
    w.lathe('snow hem',[(-.043,.387,.384),(-.011,.379,.377)],snow,scallop,72)
    w.lathe('velvet waist',[(.177,.33,.33),(.23,.321,.321)],p['powder'])
    for i in range(24):
        a = i*tau/24
        w.orb('hem pearl',(.363*sin(a),-.363*cos(a),.047+.014*cos(12*a)),
              (.013,.013,.013),p['blush'] if i%2 else ice,8)
    winter_boots(w,iris,p['powder'],snow,p['steel'],pink,skates=True)


def snowflake(w, x, y, z, size, mat):
    for i in range(6):
        a=tau*i/6
        def at(r,d=0):
            return x+size*(r*sin(a)+d*cos(a)), y, z+size*(r*cos(a)-d*sin(a))
        w.cord('snowflake spoke',[at(0),at(1)],size*.067,mat,6)
        w.cord('snowflake barb',[at(.78,-.225),at(.54),at(.78,.225)],size*.055,mat,5)


def build_cocoa():
    w = Atelier('Cocoa')
    p = paints('Cocoa', {
        'enamel': ('bf2238',.18,.21), 'cream': ('ffedcb',.02,.65),
        'ganache': ('522721',.03,.21), 'cinnamon': ('b25e37',.03,.72),
        'pine': ('106158',.015,.8), 'espresso': ('39232b',.06,.59),
        'cranberry': ('9e233b',.02,.77), 'brass': ('f7bc60',.64,.3),
        'sugar': ('fffdf0',.03,.34), 'vapor': ('ffefd7',.01,.93)})
    red, cream, brown, brass = (p[k] for k in ('enamel','cream','ganache','brass'))
    glow = diffuser('Cocoa / sugar lights','ffd688',1.05)
    w.lathe('camp mug',[(.003,.461,.383),(.024,.488,.411),(.067,.499,.418),
            (.366,.519,.432),(.394,.529,.442)],red,count=48)
    w.lathe('gilded foot',[(.012,.484,.408),(.026,.495,.419),(.044,.499,.42)],brass)
    w.lathe('bone china lip',[(.361,.518,.433),(.373,.544,.451),(.396,.549,.455),
            (.412,.539,.448),(.416,.502,.421)],cream,count=48)
    w.cord('mug handle',arc_points(25,lambda t:(.471+.262*sin(pi*t),.007,.217+.143*cos(pi*t))),
           .055,red,12)
    for z in (.074,.36):
        w.orb('handle rivet',(.507,.007,z),(.07,.068,.069),brass)
    snowflake(w,0,-.439,.2,.132,cream)
    snowflake(w,0,.439,.2,.132,cream)
    for j in range(24):
        if j%12 in (0,1,11):
            continue
        a=tau*j/24
        w.mesh('gilt lozenge',[(.519*sin(a+d),-.438*cos(a+d),.198+z)
               for d,z in [(0,-.071),(.09,0),(0,.071),(-.09,0)]],[(0,1,2,3)],
               glow if j%2 else brass)
    w.lathe('hot chocolate',[(.412,.5,.417),(.423,.49,.404),(.428,.45,.382)],brown,count=48)
    # A single tapered strand of piped cream ending in a curled peak.
    def swirl(t):
        a = tau*(2.42*t+.31)
        r = .289*(1-t)**.83
        return -.034+r*cos(a),-.021+.88*r*sin(a),.453+.235*t+.079*t**10
    w.orb('whipped cream',(-.034,-.02,.462),(.345,.308,.119),cream,24)
    w.cord('piped cream',arc_points(91,swirl),lambda t:.107*(1-t**3)**.54+.004,cream,12)
    for i in range(16):
        t=.045+i*.05
        a=tau*(2.42*t+.31)
        x,y,z=swirl(t)
        r=.103*(1-t**3)**.54
        x,y,z=x+r*.72*cos(a),y+r*.72*sin(a),z+r*.65
        w.cord('sugar sprinkle',[(x-.015,y,z-.009),(x+.015,y,z+.009)],.011,
               [red,p['pine'],glow][i%3],6)
    # Curved peppermint stick with a barber-pole stripe wound along its stem.
    def cane(t):
        if t<.55:
            return -.245-.226*t,.113,.417+.67*t
        a=pi*(t-.55)/.45
        return -.3693-.102*(1-cos(a)),.113,.7855+.102*sin(a)
    w.cord('peppermint cane',arc_points(45,cane),.042,p['sugar'],12)
    for i in range(9):
        w.cord('peppermint stripe',arc_points(5,lambda t:cane((i+.47*t)/9)),.0435,red,12)
    p['vapor'].node_tree.nodes['Principled BSDF'].inputs['Alpha'].default_value=.41
    for s in (-1,1):
        pivot=(.27+s*.095,.098,.464)
        steam=w.cord('steam curl',arc_points(21,lambda t:(pivot[0]+s*.041*sin(tau*t),
               pivot[1]+.025*sin(pi*t),pivot[2]+(.38-.055*s)*t)),
               lambda t:.003+.028*sin(pi*t)**.7,p['vapor'],7)
        moving_detail([steam],'steam',pivot,'Wisp'+str(s),motionAxis=(s,0,0))

    w.socket = 'Body'
    w.lathe('wool jumper',[(-.023,.465,.377),(.026,.488,.399),(.154,.501,.41),
            (.364,.523,.427),(.455,.516,.416),(.527,.453,.36)],p['pine'])
    w.lathe('cranberry yoke',[(.271,.518,.425),(.376,.531,.433),(.466,.517,.42)],p['cranberry'])
    for z,r in ((.024,.493),(.256,.519),(.444,.528)):
        w.lathe('knitted border',[(z,r,r*.821),(z+.019,r+.001,r*.823)],cream)
    for i in range(20):
        a=tau*i/20
        def stitch(d,z):
            return .537*sin(a+d),-.443*cos(a+d),z
        w.cord('fir stitch',[stitch(-.112,.301),stitch(0,.414),stitch(.112,.301)],
               .012,cream,5)
        w.orb('tree light',stitch(0,.323),(.014,.014,.015),glow,8)
    w.lathe('ribbed turtleneck',[(.45,.525,.43),(.479,.533,.434),(.533,.475,.39)],p['espresso'])
    for side in (-1,1):
        snowflake(w,0,side*.422,.145,.092,cream)
        for j in (-1,1):
            x=j*.251
            for k in range(3):
                w.orb('berry stitch',(x+.024*(k-1),side*(.36-.013*j*(k-1)),.13+.032*(k%2)),
                       (.034,.025,.034),red,10)
            w.cord('holly stitch',[(x,side*.36,.169),(x+j*.052,side*.34,.205),
                   (x+j*.11,side*.288,.212)],lambda t:.006+.029*sin(pi*t),cream,7)

    w.socket='Waist'
    w.lathe('dark corduroy',[(.008,.302,.302),(.04,.309,.309),(.153,.313,.313),
            (.268,.308,.308)],p['espresso'])
    w.lathe('ribbed hem',[(.142,.318,.318),(.154,.329,.329),(.232,.326,.326),
            (.245,.312,.312)],p['cranberry'])
    for j in range(36):
        a=tau*j/36
        w.cord('hem rib',[(.326*sin(a),-.326*cos(a),z) for z in (.159,.228)],.006,red,5)
    for i in range(14):
        a=tau*i/14
        w.cord('cross stitch',[(.316*sin(a+d),-.316*cos(a+d),z)
               for d,z in [(-.1,.097),(0,.049),(.1,.097)]],.006,cream,5)
    winter_boots(w,p['cinnamon'],p['espresso'],cream,brass,p['cranberry'])
