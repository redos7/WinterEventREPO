"""Odette's swan-lake ice revue and Vesper's northern-lights moth gown."""
from math import cos, pi, sin, tau

import bpy
from mathutils import Vector

from footwear import SOLE, cuff, upper, welt
from mens import Atelier, arc_points, moving_detail
from staff_dj import diffuser
from winter_men import finished_box, paints


def drop(w, center, r, length, mat):
    x,y,z=center
    return w.rings('cut crystal', [[(x+rad*cos(i*tau/6),y+rad*sin(i*tau/6),z-d)
                    for i in range(6)] for d,rad in ((0,.16*r),(.25*length,r),
                    (.49*length,.91*r),(length,.05*r))],mat,smooth=False)


def feather(w, base, tip, width, mat, bend=.04):
    # Two ridges and two fine edges, curved along the vane rather than a flat cutout.
    a,b=Vector(base),Vector(tip)
    across=Vector((b.z-a.z,0,a.x-b.x)).normalized()
    ridge=(b-a).cross(across).normalized()
    rows=[]
    for i in range(9):
        t=i/8
        r=width*(.022+sin(pi*t)**.78)*(1.24-.5*t)
        c=a.lerp(b,t)+Vector((0,-bend,.018))*sin(pi*t)
        rows.append([c+v*r for v in (across,.36*ridge,-across,-.36*ridge)])
    w.rings('curved quill',rows,mat,smooth=False)


def bodice(w,mat):
    w.socket='Body'
    w.lathe('satin bodice',[(-.029,.469,.379),(.024,.481,.39),(.19,.491,.401),
            (.368,.517,.418),(.45,.509,.408),(.53,.451,.364)],mat)


def skates(w,p):
    for side,w.socket in ((1,'LegLeft'),(-1,'LegRight')):
        welt(w,'polished sole',.069,.16,.063,SOLE+.029,p['lake'],.014)
        upper(w,'satin skating boot',[(-.509,.069,.156,.061,.005),(-.487,.065,.152,.061,.009),
              (-.47,.056,.109,.053,.007),(-.428,.049,.054,.049),(-.364,.059,.059,.059),
              (-.299,.065,.066,.066)],p['snow'])
        for y in (-.086,.026):
            finished_box(w,'blade pillar',(.019,.033,.032),(0,y,-.525),.004,p['silver'])
        w.cord('runner',[(0,.062,-.542),(0,-.107,-.542),(0,-.137,-.537),
               (0,-.16,-.523),(0,-.168,-.506)],.007,p['silver'],6)
        cuff(w,'blue velvet cuff',-.353,.06,.069,p['blue'],.011)
        cuff(w,'silver edge',-.31,.014,.077,p['silver'],.012)
        for j in range(4):
            w.cord('cross lace',[(s*.031,-.061,-.443+.023*j+s*.009*(-1)**j)
                   for s in (-1,1)],.004,p['lake'],5)
        feather(w,(side*.056,-.023,-.394),(side*.1,.04,-.285),.024,p['ice'],.012)
        w.orb('ankle pearl',(side*.061,-.026,-.379),(.015,)*3,p['spark'],8)


