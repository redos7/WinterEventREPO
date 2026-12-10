"""Belle, a music-box dancer with four gilded horses on a working carousel."""
from math import cos, sin, tau, pi
import bpy
from mathutils import Matrix

from footwear import SOLE, cuff, upper, welt, relief_star
from mens import Atelier, arc_points, moving_detail
from staff_dj import diffuser
from winter_men import paints, disk_xz, ring_xz


def pony(w,p,j):
    # The pole slips into the deck and canopy as its rider rises and falls.
    before=set(bpy.context.scene.objects)
    y=-.419
    mane=p['rose'] if j%2==0 else p['jade']
    coat=p['milk'] if j%2==0 else p['honey']
    w.cord('brass pole',[(0,y,.04),(0,y,.564)],.013,p['gold'],8)
    w.orb('rocking horse',(0,y,.304),(.124,.049,.065),coat,12)
    w.cord('arched neck',[(.057,y,.288),(.1,y,.346),(.103,y,.414)],.052,coat,10)
    w.cord('forelock',[(.045,y,.339),(.052,y,.401),(.105,y,.439),
           (.15,y,.428)],lambda t:.031-.016*t,mane,9)
    w.orb('pony head',(.133,y,.408),(.067,.046,.045),coat,12)
    w.orb('velvet muzzle',(.179,y,.389),(.038,.04,.032),coat,10)
    w.orb('eye',(.14,y-.043,.418),(.012,.006,.012),p['ink'],8)
    w.cord('pointed ear',[(.093,y,.423),(.092,y,.466)],lambda t:.02-.017*t,coat,8)
    w.cord('bridle',[(.165,y-.041,.42),(.153,y-.045,.376),(.125,y-.043,.358),
           (.02,y-.045,.359)],.008,p['gold'],5)
    w.cord('tail',[(-.093,y,.329),(-.14,y,.328),(-.177,y,.285),(-.195,y,.26),
           (-.232,y,.259)],lambda t:.032-.026*t**3,mane,9)
    for side in (-1,1):
        for step in (-1,1):
            x=side*.072
            hoof=x+side*(.037+.032*step)
            h=.19+.022*side*step
            w.cord('galloping leg',[(x,y+step*.022,.285),(x+.047*side,y+step*.025,.239),
                   (hoof,y+step*.029,h)],lambda t:.024-.009*t,coat,7)
            w.orb('hoof',(hoof+.006,y+step*.029,h),(.024,.02,.017),p['ink'],8)
    w.orb('saddle',(-.018,y,.348),(.058,.061,.032),mane,10)
    w.orb('saddle stud',(-.018,y-.063,.338),(.019,.008,.019),p['lamp'],8)
    parts=set(bpy.context.scene.objects)-before
    # Match the unequal X/Y scales of the native hat mount before rotation.
    rotate=Matrix.Rotation(tau*j/4,4,'Z')
    for part in parts:
        part.data.transform(Matrix.Diagonal((1,.831,1,1)) @ rotate)
    moving_detail(parts,'Carousel',(0,0,0),'Pony'+str(j),motionAxis=(0,0,1),candleIndex=j)


