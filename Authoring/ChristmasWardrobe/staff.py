"""Stage wardrobe. All fittings share the semibot's five native cosmetic sockets."""
from math import cos, sin, tau

from mens import Atelier, finish
from footwear import cuff, relief_star, upper, welt, SOLE
from winter_men import finished_box
import staff_dj
import staff_operators
import staff_hosts
import staff_dj_duo
import staff_operator_duo
import staff_host_duo
import staff_punk
import staff_iris
import staff_diva


# Order is the saved preset and portrait order, beginning at 11.
PALETTES = {
    'AuroraDJ':          ('e9e3d6', '428f9c', 'f2b85c', '295366'),
    'VinylDJ':           ('302840', 'bfa074', '68d7cf', '483649'),
    'PrismDJ':           ('1e3445', 'd5e6ed', 'cf72e9', '293456'),
    'FieldOperator':     ('455857', 'c5a77c', 'edb24c', '59473a'),
    'NoirOperator':      ('272832', '97858a', 'c5bca7', '37303e'),
    'BroadcastOperator': ('182e46', '81a5b0', 'ee715d', '213d56'),
    'GalaHost':          ('173e44', 'e9debd', 'd4aa57', '194c50'),
    'RingmasterHost':    ('702639', '222d3b', 'e4b965', '262c44'),
    'StarlightHost':     ('e9dfd3', '53647e', 'c69e59', '364a71'),
    'NyaDJ':             ('282036', 'ff8abc', 'bd88fc', '382748'),
    'SirenDJ':           ('11515e', 'f1dfc4', 'ec9a74', '174453'),
    'PolarOperator':     ('b94b27', 'f5e7cb', 'efb250', '324454'),
    'SignalOperator':    ('293147', 'e4ddc5', 'f37c51', '37354e'),
    'MasqueradeHost':    ('462449', 'e7af63', 'efcc7c', '361937'),
    'MaestroHost':       ('182338', 'eee0ca', 'dcab59', '20283b'),
    'PunkDJ':            ('221e30', 'c4f447', 'a6a4c4', '3c2750'),
    'IrisOperator':      ('9c3d43', 'ffe0af', 'e7a664', '513743'),
    'DivaHost':          ('173058', 'f4dca6', 'efb758', '1c365d'),
}
NAMES = list(PALETTES)


def jacket(w, name, p):
    w.socket = 'Body'
    length = {'GalaHost': .09, 'RingmasterHost': .25, 'StarlightHost': .14,
              'MasqueradeHost': .20, 'MaestroHost': .24, 'DivaHost': .105}.get(name, .05)

    def hem(x, y, z, a):
        # Clear the lower shell as the back of the coat drops below its own socket.
        back = max(0, -cos(a))
        drape = max(0, (.10-z)/.13) * back
        if name in ('RingmasterHost', 'MaestroHost'):
            drape *= .42 + .82*min(1, abs(sin(a))*3.2)
        return x*(1+.033*drape), y+.054*drape, z-length*drape

    w.lathe('tailored shell', [(-.026,.468,.374),(-.008,.480,.387),(.07,.473,.38),
             (.18,.483,.39),(.37,.511,.413),(.46,.505,.406),(.52,.46,.366)],p['cloth'],hem)
    w.lathe('ribbed collar',[(.46,.509,.411),(.48,.495,.399),(.532,.448,.358)],p['trim'])
    w.lathe('hem piping',[(.005,.481,.388),(.018,.483,.39),(.033,.479,.386)],p['trim'],hem)


def skirt(w, name, p):
    # Folds grow gradually from the hip and leave the knee sockets unobstructed.
    pleated = name == 'NyaDJ'
    count = 16 if pleated else 8
    def fold(x,y,z,a):
        flare = max(0, (.20-z)/.22)
        k = 1 + flare * (.032 if pleated else .024) * cos(count*a)
        scallop = 0 if pleated else .015*cos(count*a) - (.082 if name=='SirenDJ' else .06)*max(0,-cos(a))**2
        return x*k,y*k,z+flare*scallop
    base = -.038 if pleated else -.014
    w.lathe('pleated skirt' if pleated else 'scalloped overskirt',
            [(base,.373,.358),(.006,.369,.354),(.146,.33,.33),(.209,.313,.313)],
            p['lower'],fold,count=96)
    for h,material in [(.005,p['trim']),(.038,p['metal'])]:
        w.lathe('woven edging',[(base+h,.377-h*.12,.362-h*.12),
                                (base+h+.011,.376-h*.12,.361-h*.12)],material,fold,count=96)
    w.lathe('broad sash',[(.174,.33,.33),(.207,.324,.324),(.252,.317,.317)],p['cloth'])
    for z,r in [(.175,.332),(.239,.321)]:
        w.lathe('sash seam',[(z,r,r),(z+.01,r,r)],p['trim'])
    if pleated:
        for s in (-1,1):
            finished_box(w,'silver clasp',(.05,.022,.036),(s*.114,-.309,.212),.006,p['metal'])
            for j in range(3):
                a=s*(.25+.39*j)
                w.cord('plaid pinstripe',[(sin(a)*r,-cos(a)*r,z) for r,z in
                       ((.37,.028),(.343,.11),(.331,.169))],.003,p['trim'],5)
    else:
        for j in range(8):
            a=tau*j/8
            w.orb('sash pearl',(.33*sin(a),-.33*cos(a),.21),(.014,.014,.014),p['ivory'],8)


