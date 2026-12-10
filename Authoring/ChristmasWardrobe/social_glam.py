"""Ruby on the cabaret floor and Cleo on her way back from the chalet gym."""
from math import cos, pi, sin, tau

import bpy
from mathutils import Vector

from footwear import SOLE, cuff, upper, welt
from ladies_frost import bodice, drop
from mens import Atelier, arc_points, moving_detail
from staff_dj import diffuser
from winter_men import finished_box, paints, ring_xz


def plume(w,p):
    pivot=(-.34,-.295,.156)
    before=set(bpy.context.scene.objects)
    # The fringe is combed across the curved quill. Stagger the long barbs so
    # the velvet backing shows through at the edges when the fan turns.
    for k,(dx,dz,mat) in enumerate([(-.437,.38,p['claret']),(-.257,.667,p['red']),
                                    (.065,.519,p['scarlet'])]):
        def path(t):
            return Vector(pivot)+Vector((dx*t+.097*sin(pi*t),.104*t-.045*k,
                           dz*(t+.18*sin(pi*t))-.084*t**8))
        w.cord('gilded shaft',arc_points(18,path),lambda t:.012-.009*t,p['gold'],6)
        for side in (-1,1):
            rows=[]
            for i in range(22):
                t=.02+.975*i/21
                r=.138*sin(pi*t)**.7
                cross=Vector((dz,0,-dx)).normalized()
                rows.extend([path(t),path(t)+side*r*cross+Vector((0,.019,.032*sin(pi*t)))])
            faces=[(i,i+1,i+3,i+2) for i in range(0,len(rows)-2,2)]
            w.mesh('ostrich silk',rows,faces if side>0 else [f[::-1] for f in faces],mat,True)
            for j in range(15):
                t=.066+.056*j
                across=side*Vector((dz,0,-dx)).normalized()*.164*sin(pi*t)**.63
                pts=[path(t+.082*u)+across*u+Vector((0,-.012-.012*sin(pi*u),.039*sin(pi*u)))
                     for u in (0,.25,.55,.82,1)]
                w.cord('curled barb',pts,lambda u:.012*(1-u)+.002,
                       p['scarlet'] if j%4==0 else mat,5)
        for j in range(3):
            t=.35+.21*j
            w.orb('quill crystal',path(t)+Vector((0,-.017,0)),(.014,)*3,p['fire'],8)
    moving_detail(set(bpy.context.scene.objects)-before,'SilkFan',pivot,motionAxis=(0,-1,0))


def ruby_hair(w,p):
    w.lathe('espresso waves',[(0,.508,.434),(.111,.511,.439),(.217,.459,.397),
            (.31,.307,.28),(.361,.151,.128),(.368,.03,.028)],p['hair'])
    # Deep side part and a continuous finger wave that sweeps off the brow.
    for i in range(5):
        lock=[(x-.021*i,y+.047*i,z+.057*i) for x,y,z in [
              (-.414,-.188,.119),(-.344,-.309,.156),(-.211,-.411,.16),
              (-.043,-.448,.084),(.12,-.445,.039),(.245,-.405,.041),
              (.389,-.328,.115),(.454,-.227,.131),(.519,-.13,.023),(.529,-.096,-.085)]]
        w.cord('swept fringe',lock,lambda t:.027+.065*sin(pi*t)**.6,p['hair'],10)
        w.cord('copper sheen',[(x,y-.092,z+.015) for x,y,z in lock[2:8]],.009,p['copper'],6)
    for i in range(-6,7):
        a=i*.272
        def curl(t):
            r=.201+.397*sin(1.59*t)
            b=a+.111*sin(7*t+.38*i)
            length=.576+.197*max(0,sin(a)) if i>2 else .574
            return r*sin(b),.84*r*cos(b),.329-length*t+.037*cos(6*t)
        w.cord('Veronica curl',arc_points(15,curl),lambda t:.026+.076*sin(pi*t)**.49,
               p['copper'] if i in (3,5,-5) else p['hair'],8)
    plume(w,p)
    w.orb('velvet fascinator',(-.36,-.302,.143),(.174,.087,.135),p['wine'],16)
    for i in range(8):
        a=i*tau/8
        w.orb('camellia petal',(-.369+.083*cos(a),-.386,.152+.075*sin(a)),
              (.05,.038,.051),p['red'] if i%2 else p['scarlet'],10)
    w.star('star comb',-.369,-.447,.152,.095,.033,8,p['gold'])
    w.star('comb highlight',-.369,-.468,.152,.07,.018,4,p['diamond'])
    for s in (-1,1):
        w.orb('ear clip',(s*.555,-.142,-.241),(.049,.045,.047),p['gold'],10)
        w.orb('clip sapphire',(s*.555,-.176,-.241),(.033,.019,.032),p['fire'],8)
        drop(w,(s*.563,-.153,-.268),.04,.159,p['diamond'])