def canopy(w,p):
    def disk(name,profile,mat):
        return w.lathe(name,[(z,r,r*.831) for z,r in profile],p[mat],count=48)
    disk('velvet hatband',[(-.026,.485),(.056,.554),(.081,.59),(.131,.575)],'jade')
    disk('gilt deck',[(.029,.546),(.041,.601),(.062,.594),(.076,.548)],'gold')
    disk('deck rail',[(.102,.586),(.117,.598),(.138,.567)],'gold')
    disk('fluted column',[(.128,.4),(.214,.258),(.246,.118),(.49,.091),(.535,.24)],'wine')
    disk('mirrored spindle',[(.21,.249),(.235,.243),(.26,.123),(.486,.118),(.504,.18)],'gold')
    for i in range(4):
        pony(w,p,i)
    # Scalloped canvas panels with raised radial piping and alternating light bulbs.
    disk('canopy lining',[(.491,.6),(.526,.62),(.558,.587)],'wine')
    disk('rim',[(.489,.617),(.512,.629),(.539,.623)],'gold')
    rows=[(.506,.622),(.559,.635),(.602,.481),(.684,.273),(.773,.095)]
    for j in range(12):
        panels=[]
        for k in range(7):
            a=tau*(j+k/6)/12
            for z,r in rows:
                dr=.024*sin(pi*k/6)*r
                panels.append(((r+dr)*sin(a),-(r+dr)*.831*cos(a),z-.049*sin(pi*k/6)*(z<.55)))
        w.mesh('silk canopy',panels,[(i,i+5,i+6,i+1) for k in range(6)
               for i in range(k*5,k*5+4)],p['rose' if j%2 else 'milk'],True)
        w.cord('gilt ridge',panels[:5],.009,p['gold'],6)
        w.cord('scallop',panels[::5],.011,p['gold'],6)
        a=tau*(j+.5)/12
        w.orb('canopy drop',(.642*sin(a),-.534*cos(a),.456),(.024,.021,.032),p['lamp'],8)
    for j in range(24):
        a=tau*j/24
        w.orb('marquee lamp',(.589*sin(a),-.491*cos(a),.087),(.018,.015,.017),
              p['lamp'] if j%2 else p['mint'],8)
    disk('spire',[(.739,.115),(.765,.132),(.803,.063),(.844,.036)],'gold')
    w.star('gilt star',0,-.011,.871,.115,.056,5,p['gold'])
    for a in (0,pi):
        star=w.star('top light',0,-.033,.871,.084,.037,5,p['lamp'])
        star.data.transform(Matrix.Rotation(a,4,'Z'))


def jacket(w,p):
    w.socket='Body'
    w.lathe('velvet bodice',[(-.02,.481,.389),(.07,.491,.399),(.27,.486,.401),
            (.391,.508,.412),(.467,.466,.381),(.49,.436,.355)],p['jade'])
    # A fitted ivory bib with gold frogging, epaulettes and garnet buttons.
    rows=[]
    for j in range(13):
        t=j/12
        for i in range(9):
            x=(i/4-1)*(.105+.102*t)
            rows.append((x,-.412-.02*t+.73*x*x,.003+.424*t))
    w.mesh('champagne inset',rows,[(j,j+1,j+10,j+9) for j in range(108) if j%9!=8],
           p['milk'],True)
    for s in (-1,1):
        first=0 if s<0 else 8
        w.cord('braid',rows[first::9],.012,p['gold'],7)
        for z in (.132,.223,.314):
            x=.116+.207*z
            w.cord('frog',arc_points(11,lambda t:(s*x*t,-.431+.143*t*t*x,
                   z-.038*cos(pi*t/2))),.009,p['gold'],6)
            w.orb('ruby button',(s*x,-.432+.143*x,z),(.023,.02,.024),p['rose'],10)
        w.orb('satin shoulder',(s*.431,-.01,.417),(.142,.263,.086),p['wine'],14)
        for k in range(7):
            a=(k-3)*.36
            x,y=s*(.43+.133*cos(a)),.26*sin(a)
            w.cord('tassel',[(x,y,.435),(x+s*.028,y,.321-.03*cos(a))],.012,p['gold'],6)
    w.lathe('fur stole',[(.396,.533,.437),(.432,.562,.46),(.494,.544,.444),
            (.548,.469,.395)],p['milk'],lambda x,y,z,a:(x,y,z-.047*cos(a)**6+.011*cos(18*a)),count=72)
    for s in (-1,1):
        w.orb('bow loop',(s*.095,-.447,.395),(.097,.045,.066),p['rose'],12)
    for k in range(36):
        a=tau*k/36
        w.orb('ermine curl',(.533*sin(a),-.437*cos(a),.452-.044*cos(a)**6),
              (.046,.039,.039),p['milk'],8)
    w.orb('bow centre',(0,-.487,.397),(.055,.035,.054),p['gold'],12)
    w.star('star brooch',0,-.525,.397,.049,.021,5,p['lamp'])
    disk_xz(w,'escutcheon',(0,.38,.206),[(0,.16),(.049,.163),(.078,.131)],p['gold'],1)
    disk_xz(w,'key seat',(0,.452,.206),[(0,.094),(.04,.083)],p['wine'],1)
    before=set(bpy.context.scene.objects)
    w.cord('stem',[(0,.454,.206),(0,.589,.206)],.035,p['gold'],10)
    for s in (-1,1):
        ring_xz(w,'turnkey',(s*.096,.585,.206),.093,.021,p['gold'])
    w.orb('opal centre',(0,.599,.206),(.046,.025,.046),p['mint'],12)
    moving_detail(set(bpy.context.scene.objects)-before,'Windup',(0,.453,.206),
                  'Windup',motionAxis=(0,1,0))


