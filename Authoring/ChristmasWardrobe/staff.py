"""Stage wardrobe. All fittings share the semibot's five native cosmetic sockets."""
from math import cos, sin, tau

from mens import Atelier, finish
from footwear import cuff, relief_star, upper, welt, SOLE
from winter_men import finished_box
import staff_dj
import staff_operators
import staff_hosts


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
}
NAMES = list(PALETTES)


def jacket(w, name, p):
    w.socket = 'Body'
    length = {'GalaHost': .09, 'RingmasterHost': .25, 'StarlightHost': .14}.get(name, .05)

    def hem(x, y, z, a):
        # Clear the lower shell as the back of the coat drops below its own socket.
        back = max(0, -cos(a))
        drape = max(0, (.10-z)/.13) * back
        if name == 'RingmasterHost':
            drape *= .42 + .82*min(1, abs(sin(a))*3.2)
        return x*(1+.033*drape), y+.054*drape, z-length*drape

    w.lathe('tailored shell', [(-.026,.468,.374),(-.008,.480,.387),(.07,.473,.38),
             (.18,.483,.39),(.37,.511,.413),(.46,.505,.406),(.52,.46,.366)],p['cloth'],hem)
    w.lathe('ribbed collar',[(.46,.509,.411),(.48,.495,.399),(.532,.448,.358)],p['trim'])
    w.lathe('hem piping',[(.005,.481,.388),(.018,.483,.39),(.033,.479,.386)],p['trim'],hem)


def waist(w, name, role, p):
    w.socket = 'Waist'
    w.lathe('fitted lower panels',[(.007,.300,.300),(.019,.306,.306),(.152,.310,.310),
                                    (.245,.308,.308),(.279,.306,.306)],p['lower'])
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
    if role == 'dj':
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
    if name.endswith('DJ'):
        role, tailor = 'dj', staff_dj
    elif name.endswith('Operator'):
        role, tailor = 'operator', staff_operators
    else:
        role, tailor = 'host', staff_hosts
    tailor.dress(w,name,p)
    waist(w,name,role,p)
    for socket in ('LegLeft','LegRight'):
        w.socket = socket
        footwear(w,name,role,p)


BUILDERS = {name:(lambda n=name: build_staff(n)) for name in NAMES}