def swan(w,p):
    w.lathe('lake coronet',[(-.012,.478,.392),(.013,.499,.42),(.092,.497,.417),
            (.138,.443,.359)],p['blue'])
    for z,r in ((.006,.503),(.088,.502)):
        w.lathe('silver headband',[(z,r,r*.84),(z+.014,r,r*.84)],p['silver'])
    w.orb('swan mantle',(0,.033,.173),(.455,.367,.19),p['snow'],24)
    # Sculpt an S in the picture plane so the profile and long neck read head-on.
    neck=[(.057,-.185,.122),(-.031,-.243,.185),(-.137,-.262,.252),
          (-.19,-.276,.33),(-.19,-.288,.417),(-.148,-.302,.499),
          (-.065,-.315,.553),(.047,-.32,.579),(.135,-.323,.575)]
    w.cord('swan neck',neck,lambda t:.076+.084*(1-t)**3+.024*t**5,p['snow'],16)
    w.orb('swan head',(.146,-.318,.582),(.143,.115,.108),p['snow'],20)
    w.orb('charcoal mask',(.249,-.356,.564),(.055,.071,.058),p['ink'],14)
    for face in (-1,1):
        w.orb('eye patch',(.217,-.319+face*.091,.587),(.052,.018,.029),p['ink'],12)
        w.orb('catchlight',(.21,-.319+face*.108,.596),(.009,.005,.009),p['snow'],8)
    w.cord('amber bill',[(.259,-.338,.567),(.327,-.348,.539),(.401,-.355,.49),
           (.42,-.355,.489)],lambda t:.009+.043*(1-t),p['bill'],10)
    w.orb('bill tip',(.416,-.355,.49),(.016,.014,.012),p['ink'],8)
    def crown(x,y,z,a):
        return x+.116,y-.32,z+.054*max(0,(z-.671)/.059)*(.5+.5*cos(5*a))
    w.lathe('swan crown',[(.658,.074,.067),(.682,.081,.072),(.73,.104,.088)],
            p['gold'],crown,30)
    for i in range(5):
        a=tau*i/5
        w.orb('crown pearl',crown(.104*sin(a),-.088*cos(a),.73,a),(.016,)*3,p['spark'],8)
    for i in range(18):
        a=tau*i/18
        w.orb('diadem stone',(.502*sin(a),-.425*cos(a),.055),(.018,.017,.019),
              p['spark'] if i%3==0 else p['ice'],8)
    for index,s in enumerate((-1,1)):
        pivot=(s*.247,.012,.13)
        before=set(bpy.context.scene.objects)
        for layer in range(2):
            for i in range(7-layer):
                t=i/(6-layer)
                x=.407+.415*t-.111*layer
                h=.69-.451*t+.1*sin(t*pi)-.14*layer
                y=.127+.056*t-.183*layer
                feather(w,(s*(.177+.14*t),.006-.103*layer,.1),
                        (s*x,y,h),.098-.021*layer,p['ice'] if not layer else p['snow'],.081)
        for j in range(4):
            t=j/3
            feather(w,(s*.209,-.164,.117),(s*(.364+.244*t),-.151,.356-.158*t),
                    .055,p['mist'],.045)
        w.orb('sapphire pin',(s*.294,-.193,.151),(.065,.037,.066),p['blue'],12)
        w.star('frost flash',s*.294,-.245,.151,.056,.018,4,p['spark'])
        moving_detail(set(bpy.context.scene.objects)-before,'SwanWing',pivot,'SwanWing'+str(index),
                      motionAxis=(0,-1,0),candleIndex=index)
    for i in range(-3,4):
        feather(w,(0,.275,.09),(.129*i,.413,.425-.056*abs(i)),.082,p['snow'],.016)