def skirt(w,p):
    w.socket='Waist'
    def pleat(x,y,z,a):
        r=1+.038*cos(16*a)*max(0,1-z/.27)
        return x*r,y*r,z-.013*cos(8*a)
    w.lathe('petticoat',[(-.026,.423,.423),(.012,.444,.444),(.227,.324,.324),
            (.279,.315,.315)],p['milk'],pleat,count=96)
    w.lathe('full skirt',[(.006,.452,.452),(.054,.439,.439),(.149,.391,.391),
            (.238,.331,.331),(.264,.319,.319)],p['jade'],pleat,count=96)
    w.lathe('gilt hem',[(.011,.455,.455),(.026,.452,.452)],p['gold'],pleat,count=96)
    w.lathe('sash',[(.201,.368,.368),(.229,.358,.358),(.27,.333,.333),
            (.293,.317,.317)],p['wine'],count=56)
    for j in range(8):
        a=tau*j/8
        w.cord('swag',arc_points(19,lambda t:((.361+.063*sin(pi*t))*sin(a+t*tau/8),
               -(.361+.063*sin(pi*t))*cos(a+t*tau/8),.222-.103*sin(pi*t))),.009,p['gold'],6)
        star=w.star('star charm',0,-.447,.096,.045,.02,5,p['lamp'] if j%2 else p['gold'])
        star.data.transform(Matrix.Rotation(a+tau/16,4,'Z'))
        w.orb('glass button',(.367*sin(a),-.367*cos(a),.222),(.017,)*3,p['mint'],8)


def build_belle():
    w=Atelier('Belle')
    p=paints('Belle',{'jade':('006963',.12,.46),'wine':('881936',.09,.55),
        'rose':('db244a',.08,.38),'milk':('ffedd1',.02,.61),'gold':('ffc259',.62,.23),
        'ink':('27193c',.06,.52),'honey':('d9904e',.1,.48)})
    p['lamp']=diffuser('Belle / honey bulbs','ffcb68',1.06)
    p['mint']=diffuser('Belle / sea glass','71ffe0',.96)
    canopy(w,p)
    jacket(w,p)
    skirt(w,p)
    for w.socket in ('LegLeft','LegRight'):
        welt(w,'dancing sole',.073,.158,.066,SOLE,p['ink'],.015)
        upper(w,'patent boot',[(-.535,.073,.153,.062,.005),(-.512,.071,.151,.061,.011),
              (-.491,.062,.12,.055,.009),(-.43,.046,.052,.047),(-.335,.064,.067,.064),
              (-.303,.065,.067,.065)],p['wine'])
        cuff(w,'gold cuff',-.339,.033,.07,p['gold'],.006)
        cuff(w,'velvet band',-.373,.038,.066,p['jade'],.007)
        for i in range(3):
            w.orb('gaiter stud',(0,-.064,-.423+i*.029),(.01,.01,.011),p['gold'],8)
        relief_star(w,0,-.131,-.484,.026,.023,p['lamp'])