def ruby_skirt(w,p):
    w.socket='Waist'
    w.lathe('satin lining',[(.007,.301,.301),(.067,.317,.317),(.25,.31,.31)],p['wine'])
    # A genuine open slit. The two sides meet at the high hip, and separate
    # to reveal the star clasp on the near shoe. Back folds fall almost to snow.
    def hem(t,q,lift=0):
        spread=.02+.635*q**1.33
        a=.41+spread+(tau-2*spread)*t
        train=max(0,-cos(a))**3
        r=.319+.026*q+.048*q**3+(.006+.021*q*q)*cos(13*a)+lift
        return (r*sin(a),-r*cos(a)+.083*train*q**3,
                .238-q*(.588+.162*train+.026*cos(9*a))+.058*q*cos(a))
    rows=[0,.08,.22,.44,.65,.82,.93,.987,1]
    verts=[hem(i/96,q) for q in rows for i in range(97)]
    faces=[(k,k+97,k+98,k+1) for k in range(97*(len(rows)-1)) if k%97!=96]
    w.mesh('bias-cut wine velvet',verts,faces,p['claret'],True)
    # The game culls backfaces. Keep the folds of the darker satin lining
    # visible through the slit as the wearer turns or takes a step.
    w.mesh('satin reverse',verts,[f[::-1] for f in faces],p['wine'],True)
    for t in (0,1):
        w.cord('slit piping',arc_points(22,lambda q:hem(t,q,.006)),.008,p['scarlet'],6)
        for j in range(8):
            q=.076+j*.076
            w.orb('pavé crystal',hem(t,q,.012),(.008,)*3,p['diamond'] if j%3==0 else p['gold'],7)
    w.cord('satin train edge',arc_points(97,lambda t:hem(t,1,.004)),.011,p['red'],6)
    for j in range(4):
        w.cord('ruched hip',arc_points(23,lambda u:hem(1-.24*u,.014+j*.064*sin(pi*u),.011)),
               .011,p['red'],6)
    w.lathe('velvet sash',[(.188,.335,.335),(.209,.339,.339),(.268,.327,.327)],p['wine'])
    w.star('hip pin',.129,-.347,.197,.064,.024,6,p['gold'])
    w.orb('drop ruby',(.129,-.352,.197),(.035,.015,.038),p['fire'],10)


def heels(w,p):
    for s,w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        # The heel follows the stock leg down to its small contact patch.
        upper(w,'lacquer heel',[(SOLE,.022,.022,.021),(-.536,.022,.022,.021),
              (-.491,.032,.035,.031),(-.445,.047,.058,.044),(-.41,.049,.049,.047)],p['wine'])
        cuff(w,'gold heel tip',SOLE,.017,.022,p['gold'])
        def shoe(x,y,z,a):
            rise=.083*(1-max(0,cos(a))**1.5)
            return x,y,z+rise
        w.lathe('pointed pump',[(SOLE+.004,.059,.182),(SOLE+.015,.066,.188),
                (-.51,.069,.17),(-.49,.049,.098)],p['red'],
                lambda x,y,z,a:shoe(x,y if y<0 else .24*y,z,a),32)
        cuff(w,'ankle strap',-.41,.022,.051,p['wine'])
        w.orb('strap clasp',(s*.048,-.014,-.399),(.012,.012,.013),p['gold'],8)
        w.star('shoe jewel',0,-.159,-.496,.026,.009,4,p['diamond'])