def build_odette():
    w=Atelier('Odette')
    p=paints(w.name,{'snow':('faf8ef',.04,.52),'ice':('99d7ed',.18,.32),
        'mist':('d2f4ff',.11,.39),'lake':('214779',.08,.41),'blue':('408dcc',.13,.36),
        'silver':('c5e7f4',.7,.25),'gold':('ffc65a',.6,.27),'bill':('ff882f',.05,.38),
        'ink':('151b32',.04,.29)})
    p['spark']=diffuser('Odette / glacial opal','92faff',1.23)
    swan(w,p)
    bodice(w,p['blue'])
    w.lathe('silk waist',[(-.025,.48,.388),(.021,.497,.402),(.08,.49,.401)],p['lake'])
    for side in (-1,1):
        for j in range(5):
            t=j/4
            feather(w,(.065*side,-.417,.143+.045*t),
                    (side*(.101+.344*t),-.422+.19*t*t,.481-.152*t),.068,
                    p['snow'] if j%2==0 else p['mist'],.033)
        for j in range(3):
            w.cord('princess seam',[(side*(.136+.084*j),-.399+.022*j,.024),
                   (side*(.174+.095*j),-.395+.036*j,.141),
                   (side*(.246+.083*j),-.373+.051*j,.287)],.007,p['silver'],6)
        w.cord('sapphire ribbon',[(side*.32,.321,.471),(side*.194,.403,.269),
               (side*.046,.416,.062)],.028,p['lake'])
        for j in range(4):
            w.cord('corset lace',[(side*.114,.409,.104+j*.065),
                   (-side*.114,.413,.166+j*.065)],.008,p['silver'],5)
    w.star('breast star',0,-.486,.231,.132,.045,8,p['silver'])
    w.star('diamond inlay',0,-.51,.231,.093,.023,4,p['spark'])
    for j in range(24):
        a=tau*j/24
        w.orb('pearl neckline',(.517*sin(a),-.426*cos(a),.451-.089*max(0,cos(a))**4),
              (.024,)*3,p['snow'],8)
    w.socket='Waist'
    w.lathe('satin hip lining',[(.001,.305,.305),(.074,.317,.317),(.26,.309,.309)],p['lake'])
    for layer,mat in enumerate((p['ice'],p['snow'],p['mist'])):
        def pleat(a,t,offset=0):
            r=.315+(.115-.019*layer)*t+.009*t*cos(16*a)+offset
            z=.221+.013*layer-(.225-.052*layer)*t+.026*sin(pi*t)+.016*t*cos(16*a)
            return r*sin(a),-r*cos(a),z
        for name,steps,material,lift in [('tulle',[1,.74,.38,0],mat,0),
                ('satin edge',[1,.91],p['silver'] if layer==0 else p['blue'],.003)]:
            w.rings(name,[[pleat((j+.5*layer)*tau/96,t,lift) for j in range(96)]
                    for t in steps],material,cap=False)
    w.lathe('silver girdle',[(.222,.329,.329),(.251,.32,.32),(.268,.314,.314)],p['silver'])
    for j in range(16):
        a=(j+.5)*tau/16
        drop(w,(.424*sin(a),-.424*cos(a),-.009),.019,.072 if j%2==0 else .049,
             p['spark'] if j%2==0 else p['silver'])
    for j in range(-4,5):
        feather(w,(.012*j,.298,.157),(.087*j,.589-.052*abs(j),.085-.027*abs(j)),
                .078,p['snow'] if j%2==0 else p['ice'],-.039)
    skates(w,p)


def crescent(w,center,r,mat):
    x,y,z=center
    # Two arcs meet at pointed tips on the right. A ridged section catches the light.
    rows=[]
    for i in range(25):
        a=.89+(tau-1.78)*i/24
        width=r*(.008+.235*sin(pi*i/24)**.9)
        u=x+r*cos(a)+width
        v=z+r*sin(a)
        rows.append([(u+width*cos(a),y,v+width*sin(a)),(u,y+width*.39,v),
                     (u-width*cos(a),y,v-width*sin(a)),(u,y-width*.39,v)])
    w.rings('crescent moon',rows,mat)