def stage_skirt(w, name, p):
    # A bias-cut kilt, a bell skirt and a dropped evening train share the waist socket.
    punk, iris = name == 'PunkDJ', name == 'IrisOperator'
    panels = 12 if punk else 8 if iris else 10
    def hem(a):
        if punk:
            return -.024 + .057*sin(a)
        if iris:
            return -.043 + .008*cos(8*a)
        return -.078 + .015*cos(10*a) - .143*max(0,-cos(a))**2
    def fit(a, h, lift=0):
        wave = (1-h)**2 * cos(panels*a)
        r = .319 + (.065 if iris else .047)*(1-h) + (.014 if punk else .008)*wave + lift
        return (r*sin(a), -r*cos(a), .212*h + hem(a)*(1-h))
    def fabric(label, rows, material, lift=0):
        w.rings(label,[[fit(tau*i/96,h,lift) for i in range(96)] for h in rows],
                material,cap=False,smooth=not punk)
    fabric('skirt panels',[0,.07,.38,.69,1],p['cloth'] if iris else p['lower'])
    fabric('hem facing',[0,.045],p['trim'] if iris or punk else p['metal'],.003)
    fabric('narrow braid',[.092,.117],p['metal'] if punk else p['trim'],.003)
    w.lathe('fitted belt',[(.168,.331,.331),(.178,.336,.336),(.235,.324,.324),(.244,.316,.316)],
            p['dark'] if punk else p['lower'] if iris else p['cloth'])
    if punk:
        for i in range(12):
            a=tau*i/12
            w.cord('kilt piping',[fit(a,h,.004) for h in (.12,.35,.61,.86)],.0035,p['metal'],5)
        for i in range(21):
            a=tau*i/21
            w.orb('belt stud',(.335*sin(a),-.335*cos(a),.204),(.012,.012,.012),p['metal'],6)
        finished_box(w,'offset buckle',(.075,.021,.058),(-.078,-.323,.205),.005,p['metal'])
        finished_box(w,'buckle inset',(.052,.018,.033),(-.078,-.333,.205),.004,p['dark'])
        w.cord('hip chain',[fit(.16+1.29*i/20,.84-.39*sin(tau*i/40),.017)
                            for i in range(21)],.006,p['metal'],6)
    elif iris:
        for j in range(2):
            for i in range(16):
                a=tau*(i+.5*j)/16
                w.orb('polka dot',fit(a,.28+.26*j,.003),(.012,.012,.012),p['trim'],6)
        finished_box(w,'brass belt clasp',(.082,.021,.049),(0,-.336,.204),.006,p['metal'])
    else:
        for i in range(10):
            a=tau*i/10
            w.cord('deco fan',[fit(a+da,h,.005) for da,h in
                   [(-.314,.68),(-.16,.45),(0,.13),(.16,.45),(.314,.68)]],.004,p['metal'],5)
            w.orb('seed pearl',fit(a,.17,.01),(.011,.011,.013),p['trim'],6)
        w.star('belt jewel',0,-.34,.202,.046,.014,4,p['metal'])