def ruby():
    w=Atelier('Ruby')
    p=paints(w.name,{'hair':('341d2b',.06,.41),'copper':('774032',.13,.35),
        'wine':('510f27',.05,.65),'claret':('9b1234',.045,.59),'red':('cc1539',.11,.35),
        'scarlet':('ee3a54',.09,.44),'gold':('f2bd72',.68,.25),'snow':('fff5df',.01,.8)})
    p['fire']=diffuser('Ruby / rose fire','ff4763',1.05)
    p['diamond']=diffuser('Ruby / diamond','fff0d8',1.03)
    ruby_hair(w,p)
    w.socket='Body'
    w.lathe('fitted velvet',[(-.043,.484,.393),(.024,.489,.396),(.18,.499,.408),
            (.35,.528,.429),(.434,.533,.439),(.486,.514,.416),(.53,.462,.376)],p['claret'])
    for s in (-1,1):
        for j in range(3):
            w.cord('boned velvet seam',[(s*x,y,z) for x,y,z in [
                   (.083+.09*j,-.399+.023*j,.004),(.113+.092*j,-.403+.026*j,.139),
                   (.169+.091*j,-.409+.05*j,.267),(.25+.077*j,-.38+.051*j,.415)]],
                   .008,p['red'],6)
        for i in range(5):
            w.cord('laced back',[(s*.098,.396,.027+i*.068),(-s*.098,.426,.097+i*.068)],
                   .007,p['gold'],5)
    # An open-front, asymmetric stole with two rows of trimmed guard hairs.
    def boa(t):
        a=.63+(tau-1.39)*t
        return .528*sin(a),-.431*cos(a),.425-.136*(1-t)**8-.058*abs(sin(a))
    w.cord('ermine stole',arc_points(45,boa),.082,p['snow'],12)
    for i in range(39):
        x,y,z=boa(i/38)
        w.orb('fur lock',(x,y,z),(.08,.082,.091+.012*cos(5*i)),p['snow'],9)
    for i in range(19):
        a=(i-9)*.082
        w.orb('diamond collar',(.532*sin(a),-.435*cos(a),.314+.163*abs(sin(a))),
              (.016,)*3,p['diamond'] if i%2==0 else p['gold'],8)
    w.star('necklace setting',0,-.466,.244,.109,.044,6,p['gold'])
    drop(w,(0,-.489,.318),.057,.167,p['fire'])
    w.orb('dress brooch',(-.355,-.407,.336),(.071,.043,.068),p['gold'],12)
    w.star('ermine star',-.355,-.46,.336,.078,.024,6,p['diamond'])
    ruby_skirt(w,p)
    heels(w,p)


def sleek_bun(w,p):
    # The widow's peak sweeps behind each ear and stays above the rear gauge.
    def slick(x,y,z,a):
        return x,y+.061*max(0,z),z-(.035+.227*(1-cos(a))/2)*max(0,1-z/.266)
    w.lathe('slicked hair',[(0,.515,.44),(.066,.53,.45),(.138,.509,.438),
            (.231,.438,.387),(.321,.306,.28),(.384,.162,.154)],p['hair'],slick,48)
    for j in range(24):
        a=tau*j/24
        points=[slick(r*sin(a+.13*z),-d*cos(a+.13*z),z,a) for r,d,z in [
            (.515,.44,.008),(.536,.456,.066),(.518,.45,.138),
            (.442,.394,.231),(.315,.29,.321),(.161,.157,.384)]]
        w.cord('combed strand',points,lambda t:.003+.009*sin(pi*t),
               p['shine'] if j%4==1 else p['hair'],5)
    # A six-point gold frost comb at the parting.
    for j in range(6):
        a=tau*j/6
        def tine(length,offset=0):
            return (-.263+length*sin(a+offset),-.405-.007*cos(a),.175+length*cos(a+offset))
        w.cord('frost comb',[tine(.01),tine(.097)],.008,p['gold'],6)
        for sign in (-1,1):
            w.cord('comb filigree',[tine(.053),tine(.086,.352*sign)],.006,p['glow'],5)
    w.orb('comb pearl',(-.263,-.418,.175),(.024,)*3,p['pearl'],10)
    w.orb('smooth bun',(0,.068,.489),(.265,.221,.209),p['hair'],22)
    for j in range(5):
        def sweep(t):
            a=tau*t
            return .258*sin(a),.068-.207*cos(a),.408+.035*j+.069*sin(a+.33*j)
        w.cord('wrapped bun',arc_points(31,sweep),.027,p['shine'] if j==2 else p['hair'],7)
    w.lathe('bun clasp',[(.327,.228,.214),(.347,.229,.217),(.372,.204,.196)],p['gold'],
            lambda x,y,z,a:(x,y+.042,z))
    for i in range(9):
        a=(i-4)*.226
        w.orb('pearl comb',(.229*sin(a),.04-.221*cos(a),.351),(.019,)*3,
              p['pearl'] if i==4 else p['white'],8)
    for i,s in enumerate((-1,1)):
        x=s*.567
        pivot=(x,-.148,-.232)
        # A short, tapered lock connects each pin to the temple.
        w.cord('temple curl',[(s*.488,-.08,.061),(s*.533,-.133,-.057),
               (s*.556,-.114,-.166),(s*.538,-.13,-.241)],lambda t:.054-.032*t,p['hair'])
        w.orb('gold stud',pivot,(.046,.036,.044),p['gold'],12)
        w.orb('ear pearl',(x,-.175,-.232),(.029,.019,.029),p['pearl'],10)
        def hoop(t):
            a=tau*t
            return x+s*.082*sin(a)+s*.037*(1-cos(a)),-.149-.055*sin(a),-.25-.109*(1-cos(a))
        parts=[w.cord('oval gold hoop',arc_points(33,hoop),.014,p['gold'],8),
               w.orb('hoop pearl',hoop(.5),(.023,)*3,p['white'],10)]
        moving_detail(parts,'Hoop',pivot,'Hoop'+str(i),motionAxis=(1,0,0),candleIndex=i)


