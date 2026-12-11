"""Spruce wears a snowy fir and a working clockwork railway round the hem."""
from math import cos, sin, tau

import bpy
from mathutils import Matrix

from footwear import SOLE, cuff, upper, welt, relief_star
from mens import Atelier, moving_detail
from staff_dj import diffuser
from winter_men import disk_xz, finished_box, paints


def fir(w, p):
    # Each branch layer has its own scalloped snow lip and offset points.
    for j, (z, radius, height) in enumerate(((.028,.608,.344),(.23,.46,.295),(.413,.318,.31))):
        def bough(x,y,h,a):
            fall = max(0,1-(h-z)/height)
            tip = .5+.5*cos(10*a+2.6*j)
            k = 1+.078*tip*fall
            return x*k, y*k, h-.067*tip*fall
        def layer(label, rows, material):
            w.lathe(label, [(z+h*height, radius*r, radius*r*.825) for h,r in rows],
                    material, bough, count=80)
        layer('fir bough', [(0,.89),(.043,1),(.27,.78),(.72,.42),(1,.08)],
              p['pine'] if j==0 else p['sprig'])
        layer('snow mantle', [(.11,.953),(.17,.932),(.29,.807),(.76,.415),(1.02,.085)], p['snow'])
        for i in range(10):
            a = (i*tau-2.6*j)/10
            x,y,_ = bough(radius*.93*sin(a),-radius*.93*.825*cos(a),z,a)
            w.orb('glass drop', (x,y,z-.068), (.042,.042,.053),
                  (p['red'],p['gold'],p['ice'],p['lamp'])[(i+j)%4],10)
    w.cord('star socket',[(0,0,.66),(0,0,.775)],.035,p['gold'])
    w.star('brass tree topper',0,-.018,.79,.164,.082,5,p['gold'])
    w.star('opal star',0,-.04,.79,.126,.062,5,p['lamp'])
    reverse = w.star('opal star back',0,-.05,.79,.126,.062,5,p['lamp'])
    reverse.data.transform(Matrix.Rotation(tau/2,4,'Z'))


def mantle(w, p):
    w.socket = 'Body'
    w.lathe('evergreen velvet', [(-.03,.478,.387),(.05,.494,.398),(.215,.49,.398),
            (.396,.514,.418),(.48,.5,.408),(.525,.46,.37)],p['pine'])
    for j in range(2):
        def drape(x,y,z,a):
            # The fluted hem tucks under the next layer and the scarf.
            return x,y,z-.066*cos(6*a+j*.62)*max(0, 1-(z-base)/.22)
        base = z = .066+j*.201
        w.lathe('overlapping cape',[(z,.575,.465),(z+.076,.56,.454),
                (z+.222,.48,.386)],p['sprig'] if j==0 else p['pine'],drape,count=72)
        w.lathe('braided edging',[(z,.58,.469),(z+.022,.58,.469),
                (z+.032,.574,.465)],p['gold'],drape,count=72)
        for i in range(18):
            a = tau*i/18-j*.62/6
            w.orb('string lights',drape(.581*sin(a),-.47*cos(a),z+.031,a),(.023,)*3,
                  (p['lamp'],p['red'],p['ice'])[i%3],8)
    w.lathe('red velvet scarf',[(.405,.523,.43),(.45,.556,.445),(.53,.503,.39)],p['red'])
    for s in (-1,1):
        w.orb('ribbon loop',(s*.134,-.443,.394),(.141,.064,.099),p['red'])
        w.cord('ribbon tail',[(s*.05,-.466,.4),(s*.126,-.473,.29),
                              (s*.18,-.45,.214)],.045,p['red'])
    w.orb('sleigh bell',(0,-.52,.368),(.091,.072,.09),p['gold'])
    w.cord('bell slit',[(-.06,-.57,.328),(0,-.589,.327),(.06,-.57,.328)],.009,p['dark'],6)