def waist(w, name, role, p):
    w.socket = 'Waist'
    w.lathe('fitted lower panels',[(.007,.300,.300),(.019,.306,.306),(.152,.310,.310),
                                    (.245,.308,.308),(.279,.306,.306)],p['lower'])
    if name in ('PunkDJ','IrisOperator','DivaHost'):
        stage_skirt(w,name,p)
        return
    if name in ('NyaDJ','SirenDJ','MasqueradeHost'):
        skirt(w,name,p)
        return
    if role == 'dj':
        # Hem patterns carry the headphone silhouette round the back.
        def knit(x,y,z,a):
            if name == 'AuroraDJ':
                z += .016*cos(12*a)
            elif name == 'PrismDJ':
                z += .075*abs(sin(a))
            return x,y,z
        for z,mat in ((.04,p['trim']),(.068,p['metal'])):
            w.lathe('double woven stripe',[(z,.311,.311),(z+.012,.311,.311)],mat,knit,count=72)
        if name == 'VinylDJ':
            for s in (-1,1):
                w.cord('pocket binding',[(s*.143,-.278,.236),(s*.198,-.244,.172),
                       (s*.242,-.20,.142)],.008,p['trim'])
    elif role == 'operator':
        w.lathe('equipment belt',[(.174,.31,.31),(.18,.319,.319),(.235,.319,.319),(.24,.31,.31)],p['dark'])
        finished_box(w,'belt clasp',(.093,.021,.048),(0,-.321,.207),.008,p['metal'])
        if name == 'NoirOperator':
            for i in range(24):
                a = tau*i/24
                w.cord('suit pinstripe',[(r*sin(a),-r*cos(a),z) for z,r in
                       ((.022,.307),(.145,.312),(.177,.312))],.0019,p['trim'],5)
        else:
            for s in (-1,1):
                # Belt cases sit tangentially on the hips, clear of the arms.
                a = s*.85
                for label, height, radius, depth, z, mat in (
                    ('belt case',.113,.317,.048,.16,p['cloth']),('flap',.046,.343,.017,.192,p['trim'])):
                    w.rings(label,[[(r*sin(a+t),-r*cos(a+t),level) for t,r in
                                     ((-.188,radius-depth/2),(.188,radius-depth/2),
                                      (.188,radius+depth/2),(-.188,radius+depth/2))]
                                     for level in (z-height/2,z+height/2)],mat,smooth=False)
                w.orb('snap',(sin(a)*.354,-cos(a)*.354,.187),(.01,.01,.01),p['metal'],8)
    else:
        for j in range(3):
            z = .188+j*.026
            w.lathe('silk cummerbund',[(z,.310,.310),(z+.01,.318,.318),(z+.026,.312,.312)],
                    p['cloth'] if name!='StarlightHost' else p['trim'])
        for s in (-1,1):
            a = s*.57
            w.cord('formal trouser braid',[(sin(a)*r,-cos(a)*r,z) for z,r in
                   ((.021,.307),(.135,.312),(.19,.312))],.005,p['metal'],6)
        if name == 'StarlightHost':
            w.star('sash star',0,-.337,.22,.041,.014,4,p['metal'])