def moth_wings(w,p):
    # Each lobe fans out from its own hinge. Both sides receive embroidery,
    # including the eye spots that remain visible from the front.
    upper=[(.24,.566),(.413,.817),(.677,1.067),(.927,1.203),(1.03,1.21),
           (1.016,1.056),(.961,.878),(.933,.659),(.876,.593),
           (.809,.59),(.767,.519),(.661,.481),(.472,.379)]
    lower=[(.494,.413),(.747,.474),(.856,.419),(.906,.289),(.849,.112),
           (.757,.029),(.799,-.142),(.822,-.379),(.765,-.544),
           (.708,-.361),(.66,-.205),(.514,-.019),(.374,.039),(.241,.129)]
    for index,s in enumerate((-1,1)):
        before=set(bpy.context.scene.objects)
        def point(x,h,lift=0):
            return s*(x+.084*(x-.13)),.449+.191*(x-.13)+lift,h
        pivot=point(.13,.297)
        for lobe,rim in enumerate((upper,lower)):
            def at(t,pair,offset=0):
                x,z=pair
                return point(.13+(x-.13)*t,.297+(z-.297)*t,offset)
            # Radial bands are cut from one continuous membrane.
            for inner,outer,mat in [(0,.42,p['deep']),(.42,.72,p['teal'] if lobe else p['violet']),
                                    (.72,.87,p['orchid'] if lobe else p['aqua']),
                                    (.87,1,p['deep'])]:
                # Separate normals for each side, even on the one-sided fallback shader.
                for sign in (-1,1):
                    if inner==0:
                        verts=[point(.13,.297,sign*.002)]+[at(outer,pt,sign*.002) for pt in rim]
                        faces=[(0,i,i+1) for i in range(1,len(rim))]
                    else:
                        verts=[at(t,pt,sign*.002) for pt in rim for t in (inner,outer)]
                        faces=[(i,i+1,i+3,i+2) for i in range(0,len(verts)-2,2)]
                    w.mesh('aurora membrane',verts,faces if s==sign else [q[::-1] for q in faces],mat)
            w.cord('wing piping',[pivot]+[point(*q) for q in rim]+[pivot],.015,p['teal'],6)
            for j in range(1,len(rim)-1,2):
                tip=rim[j]
                w.cord('branch vein',[at(t,tip) for t in (.06,.51,.91)],.009,p['deep'],5)
            for j in range(1,len(rim)-1):
                w.orb('frost speck',at(.94,rim[j]),(.015,)*3,p['glow'] if j%2 else p['violetLight'],7)
            x,z,r=(.68,.798,.16) if not lobe else (.632,.218,.147)
            for sign in (-1,1):
                for layer,(size,mat) in enumerate(((1,p['deep']),(.81,p['gold']),
                        (.71,p['teal']),(.53,p['deep']),(.265,p['glow']))):
                    centre=point(x,z,sign*(.013+.004*layer))
                    ring=[point(x+size*r*cos(tau*j/24),z+size*r*.96*sin(tau*j/24),
                          sign*(.013+.004*layer)) for j in range(24)]
                    faces=[(0,j+1,(j+1)%24+1) for j in range(24)]
                    w.mesh('peacock eye',[centre]+ring,faces if s*sign<0 else [q[::-1] for q in faces],mat)
                w.orb('eyespot glint',point(x-.041,z+.048,sign*.036),(.019,.011,.019),p['moon'],8)
            if not lobe:
                w.cord('aurora streak',[point(*q) for q in ((.304,.578),(.51,.85),
                       (.73,1.048),(.958,1.158))],.011,p['glow'],6)
            else:
                drop(w,point(.765,-.509),.037,.14,p['violetLight'])
        moving_detail(set(bpy.context.scene.objects)-before,'MothWing',pivot,'MothWing'+str(index),
                      motionAxis=(0,0,1),candleIndex=index)