def railway(w, p):
    w.socket = 'Waist'
    w.lathe('velvet tree skirt',[(.007,.321,.321),(.036,.335,.335),
            (.189,.321,.321),(.279,.308,.308)],p['red'])
    for i in range(24):
        a = tau*i/24
        w.orb('snowfall',(.327*sin(a),-.327*cos(a),.22 if i%2 else .174),(.009,)*3,p['snow'],8)
    w.lathe('railway plinth',[(.005,.36,.36),(.014,.439,.439),
            (.033,.44,.44),(.038,.432,.432)],p['dark'],count=64)
    for r in (.358,.418):
        w.lathe('brass rail',[(.033,r,r),(.045,r,r),(.045,r-.008,r-.008)],p['gold'],count=64)

    # Build in the tangent plane and turn each vehicle about the same vertical
    # axle. The wheel bottoms stay at the height of the two circular rails.
    train = []
    for j,angle in enumerate((.39,-.17,-.65,-1.13,-1.61,-2.09,-2.57,-3.05)):
        before = set(bpy.context.scene.objects)
        def box(label, span, x, y, z, color):
            finished_box(w,label,span,(x,y-.384,z),.005,p[color])
        box('carriage',(.216 if not j else .165,.081,.026),0,0,.089,'red')
        for s in (-1,1):
            x = s*(.063 if not j else .05)
            disk_xz(w,'wheel',(x,-.42,.068),[(0,.025),(.009,.025)],p['dark'],segments=12)
            disk_xz(w,'wheel hub',(x,-.43,.068),[(0,.014),(.005,.014)],p['gold'],segments=10)
        if not j:
            box('engine cab',(.081,.081,.09),-.06,0,.142,'red')
            box('cabin light',(.049,.084,.041),-.06,0,.15,'lamp')
            box('roof',(.098,.098,.018),-.06,0,.194,'dark')
            w.cord('painted boiler',[(-.032,-.384,.13),(.098,-.384,.13)],.04,p['sprig'],12)
            w.cord('boiler rim',[(.083,-.384,.13),(.098,-.384,.13)],.042,p['gold'],12)
            w.cord('chimney',[(.054,-.384,.159),(.054,-.384,.203)],lambda t:.015+.011*t,p['dark'])
            w.orb('headlight',(.102,-.384,.135),(.016,)*3,p['lamp'],10)
        else:
            box('parcel',(.121,.074,.068),0,0,.136,('gold','ice','snow','sprig')[j%4])
            box('ribbon',(.026,.078,.071),0,0,.136,'red')
            for s in (-1,1):
                w.orb('bow',(s*.017,-.384,.177),(.023,.013,.012),p['red'],8)
        for part in set(bpy.context.scene.objects)-before:
            part.data.transform(Matrix.Rotation(angle,4,'Z'))
            train.append(part)
    moving_detail(train,'orbit',(0,0,0),'ToyExpress',motionAxis=(0,0,-1))


def build_spruce():
    w = Atelier('Spruce')
    p = paints('Spruce', {
        'pine': ('0a403a',.04,.76), 'sprig': ('168162',.1,.57), 'red': ('c8213b',.14,.39),
        'dark': ('2b1d31',.14,.39), 'gold': ('efa838',.71,.24), 'snow': ('e0f6ed',.02,.75)})
    p['lamp'] = diffuser('Star light','ffcf59',1.15)
    p['ice'] = diffuser('Ice light','51fbd6',.9)
    fir(w,p)
    mantle(w,p)
    railway(w,p)
    for w.socket in ('LegLeft','LegRight'):
        welt(w,'gold welt',.074,.16,.062,SOLE,p['gold'],.018)
        upper(w,'elf boot',[(-.534,.072,.158,.06,.006),(-.508,.072,.158,.06,.018),
              (-.485,.059,.117,.052,.011),(-.443,.047,.052,.049),
              (-.385,.055,.055,.055),(-.315,.063,.065,.065)],p['red'])
        cuff(w,'fur cuff',-.367,.055,.07,p['snow'],.009)
        relief_star(w,0,-.059,-.401,.027,.034,p['gold'])
        w.orb('toe bell',(0,-.149,-.484),(.022,)*3,p['gold'],10)