def footwear(w, name, role, p):
    side = 1 if w.socket == 'LegLeft' else -1
    if name in ('PunkDJ','IrisOperator','DivaHost'):
        punk, iris = name == 'PunkDJ', name == 'IrisOperator'
        welt(w,'sole',.076,.161,.066,SOLE,p['dark'] if punk or iris else p['metal'],.028 if punk else .014)
        upper(w,'ankle boot',[(-.536,.074,.156,.064,.004),(-.507,.074,.155,.062,.009),
              (-.482,.061,.111,.055),(-.445,.05,.058,.051),(-.404,.052,.053,.053),
              (-.322,.065,.066,.066)],p['lower'] if iris else p['cloth'])
        if punk:
            cuff(w,'boot collar',-.36,.047,.065,p['dark'])
            for j in range(4):
                w.cord('cross lacing',[(s*.034,-.064+.002*j,-.455+.023*j+.006*s*(-1)**j)
                                      for s in (-1,1)],.005,p['trim'] if side>0 else p['metal'],6)
            finished_box(w,'boot buckle',(.016,.046,.028),(side*.068,0,-.339),.004,p['metal'])
        elif iris:
            cuff(w,'contrast cuff',-.398,.078,.059,p['trim'],.012)
            cuff(w,'cherry strap',-.381,.023,.067,p['cloth'])
            w.orb('gilt button',(0,-.071,-.37),(.014,.009,.014),p['metal'],8)
        else:
            cuff(w,'gilt boot trim',-.352,.024,.064,p['metal'],.011)
            relief_star(w,0,-.059,-.391,.026,.047,p['trim'])
    elif name in ('NyaDJ','SirenDJ'):
        nya = name=='NyaDJ'
        welt(w,'platform sole',.077,.163,.069,SOLE,p['dark'] if nya else p['metal'],.027 if nya else .015)
        upper(w,'dance boot',[(-.537,.075,.162,.067,.008),(-.509,.074,.158,.063,.006),
              (-.483,.062,.125,.056),(-.45,.048,.061,.049),(-.39,.054,.055,.056),
              (-.302,.063,.063,.064)],p['cloth'] if nya else p['lower'])
        cuff(w,'boot lip',-.341,.044,.066,p['trim'],.007)
        if nya:
            for j in range(3):
                cuff(w,'boot strap',-.44+.034*j,.014,.058+.002*j,p['lower'])
                finished_box(w,'buckle',(.027,.012,.018),(side*.024,-.057,-.433+.034*j),.003,p['metal'])
        else:
            for j in range(3):
                w.orb('pearl stud',(0,-.058,-.409+.026*j),(.009,.009,.009),p['ivory'],8)
            w.cord('shoe piping',[(side*.065,-.11,-.5),(side*.058,-.038,-.455),
                   (side*.062,.013,-.36)],.005,p['metal'],6)
    elif role == 'dj':
        welt(w,'rubber sole',.074,.161,.067,SOLE,p['ivory'],.021)
        upper(w,'padded high top',[(-.529,.073,.16,.066,.008),(-.506,.071,.154,.062,.009),
              (-.48,.057,.114,.054),(-.444,.048,.060,.05),(-.388,.055,.055,.055)],p['lower'])
        cuff(w,'knit ankle',-.41,.033,.058,p['trim'])
        for j in range(3):
            w.cord('sneaker lace',[(-.041,-.115+.019*j,-.478+.012*j),
                   (0,-.125+.019*j,-.47+.012*j),(.041,-.115+.019*j,-.478+.012*j)],.0047,p['ivory'],6)
        w.cord('side flash',[(side*.071,-.081,-.505),(side*.058,-.016,-.481),
               (side*.054,.033,-.429)],.008,p['metal'],6)
    elif role == 'operator':
        welt(w,'work boot tread',.071,.155,.063,SOLE,p['dark'],.018)
        upper(w,'location boot',[(-.532,.070,.154,.062,.004),(-.51,.069,.15,.058,.007),
              (-.49,.058,.116,.055),(-.45,.047,.055,.05),(-.353,.058,.058,.058),
              (-.319,.063,.063,.063)],p['lower'])
        if name=='PolarOperator':
            cuff(w,'shearling collar',-.381,.072,.072,p['trim'],.006)
        elif name=='SignalOperator':
            for z in (-.414,-.386):
                cuff(w,'reflective boot stripe',z,.015,.061,p['trim'])
        cuff(w,'ankle strap',-.446,.021,.05,p['trim'])
        cuff(w,'rolled boot shaft',-.36,.04,.062,p['dark'])
        finished_box(w,'strap buckle',(.013,.035,.024),(side*.051,0,-.435),.004,p['metal'])
    else:
        welt(w,'stacked sole',.065,.155,.057,SOLE,p['dark'])
        upper(w,'patent evening boot',[(-.538,.064,.15,.056,.005),(-.517,.062,.15,.054,.008),
              (-.497,.052,.113,.05),(-.455,.041,.047,.043),(-.393,.049,.05,.05),
              (-.325,.059,.061,.06)],p['shoe'])
        cuff(w,'dress gaiter',-.431,.108,.047,p['trim'] if name=='GalaHost' else p['cloth'],.007)
        cuff(w,'gaiter binding',-.336,.012,.064,p['metal'],.007)
        if name == 'StarlightHost':
            relief_star(w,0,-.058,-.381,.024,.036,p['metal'])
        else:
            for z in (-.411,-.379,-.347):
                w.orb('gaiter stud',(side*.036,-(.038+.16*(z+.411)),z),(.007,.007,.007),p['metal'],8)


def build_staff(name):
    cloth,trim,accent,lower = PALETTES[name]
    p = {k:finish(name+' / '+k,c,m,r) for k,c,m,r in (
        ('cloth',cloth,.03,.78), ('trim',trim,.08,.55), ('metal',accent,.65,.3),
        ('lower',lower,.035,.71), ('dark','20242b',.12,.48), ('ivory','eee6ce',.03,.65),
        ('shoe','201c28',.23,.31))}
    w = Atelier(name)
    jacket(w,name,p)
    if name=='PunkDJ':
        role, tailor = 'dj', staff_punk
    elif name=='IrisOperator':
        role, tailor = 'operator', staff_iris
    elif name=='DivaHost':
        role, tailor = 'host', staff_diva
    elif name.endswith('DJ'):
        role, tailor = 'dj', staff_dj_duo if name in ('NyaDJ','SirenDJ') else staff_dj
    elif name.endswith('Operator'):
        role, tailor = 'operator', staff_operator_duo if name in ('PolarOperator','SignalOperator') else staff_operators
    else:
        role, tailor = 'host', staff_host_duo if name in ('MasqueradeHost','MaestroHost') else staff_hosts
    tailor.dress(w,name,p)
    waist(w,name,role,p)
    for socket in ('LegLeft','LegRight'):
        w.socket = socket
        footwear(w,name,role,p)


BUILDERS = {name:(lambda n=name: build_staff(n)) for name in NAMES}