def bag(w,p):
    # Cream leather half-moon bag with a raised flap, a double seam and clasp.
    w.cord('cross-body webbing',[(.369,-.333,.465),(.234,-.399,.369),(.105,-.432,.302),
           (-.034,-.447,.239),(-.175,-.414,.152),(-.35,-.326,.103)],.032,p['taupe'])
    w.cord('back strap',[(.369,-.333,.465),(.491,-.197,.498),(.542,.064,.472),
           (.449,.267,.414),(.283,.374,.365),(.046,.44,.315),(-.203,.397,.243),
           (-.411,.261,.19),(-.492,.031,.152),(-.455,-.219,.138),(-.35,-.326,.103)],.027,p['taupe'])
    def purse(label,rows,mat):
        w.rings(label,[[(-.12+u*r,y+v*d,z) for u,v in
                ((-.83,-1),(.83,-1),(1,-.58),(1,.58),(.83,1),(-.83,1),(-1,.58),(-1,-.58))]
                for z,r,y,d in rows],mat)
    purse('leather purse',[(-.037,.121,-.445,.047),(-.019,.183,-.444,.064),
          (.046,.235,-.446,.072),(.165,.233,-.444,.07),(.219,.196,-.438,.05)],p['white'])
    purse('envelope flap',[(.076,.045,-.525,.013),(.123,.178,-.522,.018),
          (.174,.222,-.511,.022),(.211,.211,-.493,.042),(.22,.189,-.46,.044)],p['cream'])
    w.cord('piped seam',[(-.329,-.536,.162),(-.294,-.541,.125),(-.149,-.545,.082),
           (-.098,-.545,.082),(.05,-.54,.125),(.088,-.534,.162)],.006,p['taupe'],6)
    ring_xz(w,'bag lock',(-.12,-.551,.103),.038,.008,p['gold'],.87,6)
    finished_box(w,'turn clasp',(.047,.015,.016),(-.12,-.561,.103),.004,p['gold'])
    pivot=(-.264,-.53,.215)
    w.orb('bag bail',pivot,(.018,)*3,p['gold'],8)
    charm=[w.cord('ornament cord',[pivot,(-.272,-.565,.169),(-.277,-.579,.122)],.006,p['gold'],6),
           w.orb('ornament cap',(-.277,-.579,.123),(.017,.015,.016),p['gold'],8),
           w.orb('sage bauble',(-.277,-.579,.084),(.045,)*3,p['pine'],14),
           w.star('gold snowflake',-.277,-.632,.085,.033,.012,6,p['glow'])]
    for s in (-1,1):
        charm.append(w.cord('ribbon loop',arc_points(11,lambda t:(-.277+s*.038*sin(pi*t),
                     -.58,.124+.035*sin(pi*t)+.012*sin(tau*t))),.005,p['sage'],6))
    moving_detail(charm,'BagCharm',pivot,motionAxis=(0,-1,0))


