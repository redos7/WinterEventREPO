"""Nine staff silhouettes, built on the measured wardrobe socket fittings."""
from math import sin, cos, pi, tau
from mens import Atelier, finish
from winter_men import finished_box, disk_xz, ring_xz
from footwear import upper, welt, SOLE

NAMES = ['AuroraDJ','VinylDJ','PrismDJ','FieldOperator','NoirOperator','BroadcastOperator','GalaHost','RingmasterHost','StarlightHost']

def build_staff(name):
    i=NAMES.index(name); role=i//3; variant=i%3
    palettes=[('e9e3d6','428f9c','f2b85c'),('302840','bfa074','68d7cf'),('1e3445','d5e6ed','cf72e9'),('455857','c5a77c','edb24c'),('272832','97858a','c5bca7'),('182e46','81a5b0','ee715d'),('173e44','e9debd','d4aa57'),('702639','222d3b','e4b965'),('e9dfd3','53647e','c69e59')]
    cloth,trim,accent=palettes[i]
    p={k:finish(name+' / '+k,c,m,r) for k,c,m,r in [('cloth',cloth,.03,.78),('trim',trim,.08,.55),('metal',accent,.65,.3),('dark','20242b',.12,.48),('ivory','eee6ce',.03,.65)]}
    rgb=finish(name+' / RGB diffuser','ffffff',.0,.3)
    rgb.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(1,1,1,1)
    rgb.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=1
    w=Atelier(name)
    w.socket='Body'
    # All three groups use the existing measured shell fitting, with different hems and tailoring.
    def hem(x,y,z,a):
        tail=max(0,-cos(a))*(.25 if role==2 else .06)
        return x,y,z-tail*max(0,(.10-z)/.13)
    w.lathe('tailored shell', [(-.026,.468,.374),(-.008,.480,.387),(.07,.473,.38),(.18,.483,.39),(.37,.511,.413),(.46,.505,.406),(.52,.46,.366)],p['cloth'],hem)
    w.lathe('ribbed collar',[(.46,.509,.411),(.48,.495,.399),(.532,.448,.358)],p['trim'])
    w.lathe('hem piping',[(.005,.481,.388),(.018,.483,.39),(.033,.479,.386)],p['trim'],hem)
    if role==0:
        # Musical note, raised rather than printed; all three have distinct chest construction.
        w.orb('note head',(-.07,-.413,.27),(.065,.022,.037),p['metal'])
        w.cord('note stem',[(-.02,-.415,.28),(-.02,-.418,.40),(.065,-.416,.375)],.014,p['metal'])
        if variant==0:
            pts=[(.49*sin(tau*j/80),-.399*cos(tau*j/80),.19+.06*sin(2*tau*j/80)) for j in range(81)]
            w.cord('garland cable',pts,.009,p['dark'])
            for j in range(24):
                a=tau*j/24
                light=finish(name+' bulb '+str(j),'7debdc' if j%2 else 'f6c888',.1,.25)
                light.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=light.diffuse_color
                light.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=.7
                w.orb('garland pearl',(.501*sin(a),-.410*cos(a),.19+.06*sin(2*a)),(.017,.017,.022),light,10)
        elif variant==1:
            for side in (-1,1):
                w.cord('bomber seam',[(side*.29,-.35,.05),(side*.31,-.35,.30),(side*.32,-.32,.47)],.013,p['trim'])
            for j in range(6):w.orb('sequencer key',((j-2.5)*.045,-.403,.14),(.014,.01,.021),p['metal'],10)
        else:
            for side in (-1,1):
                w.cord('prism chevron',[(side*.39,-.28,.39),(0,-.427,.17),(side*.39,-.28,.08)],.018,p['metal'])
    elif role==1:
        # Utility vest / film waistcoat / broadcast jacket, with physical accessories.
        for side in (-1,1):
            finished_box(w,'stitched field pocket' if variant==0 else 'tailored breast pocket',(.18,.035,.13),(side*.25,-.363,.22),.018,p['trim'])
            w.cord('pocket seam',[(side*.25-.075,-.388,.27),(side*.25+.075,-.388,.27)],.006,p['metal'])
        w.cord('camera strap',[(-.36,-.30,.48),(.05,-.435,.20),(.32,-.32,.03)],.026,p['dark'])
        finished_box(w,'compact camera',(.22,.09,.13),(.05,-.44,.16),.015,p['dark'])
        disk_xz(w,'camera lens',(.05,-.49,.16),[(0,.055),(.035,.055),(.048,.044)],p['metal'])
        disk_xz(w,'camera glass',(.05,-.54,.16),[(0,.037),(.006,.037)],p['trim'])
        if variant==2:
            finished_box(w,'radio',(.10,.06,.16),(-.25,-.38,.36),.012,p['dark'])
            w.cord('radio aerial',[(-.25,-.38,.44),(-.25,-.38,.59)],.007,p['dark'])
    else:
        # Lapels, bow tie, three-dimensional watch chain and buttons.
        for side in (-1,1):
            w.mesh('satin peaked lapel',[(side*.10,-.42,.32),(side*.30,-.34,.50),(side*.19,-.39,.51),(0,-.425,.19)],[(0,1,2,3)],p['trim'])
            w.orb('bow wing',(side*.065,-.412,.46),(.062,.022,.037),p['metal'])
            for z in (.13,.22,.31):w.orb('jacket button',(side*.13,-.398,z),(.017,.012,.017),p['metal'],10)
        w.orb('bow knot',(0,-.432,.46),(.025,.018,.025),p['dark'])
        w.cord('pocket watch chain',[(.10+.22*t/24,-.397+.05*t/24,.27-.09*sin(pi*t/24)) for t in range(25)],.006,p['metal'])
        if variant==1:
            for s in (-1,1):
                w.orb('epaulette',(s*.40,-.15,.48),(.11,.12,.025),p['metal'])
                for j in range(7):w.cord('epaulette fringe',[(s*(.32+j*.025),-.20,.46),(s*(.32+j*.025),-.20,.37)],.007,p['metal'])
        if variant==2:
            for s in (-1,1):w.star('lapel star',s*.25,-.39,.42,.045,.018,5,p['metal'])
    w.socket='Head'
    if role==0:
        # Head fitting is authored at hat scale then fitted to the stock dome.
        rise=.72 if variant==1 else .49
        w.cord('padded headband',[(.49*cos(pi*j/32),.03,-.33+rise*sin(pi*j/32)) for j in range(33)],.05,p['dark'],12)
        for s in (-1,1):
            w.orb('ear cushion',(s*.49,.015,-.335),(.085,.15,.17),p['dark'])
            w.orb('ear housing',(s*.55,.015,-.335),(.055,.135,.15),p['trim'])
            # Rims distinct by variant, all clean closed silhouettes.
            w.cord('RGB headphone rim',[(s*.598,.015+.105*cos(tau*j/32),-.335+.12*sin(tau*j/32)) for j in range(33)],.014,rgb)
        if variant==1:w.lathe('watch cap',[(.12,.43,.35),(.26,.40,.32),(.37,.23,.19),(.40,.03,.03)],p['cloth'])
        if variant==2:w.cord('angular visor',[(-.36,-.26,.06),(0,-.41,.03),(.36,-.26,.06)],.035,p['metal'])
    elif role==1:
        if variant==0:
            w.lathe('field cap',[(0,.47,.39),(.08,.48,.40),(.17,.42,.35),(.21,.1,.10)],p['cloth'])
            finished_box(w,'cap peak',(.65,.30,.035),(0,-.40,.015),.04,p['trim'])
        elif variant==1:
            w.lathe('director beret',[(.0,.46,.38),(.10,.56,.44),(.18,.48,.39),(.23,.08,.08)],p['cloth'],lambda x,y,z,a:(x+.12*z,y,z))
        else:
            w.cord('production headset',[(.48*cos(pi*j/24),.08,-.35+.48*sin(pi*j/24)) for j in range(25)],.032,p['dark'])
            w.orb('monitor earpad',(.49,.08,-.35),(.07,.13,.14),p['dark'])
        w.cord('talkback boom',[(.49,-.04,-.35),(.38,-.32,-.39),(.22,-.43,-.41)],.014,p['metal'])
        w.orb('talkback capsule',(.22,-.43,-.41),(.035,.03,.03),p['dark'])
    else:
        if variant==1:
            w.lathe('ringmaster topper',[(0,.57,.47),(.04,.57,.47),(.06,.44,.36),(.40,.46,.37),(.43,.48,.39)],p['dark'])
            w.lathe('topper ribbon',[(.075,.45,.37),(.14,.45,.37)],p['cloth'])
        elif variant==0:
            w.lathe('gala pillbox',[(0,.46,.38),(.10,.46,.38),(.15,.40,.33),(.17,.02,.02)],p['cloth'])
            w.star('gala crest',0,-.39,.07,.065,.025,5,p['metal'])
        else:
            w.lathe('starlight circlet',[(0,.47,.39),(.055,.47,.39)],p['metal'])
            for j in range(7):
                a=(j-3)*.22;w.star('circlet star',.46*sin(a),-.40*cos(a),.08+.045*cos(a),.035,.015,5,p['ivory'])
    w.socket='Waist'
    w.lathe('tailored trousers',[(.008,.299,.299),(.02,.305,.305),(.15,.309,.309),(.28,.306,.306)],p['dark'])
    for socket in ('LegLeft','LegRight'):
        w.socket=socket
        upper(w,'staff footwear',[(SOLE,.066,.15,.06),(SOLE+.02,.067,.151,.06),(-.49,.06,.14,.05),(-.44,.043,.065,.045),(-.32,.06,.06,.06)],p['dark'])
        welt(w,'contrast sole',.068,.153,.061,SOLE,p['trim'])
        if role==0:
            for j in range(3):w.cord('sneaker lace',[(-.04,-.10+j*.015,-.48+j*.008),(.04,-.10+j*.015,-.48+j*.008)],.004,p['ivory'])

BUILDERS={name:(lambda n=name:build_staff(n)) for name in NAMES}