def build_vesper():
    w=Atelier('Vesper')
    p=paints(w.name,{'deep':('191838',.065,.49),'teal':('105367',.21,.33),
        'aqua':('2cbfae',.28,.29),'violet':('5d439d',.21,.32),'orchid':('b589e8',.28,.3),
        'gold':('efd295',.68,.28),'ink':('121327',.13,.33)})
    p['glow']=diffuser('Vesper / aurora','67ffdd',1.05)
    p['violetLight']=diffuser('Vesper / amethyst','d694ff',1.08)
    p['moon']=diffuser('Vesper / moonlight','ffe8a1',1.05)
    w.lathe('midnight chignon',[(.003,.502,.421),(.082,.523,.448),(.192,.47,.404),
            (.269,.376,.317),(.338,.188,.177),(.354,.028,.028)],p['deep'])
    for j in range(-5,6):
        a=j*.27
        w.cord('swept lock',[(r*sin(a+offset),d*cos(a+offset),z) for r,d,z,offset in [
            (.189,.161,.299,.35),(.458,.401,.159,.12),(.535,.459,-.018,0),
            (.565,.482,-.193,-.073),(.59,.483,-.315-.034*cos(4*a),.043)]],
            lambda t:.018+.074*sin(pi*t)**.8,p['violet'] if j%3==0 else p['deep'],9)
    for s in (-1,1):
        for i in range(3):
            w.cord('fringe',[(s*x,y,z+.058*i) for x,y,z in ((0,-.417,.179),(.132,-.424,.107),
                   (.289,-.388,.062),(.441,-.256,.019),(.519,-.071,.019))],
                   lambda t:.011+.048*sin(pi*t),p['teal'] if i==0 else p['deep'],9)
        w.cord('moth antenna',[(s*x,y,z) for x,y,z in ((.26,-.11,.158),(.324,-.084,.37),
               (.458,-.073,.572),(.598,-.051,.659),(.642,-.048,.637))],
               lambda t:.026-.013*t,p['gold'],8)
        w.orb('antenna tip',(s*.639,-.05,.636),(.044,.042,.054),p['glow'],12)
        for i in range(4):
            x=.245+.088*i
            z=.25+.081*i
            w.star('circlet star',s*x,-.354+.072*i,z,.053-.005*i,.015,4,
                   p['moon'] if i%2 else p['violetLight'])
        for j in range(3):
            x=s*(.559+.035*j)
            w.cord('pendant chain',[(s*.491,-.117,.08),(x,-.104,-.171-.05*j)],.007,p['gold'],5)
            drop(w,(x,-.104,-.158-.05*j),.028,.119,p['glow'] if j==1 else p['violetLight'])
    crescent(w,(0,-.36,.432),.25,p['moon'])
    w.star('morning star',.075,-.401,.436,.119,.032,4,p['glow'])
    bodice(w,p['deep'])
    moth_wings(w,p)
    w.lathe('velvet collar',[(.398,.527,.43),(.438,.537,.441),(.485,.508,.41),(.53,.456,.37)],
            p['teal'],lambda x,y,z,a:(x,y,z-.142*max(0,cos(a))**4))
    for s in (-1,1):
        for i in range(3):
            w.cord('gilded petal seam',[(s*x,y,z) for x,y,z in [
                    (.069+.079*i,-.402+.02*i,.002),(.155+.087*i,-.401+.04*i,.171),
                    (.231+.091*i,-.387+.065*i,.315),(.319+.08*i,-.336+.087*i,.47)]],
                    .011,p['gold'] if i==0 else p['violet'],6)
        for j in range(4):
            a=.49+j*.222
            w.orb('collar light',(s*.539*sin(a),-.45*cos(a),.395-.138*cos(a)**4),
                  (.023,)*3,p['glow'],8)
        w.orb('wing hinge',(s*.13,.437,.297),(.097,.061,.137),p['teal'],12)
    crescent(w,(0,-.452,.26),.108,p['gold'])
    w.star('brooch',.036,-.477,.256,.062,.02,4,p['glow'])
    drop(w,(0,-.433,.154),.032,.126,p['violetLight'])
    w.socket='Waist'
    w.lathe('night underskirt',[(-.038,.345,.341),(.026,.342,.337),(.152,.322,.322),
            (.267,.307,.307)],p['deep'])
    # Split front, long back. Individual panels taper into luminous drops.
    for i in range(12):
        a=(i+.5)*tau/12
        length=.245+.246*(1-cos(a))/2+.063*(i%2)
        def petal(t,d):
            ang=a+d*(.306-.277*t**4)
            r=.321+.073*t+.025*sin(pi*t)+.012*cos(d*pi/2)
            return r*sin(ang),-r*cos(ang),.232-length*t+.024*abs(d)*t
        verts=[petal(j/8,d) for j in range(9) for d in (-1,-.5,0,.5,1)]
        w.mesh('swept panel',verts,[(k,k+5,k+6,k+1) for k in range(40) if k%5!=4],
               p['teal'] if i%2 else p['violet'],True)
        for d in (-1,1):
            w.cord('silk piping',[petal(j/8,d) for j in range(9)],.0045,p['aqua'],5)
        w.cord('petal vein',[petal(j/8,0) for j in range(2,9)],.005,p['gold'],5)
        drop(w,petal(1,0),.014,.053,p['glow'] if i%2 else p['violetLight'])
    w.lathe('moon belt',[(.192,.342,.342),(.227,.344,.344),(.254,.322,.322)],p['gold'])
    for side,w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w,'moon sole',.072,.158,.064,SOLE,p['gold'],.016)
        upper(w,'satiny boot',[(-.536,.07,.155,.062,.005),(-.507,.069,.15,.062,.009),
              (-.478,.057,.106,.053),(-.436,.05,.053,.049),(-.319,.066,.066,.066),
              (-.243,.078,.078,.078)],p['deep'])
        cuff(w,'violet gaiter',-.372,.125,.063,p['violet'],.018)
        cuff(w,'moon trim',-.281,.026,.082,p['gold'],.02)
        crescent(w,(0,-.081,-.323),.04,p['moon'])
        for i in range(3):
            w.cord('ribbon lace',[(j*.04,-.061,-.438+.024*i+j*.009*(-1)**i)
                   for j in (-1,1)],.005,p['aqua'],5)