def cleo():
    w=Atelier('Cleo')
    p=paints(w.name,{'hair':('49312a',.05,.36),'shine':('754836',.09,.38),
        'cream':('f7ebd5',.02,.79),'white':('fffdf3',.03,.47),'sage':('acc2ae',.025,.78),
        'pine':('48766c',.15,.35),'taupe':('be9e79',.04,.55),'gold':('eec068',.73,.27)})
    p['pearl']=diffuser('Cleo / pearl','fff9e1',.88)
    p['glow']=diffuser('Cleo / winter gold','ffd398',1.05)
    sleek_bun(w,p)
    bodice(w,p['cream'])
    w.lathe('high zip collar',[(.399,.526,.428),(.44,.533,.441),(.524,.483,.398),
            (.551,.451,.369)],p['sage'])
    w.lathe('snow welt',[(.504,.503,.417),(.524,.488,.403)],p['white'])
    w.cord('half zip',[(0,-.415,.221),(0,-.441,.397),(0,-.45,.442),(0,-.379,.545)],
           .012,p['white'],6)
    ring_xz(w,'zip pull',(0,-.456,.39),.025,.007,p['gold'],1.17,6)
    for s in (-1,1):
        w.cord('raglan seam',[(s*.301,-.339,.444),(s*.366,-.304,.348),
               (s*.437,-.213,.205),(s*.466,-.127,.058)],.009,p['sage'],6)
    for j in range(24):
        a=j*tau/24
        w.cord('collar rib',[(.539*sin(a),-.444*cos(a),.431),
               (.5*sin(a),-.419*cos(a),.51)],.005,p['sage'],5)
    w.lathe('cashmere welt',[(-.019,.48,.39),(.001,.493,.405),(.058,.486,.398)],p['sage'])
    bag(w,p)
    w.socket='Waist'
    w.lathe('tennis skirt lining',[(.003,.304,.304),(.139,.316,.316),(.26,.308,.308)],p['pine'])
    def pleat(x,y,z,a):
        amount=max(0,.184-z)
        fold=1+.136*amount*sin(18*a)
        return x*fold,y*fold,z+.007*cos(18*a)
    w.lathe('fine cashmere pleats',[(-.06,.375,.369),(.019,.36,.357),
            (.147,.332,.331),(.2,.322,.322)],p['sage'],pleat,108)
    for z in (-.044,-.021):
        r=.377-(z+.06)*.17
        w.lathe('court stripe',[(z,r,r-.005),(z+.011,r-.002,r-.007)],p['white'],pleat,108)
    w.lathe('high waistband',[(.17,.336,.336),(.24,.322,.322),(.266,.312,.312)],p['cream'])
    for s,w.socket in ((-1,'LegRight'),(1,'LegLeft')):
        welt(w,'gum sole',.078,.163,.068,SOLE,p['taupe'],.013)
        welt(w,'cloud sole',.079,.165,.069,SOLE+.011,p['white'],.027)
        upper(w,'leather trainer',[(-.515,.074,.161,.066,.008),(-.487,.071,.151,.064,.013),
              (-.464,.056,.112,.055,.008),(-.426,.049,.061,.052),(-.392,.057,.057,.057)],p['cream'])
        cuff(w,'cashmere sock',-.418,.167,.054,p['white'])
        for j in range(3):
            cuff(w,'scrunched sock',-.351+j*.031,.034,.068+j*.006,p['cream'])
            w.cord('flat lace',[(-.036,-.121+.021*j,-.466+.012*j),
                   (0,-.13+.022*j,-.459+.012*j),(.036,-.121+.021*j,-.466+.012*j)],.005,p['white'],6)
        cuff(w,'ankle stripe',-.298,.013,.086,p['sage'])
        w.cord('heel tab',[(s*.068,-.086,-.494),(s*.069,-.036,-.472),
               (s*.056,.019,-.42)],.011,p['sage'])
        w.orb('gold stud',(s*.065,.013,-.429),(.009,)*3,p['gold'],8)
